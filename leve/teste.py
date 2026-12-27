"""Confere o Box Box leve. As leituras vêm de pastas inventadas; no Linux e no macOS, também do próprio computador.  python3 leve/teste.py"""
import http.client, json, os, platform, sys, tempfile, threading, time
from http.server import ThreadingHTTPServer
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boxbox as b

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
server = ThreadingHTTPServer(("127.0.0.1", 0), None)
port = server.server_address[1]
server.RequestHandlerClass = b.handler(reader, port)
threading.Thread(target=server.serve_forever, daemon=True).start()


def get(path, host):
    c = http.client.HTTPConnection("127.0.0.1", port, timeout=5)
    c.request("GET", path, headers={"Host": host})
    r = c.getresponse()
    return r.status, r.read().decode("utf-8")


check("a página abre", get("/", "localhost:%d" % port)[1].startswith("<!DOCTYPE html>"))
check("as leituras chegam", json.loads(get("/agora", "127.0.0.1:%d" % port)[1])["cpu"]["use"] == 42.5)
check("outro site não lê", get("/agora", "exemplo.com")[0] == 403 and get("/../boxbox.py", "localhost:%d" % port)[0] == 404)
server.shutdown()

if platform.system() in ("Linux", "Darwin"):
    real = b.Reader(b.Linux() if platform.system() == "Linux" else b.Mac())
    real.once()
    time.sleep(1)
    r = real.once()
    print(json.dumps(r, ensure_ascii=False))
    check("neste computador: processador, uso e memória", bool(r["cpu"]["name"]) and r["cpu"]["use"] is not None and (r["ram"]["total"] or 0) > 0.5 and 0 < r["ram"]["used"] < r["ram"]["total"], r)

print("TUDO OK" if not bad else "%d FALHA(S)" % bad)
sys.exit(bad > 0)
