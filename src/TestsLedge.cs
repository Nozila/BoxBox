using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// The readout of the taskbar never touches an icon, whatever is open, on each side and with each scale.
        static void Ledge_()
        {
            int[] w = Strip.Steps; Check("colunas inteiras, da maior para a menor: " + string.Join(", ", Array.ConvertAll<int, string>(w, delegate(int x) { return x.ToString(); })), w.Length == 4 && w[0] == 506 && w[1] == 414 && w[2] == 280 && w[3] == 152);
            Func<int, int, bool, double, int, Ledge.Look> bar = delegate(int width, int icons, bool left, double k, int weather) { Ledge.Look l = new Ledge.Look { Left = 0, Right = width, End = width - (int)(230 * k) }; int all = (int)((icons + 2) * 44 * k), from = left ? 0 : (width - all) / 2; List<int[]> t = new List<int[]>(); if (weather > 0) { l.Weather = left ? new int[] { l.End - (int)(weather * k), l.End - 4 } : new int[] { 0, (int)(weather * k) }; t.Add(new int[] { l.Weather[0], l.Weather[1] }); } for (int i = 0; i < icons + 2; i++) t.Add(new int[] { from + (int)(i * 44 * k), from + (int)((i + 1) * 44 * k) }); l.Taken = Ledge.Join(t, l.End); return l; };
            string bad = ""; int seen = 0, whole = 0; foreach (int width in new int[] { 1366, 1920, 2560 }) foreach (double k in new double[] { 1, 1.25, 1.5 }) foreach (bool left in new bool[] { false, true }) foreach (int weather in new int[] { 0, 160 }) for (int n = 0; n < 34; n++)
            {
                Ledge.Look l = bar(width, n, left, k, weather); int[] f = Ledge.Fit(l, w, k); if (f == null) continue; seen++; int size = f[1] - f[0]; if (Array.Exists(w, delegate(int x) { return (int)Math.Ceiling(x * k) == size; })) whole++; foreach (int[] t in l.Taken) if (f[0] < t[1] && f[1] > t[0]) bad += width + "/" + k + "/" + n + " "; if (f[1] > l.End || f[0] < 0) bad += "fora " + width + "/" + k + "/" + n + " ";
            }
            Check("o painel da barra nunca encosta em um ícone, e só tem colunas inteiras (" + seen + " barras) " + bad, seen > 200 && whole == seen && bad == "");
            Check("ícones contados em outra escala são postos no lugar, e sem saber a escala nada aparece", Ledge.Stretch(480, 480) == 1 && Math.Abs(Ledge.Stretch(320, 480) - 1.5) < .001 && Ledge.Stretch(0, 480) == 0 && Ledge.Stretch(20, 480) == 0);
            int was = int.MaxValue; bool down = true; string way = ""; for (int n = 0; n < 40; n++) { int[] f = Ledge.Fit(bar(1920, n, true, 1, 0), w, 1); int size = f == null ? 0 : f[1] - f[0]; if (size > was) down = false; if (size != was) way += (way == "" ? "" : ", ") + size; was = size; } Check("abrindo programas ele perde uma coluna de cada vez e some: " + way, down && way == "506, 414, 280, 152, 0");
            int[] a = Ledge.Fit(bar(1920, 3, false, 1, 160), w, 1), b = Ledge.Fit(bar(1920, 3, false, 1, 0), w, 1); Check("com o clima ele fica antes do relógio, e sem o clima no começo da barra", a != null && a[1] == 1920 - 230 - Ledge.Clock && b != null && b[0] == Ledge.Edge); Check("sem saber dos ícones ele não aparece", Ledge.Fit(null, w, 1) == null && Ledge.Fit(new Ledge.Look { Right = 1920, End = 1700 }, w, 1) == null);
        }
    }
}
