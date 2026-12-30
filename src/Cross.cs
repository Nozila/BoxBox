using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// Notes in the trail what is unusual about the computer at each moment, so that a fall can be compared with it later. It has patience on both sides: a reading that swings around a limit does not fill the file.
    sealed class Signs
    {
        sealed class Latch { public double Up, Down; public bool Lit; }
        readonly Dictionary<string, Latch> all = new Dictionary<string, Latch>(); DateTime seen; double woke; internal Action<string, string> Set = Trail.Set;
        void Mark(string kind, bool now, double passed) { Latch l; if (!all.TryGetValue(kind, out l)) all[kind] = l = new Latch(); if (now) { l.Up += passed; l.Down = 0; } else { l.Down += passed; l.Up = 0; } if (!l.Lit && l.Up >= 8) l.Lit = true; else if (l.Lit && l.Down >= 30) l.Lit = false; Set(kind, l.Lit ? "sim" : ""); }
        string seenAt; double ahead;
        /// The program in front, once it has been there for a minute. Games have their own line.
        public void Front(string exe, double passed) { exe = exe ?? ""; if (exe != seenAt) { seenAt = exe; ahead = 0; } ahead += passed; if (ahead >= 60) Set("janela", exe); }
        /// s: null when nobody is reading the sensors, because there is nothing going on.
        public void See(Stats s, double passed, DateTime now)
        {
            Set("vigia", "3"); if (seen != DateTime.MinValue && (now - seen).TotalSeconds > 120) woke = 600; else woke = Math.Max(0, woke - passed); seen = now; Set("acordou", woke > 0 ? "sim" : "");
            Mark("cpuquente", s != null && s.CpuTemp > 0 && s.CpuHot, passed); Mark("placaquente", s != null && s.GpuTemp > 0 && s.GpuTemp >= Usage.Limit, passed); Mark("memoria", s != null && s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory, passed); Mark("video", s != null && s.VideoTotal > 0 && s.VideoUsed >= s.VideoTotal * .95, passed); Mark("freio", s != null && s.ClockLimit > 0, passed); if (s != null && s.Mode >= 0) Set("modo", s.Mode.ToString());
        }
    }

    /// Puts every kind of fall beside everything that changed or was on in this computer. It only accuses what chance would hardly explain, and the more things it looks at, the more it asks for.
    static class Cross
    {
        /// placa: the graphics chip; sistema: any other blue screen, the ones without warning and hardware errors; jogo: a game that closed by itself; disco: a disk that left.
        internal static string Of(Failure f) { return f.Unsure ? "" : f.Graphics ? "placa" : f.Kind == "game" ? "jogo" : f.Kind == "disk" ? "disco" : "sistema"; }
        internal static string Many(string group) { return group == "jogo" ? Lang.T("Jogos que fecham sozinhos: ") : group == "disco" ? Lang.T("Disco que some: ") : group == "sistema" ? Lang.T("Quedas do sistema: ") : Lang.T("Quedas da placa: "); }
        static string Low(string s) { return s.Length < 2 || char.IsUpper(s[1]) ? s : char.ToLower(s[0]) + s.Substring(1); }
        /// What was on in the falls of the same kind as the last one, for the notice about it.
        public static List<Suspect> Latest(string folder, List<Failure> falls, DateTime now)
        {
            Failure f = null; foreach (Failure x in falls) if (!x.Unsure && x.When <= now && (now - x.When).TotalHours < 12 && (f == null || x.When > f.When)) f = x; List<Suspect> l = Suspect.Find(Trail.Read(folder), Trail.Last(folder), falls, f == null ? "placa" : Of(f)); Name(l, Shelf.Read(Path.Combine(folder, "jogos.json"))); return l;
        }
        /// The trail knows a game by its file; people know it by its name.
        internal static void Name(List<Suspect> l, Dictionary<string, GameInfo> games) { foreach (Suspect s in l) if (s.Kind == "qual") { s.Label = Path.GetFileNameWithoutExtension(s.Value); if (games != null) foreach (GameInfo g in games.Values) if (g != null && !string.IsNullOrEmpty(g.Path) && !string.IsNullOrEmpty(g.Name) && Path.GetFileName(g.Path).Equals(s.Value, StringComparison.OrdinalIgnoreCase)) { s.Label = g.Name; break; } } }

        /// Adds to the diagnosis what is not about the graphics chip, and what changed right when any kind of fall began or stopped.
        public static void Add(Diagnosis r, List<string> trail, DateTime last, List<Failure> failures, List<Session> played, List<Change> changes, Dictionary<string, GameInfo> games, DateTime now, Ground ground = null)
        {
            DateTime begin = now.AddDays(-60); List<Failure> falls = failures.FindAll(delegate(Failure f) { return f.When >= begin && f.When <= now; });
            foreach (string group in new string[] { "sistema", "jogo", "disco" }) { List<Suspect> l = Suspect.Find(trail, last, falls, group); Name(l, games); int n = 0; foreach (Suspect s in l) if (s.Likely && n++ < 3) r.Say(s.Strong ? Lang.T("Suspeita") : Lang.T("Sem prova"), s.Strong ? "bad" : "info", Many(group) + Low(s.Title), s.Text); }
            foreach (Clue c in Turned(falls, played, changes, games, begin, now, ground)) r.Clues.Add(c); foreach (Clue c in Onset.Of(ground, changes)) r.Clues.Add(c);
        }
        /// Each change against the play time on its two sides. The version of a game only answers for that game.
        internal static List<Clue> Turned(List<Failure> falls, List<Session> played, List<Change> changes, Dictionary<string, GameInfo> games, DateTime begin, DateTime now, Ground ground = null)
        {
            List<Clue> l = new List<Clue>(); DateTime first = DateTime.MaxValue; /* falls from before the first measured match have no hours to be compared with */ foreach (Session s in played) { DateTime t = Store.Time(s.When); if (t > DateTime.MinValue && t < first) first = t; } List<Change> all = new List<Change>(changes); if (ground != null) all.AddRange(ground.Installed()); List<Change> real = all.FindAll(delegate(Change c) { return !c.First && !Changes.Light(c.Kind) && c.When > begin && c.When < now; }); real.Sort(delegate(Change a, Change b) { return a.When.CompareTo(b.When); }); int tried = 0; List<Turn_> found = new List<Turn_>();
            foreach (string group in ground == null ? new string[] { "placa", "jogo" } : new string[] { "placa", "jogo", "sistema", "disco" }) for (int i = 0; i < real.Count; i++)
            {
                bool on = group == "sistema" || group == "disco", work = false; List<Slot> hours = null; /* those do not need a game: what counts is the time the computer was on */ Change c = real[i]; string only = c.Kind.StartsWith("versao:") ? c.Kind.Substring(7) : null; if (group != "jogo" && only != null) continue; List<Failure> of = falls.FindAll(delegate(Failure f) { return Of(f) == group && f.When >= first && (only == null || f.Game == only); }); of.Sort(delegate(Failure a, Failure b) { return a.When.CompareTo(b.When); }); List<DateTime> starts = on || group == "placa" && ground != null ? ground.Moments_(group) : Diagnosis.Starts(of); if (group == "placa" && ground != null) { hours = Onset.Hours(ground, starts, true, out work); on = !work; if (work) starts.RemoveAll(delegate(DateTime t) { return t < hours[0].From; }); } /* the card also falls outside games: with the AI on it, or with nothing measured */ else if (on) hours = ground.Awake.On; if (starts.Count < 3) continue;
                double before = hours == null ? 0 : Slots.Between(hours, begin, c.When), after = hours == null ? 0 : Slots.Between(hours, c.When, now); if (hours == null) foreach (Session s in played) { DateTime t = Store.Time(s.When); if (s.When == null || t < begin || t > now || only != null && s.Id != only) continue; if (t < c.When) before += s.Seconds / 3600.0; else after += s.Seconds / 3600.0; } if (before < 3 || after < 3) continue; /* without play on both sides there is nothing to compare */
                int fell = starts.FindAll(delegate(DateTime t) { return t < c.When; }).Count, then = starts.Count - fell; double p = after / (before + after), worse = Diagnosis.AtLeast(then, starts.Count, p), better = Diagnosis.AtMost(then, starts.Count, p); tried++; double chance = Math.Min(worse, better); if (chance > .05) continue;
                List<string> with = new List<string>(); foreach (Change x in real) if (x != c && Math.Abs((x.When - c.When).TotalHours) < 24 && (only != null || !x.Kind.StartsWith("versao:"))) with.Add(x.Text); System.Globalization.CultureInfo br = Lang.Culture;
                Clue k = new Clue(); k.Sure = Lang.T("Suspeita"); k.Kind = worse < better ? "bad" : "good"; k.Title = Many(group) + (worse < better ? Lang.T("pioraram depois de ") : Lang.T("melhoraram depois de ")) + c.Text; k.Text = Lang.T("Antes: ") + fell + Lang.T(" em ") + before.ToString("0", br) + (on ? Lang.T(" h ligado. Depois: ") : work ? Lang.T(" h com a placa ocupada. Depois: ") : Lang.T(" h de jogo. Depois: ")) + then + Lang.T(" em ") + after.ToString("0", br) + Lang.T(" h.") + (with.Count == 0 ? "" : Lang.T(" No mesmo dia também mudou: ") + string.Join(", ", with.ToArray()) + Lang.T(". Não dá para separar um do outro.")); found.Add(new Turn_ { Chance = chance, Group = group + (only ?? ""), Many = Many(group), Fell = fell, Before = before, Said = k, What = c.Text });
            }
            found.Sort(delegate(Turn_ a, Turn_ b) { return a.Chance.CompareTo(b.Chance); }); List<Turn_> kept = new List<Turn_>(); foreach (Turn_ x in found) if (x.Chance * tried <= .05) { Turn_ twin = kept.Find(delegate(Turn_ y) { return x.Same(y); }); if (twin != null) { if (twin.What != x.What && !twin.Others.Contains(x.What)) twin.Others.Add(x.What); } else if (kept.Count < 3) kept.Add(x); } // many changes were tried: one of them would look guilty by chance
            foreach (Turn_ x in kept) { if (x.Others.Count > 0) { x.Said.Title = x.Many + (x.Said.Kind == "bad" ? Lang.T("pioraram depois de ") : Lang.T("melhoraram depois de ")) + Lang.T("mais de uma mudança"); x.Others.Insert(0, x.What); int cut = x.Said.Text.IndexOf(Lang.T(" No mesmo dia também mudou: ")); if (cut > 0) x.Said.Text = x.Said.Text.Substring(0, cut); x.Said.Text += Lang.T(" No mesmo período mudou: ") + string.Join(", ", x.Others.ToArray()) + Lang.T(". Não dá para separar um do outro."); } l.Add(x.Said); } return l;
        }
        /// One change that looks guilty. Changes with the same falls before them and almost no use in between are the same evidence: one suspicion, not three.
        class Turn_
        {
            internal double Chance, Before; internal string Group, Many, What; internal int Fell; internal Clue Said; internal readonly List<string> Others = new List<string>();
            internal bool Same(Turn_ o) { return Group == o.Group && Said.Kind == o.Said.Kind && Fell == o.Fell && Math.Abs(Before - o.Before) < 3; }
        }
    }
}
