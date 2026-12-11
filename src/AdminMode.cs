using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using NowKit;

namespace NoVRC
{
    /// <summary>
    /// 관리자 모드: 로그인할 때 작업 스케줄러(가장 높은 권한)로 NoVRC 를 켠다.
    /// 그래야 서비스로 도는 VR 프로그램(Meta · Virtual Desktop 등)을 멈추고 '사용 안 함'으로 둘 수 있고,
    /// 모든 사용자용으로 설치된 프로그램을 창 없이 지울 수 있다. (서비스 · 드라이버는 설치하지 않음)
    /// 작업 이름은 'NoVRC' — 설치 프로그램이 NoVRC 를 지울 때 이 작업도 지운다 (setup.ini startup=NoVRC).
    /// </summary>
    public static class AdminMode
    {
        const string TaskName = "NoVRC";

        public static bool On => Run("schtasks.exe", "/Query /TN \"" + TaskName + "\"") == 0;

        /// <summary>작업 만들기 (관리자 권한으로 실행되어야 함). 3일 제한 · 배터리 제한 없이</summary>
        public static bool Create()
        {
            var user = Environment.UserDomainName + "\\" + Environment.UserName;
            var xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n" +
"<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\n" +
"  <RegistrationInfo><Description>NoVRC — VRChat 차단 (관리자 모드)</Description></RegistrationInfo>\n" +
"  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(user) + "</UserId></LogonTrigger></Triggers>\n" +
"  <Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\n" +
"  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
"<AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>" +
"<AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>\n" +
"  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(Kit.ExePath) + "</Command><Arguments>--tray</Arguments></Exec></Actions>\n" +
"</Task>\n";
            var f = Path.Combine(Path.GetTempPath(), "NoVRC-task.xml");
            try
            {
                File.WriteAllText(f, xml, System.Text.Encoding.Unicode);
                return Run("schtasks.exe", "/Create /TN \"" + TaskName + "\" /XML \"" + f + "\" /F") == 0;
            }
            finally { try { File.Delete(f); } catch { } }
        }

        public static bool Delete() => Run("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F") == 0 || !On;

        /// <summary>작업으로 지금 바로 (관리자 권한으로) 켜기 — 지금 창이 닫힌 뒤에</summary>
        public static void StartSoon() =>
            Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & schtasks /Run /TN \"" + TaskName + "\" >nul") { CreateNoWindow = true, UseShellExecute = false });

        static int Run(string exe, string args)
        {
            try { var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(20000); return p.ExitCode; }
            catch { return -1; }
        }
    }
}
