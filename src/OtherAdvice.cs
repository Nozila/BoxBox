using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// How much of a whole, as one arc without breaks. was: what it used to be, as a thin arc inside; under zero there is none.
    public sealed class Bow_ : FrameworkElement
    {
        double part, was = -1; string ink = "Text"; public void Set(double share, double before, string color) { part = Math.Max(0, Math.Min(1, share)); was = before; ink = color; InvalidateVisual(); }
        const double Start = 135, Turn = 270;
        static Geometry Curve(Point c, double r, double share)
        {
            double a = Start * Math.PI / 180, b = (Start + Turn * share) * Math.PI / 180; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext x = g.Open()) { x.BeginFigure(new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)), false, false); x.ArcTo(new Point(c.X + r * Math.Cos(b), c.Y + r * Math.Sin(b)), new Size(r, r), 0, Turn * share > 180, SweepDirection.Clockwise, true, false); } g.Freeze(); return g;
        }
        protected override void OnRender(DrawingContext d)
        {
            double side = Math.Min(ActualWidth, ActualHeight / .88), thick = Math.Max(6, side * .065), r = side / 2 - thick / 2; if (r < 8) return; Point c = new Point(ActualWidth / 2, side / 2); Func<string, double, Pen> pen = delegate(string color, double wide) { Pen p = new Pen(TryFindResource(color) as Brush, wide); p.StartLineCap = p.EndLineCap = PenLineCap.Round; return p; }; d.DrawGeometry(null, pen("Track", thick), Curve(c, r, 1)); if (part > .004) d.DrawGeometry(null, pen(ink, thick), Curve(c, r, part)); if (was >= .004) d.DrawGeometry(null, pen("SoftText", 2.5), Curve(c, r - thick - 2, Math.Min(1, was)));
        }
    }
    /// The falls of the last days as one line that rises where they were, and never breaks.
    public sealed class Ridge_ : FrameworkElement
    {
        int[] days = new int[0]; public void Set(int[] of) { days = of ?? new int[0]; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight - 2; int n = days.Length; if (n < 2 || w < 20) return; int most = 1; foreach (int x in days) most = Math.Max(most, x); Func<bool, Geometry> shape = delegate(bool full) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(full ? new Point(0, h) : new Point(0, h - (h - 3) * days[0] / most), full, full); if (full) c.LineTo(new Point(0, h - (h - 3) * days[0] / most), true, true); for (int i = 1; i < n; i++) c.LineTo(new Point(w * i / (n - 1), h - (h - 3) * days[i] / most), true, true); if (full) c.LineTo(new Point(w, h), true, true); } g.Freeze(); return g; };
            Brush ink = TryFindResource("Hot") as Brush; d.PushOpacity(.22); d.DrawGeometry(ink, null, shape(true)); d.Pop(); Pen p = new Pen(ink, 2); p.LineJoin = PenLineJoin.Round; d.DrawGeometry(null, p, shape(false));
        }
    }
    /// How much of a whole, as a smooth line, and in it how much it already was.
    public sealed class Pace_ : FrameworkElement
    {
        double part, was = -1; string ink = "Text"; public void Set(double share, double before, string color) { part = Math.Max(0, Math.Min(1, share)); was = before; ink = color; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth, h = ActualHeight, r = h / 2; if (w < 10) return; d.DrawRoundedRectangle(TryFindResource("Track") as Brush, null, new Rect(0, 0, w, h), r, r); if (part > 0) d.DrawRoundedRectangle(TryFindResource(ink) as Brush, null, new Rect(0, 0, Math.Max(h, w * part), h), r, r); /* what it already was, in grey at the beginning of the same line */ if (was > 0) d.DrawRoundedRectangle(TryFindResource("SoftText") as Brush, null, new Rect(0, 0, Math.Max(h, w * Math.Min(1, was)), h), r, r); }
    }

    /// Two other drawings of the advices, still to be chosen from. Only a picture says which one it wants.
    /// "a": the computer by its parts, each with how much it held the games, and the advices hanging from the part they are about.
    /// "b": a line of decisions, one number each, and the chosen one told beside it.
    sealed partial class Ui
    {
        string tipOn;
        /// The number an advice stands on. false when it is only words.
        bool Ground_(Tip t, Sommelier r, out double part, out double was, out string about)
        {
            string id = t.Id ?? ""; was = -1; part = 0; about = null; if (id == "fans" || id == "cpu-uv" || id == "ram" && r.Cpu >= .3) { part = r.Cpu; about = Lang.T("do tempo com o processador no limite"); return true; } if (id == "uv" || id == "oc" || id == "bar") { part = r.Gpu; about = Lang.T("do tempo com a placa no limite"); return true; } if (id == "more") { part = r.Short; about = Lang.T("do tempo com menos de 1,5 GB livres"); return true; }
            if (id == "clean" && t.Proof != null) { MatchCollection m = Regex.Matches(t.Proof, @"(\d{1,3})%"); if (m.Count >= 2) { part = int.Parse(m[0].Groups[1].Value) / 100.0; was = int.Parse(m[1].Groups[1].Value) / 100.0; about = Lang.T("do jogo com a placa a 82 °C ou mais"); return true; } } return false;
        }
        /// The processor is yellow and the graphics card lilac, as everywhere in the program.
        static string InkOf_(Tip t) { return new string[] { "Cpu", "Gpu", "Text" }[PartOf_(t)]; }
        static int PartOf_(Tip t) { string id = t.Id ?? ""; return id == "fans" || id == "cpu-uv" ? 0 : id == "more" || id == "ram" ? 2 : 1; }
        bool WayAdvice_(StackPanel to, Sommelier r, bool waiting)
        {
            if (Draft__ == "") return false; if (waiting) { if (Draft__ == "a") { to.Children.Add(Beside_(new double[] { 1, 1, 1 }, Ghost_(300, .5, .9, .7, .4, .8, .5, .8, .5), Ghost_(300, .5, .9, .7, .4, .8, .5, .8, .5), Ghost_(300, .5, .9, .7, .4, .8, .5, .8, .5))); Put_(to, Ghost_(230, .4, .8, .6, .7, .5, .6)); } else to.Children.Add(Beside_(new double[] { 1, 1.15 }, Ghost_(380, .5, .9, .8, .5, .9, .8, .5, .9, .8, .5, .9), Ghost_(380, .6, .8, .9, .7, .4, .9, .8, .9, .7, .9, .8))); return true; }
            if (example && staged_ == "muitos") foreach (string[] x in new string[][] { new string[] { "oc", Lang.T("Overclock da memória de vídeo") }, new string[] { "bar", Lang.T("Ligar o Resizable BAR na BIOS") }, new string[] { "cpu-uv", Lang.T("Curve Optimizer do processador") }, new string[] { "hz", "Mar de Vidro" + Lang.T(" está preso em ") + "60 FPS" } }) { string id = x[0]; if (!r.Tips.Exists(delegate(Tip y) { return y.Id == id; })) r.Tips.Insert(Math.Max(0, r.Tips.Count - 1), new Tip { Id = id, Kind = id == "bar" ? "tested" : "try", Title = x[1], What = Lang.T("Mexer na BIOS. Anote o que estava antes."), Gain = Lang.T("Muda por jogo, e em alguns piora. Meça antes e depois."), Risk = Lang.T("Mais calor e mais barulho."), Undo = Lang.T("Voltar o valor para zero."), Source = Lang.T("Partidas medidas neste computador") + " (8)" }); }
            if (rigLost) Put_(to, State_("\uE783", Lang.T("Não consegui ler as peças"), Lang.T("O Windows não informou o processador nem a placa de vídeo. As recomendações saem só das partidas."), Strong_(Lang.T("Tentar de novo"), delegate { if (example) return; rig = null; rigged = rigLost = false; shownAdvice = null; Advice_(); }), Act(Lang.T("Ver no Windows"), delegate { Settings_("ms-settings:about"); })));
            if (r.Tips.Count == 0) { FrameworkElement gap = Gap_(); if (gap != null) Put_(to, Slab_(gap)); else if (r.Hours < Sommelier.Enough) Put_(to, Hours_(r)); else if (Draft__ == "a") { Put_(to, Parts_(r)); Put_(to, State_("\uE73E", Lang.T("Nenhuma medida pede ajuste"), Lang.T("Temperatura, memória e limites estão dentro do esperado. Se algo mudar, aparece aqui."))); } else Put_(to, State_("\uE73E", Lang.T("Nenhuma medida pede ajuste"), Lang.T("Temperatura, memória e limites estão dentro do esperado. Se algo mudar, aparece aqui."))); return true; }
            if (tipOn == null || !r.Tips.Exists(delegate(Tip x) { return Key_(x) == tipOn; })) tipOn = Key_(r.Tips.Find(delegate(Tip x) { return x.Kind == "try"; }) ?? r.Tips[0]); if (Draft__ == "a") { if (r.Hours >= Sommelier.Enough) Put_(to, Parts_(r)); else Put_(to, Order__(r)); Put_(to, Told__(r, true)); } else { Border list = Order__(r), tell = Told__(r, false); Grid g = Pair__(1, list, tell); g.ColumnDefinitions[2].Width = new GridLength(1.15, GridUnitType.Star); tell.VerticalAlignment = VerticalAlignment.Top; Put_(to, g); } return true;
        }
        static string Key_(Tip t) { return t.Id ?? t.Title; }
        void Turn__(Tip t) { tipOn = Key_(t); shownAdvice = null; Again_(Get<StackPanel>("AdviceLeft"), Advice_); }
        /// Nothing measured yet: how far it is, and what comes when it gets there.
        Border Hours_(Sommelier r)
        {
            DockPanel d = new DockPanel(); double part = r.Hours / Sommelier.Enough; Grid dial = Dial__(part, -1, "Text", ((int)Math.Round(part * 60)).ToString(), Lang.T("de 60 minutos"), 190); dial.Margin = new Thickness(4, 0, 34, 0); d.Children.Add(dial); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Large_(Lang.T("Falta tempo de jogo para recomendar"), 24); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); TextBlock m = Small(Lang.T("Jogue com o Box Box aberto. Com esse tempo eu já sei quem segura os seus jogos, a placa ou o processador, e recomendo a partir disso.")); m.FontSize = 14.5; m.LineHeight = 22; m.MaxWidth = 620; m.HorizontalAlignment = HorizontalAlignment.Left; m.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(m); Button b = Act(Lang.T("Abrir a biblioteca"), delegate { Page("games"); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 16, 0, 0); s.Children.Add(b); d.Children.Add(s); Border x = Slab_(d); x.Padding = new Thickness(26, 26, 26, 20); return x;
        }
        Grid Dial__(double part, double was, string ink, string big, string under, double size)
        {
            Grid g = new Grid(); g.Width = size; g.Height = size * .88; g.VerticalAlignment = VerticalAlignment.Top; Bow_ a = new Bow_(); a.Set(part, was, ink); g.Children.Add(a); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(0, size * .06, 0, 0); TextBlock n = Figure_(big, size * .25); n.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(n); TextBlock u = Small(under); u.FontSize = 12.5; u.TextAlignment = TextAlignment.Center; u.MaxWidth = size * .66; u.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(u); g.Children.Add(s); AutomationProperties.SetName(a, big + " " + under); return g;
        }

        // ---- a: by its parts
        static string Chip_(string s) { return Regex.Replace(Regex.Replace(s ?? "", @"\((?:R|TM)\)|NVIDIA GeForce |AMD Radeon |\d+-Core Processor| Laptop GPU| CPU| Processor|with Radeon.*$", "", RegexOptions.IgnoreCase), @"\s{2,}", " ").Trim(); }
        FrameworkElement Parts_(Sommelier r)
        {
            double[] held = { r.Cpu, r.Gpu, r.Short }; string[] names = { Lang.T("Processador"), Lang.T("Placa de vídeo"), Lang.T("Memória RAM") }, ink = { "Cpu", "Gpu", "Text" }, under = { Lang.T("do tempo no limite"), Lang.T("do tempo no limite"), Lang.T("do tempo quase cheia") }, which = { rigLost ? "" : Chip_(r.Rig.Cpu), rigLost ? "" : Chip_(r.Rig.Gpu), last.TotalGb > 0 ? Num(Math.Round(last.TotalGb), "0") + " GB" : "" }, more = { r.CpuTemp > 0 ? Lang.T("Média de ") + r.CpuTemp.ToString("0", Lang.Culture) + " °C" : null, r.GpuTemp > 0 ? Lang.T("Média de ") + r.GpuTemp.ToString("0", Lang.Culture) + " °C" + (r.GpuWatts > 0 ? Lang.T(" e ") + r.GpuWatts.ToString("0", Lang.Culture) + " W" : "") : null, Lang.T("Menos de 1,5 GB livres") }; List<FrameworkElement> all = new List<FrameworkElement>(), dials = new List<FrameworkElement>(); for (int i = 0; i < 3; i++)
            {
                int at = i; StackPanel s = new StackPanel(); DockPanel d = new DockPanel(); Grid dial = Dial__(held[i], -1, ink[i], held[i].ToString("0%", Lang.Culture), under[i], 148); dial.Margin = new Thickness(-2, 0, 20, 0); d.Children.Add(dial); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Large_(names[i], 20); t.TextWrapping = TextWrapping.Wrap; w.Children.Add(t); if (which[i] != "") { TextBlock k = Small(which[i]); k.Margin = new Thickness(0, 3, 0, 0); w.Children.Add(k); } if (more[i] != null) { TextBlock k = Small(more[i]); k.Margin = new Thickness(0, 1, 0, 0); w.Children.Add(k); } d.Children.Add(w); s.Children.Add(d); List<Tip> of = r.Tips.FindAll(delegate(Tip x) { return PartOf_(x) == at && x.Kind != "wait"; }); of.AddRange(r.Tips.FindAll(delegate(Tip x) { return PartOf_(x) == at && x.Kind == "wait"; })); StackPanel l = new StackPanel(); l.Margin = new Thickness(-12, 10, -12, -8); foreach (Tip x in of) l.Children.Add(Tab_(x)); if (of.Count == 0) { TextBlock none = Small(Lang.T("Nada a mudar aqui")); none.Margin = new Thickness(12, 10, 12, 10); l.Children.Add(none); } s.Children.Add(l); Border b = Slab_(s); b.Padding = new Thickness(22, 20, 22, 16); all.Add(b); dials.Add(dial);
            }
            Grid g = Beside_(new double[] { 1, 1, 1 }, all.ToArray()); g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { foreach (FrameworkElement x in dials) { bool over = e.NewSize.Width < 1040; DockPanel.SetDock(x, over ? Dock.Top : Dock.Left); x.HorizontalAlignment = HorizontalAlignment.Left; x.Margin = new Thickness(-2, 0, 20, over ? 6 : 0); } }; return g;
        }
        /// One advice as a choice: chosen, it is told in full on the page.
        Button Tab_(Tip t)
        {
            bool on = Key_(t) == tipOn; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 9, 12, 10); b.Margin = new Thickness(0, 2, 0, 0); if (on) b.SetResourceReference(Control.BackgroundProperty, "Chosen"); DockPanel d = new DockPanel(); TextBlock g = Symbol(on ? "\uE70D" : "\uE76C", "SoftText"); g.FontSize = 12; g.Width = double.NaN; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(g, Dock.Right); d.Children.Add(g); StackPanel s = new StackPanel(); TextBlock n = Label_(t.Title, 14.5); n.TextWrapping = TextWrapping.Wrap; n.TextTrimming = TextTrimming.None; s.Children.Add(n); TextBlock k = Small(TipKind(t)); if (t.Kind == "wait") k.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); s.Children.Add(k); d.Children.Add(s); b.Content = d; AutomationProperties.SetName(b, t.Title + ". " + TipKind(t) + (on ? ". " + Lang.T("Aberto") : "")); b.Click += delegate { Turn__(t); }; return b;
        }

        // ---- b: one line of decisions
        Border Order__(Sommelier r)
        {
            StackPanel s = new StackPanel(); if (r.Hours >= Sommelier.Enough) { TextBlock seen = Small(string.Format(Lang.T("{0} h medidas em {1} partidas"), r.Hours.ToString(r.Hours < 10 ? "0.#" : "0", Lang.Culture), r.Matches)); s.Children.Add(Top_(Lang.T("Por ordem do que mais ajuda"), null)); s.Children.Add(seen); } StackPanel l = new StackPanel(); l.Margin = new Thickness(-14, 8, -14, -8); List<Tip> order = r.Tips.FindAll(delegate(Tip x) { return x.Kind != "wait"; }); int go = order.Count; order.AddRange(r.Tips.FindAll(delegate(Tip x) { return x.Kind == "wait"; })); for (int i = 0; i < order.Count; i++)
            {
                Tip t = order[i]; bool on = Key_(t) == tipOn; double part, was; string about; bool drawn = Ground_(t, r, out part, out was, out about); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(14, 11, 14, 12); b.Margin = new Thickness(0, 2, 0, 0); if (on) b.SetResourceReference(Control.BackgroundProperty, "Chosen"); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) }); g.ColumnDefinitions.Add(new ColumnDefinition()); int falls = t.Id == "steady" ? Falls_().Count : 0; TextBlock n = Figure_(drawn ? part.ToString("0%", Lang.Culture) : falls > 0 ? falls.ToString() : "", 28); n.VerticalAlignment = VerticalAlignment.Center; if (n.Text != "") g.Children.Add(n); else { TextBlock k = Symbol(t.Kind == "good" ? "\uE73E" : t.Kind == "tested" ? "\uE9D9" : "\uE90F", "SoftText"); k.FontSize = 20; k.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(k); }
                StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock name = Label_(t.Title, 15); name.TextWrapping = TextWrapping.Wrap; name.TextTrimming = TextTrimming.None; w.Children.Add(name); TextBlock u = Small((t.Kind == "try" ? "" : TipKind(t) + (drawn || falls > 0 ? ". " : "")) + (drawn ? Up_(about) : falls > 0 ? falls == 1 ? Lang.T("Queda grave em 30 dias") : Lang.T("Quedas graves em 30 dias") : t.Kind == "try" ? TipKind(t) : "")); u.Margin = new Thickness(0, 1, 0, 0); if (t.Kind == "wait") u.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); w.Children.Add(u); if (drawn) { Pace_ bar = new Pace_(); bar.Height = 6; bar.Margin = new Thickness(0, 7, 0, 1); bar.Set(part, was, InkOf_(t)); if (was >= 0) bar.ToolTip = Lang.T("Antes: ") + was.ToString("0%", Lang.Culture); w.Children.Add(bar); } Grid.SetColumn(w, 1); g.Children.Add(w); b.Content = g; AutomationProperties.SetName(b, t.Title + ". " + TipKind(t) + (on ? ". " + Lang.T("Aberto") : "")); b.Click += delegate { Turn__(t); }; if (i == go && i > 0) { Border cut = Rule(); cut.Margin = new Thickness(14, 8, 14, 6); l.Children.Add(cut); } l.Children.Add(b);
            } s.Children.Add(l); return Slab_(s);
        }
        List<Failure> Falls_() { DateTime now = Moment_; return book.Failures.FindAll(delegate(Failure x) { return (x.Graphics || x.Kind == "blue" || x.Kind == "hardware") && x.When <= now && (now - x.When).TotalDays <= 30; }); }

        // ---- the chosen one, told whole
        /// wide: under the parts, with the facts side by side. If not, beside the line of decisions, one under the other.
        Border Told__(Sommelier r, bool wide)
        {
            Tip t = r.Tips.Find(delegate(Tip x) { return Key_(x) == tipOn; }); StackPanel s = new StackPanel(); TextBlock kind = Small(TipKind(t)); kind.FontWeight = FontWeights.SemiBold; if (t.Kind == "wait") kind.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); s.Children.Add(kind); TextBlock name = Large_(t.Title, 26); name.TextWrapping = TextWrapping.Wrap; name.TextTrimming = TextTrimming.None; name.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(name); TextBlock what = new TextBlock(); Fold_(what, t.What); what.TextWrapping = TextWrapping.Wrap; what.FontSize = 15; what.LineHeight = 23; what.Margin = new Thickness(0, 8, 0, 0); s.Children.Add(what);
            double part, was; string about; FrameworkElement seen = null; if (Ground_(t, r, out part, out was, out about)) seen = wide || was >= 0 ? Measured_(part, was, about, InkOf_(t)) : null; else if (t.Id == "steady") { StackPanel q = new StackPanel(); Ridge_ m = new Ridge_(); m.Height = 64; m.Set(Month_(book.Failures, delegate(Failure x) { return x.Graphics || x.Kind == "blue" || x.Kind == "hardware"; }, Moment_)); AutomationProperties.SetName(m, Lang.T("Quedas nos últimos 30 dias, dia a dia")); q.Children.Add(m); DockPanel ends = new DockPanel(); ends.Margin = new Thickness(0, 5, 0, 0); TextBlock today = Brief_(Lang.T("Hoje")); DockPanel.SetDock(today, Dock.Right); ends.Children.Add(today); ends.Children.Add(Brief_(Lang.T("Há 30 dias"))); q.Children.Add(ends); seen = q; }
            StackPanel facts = new StackPanel(); foreach (string[] x in new string[][] { new string[] { Lang.T("Ganho"), t.Gain }, new string[] { Lang.T("Risco"), t.Risk }, new string[] { Lang.T("Para desfazer"), t.Undo }, new string[] { Lang.T("Resultado aqui"), t.Result }, new string[] { Lang.T("Medido aqui"), t.Proof }, new string[] { Lang.T("Fonte"), t.Source } }) if (!string.IsNullOrEmpty(x[1])) { Grid g = new Grid(); g.Margin = new Thickness(0, 7, 0, 7); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) }); g.ColumnDefinitions.Add(new ColumnDefinition()); TextBlock k = Small(x[0]); g.Children.Add(k); TextBlock v = new TextBlock(); v.FontSize = 14; v.LineHeight = 20; v.TextWrapping = TextWrapping.Wrap; Fold_(v, x[1]); Grid.SetColumn(v, 1); g.Children.Add(v); if (facts.Children.Count > 0) facts.Children.Add(Rule()); facts.Children.Add(g); }
            Button go = null; if (t.Page != null) { string to = t.Page; go = Strong_(t.Label, delegate { Page(to); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 18, 0, 0); AutomationProperties.SetName(go, t.Label + ": " + t.Title); } Border card; if (wide) { if (seen != null) { seen.Margin = new Thickness(0, 18, 0, 0); s.Children.Add(seen); } if (go != null) s.Children.Add(go); Grid two = Pair__(1, s, facts); two.ColumnDefinitions[1].Width = new GridLength(44); card = Slab_(two); } else { if (seen != null) { seen.Margin = new Thickness(0, 16, 0, 0); s.Children.Add(seen); } if (go != null) s.Children.Add(go); facts.Margin = new Thickness(0, 16, 0, 0); s.Children.Add(facts); card = Slab_(s); } card.Padding = new Thickness(26, 20, 26, 20); AutomationProperties.SetLiveSetting(name, AutomationLiveSetting.Polite); return card;
        }
        /// The measurement in one line: now and, when it was already another, what it was.
        FrameworkElement Measured_(double part, double was, string about, string color)
        {
            StackPanel s = new StackPanel(); Action<double, string, string, double> line = delegate(double v, string name, string ink, double high) { Grid g = new Grid(); g.Margin = new Thickness(0, s.Children.Count == 0 ? 0 : 7, 0, 0); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) }); TextBlock k = Small(name); k.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(k); Pace_ b = new Pace_(); b.Height = high; b.VerticalAlignment = VerticalAlignment.Center; b.Set(v, -1, ink); Grid.SetColumn(b, 1); g.Children.Add(b); TextBlock n = Label_(v.ToString("0%", Lang.Culture), 15); n.TextAlignment = TextAlignment.Right; Grid.SetColumn(n, 2); g.Children.Add(n); s.Children.Add(g); }; if (was >= 0) line(was, Lang.T("Antes"), "SoftText", 8); line(part, was >= 0 ? Lang.T("Hoje") : Lang.T("Medido"), color, 8); TextBlock t = Small(Up_(about)); t.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(t); return s;
        }
    }
}
