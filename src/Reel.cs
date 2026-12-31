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

    /// The window, preview of the overlay: one minute of an invented match goes by, second by second, in the panels to choose from and over the picture, all of them at the same second.
    sealed partial class Ui
    {
        internal static int HudAt = 26; // the second that shows where nothing may move
        readonly DispatcherTimer reel = new DispatcherTimer(), sheet = new DispatcherTimer(), road = new DispatcherTimer(); readonly Unfold fold = new Unfold(); Border[] scenes; bool painted, hudLive; int reelAt = -1; double phase;
        void WireReel(params Border[] where)
        {
            scenes = where; reel.Tick += delegate { if (!Rolling()) { Cut(); return; } reel.Interval = TimeSpan.FromSeconds(Math.Max(1, H.Every)); if (!dragging && InSight_(null)) { reelAt += Math.Max(1, H.Every); Stage(); } }; sheet.Interval = TimeSpan.FromMilliseconds(30); sheet.Tick += delegate { bool here = page == "hud", more = false; if (fold.Moving) { fold.Step(); more = fold.Moving; if (here) Unroll(); } foreach (Wall_ w in walls) if (w.Fold.Moving) { w.Fold.Step(); more |= w.Fold.Moving; if (here) Hang_(w); } if (!more) sheet.Stop(); };
            road.Interval = TimeSpan.FromMilliseconds(50); road.Tick += delegate { if (!Rolling()) { Cut(); return; } if (!InSight_(null)) return; phase = (phase + .045) % 1; Brush b = Track(phase); foreach (Border x in scenes) if (InSight_(x)) x.Background = b; };
        }
        /// A game is open and counted: the numbers of the picture are its own.
        bool Raced_ { get { return last.Game != null && last.Fps > 0; } }
        /// Nothing runs in another page, with the window out of sight or covered, with a game open, or for who asked for less movement.
        /// Whether this picture is in the part of the page that is being looked at. null: any of them. The road is painted twenty times a second, and nobody should pay for one that was scrolled away.
        bool InSight_(FrameworkElement one)
        {
            ScrollViewer all = Get<ScrollViewer>("HudPage"); Rect seen = new Rect(0, 0, all.ActualWidth, all.ActualHeight); foreach (Border x in scenes) { if (one != null && x != one || !x.IsVisible) continue; try { if (x.TransformToAncestor(all).TransformBounds(new Rect(0, 0, x.ActualWidth, x.ActualHeight)).IntersectsWith(seen)) return true; } catch (InvalidOperationException) { } } return false;
        }
        bool Rolling() { return page == "hud" && Window.IsVisible && Window.WindowState != WindowState.Minimized && !Raced_ && Glide.On; }
        /// Starts when the page opens, and again when what had stopped it is over.
        void Roll()
        {
            if (example || reel.IsEnabled || !Rolling()) return; reel.Interval = TimeSpan.FromSeconds(1); reel.Start(); if (painted) { road.Start(); return; }
            foreach (Border x in scenes) { ImageBrush b = x.Background as ImageBrush; if (b == null) continue; ScaleTransform z = new ScaleTransform(1, 1, .5, .5); TranslateTransform m = new TranslateTransform(); TransformGroup g = new TransformGroup(); g.Children.Add(z); g.Children.Add(m); b.RelativeTransform = g; Glide_(z, ScaleTransform.ScaleXProperty, 1.03, 1.14, 9); Glide_(z, ScaleTransform.ScaleYProperty, 1.03, 1.14, 9); Glide_(m, TranslateTransform.XProperty, -.015, .02, 13); }
        }
        /// Once a second while the page is open: with a game, its numbers; without one, only looks whether the example may go on.
        void HudTick_() { bool now = Raced_; if (now || now != hudLive) Stage(); else Roll(); hudLive = now; }
        static void Glide_(Animatable what, DependencyProperty p, double from, double to, double seconds) { DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)); a.AutoReverse = true; a.RepeatBehavior = RepeatBehavior.Forever; a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }; Timeline.SetDesiredFrameRate(a, 30); what.BeginAnimation(p, a); }
        /// Out of sight, nothing runs.
        void Cut() { reel.Stop(); road.Stop(); sheet.Stop(); foreach (Border x in scenes) { ImageBrush b = x.Background as ImageBrush; TransformGroup g = b == null ? null : b.RelativeTransform as TransformGroup; if (g == null || b.IsFrozen) continue; ((ScaleTransform)g.Children[0]).BeginAnimation(ScaleTransform.ScaleXProperty, null); ((ScaleTransform)g.Children[0]).BeginAnimation(ScaleTransform.ScaleYProperty, null); ((TranslateTransform)g.Children[1]).BeginAnimation(TranslateTransform.XProperty, null); b.RelativeTransform = null; } }
    }
}
