using System;
using System.Drawing;
using System.IO;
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
                Name = "NoVRC", Repo = "kgy9948/NoVRC", Brand = Color.FromArgb(0xE0, 0x3A, 0x4A),
                DescKo = "VRChat 차단 — 켜면 끄고, 설치되면 지우고, 완전히 삭제", DescEn = "Blocks VRChat — closes it, removes installs, wipes it completely",
                NeedsAdmin = false, ExtraThemes = false, Cli = true,
            };
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { MainForm.Demo(); return new MainForm(); }); return 0; }
            if (args.Length > 0 && !args[0].StartsWith("--") || args.Length > 0 && (args[0] == "--help" || args[0] == "-h")) return CliMain(args);
            if (!Kit.SingleInstance()) return 0;
            StartHidden = args.Contains("--tray");
            if (!Kit.GetBool("firstRun.done", false)) { Kit.Set("firstRun.done", true); MainForm.AutoRun = true; }
            Guard.Start();
            Kit.RunGui(() => new MainForm());
            Guard.Stop();
            return 0;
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
                        Cli.Out(I18n.F("가드: {0} · 설치되면 지우기: {1} · 제작 도구도 막기: {2}", Guard.On ? I18n.T("켜짐") : I18n.T("꺼짐"), Guard.AutoDelete ? I18n.T("켜짐") : I18n.T("꺼짐"), Guard.BlockTools ? I18n.T("켜짐") : I18n.T("꺼짐")));
                        var run = Guard.Running(true);
                        Cli.Out(run.Count == 0 ? I18n.T("실행 중인 VRChat: 없음") : I18n.T("실행 중인 VRChat: ") + string.Join(", ", run.Select(p => p.Name + " (" + p.Pid + ")")));
                        var g = Targets.Game();
                        Cli.Out(g.Count == 0 ? I18n.T("설치된 VRChat: 없음") : I18n.F("설치된 VRChat: {0}곳", g.Count));
                        var h = History.Read();
                        Cli.Out(I18n.T("마지막 설치: ") + History.When(h.Install) + (h.Install != null ? "  · " + h.InstallFrom : ""));
                        Cli.Out(I18n.T("마지막 실행: ") + History.When(h.Run) + (h.Run != null ? "  · " + h.RunFrom : ""));
                        if (h.PlayMinutes > 0) Cli.Out(I18n.F("Steam 누적 플레이: {0}시간 {1}분", h.PlayMinutes / 60, h.PlayMinutes % 60));
                        Cli.Out(I18n.F("지금까지 끈 횟수 {0} · 지운 곳 {1}", Guard.Kills, Guard.Deletes));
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
                        if (list.Count == 0) { Cli.Out("VRChat 흔적이 없습니다"); return 0; }
                        foreach (var t in list) Cli.Out($"  [{Targets.KindName(t.Kind)}] {t.Path}");
                        if (!yes && !Cli.Confirm(I18n.F("위 {0}곳을 지웁니다. 되돌릴 수 없습니다. 계속할까요?", list.Count))) return 1;
                        Guard.KillAll(!noTools);
                        var r = Targets.Remove(list);
                        Cli.Out(I18n.F("지웠습니다: {0}곳 · {1}", r.Removed, Fs.Size(r.Bytes)));
                        foreach (var f in r.Failed) Cli.Err("  ✗ " + f);
                        if (r.NeedAdmin) Cli.Err("남은 항목은 관리자 터미널에서 다시 실행하세요");
                        return r.Failed.Count == 0 ? 0 : 1;
                    }
                    case "guard":
                        if (a.Count == 0 || a[0] != "on" && a[0] != "off") { Cli.Err("novrc guard on|off"); return 2; }
                        Guard.On = a[0] == "on"; Cli.Out(Guard.On ? "가드를 켰습니다" : "가드를 껐습니다"); return 0;
                    case "selftest": return SelfTest.Run();
                    default:
                        Cli.Out("NoVRC " + Kit.Version + " — " + I18n.T(Kit.Meta.DescKo));
                        Cli.Out("  novrc status                  " + I18n.T("가드 · 실행 · 설치 상태"));
                        Cli.Out("  novrc scan [--photos]         " + I18n.T("VRChat 이 남긴 것 모두 보기"));
                        Cli.Out("  novrc kill                    " + I18n.T("켜져 있는 VRChat 끄기"));
                        Cli.Out("  novrc remove [--game] [--photos] [--no-tools] [--yes]  " + I18n.T("VRChat 완전 삭제 (--game: 게임 파일만)"));
                        Cli.Out("  novrc guard on|off            " + I18n.T("가드 켜기 · 끄기 (NoVRC 를 다시 켜면 적용)"));
                        return cmd == "help" ? 0 : 2;
                }
            }
            catch (Exception ex) { Cli.Err(ex.Message); return 1; }
        }
    }
}
