using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// The microphone as the programs for calls ask for it: Windows and the maker of the sound chip then take the hiss and the
    /// echo away before handing the sound over. Which of the two kinds helps, or whether any does, changes from one computer to another.
    internal sealed class Inlet : ISource
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevices { [PreserveSig] int Enum(int flow, int state, out IntPtr list); [PreserveSig] int Default(int flow, int role, out IDevice device); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid iid, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Store(int how, out IStore s); [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Set; public int Number; } [StructLayout(LayoutKind.Sequential)] struct Value { public ushort Type, A, B, C; public IntPtr Data, More; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, out Key k); [PreserveSig] int Get(ref Key k, out Value v); }
        [ComImport, Guid("726778CD-F60A-4EDA-82DE-E47610CD78AA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IClient { [PreserveSig] int Initialize(int share, uint flags, long length, long period, IntPtr format, IntPtr session); [PreserveSig] int Size(out uint frames); [PreserveSig] int Latency(out long l); [PreserveSig] int Padding(out uint p); [PreserveSig] int Supported(int share, IntPtr format, IntPtr closest); [PreserveSig] int Mix(out IntPtr format); [PreserveSig] int Period(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int Event(IntPtr h); [PreserveSig] int Service(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Offload(int category, out int able); [PreserveSig] int Kind(ref Kind_ k); }
        [StructLayout(LayoutKind.Sequential)] struct Kind_ { public int Size, Offload, Category, Options; } [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICapture { [PreserveSig] int Buffer(out IntPtr data, out uint frames, out uint flags, out ulong a, out ulong b); [PreserveSig] int Release(uint frames); [PreserveSig] int Next(out uint frames); }
        internal const int Call = 3, Speech = 9; // the categories of Windows: communications and speech
        IClient client; ICapture capture; readonly int channels; readonly Queue<short> ready = new Queue<short>(); readonly Blend blend = new Blend(); bool bad;
        /// Microphone and headset are 4 and 5 for Windows. When the default is something else, like what the computer itself is playing, the default for calls is used if that one is a microphone.
        static IDevice Pick()
        {
            IDevices all = (IDevices)new Devices(); IDevice d, c; if (all.Default(1, 0, out d) != 0) d = null; if (d != null && Voices(d) || all.Default(1, 2, out c) != 0) return d; return d == null || Voices(c) ? c : d;
        }
        static bool Voices(IDevice d) { IStore s; if (d.Store(0, out s) != 0) return true; Key k = new Key(); k.Set = new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"); Value v; if (s.Get(ref k, out v) != 0 || v.Type != 19) return true; int form = (int)(v.Data.ToInt64() & 0xFFFFFFFF); return form == 4 || form == 5; }
        /// Which microphone is the default one, only its name inside Windows. "" when there is none.
        internal static string Device { get { try { IDevice d = Pick(); string id; return d != null && d.Id(out id) == 0 ? id : ""; } catch (COMException) { return ""; } catch (InvalidCastException) { return ""; } } }
        internal Inlet(int category)
        {
            string no = Lang.T("Não encontrei um microfone, ou o Windows não deixou usar."); try
            {
                IDevice d = Pick(); object o; Guid id = typeof(IClient).GUID; IntPtr mix; if (d == null || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0) throw new IOException(no); client = (IClient)o; Kind_ k = new Kind_(); k.Size = 16; k.Category = category; if (client.Kind(ref k) != 0 || client.Mix(out mix) != 0) throw new IOException(no); channels = Math.Max(1, Math.Min(2, (int)Marshal.ReadInt16(mix, 2))); Marshal.FreeCoTaskMem(mix);
                Format f = new Format(); f.Tag = 1; f.Channels = (ushort)channels; f.Rate = Hearer.Rate; f.Bits = 16; f.Align = (ushort)(2 * channels); f.Bytes = f.Rate * f.Align; IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Format))); try { Marshal.StructureToPtr(f, p, false); if (client.Initialize(0, 0x88000000, 20000000, 0, p, IntPtr.Zero) != 0) throw new IOException(no); } finally { Marshal.FreeHGlobal(p); } /* Windows changes the rate, and the two sides stay apart: they are joined here, see Blend */
                id = typeof(ICapture).GUID; if (client.Service(ref id, out o) != 0) throw new IOException(no); capture = (ICapture)o; if (client.Start() != 0) throw new IOException(no);
            }
            catch (COMException) { Dispose(); throw new IOException(no); } catch (InvalidCastException) { Dispose(); throw new IOException(no); } catch (IOException) { Dispose(); throw; }
        }
        public bool Read(short[] b)
        {
            Stopwatch t = Stopwatch.StartNew(); while (ready.Count < b.Length && !bad)
            {
                if (t.ElapsedMilliseconds > 3000) return false; uint n; if (capture.Next(out n) != 0) { bad = true; break; } if (n == 0) { Thread.Sleep(15); continue; } IntPtr p; uint flags; ulong x, y; if (capture.Buffer(out p, out n, out flags, out x, out y) != 0) { bad = true; break; } short[] s = new short[n * channels]; if ((flags & 2) == 0) Marshal.Copy(p, s, 0, s.Length); capture.Release(n); foreach (short v in blend.Join(s, channels)) ready.Enqueue(v);
            }
            if (bad) return false; for (int i = 0; i < b.Length; i++) b[i] = ready.Dequeue(); return true;
        }
        public void Dispose() { if (client == null) return; client.Stop(); if (capture != null) Marshal.FinalReleaseComObject(capture); Marshal.FinalReleaseComObject(client); capture = null; client = null; }
    }

    /// Makes one channel out of two. Adding both sides is what is usually done, and on a notebook where one of the two
    /// microphones is wired the other way around the voice takes itself away; then the louder side alone is used.
    internal sealed class Blend
    {
        double left, right, both; internal short[] Join(short[] s, int channels)
        {
            if (channels == 1) return s; int n = s.Length / 2; short[] r = new short[n]; if (n == 0) return r; double l = 0, m = 0, a = 0; for (int i = 0; i < n; i++) { double x = s[2 * i], y = s[2 * i + 1], z = (x + y) / 2; l += x * x; m += y * y; a += z * z; }
            double keep = Math.Max(.5, 1 - n / 8000.0); left = left * keep + l; right = right * keep + m; both = both * keep + a; bool one = both < Math.Max(left, right) * .2; int side = left >= right ? 0 : 1; for (int i = 0; i < n; i++) r[i] = one ? s[2 * i + side] : (short)((s[2 * i] + s[2 * i + 1]) / 2); return r;
        }
    }

    /// What was measured of each way of getting the microphone, on each microphone: how sure the recogniser was of what the person said. Only numbers.
    internal sealed class Ways
    {
        internal const string Old = "mapa", Call = "conversa", Speech = "fala"; const int Sentences = 3; internal const double Better = .08, Clear = .3; /* a difference smaller than Better is luck */
        sealed class Row { internal string Device, Route; internal int Times, Tokens; internal double Sum; internal DateTime At; internal double Sure { get { return Tokens == 0 ? -9 : Sum / Tokens; } } } readonly List<Row> rows = new List<Row>();
        internal static string Notes { get { return Path.Combine(Parcel.Home, "microfone.txt"); } }
        internal static Ways Load() { try { return File.Exists(Notes) ? Parse(File.ReadAllText(Notes), DateTime.Now) : new Ways(); } catch (IOException) { return new Ways(); } catch (UnauthorizedAccessException) { return new Ways(); } }
        internal void Save() { try { File.WriteAllText(Notes, Text); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        internal string Text { get { StringBuilder b = new StringBuilder(); foreach (Row r in rows) b.Append(string.Join("|", new string[] { r.Device, r.Route, r.Times.ToString(), r.Tokens.ToString(), r.Sum.ToString("0.###", CultureInfo.InvariantCulture), r.At.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) })).Append("\r\n"); return b.ToString(); } }
        /// What is older than a month does not count: drivers and microphones change.
        internal static Ways Parse(string text, DateTime now)
        {
            Ways l = new Ways(); foreach (string line in (text ?? "").Split('\n')) { string[] p = line.Trim().Split('|'); Row r = new Row(); if (p.Length != 6 || !int.TryParse(p[2], out r.Times) || !int.TryParse(p[3], out r.Tokens) || !double.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out r.Sum) || !DateTime.TryParseExact(p[5], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out r.At) || (now - r.At).TotalDays > 30) continue; r.Device = p[0]; r.Route = p[1]; l.rows.Add(r); } return l;
        }
        internal void Add(string device, string route, Weight w, DateTime now) { Row r = rows.Find(delegate(Row x) { return x.Device == device && x.Route == route; }); if (r == null) { r = new Row(); r.Device = device; r.Route = route; rows.Add(r); } r.Times++; if (w != null) { r.Tokens += w.Tokens; r.Sum += w.Sure * w.Tokens; } r.At = now; }
        internal void Forget(string device) { rows.RemoveAll(delegate(Row r) { return r.Device == device; }); }
        /// The ways in the order in which they are worth trying. One that heard much less than another lost words, however sure it was of the rest.
        internal static string[] Order(bool always) { return always ? new string[] { Speech, Old } : new string[] { Call, Speech, Old }; } // while a call lasts Windows may turn the other sounds down, so what listens all the time never asks for that
        internal string Best(string device, bool always)
        {
            Row best = null; int most = 0; foreach (Row r in rows) if (r.Device == device) most = Math.Max(most, r.Tokens / Math.Max(1, r.Times)); foreach (string way in Order(always)) { Row r = rows.Find(delegate(Row x) { return x.Device == device && x.Route == way; }); if (r != null && r.Tokens > 0 && r.Tokens / Math.Max(1, r.Times) * 10 >= most * 7 && (best == null || r.Sure > best.Sure + Better)) best = r; } return best == null ? null : best.Route;
        }
        /// Enough was measured: three sentences, or one with a difference that is not luck.
        internal bool Settled(string device, bool always)
        {
            string best = Best(device, always); if (best == null) return false; double top = 0, next = double.MinValue; foreach (string way in Order(always)) { Row r = rows.Find(delegate(Row x) { return x.Device == device && x.Route == way; }); if (r == null) return false; if (r.Route == best) { if (r.Times >= Sentences) return true; top = r.Sure; } else next = Math.Max(next, r.Sure); } return top - next >= Clear;
        }
    }

    /// The microphone by the way that gives the best words on this computer. Until that is known, the other ways listen to the
    /// same sentence beside it, in memory only, and the recogniser says afterwards which one it understood best.
    internal sealed class Routes : ISource
    {
        const int Keep = 100; /* tenths of a second kept of each way */ /// Something listens all the time in this process.
        internal static bool Always; /// Replaced by the tests.
        internal static Func<string, ISource> Make = delegate(string way) { return way == Ways.Old ? (ISource)new Mic() : new Inlet(way == Ways.Call ? Inlet.Call : Inlet.Speech); }; internal static Func<string> Which = delegate { return Inlet.Device; };
        sealed class Beside { internal string Way; internal Thread Hand; internal readonly Queue<short[]> Got = new Queue<short[]>(); }
        readonly string[] ways; readonly bool always; readonly List<Beside> all = new List<Beside>(); readonly Beside main = new Beside(); ISource lead; int at, mute; volatile bool over; bool measuring; internal readonly string Device;
        internal string Way { get { return main.Way; } } internal bool Measuring { get { return measuring; } }
        internal Routes()
        {
            Device = Which(); always = Always; Ways l = Ways.Load(); List<string> order = new List<string>(Ways.Order(always)); string best = l.Best(Device, always); if (best != null) { order.Remove(best); order.Insert(0, best); } ways = order.ToArray(); Unsettled = !l.Settled(Device, always); at = -1; if (!Turn()) throw new IOException(Lang.T("Não encontrei um microfone, ou o Windows não deixou usar."));
        }
        internal readonly bool Unsettled;
        /// Goes to the next way that opens. False when there is none left.
        bool Turn() { while (++at < ways.Length) try { ISource s = Make(ways[at]); if (lead != null) lead.Dispose(); lead = s; main.Way = ways[at]; mute = 0; return true; } catch (IOException) { } return false; }
        public bool Read(short[] b)
        {
            while (!lead.Read(b)) if (!Turn()) return false; bool none = Array.TrueForAll(b, delegate(short x) { return x >= -2 && x <= 2; }); mute = none ? mute + 1 : -100000; if (mute == 15) Turn(); /* a second and a half without any sound at all: by another way it may come. A microphone that is mute gives nothing by any of them, and the last one stays */ if (measuring) Put(main, b); return true;
        }
        static void Put(Beside s, short[] b) { lock (s.Got) { s.Got.Enqueue((short[])b.Clone()); if (s.Got.Count > Keep) s.Got.Dequeue(); } }
        /// The other ways start to listen too. One that does not open is only left out.
        internal void Measure()
        {
            if (measuring) return; measuring = true; foreach (string way in Ways.Order(always)) { if (way == main.Way) continue; Beside s = new Beside(); s.Way = way; s.Hand = new Thread(delegate() { try { using (ISource m = Make(s.Way)) { short[] b = new short[Hearer.Slice]; while (!over && m.Read(b)) Put(s, b); } } catch (IOException) { } }); s.Hand.IsBackground = true; all.Add(s); s.Hand.Start(); }
        }
        /// What each way heard lately, the others first: whoever is waiting for words that this one did not understand gets them sooner.
        internal List<short[]> Clips(out string[] names)
        {
            List<short[]> l = new List<short[]>(); List<string> n = new List<string>(); foreach (Beside s in new List<Beside>(all) { main }) { if (s != main && s.Way == main.Way) continue; short[] whole; lock (s.Got) { whole = new short[s.Got.Count * Hearer.Slice]; int i = 0; foreach (short[] b in s.Got) { b.CopyTo(whole, i); i += b.Length; } } n.Add(s.Way); l.Add(whole.Length < Hearer.Rate / 2 ? null : whole); } names = n.ToArray(); return l;
        }
        /// A sentence was looked at: forgets it, so that the next one is measured by itself.
        internal void Clear() { foreach (Beside s in new List<Beside>(all) { main }) lock (s.Got) s.Got.Clear(); }
        /// Writes down what the recogniser said of each way. true: it is decided, and the others can go.
        internal bool Note(string[] names, Weight[] w)
        {
            Ways l = Ways.Load(); for (int i = 0; i < names.Length; i++) l.Add(Device, names[i], w[i], DateTime.Now); l.Save(); if (!l.Settled(Device, always)) return false; Quiet(); return true;
        }
        void Quiet() { over = true; measuring = false; Clear(); }
        /// Words good enough to be used although the way that was listening did not understand them. null when there are none.
        internal static string Rescue(Weight[] w) { Weight best = null; foreach (Weight x in w) if (x != null && x.Tokens >= 3 && x.Sure > -.5 && (best == null || x.Sure > best.Sure)) best = x; return best == null ? null : best.Text; }
        public void Dispose() { Quiet(); foreach (Beside s in all) s.Hand.Join(3500); if (lead != null) lead.Dispose(); lead = null; }
    }
}
