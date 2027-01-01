using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        static void Yeelight_()
        {
            bool on = false, whiteOnly = false;
            int bright = 80, colorMode = 1, rgb = 0x3366CC, ct = 4000;
            List<string> seen = new List<string>();
            using (Toy t = new Toy(delegate(Stream s)
            {
                using (StreamReader r = new StreamReader(s, Encoding.UTF8, false, 1024, true))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        lock (seen) seen.Add(line);
                        object o = Ai.Js().DeserializeObject(line);
                        int id = Convert.ToInt32(Ai.Get(o, "id"));
                        string method = Ai.Get(o, "method") as string;
                        object[] p = Ai.List(Ai.Get(o, "params"));
                        // Send an unsolicited property notification first to ensure id filtering works.
                        byte[] note = Encoding.UTF8.GetBytes("{\"method\":\"props\",\"params\":{\"power\":\"" + (on ? "on" : "off") + "\"}}\r\n");
                        s.Write(note, 0, note.Length);
                        string reply;
                        if (method == "get_prop")
                        {
                            reply = "{\"id\":" + id + ",\"result\":[\"" + (on ? "on" : "off") + "\",\"" + bright + "\",\"" + colorMode + "\",\"" + (whiteOnly ? "" : rgb.ToString()) + "\",\"" + ct + "\"]}";
                        }
                        else if (method == "set_power") { on = p[0] as string == "on"; reply = "{\"id\":" + id + ",\"result\":[\"ok\"]}"; }
                        else if (method == "set_bright") { bright = Convert.ToInt32(p[0]); reply = "{\"id\":" + id + ",\"result\":[\"ok\"]}"; }
                        else if (method == "set_rgb")
                        {
                            if (whiteOnly) reply = "{\"id\":" + id + ",\"error\":{\"code\":-5001,\"message\":\"invalid params\"}}";
                            else { rgb = Convert.ToInt32(p[0]); colorMode = 1; reply = "{\"id\":" + id + ",\"result\":[\"ok\"]}"; }
                        }
                        else if (method == "set_ct_abx") { ct = Convert.ToInt32(p[0]); colorMode = 2; reply = "{\"id\":" + id + ",\"result\":[\"ok\"]}"; }
                        else reply = "{\"id\":" + id + ",\"error\":{\"code\":-1,\"message\":\"unsupported\"}}";
                        byte[] b = Encoding.UTF8.GetBytes(reply + "\r\n");
                        s.Write(b, 0, b.Length); s.Flush();
                    }
                }
            }))
            {
                Thing lamp = new Thing { Id = "y1", Ip = "127.0.0.1", Kind = "light", Name = "Abajur da Marina" };
                lamp.Doors["yeelight"] = t.Port.ToString();

                // 1. Reads power, brightness, color_mode, rgb and ct (ignoring notification without id).
                Switch_ s0 = Smart.List(lamp)[0];
                Check("Yeelight lê brilho, modo, cor e temperatura", !s0.On && s0.Bright == 80 && s0.ColorMode == 1 && s0.Color == 0x3366CC && s0.Temp == 4000);

                // 2. SetColor RGB + brightness on a single TCP connection.
                int callsBefore = t.Calls;
                lock (seen) seen.Clear();
                Smart.SetColor(lamp, 255, 128, 64, 75);
                Switch_ s1 = Smart.List(lamp)[0];
                Check("Yeelight ajusta cor RGB e brilho em uma conexão só", t.Calls == callsBefore + 2 && s1.On && s1.Bright == 75 && s1.ColorMode == 1 && s1.Color == 0xFF8040 && seen.Exists(delegate(string x) { return x.Contains("\"set_rgb\"") && x.Contains("16744512") && x.Contains("\"smooth\""); }));

                // 3. SetColor from hex and Rgb struct; invalid hex is rejected.
                Smart.SetColor(lamp, "#336699");
                bool hexOk = Smart.List(lamp)[0].Color == 0x336699;
                Smart.SetColor(lamp, new Rgb(0, 1, 0));
                bool rgbOk = Smart.List(lamp)[0].Color == 0x00FF00;
                bool badHex = false;
                try { Smart.SetColor(lamp, "cor-errada"); } catch (HomeTrouble) { badHex = true; }
                Check("Yeelight aceita hex e Rgb e recusa hex inválido", hexOk && rgbOk && badHex);

                // 4. SetTemp in Kelvin + clamping + sudden mode.
                lock (seen) seen.Clear();
                Smart.SetTemp(lamp, 2700, 60);
                Switch_ s2 = Smart.List(lamp)[0];
                Check("Yeelight ajusta temperatura da luz em Kelvin", s2.ColorMode == 2 && s2.Temp == 2700 && s2.Bright == 60 && seen.Exists(delegate(string x) { return x.Contains("\"set_ct_abx\"") && x.Contains("2700"); }));

                lock (seen) seen.Clear();
                Smart.SetTemp(lamp, 1000, -1, 0);
                bool minOk = Smart.List(lamp)[0].Temp == 1700 && seen.Exists(delegate(string x) { return x.Contains("\"sudden\""); });
                Smart.SetTemp(lamp, 9000);
                bool maxOk = Smart.List(lamp)[0].Temp == 6500;
                Check("Yeelight limita temperatura entre 1700 K e 6500 K e aceita troca rápida", minOk && maxOk);

                // 5. White-only bulb: empty rgb -> Color == -1; set_rgb error -> HomeTrouble.
                whiteOnly = true; ct = 4000;
                Switch_ sw = Smart.List(lamp)[0];
                bool refused = false;
                try { Smart.SetColor(lamp, 255, 0, 0); } catch (HomeTrouble) { refused = true; }
                Check("Yeelight só branca devolve sem cor e avisa se recusar RGB", sw.Color == -1 && sw.Temp == 4000 && refused);

                // 6. Outside-LAN address is refused.
                Thing outside = new Thing { Id = "y2", Ip = "203.0.113.9", Kind = "light" };
                outside.Doors["yeelight"] = "55443";
                bool blocked = false;
                try { Smart.SetTemp(outside, 3000); } catch (HomeTrouble) { blocked = true; }
                Check("Yeelight recusa endereço fora da rede", blocked);
            }
        }
    }
}
