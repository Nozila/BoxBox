using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static bool Inside_(double[] p, double far) { for (int i = 0; i < p.Length; i += 2) if (p[i] * p[i] + p[i + 1] * p[i + 1] > far * far) return false; return true; }
        static bool Within_(double[] p, double x, double y) { bool on = false; for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2) if (p[i + 1] > y != p[j + 1] > y && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i]) on = !on; return on; }
        /// Every expression, in every size, in memory. Nothing is shown.
        static void Mark_()
        {
            Array moods = Enum.GetValues(typeof(Mood)); string same = "", blank = "", loose = ""; foreach (int n in new int[] { 16, 20, 24, 28, 32, 35, 40, 42, 64, 128 })
            {
                Dictionary<string, Mood> had = new Dictionary<string, Mood>(); foreach (Mood m in moods) using (Bitmap b = MarkSheet.Picture(n, m)) { System.Text.StringBuilder s = new System.Text.StringBuilder(); int white = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { Color c = b.GetPixel(x, y); s.Append(c.ToArgb().ToString("x")); if (c.A == 255 && c.R > 235 && c.G > (m == Mood.Hot ? 190 : 235)) white++; } if (white < 4) blank += " " + m + n; if (had.ContainsKey(s.ToString())) same += " " + had[s.ToString()] + "=" + m + " em " + n; had[s.ToString()] = m; }
            }
            Check("toda expressão tem olhos em todo tamanho" + blank, blank == ""); Check("duas expressões nunca dão o mesmo ícone" + same, same == "");
            foreach (Form f in new Form[] { Form.All[0], Form.All[0].Tiny }) foreach (Mood m in moods) foreach (double x in new double[] { -1, 0, 1 }) foreach (double y in new double[] { -1, 0, 1 }) foreach (double shut in new double[] { 0, .5, 1 }) for (int side = -1; side <= 1; side += 2) { double[][] e = Stare.Of(m).Eye(f, side, x, y, shut, 0); if (!Inside_(e[0], 226)) loose += " " + m; if (e.Length > 1) { double mx = 0, my = 0; int k = e[1].Length / 2; for (int i = 0; i < k; i++) { mx += e[1][2 * i] / k; my += e[1][2 * i + 1] / k; } for (int i = 0; i < k; i++) if (!Array.Exists(new double[] { -2, 0, 2 }, delegate(double q) { return Within_(e[0], mx + (e[1][2 * i] - mx) * .97, my + (e[1][2 * i + 1] - my) * .97 + q); /* on the eyelid itself is inside */ })) { loose += " pupila " + m; break; } } }
            Check("os olhos ficam dentro do pneu e a pupila dentro do olho" + loose, loose == ""); foreach (int n in new int[] { 16, 20, 24, 28, 32, 35, 40 }) { int[] g = Mark.Grid(n); Check("ícone de " + n + ": olhos iguais, separados e simétricos", g[3] + g[0] < g[4] && g[3] == n - g[4] - g[0] && (g[0] - g[2]) % 2 == 0 && g[2] > 0 && g[5] + g[1] < n); }
            Stare at = Stare.Of(Mood.Calm).Copy(); int steps = 0; while (at.Go(Stare.Of(Mood.Record), .4) && steps < 100) steps++; Check("uma expressão chega na outra e para", steps > 2 && steps < 40 && at.Spin == 45 && Stare.Of(Mood.Calm).Spin == 0);
            Exception wrong = null; int drawn = 0, rest = 0; Thread ui = new Thread(delegate() { try { Rested_(out drawn, out rest); } catch (Exception e) { wrong = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(40000); Check("o rosto acordado pisca, e escondido não desenha nada (" + drawn + ", " + rest + ")" + (wrong == null ? "" : ": " + wrong), ended && wrong == null && drawn > 3 && rest == 0);
            Stopwatch w = Stopwatch.StartNew(); for (int i = 0; i < 2000; i++) Stare.Of(Mood.Calm).Eye(Form.All[0], 1, .3, .2, 0, 0); double each = w.Elapsed.TotalMilliseconds / 2000; Check("as contas de um olho custam pouco (" + (each * 1000).ToString("0") + " µs)", each < .5);
        }
        static void Rested_(out int drawn, out int rest)
        {
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; System.Windows.Interop.HwndSourceParameters p = new System.Windows.Interop.HwndSourceParameters("BoxBox.Teste.Rosto", 200, 200); p.WindowStyle = 0; using (System.Windows.Interop.HwndSource s = new System.Windows.Interop.HwndSource(p)) { Face f = new Face(); f.Width = f.Height = 104; s.RootVisual = f; f.UpdateLayout(); int from = f.Draws; f.Awake = true; Wait_(2200); drawn = f.Draws - from; f.Awake = false; from = f.Draws; Wait_(400); rest = f.Draws - from; }
        }
    }
}
