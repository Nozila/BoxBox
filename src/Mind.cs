using System;
using System.Collections.Generic;

namespace Cerne
{
    public enum Mood { Calm, Asleep, Focus, Hot, Startled, Hurt, Happy, Thinking }

    /// One thing the assistant can say, with the face that goes with it.
    public sealed class Thought { public Mood Mood; public string Title, Text; public Thought(Mood m, string title, string text) { Mood = m; Title = title; Text = text; } }

    /// Decides how the assistant feels and what it has to say. Only from what was measured or recorded: it never makes
    /// anything up, and it does not talk to the internet.
    public sealed class Mind
    {
        readonly Queue<KeyValuePair<DateTime, double>> bumps = new Queue<KeyValuePair<DateTime, double>>(); string game; bool seen; double stutters = -1; DateTime until, nudged; Mood brief;
        public Mind(DateTime now) { nudged = now; }
        /// The user moved, clicked or opened the window.
        public void Nudge(DateTime now) { nudged = now; }
        public void Show(Mood m, double seconds, DateTime now) { brief = m; until = now.AddSeconds(seconds); }
        public Mood Feel(Stats s, List<Failure> falls, DateTime now)
        {
            if (seen && s.Game != game) { bumps.Clear(); stutters = -1; Show(Mood.Happy, s.Game != null ? 6 : 4, now); } game = s.Game; seen = true;
            if (s.Stutters >= 0) { if (stutters >= 0 && s.Stutters > stutters) bumps.Enqueue(new KeyValuePair<DateTime, double>(now, s.Stutters - stutters)); stutters = s.Stutters; } while (bumps.Count > 0 && (now - bumps.Peek().Key).TotalSeconds > 10) bumps.Dequeue(); double lately = 0; foreach (KeyValuePair<DateTime, double> b in bumps) lately += b.Value;
            if (s.Tuning) return Mood.Thinking; if (Burning(s)) return Mood.Hot; if (now < until) return brief; if (lately >= 3) return Mood.Startled; if (s.Game != null) return Mood.Focus;
            if (falls != null) foreach (Failure f in falls) if (f.Graphics && f.When <= now && (now - f.When).TotalMinutes < 30) return Mood.Hurt; return (now - nudged).TotalSeconds > 90 ? Mood.Asleep : Mood.Calm;
        }
        /// The processor at its ceiling is an ordinary day in this kind of notebook. The graphics chip past its own limit is not.
        static bool Burning(Stats s) { return s.Near || s.GpuTemp > 0 && s.Margin != Stats.NoMargin && s.Margin <= 0; }
        /// For the taskbar, where there is no memory of what came before.
        public static Mood Glance(Stats s) { return s.Tuning ? Mood.Thinking : Burning(s) ? Mood.Hot : s.Game != null ? Mood.Focus : Mood.Calm; }

        /// What it tells when clicked, the most useful first.
        public static List<Thought> Say(Stats s, List<Clue> clues, List<Insight> insights, List<Session> sessions, Forecast.State ahead)
        {
            List<Thought> l = new List<Thought>(); if (s.Near) l.Add(new Thought(Mood.Hot, "Estou quente demais", "A placa está a " + s.GpuTemp.ToString("0") + " °C, perto da faixa em que a NVIDIA prevê desligar. Levante a traseira do notebook ou ligue o modo estabilidade."));
            if (s.Game != null && s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory && s.Heavy.Count > 0) l.Add(new Thought(Mood.Startled, "Estou quase sem memória", "Fechar um destes ajuda o jogo: " + string.Join(", ", s.Heavy.ToArray()) + "."));
            foreach (Clue c in clues) if (c.Kind == "bad" || c.Kind == "warn") l.Add(new Thought(c.Kind == "bad" ? Mood.Hurt : Mood.Hot, c.Title, (c.Sure == "Suspeita" ? "É uma suspeita. " : "") + Brief(c.Text)));
            foreach (Insight i in insights) l.Add(new Thought(i.Kind == "bad" ? Mood.Hurt : i.Kind == "good" ? Mood.Happy : i.Kind == "warn" ? Mood.Startled : Mood.Focus, i.Title, Brief(i.Text)));
            Session q = sessions.Find(delegate(Session x) { return x.Fps > 0; }); if (q != null) l.Add(new Thought(q.Cut ? Mood.Hurt : Mood.Happy, "Sua última partida: " + q.Title(), "Média de " + q.Fps.ToString("0") + " FPS, com 1% mais lentos em " + q.Low.ToString("0") + ". " + (q.Limit() == "gpu" ? "Quem segurou foi a placa." : q.Limit() == "cpu" ? "Quem segurou foi o processador." : q.Limit() == "lock" ? "Quem segurou foi um limite de " + q.LockedAt + " FPS." : "Ninguém segurou sozinho.")));
            if (ahead != null && ahead.Seconds >= 600) l.Add(new Thought(Mood.Thinking, Forecast.Ready(ahead) ? "Já consigo prever o calor da placa" : "Ainda estou aprendendo a prever o calor", Brief(Forecast.Words(ahead))));
            if (l.Count == 0) l.Add(new Thought(Mood.Calm, "Ainda sei pouco sobre este computador", "Jogue um pouco comigo aberto. Eu anoto calor, FPS e quedas, e depois conto o que descobri.")); if (l.Count > 7) l.RemoveRange(7, l.Count - 7); return l;
        }
        /// The first sentences, up to what fits in about three lines.
        public static string Brief(string t)
        {
            const int most = 190; if (t == null || t.Length <= most) return t ?? ""; int cut = t.LastIndexOf(". ", most, StringComparison.Ordinal); if (cut > 40) return t.Substring(0, cut + 1); cut = t.LastIndexOf(' ', most); return t.Substring(0, cut > 0 ? cut : most).TrimEnd(',', ';') + "…";
        }
    }
}
