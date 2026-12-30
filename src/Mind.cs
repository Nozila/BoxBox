using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// One thing the assistant can say, with the face that goes with it.
    public sealed class Thought { public Mood Mood; public string Title, Text; public Thought(Mood m, string title, string text) { Mood = m; Title = title; Text = text; } }

    /// Decides how the assistant feels and what it has to say. Only from what was measured or recorded: it never makes
    /// anything up, and it does not talk to the internet.
    public sealed class Mind
    {
        readonly Queue<KeyValuePair<DateTime, double>> bumps = new Queue<KeyValuePair<DateTime, double>>(); string game; bool seen; double stutters = -1; DateTime until, nudged; Mood brief; bool burned; DateTime burnedAt; int cool;
        public Mind(DateTime now) { nudged = now; }
        /// The user moved, clicked or opened the window.
        public void Nudge(DateTime now) { nudged = now; }
        public void Show(Mood m, double seconds, DateTime now) { brief = m; until = now.AddSeconds(seconds); }
        /// The battery is about to end. Whoever has the window knows, because it is not in the readings.
        public bool Weary;
        public Mood Feel(Stats s, List<Failure> falls, DateTime now)
        {
            if (seen && s.Game != game) { bumps.Clear(); stutters = -1; Show(Mood.Happy, s.Game != null ? 6 : 4, now); } game = s.Game; seen = true;
            if (s.Stutters >= 0) { if (stutters >= 0 && s.Stutters > stutters) bumps.Enqueue(new KeyValuePair<DateTime, double>(now, s.Stutters - stutters)); stutters = s.Stutters; } while (bumps.Count > 0 && (now - bumps.Peek().Key).TotalSeconds > 10) bumps.Dequeue(); double lately = 0; foreach (KeyValuePair<DateTime, double> b in bumps) lately += b.Value;
            if (s.Tuning) return Mood.Thinking; if (Burning(s)) { burned = true; burnedAt = now; cool = 0; return Mood.Hot; } if (burned && (now - burnedAt).TotalMinutes > 3) burned = false; /* old news */ if (burned && s.GpuTemp > 0 && ++cool >= 3) { burned = false; Show(Mood.Relieved, 6, now); } /* three readings in a row, and not one that jumped */ if (now < until) return brief; if (lately >= 3) return Mood.Startled; if (s.Game != null) return Mood.Focus;
            if (falls != null) foreach (Failure f in falls) if (f.Graphics && f.When <= now && (now - f.When).TotalMinutes < 30) return Mood.Hurt; return (now - nudged).TotalSeconds > 90 ? Mood.Asleep : Weary || now.Hour < 5 ? Mood.Tired : Mood.Calm;
        }
        /// The processor at its ceiling is an ordinary day in this kind of notebook. The graphics chip past its own limit is not.
        static bool Burning(Stats s) { return s.Near || s.GpuTemp > 0 && s.Margin != Stats.NoMargin && s.Margin <= 0; }
        /// For the taskbar, where there is no memory of what came before.
        public static Mood Glance(Stats s) { return s.Tuning ? Mood.Thinking : Burning(s) ? Mood.Hot : s.Game != null ? Mood.Focus : Mood.Calm; }

        /// The last match against the earlier ones of the same game in the same mode: a record, better than usual, or nothing to say. Matches held
        /// at a fixed frame rate, or too short, do not count, and it takes three earlier ones to compare with.
        public static Mood Verdict(List<Session> all, out int others)
        {
            others = 0; Session q = all.Find(delegate(Session x) { return x.Fps > 0; }); if (q == null || !Fair(q)) return Mood.Calm; double best = 0, sum = 0, low = 0;
            foreach (Session x in all) if (x != q && x.Id == q.Id && x.Part == q.Part && Fair(x)) { others++; best = Math.Max(best, x.Fps); sum += x.Fps; low += x.Low; } if (others < 3) return Mood.Calm;
            return q.Fps > best * 1.02 ? Mood.Record : q.Fps >= sum / others * 1.05 && q.Low >= low / others ? Mood.Better : Mood.Calm;
        }
        internal static bool Fair(Session s) { return s.Fps > 0 && s.Seconds >= 300 && !s.Cut && s.Lock < .4; }

        /// What it tells when clicked, the most useful first.
        public static List<Thought> Say(Stats s, List<Clue> clues, List<Insight> insights, List<Session> sessions, Forecast.State ahead)
        {
            List<Thought> l = new List<Thought>(); if (s.Near) l.Add(new Thought(Mood.Hot, Lang.T("Estou quente demais"), Lang.T("A placa está a ") + s.GpuTemp.ToString("0") + Lang.T(" °C, perto da faixa em que a NVIDIA prevê desligar. Libere a passagem de ar ou ligue o modo estabilidade.")));
            if (s.Game != null && s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory && s.Heavy.Count > 0) l.Add(new Thought(Mood.Startled, Lang.T("Estou quase sem memória"), Lang.T("Fechar um destes ajuda o jogo: ") + string.Join(", ", s.Heavy.ToArray()) + "."));
            foreach (Clue c in clues) if (c.Kind == "bad" || c.Kind == "warn") l.Add(new Thought(c.Kind == "bad" ? Mood.Hurt : Mood.Hot, c.Title, (c.Sure == Lang.T("Suspeita") ? Lang.T("É uma suspeita. ") : "") + Brief(c.Text)));
            foreach (Insight i in insights) l.Add(new Thought(i.Kind == "bad" ? Mood.Hurt : i.Kind == "good" ? Mood.Happy : i.Kind == "warn" ? Mood.Startled : Mood.Focus, i.Title, Brief(i.Text)));
            Session q = sessions.Find(delegate(Session x) { return x.Fps > 0; }); int others; Mood verdict = Verdict(sessions, out others); if (q != null) l.Add(new Thought(q.Cut ? Mood.Hurt : verdict == Mood.Calm ? Mood.Happy : verdict, verdict == Mood.Record ? Lang.T("Recorde em ") + q.Title() : Lang.T("Sua última partida: ") + q.Title(), Lang.T("Média de ") + q.Fps.ToString("0") + Lang.T(" FPS, com 1% mais lentos em ") + q.Low.ToString("0") + ". " + (verdict == Mood.Record ? Lang.T("É a sua melhor média entre ") + (others + 1) + Lang.T(" partidas. ") : verdict == Mood.Better ? Lang.T("Foi melhor que o seu normal, comparando com ") + others + Lang.T(" partidas. ") : "") + (q.Limit() == "gpu" ? Lang.T("Quem segurou foi a placa.") : q.Limit() == "cpu" ? Lang.T("Quem segurou foi o processador.") : q.Limit() == "lock" ? Lang.T("Quem segurou foi um limite de ") + q.LockedAt + " FPS." : Lang.T("Ninguém segurou sozinho."))));
            if (ahead != null && ahead.Seconds >= 600) l.Add(new Thought(Mood.Thinking, Forecast.Ready(ahead) ? Lang.T("Já consigo prever o calor da placa") : Lang.T("Ainda estou aprendendo a prever o calor"), Brief(Forecast.Words(ahead))));
            if (l.Count == 0) l.Add(new Thought(Mood.Calm, Lang.T("Ainda sei pouco sobre este computador"), Lang.T("Jogue um pouco comigo aberto. Eu anoto calor, FPS e quedas, e depois conto o que descobri."))); if (l.Count > 7) l.RemoveRange(7, l.Count - 7); return l;
        }
        /// The first sentences, up to what fits in about three lines.
        public static string Brief(string t)
        {
            const int most = 190; if (t == null || t.Length <= most) return t ?? ""; int cut = t.LastIndexOf(". ", most, StringComparison.Ordinal); if (cut > 40) return t.Substring(0, cut + 1); cut = t.LastIndexOf(' ', most); return t.Substring(0, cut > 0 ? cut : most).TrimEnd(',', ';') + "…";
        }
    }
}
