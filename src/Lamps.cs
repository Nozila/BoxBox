using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BoxBox
{
    /// One thing on the desk that has lights of its own.
    internal interface ILamp
    {
        string Name { get; }
        double Gap { get; }          // seconds between two colours: a wireless mouse pays for each one with battery
        bool Set(Rgb[] frame);       // the three zones of the keyboard, left to right
        bool Keeps { get; }          // the colour goes to a memory that wears out: only colours that stay are sent, and the light is not let go when nobody is here
        void Free();                 // the lights go back to what the thing itself had
        void Close();
    }

    /// Keeps the other things on the desk in the colour of the keyboard. All of it on a thread of its own: a mouse that
    /// went to sleep takes a while to say nothing, and the keyboard must not wait for it.
    internal sealed class Lamps : IDisposable
    {
        sealed class Held { public ILamp Lamp; public Rgb[] Sent; public byte[] Twin; public double At, Whole; public int Bad; }
        readonly object gate = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); readonly Thread thread; readonly List<Held> held = new List<Held>(); Rgb[] next; volatile bool on, stopping; volatile string story;
        public Func<double> Idle = delegate { return Sensors.IdleSeconds(); }; public Func<List<ILamp>> Find; public double Again = 30, Calm = 2; // Calm: how long a colour has to stay before it goes to a lamp that keeps it
        public string Story { get { return story; } } // what was found, for the person; null while the option is off
        public Lamps() { Find = delegate { return Look(); }; thread = new Thread(Run, 256 * 1024); thread.IsBackground = true; thread.Start(); }
        public void Enable(bool v) { if (on == v) return; on = v; wake.Set(); }
        byte[] like; DateTime liked;
        /// An effect that never stops cannot be copied colour by colour to a keyboard that keeps them: it gets its own effect of the same kind, once. Null: follow the colours.
        public void Like(byte[] twin) { lock (gate) { if (twin == null && like == null || twin != null && Sonix.Same(twin, like)) return; like = twin; liked = DateTime.UtcNow; } wake.Set(); }
        public void Show(Rgb[] frame) { lock (gate) next = (Rgb[])frame.Clone(); }
        internal static uint Word(Rgb c) { return (uint)(c.Byte(0) << 16 | c.Byte(1) << 8 | c.Byte(2)); }
        internal static int Far(Rgb[] a, Rgb[] b) { if (a == null || b == null || a.Length != b.Length) return 255; int d = 0; for (int i = 0; i < a.Length; i++) d = Math.Max(d, Engine.Distance(Word(a[i]), Word(b[i]))); return d; }
        static bool Black(Rgb[] f) { foreach (Rgb c in f) if (Word(c) != 0) return false; return true; }
        void Let(bool all) { foreach (Held h in held) if (h.Sent != null && (all || !h.Lamp.Keeps)) { h.Lamp.Free(); h.Sent = null; } }
        void Drop() { Let(true); foreach (Held h in held) h.Lamp.Close(); held.Clear(); }
        void Run()
        {
            Stopwatch clock = Stopwatch.StartNew(); double search = 0, moved = 0; Rgb[] before = null;
            while (!stopping)
            {
                if (!on) { Drop(); story = null; search = 0; before = null; wake.WaitOne(); continue; }
                Rgb[] f; lock (gate) f = next; double now = clock.Elapsed.TotalSeconds; if (f == null) { wake.WaitOne(200); continue; }
                // Nobody here: a wireless mouse has to be able to sleep. Lights that are off stay off.
                if (Idle() > 60 && !Black(f)) { Let(false); wake.WaitOne(1000); continue; }
                if (held.Count == 0 && now >= search) { foreach (ILamp l in Find()) held.Add(new Held { Lamp = l, At = -99 }); search = clock.Elapsed.TotalSeconds + Again; Tell(); }
                bool settled = Far(f, before) == 0; before = f; if (!settled) moved = clock.Elapsed.TotalSeconds;
                for (int i = held.Count - 1; i >= 0; i--)
                {
                    Held h = held[i]; now = clock.Elapsed.TotalSeconds; Sonix own = h.Lamp as Sonix; byte[] twin = null; double since = 0; if (own != null && !(Black(f) && now - moved >= Calm)) lock (gate) { twin = like; since = (DateTime.UtcNow - liked).TotalSeconds; }
                    if (twin != null)
                    {
                        if (since < Calm || now - h.At < h.Lamp.Gap || Sonix.Same(twin, h.Twin) && now - h.Whole <= 30) continue; h.At = now; if (own.Wear(twin)) { h.Twin = twin; h.Sent = f; h.Whole = now; h.Bad = 0; } else if (++h.Bad >= 3) { h.Lamp.Close(); held.RemoveAt(i); search = Math.Min(search, now + 5); Tell(); } continue;
                    }
                    if (h.Twin != null) { h.Twin = null; h.Whole = -99; } if (h.Lamp.Keeps && now - moved < Calm) continue; int far = Far(f, h.Sent); bool whole = now - h.Whole > 30; /* it slept, or another program changed it */ if (now - h.At < h.Lamp.Gap || !whole && (far == 0 || far < 8 && !settled)) continue;
                    h.At = now; if (h.Lamp.Set(f)) { h.Sent = f; h.Whole = now; h.Bad = 0; } else if (++h.Bad >= 3) { h.Lamp.Close(); held.RemoveAt(i); search = Math.Min(search, now + 5); Tell(); }
                }
                wake.WaitOne(held.Count == 0 ? 1000 : settled ? 250 : 100);
            }
            Drop();
        }
        void Tell()
        {
            if (held.Count > 0) { List<string> n = new List<string>(); foreach (Held h in held) if (!n.Contains(h.Lamp.Name)) n.Add(h.Lamp.Name); story = Lang.T("Seguindo a cor do teclado: ") + string.Join(", ", n.ToArray()) + "."; }
            else story = busy ? Lang.T("O Logitech G HUB está aberto e é ele que manda na luz. Feche o G HUB para o Box Box assumir.") : mute ? Lang.T("Um aparelho com luz foi encontrado, mas não respondeu.") : Lang.T("Nenhum aparelho que aceite cor foi encontrado. Alguns teclados não aceitam cor por Bluetooth, só pelo cabo ou pelo receptor.");
        }
        public void Dispose() { stopping = true; wake.Set(); thread.Join(4000); }

        // ---- what is plugged in
        bool busy, mute; readonly Dictionary<string, DateTime> silent = new Dictionary<string, DateTime>();
        List<ILamp> Look()
        {
            List<ILamp> l = new List<ILamp>(); busy = mute = false; bool hub = false; foreach (Process p in Process.GetProcessesByName("lghub_agent")) { hub = true; p.Dispose(); }
            foreach (Hid.Port p in Hid.Ports())
            {
                if (stopping || !on) break; bool logi = p.Page == 0xFF00 && p.Usage == 2 && p.Out == 20 && p.Path.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) >= 0, sonix = Sonix.Mine(p); if (!logi && !sonix && p.Page != 0x59) continue;
                if (logi && hub) { busy = true; continue; } DateTime until; if (silent.TryGetValue(p.Path, out until) && DateTime.UtcNow < until) { mute = true; continue; } int had = l.Count;
                if (logi) { Hid.Wire w = Hid.Wire.Open(p.Path); if (w != null) { foreach (Logi one in Logi.All(w)) l.Add(one); if (l.Count == had) w.Close(); } } else if (sonix) { Hid.Wire w = Hid.Wire.Open(p.Path, 64); Sonix k = w == null ? null : Sonix.Open(w, p.Name, Sonix.Note); if (k != null) l.Add(k); else if (w != null) w.Close(); } else { Row r = Row.Open(p); if (r != null) l.Add(r); }
                if (l.Count == had && !logi) { mute = true; silent[p.Path] = DateTime.UtcNow.AddMinutes(10); }
            }
            return l;
        }
    }

    /// Lights of Logitech, spoken to through their own receiver or cable (HID++ 2.0, feature 0x8071, rgbEffects). Every
    /// colour goes only to the memory that is lost without power: the profile the person saved in the mouse is never written.
    internal sealed class Logi : ILamp
    {
        internal interface IWire { void Send(byte[] b); byte[] Hear(int ms); void Close(); } // Hear: the next message, or null
        const byte Mine = 0x0B, Static = 1, Volatile = 1; readonly IWire wire; readonly byte who, feature, control, events; readonly byte[] still; bool taken;
        public string Name { get; private set; } public double Gap { get { return .2; } } public bool Keeps { get { return false; } }
        Logi(IWire w, byte id, byte f, byte c, byte e, byte[] effects) { wire = w; who = id; feature = f; control = c; events = e; still = effects; Name = "Logitech"; }
        /// The payload of the answer, or null when there is none or it is a refusal.
        internal static byte[] Ask(IWire w, byte who, byte feature, int fn, params byte[] a) { return Put(w, who, feature, fn, false, a); }
        /// One question at a time on each port, whoever asks: the light, the settings of the mouse and the battery share the same receiver.
        /// late: this thing only hands over an answer when the next question arrives, so a harmless one (a ping) goes after it.
        internal static byte[] Put(IWire w, byte who, byte feature, int fn, bool late, byte[] a)
        {
            Hid.Wire shared = w as Hid.Wire; lock (shared == null ? (object)w : shared.Gate) return Talk(w, who, feature, fn, late, a);
        }
        static byte[] Talk(IWire w, byte who, byte feature, int fn, bool late, byte[] a)
        {
            byte[] b = new byte[20]; b[0] = 0x11; b[1] = who; b[2] = feature; b[3] = (byte)(fn << 4 | Mine); Array.Copy(a, 0, b, 4, a.Length);
            try { for (int i = 0; i < 16 && w.Hear(0) != null; i++) { } /* an answer that came after its question was given up must not pass for this one */ w.Send(b); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 400) { int left = 400 - (int)Math.Min(400, t.ElapsedMilliseconds); byte[] r = w.Hear(late ? Math.Min(60, left) : left); if (r == null && late) { late = false; byte[] ping = new byte[20]; ping[0] = 0x11; ping[1] = who; ping[3] = 0x10 | 0x0E; ping[6] = 0x5A; w.Send(ping); continue; } if (r == null) return null; if (r.Length < 7 || r[1] != who) continue; if (r[2] == 0xFF && r[3] == feature && r[4] == b[3]) return null; if (r[2] == feature && r[3] == b[3]) { byte[] p = new byte[16]; Array.Copy(r, 4, p, 0, Math.Min(16, r.Length - 4)); return p; } } } catch (IOException) { } catch (ObjectDisposedException) { } return null;
        }
        internal static byte Index(IWire w, byte who, int f) { byte[] r = Ask(w, who, 0, 0, (byte)(f >> 8), (byte)f); return r == null ? (byte)0 : r[0]; }
        internal static List<Logi> All(IWire w)
        {
            List<Logi> l = new List<Logi>(); foreach (byte id in new byte[] { 1, 2, 3, 4, 5, 6, 0xFF })
            {
                if (id == 0xFF && l.Count > 0 || Ask(w, id, 0, 1, 0, 0, 0x5A) == null) continue; byte f = Index(w, id, 0x8071); if (f == 0) continue; byte[] all = Ask(w, id, f, 0, 0xFF, 0xFF, 0), was = Ask(w, id, f, 5, 0); if (all == null || was == null) continue;
                byte[] still = new byte[Math.Min(all[2], (byte)16)]; bool any = false; for (byte z = 0; z < still.Length; z++) { still[z] = 0xFF; byte[] c = Ask(w, id, f, 0, z, 0xFF, 0); for (byte e = 0; c != null && e < c[4]; e++) { byte[] x = Ask(w, id, f, 0, z, e, 0); if (x != null && x[2] == 0 && x[3] == Static) { still[z] = e; any = true; break; } } }
                if (!any) continue; Logi one = new Logi(w, id, f, (byte)(was[1] & ~1), was[2], still); one.Called(); l.Add(one); // the bit of the colours is left clear: if it was set, it was by a program that is gone
            }
            return l;
        }
        void Called() { string s = Called(wire, who); if (s != null) Name = s; }
        /// The name the thing gives itself, or null.
        internal static string Called(IWire wire, byte who) { byte f = Index(wire, who, 5); if (f == 0) return null; byte[] n = Ask(wire, who, f, 0); if (n == null) return null; StringBuilder s = new StringBuilder(); while (s.Length < n[0]) { byte[] p = Ask(wire, who, f, 1, (byte)s.Length); if (p == null) return null; int had = s.Length; foreach (byte c in p) if (s.Length < n[0] && c >= 32 && c < 127) s.Append((char)c); if (s.Length == had) return null; } return s.Length > 0 ? s.ToString() : null; }
        public bool Set(Rgb[] f)
        {
            // Asked again each time the whole colour is repeated: a mouse that slept forgets who was in charge.
            Rgb c = f[f.Length - 1]; /* it sits to the right of the keyboard, so waves run into it */ byte[] now = taken ? Ask(wire, who, feature, 5, 0) : null; if (now == null || (now[1] & 1) == 0) { if (Ask(wire, who, feature, 5, 1, (byte)(control | 1), events) == null) { taken = false; return false; } taken = true; }
            for (byte z = 0; z < still.Length; z++) if (still[z] != 0xFF && Ask(wire, who, feature, 1, z, still[z], (byte)c.Byte(0), (byte)c.Byte(1), (byte)c.Byte(2), 0, 0, 0, 0, 0, 0, 0, Volatile) == null) return false; return true;
        }
        public void Free() { if (taken) Ask(wire, who, feature, 5, 1, control, events); taken = false; }
        public void Close() { wire.Close(); }
    }

    /// A keyboard with the Sonix chip 0C45:5004 on the cable (Redragon Draconic). Eight numbers say how it shines: mode, strength,
    /// speed, way, any colour, red, green, blue. They stay in the keyboard without power, so what it had is read first, kept in a
    /// file until it is given back, and nothing is written when it already shines like that.
    internal sealed class Sonix : ILamp
    {
        readonly Logi.IWire wire; readonly byte[] was; readonly string note; public string Name { get; private set; } public double Gap { get { return 5; } } public bool Keeps { get { return true; } }
        internal static string Note { get { return Path.Combine(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "teclado-antes.txt"); } }
        Sonix(Logi.IWire w, string name, string file, byte[] before) { wire = w; Name = string.IsNullOrEmpty(name) ? "Redragon" : name; note = file; was = before; }
        internal static bool Mine(Hid.Port p) { return p.Page == 0xFF1C && p.Usage == 0x92 && p.Out == 64 && p.Path.IndexOf("vid_0c45&pid_5004", StringComparison.OrdinalIgnoreCase) >= 0; }
        internal static byte[] Pack(byte command, byte[] data, int size) { byte[] b = new byte[64]; b[0] = 4; b[3] = command; b[4] = (byte)size; if (data != null) Array.Copy(data, 0, b, 8, data.Length); int sum = 0; for (int i = 3; i < 64; i++) sum += b[i]; b[1] = (byte)sum; b[2] = (byte)(sum >> 8); return b; }
        static byte[] Ask(Logi.IWire w, byte command, byte[] data, int size)
        {
            try { for (int i = 0; i < 16 && w.Hear(0) != null; i++) { } w.Send(Pack(command, data, size)); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 700) { byte[] r = w.Hear(700 - (int)Math.Min(699, t.ElapsedMilliseconds)); if (r == null) return null; if (r.Length == 64 && r[0] == 4 && r[3] == command) return r; } } catch (IOException) { } catch (ObjectDisposedException) { } return null;
        }
        static bool Sane(byte[] v) { return v != null && v.Length == 8 && v[0] >= 1 && v[0] <= 0x14 && v[1] <= 4 && v[2] <= 5; }
        internal static bool Same(byte[] a, byte[] b) { if (a == null || b == null) return false; for (int i = 0; i < 8; i++) if (a[i] != b[i]) return false; return true; }
        static byte[] Read(Logi.IWire w) { byte[] r; if (Ask(w, 1, null, 0) == null) return null; try { r = Ask(w, 5, null, 8); } finally { Ask(w, 2, null, 0); } if (r == null) return null; byte[] v = new byte[8]; Array.Copy(r, 8, v, 0, 8); return v; }
        /// Read twice: a keyboard that does not say clearly how it shines now is left alone, since it could not be given back.
        internal static Sonix Open(Logi.IWire w, string name, string file)
        {
            byte[] a = Read(w), b = Read(w), before = null; if (!Sane(a) || !Same(a, b)) return null; try { if (File.Exists(file)) { byte[] kept = Convert.FromBase64String(File.ReadAllText(file).Trim()); if (Sane(kept)) before = kept; } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (FormatException) { } return new Sonix(w, name, file, before ?? a);
        }
        bool Put(byte[] v) { byte[] now = Read(wire); if (now == null) return false; if (Same(now, v)) return true; if (Ask(wire, 1, null, 0) == null) return false; try { Ask(wire, 6, v, 8); } finally { Ask(wire, 2, null, 0); } return Same(Read(wire), v); }
        public bool Set(Rgb[] f) { Rgb c = f[f.Length / 2]; return Wear(new byte[] { 6, 4, 3, 0, 0, (byte)c.Byte(0), (byte)c.Byte(1), (byte)c.Byte(2) }); }
        internal bool Wear(byte[] v) { try { if (!File.Exists(note)) File.WriteAllText(note, Convert.ToBase64String(was)); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } return Put(v); }
        /// The effect of the keyboard itself that looks like the chosen one, or null when its colours can simply be followed.
        internal static byte[] Twin(Config c)
        {
            if (!c.On) return null; EffectSettings s = c.For(c.Effect); int light = Math.Max(1, Math.Min(4, (int)Math.Round(s.Brightness / 25))), slow = Math.Max(0, Math.Min(5, 5 - (int)Math.Round(s.Speed / 20))); Func<byte, bool, int, byte[]> make = delegate(byte mode, bool any, int at) { Rgb x = new Rgb(1, 1, 1); if (s.Colors.Count > 0) Rgb.TryHex(s.Colors[Math.Min(at, s.Colors.Count - 1)], out x); return new byte[] { mode, (byte)light, (byte)slow, 0, (byte)(any ? 1 : 0), (byte)x.Byte(0), (byte)x.Byte(1), (byte)x.Byte(2) }; };
            switch (c.Effect) { case "wave": return make(2, true, 0); case "breath": return make(5, false, 0); case "heart": return make(5, false, 1); case "typing": return make(7, false, 1); case "keys": return make(7, true, 0); case "palette": case "aurora": return make(6, false, 0); case "audio": case "fire": case "storm": return make(6, false, 1); default: return null; }
        }
        public void Free() { if (Put(was)) try { File.Delete(note); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public void Close() { wire.Close(); }
    }

    /// Lights that follow the open standard of Windows (HID LampArray, "Dynamic Lighting"), of any maker.
    internal sealed class Row : ILamp
    {
        readonly SafeFileHandle file; readonly int size, last; readonly byte range, control; readonly bool board; bool taken; public string Name { get; private set; } public double Gap { get; private set; } public bool Keeps { get { return false; } }
        Row(SafeFileHandle h, Hid.Port p, byte[] about) { file = h; size = p.Feature; range = p.Reports[0x61]; control = p.Reports[0x71]; last = BitConverter.ToUInt16(about, 1) - 1; board = BitConverter.ToInt32(about, 15) == 1; Name = p.Name == "" || p.Name.Contains("VHF") ? Lang.T("aparelho com luz") : p.Name; Gap = Math.Max(.1, BitConverter.ToInt32(about, 19) / 1000000.0); }
        internal static Row Open(Hid.Port p)
        {
            if (p.Feature < 23 || !p.Reports.ContainsKey(3) || !p.Reports.ContainsKey(0x61) || !p.Reports.ContainsKey(0x71)) return null; SafeFileHandle h = Hid.Open(p.Path, false); if (h == null) return null; byte[] b = new byte[p.Feature]; b[0] = p.Reports[3]; if (Hid.HidD_GetFeature(h, b, b.Length) && BitConverter.ToUInt16(b, 1) > 0) return new Row(h, p, b); h.Dispose(); return null;
        }
        /// One colour for all of its lights, as the standard writes it: flags, first, last, red, green, blue, strength.
        internal static byte[] Colour(int size, byte report, int last, Rgb c) { byte[] b = new byte[size]; b[0] = report; b[1] = 1; b[4] = (byte)last; b[5] = (byte)(last >> 8); b[6] = (byte)c.Byte(0); b[7] = (byte)c.Byte(1); b[8] = (byte)c.Byte(2); b[9] = 255; return b; }
        bool Own(bool it) { byte[] b = new byte[size]; b[0] = control; b[1] = (byte)(it ? 1 : 0); return Hid.HidD_SetFeature(file, b, b.Length); }
        public bool Set(Rgb[] f) { if (!taken && !(taken = Own(false))) return false; byte[] b = Colour(size, range, last, f[board ? f.Length / 2 : f.Length - 1]); return Hid.HidD_SetFeature(file, b, b.Length); }
        public void Free() { if (taken) Own(true); taken = false; }
        public void Close() { file.Dispose(); }
    }

    internal static class Hid
    {
        internal sealed class Port { public string Path, Name; public int Page, Usage, Out, Feature; public Dictionary<int, byte> Reports = new Dictionary<int, byte>(); } // Reports: which report carries each value that can be read or set
        [StructLayout(LayoutKind.Sequential)] struct Face { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, Page, In, Out, Feature; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved; public ushort Nodes, InButtons, InValues, InData, OutButtons, OutValues, OutData, FeatureButtons, FeatureValues, FeatureData; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g); [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p); [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder b, int bytes); [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out Caps c); [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int kind, byte[] b, ref ushort n, IntPtr p);
        [DllImport("hid.dll")] internal static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n); [DllImport("hid.dll")] internal static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr w, int f); [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref Face f);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref Face f, IntPtr d, int n, out int need, IntPtr q); [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string p, uint access, int share, IntPtr q, int how, int flags, IntPtr t);
        internal static SafeFileHandle Open(string path, bool overlapped) { SafeFileHandle h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, overlapped ? 0x40000000 : 0, IntPtr.Zero); if (!h.IsInvalid) return h; h.Dispose(); return null; }
        internal static List<Port> Ports()
        {
            List<Port> l = new List<Port>(); Guid g; HidD_GetHidGuid(out g); IntPtr s = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12); if (s == new IntPtr(-1)) return l; Face f = new Face(); f.Size = Marshal.SizeOf(typeof(Face));
            try
            {
                for (int i = 0; SetupDiEnumDeviceInterfaces(s, IntPtr.Zero, ref g, i, ref f); i++)
                {
                    int need; SetupDiGetDeviceInterfaceDetail(s, ref f, IntPtr.Zero, 0, out need, IntPtr.Zero); if (need < 8) continue; string path = null; IntPtr m = Marshal.AllocHGlobal(need); try { Marshal.WriteInt32(m, IntPtr.Size == 8 ? 8 : 6); if (SetupDiGetDeviceInterfaceDetail(s, ref f, m, need, out need, IntPtr.Zero)) path = Marshal.PtrToStringUni(new IntPtr(m.ToInt64() + 4)); } finally { Marshal.FreeHGlobal(m); } if (path == null) continue;
                    using (SafeFileHandle h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) // asks for no access: nothing is read from a keyboard or a mouse here
                    {
                        IntPtr p; if (h.IsInvalid || !HidD_GetPreparsedData(h, out p)) continue; try
                        {
                            Caps c; HidP_GetCaps(p, out c); if (c.Page != 0x59 && c.Page != 0xFF00 && c.Page != 0xFF43 && c.Page != 0xFF1C) continue; Port q = new Port { Path = path, Page = c.Page, Usage = c.Usage, Out = c.Out, Feature = c.Feature }; StringBuilder n = new StringBuilder(127); q.Name = HidD_GetProductString(h, n, 252) ? n.ToString().Trim() : "";
                            if (c.Page == 0x59 && c.FeatureValues > 0) { ushort many = c.FeatureValues; byte[] v = new byte[72 * many]; HidP_GetValueCaps(2, v, ref many, p); for (int k = 0; k < many; k++) q.Reports[BitConverter.ToUInt16(v, 72 * k + 56)] = v[72 * k + 2]; } l.Add(q);
                        }
                        finally { HidD_FreePreparsedData(p); }
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(s); } return l;
        }
        /// A port, opened once however many parts of the program use it. The last one to leave closes it; one that broke is never handed out again.
        internal sealed class Wire : Logi.IWire
        {
            sealed class Port_ { public FileStream S; public IAsyncResult Waiting; public byte[] Into; public int Users, Size; public volatile bool Dead; }
            static readonly Dictionary<string, Port_> all = new Dictionary<string, Port_>(StringComparer.OrdinalIgnoreCase); readonly Port_ p; readonly string path; volatile bool closed; Wire(string at, Port_ port) { path = at; p = port; }
            internal object Gate { get { return p; } } internal bool Broken { get { return closed || p.Dead; } }
            internal static Wire Open(string path, int size = 20)
            {
                lock (all) { Port_ p; if (!all.TryGetValue(path, out p) || p.Dead) { SafeFileHandle h = Hid.Open(path, true); if (h == null) return null; p = new Port_(); p.Size = size; try { p.S = new FileStream(h, FileAccess.ReadWrite, size, true); } catch (IOException) { h.Dispose(); return null; } all[path] = p; } p.Users++; return new Wire(path, p); }
            }
            void Here() { if (closed || p.Dead) throw new ObjectDisposedException("Wire"); }
            public void Send(byte[] b) { Here(); try { p.S.Write(b, 0, b.Length); p.S.Flush(); } catch (IOException) { p.Dead = true; throw; } }
            /// A read that got nothing stays open and serves the next question, or it would swallow that answer.
            public byte[] Hear(int ms) { Here(); try { if (p.Waiting == null) { p.Into = new byte[p.Size]; p.Waiting = p.S.BeginRead(p.Into, 0, p.Size, null, null); } if (!p.Waiting.AsyncWaitHandle.WaitOne(Math.Max(1, ms))) return null; IAsyncResult w = p.Waiting; p.Waiting = null; int n = p.S.EndRead(w); byte[] r = new byte[n]; Array.Copy(p.Into, r, n); return r; } catch (IOException) { p.Dead = true; throw; } }
            public void Close() { lock (all) { if (closed) return; closed = true; if (--p.Users > 0) return; Port_ now; if (all.TryGetValue(path, out now) && now == p) all.Remove(path); } lock (p) try { p.S.Dispose(); } catch (IOException) { } }
        }
    }
}
