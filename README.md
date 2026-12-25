# FarHand

(옛 이름: RemoteNow · formerly RemoteNow)

**터치 · 트랙패드 · 제스처로 조작하는 원격 데스크톱 — 관리자 창 · UAC · 잠금 화면까지.**
**A remote desktop you drive by touch, trackpad or gestures — elevated windows, UAC and the lock screen included.**

**[🌐 웹사이트 · Website](https://kgy9948.github.io/FarHand/)** · [다운로드 · Download](../../releases/latest)

> 이 앱은 Claude Code (AI) 로 만들었습니다. · This app was made with Claude Code (AI).

## 기능
- **조작 방식 4가지** (연결 중 툴바에서 바로 바꿈)
  - 터치 마우스 — 누르면 클릭, 끌면 드래그, 길게 누르기 · 두 손가락 탭 = 우클릭, 두 손가락 = 스크롤 · 확대
  - 터치 — 손가락이 그대로 Windows 멀티 터치 입력
  - 드래그 마우스 (트랙패드) — 상대 이동 + 가속, 탭 클릭은 *한 손가락 = 좌 · 두 손가락 = 우* 또는 *화면 왼쪽 = 좌 · 오른쪽 = 우*, 두 손가락 스크롤, 두 번 눌러 끌기
  - 제스처 마우스 — 빠른 획: ↑ 작업 보기 · ↓ 바탕 화면 · ← / → 뒤로 · 앞으로 · ↓→ Alt+Tab · ↖ 복사 · ↗ 붙여넣기, 천천히 끌면 커서 이동, 두 손가락 ↔ 탭 전환, 세 손가락 ↕ 볼륨, 폰을 기울이는 에어 마우스
- **실행 방식 3가지**
  - 일반 — UAC 없이 켜짐. 관리자 권한 창 · UAC 는 조작 불가 (Windows 의 UIPI)
  - 관리자 — 로그온 때 작업 스케줄러로 관리자 권한 시작 (UAC 창 없음). 관리자 창까지 조작
  - 관리자 + 서비스 — Windows 서비스(SYSTEM)가 사용자 세션에 에이전트를 띄움. **UAC 확인 창 · 잠금 화면 · Ctrl+Alt+Del** 까지 보고 조작, 로그인 전에도 연결
- **자리 기억** (확대한 곳을 한 번 눌러 가기) · **붙여넣기 서랍** (자주 보내는 글 · 사진, 비밀번호는 남기지 않음) · **연결 살펴보기** (어디가 느린지)
- **지켜보기** (화면 한 부분이 바뀌거나 멈추면 알림) · **내 손짓** (내 획 = 내가 정한 차례) · **두 화면** (다른 모니터를 작게 함께)
- 하드웨어 H.264 (AMD AMF · NVIDIA NVENC · Intel QSV, 없으면 x264), 화질 4단계, 모니터 고르기
- 소리 · 클립보드 주고받기 · 파일 보내기 · 특수 키(Ctrl+Alt+Del, Win, 고정 수정 키) · 물리 키보드 · 한글 입력
- 받는 쪽: **Android 앱**, **다른 PC 의 FarHand**, **웹 브라우저** (Chrome · Edge · Safari 의 WebCodecs)
- 같은 Wi-Fi 나 **Tailscale** 로 직접 연결 — 중계 서버 없음, 같은 네트워크에서 PC 자동 찾기
- **P2P 직접 연결 (자체 VPN)**: 포트포워딩 · 서버 없이 인터넷 너머에서 (WebRTC, 신호만 암호화해 공개 MQTT 중계). 폰은 밖에서 자동으로 P2P, 웹은 [kgy9948.github.io/FarHand/app](https://kgy9948.github.io/FarHand/app/)
- **UPnP**: 공유기에 포트 자동으로 열기 (선택), 처음 설정 마법사
- 보안: 6자리 PIN 페어링 (10분 · 한 번), 자체 인증서 HTTPS + 처음 연결 때 지문 고정, 토큰은 해시로만 저장, 페어링된 기기 관리
- PIN 없이 바로 연결 (선택 · 기본 꺼짐 · 경고 두 번): 같은 Wi-Fi · Tailscale 에서만, 인터넷은 그래도 PIN
- PC 를 켜면 로그인 화면부터 자동 실행 (설정 스위치 · UAC 한 번 · 고장 나면 복구 버튼), 폰에서 '켜지면 바로 연결'
- 앱 키보드: 폰 키보드 대신 반투명 키보드 (불투명도 · 크기 조절, 꾹 누르면 반복, 한/영 · Ctrl · Shift · Win)
- 메뉴 손잡이를 끌어서 원하는 곳으로 옮기기
- 실행 방식 '관리자 + 작업 스케줄러 (부팅 시)': Windows 가 켜지면 로그인 전 잠금 화면부터 실행
- PC 전원 메뉴 (잠그기 · 로그아웃 · 절전 · 다시 시작 · 끄기), 깨우기 (Wake-on-LAN)
- PC 에서 복사한 파일 받기 · 스크린샷 저장 · 보기 전용
- Android 앱 자체 업데이트 (하루 한 번 자동 확인 · 끌 수 있음)
- 🧪 실험실 (기본 꺼짐): 자동 화질 · PC 클립보드 자동으로 받기 · 연결이 끝나면 PC 잠그기 · 화면이 그대로면 프레임 보내지 않기 · 볼륨 키로 클릭 · 연결 중 절전 막기 · 최고 주사율. ⚙ 시스템 튜닝 (경고 후 켜짐 · 원래 값 백업 · 모두 되돌리기): 연결 중 Windows 애니메이션 끄기 · Wi-Fi 절전 끄기 (PC), Wi-Fi 저지연 · 시스템 애니메이션 끄기 (Android)
- 버그 리포트(개인정보를 가린 로그 ZIP + 요약 메일) · 이메일 · X · 후원

## 앱 성격
| 항목 | FarHand |
|---|---|
| 관리자 권한 | 선택 (일반 · 관리자 · 관리자 + 서비스) |
| 자동 실행 | O (선택) |
| NowDock 실행 버튼 | O |
| NowDock 관리 · 업데이트 | O · O |
| 앱 자체 자동 업데이트 | 확인만 |
| 추가 테마 · 클로드 에디션 | X · X |
| CLI | X |

## 쓰는 법
1. PC 에 FarHand 를 설치하고 켭니다. 모든 창 · UAC 까지 조작하려면 **설정 → 실행 방식 → 관리자 + 서비스**.
2. 폰 · 태블릿 앱(또는 브라우저 `https://<PC 주소>:48300`)에서 PC 를 고르고, PC 화면의 **PIN** 을 넣습니다.
3. 처음 연결할 때 보이는 인증서 지문이 PC 홈 화면의 지문과 같은지 확인하세요.

화면을 보내려면 FFmpeg 가 필요합니다 — 앱의 **FFmpeg 받기** 버튼으로 한 번만 받으면 됩니다 (BtbN GPL 빌드).
포트: TCP 48300 (HTTPS · WebSocket), UDP 48301 (같은 네트워크 찾기). 설치 때 방화벽 규칙을 엽니다.

## 빌드
- PC: .NET SDK 10 — `cd host` → `dotnet build -c Release`
- Android: JDK 17 + Android SDK — `cd android` → `gradlew assembleRelease` (서명 키는 `android/signing/keystore.properties`, 저장소에 없음)
- 시험: `node --test tests/more.test.js` · `dotnet run -c Release --project tests/unit` · 가짜 화면으로 도는 시험은 `tests/host.test.js` 의 첫 줄
- 릴리스 파일: `tools\package.ps1` (설치 프로그램 껍데기는 [TapDeck](https://github.com/kgy9948/TapDeck) 저장소의 `installer`)

화면 스트리밍 · 입력 주입은 [TapDeck](https://github.com/kgy9948/TapDeck) 엔진을 다듬어 가져왔습니다.

## English
FarHand streams your Windows PC to an Android phone or tablet, another PC or any modern browser, straight over your Wi-Fi or Tailscale (no relay). Pick how touch becomes input: **touch mouse** (tap = click, drag = drag, long press = right click), **touch** (real Windows multi-touch), **drag mouse** (a trackpad: left/right click by finger count or by screen half, two-finger scroll, tap-and-drag) or **gesture mouse** (stroke gestures for task view, desktop, back/forward, Alt+Tab, copy/paste, three-finger volume, plus an air mouse). Run it normally, as administrator (Task Scheduler, no UAC prompt), or as a **SYSTEM service** that can see and control **UAC prompts, the lock screen and Ctrl+Alt+Del**. Hardware H.264, sound, clipboard, file transfer both ways, screenshots, view-only mode, a remote power menu (lock, sign out, sleep, restart, shut down), Wake-on-LAN, monitor picker, PIN pairing and a pinned self-signed certificate. The Android app updates itself. Labs (off by default): auto quality, automatic PC clipboard, lock on disconnect, skip idle frames, volume-key clicks, keep awake during sessions, highest refresh rate, and ⚙ system tuning with a warning, exact backup and Revert all (Windows animations and Wi-Fi power saving off during sessions on the PC; Wi-Fi low latency and system animations off on Android). New in 1.8: **spots** (go back to a zoomed place with a tap), a **paste drawer** that never keeps passwords, a **connection check**, **watch** (get told when a part of the screen changes or stops), **your own gestures** and a **small second screen**. Windows 10/11.

MIT License · NAMU.LABS · see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)
