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
        double x1, x2, y1, y2; readonly Queue<double> last = new Queue<double>(); public double Noise; public bool Noisy; // Noise: the quietest tenth of the last seconds, which is what the room does when nobody speaks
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
    /// The better recogniser, which finds the sentences by itself.
    internal interface IFine : IDisposable { void Feed(short[] b); void End(); bool Talking { get; } Action<string> Final { get; set; } Action<string> Partial { get; set; } Func<string, int> Enough { get; set; } }
    /// Turns sound into words with Vosk, on this computer, without the internet.
    internal sealed class Vosk : ILight
    {
        const string D = "libvosk"; const CallingConvention C = CallingConvention.Cdecl;
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr none, uint how);
        [DllImport(D, CallingConvention = C)] static extern void vosk_set_log_level(int level); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_model_new(byte[] path); [DllImport(D, CallingConvention = C)] static extern void vosk_model_free(IntPtr m); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_new(IntPtr m, float rate); [DllImport(D, CallingConvention = C)] static extern void vosk_recognizer_free(IntPtr r);
        [DllImport(D, CallingConvention = C)] static extern int vosk_recognizer_accept_waveform_s(IntPtr r, short[] data, int n); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_result(IntPtr r); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_partial_result(IntPtr r); [DllImport(D, CallingConvention = C)] static extern IntPtr vosk_recognizer_final_result(IntPtr r);
        IntPtr model, rec;
        /// Throws InvalidOperationException when the pieces are not good. The model is opened by a short name because its library cannot read folders with accents.
        internal Vosk(string language)
        {
            string lib = Path.Combine(Parcel.Home, "motor", "libvosk.dll"); if (LoadLibraryEx(lib, IntPtr.Zero, 8) == IntPtr.Zero) throw new InvalidOperationException(Lang.T("O reconhecimento de voz não abriu. Apague e baixe de novo em Ajustes, Voz e IA.")); vosk_set_log_level(-1); string was = Directory.GetCurrentDirectory(); try { Directory.SetCurrentDirectory(Parcel.Home); model = vosk_model_new(Encoding.UTF8.GetBytes(language + "\0")); } finally { Directory.SetCurrentDirectory(was); }
            if (model == IntPtr.Zero) throw new InvalidOperationException(Lang.T("O pacote de voz está com defeito. Apague e baixe de novo em Ajustes, Voz e IA.")); rec = vosk_recognizer_new(model, Hearer.Rate);
        }
        static string Json(IntPtr p, string key) { if (p == IntPtr.Zero) return ""; int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; byte[] b = new byte[n]; Marshal.Copy(p, b, 0, n); Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(b)) as Dictionary<string, object>; object v; return d != null && d.TryGetValue(key, out v) ? ((v as string) ?? "").Trim() : ""; }
        public bool Take(short[] b) { return vosk_recognizer_accept_waveform_s(rec, b, b.Length) == 1; } public string Whole() { return Json(vosk_recognizer_result(rec), "text"); } public string Part() { return Json(vosk_recognizer_partial_result(rec), "partial"); } public string Rest() { return Json(vosk_recognizer_final_result(rec), "text"); }
        public void Dispose() { if (rec != IntPtr.Zero) vosk_recognizer_free(rec); if (model != IntPtr.Zero) vosk_model_free(model); rec = model = IntPtr.Zero; }
    }
    /// Decides who listens, the small one or the better one, and passes a sentence from one to the other without losing the beginning.
    public sealed class Hearer : IDisposable
    {
        public const int Rate = 16000, Slice = 1600; readonly ILight rec; readonly Queue<short[]> before = new Queue<short[]>(), line = new Queue<short[]>(); readonly List<short[]> whole = new List<short[]>(); /* the sound of the sentence the better one is hearing */ double floor = 80; int still, long_; string last = ""; volatile bool talking;
        public Action<string> Final, Partial; public Func<string, int> Enough; /* how many tenths of silence end this sentence */ public double Level; public bool Talking { get { IFine k = keen; return talking || k != null && k.Talking || Waiting > 5; } }
        /// Light: answers true when the small one must do, like with a game open. Apart: the work is done beside, in order, so that no sound is lost while it thinks.
        public Func<bool> Light; public bool Apart; internal static bool Rough; /* for the tests: only the small one */ readonly string tongue; volatile IFine keen; volatile bool opening, bad, gone; bool deep; DateTime again; int minutes = 1; readonly object door = new object(); Thread hand; readonly ManualResetEventSlim flushed = new ManualResetEventSlim();
        /// Replaced by the tests.
        internal static Func<string, ILight> Small = delegate(string l) { return new Vosk(l); }; internal static Func<string, Func<bool>, IFine> Fine = Keen.Suited; internal static Func<string, bool> Sharp = delegate(string l) { return !Rough && l == Parcel.Own && Keen.Here; };
        /// Throws InvalidOperationException when the pieces are not good.
        public Hearer(string language) { tongue = language; bad = !Sharp(language); rec = Small(language); }
        int Waiting { get { lock (line) return line.Count; } }
        /// One tenth of a second of sound.
        public void Feed(short[] b)
        {
            if (!Apart) { One(b); return; } if (hand == null) { hand = new Thread(Work); hand.IsBackground = true; hand.Start(); } lock (line) { if (line.Count < 1200) line.Enqueue((short[])b.Clone()); System.Threading.Monitor.Pulse(line); }
        }
        void Work() { while (true) { short[] b; lock (line) { while (line.Count == 0 && !gone) System.Threading.Monitor.Wait(line); if (gone) return; b = line.Dequeue(); } if (b.Length > 0) One(b); else { Flush(); flushed.Set(); } } }
        void One(short[] b)
        {
            short[] raw = bad ? null : (short[])b.Clone(); gate.Clean(b); double loud = Gate.Loud(b); gate.Hear(loud); Level = Math.Min(1, Math.Max(0, loud - gate.Noise * 1.3) / 6000); if (raw == null || !Deep(b, raw)) Little(b, loud);
        }
        /// The small one. Silence is thrown away without being examined, which is what keeps this light.
        void Little(short[] b, double loud)
        {
            if (gate.Noisy) { Through(b); return; } bool voice = loud > Math.Max(110, floor * 2.2); if (loud < floor) floor = Math.Max(20, loud); else floor += (loud - floor) * (talking ? .003 : .05);
            if (!talking) { if (!voice) { before.Enqueue((short[])b.Clone()); if (before.Count > 4) before.Dequeue(); return; } talking = true; still = long_ = 0; while (before.Count > 0) rec.Take(before.Dequeue()); }
            still = voice ? 0 : still + 1; long_++; bool end = rec.Take(b); int need = still < 2 || Enough == null ? 7 : Enough(last); if (still >= need || long_ >= 120) { string rest = rec.Rest(); if (still >= need) talking = false; long_ = 0; last = ""; Done(rest); return; } if (end) { long_ = 0; last = ""; Done(rec.Whole()); return; }
            if (Partial != null && still < 3) { string t = rec.Part(); if (t != last) { last = t; Partial(t); } }
        }
        /// The better one takes the sound. false: it is resting, still opening, too slow or not here, and the small one goes on.
        bool Deep(short[] b, short[] raw) // raw: the sound as it came; this model was taught with it and hears worse through the filter
        {
            IFine k = keen; if (Light != null && Light()) { if (k != null) Pass(); return false; } if (k == null) { if (opening || DateTime.UtcNow < again) return false; opening = true; if (Apart) { Thread t = new Thread(Open); t.IsBackground = true; t.Start(); return false; } Open(); k = keen; if (k == null) return false; }
            if (!deep) { if (talking && long_ > 0 || Waiting > 5) return false; /* whoever began the sentence finishes it */ deep = true; rec.Rest(); last = ""; talking = false; before.Clear(); whole.Clear(); still = long_ = 0; }
            if (Waiting > Pace.Late) { again = DateTime.UtcNow.AddMinutes(minutes); minutes = Math.Min(30, minutes * 2); Pass(); return false; } /* measured now, not only when it opened: something else may be using the processor */
            k.Feed(raw); whole.Add(Apart ? b : (short[])b.Clone()); if (!k.Talking && whole.Count > 5) whole.RemoveRange(0, whole.Count - 5); return true;
        }
        /// In the middle of a sentence or not, the small one goes on from the beginning of it, and the memory of the large model is given back.
        void Pass() { List<short[]> left = new List<short[]>(whole); whole.Clear(); deep = false; Rest(); foreach (short[] x in left) Little(x, Gate.Loud(x)); }
        void Open()
        {
            IFine k = null; try { k = Fine(tongue, delegate { return gone; }); if (k == null) { bad = true; return; } k.Final = Done; k.Partial = delegate(string t) { if (Partial != null) Partial(t); }; k.Enough = delegate(string t) { int n = Enough == null ? 7 : Enough(t); return gate.Noisy ? Math.Max(8, n) : n; }; lock (door) if (!gone) { keen = k; k = null; } }
            catch (InvalidOperationException) { bad = true; } catch (DllNotFoundException) { bad = true; } catch (EntryPointNotFoundException) { bad = true; } finally { if (k != null) k.Dispose(); opening = false; }
        }
        void Rest() { lock (door) { IFine k = keen; keen = null; if (k != null) k.Dispose(); } }
        /// No more sound is coming: what was being said is written down now.
        public void Finish() { if (!Apart) { Flush(); return; } if (hand == null) return; flushed.Reset(); lock (line) { line.Enqueue(new short[0]); System.Threading.Monitor.Pulse(line); } flushed.Wait(20000); }
        void Flush() { if (deep && keen != null) { keen.End(); whole.Clear(); return; } for (int i = 0; i < 10; i++) Little(new short[Slice], 0); string t = rec.Rest(); last = ""; talking = false; still = long_ = 0; Done(t); }
        readonly Gate gate = new Gate(); /// The microphone hisses all the time.
        public bool Noisy { get { return gate.Noisy; } }
        /// With a hissing microphone the loudness says nothing: everything is examined, and the words themselves tell when somebody began and stopped speaking.
        void Through(short[] b)
        {
            before.Clear(); long_++; if (rec.Take(b)) { string t = rec.Whole(); last = ""; talking = false; still = long_ = 0; Done(t); return; }
            string p = rec.Part(); if (p != last) { last = p; still = 0; if (Partial != null) Partial(p); } else still++; talking = p != ""; if (!(talking && still >= (Enough == null || still < 3 ? 7 : Enough(last)) + 3) && long_ < (talking ? 150 : 100)) return; string rest = rec.Rest(); last = ""; talking = false; still = long_ = 0; Done(rest);
        }
        void Done(string t) { if (t != "" && Final != null) Final(t); }
        public void Dispose()
        {
            lock (door) gone = true; lock (line) System.Threading.Monitor.PulseAll(line); if (hand != null && !hand.Join(10000)) return; /* still inside the library: taking the memory from under it would close the program */ for (int i = 0; i < 400 && opening; i++) Thread.Sleep(25); Rest(); rec.Dispose();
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
        public Mic()
        {
            Format f = new Format(); f.Tag = 1; f.Channels = 1; f.Rate = Hearer.Rate; f.Bits = 16; f.Align = 2; f.Bytes = f.Rate * 2; if (waveInOpen(out h, uint.MaxValue, ref f, full.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) { h = IntPtr.Zero; throw new IOException(Lang.T("Não encontrei um microfone, ou o Windows não deixou usar.")); } mem = Marshal.AllocHGlobal(Many * (Head + Bytes)); for (int i = 0; i < Many * (Head + Bytes); i += 8) Marshal.WriteInt64(mem, i, 0);
            for (int i = 0; i < Many; i++) { Marshal.WriteIntPtr(At(i), 0, new IntPtr(mem.ToInt64() + Many * Head + i * Bytes)); Marshal.WriteInt32(At(i), 8, Bytes); waveInPrepareHeader(h, At(i), Head); waveInAddBuffer(h, At(i), Head); } waveInStart(h);
        }
        IntPtr At(int i) { return new IntPtr(mem.ToInt64() + i * Head); }
        public bool Read(short[] b) { if (bad) return false; Stopwatch t = Stopwatch.StartNew(); while ((Marshal.ReadInt32(At(next), 24) & 1) == 0) { if (t.ElapsedMilliseconds > 3000) return false; full.WaitOne(200); } int n = Marshal.ReadInt32(At(next), 12) / 2; Array.Clear(b, 0, b.Length); Marshal.Copy(Marshal.ReadIntPtr(At(next), 0), b, 0, Math.Min(n, b.Length)); if (waveInAddBuffer(h, At(next), Head) != 0) bad = true; next = (next + 1) % Many; return true; }
        public void Dispose() { if (h == IntPtr.Zero) return; waveInReset(h); for (int i = 0; i < Many; i++) waveInUnprepareHeader(h, At(i), Head); waveInClose(h); h = IntPtr.Zero; Marshal.FreeHGlobal(mem); full.Dispose(); }
    }

    /// What the computer is playing, for the captions. The sound still goes to the speakers as always.
    public sealed class Loop : ISource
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
            if (h.Voice == "off" || h.Mode == "quiet") return false; text = Clean(text); if (text == "") return false; Stop = false; using (Mutex m = new Mutex(false, Busy_))
            {
                bool mine = false; try { try { mine = m.WaitOne(15000); } catch (AbandonedMutexException) { mine = true; } if (!mine) return false; if (h.Voice == "real" && Mouth.Say(text, h)) return true; if (Stop) return true; if (h.Voice == "gemini" && Ai.Ready) try { Play(Ai.Speak(text, h.Speaker ?? Ai.Speakers[0], 9000), h.Volume); return true; } catch (AiError) { } return Local(text, h); } finally { if (mine) m.ReleaseMutex(); }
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
            object token = Token(); if (token == null) return false; try { object v = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")); Set(v, "Voice", token); Set(v, "Rate", h.Rate); Set(v, "Volume", h.Volume); Call(v, "Speak", text, 1); while (!(bool)Call(v, "WaitUntilDone", 100)) if (Stop) { Call(v, "Speak", "", 3); break; } Marshal.FinalReleaseComObject(v); return true; } catch (TargetInvocationException) { return false; } catch (COMException) { return false; }
        }
        /// Puts a header when the sound came without one and lowers the volume. Internal for the tests.
        internal static byte[] Wav(byte[] b, int volume)
        {
            if (b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F') { MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + b.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(24000); w.Write(48000); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(b.Length); w.Write(b); b = m.ToArray(); }
            if (volume < 100 && BitConverter.ToInt16(b, 34) == 16) for (int i = 44; i + 1 < b.Length; i += 2) { short x = (short)(BitConverter.ToInt16(b, i) * volume / 100); b[i] = (byte)x; b[i + 1] = (byte)(x >> 8); } return b;
        }
        static void Play(byte[] b, int volume) { b = Wav(b, volume); int each = Math.Max(8000, BitConverter.ToInt32(b, 28)); using (MemoryStream m = new MemoryStream(b)) using (System.Media.SoundPlayer p = new System.Media.SoundPlayer(m)) { try { p.Play(); } catch (InvalidOperationException) { return; } Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < (b.Length - 44) * 1000L / each + 150) { if (Stop) { p.Stop(); return; } Thread.Sleep(50); } } }
    }

    /// The song that a program of this computer is playing, asked to Windows itself.
    public static class Media
    {
        static object Wait(object operation, Type result)
        {
            Type x = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089").GetType("System.WindowsRuntimeSystemExtensions"); foreach (MethodInfo m in x.GetMethods()) { ParameterInfo[] p = m.GetParameters(); if (m.Name != "AsTask" || p.Length != 1 || p[0].ParameterType.Name != "IAsyncOperation`1") continue; System.Threading.Tasks.Task t = (System.Threading.Tasks.Task)m.MakeGenericMethod(result).Invoke(null, new object[] { operation }); return t.Wait(4000) ? t.GetType().GetProperty("Result").GetValue(t, null) : null; } return null;
        }
        static object Session() { Type t = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime"); if (t == null) return null; object m = Wait(t.GetMethod("RequestAsync").Invoke(null, null), t); return m == null ? null : t.GetMethod("GetCurrentSession").Invoke(m, null); }
        static readonly string None = Lang.T("Nada tocando neste computador agora. Música do ambiente eu ainda não reconheço, só a que toca aqui.");
        public static string Now()
        {
            try { object s = Session(); if (s == null) return None; Type p = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType=WindowsRuntime"); object o = Wait(s.GetType().GetMethod("TryGetMediaPropertiesAsync").Invoke(s, null), p); if (o == null) return None; Func<string, string> get = delegate(string n) { return ((p.GetProperty(n).GetValue(o, null) as string) ?? "").Trim(); }; string title = get("Title"), who = get("Artist"), album = get("AlbumTitle"); return title == "" ? None : Lang.T("É “") + title + "”" + (who == "" ? "" : Lang.T(", de ") + who) + (album == "" || album == title ? "" : Lang.T(", do álbum ") + album) + "."; } catch (Exception) { return Lang.T("Não consegui perguntar ao Windows o que está tocando."); }
        }
        public static string Do(string action) { try { object s = Session(); if (s == null) return None; object ok = Wait(s.GetType().GetMethod(action).Invoke(s, null), typeof(bool)); return ok is bool && (bool)ok ? Lang.T("Feito.") : Lang.T("O programa que está tocando não aceitou."); } catch (Exception) { return Lang.T("O programa que está tocando não aceitou."); } }
    }

    /// What the listening process is doing now, for the window to show. Never written to the disk.
    public sealed class Pulse : IDisposable
    {
        const int Size = 2048, Long = 262144; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; public Pulse() { map = MemoryMappedFile.CreateOrOpen("BoxBox.Pulse", Size + Long); view = map.CreateViewAccessor(); }
        public const int Off = 0, Loading = 1, Listening = 2, NoMic = 3, Broken = 4, Thinking = 5, Speaking = 6, Barred = 7; // Barred: Windows does not let programs use the microphone
        public int State { get { return view.ReadByte(0); } set { view.Write(0, (byte)value); } } public bool Call { get { return view.ReadByte(1) != 0; } set { view.Write(1, (byte)(value ? 1 : 0)); } } /// Somebody called it and it is waiting for the sentence.
        public bool Noisy { get { return view.ReadByte(3) != 0; } set { view.Write(3, (byte)(value ? 1 : 0)); } } public bool Open { get { return view.ReadByte(2) != 0; } set { view.Write(2, (byte)(value ? 1 : 0)); } } public float Level { get { return view.ReadSingle(4); } set { view.Write(4, value); } }
        /// How many sentences were finished so far.
        public int Count { get { return view.ReadInt32(8); } set { view.Write(8, value); } }
        public string Text { get { int n = Math.Max(0, Math.Min(Size - 16, view.ReadInt32(12))); byte[] b = new byte[n]; view.ReadArray(16, b, 0, n); return Encoding.UTF8.GetString(b); } set { byte[] b = Encoding.UTF8.GetBytes(value ?? ""); int n = Math.Min(b.Length, Size - 16); view.WriteArray(16, b, 0, n); view.Write(12, n); } }
        /// What was said around lately, so that the window can answer about it too. It lives in memory and goes away with the process.
        public string Recent { get { int n = Math.Max(0, Math.Min(Long - 4, view.ReadInt32(Size))); byte[] b = new byte[n]; view.ReadArray(Size + 4, b, 0, n); return Encoding.UTF8.GetString(b); } set { if (value.Length > 80000) value = value.Substring(value.Length - 80000); byte[] b = Encoding.UTF8.GetBytes(value); view.WriteArray(Size + 4, b, 0, b.Length); view.Write(Size, b.Length); } }
        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    /// Works out what can already be done while the sentence is still being said. Only opening a program: it changes nothing, and if the sentence turns another way nothing was lost.
    public sealed class Ahead
    {
        readonly HashSet<string> done = new HashSet<string>(); public void Clear() { done.Clear(); }
        static readonly Regex Next = new Regex(@"\s+(?:e\s+)?(?:e|depois|então|aí|and|then)\s+(?:me\s+)?(?:" + Reflex.More + @"|descobr\w+|list(?:a|e|ar)|dentro|na|no)\b|\s+(?:ach(?:a|e)|procur(?:a|e)|pesquis(?:a|e)|escrev(?:e|a)|descobr(?:e|a)|mostr(?:a|e)|entr(?:a|e))\s", RegexOptions.IgnoreCase | RegexOptions.RightToLeft); // the little "e" between two parts is often not heard
        /// pause: the person stopped to breathe, so the last part is whole too.
        public List<Step> Hear(string said, bool pause)
        {
            List<Step> l = new List<Step>(); string ready = said; if (!pause) { Match m = Next.Match(said); if (!m.Success || m.Index < 5) return l; ready = said.Substring(0, m.Index); } if (Cues.Unfinished(ready)) return l; List<Step> plan = Reflex.Plan(ready, true); if (plan == null) return l; foreach (Step s in plan) { if (s.Verb != "abrir" || !Apps.Own(s.Target) && !Apps.Settings(s.Target) && (s.Target.IndexOf("://") >= 0 || Apps.Find(s.Target) == null)) break; if (done.Add(Talk.Plain(s.Target))) l.Add(s); } return l;
        }
        /// How long a silence ends the sentence, in tenths of a second: little when the request is whole, more when it was left in the middle.
        public static int Rest(string said) { if (said == null) return 7; if (Cues.Stop(said)) return 2; if (said == "") return 6; if (Cues.Unfinished(said)) return 12; return Reflex.Plan(said) != null ? 4 : 6; }
    }

    /// The process that listens. It exists only while the user has the microphone, or the captions, turned on. The sound
    /// is examined in memory and thrown away: it is never written to the disk nor sent anywhere.
    sealed class Ears
    {
        /// Is there somebody listening now?
        internal static bool On { get { Mutex m; try { if (!Mutex.TryOpenExisting("BoxBox.Voice", out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return false; } } }
        readonly string folder, file; readonly Link link; readonly bool once; readonly Pulse pulse = new Pulse(); readonly Listener listener = new Listener(); readonly BlockingCollection<Action> work = new BlockingCollection<Action>(), aside = new BlockingCollection<Action>(6), titles = new BlockingCollection<Action>(12);
        volatile Diary diary; volatile Wake wake; volatile bool leaving, busy; DateTime stamp, started = DateTime.Now, wait = DateTime.MinValue; Dictionary<string, GameInfo> games = new Dictionary<string, GameInfo>(); List<Failure> falls = new List<Failure>(); Thread mic, screen; volatile string caption; string recent = ""; DateTime spoken; volatile bool meeting;
        /// Replaced by the tests: where the sound comes from (true: the microphone) and which program it talks to.
        internal static Func<bool, ISource> Source = delegate(bool room) { return room ? (ISource)new Mic() : new Loop(); }; internal static string Channel = "BoxBox";
        public static int Run(string folder, bool once)
        {
            bool first; using (Mutex one = new Mutex(true, "BoxBox.Voice", out first))
            {
                if (!first) { using (Pulse p = new Pulse()) p.Call = true; return 0; } Link l; try { l = new Link(Channel, false); } catch (FileNotFoundException) { return 2; } if (!Parcel.Get("motor").Here) return 3; Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; Ai.Use(folder); try { return new Ears(folder, l, once).Live(); } finally { l.Dispose(); }
            }
        }
        Ears(string where, Link l, bool single) { folder = where; file = Path.Combine(where, Diary.Name); link = l; once = single; Look(); }
        void Look() { try { DateTime t = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; if (diary != null && t == stamp) return; Diary d = Diary.Load(file); if (wake == null || diary.Setup.Wake != d.Setup.Wake || diary.Setup.Learned.Count != d.Setup.Learned.Count) wake = new Wake(d.Setup.Wake, d.Setup.Learned); diary = d; stamp = t; } catch (IOException) { if (diary == null) { diary = new Diary(); wake = new Wake("Box Box", null); } } catch (UnauthorizedAccessException) { if (diary == null) { diary = new Diary(); wake = new Wake("Box Box", null); } } }
        bool Edit(Action<Diary> change) { try { bool ok; diary = Diary.Edit(file, change, out ok); return ok; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        bool Hush { get { DateTime n = DateTime.Now; return diary.Setup.Mode == "quiet" || diary.Setup.Asleep(n) || meeting; } }

        int Live()
        {
            pulse.State = Pulse.Loading; pulse.Call = false; try { games = Shelf.Read(Path.Combine(folder, "partidas.json")); falls = Failures.Load(Path.Combine(folder, "falhas.json")); } catch (Exception) { } foreach (BlockingCollection<Action> q in new BlockingCollection<Action>[] { work, aside, titles }) { BlockingCollection<Action> mine = q; Thread t = new Thread(delegate() { foreach (Action a in mine.GetConsumingEnumerable()) try { a(); } catch (AiError) { } catch (Exception e) { Show(Lang.T("Algo deu errado: ") + e.Message); } }); t.IsBackground = true; t.Start(); }
            if (once) lock (listener) listener.Call(DateTime.Now, 12); int beat = 0; while (!leaving)
            {
                Thread.Sleep(200); DateTime now = DateTime.Now; if (++beat % 5 == 0) { Look(); if (link.Closing || !Alive(link.Host)) break; } if (beat % 300 == 2) ThreadPool.QueueUserWorkItem(delegate { try { meeting = Agenda.Busy(diary, DateTime.Now); } catch (Exception) { } }); bool ear = (diary.Setup.Ear || once) && Parcel.Ear; string want = diary.Setup.Listen;
                if (beat % 10 == 0) { string near; lock (listener) near = listener.Recent(diary.Setup.Selling != null ? 7200 : 120, now); if (near != recent) pulse.Recent = recent = near; } if (!ear && want == null) break; if (ear && mic == null) { mic = new Thread(Listen); mic.IsBackground = true; mic.Start(); } if (want != null && screen == null) { caption = want; spoken = now; screen = new Thread(Caption); screen.IsBackground = true; screen.Start(); } if (screen != null && !screen.IsAlive) screen = null; if (mic != null && !mic.IsAlive) mic = null;
                if (want != null && (now - spoken).TotalMinutes > 30) Edit(delegate(Diary d) { d.Setup.Listen = null; d.Heard(false, Lang.T("Desliguei a legenda: 30 minutos sem ninguém falar."), now); }); bool asks = Reach.Busy && Reach.One.State == Reach.Asking; if (asks && !asking && diary.Setup.Ear) { lock (listener) listener.Call(now, 15); Beep(); } asking = asks; /* a question of the agent is answered without saying the name */ if (pulse.Call) { pulse.Call = false; lock (listener) listener.Call(now, 10); Beep(); } Hint h; lock (listener) h = listener.Tick(now); if (h != null) Act(h); if (once && !busy && work.Count == 0 && !listener.Awake(now) && (now - started).TotalSeconds > 3) break;
            }
            leaving = true; Speech.Stop = true; pulse.State = Pulse.Off; pulse.Text = pulse.Recent = ""; pulse.Level = 0; if (mic != null) mic.Join(1500); if (screen != null) screen.Join(1500); return 0;
        }
        static bool Alive(int id) { try { using (Process p = Process.GetProcessById(id)) return !p.HasExited; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } }

        void Listen()
        {
            while (Mic.Denied) { pulse.State = Pulse.Barred; for (int i = 0; i < 5 && !leaving; i++) Thread.Sleep(200); if (leaving || !diary.Setup.Ear && !once) return; } /* nothing to hear: the model is not even opened */
            try { using (Hearer h = new Hearer(Parcel.Own)) { h.Apart = true; h.Light = delegate { Stats s = link.Stats; return s != null && s.Game != null; }; h.Final = delegate(string t) { Heard(Sound.Mend(t)); }; h.Partial = delegate(string t) { t = Sound.Mend(t); pulse.Text = t; Before(t, false); }; h.Enough = delegate(string t) { t = Sound.Mend(t); string mine = ForMe(t); int n = Ahead.Rest(mine); if (mine != null) Before(t, true); return n; }; short[] b = new short[Hearer.Slice]; while (!leaving && (diary.Setup.Ear || once)) { if (Mic.Denied) { pulse.State = Pulse.Barred; return; } /* the model is let go; a new thread waits for the switch */ int none = 0; try { using (ISource m = Source(true)) { pulse.State = Pulse.Listening; while (!leaving && (diary.Setup.Ear || once) && m.Read(b)) { none = Array.TrueForAll(b, delegate(short x) { return x == 0; }) ? none + 1 : 0; if (none == 20 && Mic.Denied) break; /* some versions of Windows give silence instead of refusing */ h.Feed(b); pulse.Level = (float)h.Level; pulse.Noisy = noisy = h.Noisy; lock (listener) { if (h.Talking) listener.Hold(DateTime.Now); pulse.Open = listener.Awake(DateTime.Now); } } } } catch (IOException) { } if (leaving || !diary.Setup.Ear && !once) break; pulse.State = Pulse.NoMic; for (int i = 0; i < 25 && !leaving; i++) Thread.Sleep(200); } } }
            catch (InvalidOperationException) { pulse.State = Pulse.Broken; Thread.Sleep(5000); } catch (DllNotFoundException) { pulse.State = Pulse.Broken; Thread.Sleep(5000); }
        }
        // ---- while the sentence is still being said
        bool asking; Ahead ahead = new Ahead(); volatile Thread opening;
        /// The part of what is being said that is for the assistant; null when it is not.
        string ForMe(string t) { string tail = wake.Match(t, noisy); if (tail == null && t != "") lock (listener) if (listener.Awake(DateTime.Now)) tail = t; return tail; }
        /// Opens at once the program that was already named: when the sentence ends, it is there.
        void Before(string t, bool pause)
        {
            string mine = ForMe(t); if (mine == null || mine == "" || Speech.Busy || Reach.Busy) return; if (!warm) { warm = true; Ai.Prime(diary, Make()); Mouth.Warm(diary.Setup); } Stats now = link.Stats; Config c = link.Read(); if (now != null && now.Game != null || !c.Has("agent")) return; List<Step> l = ahead.Hear(mine, pause); if (l.Count == 0) return; string why; l.RemoveAll(delegate(Step s) { return Guard.Judge(s, null, null, mine, "", c.Agent.Never, out why) != Guard.Verdict.Go; }); if (l.Count == 0) return; Thread was = opening;
            Thread o = new Thread(delegate() { try { if (was != null) was.Join(9000); Hands h = new Hands(c.Agent.Never, delegate { return Reach.One.Game; }, IntPtr.Zero); foreach (Step s in l) h.Act(s, null, new Sight()); } catch (Exception) { } /* the whole sentence is done anyway when it ends */ }); o.IsBackground = true; o.SetApartmentState(ApartmentState.MTA); opening = o; o.Start();
        }
        bool warm; volatile bool noisy; // the microphone hisses, so half of the name counts as the name
        void Heard(string text)
        {
            pulse.Text = text; pulse.Count++; ahead.Clear(); warm = false; DateTime now = DateTime.Now; if (Speech.Busy) { string tail = wake.Match(text, noisy); if (tail != null && Cues.Stop(tail)) Speech.Stop = true; return; } Hint h; lock (listener) h = listener.Hear(text, now, diary, wake, noisy); if (h != null) Act(h);
        }
        void Act(Hint h)
        {
            if (h.Kind == "stop") { Speech.Stop = true; Show(Lang.T("Certo.")); return; } Mouth.Warm(diary.Setup); if (h.Kind == "call") { Beep(); Show(Lang.T("Estou ouvindo.")); return; }
            if (h.Kind == "note") { if (h.Text != "") Edit(delegate(Diary d) { Jot j = new Jot(); j.Text = Talk.Upper(h.Text); j.Time = Store.Stamp(DateTime.Now); d.Notes.Add(j); d.Heard(false, Lang.T("Anotado: ") + h.Text + ".", DateTime.Now); }); Show(h.Text == "" ? Lang.T("Não ouvi nada para anotar.") : Lang.T("Anotado.")); return; }
            if (h.Kind == "rule") { aside.TryAdd(delegate { Notice(h.Rule, h.Text); }); return; } busy = true; work.Add(delegate { try { Answer(h.Text); } finally { busy = false; } });
        }
        Around Make() { Around a = new Around(); a.Stats = link.Stats ?? new Stats(); a.Config = link.Read(); a.Games = games; a.Falls = falls; a.Now = DateTime.Now; a.Read = delegate { return Diary.Load(file); }; a.Edit = delegate(Action<Diary> c) { Edit(c); }; a.Apply = delegate(Action<Config> c) { Config x = link.Read(); c(x); link.Write(x, true); }; a.Command = delegate(int c) { Order(c); }; a.Heard = delegate(int s) { lock (listener) return listener.Recent(s, DateTime.Now); }; a.Step = delegate(string s) { Show(s); }; return a; }

        void Answer(string text)
        {
            Mouth.Warm(diary.Setup); if (Regex.IsMatch(Talk.Plain(text), "^(?:anota|anote|anotar)(?: ai| isso)?$")) { lock (listener) listener.Note(DateTime.Now); Show(Lang.T("Pode falar. Anoto por 30 segundos.")); Beep(); return; }
            pulse.State = Pulse.Thinking; Around a = Make(); Reply r = null; Edit(delegate(Diary d) { r = Brain.Answer(text, d, a); d.Heard(true, Talk.Upper(text), a.Now); if (r.Later == null && r.Act == null) d.Heard(false, r.Text, a.Now); }); if (r == null) { Show(Lang.T("Não consegui abrir o arquivo da conversa.")); pulse.State = Pulse.Listening; return; } if (r.Change != null) a.Apply(r.Change); if (r.Page != null) { link.Page = Array.IndexOf(Link.Pages, r.Page) + 1; Order(7); } else if (r.Command > 0) Order(r.Command); if (r.Act != null) { Show(r.Text); Thread o = opening; if (o != null) { o.Join(9000); opening = null; } /* opening it twice would open two */ if (!Reach.Ask(r.Act)) Show(Lang.T("O Windows não deixou abrir o agente.")); pulse.State = Pulse.Listening; return; } string say = r.Text;
            if (r.Later != null)
            {
                Show(r.Text); string got = null; Exception bad = null; Func<string> later = r.Later; using (ManualResetEventSlim ready = new ManualResetEventSlim()) { ThreadPool.QueueUserWorkItem(delegate { try { got = later(); } catch (Exception e) { bad = e; } finally { ready.Set(); } }); if (!ready.Wait(1800)) { if (!Hush && diary.Setup.Voice == "windows") Speech.Say(Lang.T("Deixa eu ver."), diary.Setup); ready.Wait(); } } say = bad != null ? Lang.T("Não consegui a resposta agora. Tente de novo.") : got; Edit(delegate(Diary d) { d.Heard(false, say, DateTime.Now, a.Made); });
            }
            Show(say); pulse.State = Pulse.Speaking; if (!Hush) Speech.Say(say, diary.Setup); lock (listener) listener.Answered(DateTime.Now, diary.Setup.Follow); pulse.State = Pulse.Listening; if (r.Later != null) aside.TryAdd(delegate { Ai.Learn(Make()); Topic.Baptize(Make()); });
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
                    case "promise": Pact n = Ai.Promise(near, DateTime.Now); if (n == null || diary.Pacts.Exists(delegate(Pact x) { return (DateTime.Now - Store.Time(x.Time)).TotalHours < 6 && Recall.Alike(x.What, n.What) >= .5; })) return; Edit(delegate(Diary d) { log = Lang.T("Ouvi um combinado: ") + Talk.Lower(n.What) + ". " + Brain.Promise(d, n, DateTime.Now); d.Heard(false, log, DateTime.Now); }); Show(log); return;
                    case "fact": string c = Ai.Claim(near); if (c == null) return; Fact f = Ai.Check(c, DateTime.Now); if (f.Verdict != "false" && f.Verdict != "vague") return; say = "“" + f.Claim + "” " + f.Say; log = f.Full; break;
                }
            }
            catch (AiError e) { if (e.Code == 429 || e.Code == 401 || e.Code == 403) wait = DateTime.Now.AddMinutes(10); return; } if (string.IsNullOrEmpty(say)) return; if (log != null) Edit(delegate(Diary d) { d.Heard(false, log, DateTime.Now); }); Show(say); if (r.Kind != "sale" && !Hush) System.Media.SystemSounds.Exclamation.Play();
        }

        // ---- captions
        void Caption()
        {
            string lang = caption; Tongue tongue = Tongue.Get(lang); if (tongue == null || !Parcel.Get(lang).Here) { Edit(delegate(Diary d) { d.Setup.Listen = null; d.Dirty = true; }); return; } try
            {
                using (Hearer h = new Hearer(lang)) { h.Final = delegate(string t) { spoken = DateTime.Now; if (t.Length > 1) titles.TryAdd(delegate { Title(t, tongue); }); }; short[] b = new short[Hearer.Slice]; while (!leaving && diary.Setup.Listen == lang) { try { using (ISource s = Source(diary.Setup.Room)) while (!leaving && diary.Setup.Listen == lang && s.Read(b)) if (!Speech.Busy) h.Feed(b); } catch (IOException) { } if (!leaving && diary.Setup.Listen == lang) Thread.Sleep(1500); } }
            }
            catch (InvalidOperationException) { Edit(delegate(Diary d) { d.Setup.Listen = null; d.Dirty = true; }); Show(Lang.T("O pacote de voz não abriu. Baixe de novo em Ajustes, Voz e IA.")); }
        }
        void Title(string text, Tongue from)
        {
            string say = text; if (from.Id != Parcel.Own && Ai.Ready && DateTime.Now >= wait) try { say = Ai.Translate(text, Lang.T("português do Brasil"), from.Name); } catch (AiError e) { if (e.Code == 429 || e.Code == 401 || e.Code == 403) wait = DateTime.Now.AddMinutes(2); } Edit(delegate(Diary d) { Jot j = new Jot(); j.Text = Talk.Upper(say); j.Time = Store.Stamp(DateTime.Now); d.Captions.Add(j); if (d.Captions.Count > 200) d.Captions.RemoveRange(0, d.Captions.Count - 200); d.Show = j.Text; d.ShowTime = j.Time; d.Dirty = true; }); Order(6);
        }
        void Show(string text) { if (string.IsNullOrEmpty(text)) return; Edit(delegate(Diary d) { d.Show = text; d.ShowTime = Store.Stamp(DateTime.Now); d.Dirty = true; }); Order(6); }
        /// One order at a time: waits a little for the program near the clock to take the one before.
        void Order(int c) { lock (pulse) { for (int i = 0; i < 40 && link.Waiting != 0 && link.Waiting != c; i++) Thread.Sleep(50); link.Command = c; } }
        void Beep() { if (!Hush) System.Media.SystemSounds.Asterisk.Play(); }
    }
}
