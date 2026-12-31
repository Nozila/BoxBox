using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BoxBox
{
    /// A recorded match with the time it began.
    sealed class Match_ { public DateTime From; public string Key; public List<Moment> Moments; }

    /// Everything the crossing looks at, for this computer and nothing else.
    sealed class Ground
    {
        public bool Folds = true; /* it has a lid to close */ public Awake Awake = new Awake(); public List<Happening> Facts = new List<Happening>(); public Dictionary<string, List<Slot>> Trail = new Dictionary<string, List<Slot>>(); public List<Failure> Falls = new List<Failure>(); public List<Change> Changes = new List<Change>(); public List<Session> Played = new List<Session>(); public List<Match_> Runs = new List<Match_>(); public List<Suspect> Suspects = new List<Suspect>(); public Dictionary<string, GameInfo> Games; public DateTime Now; public bool Laptop, Nvidia; public int Unsure; /* times a disk left and nobody said who took it */ public List<string> Lines = new List<string>(); public DateTime Alive;
        public static Ground Of(Happenings.Shelf_ shelf, List<string> trail, DateTime alive, List<Failure> falls, List<Change> changes, List<Session> played, List<Match_> runs, Dictionary<string, GameInfo> games, DateTime now)
        {
            Ground g = new Ground(); g.Facts = shelf.All; g.Lines = trail; g.Alive = alive; g.Changes = changes; g.Played = played; g.Runs = runs ?? g.Runs; g.Games = games; g.Now = now; g.Trail = Suspect.Everything(trail, alive); g.Falls = falls.FindAll(delegate(Failure f) { return !f.Out && !f.Unsure && f.When <= now && f.When >= now.AddDays(-60); }); g.Unsure = falls.FindAll(delegate(Failure f) { return f.Unsure && f.When <= now && f.When >= now.AddDays(-60); }).Count; g.Falls.Sort(delegate(Failure a, Failure b) { return a.When.CompareTo(b.When); });
            // Windows says when it was on. The trail, written every minute, knows better when a fall happened; without the records of Windows it answers for both.
            bool own = !shelf.All.Exists(delegate(Happening h) { return h.Kind == "ligou"; }); List<Happening> l = new List<Happening>(); foreach (string s in trail) { string[] p = s.Substring(20).Split('\t'); if (p.Length < 2) continue; string kind = p[0] == "fim" && p[1] == "corte" ? "fim" : own && p[0] == "inicio" ? "ligou" : own && p[0] == "fim" ? "desligou" : null; if (kind != null) l.Add(new Happening { Time = s.Substring(0, 19), Kind = kind, Value = "" }); }
            DateTime read = Store.Time(shelf.Read); if (own || read == DateTime.MinValue) read = alive; g.Awake = Awake.Of(Happenings.Join(shelf.All, l, now), read < now ? read : now); return g;
        }
        public static DateTime Earliest(DateTime now) { return now.AddDays(-60); }
        /// The separate moments of one kind of fall. Falls within two hours count once: one bad night would prove anything.
        public List<DateTime> Moments_(string group)
        {
            List<DateTime> l = new List<DateTime>(), r = new List<DateTime>(); foreach (Failure f in Falls) if (Cross.Of(f) == group) { DateTime t = Awake.Fell(f); if (t != DateTime.MinValue) l.Add(t); } l.Sort(); DateTime last = DateTime.MinValue; foreach (DateTime t in l) { if (last == DateTime.MinValue || (t - last).TotalHours >= 2) r.Add(t); last = t; } return r;
        }
        public List<Slot> Of(string kind, string value) { List<Slot> l = new List<Slot>(); foreach (KeyValuePair<string, List<Slot>> x in Trail) { int i = x.Key.IndexOf('\t'); if (i >= 0 && x.Key.Substring(0, i) == kind && (value == null || x.Key.Substring(i + 1).StartsWith(value))) l.AddRange(x.Value); } return Slots.Join(l); }
        /// The time the computer was working hard, as far as it was measured: matches, and the AI on the graphics chip.
        public List<Slot> Loaded()
        {
            List<Slot> l = new List<Slot>(Of("jogo", null)); l.AddRange(Of("ia", "placa")); foreach (Session s in Played) { DateTime t = Store.Time(s.When); if (t != DateTime.MinValue && s.Seconds > 0) l.Add(new Slot(t, t.AddSeconds(s.Seconds))); } return Slots.Since(l, Earliest(Now), Now);
        }
        /// The drivers and updates Windows wrote down, in the shape of the other changes. The graphics driver is already followed by its own version.
        public List<Change> Installed()
        {
            List<Change> l = new List<Change>(); foreach (Happening h in Facts) if (!h.First && (h.Kind == "windows" || h.Kind == "driver" && Happenings.Group(h) != "Vídeo")) l.Add(new Change { Time = h.Time, Kind = h.Kind == "windows" ? "kb" : "inf:" + Happenings.Same(h), Value = h.Value, Text = Happenings.Label(h) });
            // What came together is one change: nothing here could tell one from the other.
            List<Change> r = new List<Change>(); List<string> names = new List<string>(); Action<Change> name = delegate(Change c) { if (names.Count > 1) c.Text = string.Join(", ", names.GetRange(0, Math.Min(3, names.Count)).ToArray()) + (names.Count > 3 ? Lang.T(" e mais ") + (names.Count - 3) : ""); }; foreach (Change c in l) { if (r.Count > 0 && (c.When - r[r.Count - 1].When).TotalHours < 2) { if (!names.Contains(c.Text)) names.Add(c.Text); name(r[r.Count - 1]); continue; } names.Clear(); names.Add(c.Text); r.Add(c); } return r;
        }
    }

    /// One thing that was on, weighed: in how many falls it was there and for how many hours it was there with nothing falling.
    public sealed class Weighed
    {
        /// Kind and Value together name it for the test by elimination. State: strong, weak, open (it cannot be told yet) or out.
        public string Kind, Value = "", Title, Group, State = "open", Missing = ""; public int With, Falls; public double Clean, All, Share, Alone, Chance = 1; public bool Playing, Daily; /* what lasts a whole day is compared by the day: ten falls on the day of one driver are one coincidence, not ten */ public List<DateTime> At = new List<DateTime>(); public List<string> Together = new List<string>(); internal List<Slot> On = new List<Slot>();
        public string Key { get { return Kind + "|" + Value; } }
        public bool Likely { get { return State == "strong" || State == "weak"; } }
        static string H(double h) { return h < 1 ? Math.Round(h * 60).ToString("0") + " min" : h.ToString(h < 10 ? "0.#" : "0", Lang.Culture) + " h"; }
        internal static string Count(int n, bool daily) { return n == 1 ? daily ? Lang.T("1 dia com queda") : Lang.T("1 momento de queda") : n + (daily ? Lang.T(" dias com queda") : Lang.T(" momentos de queda")); }
        public string Text
        {
            get
            {
                return Lang.T("Presente em ") + With + Lang.T(" de ") + Count(Falls, Daily) + Lang.T(". Também esteve presente em ") + H(Clean) + Lang.T(" sem queda nenhuma, ") + Share.ToString(Share < .1 ? "0.0%" : "0%", Lang.Culture) + (Playing ? Lang.T(" do tempo de jogo medido. ") : Lang.T(" do tempo medido. ")) + (State == "strong" ? Lang.T("Por acaso isso quase não acontece. ") : State == "weak" ? Lang.T("Ainda pode ser coincidência. ") : "") + Missing + (Together.Count == 0 ? "" : Lang.T(" Aparece nas mesmas quedas que: ") + string.Join(", ", Together.ToArray()) + Lang.T(". Só um teste separa um do outro."));
            }
        }
    }

    /// Puts each kind of fall beside everything Windows and Box Box wrote down. The limits come from the hours of this computer, never from a number chosen on another one.
    static class Weigh
    {
        public const int Least = 3; public const double Hours = 3; const int Edge = 90; /* seconds: what was just switched off still counts */ const int Minutes = 3; /* the last minutes before a fall */
        sealed class Sign { public string Kind, Value = "", Title; public List<Slot> On, Base; }
        static readonly CultureInfo Br = Lang.Culture;
        static List<DateTime> Times(Ground g, Predicate<Happening> which) { List<DateTime> l = new List<DateTime>(); foreach (Happening h in g.Facts) if (which(h)) l.Add(h.When); return l; }

        /// What Windows wrote and what the trail saw, each with the time in which it could be seen.
        static List<Sign> Signs_(Ground g)
        {
            List<Sign> l = new List<Sign>(); DateTime from = Ground.Earliest(g.Now); List<Slot> on = Slots.Since(g.Awake.On, from, g.Now); if (on.Count == 0) return l; Action<string, string, string, List<Slot>, List<Slot>> add = delegate(string kind, string value, string title, List<Slot> s, List<Slot> b) { if (s.Count > 0) l.Add(new Sign { Kind = kind, Value = value, Title = title, On = s, Base = b }); };
            List<DateTime> boot = new List<DateTime>(), woke = new List<DateTime>(); foreach (Awake.Stretch s in g.Awake.All) if (s.Woke) woke.Add(s.From); else boot.Add(s.From);
            add("acordou", "", Lang.T("Os 15 minutos depois de acordar da suspensão"), Slots.After(woke, 15), on); add("ligou", "", Lang.T("Os 15 minutos depois de ligar"), Slots.After(boot, 15), on);
            double[] limit = { Long(g, from) }; if (limit[0] > 0) { List<Slot> old = new List<Slot>(); foreach (Awake.Stretch s in g.Awake.All) if (s.To > s.Boot.AddHours(limit[0])) old.Add(new Slot(s.From > s.Boot.AddHours(limit[0]) ? s.From : s.Boot.AddHours(limit[0]), s.To)); add("ligadoha", "", Lang.T("Mais de ") + limit[0].ToString(limit[0] < 10 ? "0.#" : "0", Br) + Lang.T(" h desde que o Windows foi iniciado"), old, on); }
            Power(g, on, from, add);
            List<DateTime> fixed_ = Times(g, delegate(Happening h) { return h.Kind == "whea"; }); add("whea", "", Lang.T("A hora seguinte a um erro de hardware que o próprio computador corrigiu"), Slots.After(fixed_, 60), on);
            Dictionary<string, List<DateTime>> put = new Dictionary<string, List<DateTime>>(); foreach (Happening h in g.Facts) if (!h.First && (h.Kind == "driver" || h.Kind == "windows")) { string k = h.Kind + "|" + (h.Kind == "driver" ? Happenings.Group(h) : ""); List<DateTime> t; if (!put.TryGetValue(k, out t)) put[k] = t = new List<DateTime>(); t.Add(h.When); }
            foreach (KeyValuePair<string, List<DateTime>> p in put) { string what = p.Key.Substring(p.Key.IndexOf('|') + 1); add(p.Key.StartsWith("driver") ? "instalou" : "atualizou", what, p.Key.StartsWith("driver") ? Lang.T("O dia seguinte à troca de um driver de ") + Happenings.Low(what) : Lang.T("O dia seguinte a uma atualização do Windows"), Slots.After(p.Value, 24 * 60), on); }
            add("mexeu", "", Lang.T("Os 10 minutos depois de um aparelho USB se desconectar"), Slots.After(Times(g, delegate(Happening h) { return h.Kind == "saiu" && h.Value != "PCI" || h.Kind == "disco-"; }), 10), on); add("falhou", "", Lang.T("A hora seguinte a um aparelho USB que o Windows desistiu de usar"), Slots.After(Times(g, delegate(Happening h) { return h.Kind == "falhou"; }), 60), on);
            List<Slot> seen = Slots.Meet(g.Of("vigia", "3"), on); HashSet<string> told = new HashSet<string>(); double all = Slots.Hours(seen);
            foreach (string k in g.Trail.Keys) if (k.StartsWith("usb:")) { string code = k.Substring(4, k.IndexOf('\t') - 4), name = k.Substring(k.IndexOf('\t') + 1); if (told.Add(code)) add("aparelho", code, Lang.T("O aparelho USB ligado: ") + name + " (" + code + ")", g.Of("usb:" + code, null), seen); }
            foreach (string k in g.Trail.Keys) if (k.StartsWith("janela\t")) { string exe = k.Substring(7); List<Slot> s = g.Trail[k]; if (exe != "" && Slots.Hours(s) >= .5) add("programa", exe, Lang.T("Usar o programa ") + Path.GetFileNameWithoutExtension(exe), s, seen); }
            Disks(g, on, told, add); return l;
        }
        /// The hours since the start that only a quarter of the time of this computer goes past. 0 when it is always started again soon.
        static double Long(Ground g, DateTime from)
        {
            List<double[]> l = new List<double[]>(); double most = 0, all = 0; foreach (Awake.Stretch s in g.Awake.All) if (s.To > from && s.To > s.From) { double a = (s.From - s.Boot).TotalHours, b = (s.To - s.Boot).TotalHours; l.Add(new double[] { a, b }); all += b - a; most = Math.Max(most, b); } if (all < Hours) return 0; double low = 0, high = most; for (int i = 0; i < 30; i++) { double mid = (low + high) / 2, over = 0; foreach (double[] s in l) over += Math.Max(0, s[1] - Math.Max(mid, s[0])); if (over > all / 4) low = mid; else high = mid; } return high < 1 ? 0 : Math.Round(high, high < 10 ? 1 : 0);
        }
        /// On battery, on the charger, and the minutes after going from one to the other. The computer says both by itself while it starts: that is nobody pulling a cable.
        static void Power(Ground g, List<Slot> on, DateTime from, Action<string, string, string, List<Slot>, List<Slot>> add)
        {
            List<Happening> l = g.Facts.FindAll(delegate(Happening h) { return h.Kind == "tomada" || h.Kind == "bateria"; }); if (l.Count == 0) return; List<Slot> battery = new List<Slot>(), charger = new List<Slot>(); List<DateTime> moved = new List<DateTime>(); for (int i = 0; i < l.Count; i++) { DateTime a = l[i].When, b = i + 1 < l.Count ? l[i + 1].When : g.Awake.Last; (l[i].Kind == "bateria" ? battery : charger).Add(new Slot(a, b)); bool starting = g.Awake.All.Exists(delegate(Awake.Stretch s) { return (a - s.From).TotalMinutes > -1 && (a - s.From).TotalMinutes < 2; }); if (i > 0 && l[i - 1].Kind != l[i].Kind && !starting) moved.Add(a); }
            List<Slot> known = Slots.Since(on, l[0].When, g.Now); add("bateria", "", Suited.Fed(g.Laptop, 0), Slots.Join(battery), known); add("tomada", "", Lang.T("Estar na tomada"), Slots.Join(charger), known); add("trocou", "", Suited.Fed(g.Laptop, 2), Slots.After(moved, 5), known);
        }
        /// The disks Windows saw come and go, for the days before the trail followed every device.
        static void Disks(Ground g, List<Slot> on, HashSet<string> told, Action<string, string, string, List<Slot>, List<Slot>> add)
        {
            Dictionary<string, List<Slot>> l = new Dictionary<string, List<Slot>>(); Dictionary<string, string> name = new Dictionary<string, string>(); Dictionary<string, DateTime> open = new Dictionary<string, DateTime>(); foreach (Happening h in g.Facts)
            {
                if (h.Kind != "disco+" && h.Kind != "disco-") continue; if (!string.IsNullOrEmpty(h.Text)) name[h.Value] = h.Text; if (h.Kind == "disco+") { if (!open.ContainsKey(h.Value)) open[h.Value] = h.When; continue; } DateTime was; if (open.TryGetValue(h.Value, out was)) { Close(g, l, h.Value, was, h.When); open.Remove(h.Value); }
            }
            foreach (KeyValuePair<string, DateTime> o in open) Close(g, l, o.Key, o.Value, g.Awake.Last); foreach (KeyValuePair<string, List<Slot>> d in l) { string n; if (!told.Contains(d.Key)) add("aparelho", d.Key, Lang.T("O disco externo ligado: ") + (name.TryGetValue(d.Key, out n) ? n : "USB") + " (" + d.Key + ")", Slots.Join(d.Value), on); }
        }
        /// Windows says it again at every start, so without that a disk only stays until the computer goes off.
        static void Close(Ground g, Dictionary<string, List<Slot>> l, string code, DateTime from, DateTime to) { foreach (Awake.Stretch s in g.Awake.All) if (s.From <= from && s.To >= from && s.To < to) { Awake.Stretch next = g.Awake.All.Find(delegate(Awake.Stretch x) { return x.From >= s.To; }); if (next != null && !next.Woke) to = s.To; break; } List<Slot> of; if (!l.TryGetValue(code, out of)) l[code] = of = new List<Slot>(); of.Add(new Slot(from, to)); }

        public static List<Weighed> Of(Ground g, string group)
        {
            List<Weighed> l = new List<Weighed>(); List<DateTime> falls = g.Moments_(group); if (falls.Count == 0) return l;
            foreach (Sign s in Signs_(g))
            {
                List<DateTime> could = falls.FindAll(delegate(DateTime t) { return Slots.Has(s.Base, t, Edge); }); bool daily = s.Kind == "instalou" || s.Kind == "atualizou"; if (daily) { List<DateTime> apart = new List<DateTime>(); foreach (DateTime t in could) if (apart.Count == 0 || (t - apart[apart.Count - 1]).TotalHours >= 24) apart.Add(t); could = apart; } if (could.Count == 0) continue; if (group == "disco" && (s.Kind == "aparelho" || s.Kind == "mexeu")) continue; /* a disk only fails while it is plugged in, and leaving is part of the failure */ List<Slot> on = Slots.Meet(s.On, s.Base); double all = Slots.Hours(s.Base), was = Slots.Hours(on); if (all <= 0) continue; Weighed w = new Weighed { Kind = s.Kind, Value = s.Value, Title = s.Title, On = s.On, Daily = daily, Falls = could.Count, All = all, Share = Math.Min(1, was / all) }; List<Slot> near = new List<Slot>(); foreach (DateTime t in could) { if (Slots.Has(s.On, t, Edge)) w.At.Add(t); near.Add(new Slot(t.AddHours(-1), t)); }
                w.With = w.At.Count; w.Clean = Slots.Hours(Slots.Less(on, near)); w.Alone = Diagnosis.AtLeast(w.With, w.Falls, w.Share); if (was > 0 && !(s.Kind == "aparelho" && w.Share > .97) /* the keyboard of a laptop never leaves: there is nothing to compare */) l.Add(w);
            }
            bool power = l.Exists(delegate(Weighed x) { return x.Kind == "bateria" || x.Kind == "tomada"; }), slept = g.Facts.Exists(delegate(Happening h) { return h.Kind == "acordou"; });
            List<Suspect> old = group == "placa" && g.Suspects.Count > 0 ? g.Suspects : Suspect.Find(g.Lines, g.Alive, g.Falls, group); Cross.Name(old, g.Games); foreach (Suspect s in old) if (!(s.Kind == "energia" && power || s.Kind == "acordou" && slept || s.Kind == "jogo" && group == "jogo" /* a game only closes when it is open */)) l.Add(new Weighed { Kind = s.Kind, Value = s.Value, Title = s.Title, With = s.With, Falls = s.Falls, Share = s.Share, Clean = s.Clean, All = s.All, Alone = s.Alone, At = s.At, Playing = s.InPlay, On = g.Of(s.Kind == "qual" ? "jogo" : s.Kind, s.Kind == "jogo" ? null : s.Value) });
            Readings(g, falls, l); foreach (Weighed w in l) { w.Group = group; Judge(w, l.Count); }
            foreach (Weighed w in l) if (w.Likely) foreach (Weighed o in l) if (o != w && o.Likely && Twins(w, o)) w.Together.Add(o.Title);
            l.Sort(delegate(Weighed a, Weighed b) { int x = Rank(a).CompareTo(Rank(b)); return x != 0 ? x : a.Chance != b.Chance ? a.Chance.CompareTo(b.Chance) : a.Alone != b.Alone ? a.Alone.CompareTo(b.Alone) : string.CompareOrdinal(a.Key, b.Key); }); return l;
        }
        static int Rank(Weighed w) { return w.State == "strong" ? 0 : w.State == "weak" ? 1 : w.State == "open" ? 2 : 3; }
        static bool Twins(Weighed a, Weighed b) { return a.At.Count == b.At.Count && a.At.TrueForAll(delegate(DateTime t) { return b.At.Exists(delegate(DateTime x) { return Math.Abs((x - t).TotalMinutes) < 10; }); }); }
        /// tried: how many things were looked at. Among many, one always looks guilty by chance.
        internal static void Judge(Weighed w, int tried)
        {
            w.Chance = Math.Min(1, w.Alone * tried); if (w.Falls < Least) { w.Missing = Lang.T("Com ") + Weighed.Count(w.Falls, w.Daily) + Lang.T(" não dá para concluir nada: preciso de pelo menos ") + Least + "."; return; }
            if (w.All < Hours) { w.Missing = Lang.T("Só acompanhei isso por pouco tempo. Preciso de pelo menos ") + Hours.ToString("0") + Lang.T(" horas."); return; }
            if (w.With >= 2 && w.Chance <= .01) { w.State = "strong"; return; } if (w.With >= 2 && w.Chance <= .05) { w.State = "weak"; w.Missing = More(w, tried, .01); return; }
            if (w.With == 0) { w.State = "out"; w.Missing = Lang.T("Não estava presente em nenhuma, então não explica essas quedas."); return; }
            if (w.Share > .9) { w.Missing = Lang.T("Está presente quase o tempo todo, e por isso os registros não respondem. Só um tempo sem isso diria."); return; }
            if (w.Falls - w.With >= 2 && (double)w.With / w.Falls <= w.Share) { w.State = "out"; w.Missing = Lang.T("Já caiu ") + (w.Falls - w.With) + Lang.T(" vezes sem isso, e com isso não cai mais que o normal."); return; }
            w.Missing = More(w, tried, .05);
        }
        /// How many more falls, all with it, would settle it.
        static string More(Weighed w, int tried, double enough) { for (int k = 1; k <= 12; k++) if (Diagnosis.AtLeast(w.With + k, w.Falls + k, w.Share) * tried <= enough) return k == 1 ? Lang.T("Falta pouco: mais uma queda com isso presente já seria difícil de ser acaso.") : Lang.T("Falta saber: só outras ") + k + Lang.T(" quedas, todas com isso presente, deixariam de parecer acaso."); return Lang.T("Os registros não vão bastar para responder. Só um teste sem isso."); }

        // ---- temperature, clock and power in the last minutes
        sealed class Window { public DateTime To; public double[] V; public bool Fall; }
        static readonly string[] Measures = { "placa_c", "placa_w", "placa_mhz", "placa_salto", "cpu_c", "cpu_w", "ram" };
        static double[] Read(List<Moment> l)
        {
            double[] v = new double[Measures.Length], sum = new double[7]; int[] n = new int[7]; double least = double.MaxValue, most = 0, free = double.MaxValue; foreach (Moment m in l) { double[] x = { m.GpuTemp, m.GpuWatts, m.GpuMhz, 0, m.CpuTemp, m.CpuWatts, 0 }; for (int i = 0; i < x.Length; i++) if (x[i] > 0) { sum[i] += x[i]; n[i]++; } if (m.GpuMhz > 0) { least = Math.Min(least, m.GpuMhz); most = Math.Max(most, m.GpuMhz); } if (m.FreeGb > 0) free = Math.Min(free, m.FreeGb); }
            for (int i = 0; i < v.Length; i++) v[i] = n[i] == 0 ? double.NaN : sum[i] / n[i]; v[3] = most > 0 ? most - least : double.NaN; v[6] = free == double.MaxValue ? double.NaN : -free; return v; // the less memory is left, the higher this one gets
        }
        static string Named(int i, double at) { string v = Math.Abs(at).ToString(i == 6 ? "0.0" : "0", Br); return i == 0 ? Lang.T("A placa a ") + v + Lang.T(" °C ou mais") : i == 1 ? Lang.T("A placa gastando ") + v + Lang.T(" W ou mais") : i == 2 ? Lang.T("O clock da placa em ") + v + Lang.T(" MHz ou mais") : i == 3 ? Lang.T("O clock da placa pulando ") + v + Lang.T(" MHz ou mais em 3 minutos") : i == 4 ? Lang.T("O processador a ") + v + Lang.T(" °C ou mais") : i == 5 ? Lang.T("O processador gastando ") + v + Lang.T(" W ou mais") : Lang.T("Menos de ") + v + Lang.T(" GB de memória livre"); }
        /// The three minutes before each fall beside all the other three minutes of play. High means the highest quarter of what this computer does without falling.
        static void Readings(Ground g, List<DateTime> falls, List<Weighed> to)
        {
            List<Window> l = new List<Window>(); foreach (Match_ r in g.Runs)
            {
                if (r.Moments.Count == 0) continue; DateTime end = r.From.AddSeconds(r.Moments[r.Moments.Count - 1].At); DateTime fell = falls.Find(delegate(DateTime t) { return t >= r.From && (t - end).TotalMinutes < 3; }); List<Moment> last = new List<Moment>(), now = new List<Moment>(); double from = 0; if (fell != default(DateTime)) { double at = (fell - r.From).TotalSeconds; last = r.Moments.FindAll(delegate(Moment m) { return m.At <= at + 5 && m.At > Math.Min(at, r.Moments[r.Moments.Count - 1].At) - Minutes * 60; }); if (last.Count > 0) l.Add(new Window { To = fell, V = Read(last), Fall = true }); }
                foreach (Moment m in r.Moments) { if (last.Contains(m)) continue; if (m.At - from >= Minutes * 60) { if (now.Count > 5) l.Add(new Window { To = r.From.AddSeconds(m.At), V = Read(now) }); now.Clear(); from = m.At; } now.Add(m); }
            }
            for (int i = 0; i < Measures.Length; i++)
            {
                List<double> calm = new List<double>(); List<Window> hit = new List<Window>(); foreach (Window w in l) if (!double.IsNaN(w.V[i])) { if (w.Fall) hit.Add(w); else calm.Add(w.V[i]); } if (hit.Count == 0 || calm.Count < Hours * 60 / Minutes) continue; calm.Sort(); double limit = calm[calm.Count * 3 / 4]; double step = i == 6 ? 10 : 1; limit = Math.Ceiling(limit * step) / step; if (limit <= calm[0]) limit = (Math.Floor(calm[0] * step) + 1) / step; /* nearly always the same: high is anything above that */ int over = calm.FindAll(delegate(double v) { return v >= limit; }).Count; if (over == 0) continue;
                Weighed x = new Weighed { Kind = Measures[i], Title = Named(i, limit), Playing = true, Falls = hit.Count, All = calm.Count * Minutes / 60.0, Share = (double)over / calm.Count, Clean = over * Minutes / 60.0 }; foreach (Window w in hit) if (w.V[i] >= limit) x.At.Add(w.To); x.With = x.At.Count; x.Alone = Diagnosis.AtLeast(x.With, x.Falls, x.Share); to.Add(x);
            }
        }
    }
}
