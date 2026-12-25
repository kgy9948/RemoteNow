// 폰 크기의 진짜 페이지 + 가짜 PC: host.test.js 와 같은 환경 변수로 node --test tests/page.test.js
const { test, before, after } = require('node:test'), assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const { start, sleep } = require('./host.js'), { open, byText } = require('./browser.js');
const skip = !process.env.FARHAND_EXE, out = process.env.SHOTS, lang = process.env.PAGE_LANG || 'ko'; let h, b, token;
const shot = async n => { if (out) await b.shot(path.join(out, `${n}-${lang}.png`)); };
const closeAll = () => b.js(`document.querySelectorAll('.panel').forEach(p=>p.hidden=true)`);
const menu = async sel => { await closeAll(); await b.js(`document.getElementById('bar').classList.remove('collapsed');placeBar()`); await b.press(sel); await sleep(150); };
const seen = i => h.input().slice(i);
before(async () => {
  if (skip) return; h = await start({ port: 48991 }); token = await h.pair('Demo phone'); b = await open();
  await b.go(h.base + '/?client=android&lang=' + lang); await b.js(`localStorage.rn_token=${JSON.stringify(token)}`); await b.go(h.base + '/?client=android&lang=' + lang + '&r=1');
  await b.until(`RN.info && RN.features.size===6 && document.getElementById('overlay').hidden`, 15000);
});
after(async () => { if (b) await b.close(); if (h) await h.stop(); });

test('spots: remember, jump, edit, kept on the PC', { skip }, async () => {
  await b.js(`RN.zoomAt(300,460,3)`); const v1 = await b.js(`({...RN.view})`);
  await menu('#spotBtn'); await b.press(byText('＋ ')
    .replace('＋ ', lang === 'ko' ? '＋ 지금 자리' : '+ This view')); await sleep(900); await shot('spots');
  await b.press('#spots .chip'); await sleep(400); assert.equal(await b.js(`RN.view.s`), 1);
  await b.press('#spots .chip:nth-child(2)'); await sleep(400); const v2 = await b.js(`({...RN.view})`);
  for (const k of ['s', 'x', 'y']) assert.ok(Math.abs(v1[k] - v2[k]) < 2, k + JSON.stringify([v1, v2]));
  const f = JSON.parse(fs.readFileSync(path.join(h.dir, 'device-notes.json'))); assert.equal(JSON.parse(Object.values(f)[0].views.v).length, 1);
  await b.press('#spots .row.end button'); await b.press('#spots .chip:nth-child(2)'); await b.until(`!!document.querySelector('#spots input')`); await shot('spots-edit');
  await b.js(`RN.zoomAt(200,400,1)`); await closeAll();
});
test('drawer: paste, refuses passwords, once', { skip }, async () => {
  const n = h.input().length; await menu('#clipBtn'); await b.js(`document.getElementById('clipText').value='안녕하세요, 14시에 도착합니다.'`); await b.press('#clipKeep');
  await b.js(`document.getElementById('clipText').value='Tr0ub4dor&3x'`); await b.press('#clipKeep'); await sleep(100); assert.equal(await b.js(`RN.test.data.drawer.length`), 1); await shot('drawer');
  await b.press('#drawer .go'); await sleep(500); assert.equal(h.clip().text, '안녕하세요, 14시에 도착합니다.'); assert.deepEqual(seen(n).filter(i => i.t === 'k'), [{ t: 'k', keys: 'ctrl+v' }]);
  await menu('#clipBtn'); await b.js(`document.getElementById('once').value='Tr0ub4dor&3x'`); await b.press('#onceBtn'); await sleep(200);
  assert.equal(await b.js(`document.getElementById('once').value`), ''); assert.equal(h.clip().text, '안녕하세요, 14시에 도착합니다.'); assert.ok(seen(n).some(i => i.t === 'txt'));
  await sleep(700); for (const f of ['device-notes.json', 'host.log', 'config.json']) assert.ok(!fs.readFileSync(path.join(h.dir, f), 'utf8').includes('Tr0ub'), f); assert.ok(!(await b.js(`JSON.stringify(localStorage)`)).includes('Tr0ub'));
  h.setClip({ text: 'hidden-one', hidden: true }); await menu('#clipBtn'); await b.press('#clipGet'); await b.until(`document.getElementById('once').value==='hidden-one'`); assert.ok(!(await b.js(`document.getElementById('clipText').value`)).includes('hidden-one'));
  await b.press('#clipClose'); assert.equal(await b.js(`document.getElementById('once').value`), '');
});
test('a picture goes to the PC and is not stored', { skip }, async () => {
  await menu('#clipBtn'); await b.js(`(async()=>{const c=document.createElement('canvas');c.width=5000;c.height=2500;const g=c.getContext('2d');g.fillStyle='#e8b04a';g.fillRect(0,0,5000,2500);const f=await new Promise(r=>c.toBlob(r));const d=new DataTransfer();d.items.add(new File([f],'a.png',{type:'image/png'}));const i=document.querySelector('#view input[accept="image/*"]');i.files=d.files;i.dispatchEvent(new Event('change'))})()`);
  for (let i = 0; i < 60 && h.clip().image !== '4096x2048'; i++) await sleep(100); assert.equal(h.clip().image, '4096x2048'); assert.ok(!(await b.js(`localStorage.rn_store`)).includes('blob')); await closeAll();
});
test('connection check', { skip }, async () => {
  await b.js(`document.getElementById('bar').classList.remove('collapsed');placeBar()`); await b.press('#stat'); await b.until(`!!RN.test.judge()`, 9000); await sleep(1500);
  const j = await b.js(`RN.test.judge()`); assert.equal(j.rows.length, 4); assert.ok(j.rows.find(r => r.id === 'enc').want === 60, JSON.stringify(j)); await shot('health'); await closeAll();
});
test('two screens: small one, swap', { skip }, async () => {
  await b.js(`document.getElementById('bar').classList.remove('collapsed');placeBar()`); await b.press('#pipBtn'); await b.until(`document.querySelector('#pip canvas').width===640`, 9000); await b.js(`document.getElementById('bar').classList.add('collapsed')`); await sleep(600); await shot('pip');
  await b.press('#pip canvas'); await b.until(`RN.info.mon===1 && document.querySelector('#pip span').textContent==='1'`, 9000); await sleep(1500); await shot('pip-swapped');
  await b.press('#pip canvas'); await b.until(`RN.info.mon===0`, 9000); await b.press('#pip .x'); assert.equal(await b.js(`document.getElementById('pip').hidden`), true);
});
test('own gesture: draw, record, run, stop', { skip }, async () => {
  await b.js(`document.getElementById('bar').classList.remove('collapsed');placeBar()`); await b.press('[data-mode=gesture]'); await menu('#gestBtn'); await b.press('#gestures .row.end .primary'); await sleep(100);
  const [x, y] = await b.at('.draw'); await b.drag([[x - 80, y - 30], [x + 60, y - 30], [x + 60, y + 50], [x - 60, y + 50]]); await sleep(700); assert.equal(await b.js(`document.querySelector('.codeRow .code').textContent`), '→↓←');
  await b.press(byText(lang === 'ko' ? '＋ 키' : '+ Keys')); await sleep(100); await b.text('Ctrl + S'); await b.press('#gestures .row input ~ .primary'); await sleep(100);
  await b.press(byText('●')); await sleep(100); await b.js(`RN.S.mode='touchmouse';RN.applyMode()`); await b.tap(200, 430); await b.js(`RN.send({t:'txt',text:'typed-secret'})`); await sleep(100); await b.press('#recBadge'); await sleep(200);
  assert.equal(await b.js(`document.querySelectorAll('.steps li').length`), 2); await shot('gesture-edit'); await b.press(byText(lang === 'ko' ? '저장' : 'Save', `document.getElementById('gestures')`)); await sleep(800); await shot('gestures');
  const g = await b.js(`RN.test.data.gestures`); assert.equal(g[0].code, 'RDL'); assert.ok(!JSON.stringify(g).includes('typed-secret')); await closeAll();
  const n = h.input().length; await b.js(`RN.S.mode='gesture';RN.applyMode()`); await b.drag([[100, 300], [300, 300], [300, 520], [120, 520]], 6, 4); await sleep(900);
  const got = seen(n).filter(i => i.t !== 'm'); assert.deepEqual(got.map(i => i.t), ['k', 'a', 'b'], JSON.stringify(got)); assert.equal(got[0].keys, 'ctrl+s');
  await b.js(`RN.test.data.gestures[0].steps.unshift({a:'wait',ms:3000})`); const n2 = h.input().length; await b.drag([[100, 300], [300, 300], [300, 520], [120, 520]], 6, 4); await sleep(300); await b.tap(200, 200); await sleep(3200); assert.ok(!seen(n2).some(i => i.keys === 'ctrl+s'));
  await b.js(`RN.S.mode='touchmouse';RN.applyMode()`);
});
test('watch: pick, badge, result', { skip }, async () => {
  await menu('#watchBtn'); await b.until(`!!document.getElementById('pick')`); const r = await b.js(`({...RN.rect})`); const p = (fx, fy) => [r.l + r.w * fx, r.t + r.h * fy];
  await b.drag([p(.55, .2), p(.93, .38)]); await sleep(700); await shot('watch-set'); await b.js(`(()=>{const s=document.querySelectorAll('#watch select')[1];s.value='5';s.onchange({target:s})})()`);
  await b.press('#watch .primary'); await b.until(`!document.getElementById('watchBadge').hidden`); await shot('watching'); await b.until(`!document.getElementById('watchDone').hidden`, 30000); await shot('watch-done'); await b.press('#watchDone .primary'); await sleep(300);
  assert.equal(await b.js(`document.getElementById('watchBox').hidden`), true);
});
test('labs: one-hand pointer and rewind', { skip }, async () => {
  await menu('#setBtn'); await b.press('#labThumb'); await b.press('#labRewind'); await shot('labs'); await closeAll(); const n = h.input().length; const [x, y] = await b.at('#thumb');
  await b.js(`RN.zoomAt(206,446,3)`); await b.drag([[x, y], [x - 50, y - 20]], 10); await sleep(100); await shot('one-hand'); await b.tap(x, y); await sleep(100);
  const s = seen(n); assert.ok(s.filter(i => i.t === 'a').length > 5); assert.equal(s.at(-1).t, 'b'); const a = await b.js(`RN.test.at`); assert.ok(a.x < .5 && a.y < .5);
  await b.js(`RN.zoomAt(206,446,1)`); await sleep(3500); await b.js(`document.getElementById('bar').classList.remove('collapsed');placeBar()`); await b.press('#rwBtn'); await b.until(`document.querySelector('#rewind canvas').width>1000`); const px = `(()=>{const c=document.querySelector('#rewind canvas'),d=c.getContext('2d').getImageData(c.width*.6|0,c.height*.19|0,1,1).data;return d[0]+d[1]+d[2]})()`; assert.ok(await b.js(px) > 300);
  await b.js(`(()=>{const r=document.querySelector('#rewind input');r.value=500;r.oninput()})()`); await sleep(700); await shot('rewind'); assert.notEqual(await b.js(`document.querySelector('#rewind b').textContent`), '지금');
  await b.press('#rewind .primary'); await menu('#setBtn'); await b.press('#labRewind'); assert.equal(await b.js(`RN.test.ring()`), null); await b.press('#labThumb'); await closeAll();
});
test('nothing sticks out, no page errors', { skip }, async () => {
  for (const [w, he] of [[320, 640], [844, 390], [1280, 800]]) { await b.size(w, he); await sleep(200); for (const id of ['spotBtn', 'clipBtn', 'setBtn', 'gestBtn']) { await closeAll(); await b.js(`document.getElementById('${id}').hidden=false;document.getElementById('${id}').onclick()`); await sleep(80); const bad = await b.js(`[...document.querySelectorAll('.panel:not([hidden]) *')].filter(e=>e.offsetParent&&!e.closest('.strip')&&e.getBoundingClientRect().right>innerWidth+1).map(e=>e.outerHTML.slice(0,80))`); assert.deepEqual(bad, [], `${w} ${id}`); if (w === 844) await shot('wide-' + id); } }
  assert.deepEqual(b.errors, []);
});
