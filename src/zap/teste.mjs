// The bridge against a library of make-believe: nobody is called and nothing leaves this computer.
import assert from 'node:assert/strict';
import { EventEmitter } from 'node:events';
import { mkdtemp, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { randomBytes } from 'node:crypto';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { PassThrough } from 'node:stream';
import { OURS, account, bridge, drawer, letter } from './ponte.mjs';

const BufferJSON = { replacer: (k, v) => v?.type === 'Buffer' && Array.isArray(v.data) ? { type: 'Buffer', data: Buffer.from(v.data).toString('base64') } : v, reviver: (k, v) => v?.type === 'Buffer' ? Buffer.from(v.data, 'base64') : v };
let socks = []; const lib = {
  BufferJSON, initAuthCreds: () => ({ noise: randomBytes(32) }), proto: { Message: { AppStateSyncKeyData: { fromObject: x => x } } }, normalizeMessageContent: c => c?.ephemeralMessage?.message || c || undefined, makeCacheableSignalKeyStore: k => k,
  fetchLatestWaWebVersion: async () => ({ isLatest: true, version: [2, 3000, 9] }), downloadMediaMessage: async m => (async function* () { yield Buffer.from('um '); yield Buffer.from('dois'); })(),
  makeWASocket: cfg => { const s = { cfg, ev: new EventEmitter(), sent: [], typing: 0, sendMessage: async (to, what, how) => { if (s.stuck) return new Promise(() => { }); if (s.refuse) throw new Error('no'); s.sent.push({ to, what, how }); }, sendPresenceUpdate: async () => { s.typing++; }, logout: async () => { s.gone = true; }, end() { s.ended = true; s.ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: { output: { statusCode: 428 } } } }); } }; socks.push(s); return s; },
};
const nap = ms => new Promise(r => setTimeout(r, ms * 12)), key = randomBytes(32), dir = await mkdtemp(join(tmpdir(), 'ponte-'));
async function start() { socks = []; const input = new PassThrough(), output = new PassThrough(), got = []; let code = null, rest = ''; output.on('data', d => { rest += d; const l = rest.split('\n'); rest = l.pop(); got.push(...l.map(x => JSON.parse(x))); }); input.write(JSON.stringify({ key: key.toString('base64'), dir }) + '\n'); bridge({ lib, input, output, exit: c => { code ??= c; }, wait: () => nap(5) }); for (let i = 0; i < 100 && !socks.length; i++) await nap(5); return { got, tell: o => input.write(JSON.stringify(o) + '\n'), end: () => input.end(), code: () => code, last: k => got.filter(x => k in x).pop()?.[k] }; }
const mine = '5511999990000@s.whatsapp.net', lid = '777@lid', msg = (id, text, extra = {}) => ({ key: { fromMe: true, remoteJid: mine, id }, messageTimestamp: 1800000000, message: { conversation: text }, ...extra });
try {
  // the drawer
  const d = await drawer(join(dir, 'g'), key, BufferJSON); await d.write('conta', { a: Buffer.from('segredo') }); await d.write('conta', { a: Buffer.from('segredo2') }); assert.equal((await d.read('conta')).a.toString(), 'segredo2');
  for (const f of await readdir(join(dir, 'g'))) { assert.ok(!f.includes('conta')); assert.ok(!(await readFile(join(dir, 'g', f))).includes('segredo')); }
  const f = (await readdir(join(dir, 'g'))).find(x => !x.includes('.')); await writeFile(join(dir, 'g', f), 'torto'); assert.equal((await d.read('conta')).a.toString(), 'segredo'); assert.equal(await (await drawer(join(dir, 'g'), randomBytes(32), BufferJSON)).read('conta'), null);
  const a = await account(d, lib); await a.keys.set({ session: { x: Buffer.from('1'), y: Buffer.from('2') } }); await a.keys.set({ session: { x: null } }); assert.deepEqual(Object.keys(await a.keys.get('session', ['x', 'y', 'z'])), ['y']);
  // what is for Box Box
  const me = [mine, lid]; assert.equal(letter(msg('1', 'oi'), me, lib).text, 'oi'); assert.equal(letter(msg('1', 'oi', { key: { fromMe: true, remoteJid: lid, id: '1' } }), me, lib).text, 'oi');
  assert.equal(letter(msg('1', 'oi', { key: { fromMe: true, remoteJid: '5511888880000@s.whatsapp.net', id: '1' } }), me, lib), null); assert.equal(letter(msg('1', 'oi', { key: { fromMe: false, remoteJid: mine, id: '1' } }), me, lib), null); assert.equal(letter(msg('1', 'oi', { key: { fromMe: true, remoteJid: '123@g.us', id: '1' } }), me, lib), null);
  assert.equal(letter(msg(OURS + 'AA', 'eu mesmo'), me, lib), null); assert.equal(letter(msg('1', '', { message: { reactionMessage: {} } }), me, lib), null); assert.equal(letter(msg('1', '', { message: { extendedTextMessage: { text: 'veio de outro', contextInfo: { isForwarded: true } } } }), me, lib).passed, true);
  const doc = msg('D', '', { message: { ephemeralMessage: { message: { documentMessage: { fileName: '..\\..\\nota.pdf', mimetype: 'application/pdf', fileLength: 5, caption: 'resume' } } } } }); assert.deepEqual(letter(doc, me, lib).file.size, 5); assert.ok(!letter(doc, me, lib).file.name.includes('/')); assert.equal(letter(doc, me, lib).text, 'resume');
  // the whole way
  let b = await start(), s = socks[0]; assert.equal(s.cfg.markOnlineOnConnect, false); assert.equal(s.cfg.emitOwnEvents, false); assert.equal(s.cfg.shouldIgnoreJid('qualquer@g.us'), false); s.ev.emit('connection.update', { qr: 'QR1' }); await nap(10); assert.equal(b.last('qr'), 'QR1');
  s.ev.emit('creds.update', { me: { id: '5511999990000:7@s.whatsapp.net', lid: '777:7@lid', name: 'Ana' } }); s.ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: { output: { statusCode: 515 } } } }); await nap(20); assert.equal(socks.length, 2); s = socks[1]; assert.equal(s.cfg.shouldIgnoreJid('55118@s.whatsapp.net'), true); assert.equal(s.cfg.shouldIgnoreJid(mine), false); assert.equal(s.cfg.shouldIgnoreJid('777:3@lid'), false);
  b.tell({ do: 'say', n: 1, text: 'cedo' }); await nap(20); assert.deepEqual(b.got.pop(), { fail: 1, why: 'offline' }); s.ev.emit('connection.update', { connection: 'open' }); await nap(30); assert.deepEqual(b.last('open'), { to: mine, user: lid, who: 'Ana' });
  s.ev.emit('messages.upsert', { messages: [msg('A', 'oi'), msg('A', 'oi'), msg(OURS + '1', 'eco'), doc] }); await nap(40); assert.deepEqual(b.got.filter(x => x.msg).map(x => x.msg.id), ['A', 'D']); b.tell({ do: 'get', n: 2, id: 'D' }); await nap(20); assert.equal(Buffer.from(b.got.pop().data, 'base64').toString(), 'um dois'); b.tell({ do: 'get', n: 3, id: 'Z' }); await nap(20); assert.equal(b.got.pop().why, 'gone');
  await writeFile(join(dir, 'a.txt'), 'x'); b.tell({ do: 'say', n: 4, text: 'Olá' }); b.tell({ do: 'file', n: 5, path: join(dir, 'a.txt'), name: 'a.txt' }); b.tell({ do: 'typing' }); await nap(40); assert.equal(s.sent[0].to, mine); assert.ok(s.sent[0].how.messageId.startsWith(OURS)); assert.equal(s.sent[1].what.fileName, 'a.txt'); assert.equal(s.typing, 1); assert.deepEqual(b.got.filter(x => 'done' in x).map(x => x.done).slice(-2), [4, 5]);
  s.refuse = true; b.tell({ do: 'say', n: 6, text: 'x' }); await nap(20); assert.equal(b.got.pop().why, 'refused'); s.ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: { output: { statusCode: 428 } } } }); await nap(40); assert.equal(socks.length, 3); b.end(); await nap(40); assert.equal(b.code(), 0);
  // comes back knowing who it is, and does not repeat what it already saw
  b = await start(); s = socks[0]; assert.equal(s.cfg.auth.creds.me.name, 'Ana'); s.ev.emit('connection.update', { connection: 'open' }); s.ev.emit('messages.upsert', { messages: [msg('A', 'oi'), msg('B', 'nova')] }); await nap(40); assert.deepEqual(b.got.filter(x => x.msg).map(x => x.msg.id), ['B']);
  // the computer slept in the middle of a message: another line at once, the message is given back, and the old line does not bring a third one
  s.stuck = true; b.tell({ do: 'say', n: 7, text: 'presa' }); await nap(20); b.tell({ do: 'back' }); await nap(40); assert.equal(socks.length, 2); assert.ok(s.ended); assert.deepEqual(b.got.filter(x => x.fail === 7), [{ fail: 7, why: 'offline' }]); assert.equal(b.last('down'), undefined); s = socks[1]; s.ev.emit('connection.update', { connection: 'open' }); await nap(20); b.tell({ do: 'say', n: 8, text: 'solta' }); await nap(20); assert.equal(s.sent.length, 1); assert.equal(b.last('done'), 8);
  // forgetting leaves nothing here; the same when the phone sends it away
  b.tell({ do: 'out' }); await nap(80); assert.ok(s.gone); assert.equal(b.code(), 0); assert.equal((await readdir(dir)).filter(x => /^[0-9a-f]{40}/.test(x)).length, 0);
  b = await start(); s = socks[0]; assert.equal(s.cfg.auth.creds.me, undefined); s.ev.emit('creds.update', { me: { id: mine } }); s.ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: { output: { statusCode: 401 } } } }); await nap(60); assert.equal(b.last('out'), 401); assert.equal((await readdir(dir)).filter(x => /^[0-9a-f]{40}/.test(x)).length, 0);
  b = await start(); b.tell({ do: 'back' }); await nap(20); assert.equal(socks.length, 1); socks[0].ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: { output: { statusCode: 408 } } } }); await nap(40); assert.equal(b.last('late'), 1); b = await start(); socks[0].ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: { output: { statusCode: 405 } } } }); await nap(40); assert.deepEqual(socks[1].cfg.version, [2, 3000, 9]);
  console.log('Ponte do WhatsApp: tudo certo.');
} finally { await rm(dir, { recursive: true, force: true , maxRetries: 10, retryDelay: 200 }); }
process.exit(0);
