using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Nanoleaf OpenAPI over local HTTP (mDNS _nanoleafapi._tcp, default port 16021).
    /// Pairing uses the physical power button on the device (hold 5-7 seconds), no cloud password needed.
    static class Nanoleaf
    {
        internal const string Slot = "nanoleaf";
        internal const int DefaultPort = 16021;
        internal const int MinK = 1200, MaxK = 6500;

        static int PortOf(Thing t)
        {
            int p;
            return t != null && int.TryParse(t.Door("nanoleaf"), out p) && p > 0 && p <= 65535 ? p : DefaultPort;
        }

        internal static bool Waits(Thing t)
        {
            return t != null && Pockets.Get(Slot, t.Id) == null;
        }

        static Back Raw(Thing t, string method, string path, object body)
        {
            if (t == null || !Yard.Home(t.Ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            int port = PortOf(t);
            string json = body == null ? null : Ai.Js().Serialize(body);
            Back b = Yard.Ask(
                new Uri("http://" + t.Ip + ":" + port + path),
                method,
                json == null ? null : Encoding.UTF8.GetBytes(json),
                json == null ? null : "application/json",
                null, null, 65536, 4000);
            if (b == null) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?"));
            return b;
        }

        static string RequireToken(Thing t)
        {
            string tok = Pockets.Get(Slot, t.Id);
            if (string.IsNullOrEmpty(tok))
                throw new HomeTrouble(Lang.T("Segure o botão de ligar no Nanoleaf por 5 segundos até piscar e tente de novo."));
            return tok;
        }

        static object Parse(Back b)
        {
            if (string.IsNullOrEmpty(b.Text)) return null;
            try { return Ai.Js().DeserializeObject(b.Text); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        /// Requests an auth token after the user holds the Nanoleaf power button for 5-7 seconds. Returns null on success.
        internal static string Pair(Thing t)
        {
            bool wait;
            return Pair(t, out wait);
        }

        internal static string Pair(Thing t, int seconds, Action<int> sleep)
        {
            bool wait;
            for (int gone = 0; ; gone += 2)
            {
                string bad = Pair(t, out wait);
                if (bad == null || !wait || gone >= seconds) return bad;
                sleep(2000);
            }
        }

        static string Pair(Thing t, out bool wait)
        {
            wait = false;
            try
            {
                Back b = Raw(t, "POST", "/api/v1/new", null);
                if (b.Code == 403)
                {
                    wait = true;
                    return Lang.T("Segure o botão de ligar no Nanoleaf por 5 segundos até piscar e tente de novo.");
                }
                if (b.Code >= 300) return Lang.T("O aparelho recusou o pedido.");
                object o = Parse(b);
                string token = Ai.Get(o, "auth_token") as string;
                if (token == null || !Regex.IsMatch(token, @"^[\w-]{10,128}$"))
                    return Lang.T("O aparelho respondeu algo que eu não entendo.");
                return Pockets.Put(Slot, t.Id, token) ? null : Lang.T("Não consegui gravar. Tente de novo.");
            }
            catch (HomeTrouble e) { return e.Message; }
        }

        static int IntOf(object o, int fallback)
        {
            try { return o == null ? fallback : Convert.ToInt32(o); }
            catch (InvalidCastException) { return fallback; }
            catch (FormatException) { return fallback; }
            catch (OverflowException) { return fallback; }
        }

        static object CallAuthed(Thing t, string method, string subPath, object body)
        {
            string tok = RequireToken(t);
            Back b = Raw(t, method, "/api/v1/" + tok + subPath, body);
            if (b.Code == 401 || b.Code == 403)
            {
                Pockets.Put(Slot, t.Id, null);
                throw new HomeTrouble(Lang.T("O Nanoleaf esqueceu este computador. Pareie de novo segurando o botão dele."));
            }
            if (b.Code >= 300) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
            return Parse(b);
        }

        internal static List<Switch_> List(Thing t)
        {
            Lan.Settle(t);
            object o = CallAuthed(t, "GET", "", null);
            object state = Ai.Get(o, "state");
            if (state == null) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?"));

            Switch_ sw = new Switch_
            {
                Id = "0",
                Name = Yard.Clean(Ai.Get(o, "name") as string) ?? t.Title,
                On = Ai.Yes(Ai.Get(state, "on"), "value"),
                Bright = Math.Max(0, Math.Min(100, IntOf(Ai.Get(Ai.Get(state, "brightness"), "value"), -1)))
            };
            string mode = Ai.Get(state, "colorMode") as string;
            if (mode == "ct")
            {
                sw.ColorMode = 2;
                int ct = IntOf(Ai.Get(Ai.Get(state, "ct"), "value"), 0);
                if (ct >= MinK && ct <= MaxK) sw.Temp = ct;
            }
            else if (Ai.Get(state, "hue") != null && Ai.Get(state, "sat") != null)
            {
                sw.ColorMode = 1;
                double h = Math.Max(0, Math.Min(360, IntOf(Ai.Get(Ai.Get(state, "hue"), "value"), 0))) / 360.0;
                double s = Math.Max(0, Math.Min(100, IntOf(Ai.Get(Ai.Get(state, "sat"), "value"), 0))) / 100.0;
                Rgb rgb = Rgb.Hsv(h, s, 1.0);
                sw.Color = (rgb.Byte(0) << 16) | (rgb.Byte(1) << 8) | rgb.Byte(2);
            }
            return new List<Switch_> { sw };
        }

        internal static void Set(Thing t, bool on, int bright)
        {
            Lan.Settle(t);
            if (bright == 0) { on = false; bright = -1; }
            Dictionary<string, object> body = Ai.Map("on", Ai.Map("value", on));
            if (on && bright > 0) body["brightness"] = Ai.Map("value", Math.Max(1, Math.Min(100, bright)));
            CallAuthed(t, "PUT", "/state", body);
        }

        internal static void SetColor(Thing t, int r, int g, int b, int bright)
        {
            Lan.Settle(t);
            double h, s, v;
            new Rgb(r / 255.0, g / 255.0, b / 255.0).ToHsv(out h, out s, out v);
            Dictionary<string, object> body = Ai.Map(
                "on", Ai.Map("value", true),
                "hue", Ai.Map("value", (int)Math.Round(h * 360.0)),
                "sat", Ai.Map("value", (int)Math.Round(s * 100.0)));
            if (bright > 0) body["brightness"] = Ai.Map("value", Math.Max(1, Math.Min(100, bright)));
            CallAuthed(t, "PUT", "/state", body);
        }

        internal static void SetTemp(Thing t, int kelvin, int bright)
        {
            Lan.Settle(t);
            int k = Math.Max(MinK, Math.Min(MaxK, kelvin));
            Dictionary<string, object> body = Ai.Map(
                "on", Ai.Map("value", true),
                "ct", Ai.Map("value", k));
            if (bright > 0) body["brightness"] = Ai.Map("value", Math.Max(1, Math.Min(100, bright)));
            CallAuthed(t, "PUT", "/state", body);
        }
    }
}
