using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace NoVRC
{
    // 다짐 화면: 흔들릴 때 10분 · 참은 날 · 자주 흔들리는 시간 · 대신 할 일 · 한마디와 목표 / 설정의 '건드리지 않을 폴더'
    public sealed partial class MainForm
    {
        Label _urgeClock; Urge.Step _urgeStep;
        static string Clock(int s) => s / 60 + ":" + (s % 60).ToString("00");
        void UrgeTick()
        {
            if (_demo) return;
            if (Urge.State != _urgeStep) { RefreshPage(); return; }
            if (_urgeClock != null && !_urgeClock.IsDisposed && _urgeStep == Urge.Step.Waiting) _urgeClock.Text = Clock(Urge.Left);
        }

        void BuildResolve(FlowLayoutPanel f)
        {
            Header(f, "다짐", "막는 것 말고, 참는 것을 돕습니다. 모두 이 PC 안에만 남습니다.");
            BuildUrge(f);
            var days = _demo ? DemoDays() : Days.All; var (now, best) = Days.Streak(days, DateTime.Today);

            var c = new TCard("참은 날", I18n.F("지금 {0}일째 · 가장 길게 {1}일", now, best));
            Full(c, new DayGrid(days));
            Full(c, Sub("NoVRC 가 켜져 있던 날만 셉니다. 켜지 않은 날은 알 수 없어 비워 둡니다. 막은 시도가 있어도 하지 않았으면 참은 날입니다."));
            f.Controls.Add(c);

            var map = _demo ? DemoRisk() : RiskyHours.Of(Activity.Read(), DateTime.Now);
            var h = new TCard("자주 흔들리는 시간", "막은 시도를 요일과 시간으로 모았습니다 (최근 60일)");
            if (map.Day < 0) Full(h, Sub("시도가 사흘에 걸쳐 다섯 번 넘게 모이면 언제 자주 흔들리는지 보여 드립니다."));
            else
            {
                var names = new[] { "월요일", "화요일", "수요일", "목요일", "금요일", "토요일", "일요일" };
                Full(h, L.Text(I18n.F("{0} {1}에 가장 잦았습니다 ({2}번)", I18n.T(names[map.Day]), RiskyHours.SlotText(map.Slot), map.Top)));
                Full(h, new RiskGrid(map));
                var rc = new TCheck("그 시간 30분 전에 알려 주기") { Checked = _demo || RiskyHours.Remind };
                rc.CheckedChanged += (s, e) => { if (!_demo) RiskyHours.Remind = rc.Checked; };
                Full(h, rc);
            }
            f.Controls.Add(h);

            BuildTasks(f); BuildNote(f);
        }

        void BuildUrge(FlowLayoutPanel f)
        {
            var st = _demo ? Urge.Step.Waiting : Urge.State; _urgeStep = st; _urgeClock = null;
            var c = new TCard("흔들릴 때 10분", "하고 싶은 마음은 대개 몇 분이면 지나갑니다. 딱 10분만 다른 일을 해 보세요.");
            string task = _demo ? I18n.T(Urge.Examples[2]) : Urge.Task;
            if (st == Urge.Step.None)
            {
                var go = Btn("10분 시작", BtnKind.Primary); go.Click += (s, e) => { Urge.Begin(); RefreshPage(); };
                Full(c, go);
            }
            else if (st == Urge.Step.Waiting)
            {
                _urgeClock = L.Text(_demo ? "6:42" : Clock(Urge.Left)); _urgeClock.Font = T.Cur.Header; Row(c, "남은 시간", _urgeClock);
                if (task.Length > 0)
                {
                    var o = Btn("다른 일"); o.Enabled = _demo || Urge.Tasks.Count > 1; o.Click += (s, e) => { if (_demo) return; Urge.Another(); RefreshPage(); };
                    Row(c, "그동안", L.Row(L.Text(task), o));
                }
                else Full(c, Sub("아래 '대신 할 일' 에 적어 두면 여기서 하나씩 골라 드립니다."));
                if ((_demo ? I18n.T("일찍 자고 내일 아침에 웃기") : Urge.Note) is string n && n.Length > 0) Row(c, "나에게", L.Text(n));
                var stop = Btn("그만두기"); stop.Click += (s, e) => { if (_demo) return; Urge.Clear(); RefreshPage(); };
                Full(c, stop);
            }
            else
            {
                Full(c, L.Text("10분이 지났습니다. 지금은 어떤가요?"));
                var ok = Btn("지나갔어요", BtnKind.Primary); ok.Click += (s, e) => { Urge.Answer(true); RefreshPage(); };
                var no = Btn("아직 흔들려요, 한 번 더"); no.Click += (s, e) => { Urge.Answer(false); RefreshPage(); };
                Full(c, L.Row(ok, no));
            }
            int cnt = _demo ? 9 : Urge.Count, pass = _demo ? 8 : Urge.Passed;
            if (cnt > 0) Full(c, Sub(I18n.F("지금까지 {0}번 가운데 {1}번을 넘겼습니다.", cnt, pass)));
            var first = new TCheck("'잠시 허용' 은 10분을 먼저 보낸 뒤에만") { Checked = !_demo && Urge.First }; bool busy = false;
            first.CheckedChanged += (s, e) =>
            {
                if (_demo || busy) return;
                if (!first.Checked && !Protect.Allow(this, "10분 먼저 보내기 끄기")) { busy = true; first.Checked = true; busy = false; return; }
                Urge.First = first.Checked;
            };
            Full(c, first);
            f.Controls.Add(c);
        }

        void BuildTasks(FlowLayoutPanel f)
        {
            var c = new TCard("대신 할 일", "흔들릴 때 여기서 하나를 골라 드립니다.");
            var list = _demo ? Urge.Examples.Take(3).Select(x => I18n.T(x)).ToList() : Urge.Tasks;
            foreach (var t in list)
            {
                var tt = t; var rm = Btn("빼기"); rm.Click += (s, e) => { if (_demo) return; Urge.Tasks = Urge.Tasks.Where(x => x != tt).ToList(); RefreshPage(); };
                Full(c, L.Row(rm, L.Text(t)));
            }
            if (list.Count == 0) Full(c, Sub("아직 없습니다. 짧고 바로 할 수 있는 일이 좋습니다."));
            var add = Btn("더하기", BtnKind.Primary); add.Enabled = list.Count < Urge.Max;
            add.Click += (s, e) =>
            {
                if (_demo) return;
                var x = Dialogs.Input(this, "대신 할 일 (60자까지)", "", "대신 할 일"); if (string.IsNullOrWhiteSpace(x)) return;
                var l = Urge.Tasks; l.Add(x); Urge.Tasks = l; RefreshPage();
            };
            var ex = Btn("예시 넣기"); ex.Visible = list.Count == 0; ex.Click += (s, e) => { if (_demo) return; Urge.Tasks = Urge.Examples.Select(x => I18n.T(x)).ToList(); RefreshPage(); };
            Full(c, L.Row(add, ex));
            f.Controls.Add(c);
        }

        void BuildNote(FlowLayoutPanel f)
        {
            var c = new TCard("나에게 한마디 · 목표");
            var ed = Btn("바꾸기"); var note = _demo ? I18n.T("일찍 자고 내일 아침에 웃기") : Urge.Note;
            ed.Click += (s, e) => { if (_demo) return; var x = Dialogs.Input(this, "VRChat 을 막을 때와 10분 동안 보여 드릴 한마디 (120자까지, 비우면 없앰)", Urge.Note, "나에게 한마디"); if (x == null) return; Urge.Note = x; RefreshPage(); };
            Row(c, "한마디", L.Row(ed, L.Text(note.Length > 0 ? note : I18n.T("없음"), note.Length == 0)));
            var gs = Urge.Goals; var cb = new TCombo(140, gs.Select(g => (object)(g == 0 ? I18n.T("없음") : I18n.F("{0}일", g))).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(gs, _demo ? 30 : Urge.Goal)) };
            cb.SelectedIndexChanged += (s, e) => { if (!_demo) Urge.Goal = gs[cb.SelectedIndex]; };
            Row(c, "목표", L.Row(cb, L.Text("채우면 알려 드립니다", true)));
            f.Controls.Add(c);
        }

        // ── 설정 › 건드리지 않을 폴더 ──
        void BuildKeep(FlowLayoutPanel f)
        {
            var c = new TCard("건드리지 않을 폴더", "이 안의 프로그램은 끄지 않고, 파일도 지우지 않습니다. 다른 일에 쓰는 Unity 에디터나 작업 폴더를 넣어 두세요.");
            var list = _demo ? new List<string> { @"D:\Work\UnityEditor" } : KeepFolders.All;
            foreach (var d in list) { var dd = d; var rm = Btn("빼기"); rm.Click += (s, e) => { if (_demo) return; KeepFolders.Remove(dd); RefreshPage(); }; Full(c, L.Row(rm, L.Text(d))); }
            if (list.Count == 0) Full(c, Sub("없습니다."));
            var add = Btn("폴더 더하기");
            add.Click += (s, e) =>
            {
                if (_demo) return;
                using (var d = new FolderBrowserDialog { Description = I18n.T("건드리지 않을 폴더"), ShowNewFolderButton = false })
                {
                    if (d.ShowDialog(this) != DialogResult.OK || !Protect.Allow(this, "건드리지 않을 폴더 더하기")) return;
                    var why = KeepFolders.Add(d.SelectedPath); if (why != null) { Dialogs.Error(this, why); return; }
                    Activity.Add("guard", "건드리지 않을 폴더를 더함"); RefreshPage();
                }
            };
            Full(c, add);
            f.Controls.Add(c);
        }

        static List<Days.Day> DemoDays()
        {
            var l = new List<Days.Day>();
            for (int i = 80; i >= 0; i--) { if (i == 47 || i == 48) continue; l.Add(new Days.Day { Date = DateTime.Today.AddDays(-i), Tries = i % 9 == 3 ? 1 + i % 4 : 0, Minutes = i == 12 || i == 34 || i == 55 || i == 61 || i == 70 ? 45 : 0 }); }
            return l;
        }
        static RiskyHours.Map DemoRisk()
        {
            var m = new RiskyHours.Map { Total = 24, DaysSeen = 11, Day = 4, Slot = 7 };
            foreach (var (d, s, n) in new[] { (4, 7, 7), (5, 7, 4), (5, 0, 3), (6, 5, 2), (2, 6, 2), (0, 7, 1), (3, 7, 2), (4, 6, 3) }) m.N[d, s] = n;
            return m;
        }
    }

    /// <summary>날짜 칸 그림 (한 줄 = 요일, 한 칸 = 하루). 색만이 아니라 모양으로도 구분하고, 마우스를 올리면 날짜와 글이 나온다</summary>
    public sealed class DayGrid : Control
    {
        const int Weeks = 18;
        readonly Dictionary<DateTime, Days.Day> _d; readonly ToolTip _tip = new ToolTip(); DateTime _over;
        static int Cell => T.Dpi(15); static int Gap => T.Dpi(4);
        static int Head => T.Dpi(30);
        static DateTime First { get { var t = DateTime.Today; return t.AddDays(-(((int)t.DayOfWeek + 6) % 7) - 7 * (Weeks - 1)); } }
        public DayGrid(List<Days.Day> d)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            _d = d.GroupBy(x => x.Date).ToDictionary(g => g.Key, g => g.First()); Size = new Size(Math.Max(Head + Weeks * (Cell + Gap), Head + Legend.Sum(x => Cell + T.Dpi(21) + TextRenderer.MeasureText(I18n.T(x.text), T.Cur.Small).Width)), 7 * (Cell + Gap) + T.Fh(30));
            var s = Days.Streak(d, DateTime.Today); AccessibleRole = AccessibleRole.Graphic; AccessibleName = I18n.F("지금 {0}일째 · 가장 길게 {1}일", s.now, s.best);
        }
        static readonly (Days.Look look, string text)[] Legend = { (Days.Look.Clean, "참은 날"), (Days.Look.Tried, "시도를 막은 날"), (Days.Look.Played, "한 날"), (Days.Look.None, "기록 없음") };
        public static string Word(Days.Day d)
        {
            switch (Days.LookOf(d)) { case Days.Look.Clean: return I18n.T("참은 날"); case Days.Look.Tried: return I18n.F("참은 날 · 막은 시도 {0}번", d.Tries); case Days.Look.Played: return I18n.F("{0}분 했음", d.Minutes); default: return I18n.T("기록 없음"); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Surface); var names = new[] { "월", "화", "수", "목", "금", "토", "일" };
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for (int r = 0; r < 7; r += 2) TextRenderer.DrawText(g, I18n.T(names[r]), t.Small, new Rectangle(0, r * (Cell + Gap) - T.Dpi(2), Head - T.Dpi(4), Cell + T.Dpi(4)), t.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            for (int w = 0; w < Weeks; w++) for (int r = 0; r < 7; r++)
            {
                var day = First.AddDays(w * 7 + r); if (day > DateTime.Today) continue;
                _d.TryGetValue(day, out var d); Box(g, new Rectangle(Head + w * (Cell + Gap), r * (Cell + Gap), Cell, Cell), Days.LookOf(d));
                if (day == DateTime.Today) using (var p = new Pen(t.Text, T.Dpi(1))) g.DrawRectangle(p, Head + w * (Cell + Gap) - T.Dpi(2), r * (Cell + Gap) - T.Dpi(2), Cell + T.Dpi(3), Cell + T.Dpi(3));
            }
            int x = Head, y = 7 * (Cell + Gap) + T.Dpi(8);
            foreach (var (k, s) in Legend)
            {
                Box(g, new Rectangle(x, y, Cell, Cell), k); var z = TextRenderer.MeasureText(g, I18n.T(s), t.Small, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, I18n.T(s), t.Small, new Point(x + Cell + T.Dpi(5), y + (Cell - z.Height) / 2), t.SubText, TextFormatFlags.NoPadding); x += Cell + T.Dpi(5) + z.Width + T.Dpi(16);
            }
        }
        static void Box(Graphics g, Rectangle r, Days.Look k)
        {
            var t = T.Cur;
            if (k == Days.Look.None) { using (var p = new Pen(t.Border, T.Dpi(1))) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); return; }
            var c = k == Days.Look.Played ? t.Warn : t.Accent;
            using (var b = new SolidBrush(k == Days.Look.Tried ? Kit.Mix(t.Surface, c, 0.45) : c)) g.FillRectangle(b, r);
            if (k == Days.Look.Tried) using (var b = new SolidBrush(c)) g.FillEllipse(b, r.X + r.Width * 0.3f, r.Y + r.Height * 0.3f, r.Width * 0.4f, r.Height * 0.4f);
            if (k == Days.Look.Played) using (var p = new Pen(t.Surface, T.Dpi(2))) { int m = r.Width / 4; g.DrawLine(p, r.X + m, r.Y + m, r.Right - m - 1, r.Bottom - m - 1); g.DrawLine(p, r.Right - m - 1, r.Y + m, r.X + m, r.Bottom - m - 1); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int w = (e.X - Head) / (Cell + Gap), r = e.Y / (Cell + Gap); var day = e.X < Head || w >= Weeks || r >= 7 ? default : First.AddDays(w * 7 + r);
            if (day == _over) return; _over = day; _d.TryGetValue(day, out var d);
            if (day == default || day > DateTime.Today) _tip.Hide(this); else _tip.SetToolTip(this, day.ToString("yyyy-MM-dd") + "  " + Word(d));
        }
        protected override void Dispose(bool on) { if (on) _tip.Dispose(); base.Dispose(on); }
    }

    /// <summary>요일 × 3시간 칸. 칸 안에 횟수를 적어 색 없이도 읽을 수 있게</summary>
    public sealed class RiskGrid : Control
    {
        readonly RiskyHours.Map _m;
        static int CW => T.Dpi(46); static int CH => T.Fh(22); static int Head => T.Dpi(34);
        public RiskGrid(RiskyHours.Map m)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); _m = m; Size = new Size(Head + 8 * CW + T.Dpi(20), 8 * CH);
            AccessibleRole = AccessibleRole.Graphic; AccessibleName = I18n.T("자주 흔들리는 시간");
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Surface); var names = new[] { "월", "화", "수", "목", "금", "토", "일" };
            for (int s = 0; s < 8; s++) TextRenderer.DrawText(g, (s * 3).ToString("00"), t.Small, new Rectangle(Head + s * CW, 0, CW, CH), t.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            for (int d = 0; d < 7; d++)
            {
                TextRenderer.DrawText(g, I18n.T(names[d]), t.Small, new Rectangle(0, (d + 1) * CH, Head, CH), t.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                for (int s = 0; s < 8; s++)
                {
                    int n = _m.N[d, s]; double k = n == 0 ? 0 : 0.2 + 0.8 * n / Math.Max(1, _m.Top); var r = new Rectangle(Head + s * CW, (d + 1) * CH, CW - T.Dpi(3), CH - T.Dpi(3)); var fill = n == 0 ? t.Surface2 : Kit.Mix(t.Surface, t.Accent, k);
                    using (var b = new SolidBrush(fill)) g.FillRectangle(b, r);
                    if (n > 0) TextRenderer.DrawText(g, n.ToString(), t.Small, r, Kit.Luma(fill) > 0.55 ? Color.Black : Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }
    }
}
