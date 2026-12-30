// A small window of Cocoa for the tests of the Mac: osascript -l JavaScript caderno.js <title> [senha | conversa]
function run(argv) {
  ObjC.import('Cocoa');
  var app = $.NSApplication.sharedApplication;
  app.setActivationPolicy(0);
  // With a title, a button to close and one to minimize.
  var w = $.NSWindow.alloc.initWithContentRectStyleMaskBackingDefer($.NSMakeRect(200, 200, 480, 320), 1 | 2 | 4, 2, false);
  w.title = $(argv[0]);
  w.releasedWhenClosed = false;
  var put = function (it, name, x, y, wide, high) {
    it.frame = $.NSMakeRect(x, y, wide, high);
    if (name) it.accessibilityLabel = $(name);
    w.contentView.addSubview(it);
    return it;
  };
  var says = function (text, x, y) { return put($.NSTextField.labelWithString($(text)), '', x, y, 300, 20); };
  var acts = {}, act = function (name, f) { acts[name] = { types: ['void', ['id']], implementation: f }; };
  var status = null, message = null, sent = null, send = null, back = null, moves = 0;
  act('girar:', function () { status.stringValue = $('Girou'); });
  act('enviar:', function () {
    sent.stringValue = message.stringValue;
    status.stringValue = $('Enviada agora');
    message.stringValue = $('');
    send.hidden = true;
    back.hidden = true;
  });
  ObjC.registerSubclass({ name: 'BoxBoxFaz', methods: acts });
  var hand = $.BoxBoxFaz.alloc.init;
  // A square that is taken to another one with the button down.
  ObjC.registerSubclass({ name: 'BoxBoxPega', superclass: 'NSTextField', methods: {
    'mouseDown:': { types: ['void', ['id']], implementation: function () { moves = 0; } },
    'mouseDragged:': { types: ['void', ['id']], implementation: function () { moves++; } },
    'mouseUp:': { types: ['void', ['id']], implementation: function (e) {
      var p = e.locationInWindow;
      status.stringValue = $(moves > 4 && p.x > 380 && p.x < 460 && p.y > 200 && p.y < 230 ? 'Guardou' : 'Soltou fora');
    } }
  } });
  // The menus at the top of the screen: the first one is of the system.
  var bar = $.NSMenu.alloc.init, menu = function (name, items) {
    var it = $.NSMenuItem.alloc.init, inside = $.NSMenu.alloc.initWithTitle($(name));
    items.forEach(function (i) {
      var one = $.NSMenuItem.alloc.initWithTitleActionKeyEquivalent($(i[0]), i[1], $(''));
      one.target = hand;
      inside.addItem(one);
    });
    it.submenu = inside;
    bar.addItem(it);
  };
  menu('Caderno', [['Sobre', 'girar:']]);
  menu('Opções', [['Girar', 'girar:']]);
  app.mainMenu = bar;
  if (argv[1] === 'conversa') {
    says('Ana', 20, 285);
    says('Oi, tudo bem?', 20, 255);
    says('Que horas você chega?', 20, 225);
    sent = says('', 20, 195);
    status = says('', 20, 165);
    message = put($.NSTextField.alloc.init, 'Mensagem', 20, 90, 300, 26);
    var press = function (name, action, x) {
      var b = put($.NSButton.alloc.init, '', x, 40, 120, 30);
      b.setButtonType(0);
      b.bezelStyle = 1;
      b.title = $(name);
      b.target = hand;
      b.action = action;
      return b;
    };
    send = press('Enviar', 'enviar:', 20);
    back = press('Voltar', 'girar:', 160);
    w.makeKeyAndOrderFront(null);
    app.activateIgnoringOtherApps(true);
    app.run;
    return;
  }
  status = says('Nada ainda', 20, 185);
  var square = function (it, name, x) {
    put(it, '', x, 206, 70, 20).stringValue = $(name);
    it.editable = false;
    it.selectable = false;
  };
  square($.BoxBoxPega.alloc.init, 'Peça', 260);
  square($.NSTextField.alloc.init, 'Caixa', 385);
  put($.NSTextField.alloc.init, 'Nome', 20, 260, 300, 26);
  var fix = put($.NSButton.alloc.init, '', 20, 210, 200, 26);
  fix.setButtonType(3);
  fix.title = $('Fixar');
  var red = put($.NSTextField.alloc.init, 'Quadro', 20, 20, 440, 160);
  red.editable = false;
  red.bordered = false;
  red.drawsBackground = true;
  red.backgroundColor = $.NSColor.colorWithSRGBRedGreenBlueAlpha(1, 0, 0, 1);
  red.stringValue = $('Vermelho');
  if (argv[1] === 'senha') put($.NSSecureTextField.alloc.init, 'Chave', 340, 260, 120, 26).stringValue = $('segredo-do-leo');
  w.makeKeyAndOrderFront(null);
  app.activateIgnoringOtherApps(true);
  app.run;
}
