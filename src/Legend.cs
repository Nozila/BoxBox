using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// What each color means, with the colors that are in use right now.
    sealed partial class Ui
    {
        /// Resource, what it is, when it shows.
        internal static readonly string[][] Meanings =
        {
            new string[] { "Accent", Lang.T("Destaque"), Lang.T("O FPS, o que está escolhido e o botão principal da tela.") },
            new string[] { "Cpu", Lang.T("Processador"), Lang.T("Números, barras e linhas do processador, em qualquer página e no overlay.") },
            new string[] { "Gpu", Lang.T("Placa de vídeo"), Lang.T("O mesmo, para a placa de vídeo.") },
            new string[] { "Good", Lang.T("Está bem"), Lang.T("Algo deu certo, melhorou ou está sendo medido agora.") },
            new string[] { "Hot", Lang.T("Atenção"), Lang.T("Quente, no limite ou esperando você. Dá para continuar usando.") },
            new string[] { "Bad", Lang.T("Problema"), Lang.T("Precisa de você: quase desligando por calor, erro ou queda.") },
            new string[] { "SoftText", Lang.T("Sem cor"), Lang.T("Só informação, ou um número que ainda não foi lido.") }
        };
        /// The band of the tyre: the state, what to call the color, what it means.
        internal static readonly KeyValuePair<Mood, string[]>[] Bands =
        {
            new KeyValuePair<Mood, string[]>(Mood.Calm, new string[] { Lang.T("Esperando ou trabalhando"), Lang.T("O amarelo do Box Box.") }),
            new KeyValuePair<Mood, string[]>(Mood.Listening, new string[] { Lang.T("Ouvindo você"), Lang.T("O microfone está ligado agora.") }),
            new KeyValuePair<Mood, string[]>(Mood.Better, new string[] { Lang.T("Melhorou"), Lang.T("Uma medição mostrou ganho, ou uma tarefa terminou bem.") }),
            new KeyValuePair<Mood, string[]>(Mood.Record, new string[] { Lang.T("Recorde"), Lang.T("O melhor resultado já medido neste computador.") }),
            new KeyValuePair<Mood, string[]>(Mood.Focus, new string[] { Lang.T("Quieto ou com problema"), Lang.T("Fora do caminho durante o jogo, depois de uma queda ou quando ele errou.") })
        };
        FrameworkElement Dye(Brush solid, string resource, bool band)
        {
            Border b = new Border(); b.Width = band ? 10 : 14; b.Height = band ? 20 : 14; b.CornerRadius = new CornerRadius(band ? 3 : 7); b.VerticalAlignment = VerticalAlignment.Top; b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, band ? 1 : 3, 0, 0); b.BorderThickness = new Thickness(1); b.SetResourceReference(Border.BorderBrushProperty, "Line"); SolidColorBrush flat = solid as SolidColorBrush; if (flat != null && !dark && Math.Min(flat.Color.R, Math.Min(flat.Color.G, flat.Color.B)) > 225) b.SetResourceReference(Border.BorderBrushProperty, "SoftText"); /* white on a white card needs its edge */ if (resource != null) b.SetResourceReference(Border.BackgroundProperty, resource); else b.Background = solid; return b;
        }
        void Meaning(Panel to, FrameworkElement dye, string name, string text)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 6, 0, 6); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions[0].Width = new GridLength(30); g.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(dye, 0); dye.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(dye); StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = name; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); TextBlock t = Small(text); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(t); Grid.SetColumn(s, 1); g.Children.Add(s); to.Children.Add(g);
        }
        /// Two columns, in Settings: what a color means in the pages and over a game, and what the band of the tyre tells.
        FrameworkElement Meanings_()
        {
            Grid two = new Grid(); for (int i = 0; i < 3; i++) two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions[1].Width = new GridLength(28); StackPanel left = new StackPanel(), right = new StackPanel(); left.Children.Add(Group(Lang.T("No app e no overlay"), true)); foreach (string[] m in Meanings) Meaning(left, Dye(null, m[0], false), m[1], m[2]);
            Skin k = Palette.All[0].For(dark); right.Children.Add(Group(Lang.T("Na faixa do pneu"), true)); foreach (KeyValuePair<Mood, string[]> b in Bands) Meaning(right, Dye(new SolidColorBrush(Face.Of(k.Band(b.Key))), null, true), b.Value[0], b.Value[1]);
            TextBlock own = Small(Lang.T("No overlay, as cores do processador e da placa podem ser outras.")); own.TextWrapping = TextWrapping.Wrap; own.Margin = new Thickness(0, 10, 0, 0); right.Children.Add(own); Grid.SetColumn(right, 2); two.Children.Add(left); two.Children.Add(right); return two;
        }
    }
}
