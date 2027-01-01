using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using NowKit;

namespace NoVRC
{
    /// <summary>
    /// 실험실 2차 — Windows 기능으로 막기를 더 세게 (관리자 권한 필요, 기본 꺼짐, 켤 때 경고).
    ///  · hosts    : hosts 파일 끝에 VRChat 도메인 → 0.0.0.0 / :: 줄을 표시 줄로 감싸 덧붙임
    ///  · firewall : Windows 방화벽에 'VRChat 프로그램만' 나가는 연결 차단 규칙 추가 (방화벽 자체는 켜거나 끄지 않음)
    ///  · ifeo     : Image File Execution Options\VRChat.exe 의 Debugger 를 NoVRC --ifeo-block 으로 → VRChat.exe 가 아예 시작되지 않음
    /// 바꾸기 전 값은 %ProgramData%\NAMU.LABS\NoVRC\labs-backup 에 저장하고, 끄면 정확히 그 값으로 되돌린다.
    /// 켜짐 여부는 저장한 설정이 아니라 실제 시스템 상태로 판단한다. 제거 프로그램(--cleanup) · '모두 되돌리기' · novrc labs revert 로 모두 되돌림.
    /// 자체 시험(NOVRC_TESTROOT)에서는 임시 파일 · HKCU\Software\NowTest\NoVRC · 가짜 방화벽만 쓴다.
    /// </summary>
    public static class SysLabs
    {
        public static readonly string[] Ids = { "hosts", "firewall", "ifeo" };
        static string TestRoot => Environment.GetEnvironmentVariable("NOVRC_TESTROOT");
        static bool Test => !string.IsNullOrEmpty(TestRoot);
        public const string TestKey = @"Software\NowTest\NoVRC";

        public static string BackupDir => Test ? Path.Combine(TestRoot, "labs-backup")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NAMU.LABS", "NoVRC", "labs-backup");
        static string Bak(string name) => Path.Combine(BackupDir, name);

        /// <summary>이름 (한국어 그대로, 보일 때 번역)</summary>
        public static string Name(string id) => id == "hosts" ? "🧪 hosts 파일로 VRChat 사이트 · 서버 막기"
            : id == "firewall" ? "🧪 방화벽으로 VRChat 인터넷 막기" : "🧪 VRChat.exe 실행 자체를 막기 (IFEO)";
        public static string Desc(string id) => id == "hosts" ? "vrchat.com · api.vrchat.cloud 등 VRChat 도메인을 hosts 파일에서 0.0.0.0 으로 보내, 이 PC 의 브라우저 · 앱이 VRChat 사이트와 서버에 닿지 못하게 합니다."
            : id == "firewall" ? "Steam · Meta 라이브러리의 VRChat 프로그램만 나가는 연결을 Windows 방화벽 규칙으로 막습니다. 방화벽 자체는 켜거나 끄지 않습니다."
            : "Windows 가 VRChat.exe 를 시작하려 하면 NoVRC 가 대신 불려, VRChat 이 아예 켜지지 않습니다 (가드가 끄기까지의 1초도 없음).";

        public static bool IsOn(string id) { try { return id == "hosts" ? HostsOn : id == "firewall" ? FirewallOn : IfeoOn; } catch { return false; } }
        public static bool AnyOn => Ids.Any(IsOn);

        /// <summary>켜기 · 끄기 (관리자 권한으로 불려야 함). 실패하면 이유, 성공하면 null</summary>
        public static string Set(string id, bool on)
        {
            try
            {
                string err = id == "hosts" ? (on ? HostsOnDo() : HostsOff()) : id == "firewall" ? (on ? FirewallOnDo() : FirewallOff()) : id == "ifeo" ? (on ? IfeoOnDo() : IfeoOff()) : "?";
                if (err == null)
                {
                    Kit.Set("lab." + id, on);
                    Activity.Add("lab", string.Format(on ? "실험실 › {0} 켬" : "실험실 › {0} 끄고 원래대로 되돌림", id));
                }
                else Kit.Log("실험실 " + id + (on ? " 켜기" : " 끄기") + " 실패: " + err);
                return err;
            }
            catch (Exception ex) { Kit.Log("실험실 " + id + " 실패: " + ex); return ex.Message; }
        }

        /// <summary>켜져 있는 것을 모두 원래대로. 실패한 것의 이유 목록</summary>
        public static List<string> RevertAll()
        {
            var bad = new List<string>();
            foreach (var id in Ids)
                if (IsOn(id) || File.Exists(Bak(id + ".state"))) { var e = Set(id, false); if (e != null) bad.Add(id + ": " + e); }
            return bad;
        }

        // ── 공통: 백업 상태 파일 ──
        static void WriteState(string id, IEnumerable<string> lines) { Directory.CreateDirectory(BackupDir); File.WriteAllLines(Bak(id + ".state"), lines, new UTF8Encoding(false)); }
        static string[] ReadState(string id) => File.Exists(Bak(id + ".state")) ? File.ReadAllLines(Bak(id + ".state"), Encoding.UTF8) : null;
        static void DropState(string id) { try { File.Delete(Bak(id + ".state")); } catch { } }
        static string B64(string s) => s == null ? "-" : Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
        static string UnB64(string s) => s == "-" ? null : Encoding.UTF8.GetString(Convert.FromBase64String(s));

        // ═════════ hosts ═════════
        public static readonly string[] Domains =
        {
            "vrchat.com", "www.vrchat.com", "hello.vrchat.com", "help.vrchat.com", "docs.vrchat.com", "creators.vrchat.com",
            "ask.vrchat.com", "feedback.vrchat.com", "assets.vrchat.com", "store.vrchat.com", "status.vrchat.com",
            "vrchat.cloud", "api.vrchat.cloud", "files.vrchat.cloud", "pipeline.vrchat.cloud", "vrchat.net", "www.vrchat.net", "vrch.at",
        };
        const string Begin = "# >>> NoVRC Labs: VRChat block (added by NoVRC; removed when turned off) >>>";
        const string End = "# <<< NoVRC Labs <<<";
        public static string HostsPath => Test ? Path.Combine(TestRoot, "hosts")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");
        // 바이트를 그대로 보존 (원래 인코딩 · 줄바꿈이 무엇이든)
        static readonly Encoding Raw = Encoding.GetEncoding(28591);

        static bool HostsOn => File.Exists(HostsPath) && File.ReadAllText(HostsPath, Raw).Contains(Begin);

        /// <summary>덧붙일 글 (원래 파일이 줄바꿈으로 끝나지 않으면 앞에 줄바꿈)</summary>
        public static string HostsBlock(string original)
        {
            var sb = new StringBuilder();
            if (original.Length > 0 && !original.EndsWith("\n")) sb.Append("\r\n");
            sb.Append(Begin).Append("\r\n");
            foreach (var d in Domains) sb.Append("0.0.0.0 ").Append(d).Append("\r\n").Append(":: ").Append(d).Append("\r\n");
            sb.Append(End).Append("\r\n");
            return sb.ToString();
        }

        static string HostsOnDo()
        {
            if (HostsOn) return null;
            var p = HostsPath;
            bool existed = File.Exists(p);
            var before = existed ? File.ReadAllText(p, Raw) : "";
            var add = HostsBlock(before);
            Directory.CreateDirectory(BackupDir);
            if (existed)
            {
                // 손으로 되살릴 때를 위한 원본 복사본 (읽기 전용 속성은 복사본에서 뺌)
                var bk = Bak("hosts.before");
                if (File.Exists(bk)) File.SetAttributes(bk, FileAttributes.Normal);
                File.Copy(p, bk, true);
                File.SetAttributes(bk, FileAttributes.Normal);
            }
            WriteState("hosts", new[] { existed ? "1" : "0", B64(add) });
            WriteKeepAttr(p, before + add);
            FlushDns();
            return HostsOn ? null : I18n.T("hosts 파일에 쓰지 못했습니다");
        }

        static string HostsOff()
        {
            var p = HostsPath;
            var st = ReadState("hosts");
            if (File.Exists(p))
            {
                var now = File.ReadAllText(p, Raw);
                string add = st != null && st.Length >= 2 ? UnB64(st[1]) : null;
                string after;
                int i = add != null ? now.LastIndexOf(add, StringComparison.Ordinal) : -1;
                if (i >= 0) after = now.Remove(i, add.Length);   // 덧붙인 글만 정확히 빼면 원래 바이트 그대로
                else after = StripBlock(now);                     // 그 사이 누가 고쳤으면: 표시 줄 사이만 뺌
                if (after != now)
                {
                    if (after.Length == 0 && st != null && st[0] == "0") File.Delete(p);
                    else WriteKeepAttr(p, after);
                    FlushDns();
                }
            }
            if (HostsOn) return I18n.T("hosts 파일에서 NoVRC 줄을 빼지 못했습니다");
            DropState("hosts"); try { var bk = Bak("hosts.before"); if (File.Exists(bk)) { File.SetAttributes(bk, FileAttributes.Normal); File.Delete(bk); } } catch { }
            return null;
        }

        /// <summary>표시 줄(Begin~End)과 그 사이 줄만 뺌</summary>
        public static string StripBlock(string text)
        {
            int b = text.IndexOf(Begin, StringComparison.Ordinal);
            while (b >= 0)
            {
                int e = text.IndexOf(End, b, StringComparison.Ordinal);
                int stop = e < 0 ? text.Length : e + End.Length;
                if (stop < text.Length && text[stop] == '\r') stop++;
                if (stop < text.Length && text[stop] == '\n') stop++;
                text = text.Remove(b, stop - b);
                b = text.IndexOf(Begin, StringComparison.Ordinal);
            }
            return text;
        }

        static void WriteKeepAttr(string p, string text)
        {
            var attr = File.Exists(p) ? File.GetAttributes(p) : FileAttributes.Normal;
            if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(p, attr & ~FileAttributes.ReadOnly);
            try
            {
                // 먼저 자리를 늘려 보고(공간이 없으면 여기서 멈춤, 원래 글은 그대로) 덮어쓴 다음 남는 끝을 자른다
                var b = Raw.GetBytes(text);
                using (var f = new FileStream(p, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
                {
                    long old = f.Length; if (b.Length > old) try { f.SetLength(b.Length); } catch { f.SetLength(old); throw; }
                    f.Write(b, 0, b.Length); f.Flush(true); f.SetLength(b.Length);
                }
            }
            finally { if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(p, attr); }
        }

        static void FlushDns() { if (!Test) try { Kit.Run("ipconfig.exe", "/flushdns", out _, 15000); } catch { } }

        // ═════════ 방화벽 ═════════
        const string RulePrefix = "NoVRC Labs - Block VRChat";
        /// <summary>규칙을 걸 VRChat 프로그램 경로: 모든 Steam 라이브러리 · Oculus 라이브러리의 VRChat 자리 (지금 없어도 나중에 설치되면 막힘)</summary>
        public static List<string> FirewallPrograms()
        {
            var l = new List<string>();
            foreach (var lib in Targets.SteamLibraries())
            {
                var d = Path.Combine(lib, @"steamapps\common\VRChat");
                l.Add(Path.Combine(d, "VRChat.exe")); l.Add(Path.Combine(d, "start_protected_game.exe"));
            }
            foreach (var lib in Targets.OculusLibraries()) l.Add(Path.Combine(lib, @"Software\vrchat-vrchat\VRChat.exe"));
            if (l.Count == 0) l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steamapps\common\VRChat\VRChat.exe"));
            return l.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>시험용 가짜 방화벽 (규칙 이름 → 프로그램)</summary>
        public static Dictionary<string, string> FakeRules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static bool RuleExists(string name)
        {
            if (Test) return FakeRules.ContainsKey(name);
            dynamic pol = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            try { return pol.Rules.Item(name) != null; } catch { return false; }
        }
        static void AddRule(string name, string program)
        {
            if (Test) { FakeRules[name] = program; return; }
            dynamic pol = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            dynamic r = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
            r.Name = name;
            r.Description = "NoVRC 실험실 — VRChat 의 나가는 연결 차단 (NoVRC 에서 끄면 지워짐)";
            r.ApplicationName = program;
            r.Direction = 2;          // NET_FW_RULE_DIR_OUT
            r.Action = 0;             // NET_FW_ACTION_BLOCK
            r.Profiles = 0x7FFFFFFF;  // 모든 프로필
            r.Grouping = "NoVRC";
            r.Enabled = true;
            pol.Rules.Add(r);
        }
        static void RemoveRule(string name)
        {
            if (Test) { FakeRules.Remove(name); return; }
            dynamic pol = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            pol.Rules.Remove(name);
        }

        static bool FirewallOn { get { var st = ReadState("firewall"); return st != null && st.Any(n => n.Length > 0 && RuleExists(n.Split('\t')[0])); } }

        static string FirewallOnDo()
        {
            if (FirewallOn) return null;
            var made = new List<string>();
            int n = 0;
            try
            {
                foreach (var prog in FirewallPrograms())
                {
                    string name;
                    do name = RulePrefix + " (" + (++n) + ")"; while (RuleExists(name));   // 다른 규칙과 이름이 겹치지 않게
                    made.Add(name + "\t" + prog);
                    WriteState("firewall", made);   // 하나 만들 때마다 기록 (중간에 실패해도 지울 수 있게)
                    AddRule(name, prog);
                }
            }
            catch (Exception ex) { FirewallOff(); return ex.Message; }
            return FirewallOn ? null : I18n.T("방화벽 규칙을 만들지 못했습니다");
        }

        static string FirewallOff()
        {
            var st = ReadState("firewall");
            if (st == null) return null;
            var left = new List<string>();
            foreach (var line in st.Where(x => x.Length > 0))
            {
                var name = line.Split('\t')[0];
                if (!name.StartsWith(RulePrefix)) continue;   // NoVRC 가 만든 이름만
                try { if (RuleExists(name)) RemoveRule(name); } catch { }
                if (RuleExists(name)) left.Add(line);
            }
            if (left.Count > 0) { WriteState("firewall", left); return I18n.F("방화벽 규칙 {0}개를 지우지 못했습니다", left.Count); }
            DropState("firewall");
            return null;
        }

        // ═════════ IFEO (실행 자체 막기) ═════════
        const string IfeoSub = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\VRChat.exe";
        public static string IfeoDebugger => "\"" + Kit.ExePath + "\" --ifeo-block";

        /// <summary>64비트 · 32비트 레지스트리 양쪽 (시험 때는 HKCU 임시 키 하나)</summary>
        static IEnumerable<(string view, RegistryKey root, string sub)> IfeoPlaces()
        {
            if (Test) { yield return ("test", RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default), TestKey + @"\IFEO\VRChat.exe"); yield break; }
            yield return ("64", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64), IfeoSub);
            if (Environment.Is64BitOperatingSystem) yield return ("32", RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32), IfeoSub);
        }

        static bool IsOurs(object v) => v is string s && s.IndexOf("--ifeo-block", StringComparison.OrdinalIgnoreCase) >= 0 && s.IndexOf("NoVRC", StringComparison.OrdinalIgnoreCase) >= 0;

        static bool IfeoOn
        {
            get
            {
                foreach (var (view, root, sub) in IfeoPlaces())
                    using (root) using (var k = root.OpenSubKey(sub)) if (IsOurs(k?.GetValue("Debugger"))) return true;
                return false;
            }
        }

        static string IfeoOnDo()
        {
            if (IfeoOn) return null;
            var st = new List<string>();
            foreach (var (view, root, sub) in IfeoPlaces())
                using (root)
                {
                    bool keyExisted; object old = null; RegistryValueKind kind = RegistryValueKind.String;
                    using (var k = root.OpenSubKey(sub))
                    {
                        keyExisted = k != null;
                        if (k != null && k.GetValueNames().Contains("Debugger", StringComparer.OrdinalIgnoreCase)) { old = k.GetValue("Debugger", null, RegistryValueOptions.DoNotExpandEnvironmentNames); kind = k.GetValueKind("Debugger"); }
                    }
                    // view | 키가 있었나 | Debugger 가 있었나 | 종류 | 이전 값
                    st.Add(string.Join("|", view, keyExisted ? "1" : "0", old != null ? "1" : "0", kind.ToString(), B64(old?.ToString())));
                }
            WriteState("ifeo", st);   // 바꾸기 전에 먼저 기록
            foreach (var (view, root, sub) in IfeoPlaces())
                using (root) using (var k = root.CreateSubKey(sub)) k.SetValue("Debugger", IfeoDebugger, RegistryValueKind.String);
            return IfeoOn ? null : I18n.T("레지스트리에 쓰지 못했습니다");
        }

        static string IfeoOff()
        {
            var st = ReadState("ifeo");
            var byView = (st ?? new string[0]).Select(l => l.Split('|')).Where(a => a.Length >= 5).ToDictionary(a => a[0]);
            foreach (var (view, root, sub) in IfeoPlaces())
                using (root)
                {
                    using (var k = root.OpenSubKey(sub, true))
                    {
                        if (k == null) continue;
                        byView.TryGetValue(view, out var a);
                        if (a != null && a[2] == "1")
                        {
                            // 원래 Debugger 값으로 (종류까지 그대로)
                            var kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), a[3]);
                            k.SetValue("Debugger", UnB64(a[4]) ?? "", kind == RegistryValueKind.ExpandString ? kind : RegistryValueKind.String);
                        }
                        else if (IsOurs(k.GetValue("Debugger"))) k.DeleteValue("Debugger", false);
                    }
                    // 원래 없던 키면, 비어 있을 때만 키도 지움
                    bool created = byView.TryGetValue(view, out var b) ? b[1] == "0" : false;
                    if (created)
                        using (var k = root.OpenSubKey(sub))
                            if (k != null && k.ValueCount == 0 && k.SubKeyCount == 0) { k.Close(); root.DeleteSubKey(sub, false); }
                }
            if (IfeoOn) return I18n.T("레지스트리를 원래대로 되돌리지 못했습니다");
            DropState("ifeo");
            return null;
        }

        /// <summary>NoVRC.exe --ifeo-block &lt;VRChat 경로&gt; ... — Windows 가 VRChat.exe 대신 부름. 막았다고 남기고 끝냄</summary>
        public static int IfeoBlocked(string[] args)
        {
            var target = args.Length > 1 ? args[1] : "VRChat.exe";
            try
            {
                Days.Tried(); Days.Save(true);
                Activity.Add("kill", string.Format("VRChat 실행을 시작 전에 막았습니다 ({0})", Path.GetFileName(target)));
                Kit.Set("stat.kills", Kit.GetNum("stat.kills", 0) + 1);
            }
            catch { }
            return 1;
        }

        // ── 경고 창 내용 ──
        public static string Warning(string id)
        {
            switch (id)
            {
                case "hosts":
                    return I18n.F("바꾸는 것: {0} 파일 끝에 VRChat 도메인 {1}개를 0.0.0.0 · :: 로 보내는 줄을 덧붙입니다 (vrchat.com · api.vrchat.cloud 등, '# >>> NoVRC Labs' 표시 줄 사이). 바꾸기 전 파일은 {2} 에 복사해 둡니다.", HostsPath, Domains.Length, BackupDir)
                        + "\n\n" + I18n.T("생길 수 있는 문제: 이 PC 의 모든 브라우저 · 앱에서 VRChat 사이트가 열리지 않습니다. 잠시 허용 · 하루 허용 시간에도 막힙니다. 보안 프로그램이 'hosts 파일이 바뀌었다'고 알릴 수 있습니다. 브라우저의 보안 DNS(DoH) · VPN 을 쓰면 hosts 를 건너뛸 수 있습니다.")
                        + "\n\n" + I18n.T("되돌리는 법: 이 스위치를 끄거나 설정 › 실험실 › 모두 되돌리기 (NoVRC 를 제거할 때도 저절로). 덧붙인 줄만 정확히 빼서 원래 파일 그대로 돌아갑니다.");
                case "firewall":
                    return I18n.F("바꾸는 것: Windows 방화벽에 나가는 연결 차단 규칙을 {0}개 추가합니다 (이름 '{1} (번호)', 그룹 NoVRC). 대상은 Steam · Meta 라이브러리의 VRChat 폴더 안 VRChat.exe · start_protected_game.exe 뿐입니다. 방화벽을 켜거나 끄거나 다른 규칙을 바꾸지 않습니다.", FirewallPrograms().Count, RulePrefix)
                        + "\n\n" + I18n.T("생길 수 있는 문제: 그 자리의 VRChat 은 인터넷에 붙지 못합니다 (잠시 허용 · 하루 허용 시간에도). 다른 폴더에 설치한 VRChat 은 막지 못하고, 방화벽이 꺼져 있으면 효과가 없습니다. 회사 · 학교 PC 는 정책 때문에 규칙이 무시될 수 있습니다.")
                        + "\n\n" + I18n.T("되돌리는 법: 이 스위치를 끄거나 설정 › 실험실 › 모두 되돌리기 (NoVRC 를 제거할 때도 저절로). NoVRC 가 만든 이름의 규칙만 지웁니다.");
                default:
                    return I18n.F("바꾸는 것: 레지스트리 HKLM\\{0} 의 Debugger 값을 {1} 로 정합니다 (64비트 · 32비트 양쪽). 그러면 Windows 가 VRChat.exe 대신 NoVRC 를 불러, VRChat 이 시작 전에 막힙니다. 원래 값(없으면 없음)은 {2} 에 저장합니다.", IfeoSub, IfeoDebugger, BackupDir)
                        + "\n\n" + I18n.T("생길 수 있는 문제: 이름이 VRChat.exe 인 프로그램은 모두 실행되지 않습니다 (잠시 허용 · 하루 허용 시간에도). 보안 프로그램이 이 값을 의심스럽다고 알리거나 지울 수 있습니다. NoVRC 를 다른 폴더로 옮기면 VRChat.exe 를 실행할 때 '파일을 찾을 수 없음' 오류가 납니다 — 되돌리기 전에 옮기지 마세요.")
                        + "\n\n" + I18n.T("되돌리는 법: 이 스위치를 끄거나 설정 › 실험실 › 모두 되돌리기 (NoVRC 를 제거할 때도 저절로). 원래 값으로 정확히 되돌리고, NoVRC 가 만든 빈 키는 지웁니다.");
            }
        }
    }
}
