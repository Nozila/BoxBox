'use strict';
const $ = id => document.getElementById(id), NS = 'http://www.w3.org/2000/svg';
// Everything that comes from the computer goes in as text, never as markup.
const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const icon = d => { const s = document.createElementNS(NS, 'svg'), p = document.createElementNS(NS, 'path'); s.setAttribute('viewBox', '0 0 24 24'); s.setAttribute('aria-hidden', 'true'); p.setAttribute('d', d); s.append(p); return s; };
const DRAW = { e945: 'M13 3 5 13.5h6L10.5 21 19 10h-6.500L13 3Z', e9ca: 'M12 12c0-5 1-8 4-8s3 5-4 8Zm0 0c5 0 8 1 8 4s-5 3-8-4Zm0 0c0 5-1 8-4 8s-3-5 4-8Zm0 0c-5 0-8-1-8-4s5-3 8 4Z', e7f4: 'M4 5h16v11H4zM9 20h6M7 8h4', e7c8: 'M12 21a7.5 7.5 0 1 0 0-15 7.5 7.5 0 0 0 0 15ZM12 13.500V9.500M10 3h4', e765: 'M3 7h18v10H3zM6.5 10.500h.01M10 10.500h.01M14 10.500h.01M17.5 10.500h.01M8 14h8', ea18: 'M12 3v18M4.2 7.500l15.6 9M19.8 7.500l-15.6 9', e83f: 'M3 8h15v8H3zM21 11v2M6 11v2M9 11v2', e90e: 'M3 5h18v14H3zM3 15h18M6 17h4', tick: 'M6 12.500l4 4 8-9' };
let page = 'talk', mark = '', state = null, timer = 0, sheet = null, seen = 0, first = true, wait = 1800, echo = null, drawn = '';
const past = { cpu: [], gpu: [] };

async function send(path, body) {
  const r = await fetch(path, body === undefined ? { cache: 'no-store' } : { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Box': '1' }, body: JSON.stringify(body) });
  if (r.status === 401) { pairing(); throw new Error('pair'); }
  return r;
}
const act = async (path, body) => { try { const r = await send(path, body); if (r.status === 409) toast('Isso não está disponível agora.'); } catch (e) { if (e.message !== 'pair') toast('Não consegui falar com o computador.'); } soon(); };
function soon() { clearTimeout(timer); timer = setTimeout(look, 120); }

async function look() {
  clearTimeout(timer); if (document.hidden || !$('pair').hidden) return;
  try {
    const r = await send('/api/state?t=' + mark); if (!r.ok) throw new Error(r.status); const s = await r.json(); state = s; wait = s.think || s.agent ? 900 : 1800;
    $('link').textContent = s.pc.game ? 'Jogando' : 'Ligado'; $('link').className = ''; $('app').hidden = false; $('talk').classList.remove('gone'); if (s.talk) talk(s.talk, s.mark); draw();
  } catch (e) { if (e.message === 'pair') return; $('app').hidden = false; $('link').textContent = 'Sem conexão'; $('link').className = 'off'; wait = Math.min(15000, wait * 1.6); if (first) offline(); }
  first = false; timer = setTimeout(look, wait);
}
function offline() { const d = el('div', 'away'), b = el('button', 'act main', 'Tentar agora'); d.append(icon('M5 5h14a1.5 1.5 0 0 1 1.5 1.5V16h-17V6.5A1.5 1.5 0 0 1 5 5ZM2 19h20M9.5 8.5l5 5M14.5 8.5l-5 5'), el('h2', '', 'Não encontrei o computador'), el('p', '', 'Veja se ele está ligado e se o Tailscale está conectado neste celular. Continuo tentando sozinho.'), b); b.onclick = () => { wait = 1800; first = true; look(); }; for (const p of ['lines', 'pc', 'day']) $(p).replaceChildren(p === 'lines' ? d : el('p', 'sub', 'Sem conexão com o computador.')); $('talk').classList.add('gone'); mark = drawn = dayKey = ''; }

// ---- conversation
const day = t => { const d = new Date(t.replace(' ', 'T')), n = new Date(), same = (a, b) => a.toDateString() === b.toDateString(), h = d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }); if (same(d, n)) return h; n.setDate(n.getDate() - 1); return (same(d, n) ? 'Ontem' : d.toLocaleDateString('pt-BR', { day: 'numeric', month: 'short' })) + ', ' + h; };
function talk(all, m) {
  const box = $('lines'), low = box.scrollHeight - box.scrollTop - box.clientHeight < 80 || !mark, had = mark ? seen : 1e9; mark = m; echo = null; box.replaceChildren(); let last = 0;
  if (!all.length) { const d = el('div', 'ideas'); d.append(el('p', '', 'Escreva como se falasse comigo no computador.')); for (const t of ['Como está o computador?', 'O que tenho para hoje?', 'Me lembra de beber água em 40 minutos', 'O que você sabe fazer?']) { const b = el('button', '', t); b.onclick = () => say(t); d.append(b); } box.append(d); }
  all.forEach((l, i) => { const t = new Date(l.time.replace(' ', 'T')).getTime(); if (t - last > 18e5) box.append(el('p', 'when', day(l.time))); last = t; const at = l.time + l.text; box.append(el('p', 'line' + (l.mine ? ' mine' : '') + (i >= all.length - 2 && had !== 1e9 && !known.has(at) ? ' new' : ''), l.text)); known.add(at); });
  seen = all.length; if (low) box.scrollTop = box.scrollHeight;
}
const known = new Set();
function say(t) { t = t.trim(); if (!t) return; const box = $('lines'); if (box.querySelector('.ideas')) box.replaceChildren(); echo = el('p', 'line mine new', t); box.append(echo); box.scrollTop = box.scrollHeight; $('text').value = ''; grow(); act('/api/say', { text: t }); }
function grow() { const t = $('text'); t.style.height = 'auto'; t.style.height = Math.min(132, t.scrollHeight + 2) + 'px'; $('say').querySelector('button').disabled = !t.value.trim(); }
function asking() {
  const s = state, a = s.agent, box = $('lines'), key = a ? 'a' + a.id + a.ask : s.wish ? 'w' + s.wish : ''; let dots = box.querySelector('.think'); if (s.think && !dots) { const low = box.scrollHeight - box.scrollTop - box.clientHeight < 80; dots = el('div', 'line think'); dots.append(el('i'), el('i'), el('i')); box.append(dots); if (low) box.scrollTop = box.scrollHeight; } else if (!s.think && dots) dots.remove();
  const to = $('ask'); if (to.dataset.key === key) return; to.dataset.key = key; to.hidden = !key; to.replaceChildren(); if (!key) return; const row = el('div', 'row'), put = (text, main, id) => { const b = el('button', 'act' + (main ? ' main' : ''), text); b.onclick = () => { to.hidden = true; id ? act('/api/answer', { id }) : act('/api/stop', {}); }; row.append(b); };
  if (a && !a.ask) { to.append(el('p', '', a.say || 'Trabalhando na tela…')); put('Parar', false, null); } else if (a) { to.append(el('p', '', a.say)); if (a.sure) { put('Fazer', true, 'tela|sim|' + a.id); put('Não', false, 'tela|nao|' + a.id); } else to.append(el('p', 'sub', 'Responda pela conversa.')); put('Parar', false, null); }
  else { put('Fazer', true, 'uso|pode fazer|' + s.wish); put('Sempre', false, 'uso|pode fazer sempre|' + s.wish); put('Não', false, 'uso|nao pode fazer|' + s.wish); to.append(el('p', '', 'Posso fazer o que está na última mensagem?')); } if (row.children.length) to.append(row); requestAnimationFrame(() => box.scrollTop = box.scrollHeight);
}

// ---- computer
function spark(v, color) { const s = document.createElementNS(NS, 'svg'), p = document.createElementNS(NS, 'path'), lo = Math.min(...v) - 2, hi = Math.max(...v) + 2; s.setAttribute('class', 'spark'); s.setAttribute('viewBox', '0 0 100 34'); s.setAttribute('preserveAspectRatio', 'none'); s.setAttribute('aria-hidden', 'true'); p.setAttribute('vector-effect', 'non-scaling-stroke'); p.setAttribute('d', v.map((y, i) => (i ? 'L' : 'M') + (i / (v.length - 1) * 100).toFixed(1) + ' ' + (32 - (y - lo) / (hi - lo) * 30).toFixed(1)).join('')); s.style.stroke = color; s.append(p); return s; }
function chip(name, p, use, temp, extra, color, hot) { const c = el('div', 'card'); c.append(el('p', 'sub', name)); const b = el('p', 'big', temp > 0 ? Math.round(temp) + '°' : use >= 0 ? Math.round(use) + '%' : 'Sem leitura'); if (temp > 0 && use >= 0) b.append(' ', el('small', '', Math.round(use) + '%')); c.append(b); if (p.length > 3) c.append(spark(p, hot ? 'var(--hot)' : color)); if (extra) c.append(el('p', 'sub', extra)); return c; }
function room(name, used, total) { const c = el('div', 'card'), n = x => x.toLocaleString('pt-BR', { maximumFractionDigits: 1 }); c.append(el('p', 'sub', name)); const b = el('p', 'big', n(used)); b.append(' ', el('small', '', 'de ' + n(total) + ' GB')); const t = el('div', 'bar'), i = el('i'); i.style.background = used / total > .9 ? 'var(--hot)' : 'var(--text)'; i.style.transform = 'scaleX(' + Math.min(1, used / total) + ')'; t.append(i); c.append(b, t); return c; }
function computer() {
  const s = state.pc, to = $('pc'), key = JSON.stringify([s, state.can]); if (key === drawn) return; drawn = key; const at = to.scrollTop, all = [];
  const top = el('div', 'card'); top.append(el('h2', '', s.game ? s.game + (s.part ? ', ' + s.part.toLowerCase() : '') : 'Nenhum jogo aberto')); if (s.game && s.fps > 0) { const f = el('div', 'fps'); f.append(el('b', '', Math.round(s.fps)), el('span', 'sub', 'FPS' + (s.low > 0 ? ', com quedas a ' + Math.round(s.low) : ''))); top.append(f); } top.append(el('p', 'sub', s.game ? s.headline + (s.played ? '. Aberto há ' + s.played : '') : s.idle)); all.push(top);
  const p = el('div', 'pair'); p.append(chip('Processador', past.cpu, s.cpuUse, s.cpuTemp, s.cpuWatts > 0 ? Math.round(s.cpuWatts) + ' W' : '', 'var(--cpu)', s.cpuHot), chip('Placa de vídeo', past.gpu, s.gpuUse, s.gpuTemp, s.gpuWatts > 0 ? Math.round(s.gpuWatts) + ' W' : '', 'var(--gpu)', s.gpuHot)); if (s.ramAll > 0) p.append(room('Memória', s.ram, s.ramAll)); if (s.videoAll > 0) p.append(room('Memória de vídeo', s.video, s.videoAll)); all.push(p);
  if (s.warns.length) { const w = el('div', 'card'); w.append(el('h2', '', s.warns.length === 1 ? 'Pede atenção' : s.warns.length + ' coisas pedem atenção')); for (const x of s.warns) { const d = el('div', 'warn'); d.append(el('b', '', x[0]), el('span', 'sub', x[1])); if (x[2]) d.append(el('span', '', x[2])); w.append(d); } all.push(w); }
  const t = el('div', 'tiles'); for (const x of s.tiles) { const b = el('button', 'tile' + (x.on ? ' on' : '')); b.disabled = !x.can; const w = el('span'); w.append(el('b', '', x.name), el('em', '', x.state)); b.append(icon(DRAW[x.glyph] || DRAW.e945), w); b.onclick = () => x.page ? open(x) : act('/api/press', { page: 'main', name: x.name }); t.append(b); }
  if (state.can.see) { const b = el('button', 'tile'), w = el('span'); w.append(el('b', '', 'Ver a tela'), el('em', '', 'Uma foto de agora')); b.append(icon(DRAW.e7f4), w); b.onclick = photo; t.append(b); } all.push(t); to.replaceChildren(...all); to.scrollTop = at;
}
function open(x) { sheet = x.page; $('sheetname').textContent = x.name; picks(); $('veil').hidden = $('sheet').hidden = false; }
function shut() { sheet = null; $('veil').hidden = $('sheet').hidden = true; }
function picks() { const l = state.pc.pages[sheet] || []; $('picks').replaceChildren(...l.map(o => { const b = el('button', 'pick' + (o[1] ? ' on' : '')); b.append(el('span', '', o[0]), icon(DRAW.tick)); b.setAttribute('aria-pressed', o[1]); b.onclick = () => { for (const y of l) y[1] = y === o; picks(); act('/api/press', { page: sheet, name: o[0] }); }; return b; })); }
async function photo() { const v = $('view'), i = v.querySelector('img'); try { const r = await send('/api/screen'); if (!r.ok) { toast(r.status === 423 ? 'O computador está bloqueado.' : 'Ver a tela está desligado nos Ajustes.'); return; } if (i.src) URL.revokeObjectURL(i.src); i.src = URL.createObjectURL(await r.blob()); v.hidden = false; } catch (e) { if (e.message !== 'pair') toast('Não consegui falar com o computador.'); } }

// ---- day
let dayKey = '';
function daily() {
  const d = state.day, key = JSON.stringify(d); if (key === dayKey) return; dayKey = key; const to = $('day'), at = to.scrollTop, all = [], put = (title, list, tick) => { if (!list.length) return; const c = el('div', 'card'), l = el('div', 'list'); c.append(el('h2', '', title)); for (const x of list) { const done = tick === 'shop' && x[1], r = el(tick ? 'button' : 'div', 'item' + (done ? ' done' : '')); if (tick) { r.append(icon(DRAW.tick)); r.setAttribute('aria-pressed', !!done); r.onclick = () => { r.classList.toggle('done'); act('/api/tick', { list: tick, name: x[0], done: r.classList.contains('done') }); }; } r.append(el('span', '', x[0])); if (typeof x[1] === 'string' && x[1]) r.append(el('em', '', x[1])); l.append(r); } c.append(l); all.push(c); };
  put('Compromissos', d.events); put('Lembretes', d.marks); put('Pendências', d.todo, 'todo'); put('Compras', d.shop, 'shop'); put('Ele faz sozinho', d.jobs);
  if (!all.length) { const c = el('div', 'card'); c.append(el('h2', '', 'Nada marcado'), el('p', 'sub', 'Peça pela conversa, do seu jeito. O que você marcar aparece aqui e no computador.')); const i = el('div', 'ideas'); i.style.marginTop = '14px'; for (const t of ['Me lembra de pagar a luz amanhã às 9h', 'Põe café e pão na lista', 'Todo dia às 8h me diz o tempo']) { const b = el('button', '', t); b.style.background = 'var(--fill)'; b.onclick = () => { go('talk'); $('text').value = t; grow(); $('text').focus(); }; i.append(b); } c.append(i); all.push(c); } to.replaceChildren(...all); to.scrollTop = at;
}

// ---- around
function draw() { const s = state.pc; for (const k of ['cpu', 'gpu']) if (s[k + 'Temp'] > 0) { past[k].push(s[k + 'Temp']); if (past[k].length > 60) past[k].shift(); } asking(); if (page === 'pc') computer(); if (page === 'day') { daily(); $('title').textContent = state.day.title; } if (sheet) picks(); for (const n of state.notes) if (+n[0] > told) { if (told >= 0) toast(n[1]); told = +n[0]; } if (told < 0) told = 0; }
let told = -1, gone = 0; function toast(t) { const o = $('toast'); o.textContent = t; o.hidden = false; clearTimeout(gone); gone = setTimeout(() => o.hidden = true, Math.min(9000, 2600 + t.length * 45)); }
function go(to) { page = to; for (const p of ['talk', 'pc', 'day']) $(p).hidden = p !== to; for (const b of document.querySelectorAll('nav button')) b.dataset.to === to ? b.setAttribute('aria-current', 'page') : b.removeAttribute('aria-current'); $('title').textContent = { talk: 'Conversa', pc: 'Computador', day: state ? state.day.title : 'Dia a dia' }[to]; if (state) draw(); try { sessionStorage.page = to; } catch (e) { } }
function pairing() {
  clearTimeout(timer); if (!$('pair').hidden) return; $('app').hidden = true; $('pair').hidden = false; const ios = /iPhone|iPad/.test(navigator.userAgent), alone = navigator.standalone || matchMedia('(display-mode: standalone)').matches; const m = location.hash.match(/c=([A-Z0-9]{8})/); if (m) $('code').value = m[1].slice(0, 4) + '-' + m[1].slice(4);
  if (ios && !alone) $('how').textContent = 'Para virar app: toque em Compartilhar, depois em Adicionar à Tela de Início, abra o ícone novo e digite o código. Ou entre por aqui mesmo.';
}
const device = () => { const u = navigator.userAgent, os = /iPhone/.test(u) ? 'iPhone' : /iPad/.test(u) ? 'iPad' : /Android/.test(u) ? 'Android' : /Windows/.test(u) ? 'Windows' : /Mac/.test(u) ? 'Mac' : 'Navegador', b = /Edg/.test(u) ? 'Edge' : /SamsungBrowser/.test(u) ? 'Samsung Internet' : /Firefox/.test(u) ? 'Firefox' : /Chrome/.test(u) ? 'Chrome' : /Safari/.test(u) ? 'Safari' : ''; return os + (b ? ', ' + b : ''); };
$('pair').querySelector('form').onsubmit = async e => { e.preventDefault(); const b = $('bad'), n = e.target.querySelector('button'); n.disabled = true; b.textContent = ''; try { const r = await fetch('/api/pair', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Box': '1' }, body: JSON.stringify({ code: $('code').value, who: device() }) }); if (r.ok) { history.replaceState(null, '', '/'); $('pair').hidden = true; first = true; mark = ''; look(); } else b.textContent = r.status === 429 ? 'Muitas tentativas. Espere 5 minutos.' : (await r.json()).old ? 'Esse código venceu. Crie outro no computador.' : 'Código errado. Confira no computador.'; } catch (x) { b.textContent = 'Não consegui falar com o computador.'; } n.disabled = false; };
$('code').oninput = e => { const v = e.target.value.toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 8); e.target.value = v.length > 4 ? v.slice(0, 4) + '-' + v.slice(4) : v; };
document.querySelector('nav').onclick = e => { const b = e.target.closest('button'); if (b) go(b.dataset.to); };
$('say').onsubmit = e => { e.preventDefault(); say($('text').value); }; $('text').oninput = grow; $('text').onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); say(e.target.value); } };
$('veil').onclick = shut; $('view').onclick = e => { const d = e.target.dataset.do; if (d === 'again') photo(); else if (d === 'close') $('view').hidden = true; }; addEventListener('keydown', e => { if (e.key === 'Escape') { shut(); $('view').hidden = true; } });
document.addEventListener('visibilitychange', () => { if (!document.hidden) { wait = 1800; look(); } }); addEventListener('hashchange', () => { if (!$('pair').hidden) { $('pair').hidden = true; pairing(); } });
let was = 'talk'; try { was = sessionStorage.page || 'talk'; } catch (e) { } go(['talk', 'pc', 'day'].includes(was) ? was : 'talk'); if ('serviceWorker' in navigator) navigator.serviceWorker.register('/sw.js').catch(() => { }); look();
