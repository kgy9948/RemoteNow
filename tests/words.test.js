// 영어 화면에 한국어가 남지 않게: 코드의 T('…') 가 모두 번역되어 있는지 · 웹 화면 파일이 사이트의 것과 같은지
const { test } = require('node:test'), assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.join(__dirname, '..'), read = f => fs.readFileSync(path.join(root, f), 'utf8').replace(/\r\n/g, '\n'), ko = /[가-힣]/;
test('page', () => {
  const app = read('host/wwwroot/app.js'), more = read('host/wwwroot/more.js'), html = read('host/wwwroot/index.html'), EN = {};
  Object.assign(EN, new Function('return ' + app.match(/const EN = (\{[\s\S]*?\n\});/)[1])(), new Function('return ' + more.match(/Object\.assign\(R\.EN, (\{[\s\S]*?\n\})\);/)[1])());
  const used = new Set(); for (const m of html.matchAll(/data-t(?:-ph|-title)?="([^"]+)"|title="([^"]+)"/g)) used.add(m[1] || m[2]);
  const lit = /'((?:[^'\\]|\\.)*)'/g; for (const src of [app, more]) for (const m of src.matchAll(/\b(?:T|F|opt|prompt1|tool)\(([^\n]*)/g)) for (const l of m[1].matchAll(lit)) used.add(new Function(`return '${l[1]}'`)());
  assert.deepEqual([...used].filter(s => ko.test(s) && !EN[s] && !/^[가-힣]+: $/.test(s)), []);
});
test('windows', () => {
  const en = new Set(read('host/src/i18n_en.tsv').split('\n').map(l => l.split('\t')[0].replace(/\\n/g, '\n'))), missing = [];
  for (const f of fs.readdirSync(path.join(root, 'host/src')).filter(f => f.endsWith('.cs'))) for (const m of read('host/src/' + f).matchAll(/(?:(?<![\w.])T|I18n\.T)\("((?:[^"\\]|\\.)*)"\)/g)) { const s = JSON.parse(`"${m[1]}"`); if (ko.test(s) && !en.has(s)) missing.push(f + ': ' + s); }
  assert.deepEqual(missing, []);
});
test('android', () => { const keys = f => [...read(f).matchAll(/name="(\w+)"/g)].map(m => m[1]).sort(); assert.deepEqual(keys('android/app/src/main/res/values/strings.xml').filter(k => k !== 'title'), keys('android/app/src/main/res/values-ko/strings.xml')); });
test('site copy', () => { for (const f of ['index.html', 'app.js', 'more.js', 'app.css']) assert.ok(read('host/wwwroot/' + f) === read('docs/app/' + f), f + ': run tools/package.ps1 or copy it to docs/app'); });
