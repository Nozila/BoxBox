// The same relay on Cloudflare: one small object for each computer, asleep while nobody talks.
import { DurableObject } from 'cloudflare:workers';
import { AWAY, HOOK, MOST, PHONES, ask, card, hook, letter, pack, place, reply, unpack, why } from './regras.js';

export default {
  async fetch(req, env) {
    const u = new URL(req.url), p = place(u.pathname); if (p) { if (req.headers.get('Upgrade') !== 'websocket') return new Response('', { status: 426 }); return env.CAIXA.get(env.CAIXA.idFromName(p.box)).fetch(req); }
    const g = hook(u.pathname); if (g) return env.CAIXA.get(env.CAIXA.idFromName(g.box)).fetch(req);
    return env.PAGINA ? env.PAGINA.fetch(req) : new Response('Carteiro do Box Box. Entrego pacotes que não consigo abrir.', { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
  },
};
/** What has to survive the sleep is written on each connection: k what it is, and for the computer the question asked and the card. */
export class Caixa extends DurableObject {
  constructor(ctx, env) { super(ctx, env); ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair('ping', 'pong')); this.letters = new Map(); }
  pc() { return this.ctx.getWebSockets('pc').find(w => w.readyState === 1 && w.deserializeAttachment()?.card) || null; }
  phones() { return this.ctx.getWebSockets('cel').filter(w => w.readyState === 1); }
  async deliver(g, req, query) {
    const pc = this.pc(); if (!pc) return new Response('', { status: 503 }); if (this.letters.size >= 16) return new Response('', { status: 429 }); if (+(req.headers.get('content-length') || 0) > HOOK) return new Response('', { status: 413 }); const body = new Uint8Array(await req.arrayBuffer()); if (body.length > HOOK) return new Response('', { status: 413 });
    const id = crypto.getRandomValues(new Uint32Array(1))[0] || 1, r = await new Promise(done => { this.letters.set(id, done); setTimeout(() => done(null), 12000); pc.send(pack(id, 4, letter(g.to, req.method, query, n => req.headers.get(n), body))); }); this.letters.delete(id); return r ? new Response(r.text, { status: r.status, headers: { 'Content-Type': 'text/plain; charset=utf-8' } }) : new Response('', { status: 504 });
  }
  async fetch(req) {
    const u = new URL(req.url), g = hook(u.pathname); if (g) return this.deliver(g, req, u.search.slice(1)); const p = place(u.pathname), two = new WebSocketPair(), [out, w] = Object.values(two), shut = code => { w.accept(); w.close(code); return new Response(null, { status: 101, webSocket: out }); };
    if (p.who === 'pc') { if (this.ctx.getWebSockets('pc').length > 6) return shut(4429); const a = ask(); this.ctx.acceptWebSocket(w, ['pc']); w.serializeAttachment({ k: 'pc', box: p.box, ask: a, at: Date.now() }); w.send(JSON.stringify({ ask: a })); if (await this.ctx.storage.getAlarm() === null) await this.ctx.storage.setAlarm(Date.now() + 15000); return new Response(null, { status: 101, webSocket: out }); }
    const pc = this.pc(), on = this.phones(); if (!pc) return shut(AWAY); if (on.length >= PHONES) return shut(4429); const id = crypto.getRandomValues(new Uint32Array(1))[0] || 1; this.ctx.acceptWebSocket(w, ['cel', 'n' + id]); w.serializeAttachment({ k: 'cel', id }); pc.send(pack(id, 1)); w.send(pc.deserializeAttachment().card); return new Response(null, { status: 101, webSocket: out });
  }
  /** Who connected as a computer and never proved it leaves. */
  async alarm() { for (const w of this.ctx.getWebSockets('pc')) { const a = w.deserializeAttachment(); if (!a?.card && Date.now() - a.at > 10000) w.close(4408); } }
  async webSocketMessage(w, m) {
    const a = w.deserializeAttachment(), text = typeof m === 'string'; if (!a) return w.close(4400); if ((text ? m.length : m.byteLength) > MOST) return w.close(1009);
    if (a.k === 'cel') { if (text) return w.close(4400); const pc = this.pc(); if (!pc) return w.close(AWAY); pc.send(pack(a.id, 2, new Uint8Array(m))); return; }
    if (!a.card) { if (!text || a.tried) return w.close(4400); w.serializeAttachment({ ...a, tried: 1 }); const c = await card(a.box, a.ask, m); if (!c) return w.close(4401); for (const o of this.ctx.getWebSockets('pc')) if (o !== w && o.deserializeAttachment()?.card) { o.serializeAttachment({ k: 'old' }); o.close(4409); } for (const x of this.phones()) x.close(AWAY); w.serializeAttachment({ k: 'pc', box: a.box, card: c }); w.send('{"ok":1}'); return; }
    if (text) return w.close(4400); const u = unpack(new Uint8Array(m)); if (u && u.what === 4) { this.letters.get(u.id)?.(reply(u.body)); return; } const x = u && this.ctx.getWebSockets('n' + u.id)[0]; if (!x || x.readyState !== 1) return; if (u.what === 2) x.send(u.body); else if (u.what === 3) { x.serializeAttachment({ k: 'gone' }); x.close(why(u.body)); }
  }
  webSocketClose(w, code) { this.left(w); try { w.close(code === 1005 || code === 1006 ? 1000 : code); } catch { } }
  webSocketError(w) { this.left(w); }
  left(w) { const a = w.deserializeAttachment(); if (a?.k === 'cel') { const pc = this.pc(); if (pc) pc.send(pack(a.id, 3)); } else if (a?.k === 'pc' && a.card) for (const x of this.phones()) x.close(AWAY); }
}
