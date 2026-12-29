"""As mãos do agente no macOS e no Linux: abrir programas, pastas e sites, ler uma janela e apertar o que está nela.

No macOS, com o open e a acessibilidade do sistema (System Events). No Linux, com o xdg-open, os atalhos .desktop e o AT-SPI. Nenhuma tecla é
simulada, e o mouse não anda: o item é apertado pela própria acessibilidade. Quando o sistema não deu permissão, a resposta diz onde ligar.
"""
import glob, json, os, platform, re, shlex, subprocess, sys, threading, time
from arquivos import Wrong
from guarda import plain, words

HERE = os.path.dirname(os.path.abspath(__file__))
SITES = {"youtube": "youtube.com", "gmail": "mail.google.com", "google": "google.com", "whatsapp": "web.whatsapp.com", "whatsapp web": "web.whatsapp.com", "netflix": "netflix.com", "spotify": "open.spotify.com", "github": "github.com", "wikipedia": "wikipedia.org", "instagram": "instagram.com", "facebook": "facebook.com",
         "twitter": "x.com", "linkedin": "linkedin.com", "reddit": "reddit.com", "twitch": "twitch.tv", "amazon": "amazon.com.br", "mercado livre": "mercadolivre.com.br", "google maps": "maps.google.com", "google drive": "drive.google.com", "google docs": "docs.google.com", "google agenda": "calendar.google.com"}
ALSO = {"calculadora": ("calculator",), "calendario": ("calendar",), "notas": ("notes",), "lembretes": ("reminders",), "mapas": ("maps",), "fotos": ("photos",), "musica": ("music",), "mensagens": ("messages",), "contatos": ("contacts",), "relogio": ("clock",), "tempo": ("weather",), "livros": ("books",), "arquivos": ("finder", "files"),
        "pre visualizacao": ("preview",), "previa": ("preview",), "configuracoes": ("system settings", "system preferences", "settings"), "ajustes": ("system settings", "system preferences", "settings"), "ajustes do sistema": ("system settings", "system preferences"), "editor de texto": ("textedit", "text editor", "gedit"), "bloco de notas": ("textedit", "text editor", "gedit"),
        "chrome": ("google chrome", "chromium"), "edge": ("microsoft edge",), "vscode": ("visual studio code",), "vs code": ("visual studio code",), "word": ("microsoft word",), "excel": ("microsoft excel",), "powerpoint": ("microsoft powerpoint",)}


class Stopped(Exception):
    """The person asked to stop."""


class Hands:
    def __init__(self, t, system=None, ask=None, start=None, apps=None, wait=6):
        self.t, self.system, self.wait = t, system or platform.system(), wait
        self.ask, self.start, self.listed = ask or self._ask, start or self._start, apps
        self.halt, self.live, self.lock = threading.Event(), None, threading.Lock()

    # ---- programs of the system, which a stop ends at once

    def _ask(self, *command, wait=20):
        """The answer of a program. Never through a shell."""
        with self.lock:
            if self.halt.is_set():
                raise Stopped
            try:
                self.live = p = subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            except OSError as e:
                return 127, str(e)
        try:
            out = p.communicate(timeout=wait)[0]
        except subprocess.TimeoutExpired:
            p.kill()
            p.communicate()
            return 124, ""
        finally:
            self.live = None
        if self.halt.is_set():
            raise Stopped
        return p.returncode, out.decode("utf-8", "replace")

    def _start(self, command):
        if self.halt.is_set():
            raise Stopped
        subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True, cwd=os.path.expanduser("~"))

    def stop(self):
        self.halt.set()
        with self.lock:
            if self.live:
                try:
                    self.live.kill()
                except OSError:
                    pass

    def pause(self, seconds):
        if self.halt.wait(seconds):
            raise Stopped

    # ---- opening

    def apps(self):
        """Every installed program: its names, how to open it and how it is seen running."""
        if self.listed is not None:
            return self.listed
        out = []
        if self.system == "Darwin":
            for d in ("/Applications", "/Applications/Utilities", "/System/Applications", "/System/Applications/Utilities", os.path.expanduser("~/Applications"), "/System/Library/CoreServices"):
                for p in sorted(glob.glob(os.path.join(d, "*.app"))):
                    n = os.path.basename(p)[:-4]
                    if d != "/System/Library/CoreServices" or n == "Finder":
                        out.append({"names": [n], "how": p, "seen": "/%s.app/" % n})
        else:
            home = os.environ.get("XDG_DATA_HOME") or os.path.expanduser("~/.local/share")
            for d in [home] + (os.environ.get("XDG_DATA_DIRS") or "/usr/local/share:/usr/share").split(":") + ["/var/lib/flatpak/exports/share", os.path.join(home, "flatpak/exports/share"), "/var/lib/snapd/desktop"]:
                for p in sorted(glob.glob(os.path.join(d, "applications", "**", "*.desktop"), recursive=True)):
                    a = self.desktop(p)
                    if a and a["names"][0] not in [x["names"][0] for x in out]:
                        out.append(a)
        return out

    @staticmethod
    def desktop(path):
        """One .desktop file of Linux, or None when it isn't a program to show."""
        try:
            with open(path, encoding="utf-8", errors="replace") as f:
                part = re.split(r"^\[", f.read(), flags=re.M)
        except OSError:
            return None
        body = next((x for x in part if x.startswith("Desktop Entry]")), "")
        got = dict(re.findall(r"^([\w\[\]@.-]+)\s*=\s*(.*?)\s*$", body, re.M))
        if got.get("Type", "Application") != "Application" or "true" in (got.get("NoDisplay"), got.get("Hidden"), got.get("Terminal")) or not got.get("Exec") or not got.get("Name"):
            return None
        try:
            how = [x.replace("%%", "%") for x in shlex.split(got["Exec"]) if not re.fullmatch(r"%[a-zA-Z]|@@u?", x)]
        except ValueError:
            return None
        real = [x for i, x in enumerate(how) if not (x == "env" or x.endswith("/env")) and not re.match(r"\w+=", x)]
        if not real:
            return None
        seen = next((x for x in real[1:] if re.fullmatch(r"[A-Za-z][\w-]*(?:\.[\w-]+){2,}", x)), None) if os.path.basename(real[0]) == "flatpak" else os.path.basename(real[0])
        names = [got["Name"]] + [got[k] for k in ("Name[pt_BR]", "Name[pt]", "GenericName[pt_BR]") if got.get(k)]
        return {"names": list(dict.fromkeys(names)), "how": how, "seen": seen or got["Name"]}

    def app(self, name):
        """The installed program that a name means, None when there is none."""
        want, all_ = plain(name).strip(), self.apps()
        for w in (want,) + ALSO.get(" ".join(words(want)), ()):
            hit = [a for a in all_ if w in [plain(n) for n in a["names"]]]
            if hit:
                return hit[0]
        hit = [a for a in all_ if words(want) and any(set(words(want)) <= set(words(n)) for n in a["names"])]
        if len(hit) > 1:
            raise Wrong(self.t("Há mais de um programa assim: %s. Qual?", "There's more than one program like that: %s. Which one?") % ", ".join(a["names"][0] for a in hit[:5]))
        return hit[0] if hit else None

    def running(self, a):
        """Whether the system lists the program among the running ones."""
        code, out = self.ask("ps", "-axo", "args=") if self.system == "Darwin" else self.ask("ps", "-eo", "args=")
        for line in out.splitlines():
            if self.system == "Darwin":
                if a["seen"] in line:
                    return True
            elif a["seen"] in [os.path.basename(x) for x in line.split()[:3]] or "." in a["seen"] and a["seen"] in line.split():
                return True
        return False

    def open_app(self, a):
        """Opens and only says that it opened after seeing it."""
        if self.system == "Darwin":
            code, said = self.ask("open", a["how"])
            if code:
                raise Wrong(self.t("O macOS não abriu %s: %s", "macOS didn't open %s: %s") % (a["names"][0], said.strip()[-200:]))
        else:
            try:
                self.start(a["how"])
            except OSError as e:
                raise Wrong(self.t("O sistema não abriu %s: %s", "The system didn't open %s: %s") % (a["names"][0], e.strerror or e))
        end = time.monotonic() + self.wait
        while True:
            if self.running(a):
                return True
            if time.monotonic() > end:
                return False
            self.pause(.3)

    def open_place(self, what):
        """An address or a folder, in the program that the person chose for it in the system."""
        code, said = self.ask("open" if self.system == "Darwin" else "xdg-open", what)
        if code == 127 and self.system != "Darwin":
            raise Wrong(self.t("Falta o xdg-open neste Linux. Instale o pacote xdg-utils e peça de novo.", "This Linux lacks xdg-open. Install the xdg-utils package and ask again."))
        if code and code != 124:        # some browsers only give the answer back when they close
            raise Wrong(self.t("O sistema não conseguiu abrir %s. %s", "The system couldn't open %s. %s") % (what, said.strip()[-200:]))

    # ---- the window of a program

    def screen(self, op, **more):
        o = json.dumps(dict(more, op=op))
        if self.system == "Darwin":
            code, said = self.ask("osascript", "-l", "JavaScript", os.path.join(HERE, "tela_mac.js"), o)
            r = self.parse(said)
        else:
            r = {"error": "missing"}
            for exe in dict.fromkeys((sys.executable, "/usr/bin/python3")):       # the library comes with the Python of the system
                code, said = self.ask(exe, os.path.join(HERE, "tela_linux.py"), o)
                r = self.parse(said)
                if r.get("error") != "missing":
                    break
        if code == 124:
            r = {"error": "slow"}
        if r.get("error"):
            raise Wrong(self.why(r))
        return r

    @staticmethod
    def parse(said):
        try:
            r = json.loads(said[said.index("{"):].strip())
            return r if isinstance(r, dict) else {"error": "system", "text": ""}
        except ValueError:
            return {"error": "automation" if "-1743" in said else "system", "text": said.strip()[-200:]}

    def why(self, r):
        e = r["error"]
        if e == "assistive":
            return self.t("O macOS ainda não deixou eu ler nem clicar em janelas. Em Ajustes do Sistema, Privacidade e Segurança, Acessibilidade, ligue o Terminal (ou o programa em que você abriu o Box Box) e peça de novo.",
                          "macOS hasn't let me read or click windows yet. In System Settings, Privacy & Security, Accessibility, turn on the Terminal (or the program where you opened Box Box) and ask again.")
        if e == "automation":
            return self.t("O macOS ainda não deixou eu falar com o System Events. Em Ajustes do Sistema, Privacidade e Segurança, Automação, ligue o System Events para o Terminal e peça de novo.",
                          "macOS hasn't let me talk to System Events yet. In System Settings, Privacy & Security, Automation, turn on System Events for the Terminal and ask again.")
        if e == "missing":
            return self.t("Para ler e clicar em janelas, falta a biblioteca de acessibilidade. No Ubuntu e no Debian: sudo apt install python3-gi gir1.2-atspi-2.0. No Fedora: sudo dnf install python3-gobject at-spi2-core.",
                          "To read and click windows, the accessibility library is missing. On Ubuntu and Debian: sudo apt install python3-gi gir1.2-atspi-2.0. On Fedora: sudo dnf install python3-gobject at-spi2-core.")
        return {"moved": self.t("a janela mudou desde a última leitura", "the window changed since the last reading"), "secret": self.t("esse campo é de senha: é você quem digita", "that is a password field: you type it"),
                "mute": self.t("esse item não aceita isso pela acessibilidade do sistema", "that item doesn't accept this through the system's accessibility"), "slow": self.t("a janela demorou demais para responder", "the window took too long to answer")}.get(e) or self.t("o sistema não respondeu: ", "the system didn't answer: ") + str(r.get("text") or "")

    def window(self, name):
        """The program whose window will be used, by the name that the system gives it."""
        all_, want = self.screen("apps")["apps"], plain(name).strip()
        a = self.app(name) if name else None
        for w in [want] + ([plain(n) for n in a["names"]] + [plain(a["seen"]).strip("/").replace(".app", "")] if a else []):
            hit = [x for x in all_ if plain(x) == w] or [x for x in all_ if len(w) > 2 and w in plain(x)]
            if hit:
                return hit[0]
        if not all_ and self.system != "Darwin":
            raise Wrong(self.t("Nenhum programa se descreve para a acessibilidade. Ligue-a uma vez com: gsettings set org.gnome.desktop.interface toolkit-accessibility true. Depois feche e abra os programas.",
                               "No program describes itself to accessibility. Turn it on once with: gsettings set org.gnome.desktop.interface toolkit-accessibility true. Then close and open the programs."))
        raise Wrong(self.t("“%s” não está aberto ou não se descreve para a acessibilidade.", "“%s” isn't open or doesn't describe itself to accessibility.") % name + (self.t(" Abertos: ", " Open: ") + ", ".join(all_[:12]) + "." if all_ else ""))

    def look(self, app):
        return self.screen("look", app=app)

    def act(self, op, screen, spot, text=""):
        return self.screen(op, app=screen["app"], title=screen["title"], path=spot["path"], kind=spot["kind"], name=spot["name"], text=text)
