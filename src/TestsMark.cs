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
        /// The curtain: when it shows up, what it learns and what each moment of it is.
        static void Curtain_()
        {
            List<int> none = new List<int>(), slow = new List<int> { 900, 1400, 1100 }, fast = new List<int> { 210, 900, 240, 190 }; Check("abertura: aparece na primeira vez e em computador que demora", BoxBox.Opening.Wanted(false, false, none) && BoxBox.Opening.Wanted(false, false, slow) && BoxBox.Opening.Wanted(false, false, new List<int> { 200, 200 })); Check("abertura: não aparece com jogo, com a tela cheia nem onde só piscaria", !BoxBox.Opening.Wanted(true, false, none) && !BoxBox.Opening.Wanted(false, true, slow) && !BoxBox.Opening.Wanted(false, false, fast));
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "BoxBox.Abertura." + Guid.NewGuid().ToString("N")); System.IO.Directory.CreateDirectory(dir); try { bool empty = BoxBox.Opening.Past(dir).Count == 0; for (int i = 1; i <= 9; i++) BoxBox.Opening.Learn(dir, i * 100); List<int> l = BoxBox.Opening.Past(dir); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "abertura.txt"), "x 5 -3 \0 700"); Check("abertura: guarda só as últimas vezes e aguenta um arquivo estragado", empty && l.Count == 7 && l[6] == 900 && BoxBox.Opening.Past(dir).Count == 2); } finally { System.IO.Directory.Delete(dir, true); }
            foreach (bool dark in new bool[] { true, false }) { HashSet<string> had = new HashSet<string>(); int[] at = { 0, 150, 320, 480, 620, 740, 870, 1070, 1500, -1 }; foreach (int ms in at) using (Bitmap b = BoxBox.Opening.Still(ms, .5, dark)) { System.Text.StringBuilder s = new System.Text.StringBuilder(); for (int y = 0; y < b.Height; y += 3) for (int x = 0; x < b.Width; x += 3) s.Append(b.GetPixel(x, y).ToArgb().ToString("x")); had.Add(s.ToString()); if (b.GetPixel(0, 0).A > 40 || b.GetPixel(b.Width / 2, 4).A != 255) had.Clear(); } Check("abertura: cada momento é um desenho, dentro da própria caixa" + (dark ? "" : ", no claro"), had.Count == at.Length); }
            using (Bitmap a = BoxBox.Opening.Still(959.9, 1, true)) using (Bitmap b = BoxBox.Opening.Still(960, 1, true)) { int far = 0; for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) far = Math.Max(far, Math.Abs(a.GetPixel(x, y).R - b.GetPixel(x, y).R)); Check("abertura: as caixas do B chegam exatamente no lugar dos olhos (" + far + ")", far < 70); /* the edge of GDI+ moves in quarters of a pixel */ }
            using (Bitmap b = new Bitmap(480, 300)) using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) { BoxBox.Opening.Plate(g, 480, 300, 1, true); BoxBox.Opening.Scene(g, 700, 1, true); Stopwatch w = Stopwatch.StartNew(); int n = 0; for (double m = 0; m < 1500; m += 16, n++) BoxBox.Opening.Scene(g, m, 1, true); double each = w.Elapsed.TotalMilliseconds / n; Check("abertura: um quadro cabe folgado em 60 por segundo (" + each.ToString("0.0") + " ms)", each < 10); }
            if (Environment.GetEnvironmentVariable("CI") == null) return; // from here on it is a real window, and nobody wants one popping up on their own computer
            IntPtr front = Front_(); BoxBox.Opening o = BoxBox.Opening.Start(true, false); Thread.Sleep(900); bool same = Front_() == front; int drawn = o.Frames; double cost = drawn == 0 ? 0 : o.Spent / drawn; Stopwatch gone = Stopwatch.StartNew(); o.Done(); bool over = o.Over(1500); Check("abertura: desenha, não rouba o foco e some quando o programa fica pronto (" + drawn + " quadros, " + cost.ToString("0.0") + " ms cada, saiu em " + gone.ElapsedMilliseconds + " ms)", drawn > 5 && same && over && gone.ElapsedMilliseconds < 700);
            o = BoxBox.Opening.Start(true, true); for (int i = 0; i < 50 && o.Frames == 0; i++) Thread.Sleep(100); Thread.Sleep(300); drawn = o.Frames; /* a busy computer takes longer to draw the first one; the rest of the wait shows that there is no second */ o.Done(); Check("abertura: sem animações é uma imagem só (" + drawn + ")", drawn == 1 && o.Over(12000) /* its thread gives way to everything else, and the test computer is busy; by itself it would only leave after 20 seconds */); o = BoxBox.Opening.Start(false, false); o.Done(); Check("abertura: pronto antes de ela aparecer, nem aparece", o.Over(6000) && o.Frames <= 1);
        }
        [System.Runtime.InteropServices.DllImport("user32", EntryPoint = "GetForegroundWindow")] static extern IntPtr Front_();
        static void Rested_(out int drawn, out int rest)
        {
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; System.Windows.Interop.HwndSourceParameters p = new System.Windows.Interop.HwndSourceParameters("BoxBox.Teste.Rosto", 200, 200); p.WindowStyle = 0; using (System.Windows.Interop.HwndSource s = new System.Windows.Interop.HwndSource(p)) { Face f = new Face(); f.Width = f.Height = 104; s.RootVisual = f; f.UpdateLayout(); int from = f.Draws; f.Awake = true; Wait_(2200); drawn = f.Draws - from; f.Awake = false; from = f.Draws; Wait_(400); rest = f.Draws - from; }
        }
    }
}
