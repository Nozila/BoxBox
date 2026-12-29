"""A conversa do Box Box leve: hora, contas, lembretes, listas, notas e as leituras do computador, em português e em inglês.

O que ele entende sozinho é resolvido aqui. O resto vai para uma IA que já esteja rodando neste mesmo computador, como o Ollama,
o LM Studio ou o llama.cpp. Nenhum outro endereço é aceito, então a conversa não sai daqui.
"""
import ast, datetime as dt, json, locale, operator, os, platform, re, subprocess, tempfile, threading, urllib.error, urllib.parse, urllib.request
from guarda import masked, plain

I = re.IGNORECASE
SMALL = {"um": 1, "uma": 1, "dois": 2, "duas": 2, "tres": 3, "três": 3, "quatro": 4, "cinco": 5, "seis": 6, "sete": 7, "oito": 8, "nove": 9, "dez": 10, "quinze": 15, "vinte": 20, "trinta": 30, "quarenta": 40,
         "a": 1, "an": 1, "one": 1, "two": 2, "three": 3, "four": 4, "five": 5, "six": 6, "seven": 7, "eight": 8, "nine": 9, "ten": 10, "fifteen": 15, "twenty": 20, "thirty": 30, "forty": 40}
WEEK = [("segunda", "monday"), ("terça|terca", "tuesday"), ("quarta", "wednesday"), ("quinta", "thursday"), ("sexta", "friday"), ("sábado|sabado", "saturday"), ("domingo", "sunday")]
MONTHS = "january february march april may june july august september october november december".split()
MESES = "janeiro fevereiro março abril maio junho julho agosto setembro outubro novembro dezembro".split()


def language():
    """The language of the system: pt or en."""
    said = os.environ.get("BOXBOX_LINGUA") or os.environ.get("LC_ALL") or os.environ.get("LC_MESSAGES") or os.environ.get("LANG") or ""
    if platform.system() == "Darwin" and not os.environ.get("BOXBOX_LINGUA"):
        try:
            said = subprocess.run(["defaults", "read", "-g", "AppleLocale"], stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=3, check=False).stdout.decode() or said
        except (OSError, subprocess.SubprocessError):
            pass
    return "pt" if said.lower().startswith("pt") else "en"


# ---- what is kept, in one file that only this user can read

def folder():
    home = os.path.expanduser("~")
    return os.path.join(home, "Library", "Application Support", "BoxBox") if platform.system() == "Darwin" else os.path.join(os.environ.get("XDG_CONFIG_HOME") or os.path.join(home, ".config"), "boxbox")


class Store:
    def __init__(self, path):
        self.path, self.lock = path, threading.RLock()
        self.data = {"talk": [], "marks": [], "shop": [], "notes": [], "guests": [], "moves": []}
        try:
            with open(path, encoding="utf-8") as f:
                got = json.load(f)
            for k in self.data:
                if isinstance(got.get(k), list):
                    self.data[k] = got[k]
        except FileNotFoundError:
            pass
        except (OSError, ValueError, AttributeError):       # never write over a file that could not be read
            try:
                os.replace(path, path + ".danificado")
            except OSError:
                pass

    def save(self):
        with self.lock:
            self.data["talk"] = self.data["talk"][-400:]
            where = os.path.dirname(self.path)
            os.makedirs(where, mode=0o700, exist_ok=True)
            n, new = tempfile.mkstemp(dir=where)            # made with permission for this user only
            try:
                with os.fdopen(n, "w", encoding="utf-8") as f:
                    json.dump(self.data, f, ensure_ascii=False, indent=1)
                    f.flush()
                    os.fsync(f.fileno())
                os.replace(new, self.path)
            except OSError:
                if os.path.exists(new):
                    os.unlink(new)
                raise


# ---- time as people say it

def _count(s):
    return int(s) if s.isdigit() else SMALL.get(s.lower())


NUMBER = r"(\d+|" + "|".join(sorted(SMALL, key=len, reverse=True)) + r")"
SPAN = re.compile(r"\b(?:(?:em|daqui a|daqui|in|for|de|por)\s+)?(?:(meia hora|half an hour)|" + NUMBER + r"\s+(segundos?|minutos?|min|horas?|h|dias?|semanas?|seconds?|secs?|minutes?|mins?|hours?|days?|weeks?)(\s+e meia|\s+and a half)?)\b", I)
CLOCK = re.compile(r"(?:\b(?:às|as|à|a|at|by)\s+)?\b(?:(meio[- ]dia|noon)|(meia[- ]noite|midnight)|(\d{1,2})(?:\s*(?:h|:)\s*(\d{2}))?\s*(am|pm|a\.m\.|p\.m\.)(?!\w)|(\d{1,2})\s*(?:horas?|h|:)\s*(\d{2})?(?!\w)|(?<=às )(\d{1,2})\b|(?<=at )(\d{1,2})\b(?!\s*[%/]))(?:\s+(?:da|in the)\s+(manhã|manha|tarde|noite|morning|afternoon|evening|night))?", I)


def seconds(m):
    if m.group(1):
        return 1800
    n, u = _count(m.group(2)), m.group(3).lower()
    each = 1 if u.startswith("s") and not u.startswith("sem") else 60 if u.startswith("min") else 3600 if u.startswith("h") else 86400 if u.startswith("d") else 604800
    return n * each + (each // 2 if m.group(4) else 0)


def when(s, now, exact=False):
    """The moment written in a sentence and the sentence without it. None when there is no moment. exact: 8 is never eight in the evening."""
    said, s = s, re.sub(r"\bhalf past (\d{1,2})\b", r"at \1:30", re.sub(r"\b(\d{1,2})(?: ?h| horas)? e meia\b(?! hora)", r"\1:30", s, flags=I), flags=I)
    m = SPAN.search(s)
    if m and seconds(m) > 0 and (re.match(r"em\b|daqui|in\b", m.group(0), I) or m.group(0).strip() == s.strip()):
        return now + dt.timedelta(seconds=seconds(m)), _cut(s, m)
    day, plain = None, s
    for word, days in ((r"depois de amanhã|depois de amanha|the day after tomorrow|day after tomorrow", 2), (r"amanhã|amanha|tomorrow", 1), (r"hoje|today", 0)):
        m = re.search(r"\b(?:%s)\b" % word, plain, I)
        if m:
            day, plain = now.date() + dt.timedelta(days=days), _cut(plain, m)
            break
    if day is None:
        for i, names in enumerate(WEEK):
            m = re.search(r"\b(?:na |no |on |next |this )*(?:%s)(?:-feira)?\b" % "|".join(names), plain, I)
            if m:
                day, plain = now.date() + dt.timedelta(days=(i - now.weekday() - 1) % 7 + 1), _cut(plain, m)
                break
    if day is None:
        m = re.search(r"\b(?:no |on )?(?:dia |the )?(\d{1,2}) (?:de |of )?(%s)\b|\b(?:on )?(%s) (\d{1,2})(?:st|nd|rd|th)?\b|\bdia (\d{1,2})(?:/(\d{1,2}))?\b" % ("|".join(MESES + MONTHS), "|".join(MONTHS)), plain, I)
        if m:
            name = (m.group(2) or m.group(3) or "").lower()
            d, month = int(m.group(1) or m.group(4) or m.group(5)), (MESES.index(name) if name in MESES else MONTHS.index(name)) + 1 if name else int(m.group(6)) if m.group(6) else None
            for k in range(13):
                y, mo = (now.year + (month < now.month or month == now.month and d < now.day), month) if month else (now.year + (now.month - 1 + k) // 12, (now.month - 1 + k) % 12 + 1)
                try:
                    day = dt.date(y, mo, d)
                except ValueError:
                    day = None
                if day and day >= now.date():
                    break
                if month:
                    break
            if day is None:
                return None
            plain = _cut(plain, m)
    m = CLOCK.search(plain)
    if not m and day is None:
        return None
    h, mi, sure = 9, 0, True
    if m:
        if m.group(1):
            h = 12
        elif m.group(2):
            h = 0
            if day is not None:
                day += dt.timedelta(days=1)
        else:
            h, mi = int(m.group(3) or m.group(6) or m.group(8) or m.group(9)), int(m.group(4) or m.group(7) or 0)
            half, part = (m.group(5) or "").lower(), (m.group(10) or "").lower()
            sure = exact or bool(half or part) or h > 12 or said == s and bool(re.search(r"\d\s*[h:]", m.group(0), I))     # "8h" and "8:30" are exact, "at 5" is not
            if half.startswith("p") and h < 12 or part in ("tarde", "noite", "afternoon", "evening", "night") and h < 12:
                h += 12
            elif half.startswith("a") and h == 12:
                h = 0
        if h > 23 or mi > 59:
            return None
        plain = _cut(plain, m)
    at = dt.datetime.combine(day or now.date(), dt.time(h, mi))
    if at <= now and (day is None or day == now.date()):    # "at 5", said at two in the afternoon, is five in the afternoon
        at += dt.timedelta(hours=12) if not sure and h < 12 and at + dt.timedelta(hours=12) > now else dt.timedelta(days=1)
    return at, plain


def _cut(s, m):
    return re.sub(r"\s{2,}", " ", s[:m.start()] + " " + s[m.end():]).strip(" ,.")


# ---- arithmetic, without running anything the person wrote

OPS = {ast.Add: operator.add, ast.Sub: operator.sub, ast.Mult: operator.mul, ast.Div: operator.truediv, ast.USub: operator.neg, ast.UAdd: operator.pos}


def solve(s, en):
    s = s.lower().strip(" ?=.")
    s = re.sub(r"^(?:quanto (?:é|e|dá|da)|quanto fica|calcula|calcule|what is|what's|how much is|calculate)\s+", "", s)
    s = re.sub(r"(?<=\d)[.](?=\d{3}(?!\d))", "", s).replace(",", ".") if not en else re.sub(r"(?<=\d),(?=\d{3}(?!\d))", "", s)
    s = re.sub(r"([\d.]+)\s*%\s*(?:de|of)\s*", r"(\1/100)*", s)
    for a, b in ((r"\bvezes\b|\btimes\b|(?<=\d)\s*x\s*(?=\d)|×", "*"), (r"\bdividido por\b|\bdivided by\b|÷", "/"), (r"\bmais\b|\bplus\b", "+"), (r"\bmenos\b|\bminus\b|−", "-")):
        s = re.sub(a, b, s)
    if len(s) > 120 or not re.fullmatch(r"[\d\s.()+\-*/]+", s) or not re.search(r"\d\s*\)*\s*[+\-*/]", s) or "**" in s or "//" in s:
        return None

    def go(n):
        if isinstance(n, ast.Expression):
            return go(n.body)
        if isinstance(n, ast.Constant) and isinstance(n.value, (int, float)):
            return n.value
        if isinstance(n, ast.BinOp) and type(n.op) in OPS:
            return OPS[type(n.op)](go(n.left), go(n.right))
        if isinstance(n, ast.UnaryOp) and type(n.op) in OPS:
            return OPS[type(n.op)](go(n.operand))
        raise ValueError
    try:
        v = round(go(ast.parse(re.sub(r"\b0+(?=\d)", "", s), mode="eval")), 6)
    except (ValueError, SyntaxError, ZeroDivisionError, OverflowError, RecursionError):
        return None
    return figure(v, en)


def figure(v, en, digits=6):
    t = ("{:,.%df}" % digits).format(v)
    t = t.rstrip("0").rstrip(".") if "." in t else t
    return t if en else t.replace(",", "~").replace(".", ",").replace("~", ".")


# ---- an AI of this same computer

class Local:
    """Only addresses of this computer. A redirect is refused, so that none of them can send the conversation elsewhere."""
    PLACES = ("http://127.0.0.1:11434", "http://127.0.0.1:1234", "http://127.0.0.1:8080")

    def __init__(self, place=None):
        place = place or os.environ.get("BOXBOX_IA")
        if place and not self.near(place):
            raise ValueError("A IA precisa estar neste computador, como http://127.0.0.1:11434 / The AI must be on this computer")
        self.places, self.model, self.at = (place.rstrip("/"),) if place else self.PLACES, os.environ.get("BOXBOX_MODELO"), None

        class Stay(urllib.request.HTTPRedirectHandler):
            def redirect_request(self, *a):
                return None
        self.web = urllib.request.build_opener(urllib.request.ProxyHandler({}), Stay)

    @staticmethod
    def near(place):
        u = urllib.parse.urlsplit(place)
        return u.scheme == "http" and u.hostname in ("127.0.0.1", "localhost", "::1") and not u.username

    def ask(self, path, body=None, wait=3):
        q = urllib.request.Request(path, None if body is None else json.dumps(body).encode("utf-8"), {"Content-Type": "application/json"})
        with self.web.open(q, timeout=wait) as r:
            return json.loads(r.read(4 << 20).decode("utf-8"))

    def find(self):
        """The name of the model that will answer, or None."""
        for place in self.places:
            try:
                names = [m["id"] for m in self.ask(place + "/v1/models")["data"]]
            except (OSError, ValueError, KeyError, TypeError):
                continue
            names = [n for n in names if "embed" not in n.lower()]
            if names:
                self.at = place
                return self.model if self.model in names else names[0]
        self.at = None
        return None

    def say(self, model, messages):
        r = self.ask(self.at + "/v1/chat/completions", {"model": model, "messages": messages, "max_tokens": 900, "temperature": 0.5}, 240)
        return re.sub(r"<think>.*?</think>", "", r["choices"][0]["message"]["content"] or "", flags=re.S).strip()


def notify(title, body):
    """A notice of the system. The text goes as an argument, never inside a command."""
    how = ["osascript", "-e", "on run argv", "-e", "display notification (item 2 of argv) with title (item 1 of argv) sound name \"Glass\"", "-e", "end run", title, body] if platform.system() == "Darwin" else ["notify-send", "--app-name=Box Box", "--", title, body]
    try:
        return subprocess.run(how, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=8, check=False).returncode == 0
    except (OSError, subprocess.SubprocessError):
        return False


# ---- the conversation

class Mind:
    def __init__(self, store, readings, lang=None, ai=None, tell=notify, clock=dt.datetime.now):
        self.store, self.readings, self.lang, self.ai, self.tell, self.clock = store, readings, lang or language(), ai, tell, clock
        self.agent = None       # who acts on the computer, when there is one

    def t(self, pt, en):
        return en if self.lang == "en" else pt

    def moment(self, at):
        now, h = self.clock(), "%d:%02d" % (at.hour, at.minute)
        if self.lang == "en":
            h = "%d:%02d %s" % ((at.hour + 11) % 12 + 1, at.minute, "PM" if at.hour > 11 else "AM")
        days = (at.date() - now.date()).days
        if days == 0:
            return self.t("hoje às ", "today at ") + h
        if days == 1:
            return self.t("amanhã às ", "tomorrow at ") + h
        name = WEEK[at.weekday()]
        return (name[0].split("|")[0] + ", %d/%d às " % (at.day, at.month) if self.lang == "pt" else name[1].capitalize() + ", " + MONTHS[at.month - 1].capitalize() + " %d at " % at.day) + h

    # everything below answers with a text, or None when the sentence is not of that kind

    def add(self, text, mine=False):
        with self.store.lock:
            self.store.data["talk"].append({"mine": mine, "text": text, "time": self.clock().isoformat(timespec="seconds")})
            self.store.save()

    def said(self, text, near=True):
        """One turn of the conversation, kept in the file. near: written on this computer, the only place that may ask for something to be done on it."""
        text = str(text).strip()[:4000]
        before = list(self.store.data["talk"][-10:])
        if self.agent and self.agent.state()["busy"]:
            answer = self.agent.heard(text, near)
            if answer is not None:
                self.add(masked(text), True)
                return self.closing(answer)
        with self.store.lock:
            answer = self.rules(text)
        job = self.agent.plan(text) if self.agent and answer is None else None
        self.add(masked(text) if job else text, True)
        if job and not near:
            answer = self.t("Mexer no computador eu só faço quando o pedido é escrito nele. Daqui, eu respondo, lembro e posso parar o que estiver fazendo.", "I only act on the computer when the request is written on it. From here, I answer, remind and can stop what I'm doing.")
        elif job:
            return self.closing(self.agent.begin(text, job))
        if answer is None:
            answer = self.free(text, before)
        self.add(answer)
        return answer

    def closing(self, answer):
        """Writes the answer of the agent, and only then lets it write by itself."""
        self.add(answer)
        self.agent.loose()
        return answer

    def rules(self, text):
        s = re.sub(r"^(?:(?:box box|por favor|please|hey|ei|oi)[, ]+)+(?=\w)", "", text.strip(), flags=I).strip(" .!?")
        for f in (self.reminder, self.lists, self.notes, self.clockwork, self.computer):
            r = f(s)
            if r is not None:
                return r
        r = solve(s, self.lang == "en")
        if r is not None:
            return s.strip() + " = " + r if not re.match(r"quanto|what|how|calc", s, I) else r
        if re.fullmatch(r"ajuda|help|o que (?:você|voce|vc) (?:sabe fazer|faz)|what can you do", s, I):
            return self.t("Sozinho, eu entendo:\n• me lembra de ligar para a Ana amanhã às 15h\n• timer de 10 minutos\n• todo dia às 8h, tomar o remédio\n• põe leite e pão na lista\n• anota que o cabo tem 2 metros\n• qual a temperatura, quanto de memória está em uso\n• 15% de 340\nNo computador, com o seu sim quando algo muda:\n• abre a calculadora, abre o youtube, pesquisa receita de bolo no google\n• acha o arquivo contrato, o que tem nos downloads, organiza os downloads\n• move contrato.pdf para documentos, apaga o arquivo rascunho.txt (vai para a Lixeira), desfaz\n• confere as permissões\nCom uma IA rodando neste computador, respondo o resto também e uso janelas, como: abre o Notas e escreve a lista da festa.",
                          "By myself, I understand:\n• remind me to call Ana tomorrow at 3 pm\n• timer for 10 minutes\n• every day at 8 am, take the medicine\n• add milk and bread to the list\n• note that the cable is 2 meters long\n• what's the temperature, how much memory is in use\n• 15% of 340\nOn the computer, with your yes when something changes:\n• open the calculator, open youtube, search cake recipe on google\n• find the file contract, what's in downloads, tidy up downloads\n• move contract.pdf to documents, delete the file draft.txt (it goes to the Trash), undo\n• check permissions\nWith an AI running on this computer, I answer the rest too and use windows, like: open Notes and write the party list.")
        if re.fullmatch(r"oi|olá|ola|e aí|bom dia|boa tarde|boa noite|hi|hello|hey|good (?:morning|afternoon|evening)", s, I):
            return self.t("Oi. O que você precisa?", "Hi. What do you need?")
        if re.fullmatch(r"(?:muito )?obrigad[oa]|valeu|thanks|thank you", s, I):
            return self.t("De nada.", "You're welcome.")
        return None

    def mark(self, text, at, repeat=False):
        self.store.data["marks"].append({"text": text, "at": at.isoformat(timespec="seconds"), "daily": repeat})
        self.store.data["marks"].sort(key=lambda m: m["at"])

    def reminder(self, s):
        now = self.clock()
        marks = self.store.data["marks"]
        if re.fullmatch(r"(?:(?:quais (?:são|sao) )?(?:os )?meus lembretes|lembretes|(?:what are |show )?my reminders|reminders)", s, I):
            if not marks:
                return self.t("Nenhum lembrete marcado.", "No reminders set.")
            return "\n".join("• " + m["text"] + ", " + (self.t("todo dia às ", "every day at ") + self.moment(dt.datetime.fromisoformat(m["at"])).split(self.t(" às ", " at "))[-1] if m["daily"] else self.moment(dt.datetime.fromisoformat(m["at"]))) for m in marks)
        m = re.match(r"(?:cancela|cancele|apaga|apague|remove|tira|cancel|delete|remove) (?:o |os |the |my |meu |meus )?(?:(todos os lembretes|all reminders|lembretes|reminders)|timer|(?:lembrete|reminder)(?: (?:de |do |da |to |about |for )?(.+))?)$", s, I)
        if m:
            if m.group(1):
                n = len(marks)
                marks.clear()
                return self.t("Apaguei %d lembrete(s)." % n, "Deleted %d reminder(s)." % n) if n else self.t("Nenhum lembrete marcado.", "No reminders set.")
            want = (m.group(2) or ("timer" if "timer" in s.lower() else "")).lower()
            hit = [x for x in marks if want in x["text"].lower()]
            if len(hit) == 1 or hit and want:
                marks.remove(hit[0])
                return self.t("Cancelei: ", "Canceled: ") + hit[0]["text"] + "."
            return self.t("Não achei esse lembrete.", "I couldn't find that reminder.") if not hit else self.t("Qual deles? ", "Which one? ") + ", ".join(x["text"] for x in hit) + "."
        m = re.match(r"(?:(?:cria|crie|bota|põe|poe|coloca|inicia|set|start|create)(?: um| a)? )?(?:timer|temporizador)(?: (?:de|para|for|of))?\s+(.+)$", s, I) or re.match(r"(?:set |start )?(?:a )?(" + NUMBER + r"[ -](?:minutes?|hours?|seconds?)) timer$", s, I)
        if m:
            span = SPAN.search(m.group(1).replace("-", " "))
            if not span or not 0 < seconds(span) <= 7 * 86400:
                return self.t("De quanto tempo? Por exemplo: timer de 10 minutos.", "For how long? For example: timer for 10 minutes.")
            at = now + dt.timedelta(seconds=seconds(span))
            self.mark("Timer", at)
            return self.t("Timer ligado. Toca ", "Timer set. It rings ") + self.moment(at) + "."
        m = re.match(r"(?:todo dia|todos os dias|every day|daily)\b[, ]*(.+)$", s, I)
        if m:
            got = when(m.group(1), now, True)
            what = got and self.what(got[1])
            if not got or not what:
                return self.t("A que horas, e o quê? Por exemplo: todo dia às 8h, tomar o remédio.", "What time, and what? For example: every day at 8 am, take the medicine.")
            self.mark(what, got[0], True)
            return self.t("Marcado para todo dia: ", "Set for every day: ") + what + ". " + self.t("O primeiro é ", "The first is ") + self.moment(got[0]) + "."
        m = re.match(r"(?:(?:me )?(?:lembra|lembre|lembrar|avisa|avise)(?:-me| me)?|remind me|wake me up|me acorda|me acorde)\b\s*(.*)$", s, I)
        if m:
            wake = re.match(r"wake|me acord", s, I)
            got = when(m.group(1), now, bool(wake))
            what = self.t("Acordar", "Wake up") if wake else self.what(got[1] if got else m.group(1))
            if not got:
                return self.t("Quando? Escreva tudo junto, como: me lembra de ligar para a Ana amanhã às 15h.", "When? Write it all together, like: remind me to call Ana tomorrow at 3 pm.")
            if not what:
                return self.t("Lembrar de quê?", "Remind you of what?")
            self.mark(what, got[0])
            return self.t("Combinado, ", "Done, ") + self.moment(got[0]) + ": " + what + "."
        return None

    @staticmethod
    def what(s):
        s = re.sub(r"^(?:de|que|para|pra|to|about|that|me lembra de|remind me to)\s+", "", s.strip(" ,.:"), flags=I)
        s = re.sub(r"\s+(?:às|as|at|on|in|em|no|na|by)$", "", s, flags=I).strip(" ,.:")
        return s[:1].upper() + s[1:280]

    def lists(self, s):
        shop = self.store.data["shop"]
        of = r"(?: (?:de compras|do mercado))?"
        m = re.match(r"(?:põe|poe|coloca|coloque|bota|adiciona|adicione|add|put) (.+?) (?:na|à|a|to|on) (?:minha |the |my )?(?:lista%s|(?:shopping |grocery )?list)$" % of, s, I)
        if m:
            new = [x.strip() for x in re.split(r",\s*(?:e |and )?|\s+(?:e|and)\s+", m.group(1), flags=I) if x.strip()]
            fresh = [x[:80] for x in new if x.lower() not in [y.lower() for y in shop]]
            if len(shop) + len(fresh) > 200:
                return self.t("A lista está cheia.", "The list is full.")
            shop.extend(fresh)
            return self.t("Na lista: ", "On the list: ") + ", ".join(fresh) + "." if fresh else self.t("Já estava na lista.", "It was already on the list.")
        m = re.match(r"(?:tira|tire|remove|remova|risca|comprei|take|cross|remove|delete) (.+?)(?: (?:da|off|from) (?:minha |the |my )?(?:lista%s|(?:shopping |grocery )?list))$" % of, s, I)
        if m:
            hit = [x for x in shop if x.lower() == m.group(1).lower()] or [x for x in shop if m.group(1).lower() in x.lower()]
            if not hit:
                return self.t("Não achei isso na lista.", "I couldn't find that on the list.")
            shop.remove(hit[0])
            return self.t("Risquei ", "Crossed off ") + hit[0] + "."
        if re.fullmatch(r"(?:limpa|limpe|apaga|esvazia|clear|empty) (?:a |minha |the |my )?(?:lista%s|(?:shopping |grocery )?list)" % of, s, I):
            shop.clear()
            return self.t("Lista vazia.", "The list is empty.")
        if re.fullmatch(r"(?:(?:o que (?:tem|está) na|qual (?:é )?a|mostra a|lê a|what's on|show|what is on)? ?(?:minha |a |the |my )?(?:lista%s|(?:shopping |grocery )?list))" % of, s, I):
            return "\n".join("• " + x for x in shop) if shop else self.t("A lista está vazia.", "The list is empty.")
        return None

    def notes(self, s):
        notes = self.store.data["notes"]
        m = re.match(r"(?:anota|anote|guarda|guarde|note|write down|remember)(?: que| isso| that| this)?:?\s+(.+)$", s, I)
        if m:
            if len(notes) >= 500:
                return self.t("Já são 500 notas. Apague alguma antes.", "There are already 500 notes. Delete one first.")
            notes.append(m.group(1)[:1000])
            return self.t("Anotado: ", "Noted: ") + m.group(1)[:1000] + "."
        if re.fullmatch(r"(?:(?:quais (?:são|sao) )?(?:as )?minhas notas|notas|(?:show )?my notes|notes)", s, I):
            return "\n".join("• " + x for x in notes[-30:]) if notes else self.t("Nenhuma nota ainda.", "No notes yet.")
        m = re.match(r"(?:apaga|apague|remove|delete) (?:a |the )?(?:nota|note)(?: (?:do|da|de|sobre|about|on))? (.+)$", s, I)
        if m:
            hit = [x for x in notes if m.group(1).lower() in x.lower()]
            if len(hit) != 1:
                return self.t("Não achei essa nota.", "I couldn't find that note.") if not hit else self.t("Há %d notas assim. Diga mais palavras dela." % len(hit), "There are %d notes like that. Say more of its words." % len(hit))
            notes.remove(hit[0])
            return self.t("Apaguei: ", "Deleted: ") + hit[0]
        return None

    def clockwork(self, s):
        now = self.clock()
        if re.fullmatch(r"que horas (?:são|sao)(?: agora)?|what time is it(?: now)?|what's the time", s, I):
            return self.moment(now).split(self.t(" às ", " at "))[-1] + "."
        if re.fullmatch(r"que dia (?:é|e) hoje|what day is (?:it|today)|what's (?:the|today's) date", s, I):
            name = WEEK[now.weekday()]
            return self.t(name[0].split("|")[0].capitalize() + ", %d de %s de %d." % (now.day, MESES[now.month - 1], now.year), name[1].capitalize() + ", " + MONTHS[now.month - 1].capitalize() + " %d, %d." % (now.day, now.year))
        return None

    def computer(self, s):
        p = " " + s.lower() + " "
        if not re.match(r" (?:qual|quanto|quanta|quantos|como|tá|ta|está|what|what's|how|is|temperatura|temperature|uso|usage|mem[oó]ria|memory|status|ram|cpu|gpu) ", p) or len(p) > 90:
            return None
        ram, heat, use, all_ = re.search(r"mem[oó]ria| ram |memory", p), re.search(r"temperatura|quente|temperature|\bhot\b|\bheat\b", p), re.search(r" uso | usage |usando|processador|processor| cpu | gpu |placa|graphics", p), re.search(r"como (?:está|ta|tá|vai) o (?:computador|pc|mac|notebook)|status|how is (?:my|the) (?:computer|pc|mac|laptop)", p)
        if not (ram or heat or use or all_):
            return None
        r = self.readings()
        if not r:
            return self.t("Ainda estou fazendo a primeira leitura.", "I'm still taking the first reading.")
        en, out, num = self.lang == "en", [], lambda v, d=0: figure(v, self.lang == "en", d)
        if heat or use or all_:
            for name, x in [(self.t("Processador", "Processor"), r["cpu"])] + [(g["name"], g) for g in r["gpus"]]:
                bits = ([num(x["temp"]) + " °C"] if x.get("temp") is not None else [self.t("sem leitura de temperatura", "no temperature reading")] if heat else []) + ([num(x["use"]) + self.t("% de uso", "% in use")] if x.get("use") is not None else [])
                if bits:
                    out.append(name + ": " + ", ".join(bits) + ".")
        if (ram or all_) and r["ram"]["total"]:
            out.append(self.t("Memória: %s de %s GB em uso.", "Memory: %s of %s GB in use.") % (num(r["ram"]["used"], 1), num(r["ram"]["total"], 1)))
        return "\n".join(out) or self.t("Este sistema não informa isso.", "This system doesn't report that.")

    def free(self, text, before):
        model = self.ai.find() if self.ai else None
        if not model:
            return self.t("Isso eu só respondo com uma IA rodando neste computador. Abra o Ollama, o LM Studio ou o llama.cpp e pergunte de novo. Para ver o que faço sozinho, escreva “ajuda”.", "I can only answer that with an AI running on this computer. Open Ollama, LM Studio or llama.cpp and ask again. To see what I do by myself, type “help”.")
        with self.store.lock:
            d = self.store.data
            know = {"agora": self.clock().strftime("%Y-%m-%d %H:%M, %A"), "leituras": self.readings(), "lembretes": d["marks"][:20], "lista": d["shop"][:40], "notas": d["notes"][-20:]}
        system = self.t("Você é o Box Box, o assistente deste computador. Responda em português do Brasil, direto e curto, sem travessão. ", "You are Box Box, the assistant of this computer. Answer in English, direct and short. ") + self.t("Nesta resposta você não mexe no computador nem acessa a internet: nunca diga que abriu, enviou ou mudou algo. Se pedirem isso, sugira escrever o pedido começando pela ação, como: abre a calculadora. Não invente números. O que você sabe: ", "In this answer you don't act on the computer or reach the internet: never say that you opened, sent or changed something. If asked to, suggest writing the request starting with the action, like: open the calculator. Never make up numbers. What you know: ") + json.dumps(know, ensure_ascii=False)
        try:
            return self.honest(self.ai.say(model, [{"role": "system", "content": system}] + [{"role": "user" if l["mine"] else "assistant", "content": l["text"][:1500]} for l in before] + [{"role": "user", "content": text}])) or self.t("A IA respondeu vazio. Tente de outro jeito.", "The AI gave an empty answer. Try another way.")
        except (OSError, ValueError, KeyError, IndexError, TypeError):
            return self.t("A IA deste computador não respondeu. Veja se ela ainda está aberta.", "This computer's AI didn't answer. Check that it's still open.")

    def honest(self, said):
        """An answer of the AI is only words. If it says that it did something, the person is told that it did not."""
        if re.search(r"^(?:pronto|feito|done)\b|\b(?:abri|enviei|mandei|apaguei|movi|cliquei|instalei|i(?:'ve| have)? (?:opened|sent|deleted|moved|clicked|installed))\b", plain(said)):
            return said + self.t("\n(Nada foi feito no computador nesta resposta.)", "\n(Nothing was done on the computer in this answer.)")
        return said

    def ring(self):
        """Rings what is due. What came while this was closed rings now, with the hour it was meant for."""
        now, due = self.clock(), []
        with self.store.lock:
            marks = self.store.data["marks"]
            for m in list(marks):
                at = dt.datetime.fromisoformat(m["at"])
                if at > now:
                    continue
                late = (now - at).total_seconds() > 300
                due.append(m["text"] + (" (" + self.t("era ", "it was for ") + self.moment(at) + ")" if late and (now.date() - at.date()).days == 0 else ""))
                marks.remove(m)
                if m["daily"]:
                    while at <= now:
                        at += dt.timedelta(days=1)
                    self.mark(m["text"], at, True)
            for t in due:
                self.store.data["talk"].append({"mine": False, "text": self.t("Lembrete: ", "Reminder: ") + t, "time": now.isoformat(timespec="seconds")})
            if due:
                self.store.save()
        for t in due:
            self.tell("Box Box", t)
        return due
