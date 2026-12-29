"""What GNOME or KDE put behind xdg-desktop-portal, without any screen: it says yes, or no when there is a file "nega", and
writes in "diz" what it was told. Only for the tests. The folder of both files is in BOXBOX_PORTAL."""
import os
import sys

import gi

gi.require_version("Gio", "2.0")
from gi.repository import Gio, GLib  # noqa: E402

PLACE = os.environ["BOXBOX_PORTAL"]
NAME = "org.freedesktop.impl.portal.desktop.boxboxteste"
PATH = "/org/freedesktop/portal/desktop"
TEXT = "bolo da Ana, pão do Leo\n" * 10_000
WORDS = "org.freedesktop.impl.portal."


def method(name, takes, gives=""):
    args = "".join(f'<arg type="{t}" direction="in"/>' for t in takes.split()) + "".join(f'<arg type="{t}" direction="out"/>' for t in gives.split())
    return f'<method name="{name}">{args}</method>'


def interface(name, inside, properties):
    return f'<interface name="{WORDS}{name}">{inside}' + "".join(f'<property name="{p}" type="u" access="read"/>' for p in properties) + "</interface>"


ASKED = "u a{sv}"
XML = "<node>" + "".join([
    interface("RemoteDesktop",
              method("CreateSession", "o o s a{sv}", ASKED) + method("SelectDevices", "o o s a{sv}", ASKED) + method("Start", "o o s s a{sv}", ASKED)
              + method("NotifyPointerMotionAbsolute", "o a{sv} u d d") + method("NotifyPointerButton", "o a{sv} i u")
              + method("NotifyKeyboardKeycode", "o a{sv} i u") + method("NotifyKeyboardKeysym", "o a{sv} i u"),
              ["AvailableDeviceTypes", "version"]),
    interface("ScreenCast", method("SelectSources", "o o s a{sv}", ASKED), ["AvailableSourceTypes", "AvailableCursorModes", "version"]),
    interface("Clipboard",
              method("RequestClipboard", "o a{sv}") + method("SelectionRead", "o s", "h")
              + '<signal name="SelectionOwnerChanged"><arg type="o"/><arg type="a{sv}"/></signal>', ["version"]),
    interface("Session", method("Close", "") + '<signal name="Closed"/>', ["version"]),
]) + "</node>"
NODE = Gio.DBusNodeInfo.new_for_xml(XML)
VALUES = {"AvailableDeviceTypes": 3, "AvailableSourceTypes": 3, "AvailableCursorModes": 1, "version": 2}
device = 0


def told(line):
    with open(os.path.join(PLACE, "diz"), "a", encoding="utf-8") as f:
        f.write(line + "\n")


def value(_bus, _sender, _path, _interface, name):
    return GLib.Variant("u", VALUES[name])


def share(bus, path, name):
    bus.register_object(path, NODE.lookup_interface(WORDS + name), answer, value, None)


def answer(bus, _sender, path, _interface, name, args, call):
    global device
    all_ = args.unpack()
    if name == "CreateSession":
        share(bus, all_[1], "Session")
        told(name)
        call.return_value(GLib.Variant("(ua{sv})", (0, {})))
    elif name in ("SelectDevices", "SelectSources"):
        options = all_[3]
        # Nothing may ask to be remembered.
        told(f"{name} {options.get('types')} {sorted(k for k in options if k in ('persist_mode', 'restore_token', 'restore_data') and options[k])}")
        if name == "SelectDevices":
            device = options["types"]
        call.return_value(GLib.Variant("(ua{sv})", (0, {})))
    elif name == "Start":
        told(name)
        if os.path.exists(os.path.join(PLACE, "nega")):
            call.return_value(GLib.Variant("(ua{sv})", (1, {})))
            return
        results = {"devices": GLib.Variant("u", device), "clipboard_enabled": GLib.Variant("b", device == 1)}
        if device == 2:
            size = {"source_type": GLib.Variant("u", 2), "size": GLib.Variant("(ii)", (33, 44))}
            results["streams"] = GLib.Variant("a(ua{sv})", [(58, size)])
        call.return_value(GLib.Variant("(ua{sv})", (0, results)))
    elif name == "SelectionRead":
        told(f"{name} {all_[1]}")
        out, into = os.pipe()
        files = Gio.UnixFDList.new()
        files.append(out)
        os.close(out)
        call.return_value_with_unix_fd_list(GLib.Variant("(h)", (0,)), files)
        # More than fits at once, so it is written by another one while it is read here.
        if os.fork() == 0:
            with os.fdopen(into, "w", encoding="utf-8") as f:
                f.write(TEXT)
            os._exit(0)
        os.close(into)
    else:
        told(" ".join([name] + [f"{x:g}" if isinstance(x, float) else str(x) for x in all_[2:]]))
        call.return_value(None)
        # Ctrl+C was pressed, so something was copied.
        if name == "NotifyKeyboardKeysym" and all_[2:] == (0x63, 0):
            what = {"mime_types": GLib.Variant("as", ["text/plain;charset=utf-8", "text/plain"]), "session_is_owner": GLib.Variant("b", False)}
            bus.emit_signal(None, PATH, WORDS + "Clipboard", "SelectionOwnerChanged", GLib.Variant("(oa{sv})", (all_[0], what)))


def has_bus(bus, _name):
    for name in ("RemoteDesktop", "ScreenCast", "Clipboard"):
        share(bus, PATH, name)


Gio.bus_own_name(Gio.BusType.SESSION, NAME, Gio.BusNameOwnerFlags.NONE, has_bus, lambda *_: told("pronto"), lambda *_: sys.exit("no name"))
GLib.MainLoop().run()
