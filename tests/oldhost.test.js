// 새 페이지(사이트의 P2P 화면) + 옛 PC: FARHAND_OLD=<옛 FarHand.exe> node --test tests/oldhost.test.js
// 옛 exe 는 가짜 화면을 모르므로 ffmpeg 자리에 아무 화면도 잡지 않는 프로그램을 넣는다. 옛 exe 의 클립보드는 진짜라서 붙여넣기는 여기서 시험하지 않는다
const { test } = require('node:test'), assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const { start, sleep } = require('./host.js'), { open } = require('./browser.js');
test('new page with an old PC', { skip: !process.env.FARHAND_OLD }, async () => {
  const h = await start({ exe: process.env.FARHAND_OLD, old: true, port: 48992, cfg: { ffmpegPath: 'C:\\Windows\\System32\\where.exe' } }); let b;
  try {
    const token = await h.pair('Demo phone'), www = path.join(__dirname, '../host/wwwroot'); b = await open({ init: `localStorage.rn_token=${JSON.stringify(token)}` });
    // 페이지 파일만 새 것으로 바꿔 끼움
    const files = { '/': 'index.html', '/app.js': 'app.js', '/more.js': 'more.js', '/app.css': 'app.css' }, type = { html: 'text/html', js: 'text/javascript', css: 'text/css' };
    b.on('Fetch.requestPaused', p => { const f = files[new URL(p.request.url).pathname]; if (!f) return b.cmd('Fetch.continueRequest', { requestId: p.requestId }); b.cmd('Fetch.fulfillRequest', { requestId: p.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: type[f.split('.')[1]] + '; charset=utf-8' }], body: fs.readFileSync(path.join(www, f)).toString('base64') }); });
    await b.go(h.base + '/icon.svg'); await sleep(500);
    await b.cmd('Fetch.enable', { patterns: [{ urlPattern: h.base + '/*' }] });
    await b.go(h.base + '/?lang=ko'); await b.until(`!!window.RN`); await b.cmd('Fetch.disable');   // 가로채는 동안에는 웹소켓이 붙지 못함: 풀면 앱이 스스로 다시 붙음
    await b.until(`window.RN && RN.online && RN.info`, 15000); await sleep(500);
    assert.equal(await b.js(`RN.features.size`), 0); assert.match(h.hello.version, /^1\.7\./);
    await b.js(`document.getElementById('spotBtn').onclick();document.querySelector('#spots .chip.add').click()`); await sleep(900); assert.equal(await b.js(`JSON.parse(JSON.parse(localStorage.rn_store).views.v).length`), 1);
    await b.js(`document.getElementById('watchBtn').onclick()`); assert.equal(await b.js(`!!document.getElementById('pick')`), false); assert.match(await b.js(`document.getElementById('toast').textContent`), /업데이트/);
    await b.js(`document.getElementById('stat').onclick()`); await b.until(`!!RN.test.judge()`, 6000); assert.equal(await b.js(`RN.test.judge().rows.length`), 2);
    await b.js(`RN.send({t:'k',keys:'f5'})`); await sleep(300); assert.ok(h.input().some(i => i.keys === 'f5')); assert.ok(!h.input().some(i => /store|watch|health/.test(i.t)), JSON.stringify(h.input()));
    assert.deepEqual(b.errors, []);
  } finally { if (b) await b.close(); await h.stop(); }
});
