'use strict';
// The screen of the computer, live and in the hand. The other side is src/Remote.cs. It keeps up to three requests waiting, and each one comes back with the newest picture:
// there is no queue to fall behind. The mouse is drawn here, at once; the computer only hears where it went.
globalThis.Tela = (() => {
  // ---- where things are. v: fx and fy, the pixel of the computer in the middle of the view; k, how much it is enlarged; rot, 0 or 90; w and h, the monitor; vw and vh, the view
  const turn = (v, x, y) => v.rot ? [y, -x] : [x, y];
  const toDesk = (v, x, y) => { const [a, b] = turn(v, (x - v.vw / 2) / v.k, (y - v.vh / 2) / v.k); return [v.fx + a, v.fy + b]; };
  const toView = (v, x, y) => { const a = x - v.fx, b = y - v.fy; return [v.vw / 2 + (v.rot ? -b : a) * v.k, v.vh / 2 + (v.rot ? a : b) * v.k]; };
  const matrix = v => v.rot ? [0, v.k, -v.k, 0, v.vw / 2 + v.k * v.fy, v.vh / 2 - v.k * v.fx] : [v.k, 0, 0, v.k, v.vw / 2 - v.k * v.fx, v.vh / 2 - v.k * v.fy];
  const whole = v => v.rot ? Math.min(v.vw / v.h, v.vh / v.w) : Math.min(v.vw / v.w, v.vh / v.h);
  const keep = (n, lo, hi) => Math.max(lo, Math.min(hi, n));
  /** Never smaller than the whole screen, and never past its edges. */
  const settle = v => { const least = whole(v); v.k = keep(v.k, least, Math.max(3, least * 8)); const hx = (v.rot ? v.vh : v.vw) / 2 / v.k, hy = (v.rot ? v.vw : v.vh) / 2 / v.k; v.fx = v.w <= 2 * hx ? v.w / 2 : keep(v.fx, hx, v.w - hx); v.fy = v.h <= 2 * hy ? v.h / 2 : keep(v.fy, hy, v.h - hy); return v; };
  const slide = (v, dx, dy) => { const [a, b] = turn(v, dx / v.k, dy / v.k); v.fx -= a; v.fy -= b; return settle(v); };
  /** What was under the fingers stays under them. */
  const zoom = (v, by, x, y) => { const [a, b] = toDesk(v, x, y); v.k *= by; const least = whole(v); v.k = keep(v.k, least, Math.max(3, least * 8)); const [c, d] = turn(v, (x - v.vw / 2) / v.k, (y - v.vh / 2) / v.k); v.fx = a - c; v.fy = b - d; return settle(v); };
  /** Brings the mouse back into the view when it is close to leaving it. */
  const follow = (v, x, y) => { const [a, b] = toView(v, x, y), mx = v.vw * .14, my = v.vh * .14; return slide(v, a < mx ? mx - a : a > v.vw - mx ? v.vw - mx - a : 0, b < my ? my - b : b > v.vh - my ? v.vh - my - b : 0); };

  /** Fingers become intentions. Time comes from outside, so that it can be tested without waiting. */
  class Fingers {
    constructor(say) { this.say = say; this.on = new Map(); this.mode = ''; this.last = null; }
    two() { const [a, b] = [...this.on.values()]; return { d: Math.hypot(a.x - b.x, a.y - b.y), x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 }; }
    down(id, x, y, t) {
      this.on.set(id, { x, y }); if (this.on.size === 1) { this.mode = 'one'; this.at = { x, y, t }; this.moved = this.held = this.drag = false; this.again = !!this.last && t - this.last.t < 300 && Math.hypot(x - this.last.x, y - this.last.y) < 40; }
      else if (this.on.size === 2 && this.mode === 'one' && !this.drag && !this.held) { this.mode = 'two'; this.kind = ''; this.from = this.was = this.two(); this.at.t = t; } else if (!this.drag) this.mode = 'rest';
    }
    move(id, x, y, t) {
      const p = this.on.get(id); if (!p) return; const dx = x - p.x, dy = y - p.y;
      if (this.mode === 'one') { if (this.held && !this.drag) return; if (!this.moved) { if (Math.hypot(x - this.at.x, y - this.at.y) < 8) return; this.moved = true; if (this.again && !this.drag) { this.drag = true; this.say('grab', this.at.x, this.at.y); } } p.x = x; p.y = y; this.say('slide', x, y, dx, dy); return; }
      p.x = x; p.y = y; if (this.mode !== 'two') return; const n = this.two(); if (!this.kind) { if (Math.abs(n.d - this.from.d) > 26) this.kind = 'zoom'; else if (Math.hypot(n.x - this.from.x, n.y - this.from.y) > 10) this.kind = 'scroll'; else return; this.was = n; return; }
      if (this.kind === 'zoom') this.say('zoom', n.x, n.y, n.x - this.was.x, n.y - this.was.y, n.d / Math.max(1, this.was.d)); else this.say('scroll', n.x, n.y, n.x - this.was.x, n.y - this.was.y); this.was = n;
    }
    up(id, t, lost) {
      if (!this.on.delete(id)) return; const a = this.at; if (this.mode === 'one') { if (this.drag) this.say('drop'); else if (!this.moved && !this.held && !lost) { const at = this.again ? this.last : a; this.say('tap', at.x, at.y); this.last = { x: at.x, y: at.y, t }; } if (this.moved || this.held || lost) this.last = null; } else if (this.mode === 'two' && !this.kind && !lost && t - a.t < 350) { this.say('second', this.from.x, this.from.y); this.last = null; }
      this.mode = this.on.size ? 'rest' : '';
    }
    /** A finger that stays still: the other button, or, right after a tap, taking hold of something. */
    tick(t) { if (this.mode !== 'one' || this.moved || this.held || t - this.at.t < 450) return; this.held = true; if (this.again) { this.drag = this.moved = true; this.say('grab', this.at.x, this.at.y); } else this.say('hold', this.at.x, this.at.y); }
  }

  /** What changed in the field, as the keyboard of the phone rewrites whole words: how many letters go away and what comes in their place. */
  const typed = (was, now) => { const a = [...was], b = [...now]; let i = 0; while (i < a.length && i < b.length && a[i] === b[i]) i++; return { back: a.length - i, text: b.slice(i).join('') }; };
  /** Moves that did not leave yet become one, and so do turns of the wheel. */
  const join = (list, a) => { const l = list[list.length - 1]; if (l && a[0] === 'm' && l[0] === 'm') { l[1] = a[1]; l[2] = a[2]; } else if (l && a[0] === 'w' && l[0] === 'w') { l[1] += a[1]; l[2] += a[2]; } else if (l && a[0] === 't' && l[0] === 't' && l[1].length + a[1].length <= 400) l[1] += a[1]; else list.push(a); return list; };
  /** The 28 bytes in front and the pieces after them. null when it is not whole. */
  const parse = b => { const v = new DataView(b), n = b.byteLength; if (n < 28 || v.getUint8(0) !== 1) return null; const f = { yields: !!(v.getUint8(1) & 1), dark: !!(v.getUint8(1) & 2), k: v.getInt32(4, true), n: v.getInt32(8, true), w: v.getUint16(12, true), h: v.getUint16(14, true), x: v.getInt16(16, true), y: v.getInt16(18, true), delay: v.getUint16(20, true), level: v.getUint8(22), ahead: v.getUint8(23), kind: v.getUint8(24), monitors: v.getUint8(25), parts: [] }; let at = 28; for (let i = v.getUint16(2, true); i > 0; i--) { if (at + 12 > n) return null; const p = { x: v.getUint16(at, true), y: v.getUint16(at + 2, true), w: v.getUint16(at + 4, true), h: v.getUint16(at + 6, true) }, size = v.getInt32(at + 8, true); at += 12; if (size < 0 || at + size > n) return null; p.data = new Uint8Array(b, at, size); at += size; f.parts.push(p); } return f; };
  /** Answers overtake each other; pictures are painted in the order they were taken. */
  class Order { constructor() { this.clear(1); } clear(k) { this.k = k; this.next = 1; this.wait = new Map(); } add(f) { if (f.k !== this.k || f.n < this.next) return []; this.wait.set(f.n, f); const out = []; while (this.wait.has(this.next)) { out.push(this.wait.get(this.next)); this.wait.delete(this.next++); } return out; } }

  // ---- the page
  const CSS = `#tl{position:fixed;inset:0;z-index:10;background:#000;color:#F5F5F7;color-scheme:dark;overflow:hidden;touch-action:none;-webkit-user-select:none;user-select:none;-webkit-touch-callout:none;--key:#FFD500;--on:#17181B;--card:#1D1E22;--fill:#34363D;--soft:#B4B5BF}
#tl canvas{position:absolute;left:0;top:0;transform-origin:0 0;will-change:transform}#tlpad{position:absolute;inset:0;touch-action:none}
#tlmouse{position:absolute;left:0;top:0;width:26px;height:26px;transform-origin:0 0;pointer-events:none;fill:#fff;stroke:#000;stroke-width:1.6;stroke-linejoin:round}
#tl button{color:inherit;font-weight:650;touch-action:manipulation}#tl button:focus-visible{outline:2px solid var(--key);outline-offset:2px}
.tlbar{position:absolute;left:0;right:0;transition:transform .22s cubic-bezier(.2,.8,.2,1),opacity .16s,visibility .22s}#tl.bare .tlbar{opacity:0;visibility:hidden;pointer-events:none}
#tltop{top:0;display:flex;align-items:center;gap:12px;padding:calc(10px + env(safe-area-inset-top)) calc(12px + env(safe-area-inset-right)) 0 calc(12px + env(safe-area-inset-left));pointer-events:none}#tl.bare #tltop{transform:translateY(-100%)}
#tlsay{background:var(--card);border-radius:20px;padding:9px 16px;min-width:0}#tlsay b{font-size:21px;font-weight:750;letter-spacing:-.02em;font-variant-numeric:tabular-nums;display:block;line-height:1.1}#tlsay span{font-size:13px;color:var(--soft);display:block;white-space:nowrap}
#tlend{margin-left:auto;pointer-events:auto;height:46px;padding:0 18px;border-radius:23px;background:var(--card)}
#tllow{bottom:0;display:grid;gap:8px;padding:0 calc(10px + env(safe-area-inset-right)) calc(10px + env(safe-area-inset-bottom)) calc(10px + env(safe-area-inset-left))}#tl.bare #tllow{transform:translateY(100%)}#tl.typing #tllow{padding-bottom:8px}
.tlrow{display:flex;gap:6px;overflow-x:auto;scrollbar-width:none;border-radius:20px;touch-action:pan-x}.tlrow::-webkit-scrollbar{display:none}
.tlkey{flex:none;min-width:46px;height:44px;padding:0 13px;border-radius:15px;background:var(--card);font-size:15px}.tlkey[aria-pressed=true]{background:var(--key);color:var(--on)}.tlkey svg{width:20px;height:20px;display:block}
#tltools{display:grid;grid-auto-flow:column;grid-auto-columns:1fr;gap:6px;margin-right:62px}#tl.typing #tltools{display:none}
.tltool{min-width:0;height:62px;border-radius:20px;background:var(--card);display:grid;justify-items:center;align-content:center;gap:3px;font-size:12px}.tltool i{width:30px;height:30px;border-radius:50%;display:grid;place-items:center;background:var(--key);color:var(--on)}.tltool svg{width:18px;height:18px}.tltool span{max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;padding:0 2px}.tltool[aria-pressed=true]{background:#5B4B10}
#tl #tlgo{position:absolute;right:calc(10px + env(safe-area-inset-right));bottom:calc(14px + env(safe-area-inset-bottom));width:54px;height:54px;border-radius:50%;background:var(--key);color:var(--on);display:grid;place-items:center;transition:opacity .2s}#tlgo svg{transition:transform .2s}#tl.bare #tlgo{opacity:.6}#tl.bare #tlgo svg{transform:rotate(180deg)}#tl.typing #tlgo{bottom:62px}#tl.busy #tlgo{display:none}
#tlnote{position:absolute;left:50%;top:calc(78px + env(safe-area-inset-top));transform:translateX(-50%);max-width:calc(100% - 32px);padding:11px 18px;border-radius:18px;background:#F5F5F7;color:#17181B;font-size:15px;font-weight:600;text-align:center;pointer-events:none}
#tlfull{position:absolute;inset:0;display:grid;place-items:center;padding:24px;background:#0B0C0E;text-align:center}#tlfull>div{display:grid;justify-items:center;gap:12px;max-width:340px}#tlfull i{width:72px;height:72px;border-radius:50%;background:var(--key);color:var(--on);display:grid;place-items:center}#tlfull i svg{width:34px;height:34px}#tlfull h2{font-size:25px;line-height:1.15;font-weight:750;letter-spacing:-.02em}#tlfull p{color:var(--soft);line-height:1.45}#tlfull div div{display:flex;gap:8px;margin-top:8px}
.tlbig{min-height:50px;padding:0 24px;border-radius:25px;background:var(--fill)}.tlbig.main{background:var(--key);color:var(--on)}
#tlmore{position:absolute;left:0;right:0;bottom:0;max-height:78%;overflow-y:auto;overscroll-behavior:contain;touch-action:pan-y;background:var(--card);border-radius:28px 28px 0 0;padding:20px 16px calc(18px + env(safe-area-inset-bottom))}#tlmore h2{font-size:20px;font-weight:700;margin:0 4px 12px}#tlmore h2+div{margin-bottom:22px}
.tlgrid{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:8px}.tlgrid button{min-height:56px;padding:8px 14px;border-radius:18px;background:var(--fill);text-align:left;line-height:1.2}.tlgrid small{display:block;font-size:13px;font-weight:500;color:#C9CAD2;margin-top:2px}
#tltext{position:absolute;left:0;bottom:0;width:100%;height:1px;opacity:0;border:0;padding:0;resize:none;font-size:16px;pointer-events:none}
@media(orientation:landscape) and (max-height:500px){.tltool{height:46px;grid-auto-flow:column;justify-content:center;align-items:center;gap:7px}.tltool i{width:26px;height:26px}#tlsay span{display:none}}
@media(prefers-reduced-motion:reduce){.tlbar,#tlgo svg{transition:none}}`;
  const PIC = { keys: 'M3 7h18v10H3zM6.500 10.500h.01M10 10.500h.01M14 10.500h.01M17.500 10.500h.01M8 14h8', pad: 'M4 5h16v14H4zM4 14.500h16M12 14.500V19', hand: 'M9 11V5.500a1.500 1.500 0 0 1 3 0V11m0-1.500a1.500 1.500 0 0 1 3 0V11m0-.5a1.500 1.500 0 0 1 3 0V15a6 6 0 0 1-6 6h-.5a6 6 0 0 1-4.700-2.300L4.500 15a1.500 1.500 0 0 1 2.300-1.900L9 15', turn: 'M20 12a8 8 0 1 1-2.500-5.800M20 4v4h-4', hold: 'M12 3v4M12 17v4M3 12h4M17 12h4M9 12a3 3 0 1 0 6 0 3 3 0 0 0-6 0', more: 'M6 12h.01M12 12h.01M18 12h.01', fold: 'm6 9.500 6 6 6-6', screen: 'M4 5h16v11H4zM9 20h6M12 16v4', off: 'M7 7l10 10M17 7 7 17', left: 'M19 12H5m6-6-6 6 6 6', right: 'M5 12h14m-6-6 6 6-6 6', up: 'M12 19V5m-6 6 6-6 6 6', down: 'M12 5v14m-6-6 6 6 6-6' };
  const store = (k, v) => { try { if (v === undefined) return localStorage[k]; localStorage[k] = v; } catch (e) { } };
  let root = null, S = null;
  const post = (what, body) => send('/api/live/' + what, body || {});
  const button = (cls, name, does) => { const b = el('button', cls); b.type = 'button'; b.onclick = does; if (name) b.setAttribute('aria-label', name); return b; };

  function build() {
    if (!document.getElementById('tlcss')) { const s = el('style'); s.id = 'tlcss'; s.textContent = CSS; document.head.append(s); }
    root = el('div'); root.id = 'tl'; root.setAttribute('role', 'dialog'); root.setAttribute('aria-modal', 'true'); root.setAttribute('aria-label', L('Tela ao vivo'));
    const c = el('canvas'), pad = el('div'), mouse = icon('M4 2.500v17l4.500-4 2.800 6 2.700-1.200-2.800-5.900h6z'), text = el('textarea'); pad.id = 'tlpad'; mouse.id = 'tlmouse'; mouse.style.display = 'none'; text.id = 'tltext'; text.setAttribute('aria-label', L('Escrever no computador')); for (const [k, v] of [['autocapitalize', 'off'], ['autocorrect', 'off'], ['autocomplete', 'off'], ['spellcheck', 'false'], ['tabindex', '-1']]) text.setAttribute(k, v);
    const top = el('div', 'tlbar'), says = el('div'), end = button('', '', () => close(true)); top.id = 'tltop'; says.id = 'tlsay'; says.append(el('b', '', '–'), el('span', '', L('ida e volta'))); end.id = 'tlend'; end.textContent = L('Encerrar'); top.append(says, end);
    const low = el('div', 'tlbar'), keys = el('div', 'tlrow'), tools = el('div'); low.id = 'tllow'; tools.id = 'tltools'; low.append(keys, tools);
    const go = button('', L('Mostrar ou esconder os controles'), () => bare(!root.classList.contains('bare'))); go.id = 'tlgo'; go.append(icon(PIC.fold)); const note = el('p'); note.id = 'tlnote'; note.hidden = true; note.setAttribute('role', 'status'); const full = el('div'); full.id = 'tlfull'; const more = el('div'); more.id = 'tlmore'; more.hidden = true;
    root.append(c, mouse, text, pad, top, low, go, note, more, full); document.body.append(root); Object.assign(S, { c, g: c.getContext('2d', { alpha: false }), pad, mouse, text, says, keys, tools, note, full, more }); keyRow(); toolRow(); hands(); writing(); size(); if (window.visualViewport) { visualViewport.addEventListener('resize', size); visualViewport.addEventListener('scroll', size); } addEventListener('resize', size);
  }
  function size() { if (!S) return; const v = window.visualViewport; root.style.height = (v ? v.height : innerHeight) + 'px'; root.style.bottom = 'auto'; root.style.transform = v && v.offsetTop ? 'translateY(' + v.offsetTop + 'px)' : ''; const at = whole(S.v), fit = S.v.k <= at * 1.01; S.v.vw = root.clientWidth; S.v.vh = root.clientHeight; if (fit) S.v.k = 0; settle(S.v); if (S.seen && !fit) follow(S.v, S.x, S.y); show(); }
  function show() { const v = S.v, [x, y] = toView(v, S.x, S.y); S.c.style.transform = 'matrix(' + matrix(v).join(',') + ')'; S.mouse.style.display = S.seen && S.x >= 0 ? '' : 'none'; S.mouse.style.transform = 'translate(' + x + 'px,' + y + 'px)' + (v.rot ? ' rotate(90deg)' : ''); }
  function bare(on) { if (!S) return; clearTimeout(S.hide); root.classList.toggle('bare', on); if (on) S.text.blur(); else S.more.hidden = true; }
  function say(t, ms = 2600) { if (!S) return; clearTimeout(S.quiet); S.note.textContent = t; S.note.hidden = false; S.quiet = setTimeout(() => { if (S) S.note.hidden = true; }, ms); }
  /** Something that takes the place of the picture: waiting for the yes, or why it ended. */
  function full(pic, title, text, ...buttons) { root.classList.add('busy'); S.full.hidden = false; const d = el('div'), i = el('i'), r = el('div'); i.append(icon(pic)); for (const [name, main, does] of buttons) { const b = button('tlbig' + (main ? ' main' : ''), '', does); b.textContent = name; r.append(b); } d.append(i, el('h2', '', title), el('p', '', text), r); S.full.replaceChildren(d); }

  // ---- getting in and out
  const WHY = { off: () => [L('Isso está desligado no computador'), L('Ligue em Ajustes, Conexões, Usar este computador pelo celular.')], no: () => [L('Não foi permitido'), L('Alguém recusou no computador, ou a sessão foi parada por lá. Espere um minuto para pedir de novo.')], stop: () => [L('Parado no computador'), L('Alguém tocou em Parar. Espere um minuto para pedir de novo.')], late: () => [L('Ninguém respondeu'), L('O pedido vale por 30 segundos. Alguém precisa tocar em Permitir na tela do computador.')], idle: () => [L('Encerrei por segurança'), L('Foram 10 minutos sem você tocar em nada.')], shut: () => [L('O computador está bloqueado'), L('Por segurança, a tela ao vivo não passa da tela de entrada do Windows.')], busy: () => [L('Outro celular está usando'), L('Só um celular por vez usa este computador.')], gone: () => [L('A sessão acabou'), L('O celular ficou um tempo sem falar com o computador.')], lost: () => [L('A conexão caiu'), L('Veja a internet deste celular e se o computador está ligado.')] };
  function over(why) { if (!S || S.done) return; S.done = true; halt(); S.more.hidden = true; const [a, b] = (WHY[why] || WHY.gone)(); full(PIC.screen, a, b, [L('Pedir de novo'), true, () => { close(false); open(); }], [L('Fechar'), false, () => close(false)]); }
  function halt() { S.live = false; clearInterval(S.beat); clearTimeout(S.hide); S.text.blur(); if (S.awake) S.awake.release().catch(() => { }); S.awake = null; }
  function close(tell) { if (!S) return; const s = S; if (tell && !s.done) post('end', { key: s.key }).catch(() => { }); s.done = true; halt(); if (window.visualViewport) { visualViewport.removeEventListener('resize', size); visualViewport.removeEventListener('scroll', size); } removeEventListener('resize', size); clearTimeout(s.quiet); root.remove(); root = S = null; }
  async function open() {
    if (S) return; const mode = store('telaModo') === 'toque' ? 'touch' : 'pad'; S = { v: { fx: 960, fy: 540, k: 0, rot: 0, w: 1920, h: 1080, vw: 1, vh: 1 }, x: -1, y: -1, seen: false, mode, mods: 0, out: [], sent: 0, flying: 0, pulls: 0, ahead: 2, k: 1, painted: 0, order: new Order(), chain: Promise.resolve(), monitor: 0, monitors: 1, bad: 0, mine: 0, wheel: [0, 0], fresh: true }; build(); const s = S;
    full(PIC.screen, L('Confirme no computador'), L('Toque em Permitir na tela dele. Este celular só vê alguma coisa depois disso.'), [L('Cancelar'), false, () => close(true)]);
    try { for (let r = await (await post('ask')).json(); S === s && !s.done; r = await (await post('how')).json()) { if (r.state === 'on') { s.key = r.key; begin(); return; } if (r.state !== 'asking') { over(r.why || 'gone'); return; } await new Promise(g => setTimeout(g, 600)); } } catch (e) { if (S === s) e.message === 'pair' ? close(false) : over('lost'); }
  }
  function begin() { root.classList.remove('busy'); S.full.hidden = true; S.live = true; S.beat = setInterval(beat, 60); if (navigator.wakeLock) navigator.wakeLock.request('screen').then(w => { if (S && S.live) S.awake = w; else w.release(); }).catch(() => { }); pull(); S.hide = setTimeout(() => bare(true), 5000); if (!store('telaVista')) { store('telaVista', '1'); say(S.mode === 'pad' ? L('Deslize para mover o mouse. Toque para clicar, segure para o outro botão.') : L('Toque onde quer clicar. Segure para o outro botão.'), 6000); } }

  // ---- the picture
  function pull() { while (S && S.live && !document.hidden && S.pulls < Math.min(3, S.ahead)) { S.pulls++; fetchOne(S, S.k); } }
  async function fetchOne(s, k) {
    let f = null, rest = 0; try { const r = await post('look', { key: s.key, k, a: s.painted, m: s.monitor }); if (S !== s) return; if (r.status === 200) { f = parse(await r.arrayBuffer()); if (!f) throw new Error('torn'); s.bad = 0; } else if (r.status === 429) rest = 150; else { over((await r.json()).why || 'gone'); return; } } catch (e) { if (S !== s) return; if (e.message === 'pair') { close(false); return; } if (k === s.k) { reset(); if (!s.bad) s.bad = Date.now(); else if (Date.now() - s.bad > 15000) { over('lost'); return; } } rest = 700; }
    if (f) { const list = s.order.add(f); if (list.length) await (s.chain = s.chain.then(() => paint(s, list)).catch(() => { if (S === s) reset(); })); } s.pulls--; if (rest) setTimeout(pull, rest); else pull();
  }
  /** Starts again from a whole picture. */
  function reset() { S.k++; S.painted = 0; S.order.clear(S.k); }
  async function paint(s, list) {
    for (const f of list) {
      const pics = await Promise.all(f.parts.map(p => createImageBitmap(new Blob([p.data], { type: 'image/jpeg' })))); if (S !== s || f.k !== s.k) return; if (f.w && (s.c.width !== f.w || s.c.height !== f.h || s.fresh)) { s.c.width = f.w; s.c.height = f.h; s.fresh = false; Object.assign(s.v, { w: f.w, h: f.h, fx: f.w / 2, fy: f.h / 2, k: 0 }); settle(s.v); } f.parts.forEach((p, i) => { s.g.drawImage(pics[i], p.x, p.y, p.w, p.h); pics[i].close(); });
      if (f.yields || Date.now() - s.mine > 500) { s.x = f.x; s.y = f.y; s.seen = f.x >= 0; } if (f.dark !== !!s.dark) { s.dark = f.dark; if (f.dark) say(L('O Windows está pedindo uma confirmação. Ela só pode ser respondida no computador.'), 6000); } s.painted = f.n; s.ahead = f.ahead; if (f.delay) s.says.firstChild.textContent = f.delay + ' ms'; if (f.monitors !== s.monitors) { s.monitors = f.monitors; toolRow(); } show();
    }
  }
  document.addEventListener('visibilitychange', () => { if (S && S.live && !document.hidden) { reset(); pull(); } });

  // ---- the mouse and the keys
  const NO = { yield: () => L('Quem está no computador está usando o mouse. Espere um instante.'), secret: () => L('Campo de senha: escreva no próprio computador.'), dark: () => L('O Windows está pedindo uma confirmação. Ela só pode ser respondida no computador.') };
  function put(...a) { if (!S || !S.live) return; join(S.out, a); flush(); }
  async function flush() {
    const s = S; if (!s || !s.live || s.flying > 1 || !s.out.length) return; s.flying++; try { const r = await post('touch', { key: s.key, n: s.sent++, do: s.out.splice(0, 60) }); if (S !== s) return; const o = await r.json(); if (r.status === 409) { over(o.why || 'gone'); return; } if (o.no) { if (o.no === 'yield') s.mine = 0; const t = o.say || NO[o.no] && NO[o.no](); if (t) say(t); } } catch (e) { if (S === s) { s.out.length = 0; s.held = false; toolRow(); } } finally { s.flying--; if (S === s) flush(); }
  }
  function beat() { S.fingers.tick(performance.now()); if ((S.held || S.grab) && Date.now() - S.mine > 1000) { S.mine = Date.now(); put('m', Math.round(S.x), Math.round(S.y)); } }
  function to(x, y) { S.x = keep(x, 0, S.v.w - 1); S.y = keep(y, 0, S.v.h - 1); S.seen = true; S.mine = Date.now(); put('m', Math.round(S.x), Math.round(S.y)); show(); }
  const press = b => { S.mine = Date.now(); if (S.x < 0) to(S.v.w / 2, S.v.h / 2); put('d', b); put('u', b); };
  const buzz = () => { if (navigator.vibrate) navigator.vibrate(12); };
  function meant(what, x, y, dx, dy, by) {
    const touch = S.mode === 'touch', v = S.v; if (what === 'tap' || what === 'hold' || what === 'second') { if (touch) to(...toDesk(v, x, y)); press(what === 'tap' ? 0 : 1); if (what !== 'tap') buzz(); return; }
    if (what === 'grab') { if (touch) to(...toDesk(v, x, y)); S.grab = true; put('d', 0); buzz(); return; } if (what === 'drop') { S.grab = false; if (!S.held) put('u', 0); return; } if (what === 'zoom') { zoom(v, by, x, y); slide(v, dx, dy); show(); return; }
    if (what === 'scroll') { const [a, b] = turn(v, dx, dy); S.wheel[0] -= b * 3; S.wheel[1] -= a * 3; const d = Math.trunc(S.wheel[0]), r = Math.trunc(S.wheel[1]); S.wheel[0] -= d; S.wheel[1] -= r; if (d || r) put('w', d, r); return; }
    if (touch) { if (S.grab || S.held) to(...toDesk(v, x, y)); else { slide(v, dx, dy); show(); } return; } const t = performance.now(), fast = Math.hypot(dx, dy) / Math.max(4, t - (S.slid || 0)), [a, b] = turn(v, dx, dy), g = Math.min(3, 1 + fast * 1.1) / Math.max(v.k, .45); S.slid = t; if (S.x < 0) { S.x = v.w / 2; S.y = v.h / 2; } to(S.x + a * g, S.y + b * g); follow(v, S.x, S.y); show();
  }
  function hands() {
    const f = S.fingers = new Fingers(meant), p = S.pad, at = e => { const r = root.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; }; p.onpointerdown = e => { e.preventDefault(); if (!S.live) return; try { p.setPointerCapture(e.pointerId); } catch (x) { } if (!S.more.hidden) { S.more.hidden = true; return; } clearTimeout(S.hide); if (!root.classList.contains('typing') && !root.classList.contains('bare')) S.hide = setTimeout(() => bare(true), 2500); f.down(e.pointerId, ...at(e), performance.now()); };
    p.onpointermove = e => { if (S.live) f.move(e.pointerId, ...at(e), performance.now()); }; p.onpointerup = e => f.up(e.pointerId, performance.now()); p.onpointercancel = e => f.up(e.pointerId, performance.now(), true); p.oncontextmenu = e => e.preventDefault(); p.onwheel = e => { e.preventDefault(); if (S.live) put('w', Math.round(e.deltaY), Math.round(e.deltaX)); };
  }
  const MODS = [['Ctrl', 1], ['Alt', 2], ['Shift', 4], ['Win', 8]];
  const strike = (k, w = 0) => { put('k', k, w | S.mods); if (S.mods) { S.mods = 0; keyRow(); } };
  function keyRow() {
    const all = [['Esc', 'esc'], ['Tab', 'tab'], ...MODS, [PIC.left, 'left', L('Esquerda')], [PIC.up, 'up', L('Cima')], [PIC.down, 'down', L('Baixo')], [PIC.right, 'right', L('Direita')], ['Enter', 'enter'], ['Del', 'del'], ['Home', 'home'], ['End', 'end'], ['PgUp', 'pgup'], ['PgDn', 'pgdn'], ['F2', 'f2'], ['F5', 'f5'], ['F11', 'f11'], ['Print', 'print']], at = S.keys.scrollLeft; S.keys.replaceChildren(...all.map(([name, k, label]) => { const mod = typeof k === 'number', b = button('tlkey', label, () => { if (!mod) return strike(k); if (k === 8 && S.mods === 8) { S.mods = 0; put('k', 'win', 0); } else S.mods ^= k; keyRow(); }); if (mod) b.setAttribute('aria-pressed', !!(S.mods & k)); b.append(label ? icon(name) : name); b.onpointerdown = e => e.preventDefault(); return b; })); S.keys.scrollLeft = at; // the keyboard of the phone stays open while these are touched
  }
  function toolRow() {
    const t = (pic, name, on, does) => { const b = button('tltool', '', does), i = el('i'); i.append(icon(pic)); b.append(i, el('span', '', name)); if (on !== null) b.setAttribute('aria-pressed', !!on); return b; }, all = [t(PIC.keys, L('Teclado'), null, () => { S.text.focus({ preventScroll: true }); }), t(S.mode === 'pad' ? PIC.pad : PIC.hand, S.mode === 'pad' ? 'Trackpad' : L('Toque'), null, () => { S.mode = S.mode === 'pad' ? 'touch' : 'pad'; store('telaModo', S.mode === 'pad' ? 'pad' : 'toque'); toolRow(); say(S.mode === 'pad' ? L('Deslize para mover o mouse. Toque para clicar, segure para o outro botão.') : L('Toque onde quer clicar. Segure para o outro botão.')); }), t(PIC.hold, L('Segurar'), S.held, () => { S.held = !S.held; if (S.x < 0) to(S.v.w / 2, S.v.h / 2); S.mine = Date.now(); put(S.held ? 'd' : 'u', 0); toolRow(); if (S.held) say(L('Botão do mouse apertado. Mova para arrastar e toque de novo para soltar.')); }), t(PIC.turn, L('Girar'), S.v.rot, () => { S.v.rot = S.v.rot ? 0 : 90; S.v.k = 0; settle(S.v); show(); toolRow(); })];
    if (S.monitors > 1) all.push(t(PIC.screen, L('Tela ') + (S.monitor + 1), null, () => { S.monitor = (S.monitor + 1) % S.monitors; S.fresh = true; S.mine = 0; reset(); toolRow(); pull(); })); all.push(t(PIC.more, L('Mais'), null, more)); S.tools.replaceChildren(...all);
  }
  function more() {
    const grid = rows => { const d = el('div', 'tlgrid'); for (const [name, under, does] of rows) { const b = button('', '', () => { S.more.hidden = true; does(); }); b.append(name); if (under) b.append(el('small', '', under)); d.append(b); } return d; }, k = (name, under, key, w) => [name, under, () => put('k', key, w)];
    S.more.replaceChildren(el('h2', '', L('Atalhos')), grid([k(L('Copiar'), 'Ctrl C', 'c', 1), k(L('Colar'), 'Ctrl V', 'v', 1), k(L('Desfazer'), 'Ctrl Z', 'z', 1), k(L('Selecionar tudo'), 'Ctrl A', 'a', 1), k(L('Menu Iniciar'), 'Win', 'win', 0), k(L('Trocar de janela'), 'Alt Tab', 'tab', 2), k(L('Todas as janelas'), 'Win Tab', 'tab', 8), k(L('Área de trabalho'), 'Win D', 'd', 8), k(L('Arquivos'), 'Win E', 'e', 8), k(L('Fechar janela'), 'Alt F4', 'f4', 2), k(L('Gerenciador de tarefas'), 'Ctrl Shift Esc', 'esc', 5), [L('Ver a tela inteira'), '', () => { S.v.k = 0; settle(S.v); show(); }]]),
      el('h2', '', L('Texto copiado e segurança')), grid([[L('Trazer do computador'), L('O texto copiado lá'), bring_], [L('Levar para o computador'), L('O texto copiado aqui'), take], [L('Bloquear o computador'), L('E encerrar a tela ao vivo'), async () => { const s = S; try { await post('lock', { key: s.key }); } catch (e) { } if (S === s) over('shut'); }]])); S.more.hidden = false; S.more.scrollTop = 0;
  }
  // The two clipboards only meet when a button is touched.
  async function bring_() { try { const r = await post('clip', { key: S.key }), o = await r.json(); if (!r.ok || !o.text) { say(L('Não há texto copiado no computador.')); return; } try { await navigator.clipboard.writeText(o.text); say(L('Copiado para este celular.')); } catch (e) { S.more.replaceChildren(el('h2', '', L('Copiado no computador')), (() => { const d = el('div', 'tlgrid'), b = button('', '', () => navigator.clipboard.writeText(o.text).then(() => { S.more.hidden = true; say(L('Copiado para este celular.')); }).catch(() => say(L('O celular não deixou copiar.')))); b.append(L('Copiar'), el('small', '', o.text.slice(0, 120))); d.append(b); return d; })()); S.more.hidden = false; } } catch (e) { say(L('Não consegui falar com o computador.')); } }
  async function take() { let t; try { t = await navigator.clipboard.readText(); } catch (e) { say(L('O celular não deixou ler o texto copiado. Abra o teclado e cole por ele.')); return; } if (!t) { say(L('Não há texto copiado neste celular.')); return; } try { const r = await post('clip', { key: S.key, text: t.slice(0, 20000) }); say(r.ok ? L('Pronto. Use Colar no computador.') : L('O computador não aceitou esse texto.')); } catch (e) { say(L('Não consegui falar com o computador.')); } }
  /** The field nobody sees: the phone writes in it with its own keyboard, accents and suggestions included, and what changes goes to the computer. */
  function writing() {
    const t = S.text, blank = ' '.repeat(8); let was = blank; const clean = () => { t.value = was = blank; t.setSelectionRange(8, 8); }; t.onfocus = () => { clean(); root.classList.add('typing'); clearTimeout(S.hide); root.classList.remove('bare'); }; t.onblur = () => { if (root) root.classList.remove('typing'); };
    t.oninput = e => { const d = typed(was, t.value); was = t.value; for (let i = 0; i < Math.min(d.back, 60); i++) put('k', 'back', 0); if (d.text) { const c = d.text.toLowerCase(); if (S.mods && /^[a-z0-9]$/.test(c)) strike(c); else for (let i = 0; i < d.text.length; i += 400) put('t', d.text.slice(i, i + 400)); } if (!e.isComposing && (was.length < 5 || was.length > 160 || /\n/.test(d.text))) clean(); };
    t.onkeydown = e => { const k = { Escape: 'esc', Tab: 'tab', ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: 'up', ArrowDown: 'down', Delete: 'del', Home: 'home', End: 'end', PageUp: 'pgup', PageDown: 'pgdn' }[e.key]; if (k) { e.preventDefault(); e.stopPropagation(); strike(k); } };
  }
  function tile() { const b = el('button', 'tile wide on'), w = el('span'); w.append(el('b', '', L('Usar o computador daqui')), el('em', '', L('Tela ao vivo, mouse e teclado'))); b.append(icon(PIC.pad), w); b.onclick = open; return b; }
  return { tile, open, toDesk, toView, matrix, settle, slide, zoom, follow, whole, Fingers, typed, join, parse, Order };
})();
