using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Colors of the whole program, for a dark and a light Windows. Processor and graphics chip were checked for color
    /// blindness against each card; a warning always comes with words, never with the color alone.
    public sealed class Skin
    {
        public uint A1, A2, B, Head1, Head2, Eye1, Eye2, EyeHot, Accent, Cpu, Gpu, Hot, Bad, Body, Card, Glow1, Glow2, Good; // Good: for what went well; the same as the processor unless the palette says otherwise
        /// Eyes drawn straight on the body are dark on a bright body and bright on a dark one.
        public uint EyeOnBody(bool top) { double l = (.3 * (A2 >> 16 & 255) + .59 * (A2 >> 8 & 255) + .11 * (A2 & 255)); return l > 105 ? Head2 : top ? Eye1 : Eye2; }
        /// The same palette with the user's own colors where they chose one; 0 keeps ours.
        public Skin With(uint accent, uint cpu, uint gpu) { Skin s = (Skin)MemberwiseClone(); if (accent != 0) s.Accent = accent; if (cpu != 0) { if (s.Good == s.Cpu) s.Good = cpu; s.Cpu = cpu; } if (gpu != 0) s.Gpu = gpu; return s; }
        /// The order of the fields above.
        internal Skin(string all) { string[] p = all.Split(' '); uint[] v = new uint[18]; for (int i = 0; i < p.Length; i++) v[i] = Convert.ToUInt32(p[i], 16); A1 = v[0]; A2 = v[1]; B = v[2]; Head1 = v[3]; Head2 = v[4]; Eye1 = v[5]; Eye2 = v[6]; EyeHot = v[7]; Accent = v[8]; Cpu = v[9]; Gpu = v[10]; Hot = v[11]; Bad = v[12]; Body = v[13]; Card = v[14]; Glow1 = v[15]; Glow2 = v[16]; Good = p.Length > 17 ? v[17] : Cpu; }
        /// The band of the tyre tells the state by its color, the way a compound does: the palette's own while it waits or works, white listening, green better, purple a record, grey out of the way or broken.
        public uint Band(Mood m) { return m == Mood.Listening ? 0xFFFFFF : m == Mood.Better ? 0x16C784 : m == Mood.Record ? 0xB65CFF : m == Mood.Focus || m == Mood.Hurt ? 0x8B8F96 : A1; }
    }
    public sealed class Palette
    {
        public string Id, Name; public Skin Dark, Light;
        Palette(string id, string name, string dark, string light) { Id = id; Name = name; Dark = new Skin(dark); Light = new Skin(light); }
        public static readonly Palette[] All =
        {
            new Palette("amarelo", Lang.T("Amarelo"), "FFD500 F2C600 6B5A00 34373E 24262B FFFFFF F1F2F4 FFD500 FFD500 BC9900 8F86E8 FFB59E FF93A5 0F1012 191B1F B39500 4A4D55 2FBF86", "FFD500 F2C200 D9C98A 1F2125 101114 FFFFFF F1F2F4 FFD500 17181B 8F6F00 5E54C8 9A3F22 B3264A F4F4F1 FFFFFF F5E08A E4E4DF 0A7A52"),
            new Palette("lima", Lang.T("Lima"), "E2FF5C A9CC22 55661A 23271A 0C0E08 F7FFD0 D8F75A FFD166 D7F455 86A91A 8F86E8 FFC266 FF93A5 0E0F0C 181A15 7F9A1E 3F5A2C", "86A61A 566D00 C6DA7C 23271A 0C0E08 F7FFD0 D8F75A FFD166 4F6400 5F7A00 5E54C8 7A5A00 B3264A F4F5EF FFFFFF DDEBA8 E4EBD6"),
            new Palette("gelo", Lang.T("Gelo"), "F4F8FA B9C8D1 6E828E 22282D 0B0E10 F2FBFF A9DDF3 FFD166 CFE8F4 3A9EC6 BE8A44 F0CF7A FF93A5 0D1012 171B1E 8FB4C4 4C6A7A", "39444C 1D2429 8D9DA7 2A3036 101316 F2FBFF A9DDF3 FFD166 1F6C8C 1E7FA6 96651C 7A5A00 B3264A F1F4F6 FFFFFF C9DDE6 DCE6EC"),
            new Palette("menta", Lang.T("Menta"), "86F2CC 35B78E 1D6A54 1B2623 0A100E D9FFF0 7CEBC2 FFD166 7FE8C4 2FAE85 A07CDD F0CF7A FF93A5 0C1211 151D1B 2FA37F 1C5C6B", "2CB98E 0C8460 8FD8C0 1B2623 0A100E D9FFF0 7CEBC2 FFD166 0A7558 0E8A66 7A55C7 7A5A00 B3264A EFF5F3 FFFFFF BFE8DA D5EAF0"),
            new Palette("lilas", Lang.T("Lilás"), "CFC4FF 8F7AF2 4B3E93 25213A 0D0B16 F4F0FF C0B2FF FFD166 C6BAFF 9B86F0 2FA8A0 F0CF7A FF93A5 100F17 1A1823 7A64E0 B05FA8", "8E78F0 5B45C4 C3B8F5 25213A 0D0B16 F4F0FF C0B2FF FFD166 5B45C4 6A4FD0 00876F 7A5A00 B3264A F4F3F8 FFFFFF D9D2FA F0D8EC"),
            new Palette("champanhe", Lang.T("Champanhe"), "F3E2BC C2A263 6F5C36 2B2720 100E0A FFF6DF F0D79C FF9E8A EBD7A9 B98E3A 5E93D6 FFB59E FF93A5 11100E 1C1A17 A88B52 5A5446", "A98744 6F5317 D8C69C 2B2720 100E0A FFF6DF F0D79C FF9E8A 73540F 94691A 3A6EAE 9A3F22 B3264A F6F4EF FFFFFF EBDDBB E6E2D8")
        };
        public static Palette Get(string id) { foreach (Palette p in All) if (p.Id == id) return p; return All[0]; }
        public Skin For(bool dark) { return dark ? Dark : Light; }
    }

    /// One flat piece of the mark. Role: a = main color, b = second color, h = head.
    public sealed class Piece { public double[] P; public char Role; public Piece(char role, double[] p) { Role = role; P = p; } }

    /// The body of the assistant, as polygons on a 512 square centered on zero. The window, the taskbar and the icon all draw
    /// from here, so they cannot drift apart.
    public sealed class Form
    {
        public string Id, Name; public readonly List<Piece> Back = new List<Piece>(), Core = new List<Piece>(), Front = new List<Piece>();
        /// Turn: how the back moves. "wheel" is the tyre, which spins while it works and rests with its bands at the sides; "fan" follows the fans, "gaze" leans to the pointer, "melt" changes shape, "orbit" has a moon, "wave" rises and falls like sound. Roam: how far the eyes may go.
        public string Turn = ""; public double EyeWide = 50, EyeHigh = 118, Apart = 58, EyeTop, Roam = 1; public bool DarkEyes; // dark eyes on a bright body
        public const double Tilt = -22, OrbitWide = 226, OrbitHigh = 62;

        /// The bars and bridges of the wave: left, right, top and bottom of each one. They come before the list below because it is made from them.
        static readonly double[][] Bars = { new double[] { -250, -192, -96, 95 }, new double[] { -163, -105, -140, 139 }, new double[] { -76, -16, -183, 183 }, new double[] { 16, 76, -183, 183 }, new double[] { 104, 163, -140, 139 }, new double[] { 191, 250, -96, 95 } }, Bridges = { new double[] { -192, -163, -41, -5 }, new double[] { -105, -76, 44, 79 }, new double[] { 76, 104, -79, -46 }, new double[] { 163, 191, -9, 25 } };
        public static readonly Form[] All = { Tyre(201, 20), Arc(218, 32, 158), Rings(), Iris(), Visor(), Drop(), Orbit(), Wave() };
        static readonly Form tyre = Tyre_(); static Form Tyre_() { Form f = Tyre(196, 25); f.EyeWide = 56; f.EyeHigh = 122; f.Apart = 58; return f; }
        static readonly Form tiny = Tiny_(); static Form Tiny_() { Form f = Arc(211, 39, 150); f.EyeWide = 50; f.EyeHigh = 120; f.Apart = 55; return f; }
        /// The same body with thicker lines, for icons of up to 32 points.
        public Form Tiny { get { return Id == "pneu" ? tyre : Id == "arco" ? tiny : this; } }
        public static Form Get(string id) { foreach (Form f in All) if (f.Id == id) return f; return All[0]; }

        static double[] Points(int n, Func<double, double[]> at) { double[] p = new double[2 * n]; for (int i = 0; i < n; i++) { double[] q = at(i / (double)n); p[2 * i] = q[0]; p[2 * i + 1] = q[1]; } return p; }
        static double[] Circle(double x, double y, double r) { return Points(96, delegate(double t) { double a = t * 2 * Math.PI; return new double[] { x + r * Math.Cos(a), y + r * Math.Sin(a) }; }); }
        /// Rounded rectangle whose corners flow into the sides.
        static double[] Soft(double w, double h, double y, double n) { return Points(160, delegate(double t) { double a = t * 2 * Math.PI, c = Math.Cos(a), s = Math.Sin(a); return new double[] { Math.Sign(c) * w * Math.Pow(Math.Abs(c), 2 / n), y + Math.Sign(s) * h * Math.Pow(Math.Abs(s), 2 / n) }; }); }
        static double[] Join(params double[][] all) { List<double> l = new List<double>(); foreach (double[] p in all) l.AddRange(p); return l.ToArray(); }
        /// Outer edge, then the inner one backwards. The seam has no width.
        static double[] Hollow(double[] outer, double[] inner) { List<double> l = new List<double>(outer); l.Add(outer[0]); l.Add(outer[1]); l.Add(inner[0]); l.Add(inner[1]); for (int i = inner.Length - 2; i >= 0; i -= 2) { l.Add(inner[i]); l.Add(inner[i + 1]); } return l.ToArray(); }

        /// The mark: a tyre seen from the front, with one band on each side like in the picture of a compound, and the eyes where the letter would be.
        static Form Tyre(double mid, double half)
        {
            Form f = new Form(); f.Id = "pneu"; f.Name = Lang.T("Pneu"); f.Turn = "wheel"; f.Back.Add(new Piece('h', Tread(0))); const double reach = 58 * Math.PI / 180;
            foreach (double at in new double[] { 0, Math.PI }) { List<double> p = new List<double>(); for (int i = 0; i <= 48; i++) { double a = at - reach + 2 * reach * i / 48; p.Add((mid + half) * Math.Cos(a)); p.Add((mid + half) * Math.Sin(a)); } for (int i = 48; i >= 0; i--) { double a = at - reach + 2 * reach * i / 48; p.Add((mid - half) * Math.Cos(a)); p.Add((mid - half) * Math.Sin(a)); } f.Front.Add(new Piece('a', p.ToArray())); }
            f.EyeWide = 66; f.EyeHigh = 130; f.Apart = 68; f.EyeTop = 2; return f;
        }
        /// The rubber. empty: 0 is a full tyre, 1 is a flat one, sitting on the floor. Lift and Squash are what the bands and the eyes do then.
        public static double[] Tread(double empty)
        {
            empty = Math.Max(0, Math.Min(1, empty)); double floor = 250 * (1 - .24 * empty); return Points(120, delegate(double t) { double a = t * 2 * Math.PI, x = 250 * Math.Cos(a), y = 250 * Math.Sin(a), over = y - (floor - 66); if (over > 0 && empty > .01) y += (floor - 66 + 66 * (1 - Math.Exp(-over / 38)) - y) * empty; double near = (y - floor + 30) / 46; return new double[] { x * (1 + .17 * Math.Exp(-near * near) * empty), y }; });
        }
        public const double Lift = 23, Squash = .17;
        /// An open ring that is also the letter C. The opening turns to whoever it is looking at.
        static Form Arc(double mid, double half, double core)
        {
            Form f = new Form(); f.Id = "arco"; f.Name = Lang.T("Arco"); f.Turn = "gaze"; const double open = 40 * Math.PI / 180; List<double> p = new List<double>(); int n = 120;
            for (int i = 0; i <= n; i++) { double a = open + (2 * Math.PI - 2 * open) * i / n; p.Add((mid + half) * Math.Cos(a)); p.Add((mid + half) * Math.Sin(a)); }
            for (int i = 1; i < 20; i++) { double a = -open, b = Math.PI * i / 20; p.Add(mid * Math.Cos(a) + half * Math.Cos(a + b)); p.Add(mid * Math.Sin(a) + half * Math.Sin(a + b)); }
            for (int i = n; i >= 0; i--) { double a = open + (2 * Math.PI - 2 * open) * i / n; p.Add((mid - half) * Math.Cos(a)); p.Add((mid - half) * Math.Sin(a)); }
            for (int i = 1; i < 20; i++) { double a = open, b = Math.PI + Math.PI * i / 20; p.Add(mid * Math.Cos(a) + half * Math.Cos(a + b)); p.Add(mid * Math.Sin(a) + half * Math.Sin(a + b)); }
            f.Back.Add(new Piece('a', p.ToArray())); f.Core.Add(new Piece('h', Circle(0, 0, core))); return f;
        }
        /// Growth rings around the heart of a trunk.
        static Form Rings()
        {
            Form f = new Form(); f.Id = "aneis"; f.Name = Lang.T("Anéis"); f.Turn = "fan"; Func<double, double, double, double, double[]> wood = delegate(double r, double w, double from, double off) { return Points(144, delegate(double t) { double a = t * 2 * Math.PI, q = r * (1 + w * Math.Sin(3 * a + from) + w * .7 * Math.Sin(5 * a - from)); return new double[] { off + q * Math.Cos(a), -off * .6 + q * Math.Sin(a) }; }); };
            f.Back.Add(new Piece('b', Hollow(wood(240, .02, .4, 0), wood(212, .024, .9, -4)))); f.Back.Add(new Piece('a', Hollow(wood(194, .02, 1.5, -4), wood(158, .012, 2, -2)))); f.Core.Add(new Piece('h', Circle(0, 0, 146))); f.Apart = 52; f.EyeWide = 46; f.EyeHigh = 108; return f;
        }
        /// The shutter of a lens, which is also a turbine.
        static Form Iris()
        {
            Form f = new Form(); f.Id = "iris"; f.Name = Lang.T("Íris"); f.Turn = "fan"; f.Back.Add(new Piece('h', Circle(0, 0, 250))); const int n = 6; const double r = 158, big = 250, gap = 5; Func<int, double[]> corner = delegate(int i) { double a = (60 * i - 90) * Math.PI / 180; return new double[] { r * Math.Cos(a), r * Math.Sin(a) }; };
            Func<int, double> meets = delegate(int i) { double[] p = corner(i), q = corner(i + 1); double dx = q[0] - p[0], dy = q[1] - p[1], len = Math.Sqrt(dx * dx + dy * dy); dx /= len; dy /= len; double along = p[0] * dx + p[1] * dy, t = -along + Math.Sqrt(along * along - (r * r - big * big)); return Math.Atan2(p[1] + t * dy, p[0] + t * dx); };
            for (int i = 0; i < n; i++)
            {
                double from = meets(i), to = meets(i - 1); while (to > from) to -= 2 * Math.PI; List<double> p = new List<double>(); p.AddRange(corner(i)); p.AddRange(corner(i + 1)); for (int k = 0; k <= 24; k++) { double a = from + (to - from) * k / 24; p.Add(big * Math.Cos(a)); p.Add(big * Math.Sin(a)); }
                double cx = 0, cy = 0; for (int k = 0; k < p.Count; k += 2) { cx += p[k]; cy += p[k + 1]; } cx /= p.Count / 2; cy /= p.Count / 2; for (int k = 0; k < p.Count; k += 2) { double dx = p[k] - cx, dy = p[k + 1] - cy, far = Math.Sqrt(dx * dx + dy * dy); p[k] -= dx / far * gap; p[k + 1] -= dy / far * gap; }
                f.Back.Add(new Piece(i % 2 == 0 ? 'a' : 'b', p.ToArray()));
            }
            f.Apart = 48; f.EyeWide = 44; f.EyeHigh = 104; return f;
        }
        /// A helmet with a visor.
        static Form Visor()
        {
            Form f = new Form(); f.Id = "visor"; f.Name = "Visor"; f.Back.Add(new Piece('b', Soft(252, 74, 6, 4))); f.Back.Add(new Piece('a', Soft(222, 214, 0, 3.4))); f.Core.Add(new Piece('h', Soft(176, 118, 6, 3))); f.Apart = 72; f.EyeTop = 8; f.EyeWide = 52; f.EyeHigh = 112; return f;
        }
        /// One soft drop, with no parts at all.
        static Form Drop() { Form f = new Form(); f.Id = "gota"; f.Name = Lang.T("Gota"); f.Turn = "melt"; f.DarkEyes = true; f.Back.Add(new Piece('a', Melt(0))); f.Apart = 62; f.EyeWide = 54; f.EyeHigh = 126; return f; }
        public static double[] Melt(double t) { return Points(96, delegate(double u) { double a = u * 2 * Math.PI, r = 220 * (1 + .050 * Math.Sin(2 * a + .8 + t * .9) + .030 * Math.Sin(3 * a - .5 - t * .7) + .018 * Math.Sin(5 * a + t * 1.3)); return new double[] { r * Math.Cos(a), r * Math.Sin(a) }; }); }
        /// Six bars of sound tied by four bridges, with the eyes inside the two tallest.
        static Form Wave() { Form f = new Form(); f.Id = "onda"; f.Name = Lang.T("Onda"); f.Turn = "wave"; f.DarkEyes = true; f.Apart = 46; f.EyeWide = 30; f.EyeHigh = 88; f.Roam = .3; foreach (double[] p in Waves(0, 0)) f.Back.Add(new Piece('a', p)); return f; }
        /// The bars at a moment in time. loud: 0 is still, 1 is as loud as it gets; the bars never let go of the bridges.
        public static List<double[]> Waves(double t, double loud)
        {
            List<double[]> l = new List<double[]>(); for (int i = 0; i < 6; i++)
            {
                double[] b = Bars[i]; double r = (b[1] - b[0]) / 2, x = (b[0] + b[1]) / 2, swing = 1 + loud * .2 * (Math.Sin(t * 5.2 + i * 1.7) * .65 + Math.Sin(t * 8.3 - i * 2.3) * .35), y = (b[2] + b[3]) / 2, h = (b[3] - b[2]) / 2 * swing - r;
                l.Add(Points(64, delegate(double u) { double a = u * 2 * Math.PI, s = Math.Sin(a); return new double[] { x + r * Math.Cos(a), y + (s >= 0 ? h : -h) + r * s }; }));
            }
            foreach (double[] b in Bridges) { double r = (b[1] - b[0]) / 2, x = (b[0] + b[1]) / 2; List<double> p = new List<double> { b[0] - 4, b[2] - r }; for (int i = 0; i <= 16; i++) { double a = Math.PI * i / 16; p.Add(x - r * Math.Cos(a)); p.Add(b[2] - r + r * Math.Sin(a)); } p.AddRange(new double[] { b[1] + 4, b[2] - r, b[1] + 4, b[3] + r }); for (int i = 0; i <= 16; i++) { double a = Math.PI * i / 16; p.Add(x + r * Math.Cos(a)); p.Add(b[3] + r - r * Math.Sin(a)); } p.AddRange(new double[] { b[0] - 4, b[3] + r }); l.Add(p.ToArray()); } return l;
        }
        /// A small planet with its ring and a moon.
        static Form Orbit()
        {
            Form f = new Form(); f.Id = "orbita"; f.Name = Lang.T("Órbita"); f.Turn = "orbit"; Func<double, double, double[]> half = delegate(double from, double to) { List<double> p = new List<double>(); for (int i = 0; i <= 60; i++) p.AddRange(OnOrbit(from + (to - from) * i / 60, 1.075)); for (int i = 60; i >= 0; i--) p.AddRange(OnOrbit(from + (to - from) * i / 60, .955)); return p.ToArray(); };
            f.Back.Add(new Piece('b', half(Math.PI, 2 * Math.PI))); f.Core.Add(new Piece('a', Circle(0, 0, 164))); f.Front.Add(new Piece('b', half(0, Math.PI))); f.DarkEyes = true; f.EyeTop = -34; f.Apart = 50; f.EyeWide = 44; f.EyeHigh = 96; return f;
        }
        public static double[] OnOrbit(double a, double k) { double x = OrbitWide * k * Math.Cos(a), y = OrbitHigh * (1 + (k - 1) * 3) * Math.Sin(a), t = Tilt * Math.PI / 180; return new double[] { x * Math.Cos(t) - y * Math.Sin(t), 18 + x * Math.Sin(t) + y * Math.Cos(t) }; }
    }
}
