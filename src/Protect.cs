using System;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace NoVRC
{
    /// <summary>
    /// 막기를 지키는 것들:
    ///  · 잠금 비밀번호 — 가드 끄기 · 막기 풀기 · 잠시 허용 · 시간표 · 끝내기 등 막기를 약하게 하는 일에 비밀번호를 묻는다
    ///    (PBKDF2 + 소금으로만 저장. 5번 틀리면 1분 기다림)
    ///  · 잠시 허용 — 정한 시간 동안만 막지 않고, 시간이 지나면 저절로 다시 막는다
    ///  · 차단 시간표 — 고른 요일 · 시간에만 막는다 (끄면 늘 막음)
    /// </summary>
    public static class Protect
    {
        // ── 잠금 비밀번호 ──
        public static bool HasPin => Kit.Get("pin.hash", "").Length > 0;

        static string Hash(string pin, byte[] salt)
        {
            using (var k = new Rfc2898DeriveBytes(pin ?? "", salt, 20000)) return Convert.ToBase64String(k.GetBytes(32));
        }

        public static void SetPin(string pin)
        {
            if (string.IsNullOrEmpty(pin)) { Kit.Set("pin.hash", null); Kit.Set("pin.salt", null); return; }
            var salt = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            Kit.Set("pin.salt", Convert.ToBase64String(salt));
            Kit.Set("pin.hash", Hash(pin, salt));
        }

        public static bool CheckPin(string pin)
        {
            if (!HasPin) return true;
            try
            {
                var want = Kit.Get("pin.hash", "");
                var got = Hash(pin, Convert.FromBase64String(Kit.Get("pin.salt", "")));
                int diff = want.Length ^ got.Length;
                for (int i = 0; i < Math.Min(want.Length, got.Length); i++) diff |= want[i] ^ got[i];
                return diff == 0;
            }
            catch { return false; }
        }

        static DateTime FailUntil => At("pin.failUntil") ?? DateTime.MinValue;

        /// <summary>비밀번호 확인 + 틀린 횟수 세기. 잠겨 있으면 null 대신 이유를 돌려준다</summary>
        public static string TryPin(string pin)
        {
            if (FailUntil > DateTime.Now) return I18n.F("비밀번호를 여러 번 틀렸습니다. {0}초 뒤에 다시 해 보세요.", Math.Max(1, (int)(FailUntil - DateTime.Now).TotalSeconds));
            if (CheckPin(pin)) { Kit.Set("pin.fail", null); return null; }
            int n = (int)Kit.GetNum("pin.fail", 0) + 1;
            if (n >= 5) { Kit.Set("pin.fail", null); SetAt("pin.failUntil", DateTime.Now.AddMinutes(1)); Activity.Add("pin", "잠금 비밀번호 5번 틀림"); return I18n.T("비밀번호를 5번 틀려 1분 동안 잠갔습니다."); }
            Kit.Set("pin.fail", n);
            return I18n.T("비밀번호가 틀렸습니다.");
        }

        /// <summary>막기를 약하게 하는 일을 해도 되는지 (잠금 기간 → 비밀번호 순서로 확인)</summary>
        public static bool Allow(IWin32Window owner, string what)
        {
            if (Labs.LockActive)
            {
                Dialogs.Info(owner, I18n.F("잠금 기간이라 바꿀 수 없습니다 — {0} 까지 (실험실 › 잠금 기간)", Labs.LockUntil.Value.ToString("yyyy-MM-dd HH:mm")), what);
                return false;
            }
            if (HasPin)
            {
                var s = Dialogs.Input(owner, I18n.F("{0} — 잠금 비밀번호를 넣으세요.", I18n.T(what)), "", "잠금 비밀번호", true);
                if (s == null) return false;
                var err = TryPin(s);
                if (err != null) { Dialogs.Error(owner, err); return false; }
            }
            if (Friend.On)
            {
                var s = Dialogs.Input(owner, I18n.F("{0} — 친구의 인증 앱에 뜨는 6자리를 넣으세요.", I18n.T(what)), "", "친구 코드");
                if (s == null) return false;
                var err = Friend.Try(s);
                if (err != null) { Dialogs.Error(owner, err); return false; }
            }
            return true;
        }

        /// <summary>명령줄: --pin 값 또는 물어보기</summary>
        public static bool CliAllow(string[] argv)
        {
            if (Labs.LockActive) { Cli.Err(I18n.F("잠금 기간이라 바꿀 수 없습니다 — {0} 까지 (실험실 › 잠금 기간)", Labs.LockUntil.Value.ToString("yyyy-MM-dd HH:mm"))); return false; }
            if (!HasPin) return CliFriend(argv);
            int i = Array.FindIndex(argv, a => a == "--pin");
            string pin = i >= 0 && i + 1 < argv.Length ? argv[i + 1] : null;
            if (pin == null)
            {
                if (Console.IsInputRedirected) { Cli.Err("잠금 비밀번호가 필요합니다 (--pin <비밀번호>)"); return false; }
                Console.Write(I18n.T("잠금 비밀번호: "));
                pin = ReadHidden();
            }
            var err = TryPin(pin);
            if (err != null) Cli.Err(err);
            return err == null && CliFriend(argv);
        }
        static bool CliFriend(string[] argv)
        {
            if (!Friend.On) return true;
            int i = Array.IndexOf(argv, "--code"); var c = i >= 0 && i + 1 < argv.Length ? argv[i + 1] : null;
            if (c == null)
            {
                if (Console.IsInputRedirected) { Cli.Err("친구 코드가 필요합니다 (--code <6자리>)"); return false; }
                Console.Write(I18n.T("친구 코드: ")); c = Console.ReadLine();
            }
            var err = Friend.Try(c); if (err != null) Cli.Err(err);
            return err == null;
        }

        static string ReadHidden()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                while (true)
                {
                    var k = Console.ReadKey(true);
                    if (k.Key == ConsoleKey.Enter) break;
                    if (k.Key == ConsoleKey.Backspace) { if (sb.Length > 0) sb.Length--; continue; }
                    if (!char.IsControl(k.KeyChar)) sb.Append(k.KeyChar);
                }
            }
            catch { return Console.ReadLine() ?? ""; }
            Console.WriteLine();
            return sb.ToString();
        }

        // ── 잠시 허용 ──
        public static DateTime? PauseUntil { get { var t = At("pauseUntil"); return t != null && t > DateTime.Now ? t : null; } }
        public static bool Paused => PauseUntil != null;
        public static void Pause(int minutes)
        {
            SetAt("pauseUntil", DateTime.Now.AddMinutes(minutes));
            Activity.Add("pause", string.Format("{0}분 동안 잠시 허용", minutes));
        }
        public static void Resume()
        {
            if (Kit.GetRaw("pauseUntil") == null) return;
            bool was = Paused;
            Kit.Set("pauseUntil", null);
            if (was) Activity.Add("resume", "잠시 허용을 끝내고 다시 막음");
        }
        public static readonly int[] PauseChoices = { 15, 30, 60, 120 };
        public static string Minutes(int m) => m % 60 == 0 ? I18n.F("{0}시간", m / 60) : I18n.F("{0}분", m);

        // ── 차단 시간표 ──
        public static bool SchedOn { get => Kit.GetBool("sched.on", false); set => Kit.Set("sched.on", value); }
        /// <summary>월 ~ 일 7글자 ("1111100" = 평일)</summary>
        public static string SchedDays { get { var d = Kit.Get("sched.days", "1111111"); return d.Length == 7 ? d : "1111111"; } set => Kit.Set("sched.days", value); }
        /// <summary>하루 중 분 (0~1439)</summary>
        public static int SchedFrom { get => (int)Kit.GetNum("sched.from", 0); set => Kit.Set("sched.from", value); }
        public static int SchedTo { get => (int)Kit.GetNum("sched.to", 0); set => Kit.Set("sched.to", value); }

        /// <summary>그 시각이 시간표 안인지 (시작 = 끝이면 하루 종일, 시작 > 끝이면 자정을 넘김 — 시작한 날의 요일로 봄)</summary>
        public static bool InSchedule(DateTime t, string days, int from, int to)
        {
            int Day(DateTime d) => ((int)d.DayOfWeek + 6) % 7;   // 월 = 0
            bool DayOn(DateTime d) => days.Length == 7 && days[Day(d)] == '1';
            int m = t.Hour * 60 + t.Minute;
            if (from == to) return DayOn(t);
            if (from < to) return DayOn(t) && m >= from && m < to;
            return m >= from ? DayOn(t) : m < to && DayOn(t.AddDays(-1));
        }

        /// <summary>지금 막아야 하는지 (가드 · 잠시 허용 · 시간표)</summary>
        public static bool Blocking => !Paused && (!SchedOn || InSchedule(DateTime.Now, SchedDays, SchedFrom, SchedTo));

        public static string SchedText()
        {
            if (!SchedOn) return I18n.T("늘 막음");
            var names = new[] { "월", "화", "수", "목", "금", "토", "일" };
            var d = SchedDays;
            string days = d == "1111111" ? I18n.T("매일") : d == "1111100" ? I18n.T("평일") : d == "0000011" ? I18n.T("주말") : string.Join(" ", Enumerable.Range(0, 7).Where(i => d[i] == '1').Select(i => I18n.T(names[i])));
            string time = SchedFrom == SchedTo ? I18n.T("하루 종일") : Hm(SchedFrom) + " ~ " + Hm(SchedTo);
            return days.Length == 0 ? I18n.T("요일을 고르지 않아 막지 않음") : days + " " + time;
        }
        public static string Hm(int m) => (m / 60).ToString("00") + ":" + (m % 60).ToString("00");

        // ── 시각 저장 ──
        internal static DateTime? At(string k) { var v = Kit.GetNum(k, 0); return v > 0 ? DateTime.FromFileTimeUtc((long)v).ToLocalTime() : (DateTime?)null; }
        internal static void SetAt(string k, DateTime t) => Kit.Set(k, (double)t.ToUniversalTime().ToFileTimeUtc());
    }
}
