# FarHand 변경 기록 · Changelog

## 1.8.2 (2026-12-25) — 끊긴 줄 · 눌린 키 · 창 배율 · Dropped lines, stuck keys, window scale
- **서비스나 "로그인 화면부터 켜기" 를 쓰는 PC**: 업데이트한 뒤 첫 화면의 **서비스 업데이트** 를 한 번 눌러 주세요 (UAC). 1.8.1 의 고침도 함께 들어 있습니다.
- **앱 안에서 업데이트하면 쓰던 자리에 그대로 설치됩니다.** 폴더를 직접 골라 모든 사용자용으로 설치한 PC 에서는 다른 폴더에 하나 더 깔리고 쓰던 것은 예전 버전으로 남았습니다. 받은 파일이 릴리스의 파일과 같은지 확인하고, 받다가 멈추면 알려 주고, 권한 창에서 거절하거나 설치가 멈추면 쓰던 FarHand 가 그대로 켜져 있습니다
- **Wi-Fi 가 끊기거나 PC 가 절전에 들어가면** 폰이 멈춘 화면을 계속 보여 주지 않고 몇 초 안에 알려 주고 다시 연결합니다. 밖으로 나가 집 Wi-Fi 에 닿지 않으면 저장해 둔 P2P 로 이어서 연결합니다 (Android 앱)
- **PC 에 키나 마우스 버튼이 눌린 채로 남지 않습니다.** 줄이 끊기거나 다른 앱으로 넘어가면 몇 초 안에 뗍니다
- **느린 인터넷에서** 1초 넘게 늦은 화면이나 깨진 그림 대신 지금 화면을 보여 줍니다
- 앱을 뒤로 보내면 화면 데이터를 받지 않습니다 (모바일 데이터 · 배터리)
- **소리**: 다시 연결해도 이어지고, PC 에 헤드폰을 꽂아도 끊기지 않습니다
- 확대한 뒤 다른 모니터를 고르면 그림이 화면 밖으로 밀리던 문제, 모니터를 빼거나 해상도를 바꾸면 누른 자리가 엇나가던 문제
- 특수 키의 Ctrl 을 켜고 폰 키보드로 누른 글자가 그냥 글자로 들어가던 문제. 한글 자판에서도 됩니다 (Ctrl + ㅊ = Ctrl + C)
- 폰의 **뒤로** 버튼은 열려 있는 패널부터 닫고, 폰 키보드가 쓰고 있는 칸을 가리지 않습니다
- **PC 창**: 배율이 다른 모니터에서 메뉴 글이 잘리지 않고 창도 함께 커집니다. 스크롤 막대도 어둡게 나옵니다
- 설정의 화질이 예전 값으로 보이던 것, "여는 중…" 에서 멈춰 있던 것, 페이지를 굴리다가 화질이나 언어가 바뀌던 것
- 관리자 방식으로 켜져 있을 때 FarHand 를 다시 실행해도 창이 나오지 않던 문제
- 연결이 끊긴 동안에는 보냈다고 하지 않습니다. P2P 로 연결했을 때 파일을 주고받을 수 없다는 것도 바로 알려 줍니다

---
- **PCs that use the service or start from the sign-in screen**: after updating, press **Update service** once on the first page (UAC). The fixes of 1.8.1 are included.
- **Updating inside the app now replaces the copy you use.** On PCs where it was installed for all users in a folder of your choice, a second copy went into another folder and the one in use stayed old. The download is checked against the release, a stalled download is reported, and if you refuse the permission or the installer stops, FarHand keeps running
- **When Wi-Fi drops or the PC goes to sleep**, the phone no longer keeps showing a frozen picture. It tells you within seconds and connects again. If you left home and the PC can't be reached, the Android app goes on over the saved P2P connection
- **No key or mouse button stays pressed on the PC.** When the line drops or you switch to another app, they are released within seconds
- **On slow internet** you see the current screen instead of one that is over a second old or broken
- No picture data while the app is in the background (mobile data, battery)
- **Sound** continues after reconnecting and when you plug headphones into the PC
- Fixed: choosing another monitor while zoomed in pushed the picture off the screen; taps landed in the wrong place after a monitor was unplugged or its resolution changed
- Fixed: with Ctrl on in the special keys, letters from the phone keyboard were typed as plain text. It also works with the Korean layout
- The phone's **Back** button closes the open panel first, and the phone keyboard no longer covers the field you are typing in
- **PC window**: menu text is no longer cut off on a monitor with another scale, and the window grows with it. Scroll bars are dark too
- Fixed in Settings: the quality showed an old value, "Opening…" never went away, and scrolling the page could change the quality or language
- Fixed: starting FarHand again did not show the window while it was running as administrator
- It no longer says "Sent" while disconnected, and tells you right away that files can't be sent over P2P

## 1.8.1 (2026-12-25) — 접속이 끊기지 않게 · 보안 · Access stays on, security
- **서비스나 "로그인 화면부터 켜기" 를 쓰는 PC**: 업데이트한 뒤 첫 화면의 **서비스 업데이트** 를 한 번 눌러 주세요 (UAC). 보안 고침은 그때 적용됩니다.
- **실행 방식을 바꾼 뒤 원격 접속이 다음에 PC 를 켤 때까지 안 되던 문제**를 고쳤습니다. 포트를 다른 프로그램이 쓰고 있으면 기다렸다가 저절로 이어집니다
- **서비스 업데이트를 누르면 예전 설정으로 돌아가던 문제**: P2P 가 꺼지거나 코드가 바뀌고, 지운 기기가 다시 들어올 수 있고, 꺼 둔 "PIN 없이 바로 연결" 이 켜지기도 했습니다
- **밖에서 P2P 로 연결할 때**: 집에서 연결해 둔 폰은 PIN 을 다시 묻지 않습니다. 화질이나 모니터를 바꿀 때마다 데이터를 더 쓰던 것과, PC 쪽이 끊으면 화면이 멈춘 채로 있던 것도 고쳤습니다
- **기기를 지우면 바로 끊깁니다.** 예전에는 연결된 기기를 지워도 스스로 끊을 때까지 조작할 수 있었습니다
- **PC 의 끊기 단추**가 제대로 듣습니다. 예전에는 1초 뒤에 기기가 다시 붙었습니다. 다시 연결하려면 기기에서 **다시 연결** 을 누릅니다
- "로그인 화면부터 켜기" 를 쓰는데 설정에 "일반" 으로 보이고 끌 수도 없던 문제
- 앱이 있는 드라이브가 늦게 붙으면 로그인 화면부터 켜 두는 기능이 스스로 꺼지던 문제, 서비스를 바꾸다 실패하면 아무것도 켜져 있지 않던 문제
- 한 설정을 바꾸면 언어 같은 다른 설정이 예전 값으로 돌아가고 처음 설정이 자꾸 다시 뜨던 문제. 설정 파일이 깨지면 사본으로 되살립니다
- "PIN 없이 바로 연결" 을 켜도 PIN 을 묻던 문제
- **보안**: 서비스가 쓰는 FFmpeg 를 관리자만 바꿀 수 있는 폴더에 둡니다. PIN 을 넣기 전에는 큰 자료를 받지 않습니다

---
- **PCs that use the service or start from the sign-in screen**: after updating, press **Update service** once on the first page (UAC). The security fixes apply from then on.
- **Fixed: after changing how FarHand runs, remote access could stay off until the PC was restarted.** If another program uses the port, FarHand now waits and continues by itself
- **Fixed: Update service brought old settings back.** P2P could switch off or change its code, removed devices could get in again, and "Connect without a PIN" could turn itself on
- **From outside over P2P**: a phone paired at home is no longer asked for the PIN. Changing the quality or monitor no longer uses more and more data, and the picture no longer freezes when the PC ends the connection
- **Removing a device disconnects it at once.** A connected device used to keep control until it left by itself
- **The Disconnect button on the PC** works. Devices used to be back after a second. Press **Connect again** on the device to return
- Fixed: Settings showed "Normal" while FarHand started from the sign-in screen, and that could not be turned off
- Fixed: starting from the sign-in screen switched itself off when the drive with the app was late, and a failed service change left nothing running
- Fixed: changing one setting put others, such as the language, back to old values, and the first-run setup kept coming back. A damaged settings file is restored from a copy
- Fixed: the PIN was asked even with "Connect without a PIN" on
- **Security**: the service keeps FFmpeg in a folder only administrators can change. Nothing large is accepted before the PIN

## 1.8.0 (2026-12-25) — 자리 기억 · 붙여넣기 서랍 · 지켜보기 · Spots, a paste drawer and watching
- **서비스나 "로그인 화면부터 켜기" 를 쓰는 PC**: 업데이트한 뒤 첫 화면의 **서비스 업데이트** 를 한 번 눌러야 (UAC) 새 기능이 보입니다. 누르기 전에도 쓰던 연결은 그대로 됩니다. 옛 앱으로도 계속 연결됩니다.
- **자리 기억**: 확대해서 보던 곳을 기억해 두고 한 번 눌러 갑니다. 모니터가 달라도 되고, 집과 밖 어디서 연결해도 같은 목록이 보입니다.
- **붙여넣기 서랍** (클립보드 안): 자주 보내는 글을 넣어 두고 누르면 PC 의 커서 자리에 바로 붙습니다. 사진도 보낼 수 있습니다. 비밀번호처럼 보이는 글은 넣지 않고, 대신 **한 번만 보내기** 칸이 입력한 뒤 바로 지웁니다.
- **연결 살펴보기**: 메뉴 아래의 숫자 (fps · ms) 를 누르면 네트워크 · PC · 화면 만들기 · 이 기기 중 어디가 느린지와 할 일을 알려 줍니다.
- **지켜보기**: 화면의 한 부분을 네모로 고르면 바뀌거나 멈출 때 알려 줍니다 (내보내기 · 내려받기 · 설치). PC 가 그 부분만 견주고 그림은 저장하지 않습니다. 알림은 원격 화면이 열려 있을 때 오고, 연결이 끊기면 PC 가 이어서 지켜보다가 다시 연결할 때 알려 줍니다. PC 첫 화면에 보이고 거기서 끌 수 있습니다.
- **내 손짓** (제스처 방식): 내가 그린 획에 키 · 글 · 클릭 · 기다리기 · 자리를 차례로 묶습니다. 따라 하며 기록할 수 있고, 기록할 때 친 글자는 저장하지 않습니다. UAC · 잠금 화면에서는 실행하지 않습니다.
- **두 화면**: 모니터가 둘 이상이면 다른 모니터를 작게 함께 봅니다. 누르면 큰 화면과 바뀝니다.
- 🧪 실험실 (기본 꺼짐): **한 손 포인터** (엄지로 문질러 화면 전체를), **화면 되감기** (받은 화면의 마지막 30초를 메모리에서만 다시 보기)
- 고침: Android 앱에서 **파일 보내기** 를 눌러도 아무 일이 없던 문제
- 비밀번호 관리 앱이 "기록하지 말 것" 으로 표시한 클립보드는 'PC 클립보드 자동으로 받기' 로 보내지 않습니다

---
- **PCs that use the service or start from the sign-in screen**: after updating, press **Update service** once on the first page (UAC) to get the new features. Everything you already use works before that, and older apps can still connect.
- **Spots**: remember a zoomed place and go back with one tap, on any monitor. The same list shows whether you connect at home or from outside.
- **Paste drawer** (in Clipboard): keep texts you send often and tap one to paste it at the cursor on the PC. Pictures can be sent too. Text that looks like a password is not kept; **Send once** types it and clears it.
- **Connection check**: tap the numbers (fps, ms) under the menu to see what is slow (network, PC, making the picture or this device) and what to do.
- **Watch**: draw a box around a part of the screen and get told when it changes or stops moving (exports, downloads, installs). The PC compares only that part and saves no pictures. The alert comes while the remote screen is open; if the connection drops, the PC keeps watching and tells you when you reconnect. It is listed on the first page on the PC and can be stopped there.
- **My gestures** (gesture mode): tie keys, text, clicks, waits and spots to a stroke you draw. You can record by doing it once; text typed while recording is not kept. They do not run on UAC or the lock screen.
- **Two screens**: with two or more monitors, see another one small beside the main view. Tap to swap.
- 🧪 Labs (off by default): **one-hand pointer** (reach the whole screen with your thumb) and **rewind the screen** (the last 30 seconds received, in memory only)
- Fixed: **Send file** did nothing in the Android app
- Clipboard content that a password manager marks as private is no longer sent by "Receive the PC clipboard automatically"

## 1.7.2 (2026-12-25) — 설정을 바꾸면 창이 다시 열림 · The window comes back after a change
- 실행 방식이나 "로그인 화면부터 켜기" 를 바꾸면 창이 알림 영역으로 숨어 꺼진 것처럼 보이던 것을 고쳤습니다. 적용하는 동안 안내가 나오고, 창이 다시 열립니다

---
- Changing how FarHand runs, or starting it from the sign-in screen, used to hide the window in the notification area as if it had closed. It now says that the change is being applied and opens the window again

## 1.7.1 (2026-12-25) — 로그인 화면부터 켜 두기 수정 · Fix for starting at the sign-in screen
- **1.7.0 으로 업데이트한 뒤 원격 연결이 꺼지던 문제를 고쳤습니다.** 서비스나 "로그인 화면부터 켜기" 를 쓰는 PC 에서만 생겼습니다. 이미 꺼졌다면 첫 화면의 **로그인 화면부터 켜기 (UAC)** 를 한 번 눌러 주세요. 페어링한 기기는 그대로입니다
- 그 부분이 꺼져 있으면 알림으로 알려 주고, 도중에 멈추면 앱이 직접 연결을 받습니다

---
- **Fixed: remote access could switch itself off after updating to 1.7.0** on PCs that use the service or start from the sign-in screen. If it is already off, press **Start from the sign-in screen (UAC)** once on the first page. Paired devices stay as they are
- You now get a notification when that part is off, and if it stops while the app is running, the app takes connections itself

## 1.7.0 (2026-12-25) — 새 이름 FarHand · New name: FarHand
- **이름이 FarHand 로 바뀌었습니다** (옛 이름 RemoteNow). 설정과 기록은 그대로 이어집니다. 페어링한 기기, 인증서, 로그인 화면부터 켜 두는 설정도 그대로라서 다시 연결하지 않아도 됩니다. 옛 이름의 앱에서도 계속 연결됩니다.
- 관리자 서비스나 부팅 실행을 쓰고 있으면 업데이트하는 동안에도 원격 연결이 켜져 있습니다. 앱 첫 화면에 **서비스 업데이트** 단추가 보이면 눌러 주세요 (UAC 한 번).
- **새 아이콘 · 시작 화면 · 색**: 아이콘과 시작 애니메이션을 새로 그리고, 버튼과 강조 색을 맞췄습니다 (Windows · Android · 웹 화면).
- **업데이트한 뒤 다시 켜기**: 업데이트가 끝나면 앱을 다시 열지 고를 수 있습니다. Android 는 다시 여는 것이 막혀 있으면 알림으로 알려 줍니다.
- **명령줄** (Windows): `FarHand.exe status` 로 상태를 봅니다. `--json` 을 붙이면 다른 프로그램이 읽기 좋은 한 줄로 답합니다.
- 지금 쓰는 포트를 이 PC 의 다른 NAMU.LABS 앱에게 알려 줍니다 (서비스로 돌 때는 빼고).
- 관리자나 서비스로 쓰지 않으면 Windows 방화벽이 새 이름의 앱을 허용할지 한 번 물을 수 있습니다.

---
- **RemoteNow is now called FarHand.** Settings and history carry over, with your paired devices, the certificate and the start-at-sign-in-screen option, so nothing has to be paired again. Devices with the old app can still connect.
- If you use the administrator service or start-up at boot, remote access stays on during the update. When the first page shows **Update service**, press it (one UAC prompt).
- **New icon, start animation and colours** on Windows, Android and the web page.
- **Reopen after updating**: choose whether the app opens again when an update is finished. Android shows a notification when reopening is blocked.
- **Command line** (Windows): `FarHand.exe status` shows the state; add `--json` for a one-line answer that other programs can read.
- It tells other NAMU.LABS apps on this PC which port it uses (not while it runs as a service).
- If you don't run it as administrator or as a service, Windows Firewall may ask once whether to allow the app under its new name.

## 1.6.0 (2026-12-22) — 부팅 애니메이션 · Startup animation
- **앱을 켤 때 짧은 부팅 애니메이션**: 모니터가 그려지고 포인터가 들어와 연결됩니다. 이어서 로고 자리에서 원이 열리며 바로 앱 화면이 나옵니다 (약 1.5초)
- **끄기**: 설정 의 부팅 애니메이션 항목. 클릭하거나 키를 누르면 그때만 건너뜁니다. Windows 의 애니메이션 효과를 꺼 두었으면 나오지 않습니다
- **Android 앱**에도 같은 애니메이션과 끄기 스위치 (설정). 화면을 누르면 건너뜁니다

---
- **A short startup animation**: the monitor is drawn and the pointer slides in and connects, then a circle opens from the logo onto the app (about 1.5 s)
- **Turn it off** with the startup animation switch in Settings. Click or press a key to skip it once. It does not play when animation effects are off in Windows
- **The Android app** has the same animation and switch (in Settings). Tap the screen to skip it

## 1.5.0 (2026-12-22) — 앱 안에서 업데이트 · 깜빡임 고침 · In-app updates, flicker fixes
- **업데이트를 RemoteNow 안에서 끝냅니다**: 새 업데이트 창에서 달라진 점을 보고 '지금 업데이트' 를 누르면 받기 · 설치 · 다시 열기까지 합니다. 브라우저를 열지 않습니다. 설치하는 동안 원격 연결이 끊긴다는 점을 미리 알려 줍니다
- **페이지를 바꿀 때 깜빡이던 것 고침**: 예전에는 덜 그려진 화면이 최대 0.1초 동안 조각조각 보였습니다. 이제 다 그린 뒤 한 번에 바뀝니다
- **알림 영역 아이콘이 없어졌다 생기지 않음**: 탐색기가 다시 시작되거나 화면 배율이 바뀌어도 아이콘을 다시 넣고 (관리자 권한으로 켠 경우 포함), 끝낼 때 남는 유령 아이콘을 지웁니다

---
- **Updates finish inside RemoteNow**: the new update window shows what changed, then downloads, installs and reopens the app. No browser; tells you beforehand that remote connections drop while it installs
- **No more flicker when switching pages**: half-drawn pages used to show for up to 0.1 s; the new page now appears all at once
- **The notification area icon stays**: it is put back when Explorer restarts or the scale changes (also when running as administrator), and no ghost icon is left after exit

## 1.4.0 (2026-12-18)
- **P2P 직접 연결 (자체 VPN)** — 설정 › P2P 직접 연결 (기본 꺼짐, 켤 때 경고): 포트포워딩 · 서버 · 계정 없이 인터넷 너머에서 연결. 연결 신호만 공개 MQTT 중계(broker.emqx.io · broker.hivemq.com)를 거치고 연결 코드의 열쇠로 AES-GCM 암호화, 화면 · 입력은 WebRTC 로 기기와 PC 가 직접. PC 설정에 코드 · QR · 링크 · '새 코드'. 인터넷 너머 연결은 항상 PIN (또는 페어링) 필요.
  - 폰 앱: 같은 Wi-Fi 에서 한 번 연결하면 코드를 저장, 밖에서는 자동으로 P2P. 코드를 넣어 PC 추가.
  - 웹: https://kgy9948.github.io/RemoteNow/app/ 에서 코드를 넣거나 링크로 바로 (브라우저 어디서나).
  - Windows 의 '다른 PC 조작' 에 코드 · 링크를 넣어도 P2P 로.
- **UPnP** — 설정 › 인터넷에서 접속 (기본 꺼짐, 경고): 공유기에 포트를 자동으로 열고 바깥 주소를 보여 줌, 20분마다 갱신, 끄기 · 앱 종료 · 제거 때 닫음. CGNAT(사설 바깥 주소)면 알려 줌.
- **처음 설정** (PC · 폰): 이름 · PC 를 켤 때(로그인 화면부터) · 밖에서 접속(P2P · UPnP) · 보안(PIN 없이) · FFmpeg. 업데이트한 PC 에도 한 번 뜨고, 설정 › 처음 설정 다시.
- 연결 목록에 P2P 연결은 'P2P' 로 표시.

---

- **P2P direct connection (built-in VPN)** — Settings › P2P direct connection (off by default, warning): connect across the internet with no port forwarding, server or account. Only the setup passes a public MQTT relay (broker.emqx.io, broker.hivemq.com), AES-GCM encrypted with the connection code's key; screen and input go device↔PC directly over WebRTC. The PC shows the code, a QR, a link and 'New code'. Internet connections always need the PIN (or pairing).
  - Phone app: saves the code after one connection on the same Wi-Fi and uses P2P automatically when away; add a PC by code.
  - Web: https://kgy9948.github.io/RemoteNow/app/ — enter the code or open the link from any browser.
  - Windows 'Other PCs': a code or link opens over P2P too.
- **UPnP** — Settings › Access from the internet (off by default, warning): opens the router port automatically, shows the outside address, refreshes every 20 minutes and closes it when turned off, on exit and on uninstall. Tells you if the outside address is private (CGNAT).
- **First-run setup** (PC and phone): name, start at the sign-in screen, access from outside (P2P, UPnP), security (no PIN), FFmpeg. Shown once after updating too; Settings › Run setup again.
- P2P sessions show as 'P2P' in the connection list.

## 1.3.0 (2026-12-18)
- **PIN 없이 바로 연결** (설정 › 보안, 기본 꺼짐): 같은 Wi-Fi · Tailscale(사설 IP · 100.64/10)에서 오는 연결은 6자리 PIN 없이 바로 연결. 인터넷(공인 IP)은 그래도 PIN 필요. 켤 때 경고 창 두 번, 켜져 있는 동안 홈에 빨간 경고, 폰 · 브라우저도 연결 전에 경고.
- **기기 기억 고침**: '서비스 업데이트' · 실행 방식을 다시 등록하면 서비스 쪽에서 페어링한 기기 목록을 사용자 설정으로 덮어써, 업데이트할 때마다 폰이 PIN 을 다시 묻던 문제. 이제 두 쪽 기기 목록을 합치고, 서비스 쪽 인증서도 그대로 둡니다 (지문이 바뀌지 않음).
- **PC 를 켤 때**: 홈에 'PC 를 켜면 로그인 화면부터 자동 실행' 상태를 보여 주고, 설정에 같은 이름의 스위치(UAC 한 번)를 만들었습니다. 등록만 되어 있고 실제로 돌지 않으면(파일이 지워짐 등) 빨간 경고와 '부팅 실행 복구 (UAC)' 버튼.
- 폰 앱 1.3.0: PC 를 길게 눌러 **'켜지면 바로 연결'** — PC 가 켜지고 로그인 화면에서 RemoteNow 가 뜨면 바로 연결 (최대 6분). '깨우기' 뒤에도 자동으로 기다렸다가 연결.

---

- **Connect without a PIN** (Settings › Security, off by default): connections from the same Wi-Fi or Tailscale (private IPs · 100.64/10) skip the 6-digit PIN. The internet (public IPs) still needs a PIN. Two warnings when turning it on, a red warning on Home while it is on, and the phone/browser warns before connecting.
- **Remembered devices fixed**: 'Update service' or re-registering the run mode overwrote the service's paired devices with the user settings, so phones had to enter the PIN after every update. Both lists are now merged and the service's certificate is kept (the fingerprint no longer changes).
- **When the PC turns on**: Home shows whether RemoteNow starts at the sign-in screen, with a matching switch in Settings (one UAC prompt). If it is registered but not actually running (files removed etc.), a red warning and a 'Repair start at boot (UAC)' button.
- Phone app 1.3.0: long-press a PC → **'Connect when it turns on'** — connects as soon as the PC is on and RemoteNow is up at the sign-in screen (up to 6 minutes). 'Wake' now waits and connects automatically too.

## 1.2.1 (2026-12-18)
- 업데이트 확인이 사이트의 releases.json 을 먼저 읽어 GitHub 요청 한도(403)에 덜 걸립니다.
- 폰 앱도 1.2.1 로 맞췄습니다 (코드는 그대로). 1.2.0 폰에 새 버전 안내가 되풀이되던 문제를 막습니다.

---

- Update checks read the site's releases.json first, so they hit GitHub's rate limit (403) less often.
- The phone app is 1.2.1 too (no code change), so 1.2.0 phones no longer get the same update notice again and again.

## 1.2.0 (2026-12-18)
- 🧪 **실험실 2차** (모두 기본 꺼짐). ⚙ 표시는 시스템 설정을 잠시 바꾸는 기능으로, 켤 때 무엇을 바꾸는지 · 생길 수 있는 문제 · 되돌리는 법을 보여 주고 '이해했고 켭니다' 를 눌러야 켜집니다. 바꾸기 전 값을 먼저 저장해 두었다가 정확히 원래대로 되돌립니다.
  - PC — *원격 연결 중 PC 절전 · 화면 꺼짐 막기* (전원 요청만, 시스템 값은 그대로).
  - PC ⚙ — *원격 연결 중 Windows 애니메이션 끄기*: 창 최소화/최대화 · 창 안 · 메뉴 · 콤보 상자 · 툴팁 애니메이션, 메뉴 선택 흐리기, 목록 부드러운 스크롤 (SystemParametersInfo, 지금 로그인 세션에만). 화면 변화가 줄어 덜 밀리고 데이터를 덜 씁니다.
  - PC ⚙ — *원격 연결 중 Wi-Fi 절전 끄기*: 지금 전원 계획의 '무선 어댑터 설정 › 절전 모드' (전원 연결 · 배터리) 를 최대 성능으로.
  - PC 의 ⚙ 기능은 원격 조작 연결이 있을 때만 바꾸고, 연결이 모두 끝나면(5초 뒤) · 끄면 · **설정 › 실험실 › 모두 되돌리기** · 앱을 지울 때 되돌립니다. 앱이 강제로 끝났으면 다음에 켤 때 되돌립니다 (`RemoteNow.exe --revert-labs` 로 직접 되돌릴 수도 있음).
  - Android — *원격 화면을 최고 주사율로* (이 앱 창에만).
  - Android ⚙ — *조작 중 Wi-Fi 저지연 모드* (원격 화면이 보이는 동안 Wi-Fi 저지연 잠금).
  - Android ⚙ — *조작 중 시스템 애니메이션 끄기*: 원격 화면이 보이는 동안 window_animation_scale · transition_animation_scale · animator_duration_scale 을 0 으로 (PC 에서 adb 로 WRITE_SECURE_SETTINGS 권한을 한 번 줘야 함 · 방법과 명령 복사를 앱이 안내). 실험실 창에 **모두 되돌리기** 버튼.

---

- 🧪 **Labs, round 2** (all off by default). ⚙ marks features that change system settings for a while: turning one on shows what it changes, possible problems and how to undo it, and you must press 'I understand, turn it on'. The previous values are saved first and put back exactly.
  - PC — *Keep this PC awake during remote sessions* (a power request only; no system value changes).
  - PC ⚙ — *Turn off Windows animations during remote sessions*: minimize/maximize, in-window, menu, combo box and tooltip animations, menu selection fade and smooth list scrolling (SystemParametersInfo, current sign-in session only). Less of the screen changes, so it lags less and uses less data.
  - PC ⚙ — *Turn off Wi-Fi power saving during remote sessions*: the active power plan's 'Wireless Adapter Settings › Power Saving Mode' (plugged in and on battery) set to Maximum performance.
  - PC ⚙ features change settings only while a device is controlling the PC and restore them when all sessions end (after 5 seconds), when turned off, with **Settings › Labs › Revert all**, or on uninstall. If the app was killed, they are restored on its next start (or run `RemoteNow.exe --revert-labs`).
  - Android — *Remote screen at the highest refresh rate* (this app's window only).
  - Android ⚙ — *Wi-Fi low-latency mode while controlling* (a Wi-Fi low-latency lock while the remote screen is shown).
  - Android ⚙ — *Turn off system animations while controlling*: window_animation_scale, transition_animation_scale and animator_duration_scale set to 0 while the remote screen is shown (needs the WRITE_SECURE_SETTINGS permission granted once from a PC with adb; the app shows how and copies the command). A **Revert all** button in the Labs dialog.

## 1.1.0 (2026-12-18)
- **PC 전원 메뉴**: 원격 화면의 '전원' 에서 PC 잠그기 · 로그아웃 · 절전 · 다시 시작 · 끄기 (누를 때마다 한 번 더 확인).
- **PC 에서 파일 받기**: PC 탐색기에서 파일을 복사(Ctrl+C)하고 기기에서 '파일 받기' 를 누르면 목록이 뜨고 하나씩 받습니다. 받기 주소는 파일마다 추측할 수 없는 일회성 주소(10분). Android 앱은 PC 인증서 지문을 확인하며 다운로드/RemoteNow 에 저장.
- **깨우기 (Wake-on-LAN)**: 한 번 연결한 PC 는 MAC 주소를 기억해, 꺼져 있거나 절전 중일 때 Android 앱(PC 길게 누르기)과 Windows 클라이언트(다른 PC 조작 › 저장된 PC)에서 켤 수 있습니다.
- **스크린샷**: 지금 원격 화면을 원본 해상도 PNG 로 저장 (Android 앱은 사진/RemoteNow, 브라우저 · Windows 클라이언트는 다운로드).
- **보기 전용**: 켜면 화면만 보고 마우스 · 키보드 · 터치는 PC 로 보내지 않습니다 (화면 왼쪽 위에 표시).
- **Android 앱 자체 업데이트**: 앱이 GitHub 릴리스에서 새 버전을 확인해(하루 한 번 자동, 끌 수 있음 · '업데이트 확인' 으로 직접) 변경 내용을 보여 주고, APK 를 받으며 진행률 · 크기를 확인한 뒤 설치 프로그램에 넘깁니다.
- 🧪 **실험실** (모두 기본 꺼짐, 불안정할 수 있음): 원격 화면 설정 — *자동 화질* (화면이 밀리거나 응답이 느리면 화질을 낮추고 안정되면 올림), *PC 클립보드 자동으로 받기*. PC 설정 — *원격 연결이 끝나면 PC 잠그기* (켤 때 확인), *화면이 그대로면 프레임 보내지 않기*. Android 앱 — *볼륨 키로 클릭* (올림 = 왼쪽, 내림 = 오른쪽, 누르고 있으면 끌기).
- Android 앱에서 확인 창(페어링 지우기 등)이 뜨지 않던 문제 수정, 빠져 있던 영어 문구 보충.

---

- **PC power menu**: lock, sign out, sleep, restart or shut down the PC from 'Power' in the remote screen (each asks once more).
- **Get files from the PC**: copy files in File Explorer on the PC (Ctrl+C), tap 'Get files' on the device and download them one by one. Each file gets an unguessable one-time link (10 minutes). The Android app checks the PC's certificate fingerprint and saves to Download/RemoteNow.
- **Wake-on-LAN**: PCs you have connected to once remember their MAC address, so you can wake a PC that is off or asleep from the Android app (long-press the PC) or the Windows client (Other PCs › Saved PCs).
- **Screenshot**: save the remote screen as a full-resolution PNG (Android app: Pictures/RemoteNow; browser and Windows client: downloads).
- **View only**: watch without sending mouse, keyboard or touch input to the PC (shown at the top left).
- **Android app self-update**: the app checks GitHub releases for a new version (automatically once a day, can be turned off, or with 'Check for updates'), shows the notes, downloads the APK with progress and a size check, and hands it to the package installer.
- 🧪 **Labs** (all off by default, may be unstable): remote screen settings — *Auto quality* (lowers quality when the screen lags or the connection is slow, raises it when stable) and *Receive the PC clipboard automatically*. PC settings — *Lock this PC when remote sessions end* (asks before turning on) and *Skip frames while the screen is still*. Android app — *Volume keys click* (up = left, down = right, hold to drag).
- Fix confirmation dialogs (such as forgetting the pairing) not appearing in the Android app; fill in missing English text.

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
