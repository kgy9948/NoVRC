using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using NowKit;

namespace NoVRC
{
    static class Program
    {
        public static bool StartHidden;

        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta
            {
                Name = "NoVRC", Repo = "kgy9948/NoVRC", Brand = Color.FromArgb(0x0B, 0x74, 0x70), BrandDark = Color.FromArgb(0x10, 0xA7, 0xA1),
                DescKo = "VRChat 차단 — 켜면 끄고, 설치되면 지우고, 완전히 삭제", DescEn = "Blocks VRChat — closes it, removes installs, wipes it completely",
                UpdateKo = "설치하는 몇 초 동안 VRChat 차단이 쉬고, 다시 열리면 바로 막기 시작합니다.",
                UpdateEn = "VRChat blocking pauses for a few seconds and starts again as soon as the app reopens.",
                NeedsAdmin = false, ExtraThemes = false, Cli = true, TrayArg = "--tray", Auto = AdminMode.Spec,
            };
            // 실험실 › VRChat.exe 실행 막기: Windows 가 VRChat.exe 대신 부름 (가장 먼저, 빨리 끝냄)
            if (args.Length >= 1 && args[0] == "--ifeo-block") return SysLabs.IfeoBlocked(args);
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (AutoStart.Handle(args, out int ac)) return ac;   // 관리자 작업 만들기 · 치우기 (관리자 권한으로 불림)
            if (args.Length >= 2 && args[0] == "--setup-shot") return SetupWizard.DevShots(args);
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { MainForm.Demo(); return new MainForm(); }); return 0; }
            if (args.Length > 0 && !args[0].StartsWith("--") || args.Length > 0 && (args[0] == "--help" || args[0] == "-h")) return CliMain(args);
            // 관리자 권한으로 불리는 도우미 (설정의 '관리자 모드' · 제거 프로그램의 정리)
            if (args.Length >= 2 && args[0] == "--admin-task")
            {
                if (args[1] == "services") { Apps.RestoreServices(); return 0; }
                return 2;
            }
            // 실험실 시스템 기능 (관리자 권한으로 불림): --lab-sys <hosts|firewall|ifeo> on|off · --lab-sys revert
            if (args.Length >= 2 && args[0] == "--lab-sys")
            {
                if (args[1] == "revert") return SysLabs.RevertAll().Count == 0 ? 0 : 1;
                return args.Length >= 3 && SysLabs.Ids.Contains(args[1]) && SysLabs.Set(args[1], args[2] == "on") == null ? 0 : 1;
            }
            if (args.Length >= 2 && args[0] == "--watchdog") return int.TryParse(args[1], out var wp) ? Labs.RunWatchdog(wp) : 2;
            if (args.Length >= 1 && args[0] == "--cleanup")
            {
                // NoVRC 를 지울 때: 꺼 둔 서비스 · 실험실이 바꾼 시스템 설정을 원래대로 (관리자 권한이 필요하면 한 번 묻는다)
                bool lab = SysLabs.AnyOn;
                AutoStart.RemoveAll();
                if (Apps.Saved().Count > 0 || lab) { if (Kit.IsAdmin) { Apps.RestoreServices(); SysLabs.RevertAll(); } else Kit.RelaunchElevated("--cleanup", true); }
                return 0;
            }
            var auto = AutoStart.Begin(args);
            bool quiet = args.Contains("--quiet");
            if (quiet) { MainForm.Quiet = true; AdminMode.SetAutoRun(true); }   // 조용히 설치한 뒤: NoVRC.exe --quiet
            if (auto == null && !quiet && !args.Contains("--tray")) AutoStart.Handover();   // 로그인 때 켜진 복사본보다 새 버전을 열었으면 바꿔 줌
            if (!Kit.SingleInstance())
            {
                if (auto == null && !quiet && !args.Contains("--tray")) MainForm.SignalShow();   // 숨겨 둔 창 (조용한 모드 · 알림 영역) 열기
                return 0;
            }
            StartHidden = args.Contains("--tray") || quiet || auto != null && !auto.Window;
            AdminMode.Tidy();   // 업데이트한 설치 프로그램이 --tray 없이 다시 적어 두면 바로잡음 (로그인할 때 창이 뜨지 않게)
            MainForm.ListenShow();
            bool fresh = !Kit.GetBool("firstRun.done", false);
            // 처음 설정 마법사: 새로 설치해 처음 켤 때만. 이미 쓰던 사람(업데이트) · 조용히 설치는 띄우지 않음
            if ((!fresh || quiet) && SetupWizard.Pending) SetupWizard.MarkSeen();
            if (fresh) { Kit.Set("firstRun.done", true); Kit.Set("apps.before", "?"); AdminMode.SetAutoRun(true); }
            if (Protect.At("firstRun.at") == null) Protect.SetAt("firstRun.at", DateTime.Now);
            Guard.Start();
            Kit.RunGui(() => new MainForm());
            Labs.MarkCleanExit();
            Guard.Stop(); Days.Save(true);
            return Kit.ExitCode;
        }

        static int CliMain(string[] argv)
        {
            Cli.Begin();
            var a = Cli.Parse(argv);
            string cmd = a.Count > 0 ? a[0].ToLowerInvariant() : "help"; if (a.Count > 0) a.RemoveAt(0);
            bool yes = argv.Contains("--yes") || argv.Contains("-y"), photos = argv.Contains("--photos"), noTools = argv.Contains("--no-tools");
            try
            {
                switch (cmd)
                {
                    case "status":
                    {
                        string OnOff(bool b) => b ? I18n.T("켜짐") : I18n.T("꺼짐");
                        Cli.Out(I18n.F("가드: {0} · 설치되면 지우기: {1} · 관리자 모드: {2}", OnOff(Guard.On), OnOff(Guard.AutoDelete), OnOff(AdminMode.On)));
                        foreach (Group gr in Enum.GetValues(typeof(Group))) Cli.Out(I18n.F("  {0}: {1}", Apps.GroupName(gr), OnOff(Apps.GroupOn(gr))));
                        var run = Guard.Running(true);
                        Cli.Out(run.Count == 0 ? I18n.T("실행 중인 VRChat: 없음") : I18n.T("실행 중인 VRChat: ") + string.Join(", ", run.Select(p => p.Name + " (" + p.Pid + ")")));
                        var g = Targets.Game();
                        Cli.Out(g.Count == 0 ? I18n.T("설치된 VRChat: 없음") : I18n.F("설치된 VRChat: {0}곳", g.Count));
                        var h = History.Read();
                        Cli.Out(I18n.T("마지막 설치: ") + History.When(h.Install) + (h.Install != null ? "  · " + h.InstallFrom : ""));
                        Cli.Out(I18n.T("마지막 실행: ") + History.When(h.Run) + (h.Run != null ? "  · " + h.RunFrom : ""));
                        if (h.PlayMinutes > 0) Cli.Out(I18n.F("Steam 누적 플레이: {0}시간 {1}분", h.PlayMinutes / 60, h.PlayMinutes % 60));
                        Cli.Out(I18n.F("지금까지 끈 횟수 {0} · 지운 곳 {1}", Guard.Kills, Guard.Deletes));
                        if (Protect.Paused) Cli.Out(I18n.F("잠시 허용 중: {0} 까지", Protect.PauseUntil.Value.ToString("HH:mm")));
                        Cli.Out(I18n.T("차단 시간표: ") + Protect.SchedText());
                        if (Protect.HasPin) Cli.Out(I18n.T("잠금 비밀번호: 켜짐"));
                        if (Labs.LockActive) Cli.Out(I18n.F("잠금 기간: {0} 까지", Labs.LockUntil.Value.ToString("yyyy-MM-dd HH:mm")));
                        return 0;
                    }
                    case "scan":
                    {
                        var all = Targets.All(photos, !noTools);
                        foreach (var t in all) Cli.Out($"[{Targets.KindName(t.Kind)}] {t.What}{(t.NeedsAdmin ? " *" : "")}\n    {t.Path}");
                        Cli.Out(all.Count == 0 ? I18n.T("VRChat 흔적이 없습니다") : I18n.F("{0}곳 · * = 관리자 권한 필요", all.Count));
                        return 0;
                    }
                    case "kill":
                    {
                        int n = Guard.KillAll(!noTools);
                        Cli.Out(n == 0 ? I18n.T("실행 중인 VRChat 이 없습니다") : I18n.F("{0}개를 껐습니다", n));
                        return 0;
                    }
                    case "remove": case "uninstall": case "wipe":
                    {
                        bool gameOnly = argv.Contains("--game");
                        var list = gameOnly ? Targets.Game() : Targets.All(photos, !noTools);
                        var groups = new List<Group>();
                        if (!gameOnly) { if (argv.Contains("--vr")) groups.Add(Group.VR); if (!argv.Contains("--no-addons")) groups.Add(Group.Addon); if (!noTools) groups.Add(Group.Tools); }
                        var apps = groups.Count == 0 ? new List<Found>() : Apps.DetectAll(true).Where(f => groups.Contains(f.App.Group) && f.Any).ToList();
                        if (list.Count == 0 && apps.Count == 0) { Cli.Out("VRChat 흔적이 없습니다"); return 0; }
                        foreach (var t in list) Cli.Out($"  [{Targets.KindName(t.Kind)}] {t.Path}");
                        foreach (var f in apps) Cli.Out($"  [{Apps.GroupName(f.App.Group)}] {f.App.Name} — {Apps.Status(f)}");
                        if (!yes && (!Cli.Confirm(I18n.F("위 {0}곳을 지웁니다. 되돌릴 수 없습니다. 계속할까요?", list.Count + apps.Count)) || !Cli.Confirm(I18n.T("마지막 확인 — 정말 지울까요?")))) return 1;
                        Guard.Refresh(); Guard.KillAll(true);
                        var r = Targets.Remove(list);
                        int done = r.Removed; var failed = new List<string>(r.Failed); bool needAdmin = r.NeedAdmin;
                        foreach (var f in apps) { var o = Apps.Remove(f, true); done += o.Done; failed.AddRange(o.Failed); needAdmin |= o.NeedAdmin; r.Bytes += o.Bytes; }
                        Cli.Out(I18n.F("지웠습니다: {0}곳 · {1}", done, Fs.Size(r.Bytes)));
                        foreach (var f in failed) Cli.Err("  ✗ " + f);
                        if (needAdmin) Cli.Err("남은 항목은 관리자 터미널에서 다시 실행하세요");
                        return failed.Count == 0 ? 0 : 1;
                    }
                    case "apps":
                    {
                        Guard.Refresh(true);
                        var run = Guard.Running(true);
                        foreach (Group gr in Enum.GetValues(typeof(Group)))
                        {
                            Cli.Out("── " + Apps.GroupName(gr) + (Apps.GroupOn(gr) ? "" : "  (" + I18n.T("막지 않음") + ")"));
                            foreach (var f in Guard.Found.Where(x => x.App.Group == gr))
                            {
                                bool r = run.Any(p => p.App == f.App);
                                Cli.Out($"  {(f.App.On ? "■" : "□")} {f.App.Id,-13} {f.App.Name,-30} {Apps.Status(f)}{(r ? " · " + I18n.T("실행 중") : "")}");
                            }
                        }
                        Cli.Out(I18n.T("■ = 막는 중 · 바꾸기: novrc block <id|vr|addon|tools> on|off"));
                        return 0;
                    }
                    case "block":
                    {
                        if (a.Count < 2 || a[1] != "on" && a[1] != "off") { Cli.Err("novrc block <id|vr|addon|tools> on|off"); return 2; }
                        bool on = a[1] == "on";
                        if (!on && !Protect.CliAllow(argv)) return 3;
                        var g = a[0].ToLowerInvariant() == "vr" ? Group.VR : a[0].ToLowerInvariant() == "addon" ? Group.Addon : a[0].ToLowerInvariant() == "tools" ? (Group?)Group.Tools : null;
                        if (g != null) { Apps.SetGroup(g.Value, on); Cli.Out(Apps.GroupName(g.Value) + ": " + (on ? I18n.T("막음") : I18n.T("막지 않음"))); return 0; }
                        var app = Apps.Get(a[0]);
                        if (app == null) { Cli.Err(I18n.T("모르는 이름입니다 — novrc apps 로 목록 보기")); return 2; }
                        app.On = on; Cli.Out(app.Name + ": " + (on ? I18n.T("막음") : I18n.T("막지 않음"))); return 0;
                    }
                    case "guard":
                        if (a.Count == 0 || a[0] != "on" && a[0] != "off") { Cli.Err("novrc guard on|off"); return 2; }
                        if (a[0] == "off" && !Protect.CliAllow(argv)) return 3;
                        Guard.On = a[0] == "on"; Cli.Out(Guard.On ? "가드를 켰습니다" : "가드를 껐습니다"); return 0;
                    case "pause":
                    {
                        if (a.Count == 0 || !int.TryParse(a[0], out int min) || min < 1 || min > 24 * 60) { Cli.Err("novrc pause <분 (1~1440)>"); return 2; }
                        if (!Urge.MayPause) { Cli.Err(I18n.T("먼저 10분을 보내기로 하셨습니다: novrc urge start")); return 3; }
                        if (!Protect.CliAllow(argv)) return 3;
                        Protect.Pause(min);
                        Cli.Out(I18n.F("{0} 까지 VRChat 을 막지 않습니다 (그 뒤 저절로 다시 막음)", Protect.PauseUntil.Value.ToString("HH:mm")));
                        return 0;
                    }
                    case "quiet":
                        if (a.Count == 0 || a[0] != "on" && a[0] != "off") { Cli.Out(I18n.T("조용한 모드: ") + (MainForm.Quiet ? I18n.T("켜짐") : I18n.T("꺼짐"))); Cli.Err("novrc quiet on|off"); return a.Count == 0 ? 0 : 2; }
                        MainForm.Quiet = a[0] == "on";
                        Cli.Out(MainForm.Quiet ? "조용한 모드를 켰습니다 (알림 영역 아이콘 · 알림 없음, 창은 novrc show)" : "조용한 모드를 껐습니다");
                        return 0;
                    case "show":
                        if (MainForm.SignalShow()) { Cli.Out("NoVRC 창을 열었습니다"); return 0; }
                        Cli.Err("NoVRC 가 켜져 있지 않습니다"); return 1;
                    case "resume":
                        Protect.Resume(); Cli.Out("다시 막습니다"); return 0;
                    case "log":
                    {
                        int n = a.Count > 0 && int.TryParse(a[0], out int nn) ? Math.Max(1, nn) : 30;
                        var list = Activity.Read();
                        foreach (var e in list.Take(n)) Cli.Out(e.At.ToString("yyyy-MM-dd HH:mm:ss") + "  [" + Activity.KindName(e.Kind) + "] " + I18n.T(e.Text));
                        if (list.Count == 0) Cli.Out("기록이 없습니다");
                        return 0;
                    }
                    case "labs":
                    {
                        if (a.Count > 0 && a[0] == "revert")
                        {
                            if (!SysLabs.AnyOn) { Cli.Out(I18n.T("되돌릴 실험실 시스템 설정이 없습니다")); return 0; }
                            if (!Protect.CliAllow(argv)) return 3;
                            if (!yes && !Cli.Confirm(I18n.T("실험실이 바꾼 시스템 설정(hosts · 방화벽 · IFEO)을 모두 원래대로 되돌릴까요?"))) return 1;
                            if (Kit.IsAdmin) { var bad = SysLabs.RevertAll(); foreach (var b in bad) Cli.Err("  ✗ " + b); }
                            else if (!Kit.RelaunchElevated("--lab-sys revert", true)) { Cli.Err(I18n.T("관리자 권한을 허용하지 않았습니다")); return 1; }
                            Cli.Out(SysLabs.AnyOn ? I18n.T("일부를 되돌리지 못했습니다 (NoVRC 기록 파일 참고)") : I18n.T("모두 원래대로 되돌렸습니다"));
                            return SysLabs.AnyOn ? 1 : 0;
                        }
                        foreach (var id in SysLabs.Ids) Cli.Out((SysLabs.IsOn(id) ? "■ " : "□ ") + id.PadRight(9) + " " + I18n.T(SysLabs.Name(id)));
                        Cli.Out(I18n.T("■ = 켜짐 · 켜기는 앱의 실험실 화면에서 (경고 확인 필요) · 모두 되돌리기: novrc labs revert"));
                        return 0;
                    }
                    case "autostart":
                        if (a.Count > 0 && a[0] != "status" && a[0] != "admin-quiet" && !(a[0] == "normal" && !AdminMode.On) && !Protect.CliAllow(argv)) return 3;
                        return AutoStart.Cli(a);
                    case "urge":
                    {
                        var w = a.Count > 0 ? a[0] : "status";
                        if (w == "start") { if (Urge.State == Urge.Step.None) Urge.Begin(); }
                        else if (w == "ok" || w == "again") { if (Urge.State != Urge.Step.Done) { Cli.Err(I18n.T("10분이 끝난 뒤에 답할 수 있습니다")); return 1; } Urge.Answer(w == "ok"); }
                        else if (w != "status") { Cli.Err("novrc urge [start|ok|again]"); return 2; }
                        if (argv.Contains("--json")) { Cli.Out(MiniJson.Write(MiniJson.O("state", Urge.State.ToString().ToLowerInvariant(), "secondsLeft", (double)Urge.Left, "task", Urge.Task, "times", (double)Urge.Count, "passed", (double)Urge.Passed))); return 0; }
                        Cli.Out(Urge.State == Urge.Step.Waiting ? I18n.F("{0}분 남았습니다", (Urge.Left + 59) / 60) + (Urge.Task.Length > 0 ? " · " + Urge.Task : "") : Urge.State == Urge.Step.Done ? I18n.T("10분이 지났습니다: novrc urge ok (지나감) · again (한 번 더)") : I18n.F("흔들린 때 {0}번 가운데 {1}번을 넘겼습니다", Urge.Count, Urge.Passed));
                        return 0;
                    }
                    case "days":
                    {
                        var all = Days.All; var (sn, sb) = Days.Streak(all, DateTime.Today);
                        if (argv.Contains("--json")) { Cli.Out(MiniJson.Write(MiniJson.O("streak", (double)sn, "best", (double)sb, "days", all.Select(d => (object)MiniJson.O("date", d.Date.ToString("yyyy-MM-dd"), "tries", (double)d.Tries, "minutes", (double)d.Minutes)).ToList()))); return 0; }
                        Cli.Out(I18n.F("하지 않은 날: 지금 {0}일째 · 가장 길게 {1}일", sn, sb));
                        foreach (var d in all.Skip(Math.Max(0, all.Count - 14))) Cli.Out("  " + d.Date.ToString("yyyy-MM-dd") + "  " + DayGrid.Word(d));
                        return 0;
                    }
                    case "keep":
                    {
                        var w = a.Count > 0 ? a[0] : "list";
                        if (w == "add" && a.Count > 1) { if (!Protect.CliAllow(argv)) return 3; var why = KeepFolders.Add(a[1]); if (why != null) { Cli.Err(why); return 1; } }
                        else if (w == "remove" && a.Count > 1) KeepFolders.Remove(Paths.Full(a[1]) ?? a[1]);
                        else if (w != "list") { Cli.Err("novrc keep [add|remove <폴더>]"); return 2; }
                        foreach (var d in KeepFolders.All) Cli.Out("  " + d);
                        if (KeepFolders.All.Count == 0) Cli.Out(I18n.T("건드리지 않을 폴더가 없습니다"));
                        return 0;
                    }
                    case "selftest": return SelfTest.Run();
                    default:
                        Cli.Out("NoVRC " + Kit.Version + " — " + I18n.T(Kit.Meta.DescKo));
                        Cli.Out("  novrc status                  " + I18n.T("가드 · 실행 · 설치 상태"));
                        Cli.Out("  novrc scan [--photos]         " + I18n.T("VRChat 이 남긴 것 모두 보기"));
                        Cli.Out("  novrc kill                    " + I18n.T("켜져 있는 VRChat 끄기"));
                        Cli.Out("  novrc apps                    " + I18n.T("찾을 수 있는 VR · 애드온 · 제작 도구와 상태"));
                        Cli.Out("  novrc block <id|vr|addon|tools> on|off  " + I18n.T("앱 · 묶음 막기 켜기 · 끄기"));
                        Cli.Out("  novrc remove [--game] [--photos] [--vr] [--no-addons] [--no-tools] [--yes]  " + I18n.T("완전 삭제 (애드온 · 제작 도구 포함, --vr: VR 프로그램도)"));
                        Cli.Out("  novrc guard on|off            " + I18n.T("가드 켜기 · 끄기 (NoVRC 를 다시 켜면 적용)"));
                        Cli.Out("  novrc pause <분> · resume     " + I18n.T("잠시 허용 (정한 시간 뒤 저절로 다시 막음) · 바로 다시 막기"));
                        Cli.Out("  novrc log [개수]              " + I18n.T("활동 기록 보기 (최근 것부터)"));
                        Cli.Out("  novrc urge [start|ok|again]   " + I18n.T("흔들릴 때 10분: 시작 · 지나감 · 한 번 더 (--json)"));
                        Cli.Out("  novrc days                    " + I18n.T("날마다의 기록과 이어 온 날 (--json)"));
                        Cli.Out("  novrc keep [add|remove <폴더>]  " + I18n.T("끄지도 지우지도 않을 폴더"));
                        Cli.Out("  novrc " + AutoStart.CliHelp + "  " + I18n.T("로그인할 때 켜기 (admin-quiet = 관리자 모드)"));
                        Cli.Out("  novrc quiet on|off · show     " + I18n.T("조용한 모드 (알림 영역 아이콘 · 알림 없음) · 숨긴 창 열기"));
                        Cli.Out("  novrc labs [revert]           " + I18n.T("실험실 시스템 설정 상태 · 모두 원래대로 되돌리기"));
                        Cli.Out("  " + I18n.T("잠금 비밀번호를 정했으면 끄기 · 풀기 · 잠시 허용에 --pin <비밀번호> (없으면 물어봄)"));
                        return cmd == "help" ? 0 : 2;
                }
            }
            catch (Exception ex) { Cli.Err(ex.Message); return 1; }
        }
    }
}
