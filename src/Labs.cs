using System;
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
    /// 실험실 — 기본 꺼짐. 꺼져 있으면 아무 일도 하지 않는다. 설정 키는 lab.&lt;이름&gt;.
    ///  · watchdog  : 자기 보호 — NoVRC 가 강제로 꺼지면 (작업 관리자 등) 몇 초 뒤 다시 켠다
    ///  · webclose  : 브라우저의 VRChat 웹 페이지 탭 닫기 — 앞에 있는 브라우저 창 제목에 VRChat 이 있으면 Ctrl+W
    ///  · lock      : 잠금 기간 — 정한 날까지 가드 끄기 · 막기 풀기 · 잠시 허용 · 끝내기를 막는다 (비밀번호로도 못 풂)
    ///  · allowance : 하루 허용 시간 — VRChat 을 하루 N분까지만 허용하고 다 쓰면 끈다 (켜 둔 동안 VRChat 설치본은 지우지 않음)
    /// </summary>
    public static class Labs
    {
        public static bool Watchdog { get => Kit.GetBool("lab.watchdog", false); set => Kit.Set("lab.watchdog", value); }
        public static bool WebClose { get => Kit.GetBool("lab.webclose", false); set => Kit.Set("lab.webclose", value); }
        public static bool Lock { get => Kit.GetBool("lab.lock", false); set => Kit.Set("lab.lock", value); }
        public static bool Allowance { get => Kit.GetBool("lab.allowance", false); set => Kit.Set("lab.allowance", value); }
        public static int AllowanceMin { get => (int)Kit.GetNum("lab.allowance.min", 60); set => Kit.Set("lab.allowance.min", value); }
        public static readonly int[] AllowanceChoices = { 15, 30, 60, 90, 120, 180 };
        public static readonly int[] LockChoices = { 1, 3, 7, 14, 30 };

        // ── 잠금 기간 ──
        public static DateTime? LockUntil => Protect.At("lab.lock.until");
        public static bool LockActive => Lock && LockUntil != null && LockUntil.Value > DateTime.Now;
        public static void StartLock(int days)
        {
            Protect.SetAt("lab.lock.until", DateTime.Now.AddDays(days));
            Lock = true;
            Activity.Add("lock", string.Format("{0}일 잠금 기간 시작", days));
        }
        /// <summary>끝난 잠금 기간을 정리</summary>
        public static void TidyLock() { if (Lock && !LockActive) { Lock = false; Kit.Set("lab.lock.until", null); Activity.Add("lock", "잠금 기간이 끝남"); } }

        // ── 하루 허용 시간 (가드 스레드에서만 셈) ──
        static string _day; static int _used, _dirty; static bool _warned;
        static string Today => DateTime.Now.ToString("yyyyMMdd");
        static void LoadDay()
        {
            if (_day == Today) return;
            _day = Today; _warned = false; _dirty = 0;
            _used = Kit.Get("lab.allowance.day", "") == _day ? (int)Kit.GetNum("lab.allowance.used", 0) : 0;
        }
        /// <summary>오늘 쓴 초 (가드가 아닌 프로세스는 저장된 값을 읽음)</summary>
        public static int UsedToday => _day == Today ? _used : Kit.Get("lab.allowance.day", "") == Today ? (int)Kit.GetNum("lab.allowance.used", 0) : 0;
        public static int LeftSeconds => Math.Max(0, AllowanceMin * 60 - UsedToday);

        /// <summary>1초마다: VRChat 이 켜져 있으면 1초 쓴 것으로 셈. 지금 VRChat 을 허용하는지 돌려준다</summary>
        public static bool AllowanceTick(bool playing)
        {
            if (!Allowance) return false;
            LoadDay();
            int limit = AllowanceMin * 60;
            if (playing && _used < limit)
            {
                _used++;
                if (++_dirty >= 15) Flush();
                int left = limit - _used;
                if (left == 300 && !_warned) { _warned = true; Guard.Say(I18n.T("오늘 VRChat 허용 시간이 5분 남았습니다")); }
                if (left == 0) { Flush(); Activity.Add("allowance", "오늘 허용 시간을 다 써서 VRChat 을 끕니다"); Guard.Say(I18n.T("오늘 VRChat 허용 시간을 다 썼습니다")); }
            }
            return _used < limit;
        }
        public static void Flush()
        {
            if (_day == null || _dirty == 0 && Kit.Get("lab.allowance.day", "") == _day) return;
            Kit.Set("lab.allowance.day", _day); Kit.Set("lab.allowance.used", _used); _dirty = 0;
        }

        // ── 웹 페이지 탭 닫기 ──
        static readonly string[] Browsers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "whale", "iexplore", "arc", "zen", "librewolf", "waterfox", "floorp", "thorium", "chromium", "yandex" };
        public static bool IsBrowser(string proc) => proc != null && Browsers.Contains(proc.ToLowerInvariant());
        /// <summary>제목에 VRChat 이 있는 창 (NoVRC 자신의 페이지는 빼고)</summary>
        public static bool IsVrcTitle(string title) =>
            !string.IsNullOrEmpty(title) && title.IndexOf("VRChat", StringComparison.OrdinalIgnoreCase) >= 0 && title.IndexOf("NoVRC", StringComparison.OrdinalIgnoreCase) < 0;

        static IntPtr _lastHw; static DateTime _lastAt;
        public static void WebCloseTick()
        {
            if (!WebClose) return;
            var hw = GetForegroundWindow();
            if (hw == IntPtr.Zero) return;
            var sb = new StringBuilder(512);
            GetWindowText(hw, sb, sb.Capacity);
            var title = sb.ToString();
            if (!IsVrcTitle(title)) return;
            GetWindowThreadProcessId(hw, out int pid);
            string name;
            try { using (var p = Process.GetProcessById(pid)) name = p.ProcessName; } catch { return; }
            if (!IsBrowser(name) || GetForegroundWindow() != hw) return;
            if (hw == _lastHw && (DateTime.Now - _lastAt).TotalSeconds < 3) return;   // 탭을 여러 개 닫지 않게
            _lastHw = hw; _lastAt = DateTime.Now;
            // 창이 그사이 바뀌었으면 다른 프로그램의 탭을 닫지 않게 한 번 더 본다
            sb.Clear(); GetWindowText(hw, sb, sb.Capacity); if (!IsVrcTitle(sb.ToString()) || GetForegroundWindow() != hw) return;
            keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero); keybd_event(VK_W, 0, 0, UIntPtr.Zero);
            keybd_event(VK_W, 0, KEYUP, UIntPtr.Zero); keybd_event(VK_CONTROL, 0, KEYUP, UIntPtr.Zero);
            Activity.Add("web", string.Format("VRChat 웹 페이지 탭을 닫았습니다 ({0})", name));
            Guard.Say(I18n.T("VRChat 웹 페이지 탭을 닫았습니다"));
        }

        // ── 자기 보호 ──
        static Process _wd;
        /// <summary>GUI 프로세스에서 10초마다: 지킴이 프로세스가 없으면 띄운다</summary>
        public static void WatchdogTick()
        {
            if (!Watchdog) return;
            try
            {
                if (_wd != null && !_wd.HasExited) return;
                _wd?.Dispose();
                _wd = Process.Start(new ProcessStartInfo(Kit.ExePath, "--watchdog " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Kit.ExeDir });
            }
            catch (Exception ex) { Kit.Log("자기 보호 시작 실패: " + ex.Message); }
        }

        /// <summary>정상으로 끝낼 때 (끝내기 · 업데이트 · 다시 시작): 지킴이가 다시 켜지 않게</summary>
        public static void MarkCleanExit() { if (Watchdog) Kit.Set("lab.watchdog.clean", (double)Process.GetCurrentProcess().Id); }

        /// <summary>지킴이를 다시 켤지: 실험 기능이 켜져 있고, 정상 종료 표시가 없고, 다른 NoVRC 가 없을 때</summary>
        public static bool ShouldRestart(int pid, bool otherRunning) => Watchdog && (int)Kit.GetNum("lab.watchdog.clean", 0) != pid && !otherRunning;

        /// <summary>novrc --watchdog &lt;pid&gt; — 그 프로세스가 끝날 때까지 기다렸다가, 강제로 꺼졌으면 다시 켠다</summary>
        public static int RunWatchdog(int pid)
        {
            using (var m = new Mutex(true, @"Local\NAMU.LABS.NoVRC.watchdog" + MainForm.Own, out bool first))
            {
                if (!first) return 0;
                Process main;
                try { main = Process.GetProcessById(pid); } catch { return 0; }
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                while (!main.WaitForExit(2000)) if (!Watchdog) return 0;
                Thread.Sleep(3000);   // 업데이트 · 다시 시작이면 그동안 새 NoVRC 가 뜸
                int me = Process.GetCurrentProcess().Id;
                bool other = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Kit.ExePath)).Any(p => { using (p) return p.Id != me; });
                if (!ShouldRestart(pid, other) || !File.Exists(Kit.ExePath)) return 0;
                Kit.Log("자기 보호: NoVRC 가 강제로 꺼져 다시 켭니다");
                Activity.Add("guard", "NoVRC 가 강제로 꺼져 다시 켰습니다 (자기 보호)");
                m.ReleaseMutex();
                try { Process.Start(new ProcessStartInfo(Kit.ExePath, "--tray") { UseShellExecute = false, WorkingDirectory = Kit.ExeDir }); } catch (Exception ex) { Kit.Log("자기 보호: 다시 켜기 실패 " + ex.Message); }
                return 0;
            }
        }

        const byte VK_CONTROL = 0x11, VK_W = 0x57; const uint KEYUP = 0x0002;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    }
}
