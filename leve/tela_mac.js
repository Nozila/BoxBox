// Lê a janela de um programa do macOS e aperta o que o Box Box escolheu, pela acessibilidade do sistema (System Events).
// Chamado por maos.py:  osascript -l JavaScript tela_mac.js '{"op":"look","app":"Notes"}'
// O valor de um campo de senha nunca é pedido ao sistema.
const KINDS = { AXButton: 'botão', AXPopUpButton: 'botão', AXMenuButton: 'botão', AXTextField: 'campo', AXTextArea: 'campo', AXComboBox: 'campo', AXStaticText: 'texto', AXHeading: 'texto', AXLink: 'link', AXCheckBox: 'caixa', AXRadioButton: 'caixa', AXMenuItem: 'menu', AXImage: 'imagem', AXSlider: 'controle' };
const quiet = (f, none) => { try { const v = f(); return v === undefined || v === null ? none : v; } catch (e) { return none; } };

function spotOf(role, sub, name, about, el) {
  let kind = KINDS[role]; if (!kind) return null; if (sub === 'AXTabButton') kind = 'aba';
  const secret = sub === 'AXSecureTextField', value = !secret && (kind === 'campo' || kind === 'texto' || kind === 'caixa') ? quiet(() => el.value(), '') : '';
  const said = String(name || about || (kind === 'texto' ? value : '') || (kind === 'campo' ? quiet(() => el.attributes.byName('AXPlaceholderValue').value(), '') : ''));
  return { kind, name: said, value: kind === 'texto' ? '' : String(value).slice(0, 2000), secret };
}

function look(se, name, most, ms) {
  const p = se.processes.byName(name), out = { app: name, title: '', address: '', spots: [], whole: true }, end = Date.now() + ms;
  const wins = quiet(() => p.windows(), []);
  if (wins.length) {
    const w = p.windows[0]; out.title = String(quiet(() => w.name(), ''));
    const go = [[w, ['w'], 0]];
    while (go.length) {
      if (out.spots.length >= most || Date.now() > end) { out.whole = false; break; }
      const [box, path, deep] = go.shift(), kids = box.uiElements, roles = quiet(() => kids.role(), []); if (!roles.length) continue;
      const subs = quiet(() => kids.subrole(), []), names = quiet(() => kids.name(), []), abouts = quiet(() => kids.description(), []), on = quiet(() => kids.enabled(), []), inner = [];
      roles.forEach((role, i) => {
        const el = kids[i], at = path.concat(i);
        if (role === 'AXWebArea' && !out.address) out.address = String(quiet(() => el.attributes.byName('AXURL').value(), ''));
        const s = spotOf(role, subs[i], names[i], abouts[i], el); if (s) out.spots.push(Object.assign(s, { path: at, off: on[i] === false }));
        if (deep < 24 && !(s && s.kind !== 'link' && s.kind !== 'caixa')) inner.push([el, at, deep + 1]);
      });
      go.unshift(...inner);       // inside first, so that the order is the one of the window
    }
  }
  quiet(() => p.menuBars[0].menuBarItems.name(), []).forEach((title, i) => {      // 0 is the system's own menu, with shut down and log out
    if (!i || Date.now() > end) return; const items = p.menuBars[0].menuBarItems[i].menus[0].menuItems, on = quiet(() => items.enabled(), []);
    quiet(() => items.name(), []).forEach((n, k) => { if (n && on[k] !== false) out.spots.push({ kind: 'menu', name: title + ' > ' + n, value: '', secret: false, off: false, path: ['m', i, k] }); });
  });
  return out;
}

function reach(p, path) {
  if (path[0] === 'm') return p.menuBars[0].menuBarItems[path[1]].menus[0].menuItems[path[2]];
  let el = p.windows[0]; for (const i of path.slice(1)) el = el.uiElements[i]; return el;
}

// Only touches what is still the same item that was read.
function act(se, o) {
  const p = se.processes.byName(o.app), el = reach(p, o.path), role = quiet(() => el.role(), ''), sub = quiet(() => el.subrole(), '');
  const now = o.path[0] === 'm' ? { kind: 'menu', name: quiet(() => p.menuBars[0].menuBarItems[o.path[1]].name(), '') + ' > ' + quiet(() => el.name(), '') } : spotOf(role, sub, quiet(() => el.name(), ''), quiet(() => el.description(), ''), el);
  if (!now || now.kind !== o.kind || now.name !== o.name || String(quiet(() => p.windows[0].name(), '')) !== o.title) return { error: 'moved' };
  if (now.secret) return { error: 'secret' };
  if (o.op === 'write') { quiet(() => { el.focused = true; }); el.value = o.text; return { value: String(quiet(() => el.value(), '')) }; }
  const wanted = o.op === 'enter' ? ['AXConfirm'] : ['AXPress', 'AXPick', 'AXOpen'], can = quiet(() => el.actions.name(), []), which = wanted.find(a => can.includes(a));
  if (!which) return { error: 'mute' };
  el.actions.byName(which).perform(); return { done: which };
}

function answer(se, o) {
  try {
    if (!se.uiElementsEnabled()) return { error: 'assistive' };
    if (o.op === 'apps') return { apps: se.processes.whose({ backgroundOnly: false }).name() };
    if (o.op === 'look') return look(se, o.app, o.most || 260, 9000);
    return act(se, o);
  } catch (e) {
    const n = e.errorNumber, s = String(e.message || e);
    return { error: n === -1743 || /not authori[sz]ed/i.test(s) ? 'automation' : n === -25211 || /assistive/i.test(s) ? 'assistive' : 'system', text: s.slice(0, 200) };
  }
}

function run(argv) { return JSON.stringify(answer(Application('System Events'), JSON.parse(argv[0]))); }
