using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Which face the phone shows. The same table as the window (Temper), over what a page far away can know: the agent, the open question, the last answer and the machine.
    static class Mien
    {
        internal const int Fresh = 40; /* seconds an answer keeps its face */ static readonly object gate = new object(); static string walked; static Journey walk;
        internal static Func<bool> Weary = Ui.Weary_;
        /// How the steps of an answer ended. The file is read once for each answer, and not at each look of the phone.
        static Journey Of(string folder, string id) { if (folder == null || id == null) return null; lock (gate) { if (walked != id) { walk = Journal.Load(folder).Find(delegate(Journey j) { return j.Id == id; }); walked = walk != null && walk.End != null ? id : null; } return walk; } }
        /// ask: the question the agent has open, null when there is none. does: what it is doing, null when it does nothing. thinks: an answer is being made.
        internal static Mood Now(Around a, Diary y, string ask, bool sure, string does, bool thinks, bool wish, string folder)
        {
            if (ask != null) return Temper.Asking(ask, sure); if ((does != null || thinks) && Temper.Switched) return Mood.Switching; if (does != null) return Temper.Working(does, false); if (thinks) return Mood.Thinking; if (wish) return Temper.Asking(y.Wish.Ask, true);
            Line l = y.Talk.Count == 0 ? null : y.Talk[y.Talk.Count - 1]; double age = l == null || l.Mine ? -1 : (a.Now - Store.Time(l.Time)).TotalSeconds; if (age >= 0 && age < Fresh)
            {
                List<Craft.Row> rows = Craft.Rows(l.Text); int met = 0; for (int i = 1; i < rows.Count; i++) if (rows[i].State == 1) met++; Journey j = Of(folder, l.Steps); Mood m = Temper.Said(l.Text, j == null ? null : j.End, j != null && j.Proven, met, Math.Max(0, rows.Count - 1), false, Mood.Calm); if (m != Mood.Calm) return m;
            }
            Mood of = Mind.Glance(a.Stats); if (of != Mood.Calm) return of; if (a.Falls != null) foreach (Failure f in a.Falls) if (f.Graphics && f.When <= a.Now && (a.Now - f.When).TotalMinutes < 30) return Mood.Hurt; return a.Now.Hour < 5 || Weary() ? Mood.Tired : Mood.Calm;
        }
        internal static object[] Tell(Mood m) { return new object[] { m.ToString(), Moods.Name(m), Moods.When(m) }; }
    }
}
