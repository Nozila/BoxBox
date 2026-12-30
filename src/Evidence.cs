using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// The last days, one block for each, with a taller mark where something fell.
    public sealed class Tally : FrameworkElement
    {
        int[] days = new int[0]; public void Set(int[] of) { days = of ?? new int[0]; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; int n = days.Length; if (n == 0 || w < n * 2) return; double step = w / n, wide = Math.Max(1, step - 3); Brush off = TryFindResource("Track") as Brush, on = TryFindResource("Hot") as Brush; const double block = 9;
            for (int i = 0; i < n; i++) { double x = i * step; d.DrawRoundedRectangle(off, null, new Rect(x, h - 5, wide, 5), 2, 2); int many = Math.Min(days[i], (int)((h - 8) / (block + 2))); for (int k = 0; k < many; k++) d.DrawRoundedRectangle(on, null, new Rect(x, h - 8 - (k + 1) * (block + 2) + 2, wide, block), 2, 2); }
        }
    }
    /// Seven days in a line, with the stretch in which one thing lasted. A short one is still wide enough to be seen.
    public sealed class Stretch_ : FrameworkElement
    {
        double from, to; bool left; public void Set(double begin, double end, bool open) { from = begin; to = end; left = open; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 40) return; Brush off = TryFindResource("Track") as Brush, on = TryFindResource(left ? "Hot" : "Text") as Brush; double day = w / 7; for (int i = 0; i < 7; i++) d.DrawRoundedRectangle(off, null, new Rect(i * day, h / 2 - 2, day - 4, 4), 2, 2);
            double a = Math.Max(0, Math.Min(1, from / 7)) * w, b = Math.Max(0, Math.Min(1, to / 7)) * w, wide = Math.Max(8, b - a); a = Math.Min(a, w - wide); d.DrawRoundedRectangle(on, null, new Rect(a, h / 2 - 6, wide, 12), 4, 4);
        }
    }

    /// The window: what was measured, drawn beside the words that say it. A warning or an advice never stands on words alone when there is a number under it.
    sealed partial class Ui
    {
        /// How many falls there were in each of the last 30 days, the oldest first.
        internal static int[] Month_(List<Failure> all, Predicate<Failure> which, DateTime now) { int[] n = new int[30]; foreach (Failure f in all) { if (!which(f) || f.When > now || (now - f.When).TotalDays > 30) continue; int at = 29 - (int)(now.Date - f.When.Date).TotalDays; n[Math.Max(0, at)]++; } return n; }
        FrameworkElement Fell_(int[] days, double high)
        {
            StackPanel s = new StackPanel(); Tally t = new Tally(); t.Height = high; t.Set(days); s.Children.Add(t); DockPanel ends = new DockPanel(); TextBlock now = Brief_(Lang.T("Hoje")); DockPanel.SetDock(now, Dock.Right); ends.Children.Add(now); ends.Children.Add(Brief_(Lang.T("Há 30 dias"))); ends.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(ends); AutomationProperties.SetName(t, Lang.T("Quedas nos últimos 30 dias, dia a dia")); return s;
        }
        /// A share in big, with its bar. was: what it used to be, drawn under it in grey; under zero there is none.
        FrameworkElement Share_(double part, string about, double was)
        {
            StackPanel s = new StackPanel(); StackPanel top = new StackPanel(); top.Orientation = Orientation.Horizontal; TextBlock n = Large_(part.ToString("0%", Lang.Culture), 26), a = Brief_(about); a.TextWrapping = TextWrapping.Wrap; a.MaxWidth = 190; a.VerticalAlignment = VerticalAlignment.Center; a.Margin = new Thickness(12, 4, 0, 0); top.Children.Add(n); top.Children.Add(a); s.Children.Add(top); Meter m = new Meter(); m.Height = 12; m.Margin = new Thickness(0, 6, 0, 0); m.Set(part, "Text"); s.Children.Add(m);
            if (was >= 0) { Meter old = new Meter(); old.Height = 12; old.Margin = new Thickness(0, 5, 0, 0); old.Set(was, "SoftText"); s.Children.Add(old); TextBlock b = Brief_(Lang.T("Antes: ") + was.ToString("0%", Lang.Culture)); b.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(b); } return s;
        }
        /// What is under a warning: the days it fell, the time at each frame rate, or how far the part is from what it can do. null when it is only words.
        FrameworkElement Seen_(Finding f, bool big)
        {
            DateTime now = Moment_; if (f.About == "gpu") return Fell_(Month_(book.Failures, delegate(Failure x) { return x.Graphics && x.Offset == 0; }, now), big ? 74 : 42); if (f.About == "black") return Fell_(Month_(book.Failures, delegate(Failure x) { return x.Kind == "black"; }, now), big ? 74 : 42);
            if (f.About != null && f.About.StartsWith("disk:")) { string at = f.About.Substring(5); return Fell_(Month_(book.Failures, delegate(Failure x) { return Insights.Disk(x, book.Games) == at; }, now), big ? 74 : 42); }
            Report r; if (f.Game != null && book.Reports.TryGetValue(f.Game, out r) && r.Bars.Length > 0) { Bars b = new Bars(); b.Set(r); if (Bars.Spans(r) == null) b.Height = big ? 130 : 92; AutomationProperties.SetName(b, Lang.T("Quanto tempo em cada FPS")); return b; }
            Check c = checks == null || f.Id == null ? null : checks.Find(delegate(Check x) { return x.Id == f.Id; }); if (c == null || c.Fill < 0) return null; StackPanel s = new StackPanel(); Meter m = new Meter(); m.Height = 14; m.Set(c.Fill, "Hot"); s.Children.Add(m); DockPanel ends = new DockPanel(); ends.Margin = new Thickness(0, 5, 0, 0); if (c.Size > 0) { TextBlock far = Brief_(Num(c.Size, "#,0") + (c.Id == "hz" ? " Hz" : " GB")); DockPanel.SetDock(far, Dock.Right); ends.Children.Add(far); } ends.Children.Add(Brief_(c.Value)); s.Children.Add(ends); return s;
        }
        /// The number an advice stands on, taken from the same reading that made it.
        FrameworkElement Basis_(Tip t, Sommelier r)
        {
            string id = t.Id ?? ""; if (id == "steady") return Fell_(Month_(book.Failures, delegate(Failure x) { return x.Graphics || x.Kind == "blue" || x.Kind == "hardware"; }, Moment_), 42); if (id == "fans" || id == "cpu-uv" || id == "ram") return Share_(r.Cpu, Lang.T("do tempo com o processador no limite"), -1); if (id == "uv" || id == "oc" || id == "bar") return Share_(r.Gpu, Lang.T("do tempo com a placa no limite"), -1); if (id == "more") return Share_(r.Short, Lang.T("do tempo com menos de 1,5 GB livres"), -1);
            if (id == "clean" && t.Proof != null) { MatchCollection m = Regex.Matches(t.Proof, @"(\d{1,3})%"); if (m.Count >= 2) return Share_(int.Parse(m[0].Groups[1].Value) / 100.0, Lang.T("do jogo com a placa a 82 °C ou mais"), int.Parse(m[1].Groups[1].Value) / 100.0); } return null;
        }

        // ---- the warnings
        /// One of the others, the width of the page: what and why, the measurement drawn, and what to do.
        FrameworkElement Lesser_(Finding f, bool off)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 14, 0, 14); foreach (GridLength w in new GridLength[] { new GridLength(34), new GridLength(1.35, GridUnitType.Star), new GridLength(34), new GridLength(1, GridUnitType.Star), new GridLength(24), new GridLength(172) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); TextBlock i = Symbol("\uE7BA", off ? "SoftText" : f.Kind == "bad" ? "Bad" : "Hot"); i.VerticalAlignment = VerticalAlignment.Top; i.Margin = new Thickness(0, 3, 0, 0); g.Children.Add(i);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(Named_(f), 15); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; s.Children.Add(t); if (!string.IsNullOrEmpty(f.Text)) { TextBlock more = Small(""); Fold_(more, f.Text); more.LineHeight = 19; more.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(more); } if (f.Proof != null) { TextBlock p = Small(f.Sure + Lang.T(" em ", "over") + f.Proof); p.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(p); } Grid.SetColumn(s, 1); g.Children.Add(s);
            FrameworkElement seen = off ? null : Seen_(f, false); if (seen == null) Grid.SetColumnSpan(s, 3); else { seen.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(seen, 3); g.Children.Add(seen); }
            DockPanel row = new DockPanel(); row.LastChildFill = false; row.VerticalAlignment = VerticalAlignment.Center; string label = f.Game != null ? Lang.T("Ver no jogo") : f.Label, act = f.Game != null ? "game" : f.Act, about = f.Game; Button b = Tiny(off ? "\uE7ED" : "\uE74F", (off ? Lang.T("Voltar a avisar: ") : Lang.T("Não avisar mais: ")) + f.Title, true, delegate { Hush_(f, !off); }); b.ToolTip = off ? Lang.T("Voltar a avisar") : Lang.T("Não avisar mais"); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); row.Children.Add(b); if (label != null) { Button go = Act(label, delegate { Do(act, about); }); go.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(go, Dock.Right); AutomationProperties.SetName(go, label + ": " + f.Title); row.Children.Add(go); } Grid.SetColumn(row, 5); g.Children.Add(row); return g;
        }
        /// The week in lines: what it was, when it was, and how it ended.
        void Week_(StackPanel to, List<Seen> done)
        {
            DateTime end = Moment_.Date.AddDays(1), begin = end.AddDays(-7); Func<Grid> line = delegate { Grid g = new Grid(); foreach (double w in new double[] { 1.1, 0, 1.5, 0, .9 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(26) : new GridLength(w, GridUnitType.Star) }); return g; };
            Grid head = line(); System.Windows.Controls.Primitives.UniformGrid days = new System.Windows.Controls.Primitives.UniformGrid(); days.Rows = 1; for (int i = 0; i < 7; i++) { TextBlock t = Brief_(i == 6 ? Lang.T("Hoje") : Up_(begin.AddDays(i).ToString("ddd", Lang.Culture).TrimEnd('.'))); days.Children.Add(t); } Grid.SetColumn(days, 2); head.Children.Add(days); head.Margin = new Thickness(0, 2, 0, 0); to.Children.Add(head);
            for (int i = 0; i < done.Count && i < 14; i++)
            {
                Seen x = done[i]; if (i > 0) to.Children.Add(Rule()); Grid g = line(); g.Margin = new Thickness(0, 9, 0, 10); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(x.Title, 14); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; s.Children.Add(t); s.Children.Add(Brief_(x.Game == null ? Up_(Clock.When(Store.Time(x.To), Moment_)) : x.Game + ", " + Clock.When(Store.Time(x.To), Moment_))); g.Children.Add(s);
                DateTime a = Store.Time(x.From), b = Store.Time(x.To); if (b >= begin) { Stretch_ l = new Stretch_(); l.Height = 22; l.VerticalAlignment = VerticalAlignment.Center; l.Set((a - begin).TotalDays, (b - begin).TotalDays, x.Left); l.ToolTip = Up_(Clock.When(a, Moment_)) + Lang.To + Clock.When(b, Moment_); Grid.SetColumn(l, 2); g.Children.Add(l); }
                string more = x.How + (x.Times > 1 ? ", " + x.Times + Lang.T(" vezes") : "") + (x.Seconds >= 60 ? ", " + Long(x.Seconds) + Lang.T(" no total") : ""); DockPanel how = new DockPanel(); how.VerticalAlignment = VerticalAlignment.Center; TextBlock mark = Symbol(x.Left ? "\uE81C" : "\uE73E", x.Left ? "SoftText" : "Good"); mark.FontSize = 14; mark.Width = 26; how.Children.Add(mark); TextBlock h = Small(more); h.TextWrapping = TextWrapping.Wrap; how.Children.Add(h); Grid.SetColumn(how, 4); g.Children.Add(how); to.Children.Add(g);
            }
        }
        /// What was looked at and is fine, so that "nothing" has something behind it.
        FrameworkElement Fine_()
        {
            List<Check> good = checks == null ? new List<Check>() : checks.FindAll(delegate(Check c) { return c.Kind == "good"; }); if (good.Count == 0) return null; StackPanel all = new StackPanel(); all.Children.Add(Top_(Lang.T("Conferido e em ordem"), null)); System.Windows.Controls.Primitives.UniformGrid g = Fitted_(320); g.Margin = new Thickness(0, 4, -24, 0);
            foreach (Check c in good) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 24, 9); TextBlock i = Symbol("\uE73E", "Good"); i.FontSize = 14; i.Width = 26; d.Children.Add(i); StackPanel s = new StackPanel(); s.Children.Add(Label_(c.Name, 14)); s.Children.Add(Brief_(c.Value)); d.Children.Add(s); g.Children.Add(d); } all.Children.Add(g); return Slab_(all);
        }

        // ---- the advices
        /// Who held the games back, as one line: each one as wide as its share of the time.
        Border Holders_(Sommelier r)
        {
            string[] names = { Lang.T("Processador"), Lang.T("Placa de vídeo"), Lang.T("Limite de FPS"), Lang.T("Nada segurou") }, ink = { "Cpu", "Gpu", "SoftText", "Track" }; double[] part = { r.Cpu, r.Gpu, r.Lock, Math.Max(0, 1 - r.Cpu - r.Gpu - r.Lock) }; int[] whole = Whole(part[0], part[1], part[2], part[3]); StackPanel all = new StackPanel(); TextBlock when = Small(Num(r.Hours, r.Hours < 10 ? "0.#" : "0") + " h, " + Count(r.Matches, Lang.T("partida"), Lang.T("partidas"))); all.Children.Add(Top_(Lang.T("Quem segura os seus jogos"), when)); Grid g = new Grid(); g.Margin = new Thickness(0, 10, 0, 2);
            for (int i = 0; i < 4; i++) { if (part[i] < .005) continue; if (g.ColumnDefinitions.Count > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(part[i], GridUnitType.Star), MinWidth = 104 }); StackPanel s = new StackPanel(); Border b = new Border(); b.Height = 16; b.CornerRadius = new CornerRadius(4); b.SetResourceReference(Border.BackgroundProperty, ink[i]); s.Children.Add(b); TextBlock n = Label_(Portion(part[i], whole[i]), 17), w = Brief_(names[i]); n.Margin = new Thickness(0, 8, 0, 0); s.Children.Add(n); s.Children.Add(w); Grid.SetColumn(s, g.ColumnDefinitions.Count - 1); g.Children.Add(s); } all.Children.Add(g); return Slab_(all);
        }
    }
}
