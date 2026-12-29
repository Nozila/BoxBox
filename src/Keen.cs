using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// How fast the better ear is on one computer: the parts of the processor it uses at the same time and the seconds of work for each second of sound.
    internal sealed class Pace
    {
        internal const double Good = .4, Most = .7; /* Good: fast enough to stop looking. Most: above this the words would fall behind whoever speaks */ internal const int Late = 25; // tenths of a second of sound waiting: it is not keeping up
        internal readonly int Threads; internal readonly double Ratio; internal Pace(int threads, double ratio) { Threads = threads; Ratio = ratio; }
        /// How many to use, after what was measured: a number not in the list has to be tried, one in the list is the choice, and 0 means that this computer does not keep up.
        internal static int Next(List<Pace> tried, int cores)
        {
            Pace best = null, last = null, prior = null; foreach (Pace p in tried) { if (p.Ratio <= Good) return p.Threads; if (best == null || p.Ratio < best.Ratio) best = p; if (last == null || p.Threads > last.Threads) { prior = last; last = p; } } if (last == null) return 1;
            int more = last.Threads * 2; if (more <= 8 && more <= cores / 2 && (prior == null || last.Ratio < prior.Ratio * .9)) return more; return best.Ratio <= Most ? best.Threads : 0;
        }
        internal static string Machine { get { return (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "").Replace('|', ' ') + " x" + Environment.ProcessorCount; } }
        internal string Line(string machine, DateTime now) { return machine + "|" + Threads + "|" + Ratio.ToString("0.###", CultureInfo.InvariantCulture) + "|" + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }
        /// null when it is of another processor or old: a week, or a day when it did not keep up, because the computer may have been busy.
        internal static Pace Read(string line, string machine, DateTime now)
        {
            string[] p = (line ?? "").Trim().Split('|'); int n; double r; DateTime t; if (p.Length != 4 || p[0] != machine || !int.TryParse(p[1], out n) || n < 0 || n > 8 || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out r) || !DateTime.TryParseExact(p[3], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) return null; double days = (now - t).TotalDays; return days < -1 || days > (n == 0 ? 1 : 7) ? null : new Pace(n, r);
        }
    }

    /// How much of the processor the other programs take, from 0 to 1, since it was made.
    internal sealed class Rush
    {
        [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); long idle, all; TimeSpan mine; internal Rush() { Now(out idle, out all, out mine); }
        static void Now(out long idle, out long all, out TimeSpan mine) { long k, u; GetSystemTimes(out idle, out k, out u); all = k + u; using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess()) mine = p.TotalProcessorTime; }
        internal double Others { get { long i, a; TimeSpan m; Now(out i, out a, out m); double span = a - all; return span <= 0 ? 0 : Math.Max(0, Math.Min(1, (span - (i - idle) - (m - mine).Ticks) / span)); } }
    }

    /// The ear that understands better: a small detector waits for a voice, whatever the hiss, and only then a large model
    /// writes down what is said, while it is being said. All of it on the processor of this computer, through sherpa-onnx.
    internal sealed class Keen : IFine
    {
        // ---- the pieces
        internal const string Id = "atento"; const string From = "https://huggingface.co/csukuangfj2/sherpa-onnx-nemotron-3.5-asr-streaming-0.6b-320ms-int8-2026-06-11/resolve/424ce58898995b713f84341f2e1492f9207a26aa/";
        internal static Parcel Engine { get { return Parcel.Make("atento-motor", "https://api.nuget.org/v3-flatcontainer/org.k2fsa.sherpa.onnx.runtime.win-x64/2.0.4/org.k2fsa.sherpa.onnx.runtime.win-x64.2.0.4.nupkg", 9050858, "0be6ec94ff038281433a58a7f88d28f44efd33f6b2e7d72d2200e02df3f7d40d", Native + "sherpa-onnx-c-api.dll"); } }
        const string Native = @"runtimes\win-x64\native\";
        /// name, address, size and fingerprint
        internal static readonly string[][] Files = {
            new string[] { "silero_vad_v5.onnx", "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/silero_vad_v5.onnx", "2313101", "6b99cbfd39246b6706f98ec13c7c50c6b299181f2474fa05cbc8046acc274396" },
            new string[] { "tokens.txt", From + "tokens.txt", "131440", "729cc103155bafa785f9cd45746cd41cabe97eab7182fc04d594129587958f8a" },
            new string[] { "joiner.int8.onnx", From + "joiner.int8.onnx", "9504438", "4101c7c679a0bc30483794b27a059e34e79232aa2068d78d51231a22c8b0d7ce" },
            new string[] { "decoder.int8.onnx", From + "decoder.int8.onnx", "14978075", "19f9c98fc6d0a2c33a65a43b36fdb2e914c26c0aa9764be3aebc502a1e982fb0" },
            new string[] { "encoder.int8.onnx", From + "encoder.int8.onnx", "657601518", "f79c3fcc149f268b54b7d5754bdc2ba5c47c16b1fc70d15728a56f6efbf60ca5" } };
        internal static string Folder { get { return Path.Combine(Parcel.Home, Id); } }
        internal static long Bytes { get { long n = Engine.Bytes; foreach (string[] f in Files) n += long.Parse(f[2]); return n; } }
        /// Every file only gets its name after it was checked, so being there with the right size is enough.
        internal static bool Here { get { if (!Engine.Here) return false; foreach (string[] f in Files) { FileInfo i = new FileInfo(Path.Combine(Folder, f[0])); if (!i.Exists || i.Length != long.Parse(f[2])) return false; } return true; } }
        internal static bool Erase() { try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); return Engine.Erase(); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// null when it worked; otherwise what went wrong. What came stays, and the next time goes on from there.
        internal static string Fetch(Action<double> done, Func<bool> stop)
        {
            try
            {
                long all = Bytes, before = 0, free = Gguf.Free(); if (free >= 0 && free < all + (1L << 30)) return Lang.T("Falta espaço no disco: preciso de ") + Drawer.Size(all + (1L << 30)) + "."; Directory.CreateDirectory(Folder); Parcel e = Engine; if (!e.Here) { string no = e.Fetch(delegate(double p) { done(p * e.Bytes / all); }, stop); if (no != null) return no; } before = e.Bytes;
                foreach (string[] f in Files) { long from = before; string no = Gguf.Fetch(f[1], Path.Combine(Folder, f[0]), long.Parse(f[2]), f[3], delegate(long n) { done((double)(from + n) / all); }, stop); if (no != null) return no; before += long.Parse(f[2]); } return null;
            }
            catch (System.Net.WebException) { return Lang.T("A internet caiu no meio. O que já veio está guardado: é só continuar."); } catch (IOException x) { return Lang.T("Não consegui gravar: ") + x.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }

        // ---- what the library expects, field by field, in the order of its header (sherpa-onnx 2.0.4, c-api.h)
        [StructLayout(LayoutKind.Sequential)] struct Three { public IntPtr A, B, C; } [StructLayout(LayoutKind.Sequential)] struct Two { public IntPtr A, B; }
        [StructLayout(LayoutKind.Sequential)] struct Model { public Three Transducer; public Two Paraformer; public IntPtr Zipformer, Tokens; public int Threads; public IntPtr Provider; public int Debug; public IntPtr Type, Unit, Bpe, Buffer; public int BufferSize; public IntPtr Nemo, Tone, Kaldi; }
        [StructLayout(LayoutKind.Sequential)] struct Setup { public int Rate, Features; public Model Model; public IntPtr Method; public int Paths, Endpoint; public float Rule1, Rule2, Rule3; public IntPtr Hot; public float HotScore; public IntPtr Graph; public int Active; public IntPtr Rules, Archives; public float Blank; public IntPtr HotBuffer; public int HotSize; public Three Homophones; }
        [StructLayout(LayoutKind.Sequential)] struct Detector { public IntPtr Model; public float Threshold, Silence, Speech; public int Window; public float Longest; }
        [StructLayout(LayoutKind.Sequential)] struct Watch { public Detector Silero; public int Rate, Threads; public IntPtr Provider; public int Debug; public Detector Ten; }
        const string D = "sherpa-onnx-c-api"; const CallingConvention C = CallingConvention.Cdecl;
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr none, uint how);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxCreateOnlineRecognizer(ref Setup s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOnlineRecognizer(IntPtr r);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxCreateOnlineStream(IntPtr r); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOnlineStream(IntPtr s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxOnlineStreamSetOption(IntPtr s, byte[] key, byte[] value);
        [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxOnlineStreamAcceptWaveform(IntPtr s, int rate, float[] x, int n); [DllImport(D, CallingConvention = C)] static extern int SherpaOnnxIsOnlineStreamReady(IntPtr r, IntPtr s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDecodeOnlineStream(IntPtr r, IntPtr s);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxGetOnlineStreamResult(IntPtr r, IntPtr s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOnlineRecognizerResult(IntPtr x);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxGetOnlineStreamResultAsJson(IntPtr r, IntPtr s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOnlineStreamResultJson(IntPtr x);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxCreateVoiceActivityDetector(ref Watch w, float seconds); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyVoiceActivityDetector(IntPtr v); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxVoiceActivityDetectorAcceptWaveform(IntPtr v, float[] x, int n);
        [DllImport(D, CallingConvention = C)] static extern int SherpaOnnxVoiceActivityDetectorDetected(IntPtr v); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxVoiceActivityDetectorClear(IntPtr v); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxVoiceActivityDetectorReset(IntPtr v);

        /// The sizes and two places in the middle, to be compared with the ones of the library.
        internal static string Shape { get { return Marshal.SizeOf(typeof(Setup)) + " " + Marshal.SizeOf(typeof(Watch)) + " " + Marshal.OffsetOf(typeof(Setup), "HotBuffer") + " " + Marshal.OffsetOf(typeof(Watch), "Ten"); } }
        const float Pause = .5f; const int Window = 512, Tail = 9600, Longest = 25; // samples the detector looks at each time, silence that pushes the last word out, and seconds of one sentence
        internal static readonly object Door = new object(); /* one at a time changes the folder of work */ readonly List<float[]> heard = new List<float[]>(); IntPtr rec, ear, stream; readonly string language; readonly List<IntPtr> texts = new List<IntPtr>(); readonly Queue<float[]> before = new Queue<float[]>(); readonly List<float> rest = new List<float>(); double quiet, said; string last = "";
        public Action<string> Final { get; set; } public Action<string> Partial { get; set; } public Func<string, int> Enough { get; set; } public bool Talking { get; private set; }
        IntPtr Text(string s) { IntPtr p = Marshal.StringToHGlobalAnsi(s); texts.Add(p); return p; }
        static bool Loaded() { string native = Path.Combine(Path.Combine(Parcel.Home, Engine.Id), Native); return LoadLibraryEx(native + "onnxruntime.dll", IntPtr.Zero, 8) != IntPtr.Zero && LoadLibraryEx(native + "sherpa-onnx-c-api.dll", IntPtr.Zero, 8) != IntPtr.Zero; }
        /// How the detector of voices is set. Measured with hiss from 600 to 2200: this finds nine tenths of the speech, the usual .5 and .25 found eight.
        static Watch Door_(Func<string, IntPtr> text) { Watch w = new Watch(); w.Silero.Model = text("silero_vad_v5.onnx"); w.Silero.Threshold = .3f; w.Silero.Silence = Pause; w.Silero.Speech = .1f; w.Silero.Window = Window; w.Silero.Longest = 60; w.Rate = Hearer.Rate; w.Threads = 1; w.Provider = text("cpu"); return w; }
        /// The detector alone, for when the large model is away: 22 MB instead of 800, and it is looked at only when the sound changes.
        internal sealed class Lookout : ILookout
        {
            IntPtr eye; bool on; readonly List<float> rest = new List<float>(); Lookout() { }
            /// null when its pieces are not here or do not open.
            internal static ILookout Open()
            {
                if (!Here) return null; List<IntPtr> texts = new List<IntPtr>(); Lookout l = new Lookout(); try { if (!Loaded()) return null; Watch w = Door_(delegate(string s) { IntPtr p = Marshal.StringToHGlobalAnsi(s); texts.Add(p); return p; }); lock (Door) { string was = Directory.GetCurrentDirectory(); try { Directory.SetCurrentDirectory(Folder); l.eye = SherpaOnnxCreateVoiceActivityDetector(ref w, 30); } finally { Directory.SetCurrentDirectory(was); } } }
                catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (IOException) { } finally { foreach (IntPtr p in texts) Marshal.FreeHGlobal(p); } return l.eye == IntPtr.Zero ? null : l;
            }
            public bool Voice(short[] raw)
            {
                bool any = false; foreach (short x in raw) rest.Add(x / 32768f); while (rest.Count >= Window) { float[] f = rest.GetRange(0, Window).ToArray(); rest.RemoveRange(0, Window); SherpaOnnxVoiceActivityDetectorAcceptWaveform(eye, f, f.Length); bool v = SherpaOnnxVoiceActivityDetectorDetected(eye) != 0; if (on && !v) { SherpaOnnxVoiceActivityDetectorClear(eye); SherpaOnnxVoiceActivityDetectorReset(eye); } on = v; any |= v; } return any;
            }
            public void Dispose() { if (eye != IntPtr.Zero) SherpaOnnxDestroyVoiceActivityDetector(eye); eye = IntPtr.Zero; }
        }
        /// Throws InvalidOperationException when the pieces are not good. The files are opened by their short names: the folder may have accents.
        public Keen(string tongue, int threads)
        {
            language = tongue; if (!Loaded()) throw new InvalidOperationException("sherpa-onnx");
            Setup s = new Setup(); s.Rate = Hearer.Rate; s.Features = 80; s.Model.Transducer.A = Text("encoder.int8.onnx"); s.Model.Transducer.B = Text("decoder.int8.onnx"); s.Model.Transducer.C = Text("joiner.int8.onnx"); s.Model.Tokens = Text("tokens.txt"); s.Model.Threads = threads; s.Model.Provider = Text("cpu"); s.Method = Text("greedy_search"); s.Paths = 4;
            Watch w = Door_(Text); string was = Directory.GetCurrentDirectory();
            lock (Door) try { Directory.SetCurrentDirectory(Folder); rec = SherpaOnnxCreateOnlineRecognizer(ref s); ear = SherpaOnnxCreateVoiceActivityDetector(ref w, 30); } finally { Directory.SetCurrentDirectory(was); } if (rec == IntPtr.Zero || ear == IntPtr.Zero) { Dispose(); throw new InvalidOperationException("sherpa-onnx"); }
        }
        static string Notes { get { return Path.Combine(Folder, "ritmo.txt"); } }
        /// How fast it was the last time it opened on this computer; null when that is not known.
        internal static Pace Known { get { try { return File.Exists(Notes) ? Pace.Read(File.ReadAllText(Notes), Pace.Machine, DateTime.Now) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } } }
        static void Keep(int threads, double ratio) { try { File.WriteAllText(Notes, new Pace(threads, ratio).Line(Pace.Machine, DateTime.Now)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// One that keeps up with somebody speaking on this computer, taking as little of the processor as that needs. null when none does, or when stop answers true. Nothing is guessed from the name of the processor: it works on silence, which costs the same as speech, and looks at the clock.
        internal static IFine Suited(string tongue, Func<bool> stop)
        {
            Pace known = Known; if (known != null && known.Threads == 0) return null; List<Pace> tried = new List<Pace>(); int n = known == null ? 1 : known.Threads; while (!stop())
            {
                Keen k = new Keen(tongue, n); Pace was = tried.Find(delegate(Pace p) { return p.Threads == n; }); if (was != null) { Keep(n, was.Ratio); return k; } /* measured before the last one, and it was the better of them */ if (known != null) return k; /* somebody may already be speaking: what was measured this week is good, and whoever feeds it notices if it falls behind */ Rush rush = new Rush(); double r = k.Trial(); bool busy = rush.Others > .3;
                tried.Add(new Pace(n, r)); int next = Pace.Next(tried, Environment.ProcessorCount); if (next == n) { Keep(n, r); return k; } k.Dispose(); if (next == 0) { if (!busy) Keep(0, r); return null; } /* with other programs taking the processor, the slowness is not of the computer, and is not written down for the whole day */ n = next;
            }
            return null;
        }
        /// Seconds of work for each second of sound. Another program may get in the way of one try, so a bad one is repeated.
        double Trial() { double r = Once(); return r <= Pace.Good ? r : Math.Min(r, Once()); }
        double Once()
        {
            stream = Begin(); try { System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); float[] none = new float[Hearer.Rate / 2]; int halves = 0; while (halves < 6 && t.Elapsed.TotalSeconds < 4) { SherpaOnnxOnlineStreamAcceptWaveform(stream, Hearer.Rate, none, none.Length); Think(); halves++; } return t.Elapsed.TotalSeconds / (halves * .5); } finally { SherpaOnnxDestroyOnlineStream(stream); stream = IntPtr.Zero; }
        }
        IntPtr Begin() { IntPtr s = SherpaOnnxCreateOnlineStream(rec); SherpaOnnxOnlineStreamSetOption(s, Encoding.ASCII.GetBytes("language\0"), Encoding.ASCII.GetBytes(language + "\0")); return s; }
        /// A piece of sound of any size, from -32768 to 32767.
        public void Feed(short[] b)
        {
            foreach (short x in b) rest.Add(x / 32768f); while (rest.Count >= Window) { float[] f = rest.GetRange(0, Window).ToArray(); rest.RemoveRange(0, Window); One(f); }
        }
        void One(float[] f)
        {
            SherpaOnnxVoiceActivityDetectorAcceptWaveform(ear, f, f.Length); bool voice = SherpaOnnxVoiceActivityDetectorDetected(ear) != 0; const double each = (double)Window / Hearer.Rate;
            if (!Talking)
            {
                if (!voice) { before.Enqueue(f); if (before.Count > 16) before.Dequeue(); return; } Again.Warm(""); heard.Clear(); heard.AddRange(before); Talking = true; quiet = said = 0; last = ""; stream = Begin(); while (before.Count > 0) { float[] old = before.Dequeue(); SherpaOnnxOnlineStreamAcceptWaveform(stream, Hearer.Rate, old, old.Length); }
            }
            heard.Add(f); SherpaOnnxOnlineStreamAcceptWaveform(stream, Hearer.Rate, f, f.Length); Think(); said += each; quiet = voice ? 0 : quiet == 0 ? Pause : quiet + each; string t = Now(); if (t != last) { last = t; if (t != "") Again.Warm(t); if (Partial != null) Partial(t); }
            if (quiet == 0 && said < Longest || quiet > 0 && said < Longest && quiet < (last == "" ? 10 : Enough == null ? 7 : Enough(last)) / 10.0) return; /* nothing written yet: the first word may still be on its way */ End();
        }
        /// The sentence is over: the last word comes out and it goes back to waiting for a voice.
        public void End()
        {
            if (!Talking) return; SherpaOnnxOnlineStreamAcceptWaveform(stream, Hearer.Rate, new float[Tail], Tail); Think(); string t = Now(); SherpaOnnxDestroyOnlineStream(stream); stream = IntPtr.Zero; Talking = false; last = ""; SherpaOnnxVoiceActivityDetectorClear(ear); SherpaOnnxVoiceActivityDetectorReset(ear); t = Again.Read(t, heard); heard.Clear(); if (t != "" && Final != null) Final(t);
        }
        /// The same model on a piece of sound of its own, beside the sentence that is being heard. null when it was told to stop.
        public Weight Weigh(short[] clip, Func<bool> between)
        {
            IntPtr s = Begin(); try
            {
                const int step = Hearer.Rate / 2; for (int at = 0; at < clip.Length + Tail; at += step) { float[] f = new float[step]; for (int i = 0; i < step && at + i < clip.Length; i++) f[i] = clip[at + i] / 32768f; SherpaOnnxOnlineStreamAcceptWaveform(s, Hearer.Rate, f, step); while (SherpaOnnxIsOnlineStreamReady(rec, s) != 0) SherpaOnnxDecodeOnlineStream(rec, s); if (between != null && !between()) return null; }
                IntPtr x = SherpaOnnxGetOnlineStreamResultAsJson(rec, s); if (x == IntPtr.Zero) return null; try { return Sure(Read(x)); } finally { SherpaOnnxDestroyOnlineStreamResultJson(x); }
            }
            finally { SherpaOnnxDestroyOnlineStream(s); }
        }
        /// Reads how sure the model was from what the library writes about a sentence.
        internal static Weight Sure(string json)
        {
            Weight w = new Weight(); Dictionary<string, object> d; try { d = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; } catch (ArgumentException) { return w; } object v; if (d == null) return w; if (d.TryGetValue("text", out v)) w.Text = ((v as string) ?? "").Trim(); object[] all = d.TryGetValue("ys_probs", out v) ? v as object[] : null; if (all == null || all.Length == 0) return w; double sum = 0; foreach (object o in all) sum += Convert.ToDouble(o, CultureInfo.InvariantCulture); w.Tokens = all.Length; w.Sure = sum / all.Length; return w;
        }
        internal static string Read(IntPtr p) { int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; byte[] b = new byte[n]; Marshal.Copy(p, b, 0, n); return Encoding.UTF8.GetString(b); }
        void Think() { while (SherpaOnnxIsOnlineStreamReady(rec, stream) != 0) SherpaOnnxDecodeOnlineStream(rec, stream); }
        string Now() { IntPtr x = SherpaOnnxGetOnlineStreamResult(rec, stream); if (x == IntPtr.Zero) return ""; try { IntPtr p = Marshal.ReadIntPtr(x); if (p == IntPtr.Zero) return ""; return Read(p).Trim(); } finally { SherpaOnnxDestroyOnlineRecognizerResult(x); } }
        public void Dispose()
        {
            if (stream != IntPtr.Zero) SherpaOnnxDestroyOnlineStream(stream); if (ear != IntPtr.Zero) SherpaOnnxDestroyVoiceActivityDetector(ear); if (rec != IntPtr.Zero) SherpaOnnxDestroyOnlineRecognizer(rec); stream = ear = rec = IntPtr.Zero; foreach (IntPtr p in texts) Marshal.FreeHGlobal(p); texts.Clear();
        }
    }
}
