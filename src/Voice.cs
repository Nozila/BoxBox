using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// A piece of the voice that is downloaded only when the user clicks. The size and the fingerprint are written here,
    /// so that nothing different from what was tested ever gets opened.
    public sealed class Parcel
    {
        public string Id, Url, Print, Root, Proof, Base; public long Bytes; public int Size { get { return (int)Math.Round(Bytes / 1048576.0); } }
        internal static Parcel Make(string id, string url, long bytes, string print, string proof) { Parcel p = new Parcel(); p.Id = id; p.Url = url; p.Bytes = bytes; p.Print = print; p.Proof = proof; p.Root = Path.GetFileNameWithoutExtension(url); return p; }
        const string From = "https://alphacephei.com/vosk/models/vosk-model-small-";
        public static readonly Parcel[] All = {
            Make("motor", "https://github.com/alphacep/vosk-api/releases/download/v0.3.45/vosk-win64-0.3.45.zip", 14882445, "f1dcc9cca460630f81ea8f71794f69c80bed6556d2a4e6237b5785e1d2dff34b", "libvosk.dll"), Make("pt", From + "pt-0.3.zip", 32453112, "6e1ce909032e1afa7a88e68a3d628ecafff302bdf195befab308826c395e93b7", null),
            Make("en", From + "en-us-0.15.zip", 41205931, "09ab50ccd62b674cbaa231b825f9c1cb", null), Make("es", From + "es-0.42.zip", 39817833, "2d5c94f9859a84881a0ef744738ebd31", null), Make("fr", From + "fr-0.22.zip", 42233323, "8873b1234503f6edd55f54bfff31cf3e", null), Make("it", From + "it-0.22.zip", 49665141, "fbd8f9c72cbb8c3dfa3e4581bd3585f4", null),
            Make("de", From + "de-0.15.zip", 46499967, "4f21f92c0897b48287ef8839420608eb", null), Make("ja", From + "ja-0.22.zip", 49704573, "0e3163dd62dfb0d823353718ac3cbf79", null), Make("cn", From + "cn-0.22.zip", 43898754, "d1a8e82933dcc7632667c036b0bb3dbb", null), Make("ko", From + "ko-0.22.zip", 86914329, "fa8029a173787a159e0e72fe6135f890", null) };
        public static Parcel Get(string id) { return Array.Find(All, delegate(Parcel p) { return p.Id == id; }); }
        /// Where the pieces live. The tests point it somewhere else.
        public static string Home = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "voz");
        string Place { get { return Base ?? Home; } } string Folder { get { return Path.Combine(Place, Id); } }
        /// The mark is only written after everything was checked and unpacked.
        public bool Here { get { return File.Exists(Path.Combine(Folder, "pronto.txt")) && (Proof == null || File.Exists(Path.Combine(Folder, Proof))); } }
        /// Everything needed to understand Portuguese is here.
        public static bool Ear { get { return Get("motor").Here && Get(Own).Here; } }
        /// The language the user speaks to the program.
        public static string Own { get { return Lang.En ? "en" : "pt"; } }
        public bool Erase() { try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        /// null when it worked; otherwise what went wrong. done: 0 to 1; stop: answers true when the user gave up.
        public string Fetch(Action<double> done, Func<bool> stop)
        {
            string zip = Path.Combine(Place, Id + ".baixando"); try
            {
                Directory.CreateDirectory(Place); DriveInfo disk = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Place))); if (disk.AvailableFreeSpace < Bytes * 5) return Lang.T("Falta espaço no disco: preciso de ") + Bytes * 5 / 1048576 + Lang.T(" MB livres.");
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(Url); q.UserAgent = "Mozilla/5.0"; q.Timeout = 20000; q.ReadWriteTimeout = 30000; long got = 0; using (HttpWebResponse r = (HttpWebResponse)q.GetResponse())
                {
                    if (r.ResponseUri.Scheme != "https") return Lang.T("O site respondeu por um caminho sem proteção. Não baixei."); using (Stream s = r.GetResponseStream()) using (FileStream f = File.Create(zip)) { byte[] b = new byte[131072]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { if (stop != null && stop()) return Lang.T("Cancelado."); got += n; if (got > Bytes) return Lang.T("O arquivo do site mudou. Não vou usar um que não conferi."); f.Write(b, 0, n); if (done != null) done((double)got / Bytes); } }
                }
                return got != Bytes ? Lang.T("O download parou no meio. Tente de novo.") : Open(zip);
            }
            catch (WebException) { return Lang.T("Não consegui baixar. Veja a internet e tente de novo."); } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar na pasta do Box Box."); } catch (InvalidDataException) { return Lang.T("O arquivo veio com defeito. Tente de novo."); }
            finally { try { File.Delete(zip); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        internal static string Hash(string file, bool longer) { using (FileStream s = File.OpenRead(file)) using (HashAlgorithm h = longer ? (HashAlgorithm)SHA256.Create() : MD5.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }
        /// Checks the fingerprint and unpacks, refusing anything that tries to leave the folder.
        internal string Open(string zip)
        {
            if (Hash(zip, Print.Length == 64) != Print) return Lang.T("O arquivo não é o que eu conferi. Apaguei sem abrir."); string temp = Path.Combine(Place, Id + "-novo"); if (Directory.Exists(temp)) Directory.Delete(temp, true); Directory.CreateDirectory(temp); string top = Path.GetFullPath(temp) + "\\"; long all = 0; using (ZipArchive z = ZipFile.OpenRead(zip)) foreach (ZipArchiveEntry e in z.Entries)
            {
                string name = e.FullName.Replace('/', '\\'); if (name.StartsWith(Root + "\\")) name = name.Substring(Root.Length + 1); if (name == "" || name.EndsWith("\\")) continue; string to = Path.GetFullPath(Path.Combine(temp, name)); all += e.Length; if (!to.StartsWith(top, StringComparison.OrdinalIgnoreCase) || all > 800L << 20) { Directory.Delete(temp, true); return Lang.T("O arquivo tem algo fora do lugar. Apaguei sem usar."); } Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true);
            }
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true); Directory.Move(temp, Folder); File.WriteAllText(Path.Combine(Folder, "pronto.txt"), Print); return null;
        }
    }

    /// Tells a voice from the noise of the room. Some microphones hiss all the time, louder than a quiet person speaks: measured on a notebook with the gain at its most, the silence was already a third of the scale.
    internal sealed class Gate
    {
        double x1, x2, y1, y2; readonly Queue<double> last = new Queue<double>(); public double Noise; public bool Noisy; internal bool Known { get { return last.Count >= 10; } } // Noise: the quietest tenth of the last seconds, which is what the room does when nobody speaks
        /// Takes away what is under the voice, like the rumble of the fans and the constant shift some boards put in the sound.
        public void Clean(short[] b)
        {
            const double w = 2 * Math.PI * 120 / Hearer.Rate; double c = Math.Cos(w), a = Math.Sin(w) / Math.Sqrt(2), d = 1 + a, b0 = (1 + c) / 2 / d, b1 = -(1 + c) / d, a1 = -2 * c / d, a2 = (1 - a) / d; for (int i = 0; i < b.Length; i++) { double x = b[i], y = b0 * x + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; b[i] = (short)Math.Max(-32768, Math.Min(32767, y)); }
        }
        public static double Loud(short[] b) { double sum = 0; foreach (short x in b) sum += (double)x * x; return Math.Sqrt(sum / Math.Max(1, b.Length)); }
        public void Hear(double loud) { last.Enqueue(loud); if (last.Count > 40) last.Dequeue(); if (last.Count < 10) return; Noise = double.MaxValue; foreach (double x in last) Noise = Math.Min(Noise, x); Noisy = Noise > (Noisy ? 220 : 300); }
    }
    /// The small recogniser. Take: a piece of sound, true when it found the end of a sentence by itself. Whole, Part and Rest: that sentence, what there is so far, and what is left when nothing else is coming.
    internal interface ILight : IDisposable { bool Take(short[] b); string Whole(); string Part(); string Rest(); }
    /// What the better one made of a piece of sound. Sure: the mean of the logarithm of how likely each piece of word was; 0 is certain, and below -0.5 most of it is wrong.
    internal sealed class Weight { internal string Text = ""; internal int Tokens; internal double Sure; }
    /// The better recogniser, which finds the sentences by itself.
    internal interface IFine : IDisposable { void Feed(short[] b); void End(); Weight Weigh(short[] clip, Func<bool> between); bool Talking { get; } Action<string> Final { get; set; } Action<string> Partial { get; set; } Func<string, int> Enough { get; set; } }
    /// Only tells whether there is a voice in a tenth of a second of sound, and weighs almost nothing.
    internal interface ILookout : IDisposable { bool Voice(short[] raw); }
    /// Turns sound into words with Vosk, on this computer, without the internet.
    internal sealed class Vosk : ILight
    {
        const string D = "libvosk"; const CallingConvention C = CallingConvention.Cdecl;
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr none, uint how);
        [DllImport(D, CallingConvention = C)] static extern void vosk_set_log_level(int level); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_model_new(byte[] path); [DllImport(D, CallingConvention = C)] static extern void vosk_model_free(IntPtr m); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_new(IntPtr m, float rate); [DllImport(D, CallingConvention = C)] static extern void vosk_recognizer_free(IntPtr r);
        [DllImport(D, CallingConvention = C)] static extern int vosk_recognizer_accept_waveform_s(IntPtr r, short[] data, int n); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_result(IntPtr r); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_partial_result(IntPtr r); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_final_result(IntPtr r);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr lib, string name); [UnmanagedFunctionPointer(C)] delegate void Plain(); static readonly object many = new object(); static int open; static Plain give; bool counted;
        IntPtr model, rec;
        /// The library opens a model with eight threads at the same time, and the mathematics inside it keeps 128 MB for each one that ever worked beside another, until the program ends: measured, 1 GB reserved for a model of 100 MB. One at a time it opens as fast and writes the same words.
        static void Alone(IntPtr lib) { IntPtr n = GetProcAddress(lib, "_ZN5kaldi13g_num_threadsE"); if (n != IntPtr.Zero) { int v = Marshal.ReadInt32(n); if (v > 1 && v <= 64) Marshal.WriteInt32(n, 1); } IntPtr f = GetProcAddress(lib, "blas_shutdown"); give = f == IntPtr.Zero ? null : (Plain)Marshal.GetDelegateForFunctionPointer(f, typeof(Plain)); }
        /// Throws InvalidOperationException when the pieces are not good. The model is opened by a short name because its library cannot read folders with accents.
        internal Vosk(string language)
        {
            string lib = Path.Combine(Parcel.Home, "motor", "libvosk.dll"); IntPtr at = LoadLibraryEx(lib, IntPtr.Zero, 8); if (at == IntPtr.Zero) throw new InvalidOperationException(Lang.T("O reconhecimento de voz não abriu. Apague e baixe de novo em Ajustes, Voz e IA.")); vosk_set_log_level(-1); lock (Keen.Door) lock (many) { Alone(at); string was = Directory.GetCurrentDirectory(); try { Directory.SetCurrentDirectory(Parcel.Home); model = vosk_model_new(Encoding.UTF8.GetBytes(language + "\0")); } finally { Directory.SetCurrentDirectory(was); } if (model != IntPtr.Zero) { open++; counted = true; } }
            if (model == IntPtr.Zero) throw new InvalidOperationException(Lang.T("O pacote de voz está com defeito. Apague e baixe de novo em Ajustes, Voz e IA.")); rec = vosk_recognizer_new(model, Hearer.Rate);
        }
        static string Json(IntPtr p, string key) { if (p == IntPtr.Zero) return ""; int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; byte[] b = new byte[n]; Marshal.Copy(p, b, 0, n); Dictionary<string, object> d = Store.Js().DeserializeObject(Encoding.UTF8.GetString(b)) as Dictionary<string, object>; object v; return d != null && d.TryGetValue(key, out v) ? ((v as string) ?? "").Trim() : ""; }
        public bool Take(short[] b) { return vosk_recognizer_accept_waveform_s(rec, b, b.Length) == 1; } public string Whole() { return Json(vosk_recognizer_result(rec), "text"); } public string Part() { return Json(vosk_recognizer_partial_result(rec), "partial"); } public string Rest() { return Json(vosk_recognizer_final_result(rec), "text"); }
        public void Dispose() { if (rec != IntPtr.Zero) vosk_recognizer_free(rec); if (model != IntPtr.Zero) vosk_model_free(model); rec = model = IntPtr.Zero; lock (many) if (counted) { counted = false; if (--open == 0 && give != null) give(); } /* the last one gives back the room of the mathematics too */ }
    }
    /// What a hearing was like, in numbers and never in sound: what the program looks at to say which part failed.
    internal sealed class Audition
    {
        internal const int Fine = 0, Silent = 1, Low = 2, Hiss = 3, NoWords = 4, Opening = 5, Nobody = 6;
        internal volatile int Pieces, Empty, Voice, Words, Late; internal double Noise, Top; internal volatile bool Noisy, Waiting; // tenths of a second heard, without any sound, with a voice, held while the ear opened; Noise: the room; Top: the loudest tenth
        /// Which part failed. The numbers were measured with the recogniser: without hiss it still understands a voice at 20 of 32768, so only much less than that is too low.
        internal int Fault { get { if (Words > 0) return Fine; if (Pieces < 5 || Empty * 10 >= Pieces * 9) return Silent; if (Voice >= 5) return NoWords; if (Waiting) return Opening; if (Noisy) return Hiss; return Top < 12 ? Low : Nobody; } }
        internal static string Say(int fault)
        {
            switch (fault)
            {
                case Silent: return Lang.T("Não chegou som nenhum do microfone. Veja se ele está mudo, numa tecla do teclado ou em Som, no Windows."); case Low: return Lang.T("O som do microfone chegou baixo demais. Aumente o volume de entrada em Som, no Windows, ou fale mais perto.");
                case Hiss: return Lang.T("Só ouvi o chiado do microfone. Fale mais perto dele, ou abaixe o reforço do microfone em Som, no Windows."); case NoWords: return Lang.T("Ouvi uma voz, mas não entendi as palavras. Fale de novo, um pouco mais perto do microfone.");
                case Opening: return Lang.T("O ouvido ainda estava abrindo. Fale de novo: agora ele abre mais rápido."); case Nobody: return Lang.T("O microfone funcionou, mas não ouvi ninguém falar."); default: return "";
            }
        }
    }
    /// Decides who listens, the small one or the better one. What is said while the better one is still opening is kept in
    /// memory and given to it as soon as it is ready: opening takes seconds, and the first sentence is often the only one.
    public sealed class Hearer : IDisposable
    {
        public const int Rate = 16000, Slice = 1600; ILight small; readonly Queue<short[]> before = new Queue<short[]>(), line = new Queue<short[]>(); readonly List<short[]> whole = new List<short[]>(); /* the sound of the sentence the better one is hearing */ double floor = 80, top; int still, long_; string last = ""; volatile bool talking;
        public Action<string> Final, Partial; public Func<string, int> Enough; /* how many tenths of silence end this sentence */ public double Level; public bool Talking { get { IFine k = keen; return talking || catching || owes || k != null && k.Talking || Waiting > 5; } }
        /// Light: answers true when the small one must do, like with a game open. Apart: the work is done beside, in order, so that no sound is lost while it thinks.
        public Func<bool> Light; public bool Apart; internal static bool Rough; /* for the tests: only the small one */ readonly string tongue; volatile IFine keen; volatile bool opening, bad, gone; bool deep; DateTime again; int minutes = 1; readonly object door = new object(); Thread hand; readonly ManualResetEventSlim flushed = new ManualResetEventSlim();
        // While the better one opens. held: the sound since then, filtered and as it came; owed: what the small one wrote meanwhile, said only if the better one does not come.
        readonly Queue<short[][]> held = new Queue<short[][]>(); readonly List<string> owed = new List<string>(); int patience, behind; volatile bool waiting, owes, catching, weighing; Action job;
        internal const int Patience = 80, Most = 300; // tenths of a second: how long a sentence already written by the small one waits, and how much sound is kept at most
        internal volatile Audition Trace = new Audition(); /// Still opening, with the sound being kept.
        internal bool Pending { get { return waiting; } } internal bool Ready { get { lock (door) return keen != null && !opening; } }
        // ---- resting. With nobody speaking nor using the computer, the large model goes and a detector of voices stays at the door; the small one is only kept while it may be needed.
        internal static Func<ILookout> Watch = Keen.Lookout.Open; internal static Func<bool> Near = delegate { return Sensors.IdleSeconds() < 300; }; internal static int Nap = 6000, Spare = 600; // tenths of a second: without a voice until the large one may go, and with the large one working until the small one goes
        const double Same = 1.25; /* measured with noise from 0 to 700 and voices at full and at a quarter of the loudness: what is this close to the noise of the room never had a voice for the detector, and no beginning of a sentence came later */ const int Kept = 6; /* tenths not examined that are given back when the sound changes: more than the detector itself looks back */
        ILookout door_; bool blind, dozing, shut; int flat, calm, spare, looks, away, tenths, mute; /* tenths of nothing at all, not even noise: the microphone is off in its own button */ internal static int Muted = 600; readonly Queue<short[]> skipped = new Queue<short[]>(), unseen = new Queue<short[]>(), behind_ = new Queue<short[]>(); readonly Queue<short[][]> nap = new Queue<short[][]>();
        internal bool Dozing { get { return dozing; } } internal bool Spared { get { return small == null; } }
        /// Opened again when it is needed: it takes a third of a second, and the sound waits in line.
        ILight rec { get { if (small == null) try { small = Small(tongue); } catch (InvalidOperationException) { small = new Nothing(); } return small; } }
        sealed class Nothing : ILight { public bool Take(short[] b) { return false; } public string Whole() { return ""; } public string Part() { return ""; } public string Rest() { return ""; } public void Dispose() { } }
        /// The sound is the noise of the room and nothing else, for more than a second.
        bool Flat { get { return flat > 10; } }
        bool Eye() { if (door_ == null && !blind) { door_ = Watch(); blind = door_ == null; } return door_ != null; }
        /// Is there a voice? What is only the noise of the room is not even examined; it is looked at when something changes, so that the beginning is not lost.
        bool Voice(short[] raw) { if (Flat) { unseen.Enqueue(raw); if (unseen.Count > Kept) unseen.Dequeue(); return false; } bool v = false; while (unseen.Count > 0) v |= door_.Voice(unseen.Dequeue()); return door_.Voice(raw) || v; }
        void Shut() { unseen.Clear(); if (door_ != null) door_.Dispose(); door_ = null; }
        /// Nobody has spoken for long and nobody is here: true when the large one went away.
        bool Doze(IFine k)
        {
            calm = k.Talking ? 0 : calm + 1; bool off = mute >= Muted; if (calm < Nap && !off || calm % 10 != 0 || !Apart || weighing || catching || Waiting > 0 || !off && Near() || !Eye()) return false; Rest(); deep = false; whole.Clear(); skipped.Clear(); nap.Clear(); dozing = true; return true;
        }
        /// While it rests: true when somebody spoke or came back, and what was said since a little before is given to who opens.
        bool Rises(short[] b, short[] raw) { if (!Voice(raw) && !(++looks % 10 == 0 && mute < Muted && Near())) { nap.Enqueue(new short[][] { (short[])b.Clone(), raw }); if (nap.Count > 8) nap.Dequeue(); return false; } dozing = false; calm = 0; return true; }
        /// Replaced by the tests.
        internal static Func<string, ILight> Small = delegate(string l) { return new Vosk(l); }; internal static Func<string, Func<bool>, IFine> Fine = Keen.Suited; internal static Func<string, bool> Sharp = delegate(string l) { return !Rough && l == Parcel.Own && Keen.Here; };
        /// Throws InvalidOperationException when the pieces are not good.
        public Hearer(string language) { tongue = language; bad = !Sharp(language); small = Small(language); }
        internal int Waiting { get { lock (line) return line.Count; } }
        /// One tenth of a second of sound.
        public void Feed(short[] b)
        {
            if (!Apart) { One(b); return; } Begin(); lock (line) { if (line.Count < 1200) line.Enqueue((short[])b.Clone()); System.Threading.Monitor.Pulse(line); }
        }
        void Begin() { if (hand != null) return; hand = new Thread(Work); hand.IsBackground = true; hand.Start(); }
        void Work() { while (true) { short[] b = null; Action j = null; lock (line) { while (line.Count == 0 && job == null && !gone) System.Threading.Monitor.Wait(line); if (gone) return; if (line.Count > 0) b = line.Dequeue(); else { j = job; job = null; } } if (j != null) j(); else Next(b); } }
        void Next(short[] b) { if (b.Length > 0) One(b); else { Flush(); flushed.Set(); } }
        void One(short[] b)
        {
            if (waiting && bad) Give(); short[] raw = (short[])b.Clone(); Audition n = Trace; n.Pieces++; if (++tenths % 10 == 0) Again.Tidy(Light != null && Light()); /* here, and not in the large one: with a game open or resting it is not there to do it */ if (Array.TrueForAll(b, delegate(short x) { return x >= -2 && x <= 2; })) { n.Empty++; mute++; } else mute = 0; gate.Clean(b); double loud = Gate.Loud(b); gate.Hear(loud); flat = gate.Known && loud <= gate.Noise * Same ? flat + 1 : 0; n.Noise = gate.Noise; n.Noisy = gate.Noisy; if (loud > n.Top) n.Top = loud;
            double over = Math.Max(0, loud - gate.Noise * 1.2); top = Math.Max(Math.Max(120, gate.Noise * .5), Math.Max(over, top * .99)); Level = over / top; /* against the loudest of the last seconds: a fixed scale left the bars still for whoever has a low microphone */
            if (bad || !Deep(b, raw)) Little(b, loud, raw); IFine k = keen; if (k != null && deep ? k.Talking : talking && !gate.Noisy && n.Pieces > 10 && loud > gate.Noise * 1.6) n.Voice++; n.Waiting = waiting;
        }
        /// The small one. Silence is thrown away without being examined, which is what keeps this light.
        void Little(short[] b, double loud, short[] raw = null)
        {
            if (gate.Noisy) { if (raw == null) { shut = false; behind_.Clear(); } if (raw == null || !Barred(b, raw)) Through(b); return; } shut = false; behind_.Clear(); bool voice = loud > Math.Max(110, floor * 2.2); if (loud < floor) floor = Math.Max(20, loud); else floor += (loud - floor) * (talking ? .003 : .05);
            if (!talking) { if (!voice) { before.Enqueue((short[])b.Clone()); if (before.Count > 4) before.Dequeue(); return; } talking = true; still = long_ = 0; while (before.Count > 0) rec.Take(before.Dequeue()); }
            still = voice ? 0 : still + 1; long_++; bool end = rec.Take(b); int need = still < 2 || Enough == null ? 7 : Enough(last); if (still >= need || long_ >= 120) { string rest = rec.Rest(); if (still >= need) talking = false; long_ = 0; last = ""; Done(rest); return; } if (end) { long_ = 0; last = ""; Done(rec.Whole()); return; }
            if (Partial != null && still < 3) { string t = rec.Part(); if (t != last) { last = t; Partial(t); } }
        }
        /// The better one takes the sound. false: it is resting, still opening, too slow or not here, and the small one goes on.
        bool Deep(short[] b, short[] raw) // raw: the sound as it came; this model was taught with it and hears worse through the filter
        {
            if (!weighing && Light != null && Light()) { if (waiting) Give(); if (keen != null) Pass(); dozing = false; nap.Clear(); return false; } if (dozing && !Rises(b, raw)) return true;
            IFine k; bool start = false; lock (door) { k = keen; if (k == null && !opening && !bad && DateTime.UtcNow >= again) start = opening = true; } /* both looked at together: between one and the other it could finish opening, and a second one was opened over it */
            if (start) { if (Apart) { waiting = !talking; held.Clear(); owed.Clear(); patience = 0; while (nap.Count > 0) { short[][] p = nap.Dequeue(); held.Enqueue(p); Little(p[0], Gate.Loud(p[0]), p[1]); } Thread t = new Thread(Open); t.IsBackground = true; t.Start(); } else { Open(); k = keen; } }
            if (k == null) { if (waiting) { held.Enqueue(new short[][] { (short[])b.Clone(), raw }); Trace.Late = held.Count; if (owes && ++patience >= Patience || held.Count >= Most) Give(); } return false; }
            if (waiting) { Replay(k); if (keen != k) return false; }
            if (!deep) { if (talking && long_ > 0 || Waiting > 5) return false; /* whoever began the sentence finishes it */ Take(); }
            int wait = Waiting; if (catching) { if (wait <= 5) catching = false; behind = Math.Min(behind, wait); } if (!weighing && wait > (catching ? behind : 0) + (gate.Noisy ? Pace.Late * 3 : Pace.Late)) { again = DateTime.UtcNow.AddMinutes(minutes); minutes = Math.Min(30, minutes * 2); Pass(); return false; } /* measured now, not only when it opened: something else may be using the processor. With hiss the small one writes almost nothing, so being late is better than changing */
            if (Doze(k)) { nap.Enqueue(new short[][] { (short[])b.Clone(), raw }); return true; } Good(k, b, raw, false); return true;
        }
        void Take() { deep = true; if (small != null) small.Rest(); Shut(); shut = false; behind_.Clear(); skipped.Clear(); calm = spare = 0; last = ""; talking = false; before.Clear(); whole.Clear(); still = long_ = 0; }
        int dull, asked; /* how many times in a row this computer was too slow for it */ const int Brief = 1300; // milliseconds the person may wait for it
        /// The sentence that is ending, by the small one, which is only asked when the other two do not agree on a word that matters. null when it would make the person wait: after the first pieces it is known how long the whole would take, and a computer where that is always too much is only tried again now and then.
        internal string Third()
        {
            if (whole.Count < 5 || whole.Count > 80 || dull >= 2 && ++asked % 20 != 0) return null; ILight s = rec; spare = 0; Stopwatch t = Stopwatch.StartNew(); string all = ""; int n = 0; s.Rest(); foreach (short[] x in whole) { if (s.Take(x)) all += " " + s.Whole(); if (++n >= 6 && t.ElapsedMilliseconds * whole.Count / n > Brief) { s.Rest(); dull++; all = null; break; } } if (all != null) { dull = 0; all = (all + " " + s.Rest()).Trim(); } if (Waiting > 5) { catching = true; behind = Waiting; } /* being behind now is not being slow */ return all;
        }
        void Good(IFine k, short[] b, short[] raw, bool all) // all: said before it was ready, so everything is examined
        {
            Again.Third = Third; if (!all && !k.Talking && Flat) { skipped.Enqueue(raw); if (skipped.Count > Kept) skipped.Dequeue(); } else { while (skipped.Count > 0) k.Feed(skipped.Dequeue()); k.Feed(raw); }
            if (small != null && Apart && !k.Talking && ++spare >= Spare) { small.Dispose(); small = null; } whole.Add((short[])b.Clone()); if (!k.Talking && whole.Count > 5) whole.RemoveRange(0, whole.Count - 5); }
        /// It is ready: it hears everything since the beginning, faster than it was said, and what the small one wrote meanwhile is forgotten.
        void Replay(IFine k) { catching = true; behind = int.MaxValue / 2; waiting = false; owed.Clear(); owes = false; Take(); while (held.Count > 0 && !gone) { short[][] p = held.Dequeue(); Good(k, p[0], p[1], true); if (k.Talking) Trace.Voice++; } behind = Waiting; }
        /// It is not coming, or takes too long: what the small one wrote is what there is.
        void Give() { waiting = false; held.Clear(); List<string> all = new List<string>(owed); owed.Clear(); owes = false; foreach (string t in all) Done(t); }
        /// In the middle of a sentence or not, the small one goes on from the beginning of it, and the memory of the large model is given back.
        void Pass() { List<short[]> left = new List<short[]>(whole); whole.Clear(); deep = catching = false; Rest(); skipped.Clear(); foreach (short[] x in left) Little(x, Gate.Loud(x)); }
        void Open()
        {
            IFine k = null; try { k = Fine(tongue, delegate { return gone; }); if (k != null) { k.Final = Done; k.Partial = delegate(string t) { if (Partial != null) Partial(t); }; k.Enough = delegate(string t) { int n = Enough == null ? 7 : Enough(t); return gate.Noisy ? Math.Max(8, n) : n; }; } } catch (InvalidOperationException) { } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
            lock (door) { if (k == null) bad = true; else if (!gone) { keen = k; k = null; } opening = false; } if (k != null) k.Dispose();
        }
        void Rest() { lock (door) { IFine k = keen; keen = null; if (k != null) k.Dispose(); } }
        /// No more sound is coming: what was being said is written down now.
        public void Finish() { if (!Apart) { Flush(); return; } if (hand == null) return; flushed.Reset(); lock (line) { line.Enqueue(new short[0]); System.Threading.Monitor.Pulse(line); } flushed.Wait(45000); }
        void Flush()
        {
            if (waiting) { for (int i = 0; i < 800 && opening && !gone; i++) Thread.Sleep(25); IFine k = keen; if (k != null) Replay(k); else Give(); } catching = false;
            if (deep && keen != null) { Again.Third = Third; keen.End(); whole.Clear(); return; } for (int i = 0; i < 10; i++) Little(new short[Slice], 0); string t = rec.Rest(); last = ""; talking = false; still = long_ = 0; Done(t);
        }
        /// The same words by several ways into the computer: how sure the better one is of each. It works only in the pauses, and whoever speaks goes first. null for the ones it could not look at.
        internal void Weigh(List<short[]> clips, Action<Weight[]> done)
        {
            if (!Apart) return; Begin(); lock (line) { job = delegate { Weight[] all = new Weight[clips.Count]; weighing = true; try { for (int i = 0; i < clips.Count; i++) { if (keen == null || !deep || clips[i] == null) continue; all[i] = keen.Weigh(clips[i], Between); } } finally { weighing = false; if (Waiting > 5) { catching = true; behind = Waiting; } } done(all); }; System.Threading.Monitor.Pulse(line); }
        }
        /// Called inside the comparison: hears what arrived meanwhile. false: give the comparison up.
        bool Between() { while (true) { short[] b; if (gone || Light != null && Light() || Waiting > Pace.Late) return false; lock (line) { if (line.Count == 0) return true; b = line.Dequeue(); } Next(b); } }
        /// With hiss the small one would examine everything, all the time. The detector costs a tenth of that, and only lets it work when there is a voice. true: this piece waits.
        bool Barred(short[] b, short[] raw)
        {
            if (!Apart || !Eye()) return false; away = Voice(raw) ? 0 : Math.Min(1000, away + 1); if (!talking && away > 12) { if (!shut) { shut = true; string t = small == null ? "" : small.Rest(); last = ""; still = long_ = 0; Done(t); } behind_.Enqueue((short[])b.Clone()); if (behind_.Count > 8) behind_.Dequeue(); return true; } if (shut) { shut = false; while (behind_.Count > 0) rec.Take(behind_.Dequeue()); } return false;
        }
        readonly Gate gate = new Gate(); /// The microphone hisses all the time.
        public bool Noisy { get { return gate.Noisy; } }
        /// With a hissing microphone the loudness says nothing: everything is examined, and the words themselves tell when somebody began and stopped speaking.
        void Through(short[] b)
        {
            before.Clear(); long_++; if (rec.Take(b)) { string t = rec.Whole(); last = ""; talking = false; still = long_ = 0; Done(t); return; }
            string p = rec.Part(); if (p != last) { last = p; still = 0; if (Partial != null) Partial(p); } else still++; talking = p != ""; if (!(talking && still >= (Enough == null || still < 3 ? 7 : Enough(last)) + 3) && long_ < (talking ? 150 : 100)) return; string rest = rec.Rest(); last = ""; talking = false; still = long_ = 0; Done(rest);
        }
        void Done(string t) { if (t == "") return; if (waiting) { owed.Add(t); owes = true; return; } Trace.Words += t.Split(' ').Length; if (Final != null) Final(t); }
        public void Dispose()
        {
            lock (door) gone = true; lock (line) System.Threading.Monitor.PulseAll(line); if (hand != null && !hand.Join(10000)) return; /* still inside the library: taking the memory from under it would close the program */ for (int i = 0; i < 400 && opening; i++) Thread.Sleep(25); Rest(); Shut(); if (small != null) small.Dispose();
        }
    }

    /// Where the sound comes from: a tenth of a second at a time, 16 kHz, one channel. False when the device is gone.
    public interface ISource : IDisposable { bool Read(short[] b); }

    /// The microphone Windows uses by default.
    public sealed class Mic : ISource
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
        [DllImport("winmm")] static extern int waveInOpen(out IntPtr h, uint device, ref Format f, IntPtr call, IntPtr data, uint flags); [DllImport("winmm")] static extern int waveInPrepareHeader(IntPtr h, IntPtr header, int size); [DllImport("winmm")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr header, int size); [DllImport("winmm")] static extern int waveInAddBuffer(IntPtr h, IntPtr header, int size); [DllImport("winmm")] static extern int waveInStart(IntPtr h); [DllImport("winmm")] static extern int waveInReset(IntPtr h); [DllImport("winmm")] static extern int waveInClose(IntPtr h);
        /// Windows has a switch that keeps every ordinary program away from the microphone. It is the user's to turn on; saying that there is no microphone would send them looking in the wrong place.
        internal static bool Denied { get { return Fake ?? Off(@"HKEY_LOCAL_MACHINE", "") || Off(@"HKEY_CURRENT_USER", "") || Off(@"HKEY_CURRENT_USER", @"\NonPackaged"); } } internal static bool? Fake;
        static bool Off(string root, string which) { try { return "Deny".Equals(Microsoft.Win32.Registry.GetValue(root + @"\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone" + which, "Value", null) as string, StringComparison.OrdinalIgnoreCase); } catch (System.Security.SecurityException) { return false; } catch (IOException) { return false; } }
        /// The page of Windows where it is turned on.
        internal static void Settings() { try { using (Process.Start("ms-settings:privacy-microphone")) { } } catch (System.ComponentModel.Win32Exception) { } }
        const int Head = 48, Many = 8, Bytes = Hearer.Slice * 2; IntPtr h, mem; readonly AutoResetEvent full = new AutoResetEvent(false); int next; bool bad;
        public Mic() : this(Hearer.Rate) { }
        internal Mic(int hertz)
        {
            Format f = new Format(); f.Tag = 1; f.Channels = 1; f.Rate = (uint)hertz; f.Bits = 16; f.Align = 2; f.Bytes = f.Rate * 2; if (waveInOpen(out h, uint.MaxValue, ref f, full.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) { h = IntPtr.Zero; throw new IOException(Lang.T("Não encontrei um microfone, ou o Windows não deixou usar.")); } mem = Marshal.AllocHGlobal(Many * (Head + Bytes)); for (int i = 0; i < Many * (Head + Bytes); i += 8) Marshal.WriteInt64(mem, i, 0);
            for (int i = 0; i < Many; i++) { Marshal.WriteIntPtr(At(i), 0, new IntPtr(mem.ToInt64() + Many * Head + i * Bytes)); Marshal.WriteInt32(At(i), 8, Bytes); waveInPrepareHeader(h, At(i), Head); waveInAddBuffer(h, At(i), Head); } waveInStart(h);
        }
        IntPtr At(int i) { return new IntPtr(mem.ToInt64() + i * Head); }
        public bool Read(short[] b) { if (bad) return false; Stopwatch t = Stopwatch.StartNew(); while ((Marshal.ReadInt32(At(next), 24) & 1) == 0) { if (t.ElapsedMilliseconds > 3000) return false; full.WaitOne(200); } int n = Marshal.ReadInt32(At(next), 12) / 2; Array.Clear(b, 0, b.Length); Marshal.Copy(Marshal.ReadIntPtr(At(next), 0), b, 0, Math.Min(n, b.Length)); if (waveInAddBuffer(h, At(next), Head) != 0) bad = true; next = (next + 1) % Many; return true; }
        public void Dispose() { if (h == IntPtr.Zero) return; waveInReset(h); for (int i = 0; i < Many; i++) waveInUnprepareHeader(h, At(i), Head); waveInClose(h); h = IntPtr.Zero; Marshal.FreeHGlobal(mem); full.Dispose(); }
    }

    /// What the computer is playing, for the captions. The sound still goes to the speakers as always.
    public sealed class Loop : ISource, IPlaying
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevices { [PreserveSig] int Enum(int flow, int state, out IntPtr list); [PreserveSig] int Default(int flow, int role, out IDevice device); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid iid, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IClient { [PreserveSig] int Initialize(int share, uint flags, long length, long period, IntPtr format, IntPtr session); [PreserveSig] int Size(out uint frames); [PreserveSig] int Latency(out long l); [PreserveSig] int Padding(out uint p); [PreserveSig] int Supported(int share, IntPtr format, IntPtr closest); [PreserveSig] int Mix(out IntPtr format); [PreserveSig] int Period(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int Event(IntPtr h); [PreserveSig] int Service(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICapture { [PreserveSig] int Buffer(out IntPtr data, out uint frames, out uint flags, out ulong a, out ulong b); [PreserveSig] int Release(uint frames); [PreserveSig] int Next(out uint frames); }
        IClient client; ICapture capture; readonly int channels, rate, bits; readonly Queue<short> ready = new Queue<short>(); double sum, at; int count; float[] raw = new float[0]; short[] raw16 = new short[0]; bool bad;
        public Loop()
        {
            IDevice d; object o; Guid id = typeof(IClient).GUID; IntPtr f; if (((IDevices)new Devices()).Default(0, 0, out d) != 0 || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0) throw new IOException(Lang.T("Não encontrei a saída de som.")); client = (IClient)o; if (client.Mix(out f) != 0) throw new IOException(Lang.T("Não consegui ler a saída de som.")); channels = Marshal.ReadInt16(f, 2); rate = Marshal.ReadInt32(f, 4); bits = Marshal.ReadInt16(f, 14); int r = client.Initialize(0, 0x20000, 10000000, 0, f, IntPtr.Zero); Marshal.FreeCoTaskMem(f); id = typeof(ICapture).GUID; if (r != 0 || bits != 32 && bits != 16 || client.Service(ref id, out o) != 0) throw new IOException(Lang.T("Não consegui ler a saída de som.")); capture = (ICapture)o; client.Start();
        }
        public bool Read(short[] b)
        {
            Stopwatch t = Stopwatch.StartNew(); while (ready.Count < b.Length && !bad && t.ElapsedMilliseconds < 150)
            {
                uint n; if (capture.Next(out n) != 0) { bad = true; break; } if (n == 0) { Thread.Sleep(20); continue; } IntPtr p; uint flags; ulong x, y; if (capture.Buffer(out p, out n, out flags, out x, out y) != 0) { bad = true; break; } int all = (int)n * channels; if (bits == 32) { if (raw.Length < all) raw = new float[all]; Marshal.Copy(p, raw, 0, all); } else { if (raw16.Length < all) raw16 = new short[all]; Marshal.Copy(p, raw16, 0, all); }
                for (int i = 0; i < n; i++) { double v = 0; if ((flags & 2) == 0) for (int c = 0; c < channels; c++) v += bits == 32 ? raw[i * channels + c] : raw16[i * channels + c] / 32768.0; Push(v / channels); } capture.Release(n);
            }
            for (int i = 0; i < b.Length; i++) b[i] = ready.Count > 0 ? ready.Dequeue() : (short)0; return !bad;
        }
        int IPlaying.Hertz { get { return rate; } }
        /// Everything that is waiting, in two channels and at its own speed, for who listens from far.
        bool IPlaying.Drain(List<short> to)
        {
            uint n; while (!bad) { if (capture.Next(out n) != 0) { bad = true; break; } if (n == 0) break; IntPtr p; uint flags; ulong x, y; if (capture.Buffer(out p, out n, out flags, out x, out y) != 0) { bad = true; break; } int all = (int)n * channels, right = channels > 1 ? 1 : 0; if (bits == 32) { if (raw.Length < all) raw = new float[all]; Marshal.Copy(p, raw, 0, all); } else { if (raw16.Length < all) raw16 = new short[all]; Marshal.Copy(p, raw16, 0, all); } bool mute = (flags & 2) != 0; for (int i = 0; i < n; i++) for (int c = 0; c < 2; c++) { int at = i * channels + c * right; to.Add(mute ? (short)0 : bits == 32 ? (short)Math.Max(-32768, Math.Min(32767, raw[at] * 32767)) : raw16[at]); } capture.Release(n); } return !bad;
        }
        /// Averages the samples that fall in each sixteen-thousandth of a second.
        void Push(double v) { sum += v; count++; at += Hearer.Rate; if (at < rate) return; at -= rate; if (ready.Count < Hearer.Rate * 5) ready.Enqueue((short)Math.Max(-32768, Math.Min(32767, sum / count * 32767))); sum = 0; count = 0; }
        public void Dispose() { if (client != null) { client.Stop(); Marshal.FinalReleaseComObject(capture); Marshal.FinalReleaseComObject(client); client = null; } }
    }

    /// Saying things out loud, with a voice of Windows or, if the user chose it, with one of Gemini.
    public static class Speech
    {
        const string Busy_ = "BoxBox.Speaking"; static readonly EventWaitHandle hush = new EventWaitHandle(false, EventResetMode.ManualReset, "BoxBox.Hush");
        /// True: whoever is speaking, in this process or in another, stops.
        public static bool Stop { get { return hush.WaitOne(0); } set { if (value) hush.Set(); else hush.Reset(); } }
        /// Somebody, in this process or another, is speaking now.
        public static bool Busy { get { Mutex m; try { if (!Mutex.TryOpenExisting(Busy_, out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return false; } } }
        static object Call(object o, string name, params object[] a) { return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, a); }
        static object Get(object o, string name) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null); }
        static void Set(object o, string name, object v) { o.GetType().InvokeMember(name, BindingFlags.SetProperty, null, o, new object[] { v }); }
        /// The first Brazilian voice, among the classic ones and the ones Windows downloads today. null when there is none.
        static object Token()
        {
            foreach (string place in new string[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices" }) try { object c = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectTokenCategory")); Call(c, "SetId", place, false); object l = Call(c, "EnumerateTokens", Lang.En ? "Language=409" : "Language=416", ""); if ((int)Get(l, "Count") > 0) return Call(l, "Item", 0); } catch (Exception) { } return null;
        }
        /// Does this Windows speak Portuguese?
        public static bool Windows { get { return Token() != null; } }
        /// What is written for the eyes becomes what is good for the ears.
        public static string Clean(string s) { s = Regex.Replace(s ?? "", @"\n?Fontes: .*$", "", RegexOptions.Singleline); s = Regex.Replace(s, @"https?://\S+", ""); s = Regex.Replace(s, @"\s*\n\s*•?\s*", ". ").Replace("°C", Lang.En ? " degrees" : " graus").Replace("•", "").Replace("“", "").Replace("”", "").Replace("\"", "").Replace("FPS", Lang.En ? "frames per second" : "quadros por segundo").Replace(" h ", Lang.En ? " hours " : " horas "); s = Regex.Replace(s, @"[:.]\s*\.", "."); return Regex.Replace(s, @"\s+", " ").Trim(); }
        /// Speaks and only then returns. False when there was no voice to do it.
        public static bool Say(string text, Habits h)
        {
            if (h.Voice == "off" || h.Mode == "quiet") return false; text = Clean(text); if (text == "") return false; bool alone = !Busy; if (alone) Stop = false; /* somebody else speaking may have just been told to stop, and that order is not mine to take back */ using (Mutex m = new Mutex(false, Busy_)) using (Saying told = new Saying())
            {
                bool mine = false; try { for (int i = 0; i < 150 && !mine; i++) { try { mine = m.WaitOne(100); } catch (AbandonedMutexException) { mine = true; } if (!alone && Stop) return true; /* who asked for silence does not want the next in line either */ } if (!mine) return false; told.Begin(text); if (h.Voice == "real" && Mouth.Say(text, h)) return true; if (Stop) return true; if (h.Voice == "gemini" && Ai.Ready) try { Play(Ai.Speak(text, h.Speaker ?? Ai.Speakers[0], 9000), h.Volume); return true; } catch (AiError) { } return Local(text, h); } finally { if (mine) { told.Over(); m.ReleaseMutex(); } }
            }
        }
        /// The voice of Windows into numbers instead of into the air. null when there is none.
        internal static short[] Record(string text, int hertz)
        {
            object token = Token(); if (token == null) return null; try { object v = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")), m = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream")), f = Get(m, "Format"); Set(f, "Type", 38); Set(m, "Format", f); Set(v, "Voice", token); Set(v, "AllowAudioOutputFormatChangesOnNextSet", false); o_(v, m); Call(v, "Speak", text, 0); byte[] b = Get(m, "GetData") as byte[]; if (b == null) b = Call(m, "GetData") as byte[]; Marshal.FinalReleaseComObject(v); if (b == null || b.Length < 1000) return null; short[] s = new short[b.Length / 2]; Buffer.BlockCopy(b, 0, s, 0, s.Length * 2); return Film.Stretch(s, 48000); } catch (TargetInvocationException) { return null; } catch (COMException) { return null; }
        }
        static void o_(object v, object m) { v.GetType().InvokeMember("AudioOutputStream", BindingFlags.PutRefDispProperty, null, v, new object[] { m }); }
        static bool Local(string text, Habits h)
        {
            object token = Token(); if (token == null) return false; try { object v = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")); Set(v, "Voice", token); Set(v, "Rate", h.Rate); Set(v, "Volume", h.Volume); Call(v, "Speak", text, 1); while (!(bool)Call(v, "WaitUntilDone", 40)) if (Stop) { Call(v, "Speak", "", 3); break; } Marshal.FinalReleaseComObject(v); return true; } catch (TargetInvocationException) { return false; } catch (COMException) { return false; }
        }
        /// Puts a header when the sound came without one and lowers the volume. Internal for the tests.
        internal static byte[] Wav(byte[] b, int volume)
        {
            if (b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F') { MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + b.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(24000); w.Write(48000); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(b.Length); w.Write(b); b = m.ToArray(); }
            if (volume < 100 && BitConverter.ToInt16(b, 34) == 16) for (int i = 44; i + 1 < b.Length; i += 2) { short x = (short)(BitConverter.ToInt16(b, i) * volume / 100); b[i] = (byte)x; b[i + 1] = (byte)(x >> 8); } return b;
        }
        static void Play(byte[] b, int volume) { b = Wav(b, volume); int each = Math.Max(8000, BitConverter.ToInt32(b, 28)); using (MemoryStream m = new MemoryStream(b)) using (System.Media.SoundPlayer p = new System.Media.SoundPlayer(m)) { try { p.Play(); } catch (InvalidOperationException) { return; } Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < (b.Length - 44) * 1000L / each + 150) { if (Stop) { p.Stop(); return; } Thread.Sleep(50); } } }
    }

    /// What the listening process is doing now, for the window to show. Never written to the disk.
    public sealed class Pulse : IDisposable
    {
        const int Size = 2048, Long = 262144; internal static string Channel = "BoxBox.Pulse"; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; public Pulse() { map = MemoryMappedFile.CreateOrOpen(Channel, Size + Long); view = map.CreateViewAccessor(); }
        public const int Off = 0, Loading = 1, Listening = 2, NoMic = 3, Broken = 4, Thinking = 5, Speaking = 6, Barred = 7; // Barred: Windows does not let programs use the microphone
        public int State { get { return view.ReadByte(0); } set { view.Write(0, (byte)value); } } public bool Call { get { return view.ReadByte(1) != 0; } set { view.Write(1, (byte)(value ? 1 : 0)); } } /// Somebody called it and it is waiting for the sentence.
        public bool Noisy { get { return view.ReadByte(3) != 0; } set { view.Write(3, (byte)(value ? 1 : 0)); } } public bool Open { get { return view.ReadByte(2) != 0; } set { view.Write(2, (byte)(value ? 1 : 0)); } } public float Level { get { return view.ReadSingle(4); } set { view.Write(4, value); } }
        /// Which part failed the last time somebody spoke and nothing was understood; see Audition.
        public int Fault { get { return view.ReadByte(Size - 1); } set { view.Write(Size - 1, (byte)value); } }
        /// Was the last thing heard said to it: after the button or after its name? What was said to somebody else in the room is only passing by.
        public bool Meant { get { return view.ReadByte(Size - 2) != 0; } set { view.Write(Size - 2, (byte)(value ? 1 : 0)); } }
        /// How many sentences were finished so far.
        public int Count { get { return view.ReadInt32(8); } set { view.Write(8, value); } }
        public string Text { get { int n = Math.Max(0, Math.Min(Size - 18, view.ReadInt32(12))); byte[] b = new byte[n]; view.ReadArray(16, b, 0, n); return Encoding.UTF8.GetString(b); } set { byte[] b = Encoding.UTF8.GetBytes(value ?? ""); int n = Math.Min(b.Length, Size - 18); view.WriteArray(16, b, 0, n); view.Write(12, n); } }
        /// What was said around lately, so that the window can answer about it too. It lives in memory and goes away with the process.
        public string Recent { get { int n = Math.Max(0, Math.Min(Long - 4, view.ReadInt32(Size))); byte[] b = new byte[n]; view.ReadArray(Size + 4, b, 0, n); return Encoding.UTF8.GetString(b); } set { if (value.Length > 80000) value = value.Substring(value.Length - 80000); byte[] b = Encoding.UTF8.GetBytes(value); view.WriteArray(Size + 4, b, 0, b.Length); view.Write(Size, b.Length); } }
        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    /// What was heard, as it shows in the field while nothing is written there. What was said to it stays for as long as it is listening to the person; what was said to others goes away in a few seconds and is never kept.
    public sealed class Overheard
    {
        internal const int Stay = 5; string was = ""; DateTime last, first;
        /// What to show now; null for nothing. typed: what the person wrote, that always comes first and is never touched. open: it is waiting for this person to speak.
        internal string Show(string typed, string heard, bool meant, bool open, DateTime now)
        {
            heard = heard ?? ""; if (heard != was) { if (was == "" || (now - last).TotalSeconds >= Stay) first = now; was = heard; if (heard != "") last = now; } if (heard == "" || !string.IsNullOrEmpty(typed)) return null; return (meant ? open || (now - last).TotalSeconds < Stay : (now - first).TotalSeconds < Stay) ? heard : null;
        }
    }

    /// Works out what can already be done while the sentence is still being said. Only opening a program: it changes nothing, and if the sentence turns another way nothing was lost.
    public sealed class Ahead
    {
        readonly HashSet<string> done = new HashSet<string>(); public void Clear() { done.Clear(); held = null; }
        static readonly Regex Next = new Regex(@"\s+(?:e\s+)?(?:e|depois|então|aí|and|then)\s+(?:me\s+)?(?:" + Reflex.More + @"|descobr\w+|list(?:a|e|ar)|dentro|na|no)\b|\s+(?:pra|para|com|que)\s+(?=\S)|\s+(?:ach(?:a|e)|procur(?:a|e)|pesquis(?:a|e)|escrev(?:e|a)|descobr(?:e|a)|mostr(?:a|e)|entr(?:a|e))\s", RegexOptions.IgnoreCase | RegexOptions.RightToLeft); // the little "e" between two parts is often not heard
        /// Words that say when, or whether, or that it is not to be done: the name of the program was heard, and it is still not to be opened.
        const string Count = "uma?|dois|duas|tres|quatro|cinco|seis|sete|oito|nove|dez|onze|doze|treze|catorze|quatorze|quinze|dezesseis|dezessete|dezoito|dezenove|vinte|trinta|quarenta|cinquenta|sessenta", Tally = "(?:one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty|thirty|forty|fifty)";
        static readonly Regex Later = new Regex(@" (?:quando|assim que|depois (?:que|d[eoa]s?)|depois(?= $)|antes|se|caso|amanha|daqui|as (?:\d+\w*|" + Count + @"|meia)|(?:ao|a) (?:meio dia|meia noite)|em \d+\w*|(?:em|daqui a) (?:uns |umas |(?:" + Count + @"|meia|meio|alguns|algumas|poucos|poucas) )(?:(?:e )?(?:" + Count + @") )?(?:segundos?|minutos?|minutinhos?|horas?|horinhas?|dias?|instantes?|semanas?)|(?:um pouco |bem )?mais tarde|mais (?:pra|para) (?:frente|tarde|noite)|logo mais|(?:esta|hoje a) (?:noite|tarde)|(?:de|a|pela) (?:noite|tarde|manha)(?= $)|(?:n[ao]|n?esta|n?est?e|proxim[ao]) (?:segunda|terca|quarta|quinta|sexta|sabado|domingo)(?= $| feira )|tod[oa]s? (?:os |as )?(?:dias?|vez|vezes|manhas?|tardes?|noites?|hora)|cada vez|sempre|nunca|nao|ou|when|if|after|before|tomorrow|unless|later|every|never|not|or|in \d+\w*|in (?:a |an |half an? |" + Tally + @" |few |some )+(?:seconds?|minutes?|hours?|days?|while)|at (?:\d+\w*|" + Tally + @"|noon|midnight)|tonight|this (?:afternoon|evening)) "), Parts = new Regex(@"\s+(?:(?:e|depois|entao|ai|and|then)\s+)+(?:me\s+)?(?=(?:" + Reflex.More + @"|lembr\w+|anot\w+|avis\w+|diz|fala|desenha)\b)");
        static bool Waits(string clause) { return Later.IsMatch(" " + string.Join(" ", Talk.Words(clause).ToArray()) + " "); }
        /// The beginning of it, up to the first part that is not for now.
        static string Due(string said) { string p = Talk.Plain(said); int from = 0, end = 0; foreach (Match m in Parts.Matches(p)) { if (Waits(p.Substring(from, m.Index - from))) return p.Length == said.Length ? said.Substring(0, end) : ""; end = m.Index; from = m.Index + m.Length; } return !Waits(p.Substring(from)) ? said : p.Length == said.Length ? said.Substring(0, end) : ""; }
        string held; /// The same words twice in a row while nobody speaks: only then the silence is a pause, and not the space between two words.
        public bool Still(string said) { bool same = held == said; held = said; return same; }
        /// pause: the person stopped to breathe, so the last part is whole too.
        public List<Step> Hear(string said, bool pause)
        {
            List<Step> l = new List<Step>(); said = Course.Settle(said); if (said == "" || Course.Turning(said) || Preview.Asked(said)) return l; string ready = said; if (!pause) { Match m = Next.Match(said); if (!m.Success || m.Index < 5) return l; ready = said.Substring(0, m.Index); } if (Cues.Unfinished(ready)) return l; ready = Due(ready); if (ready == "") return l; List<Step> plan = Reflex.Plan(ready, true); if (plan == null) return l; foreach (Step s in plan) { if (s.Verb != "abrir" || !Apps.Own(s.Target) && !Apps.Settings(s.Target) && (s.Target.IndexOf("://") >= 0 || Apps.Find(s.Target) == null)) break; if (done.Add(Talk.Plain(s.Target))) l.Add(s); } return l;
        }
        /// Is what was opened early still part of the sentence, now that it is whole?
        internal static bool Wanted(string target, string final) { if (final == "") return false; string t = Talk.Plain(target).Trim(); if ((" " + string.Join(" ", Talk.Words(final).ToArray()) + " ").Contains(" " + string.Join(" ", Talk.Words(t).ToArray()) + " ")) return (" " + string.Join(" ", Talk.Words(Due(final)).ToArray()) + " ").Contains(" " + string.Join(" ", Talk.Words(t).ToArray()) + " "); List<Step> l = Reflex.Plan(final, true); return l != null && l.Exists(delegate(Step s) { return Talk.Plain(s.Target ?? "").Trim() == t; }); }
        /// How many seconds something opened early may still be of the sentence that is ending: more than the longest one that is heard at once.
        const int Fresh = 30;
        /// What was opened early and is not wanted any more, now that the sentence is whole. What was opened long before is of another sentence, that never got here: the person may be using it, and it is left alone.
        internal static List<KeyValuePair<string, DateTime>> Astray(List<KeyValuePair<string, DateTime>> early, string final, DateTime now) { return early.FindAll(delegate(KeyValuePair<string, DateTime> x) { double old = (now - x.Value).TotalSeconds; return old >= 0 && old < Fresh && !Wanted(x.Key, final); }); }
        /// How long a silence ends the sentence, in tenths of a second: little when the request is whole, more when it was left in the middle.
        public static int Rest(string said) { if (said == null) return 7; if (Cues.Stop(said)) return 2; if (said == "") return 6; if (Cues.Unfinished(said) || Course.Turning(said)) return 12; return Reflex.Plan(said) != null ? 4 : 6; }
    }

    /// The process that listens. It exists only while the user has the microphone, or the captions, turned on. The sound
    /// is examined in memory and thrown away: it is never written to the disk nor sent anywhere.
    sealed class Ears
    {
        /// Is there somebody listening now?
        internal static bool On { get { Mutex m; try { if (!Mutex.TryOpenExisting("BoxBox.Voice", out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return false; } } }
        readonly string folder, file; readonly Link link; readonly bool once; readonly Pulse pulse = new Pulse(); readonly Listener listener = new Listener(); readonly BlockingCollection<Action> work = new BlockingCollection<Action>(), aside = new BlockingCollection<Action>(6), titles = new BlockingCollection<Action>(12);
        volatile Diary diary; volatile Wake wake; volatile bool leaving, busy; DateTime stamp, started = DateTime.Now, wait = DateTime.MinValue; Dictionary<string, GameInfo> games = new Dictionary<string, GameInfo>(); List<Failure> falls = new List<Failure>(); Thread mic, screen; readonly Saying saying = new Saying(); readonly Murmur echo = new Murmur(); Breath breath; long began; /* when somebody began to speak, in ticks */ int turn; /* goes up when what was going to be asked is no longer wanted */ readonly Musing mind = new Musing(); readonly List<Errand> errands = new List<Errand>(); /* what was asked and is not answered yet, in order */ volatile bool barred; /* the bar on the screen shows it, so the balloon does not */ DateTime reminded; volatile bool talking, called; long invited; /* called: it called this person by itself, and an answer needs no name; talking: it is answering this person out loud */ volatile string caption; string recent = ""; DateTime spoken; volatile bool meeting;
        /// Replaced by the tests: where the sound comes from (true: the microphone) and which program it talks to.
        internal static Func<bool, ISource> Source = delegate(bool room) { return room ? (ISource)new Routes() : new Loop(); }; internal static string Channel = "BoxBox";
        public static int Run(string folder, bool once)
        {
            bool first; using (Mutex one = new Mutex(true, "BoxBox.Voice", out first))
            {
                if (!first) { using (Pulse p = new Pulse()) p.Call = true; return 0; } Link l; try { l = new Link(Channel, false); } catch (FileNotFoundException) { return 2; } if (!Parcel.Get("motor").Here) return 3; Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; Ai.Use(folder); try { return new Ears(folder, l, once).Live(); } finally { l.Dispose(); }
            }
        }
        internal Ears(string where, Link l, bool single) { folder = where; file = Path.Combine(where, Diary.Name); link = l; once = single; Look(); breath = new Breath(diary.Setup.Breath); }
        void Look() { try { DateTime t = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; if (diary != null && t == stamp) return; Diary d = Diary.Load(file); if (wake == null || diary.Setup.Wake != d.Setup.Wake || diary.Setup.Learned.Count != d.Setup.Learned.Count) wake = new Wake(d.Setup.Wake, d.Setup.Learned); diary = d; stamp = t; Doubt.Learn(d); } catch (IOException) { if (diary == null) { diary = new Diary(); wake = new Wake("Box Box", null); } } catch (UnauthorizedAccessException) { if (diary == null) { diary = new Diary(); wake = new Wake("Box Box", null); } } }
        bool Edit(Action<Diary> change) { try { bool ok; diary = Diary.Edit(file, change, out ok); return ok; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        bool Hush { get { DateTime n = DateTime.Now; return diary.Setup.Mode == "quiet" || diary.Setup.Asleep(n) || meeting; } }

        volatile bool gone; /* another user of Windows has the screen: what is said in the room is not for this one */
        /// The microphone is only open for who is in front of the computer.
        internal static bool Listens(bool wanted, bool gone) { return wanted && !gone; }
        int Live()
        {
            pulse.State = Pulse.Loading; pulse.Call = false; pulse.Fault = 0; Routes.Always = !once; pressed = once; had = pulse.Count; try { games = Shelf.In(folder); falls = Failures.Load(Path.Combine(folder, "falhas.json")); } catch (Exception) { } foreach (BlockingCollection<Action> q in new BlockingCollection<Action>[] { work, aside, titles }) { BlockingCollection<Action> mine = q; Thread t = new Thread(delegate() { foreach (Action a in mine.GetConsumingEnumerable()) try { a(); } catch (AiError) { } catch (Exception e) { Show(Lang.T("Algo deu errado: ") + e.Message, true); } }); t.IsBackground = true; t.Start(); }
            if (once) lock (listener) listener.Call(DateTime.Now, 12); int beat = 0; while (!leaving)
            {
                Thread.Sleep(200); DateTime now = DateTime.Now; Fade(now); Known(); Invited(now); if (++beat % 5 == 1) taken = Senses.Talking(); if (beat % 5 == 0) { gone = !Presence_.Here(); if (gone) pulse.State = Pulse.Off; Look(); if (link.Closing || !Alive(link.Host)) break; } if (beat % 300 == 2) ThreadPool.QueueUserWorkItem(delegate { try { meeting = Agenda.Busy(diary, DateTime.Now); } catch (Exception) { } }); bool ear = (diary.Setup.Ear || once) && Parcel.Ear; string want = diary.Setup.Listen;
                if (beat % 10 == 0) { string near; lock (listener) near = listener.Recent(diary.Setup.Selling != null ? 7200 : 120, now); if (near != recent) pulse.Recent = recent = near; } if (!ear && want == null) break; if (Listens(ear, gone) && mic == null) { mic = new Thread(Listen); mic.IsBackground = true; mic.Start(); } if (Listens(want != null, gone) && screen == null) { caption = want; spoken = now; screen = new Thread(Caption); screen.IsBackground = true; screen.Start(); } if (screen != null && !screen.IsAlive) screen = null; if (mic != null && !mic.IsAlive) mic = null;
                if (gone) spoken = now; else if (want != null && (now - spoken).TotalMinutes > 30) Edit(delegate(Diary d) { d.Setup.Listen = null; d.Heard(false, Lang.T("Desliguei a legenda: 30 minutos sem ninguém falar."), now); }); bool asks = Reach.Busy && Reach.One.State == Reach.Asking; if (asks && !asking && diary.Setup.Ear) { lock (listener) listener.Call(now, 15); Beep(); } asking = asks; /* a question of the agent is answered without saying the name */ if (mind.Stopping) Quit(false); Shown(now); if (pulse.Call) { pulse.Call = false; pulse.Fault = 0; pulse.Text = ""; pulse.Meant = true; pressed = true; rescued = false; had = pulse.Count; Hearer now_ = hearer; if (now_ != null) now_.Trace = new Audition(); lock (listener) listener.Call(now, 10); Beep(); } Hint h; lock (listener) h = listener.Tick(now); if (h != null) Act(h); bool awake; lock (listener) awake = listener.Awake(now); if (weigh == 1 && (now - weighed).TotalSeconds > 40) weigh = 0; if (pressed && !awake && (now - started).TotalSeconds > 3) Unheard(); if (handed != DateTime.MinValue && !Reach.Busy && (now - handed).TotalSeconds > 8) handed = DateTime.MinValue; if (once && handed == DateTime.MinValue && !busy && work.Count == 0 && !awake && !pressed && weigh == 0 && !Untold && (now - started).TotalSeconds > 3) break;
            }
            leaving = true; Speech.Stop = true; lock (errands) foreach (Errand x in errands) x.Stop(); if (mind.Live) mind.End(Musing.None, null); pulse.State = Pulse.Off; pulse.Text = pulse.Recent = ""; pulse.Level = 0; if (mic != null) mic.Join(1500); if (screen != null) screen.Join(1500); return 0;
        }
        // ---- when the button was pressed and nothing was understood
        volatile Hearer hearer; volatile Routes routes; volatile int weigh; /* 1: the ways into the computer are being compared */ DateTime weighed; bool pressed, rescued; int had; DateTime handed = DateTime.MinValue; /* when the agent received what was said: it goes on listening until that work ends, for a change or a stop */
        /// The time to speak is over. With words, all is well; without them, the other ways may have understood; and if not, it says which part failed.
        void Unheard()
        {
            if (pulse.Count != had) { pressed = false; return; } if (weigh == 1) return; if (!rescued) { rescued = true; if (Compare(true)) { pulse.State = Pulse.Thinking; return; } } pressed = false; Hearer h = hearer; int state = pulse.State; if (state == Pulse.Thinking) pulse.State = Pulse.Listening; if (state == Pulse.Barred || state == Pulse.Broken) return; int fault = h == null ? state == Pulse.NoMic ? Audition.Silent : Audition.Opening : h.Trace.Fault; if (fault == Audition.Fine) return;
            Note(h, fault); Routes r = routes; if (r != null && (fault == Audition.NoWords || fault == Audition.Hiss || fault == Audition.Silent)) { Ways l = Ways.Load(); if (l.Settled(r.Device, !once)) { l.Forget(r.Device); l.Save(); } } /* what was decided does not work any more: the next time it is measured again */ pulse.Fault = fault; Show(Audition.Say(fault), true);
        }
        /// The same sentence by every way. rescue: nothing was understood, and the words of another way are used if they are good.
        bool Compare(bool rescue)
        {
            Hearer h = hearer; Routes r = routes; if (h == null || r == null || !r.Measuring || weigh == 1) return false; string[] names; List<short[]> clips = r.Clips(out names); r.Clear(); if (clips.TrueForAll(delegate(short[] c) { return c == null; })) return false; weigh = 1; weighed = DateTime.Now;
            h.Weigh(clips, delegate(Weight[] w) { try { bool cut = false, any = false; for (int i = 0; i < w.Length; i++) { cut |= w[i] == null && clips[i] != null; any |= w[i] != null && w[i].Tokens > 0; } if (any && !cut) r.Note(names, w); /* a comparison left in the middle says nothing */ string text = rescue ? Routes.Rescue(w) : null; if (text != null) { pulse.State = Pulse.Listening; lock (listener) listener.Call(DateTime.Now, 10); Heard(Sound.Mend(text)); } } finally { weigh = 0; } }); return true;
        }
        /// The last hearings in numbers, so that a failure can be understood later. Never a word of what was said.
        void Note(Hearer h, int fault)
        {
            if (h == null) return; Audition t = h.Trace; Routes r = routes; string line = string.Join("|", new string[] { DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "falha=" + fault, "caminho=" + (r == null ? "" : r.Way), "decimos=" + t.Pieces, "vazios=" + t.Empty, "voz=" + t.Voice, "palavras=" + t.Words, "sala=" + t.Noise.ToString("0"), "maximo=" + t.Top.ToString("0"), "chiado=" + (t.Noisy ? 1 : 0), "guardados=" + t.Late }); string at = Path.Combine(Parcel.Home, "escutas.txt");
            try { List<string> l = File.Exists(at) ? new List<string>(File.ReadAllLines(at)) : new List<string>(); l.Add(line); if (l.Count > 40) l.RemoveRange(0, l.Count - 40); File.WriteAllLines(at, l.ToArray()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static bool Alive(int id) { try { using (Process p = Process.GetProcessById(id)) return !p.HasExited; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } }

        void Listen()
        {
            while (Mic.Denied) { pulse.State = Pulse.Barred; for (int i = 0; i < 5 && !leaving; i++) Thread.Sleep(200); if (leaving || gone || !diary.Setup.Ear && !once) return; } /* nothing to hear: the model is not even opened */
            ISource early = null; try { early = Source(true); } catch (IOException) { } /* before the model, which takes a moment to open: people speak right after pressing, and Windows keeps those words meanwhile */
            Again.Soon = delegate { if (Reach.Busy) return true; lock (listener) return listener.Awake(DateTime.Now); }; Again.Mine = delegate(string t) { string mine = wake.Match(Sound.Mend(t), noisy, taken); return !string.IsNullOrEmpty(mine) && Wake.Clear(mine); }; Again.Wanted = delegate(string t) { if (Reach.Busy) return true; if (t == "") lock (listener) return listener.Awake(DateTime.Now); string s = Sound.Mend(t); return ForMe(s) != null || noisy && Wake.Perhaps(s); }; try { using (Hearer h = new Hearer(Parcel.Own)) { hearer = h; h.Apart = true; int asked = 0; bool playing = false; h.Light = delegate { if (asked++ % 10 == 0) { Stats s = link.Stats; playing = s != null && s.Game != null; } return playing; }; /* reading it is taking apart a page of text, and once a second is enough */ h.Final = delegate(string t) { Doubt.Ended(t, noisy); Heard(Sound.Mend(t)); }; h.Partial = delegate(string t) { t = Mine(Sound.Mend(t)); if (t == null) return; pulse.Meant = ForMe(t) != null; pulse.Text = t; Across(t); Before(t, false); }; h.Enough = delegate(string t) { t = Mine(Sound.Mend(t)) ?? ""; string mine = ForMe(t); int n = Ahead.Rest(mine); if (mine != null && n >= 4 && !Cues.Stop(mine)) n += breath.More; if (mine != null && ahead.Still(t)) Before(t, true); return n; }; short[] b = new short[Hearer.Slice]; while (!leaving && Listens(diary.Setup.Ear || once, gone)) { if (Mic.Denied) { pulse.State = Pulse.Barred; return; } /* the model is let go; a new thread waits for the switch */ int none = 0; bool voice = false; try { using (ISource m = early ?? Source(true)) { early = null; Routes ways = m as Routes; if (ways != null && ways.Unsettled && Keen.Here) ways.Measure(); routes = ways; pulse.State = Pulse.Listening; if (once && !begun) { begun = true; lock (listener) listener.Call(DateTime.Now, 12); } /* the time to speak counts from here, not from when the program started */ while (!leaving && Listens(diary.Setup.Ear || once, gone) && m.Read(b)) { none = Array.TrueForAll(b, delegate(short x) { return x == 0; }) ? none + 1 : 0; if (none == 20 && Mic.Denied) break; /* some versions of Windows give silence instead of refusing */ h.Feed(b); bool speaks = h.Talking; if (speaks && !voice) Interlocked.Exchange(ref began, DateTime.UtcNow.Ticks); voice = speaks; pulse.Level = (float)h.Level; pulse.Noisy = noisy = h.Noisy; lock (listener) { if (h.Talking || h.Pending) listener.Hold(DateTime.Now); /* nobody loses their turn because the better ear is still opening */ pulse.Open = listener.Awake(DateTime.Now); } } } } catch (IOException) { } if (leaving || !Listens(diary.Setup.Ear || once, gone)) break; pulse.State = Pulse.NoMic; for (int i = 0; i < 25 && !leaving; i++) Thread.Sleep(200); } } }
            catch (InvalidOperationException) { pulse.State = Pulse.Broken; Thread.Sleep(5000); } catch (DllNotFoundException) { pulse.State = Pulse.Broken; Thread.Sleep(5000); } finally { hearer = null; routes = null; if (early != null) early.Dispose(); }
        }
        // ---- while the sentence is still being said
        bool asking, begun; Ahead ahead = new Ahead(); volatile Thread opening;
        /// The part of what is being said that is for the assistant; null when it is not.
        string ForMe(string t) { string tail = wake.Match(t, noisy, taken); if (tail == null && t != "") lock (listener) if (listener.Awake(DateTime.Now) && (!taken || Wake.Clear(t))) tail = t; return tail; }
        /// Keeps up with what the program is saying, in any of its processes.
        void Known() { long id = saying.Id; if (id == 0) return; lock (echo) if (echo.Id != id) echo.Begin(id, saying.Text); }
        /// It called the user out loud, from another process: whoever is called may answer without saying its name.
        void Invited(DateTime now)
        {
            Called c = diary.Called; if (!diary.Setup.Ear || !diary.Setup.Follow || c == null || Math.Abs((now - Store.Time(c.Time)).TotalMinutes) > 2 || saying.Id == 0 || saying.Id == invited || saying.Text != Speech.Clean(c.Text)) { called = false; return; } if (saying.End == null) { called = Speech.Busy; return; } invited = saying.Id; called = false; lock (listener) if (!listener.Awake(now)) listener.Answered(now, true, true);
        }
        /// What a person said, without the voice of the program. null: it was only the program. What began after the program was silent is taken as it is.
        string Mine(string t)
        {
            if (string.IsNullOrEmpty(t) || saying.Id == 0) return t; DateTime? end = saying.End; if (end == null && !Speech.Busy || end != null && Interlocked.Read(ref began) > end.Value.AddMilliseconds(300).Ticks) return t; Known(); lock (echo) return echo.Left(t, delegate(string x) { return wake.Match(x, noisy) != null; });
        }
        /// Somebody speaks over it: it stops at once, without waiting for the sentence to end, and goes on listening. Whoever only talks nearby does not silence what is not a conversation.
        bool Across(string mine)
        {
            if (!Speech.Busy || Speech.Stop) return false; string tail = wake.Match(mine, noisy, taken); bool stop = Cues.Stop(tail ?? mine); if (!stop && !diary.Setup.Over || stop && tail == null && !diary.Setup.Over || !stop && tail == null && !talking && !called) return false; Speech.Stop = true; if (!stop) lock (listener) listener.Call(DateTime.Now, 8); return true;
        }
        /// Closes what was opened before the sentence changed its mind. Only a program that was not running when this one opened it, so nothing of the person is in it.
        void Undo(string final)
        {
            List<KeyValuePair<string, DateTime>> l; lock (early) { l = Ahead.Astray(early, final, DateTime.Now); early.Clear(); } if (l.Count == 0) return; Thread was = opening; ThreadPool.QueueUserWorkItem(delegate
            {
                if (was != null) was.Join(9000); foreach (KeyValuePair<string, DateTime> x in l) foreach (Process p in Process.GetProcesses()) using (p) try { if (p.MainWindowHandle != IntPtr.Zero && p.StartTime >= x.Value && Happens.Named(p.ProcessName, p.MainWindowTitle, x.Key)) p.CloseMainWindow(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            });
        }
        readonly List<KeyValuePair<string, DateTime>> early = new List<KeyValuePair<string, DateTime>>(); // what was opened before the sentence ended, and when
        /// Opens at once the program that was already named: when the sentence ends, it is there.
        void Before(string t, bool pause)
        {
            string mine = ForMe(t); if (mine == null || mine == "" || Speech.Busy || Reach.Busy) return; if (!warm) { warm = true; Ai.Prime(diary, Make()); Mouth.Warm(diary.Setup); } Stats now = link.Stats; Config c = link.Read(); if (now != null && now.Game != null || !c.Has("agent")) return; List<Step> l = ahead.Hear(mine, pause); if (l.Count == 0) return; string why; l.RemoveAll(delegate(Step s) { return Guard.Judge(s, null, null, mine, "", c.Agent.Never, out why) != Guard.Verdict.Go; }); if (l.Count == 0) return; Thread was = opening;
            Thread o = new Thread(delegate() { try { if (was != null) was.Join(9000); Hands h = new Hands(c.Agent.Never, delegate { return Reach.One.Game; }, IntPtr.Zero); foreach (Step s in l) { if (!Apps.Own(s.Target) && !Apps.Settings(s.Target)) lock (early) early.Add(new KeyValuePair<string, DateTime>(s.Target, DateTime.Now)); h.Act(s, null, new Sight()); } } catch (Exception) { } /* the whole sentence is done anyway when it ends */ }); o.IsBackground = true; o.SetApartmentState(ApartmentState.MTA); opening = o; o.Start();
        }
        bool warm; volatile bool taken; /* another program has the microphone open: a call, a dictation */ volatile bool noisy; // the microphone hisses, so half of the name counts as the name
        string passing = ""; DateTime passed;
        /// What was said around and was not for it does not stay written anywhere the windows can see.
        internal void Fade(DateTime now) { string t = pulse.Text; if (t != passing) { passing = t; passed = now; } else if (t != "" && !pulse.Meant && (now - passed).TotalSeconds >= Overheard.Stay) { pulse.Text = passing = ""; } }
        internal void Heard(string text)
        {
            text = Mine(text); if (text == null) { ahead.Clear(); warm = false; return; } pulse.Meant = ForMe(text) != null; pulse.Text = text; pulse.Count++; ahead.Clear(); warm = false; DateTime now = DateTime.Now; if (pressed) Note(hearer, 0); if (text.Split(' ').Length >= 3 && !Speech.Busy) Compare(false); if (Pondering && Cues.Stop(wake.Match(text, noisy) ?? text)) { Act(new Hint("stop", "")); return; } /* "para", while it thinks, needs no name */ if (Speech.Busy) { string tail = wake.Match(text, noisy, taken); Across(text); if (!Speech.Stop || Cues.Stop(tail ?? text)) return; } /* with the silence it asked for, what the person said over it is a request like any other */ if (Reach.Busy && Reach.One.State == Reach.Running && (Reach.Ends(text) || Deed.Amends(text) || Deed.Corrects(text))) { Hint c = new Hint("command", text); Act(c); return; } /* while it works, what stops or changes the work needs no name; anything else said around does */ Hint h; lock (listener) h = listener.Hear(text, now, diary, wake, noisy, taken); if (h != null) { if (h.Kind != "rule") pulse.Meant = true; Act(h); return; } bool half; lock (listener) half = listener.Halfway; if (!half) lock (early) early.Clear(); /* the sentence is over and was not for it: what was opened stays, and is not of the next one */
        }
        internal void Act(Hint h)
        {
            if (h.Kind == "bye" || h.Kind == "stop") doubted = null; if (h.Kind == "bye") { Speech.Stop = true; Show(Lang.T("Até mais.")); return; } if (h.Kind == "stop") { bool mine = Quit(true), works = Reach.Busy; if (Reach.Stop()) Show(works ? Lang.T("Parando…") : Lang.T("Parei.")); else if (!mine) Show(Lang.T("Certo.")); return; } Mouth.Warm(diary.Setup); if (h.Kind == "call") { Beep(); Begin(null); if (!barred) Show(Lang.T("Estou ouvindo.")); return; }
            if (h.Kind == "note") { if (h.Text != "") Edit(delegate(Diary d) { Jot j = new Jot(); j.Text = Talk.Upper(h.Text); j.Time = Store.Stamp(DateTime.Now); d.Notes.Add(j); d.Heard(false, Lang.T("Anotado: ") + h.Text + ".", DateTime.Now); }); Show(h.Text == "" ? Lang.T("Não ouvi nada para anotar.") : Lang.T("Anotado.")); return; }
            if (h.Kind == "rule") { aside.TryAdd(delegate { Notice(h.Rule, h.Text); }); return; } string text = Doubt.Grammar(h.Text), was_ = doubted; doubted = null; bool sure = false; if (was_ != null && (DateTime.Now - doubtedAt).TotalSeconds < 40) { int yes = Doubt.Answer(text); if (yes < 0) { Show(Lang.T("Certo, deixei para lá.")); return; } if (yes > 0) { text = was_; sure = true; } else text = Doubt.Again(text); } else if (h.First != null)
            {
                if (breath.Cut(h.Gap)) Edit(delegate(Diary d) { d.Setup.Breath = breath.More; d.Dirty = true; }); bool works = Reach.Busy && Reach.One.State == Reach.Running; if (Join_()) text = Course.Join(h.First, text); else if (!Course.Fixed(text)) text = Course.Rest(text); else if (!works) text = Course.Settle(Course.Join(h.First, text)); else if (Course.Settle(Course.Join(h.First, text)) == "") { Act(new Hint("stop", "")); Undo(""); return; } else text = Deed.Mend(h.First, null, text);
            }
            else if (breath.Whole()) Edit(delegate(Diary d) { d.Setup.Breath = breath.More; d.Dirty = true; });
            if (text.IndexOf(Deed.Wrong, StringComparison.Ordinal) < 0) text = Course.Settle(text); Undo(text); if (text == "") { Idle_(); Show(Lang.T("Certo, deixei para lá.")); return; } bool loose = !sure && Doubt.Shaky; if (loose && !Reach.Busy && Doubt.Risky(text)) { Idle_(); Confirm(text); return; } string other = Doubt.First; Errand e = new Errand(text); bool first; lock (errands) { errands.Add(e); first = errands.Count == 1; } busy = true; if (first) Begin(e); work.Add(delegate { try { if (!first && !e.Over) Begin(e); if (!e.Over && loose) { string better = e.Tether.Hold<string>(delegate { return Doubt.Fix(text, other, Lines(), Free_, Around_()); }); if (better != text) { text = better; pulse.Text = text; if (!e.Over) mind.Heard(text); } } if (!e.Over) Answer(text, e); } catch (AiError x) { if (e.End()) Lost(e, x.Say); } catch (Exception x) { if (e.End()) Lost(e, Lang.T("Algo deu errado: ") + x.Message); } finally { e.End(); lock (errands) errands.Remove(e); if (work.Count == 0) busy = false; } });
        }
        string doubted; DateTime doubtedAt; // a request that was not heard well and cannot be undone: it waits for a yes
        /// Says back what it understood and waits. Nothing was done yet.
        void Confirm(string text)
        {
            string ask = Lang.T("Entendi “") + Spot.Short(text, 120) + Lang.T("”. É isso?"); doubted = text; doubtedAt = DateTime.Now; Show(ask, Mute_); lock (listener) listener.Call(DateTime.Now, 15); int id = Interlocked.Increment(ref turn); work.Add(delegate { if (Hush || id != turn) return; pulse.State = Pulse.Speaking; talking = true; Speech.Say(ask, diary.Setup); talking = false; pulse.State = Pulse.Listening; doubtedAt = DateTime.Now; lock (listener) if (!listener.Awake(DateTime.Now.AddSeconds(10))) listener.Call(DateTime.Now, 12); });
        }
        /// The last sentences of this person, for what they usually say.
        List<string> Lines() { List<string> l = new List<string>(); List<Line> t = diary.Talk; for (int i = Math.Max(0, t.Count - 600); i < t.Count; i++) if (t[i].Mine && t[i].Text != null) l.Add(t[i].Text); return l; }
        /// What was answered here lately, and the names of the last files: what this computer knows of how the words of this person go together.
        List<string> Around_() { List<string> l = Doubt.Files(); List<Line> t = diary.Talk; for (int i = Math.Max(0, t.Count - 400); i < t.Count; i++) if (t[i].Text != null) l.Add(t[i].Text.Length > 4000 ? t[i].Text.Substring(0, 4000) : t[i].Text); return l; }
        /// The intelligence of this computer may be asked: it is chosen, and no game is using the machine. One of the internet is not asked for this.
        bool Free_ { get { Stats s = link.Stats; return Ai.Ready && Maker.Get(Thinker.Now.Use).Local && (s == null || s.Game == null); } }
        Around Make() { Around a = new Around(); a.Spoken = true; a.Stats = link.Stats ?? new Stats(); a.Config = link.Read(); a.Games = games; a.Falls = falls; a.Now = DateTime.Now; a.Read = delegate { return Diary.Load(file); }; a.Edit = delegate(Action<Diary> c) { Edit(c); }; a.Apply = delegate(Action<Config> c) { Config x = link.Read(); c(x); link.Write(x, true); }; a.Command = delegate(int c) { Order(c); }; a.Heard = delegate(int s) { lock (listener) return listener.Recent(s, DateTime.Now); }; a.Step = delegate(string s) { Show(s); }; return a; }

        // ---- what is seen of it, and how it is stopped
        /// Something was asked, or it was only called: it shows on the screen at once. With a game or anything filling the screen no window comes up: what is said goes over the game, as every other notice.
        void Begin(Errand e)
        {
            string who = e == null ? "" : Musing.Mind(); lock (mind) mind.Begin(e == null ? Musing.Hearing : Musing.Thinking, e == null ? "" : Talk.Upper(e.Text), who); if (e != null) pulse.State = Pulse.Thinking; reminded = DateTime.Now; Stats s = link.Stats; bool game = s != null && s.Game != null; sentAt = DateTime.Now; barred = !game && !Senses.Filled && !Reach.Busy && Reach.Call(Reach.Heard, null, false); if (!barred && e != null) Show(Lang.T("Entendi “") + Spot.Short(e.Text, 120) + Lang.T("”. Diga “para” para eu parar."));
        }
        DateTime sentAt; internal static int Slow = 6000; // when the bar was asked to show it, and how many milliseconds it has to say that it did: more than that and the agent did not open
        /// The bar was asked to show it and did not say yet that it does. What was handed to the agent is told by the agent.
        bool Untold { get { int s = mind.State; return barred && s != Musing.None && s != Musing.Handed && (mind.Refused || !mind.Seen); } }
        /// The bar was asked, and is taken or never came: what is going on is told by the balloon instead, and so is an answer that was already given.
        void Unbarred(DateTime now)
        {
            if (!barred || !Untold || !mind.Refused && (now - sentAt).TotalMilliseconds < Slow) return; barred = false; reminded = now; int s = mind.State; string said = s == Musing.Thinking ? "" : mind.Said, asked = mind.Asked, say = s == Musing.Hearing ? Lang.T("Estou ouvindo.") : said != "" ? said : asked == "" ? "" : Lang.T("Entendi “") + Spot.Short(asked, 120) + Lang.T("”. Diga “para” para eu parar."); bool last_ = said != "" && Mute_; ThreadPool.QueueUserWorkItem(delegate { Show(say, last_); });
        }
        bool Mute_ { get { return diary.Setup.Voice == "off" || diary.Setup.Mode == "quiet"; } }
        /// What is going on, in the place where it is being shown.
        void Told(string text) { mind.Step = text; if (!barred) Show(text); }
        /// From time to time: over a game it says again that it is still thinking, and a call that nobody followed goes away.
        internal void Shown(DateTime now)
        {
            if (barred && Reach.One.Game != 0) barred = false; /* a game opened, and the bar went away */ Unbarred(now); if (!barred && mind.Seen && Reach.One.Game == 0) barred = true; /* the bar took long to open and is showing it now: from here on only one of the two tells */ int s = mind.State; if (s == Musing.Hearing) { bool awake; lock (listener) awake = listener.Awake(now); if (!awake && now > reminded.AddSeconds(1)) lock (mind) if (mind.State == Musing.Hearing) mind.End(Musing.None, null); /* the request may have just begun in the thread that listens */ } else if (s == Musing.Thinking && !barred && (now - reminded).TotalSeconds >= 15) { reminded = now; string say = Musing.Tell(s, mind.Seconds, mind.Step); ThreadPool.QueueUserWorkItem(delegate { Show(say); }); }
        }
        bool Pondering { get { lock (errands) return errands.Exists(delegate(Errand x) { return !x.Over; }); } }
        /// It did not work out: the conversation keeps what was asked and why there is no answer.
        void Lost(Errand e, string say) { Edit(delegate(Diary d) { Keep_(d, e); e.Says(d, say, DateTime.Now, null); }); mind.Kept = true; Failed(say); }
        static void Keep_(Diary d, Errand x) { x.Keep(d, x.Text, DateTime.Now); }
        void Failed(string say) { mind.End(Musing.Failed, say); if (!barred) Show(say, true); pulse.State = Pulse.Listening; }
        /// Everything asked by voice and not answered yet ends here: the AI is cut, nothing else is said or done, and the conversation says so. all: also what was waiting for its turn to be spoken. False when there was nothing to stop.
        bool Quit(bool all)
        {
            Speech.Stop = true; lock (listener) listener.Drop(); if (all) Interlocked.Increment(ref turn); List<Errand> cut = new List<Errand>(); lock (errands) foreach (Errand x in errands) if (x.Stop()) cut.Add(x); if (cut.Count == 0) { if (mind.State == Musing.Hearing) lock (listener) listener.Answered(DateTime.Now, false); int s = mind.State; bool idle; lock (errands) idle = errands.Count == 0; if (s == Musing.Answering) mind.End(Musing.Done, null); else if (s == Musing.Hearing || s == Musing.Thinking && idle) mind.End(Musing.None, null); return false; }
            string said = Lang.T("Parei."); Edit(delegate(Diary d) { foreach (Errand x in cut) Keep_(d, x); cut[cut.Count - 1].Says(d, said, DateTime.Now, null); }); mind.Kept = true; mind.End(Musing.Halted, said); pulse.State = Pulse.Listening; if (!barred) Show(said); return true;
        }
        /// Nothing took the place of what was joined: it was given up, or waits for a yes. Without this the bar would say for ever that it is thinking.
        void Idle_() { if (mind.State != Musing.Thinking || Pondering) return; mind.End(Musing.None, null); pulse.State = Pulse.Listening; }
        /// What was being thought about is only the beginning of what is being said: it ends without a word, and the whole sentence takes its place. False when nothing was.
        bool Join_() { bool any = false; lock (errands) foreach (Errand x in errands) any |= x.Stop(); return any; }

        void Answer(string text, Errand e)
        {
            Mouth.Warm(diary.Setup); if (Regex.IsMatch(Talk.Plain(text), "^(?:anota|anote|anotar)(?: ai| isso)?$")) { e.End(); mind.End(Musing.None, null); lock (listener) listener.Note(DateTime.Now); Show(Lang.T("Pode falar. Anoto por 30 segundos.")); Beep(); return; }
            pulse.State = Pulse.Thinking; Around a = Make(); a.Step = delegate(string s) { if (!e.Over) Told(s); }; e.Tether.Tie(a); Reply r = null; Edit(delegate(Diary d) { if (e.Over) return; r = Brain.Answer(text, d, a); if (r.Later == null && r.Act == null) e.End(); e.Keep(d, text, a.Now); if (r.Later == null && r.Act == null) d.Heard(false, r.Text, a.Now); }); if (r == null) { if (e.End()) Failed(Lang.T("Não consegui abrir o arquivo da conversa.")); return; } mind.Kept = true; if (r.Change != null) a.Apply(r.Change); if (r.Page != null) { link.Page = Array.IndexOf(Link.Pages, r.Page) + 1; Order(7); } else if (r.Command > 0) Order(r.Command); if (r.Act != null) { Told(r.Text); if (!e.After(opening, 9000)) return; opening = null; /* opening it twice would open two; and until here "para" still stops it */ handed = DateTime.Now; mind.End(Musing.Handed, r.Text); if (!Reach.Ask(r.Act)) Failed(Lang.T("O Windows não deixou abrir o agente.")); pulse.State = Pulse.Listening; return; } string say = r.Text;
            if (r.Later != null)
            {
                Told(r.Text); string got = null; Exception bad = null; Func<string> later = r.Later; ManualResetEventSlim ready = new ManualResetEventSlim(); /* let go by itself: whoever is thinking may outlive this wait */ ThreadPool.QueueUserWorkItem(delegate { try { got = e.Tether.Hold<string>(later); } catch (Exception x) { bad = x; } finally { ready.Set(); } });
                for (int i = 0; i < 18 && !e.Over; i++) if (ready.Wait(100)) break; if (!ready.IsSet && !e.Over && !Hush && diary.Setup.Voice == "windows") Speech.Say(Lang.T("Deixa eu ver."), diary.Setup); while (!e.Over && !ready.Wait(100)) { } if (!e.End()) return; /* stopped, or part of a longer request: what it was finding is not wanted any more */ say = bad != null ? Lang.T("Não consegui a resposta agora. Tente de novo.") : got; Edit(delegate(Diary d) { e.Says(d, say, DateTime.Now, a.Made); }); if (bad != null) { Failed(say); return; }
            }
            mind.Answer(say); if (!barred) Show(say, Mute_); pulse.State = Pulse.Speaking; talking = diary.Setup.Follow; bool spoke = !Hush && Speech.Say(say, diary.Setup); talking = false; bool cut = spoke && Speech.Stop; lock (listener) if (!cut || !listener.Awake(DateTime.Now)) listener.Answered(DateTime.Now, diary.Setup.Follow, diary.Setup.Chat); /* whoever spoke over it already has the turn */ if (mind.State == Musing.Answering) mind.End(Musing.Done, null); pulse.State = Pulse.Listening; if (r.Later != null) aside.TryAdd(delegate { Ai.Learn(Make()); Topic.Baptize(Make()); });
        }

        // ---- what it notices by itself
        static bool Tired { get { System.Windows.Forms.PowerStatus p = System.Windows.Forms.SystemInformation.PowerStatus; return p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline && p.BatteryLifePercent < .2f; } }
        void Notice(Rule r, string text)
        {
            if (Rule.Ai(r.Kind) && (!Ai.Ready || DateTime.Now < wait || Tired)) return; string say = null, log = null; try
            {
                string near; lock (listener) near = listener.Recent(60, DateTime.Now); switch (r.Kind)
                {
                    case "sum": Show(text); return; case "name": say = log = Lang.T("Falaram seu nome: “") + text + "”"; break; case "words": say = log = (r.Id == "ajuda" ? Lang.T("Alguém pediu ajuda: “") : r.Name + ": “") + text + "”"; break; case "meaning": say = log = Ai.Verify(r.Ask, near); break;
                    case "sale": Product p = diary.Setup.Products.Find(delegate(Product x) { return x.Name == diary.Setup.Selling; }); if (p != null) say = Ai.Tip(p, near); break;
                    case "promise": Pact n = Ai.Promise(near, DateTime.Now); if (n == null || diary.Pacts.Exists(delegate(Pact x) { return (DateTime.Now - Store.Time(x.Time)).TotalHours < 6 && Recall.Alike(x.What, n.What) >= .5; })) return; Edit(delegate(Diary d) { log = Lang.T("Ouvi um combinado: ") + Talk.Lower(n.What) + ". " + Brain.Promise(d, n, DateTime.Now); d.Heard(false, log, DateTime.Now); }); Show(log, true); return;
                    case "fact": string c = Ai.Claim(near); if (c == null) return; Fact f = Ai.Check(c, DateTime.Now); if (f.Verdict != "false" && f.Verdict != "vague") return; say = "“" + f.Claim + "” " + f.Say; log = f.Full; break;
                }
            }
            catch (AiError e) { if (e.Code == 429 || e.Code == 401 || e.Code == 403) wait = DateTime.Now.AddMinutes(10); return; } if (string.IsNullOrEmpty(say)) return; if (log != null) Edit(delegate(Diary d) { d.Heard(false, log, DateTime.Now); }); Show(say, true); if (r.Kind != "sale" && !Hush) System.Media.SystemSounds.Exclamation.Play();
        }

        // ---- captions
        void Caption()
        {
            string lang = caption; Tongue tongue = Tongue.Get(lang); if (tongue == null || !Parcel.Get(lang).Here) { Edit(delegate(Diary d) { d.Setup.Listen = null; d.Dirty = true; }); return; } try
            {
                using (Hearer h = new Hearer(lang)) { h.Final = delegate(string t) { spoken = DateTime.Now; if (t.Length > 1) titles.TryAdd(delegate { Title(t, tongue); }); }; short[] b = new short[Hearer.Slice]; while (!leaving && !gone && diary.Setup.Listen == lang) { try { using (ISource s = Source(diary.Setup.Room)) while (!leaving && !gone && diary.Setup.Listen == lang && s.Read(b)) if (!Speech.Busy) h.Feed(b); } catch (IOException) { } if (!leaving && diary.Setup.Listen == lang) Thread.Sleep(1500); } }
            }
            catch (InvalidOperationException) { Edit(delegate(Diary d) { d.Setup.Listen = null; d.Dirty = true; }); Show(Lang.T("O pacote de voz não abriu. Baixe de novo em Ajustes, Voz e IA."), true); }
        }
        void Title(string text, Tongue from)
        {
            string say = text; if (from.Id != Parcel.Own && Ai.Ready && DateTime.Now >= wait) try { say = Ai.Translate(text, Lang.T("português do Brasil"), from.Name); } catch (AiError e) { if (e.Code == 429 || e.Code == 401 || e.Code == 403) wait = DateTime.Now.AddMinutes(2); } Edit(delegate(Diary d) { Jot j = new Jot(); j.Text = Secrets.Cover(Talk.Upper(say)); j.Time = Store.Stamp(DateTime.Now); d.Captions.Add(j); if (d.Captions.Count > 200) d.Captions.RemoveRange(0, d.Captions.Count - 200); d.Show = j.Text; d.Soft = true; d.ShowTime = j.Time; d.Dirty = true; }); Order(6);
        }
        /// A conversation by voice says something at every moment: what it heard, that it is thinking, the answer. None of that is a notice of Windows. Loud is for what nobody asked for and is worth stopping for, for what failed, and for the answer of who keeps the voice off.
        void Show(string text, bool loud = false) { if (string.IsNullOrEmpty(text)) return; Edit(delegate(Diary d) { d.Show = text; d.Soft = !loud; d.ShowTime = Store.Stamp(DateTime.Now); d.Dirty = true; }); Order(6); }
        /// One order at a time: waits a little for the program near the clock to take the one before.
        void Order(int c) { lock (pulse) { for (int i = 0; i < 40 && link.Waiting != 0 && link.Waiting != c; i++) Thread.Sleep(50); link.Command = c; } }
        void Beep() { if (!Hush) System.Media.SystemSounds.Asterisk.Play(); }
    }
}
