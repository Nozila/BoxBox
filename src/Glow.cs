using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BoxBox
{
    /// The bar of the agent, the part that is alive: a color for what is happening, the same ones the bands of the tyre have, a light that goes around while it works, one mark for each step and the voice moving with who speaks.
    sealed partial class Bar
    {
        readonly Border rim = new Border(), aura = new Border(), shade = new Border(); readonly Grid whole = new Grid(); readonly StackPanel trail = new StackPanel(); readonly GradientStop[] lights = new GradientStop[5]; readonly RotateTransform around = new RotateTransform(-60, .5, .5); readonly Border[] bars = new Border[4]; StackPanel voice; TextBlock mic; uint tone; string beat = "";
        bool Lives { get { return folder != null && Glide.Free; } }
        /// The shadow is a picture of its own, drawn once: what moves on the card does not make it be worked out again.
        UIElement Living(UIElement inside)
        {
            tone = skin.Accent; Color c = Face.Of(tone), none = Color.FromArgb(0, c.R, c.G, c.B); double[] at = { 0, .52, 1 }; byte[] a = { 0, 0, 255 }; LinearGradientBrush edge = new LinearGradientBrush(); edge.StartPoint = new Point(0, .5); edge.EndPoint = new Point(1, .5); edge.RelativeTransform = around; for (int i = 0; i < 3; i++) edge.GradientStops.Add(lights[i] = new GradientStop(Color.FromArgb(a[i], c.R, c.G, c.B), at[i]));
            RadialGradientBrush glow = new RadialGradientBrush(); glow.MappingMode = BrushMappingMode.Absolute; glow.Center = glow.GradientOrigin = new Point(36, 32); glow.RadiusX = 300; glow.RadiusY = 130; glow.GradientStops.Add(lights[3] = new GradientStop(Color.FromArgb(56, c.R, c.G, c.B), 0)); glow.GradientStops.Add(lights[4] = new GradientStop(none, 1)); aura.Background = glow; aura.IsHitTestVisible = rim.IsHitTestVisible = false; rim.BorderBrush = edge; rim.BorderThickness = new Thickness(1.6); rim.Margin = new Thickness(-1); trail.Orientation = Orientation.Horizontal;
            shade.Background = B(skin.Card, 1); shade.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 34, ShadowDepth = 10, Direction = 270, Opacity = .5 }; shade.CacheMode = new BitmapCache(); shade.IsHitTestVisible = false; whole.Margin = new Thickness(30, 18, 30, 42); whole.Children.Add(shade); whole.Children.Add(card); Grid all = new Grid(); all.Children.Add(aura); all.Children.Add(inside); all.Children.Add(rim); card.Child = all; return whole;
        }
        void Corners(double r) { card.CornerRadius = shade.CornerRadius = rim.CornerRadius = new CornerRadius(r); aura.CornerRadius = new CornerRadius(r - 1); }
        /// Changes the color of the moment, going through the ones in between.
        void Dye(uint to)
        {
            if (to == tone && !lights[0].HasAnimatedProperties) return; tone = to; Color c = Face.Of(to); for (int i = 0; i < lights.Length; i++) { Color x = Color.FromArgb((byte)(i == 2 ? 255 : i == 3 ? 56 : 0), c.R, c.G, c.B); if (!Lives) { lights[i].Color = x; continue; } ColorAnimation a = new ColorAnimation(x, TimeSpan.FromMilliseconds(320)); Timeline.SetDesiredFrameRate(a, 30); lights[i].BeginAnimation(GradientStop.ColorProperty, a); }
            foreach (Border b in trail.Children) b.Background = B(to, 1); if (tag != null) tag.Foreground = how == "run" || how == "ask" ? B(0xABACB6, 1) : B(to, 1);
        }
        static void Loop(IAnimatable what, DependencyProperty p, double from, double to, int ms, bool back) { DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)); a.RepeatBehavior = RepeatBehavior.Forever; a.AutoReverse = back; if (back) a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }; Timeline.SetDesiredFrameRate(a, 30); what.BeginAnimation(p, a); }
        static void Once(IAnimatable what, DependencyProperty p, double from, double to, int ms) { DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)); a.EasingFunction = new CubicEase(); Timeline.SetDesiredFrameRate(a, 60); what.BeginAnimation(p, a); }
        /// kind: "work" the light goes around and does not stop, "wait" it breathes until there is an answer, "end" goes around once and rests, "rest" the same, fainter, "" stops everything.
        void Beat(string kind)
        {
            if (kind == beat && kind != "end") return; beat = kind; double calm = kind == "work" || kind == "wait" ? 1 : kind == "end" ? .75 : .45; if (!Lives || kind == "") { around.BeginAnimation(RotateTransform.AngleProperty, null); rim.BeginAnimation(UIElement.OpacityProperty, null); aura.BeginAnimation(UIElement.OpacityProperty, null); around.Angle = -60; rim.Opacity = calm; aura.Opacity = kind == "rest" ? .7 : 1; return; }
            if (kind == "work") { Loop(around, RotateTransform.AngleProperty, -60, 300, 2600, false); Once(rim, UIElement.OpacityProperty, rim.Opacity, 1, 200); Loop(aura, UIElement.OpacityProperty, 1, .5, 1300, true); }
            else if (kind == "wait") { Once(around, RotateTransform.AngleProperty, around.Angle % 360, 90, Glide.Most); Loop(rim, UIElement.OpacityProperty, 1, .35, 1000, true); Loop(aura, UIElement.OpacityProperty, 1, .55, 1000, true); }
            else { Once(around, RotateTransform.AngleProperty, -60, 300, Glide.Most); Once(rim, UIElement.OpacityProperty, 1, calm, Glide.Most); Once(aura, UIElement.OpacityProperty, 1, kind == "end" ? .9 : .7, Glide.Most); }
        }
        /// One more step. The last mark grows into its place; the ones before it stay, fainter.
        void Mark_()
        {
            foreach (Border b in trail.Children) b.Opacity = .45; if (trail.Children.Count == 24) trail.Children.RemoveAt(0); Border n = new Border(); n.Height = 3; n.Width = 16; n.CornerRadius = new CornerRadius(1.5); n.Margin = new Thickness(0, 0, 4, 0); n.Background = B(tone, 1); trail.Children.Add(n); if (Lives) Once(n, FrameworkElement.WidthProperty, 0, 16, 260);
        }
        /// What it is doing now, from the thread of the window.
        /// Under it, why: the words of the AI or the rule that decided. The line keeps its place once it was used, so that the bar does not jump at each step.
        readonly TextBlock reason = new TextBlock(); void Now_(string s, string why) { Now_(s); if (reason.Text != (why ?? "")) reason.Text = why ?? ""; reason.Visibility = !string.IsNullOrEmpty(why) ? Visibility.Visible : reason.Visibility == Visibility.Collapsed ? Visibility.Collapsed : Visibility.Hidden; }
        void Now_(string s) { if (s != shownStep) { if (s != Lang.T("Pensando") && how == "run") Mark_(); if (Lives) Glide.Swap(line, 0); } shownStep = s; line.Text = s; if (how == "run") face.Mood = Temper.Switched ? Mood.Switching : Temper.Working(s, runner != null && then_.Count > 0); }
        /// While the microphone is open the button becomes the voice.
        void Voice_(bool open, float level)
        {
            if (voice == null) { mic = new TextBlock(); mic.Text = "\uE720"; voice = new StackPanel(); voice.Orientation = Orientation.Horizontal; voice.Height = 18; for (int i = 0; i < bars.Length; i++) { bars[i] = new Border(); bars[i].Width = 2.6; bars[i].Height = 4; bars[i].CornerRadius = new CornerRadius(1.3); bars[i].Margin = new Thickness(1.1, 0, 1.1, 0); bars[i].VerticalAlignment = VerticalAlignment.Center; bars[i].Background = B(0x141518, 1); voice.Children.Add(bars[i]); } }
            if (open != (talk.Content == voice)) { talk.Content = open ? (object)voice : mic; talk.Background = open ? B(0xFFFFFF, 1) : B(0xFFFFFF, .1); talk.Foreground = B(0xF5F5F7, 1); Dye(open ? 0xFFFFFF : Tone_()); if (Lives && open) Loop(aura, UIElement.OpacityProperty, 1, .5, 900, true); else if (!open) { string was = beat; beat = "?"; Beat(was); } } if (!open) return;
            double[] part = { .55, 1, .8, .45 }; double loud = Math.Min(1, level); int tick = Environment.TickCount / 90; for (int i = 0; i < bars.Length; i++) { double h = 4 + 14 * loud * part[(i + tick) % 4]; if (Lives) { DoubleAnimation a = new DoubleAnimation(h, TimeSpan.FromMilliseconds(90)); bars[i].BeginAnimation(FrameworkElement.HeightProperty, a); } else bars[i].Height = h; }
        }
        bool sorry; // the end was not what was asked for
        uint Tone_() { return how == "done" ? sorry ? skin.Hot : skin.Band(Mood.Better) : how != "ask" && how != "run" && answer != null ? skin.Hot : skin.Accent; }
    }
}
