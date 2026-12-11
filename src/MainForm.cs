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
    public sealed class MainForm : KitForm
    {
        public static MainForm Current;
        static NotifyIcon _tray;
        static bool _exit, _demo;
        readonly Timer _live = new Timer { Interval = 5000 };

        public MainForm() : base(1000, 720)
        {
            Current = this;
            AddPage("home", "상태", "", BuildHome);
            AddPage("apps", "VR · 애드온 · 도구", "", BuildApps);
            AddPage("remove", "완전 삭제", "", BuildRemove);
            AddSettingsPage();
            ExtraSettings = BuildExtraSettings;
            EnsureTray();
            Guard.Notice += OnNotice;
            _live.Tick += (s, e) => { if (Visible && Page == "home") RefreshPage(); };
            _live.Start();
            FormClosed += (s, e) => { _live.Dispose(); Guard.Notice -= OnNotice; if (Current == this) Current = null; };
        }

        public static void Demo() { _demo = true; }

        void OnNotice(string msg)
        {
            try { BeginInvoke(new Action(() => { if (_tray != null && _tray.Visible) _tray.ShowBalloonTip(3000, "NoVRC", msg, ToolTipIcon.Info); })); } catch { }
        }

        // ── 알림 영역 ──
        void EnsureTray()
        {
            if (_tray != null) return;
            _tray = new NotifyIcon { Icon = Icon, Text = "NoVRC", Visible = !_demo };
            var m = new ContextMenuStrip();
            m.Items.Add(I18n.T("열기"), null, (s, e) => ShowMain());
            m.Items.Add(I18n.T("끝내기"), null, (s, e) =>
            {
                if (Guard.On && !Dialogs.Confirm(Current, "NoVRC 를 끝내면 VRChat 을 막지 않습니다. 끝낼까요?", "끝내기")) return;
                _exit = true; _tray.Visible = false; foreach (Form f in Application.OpenForms.Cast<Form>().ToList()) f.Close();
            });
            _tray.ContextMenuStrip = m;
            _tray.DoubleClick += (s, e) => ShowMain();
        }
        static void ShowMain() { var f = Current; if (f == null) return; f.Show(); f.WindowState = FormWindowState.Normal; f.Activate(); }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (Program.StartHidden && !DevShot.On) { Program.StartHidden = false; BeginInvoke(new Action(Hide)); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exit && !Rebuilding && !DevShot.On && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true; Hide();
                if (!Kit.GetBool("tray.told", false)) { Kit.Set("tray.told", true); _tray.ShowBalloonTip(4000, "NoVRC", I18n.T("알림 영역에서 계속 VRChat 을 막습니다. 끝내려면 아이콘을 오른쪽 클릭하세요."), ToolTipIcon.Info); }
                return;
            }
            base.OnFormClosing(e);
        }

        static TButton Btn(string text, BtnKind k = BtnKind.Normal) => new TButton(text, k, "");

        // ── 상태 ──
        void BuildHome(FlowLayoutPanel f)
        {
            bool on = _demo || Guard.On;
            Header(f, "VRChat 차단", on ? "가드가 켜져 있습니다. VRChat 이 켜지면 바로 끄고, 설치되면 지웁니다." : "가드가 꺼져 있습니다. 지금은 VRChat 을 막지 않습니다.");

            var g = new TCard(on ? "● 가드 켜짐" : "○ 가드 꺼짐", "다른 게임 · 안티치트 · 백신과 충돌하지 않게, 드라이버나 주입 없이 일반 권한으로만 동작합니다.");
            var sw = new TCheck("VRChat 막기 (켜지면 끄기)") { Checked = on };
            sw.CheckedChanged += (s, e) =>
            {
                if (_demo) return;
                if (!sw.Checked && !Dialogs.Confirm(this, "가드를 끄면 VRChat 을 막지 않습니다. 끌까요?", "끄기", "취소", true)) { sw.Checked = true; return; }
                Guard.On = sw.Checked; RefreshPage();
            };
            Row(g, "가드", sw);
            var del = new TCheck("VRChat 이 설치되면 바로 지우기") { Checked = _demo || Guard.AutoDelete };
            del.CheckedChanged += (s, e) => { if (!_demo) Guard.AutoDelete = del.Checked; };
            Row(g, "설치 감시", del);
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
            if (!_demo && Guard.LastEvent.Length > 0) Row(st, "최근", L.Text(Guard.LastEvent));
            var now = Btn("지금 끄고 지우기", BtnKind.Primary);
            now.Click += (s, e) =>
            {
                if (_demo) return;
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
                if (!Dialogs.Confirm(this, I18n.F("{0}곳을 지웁니다{1}. 되돌릴 수 없습니다.", sel.Count + apps.Count, photos.Checked ? I18n.T(" (사진 포함)") : "") + what, "완전 삭제", "취소", true)) return;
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
            var auto = new TCheck("Windows 에 로그인하면 알림 영역에서 시작 (권장)") { Checked = _demo || AutoRun };
            auto.CheckedChanged += (s, e) => { if (!_demo) AutoRun = auto.Checked; };
            Full(c, auto);
            bool adm = !_demo && AdminMode.On;
            var am = new TCheck("관리자 모드 — 로그인할 때 관리자 권한으로 시작 (서비스로 도는 VR 프로그램까지 막기)") { Checked = adm };
            am.CheckedChanged += (s, e) =>
            {
                if (_demo || am.Checked == AdminMode.On) return;
                if (am.Checked)
                {
                    if (!Kit.RelaunchElevated("--admin-task on", true) || !AdminMode.On) { Dialogs.Error(this, "관리자 모드를 켜지 못했습니다 (권한을 허용하지 않음)"); am.Checked = false; return; }
                    AutoRun = false;
                    if (!Kit.IsAdmin && Dialogs.Confirm(this, "관리자 모드를 켰습니다. 지금 관리자 권한으로 다시 시작할까요?", "다시 시작", "다음 로그인 때"))
                    { AdminMode.StartSoon(); _exit = true; _tray.Visible = false; Application.Exit(); }
                }
                else
                {
                    if (!Kit.RelaunchElevated("--admin-task off", true) || AdminMode.On) { Dialogs.Error(this, "관리자 모드를 끄지 못했습니다 (권한을 허용하지 않음)"); am.Checked = true; return; }
                    AutoRun = true;
                    Dialogs.Info(this, "관리자 모드를 껐습니다. NoVRC 가 멈춰 둔 서비스는 원래대로 되돌렸고, 다음 로그인부터 일반 권한으로 시작합니다.");
                }
            };
            Full(c, am);
            Full(c, Sub(Kit.IsAdmin ? "지금 관리자 권한으로 실행 중입니다." : "Meta Horizon Link · Virtual Desktop 처럼 서비스로 도는 프로그램은 관리자 권한이 있어야 멈출 수 있습니다. 서비스 · 드라이버를 설치하지 않고 작업 스케줄러만 씁니다."));
            var n = new TCheck("VRChat 을 끄거나 지우면 알림 띄우기") { Checked = _demo || Guard.Notify };
            n.CheckedChanged += (s, e) => { if (!_demo) Guard.Notify = n.Checked; };
            Full(c, n);
            f.Controls.Add(c);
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
                gc.CheckedChanged += (s, e) => { if (_demo) return; Apps.SetGroup(gg, gc.Checked); Guard.Refresh(); RefreshPage(); };
                Row(c, "묶음", gc);
                foreach (var x in found.Where(x => x.App.Group == g))
                {
                    var a = x.App;
                    bool run = running.Any(p => p.App == a);
                    var chk = new TCheck("막기") { Checked = _demo || a.On, Enabled = gon };
                    chk.CheckedChanged += (s, e) => { if (_demo) return; a.On = chk.Checked; Guard.Refresh(); };
                    var st = L.Text(Apps.Status(x) + (run ? " · " + I18n.T("실행 중") : "") + (a.NoteKo.Length > 0 ? "  — " + I18n.T(a.NoteKo) : ""), true);
                    var del = Btn("지우기", BtnKind.Danger); del.Enabled = x.Any;
                    var xx = x;
                    del.Click += async (s, e) =>
                    {
                        if (_demo) return;
                        if (!Dialogs.Confirm(this, I18n.F("{0} 을(를) 지웁니다 — 제거 프로그램 · 설치 폴더 · 설정까지. 되돌릴 수 없습니다.", a.Name), "지우기", "취소", true)) return;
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

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool AutoRun
        {
            get { try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("NoVRC") != null; } catch { return false; } }
            set { try { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) { if (value) k.SetValue("NoVRC", "\"" + Kit.ExePath + "\" --tray"); else k.DeleteValue("NoVRC", false); } } catch (Exception ex) { Kit.Log("자동 실행 설정 실패: " + ex.Message); } }
        }
    }
}
