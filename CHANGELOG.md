# 변경 기록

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
