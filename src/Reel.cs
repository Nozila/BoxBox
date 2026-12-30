using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BoxBox
{
    /// The part of the panel that comes and goes, a warning or what the assistant says, opens and closes instead of jumping. The same thing in the game and in the preview, so that one shows what the other does.
    internal sealed class Unfold
    {
        Stats kept; double open; bool wanted, began; public bool Moving { get { return began && open != (wanted ? 1 : 0); } }
        /// A new reading. still: show it as it is, because it has just appeared.
        public void Take(Config c, Stats s, bool still) { bool tall = Overlay.Tall(c, s); if (tall || kept == null || !Moving && open == 0) kept = s; now = s; wanted = tall; if (still || !began) { began = true; open = tall ? 1 : 0; } }
        Stats now; public void Step() { open = wanted ? Math.Min(1, open + .17) : Math.Max(0, open - .22); }
        /// While it closes, what was written stays there until it is gone.
        public Stats Shown { get { return wanted || open == 0 ? now : kept; } } public double Open { get { double x = 1 - open; return 1 - x * x * x; } }
    }

    /// The window, preview of the overlay: the last match that was measured goes by again, second by second, over a picture that moves.
    sealed partial class Ui
    {
        readonly DispatcherTimer reel = new DispatcherTimer(), sheet = new DispatcherTimer(), road = new DispatcherTimer(); readonly Unfold fold = new Unfold(); Border[] scenes; bool painted; double reelAt = -1, rolled, phase; Watcher eyes; string reelFrom; Stats reelNow; DateTime reelClock;
        void WireReel(params Border[] where)
        {
            scenes = where; reel.Tick += delegate { if (!Rolling()) { Cut(); return; } reel.Interval = TimeSpan.FromSeconds(Math.Max(1, H.Every)); if (!dragging) { Wind(); Stage(); } }; sheet.Interval = TimeSpan.FromMilliseconds(30); sheet.Tick += delegate { fold.Step(); if (!fold.Moving) sheet.Stop(); if (page == "hud") Unroll(); };
            road.Interval = TimeSpan.FromMilliseconds(50); road.Tick += delegate { if (!Rolling()) { Cut(); return; } phase = (phase + .045) % 1; Brush b = Track(phase); foreach (Border x in scenes) x.Background = b; };
        }
        bool Rolling() { return page == "hud" && Window.IsVisible && Window.WindowState != WindowState.Minimized && !(last.Game != null && last.Fps > 0); } // with a game open the numbers are its own, and nothing is spent on scenery
        /// Starts when the page opens. Whoever turned the animations of Windows off sees the panel change, and nothing else moving.
        void Roll()
        {
            if (example || reel.IsEnabled || !Rolling()) return; reel.Interval = TimeSpan.FromSeconds(1); reel.Start(); if (!SystemParameters.ClientAreaAnimation) return; if (painted) { road.Start(); return; }
            foreach (Border x in scenes) { ImageBrush b = x.Background as ImageBrush; if (b == null) continue; ScaleTransform z = new ScaleTransform(1, 1, .5, .5); TranslateTransform m = new TranslateTransform(); TransformGroup g = new TransformGroup(); g.Children.Add(z); g.Children.Add(m); b.RelativeTransform = g; Glide_(z, ScaleTransform.ScaleXProperty, 1.03, 1.14, 9); Glide_(z, ScaleTransform.ScaleYProperty, 1.03, 1.14, 9); Glide_(m, TranslateTransform.XProperty, -.015, .02, 13); }
        }
        static void Glide_(Animatable what, DependencyProperty p, double from, double to, double seconds) { DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)); a.AutoReverse = true; a.RepeatBehavior = RepeatBehavior.Forever; a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }; Timeline.SetDesiredFrameRate(a, 30); what.BeginAnimation(p, a); }
        /// Out of sight, nothing runs.
        void Cut() { reel.Stop(); road.Stop(); sheet.Stop(); foreach (Border x in scenes) { ImageBrush b = x.Background as ImageBrush; TransformGroup g = b == null ? null : b.RelativeTransform as TransformGroup; if (g == null || b.IsFrozen) continue; ((ScaleTransform)g.Children[0]).BeginAnimation(ScaleTransform.ScaleXProperty, null); ((ScaleTransform)g.Children[0]).BeginAnimation(ScaleTransform.ScaleYProperty, null); ((TranslateTransform)g.Children[1]).BeginAnimation(TranslateTransform.XProperty, null); b.RelativeTransform = null; } }

        Session Played_() { return book.Sessions.Find(delegate(Session x) { List<Moment> l; return x.Fps > 0 && book.Moments.TryGetValue(x.Id ?? "", out l) && l.Count > 12; }); }
        /// One more second of the match. At the end the summary stays for a while, and it begins again.
        void Wind()
        {
            double step = Math.Max(1, H.Every); if (rolled > 0) { rolled -= step; if (rolled > 0) return; reelAt = -1; } Session q = Played_(); string of = q == null ? null : q.Id; if (of != reelOf) { reelOf = of; reelAt = -1; } /* a match ended meanwhile, or the first one arrived: its own seconds, from the beginning */ double from = 0, end = Demo_; if (q != null) { List<Moment> m = book.Moments[q.Id]; from = m[Math.Min(8, m.Count - 1)].At; end = m[m.Count - 1].At; }
            if (reelAt < 0) { reelAt = from; reelClock = new DateTime(2026, 1, 1); eyes = new Watcher(); eyes.Clock = delegate { return reelClock; }; } else { reelAt += step; reelClock = reelClock.AddSeconds(step); } if (reelAt > end) { if (q == null) { reelAt = -1; Wind(); return; } rolled = 6; reelNow = Before(out reelFrom, -1); return; } reelNow = q == null ? Demo(reelAt) : Before(out reelFrom, reelAt); eyes.Add(reelNow);
        }
        const double Demo_ = 75; string reelOf;
        /// For who has not played yet: numbers made up to show the panel at work, and the page says so.
        internal static Stats Demo(double t)
        {
            Func<double, Stats> at = delegate(double x) { double heavy = Math.Max(0, Math.Min(1, Math.Min((x - 22) / 8, (58 - x) / 8))), wave = Math.Sin(x * .7) * .5 + Math.Sin(x * 1.9 + 1) * .5; Stats z = new Stats(); z.Fps = 118 - 52 * heavy + wave * 5; z.GpuUse = Math.Min(100, 74 + 25 * heavy + wave * 2); z.GpuTemp = 66 + 17 * heavy + wave; z.CpuTemp = 71 + 9 * heavy + wave * 2; z.CpuUse = 42 + 15 * heavy + wave * 6; z.Core = Math.Min(100, 63 + 14 * heavy + wave * 8); return z; };
            Stats s = at(t); s.Game = "demo.exe"; s.Key = "demo"; s.Name = Lang.T("Demonstração"); s.Played = 1800 + (int)t; s.Low = s.Fps * .72; s.CpuMhz = 3900 - s.CpuTemp * 6; s.CpuWatts = 24 + s.CpuUse * .25; s.GpuMhz = 2100 - s.GpuTemp * 3; s.GpuWatts = 18 + s.GpuUse * .4; s.FanCpu = 3200 + (int)(s.CpuTemp * 18); s.FanGpu = 3000 + (int)(s.GpuTemp * 20); s.TotalGb = 16; s.FreeGb = 6.2 - t * .01; s.VideoTotal = 8; s.VideoUsed = 5.1 + t * .012; s.Hz = 144; s.Ceiling = 95; s.Stutters = (int)(t / 19); s.Cores = new int[16]; for (int i = 0; i < 16; i++) s.Cores[i] = (int)Math.Max(4, Math.Min(98, s.Core * (.45 + .55 * Math.Abs(Math.Sin(i * 1.7 + t * .5))))); s.Cores[0] = (int)s.Core;
            List<int> usual = new List<int>(), peak = new List<int>(); for (int i = 119; i >= 0; i--) { double v = 10000 / at(Math.Max(0, t - i)).Fps; usual.Add((int)v); peak.Add((int)(v * ((int)(t - i) % 19 == 0 && t - i > 0 ? 3 : 1.2))); } s.Usual = usual.ToArray(); s.Peaks = peak.ToArray(); s.Worst = s.Peaks[119] / 10.0; return s;
        }
    }
}
