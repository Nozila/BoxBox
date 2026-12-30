// The bridge between Box Box and WhatsApp. Box Box starts it, talks to it by lines of JSON and it ends when Box Box does.
// It only opens connections from here to WhatsApp, and only looks at the conversation of the user with themselves.
import { createCipheriv, createDecipheriv, createHmac, randomBytes } from 'node:crypto';
import { mkdir, readFile, readdir, rename, rm, writeFile } from 'node:fs/promises';
import { basename, join } from 'node:path';
import { createInterface } from 'node:readline';
import { pathToFileURL } from 'node:url';

export const OURS = '3EB0B0B0B0B0'; // how the ids of what Box Box writes begin, so that neither this one nor another Box Box answers them
const MOST = 20 << 20;
const plain = jid => (jid || '').replace(/:\d+(?=@)/, '').replace(/_\d+(?=@)/, '');

/** Every piece of the session in its own file, ciphered with a key that only Box Box has. The name of the file says nothing. */
export async function drawer(folder, key, json) {
  await mkdir(folder, { recursive: true }); let last = Promise.resolve();
  const turn = f => { const p = last.then(f); last = p.catch(() => { }); return p; }, where = name => join(folder, createHmac('sha256', key).update(name).digest('hex').slice(0, 40));
  const open = b => { const d = createDecipheriv('aes-256-gcm', key, b.subarray(0, 12)); d.setAuthTag(b.subarray(12, 28)); return JSON.parse(Buffer.concat([d.update(b.subarray(28)), d.final()]).toString('utf8'), json.reviver); };
  const read = async name => { for (const end of ['', '.antes']) { let b; try { b = await readFile(where(name) + end); } catch (e) { if (e.code === 'ENOENT') continue; throw e; } try { return open(b); } catch { } } return null; };
  const write = async (name, value) => { const f = where(name), iv = randomBytes(12), c = createCipheriv('aes-256-gcm', key, iv), body = Buffer.concat([c.update(JSON.stringify(value, json.replacer), 'utf8'), c.final()]); await writeFile(f + '.novo', Buffer.concat([iv, c.getAuthTag(), body])); if (name === 'conta') await rename(f, f + '.antes').catch(() => { }); await rename(f + '.novo', f); };
  const drop = async name => { const f = where(name); await Promise.all(['', '.novo', '.antes'].map(e => rm(f + e, { force: true }))); };
  return { read: n => turn(() => read(n)), write: (n, v) => turn(() => write(n, v)), drop: n => turn(() => drop(n)), calm: () => last, empty: async () => { await last; for (const f of await readdir(folder, { withFileTypes: true })) if (f.isFile()) await rm(join(folder, f.name), { force: true }); } };
}
/** What the library asks to keep, on top of the drawer. */
export async function account(box, lib) {
  const creds = await box.read('conta') || lib.initAuthCreds();
  return {
    creds, save: () => box.write('conta', creds), keys: {
      get: async (type, ids) => { const r = {}; for (const id of ids) { let v = await box.read(type + '/' + id); if (v && type === 'app-state-sync-key') v = lib.proto.Message.AppStateSyncKeyData.fromObject(v); if (v != null) r[id] = v; } return r; },
      set: async data => { for (const type in data) for (const id in data[type]) { const v = data[type][id]; if (v) await box.write(type + '/' + id, v); else await box.drop(type + '/' + id); } },
    },
  };
}
/** What a message says, or null when there is nothing for Box Box in it. */
export function letter(m, me, lib) {
  const to = plain(m.key?.remoteJid); if (!m.key?.fromMe || !to || !me.includes(to) || String(m.key.id).startsWith(OURS)) return null;
  const c = lib.normalizeMessageContent(m.message); if (!c) return null; const at = Number(m.messageTimestamp || 0), kind = ['documentMessage', 'imageMessage', 'audioMessage'].find(k => c[k]), x = kind ? c[kind] : c.extendedTextMessage;
  const out = { id: m.key.id, at, text: c.conversation || c.extendedTextMessage?.text || x?.caption || '', passed: !!(x?.contextInfo?.isForwarded) };
  if (kind) out.file = { name: kind === 'imageMessage' ? 'Foto.jpg' : kind === 'audioMessage' ? 'Voz.ogg' : basename(x.fileName || 'arquivo'), kind: x.mimetype || '', size: Number(x.fileLength || 0) };
  return kind || out.text ? out : null;
}

export async function bridge({ lib, input, output, exit, wait = ms => new Promise(r => setTimeout(r, ms)) }) {
  const say = o => output.write(JSON.stringify(o) + '\n'), lines = createInterface({ input }), it = lines[Symbol.asyncIterator]();
  const first = JSON.parse((await it.next()).value), key = Buffer.from(first.key, 'base64'); if (key.length !== 32) throw new Error('key');
  const box = await drawer(first.dir, key, lib.BufferJSON), who = await account(box, lib), seen = new Set(await box.read('vistas') || []), kept = new Map(), quiet = { level: 'silent', child: () => quiet, trace() { }, debug() { }, info() { }, warn() { }, error() { }, fatal() { } };
  let sock = null, open = false, over = false, bad = 0, version, drop = () => { }, heard = () => { };
  const me = () => [plain(who.creds.me?.id), plain(who.creds.me?.lid)].filter(Boolean), home = () => plain(who.creds.me?.id);
  const leave = async code => { if (over) return; over = true; try { sock?.end?.(undefined); } catch { } await box.calm(); exit(code); };
  function connect() {
    if (over) return; open = false;
    const s = sock = lib.makeWASocket({ ...(version ? { version } : {}), auth: { creds: who.creds, keys: lib.makeCacheableSignalKeyStore(who.keys, quiet) }, logger: quiet, browser: ['Box Box', 'Desktop', '4'], markOnlineOnConnect: false, syncFullHistory: false, shouldSyncHistoryMessage: () => false, emitOwnEvents: false, generateHighQualityLinkPreview: false, shouldIgnoreJid: j => { const mine = me(); return mine.length > 0 && !mine.includes(plain(j)); } });
    s.ev.on('creds.update', c => { Object.assign(who.creds, c); who.save().catch(() => { }); });
    s.ev.on('connection.update', async u => {
      if (s !== sock || over) return; if (u.qr) say({ qr: u.qr });
      if (u.connection === 'open') { bad = 0; open = true; await who.save(); say({ open: { to: home(), user: plain(who.creds.me?.lid) || home(), who: who.creds.me?.name || '' } }); }
      if (u.connection !== 'close') return; open = false; drop(); const code = u.lastDisconnect?.error?.output?.statusCode;
      if (code === 401 || code === 403) { await box.empty(); say({ out: code }); return leave(0); }
      if (code === 440) { say({ down: 'replaced' }); return leave(0); }
      if (code === 515) return connect(); if (!who.creds.me && code === 408) { say({ late: 1 }); return leave(0); }
      if (code === 405 && !version) { const v = await lib.fetchLatestWaWebVersion(); if (v.isLatest) { version = v.version; return connect(); } }
      bad++; say({ down: String(code || '') }); await wait(Math.min(300, 2 ** Math.min(8, bad)) * 1000); if (s === sock) connect();
    });
    s.ev.on('messages.update', l => { for (const u of l) if (u.update?.status >= 2) heard(u.key?.id); }); // 2: WhatsApp itself says that it has it
    s.ev.on('messages.upsert', async ({ messages }) => {
      for (const m of messages) { const l = letter(m, me(), lib); if (!l || seen.has(l.id)) continue; seen.add(l.id); while (seen.size > 300) seen.delete(seen.values().next().value); if (l.file) { kept.set(l.id, m); while (kept.size > 20) kept.delete(kept.keys().next().value); } say({ msg: l }); await box.write('vistas', [...seen]); }
    });
  }
  // The computer slept: the line that looks open is dead, and what was being sent through it would wait for ever. Before the phone reads the code there is no line to change, only a code on the screen.
  function back() { if (over || !who.creds.me) return; const old = sock; bad = 0; connect(); try { old?.end?.(undefined); } catch { } drop(); }
  lines.on('line', l => { let o; try { o = JSON.parse(l); } catch { return; } if (o?.do === 'back') back(); }); // apart from the queue below, which may be standing still because of that very line
  // Once it was handed to the line and the line fell, nobody here knows whether it left. The same id sent again is said to show only once, but WhatsApp promises that nowhere, so Box Box is told the truth: in doubt.
  const sent = async (p, id, most) => { let clock; try { await Promise.race([p, new Promise((yes, no) => { drop = () => no(new Error('doubt')); heard = x => { if (x === id) yes(); }; clock = setTimeout(drop, most); })]); } finally { clearTimeout(clock); drop = heard = () => { }; } };
  async function act(o) {
    if (o.do === 'back') return;
    if (o.do === 'typing') { if (open) await sock.sendPresenceUpdate('composing', home()).catch(() => { }); return; }
    if (o.do === 'out') { try { if (open) await sock.logout(); } catch { } await wait(300); over = true; await box.empty(); return exit(0); }
    let line = null; try {
      if (!open) throw new Error('offline'); const id = OURS + randomBytes(5).toString('hex').toUpperCase();
      if (o.do === 'say') { line = sock; await sent(line.sendMessage(home(), { text: o.text }, { messageId: id }), id, 50000); }
      else if (o.do === 'file') { const b = o.data ? Buffer.from(o.data, 'base64') : await readFile(o.path); if (b.length > MOST) throw new Error('big'); if (!open) throw new Error('offline'); line = sock; await sent(line.sendMessage(home(), { document: b, fileName: o.name, mimetype: 'application/octet-stream' }, { messageId: id }), id, 110000); }
      else if (o.do === 'get') { const m = kept.get(o.id); if (!m) throw new Error('gone'); const parts = []; let n = 0; for await (const d of await lib.downloadMediaMessage(m, 'stream', {}, { logger: quiet, reuploadRequest: sock.updateMediaMessage })) { n += d.length; if (n > MOST) throw new Error('big'); parts.push(d); } return say({ done: o.n, data: Buffer.concat(parts).toString('base64') }); }
      say({ done: o.n });
    } catch (e) { say({ fail: o.n, why: ['offline', 'big', 'gone', 'doubt'].includes(e.message) ? e.message : line && (line !== sock || !open) ? 'doubt' : 'refused' }); }
  }
  connect(); for (; ;) { const l = await it.next(); if (l.done) break; let o; try { o = JSON.parse(l.value); } catch { continue; } if (o.do === 'say' || o.do === 'file') await act(o); else act(o); } await leave(0);
}
if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.on('unhandledRejection', () => { }); const lib = await import(process.argv[2] ? pathToFileURL(process.argv[2]).href : 'baileys');
  await bridge({ lib, input: process.stdin, output: process.stdout, exit: c => process.exit(c) });
}
