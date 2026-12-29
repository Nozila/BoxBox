"""Os arquivos da pessoa: achar, ler, organizar, mover, copiar, mudar o nome e mandar para a Lixeira. Nada é apagado de vez e nada é gravado por cima.

Só entra nas pastas comuns dela (Downloads, Mesa, Documentos, Imagens, Vídeos e Músicas). Atalhos para fora, itens ocultos e nomes de senha ficam de fora.
"""
import datetime as dt, os, platform, re, shutil, subprocess, time, urllib.parse, zipfile
from guarda import masked, plain, secret_file, words

FOLDERS = {"downloads": ("DOWNLOAD", "Downloads", r"downloads?|baixados"), "mesa": ("DESKTOP", "Desktop", r"mesa|area de trabalho|desktop"), "documentos": ("DOCUMENTS", "Documents", r"documentos|documents"),
           "imagens": ("PICTURES", "Pictures", r"imagens|fotos|pictures|photos"), "videos": ("VIDEOS", "Movies" if platform.system() == "Darwin" else "Videos", r"videos|filmes|movies"), "musicas": ("MUSIC", "Music", r"musicas?|music")}
KINDS = [("Imagens", "Pictures", "jpg jpeg png gif webp heic svg bmp tif tiff"), ("Vídeos", "Videos", "mp4 mov mkv avi webm m4v"), ("Músicas", "Music", "mp3 m4a flac wav ogg opus aac"), ("Planilhas", "Spreadsheets", "xls xlsx ods csv numbers"),
         ("Apresentações", "Slides", "ppt pptx odp key"), ("Documentos", "Documents", "pdf doc docx odt txt md rtf pages epub"), ("Compactados", "Archives", "zip rar 7z gz tgz xz bz2 tar"), ("Programas", "Programs", "dmg pkg deb rpm appimage exe msi iso flatpakref")]
TEXTS = "txt md csv tsv json xml html htm log ini cfg conf yaml yml toml srt tex rst".split()
HALF = (".crdownload", ".part", ".download", ".partial", ".tmp")


class Wrong(Exception):
    """What stopped it, already in the words that the person reads."""


class Files:
    def __init__(self, t, home=None, data=None, system=None, run=subprocess.run):
        self.t, self.home, self.system, self.run = t, os.path.realpath(home or os.path.expanduser("~")), system or platform.system(), run
        self.data = data or os.environ.get("XDG_DATA_HOME") or os.path.join(self.home, ".local", "share")
        self.places = {}
        dirs = {}
        if self.system == "Linux":
            try:
                with open(os.path.join(self.home, ".config", "user-dirs.dirs"), encoding="utf-8") as f:
                    dirs = dict(re.findall(r'^XDG_(\w+)_DIR="\$HOME/([^"]+)"', f.read(), re.M))
            except OSError:
                pass
        for k, (key, usual, _) in FOLDERS.items():
            p = os.path.realpath(os.path.join(self.home, dirs.get(key, usual)))
            if os.path.isdir(p) and p != self.home:
                self.places[k] = p

    # ---- where things are

    def which(self, s):
        """The common folder that a sentence names, or None."""
        s = plain(s)
        return next((k for k, v in FOLDERS.items() if re.search(r"\b(?:%s)\b" % v[2], s)), None)

    def folder(self, s, make=False):
        """A folder by its name or by a path from the home folder, like Documentos/Notas. Never outside the common folders."""
        parts = [x for x in re.split(r"[/\\]+", re.sub(r"^~/", "", s.strip(" ./\"'“”").replace(self.home, ""))) if x]
        if not parts or any(x.startswith(".") for x in parts):
            raise Wrong(self.t("Qual pasta? Por exemplo: Documentos/Notas.", "Which folder? For example: Documents/Notes."))
        k = next((k for k, v in FOLDERS.items() if re.fullmatch(v[2], plain(parts[0]).strip())), None)
        if k in self.places:
            p = self.down(self.places[k], parts[1:])
        else:
            hit = [os.path.join(d, x) for d in self.places.values() for x in self.names(d) if plain(x) == plain(parts[0]) and os.path.isdir(os.path.join(d, x))]
            if len(hit) != 1:
                raise Wrong(self.t("Não achei a pasta “%s”.", "I couldn't find the folder “%s”.") % s)
            p = self.down(hit[0], parts[1:])
        p = self.inside(p)
        if not os.path.isdir(p) and not make:
            raise Wrong(self.t("Não achei a pasta “%s”.", "I couldn't find the folder “%s”.") % s)
        return p

    def down(self, d, parts):
        """Goes into folders the way they were said. On Linux "contratos" and "Contratos" are two folders, and people don't say capital letters."""
        for x in parts:
            if not os.path.isdir(os.path.join(d, x)) and os.path.isdir(self.inside(d)):
                same = [y for y in self.names(d) if plain(y) == plain(x) and os.path.isdir(os.path.join(d, y))]
                if len(same) > 1:
                    raise Wrong(self.t("Há mais de uma pasta com esse nome: %s. Escreva como ela aparece.", "There is more than one folder with that name: %s. Write it as it appears.") % ", ".join(same))
                x = same[0] if same else x
            d = os.path.join(d, x)
        return d

    def inside(self, p):
        p = os.path.realpath(p)
        if not any(p == d or p.startswith(d + os.sep) for d in self.places.values()):
            raise Wrong(self.t("Só mexo em Downloads, Mesa, Documentos, Imagens, Vídeos e Músicas.", "I only touch Downloads, Desktop, Documents, Pictures, Videos and Music."))
        return p

    def names(self, d):
        try:
            return sorted(x for x in os.listdir(d) if not x.startswith("."))
        except PermissionError:
            raise Wrong(self.denied(d))
        except OSError:
            raise Wrong(self.t("Não consegui abrir a pasta %s.", "I couldn't open the folder %s.") % self.short(d))

    def denied(self, p):
        if self.system == "Darwin":
            return self.t("O macOS não deixou abrir %s. Em Ajustes do Sistema, Privacidade e Segurança, Arquivos e Pastas, libere o Terminal e peça de novo.", "macOS didn't let me open %s. In System Settings, Privacy & Security, Files and Folders, allow the Terminal and ask again.") % self.short(p)
        return self.t("O sistema não deixou abrir %s: essa conta não tem permissão.", "The system didn't let me open %s: this account has no permission.") % self.short(p)

    def short(self, p):
        return p[len(self.home) + 1:] if p.startswith(self.home + os.sep) else p

    def find(self, what, wait=6):
        """Files whose name has all the words, the newest first, and whether every folder was seen."""
        want = [w for w in words(re.sub(r"[_.\-]+", " ", what)) if w not in "o a os as de do da dos das um uma meu minha the my arquivo arquivos file files documento planilha chamado named".split()]
        out, end, whole, self.blocked = [], time.monotonic() + wait, True, []
        if not want:
            return out, whole
        for d in self.places.values():
            for at, inner, files in os.walk(d, onerror=lambda e: self.blocked.append(e.filename) if isinstance(e, PermissionError) else None):
                if time.monotonic() > end:
                    whole = False
                    break
                inner[:] = [x for x in inner if not x.startswith(".") and x != "node_modules" and not x.endswith((".app", ".photoslibrary"))]
                for f in files:
                    p = os.path.join(at, f)
                    if not f.startswith(".") and not os.path.islink(p) and set(want) <= set(words(re.sub(r"[_.\-]+", " ", f))) and p not in out:
                        out.append(p)
        return sorted(out, key=self.age, reverse=True), whole

    @staticmethod
    def age(p):
        try:
            return os.path.getmtime(p)
        except OSError:
            return 0

    def one(self, name):
        """The single file that a name or path means."""
        name = name.strip(" \"'“”")
        if re.search(r"[/\\]", name):
            parts = re.split(r"[/\\]+", name)
            p = self.inside(os.path.join(self.folder("/".join(parts[:-1])), parts[-1]))
            if os.path.isfile(p):
                return p
            raise Wrong(self.t("Não achei o arquivo “%s”.", "I couldn't find the file “%s”.") % name)
        hit, _ = self.find(name)
        same = [p for p in hit if plain(os.path.basename(p)) == plain(name)] or [p for p in hit if plain(os.path.splitext(os.path.basename(p))[0]) == plain(name)] or hit
        if not same and self.blocked:
            raise Wrong(self.denied(self.blocked[0]))
        if not same:
            raise Wrong(self.t("Não achei nenhum arquivo com “%s” no nome nas suas pastas.", "I found no file with “%s” in its name in your folders.") % name)
        if len(same) > 1:
            raise Wrong(self.t("Há %d arquivos assim. Diga qual, com a pasta:\n", "There are %d files like that. Say which one, with its folder:\n") % len(same) + "\n".join("• " + self.short(p) for p in same[:6]))
        return same[0]

    # ---- only looking

    @staticmethod
    def size(n):
        return "%.1f GB" % (n / 1073741824) if n >= 1 << 30 else "%d MB" % (n >> 20) if n >= 1 << 20 else "%d KB" % max(1, n >> 10)

    def found(self, what):
        hit, whole = self.find(what)
        if not hit and self.blocked:
            raise Wrong(self.denied(self.blocked[0]))
        if not hit:
            return self.t("Não achei nenhum arquivo com “%s” no nome nas suas pastas%s", "I found no file with “%s” in its name in your folders%s") % (what, "." if whole else self.t(", mas são muitas e parei no meio. Diga mais uma palavra do nome.", ", but there are many and I stopped halfway. Say one more word of the name."))
        return self.t("Achei:", "Found:") + "".join("\n• %s, %s, %s" % (self.short(p), self.size(os.path.getsize(p)), dt.date.fromtimestamp(self.age(p)).strftime(self.t("%d/%m/%Y", "%Y-%m-%d"))) for p in hit[:6]) + (self.t("\ne mais %d.", "\nand %d more.") % (len(hit) - 6) if len(hit) > 6 else "")

    def inventory(self, d, most=30):
        all_ = self.names(d)
        return (self.short(d) + ": " + (self.t("vazia", "empty") if not all_ else "")) + "".join("\n• " + x + ("/" if os.path.isdir(os.path.join(d, x)) else "") for x in all_[:most]) + (self.t("\ne mais %d.", "\nand %d more.") % (len(all_) - most) if len(all_) > most else "")

    def heavy(self, d, wait=8):
        rows, end = [], time.monotonic() + wait
        for x in self.names(d):
            p, n = os.path.join(d, x), 0
            if os.path.islink(p):
                continue
            for at, _, files in os.walk(p) if os.path.isdir(p) else [(d, [], [x])]:
                if time.monotonic() > end:
                    break
                for f in files:
                    try:
                        n += os.lstat(os.path.join(at, f)).st_size
                    except OSError:
                        pass
            rows.append((n, x))
        rows.sort(reverse=True)
        late = time.monotonic() > end
        return self.short(d) + self.t(" ocupa ", " takes up ") + (self.t("mais de ", "more than ") if late else "") + self.size(sum(r[0] for r in rows)) + "." + "".join("\n• %s, %s" % (x, self.size(n)) for n, x in rows[:6])

    def read(self, p, most=12000):
        name, kind = os.path.basename(p), os.path.splitext(p)[1].lower().lstrip(".")
        if secret_file(name):
            raise Wrong(self.t("Esse arquivo parece guardar senhas ou chaves, então não leio.", "That file seems to hold passwords or keys, so I don't read it."))
        try:
            if kind == "docx":
                with zipfile.ZipFile(p) as z:
                    if z.getinfo("word/document.xml").file_size > 20 << 20:
                        raise Wrong(self.t("Esse documento é grande demais para eu ler.", "That document is too big for me to read."))
                    s = z.read("word/document.xml").decode("utf-8", "replace")
                s = re.sub(r"<[^>]+>", "", re.sub(r"</w:p>|<w:br/>", "\n", s))
                for a, b in (("&lt;", "<"), ("&gt;", ">"), ("&quot;", '"'), ("&apos;", "'"), ("&amp;", "&")):
                    s = s.replace(a, b)
            elif kind in TEXTS:
                with open(p, encoding="utf-8", errors="replace") as f:
                    s = f.read(most + 1)
            else:
                raise Wrong(self.t("Aqui eu leio texto, CSV e Word. Arquivo .%s ainda não.", "Here I read text, CSV and Word. Not .%s files yet.") % kind)
        except PermissionError:
            raise Wrong(self.denied(p))
        except (OSError, zipfile.BadZipFile, KeyError):
            raise Wrong(self.t("Não consegui ler %s: o arquivo sumiu ou está danificado.", "I couldn't read %s: the file is gone or damaged.") % name)
        return masked(s[:most].strip()) + (self.t("\n(o resto ficou de fora: o arquivo é maior)", "\n(the rest was left out: the file is longer)") if len(s) > most else "")

    # ---- changing. Each one checks the result on the disk before saying that it is done

    @staticmethod
    def free(p):
        """A name that nobody uses, so that nothing is written over."""
        base, end = os.path.splitext(p)
        n = 2
        while os.path.lexists(p):
            p, n = "%s (%d)%s" % (base, n, end), n + 1
        return p

    def tidy(self, d, month=False):
        """Where each loose file of a folder would go. Nothing is moved here."""
        out = []
        for x in self.names(d):
            p, end = os.path.join(d, x), os.path.splitext(x)[1].lower().lstrip(".")
            if not os.path.isfile(p) or os.path.islink(p) or x.lower().endswith(HALF):
                continue
            to = dt.date.fromtimestamp(self.age(p)).strftime("%Y-%m") if month else next((self.t(a, b) for a, b, k in KINDS if end in k.split()), None)
            if to:
                out.append((p, os.path.join(d, to, x)))
        return out

    def move(self, a, b):
        """Moves one file and answers where it ended. The folders that had to be made come along, to be undone later."""
        a, made = self.inside(a), []
        d = self.inside(os.path.dirname(b))
        while not os.path.isdir(d):
            made.append(d)
            d = os.path.dirname(d)
        try:
            os.makedirs(os.path.dirname(b), exist_ok=True)
            b = self.free(b)
            shutil.move(a, b)
        except PermissionError:
            raise Wrong(self.denied(a))
        except OSError as e:
            raise Wrong(self.t("Não consegui mover %s: %s.", "I couldn't move %s: %s.") % (os.path.basename(a), e.strerror or e))
        if os.path.lexists(a) or not os.path.isfile(b):
            raise Wrong(self.t("O sistema disse que moveu %s, mas o arquivo não está no lugar novo.", "The system said it moved %s, but the file isn't in the new place.") % os.path.basename(a))
        return b, made

    def copy(self, a, b):
        a = self.inside(a)
        self.inside(os.path.dirname(b))
        try:
            os.makedirs(os.path.dirname(b), exist_ok=True)
            b = self.free(b)
            shutil.copy2(a, b)
        except PermissionError:
            raise Wrong(self.denied(a))
        except OSError as e:
            raise Wrong(self.t("Não consegui copiar %s: %s.", "I couldn't copy %s: %s.") % (os.path.basename(a), e.strerror or e))
        if os.path.getsize(a) != os.path.getsize(b):
            raise Wrong(self.t("A cópia de %s ficou incompleta.", "The copy of %s is incomplete.") % os.path.basename(a))
        return b

    def new_name(self, a, name):
        name = name.strip(" \"'“”")
        if not name or re.search(r"[/\\:\0\n]", name) or name.startswith("."):
            raise Wrong(self.t("Esse nome não serve para um arquivo.", "That name doesn't work for a file."))
        return os.path.join(os.path.dirname(a), name if os.path.splitext(name)[1] else name + os.path.splitext(a)[1])

    def trash(self, a):
        """To the trash of the system, and only there. When the system refuses, the file stays where it is."""
        a = self.inside(a)
        if not os.path.isfile(a):
            raise Wrong(self.t("Não achei o arquivo “%s”.", "I couldn't find the file “%s”.") % os.path.basename(a))
        why = self._mac(a) if self.system == "Darwin" else self._linux(a)
        if why or os.path.lexists(a):
            raise Wrong(self.t("Não consegui mandar %s para a Lixeira, então ele ficou onde estava. %s", "I couldn't move %s to the Trash, so it stayed where it was. %s") % (os.path.basename(a), why or ""))

    def _ask(self, *command):
        try:
            r = self.run(list(command), stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=30, check=False)
            return r.returncode, r.stdout.decode("utf-8", "replace").strip()
        except (OSError, subprocess.SubprocessError) as e:
            return 1, str(e)

    def _mac(self, a):
        if os.path.exists("/usr/bin/trash") and self._ask("/usr/bin/trash", a)[0] == 0:
            return None
        code, said = self._ask("osascript", "-e", "on run argv", "-e", 'tell application "Finder" to delete (POSIX file (item 1 of argv) as alias)', "-e", "end run", a)
        if code == 0:
            return None
        if "-1743" in said:
            return self.t("O macOS não deu permissão: em Ajustes do Sistema, Privacidade e Segurança, Automação, libere o Finder para o Terminal.", "macOS gave no permission: in System Settings, Privacy & Security, Automation, allow Finder for the Terminal.")
        return said[-200:]

    def _linux(self, a):
        """The trash of the desktop specification: the file and a note of where it came from. Another disk has its own trash, and gio knows it."""
        box = os.path.join(self.data, "Trash")
        try:
            for d in ("files", "info"):
                os.makedirs(os.path.join(box, d), mode=0o700, exist_ok=True)
            if os.stat(a).st_dev != os.stat(box).st_dev:
                code, said = self._ask("gio", "trash", "--", a)
                return None if code == 0 else said[-200:]
            base, end = os.path.splitext(os.path.basename(a))
            for n in range(1, 10000):
                name = base + (" (%d)" % n if n > 1 else "") + end
                note = os.path.join(box, "info", name + ".trashinfo")
                if os.path.lexists(os.path.join(box, "files", name)):
                    continue
                try:
                    f = open(note, "x", encoding="utf-8")       # "x" keeps the name: two programs never get the same
                except FileExistsError:
                    continue
                with f:
                    f.write("[Trash Info]\nPath=%s\nDeletionDate=%s\n" % (urllib.parse.quote(a), dt.datetime.now().strftime("%Y-%m-%dT%H:%M:%S")))
                try:
                    os.rename(a, os.path.join(box, "files", name))
                except OSError:
                    os.unlink(note)
                    raise
                return None
        except OSError as e:
            return str(e.strerror or e)
        return ""

    def back(self, record):
        """Undoes one record of moves. Answers how many went back and how many could not."""
        done = 0
        for a, b in reversed(record["files"]):
            try:
                if os.path.isfile(b) and not os.path.lexists(a):
                    os.makedirs(os.path.dirname(a), exist_ok=True)
                    shutil.move(b, a)
                    done += os.path.isfile(a)
            except OSError:
                pass
        for d in record.get("made", []):
            try:
                os.rmdir(d)         # only an empty folder goes away
            except OSError:
                pass
        return done, len(record["files"]) - done
