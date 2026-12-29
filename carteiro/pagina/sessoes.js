'use strict';
// The conversations that Claude, Codex and Antigravity keep on the computer, in one place. Asked only while this page is open, and everything arrives already without what looks like a key or a password.
const STATE = { work: 'Trabalhando', wait: 'Esperando você', done: 'Terminou', bad: 'Parou com erro', '': 'Sem sinal' }, CODE = 'm8.500 8-4.500 4 4.500 4M15.500 8l4.500 4-4.500 4M13.500 5.500l-3 13';
let seats = null, seat = null, seatOf = null, seatBad = '', seatTick = 0, seatDraft = '', seatBusy = false, seatNew = false;
/** Looks again in four seconds, and only if the page is still the one on the screen. */
function seatLook() { clearTimeout(seatTick); seatTick = 0; if (page !== 'sessions' || document.hidden || off || !$('pair').hidden) return; seatTick = setTimeout(seatAsk, 4000); }
async function seatAsk() {
  clearTimeout(seatTick); seatTick = -1; const id = seatOf; try {
    const r = await send(id ? '/api/session?id=' + id + (seat && seat.id === id ? '&m=' + seat.mark : '') : '/api/sessions'); if (seatOf !== id) return; if (id && (r.status === 403 || r.status === 404)) { seatOf = seat = null; seatAsk(); return; } if (!r.ok) throw new Error(r.status);
    const j = await r.json(); if (!id) seats = j; else if (!j.same) seat = j; seatBad = '';
  } catch (e) { if (e.message === 'pair') { seatTick = 0; return; } if (seatOf !== id) return; seatBad = e.message; } if (state && page === 'sessions') sessions(); seatLook();
}
function seatOpen(id) { seatOf = id; seat = null; seatDraft = ''; seatNew = true; $('sessions').scrollTop = 0; sessions(); seatAsk(); }
const seatState = s => el('span', 'seatis' + (s === 'wait' ? ' wait' : ''), L(STATE[s] || STATE['']));
function seatRow(x) { const b = el('button', 'item seat'), w = el('span', '', x.title), u = el('small'); u.append(seatState(x.state), [x.folder, day(x.at)].filter(Boolean).join(', ')); w.append(u); b.append(w, icon(DRAW.go)); b.lastChild.setAttribute('class', 'go'); b.onclick = () => seatOpen(x.id); return b; }
function seatTool(t) {
  const h = el('div', 'seathead'), n = t.list.filter(x => x.state === 'work' || x.state === 'wait').length, c = el('i'); c.append(icon(CODE)); h.append(c, el('h2', '', t.name)); if (t.list.length) { const k = el('p', 'sub'); k.append(el('b', '', n || t.list.length), n ? L(' em andamento') : t.list.length === 1 ? L(' conversa') : L(' conversas')); h.append(k); }
  return card(h, t.list.length ? list(t.list.map(seatRow)) : el('p', 'sub', t.state === 'missing' ? L('Não encontrei conversas dele neste computador. Se estiver instalado, elas aparecem depois da primeira.') : t.state === 'new' ? L('Há conversas aqui, mas em um formato que ainda não sei ler.') : L('Nenhuma conversa nos últimos 7 dias.')));
}
function sessions() {
  if (!seatTick) seatAsk();
  const to = $('sessions'), low = to.scrollHeight - to.scrollTop - to.clientHeight < 60 && to.scrollTop > 0; if (seatOf) { page_('sessions', ['one', seatOf, seat, seatBad, seatBusy], seatOne); if (seat && (seatNew || low)) { seatNew = false; to.scrollTop = to.scrollHeight; } return; }
  page_('sessions', ['all', seats, seatBad], () => {
    if (!seats) return seatBad ? [lead(L('Não consegui ler as sessões'), L('Continuo tentando sozinho.'))] : wait_(); if (!seats.on) return [lead(L('As sessões de IA estão desligadas'), L('Ligue no computador, em Ajustes, Conexões: Ver as sessões de IA pelo painel. Aqui aparecem as conversas do Claude, do Codex e do Antigravity, com o estado de cada uma e as últimas mensagens.'))];
    return seats.tools.slice().sort((a, b) => !!b.list.length - !!a.list.length).map(seatTool).concat(el('p', 'sub note', L('Sem sinal: o arquivo da conversa não diz se ela terminou. Um pedido de permissão pode aparecer como Trabalhando.')));
  });
}
function seatOne() {
  const back = el('button', 'act', L('Todas as sessões')); back.onclick = () => { seatOf = seat = null; $('sessions').scrollTop = 0; sessions(); seatAsk(); }; const top = el('div', 'row seatback'); top.append(back); if (!seat) return [top, ...(seatBad ? [el('p', 'sub note', L('Não consegui ler esta conversa. Continuo tentando sozinho.'))] : wait_())];
  const u = el('p', 'sub'), all = [top, card(el('h2', '', seat.title), u)]; u.append(seatState(seat.state), [seat.name, seat.folder, day(seat.at)].filter(Boolean).join(', ')); const box = el('div', 'seattalk'); let last = 0; for (const [mine, text, time] of seat.said) { const t = time ? new Date(time.replace(' ', 'T')).getTime() : last; if (t - last > 18e5) box.append(el('p', 'when', day(time))); last = t; box.append(el('p', 'line' + (mine ? ' mine' : ''), text)); } if (!seat.said.length) box.append(el('p', 'sub', L('Nenhuma mensagem para mostrar no fim desta conversa.'))); all.push(box);
  if (seat.note) all.push(card(head(L('A última mensagem não foi')), el('p', 'sub', seat.note))); if (seat.going) all.push(el('p', 'sub note', L('Mandei. A resposta aparece aqui quando chegar.'))); else if (seat.can) all.push(seatWrite()); else if (seat.why) all.push(el('p', 'sub note', seat.why)); return all;
}
function seatWrite() {
  const f = el('form', 'seatsay'), t = el('textarea'), b = el('button', 'act main', L('Mandar para o Claude')); t.rows = 3; t.maxLength = 4000; t.placeholder = L('Escreva a próxima mensagem desta conversa'); t.setAttribute('aria-label', t.placeholder); t.dataset.keep = '1'; t.value = seatDraft; t.oninput = () => { seatDraft = t.value; b.disabled = seatBusy || !t.value.trim(); }; b.disabled = seatBusy || !seatDraft.trim();
  f.onsubmit = async e => { e.preventDefault(); const text = t.value.trim(), id = seatOf; if (!text || seatBusy) return; seatBusy = true; b.disabled = true; try { const r = await send('/api/session', { id, text }), j = r.ok ? await r.json() : {}; if (j.ok) { seatDraft = ''; t.value = ''; } else toast(j.why || L('Isso não está disponível agora.')); } catch (x) { if (x.message !== 'pair') toast(L('Não consegui falar com o computador.')); } seatBusy = false; if (seatOf === id) seatAsk(); };
  f.append(t, b, el('p', 'sub', L('Ele trabalha sozinho no computador, recusa o que precisaria de um sim seu e gasta do seu plano.'))); return f;
}
document.addEventListener('visibilitychange', () => { if (!document.hidden && state && page === 'sessions') seatAsk(); });
