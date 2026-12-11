using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NowKit;

namespace NoVRC
{
    /// <summary>
    /// VRChat 을 마지막으로 언제 설치 · 실행했는지.
    ///  · 설치: 설치 폴더 · Steam 설치 기록(appmanifest)이 만들어진 시각, NoVRC 가 설치를 찾아 지운 시각
    ///  · 실행: VRChat 로그(LocalLow\VRChat\VRChat\output_log_*.txt)의 마지막 수정 시각,
    ///          Steam 의 LastPlayed (userdata\*\config\localconfig.vdf), NoVRC 가 끈 시각
    /// 완전 삭제로 흔적이 사라져도 보이도록, 볼 때마다 가장 최근 값을 NoVRC 설정에 남긴다.
    /// </summary>
    public static class History
    {
        public sealed class Info
        {
            public DateTime? Install, Run;
            public string InstallFrom = "", RunFrom = "";
            public int PlayMinutes = -1;
        }

        static DateTime? Stored(string k) { var v = Kit.GetNum(k, 0); return v > 0 ? DateTime.FromFileTimeUtc((long)v).ToLocalTime() : (DateTime?)null; }
        static void Store(string k, DateTime t) { var cur = Stored(k); if (cur == null || t > cur.Value.AddSeconds(1)) Kit.Set(k, (double)t.ToUniversalTime().ToFileTimeUtc()); }

        /// <summary>NoVRC 가 직접 본 일 (끔 · 지움)</summary>
        public static void SawRun() { Store("hist.run", DateTime.Now); Kit.Set("hist.runFrom", "novrc"); }
        public static void SawInstall(DateTime when) { Store("hist.install", when); Kit.Set("hist.installFrom", "novrc"); }

        /// <summary>지금 남아 있는 흔적을 읽어 기록을 갱신하고 결과를 돌려준다</summary>
        public static Info Read()
        {
            var i = new Info();
            void Inst(DateTime? t, string from) { if (t == null || t.Value.Year < 2000) return; if (i.Install == null || t > i.Install) { i.Install = t; i.InstallFrom = from; } }
            void Ran(DateTime? t, string from) { if (t == null || t.Value.Year < 2000 || t > DateTime.Now.AddMinutes(5)) return; if (i.Run == null || t > i.Run) { i.Run = t; i.RunFrom = from; } }

            // 남아 있는 설치본
            foreach (var x in Targets.Game().Where(x => !x.IsReg))
                try
                {
                    if (x.IsFile && x.Path.EndsWith(".acf", StringComparison.OrdinalIgnoreCase)) Inst(File.GetCreationTime(x.Path), I18n.T("Steam 설치 기록"));
                    else if (!x.IsFile && Targets.IsGameDir(x.Path)) Inst(Directory.GetCreationTime(x.Path), I18n.T("설치 폴더"));
                }
                catch { }

            // VRChat 로그
            try
            {
                var logs = Path.Combine(Targets.ProfileDir, @"AppData\LocalLow\VRChat\VRChat");
                if (Directory.Exists(logs))
                {
                    var last = Directory.GetFiles(logs, "output_log_*.txt").Select(f => (DateTime?)File.GetLastWriteTime(f)).DefaultIfEmpty(null).Max();
                    Ran(last, I18n.T("VRChat 로그"));
                }
            }
            catch { }

            // Steam 의 LastPlayed · 누적 플레이 시간
            foreach (var lib in Targets.SteamLibraries().Take(1))
            {
                var ud = Path.Combine(lib, "userdata");
                if (!Directory.Exists(ud)) continue;
                foreach (var acc in SafeDirs(ud))
                    try
                    {
                        var f = Path.Combine(acc, @"config\localconfig.vdf");
                        if (!File.Exists(f)) continue;
                        var (played, minutes) = SteamApp(File.ReadAllText(f), Targets.SteamAppId);
                        if (played > 0) Ran(DateTimeOffset.FromUnixTimeSeconds(played).LocalDateTime, "Steam");
                        if (minutes > i.PlayMinutes) i.PlayMinutes = minutes;
                    }
                    catch { }
            }

            // 남겨 둔 기록과 합치기 (흔적이 지워진 뒤에도 보이게)
            if (i.Install != null) Store("hist.install", i.Install.Value);
            if (i.Run != null) Store("hist.run", i.Run.Value);
            if (i.PlayMinutes >= 0) Kit.Set("hist.minutes", (double)i.PlayMinutes); else i.PlayMinutes = (int)Kit.GetNum("hist.minutes", -1);
            var si = Stored("hist.install"); if (si != null && (i.Install == null || si > i.Install.Value.AddSeconds(1))) { i.Install = si; i.InstallFrom = FromText(Kit.Get("hist.installFrom", "")); }
            else if (i.Install != null) Kit.Set("hist.installFrom", i.InstallFrom);
            var sr = Stored("hist.run"); if (sr != null && (i.Run == null || sr > i.Run.Value.AddSeconds(1))) { i.Run = sr; i.RunFrom = FromText(Kit.Get("hist.runFrom", "")); }
            else if (i.Run != null) Kit.Set("hist.runFrom", i.RunFrom);
            return i;
        }

        static string FromText(string s) => s == "novrc" ? I18n.T("NoVRC 가 막음") : s;

        /// <summary>localconfig.vdf 에서 앱 블록의 LastPlayed(유닉스 초) · Playtime(분)</summary>
        public static (long played, int minutes) SteamApp(string vdf, string appId)
        {
            long best = 0; int min = -1;
            foreach (Match m in Regex.Matches(vdf, "\"" + appId + "\"\\s*\\{"))
            {
                int depth = 0, start = m.Index + m.Length - 1, end = start;
                for (int k = start; k < vdf.Length; k++) { if (vdf[k] == '{') depth++; else if (vdf[k] == '}' && --depth == 0) { end = k; break; } }
                var block = vdf.Substring(start, end - start + 1);
                var lp = Regex.Match(block, "\"LastPlayed\"\\s*\"(\\d+)\"");
                if (lp.Success && long.TryParse(lp.Groups[1].Value, out var v) && v > best) best = v;
                var pt = Regex.Match(block, "\"Playtime\"\\s*\"(\\d+)\"");
                if (pt.Success && int.TryParse(pt.Groups[1].Value, out var p) && p > min) min = p;
            }
            return (best, min);
        }

        public static string When(DateTime? t)
        {
            if (t == null) return I18n.T("기록 없음");
            var d = DateTime.Now - t.Value;
            string ago = d.TotalMinutes < 1 ? I18n.T("방금") : d.TotalHours < 1 ? I18n.F("{0}분 전", (int)d.TotalMinutes) : d.TotalDays < 1 ? I18n.F("{0}시간 전", (int)d.TotalHours) : I18n.F("{0}일 전", (int)d.TotalDays);
            return t.Value.ToString("yyyy-MM-dd HH:mm") + " (" + ago + ")";
        }

        static string[] SafeDirs(string p) { try { return Directory.GetDirectories(p); } catch { return new string[0]; } }
    }
}
