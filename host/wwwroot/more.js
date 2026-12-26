'use strict';
// FarHand 웹 클라이언트 2 — 자리 기억 · 붙여넣기 서랍 · 연결 살펴보기 · 지켜보기 · 내 손짓 · 두 화면 · (실험실) 한 손 포인터 · 화면 되감기.
// app.js 가 window.RN 에 걸어 둔 고리(hook)만 쓴다. 앞부분(FH)은 화면과 상관없는 계산이라 node 로 시험한다 (tests/more.test.js).
const FH = (() => {
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));

  /** 비밀번호처럼 보이는 글: 띄어쓰기 없는 8~64자에 소문자 · 대문자 · 숫자 · 기호 중 셋 이상, 주소 · 메일 · 경로는 빼고 */
  function looksSecret(text) {
    const s = String(text || '').trim();
    if (s.length < 8 || s.length > 64 || /\s/.test(s) || /[^\x21-\x7e]/.test(s)) return false;
    if (/^[a-z][a-z0-9+.-]*:\/\//i.test(s) || /^[\w.+-]+@[\w-]+(\.[\w-]+)+$/.test(s) || /^([a-z]:)?[\\/]/i.test(s) || /^([\w-]+\.)+[a-z]{2,}(\/\S*)?$/i.test(s)) return false;
    return [/[a-z]/, /[A-Z]/, /\d/, /[^A-Za-z0-9]/].filter(r => r.test(s)).length >= 3;
  }

  /** 움직인 길 → 방향 글자 (짧은 흔들림은 무시, 같은 방향은 합침), 최대 max 조각 */
  function segs(path, max = 5, step = 40) {
    const out = []; if (!path.length) return ''; let [ax, ay] = path[0];
    for (const [x, y] of path) {
      const dx = x - ax, dy = y - ay; if (Math.hypot(dx, dy) < step) continue;
      const d = Math.abs(dx) > Math.abs(dy) ? (dx > 0 ? 'R' : 'L') : (dy > 0 ? 'D' : 'U');
      if (out[out.length - 1] !== d) out.push(d);
      ax = x; ay = y;
    }
    return out.slice(0, max).join('');
  }
  const arrows = c => [...c].map(d => ({ U: '↑', D: '↓', L: '←', R: '→' })[d]).join('');

  const KEYS = new Set(['ctrl', 'shift', 'alt', 'win', 'enter', 'esc', 'tab', 'space', 'backspace', 'delete', 'insert', 'home', 'end', 'pageup', 'pagedown', 'left', 'up', 'right', 'down', 'printscreen', 'hangul', 'hanja', 'volup', 'voldown', 'mute', 'playpause', 'next', 'prev']);
  /** "Ctrl + Shift + S" → "ctrl+shift+s", 모르는 키가 있으면 null */
  function keyCombo(text) {
    const alias = { control: 'ctrl', del: 'delete', escape: 'esc', return: 'enter', pgup: 'pageup', pgdn: 'pagedown', windows: 'win', meta: 'win', '한/영': 'hangul' };
    const p = String(text || '').toLowerCase().split('+').map(k => k.trim()).filter(Boolean).map(k => alias[k] || k);
    if (!p.length || p.length > 5) return null;
    return p.every(k => KEYS.has(k) || /^[a-z0-9]$/.test(k) || /^f([1-9]|1\d|2[0-4])$/.test(k)) ? p.join('+') : null;
  }

  const MAX_STEPS = 30;
  /** 저장된 손짓에서 쓸 수 있는 것만 (다른 버전 · 깨진 자료) */
  function cleanSteps(list) {
    const num = v => typeof v === 'number' && v >= 0 && v <= 1;
    return (Array.isArray(list) ? list : []).filter(s => s && (
      s.a === 'key' ? keyCombo(s.keys) === s.keys :
      s.a === 'text' ? typeof s.text === 'string' && s.text.length > 0 && s.text.length <= 2000 :
      s.a === 'wait' ? s.ms >= 50 && s.ms <= 10000 :
      s.a === 'click' ? ['left', 'right', 'middle'].includes(s.b) && (s.x === undefined || num(s.x) && num(s.y)) :
      s.a === 'drag' ? num(s.x) && num(s.y) && num(s.x2) && num(s.y2) :
      s.a === 'scroll' ? Number.isFinite(s.dy) :
      s.a === 'spot' ? typeof s.id === 'string' : false)).slice(0, MAX_STEPS);
  }

  /** 기록: 보낸 입력 메시지 → 단계. 글자(txt · kd)는 비밀번호일 수 있어 적지 않고 typed 만 세워 알린다 */
  class Recorder {
    constructor() { this.steps = []; this.typed = false; this.at = null; this.down = null; }
    feed(o) {
      const S = this.steps, full = S.length >= MAX_STEPS;
      if (o.t === 'txt' || o.t === 'kd') { this.typed = true; return; }
      if (o.t === 'a') { this.at = { x: o.x, y: o.y, mon: o.mon }; if (this.down) this.down.to = this.at; return; }
      if (o.t === 'm') { this.at = null; return; }                 // 상대 이동: 어디인지 모름 → '지금 커서 자리에서'
      if (full) return;
      if (o.t === 'k') { const k = keyCombo(o.keys); if (k) S.push({ a: 'key', keys: k }); }
      else if (o.t === 's' && o.dy) { const l = S[S.length - 1]; if (l && l.a === 'scroll' && Math.sign(l.dy) === Math.sign(o.dy)) l.dy += o.dy; else S.push({ a: 'scroll', dy: o.dy }); }
      else if (o.t === 'b') {
        if (o.a === 'down') { this.down = { b: o.b, from: this.at, to: this.at }; return; }
        const d = this.down; this.down = null;
        if (o.a === 'up' && d && d.from && d.to && Math.hypot(d.from.x - d.to.x, d.from.y - d.to.y) > 0.01) { if (d.b === 'left') S.push({ a: 'drag', x: d.from.x, y: d.from.y, x2: d.to.x, y2: d.to.y, mon: d.from.mon }); return; }
        const p = d ? d.from : this.at;
        S.push(Object.assign({ a: 'click', b: o.b }, p && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1 ? p : {}));
      }
    }
  }

  /** 화면 되감기: 받은 그대로의 압축 프레임을 메모리에만. 언제나 키프레임에서 시작하고, 시간 · 크기를 넘으면 앞의 묶음부터 버림 */
  class Ring {
    constructor(secs = 30, maxBytes = 48 << 20) { this.secs = secs; this.max = maxBytes; this.clear(); }
    clear() { this.f = []; this.bytes = 0; }
    push(d, key, t, codec) {
      if (!this.f.length && !key) return;
      if (this.f.length && codec && this.f[0].codec !== codec) { this.clear(); if (!key) return; }
      this.f.push({ d, key, t, codec }); this.bytes += d.length;
      if (key) this.trim(t);
    }
    /** 앞에서 한 묶음씩 (다음 키프레임이 있을 때만) */
    trim(now) {
      while (true) {
        let n = 1; while (n < this.f.length && !this.f[n].key) n++;
        if (n >= this.f.length || !(now - this.f[n].t >= this.secs * 1000 || this.bytes > this.max)) return;
        for (let i = 0; i < n; i++) this.bytes -= this.f[i].d.length;
        this.f.splice(0, n);
      }
    }
    get span() { return this.f.length ? this.f[this.f.length - 1].t - this.f[0].t : 0; }
    /** 처음부터 ms 뒤의 그림을 만들려면 풀어야 하는 프레임들 (키프레임부터) */
    upTo(ms) {
      if (!this.f.length) return [];
      const t = this.f[0].t + ms; let i = this.f.length - 1; while (i > 0 && this.f[i].t > t) i--;
      let k = i; while (k > 0 && !this.f[k].key) k--;
      return this.f.slice(k, i + 1);
    }
  }

  /** 지금 보이는 곳 ↔ 기억하는 자리 (배율 + 가운데, 화면 크기와 상관없이) */
  function toSpot(rect, W, H, s) { return { s: +s.toFixed(3), cx: +clamp((W / 2 - rect.l) / rect.w, 0, 1).toFixed(4), cy: +clamp((H / 2 - rect.t) / rect.h, 0, 1).toFixed(4) }; }
  function fromSpot(spot, W, H, cw, ch) {
    const k = Math.min(W / cw, H / ch), s = clamp(spot.s, 1, 5), w = cw * k * s, h = ch * k * s;
    return s <= 1.001 ? { s: 1, x: 0, y: 0 } : { s, x: W / 2 - spot.cx * w, y: H / 2 - spot.cy * h };
  }

  /** 가장자리에 가까워지면 확대한 화면을 얼마나 밀어야 하는지 */
  function follow(px, py, W, H, edge = 60) {
    const f = (p, L) => { const e = Math.min(edge, L / 4); return p < e ? e - p : p > L - e ? L - e - p : 0; };
    return { dx: f(px, W), dy: f(py, H) };
  }

  const pct = (a, p) => { const s = [...a].sort((x, y) => x - y); return s.length ? s[Math.min(s.length - 1, Math.floor(p * s.length))] : 0; };
  /** 연결 살펴보기의 판단. h = PC 가 준 값(옛 PC 는 null), c = 이 기기의 값 { rtts, decMs, drops, fps } */
  function judge(h, c) {
    const rtt = pct(c.rtts, .5), jit = pct(c.rtts, .9) - pct(c.rtts, .1);
    const net = { id: 'net', rtt, jit, waiting: h ? h.waiting : null, dropped: h ? h.dropped : null, level: 0 };
    if (rtt > 150 || h && (h.dropped > 0 || h.waiting > 10)) net.level = 2;
    else if (rtt > 60 || jit > 80 || h && (h.waiting > 4 || h.sendMs > 20)) net.level = 1;
    if (!c.rtts.length) net.level = -1;
    const dev = { id: 'dev', decMs: c.decMs, drops: c.drops, level: c.drops > 2 || c.decMs > 60 ? 2 : c.drops > 0 || c.decMs > 30 ? 1 : 0 };
    if (!h) return { rows: [net, dev], worst: worst([net, dev]) };
    const pc = { id: 'pc', cpu: h.cpu, level: h.cpu < 0 ? -1 : h.cpu >= 85 ? 1 : 0 };
    const share = h.want ? h.made / h.want : 1;
    const enc = { id: 'enc', made: h.made, want: h.want, name: h.encoder, gdi: h.gdi, soft: h.encoder === 'libx264', idle: h.idleSkip, level: h.idleSkip ? 0 : share < .6 ? 2 : share < .85 ? 1 : 0 };
    // PC 전체가 바빠서 화면을 못 만드는 것이면 PC 쪽이 원인. 바빠도 화면이 제때 나오면 표시만 하고 느리다고 하지 않음
    const cause = enc.level > 0 && pc.level > 0; if (cause) pc.level = 2;
    return { rows: [net, pc, enc, dev], worst: worst(cause ? [pc, enc, net, dev] : [enc, net, dev]) };
  }
  function worst(rows) { let w = null; for (const r of rows) if (r.level > 0 && (!w || r.level > w.level)) w = r; return w ? w.id : null; }

  return { clamp, looksSecret, segs, arrows, keyCombo, cleanSteps, Recorder, Ring, toSpot, fromSpot, follow, judge, MAX_STEPS };
})();
if (typeof module !== 'undefined') module.exports = FH;

if (typeof window !== 'undefined' && window.RN) (() => {
const R = window.RN, X = R.hooks, { $, T, S, save, toast, ask, send, vibrate } = R;

Object.assign(R.EN, {
  '자리':'Spots','자리 기억':'Spots','전체 보기':'Whole screen','＋ 지금 자리':'+ This view','고치기':'Edit','다 고침':'Done','자리 {0}':'Spot {0}','이 자리의 이름':'Name of this spot','지금 보는 곳으로 바꾸기':'Replace with this view','지우기':'Delete','저장':'Save','자리는 12개까지 기억합니다':'Up to 12 spots are kept','모니터 {0}':'Monitor {0}','화면을 키우거나 옮긴 뒤 ＋ 를 누르면 그곳을 기억합니다. 누르면 바로 갑니다.':'Zoom or move the screen, then press + to remember the place. Tap a spot to go there.','그 모니터가 지금 연결되어 있지 않습니다':'That monitor is not connected now',
  '서랍에 넣기':'Keep in drawer','사진 보내기':'Send a picture','붙여넣기 서랍':'Paste drawer','누르면 PC 의 커서 자리에 바로 붙여 넣습니다. 서랍은 이 기기와 이 PC 에만 저장되고, 페어링을 지우면 함께 지워집니다. 사진은 저장하지 않고 이 화면을 닫을 때까지만 둡니다.':'Tap an item to paste it at the cursor on the PC. The drawer is kept only on this device and this PC, and goes away when the pairing is removed. Pictures are never saved; they stay until you close this screen.',
  '한 번만 보내기 (비밀번호)':'Send once (password)','한 번만 입력':'Type once','키보드로 입력한 뒤 바로 지웁니다. 서랍이나 클립보드에 남지 않습니다.':'Typed as keys, then cleared. It is not left in the drawer or the clipboard.','비밀번호처럼 보여서 서랍에 넣지 않았습니다. 아래의 한 번만 보내기를 쓰세요.':'This looks like a password, so it was not kept. Use Send once below.','서랍에 넣었습니다':'Kept in the drawer','서랍이 가득 찼습니다 (30개 · 글 하나에 4,000자까지)':'The drawer is full (30 items, 4,000 characters each)','붙여 넣었습니다':'Pasted','클립보드에 넣었습니다 (보기 전용이라 붙여 넣지는 않음)':'Put on the clipboard (not pasted: view only)','PC 클립보드에 넣지 못했습니다':'Could not reach the PC clipboard','보기 전용에서는 입력할 수 없습니다':'Typing is off in view only','비밀번호로 표시된 내용이라 한 번만 보내기 칸에 넣었습니다':'The PC marked this as private, so it was put in Send once','사진을 보내는 중…':'Sending the picture…','사진을 보내지 못했습니다':'Could not send the picture','사진':'Picture',
  '연결 살펴보기':'Connection check','지금은 느린 곳이 없습니다':'Nothing is slow right now','재는 중…':'Measuring…','네트워크':'Network','PC':'PC','화면 만들기':'Making the picture','이 기기':'This device',
  '네트워크가 느립니다':'The network is slow','PC 가 바쁩니다':'The PC is busy','PC 가 화면을 제때 만들지 못합니다':'The PC cannot make the picture fast enough','이 기기가 화면을 제때 풀지 못합니다':'This device cannot show the picture fast enough',
  '공유기에 가까이 가거나 5GHz Wi-Fi 를 쓰고, 화질을 낮춰 보세요.':'Move closer to the router, use 5 GHz Wi-Fi, or lower the quality.','PC 에서 무거운 작업이 돌고 있습니다. 끝날 때까지 화질을 낮추면 조금 나아집니다.':'Something heavy is running on the PC. Lowering the quality helps a little until it is done.','화질을 낮추면 만드는 양이 줄어 빨라집니다.':'A lower quality means less to make.','화질을 낮추거나, 켜져 있는 다른 앱을 닫아 보세요.':'Lower the quality or close other apps on this device.',
  '화질을 한 단계 낮추기':'Lower the quality one step','응답 {0} ms · 흔들림 {1} ms':'Reply {0} ms · varies {1} ms','보내려고 기다린 화면 {0}장 · 버린 화면 {1}장':'{0} frames waiting · {1} dropped','CPU {0}%':'CPU {0}%','초당 {0}장 / {1}장 · {2}':'{0} of {1} frames a second · {2}','화면이 그대로면 보내지 않는 설정이라 재지 않습니다':'Not measured: idle frames are skipped','CPU 로 만드는 중':'made by the CPU','느린 화면 잡기 방식':'slower screen capture','푸는 데 {0} ms · 건너뜀 {1}':'{0} ms to decode · {1} skipped',
  'PC 쪽은 PC 의 FarHand 가 1.8.0 이상이어야 볼 수 있습니다. PC 의 FarHand 첫 화면에 서비스 업데이트 단추가 있으면 눌러 주세요.':'The PC side needs FarHand 1.8.0 or later on the PC. If its first page shows Update service, press it.',
  '지켜보기':'Watch','지켜볼 곳을 끌어서 네모로 고르세요':'Drag a box around the part to watch','이 부분이':'When this part','바뀌면 알림':'changes','멈추면 알림':'stops moving','얼마 동안 그대로면':'Still for','얼마나 바뀌면':'How much change','조금만 바뀌어도':'Any small change','보통으로':'Normal','크게 바뀔 때만':'Only a big change','지켜보기 시작':'Start watching','다시 고르기':'Choose again','지켜보는 동안 화면 끄기 (데이터 · 배터리 절약)':'Turn the picture off while watching (saves data and battery)',
  '지켜보는 중':'Watching','쉬는 중 (PC 가 잠겨 있음)':'Paused (the PC is locked)','그만 지켜보기':'Stop watching','화면 보기':'Show the screen','PC 가 이 부분만 견줍니다. 그림은 저장하지 않습니다. 알림은 이 화면이 열려 있을 때 옵니다. 연결이 끊기면 PC 가 이어서 지켜보고, 다시 연결할 때 알려 줍니다.':'The PC compares only this part and saves no pictures. The alert comes while this screen is open. If the connection drops, the PC keeps watching and tells you when you reconnect.',
  '지켜보던 곳이 바뀌었습니다':'The part you watched has changed','지켜보던 곳이 멈췄습니다':'The part you watched has stopped','지켜보기가 끝났습니다 (12시간)':'Watching ended (12 hours)','PC 에서 그 부분을 볼 수 없어 지켜보기를 멈췄습니다':'Watching stopped: the PC could not read that part','다시 지켜보기':'Watch again','{0} 전':'{0} ago','방금':'just now','{0}초':'{0} s','{0}분':'{0} min','{0}시간':'{0} h','너무 작습니다. 조금 더 크게 고르세요':'Too small. Choose a larger part','다른 기기들이 이미 네 곳을 지켜보고 있습니다':'Other devices are already watching four places','지켜보기를 시작하지 못했습니다':'Could not start watching',
  '내 손짓':'My gestures','새 손짓':'New gesture','손짓 고치기':'Edit gesture','여기에 한 획으로 그리세요 (꺾어도 됩니다)':'Draw one stroke here (corners are fine)','조금 더 크게 그리세요':'Draw it a little larger','이름':'Name','할 일':'What it does','＋ 키':'+ Keys','＋ 글':'+ Text','＋ 기다리기':'+ Wait','＋ 자리로':'+ Go to spot','● 따라 하며 기록':'● Record what I do','기록 끝내기':'Finish recording','기록 중 · {0}단계':'Recording · {0} steps','글자는 비밀번호일 수 있어 기록하지 않았습니다. 필요하면 ＋ 글 로 넣으세요.':'Typed text was not recorded, since it may be a password. Add it with + Text if needed.',
  '키 (예: ctrl+shift+s)':'Keys (for example ctrl+shift+s)','넣을 글':'Text to type','기다릴 시간 (초)':'Seconds to wait','모르는 키입니다':'Unknown key','비밀번호처럼 보이는 글은 손짓에 넣지 않습니다':'Text that looks like a password is not kept in gestures','해 보기':'Try it','할 일을 하나 이상 넣으세요':'Add at least one step','먼저 획을 그리세요':'Draw the stroke first','이 획은 이미 쓰고 있습니다: ':'This stroke is already used: ','기본 손짓 {0} 대신 쓰입니다':'Replaces the built-in gesture {0}','손짓은 20개까지 만들 수 있습니다':'Up to 20 gestures','제스처 방식에서 그리면 실행됩니다. 여기서 눌러도 됩니다. 실행하는 중에 화면을 누르면 멈춥니다.':'Draw it in gesture mode to run it, or press it here. Touch the screen while it runs to stop.','아직 만든 손짓이 없습니다.':'No gestures of your own yet.','멈췄습니다':'Stopped','보안 화면이라 멈췄습니다':'Stopped: secure screen','클릭':'Click','오른쪽 클릭':'Right click','가운데 클릭':'Middle click','끌기':'Drag','스크롤 ↑':'Scroll ↑','스크롤 ↓':'Scroll ↓','{0}초 기다리기':'Wait {0} s','자리로: {0}':'Go to: {0}','(없어진 자리)':'(deleted spot)','커서 자리에서 ':'At the cursor: ','실행':'Run',
  '작게 함께':'Small second view','두 화면':'Two screens','누르면 큰 화면과 바꿉니다':'Tap to swap with the large view',
  '한 손 포인터':'One-hand pointer','엄지 자리에 작은 판을 띄웁니다. 문지르면 포인터가 화면 전체를 다니고, 확대한 화면도 따라옵니다. 터치 방식과 함께 쓰면 손가락이 두 번 전해질 수 있습니다.':'Shows a small pad under your thumb. Rub it to move the pointer over the whole screen; a zoomed view follows. Together with Touch mode some apps may take it as a second finger.','왼손':'Left hand','오른손':'Right hand',
  '화면 되감기':'Rewind the screen','되감기':'Rewind','이 기기가 받은 마지막 30초를 메모리에 두었다가 다시 보여 줍니다. 메모리를 최대 48MB 더 쓰고, 화질이 높으면 30초보다 짧아집니다. 연결을 끊거나 끄면 바로 지워집니다.':'Keeps the last 30 seconds this device received in memory and shows them again. Uses up to 48 MB more; at high quality it is shorter than 30 seconds. Erased when you disconnect or turn it off.','{0}초 전':'{0} s ago','지금':'Now','이 장면 저장':'Save this frame','지금으로':'Back to now','아직 모은 화면이 없습니다':'Nothing collected yet',
  '이 폰의 FarHand 앱을 업데이트하면 쓸 수 있습니다':'Update the FarHand app on this phone to use this','손 바꾸기':'Switch hand'
});
const F = (s, ...a) => T(s).replace(/\{(\d)\}/g, (_, i) => a[i]);
/** 작은 요소 만들기: el('div', { class, text, onclick }, 자식…) */
function el(tag, p = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(p)) if (k === 'class') e.className = v; else if (k === 'text') e.textContent = v; else if (k.startsWith('on')) e[k] = v; else if (typeof v === 'boolean') e[k] = v; else e.setAttribute(k, v);
  e.append(...kids.filter(k => k != null)); return e;
}
const icon = d => { const s = el('span'); s.innerHTML = `<svg class="rn-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${d}"/></svg>`; return s.firstChild; };
const view = $('view'), uid = () => Math.random().toString(36).slice(2, 9);
function tool(id, label, d, before) { const b = el('button', { id }, icon(d), el('b', { text: T(label) })); $(before).before(b); return b; }
/** 아래 패널 하나 (처음 열 때 만듦). 같은 자리의 다른 패널은 닫는다 */
const panels = {};
function panel(id, build, cls = '') {
  let p = panels[id];
  if (!p) { p = panels[id] = el('div', { id, class: 'panel ' + cls, hidden: true }); view.append(p); p.build = build; }
  return p;
}
function openPanel(p) { for (const q of view.querySelectorAll('.panel')) if (q !== p) q.hidden = true; p.build(p); p.hidden = false; $('bar').classList.add('collapsed'); R.placeBar(); }
const toggle = p => { if (p.hidden) openPanel(p); else p.hidden = true; };
const closeBtn = p => el('button', { text: T('닫기'), onclick: () => p.hidden = true });

// ── 이 PC 에 기기별로 두는 목록 (자리 · 손짓 · 서랍). 옛 PC 면 이 기기에만 ──
const SK = 'rn_store' + (R.P2P ? '_' + R.P2P.split('.')[0] : '');
let store = {}; try { store = JSON.parse(localStorage[SK] || '{}'); } catch { }
const listOf = k => { try { const v = JSON.parse(store[k].v); return Array.isArray(v) ? v : []; } catch { return []; } };
const data = { views: listOf('views'), gestures: listOf('gestures'), drawer: listOf('drawer') };
const keepLocal = () => { try { localStorage[SK] = JSON.stringify(store); } catch { } };
const pushT = {};
function put(k) {
  store[k] = { v: JSON.stringify(data[k]), at: Date.now() }; keepLocal();
  clearTimeout(pushT[k]); pushT[k] = setTimeout(() => R.features.has('store') && send({ t: 'store.set', k, v: store[k].v, at: store[k].at }), 600);
}
function gotStore(m) {
  for (const k of Object.keys(data)) {
    const mine = store[k], pc = m.v[k];
    if (pc && (!mine || pc.at > mine.at)) { store[k] = { v: pc.v, at: pc.at }; data[k] = listOf(k); }
    else if (mine && (!pc || mine.at > pc.at)) send({ t: 'store.set', k, v: mine.v, at: mine.at });
  }
  keepLocal(); refresh();
}
const refresh = () => { for (const p of Object.values(panels)) if (!p.hidden && p.live) p.build(p); if (R.S.mode === 'gesture') R.applyMode(); };
X.forget = () => { localStorage.removeItem(SK); store = {}; for (const k in data) data[k] = []; };

// ── 자리 기억 ──
let wantSpot = null, editSpots = false;
const monOf = i => R.info && R.info.monitors && R.info.monitors.find(m => m.i === i);
function goSpot(v) {
  if (R.info && v.mon !== R.info.mon) {
    if (!monOf(v.mon)) { toast(T('그 모니터가 지금 연결되어 있지 않습니다')); return false; }
    wantSpot = v; S.mon = v.mon; save(); R.connectVideo(); return true;
  }
  const to = FH.fromSpot(v, innerWidth, innerHeight, R.canvas.width || 16, R.canvas.height || 9), from = { ...R.view }, t0 = performance.now();
  if (from.s === 1) { from.x = R.rect.l; from.y = R.rect.t; }
  clearTimeout(goSpot.t); cancelAnimationFrame(goSpot.r);
  const end = () => { cancelAnimationFrame(goSpot.r); clearTimeout(goSpot.t); Object.assign(R.view, to); R.layout(); };
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) { end(); return true; }
  const step = now => { const k = Math.min(1, (now - t0) / 180), e = 1 - (1 - k) ** 3; if (k >= 1) return end(); for (const a of ['s', 'x', 'y']) R.view[a] = from[a] + (to[a] - from[a]) * e; R.layout(); goSpot.r = requestAnimationFrame(step); };
  goSpot.r = requestAnimationFrame(step); goSpot.t = setTimeout(end, 260);   // 그리기가 늦어도 꼭 도착
  return true;
}
/** 자리의 작은 그림: 모니터 안에서 어디인지 (화면 내용은 담지 않음) */
function spotMap(v) {
  const m = monOf(v.mon) || { w: 16, h: 9 }, w = 30, h = Math.max(12, Math.min(30, Math.round(w * m.h / m.w)));
  const sw = Math.max(5, w / v.s), sh = Math.max(4, h / v.s), x = FH.clamp(v.cx * w - sw / 2, 0, w - sw), y = FH.clamp(v.cy * h - sh / 2, 0, h - sh);
  const e = el('i', { class: 'map', style: `width:${w}px;height:${h}px` }, el('i', { style: `left:${x}px;top:${y}px;width:${sw}px;height:${sh}px` })); return e;
}
const spotsP = panel('spots', p => {
  p.live = true; p.replaceChildren();
  const row = el('div', { class: 'strip' });
  row.append(el('button', { class: 'chip', text: T('전체 보기'), onclick: () => goSpot({ s: 1, cx: .5, cy: .5, mon: R.info ? R.info.mon : 0 }) }));
  const many = R.info && R.info.monitors && R.info.monitors.length > 1;
  for (const v of data.views) row.append(el('button', { class: 'chip' + (editSpots === v.id ? ' on' : ''), title: many ? F('모니터 {0}', v.mon + 1) : '', onclick: () => { if (editSpots) { editSpots = v.id; p.build(p); } else { goSpot(v); vibrate(8); } } }, spotMap(v), el('span', { text: v.name })));
  row.append(el('button', { class: 'chip add', text: T('＋ 지금 자리'), onclick: () => {
    if (!R.info) return; if (data.views.length >= 12) { toast(T('자리는 12개까지 기억합니다')); return; }
    let n = data.views.length + 1; while (data.views.some(v => v.name === F('자리 {0}', n))) n++;
    data.views.push({ id: uid(), name: F('자리 {0}', n), mon: R.info.mon, ...FH.toSpot(R.rect, innerWidth, innerHeight, R.view.s) }); put('views'); p.build(p); vibrate(8);
  } }));
  p.append(row);
  const v = data.views.find(q => q.id === editSpots);
  if (v) p.append(el('div', { class: 'row' }, el('input', { value: v.name, maxlength: 20, 'aria-label': T('이 자리의 이름'), oninput: e => { v.name = e.target.value.trim() || v.name; put('views'); } }),
    el('button', { text: T('지금 보는 곳으로 바꾸기'), onclick: () => { Object.assign(v, { mon: R.info.mon }, FH.toSpot(R.rect, innerWidth, innerHeight, R.view.s)); put('views'); p.build(p); } }),
    el('button', { text: T('지우기'), onclick: () => { data.views = data.views.filter(q => q !== v); editSpots = data.views.length ? true : false; put('views'); p.build(p); } })));
  if (!data.views.length) p.append(el('p', { class: 'hint', text: T('화면을 키우거나 옮긴 뒤 ＋ 를 누르면 그곳을 기억합니다. 누르면 바로 갑니다.') }));
  p.append(el('div', { class: 'row end' }, data.views.length ? el('button', { text: T(editSpots ? '다 고침' : '고치기'), onclick: () => { editSpots = !editSpots; p.build(p); } }) : null, closeBtn(p)));
}, 'slim');
tool('spotBtn', '자리', 'M12 21s-6-5.6-6-11a6 6 0 0 1 12 0c0 5.400-6 11-6 11zm0-13a2.200 2.200 0 1 0 0 4.400 2.200 2.200 0 0 0 0-4.400z', 'audioBtn').onclick = () => { editSpots = false; toggle(spotsP); };

X.info = m => {
  if (wantSpot && m.mon === wantSpot.mon) { const v = wantSpot; wantSpot = null; const to = FH.fromSpot(v, innerWidth, innerHeight, m.w, m.h); Object.assign(R.view, to); R.layout(); }
  $('pipBtn') && ($('pipBtn').hidden = !(m.monitors && m.monitors.length > 1)); pipInfo(m);
  if (ring) ring.clear();
  if (!spotsP.hidden) spotsP.build(spotsP);
};
X.ready = () => { if (R.features.has('store')) send({ t: 'store.get' }); if (R.features.has('watch')) send({ t: 'watch.get' }); };
X.ctl = m => {
  if (m.t === 'store') gotStore(m);
  else if (m.t === 'clip.ok') { const r = acks.get(m.ack); if (r) { acks.delete(m.ack); r(m.ok); } }
  else if (m.t === 'health') { if (!healthP.hidden) { lastHealth = m; healthP.show(); } }
  else if (m.t === 'watch') gotWatch(m);
};
// ── 붙여넣기 서랍 (클립보드 패널 안) ──
const acks = new Map(); let ackN = 0;
const wait = ms => new Promise(r => setTimeout(r, ms));
async function pasteKey() { if (S.viewOnly) { toast(T('클립보드에 넣었습니다 (보기 전용이라 붙여 넣지는 않음)')); return; } R.clearMods(); if (R.sure({ t: 'k', keys: 'ctrl+v' })) toast(T('붙여 넣었습니다')); vibrate(8); }
async function pasteText(text) {
  if (R.features.has('clipack')) {   // PC 클립보드에 들어간 것을 확인하고 나서 붙여넣기
    const id = ++ackN; const ok = await new Promise(r => { acks.set(id, r); send({ t: 'clip.set', text, ack: id }); setTimeout(() => r(false), 5000); });
    acks.delete(id); if (!ok) { toast(T('PC 클립보드에 넣지 못했습니다')); return; }
  } else { send({ t: 'clip.set', text }); await wait(350); }
  await pasteKey();
}
const pics = [];   // 이 화면이 열려 있는 동안만 { blob, url }
async function shrink(file) {
  const b = await createImageBitmap(file), k = Math.min(1, 4096 / Math.max(b.width, b.height)), c = el('canvas');
  c.width = Math.max(1, Math.round(b.width * k)); c.height = Math.max(1, Math.round(b.height * k)); c.getContext('2d').drawImage(b, 0, 0, c.width, c.height); b.close();
  const as = (t, q) => new Promise(r => c.toBlob(r, t, q)); const png = await as('image/png');
  return png && png.size < 6 << 20 ? png : as('image/jpeg', .92);
}
function sendPic(blob) {
  return new Promise(res => {
    let done = false; const end = ok => { if (done) return; done = true; try { ws.close(); } catch { } res(ok); };
    const ws = R.open('pic', null, m => { if (m && m.t === 'pic') end(m.ok); }, () => end(false), async () => ws.send(await blob.arrayBuffer()));
    setTimeout(() => end(false), 120000);
  });
}
async function addPic(file) {
  if (!R.features.has('pic')) { toast(T('이 PC 는 이 기능을 지원하지 않습니다. PC 의 FarHand 를 업데이트하세요.'), 3500); return; }
  let blob; try { blob = await shrink(file); } catch { toast(T('사진을 보내지 못했습니다')); return; }
  const p = { blob, url: URL.createObjectURL(blob) }; pics.unshift(p); while (pics.length > 6) URL.revokeObjectURL(pics.pop().url);
  drawDrawer(); await usePic(p);
}
async function usePic(p) { toast(T('사진을 보내는 중…'), 60000); if (await sendPic(p.blob)) await pasteKey(); else toast(T('사진을 보내지 못했습니다'), 3000); }
/** 옛 앱(1.7 까지)은 파일 고르기 화면을 띄우지 못해 눌러도 아무 일이 없었다 */
function canPick() { if (!window.RNAndroid || RNAndroid.features) return true; toast(T('이 폰의 FarHand 앱을 업데이트하면 쓸 수 있습니다'), 3500); return false; }
{ const go = $('fileBtn').onclick; $('fileBtn').onclick = () => { if (canPick()) go(); }; }
const picIn = el('input', { type: 'file', accept: 'image/*', hidden: true }); picIn.onchange = async () => { const f = picIn.files[0]; picIn.value = ''; if (f) await addPic(f); }; view.append(picIn);
const drawBox = el('div', { id: 'drawer' }), once = el('input', { id: 'once', type: 'password', autocomplete: 'off', 'aria-label': T('한 번만 보내기 (비밀번호)'), placeholder: T('한 번만 보내기 (비밀번호)') });
function sendOnce() {
  if (!once.value || !R.sure({ t: 'txt', text: once.value })) return; once.value = ''; $('clip').hidden = true;
}
once.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); sendOnce(); } };
{
  const row = $('clip').querySelector('.row');
  row.insertBefore(el('button', { id: 'clipKeep', text: T('서랍에 넣기'), onclick: () => {
    const t = $('clipText').value; if (!t.trim()) return;
    if (FH.looksSecret(t)) { toast(T('비밀번호처럼 보여서 서랍에 넣지 않았습니다. 아래의 한 번만 보내기를 쓰세요.'), 4000); return; }
    if (data.drawer.some(i => i.text === t)) { toast(T('서랍에 넣었습니다')); return; }
    if (t.length > 4000 || data.drawer.length >= 30 || JSON.stringify(data.drawer).length + t.length > 28000) { toast(T('서랍이 가득 찼습니다 (30개 · 글 하나에 4,000자까지)'), 3000); return; }
    data.drawer.unshift({ id: uid(), text: t }); put('drawer'); drawDrawer(); toast(T('서랍에 넣었습니다'));
  } }), $('clipClose'));
  row.insertBefore(el('button', { id: 'picBtn', text: T('사진 보내기'), onclick: () => { if (canPick()) picIn.click(); } }), $('clipClose'));
  $('clip').append(drawBox, el('div', { class: 'row once' }, once, el('button', { id: 'onceBtn', text: T('한 번만 입력'), onclick: sendOnce })), el('p', { class: 'hint', text: T('키보드로 입력한 뒤 바로 지웁니다. 서랍이나 클립보드에 남지 않습니다.') }));
  $('clip').addEventListener('paste', e => { const f = [...(e.clipboardData ? e.clipboardData.files : [])].find(q => q.type.startsWith('image/')); if (f) { e.preventDefault(); addPic(f); } });
  const was = $('clipBtn').onclick; $('clipBtn').onclick = async () => { drawDrawer(); if ($('clip').hidden) { for (const q of view.querySelectorAll('.panel')) q.hidden = true; $('bar').classList.add('collapsed'); R.placeBar(); } else once.value = ''; await was(); };
  const shut = $('clipClose').onclick; $('clipClose').onclick = () => { once.value = ''; shut(); };
}
function drawDrawer() {
  drawBox.replaceChildren(); if (!data.drawer.length && !pics.length) return;
  drawBox.append(el('h4', { text: T('붙여넣기 서랍') }));
  const list = el('div', { class: 'items' });
  for (const p of pics) list.append(el('div', { class: 'it' }, el('button', { class: 'go', onclick: () => usePic(p) }, el('img', { src: p.url, alt: T('사진') })), el('button', { class: 'x', text: '✕', 'aria-label': T('지우기'), onclick: () => { URL.revokeObjectURL(p.url); pics.splice(pics.indexOf(p), 1); drawDrawer(); } })));
  for (const i of data.drawer) list.append(el('div', { class: 'it' }, el('button', { class: 'go', text: i.text.trim().split('\n')[0].slice(0, 60), title: i.text.slice(0, 300), onclick: () => pasteText(i.text) }), el('button', { class: 'x', text: '✕', 'aria-label': T('지우기'), onclick: () => { data.drawer = data.drawer.filter(q => q !== i); put('drawer'); drawDrawer(); } })));
  drawBox.append(list, el('p', { class: 'hint', text: T('누르면 PC 의 커서 자리에 바로 붙여 넣습니다. 서랍은 이 기기와 이 PC 에만 저장되고, 페어링을 지우면 함께 지워집니다. 사진은 저장하지 않고 이 화면을 닫을 때까지만 둡니다.') }));
}
X.hiddenClip = text => { once.value = text; $('clip').hidden = false; toast(T('비밀번호로 표시된 내용이라 한 번만 보내기 칸에 넣었습니다'), 3500); };

// ── 연결 살펴보기 (화질 옆의 숫자를 누름) ──
let lastHealth = null, healthT = 0, rtts = [], drops0 = 0;
X.rtt = v => { rtts.push(v); if (rtts.length > 20) rtts.shift(); };
const healthP = panel('health', p => {
  p.replaceChildren(el('h3', { text: T('연결 살펴보기') }), p.body = el('div'), el('div', { class: 'row end' }, closeBtn(p)));
  lastHealth = null; rtts = []; drops0 = R.stat.dropsAll; p.start = performance.now(); p.show();
  clearInterval(healthT); healthT = setInterval(() => {
    if (p.hidden) { clearInterval(healthT); return; }
    send({ t: 'ping', c: performance.now() });
    if (R.features.has('health') && R.info) send({ t: 'health', sid: R.info.sid }); else p.show();
  }, 1000);
});
const QUAL = ['low', 'mid', 'high', 'max'];
healthP.show = () => {
  const p = healthP, box = p.body, h = lastHealth, drops = R.stat.dropsAll - drops0; drops0 = R.stat.dropsAll;
  box.replaceChildren();
  if (performance.now() - p.start < 2500 || (R.features.has('health') && !h)) { box.append(el('p', { class: 'verdict', text: T('재는 중…') })); return; }
  const j = FH.judge(h, { rtts, decMs: Math.round(R.stat.decMs), drops }); p.last = j;
  box.append(el('p', { class: 'verdict' + (j.worst ? ' bad' : ''), text: T({ net: '네트워크가 느립니다', pc: 'PC 가 바쁩니다', enc: 'PC 가 화면을 제때 만들지 못합니다', dev: '이 기기가 화면을 제때 풀지 못합니다' }[j.worst] || '지금은 느린 곳이 없습니다') }));
  if (j.worst) {
    box.append(el('p', { class: 'hint', text: T({ net: '공유기에 가까이 가거나 5GHz Wi-Fi 를 쓰고, 화질을 낮춰 보세요.', pc: 'PC 에서 무거운 작업이 돌고 있습니다. 끝날 때까지 화질을 낮추면 조금 나아집니다.', enc: '화질을 낮추면 만드는 양이 줄어 빨라집니다.', dev: '화질을 낮추거나, 켜져 있는 다른 앱을 닫아 보세요.' }[j.worst]) }));
    const cur = QUAL.indexOf(R.autoQ || S.q || 'high');
    if (cur > 0) box.append(el('div', { class: 'row' }, el('button', { class: 'primary', text: T('화질을 한 단계 낮추기'), onclick: () => { $('qSel').value = QUAL[cur - 1]; $('qSel').onchange(); p.build(p); } })));
  }
  for (const r of j.rows) {
    const name = { net: '네트워크', pc: 'PC', enc: '화면 만들기', dev: '이 기기' }[r.id];
    const text = r.id === 'net' ? F('응답 {0} ms · 흔들림 {1} ms', r.rtt, r.jit) + (r.waiting == null ? '' : ' · ' + F('보내려고 기다린 화면 {0}장 · 버린 화면 {1}장', r.waiting, r.dropped))
      : r.id === 'pc' ? (r.cpu < 0 ? '–' : F('CPU {0}%', r.cpu))
      : r.id === 'enc' ? (r.idle ? T('화면이 그대로면 보내지 않는 설정이라 재지 않습니다') : F('초당 {0}장 / {1}장 · {2}', Math.round(r.made), r.want, r.name) + (r.soft ? ' · ' + T('CPU 로 만드는 중') : '') + (r.gdi ? ' · ' + T('느린 화면 잡기 방식') : ''))
      : F('푸는 데 {0} ms · 건너뜀 {1}', r.decMs, r.drops);
    box.append(el('div', { class: 'part l' + r.level }, el('i'), el('b', { text: T(name) }), el('span', { text })));
  }
  if (!h) box.append(el('p', { class: 'hint', text: T('PC 쪽은 PC 의 FarHand 가 1.8.0 이상이어야 볼 수 있습니다. PC 의 FarHand 첫 화면에 서비스 업데이트 단추가 있으면 눌러 주세요.') }));
};
Object.assign($('stat'), { tabIndex: 0, title: T('연결 살펴보기'), onclick: () => toggle(healthP), onkeydown: e => { if (e.key === 'Enter') { e.preventDefault(); toggle(healthP); } } }); $('stat').setAttribute('role', 'button');

// ── 지켜보기: 화면의 한 부분을 PC 가 견주고, 바뀌거나 멈추면 알려 준다 ──
let watch = null, watchT0 = 0, area = null, dim = false, asked = false;
const box = el('div', { id: 'watchBox', hidden: true }), badge = el('button', { id: 'watchBadge', hidden: true }), done = el('div', { id: 'watchDone', hidden: true }), black = el('div', { id: 'watchDim', hidden: true });
view.append(box, badge, done, black);
const live = () => watch && (watch.state === 'watching' || watch.state === 'paused');
const ago = s => s < 3 ? T('방금') : s < 60 ? F('{0}초', s) : s < 3600 ? F('{0}분', Math.floor(s / 60)) : F('{0}시간', Math.floor(s / 3600));
function setDim(on) {
  if (on === dim) return; dim = on; black.hidden = !on;
  if (on) R.pauseVideo(); else if (!R.closing) R.connectVideo();
}
black.onclick = () => setDim(false);
function drawWatch() {
  const a = live() ? watch : area;
  box.hidden = !a || !R.info || a.mon !== R.info.mon || dim;
  if (a) Object.assign(box.style, { left: R.rect.l + a.x * R.rect.w + 'px', top: R.rect.t + a.y * R.rect.h + 'px', width: a.w * R.rect.w + 'px', height: a.h * R.rect.h + 'px' });
  badge.hidden = !live() || dim;
  if (live()) {
    const text = T(watch.state === 'paused' ? '쉬는 중 (PC 가 잠겨 있음)' : '지켜보는 중') + ' · ' + ago(Math.round((performance.now() - watchT0) / 1000));
    if (badge.textContent !== '◉ ' + text) badge.textContent = '◉ ' + text;
    if (dim) black.replaceChildren(el('b', { text: '◉ ' + text }), el('span', { text: T('화면 보기') }));
  }
}
setInterval(() => { if (live()) drawWatch(); }, 1000);
function notify(text) {
  vibrate([200, 100, 200, 100, 400]);
  try { if (window.RNAndroid && RNAndroid.notify) RNAndroid.notify('FarHand', text); } catch { }
}
function gotWatch(m) {
  if (m.state === 'refused') { toast(T({ area: '너무 작습니다. 조금 더 크게 고르세요', many: '다른 기기들이 이미 네 곳을 지켜보고 있습니다' }[m.why] || '지켜보기를 시작하지 못했습니다'), 3000); setDim(false); return; }
  const was = live(), now = m.state === 'none' ? null : m; watch = now;
  if (live()) { watchT0 = performance.now() - m.ago * 1000; area = null; }
  else {
    setDim(false);
    if (now) {
      const text = T({ changed: '지켜보던 곳이 바뀌었습니다', stopped: '지켜보던 곳이 멈췄습니다', ended: '지켜보기가 끝났습니다 (12시간)' }[m.state] || 'PC 에서 그 부분을 볼 수 없어 지켜보기를 멈췄습니다');
      const close = () => { done.hidden = true; send({ t: 'watch.stop' }); };
      done.replaceChildren(el('b', { text }), el('small', { text: m.doneAgo < 3 ? T('방금') : F('{0} 전', ago(m.doneAgo)) }), el('div', { class: 'row' },
        el('button', { text: T('다시 지켜보기'), onclick: () => { done.hidden = true; startWatch(m); } }), el('button', { class: 'primary', text: T('확인'), onclick: close })));
      done.hidden = false; notify(text);
    } else if (was) done.hidden = true;
  }
  if (!watchP.hidden) watchP.build(watchP);
  drawWatch();
}
function startWatch(a) {
  if (window.RNAndroid && RNAndroid.askNotify && !asked) { asked = true; try { RNAndroid.askNotify(); } catch { } }   // 앱: 알림 권한은 처음 쓸 때만 물음
  send({ t: 'watch.start', mon: a.mon, x: a.x, y: a.y, w: a.w, h: a.h, mode: a.mode, secs: a.secs, sense: a.sense });
}
function pickArea() {
  for (const q of view.querySelectorAll('.panel')) q.hidden = true;
  $('bar').classList.add('collapsed'); R.placeBar(); area = null;
  const o = el('div', { id: 'pick' }, el('p', { text: T('지켜볼 곳을 끌어서 네모로 고르세요') }), el('button', { text: T('취소') })), r = el('div', { class: 'sel', hidden: true }); o.append(r); view.append(o);
  let s = null; o.lastChild.previousSibling.onclick = e => { e.stopPropagation(); o.remove(); };
  o.onpointerdown = e => { if (e.target.tagName === 'BUTTON') return; e.preventDefault(); o.setPointerCapture(e.pointerId); s = [e.clientX, e.clientY]; };
  o.onpointermove = e => { if (!s) return; r.hidden = false; Object.assign(r.style, { left: Math.min(s[0], e.clientX) + 'px', top: Math.min(s[1], e.clientY) + 'px', width: Math.abs(e.clientX - s[0]) + 'px', height: Math.abs(e.clientY - s[1]) + 'px' }); };
  o.onpointercancel = () => { s = null; r.hidden = true; };
  o.onpointerup = e => {
    if (!s) return; const a = R.norm(Math.min(s[0], e.clientX), Math.min(s[1], e.clientY)), b = R.norm(Math.max(s[0], e.clientX), Math.max(s[1], e.clientY)); s = null;
    const x = FH.clamp(a.x, 0, 1), y = FH.clamp(a.y, 0, 1), w = FH.clamp(b.x, 0, 1) - x, h = FH.clamp(b.y, 0, 1) - y;
    if (!(w >= .01 && h >= .01) || !R.info) { r.hidden = true; toast(T('너무 작습니다. 조금 더 크게 고르세요')); return; }
    o.remove(); area = { mon: R.info.mon, x, y, w, h }; openPanel(watchP); drawWatch();
  };
}
const W = Object.assign({ mode: 'stop', secs: 10, sense: 'normal', dim: false }, S.watch || {});
const opt = (label, ctl) => el('label', { class: 'opt' }, el('span', { text: T(label) }), ctl);
const pick = (vals, v, on) => { const s = el('select', { onchange: e => on(e.target.value) }, ...vals.map(([k, t]) => el('option', { value: k, text: t }))); s.value = v; return s; };
const watchP = panel('watch', p => {
  p.replaceChildren(el('h3', { text: T('지켜보기') }));
  const keep = () => { S.watch = { ...W }; save(); };
  const dimOpt = opt('지켜보는 동안 화면 끄기 (데이터 · 배터리 절약)', Object.assign(el('input', { type: 'checkbox' }), { checked: W.dim, onchange: e => { W.dim = e.target.checked; keep(); if (live()) { p.hidden = true; setDim(W.dim); } } }));
  if (live()) { p.append(el('p', { class: 'verdict', text: badge.textContent }), dimOpt, el('div', { class: 'row end' }, el('button', { class: 'primary', text: T('그만 지켜보기'), onclick: () => { p.hidden = true; send({ t: 'watch.stop' }); } }), closeBtn(p))); return; }
  p.append(opt('이 부분이', pick([['stop', T('멈추면 알림')], ['change', T('바뀌면 알림')]], W.mode, v => { W.mode = v; keep(); p.build(p); })));
  if (W.mode === 'stop') p.append(opt('얼마 동안 그대로면', pick([5, 10, 30, 60, 180].map(n => [String(n), F('{0}초', n)]), String(W.secs), v => { W.secs = +v; keep(); })));
  p.append(opt('얼마나 바뀌면', pick([['small', T('조금만 바뀌어도')], ['normal', T('보통으로')], ['large', T('크게 바뀔 때만')]], W.sense, v => { W.sense = v; keep(); })), dimOpt,
    el('p', { class: 'hint', text: T('PC 가 이 부분만 견줍니다. 그림은 저장하지 않습니다. 알림은 이 화면이 열려 있을 때 옵니다. 연결이 끊기면 PC 가 이어서 지켜보고, 다시 연결할 때 알려 줍니다.') }),
    el('div', { class: 'row end' }, el('button', { class: 'primary', text: T('지켜보기 시작'), onclick: () => { p.hidden = true; if (!area) return; startWatch({ ...area, ...W }); if (W.dim) setDim(true); } }),
      el('button', { text: T('다시 고르기'), onclick: pickArea }), el('button', { text: T('취소'), onclick: () => { p.hidden = true; area = null; drawWatch(); } })));
});
badge.onclick = () => toggle(watchP);
tool('watchBtn', '지켜보기', 'M4 8V4h4m8 0h4v4m0 8v4h-4m-8 0H4v-4m8-7a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 'viewOnlyBtn').onclick = () => {
  if (!R.features.has('watch')) { toast(T('이 PC 는 이 기능을 지원하지 않습니다. PC 의 FarHand 를 업데이트하세요.'), 3500); return; }
  if (live()) toggle(watchP); else if (R.info) pickArea();
};
X.layout = () => { drawWatch(); if (thumb) drawPointer(); };

// ── 내 손짓: 획 하나 = 내가 정한 차례 ──
let rec = null, running = 0;
const recBadge = el('button', { id: 'recBadge', hidden: true }); view.append(recBadge);
function stepText(s) {
  const at = s.x === undefined && s.a === 'click' ? T('커서 자리에서 ') : '';
  return s.a === 'key' ? s.keys.split('+').map(k => k.length === 1 ? k.toUpperCase() : k[0].toUpperCase() + k.slice(1)).join(' + ') : s.a === 'text' ? '“' + s.text.slice(0, 24) + (s.text.length > 24 ? '…' : '') + '”'
    : s.a === 'wait' ? F('{0}초 기다리기', s.ms / 1000) : s.a === 'spot' ? F('자리로: {0}', (data.views.find(v => v.id === s.id) || { name: T('(없어진 자리)') }).name)
    : s.a === 'drag' ? T('끌기') : s.a === 'scroll' ? T(s.dy > 0 ? '스크롤 ↑' : '스크롤 ↓') : at + T({ left: '클릭', right: '오른쪽 클릭', middle: '가운데 클릭' }[s.b]);
}
async function run(g) {
  const me = ++running;
  if (S.viewOnly) { toast(T('보기 전용에서는 입력할 수 없습니다')); return; }
  toast(FH.arrows(g.code) + ' ' + g.name);
  for (const s of FH.cleanSteps(g.steps)) {
    if (me !== running) { toast(T('멈췄습니다')); return; }
    if (R.desk.secure) { toast(T('보안 화면이라 멈췄습니다')); return; }   // UAC · 잠금 화면에는 저장된 차례를 넣지 않음
    if (!R.online) return;
    const at = (x, y) => send({ t: 'a', x, y, mon: s.mon === undefined ? -1 : s.mon });
    if (s.a === 'key') send({ t: 'k', keys: s.keys }); else if (s.a === 'text') send({ t: 'txt', text: s.text });
    else if (s.a === 'wait') { for (let left = s.ms; left > 0 && me === running; left -= 100) await wait(Math.min(100, left)); continue; }
    else if (s.a === 'click') { if (s.x !== undefined) { at(s.x, s.y); await wait(40); } send({ t: 'b', b: s.b, a: 'click' }); }
    else if (s.a === 'drag') { at(s.x, s.y); await wait(40); send({ t: 'b', b: 'left', a: 'down' }); for (let i = 1; i <= 8; i++) { await wait(20); at(s.x + (s.x2 - s.x) * i / 8, s.y + (s.y2 - s.y) * i / 8); } send({ t: 'b', b: 'left', a: 'up' }); }
    else if (s.a === 'scroll') { for (let n = Math.min(50, Math.round(Math.abs(s.dy) / 120)); n > 0; n--) { send({ t: 's', dy: 120 * Math.sign(s.dy), dx: 0 }); await wait(15); } }
    else if (s.a === 'spot') { const v = data.views.find(q => q.id === s.id); if (v) { goSpot(v); await wait(300); } }
    await wait(120);
  }
}
R.pad.addEventListener('pointerdown', () => { running++; }, true);   // 화면을 누르면 멈춤
const BUILTIN = ['U', 'D', 'L', 'R', 'DR', 'UL', 'UR'];
X.stroke = path => { const c = FH.segs(path), g = c && data.gestures.find(q => q.code === c); if (!g) return false; run(g); return true; };
X.hint = () => data.gestures.slice(0, 6).map(g => { const d = el('div', { text: FH.arrows(g.code) + ' ' + g.name }); return d.outerHTML; }).join('');
X.mode = () => { const b = $('gestBtn'); if (b) b.hidden = S.mode !== 'gesture'; };
let ed = null;   // 고치는 중인 손짓
const gestP = panel('gestures', p => {
  p.replaceChildren(el('h3', { text: T(!ed ? '내 손짓' : data.gestures.some(g => g.id === ed.id) ? '손짓 고치기' : '새 손짓') }));
  if (!ed) {
    if (!data.gestures.length) p.append(el('p', { class: 'hint', text: T('아직 만든 손짓이 없습니다.') }));
    for (const g of data.gestures) p.append(el('div', { class: 'part gest' }, el('b', { class: 'code', text: FH.arrows(g.code) }), el('span', {}, el('b', { text: g.name }), el('small', { text: FH.cleanSteps(g.steps).map(stepText).join(' → ') })),
      el('button', { text: T('실행'), onclick: () => { p.hidden = true; run(g); } }), el('button', { text: T('고치기'), onclick: () => { ed = JSON.parse(JSON.stringify(g)); p.build(p); } }), el('button', { class: 'x', text: '✕', 'aria-label': T('지우기'), onclick: async () => { if (!await ask(T('지우기') + ': ' + g.name + '?')) return; data.gestures = data.gestures.filter(q => q !== g); put('gestures'); p.build(p); R.applyMode(); } })));
    p.append(el('p', { class: 'hint', text: T('제스처 방식에서 그리면 실행됩니다. 여기서 눌러도 됩니다. 실행하는 중에 화면을 누르면 멈춥니다.') }),
      el('div', { class: 'row end' }, el('button', { class: 'primary', text: T('새 손짓'), onclick: () => { if (data.gestures.length >= 20) { toast(T('손짓은 20개까지 만들 수 있습니다')); return; } ed = { id: uid(), code: '', name: '', steps: [] }; p.build(p); } }), closeBtn(p)));
    return;
  }
  // 획 그리는 곳
  const pad = el('canvas', { class: 'draw', width: 640, height: 200 }), g = pad.getContext('2d'), code = el('b', { class: 'code', text: FH.arrows(ed.code) }), note = el('small', { class: 'hint' });
  const tell = () => { code.textContent = FH.arrows(ed.code); const o = data.gestures.find(q => q.code === ed.code && q.id !== ed.id); note.textContent = !ed.code ? T('여기에 한 획으로 그리세요 (꺾어도 됩니다)') : o ? T('이 획은 이미 쓰고 있습니다: ') + o.name : BUILTIN.includes(ed.code) ? F('기본 손짓 {0} 대신 쓰입니다', FH.arrows(ed.code)) : ''; };
  let path = null; const xy = e => { const r = pad.getBoundingClientRect(); return [(e.clientX - r.left) * 640 / r.width, (e.clientY - r.top) * 200 / r.height, e.clientX, e.clientY]; };
  pad.onpointerdown = e => { e.preventDefault(); pad.setPointerCapture(e.pointerId); path = [xy(e)]; g.clearRect(0, 0, 640, 200); g.strokeStyle = getComputedStyle(document.documentElement).getPropertyValue('--accent'); g.lineWidth = 8; g.lineCap = g.lineJoin = 'round'; };
  pad.onpointermove = e => { if (!path) return; const q = xy(e), l = path[path.length - 1]; path.push(q); g.beginPath(); g.moveTo(l[0], l[1]); g.lineTo(q[0], q[1]); g.stroke(); };
  pad.onpointerup = () => { if (!path) return; const c = FH.segs(path.map(q => [q[2], q[3]]), 5, 28); path = null; if (c) ed.code = c; else toast(T('조금 더 크게 그리세요')); tell(); };
  tell();
  const steps = el('ol', { class: 'steps' }, ...ed.steps.map((s, i) => el('li', {}, el('span', { text: stepText(s) }), i ? el('button', { class: 'x', text: '↑', onclick: () => { [ed.steps[i - 1], ed.steps[i]] = [ed.steps[i], ed.steps[i - 1]]; p.build(p); } }) : null, el('button', { class: 'x', text: '✕', 'aria-label': T('지우기'), onclick: () => { ed.steps.splice(i, 1); p.build(p); } }))));
  const ask1 = el('div', { class: 'row' }), add = s => { if (ed.steps.length < FH.MAX_STEPS) ed.steps.push(s); p.build(p); };
  const prompt1 = (label, type, on) => { const i = el('input', { type, placeholder: T(label), 'aria-label': T(label), autocomplete: 'off' }), ok = () => on(i.value); i.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); ok(); } }; ask1.replaceChildren(i, el('button', { class: 'primary', text: T('확인'), onclick: ok })); i.focus(); };
  p.append(pad, el('div', { class: 'codeRow' }, code, note), opt('이름', el('input', { value: ed.name, maxlength: 24, oninput: e => ed.name = e.target.value })), el('h4', { text: T('할 일') }), steps,
    el('div', { class: 'row' },
      el('button', { text: T('＋ 키'), onclick: () => prompt1('키 (예: ctrl+shift+s)', 'text', v => { const k = FH.keyCombo(v); if (k) add({ a: 'key', keys: k }); else toast(T('모르는 키입니다')); }) }),
      el('button', { text: T('＋ 글'), onclick: () => prompt1('넣을 글', 'text', v => { if (!v) return; if (FH.looksSecret(v)) { toast(T('비밀번호처럼 보이는 글은 손짓에 넣지 않습니다'), 3000); return; } add({ a: 'text', text: v.slice(0, 2000) }); }) }),
      el('button', { text: T('＋ 기다리기'), onclick: () => prompt1('기다릴 시간 (초)', 'number', v => { if (+v > 0) add({ a: 'wait', ms: FH.clamp(Math.round(v * 1000), 50, 10000) }); }) }),
      data.views.length ? el('button', { text: T('＋ 자리로'), onclick: () => ask1.replaceChildren(...data.views.map(v => el('button', { text: v.name, onclick: () => add({ a: 'spot', id: v.id }) }))) }) : null,
      el('button', { text: T('● 따라 하며 기록'), onclick: () => { p.hidden = true; rec = new FH.Recorder(); X.sent = o => { rec.feed(o); recBadge.textContent = '● ' + F('기록 중 · {0}단계', rec.steps.length) + ' — ' + T('기록 끝내기'); }; X.sent({ t: 'ping' }); recBadge.hidden = false; } })), ask1,
    el('div', { class: 'row end' }, el('button', { class: 'primary', text: T('저장'), onclick: () => {
      if (!ed.code) { toast(T('먼저 획을 그리세요')); return; } if (!ed.steps.length) { toast(T('할 일을 하나 이상 넣으세요')); return; }
      if (data.gestures.some(q => q.code === ed.code && q.id !== ed.id)) { toast(note.textContent); return; }
      ed.name = ed.name.trim() || stepText(ed.steps[0]); const i = data.gestures.findIndex(q => q.id === ed.id); if (i < 0) data.gestures.push(ed); else data.gestures[i] = ed; ed = null; put('gestures'); p.build(p); R.applyMode();
    } }), el('button', { text: T('해 보기'), onclick: () => { if (ed.steps.length) run({ code: ed.code, name: ed.name || T('새 손짓'), steps: ed.steps }); } }), el('button', { text: T('취소'), onclick: () => { ed = null; p.build(p); } })));
});
recBadge.onclick = () => {
  const r = rec; rec = null; X.sent = null; recBadge.hidden = true; if (!r || !ed) return;
  ed.steps = ed.steps.concat(r.steps).slice(0, FH.MAX_STEPS); openPanel(gestP);
  if (r.typed) toast(T('글자는 비밀번호일 수 있어 기록하지 않았습니다. 필요하면 ＋ 글 로 넣으세요.'), 5000);
};
const openGest = () => { ed = null; toggle(gestP); };
tool('gestBtn', '내 손짓', 'M4 18c0-8 5-12 9-9s-2 8-4 5 6-9 11-8m-3-2 3 2-2 3', 'audioBtn').onclick = openGest;
$('barReset').parentNode.append(el('button', { text: T('내 손짓'), onclick: () => { $('settings').hidden = true; openGest(); } }));

// ── 두 화면: 다른 모니터를 작게 함께 ──
let pip = null;   // { mon, ws, dec, need }
const pipBox = el('div', { id: 'pip', hidden: true }, el('canvas'), el('span'), el('button', { class: 'x', text: '✕', 'aria-label': T('닫기') })), pc = pipBox.firstChild, pg = pc.getContext('2d', { alpha: false }); view.append(pipBox);
const pipBtn = el('button', { id: 'pipBtn', text: T('작게 함께'), hidden: true, onclick: () => pip ? stopPip() : startPip() }); $('monSel').after(pipBtn);
function startPip(mon) {
  const ms = R.info && R.info.monitors; if (!ms || ms.length < 2) return;
  if (mon === undefined || mon === R.info.mon) mon = ms[(ms.findIndex(m => m.i === R.info.mon) + 1) % ms.length].i;
  stopPip(true); const me = pip = { mon, need: true, ts: 0 }; pipBtn.classList.add('on'); pipBox.hidden = false; pipBox.title = T('누르면 큰 화면과 바꿉니다'); pipBox.children[1].textContent = mon + 1;
  const m = monOf(mon); if (m) pc.style.aspectRatio = `${m.w}/${m.h}`;
  const make = codec => { me.dec = new VideoDecoder({ output: f => { if (pip === me) { if (pc.width !== f.displayWidth || pc.height !== f.displayHeight) { pc.width = f.displayWidth; pc.height = f.displayHeight; } pg.drawImage(f, 0, 0); } f.close(); }, error: () => { me.need = true; me.dec = null; } }); me.codec = codec; me.dec.configure({ codec, optimizeForLatency: true, hardwareAcceleration: 'prefer-software' }); };
  me.ws = R.open('video', { mon, q: R.features.has('pip') ? 'pip' : 'low' }, (msg, bin) => {
    if (msg) { if (msg.t === 'desk') me.need = true; return; }
    const d = new Uint8Array(bin), n = R.nalTypes(d), key = n.some(q => q[0] === 5);
    if (me.need || !me.dec) { if (!key) return; const c = codecOf(d, n); if (!c) return; if (!me.dec || me.dec.state === 'closed' || me.codec !== c) make(c); me.need = false; }
    if (me.dec.decodeQueueSize > 4 && !key) { me.need = true; return; }
    try { me.dec.decode(new EncodedVideoChunk({ type: key ? 'key' : 'delta', timestamp: me.ts += 83333, data: d })); } catch { me.need = true; }
  }, () => { if (pip === me && !R.closing) setTimeout(() => pip === me && !R.closing && R.info && startPip(me.mon), 1500); });
}
function codecOf(d, nals) { const s = nals.find(n => n[0] === 7); return s ? 'avc1.' + [1, 2, 3].map(i => d[s[1] + i].toString(16).padStart(2, '0')).join('') : null; }
function stopPip(keep) { const p = pip; pip = null; if (p) { p.ws.onclose = null; try { p.ws.close(); } catch { } try { p.dec && p.dec.state !== 'closed' && p.dec.close(); } catch { } } if (!keep) { pipBox.hidden = true; pipBtn.classList.remove('on'); } }
function pipInfo(m) { if (pip && (m.monitors || []).length < 2) stopPip(); else if (pip && pip.mon === m.mon) startPip(pip.back); }
pipBox.children[2].onclick = e => { e.stopPropagation(); stopPip(); };
{
  let d = null; pipBox.addEventListener('pointerdown', e => { if (e.target.tagName === 'BUTTON') return; e.preventDefault(); pipBox.setPointerCapture(e.pointerId); const r = pipBox.getBoundingClientRect(); d = { x: e.clientX, y: e.clientY, l: r.left, t: r.top, w: r.width, h: r.height, moved: false }; });
  pipBox.addEventListener('pointermove', e => { if (!d) return; if (!d.moved && Math.hypot(e.clientX - d.x, e.clientY - d.y) < 8) return; d.moved = true; Object.assign(pipBox.style, { right: 'auto', left: FH.clamp(d.l + e.clientX - d.x, 0, innerWidth - d.w) + 'px', top: FH.clamp(d.t + e.clientY - d.y, 0, innerHeight - d.h) + 'px' }); });
  pipBox.addEventListener('pointerup', () => { const q = d; d = null; if (!q || q.moved || !pip || !R.info) return; pip.back = R.info.mon; S.mon = pip.mon; save(); R.view.s = 1; R.view.x = R.view.y = 0; R.connectVideo(); });
  pipBox.addEventListener('pointercancel', () => d = null);
  addEventListener('resize', () => { pipBox.style.left = pipBox.style.top = pipBox.style.right = ''; });
}

// ── 🧪 한 손 포인터 ──
let thumb = null; const at = { x: .5, y: .5 };
const ptr = el('div', { id: 'oneDot', hidden: true }); view.append(ptr);
const onScreen = () => [R.rect.l + at.x * R.rect.w, R.rect.t + at.y * R.rect.h];
function drawPointer() { const [x, y] = onScreen(); ptr.style.left = x + 'px'; ptr.style.top = y + 'px'; }
function movePointer(dx, dy) {
  const v = Math.hypot(dx, dy), k = 2 * (v < 3 ? 1 : Math.min(2.4, 1 + (v - 3) * .1));
  at.x = FH.clamp(at.x + dx * k / R.rect.w, 0, 1); at.y = FH.clamp(at.y + dy * k / R.rect.h, 0, 1);
  if (R.view.s > 1) { const [x, y] = onScreen(), f = FH.follow(x, y, innerWidth, innerHeight); if (f.dx || f.dy) { R.view.x += f.dx; R.view.y += f.dy; R.layout(); } }
  R.moveAbs(at.x, at.y); drawPointer();
}
function setThumb(on) {
  ptr.hidden = !on; view.classList.toggle('thumbR', on && !S.thumbLeft); if (!on) { if (thumb) thumb.remove(); thumb = null; return; } if (thumb) return;
  const side = el('button', { class: 'x', text: '⇄', title: T('손 바꾸기'), 'aria-label': T('손 바꾸기') }); thumb = el('div', { id: 'thumb', class: S.thumbLeft ? 'left' : '' }, side); view.append(thumb); drawPointer();
  side.onclick = () => { S.thumbLeft = !S.thumbLeft; save(); thumb.classList.toggle('left', S.thumbLeft); view.classList.toggle('thumbR', !S.thumbLeft); };
  let p = null, lastTap = 0;
  thumb.addEventListener('pointerdown', e => {
    if (e.target === side) return; e.preventDefault(); if (p) return; thumb.setPointerCapture(e.pointerId);
    // 확대해서 포인터가 화면 밖이면 보이는 곳 가운데로
    const [x, y] = onScreen(); if (x < 0 || y < 0 || x > innerWidth || y > innerHeight) { const n = R.norm(innerWidth / 2, innerHeight / 2); at.x = n.x; at.y = n.y; drawPointer(); }
    p = { id: e.pointerId, x: e.clientX, y: e.clientY, far: 0, drag: performance.now() - lastTap < 280, t: performance.now() };
    if (p.drag) { R.moveAbs(at.x, at.y); R.btn('left', 'down'); }
    p.long = setTimeout(() => { if (p && p.far < 10 && !p.drag) { p.right = true; R.moveAbs(at.x, at.y); R.click('right'); vibrate(25); } }, 550);
  });
  thumb.addEventListener('pointermove', e => { if (!p || e.pointerId !== p.id) return; const dx = e.clientX - p.x, dy = e.clientY - p.y; p.x = e.clientX; p.y = e.clientY; p.far += Math.hypot(dx, dy); if (p.far >= 10) clearTimeout(p.long); if (p.far > 4) movePointer(dx, dy); });
  const up = e => { if (!p || e.pointerId !== p.id) return; const q = p; p = null; clearTimeout(q.long); lastTap = 0; if (q.drag) { R.btn('left', 'up'); return; } if (e.type === 'pointerup' && q.far < 10 && !q.right) { R.moveAbs(at.x, at.y); R.click('left'); vibrate(8); lastTap = performance.now(); } };
  thumb.addEventListener('pointerup', up); thumb.addEventListener('pointercancel', up);
}

// ── 🧪 화면 되감기: 받은 프레임을 메모리에만 ──
let ring = null, rw = null;
const rwBtn = tool('rwBtn', '되감기', 'M11 6 4 12l7 6zm9 0-7 6 7 6z', 'viewOnlyBtn'); rwBtn.hidden = true;
let rwCodec = '';
function setRewind(on) {
  rwBtn.hidden = !on; if (!on) { closeRewind(); ring = null; X.frame = null; return; }
  const phone = navigator.deviceMemory && navigator.deviceMemory < 4;
  ring = new FH.Ring(30, (phone ? 24 : 48) << 20); rwCodec = '';
  // 잠금 화면 · UAC 는 모으지 않는다
  X.frame = (d, key, nals) => { if (!ring) return; if (R.desk.secure) { if (ring.f.length) ring.clear(); return; } if (key) rwCodec = codecOf(d, nals) || rwCodec; if (rwCodec) ring.push(d, key, performance.now(), rwCodec); };
}
function closeRewind() { if (!rw) return; const q = rw; rw = null; q.box.remove(); try { q.dec && q.dec.state !== 'closed' && q.dec.close(); } catch { } }
rwBtn.onclick = () => {
  if (rw) { closeRewind(); return; } if (!ring || ring.f.length < 2) { toast(T('아직 모은 화면이 없습니다')); return; }
  // 열었을 때의 것을 잡아 두고 본다 (보는 동안 새로 모으는 것과 따로)
  const snap = new FH.Ring(1e9, 1e12); snap.f = ring.f.slice(); const span = snap.span;
  const cv = el('canvas'), g = cv.getContext('2d'), when = el('b'), range = el('input', { type: 'range', min: 0, max: Math.round(span), step: 50, 'aria-label': T('화면 되감기') }); range.value = Math.round(span);
  rw = { box: el('div', { id: 'rewind' }, cv, el('div', { class: 'panel slim' }, el('div', { class: 'strip' }, when, range), el('div', { class: 'row end' }, el('button', { text: T('이 장면 저장'), onclick: () => shoot(cv) }), el('button', { class: 'primary', text: T('지금으로'), onclick: closeRewind })))), dec: null, busy: false, want: null };
  view.append(rw.box); $('bar').classList.add('collapsed'); R.placeBar();
  const q = rw;
  const draw = async ms => {
    q.want = ms; if (q.busy) return; q.busy = true;
    while (q.want !== null && rw === q) {
      const t = q.want; q.want = null; const fr = snap.upTo(t); let last = null, n = 0;
      try {
        const d = q.dec = new VideoDecoder({ output: f => { if (last) last.close(); last = f; }, error: () => { } });
        d.configure({ codec: fr[0].codec, optimizeForLatency: true, hardwareAcceleration: 'prefer-software' });
        for (const f of fr) d.decode(new EncodedVideoChunk({ type: f.key ? 'key' : 'delta', timestamp: ++n * 16667, data: f.d }));
        await d.flush(); d.close();
      } catch { }
      if (last) { if (rw === q) { cv.width = last.displayWidth; cv.height = last.displayHeight; g.drawImage(last, 0, 0); } last.close(); }
    }
    q.busy = false;
  };
  const show = () => { const s = Math.round((span - range.value) / 100) / 10; when.textContent = s < .1 ? T('지금') : F('{0}초 전', s.toFixed(1)); draw(+range.value); };
  range.oninput = show; show();
};
/** 되감은 장면 저장: 사용자가 눌렀을 때만 (스크린샷과 같은 길로) */
function shoot(cv) { if (cv.width > 1 && R.savePic) R.savePic(cv); }

for (const [id, key, name, desc, on] of [['labThumb', 'lab.oneHand', '한 손 포인터', '엄지 자리에 작은 판을 띄웁니다. 문지르면 포인터가 화면 전체를 다니고, 확대한 화면도 따라옵니다. 터치 방식과 함께 쓰면 손가락이 두 번 전해질 수 있습니다.', setThumb],
  ['labRewind', 'lab.rewind', '화면 되감기', '이 기기가 받은 마지막 30초를 메모리에 두었다가 다시 보여 줍니다. 메모리를 최대 48MB 더 쓰고, 화질이 높으면 30초보다 짧아집니다. 연결을 끊거나 끄면 바로 지워집니다.', setRewind]]) {
  const c = el('input', { id, type: 'checkbox' }); c.checked = !!S[key]; c.onchange = () => { S[key] = c.checked; save(); on(c.checked); };
  $('labClip').closest('label').after(el('label', { class: 'opt lab' }, el('span', {}, el('b', { text: '🧪 ' + T(name) }), el('small', { text: T(desc) })), c));
  if (S[key]) on(true);
}

X.desk = m => { if (m.secure) { running++; closeRewind(); if (ring) ring.clear(); } };
X.lost = () => { running++; };
/** 화면이 가려지면 작은 화면도 쉼 */
X.hide = () => { if (pip) { pip.ws.onclose = null; try { pip.ws.close(); } catch { } pip.nap = true; } };
X.show = () => { if (pip && pip.nap && R.info) startPip(pip.mon); };
X.back = () => { const p = $('pick'); if (p) { p.remove(); return true; } if (rw) { closeRewind(); return true; } if (dim) { setDim(false); return true; } return false; };
X.end = () => { running++; stopPip(); closeRewind(); if (ring) ring.clear(); for (const p of pics) URL.revokeObjectURL(p.url); pics.length = 0; once.value = ''; if (dim) { dim = false; black.hidden = true; } watch = area = null; done.hidden = true; drawWatch(); };
R.applyMode();
R.test = { data, ring: () => ring, judge: () => healthP.last, at };
})();
