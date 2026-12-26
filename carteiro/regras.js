// What the relay needs to know, the same on Node and on Cloudflare. It delivers packets between a computer and its phones and has no key to open any of them.
export const MOST = 80 * 1024;   // bytes in one message; Box Box sends up to 33 KB
export const PHONES = 8;         // phones at the same time for each computer
export const AWAY = 4404;        // the computer is not here
const enc = new TextEncoder();
export const long = s => Uint8Array.from(atob(String(s).replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0));
export const short = b => btoa(String.fromCharCode(...b)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
/** /pc/<box> is the computer, /cel/<box> is a phone. */
export function place(path) { const m = path.match(/\/(pc|cel)\/([\w-]{22})$/); return m && { who: m[1], box: m[2] }; }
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
