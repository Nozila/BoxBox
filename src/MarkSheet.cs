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
        static readonly string[] Names = { Lang.T("Calmo"), Lang.T("Dormindo"), Lang.T("Jogo aberto"), Lang.T("Quente"), Lang.T("Engasgo no jogo"), Lang.T("Problema"), Lang.T("Contente"), Lang.T("Pensando"), Lang.T("Ouvindo"), Lang.T("Melhorou"), Lang.T("Recorde") };
        static void Save(W.FrameworkElement e, int wide, int high, string png) { e.Measure(new W.Size(wide, high)); e.Arrange(new W.Rect(0, 0, wide, high)); e.UpdateLayout(); M.Imaging.RenderTargetBitmap b = new M.Imaging.RenderTargetBitmap(wide, high, 96, 96, M.PixelFormats.Pbgra32); b.Render(e); M.Imaging.PngBitmapEncoder p = new M.Imaging.PngBitmapEncoder(); p.Frames.Add(M.Imaging.BitmapFrame.Create(b)); using (FileStream o = File.Create(png)) p.Save(o); }
        /// The face of the window: big, on the home page, asking, working and on the menu.
        internal static int Faces(string png, bool dark)
        {
            Skin k = Palette.All[0].For(dark); int[] sizes = { 204, 104, 40, 34, 26 }; const int cell = 216; int wide = cell * Names.Length + 10, y = 44; C.Canvas all = new C.Canvas(); all.Background = new M.SolidColorBrush(Face.Of(k.Body)); Action<W.UIElement, double, double> put = delegate(W.UIElement e, double left, double top) { C.Canvas.SetLeft(e, left); C.Canvas.SetTop(e, top); all.Children.Add(e); };
            for (int m = 0; m < Names.Length; m++) { C.TextBlock t = new C.TextBlock(); t.Text = Names[m]; t.FontSize = 16; t.Foreground = dark ? M.Brushes.White : M.Brushes.Black; put(t, 14 + m * cell, 10); }
            foreach (int n in sizes) { for (int m = 0; m < Names.Length; m++) { Face f = new Face(); f.Width = f.Height = n; f.Dress(Form.All[0], k); f.Mood = (Mood)m; put(f, 8 + m * cell, y); } y += n + 22; } Save(all, wide, y, png); return 0;
        }
        /// The icon in the sizes of Windows, pixel by pixel and, beside it, as it is.
        internal static int Icons(string png, bool dark)
        {
            int[] sizes = { 16, 20, 24, 28, 32, 36, 40, 42, 48, 64 }; int high = 40; const int cell = 170, left = 60; foreach (int n in sizes) high += (n <= Mark.Fine ? 4 : 2) * n + 14;
            using (Bitmap all = new Bitmap(cell * Names.Length + left, high)) using (Graphics g = Graphics.FromImage(all)) using (Font f = new Font("Segoe UI", 11)) using (Brush ink = new SolidBrush(dark ? Color.White : Color.Black))
            {
                g.Clear(dark ? Color.FromArgb(32, 34, 40) : Color.FromArgb(232, 236, 243)); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; for (int m = 0; m < Names.Length; m++) g.DrawString(Names[m], f, ink, left + m * cell, 6); int y = 36;
                foreach (int n in sizes) { int z = n <= Mark.Fine ? 4 : 2; g.DrawString(n.ToString(), f, ink, 8, y); for (int m = 0; m < Names.Length; m++) using (Bitmap one = Picture(n, (Mood)m)) { g.DrawImage(one, left + m * cell, y, n * z, n * z); if (n <= 32 && n != 28) g.DrawImage(one, left + m * cell + n * z + 6, y, n, n); } y += n * z + 14; } all.Save(png);
            }
            return 0;
        }
        internal static Bitmap Picture(int n, Mood m) { Bitmap b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb); using (Graphics g = Graphics.FromImage(b)) Mark.Paint(g, 0, 0, n, m, Form.All[0], Palette.All[0].Dark); return b; }
    }
}
