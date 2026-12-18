using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using NowKit;

namespace NoVRC
{
    /// <summary>novrc selftest — 임시 폴더 · 임시 레지스트리(HKCU\Software\NoVRC-selftest)에 가짜 VRChat 을 만들어 시험. 실제 VRChat 은 건드리지 않음</summary>
    static class SelfTest
    {
        public static int Run()
        {
            var root = Path.Combine(Path.GetTempPath(), "NoVRC-selftest-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Environment.SetEnvironmentVariable("NOVRC_TESTROOT", root);
            int fail = 0;
            int me = Process.GetCurrentProcess().Id;
            bool other = Process.GetProcessesByName("NoVRC").Any(p => p.Id != me);
            void Check(string name, bool ok) { Cli.Out((ok ? "PASS " : "FAIL ") + name); if (!ok) fail++; }
            string P(string rel) => Path.Combine(root, rel);
            void F(string rel) { var p = P(rel); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, "x"); }
            var procs = new List<Process>();
            double kills0 = Kit.GetNum("stat.kills", 0), dels0 = Kit.GetNum("stat.deletes", 0);
            var keep = new[] { "hist.install", "hist.run", "hist.minutes", "hist.installFrom", "hist.runFrom", "grp.vr", "grp.addon", "grp.tools", "pin.hash", "pin.salt", "pin.fail", "pin.failUntil", "lab.watchdog", "lab.watchdog.clean", "lab.hosts", "lab.firewall", "lab.ifeo" }.Concat(Apps.All.Select(x => "app." + x.Id)).ToDictionary(k => k, Kit.GetRaw);
            foreach (var k in keep.Keys) Kit.Set(k, null);
            Activity.Off = true;
            try
            {
                // ── 시간표 · 비밀번호 · 실험실 판단 ──
                var mon = new DateTime(2026, 12, 14);   // 월요일
                Check("시간표: 평일 09~18 (월 10시 막음 · 월 20시 · 토 10시 안 막음)", Protect.InSchedule(mon.AddHours(10), "1111100", 540, 1080) && !Protect.InSchedule(mon.AddHours(20), "1111100", 540, 1080) && !Protect.InSchedule(mon.AddDays(5).AddHours(10), "1111100", 540, 1080));
                Check("시간표: 자정 넘김 22~07 은 시작한 날의 요일로 (금 23시 · 토 3시 막음, 토 23시 · 일 3시 안 막음)", Protect.InSchedule(mon.AddDays(4).AddHours(23), "1111100", 1320, 420) && Protect.InSchedule(mon.AddDays(5).AddHours(3), "1111100", 1320, 420) && !Protect.InSchedule(mon.AddDays(5).AddHours(23), "1111100", 1320, 420) && !Protect.InSchedule(mon.AddDays(6).AddHours(3), "1111100", 1320, 420));
                Check("시간표: 시작 = 끝이면 그 요일 하루 종일", Protect.InSchedule(mon.AddHours(0.5), "1000000", 0, 0) && !Protect.InSchedule(mon.AddDays(1), "1000000", 0, 0));
                Protect.SetPin("4821");
                Check("잠금 비밀번호: 맞는 것만 통과 · 평문 저장 안 함", Protect.CheckPin("4821") && !Protect.CheckPin("4822") && !Protect.CheckPin("") && !Kit.Get("pin.hash", "").Contains("4821"));
                for (int i = 0; i < 5; i++) Protect.TryPin("0000");
                Check("잠금 비밀번호: 5번 틀리면 맞는 비밀번호도 잠시 거절", Protect.TryPin("4821") != null);
                Kit.Set("pin.failUntil", null);
                Protect.SetPin(null);
                Check("잠금 비밀번호 없애기", !Protect.HasPin && Protect.CheckPin("아무거나"));
                Check("실험실 › 웹 탭: 제목 · 브라우저 판단 (NoVRC 페이지는 제외)", Labs.IsVrcTitle("VRChat - Home - Chrome") && Labs.IsVrcTitle("Login | vrchat") && !Labs.IsVrcTitle("kgy9948/NoVRC: VRChat 차단") && !Labs.IsVrcTitle("YouTube") && Labs.IsBrowser("msedge") && Labs.IsBrowser("Chrome") && !Labs.IsBrowser("explorer"));
                Labs.Watchdog = true; Kit.Set("lab.watchdog.clean", 1234.0);
                Check("실험실 › 자기 보호: 강제로 꺼졌을 때만 다시 켬 (정상 종료 · 다른 NoVRC · 꺼짐이면 안 켬)", Labs.ShouldRestart(999, false) && !Labs.ShouldRestart(1234, false) && !Labs.ShouldRestart(999, true));
                Labs.Watchdog = false;
                Check("실험실 › 자기 보호: 꺼져 있으면 안 켬", !Labs.ShouldRestart(999, false));

                // ── 가짜 설치 ──
                F(@"Steam\steamapps\common\VRChat\VRChat_Data\a.bin");
                F(@"Steam\steamapps\appmanifest_438100.acf");
                F(@"Steam\steamapps\common\OtherGame\game.exe");
                F(@"Steam\steamapps\appmanifest_730.acf");
                Directory.CreateDirectory(P("Lib2"));
                File.WriteAllText(P(@"Steam\steamapps\libraryfolders.vdf"), "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + P("Steam").Replace(@"\", @"\\") + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + P("Lib2").Replace(@"\", @"\\") + "\"\n\t}\n}\n");
                F(@"Lib2\steamapps\downloading\438100\chunk");
                F(@"Lib2\steamapps\shadercache\438100\s");
                F(@"Steam\userdata\123\438100\remote\cfg");
                F(@"Steam\userdata\123\730\remote\cfg");
                F(@"Oculus\Software\vrchat-vrchat\VRChat.exe");
                F(@"Oculus\Software\other-game\Other.exe");
                F(@"Custom\VRChatX\VRChat.exe");
                F(@"Profile\AppData\LocalLow\VRChat\VRChat\Cache-WindowsPlayer\c");
                F(@"Temp\VRChat\t");
                F(@"Desktop\VRChat.url"); F(@"Desktop\Other.url");
                F(@"Pictures\VRChat\2026-12\p.png");
                F(@"LocalAppData\VRChatCreatorCompanion\settings.json");
                F(@"LocalAppData\Programs\VCCx\CreatorCompanion.exe");
                string R(string p) => Targets.RegRoot(p);
                Reg.SetForTest(R(@"HKCU\Software\VRChat\VRChat"), "x", "1");
                Reg.SetForTest(R(@"HKCU\Software\Classes\VRChat\shell\open\command"), null, "\"" + P(@"Custom\VRChatX\launch.exe") + "\" \"%1\"");
                Reg.SetForTest(R(@"HKLM\SOFTWARE\Classes\VRChat"), null, "URL:VRChat");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VCC"), "DisplayName", "VRChat Creator Companion");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VCC"), "InstallLocation", P(@"LocalAppData\Programs\VCCx"));
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Other"), "DisplayName", "Other App");
                Reg.SetForTest(R(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 438100"), "DisplayName", "VRChat");
                F(@"Desktop\VRChat Creator Companion.lnk");
                Reg.SetForTest(R(@"HKCU\Software\Other"), "x", "1");

                // ── 실험실 › 시스템 차단 (임시 hosts · HKCU\Software\NowTest\NoVRC · 가짜 방화벽만) ──
                {
                    var raw = Encoding.GetEncoding(28591);
                    var hp = SysLabs.HostsPath;
                    var orig = raw.GetBytes("# copyright\r\n127.0.0.1 localhost\n# \u00E9\u00C0 end");   // 줄바꿈 없이 끝남 · 비 ASCII 바이트
                    File.WriteAllBytes(hp, orig);
                    File.SetAttributes(hp, FileAttributes.ReadOnly);
                    var e1 = SysLabs.Set("hosts", true);
                    var txt = File.ReadAllText(hp, raw);
                    Check("실험실 › hosts: 켜면 VRChat 도메인 줄 덧붙임 · 원본 복사본 저장", e1 == null && SysLabs.IsOn("hosts") && txt.Contains("0.0.0.0 api.vrchat.cloud") && txt.Contains(":: vrchat.com") && txt.StartsWith("# copyright") && File.Exists(Path.Combine(SysLabs.BackupDir, "hosts.before")));
                    var e2 = SysLabs.Set("hosts", false);
                    Check("실험실 › hosts: 끄면 바이트까지 정확히 원래대로 · 읽기 전용 속성 유지 · 백업 정리", e2 == null && !SysLabs.IsOn("hosts") && File.ReadAllBytes(hp).SequenceEqual(orig) && (File.GetAttributes(hp) & FileAttributes.ReadOnly) != 0 && !File.Exists(Path.Combine(SysLabs.BackupDir, "hosts.state")) && !File.Exists(Path.Combine(SysLabs.BackupDir, "hosts.before")));
                    var e2b = SysLabs.Set("hosts", true);
                    File.SetAttributes(hp, FileAttributes.Normal);
                    File.WriteAllText(hp, File.ReadAllText(hp, raw).Replace("127.0.0.1 localhost", "127.0.0.1 localhost\r\n10.0.0.1 nas") + "1.2.3.4 other\r\n", raw);
                    SysLabs.Set("hosts", false);
                    var t2 = File.ReadAllText(hp, raw);
                    Check("실험실 › hosts: 그 사이 다른 줄이 생겨도 NoVRC 줄만 빼고 남의 줄은 남김", e2b == null && !SysLabs.IsOn("hosts") && !t2.Contains("vrchat") && t2.Contains("10.0.0.1 nas") && t2.Contains("1.2.3.4 other"));

                    SysLabs.FakeRules.Clear();
                    SysLabs.FakeRules["NoVRC Labs - Block VRChat (1)"] = @"C:\someone-else.exe";
                    SysLabs.FakeRules["Other rule"] = @"C:\x.exe";
                    var progs = SysLabs.FirewallPrograms();
                    var e3 = SysLabs.Set("firewall", true);
                    Check("실험실 › 방화벽: 모든 라이브러리의 VRChat 자리에 규칙 · 이름이 겹치면 다음 번호", e3 == null && SysLabs.IsOn("firewall") && progs.Count >= 3 && progs.All(x => SysLabs.FakeRules.ContainsValue(x)) && SysLabs.FakeRules["NoVRC Labs - Block VRChat (1)"] == @"C:\someone-else.exe" && progs.Any(x => x.StartsWith(P("Lib2"))) && progs.All(x => x.IndexOf("VRChat", StringComparison.OrdinalIgnoreCase) >= 0));
                    var e4 = SysLabs.Set("firewall", false);
                    Check("실험실 › 방화벽: 끄면 NoVRC 가 만든 규칙만 지움", e4 == null && !SysLabs.IsOn("firewall") && SysLabs.FakeRules.Count == 2 && SysLabs.FakeRules.ContainsKey("Other rule"));

                    var ik = SysLabs.TestKey + @"\IFEO\VRChat.exe";
                    using (var k = Registry.CurrentUser.CreateSubKey(ik)) { k.SetValue("Debugger", @"%SystemRoot%\old.exe", RegistryValueKind.ExpandString); k.SetValue("Other", 5, RegistryValueKind.DWord); }
                    var e5 = SysLabs.Set("ifeo", true);
                    bool ours; using (var k = Registry.CurrentUser.OpenSubKey(ik)) ours = (k.GetValue("Debugger") as string ?? "").Contains("--ifeo-block");
                    var e6 = SysLabs.Set("ifeo", false);
                    bool back; using (var k = Registry.CurrentUser.OpenSubKey(ik)) back = k.GetValueKind("Debugger") == RegistryValueKind.ExpandString && (string)k.GetValue("Debugger", null, RegistryValueOptions.DoNotExpandEnvironmentNames) == @"%SystemRoot%\old.exe" && (int)k.GetValue("Other") == 5;
                    Check("실험실 › IFEO: 켜면 Debugger = NoVRC --ifeo-block, 끄면 원래 값 · 종류 그대로", e5 == null && e6 == null && ours && back && !SysLabs.IsOn("ifeo"));
                    Registry.CurrentUser.DeleteSubKeyTree(ik, false);
                    var e7 = new[] { SysLabs.Set("ifeo", true), SysLabs.Set("hosts", true), SysLabs.Set("firewall", true) };
                    foreach (var x in e7) if (x != null) Cli.Err("  " + x);
                    bool allOn = SysLabs.Ids.All(SysLabs.IsOn);
                    var bad = SysLabs.RevertAll();
                    bool keyGone; using (var k = Registry.CurrentUser.OpenSubKey(ik)) keyGone = k == null;
                    Check("실험실 › 모두 되돌리기: 셋 다 끔 · 원래 없던 IFEO 키는 지움 · 백업 상태 파일 정리", allOn && bad.Count == 0 && !SysLabs.AnyOn && keyGone && !File.ReadAllText(hp, raw).Contains("vrchat") && !Directory.EnumerateFiles(SysLabs.BackupDir, "*.state").Any());
                    Check("실험실 › IFEO 로 불렸을 때: 막았다고 남기고 1 로 끝냄", SysLabs.IfeoBlocked(new[] { "--ifeo-block", @"C:\X\VRChat.exe" }) == 1);
                }

                // ── 마지막 설치 · 실행 ──
                F(@"Steam\userdata\123\config\localconfig.vdf");
                File.WriteAllText(P(@"Steam\userdata\123\config\localconfig.vdf"), "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n\t\t\t\t\t\"730\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1799999999\"\n\t\t\t\t\t}\n\t\t\t\t\t\"438100\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"cloud\"\n\t\t\t\t\t\t{\n\t\t\t\t\t\t\t\"last_sync_state\"\t\t\"synchronized\"\n\t\t\t\t\t\t}\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1765000000\"\n\t\t\t\t\t\t\"Playtime\"\t\t\"125\"\n\t\t\t\t\t}\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n");
                F(@"Profile\AppData\LocalLow\VRChat\VRChat\output_log_2026-12-01_10-00-00.txt");
                var logT = DateTime.Now.AddHours(-1);
                File.SetLastWriteTime(P(@"Profile\AppData\LocalLow\VRChat\VRChat\output_log_2026-12-01_10-00-00.txt"), logT);
                var instT = new DateTime(2026, 12, 1, 9, 0, 0);
                Directory.SetCreationTime(P(@"Steam\steamapps\common\VRChat"), instT);
                foreach (var d in new[] { @"Oculus\Software\vrchat-vrchat", @"Custom\VRChatX" }) Directory.SetCreationTime(P(d), instT.AddHours(-1));
                File.SetCreationTime(P(@"Steam\steamapps\appmanifest_438100.acf"), instT);
                var h1 = History.Read();
                Check("마지막 실행 = 로그 시각 (Steam LastPlayed 보다 최근) · 다른 게임 LastPlayed 무시 · 플레이 125분", h1.Run != null && Math.Abs((h1.Run.Value - logT).TotalSeconds) < 2 && h1.PlayMinutes == 125 && History.SteamApp(File.ReadAllText(P(@"Steam\userdata\123\config\localconfig.vdf")), "438100").played == 1765000000);
                Check("마지막 설치 = 설치 폴더 · 기록이 만들어진 시각", h1.Install != null && Math.Abs((h1.Install.Value - instT).TotalSeconds) < 2);

                // ── 찾기 ──
                var libs = Targets.SteamLibraries();
                Check("Steam 라이브러리 2곳 (libraryfolders.vdf)", libs.Count == 2);
                var game = Targets.Game();
                Check("게임 대상: Steam 폴더 · 설치 기록 · 받는 중 · 셰이더 · Meta · vrchat:// 폴더", game.Count == 6 && game.Any(x => x.Path.EndsWith(@"common\VRChat")) && game.Any(x => x.Path.EndsWith("vrchat-vrchat")) && game.Any(x => x.Path.EndsWith("VRChatX")));
                Check("다른 게임은 대상 아님", !game.Any(x => x.Path.Contains("OtherGame") || x.Path.Contains("other-game") || x.Path.Contains("_730")));
                var all = Targets.All(false);
                Check("완전 삭제 대상에 사진 없음 (기본)", !all.Any(x => x.Kind == Kind.Photos));
                Check("완전 삭제: 기록 · 레지스트리 · 연결 · 도구 · 바로 가기 · userdata 포함", all.Any(x => x.Path.EndsWith(@"LocalLow\VRChat")) && all.Any(x => x.IsReg && x.Path.EndsWith(@"Software\VRChat")) && all.Any(x => x.Path.EndsWith(@"Classes\VRChat")) && all.Any(x => x.Path.EndsWith("VCCx")) && all.Any(x => x.Path.EndsWith("VRChat.url")) && all.Any(x => x.Path.EndsWith(@"123\438100")));
                var noTools = Targets.All(false, false);
                Check("제작 도구 끔: VCC 데이터 · 바로 가기 · 제거 항목 제외, Steam 제거 항목은 게임 쪽으로 포함", !noTools.Any(x => x.Kind == Kind.Tools || x.Path.Contains("Creator Companion") || x.Path.EndsWith("VCC")) && noTools.Any(x => x.IsReg && x.Path.EndsWith("Steam App 438100") && x.Kind == Kind.Data));
                Check("다른 앱 · 바로 가기 · 설정은 대상 아님", !all.Any(x => x.Path.Contains("Other") || x.Path.EndsWith(@"\730")));
                Check("보호 폴더는 지우지 않음 (드라이브 · steamapps\\common · 시험 루트)", !Targets.SafeToDelete(@"C:\") && !Targets.SafeToDelete(P(@"Steam\steamapps\common")) && !Targets.SafeToDelete(root) && !Targets.SafeToDelete(P("Steam")) && Targets.SafeToDelete(P(@"Steam\steamapps\common\VRChat")));

                // ── 끄기: VRChat.exe 와 VRChat 폴더 안의 launch.exe 만, 다른 곳의 launch.exe 는 그대로 ──
                var ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
                Process Spawn(string rel) { var p = P(rel); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.Copy(ping, p, true); var pr = Process.Start(new ProcessStartInfo(p, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false }); procs.Add(pr); return pr; }
                var v = Spawn(@"Steam\steamapps\common\VRChat\VRChat.exe");
                var l1 = Spawn(@"Steam\steamapps\common\VRChat\launch.exe");
                var l2 = Spawn(@"Steam\steamapps\common\OtherGame\launch.exe");
                System.Threading.Thread.Sleep(500);
                var run = Guard.Running(false);
                if (other) Cli.Out("SKIP 실행 중 찾기 · 끄기 — 다른 NoVRC 가드가 켜져 있어 가짜 VRChat 을 먼저 끕니다");
                else
                {
                    Check("실행 중 찾기: VRChat · VRChat 폴더의 launch", run.Any(x => x.Pid == v.Id) && run.Any(x => x.Pid == l1.Id) && !run.Any(x => x.Pid == l2.Id));
                    int k = Guard.KillAll(false);
                    System.Threading.Thread.Sleep(300);
                    Check("끄기: 2개 끄고 다른 게임의 launch 는 살아 있음", k >= 2 && v.HasExited && l1.HasExited && !l2.HasExited);
                }
                foreach (var p in new[] { v, l1 }) try { if (!p.HasExited) p.Kill(); p.WaitForExit(2000); } catch { }

                // ── 가드의 설치 감시 (게임만) ──
                var sw = Guard.Sweep();
                Check("설치 감시: 게임 6곳 지움", sw.Removed == 6 && sw.Failed.Count == 0 && Targets.Game().Count == 0);
                Check("설치 감시: 다른 게임 · 기록은 남음", File.Exists(P(@"Steam\steamapps\common\OtherGame\game.exe")) && File.Exists(P(@"Steam\steamapps\appmanifest_730.acf")) && Directory.Exists(P(@"Profile\AppData\LocalLow\VRChat")));

                // ── 완전 삭제 ──
                var r = Targets.Remove(Targets.All(false));
                Check("완전 삭제: 실패 없음", r.Failed.Count == 0 && r.Removed > 0);
                Check("완전 삭제 뒤 남은 VRChat 흔적 없음 (사진 제외)", Targets.All(false).Count == 0);
                Check("사진은 남음 (선택 안 함)", File.Exists(P(@"Pictures\VRChat\2026-12\p.png")));
                Check("다른 것은 남음 (다른 앱 레지스트리 · 바로 가기 · userdata\\730 · Meta 다른 게임)", Reg.Exists(R(@"HKCU\Software\Other")) && Reg.Exists(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Other")) && File.Exists(P(@"Desktop\Other.url")) && Directory.Exists(P(@"Steam\userdata\123\730")) && File.Exists(P(@"Oculus\Software\other-game\Other.exe")));
                // ── VR · 애드온 · 제작 도구 ──
                void Acf(string lib, string id, string name, string dir) { F(lib + @"\steamapps\appmanifest_" + id + ".acf"); File.WriteAllText(P(lib + @"\steamapps\appmanifest_" + id + ".acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"" + id + "\"\n\t\"name\"\t\t\"" + name + "\"\n\t\"installdir\"\t\t\"" + dir + "\"\n}\n"); F(lib + @"\steamapps\common\" + dir + @"\bin\x.dll"); }
                Acf("Lib2", "250820", "SteamVR", "SteamVR");
                Acf("Steam", "908520", "Some Other Game", "OtherSim");      // fpsVR 번호인데 이름이 다름 → 건드리면 안 됨
                F(@"Lib2\steamapps\common\SteamVR\drivers\slimevr\driver.dll");
                F(@"LocalAppData\openvr\openvrpaths.vrpath");
                F(@"PF\SlimeVR Server\slimevr.jar");
                F(@"AppData\VRCX\VRCX.sqlite3");
                F(@"PF\Unity\Hub\Editor\2022.3.22f1\Editor\Data\x");
                File.WriteAllText(P("un_slime.cmd"), "@rmdir /s /q \"" + P(@"PF\SlimeVR Server") + "\"\r\n");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\SlimeVR"), "DisplayName", "SlimeVR Server");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\SlimeVR"), "InstallLocation", P(@"PF\SlimeVR Server"));
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\SlimeVR"), "UninstallString", "\"" + P("un_slime.cmd") + "\"");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\SlimeVR"), "QuietUninstallString", "\"" + P("un_slime.cmd") + "\"");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Unity 2022"), "DisplayName", "Unity 2022.3.22f1");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Unity 2022"), "Publisher", "Unity Technologies ApS");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Unity 2022"), "InstallLocation", P(@"PF\Unity\Hub\Editor\2022.3.22f1"));
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\FakeUnity"), "DisplayName", "Unity 2021.3 Mod Tool");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\FakeUnity"), "Publisher", "Someone Else");
                Apps.UninstallList(true);
                var fs = Apps.DetectAll();
                Found Fd(string id) => fs.First(x => x.App.Id == id);
                Check("SteamVR: 설치 기록 이름이 맞아 찾음 (폴더 · 기록 · openvr 설정)", Fd("steamvr").Installed && Fd("steamvr").Dirs.Any(d => d.EndsWith(@"common\SteamVR")) && Fd("steamvr").Files.Any(t => t.Path.EndsWith("openvr")));
                Check("Steam 번호만 같고 이름이 다른 게임은 무시 (fpsVR 자리에 다른 게임)", !Fd("fpsvr").Any);
                Check("SlimeVR: 제거 목록 · 설치 폴더 · SteamVR 드라이버", Fd("slimevr").Uninstallers.Count == 1 && Fd("slimevr").Dirs.Any(d => d.EndsWith("SlimeVR Server")) && Fd("slimevr").Files.Any(t => t.Path.EndsWith(@"drivers\slimevr")));
                Check("Unity: 게시자까지 맞는 에디터만 (같은 이름의 다른 게시자 무시)", Fd("unity").Uninstallers.Count == 1 && Fd("unity").Dirs.Count == 1);
                Check("VRCX: 데이터만 남음", !Fd("vrcx").Installed && Fd("vrcx").Any);
                Check("없는 앱은 없음 (Meta · PICO · ALCOM)", !Fd("meta").Any && !Fd("pico").Any && !Fd("alcom").Any);

                Apps.SetGroup(Group.VR, true); Apps.SetGroup(Group.Addon, true); Apps.SetGroup(Group.Tools, true); foreach (var x in Apps.All) x.On = true;
                var m = Apps.BuildMatcher(Apps.Blocked, fs);
                var pv = Spawn(@"Elsewhere\vrserver.exe");                       // 이름으로
                var ps = Spawn(@"PF\SlimeVR Server\jre\bin\javaw.exe");        // 설치 폴더로
                var pa = Spawn(@"Elsewhere\AdvancedSettings.exe");               // 흔한 이름 + 폴더 밖 → 아님
                var pu = Spawn(@"Elsewhere\Unity.exe");                          // '!Unity' + 폴더 밖 → 아님
                var pu2 = Spawn(@"PF\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe");
                System.Threading.Thread.Sleep(500);
                var rr = Apps.Running(m);
                Check("실행 막기 찾기: 이름(vrserver) · 설치 폴더(SlimeVR 의 javaw) · 폴더 안 Unity", rr.Any(x => x.pid == pv.Id && x.app.Id == "steamvr") && rr.Any(x => x.pid == ps.Id && x.app.Id == "slimevr") && rr.Any(x => x.pid == pu2.Id && x.app.Id == "unity"));
                Check("흔한 이름은 폴더 밖이면 그대로 (AdvancedSettings · Unity)", !rr.Any(x => x.pid == pa.Id || x.pid == pu.Id));
                Apps.SetGroup(Group.VR, false);
                Check("묶음을 끄면 막지 않음 (VR 끔 → vrserver 제외)", !Apps.Running(Apps.BuildMatcher(Apps.Blocked, fs)).Any(x => x.pid == pv.Id));
                Apps.SetGroup(Group.VR, true);
                Apps.Get("slimevr").On = false;
                Check("앱 하나만 끄기 (SlimeVR 끔)", !Apps.Running(Apps.BuildMatcher(Apps.Blocked, fs)).Any(x => x.pid == ps.Id));
                Apps.Get("slimevr").On = true;
                foreach (var (pid, _, _) in rr) Guard.Kill(pid);
                System.Threading.Thread.Sleep(300);
                Check("끄기: 막는 것만 꺼지고 나머지는 살아 있음", pv.HasExited && ps.HasExited && pu2.HasExited && !pa.HasExited && !pu.HasExited);

                var os = Apps.Remove(Fd("slimevr"), false);
                Check("SlimeVR 지우기: 조용한 제거 프로그램 실행 + 데이터 · 드라이버 · 제거 항목 정리", !Directory.Exists(P(@"PF\SlimeVR Server")) && !Directory.Exists(P(@"Lib2\steamapps\common\SteamVR\drivers\slimevr")) && !Reg.Exists(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\SlimeVR")) && os.Failed.Count == 0);
                var ov = Apps.Remove(Apps.Detect(Apps.Get("steamvr")), false);
                Check("SteamVR 지우기: Steam 폴더 · 기록 · openvr", !Directory.Exists(P(@"Lib2\steamapps\common\SteamVR")) && !File.Exists(P(@"Lib2\steamapps\appmanifest_250820.acf")) && !Directory.Exists(P(@"LocalAppData\openvr")));
                Check("다른 게임은 남음 (fpsVR 번호의 다른 게임)", Directory.Exists(P(@"Steam\steamapps\common\OtherSim")) && File.Exists(P(@"Steam\steamapps\appmanifest_908520.acf")));
                Check("제거 명령 만들기: MSI · Inno · NSIS · Squirrel", Apps.QuietCommand(new Uninstaller { Command = "MsiExec.exe /I{12345678-1234-1234-1234-123456789ABC}" }, false)?.args == "/x {12345678-1234-1234-1234-123456789ABC} /qn /norestart"
                    && Apps.QuietCommand(new Uninstaller { Command = "\"C:\\P\\unins000.exe\"" }, false)?.args == "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"
                    && Apps.QuietCommand(new Uninstaller { Command = "C:\\Program Files\\X\\Uninstall X.exe" }, false)?.args == "/S"
                    && Apps.QuietCommand(new Uninstaller { Command = "\"C:\\U\\Update.exe\" --uninstall" }, false)?.args == "--uninstall -s"
                    && Apps.QuietCommand(new Uninstaller { Command = "\"C:\\X\\setup.exe\" /remove" }, false) == null);

                var r2 = Targets.Remove(Targets.All(true));
                Check("사진 포함 완전 삭제", r2.Removed == 1 && !Directory.Exists(P(@"Pictures\VRChat")));
                var h2 = History.Read();
                Check("다 지운 뒤에도 마지막 설치 · 실행 시각이 남음 (끈 시각이 실행으로)", h2.Install != null && Math.Abs((h2.Install.Value - instT).TotalSeconds) < 2 && h2.Run != null && (other || h2.Run.Value > logT) && h2.PlayMinutes == 125);
            }
            catch (Exception ex) { Cli.Err("ERROR " + ex); fail++; }
            finally
            {
                Activity.Off = false;
                foreach (var p in procs) try { if (!p.HasExited) p.Kill(); p.WaitForExit(2000); } catch { }
                Kit.Set("stat.kills", kills0); Kit.Set("stat.deletes", dels0);
                foreach (var kv in keep) Kit.Set(kv.Key, kv.Value);
                try { Reg.DeleteTree(@"HKCU\Software\NoVRC-selftest"); } catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(SysLabs.TestKey, false); using (var k = Registry.CurrentUser.OpenSubKey(@"Software\NowTest")) if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) { k.Close(); Registry.CurrentUser.DeleteSubKey(@"Software\NowTest", false); } } catch { }
                SysLabs.FakeRules.Clear();
                try { Directory.Delete(root, true); } catch (Exception ex) { Cli.Err("정리 실패: " + ex.Message); }
            }
            Cli.Out(fail == 0 ? "ALL PASS" : fail + " FAIL");
            return fail == 0 ? 0 : 1;
        }
    }
}
