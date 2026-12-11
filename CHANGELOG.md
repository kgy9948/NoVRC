# 변경 기록

## 1.0.0 (2026-12-11)
- 처음 공개
- 가드: VRChat 이 켜지면 1초 안에 끔 (VRChat.exe · VRChat 폴더 안의 launch · start_protected_game)
- 설치 감시: Steam(모든 라이브러리) · Meta(Oculus) · vrchat:// 연결이 가리키는 폴더에 VRChat 이 생기면 지움 (받는 중인 파일 · 설치 기록 포함, 잠긴 파일은 10초마다 다시)
- 완전 삭제: 게임 · 캐시 · 로그 · 설정 · 레지스트리 · vrchat:// 연결 · Steam 계정별 설정 · 바로 가기 · Creator Companion(선택) · 사진(선택)
- 마지막 설치 · 실행 시각 표시 (설치 폴더 · Steam 설치 기록 · VRChat 로그 · Steam LastPlayed · NoVRC 가 막은 시각) + Steam 누적 플레이 시간. 완전 삭제 뒤에도 기록이 남음
- 충돌 방지: 드라이버 · 서비스 · 후킹 · 주입 · hosts · 방화벽 없이 일반 권한, 낮은 우선순위. 다른 게임도 쓰는 EasyAntiCheat · Steam · SteamVR 은 건드리지 않음. 안티치트가 강제 종료를 막으면 창 닫기 요청만 보냄
- 로그인하면 알림 영역에서 시작 · 명령줄 (novrc status · scan · kill · remove · guard)
