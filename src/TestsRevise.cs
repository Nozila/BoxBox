using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace BoxBox
{
    /// What a second reading of a whole batch found. Everything invented.
    static partial class Tests
    {
        /// The card and the lists of the makers: what was changed always goes back, and what was answered is not forgotten.
        static void Returned_()
        {
            { List<Drive_> mine = new List<Drive_> { Part_("Net", "Placa de rede Torta", "1.9.1000.1", @"PCI\VEN_1234&DEV_5678&SUBSYS_1"), Part_("Display", "Placa Torta", "31.0.100.5", @"PCI\VEN_1234&DEV_9999") }; List<string[]> windows = new List<string[]> { new string[] { "Torta Net (1.9.1010.0)", "Placa de rede Torta", "2025-01-01", "Net" }, new string[] { "Torta Display (31.0.200.1)", "Placa Torta", "2025-02-01", "Display" } }; List<string> firm = Drivers.Firmware; Drivers.Match_(mine, windows); List<string[]> all = Drivers.Joined_(mine, windows, delegate { mine[0].Offer = "1.9.1038.3000"; mine[0].OfferDate = new DateTime(2026, 2, 3); }); List<Drive_> again = new List<Drive_> { Part_("Net", "Placa de rede Torta", "1.9.1000.1", ""), Part_("Display", "Placa Torta", "31.0.100.5", "") }; try { bool back = Drivers.Back(again, Ai.Js().Serialize(all)); Check("a versão do site do fabricante volta quando a janela reabre, junto com a do Windows", back && again[0].Offer == "1.9.1038.3000" && again[0].OfferDate == new DateTime(2026, 2, 3) && again[1].Offer == "31.0.200.1" && windows.Count == 2 && all.Count == 3 && Drivers.Joined_(mine, windows, delegate { }).Count == 2); } finally { Drivers.Firmware = firm; } }
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-volta-" + Guid.NewGuid()), kept = Path.Combine(dir, "placa-original.json"); Directory.CreateDirectory(dir); try
            {
                FakeCard c = new FakeCard { Off = 7 }; Func<string, ICardTune> open = delegate { return c; }; CardKeeper k = new CardKeeper(kept, "amd", open); Dictionary<string, int> want = new Dictionary<string, int> { { "clock", 2700 } }; k.Set(want, "", false); Check("clock arredondado pelo driver é aceito", k.Error == 0 && c.Now["clock"] == 2707); k.Set(null, "", false); Check("e volta ao original quando o jogo fecha", c.Now["clock"] == 2500 && !File.Exists(kept)); k.Set(want, "", false); new CardKeeper(kept, "amd", open).Restore(); Check("e também depois de uma queda", c.Now["clock"] == 2500 && !File.Exists(kept));
                c.Off = 90; k = new CardKeeper(kept, "amd", open); k.Set(want, "", false); Check("valor longe do pedido é recusado e a placa volta de verdade", k.Error == -4 && c.Now["clock"] == 2500 && !File.Exists(kept));
                Bent_ b = new Bent_ { Off = 45 }; Dictionary<string, int> line = new Dictionary<string, int> { { "v900", 60 } }; Func<bool> flat = delegate { return b.Line.TrueForAll(delegate(VoltPoint v) { return v.Shift == 0; }); }; k = new CardKeeper(kept, "intel", delegate { return b; }); k.Set(line, "", true); Check("curva que o driver guardou diferente é recusada e volta de verdade", k.Error == -4 && b.Bends == 2 && flat() && !File.Exists(kept));
                b.Off = 20; k = new CardKeeper(kept, "intel", delegate { return b; }); k.Set(line, "", true); bool on = k.Error == 0 && b.Line[4].Shift == 80; k.Set(null, "", true); Check("curva guardada quase igual entra, e volta", on && flat() && !File.Exists(kept));
            }
            finally { Wipe(dir); }
        // fim de Returned_
        }
        /// The drawings, the pages and what the agent says of the screen.
        static void Revised_()
        {
            SizeF z; List<string> notes = new List<string>(); List<Artist.Shape> l = Artist.Drawn(Head_ + "<circle cx=\"5000\" cy=\"300\" r=\"20\" fill=\"#111111\"/></svg>", out z, notes); Check("peça perdida longe da folha não encolhe o desenho inteiro", Anatomy.Box(l[0]).Width > 395 && At_(l[0], 500, 300, 1)); l = Artist.Drawn(Head_ + "<circle cx=\"500\" cy=\"-60\" r=\"40\" fill=\"#111111\"/></svg>", out z, notes); Check("a que passou só um pouco ainda é trazida para dentro", l.TrueForAll(delegate(Artist.Shape s) { return Anatomy.Box(s).Top >= 0; }));
            const string eyes = "<circle cx=\"420\" cy=\"290\" r=\"40\" fill=\"#FFFFFF\"/><circle cx=\"580\" cy=\"290\" r=\"31\" fill=\"#FFFFFF\"/></svg>"; l = Artist.Drawn(Head_ + eyes, out z, notes, Anatomy.Uneven("um robô com um olho maior que o outro")); Check("diferença pedida não é corrigida", Anatomy.Box(l[1]).Width > 79 && Anatomy.Box(l[2]).Width < 63); l = Artist.Drawn(Head_ + eyes, out z, notes, Anatomy.Uneven("um robô com olhos grandes")); Check("sem ela no pedido, o par fica igual", Math.Abs(Anatomy.Box(l[1]).Width - Anatomy.Box(l[2]).Width) < .5);
            Table("pedido que quer os dois diferentes", new string[] { "um gato piscando|sim", "um olho aberto e o outro fechado|sim", "orelhas diferentes|sim", "a cat with one ear bigger than the other|sim", "um gato e um cachorro|não", "um gato maior|não", "um gato laranja sentado|não" }, delegate(string x) { return Anatomy.Uneven(x) ? "sim" : "não"; });
            List<Collage.Piece> set = Collage.Read("casa | retangulo | 500 500 400 300 | #AA3300\njanela | retangulo | 400 450 80 80 | #FFFFFF | casa\njanela | retangulo | 600 450 80 80 | #FFFFFF | casa\njanela | retangulo | 500 450 80 80 | #FFFFFF | casa"); string table = Collage.Table(set); Check("peças de mesmo nome se distinguem na lista mostrada: " + table.Replace("\n", "; "), set.Count == 4 && set[2].Name == "janela 2" && set[3].Name == "janela 3" && table.Contains("janela 2 | retangulo | 600")); set = Collage.Mend(set, "janela 2 | retangulo | 620 450 80 80 | #FFFFFF | casa"); Check("e a correção troca a peça em vez de pôr mais uma", set != null && set.Count == 4 && set[2].X == 620);
            using (Bitmap page = new Bitmap(500, 400)) { using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(page)) { g.Clear(Color.White); g.FillEllipse(Brushes.Orange, 150, 100, 200, 200); } l = Artist.Drawn("<svg viewBox=\"0 0 1000 800\"><circle cx=\"500\" cy=\"400\" r=\"190\" fill=\"#224466\"/></svg>", out z, notes); List<Artist.Shape> none = new List<Artist.Shape>(); Check("máscara e capacete podem tapar o rosto; um laço, não", Artist.Spoiled("põe uma máscara nele", l, none, page, z) == null && Artist.Spoiled("coloca um capacete", l, none, page, z) == null && Artist.Spoiled("põe um laço nele", l, none, page, z) != null); }
            { House was = House.Test; Func<string, string, string, string> fake = House.Fake; string said = "[{\"entity_id\":\"light.sala\",\"attributes\":{\"friendly_name\":\"Luz da Sala\"}}]"; House.Test = new House(); House.Fake = delegate { return said; }; try { bool first = House.Learn("http://x") == null && House.Now.All.Count == 1; said = "[]"; string why = House.Learn("http://x"); Check("casa que ainda está ligando não apaga os aparelhos já conhecidos", first && why != null && House.Now.All.Count == 1); Check("outro endereço vazio é aceito como está", House.Learn("http://y") == null && House.Now.All.Count == 0); } finally { House.Fake = fake; House.Test = was; } }
            { DateTime n = new DateTime(2026, 12, 29, 20, 0, 0); string seen = Store.Stamp(n.AddMinutes(-50)); Check("página de downloads aberta muda de botões quando passa a hora e quando a Steam fecha", Ui.Clock_(seen, n, true) == Ui.Clock_(seen, n.AddMinutes(5), true) && Ui.Clock_(seen, n, true) != Ui.Clock_(seen, n.AddMinutes(11), true) && Ui.Clock_(seen, n, true) != Ui.Clock_(seen, n, false)); }
        // fim de Revised_
        }
    }
}
