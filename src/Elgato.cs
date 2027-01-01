using System;
using System.Collections.Generic;
using System.Text;

namespace BoxBox
{
    /// Elgato Key Light / Key Light Air / Light Strip local HTTP API (mDNS _elg._tcp, default port 9123).
    /// Temperature is represented in mireds (143 = 7000 K to 344 = 2900 K).
    static class Elgato
    {
        internal const int DefaultPort = 9123;
        internal const int MinMired = 143, MaxMired = 344;
        internal const int MinK = 2900, MaxK = 7000;

        static int PortOf(Thing t)
        {
            int p;
            return t != null && int.TryParse(t.Door("elgato"), out p) && p > 0 && p <= 65535 ? p : DefaultPort;
        }

        internal static int ToMired(int kelvin)
        {
            int k = Math.Max(MinK, Math.Min(MaxK, kelvin));
            return Math.Max(MinMired, Math.Min(MaxMired, (int)Math.Round(1000000.0 / k)));
        }

        internal static int ToKelvin(int mired)
        {
            int m = Math.Max(MinMired, Math.Min(MaxMired, mired));
            return (int)Math.Round(1000000.0 / m);
        }

        static object Ask(Thing t, string method, object body)
        {
            if (t == null || !Yard.Home(t.Ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            int port = PortOf(t);
            string json = body == null ? null : Ai.Js().Serialize(body);
            Back b = Yard.Ask(
                new Uri("http://" + t.Ip + ":" + port + "/elgato/lights"),
                method,
                json == null ? null : Encoding.UTF8.GetBytes(json),
                json == null ? null : "application/json",
                null, null, 65536, 4000);
            if (b == null) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?"));
            if (b.Code >= 300) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
            try { return Ai.Js().DeserializeObject(b.Text); }
            catch (ArgumentException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); }
            catch (InvalidOperationException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); }
        }

        static int IntOf(object o, int fallback)
        {
            try { return o == null ? fallback : Convert.ToInt32(o); }
            catch (InvalidCastException) { return fallback; }
            catch (FormatException) { return fallback; }
            catch (OverflowException) { return fallback; }
        }

        internal static List<Switch_> List(Thing t)
        {
            Lan.Settle(t);
            object o = Ask(t, "GET", null);
            object[] lights = Ai.List(Ai.Get(o, "lights"));
            List<Switch_> res = new List<Switch_>();
            for (int i = 0; i < lights.Length && i < 16; i++)
            {
                object item = lights[i];
                Switch_ sw = new Switch_
                {
                    Id = i.ToString(),
                    Name = lights.Length == 1 ? t.Title : t.Title + " " + (i + 1),
                    On = IntOf(Ai.Get(item, "on"), 0) != 0,
                    Bright = Math.Max(0, Math.Min(100, IntOf(Ai.Get(item, "brightness"), -1)))
                };
                object temp = Ai.Get(item, "temperature");
                object hue = Ai.Get(item, "hue");
                object sat = Ai.Get(item, "saturation");
                if (temp != null)
                {
                    sw.ColorMode = 2;
                    sw.Temp = ToKelvin(IntOf(temp, 200));
                }
                else if (hue != null && sat != null)
                {
                    sw.ColorMode = 1;
                    double h = Math.Max(0, Math.Min(360, Convert.ToDouble(hue))) / 360.0;
                    double s = Math.Max(0, Math.Min(100, Convert.ToDouble(sat))) / 100.0;
                    Rgb c = Rgb.Hsv(h, s, 1.0);
                    sw.Color = (c.Byte(0) << 16) | (c.Byte(1) << 8) | c.Byte(2);
                }
                res.Add(sw);
            }
            return res;
        }

        internal static void Set(Thing t, string id, bool on, int bright)
        {
            Lan.Settle(t);
            if (bright == 0) { on = false; bright = -1; }
            if (bright > 100) bright = 100;
            Dictionary<string, object> light = Ai.Map("on", on ? 1 : 0);
            if (on && bright > 0) light["brightness"] = Math.Max(1, bright);
            Ask(t, "PUT", Ai.Map("numberOfLights", 1, "lights", new object[] { light }));
        }

        internal static void SetTemp(Thing t, string id, int kelvin, int bright)
        {
            Lan.Settle(t);
            Dictionary<string, object> light = Ai.Map("on", 1, "temperature", ToMired(kelvin));
            if (bright > 0) light["brightness"] = Math.Max(1, Math.Min(100, bright));
            Ask(t, "PUT", Ai.Map("numberOfLights", 1, "lights", new object[] { light }));
        }

        internal static void SetColor(Thing t, string id, int r, int g, int b, int bright)
        {
            Lan.Settle(t);
            object cur = Ask(t, "GET", null);
            object[] lights = Ai.List(Ai.Get(cur, "lights"));
            bool hasHue = lights.Length > 0 && Ai.Get(lights[0], "hue") != null && Ai.Get(lights[0], "saturation") != null;
            if (!hasHue) throw new HomeTrouble(Lang.T("Essa luz Elgato só muda brilho e temperatura de cor."));

            double h, s, v;
            new Rgb(r / 255.0, g / 255.0, b / 255.0).ToHsv(out h, out s, out v);
            Dictionary<string, object> light = Ai.Map(
                "on", 1,
                "hue", Math.Round(h * 360.0, 1),
                "saturation", Math.Round(s * 100.0, 1));
            if (bright > 0) light["brightness"] = Math.Max(1, Math.Min(100, bright));
            Ask(t, "PUT", Ai.Map("numberOfLights", 1, "lights", new object[] { light }));
        }
    }
}
