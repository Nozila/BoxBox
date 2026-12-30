"""A small window for the test of the real screen. Everything that happens in it is written in a file, line by line.

caderno.py <title> <file> [aberto | conversa | pasta | gaveta | terminal] [how far from the left]
"""
import sys

import gi

from gi.repository import GLib

title, log = sys.argv[1], sys.argv[2]
kind = sys.argv[3] if len(sys.argv) > 3 else ""
if kind == "terminal":
    # The name that the system tells of the program is the one of a terminal. It is read once, when the toolkit begins.
    GLib.set_prgname("xterm")
if kind == "pasta":
    # And here the one of what shows the folders.
    GLib.set_prgname("org.gnome.Nautilus")
gi.require_version("Gtk", "3.0")
from gi.repository import Gdk, Gtk  # noqa: E402


def tell(what):
    with open(log, "a", encoding="utf-8") as f:
        f.write(what + "\n")


def called(widget, name):
    widget.get_accessible().set_name(name)
    return widget


window = Gtk.Window(title=title)
window.set_default_size(500, 400)
if len(sys.argv) > 4 and sys.argv[4]:
    window.move(int(sys.argv[4]), 60)
box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
window.add(box)


def notebook():
    """Fields, a password, a button that is off and a list that scrolls."""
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


def paper():
    """Something to drag."""
    note = Gtk.Button(label="Bilhete")
    note.drag_source_set(Gdk.ModifierType.BUTTON1_MASK, [], Gdk.DragAction.COPY)
    note.drag_source_add_text_targets()
    note.connect("drag-begin", lambda *_: tell("bilhete saiu"))
    note.connect("drag-data-get", lambda _w, _c, data, _i, _t: data.set_text("bilhete", -1))
    return note


def drawer():
    """Somewhere to drop it."""
    case = Gtk.Button(label="Caixa")
    case.drag_dest_set(Gtk.DestDefaults.ALL, [], Gdk.DragAction.COPY)
    case.drag_dest_add_text_targets()
    case.connect("drag-data-received", lambda _w, _c, _x, _y, data, _i, _t: tell(f"caixa recebeu {data.get_text()}"))
    return case


def folder():
    """Only what is dragged, and it says when it went."""
    note, status = paper(), Gtk.Label(label="Nada levado")

    def on_end(*_):
        tell("arrasto acabou")
        status.set_text("Bilhete levado")

    note.connect("drag-end", on_end)
    for widget in (Gtk.Label(label="Documentos"), Gtk.Label(label="Fotos"), note, status, Gtk.Button(label="Voltar"), Gtk.Button(label="Subir")):
        box.add(widget)


def chest():
    """Only where it is dropped."""
    for widget in (Gtk.Label(label="Primeira gaveta"), Gtk.Label(label="Vazia"), drawer(), Gtk.Label(label="Chaves"), Gtk.Button(label="Abrir"), Gtk.Button(label="Fechar gaveta")):
        box.add(widget)


def desk():
    """No password: something to drag, somewhere to drop it, something to copy and a red stripe."""
    note, case = paper(), drawer()
    note.connect("drag-end", lambda *_: tell("arrasto acabou"))
    clipboard = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
    copy = Gtk.Button(label="Copiar")
    copy.connect("clicked", lambda _: clipboard.set_text("bolo da Helena", -1))
    # More than fits in one answer of the X server.
    much = Gtk.Button(label="Copiar tudo")
    much.connect("clicked", lambda _: clipboard.set_text("pão de queijo\n" * 30000, -1))
    red = Gtk.EventBox()
    red.set_size_request(200, 60)
    red.override_background_color(Gtk.StateFlags.NORMAL, Gdk.RGBA(1, 0, 0, 1))
    for widget in (note, Gtk.Label(label="Entre os dois"), case, copy, much, Gtk.Label(label="Fim da lista"), red):
        box.add(widget)


def talk():
    """A conversation, as in the lists of the laboratory: a message that is written, sent and said to be sent."""
    message = called(Gtk.Entry(), "Mensagem")
    sent, status = Gtk.Label(), Gtk.Label()
    send, back = Gtk.Button(label="Enviar"), Gtk.Button(label="Voltar")

    def on_send(_):
        tell("enviou " + message.get_text())
        sent.set_text(message.get_text())
        status.set_text("Enviada agora")
        message.set_text("")
        send.hide()
        back.hide()

    send.connect("clicked", on_send)
    for widget in (Gtk.Label(label="Ana"), Gtk.Label(label="Oi, tudo bem?"), Gtk.Label(label="Que horas você chega?"), sent, status, message, send, back):
        box.add(widget)


{"aberto": desk, "conversa": talk, "pasta": folder, "gaveta": chest}.get(kind, notebook)()


def on_key(_, event):
    held = "ctrl+" if event.state & Gdk.ModifierType.CONTROL_MASK else ""
    tell(f"tecla {held}{Gdk.keyval_name(event.keyval)}")
    return False


window.connect("key-press-event", on_key)
window.connect("map-event", lambda *_: tell("apareceu") and False)
window.connect("destroy", Gtk.main_quit)
window.show_all()
window.present()
# It never stays behind, whatever happens to the test.
GLib.timeout_add_seconds(180, Gtk.main_quit)
Gtk.main()
