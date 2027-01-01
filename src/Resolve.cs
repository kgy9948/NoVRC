using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NowKit;

namespace NoVRC
{
    /// <summary>
    /// 다짐 — 막는 것 말고 참는 것을 돕는 일:
    ///  · 흔들릴 때 10분: 충동은 대개 몇 분이면 지나간다. 10분을 세고, 그동안 할 일을 하나 골라 주고, 지나갔는지 묻는다
    ///  · 대신 할 일 (내 목록) · 나에게 한마디 · 목표 날
    ///  · 켜면 '잠시 허용' 은 10분을 먼저 보낸 뒤에만 (선택)
    /// </summary>
    public static class Urge
    {
        public const int Seconds = 600;
        public static Func<DateTime> Now = () => DateTime.Now;
        static DateTime? Start => Protect.At("urge.at");
        static string Doing { get => Kit.Get("urge.do", ""); set => Kit.Set("urge.do", value.Length == 0 ? null : value); }

        public enum Step { None, Waiting, Done }
        /// <summary>끝난 뒤 6시간까지 답을 기다린다. 시계를 뒤로 돌렸으면 없던 일로</summary>
        public static Step State
        {
            get
            {
                var s = Start; if (s == null) return Step.None;
                var t = (Now() - s.Value).TotalSeconds;
                return t < -5 || t > Seconds + 6 * 3600 ? Step.None : t < Seconds ? Step.Waiting : Step.Done;
            }
        }
        public static int Left => Start == null ? 0 : Math.Max(0, Seconds - (int)(Now() - Start.Value).TotalSeconds);
        public static string Task => Doing;

        public static void Begin() { Protect.SetAt("urge.at", Now()); Doing = Pick(""); Kit.Set("urge.told", null); }
        public static void Another() => Doing = Pick(Doing);
        /// <summary>답: 지나갔으면 기록, 아직이면 한 번 더</summary>
        public static void Answer(bool passed)
        {
            if (State != Step.Done) return;
            Kit.Set("urge.n", Kit.GetNum("urge.n", 0) + 1); Protect.SetAt("urge.done", Now());
            if (passed) { Kit.Set("urge.ok", Kit.GetNum("urge.ok", 0) + 1); Activity.Add("urge", "흔들렸지만 10분을 넘겼습니다"); Clear(); }
            else { Activity.Add("urge", "10분이 지났지만 아직 흔들립니다"); Begin(); }
        }
        public static void Clear() { Kit.Set("urge.at", null); Doing = ""; }
        public static int Count => (int)Kit.GetNum("urge.n", 0);
        public static int Passed => (int)Kit.GetNum("urge.ok", 0);

        /// <summary>'잠시 허용' 은 10분을 보낸 뒤 한 시간 안에만</summary>
        public static bool First { get => Kit.GetBool("urge.first", false); set => Kit.Set("urge.first", value); }
        public static bool MayPause => !First || State == Step.Done || Protect.At("urge.done") is DateTime d && Now() >= d.AddSeconds(-5) && Now() - d < TimeSpan.FromHours(1);

        // ── 대신 할 일 ──
        public const int Max = 30, Len = 60;
        static string Clean(string s, int max) { s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > max ? s.Substring(0, max).Trim() : s; }
        public static List<string> Tasks
        {
            get => Kit.Get("urge.tasks", "").Split('\n').Select(x => Clean(x, Len)).Where(x => x.Length > 0).Distinct().Take(Max).ToList();
            set => Kit.Set("urge.tasks", string.Join("\n", value.Select(x => Clean(x, Len)).Where(x => x.Length > 0).Distinct().Take(Max)));
        }
        public static readonly string[] Examples = { "물 한 잔 마시기", "창문 열고 기지개 켜기", "동네 한 바퀴 걷기", "좋아하는 노래 세 곡 듣기", "친구에게 안부 보내기" };
        static readonly Random Rnd = new Random();
        static string Pick(string not) { var l = Tasks.Where(x => x != not).ToList(); return l.Count == 0 ? not : l[Rnd.Next(l.Count)]; }

        // ── 나에게 한마디 · 목표 ──
        public static string Note { get => Clean(Kit.Get("urge.note", ""), 120); set { var s = Clean(value, 120); Kit.Set("urge.note", s.Length == 0 ? null : s); } }
        public static readonly int[] Goals = { 0, 7, 14, 30, 50, 100, 365 };
        public static int Goal { get => (int)Kit.GetNum("urge.goal", 0); set { Kit.Set("urge.goal", value == 0 ? null : (object)value); Kit.Set("urge.goalTold", null); } }

        /// <summary>가드가 1초마다: 10분이 끝난 것 · 목표에 닿은 것을 한 번씩 알린다</summary>
        public static void Tick(int cleanDays)
        {
            if (State == Step.Done && !Kit.GetBool("urge.told", false)) { Kit.Set("urge.told", true); Guard.Say(I18n.T("10분이 지났습니다. 지금은 어떤가요? NoVRC 를 열어 답해 주세요.")); }
            if (Goal > 0 && cleanDays >= Goal && (int)Kit.GetNum("urge.goalTold", 0) != Goal)
            {
                Kit.Set("urge.goalTold", Goal); Activity.Add("urge", string.Format("목표 {0}일을 채웠습니다", Goal)); Guard.Say(I18n.F("목표 {0}일을 채웠습니다. 잘하셨어요!", Goal));
            }
        }
    }

    /// <summary>날마다의 모습: 막은 시도 수 · VRChat 을 한 시간(분). data\days.tsv 에 400일까지</summary>
    public static class Days
    {
        public sealed class Day { public DateTime Date; public int Tries, Minutes; }
        public enum Look { None, Clean, Tried, Played }
        static readonly object Lock = new object();
        static SortedDictionary<DateTime, Day> _d; static bool _dirty; static DateTime _saved;
        static string FilePath => Path.Combine(Kit.DataDir, "days.tsv");

        static SortedDictionary<DateTime, Day> Load()
        {
            if (_d != null) return _d;
            _d = Parse(File.Exists(FilePath) ? Read(FilePath) : "");
            if (_d.Count == 0)   // 처음: 지금까지의 활동 기록에서
            {
                foreach (var e in Activity.Read()) { var x = At(e.At.Date); if (e.Kind == "kill" && e.Text.StartsWith("VRChat")) x.Tries++; }
                // VRChat 의 마지막 실행(로그 · Steam 기록)보다 뒤의 날은 하지 않은 날이다 (NoVRC 를 쓰기 시작한 날부터)
                var ran = Protect.At("hist.run"); var since = Protect.At("firstRun.at");
                if (since != null) for (var d = new[] { since.Value.Date, ran?.Date.AddDays(1) ?? since.Value.Date, DateTime.Today.AddDays(-399) }.Max(); d <= DateTime.Today; d = d.AddDays(1)) At(d);
                _dirty = _d.Count > 0;
            }
            return _d;
        }
        static string Read(string f) { try { return File.ReadAllText(f, Encoding.UTF8); } catch { return ""; } }
        static Day At(DateTime d) { if (!_d.TryGetValue(d, out var x)) _d[d] = x = new Day { Date = d }; return x; }

        public static SortedDictionary<DateTime, Day> Parse(string s)
        {
            var r = new SortedDictionary<DateTime, Day>();
            foreach (var l in (s ?? "").Split('\n'))
            {
                var p = l.Trim().Split('\t');
                if (p.Length < 3 || !DateTime.TryParseExact(p[0], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) || !int.TryParse(p[1], out var t) || !int.TryParse(p[2], out var m)) continue;
                r[d] = new Day { Date = d, Tries = Math.Max(0, t), Minutes = Math.Max(0, Math.Min(1440, m)) };
            }
            return r;
        }
        public static string Format(IEnumerable<Day> l) => string.Join("\n", l.OrderBy(x => x.Date).Skip(Math.Max(0, l.Count() - 400)).Select(x => x.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "\t" + x.Tries + "\t" + x.Minutes)) + "\n";

        /// <summary>가드가 도는 동안 1분마다 (오늘 NoVRC 가 켜져 있었다는 표시). playing = VRChat 이 지금 켜져 있음</summary>
        public static void Minute(bool playing) { if (Activity.Off) return; lock (Lock) { Load(); bool had = _d.ContainsKey(DateTime.Today); var x = At(DateTime.Today); if (playing) x.Minutes = Math.Min(1440, x.Minutes + 1); if (playing || !had) _dirty = true; } Save(false); }
        public static void Tried() { if (Activity.Off) return; lock (Lock) { Load(); At(DateTime.Today).Tries++; _dirty = true; } Save(false); }

        public static void Save(bool now)
        {
            lock (Lock)
            {
                if (!_dirty || _d == null || !now && DateTime.Now - _saved < TimeSpan.FromMinutes(5) && DateTime.Now >= _saved) return;
                try { Safe.Write(FilePath, Format(_d.Values)); _dirty = false; _saved = DateTime.Now; } catch (Exception ex) { Kit.Log("날짜 기록 실패: " + ex.Message); _saved = DateTime.Now; }
            }
        }
        public static List<Day> All { get { lock (Lock) return Load().Values.Select(x => new Day { Date = x.Date, Tries = x.Tries, Minutes = x.Minutes }).ToList(); } }
        public static Look LookOf(Day d) => d == null ? Look.None : d.Minutes > 0 ? Look.Played : d.Tries > 0 ? Look.Tried : Look.Clean;

        /// <summary>하지 않은 날이 이어진 가장 긴 길이와 지금 길이 (기록이 없는 날은 끊는다 — 모르는 날을 참은 날로 세지 않음)</summary>
        public static (int now, int best) Streak(IEnumerable<Day> days, DateTime today)
        {
            int run = 0, best = 0; DateTime? prev = null;
            foreach (var d in days.Where(x => x.Date <= today).OrderBy(x => x.Date))
            {
                if (d.Minutes > 0) run = 0; else run = prev != null && d.Date == prev.Value.AddDays(1) ? run + 1 : 1;
                best = Math.Max(best, run); prev = d.Date;
            }
            return (prev != null && (today - prev.Value).TotalDays <= 1 ? run : 0, best);
        }

        /// <summary>시험 · 화면 그림용</summary>
        internal static void SetForTest(IEnumerable<Day> l) { lock (Lock) { _d = new SortedDictionary<DateTime, Day>(l.ToDictionary(x => x.Date)); _dirty = false; } }
    }

    /// <summary>언제 자주 흔들리는지: 막은 시도를 요일 × 3시간 칸으로 (최근 60일)</summary>
    public static class RiskyHours
    {
        public sealed class Map { public int[,] N = new int[7, 8]; public int Total, DaysSeen, Day = -1, Slot = -1; public int Top => Day < 0 ? 0 : N[Day, Slot]; }
        public static Map Of(IEnumerable<Activity.Entry> log, DateTime now)
        {
            var m = new Map(); var ds = new HashSet<DateTime>();
            foreach (var e in log)
            {
                if (!Activity.IsBlock(e) || !e.Text.Contains("VRChat") || e.At > now || e.At < now.AddDays(-60)) continue;
                m.N[((int)e.At.DayOfWeek + 6) % 7, e.At.Hour / 3]++; m.Total++; ds.Add(e.At.Date);
            }
            m.DaysSeen = ds.Count;
            // 다섯 번 · 사흘은 모여야 '자주' 라고 한다
            if (m.Total >= 5 && m.DaysSeen >= 3)
                for (int d = 0; d < 7; d++) for (int s = 0; s < 8; s++) if (m.N[d, s] > m.Top) { m.Day = d; m.Slot = s; }
            if (m.Top < 2) { m.Day = m.Slot = -1; }
            return m;
        }
        public static string SlotText(int s) => I18n.F("{0}~{1}시", s * 3, s * 3 + 3);

        /// <summary>가장 잦은 칸이 시작하기 30분 전에 한 번 알림 (선택)</summary>
        public static bool Remind { get => Kit.GetBool("risk.remind", false); set => Kit.Set("risk.remind", value); }
        public static bool Due(Map m, DateTime now)
        {
            if (m.Day < 0) return false;
            var soon = now.AddMinutes(30);
            return ((int)soon.DayOfWeek + 6) % 7 == m.Day && soon.Hour == m.Slot * 3 && soon.Minute < 30 && now.AddMinutes(30).Date.AddHours(m.Slot * 3) >= now;
        }
        public static void Tick()
        {
            if (!Remind) return;
            var today = DateTime.Now.ToString("yyyyMMdd"); if (Kit.Get("risk.told", "") == today) return;
            if (!Due(Of(Activity.Read(), DateTime.Now), DateTime.Now)) return;
            Kit.Set("risk.told", today);
            var t = Urge.Tasks; Guard.Say(I18n.T("곧 자주 흔들리던 시간입니다.") + (t.Count > 0 ? " " + I18n.F("미리 해 둘 일: {0}", t[DateTime.Now.DayOfYear % t.Count]) : " " + I18n.T("다른 할 일을 미리 정해 두면 도움이 됩니다.")));
        }
    }

    public static class Safe
    {
        /// <summary>옆에 다 쓴 뒤 바꿔 끼운다: 중간에 꺼지거나 디스크가 꽉 차도 옛 내용이 남는다</summary>
        public static void Write(string path, string text, Encoding enc = null)
        {
            var tmp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp";
            try
            {
                using (var f = new FileStream(tmp, FileMode.CreateNew)) { var b = (enc ?? new UTF8Encoding(false)).GetPreamble().Concat((enc ?? new UTF8Encoding(false)).GetBytes(text)).ToArray(); f.Write(b, 0, b.Length); f.Flush(true); }
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            finally { try { File.Delete(tmp); } catch { } }
        }
    }
}
