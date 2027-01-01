using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using NowKit;

namespace NoVRC
{
    public enum Group { VR, Addon, Tools }

    /// <summary>
    /// VRChat 과 함께 쓰는 프로그램 — VR 실행 프로그램(SteamVR · Meta · VIVE · PICO · Virtual Desktop · ALVR)과 VRChat 애드온.
    /// 찾는 곳: Steam 설치 기록(이름까지 맞을 때만) · Windows '앱 제거' 목록(이름 · 게시자) · Store 앱 · 정해진 데이터 폴더.
    /// 실행 막기: 실행 파일 이름(앞에 ! 가 붙은 흔한 이름은 그 앱 폴더 안일 때만) + 그 앱의 설치 폴더에서 실행된 프로세스.
    /// </summary>
    public sealed class AppDef
    {
        public string Id, Name, NoteKo = "";
        public Group Group;
        public string[] Procs = new string[0];
        public (string id, Regex name)[] Steam = new (string, Regex)[0];
        public Regex Uninst, Publisher;
        public string[] Paths = new string[0];        // %APPDATA% %LOCALAPPDATA% %PROFILE% %STEAM% %STEAMVR% 로 시작
        public string Appx;                           // Store 앱 이름 (Get-AppxPackage -Name)
        /// <summary>설치 폴더 이름의 모양 (제거 목록 이름과 다를 때). 둘 다 안 맞으면 그 폴더에 이 앱의 실행 파일이 있어야 한다</summary>
        public Regex Folder;
        /// <summary>저장하지 않은 작업이 있을 수 있는 프로그램의 실행 파일 이름: 켠 지 오래됐으면 강제로 끄지 않고 닫기를 부탁한다</summary>
        public string Work;
        public bool On { get => Kit.GetBool("app." + Id, true); set => Kit.Set("app." + Id, value); }
    }

    public sealed class Uninstaller { public string Key, Name, Command, Quiet, Location, Publisher = "", Icon = ""; public bool Machine; }

    public sealed class Found
    {
        public AppDef App;
        public List<string> Dirs = new List<string>();          // 설치 폴더 (여기서 실행된 프로세스 = 이 앱)
        public List<Target> Files = new List<Target>();         // Steam 폴더 · 설치 기록 · 데이터
        public List<Uninstaller> Uninstallers = new List<Uninstaller>();
        public List<string> Services = new List<string>();
        public bool Appx;
        public bool Installed => Dirs.Count > 0 || Uninstallers.Count > 0 || Appx || Files.Any(f => f.Kind == Kind.Game);
        public bool Any => Installed || Files.Count > 0;
    }

    public static class Apps
    {
        static (string, Regex) S(string id, string name) => (id, new Regex("^" + name + "$", RegexOptions.IgnoreCase));
        static Regex R(string s) => new Regex(s, RegexOptions.IgnoreCase);

        public static readonly List<AppDef> All = new List<AppDef>
        {
            // ── VR 실행 프로그램 ──
            new AppDef { Id = "steamvr", Name = "SteamVR", Group = Group.VR, Steam = new[] { S("250820", "SteamVR") },
                Procs = new[] { "vrserver", "vrmonitor", "vrcompositor", "vrdashboard", "vrstartup", "vrserverhelper", "vrprismhost", "!vrwebhelper", "!vrpathreg" },
                Paths = new[] { @"%LOCALAPPDATA%\openvr", @"%STEAM%\config\steamvr.vrsettings" }, NoteKo = "Steam 의 VR 실행 환경 — 다른 Steam VR 게임도 쓰지 못합니다" },
            new AppDef { Id = "meta", Name = "Meta Horizon Link (Oculus)", Group = Group.VR, Uninst = R(@"^(Oculus|Meta (Quest|Horizon) Link)\b"),
                Procs = new[] { "OculusClient", "OVRServer_x64", "OVRRedir", "OVRServiceLauncher", "OculusDash", "Meta Quest Link", "Meta Horizon Link" },
                Paths = new[] { @"%APPDATA%\Oculus", @"%LOCALAPPDATA%\Oculus" }, NoteKo = "서비스로 돕니다 — 막으려면 관리자 모드" },
            new AppDef { Id = "vive", Name = "VIVE Hub · VIVE Streaming", Group = Group.VR, Uninst = R(@"^(VIVE (Hub|Business Streaming|Streaming|Console))\b"),
                Procs = new[] { "VIVE Hub", "ViveHub", "VIVE Business Streaming", "VIVEBusinessStreaming", "VIVE Streaming" },
                Paths = new[] { @"%APPDATA%\VIVE Hub", @"%LOCALAPPDATA%\VIVE Hub" } },
            new AppDef { Id = "pico", Name = "PICO Connect", Group = Group.VR, Uninst = R(@"^(PICO Connect|Streaming Assistant)\b"), Publisher = R(@"pico|bytedance|beijing"),
                Procs = new[] { "PICO Connect", "PicoConnect", "Streaming Assistant", "StreamingAssistant" },
                Paths = new[] { @"%APPDATA%\PICO Connect", @"%LOCALAPPDATA%\PICO Connect" } },
            new AppDef { Id = "vd", Name = "Virtual Desktop Streamer", Group = Group.VR, Uninst = R(@"^Virtual Desktop Streamer\b"), Steam = new[] { S("382110", "Virtual Desktop") },
                Procs = new[] { "VirtualDesktop.Streamer", "VirtualDesktop.Service", "VirtualDesktop.Server" },
                Paths = new[] { @"%APPDATA%\Virtual Desktop", @"%LOCALAPPDATA%\Virtual Desktop" }, NoteKo = "서비스로 돕니다 — 막으려면 관리자 모드" },
            new AppDef { Id = "alvr", Name = "ALVR", Group = Group.VR, Uninst = R(@"^ALVR\b"),
                Procs = new[] { "ALVR Dashboard", "alvr_dashboard", "ALVR Launcher", "alvr_launcher" },
                Paths = new[] { @"%APPDATA%\ALVR", @"%LOCALAPPDATA%\ALVR" } },

            // ── VRChat 애드온 ──
            new AppDef { Id = "vrcft", Name = "VRCFaceTracking", Group = Group.Addon, Uninst = R(@"^VRCFaceTracking\b"), Appx = "*VRCFaceTracking*",
                Procs = new[] { "VRCFaceTracking" }, Paths = new[] { @"%APPDATA%\VRCFaceTracking", @"%LOCALAPPDATA%\VRCFaceTracking" } },
            new AppDef { Id = "slimevr", Name = "SlimeVR", Group = Group.Addon, Uninst = R(@"^SlimeVR\b"),
                Procs = new[] { "slimevr", "SlimeVR", "slimevr-server", "SlimeVR Server" },
                Paths = new[] { @"%APPDATA%\dev.slimevr.SlimeVR", @"%LOCALAPPDATA%\dev.slimevr.SlimeVR", @"%STEAMVR%\drivers\slimevr" } },
            new AppDef { Id = "vrcx", Name = "VRCX", Group = Group.Addon, Uninst = R(@"^VRCX\b"), Procs = new[] { "VRCX" }, Paths = new[] { @"%APPDATA%\VRCX" } },
            new AppDef { Id = "vrcosc", Name = "VRCOSC", Group = Group.Addon, Uninst = R(@"^VRCOSC\b"), Procs = new[] { "VRCOSC" }, Paths = new[] { @"%APPDATA%\VRCOSC", @"%LOCALAPPDATA%\VRCOSC" } },
            new AppDef { Id = "oyasumi", Name = "OyasumiVR", Group = Group.Addon, Uninst = R(@"^OyasumiVR\b"), Steam = new[] { S("2538150", "OyasumiVR.*") },
                Procs = new[] { "OyasumiVR", "oyasumivr-overlay-sidecar", "oyasumivr-admin-sidecar" }, Paths = new[] { @"%APPDATA%\co.raphii.oyasumi" } },
            new AppDef { Id = "xsoverlay", Name = "XSOverlay", Group = Group.Addon, Steam = new[] { S("1173510", "XSOverlay") }, Procs = new[] { "XSOverlay" } },
            new AppDef { Id = "ovrtoolkit", Name = "OVR Toolkit", Group = Group.Addon, Steam = new[] { S("1068820", "OVR Toolkit") }, Procs = new[] { "OVR Toolkit", "OVRToolkit" } },
            new AppDef { Id = "ovras", Name = "OVR Advanced Settings", Group = Group.Addon, Steam = new[] { S("1009850", "OVR Advanced Settings") }, Procs = new[] { "!AdvancedSettings" } },
            new AppDef { Id = "fpsvr", Name = "fpsVR", Group = Group.Addon, Steam = new[] { S("908520", "fpsVR") }, Procs = new[] { "fpsVR" } },
            new AppDef { Id = "desktopplus", Name = "Desktop+", Group = Group.Addon, Steam = new[] { S("1494460", "Desktop\\+") }, Procs = new[] { "DesktopPlus", "DesktopPlusUI" } },
            new AppDef { Id = "magicchatbox", Name = "MagicChatbox", Group = Group.Addon, Uninst = R(@"^MagicChatbox\b"), Procs = new[] { "MagicChatbox" }, Paths = new[] { @"%LOCALAPPDATA%\Vrcosc-MagicChatbox" } },
            new AppDef { Id = "videocacher", Name = "VRCVideoCacher", Group = Group.Addon, Procs = new[] { "VRCVideoCacher" } },

            // ── 제작 도구 ──
            new AppDef { Id = "vcc", Name = "VRChat Creator Companion", Group = Group.Tools, Uninst = R(@"^VRChat Creator Companion\b"),
                Procs = new[] { "CreatorCompanion", "VRChat Creator Companion" }, Paths = new[] { @"%LOCALAPPDATA%\VRChatCreatorCompanion" } },
            new AppDef { Id = "alcom", Name = "ALCOM (vrc-get)", Group = Group.Tools, Uninst = R(@"^(ALCOM|vrc-get-gui)\b"),
                Procs = new[] { "ALCOM", "alcom", "vrc-get-gui", "vrc-get" }, Paths = new[] { @"%LOCALAPPDATA%\com.anatawa12.vrc-get", @"%APPDATA%\com.anatawa12.vrc-get" } },
            new AppDef { Id = "unity", Name = "Unity · Unity Hub", Group = Group.Tools, Uninst = R(@"^Unity( Hub\b| \d{4}\.\d)"), Publisher = R(@"^Unity Technologies"),
                Folder = R(@"^(Unity( Hub)?|(Unity )?\d{4}\.\d+\.\d+\w*)$"), Work = "Unity",
                Procs = new[] { "Unity Hub", "!Unity", "!Unity.Licensing.Client", "!UnityPackageManager" },
                Paths = new[] { @"%APPDATA%\UnityHub", @"%LOCALAPPDATA%\UnityHub", @"%APPDATA%\Unity", @"%LOCALAPPDATA%\Unity" }, NoteKo = "Unity 에디터 전부 — VRChat 말고 다른 Unity 작업도 막힙니다" },
        };

        public static AppDef Get(string id) => All.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        public static string GroupName(Group g) => g == Group.VR ? I18n.T("VR 실행 프로그램") : g == Group.Addon ? I18n.T("VRChat 애드온") : I18n.T("제작 도구 (VCC · ALCOM · Unity)");
        static string GKey(Group g) => g == Group.VR ? "grp.vr" : g == Group.Addon ? "grp.addon" : "grp.tools";
        public static bool GroupOn(Group g) => Kit.GetBool(GKey(g), true);
        public static void SetGroup(Group g, bool on) => Kit.Set(GKey(g), on);
        /// <summary>가드가 막는 앱 (묶음 + 앱 둘 다 켜짐)</summary>
        public static IEnumerable<AppDef> Blocked => All.Where(a => GroupOn(a.Group) && a.On);

        // ── 찾기 ──
        static string Expand(string p)
        {
            string Tok(string t, string v) => v == null ? null : p.Replace(t, v);
            if (p.StartsWith("%APPDATA%")) return Tok("%APPDATA%", Targets.AppDataDir);
            if (p.StartsWith("%LOCALAPPDATA%")) return Tok("%LOCALAPPDATA%", Targets.LocalAppDir);
            if (p.StartsWith("%PROFILE%")) return Tok("%PROFILE%", Targets.ProfileDir);
            if (p.StartsWith("%STEAM%")) return Tok("%STEAM%", Targets.SteamRoot);
            if (p.StartsWith("%STEAMVR%")) return Tok("%STEAMVR%", Targets.SteamLibraries().Select(l => Path.Combine(l, @"steamapps\common\SteamVR")).FirstOrDefault(Directory.Exists));
            return p;
        }

        /// <summary>Steam 설치 기록에서 설치 폴더 이름 · 앱 이름</summary>
        static (string dir, string name) Acf(string file)
        {
            try
            {
                var s = File.ReadAllText(file);
                return (Regex.Match(s, "\"installdir\"\\s*\"([^\"]*)\"").Groups[1].Value, Regex.Match(s, "\"name\"\\s*\"([^\"]*)\"").Groups[1].Value);
            }
            catch { return ("", ""); }
        }

        static List<Uninstaller> _uninst; static DateTime _uninstAt;
        /// <summary>Windows '앱 제거' 목록 (30초 캐시)</summary>
        public static List<Uninstaller> UninstallList(bool fresh = false)
        {
            if (!fresh && _uninst != null && DateTime.Now - _uninstAt < TimeSpan.FromSeconds(30)) return _uninst;
            var l = new List<Uninstaller>();
            foreach (var (hive, machine) in new[] { (@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall", false), (@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", true), (@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", true) })
            {
                var root = Targets.RegRoot(hive);
                foreach (var sub in Reg.SubKeys(root))
                {
                    var k = root + "\\" + sub;
                    var name = Reg.Get(k, "DisplayName");
                    if (string.IsNullOrEmpty(name)) continue;
                    l.Add(new Uninstaller { Key = k, Name = name, Command = Reg.Get(k, "UninstallString"), Quiet = Reg.Get(k, "QuietUninstallString"), Location = Reg.Get(k, "InstallLocation") ?? "", Machine = machine,
                        Publisher = Reg.Get(k, "Publisher") ?? "", Icon = Reg.Get(k, "DisplayIcon") ?? "" });
                }
            }
            _uninst = l; _uninstAt = DateTime.Now;
            return l;
        }

        static List<(string name, string image)> _svc; static DateTime _svcAt;
        static List<(string name, string image)> ServiceList()
        {
            if (Targets.TestRoot != null) return new List<(string, string)>();
            if (_svc != null && DateTime.Now - _svcAt < TimeSpan.FromSeconds(60)) return _svc;
            var l = new List<(string, string)>();
            foreach (var s in Reg.SubKeys(@"HKLM\SYSTEM\CurrentControlSet\Services"))
            {
                var img = Reg.Get(@"HKLM\SYSTEM\CurrentControlSet\Services\" + s, "ImagePath");
                if (!string.IsNullOrEmpty(img)) l.Add((s, ExePart(Environment.ExpandEnvironmentVariables(img))));
            }
            _svc = l; _svcAt = DateTime.Now;
            return l;
        }

        /// <summary>명령줄에서 실행 파일 경로만</summary>
        public static string ExePart(string cmd)
        {
            if (string.IsNullOrWhiteSpace(cmd)) return "";
            cmd = cmd.Trim();
            if (cmd.StartsWith("\"")) { int e = cmd.IndexOf('"', 1); return e > 0 ? cmd.Substring(1, e - 1) : cmd.Trim('"'); }
            int x = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return x > 0 ? cmd.Substring(0, x + 4) : cmd.Split(' ')[0];
        }

        static bool Under(string path, string dir) => !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(dir) && path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        public static Found Detect(AppDef a, bool withAppx = false)
        {
            var f = new Found { App = a };
            void Dir(string d) { if (Targets.OwnFolder(d, a) && !f.Dirs.Any(x => x.Equals(d.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) f.Dirs.Add(d.TrimEnd('\\')); }

            // Steam (설치 기록의 이름까지 맞을 때만 — 다른 게임을 지우지 않도록)
            foreach (var (id, rx) in a.Steam)
                foreach (var lib in Targets.SteamLibraries())
                {
                    var sa = Path.Combine(lib, "steamapps");
                    var acf = Path.Combine(sa, "appmanifest_" + id + ".acf");
                    if (!File.Exists(acf)) continue;
                    var (dir, name) = Acf(acf);
                    if (!rx.IsMatch(name)) { Kit.Log("Steam " + id + " 이름이 맞지 않아 건너뜀: " + name); continue; }
                    if (Targets.PlainName(dir))
                    {
                        var d = Path.Combine(sa, "common", dir);
                        if (Directory.Exists(d)) { f.Files.Add(new Target { Kind = Kind.Game, Path = d, What = a.Name + " — " + I18n.T("Steam 설치 폴더") }); if (Targets.SafeToDelete(d) && !f.Dirs.Contains(d)) f.Dirs.Add(d); }
                    }
                    f.Files.Add(new Target { Kind = Kind.Game, Path = acf, IsFile = true, What = a.Name + " — " + I18n.T("Steam 설치 기록") });
                    foreach (var sub in new[] { "downloading", "temp", "shadercache", @"workshop\content" })
                    {
                        var d = Path.Combine(sa, sub, id);
                        if (Directory.Exists(d)) f.Files.Add(new Target { Kind = Kind.Game, Path = d, What = a.Name + " — " + I18n.T("Steam 부속 파일") });
                    }
                    var key = Targets.RegRoot(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + id);
                    if (Reg.Exists(key)) f.Files.Add(new Target { Kind = Kind.Data, Path = key, IsReg = true, What = a.Name + " — " + I18n.T("제거 목록 항목"), NeedsAdmin = true });
                }

            // Windows 앱 제거 목록
            if (a.Uninst != null)
                foreach (var u in UninstallList().Where(u => a.Uninst.IsMatch(u.Name) && (a.Publisher == null || a.Publisher.IsMatch(u.Publisher))))
                {
                    if (u.Key.IndexOf(@"\Uninstall\Steam App ", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    f.Uninstallers.Add(u);
                    Dir(u.Location);
                    var icon = ExePart(u.Icon.Split(',')[0]);
                    if (icon.Length > 0 && File.Exists(icon) && icon.IndexOf(@"\Windows\Installer\", StringComparison.OrdinalIgnoreCase) < 0) Dir(Path.GetDirectoryName(icon));
                    var un = ExePart(u.Command);
                    if (un.Length > 0 && File.Exists(un) && un.IndexOf(@"\Windows\", StringComparison.OrdinalIgnoreCase) < 0 && un.IndexOf(@"\Package Cache\", StringComparison.OrdinalIgnoreCase) < 0) Dir(Path.GetDirectoryName(un));
                }

            // 데이터 폴더 · 파일
            foreach (var p in a.Paths)
            {
                var x = Expand(p);
                if (x == null) continue;
                if (Directory.Exists(x)) f.Files.Add(new Target { Kind = Kind.Data, Path = x, What = a.Name + " — " + I18n.T("설정 · 데이터") });
                else if (File.Exists(x)) f.Files.Add(new Target { Kind = Kind.Data, Path = x, IsFile = true, What = a.Name + " — " + I18n.T("설정 파일") });
            }

            // Unity Hub 의 '에디터 설치 위치'를 바꾼 경우: 에디터가 든 버전 폴더만 (그 옆에는 프로젝트가 있을 수 있음)
            if (a.Id == "unity")
                try
                {
                    var j = Path.Combine(Targets.AppDataDir ?? "", @"UnityHub\secondaryInstallPath.json");
                    if (File.Exists(j)) { var p = File.ReadAllText(j).Trim().Trim('"').Replace(@"\\", @"\"); if (p.Length > 3) foreach (var d in Directory.GetDirectories(p).Where(d => File.Exists(Path.Combine(d, @"Editor\Unity.exe")))) Dir(d); }
                }
                catch { }

            // 설치 폴더의 서비스
            foreach (var (name, image) in ServiceList()) if (f.Dirs.Any(d => Under(image, d))) f.Services.Add(name);

            if (withAppx && a.Appx != null && Targets.TestRoot == null) f.Appx = AppxInstalled(a.Appx);
            return f;
        }

        // ── NoVRC 보다 먼저 있던 프로그램 ──
        /// <summary>새로 설치한 NoVRC 를 처음 켰을 때 이미 있던 프로그램은 묻지 않고 지우지 않는다 (켜지는 것만 막음). 한 번 사라졌다 다시 설치되면 지운다</summary>
        public static bool WasThere(AppDef a) => Kit.Get("apps.before", "").Split(',').Contains(a.Id);
        public static void NoteThere(List<Found> now)
        {
            var v = Kit.Get("apps.before", "");
            if (v == "?") { Kit.Set("apps.before", string.Join(",", now.Where(f => f.Installed).Select(f => f.App.Id))); return; }   // '?' = 처음 켬 (Program)
            if (v.Length == 0) return;
            var left = v.Split(',').Where(id => now.Any(f => f.App.Id == id && f.Installed)).ToList();
            if (left.Count != v.Split(',').Length) Kit.Set("apps.before", left.Count == 0 ? null : string.Join(",", left));
        }

        public static List<Found> DetectAll(bool withAppx = false) => All.Select(a => Detect(a, withAppx)).ToList();

        // ── Store 앱 ──
        static bool AppxInstalled(string pattern)
        {
            var o = Ps("if (Get-AppxPackage -Name '" + pattern.Replace("'", "") + "') { 'yes' }");
            return o.Trim() == "yes";
        }
        static string Ps(string script, int ms = 30000)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + script.Replace("\"", "\\\"") + "\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(ms); return o;
            }
            catch (Exception ex) { Kit.Log("PowerShell: " + ex.Message); return ""; }
        }

        // ── 실행 막기 ──
        /// <summary>가드가 1초마다 보는 표 — 10초마다 다시 만든다</summary>
        public sealed class Matcher
        {
            public Dictionary<string, AppDef> Names = new Dictionary<string, AppDef>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, AppDef> PathNames = new Dictionary<string, AppDef>(StringComparer.OrdinalIgnoreCase);   // '!' 이름: 폴더 안일 때만
            public List<(string dir, AppDef app)> Dirs = new List<(string, AppDef)>();
        }

        public static Matcher BuildMatcher(IEnumerable<AppDef> apps, List<Found> found)
        {
            var m = new Matcher();
            foreach (var a in apps)
            {
                foreach (var n in a.Procs) { if (n.StartsWith("!")) m.PathNames[n.Substring(1)] = a; else m.Names[n] = a; }
                var f = found.FirstOrDefault(x => x.App == a);
                if (f != null) foreach (var d in f.Dirs) m.Dirs.Add((d.TrimEnd('\\') + "\\", a));
            }
            return m;
        }

        // 시스템 · 흔한 프로세스는 경로를 보지 않는다 (불필요하게 열지 않기)
        static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "System", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "fontdrvhost", "dwm", "explorer", "sihost", "taskhostw",
            "RuntimeBroker", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost", "ctfmon", "conhost", "dllhost", "audiodg", "spoolsv", "MsMpEng",
            "NisSrv", "SecurityHealthService", "SecurityHealthSystray", "WmiPrvSE", "Memory Compression", "LsaIso", "NoVRC", "steam", "steamwebhelper", "steamservice",
        };
        static readonly Dictionary<int, string> _paths = new Dictionary<int, string>();

        /// <summary>지금 막아야 할 프로세스 (pid, 이름, 앱)</summary>
        public static List<(int pid, string name, AppDef app)> Running(Matcher m) { lock (_paths) return RunningLocked(m); }
        static List<(int pid, string name, AppDef app)> RunningLocked(Matcher m)
        {
            var r = new List<(int pid, string name, AppDef app)>();
            var alive = new HashSet<int>();
            foreach (var (pid, name) in Procs.Cur.All())
            {
                alive.Add(pid);
                if (pid <= 4) continue;
                bool named = m.Names.TryGetValue(name, out var a);
                if (!named && (Skip.Contains(name) || m.Dirs.Count == 0 && !m.PathNames.ContainsKey(name))) continue;
                if (!_paths.TryGetValue(pid, out var path)) { path = Procs.Cur.PathOf(pid) ?? ""; _paths[pid] = path; }
                if (Procs.Never(pid, name, path)) continue;
                if (named) { r.Add((pid, name, a)); continue; }
                if (path.Length == 0) continue;
                foreach (var (dir, app) in m.Dirs)
                    if (path.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { r.Add((pid, name, app)); break; }
            }
            foreach (var dead in _paths.Keys.Where(k => !alive.Contains(k)).ToList()) _paths.Remove(dead);
            return r;
        }

        // ── 서비스 (관리자 권한일 때만) ──
        /// <summary>막는 앱의 서비스: 멈추고 '사용 안 함'으로. 원래 시작 방식은 기억해 두었다가 막기를 풀면 되돌린다</summary>
        public static int BlockServices(Found f)
        {
            int n = 0;
            foreach (var s in f.Services)
                try
                {
                    var k = @"HKLM\SYSTEM\CurrentControlSet\Services\" + s;
                    var start = Reg.GetInt(k, "Start");
                    if (start != 4)
                    {
                        var saved = Saved();
                        if (!saved.ContainsKey(s)) { saved[s] = start ?? 3; SaveMap(saved); }
                        Sc("config \"" + s + "\" start= disabled");
                        n++;
                    }
                    using (var sc = new ServiceController(s))
                        if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending) { sc.Stop(); n++; Kit.Log("서비스 멈춤: " + s); }
                }
                catch (Exception ex) { Kit.Log("서비스 " + s + ": " + ex.Message); }
            return n;
        }

        /// <summary>NoVRC 가 꺼 둔 서비스를 원래대로 (막기를 풀었거나 NoVRC 를 지울 때)</summary>
        public static int RestoreServices(Func<string, bool> stillBlocked = null)
        {
            int n = 0;
            var saved = Saved();
            foreach (var s in saved.Keys.ToList())
            {
                if (stillBlocked != null && stillBlocked(s)) continue;
                var v = saved[s];
                var mode = v == 2 ? "auto" : v == 3 ? "demand" : v == 4 ? "disabled" : v == 0 ? "boot" : v == 1 ? "system" : "demand";
                if (!Reg.Exists(@"HKLM\SYSTEM\CurrentControlSet\Services\" + s) || Sc("config \"" + s + "\" start= " + mode)) { saved.Remove(s); SaveMap(saved); n++; Kit.Log("서비스 되돌림: " + s + " → " + mode); }
            }
            return n;
        }

        /// <summary>NoVRC 가 꺼 둔 서비스와 원래 시작 방식 ("이름=값;…")</summary>
        public static Dictionary<string, int> Saved()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in Kit.Get("svc.saved", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            { var p = kv.Split('='); if (p.Length == 2 && int.TryParse(p[1], out var v)) d[p[0]] = v; }
            return d;
        }
        static void SaveMap(Dictionary<string, int> d) => Kit.Set("svc.saved", d.Count == 0 ? null : string.Join(";", d.Select(x => x.Key + "=" + x.Value)));

        static bool Sc(string args)
        {
            try { var p = Process.Start(new ProcessStartInfo("sc.exe", args) { CreateNoWindow = true, UseShellExecute = false }); p.WaitForExit(15000); return p.ExitCode == 0; }
            catch { return false; }
        }

        // ── 지우기 ──
        /// <summary>제거 프로그램 명령 — 조용히(창 없이) 지우는 형태로. 모르는 형태면 null (사람이 누른 경우에만 그대로 띄움)</summary>
        public static (string exe, string args)? QuietCommand(Uninstaller u, bool interactiveOk)
        {
            string cmd = u.Quiet;
            if (string.IsNullOrWhiteSpace(cmd))
            {
                cmd = u.Command ?? "";
                var msi = Regex.Match(cmd, @"msiexec(\.exe)?\s.*?(\{[0-9A-F\-]{36}\})", RegexOptions.IgnoreCase);
                // 이름만 같은 항목이 엉뚱한 제품 번호를 적어 두었으면 지우지 않는다 (MSI 의 항목 이름은 늘 자기 제품 번호)
                if (msi.Success && u.Key != null && u.Key.IndexOf(msi.Groups[2].Value, StringComparison.OrdinalIgnoreCase) < 0) return null;
                if (msi.Success) return ("msiexec.exe", "/x " + msi.Groups[2].Value + " /qn /norestart");
                var exe0 = ExePart(cmd); var n = Path.GetFileName(exe0).ToLowerInvariant();
                var rest0 = cmd.Substring(Math.Min(cmd.Length, cmd.IndexOf(exe0, StringComparison.OrdinalIgnoreCase) + exe0.Length + (cmd.StartsWith("\"") ? 1 : 0))).Trim();
                if (Regex.IsMatch(n, @"^unins\d+\.exe$")) return (exe0, (rest0 + " /VERYSILENT /SUPPRESSMSGBOXES /NORESTART").Trim());
                if (n == "update.exe" && rest0.IndexOf("--uninstall", StringComparison.OrdinalIgnoreCase) >= 0) return (exe0, rest0 + " -s");
                if (n.Contains("uninst")) return (exe0, (rest0 + " /S").Trim());
                return interactiveOk && exe0.Length > 0 ? (exe0, rest0) : ((string, string)?)null;
            }
            var exe = ExePart(cmd);
            var rest = cmd.Substring(Math.Min(cmd.Length, cmd.IndexOf(exe, StringComparison.OrdinalIgnoreCase) + exe.Length + (cmd.StartsWith("\"") ? 1 : 0))).Trim();
            return (exe, rest);
        }

        /// <summary>이 제거 명령을 지금 권한으로 실행해도 되는가. 일반 권한이면 늘 됨. 관리자면: 모든 사용자용 목록에 있고, 파일을 관리자만 바꿀 수 있고, MSI 는 그 항목 자신의 제품일 때만</summary>
        public static bool Trusted(Uninstaller u, string exe, bool admin, Func<string, bool> locked)
        {
            if (!admin) return true;
            return u.Machine && locked(exe);
        }

        public sealed class Outcome { public int Done; public List<string> Failed = new List<string>(); public bool NeedAdmin; public long Bytes; }

        /// <summary>앱 하나 지우기: 끄기 → 서비스 멈춤 → 제거 프로그램 → Store 앱 → 남은 폴더 · 데이터</summary>
        public static Outcome Remove(Found f, bool interactive, bool data = true)
        {
            var o = new Outcome();
            var a = f.App;
            var open = Running(BuildMatcher(new[] { a }, new List<Found> { f }));
            if (Guard.Working(a, open)) { o.Failed.Add(a.Name + " — " + I18n.T("열려 있어 지우지 않았습니다. 작업을 저장하고 닫은 뒤 다시 해 주세요")); return o; }
            foreach (var (pid, _, _) in open) Procs.Cur.Kill(pid);
            if (Kit.IsAdmin) BlockServices(f);

            foreach (var u in f.Uninstallers)
            {
                var q = QuietCommand(u, interactive);
                if (q == null) { o.Failed.Add(u.Name + " — " + I18n.T("조용히 지우는 방법을 몰라 건너뜀 (직접 '지우기'를 누르세요)")); continue; }
                if (u.Machine && !Kit.IsAdmin && !interactive) { o.NeedAdmin = true; o.Failed.Add(u.Name + " — " + I18n.T("관리자 권한 필요")); continue; }
                var exe = q.Value.exe.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ? Kit.SystemExe("msiexec.exe") : q.Value.exe;
                // 관리자 권한인 NoVRC 가 일반 프로그램이 적어 둔 명령 · 바꿔치기할 수 있는 파일을 그대로 실행하지 않게
                if (!Trusted(u, exe, Kit.IsAdmin, p => Protected.Check(p, false, out _))) { o.Failed.Add(u.Name + " — " + I18n.T("다른 프로그램이 바꿀 수 있는 제거 프로그램이라 관리자 권한으로 실행하지 않았습니다. Windows 설정의 앱 목록에서 지워 주세요")); continue; }
                if (!Path.IsPathRooted(exe)) { o.Failed.Add(u.Name + " — " + I18n.T("제거 프로그램의 자리를 알 수 없습니다")); continue; }
                try
                {
                    if (!File.Exists(exe)) throw new FileNotFoundException(exe);
                    var psi = new ProcessStartInfo(exe, q.Value.args) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
                    if (u.Machine && !Kit.IsAdmin) psi.Verb = "runas";
                    var p = Process.Start(psi);
                    if (p != null && !p.WaitForExit(10 * 60_000)) throw new System.TimeoutException(I18n.T("10분 안에 끝나지 않았습니다"));
                    System.Threading.Thread.Sleep(1500);   // NSIS 제거 프로그램은 사본을 띄우고 먼저 끝난다
                    Kit.Log("제거 프로그램 실행: " + u.Name + " (" + q.Value.exe + " " + q.Value.args + ")");
                    o.Done++;
                }
                catch (System.ComponentModel.Win32Exception) { o.NeedAdmin = true; o.Failed.Add(u.Name + " — " + I18n.T("관리자 권한을 허용하지 않음")); }
                catch (Exception ex) { o.Failed.Add(u.Name + " — " + ex.Message); }
            }

            if (a.Appx != null && Targets.TestRoot == null && AppxInstalled(a.Appx))
            {
                Ps("Get-AppxPackage -Name '" + a.Appx + "' | Remove-AppxPackage", 120000);
                if (AppxInstalled(a.Appx)) o.Failed.Add(a.Name + " — " + I18n.T("Store 앱을 지우지 못했습니다")); else o.Done++;
            }

            // 남은 것: Steam 파일 · 설치 폴더 · (data 면) 설정 · 데이터
            _uninst = null;
            var left = Detect(a);
            var list = left.Files.Where(t => data || t.Kind == Kind.Game).ToList();
            foreach (var d in left.Dirs) if (!list.Any(t => t.Path.Equals(d, StringComparison.OrdinalIgnoreCase))) list.Add(new Target { Kind = Kind.Game, Path = d, What = a.Name + " — " + I18n.T("설치 폴더") });
            var r = Targets.Remove(list);
            o.Done += r.Removed; o.Bytes += r.Bytes; o.Failed.AddRange(r.Failed); o.NeedAdmin |= r.NeedAdmin;
            // 폴더가 사라졌는데 남은 '앱 제거' 항목은 정리 (설치 폴더가 있던 것만)
            foreach (var u in left.Uninstallers.Where(u => u.Location.Length > 0 && !Directory.Exists(u.Location)))
                try { Reg.DeleteTree(u.Key); } catch (Exception ex) { if (u.Machine && !Kit.IsAdmin) o.NeedAdmin = true; Kit.Log("항목 정리 실패 " + u.Key + ": " + ex.Message); }
            _uninst = null;
            return o;
        }

        public static string Status(Found f, IEnumerable<int> runningPids = null)
        {
            var parts = new List<string>();
            if (f.Installed) parts.Add(I18n.T("설치됨")); else if (f.Files.Count > 0) parts.Add(I18n.T("데이터만 남음")); else parts.Add(I18n.T("없음"));
            if (f.Installed && WasThere(f.App)) parts.Add(I18n.T("원래 있던 것이라 저절로 지우지 않음"));
            if (f.Services.Count > 0) parts.Add(I18n.F("서비스 {0}", f.Services.Count));
            return string.Join(" · ", parts);
        }
    }
}
