using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    static partial class Tests
    {
        static void SmartColor_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-smart-" + Guid.NewGuid());
            Directory.CreateDirectory(dir);
            try
            {
                Lan.Look(dir); Thinker.Look(dir);
                // 1. KelvinRgb warmth ordering
                Rgb warm = Smart.KelvinRgb(2700), cool = Smart.KelvinRgb(6500);
                Check("KelvinRgb gera branco quente mais vermelho que o frio", warm.Byte(0) == 255 && warm.Byte(2) < cool.Byte(2) && warm.Byte(0) > warm.Byte(2));

                // 2. Philips Hue color and temperature
                string lastHue = ""; bool hueError = false;
                using (Toy t = Toy.Web(delegate(string q)
                {
                    if (q.StartsWith("PUT /api/chave-hue-teste/lights/3/state"))
                    {
                        lastHue = q;
                        if (hueError) return Ok_("[{\"error\":{\"type\":901,\"description\":\"internal error\"}}]");
                        return Ok_("[{\"success\":{}}]");
                    }
                    if (q.StartsWith("GET /api/chave-hue-teste/lights"))
                        return Ok_("{\"3\":{\"name\":\"Sala\",\"state\":{\"on\":true,\"bri\":200,\"colormode\":\"ct\",\"ct\":370,\"hue\":46920,\"sat\":254}}}");
                    return Ok_("{}");
                }))
                {
                    Smart.Port = ":" + t.Port;
                    Thing hue = new Thing { Id = "hcol", Ip = "127.0.0.1", Name = "Ponte", Kind = "hub", Here = true };
                    hue.Doors["hue"] = "1";
                    Lan.Edit(delegate(Lan w) { w.All.Clear(); w.When = Store.Stamp(DateTime.Now); w.All.Add(hue); });
                    Pockets.Put(Smart.Hue, hue.Id, "chave-hue-teste");

                    Switch_ sw = Smart.List(hue)[0];
                    Check("Hue lê modo de cor, temperatura e cor", sw.ColorMode == 2 && Math.Abs(sw.Temp - 2703) <= 2 && sw.Color > 0);

                    Smart.SetColor(hue, "3", "#0000FF", 80);
                    Check("Hue ajusta cor RGB convertida para hue/sat e brilho", lastHue.Contains("\"hue\":43690") && lastHue.Contains("\"sat\":254") && lastHue.Contains("\"bri\":203"));

                    Smart.SetTemp(hue, "3", 2700, 50);
                    bool warmOk = lastHue.Contains("\"ct\":370") && lastHue.Contains("\"bri\":127");
                    Smart.SetTemp(hue, "3", 6500);
                    bool coolOk = lastHue.Contains("\"ct\":154");
                    Smart.SetTemp(hue, "3", 1000);
                    bool minOk = lastHue.Contains("\"ct\":500");
                    Check("Hue ajusta temperatura em mireds e limita entre 153 e 500", warmOk && coolOk && minOk);

                    bool badId = false;
                    try { Smart.SetColor(hue, "3/../x", "#FF0000"); } catch (HomeTrouble) { badId = true; }
                    hueError = true; bool gotErr = false;
                    try { Smart.SetTemp(hue, "3", 3000); } catch (HomeTrouble) { gotErr = true; }
                    Check("Hue recusa id inválido e transforma erro da ponte em aviso", badId && gotErr);
                }

                // 3. WLED color and temperature
                int wr = 0, wg = 0, wb = 0, wbri = 0;
                using (Toy t = Toy.Web(delegate(string q)
                {
                    if (q.StartsWith("POST /json/state"))
                    {
                        Match mc = Regex.Match(q, @"""col"":\[\[(\d+),(\d+),(\d+)\]\]");
                        if (mc.Success) { wr = int.Parse(mc.Groups[1].Value); wg = int.Parse(mc.Groups[2].Value); wb = int.Parse(mc.Groups[3].Value); }
                        Match mb = Regex.Match(q, @"""bri"":(\d+)");
                        if (mb.Success) wbri = int.Parse(mb.Groups[1].Value);
                        return Ok_("{\"success\":true}");
                    }
                    return Ok_("{\"on\":true,\"bri\":" + (wbri > 0 ? wbri : 255) + ",\"seg\":[{\"col\":[[" + wr + "," + wg + "," + wb + "]]}]}");
                }))
                {
                    Smart.Port = ":" + t.Port;
                    Thing wled = new Thing { Id = "wcol", Ip = "127.0.0.1", Name = "Fita da Marina", Kind = "light", Here = true };
                    wled.Doors["wled"] = "1";

                    Smart.SetColor(wled, null, 20, 180, 90, 50);
                    Switch_ ws = Smart.List(wled)[0];
                    Check("WLED ajusta e lê cor RGB e brilho", wr == 20 && wg == 180 && wb == 90 && ws.Color == ((20 << 16) | (180 << 8) | 90) && ws.ColorMode == 1 && wbri == 127);

                    Smart.SetTemp(wled, null, 2700);
                    int warmB = wb;
                    Smart.SetTemp(wled, null, 6500);
                    Check("WLED aproxima temperatura de cor via RGB", wr == 255 && warmB < wb);
                }

                // 4. Unsupported devices (Tasmota / Shelly) refuse color and temperature
                Thing tasmota = new Thing { Id = "tcol", Ip = "127.0.0.1", Name = "Tomada" };
                tasmota.Doors["tasmota"] = "1";
                bool refCol = false, refTmp = false;
                try { Smart.SetColor(tasmota, null, "#FF0000"); } catch (HomeTrouble) { refCol = true; }
                try { Smart.SetTemp(tasmota, null, 3000); } catch (HomeTrouble) { refTmp = true; }
                Check("tomada sem cor recusa SetColor e SetTemp", refCol && refTmp);
            }
            finally
            {
                Smart.Port = "";
                Lan.Look(null); Thinker.Look(null);
                Wipe(dir);
            }
        }
    }
}
