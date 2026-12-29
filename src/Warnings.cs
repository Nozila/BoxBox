using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// Something wrong that is true right now, with what to do about it.
    public sealed class Warn { public string Id { get; set; } public int Kind { get; set; } public string Title { get; set; } public string Text { get; set; } public string Fix { get; set; } public string Since { get; set; } }

    /// Something wrong that was seen. From is when it began and To is when it was gone; without To it is still going on.
    public sealed class Seen
    {
        public string Id { get; set; } public string Key { get; set; } public string Game { get; set; } public string Title { get; set; } public string Fix { get; set; } public int Kind { get; set; } public string From { get; set; } public string To { get; set; } public int Times { get; set; } public int Seconds { get; set; } public string Before { get; set; } public string After { get; set; } public bool Left { get; set; } // Before and After: the number that mattered, in the beginning and in the end; Left: the game closed with it still there
        [ScriptIgnore] public bool Open { get { return string.IsNullOrEmpty(To); } }
        static string Short(string a, string b) { int i = a.IndexOf(' '), j = b.IndexOf(' '); return i > 0 && j > 0 && a.Substring(i) == b.Substring(j) ? a.Substring(0, i) : a; } // "0,7 GB livres" and "3,2 GB livres" share the unit
        /// How it ended, only with what was measured.
        [ScriptIgnore] public string How { get { return Left ? Lang.T("Durou até o jogo fechar") : Id == "battery" ? Lang.T("Voltou para a tomada") : !string.IsNullOrEmpty(Before) && !string.IsNullOrEmpty(After) && Before != After ? Lang.T("De ") + Short(Before, After) + Lang.T(" para ") + After : Id != null && Id.Contains(":") ? Lang.T("Não aparece mais nas medições") : Lang.T("Voltou ao normal"); } }
    }

    /// The history of warnings. One file, written by the program near the clock and by the window, never by both at once.
    public sealed class Ledger
    {
        public const string Name = "avisos.json"; const int Most = 200; public List<Seen> List { get; set; } public List<string> Quiet { get; set; } [ScriptIgnore] public bool Dirty, Unsaved; // Quiet: what the user asked not to see again
        public Ledger() { List = new List<Seen>(); Quiet = new List<string>(); }
        static Ledger Load(string file)
        {
            Ledger l = null; try { if (File.Exists(file)) l = new JavaScriptSerializer().Deserialize<Ledger>(File.ReadAllText(file)); } catch (IOException) { throw; } catch (UnauthorizedAccessException) { throw; } catch (Exception) { } if (l == null) l = new Ledger(); if (l.List == null) l.List = new List<Seen>(); if (l.Quiet == null) l.Quiet = new List<string>(); l.List.RemoveAll(delegate(Seen s) { return s == null || s.Id == null || string.IsNullOrEmpty(s.Title) || Store.Time(s.From) == DateTime.MinValue; }); return l;
        }
        public static Ledger Read(string folder) { try { return Load(Path.Combine(folder, Name)); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        public static Ledger Edit(string folder, Action<Ledger> change)
        {
            string file = Path.Combine(folder, Name); using (Mutex m = new Mutex(false, "BoxBox.Avisos")) { try { m.WaitOne(); } catch (AbandonedMutexException) { } try { Ledger l = Load(file); change(l); if (l.Dirty) { if (l.List.Count > Most) l.List.RemoveRange(0, l.List.Count - Most); l.Unsaved = !Store.Write(file, new JavaScriptSerializer().Serialize(l)); l.Dirty = false; } return l; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } finally { m.ReleaseMutex(); } }
        }
        Seen Going(string id, string key) { return List.FindLast(delegate(Seen s) { return s.Open && s.Id == id && s.Key == key; }); }

        // ---- what happens while a game runs
        /// It began. The same thing again within ten minutes is one occurrence more, not another line.
        public void Begin(Warn w, string key, string game, string value, DateTime now)
        {
            if (Going(w.Id, key) != null) return; Dirty = true; Seen s = List.FindLast(delegate(Seen x) { return x.Id == w.Id && x.Key == key && !x.Open; }); if (s != null && (now - Store.Time(s.To)).TotalMinutes < 10) { s.To = null; s.Left = false; s.Times++; s.Kind = Math.Max(s.Kind, w.Kind); List.Remove(s); List.Add(s); return; }
            s = new Seen(); s.Id = w.Id; s.Key = key; s.Game = game; s.Title = w.Title; s.Fix = w.Fix; s.Kind = w.Kind; s.From = Store.Stamp(now); s.Times = 1; s.Before = value; List.Add(s);
        }
        public void End(string id, string key, string value, int seconds, bool left, DateTime now) { Seen s = Going(id, key); if (s == null) return; s.To = Store.Stamp(now); s.Seconds += Math.Max(0, seconds); s.After = value; s.Left = left; Dirty = true; }
        /// The program was closed in the middle: nothing live can still be going on when it starts.
        public void Begun(DateTime now) { foreach (Seen s in List) if (s.Open && !s.Id.Contains(":")) { s.To = s.From; s.Left = true; Dirty = true; } }

        // ---- what stays until somebody fixes it
        /// The name of a conclusion without its numbers, so that "caiu 5 vezes" and "caiu 6 vezes" are the same one.
        public static string Id(string source, Finding f) { return source + ":" + (f.Game ?? "") + ":" + (f.Id ?? Regex.Replace(Talk.Plain(f.Title ?? ""), "[^a-z]+", "-").Trim('-')); }
        /// Compares what is wrong now with what was wrong before. source: only the lines that came from the same place are closed.
        public void Standing(string source, List<Finding> now, Func<string, string> name, DateTime at)
        {
            List<string> here = new List<string>(); foreach (Finding f in now) { string id = Id(source, f); if (here.Contains(id)) continue; here.Add(id); Seen s = Going(id, f.Game); if (s == null) { s = new Seen(); s.Id = id; s.Key = f.Game; s.Game = f.Game == null ? null : name(f.Game); s.Kind = f.Kind == "bad" ? 2 : 1; s.From = Store.Stamp(at); s.Times = 1; List.Add(s); Dirty = true; } if (s.Title != f.Title) { s.Title = f.Title; Dirty = true; } }
            foreach (Seen s in List) if (s.Open && s.Id.StartsWith(source + ":") && !here.Contains(s.Id)) { s.To = Store.Stamp(at); Dirty = true; }
        }
        public void Hush(string id, bool quiet) { if (quiet ? Quiet.Contains(id) : !Quiet.Contains(id)) return; if (quiet) Quiet.Add(id); else Quiet.Remove(id); Dirty = true; }
    }

    /// Follows every warning at the same time and shows one after the other, so that none of them hides the rest.
    public sealed class Turns
    {
        sealed class Held { public Watcher.Verdict V; public int On, Off; public bool Up; public DateTime Since; }
        readonly List<string> order = new List<string>(); readonly Dictionary<string, Held> all = new Dictionary<string, Held>(); string now; DateTime shown;
        public Action<Warn, Stats> Began; public Action<string, Stats, int, bool> Ended; // the number of seconds it lasted, and whether the game closed first
        public const int Hold = 6, Urgent = 9;
        static Warn Of(Held h) { Warn w = new Warn(); w.Id = h.V.Id; w.Kind = h.V.Kind; w.Title = h.V.Title; w.Text = h.V.Text; w.Fix = h.V.Fix; w.Since = Store.Stamp(h.Since); return w; }
        /// The game changed or closed: whatever was going on ends with it.
        public void Clear(Stats last, DateTime at) { foreach (string id in order) if (all[id].Up && all[id].V.Kind > 0 && Ended != null && last != null) Ended(id, last, (int)(at - all[id].Since).TotalSeconds, true); all.Clear(); order.Clear(); now = null; }
        public void Add(Stats s, List<Watcher.Verdict> true_, DateTime at)
        {
            bool none = !order.Exists(delegate(string x) { return all[x].Up; }); foreach (Watcher.Verdict v in true_)
            {
                Held h; if (!all.TryGetValue(v.Id, out h)) { all[v.Id] = h = new Held(); order.Add(v.Id); } bool louder = h.V != null && h.V.Kind != v.Kind; h.V = v; h.On++; h.Off = 0; if (!h.Up && (h.On >= (v.Kind == 2 ? 2 : 4) || none && order.Count == 1)) { h.Up = true; h.Since = at; if (v.Kind > 0 && Began != null) Began(Of(h), s); if (v.Kind == 2) { now = v.Id; shown = at; } } else if (h.Up && louder && v.Kind > 0 && Began != null) Began(Of(h), s);
            }
            foreach (string id in order.ToArray()) { Held h = all[id]; if (true_.Exists(delegate(Watcher.Verdict v) { return v.Id == id; })) continue; h.On = 0; if (++h.Off < 4 && h.Up) continue; if (h.Up && h.V.Kind > 0 && Ended != null) Ended(id, s, (int)(at - h.Since).TotalSeconds, false); all.Remove(id); order.Remove(id); }
            List<Held> up = new List<Held>(); foreach (string id in order) if (all[id].Up) up.Add(all[id]); if (up.Exists(delegate(Held h) { return h.V.Kind > 0; })) up.RemoveAll(delegate(Held h) { return h.V.Kind == 0; }); else if (up.Count > 1) up.RemoveRange(1, up.Count - 1);
            up.Sort(delegate(Held a, Held b) { return a.V.Kind != b.V.Kind ? b.V.Kind.CompareTo(a.V.Kind) : a.Since != b.Since ? a.Since.CompareTo(b.Since) : string.CompareOrdinal(a.V.Id, b.V.Id); });
            int i = up.FindIndex(delegate(Held h) { return h.V.Id == now; }); if (i < 0) { i = 0; shown = at; } else if (up.Count > 1 && (at - shown).TotalSeconds >= (up[i].V.Kind == 2 ? Urgent : Hold)) { i = (i + 1) % up.Count; shown = at; } now = up.Count == 0 ? null : up[i].V.Id;
            s.Warns = new List<Warn>(); foreach (Held h in up) if (h.V.Kind > 0) s.Warns.Add(Of(h)); s.Turn = i; s.Say = up.Count == 0 ? "" : up[i].V.Title; s.SayMore = up.Count == 0 ? "" : up[i].V.Text; s.SayKind = up.Count == 0 ? 0 : up[i].V.Kind;
        }
    }
}
