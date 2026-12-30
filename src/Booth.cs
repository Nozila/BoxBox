using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// Decides when the recorder works: only with the game open, only what was turned on, and never against a chip that is failing. Opening and closing happen away from the window, one at a time.
    sealed class Booth : IDisposable
    {
        readonly IStudio studio; readonly string scratch; readonly Action<string> tell; readonly object work = new object(); Deck_ tape; TapeSetup set = new TapeSetup(); int process, refused; string game = "", problem, made; volatile bool over; long used; readonly TapeCost cost = new TapeCost(); string costOf; double cpu; TimeSpan cpuWas; readonly Stopwatch clock = Stopwatch.StartNew(); long cpuAt, looked = -1000; bool front;
        readonly Trial trial = new Trial(); EaseBook book = new EaseBook(null); volatile EaseNote note; EaseNote shownNote; Deck_ weighed; long tallyAt, dropped, pressed; internal Func<long> Now; public string Memo { set { book = new EaseBook(value); } } internal int Every { get { Deck_ t = tape; return t == null ? 1 : t.Every; } }
        public Func<bool> Front = delegate { return false; }; public Func<int> Falls = delegate { return 0; }; public Func<int, IntPtr> Window = Main; internal Func<string, long[]> Disk = Free; internal Func<long> Ram = FreeRam;
        public Booth(IStudio s, string scratch, Action<string> tell) { studio = s; this.scratch = scratch; this.tell = tell; }
        static IntPtr Main(int id) { try { using (Process p = Process.GetProcessById(id)) return p.MainWindowHandle; } catch (ArgumentException) { return IntPtr.Zero; } catch (InvalidOperationException) { return IntPtr.Zero; } }
        static long[] Free(string folder) { try { DriveInfo d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))); return new long[] { d.AvailableFreeSpace, d.TotalSize }; } catch (IOException) { } catch (ArgumentException) { } catch (UnauthorizedAccessException) { } return new long[] { long.MaxValue, 0 }; }
        [StructLayout(LayoutKind.Sequential)] sealed class Memory { public int Size = 64, Load; public long All, Free, a, b, c, d, e; } [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In, Out] Memory m); static long FreeRam() { Memory m = new Memory(); return GlobalMemoryStatusEx(m) ? m.Free : 0; }
        /// Every time something changes: the settings, or the game that is open. id: 0 without a game.
        public void Apply(TapeSetup s, int id, string name)
        {
            bool other = id != process || Sign(s) != Sign(set); set = s.Twin(); process = id; game = name ?? ""; Thread.MemoryBarrier(); /* one that is opening right now sees the new choices, or is seen here */ Deck_ t = tape; if (t != null) { t.Loud(s); if (!Heard(s)) t.Hush(); } if (id == 0 || other) refused = 0; if (other) { problem = null; Later(delegate { if (Stale && (process == 0 || !tape.Rolling)) Close(); Settle(); }); }
        }
        /// Was the microphone asked for?
        static bool Heard(TapeSetup s) { return s.Own && s.Mic; }
        /// Is what is open different from what is asked for now?
        bool Stale { get { return tape != null && made != process + Sign(set); } }
        static string Sign(TapeSetup s) { return s.Own + "|" + s.Replay + "|" + s.Seconds + "|" + s.Height + "|" + s.Fps + "|" + s.Quality + "|" + s.Sound + "|" + s.Mic + "|" + s.Apart + "|" + s.Codec + s.Hdr + "|" + s.Anyway + s.Firm; }
        void Later(Action a) { ThreadPool.QueueUserWorkItem(delegate { lock (work) { if (over) return; try { a(); } catch (Exception e) { refused = process; /* not tried again every second */ problem = Lang.T("O gravador parou com um erro: ") + e.GetType().Name + "."; tell(problem); } } }); }
        /// The game in front, asked at most ten times a second.
        bool Ahead() { long now = clock.ElapsedMilliseconds; if (now - Interlocked.Read(ref looked) > 100) { Interlocked.Exchange(ref looked, now); front = Front(); } return front; }
        void Settle() { if (tape == null && set.Own && set.Replay && process != 0 && refused != process && Ahead()) Start(); }
        bool Start()
        {
            TapeSetup s = set; int id = process; Deck_ t = new Deck_(studio); t.Front = Ahead; string home = s.Home; used = Reels.Used(home); t.Room = delegate(long now) { long[] d = Disk(home); return Reels.Full(used, now, set.MostGb, d[0], d[1]); }; t.Allow = delegate(ILens l) { return !set.Anyway && l.Chip.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 && Falls() > 0 ? Lang.T("A placa de vídeo caiu nos últimos dias, então não gravo com ela. Dá para mudar isso em Jogos, Galeria.") : null; };
            EaseNote mark = null; string at = game; t.Ease = delegate(ILens l) { mark = book.Find(at + "|" + l.Chip + "|" + l.Wide + "x" + l.High + "|" + l.Rate + l.Hdr + "|" + s.Height + "|" + s.Fps + "|" + s.Quality + "|" + s.Codec + s.Hdr, DateTime.Now); return s.Firm ? 0 : mark.Ease; };
            t.Ended = delegate(string why) { problem = why; tell(why); ThreadPool.QueueUserWorkItem(delegate { lock (work) { if (tape == t) { refused = process; tape = null; } t.Dispose(); } }); };
            try { t.Open(s, Window(id), id, Ram(), scratch); } catch (TapeTrouble e) { refused = process; problem = e.Message; tell(e.Message); return false; } catch (COMException e) { refused = process; problem = Lang.T("O Windows não deixou gravar. ") + e.Message; tell(problem); return false; } problem = t.SoundProblem; trial.Clear(); note = shownNote = mark; tape = t; made = id + Sign(s); Thread.MemoryBarrier(); if (!Heard(set)) t.Hush(); t.Run(); return true;
        }
        void Close() { Deck_ t = tape; tape = null; if (t == null) return; string file = t.Cut(); t.Dispose(); if (file != null) tell(Saved(file)); }
        static string Saved(string file) { long n = 0; try { n = new FileInfo(file).Length; } catch (IOException) { } return Lang.T("Vídeo salvo: ") + Path.GetFileName(file) + ", " + Drawer.Size(n) + "."; }
        /// The orders of the shortcuts, of the window and of the conversation. The answer comes later, by tell.
        public void Do(int what) { Later(delegate { string say = Work(what); if (say != null) tell(say); }); }
        internal string Work(int what)
        {
            if (process == 0) return Lang.T("Abra um jogo primeiro. A gravação é do jogo que está rodando."); string home = set.Home; bool rolling = tape != null && tape.Rolling; if ((what == Clip.Stop || what == Clip.Pause || what == Clip.Hold || what == Clip.Go) && !rolling) return Lang.T("Não estou gravando nada agora.");
            try
            {
                if (what == Clip.Photo) return Photo(Reels.Name(home, game, DateTime.Now, ".png")); long[] d = Disk(home); if (!rolling) { string full = Reels.Full(Reels.Used(home), 0, set.MostGb, d[0], d[1]); if (full != null) return full; }
                if (what == Clip.Last) { if (!set.Replay) return Lang.T("A repetição está desligada. Ligue em Jogos, Galeria, e ela passa a guardar os últimos instantes."); if (tape == null) return problem ?? Lang.T("A repetição ainda não começou. Ela começa com o jogo na frente."); int held = Math.Min(tape.Held, set.Seconds); string f = tape.Keep(Reels.Name(home, game, DateTime.Now, ".mp4"), set.Seconds); return f == null ? Lang.T("Ainda não há nada guardado.") : Lang.T("Salvei os últimos ") + Span(held) + "."; }
                if (what == Clip.Pause || what == Clip.Hold || what == Clip.Go) { bool halt = what == Clip.Pause ? !tape.Halted : what == Clip.Hold; if (halt == tape.Halted) return halt ? Lang.T("A gravação já está em pausa.") : Lang.T("A gravação não está em pausa."); tape.Halted = halt; return halt ? Lang.T("Gravação em pausa. O vídeo continua no mesmo arquivo quando você voltar.") : Lang.T("Gravando de novo, no mesmo vídeo."); }
                if (rolling) { string f = tape.Cut(); string say = f == null ? Lang.T("Não havia nada para guardar.") : Saved(f); if (!set.Replay || Stale) { Close(); Settle(); } /* what was changed during the recording begins to count now */ return say; } if (Stale) Close(); if (tape == null && !Start()) return null; tape.Every = 1; tape.Roll(Reels.Name(home, game, DateTime.Now, ".mp4")); return Lang.T("Gravando ") + game + "." + (tape.SoundProblem == null ? "" : " " + tape.SoundProblem);
            }
            catch (TapeTrouble e) { return e.Message; } catch (IOException e) { return Lang.T("Não consegui escrever na pasta das gravações: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou escrever na pasta das gravações."); } catch (ExternalException) { return Lang.T("O Windows não conseguiu guardar a imagem."); }
        }
        internal static string Span(int s) { return s < 120 ? s + Lang.T(" segundos") : s / 60 + Lang.T(" minutos"); }
        string Photo(string file) { if (!Ahead()) return Lang.T("O jogo não está na frente, então não tirei a foto."); if (tape != null) { if (!tape.Ask(delegate(ILens l) { studio.Photo(l, file); }, 3000)) return Lang.T("A tela não mandou nenhuma imagem."); } else using (ILens l = studio.Lens(Window(process))) studio.Photo(l, file); return Lang.T("Foto salva: ") + Path.GetFileName(file) + "."; }
        /// Once per reading, with the game in front: is the chip keeping up, and what does the recorder take from the game? When it is too much, it gets lighter by itself. A file being written is never closed for this: until it ends, only fewer pictures go in.
        void Weigh(Deck_ t, double fps, bool ahead)
        {
            EaseNote e = note; if (e == null || t.Plan == null) return; long ms = Now == null ? clock.ElapsedMilliseconds : Now(); bool calm = ahead && !t.Halted && !t.Resting;
            if (!calm || weighed != t) { weighed = t; tallyAt = ms; dropped = t.Dropped; pressed = t.Pressed; }
            else if (ms - tallyAt >= 30000) { long d = t.Dropped - dropped, p = (t.Pressed - pressed) * t.Every; bool late = d + p >= t.Plan.Fps * 10 && d > (d + p) * .05; tallyAt = ms; dropped = t.Dropped; pressed = t.Pressed; if (late && !set.Firm) { if (t.Rolling) { if (t.Every < 4) t.Every *= 2; } else if (Relieve(t, e, true)) return; } }
            if (t.Rolling) { trial.Break(); return; } if (e.Measured || !calm || !set.Replay || fps <= 0) { trial.Break(); t.Every = 1; return; }
            trial.Add(fps, ms); t.Every = trial.Light ? 2 : 1; if (!trial.Done) return; e.Lost = trial.Lost; e.Margin = trial.Margin; e.Measured = true; e.When = DateTime.Now; if (trial.Dear && !set.Firm && Relieve(t, e, false)) return; book.Put(e);
        }
        /// One step lighter, kept for the next times in this game. False when there is nothing left to take away.
        bool Relieve(Deck_ t, EaseNote e, bool late)
        {
            int to = t.Plan.Lighter(); if (to < 0) return false; if (e.Ease == 0) e.Was = late ? 0 : e.Lost; e.Late = late; e.Ease = to; e.Measured = false; e.When = DateTime.Now; book.Put(e); note = null; // nothing is measured until the new one is open
            Later(delegate { if (tape != t) return; if (t.Rolling) { note = e; return; } Close(); Settle(); tell(Lang.T("Deixei a gravação mais leve neste jogo, para não tirar quadros dele.")); }); return true;
        }
        static string Eased(EaseNote e) { return e.Ease == 0 ? null : e.Late ? Lang.T("Mais leve por minha conta neste jogo: a placa não dava conta de todas as imagens.") : string.Format(Lang.T("Mais leve por minha conta neste jogo: do jeito escolhido, custava cerca de {0}% dos quadros."), Math.Max(1, Math.Round(e.Was)).ToString("0", Lang.Culture)); }
        string Costs() { EaseNote e = shownNote; if (!set.Replay || e == null) return cost.Say(); if (e.Measured) return Trial.Say(e.Lost, e.Margin); return string.Format(Lang.T("Medindo, {0} de até {1} comparações. Enquanto isso, a repetição alterna entre todas as imagens e metade delas."), trial.Pairs, Trial.Most); }
        /// Once per reading: what the window shows, and what recording is costing.
        public TapeState Look(double fps, string key)
        {
            Deck_ t = tape; if (t == null && set.Own && set.Replay && process != 0 && refused != process) Later(Settle); if (!set.Own) return null; if (key != costOf) { cost.Clear(); costOf = key; } if (key != null) game = key; bool ahead = process != 0 && Ahead(); if (ahead) cost.Add(t != null && !t.Halted, fps);
            if (t != null) Weigh(t, fps, ahead); long now = clock.ElapsedMilliseconds; if (now - cpuAt >= 900) using (Process p = Process.GetCurrentProcess()) { TimeSpan c = p.TotalProcessorTime; cpu = 100 * (c - cpuWas).TotalMilliseconds / Math.Max(1, now - cpuAt) / Environment.ProcessorCount; cpuWas = c; cpuAt = now; }
            TapeState s = new TapeState(); s.Problem = problem; s.Cost = process == 0 ? null : Costs(); if (t == null || t.Plan == null) return s; s.On = true; s.Rolling = t.Rolling; s.Resting = t.Resting; s.Halted = t.Halted; s.Seconds = t.Rolled; s.Held = set.Replay ? t.Held : 0; s.Coder = t.Coder; s.Hardware = t.Hardware; s.Shape = t.Plan.Say(); s.Eased = shownNote == null || set.Firm ? null : Eased(shownNote); s.Each = Math.Round(t.Each, 2); s.Cpu = Math.Round(cpu, 1); s.Dropped = t.Pressed == 0 ? 0 : Math.Round(100.0 * t.Dropped / (t.Dropped + t.Pressed), 2); return s;
        }
        /// Waits for what was asked. Only the tests and the end of the program need it.
        internal void Rest() { lock (work) { } }
        public void Dispose() { over = true; if (System.Threading.Monitor.TryEnter(work, 6000)) try { if (tape != null) { tape.Dispose(); tape = null; } } finally { System.Threading.Monitor.Exit(work); } }
    }

    /// The light that says it is recording. It is always there while anything is being kept, the person can see it and the video cannot.
    sealed class Glim : NativeWindow, IDisposable
    {
        [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f); [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how); [DllImport("user32")] static extern IntPtr GetForegroundWindow(); bool shown; string drawn; public bool Shown { get { return shown; } }
        public Glim() { CreateParams p = new CreateParams(); p.Caption = Lang.T("Box Box gravando"); p.Style = unchecked((int)0x80000000); p.ExStyle = Overlay.Styles; CreateHandle(p); SetWindowDisplayAffinity(Handle, 0x11); } // left out of any copy of the screen
        public void Tick(TapeState s, int corner, bool front)
        {
            if (s == null || !s.On || !front) { if (shown) { shown = false; ShowWindow(Handle, 0); drawn = null; } return; } Rectangle screen = Screen.FromHandle(GetForegroundWindow()).Bounds; float k = Math.Max(.8f, screen.Height / 1080f); string now = s.Rolling + "|" + s.Halted + "|" + s.Seconds + "|" + corner + "|" + screen + "|" + (s.Rolling ? "" : "r"); if (now != drawn) { drawn = now; using (Bitmap b = Draw(s, k)) { int gap = (int)(14 * k); Strip.Put(Handle, b, new Rectangle(corner % 2 == 0 ? screen.X + gap : screen.Right - gap - b.Width, corner < 2 ? screen.Y + gap : screen.Bottom - gap - b.Height, b.Width, b.Height)); } } if (!shown) { shown = true; ShowWindow(Handle, 8); } SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
        /// Recording a file: a red dot and the time; paused, two bars and the time standing still. Only keeping the last seconds: a small ring, quieter.
        internal static Bitmap Draw(TapeState s, float k)
        {
            string t = s.Seconds / 3600 > 0 ? (s.Seconds / 3600) + ":" + (s.Seconds / 60 % 60).ToString("00") + ":" + (s.Seconds % 60).ToString("00") : (s.Seconds / 60).ToString("00") + ":" + (s.Seconds % 60).ToString("00"); float wide = s.Rolling ? s.Seconds >= 3600 ? 88 : 72 : 26, high = 26; Bitmap b = new Bitmap((int)Math.Ceiling(wide * k), (int)Math.Ceiling(high * k), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) { g.ScaleTransform(k, k); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; using (GraphicsPath p = Strip.Round(new RectangleF(.5f, .5f, wide - 1, high - 1), 12)) using (SolidBrush back = new SolidBrush(Color.FromArgb(s.Rolling ? 215 : 150, 18, 18, 18))) g.FillPath(back, p); if (s.Rolling) { using (SolidBrush red = new SolidBrush(Color.FromArgb(255, 72, 66))) if (s.Halted) { g.FillRectangle(red, 10.5f, 8.5f, 3, 9); g.FillRectangle(red, 15.5f, 8.5f, 3, 9); } else g.FillEllipse(red, 10, 8.5f, 9, 9); using (Font f = new Font(Strip.Strong, 13, GraphicsUnit.Pixel)) using (SolidBrush w = new SolidBrush(Color.White)) g.DrawString(t, f, w, 23, 4.5f); } else { using (Pen p = new Pen(Color.FromArgb(235, 235, 235), 1.8f)) g.DrawArc(p, 7.5f, 7.5f, 11, 11, -60, 300); using (SolidBrush w = new SolidBrush(Color.FromArgb(255, 72, 66))) g.FillEllipse(w, 11, 11, 4, 4); } } return b;
        }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } base.WndProc(ref m); }
        public void Dispose() { DestroyHandle(); }
    }
}
