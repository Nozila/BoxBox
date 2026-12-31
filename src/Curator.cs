using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// One thing that is known of a model in one task, and where it came from. Of: how many were asked. False: -1 when it was not counted. People: how many computers, or how many people, for what came from outside.
    sealed class Ruling
    {
        internal const int Shelf = 1, Crowd = 2, Mine = 3; internal string Model, Print, Task, Test; internal int Level, Done, Of, False = -1, People; internal bool Poor, Stars; internal double Mean; internal string Card;
        internal double Rate { get { return Of == 0 ? 0 : (double)Done / Of; } }
        /// Between what and what the real rate must be, 95 times in 100 (Wilson). Few questions give a wide band: that is how little knowledge looks like little.
        internal static double Edge(double done, double of, bool top) { if (of <= 0) return top ? 1 : 0; double z = 1.96, p = done / of, m = (p + z * z / (2 * of)) / (1 + z * z / of), d = z * Math.Sqrt(p * (1 - p) / of + z * z / (4 * of * of)) / (1 + z * z / of); return Math.Max(0, Math.Min(1, top ? m + d : m - d)); }
        internal double Low { get { return Edge(Done, Of, false); } } internal double High { get { return Edge(Done, Of, true); } }
    }
    /// What people sent, put together by task and by size of the graphics card. Measured and stars are never mixed: Done of Of is what their computers measured, Mean is the note from 1 to 5.
    sealed class Voice { internal string Model, Task; internal int Gb = -1, People, Done, Of, Raters; internal double Mean; }

    /// Which model suits this computer for each thing. What was measured here is worth more than what others measured, that more than our own catalogue, and that more than the size. It always says where it came from and how much was measured.
    static class Curator
    {
        internal const string Talk_ = Interview.Task, Screen = "usar"; internal static readonly string[] Tasks = { Talk_, Screen };
        internal static string Title(string task) { return task == Talk_ ? Lang.T("Conversar") : Lang.T("Usar o computador"); }
        internal const int Few = 20, Voices = 10; // less than this is little; how many people it takes to decide something
        internal const string Short = "conversa curta", Real = "uso de verdade";
        /// From the record of the tests (docs/MODELOS.md). Each has the fingerprint of the file: another file inherits nothing.
        internal static readonly Ruling[] Shelf = {
            new Ruling { Model = "fara-4b", Print = "aedd3e6ed707", Task = Screen, Test = "listas 15 a 29", Level = Ruling.Shelf, Done = 195, Of = 295, False = 42, Card = "6" },
            new Ruling { Model = "mage-4b", Print = "21bed9d46de0", Task = Screen, Test = "listas 30 a 48", Level = Ruling.Shelf, Done = 115, Of = 200, False = 39, Card = "6" },
            new Ruling { Model = "qwen3.5-4b", Print = "217002fa8008", Task = Screen, Test = "lista 14", Level = Ruling.Shelf, Done = 9, Of = 20, False = 7, Card = "6" } };
        /// Written with each release, from what people sent. Nothing yet: while it is empty, nothing is said of the community.
        internal static Voice[] Crowd = { };
        static readonly int[] Sizes = { 4, 6, 8, 12, 16, 24 };
        /// A card of 5.9 GB is one of 6. Under 3.6 it is as if there was none.
        internal static int Size(double video) { int s = 0; foreach (int x in Sizes) if (video >= x * .92) s = x; return s; }
        /// From here on it is offered as good.
        static double Bar(string task) { return task == Talk_ ? 5 / 6.0 : .5; }

        /// Everything known of this model in this task. Tests of other versions, and of other files, do not come.
        internal static List<Ruling> Of(Gguf g, string task, double video, List<Exam_> mine)
        {
            string print = Interview.Print(g); List<Ruling> l = new List<Ruling>(); foreach (Exam_ e in mine) if (e.Model == g.Id && e.Print == print && e.Task == task && e.Of > 0 && (task != Talk_ || Interview.Whole(e) || e.Test == Short)) l.Add(new Ruling { Model = g.Id, Print = print, Task = task, Test = e.Test, Level = Ruling.Mine, Done = e.Done, Of = e.Of, False = e.False, Poor = e.Test == Short && e.Done * 6 < e.Of * 5 });
            int size = Size(video), people = 0, done = 0, of = 0, raters = 0; double sum = 0; Voice near = null; foreach (Voice v in Crowd) if (v.Model == g.Id && v.Task == task) { if (v.Gb == size) near = v; people += v.People; done += v.Done; of += v.Of; raters += v.Raters; sum += v.Mean * v.Raters; }
            if (near != null && near.People >= Voices && near.Of > 0) l.Add(new Ruling { Model = g.Id, Task = task, Test = "comunidade", Level = Ruling.Crowd, Done = near.Done, Of = near.Of, People = near.People, Card = size.ToString() });
            else if (people >= Voices && of > 0) l.Add(new Ruling { Model = g.Id, Task = task, Test = "comunidade", Level = Ruling.Crowd, Done = done, Of = of, People = people });
            else { bool same = near != null && near.Raters >= Voices; if (same) { raters = near.Raters; sum = near.Mean * near.Raters; } if (raters >= Voices) l.Add(new Ruling { Model = g.Id, Task = task, Test = "notas", Level = Ruling.Crowd, Done = (int)Math.Round((sum / raters - 1) / 4 * raters), Of = raters, People = raters, Stars = true, Mean = sum / raters, Card = same ? size.ToString() : null }); }
            foreach (Ruling p in Shelf) if (p.Model == g.Id && p.Task == task && p.Print == print) l.Add(p); return l;
        }
        /// The one that decides: the nearest to here, and of those the one with most asked.
        internal static Ruling Best(List<Ruling> l) { Ruling b = null; foreach (Ruling p in l) if (b == null || p.Level > b.Level || p.Level == b.Level && p.Of > b.Of) b = p; return b; }
        /// 2 proved good, 1 not known enough, 0 proved bad.
        internal static int Class(Ruling p, string task) { if (p == null) return 1; if (p.Poor) return 0; double bar = p.Stars ? .5 : Bar(task); if (p.Of < Few && !p.Stars) return p.High < bar ? 0 : 1; return p.Rate >= bar ? 2 : 0; }

        /// The model, why, and what decided. Next: one that was seen doing well elsewhere and was not measured here. To: another whose difference to this one may still be luck.
        internal sealed class Choice { internal Gguf G, Next, To; internal Ruling By; internal string Why; }
        sealed class Seat { internal Gguf G; internal Ruling By; internal int Class, Fit; internal bool Here; }
        /// mine: what was measured in this computer. calm: the AI works on the processor. have: is it already here? here: the ones that are, with the speed they had.
        internal static Choice Advise(string task, double video, double ram, long free, bool calm, List<Exam_> mine, List<Gguf> here)
        {
            if (calm) video = 0; List<Gguf> all = new List<Gguf>(Gguf.Shelf_), own = here ?? new List<Gguf>(); foreach (Gguf g in own) { Gguf x = g; int at = all.FindIndex(delegate(Gguf y) { return y.Id == x.Id; }); if (at >= 0) all[at] = g; else all.Add(g); }
            List<Seat> l = new List<Seat>(); foreach (Gguf g in all)
            {
                bool has = own.Contains(g); int fit = Gguf.Fit(g.Bytes, video, ram); if (fit == 2 || !has && g.Bytes + Gguf.Spare > free || has && g.Speed > 0 && g.Speed < Gguf.Reads) continue; /* measured here, slower than reading: it is not an answer */ Seat s = new Seat { G = g, Fit = fit, Here = has }; s.By = Best(Of(g, task, video, mine ?? new List<Exam_>())); s.Class = Class(s.By, task);
                if (s.By == null && task == Talk_ && (Native.Trained.Contains(g.Id) || g.Id.StartsWith("fara"))) s.Class = 0; /* made for the screen: until somebody measures it, it does not talk */ l.Add(s);
            }
            if (l.Count == 0) return null; bool fits = l.Exists(delegate(Seat s) { return s.Fit == 0; }); if (fits) l.RemoveAll(delegate(Seat s) { return s.Fit != 0; });
            else { List<Seat> seen = l.FindAll(delegate(Seat s) { return s.Here && s.G.Speed >= Gguf.Reads && s.By != null && s.By.Level == Ruling.Mine && s.Class == 2; }); if (seen.Count > 0) l = seen; else { l.Sort(delegate(Seat a, Seat b) { return a.G.Bytes.CompareTo(b.G.Bytes); }); l.RemoveRange(1, l.Count - 1); } } // out of the card only the lightest answers in time, unless another one was seen doing it here
            l.Sort(delegate(Seat a, Seat b)
            {
                int c = b.Class.CompareTo(a.Class); if (c == 0) c = Level(b).CompareTo(Level(a)); if (c == 0 && a.By != null) c = b.By.Low.CompareTo(a.By.Low); if (c == 0) c = Weight(b.G).CompareTo(Weight(a.G)); return c == 0 ? string.CompareOrdinal(a.G.Id, b.G.Id) : c;
            });
            Seat pick = l[0]; if (!pick.Here) foreach (Seat s in l) if (s.Here && Tied(l[0], s)) { pick = s; break; } // nobody downloads gigabytes for a difference that may be luck
            Seat rival = l.Find(delegate(Seat s) { return s != pick && Tied(pick, s); }), next = l.Find(delegate(Seat s) { return s != pick && s.Class == 2 && s.By.Level < Ruling.Mine && (Level(pick) < Ruling.Mine || s.By.Low > pick.By.Low); });
            Choice r = new Choice { G = pick.G, By = pick.By, To = rival == null ? null : rival.G, Next = next == null ? null : next.G }; r.Why = (pick.By != null ? Said(pick.By) : calm ? Lang.T("A IA está no processador deste computador, e esta é a mais leve. Ninguém mediu ainda.") : !fits ? Lang.T("Nenhuma cabe inteira na placa, e esta é a mais leve. Ninguém mediu ainda.") : Lang.T("Ninguém mediu ainda para isso. É a mais completa que cabe na sua placa.")) + (rival == null ? "" : Lang.T(" A diferença para ") + rival.G.Name + Lang.T(" ainda pode ser sorte.")); return r;
        }
        static int Level(Seat s) { return s.By == null ? 0 : s.By.Level; } static double Weight(Gguf g) { return g.Bytes / 1e9 + (g.Sees ? 1.5 : 0); }
        static bool Tied(Seat a, Seat b) { return a.By != null && b.By != null && a.Class == b.Class && a.By.Level == b.By.Level && a.By.High >= b.By.Low && b.By.High >= a.By.Low; }
        /// Where it came from and with how much.
        internal static string Said(Ruling p)
        {
            string n = p.Done + Lang.T(" de ") + p.Of, few = p.Of < Few ? Lang.T(" É pouco: ainda pode mudar.") : ""; bool talk = p.Task == Talk_; if (p.Stars) return p.People + (p.Card == null ? Lang.T(" pessoas deram ") : Lang.T(" pessoas com placa parecida deram ")) + p.Mean.ToString("0.0", Lang.Culture) + Lang.T(" de 5. É nota de quem usou, e não medida.");
            if (p.Level == Ruling.Mine) return (talk ? Lang.T("Neste computador, acertou ") + n + Lang.T(" perguntas do teste.") : Lang.T("Neste computador, deu por feitos e conferidos ") + n + Lang.T(" pedidos seus.")) + few;
            if (p.Level == Ruling.Crowd) return Lang.T("Em ") + p.People + (p.Card == null ? Lang.T(" computadores de outras pessoas, ") : Lang.T(" computadores com placa parecida, ")) + (talk ? Lang.T("acertou ") : Lang.T("terminou ")) + n + "." + few;
            return (talk ? Lang.T("No nosso teste, acertou ") + n + Lang.T(" perguntas") : Lang.T("No nosso teste, terminou ") + n + Lang.T(" pedidos")) + (p.Card == null ? "." : Lang.T(", numa placa de ") + p.Card + " GB.") + few + (p.False > 0 ? Lang.T(" Em ") + p.False + Lang.T(" disse que terminou sem ter terminado.") : "");
        }
        /// What was measured in this computer: the long test, the short one, and the requests of the person.
        internal static List<Exam_> Mine(List<Gguf> here) { List<Exam_> l = new List<Exam_>(Interview.Box.Now.All); foreach (Gguf g in here) { Spoke_ s = Fluent.Of(new Place(Motor.Id, g.Id)); if (s != null && s.Of > 0) l.Add(new Exam_ { Model = g.Id, Print = Interview.Print(g), Task = Talk_, Test = Short, Done = s.Right, Of = s.Of }); } return l; }
        /// A request of the person came to an end with a model of this computer: did the program see it done? Only how many, never what was asked.
        internal static void Did(Gguf g, bool seen)
        {
            if (g == null) return; string print = Interview.Print(g); Interview.Box.Edit(delegate(Exams all) { all.All.RemoveAll(delegate(Exam_ x) { return x.Model == g.Id && x.Test == Real && x.Print != print; }); Exam_ e = all.All.Find(delegate(Exam_ x) { return x.Model == g.Id && x.Test == Real; }); if (e == null) all.All.Add(e = new Exam_ { Model = g.Id, Print = print, Task = Screen, Test = Real }); e.Of++; if (seen) e.Done++; if (e.Of > 200) { e.Of /= 2; e.Done /= 2; } /* the recent ones weigh more */ e.At = Store.Stamp(DateTime.Now); });
        }
    }
}
