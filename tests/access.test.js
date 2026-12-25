// 접속이 끊기거나 새어 나가지 않는지: host.test.js 와 같은 환경 변수로 node --test tests/access.test.js
const { test } = require('node:test'), assert = require('node:assert/strict'), net = require('node:net'), fs = require('node:fs'), os = require('node:os'), path = require('node:path'), { spawn } = require('node:child_process');
const { start, sleep } = require('./host.js'), { open } = require('./browser.js'), { broker } = require('./net.js');
const skip = !process.env.FARHAND_EXE, post = (h, body, headers = {}) => fetch(h.base + '/api/pair', { method: 'POST', headers, body });

test('a port that is busy at first is opened later', { skip }, async () => {
  const s = net.createServer().listen(48951, '127.0.0.1'); await sleep(200);
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'farhand-test-')); fs.writeFileSync(path.join(dir, 'config.json'), JSON.stringify({ port: 48951, setupVersion: 99 }));
  const p = spawn(process.env.FARHAND_EXE, ['--loopback', '--headless', '--cfgdir', dir, '--dry-input', '--test-screen', process.env.FARHAND_SCREEN], { env: { ...process.env, NAMULABS_CMD_TEST: 'fhport' }, stdio: 'ignore', windowsHide: true });
  try { await sleep(4000); s.close(); let ok = false; for (let i = 0; i < 80 && !ok; i++) { await sleep(100); ok = await fetch('https://127.0.0.1:48951/api/hello').then(r => r.ok, () => false); } assert.ok(ok, fs.readFileSync(path.join(dir, 'host.log'), 'utf8')); }
  finally { p.kill(); await sleep(400); fs.rmSync(dir, { recursive: true, force: true }); }
});
test('a removed device is cut off at once, a disconnected one stays away until asked', { skip }, async () => {
  const h = await start({ port: 48952 });
  try {
    const lost = await h.pair('Lost phone'), mine = await h.pair('Demo phone'), id = n => h.cfg().devices.find(d => d.name === n).id;
    const a = await h.ws(lost), v = await h.ws(lost, 'video', { mon: 0, q: 'low' }), b = await h.ws(mine);
    await h.op({ op: 'forget', id: id('Lost phone') }); await sleep(800); assert.ok(a.closed && v.closed && !b.closed); assert.equal((await h.ws(lost)).auth.ok, false);
    const bv = await h.ws(mine, 'video', { mon: 0, q: 'low' }), told = b.next('kicked', 3000); await h.op({ op: 'kick' }); await told; await sleep(600); assert.ok(b.closed && bv.closed);
    const w = new WebSocket(`wss://127.0.0.1:48952/ws`), got = []; w.onopen = () => w.send(JSON.stringify({ token: mine, kind: 'input' })); w.onmessage = e => got.push(JSON.parse(e.data)); await sleep(1000); assert.deepEqual(got, [{ t: 'kicked' }]);
    const c = await h.ws(mine, 'input', { again: true }); assert.equal(c.auth.ok, true); assert.equal((await h.ws(mine)).auth.ok, true);
  } finally { await h.stop(); }
});
test('before the PIN: no large bodies, five tries for everybody together, other sites need the PIN', { skip }, async () => {
  const h = await start({ port: 48953, cfg: { noPin: true } });
  try {
    assert.equal(h.hello.nopin, true); assert.ok((await (await post(h, '{"name":"Demo"}', { Origin: h.base })).json()).token); assert.ok((await (await post(h, '{"name":"App"}')).json()).token);
    const from = { Origin: 'https://other.example' }; assert.equal((await (await post(h, '{"name":"x"}', from)).json()).error, 'wrong'); assert.equal((await post(h, '{"pin":5,"name":{}}', from)).status, 403);
    assert.ok(![200, 403].includes(await post(h, '{"pin":"' + 'x'.repeat(5 << 20) + '"}').then(r => r.status, () => 0)));
    const r = await Promise.all(Array.from({ length: 80 }, (_, i) => post(h, JSON.stringify({ pin: '99' + (1000 + i) }), from).then(x => x.json()))); assert.ok(r.filter(x => x.error === 'wrong').length <= 5); assert.equal((await (await post(h, '{"pin":"123456"}', from)).json()).error, 'locked');
    const t = (await (await post(h, '{"name":"Up"}')).json()).token, up = await fetch(h.base + '/api/upload?name=' + encodeURIComponent('..\\..\\big file.bin'), { method: 'POST', headers: { Authorization: 'Bearer ' + t }, body: Buffer.alloc(3 << 20, 7) }); assert.equal((await up.json()).name, 'big file.bin'); assert.equal(fs.statSync(path.join(h.dir, 'in', 'big file.bin')).size, 3 << 20);
  } finally { await h.stop(); }
});
test('page: the no-PIN question can be seen, and "disconnect" on the PC is final until the button is pressed', { skip }, async () => {
  const h = await start({ port: 48954, cfg: { noPin: true } }), b = await open();
  try {
    await b.go(h.base + '/?client=android&lang=ko'); await b.until(`document.getElementById('ask').getBoundingClientRect().width>0`); if (process.env.SHOTS) await b.shot(path.join(process.env.SHOTS, 'nopin-ko.png'));
    await b.press('#askYes'); await b.until(`window.RN&&RN.online&&RN.info`, 15000); await h.op({ op: 'kick' }); await b.until(`document.getElementById('ended').getBoundingClientRect().width>0`); if (process.env.SHOTS) await b.shot(path.join(process.env.SHOTS, 'ended-ko.png'));
    await sleep(3000); assert.equal(await b.js(`RN.online`), false); await b.press('#endedGo'); await b.until(`RN.online&&document.getElementById('overlay').hidden`, 10000); assert.deepEqual(b.errors, []);
  } finally { await b.close(); await h.stop(); }
});
test('from outside (P2P): a phone paired at home needs no PIN, no-PIN does not count, disconnect works', { skip }, async () => {
  const m = await broker(48956); process.env.FARHAND_TEST_BROKER = m.url;
  const code = 'AAAAAAAAAAAAAAAAAAAAAA.' + 'B'.repeat(42) + 'A', h = await start({ port: 48955, cfg: { p2p: true, p2pCode: code, noPin: true } }); delete process.env.FARHAND_TEST_BROKER;
  const token = await h.pair('Home phone');
  const stub = t => `const W=WebSocket;window.WebSocket=new Proxy(W,{construct:(c,a)=>new c(/broker/.test(a[0])?${JSON.stringify(m.url)}:a[0],...a.slice(1))});const P=RTCPeerConnection;window.RTCPeerConnection=function(){return new P()};window.RNAndroid={getToken:()=>${JSON.stringify(t)},setToken:x=>window.SET=x,features:()=>''};`;
  const flags = ['--allow-loopback-in-peer-connection'], b = await open({ init: stub(token), args: flags }); let c;
  try {
    await b.go(h.base + '/?client=android&lang=ko#p2p=' + code); await b.until(`window.RN&&RN.online&&RN.info&&document.getElementById('overlay').hidden`, 30000); assert.equal(await b.js(`document.getElementById('pair').hidden`), true); assert.match(h.log(), /연결: Home phone \(P2P\)/);
    await h.op({ op: 'kick' }); await b.until(`!document.getElementById('ended').hidden`); await b.press('#endedGo'); await b.until(`RN.online&&document.getElementById('overlay').hidden`, 15000); assert.deepEqual(b.errors, []);
    c = await open({ init: stub(''), args: flags }); await c.go(h.base + '/?client=android&lang=ko#p2p=' + code); await c.until(`document.getElementById('pairHost').textContent.includes('P2P')&&/DEMO/.test(document.getElementById('pairHost').textContent)`, 30000); assert.equal(await c.js(`document.getElementById('ask').hidden`), true);
    const n = h.cfg().devices.length; await c.js(`document.getElementById('pin').value='000000'`); await c.press('#pairBtn'); await c.until(`document.getElementById('pairErr').textContent.includes('틀렸')`); assert.equal(h.cfg().devices.length, n);
  } finally { await b.close(); if (c) await c.close(); await h.stop(); m.close(); }
});
