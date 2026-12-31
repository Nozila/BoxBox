using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What the person chose for the mouse, for when no program has choices of its own. On: Box Box is in charge of it; the rest only counts while it is.
    public sealed class MouseSetup : MouseSheet
    {
        public bool On { get; set; } public bool Low { get; set; } /* say when the battery is low */ public int LowAt { get; set; } /* percent */ public bool Full { get; set; } // say when it is charged
        public MouseSetup() { Low = true; LowAt = 15; }
        public override void Repair() { base.Repair(); Name = App = ""; if (LowAt < 5 || LowAt > 50) LowAt = 15; }
        internal bool Same(MouseSetup o) { return o != null && Written == o.Written; }
        internal MouseSetup Copy() { return Store.Js().Deserialize<MouseSetup>(Written); }
    }

    /// Another thing of the same maker that answered: what it is and what it said about itself.
    public sealed class Gear { public string Name { get; set; } public int Kind { get; set; } /* as the thing says: 0 keyboard, 3 mouse, 8 headset... -1 did not say */ public int Percent { get; set; } public int Power { get; set; } public string[] Lights { get; set; } public Gear() { Kind = Percent = -1; Lights = new string[0]; } }

    /// One reading of the mouse, as the window shows it. Negative numbers mean "it did not say".
    public sealed class MouseState
    {
        public string Where { get; set; }        // "" not looked yet, "none", "hub", "asleep" or "here"
        public string Name { get; set; } public int Millivolts { get; set; } public int Percent { get; set; } public bool Exact { get; set; } /* the mouse itself said the percentage */ public int Power { get; set; } // Power: 0 on battery, 1 charging, 2 full, 3 plugged in and not charging
        public int Dpi { get; set; } public int Low { get; set; } public int High { get; set; } public int Step { get; set; } public int[] Fixed { get; set; } // a range with a step, or only these values
        public int Rate { get; set; } public int[] Rates { get; set; } public int Mode { get; set; } /* 1 the memory of the mouse is in charge, 2 the computer is, -1 it has no such memory */ public int[] Buttons { get; set; }
        public bool Held { get; set; } public string Trouble { get; set; } // Held: Box Box is in charge right now
        public int[] Ids { get; set; } /* the buttons that can get another work, by number or, from 0x50 up, by the name the maker gave them */ public int[] Down { get; set; } /* the ones that are pressed now */ public string Sheet { get; set; } /* the program whose choices are in force, "" for the common ones */ public int Goal { get; set; } /* the resolution of the list in use */ public string[] Lights { get; set; } public bool Memory { get; set; } /* it has one that is understood */ public bool Kept { get; set; } /* there is a copy to give back */ public string Said { get; set; } /* how the last thing asked about the memory ended */ public Gear[] Others { get; set; } public double Hours { get; set; } /* of use left, by how fast it really went down; -1 while that is not known */ public int LowAt { get; set; }
        public MouseState() { Where = ""; Millivolts = Percent = Dpi = Rate = Mode = -1; Fixed = Rates = Buttons = Ids = Down = new int[0]; Lights = new string[0]; Others = new Gear[0]; Sheet = ""; LowAt = 15; Hours = -1; }
        public MouseState Copy() { return (MouseState)MemberwiseClone(); }
        [ScriptIgnore] public bool Weak { get { return Percent >= 0 && Percent <= LowAt && Power == 0; } }
    }

    /// A mouse of Logitech, spoken to in the same way as its lights (HID++ 2.0). The facts of the protocol come from the Linux kernel
    /// (hid-logitech-hidpp), Solaar, libratbag and cvuchener/hidpp. What it can do is asked to the mouse itself, never looked up by model.
    /// Everything written here lives in the memory that the mouse loses with the power; its own profiles are only touched by Onboard, when asked.
    internal sealed class MouseWire
    {
        /// How it was before Box Box took charge. It outlives the connection: a mouse that slept may come back still changed.
        internal sealed class Before { public int Mode = -1, Dpi, Rate; public byte[] Map; }
        readonly Logi.IWire wire; readonly byte who, volts, level, old, dpi, rate, memory, map, keys, woke; readonly bool wide, fast; /* the newer kinds of resolution and rate */ readonly int buttons; readonly int[] ids = new int[0]; public readonly string Name; public readonly string[] Lights; int low, high, step; int[] exact = new int[0], rates = new int[0]; public Before Was; public string Trouble; bool refused, spying, hearing, tall, lifts; readonly HashSet<int> away = new HashSet<int>(), down = new HashSet<int>(); internal bool Layer; /* the button of the second layer is held */ internal int Goal; /* the resolution wanted now, 0 = the one of the choices */ internal Action<int, bool> Pressed = delegate { }; internal Action Woke = delegate { };
        MouseWire(Logi.IWire w, byte id)
        {
            wire = w; who = id; dpi = Logi.Index(w, id, 0x2201); if (dpi == 0) { dpi = Logi.Index(w, id, 0x2202); wide = true; } if (dpi == 0) return; Name = Logi.Called(w, id) ?? "Logitech"; volts = Logi.Index(w, id, 0x1001); level = Logi.Index(w, id, 0x1004); old = Logi.Index(w, id, 0x1000); rate = Logi.Index(w, id, 0x8060); if (rate == 0) { rate = Logi.Index(w, id, 0x8061); fast = true; } memory = Logi.Index(w, id, 0x8100); map = Logi.Index(w, id, 0x8110); woke = Logi.Index(w, id, 0x1D4B);
            byte[] n = map == 0 ? null : Ask(map, 0); buttons = n == null ? 0 : Math.Min(16, (int)n[0]); if (buttons > 0) { ids = new int[buttons]; for (int i = 0; i < buttons; i++) ids[i] = i + 1; } else if ((keys = Logi.Index(w, id, 0x1B04)) != 0) ids = Named(); Lights = Logi.Kinds(w, id);
        }
        /// Mice for work name their buttons instead of counting them. Only the ones of the mouse that let the program take over: neither of the two clicks does.
        int[] Named() { List<int> l = new List<int>(); byte[] n = Ask(keys, 0); for (int i = 0; n != null && i < Math.Min(n[0], (byte)32); i++) { byte[] p = Ask(keys, 1, (byte)i); if (p != null && (p[4] & 0x21) == 0x21 && (p[4] & 0x80) == 0) l.Add(p[0] << 8 | p[1]); } return l.ToArray(); }
        byte[] Ask(byte feature, int fn, params byte[] a) { return feature == 0 ? null : Logi.Ask(wire, who, feature, fn, a); }
        /// The first mouse behind a port: a receiver answers for up to six things, a cable for one.
        internal static MouseWire Find(Logi.IWire w)
        {
            foreach (byte id in new byte[] { 1, 2, 3, 4, 5, 6, 0xFF }) { if (Logi.Ask(w, id, 0, 1, 0, 0, 0x5A) == null) continue; MouseWire m = new MouseWire(w, id); if (m.dpi != 0 && m.Limits()) return m; } return null;
        }

        // ---- what the numbers mean
        /// Percentage by the voltage of a lithium cell at rest: the points at every ten of the curve that the Linux kernel uses for these
        /// mice (hidpp20_map_battery_capacity), with a straight line between them. An estimate: load, cold and age move the voltage.
        static readonly int[][] curve = { new int[] { 4186, 100 }, new int[] { 4067, 90 }, new int[] { 3989, 80 }, new int[] { 3922, 70 }, new int[] { 3859, 60 }, new int[] { 3811, 50 }, new int[] { 3778, 40 }, new int[] { 3751, 30 }, new int[] { 3717, 20 }, new int[] { 3671, 10 }, new int[] { 3537, 1 } };
        internal static int Percent(int mv)
        {
            if (mv < 2500 || mv > 5000) return -1; if (mv >= curve[0][0]) return 100; for (int i = 1; i < curve.Length; i++) if (mv >= curve[i][0]) return (int)Math.Round(curve[i][1] + (double)(curve[i - 1][1] - curve[i][1]) * (mv - curve[i][0]) / (curve[i - 1][0] - curve[i][0])); return 0;
        }
        /// The list of resolutions: values one after the other, where one above 0xE000 is not a value but the step between its neighbours.
        internal static bool Values(byte[] p, out int low, out int high, out int step, out int[] exact)
        {
            List<int> l = new List<int>(); step = 0; for (int i = 1; i + 1 < p.Length; i += 2) { int v = p[i] << 8 | p[i + 1]; if (v == 0) break; if (v > 0xE000) step = Math.Max(step, v - 0xE000); /* a newer mouse has finer steps near the bottom: the widest one is good everywhere */ else l.Add(v); } l.Sort(); low = l.Count == 0 ? 0 : l[0]; high = l.Count == 0 ? 0 : l[l.Count - 1]; exact = step > 0 ? new int[0] : l.ToArray(); return l.Count > 0;
        }
        /// The closest resolution that this mouse has.
        internal static int Near(int want, int low, int high, int step, int[] exact)
        {
            if (exact != null && exact.Length > 0) { int best = exact[0]; foreach (int v in exact) if (Math.Abs(v - want) < Math.Abs(best - want)) best = v; return best; } want = Math.Max(low, Math.Min(high, want)); return step <= 0 ? want : Math.Min(high, low + (int)Math.Round((want - low) / (double)step) * step);
        }
        /// The rates of the newer kind, by their place: 8, 4, 2 and 1 ms, and then 2000, 4000 and 8000 times a second.
        static readonly int[] quick = { 8, 4, 2, 1, 2000, 4000, 8000 }; internal static int[] Quick(int bits) { List<int> l = new List<int>(); for (int i = quick.Length - 1; i >= 0; i--) if ((bits >> i & 1) == 1) l.Add(quick[i]); return l.ToArray(); }
        internal static int Hertz(int rate) { return rate <= 0 ? 0 : rate <= 8 ? 1000 / rate : rate; }
        /// Bit 0 is 1 ms, bit 7 is 8 ms.
        internal static int[] Every(byte bits) { List<int> l = new List<int>(); for (int i = 0; i < 8; i++) if ((bits >> i & 1) == 1) l.Add(i + 1); return l.ToArray(); }
        /// A choice of buttons that leaves nobody without the two clicks.
        internal static bool Safe(List<int> l) { return l != null && l.Count >= 2 && l.Count <= 16 && l.Contains(1) && l.Contains(2) && l.TrueForAll(delegate(int v) { return v >= 0 && v <= 16; }); }
        internal static bool Alike(List<int> a, List<int> b) { if (a == null || b == null) return a == b; if (a.Count != b.Count) return false; for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false; return true; }

        // ---- reading
        bool Limits()
        {
            if (!wide) { byte[] p = Ask(dpi, 1, 0); if (p == null || !Values(p, out low, out high, out step, out exact)) return false; }
            else { byte[] p = Ask(dpi, 1, 0); if (p == null) return false; tall = (p[2] & 1) != 0; lifts = (p[2] & 2) != 0; List<byte> all = new List<byte> { 0 }; for (byte i = 0; i < 16; i++) { p = Ask(dpi, 2, 0, 0, i); if (p == null) return false; bool end = false; for (int k = 3; k + 1 < 16 && !end; k += 2) { all.Add(p[k]); all.Add(p[k + 1]); end = p[k] == 0 && p[k + 1] == 0; } if (p[15] != 0) all.Add(p[15]); if (end) break; } if (!Values(all.ToArray(), out low, out high, out step, out exact)) return false; }
            if (fast) { byte[] p = Ask(rate, 1); if (p != null) rates = Quick(p[0] << 8 | p[1]); } else { byte[] p = Ask(rate, 0); if (p != null) rates = Every(p[0]); } return true;
        }
        int Dpi { get { byte[] p = Ask(dpi, wide ? 5 : 2, 0); if (p == null) return -1; int v = p[1] << 8 | p[2]; return v == 0 ? p[3] << 8 | p[4] : v; } }
        int Rate { get { byte[] p = Ask(rate, fast ? 2 : 1); return p == null ? -1 : !fast ? p[0] : p[0] < quick.Length ? quick[p[0]] : -1; } }
        int Mode { get { byte[] p = Ask(memory, 2); return p == null ? -1 : p[0]; } }
        byte[] Map { get { byte[] p = buttons == 0 ? null : Ask(map, 3); if (p == null) return null; byte[] m = new byte[buttons]; Array.Copy(p, m, buttons); return m; } }
        /// Everything at once, or null when the mouse does not answer: asleep, switched off or far away.
        internal MouseState Read()
        {
            MouseState s = new MouseState(); s.Dpi = Dpi; if (s.Dpi < 0) return null; s.Where = "here"; s.Name = Name; s.Low = low; s.High = high; s.Step = step; s.Fixed = exact; s.Rates = rates; s.Rate = Rate; s.Mode = Mode; byte[] m = Map; if (m != null) s.Buttons = Array.ConvertAll<byte, int>(m, delegate(byte b) { return b; }); s.Held = Was != null; s.Trouble = Trouble; s.Ids = ids; s.Down = Down; s.Lights = Lights; Battery(s); return s;
        }
        void Battery(MouseState s) { Charge(wire, who, level, volts, old, s); }
        static void Charge(Logi.IWire w, byte who, byte level, byte volts, byte old, MouseState s)
        {
            byte[] p; if (level != 0 && (p = Logi.Ask(w, who, level, 1)) != null) { s.Percent = p[0] > 0 && p[0] <= 100 ? p[0] : -1; s.Exact = true; s.Power = p[2] == 0 ? 0 : p[2] == 3 ? 2 : p[2] < 3 ? 1 : 3; }
            else if (volts != 0 && (p = Logi.Ask(w, who, volts, 0)) != null) { s.Millivolts = p[0] << 8 | p[1]; bool cable = (p[2] & 0x80) != 0; int how = p[2] & 7; s.Power = !cable ? 0 : how == 0 ? 1 : how == 1 ? 2 : 3; s.Percent = cable ? s.Power == 2 ? 100 : -1 : Percent(s.Millivolts); } // the cable pushes the voltage up, so it says nothing about the charge
            else if (old != 0 && (p = Logi.Ask(w, who, old, 0)) != null) { s.Percent = p[0] > 0 && p[0] <= 100 ? p[0] : -1; s.Exact = true; s.Power = p[2] == 0 ? 0 : p[2] == 3 ? 2 : p[2] == 1 || p[2] == 2 || p[2] == 4 ? 1 : 3; }
        }

        /// Another thing behind the same port: its name, what it is, its battery and what its lights can do.
        internal static Gear Look(Logi.IWire w, byte id)
        {
            string name = Logi.Called(w, id); if (name == null) return null; Gear g = new Gear(); g.Name = name; byte f = Logi.Index(w, id, 5); byte[] p = f == 0 ? null : Logi.Ask(w, id, f, 2); if (p != null) g.Kind = p[0]; MouseState s = new MouseState(); Charge(w, id, Logi.Index(w, id, 0x1004), Logi.Index(w, id, 0x1001), Logi.Index(w, id, 0x1000), s); g.Percent = s.Percent; g.Power = s.Power; g.Lights = Logi.Kinds(w, id); return g;
        }
        internal byte Who { get { return who; } } internal Logi.IWire Line { get { return wire; } }

        // ---- the buttons, as they go down and up
        internal int[] Down { get { lock (down) { int[] l = new int[down.Count]; down.CopyTo(l); return l; } } }
        void Now(List<int> l) { List<KeyValuePair<int, bool>> news = new List<KeyValuePair<int, bool>>(); lock (down) { foreach (int k in new List<int>(down)) if (!l.Contains(k)) { down.Remove(k); news.Add(new KeyValuePair<int, bool>(k, false)); } foreach (int k in l) if (down.Add(k)) news.Add(new KeyValuePair<int, bool>(k, true)); } foreach (KeyValuePair<int, bool> n in news) Pressed(n.Key, n.Value); }
        /// Runs on the thread that reads the port: nothing can be asked from here.
        void Heard(byte[] r)
        {
            if (r.Length < 7 || r[1] != who || r[2] == 0xFF || r[2] == 0 || r[3] != 0) return; if (r[2] == woke) { Woke(); return; } List<int> l = new List<int>(); if (map != 0 && r[2] == map) { int bits = r[4] << 8 | r[5]; for (int i = 0; i < 16; i++) if ((bits >> i & 1) != 0) l.Add(i + 1); } else if (keys != 0 && r[2] == keys) { for (int i = 4; i + 1 < Math.Min(12, r.Length); i += 2) { int k = r[i] << 8 | r[i + 1]; if (k != 0) l.Add(k); } } else return; Now(l);
        }
        /// Asks the mouse to tell each press. It forgets this when it sleeps, so it is said again each time.
        bool Hear(MouseSheet want, bool all)
        {
            Logi.IEar ear = wire as Logi.IEar; if (ear != null && !hearing && (woke != 0 || all || want.Duties.Count > 0)) { ear.Listen(Heard); hearing = true; } if (ear == null || ids.Length == 0) return want.Duties.Count == 0; bool ok = true;
            if (buttons > 0) { bool need = all || want.Duties.Count > 0; if (need) { ok = Ask(map, 1) != null; spying = true; } else if (spying) { Ask(map, 2); spying = false; Now(new List<int>()); } return ok; }
            foreach (int k in ids) { bool need = want.For(k, Layer) != null; if (!need && !away.Contains(k)) continue; byte[] p = Ask(keys, 2, (byte)(k >> 8), (byte)k); if (p == null) { ok = false; continue; } if (((p[2] & 1) != 0) != need) ok &= Ask(keys, 3, (byte)(k >> 8), (byte)k, (byte)(need ? 3 : 2), 0, 0) != null; if (need) away.Add(k); else { away.Remove(k); List<int> still = new List<int>(Down); if (still.Remove(k)) Now(still); /* it will not tell when this one goes up any more */ } } return ok;
        }

        // ---- changing, always in the memory that is lost
        bool SetDpi(int v)
        {
            if (!wide) return Ask(dpi, 3, 0, (byte)(v >> 8), (byte)v) != null && Dpi == v; byte[] p = Ask(dpi, 5, 0); if (p == null) return false; return Ask(dpi, 6, 0, (byte)(v >> 8), (byte)v, tall ? (byte)(v >> 8) : (byte)0, tall ? (byte)v : (byte)0, lifts ? p[9] : (byte)0) != null && Dpi == v;
        }
        /// Right now, for who pressed a button of the mouse. Answers the resolution that is in force, 0 when it did not work.
        internal int Turn(int want) { if (Was == null) return 0; int v = Near(want, low, high, step, exact); return SetDpi(v) ? v : 0; }
        bool SetRate(int v) { return fast ? Ask(rate, 3, (byte)Array.IndexOf(quick, v)) != null && Rate == v : Ask(rate, 2, (byte)v) != null && Rate == v; }
        bool SetMap(byte[] m) { if (Ask(map, 4, m) == null) return false; byte[] now = Map; if (now == null) return false; for (int i = 0; i < m.Length; i++) if (now[i] != m[i]) return false; return true; }
        /// Puts the choices in force and checks each one by reading it back. False when the mouse did not answer; a refusal goes to Trouble.
        internal bool Take(MouseSheet want, bool hear = false)
        {
            if (refused) return true; int mode = -1, now = Dpi; if (now < 0 || memory != 0 && (mode = Mode) < 0) return false;
            if (Was == null || memory != 0 && mode != 2)
            {
                // Already obeying a computer when Box Box arrives: left like this by a program that closed badly. It goes back to its own memory in the end.
                bool left = memory != 0 && mode == 2; Before b = new Before(); b.Mode = memory == 0 ? -1 : 1; b.Dpi = left ? 0 : now; b.Rate = left ? 0 : Math.Max(0, Rate); b.Map = left ? null : Map; Was = b;
                if (memory != 0 && !left && (Ask(memory, 1, 2) == null || Mode != 2)) { Ask(memory, 1, 1); Was = null; refused = true; /* not asked again until the person turns it off and on */ Trouble = Lang.T("O mouse não aceitou passar o comando ao computador. Nada foi mudado."); return true; }
            }
            List<string> no = new List<string>(); int asked = Goal > 0 ? Goal : want.Dpi, d = asked > 0 ? Near(asked, low, high, step, exact) : Was.Dpi, r = want.Rate > 0 && Array.IndexOf(rates, want.Rate) >= 0 ? want.Rate : Was.Rate; // what was not chosen stays as it felt before
            if (d > 0 && Dpi != d && !SetDpi(d)) no.Add(Lang.T("a sensibilidade")); if (r > 0 && rates.Length > 0 && Rate != r && !SetRate(r)) no.Add(Lang.T("a taxa de resposta"));
            if (buttons > 0) { byte[] m = Wanted(want), at = Map; if (at != null && !Equal(at, m) && !SetMap(m)) no.Add(Lang.T("os botões")); } if (!Hear(want, hear)) no.Add(Lang.T("o trabalho dos botões"));
            Trouble = no.Count == 0 ? null : Lang.T("O mouse não aceitou mudar ") + string.Join(Lang.T(" e "), no.ToArray()) + "."; return true;
        }
        /// The buttons change work the moment the one of the second layer goes down or up: the ones that have a second work stop doing their own.
        internal bool Shift(MouseSheet s, bool on) { if (Was == null) return false; Layer = on; if (buttons == 0) return Hear(s, false); byte[] m = Wanted(s), at = Map; return at != null && (Equal(at, m) || SetMap(m)); }
        byte[] Wanted(MouseSheet s) { byte[] m = First_(s); if (Layer) for (int i = 0; i < m.Length; i++) if (s.Second.ContainsKey((i + 1).ToString()) && m[i] != 1 && m[i] != 2) m[i] = 0; return m; }
        byte[] First_(MouseSheet s) { bool own = s.Duties.Count > 0 || Safe(s.Buttons); List<int> l = own ? s.Plain(buttons) : null; if (own && s.Buttons == null && Was.Map != null) for (int k = 0; k < buttons; k++) if (l[k] != 0) l[k] = Was.Map[k]; byte[] m = new byte[buttons]; for (int i = 0; i < buttons; i++) m[i] = Safe(l) && i < l.Count ? (byte)l[i] : Was.Map != null ? Was.Map[i] : (byte)(i + 1); return List_(m) ? m : Was.Map ?? Plain(); }
        byte[] Plain() { byte[] m = new byte[buttons]; for (int i = 0; i < buttons; i++) m[i] = (byte)(i + 1); return m; }
        static bool List_(byte[] m) { return Array.IndexOf(m, (byte)1) >= 0 && Array.IndexOf(m, (byte)2) >= 0; }
        static bool Equal(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// Gives everything back. The mode goes last: from there on the profile saved in the mouse is in charge again. False when it did not answer.
        internal bool Free()
        {
            Layer = false; Before b = Was; if (b == null) { refused = false; Trouble = null; return true; } int now = Dpi; if (now < 0) return false; Hear(new MouseSheet(), false); if (buttons > 0) { byte[] back = b.Map ?? Plain(), at = Map; if (at != null && !Equal(at, back)) SetMap(back); } if (b.Rate > 0 && Rate != b.Rate) SetRate(b.Rate); if (b.Dpi > 0 && now != b.Dpi) SetDpi(b.Dpi); if (b.Mode == 1 && Mode == 2 && Ask(memory, 1, 1) == null) return false; Was = null; Trouble = null; return true;
        }
        // ---- the memory of its own, which is only touched when the person asks
        internal Onboard Own { get { return memory == 0 ? null : Onboard.Open(delegate(int fn, byte[] a) { return Ask(memory, fn, a); }); } }
        internal bool Gone { get { Hid.Wire w = wire as Hid.Wire; return w != null && w.Broken; } } // the receiver was pulled out, which is not the same as a mouse that sleeps
        internal void Close() { wire.Close(); }
    }

    /// Follows the mouse on a thread of its own: reads the battery now and then, keeps the choices in force and gives everything back in the end.
    /// It asks nothing when nobody is at the computer, so that a wireless mouse can sleep, and leaves the mouse alone while G HUB is open.
    internal sealed class Mice : IDisposable
    {
        readonly object gate = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); readonly ManualResetEvent calm = new ManualResetEvent(true); readonly Thread thread; readonly MiceBoard board; MouseSetup want = new MouseSetup { Low = false }; readonly object hand = new object(); /* the mouse is spoken to from two threads: this one and the one of the buttons */ readonly Doer doer = new Doer(); DeskBook book = new DeskBook(); volatile MouseSheet sheet = new MouseSheet(); int spot; bool aim, layer, moved; /* moved: a button changed the resolution since the pointer came to this screen */ string where = ""; string about; readonly Ebb drain = new Ebb(); volatile bool stale; Gear[] others = new Gear[0]; Onboard inner; volatile bool stopping, resting; MouseWire mouse; MouseWire.Before kept; string keptName; int said; bool filled; volatile MouseState last = new MouseState();
        public Func<double> Idle = delegate { return Sensors.IdleSeconds(); }; public Func<bool> Hub = delegate { return HubOpen(); }; public Func<MouseWire> Find; public Action<MouseState> Weak = delegate { }, Ready = delegate { }; public Func<string> Under = delegate { return Nearby.Under(); }; /* the screen where the pointer is */ public Func<string> Front = delegate { return ""; }; /* file name of the program in front */ public Func<DeskBook> Book = delegate { return null; }; /* null while it did not change */ public Action<MouseLight, string> Shine = delegate { }; public Action<string> Tell_ = delegate { }; public string Folder; public int Often = 2000, Holding = 15000, Seldom = 300000; bool ports, shut; /* there is a receiver, and Windows did not let any of them be opened */
        public Mice(MiceBoard b) { board = b; Find = delegate { return Look(); }; doer.For = delegate(int k) { return want.On ? sheet.For(k, layer) : null; }; doer.Macro = delegate(string n) { DeskBook k = book; return k.Macro(n); }; doer.Tell = delegate(string t) { Tell_(t); }; doer.Step = Step; doer.Aim = delegate(bool on) { aim = on; Turn(false); }; doer.Layer = delegate(bool on) { layer = on; lock (hand) { MouseWire m = mouse; if (m != null && !m.Shift(sheet, on)) stale = true; } if (stale) wake.Set(); }; thread = new Thread(Run, 256 * 1024); thread.IsBackground = true; thread.Start(); }
        public MouseState Last { get { return last; } } internal Doer Doer { get { return doer; } } public Func<Duty, string> Refuse { set { doer.Refuse = value; } }
        /// The resolution that should be in force: the one of the aim while its button is held, the chosen one of the list, or none.
        int Goal() { MouseSheet s = sheet; int v; if (aim && s.Aim > 0) return s.Aim; if (!moved && s.Screens.TryGetValue(where, out v)) return v; return s.Levels.Count > 0 ? s.Levels[Math.Max(0, Math.Min(s.Levels.Count - 1, spot))] : 0; }
        void Step(int way) { int n = sheet.Levels.Count; if (n == 0) return; spot = way == 0 ? (spot + 1) % n : Math.Max(0, Math.Min(n - 1, spot + way)); moved = true; Turn(true); }
        /// From the thread of the buttons: without waiting for the next look at the mouse.
        void Turn(bool say) { int goal = Goal(); if (goal == 0) goal = sheet.Dpi; lock (hand) { MouseWire m = mouse; if (m == null) return; m.Goal = goal; if (goal > 0) goal = m.Turn(goal); else { stale = true; wake.Set(); return; } } if (say && goal > 0) Tell_(goal.ToString("#,0", Lang.Culture) + " DPI"); MouseState s = last.Copy(); if (goal > 0) s.Dpi = goal; s.Goal = spot; Tell(s); }
        /// Whose choices count now. True when they changed.
        bool Choose(MouseSetup w)
        {
            DeskBook fresh = Book(); if (fresh != null) { book = fresh; about = null; } string app = w.On && book.Sheets.Count > 0 ? (Front() ?? "").ToLowerInvariant() : ""; MouseSheet s = book.Of(app); if (s == null) { s = w; app = ""; } string key = app + "|" + s.Written; if (key == about) return false; about = key; sheet = s; spot = s.Start; aim = moved = false; doer.Loose(); return true;
        }
        void Shine_(MouseSetup w, bool here) { MouseWire m = mouse; Shine(w.On && here && m != null && m.Lights.Length > 0 ? sheet.Light : null, m == null ? null : m.Name); }
        string Note { get { MouseWire m = mouse; return Folder == null || m == null ? null : Path.Combine(Folder, "mouse-antes-" + (Library.Slug(m.Name) ?? "logitech") + ".txt"); } }
        /// What the person asked about the memory of the mouse. The mouse goes back to its own profile while it is written.
        void Order(string what)
        {
            string file = Note; MouseWire m = mouse; if (m == null || file == null || inner == null) { note = Lang.T("O mouse não está respondendo. Mexa nele e tente de novo."); return; } if (!m.Free()) { note = Lang.T("O mouse não está respondendo. Mexa nele e tente de novo."); return; }
            string weak = Weary(what, last); if (weak != null) { note = weak; return; }
            if (what == "undo") { note = inner.Give(file) ? Lang.T("O mouse voltou a ter o que tinha antes.") : Lang.T("O mouse não aceitou tudo de volta. A cópia continua guardada. Tente de novo."); return; } List<string> left = new List<string>(); string no = inner.Save(want, delegate(string n) { return book.Agreed == null ? null : book.Macro(n); }, file, left); note = no ?? Lang.T("Gravado no mouse e conferido.") + (left.Count == 0 ? "" : Lang.T(" Só com o Box Box aberto: ") + string.Join(", ", left.ToArray()) + ".");
        }
        /// A memory is not written by a mouse that may switch off halfway.
        internal static string Weary(string what, MouseState s) { return !Faint(s) ? null : what == "save" ? Lang.T("A bateria do mouse está no fim, e ele desligar no meio estragaria a memória. Ligue o cabo e grave de novo.") : what == "undo" ? Lang.T("A bateria do mouse está no fim, e ele desligar no meio estragaria a memória. Ligue o cabo e volte ao original de novo. A cópia continua guardada.") : null; }
        internal static bool Faint(MouseState s) { return s.Power == 0 && s.Percent >= 0 && s.Percent < 10; }
        string note;
        /// The battery for the warnings of a game: only when it is low, on battery and was read from a mouse that answered; -1 otherwise.
        public int Left { get { MouseState s = last; bool on; lock (gate) on = want.Low; return on && s.Weak && s.Where != "none" && s.Where != "hub" ? s.Percent : -1; } }
        public void Apply(MouseSetup s) { lock (gate) { resting = false; if (s.Same(want)) return; MouseSetup c = s.Copy(); c.Repair(); want = c; } wake.Set(); }
        /// Windows is closing: gives the mouse back now, and waits a little for it.
        public void Rest() { calm.Reset(); resting = true; wake.Set(); calm.WaitOne(1500); }
        internal static bool HubOpen() { bool any = false; foreach (string n in new string[] { "lghub_agent", "lghub" }) foreach (Process p in Process.GetProcessesByName(n)) { any = true; p.Dispose(); } return any; }
        MouseWire Look()
        {
            ports = shut = false; bool some = false; foreach (Hid.Port p in Hid.Ports())
            {
                if (stopping || !Logi.Speaks(p)) continue; ports = true; Hid.Wire w = Hid.Wire.Open(p.Path); shut = w == null && !some; if (w == null) continue; some = true; MouseWire m = MouseWire.Find(w); if (m != null) return m; w.Close();
            }
            return null;
        }
        /// The other things of the maker that are on, for the page that shows them. Asked seldom: each silent place costs almost half a second.
        Gear[] Around()
        {
            List<Gear> l = new List<Gear>(); MouseWire m = mouse; foreach (Hid.Port p in Hid.Ports())
            {
                if (stopping || !Logi.Speaks(p)) continue; Hid.Wire w = Hid.Wire.Open(p.Path); if (w == null) continue; try { bool some = false; foreach (byte id in new byte[] { 1, 2, 3, 4, 5, 6, 0xFF }) { if (id == 0xFF && some || Logi.Ask(w, id, 0, 1, 0, 0, 0x5A) == null) continue; some = true; Hid.Wire mine = m == null ? null : m.Line as Hid.Wire; if (mine != null && mine.Gate == w.Gate && m.Who == id) continue; Gear g = MouseWire.Look(w, id); if (g != null) l.Add(g); } } finally { w.Close(); }
            }
            return l.ToArray();
        }
        public Func<Gear[]> Others;
        void Drop(bool give) { doer.Loose(); Shine(null, null); inner = null; if (mouse == null) return; if (give && !mouse.Free()) { kept = mouse.Was; keptName = mouse.Name; } else kept = null; mouse.Close(); mouse = null; }
        void Tell(MouseState s) { last = s; if (board != null) board.Say(s); }
        void Run()
        {
            Stopwatch clock = Stopwatch.StartNew(); double search = 0; int bad = 0; double due = 0, round = 0; bool rang = true; WaitHandle[] bells = board == null ? new WaitHandle[] { wake } : new WaitHandle[] { wake, board.Asked };
            while (!stopping) try
            {
                MouseSetup w; lock (gate) w = want; bool open = board != null && board.Open; if (resting) { Drop(true); search = 0; calm.Set(); wake.WaitOne(); continue; }
                if (!w.On && !w.Low && !open && kept == null && (mouse == null || mouse.Free())) { Drop(true); Tell(new MouseState()); search = 0; WaitHandle.WaitAny(bells); continue; }
                if (Choose(w)) rang = true; if (stale) { stale = false; rang = true; } int next = open ? Often : w.On ? Holding : Seldom; if (!open && Idle() > 60) { Shine_(w, true); WaitHandle.WaitAny(bells, w.On ? 1000 : 10000); continue; } // with a choice in force, whoever comes back finds it at once
                if (Hub()) { doer.Loose(); Shine(null, null); inner = null; if (mouse != null) { mouse.Close(); mouse = null; kept = null; } /* G HUB puts its own choices in: giving back would fight with it */ Tell(new MouseState { Where = "hub" }); search = 0; WaitHandle.WaitAny(bells, Math.Min(next, 15000)); continue; }
                bool many = w.On && sheet.Screens.Count > 0; if (many) { string there = Under() ?? ""; if (there != where) { where = there; moved = false; if (mouse != null) Turn(false); } } else where = "";
                double now = clock.Elapsed.TotalMilliseconds; if (mouse == null && now >= search)
                {
                    ports = shut = false; mouse = Find(); bad = 0; rang = true; search = clock.Elapsed.TotalMilliseconds + (open ? 3000 : 30000); if (mouse != null) { mouse.Pressed = delegate(int k, bool d) { doer.Press(k, d); if (board != null && board.Open) { MouseState q = last.Copy(); MouseWire m = mouse; q.Down = m == null ? new int[0] : m.Down; Tell(q); } }; mouse.Woke = delegate { stale = true; wake.Set(); }; inner = mouse.Own; } if (mouse != null && kept != null && keptName == mouse.Name) mouse.Was = kept; kept = mouse == null ? kept : null;
                    if (mouse == null) { MouseState s = last.Where == "here" || last.Where == "asleep" ? last.Copy() : new MouseState(); s.Where = ports ? shut ? "shut" : "asleep" : "none"; if (!ports) s = new MouseState { Where = "none" }; s.Held = false; Tell(s); }
                }
                string order = board == null ? null : board.Taken(); if (order != null && order != "" && mouse != null) { lock (hand) Order(order); rang = true; }
                if (open && mouse != null && now >= round) { round = now + 60000; if (Others != null) others = Others(); else others = Around(); }
                if (mouse != null && (rang || now >= due))
                {
                    rang = false; bool ok; MouseState s; lock (hand) { mouse.Goal = Goal(); ok = w.On ? mouse.Take(sheet, open) : mouse.Free(); s = ok ? mouse.Read() : null; } if (s != null) { s.Sheet = w.On ? sheet.App : ""; s.Goal = spot; s.LowAt = w.LowAt; s.Others = others; s.Said = note; s.Memory = inner != null; s.Hours = drain.Take(s, Idle() < 60, DateTime.UtcNow, Folder == null ? null : Path.Combine(Folder, Ebb.Name)); string f = Note; s.Kept = f != null && File.Exists(f); } Shine_(w, s != null); due = clock.Elapsed.TotalMilliseconds + next;
                    if (s != null) { bad = 0; Tell(s); int bottom = s.Weak ? s.Percent <= 5 ? 2 : 1 : 0; if (bottom > said) { said = bottom; if (w.Low) Weak(s); } /* once when it is low and once when it is about to end */ else if (s.Power != 0 || s.Percent > s.LowAt + 7) said = 0; if (s.Power == 2) { if (!filled && w.Full) Ready(s); filled = true; } else if (s.Power == 0) filled = false; }
                    else { s = last.Copy(); s.Where = "asleep"; Tell(s); if (++bad >= 40 || mouse.Gone) { doer.Loose(); /* the button that was held will never be told to go up */ kept = mouse.Was; keptName = mouse.Name; mouse.Close(); mouse = null; search = clock.Elapsed.TotalMilliseconds + 2000; } }
                }
                int wait = mouse == null ? open ? 3000 : w.On || ports ? Math.Min(next, 30000) : next : bad > 0 && w.On ? Math.Min(next, 1500) : next; if (bad > 0) due = 0; if (mouse != null && w.On && book.Sheets.Count > 0) wait = Math.Min(wait, 600); if (many && mouse != null) wait = Math.Min(wait, 150); /* another program may come to the front */ if (WaitHandle.WaitAny(bells, Math.Max(20, wait)) != WaitHandle.WaitTimeout) rang = true;
            }
            catch (Exception)
            {
                // What broke is only this look at the mouse. What it had before is kept, to be given back when it answers again.
                doer.Loose(); if (mouse != null) { if (mouse.Was != null) { kept = mouse.Was; keptName = mouse.Name; } try { mouse.Close(); } catch (Exception) { } } mouse = null; inner = null; rang = true; calm.Set(); search = clock.Elapsed.TotalMilliseconds + 3000; try { Tell(new MouseState { Where = "bad" }); } catch (Exception) { } wake.WaitOne(3000);
            }
            try { Drop(true); } catch (Exception) { } calm.Set();
        }
        public void Dispose() { stopping = true; wake.Set(); thread.Join(4000); doer.Dispose(); }
    }

    /// Where the program near the clock leaves what it read from the mouse, and where the window says that somebody is looking.
    internal sealed class MiceBoard : IDisposable
    {
        const int Size = 12288, Most = 8192 - 16, Orders = 8192; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; readonly Mutex gate; readonly EventWaitHandle asked;
        public MiceBoard(string name, bool create) { map = create ? MemoryMappedFile.CreateOrOpen(name + ".Mouse", Size) : MemoryMappedFile.OpenExisting(name + ".Mouse"); view = map.CreateViewAccessor(); gate = new Mutex(false, name + ".Mouse.Gate"); asked = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Mouse.Asked"); }
        public WaitHandle Asked { get { return asked; } }
        /// Said by the window every second or so while the page is in front; it stops counting by itself if the window dies.
        public void Look() { bool was = Open; view.Write(0, DateTime.UtcNow.Ticks); if (!was) asked.Set(); }
        public bool Open { get { double s = (DateTime.UtcNow - new DateTime(Math.Max(0, Math.Min(DateTime.MaxValue.Ticks, view.ReadInt64(0))))).TotalSeconds; return s >= 0 && s < 5; } }
        void Locked(Action a) { try { gate.WaitOne(); } catch (AbandonedMutexException) { } try { a(); } finally { gate.ReleaseMutex(); } }
        public void Say(MouseState s) { byte[] b = Encoding.UTF8.GetBytes(Store.Js().Serialize(s)); if (b.Length > Most) return; Locked(delegate { view.Write(8, b.Length); view.WriteArray(16, b, 0, b.Length); }); }
        public MouseState Read() { byte[] b = null; Locked(delegate { int n = view.ReadInt32(8); if (n > 0 && n <= Most) { b = new byte[n]; view.ReadArray(16, b, 0, n); } }); return b == null ? new MouseState() : Store.Js().Deserialize<MouseState>(Encoding.UTF8.GetString(b)) ?? new MouseState(); }
        /// Something the person asked, from the window to the program near the clock. Reading it takes it.
        public void Order(string s) { byte[] b = Encoding.UTF8.GetBytes(s); Locked(delegate { view.Write(Orders, b.Length); view.WriteArray(Orders + 8, b, 0, b.Length); }); asked.Set(); }
        public string Taken() { string s = null; Locked(delegate { int n = view.ReadInt32(Orders); if (n <= 0 || n > 200) return; byte[] b = new byte[n]; view.ReadArray(Orders + 8, b, 0, n); view.Write(Orders, 0); s = Encoding.UTF8.GetString(b); }); return s; }
        public void Dispose() { view.Dispose(); map.Dispose(); gate.Dispose(); asked.Dispose(); }
    }

    /// What the Blue Yeti X says about its own controls. -1 = it did not say.
    public sealed class YetiState { public bool Lights; public int Muted, Gain, Phones, Blend, Pattern; public YetiState() { Muted = Gain = Phones = Blend = Pattern = -1; } }

    /// The controls that live inside the Blue Yeti X, the same ones as its knob and buttons (HID++ 2.0, features 0x8330, 0x8350, 0x8360 and 0x8370).
    /// No public document of the maker describes them. What is here was measured on real microphones by at least one open project and matches
    /// between them: OpenLogi (pull requests 2726 and 2904), blue-yeti-x-linux and yeti-x-ptt. Whatever nobody measured was left out.
    /// Only for the Yeti X (046D:0AAF): the Yeti GX uses the mute the other way round.
    internal sealed class YetiMic
    {
        const byte Me = 0xFF; readonly Logi.IWire wire; readonly byte pattern, blend, phones, mic, lamp; byte[] steady; YetiMic(Logi.IWire w) { wire = w; lamp = Index(0x8070); pattern = Index(0x8330); blend = Index(0x8350); phones = Index(0x8360); mic = Index(0x8370); }
        /// This microphone hands over an answer only when the next question comes, hence the late kind of question.
        /// The page and the program near the clock may both speak to it, each in its own process: one question at a time.
        byte[] Ask(byte feature, int fn, params byte[] a) { bool mine = false; try { try { mine = turn.WaitOne(1500); } catch (AbandonedMutexException) { mine = true; } return mine ? Logi.Put(wire, Me, feature, fn, true, a) : null; } finally { if (mine) turn.ReleaseMutex(); } }
        static readonly Mutex turn = new Mutex(false, "BoxBox.Yeti"); internal int Muted { get { return Field(mic, 0, 0, 1); } }
        byte Index(int f) { byte[] r = Ask(0, 0, (byte)(f >> 8), (byte)f); return r == null ? (byte)0 : r[0]; }
        internal static bool Mine(Hid.Port p) { return p.Page == 0xFF43 && p.Usage == 0x0702 && p.Out == 20 && p.Path.IndexOf("vid_046d&pid_0aaf", StringComparison.OrdinalIgnoreCase) >= 0; }
        internal static YetiMic Find() { foreach (Hid.Port p in Hid.Ports()) if (Mine(p)) { Hid.Wire w = Hid.Wire.Open(p.Path); if (w == null) continue; YetiMic y = Open(w); if (y != null) return y; w.Close(); } return null; }
        internal static YetiMic Open(Logi.IWire w) { YetiMic y = new YetiMic(w); return y.pattern == 0 && y.phones == 0 && y.mic == 0 ? null : y; }
        /// Function 2 with the field: the answer repeats the field, its kind (0 yes or no, 2 a level) and then the value.
        int Field(byte feature, byte field, byte kind, int most) { if (feature == 0) return -1; byte[] p = Ask(feature, 2, 0, field); return p == null || p[1] != field || p[2] != kind || p[3] > most ? -1 : p[3]; }
        internal YetiState Read()
        {
            YetiState s = new YetiState(); s.Muted = Field(mic, 0, 0, 1); s.Gain = Field(mic, 1, 2, 100); s.Phones = Field(phones, 0, 2, 100); byte[] p = pattern == 0 ? null : Ask(pattern, 1); if (p != null && p[0] >= 1 && p[0] <= 4) s.Pattern = p[0];
            p = blend == 0 ? null : Ask(blend, 2, 0, 0, 0); /* the first byte is what tells reading (0) from writing (1) */ if (p != null && p[0] == 0 && p[2] <= 100) s.Blend = p[2]; s.Lights = Lights; return s;
        }
        /// Function 3 with the kind and the value, repeated in the answer.
        bool Put(byte feature, byte kind, int v) { if (feature == 0) return false; byte[] p = Ask(feature, 3, 0, kind, (byte)v); return p != null && p[1] == kind && p[2] == v; }
        static int Level(int v) { return Math.Max(0, Math.Min(100, v)); }
        internal bool Mute(bool on) { return Put(mic, 0, on ? 1 : 0); } internal bool Gain(int v) { return Put(mic, 2, Level(v)); } internal bool Phones(int v) { return Put(phones, 2, Level(v)); }
        internal bool Pattern(int v) { if (pattern == 0 || v < 1 || v > 4) return false; byte[] p = Ask(pattern, 2, (byte)v); return p != null && p[0] == v; }
        internal bool Blend(int v) { if (blend == 0) return false; v = Level(v); byte[] p = Ask(blend, 2, 1, 0, (byte)v); return p != null && p[0] == 1 && p[2] == v; }
        /// Where each light keeps the steady colour (0x8070, asked to the microphone itself). Empty when it has none that takes a colour.
        byte[] Steady()
        {
            if (steady != null || lamp == 0) return steady ?? new byte[0]; byte[] n = Ask(lamp, 0); if (n == null) return new byte[0]; steady = new byte[Math.Min(n[0], (byte)16)]; for (byte z = 0; z < steady.Length; z++) { steady[z] = 0xFF; byte[] c = Ask(lamp, 1, z); for (byte e = 0; c != null && e < Math.Min(c[3], (byte)16); e++) { byte[] x = Ask(lamp, 2, z, e); if (x != null && x[0] == z && x[1] == e && x[2] == 0 && x[3] == 1) { steady[z] = e; break; } } } return steady;
        }
        internal bool Lights { get { return Array.Exists(Steady(), delegate(byte b) { return b != 0xFF; }); } }
        /// One colour in all of its lights, only in the memory that is lost when the cable goes out.
        internal bool Light(Rgb c) { byte[] l = Steady(); bool any = false; for (byte z = 0; z < l.Length; z++) if (l[z] != 0xFF) { if (Ask(lamp, 3, z, l[z], (byte)c.Byte(0), (byte)c.Byte(1), (byte)c.Byte(2), 0, 0, 0, 0, 0, 0, 0, 0) == null) return false; any = true; } return any; }
        /// Read only: which functions it announces and what each control says now. No serial number is asked for.
        internal string Report()
        {
            StringBuilder s = new StringBuilder("Blue Yeti X (046D:0AAF)\r\n"); byte set = Index(1); byte[] n = set == 0 ? null : Ask(set, 0); if (n == null) s.AppendLine(Lang.T("Funções: não respondeu")); else { List<string> l = new List<string>(); for (byte i = 1; i <= Math.Min(n[0], (byte)40); i++) { byte[] f = Ask(set, 1, i); l.Add(f == null ? i + "=?" : i + "=" + (f[0] << 8 | f[1]).ToString("X4")); } s.AppendLine(Lang.T("Funções: ") + string.Join(" ", l.ToArray())); }
            foreach (object[] q in new object[][] { new object[] { Lang.T("Mudo"), mic, 2, new byte[] { 0, 0 } }, new object[] { Lang.T("Ganho"), mic, 2, new byte[] { 0, 1 } }, new object[] { Lang.T("Fone"), phones, 2, new byte[] { 0, 0 } }, new object[] { Lang.T("Mistura"), blend, 2, new byte[] { 0, 0, 0 } }, new object[] { Lang.T("Padrão de captação"), pattern, 1, new byte[0] } }) { byte[] p = (byte)q[1] == 0 ? null : Ask((byte)q[1], (int)q[2], (byte[])q[3]); s.AppendLine(q[0] + ": " + ((byte)q[1] == 0 ? Lang.T("não tem") : p == null ? Lang.T("não respondeu") : BitConverter.ToString(p, 0, 6))); } return s.ToString();
        }
        internal void Close() { wire.Close(); }
    }

    /// A microphone, or the headphone output of one, as Windows sees it. Any maker. The meter shows what passes while some program is using it;
    /// the microphone is opened from here only by Wake, when the person asks for the test.
    internal sealed class SoundEnd
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Finder { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFinder { [PreserveSig] int All(int flow, int state, out IMany l); [PreserveSig] int Usual(int flow, int role, out IEnd d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMany { [PreserveSig] int Count(out int n); [PreserveSig] int Item(int i, out IEnd d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnd { [PreserveSig] int Activate(ref Guid id, int how, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Store(int access, out IStore s); }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { int Count(); int At(); [PreserveSig] int Get(ref Key k, out Value v); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume { int A(); int B(); int C(); int D(); [PreserveSig] int Set(float v, IntPtr who); int F(); [PreserveSig] int Get(out float v); int H(); int I(); int J(); int K(); [PreserveSig] int Mute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr who); [PreserveSig] int Muted([MarshalAs(UnmanagedType.Bool)] out bool m); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPeak { [PreserveSig] int Now(out float v); }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Set; public int Id; } [StructLayout(LayoutKind.Sequential)] struct Value { public short Kind, A, B, C; public IntPtr P, Q; } [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value v);
        public readonly string Name; readonly IVolume volume; readonly IPeak peak; readonly IEnd end; SoundEnd(string n, IVolume v, IPeak p, IEnd e) { Name = n; volume = v; peak = p; end = e; }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IClient { [PreserveSig] int Initialize(int share, uint flags, long length, long period, IntPtr format, IntPtr session); int A(); int B(); int C(); int D(); [PreserveSig] int Mix(out IntPtr format); int E(); [PreserveSig] int Start(); [PreserveSig] int Stop(); int F(); int G(); [PreserveSig] int Service(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICapture { [PreserveSig] int Buffer(out IntPtr data, out uint frames, out uint flags, out ulong a, out ulong b); [PreserveSig] int Release(uint frames); [PreserveSig] int Next(out uint frames); }
        IClient client; ICapture capture;
        /// The test the person asked for: the microphone is turned on so that the meter of Windows has something to measure. The sound itself is thrown away without being looked at.
        internal bool Wake()
        {
            if (client != null) return true; IntPtr f = IntPtr.Zero; IClient c = null; object o; try { c = Part(end, typeof(IClient)) as IClient; if (c == null || c.Mix(out f) != 0) return false; Guid id = typeof(ICapture).GUID; if (c.Initialize(0, 0, 10000000, 0, f, IntPtr.Zero) != 0 || c.Service(ref id, out o) != 0 || c.Start() != 0) return false; capture = (ICapture)o; client = c; return true; }
            catch (COMException) { return false; } catch (InvalidComObjectException) { return false; } finally { if (f != IntPtr.Zero) Marshal.FreeCoTaskMem(f); if (client == null && c != null) Marshal.ReleaseComObject(c); }
        }
        /// Turns it off again: the sign of Windows that the microphone is in use goes away with it.
        internal void Rest() { IClient c = client; ICapture k = capture; client = null; capture = null; if (c == null) return; try { c.Stop(); } catch (COMException) { } if (k != null) Marshal.ReleaseComObject(k); Marshal.ReleaseComObject(c); }
        void Drain() { ICapture k = capture; if (k == null) return; for (int i = 0; i < 200; i++) { uint n, flags; IntPtr p; ulong a, b; if (k.Next(out n) != 0 || n == 0 || k.Buffer(out p, out n, out flags, out a, out b) != 0) return; k.Release(n); } }
        static object Part(IEnd d, Type t) { Guid g = t.GUID; object o; return d.Activate(ref g, 23, IntPtr.Zero, out o) == 0 ? o : null; }
        static string Called(IEnd d) { IStore s; if (d.Store(0, out s) != 0) return ""; Key k = new Key { Set = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 }; Value v; if (s.Get(ref k, out v) != 0) return ""; try { return v.Kind == 31 ? Marshal.PtrToStringUni(v.P) ?? "" : ""; } finally { PropVariantClear(ref v); } }
        internal static bool Ours(string name) { foreach (string w in new string[] { "yeti", "logitech", "blue snowball" }) if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        /// The one of this maker, if there is one, or the one that Windows uses. Of the outputs, only the headphone jack of the microphone itself. null = none.
        internal static SoundEnd Find(bool input)
        {
            try
            {
                IFinder f = (IFinder)new Finder(); IMany l; IEnd one = null, d; string name = null; int n; if (f.All(input ? 1 : 0, 1, out l) == 0 && l.Count(out n) == 0) for (int i = 0; i < n; i++) if (l.Item(i, out d) == 0) { string s = Called(d); if (input ? Ours(s) : s.IndexOf("yeti", StringComparison.OrdinalIgnoreCase) >= 0) { if (one == null || s.IndexOf("yeti", StringComparison.OrdinalIgnoreCase) >= 0) { one = d; name = s; } } }
                if (one == null && input && f.Usual(1, 0, out d) == 0) { one = d; name = Called(d); } if (one == null) return null; IVolume v = Part(one, typeof(IVolume)) as IVolume; return v == null ? null : new SoundEnd(name, v, Part(one, typeof(IPeak)) as IPeak, one);
            }
            catch (COMException) { return null; } catch (InvalidCastException) { return null; }
        }
        /// 0 to 100, -1 when the device is gone.
        internal int Level { get { try { float v; return volume.Get(out v) == 0 ? (int)Math.Round(v * 100) : -1; } catch (COMException) { return -1; } catch (InvalidComObjectException) { return -1; } } }
        internal bool SetLevel(int v) { try { return volume.Set(Math.Max(0, Math.Min(100, v)) / 100f, IntPtr.Zero) == 0; } catch (COMException) { return false; } }
        internal bool Muted { get { try { bool m; return volume.Muted(out m) == 0 && m; } catch (COMException) { return false; } } } internal bool SetMuted(bool m) { try { return volume.Mute(m, IntPtr.Zero) == 0; } catch (COMException) { return false; } }
        internal double Peak { get { try { float v; Drain(); return peak != null && peak.Now(out v) == 0 ? Math.Max(0, Math.Min(1, (double)v)) : 0; } catch (COMException) { return 0; } } }
    }
}
