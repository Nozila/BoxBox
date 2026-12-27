// The relay of Box Box, to run on any machine with Node 20 or newer: node servidor.js [--porta 8790] [--pagina folder]
// It keeps nothing on disk and writes no addresses. What waits for a computer that is off stays in memory, and is lost if this program closes. Put something that does HTTPS in front of it.
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { extname, join, resolve, sep } from 'node:path';
import { pathToFileURL } from 'node:url';
import { Fio } from './fio.js';
import { AWAY, HOOK, MOST, PHONES, Waiting, ask, card, hook, letter, pack, place, reply, tell, unpack, why } from './regras.js';

const KIND = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.webmanifest': 'application/manifest+json; charset=utf-8', '.txt': 'text/plain; charset=utf-8' };
export function carteiro({ pagina = null, porIp = 40, atras = false, avisa = tell } = {}) {
  const waits = new Map(), boxes = new Map(), from = new Map(), root = pagina && resolve(pagina);
  const web = createServer(async (q, r) => {
    const say = (code, kind, body) => { r.writeHead(code, { 'Content-Type': kind, 'X-Content-Type-Options': 'nosniff', 'X-Frame-Options': 'DENY', 'Referrer-Policy': 'no-referrer', 'Cache-Control': 'no-cache', 'Strict-Transport-Security': 'max-age=31536000' }); r.end(q.method === 'HEAD' ? undefined : body); };
    const g = hook(q.url.split('?')[0]); if (g) return deliver(g, q, say); if (q.method !== 'GET' && q.method !== 'HEAD') return say(405, 'text/plain', ''); let path; try { path = decodeURIComponent(new URL(q.url, 'http://x').pathname); } catch { return say(400, 'text/plain', ''); } if (path === '/vivo') return say(200, 'text/plain', 'ok'); if (!root) return say(path === '/' ? 200 : 404, 'text/plain; charset=utf-8', path === '/' ? 'Carteiro do Box Box. Entrego pacotes que não consigo abrir.' : '');
    const f = resolve(join(root, path === '/' ? 'index.html' : path)); if (!f.startsWith(root + sep) || !KIND[extname(f)]) return say(404, 'text/plain', ''); try { say(200, KIND[extname(f)], await readFile(f)); } catch { say(404, 'text/plain', ''); }
  });
  const lines = new Set(); web.fim = () => { for (const s of lines) s.destroy(); };
  web.on('upgrade', (q, s, head) => {
    lines.add(s); s.on('close', () => lines.delete(s));
    s.on('error', () => { }); const no = code => s.end('HTTP/1.1 ' + code + ' No\r\nConnection: close\r\n\r\n'), p = place(q.url.split('?')[0]); if (!p) return no(404); const ip = (atras && q.headers['x-forwarded-for'] || '').split(',').pop().trim() || s.remoteAddress, n = from.get(ip) || 0; if (n >= porIp) return no(429); const f = Fio.accept(q, s, head, MOST); if (!f) return no(400); from.set(ip, n + 1);
    const left = () => { const k = from.get(ip) - 1; k ? from.set(ip, k) : from.delete(ip); }; p.who === 'pc' ? computer(f, p.box, left) : p.who === 'recado' ? leaves(f, p.box, left) : phone(f, p.box, left);
  });
  /** What waits for one computer. It exists only after the computer itself asked for it. */
  function wait(box, make) { let w = waits.get(box); if (!w && make && waits.size < 500) { const m = new Map(), s = { get: async k => m.get(k), put: async (k, v) => { m.set(k, v); }, delete: async k => { m.delete(k); } }; waits.set(box, w = new Waiting(s, avisa)); } return w; }
  async function wake(box) { const w = wait(box); if (!w) return; clearTimeout(w.timer); const t = await w.next(); if (t !== null) { w.timer = setTimeout(async () => { await w.due(() => awake(box)); wake(box); }, Math.min(2 ** 31 - 1, Math.max(0, t - Date.now()))); w.timer.unref(); } }
  /** A computer that lost power is still on the line for a while, so it has to answer. */
  function awake(box) { const b = boxes.get(box); if (!b) return false; const id = b.next++ >>> 0; return new Promise(done => { b.dues.set(id, done); setTimeout(() => { b.dues.delete(id); done(false); }, 6000).unref(); b.f.send(pack(id, 6)); }); }
  const hand = (box, l) => { const b = boxes.get(box); if (b) for (const x of l) b.f.send(pack(x.id, 5, x.body)); };
  function leaves(f, box, left) {
    const w = wait(box); if (!w) { left(); return f.close(4404); } let known = false, line = Promise.resolve(); const late = setTimeout(() => f.close(4408), 15000); f.onclose = () => { clearTimeout(late); left(); };
    f.onmessage = m => { line = line.then(async () => { const text = typeof m === 'string'; if (!known) { if (!text || !await w.knows(m)) return f.close(4401); known = true; return f.send('ok'); } const ok = text ? await w.ring(m, false) : await w.leave(m); if (text) await wake(box); else if (ok) hand(box, (await w.letters()).slice(-1)); f.send(ok ? 'ok' : 'cheio'); }); };
  }
  async function deliver(g, q, say) {
    const b = boxes.get(g.box); if (!b) return say(503, 'text/plain', ''); if (b.letters.size >= 16) return say(429, 'text/plain', ''); const parts = []; let n = 0; try { for await (const d of q) { n += d.length; if (n > HOOK) return say(413, 'text/plain', ''); parts.push(d); } } catch { return; }
    const id = b.next++ >>> 0, r = await new Promise(done => { b.letters.set(id, done); setTimeout(() => done(null), 12000).unref(); b.f.send(pack(id, 4, letter(g.to, q.method, q.url.split('?')[1] || '', n => q.headers[n], Buffer.concat(parts)))); }); b.letters.delete(id); if (!r) return say(504, 'text/plain', ''); say(r.status, 'text/plain; charset=utf-8', r.text);
  }
  function computer(f, box, left) {
    const asked = ask(); let b = null, trying = false; const late = setTimeout(() => f.close(4408), 10000); f.send(JSON.stringify({ ask: asked })); f.onclose = () => { clearTimeout(late); left(); if (b && boxes.get(box) === b) { boxes.delete(box); for (const x of b.phones.values()) x.close(AWAY); } };
    f.onmessage = async m => {
      if (m === 'ping') return f.send('pong');
      if (!b) { if (trying || typeof m !== 'string') return f.close(4400); trying = true; const c = await card(box, asked, m); if (f.over) return; if (!c) return f.close(4401); clearTimeout(late); const old = boxes.get(box); b = { f, card: c, phones: new Map(), letters: new Map(), dues: new Map(), next: 1 }; boxes.set(box, b); if (old) { for (const x of old.phones.values()) x.close(AWAY); old.f.close(4409); } f.send('{"ok":1}'); const w = wait(box); if (w) hand(box, await w.letters()); return; }
      if (typeof m === 'string') return f.close(4400); const u = unpack(m); if (u && u.what === 4) { b.letters.get(u.id)?.(reply(u.body)); return; } if (u && u.what > 4 && u.what < 9) return aside(box, b, u); const x = u && b.phones.get(u.id); if (!x) return; if (u.what === 2) x.send(u.body); else if (u.what === 3) { b.phones.delete(u.id); x.close(why(u.body)); }
    };
  }
  /** 5 a letter arrived safely, 6 the computer is awake, 7 who may leave something here, 8 the notices to give. */
  async function aside(box, b, u) { if (u.what === 6) { b.dues.get(u.id)?.(true); b.dues.delete(u.id); return; } const text = u.what > 6 ? new TextDecoder().decode(u.body) : '', w = wait(box, u.what === 7 && text); if (!w) return; if (u.what === 5) await w.taken(u.id); else if (u.what === 7) { await w.allow(text); if (!text) { clearTimeout(w.timer); waits.delete(box); } } else { await w.ring(text, true); wake(box); } }
  function phone(f, box, left) {
    const b = boxes.get(box); if (!b || b.phones.size >= PHONES) { left(); return f.close(b ? 4429 : AWAY); } const id = b.next++ >>> 0; b.phones.set(id, f); b.f.send(pack(id, 1)); f.send(b.card);
    f.onclose = () => { left(); if (b.phones.delete(id)) b.f.send(pack(id, 3)); }; f.onmessage = m => { if (m === 'ping') return f.send('pong'); if (typeof m === 'string') return f.close(4400); b.f.send(pack(id, 2, m)); };
  }
  return web;
}
if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const get = (n, d) => { const i = process.argv.indexOf('--' + n); return i < 0 ? d : process.argv[i + 1]; }, porta = +(get('porta', process.env.PORT || 8790)), onde = get('ouvir', '127.0.0.1');
  carteiro({ pagina: get('pagina', null), atras: process.argv.includes('--atras-de-proxy') }).listen(porta, onde, () => console.log('Carteiro em ' + onde + ':' + porta));
}
