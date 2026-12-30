using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Colors of the whole program, for a dark and a light Windows. Processor and graphics chip were checked for color
    /// blindness against each card; a warning always comes with words, never with the color alone.
    public sealed class Skin
    {
        public uint A1, A2, B, Head1, Head2, Eye1, Eye2, EyeHot, Accent, Cpu, Gpu, Hot, Bad, Body, Card, Glow1, Glow2, Good; // Good: for what went well; the same as the processor unless the palette says otherwise
        /// The same colors with the user's own for the processor and the graphics chip, which help to read over a game; 0 keeps ours. The accent is part of the identity and stays.
        public Skin With(uint cpu, uint gpu) { Skin s = (Skin)MemberwiseClone(); if (cpu != 0) { if (s.Good == s.Cpu) s.Good = cpu; s.Cpu = cpu; } if (gpu != 0) s.Gpu = gpu; return s; }
        /// The order of the fields above.
        internal Skin(string all) { string[] p = all.Split(' '); uint[] v = new uint[18]; for (int i = 0; i < p.Length; i++) v[i] = Convert.ToUInt32(p[i], 16); A1 = v[0]; A2 = v[1]; B = v[2]; Head1 = v[3]; Head2 = v[4]; Eye1 = v[5]; Eye2 = v[6]; EyeHot = v[7]; Accent = v[8]; Cpu = v[9]; Gpu = v[10]; Hot = v[11]; Bad = v[12]; Body = v[13]; Card = v[14]; Glow1 = v[15]; Glow2 = v[16]; Good = p.Length > 17 ? v[17] : Cpu; }
        /// The band of the tyre tells the state by its color, the way a compound does: the palette's own while it waits or works, white listening, green better, purple a record, grey out of the way, broken or in the wrong.
        public uint Band(Mood m) { return m == Mood.Listening ? 0xFFFFFF : m == Mood.Better || m == Mood.Proud || m == Mood.Relieved || m == Mood.Party ? 0x16C784 : m == Mood.Record ? 0xB65CFF : m == Mood.Focus || m == Mood.Hurt || m == Mood.Sheepish ? 0x8B8F96 : A1; }
    }
    /// The colors of the house, for a dark and a light Windows. There is only one palette and one form: the identity is not a setting, and whatever name an older file has opens in this one.
    public sealed class Palette
    {
        public readonly string Id = "amarelo"; public readonly Skin Dark, Light;
        Palette(string dark, string light) { Dark = new Skin(dark); Light = new Skin(light); }
        public static readonly Palette[] All = { new Palette("FFD500 F2C600 6B5A00 34373E 24262B FFFFFF F1F2F4 FFD500 FFD500 BC9900 8F86E8 FFB59E FF93A5 0F1012 191B1F B39500 4A4D55 2FBF86", "FFD500 F2C200 D9C98A 1F2125 101114 FFFFFF F1F2F4 FFD500 17181B 8F6F00 5E54C8 9A3F22 B3264A F4F4F1 FFFFFF F5E08A E4E4DF 0A7A52") };
        public static Palette Get(string id) { return All[0]; }
        public Skin For(bool dark) { return dark ? Dark : Light; }
    }

    /// The body of the assistant, as polygons on a 512 square centered on zero: a tyre seen from the front, with one band on each side like in the picture of a compound,
    /// and the eyes where the letter would be. The window, the taskbar, the icon and the opening all draw from here, so they cannot drift apart.
    public sealed class Form
    {
        public readonly string Id = "pneu"; public readonly double[][] Bands;
        /// Of one eye: its box, how far it is from the middle and how far it can move to look somewhere.
        public readonly double EyeWide, EyeHigh, Apart, Reach;
        Form(double mid, double half, double wide, double high, double apart, double reach)
        {
            EyeWide = wide; EyeHigh = high; Apart = apart; Reach = reach; Bands = new double[2][]; const double span = 58 * Math.PI / 180; for (int side = 0; side < 2; side++) { List<double> p = new List<double>(); foreach (int edge in new int[] { 1, -1 }) for (int i = 0; i <= 48; i++) { double a = side * Math.PI + edge * (-span + 2 * span * i / 48); p.Add((mid + edge * half) * Math.Cos(a)); p.Add((mid + edge * half) * Math.Sin(a)); } Bands[side] = p.ToArray(); }
        }
        public const double Little = 46; // up to this size, bigger eyes and thicker bands
        static readonly Form tyre = new Form(201, 20, 120, 120, 75.5, 18), tiny = new Form(208, 22, 138, 134, 82, 8); public static readonly Form[] All = { tyre };
        public Form Tiny { get { return tiny; } } public static Form Get(string id) { return tyre; }
        static readonly Dictionary<int, Form> icons = new Dictionary<int, Form>();
        /// For an icon of n pixels: the bands thin and half a pixel from the rim, to leave the middle for the eyes, which Mark puts there pixel by pixel.
        internal static Form Icon(int n) { lock (icons) { Form f; if (!icons.TryGetValue(n, out f)) { double half = Math.Max(1.7, n * .0875) * 256 / n; icons[n] = f = new Form(250 - 256.0 / n - half, half, 0, 0, 0, 0); } return f; } }

        /// The rubber. empty: 0 is a full tyre, 1 is a flat one. Lift and Squash are what the bands and the eyes do then; Drop is how far all of it comes down, so that it stays on the same floor.
        public static double[] Tread(double empty)
        {
            empty = Math.Max(0, Math.Min(1, empty)); double floor = 250 * (1 - .24 * empty); double[] p = new double[240]; for (int i = 0; i < 120; i++) { double a = i / 120.0 * 2 * Math.PI, x = 250 * Math.Cos(a), y = 250 * Math.Sin(a), over = y - (floor - 66); if (over > 0 && empty > .01) y += (floor - 66 + 66 * (1 - Math.Exp(-over / 38)) - y) * empty; double near = (y - floor + 30) / 46; p[2 * i] = x * (1 + .17 * Math.Exp(-near * near) * empty); p[2 * i + 1] = y; } return p;
        }
        public const double Lift = 23, Squash = .17, Drop = 57;
    }
}
