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
        // fim de Returned_
        }
        /// The drawings, the pages and what the agent says of the screen.
        static void Revised_()
        {
        // fim de Revised_
        }
    }
}
