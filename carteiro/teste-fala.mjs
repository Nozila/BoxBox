// The voice of the phone page, without a microphone: where a sentence starts and ends, the file it becomes, and both languages.
import { readFileSync } from 'node:fs'; import vm from 'node:vm';
let bad = 0; const ok = (what, yes) => { if (!yes) { bad++; console.log('FALHA ' + what); } }, read = f => readFileSync(new URL('../src/painel/' + f, import.meta.url), 'utf8');
const box = vm.createContext({ window: {}, Float32Array, Uint8Array, DataView, ArrayBuffer, Math }); vm.runInContext(read('fala.js') + ';this.Ear = Ear; this.wav = wav;', box); const { Ear, wav } = box, rate = 48000, n = 4096;
const piece = loud => Float32Array.from({ length: n }, (_, i) => Math.sin(i / 20) * loud), run = (ear, list) => { const out = []; for (const [loud, seconds] of list) for (let t = 0; t < seconds; t += n / rate) { const s = ear.feed(piece(loud)); if (s) out.push(s.length / rate); } return out; };
let r = run(new Ear(rate), [[.001, 3]]); ok('silêncio não vira frase', r.length === 0);
r = run(new Ear(rate), [[.001, 1], [.2, 2], [.001, 2]]); ok('uma fala vira uma frase inteira: ' + r, r.length === 1 && r[0] > 2.5 && r[0] < 3.8);
r = run(new Ear(rate), [[.001, 1], [.2, 1], [.001, .5], [.2, 1], [.001, 2]]); ok('uma pausa curta não corta a frase: ' + r, r.length === 1 && r[0] > 3);
r = run(new Ear(rate), [[.001, 1], [.2, 1], [.001, 1.5], [.2, 1], [.001, 2]]); ok('uma pausa longa separa duas frases: ' + r, r.length === 2);
r = run(new Ear(rate), [[.001, 1], [.3, .09], [.001, 2]]); ok('um estalo não vira frase: ' + r, r.length === 0);
r = run(new Ear(rate), [[.012, 6], [.2, 1.5], [.012, 2]]); ok('com ventilador ligado, ainda acha a fala: ' + r, r.length >= 1 && r.at(-1) < 5);
r = run(new Ear(rate), [[.001, 1], [.2, 70]]); ok('fala sem fim é entregue em partes de até meio minuto: ' + r.map(x => x.toFixed(0)), r.length >= 2 && r.every(x => x < 31));
const w = wav(piece(.5), rate), v = new DataView(w.buffer); ok('o arquivo sai em 16 mil amostras', w.length === 44 + Math.floor(n / 3) * 2 && v.getUint32(24, true) === 16000 && v.getUint32(40, true) === w.length - 44); ok('e com o som dentro', Math.max(...Array.from({ length: 1000 }, (_, i) => v.getInt16(44 + i * 2, true))) > 10000);
// every text of the page has its English
const page = (language, kept) => { const c = vm.createContext({ navigator: { language }, localStorage: { lingua: kept }, document: { body: {}, documentElement: {}, createTreeWalker: () => ({ nextNode: () => null }) }, Object, JSON }); vm.runInContext(read('idioma.js') + ';this.EN = EN; this.L = L; this.tongue = tongue; this.LOC = LOC;', c); return c; }, en = page('en-GB'), pt = page('pt-BR');
ok('antes de conectar, vale a língua do celular', en.L('Enviar') === 'Send' && pt.L('Enviar') === 'Enviar' && page('en-US', 'pt').L('Enviar') === 'Enviar'); ok('o computador muda a língua', pt.tongue('en') && !pt.tongue('en') && !pt.tongue('xx') && pt.L('Enviar') === 'Send' && pt.LOC() === 'en-US');
const lack = new Set(); for (const f of ['app.js', 'fala.js', 'rosto.js', 'tela.js', 'sessoes.js']) for (const m of read(f).matchAll(/\bL\('((?:[^'\\]|\\.)*)'\)/g)) if (!Object.hasOwn(en.EN, m[1])) lack.add(m[1]);
for (const m of read('index.html').matchAll(/<(script|style|title)\b[\s\S]*?<\/\1>|(?:aria-label|placeholder)="([^"]+)"|(?<=>)([^<>]*\p{L}{3,}[^<>]*)(?=<)/gu)) { const t = (m[2] || m[3] || '').trim(); /* code and style are stepped over whole */ if (t && !/^(Box Box|[A-Z0-9-]+)$/.test(t) && !Object.hasOwn(en.EN, t)) lack.add(t); }
for (const f of ['app.js', 'tela.js']) for (const m of read(f).matchAll(/(?<!L\()'([^'\\]*[ãõçáéíóúâêô][^'\\]*)'/g)) if (!/know = /.test(read('app.js').split('\n').find(l => l.includes(m[0])))) lack.add(m[1]); for (const m of read('rede.js').matchAll(/fault\('\w+', '([^']+)'/g)) if (!Object.hasOwn(en.EN, m[1])) lack.add(m[1]); ok('todo texto tem inglês: ' + [...lack].join(' / '), lack.size === 0);
console.log(bad ? bad + ' falha(s)' : 'Voz e línguas do celular: tudo certo'); process.exit(bad ? 1 : 0);
