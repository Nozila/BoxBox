using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What is worth changing in this computer, with the measurement behind it. Every button only opens the place where the person decides.
    sealed partial class Ui
    {
        BoxBox.Rig rig; bool rigged, rigLost; string shownAdvice;
        void Advice_()
        {
            if (example) { rig = SampleRig(); if (checks == null) checks = new List<Check>(); } else { if (checks == null) LookAround(); if (rig == null && !rigged) { rigged = true; ThreadPool.QueueUserWorkItem(delegate { BoxBox.Rig found = null; try { found = BoxBox.Rig.Here(); } catch (Exception) { found = new BoxBox.Rig(); } Window.Dispatcher.BeginInvoke(new Action(delegate { rigLost = found.Cpu == "" && found.Gpu == ""; rig = found; shownAdvice = null; if (page == "advice") Advice_(); })); }); } }
            StackPanel left = Get<StackPanel>("AdviceLeft"), right = Get<StackPanel>("AdviceRight"); bool waiting = rig == null || checks == null || Waits_; if (Fails_) rigLost = true; string key = waiting + "|" + rigLost + checksLost + bookLost + bookSeen + bookStamp + "|" + (checks == null ? -1 : checks.Count) + config.FanMode + config.GpuTune + config.GpuOffset + config.Ceiling + config.Thermostat + Moment_.ToString("ddHH"); if (key == shownAdvice) return; shownAdvice = key; left.Children.Clear(); right.Children.Clear();
            Reach_(null); if (waiting) { Say("AdviceText", Lang.T("Olhando as peças deste computador.")); Say("AdviceTitle", Lang.T("Lendo as peças e as partidas")); left.Children.Add(Ghost_(300, .5, .9, .7, .3)); FrameworkElement two = Ghost_(150, .4, .8, .6); two.Margin = new Thickness(0, 14, 0, 0); left.Children.Add(two); right.Children.Add(Ghost_(210, .4, .8, .8, .6)); return; }
            Sommelier r = Sommelier.Make(rig, book, config, checks, last.Ready, Moment_); int worth = r.Tips.FindAll(delegate(Tip x) { return x.Kind != "good" && x.Kind != "wait"; }).Count; Say("AdviceTitle", worth == 0 ? Lang.T("Nada para mudar agora") : worth == 1 ? Lang.T("1 coisa vale testar") : worth + Lang.T(" coisas valem testar")); Say("AdviceText", r.Headline());
            // The one that matters most is said whole. The others are a line each, one touch away.
            List<Tip> rest = new List<Tip>(r.Tips); Tip top = rest.Find(delegate(Tip x) { return x.Kind != "good"; }) ?? (rest.Count > 0 ? rest[0] : null); if (top != null) { rest.Remove(top); left.Children.Add(TipCard(top)); } if (rest.Count > 0) Part_(left, rest.Count == 1 ? Lang.T("Depois dela") : Lang.T("Depois dela, nesta ordem"), null, delegate(StackPanel s) { foreach (Tip t in rest) TipRow(s, t); });
            if (r.Tips.Count == 0) Part_(left, r.Hours < Sommelier.Enough ? Lang.T("Ainda conhecendo o seu uso") : Lang.T("Nada para mudar agora"), null, delegate(StackPanel s) { s.Children.Add(Gap_() ?? (r.Hours < Sommelier.Enough ? Learning_(r.Hours) : Nothing("\uE73E", Lang.T("Nenhuma medida pede ajuste"), Lang.T("Temperatura, memória e limites estão dentro do esperado. Se algo mudar, aparece aqui.")))); });
            if (r.Hours >= Sommelier.Enough) Holders_(right, r);
            Part_(right, Lang.T("Este computador"), null, delegate(StackPanel s) { if (rigLost) { s.Children.Add(Failed_(Lang.T("Não consegui ler as peças"), Lang.T("O Windows não informou o processador nem a placa de vídeo. As recomendações saem só das partidas."), Retry_(delegate { rig = null; rigged = rigLost = false; shownAdvice = null; Advice_(); }), Act(Lang.T("Ver no Windows"), delegate { Settings_("ms-settings:about"); }))); return; } Fact(s, rig.Laptop ? Lang.T("Notebook") : Lang.T("Computador"), rig.Computer); Fact(s, Lang.T("Processador"), Short(rig.Cpu)); Fact(s, Lang.T("Placa de vídeo"), rig.Gpu == "" ? Lang.T("Sem leitura") : Short(rig.Gpu)); if (r.Hours >= Sommelier.Enough && r.CpuTemp > 0 && r.GpuTemp > 0) Fact(s, Lang.T("Média jogando"), r.CpuTemp.ToString("0") + Lang.T(" °C e ") + r.GpuTemp.ToString("0") + " °C"); });
            Reach_(r);
        }
        /// How much of the time it takes to judge was already measured.
        FrameworkElement Learning_(double hours)
        {
            StackPanel s = new StackPanel(); DockPanel d = new DockPanel(); TextBlock n = Large_(hours * 60 < 1 ? Lang.T("Nada") : Long((int)(hours * 3600)), 48); n.Margin = new Thickness(-2, 0, 14, 0); d.Children.Add(n); TextBlock of = Small(string.Format(Lang.T("medido de {0} de jogo"), Long((int)(Sommelier.Enough * 3600)))); of.FontSize = 14; of.VerticalAlignment = VerticalAlignment.Bottom; of.Margin = new Thickness(0, 0, 0, 9); d.Children.Add(of); s.Children.Add(d); Meter m = new Meter(); m.Height = 14; m.Margin = new Thickness(0, 6, 0, 0); m.Set(hours / Sommelier.Enough, "Text"); s.Children.Add(m);
            TextBlock t = Small(Lang.T("Jogue com o Box Box aberto. Com esse tempo eu já sei quem segura os seus jogos, a placa ou o processador, e recomendo a partir disso.")); t.FontSize = 14; t.LineHeight = 21; t.Margin = new Thickness(0, 12, 0, 4); s.Children.Add(t); return s;
        }
        /// Who held the games back, measured: the biggest share is the answer, the others are beside it.
        void Holders_(StackPanel to, Sommelier r)
        {
            List<KeyValuePair<string, double>> l = new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>(Lang.T("Placa de vídeo"), r.Gpu), new KeyValuePair<string, double>(Lang.T("Processador"), r.Cpu), new KeyValuePair<string, double>(Lang.T("Limite de FPS"), r.Lock) }; string[] ink = { "Gpu", "Cpu", "Text" }; List<string> names = l.ConvertAll<string>(delegate(KeyValuePair<string, double> x) { return x.Key; }); l.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            Part_(to, Lang.T("Quem segura os seus jogos"), null, delegate(StackPanel s)
            {
                StackPanel big = new StackPanel(); big.Orientation = Orientation.Horizontal; TextBlock n = new TextBlock(); n.Style = (Style)Window.Resources["Number"]; n.Text = Num(l[0].Value * 100, "0") + "%"; big.Children.Add(n); StackPanel say = new StackPanel(); say.VerticalAlignment = VerticalAlignment.Center; say.Margin = new Thickness(14, 6, 0, 0); TextBlock who = new TextBlock(); who.Text = l[0].Key; who.FontWeight = FontWeights.SemiBold; say.Children.Add(who); say.Children.Add(Small(Lang.T("Do tempo jogando"))); big.Children.Add(say); s.Children.Add(big);
                Meter m = new Meter(); m.Height = 14; m.Margin = new Thickness(0, 4, 0, 8); m.Set(l[0].Value, ink[names.IndexOf(l[0].Key)]); s.Children.Add(m); for (int i = 1; i < 3; i++) Fact(s, l[i].Key, Num(l[i].Value * 100, "0") + "%"); Fact(s, Lang.T("Medido em"), Num(r.Hours, r.Hours < 10 ? "0.#" : "0") + " h, " + Count(r.Matches, Lang.T("partida"), Lang.T("partidas")));
            });
        }
        static readonly string[][] reaches = { new string[] { "ready", "\uE73E", Lang.T("Tudo o que o próprio Box Box consegue ajustar.") }, new string[] { "other", "\uE8A7", Lang.T("Existe, mas quem muda é a BIOS ou o programa do fabricante.") }, new string[] { "no", "\uE711", Lang.T("O que esta placa ou este modelo não deixam mudar.") } }; readonly Dictionary<string, Tucked> reached = new Dictionary<string, Tucked>(); StackPanel reachRack; int[] reachCount = new int[3];
        /// The whole list of what can be changed is a reference, not an advice: it stays folded, with how many there are in sight.
        void Reach_(Sommelier r)
        {
            if (reachRack == null) { reachRack = Rack_(Get<StackPanel>("AdviceFine"), Lang.T("O que dá para mudar neste computador"), null); for (int i = 0; i < 3; i++) { int at = i; StackPanel body = new StackPanel(); reached[reaches[i][0]] = Tuck_(reachRack, "reach-" + reaches[i][0], reaches[i][1], reaches[i][2], delegate { return Count(reachCount[at], Lang.T("ajuste"), Lang.T("ajustes")); }, body); } }
            for (int i = 0; i < 3; i++) { string kind = reaches[i][0]; Tucked x = reached[kind]; StackPanel s = (StackPanel)x.Body; s.Children.Clear(); List<Reachable> of = r == null ? new List<Reachable>() : r.All.FindAll(delegate(Reachable y) { return y.State == kind; }); reachCount[i] = of.Count; x.Row.Visibility = If(of.Count > 0); foreach (Reachable y in of) { FrameworkElement one = Words_(y.Name, "!" + y.Text); one.Margin = new Thickness(0, 6, 0, 6); s.Children.Add(one); } } Tucks_();
        }
        readonly HashSet<string> tipOpen = new HashSet<string>();
        /// One line with the measurement under it. Touching it shows the rest.
        void TipRow(StackPanel to, Tip t)
        {
            if (to.Children.Count > 1) to.Children.Add(Rule()); string id = t.Id ?? t.Title; DockPanel d = new DockPanel(); TextBlock arrow = new TextBlock(); arrow.Style = (Style)Window.Resources["Glyph"]; arrow.FontSize = 12; arrow.Margin = new Thickness(14, 0, 2, 0); arrow.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); DockPanel.SetDock(arrow, Dock.Right); d.Children.Add(arrow); TextBlock kind = Small(TipKind(t)); kind.VerticalAlignment = VerticalAlignment.Center; kind.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(kind, Dock.Right); d.Children.Add(kind);
            StackPanel w = new StackPanel(); TextBlock name = new TextBlock(); name.Text = t.Title; name.FontSize = 15.5; name.TextWrapping = TextWrapping.Wrap; w.Children.Add(name); if (t.Proof != null) { TextBlock p = Small(t.Proof); p.LineHeight = 19; p.MaxHeight = 38; p.TextTrimming = TextTrimming.CharacterEllipsis; p.Margin = new Thickness(0, 1, 0, 0); w.Children.Add(p); } d.Children.Add(w); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 3, -10, 3); b.Content = d; to.Children.Add(b); StackPanel body = new StackPanel(); body.Margin = new Thickness(0, 0, 0, 12); TipBody(body, t, false); to.Children.Add(body);
            Action look = delegate { bool open = tipOpen.Contains(id); body.Visibility = If(open); arrow.Text = open ? "\uE70E" : "\uE70D"; AutomationProperties.SetName(b, t.Title + ". " + TipKind(t) + ". " + (open ? Lang.T("Aberto") : Lang.T("Fechado"))); }; look(); b.Click += delegate { if (!tipOpen.Remove(id)) { tipOpen.Add(id); look(); Glide.Come(body, 0, -8, 0, 240); } else look(); };
        }
        static string TipKind(Tip t) { return t.Kind == "wait" ? Lang.T("Espere") : t.Kind == "good" ? Lang.T("Já em uso") : Lang.T("Vale testar"); }
        void Fact(StackPanel to, string name, string value) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 5); TextBlock n = Small(name); n.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(n); TextBlock v = new TextBlock(); v.Text = value; v.TextAlignment = TextAlignment.Right; v.TextWrapping = TextWrapping.Wrap; d.Children.Add(v); to.Children.Add(d); }
        Border TipCard(Tip t)
        {
            Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(24, 20, 24, 20); StackPanel s = new StackPanel(); DockPanel head = new DockPanel(); FrameworkElement kind = Tag(TipKind(t)); kind.VerticalAlignment = VerticalAlignment.Center; kind.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(kind, Dock.Right); head.Children.Add(kind); TextBlock name = new TextBlock(); name.Text = t.Title; name.Style = (Style)Window.Resources["CardHead"]; name.FontSize = 23; name.TextWrapping = TextWrapping.Wrap; head.Children.Add(name); s.Children.Add(head); TipBody(s, t, true); b.Child = s; return b;
        }
        /// The measurement, what to do, and what it gives, risks and takes to undo. whole: for the first one, with room for everything side by side.
        void TipBody(StackPanel s, Tip t, bool whole)
        {
            if (t.Proof != null) { Border plate = new Border(); plate.CornerRadius = new CornerRadius(12); plate.Padding = new Thickness(14, 10, 14, 11); plate.Margin = new Thickness(0, whole ? 14 : 4, 0, 0); plate.SetResourceReference(Border.BackgroundProperty, "Fill"); DockPanel seen = new DockPanel(); TextBlock mark = Symbol("\uE9D9", "Accent"); mark.FontSize = 15; mark.Width = 28; seen.Children.Add(mark); TextBlock proof = new TextBlock(); Fold_(proof, t.Proof); proof.TextWrapping = TextWrapping.Wrap; proof.FontWeight = FontWeights.SemiBold; proof.LineHeight = 20; if (!whole) proof.FontSize = 13.5; seen.Children.Add(proof); plate.Child = seen; s.Children.Add(plate); }
            TextBlock what = new TextBlock(); Fold_(what, t.What); what.TextWrapping = TextWrapping.Wrap; what.LineHeight = 21; what.Margin = new Thickness(0, 12, 0, 0); s.Children.Add(what); Grid g = new Grid(); g.Margin = new Thickness(0, 14, 0, 0); int n = 0; foreach (string[] x in new string[][] { new string[] { Lang.T("Ganho"), t.Gain }, new string[] { Lang.T("Risco"), t.Risk }, new string[] { Lang.T("Para desfazer"), t.Undo } }) if (x[1] != null) { g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel one = new StackPanel(); one.Margin = new Thickness(n == 0 ? 0 : 10, 0, 10, 0); TextBlock k = new TextBlock(); k.Text = x[0]; k.FontWeight = FontWeights.SemiBold; k.FontSize = 13.5; one.Children.Add(k); TextBlock v = Small(x[1]); v.TextWrapping = TextWrapping.Wrap; v.LineHeight = 19; v.Margin = new Thickness(0, 3, 0, 0); one.Children.Add(v); Grid.SetColumn(one, n++); g.Children.Add(one); }
            if (n > 0) s.Children.Add(g); if (t.Page == null) return; string to = t.Page; Button go = whole ? Main_(t.Label, delegate { Page(to); }) : Act(t.Label, delegate { Page(to); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 16, 0, 0); AutomationProperties.SetName(go, t.Label + ": " + t.Title); s.Children.Add(go);
        }
        static BoxBox.Rig SampleRig() { BoxBox.Rig r = new BoxBox.Rig(); r.Maker = Grand ? "ASUS" : "GIGABYTE"; r.Model = Grand ? "System Product Name" : "G5 MF"; r.Cpu = Grand ? "AMD Ryzen 7 9800X3D 8-Core Processor" : "12th Gen Intel(R) Core(TM) i5-12500H"; r.Gpu = Grand ? "NVIDIA GeForce RTX 5090" : "NVIDIA GeForce RTX 4050 Laptop GPU"; r.Card = "nvidia"; r.Laptop = !Grand; r.Known = !Grand; r.Video = Grand ? 32 : 6; return r; }
    }
}
