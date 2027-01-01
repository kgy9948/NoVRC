using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;

namespace NoVRC
{
    /// <summary>시험용 프로세스 목록</summary>
    sealed class FakeProcs : IProcs
    {
        sealed class P { public string Path; public DateTime At; public int Asked; }
        readonly Dictionary<int, P> _l = new Dictionary<int, P>(); int _next = 900000;
        public int Add(string path, int ageS = 1) { _l[++_next] = new P { Path = path, At = DateTime.Now.AddSeconds(-ageS) }; return _next; }
        public bool Alive(int pid) => _l.ContainsKey(pid);
        public int Asked(int pid) => _l.TryGetValue(pid, out var p) ? p.Asked : 0;
        public void Clear() => _l.Clear();
        public List<(int pid, string name)> All() => _l.Select(x => (x.Key, Path.GetFileNameWithoutExtension(x.Value.Path))).ToList();
        public string PathOf(int pid) => _l.TryGetValue(pid, out var p) ? p.Path : null;
        public DateTime? Started(int pid) => _l.TryGetValue(pid, out var p) ? p.At : (DateTime?)null;
        public bool Kill(int pid) => _l.Remove(pid);
        public int AskClose(int pid) { if (!_l.TryGetValue(pid, out var p)) return 0; p.Asked++; return 1; }
    }

    static partial class SelfTest
    {
        /// <summary>남의 폴더 · 작업 중인 프로그램 · 프로젝트를 건드리지 않는지</summary>
        static void MoreSafety(Action<string, bool> Check, Func<string, string> P, Action<string> F, Func<string, string> R, FakeProcs fake)
        {
            string Un(string key) => R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\" + key);
            void Entry(string key, string name, string loc, string icon = null) { Reg.SetForTest(Un(key), "DisplayName", name); Reg.SetForTest(Un(key), "InstallLocation", loc); if (icon != null) Reg.SetForTest(Un(key), "DisplayIcon", icon); Apps.UninstallList(true); }
            var unity = Apps.Get("unity"); var vrcx = Apps.Get("vrcx");

            // 제거 목록이 남의 폴더를 가리킴
            F(@"Shared\Photos\a.jpg"); F(@"Shared\Game\game.exe"); F(@"Shared\unins000.exe");
            Entry("VRCXbad", "VRCX", P("Shared"), P(@"Shared\unins000.exe"));
            Check("안전: 여럿이 쓰는 폴더를 가리키는 제거 항목은 설치 폴더로 보지 않음", Apps.Detect(vrcx).Dirs.Count == 0);
            int other = fake.Add(P(@"Shared\Game\game.exe"));
            Check("안전: 그 폴더의 다른 프로그램을 끄지 않음", !Apps.Running(Apps.BuildMatcher(new[] { vrcx }, new List<Found> { Apps.Detect(vrcx) })).Any(x => x.pid == other));
            F(@"Shared\VRCX.exe"); Entry("Third", "Third Game", P(@"Shared\Game"));
            Check("안전: 앱 실행 파일이 있어도 다른 프로그램의 설치 폴더가 안에 있으면 제외", Apps.Detect(vrcx).Dirs.Count == 0);
            Reg.DeleteTree(Un("VRCXbad")); Reg.DeleteTree(Un("Third"));
            F(@"PF2\VRCX\VRCX.exe"); Entry("VRCXok", "VRCX", P(@"PF2\VRCX"));
            Check("안전: 진짜 설치 폴더는 그대로 찾음", Apps.Detect(vrcx).Dirs.SequenceEqual(new[] { P(@"PF2\VRCX") })); Reg.DeleteTree(Un("VRCXok")); Apps.UninstallList(true);

            // 중요한 폴더와 그것을 품은 폴더
            var up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Check("안전: 사용자 폴더를 품은 폴더 · Windows 안 · 네트워크 · 시작 메뉴는 못 지움", new[] { Path.GetDirectoryName(up), up, win, Path.Combine(win, "System32"), @"\\nas\share\VRChat", Environment.GetFolderPath(Environment.SpecialFolder.Programs), Path.Combine(up, "Downloads"), P(@"Steam\steamapps"), P("Steam"), Kit.ExeDir }.All(x => !Targets.SafeToDelete(x)));
            Check("안전: Steam 설치 폴더 이름이 경로 글자거나 점이면 무시", !Targets.PlainName("..") && !Targets.PlainName(".") && !Targets.PlainName(@"a\b") && !Targets.PlainName("C:") && !Targets.PlainName(" .. ") && Targets.PlainName("SteamVR"));
            Check("안전: 레지스트리 공용 자리는 통째로 지우지 않음", new[] { @"HKCU\Software", @"HKCU\Software\Classes", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "HKCU", "" }.All(x => { try { Reg.DeleteTree(x); return false; } catch (InvalidOperationException) { return true; } }));

            // VRChat.exe 가 다른 게임들과 한 폴더에
            F(@"AllGames\VRChat.exe"); F(@"AllGames\Chess\chess.exe"); F(@"AllGames\notes.exe");
            Check("안전: 여러 게임을 모아 둔 폴더의 VRChat.exe 때문에 폴더째 지우지 않음", !Targets.IsGameDir(P("AllGames")));
            F(@"Solo\VRChat.exe"); F(@"Solo\UnityCrashHandler64.exe"); F(@"Solo\VRChat_Data\x");
            Check("안전: VRChat 것만 든 폴더는 이름이 달라도 찾음", Targets.IsGameDir(P("Solo")));

            // Unity 프로젝트
            File.WriteAllText(P(@"AppData\x"), ""); Directory.CreateDirectory(P(@"AppData\UnityHub")); F(@"UnityHome\2021.3.1f1\Editor\Unity.exe"); F(@"UnityHome\MyWorld\ProjectSettings\ProjectVersion.txt"); F(@"UnityHome\MyWorld\Assets\a.cs");
            File.WriteAllText(P(@"AppData\UnityHub\secondaryInstallPath.json"), "\"" + P("UnityHome").Replace(@"\", @"\\") + "\"");
            var uf = Apps.Detect(unity);
            Check("안전: Unity 설치 위치를 바꿨어도 에디터 버전 폴더만 (옆의 프로젝트 폴더는 아님)", uf.Dirs.Any(d => d.EndsWith(@"UnityHome\2021.3.1f1")) && !uf.Dirs.Any(d => d.EndsWith("UnityHome") || d.Contains("MyWorld")));
            var rp = Targets.Remove(new[] { new Target { Kind = Kind.Tools, Path = P("UnityHome") } });
            Check("안전: 프로젝트가 든 폴더는 지우기 직전에도 거절", rp.Removed == 0 && rp.Failed.Count == 1 && File.Exists(P(@"UnityHome\MyWorld\Assets\a.cs")));

            // 열려 있던 에디터
            fake.Clear(); Guard.ForgetAsked(); Guard.Refresh();
            int oldEd = fake.Add(P(@"UnityHome\2021.3.1f1\Editor\Unity.exe"), 3600), helper = fake.Add(P(@"UnityHome\2021.3.1f1\Editor\Data\bee_backend.exe"), 30);
            Guard.KillAll(true); Guard.KillAll(true);
            Check("작업 보호: 오래 켜 둔 Unity 는 끄지 않고 닫기를 한 번만 부탁 · 딸린 프로그램도 그대로", fake.Alive(oldEd) && fake.Alive(helper) && fake.Asked(oldEd) == 1 && fake.Asked(helper) == 0);
            var ro = Apps.Remove(Apps.Detect(unity), true);
            Check("작업 보호: 열려 있으면 지우기도 하지 않음", ro.Done == 0 && ro.Failed.Count == 1 && fake.Alive(oldEd) && File.Exists(P(@"UnityHome\2021.3.1f1\Editor\Unity.exe")));
            fake.Clear(); int newEd = fake.Add(P(@"UnityHome\2021.3.1f1\Editor\Unity.exe"), 2); Guard.KillAll(true);
            Check("작업 보호: 막는 동안 막 켠 Unity 는 바로 끔", !fake.Alive(newEd));

            // 지키기로 한 폴더
            Kit.Set("keep.dirs", null);
            Check("건드리지 않을 폴더: 드라이브 · Windows · VRChat 자리는 못 넣음", KeepFolders.Add(@"C:\") != null && KeepFolders.Add(win) != null && KeepFolders.Add(P("Steam")) != null && KeepFolders.Add(P("nothere")) != null && KeepFolders.All.Count == 0);
            Check("건드리지 않을 폴더: 넣기", KeepFolders.Add(P("UnityHome")) == null && KeepFolders.All.Count == 1);
            int kept = fake.Add(P(@"UnityHome\2021.3.1f1\Editor\Unity.exe"), 2); Guard.Refresh(); Guard.KillAll(true);
            Check("건드리지 않을 폴더: 안의 프로그램은 끄지 않고, 폴더도 품은 폴더도 지우지 않음", fake.Alive(kept) && !Targets.SafeToDelete(P(@"UnityHome\2021.3.1f1")) && !Targets.SafeToDelete(P("UnityHome")));
            KeepFolders.Remove(P("UnityHome")); Check("건드리지 않을 폴더: 빼기", KeepFolders.All.Count == 0);

            // 절대 끄지 않는 것
            Check("안전: Windows 것 · 원격 접속 · NoVRC 자신은 어떤 이름 · 폴더여도 끄지 않음", Procs.Never(5555, "VRChat", Path.Combine(win, @"System32\VRChat.exe")) && Procs.Never(5555, "AnyDesk", @"C:\X\AnyDesk.exe") && Procs.Never(5555, "sshd", null) && Procs.Never(5555, "x", Kit.ExePath) && !Procs.Never(5555, "VRChat", @"C:\X\VRChat.exe"));
            fake.Clear();

            // 관리자 권한으로 남의 명령을 실행하지 않음
            var hk = new Uninstaller { Machine = false }; var hm = new Uninstaller { Machine = true };
            Check("권한: 관리자일 때 사용자 목록의 명령 · 바꿔치기할 수 있는 파일은 실행하지 않음", !Apps.Trusted(hk, "x", true, p => true) && !Apps.Trusted(hm, "x", true, p => false) && Apps.Trusted(hm, "x", true, p => true) && Apps.Trusted(hk, "x", false, p => false));
            Check("권한: 제거 항목과 다른 제품 번호의 MSI 는 지우지 않음", Apps.QuietCommand(new Uninstaller { Key = @"HKCU\..\VRCX", Command = "MsiExec.exe /X{12345678-1234-1234-1234-123456789ABC}" }, true) == null && Apps.QuietCommand(new Uninstaller { Key = @"HKLM\..\{12345678-1234-1234-1234-123456789ABC}", Command = "MsiExec.exe /X{12345678-1234-1234-1234-123456789ABC}" }, true) != null);

            // 먼저 있던 프로그램
            Kit.Set("apps.before", "?"); var all = Apps.DetectAll(); Apps.NoteThere(all);
            Check("먼저 있던 프로그램: 처음 켰을 때 있던 것만 기억", Apps.WasThere(Apps.Get("slimevr")) && Apps.WasThere(Apps.Get("steamvr")) && !Apps.WasThere(vrcx));
            Guard.Refresh(); Guard.Sweep(false);
            Check("먼저 있던 프로그램: 저절로 지우지 않음", Directory.Exists(P(@"PF\SlimeVR Server")) && Directory.Exists(P(@"Lib2\steamapps\common\SteamVR")));
            Apps.NoteThere(all.Where(x => x.App.Id != "steamvr").ToList());
            Check("먼저 있던 프로그램: 사라졌다 다시 설치되면 새것으로 봄", !Apps.WasThere(Apps.Get("steamvr")) && Apps.WasThere(Apps.Get("slimevr")));
            Kit.Set("apps.before", null); Guard.ForgetAsked();
            foreach (var d in new[] { "UnityHome", "AllGames", "Solo", "Shared", "PF2", @"AppData\UnityHub" }) try { Directory.Delete(P(d), true); } catch { }
        }

        /// <summary>다짐 · 날짜 · 시간대 · 친구 코드</summary>
        static void More(Action<string, bool> Check)
        {
            var t0 = new DateTime(2027, 1, 2, 20, 0, 0); var now = t0; Urge.Now = () => now;
            try
            {
                Urge.Tasks = new List<string> { "걷기", " 걷기 ", "물\n마시기", "", new string('가', 90) };
                Check("대신 할 일: 겹친 것 · 빈 것 빼고 길이 자름", Urge.Tasks.Count == 3 && Urge.Tasks.All(x => x.Length <= 60));
                Urge.Begin(); var first = Urge.Task; Urge.Another();
                Check("흔들릴 때 10분: 시작 · 할 일 하나 · 다른 일로 바꾸기", Urge.State == Urge.Step.Waiting && Urge.Left == 600 && first.Length > 0 && Urge.Task != first);
                Urge.Answer(true); Check("흔들릴 때 10분: 끝나기 전에는 답할 수 없음", Urge.Count == 0 && Urge.State == Urge.Step.Waiting);
                now = t0.AddMinutes(10); Check("흔들릴 때 10분: 10분 뒤 끝남", Urge.State == Urge.Step.Done && Urge.Left == 0);
                Urge.Answer(false); Check("흔들릴 때 10분: '한 번 더' 는 다시 10분", Urge.State == Urge.Step.Waiting && Urge.Left == 600 && Urge.Count == 1 && Urge.Passed == 0);
                now = now.AddMinutes(11); Urge.Answer(true); Check("흔들릴 때 10분: 넘긴 횟수", Urge.State == Urge.Step.None && Urge.Count == 2 && Urge.Passed == 1);
                Urge.First = true; Check("잠시 허용 전 10분: 막 넘겼으면 한 시간 동안 됨", Urge.MayPause); now = now.AddHours(2); Check("잠시 허용 전 10분: 그 뒤에는 다시 10분부터", !Urge.MayPause);
                Urge.Begin(); Check("잠시 허용 전 10분: 기다리는 동안은 안 됨", !Urge.MayPause); now = now.AddMinutes(10); Check("잠시 허용 전 10분: 10분을 채우면 됨", Urge.MayPause);
                now = now.AddHours(7); Check("흔들릴 때 10분: 오래 답이 없으면 없던 일로", Urge.State == Urge.Step.None); Urge.Begin(); now = now.AddDays(-3); Check("흔들릴 때 10분: 시계를 뒤로 돌리면 없던 일로", Urge.State == Urge.Step.None);
                Urge.First = false; Urge.Note = "  한\t마디 "; Check("한마디: 보이지 않는 글자를 빼고 저장", Urge.Note == "한마디");
            }
            finally { Urge.Now = () => DateTime.Now; }

            Days.Day D(int ago, int tries = 0, int min = 0) => new Days.Day { Date = t0.Date.AddDays(-ago), Tries = tries, Minutes = min };
            var l = new List<Days.Day> { D(9), D(8), D(7), D(6, 0, 30), D(5), D(4, 3), D(2), D(1), D(0, 1) };
            Check("참은 날: 한 날과 기록 없는 날에서 끊김 · 막은 시도는 이어짐", Days.Streak(l, t0.Date).Equals((3, 3)) && Days.Streak(l.Take(6), t0.Date).now == 0 && Days.Streak(new List<Days.Day>(), t0.Date).Equals((0, 0)));
            var back = Days.Parse(Days.Format(l)); Check("참은 날: 저장 · 읽기 · 망가진 줄 무시", back.Count == l.Count && back[t0.Date.AddDays(-6)].Minutes == 30 && Days.Parse("x\n20270102\t-5\t99999\n2027\t1\n\0\0").Count == 1 && Days.Parse("20270102\t-5\t99999").Values.First().Minutes == 1440);
            Check("참은 날: 400일까지만", Days.Parse(Days.Format(Enumerable.Range(0, 900).Select(i => D(i)))).Count == 400);

            Activity.Entry E(DateTime at, string text = "VRChat 을 껐습니다", string kind = "kill") => new Activity.Entry { At = at, Kind = kind, Text = text };
            var fri = new DateTime(2026, 12, 25, 22, 0, 0);
            var log = new List<Activity.Entry> { E(fri), E(fri.AddMinutes(9)), E(fri.AddDays(-7)), E(fri.AddDays(2)), E(fri.AddDays(3)), E(fri, "SteamVR 을(를) 껐습니다"), E(fri.AddDays(-90)), E(fri, "x", "pause") };
            var m = RiskyHours.Of(log, t0);
            Check("자주 흔들리는 시간: VRChat 시도만 · 60일 안 · 금요일 21~24시", m.Total == 5 && m.Day == 4 && m.Slot == 7 && m.Top == 3 && RiskyHours.Of(log.Take(4), t0).Day == -1);
            Check("자주 흔들리는 시간: 30분 전에만 알림", RiskyHours.Due(m, new DateTime(2027, 1, 1, 20, 35, 0)) && !RiskyHours.Due(m, new DateTime(2027, 1, 1, 20, 20, 0)) && !RiskyHours.Due(m, new DateTime(2027, 1, 1, 21, 5, 0)) && !RiskyHours.Due(m, new DateTime(2027, 1, 2, 20, 35, 0)));

            // RFC 6238 부록 B (SHA-1, 8자리) · RFC 4648
            var k = Encoding.ASCII.GetBytes("12345678901234567890");
            Check("친구 코드: RFC 6238 시험 값", new[] { (59L, "94287082"), (1111111109L, "07081804"), (1234567890L, "89005924"), (2000000000L, "69279037"), (20000000000L, "65353130") }.All(x => Friend.Code(k, x.Item1 / 30, 8) == x.Item2));
            Check("친구 코드: 열쇠 글자 (base32)", Friend.Base32(k) == "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ" && Friend.Base32(Encoding.ASCII.GetBytes("foob")) == "MZXW6YQ" && Friend.Base32(Friend.NewKey()).Length == 32);
            Check("친구 코드: 앞뒤 30초만 · 한 번 쓴 코드는 다시 못 씀", Friend.Match(k, Friend.Code(k, 100), 101, 0) == 100 && Friend.Match(k, Friend.Code(k, 99), 101, 0) < 0 && Friend.Match(k, Friend.Code(k, 100), 101, 100) < 0 && Friend.Match(k, "12 34", 101, 0) < 0 && Friend.Match(k, null, 101, 0) < 0);
            var u = new DateTime(2027, 1, 2, 11, 0, 0, DateTimeKind.Utc); Friend.Utc = () => u;
            try
            {
                Kit.Set("lab.friend.key", Convert.ToBase64String(k)); Kit.Set("lab.friend", true); var good = Friend.Code(k, Friend.StepOf(u));
                Check("친구 코드: 맞는 코드로 한 번만 풀림", Friend.On && Friend.Try(good) == null && Friend.Try(good) != null);
                for (int i = 0; i < 4; i++) Friend.Try("000000"); u = u.AddMinutes(1);
                Check("친구 코드: 5번 틀리면 10분 쉼", Friend.Try(Friend.Code(k, Friend.StepOf(u))) != null); u = u.AddMinutes(11); Check("친구 코드: 쉰 뒤에는 다시 됨", Friend.Try(Friend.Code(k, Friend.StepOf(u))) == null);
                Kit.Set("lab.friend.key", "%%%"); Check("친구 코드: 열쇠가 망가지면 꺼진 것으로 (영영 잠기지 않게)", !Friend.On);
            }
            finally { Friend.Off(); Friend.Utc = () => DateTime.UtcNow; }

            var f = Path.Combine(Kit.DataDir, "safe-test.txt");
            Safe.Write(f, "하나"); Safe.Write(f, "둘"); bool held; using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) { try { Safe.Write(f, "셋"); held = false; } catch { held = true; } }
            Check("파일 바꿔 쓰기: 못 바꾸면 옛 내용 그대로 · 찌꺼기 없음", held && File.ReadAllText(f) == "둘" && Directory.GetFiles(Kit.DataDir, "safe-test*.tmp").Length == 0); File.Delete(f);
        }
    }
}
