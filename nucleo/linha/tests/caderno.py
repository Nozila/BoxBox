"""A small window for the test of the real screen. Everything that happens in it is written in a file, line by line."""
import sys

import gi

gi.require_version("Gtk", "3.0")
from gi.repository import Gdk, GLib, Gtk  # noqa: E402

title, log = sys.argv[1], sys.argv[2]


def tell(what):
    with open(log, "a", encoding="utf-8") as f:
        f.write(what + "\n")


def called(widget, name):
    widget.get_accessible().set_name(name)
    return widget


window = Gtk.Window(title=title)
window.set_default_size(500, 400)
box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
window.add(box)

name = called(Gtk.Entry(), "Nome")
key = called(Gtk.Entry(visibility=False), "Chave")
key.set_text("segredo-do-leo")
key.connect("changed", lambda *_: tell("chave mudou"))
fixed = Gtk.CheckButton(label="Fixar")
fixed.connect("toggled", lambda b: tell(f"fixar {b.get_active()}"))
off = Gtk.Button(label="Apagado", sensitive=False)
save = Gtk.Button(label="Salvar")
status = Gtk.Label(label="Nada salvo")


def on_save(_):
    status.set_text("Salvo: " + name.get_text())
    tell("salvou " + name.get_text())


save.connect("clicked", on_save)

rows = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
for i in range(80):
    rows.add(Gtk.Label(label=f"Linha {i}"))
scroll = Gtk.ScrolledWindow(overlay_scrolling=False)
scroll.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.ALWAYS)
scroll.add(rows)
scroll.get_vadjustment().connect("value-changed", lambda a: tell(f"rolou {a.get_value():.0f}"))

for widget in (name, key, fixed, off, save, status):
    box.add(widget)
box.pack_start(scroll, True, True, 0)


def on_key(_, event):
    held = "ctrl+" if event.state & Gdk.ModifierType.CONTROL_MASK else ""
    tell(f"tecla {held}{Gdk.keyval_name(event.keyval)}")
    return False


window.connect("key-press-event", on_key)
window.connect("destroy", Gtk.main_quit)
window.show_all()
window.present()
# It never stays behind, whatever happens to the test.
GLib.timeout_add_seconds(180, Gtk.main_quit)
Gtk.main()
