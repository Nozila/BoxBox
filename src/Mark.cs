using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BoxBox
{
    /// How the eyes are held. Each one is a box like the two that make the letter B, with a hole for the pupil, and what happens is told by the
    /// eyelids, by the pupil and by where it looks. Only numbers: the window, the taskbar, the icon and the opening ask here for the same polygons.
    public sealed class Stare
    {
        /// Wide, High: times the size of the box. Round: the corner, as a part of the width. Top, Low: how much each eyelid covers. Slant: the upper one
        /// lower at the outside (+) or at the inside (-). Pupil: its side, as a part of the box. Spin: its turn in degrees.
        public double Wide = 1, High = 1, Round = .18, Top, Low, Slant, Pupil = .4, Spin;
        /// What makes one eye different from the other. Half: more upper eyelid on the left one. One: how shut the right one is. Grow: the right one bigger and the left one smaller. Cant: the right one higher and the left one lower, like a head on one side. Part: each pupil to its own side.
        public double Half, One, Grow, Cant, Part;
        /// The lids are bent. Flat: how straight the lower one is, which is otherwise an arc. Sink: how much the upper one goes down in the middle only, as in an eye closed at rest.
        public double Flat, Sink;
        /// Free: the eyes follow the pointer. Otherwise they look at X and Y, from -1 to 1.
        public bool Free = true; public double X, Y;
        internal Stare Set(double x, double y) { return Fixed(x, y); }
        Stare Fixed(double x, double y) { Free = false; X = x; Y = y; return this; }
        static readonly Stare calm = new Stare(), listening = new Stare { Wide = 1.04, High = 1.14, Pupil = .5 }, thinking = new Stare { Top = .16, Pupil = .36 }.Fixed(.5, -.45), happy = new Stare { Wide = 1.06, High = 1.04, Round = .4, Low = .22, Pupil = .34 }, better = new Stare { Wide = 1.08, High = 1.06, Round = .46, Low = .42, Pupil = .3 }.Fixed(0, -.3), record = new Stare { Wide = 1.1, High = 1.12, Low = .1, Pupil = .46, Spin = 45 }.Fixed(0, -.15),
            asleep = new Stare { Top = .95 }.Fixed(0, .5), hurt = new Stare { Top = .24, Slant = .26, Pupil = .36 }.Fixed(0, .55), focus = new Stare { Top = .36 }, hot = new Stare { Top = .2, Slant = -.22, Pupil = .36 }, startled = new Stare { Wide = 1.12, High = 1.2, Pupil = .22 },
            curious = new Stare { Wide = 1.04, High = 1.1, Pupil = .54, Cant = 13, Grow = .07 }, doubt = new Stare { Half = .5, Grow = .08, Pupil = .36 }.Fixed(.4, -.3), intent = new Stare { Top = .2, Low = .2, Flat = 1, Pupil = .32 }, reading = new Stare { Top = .3, Pupil = .36 }.Fixed(-.8, .6), searching = new Stare { Wide = 1.04, High = 1.06, Pupil = .4 }.Fixed(-.95, 0), proud = new Stare { Round = .3, Low = .36, Flat = 1, Pupil = .42 }.Fixed(0, -.9), sheepish = new Stare { High = .92, Top = .2, Slant = .22, Pupil = .34, Cant = -7 }.Fixed(-.8, .7),
            wink = new Stare { Round = .34, One = 1, Low = .16, Pupil = .36 }.Fixed(.2, 0), tired = new Stare { Top = .54, Slant = .1, Pupil = .4 }.Fixed(0, .5), waiting = new Stare { Wide = 1.06, High = 1.24, Top = .08, Slant = .14, Pupil = .56 }, drawing = new Stare { Top = .06, Pupil = .34, Cant = -12, Grow = .1 }.Fixed(.6, .75), hurry = new Stare { Wide = 1.1, High = .7, Pupil = .46 }.Fixed(.95, 0), wary = new Stare { Top = .34, Low = .16, Flat = 1, Slant = -.17, Pupil = .32 }.Fixed(-.9, 0),
            relieved = new Stare { Wide = 1.04, Round = .46, Top = .66, Sink = 1 }.Fixed(0, .3), party = new Stare { Wide = 1.08, High = 1.08, Round = .44, Low = .34, Pupil = .46, Spin = 45, Cant = 9 }.Fixed(0, -.35), switching = new Stare { Pupil = .36, Part = .9 }.Fixed(0, 0), speaking = new Stare { Wide = 1.08, High = .76, Round = .36, Flat = 1, Pupil = .42 };
        /// Looking at one place on the screen: the one that is about to be clicked.
        public static readonly Stare Aimed = new Stare { Pupil = .42 };
        public static Stare Of(Mood m)
        {
            switch (m)
            {
                case Mood.Listening: return listening; case Mood.Thinking: return thinking; case Mood.Happy: return happy; case Mood.Better: return better; case Mood.Record: return record; case Mood.Asleep: return asleep; case Mood.Hurt: return hurt; case Mood.Focus: return focus; case Mood.Hot: return hot; case Mood.Startled: return startled; case Mood.Curious: return curious; case Mood.Doubt: return doubt; case Mood.Intent: return intent; case Mood.Reading: return reading;
                case Mood.Searching: return searching; case Mood.Proud: return proud; case Mood.Sheepish: return sheepish; case Mood.Wink: return wink; case Mood.Tired: return tired; case Mood.Waiting: return waiting; case Mood.Drawing: return drawing; case Mood.Hurry: return hurry; case Mood.Wary: return wary; case Mood.Relieved: return relieved; case Mood.Party: return party; case Mood.Switching: return switching; case Mood.Speaking: return speaking; default: return calm;
            }
        }
        public Stare Copy() { return (Stare)MemberwiseClone(); }
        static bool Near(ref double a, double b, double k) { a += (b - a) * k; if (Math.Abs(b - a) < .002) { a = b; return false; } return true; }
        /// A step on the way to another one; k is how much of the way. Answers whether there is still way to go.
        public bool Go(Stare to, double k) { return Near(ref Wide, to.Wide, k) | Near(ref High, to.High, k) | Near(ref Round, to.Round, k) | Near(ref Top, to.Top, k) | Near(ref Low, to.Low, k) | Near(ref Slant, to.Slant, k) | Near(ref Pupil, to.Pupil, k) | Near(ref Spin, to.Spin, k) | Near(ref Half, to.Half, k) | Near(ref One, to.One, k) | Near(ref Grow, to.Grow, k) | Near(ref Cant, to.Cant, k) | Near(ref Part, to.Part, k) | Near(ref Flat, to.Flat, k) | Near(ref Sink, to.Sink, k); }
        /// All of it in the order of the fields, to know whether two of them would be drawn the same.
        internal void Write(double[] to, int at) { double[] all = { Wide, High, Round, Top, Low, Slant, Pupil, Spin / 90, Half, One, Grow, Cant / 100, Part, Flat, Sink }; all.CopyTo(to, at); }
        internal const int Fields = 15;
        /// The top and the bottom of what an eye shows at one of its columns, from the middle of a box that is h tall. u: the column, -1 to 1.
        internal void Lids(int side, double u, double h, double shut, out double a, out double b)
        {
            double over = Math.Max(side < 0 ? Top + Half : side > 0 ? Math.Max(Top, One) : Top, shut), slant = Slant * (1 - Within(shut, 0, 1)); a = -h / 2 + h * Within(over * (1 - .9 * u * u * Sink * (1 - Within(shut, 0, 1))) + slant * side * u, 0, 1); b = h / 2 - h * Low * (1 - .9 * u * u * (1 - Flat));
        }

        internal static readonly double Lean = Math.Tan(-9 * Math.PI / 180); // how much the boxes lean, like in the B
        /// A box with round corners, centered on zero, with points along the top and the bottom so that an eyelid can curve there. The left and the right corners may differ: the boxes of the B are round only on one side.
        internal static double[] Box(double w, double h, double left, double right)
        {
            const int side = 10, bend = 6; double[] p = new double[2 * (2 * (side - 1) + 4 * (bend + 1))]; int n = 0; double[][] at = { new double[] { w / 2 - right, -h / 2 + right, right, -90 }, new double[] { w / 2 - right, h / 2 - right, right, 0 }, new double[] { -w / 2 + left, h / 2 - left, left, 90 }, new double[] { -w / 2 + left, -h / 2 + left, left, 180 } };
            for (int c = 0; c < 4; c++)
            {
                if (c % 2 == 0) for (int i = 1; i < side; i++) { double from = c == 0 ? -w / 2 + left : w / 2 - right, to = c == 0 ? w / 2 - right : -w / 2 + left; p[n++] = from + (to - from) * i / side; p[n++] = c == 0 ? -h / 2 : h / 2; }
                for (int i = 0; i <= bend; i++) { double a = (at[c][3] + 90.0 * i / bend) * Math.PI / 180; p[n++] = at[c][0] + at[c][2] * Math.Cos(a); p[n++] = at[c][1] + at[c][2] * Math.Sin(a); }
            }
            return p;
        }
        static double Within(double v, double a, double b) { return v < a ? a : v > b ? b : v; }
        /// One eye on the 512 square of the Form: the box and, when the lids leave room, the pupil, to be filled as a hole. side: -1 left, 1 right. x, y: where it looks. shut: how far a blink is, 0 to 1. empty: how flat the tyre is.
        public double[][] Eye(Form f, int side, double x, double y, double shut, double empty)
        {
            double grown = 1 + side * Grow, w = f.EyeWide * Wide * (1 + (grown - 1) * .5), h = f.EyeHigh * High * grown, hole = Pupil * Math.Min(w, h), room = 1 - Math.Max(0, Round - .18) * 1.6 /* a rounder box has less corner to look into */, farX = ((w - hole) / 2 - w * .09) * room, farY = ((h - hole) / 2 - h * .09) * room, atX = side * f.Apart + x * f.Reach, atY = y * f.Reach * .8 - Form.Lift * empty - side * Cant; x = Within(x + side * Part, -1, 1);
            double[] box = Box(w, h, w * Round, w * Round), pupil = null; Action<double[]> lids = delegate(double[] p)
            {
                for (int i = 0; i < p.Length; i += 2)
                {
                    double a, b; Lids(side, p[i] / (w / 2), h, shut, out a, out b); if (b - a < h * .17) { b = Math.Min(b, h * .42); a = b - h * .17; } // shut is a line and never nothing
                    double v = Within(p[i + 1], a, b); p[i] = atX + p[i] + v * Lean; p[i + 1] = atY + v;
                }
            };
            double high, low; Lids(side, 0, h, shut, out high, out low); if (low - high > h * .26)
            {
                pupil = Box(hole, hole, hole * .12, hole * .12); double turn = Spin * Math.PI / 180, cos = Math.Cos(turn), sin = Math.Sin(turn); for (int i = 0; i < pupil.Length; i += 2) { double px = pupil[i], py = pupil[i + 1]; pupil[i] = Within(px * cos - py * sin + x * farX, -w * .44, w * .44); pupil[i + 1] = Within(px * sin + py * cos + y * farY, -h * .44, h * .44); } lids(pupil);
            }
            lids(box); return pupil == null ? new double[][] { box } : new double[][] { box, pupil };
        }
    }

    /// The mark as a picture, for the taskbar, the icon, the menu and the overlay. Same polygons as the window. Up to 40 pixels the eyes are placed pixel by pixel, because a slanted box of four pixels would be a blur.
    public static class Mark
    {
        public const int Fine = 40; static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        internal static void Fill(Graphics g, Brush b, params double[][] figures) { using (GraphicsPath path = new GraphicsPath(FillMode.Alternate)) { foreach (double[] at in figures) { PointF[] v = new PointF[at.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = new PointF((float)at[2 * i], (float)at[2 * i + 1]); path.AddPolygon(v); } g.FillPath(b, path); } }
        /// The tyre alone on a surface where the 512 square is centered on zero. turn: of the bands, in degrees.
        internal static void Tyre(Graphics g, Form form, Skin skin, uint band, double turn, double empty)
        {
            RectangleF all = new RectangleF(-258, -258, 516, 516); using (LinearGradientBrush head = new LinearGradientBrush(all, Of(skin.Head1), Of(skin.Head2), 90f)) Fill(g, head, Form.Tread(empty)); GraphicsState was = g.Save(); g.TranslateTransform(0, (float)(-Form.Lift * empty)); g.ScaleTransform((float)(1 - .02 * empty), (float)(1 - Form.Squash * empty)); g.RotateTransform((float)turn); using (SolidBrush b = new SolidBrush(Of(band))) foreach (double[] p in form.Bands) Fill(g, b, p); g.Restore(was);
        }
        internal static double Turned(Mood m) { return Gesture.Turned(m); }
        /// lid: 1 with the eyes open, 0 shut. look: 1 with the eyes on what is at the right.
        public static void Paint(Graphics g, float x, float y, float size, Mood mood, Form form, Skin skin, double lid = 1, double look = 0)
        {
            bool fine = size <= Fine + .5f; if (fine) { size = Math.Max(8, (int)Math.Round(size)); x = (int)Math.Round(x); y = (int)Math.Round(y); } int n = (int)Math.Ceiling(size), side = n * (size > 64 ? 2 : 4); Form body = fine ? Form.Icon(n) : size <= Form.Little ? form.Tiny : form; double empty = mood == Mood.Hurt ? 1 : 0; Stare s = Stare.Of(mood);
            using (Bitmap b = new Bitmap(side, side, PixelFormat.Format32bppPArgb))
            {
                using (Graphics q = Graphics.FromImage(b))
                {
                    q.SmoothingMode = SmoothingMode.AntiAlias; q.PixelOffsetMode = PixelOffsetMode.HighQuality; q.TranslateTransform(side / 2f, side / 2f); q.ScaleTransform(side / 512f, side / 512f); q.TranslateTransform(0, (float)(Form.Drop * empty)); Tyre(q, body, skin, skin.Band(mood), Turned(mood), empty);
                    if (!fine) using (SolidBrush lit = new SolidBrush(Of(mood == Mood.Hot ? skin.EyeHot : skin.Eye1))) for (int i = -1; i <= 1; i += 2) Fill(q, lit, s.Eye(body, i, s.X + look, s.Y, 1 - lid, empty));
                }
                GraphicsState was = g.Save(); g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new RectangleF(x, y, size, size)); if (fine) Pixels(g, (int)x, (int)y, n, mood, skin, lid, look); g.Restore(was);
            }
        }
        /// Width, height and pupil of an eye, left of each one and top, for an icon of n pixels. The usual sizes of Windows by hand, the others by the same proportions.
        internal static int[] Grid(int n)
        {
            switch (n) { case 16: return new int[] { 4, 4, 2, 3, 9, 6 }; case 20: return new int[] { 6, 6, 2, 3, 11, 7 }; case 24: return new int[] { 7, 7, 3, 4, 13, 8 }; case 32: return new int[] { 10, 10, 4, 5, 17, 11 }; }
            int w = Math.Max(3, (int)Math.Round(n * .3)), left = Math.Max(1, (int)Math.Round(n * .165)); if (n - 2 * left - 2 * w < 1) w = (n - 2 * left - 1) / 2; int p = Math.Max(1, (int)Math.Round(w * .4)); if ((w - p) % 2 != 0) p++; return new int[] { w, w, p, left, n - left - w, (n - w) / 2 };
        }
        /// Small eyes have no room for what the big ones do: here each lid goes from one whole pixel to another, column by column, and what would be lost gets stronger.
        static Stare Small(Mood m) { return Array.IndexOf(Slight, m) >= 0 ? slight[Array.IndexOf(Slight, m)] : Stare.Of(m); }
        static readonly Mood[] Slight = { Mood.Happy, Mood.Better, Mood.Thinking, Mood.Hot, Mood.Tired, Mood.Waiting, Mood.Listening };
        static readonly Stare[] slight = { new Stare { Low = .38, Flat = 1 }, new Stare { Low = .5 }, new Stare().Set(.5, -.45), new Stare { Top = .14, Slant = -.2 }, new Stare { Top = .54, Slant = .16 }.Set(0, .45), new Stare { High = 1.24, Slant = .14, Pupil = .56 }, new Stare { Pupil = .56 } };
        static void Pixels(Graphics g, int x, int y, int n, Mood mood, Skin skin, double lid, double look)
        {
            int[] e = Grid(n); Stare s = Small(mood); int thin = Math.Max(1, (int)Math.Round(n / 14.0)), low = mood == Mood.Hurt ? (int)Math.Round(n * .03) : 0; g.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush lit = new SolidBrush(Of(mood == Mood.Hot ? skin.EyeHot : skin.Eye1))) using (SolidBrush hole = new SolidBrush(Of(skin.Head1))) for (int side = -1; side <= 1; side += 2)
            {
                Rectangle hold; RectangleF[] columns = Columns(s, e, n, side, lid, look, mood, thin, out hold); int left = x + e[side < 0 ? 3 : 4], top = y + e[5] + low; float high = float.MaxValue, end = 0; foreach (RectangleF c in columns) { high = Math.Min(high, c.Top); end = Math.Max(end, c.Bottom); }
                GraphicsState was = g.Save(); using (Region r = new Region(Rectangle.Empty)) { foreach (RectangleF c in columns) r.Union(new RectangleF(left + c.X, top + c.Y, c.Width, c.Height)); g.IntersectClip(r); using (GraphicsPath p = Strip.Round(new RectangleF(left, top + high, columns.Length, end - high), Math.Min(n / 22f, (end - high) / 2))) g.FillPath(lit, p); if (hold.Width > 0) { if (s.Spin == 45 && hold.Width > 2) { g.FillRectangle(hole, left + hold.X + 1, top + hold.Y, hold.Width - 2, hold.Height); g.FillRectangle(hole, left + hold.X, top + hold.Y + 1, hold.Width, hold.Height - 2); } else g.FillRectangle(hole, left + hold.X, top + hold.Y, hold.Width, hold.Height); } } g.Restore(was);
            }
        }
        /// One rectangle for each column of an eye, and where its pupil goes, all counted from the corner of the eye.
        static RectangleF[] Columns(Stare s, int[] e, int n, int side, double lid, double look, Mood mood, int thin, out Rectangle hold)
        {
            int w = e[0], h = e[1], pupil = e[2], up = 0, grow = (int)Math.Round(h * (s.High - 1) * .8 + side * s.Grow * h * .9), cant = (int)Math.Round(-side * s.Cant / 512 * n * 1.5); if (Math.Abs(s.High - 1) < .16 && s.Grow == 0) grow = 0; if (s.Cant != 0 && cant == 0) cant = -side * Math.Sign(s.Cant); if (n < 20) { cant = side < 0 ? 0 : cant; grow = Math.Abs(s.High - 1) < .2 ? 0 : Math.Sign(s.High - 1); } up = cant - (grow > 0 ? grow : grow / 2); h += grow;
            double tall = h, shut = 1 - lid; RectangleF[] l = new RectangleF[w]; double least = tall, most = 0; for (int i = 0; i < w; i++)
            {
                double u = (i + .5) / (w / 2.0) - 1, a, b; s.Lids(side, u, tall, shut, out a, out b); int from = (int)Math.Round(a + tall / 2, MidpointRounding.AwayFromZero), to = (int)Math.Round(b + tall / 2, MidpointRounding.AwayFromZero), line = mood == Mood.Asleep && n > 16 || side > 0 && s.One > .9 ? Math.Max(2, (int)Math.Round(n / 11.0)) : thin; if (to - from < line) { to = Math.Max(line, Math.Min(h, Math.Max(to, from))); from = to - line; } l[i] = new RectangleF(i, up + from, 1, to - from); least = Math.Min(least, from); most = Math.Max(most, to);
            }
            hold = Rectangle.Empty; if (mood == Mood.Asleep || side > 0 && s.One > .9) return l; int size = s.Pupil < .3 ? pupil > 2 ? pupil - 2 : 1 : s.Pupil >= .53 && pupil + 2 < w ? pupil + 2 : pupil; while (s.Top > .1 && s.Low > .1 && size > 2 && size + 2 > l[w / 2].Height) size -= 2; double px = Math.Max(-1, Math.Min(1, s.X + side * s.Part + look * .5)), py = s.Y; if (s.Free) px = look > .5 ? .5 : 0; int room = (w - size) / 2, high = (h - size) / 2, dx = Shift(px, room), dy = Shift(py, high); if (s.Spin == 45) dx = dy = 0; Rectangle at = new Rectangle((w - size) / 2 + dx, up + (h - size) / 2 + dy, size, size); RectangleF mid = l[w / 2]; if (mid.Height <= thin || at.Top <= mid.Top && at.Bottom >= mid.Bottom) return l; /* it would cut the eye in two */ hold = at; return l;
        }
        static int Shift(double at, int room) { if (Math.Abs(at) < .28 || room < 1) return 0; return Math.Sign(at) * (Math.Abs(at) > .6 ? room : Math.Max(1, room / 2)); }
    }
}
