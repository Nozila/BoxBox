using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// "o que aconteceu enquanto eu estava fora?": what was done, what was missed and what happened, only from what is written down. No AI takes part, so nothing in it can be made up.
    static class Absence
    {
        const string Away = @"(?:enquanto|quando|while) (?:eu |i )?(?:nao estava|estava|estive|fiquei|tava|sai|fui|dormia|was)(?: .*)?|desde que (?:eu )?sai|na minha ausencia|desde ontem", Asks = @"^(?:e ai |me conta |me diz |conta )?(?:(?:o que|oq|what|what s) (?:foi que |e que )?(?:aconteceu|rolou|teve|houve|mudou|happened)(?: de (?:novo|bom|importante))? (?:" + Away + @")|(?:o que|oq) (?:voce|vc|tu) (?:ja )?(?:fez|andou fazendo)(?: sozinho| por conta propria| por mim)? (?:hoje|" + Away + @")|what did you do (?:today|while i was .*)|o resumo do que (?:aconteceu|voce fez) (?:hoje|" + Away + @"))$", Lost = @"^(?:e ai )?(?:(?:o que|oq) (?:foi que |e que )?(?:eu )?perdi(?: hoje| (?:" + Away + @"))?|what did i miss(?: today)?)$";
        /// Since when. Until: the sentence itself does not count as having been here.
        internal static DateTime Since(string p, Diary d, DateTime now)
        {
            if (Regex.IsMatch(p, @"\b(?:hoje|today)\b")) return now.Date; if (p.Contains("ontem")) return now.Date.AddDays(-1); DateTime last = DateTime.MinValue; for (int i = d.Talk.Count - 1; i >= 0; i--) { if (!d.Talk[i].Mine) continue; DateTime t = Store.Time(d.Talk[i].Time); if (t <= now && (now - t).TotalMinutes >= 10) { last = t; break; } } return last == DateTime.MinValue || (now - last).TotalHours > 48 ? now.AddHours(-24) : last;
        }
        internal static Reply Answer(string text, Diary d, Around a)
        {
            string p = string.Join(" ", Talk.Words(text).ToArray()); bool lost = Regex.IsMatch(p, Lost); if (!lost && !Regex.IsMatch(p, Asks) || a.Alone) return null; if (lost && !p.Contains("enquanto") && a.Heard != null && !string.IsNullOrEmpty(a.Heard(120))) return null; /* somebody was talking around: that is what they lost */
            DateTime since = Since(p, d, a.Now); string s = Tell(d, a.Falls, since, a.Now); if (!Letters.On || a.Far != null) return new Reply(s); DateTime now = a.Now; string whole = s; Reply r = new Reply(Lang.T("Vendo o que aconteceu…")); r.Later = delegate { string mail = Letters.Today(now); return whole + (string.IsNullOrEmpty(mail) ? "" : "\n• " + mail + "."); }; return r;
        }
        static bool In(string stamp, DateTime since, DateTime now) { DateTime t = Store.Time(stamp); return t >= since && t <= now; }
        internal static string Tell(Diary d, List<Failure> falls, DateTime since, DateTime now)
        {
            List<string> done = new List<string>(), not = new List<string>(), told = new List<string>(); foreach (Chore c in d.Chores)
            {
                string name = "“" + Spot.Short(c.Text, 70) + "”"; if (In(c.Missed, since, now)) { not.Add(name + ": " + Talk.Lower(c.Result ?? "")); continue; } if (!In(c.Last, since, now)) continue; string how = string.IsNullOrEmpty(c.Result) ? "" : ": " + Spot.Short(c.Result, 110); if (c.Fails > 0 || c.Wait > 0) not.Add(name + how); else if (c.Eye == null || c.Then != null || !c.On) done.Add(name + how); // one that only looked and saw nothing is not news
            }
            foreach (Goal g in d.Goals) if (In(g.Ended, since, now)) (g.State == "met" ? done : not).Add(Lang.T("Meta “") + Spot.Short(g.Text, 70) + "”, " + g.Met + Lang.T(" de ") + g.Points.Count + Lang.T(" pontos")); else if (g.Going && g.Met > 0) told.Add(Lang.T("A meta “") + Spot.Short(g.Text, 70) + Lang.T("” está em ") + g.Met + Lang.T(" de ") + g.Points.Count + ".");
            if (falls != null) foreach (Failure f in falls) if (In(f.Time, since, now)) told.Add((f.Title ?? "").TrimEnd('.') + ", " + Clock.When(Store.Time(f.Time), now) + ".");
            foreach (Alarm x in Rung(d, since, now)) told.Add(Clock.Hour(Store.Time(x.At)) + ": " + x.Text); string s = ""; Action<string, List<string>> put = delegate(string head, List<string> l) { if (l.Count == 0) return; s += "\n" + head; for (int i = 0; i < l.Count && i < 5; i++) s += "\n• " + l[i].TrimEnd('.') + "."; if (l.Count > 5) s += "\n• " + (l.Count - 5) + Lang.T(" a mais, em Agente, Tarefas."); };
            put(Lang.T("Fiz:"), done); put(Lang.T("Não deu:"), not); put(Lang.T("E também:"), told); string from = Lang.T("Desde ") + Clock.When(since, now); return s == "" ? from + Lang.T(", nada que precise de você.") + Next(d, now) : from + "." + s + Next(d, now);
        }
        /// What it said by itself in that time, like a reminder that rang with nobody here: a line of its own that answers nobody.
        static List<Alarm> Rung(Diary d, DateTime since, DateTime now)
        {
            List<Alarm> l = new List<Alarm>(); for (int i = 0; i < d.Talk.Count; i++) { Line x = d.Talk[i]; if (x.Mine || !In(x.Time, since, now)) continue; Line before = i == 0 ? null : d.Talk[i - 1]; if (before != null && before.Mine && (Store.Time(x.Time) - Store.Time(before.Time)).TotalMinutes < 10) continue; if (before != null && !before.Mine && i > 1 && d.Talk[i - 2].Mine && (Store.Time(x.Time) - Store.Time(d.Talk[i - 2].Time)).TotalMinutes < 5) continue; string t = Spot.Short((x.Text ?? "").Split('\n')[0], 120); if (t == "" || d.Chores.Exists(delegate(Chore c) { return c.Result != null && In(c.Last, since, now) && (t.StartsWith(Spot.Short(c.Result, 40).TrimEnd('…')) || c.Result.StartsWith(t.TrimEnd('…', '.'))); }) || d.Goals.Exists(delegate(Goal g) { return In(g.Ended, since, now) && t.Contains(Talk.Lower(Spot.Short(g.Text, 40)).TrimEnd('…')); })) continue; l.Add(new Alarm { At = x.Time, Text = t }); } return l;
        }
        static string Next(Diary d, DateTime now) { DateTime best = DateTime.MinValue; string what = null; foreach (Chore c in d.Chores) { DateTime t = Store.Time(c.Next); if (c.On && !c.Waits && !(c.Every > 0 && c.Every < 1440) && t > now && (what == null || t < best)) { best = t; what = c.Text; } } foreach (Alarm x in d.Marks) { DateTime t = Store.Time(x.At); if (t > now && !string.IsNullOrEmpty(x.Text) && (what == null || t < best)) { best = t; what = x.Text; } } return what == null ? "" : Lang.T("\nA seguir: ") + Talk.Lower(Spot.Short(what, 70)).TrimEnd('.') + ", " + Clock.When(best, now) + "."; }
    }
}
