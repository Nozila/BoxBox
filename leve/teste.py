"""Confere o Box Box leve. As leituras vêm de pastas inventadas; no Linux e no macOS, também do próprio computador.  python3 leve/teste.py"""
import datetime as dt, http.client, json, os, platform, sys, tempfile, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boxbox as b
import conversa as c
import portas as p

bad = 0


def check(name, ok, saw=""):
    global bad
    bad += not ok
    print("ok   " if ok else "FALHA", name, "" if ok else saw)


def fake(root, files):
    for name, body in files.items():
        p = os.path.join(root, name)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "w", encoding="utf-8") as f:
            f.write(body)


with tempfile.TemporaryDirectory() as root:
    card, mon = "sys/class/drm/card1/device/", "sys/class/hwmon/"
    fake(root, {"proc/cpuinfo": "processor\t: 0\nmodel name\t: AMD Ryzen 7 7800X3D 8-Core Processor\n", "proc/stat": "cpu  100 0 100 700 100 0 0 0 0 0\ncpu0 1\n", "proc/meminfo": "MemTotal:       32768000 kB\nMemFree: 1 kB\nMemAvailable:   16384000 kB\n",
                mon + "hwmon0/name": "acpitz\n", mon + "hwmon0/temp1_input": "99000\n", mon + "hwmon1/name": "k10temp\n", mon + "hwmon1/temp1_input": "61250\n", mon + "hwmon1/temp1_label": "Tctl\n", mon + "hwmon1/temp3_input": "80000\n", mon + "hwmon1/temp3_label": "Tccd1\n", mon + "hwmon2/fan1_input": "1240\n", mon + "hwmon2/fan2_input": "0\n",
                "sys/devices/system/cpu/cpu0/cpufreq/scaling_cur_freq": "4200000\n", "sys/devices/system/cpu/cpu1/cpufreq/scaling_cur_freq": "5050000\n", "sys/class/powercap/intel-rapl_0/energy_uj": "1000000\n",
                card + "vendor": "0x1002\n", card + "gpu_busy_percent": "97\n", card + "mem_info_vram_used": "8589934592\n", card + "mem_info_vram_total": "17179869184\n", card + "hwmon/hwmon4/temp1_input": "66000\n", card + "hwmon/hwmon4/power1_average": "212000000\n", card + "hwmon/hwmon4/freq1_input": "2410000000\n",
                "sys/class/drm/card0/device/vendor": "0x8086\n", "sys/class/drm/card0/gt_act_freq_mhz": "300\n"})
    s = b.Linux(root)
    check("nome do processador", s.cpu_name() == "AMD Ryzen 7 7800X3D 8-Core Processor")
    check("a primeira leitura de uso não inventa", s.cpu_use() is None and s.cpu_watts() is None)
    fake(root, {"proc/stat": "cpu  150 0 150 750 150 0 0 0 0 0\n", "sys/class/powercap/intel-rapl_0/energy_uj": "31000000\n"})
    time.sleep(.3)
    check("uso do processador", s.cpu_use() == 50.0)
    check("consumo do processador", 60 < s.cpu_watts() <= 101)
    check("temperatura só do sensor do processador", s.cpu_temp() == 61.2, s.cpu_temp())
    check("clock mais alto", s.cpu_mhz() == 5050)
    check("memória", s.memory() == (15.6, 31.2), s.memory())
    amd = [g for g in s.cards() if g["name"].startswith("AMD")][0]
    check("placa AMD", (amd["use"], amd["temp"], amd["watts"], amd["mhz"], amd["used"], amd["total"]) == (97, 66, 212, 2410, 8, 16), amd)
    check("vídeo Intel, com o que ele informa", [g for g in s.cards() if g["name"] == "Intel"][0]["mhz"] == 300)
    check("ventoinha parada não aparece", s.fans() == [1240])

with tempfile.TemporaryDirectory() as root:
    s = b.Linux(root)
    check("sem sensor nenhum, fica sem número", (s.cpu_use(), s.cpu_temp(), s.cpu_mhz(), s.memory(), s.cards()) == (None, None, None, (None, None), []))

n = b.nvidia("NVIDIA GeForce RTX 4070, 98, 71, 187.35, 2715, 9216, 12282\nQuadro, [N/A], 50, [N/A], 300, 100, 2048\nlixo\n")
check("placas NVIDIA", len(n) == 2 and n[0]["use"] == 98 and 187.3 <= n[0]["watts"] <= 187.4 and n[0]["total"] == 12.0 and n[1]["use"] is None, n)

said = {"sysctl -n machdep.cpu.brand_string": "Apple M3 Pro\n", "sysctl -n hw.memsize": "19327352832\n", "top -l 2 -n 0 -s 1": "CPU usage: 5.0% user, 5.0% sys, 90.0% idle\nCPU usage: 30.1% user, 12.4% sys, 57.5% idle\n",
        "vm_stat": 'Mach Virtual Memory Statistics: (page size of 16384 bytes)\nPages free:      1000.\nPages active:    262144.\nPages wired down:  131072.\nPages occupied by compressor:  65536.\n',
        "ioreg -r -d 1 -w 0 -c IOAccelerator": '+-o AGXAcceleratorG15X  <class AGXAcceleratorG15X>\n    {\n      "model" = "Apple M3 Pro"\n      "PerformanceStatistics" = {"Device Utilization %"=41,"Renderer Utilization %"=40}\n    }\n'}
m = b.Mac(lambda *a: said.get(" ".join(a), ""))
check("Mac: processador e uso", m.cpu_name() == "Apple M3 Pro" and m.cpu_use() == 42.5)
check("Mac: memória", m.memory() == (7.0, 18.0), m.memory())
check("Mac: placa", m.cards()[0]["use"] == 41 and m.cards()[0]["name"] == "Apple M3 Pro", m.cards())
check("Mac: temperatura fica sem número", m.cpu_temp() is None)

reader = b.Reader(m)
reader.once()

# ---- the conversation, with an invented clock
now = [dt.datetime(2026, 12, 23, 14, 0)]
box = tempfile.mkdtemp()
rung = []


class Fake:
    model, asked = None, None

    def find(self):
        return self.model

    def say(self, model, messages):
        Fake.asked = messages
        return "resposta da IA"


def mind(lang, name="a"):
    return c.Mind(c.Store(os.path.join(box, name + ".json")), reader.state, lang, Fake(), lambda t, s: rung.append(s) or True, lambda: now[0])


pt, en = mind("pt"), mind("en", "b")
for who, say, want in [
        (pt, "que horas são?", "14:00."), (en, "What time is it?", "2:00 PM."), (pt, "que dia é hoje", "Quarta, 23 de dezembro de 2026."), (en, "what day is it", "Wednesday, December 23, 2026."),
        (pt, "me lembra de ligar para a Ana amanhã às 15h30", "Combinado, amanhã às 15:30: Ligar para a Ana."), (pt, "me lembra às 5 de sair", "Combinado, hoje às 17:00: Sair."), (pt, "me lembra de pagar a luz às 8 e meia", "Combinado, hoje às 20:30: Pagar a luz."),
        (pt, "me lembra de tomar o remédio às 8 horas da manhã", "Combinado, amanhã às 8:00: Tomar o remédio."), (pt, "me acorda às 7h", "Combinado, amanhã às 7:00: Acordar."), (pt, "me lembra de comprar 2 dias de ração", "Quando?"), (pt, "timer de 10 minutos", "Timer ligado. Toca hoje às 14:10."),
        (en, "remind me to call mom tomorrow at 5 pm", "Done, tomorrow at 5:00 PM: Call mom."), (en, "remind me in an hour and a half to stretch", "Done, today at 3:30 PM: Stretch."), (en, "remind me on friday at noon to pay the rent", "Done, Friday, December 25 at 12:00 PM: Pay the rent."), (en, "set a 5 minute timer", "Timer set. It rings today at 2:05 PM."), (en, "wake me up at 7 am", "Done, tomorrow at 7:00 AM: Wake up."),
        (pt, "todo dia às 8h, tomar o remédio", "Marcado para todo dia: Tomar o remédio."), (en, "every day at 8 am take the medicine", "Set for every day: Take the medicine."), (pt, "todo dia às 8 horas beber água", "Marcado para todo dia: Beber água. O primeiro é amanhã às 8:00."),
        (pt, "põe leite, pão e café na lista", "Na lista: leite, pão, café."), (pt, "põe Leite na lista de compras", "Já estava"), (pt, "tira o leite da lista", "Não achei"), (pt, "tira leite da lista", "Risquei leite."), (pt, "o que tem na lista", "• pão\n• café"), (en, "add milk and eggs to the shopping list", "On the list: milk, eggs."), (en, "what's on my list?", "• milk\n• eggs"),
        (pt, "anota que o cabo tem 2 metros", "Anotado: o cabo tem 2 metros."), (pt, "minhas notas", "• o cabo tem 2 metros"), (pt, "apaga a nota do cabo", "Apaguei:"), (pt, "15% de 340", "15% de 340 = 51"), (pt, "quanto é 1.500,50 + 2", "1.502,5"), (en, "what is 1,234.5 times 2", "2,469"),
        (pt, "qual a temperatura", "Processador: sem leitura de temperatura, 42% de uso."), (en, "how much memory is in use", "Memory:"), (pt, "como está o computador?", "Processador:"), (pt, "cancela o timer", "Cancelei: Timer."), (pt, "ajuda", "Sozinho"), (pt, "por que o céu é azul?", "só respondo com uma IA")]:
    got = who.said(say)
    check("conversa: " + say, want in got, got)
check("a conversa fica guardada, só para esta pessoa", len(c.Store(os.path.join(box, "a.json")).data["talk"]) > 40 and (os.name == "nt" or os.stat(os.path.join(box, "a.json")).st_mode & 0o77 == 0))
Fake.model = "gemma"
check("com uma IA, o resto é com ela", pt.said("por que o céu é azul?") == "resposta da IA" and Fake.asked[-1]["content"] == "por que o céu é azul?" and "pão" in Fake.asked[0]["content"])
n = len(pt.store.data["marks"])
now[0] = dt.datetime(2026, 12, 24, 8, 0, 1)
due = pt.ring()
check("na hora, toca, e o de todo dia fica para amanhã", rung == due and any("Tomar o remédio" in x for x in due) and len([m for m in pt.store.data["marks"] if m["daily"] and m["at"] == "2026-12-25T08:00:00"]) == 2, (due, pt.store.data["marks"]))
check("e não toca duas vezes", pt.ring() == [])
with open(os.path.join(box, "x.json"), "w") as f:
    f.write("{quebrado")
c.Store(os.path.join(box, "x.json"))
check("um arquivo estragado é guardado, não apagado", os.path.exists(os.path.join(box, "x.json.danificado")))
check("a IA só pode estar neste computador", c.Local.near("http://127.0.0.1:11434") and c.Local.near("http://localhost:1234") and not any(c.Local.near(x) for x in ("http://192.168.0.5:11434", "https://api.exemplo.com", "http://127.0.0.1.exemplo.com", "http://127.0.0.1@exemplo.com", "file:///etc/passwd")))
for s in ("__import__('os')", "2**99999", "9" * 200 + "*2", "1/0"):
    check("conta que não é conta: " + s[:20], c.solve(s, False) is None)


# ---- an engine of this computer, played by this test
class Engine(BaseHTTPRequestHandler):
    def do_GET(self):
        self.reply({"data": [{"id": "nomic-embed-text"}, {"id": "gemma3:4b"}]})

    def do_POST(self):
        o = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        self.reply({"choices": [{"message": {"content": "<think>hum</think> oi de " + o["model"]}}]})

    def reply(self, o):
        body = json.dumps(o).encode()
        self.send_response(302 if self.path.startswith("/fora") else 200)
        self.send_header("Location", "http://exemplo.com/")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *a):
        pass


engine = ThreadingHTTPServer(("127.0.0.1", 0), Engine)
threading.Thread(target=engine.serve_forever, daemon=True).start()
ai = c.Local("http://127.0.0.1:%d" % engine.server_address[1])
check("acha a IA e conversa com ela", ai.find() == "gemma3:4b" and ai.say("gemma3:4b", [{"role": "user", "content": "oi"}]) == "oi de gemma3:4b")
check("um desvio para fora é recusado", c.Local("http://127.0.0.1:%d/fora" % engine.server_address[1]).find() is None)
engine.shutdown()

# ---- the page and who may open it
server = ThreadingHTTPServer(("127.0.0.1", 0), None)
port = server.server_address[1]
tick = [1000.0]
door = p.Door(pt.store, lambda: tick[0])
server.RequestHandlerClass = b.handler(reader, port, pt, door)
threading.Thread(target=server.serve_forever, daemon=True).start()
HERE, FAR = "127.0.0.1:%d" % port, {"X-Forwarded-For": "100.64.0.2", "X-Forwarded-Proto": "https"}


def call(path, host=HERE, body=None, head=None, method=None):
    h = http.client.HTTPConnection("127.0.0.1", port, timeout=10)
    h.request(method or ("GET" if body is None else "POST"), path, None if body is None else json.dumps(body), dict(dict({"Host": host}, **({} if body is None else {"X-Box": "1"})), **(head or {})))
    r = h.getresponse()
    return r.status, r.read().decode("utf-8"), (r.getheader("Set-Cookie") or "").split(";")[0], r.getheader("Set-Cookie") or ""


check("a página abre", call("/", "localhost:%d" % port)[1].startswith("<!DOCTYPE html>"))
check("sem chave, nem as leituras nem a conversa", call("/agora")[0] == 401 and call("/dizer", body={"text": "oi"})[0] == 401)
check("outro site não lê", call("/agora", "exemplo.com")[0] == 403 and call("/../boxbox.py")[0] == 404)
token = door.once
check("o endereço do terminal errado não abre", call("/entrar?k=errado")[2] == "")
key = call("/entrar?k=" + token)[2]
check("o do terminal abre uma vez só", key.startswith("boxbox=") and call("/entrar?k=" + token)[2] == "")
own = {"Cookie": key}
o = json.loads(call("/agora", head=own)[1])
check("com a chave, as leituras e a conversa chegam", o["cpu"]["use"] == 42.5 and len(o["talk"]) > 10 and o["shop"] == ["pão", "café"])
check("a conversa responde pela página", json.loads(call("/dizer", body={"text": "que horas são"}, head=own)[1])["text"] == "8:00.")
check("outra página não manda mensagem", call("/dizer", body={"text": "oi"}, head=dict(own, Origin="https://exemplo.com"))[0] == 403 and call("/dizer", body={"text": "oi"}, head=dict(own, **{"X-Box": "0"}))[0] == 403)
check("sem o modo celular, a rede não entra", call("/", "pc.rede.ts.net:8443", head=FAR)[0] == 403 and "--celular" in json.loads(call("/dizer", body={"text": "conectar celular"}, head=own)[1])["note"])
calls = []


def tail(*a):
    calls.append(a)
    return (0, json.dumps({"BackendState": "Running", "Self": {"DNSName": "PC.rede.ts.net."}})) if a[0] == "status" else (0, "")


door.name = p.share(port, tail)[0]
check("o Tailscale recebe só a página", door.name == "pc.rede.ts.net:8443" and calls[-1] == ("serve", "--bg", "--https=8443", "http://127.0.0.1:%d" % port))
check("sem Tailscale, sem conta ou sem licença, explica", p.share(1, lambda *a: None)[1] == "missing" and p.share(1, lambda *a: (0, '{"BackendState":"NeedsLogin","Self":{}}'))[1] == "login" and p.share(1, lambda *a: tail(*a) if a[0] == "status" else (1, "allow at https://login.tailscale.com/f/serve?x"))[1].startswith("https://login"))
check("pela rede, dizer que é daqui não adianta", call("/agora", HERE, head=FAR)[0] == 403 and call("/entrar?k=x", door.name, head=FAR)[0] == 404 and call("/agora", door.name, head=FAR)[0] == 401)
code = json.loads(call("/dizer", body={"text": "novo código"}, head=own)[1])["note"]
check("o código não fica escrito na conversa", door.code[:4] in code and door.code[:4] not in json.dumps(pt.store.data["talk"]))
check("código errado não entra", json.loads(call("/conectar", door.name, {"code": "AAAA-0000"}, FAR)[1])["why"] == "wrong")
r = call("/conectar", door.name, {"code": door.code.lower(), "who": "iPhone"}, FAR)
cell = dict(FAR, Cookie=r[2])
check("código certo conecta o celular, com chave que só anda cifrada", r[0] == 200 and "Secure" in r[3] and "HttpOnly" in r[3] and call("/agora", door.name, head=cell)[0] == 200)
check("o celular não pede código para outro", "note" not in json.loads(call("/dizer", door.name, {"text": "novo código"}, cell)[1]))
for i in range(6):
    call("/conectar", door.name, {"code": "BBBBBBBB"}, FAR)
check("quem fica tentando é barrado, até com o certo", call("/conectar", door.name, {"code": door.code}, FAR)[0] == 429)
tick[0] += 2000
check("depois de 15 minutos o código não vale", json.loads(call("/conectar", door.name, {"code": door.code}, FAR)[1])["why"] == "old")
check("desconectar tira o celular na hora, e só ele", "1" in json.loads(call("/dizer", body={"text": "desconecta os celulares"}, head=own)[1])["note"] and call("/agora", door.name, head=cell)[0] == 401 and call("/agora", head=own)[0] == 200)
server.shutdown()
page = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "pagina.html"), encoding="utf-8").read()
import re
lack = sorted({s for s in re.findall(r"L\((?:o\.near \? )?'([^']+)'\)", page) + re.findall(r"'([^'\n]*[ãõçáéíóúâêô][^'\n]*)'(?!:)", page.split("\nlet lang")[1]) if "'%s':" % s not in page})
check("todo texto da página tem inglês", not lack, lack)

if platform.system() in ("Linux", "Darwin"):
    real = b.Reader(b.Linux() if platform.system() == "Linux" else b.Mac())
    real.once()
    time.sleep(1)
    r = real.once()
    print(json.dumps(r, ensure_ascii=False))
    check("neste computador: processador, uso e memória", bool(r["cpu"]["name"]) and r["cpu"]["use"] is not None and (r["ram"]["total"] or 0) > 0.5 and 0 < r["ram"]["used"] < r["ram"]["total"], r)

import subprocess
sys.stdout.flush()
check("o agente (teste_agente.py)", subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "teste_agente.py")], check=False).returncode == 0)
print("TUDO OK" if not bad else "%d FALHA(S)" % bad)
sys.exit(bad > 0)
