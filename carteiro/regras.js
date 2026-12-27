// What the relay needs to know, the same on Node and on Cloudflare. It delivers packets between a computer and its phones and has no key to open any of them.
export const MOST = 80 * 1024;   // bytes in one message; Box Box sends up to 33 KB
export const PHONES = 8;         // phones at the same time for each computer
export const AWAY = 4404;        // the computer is not here
const enc = new TextEncoder();
export const long = s => Uint8Array.from(atob(String(s).replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0));
export const short = b => btoa(String.fromCharCode(...b)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
/** /pc/<box> is the computer, /cel/<box> is a phone, /recado/<box> is a phone leaving something for a computer that is off. */
export function place(path) { const m = path.match(/\/(pc|cel|recado)\/([\w-]{22})$/); return m && { who: m[1], box: m[2] }; }
/** /gancho/<box>/<channel>: WhatsApp and Teams only deliver to a public address, so the relay passes the request on. These are not ciphered by us, and whoever runs the relay could read them. */
export function hook(path) { const m = path.match(/^\/gancho\/([\w-]{22})\/(whatsapp|teams)$/); return m && { box: m[1], to: m[2] }; }
export const HOOK = 60 * 1024, HEADS = ['x-hub-signature-256', 'authorization', 'content-type'];
/** What the computer needs to check by itself that the message is really from there. */
export function letter(to, method, query, head, body) { const h = {}; for (const n of HEADS) { const v = head(n); if (v && v.length < 6000) h[n] = v; } const top = enc.encode(JSON.stringify({ to, method, query: query.slice(0, 1000), head: h }) + '\n'), r = new Uint8Array(top.length + body.length); r.set(top); r.set(body, top.length); return r; }
/** The answer: two bytes with the number and the text. */
export function reply(b) { const n = b.length < 2 ? 502 : b[0] | b[1] << 8; return { status: n >= 200 && n < 600 ? n : 502, text: b.slice(2) }; }
export const ask = () => short(crypto.getRandomValues(new Uint8Array(24)));
/** The address of a computer is made from its keys, so only who has them can sit there. Returns the card the phones receive, or null. */
export async function card(box, asked, text) {
  try {
    if (text.length > 1000) return null; const o = JSON.parse(text), key = long(o.key), seal = long(o.seal), sign = long(o.sign); if (key.length !== 65 || seal.length !== 65 || sign.length !== 64) return null;
    const all = new Uint8Array(130); all.set(key); all.set(seal, 65); const print = new Uint8Array(await crypto.subtle.digest('SHA-256', all)); if (short(print.slice(0, 16)) !== box) return null;
    const k = await crypto.subtle.importKey('raw', seal, { name: 'ECDSA', namedCurve: 'P-256' }, false, ['verify']); if (!await crypto.subtle.verify({ name: 'ECDSA', hash: 'SHA-256' }, k, sign, enc.encode('box-box carteiro 1 ' + box + ' ' + asked))) return null;
    return JSON.stringify({ key: short(key), seal: short(seal) });
  } catch { return null; }
}
/** To the computer every packet goes with the number of the phone and what happened: 1 arrived, 2 a message, 3 left. */
export function pack(id, what, body = new Uint8Array(0)) { const r = new Uint8Array(5 + body.length); new DataView(r.buffer).setUint32(0, id, true); r[4] = what; r.set(body, 5); return r; }
export function unpack(b) { if (b.length < 5) return null; return { id: new DataView(b.buffer, b.byteOffset, b.length).getUint32(0, true), what: b[4], body: b.subarray(5) }; }
/** Why the computer sent a phone away: 1 not known, 2 the invitation is over, 3 something did not match. */
export const why = body => 4000 + (body.length && body[0] > 0 && body[0] < 4 ? body[0] : 3);
// ---- while the computer is off
const LETTERS = 30, BIG = 24 * 1024, RINGS = 40, DAYS = 14 * 864e5, LATE = 6 * 36e5;
/** Only the services that take notices to phones and browsers, so that nobody uses the relay to knock on another door. */
const HOUSES = /^(?:fcm\.googleapis\.com|updates\.push\.services\.mozilla\.com|(?:[\w-]+\.)*push\.apple\.com|(?:[\w-]+\.)*notify\.windows\.com)$/;
export function house(url) { try { const u = new URL(url); return u.protocol === 'https:' && !u.port && !u.username && HOUSES.test(u.hostname); } catch { return false; } }
const fine = x => x && Number.isFinite(x.at) && x.at < Date.now() + 40 * 864e5 && typeof x.url === 'string' && x.url.length < 1200 && house(x.url) && typeof x.auth === 'string' && /^vapid [\x21-\x7e ]{20,1200}$/.test(x.auth) && typeof x.body === 'string' && /^[\w-]{100,5600}$/.test(x.body);
const clean = l => (Array.isArray(l) ? l : []).filter(fine).map(x => ({ at: x.at, url: x.url, auth: x.auth, body: x.body }));
export const mark = async text => short(new Uint8Array(await crypto.subtle.digest('SHA-256', enc.encode(text))));
/** Delivers a notice that is already ciphered for the phone and already signed by who made it. */
export const tell = (x, get = fetch) => get(x.url, { method: 'POST', redirect: 'manual', headers: { Authorization: x.auth, TTL: '7200', Urgency: 'high', 'Content-Encoding': 'aes128gcm', 'Content-Type': 'application/octet-stream' }, body: long(x.body) });
/** What waits for a computer: closed letters from its phones and notices with a time. store: get, put and delete, the same as on Cloudflare. It opens neither. */
export class Waiting {
  constructor(store, tells = tell) { this.store = store; this.tells = tells; this.line = Promise.resolve(); }
  /** Whoever changes the lists does it one at a time. */
  turn(f) { const r = this.line.then(f); this.line = r.catch(() => { }); return r; }
  /** The computer says who may leave something: the sum of a secret that only its phones have. Without one, everything is erased. */
  async allow(sum) { if (!sum) { for (const k of ['pass', 'letters', 'rings']) await this.store.delete(k); return; } if (await this.store.get('pass') !== sum) await this.store.put('pass', sum); }
  async knows(pass) { const p = await this.store.get('pass'); return !!p && typeof pass === 'string' && pass.length < 100 && p === await mark(pass); }
  async letters() { return (await this.store.get('letters') || []).filter(x => x.at > Date.now() - DAYS); }
  leave(body) { return this.turn(async () => { const l = await this.letters(); if (body.length < 100 || body.length > BIG || l.length >= LETTERS) return false; l.push({ id: crypto.getRandomValues(new Uint32Array(1))[0] || 1, at: Date.now(), body: new Uint8Array(body) }); await this.store.put('letters', l); return true; }); }
  taken(id) { return this.turn(async () => this.store.put('letters', (await this.letters()).filter(x => x.id !== id))); }
  /** The computer sends its whole list; a phone only adds. */
  async ring(text, all) { let l; try { l = clean(JSON.parse(text)); } catch { return false; } return this.turn(async () => { if (!all) l = [...(await this.store.get('rings') || []), ...l]; l.sort((a, b) => a.at - b.at); await this.store.put('rings', l.slice(0, RINGS)); return true; }); }
  async next() { const l = await this.store.get('rings') || []; return l.length ? l[0].at : null; }
  /** What is due goes out, unless the computer is there and says that it is taking care of it. */
  async due(here) { const now = Date.now(), go = await this.turn(async () => { const l = await this.store.get('rings') || [], g = l.filter(x => x.at <= now); if (g.length) await this.store.put('rings', l.filter(x => x.at > now)); return g; }); if (!go.length || await here()) return; await Promise.all(go.filter(x => now - x.at < LATE).map(async x => { try { await this.tells(x); } catch { } })); }
  async empty() { return !(await this.store.get('pass')); }
}
