using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One program that Windows, or the protection of a game, wrote down as fallen. Life: seconds since it was opened, -1 when nobody wrote it. Package: the folder of the driver the culprit file came from, null when it is not part of a driver.
    public sealed class Crash_ { public string Time { get; set; } public string Exe { get; set; } public string Module { get; set; } public string Build { get; set; } /* the version of that file */ public string Package { get; set; } public string Code { get; set; } public int Life { get; set; } public string From { get; set; } public string Game { get; set; } public DateTime When { get { return Store.Time(Time); } } }
    /// One driver put in place. Class, Version, Date and Maker come from the driver itself, and are null when its folder is already gone.
    public sealed class Swap_ { public string Time { get; set; } public string Package { get; set; } public string Class { get; set; } public string Version { get; set; } public string Date { get; set; } public string Maker { get; set; } public DateTime When { get { return Store.Time(Time); } } internal bool Screen { get { return "Display".Equals(Class, StringComparison.OrdinalIgnoreCase); } } }

    /// Programs that close by themselves, and what was happening to the drivers at that moment. A file of a driver that was being replaced says nothing against the part, and a game that closes while opening is told with the driver it had, never with a cause that nobody wrote.
    public static class Crash
    {
        public const string Name = "programas.json"; internal const int Around = 600 /* seconds an installer may take between removing one driver and finishing the other */, Opening = 120, Many = 3; const int Most = 1500;
        public sealed class Shelf_ { public List<Crash_> All { get; set; } public List<Swap_> Swaps { get; set; } public List<Swap_> Now { get; set; } public Shelf_() { All = new List<Crash_>(); Swaps = new List<Swap_>(); Now = new List<Swap_>(); } } // Now: the drivers of the graphics chips in use when it was written
        public static Shelf_ Load(string folder) { string f = Path.Combine(folder, Name); try { if (File.Exists(f)) { Shelf_ s = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Deserialize<Shelf_>(Store.Text(f)); if (s != null && s.All != null && s.Swaps != null && s.Now != null) { s.All.RemoveAll(delegate(Crash_ c) { return c == null || c.Exe == null || c.When == DateTime.MinValue; }); s.Swaps.RemoveAll(delegate(Swap_ x) { return x == null || x.Package == null || x.When == DateTime.MinValue; }); s.Now.RemoveAll(delegate(Swap_ x) { return x == null; }); return s; } } } catch (Exception) { } /* it is read again from Windows */ return new Shelf_(); }

        // ---- what the records say
        internal static string Folder_(string path) { Match m = Regex.Match(path ?? "", @"\\DriverStore\\FileRepository\\([^\\]+\.inf_[^\\]+)\\", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null; }
        /// The driver without the mark of its version: two folders with the same one are the same driver in two versions.
        internal static string Inf(string package) { Match m = Regex.Match(package ?? "", @"^(.+?\.inf)_", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : package; }
        /// Class, version, date and maker, from the text of the driver.
        internal static string[] Head(string text)
        {
            string[] r = new string[4]; Match m = Regex.Match(text ?? "", @"^\s*Class\s*=\s*""?([^\s"";]+)", RegexOptions.Multiline | RegexOptions.IgnoreCase); if (m.Success) r[0] = m.Groups[1].Value; m = Regex.Match(text ?? "", @"^\s*DriverVer\s*=\s*(\d{1,2})/(\d{1,2})/(\d{4})\s*(?:,\s*([\d.]+))?", RegexOptions.Multiline | RegexOptions.IgnoreCase); if (m.Success) { if (m.Groups[4].Success) r[1] = m.Groups[4].Value; DateTime t; if (DateTime.TryParseExact(m.Groups[3].Value + "-" + m.Groups[1].Value.PadLeft(2, '0') + "-" + m.Groups[2].Value.PadLeft(2, '0'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t.Year >= 2010) r[2] = t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
            m = Regex.Match(text ?? "", @"^\s*Provider\s*=\s*(.+?)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase); if (m.Success) { string p = m.Groups[1].Value.Trim('"'); if (p.Length > 2 && p[0] == '%' && p.IndexOf('%', 1) > 1) { string key = p.Substring(1, p.IndexOf('%', 1) - 1); m = Regex.Match(text, @"^\s*" + Regex.Escape(key) + @"\s*=\s*""([^""]*)""", RegexOptions.Multiline | RegexOptions.IgnoreCase); p = m.Success ? m.Groups[1].Value : null; } r[3] = string.IsNullOrEmpty(p) ? null : p; } return r;
        }
        static readonly Dictionary<string, string[]> heads = new Dictionary<string, string[]>();
        /// Reads the driver that is kept in that folder of Windows. Four empty places when it is gone.
        internal static Func<string, string[]> Look = delegate(string package)
        {
            string[] r; lock (heads) if (heads.TryGetValue(package, out r)) return r; r = new string[4]; try { string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"DriverStore\FileRepository", package, Inf(package)); if (File.Exists(f) && new FileInfo(f).Length < 16 << 20) r = Head(File.ReadAllText(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } lock (heads) heads[package] = r; return r;
        };
        static bool Put(Failures.Raw r) { return r.From == "Microsoft-Windows-UserPnp" && r.Id == 20003; }
        static Swap_ Swapped(Failures.Raw r) { string p = Folder_(r.At(1)); if (p == null) return null; string[] h = Look(p); return new Swap_ { Time = Store.Stamp(r.Time), Package = p, Class = h[0] ?? (Regex.IsMatch(r.At(0), @"^(?:nvlddmkm|amdkmdag|amduw\w*|amdwddmg|igfx\w*|igdkmd\w*)$", RegexOptions.IgnoreCase) ? "Display" : null), Version = h[1], Date = h[2], Maker = h[3] ?? (Regex.IsMatch(r.At(0), "^nvlddmkm$", RegexOptions.IgnoreCase) ? "NVIDIA" : Regex.IsMatch(r.At(0), "^amd", RegexOptions.IgnoreCase) ? "AMD" : Regex.IsMatch(r.At(0), "^ig(?:fx|dkmd)", RegexOptions.IgnoreCase) ? "Intel" : null) }; }
        /// name: turns the file of a program into a game, or null.
        internal static Shelf_ Parse(List<Failures.Raw> raw, Func<string, string> name)
        {
            Shelf_ s = new Shelf_(); raw.Sort(delegate(Failures.Raw a, Failures.Raw b) { return a.Time.CompareTo(b.Time); }); foreach (Failures.Raw r in raw)
            {
                if (Put(r)) { Swap_ x = Swapped(r); if (x != null && !s.Swaps.Exists(delegate(Swap_ y) { return y.Package == x.Package && (x.When - y.When).TotalMinutes < 5; })) s.Swaps.Add(x); continue; } /* one driver brings several services */
                Crash_ c = null; if (r.From == "Application Error" && r.Id == 1000 && r.At(0) != "") c = new Crash_ { Exe = r.At(0), Module = r.At(3), Build = r.At(4), Code = r.At(6).ToLowerInvariant(), Package = Folder_(r.At(11)), Life = Age(r.At(9), r.Time), From = "windows", Game = name(r.At(10) == "" ? r.At(0) : r.At(10)) };
                else if (r.From == "EA Javelin Anticheat") { Match m = Regex.Match(r.At(0), @"([^\s\\/]+\.exe) exited unexpectedly(?:, exit code:? *(0x[0-9A-Fa-f]+))?", RegexOptions.IgnoreCase); if (m.Success) c = new Crash_ { Exe = m.Groups[1].Value, Module = "", Code = m.Groups[2].Value.ToLowerInvariant(), Life = -1, From = "ea", Game = name(m.Groups[1].Value) ?? Path.GetFileNameWithoutExtension(m.Groups[1].Value) }; }
                if (c == null || s.All.Exists(delegate(Crash_ o) { return o.Exe.Equals(c.Exe, StringComparison.OrdinalIgnoreCase) && Math.Abs((r.Time - o.When).TotalSeconds) < 30; })) continue; c.Time = Store.Stamp(r.Time); s.All.Add(c); /* several copies of a program that fall together, or one fall told twice, are one */
            }
            return s;
        }
        /// Windows writes when the program was opened as a count of ticks, in plain digits or in base 16.
        internal static int Age(string start, DateTime fell) { long t; if (string.IsNullOrEmpty(start) || !(start.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? long.TryParse(start.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out t) : long.TryParse(start, NumberStyles.None, CultureInfo.InvariantCulture, out t))) return -1; try { double s = (fell - DateTime.FromFileTime(t)).TotalSeconds; return s < -2 || s > 86400 * 60 ? -1 : (int)Math.Max(0, Math.Round(s)); } catch (ArgumentOutOfRangeException) { return -1; } }

        /// The change of driver a fall belongs to, or null. The file at fault has to be of the very driver that was changed: something else that falls at the same time is only a coincidence.
        internal static Swap_ Cause(Crash_ c, List<Swap_> l)
        {
            if (c.Package == null) return null; Swap_ best = null; foreach (Swap_ s in l)
            {
                if (!Inf(s.Package).Equals(Inf(c.Package), StringComparison.OrdinalIgnoreCase)) continue; double after = (c.When - s.When).TotalSeconds; bool old = s.Package != c.Package; if (Math.Abs(after) > (old ? Around : Opening) || old && after > 0 && c.Life >= 0 && c.Life < after) continue; /* the last part: it was opened after the change and still found the old file, so the change does not explain it */ if (best == null || Math.Abs((c.When - s.When).TotalSeconds) < Math.Abs((c.When - best.When).TotalSeconds)) best = s;
            }
            return best;
        }
        /// Whether the driver that was changed may be the one that restarted: in a computer with two chips, the change of one says nothing of the other. What is not known does not separate them.
        internal static bool Same_(string maker, string driver) { string of = Regex.IsMatch(driver ?? "", "^nv", RegexOptions.IgnoreCase) ? "NVIDIA" : Regex.IsMatch(driver ?? "", "^(?:amd|ati)", RegexOptions.IgnoreCase) ? "AMD|Advanced Micro|ATI " : Regex.IsMatch(driver ?? "", "^ig", RegexOptions.IgnoreCase) ? "Intel" : null; return of == null || string.IsNullOrEmpty(maker) || Regex.IsMatch(maker, of, RegexOptions.IgnoreCase); }
        /// For the list of falls: a driver of the graphics chip that restarts because it is being replaced, or a program that falls inside the file being replaced, is not a fall of the chip nor of the game.
        internal static bool Excused(Failures.Raw r, List<Failures.Raw> all)
        {
            if (r.From == "nvlddmkm" || r.From == "Display") return all.Exists(delegate(Failures.Raw x) { if (!Put(x) || Math.Abs((x.Time - r.Time).TotalSeconds) > 90) return false; Swap_ s = Swapped(x); return s != null && s.Screen && Same_(s.Maker, r.From == "Display" ? r.At(0) : r.From); }); if (r.From == "dump") return all.Exists(delegate(Failures.Raw x) { return x.From == "Application Error" && Path.GetFileName(r.At(0)).Equals(x.At(0), StringComparison.OrdinalIgnoreCase) && Math.Abs((x.Time - r.Time).TotalSeconds) < 60 && Excused(x, all); }); if (r.From != "Application Error" || Folder_(r.At(11)) == null) return false;
            List<Swap_> l = new List<Swap_>(); foreach (Failures.Raw x in all) if (Put(x)) { Swap_ s = Swapped(x); if (s != null) l.Add(s); } return Cause(new Crash_ { Time = Store.Stamp(r.Time), Package = Folder_(r.At(11)), Life = Age(r.At(9), r.Time) }, l) != null;
        }

        /// Kept in the list of falls by a version that did not know yet that the driver was being replaced.
        internal static bool Replaced(Shelf_ s, Failure f) { return f.Kind == "driver" && s.Swaps.Exists(delegate(Swap_ x) { return x.Screen && Math.Abs((x.When - f.When).TotalSeconds) <= 90; }); }
        static readonly object writing = new object();
        internal static string Query(DateTime since) { return "*[System[TimeCreated[timediff(@SystemTime) <= " + (long)Math.Max(1000, (DateTime.Now - since).TotalMilliseconds) + "] and "; }
        /// Reads what is new and keeps it, because Windows throws its own records away. Only reads, and never asks for permission.
        public static void Update(string folder, DateTime now)
        {
            lock (writing)
            {
                Shelf_ s = Load(folder); DateTime since = now.AddDays(-60); foreach (Crash_ c in s.All) if (c.When.AddHours(-1) > since && c.When <= now) since = c.When.AddHours(-1); if (s.Swaps.Count == 0) since = now.AddDays(-60); List<Failures.Raw> raw = new List<Failures.Raw>(); Failures.Take(raw, "Application", Query(since) + "((Provider[@Name='Application Error'] and EventID=1000) or Provider[@Name='EA Javelin Anticheat'])]]", 1000); Failures.Take(raw, "System", Query(now.AddDays(-60)) + "Provider[@Name='Microsoft-Windows-UserPnp'] and EventID=20003]]", 400);
                Shelf_ n = Parse(raw, delegate(string path) { Found g = path.IndexOf('\\') < 0 ? null : Library.Identify(path, null, null); return g == null ? null : g.Name; }); string was = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Serialize(s); Join(s, n, now); s.Now = Cards_(); string text = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Serialize(s); if (text != was || !File.Exists(Path.Combine(folder, Name))) Store.Write(Path.Combine(folder, Name), text);
            }
        }
        internal static void Join(Shelf_ s, Shelf_ n, DateTime now)
        {
            foreach (Crash_ c in n.All) if (!s.All.Exists(delegate(Crash_ o) { return o.Exe.Equals(c.Exe, StringComparison.OrdinalIgnoreCase) && Math.Abs((o.When - c.When).TotalSeconds) < 30; })) s.All.Add(c); foreach (Swap_ x in n.Swaps) if (!s.Swaps.Exists(delegate(Swap_ o) { return o.Package == x.Package && Math.Abs((o.When - x.When).TotalMinutes) < 5; })) s.Swaps.Add(x);
            s.All.RemoveAll(delegate(Crash_ c) { return (now - c.When).TotalDays > 120; }); s.Swaps.RemoveAll(delegate(Swap_ x) { return (now - x.When).TotalDays > 400; }); s.All.Sort(delegate(Crash_ a, Crash_ b) { return a.When.CompareTo(b.When); }); s.Swaps.Sort(delegate(Swap_ a, Swap_ b) { return a.When.CompareTo(b.When); }); if (s.All.Count > Most) s.All.RemoveRange(0, s.All.Count - Most);
        }
        static List<Swap_> Cards_() { List<Swap_> l = new List<Swap_>(); foreach (Drive_ d in Drivers.Read()) if (d.Kind == "Vídeo") l.Add(new Swap_ { Class = "Display", Version = d.Version, Date = d.Date == null ? null : d.Date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Maker = Brand(d.Name) }); return l; }

        // ---- what they mean
        internal static string Brand(string s) { return Regex.IsMatch(s ?? "", "NVIDIA", RegexOptions.IgnoreCase) ? "NVIDIA" : Regex.IsMatch(s ?? "", @"\bAMD\b|Advanced Micro|Radeon", RegexOptions.IgnoreCase) ? "AMD" : Regex.IsMatch(s ?? "", "Intel", RegexOptions.IgnoreCase) ? "Intel" : null; }
        internal static string Page(string brand) { return brand == "NVIDIA" ? "https://www.nvidia.com/Download/index.aspx" : brand == "AMD" ? "https://www.amd.com/en/support/download/drivers.html" : brand == "Intel" ? "https://www.intel.com/content/www/us/en/download-center/home.html" : null; }
        static string Said(Swap_ s) { return s.Version == null ? null : Brand(s.Maker) == "NVIDIA" && s.Screen ? Changes.Short(s.Version) : s.Version; }
        static int Rank(string brand) { return brand == "NVIDIA" ? 0 : brand == "AMD" ? 1 : brand == "Intel" ? 2 : 3; }
        /// The driver of the graphics chip that was in place then: the last one put before that moment, or the one of now when none came after. null: nobody knows. In a computer with two, the one that is not inside an Intel processor.
        internal static Swap_ InForce(Shelf_ s, DateTime at, out Swap_ later) { return InForce(s, at, null, out later); }
        /// maker: the one of the file that failed, when it is known. In a computer with two chips the fall inside the driver of one says nothing of the other.
        internal static Swap_ InForce(Shelf_ s, DateTime at, string maker, out Swap_ later)
        {
            later = null; Swap_ best = null; List<string> brands = new List<string>(); foreach (Swap_ x in s.Now) if (Brand(x.Maker) != null && !brands.Contains(Brand(x.Maker))) brands.Add(Brand(x.Maker)); foreach (Swap_ x in s.Swaps) if (x.Screen && Brand(x.Maker) != null && !brands.Contains(Brand(x.Maker))) brands.Add(Brand(x.Maker)); brands.Sort(delegate(string a, string b) { return Rank(a).CompareTo(Rank(b)); }); if (maker == null && brands.Count == 0) return null; string of = maker ?? brands[0];
            foreach (Swap_ x in s.Swaps) if (x.Screen && Brand(x.Maker) == of) { if (x.When <= at) best = x; else later = x; } if (best == null && later == null) best = s.Now.Find(delegate(Swap_ x) { return Brand(x.Maker) == of; }); if (best != null && later != null && later.Version == best.Version) later = null; return best;
        }
        static string On(DateTime t) { return t.ToString(Lang.F("d 'de' MMMM"), Lang.Culture) + ", " + Clock.Hour(t); } static string Full(DateTime t) { return t.ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture); }
        static string Span_(double s) { s = Math.Abs(s); return s < 90 ? Math.Round(s).ToString("0") + " s" : Math.Round(s / 60).ToString("0") + " min"; }
        static string Listed(List<string> l) { return l.Count == 1 ? l[0] : string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + Lang.T(" e ") + l[l.Count - 1]; }
        static string Class_(Swap_ s) { return s.Screen ? Lang.T("driver de vídeo") : "driver"; }

        /// Whether the computer saw the game stay open. null: Box Box was closed, or the game was never seen.
        static bool? Stayed(Dictionary<string, List<Slot>> trail, string exe, DateTime from, DateTime to)
        {
            List<Slot> on; if (!trail.TryGetValue("", out on) || !Slots.Has(on, to, 0)) return null; List<Slot> l; string key = null; foreach (string k in trail.Keys) if (k.Equals("jogo\t" + exe, StringComparison.OrdinalIgnoreCase)) key = k; if (key == null) return false; l = trail[key]; foreach (Slot s in l) if (s.To >= from && s.From <= to && s.Hours * 3600 > Opening) return true; return false;
        }
        internal static List<Clue> Clues(Shelf_ s, Dictionary<string, List<Slot>> trail, Dictionary<string, GameInfo> games, DateTime now)
        {
            List<Clue> l = new List<Clue>(); Dictionary<Swap_, List<Crash_>> swapped = new Dictionary<Swap_, List<Crash_>>(); List<Crash_> rest = new List<Crash_>(); foreach (Crash_ c in s.All) { if (c.When > now || (now - c.When).TotalDays > 30) continue; Swap_ x = Cause(c, s.Swaps); if (x == null) { rest.Add(c); continue; } List<Crash_> of; if (!swapped.TryGetValue(x, out of)) swapped[x] = of = new List<Crash_>(); of.Add(c); }
            // ---- games that close while they open
            Dictionary<string, List<Crash_>> open = new Dictionary<string, List<Crash_>>(StringComparer.OrdinalIgnoreCase); foreach (Crash_ c in rest) { if ((now - c.When).TotalDays > 7) continue; if (Title(c, games) == null || !(c.Life >= 0 ? c.Life <= Opening : Stayed(trail, c.Exe, c.When.AddMinutes(-2), c.When) == false)) continue; string which = c.Exe + "\t" + Title(c, games); List<Crash_> of; if (!open.TryGetValue(which, out of)) open[which] = of = new List<Crash_>(); of.Add(c); }
            foreach (List<Crash_> of in open.Values)
            {
                Crash_ c = of[of.Count - 1]; List<Slot> ran; bool well = false; foreach (string k in trail.Keys) if (k.Equals("jogo\t" + c.Exe, StringComparison.OrdinalIgnoreCase)) { ran = trail[k]; foreach (Slot x in ran) if (x.To > c.When && (x.To - (x.From > c.When ? x.From : c.When)).TotalSeconds > Opening) well = true; } if (well) continue; /* it opened afterwards: solved */
                bool inside = c.Package != null && Look(c.Package)[0] != null && Look(c.Package)[0].Equals("Display", StringComparison.OrdinalIgnoreCase); string of_ = inside ? Brand(Look(c.Package)[3]) : null; Swap_ later, d = InForce(s, c.When, of_, out later); string brand = d != null ? Brand(d.Maker) : later != null ? Brand(later.Maker) : of_;
                string t = (of.Count == 1 ? Lang.T("Foi em ") : of.Count + Lang.T(" vezes nos últimos 7 dias, a última em ")) + On(c.When) + (c.Life >= 0 ? ", " + c.Life + Lang.T(" s depois de abrir.") : Lang.T(", antes de o jogo ficar aberto.")) + (c.From == "ea" ? Lang.T(" Quem anotou foi a proteção contra trapaça da EA") + (c.Code == "" ? "." : Lang.T(", com o código ") + c.Code + ".") : c.Module == "" ? "" : Lang.T(" O erro apareceu em ") + c.Module + (inside ? Lang.T(", que é um arquivo do driver de vídeo.") : "."));
                if (d != null && Said(d) != null) { DateTime made; bool dated = DateTime.TryParseExact(d.Date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out made); int months = dated ? (c.When.Year - made.Year) * 12 + c.When.Month - made.Month : 0; t += Lang.T(" O driver de vídeo nessa hora era o ") + brand + " " + Said(d) + (dated ? Lang.T(", de ") + Full(made) + (months >= 2 ? " (" + months + Lang.T(" meses antes)") : "") : "") + "."; }
                t += later != null ? Lang.T(" Depois disso ele foi trocado") + (Said(later) == null ? "" : Lang.T(" pelo ") + Said(later)) + Lang.T(", em ", "on") + On(later.When) + Lang.T(". Tente abrir o jogo de novo.") : inside ? Lang.T(" Vale conferir se há um driver mais novo.") : Lang.T(" O registro não diz se a causa é o driver. Se o jogo pediu um mais novo, confira a versão no site do fabricante.");
                l.Add(new Clue { Sure = inside && later == null ? Lang.T("Suspeita") : Lang.T("Fato"), Kind = later != null ? "info" : "warn", Exe = c.Exe, Title = Title(c, games) + Lang.T(" fechou ao abrir"), Text = t, Go = Page(brand), Label = brand == null ? null : Lang.T("Ver driver da ") + brand });
            }
            // ---- programs that fell because a driver was replaced under them
            List<Swap_> order = new List<Swap_>(swapped.Keys); order.Sort(delegate(Swap_ a, Swap_ b) { return b.When.CompareTo(a.When); }); foreach (Swap_ x in order.GetRange(0, Math.Min(2, order.Count)))
            {
                List<Crash_> of = swapped[x]; List<string> who = new List<string>(), files = new List<string>(); foreach (Crash_ c in of) { string n = Title(c, games) ?? c.Exe; if (!who.Contains(n)) who.Add(n); if (!files.Contains(c.Module)) files.Add(c.Module); } Crash_ first = of[0]; double gap = (first.When - x.When).TotalSeconds; Swap_ from = new Swap_ { Class = x.Class, Maker = x.Maker, Version = Look(first.Package)[1] }; if (from.Version == null) { Swap_ known = s.Swaps.Find(delegate(Swap_ y) { return y.Package == first.Package; }); if (known != null) from.Version = known.Version; } if (from.Version == null && x.Screen && Brand(x.Maker) == "NVIDIA" && Regex.IsMatch(first.Build ?? "", @"^\d+\.\d+\.1\d\.\d{4}$")) from.Version = first.Build; /* its files carry the number of the driver in the last digits */ bool two = first.Package != x.Package && Said(from) != null && Said(x) != null && Said(from) != Said(x);
                l.Add(new Clue { Sure = Lang.T("Fato"), Kind = "info", Title = Listed(who) + (who.Count == 1 ? Lang.T(" caiu na troca do ") : Lang.T(" caíram na troca do ")) + Class_(x), Text = Lang.T("Foi em ") + On(first.When) + ", " + Span_(gap) + (gap >= 0 ? Lang.T(" depois de o Windows trocar o driver") : Lang.T(" antes de o Windows terminar de trocar o driver")) + (two ? " " + Said(from) + Lang.T(" pelo ") + Said(x) : "") + Lang.T(". A queda foi dentro de ") + Listed(files) + Lang.T(", arquivo do driver que estava sendo trocado com o programa aberto.") + (x.Screen ? Lang.T(" Isso não aponta defeito na placa.") : "") + Lang.T(" Para evitar, feche os programas antes de instalar e reinicie depois.") });
            }
            // ---- any other program that keeps falling
            Dictionary<string, List<Crash_>> often = new Dictionary<string, List<Crash_>>(StringComparer.OrdinalIgnoreCase); foreach (Crash_ c in rest) { if ((now - c.When).TotalDays > 14 || Title(c, games) != null) continue; List<Crash_> of; if (!often.TryGetValue(c.Exe, out of)) often[c.Exe] = of = new List<Crash_>(); of.Add(c); } List<List<Crash_>> most = new List<List<Crash_>>(often.Values); most.RemoveAll(delegate(List<Crash_> of) { return of.Count < Many; }); most.Sort(delegate(List<Crash_> a, List<Crash_> b) { return b.Count.CompareTo(a.Count); });
            foreach (List<Crash_> of in most.GetRange(0, Math.Min(2, most.Count))) { Crash_ c = of[of.Count - 1]; bool same = of.TrueForAll(delegate(Crash_ x) { return string.Equals(x.Module, c.Module, StringComparison.OrdinalIgnoreCase); }); l.Add(new Clue { Sure = Lang.T("Fato"), Kind = "info", Title = c.Exe + Lang.T(" fecha sozinho"), Text = of.Count + Lang.T(" vezes em 14 dias, a última em ") + On(c.When) + ". " + (!same ? Lang.T("O erro apareceu em lugares diferentes, então não dá para apontar um arquivo.") : c.Package != null ? Lang.T("Sempre dentro de ") + c.Module + Lang.T(", que é um arquivo de driver.") : c.Module.Equals(c.Exe, StringComparison.OrdinalIgnoreCase) ? Lang.T("Sempre dentro do próprio programa. Atualizar ou reinstalar ele é o primeiro teste.") : c.Module == "" || c.Module == "unknown" ? Lang.T("O Windows não anotou em qual arquivo.") : Lang.T("Sempre em ") + c.Module + Lang.T(". É onde o erro aparece, e nem sempre quem causou.")) }); }
            return l;
        }
        /// The name people know the game by. null: not a game.
        /// Windows wrote the whole path of the file, so the game it gave comes first. With only the name of the file, and two games that use it, nobody knows which one was.
        internal static string Title(Crash_ c, Dictionary<string, GameInfo> games)
        {
            if (c.From == "windows" && c.Game != null || games == null) return c.Game; string one = null; foreach (GameInfo g in games.Values) if (g != null && !string.IsNullOrEmpty(g.Path) && !string.IsNullOrEmpty(g.Name) && g.Path.EndsWith("\\" + c.Exe, StringComparison.OrdinalIgnoreCase)) { if (one != null && one != g.Name) return c.Game; one = g.Name; } return one ?? c.Game;
        }
        /// What just happened comes first in the diagnosis.
        internal static void Add(Diagnosis r, Shelf_ s, List<string> trail, DateTime alive, Dictionary<string, GameInfo> games, DateTime now) { if (s.All.Count > 0) r.Clues.InsertRange(0, Clues(s, Suspect.Everything(trail, alive), games, now)); }
    }

    sealed partial class Ui
    {
        DateTime crashAt; volatile bool crashBusy;
        /// The part near the clock reads the records a few times a day. Whoever opens the diagnosis has just seen something fall, so it is read again then; the page is drawn again by itself when the file changes.
        void CrashLook_() { if (example || crashBusy || Math.Abs((DateTime.Now - crashAt).TotalSeconds) < 60) return; crashBusy = true; crashAt = DateTime.Now; string at = Folder; Behind_(delegate { Crash.Update(at, DateTime.Now); crashBusy = false; }, delegate { crashBusy = false; }); }
        /// The certainty and, when there is somewhere to go, the button.
        System.Windows.FrameworkElement Beside_(Clue c) { if (c.Go == null) return Tag(c.Sure); string to = c.Go; System.Windows.Controls.Button b = Act(c.Label, delegate { Open(to); }); System.Windows.Automation.AutomationProperties.SetName(b, c.Label + ": " + c.Title); return Side(Tag(c.Sure), b); }
    }
}
