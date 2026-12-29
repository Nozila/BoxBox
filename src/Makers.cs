using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// Where the maker of this computer publishes its drivers and its BIOS, and what is installed today. It only tells and opens the page: a BIOS is never downloaded nor written from here.
    public static class Makers
    {
        /// Part of the name the maker writes in the firmware, and its official page of support. The first that fits wins, so an exact model comes before its maker.
        static readonly string[] Pages = {
            "GIGABYTE G5 MF|https://www.aorus.com/laptops/G5--2023/Support|this", "GIGABYTE|https://www.gigabyte.com/Support", "AORUS|https://www.gigabyte.com/Support", "ASUSTeK|https://www.asus.com/support/download-center/", "ASUS|https://www.asus.com/support/download-center/", "Micro-Star|https://www.msi.com/support/download", "MSI|https://www.msi.com/support/download", "ASRock|https://www.asrock.com/support/index.asp",
            "Dell|https://www.dell.com/support/home", "Alienware|https://www.dell.com/support/home", "Lenovo|https://pcsupport.lenovo.com", "HP|https://support.hp.com/us-en/drivers", "Hewlett-Packard|https://support.hp.com/us-en/drivers", "Acer|https://www.acer.com/us-en/support", "Samsung|https://www.samsung.com/br/support/", "Avell|https://avell.com.br/suporte", "Microsoft Corporation Surface|https://support.microsoft.com/surface", "LG Electronics|https://www.lg.com/br/suporte", "Positivo|https://www.positivotecnologia.com.br/suporte", "VAIO|https://www.vaio.com.br/suporte" };
        public sealed class Paper { public string Maker = "", Model = "", Bios = "", Page; public DateTime? Date; public bool Exact, Board; /* Exact: the page of this very model; Board: a computer put together by parts, where the motherboard is what counts */ public List<string> Lost = new List<string>(); }
        internal static string Page(string maker, string model, out bool exact)
        {
            exact = false; string all = ((maker ?? "") + " " + (model ?? "")).Trim(); foreach (string p in Pages) { string[] x = p.Split('|'); if (!Regex.IsMatch(all, "^" + Regex.Escape(x[0]) + @"(?:\b|$)", RegexOptions.IgnoreCase)) continue; exact = x.Length > 2; return x[1]; } return null;
        }
        /// A desktop put together by somebody has nothing useful in the name of the system.
        internal static bool Nameless(string s) { return string.IsNullOrWhiteSpace(s) || Regex.IsMatch(s, "To be filled|System Product|System manufacturer|Default string|O\\.E\\.M", RegexOptions.IgnoreCase); }
        internal static Paper From(string maker, string model, string boardMaker, string board, string bios, string date)
        {
            Paper p = new Paper(); p.Board = Nameless(model) || Nameless(maker); p.Maker = (p.Board ? boardMaker : maker) ?? ""; p.Model = (p.Board ? board : model) ?? ""; if (Nameless(p.Maker)) p.Maker = ""; if (Nameless(p.Model)) p.Model = ""; p.Bios = bios ?? ""; DateTime t; if (DateTime.TryParseExact(date ?? "", "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t.Year > 1995) p.Date = t; p.Page = Page(p.Maker, p.Model, out p.Exact); return p;
        }
        internal static Paper Here()
        {
            Func<Microsoft.Win32.RegistryKey, string, string> of = delegate(Microsoft.Win32.RegistryKey k, string n) { return k == null ? null : ((k.GetValue(n) as string) ?? "").Trim(); }; Paper p; using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) p = From(of(k, "SystemManufacturer"), of(k, "SystemProductName"), of(k, "BaseBoardManufacturer"), of(k, "BaseBoardProduct"), of(k, "BIOSVersion"), of(k, "BIOSReleaseDate")); p.Lost = Missing(); return p;
        }
        /// Parts that Windows sees and has no driver for (code 28 of the Device Manager).
        static List<string> Missing()
        {
            List<string> l = new List<string>(); try { using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode = 28")) using (ManagementObjectCollection all = s.Get()) foreach (ManagementBaseObject o in all) using (o) l.Add(Drivers.Clean(o["Name"] as string ?? Lang.T("Peça sem nome"))); } catch (ManagementException) { } catch (COMException) { } catch (UnauthorizedAccessException) { } return l;
        }
        /// In plain words. The age is told, and never as a reason to change: a BIOS that works is not a problem.
        internal static string Words(Paper p, DateTime now)
        {
            if (p.Bios == "") return Lang.T("O Windows não informou a versão da BIOS."); string s = "BIOS " + p.Bios; if (p.Date != null) { int months = Math.Max(0, (now.Year - p.Date.Value.Year) * 12 + now.Month - p.Date.Value.Month); s += Lang.T(", de ") + p.Date.Value.ToString("MMM yyyy", Lang.Culture) + (months < 2 ? "" : months < 24 ? Lang.T(" (há ") + months + Lang.T(" meses)") : Lang.T(" (há ") + months / 12 + Lang.T(" anos)")); } return s + ".";
        }
    }

    sealed partial class Ui
    {
        Makers.Paper paper; TextBlock makerTitle, makerText, makerLost; Button makerGo; bool makerAsked; string makerShut;
        void Maker_()
        {
            if (makerTitle == null)
            {
                Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(24, 17, 24, 17); b.Margin = new Thickness(0, 14, 0, 0); DockPanel d = new DockPanel(); makerGo = Act(Lang.T("Abrir a página do fabricante"), delegate { if (paper == null || paper.Page == null || example) return; Open(paper.Page); }); makerGo.VerticalAlignment = VerticalAlignment.Center; makerGo.Margin = new Thickness(18, 0, 0, 0); DockPanel.SetDock(makerGo, Dock.Right); d.Children.Add(makerGo);
                StackPanel s = new StackPanel(); makerTitle = new TextBlock(); makerTitle.FontSize = 16; makerTitle.FontWeight = FontWeights.SemiBold; makerTitle.TextWrapping = TextWrapping.Wrap; s.Children.Add(makerTitle); makerText = Small(""); makerText.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(makerText); makerLost = Small(""); makerLost.Margin = new Thickness(0, 8, 0, 0); makerLost.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); s.Children.Add(makerLost); d.Children.Add(s); b.Child = d; Get<StackPanel>("MakerArea").Children.Add(b);
            }
            if (!makerAsked) { makerAsked = true; if (example) paper = Makers.From("Lua Torta", "Modelo 15", "", "", "1.07", "03/12/2026"); else Behind_(delegate { Makers.Paper p = Makers.Here(); Window.Dispatcher.BeginInvoke(new Action(delegate { paper = p; Maker_(); })); }, delegate(string say) { makerShut = say; Maker_(); }); }
            PageList_(); if (paper == null) { makerTitle.Text = Lang.T("Fabricante e BIOS"); makerText.Text = makerShut != null ? Lang.T("Não consegui ler o modelo deste computador. ") + makerShut : Lang.T("Lendo o modelo deste computador."); makerGo.Visibility = makerLost.Visibility = Visibility.Collapsed; return; }
            string name = (paper.Maker + " " + paper.Model).Trim(); makerTitle.Text = name == "" ? Lang.T("Fabricante não informado") : (paper.Board ? Lang.T("Placa-mãe ") : "") + name; makerText.Text = Tied(Makers.Words(paper, example ? new DateTime(2026, 12, 25) : DateTime.Now) + " " + (paper.Page == null ? Lang.T("Não conheço a página oficial deste fabricante. Procure pelo modelo no site dele.") : paper.Exact ? Lang.T("A página oficial deste modelo tem os drivers, a BIOS e o Control Center. Compare a versão antes de baixar.") : Lang.T("Na página oficial, procure por este modelo e compare a versão.")) + " " + Lang.T("BIOS só vale trocar se a nova corrige algo que você sente, sempre na tomada."));
            makerGo.Visibility = If(paper.Page != null); List<string> l = paper.Lost; makerLost.Visibility = If(l.Count > 0); makerLost.Text = l.Count == 0 ? "" : Lang.T("Sem driver instalado: ") + string.Join(", ", l.GetRange(0, Math.Min(4, l.Count)).ToArray()) + (l.Count > 4 ? Lang.T(" e mais ") + (l.Count - 4) : "") + ".";
        }
    }
}
