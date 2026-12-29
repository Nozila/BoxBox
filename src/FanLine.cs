using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BoxBox
{
    /// How fast the fans of a card turn at each temperature, "50:30;80:100". Between two points it goes in a straight line, and it can never leave a hot chip without air.
    public sealed class FanLine
    {
        public const int Most = 8; public readonly List<int[]> Points = new List<int[]>(); double held = -1; // held: the temperature the speed was chosen for
        public static FanLine Parse(string text)
        {
            FanLine f = new FanLine(); foreach (string x in (text ?? "").Split(';')) { string[] p = x.Split(':'); int t, v; if (p.Length == 2 && int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out t) && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) f.Points.Add(new int[] { t, v }); } f.Repair(); return f;
        }
        /// Where a new curve starts: from the least this card accepts to everything a little before its own limit.
        public static FanLine First(int least, int limit) { least = Math.Max(20, Math.Min(60, least)); FanLine f = new FanLine(); for (int i = 0; i < 5; i++) f.Points.Add(new int[] { limit - 40 + i * 9, least + (100 - least) * i * i / 16 }); f.Repair(); return f; }
        public bool Any { get { return Points.Count >= 2; } }
        /// Hotter never means slower.
        void Repair()
        {
            foreach (int[] p in Points) { p[0] = Math.Max(20, Math.Min(95, p[0])); p[1] = Math.Max(0, Math.Min(100, p[1])); } for (int i = Points.Count - 2; i >= 0; i--) if (Points.FindIndex(i + 1, delegate(int[] x) { return x[0] == Points[i][0]; }) >= 0) Points.RemoveAt(i); /* the last one written for a temperature is the one that counts, and sorting does not keep the order of equals */ Points.Sort(delegate(int[] a, int[] b) { return a[0].CompareTo(b[0]); }); if (Points.Count > Most) Points.RemoveRange(Most, Points.Count - Most); for (int i = 1; i < Points.Count; i++) Points[i][1] = Math.Max(Points[i][1], Points[i - 1][1]);
        }
        public string Text { get { StringBuilder b = new StringBuilder(); foreach (int[] p in Points) b.Append(b.Length > 0 ? ";" : "").Append(p[0].ToString(CultureInfo.InvariantCulture)).Append(':').Append(p[1].ToString(CultureInfo.InvariantCulture)); return b.ToString(); } }
        /// limit: the temperature the chip itself calls its limit. From three degrees below it, everything.
        public int At(double temp, int least, int limit)
        {
            if (!Any || temp <= 0) return -1; if (temp >= limit - 3) { held = temp; return 100; } if (held < 0 || temp > held || temp < held - 3) held = temp; double t = held; int v; if (t <= Points[0][0]) v = Points[0][1]; else if (t >= Points[Points.Count - 1][0]) v = Points[Points.Count - 1][1]; else { int i = 1; while (Points[i][0] < t) i++; int[] a = Points[i - 1], b = Points[i]; v = (int)Math.Round(a[1] + (b[1] - a[1]) * (t - a[0]) / (b[0] - a[0])); } return Math.Max(least, Math.Min(100, v));
        }
    }
}
