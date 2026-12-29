using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BoxBox
{
    /// The window: what holds the processor, on the page of performance.
    sealed partial class Ui
    {
        TextBlock holdTitle, holdText, holdPast; Border holdDot; readonly List<TextBlock> holdValues = new List<TextBlock>(); readonly List<Meter> holdBars = new List<Meter>(); bool heldWired;
        void WireHold()
        {
            if (heldWired) return; heldWired = true; StackPanel to = Get<StackPanel>("HoldArea"); Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(22, 17, 22, 17); b.Margin = new Thickness(0, 14, 0, 0); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel said = new StackPanel(); TextBlock head = new TextBlock(); head.Text = Lang.T("O que segura o processador"); head.Style = (Style)Window.Resources["CardHead"]; head.Margin = new Thickness(0, 0, 0, 10); said.Children.Add(head);
            DockPanel line = new DockPanel(); holdDot = new Border(); holdDot.Width = holdDot.Height = 9; holdDot.CornerRadius = new CornerRadius(4.5); holdDot.VerticalAlignment = VerticalAlignment.Top; holdDot.Margin = new Thickness(0, 8, 10, 0); line.Children.Add(holdDot); holdTitle = new TextBlock(); holdTitle.FontSize = 17; holdTitle.FontWeight = FontWeights.SemiBold; holdTitle.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetLiveSetting(holdTitle, AutomationLiveSetting.Polite); line.Children.Add(holdTitle); said.Children.Add(line);
            holdText = Small(""); holdText.Margin = new Thickness(0, 5, 0, 0); holdText.LineHeight = 19; said.Children.Add(holdText); holdPast = Small(""); holdPast.Margin = new Thickness(0, 10, 0, 0); said.Children.Add(holdPast); g.Children.Add(said);
            StackPanel rest = new StackPanel(); rest.VerticalAlignment = VerticalAlignment.Center; string[] names = { Lang.T("Clock garantido"), Lang.T("Trabalhando"), Lang.T("Descanso leve"), Lang.T("Descanso profundo"), Lang.T("Núcleos guardados") }, about = { Lang.T("O que o Windows garante hoje, comparado com o melhor que cada núcleo já garantiu neste computador."), Lang.T("Parte do tempo em que os núcleos tinham o que fazer."), Lang.T("Estados C1 e C2: volta ao trabalho na hora."), Lang.T("Estado C3: gasta o mínimo. Mais disso, menos calor parado."), Lang.T("Núcleos que o Windows deixou de lado para poupar energia.") };
            for (int i = 0; i < names.Length; i++) { Grid r = new Grid(); r.Margin = new Thickness(0, 4, 0, 4); r.ToolTip = about[i]; r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) }); r.ColumnDefinitions.Add(new ColumnDefinition()); r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) }); TextBlock n = Small(names[i]); n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; r.Children.Add(n); Meter m = new Meter(); m.Height = 6; m.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(m, 1); r.Children.Add(m); TextBlock v = new TextBlock(); v.FontWeight = FontWeights.SemiBold; v.FontSize = 13; v.TextAlignment = TextAlignment.Right; Grid.SetColumn(v, 2); r.Children.Add(v); holdBars.Add(m); holdValues.Add(v); rest.Children.Add(r); }
            Grid.SetColumn(rest, 2); g.Children.Add(rest); b.Child = g; to.Children.Add(b);
        }
        void Hold_(Stats s)
        {
            if (example && s.CpuHold == "") { s.CpuHold = "hot"; s.CpuPromise = 100; s.Rest1 = 9; s.Rest2 = 6; s.Rest3 = 21; s.Idle = 36; s.CpuUse = 64; s.Parked = 0; if (s.CpuTemp <= 0) s.CpuTemp = 94; if (s.Ceiling <= 0) s.Ceiling = 95; }
            WireHold(); holdTitle.Text = Rein.Title(s); holdText.Text = Tied(Rein.Text(s)); holdDot.SetResourceReference(Border.BackgroundProperty, s.CpuHold == "" ? "Track" : Rein.Hot(s.CpuHold) ? "Hot" : Rein.Held(s.CpuHold) || s.CpuHold == "watts" ? "Gpu" : "Good");
            Session q = book.Sessions.Find(delegate(Session x) { return x.CpuSeen >= 60; }); string past = Rein.Past(q); holdPast.Text = past == null ? "" : Lang.T("Na última partida medida, ") + q.Title() + ": " + past + "."; holdPast.Visibility = If(past != null);
            int all = Environment.ProcessorCount; double light = s.Rest1 < 0 && s.Rest2 < 0 ? -1 : Math.Max(0, s.Rest1) + Math.Max(0, s.Rest2); double[] v = { s.CpuPromise, s.CpuUse, light, s.Rest3, s.Parked < 0 ? -1 : 100.0 * s.Parked / all }; for (int i = 0; i < v.Length; i++) { holdBars[i].Set(Math.Max(0, v[i]) / 100, i == 0 && v[i] >= 0 && v[i] <= 97 ? "Hot" : i == 1 ? "Cpu" : "Text"); holdValues[i].Text = v[i] < 0 ? Lang.T("sem leitura") : i == 4 ? s.Parked + Lang.T(" de ") + all : Num(Math.Min(100, v[i]), "0") + "%"; }
        }
    }
}
