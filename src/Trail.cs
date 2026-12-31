using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// What was going on, written line by line as it changes, so that it is still there after everything stops at once.
    /// Windows says what fell. This says what was on when it fell and, just as important, for how long it was on without falling.
    public static class Trail
    {
        internal const string File_ = "rastro.txt", Alive = "vivo.txt"; const int Most = 400000; static readonly object gate = new object(); static readonly Dictionary<string, string> said = new Dictionary<string, string>(); static DateTime beat; static string home; static DateTime? closed; /* when it was closed the right way: by the person, or by Windows turning off */
        internal static string Home { get { return home; } set { lock (gate) { if (home != value) { said.Clear(); beat = DateTime.MinValue; closed = null; } home = value; } } }
        static void Line(string file, string s, bool whole)
        {
            for (int i = 0; i < 5; i++) try { byte[] b = Encoding.UTF8.GetBytes(s + "\r\n"); using (FileStream f = new FileStream(Path.Combine(home, file), whole ? FileMode.Create : FileMode.Append, FileAccess.Write, FileShare.ReadWrite, 4096, FileOptions.WriteThrough)) f.Write(b, 0, b.Length); return; } catch (IOException) { Thread.Sleep(15); } catch (UnauthorizedAccessException) { return; }
        }
        static string Now(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
        /// The program near the clock opened. If the last time has no end, it ended at the last sign of life.
        public static void Begin(DateTime now)
        {
            lock (gate)
            {
                if (home == null) return; List<string> l = Read(home); int open = l.FindLastIndex(delegate(string s) { return s.Contains("\tinicio\t"); }), shut = l.FindLastIndex(delegate(string s) { return s.Contains("\tfim\t"); }); if (open > shut) { DateTime last = Last(home), line = At(l[l.Count - 1]); Line(File_, Now(last > line && last <= now ? last : line) + "\tfim\tcorte", false); }
                try { string p = Path.Combine(home, File_); if (File.Exists(p) && new FileInfo(p).Length > Most) { l = Read(home); int from = l.FindIndex(l.Count / 2, delegate(string s) { return s.Contains("\tinicio\t"); }); if (from > 0) Store.Write(p, string.Join("\r\n", l.GetRange(from, l.Count - from).ToArray()) + "\r\n"); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
                closed = null; said.Clear(); Line(File_, Now(now) + "\tinicio\t", false); beat = DateTime.MinValue; Beat(now);
            }
        }
        /// A sign of life once a minute, or each so many seconds when nobody is here (Repose.Alive).
        public static void Beat(DateTime now, int each = 60) { lock (gate) { if (closed != null) { if (home != null && (now - closed.Value).TotalSeconds > 120) Begin(now); return; } /* it was going to turn off, and somebody cancelled */ if (home == null || (now - beat).TotalSeconds < each && now >= beat) return; beat = now; Line(Alive, Now(now), true); } }
        public static void End(DateTime now) { lock (gate) { if (home == null || closed != null) return; closed = now; Line(File_, Now(now) + "\tfim\tnormal", false); } }
        /// kind: ia, jogo, leitura, energia. An empty value is "off".
        public static void Set(string kind, string value) { lock (gate) { string was; value = (value ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '); if (home == null || closed != null || (said.TryGetValue(kind, out was) ? was : "") == value) return; said[kind] = value; Line(File_, Now(DateTime.Now) + "\t" + kind + "\t" + value, false); } }
        /// An order of this program to the computer, also while it closes. It is not something that stays on.
        internal static void Did(string what) { lock (gate) if (home != null) Line(File_, Now(DateTime.Now) + "\tfez\t" + what, false); }
        public static List<string> Read(string folder)
        {
            List<string> l = new List<string>(); string p = Path.Combine(folder, File_); if (File.Exists(p)) try { using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(f, Encoding.UTF8)) for (string s; (s = r.ReadLine()) != null; ) if (s.Length > 20 && s[19] == '\t' && At(s) != DateTime.MinValue) l.Add(s); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        internal static DateTime At(string s) { DateTime t; return s != null && s.Length >= 19 && DateTime.TryParseExact(s.Substring(0, 19), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTime.MinValue; }
        public static DateTime Last(string folder) { try { string p = Path.Combine(folder, Alive); return File.Exists(p) ? At(File.ReadAllText(p)) : DateTime.MinValue; } catch (IOException) { return DateTime.MinValue; } catch (UnauthorizedAccessException) { return DateTime.MinValue; } }
    }

    /// Something that was on when the graphics chip fell more often than chance would put it there.
    public sealed class Suspect
    {
        public string Kind, Value, Label; public int With, Falls; public double Share, Hours, Chance, All, Alone /* the chance without counting how many things were tried */, Clean /* hours it was on with no fall in the hour that followed */; public List<DateTime> At = new List<DateTime>(); const int After = 90; // seconds: what was just switched off still counts
        public bool Strong { get { return With >= 2 && Chance <= .01; } } public bool Likely { get { return With >= 2 && Chance <= .05; } }
        sealed class Span { public string Kind, Value; public DateTime From, To; } sealed class Turn { public DateTime From, To; public bool Cut; public List<Span> On = new List<Span>(); }
        static List<Turn> Turns(List<string> lines, DateTime last)
        {
            List<Turn> l = new List<Turn>(); Turn now = null; Dictionary<string, Span> on = new Dictionary<string, Span>(); Action<DateTime> close = delegate(DateTime t) { foreach (Span s in on.Values) { s.To = t; now.On.Add(s); } on.Clear(); now.To = t; l.Add(now); now = null; };
            foreach (string s in lines)
            {
                DateTime t = Trail.At(s); string[] p = s.Substring(20).Split('\t'); if (p.Length < 2 || p[0] == "fez") continue; if (p[0] == "inicio") { if (now != null) close(t); now = new Turn { From = t }; continue; } if (now == null) continue; if (t < now.From) continue; if (p[0] == "fim") { now.Cut = p[1] == "corte"; close(t); continue; }
                Span was; if (on.TryGetValue(p[0], out was)) { was.To = t; now.On.Add(was); on.Remove(p[0]); } if (p[1] != "") on[p[0]] = new Span { Kind = p[0], Value = p[1], From = t };
            }
            if (now != null) close(last > now.From ? last : now.From); return l;
        }
        /// Everything the trail saw and for how long, by "kind tab value". The empty name is the time the trail itself was being written.
        internal static Dictionary<string, List<Slot>> Everything(List<string> lines, DateTime last)
        {
            Dictionary<string, List<Slot>> r = new Dictionary<string, List<Slot>>(); r[""] = new List<Slot>(); foreach (Turn t in Turns(lines, last)) { r[""].Add(new Slot(t.From, t.To)); foreach (Span s in t.On) { string n = s.Kind + "\t" + s.Value; List<Slot> l; if (!r.TryGetValue(n, out l)) r[n] = l = new List<Slot>(); l.Add(new Slot(s.From, s.To)); } } return r;
        }
        /// The falls of the graphics chip with the AI working on it, since a day. One is enough to be careful, and blaming anybody still asks for much more.
        internal static List<DateTime> Hit(List<string> lines, DateTime last, List<Failure> failures, DateTime since)
        {
            List<DateTime> l = new List<DateTime>(); List<Turn> turns = Turns(lines, last); foreach (Failure f in failures)
            {
                if (!f.Graphics || f.When < since) continue; Turn t = f.Kind == "driver" ? turns.Find(delegate(Turn x) { return x.From <= f.When && x.To >= f.When; }) : turns.FindLast(delegate(Turn x) { return x.To <= f.When; }); if (t == null || f.Kind == "blue" && !t.Cut) continue; DateTime at = f.Kind == "driver" ? f.When : t.To;
                if (at >= since && !l.Contains(at) && t.On.Exists(delegate(Span s) { return s.Kind == "ia" && s.Value.StartsWith("placa") && s.From <= at && s.To.AddSeconds(After) >= at; })) l.Add(at);
            }
            return l;
        }
        static readonly string[] Watched = { "acordou", "cpuquente", "placaquente", "memoria", "video", "freio", "modo" }, Playing = { "cpuquente", "placaquente", "memoria", "video", "freio", "qual" };
        /// Seconds of a sign that were inside a game.
        static double Shared(Span s, List<Span> l) { double t = 0; foreach (Span g in l) if (g.Kind == "jogo") { DateTime a = s.From > g.From ? s.From : g.From, b = s.To < g.To ? s.To : g.To; if (b > a) t += (b - a).TotalSeconds; } return t; }
        /// Every thing that was ever on, compared with the time it stayed on. Nothing is said before there are three hours and two falls.
        public static List<Suspect> Find(List<string> lines, DateTime last, List<Failure> failures, string group = "placa")
        {
            List<Suspect> found = new List<Suspect>(); List<Turn> turns = Turns(lines, last); double all = 0; foreach (Turn t in turns) all += (t.To - t.From).TotalSeconds; List<KeyValuePair<Turn, DateTime>> falls = new List<KeyValuePair<Turn, DateTime>>(); foreach (Failure f in failures)
            {
                if (Cross.Of(f) != group) continue; bool ended = f.Kind == "blue" || f.Kind == "black"; /* the computer went down with it: what counts is the end of that time */ Turn t = !ended ? turns.Find(delegate(Turn x) { return x.From <= f.When && x.To >= f.When; }) : turns.FindLast(delegate(Turn x) { return x.To <= f.When; }); if (t == null || ended && !t.Cut) continue; DateTime at = !ended ? f.When : t.To;
                if (!falls.Exists(delegate(KeyValuePair<Turn, DateTime> x) { return Math.Abs((x.Value - at).TotalHours) < 2; /* one bad night would prove anything */ })) falls.Add(new KeyValuePair<Turn, DateTime>(t, at));
            }
            if (falls.Count < 2 || all < 3 * 3600) return found; foreach (Turn t in turns) foreach (Span s in t.On.FindAll(delegate(Span x) { return x.Kind == "jogo"; })) t.On.Add(new Span { Kind = "qual", Value = s.Value, From = s.From, To = s.To });
            Func<Span, string> name = delegate(Span s) { return s.Kind + "\t" + (s.Kind == "jogo" ? "" : s.Value); }; List<string> names = new List<string>(); foreach (Turn t in turns) foreach (Span s in t.On) if (s.Kind != "vigia" && s.Kind != "janela" && !s.Kind.StartsWith("usb:") /* those are weighed in Weigh, with their own count of tries */ && !names.Contains(name(s))) names.Add(name(s));
            List<Turn> every = turns; List<KeyValuePair<Turn, DateTime>> total = falls; foreach (string n in names)
            {
                string kind = n.Substring(0, n.IndexOf('\t')); bool late = Array.IndexOf(Watched, kind) >= 0, inside = Array.IndexOf(Playing, kind) >= 0; // what older versions did not write down cannot be compared with their time, and heat in a game is compared with other games, not with an idle computer
                turns = late ? every.FindAll(delegate(Turn t) { return t.On.Exists(delegate(Span s) { return s.Kind == "vigia"; }); }) : every; falls = total.FindAll(delegate(KeyValuePair<Turn, DateTime> f) { return turns.Contains(f.Key) && (!inside || f.Key.On.Exists(delegate(Span s) { return s.Kind == "jogo" && s.From <= f.Value && s.To.AddSeconds(After) >= f.Value; })); });
                all = 0; foreach (Turn t in turns) if (!inside) all += (t.To - t.From).TotalSeconds; else foreach (Span s in t.On) if (s.Kind == "jogo") all += (s.To - s.From).TotalSeconds; if (falls.Count < 2 || all < 3 * 3600) continue;
                double on = 0; int with = 0; foreach (Turn t in turns) { DateTime until = DateTime.MinValue; List<Span> l = t.On.FindAll(delegate(Span s) { return name(s) == n; }); l.Sort(delegate(Span a, Span b) { return a.From.CompareTo(b.From); }); foreach (Span s in l) { if (inside && kind != "qual") { on += Shared(s, t.On); continue; } DateTime a = s.From > until ? s.From : until, b = s.To.AddSeconds(After) < t.To ? s.To.AddSeconds(After) : t.To; if (b > a) on += (b - a).TotalSeconds; if (b > until) until = b; } }
                List<DateTime> hits = new List<DateTime>(); double close = 0; foreach (KeyValuePair<Turn, DateTime> f in falls) if (f.Key.On.Exists(delegate(Span s) { return name(s) == n && s.From <= f.Value && s.To.AddSeconds(After) >= f.Value; })) { with++; hits.Add(f.Value); close += Slots.Between(f.Key.On.FindAll(delegate(Span s) { return name(s) == n; }).ConvertAll(delegate(Span s) { return new Slot(s.From, s.To); }), f.Value.AddHours(-1), f.Value); }
                string[] p = n.Split('\t'); Suspect x = new Suspect(); x.Kind = p[0]; x.Value = p[1]; x.With = with; x.Falls = falls.Count; x.Share = Math.Min(1, on / all); x.Hours = on / 3600; x.All = all / 3600; x.At = hits; x.Clean = Math.Max(0, x.Hours - close); x.Alone = Diagnosis.AtLeast(with, falls.Count, x.Share); x.Chance = Math.Min(1, x.Alone * names.Count); /* many things were tried, and one of them always looks guilty */ found.Add(x);
            }
            found.Sort(delegate(Suspect a, Suspect b) { return a.Chance.CompareTo(b.Chance); }); return found;
        }
        string Sign()
        {
            switch (Kind)
            {
                case "acordou": return Lang.T("Os 10 minutos depois de acordar da suspensão"); case "cpuquente": return Lang.T("O processador no limite de calor"); case "placaquente": return Lang.T("A placa acima do limite de calor"); case "memoria": return Lang.T("A memória do computador quase cheia"); case "video": return Lang.T("A memória da placa quase cheia"); case "freio": return Lang.T("O freio de calor do processador ligado"); case "qual": return Lang.T("Jogar ") + (Label ?? Value);
                case "modo": string[] m = { Lang.T("Modo Silencioso"), Lang.T("Modo Economia"), Lang.T("Modo Desempenho"), Lang.T("Modo Entretenimento") }; int i; return int.TryParse(Value, out i) && i >= 0 && i < m.Length ? m[i] : Lang.T("O modo de energia ") + Value;
            } return null;
        }
        internal bool InPlay { get { return Array.IndexOf(Playing, Kind) >= 0; } }
        public string Title { get { string sign = Sign(); return sign != null ? sign : Kind == "ia" ? Value == "processador" ? Lang.T("A IA local no processador") : Lang.T("A IA local rodando na placa de vídeo") : Kind == "jogo" ? Lang.T("Estar com um jogo aberto") : Kind == "leitura" ? Lang.T("O Box Box lendo a placa de vídeo") : Value == "bateria" ? Suited.Fed(Suited.Here.Portable, 0) : Lang.T("Estar na tomada"); } }
        public string Text { get { System.Globalization.CultureInfo br = Lang.Culture; return Lang.T("Estava ligado, ou tinha acabado de desligar, em ") + With + Lang.T(" de ") + Falls + Lang.T(" quedas que consegui acompanhar, e só em ") + Share.ToString(Share < .1 ? "0.0%" : "0%", br) + (Array.IndexOf(Playing, Kind) >= 0 ? Lang.T(" do tempo de jogo. ") : Lang.T(" do tempo. ")) + (Strong ? Lang.T("Por acaso isso quase não acontece: menos de 1 chance em ") + Math.Floor(1 / Math.Max(Chance, 1e-6)).ToString("N0", br) + "." : Lang.T("Ainda pode ser coincidência.")); } }
    }
}
