// Um System Events de mentira, para conferir tela_mac.js sem janela nenhuma. teste_agente.py junta os dois e roda no osascript ou no Node.
let asked = 0;
function list(items) {
  const l = items.map(x => x); for (const k of ['role', 'subrole', 'name', 'description', 'enabled']) l[k] = () => items.map(x => k === 'enabled' ? x.on !== false : x['_' + k] === undefined ? null : x['_' + k]); return l;
}
function item(role, name, more) {
  const o = Object.assign({ _role: role, _name: name, _subrole: null, _description: null, kids: [], can: [], pressed: 0 }, more);
  o.role = () => o._role; o.subrole = () => o._subrole; o.name = () => o._name; o.description = () => o._description; o.uiElements = list(o.kids);
  Object.defineProperty(o, 'value', { get: () => () => { if (o._subrole === 'AXSecureTextField') asked++; return o._value === undefined ? null : o._value; }, set: v => { o._value = v; } });
  o.attributes = { byName: n => ({ value: () => (o.attr || {})[n] }) };
  o.actions = { name: () => o.can, byName: n => ({ perform: () => { o.pressed++; } }) }; return o;
}
const send = item('AXButton', 'Enviar', { can: ['AXPress'] }), field = item('AXTextArea', 'Texto', { _value: 'antes' }), secret = item('AXTextField', 'Senha', { _subrole: 'AXSecureTextField', _value: 'segredo-inventado' });
const page = item('AXWebArea', '', { attr: { AXURL: 'https://exemplo.com/x' }, kids: [item('AXLink', 'Ajuda'), item('AXStaticText', null, { _value: 'Oi, Ana' })] });
const win = item('AXWindow', 'Carta', { kids: [item('AXGroup', null, { kids: [send, field, secret] }), page, item('AXButton', 'Parado', { on: false }), item('AXImage', null)] });
const windows = () => [win]; windows[0] = win;
const save = item('AXMenuItem', 'Salvar'), bar = [item('AXMenuBarItem', 'Apple'), item('AXMenuBarItem', 'Arquivo')]; bar.forEach((b, i) => { b.menus = [{ menuItems: list(i ? [save, item('AXMenuItem', 'Fechar', { on: false })] : [item('AXMenuItem', 'Desligar…')]) }]; }); save.can = ['AXPress'];
const proc = { windows, menuBars: [{ menuBarItems: list(bar) }] };
const fake = { uiElementsEnabled: () => true, processes: { byName: () => proc, whose: () => ({ name: () => ['Notas', 'Finder'] }) } };
function run() {
  const out = {}, seen = answer(fake, { op: 'look', app: 'Notas' }), at = n => Object.assign({ app: 'Notas', title: 'Carta' }, seen.spots.find(s => s.name === n));
  out.seen = seen; out.apps = answer(fake, { op: 'apps' });
  out.click = answer(fake, Object.assign(at('Enviar'), { op: 'click' })); out.pressed = send.pressed;
  out.write = answer(fake, Object.assign(at('Texto'), { op: 'write', text: 'depois' }));
  out.secret = answer(fake, Object.assign(at('Senha'), { op: 'write', text: 'x' })); out.menu = answer(fake, Object.assign(at('Arquivo > Salvar'), { op: 'click' })); out.mute = answer(fake, Object.assign(at('Ajuda'), { op: 'click' }));
  out.moved = answer(fake, Object.assign(at('Enviar'), { op: 'click', title: 'Outra' })); out.pressedAfter = send.pressed; out.asked = asked;
  out.off = answer({ uiElementsEnabled: () => false }, { op: 'apps' }); out.denied = answer({ uiElementsEnabled: () => { const e = new Error('Not authorized to send Apple events to System Events.'); e.errorNumber = -1743; throw e; } }, { op: 'apps' });
  return JSON.stringify(out);
}
