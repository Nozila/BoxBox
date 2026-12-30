using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml;

namespace BoxBox
{
    /// The lists that Dell and HP publish for their own programs: XML inside CAB files, one for each model. Only the code of the model goes out, no driver is downloaded, and nothing is installed: it shows what the maker has for this very model and opens the page of the maker.
    static class Packed
    {
        internal const string Hp = "https://hpia.hpcloud.hp.com/ref/", Dell = "https://downloads.dell.com/"; const int Most = 48 << 20; const long Wide = 256L << 20;
        /// "hp|8b41" (the board), "dell|0a5b" (the model) or null.
        internal static string Who(string maker, string sku, string board)
        {
            maker = (maker ?? "").Trim(); sku = (sku ?? "").Trim(); board = (board ?? "").Trim(); if (Regex.IsMatch(maker, @"^(?:HP|Hewlett-Packard)\b", RegexOptions.IgnoreCase)) return Regex.IsMatch(board, "^[0-9A-Fa-f]{4}$") ? "hp|" + board.ToLowerInvariant() : null; return Regex.IsMatch(maker, @"^(?:Dell|Alienware)\b", RegexOptions.IgnoreCase) && Regex.IsMatch(sku, "^[0-9A-Fa-f]{4}$") ? "dell|" + sku.ToLowerInvariant() : null;
        }
        internal static string Here() { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) return k == null ? null : Who(k.GetValue("SystemManufacturer") as string, k.GetValue("SystemSKU") as string, k.GetValue("BaseBoardProduct") as string); } catch (System.Security.SecurityException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (IOException) { return null; } }
        internal static string Brand(string who) { return who != null && who.StartsWith("hp|") ? "HP" : who != null && who.StartsWith("dell|") ? "Dell" : null; }

        // ---- the last answer. Listed null and Note null: nobody asked yet
        internal static List<PageList.Item> Listed; internal static string Note, Model;
        /// Bytes of a file of that site, and only of that site. null and why ("404" when it is not there).
        internal static Func<string, KeyValuePair<byte[], string>> Bring = delegate(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; try
            {
                HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = 15000; q.ReadWriteTimeout = 20000; q.UserAgent = "BoxBox"; q.AllowAutoRedirect = false; using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) { if (r.StatusCode != HttpStatusCode.OK) return No("" + (int)r.StatusCode); MemoryStream m = new MemoryStream(); byte[] b = new byte[65536]; using (Stream s = r.GetResponseStream()) { int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > Most) return No("grande"); } } return new KeyValuePair<byte[], string>(m.ToArray(), null); }
            }
            catch (WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; string why = r == null ? "rede" : "" + (int)r.StatusCode; if (r != null) r.Close(); return No(why); } catch (IOException) { return No("rede"); }
        };
        static KeyValuePair<byte[], string> No(string why) { return new KeyValuePair<byte[], string>(null, why); }
        internal static void Ask(List<Drive_> mine) { string who = Here(); if (who == null) return; try { Ask(mine, who, Release(), Environment.OSVersion.Version.Build >= 22000); } catch (Exception e) { Listed = null; Note = Lang.T("A lista que veio não pôde ser lida") + " (" + e.GetType().Name + ")."; } } // whatever breaks here never undoes the answer of Windows Update
        /// "23H2", the name of the release of Windows, as HP writes it in the name of its files.
        static string Release() { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return k == null ? null : k.GetValue("DisplayVersion") as string; } catch (System.Security.SecurityException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        internal static void Ask(List<Drive_> mine, string who, string release, bool eleven)
        {
            Listed = null; Note = Model = null; string code = who.Substring(who.IndexOf('|') + 1), brand = Brand(who), why = null; if (brand == "HP")
            {
                foreach (string v in Releases(release, eleven)) { KeyValuePair<byte[], string> got = Bring(Hp + code + "/" + code + "_64_" + (eleven ? "11" : "10") + ".0." + v + ".cab"); why = got.Value; if (got.Key != null) { Listed = OfHp(Text(got.Key), mine); break; } if (why != "404") break; }
            }
            else
            {
                KeyValuePair<byte[], string> all = Bring(Dell + "catalog/CatalogIndexPC.cab"); why = all.Value; if (all.Key != null) { string at = Place(Text(all.Key), code); if (at == null) why = "404"; else { KeyValuePair<byte[], string> one = Bring(Dell + at); why = one.Value; if (one.Key != null) Listed = OfDell(Text(one.Key), mine, code); } }
            }
            if (Listed == null) Note = why == "404" ? Lang.T("Este modelo não está na lista que a ") + brand + Lang.T(" publica. Os de casa costumam ficar só na página dela.") : why == "rede" ? Lang.T("Não consegui falar com a ") + brand + Lang.T(". Confira a internet e tente de novo.") : Lang.T("O site da ") + brand + Lang.T(" recusou a consulta") + " (" + why + Lang.T("). A página dela continua valendo.");
        }
        /// This release of Windows first, and then the ones before it: the maker takes months to publish the list of a new one.
        internal static List<string> Releases(string mine, bool eleven)
        {
            List<string> l = new List<string>(); string now = (mine ?? "").ToLowerInvariant(); int year, half; if (Regex.IsMatch(now, "^2[0-9]h[12]$")) { year = int.Parse(now.Substring(0, 2)); half = now[3] - '0'; } else { year = eleven ? 25 : 22; half = 2; } for (int i = 0; i < 6 && year >= 21; i++) { l.Add(year + "h" + half); if (half == 2 && year < 23) half = 1; else { half = 2; year--; } } if (l.Count == 0) l.Add(eleven ? "23h2" : "22h2"); return l;
        }

        // ---- the CAB, opened by Windows itself
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)] struct Inside { public IntPtr Name; public uint Size, Error; public ushort Date, Time, Marks; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Target; }
        delegate uint Told(IntPtr context, uint what, IntPtr a, IntPtr b);
        [DllImport("setupapi", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupIterateCabinetW(string file, uint zero, Told told, IntPtr context);
        /// The first XML file inside it. The name it has there is never used to write anything.
        internal static byte[] Open(byte[] cab)
        {
            if (cab == null || cab.Length < 36 || cab[0] != 'M' || cab[1] != 'S' || cab[2] != 'C' || cab[3] != 'F') return null; string dir = Path.Combine(Path.GetTempPath(), "boxbox-lista-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); try
            {
                string from = Path.Combine(dir, "lista.cab"), to = Path.Combine(dir, "lista.xml"); File.WriteAllBytes(from, cab); bool taken = false; Told told = delegate(IntPtr c, uint what, IntPtr a, IntPtr b)
                {
                    if (what == 0x11) { int size = Marshal.OffsetOf(typeof(Inside), "Target").ToInt32(); string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(a)); if (taken || name == null || !name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || (uint)Marshal.ReadInt32(a, IntPtr.Size) > Wide || to.Length > 258) return 2; /* skip */ taken = true; char[] t = (to + "\0").ToCharArray(); Marshal.Copy(t, 0, new IntPtr(a.ToInt64() + size), t.Length); return 1; } return what == 0x12 ? 2u : 0u; // another disk: there is none
                };
                bool ok = SetupIterateCabinetW(from, 0, told, IntPtr.Zero); GC.KeepAlive(told); return ok && taken && File.Exists(to) ? File.ReadAllBytes(to) : null;
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        static XmlDocument Text(byte[] cab) { byte[] x = Open(cab); if (x == null) throw new InvalidDataException(); return Read(new MemoryStream(x)); }
        /// Without reaching for anything outside the file, whatever it asks for.
        internal static XmlDocument Read(Stream s) { XmlReaderSettings o = new XmlReaderSettings(); o.DtdProcessing = DtdProcessing.Prohibit; o.XmlResolver = null; XmlDocument d = new XmlDocument(); d.XmlResolver = null; using (XmlReader r = XmlReader.Create(s, o)) d.Load(r); return d; }
        static List<XmlElement> Kids(XmlNode n, string name) { List<XmlElement> l = new List<XmlElement>(); if (n != null) foreach (XmlNode x in n.ChildNodes) if (x is XmlElement && x.LocalName == name) l.Add((XmlElement)x); return l; }
        static XmlElement Kid(XmlNode n, params string[] path) { XmlElement at = null; foreach (string p in path) { List<XmlElement> l = Kids(n, p); if (l.Count == 0) return null; n = at = l[0]; } return at; }
        static string Of(XmlNode n, params string[] path) { XmlElement e = Kid(n, path); return e == null ? "" : e.InnerText.Trim(); }
        static DateTime? Day(string s, string form) { DateTime t; return DateTime.TryParseExact(s ?? "", form, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t.Year >= 2005 ? t : (DateTime?)null; }

        // ---- HP: the parts of the model, each with the driver of now and the package that brings it
        internal static List<PageList.Item> OfHp(XmlDocument d, List<Drive_> mine)
        {
            List<PageList.Item> l = new List<PageList.Item>(); XmlElement root = d.DocumentElement; Model = Of(root, "SystemInfo", "System", "SystemFamily"); Model = Regex.Replace(Model, @"^\w+\s+", ""); Dictionary<string, XmlElement> packs = new Dictionary<string, XmlElement>(); foreach (XmlElement p in Kids(Kid(root, "Solutions"), "UpdateInfo")) packs[Of(p, "Id")] = p;
            foreach (Drive_ one in mine)
            {
                XmlElement best = null; int long_ = 0; Version top = null; foreach (XmlElement x in Kids(Kid(root, "Devices"), "Device")) { string id = Of(x, "DeviceId"); Version v; if (!Official.Part(one.Device, id) && !Official.Part(id, one.Device) || Kid(x, "Solutions") == null || !Version.TryParse(Of(x, "DriverVersion"), out v)) continue; int fit = Math.Min(id.Length, (one.Device ?? "").Length); if (best == null || fit > long_ || fit == long_ && v > top) { best = x; long_ = fit; top = v; } } if (best == null) continue;
                XmlElement pack = null; foreach (XmlElement u in Kids(Kid(best, "Solutions"), "UpdateInfo")) if (packs.TryGetValue(u.GetAttribute("IdRef"), out pack) && Of(pack, "Category").StartsWith("Driver")) break; else pack = null; if (pack == null) continue; PageList.Item i = new PageList.Item { Kind = one.Kind, Name = one.Name, Version = Of(best, "DriverVersion"), Date = Day(Of(best, "DriverDate"), "MM/dd/yyyy"), Mine = Drivers.Said(one), Page = Notes(pack) }; int? n = Compare(i.Version, one.Version); i.State = n == null ? "unknown" : n > 0 ? "newer" : n < 0 ? "older" : "same"; if (n > 0) Official.Offer(one, i.Version, i.Date); if (one.Name.StartsWith("NVIDIA") && one.Kind == "Vídeo") i.Version = Changes.Short(i.Version); l.Add(i);
            }
            string bios = Of(root, "SystemInfo", "System", "BiosVersion2"); foreach (XmlElement p in packs.Values) if (Of(p, "Category").StartsWith("BIOS") && Regex.IsMatch(Of(p, "Name"), @"\bBIOS\b")) { l.Insert(0, new PageList.Item { Kind = "BIOS", Name = Of(p, "Name"), Version = Of(p, "Version"), Date = Day(Of(p, "DateReleased"), "yyyy-MM-dd"), Mine = Bios(), Page = Notes(p) }); PageList.Item b = l[0]; b.State = FromBios(b.Version, b.Mine); break; } return Sorted(l);
        }
        static string Bios() { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) return k == null ? "" : (k.GetValue("BIOSVersion") as string ?? "").Trim(); } catch (System.Security.SecurityException) { return ""; } catch (UnauthorizedAccessException) { return ""; } }
        /// HP writes "V70 Ver. 01.14.02" in the computer and "01.14.02" in the list; Dell writes "1.14.2" in both.
        internal static string FromBios(string theirs, string mine) { Match a = Regex.Match(theirs ?? "", @"\d+(?:\.\d+){1,3}"), b = Regex.Match(mine ?? "", @"\d+(?:\.\d+){1,3}$"); Version x, y; if (!a.Success || !b.Success || a.Value.Split('.').Length != b.Value.Split('.').Length || !Version.TryParse(a.Value, out x) || !Version.TryParse(b.Value, out y)) return "unknown"; return x > y ? "newer" : x < y ? "older" : "same"; }
        /// Only the page with the notes of the package, and only of HP: never the file that installs.
        static string Notes(XmlElement pack) { string s = Of(pack, "ReleaseNotesUrl"); return Regex.IsMatch(s, @"^ftp\.(?:ext\.)?hp\.com/[\w./-]+\.html$") ? "https://" + s : null; }
        /// The exact part is already known here, so the numbers only have to be of the same family.
        static int? Compare(string theirs, string mine) { Version a, b; if (!Version.TryParse(theirs ?? "", out a) || !Version.TryParse(mine ?? "", out b) || a.Major != b.Major) return null; return Math.Sign(a.CompareTo(b)); }

        // ---- Dell: one index of models, and one list for each of them, with names instead of parts
        /// Where the list of this model is, from the index. Only a path of the same site is accepted.
        internal static string Place(XmlDocument index, string code)
        {
            foreach (XmlElement g in Kids(index.DocumentElement, "GroupManifest")) foreach (XmlElement b in Kids(Kid(g, "SupportedSystems"), "Brand")) foreach (XmlElement m in Kids(b, "Model")) { if (!m.GetAttribute("systemID").Equals(code, StringComparison.OrdinalIgnoreCase)) continue; XmlElement at = Kid(g, "ManifestInformation"); string p = at == null ? "" : at.GetAttribute("path").TrimStart('/'); if (Regex.IsMatch(p, @"^[\w./ -]+\.cab$", RegexOptions.IgnoreCase) && !p.Contains("..")) { Model = (Of(b, "Display") + " " + Of(m, "Display")).Trim(); return p.Replace(" ", "%20"); } } return null;
        }
        internal static List<PageList.Item> OfDell(XmlDocument d, List<Drive_> mine, string code)
        {
            List<PageList.Item> page = new List<PageList.Item>(); foreach (XmlElement c in Kids(d.DocumentElement, "SoftwareComponent"))
            {
                XmlElement type = Kid(c, "ComponentType"); string t = type == null ? "" : type.GetAttribute("value").ToUpperInvariant(), name = Of(c, "Name", "Display"), version = Regex.Replace(c.GetAttribute("vendorVersion"), @"[,\s].*$", ""), of = Of(c, "Category", "Display"); if (t != "DRVR" && t != "BIOS" || name == "" || version == "") continue; bool fits = Kid(c, "SupportedSystems") == null; foreach (XmlElement b in Kids(Kid(c, "SupportedSystems"), "Brand")) foreach (XmlElement m in Kids(b, "Model")) fits |= m.GetAttribute("systemID").Equals(code, StringComparison.OrdinalIgnoreCase); if (!fits) continue;
                string kind = t == "BIOS" ? "BIOS" : PageList.KindOf(of); if (kind == "") kind = PageList.KindOf(name); string stamp = c.GetAttribute("dateTime"); page.Add(new PageList.Item { Kind = kind, Name = Regex.Replace(name, @",\s*A\d\d$|,\s*[\d.]+,\s*A\d\d$", ""), Version = version, Date = Day(stamp.Length >= 10 ? stamp.Substring(0, 10) : "", "yyyy-MM-dd") ?? Day(c.GetAttribute("releaseDate"), "MMMM dd, yyyy") });
            }
            string bios = Bios(); List<PageList.Item> l = PageList.Compare(page, mine, bios); foreach (PageList.Item i in l) if (i.Kind == "BIOS") i.State = FromBios(i.Version, bios); return Sorted(l); // names do not prove which part it is, so nothing here goes beside the driver as an offer
        }
        static List<PageList.Item> Sorted(List<PageList.Item> l) { List<PageList.Item> r = new List<PageList.Item>(); foreach (string s in new string[] { "newer", "unknown", "older", "same", "none" }) foreach (PageList.Item i in l) if (i.State == s) r.Add(i); return r; }
    }
}
namespace BoxBox
{
    sealed partial class Ui
    {
        bool packedAsked, packedOff;
        /// Once for each time the window is opened, when the page of the maker is being looked at: the answer of Windows Update is kept for a day, and this one is not.
        void PackedAlone_()
        {
            if (packedAsked || example || consulting || readingDrives || page != "memory" || drives == null || drives.Count == 0 || Packed.Listed != null || Packed.Note != null) return; packedAsked = true; if (!Alone_("lista-fabricante", 1)) { packedOff = true; return; } /* the switch of the settings and the limit of times are the same of every page */ List<Drive_> l = drives; Behind_(delegate { Packed.Ask(l); Window.Dispatcher.BeginInvoke(new Action(Drives)); }, delegate(string say) { listNote = say; PageList_(); });
        }
    }
}
