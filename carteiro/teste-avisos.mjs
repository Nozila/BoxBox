// A notice on the phone, without a phone: what a touch opens, with the page open and with it closed, and what a strange packet cannot do.
import { readFileSync } from 'node:fs'; import vm from 'node:vm';
let bad = 0; const ok = (what, yes) => { if (!yes) { bad++; console.log('FALHA ' + what); } }, on = {}, opened = [], told = [], shown = []; let list = [];
const page = (focused, refuses) => ({ focused, async focus() { if (refuses) throw new Error('no'); }, postMessage(m) { told.push(m); } });
const box = vm.createContext({ addEventListener: (k, f) => on[k] = f, location: new URL('https://exemplo.com/sw.js'), URL, Promise, Date, setTimeout, navigator: { language: 'pt-BR' }, registration: { showNotification: async (t, o) => { shown.push({ t, ...o }); } }, clients: { matchAll: async () => list, openWindow: async u => { opened.push(u); return page(true); } }, caches: {} });
vm.runInContext(readFileSync(new URL('../src/painel/sw.js', import.meta.url), 'utf8'), box);
const push = async o => { let w; on.push({ data: o === null ? null : { json: () => o }, waitUntil: p => w = p }); await w; return shown.at(-1); }, touch = async n => { opened.length = told.length = 0; let w, shut = false; on.notificationclick({ notification: { ...n, close() { shut = true; } }, waitUntil: p => w = p }); await w; ok('o aviso tocado some', shut); };

let n = await push({ t: 'Box Box', b: 'Meta cumprida.', p: 'tasks' }); ok('o aviso mostra o que veio', n.t === 'Box Box' && n.body === 'Meta cumprida.');
await touch(n); ok('fechado, abre direto na página do assunto', opened[0] === './#p=tasks' && told[0].page === 'tasks' && told[0].say === 'Meta cumprida.'); ok('o texto do aviso não entra no endereço', !opened[0].includes('Meta'));
list = [page(false), page(true)]; await touch(n); ok('aberto, usa a página que já está lá', !opened.length && told.length === 1 && told[0].page === 'tasks'); list = [page(false, true)]; await touch(n); ok('mesmo se o celular não deixar trazer a página para a frente', told[0].page === 'tasks'); list = [];
n = await push({ b: 'x' }); await touch(n); ok('computador de antes, sem página: abre como antes', opened[0] === './'); for (const p of ['//ruim.exemplo.com', '../x', 'a#b', 7, { a: 1 }, 'x'.repeat(40)]) { n = await push({ b: 'x', p }); await touch(n); ok('página estranha não vira endereço: ' + p, opened[0] === './'); }
n = await push(null); ok('pacote que não abre ainda avisa', n.body === 'Tem um aviso para você.');
console.log(bad ? bad + ' FALHA(S)' : 'Avisos do celular: tudo certo'); process.exit(bad ? 1 : 0);
