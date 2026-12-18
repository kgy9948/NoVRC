using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using NowKit;

namespace NoVRC
{
    /// <summary>
    /// 가드: VRChat 이 켜지면 끄고, 설치되면 지운다.
    /// 다른 프로그램 · 안티치트 · 백신과 충돌하지 않도록:
    ///  · 드라이버 · 서비스 · 후킹 · 주입 · hosts · 방화벽 없음. 일반 사용자 권한, 낮은 우선순위
    ///  · 프로세스는 이름으로만 고른다 (모든 프로세스를 열어 보지 않음). 'launch' · 'start_protected_game' 처럼
    ///    다른 게임도 쓰는 이름일 때만 최소 권한(PROCESS_QUERY_LIMITED_INFORMATION)으로 경로를 보고 VRChat 폴더일 때만 끈다
    ///  · 안티치트가 강제 종료를 막으면 싸우지 않고 창 닫기 요청(WM_CLOSE)만 보낸다
    ///  · 설치 확인은 정해진 폴더만, 10초에 한 번 (디스크 전체 감시 없음)
    /// </summary>
    public static class Guard
    {
        public static bool On { get => Kit.GetBool("guard", true); set { if (value != On) Activity.Add("guard", value ? "가드를 켬" : "가드를 끔"); Kit.Set("guard", value); } }
        public static bool AutoDelete { get => Kit.GetBool("autoDelete", true); set => Kit.Set("autoDelete", value); }
        public static bool Notify { get => Kit.GetBool("notify", true); set => Kit.Set("notify", value); }

        public static int Kills { get => (int)Kit.GetNum("stat.kills", 0); private set => Kit.Set("stat.kills", value); }
        public static int Deletes { get => (int)Kit.GetNum("stat.deletes", 0); private set => Kit.Set("stat.deletes", value); }
        public static DateTime LastScan;
        public static string LastEvent = "";
        public static event Action<string> Notice;
        /// <summary>관리자 권한이 없어 완전히 막지 못하는 앱 (서비스로 돎)</summary>
        public static List<string> NeedAdmin = new List<string>();

        /// <summary>이름만 보고 끄는 VRChat 프로세스</summary>
        static readonly string[] GameNames = { "VRChat" };
        /// <summary>다른 게임도 쓰는 이름 — VRChat 폴더 안의 것일 때만</summary>
        static readonly string[] SharedNames = { "launch", "start_protected_game" };

        static Thread _t;
        static volatile bool _stop;
        static int _tick;
        static Apps.Matcher _m = new Apps.Matcher();
        static List<Found> _found = new List<Found>();
        public static List<Found> Found => _found;

        public static void Start()
        {
            if (_t != null) return;
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            _stop = false;
            _t = new Thread(Loop) { IsBackground = true, Name = "NoVRC guard", Priority = ThreadPriority.BelowNormal };
            _t.Start();
        }
        public static void Stop() { _stop = true; }

        /// <summary>VR · 애드온 · 제작 도구를 다시 찾는다 (10초마다, Store 앱은 10분마다)</summary>
        public static void Refresh(bool appx = false)
        {
            var prev = _found;
            var f = Apps.DetectAll(appx);
            if (!appx) foreach (var x in f) { var old = prev.FirstOrDefault(p => p.App == x.App); if (old != null) x.Appx = old.Appx; }
            _found = f;
            _m = Apps.BuildMatcher(Apps.Blocked, f);
        }

        /// <summary>지금 실제로 막는 중인지 (가드 켜짐 + 잠시 허용 아님 + 시간표 안)</summary>
        public static bool Active => On && Protect.Blocking;
        static bool _wasPaused;

        static void Loop()
        {
            while (!_stop)
            {
                try
                {
                    bool paused = On && Protect.Paused;
                    if (_wasPaused && !paused && On) { Protect.Resume(); Say(I18n.T("잠시 허용이 끝나 다시 막습니다")); }
                    _wasPaused = paused;
                    if (Active)
                    {
                        if (_tick % 10 == 0) { Refresh(_tick % 600 == 0); ServicesTick(); }
                        // 실험실 › 하루 허용 시간: 남아 있으면 VRChat 본체는 두고 VR · 애드온 · 도구만 막음
                        bool allowGame = Labs.Allowance && Labs.AllowanceTick(Running(false).Count > 0);
                        KillAll(true, !allowGame);
                        if (_tick % 60 == 0) try { History.Read(); } catch { }
                        if (_tick % 10 == 0) { LastScan = DateTime.Now; if (AutoDelete) Sweep(!Labs.Allowance); }
                        if (_tick % 2 == 0) Labs.WebCloseTick();
                    }
                    else if (_tick % 30 == 0 && Kit.IsAdmin && Apps.Saved().Count > 0) Apps.RestoreServices();
                    if (_tick % 10 == 0) { Labs.WatchdogTick(); Labs.TidyLock(); }
                }
                catch (Exception ex) { Kit.Log("가드: " + ex.Message); }
                _tick++;
                Thread.Sleep(1000);
            }
            try { Labs.Flush(); } catch { }
            _t = null;
        }

        /// <summary>막는 앱의 서비스는 멈추고 '사용 안 함' (관리자일 때), 막기를 푼 앱의 서비스는 되돌림</summary>
        static void ServicesTick()
        {
            var blocked = _found.Where(f => Apps.Blocked.Contains(f.App)).ToList();
            if (!Kit.IsAdmin) { NeedAdmin = blocked.Where(f => f.Services.Count > 0).Select(f => f.App.Name).ToList(); return; }
            NeedAdmin = new List<string>();
            foreach (var f in blocked) if (Apps.BlockServices(f) > 0) { Say(I18n.F("{0} 의 서비스를 멈췄습니다", f.App.Name)); Activity.Add("service", string.Format("{0} 의 서비스를 멈췄습니다", f.App.Name)); }
            var keep = new HashSet<string>(blocked.SelectMany(f => f.Services), StringComparer.OrdinalIgnoreCase);
            Apps.RestoreServices(s => keep.Contains(s));
        }

        /// <summary>설치본이 보이면 지운다 (잠겨 있으면 다음 바퀴에 다시)</summary>
        public static Targets.Result Sweep(bool game = true)
        {
            var total = new Targets.Result();
            var found = game ? Targets.Game().Where(x => x.Exists).ToList() : new List<Target>();
            if (found.Count > 0)
            {
                KillAll(true);
                var r = Targets.Remove(found);
                if (r.Removed > 0) { Deletes += r.Removed; Say(I18n.F("VRChat 설치 파일을 지웠습니다 ({0}곳, {1})", r.Removed, Fs.Size(r.Bytes))); Activity.Add("delete", string.Format("VRChat 설치 파일을 지웠습니다 ({0}곳, {1})", r.Removed, Fs.Size(r.Bytes))); }
                total = r;
            }
            // VR · 애드온 · 제작 도구: Steam 파일은 바로, 제거 프로그램 · Store 앱은 6시간에 한 번 (관리자 권한이 필요하면 알림만)
            foreach (var f in _found.Where(f => f.Installed && Apps.Blocked.Contains(f.App)).ToList())
            {
                var steam = f.Files.Where(t => t.Kind == Kind.Game && t.Exists).ToList();
                if (steam.Count > 0)
                {
                    var r = Targets.Remove(steam);
                    if (r.Removed > 0) { Deletes += r.Removed; total.Removed += r.Removed; Say(I18n.F("{0} 을(를) 지웠습니다 ({1})", f.App.Name, Fs.Size(r.Bytes))); Activity.Add("delete", string.Format("{0} 을(를) 지웠습니다 ({1})", f.App.Name, Fs.Size(r.Bytes))); }
                }
                if (f.Uninstallers.Count == 0 && !f.Appx) continue;
                var key = "uninst." + f.App.Id;
                var last = Kit.GetNum(key, 0);
                if (DateTime.UtcNow.ToFileTimeUtc() - last < TimeSpan.FromHours(6).Ticks) continue;
                Kit.Set(key, (double)DateTime.UtcNow.ToFileTimeUtc());
                if (!Kit.IsAdmin && f.Uninstallers.Any(u => u.Machine)) { Say(I18n.F("{0} 이(가) 설치되어 있습니다 — 지우려면 관리자 모드를 켜거나 'VR · 애드온 · 도구'에서 지우세요", f.App.Name)); continue; }
                var o = Apps.Remove(f, false, false);
                if (o.Done > 0) { Deletes += o.Done; total.Removed += o.Done; Say(I18n.F("{0} 을(를) 지웠습니다", f.App.Name)); Activity.Add("delete", string.Format("{0} 을(를) 지웠습니다", f.App.Name)); }
                foreach (var e in o.Failed) Kit.Log("자동 삭제 실패: " + e);
            }
            return total;
        }

        internal static void Say(string s)
        {
            LastEvent = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            Kit.Log(s);
            if (Notify) try { Notice?.Invoke(s); } catch { }
        }

        // ── 프로세스 ──
        public sealed class Proc { public int Pid; public string Name; public string Path; public AppDef App; }

        /// <summary>지금 켜져 있는 VRChat (+ apps 면 막는 VR · 애드온 · 제작 도구) 프로세스</summary>
        public static List<Proc> Running(bool apps)
        {
            var r = new List<Proc>();
            var dirs = new Lazy<List<string>>(() => Targets.Game().Where(x => !x.IsFile && !x.IsReg).Select(x => x.Path.TrimEnd('\\') + "\\").ToList());
            void Add(string name, bool shared)
            {
                foreach (var p in SafeByName(name))
                    using (p)
                    {
                        string path = ImagePath(p.Id);
                        if (shared && (path == null || !(dirs.Value.Any(d => path.StartsWith(d, StringComparison.OrdinalIgnoreCase)) || path.IndexOf(@"\VRChat\", StringComparison.OrdinalIgnoreCase) >= 0))) continue;
                        r.Add(new Proc { Pid = p.Id, Name = p.ProcessName, Path = path });
                    }
            }
            foreach (var n in GameNames) Add(n, false);
            foreach (var n in SharedNames) Add(n, true);
            if (apps) foreach (var (pid, name, app) in Apps.Running(_m)) if (!r.Any(x => x.Pid == pid)) r.Add(new Proc { Pid = pid, Name = name, App = app });
            return r;
        }

        static Process[] SafeByName(string n) { try { return Process.GetProcessesByName(n); } catch { return new Process[0]; } }

        static readonly HashSet<int> _failed = new HashSet<int>();
        /// <summary>game = false 면 VRChat 본체는 두고 VR · 애드온 · 도구만 끈다 (하루 허용 시간)</summary>
        public static int KillAll(bool apps, bool game = true)
        {
            int n = 0; bool vrc = false;
            var names = new List<string>();
            foreach (var p in Running(apps))
            {
                if (_failed.Contains(p.Pid) || !game && p.App == null) continue;
                if (Kill(p.Pid)) { n++; Kills++; if (p.App == null) vrc = true; else if (!names.Contains(p.App.Name)) names.Add(p.App.Name); }
                else { _failed.Add(p.Pid); if (p.App != null && !Kit.IsAdmin && !NeedAdmin.Contains(p.App.Name)) NeedAdmin.Add(p.App.Name); }
            }
            if (vrc) { History.SawRun(); Say(I18n.T("VRChat 을 껐습니다")); Activity.Add("kill", "VRChat 을 껐습니다"); }
            if (names.Count > 0) { Say(I18n.F("{0} 을(를) 껐습니다", string.Join(", ", names))); Activity.Add("kill", string.Format("{0} 을(를) 껐습니다", string.Join(", ", names))); }
            if (_failed.Count > 200) _failed.Clear();
            return n;
        }

        /// <summary>끄기: TerminateProcess → 막히면(안티치트 보호 등) 창 닫기 요청</summary>
        public static bool Kill(int pid)
        {
            var h = OpenProcess(PROCESS_TERMINATE | SYNCHRONIZE, false, pid);
            if (h != IntPtr.Zero)
            {
                try { if (TerminateProcess(h, 1)) { WaitForSingleObject(h, 3000); return true; } }
                finally { CloseHandle(h); }
            }
            int closed = 0;
            EnumWindows((hw, l) => { GetWindowThreadProcessId(hw, out int wp); if (wp == pid) { PostMessage(hw, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); closed++; } return true; }, IntPtr.Zero);
            if (closed > 0) Kit.Log("강제 종료가 막혀 창 닫기 요청을 보냈습니다: pid " + pid);
            return closed > 0;
        }

        /// <summary>최소 권한으로 실행 파일 경로만 읽는다</summary>
        public static string ImagePath(int pid)
        {
            var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int len = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref len) ? sb.ToString(0, len) : null; }
            finally { CloseHandle(h); }
        }

        const int PROCESS_TERMINATE = 0x0001, PROCESS_QUERY_LIMITED_INFORMATION = 0x1000, SYNCHRONIZE = 0x00100000, WM_CLOSE = 0x0010;
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    }
}
