using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        static void HomeTalkMore_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-talkmore-" + Guid.NewGuid());
            Directory.CreateDirectory(dir);
            bool wasPlain = Telly.Plain;
            try
            {
                Lan.Look(dir); Thinker.Look(dir); Telly.Plain = true;
                int idx = 0; double pos = 65; string[] titles = { "Primeira", "Segunda" };
                int yRgb = 0, yCt = 0; string wBody = "", hBody = "";
                using (Toy cast = new Toy(delegate(Stream s)
                {
                    for (int n = 0; n < 8; n++)
                    {
                        byte[] h = new byte[4]; if (s.Read(h, 0, 4) < 4) return;
                        int size = h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3];
                        byte[] b = new byte[size]; int have = 0;
                        while (have < size) { int k = s.Read(b, have, size - have); if (k <= 0) return; have += k; }
                        object o = Ai.Js().DeserializeObject(Telly.CastText(b) ?? "{}");
                        string kind = Ai.Get(o, "type") as string;
                        string reply = null; string ns = "urn:x-cast:com.google.cast.media";
                        if (kind == "GET_STATUS" && Convert.ToInt32(Ai.Get(o, "requestId")) == 1)
                        {
                            ns = "urn:x-cast:com.google.cast.receiver";
                            reply = "{\"type\":\"RECEIVER_STATUS\",\"status\":{\"volume\":{\"level\":0.5,\"muted\":false},\"applications\":[{\"displayName\":\"Player\",\"transportId\":\"t1\",\"sessionId\":\"s1\"}]}}";
                        }
                        else if (kind == "GET_STATUS")
                            reply = "{\"type\":\"MEDIA_STATUS\",\"status\":[{\"mediaSessionId\":1,\"playerState\":\"PLAYING\",\"currentTime\":" + pos.ToString(CultureInfo.InvariantCulture) + ",\"media\":{\"duration\":180,\"metadata\":{\"title\":\"" + titles[idx] + "\",\"artist\":\"Leo\"}}}]}";
                        else if (kind == "SEEK")
                        {
                            pos = Convert.ToDouble(Ai.Get(o, "currentTime"), CultureInfo.InvariantCulture);
                            reply = "{\"type\":\"MEDIA_STATUS\",\"status\":[{\"mediaSessionId\":1,\"playerState\":\"PLAYING\",\"currentTime\":" + pos.ToString(CultureInfo.InvariantCulture) + "}]}";
                        }
                        else if (kind == "QUEUE_NEXT") { idx = 1; pos = 0; reply = "{\"type\":\"MEDIA_STATUS\",\"status\":[{\"mediaSessionId\":1,\"playerState\":\"PLAYING\",\"currentTime\":0}]}"; }
                        else if (kind == "QUEUE_PREV") { idx = 0; pos = 0; reply = "{\"type\":\"MEDIA_STATUS\",\"status\":[{\"mediaSessionId\":1,\"playerState\":\"PLAYING\",\"currentTime\":0}]}"; }
                        if (reply != null) { byte[] p = Telly.CastPack("sender-0", ns, reply); s.Write(p, 0, p.Length); s.Flush(); }
                    }
                }))
                using (Toy bulb = new Toy(delegate(Stream s)
                {
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8, false, 1024, true))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            object o = Ai.Js().DeserializeObject(line);
                            int id = Convert.ToInt32(Ai.Get(o, "id"));
                            string method = Ai.Get(o, "method") as string;
                            object[] p = Ai.List(Ai.Get(o, "params"));
                            if (method == "set_rgb") yRgb = Convert.ToInt32(p[0]);
                            if (method == "set_ct_abx") yCt = Convert.ToInt32(p[0]);
                            byte[] ok = Encoding.UTF8.GetBytes("{\"id\":" + id + ",\"result\":[\"ok\"]}\r\n");
                            s.Write(ok, 0, ok.Length); s.Flush();
                        }
                    }
                }))
                using (Toy web = Toy.Web(delegate(string q)
                {
                    if (q.StartsWith("POST /json/state")) { wBody = q; return Ok_("{\"success\":true}"); }
                    if (q.StartsWith("PUT /api/")) { hBody = q; return Ok_("[{\"success\":{}}]"); }
                    return Ok_("{}");
                }))
                {
                    Smart.Port = ":" + web.Port;
                    Lan.Edit(delegate(Lan w)
                    {
                        w.When = "2026-05-20 11:50:00";
                        Thing c = new Thing { Id = "c1", Ip = "127.0.0.1", Kind = "speaker", Name = "Chromecast da sala", Here = true }; c.Doors["cast"] = cast.Port.ToString(); w.All.Add(c);
                        Thing y = new Thing { Id = "y1", Ip = "127.0.0.1", Kind = "light", Name = "Abajur do quarto", Here = true }; y.Doors["yeelight"] = bulb.Port.ToString(); w.All.Add(y);
                        Thing wl = new Thing { Id = "w1", Ip = "127.0.0.1", Kind = "light", Name = "Fita da mesa", Here = true }; wl.Doors["wled"] = "1"; w.All.Add(wl);
                        Thing h = new Thing { Id = "h1", Ip = "127.0.0.1", Kind = "hub", Name = "Ponte", Here = true }; h.Doors["hue"] = "1"; h.Doors["lamp 2"] = "Escada"; w.All.Add(h);
                    });
                    Pockets.Put(Smart.Hue, "h1", "chave-hue-talk");

                    Diary d = new Diary(); Around a = new Around(); a.Now = new DateTime(2026, 5, 20, 12, 0, 0);
                    Func<string, Reply> ask = delegate(string s) { return HomeTalk.Answer(s, " " + string.Join(" ", Talk.Words(s).ToArray()) + " ", d, a); };

                    // Cast info, step and queue
                    Reply info = ask("o que está tocando no chromecast da sala?");
                    string said = info != null && info.Later != null ? info.Later() : "";
                    Check("conversa lê o que está tocando no Cast", said.Contains("Primeira") && said.Contains("Leo") && said.Contains("1:05 / 3:00"));

                    ask("avança 30 segundos no chromecast da sala").Later();
                    Check("conversa avança no Cast", Math.Abs(pos - 95) < .01);
                    ask("volta 15 segundos no chromecast da sala").Later();
                    Check("conversa volta no Cast", Math.Abs(pos - 80) < .01);
                    ask("pula a música no chromecast da sala").Later();
                    Check("conversa pula para próxima faixa no Cast", idx == 1);
                    ask("música anterior no chromecast da sala").Later();
                    Check("conversa volta faixa anterior no Cast", idx == 0);

                    // Yeelight color and temperature
                    ask("deixa o abajur do quarto azul").Later();
                    Check("conversa muda cor da Yeelight", yRgb == 0x0000FF);
                    ask("deixa o abajur do quarto branco quente").Later();
                    Check("conversa muda temperatura da Yeelight para quente", yCt == 2700);
                    ask("coloca o abajur do quarto em 4200k").Later();
                    Check("conversa muda temperatura da Yeelight por valor Kelvin", yCt == 4200);

                    // WLED & Hue color
                    ask("muda a cor da fita da mesa para verde").Later();
                    Check("conversa muda cor do WLED", wBody.Contains("[0,255,0]"));
                    ask("deixa a escada vermelho").Later();
                    Check("conversa muda cor de lâmpada atrás da ponte Hue", hBody.Contains("/lights/2/state") && hBody.Contains("\"hue\":0"));

                    // Unrelated phrases stay untouched
                    Check("frases sem aparelho da casa continuam fora", ask("deixa o cabelo azul") == null && ask("o que está tocando na rádio?") == null && ask("avança a conversa") == null);
                }
            }
            finally
            {
                Smart.Port = ""; Telly.Plain = wasPlain;
                Lan.Look(null); Thinker.Look(null);
                Wipe(dir);
            }
        }
    }
}
