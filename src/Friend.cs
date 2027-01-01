using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace NoVRC
{
    /// <summary>
    /// 실험실 › 친구 코드: 막기를 약하게 하려면 친구의 인증 앱에 뜨는 6자리가 필요하다.
    /// 흔히 쓰는 시간 기반 코드(RFC 6238, SHA-1, 30초, 6자리)라 친구는 아무 인증 앱이나 쓰면 되고, 인터넷 · 계정 · 서버가 없다.
    /// 열쇠는 처음 한 번만 보여 주고, 친구의 코드가 맞는 것을 확인해야 켜진다.
    /// </summary>
    public static class Friend
    {
        const string Abc = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        public static Func<DateTime> Utc = () => DateTime.UtcNow;
        public static bool On => Kit.GetBool("lab.friend", false) && Key != null;
        static byte[] Key { get { var s = Kit.Get("lab.friend.key", ""); try { return s.Length == 0 ? null : Convert.FromBase64String(s); } catch { return null; } } }

        public static byte[] NewKey() { var b = new byte[20]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
        public static string Base32(byte[] b)
        {
            var s = new StringBuilder(); int v = 0, n = 0;
            foreach (var x in b) { v = v << 8 | x; n += 8; while (n >= 5) { s.Append(Abc[v >> n - 5 & 31]); n -= 5; } v &= (1 << n) - 1; }
            if (n > 0) s.Append(Abc[v << 5 - n & 31]);
            return s.ToString();
        }
        public static long StepOf(DateTime utc) => (long)Math.Floor((utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds / 30);
        public static string Code(byte[] key, long step, int digits = 6)
        {
            var c = BitConverter.GetBytes(step); if (BitConverter.IsLittleEndian) Array.Reverse(c);
            using (var h = new HMACSHA1(key))
            {
                var d = h.ComputeHash(c); int o = d[19] & 15;
                int v = (d[o] & 127) << 24 | d[o + 1] << 16 | d[o + 2] << 8 | d[o + 3], m = 1; for (int i = 0; i < digits; i++) m *= 10;
                return (v % m).ToString(new string('0', digits));
            }
        }
        /// <summary>앞뒤 한 칸(30초)까지. 한 번 쓴 코드와 그보다 앞선 코드는 다시 쓸 수 없다. 맞으면 그 칸, 아니면 -1</summary>
        public static long Match(byte[] key, string code, long now, long used)
        {
            code = new string((code ?? "").Where(char.IsDigit).ToArray()); if (code.Length != 6) return -1;
            for (long s = now - 1; s <= now + 1; s++) if (s > used && Same(Code(key, s), code)) return s;
            return -1;
        }
        static bool Same(string a, string b) { int d = a.Length ^ b.Length; for (int i = 0; i < Math.Min(a.Length, b.Length); i++) d |= a[i] ^ b[i]; return d == 0; }

        /// <summary>코드 확인 + 틀린 횟수 세기 (5번이면 10분 쉼). 맞으면 null, 아니면 이유</summary>
        public static string Try(string code)
        {
            var wait = Protect.At("lab.friend.wait"); var now = Utc().ToLocalTime();
            if (wait != null && wait > now) return I18n.F("코드를 여러 번 틀렸습니다. {0}분 뒤에 다시 해 보세요.", Math.Max(1, (int)Math.Ceiling((wait.Value - now).TotalMinutes)));
            long m = Match(Key, code, StepOf(Utc()), (long)Kit.GetNum("lab.friend.used", 0));
            if (m >= 0) { Kit.Set("lab.friend.used", (double)m); Kit.Set("lab.friend.bad", null); return null; }
            int n = (int)Kit.GetNum("lab.friend.bad", 0) + 1;
            if (n >= 5) { Kit.Set("lab.friend.bad", null); Protect.SetAt("lab.friend.wait", now.AddMinutes(10)); Activity.Add("pin", "친구 코드 5번 틀림"); return I18n.T("코드를 5번 틀려 10분 동안 잠갔습니다."); }
            Kit.Set("lab.friend.bad", n); return I18n.T("코드가 맞지 않습니다. 친구에게 지금 뜨는 6자리를 다시 물어보세요.");
        }

        /// <summary>켜기: 열쇠를 보여 주고, 친구의 첫 코드가 맞으면 저장</summary>
        public static bool Setup(IWin32Window o)
        {
            var key = NewKey(); var text = Base32(key); var shown = string.Join(" ", Enumerable.Range(0, 8).Select(i => text.Substring(i * 4, 4)));
            if (Dialogs.Custom(o, "친구 코드 만들기", I18n.T("믿는 친구에게 아래 글자를 보내고, 친구의 인증 앱(예: Google Authenticator)에서 '설정 키 입력'으로 넣어 달라고 하세요. 종류는 '시간 기준'입니다.\n이 글자는 지금 한 번만 보여 드립니다. 직접 적어 두면 소용이 없습니다."),
                new[] { "친구가 넣었어요", "취소" }, b => { var t = new TInput(430); t.Box.Text = shown; t.Box.ReadOnly = true; b.Body.Controls.Add(t); }, 560) != 0) return false;
            var c = Dialogs.Input(o, "친구의 인증 앱에 지금 뜨는 6자리를 넣으세요.", "", "친구 코드 확인");
            if (c == null) return false;
            long m = Match(key, c, StepOf(Utc()), 0);
            if (m < 0) { Dialogs.Error(o, "코드가 맞지 않아 켜지 않았습니다. 두 기기의 시각이 맞는지 확인하고 처음부터 다시 해 주세요."); return false; }
            Kit.Set("lab.friend.key", Convert.ToBase64String(key)); Kit.Set("lab.friend.used", (double)m); Kit.Set("lab.friend", true); Activity.Add("lab", "친구 코드를 켬"); return true;
        }
        public static void Off() { foreach (var k in new[] { "", ".key", ".used", ".bad", ".wait" }) Kit.Set("lab.friend" + k, null); }
    }
}
