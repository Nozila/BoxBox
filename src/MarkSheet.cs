using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using W = System.Windows;
using C = System.Windows.Controls;
using M = System.Windows.Media;

namespace BoxBox
{
    /// Pictures of the mark in every expression, to look at before a release. Drawn in memory, by the same code that draws the real one.
    static class MarkSheet
    {
        static readonly Mood[] All = (Mood[])Enum.GetValues(typeof(Mood));
        static void Save(W.FrameworkElement e, int wide, int high, string png) { e.Measure(new W.Size(wide, high)); e.Arrange(new W.Rect(0, 0, wide, high)); e.UpdateLayout(); M.Imaging.RenderTargetBitmap b = new M.Imaging.RenderTargetBitmap(wide, high, 96, 96, M.PixelFormats.Pbgra32); b.Render(e); M.Imaging.PngBitmapEncoder p = new M.Imaging.PngBitmapEncoder(); p.Frames.Add(M.Imaging.BitmapFrame.Create(b)); using (FileStream o = File.Create(png)) p.Save(o); }
        static C.TextBlock Word(string text, double size, bool dark, bool strong) { C.TextBlock t = new C.TextBlock(); t.Text = text; t.FontSize = size; t.FontFamily = new M.FontFamily("Segoe UI Variable Text, Segoe UI"); t.TextWrapping = W.TextWrapping.Wrap; t.Foreground = new M.SolidColorBrush(dark ? M.Color.FromRgb((byte)(strong ? 245 : 176), (byte)(strong ? 245 : 178), (byte)(strong ? 247 : 184)) : M.Color.FromRgb((byte)(strong ? 24 : 88), (byte)(strong ? 24 : 89), (byte)(strong ? 26 : 94))); if (strong) t.FontWeight = W.FontWeights.SemiBold; return t; }
        static M.Imaging.BitmapSource Still(int n, Mood m, bool dark) { using (Bitmap b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(b)) Mark.Paint(g, 0, 0, n, m, Form.All[0], Palette.All[0].For(dark)); System.Drawing.Imaging.BitmapData d = b.LockBits(new Rectangle(0, 0, n, n), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat); try { return M.Imaging.BitmapSource.Create(n, n, 96, 96, M.PixelFormats.Pbgra32, null, d.Scan0, d.Stride * n, d.Stride); } finally { b.UnlockBits(d); } } }
        /// Every face with its name and what makes it show up: alive at 108 and 40, and the pictures of 24 and 16, also three times bigger.
        internal static int Faces(string png, bool dark)
        {
            Skin k = Palette.All[0].For(dark); const int cols = 4, wide = 400, high = 204; int rows = (All.Length + cols - 1) / cols; C.Canvas all = new C.Canvas(); all.Background = new M.SolidColorBrush(Face.Of(k.Body)); Action<W.UIElement, double, double> put = delegate(W.UIElement e, double left, double top) { C.Canvas.SetLeft(e, left); C.Canvas.SetTop(e, top); all.Children.Add(e); };
            for (int i = 0; i < All.Length; i++)
            {
                Mood m = All[i]; double x = 18 + i % cols * wide, y = 14 + i / cols * high; foreach (int n in new int[] { 108, 40 }) { Face f = new Face(); f.Width = f.Height = n; f.Dress(Form.All[0], k); f.Mood = m; put(f, x + (n == 108 ? 0 : 122), y + (n == 108 ? 0 : 98)); }
                double at = x + 172; foreach (int n in new int[] { 24, 16 }) foreach (int z in new int[] { 1, 3 }) { C.Image p = new C.Image(); p.Source = Still(n, m, dark); p.Width = p.Height = n * z; M.RenderOptions.SetBitmapScalingMode(p, M.BitmapScalingMode.NearestNeighbor); put(p, at, y + 142 - n * z); at += n * z + (z == 1 ? 6 : 12); }
                C.TextBlock name = Word(Moods.Name(m), 15, dark, true), when = Word(Moods.When(m), 12.5, dark, false); when.Width = wide - 146; put(name, x + 122, y - 3); put(when, x + 122, y + 18);
            }
            Save(all, 10 + cols * wide, rows * high + 4, png); return 0;
        }
        /// How one face becomes another: the same Face, moved by hand from one moment to the next.
        internal static int Passages(string png, bool dark)
        {
            Mood[][] ways = { new Mood[] { Mood.Calm, Mood.Thinking }, new Mood[] { Mood.Thinking, Mood.Reading }, new Mood[] { Mood.Reading, Mood.Searching }, new Mood[] { Mood.Searching, Mood.Intent }, new Mood[] { Mood.Intent, Mood.Waiting }, new Mood[] { Mood.Intent, Mood.Doubt }, new Mood[] { Mood.Intent, Mood.Proud }, new Mood[] { Mood.Intent, Mood.Sheepish }, new Mood[] { Mood.Hot, Mood.Relieved }, new Mood[] { Mood.Calm, Mood.Party }, new Mood[] { Mood.Calm, Mood.Wink }, new Mood[] { Mood.Thinking, Mood.Switching }, new Mood[] { Mood.Thinking, Mood.Startled, Mood.Happy } };
            int[] at = { 0, 33, 66, 99, 132, 198, 264, 363, 495, 693, 990, 1386 }; const int cell = 96, left = 190; C.Canvas all = new C.Canvas(); Skin k = Palette.All[0].For(dark); all.Background = new M.SolidColorBrush(Face.Of(k.Body)); Action<W.UIElement, double, double> put = delegate(W.UIElement e, double x, double y) { C.Canvas.SetLeft(e, x); C.Canvas.SetTop(e, y); all.Children.Add(e); }; for (int i = 0; i < at.Length; i++) put(Word(at[i] + " ms", 13, dark, false), left + i * cell, 10);
            for (int r = 0; r < ways.Length; r++) { string say = ""; foreach (Mood m in ways[r]) say += (say == "" ? "" : ", ") + Moods.Name(m); C.TextBlock name = Word(say, 13, dark, true); name.Width = left - 24; put(name, 14, 60 + r * cell); Face f = new Face(); f.Width = f.Height = 80; f.Dress(Form.All[0], k); f.Mood = ways[r][0]; f.Measure(new W.Size(80, 80)); f.Arrange(new W.Rect(0, 0, 80, 80)); int now = 0; for (int i = 0; i < at.Length; i++) { if (i == 1) f.Mood_(ways[r][1]); while (now < at[i]) { now += 33; f.Move(now / 1000.0); if (ways[r].Length > 2 && now >= 99 && now < 133) f.Mood_(ways[r][2]); /* in the middle of the first one */ } M.Imaging.RenderTargetBitmap b = new M.Imaging.RenderTargetBitmap(160, 160, 192, 192, M.PixelFormats.Pbgra32); b.Render(f); C.Image p = new C.Image(); p.Source = b; p.Width = p.Height = 80; put(p, left + i * cell, 34 + r * cell); } }
            Save(all, left + at.Length * cell + 6, 44 + ways.Length * cell, png); return 0;
        }
        /// The icon in the sizes of Windows, pixel by pixel and, beside it, as it is.
        internal static int Icons(string png, bool dark)
        {
            int[] sizes = { 16, 20, 24, 28, 32, 40, 48 }; const int cell = 150, left = 60; int half = (All.Length + 1) / 2, high = 40; foreach (int n in sizes) high += (n <= Mark.Fine ? 3 : 2) * n + 12;
            using (Bitmap all = new Bitmap(cell * half + left, 2 * high)) using (Graphics g = Graphics.FromImage(all)) using (Font f = new Font("Segoe UI", 10)) using (Brush ink = new SolidBrush(dark ? Color.White : Color.Black))
            {
                g.Clear(dark ? Color.FromArgb(32, 34, 40) : Color.FromArgb(232, 236, 243)); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; for (int m = 0; m < All.Length; m++) g.DrawString(Moods.Name(All[m]), f, ink, left + m % half * cell, 6 + m / half * high); for (int row = 0; row < 2; row++)
                {
                    int y = 32 + row * high; foreach (int n in sizes) { int z = n <= Mark.Fine ? 3 : 2; g.DrawString(n.ToString(), f, ink, 8, y); for (int m = row * half; m < Math.Min(All.Length, (row + 1) * half); m++) using (Bitmap one = Picture(n, All[m])) { g.DrawImage(one, left + m % half * cell, y, n * z, n * z); if (n <= 32) g.DrawImage(one, left + m % half * cell + n * z + 5, y, n, n); } y += n * z + 12; }
                } all.Save(png);
            }
            return 0;
        }
        /// The opening, one picture for each moment, and at the end the one of a Windows without animations.
        internal static int Openings(string png, bool dark)
        {
            int[] at = { 60, 150, 230, 320, 375, 480, 560, 620, 680, 740, 800, 870, 930, 970, 1070, 1150, 1500, 2100, -1 }; const int cols = 5; int w = Opening.Wide * 3 / 4, h = Opening.High * 3 / 4, rows = (at.Length + cols - 1) / cols; using (Bitmap all = new Bitmap(cols * (w + 14) + 14, rows * (h + 34) + 14)) using (Graphics g = Graphics.FromImage(all)) using (Font f = new Font("Segoe UI", 11)) using (Brush ink = new SolidBrush(dark ? Color.White : Color.Black))
            {
                g.Clear(dark ? Color.FromArgb(58, 70, 84) : Color.FromArgb(186, 198, 210)); for (int i = 0; i < at.Length; i++) { int x = 14 + i % cols * (w + 14), y = 10 + i / cols * (h + 34); g.DrawString(at[i] < 0 ? Lang.T("Sem animações") : at[i] + " ms", f, ink, x, y); using (Bitmap one = Opening.Still(at[i], .75, dark)) g.DrawImage(one, x, y + 22, w, h); } all.Save(png);
            }
            return 0;
        }
        /// A drawing and the same one after one request, painted in memory by what paints in the program of the person: the pieces, the change and every line of the brush. No AI is asked.
        internal const string House_ = "<svg viewBox=\"0 0 1000 800\" fuga=\"760 430\"><rect id=\"ceu\" x=\"0\" y=\"0\" width=\"1000\" height=\"470\" fill=\"#5E7FC2\" degrade=\"#FFC98A\"/><circle id=\"sol\" cx=\"820\" cy=\"330\" r=\"52\" fill=\"#FFE9A8\"/><path id=\"nuvem\" d=\"M120 150 C120 110 190 100 210 130 C250 100 310 130 300 165 C300 190 130 190 120 150 Z\" fill=\"#FFE3C4\"/><path id=\"nuvem dois\" d=\"M520 90 C520 60 570 55 585 75 C620 50 670 75 660 105 C655 125 525 122 520 90 Z\" fill=\"#FFE3C4\"/><path id=\"montanha\" plano=\"longe\" d=\"M0 470 L0 360 L150 290 L330 400 L520 310 L700 420 L860 360 L1000 420 L1000 470 Z\" fill=\"#4A6A5A\"/><rect id=\"chao\" x=\"0\" y=\"455\" width=\"1000\" height=\"345\" fill=\"#7FA650\" textura=\"grama\" degrade=\"#5E8A3C\"/><path id=\"estrada\" d=\"M420 800 L980 800 L790 458 L745 458 Z\" fill=\"#8C8790\"/><path id=\"faixa\" d=\"M690 790 L715 790 L770 470 L766 470 Z\" fill=\"#F3EBD0\"/><caixa id=\"casa\" x=\"120\" y=\"380\" width=\"270\" height=\"250\" fundura=\"34\" fill=\"#C8674A\" textura=\"tijolo\" chao=\"sim\"/><path id=\"telhado\" em=\"casa\" d=\"M95 392 L255 240 L415 392 Z\" fill=\"#5B3A4A\" textura=\"escama\"/><rect id=\"porta\" em=\"casa\" x=\"225\" y=\"490\" width=\"72\" height=\"140\" fill=\"#6B4226\" textura=\"madeira\"/><rect id=\"janela\" em=\"casa\" par=\"casa\" x=\"145\" y=\"440\" width=\"62\" height=\"62\" fill=\"#FFE08A\"/><path id=\"telhado lado\" atras=\"telhado\" em=\"telhado\" d=\"M255 240 L415 392 L540 398 L425 300 Z\" fill=\"#452C3C\"/><rect id=\"poste\" x=\"560\" y=\"430\" width=\"14\" height=\"250\" fill=\"#3A3540\" repete=\"4 62 -70 0.68\" chao=\"sim\"/><circle id=\"lampada\" em=\"poste\" cx=\"567\" cy=\"420\" r=\"20\" fill=\"#FFF1B8\"/></svg>";
        internal static Bitmap[] Houses(string request, out string why)
        {
            SizeF z; Album.Leaf f = new Album.Leaf { What = "uma casa de tijolo", Shapes = Artist.Drawn(House_, out z, null), Sheet = z, Box = new RectangleF(0, 0, z.Width, z.Height), Part = new RectangleF(0, 0, 1, 1) }, n = Retouch.Done(f, Retouch.Read(request), f.Box, null, null, delegate { }, delegate { return false; }, out why); if (n == null) return null; List<Bitmap> l = new List<Bitmap>();
            RectangleF at; using (Bitmap b = Artist.Clean(f.Shapes, f.Sheet, Color.White, Easel.Sharp, out at)) l.Add(Easel.Plan(b).Show()); Artist.Touch t = Retouch.Between(f, n, l[0]); l.Add(Retouch.Over(l[0], t)); /* over what is there, as in the program: only the piece */ if (t.Picture != null) t.Picture.Dispose(); return l.ToArray();
        }
        internal static int Drawing_(string png, bool dark)
        {
            const int wide = 2640, high = 1600, side = 1220, gap = 40, edge = 80, round = 36; string why; Bitmap[] two = Houses("pinta o telhado de azul", out why); if (two == null) { File.WriteAllText(png + ".txt", why); return 1; } string[] said = { Lang.T("Desenha uma casa de tijolo na beira da estrada"), Lang.T("Pinta o telhado de azul") }; Skin k = Palette.All[0].For(dark);
            using (Bitmap all = new Bitmap(wide, high)) using (Graphics g = Graphics.FromImage(all)) using (Font f = new Font("Segoe UI Semibold", 38, GraphicsUnit.Pixel)) using (Brush ink = new SolidBrush(dark ? Color.White : Color.Black)) using (StringFormat mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.Clear(Color.FromArgb(255, Color.FromArgb((int)k.Body))); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; int tall = side * two[0].Height / two[0].Width, top = (high - tall - 130) / 2; for (int i = 0; i < 2; i++) using (Bitmap one = new Bitmap(side, tall))
                {
                    int x = edge + i * (side + gap); using (Graphics q = Graphics.FromImage(one)) { q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.PixelOffsetMode = PixelOffsetMode.HighQuality; q.Clear(Color.White); q.DrawImage(two[i], 0, 0, side, tall); two[i].Dispose(); } g.DrawString("“" + said[i] + "”", f, ink, new RectangleF(x, top, side, 90), mid);
                    using (GraphicsPath p = new GraphicsPath()) using (TextureBrush fill = new TextureBrush(one)) { int y = top + 130; p.AddArc(x, y, 2 * round, 2 * round, 180, 90); p.AddArc(x + side - 2 * round, y, 2 * round, 2 * round, 270, 90); p.AddArc(x + side - 2 * round, y + tall - 2 * round, 2 * round, 2 * round, 0, 90); p.AddArc(x, y + tall - 2 * round, 2 * round, 2 * round, 90, 90); p.CloseFigure(); fill.TranslateTransform(x, y); g.FillPath(fill, p); }
                }
                all.Save(png);
            }
            return 0;
        }
        /// How many pixels the eyes of two faces do not share, in an icon of n pixels, without looking at the color of the bands. Bands at rest in another place count as all of them.
        internal static int Apart(int n, Mood a, Mood b)
        {
            if (Gesture.Turned(a) != Gesture.Turned(b)) return n * n; int far = 0; using (Bitmap p = Picture(n, a)) using (Bitmap q = Picture(n, b)) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double dx = x + .5 - n / 2.0, dy = y + .5 - n / 2.0; if (dx * dx + dy * dy < n * n * .13 && (p.GetPixel(x, y).R > 130) != (q.GetPixel(x, y).R > 130)) far++; } return far;
        }
        internal static Bitmap Picture(int n, Mood m) { Bitmap b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb); using (Graphics g = Graphics.FromImage(b)) Mark.Paint(g, 0, 0, n, m, Form.All[0], Palette.All[0].Dark); return b; }
    }
}
