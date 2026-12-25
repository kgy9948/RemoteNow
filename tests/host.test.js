// PC 쪽 시험: FARHAND_EXE=... FARHAND_SCREEN=.../mon{mon}.mp4 node --test tests/host.test.js  (영상: 처음 10초 움직이고 20초 멈춤, 되풀이)
const { test, before, after } = require('node:test'), assert = require('node:assert/strict'), zlib = require('node:zlib');
const { start, sleep } = require('./host.js');
const skip = !process.env.FARHAND_EXE; let h, token, other;
before(async () => { if (skip) return; h = await start(); token = await h.pair('Demo tablet'); other = await h.pair('Demo phone'); });
after(async () => { if (h) await h.stop(); });
const png = (w, he) => { const crc = b => { let c = ~0; for (const x of b) { c ^= x; for (let k = 0; k < 8; k++) c = c >>> 1 ^ (c & 1 ? 0xEDB88320 : 0); } return ~c >>> 0; }; const ch = (t, d) => { const b = Buffer.concat([Buffer.from(t), d]), l = Buffer.alloc(4), c = Buffer.alloc(4); l.writeUInt32BE(d.length); c.writeUInt32BE(crc(b)); return Buffer.concat([l, b, c]); }; const i = Buffer.alloc(13); i.writeUInt32BE(w); i.writeUInt32BE(he, 4); i[8] = 8; i[9] = 0; return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), ch('IHDR', i), ch('IDAT', zlib.deflateSync(Buffer.alloc((w + 1) * he, 90))), ch('IEND', Buffer.alloc(0))]); };

test('nothing answers before pairing', { skip }, async () => {
  for (const kind of ['input', 'video', 'pic']) { const c = await h.ws('nope', kind); assert.equal(c.auth.ok, false); assert.equal(c.auth.features, undefined); c.send({ t: 'store.get' }); c.send({ t: 'watch.start', x: 0, y: 0, w: 1, h: 1 }); await sleep(300); assert.equal(c.closed, true, kind); await assert.rejects(c.next('store', 200)); }
  assert.equal(h.hello.features, undefined);
});
test('per-device notes: newest wins, limits, other devices see nothing', { skip }, async () => {
  const c = await h.ws(token); assert.deepEqual(c.auth.features, ['store', 'clipack', 'pic', 'health', 'watch', 'pip']);
  const put = async (k, v, at) => { c.send({ t: 'store.set', k, v, at }); return (await c.next('store.ok')).error; };
  assert.equal(await put('views', '[{"id":"a"}]', 1000), null); assert.equal(await put('views', '[]', 500), 'old');
  assert.equal(await put('config', '[]', 1), 'key'); assert.equal(await put('views', 'x'.repeat(40000), 2000), 'size'); assert.equal(await put('views', '{bad', 2000), 'format');
  assert.equal(await put('drawer', '["later"]', Date.now() + 1e12), null); assert.equal(await put('drawer', '["next"]', Date.now() + 6e5), null);
  c.send({ t: 'store.get' }); const s = await c.next('store'); assert.equal(s.v.views.v, '[{"id":"a"}]');
  const o = await h.ws(other); o.send({ t: 'store.get' }); assert.deepEqual((await o.next('store')).v, {}); o.close(); c.close();
});
test('clipboard: acknowledged, hidden content marked and never sent by itself', { skip }, async () => {
  const c = await h.ws(token); c.send({ t: 'clip.set', text: 'hello', ack: 7 }); assert.deepEqual(await c.next('clip.ok'), { t: 'clip.ok', ack: 7, ok: true }); assert.equal(h.clip().text, 'hello');
  c.send({ t: 'clip.set', text: '', ack: 8 }); assert.equal((await c.next('clip.ok')).ok, false);
  c.send({ t: 'clip.set', text: 'old style' }); await sleep(200); assert.equal(h.clip().text, 'old style');
  c.send({ t: 'clip.watch', on: true }); await sleep(300); h.setClip({ text: 'secret-1', hidden: true }); await assert.rejects(c.next('clip', 2500));
  h.setClip({ text: 'plain' }); assert.equal((await c.next('clip', 3000)).text, 'plain');
  h.setClip({ text: 'secret-2', hidden: true }); c.send({ t: 'clip.get' }); const g = await c.next('clip', 3000, m => !m.auto); assert.equal(g.hidden, true); c.close();
  assert.ok(!h.log().includes('secret')); assert.ok(!h.log().includes('hello'));
});
test('picture to the clipboard', { skip }, async () => {
  const one = async data => { const c = await h.ws(token, 'pic'); c.send(data); return c.next('pic', 8000); };
  assert.deepEqual(await one(png(320, 200)), { t: 'pic', ok: true, error: null, w: 320, h: 200 }); assert.equal(h.clip().image, '320x200');
  assert.equal((await one(new Uint8Array(5000))).error, 'format'); assert.equal((await one(png(9000, 9000))).error, 'size'); assert.equal((await one(new Uint8Array((16 << 20) + 5))).error, 'size');
});
test('health is only about this device', { skip }, async () => {
  const c = await h.ws(token), v = await h.ws(token, 'video', { mon: 0, q: 'low' }), i = await v.next('info'); assert.equal(i.monitors.length, 2); await sleep(4000);
  c.send({ t: 'health', sid: i.sid }); const r = await c.next('health'); assert.ok(r.made > 15 && r.want === 30 && r.kbps > 0 && r.cpu >= 0 && r.cpu <= 100, JSON.stringify(r));
  const o = await h.ws(other); o.send({ t: 'health', sid: i.sid }); await assert.rejects(o.next('health', 1200)); o.close();
  c.send({ t: 'health', sid: i.sid }); c.send({ t: 'health', sid: i.sid }); await c.next('health'); await assert.rejects(c.next('health', 600));
  const p = await h.ws(token, 'video', { mon: 1, q: 'pip' }), pi = await p.next('info'); assert.deepEqual([pi.w, pi.h, pi.fps, pi.mon], [640, 360, 12, 1]); await sleep(3000); assert.ok(p.bin() > 10); p.close(); v.close(); c.close();
});
const bar = { mon: 0, x: .55, y: .22, w: .38, h: .1 };
test('watch: stops, survives a lost connection', { skip }, async () => {
  let c = await h.ws(token); c.send({ t: 'watch.start', ...bar, mode: 'stop', secs: 4, sense: 'small' }); assert.equal((await c.next('watch')).state, 'watching');
  await sleep(1000); c.close(); await sleep(17500);
  c = await h.ws(token); c.send({ t: 'watch.get' }); const r = await c.next('watch'); assert.equal(r.state, 'stopped'); assert.ok(r.ago >= 12 && r.doneAgo >= 0, JSON.stringify(r));
  c.send({ t: 'watch.stop' }); assert.equal((await c.next('watch')).state, 'none'); c.close();
});
test('watch: change, refusals, stop when the pairing ends', { skip }, async () => {
  const c = await h.ws(other); c.send({ t: 'watch.start', mon: 0, x: 0, y: 0, w: .001, h: .5 }); assert.equal((await c.next('watch')).why, 'area'); await sleep(600);
  c.send({ t: 'watch.start', mon: 0, x: .9, y: .5, w: .5, h: .5 }); assert.equal((await c.next('watch')).why, 'area'); await sleep(600);
  c.send({ t: 'watch.start', mon: 0, x: .05, y: .1, w: .3, h: .3, mode: 'change' }); await c.next('watch'); await assert.rejects(c.next('watch', 4000));   // 가만히 있는 곳
  c.send({ t: 'watch.start', ...bar, mode: 'change', sense: 'normal' }); assert.equal((await c.next('watch', 40000, m => m.state === 'changed')).mode, 'change'); c.close();
  assert.match(h.log(), /지켜보기 시작: Demo phone/); assert.match(h.log(), /지켜보기 결과: Demo phone · changed/);
});
test('old device: old messages still work', { skip }, async () => { const c = await h.ws(token); c.send({ t: 'ping', c: 5 }); assert.equal((await c.next('pong')).c, 5); c.send({ t: 'k', keys: 'ctrl+v' }); c.send({ t: 'unknown.thing' }); await sleep(300); assert.ok(h.input().some(i => i.keys === 'ctrl+v')); c.close(); });
