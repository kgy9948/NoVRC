using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using NowKit;

namespace NoVRC
{
    /// <summary>켜져 있는 프로그램을 보고 끄는 일은 모두 여기로. 시험은 가짜 목록(Fake)으로 한다 (진짜 프로세스를 켜지 않음)</summary>
    public interface IProcs
    {
        List<(int pid, string name)> All();
        string PathOf(int pid);
        DateTime? Started(int pid);
        bool Kill(int pid);
        /// <summary>창 닫기 부탁 (저장할지 물을 수 있게). 부탁한 창 수</summary>
        int AskClose(int pid);
    }

    public static class Procs
    {
        public static IProcs Cur = new RealProcs();

        /// <summary>원격 접속 · 보안 프로그램: 어떤 폴더에 있든 끄지 않는다 (이 PC 에 닿는 길이 끊기지 않게)</summary>
        static readonly HashSet<string> Remote = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "TeamViewer", "TeamViewer_Service", "tv_w32", "tv_x64", "AnyDesk", "rustdesk", "parsecd", "pservice", "remoting_host", "remoting_desktop", "mstsc", "rdpclip", "sshd", "FarHand",
            "UltraViewer_Desktop", "UltraViewer_Service", "winvnc", "winvnc4", "vncserver", "tvnserver", "SunloginClient", "ToDesk", "ToDesk_Service", "msrdc", "splashtop", "SRServer", "sunshine", "tailscaled", "wireguard",
        };

        /// <summary>끄면 안 되는 것: Windows 의 것 · NoVRC 자신 · 원격 접속 · 사용자가 지키기로 한 폴더</summary>
        public static bool Never(int pid, string name, string path)
        {
            if (pid <= 4 || pid == Me || Remote.Contains(name ?? "")) return true;
            if (string.IsNullOrEmpty(path)) return false;
            return Paths.Inside(path, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) || path.Equals(Kit.ExePath, StringComparison.OrdinalIgnoreCase) || KeepFolders.Covers(path);
        }
        static readonly int Me = Process.GetCurrentProcess().Id;

        sealed class RealProcs : IProcs
        {
            public List<(int pid, string name)> All()
            {
                var r = new List<(int, string)>();
                Process[] ps; try { ps = Process.GetProcesses(); } catch { return r; }
                foreach (var p in ps) using (p) try { r.Add((p.Id, p.ProcessName)); } catch { }
                // 자체 시험 폴더로 돌 때는 그 폴더 안의 것만 (진짜 프로그램을 끄지 않게)
                return Targets.TestRoot == null ? r : r.Where(x => Paths.Inside(PathOf(x.Item1), Targets.TestRoot)).ToList();
            }

            /// <summary>최소 권한으로 실행 파일 경로만 읽는다</summary>
            public string PathOf(int pid)
            {
                var h = OpenProcess(QUERY, false, pid); if (h == IntPtr.Zero) return null;
                try { var sb = new StringBuilder(1024); int len = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref len) ? sb.ToString(0, len) : null; }
                finally { CloseHandle(h); }
            }
            public DateTime? Started(int pid)
            {
                var h = OpenProcess(QUERY, false, pid); if (h == IntPtr.Zero) return null;
                try { return GetProcessTimes(h, out long c, out _, out _, out _) ? DateTime.FromFileTimeUtc(c).ToLocalTime() : (DateTime?)null; }
                finally { CloseHandle(h); }
            }

            /// <summary>끄기: TerminateProcess → 막히면(안티치트 보호 등) 창 닫기 부탁</summary>
            public bool Kill(int pid)
            {
                var h = OpenProcess(TERMINATE | SYNCHRONIZE, false, pid);
                if (h != IntPtr.Zero)
                    try { if (TerminateProcess(h, 1)) { WaitForSingleObject(h, 3000); return true; } } finally { CloseHandle(h); }
                int n = AskClose(pid);
                if (n > 0) Kit.Log("강제 종료가 막혀 창 닫기 요청을 보냈습니다: pid " + pid);
                return n > 0;
            }
            public int AskClose(int pid)
            {
                int n = 0;
                EnumWindows((hw, l) => { GetWindowThreadProcessId(hw, out int wp); if (wp == pid && IsWindowVisible(hw) && GetWindow(hw, 4) == IntPtr.Zero) { PostMessage(hw, 0x0010, IntPtr.Zero, IntPtr.Zero); n++; } return true; }, IntPtr.Zero);
                return n;
            }

            const int TERMINATE = 0x0001, QUERY = 0x1000, SYNCHRONIZE = 0x00100000;
            delegate bool EnumProc(IntPtr h, IntPtr l);
            [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
            [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint code);
            [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
            [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
            [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long created, out long exited, out long kernel, out long user);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
            [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
            [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
            [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
            [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
            [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        }
    }

    public static class Paths
    {
        public static string Full(string p) { try { return System.IO.Path.GetFullPath(p).TrimEnd('\\'); } catch { return null; } }
        /// <summary>p 가 dir 자체이거나 그 안</summary>
        public static bool Inside(string p, string dir)
        {
            if (string.IsNullOrEmpty(p) || string.IsNullOrEmpty(dir)) return false;
            p = p.TrimEnd('\\'); dir = dir.TrimEnd('\\');
            return p.Equals(dir, StringComparison.OrdinalIgnoreCase) || p.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>사용자가 정한 '건드리지 않을 폴더': 여기 든 것은 끄지도 지우지도 않는다 (설정 keep.dirs, 줄마다 하나)</summary>
    public static class KeepFolders
    {
        public const int Max = 20;
        public static List<string> All => Kit.Get("keep.dirs", "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 3).Take(Max).ToList();
        /// <summary>안 되면 이유, 되면 null</summary>
        public static string Add(string dir)
        {
            var f = Paths.Full(dir);
            if (f == null || f.Length <= 3 || f.Contains("\n") || !System.IO.Directory.Exists(f)) return I18n.T("드라이브 전체가 아닌, 있는 폴더를 골라 주세요.");
            if (Paths.Inside(Environment.GetFolderPath(Environment.SpecialFolder.Windows), f) || Paths.Inside(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), f)) return I18n.T("너무 넓은 폴더라 넣을 수 없습니다.");
            // VRChat 자체는 이 방법으로 풀 수 없게
            if (Targets.SteamLibraries().Any(l => Paths.Inside(l, f)) || Targets.Game().Any(g => !g.IsReg && (Paths.Inside(g.Path, f) || Paths.Inside(f, g.Path)))) return I18n.T("VRChat 이 놓이는 폴더라 넣을 수 없습니다.");
            var l2 = All; if (l2.Any(x => Paths.Inside(f, x))) return null;
            if (l2.Count >= Max) return I18n.F("{0}개까지 넣을 수 있습니다.", Max);
            l2.Add(f); Kit.Set("keep.dirs", string.Join("\n", l2)); return null;
        }
        public static void Remove(string dir) => Kit.Set("keep.dirs", string.Join("\n", All.Where(x => !x.Equals(dir, StringComparison.OrdinalIgnoreCase))));
        public static bool Covers(string path) => All.Any(k => Paths.Inside(path, k));
        /// <summary>지우려는 폴더 안에 지키는 폴더가 있는가</summary>
        public static bool Holds(string dir) => All.Any(k => Paths.Inside(k, dir));
    }
}
