using System;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace NoVRC
{
    /// <summary>
    /// 로그인할 때 켜기 · 관리자 모드. 실제 일은 공용 AutoStart 가 한다:
    /// 관리자 작업은 일반 프로그램이 바꿀 수 없는 폴더의 파일만 실행한다 (예전에는 사용자 폴더의 NoVRC.exe 를 그대로 실행해, 바꿔치기하면 관리자 권한을 얻을 수 있었음).
    /// 관리자 모드라야 서비스로 도는 VR 프로그램(Meta · Virtual Desktop 등)을 멈출 수 있다. 서비스 · 드라이버는 설치하지 않는다.
    /// </summary>
    public static class AdminMode
    {
        public static AutoStartSpec Spec => new AutoStartSpec
        {
            Modes = new[] { "normal", "admin-quiet" }, OldTasks = new[] { "NoVRC" }, OldTask = "admin-quiet", OldRun = a => "normal",
            Removed = () => Apps.RestoreServices(),
        };
        static AutoState Now { get { try { return AutoStart.Read(); } catch (Exception ex) { Kit.Log("자동 실행 읽기 실패: " + ex.Message); return new AutoState(); } } }
        public static bool On => Now.Task;
        public static bool AutoRun { get { var s = Now; return s.Mode == "normal" && !s.Paused; } }

        /// <summary>로그인하면 일반 권한으로 켜기 · 끄기 (관리자 확인 없음). 관리자 작업이 있으면 그대로 둔다</summary>
        public static void SetAutoRun(bool on)
        {
            if (On) return;
            int c = AutoStart.Set(on ? "normal" : "off", 0, false, false, false, out var err);
            if (c != AutoStart.Ok) Kit.Log("자동 실행 설정 실패: " + err);
        }
        /// <summary>켜질 때: 설치 프로그램이 창을 여는 모양으로 적어 두었으면 알림 영역으로 바꿈 (로그인할 때 창이 뜨지 않게)</summary>
        public static void Tidy() { var s = Now; if (s.Mode == "normal" && s.Window && !s.Paused && s.Problem == null) SetAutoRun(true); }

        /// <summary>바뀌었으면 null, 아니면 까닭. 빈 글 = 사용자가 그만둠</summary>
        public static string Change(IWin32Window o, bool on)
        {
            if (!on) { int z = AutoStart.Set("normal", 0, false, false, false, out var e0); return z == AutoStart.Ok ? null : e0; }
            int c = AutoStart.Set("admin-quiet", 0, false, false, false, out var err);
            if (c == AutoStart.NeedCopy)
            {
                if (!Dialogs.Confirm(o, "지금 NoVRC 가 있는 폴더는 다른 프로그램도 파일을 바꿀 수 있어서, 관리자 권한으로 바로 켜면 위험합니다.\n관리자만 바꿀 수 있는 폴더에 복사본을 만들어 그것을 켤까요? NoVRC 를 업데이트하면 복사본도 함께 바뀝니다.", "복사본 만들기", "취소")) return "";
                c = AutoStart.Set("admin-quiet", 0, false, false, true, out err);
            }
            return c == AutoStart.Ok ? null : err ?? "";
        }
    }
}
