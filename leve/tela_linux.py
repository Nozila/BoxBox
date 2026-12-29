"""Lê a janela de um programa do Linux e aperta o que o Box Box escolheu, pela acessibilidade do sistema (AT-SPI).

Chamado por maos.py:  python3 tela_linux.py '{"op":"look","app":"gedit"}'
Usa a biblioteca que o GNOME e outros já trazem. O texto de um campo de senha nunca é pedido ao sistema.
"""
import json, sys, time

KINDS = {"push button": "botão", "button": "botão", "toggle button": "botão", "push button menu": "botão", "combo box": "botão", "text": "campo", "entry": "campo", "password text": "campo", "spin button": "campo", "label": "texto", "heading": "texto", "paragraph": "texto", "static": "texto",
         "link": "link", "check box": "caixa", "radio button": "caixa", "switch": "caixa", "page tab": "aba", "menu item": "menu", "check menu item": "menu", "radio menu item": "menu", "menu": "menu", "list item": "item", "table cell": "item", "tree item": "item", "image": "imagem", "icon": "imagem", "slider": "controle"}


def quiet(f, none=None):
    try:
        v = f()
        return none if v is None else v
    except Exception:       # a program may close, or refuse one question, in the middle of the reading
        return none


class Screen:
    def __init__(self, spi):
        self.spi, self.state = spi, spi.StateType

    def apps(self):
        d = self.spi.get_desktop(0)
        return [a for a in (quiet(lambda i=i: d.get_child_at_index(i)) for i in range(quiet(d.get_child_count, 0))) if a is not None and quiet(a.get_name, "")]

    def has(self, o, *states):
        s = quiet(o.get_state_set)
        return s is not None and all(s.contains(x) for x in states)

    def app(self, name):
        return next((a for a in self.apps() if a.get_name() == name), None)

    def window(self, app):
        all_ = [w for w in (quiet(lambda i=i: app.get_child_at_index(i)) for i in range(quiet(app.get_child_count, 0))) if w is not None and self.has(w, self.state.SHOWING)]
        return next((w for w in all_ if self.has(w, self.state.ACTIVE)), all_[-1] if all_ else None)

    def text(self, o):
        return quiet(lambda: self.spi.Text.get_text(o, 0, min(2000, self.spi.Text.get_character_count(o))), "") if quiet(o.get_text_iface) is not None else ""

    def spot(self, o):
        role = quiet(o.get_role_name, "")
        kind = KINDS.get(role)
        if not kind:
            return None
        secret = role == "password text"
        value = "" if secret or kind not in ("campo", "texto") else self.text(o)
        name = quiet(o.get_name, "") or (value if kind == "texto" else "") or quiet(o.get_description, "")
        if kind == "caixa":
            value = "1" if self.has(o, self.state.CHECKED) else "0"
        return {"kind": kind, "name": name, "value": "" if kind == "texto" else value, "secret": secret, "off": not self.has(o, self.state.SENSITIVE)}

    def look(self, name, most=260, wait=9):
        app = self.app(name)
        w = app and self.window(app)
        out = {"app": name, "title": "", "address": "", "spots": [], "whole": True}
        if not w:
            return out
        out["title"], end, go = quiet(w.get_name, ""), time.monotonic() + wait, [(w, [], 0)]
        while go:
            o, path, deep = go.pop()
            if len(out["spots"]) >= most or time.monotonic() > end:
                out["whole"] = False
                break
            if path and not self.has(o, self.state.SHOWING) and quiet(o.get_role_name, "") not in ("menu item", "check menu item", "radio menu item"):
                continue
            if quiet(o.get_role_name, "") == "document web" and not out["address"]:
                out["address"] = quiet(lambda: self.spi.Document.get_document_attribute_value(o, "DocURL"), "")
            s = self.spot(o) if path else None
            if s:
                out["spots"].append(dict(s, path=path))
            if deep < 40:
                go.extend((c, path + [i], deep + 1) for i, c in reversed([(i, quiet(lambda i=i: o.get_child_at_index(i))) for i in range(min(300, quiet(o.get_child_count, 0)))]) if c is not None)
        return out

    def act(self, o):
        app = self.app(o["app"])
        at = w = app and self.window(app)
        for i in o["path"]:
            at = at and quiet(lambda: at.get_child_at_index(i))
        now = at and self.spot(at)
        if not now or (now["kind"], now["name"], quiet(w.get_name, "")) != (o["kind"], o["name"], o["title"]):
            return {"error": "moved"}
        if now["secret"]:
            return {"error": "secret"}
        if o["op"] == "write":
            if quiet(at.get_editable_text_iface) is None or not self.spi.EditableText.set_text_contents(at, o["text"]):
                return {"error": "mute"}
            return {"value": self.text(at)}
        can = [quiet(lambda i=i: self.spi.Action.get_action_name(at, i), "") for i in range(quiet(lambda: self.spi.Action.get_n_actions(at), 0))]
        which = next((x for x in (("activate",) if o["op"] == "enter" else ("click", "press", "jump", "activate", "toggle", "open", "select")) if x in can), None)
        if not which and o["op"] == "click" and len(can) == 1:
            which = can[0]
        if which is None or not self.spi.Action.do_action(at, can.index(which)):
            return {"error": "mute"}
        return {"done": which}

    def answer(self, o):
        if o["op"] == "apps":
            return {"apps": [a.get_name() for a in self.apps()]}
        return self.look(o["app"]) if o["op"] == "look" else self.act(o)


if __name__ == "__main__":
    try:
        import gi
        gi.require_version("Atspi", "2.0")
        from gi.repository import Atspi
    except (ImportError, ValueError):
        print(json.dumps({"error": "missing"}))
        sys.exit(0)
    try:
        Atspi.init()
        print(json.dumps(Screen(Atspi).answer(json.loads(sys.argv[1]))))
    except Exception as e:
        print(json.dumps({"error": "system", "text": str(e)[:200]}))
