// 시험용 PC: 127.0.0.1 에서만 듣고, 화면 · 모니터 · 클립보드 · 입력은 모두 가짜 (진짜 화면이나 설치된 앱을 건드리지 않음)
const { spawn } = require('node:child_process'), fs = require('node:fs'), os = require('node:os'), path = require('node:path');
process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0'; process.removeAllListeners('warning'); process.on('warning', () => { });
const sleep = ms => new Promise(r => setTimeout(r, ms));
/** env: FARHAND_EXE, FARHAND_SCREEN (영상 파일, {mon} = 모니터 번호) */
async function start({ exe = process.env.FARHAND_EXE, screen = process.env.FARHAND_SCREEN, port = 48990, cfg = {}, old = false } = {}) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'farhand-test-'));
  fs.writeFileSync(path.join(dir, 'config.json'), JSON.stringify({ port, hostName: 'DEMO-PC', setupVersion: 99, startWithWindows: false, downloadDir: path.join(dir, 'in'), ...cfg }));
  const args = ['--loopback', '--headless', '--stdin', '--cfgdir', dir, '--test-pin', '123456', '--dry-input']; if (!old) args.push('--test-screen', screen);
  const p = spawn(exe, args, { env: { ...process.env, NAMULABS_CMD_TEST: 'fh' + port }, stdio: ['pipe', 'ignore', 'ignore'], windowsHide: true }); p.stdin.on('error', () => { });
  const base = `https://127.0.0.1:${port}`; let hello; const t0 = Date.now();
  for (let i = 0; i < 100; i++) { try { hello = await (await fetch(base + '/api/hello')).json(); break; } catch { await sleep(100); } }
  if (!hello) { p.kill(); throw new Error('host did not start'); }
  const h = {
    dir, port, base, hello, pid: p.pid, startMs: Date.now() - t0, op: async o => { p.stdin.write(JSON.stringify(o) + '\n'); await sleep(250); }, cfg: () => JSON.parse(fs.readFileSync(path.join(dir, 'config.json'), 'utf8')),
    log: () => fs.readFileSync(path.join(dir, 'host.log'), 'utf8'), input: () => { try { return fs.readFileSync(path.join(dir, 'dry-input.log'), 'utf8').trim().split(/\r?\n/).map(JSON.parse); } catch { return []; } },
    clip: () => JSON.parse(fs.readFileSync(path.join(dir, 'fake-clip.json'), 'utf8')), setClip: c => fs.writeFileSync(path.join(dir, 'fake-clip.json'), JSON.stringify(c)),
    pair: async name => { const cfgPin = '123456'; const j = await (await fetch(base + '/api/pair', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ pin: cfgPin, name }) })).json(); if (!j.token) throw new Error('pair ' + j.error); return j.token; },
    ws: (token, kind = 'input', extra = {}) => new Promise((res, rej) => {
      const w = new WebSocket(`wss://127.0.0.1:${port}/ws`); w.binaryType = 'arraybuffer'; const q = [], waits = []; let bin = 0;
      w.onopen = () => w.send(JSON.stringify({ token, kind, ...extra })); w.onerror = () => rej(new Error('ws'));
      const c = { w, bin: () => bin, closed: false, send: o => w.send(typeof o === 'string' || o instanceof Uint8Array ? o : JSON.stringify(o)),
        next: (t, ms = 5000, f = () => true) => new Promise((r, x) => { const ok = m => m.t === t && f(m), i = q.findIndex(ok); if (i >= 0) return r(q.splice(i, 1)[0]); const e = { ok, r }; waits.push(e); setTimeout(() => { const k = waits.indexOf(e); if (k >= 0) { waits.splice(k, 1); x(new Error('no ' + t)); } }, ms); }), close: () => w.close() };
      w.onclose = () => c.closed = true;
      w.onmessage = e => { if (typeof e.data !== 'string') { bin++; return; } const m = JSON.parse(e.data); if (m.t === 'auth') { c.auth = m; return m.ok ? res(c) : res(c); } const i = waits.findIndex(x => x.ok(m)); if (i >= 0) waits.splice(i, 1)[0].r(m); else q.push(m); };
    }),
    stop: async () => { p.kill(); await sleep(400); for (let i = 0; i < 5; i++) try { fs.rmSync(dir, { recursive: true, force: true }); break; } catch { await sleep(400); } }
  };
  return h;
}
module.exports = { start, sleep };
