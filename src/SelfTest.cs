using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NowKit;

namespace NoVRC
{
    /// <summary>novrc selftest — 임시 폴더 · 임시 레지스트리(HKCU\Software\NoVRC-selftest)에 가짜 VRChat 을 만들어 시험. 실제 VRChat 은 건드리지 않음</summary>
    static class SelfTest
    {
        public static int Run()
        {
            var root = Path.Combine(Path.GetTempPath(), "NoVRC-selftest-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Environment.SetEnvironmentVariable("NOVRC_TESTROOT", root);
            int fail = 0;
            void Check(string name, bool ok) { Cli.Out((ok ? "PASS " : "FAIL ") + name); if (!ok) fail++; }
            string P(string rel) => Path.Combine(root, rel);
            void F(string rel) { var p = P(rel); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, "x"); }
            var procs = new List<Process>();
            double kills0 = Kit.GetNum("stat.kills", 0), dels0 = Kit.GetNum("stat.deletes", 0);
            var keep = new[] { "hist.install", "hist.run", "hist.minutes", "hist.installFrom", "hist.runFrom" }.ToDictionary(k => k, Kit.GetRaw);
            foreach (var k in keep.Keys) Kit.Set(k, null);
            try
            {
                // ── 가짜 설치 ──
                F(@"Steam\steamapps\common\VRChat\VRChat_Data\a.bin");
                F(@"Steam\steamapps\appmanifest_438100.acf");
                F(@"Steam\steamapps\common\OtherGame\game.exe");
                F(@"Steam\steamapps\appmanifest_730.acf");
                Directory.CreateDirectory(P("Lib2"));
                File.WriteAllText(P(@"Steam\steamapps\libraryfolders.vdf"), "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + P("Steam").Replace(@"\", @"\\") + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + P("Lib2").Replace(@"\", @"\\") + "\"\n\t}\n}\n");
                F(@"Lib2\steamapps\downloading\438100\chunk");
                F(@"Lib2\steamapps\shadercache\438100\s");
                F(@"Steam\userdata\123\438100\remote\cfg");
                F(@"Steam\userdata\123\730\remote\cfg");
                F(@"Oculus\Software\vrchat-vrchat\VRChat.exe");
                F(@"Oculus\Software\other-game\Other.exe");
                F(@"Custom\VRChatX\VRChat.exe");
                F(@"Profile\AppData\LocalLow\VRChat\VRChat\Cache-WindowsPlayer\c");
                F(@"Temp\VRChat\t");
                F(@"Desktop\VRChat.url"); F(@"Desktop\Other.url");
                F(@"Pictures\VRChat\2026-12\p.png");
                F(@"LocalAppData\VRChatCreatorCompanion\settings.json");
                F(@"LocalAppData\Programs\VCCx\CreatorCompanion.exe");
                string R(string p) => Targets.RegRoot(p);
                Reg.SetForTest(R(@"HKCU\Software\VRChat\VRChat"), "x", "1");
                Reg.SetForTest(R(@"HKCU\Software\Classes\VRChat\shell\open\command"), null, "\"" + P(@"Custom\VRChatX\launch.exe") + "\" \"%1\"");
                Reg.SetForTest(R(@"HKLM\SOFTWARE\Classes\VRChat"), null, "URL:VRChat");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VCC"), "DisplayName", "VRChat Creator Companion");
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VCC"), "InstallLocation", P(@"LocalAppData\Programs\VCCx"));
                Reg.SetForTest(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Other"), "DisplayName", "Other App");
                Reg.SetForTest(R(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 438100"), "DisplayName", "VRChat");
                F(@"Desktop\VRChat Creator Companion.lnk");
                Reg.SetForTest(R(@"HKCU\Software\Other"), "x", "1");

                // ── 마지막 설치 · 실행 ──
                F(@"Steam\userdata\123\config\localconfig.vdf");
                File.WriteAllText(P(@"Steam\userdata\123\config\localconfig.vdf"), "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n\t\t\t\t\t\"730\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1799999999\"\n\t\t\t\t\t}\n\t\t\t\t\t\"438100\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"cloud\"\n\t\t\t\t\t\t{\n\t\t\t\t\t\t\t\"last_sync_state\"\t\t\"synchronized\"\n\t\t\t\t\t\t}\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1765000000\"\n\t\t\t\t\t\t\"Playtime\"\t\t\"125\"\n\t\t\t\t\t}\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n");
                F(@"Profile\AppData\LocalLow\VRChat\VRChat\output_log_2026-12-01_10-00-00.txt");
                var logT = DateTime.Now.AddHours(-1);
                File.SetLastWriteTime(P(@"Profile\AppData\LocalLow\VRChat\VRChat\output_log_2026-12-01_10-00-00.txt"), logT);
                var instT = new DateTime(2026, 12, 1, 9, 0, 0);
                Directory.SetCreationTime(P(@"Steam\steamapps\common\VRChat"), instT);
                foreach (var d in new[] { @"Oculus\Software\vrchat-vrchat", @"Custom\VRChatX" }) Directory.SetCreationTime(P(d), instT.AddHours(-1));
                File.SetCreationTime(P(@"Steam\steamapps\appmanifest_438100.acf"), instT);
                var h1 = History.Read();
                Check("마지막 실행 = 로그 시각 (Steam LastPlayed 보다 최근) · 다른 게임 LastPlayed 무시 · 플레이 125분", h1.Run != null && Math.Abs((h1.Run.Value - logT).TotalSeconds) < 2 && h1.PlayMinutes == 125 && History.SteamApp(File.ReadAllText(P(@"Steam\userdata\123\config\localconfig.vdf")), "438100").played == 1765000000);
                Check("마지막 설치 = 설치 폴더 · 기록이 만들어진 시각", h1.Install != null && Math.Abs((h1.Install.Value - instT).TotalSeconds) < 2);

                // ── 찾기 ──
                var libs = Targets.SteamLibraries();
                Check("Steam 라이브러리 2곳 (libraryfolders.vdf)", libs.Count == 2);
                var game = Targets.Game();
                Check("게임 대상: Steam 폴더 · 설치 기록 · 받는 중 · 셰이더 · Meta · vrchat:// 폴더", game.Count == 6 && game.Any(x => x.Path.EndsWith(@"common\VRChat")) && game.Any(x => x.Path.EndsWith("vrchat-vrchat")) && game.Any(x => x.Path.EndsWith("VRChatX")));
                Check("다른 게임은 대상 아님", !game.Any(x => x.Path.Contains("OtherGame") || x.Path.Contains("other-game") || x.Path.Contains("_730")));
                var all = Targets.All(false);
                Check("완전 삭제 대상에 사진 없음 (기본)", !all.Any(x => x.Kind == Kind.Photos));
                Check("완전 삭제: 기록 · 레지스트리 · 연결 · 도구 · 바로 가기 · userdata 포함", all.Any(x => x.Path.EndsWith(@"LocalLow\VRChat")) && all.Any(x => x.IsReg && x.Path.EndsWith(@"Software\VRChat")) && all.Any(x => x.Path.EndsWith(@"Classes\VRChat")) && all.Any(x => x.Path.EndsWith("VCCx")) && all.Any(x => x.Path.EndsWith("VRChat.url")) && all.Any(x => x.Path.EndsWith(@"123\438100")));
                var noTools = Targets.All(false, false);
                Check("제작 도구 끔: VCC 데이터 · 바로 가기 · 제거 항목 제외, Steam 제거 항목은 게임 쪽으로 포함", !noTools.Any(x => x.Kind == Kind.Tools || x.Path.Contains("Creator Companion") || x.Path.EndsWith("VCC")) && noTools.Any(x => x.IsReg && x.Path.EndsWith("Steam App 438100") && x.Kind == Kind.Data));
                Check("다른 앱 · 바로 가기 · 설정은 대상 아님", !all.Any(x => x.Path.Contains("Other") || x.Path.EndsWith(@"\730")));
                Check("보호 폴더는 지우지 않음 (드라이브 · steamapps\\common · 시험 루트)", !Targets.SafeToDelete(@"C:\") && !Targets.SafeToDelete(P(@"Steam\steamapps\common")) && !Targets.SafeToDelete(root) && !Targets.SafeToDelete(P("Steam")) && Targets.SafeToDelete(P(@"Steam\steamapps\common\VRChat")));

                // ── 끄기: VRChat.exe 와 VRChat 폴더 안의 launch.exe 만, 다른 곳의 launch.exe 는 그대로 ──
                var ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
                Process Spawn(string rel) { var p = P(rel); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.Copy(ping, p, true); var pr = Process.Start(new ProcessStartInfo(p, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false }); procs.Add(pr); return pr; }
                var v = Spawn(@"Steam\steamapps\common\VRChat\VRChat.exe");
                var l1 = Spawn(@"Steam\steamapps\common\VRChat\launch.exe");
                var l2 = Spawn(@"Steam\steamapps\common\OtherGame\launch.exe");
                System.Threading.Thread.Sleep(500);
                var run = Guard.Running(false);
                Check("실행 중 찾기: VRChat · VRChat 폴더의 launch", run.Any(x => x.Pid == v.Id) && run.Any(x => x.Pid == l1.Id) && !run.Any(x => x.Pid == l2.Id));
                int k = Guard.KillAll(false);
                System.Threading.Thread.Sleep(300);
                Check("끄기: 2개 끄고 다른 게임의 launch 는 살아 있음", k >= 2 && v.HasExited && l1.HasExited && !l2.HasExited);

                // ── 가드의 설치 감시 (게임만) ──
                var sw = Guard.Sweep();
                Check("설치 감시: 게임 6곳 지움", sw.Removed == 6 && sw.Failed.Count == 0 && Targets.Game().Count == 0);
                Check("설치 감시: 다른 게임 · 기록은 남음", File.Exists(P(@"Steam\steamapps\common\OtherGame\game.exe")) && File.Exists(P(@"Steam\steamapps\appmanifest_730.acf")) && Directory.Exists(P(@"Profile\AppData\LocalLow\VRChat")));

                // ── 완전 삭제 ──
                var r = Targets.Remove(Targets.All(false));
                Check("완전 삭제: 실패 없음", r.Failed.Count == 0 && r.Removed > 0);
                Check("완전 삭제 뒤 남은 VRChat 흔적 없음 (사진 제외)", Targets.All(false).Count == 0);
                Check("사진은 남음 (선택 안 함)", File.Exists(P(@"Pictures\VRChat\2026-12\p.png")));
                Check("다른 것은 남음 (다른 앱 레지스트리 · 바로 가기 · userdata\\730 · Meta 다른 게임)", Reg.Exists(R(@"HKCU\Software\Other")) && Reg.Exists(R(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Other")) && File.Exists(P(@"Desktop\Other.url")) && Directory.Exists(P(@"Steam\userdata\123\730")) && File.Exists(P(@"Oculus\Software\other-game\Other.exe")));
                var r2 = Targets.Remove(Targets.All(true));
                Check("사진 포함 완전 삭제", r2.Removed == 1 && !Directory.Exists(P(@"Pictures\VRChat")));
                var h2 = History.Read();
                Check("다 지운 뒤에도 마지막 설치 · 실행 시각이 남음 (끈 시각이 실행으로)", h2.Install != null && Math.Abs((h2.Install.Value - instT).TotalSeconds) < 2 && h2.Run != null && h2.Run.Value > logT && h2.PlayMinutes == 125);
            }
            catch (Exception ex) { Cli.Err("ERROR " + ex); fail++; }
            finally
            {
                foreach (var p in procs) try { if (!p.HasExited) p.Kill(); p.WaitForExit(2000); } catch { }
                Kit.Set("stat.kills", kills0); Kit.Set("stat.deletes", dels0);
                foreach (var kv in keep) Kit.Set(kv.Key, kv.Value);
                try { Reg.DeleteTree(@"HKCU\Software\NoVRC-selftest"); } catch { }
                try { Directory.Delete(root, true); } catch (Exception ex) { Cli.Err("정리 실패: " + ex.Message); }
            }
            Cli.Out(fail == 0 ? "ALL PASS" : fail + " FAIL");
            return fail == 0 ? 0 : 1;
        }
    }
}
