using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace BoxBox
{
    /// What the person chose for one of the things that follow the light. The same red is not the same in two different lamps, so each one can be brought closer to the others.
    public sealed class LampTaste
    {
        public bool On { get; set; } public int Light { get; set; } /* percent */ public int Warm { get; set; } /* -40 colder to 40 warmer */ public string Color { get; set; } // a colour of its own; empty: the one of the desk
        public LampTaste() { On = true; Light = 100; }
        public void Repair() { Light = Math.Max(20, Math.Min(100, Light)); Warm = Math.Max(-40, Math.Min(40, Warm)); Rgb c; if (!Rgb.TryHex(Color ?? "", out c)) Color = null; }
        internal LampTaste Copy() { return (LampTaste)MemberwiseClone(); }
        internal Rgb Fit(Rgb c) { double k = Light / 100.0; return new Rgb(c.R * k * (Warm < 0 ? 1 + Warm / 100.0 : 1), c.G * k, c.B * k * (Warm > 0 ? 1 - Warm / 100.0 : 1)); }
        internal Rgb[] Fit(Rgb[] f) { Rgb[] n = new Rgb[f.Length]; for (int i = 0; i < f.Length; i++) n[i] = Fit(f[i]); return n; }
        /// What it shows when the desk has these colours. Its own colour goes out together with the light of the desk.
        internal Rgb[] Dress(Rgb[] f) { Rgb own; if (!Rgb.TryHex(Color ?? "", out own)) return Fit(f); Rgb[] n = new Rgb[f.Length]; bool lit = Array.Exists(f, delegate(Rgb c) { return Lamps.Word(c) != 0; }); for (int i = 0; i < n.Length; i++) n[i] = lit ? Fit(own) : new Rgb(); return n; }
        internal static void Repair(Dictionary<string, LampTaste> all) { foreach (string k in new List<string>(all.Keys)) if (all[k] == null || k.Length > 80 || all.Count > 40) all.Remove(k); else all[k].Repair(); }
    }
    /// One of them, for the window.
    public sealed class LampSeen { public string Name { get; set; } public string Kind { get; set; } /* "mouse", "keys", "mic" or "" */ public bool On { get; set; } public bool Keeps { get; set; } }

    /// A lamp that only follows after the person said so by name.
    internal interface IShy { }

    /// A keyboard with the open firmware QMK that speaks VIA (Keychron, GMMK, Akko and many others). The commands are the ones its public
    /// source shows: ask the version, then read and change the light of channel 3 (a light for each key) or 2 (a strip). They only change the
    /// memory that is lost without power. The command that saves, 9, and every other one, are never sent. Versions 11 to 13 are the ones that
    /// were read; one that answers another number is left alone.
    internal sealed class Via : ILamp
    {
        const byte Version = 1, Put_ = 7, Get_ = 8, None = 0xFF, Strength = 1, Effect = 2, Colour = 4; readonly Logi.IWire wire; readonly byte channel, strength, effect, hue, full; bool taken; int sent = -1; DateTime seen;
        public string Name { get; private set; } public double Gap { get { return .1; } } public bool Keeps { get { return false; } }
        Via(Logi.IWire w, string name, byte ch, byte s, byte e, byte h, byte f) { wire = w; Name = string.IsNullOrEmpty(name) ? Lang.T("Teclado com QMK") : name; channel = ch; strength = s; effect = e; hue = h; full = f; }
        internal static bool Mine(Hid.Port p) { return p.Page == 0xFF60 && p.Usage == 0x61 && p.Out == 33; }
        /// The answer repeats the question. Null when nothing came or the keyboard does not know it.
        static byte[] Ask(Logi.IWire w, params byte[] a)
        {
            byte[] b = new byte[33]; Array.Copy(a, 0, b, 1, a.Length); try { for (int i = 0; i < 16 && w.Hear(0) != null; i++) { } w.Send(b); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 300) { byte[] r = w.Hear(300 - (int)Math.Min(299, t.ElapsedMilliseconds)); if (r == null) return null; if (r.Length != 33 || r[0] != 0) continue; if (r[1] == None) return null; if (r[1] == a[0] && (a[0] == Version || r[2] == a[1] && r[3] == a[2])) return r; } } catch (IOException) { } catch (ObjectDisposedException) { } return null;
        }
        internal static Via Open(Logi.IWire w, string name)
        {
            byte[] v = Ask(w, Version); int n = v == null ? 0 : v[2] << 8 | v[3]; if (n < 11 || n > 13) return null; foreach (byte ch in new byte[] { 3, 2 }) { byte[] e = Ask(w, Get_, ch, Effect), s = e == null ? null : Ask(w, Get_, ch, Strength), c = s == null ? null : Ask(w, Get_, ch, Colour); if (c != null) return new Via(w, name, ch, s[4], e[4], c[4], c[5]); } return null;
        }
        /// Effect 1 is the steady colour in both kinds of light.
        bool Take() { if (taken && (DateTime.UtcNow - seen).TotalSeconds < 10) return true; byte[] now = Ask(wire, Get_, channel, Effect); if (now == null) return false; seen = DateTime.UtcNow; if (now[4] == 1 && taken) return true; sent = -1; taken = Ask(wire, Put_, channel, Effect, 1) != null; return taken; }
        public bool Set(Rgb[] f)
        {
            if (!Take()) return false; double h, s, v; f[f.Length / 2].ToHsv(out h, out s, out v); byte a = (byte)((int)Math.Round(h * 256) & 255), b = (byte)Math.Round(s * 255), c = (byte)Math.Round(v * 255); bool dark = sent < 0 || (sent & 255) != c; if (sent < 0 || sent >> 8 != (a << 8 | b)) if (Ask(wire, Put_, channel, Colour, a, b) == null) return false; if (dark && Ask(wire, Put_, channel, Strength, c) == null) return false; sent = a << 16 | b << 8 | c; return true;
        }
        public void Free() { if (taken) { Ask(wire, Put_, channel, Colour, hue, full); Ask(wire, Put_, channel, Strength, strength); Ask(wire, Put_, channel, Effect, effect); } taken = false; sent = -1; }
        public void Close() { wire.Close(); }
    }

    /// The lights of the Blue Yeti X. It is only spoken to after the person chose it. While it is mute nothing is painted: the red of the mute is a warning and stays.
    internal sealed class Blue : ILamp, IShy
    {
        internal const string Called = "Blue Yeti X"; readonly Func<YetiMic> open; YetiMic mic; public string Name { get { return Called; } } public double Gap { get { return .5; } } public bool Keeps { get { return false; } } internal Blue(Func<YetiMic> o) { open = o; }
        public bool Set(Rgb[] f) { if (mic == null && (mic = open()) == null) return false; int mute = mic.Muted; Hushed = mute == 1; return mute == 1 || mute == 0 && mic.Light(f[f.Length - 1]); }
        internal bool Hushed { get; private set; } // looked at again soon, because the color has to come when the mute ends
        public void Free() { } // nobody published how it hands the light back: the colour goes away with the cable
        public void Close() { if (mic != null) mic.Close(); mic = null; }
    }
}
