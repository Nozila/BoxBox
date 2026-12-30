using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// What the agent is doing and what it did, step by step, inside the conversation it belongs to.
    sealed partial class Ui
    {
        Journey running; DateTime runningStamp; Dictionary<string, Journey> walked; DateTime walkedStamp; readonly HashSet<string> unfolded = new HashSet<string>(); // unfolded: what the person opened, a whole request or one step of it
        Border liveCard; Face liveFace; Button liveStop; TextBlock liveNow, liveHere, liveWhy, liveNext, liveTime; StackPanel liveRows; readonly List<string> liveSigns = new List<string>();
        /// Once in each round of the window. It tells the agent that somebody is looking, and without that nothing is written.
        void Follow_()
        {
            if (example) return; Journey was = running; if (page != "talk" && !Hubs_ || !Window.IsVisible || !Reach.Busy) { running = null; runningStamp = DateTime.MinValue; } else
            {
                Reach.One.Look(); string f = System.IO.Path.Combine(Folder, Journal.Live); DateTime t; try { t = File.GetLastWriteTimeUtc(f); } catch (IOException) { t = runningStamp; } catch (UnauthorizedAccessException) { t = runningStamp; } if (t != runningStamp) { Journey j = Journal.Reading(Folder); if (j != null) { running = j; runningStamp = t; } }
            }
            if ((was == null ? null : was.Id) != (running == null ? null : running.Id)) shownTalk = null; else if (running != null && liveCard != null && liveCard.Parent != null) LiveNow_(running);
        }
        Journey Walked(string id)
        {
            if (example && wayWalks.ContainsKey(id)) return wayWalks[id]; if (example) return sampleWalk != null && sampleWalk.Id == id ? sampleWalk : null; DateTime t; try { t = File.GetLastWriteTimeUtc(System.IO.Path.Combine(Folder, Journal.Name)); } catch (IOException) { t = DateTime.MinValue; } catch (UnauthorizedAccessException) { t = DateTime.MinValue; }
            if (walked == null || t != walkedStamp) { walkedStamp = t; walked = new Dictionary<string, Journey>(); foreach (Journey x in Journal.Load(Folder)) walked[x.Id] = x; } Journey j; return walked.TryGetValue(id, out j) ? j : null;
        }
        Border Plate_(UIElement inside) { Border b = new Border(); b.CornerRadius = new CornerRadius(16); b.Margin = new Thickness(0, 6, 0, 0); b.MaxWidth = 620; b.HorizontalAlignment = HorizontalAlignment.Left; b.SetResourceReference(Border.BackgroundProperty, "Fill"); b.Child = inside; return b; }

        // ---- the one of now
        /// What is being done is said in the conversation, with the button that stops it right beside; the steps, with their reasons, go to the panel of the work.
        void LiveCard_(StackPanel talk, StackPanel side, Journey j)
        {
            liveSigns.Clear(); DockPanel line = new DockPanel(); line.HorizontalAlignment = HorizontalAlignment.Left; line.Margin = new Thickness(0, 16, 0, 4); liveFace = Talker_(Going_(j)); liveFace.Margin = new Thickness(0, 0, 14, 0); line.Children.Add(liveFace); liveStop = Act(Lang.T("Parar"), delegate { liveStop.IsEnabled = false; liveStop.Content = Lang.T("Parando…"); if (!example) Reach.Stop(); }); liveStop.VerticalAlignment = VerticalAlignment.Center; liveStop.Margin = new Thickness(18, 0, 0, 0); liveStop.ToolTip = Lang.T("Para o que o agente está fazendo no computador"); AutomationProperties.SetName(liveStop, Lang.T("Parar o agente")); DockPanel.SetDock(liveStop, Dock.Right); line.Children.Add(liveStop);
            StackPanel words = new StackPanel(); words.VerticalAlignment = VerticalAlignment.Center; words.MaxWidth = 520; liveNow = new TextBlock(); liveNow.FontSize = 15.5; liveNow.FontWeight = FontWeights.SemiBold; liveNow.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetLiveSetting(liveNow, AutomationLiveSetting.Polite); liveTime = Small(""); words.Children.Add(liveNow); words.Children.Add(liveTime); line.Children.Add(words); talk.Children.Add(line);
            StackPanel s = new StackPanel(); liveRows = new StackPanel(); liveRows.Margin = new Thickness(-10, 0, -10, 0); s.Children.Add(liveRows); DockPanel here = new DockPanel(); here.Margin = new Thickness(0, 6, 0, 0); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 8; dot.SetResourceReference(Shape.FillProperty, "Accent"); dot.VerticalAlignment = VerticalAlignment.Top; dot.Margin = new Thickness(2, 7, 14, 0); here.Children.Add(dot); StackPanel told = new StackPanel(); liveHere = new TextBlock(); liveHere.FontSize = 14; liveHere.FontWeight = FontWeights.SemiBold; liveHere.TextWrapping = TextWrapping.Wrap; liveWhy = Small(""); liveNext = Small(""); told.Children.Add(liveHere); foreach (TextBlock t in new TextBlock[] { liveWhy, liveNext }) { t.Margin = new Thickness(0, 2, 0, 0); told.Children.Add(t); } here.Children.Add(told); s.Children.Add(here); liveCard = new Border(); liveCard.Child = s; if (side == null) { liveCard.Margin = new Thickness(Indent, 4, 0, 0); side = talk; } side.Children.Add(liveCard); LiveNow_(j);
        }
        static void Put_(TextBlock t, string s) { if (t.Text != (s ?? "")) t.Text = s ?? ""; Visibility v = If(!string.IsNullOrEmpty(s)); if (t.Visibility != v) t.Visibility = v; }
        /// Only what changed is touched, so nothing blinks and what was opened stays open.
        void LiveNow_(Journey j)
        {
            Stride now = j.Steps.FindLast(delegate(Stride x) { return x.Open; }); int gone = example || j.Wait != null ? 0 : Math.Max(0, unchecked(Environment.TickCount - j.At)); string doing = j.Wait != null ? Lang.T("Esperando você: ") + j.Wait : j.Now ?? Lang.T("Começando"); Put_(liveNow, doing); Put_(liveHere, doing); Put_(liveWhy, now == null ? null : now.Why); Put_(liveNext, j.Ahead == null ? null : Lang.T("Depois: ") + string.Join(", ", j.Ahead.ConvertAll<string>(Talk.Lower).ToArray())); Put_(liveTime, (j.Steps.Count == 0 ? "" : Lang.T("Passo ") + (j.Cut + j.Steps.Count) + ", ") + Journey.Lasted(j.Ms + gone)); if (liveFace != null) liveFace.Mood = Going_(j);
            ScrollViewer s = Get<ScrollViewer>("TalkScroll"); bool low = s.ScrollableHeight - s.VerticalOffset < 60; List<Stride> past = j.Steps.FindAll(delegate(Stride x) { return !x.Open; }); int most = unfolded.Contains(j.Id) ? past.Count : 8, cut = Math.Max(0, past.Count - most); if (cut > 0) past.RemoveRange(0, cut); if (Rows_(liveRows, liveSigns, j, past, cut) && low) s.ScrollToEnd();
        }
        /// The first row, when there is one, says how many are hidden. true when something changed.
        bool Rows_(StackPanel to, List<string> signs, Journey j, List<Stride> l, int cut)
        {
            List<string> want = new List<string>(); int head = cut > 0 ? 1 : 0; if (cut > 0) want.Add("+" + cut); foreach (Stride x in l) want.Add(x.N + "|" + x.State + x.Times + unfolded.Contains(j.Id + "/" + x.N) + x.Got + x.Asked); bool any = false, had = signs.Count > 0 && signs[0][0] == '+';
            if (head == 1 && !had) { signs.Insert(0, "+"); to.Children.Insert(0, new Border()); } else if (head == 0 && had) { signs.RemoveAt(0); to.Children.RemoveAt(0); any = true; } while (signs.Count > head && l.Count > 0 && int.Parse(signs[head].Split('|')[0]) < l[0].N) { signs.RemoveAt(head); to.Children.RemoveAt(head); any = true; } /* the oldest left */
            for (int i = 0; i < want.Count; i++) { if (i < signs.Count && signs[i] == want[i]) continue; any = true; UIElement row = i < head ? More_(j.Id, cut) : Step_(j, l[i - head], true); if (i < signs.Count) { signs[i] = want[i]; to.Children.RemoveAt(i); to.Children.Insert(i, row); } else { signs.Add(want[i]); to.Children.Add(row); } }
            while (signs.Count > want.Count) { signs.RemoveAt(signs.Count - 1); to.Children.RemoveAt(to.Children.Count - 1); any = true; } return any;
        }
        UIElement More_(string id, int cut) { Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(34, 5, 10, 6); b.Content = Small(cut == 1 ? Lang.T("Mostrar o primeiro") : Lang.T("Mostrar os ") + cut + Lang.T(" primeiros")); b.Click += delegate { unfolded.Add(id); if (running != null && running.Id == id) LiveNow_(running); }; return b;
        }

        // ---- one step
        static string Sign_(string state) { return state == "ok" ? "\uE73E" : state == "none" ? "\uE738" : state == "stop" ? "\uE71A" : state == "doubt" ? "\uE897" : "\uE711"; }
        static string Word_(string state) { return state == "fail" ? Lang.T("não deu certo") : state == "none" ? Lang.T("sem efeito") : state == "skip" ? Lang.T("não fiz") : state == "doubt" ? Lang.T("ainda faltava") : state == "stop" ? Lang.T("interrompido") : ""; }
        /// slim: in a narrow place the name takes the lines it needs, and what went wrong is said under it.
        UIElement Step_(Journey j, Stride x, bool slim = false)
        {
            string key = j.Id + "/" + x.N, word = Word_(x.State); bool below = slim && word != "", open = unfolded.Contains(key), good = x.State == "ok"; DockPanel d = new DockPanel(); TextBlock g = new TextBlock(); g.Style = (Style)Window.Resources["Glyph"]; g.Text = Sign_(x.State); g.FontSize = 12; g.Width = 24; g.VerticalAlignment = VerticalAlignment.Top; g.Margin = new Thickness(0, 4, 0, 0); g.SetResourceReference(TextBlock.ForegroundProperty, good ? "SoftText" : "Text"); DockPanel.SetDock(g, Dock.Left); d.Children.Add(g);
            string side = (x.Times > 1 ? x.Times + Lang.T(" vezes") : "") + (word == "" ? "" : (x.Times > 1 ? ", " : "") + word) + (x.Ms <= 0 ? "" : (x.Times > 1 || word != "" ? ", " : "") + Journey.Lasted(x.Ms)); TextBlock t = Small(Up_(side)); t.Margin = below ? new Thickness(0, 1, 0, 0) : new Thickness(14, 1, 0, 0); if (!good) { t.FontWeight = FontWeights.SemiBold; t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); } if (!below) { DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); }
            StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = x.Say; n.FontSize = 14; n.TextWrapping = open || slim ? TextWrapping.Wrap : TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(n); if (below) s.Children.Add(t); if (open) { string[][] more = { new string[] { x.Rule ? Lang.T("Regra") : Lang.T("Motivo"), x.Why }, new string[] { Lang.T("Na tela"), x.Saw }, new string[] { Lang.T("Ação"), x.Act }, new string[] { Lang.T("Perguntei"), x.Asked }, new string[] { Lang.T("Deu em"), x.Got } }; bool any = false; foreach (string[] p in more) if (!string.IsNullOrEmpty(p[1])) { s.Children.Add(Pair_(p[0], p[1])); any = true; } if (!any) { TextBlock none = Small(Lang.T("Nada além disto foi anotado neste passo.")); none.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(none); } } d.Children.Add(s);
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 5, 10, 6); b.Content = d; AutomationProperties.SetName(b, x.Say + (side == "" ? "" : ", " + side)); AutomationProperties.SetItemStatus(b, open ? Lang.T("Aberto") : Lang.T("Fechado")); b.Click += delegate { if (!unfolded.Remove(key)) unfolded.Add(key); if (running != null && running.Id == j.Id) { LiveNow_(running); return; } Panel at = b.Parent as Panel; if (at == null) return; int i = at.Children.IndexOf(b); UIElement made = Step_(j, x, slim); at.Children.RemoveAt(i); at.Children.Insert(i, made); made.Focus(); }; return b;
        }
        UIElement Pair_(string name, string text) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 4, 0, 0); TextBlock a = Small(name); a.Width = 78; DockPanel.SetDock(a, Dock.Left); d.Children.Add(a); TextBlock v = new TextBlock(); v.Text = Tied(Up_(text)); v.FontSize = 14; v.TextWrapping = TextWrapping.Wrap; d.Children.Add(v); return d; }

        // ---- the ones that ended
        static string Sum_(Journey j) { int n = j.Cut; foreach (Stride x in j.Steps) n += x.Times; int bad = j.Bad; return (n == 1 ? Lang.T("1 passo") : n + Lang.T(" passos")) + Lang.T(" ao longo de ") + Journey.Lasted(j.Ms) + (bad == 0 ? "" : bad == 1 ? Lang.T(", 1 não deu certo") : ", " + bad + Lang.T(" não deram certo")); }
        /// The walk as a row of blocks, one for each step, the way the bands are lit: where it went and where it stopped is seen before anything is read.
        FrameworkElement Beads_(Journey j) { WrapPanel w = new WrapPanel(); foreach (Stride x in j.Steps) { Border b = new Border(); b.Width = 11; b.Height = 12; b.CornerRadius = new CornerRadius(2.5); b.Margin = new Thickness(0, 0, 3, 3); b.SetResourceReference(Border.BackgroundProperty, x.State == "ok" ? "Accent" : x.State == "fail" || x.State == "doubt" || x.State == "stop" ? "Hot" : "Track"); b.ToolTip = x.Say; w.Children.Add(b); } AutomationProperties.SetName(w, Sum_(j)); return w; }
        FrameworkElement Walk_(Journey j)
        {
            StackPanel all = new StackPanel(); Border plate = Plate_(all); Fill_(all, j); return plate;
        }
        void Fill_(StackPanel all, Journey j, bool slim = false)
        {
            Glide.Clear(all); bool open = unfolded.Contains(j.Id); DockPanel d = new DockPanel(); TextBlock g = new TextBlock(); g.Style = (Style)Window.Resources["Glyph"]; g.Text = open ? "\uE70E" : "\uE70D"; g.FontSize = 11; g.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(g, Dock.Right); d.Children.Add(g); TextBlock t = new TextBlock(); t.Text = Sum_(j); t.FontSize = slim ? 13.5 : 15; t.TextWrapping = TextWrapping.Wrap; t.FontWeight = FontWeights.SemiBold; StackPanel both = new StackPanel(); both.Children.Add(t); if (j.Steps.Count > 1) { FrameworkElement track = Course(j, 6); track.Margin = new Thickness(0, 7, 0, -1); both.Children.Add(track); } d.Children.Add(both);
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(18, 10, 18, 10); b.Content = d; AutomationProperties.SetName(b, Lang.T("O que eu fiz: ") + t.Text); AutomationProperties.SetItemStatus(b, open ? Lang.T("Aberto") : Lang.T("Fechado")); b.Click += delegate { if (!unfolded.Remove(j.Id)) unfolded.Add(j.Id); Fill_(all, j, slim); all.Children[0].Focus(); }; all.Children.Add(b); if (!open) return;
            StackPanel end = new StackPanel(); end.Margin = new Thickness(18, 0, 18, 10); if (!string.IsNullOrEmpty(j.Request)) end.Children.Add(Pair_(Lang.T("Pedido"), j.Request)); if (j.End == "ok") end.Children.Add(Pair_(Lang.T("Prova"), j.Proof ?? Lang.T("O Windows aceitou os passos, mas eu não li o resultado na tela."))); else end.Children.Add(Pair_(j.End == "stop" ? Lang.T("Parou") : j.End == "ask" ? Lang.T("Falta você") : Lang.T("Não deu"), j.Said ?? Lang.T("Não consegui fazer isso."))); all.Children.Add(end); Border line = Rule(); line.Margin = new Thickness(18, 0, 18, 6); all.Children.Add(line); // what was asked and how it ended come first; the steps are the detail
            StackPanel rows = new StackPanel(); rows.Margin = new Thickness(8, 0, 8, 12); if (j.Cut > 0) { TextBlock cut = Small(Lang.T("Os primeiros passos não couberam: ") + j.Cut + "."); cut.Margin = new Thickness(10, 2, 10, 4); rows.Children.Add(cut); } foreach (Stride x in j.Steps) rows.Children.Add(Step_(j, x, slim)); all.Children.Add(rows);
        }

        // ---- the sample
        Journey sampleWalk;
        /// live: while it works, or already finished.
        void SampleWalk(bool live)
        {
            Journey j = new Journey(); long at = 0; j.Clock = delegate { return at; }; j.Asks(Lang.T("exporta o relatório em PDF")); Action<string, string, bool, string, int, string, string> one = delegate(string say, string why, bool rule, string saw, int ms, string bad, string got) { Stride s = j.Begin(say, why, rule, saw); at += ms; j.Ended(s, bad, null); if (got != null) j.Caused(got); at += 900; };
            one(Lang.T("Abrindo ") + "Word", Lang.T("O pedido já diz este passo, então não precisei pensar."), true, null, 1400, null, Lang.T("a janela Relatório ficou na frente")); one(Lang.T("Clicando em ") + Lang.T("Exportar"), Lang.T("Exportar costuma ficar no menu Arquivo."), false, Lang.T("Relatório"), 6000, Lang.T("Não achei “") + Lang.T("Exportar") + Lang.T("” na tela."), null); one(Lang.T("Clicando em ") + Lang.T("Arquivo"), Lang.T("O menu Arquivo guarda Exportar e Salvar como."), false, Lang.T("Relatório"), 700, null, Lang.T("apareceu: Salvar como, Exportar"));
            if (live) { j.Begin(Lang.T("Clicando em ") + Lang.T("Exportar"), Lang.T("Agora Exportar aparece no menu aberto."), false, Lang.T("Relatório")); at += 400; } else { one(Lang.T("Clicando em ") + Lang.T("Exportar"), Lang.T("Agora Exportar aparece no menu aberto."), false, Lang.T("Relatório"), 800, null, Lang.T("apareceu: PDF criado")); j.Finish("ok", Lang.T("Relatório exportado em PDF."), null); }
            j.Json(); DateTime n = new DateTime(2026, 12, 25, 17, 59, 0); diary.Heard(true, Lang.T("exporta o relatório em PDF"), n); if (live) running = j; else { sampleWalk = j; unfolded.Add(j.Id); unfolded.Add(j.Id + "/2"); diary.Heard(false, Lang.T("Relatório exportado em PDF."), n); diary.Talk[diary.Talk.Count - 1].Steps = j.Id; } open_ = null;
        }
    }
}
