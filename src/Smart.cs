using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One light, plug or relay. Bright: from 1 to 100, or -1 when it only goes on and off. Color: 0..0xFFFFFF or -1. Temp: Kelvin (1700..6500) or -1. ColorMode: 1=RGB, 2=CT, 3=HSV, 0=unknown.
    sealed class Switch_ { public string Id, Name; public bool On; public int Bright = -1, Color = -1, Temp = -1, ColorMode; }

    /// Accessories that answer to anybody in the house, by the way their makers document. The ones that only answer to the account of the maker stay out.
    static class Smart
    {
        internal const string Hue = "hue"; internal static readonly string[] Ways = { "hue", "shelly", "wled", "tasmota", "yeelight", "kasa", "lifx", "elgato", "govee", "nanoleaf" };
        internal static string Way(Thing t) { return Array.Find(Ways, delegate(string k) { return t.Door(k) != null; }); }
        /// A Hue bridge or Nanoleaf controller only opens to who pressed its button.
        internal static bool Waits(Thing t) { string w = Way(t); return (w == "hue" && Pockets.Get(Hue, t.Id) == null) || (w == "nanoleaf" && Nanoleaf.Waits(t)); }
        static HomeTrouble Silent { get { return new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); } }
        internal static string Port = ""; // the tests put the one of their invented devices
        static object Ask(Thing t, string method, string path, object body)
        {
            string s = body == null ? null : Ai.Js().Serialize(body); Back b = Yard.Ask(new Uri("http://" + t.Ip + Port + path), method, s == null ? null : Encoding.UTF8.GetBytes(s), s == null ? null : "application/json", null, null, 1 << 20, 4000); if (b == null) throw Silent; if (b.Code == 401) throw new HomeTrouble(Lang.T("Esse aparelho tem senha. Controle ele pelo Home Assistant ou pelo aplicativo da marca.")); if (b.Code >= 300) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); try { return Ai.Js().DeserializeObject(b.Text); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
        }
        /// A relay can be the button of a gate. What closes the house stays out, whatever plug it hangs from.
        internal static bool Guards(Thing t) { string w = Way(t); return (w == "shelly" || w == "tasmota" || w == "kasa") && House.Guards("switch.", t.Title); } internal static string Shut { get { return Lang.T("Portões, portas, fechaduras e alarmes ficam de fora do Box Box, por segurança. Use o aplicativo do aparelho."); } }
        /// A relay whose name does not say what it turns on: it may be the button of a gate. It waits for one yes of the person, kept with the device.
        internal static bool Vague(Thing t)
        {
            string w = Way(t); return !t.Sure && t.Kind != "light" && (w == "shelly" || w == "tasmota" || w == "kasa") && !Guards(t) && !Regex.IsMatch(Talk.Plain(t.Title).Replace('_', ' ').Replace('-', ' '), @"\b(?:luz|luzes|lampadas?|luminarias?|lustre|spots?|refletor|abajur|leds?|fita|pisca|arvore|lights?|lamps?|bulb|tomadas?|plug|outlet|ventilador|exaustor|fan|heater|aquecedor|chuveiro|cafeteira|coffee|chaleira|geladeira|freezer|fogao|forno|micro ?ondas|maquina|lavadora|secadora|tv|televisao|som|radio|caixa|computador|pc|monitor|impressora|roteador|carregador|charger|bomba|irrigacao|aquario|ar condicionado|umidificador)\b");
        }
        internal static string Unsure(Thing t) { return t.Title + Lang.T(": o nome desse relé não diz o que ele liga, e um relé pode ser o botão de um portão."); }
        internal static bool Allow(string id) { bool found = false; return Lan.Edit(delegate(Lan w) { Thing y = w.Find(id); if (y != null) found = y.Sure = true; }) && found; }
        static int Number(object o) { try { return o == null ? 0 : (int)Math.Round(Convert.ToDouble(o, CultureInfo.InvariantCulture)); } catch (InvalidCastException) { return 0; } catch (FormatException) { return 0; } catch (OverflowException) { return 0; } }
        static int Part(object o, int of) { return Math.Max(1, Math.Min(100, (int)Math.Round(Number(o) * 100.0 / of))); }

        /// After the button of the bridge or Nanoleaf controller is pressed. null when it worked.
        internal static string Pair(Thing t) { if (Way(t) == "nanoleaf") return Nanoleaf.Pair(t); bool press; return Pair(t, out press); }
        /// One click, and then the button of the bridge or Nanoleaf controller in the time it needs. Asks every two seconds.
        internal static string Pair(Thing t, int seconds, Action<int> sleep) { if (Way(t) == "nanoleaf") return Nanoleaf.Pair(t, seconds, sleep); bool press; for (int gone = 0; ; gone += 2) { string bad = Pair(t, out press); if (bad == null || !press || gone >= seconds) return bad; sleep(2000); } }
        static string Pair(Thing t, out bool press)
        {
            object[] l = Ai.List(Ask(t, "POST", "/api", Ai.Map("devicetype", "boxbox#pc"))); object o = l.Length == 0 ? null : l[0]; string key = Ai.Get(Ai.Get(o, "success"), "username") as string; press = false; if (key != null && Regex.IsMatch(key, @"^[\w-]{10,100}$")) return Pockets.Put(Hue, t.Id, key) ? null : Lang.T("Não consegui gravar. Tente de novo."); press = Number(Ai.Get(Ai.Get(o, "error"), "type")) == 101; return press ? Lang.T("Não percebi o botão da ponte Hue. Toque em Ligar de novo e aperte o botão redondo dela.") : Lang.T("A ponte Hue recusou o pedido.");
        }
        internal static List<Switch_> List(Thing t)
        {
            Lan.Settle(t);
            List<Switch_> l = new List<Switch_>(); string w = Way(t); if (w == null || Waits(t)) return l; if (w == "lifx") return Lifx.List(t); if (w == "elgato") return Elgato.List(t); if (w == "govee") return Govee.List(t); if (w == "nanoleaf") return Nanoleaf.List(t); if (w == "hue") { Dictionary<string, object> d = Ask(t, "GET", "/api/" + Pockets.Get(Hue, t.Id) + "/lights", null) as Dictionary<string, object>; if (d == null) { Pockets.Put(Hue, t.Id, null); throw new HomeTrouble(Lang.T("A ponte Hue esqueceu este computador. Ligue de novo.")); } foreach (KeyValuePair<string, object> x in d) { if (!Regex.IsMatch(x.Key, @"^\d{1,4}$") || l.Count >= 100) continue; object s = Ai.Get(x.Value, "state"); Switch_ sw = new Switch_ { Id = x.Key, Name = Yard.Clean(Ai.Get(x.Value, "name") as string) ?? x.Key, On = Ai.Yes(s, "on"), Bright = Ai.Get(s, "bri") == null ? -1 : Part(Ai.Get(s, "bri"), 254) }; string cm = Ai.Get(s, "colormode") as string; sw.ColorMode = cm == "ct" ? 2 : cm == "hs" || cm == "xy" ? 1 : 0; int ct = Number(Ai.Get(s, "ct")); if (Ai.Get(s, "ct") != null && ct >= 153 && ct <= 500) sw.Temp = (int)Math.Round(1000000.0 / ct); if (Ai.Get(s, "hue") != null && Ai.Get(s, "sat") != null) { Rgb c = Rgb.Hsv((Number(Ai.Get(s, "hue")) & 65535) / 65535.0, Math.Max(0, Math.Min(254, Number(Ai.Get(s, "sat")))) / 254.0, 1); sw.Color = c.Byte(0) << 16 | c.Byte(1) << 8 | c.Byte(2); } l.Add(sw); } Learn(t, l); return l; }
            Switch_ one = new Switch_ { Id = "0", Name = t.Title }; if (w == "wled") { object o = Ask(t, "GET", "/json/state", null); if (o == null) throw Silent; one.On = Ai.Yes(o, "on"); one.Bright = Part(Ai.Get(o, "bri"), 255); object[] seg = Ai.List(Ai.Get(o, "seg")); if (seg.Length > 0) { object[] cols = Ai.List(Ai.Get(seg[0], "col")); object[] c0 = cols.Length > 0 ? Ai.List(cols[0]) : new object[0]; if (c0.Length >= 3) { int rr = Math.Max(0, Math.Min(255, Number(c0[0]))), gg = Math.Max(0, Math.Min(255, Number(c0[1]))), bb = Math.Max(0, Math.Min(255, Number(c0[2]))); one.Color = (rr << 16) | (gg << 8) | bb; one.ColorMode = 1; } } }
            else if (w == "shelly") { if (t.Door("shelly") == "1") { object o = Ask(t, "GET", "/status", null); object[] r = Ai.List(Ai.Get(o, "relays")), g = Ai.List(Ai.Get(o, "lights")); if (r.Length == 0 && g.Length == 0) return l; for (int i = 0; i < r.Length && i < 8; i++) l.Add(new Switch_ { Id = i.ToString(), Name = t.Title + (r.Length > 1 ? " " + (i + 1) : ""), On = Ai.Yes(r[i], "ison") }); if (r.Length == 0) l.Add(new Switch_ { Id = "light", Name = t.Title, On = Ai.Yes(g[0], "ison"), Bright = Ai.Get(g[0], "brightness") == null ? -1 : Part(Ai.Get(g[0], "brightness"), 100) }); return l; } Dictionary<string, object> all = Ask(t, "GET", "/rpc/Shelly.GetStatus", null) as Dictionary<string, object>; if (all == null) throw Silent; foreach (KeyValuePair<string, object> x in all) { Match m = Regex.Match(x.Key, @"^(switch|light):(\d)$"); if (m.Success) l.Add(new Switch_ { Id = x.Key, Name = t.Title, On = Ai.Yes(x.Value, "output"), Bright = m.Groups[1].Value == "light" ? Part(Ai.Get(x.Value, "brightness"), 100) : -1 }); } if (l.Count > 1) for (int i = 0; i < l.Count; i++) l[i].Name += " " + (i + 1); return l; }
            else if (w == "tasmota") one.On = (Ai.Get(Ask(t, "GET", "/cm?cmnd=Power", null), "POWER") as string ?? Ai.Get(Ask(t, "GET", "/cm?cmnd=Power1", null), "POWER1") as string) == "ON";
            else if (w == "yeelight") { object[] r = Ai.List(Ai.Get(Bulb(t, "get_prop", "power", "bright", "color_mode", "rgb", "ct"), "result")); if (r.Length < 2) throw Silent; one.On = r[0] as string == "on"; one.Bright = Part(int.Parse(Regex.Match(r[1] as string ?? "", @"^\d{1,3}|$").Value.PadLeft(1, '0')), 100); if (r.Length >= 5) { int cm, rgb, ct; if (int.TryParse(r[2] as string ?? "", out cm) && cm >= 1 && cm <= 3) one.ColorMode = cm; if (int.TryParse(r[3] as string ?? "", out rgb) && rgb >= 0 && rgb <= 16777215) one.Color = rgb; if (int.TryParse(r[4] as string ?? "", out ct) && ct >= YeelightMinK && ct <= YeelightMaxK) one.Temp = ct; } }
            else { object s = Ai.Get(Ai.Get(Kasa(t, "{\"system\":{\"get_sysinfo\":{}}}"), "system"), "get_sysinfo"); if (s == null) throw Silent; one.On = Number(Ai.Get(s, "relay_state")) == 1; } l.Add(one); return l;
        }
        /// The names of the lamps stay with the bridge, so that a sentence can be understood without asking it again.
        static void Learn(Thing t, List<Switch_> l) { if (l.TrueForAll(delegate(Switch_ x) { return t.Door("lamp " + x.Id) == x.Name; })) return; Lan.Edit(delegate(Lan w) { Thing y = w.Find(t.Id); if (y != null) foreach (Switch_ x in l) y.Doors["lamp " + x.Id] = x.Name; }); }
        /// bright: -1 leaves it as it is.
        internal static void Set(Thing t, string id, bool on, int bright)
        {
            Lan.Settle(t);
            string w = Way(t), word = on ? "on" : "off"; if (w == null || !Regex.IsMatch(id ?? "", @"^(?:\d{1,4}|light|(?:switch|light):\d)$")) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede.")); if (Guards(t)) throw new HomeTrouble(Shut); if (!id.StartsWith("light", StringComparison.Ordinal) && Vague(t)) throw new HomeTrouble(Unsure(t) + Lang.T(" Confirme uma vez em Rede de casa, na linha dele.")); if (bright > 100) bright = 100; if (bright == 0) { on = false; word = "off"; bright = -1; }
            if (w == "lifx") { Lifx.Set(t, on, bright); return; }
            if (w == "elgato") { Elgato.Set(t, id, on, bright); return; }
            if (w == "govee") { Govee.Set(t, on, bright); return; }
            if (w == "nanoleaf") { Nanoleaf.Set(t, on, bright); return; }
            if (w == "hue") { string key = Pockets.Get(Hue, t.Id); if (key == null) throw new HomeTrouble(Lang.T("Ligue a ponte Hue antes, em Rede de casa.")); Dictionary<string, object> s = Ai.Map("on", on); if (on && bright > 0) s["bri"] = Math.Max(1, bright * 254 / 100); object[] r = Ai.List(Ask(t, "PUT", "/api/" + key + "/lights/" + id + "/state", s)); if (r.Length > 0 && Ai.Get(r[0], "error") != null) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); }
            else if (w == "wled") { Dictionary<string, object> s = Ai.Map("on", on); if (on && bright > 0) s["bri"] = Math.Max(1, bright * 255 / 100); Ask(t, "POST", "/json/state", s); }
            else if (w == "shelly") { Match m = Regex.Match(id, @"^(switch|light):(\d)$"); if (m.Success) Ask(t, "GET", "/rpc/" + (m.Groups[1].Value == "light" ? "Light" : "Switch") + ".Set?id=" + m.Groups[2].Value + "&on=" + (on ? "true" : "false") + (on && bright > 0 && m.Groups[1].Value == "light" ? "&brightness=" + bright : ""), null); else if (id == "light") Ask(t, "GET", "/light/0?turn=" + word + (on && bright > 0 ? "&brightness=" + bright : ""), null); else Ask(t, "GET", "/relay/" + id + "?turn=" + word, null); }
            else if (w == "tasmota") Ask(t, "GET", "/cm?cmnd=Power%20" + word, null);
            else if (w == "yeelight") { List<object[]> calls = new List<object[]> { new object[] { "set_power", word, "smooth", 400 } }; if (on && bright > 0) calls.Add(new object[] { "set_bright", bright, "smooth", 400 }); BulbRun(t, calls.ToArray()); }
            else if (Number(Ai.Get(Ai.Get(Ai.Get(Kasa(t, "{\"system\":{\"set_relay_state\":{\"state\":" + (on ? 1 : 0) + "}}}"), "system"), "set_relay_state"), "err_code") ?? 1) != 0) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
        }
        internal const int YeelightMinK = 1700, YeelightMaxK = 6500;
        /// Approximates a color temperature in Kelvin (1700..6500 K) as an RGB color for devices without a white-temperature channel.
        internal static Rgb KelvinRgb(int kelvin)
        {
            double t = Math.Max(YeelightMinK, Math.Min(YeelightMaxK, kelvin)) / 100.0;
            double g = Math.Max(0, Math.Min(255, 99.4708025861 * Math.Log(t) - 161.1195681661)) / 255.0;
            double b = t <= 19 ? 0 : Math.Max(0, Math.Min(255, 138.5177312231 * Math.Log(t - 10) - 305.0447927307)) / 255.0;
            return new Rgb(1, g, b);
        }
        static int Mired(int kelvin) { return Math.Max(153, Math.Min(500, (int)Math.Round(1000000.0 / Math.Max(YeelightMinK, Math.Min(YeelightMaxK, kelvin))))); }
        /// Changes the RGB color of a Yeelight, Philips Hue or WLED light (turns it on if needed). id: light number for Hue, ignored for Yeelight/WLED.
        internal static void SetColor(Thing t, string id, int r, int g, int b, int bright = -1, int ms = 400)
        {
            string w = Way(t); if (w != "yeelight" && w != "hue" && w != "wled" && w != "lifx" && w != "elgato" && w != "govee" && w != "nanoleaf") throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
            Lan.Settle(t);
            r = Math.Max(0, Math.Min(255, r)); g = Math.Max(0, Math.Min(255, g)); b = Math.Max(0, Math.Min(255, b));
            if (bright > 100) bright = 100;
            if (w == "lifx") { Lifx.SetColor(t, r, g, b, bright, ms); return; }
            if (w == "elgato") { Elgato.SetColor(t, id, r, g, b, bright); return; }
            if (w == "govee") { Govee.SetColor(t, r, g, b, bright); return; }
            if (w == "nanoleaf") { Nanoleaf.SetColor(t, r, g, b, bright); return; }
            if (w == "yeelight")
            {
                int rgb = Math.Max(1, (r << 16) | (g << 8) | b); // some Yeelight firmwares reject 0 as invalid params
                string effect = ms < 30 ? "sudden" : "smooth"; int dur = ms < 30 ? 0 : Math.Min(60000, ms);
                List<object[]> calls = new List<object[]> { new object[] { "set_power", "on", effect, dur }, new object[] { "set_rgb", rgb, effect, dur } };
                if (bright > 0) calls.Add(new object[] { "set_bright", bright, effect, dur });
                BulbRun(t, calls.ToArray());
                return;
            }
            if (w == "hue")
            {
                if (id == null || !Regex.IsMatch(id, @"^\d{1,4}$")) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
                string key = Pockets.Get(Hue, t.Id); if (key == null) throw new HomeTrouble(Lang.T("Ligue a ponte Hue antes, em Rede de casa."));
                double h, s, v; new Rgb(r / 255.0, g / 255.0, b / 255.0).ToHsv(out h, out s, out v);
                Dictionary<string, object> body = Ai.Map("on", true, "hue", (int)Math.Round(h * 65535) & 65535, "sat", Math.Max(0, Math.Min(254, (int)Math.Round(s * 254))));
                if (bright > 0) body["bri"] = Math.Max(1, bright * 254 / 100);
                object[] res = Ai.List(Ask(t, "PUT", "/api/" + key + "/lights/" + id + "/state", body));
                if (res.Length > 0 && Ai.Get(res[0], "error") != null) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                return;
            }
            Dictionary<string, object> ws = Ai.Map("on", true, "seg", new object[] { Ai.Map("col", new object[] { new int[] { r, g, b } }) });
            if (bright > 0) ws["bri"] = Math.Max(1, bright * 255 / 100);
            Ask(t, "POST", "/json/state", ws);
        }
        internal static void SetColor(Thing t, string id, Rgb c, int bright = -1, int ms = 400) { SetColor(t, id, c.Byte(0), c.Byte(1), c.Byte(2), bright, ms); }
        internal static void SetColor(Thing t, string id, string hex, int bright = -1, int ms = 400) { Rgb c; if (!Rgb.TryHex(hex ?? "", out c)) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); SetColor(t, id, c, bright, ms); }
        internal static void SetColor(Thing t, int r, int g, int b, int bright = -1, int ms = 400) { SetColor(t, null, r, g, b, bright, ms); }
        internal static void SetColor(Thing t, Rgb c, int bright = -1, int ms = 400) { SetColor(t, null, c.Byte(0), c.Byte(1), c.Byte(2), bright, ms); }
        internal static void SetColor(Thing t, string hex, int bright = -1, int ms = 400) { SetColor(t, null, hex, bright, ms); }
        /// Changes the color temperature of a Yeelight, Philips Hue or WLED light in Kelvin (clamped to 1700..6500 K).
        internal static void SetTemp(Thing t, string id, int kelvin, int bright = -1, int ms = 400)
        {
            string w = Way(t); if (w != "yeelight" && w != "hue" && w != "wled" && w != "lifx" && w != "elgato" && w != "govee" && w != "nanoleaf") throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
            Lan.Settle(t);
            if (bright > 100) bright = 100;
            if (w == "lifx") { Lifx.SetTemp(t, kelvin, bright, ms); return; }
            if (w == "elgato") { Elgato.SetTemp(t, id, kelvin, bright); return; }
            if (w == "govee") { Govee.SetTemp(t, kelvin, bright); return; }
            if (w == "nanoleaf") { Nanoleaf.SetTemp(t, kelvin, bright); return; }
            kelvin = Math.Max(YeelightMinK, Math.Min(YeelightMaxK, kelvin));
            if (w == "yeelight")
            {
                string effect = ms < 30 ? "sudden" : "smooth"; int dur = ms < 30 ? 0 : Math.Min(60000, ms);
                List<object[]> calls = new List<object[]> { new object[] { "set_power", "on", effect, dur }, new object[] { "set_ct_abx", kelvin, effect, dur } };
                if (bright > 0) calls.Add(new object[] { "set_bright", bright, effect, dur });
                BulbRun(t, calls.ToArray());
                return;
            }
            if (w == "hue")
            {
                if (id == null || !Regex.IsMatch(id, @"^\d{1,4}$")) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
                string key = Pockets.Get(Hue, t.Id); if (key == null) throw new HomeTrouble(Lang.T("Ligue a ponte Hue antes, em Rede de casa."));
                Dictionary<string, object> body = Ai.Map("on", true, "ct", Mired(kelvin));
                if (bright > 0) body["bri"] = Math.Max(1, bright * 254 / 100);
                object[] res = Ai.List(Ask(t, "PUT", "/api/" + key + "/lights/" + id + "/state", body));
                if (res.Length > 0 && Ai.Get(res[0], "error") != null) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                return;
            }
            Rgb c = KelvinRgb(kelvin);
            Dictionary<string, object> ws = Ai.Map("on", true, "seg", new object[] { Ai.Map("col", new object[] { new int[] { c.Byte(0), c.Byte(1), c.Byte(2) } }) });
            if (bright > 0) ws["bri"] = Math.Max(1, bright * 255 / 100);
            Ask(t, "POST", "/json/state", ws);
        }
        internal static void SetTemp(Thing t, int kelvin, int bright = -1, int ms = 400) { SetTemp(t, null, kelvin, bright, ms); }
        /// Runs one or more Yeelight JSON-RPC commands on a single TCP connection, checking every answer for errors.
        static object[] BulbRun(Thing t, params object[][] calls)
        {
            int port; if (!int.TryParse(t.Door("yeelight"), out port)) port = 55443;
            object[] answers = new object[calls.Length];
            try
            {
                using (TcpClient c = new TcpClient()) using (Stream s = Line_.Dial(c, t.Ip, port, false, 4000))
                {
                    for (int idx = 0; idx < calls.Length; idx++)
                    {
                        int id = idx + 1;
                        string method = (string)calls[idx][0];
                        object[] args = new object[calls[idx].Length - 1];
                        Array.Copy(calls[idx], 1, args, 0, args.Length);
                        byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(Ai.Map("id", id, "method", method, "params", args)) + "\r\n");
                        s.Write(b, 0, b.Length); s.Flush();
                        object matched = null;
                        for (int n = 0; n < 8; n++)
                        {
                            StringBuilder l = new StringBuilder(); int x;
                            while ((x = s.ReadByte()) != 10) { if (x < 0 || l.Length > 8192) throw Silent; l.Append((char)x); }
                            object o = Ai.Js().DeserializeObject(l.ToString());
                            if (Ai.Get(o, "id") != null && Number(Ai.Get(o, "id")) == id) { matched = o; break; }
                        }
                        if (matched == null) throw Silent;
                        if (Ai.Get(matched, "error") != null) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                        answers[idx] = matched;
                    }
                    return answers;
                }
            }
            catch (HomeTrouble) { throw; } catch (IOException) { throw Silent; } catch (ArgumentException) { throw Silent; } catch (InvalidOperationException) { throw Silent; } catch (SocketException) { throw Silent; }
        }
        /// One line of text there and one back. https://www.yeelight.com/download/Yeelight_Inter-Operation_Spec.pdf
        static object Bulb(Thing t, string what, params object[] with)
        {
            object[] call = new object[with.Length + 1]; call[0] = what; Array.Copy(with, 0, call, 1, with.Length);
            return BulbRun(t, call)[0];
        }
        /// The old plugs of TP-Link hide the text with each letter of the one before.
        internal static byte[] Hide(string text) { byte[] b = Encoding.UTF8.GetBytes(text), r = new byte[b.Length + 4]; r[0] = (byte)(b.Length >> 24); r[1] = (byte)(b.Length >> 16); r[2] = (byte)(b.Length >> 8); r[3] = (byte)b.Length; byte k = 171; for (int i = 0; i < b.Length; i++) r[4 + i] = k = (byte)(b[i] ^ k); return r; }
        internal static string Bare(byte[] b) { byte[] r = new byte[b.Length]; byte k = 171; for (int i = 0; i < b.Length; i++) { r[i] = (byte)(b[i] ^ k); k = b[i]; } return Encoding.UTF8.GetString(r); }
        internal static object Kasa(Thing t, string what)
        {
            int port; if (!int.TryParse(t.Door("kasa"), out port)) port = 9999; try { using (TcpClient c = new TcpClient()) using (Stream s = Line_.Dial(c, t.Ip, port, false, 4000)) { byte[] b = Hide(what), h = new byte[4]; s.Write(b, 0, b.Length); int have = 0; while (have < 4) { int k = s.Read(h, have, 4 - have); if (k <= 0) throw Silent; have += k; } int n = h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3]; if (n < 2 || n > 65536) throw Silent; byte[] all = new byte[n]; have = 0; while (have < n) { int k = s.Read(all, have, n - have); if (k <= 0) throw Silent; have += k; } return Ai.Js().DeserializeObject(Bare(all)); } }
            catch (IOException) { throw Silent; } catch (ArgumentException) { throw Silent; } catch (InvalidOperationException) { throw Silent; } catch (SocketException) { throw Silent; }
        }
    }
}
