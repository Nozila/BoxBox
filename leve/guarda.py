"""O que o agente pode fazer sozinho, o que precisa do sim da pessoa e o que fica só com ela. As mesmas regras do Box Box do Windows.

Nada aqui depende da IA: ela só sugere o passo, e quem decide é este arquivo.
"""
import re, unicodedata, urllib.parse

GO, ASK, NO = "go", "ask", "no"


def plain(s):
    """Small letters without accents, to compare."""
    return "".join(c for c in unicodedata.normalize("NFD", str(s or "").lower()) if not unicodedata.combining(c))


def words(s):
    return re.findall(r"\w+", plain(s))


MONEY = r"\b(?:comprar|compre|buy|pagar|pague|pay|finalizar (?:a )?(?:compra|pedido)|fechar (?:a )?(?:compra|pedido)|fazer (?:o )?pedido|place (?:your )?order|checkout|check out|purchase|pix|transferir|transferencia|transfer|apostar|bet|doar|donate|contratar|recarregar|alugar|rent|order now|pedir agora)\b"
RISKY = (r"\b(?:enviar|envie|envia|send|publicar|publica|postar|publish|post|responder a todos|reply all|excluir|exclui|apagar|deletar|delete|remover|remove|descartar|discard|esvaziar|empty|formatar|format|erase|redefinir|restaurar|reset|"
         r"desinstalar|uninstall|instalar|install|obter|get|atualizar|update|upgrade|executar|run|permitir|allow|autorizar|authorize|conceder|grant|aceitar|aceito|accept|concordar|concordo|agree|assinar|subscribe|inscrever|cadastrar|criar conta|sign up|register|"
         r"sair da conta|encerrar sessao|sign out|log ?out|bloquear|block|denunciar|report|compartilhar|share|ligar para|chamar|call|desligar|reiniciar|shut ?down|restart|salvar senha|confirmar|confirm|submit|unfollow|deixar de seguir|entrar com|continuar com|sign in with|continue with|mover para o lixo|move to trash|substituir|replace|nao salvar|don.t save)\b")
VAULT = (r"\b(?:bitwarden|1password|keepass|keepassxc|lastpass|dashlane|nordpass|proton pass|acesso as chaves|keychain access|keychain|passwords|senhas(?: e chaves)?|passwords and keys|seahorse|kwallet\w*|autenticador|authenticator|terminal|iterm2?|warp|konsole|xterm|gnome-terminal\w*|"
         r"kitty|alacritty|wezterm|ghostty|tilix|terminator|ptyxis|kgx|console|editor de script|script editor|automator|privacidade e seguranca|privacy (?:&|and) security|securityagent|polkit\w*|pkexec|authentication required|autenticacao necessaria|dconf editor|utilitario de disco|disk utility|gparted)\b")
BANK = (r"(?:itau|bradesco|santander|nubank|caixa\.gov|bb\.com\.br|bancodobrasil|bancointer|inter\.co|c6bank|btgpactual|sicredi|sicoob|safra\.com|neon\.com|agibank|pagbank|pagseguro|picpay|mercadopago|paypal|stripe|wise\.com|xpi\.com|rico\.com|clear\.com|avenue\.us|"
        r"binance|coinbase|kraken|bybit|mercadobitcoin|foxbit|metamask|bet365|betano|blaze|accounts\.google|login\.microsoftonline|appleid\.apple|account\.apple|gov\.br)")
BANK_TITLE = r"\b(?:itau|bradesco|santander|nubank|banco do brasil|banco inter|c6 bank|sicredi|sicoob|picpay|mercado pago|paypal|binance|coinbase|internet banking|bet365|betano|metamask)\b"
TALKS = r"\b(?:whatsapp|telegram|discord|teams|slack|messenger|instagram|gmail|outlook|signal|skype|mensagens|messages|imessage|direct|chat|e-?mail|mail|thunderbird|geary|evolution|linkedin|facebook|twitter)\b"
TALK_BOX = r"\b(?:mensagem|message|comentario|comment|resposta|responder|reply|assunto|corpo|status|publicacao|no que voce esta pensando|what.s happening|escreva algo)\b"
SCRIPT = r"\.(?:sh|bash|zsh|command|tool|app|pkg|mpkg|dmg|scpt|scptd|applescript|workflow|deb|rpm|appimage|run|flatpakref|flatpak|snap|desktop|py|pl|rb|js|jar|exe|msi|bat|cmd|ps1|vbs|iso)$"
PRIVATE = r"\b(?:senha|password|passcode|passphrase|pin|cvv|cvc|codigo de seguranca|security code|numero do cartao|card number|cartao de credito|credit card|token|codigo de verificacao|verification code|one.time code|cpf|rg|chave pix|chave de api|api key|frase de recuperacao|recovery phrase)\b"
BROWSERS = r"^(?:google[ -]chrome|chrome|chromium|safari|firefox|firefox web browser|brave|brave browser|microsoft[ -]edge|msedge|opera|vivaldi|arc|zen|zen browser|librewolf|epiphany|gnome web|web)(?:-\w+)?$"
KNOWN = {"google.com", "google.com.br", "youtube.com", "bing.com", "duckduckgo.com", "wikipedia.org", "spotify.com", "netflix.com", "github.com", "amazon.com.br", "mercadolivre.com.br", "reddit.com", "twitch.tv", "steampowered.com"}
CARD = r"(?<!\d)(?:\d[ .-]?){12,18}\d(?!\d)"

HIDDEN = r"(?i)\b(senhas?|passwords?|passcode|passphrase|pin|cvv|cvc|token|secret|api[ _-]?key|chave de api|c[oó]digo(?: de (?:seguran[cç]a|verifica[cç][aã]o|acesso|confirma[cç][aã]o))?|(?:security|verification|one-time|access|login) code)\b((?: (?:do|da|de|of|for) [\w ]{1,20}?)?(?:\s*[:=]\s*| é | e | is ))(?!\[oculto\])(\S+)"


def secret_file(name):
    return bool(re.search(r"senha|password|passwd|recovery|seed|carteira|wallet|\bchave|secret|credencia|credential|\bid_(?:rsa|ed25519|ecdsa)|\.(?:pem|key|p12|pfx|kdbx|keychain|env)$", plain(name)))


def masked(s):
    """The same text without what looks like a password, a code or a card. What is hidden here goes neither to the AI nor to a file."""
    s = re.sub(HIDDEN, lambda m: m.group(1) + m.group(2) + ("[oculto]" if re.match(r"senha|pass|token|secret|api|chave", plain(m.group(1))) or re.search(r"\d", m.group(3)) else m.group(3)), str(s or ""))
    return re.sub(CARD, "[oculto]", s)


def host(u):
    u = (u or "").strip()
    try:
        return (urllib.parse.urlsplit(u if re.match(r"[a-z][a-z0-9+.-]*://", u, re.I) else "https://" + u).hostname or "").lower()
    except ValueError:
        return ""


def site(h):
    p = h.split(".")
    n = 3 if len(p) > 2 and len(p[-1]) == 2 and len(p[-2]) <= 3 else 2
    return re.sub(r"^www\.", "", h) if len(p) <= n else ".".join(p[-n:])


def is_address(s):
    s = s.strip()
    return " " not in s and bool(re.match(r"https?://|www\.", s, re.I) or re.match(r"[\w-]+(?:\.[\w-]+)*\.[a-z]{2,}(?:[/?]|$)", s, re.I) and not re.search(SCRIPT, s, re.I))


def mine(text, request):
    """Every word of the text came from the request: nothing that was read is in it."""
    asked = set(words(request))
    return all(len(w) < 2 or w in asked or w in "https http www com br org net search results query watch html index q the de do da".split() for w in words(text))


def browser(app):
    return bool(re.match(BROWSERS, plain(app).strip()))


def shut(app, title, address, t):
    """Why this window is neither read nor touched, or None."""
    a, w, h = plain(app).strip(), plain(title), host(address) if address else ""
    if re.search(r"\bbox box\b", w):        # its own page has the yes button: only the person presses that
        return t("A página do Box Box é sua: eu não clico nela.", "The Box Box page is yours: I don't click on it.")
    if not browser(app) and re.search(VAULT, a + " | " + w):
        return t("Terminal, senhas e segurança do sistema ficam só com você.", "The terminal, passwords and system security stay with you.")
    if h and re.search(BANK, h) or re.search(BANK_TITLE, w) or re.search(BANK_TITLE, a):
        return t("Banco, pagamento, aposta e tela de login ficam só com você. Eu não leio nem mexo.", "Banks, payments, betting and sign-in pages stay with you. I don't read or touch them.")
    return None


def opening(what, request, t):
    """May this program, folder or address be opened? Answers the decision and why."""
    what = what.strip()
    if is_address(what):
        full = what if re.match(r"https?://", what, re.I) else "https://" + what
        why = shut("", "", full, t)
        if why:
            return NO, why
        u = urllib.parse.urlsplit(full)
        if u.username or not u.hostname:
            return NO, t("Esse endereço não faz sentido.", "That address makes no sense.")
        if re.search(SCRIPT, u.path, re.I) and not re.search(r"\.app$", u.path, re.I):
            return NO, t("Isso baixaria um programa. Se confiar na página, baixe você.", "That would download a program. If you trust the page, download it yourself.")
        sent = urllib.parse.unquote_plus(u.path + ("?" + u.query if u.query else ""))
        # an address can carry away what was read: long ones only go to places that were named or that everybody searches in
        near = site(u.hostname) in KNOWN or site(u.hostname).split(".")[0] in words(request)
        if (u.query or len(sent) > 40) and not mine(sent, request) or len(u.query) > 60 and not near:
            return ASK, t("Abrir %s e mandar para lá: %s?", "Open %s and send there: %s?") % (u.hostname, sent[:160])
        return GO, None
    if re.search(VAULT, plain(what)) or re.search(BANK_TITLE, plain(what)) or re.search(SCRIPT, what, re.I) or re.match(r"[a-z][a-z0-9+.-]+:", what, re.I) or re.search(r"[/\\%\"'`$;|&<>\n]", what) or what.startswith("-"):
        return NO, t("Isso eu não abro. Terminal, senhas, banco, instaladores e segurança ficam só com você.", "I don't open that. The terminal, passwords, banks, installers and security stay with you.")
    return GO, None


def acting(verb, spot, text, screen, written, t):
    """May this click, text or Enter be done on this window? spot: what is touched. written: the last text that was put in a field."""
    why = shut(screen["app"], screen["title"], screen.get("address"), t)
    if why:
        return NO, why
    name, shown = plain(spot["name"]), spot["name"][:60]
    if verb == "escrever":
        if spot.get("secret") or re.search(PRIVATE, name):
            return NO, t("Senha, código, documento e cartão é você quem digita.", "Passwords, codes, documents and cards are for you to type.")
        if re.search(CARD, text or "") or masked(text) != text:
            return NO, t("Isso parece uma senha, um código ou um cartão. É você quem digita.", "That looks like a password, a code or a card. You type it.")
        return GO, None
    if re.search(MONEY, name) and not (spot["kind"] in ("campo", "texto") or len(name) > 90):
        return NO, t("O último passo de uma compra ou pagamento é seu. Deixei tudo pronto até aqui.", "The last step of a purchase or payment is yours. I left everything ready up to here.")
    if verb == "enter":
        if spot.get("secret") or re.search(MONEY, plain(screen["title"])):
            return NO, t("Esse último passo é seu.", "That last step is yours.")
        if re.search(TALKS, plain(screen["title"] + " " + screen["app"] + " " + host(screen.get("address") or "").replace(".", " "))) or re.search(TALK_BOX, name):
            return ASK, t("Enter aqui pode enviar a mensagem: “%s”. Envio?", "Enter here may send the message: “%s”. Send it?") % (written or spot.get("value") or "")[:300]
        return GO, None
    if not name.strip():
        return ASK, t("Esse item não diz para que serve. Clico?", "That item doesn't say what it's for. Click it?")
    if spot["kind"] == "aba":
        return GO, None
    if len(name) < 90 and re.search(RISKY, name):
        return ASK, t("Clicar em “%s” em %s?", "Click “%s” in %s?") % (shown, screen["app"]) + (t(" O texto escrito foi: “%s”.", " The text written was: “%s”.") % written[:300] if written else "")
    if re.search(SCRIPT, name):
        return ASK, t("Isso abriria um programa baixado: %s. Abro?", "That would open a downloaded program: %s. Open it?") % shown
    return GO, None
