'use strict';
// RemoteNow 웹 클라이언트 — 브라우저 · 안드로이드 앱(WebView) · Windows 클라이언트(WebView2) 공통.
// 화면: WebSocket 으로 H.264 접근 단위(AU)를 받아 WebCodecs 로 디코딩 → canvas.
// 입력 방식: 터치 마우스(누른 곳을 클릭) · 터치(진짜 터치 입력) · 트랙패드(상대 이동) · 제스처(획 · 기울기).
(() => {
const $ = id => document.getElementById(id);
const Q = new URLSearchParams(location.search);
const CLIENT = Q.get('client') || 'web';

// ── 언어 ──
const EN = {
  '기기 이름':'Device name','PC 화면의 PIN (6자리)':'PIN shown on the PC (6 digits)','연결':'Connect','PIN 은 그 PC 의 FarHand 창 › 이 PC 에 있습니다.':'The PIN is in FarHand on that PC › This PC.',
  '터치 마우스':'Touch mouse','터치':'Touch','트랙패드':'Trackpad','제스처':'Gesture','키보드':'Keyboard','특수 키':'Keys','소리':'Sound','클립보드':'Clipboard','파일 보내기':'Send file','마우스 잠금':'Lock mouse','전체 화면':'Full screen','설정':'Settings','끊기':'Disconnect',
  '기본 화질':'Default quality','낮음 (데이터 절약)':'Low (save data)','보통':'Medium','높음':'High','최고 (원본)':'Max (native)',
  '트랙패드 클릭':'Trackpad click','손가락 수 (1개 = 왼쪽, 2개 = 오른쪽, 3개 = 가운데)':'Finger count (1 = left, 2 = right, 3 = middle)','화면 좌우 (왼쪽 절반 = 왼쪽 클릭, 오른쪽 절반 = 오른쪽 클릭)':'Screen halves (left half = left click, right half = right click)',
  '트랙패드 속도':'Trackpad speed','스크롤 방향':'Scroll direction','자연스럽게 (터치처럼)':'Natural (like touch)','마우스 휠처럼':'Like a mouse wheel','길게 누르면 오른쪽 클릭':'Long press = right click',
  '에어 마우스 (기울여서 커서 이동)':'Air mouse (tilt to move)','에어 마우스 감도':'Air mouse speed','에어 마우스 방향 뒤집기':'Invert air mouse','화면 늘리기 (두 손가락으로 확대 · 이동)':'Zoom view (two-finger pinch · pan)',
  '이 기기 페어링 지우기':'Forget this pairing','닫기':'Close','여기에 쓴 글을 PC 클립보드로 보내거나, PC 클립보드 내용을 가져옵니다.':'Send this text to the PC clipboard, or fetch the PC clipboard.',
  'PC 로 보내기':'Send to PC','PC 에서 가져오기':'Get from PC','입력하기 (타이핑)':'Type it','왼쪽':'Left','오른쪽':'Right','스크롤':'Scroll','작업 관리자':'Task Manager',
  '이 브라우저는 화면 디코딩(WebCodecs)을 지원하지 않습니다. 최신 Chrome · Edge · 삼성 인터넷이나 FarHand 앱을 쓰세요.':'This browser cannot decode the screen (no WebCodecs). Use a recent Chrome, Edge, Samsung Internet or the FarHand app.',
  'PIN 이 틀렸습니다.':'Wrong PIN.','PIN 이 만료되어 새로 만들었습니다. PC 화면의 새 PIN 을 넣으세요.':'The PIN expired and a new one was made. Enter the new PIN from the PC.','너무 많이 틀려서 1분 동안 잠겼습니다.':'Too many wrong PINs: locked for 1 minute.','연결하지 못했습니다: ':'Could not connect: ',
  '연결 중…':'Connecting…','다시 연결 중…':'Reconnecting…','화면을 기다리는 중…':'Waiting for the screen…','PC 에 FFmpeg 가 없어 화면을 보낼 수 없습니다. PC 의 FarHand 홈에서 FFmpeg 를 받으세요.':'The PC has no FFmpeg, so it cannot send the screen. Get FFmpeg on the PC (FarHand › This PC).',
  'UAC · 잠금 화면 (보안 데스크톱) — 이 PC 의 FarHand 가 서비스 모드가 아니라서 보거나 조작할 수 없습니다.':'UAC / lock screen (secure desktop) — FarHand on this PC is not in service mode, so it cannot be seen or controlled.',
  '보안 데스크톱 (UAC · 잠금 화면)':'Secure desktop (UAC · lock screen)','일반 권한: 관리자 권한 창은 조작되지 않습니다':'Normal rights: elevated windows cannot be controlled','관리자 권한':'Administrator','서비스 (SYSTEM)':'Service (SYSTEM)',
  'PC 클립보드로 보냈습니다':'Sent to the PC clipboard','보냄: ':'Sent: ','보내는 중 ':'Sending ','보내지 못함: ':'Failed: ','PC 의 다운로드\\FarHand 폴더에 저장됩니다':'Saved in Downloads\\FarHand on the PC',
  '소리 켬':'Sound on','소리 끔':'Sound off','이 기기의 페어링을 지울까요? 다시 연결하려면 PIN 이 필요합니다.':'Forget this pairing? You will need a PIN to connect again.',
  '↑ 작업 보기':'↑ Task view','↓ 바탕 화면':'↓ Desktop','← 뒤로':'← Back','→ 앞으로':'→ Forward','↓→ 창 전환':'↓→ Switch window','↑← 복사':'↑← Copy','↑→ 붙여넣기':'↑→ Paste','두 손가락 ↔ 탭 전환':'2 fingers ↔ switch tab','세 손가락 ↕ 볼륨':'3 fingers ↕ volume','누르고 끌기 = 커서 이동 · 탭 = 클릭':'drag = move cursor · tap = click',
  '에어 마우스를 쓰려면 기울기 센서 권한이 필요합니다':'The air mouse needs motion-sensor permission','기울기 센서가 없습니다':'No motion sensor',
  '페어링이 지워졌거나 만료되었습니다. 다시 PIN 을 넣으세요.':'The pairing was removed or expired. Enter a PIN again.',
  '앱 키보드':'App keyboard','앱 키보드 (꾹 누르면 반복 · Shift · Ctrl 등은 한 번 = 다음 키에만, 꾹 = 고정)':'App keyboard (hold to repeat · Shift, Ctrl etc.: tap = next key only, hold = lock)','앱 키보드 불투명도':'App keyboard opacity','앱 키보드 크기':'App keyboard size',
  '화면 깜빡임이 있으면: 소프트웨어 디코딩':'If the screen flickers: software decoding','메뉴 위치 처음으로':'Reset menu position','화면 깜빡임을 줄이려고 소프트웨어 디코딩으로 바꿨습니다':'Switched to software decoding to reduce flicker',
  '파일 받기':'Get files','스크린샷':'Screenshot','보기 전용':'View only','전원':'Power','PC 전원':'PC power','잠그기':'Lock','로그아웃':'Sign out','절전':'Sleep','다시 시작':'Restart','끄기':'Shut down','취소':'Cancel','확인':'OK','새로 고침':'Refresh',
  "끄거나 절전한 PC 는 앱의 PC 목록에서 '깨우기' 로 켤 수 있습니다 (Wake-on-LAN 을 지원하는 PC · 같은 네트워크).":"A PC that is shut down or asleep can be woken from the PC list in the app with 'Wake' (Wake-on-LAN capable PC, same network).",
  'PC 에서 파일 받기':'Get files from the PC',"PC 에서 받을 파일을 탐색기에서 복사(Ctrl+C)한 뒤 '새로 고침' 을 누르세요.":"Copy the files on the PC in File Explorer (Ctrl+C), then tap 'Refresh'.",
  'PC 클립보드에 복사한 파일이 없습니다.':'No files are copied on the PC.','폴더 {0}개는 받을 수 없어 뺐습니다 (파일만 됨).':'{0} folder(s) skipped (files only).','받기':'Get','받는 중: ':'Downloading: ',
  '이 PC 를 잠글까요?':'Lock this PC?','이 PC 에서 로그아웃할까요? 저장하지 않은 작업은 사라질 수 있습니다.':'Sign out of this PC? Unsaved work may be lost.','이 PC 를 절전 모드로 바꿀까요? 연결이 끊깁니다.':'Put this PC to sleep? The connection will end.',
  '이 PC 를 다시 시작할까요? 저장하지 않은 작업은 사라질 수 있습니다.':'Restart this PC? Unsaved work may be lost.','이 PC 를 끌까요? 저장하지 않은 작업은 사라질 수 있습니다. 다시 켜려면 Wake-on-LAN 이나 PC 앞의 전원 버튼이 필요합니다.':'Shut down this PC? Unsaved work may be lost. Turning it back on needs Wake-on-LAN or the power button.',
  '보냄: 잠그기':'Sent: lock','보냄: 로그아웃':'Sent: sign out','보냄: 절전':'Sent: sleep','보냄: 다시 시작':'Sent: restart','보냄: 끄기':'Sent: shut down',
  '보기 전용 켬 — 화면만 보고 조작은 PC 로 보내지 않습니다':'View only on — input is not sent to the PC','보기 전용 끔':'View only off','스크린샷을 저장했습니다':'Screenshot saved','스크린샷을 저장하지 못했습니다':'Could not save the screenshot',
  '실험실':'Labs','실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요.':'Experimental features may be unstable, change or disappear without notice. Turn them off if something goes wrong.',
  '자동 화질':'Auto quality','화면이 밀리거나 응답이 느리면 화질을 낮추고, 안정되면 다시 올립니다.':'Lowers the quality when the screen lags or the connection is slow, and raises it again once stable.',
  'PC 클립보드 자동으로 받기':'Receive the PC clipboard automatically','PC 에서 글을 복사하면 이 기기 클립보드에도 자동으로 복사합니다.':'Text you copy on the PC is copied to this device\'s clipboard too.',
  'PC 클립보드를 받았습니다':'Got the PC clipboard',
  '연결을 끝냈습니다.':'Disconnected.','PC 와 연결이 끊겨 있어 보내지 못했습니다':'Not sent: the PC is not connected right now','보기 전용에서는 입력할 수 없습니다':'Typing is off in view only','밖에서 P2P 로 연결했을 때는 파일을 주고받을 수 없습니다. 같은 Wi-Fi 나 Tailscale 로 연결해 주세요.':'Files cannot be sent over P2P from outside. Connect over the same Wi-Fi or Tailscale.',
  'PC 에서 연결을 끊었습니다.':'The PC ended the connection.','다시 연결':'Connect again',
  'P2P 연결 중…':'Connecting P2P…','포트포워딩 없이 인터넷 너머의 PC 에 연결합니다.':'Connect to a PC across the internet without port forwarding.','P2P 연결 코드 (또는 링크)':'P2P connection code (or link)','코드는 PC 의 FarHand › 설정 › P2P 직접 연결 에 있습니다.':'The code is in FarHand on the PC › Settings › P2P direct connection.','코드가 올바르지 않습니다.':'That code is not valid.',
  'P2P 직접 연결을 켜 두면 밖에서도 연결됩니다':'Turn on P2P direct connection to connect from outside too','PC 가 답하지 않습니다 (PC 가 꺼져 있거나 P2P 가 꺼져 있음)':'The PC did not answer (it is off or P2P is off)','P2P 로 연결하지 못했습니다 (두 쪽 모두 엄격한 NAT 일 수 있음)':'Could not connect P2P (both sides may be behind strict NAT)','P2P 연결 시간 초과':'P2P connection timed out',
  '⚠ 이 PC 는 PIN 없이 연결하도록 설정되어 있습니다. 같은 Wi-Fi · Tailscale 의 누구든 이 PC 를 조작할 수 있는 상태입니다. 이 기기를 PIN 없이 연결할까요?':'⚠ This PC is set to connect without a PIN. Anyone on the same Wi-Fi or Tailscale can control it right now. Connect this device without a PIN?','자동 화질: ':'Auto quality: ','이 PC 는 이 기능을 지원하지 않습니다. PC 의 FarHand 를 업데이트하세요.':'This PC does not support this. Update FarHand on the PC.'
};
const requestedLanguage = Q.get('lang');
const LANG = requestedLanguage === 'ko' || requestedLanguage === 'en' ? requestedLanguage :
  (localStorage.rn_lang || navigator.language || 'ko').toLowerCase().startsWith('ko') ? 'ko' : 'en';
const T = s => LANG === 'en' && EN[s] ? EN[s] : s;
document.documentElement.lang = LANG;
for (const el of document.querySelectorAll('[data-t]')) el.textContent = T(el.dataset.t);
for (const el of document.querySelectorAll('[data-t-ph]')) el.placeholder = T(el.dataset.tPh);
for (const el of document.querySelectorAll('[title]')) el.title = T(el.title);
if (CLIENT === 'android') $('fullBtn').hidden = true;   // 앱이 이미 전체 화면

// ── 설정 (이 기기) ──
const S = Object.assign({ mode: matchMedia('(pointer: coarse)').matches ? 'touchmouse' : 'touchmouse', tpClick: 'fingers', tpSpeed: 1.8, scrollDir: 'natural', longRight: true, airOn: false, airSpeed: 1, airInvert: false, zoomOn: true, q: '', mon: -1, kbOpacity: 0.85, kbScale: 1, swDecode: false, barX: null, barY: null, viewOnly: false, 'lab.autoQuality': false, 'lab.clipSync': false },
  JSON.parse(localStorage.rn_set || '{}'));
const save = () => localStorage.rn_set = JSON.stringify(S);
// more.js (자리 · 서랍 · 살펴보기 · 지켜보기 · 손짓 · 두 화면 · 되감기) 가 채우는 고리. 비어 있어도 앱은 그대로 돈다
const X = {}; let features = new Set();
const hook = (name, ...a) => { try { return X[name] && X[name](...a); } catch (e) { console.warn(name, e); } };

// ── P2P 직접 연결 (포트포워딩 · 서버 없이). 주소 #p2p=<연결 코드> 로 열면 WebRTC 데이터 채널로 PC 에 붙는다 ──
// 신호는 공개 MQTT 중계(broker.emqx.io · broker.hivemq.com, WebSocket)로 주고받되 AES-GCM(연결 코드의 키)으로 암호화. 데이터 채널 메시지는 16KB 조각 (첫 바이트 1=바이너리 · 2=뒤에 더 있음)
const P2P = (location.hash.match(/p2p=([\w\-]+\.[\w\-]+)/) || [])[1] || '';
const TK = P2P ? 'rn_token_' + P2P.split('.')[0] : 'rn_token';
let p2pPc = null, p2pInfo = null, p2pN = 0;
const ub64 = s => Uint8Array.from(atob(s.replace(/-/g, '+').replace(/_/g, '/') + '==='.slice((s.length + 3) % 4)), c => c.charCodeAt(0));
const b64u = b => btoa(String.fromCharCode(...new Uint8Array(b))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
async function p2pKeys() {
  const [room, k] = P2P.split('.');
  const topic = 'namu/rn/' + b64u(await crypto.subtle.digest('SHA-256', ub64(room))).slice(0, 22);
  const key = await crypto.subtle.importKey('raw', ub64(k), 'AES-GCM', false, ['encrypt', 'decrypt']);
  return { topic, key };
}
async function seal(key, text) { const iv = crypto.getRandomValues(new Uint8Array(12)); const ct = new Uint8Array(await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, key, new TextEncoder().encode(text))); const out = new Uint8Array(12 + ct.length); out.set(iv); out.set(ct, 12); return b64u(out); }
async function unseal(key, s) { const b = ub64(s); return new TextDecoder().decode(await crypto.subtle.decrypt({ name: 'AES-GCM', iv: b.slice(0, 12) }, key, b.slice(12))); }
let p2pBusy = null;
/** 이미 붙어 있으면 그대로, 아니면 (한 번에 하나만) 새로 붙음 */
function p2pConnect() {
  if (p2pPc && p2pPc.connectionState === 'connected') return Promise.resolve();
  return p2pBusy || (p2pBusy = p2pConnect0().catch(e => { p2pBusy = null; throw e; }));
}
async function p2pConnect0() {
  const { topic, key } = await p2pKeys();
  const id = b64u(crypto.getRandomValues(new Uint8Array(9)));
  const pc = new RTCPeerConnection({ iceServers: [{ urls: 'stun:stun.l.google.com:19302' }, { urls: 'stun:stun.cloudflare.com:3478' }] });
  const keep = pc.createDataChannel('ctl');   // SCTP 협상 + 5초마다 작은 신호 (아무것도 안 주고받으면 연결이 끊기지 않게)
  keep.onopen = () => { const iv = setInterval(() => { if (keep.readyState !== 'open') return clearInterval(iv); try { keep.send(new Uint8Array([0])); } catch { } }, 5000); };
  await pc.setLocalDescription(await pc.createOffer());
  await new Promise(res => { if (pc.iceGatheringState === 'complete') return res(); pc.onicegatheringstatechange = () => pc.iceGatheringState === 'complete' && res(); setTimeout(res, 3000); });
  // 답 주제를 먼저 구독하고 나서 offer 를 보낸다
  let answer = null;
  const mq = await mqttOpen();
  try {
    const got = new Promise(res => { mq.onmsg = async (tp, msg) => { if (tp !== topic + '/' + id) return; try { const a = JSON.parse(await unseal(key, msg)); if (a.t === 'answer') res(a); } catch { } }; });
    mq.sub(topic + '/' + id);
    await new Promise(r => setTimeout(r, 300));
    mq.pub(topic, await seal(key, JSON.stringify({ t: 'offer', id, sdp: pc.localDescription.sdp, at: Math.floor(Date.now() / 1000) })));
    answer = await Promise.race([got, new Promise(r => setTimeout(() => r(null), 20000))]);
  } finally { mq.close(); }
  if (!answer) { pc.close(); throw new Error(T('PC 가 답하지 않습니다 (PC 가 꺼져 있거나 P2P 가 꺼져 있음)')); }
  await pc.setRemoteDescription({ type: 'answer', sdp: answer.sdp });
  await new Promise((res, rej) => { const ok = () => pc.connectionState === 'connected' ? res() : pc.connectionState === 'failed' ? rej(new Error(T('P2P 로 연결하지 못했습니다 (두 쪽 모두 엄격한 NAT 일 수 있음)'))) : 0; pc.onconnectionstatechange = ok; ok(); setTimeout(() => rej(new Error(T('P2P 연결 시간 초과'))), 20000); });
  p2pPc = pc; p2pInfo = answer; p2pBusy = null;
  pc.addEventListener('connectionstatechange', () => { if (pc.connectionState === 'failed' || pc.connectionState === 'closed') { p2pPc = null; } });
}
/** 아주 작은 MQTT 3.1.1 (WebSocket, QoS 0): 연결 · 구독 · 보내기 */
const MQTT_BROKERS = ['wss://broker.emqx.io:8084/mqtt', 'wss://broker.hivemq.com:8884/mqtt'];
async function mqttOpen() {
  const enc = new TextEncoder(), dec = new TextDecoder();
  const str = s => { const b = enc.encode(s); return [b.length >> 8, b.length & 255, ...b]; };
  const pkt = (h, body) => { const len = []; let n = body.length; do { let d = n % 128; n = Math.floor(n / 128); if (n > 0) d |= 128; len.push(d); } while (n > 0); return new Uint8Array([h, ...len, ...body]); };
  let last;
  for (const url of MQTT_BROKERS) {
    try {
      const ws = new WebSocket(url, 'mqtt'); ws.binaryType = 'arraybuffer';
      await new Promise((res, rej) => { ws.onopen = res; ws.onerror = () => rej(new Error('mqtt ' + url)); setTimeout(() => rej(new Error('mqtt timeout')), 8000); });
      const m = { onmsg: null, pid: 1, ws };
      let buf = new Uint8Array(0), connack;
      const acked = new Promise(r => connack = r);
      ws.onmessage = e => {
        const add = new Uint8Array(e.data); const nb = new Uint8Array(buf.length + add.length); nb.set(buf); nb.set(add, buf.length); buf = nb;
        while (buf.length >= 2) {
          let mul = 1, len = 0, i = 1, d; do { if (i >= buf.length) return; d = buf[i++]; len += (d & 127) * mul; mul *= 128; } while (d & 128);
          if (buf.length < i + len) return;
          const type = buf[0] & 0xF0, body = buf.slice(i, i + len); buf = buf.slice(i + len);
          if (type === 0x20) connack(body[1] === 0);
          if (type === 0x30 && m.onmsg) { const tl = (body[0] << 8) | body[1]; m.onmsg(dec.decode(body.slice(2, 2 + tl)), dec.decode(body.slice(2 + tl))); }
        }
      };
      ws.send(pkt(0x10, [0, 4, 77, 81, 84, 84, 4, 2, 0, 60, ...str('rnw-' + b64u(crypto.getRandomValues(new Uint8Array(9))))]));
      if (!await Promise.race([acked, new Promise(r => setTimeout(() => r(false), 8000))])) { ws.close(); throw new Error('mqtt connack'); }
      m.sub = topic => ws.send(pkt(0x82, [m.pid >> 8, m.pid++ & 255, ...str(topic), 0]));
      m.pub = (topic, payload) => ws.send(pkt(0x30, [...str(topic), ...enc.encode(payload)]));
      m.close = () => { try { ws.send(new Uint8Array([0xE0, 0])); ws.close(); } catch { } };
      return m;
    } catch (e) { last = e; }
  }
  throw last || new Error('mqtt');
}
/** 데이터 채널 하나를 WebSocket 처럼 */
class DcSocket {
  constructor(label) {
    this.readyState = 0; this.binaryType = 'arraybuffer'; this.parts = [];
    // P2P 가 끊겨 있으면: 이 소켓은 바로 닫힘으로 알리고(앱이 다시 연결을 시도) 뒤에서 다시 붙는다
    if (!p2pPc || p2pPc.connectionState !== 'connected') { this.readyState = 3; this.dc = { send() { }, close() { }, bufferedAmount: 0 }; p2pConnect().catch(() => { }); setTimeout(() => this.onclose && this.onclose({}), 1500); return; }
    const dc = this.dc = p2pPc.createDataChannel(label + (++p2pN), { ordered: true }); dc.binaryType = 'arraybuffer';
    dc.onopen = () => { this.readyState = 1; this.onopen && this.onopen(); };
    dc.onclose = () => this.end();
    dc.onerror = e => { this.onerror && this.onerror(e); };
    dc.onmessage = e => {
      const u = new Uint8Array(e.data); if (u[0] & 4) { try { dc.close(); } catch { } this.end(); return; }   // PC 쪽이 이 채널을 끝냄
      this.parts.push(u.subarray(1)); if (u[0] & 2) return;
      let n = 0; for (const p of this.parts) n += p.length; const all = new Uint8Array(n); let o = 0; for (const p of this.parts) { all.set(p, o); o += p.length; } this.parts = [];
      this.onmessage && this.onmessage({ data: (u[0] & 1) ? all.buffer : new TextDecoder().decode(all) });
    };
  }
  get bufferedAmount() { return this.dc.bufferedAmount; }
  send(d) {
    const bin = typeof d !== 'string' ? 1 : 0;
    const b = bin ? new Uint8Array(d instanceof ArrayBuffer ? d : d.buffer.slice(d.byteOffset, d.byteOffset + d.byteLength)) : new TextEncoder().encode(d);
    for (let off = 0; off < b.length || off === 0; off += 16000) {
      const n = Math.min(16000, b.length - off); const m = new Uint8Array(n + 1); m[0] = bin | (off + n < b.length ? 2 : 0); m.set(b.subarray(off, off + n), 1); this.dc.send(m);
      if (!b.length) break;
    }
  }
  end() { if (this.readyState === 3) return; this.readyState = 3; this.onclose && this.onclose({}); }
  close() { try { if (this.dc.readyState === 'open') this.dc.send(new Uint8Array([4])); this.dc.close(); } catch { } }
}
let token = localStorage[TK] || '';
// 앱(Android · Windows 클라이언트)은 PC 인증서 지문별로 토큰을 보관한다. 브라우저 저장소는 주소(IP)마다 따로라서,
// 같은 PC 에 다른 IP(내부망 ↔ VPN)로 붙으면 토큰이 없어 보이기 때문
const nativeP2p = c => { try { if (window.RNAndroid && RNAndroid.setP2p) RNAndroid.setP2p(c); } catch { } };
const nativeSet = t => { try { if (window.RNAndroid && RNAndroid.setToken) RNAndroid.setToken(t || ''); else if (CLIENT === 'win' && window.chrome && chrome.webview) chrome.webview.postMessage('token:' + (t || '')); } catch { } };
const nativeGet = () => new Promise(res => {
  try {
    if (window.RNAndroid && RNAndroid.getToken) return res(RNAndroid.getToken() || '');
    if (CLIENT === 'win' && window.chrome && chrome.webview) {
      const h = e => { if (typeof e.data === 'string' && e.data.startsWith('token=')) { chrome.webview.removeEventListener('message', h); res(e.data.slice(6)); } };
      chrome.webview.addEventListener('message', h); chrome.webview.postMessage('token?');
      return setTimeout(() => { chrome.webview.removeEventListener('message', h); res(''); }, 800);
    }
  } catch { }
  res('');
});

const isWin = () => CLIENT === 'win' && window.chrome && chrome.webview;
// 깨우기(Wake-on-LAN): PC 가 알려 준 MAC 을 앱(Android · Windows 클라이언트)의 PC 목록에 저장
const nativeMac = macs => { try { if (!macs || !macs.length) return; const s = macs.join(','); if (window.RNAndroid && RNAndroid.setMacs) RNAndroid.setMacs(s); else if (isWin()) chrome.webview.postMessage('mac:' + s); } catch { } };
const toast = (msg, ms = 1800) => { const t = $('toast'); t.textContent = msg; t.hidden = false; clearTimeout(toast.h); toast.h = setTimeout(() => t.hidden = true, ms); };
const overlay = msg => { $('overlay').hidden = !msg; $('overlayText').textContent = msg || ''; };
// 확인 창 (WebView 에서도 똑같이 보이게 페이지 안에 그림)
const ask = msg => new Promise(res => {
  $('askText').textContent = msg; $('ask').hidden = false;
  const done = v => { $('ask').hidden = true; $('askYes').onclick = $('askNo').onclick = null; res(v); };
  $('askYes').onclick = () => done(true); $('askNo').onclick = () => done(false);
});
const show = id => { for (const p of document.querySelectorAll('.page')) p.hidden = p.id !== id; if (id === 'view') requestAnimationFrame(() => placeBar()); };

// ── 페어링 ──
async function startPair(msg) {
  show('pair');
  $('pairErr').textContent = msg || '';
  let h = null;
  if (P2P) { try { $('pairHost').textContent = T('P2P 연결 중…'); await p2pConnect(); h = p2pInfo; $('pairHost').textContent = h.name + ' · FarHand ' + h.version + ' · P2P'; } catch (e) { $('pairErr').textContent = e.message; } }
  else try { h = await (await fetch('api/hello')).json(); $('pairHost').textContent = h.name + ' · FarHand ' + h.version; } catch { }
  $('devName').value = localStorage.rn_name || guessName();
  // PC 가 'PIN 없이 바로 연결' 을 켜 둠: 경고를 보여 주고 PIN 없이 페어링
  if (h && h.nopin && !msg) {
    if (await ask(T('⚠ 이 PC 는 PIN 없이 연결하도록 설정되어 있습니다. 같은 Wi-Fi · Tailscale 의 누구든 이 PC 를 조작할 수 있는 상태입니다. 이 기기를 PIN 없이 연결할까요?'))) { pairNow(''); return; }
  }
  $('pin').focus();
}
function guessName() {
  const ua = navigator.userAgent;
  const m = ua.match(/Android [\d.]+; ([^;)]+?)(?: Build|\))/);
  if (m && m[1] && m[1] !== 'K') return m[1].trim();
  if (CLIENT === 'win' || /Windows/.test(ua)) return 'Windows PC';
  if (/iPhone|iPad/.test(ua)) return /iPad/.test(ua) ? 'iPad' : 'iPhone';
  if (/Android/.test(ua)) return 'Android';
  return 'Browser';
}
$('pin').addEventListener('input', e => { const d = e.target.value.replace(/\D/g, '').slice(0, 6); e.target.value = d.length > 3 ? d.slice(0, 3) + ' ' + d.slice(3) : d; if (d.length === 6) $('pairBtn').click(); });
$('pairBtn').onclick = () => pairNow($('pin').value.replace(/\D/g, ''));
/** P2P: "pair" 채널로 PIN 페어링 (인터넷 너머이므로 PIN 이 꼭 필요) */
async function p2pPair(pin, name) {
  await p2pConnect();
  return new Promise((res, rej) => {
    const s = new DcSocket('pair');
    s.onopen = () => s.send(JSON.stringify({ pin, name }));
    s.onmessage = e => { try { res(JSON.parse(e.data)); } catch (x) { rej(x); } s.close(); };
    setTimeout(() => rej(new Error(T('P2P 연결 시간 초과'))), 15000);
  });
}
async function pairNow(pin) {
  const name = $('devName').value.trim() || guessName();
  localStorage.rn_name = name;
  $('pairBtn').disabled = true;
  try {
    const j = P2P ? await p2pPair(pin, name) : await (await fetch('api/pair', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ pin, name }) })).json();
    if (j.token) { token = localStorage[TK] = j.token; nativeSet(j.token); start(); return; }
    $('pairErr').textContent = j.error === 'expired' ? T('PIN 이 만료되어 새로 만들었습니다. PC 화면의 새 PIN 을 넣으세요.') : j.error === 'locked' ? T('너무 많이 틀려서 1분 동안 잠겼습니다.') : T('PIN 이 틀렸습니다.');
    $('pin').value = '';
  } catch (e) { $('pairErr').textContent = T('연결하지 못했습니다: ') + e.message; }
  finally { $('pairBtn').disabled = false; }
}

// ── 연결 ──
const wsUrl = () => (location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws';
let again = false;   // '다시 연결' 을 눌러 켠 연결 (PC 에서 끊은 기기는 저절로는 다시 붙지 못함)
let ctl = null, vid = null, aud = null, info = null, desk = { name: 'Default', secure: false, reachable: true }, hostMode = 'normal', hostVersion = '', closing = false;

function open(kind, extra, onMsg, onClose, onReady) {
  const ws = P2P ? new DcSocket('ws') : new WebSocket(wsUrl());
  ws.binaryType = 'arraybuffer'; ws.since = performance.now();
  ws.onopen = () => ws.send(JSON.stringify(Object.assign({ token, kind }, again ? { again } : {}, extra || {})));
  ws.onmessage = e => {
    if (ws === ctl) unheard = 0;
    if (typeof e.data === 'string') {
      const m = JSON.parse(e.data);
      if (m.t === 'auth' && !m.ok) { ws.authFailed = true; return; }
      if (m.t === 'kicked') { ws.kicked = true; return; }
      if (m.t === 'auth' && kind === 'input') again = false;
      if (m.t === 'auth') { hostMode = m.mode; hostVersion = m.version || ''; if (onReady) onReady(m); if (kind === 'input') { features = new Set(m.features || []); setTimeout(() => hook('ready')); nativeMac(m.mac); if (m.p2p) nativeP2p(m.p2p); if (S['lab.clipSync']) ws.send(JSON.stringify({ t: 'clip.watch', on: true })); } return; }
      onMsg(m, null);
    } else onMsg(null, e.data);
  };
  ws.onclose = () => onClose && onClose(ws);
  return ws;
}

function start() {
  if (!('VideoDecoder' in window)) { show('unsupported'); return; }
  show('view');
  closing = false;
  overlay(T('연결 중…')); fails = 0;
  connectControl();
  connectVideo();
  applyMode();
  layout();
}

let unheard = 0, fails = 0, soundOn = false;   // 답 없는 신호 수 · 이어서 실패한 횟수
function lost(ws) {
  if (closing) return;
  hook('lost'); keysUp(true); unheard = 0;
  if (ws.kicked) { ended(T('PC 에서 연결을 끊었습니다.')); return; }
  if (ws.authFailed) { localStorage.removeItem(TK); token = ''; nativeSet(''); teardown(); startPair(T('페어링이 지워졌거나 만료되었습니다. 다시 PIN 을 넣으세요.')); return; }
  overlay(T('다시 연결 중…'));
  // 앱: 이 주소로 계속 닿지 않으면 (집 밖으로 나감) 저장해 둔 P2P 로 바꿔 열게 함
  if (++fails % 4 === 0 && !P2P) try { if (window.RNAndroid && RNAndroid.reopen) RNAndroid.reopen(); } catch { }
  setTimeout(() => !closing && connectControl(), 1200);
}
/** 닫힘 신호가 오지 않는 끊김 (PC 가 절전 · Wi-Fi 가 사라짐): 기다리지 않고 버리고 새로 */
function drop(ws) { if (!ws) return; ws.onclose = ws.onmessage = ws.onopen = null; try { ws.close(); } catch { } }
setInterval(() => {
  if (closing || !ctl) return;
  if (ctl.readyState === 1 && unheard >= 4) { const c = ctl, v = vid; ctl = null; drop(c); lost(c); if (v) { vid = null; drop(v); connectVideo(); } if (aud) aud.gone(); }
  else if (ctl.readyState === 0 && performance.now() - ctl.since > 7000) { const c = ctl; ctl = null; drop(c); lost(c); }
}, 1000);
function connectControl() {
  ctl = open('input', null, m => {
    if (m.t === 'pong') { stat.rtt = Math.round(performance.now() - m.c); hook('rtt', stat.rtt); }
    else if (m.t === 'desk') { desk = m; updateBanner(); hook('desk', m); }
    else if (m.t === 'clip' && m.hidden && !m.auto) hook('hiddenClip', m.text);
    else if (m.t === 'clip' && m.auto) gotClip(m.text);
    else if (m.t === 'clip') { $('clipText').value = m.text; $('clip').hidden = false; }
    else if (m.t === 'files') showFiles(m);
    else hook('ctl', m);
  }, lost, () => { fails = 0; unheard = 0; if (soundOn && !aud) sound(); });
}
/** 끊긴 채로 멈춤: 까닭과 '다시 연결' 단추만 */
function ended(text) {
  teardown(); overlay(''); $('endedText').textContent = text; $('ended').hidden = false;
  $('endedGo').onclick = () => { $('ended').hidden = true; again = true; begin(); };
}
/** 이 기기에 토큰이 있을 때: 붙기 (밖에서는 먼저 P2P 로) */
async function begin() {
  if (P2P) { show('view'); overlay(T('P2P 연결 중…')); try { await p2pConnect(); } catch (e) { ended(e.message); return; } }
  start();
}
// 보기 전용: 마우스 · 키보드 · 터치는 보내지 않는다 (화면 · 클립보드 · 파일 · 전원 메뉴는 그대로)
const INPUT_T = new Set(['a', 'm', 'b', 's', 'k', 'kd', 'ku', 'txt', 'touch']);
/** 보냈으면 true. 끊겨 있을 때 보낸 척하면 안 되는 곳은 sure 로 */
const send = o => { if (S.viewOnly && INPUT_T.has(o.t)) return false; if (!ctl || ctl.readyState !== 1) return false; ctl.send(JSON.stringify(o)); if (X.sent) hook('sent', o); return true; };
const sure = o => { if (send(o)) return true; toast(T(S.viewOnly && INPUT_T.has(o.t) ? '보기 전용에서는 입력할 수 없습니다' : 'PC 와 연결이 끊겨 있어 보내지 못했습니다'), 2500); return false; };
setInterval(() => { if (send({ t: 'ping', c: performance.now() })) unheard++; }, 2000);

// ── 화면 (WebCodecs) ──
const canvas = $('screen');
const g = canvas.getContext('2d', { alpha: false });
let dec = null, needKey = true, ts = 0, codec = '', autoQ = '';
const stat = { frames: 0, bytes: 0, fps: 0, kbps: 0, rtt: 0, drops: 0, decMs: 0, dropsAll: 0 };
const decAt = new Map();   // 디코더에 넣은 시각 (연결 살펴보기: 이 기기가 푸는 데 걸리는 시간)

function connectVideo() {
  if (vid) { vid.onclose = null; try { vid.close(); } catch { } }
  needKey = true;
  vid = open('video', { mon: S.mon, q: autoQ || S.q }, (m, bin) => {
    if (m) {
      if (m.t === 'info') { info = m; setupCanvas(); fillMonitors(); hook('info', m); overlay(T('화면을 기다리는 중…')); }
      else if (m.t === 'desk') { needKey = true; }
      else if (m.t === 'error' && m.error === 'ffmpeg') { overlay(''); $('banner').textContent = T('PC 에 FFmpeg 가 없어 화면을 보낼 수 없습니다. PC 의 FarHand 홈에서 FFmpeg 를 받으세요.'); $('banner').hidden = false; }
      return;
    }
    frame(new Uint8Array(bin));
  }, ws => {
    if (closing || ws !== vid || ws.authFailed) return;
    setTimeout(() => !closing && connectVideo(), 1000);
  });
}

function nalTypes(d) {
  const out = [];
  for (let i = 0; i + 3 < d.length; i++) if (d[i] === 0 && d[i + 1] === 0 && d[i + 2] === 1) { out.push([d[i + 3] & 31, i + 3]); i += 3; }
  return out;
}
function frame(d) {
  stat.frames++; stat.bytes += d.length;
  const nals = nalTypes(d);
  const key = nals.some(n => n[0] === 5);
  if (X.frame) hook('frame', d, key, nals);
  if (needKey) {
    if (!key) return;
    const sps = nals.find(n => n[0] === 7);
    if (sps) {
      const p = sps[1];
      const c = 'avc1.' + [d[p + 1], d[p + 2], d[p + 3]].map(x => x.toString(16).padStart(2, '0')).join('');
      if (!dec || dec.state === 'closed' || c !== codec) makeDecoder(c);
    }
    if (!dec) return;
    needKey = false;
  }
  if (!dec || dec.state !== 'configured') { needKey = true; return; }
  if (dec.decodeQueueSize > 4 && !key) { needKey = true; stat.drops++; stat.dropsAll++; return; }   // 밀리면 다음 키프레임까지 건너뜀 (지연이 쌓이지 않게)
  try { ts += 16667; if (decAt.size > 200) decAt.clear(); decAt.set(ts, performance.now()); dec.decode(new EncodedVideoChunk({ type: key ? 'key' : 'delta', timestamp: ts, data: d })); }
  catch (e) { needKey = true; }
}
let pending = null, drawRaf = 0, decErrors = [], swForced = false;
function drawPending() {
  drawRaf = 0;
  const f = pending; pending = null; if (!f) return;
  if (canvas.width !== f.displayWidth || canvas.height !== f.displayHeight) { canvas.width = f.displayWidth; canvas.height = f.displayHeight; layout(); }
  g.drawImage(f, 0, 0);
  f.close();
  if (!$('overlay').hidden && ctl && ctl.readyState === 1) overlay('');
}
function makeDecoder(c) {
  codec = c;
  try { if (dec && dec.state !== 'closed') dec.close(); } catch { }
  dec = new VideoDecoder({
    // 디코더가 낸 프레임은 화면 갱신(requestAnimationFrame) 때 가장 최근 것 하나만 그린다 (찢김 · 깜빡임 방지)
    output: f => {
      const t0 = decAt.get(f.timestamp); if (t0) { decAt.delete(f.timestamp); stat.decMs = stat.decMs * .9 + (performance.now() - t0) * .1; }
      if (pending) pending.close();
      pending = f;
      if (!drawRaf) drawRaf = requestAnimationFrame(drawPending);
    },
    error: e => {
      console.warn(e); needKey = true;
      // 하드웨어 디코더가 자꾸 실패하면 (일부 안드로이드 기기: 깜빡임 · 검은 화면) 소프트웨어로
      const now = performance.now(); decErrors = decErrors.filter(t => now - t < 15000); decErrors.push(now);
      if (decErrors.length >= 2 && !swForced) { swForced = true; toast(T('화면 깜빡임을 줄이려고 소프트웨어 디코딩으로 바꿨습니다')); }
      setTimeout(() => makeDecoder(codec), 50);
    }
  });
  dec.configure({ codec: c, optimizeForLatency: true, hardwareAcceleration: S.swDecode || swForced ? 'prefer-software' : 'prefer-hardware' });
}
setInterval(() => {
  stat.fps = stat.frames; stat.kbps = Math.round(stat.bytes * 8 / 1000); stat.frames = 0; stat.bytes = 0;
  $('stat').textContent = `${info ? info.w + '×' + info.h : ''} · ${stat.fps} fps · ${(stat.kbps / 1000).toFixed(1)} Mbps · ${stat.rtt} ms` + (info ? ' · ' + info.encoder : '') + (autoQ ? ' · auto ' + autoQ : '');
  autoQuality(stat.drops); stat.drops = 0;
}, 1000);

// 🧪 실험실 · 자동 화질: 디코더가 밀려 프레임을 버리거나 응답(ping)이 느리면 한 단계 낮추고, 30초 동안 괜찮으면 한 단계 올림 (사용자가 고른 화질까지)
const QS = ['low', 'mid', 'high', 'max'];
const aq = { bad: 0, good: 0, last: 0 };
function autoQuality(drops) {
  if (!S['lab.autoQuality'] || !vid || vid.readyState !== 1 || !info) { aq.bad = aq.good = 0; return; }
  const now = performance.now(); if (now - aq.last < 10000) return;
  const ceil = QS.indexOf(S.q || 'high'), cur = QS.indexOf(autoQ || S.q || 'high');
  if (drops > 0 || stat.rtt > 250) { aq.bad++; aq.good = 0; } else { aq.good++; aq.bad = Math.max(0, aq.bad - 1); }
  let next = cur;
  if (aq.bad >= 3 && cur > 0) next = cur - 1;
  else if (aq.good >= 30 && cur < ceil) next = cur + 1;
  if (next === cur) return;
  autoQ = next === ceil ? '' : QS[next]; aq.bad = aq.good = 0; aq.last = now;
  toast(T('자동 화질: ') + T({ low: '낮음 (데이터 절약)', mid: '보통', high: '높음', max: '최고 (원본)' }[QS[next]]));
  connectVideo();
}

// ── 화면 배치 · 확대 ──
const view = { s: 1, x: 0, y: 0 };   // 확대 배율 · 이동 (CSS px)
let rect = { l: 0, t: 0, w: 1, h: 1 };
// 크기가 같으면 캔버스를 다시 만들지 않는다 (다시 연결할 때마다 검게 지워져 깜빡이던 것)
function setupCanvas() { if (info && (canvas.width !== info.w || canvas.height !== info.h)) { canvas.width = info.w; canvas.height = info.h; } layout(); }
function layout() {
  const W = innerWidth, H = innerHeight, cw = canvas.width || 16, ch = canvas.height || 9;
  const k = Math.min(W / cw, H / ch);
  const bw = cw * k, bh = ch * k;
  const w = bw * view.s, h = bh * view.s;
  // 확대했을 때 화면 밖으로 너무 나가지 않게
  const minX = Math.min(0, W - w), minY = Math.min(0, H - h);
  let l = (W - bw) / 2 * (view.s === 1 ? 1 : 0) + view.x, t = (H - bh) / 2 * (view.s === 1 ? 1 : 0) + view.y;
  if (view.s > 1) { l = Math.max(minX, Math.min(Math.max(0, (W - w) / 2), l)); t = Math.max(minY, Math.min(Math.max(0, (H - h) / 2), t)); view.x = l; view.y = t; }
  rect = { l, t, w, h };
  Object.assign(canvas.style, { left: l + 'px', top: t + 'px', width: w + 'px', height: h + 'px' });
  hook('layout');
}
addEventListener('resize', layout);
const norm = (cx, cy) => ({ x: (cx - rect.l) / rect.w, y: (cy - rect.t) / rect.h });
function zoomAt(cx, cy, s) {
  s = Math.max(1, Math.min(5, s));
  if (s === 1) { view.s = 1; view.x = 0; view.y = 0; layout(); return; }
  if (view.s === 1) { view.x = rect.l; view.y = rect.t; }
  const p = norm(cx, cy);
  const W = innerWidth, H = innerHeight, cw = canvas.width, ch = canvas.height, k = Math.min(W / cw, H / ch);
  const w = cw * k * s, h = ch * k * s;
  view.s = s; view.x = cx - p.x * w; view.y = cy - p.y * h;
  layout();
}

// ── 보안 데스크톱 안내 ──
function updateBanner() {
  const b = $('banner');
  if (desk.secure && !desk.reachable) { b.textContent = T('UAC · 잠금 화면 (보안 데스크톱) — 이 PC 의 FarHand 가 서비스 모드가 아니라서 보거나 조작할 수 없습니다.'); b.hidden = false; }
  else if (desk.secure) { b.textContent = T('보안 데스크톱 (UAC · 잠금 화면)'); b.hidden = false; clearTimeout(updateBanner.h); updateBanner.h = setTimeout(() => b.hidden = true, 2500); }
  else b.hidden = true;
}

// ── 입력: 공통 ──
const mon = () => info ? info.mon : -1;
const moveAbs = (x, y) => send({ t: 'a', x, y, mon: mon() });
const btn = (b, a) => send({ t: 'b', b, a });
const click = (b = 'left') => btn(b, 'click');
const scroll = (dy, dx = 0) => send({ t: 's', dy: Math.round(dy), dx: Math.round(dx) });
const combo = keys => send({ t: 'k', keys: withMods(keys) });
const vibrate = ms => { try { navigator.vibrate && navigator.vibrate(ms); } catch { } };
function dot(cls, x, y) { const d = document.createElement('div'); d.className = cls; d.style.left = x + 'px'; d.style.top = y + 'px'; $('view').appendChild(d); setTimeout(() => d.remove(), 500); }

// 붙는(sticky) 수정 키: 특수 키 패널에서 Ctrl 등을 누르고 다음 키에 함께
const mods = new Set();
function withMods(keys) { if (!mods.size) return keys; const k = [...mods].join('+') + '+' + keys; clearMods(); return k; }
/** 붙는 키와 함께 누를 것: 폰 키보드가 준 글자 → 키. 한글 자판이어도 그 자리의 영문 키로 (Ctrl + ㅊ = Ctrl + C) */
const JAMO = Object.fromEntries([...'ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡ'].map((c, i) => [c, 'qwertyuiopasdfghjklzxcvbnm'[i]]));
function modKey(text) { const c = [...text].pop(); if (!c) return false; const k = JAMO[c] || c.toLowerCase(); if (!/^[a-z0-9;=,\-./`[\\\]']$/.test(k)) return false; combo(k); return true; }
function clearMods() { mods.clear(); for (const b of document.querySelectorAll('[data-mod]')) b.classList.remove('on'); }

const pad = $('touch');
const pts = new Map();   // pointerId → {x,y,sx,sy,t, id}
let gesture = null;      // 지금 진행 중인 손가락 동작 상태

function applyMode() {
  for (const b of document.querySelectorAll('#modes button')) b.classList.toggle('on', b.dataset.mode === S.mode);
  $('gestureHint').hidden = S.mode !== 'gesture'; hook('mode');
  $('airBtns').hidden = !(S.mode === 'gesture' && S.airOn);
  if (S.mode === 'gesture') $('gestureHint').innerHTML = [T('누르고 끌기 = 커서 이동 · 탭 = 클릭'), T('↑ 작업 보기'), T('↓ 바탕 화면'), T('← 뒤로'), T('→ 앞으로'), T('↓→ 창 전환'), T('↑← 복사'), T('↑→ 붙여넣기'), T('두 손가락 ↔ 탭 전환'), T('세 손가락 ↕ 볼륨')].join('<br>') + (hook('hint') || '');
  air(S.mode === 'gesture' && S.airOn);
  if (typeof applyKb === 'function') applyKb();
}
document.querySelectorAll('#modes button').forEach(b => b.onclick = () => { S.mode = b.dataset.mode; save(); applyMode(); toast(b.textContent.trim()); });

// 진짜 마우스(PC 클라이언트 · 마우스 붙은 태블릿): 모드와 상관없이 그대로
let hasMouse = false;
function mouseEvent(e) {
  if (!hasMouse) { hasMouse = true; document.body.classList.add('has-mouse'); }
  if (document.pointerLockElement === pad) { if (e.type === 'pointermove') send({ t: 'm', dx: e.movementX, dy: e.movementY }); }
  else { const p = norm(e.clientX, e.clientY); if (e.type === 'pointermove' || e.type === 'pointerdown') moveAbs(p.x, p.y); }
  const names = ['left', 'middle', 'right'];
  if (e.type === 'pointerdown') btn(names[e.button] || 'left', 'down');
  if (e.type === 'pointerup') btn(names[e.button] || 'left', 'up');
}
pad.addEventListener('wheel', e => { e.preventDefault(); const k = e.deltaMode === 1 ? 40 : 1; scroll(-e.deltaY * k * 1.2, e.deltaX * k * 1.2); }, { passive: false });
pad.addEventListener('contextmenu', e => e.preventDefault());

pad.addEventListener('pointerdown', e => {
  if (e.pointerType === 'mouse') { pad.setPointerCapture(e.pointerId); mouseEvent(e); return; }
  e.preventDefault(); pad.setPointerCapture(e.pointerId);
  const p = { id: e.pointerId, x: e.clientX, y: e.clientY, sx: e.clientX, sy: e.clientY, t: performance.now(), slot: freeSlot() };
  pts.set(e.pointerId, p);
  handlers[S.mode].down(p, e);
});
pad.addEventListener('pointermove', e => {
  if (e.pointerType === 'mouse') { mouseEvent(e); return; }
  const p = pts.get(e.pointerId); if (!p) return;
  const evs = e.getCoalescedEvents ? e.getCoalescedEvents() : [e];
  const last = evs[evs.length - 1] || e;
  const dx = last.clientX - p.x, dy = last.clientY - p.y;
  p.x = last.clientX; p.y = last.clientY;
  handlers[S.mode].move(p, dx, dy, e);
});
const up = e => {
  if (e.pointerType === 'mouse') { if (e.type === 'pointerup') mouseEvent(e); return; }
  const p = pts.get(e.pointerId); if (!p) return;
  handlers[S.mode].up(p, e, e.type === 'pointercancel');
  pts.delete(e.pointerId);
  if (pts.size === 0) gesture = null;
};
pad.addEventListener('pointerup', up);
pad.addEventListener('pointercancel', up);
function freeSlot() { for (let i = 0; i < 10; i++) if (![...pts.values()].some(p => p.slot === i)) return i; return 9; }

// 두 손가락 공통: 확대 · 이동 (확대 켜짐) 또는 스크롤
function twoFinger(dxAvg, dyAvg) {
  const [a, b] = [...pts.values()];
  const d = Math.hypot(a.x - b.x, a.y - b.y);
  const cx = (a.x + b.x) / 2, cy = (a.y + b.y) / 2;
  if (!gesture.d0) { gesture.d0 = d; gesture.s0 = view.s; gesture.cx = gesture.c0x = cx; gesture.cy = gesture.c0y = cy; gesture.acc = 0; gesture.accx = 0; gesture.kind = null; }
  const pinch = Math.abs(d - gesture.d0);
  if (!gesture.kind) {
    if (S.zoomOn && pinch > 40) gesture.kind = 'zoom';
    else if (Math.hypot(cx - gesture.c0x, cy - gesture.c0y) > 14) gesture.kind = view.s > 1 && S.zoomOn ? 'pan' : 'scroll';
  }
  if (gesture.kind === 'zoom') { zoomAt(cx, cy, gesture.s0 * d / gesture.d0); }
  else if (gesture.kind === 'pan') { view.x += dxAvg; view.y += dyAvg; layout(); }
  else if (gesture.kind === 'scroll') {
    const k = S.scrollDir === 'natural' ? 1 : -1;
    // 휠 한 칸(120) 단위로 보낸다: 120 보다 작은 휠 값은 많은 Windows 앱(탐색기 · 오래된 앱 · 일부 게임)이 무시해서 스크롤이 안 되던 것
    gesture.acc += dyAvg * k * 3; gesture.accx += -dxAvg * k * 3;
    const ny = Math.trunc(gesture.acc / 120) * 120, nx = Math.trunc(gesture.accx / 120) * 120;
    if (ny || nx) { scroll(ny, nx); gesture.acc -= ny; gesture.accx -= nx; vibrate(4); }
  }
  gesture.cx = cx; gesture.cy = cy;
}

const TAP_MS = 260, TAP_PX = 12, LONG_MS = 550;
const handlers = {};

// ── 터치 마우스: 누른 곳으로 커서 · 탭 = 클릭 · 끌기 = 드래그 · 길게 = 오른쪽 클릭 · 두 손가락 탭 = 오른쪽 클릭 · 두 손가락 끌기 = 스크롤 ──
handlers.touchmouse = {
  down(p) {
    if (pts.size === 1) {
      gesture = { n: 1, moved: false, dragging: false, max: 1 };
      const n = norm(p.x, p.y); moveAbs(n.x, n.y);
      clearTimeout(gesture.long);
      if (S.longRight) gesture.long = setTimeout(() => { if (gesture && !gesture.moved && pts.size === 1) { gesture.longDone = true; click('right'); vibrate(25); dot('tapdot', p.x, p.y); } }, LONG_MS);
    } else if (gesture) {
      clearTimeout(gesture.long);
      if (gesture.dragging) { btn('left', 'up'); gesture.dragging = false; }
      gesture.n = pts.size; gesture.max = Math.max(gesture.max, pts.size);
    }
  },
  move(p, dx, dy) {
    if (!gesture) return;
    if (pts.size >= 2) { gesture.moved = true; twoFinger(dx / pts.size, dy / pts.size); return; }
    if (!gesture.moved && Math.hypot(p.x - p.sx, p.y - p.sy) > TAP_PX) {
      gesture.moved = true; clearTimeout(gesture.long);
      if (!gesture.longDone && gesture.max === 1) { const n = norm(p.sx, p.sy); moveAbs(n.x, n.y); btn('left', 'down'); gesture.dragging = true; }
    }
    if (gesture.moved && gesture.max === 1) { const n = norm(p.x, p.y); moveAbs(n.x, n.y); }
  },
  up(p, e, cancel) {
    if (!gesture) return;
    clearTimeout(gesture.long);
    if (gesture.dragging && pts.size === 1) { btn('left', 'up'); gesture.dragging = false; }
    if (pts.size === 1 && !cancel && !gesture.moved && !gesture.longDone) {
      if (gesture.max === 2) click('right');
      else if (gesture.max === 3) click('middle');
      else { click('left'); dot('tapdot', p.x, p.y); }
    }
  }
};

// ── 터치: 진짜 멀티 터치 입력 (Windows 터치 제스처 그대로) ──
let touchQueue = [], touchRaf = 0;
function touchSend(p, s) {
  const n = norm(p.x, p.y);
  touchQueue = touchQueue.filter(q => !(q.id === p.slot && q.s === 'move' && s === 'move'));
  touchQueue.push({ id: p.slot, x: n.x, y: n.y, s });
  if (s !== 'move') flushTouch(); else if (!touchRaf) touchRaf = requestAnimationFrame(flushTouch);
}
function flushTouch() { touchRaf = 0; if (touchQueue.length) { send({ t: 'touch', mon: mon(), pts: touchQueue }); touchQueue = []; lastTouchSent = performance.now(); } }
// 손가락을 멈춰 두면 pointermove 가 오지 않아 PC 쪽 터치가 시간 초과로 취소된다 → 꾹 누르기(오른쪽 클릭 네모)가 안 되던 것.
// 닿아 있는 손가락은 0.1초마다 같은 자리로 다시 보낸다
let lastTouchSent = 0;
setInterval(() => { if (S.mode === 'touch' && pts.size && performance.now() - lastTouchSent > 90) for (const p of pts.values()) touchSend(p, 'move'); }, 100);
handlers.touch = {
  down(p) { touchSend(p, 'down'); },
  move(p) { touchSend(p, 'move'); },
  up(p, e, cancel) { touchSend(p, cancel ? 'cancel' : 'up'); }
};

// ── 트랙패드: 상대 이동 · 탭 클릭(손가락 수 또는 화면 좌우) · 탭 후 끌기 = 드래그 · 두 손가락 = 스크롤 ──
let lastTapUp = 0, dragLock = false, moveAcc = { x: 0, y: 0 };
function relMove(dx, dy, speed) {
  const v = Math.hypot(dx, dy);
  const acc = speed * (v < 3 ? 1 : Math.min(2.6, 1 + (v - 3) * 0.12));   // 빠르게 밀면 더 멀리
  moveAcc.x += dx * acc; moveAcc.y += dy * acc;
  const ix = Math.trunc(moveAcc.x), iy = Math.trunc(moveAcc.y);
  if (ix || iy) { send({ t: 'm', dx: ix, dy: iy }); moveAcc.x -= ix; moveAcc.y -= iy; }
}
handlers.trackpad = {
  down(p) {
    if (pts.size === 1) {
      gesture = { moved: false, max: 1, t: performance.now() };
      if (performance.now() - lastTapUp < 280) { dragLock = true; btn('left', 'down'); }
      if (S.longRight && S.tpClick === 'fingers') gesture.long = setTimeout(() => { if (gesture && !gesture.moved && pts.size === 1 && !dragLock) { gesture.longDone = true; click('right'); vibrate(25); } }, LONG_MS);
    } else if (gesture) { clearTimeout(gesture.long); gesture.max = Math.max(gesture.max, pts.size); }
  },
  move(p, dx, dy) {
    if (!gesture) return;
    if (Math.hypot(p.x - p.sx, p.y - p.sy) > TAP_PX) { gesture.moved = true; clearTimeout(gesture.long); }
    if (pts.size >= 2) { twoFinger(dx / pts.size, dy / pts.size); return; }
    if (gesture.max === 1) relMove(dx, dy, S.tpSpeed);
  },
  up(p, e, cancel) {
    if (!gesture) return;
    clearTimeout(gesture.long);
    if (pts.size > 1) return;
    if (dragLock) { btn('left', 'up'); dragLock = false; lastTapUp = 0; return; }
    const quick = performance.now() - gesture.t < TAP_MS + 120;
    if (!cancel && !gesture.moved && quick && !gesture.longDone) {
      let b = 'left';
      if (S.tpClick === 'halves') b = p.sx > innerWidth / 2 ? 'right' : 'left';
      else b = gesture.max >= 3 ? 'middle' : gesture.max === 2 ? 'right' : 'left';
      click(b); vibrate(8);
      lastTapUp = b === 'left' && gesture.max === 1 ? performance.now() : 0;
    }
  }
};

// ── 제스처: 빠른 획 = 명령 · 느린 끌기 = 커서 이동 · 탭 = 클릭 · 두 손가락 ↔ = 탭 전환 · 세 손가락 ↕ = 볼륨 (+ 에어 마우스) ──
const STROKES = {
  'U': () => combo('win+tab'), 'D': () => combo('win+d'), 'L': () => combo('alt+left'), 'R': () => combo('alt+right'),
  'DR': () => combo('alt+tab'), 'UL': () => combo('ctrl+c'), 'UR': () => combo('ctrl+v')
};
const STROKE_NAMES = { U: '↑', D: '↓', L: '←', R: '→', DR: '↓→', UL: '↑←', UR: '↑→' };
handlers.gesture = {
  down(p) {
    if (pts.size === 1) gesture = { path: [[p.x, p.y, performance.now()]], max: 1, moved: false, t: performance.now(), mode: null };
    else if (gesture) { gesture.max = Math.max(gesture.max, pts.size); gesture.mode = 'multi'; gesture.ms = [...pts.values()].map(q => [q.x, q.y]); }
  },
  move(p, dx, dy) {
    if (!gesture) return;
    if (Math.hypot(p.x - p.sx, p.y - p.sy) > TAP_PX) gesture.moved = true;
    if (pts.size > 1) return;
    gesture.path.push([p.x, p.y, performance.now()]);
    if (gesture.max === 1) dot('trail', p.x, p.y);
    // 처음 180ms 동안 느리게 움직이면 커서 이동으로 본다
    if (!gesture.mode && gesture.moved) {
      const el = performance.now() - gesture.t, dist = Math.hypot(p.x - p.sx, p.y - p.sy);
      if (el > 180 && dist / el < 0.35) gesture.mode = 'cursor';
      else if (dist / Math.max(el, 1) >= 0.35) gesture.mode = 'stroke';
    }
    if (gesture.mode === 'cursor') relMove(dx, dy, S.tpSpeed);
  },
  up(p, e, cancel) {
    if (!gesture || cancel) return;
    if (gesture.mode === 'multi' && pts.size === 1) {
      const n = gesture.max; const dx = p.x - p.sx, dy = p.y - p.sy;
      if (n === 2 && Math.abs(dx) > 60 && Math.abs(dx) > Math.abs(dy)) { combo(dx > 0 ? 'ctrl+shift+tab' : 'ctrl+tab'); toast(dx > 0 ? '⇦ Tab' : 'Tab ⇨'); }
      else if (n === 3 && Math.abs(dy) > 40) { const k = dy < 0 ? 'volup' : 'voldown'; for (let i = 0; i < Math.min(10, Math.round(Math.abs(dy) / 40)); i++) send({ t: 'k', keys: k }); toast(dy < 0 ? '🔊' : '🔉'); }
      else if (!gesture.moved) click(n === 2 ? 'right' : 'middle');
      return;
    }
    if (pts.size > 1) return;
    if (!gesture.moved) { click('left'); dot('tapdot', p.x, p.y); return; }
    if (gesture.mode === 'cursor') return;
    if (hook('stroke', gesture.path)) { vibrate(15); return; }   // 내가 만든 손짓이 먼저
    const s = strokeOf(gesture.path);
    if (s && STROKES[s]) { STROKES[s](); toast(STROKE_NAMES[s] + ' ' + (T(({ U: '↑ 작업 보기', D: '↓ 바탕 화면', L: '← 뒤로', R: '→ 앞으로', DR: '↓→ 창 전환', UL: '↑← 복사', UR: '↑→ 붙여넣기' })[s]).slice(STROKE_NAMES[s].length + 1))); vibrate(15); }
  }
};
// 획을 4방향 조각으로 (짧은 흔들림 무시, 같은 방향은 합침)
function strokeOf(path) {
  const segs = []; let ax = path[0][0], ay = path[0][1];
  for (const [x, y] of path) {
    const dx = x - ax, dy = y - ay;
    if (Math.hypot(dx, dy) < 40) continue;
    const d = Math.abs(dx) > Math.abs(dy) ? (dx > 0 ? 'R' : 'L') : (dy > 0 ? 'D' : 'U');
    if (segs[segs.length - 1] !== d) segs.push(d);
    ax = x; ay = y;
  }
  return segs.slice(0, 2).join('');
}

// ── 에어 마우스 (자이로) ──
let airOnNow = false;
function onMotion(e) {
  const r = e.rotationRate; if (!r || r.alpha == null) return;
  const ang = (screen.orientation && screen.orientation.angle) || 0;
  let yaw = r.alpha, pitch = r.beta, roll = r.gamma;
  // 기기 축 → 화면 축 (가로로 들었을 때 바꿈)
  let x = -(ang === 90 ? -pitch : ang === 270 ? pitch : -roll) , y = -(ang === 90 ? roll : ang === 270 ? -roll : pitch);
  x = -yaw * 0.6 + x * 0.4;
  const k = S.airSpeed * (S.airInvert ? -1 : 1) * 0.45;
  if (Math.abs(x) < 1.2) x = 0; if (Math.abs(y) < 1.2) y = 0;   // 손 떨림
  if (x || y) relMove(x * k, y * k, 1);
}
async function air(on) {
  if (on === airOnNow) return;
  airOnNow = on;
  if (on) {
    if (typeof DeviceMotionEvent === 'undefined') { toast(T('기울기 센서가 없습니다')); return; }
    if (DeviceMotionEvent.requestPermission) { try { if (await DeviceMotionEvent.requestPermission() !== 'granted') { toast(T('에어 마우스를 쓰려면 기울기 센서 권한이 필요합니다')); return; } } catch { } }
    addEventListener('devicemotion', onMotion);
  } else removeEventListener('devicemotion', onMotion);
}
for (const b of document.querySelectorAll('#airBtns button')) {
  const k = b.dataset.air;
  b.addEventListener('pointerdown', e => { e.preventDefault(); e.stopPropagation(); b.classList.add('held'); b.setPointerCapture(e.pointerId); b.sy = e.clientY; if (k !== 'scroll') btn(k, 'down'); });
  b.addEventListener('pointermove', e => { if (k === 'scroll' && b.classList.contains('held')) { const dy = e.clientY - b.sy; if (Math.abs(dy) > 6) { scroll(-dy * 4); b.sy = e.clientY; } } });
  const rel = () => { if (!b.classList.contains('held')) return; b.classList.remove('held'); if (k !== 'scroll') btn(k, 'up'); };
  b.addEventListener('pointerup', rel); b.addEventListener('pointercancel', rel);
}

// ── 키보드 ──
const kbd = $('kbd');
let composing = false;
// 입력 칸을 비워 두면 백스페이스를 꾹 눌러도 지울 글자가 없어 두 번째부터 이벤트가 오지 않는다 → 보이지 않는 글자 두 개를 늘 남겨 둠
const SENT = '\u200b\u200b';
const resetKbd = () => { kbd.value = SENT; try { kbd.setSelectionRange(SENT.length, SENT.length); } catch { } };
$('kbBtn').onclick = () => { if (document.activeElement === kbd) { kbd.blur(); } else { resetKbd(); kbd.focus({ preventScroll: true }); } };
kbd.addEventListener('compositionstart', () => composing = true);
let taken = false;   // 조합 중인 글자를 이미 Ctrl 등과 함께 보냄
kbd.addEventListener('compositionupdate', e => { const t = (e.data || '').replace(/\u200b/g, ''); if (mods.size && t && !taken && modKey(t)) { taken = true; setTimeout(() => { kbd.blur(); resetKbd(); kbd.focus({ preventScroll: true }); }); } });
kbd.addEventListener('compositionend', e => { composing = false; const t = (e.data || '').replace(/\u200b/g, ''); if (t && !taken) send({ t: 'txt', text: t }); taken = false; resetKbd(); });
kbd.addEventListener('beforeinput', e => {
  if (e.inputType === 'deleteContentBackward' && !composing) { e.preventDefault(); combo('backspace'); }
  else if ((e.inputType === 'insertLineBreak' || e.inputType === 'insertParagraph') && !composing) { e.preventDefault(); combo('enter'); }
});
kbd.addEventListener('input', e => {
  if (composing || e.isComposing) return;
  const v = kbd.value.replace(/\u200b/g, '');
  if (v) { if (!(mods.size && v.length === 1 && modKey(v))) send({ t: 'txt', text: v }); }
  else if (kbd.value.length < SENT.length && !composing) combo('backspace');   // 일부 키보드는 beforeinput 없이 지움
  resetKbd();
});

// 물리 키보드 (PC · 블루투스 키보드): e.code → 가상 키
const VK = { Backspace: 8, Tab: 9, Enter: 13, NumpadEnter: 13, ShiftLeft: 160, ShiftRight: 161, ControlLeft: 162, ControlRight: 163, AltLeft: 164, AltRight: 165, Pause: 19, CapsLock: 20, Escape: 27, Space: 32, PageUp: 33, PageDown: 34, End: 35, Home: 36, ArrowLeft: 37, ArrowUp: 38, ArrowRight: 39, ArrowDown: 40, PrintScreen: 44, Insert: 45, Delete: 46, MetaLeft: 91, MetaRight: 92, ContextMenu: 93, NumLock: 144, ScrollLock: 145, Semicolon: 186, Equal: 187, Comma: 188, Minus: 189, Period: 190, Slash: 191, Backquote: 192, BracketLeft: 219, Backslash: 220, BracketRight: 221, Quote: 222, IntlBackslash: 226, Lang1: 21, Lang2: 25, KanaMode: 21, NumpadMultiply: 106, NumpadAdd: 107, NumpadSubtract: 109, NumpadDecimal: 110, NumpadDivide: 111, AudioVolumeMute: 173, AudioVolumeDown: 174, AudioVolumeUp: 175, MediaPlayPause: 179 };
const vkOf = c => VK[c] || (/^Key([A-Z])$/.test(c) ? c.charCodeAt(3) : /^Digit(\d)$/.test(c) ? 48 + +c[5] : /^Numpad(\d)$/.test(c) ? 96 + +c[6] : /^F(\d+)$/.test(c) ? 111 + +c.slice(1) : 0);
const down = new Set();
addEventListener('keydown', e => {
  if ($('view').hidden || e.target === kbd || e.target.tagName === 'INPUT' || e.target.tagName === 'TEXTAREA' || e.target.tagName === 'SELECT') return;
  if (e.code === 'Enter' && e.ctrlKey && e.altKey) return;
  const vk = vkOf(e.code); if (!vk) return;
  e.preventDefault(); down.add(vk); send({ t: 'kd', vk });
});
addEventListener('keyup', e => {
  if ($('view').hidden) return;
  const vk = vkOf(e.code); if (!vk || !down.has(vk)) return;
  e.preventDefault(); down.delete(vk); send({ t: 'ku', vk });
});
addEventListener('blur', () => { for (const vk of down) send({ t: 'ku', vk }); down.clear(); });
let napping = false;   // 화면이 가려진 동안은 그림을 받지 않음 (데이터 · 배터리)
document.addEventListener('visibilitychange', () => {
  if (closing) return;
  if (document.hidden) { keysUp(); if (vid) { napping = true; window.RN.pauseVideo(); } hook('hide'); }
  else { unheard = 0; if (napping) { napping = false; connectVideo(); } else if (vid && vid.readyState > 1) connectVideo(); hook('show'); }
});

// ── 앱 키보드: 폰 키보드 대신 화면 아래에 반투명 키보드 (불투명도 · 크기 조절). 키를 PC 키보드처럼 누르고 떼므로 PC 의 한/영 · IME 가 그대로 동작 ──
const OKB = [
  [['Esc', 27], ['1', 49], ['2', 50], ['3', 51], ['4', 52], ['5', 53], ['6', 54], ['7', 55], ['8', 56], ['9', 57], ['0', 48], ['-', 189], ['=', 187], ['⌫', 8, 'w15']],
  [['Tab', 9, 'w15'], ['q', 81], ['w', 87], ['e', 69], ['r', 82], ['t', 84], ['y', 89], ['u', 85], ['i', 73], ['o', 79], ['p', 80], ['[', 219], [']', 221], ['\\', 220]],
  [['한/영', 21, 'w15'], ['a', 65], ['s', 83], ['d', 68], ['f', 70], ['g', 71], ['h', 72], ['j', 74], ['k', 75], ['l', 76], [';', 186], ["'", 222], ['Enter', 13, 'w2']],
  [['Shift', 160, 'w2', 1], ['z', 90], ['x', 88], ['c', 67], ['v', 86], ['b', 66], ['n', 78], ['m', 77], [',', 188], ['.', 190], ['/', 191], ['↑', 38], ['Del', 46]],
  [['Ctrl', 162, 'w15', 1], ['Win', 91, '', 1], ['Alt', 164, '', 1], ['Space', 32, 'w6'], ['←', 37], ['↓', 40], ['→', 39], ['Home', 36], ['End', 35]]
];
const okbMods = new Map();   // vk → { btn, lock }
function okbRelease(vk) { const m = okbMods.get(vk); if (!m) return; send({ t: 'ku', vk }); m.btn.classList.remove('on', 'lock'); okbMods.delete(vk); }
function okbBuild() {
  const box = $('okbKeys'); box.innerHTML = '';
  for (const row of OKB) {
    const r = document.createElement('div'); r.className = 'r';
    for (const [label, vk, cls, isMod] of row) {
      const b = document.createElement('button'); b.textContent = label; if (cls) b.className = cls;
      let rep = 0, hold = 0;
      b.addEventListener('pointerdown', e => {
        e.preventDefault(); b.setPointerCapture(e.pointerId); vibrate(6);
        if (isMod) {
          const m = okbMods.get(vk);
          if (m) { okbRelease(vk); return; }
          send({ t: 'kd', vk }); okbMods.set(vk, { btn: b, lock: false }); b.classList.add('on');
          hold = setTimeout(() => { const mm = okbMods.get(vk); if (mm) { mm.lock = true; b.classList.add('lock'); } }, 450);
          return;
        }
        b.classList.add('down');
        send({ t: 'kd', vk });
        // 꾹 누르면 반복 (Windows 키 반복과 같게: 0.4초 뒤부터 초당 약 22번)
        rep = setTimeout(function again() { send({ t: 'kd', vk }); rep = setTimeout(again, 45); }, 400);
      });
      const end = () => {
        clearTimeout(rep); clearTimeout(hold); rep = 0;
        if (isMod) return;
        if (!b.classList.contains('down')) return;
        b.classList.remove('down'); send({ t: 'ku', vk });
        for (const [mvk, m] of [...okbMods]) if (!m.lock) okbRelease(mvk);   // 한 번 누른 수정 키는 다음 키 한 번에만
      };
      b.addEventListener('pointerup', end); b.addEventListener('pointercancel', end); b.addEventListener('lostpointercapture', end);
      r.appendChild(b);
    }
    box.appendChild(r);
  }
}
okbBuild();
function applyKb() { const k = $('okb'); k.style.opacity = S.kbOpacity; k.style.setProperty('--kbs', S.kbScale); }
$('okbBtn').onclick = () => { const k = $('okb'); k.hidden = !k.hidden; $('okbBtn').classList.toggle('on', !k.hidden); if (!k.hidden) { kbd.blur(); applyKb(); } else for (const vk of [...okbMods.keys()]) okbRelease(vk); };
$('okbClose').onclick = () => $('okbBtn').onclick();
/** 눌러 둔 키를 모두 뗌: 앱이 뒤로 가거나(PC 에 Ctrl 이 눌린 채로 남지 않게) 연결이 끊겼을 때(PC 는 이미 뗐음: 표시만) */
function keysUp(gone) {
  if (!gone) { const held = [...down, ...okbMods.keys()]; for (const vk of held) send({ t: 'ku', vk }); if (held.length || gesture) send({ t: 'release' }); }
  down.clear(); for (const m of okbMods.values()) m.btn.classList.remove('on', 'lock'); okbMods.clear(); dragLock = false; if (gesture) gesture.dragging = false;
}

// ── 메뉴 옮기기: 손잡이를 끌어서 원하는 곳에 (위치는 기기에 저장) ──
const bar = $('bar');
// 펼친 메뉴 전체가 항상 화면 안에 (노치 · 시스템 바 · 앱이 알려 준 안전 영역 안): 손잡이가 위쪽 절반이면 메뉴를 아래로, 아래쪽 절반이면 위로 펼침
const safeBox = document.body.appendChild(Object.assign(document.createElement('div'), { id: 'safe' }));
function safeRect() {
  const r = safeBox.getBoundingClientRect(), vv = window.visualViewport;
  let l = r.left, t = r.top, R = r.right, B = r.bottom;
  if (!(R - l > 120 && B - t > 80)) { l = 0; t = 0; R = innerWidth; B = innerHeight; }   // 안전 영역이 이상하면 화면 전체
  if (vv && vv.height > 80) { t = Math.max(t, vv.offsetTop); B = Math.min(B, vv.offsetTop + vv.height); l = Math.max(l, vv.offsetLeft); R = Math.min(R, vv.offsetLeft + vv.width); }
  return { l, t, r: R, b: B, w: R - l, h: B - t };
}
function placeBar() {
  if ($('view').hidden) return;                                  // 안 보일 때는 크기를 잴 수 없음 (보일 때 다시)
  const U = safeRect(), open = !bar.classList.contains('collapsed'), tools = $('tools');
  const hh = $('handle').offsetHeight || 22;
  tools.style.maxHeight = Math.max(60, U.h - hh - 6) + 'px';
  tools.style.width = Math.max(120, Math.min(620, U.w - 8)) + 'px';
  if (S.barX == null) {                                         // 기본: 안전 영역 위쪽 가운데
    bar.classList.remove('moved', 'down');
    bar.style.left = (U.l + U.w / 2) + 'px'; bar.style.top = U.t + 'px';
    return;
  }
  const W = innerWidth, H = innerHeight;
  const hy = Math.max(U.t, Math.min(U.b - hh, S.barY * H));      // 손잡이를 둔 높이
  const below = hy < U.t + U.h / 2;
  bar.classList.add('moved'); bar.classList.toggle('down', open && below);
  bar.style.left = U.l + 'px'; bar.style.top = U.t + 'px';      // 크기를 재기 전에 화면 안에 두고
  const w = bar.offsetWidth || 84, h = bar.offsetHeight || hh;
  const x = Math.max(U.l, Math.min(U.r - w, S.barX * W - w / 2));
  const y = Math.max(U.t, Math.min(U.b - h, open && !below ? hy + hh - h : hy));
  bar.style.left = x + 'px'; bar.style.top = y + 'px';
}
window.placeBar = placeBar;
addEventListener('rn-insets', placeBar);                        // 안드로이드 앱이 안전 영역을 알려 줄 때
{
  let drag = null, dragged = false;
  $('handle').addEventListener('pointerdown', e => { drag = { x: e.clientX, y: e.clientY }; dragged = false; $('handle').setPointerCapture(e.pointerId); });
  $('handle').addEventListener('pointermove', e => {
    if (!drag) return;
    if (!dragged && Math.hypot(e.clientX - drag.x, e.clientY - drag.y) < 8) return;
    dragged = true;
    S.barX = Math.max(0, Math.min(1, e.clientX / innerWidth)); S.barY = Math.max(0, Math.min(1, (e.clientY - 11) / innerHeight));
    placeBar();
  });
  const stop = () => { if (drag && dragged) save(); drag = null; };
  $('handle').addEventListener('pointerup', stop); $('handle').addEventListener('pointercancel', stop);
  $('handle').addEventListener('click', e => { if (dragged) { e.stopImmediatePropagation(); dragged = false; } }, true);
}
addEventListener('resize', placeBar);
if (window.visualViewport) visualViewport.addEventListener('resize', placeBar);
placeBar();
$('barReset').onclick = () => { S.barX = S.barY = null; save(); placeBar(); };

// ── 특수 키 패널 ──
const fk = document.querySelector('.fkeys');
for (let i = 1; i <= 12; i++) { const b = document.createElement('button'); b.dataset.k = 'f' + i; b.textContent = 'F' + i; fk.appendChild(b); }
$('keysBtn').onclick = () => { $('keys').hidden = !$('keys').hidden; $('keysBtn').classList.toggle('on', !$('keys').hidden); };
$('keys').addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  if (b.dataset.mod) { const m = b.dataset.mod; mods.has(m) ? mods.delete(m) : mods.add(m); b.classList.toggle('on', mods.has(m)); return; }
  if (b.dataset.k) combo(b.dataset.k);
  if (b.dataset.combo) { send({ t: 'k', keys: b.dataset.combo }); clearMods(); }
  vibrate(8);
});

// ── 툴바 ──
$('handle').onclick = () => { $('bar').classList.toggle('collapsed'); placeBar(); };
$('fullBtn').onclick = () => {
  if (CLIENT === 'win' && window.chrome && chrome.webview) { chrome.webview.postMessage('fullscreen'); return; }
  if (document.fullscreenElement) document.exitFullscreen(); else document.documentElement.requestFullscreen({ navigationUI: 'hide' }).catch(() => { });
};
$('lockBtn').onclick = () => { pad.requestPointerLock && pad.requestPointerLock(); $('bar').classList.add('collapsed'); placeBar(); };
document.addEventListener('pointerlockchange', () => $('view').classList.toggle('pointer-locked', document.pointerLockElement === pad));
$('quitBtn').onclick = () => {
  teardown();
  if (CLIENT === 'win' && window.chrome && chrome.webview) chrome.webview.postMessage('close');
  else if (window.RNAndroid) RNAndroid.close();
  else ended(T('연결을 끝냈습니다.'));   // 페어링은 남아 있으므로 PIN 을 다시 묻지 않음
};
$('qSel').value = S.q;
$('qSel').onchange = () => { S.q = $('qSel').value; autoQ = ''; save(); connectVideo(); };
function fillMonitors() {
  const sel = $('monSel'); if (!info) return;
  sel.innerHTML = info.monitors.map(m => `<option value="${m.i}">🖥 ${m.name} · ${m.w}×${m.h}${m.primary ? ' ★' : ''}</option>`).join('');
  sel.value = info.mon; sel.hidden = info.monitors.length < 2;
}
$('monSel').onchange = () => { S.mon = +$('monSel').value; save(); view.s = 1; view.x = view.y = 0; connectVideo(); };

// 설정
const bindOpt = (id, key, conv = v => v) => { const el = $(id); if (el.type === 'checkbox') { el.checked = !!S[key]; el.onchange = () => { S[key] = el.checked; save(); applyMode(); }; } else { el.value = S[key]; el.onchange = () => { S[key] = conv(el.value); save(); applyMode(); }; } };
bindOpt('tpClick', 'tpClick'); bindOpt('tpSpeed', 'tpSpeed', Number); bindOpt('scrollDir', 'scrollDir'); bindOpt('longRight', 'longRight'); bindOpt('airOn', 'airOn'); bindOpt('airSpeed', 'airSpeed', Number); bindOpt('airInvert', 'airInvert'); bindOpt('zoomOn', 'zoomOn');
bindOpt('kbOpacity', 'kbOpacity', Number); bindOpt('kbScale', 'kbScale', Number); bindOpt('swDecode', 'swDecode');
$('setBtn').onclick = () => { $('settings').hidden = !$('settings').hidden; $('about').textContent = 'FarHand · ' + location.host + ' · ' + ({ system: T('서비스 (SYSTEM)'), admin: T('관리자 권한') }[hostMode] || T('일반 권한: 관리자 권한 창은 조작되지 않습니다')); };
$('setClose').onclick = () => $('settings').hidden = true;
$('forgetBtn').onclick = async () => { if (await ask(T('이 기기의 페어링을 지울까요? 다시 연결하려면 PIN 이 필요합니다.'))) { localStorage.removeItem(TK); token = ''; nativeSet(''); hook('forget'); teardown(); startPair(''); } };

// 소리
let actx = null, anode = null;
function soundOff() { if (aud) { const a = aud; aud = null; drop(a); } if (actx) { actx.close(); actx = null; } anode = null; }
$('audioBtn').onclick = () => { soundOn = !soundOn; $('audioBtn').classList.toggle('on', soundOn); if (soundOn) sound(); else soundOff(); toast(T(soundOn ? '소리 켬' : '소리 끔')); };
/** 소리 받기 시작. 끊기면 조작 연결이 다시 붙을 때 · 또는 1.5초 뒤 저절로 다시 */
function sound() {
  soundOff();
  const src = `class P extends AudioWorkletProcessor{constructor(){super();this.q=[];this.o=0;this.n=0;this.port.onmessage=e=>{this.q.push(e.data);this.n+=e.data.length/2;while(this.n>sampleRate*0.25){const d=this.q.shift();this.n-=d.length/2;this.o=0;}}}
process(i,out){const L=out[0][0],R=out[0][1];for(let k=0;k<L.length;k++){if(!this.q.length){L[k]=R[k]=0;continue;}const d=this.q[0];L[k]=d[this.o]/32768;R[k]=d[this.o+1]/32768;this.o+=2;this.n-=1;if(this.o>=d.length){this.q.shift();this.o=0;}}return true;}}registerProcessor('p',P);`;
  const gone = () => { if (aud !== me) return; soundOff(); setTimeout(() => soundOn && !aud && !closing && ctl && ctl.readyState === 1 && sound(), 1500); };
  const me = aud = open('audio', null, async (m, bin) => {
    if (aud !== me) return;
    if (m && m.t === 'audio') {
      const x = actx = new AudioContext({ sampleRate: m.rate, latencyHint: 'interactive' });
      await x.audioWorklet.addModule(URL.createObjectURL(new Blob([src], { type: 'text/javascript' }))); if (actx !== x) return;
      anode = new AudioWorkletNode(x, 'p', { outputChannelCount: [2] }); anode.connect(x.destination);
    } else if (bin && anode) anode.port.postMessage(new Int16Array(bin));
  }, gone);
  me.gone = gone;
}

// 클립보드
$('clipBtn').onclick = async () => {
  const p = $('clip'); p.hidden = !p.hidden;
  if (!p.hidden && navigator.clipboard && navigator.clipboard.readText) { try { const t = await navigator.clipboard.readText(); if (t) $('clipText').value = t; } catch { } }
};
$('clipSend').onclick = () => { if (sure({ t: 'clip.set', text: $('clipText').value })) toast(T('PC 클립보드로 보냈습니다')); };
$('clipGet').onclick = () => sure({ t: 'clip.get' });
$('clipType').onclick = () => { if (sure({ t: 'txt', text: $('clipText').value })) $('clip').hidden = true; };
$('clipClose').onclick = () => $('clip').hidden = true;

// 파일 보내기 (PC 의 다운로드\RemoteNow)
const noFiles = () => { if (P2P) toast(T('밖에서 P2P 로 연결했을 때는 파일을 주고받을 수 없습니다. 같은 Wi-Fi 나 Tailscale 로 연결해 주세요.'), 4500); return !!P2P; };
$('fileBtn').onclick = () => { if (!noFiles()) $('fileIn').click(); };
$('fileIn').onchange = async () => {
  for (const f of $('fileIn').files) {
    await new Promise(res => {
      const x = new XMLHttpRequest();
      x.open('POST', 'api/upload?name=' + encodeURIComponent(f.name));
      x.setRequestHeader('Authorization', 'Bearer ' + token);
      x.upload.onprogress = e => toast(T('보내는 중 ') + f.name + ' ' + Math.round(e.loaded * 100 / e.total) + '%', 4000);
      x.onload = () => { toast(x.status === 200 ? T('보냄: ') + f.name + ' — ' + T('PC 의 다운로드\\FarHand 폴더에 저장됩니다') : T('보내지 못함: ') + f.name, 3500); res(); };
      x.onerror = () => { toast(T('보내지 못함: ') + f.name); res(); };
      x.send(f);
    });
  }
  $('fileIn').value = '';
};

// ── 보기 전용 ──
function applyViewOnly() { $('viewOnlyBtn').classList.toggle('on', !!S.viewOnly); $('viewOnlyBadge').hidden = !S.viewOnly; }
$('viewOnlyBtn').onclick = () => {
  S.viewOnly = !S.viewOnly; save(); applyViewOnly();
  if (S.viewOnly) { send({ t: 'release' }); for (const vk of down) ctl && ctl.readyState === 1 && ctl.send(JSON.stringify({ t: 'ku', vk })); down.clear(); }
  toast(T(S.viewOnly ? '보기 전용 켬 — 화면만 보고 조작은 PC 로 보내지 않습니다' : '보기 전용 끔'), 2500);
};
applyViewOnly();

// ── 스크린샷: 지금 화면(원본 해상도)을 PNG 로. 앱은 사진/RemoteNow, 브라우저 · Windows 클라이언트는 다운로드 ──
$('shotBtn').onclick = () => { if (canvas.width && info) savePic(canvas); };
function savePic(canvas) {
  const d = new Date(), p = n => String(n).padStart(2, '0');
  const name = `FarHand-${d.getFullYear()}${p(d.getMonth() + 1)}${p(d.getDate())}-${p(d.getHours())}${p(d.getMinutes())}${p(d.getSeconds())}.png`;
  canvas.toBlob(b => {
    if (!b) { toast(T('스크린샷을 저장하지 못했습니다')); return; }
    if (window.RNAndroid && RNAndroid.saveImage) {
      const r = new FileReader();
      r.onload = () => toast(T(RNAndroid.saveImage(name, String(r.result).split(',')[1]) ? '스크린샷을 저장했습니다' : '스크린샷을 저장하지 못했습니다'));
      r.readAsDataURL(b);
    } else {
      const a = document.createElement('a'); a.href = URL.createObjectURL(b); a.download = name; document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 5000); toast(T('스크린샷을 저장했습니다'));
    }
  }, 'image/png');
}

// ── PC 에서 파일 받기: PC 에서 복사(Ctrl+C)한 파일 목록 → 하나씩 받기 ──
const fmtSize = n => n < 1024 ? n + ' B' : n < 1048576 ? (n / 1024).toFixed(0) + ' KB' : n < 1073741824 ? (n / 1048576).toFixed(1) + ' MB' : (n / 1073741824).toFixed(2) + ' GB';
let filesAsked = 0;
$('getFileBtn').onclick = () => { if (noFiles()) return; const p = $('files'); p.hidden = !p.hidden; $('getFileBtn').classList.toggle('on', !p.hidden); if (!p.hidden) $('filesRefresh').onclick(); };
$('filesClose').onclick = () => $('getFileBtn').onclick();
$('filesRefresh').onclick = () => {
  $('fileList').textContent = '…'; filesAsked = performance.now(); send({ t: 'files.get' });
  // 예전 버전 PC 는 답하지 않는다
  setTimeout(() => { if (filesAsked && performance.now() - filesAsked > 2900) { $('fileList').textContent = T('이 PC 는 이 기능을 지원하지 않습니다. PC 의 FarHand 를 업데이트하세요.'); filesAsked = 0; } }, 3000);
};
function showFiles(m) {
  filesAsked = 0;
  const box = $('fileList'); box.innerHTML = '';
  if (!m.list.length) box.textContent = T('PC 클립보드에 복사한 파일이 없습니다.');
  for (const f of m.list) {
    const row = document.createElement('div'); row.className = 'f';
    const n = document.createElement('span'); n.textContent = f.name;
    const s = document.createElement('small'); s.textContent = fmtSize(f.size);
    const b = document.createElement('button'); b.textContent = T('받기'); b.className = 'primary';
    b.onclick = () => getFile(f);
    row.append(n, s, b); box.appendChild(row);
  }
  if (m.dirs) { const p = document.createElement('p'); p.className = 'hint'; p.textContent = T('폴더 {0}개는 받을 수 없어 뺐습니다 (파일만 됨).').replace('{0}', m.dirs); box.appendChild(p); }
}
function getFile(f) {
  toast(T('받는 중: ') + f.name, 3000);
  if (window.RNAndroid && RNAndroid.download) { RNAndroid.download(f.url, f.name); return; }   // 앱이 PC 인증서를 확인하며 다운로드/RemoteNow 에 저장
  const a = document.createElement('a'); a.href = f.url; a.download = f.name; document.body.appendChild(a); a.click(); a.remove();
}

// ── PC 전원 ──
const POWER_Q = { lock: '이 PC 를 잠글까요?', signout: '이 PC 에서 로그아웃할까요? 저장하지 않은 작업은 사라질 수 있습니다.', sleep: '이 PC 를 절전 모드로 바꿀까요? 연결이 끊깁니다.', restart: '이 PC 를 다시 시작할까요? 저장하지 않은 작업은 사라질 수 있습니다.', shutdown: '이 PC 를 끌까요? 저장하지 않은 작업은 사라질 수 있습니다. 다시 켜려면 Wake-on-LAN 이나 PC 앞의 전원 버튼이 필요합니다.' };
const POWER_N = { lock: '잠그기', signout: '로그아웃', sleep: '절전', restart: '다시 시작', shutdown: '끄기' };
$('powerBtn').onclick = () => { const p = $('power'); p.hidden = !p.hidden; $('powerBtn').classList.toggle('on', !p.hidden); };
$('powerClose').onclick = () => $('powerBtn').onclick();
for (const b of document.querySelectorAll('[data-power]')) b.onclick = async () => {
  const a = b.dataset.power;
  if (!await ask(T(POWER_Q[a]))) return;
  if (!sure({ t: 'power', a })) return; toast(T('보냄: ' + POWER_N[a]), 2500);
  $('power').hidden = true; $('powerBtn').classList.remove('on');
};

// ── 🧪 실험실 ──
function gotClip(text) {
  try {
    if (window.RNAndroid && RNAndroid.setClip) RNAndroid.setClip(text);
    else if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).catch(() => { });
  } catch { }
  $('clipText').value = text; toast(T('PC 클립보드를 받았습니다'));
}
const bindLab = (id, key, onChange) => { const el = $(id); el.checked = !!S[key]; el.onchange = () => { S[key] = el.checked; save(); onChange && onChange(el.checked); }; };
bindLab('labAutoQ', 'lab.autoQuality', on => { if (!on && autoQ) { autoQ = ''; connectVideo(); } });
bindLab('labClip', 'lab.clipSync', on => send({ t: 'clip.watch', on }));
// 안드로이드 앱의 실험실 '볼륨 키로 클릭': 볼륨 올림 = 왼쪽, 내림 = 오른쪽 버튼 (누르고 있으면 끌기)
window.rnLab = { volKey(b, isDown) { btn(b === 'right' ? 'right' : 'left', isDown ? 'down' : 'up'); if (isDown) vibrate(8); } };

/** 폰의 뒤로 버튼: 열려 있는 것을 하나 닫았으면 true (앱은 그때 화면을 나가지 않음) */
window.rnBack = () => {
  if (!$('ask').hidden) { $('askNo').click(); return true; }
  if (hook('back')) return true;
  const p = [...document.querySelectorAll('#view .panel')].find(e => !e.hidden);
  if (p) { p.hidden = true; for (const id of ['keysBtn', 'getFileBtn', 'powerBtn']) $(id).classList.remove('on'); return true; }
  if (!$('okb').hidden) { $('okbBtn').onclick(); return true; }
  if (!$('view').hidden && !$('bar').classList.contains('collapsed')) { $('handle').onclick(); return true; }
  return false;
};

function teardown() {
  closing = true; keysUp(true); napping = false;
  for (const w of [ctl, vid]) drop(w);
  ctl = vid = null; soundOff(); hook('end');
  try { if (dec && dec.state !== 'closed') dec.close(); } catch { }
  dec = null; air(false);
}
window.RN = { hooks: X, $, T, S, save, toast, ask, send, sure, open, combo, click, btn, moveAbs, scroll, vibrate, norm, zoomAt, layout, view, canvas, stat, aq, pad, clearMods, placeBar, connectVideo, applyMode, nalTypes, overlay, savePic, P2P, TK, CLIENT, EN, LANG,
  get rect() { return rect; }, get info() { return info; }, get desk() { return desk; }, get features() { return features; }, get online() { return !!ctl && ctl.readyState === 1; }, get closing() { return closing; }, get autoQ() { return autoQ; },
  /** 지켜보는 동안 화면 받기를 멈춤 (데이터 · 배터리) */
  pauseVideo() { if (vid) { vid.onclose = null; try { vid.close(); } catch { } vid = null; } } };

// 시작: 이 주소에 토큰이 없으면 앱이 같은 PC(지문)로 받아 둔 토큰을 씀
(async () => {
  // PC 가 아니라 웹사이트에서 열었고 코드가 없으면: 코드 넣기
  if (!P2P && /github\.io$|^localhost$/.test(location.hostname) && !location.pathname.includes('/host/')) {
    show('code');
    $('p2pGo').onclick = () => {
      const m = $('p2pCode').value.trim().match(/([\w\-]{20,24}\.[\w\-]{40,46})$/);
      if (!m) { $('p2pErr').textContent = T('코드가 올바르지 않습니다.'); return; }
      location.hash = 'p2p=' + m[1]; location.reload();
    };
    return;
  }
  if (P2P) {   // 인터넷 너머: 먼저 P2P 로 붙고 나서
    // 집에서 PIN 으로 연결해 둔 기기는 밖에서도 PIN 없이: 앱이 PC 인증서별로 보관한 토큰을 씀 (예전에는 이 화면에 토큰이 없다고 PC 화면의 PIN 을 다시 물었다)
    if (!token) { const t = await nativeGet(); if (t) token = localStorage[TK] = t; }
    if (!token) return startPair('');
    return begin();
  }
  if (!token) { const t = await nativeGet(); if (t) token = localStorage[TK] = t; }
  else nativeSet(token);   // 예전 버전에서 페어링한 토큰도 앱에 옮겨 둠
  if (token) start(); else startPair('');
})();
})();
