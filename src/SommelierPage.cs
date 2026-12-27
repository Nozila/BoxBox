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
        BoxBox.Rig rig; bool rigged; string shownAdvice;
        void Advice_()
        {
            if (example) { rig = SampleRig(); if (checks == null) checks = new List<Check>(); } else { if (checks == null) LookAround(); if (rig == null && !rigged) { rigged = true; ThreadPool.QueueUserWorkItem(delegate { BoxBox.Rig found = null; try { found = BoxBox.Rig.Here(); } catch (Exception) { found = new BoxBox.Rig(); } Window.Dispatcher.BeginInvoke(new Action(delegate { rig = found; shownAdvice = null; if (page == "advice") Advice_(); })); }); } }
            StackPanel left = Get<StackPanel>("AdviceLeft"), right = Get<StackPanel>("AdviceRight"); bool waiting = rig == null || checks == null; string key = waiting + "|" + bookStamp + "|" + (checks == null ? -1 : checks.Count) + config.FanMode + config.GpuTune + config.GpuOffset + config.Ceiling + config.Thermostat + Moment_.ToString("ddHH"); if (key == shownAdvice) return; shownAdvice = key; left.Children.Clear(); right.Children.Clear();
            if (waiting) { Say("AdviceText", "Olhando as peças deste computador."); Part_(left, "Um momento", null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE950", "Lendo as peças e as partidas", "Leva alguns segundos na primeira vez.")); }); return; }
            Sommelier r = Sommelier.Make(rig, book, config, checks, last.Ready, Moment_); Say("AdviceText", r.Headline()); foreach (Tip t in r.Tips) { Border b = TipCard(t); b.Margin = new Thickness(0, left.Children.Count == 0 ? 0 : 14, 0, 0); left.Children.Add(b); }
            if (r.Tips.Count == 0) Part_(left, r.Hours < Sommelier.Enough ? "Ainda conhecendo o seu uso" : "Nada para mudar agora", null, delegate(StackPanel s) { s.Children.Add(r.Hours < Sommelier.Enough ? Nothing("\uE7FC", "Jogue com o Box Box aberto", "Com 1 hora medida eu já sei quem segura os seus jogos, a placa ou o processador, e recomendo a partir disso. Medi " + Clock.Say((int)(r.Hours * 3600)) + " até agora.") : Nothing("\uE73E", "Nenhuma medida pede ajuste", "Temperatura, memória e limites estão dentro do esperado. Se algo mudar, aparece aqui.")); });
            Part_(right, "Este computador", null, delegate(StackPanel s) { Fact(s, rig.Laptop ? "Notebook" : "Computador", rig.Computer); Fact(s, "Processador", Short(rig.Cpu)); Fact(s, "Placa de vídeo", rig.Gpu == "" ? "Sem leitura" : Short(rig.Gpu)); if (r.Hours >= Sommelier.Enough && r.CpuTemp > 0 && r.GpuTemp > 0) Fact(s, "Média jogando", r.CpuTemp.ToString("0") + " °C e " + r.GpuTemp.ToString("0") + " °C"); });
            foreach (string[] x in new string[][] { new string[] { "ready", "Dá para mudar aqui" }, new string[] { "other", "Fora do Box Box" }, new string[] { "no", "Não dá neste computador" } }) { List<Reachable> of = r.All.FindAll(delegate(Reachable y) { return y.State == x[0]; }); if (of.Count > 0) Part_(right, x[1], null, delegate(StackPanel s) { foreach (Reachable y in of) { StackPanel one = new StackPanel(); one.Margin = new Thickness(0, 7, 0, 5); TextBlock n = new TextBlock(); n.Text = y.Name; n.TextWrapping = TextWrapping.Wrap; one.Children.Add(n); TextBlock m = Small(y.Text); m.FontSize = 12.5; one.Children.Add(m); s.Children.Add(one); } }); }
        }
        void Fact(StackPanel to, string name, string value) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 5); TextBlock n = Small(name); n.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(n); TextBlock v = new TextBlock(); v.Text = value; v.TextAlignment = TextAlignment.Right; v.TextWrapping = TextWrapping.Wrap; d.Children.Add(v); to.Children.Add(d); }
        Border TipCard(Tip t)
        {
            Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(22, 18, 22, 18); StackPanel s = new StackPanel(); DockPanel head = new DockPanel(); head.Children.Add(Symbol(t.Kind == "wait" ? "\uE7BA" : t.Kind == "good" ? "\uE73E" : "\uE9D9", t.Kind == "wait" ? "Hot" : t.Kind == "good" ? "Good" : "SoftText")); TextBlock kind = Small(t.Kind == "wait" ? "Espere" : t.Kind == "good" ? "Já em uso" : "Vale testar"); kind.VerticalAlignment = VerticalAlignment.Center; kind.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(kind, Dock.Right); head.Children.Add(kind);
            TextBlock name = new TextBlock(); name.Text = t.Title; name.FontSize = 17; name.FontWeight = FontWeights.SemiBold; name.TextWrapping = TextWrapping.Wrap; name.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(name); s.Children.Add(head); TextBlock what = new TextBlock(); what.Text = Tied(t.What); what.TextWrapping = TextWrapping.Wrap; what.LineHeight = 21; what.Margin = new Thickness(0, 9, 0, 10); s.Children.Add(what);
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions[0].Width = new GridLength(112); foreach (string[] x in new string[][] { new string[] { "Medido aqui", t.Proof }, new string[] { "Ganho", t.Gain }, new string[] { "Risco", t.Risk }, new string[] { "Para desfazer", t.Undo } }) if (x[1] != null) { int row = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions[row].Height = GridLength.Auto; TextBlock k = Small(x[0]); k.Margin = new Thickness(0, 5, 0, 0); Grid.SetRow(k, row); g.Children.Add(k); TextBlock v = new TextBlock(); v.Text = Tied(x[1]); v.TextWrapping = TextWrapping.Wrap; v.FontSize = 13.5; v.LineHeight = 19; v.Margin = new Thickness(0, 5, 0, 0); Grid.SetRow(v, row); Grid.SetColumn(v, 1); g.Children.Add(v); }
            s.Children.Add(g); if (t.Page != null) { string to = t.Page; Button go = Act(t.Label, delegate { Page(to); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 14, 0, 0); AutomationProperties.SetName(go, t.Label + ": " + t.Title); s.Children.Add(go); } b.Child = s; return b;
        }
        static BoxBox.Rig SampleRig() { BoxBox.Rig r = new BoxBox.Rig(); r.Maker = Grand ? "ASUS" : "GIGABYTE"; r.Model = Grand ? "System Product Name" : "G5 MF"; r.Cpu = Grand ? "AMD Ryzen 7 9800X3D 8-Core Processor" : "12th Gen Intel(R) Core(TM) i5-12500H"; r.Gpu = Grand ? "NVIDIA GeForce RTX 5090" : "NVIDIA GeForce RTX 4050 Laptop GPU"; r.Card = "nvidia"; r.Laptop = !Grand; r.Known = !Grand; r.Video = Grand ? 32 : 6; return r; }
    }
}
