// 끊기거나 느린 줄 · 가려진 화면 · 눌린 키: host.test.js 와 같은 환경 변수로 node --test tests/line.test.js
const { test, before, after } = require('node:test'), assert = require('node:assert/strict'), path = require('node:path');
const { start, sleep } = require('./host.js'), { open } = require('./browser.js'), { proxy } = require('./net.js');
const skip = !process.env.FARHAND_EXE, shot = async n => { if (process.env.SHOTS) await b.shot(path.join(process.env.SHOTS, n + '.png')); }; let h, px, b, token;
const hide = on => b.js(`Object.defineProperty(document,'hidden',{value:${on},configurable:true});document.dispatchEvent(new Event('visibilitychange'))`);
const okb = t => `([...document.querySelectorAll('#okbKeys button')].find(x=>x.textContent===${JSON.stringify(t)}))`;
before(async () => {
  if (skip) return; h = await start({ port: 48960 }); px = await proxy(48961, 48960); token = await h.pair('Demo phone'); b = await open({ init: `localStorage.rn_token=${JSON.stringify(token)}` });
  await b.go('https://127.0.0.1:48961/?client=android&lang=ko'); await b.until(`window.RN&&RN.info&&RN.online&&document.getElementById('overlay').hidden`, 15000);
});
after(async () => { if (b) await b.close(); if (px) px.close(); if (h) await h.stop(); });

test('another monitor after zooming: the picture is in its place', { skip }, async () => {
  await b.js(`RN.zoomAt(100,300,3);document.getElementById('monSel').value='1';document.getElementById('monSel').onchange()`); await b.until(`RN.info.mon===1`); await sleep(800);
  const r = await b.js(`({l:RN.rect.l,r:RN.rect.l+RN.rect.w,w:innerWidth})`); assert.ok(Math.abs(r.l) < 1 && Math.abs(r.r - r.w) < 1, JSON.stringify(r));
  await b.js(`document.getElementById('monSel').value='0';document.getElementById('monSel').onchange()`); await b.until(`RN.info.mon===0`);
});
test('Ctrl with a phone keyboard that composes, Korean or English; Korean text as before', { skip }, async () => {
  let n = h.input().length; const seen = () => h.input().slice(n).filter(i => i.t !== 'ping'), sticky = `document.querySelector('[data-mod=ctrl]').click();document.activeElement.id==='kbd'||document.getElementById('kbBtn').onclick()`;
  for (const t of ['c', 'ㅊ']) { n = h.input().length; await b.js(sticky); await b.cmd('Input.imeSetComposition', { text: t, selectionStart: 1, selectionEnd: 1 }); await sleep(300); assert.deepEqual(seen(), [{ t: 'k', keys: 'ctrl+c' }], t); }
  n = h.input().length; for (const t of ['ㅎ', '하', '한']) await b.cmd('Input.imeSetComposition', { text: t, selectionStart: 1, selectionEnd: 1 }); await b.cmd('Input.insertText', { text: '한' }); await sleep(200); assert.deepEqual(seen(), [{ t: 'txt', text: '한' }]);
  await b.js(`document.activeElement.blur()`);
});
test('the app goes to the background: keys up, no picture data; back again: picture', { skip }, async () => {
  await b.js(`document.getElementById('okbBtn').onclick()`); await sleep(100); const at = await b.at(okb('Ctrl')); await b.touch('touchStart', at); await sleep(700); await b.touch('touchEnd');
  const n = h.input().length; await hide(true); await sleep(2400); assert.ok(h.input().slice(n).some(i => i.t === 'ku' && i.vk === 162)); assert.equal(await b.js(`document.querySelectorAll('#okbKeys .on').length`), 0); assert.equal(await b.js(`RN.stat.fps+RN.stat.frames`), 0);
  await hide(false); await b.until(`RN.stat.frames>0`); await b.js(`document.getElementById('okbBtn').onclick()`);
});
test('back button closes what is open first', { skip }, async () => {
  await b.js(`document.getElementById('clipBtn').onclick()`); assert.equal(await b.js(`rnBack()`), true); assert.equal(await b.js(`document.getElementById('clip').hidden`), true);
  await b.js(`document.getElementById('bar').classList.remove('collapsed')`); assert.deepEqual(await b.js(`[rnBack(),rnBack()]`), [true, false]);
});
test('dead line: the PC lets go of the keys, the page says so and comes back, nothing pretends to be sent', { skip }, async () => {
  await b.js(`document.getElementById('okbBtn').onclick()`); await sleep(100); const at = await b.at(okb('Ctrl')); await b.touch('touchStart', at); await sleep(700); await b.touch('touchEnd'); const n = h.input().length, t = Date.now(); px.cut();
  for (let i = 0; i < 80 && !h.input().slice(n).some(i => i.t === 'released'); i++) await sleep(100); assert.ok(Date.now() - t < 7500, 'released after ' + (Date.now() - t));
  await b.until(`!document.getElementById('overlay').hidden`, 12000); assert.ok(Date.now() - t < 13000); assert.equal(await b.js(`document.querySelectorAll('#okbKeys .on').length`), 0); await b.js(`document.getElementById('okbBtn').onclick()`);
  await b.js(`document.getElementById('clipText').value='x';document.getElementById('clipSend').onclick()`); assert.match(await b.js(`document.getElementById('toast').textContent`), /보내지 못했습니다/); await shot('reconnecting');
  px.heal(); await b.until(`RN.online&&document.getElementById('overlay').hidden`, 15000);
  for (let i = 0; i < 200 && (h.log().match(/연결 끝/g) || []).length < 1; i++) await sleep(100); assert.match(h.log(), /연결 끝/);
});
test('slow line: the picture stays current instead of falling behind', { skip }, async () => {
  const c = await h.ws(token), s = await proxy(48962, 48960, { rate: 12000 });
  const w = new WebSocket('wss://127.0.0.1:48962/ws'); let sid; w.binaryType = 'arraybuffer'; w.onopen = () => w.send(JSON.stringify({ token, kind: 'video', mon: 0, q: 'max' })); w.onmessage = e => { if (typeof e.data === 'string') { const m = JSON.parse(e.data); if (m.t === 'info') sid = m.sid; } };
  await sleep(9000); c.send({ t: 'health', sid }); await sleep(3000); c.send({ t: 'health', sid }); await c.next('health'); const r = await c.next('health'); assert.ok(r.waiting <= 24, JSON.stringify(r)); w.close(); s.close(); c.close();
});
test('a monitor is unplugged or turned: new size without touching anything', { skip }, async () => {
  assert.equal(await b.js(`RN.info.monitors.length`), 2); await h.op({ op: 'test.screens' }); await b.until(`RN.info.monitors.length===1&&RN.info.h>RN.info.w`, 8000); await b.until(`RN.canvas.height>RN.canvas.width&&document.getElementById('overlay').hidden`, 8000); assert.deepEqual(b.errors, []);
});
