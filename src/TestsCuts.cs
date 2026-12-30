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
                }
                catch (Exception e) { fell = e; }
            }); own.SetApartmentState(System.Threading.ApartmentState.STA); own.Start(); own.Join(); Check("medida do que não cabe: " + (fell != null ? fell.Message : said == "" ? "acha o cortado e deixa o que cabe" : said), fell == null && said == "");
        }
    }
}
