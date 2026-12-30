using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// How many frames of the game the recorder takes, measured while the game is being played. It cannot be asked of the chip, and a minute with against a minute without would compare two different places of the game. So it changes side every few seconds, all the pictures against half of them, in an order that a scene getting heavier cannot fool, and stops as soon as the answer is clear.
    public sealed class Trial
    {
        public const int Fewest = 12, Most = 60; public const double Fair = 3; /* percent of the frames that recording may take */ const int Long = 4000, Warm = 1200, Gap = 5000; static readonly bool[] Order = { false, true, true, false, true, false, false, true };
        readonly List<double> all = new List<double>(); int block, n; double sum, before; long from = -1, last; public double Lost { get; private set; } public double Margin { get; private set; } public bool Done { get; private set; } public int Pairs { get { return all.Count; } }
        /// Should half of the pictures be left out now?
        public bool Light { get { return !Done && Order[block % Order.Length]; } }
        public bool Dear { get { return Done && Lost - Margin > Fair; } }
        public void Clear() { all.Clear(); block = 0; Done = false; Lost = Margin = 0; from = -1; }
        /// Something got in the way: these seconds do not count, and the pair begins again.
        public void Break() { from = -1; block -= block % 2; }
        public void Add(double fps, long ms)
        {
            if (Done || fps <= 0) return; if (from >= 0 && ms - last > Gap) Break(); last = ms; if (from < 0) { from = ms; n = 0; sum = 0; return; } if (ms - from < Warm) return; /* still counts frames from the other side */ n++; sum += Math.Log(fps); if (ms - from < Long || n < 2) return;
            double now = sum / n; bool light = Light; if (block % 2 == 0) before = now; else all.Add(light ? now - before : before - now); block++; from = ms; n = 0; sum = 0; if (block % 2 == 0 && all.Count >= Fewest && all.Count % 4 == 0) Judge();
        }
        /// The middle of the pairs, without the fifth at each end: a door that opens or an explosion makes one pair that says nothing. The margin is wide on purpose, because the answer is looked at many times.
        void Judge()
        {
            List<double> s = new List<double>(all); s.Sort(); int g = s.Count / 5, left = s.Count - 2 * g; double mid = 0; for (int i = g; i < s.Count - g; i++) mid += s[i] / left; double low = s[g], high = s[s.Count - g - 1], mean = 0, wide = 0; foreach (double d in s) mean += Math.Max(low, Math.Min(high, d)) / s.Count; foreach (double d in s) wide += Math.Pow(Math.Max(low, Math.Min(high, d)) - mean, 2); double off = 3 * Math.Sqrt(wide / (s.Count - 1)) / (.6 * Math.Sqrt(s.Count));
            Lost = 100 * (1 - Math.Exp(-2 * mid)); Margin = 200 * off; Done = Margin <= 1.5 || Lost - Margin > Fair || Lost + Margin < Fair || all.Count >= Most; // half of the pictures is half of the work, so the whole is twice the difference
        }
        public static string Say(double lost, double margin)
        {
            CultureInfo c = Lang.Culture; if (lost - margin <= 0) return string.Format(Lang.T("Menos de {0}% dos quadros do jogo, medido com a repetição ligada."), Math.Max(1, Math.Ceiling(lost + margin)).ToString("0", c)); return string.Format(Lang.T("Entre {0}% e {1}% dos quadros do jogo, medido com a repetição ligada."), Math.Floor(lost - margin).ToString("0", c), Math.Ceiling(lost + margin).ToString("0", c));
        }
    }

    /// What was measured in one game, with one screen, one chip and one set of choices.
    public sealed class EaseNote { public string Key; public int Ease; public bool Measured, Late; public double Lost, Margin, Was; public DateTime When; /* Was: what it cost before it got lighter; Late: the chip was not keeping up */ }
    /// The notes, in a file of their own. After a month they are not trusted anymore: the game and the driver change.
    public sealed class EaseBook
    {
        readonly string file; readonly List<EaseNote> all = new List<EaseNote>(); const int Many = 200; public const int Days = 30;
        public EaseBook(string file)
        {
            this.file = file; try { if (file != null && File.Exists(file)) foreach (string l in File.ReadAllLines(file, Encoding.UTF8)) { string[] w = l.Split('\t'); long when; double a, b, c; int e, how; if (w.Length != 7 || !int.TryParse(w[1], out e) || !int.TryParse(w[2], out how) || !Number(w[3], out a) || !Number(w[4], out b) || !Number(w[5], out c) || !long.TryParse(w[6], out when) || when < 0 || when > DateTime.MaxValue.Ticks || e < 0 || e > TapePlan.Lightest) continue; all.Add(new EaseNote { Key = w[0], Ease = e, Measured = (how & 1) != 0, Late = (how & 2) != 0, Lost = a, Margin = b, Was = c, When = new DateTime(when) }); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static bool Number(string s, out double v) { return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v); }
        public EaseNote Find(string key, DateTime now) { key = Plain(key); lock (all) { EaseNote e = all.Find(delegate(EaseNote o) { return o.Key == key; }); if (e != null && (now - e.When).TotalDays < Days && now >= e.When) return e; if (e != null) all.Remove(e); return new EaseNote { Key = key, When = now }; } }
        static string Plain(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
        public void Put(EaseNote e)
        {
            lock (all) { all.Remove(e); all.Add(e); if (all.Count > Many) all.RemoveRange(0, all.Count - Many); if (file == null) return; StringBuilder b = new StringBuilder(); CultureInfo c = CultureInfo.InvariantCulture; foreach (EaseNote o in all) b.Append(o.Key).Append('\t').Append(o.Ease).Append('\t').Append((o.Measured ? 1 : 0) | (o.Late ? 2 : 0)).Append('\t').Append(o.Lost.ToString("0.00", c)).Append('\t').Append(o.Margin.ToString("0.00", c)).Append('\t').Append(o.Was.ToString("0.00", c)).Append('\t').Append(o.When.Ticks).Append("\r\n"); try { File.WriteAllText(file, b.ToString(), Encoding.UTF8); } catch (IOException) { } catch (UnauthorizedAccessException) { } } // without the file it only measures again next time
        }
    }
}
