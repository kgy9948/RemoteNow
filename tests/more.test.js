// 화면과 상관없는 계산 시험: node --test tests/more.test.js
const { test } = require('node:test'), assert = require('node:assert/strict');
const FH = require('../host/wwwroot/more.js');

test('password-like text is kept out of the drawer', () => {
  for (const s of ['Tr0ub4dor&3', 'aB3$efgh', 'correctHorse9!', 'Zx9-Qw7-Lp2']) assert.equal(FH.looksSecret(s), true, s);
  for (const s of ['hello', '안녕하세요 Hello 123!', 'Meeting at 3 PM, Room B2', 'https://Example.com/A1?b=2', 'someone@Example1.com', 'C:\\Work\\Plan1.txt', 'example.com/Page1', '010-1234-5678', 'thankyou', '']) assert.equal(FH.looksSecret(s), false, s);
});
test('strokes', () => {
  const line = (...p) => { const o = []; for (let i = 1; i < p.length; i++) for (let k = 0; k <= 10; k++) o.push([p[i - 1][0] + (p[i][0] - p[i - 1][0]) * k / 10, p[i - 1][1] + (p[i][1] - p[i - 1][1]) * k / 10]); return o; };
  assert.equal(FH.segs(line([0, 0], [200, 0], [200, 200], [0, 200], [0, 20])), 'RDLU');
  assert.equal(FH.segs(line([0, 0], [10, 5])), '');
  assert.equal(FH.segs([]), '');
  assert.equal(FH.arrows('RDL'), '→↓←');
});
test('key names', () => {
  assert.equal(FH.keyCombo('Ctrl + Shift + S'), 'ctrl+shift+s'); assert.equal(FH.keyCombo('F5'), 'f5'); assert.equal(FH.keyCombo('Del'), 'delete');
  for (const s of ['', 'ctrl+foo', 'f25', 'a+b+c+d+e+f', 'format c:']) assert.equal(FH.keyCombo(s), null, s);
});
test('recorder never keeps typed text', () => {
  const r = new FH.Recorder();
  for (const o of [{ t: 'a', x: .5, y: .5, mon: 0 }, { t: 'b', b: 'left', a: 'click' }, { t: 'txt', text: 'hunter2' }, { t: 'kd', vk: 65 }, { t: 'k', keys: 'ctrl+s' }, { t: 's', dy: 120 }, { t: 's', dy: 120 },
    { t: 'a', x: .1, y: .1, mon: 0 }, { t: 'b', b: 'left', a: 'down' }, { t: 'a', x: .6, y: .1, mon: 0 }, { t: 'b', b: 'left', a: 'up' }, { t: 'm', dx: 3, dy: 1 }, { t: 'b', b: 'right', a: 'click' }]) r.feed(o);
  assert.deepEqual(r.steps, [{ a: 'click', b: 'left', x: .5, y: .5, mon: 0 }, { a: 'key', keys: 'ctrl+s' }, { a: 'scroll', dy: 240 }, { a: 'drag', x: .1, y: .1, x2: .6, y2: .1, mon: 0 }, { a: 'click', b: 'right' }]);
  assert.equal(r.typed, true); assert.ok(!JSON.stringify(r.steps).includes('hunter2'));
  assert.deepEqual(FH.cleanSteps(r.steps), r.steps);
  for (let i = 0; i < 99; i++) r.feed({ t: 'k', keys: 'a' }); assert.equal(r.steps.length, FH.MAX_STEPS);
});
test('broken saved steps are dropped', () => assert.deepEqual(FH.cleanSteps([null, { a: 'x' }, { a: 'key', keys: 'rm -rf' }, { a: 'wait', ms: 1e9 }, { a: 'click', b: 'left', x: 9, y: 0 }, { a: 'wait', ms: 300 }]), [{ a: 'wait', ms: 300 }]));
test('ring starts at a key frame and keeps to its time and size', () => {
  const r = new FH.Ring(30, 1000), d = n => new Uint8Array(n);
  r.push(d(1), false, 0, 'c'); assert.equal(r.f.length, 0);
  for (let i = 0; i < 60 * 10; i++) r.push(d(1), i % 10 === 0, i * 100, 'c');
  assert.ok(r.f[0].key); assert.ok(r.span >= 29000 && r.span <= 32000, r.span); assert.equal(r.bytes, r.f.length);
  const u = r.upTo(5250); assert.ok(u[0].key); assert.ok(u.slice(1).every(f => !f.key)); assert.ok(u.at(-1).t - r.f[0].t <= 5250);
  r.push(d(990), true, 60000, 'c'); r.push(d(1), true, 60100, 'c'); assert.ok(r.bytes <= 1000 && r.f[0].key);
  r.push(d(1), true, 60200, 'other'); assert.equal(r.f.length, 1);
});
test('spots survive another screen size', () => {
  const v = FH.fromSpot({ s: 2.5, cx: .7, cy: .3 }, 400, 800, 1920, 1080), k = Math.min(400 / 1920, 800 / 1080);
  const rect = { l: v.x, t: v.y, w: 1920 * k * v.s, h: 1080 * k * v.s }, b = FH.toSpot(rect, 400, 800, v.s);
  assert.deepEqual(b, { s: 2.5, cx: .7, cy: .3 });
  assert.deepEqual(FH.fromSpot({ s: 1, cx: .1, cy: .1 }, 400, 800, 1920, 1080), { s: 1, x: 0, y: 0 });
});
test('one-hand pointer pushes the view at the edge', () => { assert.deepEqual(FH.follow(200, 400, 400, 800), { dx: 0, dy: 0 }); assert.deepEqual(FH.follow(390, 10, 400, 800), { dx: -50, dy: 50 }); });
test('what is slow', () => {
  const ok = { waiting: 0, dropped: 0, sendMs: 1, cpu: 20, made: 60, want: 60, encoder: 'h264_amf', gdi: false, idleSkip: false }, me = { rtts: [8, 9, 10, 9], decMs: 6, drops: 0 };
  assert.equal(FH.judge(ok, me).worst, null);
  assert.equal(FH.judge({ ...ok, dropped: 4, waiting: 80 }, me).worst, 'net');
  assert.equal(FH.judge(ok, { ...me, rtts: [200, 220, 210] }).worst, 'net');
  assert.equal(FH.judge({ ...ok, made: 25 }, me).worst, 'enc');
  assert.equal(FH.judge({ ...ok, made: 25, idleSkip: true }, me).worst, null);
  assert.equal(FH.judge({ ...ok, made: 25, cpu: 97 }, me).worst, 'pc');
  assert.equal(FH.judge(ok, { ...me, drops: 5 }).worst, 'dev');
  assert.equal(FH.judge({ ...ok, cpu: 99 }, me).worst, null); assert.equal(FH.judge({ ...ok, cpu: 99 }, me).rows[1].level, 1);
  assert.equal(FH.judge(null, me).rows.length, 2);
  assert.equal(FH.judge({ ...ok, cpu: -1 }, me).worst, null);
});
