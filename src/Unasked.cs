using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// What a page looks up on the internet by itself, instead of waiting for a click: a newer driver, the updates of the games, the models of the AI.
    /// One switch for all of it, a limit of times for each, and never with a game open. The last answer stays here, so that opening the window again asks nobody.
    public static class Unasked
    {
        public sealed class Turn { public string Tried { get; set; } public string Had { get; set; } public string Data { get; set; } }
        const string Off = "procurar-sozinho.nao", Name = "procurado.json"; static readonly object gate = new object();
        public static bool On(string folder) { return folder != null && !File.Exists(Path.Combine(folder, Off)); }
        public static bool On(string folder, bool on) { string f = Path.Combine(folder, Off); try { if (on) File.Delete(f); else File.WriteAllText(f, ""); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        static Dictionary<string, Turn> All(string folder)
        {
            try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) return Ai.Js().Deserialize<Dictionary<string, Turn>>(Store.Text(f)) ?? new Dictionary<string, Turn>(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Dictionary<string, Turn>();
        }
        static bool Edit(string folder, string what, Action<Turn> change) { lock (gate) using (Store.Held(Path.Combine(folder, Name))) { Dictionary<string, Turn> all = All(folder); Turn t; if (!all.TryGetValue(what, out t) || t == null) all[what] = t = new Turn(); change(t); return Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(all)); } }
        public static Turn Get(string folder, string what) { lock (gate) { Turn t; return All(folder).TryGetValue(what, out t) && t != null ? t : new Turn(); } }
        /// The answer is old enough, and the last try, which may have failed, was more than an hour ago.
        internal static bool Due(Turn t, double hours, DateTime now) { DateTime had = Store.Time(t.Had), tried = Store.Time(t.Tried); return (had == DateTime.MinValue || had > now || (now - had).TotalHours >= hours) && (tried == DateTime.MinValue || tried > now || (now - tried).TotalHours >= 1); }
        /// Takes the turn. When it cannot be written down it says no: without the note there would be no limit.
        public static bool May(string folder, string what, double hours, DateTime now, bool game) { if (game || !On(folder)) return false; lock (gate) return Due(Get(folder, what), hours, now) && Edit(folder, what, delegate(Turn t) { t.Tried = Store.Stamp(now); }); }
        /// It answered, by itself or at a click: both count for the limit.
        public static void Got(string folder, string what, string data, DateTime now) { if (folder != null) Edit(folder, what, delegate(Turn t) { t.Tried = t.Had = Store.Stamp(now); t.Data = data; }); }
        /// What was answered, while it still says something. null when there is none or it is older than a week.
        public static string Last(Turn t, DateTime now) { DateTime had = Store.Time(t.Had); return had == DateTime.MinValue || had > now || (now - had).TotalDays > 7 ? null : t.Data; }
    }

    sealed partial class Ui
    {
        readonly Dictionary<string, DateTime> alone_ = new Dictionary<string, DateTime>(); // when each one is worth looking at again, so that the disk is not read at every drawing
        bool Alone_(string what, double hours)
        {
            if (example) return false; DateTime n = DateTime.Now, t; if (alone_.TryGetValue(what, out t) && n < t && (t - n).TotalMinutes <= 30) return false; bool game = link.Stats.Game != null; alone_[what] = n.AddMinutes(game ? 1 : 30); return Unasked.May(Folder, what, hours, n, game);
        }
        /// "Conferido hoje às 14:20.", for what was looked up without a click.
        static string Checked_(string had, DateTime now) { DateTime t = Store.Time(had); return t == DateTime.MinValue ? "" : Lang.T(" Conferido ") + Clock.When(t, now) + "."; }
    }
}
