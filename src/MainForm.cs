using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using NowKit;
using NowKit.UI;

namespace NoVRC
{
    public sealed partial class MainForm : KitForm
    {
        public static MainForm Current;
        /// <summary>자체 시험 폴더로 돌 때는 신호 · 지킴이 이름을 따로 (쓰고 있는 NoVRC 와 섞이지 않게)</summary>
        internal static readonly string Own = Targets.TestRoot == null ? "" : ".test" + (uint)Targets.TestRoot.ToLowerInvariant().GetHashCode();
        static NotifyIcon _tray;
        static bool _exit, _demo;
        readonly Timer _live = new Timer { Interval = 5000 };

        public MainForm() : base(1000, 720)
        {
            Current = this;
            AddPage("home", "상태", "", BuildHome);
            AddPage("resolve", "다짐", "", BuildResolve);
            AddPage("apps", "VR · 애드온 · 도구", "", BuildApps);
            AddPage("remove", "완전 삭제", "", BuildRemove);
            AddPage("log", "기록", "", BuildLog);
            AddPage("labs", "실험실", "", BuildLabs);
            AddSettingsPage();
            ExtraSettings = BuildExtraSettings;
            EnsureTray();
            Guard.Notice += OnNotice;
            _live.Tick += (s, e) =>
            {
                if (_tray != null) _tray.Visible = !_demo && !Quiet;   // 조용한 모드는 명령줄에서도 바뀜
                if (Visible && Page == "home") RefreshIfChanged();
                if (Visible && Page == "resolve") UrgeTick();
            };
            _live.Start();
            FormClosed += (s, e) => { _live.Dispose(); Guard.Notice -= OnNotice; if (Current == this) Current = null; };
        }

        // 상태 화면은 보이는 내용이 바뀌었을 때만 다시 그림 (5초마다 통째로 다시 만들면 깜빡이고 끊김)
        string _seen; bool _checking;
        static string StateKey()
        {
            var run = Guard.Running(true); var game = Targets.Game();
            return string.Join("|", Quiet, Guard.On, Guard.AutoDelete, Protect.Paused, Protect.PauseUntil, Guard.Active, Guard.Kills, Guard.Deletes, Guard.LastEvent, Guard.NeedAdmin.Count,
                string.Join(",", run.Select(p => p.Name + p.Pid)), string.Join(",", game.Select(x => x.What)), DateTime.Now.Date, DateTime.Now.Hour, DateTime.Now.Minute / 10);
        }
        async void RefreshIfChanged()
        {
            if (_checking || _demo) return;
            _checking = true;
            try
            {
                var k = await System.Threading.Tasks.Task.Run(() => StateKey());
                if (IsDisposed || k == _seen) return;
                bool first = _seen == null; _seen = k;
                if (!first && Visible && Page == "home") RefreshPage();
            }
            catch (Exception ex) { Kit.Log("상태 확인 실패: " + ex.Message); }
            finally { _checking = false; }
        }

        public static void Demo() { _demo = true; }

        void OnNotice(string msg)
        {
            if (Quiet) return;
            try { BeginInvoke(new Action(() => { if (_tray != null && _tray.Visible) _tray.ShowBalloonTip(3000, "NoVRC", msg, ToolTipIcon.Info); })); } catch { }
        }

        // ── 알림 영역 ──
        void EnsureTray()
        {
            if (_tray != null) return;
            _tray = new NotifyIcon { Icon = Icon, Text = "NoVRC", Visible = !_demo && !Quiet }; NoFlicker.KeepTrayIcon(_tray);
            var m = new ContextMenuStrip();
            m.Items.Add(I18n.T("열기"), null, (s, e) => ShowMain());
            var pause = new ToolStripMenuItem(I18n.T("잠시 허용"));
            foreach (var min in Protect.PauseChoices) { var mm = min; pause.DropDownItems.Add(Protect.Minutes(mm), null, (s, e) => DoPause(Current, mm)); }
            var resume = new ToolStripMenuItem(I18n.T("지금 다시 막기"), null, (s, e) => { Protect.Resume(); Current?.RefreshPage(); });
            m.Items.Add(I18n.T("흔들릴 때 10분"), null, (s, e) => { if (Urge.State == Urge.Step.None) Urge.Begin(); ShowMain(); Current?.ShowPage("resolve"); });
            m.Items.Add(pause); m.Items.Add(resume);
            m.Opening += (s, e) => { resume.Visible = Protect.Paused; pause.Enabled = Guard.On; };
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(I18n.T("끝내기"), null, (s, e) => DoQuit(Current));
            _tray.ContextMenuStrip = m;
            _tray.DoubleClick += (s, e) => ShowMain();
        }
        /// <summary>NoVRC 끝내기 (가드가 켜져 있으면 확인 + 비밀번호)</summary>
        static void DoQuit(IWin32Window owner)
        {
            if (Guard.On && !Dialogs.Confirm(owner, "NoVRC 를 끝내면 VRChat 을 막지 않습니다. 끝낼까요?", "끝내기")) return;
            if (Guard.On && !Protect.Allow(owner, "NoVRC 끝내기")) return;
            _exit = true; if (_tray != null) _tray.Visible = false; foreach (Form f in Application.OpenForms.Cast<Form>().ToList()) f.Close();
        }

        /// <summary>조용한 모드: 알림 영역 아이콘 · 알림 풍선을 숨기고 가드만 돈다 (NoVRC 를 다시 실행하면 창이 열림)</summary>
        public static bool Quiet { get => Kit.GetBool("quiet", false); set => Kit.Set("quiet", value); }

        /// <summary>다른 NoVRC 가 '창 열기'를 부르는 신호 (숨긴 창은 MainWindowHandle 이 없어 이걸로 연다)</summary>
        static string ShowEvent => @"Local\NAMU.LABS.NoVRC.show" + Own;
        static System.Threading.EventWaitHandle _show;
        public static void ListenShow()
        {
            try { _show = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowEvent); } catch { return; }
            new System.Threading.Thread(() =>
            {
                while (true)
                {
                    try { _show.WaitOne(); var f = Current; if (f != null && !f.IsDisposed) f.BeginInvoke(new Action(ShowMain)); } catch { }
                }
            }) { IsBackground = true, Name = "NoVRC show" }.Start();
        }
        /// <summary>켜져 있는 NoVRC 의 창을 연다. 켜져 있지 않으면 false</summary>
        public static bool SignalShow()
        {
            try { if (System.Threading.EventWaitHandle.TryOpenExisting(ShowEvent, out var e)) using (e) { e.Set(); return true; } } catch { }
            return false;
        }

        /// <summary>잠시 허용 (비밀번호 · 잠금 기간 확인)</summary>
        static void DoPause(IWin32Window owner, int minutes)
        {
            if (!Guard.On) return;
            if (!Urge.MayPause)
            {
                if (Dialogs.Confirm(owner, "'잠시 허용' 전에 10분을 먼저 보내기로 하셨습니다. 지금 10분을 시작할까요?", "10분 시작", "취소")) { if (Urge.State == Urge.Step.None) Urge.Begin(); Current?.ShowPage("resolve"); }
                return;
            }
            if (!Protect.Allow(owner, "잠시 허용")) return;
            Protect.Pause(minutes);
            Guard.Say(I18n.F("{0} 까지 VRChat 을 막지 않습니다", Protect.PauseUntil.Value.ToString("HH:mm")));
            Current?.RefreshPage();
        }
        static void ShowMain() { var f = Current; if (f == null) return; f.Show(); f.WindowState = FormWindowState.Normal; f.Activate(); f.MaybeSetup(); }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!_demo) AutoStart.Check(this);   // 예전 방식의 관리자 작업 · 옛 복사본이면 창 위에 알림
            if (Program.StartHidden && !DevShot.On) { Program.StartHidden = false; NoFlicker.HideAtStart(this); }
            else MaybeSetup();
        }

        // ── 처음 설정 마법사 ──
        /// <summary>아직 마법사를 본 적 없으면 (처음 켰을 때) 창이 보일 때 연다</summary>
        void MaybeSetup() { if (!_demo && !DevShot.On && SetupWizard.Pending) BeginInvoke(new Action(OpenSetup)); }
        /// <summary>마법사 열기. 테마 · 언어를 바꿨으면 창을 다시 만들고, 아니면 지금 화면을 새로 고침</summary>
        void OpenSetup()
        {
            if (SetupWizard.Busy || IsDisposed) return;
            if (SetupWizard.Run(this)) Kit.RequestRebuild();
            else if (!IsDisposed) RefreshPage();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exit && !Rebuilding && !DevShot.On && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true; Hide();
                if (!Quiet && !Kit.GetBool("tray.told", false)) { Kit.Set("tray.told", true); _tray.ShowBalloonTip(4000, "NoVRC", I18n.T("알림 영역에서 계속 VRChat 을 막습니다. 끝내려면 아이콘을 오른쪽 클릭하세요."), ToolTipIcon.Info); }
                return;
            }
            base.OnFormClosing(e);
        }

        static TButton Btn(string text, BtnKind k = BtnKind.Normal) => new TButton(text, k, "");

        /// <summary>지우기는 늘 두 번 묻는다 (첫 확인 + 마지막 확인)</summary>
        static bool ConfirmDelete(IWin32Window owner, string text, string yes = "지우기")
            => Dialogs.Confirm(owner, text, yes, "취소", true)
            && Dialogs.Confirm(owner, "마지막 확인 — 정말 지울까요? 지운 것은 되돌릴 수 없습니다.", yes, "취소", true, "한 번 더 확인");

        // ── 상태 ──
        void BuildHome(FlowLayoutPanel f)
        {
            if (!_demo && Quiet)
                Banner("조용한 모드 — 알림 영역 아이콘과 알림을 숨겼습니다. 이 창은 NoVRC 를 다시 실행하면 열립니다.", ("조용한 모드 끄기", () => { Quiet = false; if (_tray != null) _tray.Visible = true; Banner(null); }, false));
            bool on = _demo || Guard.On;
            bool paused = !_demo && on && Protect.Paused, outside = !_demo && on && !paused && !Guard.Active;
            Header(f, "VRChat 차단", !on ? "가드가 꺼져 있습니다. 지금은 VRChat 을 막지 않습니다."
                : paused ? I18n.F("잠시 허용 중입니다 — {0} 에 저절로 다시 막습니다.", Protect.PauseUntil.Value.ToString("HH:mm"))
                : outside ? "차단 시간표 밖이라 지금은 막지 않습니다. 시간표 안이 되면 저절로 막습니다."
                : "가드가 켜져 있습니다. VRChat 이 켜지면 바로 끄고, 설치되면 지웁니다.");

            var g = new TCard(!on ? "○ 가드 꺼짐" : paused ? "⏸ 잠시 허용 중" : outside ? "◔ 시간표 밖" : "● 가드 켜짐", "다른 게임 · 안티치트 · 백신과 충돌하지 않게, 드라이버나 주입 없이 일반 권한으로만 동작합니다.");
            var sw = new TCheck("VRChat 막기 (켜지면 끄기)") { Checked = on };
            sw.CheckedChanged += (s, e) =>
            {
                if (_demo) return;
                if (!sw.Checked && (!Dialogs.Confirm(this, "가드를 끄면 VRChat 을 막지 않습니다. 끌까요?", "끄기", "취소", true) || !Protect.Allow(this, "가드 끄기"))) { sw.Checked = true; return; }
                Guard.On = sw.Checked; RefreshPage();
            };
            Row(g, "가드", sw);
            var del = new TCheck("VRChat 이 설치되면 바로 지우기") { Checked = _demo || Guard.AutoDelete };
            del.CheckedChanged += (s, e) =>
            {
                if (_demo) return;
                if (!del.Checked && !Protect.Allow(this, "설치 감시 끄기")) { del.Checked = true; return; }
                Guard.AutoDelete = del.Checked;
            };
            Row(g, "설치 감시", del);
            if (on)
            {
                Control pz;
                if (paused)
                {
                    var back = Btn("지금 다시 막기", BtnKind.Primary); back.Click += (s, e) => { Protect.Resume(); RefreshPage(); };
                    pz = L.Row(back, L.Text(I18n.F("{0} 까지", Protect.PauseUntil.Value.ToString("HH:mm")), true));
                }
                else
                {
                    var btns = Protect.PauseChoices.Select(mn => { var b = Btn(Protect.Minutes(mn)); b.Click += (s, e) => { if (!_demo) DoPause(this, mn); }; return (Control)b; }).ToList();
                    btns.Add(L.Text("동안 막지 않기", true));
                    pz = L.Row(btns.ToArray());
                }
                Row(g, "잠시 허용", pz);
                var sc = Btn("바꾸기"); sc.Click += (s, e) => ShowPage("settings");
                Row(g, "차단 시간표", L.Row(L.Text(_demo ? I18n.T("늘 막음") : Protect.SchedText()), sc));
            }
            var gall = Enum.GetValues(typeof(Group)).Cast<Group>().ToList();
            var gs = new[] { I18n.F("VR · 애드온 · 제작 도구 — {0}/{1} 묶음 막는 중", gall.Count(x => _demo || Apps.GroupOn(x)), gall.Count) };
            var ga = Btn("고르기"); ga.Click += (s, e) => ShowPage("apps");
            Row(g, "함께 막기", L.Row(L.Text(gs[0]), ga));
            if (!_demo && !Kit.IsAdmin && Guard.NeedAdmin.Count > 0)
                Full(g, Sub(I18n.F("⚠ {0} 은(는) 서비스로 돌아 관리자 권한 없이는 완전히 막을 수 없습니다 — 설정에서 '관리자 모드'를 켜세요.", string.Join(", ", Guard.NeedAdmin))));
            f.Controls.Add(g);

            var st = new TCard("지금 상태");
            List<Guard.Proc> run; List<Target> game;
            if (_demo) { run = new List<Guard.Proc>(); game = new List<Target>(); }
            else { run = Guard.Running(true); game = Targets.Game(); }
            Row(st, "실행 중인 VRChat", L.Text(run.Count == 0 ? I18n.T("없음") : string.Join(", ", run.Select(p => p.Name + " (" + p.Pid + ")"))));
            Row(st, "설치된 VRChat", L.Text(game.Count == 0 ? I18n.T("없음") : I18n.F("{0}곳 — {1}", game.Count, string.Join(" · ", game.Select(x => x.What).Distinct()))));
            Row(st, "지금까지", L.Text(I18n.F("끈 횟수 {0} · 지운 곳 {1}", _demo ? 3 : Guard.Kills, _demo ? 2 : Guard.Deletes)));
            var h = _demo ? new History.Info { Install = DateTime.Now.AddDays(-12).AddHours(-3), InstallFrom = I18n.T("설치 폴더"), Run = DateTime.Now.AddDays(-2).AddHours(-5), RunFrom = "Steam", PlayMinutes = 1830 } : History.Read();
            Row(st, "마지막 설치", L.Text(History.When(h.Install) + (h.Install != null && h.InstallFrom.Length > 0 ? "  · " + h.InstallFrom : "")));
            Row(st, "마지막 실행", L.Text(History.When(h.Run) + (h.Run != null && h.RunFrom.Length > 0 ? "  · " + h.RunFrom : "")));
            if (h.PlayMinutes > 0) Row(st, "Steam 누적 플레이", L.Text(I18n.F("{0}시간 {1}분", h.PlayMinutes / 60, h.PlayMinutes % 60)));
            var (snow, sbest) = _demo ? (12, 21) : Days.Streak(Days.All, DateTime.Today); int goal = _demo ? 30 : Urge.Goal;
            var tores = Btn("흔들릴 때 10분"); tores.Click += (s, e) => { if (!_demo && Urge.State == Urge.Step.None) Urge.Begin(); ShowPage("resolve"); };
            Row(st, "이어 온 날", L.Row(L.Text(I18n.F("{0}일 · 가장 길게 {1}일", snow, sbest) + (goal > 0 ? "  · " + (snow >= goal ? I18n.F("목표 {0}일을 채웠어요", goal) : I18n.F("목표 {0}일까지 {1}일", goal, goal - snow)) : "")), tores));
            if (!_demo && Guard.LastEvent.Length > 0) Row(st, "최근", L.Text(Guard.LastEvent));
            var now = Btn("지금 끄고 지우기", BtnKind.Primary);
            now.Click += (s, e) =>
            {
                if (_demo) return;
                var game = Targets.Game();
                if (game.Count > 0 && !ConfirmDelete(this, I18n.F("켜져 있는 VRChat 을 끄고 설치본 {0}곳을 지웁니다. 되돌릴 수 없습니다.", game.Count))) return;
                int k = Guard.KillAll(true);
                var r = Targets.Remove(Targets.Game());
                Dialogs.Info(this, I18n.F("끈 프로그램 {0}개 · 지운 곳 {1}곳 ({2})", k, r.Removed, Fs.Size(r.Bytes)) + (r.Failed.Count > 0 ? "\n\n" + I18n.T("지우지 못한 곳 (VRChat 이 아직 닫히는 중이면 잠시 뒤 가드가 다시 지웁니다):") + "\n" + string.Join("\n", r.Failed) : ""));
                RefreshPage();
            };
            var full = Btn("완전 삭제 화면으로"); full.Click += (s, e) => ShowPage("remove");
            Full(st, L.Row(now, full));
            f.Controls.Add(st);
        }

        // ── 완전 삭제 ──
        void BuildRemove(FlowLayoutPanel f)
        {
            Header(f, "VRChat 완전 삭제", "게임 · 캐시 · 로그 · 설정 · vrchat:// 연결 · 바로 가기 · 제작 도구까지 지웁니다. 다른 게임도 쓰는 EasyAntiCheat · Steam · SteamVR 은 건드리지 않습니다.");
            var opt = new TCard("무엇을 지울까요");
            var photos = new TCheck("VRChat 에서 찍은 사진도 지우기 (사진\\VRChat)") { Checked = false };
            var tools = new TCheck("제작 도구도 지우기 (VRChat Creator Companion · ALCOM · Unity)") { Checked = true };
            var addons = new TCheck("VRChat 애드온도 지우기 (VRCFaceTracking · SlimeVR · VRCX …)") { Checked = true };
            var vr = new TCheck("VR 실행 프로그램도 지우기 (SteamVR · Meta · VIVE · PICO · Virtual Desktop …)") { Checked = false };
            Full(opt, photos); Full(opt, addons); Full(opt, tools); Full(opt, vr);
            Full(opt, Sub("애드온 · 제작 도구 · VR 프로그램은 'VR · 애드온 · 도구' 화면에서 하나씩 지울 수도 있습니다. 모든 사용자용으로 설치된 프로그램은 지울 때 관리자 권한을 묻습니다."));
            f.Controls.Add(opt);

            var c = new TCard("찾은 것");
            var list = _demo
                ? new List<Target>
                {
                    new Target { Kind = Kind.Game, Path = @"D:\SteamLibrary\steamapps\common\VRChat", What = I18n.T("Steam 설치 폴더") },
                    new Target { Kind = Kind.Game, Path = @"D:\SteamLibrary\steamapps\appmanifest_438100.acf", What = I18n.T("Steam 설치 기록"), IsFile = true },
                    new Target { Kind = Kind.Data, Path = @"C:\Users\user\AppData\LocalLow\VRChat", What = I18n.T("VRChat 캐시 · 로그 · 설정 (LocalLow)") },
                    new Target { Kind = Kind.Data, Path = @"HKCU\Software\VRChat", What = I18n.T("VRChat 설정 (레지스트리)"), IsReg = true },
                    new Target { Kind = Kind.Data, Path = @"HKCU\Software\Classes\VRChat", What = I18n.T("vrchat:// 링크 연결"), IsReg = true },
                }
                : Targets.All(true, true);
            if (list.Count == 0) Full(c, Sub("VRChat 흔적이 없습니다."));
            foreach (var x in list.Take(40))
                Row(c, "[" + Targets.KindName(x.Kind) + "] " + x.What + (x.NeedsAdmin ? " *" : ""), L.Text(x.Path, true));
            if (list.Any(x => x.NeedsAdmin)) Full(c, Sub("* 관리자 권한이 있어야 지울 수 있습니다."));
            var go = Btn("완전 삭제", BtnKind.Danger);
            go.Enabled = list.Count > 0;
            go.Click += (s, e) =>
            {
                if (_demo) return;
                var sel = Targets.All(photos.Checked, tools.Checked);
                var groups = new List<Group>(); if (addons.Checked) groups.Add(Group.Addon); if (tools.Checked) groups.Add(Group.Tools); if (vr.Checked) groups.Add(Group.VR);
                var apps = Apps.DetectAll(true).Where(x => groups.Contains(x.App.Group) && x.Any).ToList();
                if (sel.Count == 0 && apps.Count == 0) { Dialogs.Info(this, "VRChat 흔적이 없습니다."); return; }
                var what = apps.Count == 0 ? "" : "\n\n" + I18n.T("함께 지울 프로그램: ") + string.Join(", ", apps.Select(x => x.App.Name));
                if (!ConfirmDelete(this, I18n.F("{0}곳을 지웁니다{1}. 되돌릴 수 없습니다.", sel.Count + apps.Count, photos.Checked ? I18n.T(" (사진 포함)") : "") + what, "완전 삭제")) return;
                Cursor = Cursors.WaitCursor;
                Guard.Refresh(); Guard.KillAll(true);
                System.Threading.Thread.Sleep(800);
                var r = Targets.Remove(sel);
                foreach (var x in apps) { var o = Apps.Remove(x, true); r.Removed += o.Done; r.Bytes += o.Bytes; r.Failed.AddRange(o.Failed); r.NeedAdmin |= o.NeedAdmin; }
                Cursor = Cursors.Default;
                var msg = I18n.F("지웠습니다: {0}곳 · {1}", r.Removed, Fs.Size(r.Bytes));
                if (r.Failed.Count > 0) msg += "\n\n" + I18n.T("지우지 못한 곳:") + "\n" + string.Join("\n", r.Failed.Take(12));
                if (r.NeedAdmin && !Kit.IsAdmin)
                {
                    if (Dialogs.Confirm(this, msg + "\n\n" + I18n.T("남은 것은 관리자 권한이 필요합니다. 관리자 권한으로 남은 것을 지울까요?"), "관리자로 지우기", "닫기"))
                        Kit.RelaunchElevated("remove --yes" + (photos.Checked ? " --photos" : "") + (tools.Checked ? "" : " --no-tools") + (addons.Checked ? "" : " --no-addons") + (vr.Checked ? " --vr" : ""), true);
                }
                else Dialogs.Info(this, msg);
                RefreshPage();
            };
            var steam = Btn("Steam 라이브러리 열기"); steam.Click += (s, e) => Kit.Open("steam://nav/games");
            Full(c, L.Row(go, steam));
            Full(c, Sub("Steam 이 켜져 있으면 목록에 VRChat 이 잠깐 남아 보일 수 있습니다 — Steam 을 다시 켜면 '설치 안 됨'으로 바뀝니다."));
            f.Controls.Add(c);
        }

        // ── 설정 ──
        void BuildExtraSettings(FlowLayoutPanel f)
        {
            var c = new TCard("NoVRC");
            var auto = new TCheck("Windows 에 로그인하면 알림 영역에서 시작 (권장)") { Checked = _demo || AdminMode.AutoRun || AdminMode.On };
            auto.CheckedChanged += (s, e) =>
            {
                if (_demo) return;
                if (auto.Checked != (AdminMode.AutoRun || AdminMode.On) && !SetAutoRun(this, auto.Checked)) auto.Checked = !auto.Checked;
            };
            Full(c, auto);
            bool adm = !_demo && AdminMode.On;
            var am = new TCheck("관리자 모드 — 로그인할 때 관리자 권한으로 시작 (서비스로 도는 VR 프로그램까지 막기)") { Checked = adm };
            am.CheckedChanged += (s, e) =>
            {
                if (_demo || am.Checked == AdminMode.On) return;
                if (!SetAdminMode(this, am.Checked)) am.Checked = !am.Checked;
            };
            Full(c, am);
            Full(c, Sub(Kit.IsAdmin ? "지금 관리자 권한으로 실행 중입니다." : "Meta Horizon Link · Virtual Desktop 처럼 서비스로 도는 프로그램은 관리자 권한이 있어야 멈출 수 있습니다. 서비스 · 드라이버를 설치하지 않고 작업 스케줄러만 씁니다."));
            var n = new TCheck("VRChat 을 끄거나 지우면 알림 띄우기") { Checked = _demo || Guard.Notify };
            n.CheckedChanged += (s, e) => { if (!_demo) Guard.Notify = n.Checked; };
            Full(c, n);
            var q = new TCheck("조용한 모드 — 알림 영역 아이콘 · 알림을 숨기고 VRChat 만 막기") { Checked = !_demo && Quiet };
            q.CheckedChanged += (s, e) => { if (!_demo) SetQuiet(this, q.Checked); };
            Full(c, q);
            Full(c, Sub("조용히 설치: NoVRC-<버전>-Setup.exe /S 로 설치한 뒤 NoVRC.exe --quiet 를 한 번 실행하면 조용한 모드 + 로그인 때 자동 시작으로 켜집니다."));
            var quit = Btn("NoVRC 끝내기"); quit.Click += (s, e) => { if (!_demo) DoQuit(this); };
            var setup = Btn("처음 설정 다시"); setup.Click += (s, e) => { if (!_demo) OpenSetup(); };
            Full(c, L.Row(setup, quit));
            Full(c, Sub("처음 설정 다시: 처음 켰을 때의 설정 마법사(모양 · 시작 · 막기 · 보호 · 실험실)를 다시 엽니다."));
            f.Controls.Add(c);
            BuildKeep(f);
            BuildProtectSettings(f);
            LabsRevertCard(f);
        }

        // ── VR · 애드온 · 도구 ──
        void BuildApps(FlowLayoutPanel f)
        {
            Header(f, "VR · 애드온 · 도구", "NoVRC 가 찾을 수 있는 프로그램입니다. 막기를 켠 프로그램은 켜지면 끄고, '설치되면 지우기'가 켜져 있으면 설치되었을 때 지웁니다.");
            List<Found> found;
            if (_demo) found = Apps.All.Select(a => new Found { App = a }).ToList();
            else { Guard.Refresh(); found = Guard.Found; }
            var running = _demo ? new List<Guard.Proc>() : Guard.Running(true);
            if (_demo) foreach (var x in found.Where(x => x.App.Id == "steamvr" || x.App.Id == "vrcft" || x.App.Id == "vcc" || x.App.Id == "unity")) x.Dirs.Add(@"C:\Program Files\" + x.App.Name);
            if (!_demo && !Kit.IsAdmin && found.Any(x => x.Services.Count > 0 && Apps.Blocked.Contains(x.App)))
                Banner("서비스로 도는 프로그램이 있습니다. 완전히 막으려면 설정에서 '관리자 모드'를 켜세요.", ("설정 열기", () => ShowPage("settings"), true), ("닫기", () => Banner(null), false));

            foreach (Group g in Enum.GetValues(typeof(Group)))
            {
                var c = new TCard(Apps.GroupName(g), g == Group.VR ? I18n.T("막으면 VRChat 말고 다른 VR 게임 · 앱도 쓰지 못합니다.") : g == Group.Tools ? I18n.T("막으면 VRChat 말고 다른 Unity 작업도 막힙니다.") : I18n.T("VRChat 과 함께 쓰는 도구입니다."));
                bool gon = _demo || Apps.GroupOn(g);
                var gc = new TCheck("이 묶음 막기") { Checked = gon };
                var gg = g;
                gc.CheckedChanged += (s, e) =>
                {
                    if (_demo) return;
                    if (!gc.Checked && !Protect.Allow(this, "묶음 막기 풀기")) { gc.Checked = true; return; }
                    Apps.SetGroup(gg, gc.Checked); Guard.Refresh(); RefreshPage();
                };
                Row(c, "묶음", gc);
                foreach (var x in found.Where(x => x.App.Group == g))
                {
                    var a = x.App;
                    bool run = running.Any(p => p.App == a);
                    var chk = new TCheck("막기") { Checked = _demo || a.On, Enabled = gon };
                    chk.CheckedChanged += (s, e) =>
                    {
                        if (_demo) return;
                        if (!chk.Checked && !Protect.Allow(this, "앱 막기 풀기")) { chk.Checked = true; return; }
                        a.On = chk.Checked; Guard.Refresh();
                    };
                    var st = L.Text(Apps.Status(x) + (run ? " · " + I18n.T("실행 중") : "") + (a.NoteKo.Length > 0 ? "  — " + I18n.T(a.NoteKo) : ""), true);
                    var del = Btn("지우기", BtnKind.Danger); del.Enabled = x.Any;
                    var xx = x;
                    del.Click += async (s, e) =>
                    {
                        if (_demo) return;
                        if (!ConfirmDelete(this, I18n.F("{0} 을(를) 지웁니다 — 제거 프로그램 · 설치 폴더 · 설정까지. 되돌릴 수 없습니다.", a.Name))) return;
                        del.Enabled = false; Cursor = Cursors.WaitCursor;
                        var full = await Task.Run(() => Apps.Detect(a, true));
                        var o = await Task.Run(() => Apps.Remove(full, true));
                        Cursor = Cursors.Default;
                        var msg = I18n.F("{0}: 지운 것 {1}개 · {2}", a.Name, o.Done, Fs.Size(o.Bytes));
                        if (o.Failed.Count > 0) msg += "\n\n" + I18n.T("남은 것:") + "\n" + string.Join("\n", o.Failed.Take(10));
                        Dialogs.Info(this, msg);
                        RefreshPage();
                    };
                    Row(c, a.Name, L.Row(chk, del, st));
                }
                f.Controls.Add(c);
            }
            var tip = new TCard("명령줄");
            Full(tip, Sub("novrc apps · novrc block <이름|vr|addon|tools> on|off · novrc remove --vr"));
            f.Controls.Add(tip);
        }

        // ── 설정 › 잠금 비밀번호 · 차단 시간표 ──
        void BuildProtectSettings(FlowLayoutPanel f)
        {
            var pc = new TCard("잠금 비밀번호", "가드 끄기 · 막기 풀기 · 잠시 허용 · 시간표 바꾸기 · 끝내기에 비밀번호를 묻습니다.");
            bool has = !_demo && Protect.HasPin;
            Row(pc, "상태", L.Text(has ? I18n.T("켜짐") : I18n.T("꺼짐 — 누구나 가드를 끌 수 있습니다")));
            string AskNew() => AskNewPin(this);
            if (!has)
            {
                var set = Btn("비밀번호 정하기", BtnKind.Primary);
                set.Click += (s, e) => { if (_demo) return; var p = AskNew(); if (p == null) return; Protect.SetPin(p); Activity.Add("pin", "잠금 비밀번호를 정함"); Dialogs.Info(this, "잠금 비밀번호를 정했습니다."); RefreshPage(); };
                Full(pc, set);
            }
            else
            {
                var chg = Btn("바꾸기");
                chg.Click += (s, e) => { if (!Protect.Allow(this, "비밀번호 바꾸기")) return; var p = AskNew(); if (p == null) return; Protect.SetPin(p); Activity.Add("pin", "잠금 비밀번호를 바꿈"); Dialogs.Info(this, "잠금 비밀번호를 바꿨습니다."); };
                var rm = Btn("없애기", BtnKind.Danger);
                rm.Click += (s, e) => { if (!Protect.Allow(this, "비밀번호 없애기")) return; Protect.SetPin(null); Activity.Add("pin", "잠금 비밀번호를 없앰"); RefreshPage(); };
                Full(pc, L.Row(chg, rm));
            }
            Full(pc, Sub("5번 틀리면 1분 동안 잠깁니다. 명령줄은 --pin <비밀번호> 로 넣거나 물어볼 때 넣습니다.\n잊었을 때는 설정 폴더의 settings.json 에서 pin.hash 를 지우면 풀립니다 — NoVRC 는 일반 사용자 권한으로만 돌아 설정 파일을 직접 고치는 것까지는 막지 못합니다."));
            f.Controls.Add(pc);

            var sc = new TCard("차단 시간표", "고른 요일 · 시간에만 VRChat 을 막습니다. 끄면 늘 막습니다.");
            var on = new TCheck("정한 요일 · 시간에만 막기") { Checked = !_demo && Protect.SchedOn };
            Full(sc, on);
            var names = new[] { "월", "화", "수", "목", "금", "토", "일" };
            var cur = _demo ? "1111100" : Protect.SchedDays;
            var days = Enumerable.Range(0, 7).Select(i => new TCheck(names[i]) { Checked = cur[i] == '1' }).ToArray();
            Row(sc, "요일", L.Row(days.Cast<Control>().ToArray()));
            var times = Enumerable.Range(0, 48).Select(i => (object)Protect.Hm(i * 30)).ToArray();
            var from = new TCombo(110, times) { SelectedIndex = Math.Min(47, (_demo ? 0 : Protect.SchedFrom) / 30) };
            var to = new TCombo(110, times) { SelectedIndex = Math.Min(47, (_demo ? 0 : Protect.SchedTo) / 30) };
            Row(sc, "시간", L.Row(from, L.Text("~"), to));
            var save = Btn("저장", BtnKind.Primary);
            var now = L.Text(I18n.T("지금: ").TrimEnd() + " " + (_demo ? I18n.T("늘 막음") : Protect.SchedText()), true);
            save.Click += (s, e) =>
            {
                if (_demo) return;
                var d = new string(days.Select(x => x.Checked ? '1' : '0').ToArray());
                bool same = on.Checked == Protect.SchedOn && (!on.Checked || d == Protect.SchedDays && from.SelectedIndex * 30 == Protect.SchedFrom && to.SelectedIndex * 30 == Protect.SchedTo);
                if (same) return;
                if (on.Checked && !Protect.Allow(this, "차단 시간표 바꾸기")) { RefreshPage(); return; }
                Protect.SchedDays = d; Protect.SchedFrom = from.SelectedIndex * 30; Protect.SchedTo = to.SelectedIndex * 30; Protect.SchedOn = on.Checked;
                Activity.Add("guard", "차단 시간표: " + Protect.SchedText());
                RefreshPage();
            };
            Full(sc, L.Row(save, now));
            Full(sc, Sub("시작과 끝이 같으면 하루 종일, 시작이 끝보다 늦으면 자정을 넘깁니다 (예: 22:00 ~ 07:00). 시간표 밖에서는 VRChat 을 막지 않습니다."));
            f.Controls.Add(sc);
        }

        /// <summary>새 잠금 비밀번호 두 번 받기 (취소 · 틀림 = null)</summary>
        internal static string AskNewPin(IWin32Window o)
        {
            var a = Dialogs.Input(o, "새 잠금 비밀번호 (4자 이상)", "", "잠금 비밀번호", true);
            if (a == null) return null;
            if (a.Length < 4) { Dialogs.Error(o, "비밀번호는 4자 이상이어야 합니다."); return null; }
            var b = Dialogs.Input(o, "한 번 더 넣으세요", "", "잠금 비밀번호", true);
            if (b == null) return null;
            if (a != b) { Dialogs.Error(o, "두 비밀번호가 다릅니다."); return null; }
            return a;
        }

        /// <summary>관리자 모드 켜기 · 끄기 (UAC). 바뀌었으면 true. restart: 켠 뒤 지금 다시 시작할지 묻기</summary>
        internal static bool SetAdminMode(IWin32Window o, bool on)
        {
            if (on == AdminMode.On) return true;
            if (!on && !Protect.Allow(o, "관리자 모드 끄기")) return false;
            var why = AdminMode.Change(o, on);
            if (why != null) { if (why.Length > 0) Dialogs.Error(o, I18n.T(on ? "관리자 모드를 켜지 못했습니다." : "관리자 모드를 끄지 못했습니다.") + "\n" + why); return false; }
            if (on) Dialogs.Info(o, "관리자 모드를 켰습니다. 다음 로그인부터 관리자 권한으로 시작합니다.");
            else Dialogs.Info(o, "관리자 모드를 껐습니다. NoVRC 가 멈춰 둔 서비스는 원래대로 되돌렸고, 다음 로그인부터 일반 권한으로 시작합니다.");
            return true;
        }

        /// <summary>조용한 모드 켜기 · 끄기 (켤 때 안내)</summary>
        internal static void SetQuiet(IWin32Window o, bool on)
        {
            if (on == Quiet) return;
            Quiet = on;
            if (_tray != null) _tray.Visible = !_demo && !on;
            if (on) Dialogs.Info(o, "조용한 모드를 켰습니다. 창을 닫으면 아무것도 보이지 않고 VRChat 만 막습니다.\n다시 열려면 시작 메뉴 · 바탕 화면의 NoVRC 를 실행하거나 명령줄에서 novrc show 를 쓰세요.");
        }

        /// <summary>로그인 때 자동 시작 켜기 · 끄기 (끌 때 비밀번호). 바뀌었으면 true</summary>
        internal static bool SetAutoRun(IWin32Window o, bool on)
        {
            if (AdminMode.On) { Dialogs.Info(o, "관리자 모드가 켜져 있어 로그인할 때 이미 시작합니다."); return false; }
            if (!on && !Protect.Allow(o, "자동 시작 끄기")) return false;
            AdminMode.SetAutoRun(on); return AdminMode.AutoRun == on;
        }

        // ── 기록 ──
        void BuildLog(FlowLayoutPanel f)
        {
            Header(f, "활동 기록", "NoVRC 가 끄고 · 지우고 · 멈춘 일과 가드 · 잠시 허용 같은 바뀜을 남깁니다.");
            var list = _demo
                ? new List<Activity.Entry>
                {
                    new Activity.Entry { At = DateTime.Now.AddMinutes(-12), Kind = "kill", Text = "VRChat 을 껐습니다" },
                    new Activity.Entry { At = DateTime.Now.AddHours(-3), Kind = "resume", Text = "잠시 허용을 끝내고 다시 막음" },
                    new Activity.Entry { At = DateTime.Now.AddHours(-4), Kind = "pause", Text = "60분 동안 잠시 허용" },
                    new Activity.Entry { At = DateTime.Now.AddDays(-1), Kind = "delete", Text = "VRChat 설치 파일을 지웠습니다 (3곳, 1.2 GB)" },
                    new Activity.Entry { At = DateTime.Now.AddDays(-2), Kind = "kill", Text = "SteamVR 을(를) 껐습니다" },
                }
                : Activity.Read();
            var today = DateTime.Today;
            var blocks = list.Where(Activity.IsBlock).ToList();
            var sum = new TCard("요약");
            Row(sum, "막은 시도", L.Text(I18n.F("오늘 {0} · 최근 7일 {1} · 모두 {2}", blocks.Count(x => x.At >= today), blocks.Count(x => x.At >= today.AddDays(-6)), blocks.Count)));
            Row(sum, "지운 일", L.Text(I18n.F("최근 7일 {0} · 모두 {1}", list.Count(x => x.Kind == "delete" && x.At >= today.AddDays(-6)), list.Count(x => x.Kind == "delete"))));
            var names = new[] { "월", "화", "수", "목", "금", "토", "일" };
            Row(sum, "최근 7일", L.Text(string.Join("   ", Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).Select(d => I18n.T(names[((int)d.DayOfWeek + 6) % 7]) + " " + blocks.Count(x => x.At.Date == d)))));
            if (blocks.Count > 0)
            {
                var hr = blocks.GroupBy(x => x.At.Hour).OrderByDescending(g => g.Count()).First();
                Row(sum, "가장 잦은 시간", L.Text(I18n.F("{0}시대 ({1}번)", hr.Key, hr.Count())));
            }
            f.Controls.Add(sum);

            var c = new TCard("최근 기록", list.Count > 80 ? I18n.F("최근 80개 · 모두 {0}개", list.Count) : null);
            if (list.Count == 0) Full(c, Sub("아직 기록이 없습니다."));
            foreach (var e in list.Take(80))
                Row(c, e.At.ToString("MM-dd HH:mm"), L.Text("[" + Activity.KindName(e.Kind) + "]  " + I18n.T(e.Text), true));
            var exp = Btn("CSV 로 내보내기");
            exp.Enabled = list.Count > 0;
            exp.Click += (s, e) =>
            {
                if (_demo) return;
                using (var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "NoVRC-" + DateTime.Now.ToString("yyyyMMdd") + ".csv" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try { int n = Activity.Export(d.FileName); Dialogs.Info(this, I18n.F("{0}개를 내보냈습니다.", n)); Kit.Reveal(d.FileName); }
                    catch (Exception ex) { Dialogs.Error(this, ex.Message); }
                }
            };
            var clr = Btn("기록 지우기", BtnKind.Danger);
            clr.Enabled = list.Count > 0;
            clr.Click += (s, e) =>
            {
                if (_demo) return;
                if (!ConfirmDelete(this, "활동 기록을 모두 지웁니다. 되돌릴 수 없습니다.") || !Protect.Allow(this, "기록 지우기")) return;
                Activity.Clear(); RefreshPage();
            };
            Full(c, L.Row(exp, clr));
            f.Controls.Add(c);
        }

        // ── 실험실 ──
        TCheck LabCheck(string text, bool value, Func<bool, bool> change)
        {
            var c = new TCheck(text) { Checked = value };
            bool busy = false;
            c.CheckedChanged += (s, e) =>
            {
                if (busy || _demo) return;
                if (!change(c.Checked)) { busy = true; c.Checked = !c.Checked; busy = false; return; }
                BeginInvoke(new Action(RefreshPage));
            };
            return c;
        }

        void BuildLabs(FlowLayoutPanel f)
        {
            if (!_demo) Labs.TidyLock();
            Header(f, "실험실", "새로 시험 중인 기능입니다. 모두 기본으로 꺼져 있습니다.");
            var warn = new TCard("⚠ 주의");
            Full(warn, L.Text("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요."));
            f.Controls.Add(warn);

            var c = new TCard("실험 기능");
            Full(c, LabCheck("🧪 자기 보호", !_demo && Labs.Watchdog, v => LabToggle(this, "watchdog", v)));
            Full(c, Sub(LabDesc("watchdog")));

            Full(c, LabCheck("🧪 VRChat 웹 페이지 탭 닫기", !_demo && Labs.WebClose, v => LabToggle(this, "webclose", v)));
            Full(c, Sub(LabDesc("webclose")));

            bool lockOn = !_demo && Labs.LockActive;
            Full(c, LabCheck("🧪 잠금 기간", lockOn, v => LabToggle(this, "lock", v)));
            Full(c, Sub(lockOn ? I18n.F("{0} 까지 잠겨 있습니다.", Labs.LockUntil.Value.ToString("yyyy-MM-dd HH:mm")) : LabDesc("lock")));

            bool alw = !_demo && Labs.Allowance;
            Full(c, LabCheck("🧪 하루 허용 시간", alw, v => LabToggle(this, "allowance", v)));
            var mins = Labs.AllowanceChoices;
            var cb = new TCombo(140, mins.Select(m => (object)Protect.Minutes(m)).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(mins, _demo ? 60 : Labs.AllowanceMin)), Enabled = alw };
            bool cbBusy = false;
            cb.SelectedIndexChanged += (s, e) =>
            {
                if (_demo || cbBusy) return;
                int nv = mins[cb.SelectedIndex];
                if (nv > Labs.AllowanceMin && !Protect.Allow(this, "허용 시간 늘리기")) { cbBusy = true; cb.SelectedIndex = Math.Max(0, Array.IndexOf(mins, Labs.AllowanceMin)); cbBusy = false; return; }
                Labs.AllowanceMin = nv;
            };
            Full(c, L.Row(L.Text("하루에", true), cb, L.Text(alw ? I18n.F("오늘 남은 시간 {0}분", Labs.LeftSeconds / 60) : "", true)));
            Full(c, Sub(LabDesc("allowance")));
            Full(c, LabCheck("🧪 친구 코드", !_demo && Friend.On, v => LabToggle(this, "friend", v)));
            Full(c, Sub(LabDesc("friend")));
            f.Controls.Add(c);

            // ── 시스템 차단 (Windows 설정을 바꿈) ──
            var sc = new TCard("🧪 시스템 차단 — Windows 설정을 바꿈");
            Full(sc, L.Text("Windows 의 hosts 파일 · 방화벽 · 레지스트리를 바꿔 막기를 더 세게 합니다. 켤 때 경고를 보여 주고 관리자 권한을 묻습니다. 바꾸기 전 값을 저장해 두었다가, 끄면 정확히 원래대로 되돌립니다. 켜 두면 잠시 허용 · 하루 허용 시간에도 막힙니다."));
            foreach (var id in SysLabs.Ids)
            {
                string iid = id;
                Full(sc, LabCheck(SysLabs.Name(id), !_demo && SysLabs.IsOn(id), v => SysToggle(this, iid, v)));
                Full(sc, Sub(SysLabs.Desc(id)));
            }
            f.Controls.Add(sc);
            LabsRevertCard(f);
        }

        /// <summary>설정 · 실험실 화면의 '실험실 › 모두 되돌리기'</summary>
        void LabsRevertCard(FlowLayoutPanel f)
        {
            var c = new TCard("실험실 › 모두 되돌리기");
            bool any = !_demo && SysLabs.AnyOn;
            Full(c, Sub(any ? I18n.F("실험실이 바꾼 Windows 설정이 있습니다: {0}", string.Join(", ", SysLabs.Ids.Where(SysLabs.IsOn).Select(x => I18n.T(SysLabs.Name(x))))) : "실험실이 바꾼 Windows 설정이 없습니다."));
            Full(c, Sub("hosts 파일 · 방화벽 규칙 · 레지스트리를 저장해 둔 원래 값으로 되돌리고 실험 기능을 모두 끕니다 (잠금 기간은 끝날 때까지 그대로). NoVRC 를 제거할 때도 저절로 되돌립니다."));
            var b = Btn("모두 되돌리기", BtnKind.Danger);
            b.Click += (s, e) => RevertAllLabs();
            Full(c, b);
            f.Controls.Add(c);
        }

        void RevertAllLabs()
        {
            if (_demo) return;
            if (!Dialogs.Confirm(this, "실험실이 바꾼 Windows 설정(hosts 파일 · 방화벽 규칙 · IFEO 레지스트리)을 모두 원래 값으로 되돌리고, 실험 기능을 모두 끕니다. 시스템 설정이 바뀌어 있으면 관리자 권한을 묻습니다.", "모두 되돌리기", "취소", true)) return;
            if (!Protect.Allow(this, "실험실 모두 되돌리기")) return;
            Labs.Watchdog = false; Labs.WebClose = false; Labs.Allowance = false;
            if (SysLabs.AnyOn)
            {
                if (Kit.IsAdmin) SysLabs.RevertAll();
                else if (!Kit.RelaunchElevated("--lab-sys revert", true)) { Dialogs.Error(this, "관리자 권한을 허용하지 않아 시스템 설정은 되돌리지 못했습니다."); RefreshPage(); return; }
            }
            foreach (var id in SysLabs.Ids) if (!SysLabs.IsOn(id)) Kit.Set("lab." + id, false);
            Activity.Add("lab", "실험실 › 모두 되돌리기");
            if (SysLabs.AnyOn) Dialogs.Error(this, "일부를 되돌리지 못했습니다. 다시 시도하거나 NoVRC 기록 파일(log)을 확인하세요.");
            else Dialogs.Info(this, "모두 원래대로 되돌렸습니다.");
            RefreshPage();
        }

        /// <summary>실험실 기능 켜기 · 끄기 (실험실 화면 · 처음 설정 마법사가 같이 씀). 안 바뀌었으면 false</summary>
        internal static bool LabToggle(IWin32Window o, string id, bool v)
        {
            switch (id)
            {
                case "watchdog":
                    if (!v && !Protect.Allow(o, "자기 보호 끄기")) return false;
                    Labs.Watchdog = v; if (v) Labs.WatchdogTick(); return true;
                case "webclose":
                    if (!v && !Protect.Allow(o, "웹 페이지 탭 닫기 끄기")) return false;
                    Labs.WebClose = v; return true;
                case "lock":
                {
                    if (!v) { if (Labs.LockActive) { Protect.Allow(o, "잠금 기간 끄기"); return false; } Labs.Lock = false; return true; }
                    var labels = Labs.LockChoices.Select(d => I18n.F("{0}일", d)).ToList();
                    int i = Dialogs.Pick(o, "얼마 동안 잠글까요?", labels, 0, "잠금 기간");
                    if (i < 0) return false;
                    if (!Dialogs.Confirm(o, I18n.F("{0} 동안 가드 끄기 · 막기 풀기 · 잠시 허용 · 시간표 바꾸기 · 비밀번호 바꾸기 · 끝내기를 할 수 없습니다. 잠금 비밀번호로도 풀 수 없고, 기간이 끝나야 풀립니다. 켤까요?", labels[i]), "잠그기", "취소", true)) return false;
                    if (!Protect.Allow(o, "잠금 기간 켜기")) return false;
                    Labs.StartLock(Labs.LockChoices[i]); return true;
                }
                case "friend":
                    if (v) return Protect.Allow(o, "친구 코드 켜기") && Friend.Setup(o);
                    if (!Protect.Allow(o, "친구 코드 끄기")) return false;
                    Friend.Off(); return true;
                case "allowance":
                    if (v && !Protect.Allow(o, "하루 허용 시간 켜기")) return false;
                    Labs.Allowance = v; return true;
                default: return SysToggle(o, id, v);
            }
        }
        internal static string LabDesc(string id) =>
            id == "watchdog" ? "NoVRC 가 작업 관리자 등으로 강제로 꺼지면 몇 초 뒤 알림 영역에서 다시 켭니다. 작은 지킴이 프로세스(NoVRC --watchdog)가 함께 돕니다."
            : id == "webclose" ? "앞에 있는 브라우저 창 제목에 VRChat 이 들어 있으면 그 탭을 닫습니다 (Ctrl+W). VRChat 이야기를 하는 다른 페이지도 닫힐 수 있습니다."
            : id == "friend" ? "막기를 약하게 하려면 믿는 친구의 인증 앱에 뜨는 6자리가 있어야 합니다. 인터넷 · 계정 없이 됩니다. 설정 파일을 직접 고치거나 NoVRC 를 지우는 것까지는 막지 못합니다."
            : id == "lock" ? "정한 날까지 막기를 약하게 하는 모든 일을 막습니다 (스스로 다짐할 때). 일반 권한 앱이라 NoVRC 를 지우는 것까지는 막지 못합니다."
            : id == "allowance" ? "VRChat 을 하루 정한 시간까지만 허용하고, 다 쓰면 끕니다 (5분 남으면 알림). 켜 둔 동안에는 VRChat 설치본을 지우지 않습니다. VR · 애드온 · 도구 막기는 그대로입니다."
            : SysLabs.Desc(id);

        internal static bool SysToggle(IWin32Window owner, string id, bool on)
        {
            if (on)
            {
                if (Dialogs.Custom(owner, "⚠ Windows 설정을 바꿉니다", SysLabs.Warning(id), new[] { "이해했고 켭니다", "취소" }, b => { }, 640) != 0) return false;
                if (id == "ifeo")
                {
                    var t = Dialogs.Input(owner, "위험이 큰 기능입니다. 확인하려면 '실행 막기' 를 그대로 입력하세요.", "", "한 번 더 확인");
                    if (t == null) return false;
                    if (t.Trim() != "실행 막기" && !t.Trim().Equals(I18n.T("실행 막기"), StringComparison.OrdinalIgnoreCase)) { Dialogs.Error(owner, "입력한 문구가 달라 켜지 않았습니다."); return false; }
                }
            }
            else if (!Protect.Allow(owner, "시스템 차단 끄기")) return false;
            if (Kit.IsAdmin) SysLabs.Set(id, on);
            else if (!Kit.RelaunchElevated("--lab-sys " + id + (on ? " on" : " off"), true)) { Dialogs.Error(owner, "관리자 권한을 허용하지 않았습니다."); return false; }
            if (SysLabs.IsOn(id) != on) { Dialogs.Error(owner, on ? "켜지 못했습니다. NoVRC 기록 파일(log)을 확인하세요." : "원래대로 되돌리지 못했습니다. 다시 시도하거나 NoVRC 기록 파일(log)을 확인하세요."); return false; }
            Kit.Set("lab." + id, on);
            return true;
        }
    }
}
