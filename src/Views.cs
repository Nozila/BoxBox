using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// How long each frame took over the last minutes. A smooth game is a flat line; every stutter is a spike.
    public sealed class Trace : FrameworkElement
    {
        public Trace() { Glide.Reveal(this); }
        int[] usual = new int[0], peaks = new int[0];
        public void Set(int[] u, int[] p) { usual = u ?? new int[0]; peaks = p ?? new int[0]; if (peaks.Length != usual.Length) peaks = usual; InvalidateVisual(); }
        Brush Color(string n) { return TryFindResource(n) as Brush ?? Brushes.Gray; }
        FormattedText Words(string s) { return new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 13, Color("SoftText"), VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        /// Is there room for one more label at this height? The most looked at come first, and one that would touch them is left out.
        internal static bool Room(List<double> said, double at, double high) { foreach (double y in said) if (Math.Abs(y - at) < high) return false; said.Add(at); return true; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth - 60, h = ActualHeight; if (w < 20 || h < 20) return; int n = usual.Length; List<int> sorted = new List<int>(usual); sorted.Sort(); double middle = n == 0 ? 167 : sorted[n / 2], high = 0; List<int> tops = new List<int>(peaks); tops.Sort(); if (n > 0) high = tops[(int)((n - 1) * .97)];
            double top = Math.Max(Math.Max(130, Math.Min(400, middle * 4)), Math.Min(1500, Math.Max(middle * 2.2, high * 1.15))); Func<double, double> y = delegate(double v) { return h - 2 - Math.Min(1, v / top) * (h - 6); };
            Pen grid = new Pen(Color("Line"), 1); List<double> said = new List<double>(); foreach (int fps in new int[] { 60, 30, 15, 120, 240 }) { double at = Math.Round(y(10000.0 / fps)) + .5; if (10000.0 / fps > top * .97 || fps == 120 && top > 700 || fps == 240 && top > 280) continue; d.DrawLine(grid, new Point(0, at), new Point(w, at)); FormattedText t = Words(fps + " FPS"); if (!Room(said, at, t.Height)) continue; d.DrawText(t, new Point(w + 60 - t.Width, at - t.Height / 2)); }
            if (n < 2) return; double step = w / (Math.Max(n, 60) - 1), left = w - (n - 1) * step; StreamGeometry line = new StreamGeometry(), area = new StreamGeometry();
            using (StreamGeometryContext g = line.Open()) using (StreamGeometryContext a = area.Open()) { a.BeginFigure(new Point(left, h), true, true); for (int i = 0; i < n; i++) { Point p = new Point(left + i * step, y(usual[i])); if (i == 0) g.BeginFigure(p, false, false); else g.LineTo(p, true, true); a.LineTo(p, false, false); } a.LineTo(new Point(w, h), false, false); }
            d.PushOpacity(.13); d.DrawGeometry(Color("Text"), null, area); d.Pop(); Pen spike = new Pen(Color("Hot"), Math.Max(1.6, Math.Min(3, step * .5))); spike.StartLineCap = spike.EndLineCap = PenLineCap.Round;
            for (int i = 0; i < n; i++) if (peaks[i] > 250 && peaks[i] > usual[i] * 1.9) d.DrawLine(spike, new Point(left + i * step, y(usual[i])), new Point(left + i * step, y(peaks[i])));
            Pen main = new Pen(Color("Text"), 2); main.LineJoin = PenLineJoin.Round; main.StartLineCap = main.EndLineCap = PenLineCap.Round; d.DrawGeometry(null, main, line);
        }
    }

    /// The heat both chips share, split by who is making it.
    public sealed class HeatRing : FrameworkElement
    {
        double share = .5; bool known;
        public void Set(double cpu, bool real) { if (Math.Abs(cpu - share) < .004 && real == known) return; share = cpu; known = real; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            const double thick = 9, gap = 12; double r = Math.Min(ActualWidth, ActualHeight) / 2 - thick / 2 - 1; Point c = new Point(ActualWidth / 2, ActualHeight / 2); if (r < 10) return; d.DrawEllipse(null, new Pen(TryFindResource("Fill") as Brush, thick), c, r, r); d.PushOpacity(known ? 1 : .35);
            double cpu = Math.Max(24, Math.Min(336, 360 * share)); Arc(d, c, r, 180 - cpu / 2 + gap / 2 + 90, cpu - gap, "Cpu", thick); Arc(d, c, r, cpu / 2 - 180 + gap / 2 + 90 + 180 - 180, 360 - cpu - gap, "Gpu", thick); d.Pop();
        }
        /// Angles run clockwise from the top. The processor is on the left, like its numbers.
        void Arc(DrawingContext d, Point c, double r, double from, double sweep, string color, double thick)
        {
            Func<double, Point> at = delegate(double a) { a = a * Math.PI / 180; return new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)); }; Pen p = new Pen(TryFindResource(color) as Brush, thick); p.StartLineCap = p.EndLineCap = PenLineCap.Round;
            PathFigure f = new PathFigure(); f.StartPoint = at(from); f.Segments.Add(new ArcSegment(at(from + sweep), new Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true)); PathGeometry g = new PathGeometry(); g.Figures.Add(f); d.DrawGeometry(null, p, g);
        }
    }

    /// Where the graphics chip is between a normal temperature and the one at which NVIDIA says it switches itself off.
    public sealed class Thermal : FrameworkElement
    {
        double now = -1, limit = Usage.Limit, shut = Usage.Danger; const double From = 45, To = 95;
        public void Set(double t, double l, double s) { if (t == now && l == limit && s == shut) return; now = t; limit = l; shut = s; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth; if (w < 50) return; const double top = 4, high = 10; Func<double, double> x = delegate(double t) { return Math.Round(w * Math.Max(0, Math.Min(1, (t - From) / (To - From)))); }; Func<string, Brush> c = delegate(string n) { return TryFindResource(n) as Brush; }; Rect all = new Rect(0, top, w, high);
            d.PushClip(new RectangleGeometry(all, 5, 5)); d.DrawRectangle(c("Track"), null, all); d.PushOpacity(.55); d.DrawRectangle(c("Hot"), null, new Rect(x(limit), top, x(shut) - x(limit), high)); d.DrawRectangle(c("Bad"), null, new Rect(x(shut), top, w - x(shut), high)); d.Pop(); if (now > 0) d.DrawRectangle(c(now >= shut ? "Bad" : now >= limit ? "Hot" : "Gpu"), null, new Rect(0, top, x(now), high)); d.Pop();
            if (now > 0) { double at = Math.Max(5, Math.Min(w - 5, x(now))); d.DrawRoundedRectangle(c("Text"), new Pen(c("Card"), 3), new Rect(at - 4, 0, 8, high + 8), 4, 4); }
            double used = 0; Action<double, string, bool> say = delegate(double t, string s, bool before) { FormattedText f = new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 13, c("SoftText"), VisualTreeHelper.GetDpi(this).PixelsPerDip); double at = x(t); d.DrawRectangle(c("SoftText"), null, new Rect(at, top + high + 6, 1, 8)); double from = before ? Math.Max(0, at - f.Width) : Math.Min(at, w - f.Width); bool low = from < used + 12; used = from + f.Width; d.DrawText(f, new Point(from, top + high + 17 + (low && !before ? 17 : 0))); }; // in a narrow card the second one goes under the first
            say(limit, limit.ToString("0") + Lang.T(" °C, limite de uso normal"), true); say(shut, shut.ToString("0") + Lang.T(" °C, prevê desligar"), false);
        }
    }

    /// Everything the tray process has written down, read by the window.
    sealed class Book
    {
        public int Pulled; public Ground Ground; public Dictionary<string, List<Weighed>> Weighed = new Dictionary<string, List<Weighed>>(); public List<Attempt> Attempts = new List<Attempt>(); internal Happenings.Shelf_ Facts_ = new Happenings.Shelf_(); internal Crash.Shelf_ Crashes = new Crash.Shelf_(); internal List<Match_> Runs = new List<Match_>(); List<string> trail = new List<string>(); DateTime alive; public List<Suspect> Suspects = new List<Suspect>(); public Tamer.State Tune; public List<Failure> Failures = new List<Failure>(); public List<Session> Sessions = new List<Session>(); public List<Test> Tests = new List<Test>(); public Dictionary<string, GameInfo> Games = new Dictionary<string, GameInfo>(); public Dictionary<string, Learner.Notes> Learned = new Dictionary<string, Learner.Notes>(); public Dictionary<string, List<Moment>> Moments = new Dictionary<string, List<Moment>>(); public List<Insight> Insights = new List<Insight>(); public List<Change> Changes = new List<Change>(); public Usage Usage = new Usage(); public Diagnosis Diagnosis = new Diagnosis(); public Forecast.State Forecast = null; public Dictionary<string, List<List<Moment>>> Played = new Dictionary<string, List<List<Moment>>>(); public Dictionary<string, Report> Reports = new Dictionary<string, Report>(); public Dictionary<string, string> Part = new Dictionary<string, string>(); public Facts Facts = new Facts(); public Dictionary<string, GameFile> Options = new Dictionary<string, GameFile>(); public Dictionary<string, Advice> Advice = new Dictionary<string, Advice>(); public Dictionary<string, int> Limits = new Dictionary<string, int>(); // Played: matches of each game, newest first; Limits: frame limit set in the driver
        internal static readonly string[] Files = { "falhas.json", "partidas.json", "jogos.json", "aprendido.json", "mudancas.json", "uso.json", "previsao.json", "termostato.json", Happenings.Name, Proving.Name, Crash.Name };
        public static long Stamp(string folder) { long t = 0; foreach (string f in Files) { string p = Path.Combine(folder, f); if (File.Exists(p)) t = t * 31 + File.GetLastWriteTimeUtc(p).Ticks; } string tests = Path.Combine(folder, "testes"); if (Directory.Exists(tests)) t = t * 31 + Directory.GetLastWriteTimeUtc(tests).Ticks; return t; }
        public static Book Open(string folder) { return Open(folder, null); }
        /// added: what the person said that is a game, even when its store says that it is a program.
        public static Book Open(string folder, IList<string> added)
        {
            Book b = new Book(); b.Crashes = Crash.Load(folder); foreach (Failure f in BoxBox.Failures.All(Path.Combine(folder, Files[0]))) if (Crash.Replaced(b.Crashes, f)) continue; else if (!f.Out) b.Failures.Add(f); else if ((DateTime.Now - f.When).TotalDays <= 30) b.Pulled++; b.Sessions = Session.Load(Path.Combine(folder, Files[1])); b.Games = Shelf.Read(Path.Combine(folder, Files[2])); HashSet<string> off = Arbiter.Sift(b.Games, added, Arbiter.Program); b.Sessions.RemoveAll(delegate(Session x) { return x.Id != null && off.Contains(x.Id); }); /* the files keep them */ b.Learned = Learner.Load(Path.Combine(folder, Files[3])); b.Changes = BoxBox.Changes.Load(Path.Combine(folder, Files[4])); b.Usage = BoxBox.Usage.Load(Path.Combine(folder, Files[5])); b.Forecast = BoxBox.Forecast.Load(Path.Combine(folder, Files[6])); b.trail = Trail.Read(folder); b.alive = Trail.Last(folder); b.Suspects = Suspect.Find(b.trail, b.alive, b.Failures); Cross.Name(b.Suspects, b.Games); b.Tune = Tamer.Load(Path.Combine(folder, Files[7])); b.Facts_ = Happenings.Load(folder); b.Attempts = Proving.Load(folder);
            b.Tests = Test.Load(Path.Combine(folder, "testes")); string past = Path.Combine(folder, "historico"); if (Directory.Exists(past)) { List<string> all = new List<string>(Directory.GetFiles(past, "*.csv")); all.Sort(StringComparer.OrdinalIgnoreCase); all.Reverse(); foreach (string f in all) { DateTime t; string k; if (!Recorder.Split(f, out t, out k) || off.Contains(k)) continue; List<Moment> m; if (!b.Moments.TryGetValue(k, out m)) b.Moments[k] = m = new List<Moment>(); if (m.Count > 15000) continue; string name = Path.GetFileName(f); Session s = b.Sessions.Find(delegate(Session x) { return x.File == name; }); List<Moment> one = Recorder.Read(f); b.Runs.Add(new Match_ { From = t, Key = k, Moments = one }); m.InsertRange(0, one); List<List<Moment>> of; if (!b.Played.TryGetValue(k, out of)) { b.Played[k] = of = new List<List<Moment>>(); b.Part[k] = s == null ? null : s.Part; } if (s == null || s.Part == b.Part[k]) of.Add(one); if (s != null) Analyst.Recount(s, one); // the campaign and the online part are different programs with different settings: only the last one played is studied
                    } }
            foreach (string k in b.Games.Keys) { GameInfo g = b.Games[k]; string part; if (g == null || g.Path == null) continue; b.Part.TryGetValue(k, out part); GameFile f = GameFile.Read(g.Path, part); if (f != null) b.Options[k] = f; int[] screen = Modes.Now(); Option size = f == null ? null : f.Get("res"); if (size != null) { string[] wh = size.Now.Split(' '); screen = new int[] { int.Parse(wh[0]), int.Parse(wh[2]) }; } Advice a = BoxBox.Advice.For(g.Path, screen[0], screen[1]); if (a != null) b.Advice[k] = a; if (!b.Played.ContainsKey(k)) continue; Dictionary<uint, uint> d = DriverProfile.Read(g.Path); uint v; if (d != null && d.TryGetValue(DriverProfile.Limit, out v)) b.Limits[k] = (int)v; }
            b.Facts.Hz = Watcher.Fastest(); b.Facts.VideoTotal = Checkup.VideoMemory(); b.Facts.Laptop = WindowsPower.Portable; b.Facts.Fans = Machine.Known;
            b.Think(DateTime.Now); if (Proving.Settle(b.Attempts, b.Ground, b.Weighed)) Proving.Save(folder, b.Attempts); return b;
        }
        public void Think(DateTime now) { Insights = BoxBox.Insights.Find(Failures, Sessions, Moments, Learned, Games, now); Diagnosis = BoxBox.Diagnosis.Make(Failures, Usage.With(Sessions), Changes, now, Suspects); Ground = Ground.Of(Facts_, trail, alive, Failures, Changes, Sessions, Runs, Games, now); Ground.Suspects = Suspects; Ground.Laptop = WindowsPower.Portable; Ground.Folds = Chassis.Now.Folds; Ground.Nvidia = DriverProfile.Present; Cross.Add(Diagnosis, trail, alive, Failures, Sessions, Changes, Games, now, Ground); Crash.Add(Diagnosis, Crashes, trail, alive, Games, now); Weighed = Proving.WeighAll(Ground); Report(null); }
        /// goals: what the player asked for in each game, may be null.
        public void Report(Func<string, int> goals)
        {
            Facts.Best = Facts.BestOf(Moments.Values, Usage); Reports.Clear(); foreach (KeyValuePair<string, List<List<Moment>>> p in Played) { GameFile f; int limit; GameInfo g; Options.TryGetValue(p.Key, out f); Limits.TryGetValue(p.Key, out limit); string name = Games.TryGetValue(p.Key, out g) && g != null ? g.Name : p.Key; Reports[p.Key] = Analyst.Make(p.Key, name, p.Value, Facts, f, Tests.FindAll(delegate(Test t) { return t.Key == p.Key; }), goals == null ? 0 : goals(p.Key), limit); }
        }
    }
}
