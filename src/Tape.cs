using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// How the person wants the game to be recorded. Nothing here is on until the person turns it on.
    public sealed class TapeSetup
    {
        public bool Own { get; set; }      // the shortcuts of video and photo use this recorder; off, they use the one of Windows
        public bool Replay { get; set; }   // keeps the last seconds while a game is open, so that they can be saved after they happened
        public int Seconds { get; set; } public int Height { get; set; } public int Fps { get; set; } public int Quality { get; set; } // Height: lines of the picture, 0 = as the screen; Fps: 0 = as many as the screen shows; Quality 0 light, 1 good, 2 high
        public int Sound { get; set; } public bool Mic { get; set; } // 0 none, 1 only the game, 2 everything that comes out of the computer, 3 the game and the conversations; the microphone is only on when asked for
        public bool Apart { get; set; } public int LoudGame { get; set; } public int LoudTalk { get; set; } public int LoudRest { get; set; } public int LoudMic { get; set; } // Apart: besides the line with everything together, one for each sound; the others: percent of each one in the line with everything together
        public int Codec { get; set; } public bool Hdr { get; set; } public bool Hevc { get; set; } /* only read, from the settings of before there were three */ public string Folder { get; set; } public int MostGb { get; set; } public int Corner { get; set; } // Codec: 0 H.264, 1 HEVC, 2 AV1; Hdr: keep it when the screen has it; Folder: null = Videos; MostGb: how much the recordings may take, 0 = no limit of ours; Corner: where the red light is
        public bool Firm { get; set; }     // never lighter than what was chosen, even when it costs the game
        public bool Anyway { get; set; }   // record even with the graphics chip failing in the last days
        public static readonly int[] Lengths = { 15, 30, 60, 120, 300, 600, 1200 }, Heights = { 0, 1440, 1080, 720 }, Rates = { 30, 60, 120, 240, 0 }, Rooms = { 10, 25, 50, 100, 250, 500, 1000, 0 };
        public TapeSetup() { Seconds = 60; Fps = 60; Quality = 1; Sound = 1; MostGb = 50; Corner = 1; Apart = true; LoudGame = LoudTalk = LoudRest = LoudMic = 100; }
        /// A copy that does not change when the person moves something in the window.
        public TapeSetup Twin() { return (TapeSetup)MemberwiseClone(); }
        static int Percent(int v) { return Math.Max(0, Math.Min(200, v)); }
        /// How many lines of sound the file has.
        public int Lines() { int n = (Sound == 0 ? 0 : Sound == 1 ? 1 : 2) + (Mic ? 1 : 0); return n < 2 ? n : Apart ? n + 1 : 1; }
        static int In(int[] l, int v, int none) { return Array.IndexOf(l, v) >= 0 ? v : none; }
        public void Repair() { if (Hevc) { if (Codec == 0) Codec = 1; Hevc = false; } Codec = Math.Max(0, Math.Min(2, Codec)); Seconds = In(Lengths, Seconds, 60); Height = In(Heights, Height, 0); Fps = In(Rates, Fps, 60); Quality = Math.Max(0, Math.Min(2, Quality)); Sound = Math.Max(0, Math.Min(3, Sound)); LoudGame = Percent(LoudGame); LoudTalk = Percent(LoudTalk); LoudRest = Percent(LoudRest); LoudMic = Percent(LoudMic); MostGb = In(Rooms, MostGb, 50); Corner = Math.Max(0, Math.Min(3, Corner)); if (!Own) Replay = false; if (Folder != null) { try { if (!Path.IsPathRooted(Folder) || Folder.Length > 200) Folder = null; } catch (ArgumentException) { Folder = null; } } }
        public string Home { get { return Folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Box Box"); } }
    }

    /// What will really be recorded on this computer: it comes from the screen, from what the computer has to compress with and from the room it has.
    public sealed class TapePlan
    {
        public int Wide, High, Fps, Bitrate, Seconds, Sounds, Codec, Ease; public bool Memory, Hdr; public double Megabits { get { return Bitrate / 1e6; } } // Ease: how many steps lighter than what was asked, because of what was measured in this computer
        public const int Lightest = 3; public static readonly string[] Codecs = { "H.264", "HEVC", "AV1" }; TapeSetup set; int wide, high, hz; bool chip, bright;
        public long Bytes(int seconds) { return (long)(Bitrate / 8.0 + 24000 * Sounds) * seconds; }
        static int Even(double v) { return Math.Max(2, (int)Math.Round(v / 2) * 2); }
        /// hardware: is there a part of a chip made for this? Without it the processor does the work, and the picture is kept small so that the game does not pay for it. hz: how many pictures a second the screen shows now, 0 when it is not known; bright: is the screen in HDR?
        public static TapePlan Of(TapeSetup s, int wide, int high, bool hardware, long freeRam, int hz = 0, bool bright = false, int ease = 0)
        {
            TapePlan p = new TapePlan(); p.set = s; p.wide = wide; p.high = high; p.hz = hz; p.chip = hardware; p.bright = bright; p.Seconds = s.Seconds; p.Sounds = s.Lines(); p.Be(hardware ? s.Codec : 0, hardware && bright && s.Hdr && s.Codec > 0, ease); p.Memory = p.Bytes(p.Seconds) * 1.2 <= freeRam * .12; return p; // a small part of what is free; more than that goes to the disk, so that the game keeps its memory
        }
        /// More pictures than the screen shows would only be the same ones again.
        void Be(int codec, bool hdr, int ease)
        {
            Codec = codec; Hdr = hdr; Ease = ease; int top = hz > 0 ? Math.Max(24, Math.Min(240, hz)) : 240, lines = set.Height == 0 ? high : Math.Min(set.Height, high); Fps = Math.Min(set.Fps == 0 ? hz > 0 ? top : 60 : set.Fps, top); if (!chip) { lines = Math.Min(lines, 720); Fps = Math.Min(30, Fps); } if (ease > 0) Fps = Math.Min(60, Fps); if (ease > 1) lines = Math.Min(lines, 1080); if (ease > 2) { lines = Math.Min(lines, 720); Fps = Math.Min(30, Fps); }
            double k = lines / (double)Math.Max(1, high), most = codec == 0 ? 4096 : 8192; k = Math.Min(k, Math.Min(most / wide, most / high)); if (codec == 0) k = Math.Min(k, Math.Sqrt(36864.0 * 256 / ((double)wide * high))); /* the levels of H.264 that everything plays end at 36864 blocks of 16 by 16, and chips at 4096 across: a wider screen is made smaller, instead of leaving the chip */ High = Even(high * k); Wide = Even(wide * k);
            double pixels = (double)Wide * High * (Fps <= 60 ? Fps : 60 + (Fps - 60) * .5), each = set.Quality == 0 ? .055 : set.Quality == 1 ? .095 : .16; Bitrate = (int)Math.Max(1.5e6, Math.Min(130e6, pixels * each * (codec == 2 ? .55 : codec == 1 ? .65 : 1))); // twice the pictures do not need twice the bits, because they are more alike
        }
        TapePlan Like(int codec, bool hdr, int ease) { TapePlan p = (TapePlan)MemberwiseClone(); p.Be(codec, hdr, ease); return p; }
        /// What to try, in order: as asked, then with a way of compressing that more chips have, then lighter. The last is H.264, which every chip that compresses has.
        public List<TapePlan> Ways() { List<TapePlan> l = new List<TapePlan>(); for (int e = Ease; e < Lightest; e++) for (int c = Codec; c >= 0; c--) foreach (bool h in Hdr && c > 0 ? new bool[] { true, false } : new bool[] { false }) { TapePlan p = Like(c, h, e); if (!l.Exists(delegate(TapePlan o) { return o.Codec == p.Codec && o.Hdr == p.Hdr && o.Fps == p.Fps && o.High == p.High; })) l.Add(p); } return l; }
        /// The next step that really changes something; -1 when there is none.
        public int Lighter() { for (int e = Ease + 1; e <= Lightest; e++) { TapePlan p = Like(Codec, Hdr, e); if (p.High < High || p.Fps < Fps) return e; } return -1; }
        /// This is the one that worked.
        public void Take(TapePlan p) { Wide = p.Wide; High = p.High; Fps = p.Fps; Bitrate = p.Bitrate; Codec = p.Codec; Hdr = p.Hdr; Ease = p.Ease; }
        public string Say() { return Wide + " × " + High + ", " + Fps + " FPS, " + Codecs[Codec] + (Hdr ? " HDR" : "") + ", " + Megabits.ToString("0", Lang.Culture) + " Mbps"; }
    }

    /// One compressed picture or piece of sound. Times are in tenths of a millionth of a second, from the beginning of the tape.
    public sealed class Packet
    {
        public long At, For, Decode = long.MinValue; /* the order of undoing it, when it is not the order of seeing it */ public int Line; /* 0 the picture, then each line of sound */ public bool Key, Sound; public byte[] Data; internal Backlog.Chunk In; internal long Where; internal int Size;
        public byte[] Bytes() { return Data ?? In.Read(this); }
    }

    /// The last seconds, always the newest ones. It is cut in pieces, in the memory or in files that Windows itself erases if the program dies, and the oldest piece leaves when the others are enough.
    public sealed class Backlog : IDisposable
    {
        internal sealed class Chunk
        {
            public readonly Stream S; public readonly List<Packet> All = new List<Packet>(); public long From; int pins; bool gone; long end;
            public Chunk(string file) { S = file == null ? (Stream)new MemoryStream() : new FileStream(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 18, FileOptions.DeleteOnClose); }
            public void Add(Packet p) { lock (this) { p.In = this; p.Where = end; p.Size = p.Data.Length; S.Seek(end, SeekOrigin.Begin); S.Write(p.Data, 0, p.Size); end += p.Size; p.Data = null; All.Add(p); } }
            public byte[] Read(Packet p) { lock (this) { byte[] b = new byte[p.Size]; S.Seek(p.Where, SeekOrigin.Begin); int at = 0, n; while (at < b.Length && (n = S.Read(b, at, b.Length - at)) > 0) at += n; if (at < b.Length) throw new EndOfStreamException(); return b; } }
            public void Pin() { lock (this) pins++; } public void Unpin() { lock (this) { pins--; if (gone && pins == 0) S.Dispose(); } } public void Leave() { lock (this) { gone = true; if (pins == 0) S.Dispose(); } } public long Length { get { return end; } }
        }
        readonly object gate = new object(); readonly List<Chunk> chunks = new List<Chunk>(); readonly long window, piece; readonly string folder; long newest = -1; int made;
        /// folder: null keeps everything in the memory.
        public Backlog(int seconds, string folder) { window = seconds * 10000000L; piece = Math.Max(20000000L, window / 8); this.folder = folder; if (folder != null) Directory.CreateDirectory(folder); }
        public long Length { get { lock (gate) { long n = 0; foreach (Chunk c in chunks) n += c.Length; return n; } } }
        public int Held { get { lock (gate) return chunks.Count == 0 ? 0 : (int)Math.Min(window / 10000000, (newest - chunks[0].From) / 10000000); } }
        public void Add(Packet p)
        {
            lock (gate)
            {
                if (chunks.Count == 0 && (p.Sound || !p.Key)) return; Chunk c = chunks.Count == 0 ? null : chunks[chunks.Count - 1]; if (c == null || !p.Sound && p.Key && p.At - c.From >= piece) { c = new Chunk(folder == null ? null : Path.Combine(folder, "fita-" + Process.GetCurrentProcess().Id + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + "-" + made++ + ".tmp")); c.From = p.At; chunks.Add(c); }
                c.Add(p); if (!p.Sound) newest = Math.Max(newest, p.At + p.For); while (chunks.Count > 1 && chunks[1].From <= newest - window) { chunks[0].Leave(); chunks.RemoveAt(0); }
            }
        }
        /// Everything from the last whole picture before that moment. The pieces are held until Done, so that saving never races with what is arriving.
        public List<Packet> Take(long back, out Action done)
        {
            lock (gate)
            {
                List<Packet> l = new List<Packet>(); List<Chunk> held = new List<Chunk>(chunks); foreach (Chunk c in held) { c.Pin(); lock (c) l.AddRange(c.All); } done = delegate { foreach (Chunk c in held) c.Unpin(); held.Clear(); }; long from = newest - back; Packet start = null; foreach (Packet p in l) if (!p.Sound && p.Key && (start == null || p.At <= from)) start = p; if (start == null) { l.Clear(); return l; } l.RemoveAll(delegate(Packet p) { return p.At < start.At; }); return l;
            }
        }
        public void Dispose() { lock (gate) { foreach (Chunk c in chunks) c.Leave(); chunks.Clear(); newest = -1; } }
    }

    /// Puts sounds that arrive in pieces, and stop arriving when nobody plays anything, on one line of time that never stops. 48000 a second, two channels.
    public sealed class Mixer
    {
        public const int Rate = 48000, Frame = 1024; const long Late = Rate / 10; readonly Queue<short>[] sources; readonly int[] first; volatile int[] loud; long at; readonly object gate = new object();
        public Mixer(int sources) : this(Ones(sources), Ones(sources)) { for (int i = 0; i < sources; i++) loud[i] = 100; }
        static int[] Ones(int n) { int[] l = new int[n]; for (int i = 0; i < n; i++) l[i] = 1; return l; }
        /// parts: how many sources each line has, because a conversation may be in two programs at once; loud: percent of each line in the mix.
        public Mixer(int[] parts, int[] loud) { first = new int[parts.Length + 1]; for (int i = 0; i < parts.Length; i++) first[i + 1] = first[i] + parts[i]; sources = new Queue<short>[first[parts.Length]]; for (int i = 0; i < sources.Length; i++) sources[i] = new Queue<short>(); this.loud = loud; }
        public void Loud(int[] l) { if (l.Length == first.Length - 1) loud = l; }
        static long Samples(long time) { return time * Rate / 10000000; }
        public void Push(int line, short[] pcm, int count, long now) { Push(line, 0, pcm, count, now); }
        /// now: where the tape is when these samples finished arriving. pcm: left, right, left…
        public void Push(int line, int part, short[] pcm, int count, long now)
        {
            lock (gate)
            {
                Queue<short> q = sources[first[line] + part]; long end = at + q.Count / 2, start = Samples(now) - count / 2; if (end < start - Rate / 50) for (long i = end; i < start; i++) { q.Enqueue(0); q.Enqueue(0); } // it was quiet until here
                else if (end > start + Rate / 5) return; /* two clocks that walk at different speeds: a little is thrown away instead of the voice getting later and later */ int skip = (int)Math.Max(0, Math.Min(count / 2, at - Math.Max(end, start))); for (int i = skip * 2; i < count; i++) q.Enqueue(pcm[i]);
            }
        }
        public void Pull(long now, Action<byte[], long, long> give) { Pull(now, false, delegate(int line, byte[] pcm, long when, long lasts) { give(pcm, when, lasts); }); }
        static void Put(byte[] b, int i, int v) { v = Math.Max(-32768, Math.Min(32767, v)); b[i * 2] = (byte)v; b[i * 2 + 1] = (byte)(v >> 8); }
        /// Gives every whole piece that is already old enough to have everything in it: line 0 is everything together, at the volume chosen for each; when they go apart, the others follow, as they were heard.
        public void Pull(long now, bool apart, Action<int, byte[], long, long> give)
        {
            while (true)
            {
                int lines = first.Length - 1; byte[][] all = new byte[apart ? lines + 1 : 1][]; long mine; lock (gate) { if (at + Frame > Samples(now) - Late) return; mine = at; at += Frame; int[] mix = new int[Frame * 2], how = loud; for (int l = 0; l < lines; l++) { byte[] own = apart ? all[l + 1] = new byte[Frame * 4] : null; for (int i = 0; i < Frame * 2; i++) { int v = 0; for (int k = first[l]; k < first[l + 1]; k++) if (sources[k].Count > 0) v += sources[k].Dequeue(); if (v == 0) continue; mix[i] += v * how[l] / 100; if (own != null) Put(own, i, v); } } all[0] = new byte[Frame * 4]; for (int i = 0; i < mix.Length; i++) Put(all[0], i, mix[i]); }
                for (int l = 0; l < all.Length; l++) give(l, all[l], mine * 10000000 / Rate, Frame * 10000000L / Rate);
            }
        }
    }

    /// Where the pictures come from.
    public interface ILens : IDisposable { int Wide { get; } int High { get; } string Chip { get; } int Rate { get; } /* pictures a second the screen shows */ bool Hdr { get; } /* 1 a new picture, 0 the same as before, -1 none yet */ int Look(int wait); }
    /// What compresses pictures or sound. Type is what the file has to know about it.
    public interface ICoder : IDisposable { string Name { get; } bool Hardware { get; } Mp4Kind Type { get; } void Press(byte[] pcm, long at, long lasts, Action<Packet> give); void End(Action<Packet> give); }
    /// The file being written.
    public interface IFilm : IDisposable { void Write(Packet p); long Bytes { get; } void Close(); }
    /// What brings sound. Parts: how many it can bring at the same time; each piece comes with the number of its part.
    public interface IEar : IDisposable { string Problem { get; } int Parts { get; } void Drain(Action<int, short[], int> give); }
    /// Everything that touches Windows. The tests put another one in its place.
    public interface IStudio { ILens Lens(IntPtr window); ICoder Coder(ILens lens, TapePlan plan); ICoder Voice(); IFilm Film(string file, Mp4Kind video, Mp4Kind[] sounds, bool growing); IEar Ear(int kind, int process); void Photo(ILens lens, string file); bool Hardware(ILens lens, int codec); }
    public sealed class TapeTrouble : Exception { public TapeTrouble(string say) : base(say) { } }

    /// Records: one line of pictures and one of sound, compressed once, that go to the last seconds and, when asked for, to a file.
    public sealed class Deck_ : IDisposable
    {
        readonly IStudio studio; readonly object gate = new object(); ILens lens; ICoder coder; readonly List<ICoder> voices = new List<ICoder>(); readonly List<int> kinds = new List<int>(); Backlog loop; Mixer mixer; readonly List<IEar> ears = new List<IEar>(); IFilm film; long filmFrom = -1, filmTo; string filmFile; TapePlan plan; Thread eye, ear; volatile bool over; readonly Stopwatch watch = Stopwatch.StartNew();
        public Func<bool> Front = delegate { return true; }; public Func<long, string> Room = delegate { return null; }; /* why there is no more room, given the size of the file */ public Action<string> Ended = delegate { }; /* it had to stop by itself */ public Func<ILens, string> Allow = delegate { return null; }; // why this chip should be left alone
        public Func<ILens, int> Ease = delegate { return 0; }; public volatile int Every = 1; // how much lighter it has to be here, and one of how many pictures is recorded now
        public TapePlan Plan { get { return plan; } } public string Coder { get { return coder == null ? null : coder.Name; } } public bool Hardware { get { return coder != null && coder.Hardware; } } public string SoundProblem { get { for (int i = 0; i < ears.Count; i++) { string no = ears[i].Problem; if (no != null) return no; } return null; } }
        public bool Rolling { get { return film != null; } } public int Rolled { get { lock (gate) return filmFrom < 0 ? 0 : (int)((filmTo - filmFrom) / 10000000); } } public bool Resting { get { return resting; } } public long Dropped, Pressed; public double Each { get { return Pressed == 0 ? 0 : spent / (double)Pressed / Stopwatch.Frequency * 1000; } } public int Held { get { Backlog l = loop; return l == null ? 0 : l.Held; } } long spent;
        public Deck_(IStudio s) { studio = s; }
        bool apart; long begin = -1, paused, restFrom, last = -1; volatile bool resting, halted; bool seen;
        /// Paused by the person: nothing of the picture or of the sound is kept, not even for the last seconds, and the time of the tape stops, so the video goes on from the very next picture.
        public bool Halted { get { return halted; } set { halted = value; } }
        /// Opens everything. Throws TapeTrouble with what to tell the person.
        public void Open(TapeSetup s, IntPtr window, int process, long freeRam, string scratch)
        {
            try
            {
                lens = studio.Lens(window); string no = Allow(lens); if (no != null) throw new TapeTrouble(no); lens.Look(300); /* only the first picture tells whether it comes in HDR */ plan = TapePlan.Of(s, lens.Wide, lens.High, studio.Hardware(lens, s.Codec), freeRam, lens.Rate, lens.Hdr, Ease(lens)); coder = studio.Coder(lens, plan); if (!coder.Hardware && (plan.High > 720 || plan.Fps > 30)) { coder.Dispose(); plan = TapePlan.Of(s, lens.Wide, lens.High, false, freeRam, lens.Rate, lens.Hdr, Ease(lens)); coder = studio.Coder(lens, plan); } // the chip said yes and then refused
                loop = new Backlog(s.Replay ? s.Seconds : 4, plan.Memory || !s.Replay ? null : scratch); Listen(s, process);
            }
            catch { Shut(); throw; }
        }
        public const int Game = 1, All = 2, Mine = 3, Talk = 4, Rest = 5; // what each ear listens to
        void Listen(TapeSetup s, int process)
        {
            if (s.Sound > 0) kinds.Add(Game); if (s.Sound == 3) kinds.Add(Talk); if (s.Sound == 2) kinds.Add(Rest); if (s.Mic) kinds.Add(Mine); for (int i = 0; i < kinds.Count; i++) { IEar e = studio.Ear(kinds[i], process); if (s.Sound == 2 && kinds[i] == Game && e.Problem != null) { e.Dispose(); kinds[i] = All; kinds.Remove(Rest); e = studio.Ear(All, process); } /* a Windows that does not tell one program from another still gives everything together */ ears.Add(e); }
            if (ears.Count == 0) return; int[] parts = new int[ears.Count]; for (int i = 0; i < parts.Length; i++) parts[i] = ears[i].Parts; mixer = new Mixer(parts, Volumes(s)); apart = s.Apart && ears.Count > 1; for (int i = 0; i < (apart ? ears.Count + 1 : 1); i++) voices.Add(studio.Voice());
        }
        int[] Volumes(TapeSetup s) { int[] l = new int[kinds.Count]; for (int i = 0; i < l.Length; i++) l[i] = kinds[i] == Mine ? s.LoudMic : kinds[i] == Talk ? s.LoudTalk : kinds[i] == Game ? s.LoudGame : s.LoudRest; return l; }
        /// The volumes change while it records, without beginning again.
        public void Loud(TapeSetup s) { Mixer m = mixer; if (m != null) m.Loud(Volumes(s)); }
        readonly object hearing = new object(); sealed class Silence : IEar { public string Problem { get { return null; } } public int Parts { get { return 1; } } public void Drain(Action<int, short[], int> give) { } public void Dispose() { } }
        /// The microphone was turned off: it is let go right now, even in the middle of a recording, whose line stays there without sound. When this returns, it is closed.
        public void Hush() { lock (hearing) for (int i = 0; i < ears.Count && i < kinds.Count; i++) if (kinds[i] == Mine && !(ears[i] is Silence)) { IEar was = ears[i]; ears[i] = new Silence(); was.Dispose(); } }
        internal static string Called(int kind) { return kind == Game ? Lang.T("Jogo") : kind == Talk ? Lang.T("Conversas") : kind == Rest ? Lang.T("Resto do computador") : kind == Mine ? Lang.T("Microfone") : Lang.T("Tudo que toca"); }
        public void Run()
        {
            eye = new Thread(delegate() { string why = null; try { using (AutoResetEvent never = new AutoResetEvent(false)) using (Metre m = new Metre(never)) while (!over) m.Wait(Math.Min(500000, Step(watch.Elapsed.Ticks)) / 1e7); } catch (TapeTrouble t) { why = t.Message; } catch (Exception e) { why = Lang.T("A gravação parou: ") + e.Message; } if (why != null) { over = true; string saved = Cut(); Ended(why + (saved == null ? "" : " " + Lang.T("O que já estava gravado foi guardado."))); } }); eye.IsBackground = true; eye.Name = "fita"; eye.Priority = ThreadPriority.AboveNormal; /* it sleeps almost all the time, by the fine clock of Windows, because with 240 pictures a second the ordinary one would be late for most of them */ eye.Start();
            if (mixer != null) { ear = new Thread(delegate() { try { while (!over) { Hear(watch.Elapsed.Ticks); Thread.Sleep(10); } } catch (Exception) { } /* the picture goes on without it */ }); ear.IsBackground = true; ear.Name = "som da fita"; ear.Priority = ThreadPriority.AboveNormal; ear.Start(); }
        }
        /// The time of the tape, which stops while the game is not in front.
        long Time(long raw) { return raw - begin - Interlocked.Read(ref paused); }
        Action<ILens> once;
        /// Something to be done with the picture of now, by the thread that has it. False when it did not happen in time.
        public bool Ask(Action<ILens> a, int wait) { using (ManualResetEvent done = new ManualResetEvent(false)) { bool ok = false; Exception bad = null; Action<ILens> mine = delegate(ILens l) { try { a(l); ok = true; } catch (Exception e) { bad = e; } try { done.Set(); } catch (ObjectDisposedException) { } }; once = mine; bool came = done.WaitOne(wait); Interlocked.CompareExchange(ref once, null, mine); if (bad != null) throw bad; return came && ok; } }
        /// One turn. Answers how long until the next picture is due.
        internal long Step(long raw)
        {
            if (halted || !Front()) { Action<ILens> held = Interlocked.Exchange(ref once, null); if (held != null && seen) { lens.Look(0); held(lens); } if (!resting) { restFrom = raw; resting = true; } return 1000000; } if (begin < 0) { begin = raw; } if (resting) { if (restFrom < begin) begin = raw; else Interlocked.Add(ref paused, raw - restFrom); resting = false; }
            long at = Time(raw), n = at * plan.Fps / 10000000; int step = Math.Max(1, Every); n -= n % step; if (n <= last) return (last - last % step + step) * 10000000 / plan.Fps - at + 1; int got = lens.Look(seen ? 0 : 100); if (got < 0 && !seen) { return 100000; } seen = true; Action<ILens> now = Interlocked.Exchange(ref once, null); if (now != null) now(lens); if (last >= 0) Dropped += Math.Max(0, (n - last) / step - 1) * step; last = n;
            long from = Stopwatch.GetTimestamp(); coder.Press(null, n * 10000000 / plan.Fps, step * 10000000 / plan.Fps, Give); spent += Stopwatch.GetTimestamp() - from; Pressed++; if (film != null && Pressed % (plan.Fps * 2) == 0) { string full = Room(film.Bytes); if (full != null) { Cut(); Ended(full); } } return 1;
        }
        internal void Hear(long raw)
        {
            bool off = resting || begin < 0; lock (hearing) for (int i = 0; i < ears.Count; i++) { int line = i; ears[i].Drain(delegate(int part, short[] pcm, int count) { if (!off) mixer.Push(line, part, pcm, count, Time(raw)); }); } if (!off) mixer.Pull(Time(raw), apart, delegate(int line, byte[] pcm, long at, long lasts) { voices[line].Press(pcm, at, lasts, delegate(Packet p) { p.Line = line + 1; Give(p); }); });
        }
        void Give(Packet p) { lock (gate) { if (film != null) ToFilm(p); loop.Add(p); } }
        void ToFilm(Packet p) { if (filmFrom < 0) { if (p.Sound || !p.Key) return; filmFrom = p.At; } if (p.At < filmFrom) return; film.Write(Moved(p, filmFrom)); filmTo = Math.Max(filmTo, p.At + p.For); }
        static Packet Moved(Packet p, long by) { Packet q = new Packet(); q.At = p.At - by; q.For = p.For; q.Decode = p.Decode == long.MinValue ? p.Decode : p.Decode - by; q.Key = p.Key; q.Sound = p.Sound; q.Line = p.Line; q.Data = p.Bytes(); return q; }
        Mp4Kind[] Sounds() { Mp4Kind[] l = new Mp4Kind[voices.Count]; for (int i = 0; i < l.Length; i++) { l[i] = voices[i].Type; l[i].Name = i == 0 ? apart ? Lang.T("Tudo junto") : Called(kinds[0]) : Called(kinds[i - 1]); } if (l.Length == 1 && kinds.Count > 1) l[0].Name = Lang.T("Tudo junto"); return l; }
        /// Starts a file. What was seen since the last whole picture goes in, so the video begins at once.
        public void Roll(string file)
        {
            lock (gate) { if (film != null) return; Directory.CreateDirectory(Path.GetDirectoryName(file)); filmFrom = -1; filmTo = 0; filmFile = file; film = studio.Film(Half(file), coder.Type, Sounds(), true); Action done; foreach (Packet p in loop.Take(0, out done)) ToFilm(p); done(); }
        }
        /// A file being written has another name, so that what is left after a power cut is recognized.
        public static string Half(string file) { return Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + Going + Path.GetExtension(file)); }
        public const string Going = ".gravando";
        /// Ends the file and answers with its name; null when there was none, or nothing in it.
        public string Cut()
        {
            IFilm f; string file; bool any, whole = false; lock (gate) { if (film == null) return null; f = film; file = filmFile; any = filmFrom >= 0; film = null; halted = false; filmFrom = -1; } /* what is still arriving does not wait for the disk */ string half = Half(file); if (!any) { f.Dispose(); try { File.Delete(half); } catch (IOException) { } return null; } try { f.Close(); whole = true; } catch (IOException) { } catch (TapeTrouble) { } finally { f.Dispose(); } if (!whole) Reels.Mend(half); return Finish(file);
        }
        static string Finish(string file) { string from = Half(file); try { File.Move(from, file); return file; } catch (IOException) { return File.Exists(from) ? from : null; } catch (UnauthorizedAccessException) { return from; } }
        /// Saves the last seconds. May take a moment: it reads and writes them all, so never from the thread that records.
        public string Keep(string file, int seconds)
        {
            Action done; List<Packet> l = loop.Take(seconds * 10000000L, out done); try { if (l.Count == 0) return null; long from = l[0].At; Directory.CreateDirectory(Path.GetDirectoryName(file)); using (IFilm f = studio.Film(Half(file), coder.Type, Sounds(), false)) { foreach (Packet p in l) f.Write(Moved(p, from)); f.Close(); } return Finish(file); } finally { done(); }
        }
        void Shut() { foreach (IEar e in ears) e.Dispose(); ears.Clear(); if (coder != null) coder.Dispose(); foreach (ICoder v in voices) v.Dispose(); voices.Clear(); if (lens != null) lens.Dispose(); if (loop != null) loop.Dispose(); coder = null; lens = null; }
        public void Dispose() { over = true; bool mine = Thread.CurrentThread == eye; if (eye != null && !mine) eye.Join(4000); if (ear != null) ear.Join(2000); Cut(); if (eye == null || mine || !eye.IsAlive) Shut(); }
    }

    /// Names, room and what a power cut left behind.
    public static class Reels
    {
        public static string Clean(string name) { StringBuilder b = new StringBuilder(); foreach (char c in name ?? "") b.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? ' ' : c); string s = Regex.Replace(b.ToString(), @"\s+", " ").Trim(' ', '.'); if (s.Length > 60) s = s.Substring(0, 60).Trim(); return s == "" || Regex.IsMatch(s, @"^(con|prn|aux|nul|com\d|lpt\d)$", RegexOptions.IgnoreCase) ? Lang.T("Jogo") : s; }
        /// "Lua Torta\Lua Torta 2026-12-29 21-05-10.mp4", and never over another one.
        public static string Name(string home, string game, DateTime now, string kind) { string g = Clean(game), at = Path.Combine(Path.Combine(home, g), g + " " + now.ToString("yyyy-MM-dd HH-mm-ss")); string f = at + kind; for (int i = 2; File.Exists(f) || File.Exists(Deck_.Half(f)); i++) f = at + " (" + i + ")" + kind; return f; }
        /// Recordings are never erased to make room for others: the recorder stops and says so. floor: what the disk must keep free, because Windows and the game also write.
        public static string Full(long used, long now, int mostGb, long free, long all) { long floor = Math.Max(4L << 30, all / 33); return free < floor ? Lang.T("O disco está quase cheio, então parei de gravar. Apague algum vídeo na Galeria ou troque a pasta.") : mostGb > 0 && used + now >= (long)mostGb << 30 ? Lang.T("As gravações chegaram ao limite de ") + mostGb + Lang.T(" GB que você escolheu, então parei. Nada foi apagado.") : null; }
        public static long Used(string home) { long n = 0; foreach (Reel_ r in All(home)) n += r.Bytes; return n; }
        /// Everything in the folder, the newest first.
        public static List<Reel_> All(string home)
        {
            List<Reel_> l = new List<Reel_>(); try { if (!Directory.Exists(home)) return l; List<string> folders = new List<string> { home }; folders.AddRange(Directory.GetDirectories(home)); foreach (string d in folders) foreach (string f in Directory.GetFiles(d)) { string kind = Path.GetExtension(f).ToLowerInvariant(); if (kind != ".mp4" && kind != ".png") continue; if (Path.GetFileNameWithoutExtension(f).EndsWith(Deck_.Going)) continue; FileInfo i = new FileInfo(f); Reel_ r = new Reel_(); r.File = f; r.Bytes = i.Length; r.When = i.LastWriteTime; r.Photo = kind == ".png"; r.Game = d == home ? "" : Path.GetFileName(d); l.Add(r); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            l.Sort(delegate(Reel_ a, Reel_ b) { return b.When.CompareTo(a.When); }); return l;
        }
        /// Gives the index to a file whose end never came. Without it most programs still play it, but moving to the middle takes long.
        internal static void Mend(string file) { try { Mp4.Mend(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// What was being written when the computer went off. The file is made of parts that stand alone, so only the last second is lost; it gets its index and its name back.
        public static List<string> Rescue(string home)
        {
            List<string> l = new List<string>(); try { if (!Directory.Exists(home)) return l; foreach (string d in Directory.GetDirectories(home)) foreach (string f in Directory.GetFiles(d, "*" + Deck_.Going + ".mp4")) { try { using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } Mend(f); string to = f.Replace(Deck_.Going + ".mp4", ".mp4"); if (File.Exists(to)) continue; if (new FileInfo(f).Length < 65536) continue; File.Move(f, to); l.Add(to); } catch (IOException) { } catch (UnauthorizedAccessException) { } } } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        /// Is it really one of ours? Only what is inside the folder can be erased from the gallery.
        public static bool Mine(string home, string file) { try { string h = Path.GetFullPath(home).TrimEnd('\\') + "\\", f = Path.GetFullPath(file), k = Path.GetExtension(f).ToLowerInvariant(); return f.StartsWith(h, StringComparison.OrdinalIgnoreCase) && (k == ".mp4" || k == ".png"); } catch (ArgumentException) { return false; } catch (NotSupportedException) { return false; } catch (PathTooLongException) { return false; } }
    }
    public sealed class Reel_ { public string File, Game; public long Bytes; public DateTime When; public bool Photo; }

    /// What recording costs in this game, measured here: the frame rate with and without it. Scenes change, so a small difference is not called a cost.
    public sealed class TapeCost
    {
        readonly List<double> with = new List<double>(), without = new List<double>(); public const int Enough = 90, Most = 900;
        public void Clear() { with.Clear(); without.Clear(); }
        public void Add(bool taping, double fps) { if (fps <= 0) return; List<double> l = taping ? with : without; l.Add(fps); if (l.Count > Most) l.RemoveAt(0); }
        static double At(List<double> l, double part) { List<double> s = new List<double>(l); s.Sort(); return s[(int)((s.Count - 1) * part)]; }
        /// Percent of frames lost; NaN while there is not enough on both sides.
        public double Lost { get { return with.Count < Enough || without.Count < Enough ? double.NaN : 100 * (1 - At(with, .5) / At(without, .5)); } }
        /// How much the frame rate moves by itself, in percent: under this nothing can be said.
        public double Noise { get { return without.Count < Enough ? double.NaN : Math.Max(3, 100 * (At(without, .75) - At(without, .25)) / 2 / At(without, .5)); } }
        public string Say()
        {
            double lost = Lost, noise = Noise; if (double.IsNaN(lost)) return Lang.T("Ainda medindo: preciso de um minuto e meio de jogo com a gravação e outro sem."); System.Globalization.CultureInfo br = Lang.Culture; string both = At(without, .5).ToString("0", br) + Lang.T(" FPS sem gravar, ") + At(with, .5).ToString("0", br) + Lang.T(" gravando. "); return both + (Math.Abs(lost) < noise ? Lang.T("A diferença é menor que a variação normal do jogo.") : lost > 0 ? Lang.T("Custou cerca de ") + lost.ToString("0", br) + "%." : Lang.T("Não houve perda."));
        }
    }

    /// What the window shows about the recorder.
    public sealed class TapeState { public bool On { get; set; } public bool Rolling { get; set; } public bool Resting { get; set; } public bool Halted { get; set; } public int Seconds { get; set; } public int Held { get; set; } public string Coder { get; set; } public bool Hardware { get; set; } public string Shape { get; set; } public double Each { get; set; } public double Cpu { get; set; } public double Dropped { get; set; } public string Cost { get; set; } public string Eased { get; set; } /* why it is lighter than what was chosen */ public string Problem { get; set; } }
}
