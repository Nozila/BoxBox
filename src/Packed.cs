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
        internal const string Hp = "https://hpia.hpcloud.hp.com/ref/", Dell = "https://downloads.dell.com/"; const int Most = 48 << 20; const long Wide = 256L << 20, Room = 2 << 20; const int Names = 20000, Rows = 5000; // Wide: on the disk, while it is read; Room: the most that one piece of the list may take in memory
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
                foreach (string v in Releases(release, eleven)) { KeyValuePair<byte[], string> got = Bring(Hp + code + "/" + code + "_64_" + (eleven ? "11" : "10") + ".0." + v + ".cab"); why = got.Value; if (got.Key != null) { Listed = Text(got.Key, delegate(Stream s) { return OfHp(s, mine); }); break; } if (why != "404") break; }
            }
            else
            {
                KeyValuePair<byte[], string> all = Bring(Dell + "catalog/CatalogIndexPC.cab"); why = all.Value; if (all.Key != null) { string at = Text(all.Key, delegate(Stream s) { return new string[] { Place(s, code) }; })[0]; if (at == null) why = "404"; else { KeyValuePair<byte[], string> one = Bring(Dell + at); why = one.Value; if (one.Key != null) Listed = Text(one.Key, delegate(Stream s) { return OfDell(s, mine, code); }); } }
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
        /// The first XML file inside it, read from the disk as it goes. The name it has there is never used to write anything. null when there is none.
        internal static T Open<T>(byte[] cab, Func<Stream, T> read) where T : class
        {
            if (cab == null || cab.Length < 36 || cab[0] != 'M' || cab[1] != 'S' || cab[2] != 'C' || cab[3] != 'F') return null; string dir = Path.Combine(Path.GetTempPath(), "boxbox-lista-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); try
            {
                string from = Path.Combine(dir, "lista.cab"), to = Path.Combine(dir, "lista.xml"); File.WriteAllBytes(from, cab); bool taken = false; Told told = delegate(IntPtr c, uint what, IntPtr a, IntPtr b)
                {
                    if (what == 0x11) { int size = Marshal.OffsetOf(typeof(Inside), "Target").ToInt32(); string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(a)); if (taken || name == null || !name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || (uint)Marshal.ReadInt32(a, IntPtr.Size) > Wide || to.Length > 258) return 2; /* skip */ taken = true; char[] t = (to + "\0").ToCharArray(); Marshal.Copy(t, 0, new IntPtr(a.ToInt64() + size), t.Length); return 1; } return what == 0x12 ? 2u : 0u; // another disk: there is none
                };
                bool ok = SetupIterateCabinetW(from, 0, told, IntPtr.Zero); GC.KeepAlive(told); if (!ok || !taken || !File.Exists(to)) return null; using (FileStream s = File.OpenRead(to)) return read(s);
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        static T Text<T>(byte[] cab, Func<Stream, T> read) where T : class { T x = Open(cab, read); if (x == null) throw new InvalidDataException(); return x; }
        /// Lets through only so much between one piece and the next.
        sealed class Meter : Stream
        {
            readonly Stream s; public long Left; public Meter(Stream s) { this.s = s; } public override int Read(byte[] b, int at, int n) { int got = s.Read(b, at, n); Left -= got; if (Left < 0) throw new InvalidDataException(); return got; }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } } public override long Length { get { throw new NotSupportedException(); } } public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } } public override void Flush() { } public override long Seek(long o, SeekOrigin w) { throw new NotSupportedException(); } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int at, int n) { throw new NotSupportedException(); }
        }
        /// The names stay in memory until the end, so they have a limit too.
        sealed class Few : NameTable
        {
            int n; void Count(string had) { if (had == null && ++n > Names) throw new InvalidDataException(); } public override string Add(string key) { Count(Get(key)); return base.Add(key); } public override string Add(char[] key, int start, int len) { Count(Get(key, start, len)); return base.Add(key, start, len); }
        }
        /// The pieces of the list with these paths under its root, one at a time: only the one being looked at is in memory, whatever the size of the file. Without reaching for anything outside it, whatever it asks for.
        internal static IEnumerable<XmlElement> Each(Stream s, params string[] paths)
        {
            s.Position = 0; Meter m = new Meter(s); m.Left = Room; Few names = new Few(); XmlReaderSettings o = new XmlReaderSettings(); o.DtdProcessing = DtdProcessing.Prohibit; o.XmlResolver = null; o.NameTable = names; o.IgnoreComments = o.IgnoreWhitespace = o.IgnoreProcessingInstructions = true; List<string> at = new List<string>(); using (XmlReader r = XmlReader.Create(m, o))
            {
                r.MoveToContent(); bool more = r.Read(); while (more)
                {
                    m.Left = Room; if (r.NodeType != XmlNodeType.Element) { more = r.Read(); continue; } int deep = r.Depth - 1; if (at.Count > deep) at.RemoveRange(deep, at.Count - deep); at.Add(r.LocalName); string path = string.Join("/", at.ToArray());
                    if (Array.IndexOf(paths, path) >= 0) { XmlDocument d = new XmlDocument(names); d.XmlResolver = null; XmlElement e = (XmlElement)d.ReadNode(r); yield return e; more = !r.EOF; } else if (Array.Exists(paths, delegate(string p) { return p.StartsWith(path + "/", StringComparison.Ordinal); })) more = r.Read(); else { m.Left = long.MaxValue; /* what is passed over is not kept */ r.Skip(); more = !r.EOF; }
                }
            }
        }
        static List<XmlElement> Kids(XmlNode n, string name) { List<XmlElement> l = new List<XmlElement>(); if (n != null) foreach (XmlNode x in n.ChildNodes) if (x is XmlElement && x.LocalName == name) l.Add((XmlElement)x); return l; }
        static XmlElement Kid(XmlNode n, params string[] path) { XmlElement at = null; foreach (string p in path) { List<XmlElement> l = Kids(n, p); if (l.Count == 0) return null; n = at = l[0]; } return at; }
        static string Of(XmlNode n, params string[] path) { XmlElement e = Kid(n, path); return e == null ? "" : e.InnerText.Trim(); }
        static DateTime? Day(string s, string form) { DateTime t; return DateTime.TryParseExact(s ?? "", form, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t.Year >= 2005 ? t : (DateTime?)null; }

        // ---- HP: the parts of the model, each with the driver of now and the package that brings it
        sealed class Part_ { public string Version, Date; public int Long; public Version Top; public List<string> Packs = new List<string>(); }
        /// Twice through the file: first which part is the one of each driver, and then only the packages those parts ask for.
        internal static List<PageList.Item> OfHp(Stream s, List<Drive_> mine)
        {
            List<PageList.Item> l = new List<PageList.Item>(); Part_[] best = new Part_[mine.Count]; HashSet<string> wanted = new HashSet<string>(); Model = ""; foreach (XmlElement x in Each(s, "SystemInfo", "Devices/Device"))
            {
                if (x.LocalName == "SystemInfo") { Model = Regex.Replace(Of(x, "System", "SystemFamily"), @"^\w+\s+", ""); continue; } string id = Of(x, "DeviceId"), said = Of(x, "DriverVersion"); Version v; if (id == "" || Kid(x, "Solutions") == null || !Version.TryParse(said, out v)) continue;
                for (int i = 0; i < best.Length; i++) { string own = mine[i].Device; if (own == null || !Official.Part(own, id) && !Official.Part(id, own)) continue; int fit = Math.Min(id.Length, (own ?? "").Length); if (best[i] != null && fit <= best[i].Long && (fit < best[i].Long || v <= best[i].Top)) continue; Part_ p = best[i] = new Part_ { Version = said, Date = Of(x, "DriverDate"), Long = fit, Top = v }; foreach (XmlElement u in Kids(Kid(x, "Solutions"), "UpdateInfo")) if (p.Packs.Count < 50) p.Packs.Add(u.GetAttribute("IdRef")); }
            }
            foreach (Part_ p in best) if (p != null) wanted.UnionWith(p.Packs); Dictionary<string, string> page = new Dictionary<string, string>(); /* the ones that are drivers, with the page of the notes */ PageList.Item bios = null; foreach (XmlElement p in Each(s, "Solutions/UpdateInfo"))
            {
                string id = Of(p, "Id"), kind = Of(p, "Category"); if (wanted.Contains(id)) { if (kind.StartsWith("Driver")) page[id] = Notes(p); else page.Remove(id); } if (bios == null && kind.StartsWith("BIOS") && Regex.IsMatch(Of(p, "Name"), @"\bBIOS\b")) { bios = new PageList.Item { Kind = "BIOS", Name = Of(p, "Name"), Version = Of(p, "Version"), Date = Day(Of(p, "DateReleased"), "yyyy-MM-dd"), Mine = Bios(), Page = Notes(p) }; bios.State = FromBios(bios.Version, bios.Mine); }
            }
            if (bios != null) l.Add(bios); for (int k = 0; k < best.Length; k++)
            {
                Drive_ one = mine[k]; string pack = best[k] == null ? null : best[k].Packs.Find(page.ContainsKey); if (pack == null) continue; PageList.Item i = new PageList.Item { Kind = one.Kind, Name = one.Name, Version = best[k].Version, Date = Day(best[k].Date, "MM/dd/yyyy"), Mine = Drivers.Said(one), Page = page[pack] }; int? n = Compare(i.Version, one.Version); i.State = n == null ? "unknown" : n > 0 ? "newer" : n < 0 ? "older" : "same"; if (n > 0) Official.Offer(one, i.Version, i.Date); if (one.Name.StartsWith("NVIDIA") && one.Kind == "Vídeo") i.Version = Changes.Short(i.Version); l.Add(i);
            }
            return Sorted(l);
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
        internal static string Place(Stream index, string code)
        {
            foreach (XmlElement g in Each(index, "GroupManifest")) foreach (XmlElement b in Kids(Kid(g, "SupportedSystems"), "Brand")) foreach (XmlElement m in Kids(b, "Model")) { if (!m.GetAttribute("systemID").Equals(code, StringComparison.OrdinalIgnoreCase)) continue; XmlElement at = Kid(g, "ManifestInformation"); string p = at == null ? "" : at.GetAttribute("path").TrimStart('/'); if (Regex.IsMatch(p, @"^[\w./ -]+\.cab$", RegexOptions.IgnoreCase) && !p.Contains("..")) { Model = (Of(b, "Display") + " " + Of(m, "Display")).Trim(); return p.Replace(" ", "%20"); } } return null;
        }
        internal static List<PageList.Item> OfDell(Stream s, List<Drive_> mine, string code)
        {
            List<PageList.Item> page = new List<PageList.Item>(); foreach (XmlElement c in Each(s, "SoftwareComponent"))
            {
                if (page.Count >= Rows) throw new InvalidDataException();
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
