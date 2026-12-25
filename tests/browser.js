// 창 없는 Edge 하나를 CDP 로 다룬다 (화면을 띄우지 않음)
const { spawn } = require('node:child_process'), fs = require('node:fs'), os = require('node:os'), path = require('node:path');
const sleep = ms => new Promise(r => setTimeout(r, ms));
async function open({ exe = process.env.EDGE || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', w = 412, h = 892, touch = true, dpr = 2, init = '', args = [] } = {}) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'farhand-page-'));
  const p = spawn(exe, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + dir, '--ignore-certificate-errors', '--no-first-run', '--mute-audio', '--disable-features=LocalNetworkAccessChecks,LocalNetworkAccessChecksWebSockets,BlockInsecurePrivateNetworkRequests,PrivateNetworkAccessForWorkers,WebRtcHideLocalIpsWithMdns', ...args, 'about:blank'], { stdio: 'ignore', windowsHide: true });
  let port; for (let i = 0; i < 100 && !port; i++) { await sleep(100); try { port = fs.readFileSync(path.join(dir, 'DevToolsActivePort'), 'utf8').split('\n')[0]; } catch { } }
  const t = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(x => x.type === 'page'), ws = new WebSocket(t.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
  let id = 0; const wait = new Map(), errors = [], on = {};
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) { const f = wait.get(m.id); wait.delete(m.id); f(m); } else if (on[m.method]) on[m.method](m.params); else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text); else if (m.method === 'Runtime.consoleAPICalled' && ['error', 'warning'].includes(m.params.type)) errors.push(m.params.args.map(a => a.description || a.value).join(' ')); };
  const cmd = (method, params = {}) => new Promise((r, x) => { wait.set(++id, m => m.error ? x(new Error(method + ' ' + m.error.message)) : r(m.result)); ws.send(JSON.stringify({ id, method, params })); });
  await cmd('Page.enable'); await cmd('Runtime.enable');
  const size = (w, h, mobile = true, dpr2 = dpr) => cmd('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: dpr2, mobile });
  await size(w, h); if (touch) await cmd('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
  if (init) await cmd('Page.addScriptToEvaluateOnNewDocument', { source: init });
  const b = {
    errors, cmd, size, on: (m, f) => on[m] = f, js: async s => { const r = await cmd('Runtime.evaluate', { expression: s, awaitPromise: true, returnByValue: true, userGesture: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; },
    go: async url => { await cmd('Page.navigate', { url }); await sleep(300); },
    until: async (s, ms = 8000) => { for (let t = 0; t < ms; t += 100) { if (await b.js(s).catch(() => false)) return true; await sleep(100); } throw new Error('never: ' + s); },
    shot: async f => fs.writeFileSync(f, Buffer.from((await cmd('Page.captureScreenshot', { format: 'png' })).data, 'base64')),
    touch: (type, ...pts) => cmd('Input.dispatchTouchEvent', { type, touchPoints: pts.map(([x, y], i) => ({ x, y, id: i })) }),
    drag: async (pts, n = 8, ms = 12) => { await b.touch('touchStart', pts[0]); for (let k = 1; k < pts.length; k++) for (let i = 1; i <= n; i++) { await b.touch('touchMove', [pts[k - 1][0] + (pts[k][0] - pts[k - 1][0]) * i / n, pts[k - 1][1] + (pts[k][1] - pts[k - 1][1]) * i / n]); await sleep(ms); } await b.touch('touchEnd'); },
    tap: async (x, y) => { await b.touch('touchStart', [x, y]); await sleep(30); await b.touch('touchEnd'); await sleep(60); },
    at: async sel => b.js(`(()=>{const e=${sel.startsWith('(') ? sel : `document.querySelector(${JSON.stringify(sel)})`};e.scrollIntoView({block:'nearest'});const r=e.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]})()`),
    press: async sel => { const [x, y] = await b.at(sel); await b.tap(x, y); }, text: t => cmd('Input.insertText', { text: t }),
    close: async () => { try { await cmd('Browser.close'); } catch { } await sleep(500); try { fs.rmSync(dir, { recursive: true, force: true }); } catch { } }
  };
  return b;
}
/** 글자로 단추 찾기 */
const byText = (t, root = 'document') => `([...${root}.querySelectorAll('button')].find(b=>b.offsetParent!==null&&b.textContent.trim().includes(${JSON.stringify(t)})))`;
module.exports = { open, byText, sleep };
