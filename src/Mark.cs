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
        /// Free: the eyes follow the pointer. Otherwise they look at X and Y, from -1 to 1.
        public bool Free = true; public double X, Y;
        Stare Fixed(double x, double y) { Free = false; X = x; Y = y; return this; }
        static readonly Stare calm = new Stare(), listening = new Stare { Wide = 1.04, High = 1.14, Pupil = .5 }, thinking = new Stare { Top = .16, Pupil = .36 }.Fixed(.5, -.45), happy = new Stare { Wide = 1.06, High = 1.04, Round = .4, Low = .22, Pupil = .34 }, better = new Stare { Wide = 1.08, High = 1.06, Round = .46, Low = .42, Pupil = .3 }.Fixed(0, -.3), record = new Stare { Wide = 1.1, High = 1.12, Low = .1, Pupil = .46, Spin = 45 }.Fixed(0, -.15),
            asleep = new Stare { Top = .95 }.Fixed(0, .5), hurt = new Stare { Top = .24, Slant = .26, Pupil = .36 }.Fixed(0, .55), focus = new Stare { Top = .36 }, hot = new Stare { Top = .2, Slant = -.22, Pupil = .36 }, startled = new Stare { Wide = 1.12, High = 1.2, Pupil = .22 };
        /// Looking at one place on the screen: the one that is about to be clicked.
        public static readonly Stare Aimed = new Stare { Pupil = .42 };
        public static Stare Of(Mood m)
        {
            switch (m) { case Mood.Listening: return listening; case Mood.Thinking: return thinking; case Mood.Happy: return happy; case Mood.Better: return better; case Mood.Record: return record; case Mood.Asleep: return asleep; case Mood.Hurt: return hurt; case Mood.Focus: return focus; case Mood.Hot: return hot; case Mood.Startled: return startled; default: return calm; }
        }
        public Stare Copy() { return (Stare)MemberwiseClone(); }
        static bool Near(ref double a, double b, double k) { a += (b - a) * k; if (Math.Abs(b - a) < .002) { a = b; return false; } return true; }
        /// A step on the way to another one; k is how much of the way. Answers whether there is still way to go.
        public bool Go(Stare to, double k) { return Near(ref Wide, to.Wide, k) | Near(ref High, to.High, k) | Near(ref Round, to.Round, k) | Near(ref Top, to.Top, k) | Near(ref Low, to.Low, k) | Near(ref Slant, to.Slant, k) | Near(ref Pupil, to.Pupil, k) | Near(ref Spin, to.Spin, k); }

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
            double w = f.EyeWide * Wide, h = f.EyeHigh * High, hole = Pupil * Math.Min(w, h), room = 1 - Math.Max(0, Round - .18) * 1.6 /* a rounder box has less corner to look into */, farX = ((w - hole) / 2 - w * .09) * room, farY = ((h - hole) / 2 - h * .09) * room, atX = side * f.Apart + x * f.Reach, atY = y * f.Reach * .8 - Form.Lift * empty, top = Math.Max(Top, shut), slant = Slant * (1 - Within(shut, 0, 1));
            double[] box = Box(w, h, w * Round, w * Round), pupil = null; Action<double[]> lids = delegate(double[] p)
            {
                for (int i = 0; i < p.Length; i += 2)
                {
                    double u = p[i] / (w / 2), a = -h / 2 + h * Within(top + slant * side * u, 0, 1), b = h / 2 - h * Low * (1 - .9 * u * u); if (b - a < h * .17) { b = Math.Min(b, h * .42); a = b - h * .17; } // shut is a line and never nothing
                    double v = Within(p[i + 1], a, b); p[i] = atX + p[i] + v * Lean; p[i + 1] = atY + v;
                }
            };
            if (h / 2 - h * Low - (-h / 2 + h * Within(top, 0, 1)) > h * .26)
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
        internal static double Turned(Mood m) { return m == Mood.Thinking ? 55 : 0; }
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
        static void Pixels(Graphics g, int x, int y, int n, Mood mood, Skin skin, double lid, double look)
        {
            int[] e = Grid(n); int w = e[0], h = e[1], pupil = e[2], top = 0, end = h, dx = look > .5 && n > 16 ? 1 : 0, dy = 0, low = mood == Mood.Hurt ? (int)Math.Round(n * .03) : 0; bool roomy = n > 16;
            if (mood == Mood.Asleep) top = h - Math.Max(2, (int)Math.Round(n / 11.0)); else if (mood == Mood.Happy || mood == Mood.Better) end = (int)Math.Ceiling(h * .62); else if (mood == Mood.Focus || mood == Mood.Hurt && roomy) top = (int)Math.Round(h * .28); else if (mood == Mood.Hot && roomy) top = Math.Min((h - pupil) / 2 - 1, (int)Math.Round(h * .2));
            if (mood == Mood.Thinking && roomy) { dx = 1; dy = -1; } else if (mood == Mood.Hurt && roomy) dy = 1; if (mood == Mood.Startled) pupil = pupil > 2 ? pupil - 2 : 1; int thin = Math.Max(1, (int)Math.Round(n / 14.0)); if (lid < 1) top = Math.Max(top, Math.Min(end - thin, (int)Math.Round((1 - lid) * end)));
            g.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush lit = new SolidBrush(Of(mood == Mood.Hot ? skin.EyeHot : skin.Eye1))) using (SolidBrush hole = new SolidBrush(Of(skin.Head1))) for (int i = 0; i < 2; i++)
            {
                RectangleF eye = new RectangleF(x + e[3 + i], y + e[5] + top + low, w, end - top); using (GraphicsPath r = Strip.Round(eye, Math.Min(n / 22f, eye.Height / 2))) g.FillPath(lit, r); if (mood == Mood.Asleep) continue;
                int px = x + e[3 + i] + (w - pupil) / 2 + dx, py = e[5] + low + (h - pupil) / 2 + dy, from = Math.Max(py, e[5] + low + top), to = Math.Min(py + pupil, e[5] + low + end); if (to > from && end - top > thin) g.FillRectangle(hole, px, y + from, pupil, to - from);
            }
        }
    }
}
