using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Asks the maker of this computer which drivers it publishes for this very model, in the same lists its own program reads. Only ASUS and Lenovo answer a program without a key: Gigabyte and MSI refuse it, and the packed files of Dell and HP are read in Packed.
    /// Nothing is downloaded or installed, and the model is the only thing that goes out, when the person asks to look or, with that left on in the settings, once a day.
    static class Official
    {
        internal const string Lenovo = "https://download.lenovo.com/"; const int Most = 40;
        internal static Func<string, string> Bring = delegate(string url) { string why; return Web.Get(url, out why); };
        /// "asus|model", "lenovo|type" or null. The laptops of ASUS repeat the short model after a line: "ROG Strix G614JV_G614JV".
        internal static string Who(string maker, string model, string board)
        {
            maker = maker ?? ""; model = (model ?? "").Trim(); board = (board ?? "").Trim(); if (Regex.IsMatch(maker, "^lenovo", RegexOptions.IgnoreCase)) { Match m = Regex.Match(model, @"^[0-9][0-9A-Z]{3}(?=[0-9A-Z]{0,6}$)", RegexOptions.IgnoreCase); return m.Success ? "lenovo|" + m.Value.ToUpperInvariant() : null; }
            if (!Regex.IsMatch(maker, "^asus", RegexOptions.IgnoreCase)) return null; string name = Makers.Nameless(model) ? board : model.Contains("_") ? model.Substring(model.LastIndexOf('_') + 1) : board != "" ? board : model; return Makers.Nameless(name) || !Regex.IsMatch(name, @"^[\w .()+/-]{3,60}$") ? null : "asus|" + name;
        }
        static string Here() { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) { if (k == null) return null; Func<string, string> of = delegate(string n) { return k.GetValue(n) as string; }; string maker = of("SystemManufacturer"); return Who(Makers.Nameless(maker) ? of("BaseBoardManufacturer") : maker, of("SystemProductName"), of("BaseBoardProduct")); } }
        /// Never undoes the answer of Windows Update: a maker that does not answer only adds nothing.
        internal static void Ask(List<Drive_> mine) { Packed.Ask(mine); /* Dell and HP */ try { Ask(mine, Here()); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } }
        internal static void Ask(List<Drive_> mine, string who) { if (who == null) return; string[] p = who.Split('|'); if (p[0] == "lenovo") AskLenovo(mine, p[1]); else AskAsus(mine, p[1]); }
        /// Only a newer one is an offer, and the newest of all of them stays.
        internal static void Offer(Drive_ d, string version, DateTime? when) { Version a, b, c; if (!Version.TryParse(version, out a) || !Version.TryParse(d.Version, out b) || a <= b || d.Offer != null && Version.TryParse(d.Offer, out c) && c >= a) return; Drive_ t = new Drive_ { Version = d.Version, Date = d.Date, Offer = version, OfferDate = when }; if (t.Newer <= 0) return; d.Offer = version; d.OfferDate = when; }

        // ---- Lenovo: one list for the type of machine, and one page for each package, with the parts it serves
        static void AskLenovo(List<Drive_> mine, string type)
        {
            string all = null; foreach (string w in Environment.OSVersion.Version.Build >= 22000 ? new string[] { "11", "10" } : new string[] { "10" }) { all = Bring(Lenovo + "catalog/" + type + "_Win" + w + ".xml"); if (all != null && all.Contains("<location>")) break; } if (all == null) return; int n = 0;
            foreach (Match m in Regex.Matches(all, @"<location>\s*([^<\s]+)\s*</location>\s*<category>([^<]*)</category>")) { string at = m.Groups[1].Value; if (!at.StartsWith(Lenovo, StringComparison.Ordinal) || !Regex.IsMatch(m.Groups[2].Value, "Display|Video|Audio|Network|LAN|Bluetooth|Chipset|Storage|Motherboard", RegexOptions.IgnoreCase)) continue; if (n++ >= Most) break; string one = Bring(at); if (one != null) Package(mine, one); }
        }
        internal static void Package(List<Drive_> mine, string xml)
        {
            DateTime t; Match r = Regex.Match(xml, @"<ReleaseDate>\s*(\d{4}-\d{2}-\d{2})"); DateTime? when = r.Success && DateTime.TryParseExact(r.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : (DateTime?)null;
            foreach (Match b in Regex.Matches(xml, @"<_Driver>(.*?)</_Driver>", RegexOptions.Singleline)) { Match v = Regex.Match(b.Groups[1].Value, @"<Version>\s*([\d.]+)\^?\s*</Version>"); if (!v.Success) continue; foreach (Match h in Regex.Matches(b.Groups[1].Value, @"<HardwareID>\s*(?:<!\[CDATA\[)?([^\]<]+)")) foreach (Drive_ d in mine) if (Part(d.Device, h.Groups[1].Value.Trim())) Offer(d, v.Groups[1].Value, when); }
        }
        /// The part Windows matched is this one, or a closer description of it.
        internal static bool Part(string mine, string id) { return !string.IsNullOrEmpty(mine) && id.Length > 8 && mine.StartsWith(id, StringComparison.OrdinalIgnoreCase) && (mine.Length == id.Length || mine[id.Length] == '&'); }

        // ---- ASUS: names of people instead of numbers of parts, so it only counts when a single part fits
        static void AskAsus(List<Drive_> mine, string model)
        {
            string m = Uri.EscapeDataString(model), os = Environment.OSVersion.Version.Build >= 22000 ? "52" : "45"; foreach (string home in new string[] { "https://www.asus.com/support/api/product.asmx/", "https://rog.asus.com/support/webapi/product/" }) { string s = Bring(home + "GetPDDrivers?website=global&model=" + m + "&cpu=" + m + "&osid=" + os); if (s != null && List(mine, s)) return; }
        }
        static readonly string[] Shelves = { "Graphics|Vídeo", "VGA|Vídeo", "Networking|Rede", "LAN|Rede", "Wireless|Rede", "Bluetooth|Bluetooth", "Audio|Som", "Chipset|Processador e placa-mãe", "SATA|Armazenamento" }, Marks = { "NVIDIA", "Intel", "AMD", "Realtek", "MediaTek", "Qualcomm", "Killer" };
        static string Mark(string s) { return Array.Find(Marks, delegate(string m) { return Regex.IsMatch(s ?? "", @"\b" + m + @"\b", RegexOptions.IgnoreCase); }); }
        /// false: it does not know this model.
        internal static bool List(List<Drive_> mine, string json)
        {
            Dictionary<string, object> all; try { all = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 9 << 20 }.DeserializeObject(json) as Dictionary<string, object>; } catch (ArgumentException) { return false; } object o; if (all == null || !all.TryGetValue("Result", out o)) return false; Dictionary<string, object> r = o as Dictionary<string, object>; if (r == null || !r.TryGetValue("Obj", out o)) return false; object[] shelves = o as object[]; if (shelves == null || shelves.Length == 0) return false;
            foreach (object x in shelves)
            {
                Dictionary<string, object> s = x as Dictionary<string, object>; object name, files; if (s == null || !s.TryGetValue("Name", out name) || !s.TryGetValue("Files", out files) || !(files is object[])) continue; string kind = Array.Find(Shelves, delegate(string k) { return (name as string ?? "").StartsWith(k.Split('|')[0], StringComparison.OrdinalIgnoreCase); }); if (kind == null) continue; kind = kind.Split('|')[1];
                foreach (object y in (object[])files)
                {
                    Dictionary<string, object> f = y as Dictionary<string, object>; object title, version, date; if (f == null || !f.TryGetValue("Title", out title) || !f.TryGetValue("Version", out version)) continue; f.TryGetValue("ReleaseDate", out date); string mark = Mark(title as string); Match v = Regex.Match(version as string ?? "", @"^V?(\d+(?:\.\d+){2,3})$", RegexOptions.IgnoreCase); if (mark == null || !v.Success || Regex.IsMatch(title as string, "Application|Console|Control Panel|Software|Utility", RegexOptions.IgnoreCase)) continue; string first = v.Groups[1].Value.Split('.')[0] + ".";
                    List<Drive_> fit = mine.FindAll(delegate(Drive_ d) { return d.Kind == kind && Mark(d.Name) == mark && (d.Version ?? "").StartsWith(first); }); DateTime t; if (fit.Count == 1) Offer(fit[0], v.Groups[1].Value, DateTime.TryParseExact(date as string ?? "", "yyyy/MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : (DateTime?)null);
                }
            }
            return true;
        }
    }
}
