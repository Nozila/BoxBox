using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// A measurement of the agent that was written down while it ran, read again to be watched. One JSON in each line, only of screens invented by the project.
    /// Nothing here thinks or measures: it reads a file, also while the file still grows.
    public sealed class Rerun
    {
        /// Kind says what it is; Mark, whether it is on.
        public sealed class Thing { public string Kind = "", Name = "", Value = "", Mark = ""; public bool On { get { return Mark != "" && !Mark.StartsWith("des", StringComparison.Ordinal); } } }
        public sealed class Screen { public string App = "", Title = ""; public readonly List<Thing> All = new List<Thing>(); }
        /// Before: the screen it was looking at. Hit: which thing it touched, -1 when none. Asked: an AI was asked before it. Took: since the step before, thinking included.
        public sealed class Move { public double At, Took; public string Verb = "", Say = "", Thought = ""; public bool Asked; public int Hit = -1; public Screen Before; }
        /// End: null while nobody wrote how it ended; "certo", "errado", "quase" (got there and did not say so) or "falso" (said it was ready and it was not).
        public sealed class Round { public int N; public string Request, End, Said = ""; public double Took, Last; public Screen First, After; public readonly List<Move> Moves = new List<Move>(); }

        internal const string Kind = "medicao", Sure = "inventadas", Pattern = "medicao-*.jsonl"; const long Most = 64L << 20;
        public string File_, List_ = "", Model = "", Shut; public DateTime When, Touched; public int Total, Bad; public bool Known, Strange, Closed; public readonly List<Round> Rounds = new List<Round>(); // Bad: lines that could not be read; Strange: it does not begin as a recording of invented screens; Shut: why it does not open now
        long read, size;

        /// Nothing written for this long and no end: whoever was measuring is gone. A request has one minute, and a refused one rests for half.
        internal static readonly TimeSpan Quiet = TimeSpan.FromMinutes(2);
        public bool Going(DateTime now) { return !Closed && !Strange && now - Touched < Quiet; }
        /// No first line and nobody writing, or a first line of something else.
        public bool Broken(DateTime now) { return Strange || !Known && Shut == null && !Going(now); }
        public int Count(params string[] ends) { int n = 0; foreach (Round r in Rounds) if (Array.IndexOf(ends, r.End) >= 0) n++; return n; }
        /// How a request is now. "agora", "parado" the measurement stopped in the middle of it, "fora" the AI did not answer and it does not count.
        public string State(Round r, DateTime now) { return r.End ?? (r != Rounds[Rounds.Count - 1] || Closed ? "fora" : Going(now) ? "agora" : "parado"); }

        // ---- reading
        static double Num(object o, string name) { object v = Ai.Get(o, name); if (v == null || v is string || v is bool) return 0; try { double d = Convert.ToDouble(v, CultureInfo.InvariantCulture); return double.IsNaN(d) || double.IsInfinity(d) ? 0 : d; } catch (InvalidCastException) { return 0; } catch (FormatException) { return 0; } catch (OverflowException) { return 0; } }
        static int Whole(object o, string name) { return (int)Math.Max(-1, Math.Min(1000000, Num(o, name))); }
        static string Text_(object o, string name) { return Spot.Short(Ai.Get(o, name) as string, 2000); }
        static Screen Seen(object o)
        {
            Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null) return null; Screen s = new Screen { App = Text_(d, "app"), Title = Text_(d, "titulo") }; foreach (object x in Ai.List(Ai.Get(d, "itens"))) if (s.All.Count < 400) s.All.Add(new Thing { Kind = Text_(x, "k"), Name = Text_(x, "n"), Value = Text_(x, "v"), Mark = Text_(x, "m") }); return s;
        }
        /// The one that is being written about. When the line that began it is lost, it still shows, without the words of the request.
        Round Of(int n) { Round r = Rounds.Count == 0 ? null : Rounds[Rounds.Count - 1]; if (r == null || r.N != n || r.End != null) { r = new Round { N = n }; Rounds.Add(r); } return r; }
        /// Whole lines, in order.
        internal void Feed(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string l = raw.Trim().TrimStart('\uFEFF'); if (l == "" || Strange) continue; Dictionary<string, object> d; try { d = Ai.Json(l); } catch (AiError) { d = null; } string q = d == null ? "" : Text_(d, "q");
                if (!Known) { DateTime at; if (q != Kind || Text_(d, "telas") != Sure) { Strange = true; return; } Known = true; List_ = Text_(d, "lista"); Model = Text_(d, "modelo"); Total = Math.Max(0, Whole(d, "total")); if (DateTime.TryParseExact(Text_(d, "em"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) When = at; continue; }
                Screen see = Seen(Ai.Get(d, "tela")); double t = Math.Max(0, Num(d, "t")); int n = Whole(d, "n"); if (q == "pedido" && see != null) { Rounds.Add(new Round { N = n, Request = Text_(d, "pedido"), First = see }); continue; }
                if (q == "passo" && see != null) { Round r = Of(n); Move m = new Move { At = t, Took = Math.Max(0, t - r.Last), Verb = Text_(d, "verbo"), Say = Text_(d, "diz"), Thought = Text_(d, "pensou"), Asked = Ai.Yes(d, "ia"), Hit = Whole(d, "alvo"), Before = see }; if (m.Hit >= see.All.Count) m.Hit = -1; if (r.First == null) r.First = see; r.Last = t; r.Moves.Add(m); continue; }
                if (q == "fim" && see != null) { string end = Text_(d, "fim"); if (Array.IndexOf(new string[] { "certo", "errado", "quase", "falso" }, end) < 0) { Bad++; continue; } Round r = Of(n); r.End = end; r.Said = Text_(d, "disse"); r.Took = t; r.After = see; if (r.First == null) r.First = see; continue; }
                if (q == "acabou") { Closed = true; continue; } Bad++;
            }
        }
        /// Reads what was written since the last time. true when something is different.
        public bool More()
        {
            string was = Shut; try
            {
                using (FileStream f = new FileStream(File_, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    Shut = null; if (f.Length < read) { Rounds.Clear(); read = 0; Bad = 0; Known = Strange = Closed = false; } if (f.Length > Most) { Shut = Lang.T("O arquivo é grande demais para ser uma medição."); return was != Shut; }
                    size = f.Length; Touched = File.GetLastWriteTime(File_); if (size == read) return was != null; byte[] b = new byte[size - read]; f.Position = read; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k;
                    int end = Array.LastIndexOf(b, (byte)10, Math.Max(0, n - 1)); if (n == 0 || end < 0) return was != null; Feed(Encoding.UTF8.GetString(b, 0, end + 1)); read += end + 1; return true; // the last line may still be on its way
                }
            }
            catch (FileNotFoundException) { Shut = Lang.T("O arquivo desta medição não está mais na pasta."); } catch (DirectoryNotFoundException) { Shut = Lang.T("O arquivo desta medição não está mais na pasta."); } catch (UnauthorizedAccessException) { Shut = Lang.T("O Windows não deixou abrir o arquivo ") + Path.GetFileName(File_) + "."; } catch (IOException) { Shut = Lang.T("Não consegui ler o arquivo ") + Path.GetFileName(File_) + "."; }
            return was != Shut;
        }
        public static Rerun Open(string file) { Rerun r = new Rerun { File_ = file }; r.More(); if (r.When == DateTime.MinValue) r.When = r.Touched; return r; }

        // ---- the folder
        internal const string Home = "medicoes", Choice = "medicoes.txt";
        /// Where the recordings are: the folder the person chose, or the one beside the program.
        public static string Where(string folder, out bool chosen)
        {
            chosen = false; try { string s = File.ReadAllText(Path.Combine(folder, Choice)).Trim(); if (s != "" && Path.IsPathRooted(s)) { chosen = true; return s; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return Path.Combine(folder, Home);
        }
        public static bool Choose(string folder, string where) { try { File.WriteAllText(Path.Combine(folder, Choice), where, new UTF8Encoding(false)); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// Back to the folder beside the program.
        public static bool Forget(string folder) { try { File.Delete(Path.Combine(folder, Choice)); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// One cheap look, without opening any file: is there something to watch, or was a folder chosen? A folder that is there and does not open counts, so that the page can say why.
        public static bool Any(string folder)
        {
            bool chosen; string at = Where(folder, out chosen); if (chosen) return true; if (!Directory.Exists(at)) return false; try { foreach (string f in Directory.EnumerateFiles(at, Pattern)) return true; return false; } catch (DirectoryNotFoundException) { return false; } catch (UnauthorizedAccessException) { return true; } catch (IOException) { return true; }
        }
        /// The newest first, forty at most. had: the ones already read, used again when the file is the same. open: the one on the screen, which keeps being read there and is not touched here. shut: why the folder does not open.
        public static List<Rerun> All(string folder, List<Rerun> had, Rerun open, out string shut)
        {
            bool chosen; string at = Where(folder, out chosen); List<Rerun> l = new List<Rerun>(); shut = null; try
            {
                DirectoryInfo d = new DirectoryInfo(at); if (!d.Exists) { if (chosen) shut = Lang.T("A pasta escolhida não está mais lá."); return l; } List<FileInfo> f = new List<FileInfo>(d.GetFiles(Pattern)); f.Sort(delegate(FileInfo a, FileInfo b) { int c = b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); return c != 0 ? c : string.CompareOrdinal(b.Name, a.Name); });
                for (int i = 0; i < f.Count && i < 40; i++) { FileInfo x = f[i]; if (open != null && open.File_ == x.FullName) { l.Add(open); continue; } Rerun old = had == null ? null : had.Find(delegate(Rerun r) { return r.File_ == x.FullName && r.size == x.Length && r.Shut == null; }); l.Add(old ?? Open(x.FullName)); }
            }
            catch (UnauthorizedAccessException) { shut = Lang.T("O Windows não deixou ler a pasta das medições."); } catch (System.Security.SecurityException) { shut = Lang.T("O Windows não deixou ler a pasta das medições."); } catch (IOException) { shut = Lang.T("Não consegui ler a pasta das medições."); } return l;
        }
    }

    /// Where the person is in a recording, and how it moves on by itself. Each step has two moments: looking at the screen, and touching it.
    public sealed class Projector
    {
        public int Round, Step; public bool Touched, On, Tip; public double Speed = 2; double left; // Step equal to the number of steps: the end. Tip: always at the newest thing of a measurement that is running
        const double Hold = 1400, Pause = 2600;
        static int Top(Rerun.Round r) { return r.End != null || r.Moves.Count == 0 ? r.Moves.Count : r.Moves.Count - 1; }
        Rerun.Round At(Rerun f) { return f == null || f.Rounds.Count == 0 ? null : f.Rounds[Round = Math.Max(0, Math.Min(Round, f.Rounds.Count - 1))]; }
        /// Everything that is not the end has a step in front of it.
        public Rerun.Move Move(Rerun f) { Rerun.Round r = At(f); if (r == null) return null; Step = Math.Max(0, Math.Min(Step, r.Moves.Count)); return Step < r.Moves.Count ? r.Moves[Step] : null; }
        public bool Ended(Rerun f) { Rerun.Round r = At(f); return r != null && Move(f) == null && r.End != null; }
        void Rest(Rerun.Round r) { left = Step >= r.Moves.Count ? Pause : Touched ? Hold : Math.Max(300, r.Moves[Step].Took * 1000); }
        public void Go(Rerun f, int round, int step, bool touched) { Tip = false; Round = round; Step = step; Touched = touched; Rerun.Round r = At(f); if (r == null) return; Step = Math.Max(0, Math.Min(Step, Top(r))); if (Step >= r.Moves.Count) Touched = false; Rest(r); }
        public bool CanBack(Rerun f) { return At(f) != null && (Step > 0 || Touched); }
        public bool CanNext(Rerun f) { Rerun.Round r = At(f); return r != null && (Step < Top(r) || !Touched && Step < r.Moves.Count); }
        public void Back(Rerun f) { On = false; if (!CanBack(f)) return; if (Step > 0) Go(f, Round, Step - 1, true); else Go(f, Round, 0, false); }
        public void Next(Rerun f) { On = false; if (!CanNext(f)) return; if (!Touched && Move(f) != null) Go(f, Round, Step, true); else Go(f, Round, Step + 1, true); }
        /// To what is happening now.
        public void Newest(Rerun f) { if (f == null || f.Rounds.Count == 0) { Tip = true; return; } Rerun.Round r = f.Rounds[f.Rounds.Count - 1]; Go(f, f.Rounds.Count - 1, Top(r), true); On = false; Tip = true; }
        bool Last(Rerun f) { return !CanNext(f) && Round >= f.Rounds.Count - 1; }
        /// Pressed at the very end, it begins that request again.
        public void Toggle(Rerun f, DateTime now) { if (On) { On = false; return; } if (At(f) == null) return; Tip = false; if (Last(f) && !f.Going(now)) Go(f, Round, 0, false); else Rest(At(f)); On = true; }
        /// Time went by. true when what is shown changed. At the end of one request it goes on to the next; at the end of a measurement that is running, it waits.
        public bool Tick(Rerun f, double ms, DateTime now)
        {
            if (!On) return false; Rerun.Round r = At(f); if (r == null) { On = false; return true; } left -= ms * Speed; if (left > 0) return false;
            if (CanNext(f)) { if (!Touched && Move(f) != null) Touched = true; else { Step++; Touched = false; } Rest(r); return true; } if (Round < f.Rounds.Count - 1) { Round++; Step = 0; Touched = false; Rest(f.Rounds[Round]); return true; }
            left = 0; if (f.Going(now)) return false; On = false; return true;
        }
    }
}
