using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// Each thing the elevated side can order to the card, one by one. The tests put a pretend card in its place. Zero gives back what the card came with.
    interface IChip { int Shift(int mhz); int Limit(int mhz); int Memory(int mhz); int Watts(int share); int Warm(int degrees); int Blow(FanLine line); void Calm(); bool Holds(string plan); int Draw(string plan); int Undraw(); int Use(); void Close(); }

    sealed class RealChip : IChip
    {
        readonly Nvidia chip = new Nvidia(); readonly VoltCurve volts = new VoltCurve();
        public int Shift(int mhz) { return chip.Shifted(mhz); } public int Limit(int mhz) { return chip.Capped(mhz); } public int Memory(int mhz) { return chip.Memory(mhz); } public int Watts(int share) { return chip.Watts(share); } public int Warm(int degrees) { return chip.Warm(degrees); }
        public int Blow(FanLine line) { return chip.Blow(line); } public void Calm() { chip.Calm(); } public bool Holds(string plan) { return volts.Holds(VoltPlan.Parse(plan)); } public int Draw(string plan) { return volts.Write(VoltPlan.Parse(plan)); } public int Undraw() { return volts.Restore(); } public void Close() { chip.Close(); }
        public int Use() { Stats s = new Stats(); chip.Read(s); return s.GpuUse < 0 ? -1 : (int)s.GpuUse; }
    }

    /// Knows what is in force on the card and orders only what is different. A card with nothing of ours never gets an order, neither when the program opens nor when it closes: changing clocks in the middle of a game is the moment a tired driver falls.
    sealed class GpuHand
    {
        readonly IChip chip; readonly Action<string> say; readonly string mark; int shift, limit, memory, watts, warm, memoryBad, wattsBad, warmBad, turn; string plan = ""; FanLine line; bool blowing;
        public int Shift { get { return shift; } } public int Limit { get { return limit; } } public int Error, MoreError, WarmError, CurveError, FanError, FanNow; public bool Drawn { get { return plan != ""; } }
        public bool Any { get { return shift != 0 || limit != 0 || memory != 0 || watts != 0 || warm != 0 || plan != "" || blowing; } }
        /// say: each order, right before it goes. mark: where the clocks in force are written down, so that a helper that was killed does not leave them there for good. Nothing of before the last start of Windows counts, because the card forgets everything there.
        public GpuHand(IChip c, Action<string> told, string file)
        {
            chip = c; say = told ?? delegate { }; mark = file; if (mark == null) return; try { string[] p = File.Exists(mark) ? File.ReadAllText(mark).Split('|') : new string[0]; long boot; int s, l; if (p.Length == 3 && long.TryParse(p[0], out boot) && Math.Abs(boot - Handover.Booted) < 120 && int.TryParse(p[1], out s) && int.TryParse(p[2], out l)) { shift = GpuLimits.Offset(s); limit = GpuLimits.Cap(l); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        void Keep() { if (mark == null) return; try { if (shift == 0 && limit == 0) File.Delete(mark); else File.WriteAllText(mark, Handover.Booted + "|" + shift + "|" + limit); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// The ceiling goes first when it comes down and last when it goes away, so the shifted curve is never asked for more clock than was intended.
        int Tune(int s, int l)
        {
            int a = 0, b = 0; if (l > 0 && l != limit) { say("limite " + l); limit = l; Keep(); a = chip.Limit(l); } if (s != shift) { say("deslocamento " + s); if (s != 0) { shift = s; Keep(); } b = chip.Shift(s); if (b == 0) shift = s; Keep(); } if (l == 0 && limit != 0) { say("limite 0"); a = chip.Limit(0); if (a == 0) limit = 0; Keep(); } return a != 0 ? a : b;
        }
        int Memory_(int v) { if (v == memory) return memoryBad; say("memoria " + v); memoryBad = chip.Memory(v); if (v != 0 || memoryBad == 0) memory = v; return memoryBad; }
        int Watts_(int v) { if (v == watts) return wattsBad; say("energia " + v); wattsBad = chip.Watts(v); if (v != 0 || wattsBad == 0) watts = v; return wattsBad; }
        int Warm_(int v) { if (v == warm) return warmBad; say("calor " + v); warmBad = chip.Warm(v); if (v != 0 || warmBad == 0) warm = v; return warmBad; }
        bool Undraw() { say("curva 0"); if (chip.Undraw() != 0) return false; plan = ""; return true; }
        public void Set(int offset, int cap, string drawing, int mem, int share, int degrees)
        {
            if (drawing != "") offset = 0; if (plan != "" && plan != drawing) { Undraw(); plan = ""; } // one hand at a time on the curve: the drawn one replaces the shifted one
            Error = Tune(offset, cap); if (Error != 0) Tune(0, 0); int m = Memory_(mem), w = Watts_(share); MoreError = m != 0 ? m : w; WarmError = Warm_(degrees);
            if (drawing == "") CurveError = 0; else if (Error != 0) CurveError = Error; else if (plan == "" || !chip.Holds(drawing)) { say("curva"); CurveError = chip.Draw(drawing); plan = CurveError == 0 ? drawing : ""; } // last, because an order to the memory wipes the curve
        }
        public void Wind(FanLine f) { line = f; FanError = 0; if (f == null) Still(); }
        void Still() { if (blowing) say("ventoinhas 0"); blowing = false; FanNow = 0; chip.Calm(); }
        /// Once a second: the fans follow the temperature.
        public void Breathe() { if (line == null) return; if (!blowing) say("ventoinhas"); blowing = true; int now = chip.Blow(line); if (now >= 0) { FanNow = now; return; } line = null; Still(); FanError = -now; }
        /// Gives back one thing. What the card refused stays for the next turn, and the others do not wait for it.
        public void Ease()
        {
            for (int i = 0; i < 7; i++) switch (turn++ % 7)
            {
                case 0: if (memory == 0) continue; Memory_(0); return; case 1: if (plan == "") continue; Undraw(); return; case 2: if (shift == 0) continue; Tune(0, limit); return; case 3: if (limit == 0) continue; Tune(shift, 0); return;
                case 4: if (watts == 0) continue; Watts_(0); return; case 5: if (warm == 0) continue; Warm_(0); return; case 6: if (!blowing) continue; line = null; Still(); return;
            }
        }
        public void Free() { turn = 0; for (int i = 0; i < 7 && Any; i++) Ease(); }
    }

    /// The program left with a game open and something of ours on the card. When it may be given back: with the game closed, and only then with the card resting for a while. A menu or a loading screen is also a card at rest, and the match goes on after it. However long that takes: an order in the middle of a match is what makes the driver fall.
    sealed class Parting
    {
        internal const int Rest = 10, Light = 40; const double Between = 2; const int Tries = 30; double calm = -1, last = Between; int gone;
        /// What the card, resting, refused this many times is not asked for again and again.
        public bool Over { get { return calm >= Rest && gone >= Tries; } }
        /// For how long it has been resting, -1 when it is not. The first quiet look counts from there: what happened since the look before, perhaps with the computer asleep, nobody saw.
        internal static double Calm(double use, double calm, double passed) { return use < 0 || use >= Light ? -1 : calm < 0 ? 0 : calm + passed; }
        /// use: how busy the card is, percent, -1 when nobody knows. True: one more thing may go back now.
        public bool Now(int use, double passed) { last += passed; calm = Calm(use, calm, passed); if (calm < Rest || last < Between) return false; last = 0; gone++; return true; }
    }

    /// The game of another user of Windows cannot be seen from here: for that one, and only for that one, the rest of the card alone has to do, whoever asked to leave.
    /// The turn of the elevated side, apart from the card and from the clock so that it can be tried without any of them.
    static class GpuServe
    {
        internal static void Run(GpuLink link, GpuHand hand, IChip chip, Func<int, bool> open, Func<bool> crowd, Action listen, Func<double> clock, Action<int> sleep)
        {
            int done = link[GpuLink.Order] - 1; double last = clock(), breath = last; string shape = ""; Parting away = null; bool gave = false;
            while (true)
            {
                double now = clock(), passed = now - last; last = now; int leave = link[GpuLink.Leave]; if (leave == 1 && (!hand.Any || !crowd())) return;
                if (leave != 0 || link.Age(GpuLink.HostBeat) >= 12000)
                {
                    if (!hand.Any) return; if (open(link[GpuLink.Game])) away = null; else { if (away == null) away = new Parting(); int use = chip.Use(); if (use < 0 && !crowd()) use = 0; /* nobody knows, and no game is left */ if (away.Now(use, passed)) { gave = true; hand.Ease(); Tell(link, hand); if (!hand.Any) return; } if (away.Over) return; }
                }
                else
                {
                    if (away != null) { away = null; if (gave) { gave = false; shape = ""; done = link[GpuLink.Order] - 1; } } /* the program opened again: what is still there stays */ int order = link[GpuLink.Order];
                    if (order != done)
                    {
                        hand.Set(GpuLimits.Offset(link[GpuLink.WantOffset]), GpuLimits.Cap(link[GpuLink.WantCap]), VoltPlan.Clean(link.Text(GpuLink.CurveCount, GpuLink.CurveAt, VoltPlan.Most)), GpuLimits.Memory(link[GpuLink.WantMemory]), GpuLimits.Watts(link[GpuLink.WantWatts]), GpuLimits.Warm(link[GpuLink.WantWarm]));
                        string wind = FanLine.Parse(link.Text(GpuLink.FanCount, GpuLink.FansAt, FanLine.Most)).Text; if (wind != shape) { shape = wind; hand.Wind(wind == "" ? null : FanLine.Parse(wind)); } Tell(link, hand); link[GpuLink.Done] = done = order;
                    }
                    listen();
                }
                if (now - breath >= 1) { breath = now; hand.Breathe(); link[GpuLink.FanNow] = hand.FanNow; link[GpuLink.FanError] = hand.FanError; } link.Beat(GpuLink.HelperBeat); sleep(200);
            }
        }
        static void Tell(GpuLink link, GpuHand h) { link[GpuLink.Error] = h.Error; link[GpuLink.MoreError] = h.MoreError; link[GpuLink.WarmError] = h.WarmError; link[GpuLink.CurveError] = h.CurveError; link[GpuLink.CurveOn] = h.Drawn ? 1 : 0; link[GpuLink.FanError] = h.FanError; link[GpuLink.FanNow] = h.FanNow; link[GpuLink.Offset] = h.Shift; link[GpuLink.Cap] = h.Limit; }
    }

    /// The side that asks can leave with a game open without taking everything away at once.
    interface IPart { void Part(); /* one sign of life, while the game that was already open is not in front yet */ void Stay(); /* the elevated side is of before and leaves the moment nobody answers it */ void Hold(); /* only a sign of life: what is in force stays, and nothing is ordered */ bool Hasty { get; } }

    /// What stays in force when the program closes with a game open: who the game is, and what has to go back when it ends. The next time the program opens it goes on from here; if it does not open, a small part of it waits for the game and gives everything back.
    public sealed class Handover
    {
        internal const string Name = "jogo-aberto.json"; internal const string Bell = "BoxBox.After"; public int Pid { get; set; } public string Exe { get; set; } public string Key { get; set; } public string Title { get; set; } public string Part { get; set; } public long Boot { get; set; }
        public int Mode { get; set; } public int Sent { get; set; } public bool Fans { get; set; } public string Brand { get; set; } public string Card { get; set; } public bool Beat { get; set; } public bool Rest { get; set; } /* another user was on the computer: a card that is not resting may be with their game */ internal bool Kept; double calm = -1; // Mode: the one of before the game, -1 none; Sent: the one in force; Brand and Card: whose card, and the choices on it; Beat: the elevated side is of before, and only stays while somebody answers it
        public Handover() { Mode = Sent = -1; }
        /// Somebody has to wait for the game to end.
        internal bool Owes { get { return Mode >= 0 || Fans || Card != null || Beat; } }
        internal static long Booted { get { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - Ticks() / 1000; } } [System.Runtime.InteropServices.DllImport("kernel32", EntryPoint = "GetTickCount64")] static extern long Ticks();
        internal static Func<int, string> PathOf = ThrottleStop.PathOf;
        internal bool Playing { get { if (Pid <= 0 || Math.Abs(Boot - Booted) > 120) return false; string p = PathOf(Pid); return p != null && string.Equals(p, Exe, StringComparison.OrdinalIgnoreCase); } }
        internal static Handover Read(string folder) { string f = Path.Combine(folder, Name); try { return File.Exists(f) ? Store.Js().Deserialize<Handover>(File.ReadAllText(f)) : null; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        /// False: it is not on the disk, and only who has it in hand can give it back.
        internal bool Keep(string folder) { return Kept = Store.Write(Path.Combine(folder, Name), Store.Js().Serialize(this)); }
        /// The same, for the part that waits: it does not depend on the disk having taken it.
        internal string Pack() { return Convert.ToBase64String(Encoding.UTF8.GetBytes(Store.Js().Serialize(this))); }
        internal static Handover Unpack(string s) { try { return Store.Js().Deserialize<Handover>(Encoding.UTF8.GetString(Convert.FromBase64String(s))); } catch (FormatException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        internal static void Gone(string folder) { try { File.Delete(Path.Combine(folder, Name)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// The game ended: the notebook and a card of AMD or Intel go back to how they were.
        internal void Back(IPower power, string folder) { Board(power); Chip_(folder); Gone(folder); }
        internal void Board(IPower power) { if (Mode >= 0 && Mode != Sent) power.SetMode(Mode); if (Fans) power.SetFans(false); Mode = -1; Fans = false; }
        void Chip_(string folder) { if (Card != null) using (CardKeeper k = new CardKeeper(Path.Combine(folder, "placa-original.json"), Brand, CardKeeper.For)) k.Restore(); Card = null; }
        /// One look of the part that waits. The card goes back with the game closed and after resting from then on; the mode and the fans, when this user has the screen. let: tells an elevated side of before that it may leave. True: nothing is owed any more.
        internal bool Turn(IPower power, string folder, bool here, Func<double> use, double passed, Action let)
        {
            if (Playing) { calm = -1; return false; } bool more = false; if (Card != null || Beat) { double u = use(); if (u < 0 && !Presence_.Crowd()) u = 0; calm = Parting.Calm(u, calm, passed); if (calm >= Parting.Rest) { let(); Beat = false; Chip_(folder); more = true; } }
            if ((Mode >= 0 || Fans) && here) { Board(power); more = true; } if (!Owes) { Gone(folder); return true; } if (more && Kept && File.Exists(Path.Combine(folder, Name))) Keep(folder); /* the program that opened again may have taken it over */ return false;
        }

        /// Whether a game is open now, for whoever is about to close, open or change the program. The one near the clock knows it best; without it, what it left written and the program in front answer.
        internal static Func<string, bool> Game = Game_;
        static bool Game_(string home)
        {
            Mutex m; if (Mutex.TryOpenExisting("BoxBox.Host", out m)) try { m.Dispose(); using (Link l = new Link("BoxBox", false)) if (l.Stats.Game != null) return true; } /* a window left open still holds what the one that closed was saying */ catch (FileNotFoundException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } Handover h = Read(home); if (h != null && (h.Playing || h.Rest && Waits)) return true;
            bool full; int id = Front.Program(out full); string p = id == 0 ? null : ThrottleStop.PathOf(id); if (p == null) return false; Config c; try { c = Config.Load(Path.Combine(home, "boxbox.json")); } catch (Exception) { c = new Config(); c.Repair(); } return Library.Identify(p, c.Games, c.Refused) != null;
        }
        static bool Waits { get { Mutex m; try { if (!Mutex.TryOpenExisting("BoxBox.After.One", out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return true; } } } // the card is still with somebody's game
        internal static string Busy { get { return Lang.T("Há um jogo aberto. Tente de novo quando ele fechar."); } }
        /// Before the version of before comes back by itself: that also waits for the game. ms: how long between two looks.
        internal static void Hold(string home, int ms) { while (Game(home)) Thread.Sleep(ms); }

        static bool Hosted { get { Mutex m; if (!Mutex.TryOpenExisting("BoxBox.Host", out m)) return false; m.Dispose(); return true; } }
        /// Runs apart, after the program closed with a game open. was: the one that is leaving.
        internal static int Wait(string folder, int was, string packed)
        {
            bool first; using (Mutex one = new Mutex(true, "BoxBox.After.One", out first)) using (EventWaitHandle bell = new EventWaitHandle(false, EventResetMode.AutoReset, Bell))
            {
                Handover h = Read(folder); if (!first) return 0; if (h != null) h.Kept = true; else h = packed == null ? null : Unpack(packed); if (h == null) return 0; GpuLink link = null; if (h.Beat) try { link = new GpuLink(Setup.Old ? Before.Gpu : GpuControl.Channel, false); } catch (FileNotFoundException) { } Stopwatch t = Stopwatch.StartNew(); int over = 0; double last = 0; Nvidia chip = new Nvidia(); Adapter other = new Adapter(); Firmware power = new Firmware(); Func<double> use = delegate { Stats s = new Stats(); chip.Read(s); if (chip.Missing) other.Read(s); return s.GpuUse; }; Action let = delegate { if (link != null) link[GpuLink.Leave] = 1; }; try
                {
                    while (true) // for as long as it takes: this is small, and leaving earlier would be an order in the middle of a match
                    {
                        if (link != null && h.Beat && link[GpuLink.Leave] == 0) link.Beat(GpuLink.HostBeat); bool rung = bell.WaitOne(1000), host = Hosted; double now = t.Elapsed.TotalSeconds, passed = now - last; last = now; if (!h.Kept && !host) h.Keep(folder); /* the disk may take it now */
                        if (h.Turn(power, folder, Presence_.Here(), use, passed, let)) return 0; if (rung && !h.Playing && !h.Beat && h.Card == null && h.Kept) return 0; /* only the notebook is owed, and it is written down */ if (t.Elapsed.TotalSeconds < 20 && ThrottleStop.PathOf(was) != null) continue; if (!host) over = 0; else if (++over >= 10 && h.Kept) return 0; // the program opened again, and looks after it from here
                    }
                }
                finally { if (link != null) link.Dispose(); chip.Close(); other.Dispose(); }
            }
        }
    }

    /// What this program itself did a moment before something fell. It is written down before it is done, so that it is still there when the computer goes down with it.
    public static class Deeds
    {
        internal const string Name = "placa.txt"; const int Window = 30, Most = 200000; internal static string Card = Path.Combine(Setup.New, Name); static readonly object gate = new object();
        /// The elevated side writes only beside itself, where ordinary programs can read and not change.
        internal static void Ordered(string what)
        {
            lock (gate) try { if (File.Exists(Card) && new FileInfo(Card).Length > Most) { string[] l = File.ReadAllLines(Card); File.WriteAllLines(Card, new List<string>(l).GetRange(l.Length / 2, l.Length - l.Length / 2).ToArray()); } byte[] b = Encoding.UTF8.GetBytes(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\tfez\t" + what + "\r\n"); using (FileStream f = new FileStream(Card, FileMode.Append, FileAccess.Write, FileShare.ReadWrite, 4096, FileOptions.WriteThrough)) f.Write(b, 0, b.Length); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static List<string> Orders() { List<string> l = new List<string>(); try { if (File.Exists(Card)) using (FileStream f = new FileStream(Card, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(f, Encoding.UTF8)) for (string s; (s = r.ReadLine()) != null; ) if (s.Length > 20 && s[19] == '\t') l.Add(s); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l; }
        static string Say(string kind, string v)
        {
            if (kind == "inicio") return Lang.T("abriu"); if (kind == "fim") return v == "normal" ? Lang.T("fechou") : null; if (kind != "fez") return null; string[] p = v.Split(' '); string n = p.Length > 1 ? p[1] : ""; bool off = n == "0"; switch (p[0])
            {
                case "limite": return off ? Lang.T("tirou o limite de clock da placa") : Lang.T("limitou o clock da placa em ") + n + " MHz"; case "deslocamento": return off ? Lang.T("tirou o ajuste de clock da placa") : Lang.T("aplicou o ajuste de clock da placa de +") + n + " MHz"; case "memoria": return off ? Lang.T("devolveu o clock da memória da placa") : Lang.T("subiu a memória da placa em ") + n + " MHz"; case "energia": return off ? Lang.T("devolveu o limite de energia da placa") : Lang.T("limitou a energia da placa em ") + n + "%";
                case "calor": return off ? Lang.T("devolveu o limite de temperatura da placa") : Lang.T("limitou a temperatura da placa em ") + n + " °C"; case "curva": return off ? Lang.T("devolveu a curva de voltagem da placa") : Lang.T("aplicou a curva de voltagem da placa"); case "ventoinhas": return off ? Lang.T("devolveu as ventoinhas à placa") : Lang.T("assumiu as ventoinhas da placa"); case "cooler": return off ? Lang.T("devolveu as ventoinhas ao automático") : Lang.T("pôs as ventoinhas no máximo"); case "modo": return Lang.T("trocou o modo de energia do notebook"); case "ajustes": return off ? Lang.T("devolveu os ajustes da placa") : Lang.T("aplicou os ajustes da placa"); default: return null;
            }
        }
        /// What was done in the half minute before, in words that do not accuse. "" when there was nothing.
        internal static string Near(string folder, DateTime at, bool ended)
        {
            double after = 1; DateTime back = DateTime.MaxValue; List<string> all = Trail.Read(folder); if (ended) { int cut = all.FindLastIndex(delegate(string s) { return s.EndsWith("\tfim\tcorte") && Trail.At(s) <= at; }); if (cut < 0 || cut + 1 < all.Count && (at - Trail.At(all[cut + 1])).TotalMinutes > 10) return ""; at = Trail.At(all[cut]); after = 65; if (cut + 1 < all.Count) back = Trail.At(all[cut + 1]); } /* the computer went down with it: Windows only writes it after the restart, and the last sign of life is up to a minute older than the fall */ all.AddRange(Orders()); List<KeyValuePair<DateTime, string>> l = new List<KeyValuePair<DateTime, string>>();
            foreach (string s in all) { DateTime t = Trail.At(s); double before = (at - t).TotalSeconds; if (t == DateTime.MinValue || before < -after || before > Window || t >= back) continue; string[] p = s.Substring(20).Split('\t'); string w = p.Length < 2 ? null : Say(p[0], p[1]); if (w != null) l.Add(new KeyValuePair<DateTime, string>(t, w + Lang.T(" às ") + t.ToString("HH:mm:ss", CultureInfo.InvariantCulture))); }
            if (l.Count == 0) return ""; List<string> said = new List<string>(); for (int i = 0; i < l.Count; i++) l[i] = new KeyValuePair<DateTime, string>(l[i].Key.AddTicks(i), l[i].Value); l.Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return a.Key.CompareTo(b.Key); }); foreach (KeyValuePair<DateTime, string> x in l) if (said.Count < 8) said.Add(x.Value); return (ended ? Lang.T("Logo antes de tudo parar, o Box Box ") : Lang.T("Nos 30 segundos antes, o Box Box ")) + string.Join(", ", said.ToArray()) + Lang.T(". Ter sido perto não prova que foi a causa.");
        }
    }
}
