using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// Minimal HTTP/1.1 mock server on 127.0.0.1 for Elgato and Nanoleaf tests.
        sealed class MiniHttp : IDisposable
        {
            readonly TcpListener ear = new TcpListener(IPAddress.Loopback, 0);
            readonly Func<string, string, string, KeyValuePair<int, string>> handle;
            public int Port { get { return ((IPEndPoint)ear.LocalEndpoint).Port; } }
            volatile bool stop;
            public MiniHttp(Func<string, string, string, KeyValuePair<int, string>> handle)
            {
                this.handle = handle;
                ear.Start();
                Thread t = new Thread(Run); t.IsBackground = true; t.Start();
            }
            void Run()
            {
                try
                {
                    while (!stop)
                    {
                        TcpClient c = ear.AcceptTcpClient();
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try
                            {
                                using (c) using (NetworkStream s = c.GetStream())
                                {
                                    s.ReadTimeout = 3000;
                                    MemoryStream buf = new MemoryStream();
                                    byte[] tmp = new byte[4096];
                                    int headerEnd = -1;
                                    while (headerEnd < 0 && buf.Length < 65536)
                                    {
                                        int n = s.Read(tmp, 0, tmp.Length);
                                        if (n <= 0) break;
                                        buf.Write(tmp, 0, n);
                                        string txt = Encoding.ASCII.GetString(buf.ToArray());
                                        headerEnd = txt.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                                    }
                                    if (headerEnd < 0) return;
                                    byte[] all = buf.ToArray();
                                    string head = Encoding.ASCII.GetString(all, 0, headerEnd);
                                    string[] lines = head.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                                    string[] parts = lines[0].Split(' ');
                                    string method = parts.Length > 0 ? parts[0] : "GET";
                                    string path = parts.Length > 1 ? parts[1] : "/";
                                    int contentLen = 0;
                                    foreach (string ln in lines)
                                        if (ln.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                                            int.TryParse(ln.Substring(15).Trim(), out contentLen);
                                    int bodyStart = headerEnd + 4;
                                    while (buf.Length - bodyStart < contentLen && buf.Length < 131072)
                                    {
                                        int n = s.Read(tmp, 0, tmp.Length);
                                        if (n <= 0) break;
                                        buf.Write(tmp, 0, n);
                                    }
                                    all = buf.ToArray();
                                    int take = Math.Min(contentLen, Math.Max(0, all.Length - bodyStart));
                                    string body = take > 0 ? Encoding.UTF8.GetString(all, bodyStart, take) : "";
                                    KeyValuePair<int, string> resp = handle(method, path, body);
                                    byte[] payload = Encoding.UTF8.GetBytes(resp.Value ?? "");
                                    string hdr = "HTTP/1.1 " + resp.Key + " OK\r\nContent-Type: application/json\r\nContent-Length: " + payload.Length + "\r\nConnection: close\r\n\r\n";
                                    byte[] hb = Encoding.ASCII.GetBytes(hdr);
                                    s.Write(hb, 0, hb.Length);
                                    if (payload.Length > 0) s.Write(payload, 0, payload.Length);
                                    s.Flush();
                                }
                            }
                            catch (IOException) { }
                            catch (SocketException) { }
                        });
                    }
                }
                catch (SocketException) { }
                catch (InvalidOperationException) { }
            }
            public void Dispose() { stop = true; ear.Stop(); }
        }

        static void LightsMore_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-lights-" + Guid.NewGuid());
            Directory.CreateDirectory(dir);
            try
            {
                Lan.Look(dir); Thinker.Look(dir);

                // ---- 0. Discovery clues
                Clues ce = new Clues(); ce.Services.Add("_elg._tcp"); ce.Text["port _elg._tcp"] = "9123";
                Thing te = new Thing { Ip = "192.168.0.40" }; Lan.Tell(te, ce, false, false);
                Clues cn = new Clues(); cn.Services.Add("_nanoleafapi._tcp"); cn.Text["port _nanoleafapi._tcp"] = "16021";
                Thing tn = new Thing { Ip = "192.168.0.41" }; Lan.Tell(tn, cn, false, false);
                Clues cl = new Clues(); cl.Text["lifx"] = "56700";
                Thing tl = new Thing { Ip = "192.168.0.42" }; Lan.Tell(tl, cl, false, false);
                Clues cg = new Clues(); cg.Text["govee"] = "4003";
                Thing tg = new Thing { Ip = "192.168.0.43" }; Lan.Tell(tg, cg, false, false);
                Check("descoberta reconhece LIFX, Elgato, Govee e Nanoleaf",
                    Smart.Way(tl) == "lifx" && Smart.Way(te) == "elgato" && Smart.Way(tg) == "govee" && Smart.Way(tn) == "nanoleaf");

                // ---- 1. Outside-LAN rejected by all four brands
                bool outLifx = false, outElgato = false, outGovee = false, outNano = false;
                try { Lifx.List(new Thing { Ip = "203.0.113.10", Doors = new Dictionary<string, string> { { "lifx", "56700" } } }); } catch (HomeTrouble) { outLifx = true; }
                try { Elgato.List(new Thing { Ip = "203.0.113.11", Doors = new Dictionary<string, string> { { "elgato", "9123" } } }); } catch (HomeTrouble) { outElgato = true; }
                try { Govee.List(new Thing { Ip = "203.0.113.12", Doors = new Dictionary<string, string> { { "govee", "4003" } } }); } catch (HomeTrouble) { outGovee = true; }
                try { Nanoleaf.List(new Thing { Id = "nlx", Ip = "203.0.113.13", Doors = new Dictionary<string, string> { { "nanoleaf", "16021" } } }); } catch (HomeTrouble) { outNano = true; }
                Check("as quatro marcas recusam endereço fora da rede", outLifx && outElgato && outGovee && outNano);

                // ---- 2. LIFX UDP mock on 127.0.0.1
                int lifxPower = 0; ushort lifxHue = 0, lifxSat = 0, lifxBri = 32768, lifxKelvin = 4000;
                bool lifxStop = false;
                using (UdpClient srv = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                {
                    int port = ((IPEndPoint)srv.Client.LocalEndPoint).Port;
                    Thread th = new Thread(delegate()
                    {
                        srv.Client.ReceiveTimeout = 500;
                        while (!lifxStop)
                        {
                            try
                            {
                                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                                byte[] data = srv.Receive(ref from);
                                ushort mt; byte[] pay;
                                if (!Lifx.ParsePacket(data, data.Length, out mt, out pay)) continue;
                                if (mt == 2) // GetService -> StateService
                                {
                                    byte[] sp = new byte[5]; sp[0] = 1;
                                    Buffer.BlockCopy(BitConverter.GetBytes(port), 0, sp, 1, 4);
                                    byte[] rep = Lifx.BuildPacket(3, sp, false, false, 1, null);
                                    srv.Send(rep, rep.Length, from);
                                }
                                else if (mt == 101) // Get -> State
                                {
                                    byte[] st = new byte[44];
                                    Buffer.BlockCopy(BitConverter.GetBytes(lifxHue), 0, st, 0, 2);
                                    Buffer.BlockCopy(BitConverter.GetBytes(lifxSat), 0, st, 2, 2);
                                    Buffer.BlockCopy(BitConverter.GetBytes(lifxBri), 0, st, 4, 2);
                                    Buffer.BlockCopy(BitConverter.GetBytes(lifxKelvin), 0, st, 6, 2);
                                    Buffer.BlockCopy(BitConverter.GetBytes((ushort)lifxPower), 0, st, 10, 2);
                                    byte[] lbl = Encoding.UTF8.GetBytes("Mesa Leo");
                                    Buffer.BlockCopy(lbl, 0, st, 12, lbl.Length);
                                    byte[] rep = Lifx.BuildPacket(107, st, false, false, 1, null);
                                    srv.Send(rep, rep.Length, from);
                                }
                                else if (mt == 21 && pay.Length >= 2) lifxPower = BitConverter.ToUInt16(pay, 0);
                                else if (mt == 102 && pay.Length >= 9)
                                {
                                    lifxHue = BitConverter.ToUInt16(pay, 1);
                                    lifxSat = BitConverter.ToUInt16(pay, 3);
                                    lifxBri = BitConverter.ToUInt16(pay, 5);
                                    lifxKelvin = BitConverter.ToUInt16(pay, 7);
                                }
                            }
                            catch (SocketException) { }
                        }
                    });
                    th.IsBackground = true; th.Start();

                    List<KeyValuePair<IPAddress, int>> found = Lifx.Discover(IPAddress.Loopback, port, 600);
                    Thing lx = new Thing { Id = "lx1", Ip = "127.0.0.1", Name = "LIFX" };
                    lx.Doors["lifx"] = port.ToString();
                    Smart.Set(lx, "0", true, 80);
                    Thread.Sleep(50);
                    List<Switch_> sw = Smart.List(lx);
                    Smart.SetColor(lx, "0", "#0000FF", 60);
                    Thread.Sleep(50);
                    Smart.SetTemp(lx, "0", 2700, 50);
                    Thread.Sleep(50);
                    lifxStop = true; th.Join(1000);
                    Check("LIFX descobre, liga, lê estado, ajusta cor e temperatura",
                        found.Count == 1 && sw.Count == 1 && sw[0].On && sw[0].Name == "Mesa Leo" && lifxPower == 65535 && lifxKelvin == 2700 && lifxSat == 0);
                }

                // ---- 3. Elgato Key Light HTTP mock on 127.0.0.1
                int elOn = 0, elBri = 40, elTemp = 200;
                using (MiniHttp srv = new MiniHttp(delegate(string method, string path, string body)
                {
                    if (path != "/elgato/lights") return new KeyValuePair<int, string>(404, "{}");
                    if (method == "PUT")
                    {
                        object o = Ai.Js().DeserializeObject(body);
                        object[] ls = Ai.List(Ai.Get(o, "lights"));
                        if (ls.Length > 0)
                        {
                            if (Ai.Get(ls[0], "on") != null) elOn = Convert.ToInt32(Ai.Get(ls[0], "on"));
                            if (Ai.Get(ls[0], "brightness") != null) elBri = Convert.ToInt32(Ai.Get(ls[0], "brightness"));
                            if (Ai.Get(ls[0], "temperature") != null) elTemp = Convert.ToInt32(Ai.Get(ls[0], "temperature"));
                        }
                    }
                    string json = "{\"numberOfLights\":1,\"lights\":[{\"on\":" + elOn + ",\"brightness\":" + elBri + ",\"temperature\":" + elTemp + "}]}";
                    return new KeyValuePair<int, string>(200, json);
                }))
                {
                    Thing el = new Thing { Id = "el1", Ip = "127.0.0.1", Name = "Key Light" };
                    el.Doors["elgato"] = srv.Port.ToString();
                    Smart.Set(el, "0", true, 75);
                    Smart.SetTemp(el, "0", 3000, 60);
                    List<Switch_> sw = Smart.List(el);
                    bool rgbRejected = false;
                    try { Smart.SetColor(el, "0", "#FF0000"); } catch (HomeTrouble e) { rgbRejected = e.Message.Contains("temperatura"); }
                    Check("Elgato liga, ajusta brilho/mireds e recusa RGB em Key Light",
                        sw.Count == 1 && sw[0].On && sw[0].Bright == 60 && elTemp == Elgato.ToMired(3000) && rgbRejected);
                }

                // ---- 4. Govee UDP mock on 127.0.0.1
                int gvOn = 0, gvBri = 50, gvR = 0, gvG = 0, gvB = 0, gvK = 0;
                bool gvStop = false;
                using (UdpClient srv = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                {
                    int port = ((IPEndPoint)srv.Client.LocalEndPoint).Port;
                    Thread th = new Thread(delegate()
                    {
                        srv.Client.ReceiveTimeout = 500;
                        while (!gvStop)
                        {
                            try
                            {
                                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                                byte[] data = srv.Receive(ref from);
                                object o = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(data));
                                object msg = Ai.Get(o, "msg");
                                string cmd = Ai.Get(msg, "cmd") as string;
                                object val = Ai.Get(msg, "data");
                                if (cmd == "devStatus")
                                {
                                    string rep = "{\"msg\":{\"cmd\":\"devStatus\",\"data\":{\"onOff\":" + gvOn + ",\"brightness\":" + gvBri + ",\"color\":{\"r\":" + gvR + ",\"g\":" + gvG + ",\"b\":" + gvB + "},\"colorTemInKelvin\":" + gvK + "}}}";
                                    byte[] rb = Encoding.UTF8.GetBytes(rep);
                                    srv.Send(rb, rb.Length, from);
                                }
                                else if (cmd == "turn") gvOn = Convert.ToInt32(Ai.Get(val, "value"));
                                else if (cmd == "brightness") gvBri = Convert.ToInt32(Ai.Get(val, "value"));
                                else if (cmd == "colorwc")
                                {
                                    object col = Ai.Get(val, "color");
                                    gvR = Convert.ToInt32(Ai.Get(col, "r"));
                                    gvG = Convert.ToInt32(Ai.Get(col, "g"));
                                    gvB = Convert.ToInt32(Ai.Get(col, "b"));
                                    gvK = Convert.ToInt32(Ai.Get(val, "colorTemInKelvin"));
                                }
                            }
                            catch (SocketException) { }
                        }
                    });
                    th.IsBackground = true; th.Start();

                    Thing gv = new Thing { Id = "gv1", Ip = "127.0.0.1", Name = "Fita Govee" };
                    gv.Doors["govee"] = port.ToString();
                    Smart.Set(gv, "0", true, 65);
                    Smart.SetColor(gv, "0", "#102030", 65);
                    Thread.Sleep(50);
                    List<Switch_> sw1 = Smart.List(gv);
                    bool tinted = gvR == 16 && gvG == 32 && gvB == 48;
                    Smart.SetTemp(gv, "0", 4000, 45);
                    Thread.Sleep(50);
                    List<Switch_> sw2 = Smart.List(gv);
                    gvStop = true; th.Join(1000);
                    Check("Govee liga, lê estado, ajusta cor e temperatura",
                        sw1.Count == 1 && sw1[0].On && sw1[0].Bright == 65 && tinted && sw2[0].Temp == 4000 && gvBri == 45);
                }

                // ---- 5. Nanoleaf HTTP mock with physical button pairing on 127.0.0.1
                bool buttonHeld = false, nlOn = false, tokenValid = true;
                int nlBri = 30, nlHue = 0, nlSat = 0, nlCt = 3500;
                const string fakeToken = "tok-marina-123456";
                using (MiniHttp srv = new MiniHttp(delegate(string method, string path, string body)
                {
                    if (method == "POST" && path == "/api/v1/new")
                    {
                        if (!buttonHeld) return new KeyValuePair<int, string>(403, "{}");
                        return new KeyValuePair<int, string>(200, "{\"auth_token\":\"" + fakeToken + "\"}");
                    }
                    if (!path.StartsWith("/api/v1/" + fakeToken) || !tokenValid)
                        return new KeyValuePair<int, string>(401, "{}");
                    if (method == "PUT" && path.EndsWith("/state"))
                    {
                        object o = Ai.Js().DeserializeObject(body);
                        if (Ai.Get(o, "on") != null) nlOn = Ai.Yes(Ai.Get(o, "on"), "value");
                        if (Ai.Get(o, "brightness") != null) nlBri = Convert.ToInt32(Ai.Get(Ai.Get(o, "brightness"), "value"));
                        if (Ai.Get(o, "hue") != null) nlHue = Convert.ToInt32(Ai.Get(Ai.Get(o, "hue"), "value"));
                        if (Ai.Get(o, "sat") != null) nlSat = Convert.ToInt32(Ai.Get(Ai.Get(o, "sat"), "value"));
                        if (Ai.Get(o, "ct") != null) nlCt = Convert.ToInt32(Ai.Get(Ai.Get(o, "ct"), "value"));
                        return new KeyValuePair<int, string>(204, "");
                    }
                    string st = "{\"name\":\"Painel\",\"state\":{\"on\":{\"value\":" + (nlOn ? "true" : "false") + "},\"brightness\":{\"value\":" + nlBri + "},\"hue\":{\"value\":" + nlHue + "},\"sat\":{\"value\":" + nlSat + "},\"ct\":{\"value\":" + nlCt + "},\"colorMode\":\"ct\"}}";
                    return new KeyValuePair<int, string>(200, st);
                }))
                {
                    Thing nl = new Thing { Id = "nl1", Ip = "127.0.0.1", Name = "Nanoleaf" };
                    nl.Doors["nanoleaf"] = srv.Port.ToString();
                    bool waitsBefore = Smart.Waits(nl);
                    string err403 = Smart.Pair(nl);
                    buttonHeld = true;
                    string paired = Smart.Pair(nl); bool kept = !Smart.Waits(nl);
                    Smart.Set(nl, "0", true, 90);
                    Smart.SetColor(nl, "0", "#00FF00", 80);
                    Smart.SetTemp(nl, "0", 2700, 70);
                    List<Switch_> sw = Smart.List(nl);
                    tokenValid = false;
                    bool cleared = false;
                    try { Smart.List(nl); } catch (HomeTrouble) { cleared = Smart.Waits(nl); }
                    Check("Nanoleaf exige botão, salva token cifrado, controla e limpa em 401",
                        waitsBefore && err403 != null && paired == null && kept && sw.Count == 1 && sw[0].On && sw[0].Bright == 70 && nlCt == 2700 && nlHue == 120 && cleared);
                }
            }
            finally
            {
                Lan.Look(null); Thinker.Look(null);
                Wipe(dir);
            }
        }
    }
}
