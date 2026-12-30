using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The list of drivers and BIOS of the page of the maker, from the text the person copied there. The pages refuse programs, and this one does not pretend to be a browser:
    /// it only reads what is on the clipboard at the click, compares with what is installed, and never downloads anything.
    static class PageList
    {
        /// State: "newer" the page has a newer one, "same", "older" the installed one is newer, "unknown" the numbers cannot be compared, "none" no part of this computer fits.
        public sealed class Item { public string Kind = "", Name, Version, Mine, State = "none", Page; /* the notes of the maker about it */ public DateTime? Date; }
        const string Number = @"\d+(?:\.\d+){1,5}[a-z]?";
        static readonly string[] Kinds = { @"BIOS|\bBIOS\b|\bUEFI\b", @"Bluetooth|\bBluetooth\b", @"Vídeo|\b(?:VGA|Graphics?|GeForce|Radeon|Iris|Display)\b", @"Rede|\b(?:LAN|WLAN|Ethernet|Wi-?Fi|Wireless|Network)\b", @"Som|\b(?:Audio|Sound)\b", @"Armazenamento|\b(?:Rapid Storage|RST|NVMe|SATA|RAID|VMD)\b", @"Processador e placa-mãe|\b(?:Chipset|Management Engine|Dynamic Tuning|INF|PSP)\b" };
        static readonly string[] Brands = { "NVIDIA", "Intel", "AMD", "Realtek", "MediaTek", "Qualcomm", "Killer", "Broadcom" };
        const string Noise = @"^(?:download|downloads|descri\w+|version|versão|size|tamanho|date|data|os|driver|drivers|utility|manual|file|arquivo|show more|ver mais|checksum.*|sha.*|md5.*|(?:microsoft )?windows \d+.*)$";
        internal static string KindOf(string s) { foreach (string k in Kinds) { int i = k.IndexOf('|'); if (Regex.IsMatch(s ?? "", k.Substring(i + 1), RegexOptions.IgnoreCase)) return k.Substring(0, i); } return ""; }
        internal static DateTime? When(string s)
        {
            s = (s ?? "").Trim(); DateTime t; Match m = Regex.Match(s, @"^(\d{4})[/.\-](\d{1,2})[/.\-](\d{1,2})$"); if (m.Success) return Day(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value); m = Regex.Match(s, @"^(\d{1,2})[/.\-](\d{1,2})[/.\-](\d{4})$");
            if (m.Success) { int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value); return a > 12 ? Day(m.Groups[3].Value, m.Groups[2].Value, m.Groups[1].Value) : b > 12 || a == b ? Day(m.Groups[3].Value, m.Groups[1].Value, m.Groups[2].Value) : null; /* 03/04 is March or April depending on the country: better no date than the wrong one */ }
            return DateTime.TryParseExact(s, new string[] { "MMM d, yyyy", "MMMM d, yyyy", "d MMM yyyy", "d MMMM yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : (DateTime?)null;
        }
        static DateTime? Day(string y, string m, string d) { DateTime t; return DateTime.TryParseExact(y + "-" + m.PadLeft(2, '0') + "-" + d.PadLeft(2, '0'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t.Year >= 2005 ? t : (DateTime?)null; }

        /// Each cell of the copied table is a name, a version, a size, a date or something that does not matter. A version belongs to the last name before it, and a date to the last version.
        public static List<Item> Parse(string text)
        {
            List<Item> l = new List<Item>(); string name = null, section = ""; Item last = null; if (string.IsNullOrEmpty(text)) return l; if (text.Length > 400000) text = text.Substring(0, 400000);
            foreach (string raw in text.Split('\n', '\r', '\t'))
            {
                string c = Regex.Replace(raw.Replace('\u00A0', ' '), " {2,}", " ").Trim(); if (c.Length < 2 || c.Length > 160 || l.Count >= 200) continue; c = Regex.Replace(c, @"^(?:release date|date|data|size|tamanho)\s*:\s*", "", RegexOptions.IgnoreCase); DateTime? day = When(c); if (day != null) { if (last != null && last.Date == null) last.Date = day; continue; }
                if (Regex.IsMatch(c, @"^\d+(?:[.,]\d+)?\s*[KMG]i?B$", RegexOptions.IgnoreCase) || Regex.IsMatch(c, @"^\d{1,2}[/.\-]\d{1,2}[/.\-]\d{4}$")) continue; string v = null; Match m = Regex.Match(c, @"^(?:v|ver\.?|version|versão)?\s*:?\s*(" + Number + ")$", RegexOptions.IgnoreCase); if (m.Success) v = m.Groups[1].Value;
                else if ((KindOf(name) == "BIOS" || section == "BIOS") && (m = Regex.Match(c, @"^(?:version|versão)?\s*:?\s*((?=[A-Z0-9]*\d)[A-Z0-9]{2,8})$")).Success) v = m.Groups[1].Value; if (v != null) { if (name == null && section != "") name = section; if (name != null) { last = new Item { Name = name, Version = v }; last.Kind = KindOf(name); if (last.Kind == "") last.Kind = section; l.Add(last); } continue; }
                if (Regex.IsMatch(c, Noise, RegexOptions.IgnoreCase) || !Regex.IsMatch(c, @"\p{L}{2}")) continue; string kind = KindOf(c); m = Regex.Match(c, @"^(.*\p{L}.*?)[\s\-_:(]+(?:v|ver\.?|version|versão)?\s*(" + Number + @")\)?$", RegexOptions.IgnoreCase); if (m.Success && (kind != "" || section != "")) { last = new Item { Name = m.Groups[1].Value.Trim(' ', '-', ':', '('), Version = m.Groups[2].Value, Kind = kind == "" ? section : kind }; l.Add(last); name = last.Name; continue; }
                if (kind != "" && c.Split(' ').Length <= 2 && c.Length < 24) section = kind; name = c;
            }
            return l;
        }

        static string Brand(string s) { foreach (string b in Brands) if (Regex.IsMatch(s ?? "", @"\b" + b + @"\b", RegexOptions.IgnoreCase)) return b; return null; }
        static bool Airy(string s) { return Regex.IsMatch(s ?? "", @"Wi-?Fi|WLAN|Wireless|802\.11", RegexOptions.IgnoreCase); }
        static bool Wired(string s) { return Regex.IsMatch(s ?? "", @"\bLAN\b|Ethernet|GbE|I2\d\d", RegexOptions.IgnoreCase); }
        /// The part of this computer the line is about; null when none fits or when more than one does.
        internal static Drive_ Fits(Item x, List<Drive_> mine)
        {
            string brand = Brand(x.Name); List<Drive_> l = mine.FindAll(delegate(Drive_ d) { if (d.Kind != x.Kind || brand != null && d.Name.IndexOf(brand, StringComparison.OrdinalIgnoreCase) < 0) return false; if (d.Kind == "Rede" && (Airy(x.Name) && Wired(d.Name) || Wired(x.Name) && !Airy(x.Name) && Airy(d.Name))) return false; if (d.Kind != "Processador e placa-mãe") return true; foreach (string w in new string[] { "Management Engine", "Dynamic Tuning", "Chipset", "PSP" }) if (x.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return d.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0; return false; });
            if (l.Count > 1 && l.TrueForAll(delegate(Drive_ d) { return d.Version == l[0].Version; })) return l[0]; return l.Count == 1 ? l[0] : null;
        }
        /// The installer and the driver inside it often count in different ways. Only numbers of the same sort are compared.
        internal static int? Against(string page, string mine)
        {
            Version a, b; if (!System.Version.TryParse(Regex.Replace(page ?? "", "[a-z]$", "", RegexOptions.IgnoreCase), out a) || !System.Version.TryParse(mine ?? "", out b)) return null; string[] p = page.Split('.'), q = mine.Split('.'); if (p.Length != q.Length || p.Length > 2 && (a.Major != b.Major || Math.Abs(p[2].Length - q[2].Length) > 1)) return null; return a.CompareTo(b);
        }
        public static List<Item> Compare(List<Item> page, List<Drive_> mine, string bios)
        {
            List<Item> l = new List<Item>(); List<Item> firm = page.FindAll(delegate(Item i) { return i.Kind == "BIOS"; }); if (firm.Count > 0) { Item top = firm[0]; foreach (Item i in firm) if (i.Date != null && top.Date != null && i.Date > top.Date) top = i; top.Mine = bios ?? ""; top.State = top.Mine == "" ? "unknown" : Same(top.Version, bios) ? "same" : firm.Exists(delegate(Item i) { return Same(i.Version, bios); }) ? "newer" : "unknown"; l.Add(top); }
            foreach (Item i in page)
            {
                if (i.Kind == "BIOS" || i.Kind == "") continue; Drive_ d = Fits(i, mine); if (d != null) { bool nv = d.Name.StartsWith("NVIDIA") && i.Version.Split('.').Length == 2; string own = nv ? Changes.Short(d.Version) : d.Version; i.Mine = Drivers.Said(d); int? n = Against(i.Version, own); if (n == null && i.Date != null && d.Date != null && Math.Abs((i.Date.Value - d.Date.Value).TotalDays) > 365) n = i.Date > d.Date ? 1 : -1; /* the page dates the day it was published, months after the driver was made: only a wide gap says something */ i.State = n == null ? "unknown" : n > 0 ? "newer" : n < 0 ? "older" : "same"; }
                Item twin = l.Find(delegate(Item x) { return x.Kind == i.Kind && x.Name == i.Name; }); if (twin == null) l.Add(i); else { int? n = Against(i.Version, twin.Version); if (n > 0 || n == null && i.Date > twin.Date) l[l.IndexOf(twin)] = i; }
            }
            List<string> order = new List<string> { "newer", "unknown", "older", "same", "none" }; List<Item> sorted = new List<Item>(); foreach (string s in order) foreach (Item i in l) if (i.State == s) sorted.Add(i); return sorted;
        }
        static bool Same(string a, string b) { return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase); }
        /// Nothing newer is only said of what was really compared.
        internal static string Calm(List<Item> l) { int n = l.FindAll(delegate(Item i) { return i.State == "same" || i.State == "older"; }).Count; return n == 0 ? Lang.T("Não consegui comparar nenhuma peça desta lista com as daqui. Veja o motivo em cada linha.") : n == l.Count ? Lang.T("Nada mais novo na página.") : Lang.T("Nada mais novo na página para as peças que consegui comparar.") + " (" + n + Lang.T(" de ") + l.Count + ")"; }
        public static string Says(Item i) { return i.State == "newer" ? Lang.T("Há versão mais nova na página") : i.State == "same" ? Lang.T("Igual ao instalado") : i.State == "older" ? Lang.T("O seu é mais novo que o da página") : i.State == "none" ? Lang.T("Não achei esta peça aqui") : Lang.T("Não dá para comparar os números"); }
    }

    sealed partial class Ui
    {
        StackPanel listRows; TextBlock listText; List<PageList.Item> listed; string listNote;
        /// Under the card of the maker. The clipboard is read only at the click.
        void PageList_()
        {
            if (listRows == null)
            {
                Border b = new Border(); b.Margin = new Thickness(0, 20, 0, 0); StackPanel p = new StackPanel(); DockPanel d = new DockPanel(); Button go = Act(Lang.T("Colar a lista"), PasteList); go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(18, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go); StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Lang.T("Comparar com a página do fabricante"); t.FontSize = 16; t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); listText = Small(""); listText.Margin = new Thickness(0, 4, 0, 0); AutomationProperties.SetLiveSetting(listText, AutomationLiveSetting.Polite); s.Children.Add(listText); d.Children.Add(s); p.Children.Add(d); listRows = new StackPanel(); listRows.Margin = new Thickness(0, 10, 0, 0); p.Children.Add(listRows); b.Child = p; Get<StackPanel>("MakerArea").Children.Add(b);
            }
            if (example && listed == null) listed = PageList.Compare(PageList.Parse("BIOS\nBIOS\n1.09\n12 MB\n2026/05/20\nAudio\nRealtek Audio Driver\t6.0.9640.1\t310 MB\t2026/02/11\nVGA\nNVIDIA Graphics Driver\t32.0.15.9649\t900 MB\t2026/05/12\nLAN\nRealtek LAN Driver\t10.72.524.2024\t11 MB\t2024/06/18\n"), drives ?? new List<Drive_>(), "1.07");
            string packed = example ? null : Packed.Brand(Packed.Here()); if (packed != null && listed == null && listNote == null) { PackedAlone_(); listed = Packed.Listed; if (listed != null && listed.Count == 0) listed = null; } /* the maker answered together with Windows Update */
            int newer = listed == null ? 0 : listed.FindAll(delegate(PageList.Item i) { return i.State == "newer"; }).Count; listText.Text = Tied(listNote ?? (listed != null && listed == Packed.Listed ? Lang.T("Lista que a ") + packed + Lang.T(" publica para este modelo") + (string.IsNullOrEmpty(Packed.Model) ? "" : " (" + Packed.Model + ")") + ". " : listed == null && packed != null ? (Packed.Note != null ? Packed.Note + " " : packedOff ? "" : packed + Lang.T(" publica listas por modelo. Estou procurando a deste.") + " ") : "") + (listNote != null ? "" : listed == null ? Lang.T("Abra a página, selecione tudo (Ctrl+A), copie (Ctrl+C) e clique em Colar a lista. O texto é lido só aqui: nada é baixado nem instalado.") : newer == 0 ? PageList.Calm(listed) : newer == 1 ? Lang.T("1 item mais novo na página. Se nada está dando problema, não há pressa.") : newer + Lang.T(" itens mais novos na página. Se nada está dando problema, não há pressa.")));
            listRows.Children.Clear(); listRows.Visibility = If(listed != null && listed.Count > 0); if (listed == null) return;
            foreach (PageList.Item x in listed) { listRows.Children.Add(Rule()); DockPanel whole = new DockPanel(); if (x.Page != null) { string notes = x.Page; Button see = Chip(Lang.T("Notas"), delegate { Open(notes); }); see.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(see, Lang.T("Notas") + ": " + x.Name); DockPanel.SetDock(see, Dock.Right); whole.Children.Add(see); } Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 9); g.MinHeight = 26; foreach (double w in new double[] { 2.2, 1.3, 1.3, 1.9 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); string[] words = { x.Name, Lang.T("Página: ") + x.Version, string.IsNullOrEmpty(x.Mine) ? "" : Lang.T("Aqui: ") + x.Mine, PageList.Says(x) }; for (int i = 0; i < 4; i++) { TextBlock t; if (i == 0) { t = new TextBlock(); t.Text = words[i]; t.FontWeight = FontWeights.SemiBold; } else t = Small(words[i]); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = words[i] == "" ? null : words[i]; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 0); if (i == 3 && x.State == "newer") { t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); t.FontWeight = FontWeights.SemiBold; } Grid.SetColumn(t, i); g.Children.Add(t); } whole.Children.Add(g); listRows.Children.Add(whole); }
        }
        void PasteList()
        {
            if (example) return; string text = null; try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch (COMException) { listNote = Lang.T("Outro programa está usando a área de transferência. Tente de novo."); PageList_(); return; }
            if (string.IsNullOrEmpty(text)) { listNote = Lang.T("Não há texto copiado. Copie a página do fabricante e tente de novo."); PageList_(); return; } List<PageList.Item> l = PageList.Compare(PageList.Parse(text), drives ?? new List<Drive_>(), paper == null ? "" : paper.Bios); listNote = l.Count == 0 ? Lang.T("Não achei nome e versão de driver no texto copiado. Abra a parte de downloads da página, espere a lista aparecer e copie de novo.") : null; listed = l.Count == 0 ? null : l; PageList_();
        }
    }
}
