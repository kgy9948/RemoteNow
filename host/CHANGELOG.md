# RemoteNow 변경 기록 · Changelog

## 1.0.6 (2026-12-18)
- 휴대폰에서 원격 제어할 때 메뉴 · 패널이 노치(카메라 구멍)나 시스템 바 밑으로 들어가 누를 수 없던 문제 수정. 메뉴 손잡이 · 펼친 메뉴 · 특수 키 · 설정 패널 · 앱 키보드가 가로 · 세로 · 작은 화면에서도 늘 가려지지 않는 영역 안에 놓이고, 메뉴가 화면보다 길면 메뉴 안에서 스크롤됩니다.
- Fix the menu and panels in the remote screen sliding under the notch (camera cutout) or system bars on phones, where they could not be tapped. The menu handle, open menu, special keys, settings and app keyboard now always stay in the unobstructed area in portrait, landscape and on small screens, and a menu taller than the screen scrolls inside itself.

## 1.0.5 (2026-12-17)
- 원격 화면의 메뉴를 화면 가장자리로 옮긴 뒤 펼치면 메뉴가 화면 밖으로 나가 닫을 수도 없던 문제 수정. 펼친 메뉴 전체가 항상 화면 안에 들어오고, 손잡이가 아래쪽 절반에 있으면 메뉴가 위로 펼쳐집니다 (손잡이는 둔 자리에 그대로).
- Fix the movable menu in the remote screen going off screen (and becoming impossible to close) when opened near an edge. The whole open menu now always fits on screen, and it opens upward when the handle is in the lower half.

## 1.0.4 (2026-12-17)
- 같은 PC 에 다른 주소로 연결할 때(내부망 IP ↔ VPN · Tailscale IP) 다시 PIN 을 넣지 않아도 됩니다. Android 앱과 Windows 클라이언트가 페어링 · 인증서 확인을 주소가 아니라 PC 인증서 지문 기준으로 기억합니다. (웹 브라우저는 주소마다 저장소가 따로라 주소별로 한 번씩 페어링합니다.)
- Connecting to the same PC at another address (LAN IP ↔ VPN or Tailscale IP) no longer asks for a new PIN. The Android app and the Windows client now remember pairing and certificate trust by the PC's certificate fingerprint instead of the address. (Web browsers keep storage per address, so they still pair once per address.)

## 1.0.3 (2026-12-16)
- 창을 열거나(트레이에서 열 때 포함) 페이지를 새로 고칠 때 잠깐 검은 화면 · 반쯤 그린 칸으로 깨져 보이던 문제 수정.
- Fix the window briefly showing black or half-drawn blocks when opening or refreshing pages.

## 1.0.1 (2026-12-09)
- 서비스 모드 창 깜빡임, 첫 설치 한글, 원격 화면 아이콘 표시 수정.
- Fix repeated window redraws, Korean installer text, and remote toolbar icon rendering.

## 1.0.0 (2026-12-09) — 첫 버전 · First release
- PC 호스트 (Windows 10 · 11): 화면을 하드웨어 H.264(AMD AMF · NVIDIA NVENC · Intel QSV, 없으면 x264)로 보내고, 소리(WASAPI 루프백) · 입력 · 클립보드 · 파일을 주고받음.
- 실행 방식 세 가지: 일반 · 관리자(작업 스케줄러, UAC 창 없이 로그온 때) · 관리자 + 서비스(SYSTEM — UAC 확인 창 · 잠금 화면 · Ctrl+Alt+Del 까지).
- 조작 방식 네 가지: 터치 마우스 · 터치(진짜 멀티 터치) · 드래그 마우스(트랙패드: 손가락 수 또는 화면 좌/우로 좌·우클릭, 두 손가락 스크롤, 두 번 눌러 끌기) · 제스처 마우스(획 제스처 · 세 손가락 볼륨 · 에어 마우스).
- 받는 쪽: Android 앱 · 다른 PC 의 RemoteNow · 웹 브라우저(WebCodecs). 같은 Wi-Fi 나 Tailscale 로 직접 연결(중계 서버 없음).
- 보안: PIN 페어링(6자리 · 10분 · 1회), 자체 인증서 HTTPS + 처음 연결 때 지문 고정, 페어링된 기기 목록 · 지우기 · 연결 끊기.
- 모니터 고르기, 화질 4단계, 특수 키 · 고정 수정 키, 물리 키보드 · 한글 입력, 전체 화면, 마우스 잠금.

- PC host (Windows 10 · 11): streams the screen as hardware H.264 (AMD AMF · NVIDIA NVENC · Intel QSV, x264 fallback) with sound (WASAPI loopback), input, clipboard and file transfer.
- Three run modes: normal, administrator (Task Scheduler at logon, no UAC prompt) and administrator + service (SYSTEM — controls UAC prompts, the lock screen and Ctrl+Alt+Del).
- Four control modes: touch mouse, touch (real multi-touch), drag mouse (trackpad: left/right click by finger count or screen half, two-finger scroll, tap-and-drag) and gesture mouse (stroke gestures, three-finger volume, air mouse).
- Clients: Android app, RemoteNow on another PC, or any web browser (WebCodecs). Direct over the same Wi-Fi or Tailscale (no relay server).
- Security: PIN pairing (6 digits, 10 minutes, single use), self-signed HTTPS pinned on first connection, paired-device list with remove and disconnect.
- Monitor picker, four quality presets, special keys with sticky modifiers, physical keyboard and IME input, full screen, mouse lock.
