# 변경 기록


## 1.8.1

새 앱 아이콘을 적용했습니다. 기기별 표시와 설치 동작은 추가 확인이 필요합니다.

---

Updated app artwork. Installation and device-specific behavior need further verification.

## 1.8.0 (2027-01-02) — 다짐 · Resolve
- **다짐** (새 화면): 막는 것 말고 참는 것을 돕습니다. 모두 이 PC 안에만 남습니다
  - **흔들릴 때 10분**: 하고 싶은 마음이 지나갈 때까지 10분을 세고, 그동안 할 일을 하나 골라 드립니다. 끝나면 지나갔는지 묻습니다. 켜 두면 '잠시 허용' 은 10분을 먼저 보낸 뒤에만 할 수 있습니다. 알림 영역 아이콘에서도 시작합니다
  - **참은 날**: 날마다 참았는지, 시도를 막았는지, 했는지 달력으로 보고 며칠째 이어 왔는지 셉니다
  - **자주 흔들리는 시간**: 막은 시도가 어느 요일 몇 시에 많은지 보여 드리고, 원하면 30분 전에 알려 드립니다
  - **대신 할 일 · 나에게 한마디 · 목표**: 내 목록과 글, 목표 날수를 적어 둡니다. 한마디는 VRChat 을 막을 때 함께 나옵니다
- **건드리지 않을 폴더** (설정): 다른 일에 쓰는 Unity 에디터나 작업 폴더를 넣어 두면 끄지도 지우지도 않습니다
- 실험실 **친구 코드** (기본 꺼짐): 막기를 풀려면 친구의 인증 앱에 뜨는 6자리가 필요합니다. 인터넷도 계정도 쓰지 않습니다. 설정 파일을 직접 고치는 것까지는 막지 못합니다
- 명령줄: `novrc urge` · `novrc days` · `novrc keep` · `novrc autostart`

더 안전하게
- 오래 열려 있던 Unity 에디터는 강제로 끄지 않습니다. 저장할 수 있게 닫기를 부탁합니다. 막는 동안 새로 켠 것은 예전처럼 바로 끕니다
- Unity 프로젝트가 든 폴더, 다른 프로그램과 함께 쓰는 폴더, Windows 와 사용자 폴더는 어떤 경우에도 지우지 않습니다. 예전에는 Unity 설치 위치를 바꿨거나 제거 목록에 잘못된 위치가 적혀 있으면 그 폴더를 통째로 지울 수 있었습니다
- 새로 설치한 NoVRC 를 처음 켰을 때 이미 있던 VR · 애드온 · 제작 도구는 저절로 지우지 않습니다. 켜지는 것만 막고, 지우기는 직접 누를 때만 합니다
- 관리자 모드는 관리자만 바꿀 수 있는 폴더의 NoVRC 를 켭니다. 예전 방식이면 로그인할 때 저절로 바뀌거나 창 위에 '고치기' 가 나옵니다
- 관리자 권한일 때 다른 프로그램이 바꿀 수 있는 제거 프로그램은 실행하지 않습니다
- 원격 접속 프로그램과 Windows 자신의 프로그램은 끄지 않습니다
- 디스크가 꽉 찼을 때도 hosts 파일과 기록이 잘리지 않습니다

---
- **Resolve** (new page) helps you hold out, beyond blocking. Everything stays on this PC
  - **10 minutes when tempted**: counts 10 minutes until the urge passes and picks something else to do. At the end it asks whether it passed. If you like, VRChat can be allowed for a while only after waiting the 10 minutes. You can also start it from the notification area
  - **Days you held out**: a calendar of days held out, attempts blocked and days played, with your days in a row
  - **When you are tempted most**: shows on which weekday and hour attempts were blocked, and reminds you 30 minutes before if you want
  - **Instead of VRChat, a note to myself, a goal**: your own list, words and number of days. The note also shows when VRChat is blocked
- **Folders to leave alone** (Settings): a Unity editor or work folder you use for other things is neither closed nor removed
- Labs: **Friend code** (off by default). Weakening the block needs the 6 digits from a friend's authenticator app. No internet or account. It cannot stop you from editing the settings file
- Command line: `novrc urge`, `novrc days`, `novrc keep`, `novrc autostart`

Safer
- A Unity editor that has been open for a while is no longer forced to close. It is asked to close so you can save. One started while blocking is on is still closed right away
- Folders with a Unity project, folders shared with other programs, and Windows or user folders are never removed. Before, a changed Unity install location or a wrong location in the list of installed apps could remove the whole folder
- VR programs, add-ons and creator tools that were already there when you first start a newly installed NoVRC are not removed automatically. They are only kept from starting, and removed when you choose to
- Administrator mode starts a copy of NoVRC in a folder only administrators can change. The old way is replaced at sign-in, or a Fix button appears at the top of the window
- As administrator, NoVRC does not run uninstallers other programs can change
- Remote access programs and Windows' own programs are never closed
- A full disk no longer cuts off the hosts file or the records

## 1.7.1 (2026-12-25) — 창 크기와 업데이트 고침 · Window size and update fixes
- NoVRC 창이 최대화 · 최소화했다가 돌아올 때마다 길어져 아래쪽이 화면 밖으로 나가던 문제를 고쳤습니다
- 앱 안에서 업데이트하면 지금 쓰는 NoVRC 가 그 자리에서 바뀝니다. 모든 사용자용으로 폴더를 직접 골라 설치했을 때 사용자 폴더에 하나 더 깔리고 쓰던 것은 옛 버전으로 남던 문제를 고쳤습니다

---
- The NoVRC window no longer grows each time it returns from maximised or minimised, which pushed its lower part off the screen
- Updating from inside the app now replaces the NoVRC you use. If it was installed for all users in a folder of your choice, a second copy went into your user folder and the one in use stayed old

## 1.7.0 (2026-12-25) — 새 아이콘과 색 · New icon and colour
- 새 아이콘과 새 시작 애니메이션, 새 포인트 색. 이름과 설정은 그대로입니다
- **업데이트한 뒤 다시 켜기** (설정): 끄면 새 버전으로 바꾸기만 하고 앱을 다시 열지 않습니다

---
- New icon, new startup animation and a new accent colour. The name and your settings stay as they are
- **Reopen after updating** (Settings): when off, it only installs the new version and does not open the app again

## 1.6.0 (2026-12-22) — 부팅 애니메이션 · Startup animation
- **앱을 켤 때 짧은 부팅 애니메이션**: 헤드셋이 나타나고 빗금이 그어집니다. 이어서 로고 자리에서 원이 열리며 바로 앱 화면이 나옵니다 (약 1.5초)
- **끄기**: 설정 › 화면 의 부팅 애니메이션 항목. 클릭하거나 키를 누르면 그때만 건너뜁니다. Windows 의 애니메이션 효과를 꺼 두었으면 나오지 않습니다

---
- **A short startup animation**: the headset appears and is crossed out, then a circle opens from the logo onto the app (about 1.5 s)
- **Turn it off** with the startup animation switch in Settings › Display. Click or press a key to skip it once. It does not play when animation effects are off in Windows

## 1.5.0 (2026-12-22) — 앱 안에서 업데이트 · In-app updates
- **NoVRC 업데이트 창**: 새 버전 확인 → 달라진 점 → 받기 → 설치 → 다시 열기까지 브라우저를 열지 않고 앱 안에서 끝납니다. NoVRC 에 맞는 안내가 나오고, '끝낼 때 설치' 와 '이 버전 건너뛰기' 를 고를 수 있습니다
- 설치 권한 요청을 취소하면 앱을 끄지 않고 지금 버전을 그대로 씁니다

---
- **NoVRC update window**: check, read what changed, download, install and reopen without leaving the app or opening a browser. It shows guidance written for NoVRC, plus "Install on exit" and "Skip this version"
- Cancelling the administrator prompt now leaves the app running on the current version

## 1.4.1 (2026-12-22) — 깜빡임 · 끊김 고침 · Flicker fixes
- **페이지를 바꿀 때 깜빡이던 것 고침**: 예전에는 덜 그려진 화면이 최대 0.1초 동안 조각조각 보였습니다. 이제 다 그린 뒤 한 번에 바뀝니다
- **창이 사라졌다 나타나지 않음**: 테마 · 언어 · 모니터 배율이 바뀔 때 새 창을 다 그린 뒤 바꿔 끼웁니다. 알림 영역에 있거나 최소화한 창은 저절로 튀어나오지 않고, 다른 프로그램(게임)을 쓰는 중이면 포커스를 가져오지 않으며, 최대화한 창은 그대로 최대화됩니다
- 게임 전체 화면 전환처럼 배율이 잠깐 바뀔 때 여러 번 다시 그리지 않음 · 같은 페이지를 다시 그려도 보던 자리 유지
- **5초마다 상태 화면을 통째로 다시 만들던 것 고침**: 내용이 바뀌었을 때만 다시 그립니다
- **알림 영역 아이콘이 없어졌다 생기지 않음**: 탐색기가 다시 시작되거나 화면 배율이 바뀌어도 아이콘을 다시 넣고 (관리자 권한으로 켠 경우 포함), 끝낼 때 남는 유령 아이콘을 지웁니다
- 알림 영역으로 시작할 때 창이 한순간 번쩍이던 것 고침

---
- **No more flicker when switching pages**: half-drawn pages used to show for up to 0.1 s; the new page now appears all at once
- **The window no longer vanishes and comes back** when the theme, language or monitor scale changes. Hidden or minimized windows stay put, focus is not taken from the app or game you are using, and maximized windows stay maximized
- Brief scale changes (a game going full screen) no longer redraw the window several times; refreshing a page keeps your scroll position
- **The status page is no longer rebuilt every 5 seconds**; it is redrawn only when something changed
- **The notification area icon stays**: it is put back when Explorer restarts or the scale changes (also when running as administrator), and no ghost icon is left after exit
- No window flash when starting in the notification area

## 1.4.0 (2026-12-18) — 처음 설정 마법사 · Setup wizard
- 처음 설정 마법사: 새로 설치해 처음 켜면 6단계로 고릅니다 — ① 모양 (테마 자동 · 심플 라이트 · 심플 다크, 언어 자동 · 한국어 · English) → ② 시작 (로그인 때 알림 영역에서 시작 · 조용한 모드 · 관리자 모드, 관리자 모드는 그때 권한 요청) → ③ 막기 (가드 · 설치되면 지우기 · 알림 · VR · 애드온 · 제작 도구 묶음) → ④ 보호 (잠금 비밀번호) → ⑤ 실험실 (실험 기능 4개 + 시스템 차단 3개, 켤 때 원래의 경고 · 확인 · 관리자 권한을 그대로 거침) → ⑥ 끝 (지금 설정 요약)
  - 고르는 즉시 적용, 아무것도 안 고르면 지금 기본값 그대로. 막기를 약하게 하는 선택은 설정 화면처럼 확인 · 잠금 비밀번호 · 잠금 기간을 거침
  - 모든 단계를 건너뛸 수 있고 (모두 건너뛰기), 중간에 닫아도 다시 뜨지 않음. 업데이트한 사람 · 조용히 설치(--quiet)한 경우는 띄우지 않음
  - 설정 › '처음 설정 다시' 로 언제든 다시 열기. 키보드: Enter · → 다음, ← 이전, Esc 닫기, 1~9 이 화면의 항목 고르기
---
- Setup wizard: a fresh install asks 6 steps on first start — ① Look (theme Auto · Simple light · Simple dark, language Auto · 한국어 · English) → ② Startup (start in the notification area at sign-in · quiet mode · administrator mode, which asks for permission right then) → ③ Block (guard · remove when installed · notices · VR · add-on · creator tool groups) → ④ Protection (lock PIN) → ⑤ Labs (4 experimental features + 3 system blocks, each going through its original warning, confirmation and administrator prompt) → ⑥ Done (summary of current settings)
  - Choices apply right away; choosing nothing keeps the current defaults. Anything that weakens blocking asks for confirmation, the lock PIN and the lock period just like Settings
  - Every step can be skipped (Skip all), and closing it midway counts as seen. It does not appear after updates or for quiet installs (--quiet)
  - Settings › 'Run setup again' opens it any time. Keyboard: Enter · → next, ← back, Esc close, 1–9 pick an item on the page

## 1.3.1 (2026-12-18) — 업데이트 확인 · Update check
- 업데이트 확인이 사이트의 releases.json 을 먼저 읽어 GitHub 요청 한도(403)에 덜 걸립니다 (3시간 이내 정보는 그대로 쓰고, 아니면 GitHub 에 물어봄).
---
- Update checks read the site's releases.json first, so they hit GitHub's rate limit (403) less often (data under 3 hours old is used as is, otherwise GitHub is asked).

## 1.3.0 — 2026-12-18
- 실험실 › 시스템 차단 (기본 꺼짐, 관리자 권한, 켤 때 바꾸는 값 · 생길 수 있는 문제 · 되돌리는 법을 보여 주는 경고 창):
  - 🧪 hosts 파일로 VRChat 사이트 · 서버 막기: hosts 파일 끝에 VRChat 도메인 18개 → 0.0.0.0 · :: 줄을 표시 줄 사이에 덧붙임. 끄면 덧붙인 줄만 빼서 바이트까지 원래 파일 그대로
  - 🧪 방화벽으로 VRChat 인터넷 막기: Steam · Meta 라이브러리의 VRChat 폴더 안 VRChat.exe · start_protected_game.exe 만 나가는 연결을 막는 Windows 방화벽 규칙 추가 (방화벽 자체는 켜거나 끄지 않음). 끄면 NoVRC 가 만든 규칙만 지움
  - 🧪 VRChat.exe 실행 자체를 막기 (IFEO): Image File Execution Options\VRChat.exe 의 Debugger 를 NoVRC 로 → VRChat 이 시작 전에 막힘 (문구를 입력해야 켜짐). 끄면 원래 값 · 종류 그대로, 원래 없던 키는 지움
  - 바꾸기 전 값은 %ProgramData%\NAMU.LABS\NoVRC\labs-backup 에 저장. 설정 › 실험실 › 모두 되돌리기 · 명령줄 novrc labs revert · NoVRC 제거 때 모두 원래대로
- 명령줄: novrc labs (실험실 시스템 설정 상태)

---

## 1.3.0 — 2026-12-18 (English)
- Labs › System blocking (off by default, needs administrator, a warning shows what changes, possible problems and how to undo before turning on):
  - 🧪 Block VRChat sites and servers with the hosts file: appends lines sending 18 VRChat domains to 0.0.0.0 and :: between marker lines at the end of the hosts file. Turning it off removes only those lines, leaving the file byte-for-byte as it was
  - 🧪 Block VRChat's internet with the firewall: adds Windows Firewall rules blocking outbound connections of VRChat.exe and start_protected_game.exe inside the VRChat folder of your Steam and Meta libraries only (the firewall itself is never turned on or off). Turning it off deletes only the rules NoVRC created
  - 🧪 Stop VRChat.exe from launching at all (IFEO): sets the Debugger value of Image File Execution Options\VRChat.exe to NoVRC so VRChat is stopped before it starts (a phrase must be typed to turn it on). Turning it off restores the original value and type, and deletes the key if it did not exist
  - Previous values are saved in %ProgramData%\NAMU.LABS\NoVRC\labs-backup. Settings › Labs › Revert all, novrc labs revert and uninstalling NoVRC restore everything
- Command line: novrc labs (Labs system settings status)

## 1.2.1 — 2026-12-18
- 지우기는 늘 두 번 묻기: 지금 끄고 지우기 · 완전 삭제 · 앱 하나 지우기 · 기록 지우기 · 명령줄 novrc remove 모두 첫 확인 + 마지막 확인 (지금 끄고 지우기는 전에 확인 없이 바로 지웠음)
- 조용한 모드: 알림 영역 아이콘 · 알림 풍선 없이 VRChat 만 막음 (설정 · novrc quiet on|off). NoVRC 를 다시 실행하거나 novrc show 로 숨긴 창을 다시 열 수 있고, 창 위 알림 줄에서 바로 끌 수 있음
- 조용히 설치: NoVRC-<버전>-Setup.exe /S 로 설치 → NoVRC.exe --quiet 한 번 실행하면 조용한 모드 + 로그인 때 자동 시작
- 고침: 알림 영역에 숨긴 창은 NoVRC 를 다시 실행해도 열리지 않던 문제
- 고침: 업데이트 뒤 로그인할 때 NoVRC 창이 뜨던 문제 (설치 프로그램이 자동 시작을 --tray 없이 다시 적던 것을 바로잡음)
- 설정에 'NoVRC 끝내기' 버튼 (알림 영역 아이콘이 없을 때도 끝낼 수 있게)

---

## 1.2.1 — 2026-12-18 (English)
- Every removal asks twice: Close and remove now, Full removal, removing a single app, clearing the activity log and novrc remove all ask a first and a final confirmation (Close and remove now used to remove without asking)
- Quiet mode: blocks VRChat with no notification-area icon or notice balloons (Settings · novrc quiet on|off). Run NoVRC again or use novrc show to bring the hidden window back; a banner in the window turns it off
- Quiet install: install with NoVRC-<version>-Setup.exe /S, then run NoVRC.exe --quiet once for quiet mode with auto-start at sign-in
- Fixed: a window hidden in the notification area did not open when NoVRC was run again
- Fixed: the NoVRC window popped up at sign-in after an update (the installer rewrote auto-start without --tray; NoVRC now repairs it)
- 'Quit NoVRC' button in Settings (so it can be quit without the tray icon)

## 1.2.0 — 2026-12-18
- 잠금 비밀번호: 가드 끄기 · 막기 풀기 · 잠시 허용 · 시간표 바꾸기 · 끝내기 · 기록 지우기에 비밀번호를 물음 (PBKDF2 로만 저장, 5번 틀리면 1분 잠김, 명령줄은 --pin)
- 잠시 허용: 15분 · 30분 · 1시간 · 2시간 동안 막지 않고, 시간이 지나면 저절로 다시 막음 (상태 화면 · 알림 영역 메뉴 · novrc pause <분> / resume)
- 차단 시간표: 고른 요일 · 시간에만 막기 (자정을 넘기는 시간 가능, 기본은 늘 막음)
- 활동 기록 화면: 끄고 · 지우고 · 멈춘 일과 가드 · 잠시 허용 바뀜을 남김, 오늘 · 7일 요약 · 요일별 · 가장 잦은 시간, CSV 내보내기 (novrc log)
- 상태 화면에 'VRChat 없이 N일째'
- 영어 화면 완성: 지금까지 한국어로만 나오던 NoVRC 화면 · 명령줄 문구를 모두 영어로
- 실험실 (기본 꺼짐, 불안정할 수 있음): 🧪 자기 보호(강제로 꺼지면 다시 켬) · 🧪 VRChat 웹 페이지 탭 닫기 · 🧪 잠금 기간(정한 날까지 막기를 약하게 하는 일을 모두 막음) · 🧪 하루 허용 시간

---

## 1.2.0 — 2026-12-18 (English)
- Lock PIN: asks for a PIN to turn off the guard, unblock, pause, change the schedule, quit or clear the log (stored as PBKDF2 only, 1-minute lock after 5 wrong tries, --pin on the command line)
- Pause: stop blocking for 15 min · 30 min · 1 h · 2 h, then block again automatically (Status page, tray menu, novrc pause <min> / resume)
- Block schedule: block only on chosen days and hours (can run past midnight; default is always)
- Activity page: logs what was closed, removed and stopped plus guard and pause changes, with today / 7-day summary, per-day counts, busiest hour and CSV export (novrc log)
- "Without VRChat: day N" on the Status page
- Full English UI: every NoVRC screen and command-line message that was Korean-only is now translated
- Labs (off by default, may be unstable): 🧪 Self-protection (restarts when force-closed) · 🧪 Close VRChat web page tabs · 🧪 Lock period (refuses everything that weakens blocking until a set date) · 🧪 Daily allowance

## 1.1.2 — 2026-12-18
- 고침: 다른 프로세스(명령 줄 · 관리자로 다시 실행 등)가 바꾼 설정을 켜져 있는 앱이 몰랐고, 나중에 저장하면서 그 값을 덮어쓰던 문제 (설정 파일이 바뀌면 다시 읽고, 저장 직전에도 다시 읽음)

## 1.1.1 — 2026-12-16
- 고침: 창을 열거나 페이지를 바꿀 때 잠깐 검은 화면 · 반쯤 그린 회색 칸으로 깨져 보이던 문제 (다 그린 뒤 한 번에 보이도록)

## 1.1.0 (2026-12-11)
- VR 실행 프로그램 막기 · 지우기: SteamVR · Meta Horizon Link(Oculus) · VIVE Hub · PICO Connect · Virtual Desktop Streamer · ALVR
- VRChat 애드온 막기 · 지우기: VRCFaceTracking · SlimeVR · VRCX · VRCOSC · OyasumiVR · XSOverlay · OVR Toolkit · OVR Advanced Settings · fpsVR · Desktop+ · MagicChatbox · VRCVideoCacher
- 제작 도구 막기 · 지우기: VRChat Creator Companion · ALCOM · Unity(Hub · 에디터)
- 'VR · 애드온 · 도구' 화면: 찾을 수 있는 프로그램 전체 목록과 상태(설치됨 · 데이터만 남음 · 실행 중 · 서비스), 묶음 · 앱별 막기, 하나씩 지우기
- 실행 막기: 실행 파일 이름 + 그 앱의 설치 폴더에서 실행된 프로세스 (흔한 이름은 폴더 안일 때만)
- 지우기: Steam 앱은 폴더 · 설치 기록(이름까지 맞을 때만), 일반 프로그램은 공식 제거 프로그램을 조용히(MSI · Inno · NSIS · Squirrel), Store 앱은 Windows 앱 제거
- 관리자 모드(선택): 로그인할 때 작업 스케줄러로 관리자 권한 시작 → 서비스로 도는 Meta · Virtual Desktop 등을 멈추고 '사용 안 함'으로 (막기를 풀거나 NoVRC 를 지우면 원래대로)
- 완전 삭제에 애드온 · 제작 도구(기본 켬) · VR 프로그램(선택) 추가
- 명령줄: novrc apps · novrc block <이름|vr|addon|tools> on|off · novrc remove --vr

## 1.0.0 (2026-12-11)
- 처음 공개
- 가드: VRChat 이 켜지면 1초 안에 끔 (VRChat.exe · VRChat 폴더 안의 launch · start_protected_game)
- 설치 감시: Steam(모든 라이브러리) · Meta(Oculus) · vrchat:// 연결이 가리키는 폴더에 VRChat 이 생기면 지움 (받는 중인 파일 · 설치 기록 포함, 잠긴 파일은 10초마다 다시)
- 완전 삭제: 게임 · 캐시 · 로그 · 설정 · 레지스트리 · vrchat:// 연결 · Steam 계정별 설정 · 바로 가기 · Creator Companion(선택) · 사진(선택)
- 마지막 설치 · 실행 시각 표시 (설치 폴더 · Steam 설치 기록 · VRChat 로그 · Steam LastPlayed · NoVRC 가 막은 시각) + Steam 누적 플레이 시간. 완전 삭제 뒤에도 기록이 남음
- 충돌 방지: 드라이버 · 서비스 · 후킹 · 주입 · hosts · 방화벽 없이 일반 권한, 낮은 우선순위. 다른 게임도 쓰는 EasyAntiCheat · Steam · SteamVR 은 건드리지 않음. 안티치트가 강제 종료를 막으면 창 닫기 요청만 보냄
- 로그인하면 알림 영역에서 시작 · 명령줄 (novrc status · scan · kill · remove · guard)
