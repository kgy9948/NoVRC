using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace NoVRC
{
    /// <summary>
    /// 처음 설정 마법사: 모양 → 시작 → 막기 → 보호 → 실험실 → 끝.
    /// 고르는 즉시 적용 (설정 화면과 같은 확인 · 비밀번호 · 경고 · 관리자 권한을 그대로 거침). 아무것도 안 고르면 동작이 바뀌지 않음.
    /// 처음 켤 때 한 번 (열면 '본 것' — 중간에 닫아도), 설정 › '처음 설정 다시' 로 언제든.
    /// 키보드: Enter · → 다음, ← 이전, Esc 닫기, 1~9 이 화면의 항목을 차례로.
    /// </summary>
    public sealed class SetupWizard : ThemedForm
    {
        public static bool Pending => !Kit.GetBool("setup.done", false);
        public static void MarkSeen() => Kit.Set("setup.done", true);
        /// <summary>열려 있는 중 (두 번 열지 않게)</summary>
        public static bool Busy { get; private set; }

        static readonly string[] Steps = { "모양", "시작", "막기", "보호", "실험실", "끝" };
        static readonly string[] Descs =
        {
            "화면 모양과 언어를 고릅니다. 고르면 바로 바뀝니다.",
            "NoVRC 를 언제 · 어떻게 켤지 고릅니다.",
            "VRChat 을 어떻게 막을지 고릅니다. 그대로 두면 지금 기본값으로 막습니다.",
            "다른 사람이 (또는 마음이 약해진 내가) 막기를 쉽게 풀지 못하게 합니다.",
            "새로 시험 중인 기능입니다. 모두 기본으로 꺼져 있습니다.",
            "설정을 마쳤습니다. 아래는 지금 설정입니다.",
        };

        int _step, _restartAt = -1;
        readonly Panel _body;
        readonly FlowLayoutPanel _dots;
        readonly Label _title, _desc;
        readonly TButton _back, _next;
        readonly List<Control> _keys = new List<Control>();

        /// <summary>마법사를 연다. 테마 · 언어를 바꿨으면 true (불러낸 창을 다시 만들어야 함)</summary>
        public static bool Run(IWin32Window owner, int start = 0)
        {
            if (Busy) return false;
            Busy = true; MarkSeen();
            bool changed = false; int step = start;
            try
            {
                while (true)
                {
                    using (var w = new SetupWizard(step))
                    {
                        if (owner == null) { w.StartPosition = FormStartPosition.CenterScreen; w.ShowInTaskbar = true; w.ShowDialog(); }
                        else w.ShowDialog(owner);
                        if (w._restartAt < 0) break;
                        // 테마 · 언어가 바뀜: 새 모양으로 같은 단계를 다시 연다
                        step = w._restartAt; changed = true;
                        I18n.Init(Kit.Get("lang", "auto")); Kit.ApplyTheme();
                    }
                }
            }
            finally { Busy = false; }
            return changed;
        }

        SetupWizard(int step)
        {
            T.DpiScale = T.FormScale(this);
            var t = T.Cur;
            Text = "NoVRC 처음 설정";
            ShowMinMax = false; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { }
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(T.Dpi(780), wa.Width - 40), Math.Min(T.Dpi(640), wa.Height - 40));
            MinimumSize = new Size(Math.Min(T.Dpi(600), wa.Width - 40), Math.Min(T.Dpi(460), wa.Height - 40));
            KeyPreview = true;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = t.Window, Margin = Padding.Empty, Padding = Padding.Empty };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var head = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill, BackColor = t.Window, Padding = new Padding(T.Dpi(28), T.Dpi(14), T.Dpi(20), 0), Margin = Padding.Empty };
            _dots = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(10)) };
            _title = new Label { AutoSize = true, Font = t.Header, ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(2)) };
            _desc = new Label { AutoSize = true, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(4)), MaximumSize = new Size(T.Dpi(700), 0) };
            head.Controls.Add(_dots); head.Controls.Add(_title); head.Controls.Add(_desc);

            _body = new Panel { Dock = DockStyle.Fill, BackColor = t.Window, Margin = Padding.Empty };

            var foot = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, BackColor = Kit.Mix(t.Window, t.Text, t.Dark ? 0.04 : 0.03), Padding = new Padding(T.Dpi(20), T.Dpi(10), T.Dpi(20), T.Dpi(10)), Margin = Padding.Empty };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var skip = new TButton("모두 건너뛰기", BtnKind.Normal, "");
            skip.Click += (s, e) => Close();
            var hint = new Label { AutoSize = true, ForeColor = t.SubText, BackColor = Color.Transparent, Font = t.Small, Text = "Enter 다음 · ← 이전 · Esc 닫기 · 1~9 항목 고르기", Margin = new Padding(T.Dpi(8), T.Dpi(9), 0, 0) };
            var left = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty };
            left.Controls.Add(skip); left.Controls.Add(hint);
            _back = new TButton("이전", BtnKind.Normal, "");
            _back.Click += (s, e) => Go(_step - 1);
            _next = new TButton("다음", BtnKind.Primary, "") { Margin = Padding.Empty };
            _next.Click += (s, e) => { if (_step >= Steps.Length - 1) Close(); else Go(_step + 1); };
            var right = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty };
            right.Controls.Add(_back); right.Controls.Add(_next);
            foot.Controls.Add(left, 0, 0); foot.Controls.Add(right, 1, 0);

            root.Controls.Add(head, 0, 0); root.Controls.Add(_body, 0, 1); root.Controls.Add(foot, 0, 2);
            Controls.Add(root);
            Go(step);
        }

        // ── 단계 바꾸기 ──
        void Go(int step)
        {
            _step = Math.Max(0, Math.Min(Steps.Length - 1, step));
            var t = T.Cur;
            _dots.Controls.Clear();
            for (int i = 0; i < Steps.Length; i++)
            {
                int ii = i;
                var d = new Label
                {
                    AutoSize = true, BackColor = Color.Transparent, Cursor = Cursors.Hand, Margin = new Padding(0, 0, T.Dpi(14), 0),
                    Text = (i + 1) + ". " + I18n.T(Steps[i]),
                    Font = i == _step ? t.Bold : t.Small,
                    ForeColor = i == _step ? t.Accent : i < _step ? t.Text : t.SubText,
                };
                d.Click += (s, e) => Go(ii);
                _dots.Controls.Add(d);
            }
            _title.Text = (_step + 1) + " / " + Steps.Length + "  " + I18n.T(Steps[_step]);
            _desc.Text = Descs[_step];
            _back.Enabled = _step > 0;
            _next.Text = _step >= Steps.Length - 1 ? "시작하기" : "다음";
            _next.Fit();
            _keys.Clear();
            NoFlicker.Freeze(_body, () =>
            {
                foreach (Control c in _body.Controls.Cast<Control>().ToList()) { _body.Controls.Remove(c); c.Dispose(); }
                Action<FlowLayoutPanel> build = _step == 0 ? Look : _step == 1 ? (Action<FlowLayoutPanel>)Start : _step == 2 ? Block : _step == 3 ? Guarding : _step == 4 ? (Action<FlowLayoutPanel>)LabsStep : Done;
                var host = KitForm.CardHost(build);
                _body.Controls.Add(host);
                (host.Tag as Action)?.Invoke();
            });
        }
        void Again() { if (!IsDisposed) BeginInvoke(new Action(() => { if (!IsDisposed) Go(_step); })); }

        /// <summary>켜기 · 끄기 칸. change 가 false 면 원래대로 되돌림 (취소 · 비밀번호 틀림)</summary>
        TCheck Check(string text, bool value, Func<bool, bool> change, bool enabled = true)
        {
            var c = new TCheck(text) { Checked = value, Enabled = enabled };
            bool busy = false;
            c.CheckedChanged += (s, e) =>
            {
                if (busy) return;
                bool ok;
                try { ok = change(c.Checked); } catch (Exception ex) { Kit.Log("처음 설정: " + ex.Message); ok = false; }
                if (!ok) { busy = true; c.Checked = !c.Checked; busy = false; }
                Again();
            };
            if (enabled) _keys.Add(c);
            return c;
        }
        TCheck Radio(string text, string group, bool value, Action pick)
        {
            var c = new TCheck(text, true, group) { Checked = value };
            c.CheckedChanged += (s, e) => { if (c.Checked && !value) pick(); };
            _keys.Add(c);
            return c;
        }
        TButton Button(string text, BtnKind kind, Action click)
        {
            var b = new TButton(text, kind, "");
            b.Click += (s, e) => click();
            _keys.Add(b);
            return b;
        }
        static Label Sub(string s) => KitForm.Sub(s);
        static string OnOff(bool b) => b ? I18n.T("켜짐") : I18n.T("꺼짐");

        // ── ① 모양 ──
        void Look(FlowLayoutPanel f)
        {
            var th = new TCard("테마");
            string cur = Kit.Get("theme", "auto");
            foreach (var k in Kit.ThemeChoices)
            {
                string kk = k;
                KitForm.Full(th, Radio(Kit.ThemeLabel(k), "theme", k == cur, () => { Kit.Set("theme", kk); Restart(); }));
            }
            KitForm.Full(th, Sub("기본은 '자동' — Windows 의 밝은/어두운 모드를 따라 심플 라이트 · 심플 다크로 바뀝니다."));
            f.Controls.Add(th);

            var lg = new TCard("언어");
            string lang = Kit.Get("lang", "auto");
            var keys = new[] { "auto", "ko", "en" }; var names = new[] { "자동 (Windows 언어)", "한국어", "English" };
            for (int i = 0; i < keys.Length; i++)
            {
                string kk = keys[i];
                KitForm.Full(lg, Radio(names[i], "lang", kk == lang, () => { Kit.Set("lang", kk); Restart(); }));
            }
            f.Controls.Add(lg);
        }
        void Restart() { _restartAt = _step; BeginInvoke(new Action(Close)); }

        // ── ② 시작 ──
        void Start(FlowLayoutPanel f)
        {
            bool adm = AdminMode.On;
            var c = new TCard("시작");
            KitForm.Full(c, Check("Windows 에 로그인하면 알림 영역에서 시작 (권장)", adm || MainForm.AutoRun, v => MainForm.SetAutoRun(this, v), !adm));
            if (adm) KitForm.Full(c, Sub("관리자 모드가 켜져 있어 로그인할 때 작업 스케줄러로 관리자 권한으로 시작합니다."));
            KitForm.Full(c, Check("조용한 모드 — 알림 영역 아이콘 · 알림을 숨기고 VRChat 만 막기", MainForm.Quiet, v => { MainForm.SetQuiet(this, v); return true; }));
            KitForm.Full(c, Sub("조용한 모드에서는 창을 닫으면 아무것도 보이지 않습니다. NoVRC 를 다시 실행하거나 novrc show 로 창을 엽니다."));
            f.Controls.Add(c);

            var a = new TCard("관리자 모드");
            KitForm.Full(a, Check("관리자 모드 — 로그인할 때 관리자 권한으로 시작 (서비스로 도는 VR 프로그램까지 막기)", adm, v => MainForm.SetAdminMode(this, v, false)));
            KitForm.Full(a, Sub("Meta Horizon Link · Virtual Desktop 처럼 서비스로 도는 프로그램은 관리자 권한이 있어야 멈출 수 있습니다. 서비스 · 드라이버를 설치하지 않고 작업 스케줄러만 씁니다."));
            KitForm.Full(a, Sub("켜거나 끄면 그때 권한 요청(UAC)이 뜹니다. 필요 없으면 꺼 둔 채로 두세요."));
            f.Controls.Add(a);
        }

        // ── ③ 막기 ──
        void Block(FlowLayoutPanel f)
        {
            var c = new TCard("VRChat");
            KitForm.Full(c, Check("VRChat 막기 (켜지면 끄기)", Guard.On, v =>
            {
                if (!v && (!Dialogs.Confirm(this, "가드를 끄면 VRChat 을 막지 않습니다. 끌까요?", "끄기", "취소", true) || !Protect.Allow(this, "가드 끄기"))) return false;
                Guard.On = v; return true;
            }));
            KitForm.Full(c, Check("VRChat 이 설치되면 바로 지우기", Guard.AutoDelete, v =>
            {
                if (!v && !Protect.Allow(this, "설치 감시 끄기")) return false;
                Guard.AutoDelete = v; return true;
            }));
            KitForm.Full(c, Check("VRChat 을 끄거나 지우면 알림 띄우기", Guard.Notify, v => { Guard.Notify = v; return true; }));
            f.Controls.Add(c);

            var g = new TCard("함께 막기");
            foreach (Group gr in Enum.GetValues(typeof(Group)))
            {
                var gg = gr;
                KitForm.Full(g, Check(Apps.GroupName(gr), Apps.GroupOn(gr), v =>
                {
                    if (!v && !Protect.Allow(this, "묶음 막기 풀기")) return false;
                    Apps.SetGroup(gg, v); Guard.Refresh(); return true;
                }));
                KitForm.Full(g, Sub(gr == Group.VR ? "막으면 VRChat 말고 다른 VR 게임 · 앱도 쓰지 못합니다." : gr == Group.Tools ? "막으면 VRChat 말고 다른 Unity 작업도 막힙니다." : "VRChat 과 함께 쓰는 도구입니다."));
            }
            KitForm.Full(g, Sub("프로그램을 하나씩 고르려면 'VR · 애드온 · 도구' 화면을 쓰세요."));
            f.Controls.Add(g);

            var sc = new TCard("차단 시간표");
            KitForm.Row(sc, "지금", L.Text(Protect.SchedText()));
            KitForm.Full(sc, Sub("고른 요일 · 시간에만 막으려면 설정 › 차단 시간표에서 정합니다. 기본은 늘 막음입니다."));
            f.Controls.Add(sc);
        }

        // ── ④ 보호 ──
        void Guarding(FlowLayoutPanel f)
        {
            var pc = new TCard("잠금 비밀번호", "가드 끄기 · 막기 풀기 · 잠시 허용 · 시간표 바꾸기 · 끝내기에 비밀번호를 묻습니다.");
            bool has = Protect.HasPin;
            KitForm.Row(pc, "상태", L.Text(has ? I18n.T("켜짐") : I18n.T("꺼짐 — 누구나 가드를 끌 수 있습니다")));
            if (!has)
                KitForm.Full(pc, Button("비밀번호 정하기", BtnKind.Primary, () =>
                {
                    var p = MainForm.AskNewPin(this); if (p == null) return;
                    Protect.SetPin(p); Activity.Add("pin", "잠금 비밀번호를 정함"); Dialogs.Info(this, "잠금 비밀번호를 정했습니다."); Again();
                }));
            else
                KitForm.Full(pc, Button("바꾸기", BtnKind.Normal, () =>
                {
                    if (!Protect.Allow(this, "비밀번호 바꾸기")) return;
                    var p = MainForm.AskNewPin(this); if (p == null) return;
                    Protect.SetPin(p); Activity.Add("pin", "잠금 비밀번호를 바꿈"); Dialogs.Info(this, "잠금 비밀번호를 바꿨습니다.");
                }));
            KitForm.Full(pc, Sub("5번 틀리면 1분 동안 잠깁니다. 명령줄은 --pin <비밀번호> 로 넣거나 물어볼 때 넣습니다.\n잊었을 때는 설정 폴더의 settings.json 에서 pin.hash 를 지우면 풀립니다 — NoVRC 는 일반 사용자 권한으로만 돌아 설정 파일을 직접 고치는 것까지는 막지 못합니다."));
            KitForm.Full(pc, Sub("비밀번호는 설정 › 잠금 비밀번호에서 바꾸거나 없앨 수 있습니다."));
            f.Controls.Add(pc);
        }

        // ── ⑤ 실험실 ──
        void LabsStep(FlowLayoutPanel f)
        {
            Labs.TidyLock();
            var warn = new TCard("⚠ 주의");
            KitForm.Full(warn, L.Text("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요."));
            f.Controls.Add(warn);

            var c = new TCard("실험 기능");
            foreach (var (id, name, on) in new[] { ("watchdog", "🧪 자기 보호", Labs.Watchdog), ("webclose", "🧪 VRChat 웹 페이지 탭 닫기", Labs.WebClose), ("lock", "🧪 잠금 기간", Labs.LockActive), ("allowance", "🧪 하루 허용 시간", Labs.Allowance) })
            {
                string iid = id;
                KitForm.Full(c, Check(name, on, v => MainForm.LabToggle(this, iid, v)));
                KitForm.Full(c, Sub(id == "lock" && on ? I18n.F("{0} 까지 잠겨 있습니다.", Labs.LockUntil.Value.ToString("yyyy-MM-dd HH:mm")) : MainForm.LabDesc(id)));
            }
            KitForm.Full(c, Sub("하루 허용 시간의 길이는 '실험실' 화면에서 고릅니다 (기본 1시간)."));
            f.Controls.Add(c);

            var sc = new TCard("🧪 시스템 차단 — Windows 설정을 바꿈");
            KitForm.Full(sc, L.Text("Windows 의 hosts 파일 · 방화벽 · 레지스트리를 바꿔 막기를 더 세게 합니다. 켤 때 경고를 보여 주고 관리자 권한을 묻습니다. 바꾸기 전 값을 저장해 두었다가, 끄면 정확히 원래대로 되돌립니다. 켜 두면 잠시 허용 · 하루 허용 시간에도 막힙니다."));
            foreach (var id in SysLabs.Ids)
            {
                string iid = id;
                KitForm.Full(sc, Check(SysLabs.Name(id), SysLabs.IsOn(id), v => MainForm.SysToggle(this, iid, v)));
                KitForm.Full(sc, Sub(SysLabs.Desc(id)));
            }
            KitForm.Full(sc, Sub("모두 되돌리기는 설정 · 실험실 화면에 있고, NoVRC 를 제거할 때도 저절로 되돌립니다."));
            f.Controls.Add(sc);
        }

        // ── ⑥ 끝 ──
        void Done(FlowLayoutPanel f)
        {
            bool adm = AdminMode.On;
            var c = new TCard("지금 설정");
            string th = Kit.Get("theme", "auto"), lang = Kit.Get("lang", "auto");
            KitForm.Row(c, "테마", L.Text(I18n.T(Kit.ThemeLabel(th))));
            KitForm.Row(c, "언어", L.Text(lang == "ko" ? "한국어" : lang == "en" ? "English" : I18n.T("자동 (Windows 언어)")));
            KitForm.Row(c, "로그인 때 시작", L.Text(adm ? I18n.T("켜짐 (관리자 모드)") : OnOff(MainForm.AutoRun)));
            KitForm.Row(c, "조용한 모드", L.Text(OnOff(MainForm.Quiet)));
            KitForm.Row(c, "가드", L.Text(OnOff(Guard.On)));
            KitForm.Row(c, "설치되면 지우기", L.Text(OnOff(Guard.AutoDelete)));
            var gall = Enum.GetValues(typeof(Group)).Cast<Group>().ToList();
            KitForm.Row(c, "함께 막기", L.Text(I18n.F("{0}/{1} 묶음", gall.Count(Apps.GroupOn), gall.Count)));
            KitForm.Row(c, "잠금 비밀번호", L.Text(OnOff(Protect.HasPin)));
            var labs = new List<string>();
            if (Labs.Watchdog) labs.Add("🧪 자기 보호");
            if (Labs.WebClose) labs.Add("🧪 VRChat 웹 페이지 탭 닫기");
            if (Labs.LockActive) labs.Add("🧪 잠금 기간");
            if (Labs.Allowance) labs.Add("🧪 하루 허용 시간");
            labs.AddRange(SysLabs.Ids.Where(SysLabs.IsOn).Select(SysLabs.Name));
            KitForm.Row(c, "실험 기능", L.Text(labs.Count == 0 ? I18n.T("없음") : string.Join("\n", labs.Select(I18n.T))));
            f.Controls.Add(c);

            var n = new TCard("언제든 바꿀 수 있습니다");
            KitForm.Full(n, Sub("모든 설정은 설정 화면에서 언제든 바꿀 수 있습니다. 이 마법사는 설정 › '처음 설정 다시' 로 다시 열 수 있습니다."));
            f.Controls.Add(n);
        }

        // ── 키보드 ──
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => Key(keyData) || base.ProcessCmdKey(ref msg, keyData);
        bool Key(Keys k)
        {
            switch (k)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Enter: case Keys.Right: case Keys.PageDown: if (_step >= Steps.Length - 1) Close(); else Go(_step + 1); return true;
                case Keys.Left: case Keys.PageUp: if (_step > 0) Go(_step - 1); return true;
            }
            int n = k >= Keys.D1 && k <= Keys.D9 ? k - Keys.D1 : k >= Keys.NumPad1 && k <= Keys.NumPad9 ? k - Keys.NumPad1 : -1;
            if (n < 0 || n >= _keys.Count) return false;
            var c = _keys[n];
            if (c is TCheck tc) { if (tc.Radio) tc.Checked = true; else tc.Checked = !tc.Checked; }
            else InvokeOnClick(c, EventArgs.Empty);
            return true;
        }

        // ── (개발 · 검수용) 화면 밖에서 단계마다 PNG:  NoVRC.exe --setup-shot <폴더> [--en] [--test] ──
        public static int DevShots(string[] args)
        {
            DevShot.On = true;
            string dir = args[1]; Directory.CreateDirectory(dir);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool en = args.Contains("--en");
            string keepTheme = Kit.Get("theme", "auto"), keepLang = Kit.Get("lang", "auto");
            var log = new List<string>();
            try
            {
                Kit.Set("lang", en ? "en" : "ko"); I18n.Init(en ? "en" : "ko");
                foreach (var th in new[] { "light", "dark" })
                {
                    Kit.Set("theme", th); Kit.ApplyTheme();
                    for (int i = 0; i < Steps.Length; i++)
                        using (var w = Offscreen(i))
                        {
                            using (var bmp = new Bitmap(w.Width, w.Height)) { w.DrawToBitmap(bmp, new Rectangle(Point.Empty, w.Size)); bmp.Save(Path.Combine(dir, "setup-" + (i + 1) + "-" + th + (en ? "-en" : "") + ".png"), ImageFormat.Png); }
                            w.Close();
                        }
                }
                if (args.Contains("--test"))
                {
                    // 키보드 · 기본값 시험 (시험용 데이터 폴더에서만: 설정 파일 값만 바뀌는 항목)
                    void Check(string name, bool ok) => log.Add((ok ? "PASS " : "FAIL ") + name);
                    Check("마법사를 본 적 없으면 Pending", Pending == !Kit.GetBool("setup.done", false));
                    using (var w = Offscreen(0)) { w.Key(Keys.Enter); Check("Enter → 다음 단계", w._step == 1); w.Key(Keys.Left); Check("← → 이전 단계", w._step == 0); w.Key(Keys.Right); w.Key(Keys.Right); Check("→ 두 번 → 3단계 (막기)", w._step == 2);
                        bool n0 = Guard.Notify; w.Key(Keys.D3); Pump(200); Check("3 키 → '알림 띄우기' 켜기 · 끄기", Guard.Notify == !n0); w.Key(Keys.D3); Pump(200); Check("3 키 한 번 더 → 원래대로", Guard.Notify == n0);
                        for (int i = 0; i < 9; i++) w.Key(Keys.Enter);
                        Check("끝 단계에서 Enter → 닫힘", w.IsDisposed || !w.Visible); }
                    using (var w = Offscreen(0)) { string th0 = Kit.Get("theme", "auto"); w.Key(Keys.D1); Pump(300); Check("1 키 → 테마 '자동' 고름 → 같은 단계로 다시 열기", Kit.Get("theme", "") == "auto" && (th0 == "auto" || w._restartAt == 0)); Kit.Set("theme", th0); }
                    using (var w = Offscreen(5)) Check("끝 단계 버튼은 '시작하기'", w._next.Text == (en ? I18n.T("시작하기") : "시작하기"));
                    File.WriteAllLines(Path.Combine(dir, "setup-test" + (en ? "-en" : "") + ".txt"), log);
                }
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "setup-error.txt"), ex.ToString()); return 1; }
            finally { Kit.Set("theme", keepTheme); Kit.Set("lang", keepLang); }
            return log.Any(x => x.StartsWith("FAIL")) ? 1 : 0;
        }
        static SetupWizard Offscreen(int step)
        {
            var w = new SetupWizard(step) { StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), ShowInTaskbar = false };
            w.Show(); Pump(400);
            return w;
        }
        static void Pump(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }
    }
}
