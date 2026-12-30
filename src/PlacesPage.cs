using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The card "Lugares" of the tasks: where the computer is, by the network it is on, and which places it already knows. No GPS, and nothing leaves the computer.
    sealed partial class Ui
    {
        StackPanel taskPlaces; string placeMark, placeLost; bool placeRead, placeReading; int placeAt;
        static readonly string[] Common = { "casa", "trabalho", "faculdade", "escola", "loja" };
        /// Asks for the network of now, out of the way of the window. Once every half a minute, while somebody looks at the page.
        void PlaceLook_(bool again)
        {
            if (example || placeReading || !again && placeRead && unchecked(Environment.TickCount - placeAt) < 30000) return; placeReading = true; Behind_(delegate { string m = Moments.Here(); Window.Dispatcher.BeginInvoke(new Action(delegate { bool same = placeRead && placeMark == m && placeLost == null; placeReading = false; placeRead = true; placeMark = m; placeLost = null; placeAt = Environment.TickCount; if (!same) Places_(); })); }, delegate(string say) { placeReading = false; placeRead = true; placeMark = null; placeLost = say; placeAt = Environment.TickCount; Places_(); });
        }
        /// How each place is, in words. here: the network of now.
        internal static string PlaceSays(Site s, string here, List<Chore> chores)
        {
            int n = chores.FindAll(delegate(Chore c) { return c.On && c.Eye == "place|" + s.Name; }).Count; string at = here != null && s.Marks.Contains(here) ? Lang.T("O computador está aqui agora") : s.Marks.Count == 0 ? Lang.T("Ainda sem rede conhecida") : s.Marks.Count == 1 ? Lang.T("1 rede conhecida") : s.Marks.Count + Lang.T(" redes conhecidas"); return at + (n == 0 ? "" : n == 1 ? Lang.T(", 1 tarefa espera por ele") : ", " + n + Lang.T(" tarefas esperam por ele"));
        }
        void Places_()
        {
            StackPanel s = taskPlaces; if (s == null) return; Glide.Clear(s); PlaceLook_(false); bool reading = Waits_ || !example && !placeRead, none = example && staged_ == "desligado" || !example && placeRead && placeMark == null; string here = example ? none || reading ? null : "a" : placeMark; Action<Action<Diary>> keep = delegate(Action<Diary> f) { Keep(delegate(Diary d) { f(d); d.Dirty = true; }); };
            foreach (Site x in diary.Sites)
            {
                Site p = x; if (s.Children.Count > 0) s.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); Button gone = Tiny("\uE74D", Lang.T("Esquecer este lugar: ") + Moments.Spell(p.Name), true, delegate { keep(delegate(Diary y) { y.Sites.RemoveAll(delegate(Site z) { return z.Name == p.Name; }); }); }); gone.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(gone, Dock.Right); d.Children.Add(gone); bool now = here != null && p.Marks.Contains(here); TextBlock g = Symbol(p.Name == "casa" ? "\uE80F" : "\uE707", now ? "Accent" : "SoftText"); g.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(g);
                StackPanel w = new StackPanel(); TextBlock name = new TextBlock(); name.Text = Talk.Upper(Moments.Spell(p.Name)); name.FontWeight = FontWeights.SemiBold; w.Children.Add(name); TextBlock how = Small(PlaceSays(p, here, diary.Chores)); how.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetLiveSetting(how, AutomationLiveSetting.Polite); w.Children.Add(how); d.Children.Add(w); s.Children.Add(d);
            }
            if (reading) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Reading_(Lang.T("Vendo em que rede o computador está"), Lang.T("Só olho o roteador em que ele já está ligado."))); return; }
            if (none) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Nothing("\uE783", Lang.T("Não achei a rede daqui"), placeLost ?? Lang.T("Ligue o Wi-Fi ou o cabo. Sem rede eu não reconheço nenhum lugar, e as tarefas esperam."))); Button r = Retry_(delegate { placeRead = false; PlaceLook_(true); Places_(); }); r.HorizontalAlignment = HorizontalAlignment.Left; r.Margin = new Thickness(34, 0, 0, 8); s.Children.Add(r); return; }
            if (diary.Sites.Exists(delegate(Site x) { return x.Marks.Contains(here); })) return; if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Nothing("\uE707", diary.Sites.Count == 0 ? Lang.T("Nenhum lugar ainda") : Lang.T("Não conheço este lugar"), Lang.T("Diga onde o computador está agora. Depois dá para pedir: quando eu chegar em casa, me lembra do lixo. Sem GPS, só pela rede."))); WrapPanel all = new WrapPanel(); all.Margin = new Thickness(34, 0, 0, 2); foreach (string k in Common) { string n = k; Button b = Chip(Talk.Upper(Moments.Spell(n)), delegate { keep(delegate(Diary y) { Moments.Learn(y, n, here); }); }); AutomationProperties.SetName(b, Lang.T("O computador está em: ") + Moments.Spell(n)); all.Children.Add(b); } s.Children.Add(all);
        }
    }
}
