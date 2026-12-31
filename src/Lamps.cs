using System;
using System.Collections.Concurrent;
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
        sealed class Held { public ILamp Lamp; public Rgb[] Sent; public byte[] Twin; public string Worn; public double At, Whole; public int Bad; /* on its own grid, so that a late step does not push the next ones */ public void Went(double now) { At = now - At < 2 * Lamp.Gap ? At + Lamp.Gap : now; } }
        readonly object gate = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); readonly Stopwatch clock = Stopwatch.StartNew(); double moved; readonly Thread thread; readonly List<Held> held = new List<Held>(); Rgb[] next; volatile bool on, stopping; volatile string story;
        public Func<double> Idle = delegate { return Sensors.IdleSeconds(); }; internal Func<bool> Dark = delegate { return Eyes.Dark; }; internal Func<int> Plugged = delegate { return Hid.Count(); }; internal Func<bool> Windows_ = delegate { return Hid.WindowsLights(); }; public Func<List<ILamp>> Find; public double Again = 30, Calm = 2; // Calm: how long a colour has to stay before it goes to a lamp that keeps it
        public string Story { get { return story; } } // what was found, for the person; null while the option is off
        public Lamps() { Find = delegate { return Look(); }; thread = new Thread(Run, 256 * 1024); thread.IsBackground = true; thread.Start(); }
        /// Another user of Windows has the screen: everything is given back, and nothing is looked for until this one returns.
        public bool Yielded { set { if (yielded == value) return; yielded = value; wake.Set(); } } volatile bool yielded;
        public void Enable(bool v) { if (on == v) return; on = v; wake.Set(); }
        Dictionary<string, LampTaste> tastes = new Dictionary<string, LampTaste>(); volatile LampSeen[] seen = new LampSeen[0]; internal LampSeen[] Seen { get { return seen; } }
        /// Who follows and how each one is corrected, by name.
        public void Taste(Dictionary<string, LampTaste> all) { Dictionary<string, LampTaste> c = new Dictionary<string, LampTaste>(); if (all != null) foreach (KeyValuePair<string, LampTaste> t in all) if (t.Value != null) c[t.Key] = t.Value.Copy(); lock (gate) tastes = c; wake.Set(); }
        LampTaste Of(ILamp l) { LampTaste t; lock (gate) return tastes.TryGetValue(l.Name, out t) ? t : new LampTaste { On = !(l is IShy) }; }
        byte[] like; DateTime liked;
        /// An effect that never stops cannot be copied colour by colour to a keyboard that keeps them: it gets its own effect of the same kind, once. Null: follow the colours.
        public void Like(byte[] twin) { lock (gate) { if (twin == null && like == null || twin != null && Sonix.Same(twin, like)) return; like = twin; liked = DateTime.UtcNow; } wake.Set(); }
        public void Show(Rgb[] frame) { bool first = false; lock (gate) { if (Far(frame, next) > 0) { double t = clock.Elapsed.TotalSeconds; first = next == null || t - moved > .4; moved = t; } next = (Rgb[])frame.Clone(); } if (first) wake.Set(); } // it began to move again: whoever rested on a still colour is woken
        internal static uint Word(Rgb c) { return (uint)(c.Byte(0) << 16 | c.Byte(1) << 8 | c.Byte(2)); }
        internal static int Far(Rgb[] a, Rgb[] b) { if (a == null || b == null || a.Length != b.Length) return 255; int d = 0; for (int i = 0; i < a.Length; i++) d = Math.Max(d, Engine.Distance(Word(a[i]), Word(b[i]))); return d; }
        static bool Black(Rgb[] f) { foreach (Rgb c in f) if (Word(c) != 0) return false; return true; }
        void Let(bool all) { foreach (Held h in held) if ((h.Sent != null || h.Worn != null) && (all || !h.Lamp.Keeps)) { h.Lamp.Free(); h.Sent = null; h.Worn = null; } }
        MouseLight own; string whose;
        /// The light chosen for the mouse itself, for when it does not follow the keyboard. null: as the mouse has it. name: only the lamp with this name.
        public void Own(MouseLight l, string name) { if (l != null && (l.Mode == "" || name == null)) l = null; lock (gate) { if ((l == null ? "" : l.Key + name) == (own == null ? "" : own.Key + whose)) return; own = l == null ? null : l.Copy(); whose = name; } wake.Set(); }
        /// One look at the light of the mouse alone. The mouse runs the effect by itself, so it is sent once and then only checked.
        int Solo(MouseLight l, string name, ref double search)
        {
            double idle = Idle(), now = clock.Elapsed.TotalSeconds; if (l.Rest == 0 && idle > 60) { Let(false); return 1000; } bool dark = l.Rest > 0 && idle >= l.Rest * 60; if (dark && held.Count == 0) return 1000;
            if (held.Count == 0 && now >= search) { foreach (ILamp x in Find()) { Logi m = x as Logi; if (m != null && m.Name == name) held.Add(new Held { Lamp = x, At = -99 }); else x.Close(); } search = clock.Elapsed.TotalSeconds + Again; }
            for (int i = held.Count - 1; i >= 0; i--) if (!Worn_(held[i], l, dark)) { held[i].Lamp.Close(); held.RemoveAt(i); search = Math.Min(search, clock.Elapsed.TotalSeconds + 5); }
            return 500;
        }
        /// How long to sleep until the turn of this lamp. One whose turn has come and has nothing new to show waits for the color to move: it does not keep the processor awake.
        internal static double Nap(double left) { return left > 0 ? Math.Max(.01, left) : .05; }
        /// False when it stopped answering.
        bool Worn_(Held h, MouseLight l, bool dark)
        {
            string want = l.Key + (dark ? "|off" : ""); Logi m = (Logi)h.Lamp; double now = clock.Elapsed.TotalSeconds; bool same = h.Worn == want; if (same && (dark || now - h.Whole <= 10) || now - h.At < h.Lamp.Gap) return true; h.At = now; if (same && m.Kept) { h.Whole = now; h.Bad = 0; return true; }
            if (m.Wear(l, dark)) { h.Worn = want; h.Sent = null; h.Whole = now; h.Bad = 0; return true; } return ++h.Bad < 3;
        }
        void Drop() { Let(true); foreach (Held h in held) h.Lamp.Close(); held.Clear(); seen = new LampSeen[0]; }
        /// Something was plugged in or pulled out: everything is looked for again. What keeps the colour in a memory is not made to write it twice.
        void Again_() { Let(false); foreach (Held h in held) h.Lamp.Close(); held.Clear(); }
        void Run()
        {
            double search = 0, look = 0, tell = 0, broke = 0; int plugged = -1, had = -1; bool alone = false; using (Metre pace = new Metre(wake)) while (!stopping) try
            {
                if (yielded) { Drop(); story = null; alone = false; search = tell = 0; plugged = -1; wake.WaitOne(); continue; }
                MouseLight mine; string name; lock (gate) { mine = own; name = whose; } if (alone != (!on && mine != null)) { alone = !alone; Drop(); search = 0; } if (alone) { story = null; wake.WaitOne(Solo(mine, name, ref search)); continue; }
                if (!on) { Drop(); story = null; search = tell = 0; plugged = -1; wake.WaitOne(); continue; }
                Rgb[] f; double last; lock (gate) { f = next; last = moved; } double now = clock.Elapsed.TotalSeconds; if (f == null) { wake.WaitOne(200); continue; }
                // Nobody here: a wireless mouse has to be able to sleep. Lights that are off stay off.
                if (Idle() > 60 && !Black(f)) { Let(false); wake.WaitOne(1000); continue; }
                if (now >= look) { look = now + 3; int n = Plugged(); if (plugged >= 0 && n != plugged) { Again_(); search = 0; } plugged = n; }
                if (held.Count == 0 && now >= search) { foreach (ILamp l in Find()) held.Add(new Held { Lamp = l, At = -99 }); search = clock.Elapsed.TotalSeconds + Again; }
                double kept; lock (gate) kept = (DateTime.UtcNow - liked).TotalSeconds; bool settled = now - last > .4, done = now - last > Calm + 1 && kept > Calm + 1 && held.TrueForAll(delegate(Held h) { return h.Bad == 0; }); double soon = done ? 1 : settled ? .25 : .1; /* done: every one had the time to get the colour that stayed */
                for (int i = held.Count - 1; i >= 0; i--)
                {
                    Held h = held[i]; now = clock.Elapsed.TotalSeconds; Sonix own = h.Lamp as Sonix; byte[] twin = null; double since = 0; LampTaste taste = Of(h.Lamp); if (!taste.On) { Logi solo = h.Lamp as Logi; if (mine != null && solo != null && solo.Name == name) { if (!Worn_(h, mine, false)) { h.Lamp.Close(); held.RemoveAt(i); search = Math.Min(search, now + 5); } } else if (h.Sent != null || h.Worn != null || h.Twin != null) { h.Lamp.Free(); h.Sent = null; h.Worn = null; h.Twin = null; } continue; } h.Worn = null; bool plain = taste.Color != null; /* a colour that stays does not wait for the one of the desk to stop */ if (own != null && !plain && !(Black(f) && now - last >= Calm)) lock (gate) { twin = like; since = (DateTime.UtcNow - liked).TotalSeconds; }
                    if (twin != null)
                    {
                        if (since < Calm || now - h.At < h.Lamp.Gap || Sonix.Same(twin, h.Twin) && now - h.Whole <= 30) continue; h.At = now; if (own.Wear(twin)) { h.Twin = twin; h.Sent = f; h.Whole = now; h.Bad = 0; } else if (++h.Bad >= 3) { h.Lamp.Close(); held.RemoveAt(i); search = Math.Min(search, now + 5); } continue;
                    }
                    if (h.Twin != null) { h.Twin = null; h.Whole = -99; } if (h.Lamp.Keeps && now - last < Calm && (!plain || Black(f))) continue; if (!h.Lamp.Keeps && !settled) soon = Math.Min(soon, Nap(h.At + h.Lamp.Gap - now)); Rgb[] fit = taste.Dress(f); int far = Far(fit, h.Sent); Blue blue = h.Lamp as Blue; bool whole = now - h.Whole > (blue != null && blue.Hushed ? 2 : 30) && !Dark(); /* it slept, or another program changed it; with the screen off everything stands still */ if (now - h.At < h.Lamp.Gap - .002 || !whole && (far == 0 || far < 8 && !settled)) continue;
                    h.Went(now); if (h.Lamp.Set(fit)) { h.Sent = fit; h.Whole = now; h.Bad = 0; if (!settled && !h.Lamp.Keeps) soon = Math.Min(soon, Math.Max(.01, h.At + h.Lamp.Gap - clock.Elapsed.TotalSeconds)); } else if (++h.Bad >= 3) { h.Lamp.Close(); held.RemoveAt(i); search = Math.Min(search, now + 5); }
                }
                if ((held.Count != had || now >= tell) && now >= broke) { had = held.Count; tell = now + (done ? 5 : 1); Tell(); } if (pace.Wait(held.Count == 0 ? 1 : soon)) tell = 0;
            }
            catch (Exception) { try { Drop(); } catch (Exception) { held.Clear(); } broke = search = clock.Elapsed.TotalSeconds + 5; /* until the next try the failure stays told */ story = Lang.T("A conversa com os aparelhos com luz falhou. Tento de novo sozinho."); wake.WaitOne(5000); } // a lamp that breaks takes only the lamps with it
            try { Drop(); } catch (Exception) { }
        }
        void Tell()
        {
            List<LampSeen> all = new List<LampSeen>(); List<string> n = new List<string>(); bool open = false; foreach (Held h in held) { ILamp l = h.Lamp; if (all.Exists(delegate(LampSeen x) { return x.Name == l.Name; })) continue; bool follows = Of(l).On; open |= follows && l is Row; all.Add(new LampSeen { Name = l.Name, On = follows, Keeps = l.Keeps, Kind = l is Blue ? "mic" : l is Sonix || l is Via || l is Row && ((Row)l).Board ? "keys" : l is Logi ? ((Logi)l).Kind : "" }); if (follows) n.Add(l.Name); } seen = all.ToArray();
            if (held.Count > 0) story = n.Count == 0 ? Lang.T("Nenhum aparelho escolhido para seguir a cor.") : Lang.T("Na mesma cor: ") + string.Join(", ", n.ToArray()) + "." + (open && Windows_() ? Lang.T(" A Iluminação Dinâmica do Windows também está ligada e disputa a cor. Desligue em Configurações, Personalização.") : "");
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
                if (stopping || !on) break; bool logi = Logi.Speaks(p), sonix = Sonix.Mine(p), via = Via.Mine(p), mic = YetiMic.Mine(p); if (!logi && !sonix && !via && !mic && p.Page != 0x59) continue;
                if ((logi || mic) && hub) { busy = true; continue; } DateTime until; if (silent.TryGetValue(p.Path, out until) && DateTime.UtcNow < until) { mute = true; continue; } int had = l.Count;
                if (logi) { Hid.Wire w = Hid.Wire.Open(p.Path); if (w != null) { foreach (Logi one in Logi.All(w)) l.Add(one); if (l.Count == had) w.Close(); } } else if (sonix) { Hid.Wire w = Hid.Wire.Open(p.Path, 64); Sonix k = w == null ? null : Sonix.Open(w, p.Name, Sonix.NoteFor(p), Sonix.Newer(p)); if (k != null) l.Add(k); else if (w != null) w.Close(); } else if (via) { Hid.Wire w = Hid.Wire.Open(p.Path, 33); Via k = w == null ? null : Via.Open(w, p.Name); if (k != null) l.Add(k); else if (w != null) w.Close(); } else if (mic) { Hid.Port at = p; l.Add(new Blue(delegate { Hid.Wire w = Hid.Wire.Open(at.Path); if (w == null) return null; YetiMic y = YetiMic.Open(w); if (y == null) w.Close(); return y; })); } else { Row r = Row.Open(p); if (r != null) l.Add(r); }
                if (l.Count == had && !logi) { mute = true; silent[p.Path] = DateTime.UtcNow.AddMinutes(10); }
            }
            return l;
        }
    }

    /// Lights of Logitech, spoken to through their own receiver or cable (HID++ 2.0, features 0x8071 and, on older things, 0x8070). What each
    /// zone can do is asked to the thing itself. Every colour goes only to the memory that is lost without power: the profile the person
    /// saved in the mouse is never written here.
    internal sealed class Logi : ILamp
    {
        internal interface IWire { void Send(byte[] b); byte[] Hear(int ms); void Close(); } // Hear: the next message, or null
        /// Something that also hears what the thing says by itself. What is given here runs on the thread that reads, so it must not ask anything.
        internal interface IEar { void Listen(Action<byte[]> heard); }
        /// The collection where long messages of HID++ go, of any thing of this maker: receiver or cable (FF00:2) and Bluetooth (FF43:202).
        internal static bool Speaks(Hid.Port p) { return p.Out == 20 && (p.Page == 0xFF00 && p.Usage == 2 || p.Page == 0xFF43 && p.Usage == 0x0202) && p.Path.IndexOf("046d", StringComparison.OrdinalIgnoreCase) >= 0; }
        const byte Mine = 0x0B, Static = 1, Cycle = 3, Breath = 0x0A, None = 0xFF; readonly IWire wire; readonly byte who, feature, control, events; readonly bool old; readonly byte[] still, breath, cycle; bool taken;
        public string Name { get; private set; } public string Kind { get; private set; } public double Gap { get { return .2; } } public bool Keeps { get { return false; } }
        Logi(IWire w, byte id, byte f, bool older, byte c, byte e, byte[][] effects) { wire = w; who = id; feature = f; old = older; control = c; events = e; still = effects[0]; breath = effects[1]; cycle = effects[2]; Name = "Logitech"; Kind = "mouse"; }
        /// Where each zone keeps the steady colour, the breathing and the cycle of colours; null when the thing has no lights that take a colour.
        static byte[][] Effects(IWire w, byte id, byte f, bool old)
        {
            byte[] all = old ? Ask(w, id, f, 0) : Ask(w, id, f, 0, 0xFF, 0xFF, 0); if (all == null) return null; int zones = Math.Min((int)all[old ? 0 : 2], 16); byte[][] l = new byte[3][]; for (int k = 0; k < 3; k++) { l[k] = new byte[zones]; for (int z = 0; z < zones; z++) l[k][z] = None; } bool any = false;
            for (byte z = 0; z < zones; z++) { byte[] c = old ? Ask(w, id, f, 1, z) : Ask(w, id, f, 0, z, 0xFF, 0); int n = c == null ? 0 : Math.Min((int)c[old ? 3 : 4], 32); for (byte e = 0; e < n; e++) { byte[] x = old ? Ask(w, id, f, 2, z, e) : Ask(w, id, f, 0, z, e, 0); if (x == null || x[2] != 0) continue; int k = x[3] == Static ? 0 : x[3] == Breath ? 1 : x[3] == Cycle ? 2 : -1; if (k < 0 || l[k][z] != None) continue; l[k][z] = e; any |= k == 0; } } return any ? l : null;
        }
        /// Which effects a thing runs by itself: "fixed", "breath", "cycle". Empty when it has no lights of this kind.
        internal static string[] Kinds(IWire w, byte id)
        {
            List<string> l = new List<string>(); foreach (int page in new int[] { 0x8071, 0x8070 }) { byte f = Index(w, id, page); byte[][] e = f == 0 ? null : Effects(w, id, f, page == 0x8070); if (e == null) continue; string[] name = { "fixed", "breath", "cycle" }; for (int k = 0; k < 3; k++) if (Array.Exists(e[k], delegate(byte b) { return b != None; })) l.Add(name[k]); break; } return l.ToArray();
        }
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
            try { for (int i = 0; i < 16 && w.Hear(0) != null; i++) { } /* an answer that came after its question was given up must not pass for this one */ w.Send(b); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 400) { int left = 400 - (int)Math.Min(400, t.ElapsedMilliseconds); byte[] r = w.Hear(late ? Math.Min(60, left) : left); if (r == null && late) { late = false; byte[] ping = new byte[20]; ping[0] = 0x11; ping[1] = who; ping[3] = 0x10 | 0x0E; ping[6] = 0x5A; w.Send(ping); continue; } if (r == null) return null; if (r.Length < 7 || r[1] != who && !(who == 0xFF && r[1] == 0)) /* by Bluetooth some answer as number 0 */ continue; if (r[2] == 0xFF && r[3] == feature && r[4] == b[3]) return null; if (r[2] == feature && r[3] == b[3]) { byte[] p = new byte[16]; Array.Copy(r, 4, p, 0, Math.Min(16, r.Length - 4)); return p; } } } catch (IOException) { } catch (ObjectDisposedException) { } return null;
        }
        internal static byte Index(IWire w, byte who, int f) { byte[] r = Ask(w, who, 0, 0, (byte)(f >> 8), (byte)f); return r == null ? (byte)0 : r[0]; }
        internal static List<Logi> All(IWire w)
        {
            List<Logi> l = new List<Logi>(); foreach (byte id in new byte[] { 1, 2, 3, 4, 5, 6, 0xFF })
            {
                if (id == 0xFF && l.Count > 0 || Ask(w, id, 0, 1, 0, 0, 0x5A) == null) continue; bool older = false; byte f = Index(w, id, 0x8071); if (f == 0) { f = Index(w, id, 0x8070); older = true; } if (f == 0) continue; byte[] was = older ? new byte[16] : Ask(w, id, f, 5, 0); byte[][] e = was == null ? null : Effects(w, id, f, older); if (e == null) continue;
                Logi one = new Logi(w, id, f, older, (byte)(was[1] & ~1), was[2], e); one.Called(); l.Add(one); // the bit of the colours is left clear: if it was set, it was by a program that is gone
            }
            return l;
        }
        void Called() { string s = Called(wire, who); if (s != null) Name = s; Kind = Sort(wire, who); }
        /// What it says it is: 0 a keyboard, 2 only the numbers of one, 8 a headset; a mouse when it does not answer, as most of them are.
        internal static string Sort(IWire wire, byte who) { byte f = Index(wire, who, 5); byte[] p = f == 0 ? null : Ask(wire, who, f, 2); return p != null && (p[0] == 0 || p[0] == 2) ? "keys" : p != null && p[0] == 8 ? "" : "mouse"; }
        /// The name the thing gives itself, or null.
        internal static string Called(IWire wire, byte who) { byte f = Index(wire, who, 5); if (f == 0) return null; byte[] n = Ask(wire, who, f, 0); if (n == null) return null; StringBuilder s = new StringBuilder(); while (s.Length < n[0]) { byte[] p = Ask(wire, who, f, 1, (byte)s.Length); if (p == null) return null; int had = s.Length; foreach (byte c in p) if (s.Length < n[0] && c >= 32 && c < 127) s.Append((char)c); if (s.Length == had) return null; } return s.Length > 0 ? s.ToString() : null; }
        /// Whether the computer is still in charge of the light: a mouse that slept forgets it.
        internal bool Kept { get { if (!taken) return false; byte[] now = Ask(wire, who, feature, old ? 7 : 5, 0); return now != null && (now[old ? 0 : 1] & 1) != 0; } }
        bool Take() { if (Kept) return true; taken = (old ? Ask(wire, who, feature, 8, 1, 1) : Ask(wire, who, feature, 5, 1, (byte)(control | 1), events)) != null; return taken; }
        /// One effect in one zone: ten bytes that depend on the effect, and then where it is kept, always the memory that is lost.
        bool Put(byte zone, byte effect, byte[] ten) { byte[] a = new byte[13]; a[0] = zone; a[1] = effect; Array.Copy(ten, 0, a, 2, 10); a[12] = (byte)(old ? 0 : 1); return Ask(wire, who, feature, old ? 3 : 1, a) != null; }
        static byte[] Ten(Rgb c) { byte[] t = new byte[10]; t[0] = (byte)c.Byte(0); t[1] = (byte)c.Byte(1); t[2] = (byte)c.Byte(2); return t; }
        public bool Set(Rgb[] f)
        {
            // Asked again each time the whole colour is repeated: a mouse that slept forgets who was in charge.
            Rgb c = f[Kind == "keys" ? f.Length / 2 : f.Length - 1]; /* a mouse sits to the right of the keyboard, so waves run into it; another keyboard takes the middle */ if (!Take()) return false;
            for (byte z = 0; z < still.Length; z++) if (still[z] != None && !Put(z, still[z], Ten(c))) return false; return true;
        }
        /// An effect that the mouse runs by itself. A zone without that effect gets the steady colour. dark: off, because nobody is here.
        internal bool Wear(MouseLight l, bool dark)
        {
            if (!Take()) return false; Rgb c; if (dark || l.Mode == "off" || !Rgb.TryHex(l.Color, out c)) c = new Rgb(); byte strength = (byte)l.Strength; for (byte z = 0; z < still.Length; z++)
            {
                byte[] t = Ten(c); if (!dark && l.Mode == "breath" && breath[z] != None) { t[3] = (byte)(l.Period >> 8); t[4] = (byte)l.Period; t[5] = (byte)l.Curve; t[6] = strength; if (!Put(z, breath[z], t)) return false; }
                else if (!dark && l.Mode == "cycle" && cycle[z] != None) { t = new byte[10]; t[5] = (byte)(l.Period >> 8); t[6] = (byte)l.Period; t[7] = strength; if (!Put(z, cycle[z], t)) return false; }
                else if (still[z] != None && !Put(z, still[z], Ten(new Rgb(c.R * l.Strength / 100, c.G * l.Strength / 100, c.B * l.Strength / 100)))) return false;
            }
            return true;
        }
        public void Free() { if (taken) { if (old) Ask(wire, who, feature, 8, 0, 0); else Ask(wire, who, feature, 5, 1, control, events); } taken = false; }
        public void Close() { wire.Close(); }
    }

    /// A keyboard of the Sonix and EVision family on the cable (Redragon, Glorious, Ajazz, Tecware and others). Eight numbers say how it
    /// shines: mode, strength, speed, way, any colour, red, green, blue. They stay in the keyboard without power, so what it had is read
    /// first, kept in a file until it is given back, and nothing is written when it already shines like that. The newer ones keep three
    /// groups of settings, 64 bytes apart, and a first byte that says which one is in use. Measured on the 0C45:5004; the others come
    /// from the list that OpenRGB published, and are left alone unless their answer makes sense twice.
    internal sealed class Sonix : ILamp
    {
        readonly Logi.IWire wire; readonly byte[] was; readonly string note; readonly int at; readonly bool newer; public string Name { get; private set; } public double Gap { get { return 5; } } public bool Keeps { get { return true; } }
        internal static string Note { get { return Path.Combine(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "teclado-antes.txt"); } }
        Sonix(Logi.IWire w, string name, string file, byte[] before, int where, bool v2) { wire = w; Name = string.IsNullOrEmpty(name) ? "Redragon" : name; note = file; was = before; at = where; newer = v2; }
        static readonly string[] First = { "0c45:5004", "0c45:5104", "0c45:5204", "0c45:652f", "0c45:7672", "0c45:7698", "0c45:8513", "0c45:8520", "320f:5000", "320f:502a", "320f:505b", "320f:5064", "320f:5078", "320f:5084" }, Second = { "320f:5041", "320f:5055", "320f:50f6", "3299:0012" };
        static bool Any(Hid.Port p, string[] l) { foreach (string x in l) if (p.Path.IndexOf("vid_" + x.Substring(0, 4) + "&pid_" + x.Substring(5), StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        internal static bool Newer(Hid.Port p) { return Any(p, Second); }
        internal static bool Mine(Hid.Port p) { return p.Page == 0xFF1C && p.Usage == 0x92 && p.Out == 64 && (Any(p, First) || Any(p, Second)); }
        /// One file for each model, or two keyboards would get the light of one another.
        internal static string NoteFor(Hid.Port p) { int i = p.Path.IndexOf("pid_", StringComparison.OrdinalIgnoreCase); string id = i < 0 || i + 8 > p.Path.Length ? "" : p.Path.Substring(i + 4, 4).ToLowerInvariant(); return id == "" || id == "5004" ? Note : Path.Combine(Path.GetDirectoryName(Note), "teclado-antes-" + id + ".txt"); }
        internal static byte[] Pack(byte command, byte[] data, int size, int at = 0) { byte[] b = new byte[64]; b[0] = 4; b[3] = command; b[4] = (byte)size; b[5] = (byte)at; b[6] = (byte)(at >> 8); if (data != null) Array.Copy(data, 0, b, 8, data.Length); int sum = 0; for (int i = 3; i < 64; i++) sum += b[i]; b[1] = (byte)sum; b[2] = (byte)(sum >> 8); return b; }
        static byte[] Ask(Logi.IWire w, byte command, byte[] data, int size, int at = 0)
        {
            try { for (int i = 0; i < 16 && w.Hear(0) != null; i++) { } w.Send(Pack(command, data, size, at)); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 700) { byte[] r = w.Hear(700 - (int)Math.Min(699, t.ElapsedMilliseconds)); if (r == null) return null; if (r.Length == 64 && r[0] == 4 && r[3] == command) return r; } } catch (IOException) { } catch (ObjectDisposedException) { } return null;
        }
        static bool Sane(byte[] v) { return v != null && v.Length == 8 && v[0] >= 1 && v[0] <= 0x14 && v[1] <= 4 && v[2] <= 5; }
        internal static bool Same(byte[] a, byte[] b) { if (a == null || b == null) return false; for (int i = 0; i < 8; i++) if (a[i] != b[i]) return false; return true; }
        static byte[] Read(Logi.IWire w, int at, int size) { byte[] r; if (Ask(w, 1, null, 0) == null) return null; try { r = Ask(w, 5, null, size, at); } finally { Ask(w, 2, null, 0); } if (r == null) return null; byte[] v = new byte[size]; Array.Copy(r, 8, v, 0, size); return v; }
        /// Read twice: a keyboard that does not say clearly how it shines now is left alone, since it could not be given back.
        internal static Sonix Open(Logi.IWire w, string name, string file, bool v2 = false)
        {
            int at = 0; if (v2) { byte[] group = Read(w, 0, 1); if (group == null || group[0] > 2) return null; at = 1 + 0x40 * group[0]; } byte[] a = Read(w, at, 8), b = Read(w, at, 8), before = null; if (!Sane(a) || !Same(a, b)) return null;
            try { if (File.Exists(file)) { string[] f = File.ReadAllText(file).Trim().Split('|'); byte[] kept = Convert.FromBase64String(f[0]); int where; if (Sane(kept) && (f.Length < 2 || int.TryParse(f[1], out where) && where == at)) before = kept; } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (FormatException) { } return new Sonix(w, name, file, before ?? a, at, v2);
        }
        bool Put(byte[] v) { byte[] now = Read(wire, at, 8); if (now == null) return false; if (Same(now, v)) return true; if (Ask(wire, 1, null, 0) == null) return false; try { Ask(wire, 6, v, 8, at); } finally { Ask(wire, 2, null, 0); } return Same(Read(wire, at, 8), v); }
        public bool Set(Rgb[] f) { Rgb c = f[f.Length / 2]; return Wear(new byte[] { 6, 4, 3, 0, 0, (byte)c.Byte(0), (byte)c.Byte(1), (byte)c.Byte(2) }); }
        internal bool Wear(byte[] v) { if (newer && v[4] != 0) { v = (byte[])v.Clone(); v[4] = 255; } try { if (!File.Exists(note)) Store.Put(note, System.Text.Encoding.ASCII.GetBytes(Convert.ToBase64String(was) + (newer ? "|" + at : "")), false); /* the original is on the disk before the keyboard changes */ } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } return Put(v); }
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
        readonly SafeFileHandle file; readonly int size, last; readonly byte range, control, many; readonly bool board; readonly double[] at; /* where each light is, 0 left to 1 right; null when it did not say */ Rgb[] sent; bool taken; internal bool Board { get { return board; } } public string Name { get; private set; } public double Gap { get; private set; } public bool Keeps { get { return false; } }
        Row(SafeFileHandle h, Hid.Port p, byte[] kinds, byte[] about) { file = h; size = p.Feature; range = kinds[4]; control = kinds[5]; many = kinds[3]; last = BitConverter.ToUInt16(about, 1) - 1; board = BitConverter.ToInt32(about, 15) == 1; Name = p.Name == "" || p.Name.Contains("VHF") ? Lang.T("aparelho com luz") : p.Name; Gap = Math.Max(.1, BitConverter.ToInt32(about, 19) / 1000000.0); if (board && many != 0 && kinds[1] != 0 && kinds[2] != 0 && size >= 51) at = Places(kinds[1], kinds[2], BitConverter.ToInt32(about, 3)); }
        /// Which report is which: attributes, question and answer about one light, several lights, a range of them and who is in charge. The count of lights is in two of them, so each one is told by what only it has. pairs: report << 16 | usage.
        internal static byte[] Sort(ICollection<int> pairs, IDictionary<int, int> slots)
        {
            byte[] k = new byte[6]; for (int r = 0; r < 256; r++) { int b = r << 16; bool id = pairs.Contains(b | 0x21), red = pairs.Contains(b | 0x51); if (pairs.Contains(b | 0x04)) k[0] = (byte)r; if (pairs.Contains(b | 0x23)) k[2] = (byte)r; else if (id && !red) k[1] = (byte)r; if (pairs.Contains(b | 0x61)) k[4] = (byte)r; else if (id && red && slots.ContainsKey(r) && slots[r] == 8) k[3] = (byte)r; if (pairs.Contains(b | 0x71)) k[5] = (byte)r; } return k;
        }
        /// Asked once: after each answer the thing itself goes to the next light.
        double[] Places(byte question, byte answer, int width)
        {
            if (width <= 0 || last < 1 || last > 511) return null; byte[] b = new byte[size]; b[0] = question; if (!Hid.HidD_SetFeature(file, b, b.Length)) return null; double[] l = new double[last + 1]; for (int i = 0; i <= last; i++) { b = new byte[size]; b[0] = answer; if (!Hid.HidD_GetFeature(file, b, b.Length) || BitConverter.ToUInt16(b, 1) != i) return null; l[i] = Rgb.Clamp(BitConverter.ToInt32(b, 3) / (double)width); } return l;
        }
        /// The colour at a place between the three zones, going around the circle of colours by the short way: a straight mix of two of them would pass through gray.
        internal static Rgb Between(Rgb[] f, double x)
        {
            double p = Rgb.Clamp(x) * (f.Length - 1); int i = Math.Min((int)p, Math.Max(0, f.Length - 2)); if (f.Length == 1) return f[0]; double t = p - i, h, s, v, k, r, w; f[i].ToHsv(out h, out s, out v); f[i + 1].ToHsv(out k, out r, out w); if (s < .05 || r < .05 || v < .02 || w < .02) return Rgb.Mix(f[i], f[i + 1], t); double d = k - h; d -= Math.Round(d); return Rgb.Hsv(h + d * t, s + (r - s) * t, v + (w - v) * t);
        }
        /// Up to eight lights at once: how many, whether it is the last part of this moment, their numbers and their colours.
        internal static byte[] Eight(int size, byte report, List<int> ids, Rgb[] c, bool end) { byte[] b = new byte[size]; b[0] = report; b[1] = (byte)ids.Count; b[2] = (byte)(end ? 1 : 0); for (int k = 0; k < ids.Count; k++) { int i = ids[k]; b[3 + k * 2] = (byte)i; b[4 + k * 2] = (byte)(i >> 8); b[19 + k * 4] = (byte)c[i].Byte(0); b[20 + k * 4] = (byte)c[i].Byte(1); b[21 + k * 4] = (byte)c[i].Byte(2); b[22 + k * 4] = 255; } return b; }
        internal static Row Open(Hid.Port p)
        {
            byte[] k = Sort(p.Pairs, p.Slots); if (p.Feature < 23 || k[0] == 0 || k[4] == 0 || k[5] == 0) return null; SafeFileHandle h = Hid.Open(p.Path, false); if (h == null) return null; byte[] b = new byte[p.Feature]; b[0] = k[0]; if (Hid.HidD_GetFeature(h, b, b.Length) && BitConverter.ToUInt16(b, 1) > 0) return new Row(h, p, k, b); h.Dispose(); return null;
        }
        /// One colour for all of its lights, as the standard writes it: flags, first, last, red, green, blue, strength.
        internal static byte[] Colour(int size, byte report, int last, Rgb c) { byte[] b = new byte[size]; b[0] = report; b[1] = 1; b[4] = (byte)last; b[5] = (byte)(last >> 8); b[6] = (byte)c.Byte(0); b[7] = (byte)c.Byte(1); b[8] = (byte)c.Byte(2); b[9] = 255; return b; }
        bool Own(bool it) { byte[] b = new byte[size]; b[0] = control; b[1] = (byte)(it ? 1 : 0); return Hid.HidD_SetFeature(file, b, b.Length); }
        public bool Set(Rgb[] f) { if (!taken) { sent = null; if (!(taken = Own(false))) return false; } if (at != null && Lamps.Far(new Rgb[] { f[0], f[0] }, new Rgb[] { f[f.Length / 2], f[f.Length - 1] }) > 0) return Spread(f); sent = null; byte[] b = Colour(size, range, last, f[board ? f.Length / 2 : f.Length - 1]); return Hid.HidD_SetFeature(file, b, b.Length); }
        /// Each light with the colour of its place, so that a wave goes on across the keyboard. Only the ones that changed are sent.
        bool Spread(Rgb[] f)
        {
            Rgb[] c = new Rgb[at.Length]; List<int> news = new List<int>(); for (int i = 0; i < c.Length; i++) { c[i] = Between(f, at[i]); if (sent == null || Lamps.Word(c[i]) != Lamps.Word(sent[i])) news.Add(i); }
            for (int i = 0; i < news.Count; i += 8) { byte[] b = Eight(size, many, news.GetRange(i, Math.Min(8, news.Count - i)), c, i + 8 >= news.Count); if (!Hid.HidD_SetFeature(file, b, b.Length)) { sent = null; return false; } } sent = c; return true;
        }
        public void Free() { if (taken) Own(true); taken = false; sent = null; }
        public void Close() { file.Dispose(); }
    }

    internal static class Hid
    {
        internal sealed class Port { public string Path, Name; public int Page, Usage, Out, Feature; public HashSet<int> Pairs = new HashSet<int>(); public Dictionary<int, int> Slots = new Dictionary<int, int>(); } // Pairs: report << 16 | value, for what can be read or set; Slots: how many lights fit in each report
        [DllImport("user32.dll")] static extern int GetRawInputDeviceList(IntPtr l, ref int n, int size);
        /// How many things there are. Asks nothing to any of them.
        internal static int Count() { int n = 0; return GetRawInputDeviceList(IntPtr.Zero, ref n, IntPtr.Size * 2) == 0 ? n : 0; }
        /// Whether Windows itself is putting colours in what follows its standard. Only read.
        internal static bool WindowsLights() { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Lighting")) return k != null && k.GetValue("AmbientLightingEnabled") is int && (int)k.GetValue("AmbientLightingEnabled") != 0; } catch (System.Security.SecurityException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (IOException) { return false; } }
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
                            Caps c; HidP_GetCaps(p, out c); if (c.Page != 0x59 && c.Page != 0xFF00 && c.Page != 0xFF43 && c.Page != 0xFF1C && c.Page != 0xFF60) continue; Port q = new Port { Path = path, Page = c.Page, Usage = c.Usage, Out = c.Out, Feature = c.Feature }; StringBuilder n = new StringBuilder(127); q.Name = HidD_GetProductString(h, n, 252) ? n.ToString().Trim() : "";
                            if (c.Page == 0x59 && c.FeatureValues > 0) { ushort many = c.FeatureValues; byte[] v = new byte[72 * many]; HidP_GetValueCaps(2, v, ref many, p); for (int k = 0; k < many; k++) { int use = BitConverter.ToUInt16(v, 72 * k + 56), rep = v[72 * k + 2], n_; q.Pairs.Add(rep << 16 | use); if (use == 0x21) { q.Slots.TryGetValue(rep, out n_); q.Slots[rep] = n_ + BitConverter.ToUInt16(v, 72 * k + 20); } } } l.Add(q);
                        }
                        finally { HidD_FreePreparsedData(p); }
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(s); } return l;
        }
        /// A port, opened once however many parts of the program use it. The last one to leave closes it; one that broke is never handed out again.
        internal sealed class Wire : Logi.IWire, Logi.IEar
        {
            sealed class Port_ { public FileStream S; public IAsyncResult Waiting; public byte[] Into; public int Users, Size; public volatile bool Dead; public BlockingCollection<byte[]> Heard; /* from the moment somebody listens, one thread does all of the reading */ public readonly List<Action<byte[]>> Ears = new List<Action<byte[]>>(); } readonly List<Action<byte[]>> mine = new List<Action<byte[]>>();
            public void Listen(Action<byte[]> heard) { lock (p) { Here(); lock (p.Ears) p.Ears.Add(heard); mine.Add(heard); if (p.Heard != null) return; p.Heard = new BlockingCollection<byte[]>(); Thread t = new Thread(Pump, 256 * 1024); t.IsBackground = true; t.Start(); } }
            void Pump()
            {
                Port_ q = p; while (!q.Dead) { byte[] r; try { if (q.Waiting == null) { q.Into = new byte[q.Size]; q.Waiting = q.S.BeginRead(q.Into, 0, q.Size, null, null); } int n = q.S.EndRead(q.Waiting); q.Waiting = null; r = new byte[n]; Array.Copy(q.Into, r, n); } catch (IOException) { q.Dead = true; return; } catch (ObjectDisposedException) { q.Dead = true; return; } catch (OperationCanceledException) { q.Dead = true; return; } catch (InvalidOperationException) { q.Dead = true; return; } Action<byte[]>[] l; lock (q.Ears) l = q.Ears.ToArray(); foreach (Action<byte[]> a in l) a(r); if (r.Length < 5 || r[2] != 0xFF && (r[3] & 15) == 0) continue; /* said by itself: no question waits for it */ byte[] past; while (q.Heard.Count >= 64) q.Heard.TryTake(out past); /* nobody asked for these */ q.Heard.Add(r); }
            }
            static readonly Dictionary<string, Port_> all = new Dictionary<string, Port_>(StringComparer.OrdinalIgnoreCase); readonly Port_ p; readonly string path; volatile bool closed; Wire(string at, Port_ port) { path = at; p = port; }
            internal object Gate { get { return p; } } internal bool Broken { get { return closed || p.Dead; } }
            internal static Wire Open(string path, int size = 20)
            {
                lock (all) { Port_ p; if (!all.TryGetValue(path, out p) || p.Dead) { SafeFileHandle h = Hid.Open(path, true); if (h == null) return null; p = new Port_(); p.Size = size; try { p.S = new FileStream(h, FileAccess.ReadWrite, size, true); } catch (IOException) { h.Dispose(); return null; } all[path] = p; } p.Users++; return new Wire(path, p); }
            }
            void Here() { if (closed || p.Dead) throw new ObjectDisposedException("Wire"); }
            public void Send(byte[] b) { Here(); try { p.S.Write(b, 0, b.Length); p.S.Flush(); } catch (IOException) { p.Dead = true; throw; } }
            /// A read that got nothing stays open and serves the next question, or it would swallow that answer.
            public byte[] Hear(int ms) { Here(); if (p.Heard != null) { byte[] said; return p.Heard.TryTake(out said, Math.Max(0, ms)) ? said : null; } try { if (p.Waiting == null) { p.Into = new byte[p.Size]; p.Waiting = p.S.BeginRead(p.Into, 0, p.Size, null, null); } if (!p.Waiting.AsyncWaitHandle.WaitOne(Math.Max(1, ms))) return null; IAsyncResult w = p.Waiting; p.Waiting = null; int n = p.S.EndRead(w); byte[] r = new byte[n]; Array.Copy(p.Into, r, n); return r; } catch (IOException) { p.Dead = true; throw; } }
            public void Close() { lock (p.Ears) foreach (Action<byte[]> a in mine) p.Ears.Remove(a); lock (all) { if (closed) return; closed = true; if (--p.Users > 0) return; Port_ now; if (all.TryGetValue(path, out now) && now == p) all.Remove(path); } lock (p) try { p.S.Dispose(); } catch (IOException) { } }
        }
    }
}
