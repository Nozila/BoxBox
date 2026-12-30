using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace BoxBox
{
    /// How the tyre is at one moment: the eyes, the turn of the bands, how tall it stretches. Only numbers.
    sealed class CloakPose { public Stare Stare = new Stare(); public Mood Mood = Mood.Calm; public double Shut, Turn, Tall = 1, Up; public bool Moves; }

    /// What the watching tyre does, told only by the time. The same hour always gives the same picture, so the photographs and the tests see what the person sees.
    static class CloakMind
    {
        internal const double Wary = 3.5, Cross = 1.6, Hello = 1.1, Yawn = 3.2, Bored = 240, Every = 150, Sleepy = 900, Peek = 45, Peeks = 2.2;
        /// How long ago the hand came, for the drawing: the start of it, the middle while it goes on, and then the time since it stopped.
        internal static double Since(double began, double last) { return began < 0 ? -1 : began < .3 ? began : last < Wary - .6 ? 1 : last; }
        static double Ease(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
        /// Up and down again: 0 at both ends.
        static double Hill(double v, double up, double down) { return v <= 0 || v >= 1 ? 0 : v < up ? Ease(v / up) : v > down ? 1 - Ease((v - down) / (1 - down)) : 1; }
        /// When it blinks: about each five seconds, never at an even beat.
        internal static double Blink(double now) { double k = Math.Floor(now / 5.3), at = k * 5.3 + 1.2 + 2.9 * Math.Abs(Math.Sin(k * 12.9898)), p = (now - at) / .2; return Hill(p, .4, .6); }
        internal static double NextBlink(double now) { for (double k = Math.Floor(now / 5.3); ; k++) { double at = k * 5.3 + 1.2 + 2.9 * Math.Abs(Math.Sin(k * 12.9898)); if (at > now) return at - now; } }
        /// All in seconds. now: the clock of the cover; touch, wrong, open: since each of them happened, negative for never; still: the person asked Windows for less movement.
        internal static CloakPose Pose(double now, double touch, double wrong, double open, bool counting, bool still)
        {
            CloakPose p = new CloakPose(); double alone = touch < 0 ? now : touch; if (open >= 0)
            {
                // it knows who it is: the eyes go wide, then smile, and the whole tyre gives a little jump
                double v = open / Hello; p.Stare = v < .32 && !still ? Stare.Of(Mood.Startled).Copy() : Stare.Of(Mood.Better).Copy(); p.Stare.Free = false; p.Stare.X = 0; if (v >= .32) p.Stare.Pupil = .24; /* smaller and higher, away from the smile that comes up from below */ p.Stare.Y = v < .32 ? 0 : -.9; p.Mood = Mood.Better; if (!still) { p.Up = 26 * Hill((v - .3) / .5, .4, .5); p.Turn = 40 * Ease((v - .3) / .7); p.Moves = v < 1; } return p;
            }
            if (wrong >= 0 && wrong < Cross) { p.Stare = Stare.Of(Mood.Hot).Copy(); p.Stare.X = p.Stare.Y = 0; p.Stare.Free = false; if (!still) { p.Turn = 9 * Math.Sin(wrong * 26) * Math.Max(0, 1 - wrong / .7); p.Moves = wrong < .75; } return p; } // no, with the head
            if (counting) { p.Stare = Stare.Of(Mood.Waiting).Copy(); p.Shut = still ? 0 : Blink(now); p.Moves = p.Shut > 0; return p; }
            if (touch >= 0 && touch < Wary) { p.Stare = Stare.Of(Mood.Intent).Copy(); p.Stare.Slant = -.14; double go = Ease(touch / .25), back = Ease((touch - Wary + .5) / .5); if (!still) { Stare s = new Stare(); s.Go(p.Stare, Math.Max(.01, go * (1 - back))); p.Stare = s; p.Moves = touch < .3 || touch > Wary - .55; } p.Mood = Mood.Calm; return p; }
            if (alone >= Sleepy)
            {
                double v = (alone - Sleepy) % Peek; bool peeks = !still && alone > Sleepy + 5 && v < Peeks; p.Stare = Stare.Of(Mood.Asleep).Copy(); p.Mood = Mood.Focus; if (peeks) { double up = Hill(v / Peeks, .16, .84); p.Stare = new Stare { Top = .95 - .6 * up, Half = .6 * up, Pupil = .36 }.Set(Math.Sin(v / Peeks * Math.PI * 2) * .8, .1); p.Moves = true; } return p; // sleeps with one eye open
            }
            if (alone >= Bored && !still)
            {
                double v = (alone - Bored) % Every / Yawn; if (v < 1) { double big = Hill(v, .42, .68); p.Stare = new Stare { Wide = 1 + .08 * big, Top = .5 * Math.Min(1, v * 3) + .3 * big, Slant = .1 * (1 - big), Low = .02, Flat = 1, Round = .18 + .1 * big, Pupil = .38, Cant = 7 * big }; p.Tall = 1 + .085 * big - .03 * Hill((v - .68) / .32, .3, .5); p.Up = 5 * big; p.Moves = true; return p; }
                p.Stare = new Stare { Top = .2, Slant = .05 };
            }
            p.Shut = still ? 0 : Blink(now); p.Moves = p.Shut > 0; return p;
        }
        /// Milliseconds until the next picture is needed. With nothing moving it is only the next blink or the next second, and the processor sleeps.
        internal static int Pace(CloakPose p, bool eyes, bool still, double now) { return p.Moves || eyes ? 33 : still ? 1000 : (int)Math.Max(20, Math.Min(1000, NextBlink(now) * 1000 + 5)); }
    }

    /// All that is on the cover at one moment.
    sealed class CloakScene
    {
        /* Near: the picture on the page, seen from closer than the screen */ public bool Near, Black, Main = true, Bad, Caps; public string Style = "a", Clock, Date, Note, Doing, Told, Message; public CloakPose Pose = new CloakPose(); public double X, Y, Open, DriftX, DriftY, Out; /* Open: the ways of opening are shown, 0 to 1; Out: it is going away */
        public List<CloakWay> Ways = new List<CloakWay>(); public int Dots, Wait, Count = -1, Coming; public string Hot; public PointF? Hand; public double Scale = 1;
        public readonly List<KeyValuePair<string, RectangleF>> Hits = new List<KeyValuePair<string, RectangleF>>(); /* where each button was drawn */
    }

    /// The cover as a picture. The window and the photographs of the tests call the same function.
    static class CloakArt
    {
        static Color C(uint c, double a = 1) { return Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, a))), Color.FromArgb((int)(0xFF000000 | c))); }
        internal const uint Ink = 0xF2F2F4, Soft = 0xA6A8B0; static string face; static string Face_ { get { if (face == null) using (InstalledFontCollection f = new InstalledFontCollection()) face = Array.Exists(f.Families, delegate(FontFamily x) { return x.Name == "Segoe UI Variable Display"; }) ? "Segoe UI Variable Display" : "Segoe UI"; return face; } }
        static Font F(double px, bool bold = false) { return new Font(bold ? Face_ + (Face_ == "Segoe UI" ? " Semibold" : " Semib") : Face_, (float)px, FontStyle.Regular, GraphicsUnit.Pixel); }
        static Font Glyph(double px) { return new Font("Segoe MDL2 Assets", (float)px, FontStyle.Regular, GraphicsUnit.Pixel); }
        /// How large everything is: the scale of the screen or its height, whichever asks for more, as long as it fits.
        internal static float Unit(Size z, double dpi) { if (dpi > 8) return z.Height / 470f; /* the picture on the page */  return (float)Math.Max(.7, Math.Min(Math.Min(z.Height / 640.0, z.Width / 760.0), Math.Max(dpi, z.Height / 1080.0))); }
        /// The square of the tyre. Only this part is drawn again while it moves.
        internal static RectangleF Tyre(Size z, CloakScene s)
        {
            float k = Unit(z, s.Scale), d = s.Style == "b" ? Math.Min(z.Height * .7f, z.Width * .8f) : Math.Min(z.Height * .4f, z.Width * .5f), x, y; if (s.Style == "b") { x = z.Width * .5f; y = z.Height * .42f; } else { x = z.Width * .5f; y = z.Height * .37f; if (z.Height < 700 * k) { d = z.Height * .32f; y = z.Height * .27f; } }
            x += (float)(s.DriftX * z.Width * .035); y += (float)(s.DriftY * z.Height * .025); return new RectangleF(x - d / 2, y - d / 2, d, d);
        }
        /// What has to be drawn again when only the eyes moved.
        internal static Rectangle Live(Size z, CloakScene s) { RectangleF r = Tyre(z, s); float d = r.Width; return Rectangle.Round(new RectangleF(r.X - d * .05f, r.Y - d * .13f, d * 1.1f, d * 1.16f)); }

        internal static void Paint(Graphics g, Size z, CloakScene s, Skin skin, Form form, bool only = false)
        {
            g.Clear(Color.Black); if (only && s.Main && s.Style == "a") { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; if (!s.Black) Body(g, Tyre(z, s), s, skin, form, 1 - s.Out); Hand(g, z, s); return; } s.Hits.Clear(); if (!s.Main) { Hand(g, z, s); return; } g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAlias; float k = Unit(z, s.Scale); double shown = 1 - s.Out;
            if (!s.Black) Body(g, Tyre(z, s), s, skin, form, shown); if (s.Style == "b" && !s.Black) Corner(g, z, s, skin, k, shown); else Middle(g, z, s, skin, k, shown); Hand(g, z, s);
        }
        /// The tyre. In the second drawing it stays in the dark, and only the eyes are lit until somebody touches.
        static void Body(Graphics g, RectangleF at, CloakScene s, Skin skin, Form form, double shown)
        {
            CloakPose p = s.Pose; GraphicsState was = g.Save(); g.TranslateTransform(at.X + at.Width / 2, at.Y + at.Height / 2 - (float)p.Up * at.Height / 512); float k = at.Width / 512 * (float)(1 + .06 * s.Out); g.ScaleTransform(k, k); if (p.Tall != 1) { g.TranslateTransform(0, 256); g.ScaleTransform((float)(1 / Math.Sqrt(p.Tall)), (float)p.Tall); g.TranslateTransform(0, -256); }
            double lit = s.Style == "b" ? Math.Max(s.Open, p.Mood == Mood.Better ? 1 : 0) : 1; if (lit > .02) Mark.Tyre(g, form, skin, skin.Band(p.Mood), p.Turn, 0); if (lit < 1 || shown < 1) using (SolidBrush b = new SolidBrush(C(0, s.Style == "b" ? 1 - .75 * lit * shown : 1 - shown))) g.FillRectangle(b, -300, -300, 600, 600);
            double x = p.Stare.Free ? s.X : p.Stare.X, y = p.Stare.Free ? s.Y : p.Stare.Y; using (SolidBrush b = new SolidBrush(C(p.Mood == Mood.Hot ? skin.EyeHot : skin.Eye1, shown))) for (int side = -1; side <= 1; side += 2) Mark.Fill(g, b, p.Stare.Eye(form, side, x, y, p.Shut, 0)); g.Restore(was);
        }
        static SizeF Size_(Graphics g, string t, Font f) { return g.MeasureString(t, f, 9999, StringFormat.GenericTypographic); }
        static void Text(Graphics g, string t, Font f, Color c, float x, float y, int how, float most = 0)
        {
            if (string.IsNullOrEmpty(t)) return; using (StringFormat o = (StringFormat)StringFormat.GenericTypographic.Clone()) { o.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces; SizeF z = Size_(g, t, f); if (most > 0 && z.Width > most) { o.Trimming = StringTrimming.EllipsisCharacter; z.Width = most; } using (SolidBrush b = new SolidBrush(c)) g.DrawString(t, f, b, new RectangleF(how == 0 ? x : how == 1 ? x - z.Width / 2 : x - z.Width, y, z.Width + 2, z.Height + 2), o); }
        }
        /// The words under the tyre: the hour while nobody touches, the ways of opening when somebody does. Both in the same place, so that nothing jumps.
        static void Middle(Graphics g, Size z, CloakScene s, Skin skin, float k, double shown)
        {
            RectangleF tyre = Tyre(z, s); float x = tyre.X + tyre.Width / 2, y = s.Black ? z.Height * .38f : tyre.Bottom + 30 * k; double calm = (1 - s.Open) * shown, open = s.Open * shown; if (calm > .02 && !s.Black && s.Count < 0) { if (s.Clock != null) { using (Font f = F(76 * k, true)) Text(g, s.Clock, f, C(Ink, calm), x, y, 1); using (Font f = F(19 * k)) Text(g, s.Date, f, C(Soft, calm), x, y + 98 * k, 1); y += (s.Date == null ? 112 : 142) * k; } Lines(g, z, s, k, x, y, 1, calm); }
            if (s.Count >= 0) { Coming(g, s, skin, k, x, y, 1); return; } if (open > .02) Ask(g, z, s, skin, k, x, y, 1, open);
        }
        /// The second drawing keeps the words in a corner, as on a clock by the bed.
        static void Corner(Graphics g, Size z, CloakScene s, Skin skin, float k, double shown)
        {
            float x = z.Width * .06f + (float)(s.DriftX * 12 * k), low = z.Height * .93f + (float)(s.DriftY * 8 * k); double calm = (1 - s.Open) * shown, open = s.Open * shown; if (s.Count >= 0) { Coming(g, s, skin, k, x, low - 128 * k, 0); return; }
            if (calm > .02) { float y = low - (string.IsNullOrEmpty(s.Note) && string.IsNullOrEmpty(s.Doing) && s.Told == null ? 0 : string.IsNullOrEmpty(s.Note) ? 30 * k : 44 * k); if (s.Clock != null) { using (Font f = F(58 * k, true)) Text(g, s.Clock, f, C(Ink, calm), x, y - 104 * k, 0); using (Font f = F(18 * k)) Text(g, s.Date, f, C(Soft, calm), x, y - 28 * k, 0); } Lines(g, z, s, k, x, y + 8 * k, 0, calm); }
            if (open > .02) Ask(g, z, s, skin, k, x, low - (s.Ways.Exists(delegate(CloakWay w) { return w.Id == "pin" && w.On; }) ? 176 : 112) * k, 0, open);
        }
        static void Lines(Graphics g, Size z, CloakScene s, float k, float x, float y, int how, double a) { float most = z.Width * .8f; if (!string.IsNullOrEmpty(s.Note)) { using (Font f = F(25 * k, true)) Text(g, s.Note, f, C(0xFFD400, a), x, y, how, most); y += 40 * k; } string l = s.Doing; if (s.Told != null) l = string.IsNullOrEmpty(l) ? s.Told : l + ". " + s.Told; if (!string.IsNullOrEmpty(l)) using (Font f = F((s.Near ? 20 : 17) * k)) Text(g, l, f, C(Soft, a), x, y, how, most); }
        /// The minute before it goes off, with the no in the same place.
        static void Coming(Graphics g, CloakScene s, Skin skin, float k, float x, float y, int how) { using (Font f = F(29 * k, true)) Text(g, CloakAfter.Coming(s.Coming, s.Count), f, C(Ink), x, y, how); using (Font f = F(17 * k)) Text(g, Lang.T("Nada com alteração não salva é fechado à força."), f, C(Soft), x, y + 42 * k, how); Row(g, s, skin, k, x, y + 80 * k, how, 1, new List<string[]> { new string[] { "stay", "\uE711", Lang.T("Não, continue ligado") } }, 0); }
        static GraphicsPath Round(RectangleF r, float c) { GraphicsPath p = new GraphicsPath(); c = Math.Min(c, Math.Min(r.Width, r.Height) / 2); p.AddArc(r.X, r.Y, 2 * c, 2 * c, 180, 90); p.AddArc(r.Right - 2 * c, r.Y, 2 * c, 2 * c, 270, 90); p.AddArc(r.Right - 2 * c, r.Bottom - 2 * c, 2 * c, 2 * c, 0, 90); p.AddArc(r.X, r.Bottom - 2 * c, 2 * c, 2 * c, 90, 90); p.CloseFigure(); return p; }
        static string Sign(string id) { return id == "hello" ? "\uE928" : id == "passkey" ? "\uE8D7" : id == "phone" ? "\uE8EA" : "\uE7E8"; }
        /// The field of the password and, under it, the other ways. Without a password the first way is the yellow one.
        static void Ask(Graphics g, Size z, CloakScene s, Skin skin, float k, float x, float y, int how, double a)
        {
            bool pin = s.Ways.Exists(delegate(CloakWay w) { return w.Id == "pin" && w.On; }); string say = s.Wait > 0 ? (s.Message ?? "") + " " + string.Format(Lang.T("Espere {0} s."), s.Wait) : s.Message ?? (pin ? Lang.T("Digite a senha da capa") : Lang.T("Escolha como abrir")); if (s.Caps && pin && s.Wait == 0) say += ". " + Lang.T("Caps Lock ligado"); using (Font f = F(18 * k)) Text(g, say.Trim(), f, s.Bad ? C(0xFF8A7A, a) : C(Ink, a), x, y, how, z.Width * .88f); y += 38 * k;
            if (pin)
            {
                float w = 340 * k, h = 52 * k; RectangleF r = new RectangleF(how == 1 ? x - w / 2 : x, y, w, h); using (GraphicsPath p = Round(r, 14 * k)) { using (SolidBrush b = new SolidBrush(C(0xFFFFFF, .09 * a))) g.FillPath(b, p); using (Pen e = new Pen(s.Bad ? C(0xFF8A7A, a) : s.Wait > 0 ? C(0xFFFFFF, .2 * a) : C(skin.Accent, a), 1.6f * k)) g.DrawPath(e, p); }
                int n = Math.Min(s.Dots, 18); float step = 15 * k, at = r.X + 20 * k; if (n == 0) using (SolidBrush b = new SolidBrush(C(s.Wait > 0 ? Soft : Ink, a))) g.FillRectangle(b, at, r.Y + 15 * k, 1.6f * k, h - 30 * k); else using (SolidBrush b = new SolidBrush(C(Ink, a))) for (int i = 0; i < n; i++) g.FillEllipse(b, at + i * step, r.Y + h / 2 - 4.5f * k, 9 * k, 9 * k);
                RectangleF go = new RectangleF(r.Right - 44 * k, r.Y + 8 * k, 36 * k, 36 * k); bool can = s.Dots > 0 && s.Wait == 0; using (GraphicsPath p = Round(go, 11 * k)) using (SolidBrush b = new SolidBrush(can ? C(skin.Accent, a) : C(0xFFFFFF, .1 * a))) g.FillPath(b, p); using (Font f = Glyph(15 * k)) { SizeF q = Size_(g, "\uE72A", f); Text(g, "\uE72A", f, can ? C(0x17171A, a) : C(Soft, a), go.X + go.Width / 2 - q.Width / 2, go.Y + go.Height / 2 - q.Height / 2, 0); } s.Hits.Add(new KeyValuePair<string, RectangleF>("enter", go)); y += h + 16 * k;
            }
            List<string[]> all = new List<string[]>(); foreach (CloakWay w in s.Ways) if (w.On && w.Id != "pin" && w.Id != "phone") all.Add(new string[] { w.Id, Sign(w.Id), w.Name }); Row(g, s, skin, k, x, y, how, a, all, pin ? -1 : 0); if (s.Ways.Exists(delegate(CloakWay w) { return w.Id == "phone" && w.On; })) using (Font f = F(16 * k)) Text(g, Lang.T("Ou toque em Capa de privacidade no painel do celular."), f, C(Soft, a), x, y + 60 * k, how, z.Width * .88f);
        }
        /// Buttons side by side. main: which one is yellow, -1 for none.
        static void Row(Graphics g, CloakScene s, Skin skin, float k, float x, float y, int how, double a, List<string[]> all, int main)
        {
            using (Font f = F(16 * k, true)) using (Font q = Glyph(16 * k))
            {
                float h = 44 * k, gap = 10 * k, wide = -gap; List<float> w = new List<float>(); foreach (string[] b in all) { float n = Size_(g, b[2], f).Width + 62 * k; w.Add(n); wide += n + gap; } if (how == 1) x -= wide / 2; for (int i = 0; i < all.Count; i++)
                {
                    RectangleF r = new RectangleF(x, y, w[i], h); bool hot = s.Hot == all[i][0], yes = i == main; using (GraphicsPath p = Round(r, h / 2)) { using (SolidBrush b = new SolidBrush(yes ? C(skin.Accent, a) : C(0xFFFFFF, (hot ? .22 : .12) * a))) g.FillPath(b, p); if (hot && yes) using (Pen e = new Pen(C(0xFFFFFF, a), 2 * k)) g.DrawPath(e, p); } Color ink = yes ? C(0x17171A, a) : C(Ink, a); SizeF m = Size_(g, all[i][1], q), t = Size_(g, all[i][2], f); Text(g, all[i][1], q, ink, x + 20 * k, y + (h - m.Height) / 2, 0); Text(g, all[i][2], f, ink, x + 45 * k, y + (h - t.Height) / 2, 0); s.Hits.Add(new KeyValuePair<string, RectangleF>(all[i][0], r)); x += w[i] + gap;
                }
            }
        }
        /// The hand of who touches: the arrow of Windows belongs to the agent, which may be using it under the cover.
        static void Hand(Graphics g, Size z, CloakScene s) { if (s.Hand == null || s.Open < .3) return; float k = Unit(z, s.Scale); PointF p = s.Hand.Value; PointF[] a = { new PointF(0, 0), new PointF(0, 17), new PointF(4.2f, 13.2f), new PointF(7.2f, 19.6f), new PointF(10, 18.4f), new PointF(7, 12.2f), new PointF(12.4f, 11.8f) }; for (int i = 0; i < a.Length; i++) a[i] = new PointF(p.X + a[i].X * k, p.Y + a[i].Y * k); g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath path = new GraphicsPath()) { path.AddPolygon(a); using (Pen e = new Pen(Color.Black, 2.4f * k)) { e.LineJoin = LineJoin.Round; g.DrawPath(e, path); } g.FillPath(Brushes.White, path); } }

        // ---- the photographs
        static List<CloakWay> Some(params string[] on) { List<CloakWay> l = new List<CloakWay>(); foreach (string id in Cloak.Ids) l.Add(new CloakWay { Id = id, Name = Cloak.Name(id), Here = true, On = Array.IndexOf(on, id) >= 0 }); return l; }
        internal static CloakScene Sample(List<string> w)
        {
            CloakScene s = new CloakScene(); s.Black = w.Contains("preta"); s.Style = w.Contains("jeito=b") ? "b" : "a"; s.Clock = "14:32"; s.Date = Lang.T("Quarta-feira, 30 de dezembro"); if (w.Contains("recado")) s.Note = Lang.T("Volto às 15h"); if (w.Contains("fazendo")) s.Doing = Cloak.Working(true, 2, false, false); if (w.Contains("avisa")) s.Told = Lang.T("Quem mexer pode ser fotografado"); s.X = .35; s.Y = -.2; double now = 7.9, touch = -1, wrong = -1, open = -1; bool count = false;
            if (w.Contains("olha")) { s.X = -.95; s.Y = .7; } if (w.Contains("desconfia")) { touch = 1; s.X = .9; s.Y = .35; } if (w.Contains("boceja")) now = CloakMind.Bored + CloakMind.Yawn * .55; if (w.Contains("comecaboc")) now = CloakMind.Bored + CloakMind.Yawn * .2; if (w.Contains("dorme")) now = CloakMind.Sleepy + 30; if (w.Contains("espia")) now = CloakMind.Sleepy + CloakMind.Peek + 1; if (w.Contains("reconhece")) open = .62; if (w.Contains("susto")) open = .2;
            if (w.Contains("abrir")) { s.Open = 1; touch = 1.4; s.Ways = Some("pin", "hello", "windows"); s.Dots = w.Contains("vazia") ? 0 : 5; s.Hand = new PointF(1180, 700); } if (w.Contains("semsenha")) { s.Open = 1; touch = 1; s.Ways = Some("windows"); } if (w.Contains("todas")) { s.Open = 1; touch = 1; s.Ways = Some(Cloak.Ids); s.Hot = "hello"; } if (w.Contains("errada")) { s.Open = 1; wrong = .5; s.Ways = Some("pin", "hello", "windows"); s.Bad = true; s.Wait = 5; s.Message = Lang.T("Senha errada. Mais um erro e o Windows bloqueia."); } if (w.Contains("bloqueio")) { s.Open = 1; touch = 5; s.Ways = Some("pin", "windows"); s.Wait = 42; s.Bad = true; s.Message = Lang.T("Muitas tentativas erradas."); } if (w.Contains("travou")) { s.Open = 1; touch = 5; s.Ways = Some("windows"); s.Bad = true; s.Message = Lang.T("O Windows ainda não bloqueou. Continuo cobrindo e tentando de novo. Ctrl+Alt+Del também funciona."); } if (w.Contains("conta")) { s.Count = 38; s.Coming = 4; count = true; }
            s.Pose = CloakMind.Pose(now, touch, wrong, open, count, w.Contains("parado")); return s;
        }
        internal static int Shot(string png, List<string> w, Config c)
        {
            int wide = 1920, high = 1080; foreach (string x in w) { if (x.StartsWith("w=")) wide = int.Parse(x.Substring(2)); if (x.StartsWith("h=")) high = int.Parse(x.Substring(2)); } using (Bitmap b = new Bitmap(wide, high)) { CloakScene s = Sample(w); if (s.Hand != null) s.Hand = new PointF(wide * .62f, high * .7f); using (Graphics g = Graphics.FromImage(b)) Paint(g, b.Size, s, Palette.Get(c.Palette).Dark, BoxBox.Form.Get(c.Shape)); b.Save(png, ImageFormat.Png); } return 0;
        }
        /// The words by the clock: before the rest, on the way back and with a game open.
        internal static Bitmap Notices(bool light)
        {
            CloakReturn r = new CloakReturn { Touches = 3, Wrong = 1 }; r.Did.Add("a"); r.Did.Add("b"); Bitmap all = new Bitmap(440, 560); using (Graphics g = Graphics.FromImage(all)) { g.Clear(light ? Color.FromArgb(214, 217, 221) : Color.FromArgb(70, 84, 92)); int y = 24; object[][] l = { new object[] { Lang.T("Vou cobrir a tela e descansar em 20 segundos. Mexa no mouse para ficar."), null, Mood.Tired }, new object[] { r.Say(), Lang.T("Ver o resumo"), Mood.Wary }, new object[] { Lang.T("Com um jogo aberto eu não cubro a tela, para não mexer no teclado do jogo. O login do Windows cobre."), Lang.T("Bloquear o Windows"), Mood.Calm } }; foreach (object[] o in l) { Rectangle a, b; using (Bitmap one = Knock.Draw((string)o[0], (string)o[1], light, 1, 0, out a, out b, (Mood)o[2])) { g.DrawImage(one, 24, y, one.Width, one.Height); y += one.Height + 18; } } } return all;
        }
        /// The moments of the movement in one sheet, each one with its name.
        internal static int Film(string png, string style, Config c)
        {
            string[][] all = { new string[] { "olha", Lang.T("Segue o mouse") }, new string[] { "desconfia", Lang.T("Mexeram: desconfia") }, new string[] { "errada", Lang.T("Senha errada: nega") }, new string[] { "comecaboc", Lang.T("Muito tempo só: sono") }, new string[] { "boceja", Lang.T("Boceja") }, new string[] { "dorme", Lang.T("Dorme") }, new string[] { "espia", Lang.T("Espia com um olho") }, new string[] { "susto", Lang.T("Alguém abriu") }, new string[] { "reconhece", Lang.T("É você") } };
            using (Bitmap b = new Bitmap(1440, 1500)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Black); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; for (int i = 0; i < all.Length; i++) { List<string> w = new List<string> { "capa", all[i][0], "jeito=" + style }; CloakScene s = Sample(w); s.Open = style == "b" && (all[i][0] == "desconfia" || all[i][0] == "errada") ? 1 : 0; RectangleF at = new RectangleF(i % 3 * 480 + 70, i / 3 * 500 + 40, 340, 340); Region old = g.Clip; g.SetClip(new RectangleF(i % 3 * 480, i / 3 * 500, 480, 500)); Body(g, at, s, Palette.Get(c.Palette).Dark, BoxBox.Form.Get(c.Shape), 1); g.Clip = old; using (Font f = F(22, true)) Text(g, all[i][1], f, C(Ink), i % 3 * 480 + 240, i / 3 * 500 + 420, 1); } } b.Save(png, ImageFormat.Png); } return 0;
        }
    }
}
