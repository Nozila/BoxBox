"""Quem pode entrar na página: este computador, com o endereço que o programa abre, e os celulares conectados por código.

O celular chega pela rede particular do Tailscale, que a pessoa instala e onde ela entra. Nada fica aberto na internet nem no Wi-Fi.
"""
import hashlib, hmac, json, re, secrets, shutil, subprocess, threading, time

LETTERS, FAR = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 8443     # not 443, so that nothing already published there is replaced


def print_of(key):
    return hashlib.sha256(key.encode("ascii", "replace")).hexdigest()


class Door:
    def __init__(self, store, clock=time.time):
        self.store, self.clock, self.lock = store, clock, threading.Lock()
        self.once, self.code, self.until, self.uses, self.wrong, self.calm, self.name = secrets.token_urlsafe(24), None, 0, 0, 0, 0, None

    def known(self, cookie):
        m = re.search(r"(?:^|;\s*)boxbox=([\w-]{43})(?:;|$)", cookie or "")
        if not m:
            return False
        p = print_of(m.group(1))
        with self.store.lock:
            return any(hmac.compare_digest(p, g.get("print", "")) for g in self.store.data["guests"])

    def let(self, who, near):
        key = secrets.token_urlsafe(32)
        with self.store.lock:
            guests = self.store.data["guests"]
            guests.append({"print": print_of(key), "who": who[:60], "near": near, "since": int(self.clock())})
            for kind in (True, False):                      # each kind has its own limit: phones never push this computer out
                own = [g for g in guests if g.get("near") == kind]
                for g in own[:-12]:
                    guests.remove(g)
            self.store.save()
        return key

    def first(self, token):
        """The address that the program opens works one time."""
        with self.lock:
            if not self.once or not hmac.compare_digest(self.once.encode(), (token or "").encode("utf-8", "replace")):
                return None
            self.once = None
        return self.let("este computador", True)

    def fresh(self):
        with self.lock:
            self.code, self.until, self.uses = "".join(secrets.choice(LETTERS) for _ in range(8)), self.clock() + 900, 3
            return self.code[:4] + "-" + self.code[4:]

    def pair(self, code, who):
        """The key of a new phone, or why not: "calm" after many wrong tries, "old", "wrong"."""
        code = re.sub("[^A-Z0-9]", "", str(code).upper())
        with self.lock:
            if self.clock() < self.calm:
                return None, "calm"
            if not self.code or self.clock() > self.until or self.uses < 1:
                return None, "old"
            if not hmac.compare_digest(code.encode(), self.code.encode()):
                self.wrong += 1
                if self.wrong >= 6:
                    self.wrong, self.calm = 0, self.clock() + 300
                return None, "wrong"
            self.wrong, self.uses = 0, self.uses - 1
        return self.let(who, False), None

    def forget(self):
        with self.store.lock:
            guests = self.store.data["guests"]
            n = len([g for g in guests if not g.get("near")])
            guests[:] = [g for g in guests if g.get("near")]
            self.store.save()
        return n


def tailscale(*args):
    exe = shutil.which("tailscale") or shutil.which("tailscale", path="/Applications/Tailscale.app/Contents/MacOS:/usr/local/bin:/opt/homebrew/bin")
    if not exe:
        return None
    try:
        r = subprocess.run([exe, *args], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=25, check=False)
        return r.returncode, r.stdout.decode("utf-8", "replace")
    except (OSError, subprocess.SubprocessError):
        return 1, ""


def share(port, ask=tailscale):
    """Puts the page on the person's private network. Answers the name of this computer there, or None and what is missing."""
    r = ask("status", "--json")
    if r is None:
        return None, "missing"
    try:
        o = json.loads(r[1][r[1].index("{"):])
        name = (o.get("Self") or {}).get("DNSName", "").rstrip(".").lower()
    except (ValueError, AttributeError):
        return None, "stopped"
    if o.get("BackendState") != "Running" or not name:
        return None, "login" if "Login" in str(o.get("BackendState")) else "stopped"
    code, said = ask("serve", "--bg", "--https=%d" % FAR, "http://127.0.0.1:%d" % port)
    link = re.search(r"https://login\.tailscale\.com/\S+", said)
    if link:
        return None, link.group(0)
    return (name + ":%d" % FAR, None) if code == 0 else (None, "refused")


def hide(ask=tailscale):
    ask("serve", "--https=%d" % FAR, "off")
