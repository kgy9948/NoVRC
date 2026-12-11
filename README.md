# NoVRC

VRChat 을 막는 Windows 프로그램 — **켜면 끄고, 설치되면 지우고, 완전히 삭제합니다.**

![NoVRC](docs/img/NoVRC-home-dark.png)

- **가드** — VRChat 이 켜지면 1초 안에 끕니다. 알림 영역에서 조용히 동작하고, Windows 에 로그인하면 자동으로 시작합니다.
- **설치 감시** — Steam(모든 라이브러리) · Meta(Oculus) · 그 밖의 위치에 VRChat 이 설치되면 바로 지웁니다. 받는 중인 파일과 Steam 설치 기록도 지워서 Steam 이 '설치 안 됨'으로 봅니다.
- **기록** — VRChat 을 마지막으로 언제 설치 · 실행했는지 (설치 폴더 · VRChat 로그 · Steam 기록, 지운 뒤에도 남김), Steam 누적 플레이 시간.
- **완전 삭제** — 게임 · 캐시 · 로그 · 설정 · 레지스트리 · `vrchat://` 연결 · Steam 계정별 설정 · 바로 가기 · VRChat Creator Companion(선택) · 찍은 사진(선택)까지.
- **충돌 없음** — 드라이버 · 서비스 · 후킹 · 주입 · hosts · 방화벽을 쓰지 않고 일반 사용자 권한으로 동작합니다. 다른 게임도 쓰는 EasyAntiCheat · Steam · SteamVR 은 건드리지 않습니다.
- 다크 · 라이트 · 자동 테마, 한국어 · English

## 설치
[Releases](https://github.com/kgy9948/NoVRC/releases) 에서 `NoVRC-<버전>-Setup.exe` (설치) 또는 `-Portable.zip` (압축만 풀어 실행).

## 명령줄
```
novrc status                 가드 · 실행 · 설치 상태
novrc scan [--photos]        VRChat 이 남긴 것 모두 보기
novrc kill                   켜져 있는 VRChat 끄기
novrc remove [--game] [--photos] [--no-tools] [--yes]   완전 삭제 (--game: 게임 파일만)
novrc guard on|off           가드 켜기 · 끄기
```

## 빌드
.NET Framework 4.8 — `dotnet build -c Release`

MIT © NAMU.LABS
