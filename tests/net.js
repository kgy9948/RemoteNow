// 시험용 네트워크: 끊기거나 느린 줄 (proxy) · 이 PC 안의 가짜 중계 (broker). 모두 127.0.0.1 에서만
const net = require('node:net'), http = require('node:http'), crypto = require('node:crypto');
/** cut() = 소켓은 열린 채 아무것도 지나가지 않음 (Wi-Fi 가 사라진 것처럼) · o.rate = PC → 기기 초당 바이트 */
const proxy = (from, to, o = {}) => new Promise(ready => {
  const all = new Set(); let dead = false;
  const srv = net.createServer(c => {
    if (dead) { c.pause(); c.on('error', () => { }); all.add(c); return; }
    const u = net.connect(to, '127.0.0.1');
    for (const s of [c, u]) { all.add(s); s.setNoDelay(true); s.on('error', () => { }); s.on('close', () => { all.delete(s); if (!dead) { c.destroy(); u.destroy(); } }); }
    let next = Date.now(); c.on('data', d => { if (!dead) u.write(d); });
    u.on('data', d => { if (dead) return; if (!o.rate) { c.write(d); return; } next = Math.max(next, Date.now()) + d.length * 1000 / o.rate; u.pause(); setTimeout(() => { if (!dead) { c.write(d); u.resume(); } }, next - Date.now()); });
  });
  const p = { o, cut() { dead = true; for (const s of all) s.pause(); }, heal() { dead = false; for (const s of all) s.destroy(); }, close() { for (const s of all) s.destroy(); srv.close(); } };
  srv.listen(from, '127.0.0.1', () => ready(p));
});
/** 아주 작은 MQTT 3.1.1 중계 (WebSocket, QoS 0): 연결 · 구독 · 전달만 */
const broker = port => new Promise(ready => {
  const subs = new Map(), srv = http.createServer();
  const packet = (h, b) => { const len = []; let n = b.length; do { let d = n % 128; n = Math.floor(n / 128); if (n > 0) d |= 128; len.push(d); } while (n > 0); return Buffer.concat([Buffer.from([h, ...len]), b]); };
  const frame = b => Buffer.concat([b.length < 126 ? Buffer.from([0x82, b.length]) : b.length < 65536 ? Buffer.from([0x82, 126, b.length >> 8, b.length & 255]) : (() => { const x = Buffer.alloc(10); x[0] = 0x82; x[1] = 127; x.writeUInt32BE(b.length, 6); return x; })(), b]);
  srv.on('upgrade', (q, s) => {
    s.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Protocol: mqtt\r\nSec-WebSocket-Accept: ' + crypto.createHash('sha1').update(q.headers['sec-websocket-key'] + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64') + '\r\n\r\n');
    let raw = Buffer.alloc(0), mq = Buffer.alloc(0); subs.set(s, new Set()); s.on('error', () => { }); s.on('close', () => subs.delete(s));
    s.on('data', d => {
      raw = Buffer.concat([raw, d]);
      while (raw.length >= 2) {
        let n = raw[1] & 127, i = 2; if (n === 126) { n = raw.readUInt16BE(2); i = 4; } else if (n === 127) { n = raw.readUInt32BE(6); i = 10; }
        const m = raw[1] & 128; if (raw.length < i + (m ? 4 : 0) + n) break; const key = m ? raw.subarray(i, i += 4) : null, body = Buffer.from(raw.subarray(i, i + n)), op = raw[0] & 15; raw = raw.subarray(i + n);
        if (key) for (let k = 0; k < n; k++) body[k] ^= key[k & 3]; if (op === 8) { s.end(); return; } if (op > 2) continue; mq = Buffer.concat([mq, body]);
      }
      while (mq.length >= 2) {
        let n = 0, mul = 1, i = 1; while (true) { const b = mq[i++]; n += (b & 127) * mul; mul *= 128; if (!(b & 128)) break; } if (mq.length < i + n) return;
        const t = mq[0] >> 4, b = mq.subarray(i, i + n); mq = mq.subarray(i + n);
        if (t === 1) s.write(frame(packet(0x20, Buffer.from([0, 0])))); else if (t === 8) { const l = b.readUInt16BE(2); subs.get(s).add(b.subarray(4, 4 + l).toString()); s.write(frame(packet(0x90, Buffer.from([b[0], b[1], 0])))); }
        else if (t === 3) { const topic = b.subarray(2, 2 + b.readUInt16BE(0)).toString(); for (const [o, set] of subs) if (set.has(topic)) o.write(frame(packet(0x30, Buffer.from(b)))); }
      }
    });
  });
  srv.listen(port, '127.0.0.1', () => ready({ url: `ws://127.0.0.1:${port}/`, close: () => { for (const s of subs.keys()) s.destroy(); srv.close(); } }));
});
module.exports = { proxy, broker };
