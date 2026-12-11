using System;
using System.Collections.Generic;
using System.Linq;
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
            var tools = new TCheck("VRChat Creator Companion(제작 도구)도 막기") { Checked = !_demo && Guard.BlockTools };
            tools.CheckedChanged += (s, e) => { if (!_demo) Guard.BlockTools = tools.Checked; };
            Row(g, "제작 도구", tools);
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
            var tools = new TCheck("VRChat Creator Companion(제작 도구)도 지우기") { Checked = true };
            Full(opt, photos); Full(opt, tools);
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
                if (sel.Count == 0) { Dialogs.Info(this, "VRChat 흔적이 없습니다."); return; }
                if (!Dialogs.Confirm(this, I18n.F("{0}곳을 지웁니다{1}. 되돌릴 수 없습니다.", sel.Count, photos.Checked ? I18n.T(" (사진 포함)") : ""), "완전 삭제", "취소", true)) return;
                Cursor = Cursors.WaitCursor;
                Guard.KillAll(true);
                System.Threading.Thread.Sleep(800);
                var r = Targets.Remove(sel);
                Cursor = Cursors.Default;
                var msg = I18n.F("지웠습니다: {0}곳 · {1}", r.Removed, Fs.Size(r.Bytes));
                if (r.Failed.Count > 0) msg += "\n\n" + I18n.T("지우지 못한 곳:") + "\n" + string.Join("\n", r.Failed.Take(12));
                if (r.NeedAdmin && !Kit.IsAdmin)
                {
                    if (Dialogs.Confirm(this, msg + "\n\n" + I18n.T("남은 것은 관리자 권한이 필요합니다. 관리자 권한으로 남은 것을 지울까요?"), "관리자로 지우기", "닫기"))
                        Kit.RelaunchElevated("remove --yes" + (photos.Checked ? " --photos" : "") + (tools.Checked ? "" : " --no-tools"), true);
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
            var n = new TCheck("VRChat 을 끄거나 지우면 알림 띄우기") { Checked = _demo || Guard.Notify };
            n.CheckedChanged += (s, e) => { if (!_demo) Guard.Notify = n.Checked; };
            Full(c, n);
            f.Controls.Add(c);
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool AutoRun
        {
            get { try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("NoVRC") != null; } catch { return false; } }
            set { try { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) { if (value) k.SetValue("NoVRC", "\"" + Kit.ExePath + "\" --tray"); else k.DeleteValue("NoVRC", false); } } catch (Exception ex) { Kit.Log("자동 실행 설정 실패: " + ex.Message); } }
        }
    }
}
