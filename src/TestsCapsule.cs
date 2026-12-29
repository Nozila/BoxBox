using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// The menu: where the tiles go, what the search finds and what is kept of the choices of the person.
        static void Capsule_()
        {
            List<int[]> at = new List<int[]>(), sizes = new List<int[]>(); foreach (int[] s in new int[][] { new int[] { 2, 2 }, new int[] { 2, 1 }, new int[] { 1, 1 }, new int[] { 1, 1 } }) sizes.Add(s); int rows = Ui.Pack(sizes, at);
            Check("menu: o bloco grande fica à esquerda e os pequenos enchem o lado", rows == 2 && at[0][0] == 0 && at[1][0] == 2 && at[1][1] == 0 && at[2][0] == 2 && at[2][1] == 1 && at[3][0] == 3 && at[3][1] == 1); sizes.Clear(); sizes.Add(new int[] { 1, 1 }); sizes.Add(new int[] { 2, 1 }); sizes.Add(new int[] { 2, 1 }); sizes.Add(new int[] { 1, 1 }); rows = Ui.Pack(sizes, at); Check("menu: um buraco é preenchido por quem cabe nele", rows == 2 && at[2][1] == 1 && at[3][0] == 3 && at[3][1] == 0);
            Random dice = new Random(5); bool clash = false; for (int n = 0; n < 200; n++) { sizes.Clear(); for (int i = dice.Next(1, 12); i > 0; i--) sizes.Add(new int[] { dice.Next(1, 3), dice.Next(1, 3) }); rows = Ui.Pack(sizes, at); HashSet<int> used = new HashSet<int>(); for (int i = 0; i < sizes.Count; i++) for (int x = 0; x < sizes[i][0]; x++) for (int y = 0; y < sizes[i][1]; y++) if (at[i][0] + x >= Ui.Across || at[i][1] + y >= rows || !used.Add((at[i][1] + y) * 10 + at[i][0] + x)) clash = true; } Check("menu: nenhum bloco sai da grade nem fica por cima de outro", !clash);
            sizes.Clear(); sizes.Add(new int[] { 2, 2 }); sizes.Add(new int[] { 2, 1 }); sizes.Add(new int[] { 1, 1 }); rows = Ui.Pack(sizes, at); Ui.Widen(sizes, at, rows); Check("menu: quem está ao lado de um buraco cresce até a borda", sizes[2][0] == 2 && sizes[1][0] == 2 && sizes[0][0] == 2);
            Config all = new Config(); all.Repair(); List<string[]> pages = new List<string[]>(); foreach (Area.Tab t in Area.Tabs) foreach (string[] p in Area.Open(t, all, true)) pages.Add(new string[] { p[0], p[1], t.Id }); foreach (string[] p in new string[][] { new string[] { "#general", Lang.T("Geral") }, new string[] { "#agent", Lang.T("Agente") }, new string[] { "#assist", Lang.T("Voz e IA") }, new string[] { "#links", Lang.T("Conexões") }, new string[] { "#areas", Lang.T("Setores") } }) pages.Add(new string[] { p[0], p[1], "settings" });
            List<string> bare = new List<string>(); foreach (string[] p in pages) if (!Ui.Abouts.ContainsKey(p[0]) || !Ui.Calls.ContainsKey(p[0])) bare.Add(p[0]); Check("menu: toda página diz para que serve e tem outros nomes na busca" + (bare.Count == 0 ? "" : ": " + string.Join(", ", bare.ToArray())), pages.Count > 15 && bare.Count == 0);
            Func<string, string> first = delegate(string q) { List<string[]> l = Ui.Seek_(q, pages); return l.Count == 0 ? "nada" : l[0][0]; };
            Pages_(); Table("menu: a busca acha pelo nome, pelo que faz e sem acento", new string[] { "ventoinha|machine", "wi-fi|net", "WIFI|net", "camera|cams", "câmera|cams", "baixar|loads", "steam|games", "tela azul|memory", "whatsapp|#links", "zzzz|nada", "  |nada" }, first); Check("menu: a busca mostra no máximo seis", Ui.Seek_("a", pages).Count <= 6);
            Config c = new Config(); c.Repair(); Check("menu: quem nunca fixou nada continua sem escolha", c.Pins == null); c.Pins = new List<string> { "games", null, "", "games", "net", new string('x', 40) }; c.Repair(); Check("menu: o que foi fixado fica na ordem e sem repetir", c.Pins.Count == 2 && c.Pins[0] == "games" && c.Pins[1] == "net"); c.Pins.Clear(); c.Repair(); Check("menu: tirar tudo também é uma escolha", c.Pins != null && c.Pins.Count == 0);
        }
        /// What the pages of the games draw: areas that tell the truth, who is in the same game, how long is left.
        static void Pages_()
        {
            double[] sizes = { 61, 48, 34, 15, 12, 5, 1 }; System.Windows.Rect[] r = Mosaic.Lay(sizes, 692, 338); double sum = 0, k; foreach (double v in sizes) sum += v; k = 692 * 338 / sum; bool area = true, inside = true, apart = true; for (int i = 0; i < r.Length; i++) { area &= Math.Abs(r[i].Width * r[i].Height - sizes[i] * k) < 1; inside &= r[i].X > -.01 && r[i].Y > -.01 && r[i].Right < 692.01 && r[i].Bottom < 338.01; for (int j = 0; j < i; j++) { System.Windows.Rect both = System.Windows.Rect.Intersect(r[i], r[j]); apart &= both.IsEmpty || both.Width < .01 || both.Height < .01; } }
            Check("mapa dos discos: cada área vale o tamanho do jogo", area); Check("mapa dos discos: tudo dentro e nada por cima", inside && apart); Check("mapa dos discos: sem jogo ou sem lugar não quebra", Mosaic.Lay(new double[0], 100, 100).Length == 0 && Mosaic.Lay(new double[] { 3 }, 0, 100).Length == 1 && Math.Abs(Mosaic.Lay(new double[] { 3 }, 100, 50)[0].Width - 100) < .01);
            List<Pals.One> play = new List<Pals.One> { new Pals.One { Name = "Leo", Game = "Lua Torta" }, new Pals.One { Name = "Rui" }, new Pals.One { Name = "Bia", Game = "Mar de Vidro" }, new Pals.One { Name = "Caio", Game = "mar de vidro" } }; List<KeyValuePair<string, List<Pals.One>>> t = Ui.Tables(play); Check("amigos: junta quem está no mesmo jogo, o mais cheio primeiro e o sem nome no fim", t.Count == 3 && t[0].Key == "Mar de Vidro" && t[0].Value.Count == 2 && t[1].Key == "Lua Torta" && t[2].Key == "");
            DateTime now = new DateTime(2026, 12, 25, 18, 0, 0); Check("grátis: quanto falta", Ui.Rest_(now.AddHours(19), now) == "19 h" && Ui.Rest_(now.AddMinutes(12), now) == "12 min" && Ui.Rest_(now.AddDays(5), now) == "5 dias" && Ui.Rest_(now, now) == null && Ui.Rest_(DateTime.MinValue, now) == null); Check("galeria: a última linha sem buraco quando dá", Ui.Fit_(1226, 5) == 5 && Ui.Fit_(1226, 12) == 4 && Ui.Fit_(1226, 2) == 4 && Ui.Fit_(100, 3) == 1);
        }
    }
}
