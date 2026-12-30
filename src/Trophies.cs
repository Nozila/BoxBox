using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Achievements that the person marks or unmarks, one by one. How they were before is kept first, so that there is a way back.
    public static class Trophies
    {
        public sealed class Change { public string App { get; set; } public string Seat { get; set; } public string Time { get; set; } public Dictionary<string, bool> Before { get; set; } public Dictionary<string, bool> After { get; set; } public bool Undone { get; set; } public Change() { Before = new Dictionary<string, bool>(); After = new Dictionary<string, bool>(); } }
        public const string Name = "steam-conquistas.json"; internal delegate string Setter(string app, Dictionary<string, bool> want, out Dictionary<string, bool> was);
        /// null when the file is there and did not open.
        internal static List<Change> Read(string folder) { string f = folder == null ? null : Path.Combine(folder, Name); try { if (f == null || !File.Exists(f)) return new List<Change>(); List<Change> l = Ai.Js().Deserialize<List<Change>>(Store.Text(f)); if (l == null) return null; l.RemoveAll(delegate(Change c) { return c == null || c.Before == null || c.After == null; }); return l; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        static bool Keep(string folder, List<Change> l) { if (l.Count > 200) l.RemoveRange(0, l.Count - 200); return Store.Original(Path.Combine(folder, Name), Ai.Js().Serialize(l)); }
        /// The last change of this game that can still be undone.
        internal static Change Last(string folder, string seat, string app) { List<Change> l = Read(folder); return l == null ? null : l.FindLast(delegate(Change c) { return c.App == app && c.Seat == seat && !c.Undone; }); }
        /// Only what is different from now, and never what only the server of the game can give.
        internal static Dictionary<string, bool> Different(List<Medal> now, Dictionary<string, bool> want) { Dictionary<string, bool> d = new Dictionary<string, bool>(); foreach (Medal m in now) { bool v; if (!m.Shut && want.TryGetValue(m.Id, out v) && v != m.Got) d[m.Id] = v; } return d; }
        /// before: how the file on the disk said they were. The copy is written before anything is changed; without it, nothing is.
        internal static string Do(string folder, string seat, string app, Dictionary<string, bool> want, Dictionary<string, bool> before, Setter set, DateTime now)
        {
            if (want.Count == 0) return Lang.T("Nada mudou."); List<Change> l = Read(folder); if (l == null) return Lang.T("Não consegui guardar a cópia de como estava, então não mudei nada."); Change c = new Change { App = app, Seat = seat, Time = Store.Stamp(now), After = want, Before = before }; l.Add(c); if (!Keep(folder, l)) return Lang.T("Não consegui guardar a cópia de como estava, então não mudei nada."); Dictionary<string, bool> was; string bad = set(app, want, out was); if (was != null && was.Count > 0) c.Before = was; if (bad != null && was == null) l.Remove(c); Keep(folder, l); return bad ?? (want.Count == 1 ? Lang.T("1 conquista mudada na Steam.") : want.Count + Lang.T(" conquistas mudadas na Steam."));
        }
        internal static string Undo(string folder, string seat, string app, Setter set) { List<Change> l = Read(folder); Change c = l == null ? null : l.FindLast(delegate(Change x) { return x.App == app && x.Seat == seat && !x.Undone; }); if (c == null) return Lang.T("Não há mudança para desfazer."); Dictionary<string, bool> was; string bad = set(app, c.Before, out was); if (bad != null) return bad; c.Undone = true; Keep(folder, l); return Lang.T("Voltou como estava. A Steam põe a data de hoje nas que foram marcadas de novo."); }
    }
}
