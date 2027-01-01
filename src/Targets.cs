using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using NowKit;

namespace NoVRC
{
    public enum Kind { Game, Data, Tools, Shortcut, Photos }

    /// <summary>지울 대상 하나 — 폴더 · 파일 · 레지스트리 키</summary>
    public sealed class Target
    {
        public Kind Kind;
        public string Path;          // 파일 · 폴더 경로, 또는 레지스트리 "HKCU\..." / "HKLM\..."
        public bool IsReg, IsFile;
        public string What;          // 사람이 읽는 설명
        public bool NeedsAdmin;
        public bool Exists => IsReg ? Reg.Exists(Path) : IsFile ? File.Exists(Path) : Directory.Exists(Path);
        public long Size => IsReg ? 0 : IsFile ? (File.Exists(Path) ? new FileInfo(Path).Length : 0) : Fs.DirSize(Path);
        public override string ToString() => Path;
    }

    /// <summary>
    /// VRChat 이 놓이는 곳. 정해진 위치만 본다 (디스크 전체를 뒤지지 않음 → 백신 · 성능에 영향 없음).
    ///  · Steam: 모든 라이브러리의 steamapps\common\VRChat + appmanifest_438100 + 받는 중 · 셰이더 캐시 · 창작마당
    ///  · Meta(Oculus): 라이브러리\Software 바로 아래에서 VRChat.exe 가 든 폴더
    ///  · vrchat:// 연결이 가리키는 폴더 (다른 곳에 깐 경우)
    ///  · 기록: LocalLow\VRChat · %TEMP%\VRChat · HKCU\Software\VRChat · vrchat:// 연결
    ///  · 제작 도구(VCC), 바로 가기, 사진(선택)
    /// 다른 게임도 쓰는 EasyAntiCheat 서비스 · Steam 자체 · SteamVR 은 절대 건드리지 않는다.
    /// NOVRC_TESTROOT 가 있으면 모든 경로를 그 폴더 아래 · 레지스트리는 HKCU\Software\NoVRC-selftest 아래로 바꾼다 (자체 시험용).
    /// </summary>
    public static class Targets
    {
        public const string SteamAppId = "438100";
        public static readonly string TestRoot = Environment.GetEnvironmentVariable("NOVRC_TESTROOT");
        static bool Test => !string.IsNullOrEmpty(TestRoot);

        static string Env(Environment.SpecialFolder f, string testName) => Test ? System.IO.Path.Combine(TestRoot, testName) : Environment.GetFolderPath(f);
        static string Profile => Env(Environment.SpecialFolder.UserProfile, "Profile");
        public static string ProfileDir => Profile;
        public static string LocalAppDir => LocalApp;
        public static string AppDataDir => Test ? System.IO.Path.Combine(TestRoot, "AppData") : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static string LocalApp => Env(Environment.SpecialFolder.LocalApplicationData, "LocalAppData");
        static string Temp => Test ? System.IO.Path.Combine(TestRoot, "Temp") : System.IO.Path.GetTempPath();
        public static string RegRoot(string hive) => Test ? @"HKCU\Software\NoVRC-selftest\" + hive : hive;

        // ── Steam ──
        public static List<string> SteamLibraries()
        {
            var libs = new List<string>();
            string steam = Test ? System.IO.Path.Combine(TestRoot, "Steam") : Reg.Get(@"HKCU\Software\Valve\Steam", "SteamPath") ?? Reg.Get(@"HKLM\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            if (string.IsNullOrEmpty(steam)) return libs;
            steam = steam.Replace('/', '\\');
            libs.Add(steam);
            try
            {
                var vdf = System.IO.Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            catch (Exception ex) { Kit.Log("libraryfolders.vdf: " + ex.Message); }
            return libs.Select(l => l.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();
        }
        public static string SteamRoot => SteamLibraries().FirstOrDefault();

        public static List<string> OculusLibraries()
        {
            var r = new List<string>();
            if (Test) { var p = System.IO.Path.Combine(TestRoot, "Oculus"); if (Directory.Exists(p)) r.Add(p); return r; }
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Oculus VR, LLC\Oculus\Libraries"))
                    if (k != null) foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) { var p = s?.GetValue("OriginalPath") as string; if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) r.Add(p); }
            }
            catch { }
            return r;
        }

        /// <summary>vrchat:// 연결이 가리키는 설치 폴더 (VRChat.exe 가 실제로 있을 때만)</summary>
        public static string ProtocolDir()
        {
            foreach (var hive in new[] { @"HKCU\Software\Classes\VRChat\shell\open\command", @"HKLM\SOFTWARE\Classes\VRChat\shell\open\command" })
            {
                var cmd = Reg.Get(RegRoot(hive), null);
                if (string.IsNullOrEmpty(cmd)) continue;
                var m = Regex.Match(cmd, "^\\s*\"([^\"]+)\"|^\\s*(\\S+)");
                var exe = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                try { var d = System.IO.Path.GetDirectoryName(exe); if (d != null && IsGameDir(d)) return d; } catch { }
            }
            return null;
        }

        /// <summary>정말 VRChat 설치 폴더인가 — 엉뚱한 폴더를 지우지 않도록</summary>
        public static bool IsGameDir(string d)
        {
            if (!Directory.Exists(d)) return false;
            var name = System.IO.Path.GetFileName(d.TrimEnd('\\'));
            bool named = name.IndexOf("VRChat", StringComparison.OrdinalIgnoreCase) >= 0;
            if (Directory.Exists(System.IO.Path.Combine(d, "VRChat_Data")) || File.Exists(System.IO.Path.Combine(d, "VRChat.exe")))
                // 이름이 다르면 VRChat 것만 든 폴더여야 한다 (여러 게임을 한 폴더에 둔 경우를 지킴)
                return named || SafeFiles(d).All(f => !f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || GameExes.Contains(System.IO.Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase))
                                && SafeDirs(d).All(x => GameDirs.Contains(System.IO.Path.GetFileName(x), StringComparer.OrdinalIgnoreCase));
            return name.Equals("VRChat", StringComparison.OrdinalIgnoreCase) && d.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        static readonly string[] GameExes = { "VRChat", "launch", "start_protected_game", "UnityCrashHandler64", "UnityCrashHandler32", "EasyAntiCheat_EOS_Setup" };
        static readonly string[] GameDirs = { "VRChat_Data", "EasyAntiCheat", "MonoBleedingEdge", "Plugins", "D3D12", "Tools" };

        /// <summary>게임 설치본 (가드가 자동으로 지우는 것)</summary>
        public static List<Target> Game()
        {
            var t = new List<Target>();
            void Dir(string p, string what) { if (Directory.Exists(p)) t.Add(new Target { Kind = Kind.Game, Path = p, What = what }); }
            void Fil(string p, string what) { if (File.Exists(p)) t.Add(new Target { Kind = Kind.Game, Path = p, What = what, IsFile = true }); }
            foreach (var lib in SteamLibraries())
            {
                var sa = System.IO.Path.Combine(lib, "steamapps");
                var common = System.IO.Path.Combine(sa, @"common\VRChat");
                if (Directory.Exists(common)) t.Add(new Target { Kind = Kind.Game, Path = common, What = I18n.T("Steam 설치 폴더") });
                Fil(System.IO.Path.Combine(sa, "appmanifest_" + SteamAppId + ".acf"), I18n.T("Steam 설치 기록 (이게 없으면 Steam 이 '설치 안 됨'으로 봄)"));
                Dir(System.IO.Path.Combine(sa, @"downloading\" + SteamAppId), I18n.T("Steam 에서 받는 중인 파일"));
                Dir(System.IO.Path.Combine(sa, @"temp\" + SteamAppId), I18n.T("Steam 임시 파일"));
                Dir(System.IO.Path.Combine(sa, @"shadercache\" + SteamAppId), I18n.T("셰이더 캐시"));
                Dir(System.IO.Path.Combine(sa, @"workshop\content\" + SteamAppId), I18n.T("창작마당 파일"));
                Fil(System.IO.Path.Combine(sa, @"workshop\appworkshop_" + SteamAppId + ".acf"), I18n.T("창작마당 기록"));
            }
            foreach (var lib in OculusLibraries())
            {
                var sw = System.IO.Path.Combine(lib, "Software");
                if (Directory.Exists(sw))
                    foreach (var d in SafeDirs(sw)) if (File.Exists(System.IO.Path.Combine(d, "VRChat.exe")) && IsGameDir(d)) Dir(d, I18n.T("Meta(Oculus) 설치 폴더"));
                var man = System.IO.Path.Combine(lib, "Manifests");
                if (Directory.Exists(man))
                    foreach (var f in SafeFiles(man)) if (System.IO.Path.GetFileName(f).StartsWith("vrchat", StringComparison.OrdinalIgnoreCase)) Fil(f, I18n.T("Meta(Oculus) 설치 기록"));
            }
            var pd = ProtocolDir();
            if (pd != null && !t.Any(x => x.Path.Equals(pd, StringComparison.OrdinalIgnoreCase))) Dir(pd, I18n.T("설치 폴더 (vrchat:// 연결이 가리키는 곳)"));
            return t;
        }

        /// <summary>완전 삭제에 들어가는 전부 (photos = 찍은 사진까지)</summary>
        public static List<Target> All(bool photos, bool tools = true)
        {
            var t = Game();
            void Dir(Kind k, string p, string what) { if (Directory.Exists(p)) t.Add(new Target { Kind = k, Path = p, What = what }); }
            void Key(Kind k, string p, string what, bool admin = false) { if (Reg.Exists(p)) t.Add(new Target { Kind = k, Path = p, IsReg = true, What = what, NeedsAdmin = admin }); }

            // Steam 클라우드 · 계정별 설정 (userdata\<계정>\438100)
            foreach (var lib in SteamLibraries().Take(1))
            {
                var ud = System.IO.Path.Combine(lib, "userdata");
                if (Directory.Exists(ud)) foreach (var acc in SafeDirs(ud)) Dir(Kind.Data, System.IO.Path.Combine(acc, SteamAppId), I18n.T("Steam 계정별 VRChat 설정"));
            }
            Dir(Kind.Data, System.IO.Path.Combine(Profile, @"AppData\LocalLow\VRChat"), I18n.T("VRChat 캐시 · 로그 · 설정 (LocalLow)"));
            Dir(Kind.Data, System.IO.Path.Combine(Temp, "VRChat"), I18n.T("임시 파일"));
            Key(Kind.Data, RegRoot(@"HKCU\Software\VRChat"), I18n.T("VRChat 설정 (레지스트리)"));
            Key(Kind.Data, RegRoot(@"HKCU\Software\Classes\VRChat"), I18n.T("vrchat:// 링크 연결"));
            Key(Kind.Data, RegRoot(@"HKLM\SOFTWARE\Classes\VRChat"), I18n.T("vrchat:// 링크 연결 (모든 사용자)"), true);

            {
                if (tools) Dir(Kind.Tools, System.IO.Path.Combine(LocalApp, "VRChatCreatorCompanion"), I18n.T("VRChat Creator Companion 데이터"));
                if (tools) Dir(Kind.Tools, System.IO.Path.Combine(LocalApp, @"Programs\VRChat Creator Companion"), I18n.T("VRChat Creator Companion 프로그램"));
                foreach (var (hive, admin) in new[] { (@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall", false), (@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", true), (@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", true) })
                    foreach (var sub in Reg.SubKeys(RegRoot(hive)))
                    {
                        var p = RegRoot(hive) + "\\" + sub;
                        var name = Reg.Get(p, "DisplayName") ?? "";
                        if (!name.StartsWith("VRChat", StringComparison.OrdinalIgnoreCase)) continue;
                        // 'Steam App 438100' (이름 VRChat) = 게임 자체의 제거 항목, 그 밖의 VRChat… = 제작 도구
                        var kind = sub.Equals("Steam App " + SteamAppId, StringComparison.OrdinalIgnoreCase) || name.Trim().Equals("VRChat", StringComparison.OrdinalIgnoreCase) ? Kind.Data : Kind.Tools;
                        if (kind == Kind.Tools && !tools) continue;
                        var loc = Reg.Get(p, "InstallLocation");
                        if (!string.IsNullOrEmpty(loc) && Directory.Exists(loc) && (kind == Kind.Data ? IsGameDir(loc) && SafeToDelete(loc) : OwnFolder(loc, Apps.Get("vcc"))) && !t.Any(x => x.Path.Equals(loc.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
                            t.Add(new Target { Kind = kind, Path = loc.TrimEnd('\\'), What = name, NeedsAdmin = admin });
                        t.Add(new Target { Kind = kind, Path = p, IsReg = true, What = I18n.F("'{0}' 제거 목록 항목", name), NeedsAdmin = admin });
                    }
            }

            // 바로 가기 (바탕 화면 · 시작 메뉴에서 이름이 VRChat 으로 시작하는 .lnk · .url)
            var places = Test ? new[] { System.IO.Path.Combine(TestRoot, "Desktop") } : new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            };
            foreach (var pl in places.Where(p => !string.IsNullOrEmpty(p) && Directory.Exists(p)))
            {
                bool common = !Test && (pl.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), StringComparison.OrdinalIgnoreCase) || pl.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), StringComparison.OrdinalIgnoreCase));
                foreach (var f in SafeFiles(pl).Concat(SafeDirs(pl).Where(d => System.IO.Path.GetFileName(d).StartsWith("Steam", StringComparison.OrdinalIgnoreCase) || System.IO.Path.GetFileName(d).StartsWith("VRChat", StringComparison.OrdinalIgnoreCase)).SelectMany(SafeFiles)))
                {
                    var n = System.IO.Path.GetFileName(f);
                    if (!tools && n.StartsWith("VRChat Creator", StringComparison.OrdinalIgnoreCase)) continue;
                    if (n.StartsWith("VRChat", StringComparison.OrdinalIgnoreCase) && (n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".url", StringComparison.OrdinalIgnoreCase)))
                        t.Add(new Target { Kind = Kind.Shortcut, Path = f, IsFile = true, What = I18n.T("바로 가기"), NeedsAdmin = common });
                }
                foreach (var d in SafeDirs(pl)) if (System.IO.Path.GetFileName(d).Equals("VRChat Creator Companion", StringComparison.OrdinalIgnoreCase) && tools)
                    t.Add(new Target { Kind = Kind.Shortcut, Path = d, What = I18n.T("시작 메뉴 폴더"), NeedsAdmin = common });
            }

            if (photos)
            {
                var pics = Test ? System.IO.Path.Combine(TestRoot, "Pictures") : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                Dir(Kind.Photos, System.IO.Path.Combine(pics, "VRChat"), I18n.T("VRChat 에서 찍은 사진"));
            }
            return t.GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        /// <summary>중요한 폴더들. 이 자체도, 이것을 품은 폴더도 지우지 않는다</summary>
        static IEnumerable<string> Important()
        {
            string F(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
            var up = F(Environment.SpecialFolder.UserProfile); var local = F(Environment.SpecialFolder.LocalApplicationData); var pf = F(Environment.SpecialFolder.ProgramFiles); var pd = F(Environment.SpecialFolder.CommonApplicationData);
            var l = new List<string>
            {
                F(Environment.SpecialFolder.Windows), pf, F(Environment.SpecialFolder.ProgramFilesX86), F(Environment.SpecialFolder.CommonProgramFiles), F(Environment.SpecialFolder.CommonProgramFilesX86), System.IO.Path.Combine(pf, "WindowsApps"),
                up, local, F(Environment.SpecialFolder.ApplicationData), System.IO.Path.Combine(up, @"AppData\LocalLow"), System.IO.Path.Combine(local, "Programs"), System.IO.Path.Combine(local, "Microsoft"), System.IO.Path.Combine(local, "Packages"),
                F(Environment.SpecialFolder.DesktopDirectory), F(Environment.SpecialFolder.MyDocuments), F(Environment.SpecialFolder.MyPictures), F(Environment.SpecialFolder.MyMusic), F(Environment.SpecialFolder.MyVideos), System.IO.Path.Combine(up, "Downloads"),
                F(Environment.SpecialFolder.CommonDesktopDirectory), F(Environment.SpecialFolder.CommonDocuments), F(Environment.SpecialFolder.Programs), F(Environment.SpecialFolder.CommonPrograms), F(Environment.SpecialFolder.Startup), F(Environment.SpecialFolder.CommonStartup),
                pd, System.IO.Path.Combine(pd, "Microsoft"), System.IO.Path.GetTempPath(), TestRoot, Kit.DataDir, Kit.ExeDir,
            };
            foreach (var lib in SteamLibraries()) { var sa = System.IO.Path.Combine(lib, "steamapps"); l.Add(lib); l.Add(sa); l.Add(System.IO.Path.Combine(sa, "common")); l.Add(System.IO.Path.Combine(lib, "userdata")); }
            l.AddRange(OculusLibraries().SelectMany(o => new[] { o, System.IO.Path.Combine(o, "Software") }));
            return l.Where(x => !string.IsNullOrEmpty(x));
        }

        /// <summary>드라이브 · Windows · 사용자 폴더처럼 중요한 곳과 그것을 품은 폴더, 사용자가 지키기로 한 폴더는 어떤 경우에도 지우지 않는다</summary>
        public static bool SafeToDelete(string p)
        {
            try
            {
                var full = System.IO.Path.GetFullPath(p).TrimEnd('\\');
                if (full.Length <= 3 || full[1] != ':') return false;   // 드라이브 · 네트워크 자리
                if (Paths.Inside(full, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) || KeepFolders.Covers(full) || KeepFolders.Holds(full)) return false;
                return !Important().Any(d => Paths.Inside(d.TrimEnd('\\'), full));
            }
            catch { return false; }
        }

        /// <summary>폴더 이름 하나 (경로 글자 · '.' · '..' 가 아닌 것)</summary>
        public static bool PlainName(string n) => !string.IsNullOrWhiteSpace(n) && n.Trim(' ', '.').Length > 0 && n.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) < 0;

        /// <summary>
        /// 레지스트리가 가리키는 폴더가 정말 그 앱 혼자 쓰는 폴더인가. 틀린 값 하나로 남의 폴더를 지우거나 그 안의 프로그램을 끄지 않게:
        /// 중요한 폴더가 아니고, 이름이 그 앱 이름이거나 그 앱의 실행 파일이 들어 있고, 다른 프로그램의 설치 폴더나 Unity 프로젝트가 안에 없어야 한다.
        /// </summary>
        public static bool OwnFolder(string dir, AppDef a)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            var d = Paths.Full(dir);
            if (d == null || !Directory.Exists(d) || !SafeToDelete(d)) return false;
            var name = System.IO.Path.GetFileName(d);
            bool named = a.Uninst != null && a.Uninst.IsMatch(name) || a.Folder != null && a.Folder.IsMatch(name) || Flat(name) == Flat(a.Name);
            if (!named && !a.Procs.Select(x => x.TrimStart('!')).Any(x => File.Exists(System.IO.Path.Combine(d, x + ".exe")) || File.Exists(System.IO.Path.Combine(d, "Editor", x + ".exe")))) return false;
            foreach (var u in Apps.UninstallList())
                if (u.Location.Length > 3 && !(a.Uninst != null && a.Uninst.IsMatch(u.Name)) && Paths.Full(u.Location) is string o && !o.Equals(d, StringComparison.OrdinalIgnoreCase) && Paths.Inside(o, d)) return false;
            return !HoldsProject(d);
        }
        static string Flat(string s) => new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        /// <summary>안에 Unity 프로젝트가 있는가 (네 단계까지, 폴더 3000개까지만 봄). VCC 가 깔아 둔 견본은 세지 않음</summary>
        public static bool HoldsProject(string dir)
        {
            var q = new Queue<(string d, int depth)>(); q.Enqueue((dir, 0)); int seen = 0;
            while (q.Count > 0 && seen++ < 3000)
            {
                var (d, depth) = q.Dequeue();
                if (File.Exists(System.IO.Path.Combine(d, @"ProjectSettings\ProjectVersion.txt")) || File.Exists(System.IO.Path.Combine(d, @"Packages\vpm-manifest.json"))) return true;
                if (depth >= 4) continue;
                foreach (var s in SafeDirs(d))
                {
                    var n = System.IO.Path.GetFileName(s);
                    if (n.Equals("VRCTemplates", StringComparison.OrdinalIgnoreCase) || n.Equals("Data", StringComparison.OrdinalIgnoreCase) && System.IO.Path.GetFileName(d).Equals("Editor", StringComparison.OrdinalIgnoreCase)) continue;
                    try { if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    q.Enqueue((s, depth + 1));
                }
            }
            return false;
        }

        public sealed class Result { public int Removed; public long Bytes; public List<string> Failed = new List<string>(); public bool NeedAdmin; }

        /// <summary>대상들을 지운다. 잠긴 파일은 남은 것만 다음에 다시 (가드가 반복)</summary>
        public static Result Remove(IEnumerable<Target> targets)
        {
            var r = new Result();
            try { History.Read(); } catch (Exception ex) { Kit.Log("기록 읽기: " + ex.Message); }   // 지우기 전에 설치 · 실행 시각을 남김
            foreach (var x in targets)
            {
                if (!x.Exists) continue;
                long size = 0; try { size = x.Size; } catch { }
                try
                {
                    if (x.IsReg) Reg.DeleteTree(x.Path);
                    else
                    {
                        if (!SafeToDelete(x.Path)) throw new InvalidOperationException(I18n.T("보호된 폴더라 지우지 않았습니다"));
                        if (!x.IsFile && HoldsProject(x.Path)) throw new InvalidOperationException(I18n.T("안에 Unity 프로젝트가 있어 지우지 않았습니다"));
                        if (x.IsFile) { File.SetAttributes(x.Path, FileAttributes.Normal); File.Delete(x.Path); }
                        else Fs.DeleteDir(x.Path);
                    }
                    if (x.Exists) throw new IOException(I18n.T("일부 파일이 사용 중입니다"));
                    r.Removed++; r.Bytes += size;
                    Kit.Log("삭제: " + x.Path);
                }
                catch (Exception ex)
                {
                    bool denied = ex is UnauthorizedAccessException || ex is System.Security.SecurityException;
                    if (denied || x.NeedsAdmin && !Kit.IsAdmin) r.NeedAdmin = true;
                    r.Failed.Add(x.Path + " — " + (denied ? I18n.T("권한 없음") : ex.Message));
                    Kit.Log("삭제 실패 " + x.Path + ": " + ex.Message);
                }
            }
            return r;
        }

        static IEnumerable<string> SafeDirs(string p) { try { return Directory.GetDirectories(p); } catch { return new string[0]; } }
        static IEnumerable<string> SafeFiles(string p) { try { return Directory.GetFiles(p); } catch { return new string[0]; } }

        public static string KindName(Kind k)
        {
            switch (k)
            {
                case Kind.Game: return I18n.T("게임");
                case Kind.Data: return I18n.T("기록 · 설정");
                case Kind.Tools: return I18n.T("제작 도구");
                case Kind.Shortcut: return I18n.T("바로 가기");
                default: return I18n.T("사진");
            }
        }
    }

    /// <summary>파일 시스템 도우미 — 정션(링크)은 따라가지 않고 링크만 지운다</summary>
    public static class Fs
    {
        public static void DeleteDir(string dir)
        {
            var di = new DirectoryInfo(dir);
            if (!di.Exists) return;
            if ((di.Attributes & FileAttributes.ReparsePoint) != 0) { di.Delete(false); return; }
            foreach (var f in di.GetFiles()) { try { f.Attributes = FileAttributes.Normal; f.Delete(); } catch (Exception ex) { Kit.Log("파일 삭제 실패 " + f.FullName + ": " + ex.Message); } }
            foreach (var d in di.GetDirectories()) DeleteDir(d.FullName);
            try { di.Attributes = FileAttributes.Directory; di.Delete(false); } catch (Exception ex) { Kit.Log("폴더 삭제 실패 " + dir + ": " + ex.Message); }
        }

        public static long DirSize(string dir)
        {
            long s = 0;
            try
            {
                var di = new DirectoryInfo(dir);
                if (!di.Exists || (di.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
                foreach (var f in di.GetFiles()) s += f.Length;
                foreach (var d in di.GetDirectories()) s += DirSize(d.FullName);
            }
            catch { }
            return s;
        }

        public static string Size(long b) => b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : b >= 1 << 20 ? (b / (double)(1 << 20)).ToString("0") + " MB" : b >= 1024 ? (b / 1024) + " KB" : b + " B";
    }

    /// <summary>"HKCU\..." · "HKLM\..." 형식 레지스트리 도우미 (64비트 보기)</summary>
    public static class Reg
    {
        static RegistryKey Open(string path, bool write, out string sub)
        {
            int i = path.IndexOf('\\');
            var hive = i < 0 ? path : path.Substring(0, i); sub = i < 0 ? "" : path.Substring(i + 1);
            var h = hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase) ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
            return RegistryKey.OpenBaseKey(h, RegistryView.Registry64);
        }
        public static bool Exists(string path) { try { using (var b = Open(path, false, out var s)) using (var k = b.OpenSubKey(s)) return k != null; } catch { return false; } }
        public static int? GetInt(string path, string name) { try { using (var b = Open(path, false, out var s)) using (var k = b.OpenSubKey(s)) return k?.GetValue(name) is int i ? i : (int?)null; } catch { return null; } }
        public static string Get(string path, string name) { try { using (var b = Open(path, false, out var s)) using (var k = b.OpenSubKey(s)) return k?.GetValue(name) as string; } catch { return null; } }
        public static string[] SubKeys(string path) { try { using (var b = Open(path, false, out var s)) using (var k = b.OpenSubKey(s)) return k?.GetSubKeyNames() ?? new string[0]; } catch { return new string[0]; } }
        /// <summary>키 하나를 통째로. 경로가 짧거나 'Uninstall' · 'Classes' 같은 공용 자리면 지우지 않는다</summary>
        public static void DeleteTree(string path)
        {
            var w = (path ?? "").Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length < 3 || new[] { "software", "classes", "uninstall", "currentversion", "windows", "microsoft", "services", "wow6432node" }.Contains(w[w.Length - 1].ToLowerInvariant())) throw new InvalidOperationException("protected key");
            DeleteTreeCore(path);
        }
        static void DeleteTreeCore(string path) { using (var b = Open(path, true, out var s)) b.DeleteSubKeyTree(s, false); }
        public static void SetForTest(string path, string name, string value) { using (var b = Open(path, true, out var s)) using (var k = b.CreateSubKey(s)) k.SetValue(name ?? "", value); }
    }
}
