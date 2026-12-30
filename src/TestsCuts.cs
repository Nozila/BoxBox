using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    static partial class Tests
    {
        /// What measures the pages: it finds the words that do not fit, and does not complain of the ones that do.
        static void Cuts_T()
        {
            double small = Ui.Broad_(new string[] { "Não", "Sim" }, 190, 320), large = Ui.Broad_(new string[] { "Não", "Desligado, a não ser que o jogo peça" }, 190, 320); Check("lista de escolhas: cresce com o nome mais comprido, até um limite", small == 190 && large > 190 && Ui.Broad_(new string[] { new string('m', 200), null }, 190, 320) == 320);
            string said = ""; Exception fell = null; System.Threading.Thread own = new System.Threading.Thread(delegate()
            {
                try
                {
                    Func<string, double, bool, TextTrimming, TextBlock> laid = delegate(string s, double w, bool wraps, TextTrimming trim) { TextBlock t = new TextBlock(); t.Text = s; t.FontFamily = new System.Windows.Media.FontFamily("Segoe UI"); t.FontSize = 13; t.TextWrapping = wraps ? TextWrapping.Wrap : TextWrapping.NoWrap; t.TextTrimming = trim; t.Measure(new Size(w, 400)); t.Arrange(new Rect(0, 0, w, Math.Max(20, t.DesiredSize.Height))); return t; };
                    if (Cuts.Of(laid("Ajustar a placa", 300, false, TextTrimming.None)) != null) said += "o que cabe foi acusado; "; if (Cuts.Of(laid("Ajustar a placa de vídeo", 40, false, TextTrimming.CharacterEllipsis)) == null) said += "reticências passaram; "; if (Cuts.Of(laid("Ajustar a placa de vídeo", 40, false, TextTrimming.None)) == null) said += "cortado sem reticências passou; "; if (Cuts.Of(laid("Uma frase que tem lugar para quebrar", 120, true, TextTrimming.None)) != null) said += "quebra entre palavras foi acusada; "; if (Cuts.Of(laid("Desproporcionalmente", 40, true, TextTrimming.None)) == null) said += "palavra partida passou; "; if (Cuts.Of(laid("\uE70D\uE70D\uE70D", 5, false, TextTrimming.None)) != null) said += "ícone foi acusado; ";
                    TextBlock named = laid("Um nome de jogo muito comprido", 40, false, TextTrimming.CharacterEllipsis); named.ToolTip = named.Text; if (Cuts.Of(named) != null) said += "nome que o ponteiro mostra inteiro foi acusado; ";
                    Func<string, string> under = delegate(string what) { TextBlock name = new TextBlock(), note = new TextBlock(); name.Text = what; note.Text = "Menos ruído, menos força"; name.TextWrapping = note.TextWrapping = TextWrapping.Wrap; StackPanel both = new StackPanel(); both.Children.Add(name); both.Children.Add(note); DockPanel in_ = new DockPanel(); in_.Children.Add(both); System.Windows.Controls.Button b = new System.Windows.Controls.Button(); b.Content = in_; b.Width = 110; b.Measure(new Size(110, 400)); b.Arrange(new Rect(0, 0, 110, b.DesiredSize.Height)); return (Cuts.Of(name) == null ? "" : "nome ") + (Cuts.Of(note) == null ? "" : "explicação"); };
                    if (under("Silencioso") != "") said += "explicação em duas linhas foi acusada; "; if (under("Desligar a placa agora") != "nome ") said += "nome de botão em duas linhas passou; ";
                    Func<string, double, bool, string> pair = delegate(string right, double w, bool common) { TextBlock head = new TextBlock(), side = new TextBlock(); head.Text = "Lista de desejos da Steam"; side.Text = right; side.TextWrapping = TextWrapping.Wrap; Panel p; if (common) { head.TextWrapping = TextWrapping.Wrap; p = new Header_(head, side); } else { p = new Grid(); p.Children.Add(head); side.HorizontalAlignment = HorizontalAlignment.Right; p.Children.Add(side); } p.Measure(new Size(w, 400)); p.Arrange(new Rect(0, 0, w, p.DesiredSize.Height)); return string.Join(" / ", Cuts.All(p, w).ToArray()) + (common && p.DesiredSize.Height > 30 ? "embaixo" : ""); };
                    string far = "Ana (ana.a.jardineira@example.com), 2 com desconto"; if (!pair(far, 340, false).Contains("por cima de")) said += "texto por cima de texto passou; "; if (pair("31 jogos", 340, false) != "") said += "textos lado a lado foram acusados; "; if (pair("31 jogos", 400, true) != "") said += "cabeçalho que cabe mudou; "; if (pair(far, 340, true) != "embaixo") said += "cabeçalho comprido: " + pair(far, 340, true) + "; ";
                    Func<int, int, string> rows = delegate(int tall, int kind) { System.Windows.Controls.Primitives.UniformGrid g = kind == 0 ? new System.Windows.Controls.Primitives.UniformGrid() : new Tiers_(); g.Columns = 2; for (int i = 0; i < 6; i++) { TextBlock t = new TextBlock(); t.Text = "Aviso número " + (i + 1); t.VerticalAlignment = VerticalAlignment.Top; t.Height = i == 2 ? tall : 20; StackPanel s = new StackPanel(); s.Children.Add(t); g.Children.Add(s); } g.Measure(new Size(400, 900)); g.Arrange(new Rect(0, 0, 400, g.DesiredSize.Height)); return string.Join(" / ", Cuts.All(g, 400).ToArray()); };
                    if (!rows(90, 0).Contains("fileiras")) said += "buraco entre fileiras passou; "; if (rows(90, 1) != "") said += "fileiras de altura própria foram acusadas: " + rows(90, 1) + "; ";
                    Func<double, string> bar = delegate(double left) { StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; for (int i = 0; i < 2; i++) { TextBlock t = new TextBlock(); t.Text = i == 0 ? "Agente" : "Jogos"; t.Margin = new Thickness(i == 0 ? left : 12, 0, i == 0 ? 12 : 8, 0); s.Children.Add(t); } Border b = new Border(); b.Background = System.Windows.Media.Brushes.Black; b.HorizontalAlignment = HorizontalAlignment.Center; b.Child = s; b.Measure(new Size(300, 40)); b.Arrange(new Rect(0, 0, 300, 40)); return string.Join(" / ", Cuts.All(b, 300).ToArray()); };
                    if (bar(8) != "") said += "barra com folga igual foi acusada: " + bar(8) + "; "; if (!bar(20).Contains("folga de")) said += "barra torta passou; ";
                    Trace graph = new Trace(); int[] flat = new int[200], high = new int[200]; for (int i = 0; i < 200; i++) { flat[i] = 250; high[i] = i % 3 == 0 ? 1500 : 260; } graph.Set(flat, high); graph.Measure(new Size(600, 100)); graph.Arrange(new Rect(0, 0, 600, 100)); string drawn = string.Join(" / ", Cuts.All(graph, 600).ToArray()); if (drawn != "") said += "rótulos do gráfico: " + drawn + "; "; List<double> spots = new List<double>(); if (!Trace.Room(spots, 80, 17) || Trace.Room(spots, 70, 17) || !Trace.Room(spots, 60, 17)) said += "rótulo que encosta não foi tirado; ";
                    List<string> known = new List<string> { "Lua Torta" }; if (Cuts.Swollen("3", known) != "888" || Cuts.Swollen("31 jogos", known) != "888 jogos" || Cuts.Swollen("40 FPS", known) != "40 FPS" || Cuts.Swollen("3 h 2 min", known) != "3 h 2 min" || !Cuts.Swollen("Lua Torta", known).StartsWith("Lua Torta:")) said += "mudança com a página aberta mal feita; ";
                }
                catch (Exception e) { fell = e; }
            }); own.SetApartmentState(System.Threading.ApartmentState.STA); own.Start(); own.Join(); Check("medida do que não cabe: " + (fell != null ? fell.Message : said == "" ? "acha o cortado e deixa o que cabe" : said), fell == null && said == "");
        }
    }
}
