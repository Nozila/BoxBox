// A small window of Cocoa for the tests of the Mac: osascript -l JavaScript caderno.js <title> [senha]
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
