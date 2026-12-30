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
            StackPanel left = Get<StackPanel>("AdviceLeft"); bool waiting = rig == null || checks == null || Waits_; if (Fails_) rigLost = true; string key = waiting + "|" + rigLost + checksLost + bookLost + bookSeen + bookStamp + "|" + (checks == null ? -1 : checks.Count) + config.FanMode + config.GpuTune + config.GpuOffset + config.Ceiling + config.Thermostat + Moment_.ToString("ddHH"); if (key == shownAdvice) return; shownAdvice = key; left.Children.Clear();
            Reach_(null); if (waiting) { Say("AdviceText", Lang.T("Olhando as peças deste computador.")); Say("AdviceTitle", Lang.T("Lendo as peças e as partidas")); WayAdvice_(left, null, true); return; }
            if (example && staged_ == "vazio") book = new Book(); if (example) SampleRaces_(); Sommelier r = Sommelier.Make(rig, book, config, checks, last.Ready, Moment_); int worth = r.Tips.FindAll(delegate(Tip x) { return x.Kind == "try"; }).Count; Say("AdviceTitle", r.Hours < Sommelier.Enough && worth == 0 ? Lang.T("Ainda conhecendo o seu uso") : worth == 0 ? Lang.T("Nada para mudar agora") : worth == 1 ? Lang.T("1 coisa vale testar") : worth + Lang.T(" coisas valem testar")); Say("AdviceText", r.Hours < Sommelier.Enough ? r.Headline() : Lang.T("O que mais ajuda vem primeiro. Nada é mudado sem você."));
            WayAdvice_(left, r, false); Reach_(r);
        }
        static readonly string[][] reaches = { new string[] { "ready", "\uE73E", Lang.T("Tudo o que o próprio Box Box consegue ajustar.") }, new string[] { "other", "\uE8A7", Lang.T("Existe, mas quem muda é a BIOS ou o programa do fabricante.") }, new string[] { "no", "\uE711", Lang.T("O que esta placa ou este modelo não deixam mudar.") } }; readonly Dictionary<string, Tucked> reached = new Dictionary<string, Tucked>(); StackPanel reachRack; int[] reachCount = new int[3];
        /// The whole list of what can be changed is a reference, not an advice: it stays folded, with how many there are in sight.
        void Reach_(Sommelier r)
        {
            if (reachRack == null) { reachRack = Rack_(Get<StackPanel>("AdviceFine"), Lang.T("O que dá para mudar neste computador"), null); for (int i = 0; i < 3; i++) { int at = i; StackPanel body = new StackPanel(); reached[reaches[i][0]] = Tuck_(reachRack, "reach-" + reaches[i][0], reaches[i][1], reaches[i][2], delegate { return Count(reachCount[at], Lang.T("ajuste"), Lang.T("ajustes")); }, body); } }
            for (int i = 0; i < 3; i++) { string kind = reaches[i][0]; Tucked x = reached[kind]; StackPanel s = (StackPanel)x.Body; s.Children.Clear(); List<Reachable> of = r == null ? new List<Reachable>() : r.All.FindAll(delegate(Reachable y) { return y.State == kind; }); reachCount[i] = of.Count; x.Row.Visibility = If(of.Count > 0); foreach (Reachable y in of) { FrameworkElement one = Words_(y.Name, "!" + y.Text); one.Margin = new Thickness(0, 6, 0, 6); s.Children.Add(one); } } Tucks_();
        }
        readonly HashSet<string> tipOpen = new HashSet<string>();
        static string First_(string text) { int end = (text ?? "").IndexOf(". ", StringComparison.Ordinal); return end < 0 ? text : text.Substring(0, end + 1); }
        /// The proof without the sentences whose number is already drawn in big. What is left tells something more, or there is nothing left.
        internal static string Beyond_(string proof)
        {
            List<string> l = new List<string>(); foreach (string x in System.Text.RegularExpressions.Regex.Split(proof ?? "", @"(?<=\.) (?=\p{Lu})")) if (!x.Contains("%")) l.Add(x); return string.Join(" ", l.ToArray());
        }
        static string TipKind(Tip t) { return t.Kind == "wait" ? Lang.T("Espere") : t.Kind == "good" ? Lang.T("Já em uso") : t.Kind == "tested" ? Lang.T("Testado, não rendeu") : Lang.T("Vale testar"); }
        void Fact(StackPanel to, string name, string value) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 5); TextBlock n = Small(name); n.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(n); TextBlock v = new TextBlock(); v.Text = value; v.TextAlignment = TextAlignment.Right; v.TextWrapping = TextWrapping.Wrap; d.Children.Add(v); to.Children.Add(d); }
        /// The measurement, what to do, and what it gives, risks and takes to undo. whole: for the first one, with room for everything side by side.
        void TipBody(StackPanel s, Tip t, bool whole, bool drawn = false)
        {
            if (t.Proof != null && !drawn) { Border plate = new Border(); plate.CornerRadius = new CornerRadius(12); plate.Padding = new Thickness(14, 10, 14, 11); plate.Margin = new Thickness(0, whole ? 14 : 4, 0, 0); plate.SetResourceReference(Border.BackgroundProperty, "Fill"); DockPanel seen = new DockPanel(); TextBlock mark = Symbol("\uE9D9", "Accent"); mark.FontSize = 15; mark.Width = 28; seen.Children.Add(mark); TextBlock proof = new TextBlock(); Fold_(proof, t.Proof); proof.TextWrapping = TextWrapping.Wrap; proof.FontWeight = FontWeights.SemiBold; proof.LineHeight = 20; if (!whole) proof.FontSize = 13.5; StackPanel said = new StackPanel(); said.Children.Add(proof); if (t.Source != null) { TextBlock from = Small(Lang.T("Fonte: ") + t.Source); from.Margin = new Thickness(0, 3, 0, 0); said.Children.Add(from); } seen.Children.Add(said); plate.Child = seen; s.Children.Add(plate); }
            TextBlock what = new TextBlock(); Fold_(what, t.What); what.TextWrapping = TextWrapping.Wrap; what.LineHeight = 21; what.Margin = new Thickness(0, 12, 0, 0); s.Children.Add(what); if (t.Result != null) { DockPanel gave = new DockPanel(); gave.Margin = new Thickness(0, 12, 0, 0); TextBlock k = new TextBlock(); k.Text = Lang.T("Resultado aqui"); k.FontWeight = FontWeights.SemiBold; k.FontSize = 13.5; k.Margin = new Thickness(0, 0, 14, 0); gave.Children.Add(k); TextBlock v = Small(t.Result); v.TextWrapping = TextWrapping.Wrap; v.LineHeight = 19; gave.Children.Add(v); s.Children.Add(gave); } Grid g = new Grid(); g.Margin = new Thickness(0, 14, 0, 0); int n = 0; foreach (string[] x in new string[][] { new string[] { Lang.T("Ganho"), t.Gain }, new string[] { Lang.T("Risco"), t.Risk }, new string[] { Lang.T("Para desfazer"), t.Undo } }) if (x[1] != null) { g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel one = new StackPanel(); one.Margin = new Thickness(n == 0 ? 0 : 10, 0, 10, 0); TextBlock k = new TextBlock(); k.Text = x[0]; k.FontWeight = FontWeights.SemiBold; k.FontSize = 13.5; one.Children.Add(k); TextBlock v = Small(x[1]); v.TextWrapping = TextWrapping.Wrap; v.LineHeight = 19; v.Margin = new Thickness(0, 3, 0, 0); one.Children.Add(v); Grid.SetColumn(one, n++); g.Children.Add(one); }
            if (n > 0) s.Children.Add(g); if (t.Page == null) return; string to = t.Page; Button go = whole ? Main_(t.Label, delegate { Page(to); }) : Act(t.Label, delegate { Page(to); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 16, 0, 0); AutomationProperties.SetName(go, t.Label + ": " + t.Title); s.Children.Add(go);
        }
        static BoxBox.Rig SampleRig() { BoxBox.Rig r = new BoxBox.Rig(); r.Maker = Grand ? "ASUS" : "Lua Torta"; r.Model = Grand ? "System Product Name" : "Modelo 15"; r.Cpu = Grand ? "AMD Ryzen 7 9800X3D 8-Core Processor" : "AMD Ryzen 7 5800H"; r.Gpu = Grand ? "NVIDIA GeForce RTX 5090" : "NVIDIA GeForce RTX 3060 Laptop GPU"; r.Card = "nvidia"; r.Laptop = !Grand; r.Known = !Grand; r.Video = Grand ? 32 : 6; return r; }
    }
}
