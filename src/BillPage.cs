using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// How the assistant speaks and how much of the AI was used, in the settings of the assistant.
    sealed partial class Ui
    {
        internal Bill sampleBill; string billNote; bool billGone;
        Bill Bill_ { get { return example ? sampleBill ?? new Bill() : Bill.Now; } }
        void MannerBox()
        {
            string[] names = Array.ConvertAll(Manner.All, delegate(string[] m) { return m[1]; }); ComboBox tone = Options(names, delegate { return Manner.At(S_.Tone); }, delegate(int v) { Set(delegate(Habits h) { h.Tone = Manner.All[v][0]; }); }); tone.Width = 220; AutomationProperties.SetName(tone, Lang.T("Jeito de falar"));
            TextBox own = new TextBox(); own.MaxLength = 300; own.MaxWidth = 380; own.Height = 66; own.TextWrapping = TextWrapping.Wrap; own.VerticalContentAlignment = VerticalAlignment.Top; own.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; AutomationProperties.SetName(own, Lang.T("Com as suas palavras")); assistShow.Add(delegate { if (!own.IsKeyboardFocused) own.Text = S_.Style ?? ""; }); own.LostKeyboardFocus += delegate { if (own.Text.Trim() != (S_.Style ?? "")) Set(delegate(Habits h) { h.Style = own.Text; }); }; Grid box = (Grid)Hinted(own, Lang.T("Me chama de chefe e não usa exclamação")); ((TextBlock)box.Children[1]).VerticalAlignment = VerticalAlignment.Top; ((TextBlock)box.Children[1]).Margin = new Thickness(12, 9, 10, 0);
            Box(Lang.T("Jeito de falar"), Live_(Lang.T("Personalidade"), delegate { return Manner.All[Manner.At(S_.Tone)][2]; }, tone), Line(Lang.T("Tamanho das respostas"), Lang.T("No modo Economia, elas são sempre curtas."), Segments(new string[] { Lang.T("Curtas"), Lang.T("Normais"), Lang.T("Detalhadas") }, delegate { return S_.Length + 1; }, delegate(int v) { Set(delegate(Habits h) { h.Length = v - 1; }); })), Line(Lang.T("Com as suas palavras"), Lang.T("Até 300 letras. Muda só o jeito, nunca os fatos nem o que ele pode fazer."), box),
                Word(delegate { return Lang.T("Vale para o que a IA escreve. Timer, contas e o estado do computador saem prontos, sem IA, e continuam iguais. Também dá para pedir na conversa: “fala mais curto”."); }, null));
        }
        void BillBox()
        {
            StackPanel head = new StackPanel(); head.Margin = new Thickness(0, 14, 0, 14); Grid g = new Grid(); TextBlock[] big = new TextBlock[4], small = new TextBlock[4]; for (int i = 0; i < 4; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel s = new StackPanel(); big[i] = new TextBlock(); big[i].FontSize = 22; big[i].FontWeight = FontWeights.SemiBold; small[i] = Small(""); small[i].TextWrapping = TextWrapping.Wrap; s.Children.Add(big[i]); s.Children.Add(small[i]); Grid.SetColumn(s, i); g.Children.Add(s); } head.Children.Add(g);
            Columns chart = new Columns(); chart.Height = 118; chart.Margin = new Thickness(0, 18, 0, 0); AutomationProperties.SetName(chart, Lang.T("Consultas por dia nos últimos 30 dias")); head.Children.Add(chart); StackPanel rows_ = new StackPanel();
            TextBlock none = Word(delegate { Bill b = Bill_; return b.Since(30).Calls + b.Since(30).Fails + b.Alone(30) > 0 ? null : Lang.T("Ainda não houve nenhuma consulta. Quando houver, aqui aparece quanto foi por dia e por modelo."); }, null);
            assistShow.Add(delegate
            {
                Bill b = Bill_; Used day = b.Today(true), month = b.Since(30); int alone = b.Alone(30), all = month.Calls + alone; head.Visibility = If(month.Calls + month.Fails > 0); if (month.Calls + month.Fails == 0) { rows_.Children.Clear(); rows_.Visibility = Visibility.Collapsed; return; } rows_.Visibility = Visibility.Visible;
                big[0].Text = day.Calls.ToString("N0", Br_); small[0].Text = Lang.T("Consultas hoje"); big[1].Text = month.Calls.ToString("N0", Br_); small[1].Text = Lang.T("Em 30 dias"); big[2].Text = month.In + month.Out > 0 ? Bill.Big(month.In + month.Out) : Lang.T("Sem dado"); small[2].Text = month.In + month.Out > 0 ? Lang.T("Tokens em 30 dias") : Lang.T("Os serviços não informaram"); big[3].Text = (all == 0 ? 0 : (int)Math.Round(100.0 * alone / all)) + "%"; small[3].Text = Lang.T("Respondido sem IA"); big[3].ToolTip = alone + Lang.T(" respostas prontas em 30 dias"); DateTime today = Bill.Clock().Date; chart.Set(b.Each(30), delegate(int i) { return today.AddDays(i - 29).ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.'); }, Bill.Times);
                rows_.Children.Clear(); foreach (Used u in b.Models(30)) { if (rows_.Children.Count > 0) rows_.Children.Add(Rule()); if (rows_.Children.Count > 14) break; Maker m = Maker.Get(u.Maker); rows_.Children.Add(Item(u.Model ?? m.Name, m.Name.Split(',')[0], Bill.Tell(u) + ".", null, new Border())); }
            });
            int[] most = { 0, 25, 50, 100, 200, 500 }; ComboBox limit = Options(Array.ConvertAll(most, delegate(int n) { return n == 0 ? Lang.T("Sem limite") : n + Lang.T(" por dia"); }), delegate { int i = Array.IndexOf(most, Bill_.Most); return Math.Max(0, i); }, delegate(int v) { if (example) return; billNote = Bill.Edit(delegate(Bill b) { b.Most = most[v]; }) ? null : Lang.T("Não consegui gravar. Tente de novo."); ShowAssist(); }); AutomationProperties.SetName(limit, Lang.T("Limite de consultas por dia"));
            Button wipe = Act(Lang.T("Apagar o registro"), delegate { if (!billGone) { billGone = true; ShowAssist(); return; } billGone = false; if (example) return; billNote = Bill.Edit(delegate(Bill b) { b.List.Clear(); b.Ticks.Clear(); b.Told.Clear(); }) ? Lang.T("Registro apagado.") : Lang.T("Não consegui gravar. Tente de novo."); ShowAssist(); }), keep = Act(Lang.T("Não"), delegate { billGone = false; ShowAssist(); }); assistShow.Add(delegate { wipe.Content = billGone ? Lang.T("Apagar") : Lang.T("Apagar o registro"); keep.Visibility = If(billGone); wipe.IsEnabled = Bill_.List.Count > 0; });
            Box(Lang.T("Uso da IA"), none, head, rows_, Live_(Lang.T("Limite de consultas na internet"), delegate { return Maker.Get(example ? "gemini" : Thinker.Now.Use).Local ? Lang.T("Com um modelo deste computador não há limite: nada é cobrado.") : Lang.T("Ao chegar nele, a IA descansa até o dia seguinte. Um pedido pode usar mais de uma consulta."); }, limit), Live_(Lang.T("Registro"), delegate { return billNote ?? Lang.T("Só a quantidade, nunca o que você perguntou. Fica neste computador por 90 dias. O preço só aparece quando o serviço informa."); }, Side(keep, wipe)));
        }
        static readonly System.Globalization.CultureInfo Br_ = Lang.Culture;
        /// For the pictures: a month of somebody who uses it every day.
        internal static Bill SampleBill()
        {
            Bill b = new Bill(); DateTime n = Bill.Clock(); Random r = new Random(7); for (int i = 0; i < 27; i++) { string d = n.AddDays(-i).ToString("yyyy-MM-dd"); int c = i % 7 == 3 ? 0 : 4 + r.Next(22); if (c > 0) b.List.Add(new Used { Day = d, Maker = "gemini", Model = "gemini-helium", Calls = c, In = c * 1850, Out = c * 210, Ms = c * 1700, Fails = i == 5 ? 2 : 0 }); if (i % 3 == 0) b.List.Add(new Used { Day = d, Maker = Motor.Id, Model = "Qwen3-4B-Q4_K_M", Calls = 3, In = 3900, Out = 700, Ms = 7200 }); b.List.Add(new Used { Day = d, Maker = Bill.Rules, Calls = 6 + r.Next(12) }); } return b;
        }
    }
}
