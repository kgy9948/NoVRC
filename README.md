# NoVRC

VRChat 을 막는 Windows 프로그램 — **켜면 끄고, 설치되면 지우고, 완전히 삭제합니다.**

🌐 사이트: https://kgy9948.github.io/NoVRC/

![NoVRC](docs/img/NoVRC-home-dark.png)

- **가드** — VRChat 이 켜지면 1초 안에 끕니다. 알림 영역에서 조용히 동작하고, Windows 에 로그인하면 자동으로 시작합니다.
- **설치 감시** — Steam(모든 라이브러리) · Meta(Oculus) · 그 밖의 위치에 VRChat 이 설치되면 바로 지웁니다. 받는 중인 파일과 Steam 설치 기록도 지워서 Steam 이 '설치 안 됨'으로 봅니다.
- **다짐** — 흔들릴 때 10분 세기 · 참은 날 달력 · 자주 흔들리는 시간 · 대신 할 일 · 나에게 한마디 · 목표. 모두 이 PC 안에만 남습니다.
- **건드리지 않는 것** — 오래 열려 있던 Unity 에디터(닫기만 부탁) · Unity 프로젝트가 든 폴더 · 다른 프로그램과 함께 쓰는 폴더 · 원격 접속 프로그램 · 직접 정한 폴더. 처음 켰을 때 이미 있던 프로그램은 저절로 지우지 않습니다.
- **기록** — VRChat 을 마지막으로 언제 설치 · 실행했는지 (설치 폴더 · VRChat 로그 · Steam 기록, 지운 뒤에도 남김), Steam 누적 플레이 시간.
- **VR · 애드온 · 제작 도구** — VRChat 과 함께 쓰는 프로그램도 실행을 막고 지웁니다 (묶음 · 앱별로 켜고 끄기). 아래 목록 참고.
- **관리자 모드 (선택)** — 서비스로 도는 VR 프로그램(Meta · Virtual Desktop 등)까지 막습니다. 작업 스케줄러만 쓰고 서비스 · 드라이버는 설치하지 않습니다. 관리자만 바꿀 수 있는 폴더의 파일만 관리자 권한으로 켭니다.
- **완전 삭제** — 게임 · 캐시 · 로그 · 설정 · 레지스트리 · `vrchat://` 연결 · Steam 계정별 설정 · 바로 가기 · VRChat Creator Companion(선택) · 찍은 사진(선택)까지.
- **잠금 비밀번호 · 잠시 허용 · 차단 시간표** — 가드 끄기 · 막기 풀기 · 끝내기에 비밀번호를 묻고, 정한 시간만 잠시 허용(지나면 저절로 다시 막음)하거나 고른 요일 · 시간에만 막습니다.
- **활동 기록** — 끄고 · 지운 일을 날짜별로 남기고 요약 · CSV 내보내기. 'VRChat 없이 N일째'.
- **실험실 (기본 꺼짐)** — 🧪 자기 보호 · 🧪 VRChat 웹 페이지 탭 닫기 · 🧪 잠금 기간 · 🧪 하루 허용 시간 · 🧪 친구 코드(막기를 풀려면 친구의 인증 앱 6자리). 실험 기능은 불안정하거나 예고 없이 바뀔 수 있습니다.
- **실험실 › 시스템 차단 (기본 꺼짐, 관리자 권한)** — 🧪 hosts 파일로 VRChat 사이트 · 서버 막기 · 🧪 방화벽으로 VRChat 인터넷 막기 (VRChat 프로그램만 나가는 연결 차단 규칙) · 🧪 VRChat.exe 실행 자체를 막기 (IFEO). 켤 때 무엇을 바꾸는지 경고하고, 원래 값을 `%ProgramData%\NAMU.LABS\NoVRC\labs-backup` 에 저장했다가 끄면 정확히 되돌립니다. 설정 › 실험실 › 모두 되돌리기 · `novrc labs revert` · NoVRC 제거 때 모두 원래대로.
- **처음 설정 마법사** — 처음 켤 때 모양 → 시작 → 막기 → 보호 → 실험실 → 끝 6단계로 고릅니다 (모두 건너뛰기 가능, 아무것도 안 고르면 기본값 그대로). 설정 › '처음 설정 다시' 로 언제든 다시 열고, 키보드(Enter · ← · Esc · 1~9)로도 조작합니다. 조용히 설치 · 업데이트 때는 뜨지 않습니다.
- **지우기는 늘 두 번 확인** · **조용한 모드** (알림 영역 아이콘 · 알림 없이 막기, 다시 실행하면 창이 열림)
- **충돌 없음** — 드라이버 · 서비스 · 후킹 · 주입을 쓰지 않고 일반 사용자 권한으로 동작합니다 (hosts · 방화벽 · IFEO 는 실험실에서 직접 켤 때만). 다른 게임도 쓰는 EasyAntiCheat · Steam · SteamVR 은 건드리지 않습니다.
- 다크 · 라이트 · 자동 테마, 한국어 · English

## 찾을 수 있는 프로그램

| 묶음 | 프로그램 | 찾는 곳 |
|---|---|---|
| VRChat | VRChat | Steam(모든 라이브러리) · Meta(Oculus) 라이브러리 · `vrchat://` 연결 · LocalLow · 레지스트리 |
| VR 실행 프로그램 | SteamVR | Steam (앱 250820) · `%LOCALAPPDATA%\openvr` |
| | Meta Horizon Link (Oculus) | 앱 제거 목록 · 서비스(OVRService 등) |
| | VIVE Hub · VIVE Streaming | 앱 제거 목록 |
| | PICO Connect | 앱 제거 목록 |
| | Virtual Desktop Streamer | 앱 제거 목록 · 서비스 · Steam |
| | ALVR | 앱 제거 목록 · 실행 파일 이름 |
| VRChat 애드온 | VRCFaceTracking | 앱 제거 목록 · Microsoft Store 앱 |
| | SlimeVR | 앱 제거 목록 · SteamVR 드라이버 |
| | VRCX · VRCOSC · MagicChatbox | 앱 제거 목록 · 데이터 폴더 |
| | OyasumiVR | Steam · 앱 제거 목록 |
| | XSOverlay · OVR Toolkit · OVR Advanced Settings · fpsVR · Desktop+ | Steam |
| | VRCVideoCacher | 실행 파일 이름 |
| 제작 도구 | VRChat Creator Companion · ALCOM | 앱 제거 목록 · 데이터 폴더 |
| | Unity · Unity Hub | 앱 제거 목록(Unity Technologies) · Hub 의 에디터 위치 |

Steam 앱은 설치 기록의 **이름까지 맞을 때만** 지웁니다. 다른 게임도 쓰는 EasyAntiCheat · Steam 자체는 건드리지 않습니다.
**주의**: VR 실행 프로그램을 막으면 VRChat 말고 다른 VR 게임도, Unity 를 막으면 다른 Unity 작업도 쓸 수 없습니다 — 'VR · 애드온 · 도구' 화면에서 묶음 · 앱별로 끌 수 있습니다.

![VR · 애드온 · 도구](docs/img/NoVRC-apps-dark.png)

## 설치
[Releases](https://github.com/kgy9948/NoVRC/releases) 에서 `NoVRC-<버전>-Setup.exe` (설치) 또는 `-Portable.zip` (압축만 풀어 실행).

### 조용히 설치
```
NoVRC-<버전>-Setup.exe /S                              창 없이 설치 (기본 위치 %LOCALAPPDATA%\Programs\NoVRC, /D=폴더 로 바꿈)
"%LOCALAPPDATA%\Programs\NoVRC\NoVRC.exe" --quiet      조용한 모드로 시작 (알림 영역 아이콘 · 알림 없음, 로그인하면 자동 시작)
```
숨긴 창은 NoVRC 를 다시 실행하거나 `novrc show` 로 열고, 설정 · 창 위 알림 줄 · `novrc quiet off` 로 조용한 모드를 끕니다.

## 명령줄
```
novrc status                 가드 · 실행 · 설치 상태
novrc scan [--photos]        VRChat 이 남긴 것 모두 보기
novrc kill                   켜져 있는 VRChat 끄기
novrc apps                   찾을 수 있는 VR · 애드온 · 제작 도구와 상태
novrc block <id|vr|addon|tools> on|off   앱 · 묶음 막기 켜기 · 끄기
novrc remove [--game] [--photos] [--vr] [--no-addons] [--no-tools] [--yes]   완전 삭제 (애드온 · 제작 도구 포함, --vr: VR 프로그램도)
novrc guard on|off           가드 켜기 · 끄기
novrc pause <분> · resume    잠시 허용 (지나면 저절로 다시 막음) · 바로 다시 막기
novrc log [개수]             활동 기록
novrc urge [start|ok|again]  흔들릴 때 10분 (--json)
novrc days                   날마다의 기록 · 이어 온 날 (--json)
novrc keep [add|remove <폴더>]   끄지도 지우지도 않을 폴더
novrc autostart status | off | normal | admin-quiet   로그인할 때 켜기 (admin-quiet = 관리자 모드)
novrc quiet on|off · show    조용한 모드 · 숨긴 창 열기
novrc labs [revert]          실험실 시스템 설정 상태 · 모두 원래대로 되돌리기
(잠금 비밀번호를 정했으면 끄기 · 풀기 · 잠시 허용에 --pin <비밀번호>, 친구 코드를 켰으면 --code <6자리>)
```

## 빌드
.NET Framework 4.8 — `dotnet build -c Release`

MIT © NAMU.LABS
