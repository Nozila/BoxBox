#!/usr/bin/env python3
"""Box Box leve: mede este computador e mostra numa página que só abre nele. Para Linux e macOS, sem instalar nada além do Python 3.8.

    python3 boxbox.py            abre a página
    python3 boxbox.py --agora    escreve uma leitura no terminal e sai
    python3 boxbox.py --porta N  usa outra porta (o normal é 8787)

Só lê. Não muda clock, voltagem nem ventoinha, não pede senha de administrador e não fala com a internet.
"""
import glob, json, os, platform, re, subprocess, sys, threading, time, webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))


def text(path):
    try:
        with open(path, encoding="utf-8", errors="replace") as f:
            return f.read().strip()
    except OSError:
        return None


def number(path, scale=1.0):
    try:
        return float(text(path)) / scale
    except (TypeError, ValueError):
        return None


def run(*command):
    """The answer of a program that only reports, or an empty text. Never through a shell."""
    try:
        return subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=4, check=False).stdout.decode("utf-8", "replace")
    except (OSError, subprocess.SubprocessError):
        return ""


def sane(v, low, high):
    return round(v, 1) if v is not None and low <= v <= high else None


# ---- graphics chips, the same on both systems when the maker's own tool exists

def nvidia(answer):
    """One line of nvidia-smi for each chip: name, use, degrees, watts, MHz, memory used and total in MiB."""
    out = []
    for line in answer.splitlines():
        p = [x.strip() for x in line.split(",")]
        if len(p) != 7:
            continue

        def v(i):
            try:
                return float(p[i])
            except ValueError:
                return None
        out.append({"name": p[0], "use": sane(v(1), 0, 100), "temp": sane(v(2), 5, 125), "watts": sane(v(3), 1, 1500), "mhz": sane(v(4), 1, 5000),
                    "used": None if v(5) is None else round(v(5) / 1024, 1), "total": None if v(6) is None else round(v(6) / 1024, 1)})
    return out


def ask_nvidia():
    return nvidia(run("nvidia-smi", "--query-gpu=name,utilization.gpu,temperature.gpu,power.draw,clocks.gr,memory.used,memory.total", "--format=csv,noheader,nounits"))


# ---- Linux

class Linux:
    MAKERS = {"0x1002": "AMD Radeon", "0x8086": "Intel", "0x10de": "NVIDIA"}

    def __init__(self, root="/"):
        self.root, self.before, self.energy = root, None, None

    def at(self, *p):
        return os.path.join(self.root, *p)

    def cpu_name(self):
        m = re.search(r"^(?:model name|Hardware|Model)\s*:\s*(.+)$", text(self.at("proc/cpuinfo")) or "", re.M)
        return m.group(1).strip() if m else platform.machine()

    def cpu_use(self):
        first = (text(self.at("proc/stat")) or "").split("\n")[0].split()[1:]
        if len(first) < 5:
            return None
        n = [int(x) for x in first[:8]]
        now = (sum(n), n[3] + n[4])
        was, self.before = self.before, now
        return None if was is None or now[0] <= was[0] else sane(100 * (1 - (now[1] - was[1]) / (now[0] - was[0])), 0, 100)

    def cpu_temp(self):
        """Only from the sensor of the processor itself. The other zones of the board measure something else."""
        best = None
        for d in sorted(glob.glob(self.at("sys/class/hwmon/hwmon*"))):
            if text(os.path.join(d, "name")) not in ("coretemp", "k10temp", "zenpower", "cpu_thermal"):
                continue
            named = {}
            for f in glob.glob(os.path.join(d, "temp*_input")):
                named[text(f.replace("_input", "_label")) or ""] = sane(number(f, 1000), 5, 125)
            for label in ("Tctl", "Tdie", "Package id 0", ""):
                if named.get(label) is not None:
                    return named[label]
            all_ = [v for v in named.values() if v is not None]
            best = max(all_) if all_ else best
        return best

    def cpu_mhz(self):
        all_ = [number(f, 1000) for f in glob.glob(self.at("sys/devices/system/cpu/cpu[0-9]*/cpufreq/scaling_cur_freq"))]
        all_ = [v for v in all_ if v]
        return sane(max(all_), 100, 9000) if all_ else None

    def cpu_watts(self):
        """The energy meter exists on Intel and AMD, but most systems only let the administrator read it. Then there is no number."""
        meter, now = glob.glob(self.at("sys/class/powercap/intel-rapl?0/energy_uj")), time.monotonic()
        joules = number(meter[0], 1e6) if meter else None
        if joules is None:
            return None
        was, self.energy = self.energy, (joules, now)
        return None if was is None or joules <= was[0] or now - was[1] < 0.2 else sane((joules - was[0]) / (now - was[1]), 0.1, 1000)

    def memory(self):
        m = dict(re.findall(r"^(\w+):\s+(\d+) kB", text(self.at("proc/meminfo")) or "", re.M))
        if "MemTotal" not in m or "MemAvailable" not in m:
            return None, None
        total = int(m["MemTotal"]) / 1048576
        return round(total - int(m["MemAvailable"]) / 1048576, 1), round(total, 1)

    def cards(self):
        out = []
        for d in sorted(glob.glob(self.at("sys/class/drm/card[0-9]"))) + sorted(glob.glob(self.at("sys/class/drm/card[0-9][0-9]"))):
            maker = text(os.path.join(d, "device/vendor"))
            if maker not in self.MAKERS or maker == "0x10de":
                continue
            g = {"name": text(os.path.join(d, "device/product_name")) or self.MAKERS[maker], "use": sane(number(os.path.join(d, "device/gpu_busy_percent")), 0, 100), "temp": None, "watts": None,
                 "mhz": sane(number(os.path.join(d, "gt_act_freq_mhz")), 1, 5000), "used": None, "total": None}
            used, total = number(os.path.join(d, "device/mem_info_vram_used"), 1073741824), number(os.path.join(d, "device/mem_info_vram_total"), 1073741824)
            if total:
                g["used"], g["total"] = round(used or 0, 1), round(total, 1)
            for h in glob.glob(os.path.join(d, "device/hwmon/hwmon*")):
                g["temp"] = sane(number(os.path.join(h, "temp1_input"), 1000), 5, 125)
                watts = number(os.path.join(h, "power1_average"), 1e6)
                g["watts"] = sane(watts if watts is not None else number(os.path.join(h, "power1_input"), 1e6), 0.1, 1500)
                g["mhz"] = g["mhz"] or sane(number(os.path.join(h, "freq1_input"), 1e6), 1, 5000)
            out.append(g)
        return out + (ask_nvidia() if self.root == "/" else [])

    def fans(self):
        return [int(v) for v in (number(f) for f in sorted(glob.glob(self.at("sys/class/hwmon/hwmon*/fan*_input")))) if v and 0 < v < 20000]


# ---- macOS

class Mac:
    def __init__(self, ask=run):
        self.ask = ask

    def cpu_name(self):
        return self.ask("sysctl", "-n", "machdep.cpu.brand_string").strip() or platform.machine()

    def cpu_use(self):
        """top needs two samples: the first one is an average since the computer was turned on."""
        m = re.findall(r"CPU usage:.*?([\d.]+)% idle", self.ask("top", "-l", "2", "-n", "0", "-s", "1"))
        return sane(100 - float(m[-1]), 0, 100) if m else None

    def cpu_temp(self):
        return None     # the system only tells the administrator, and this program never asks for that

    cpu_mhz = cpu_watts = cpu_temp

    def memory(self):
        total, out = self.ask("sysctl", "-n", "hw.memsize").strip(), self.ask("vm_stat")
        page = re.search(r"page size of (\d+)", out)
        if not total.isdigit() or not page:
            return None, None
        pages = dict(re.findall(r'^"?([^":]+)"?:\s+(\d+)\.', out, re.M))
        used = sum(int(pages.get(k, 0)) for k in ("Pages active", "Pages wired down", "Pages occupied by compressor")) * int(page.group(1))
        return round(used / 1073741824, 1), round(int(total) / 1073741824, 1)

    def cards(self):
        out, info = [], self.ask("ioreg", "-r", "-d", "1", "-w", "0", "-c", "IOAccelerator")
        for part in re.split(r"^\+-o ", info, flags=re.M)[1:]:
            use, name = re.search(r'"Device Utilization %"=(\d+)', part), re.search(r'"model" = "?<?"?([^">\n]+)', part)
            if use:
                out.append({"name": name.group(1) if name else "Placa de vídeo", "use": sane(float(use.group(1)), 0, 100), "temp": None, "watts": None, "mhz": None, "used": None, "total": None})
        return out

    def fans(self):
        return []


# ---- readings and the page

class Reader:
    KEEP = 600

    def __init__(self, source):
        self.source, self.lock, self.now, self.past = source, threading.Lock(), {}, []
        self.name = source.cpu_name()

    def once(self):
        s = self.source
        used, total = s.memory()
        r = {"time": int(time.time()), "system": platform.system().replace("Darwin", "macOS"), "cpu": {"name": self.name, "use": s.cpu_use(), "temp": s.cpu_temp(), "mhz": s.cpu_mhz(), "watts": s.cpu_watts()}, "ram": {"used": used, "total": total}, "gpus": s.cards(), "fans": s.fans()}
        with self.lock:
            self.now = r
            g = r["gpus"][0] if r["gpus"] else {}
            self.past = (self.past + [[r["cpu"]["use"], g.get("use"), r["cpu"]["temp"], g.get("temp")]])[-self.KEEP:]
        return r

    def forever(self):
        while True:
            start = time.monotonic()
            try:
                self.once()
            except Exception as e:      # one strange sensor must not end the program
                print("leitura:", e, file=sys.stderr)
            time.sleep(max(0.2, 2 - (time.monotonic() - start)))

    def state(self):
        with self.lock:
            return dict(self.now, past=self.past[-300:])


def handler(reader, port):
    class Page(BaseHTTPRequestHandler):
        def do_GET(self):
            # A site open in the browser cannot reach the readings: only this address, spelled like this, is answered.
            if self.headers.get("Host") not in ("127.0.0.1:%d" % port, "localhost:%d" % port):
                return self.send(403, "text/plain; charset=utf-8", b"")
            if self.path == "/":
                return self.send(200, "text/html; charset=utf-8", (text(os.path.join(HERE, "pagina.html")) or "Falta o arquivo pagina.html ao lado do programa.").encode("utf-8"))
            if self.path == "/agora":
                return self.send(200, "application/json", json.dumps(reader.state()).encode("utf-8"))
            self.send(404, "text/plain; charset=utf-8", b"")

        def send(self, code, kind, body):
            self.send_response(code)
            for k, v in (("Content-Type", kind), ("Content-Length", str(len(body))), ("Cache-Control", "no-store"), ("X-Content-Type-Options", "nosniff"), ("X-Frame-Options", "DENY"), ("Content-Security-Policy", "default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'")):
                self.send_header(k, v)
            self.end_headers()
            self.wfile.write(body)

        def log_message(self, *a):
            pass
    return Page


def main(args):
    system = platform.system()
    if system not in ("Linux", "Darwin"):
        print("No Windows use o Box Box completo: https://github.com/Nozila/BoxBox")
        return 1
    reader = Reader(Linux() if system == "Linux" else Mac())
    if "--agora" in args:
        reader.once()
        time.sleep(1)
        print(json.dumps(reader.once(), ensure_ascii=False, indent=2))
        return 0
    try:
        port = int(args[args.index("--porta") + 1]) if "--porta" in args else 8787
        server = ThreadingHTTPServer(("127.0.0.1", port), None)
    except (ValueError, IndexError):
        print("Diga a porta com um número: --porta 8790")
        return 1
    except OSError:
        print("A porta está ocupada. Tente outra: --porta 8790")
        return 1
    server.RequestHandlerClass = handler(reader, port)
    threading.Thread(target=reader.forever, daemon=True).start()
    address = "http://127.0.0.1:%d/" % port
    print("Box Box leve em %s (Ctrl + C encerra)" % address)
    if "--sem-abrir" not in args:
        webbrowser.open(address)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
