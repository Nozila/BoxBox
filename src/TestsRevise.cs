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
        // fim de Revised_
        }
    }
}
