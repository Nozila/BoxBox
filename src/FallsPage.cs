using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BoxBox
{
    /// The window: the test by elimination, everything that was crossed with the falls, and the summary for whoever repairs the computer.
    sealed partial class Ui
    {
        bool allWeighed; string dossierNote;
        /// What is already in the crossing, with its numbers, is not said twice.
        bool Weighed_(Clue c) { foreach (List<Weighed> l in book.Weighed.Values) foreach (Weighed w in l) if (w.Likely && (c.Title == w.Title || c.Title.EndsWith(w.Title.Substring(1), StringComparison.Ordinal))) return true; return false; }
        void Keep_(Action change) { change(); if (!example) Saved_(Proving.Save(Folder, book.Attempts)); shownMemory = null; Memory(); }
        StackPanel Block_(StackPanel to, string title)
        {
            TextBlock t = new TextBlock(); t.Text = title; t.Style = (Style)Window.Resources["CardHead"]; Border b = new Border(); b.Style = Get<Border>("NoticedBox").Style; /* "Card" is also the name of a colour */ b.Padding = new Thickness(24, 17, 24, 6); b.Margin = new Thickness(0, 0, 0, 14); StackPanel all = new StackPanel(), s = new StackPanel(); all.Children.Add(t); all.Children.Add(s); b.Child = all; to.Children.Add(b); return s;
        }
        /// The history that did not open. Windows keeps its own list of the same failures, and it opens from here.
        FrameworkElement Untold_(FrameworkElement gap)
        {
            if (gap.Tag as string == "reading") return gap; StackPanel s = new StackPanel(); s.Children.Add(gap); Border line = Rule(); line.Margin = new Thickness(0, 4, 0, 14); s.Children.Add(line); s.Children.Add(Label_(Lang.T("O Windows também guarda as quedas"), 15)); UniformGrid g = new UniformGrid(); g.Columns = 2; g.Margin = new Thickness(-12, 6, -12, 0);
            g.Children.Add(Exit_("\uE9D2", Lang.T("Histórico de confiabilidade"), Lang.T("Dia por dia, o que travou ou fechou."), delegate { try { using (System.Diagnostics.Process.Start("perfmon.exe", "/rel")) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu essa janela.")); } })); g.Children.Add(Exit_("\uE8A5", Lang.T("Visualizador de eventos"), Lang.T("Os registros completos, com os códigos."), delegate { Open("eventvwr.msc"); })); s.Children.Add(g); return s;
        }
        /// What the records say, in two sides: what is known, and what still has no answer. What was ruled out ends the second.
        void Clues_(Diagnosis d)
        {
            StackPanel to = Get<StackPanel>("ClueArea"); Glide.Clear(to); StackPanel known = new StackPanel(), open = new StackPanel(); string fact = Lang.T("Fato"), gone = Lang.T("Descartado"); List<Clue> all = d.Clues.FindAll(delegate(Clue c) { return !Weighed_(c); }), order = all.FindAll(delegate(Clue c) { return c.Sure != gone; }); order.AddRange(all.FindAll(delegate(Clue c) { return c.Sure == gone; }));
            foreach (Clue x in order) { Clue c = x; bool sure = c.Sure == fact; FrameworkElement side = !sure ? Beside_(c) : null; if (sure && c.Go != null) { Button b = Act(c.Label, delegate { Open(c.Go); }); System.Windows.Automation.AutomationProperties.SetName(b, c.Label + ": " + c.Title); side = Side(b); } Row(sure ? known : open, c.Kind == "good" ? "\uE73E" : c.Kind == "info" ? "\uE946" : "\uE7BA", c.Kind == "bad" ? "Bad" : c.Kind == "warn" ? "Hot" : c.Kind == "good" ? "Good" : "SoftText", c.Title, c.Text, side); }
            to.Visibility = If(order.Count > 0); if (order.Count > 0) to.Children.Add(Beside_(new double[] { 1, 1 }, known.Children.Count == 0 ? null : Told_(Lang.T("O que os registros mostram"), known), open.Children.Count == 0 ? null : Told_(Lang.T("O que ainda não tem resposta"), open)));
        }
        Border Told_(string title, StackPanel rows_) { StackPanel s = new StackPanel(); s.Children.Add(Label_(title, 16)); rows_.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(rows_); Border b = Slab_(s); b.Padding = new Thickness(22, 17, 22, 5); return b; }
        /// The same, inside a card that is already there.
        FrameworkElement Flat_(string title, StackPanel rows_) { StackPanel s = new StackPanel(); s.Children.Add(Label_(title, 15)); rows_.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(rows_); return s; }
        int lessonsFound;
        /// With no failure there is one answer, in the title. This says for how long it was true, and when the last one was.
        string Watched_(List<Failure> month)
        {
            double hours = 0; DateTime first = Today; foreach (KeyValuePair<string, Day> x in book.Usage.Days) { DateTime at; if (x.Value == null || x.Value.Seconds <= 0 || !DateTime.TryParseExact(x.Key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out at) || (Today - at).TotalDays > 30) continue; hours += x.Value.Seconds / 3600; if (at < first) first = at; }
            Failure last_ = null; foreach (Failure f in book.Failures) if (last_ == null || f.When > last_.When) last_ = f; string s = hours < 1 ? Lang.T("Começo a contar as horas de jogo a partir da primeira partida com o Box Box aberto.") : string.Format(Lang.T("Foram {0} de jogo vigiadas desde {1}."), Num(hours, "0") + " h", first.ToString(Lang.F("d 'de' MMMM"), Lang.Culture)); return last_ == null || month.Contains(last_) ? s : s + " " + string.Format(Lang.T("A última queda foi em {0}."), last_.When.ToString(Lang.F("d 'de' MMMM"), Lang.Culture));
        }
        /// What is watched, each one with the sign that it did not happen.
        void Watch_(bool quiet)
        {
            StackPanel to = Get<StackPanel>("FallWatch"); to.Children.Clear(); Get<TextBlock>("FallTitle").Visibility = to.Visibility = If(quiet); if (!quiet) return; WrapPanel all = new WrapPanel(); all.Margin = new Thickness(0, 14, 0, -4); foreach (string x in new string[] { Lang.T("Tela azul"), Lang.T("Desligou sozinho"), Lang.T("Driver de vídeo caiu"), Lang.T("Disco sumiu"), Lang.T("Jogo fechou sozinho") }) { StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Margin = new Thickness(0, 0, 22, 8); TextBlock g = Symbol("\uE73E", "Good"); g.FontSize = 13; g.Width = double.NaN; g.Margin = new Thickness(0, 3, 8, 0); s.Children.Add(g); s.Children.Add(Small(x)); all.Children.Add(s); } to.Children.Add(Label_(Lang.T("O que é vigiado"), 14)); ((FrameworkElement)to.Children[0]).Margin = new Thickness(0, 16, 0, 0); all.Margin = new Thickness(0, 7, 0, -6); to.Children.Add(all);
        }
        /// What was already found here, and beside it what is still being measured, with how far each one is.
        void Lessons_(Diagnosis d)
        {
            StackPanel to = Get<StackPanel>("LearnAll"), found = new StackPanel(), going = new StackPanel(); Glide.Clear(to); FrameworkElement gap = Gap_(); lessonsFound = 0; if (gap != null) { to.Children.Add(gap); return; } foreach (Insight i in book.Insights) if (i.Weight < 100) { Say(found, i); lessonsFound++; } /* the falls are already told above, with their clues */ if (found.Children.Count == 0) found.Children.Add(Nothing("\uE9D9", Lang.T("Ainda não percebi nada aqui"), Lang.T("Comparo as partidas e as quedas entre si. Quando algo se repete, aparece aqui com os números.")));
            Forecast.State s = book.Forecast; bool sure = s != null && Forecast.Ready(s), told = s != null && s.Seconds >= 600; Row(going, "\uE9D2", sure ? "Good" : "SoftText", Lang.T("Previsão do calor da placa"), Forecast.Words(s), Tag(sure ? Lang.T("Em uso") : Lang.T("Em prova"))); double most = told ? Math.Max(.1, Math.Max(s.Mine, s.Still)) : 1, hours = s == null ? 0 : s.Seconds / 3600;
            if (told) { going.Children.Add(Length_(Lang.T("Meu erro"), s.Mine / most, "Accent", s.Mine.ToString("0.0", Lang.Culture) + " °C")); going.Children.Add(Length_(Lang.T("Sem prever"), s.Still / most, "SoftText", s.Still.ToString("0.0", Lang.Culture) + " °C")); } if (s == null || s.Seconds < Forecast.Trial) going.Children.Add(Length_(Lang.T("Jogo medido"), hours * 3600 / Forecast.Trial, "SoftText", Num(hours, "0.0") + Lang.T(" de ") + "3 h"));
            foreach (KeyValuePair<string, Learner.Notes> x in book.Learned) { Learner.Notes n = x.Value; if (n == null || n.Verdict != null || n.Pairs == null || n.Pairs.Count == 0) continue; Row(going, "\uE7FC", "SoftText", Of(x.Key).Name, Lang.T("Comparo o jogo com a placa livre e com ela contida, para saber se o processador rende mais."), (FrameworkElement)null); going.Children.Add(Length_(Lang.T("Comparações"), n.Pairs.Count / (double)Learner.Least, "SoftText", n.Pairs.Count + Lang.T(" de ") + Math.Max(Learner.Least, n.Pairs.Count))); }
            going.Children.Add(new Border { Height = 12 }); to.Children.Add(Beside_(new double[] { 1.2, 1 }, Flat_(Lang.T("O que já percebi"), found), Flat_(Lang.T("Em andamento"), going)));
            // Below, game by game: what each change that was tested gave, and what is still missing, with how far it is.
            StackPanel gave = new StackPanel(); List<FrameworkElement> miss = new List<FrameworkElement>(); List<string> keys = new List<string>(book.Reports.Keys); keys.Sort(delegate(string a, string b) { int c = string.CompareOrdinal(Of(b).Last ?? "", Of(a).Last ?? ""); return c != 0 ? c : string.CompareOrdinal(a, b); });
            foreach (string key in keys)
            {
                Report r = book.Reports[key]; string name = Of(key).Name; if (r == null) continue; if (gave.Children.Count < 9) foreach (Effect e in r.Effects) Row(gave, e.Real && e.Gain > 0 ? "\uE73E" : "\uE946", e.Real && e.Gain > 0 ? "Good" : "SoftText", e.Name + ": " + e.From + "  →  " + e.To, name + ". " + (e.Real ? Lang.T("Mudou o FPS em ") + (e.Gain > 0 ? "+" : "−") + Num(Math.Abs(e.Gain) * 100, "0.0") + "%." : Lang.T("Sem diferença que dê para separar do acaso.")), (FrameworkElement)null);
                Need n = r.Needs.Find(delegate(Need x) { return x.Play && x.Want > 0; }) ?? r.Needs.Find(delegate(Need x) { return x.Want > 0; }); if (n == null || miss.Count >= 6) continue; string at = key; StackPanel s_ = new StackPanel(); s_.Margin = new Thickness(0, 8, 28, 10); s_.Children.Add(Label_(name, 14)); s_.Children.Add(Brief_(n.Name)); Meter m = new Meter(); m.Height = 12; m.Margin = new Thickness(0, 9, 0, 6); m.Set(Math.Min(1, n.Have / n.Want), "SoftText"); s_.Children.Add(m); s_.Children.Add(Brief_(Num(Math.Floor(n.Have), "0") + Lang.T(" de ") + Num(n.Want, "0") + " " + n.Unit)); s_.ToolTip = n.Name; miss.Add(s_);
            }
            if (gave.Children.Count > 0) { FrameworkElement b = Flat_(Lang.T("O que cada mudança rendeu"), gave); b.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(b); } if (miss.Count == 0) return; UniformGrid tiles = new UniformGrid(); tiles.Columns = Math.Min(3, miss.Count); foreach (FrameworkElement e in miss) tiles.Children.Add(e); StackPanel w = new StackPanel(); w.Children.Add(tiles); FrameworkElement left = Flat_(Lang.T("O que falta medir em cada jogo"), w); tiles.Margin = new Thickness(0, 0, -28, 4); left.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(left);
        }
        /// A name, how long it is, and the number.
        Grid Length_(string name, double much, string ink, string number)
        {
            Grid g = new Grid(); g.Margin = new Thickness(34, 0, 0, 9); foreach (double w in new double[] { 106, 0, 78 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); g.Children.Add(Brief_(name)); Meter m = new Meter(); m.Height = 12; m.VerticalAlignment = VerticalAlignment.Center; m.Set(Math.Min(1, much), ink); Grid.SetColumn(m, 1); g.Children.Add(m); TextBlock t = Brief_(number); t.TextAlignment = TextAlignment.Right; t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); Grid.SetColumn(t, 2); g.Children.Add(t); return g;
        }
        static FrameworkElement Under_(FrameworkElement f) { f.Margin = new Thickness(34, 0, 0, 14); return f; }

        void Proof_()
        {
            StackPanel to = Get<StackPanel>("FallTestArea"); Glide.Clear(to); Ground g = book.Ground; if (g == null) return; Attempt going = book.Attempts.Find(delegate(Attempt a) { return a.Going; }); string group; Idea next = Proving.Next(g, book.Weighed, book.Attempts, out group); bool ended = book.Attempts.Exists(delegate(Attempt a) { return a.Answered; }); if (going == null && next == null && group == null && !ended) { if (g.Falls.Count > 0) { StackPanel few = Block_(to, Lang.T("Descobrir a causa")); Row(few, "\uE946", "SoftText", Lang.T("Ainda não dá para concluir"), Lang.T("Um teste compara o ritmo das quedas antes e depois dele. Preciso de pelo menos 2 momentos separados do mesmo tipo de queda para ter esse ritmo."), (FrameworkElement)null); Paper_(few); } return; }
            StackPanel s = Block_(to, Lang.T("Um teste de cada vez")); if (going != null) Going_(s, going, g); else if (next != null) Offer_(s, next, group); else if (group != null) Row(s, "\uE7BA", "Hot", Lang.T("Acabaram os testes que dá para fazer sem abrir o computador"), Lang.T("Se continua caindo, é caso de assistência. Leve o resumo abaixo: ele diz o que já foi testado e o que ficou descartado."), (FrameworkElement)null);
            List<Attempt> past = book.Attempts.FindAll(delegate(Attempt a) { return !a.Going && a.Result != "pulada"; }); past.Sort(delegate(Attempt a, Attempt b) { return string.CompareOrdinal(b.Ended, a.Ended); }); for (int i = 0; i < past.Count && i < 8; i++) { Attempt a = past[i]; bool well = a.Cured || a.Result == "limpomemoria"; Row(s, well ? "\uE73E" : a.Result == "memoria" ? "\uE7BA" : "\uE711", well ? "Good" : a.Result == "memoria" ? "Bad" : "SoftText", a.Title, a.Verdict + "." + (a.Cured ? " " + Num(a.Hours, "0") + Lang.T(" h sem queda.") : "") + (a.Result == "caiu" && !string.IsNullOrEmpty(a.Undo) ? Lang.T(" Pode voltar ao que era: ") + a.Undo : ""), Store.Time(a.Ended ?? a.Begun).ToString(Lang.F("d 'de' MMM"), Lang.Culture)); }
            Paper_(s);
        }
        void Offer_(StackPanel s, Idea i, string group)
        {
            Row(s, "\uE9D5", "Text", i.Title, i.What, Tag(Lang.T("Sugestão"))); StackPanel more = new StackPanel(); more.Children.Add(Small(Lang.T("O que responde: ") + i.Answers)); more.Children.Add(Small(Lang.T("Para desfazer: ") + i.Undo)); if (i.Why != "") more.Children.Add(Small(Lang.T("Por que este primeiro: ") + i.Why)); foreach (UIElement x in more.Children) { TextBlock t = (TextBlock)x; t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 780; t.HorizontalAlignment = HorizontalAlignment.Left; t.Margin = new Thickness(0, 0, 0, 5); } s.Children.Add(Under_(more));
            List<FrameworkElement> all = new List<FrameworkElement> { Main_(Lang.T("Comecei o teste"), delegate { Keep_(delegate { book.Attempts.Add(Proving.Begin(i, group, Today)); }); }) }; if (!i.Once) all.Add(Act(Lang.T("Já fiz isso, e caiu depois"), delegate { Keep_(delegate { Attempt a = Proving.Begin(i, group, Today); a.Result = "feita"; a.Ended = a.Begun; book.Attempts.Add(a); }); })); all.Add(Act(Lang.T("Outro teste"), delegate { Keep_(delegate { Attempt a = Proving.Begin(i, group, Today); a.Result = "pulada"; a.Ended = a.Begun; book.Attempts.Add(a); }); })); s.Children.Add(Under_(Side(all.ToArray())));
        }
        void Going_(StackPanel s, Attempt a, Ground g)
        {
            List<Weighed> w; if (!book.Weighed.TryGetValue(a.Group, out w)) w = new List<Weighed>(); Standing at = Proving.See(a, g, w); Row(s, "\uE9D5", "Text", a.Title, at.Text, Tag(at.State == "wait" ? Lang.T("Esperando") : Lang.T("Em andamento")));
            if (at.Need > 0 && at.State == "run") { ProgressBar p = new ProgressBar(); p.Maximum = 1; p.Value = Math.Min(1, at.Hours / at.Need); p.Height = 6; p.MaxWidth = 780; p.BorderThickness = new Thickness(0); p.SetResourceReference(Control.ForegroundProperty, "Good"); p.SetResourceReference(Control.BackgroundProperty, "Fill"); System.Windows.Automation.AutomationProperties.SetName(p, Lang.T("Andamento do teste")); s.Children.Add(Under_(p)); }
            s.Children.Add(Under_(Side(Act(Lang.T("Parar este teste"), delegate { Keep_(delegate { a.Result = "parada"; a.Ended = Store.Stamp(Today); }); }))));
        }

        /// Everything that was looked at. What says something comes first, and the rest is one touch away.
        void Weighing_()
        {
            StackPanel to = Get<StackPanel>("WeighedArea"); Glide.Clear(to); List<Weighed> l = new List<Weighed>(); foreach (string x in Proving.Groups) { List<Weighed> of; if (book.Weighed.TryGetValue(x, out of)) l.AddRange(of); } causes[0].Row.Visibility = If(l.Count > 0); if (l.Count == 0) return; List<Weighed> first = l.FindAll(delegate(Weighed w) { return w.Likely; }), rest = l.FindAll(delegate(Weighed w) { return !w.Likely; }); rest.Sort(delegate(Weighed a, Weighed b) { int c = (a.State == "out").CompareTo(b.State == "out"); return c != 0 ? c : a.Alone.CompareTo(b.Alone); });
            StackPanel s = to; int most = allWeighed ? l.Count : Math.Max(5, first.Count); first.AddRange(rest); if (!first[0].Likely) Row(s, "\uE946", "SoftText", Lang.T("Nada se destaca por enquanto"), Lang.T("Comparei as quedas com ") + l.Count + Lang.T(" coisas que o Windows e o Box Box anotaram. Nenhuma aparece nelas mais do que o acaso explica."), (FrameworkElement)null);
            for (int i = 0; i < first.Count && i < most; i++) { Weighed w = first[i]; Row(s, w.State == "strong" ? "\uE7BA" : w.State == "out" ? "\uE73E" : "\uE946", w.State == "strong" ? "Bad" : w.State == "weak" ? "Hot" : w.State == "out" ? "Good" : "SoftText", Cross.Many(w.Group) + w.Title, w.Text, Tag(w.State == "strong" ? Lang.T("Suspeita") : w.State == "weak" ? Lang.T("Sem prova") : w.State == "out" ? Lang.T("Descartado") : Lang.T("Não dá para saber"))); }
            if (first.Count > most || allWeighed) { Button b = Act(allWeighed ? Lang.T("Mostrar menos") : Lang.T("Ver tudo o que foi comparado") + " (" + first.Count + ")", delegate { allWeighed = !allWeighed; Weighing_(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(b); }
        }

        /// The summary for the repair shop: copied or saved, and always by the hand of the person.
        void Paper_(StackPanel s)
        {
            if (book.Ground.Falls.Count == 0) return; TextBlock said = Small(dossierNote ?? ""); said.VerticalAlignment = VerticalAlignment.Center; said.MaxWidth = 260; Action<string> tell = delegate(string x) { dossierNote = x; said.Text = x; }; Row(s, "\uE8A5", "SoftText", Lang.T("Resumo para a assistência"), Lang.T("Datas, códigos, versões, o que já foi testado e o que ficou descartado. Vai sem número de série, sem o nome do computador e sem o seu nome."), Side(said, Act(Lang.T("Copiar o resumo"), delegate { Written_(delegate(string text) { try { Clipboard.SetText(text); tell(Lang.T("Copiado.")); } catch (COMException) { tell(Lang.T("O Windows não deixou copiar agora. Tente de novo.")); } }); }), Act(Lang.T("Salvar em arquivo"), delegate { Written_(delegate(string text) { if (example) return; Microsoft.Win32.SaveFileDialog o = new Microsoft.Win32.SaveFileDialog(); o.Title = Lang.T("Salvar o resumo das quedas"); o.FileName = Lang.T("Resumo das quedas") + " " + Today.ToString("yyyy-MM-dd") + ".txt"; o.Filter = "TXT|*.txt"; if (o.ShowDialog(Window) != true) return; try { File.WriteAllText(o.FileName, text, System.Text.Encoding.UTF8); tell(Lang.T("Salvo.")); } catch (IOException e) { tell(Lang.T("Não consegui gravar: ") + e.Message); } catch (UnauthorizedAccessException) { tell(Lang.T("O Windows não deixou gravar nessa pasta.")); } }); })));
        }
        /// The parts take a moment to say what they are, so that is asked away from the window.
        void Written_(Action<string> then)
        {
            Ground g = book.Ground; Dictionary<string, List<Weighed>> w = book.Weighed; List<Attempt> done = new List<Attempt>(book.Attempts); int pulled = book.Pulled; Rig known = example ? new Rig() : rig; ThreadPool.QueueUserWorkItem(delegate { Rig r = known; if (r == null) try { r = BoxBox.Rig.Here(); } catch (Exception) { r = new Rig(); } string text = Dossier.Make(g, w, done, ((r.Maker ?? "") + " " + (r.Model ?? "")).Trim(), r.Cpu, r.Gpu, pulled); Window.Dispatcher.BeginInvoke(new Action(delegate { then(text); })); });
        }
    }
}
