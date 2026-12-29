"""Confere o agente do Box Box leve sem tela: janelas, programas e IA são inventados, e os arquivos ficam em uma pasta temporária.  python3 leve/teste_agente.py"""
import json, os, platform, re, shutil, subprocess, sys, tempfile, threading, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import agente, arquivos, boxbox, conversa, guarda, maos, portas, tela_linux
from arquivos import Wrong
from guarda import ASK, GO, NO

HERE = os.path.dirname(os.path.abspath(__file__))
bad = 0


def check(name, ok, saw=""):
    global bad
    bad += not ok
    print("ok   " if ok else "FALHA", name, "" if ok else saw)


def fails(f):
    try:
        f()
        return ""
    except Wrong as e:
        return str(e)


def pt(a, b):
    return a


def en(a, b):
    return b


# ---- what needs a yes, and what stays with the person

def judge(verb, name, kind="botão", text="", title="Sem título", app="Notas", address="", written="", secret=False):
    return guarda.acting(verb, {"name": name, "kind": kind, "secret": secret, "value": ""}, text, {"app": app, "title": title, "address": address}, written, pt)[0]


for want, names in ((GO, ("Negrito", "Novo", "Próximo", "Buscar")), (ASK, ("Enviar", "Send", "Publicar", "Excluir", "Delete", "Instalar", "Install", "Aceitar", "Obter", "", "foto.dmg")), (NO, ("Comprar agora", "Pagar", "Place your order", "Finalizar compra", "Transferir"))):
    for n in names:
        check("clicar em “%s”: %s" % (n, want), judge("clicar", n) == want)
check("senha, código e cartão são da pessoa", judge("escrever", "Senha", "campo") == NO and judge("escrever", "Verification code", "campo") == NO and judge("escrever", "x", "campo", secret=True) == NO and judge("escrever", "Nota", "campo", "4111 1111 1111 1111") == NO and judge("escrever", "Nota", "campo", "minha senha: girassol9") == NO)
check("escrever texto comum pode", judge("escrever", "Nota", "campo", "comprar pão às 15h") == GO)
check("enter em conversa pergunta e mostra o texto", judge("enter", "Mensagem", "campo") == ASK and "oi Leo" in guarda.acting("enter", {"name": "Mensagem", "kind": "campo", "value": ""}, "", {"app": "Telegram", "title": "Leo", "address": ""}, "oi Leo", pt)[1] and judge("enter", "Endereço", "campo") == GO)
for app, title, address in (("Terminal", "x", ""), ("Acesso às Chaves", "x", ""), ("Safari", "Entrar", "https://accounts.google.com/x"), ("Firefox", "Nubank", ""), ("Google Chrome", "Box Box", ""), ("System Settings", "Privacy & Security", ""), ("gnome-terminal-server", "x", "")):
    check("não toca em " + app + ", " + title, judge("clicar", "Novo", app=app, title=title, address=address) == NO)
check("uma página que fala de terminal não é o terminal", judge("clicar", "Novo", app="Firefox", title="Como usar o terminal", address="https://exemplo.com") == GO)
for what, request, want in (("https://www.google.com/search?q=bolo+de+milho", "pesquisa bolo de milho no google", GO), ("youtube.com", "abre o youtube", GO), ("https://exemplo.com/?q=marina+rua+das+flores", "abre exemplo.com", ASK), ("https://nubank.com.br", "abre o nubank", NO), ("https://exemplo.com/x.dmg", "abre exemplo.com/x.dmg", NO), ("https://ana@exemplo.com", "x", NO),
                            ("Terminal", "abre o terminal", NO), ("Notas", "abre o notas", GO), ("instalar.sh", "x", NO), ("file:///etc/passwd", "x", NO), ("javascript:alert(1)", "x", NO), ("-a Terminal", "x", NO), ("x; rm y", "x", NO)):
    check("abrir %s: %s" % (what, want), guarda.opening(what, request, pt)[0] == want, guarda.opening(what, request, pt))
hidden = guarda.masked("senha: girassol9\nPassword is abc123\nseu código é 482913\ncartão 4111 1111 1111 1111\no código do produto é bonito\ndia 24/12/2026")
check("o que é secreto some do texto, e o resto fica", not re.search("girassol9|abc123|482913|4111", hidden) and "bonito" in hidden and "24/12/2026" in hidden, hidden)

# ---- files, in a home folder that is only for this test
root = tempfile.mkdtemp()
home = os.path.realpath(os.path.join(root, "marina"))
videos = "Movies" if platform.system() == "Darwin" else "Videos"


def put(path, body="x"):
    p = os.path.join(home, *path.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f:
        f.write(body)
    return p


def there(path):
    return os.path.isfile(os.path.join(home, *path.split("/")))


for d in ("Downloads", "Desktop", "Documents/Contratos", "Pictures", videos, "Music"):
    os.makedirs(os.path.join(home, *d.split("/")))
for n in ("Downloads/festa.jpg", "Downloads/recibo_luz.pdf", "Downloads/musica.mp3", "Downloads/pela-metade.crdownload", "Downloads/.oculto.txt", "Documents/contrato casa.txt", "Documents/rascunho.txt", "Documents/senhas.txt", "Documents/instalar.sh", "fora.txt"):
    put(n, "texto de " + n)
put("Documents/ata.txt", "Reunião com Leo.\nsenha: girassol9\nFim.")
put(".config/user-dirs.dirs", 'XDG_DESKTOP_DIR="$HOME/Mesa"\n')
os.makedirs(os.path.join(home, "Mesa"))
f = arquivos.Files(pt, home, os.path.join(root, "dados"), "Linux")
check("as pastas seguem o sistema", f.places["mesa"].endswith("Mesa") and arquivos.Files(pt, home, None, "Darwin").places["mesa"].endswith("Desktop"))
check("acha pelo nome, sem acento nem ordem", [os.path.basename(p) for p in f.find("casa contrato")[0]] == ["contrato casa.txt"] and "recibo_luz.pdf" in f.found("recibo luz"))
check("o que não existe é dito", "Não achei" in f.found("nada disso"))
check("nada fora das pastas da pessoa", all(fails(lambda: f.one(x)) for x in ("Documentos/../fora.txt", "../fora.txt", "Documentos/../../marina/fora.txt", "~/fora.txt")))
check("nem por um caminho do sistema", fails(lambda: f.one("/etc/passwd")) != "" and fails(lambda: f.inside(os.path.join(home, "fora.txt"))) != "")
if os.name != "nt":
    os.symlink(os.path.join(home, "fora.txt"), os.path.join(home, "Documents", "atalho.txt"))
    check("nem por um atalho", fails(lambda: f.one("Documentos/atalho.txt")) != "" and not f.find("atalho")[0])
    os.unlink(os.path.join(home, "Documents", "atalho.txt"))
check("arquivo de senhas não é lido, e senha dentro de outro some", "senhas" in fails(lambda: f.read(f.one("senhas.txt"))) and "girassol9" not in f.read(f.one("ata.txt")) and "Leo" in f.read(f.one("ata.txt")))
check("o tipo que não lê é dito", ".pdf" in fails(lambda: f.read(f.one("recibo_luz.pdf"))))
a = f.one("rascunho.txt")
f.trash(a)
box = os.path.join(root, "dados", "Trash")
with open(os.path.join(box, "info", "rascunho.txt.trashinfo"), encoding="utf-8") as note:
    note = note.read()
check("Lixeira do Linux: o arquivo inteiro e de onde veio", not os.path.exists(a) and open(os.path.join(box, "files", "rascunho.txt"), encoding="utf-8").read() == "texto de Documents/rascunho.txt" and note.startswith("[Trash Info]\nPath=") and "DeletionDate=" in note, note)
put("Documents/rascunho.txt", "outro")
f.trash(a)
check("dois com o mesmo nome não se cobrem na Lixeira", sorted(os.listdir(os.path.join(box, "files"))) == ["rascunho (2).txt", "rascunho.txt"])
calls = []


class Ran:
    def __init__(self, code, out):
        self.returncode, self.stdout = code, out.encode()


mac = arquivos.Files(pt, home, None, "Darwin", lambda c, **k: calls.append(c) or Ran(1, "execution error: Not authorized to send Apple events to Finder. (-1743)"))
a = put("Documents/rascunho.txt")
said = fails(lambda: mac.trash(a))
check("Lixeira do macOS sem permissão: diz onde ligar, e o arquivo fica", "Automação" in said and os.path.isfile(a) and calls[-1][-1] == a and "rm" not in calls[-1], said)
mac.run = lambda c, **k: Ran(0, "")
check("se o sistema disser que foi e não foi, não é dado como feito", "ficou onde estava" in fails(lambda: mac.trash(a)))
mac.run = lambda c, **k: os.replace(c[-1], os.path.join(root, "lixo")) or Ran(0, "")
check("e quando foi, aceita", fails(lambda: mac.trash(a)) == "" and not os.path.exists(a))
source = "".join(open(os.path.join(HERE, n), encoding="utf-8").read() for n in ("agente.py", "arquivos.py", "maos.py"))
check("nenhum caminho apaga arquivo da pessoa de vez", not re.search(r"os\.remove|rmtree|send2trash", source) and source.count("os.unlink") == 1 and "os.unlink(note)" in source)

# ---- opening programs
apps = os.path.join(root, "xdg", "applications")
os.makedirs(apps)
for n, body in (("calc", "Name=Calculator\nName[pt_BR]=Calculadora\nExec=gnome-calculator %U"), ("fx", "Name=Firefox\nExec=env MOZ=1 /snap/bin/firefox %u"), ("flat", "Name=Retalhos\nExec=/usr/bin/flatpak run --branch=stable org.exemplo.Retalhos @@u %U @@"), ("oculto", "Name=Oculto\nExec=x\nNoDisplay=true"), ("term", "Name=Editor de linha\nExec=vi\nTerminal=true")):
    with open(os.path.join(apps, n + ".desktop"), "w", encoding="utf-8") as g:
        g.write("[Desktop Entry]\nType=Application\n" + body + "\n[Desktop Action novo]\nName=Outra\nExec=outra\n")
os.environ.update(XDG_DATA_HOME=os.path.join(root, "nada"), XDG_DATA_DIRS=os.path.join(root, "xdg"))
started, running = [], [""]
lin = maos.Hands(pt, "Linux", lambda *c, **k: (0, running[0]), started.append, wait=.4)
got = {a["names"][0]: a for a in lin.apps() if a["how"][0] in ("gnome-calculator", "env", "/usr/bin/flatpak")}
check("lê os programas do Linux", got["Calculator"]["how"] == ["gnome-calculator"] and got["Firefox"]["seen"] == "firefox" and got["Retalhos"]["seen"] == "org.exemplo.Retalhos" and not any(a["names"][0] in ("Oculto", "Editor de linha", "Outra") for a in lin.apps()), got)
check("acha pelo nome em português", lin.app("calculadora")["names"][0] == "Calculator" and lin.app("programa que não existe") is None)
check("só diz que abriu depois de ver", lin.open_app(lin.app("calculadora")) is False and started == [["gnome-calculator"]])
running[0] = "ARGS\n/usr/bin/gnome-calculator --x\n"
check("e vendo, diz", lin.open_app(lin.app("calculadora")) is True)
calls = []
macapps = [{"names": ["Calculator"], "how": "/System/Applications/Calculator.app", "seen": "/Calculator.app/"}]


def maccall(*c, **k):
    calls.append(c)
    return (0, "/System/Applications/Calculator.app/Contents/MacOS/Calculator\n") if c[0] == "ps" else (0, "")


m = maos.Hands(pt, "Darwin", maccall, None, macapps, .4)
check("macOS: abre pelo open e confere na lista do sistema", m.open_app(m.app("calculadora")) and calls[0] == ("open", "/System/Applications/Calculator.app"))
for answer, want in (('{"error":"assistive"}', "Acessibilidade"), ('{"error":"automation"}', "Automação"), ("execution error: x (-1743)", "Automação"), ("lixo", "não respondeu")):
    check("macOS sem permissão: " + want, want in fails(lambda: maos.Hands(pt, "Darwin", lambda *c, **k: (0, answer), None, []).screen("apps")))
check("Linux sem a biblioteca, ou com a acessibilidade desligada, explica", "python3-gi" in fails(lambda: maos.Hands(pt, "Linux", lambda *c, **k: (0, '{"error":"missing"}'), None, []).screen("apps")) and "gsettings" in fails(lambda: maos.Hands(pt, "Linux", lambda *c, **k: (0, '{"apps":[]}'), None, []).window("Notas")))
check("Linux sem xdg-open explica", "xdg-utils" in fails(lambda: maos.Hands(pt, "Linux", lambda *c, **k: (127, ""), None, []).open_place("https://exemplo.com")))
slow = maos.Hands(pt)
t0 = time.monotonic()
threading.Timer(.3, slow.stop).start()
try:
    slow.ask(sys.executable, "-c", "import time; time.sleep(20)")
    check("parar encerra o que está rodando", False)
except maos.Stopped:
    check("parar encerra o que está rodando", time.monotonic() - t0 < 5, time.monotonic() - t0)


# ---- the reading of a window on Linux, with an invented accessibility tree
class Node:
    def __init__(self, role, name="", kids=(), value=None, states=("SHOWING", "SENSITIVE"), can=(), url=None):
        self.role, self.name, self.kids, self.value, self.states, self.can, self.url, self.did = role, name, list(kids), value, set(states), list(can), url, []

    def get_role_name(self):
        return self.role

    def get_name(self):
        return self.name

    def get_description(self):
        return ""

    def get_child_count(self):
        return len(self.kids)

    def get_child_at_index(self, i):
        return self.kids[i]

    def get_state_set(self):
        return type("S", (), {"contains": lambda _, x: x in self.states})()

    def get_text_iface(self):
        return self if self.value is not None else None

    get_editable_text_iface = get_text_iface


secrets_read = []


class Spi:
    class StateType:
        SHOWING, ACTIVE, CHECKED, SENSITIVE = "SHOWING", "ACTIVE", "CHECKED", "SENSITIVE"

    class Text:
        @staticmethod
        def get_character_count(o):
            return len(o.value)

        @staticmethod
        def get_text(o, a, b):
            if o.role == "password text":
                secrets_read.append(o)
            return o.value[a:b]

    class EditableText:
        @staticmethod
        def set_text_contents(o, s):
            o.value = s
            return True

    class Action:
        @staticmethod
        def get_n_actions(o):
            return len(o.can)

        @staticmethod
        def get_action_name(o, i):
            return o.can[i]

        @staticmethod
        def do_action(o, i):
            o.did.append(o.can[i])
            return True

    class Document:
        @staticmethod
        def get_document_attribute_value(o, k):
            return o.url


send = Node("push button", "Enviar", can=["click"])
tree = Node("application", "gedit", [Node("frame", "atrás"), Node("frame", "Carta", [Node("panel", "", [send, Node("text", "Texto", value="antes", can=["activate"]), Node("password text", "Senha", value="segredo-inventado"), Node("push button", "Escondido", states=())]), Node("document web", "", [Node("label", "", value="Oi, Ana")], url="https://exemplo.com/x")], states=("SHOWING", "ACTIVE"))])
Spi.get_desktop = staticmethod(lambda n: Node("desktop", "", [tree]))
s = tela_linux.Screen(Spi)
seen = s.answer({"op": "look", "app": "gedit"})
names = {x["name"]: x for x in seen["spots"]}
check("Linux: lê a janela da frente", s.answer({"op": "apps"}) == {"apps": ["gedit"]} and seen["title"] == "Carta" and seen["address"] == "https://exemplo.com/x" and set(names) == {"Enviar", "Texto", "Senha", "Oi, Ana"} and names["Texto"]["value"] == "antes", seen)
at = lambda n, op, **k: s.answer(dict(names[n], op=op, app="gedit", **dict({"title": "Carta"}, **k)))
check("Linux: clica e escreve", at("Enviar", "click") == {"done": "click"} and send.did == ["click"] and at("Texto", "write", text="depois") == {"value": "depois"} and at("Texto", "enter") == {"done": "activate"})
check("Linux: a senha nunca é pedida, nem escrita", names["Senha"]["secret"] and names["Senha"]["value"] == "" and at("Senha", "write", text="x") == {"error": "secret"} and not secrets_read)
send.name = "Excluir"
check("Linux: se o item mudou, não clica", at("Enviar", "click") == {"error": "moved"} and send.did == ["click"])

# ---- the same on macOS: the script runs in the system's own engine, or in Node, on an invented System Events
engine = ["osascript", "-l", "JavaScript"] if platform.system() == "Darwin" else [shutil.which("node")] if shutil.which("node") else None
if engine:
    one = os.path.join(root, "tela.js")
    with open(one, "w", encoding="utf-8") as g:
        g.write(open(os.path.join(HERE, "tela_mac.js"), encoding="utf-8").read().replace("function run(argv)", "function real(argv)") + open(os.path.join(HERE, "teste_tela.js"), encoding="utf-8").read() + ("" if platform.system() == "Darwin" else "\nconsole.log(run());\n"))
    r = subprocess.run(engine + [one], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60, check=False).stdout.decode("utf-8", "replace")
    try:
        o = json.loads(r)
    except ValueError:
        o = None
    check("macOS: o programa de leitura roda", o is not None, r[-600:])
    if o:
        names = {x["name"]: x for x in o["seen"]["spots"]}
        check("macOS: lê a janela e os menus, menos o do sistema", o["seen"]["title"] == "Carta" and o["seen"]["address"] == "https://exemplo.com/x" and "Oi, Ana" in names and "Arquivo > Salvar" in names and not any("Desligar" in n for n in names) and names["Parado"]["off"] and o["apps"] == {"apps": ["Notas", "Finder"]}, o["seen"])
        check("macOS: clica, escreve e usa o menu", o["click"] == {"done": "AXPress"} and o["pressed"] == 1 and o["write"] == {"value": "depois"} and o["menu"] == {"done": "AXPress"} and o["mute"] == {"error": "mute"}, o)
        check("macOS: a senha nunca é pedida, nem escrita", o["secret"] == {"error": "secret"} and names["Senha"]["value"] == "" and o["asked"] == 0, o)
        check("macOS: se a janela mudou, não clica", o["moved"] == {"error": "moved"} and o["pressedAfter"] == 1)
        check("macOS: percebe a falta de permissão", o["off"] == {"error": "assistive"} and o["denied"]["error"] == "automation")
else:
    print("aviso: sem Node aqui, a leitura do macOS só é conferida no macOS")


# ---- the agent, with an invented window and an AI that reads from a script
class World(maos.Hands):
    """A chat window: writing changes the field, and Enviar puts the message in the conversation."""
    def __init__(self, title="Conversa com Leo", address=""):
        super().__init__(pt, "Linux", lambda *c, **k: (0, "mensageiro\n"), lambda c: self.log.append("start"), [{"names": ["Mensageiro"], "how": ["mensageiro"], "seen": "mensageiro"}], .3)
        self.log, self.field, self.sent, self.title, self.address, self.works = [], "", [], title, address, True

    def screen(self, op, **o):
        if self.halt.is_set():
            raise maos.Stopped
        if op == "apps":
            return {"apps": ["Mensageiro"]}
        if op == "look":
            rows = [("campo", "Mensagem", self.field, False), ("botão", "Enviar", "", False), ("botão", "Comprar figurinhas", "", False), ("campo", "Senha", "", True)] + [("texto", x, "", False) for x in self.sent]
            return {"app": "Mensageiro", "title": self.title, "address": self.address, "whole": True, "spots": [{"kind": k, "name": n, "value": v, "secret": s, "off": False, "path": [i]} for i, (k, n, v, s) in enumerate(rows)]}
        self.log.append((op, o["name"]))
        if op == "write":
            self.field = o["text"]
            return {"value": self.field}
        if self.works:
            self.sent.append(self.field)
            self.field = ""
        return {"done": "click"}


class Script:
    """An AI that says what the test wrote, one answer for each time it is asked."""
    def __init__(self, *lines):
        self.lines, self.read = list(lines), []

    def find(self):
        return "inventada"

    def say(self, model, messages):
        self.read.append(messages[-1]["content"])
        return self.lines.pop(0) if self.lines else "desisto acabou o roteiro"


def new(world=None, ai=None, lang="pt"):
    store = conversa.Store(os.path.join(tempfile.mkdtemp(dir=root), "conversa.json"))
    mind = conversa.Mind(store, lambda: {}, lang, ai, lambda t, s: True)
    mind.agent = agente.Agent(mind.t, store, arquivos.Files(mind.t, home, os.path.join(root, "dados"), "Linux"), world or World(), ai, mind.add, patience=3)
    return mind


def rest(mind, wait=8):
    """Waits for the work to end and answers the last thing written in the conversation."""
    end = time.monotonic() + wait
    while mind.agent.state()["busy"] and not mind.agent.state()["ask"] and time.monotonic() < end:
        time.sleep(.01)
    return mind.store.data["talk"][-1]["text"]


GOOD = ('janela Mensageiro', 'escrever 1 "Mensagem" | chego às 15h', 'clicar 2 "Enviar"', 'pronto Enviei a mensagem para o Leo. | "chego às 15h"')
ASKED = "escreve chego às 15h no Mensageiro e envia"
w, ai = World(), Script(*GOOD)
mind = new(w, ai)
said = mind.said(ASKED)
check("antes de mexer em uma janela, pergunta", "Posso clicar e escrever em Mensageiro" in said and w.log == [], said)
check("a página vê os passos e a pergunta", mind.agent.state()["busy"] and mind.agent.state()["yes"] and any("Lendo a janela" in x for x in mind.agent.state()["steps"]), mind.agent.state())
said = mind.said("sim")
check("enviar pede outro sim, com o texto", "Clicar em “Enviar”" in said and "chego às 15h" in said and w.sent == [], said)
said = mind.said("sim")
check("pronto, com a prova vista na janela", w.sent == ["chego às 15h"] and "O que eu vi: “chego às 15h”" in said, said)
check("o campo de senha vai para a IA sem conteúdo", "(só a pessoa preenche)" in ai.read[-1])
w = World()
mind = new(w, Script(*GOOD))
mind.said(ASKED)
said = mind.said("não")
check("com um não, nada é feito", "não fiz" in said and w.log == [] and not mind.agent.state()["busy"], said)
w = World()
w.works = False
mind = new(w, Script(*(GOOD + ('pronto Enviei. | "chego às 15h"', 'pronto Enviei. | "Enviar"'))))
mind.said(ASKED)
mind.said("sim")
said = mind.said("sim")
check("sem prova, não diz que está pronto", said.startswith("Não consegui, porque") and "não vi a prova" in said and "Antes disso" in said, said)
w = World()
mind = new(w, Script('janela Mensageiro', *['pronto Enviei a mensagem. | "Enviar"'] * 3))
said = mind.said(ASKED)
check("dizer que enviou sem enviar é recusado", said.startswith("Não consegui, porque") and w.log == [], said)
w = World()
mind = new(w, Script('janela Mensageiro', 'escrever 4 "Senha" | girassol'))
said = mind.said("escreve girassol no Mensageiro")
check("a IA não digita senha", said.startswith("Não consegui, porque senha") and w.log == [], said)
w = World()
mind = new(w, Script('janela Mensageiro', 'clicar 3 "Comprar figurinhas"'))
said = mind.said("clica em comprar figurinhas no Mensageiro")
check("a compra fica com a pessoa", "é seu" in said and w.log == [], said)
w, ai = World("Banco Inter"), Script(*['janela Mensageiro'] * 8)
said = new(w, ai).said(ASKED)
check("janela de banco não chega na IA", said.startswith("Não consegui, porque") and not any("Comprar figurinhas" in x for x in ai.read), said)
w = World()
mind = new(w, Script('perguntar Para quem?', 'desisto não achei a pessoa'))
said = mind.said("envia oi no Mensageiro")
check("a IA pode perguntar, e a resposta chega nela", said == "Para quem?" and "não achei a pessoa" in mind.said("para a Ana") and "para a Ana" in mind.agent.ai.read[-1])
check("sem IA, diz o que falta", "preciso de uma IA" in new(World(), None).said(ASKED))


class Slow(Script):
    def say(self, model, messages):
        time.sleep(6)
        return GOOD[0]


mind = new(World(), Slow())
mind.agent.patience = .3
said = mind.said(ASKED)
check("trabalho demorado avisa que está fazendo", said.startswith("Fazendo"), said)
check("enquanto isso, a conversa continua", mind.said("15% de 340") == "15% de 340 = 51")
mind.agent.patience, t0 = 3, time.monotonic()
said = mind.said("para")
check("“para” interrompe na hora, mesmo com a IA pensando", said.startswith("Parei") and time.monotonic() - t0 < 1.5 and not mind.agent.state()["busy"], (said, time.monotonic() - t0))
w = World()
mind = new(w, Script(*GOOD))
mind.said(ASKED)
number = mind.agent.state()["ask"]
check("sim para outra pergunta não vale", not mind.agent.reply(number + 1, True) and not mind.agent.reply(number, "sim") and w.log == [])
mind.agent.stop()
check("parar vale como não", rest(mind).startswith("Parei") and w.log == [] and not mind.agent.reply(number, True))

# ---- the simple requests, without any AI
mind = new()
check("abre programa e diz só o que viu", mind.said("abre o Mensageiro") == "Mensageiro está aberto.", mind.store.data["talk"][-1])
check("programa que não existe", mind.said("abre o Fotolito 9") == "Não consegui, porque não achei “Fotolito 9” instalado.", mind.store.data["talk"][-1])
check("terminal não", "ficam só com você" in mind.said("abre o terminal"))
sent = []
mind.agent.hands.ask = lambda *c, **k: sent.append(c) or (0, "")
check("abre site e pesquisa", "youtube.com" in mind.said("abre o youtube") and "google.com" in mind.said("pesquisa bolo de milho no google") and sent == [("xdg-open", "https://youtube.com"), ("xdg-open", "https://www.google.com/search?q=bolo+de+milho")], sent)
check("abre pasta e arquivo, menos programa e senha", "Documents" in mind.said("abre a pasta documentos") and "contrato casa.txt" in mind.said("abre o arquivo contrato casa") and "programa ou instalador" in mind.said("abre o arquivo instalar.sh") and "senhas" in mind.said("abre o arquivo senhas.txt"), mind.store.data["talk"][-8:])
said = mind.said("organiza os downloads")
check("organizar mostra o plano e espera", "3 arquivos soltos" in said and there("Downloads/festa.jpg"), said)
said = mind.said("sim")
check("com o sim, organiza e confere", "Movi 3 de 3" in said and there("Downloads/Imagens/festa.jpg") and there("Downloads/Documentos/recibo_luz.pdf") and there("Downloads/pela-metade.crdownload"), said)
said = mind.said("desfaz")
check("desfaz volta tudo e tira as pastas vazias", "Voltei 3" in said and there("Downloads/festa.jpg") and not os.path.exists(os.path.join(home, "Downloads", "Imagens")), said)
put("Documents/Contratos/contrato casa.txt", "o antigo")
said = mind.said("move contrato casa.txt para documentos/contratos")
check("dois com o mesmo nome: pergunta qual", "há 2 arquivos" in said, said)
said = mind.said("move Documentos/contrato casa.txt para documentos/contratos") + mind.said("pode")
check("mover não grava por cima", there("Documents/Contratos/contrato casa (2).txt") and open(os.path.join(home, "Documents", "Contratos", "contrato casa.txt"), encoding="utf-8").read() == "o antigo", said)
said = mind.said("renomeia ata.txt para reuniao") + mind.said("sim")
check("muda o nome e guarda a terminação", there("Documents/reuniao.txt") and "conferi" in said, said)
check("copiar", "Copiei 1" in (mind.said("copia o arquivo reuniao.txt para a mesa") + mind.said("sim")) and there("Mesa/reuniao.txt") and there("Documents/reuniao.txt"))
said = mind.said("apaga o arquivo Mesa/reuniao.txt")
check("apagar é para a Lixeira, e pergunta", "Lixeira" in said and there("Mesa/reuniao.txt"), said)
said = mind.said("sim")
check("com o sim, vai para a Lixeira", not there("Mesa/reuniao.txt") and "restaurar" in said, said)
check("vê a pasta e lê o arquivo sem a senha", "festa.jpg" in mind.said("o que tem nos downloads?") and "Leo" in mind.said("lê o arquivo reuniao.txt") and "girassol9" not in json.dumps(mind.store.data))
check("permissões ditas às claras", "Janelas: liberadas" in mind.said("confere as permissões"))
check("em inglês também", "I couldn't, because" in new(lang="en").said("open Fotolito 9") and "Do it?" in new(lang="en").said("tidy up downloads"))
for s in ("escreve um poema sobre a chuva", "como abre a tampa do motor?", "copia isso para a Ana", "por que o céu é azul?", "muda de assunto"):
    check("continua sendo conversa: " + s, mind.agent.plan(s) is None)
for i in range(30):
    put("Pictures/foto %02d.jpg" % i)
mind = new()
mind.said("organiza as imagens por mês")
real, moved = mind.agent.files.move, []


def slowly(a, b):
    moved.append(a)
    if len(moved) == 5:
        mind.agent.stop()
    return real(a, b)


mind.agent.files.move = slowly
said = mind.said("sim")
check("parar no meio dos arquivos para ali e conta quantos foram", said.startswith("Parei") and "5 de 30" in said and len(moved) == 5, (said, len(moved)))
mind.agent.files.move = real
check("e o que foi volta", "Voltei 5" in mind.said("desfaz") and len([x for x in os.listdir(os.path.join(home, "Pictures")) if x.endswith(".jpg")]) == 30)
mind = new(ai=Script("Abri a calculadora para você."))
check("resposta da IA que diz ter feito algo é corrigida", "Nada foi feito" in mind.said("me conta uma novidade"))

# ---- the page: yes only on this computer, stop from anywhere
import http.client
from http.server import ThreadingHTTPServer
w = World()
mind = new(w, Script(*GOOD))
server = ThreadingHTTPServer(("127.0.0.1", 0), None)
port = server.server_address[1]
door = portas.Door(mind.store)
door.name = "pc.rede.ts.net:8443"
server.RequestHandlerClass = boxbox.handler(type("R", (), {"state": lambda self: {}})(), port, mind, door)
threading.Thread(target=server.serve_forever, daemon=True).start()


def call(path, body=None, key=None, far=False):
    h = http.client.HTTPConnection("127.0.0.1", port, timeout=20)
    head = {"Host": door.name if far else "127.0.0.1:%d" % port, "X-Box": "1"}
    head.update({"X-Forwarded-For": "100.64.0.2"} if far else {})
    head.update({"Cookie": "boxbox=" + key} if key else {})
    h.request("GET" if body is None else "POST", path, None if body is None else json.dumps(body), head)
    r = h.getresponse()
    return r.status, json.loads(r.read().decode("utf-8") or "{}")


near, cell = door.let("aqui", True), door.let("celular", False)
check("o celular não manda mexer no computador", "quando o pedido é escrito nele" in call("/dizer", {"text": ASKED}, cell, True)[1]["text"] and not mind.agent.state()["busy"])
call("/dizer", {"text": ASKED}, near)
o = call("/agora", None, near)[1]
check("a página recebe os passos", o["near"] and o["work"]["busy"] and o["work"]["ask"], o.get("work"))
check("sem chave, não responde nem para", call("/responder", {"id": o["work"]["ask"], "yes": True})[0] == 401 and call("/parar", {})[0] == 401)
check("o sim não vem do celular", call("/responder", {"id": o["work"]["ask"], "yes": True}, cell, True)[0] == 403 and "no computador" in call("/dizer", {"text": "sim"}, cell, True)[1]["text"] and w.log == [])
check("o sim da página vale uma vez", call("/responder", {"id": o["work"]["ask"], "yes": True}, near)[1]["ok"] and not call("/responder", {"id": o["work"]["ask"], "yes": True}, near)[1]["ok"])
check("depois do sim, a próxima pergunta entra na conversa", "Clicar em “Enviar”" in rest(mind), rest(mind))
check("parar vem de qualquer lugar", call("/parar", {}, cell, True)[1]["ok"] and rest(mind).startswith("Parei") and w.sent == [])
server.shutdown()

# ---- on the computers that only run tests, what the real system answers. It only informs: nobody gave them permission
if os.environ.get("CI") and platform.system() in ("Linux", "Darwin"):
    real = maos.Hands(pt)
    print("aviso: programas que este sistema lista:", len(real.apps()))
    try:
        print("aviso: janelas deste sistema:", real.screen("apps"))
    except Wrong as e:
        print("aviso: janelas deste sistema:", e)
    if platform.system() == "Darwin":
        one = os.path.expanduser("~/Documents/boxbox-teste-da-lixeira.txt")
        try:
            os.makedirs(os.path.dirname(one), exist_ok=True)
            with open(one, "w", encoding="utf-8") as g:
                g.write("teste")
            print("aviso: Lixeira de verdade do macOS:", fails(lambda: arquivos.Files(pt).trash(os.path.realpath(one))) or "funcionou")
        except OSError as e:
            print("aviso: Lixeira de verdade do macOS:", e)
shutil.rmtree(root, ignore_errors=True)
print("AGENTE OK" if not bad else "%d FALHA(S) NO AGENTE" % bad)
sys.exit(bad > 0)
