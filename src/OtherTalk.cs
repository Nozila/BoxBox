using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// How the time of a work went by: one line from end to end, each step as long as it took, and what did not work in the colour of a warning. No gaps, so that it reads as one thing.
    public sealed class Course_ : FrameworkElement
    {
        double[] part = new double[0]; bool[] good = new bool[0]; double end = 1;
        /// upto: how much of the line is already behind, for a work that is still going on or that stopped.
        public void Set(double[] parts, bool[] fine, double upto) { part = parts; good = fine; end = upto; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, r = h / 2, all = 0; if (w < 8) return; d.DrawRoundedRectangle(TryFindResource("Track") as Brush, null, new Rect(0, 0, w, h), r, r); foreach (double p in part) all += p; if (all <= 0) return; double wide = Math.Max(h, w * end); d.PushClip(new RectangleGeometry(new Rect(0, 0, wide, h), r, r)); d.DrawRectangle(TryFindResource("Text") as Brush, null, new Rect(0, 0, wide, h)); double x = 0; for (int i = 0; i < part.Length; i++) { double n = wide * part[i] / all; if (!good[i]) d.DrawRectangle(TryFindResource("Hot") as Brush, null, new Rect(x, 0, Math.Max(3, n), h)); x += n; } d.Pop();
        }
    }

    /// An open conversation: what was said in the middle, and the work of the agent beside it.
    sealed partial class Ui
    {
        readonly Dictionary<string, Journey> wayWalks = new Dictionary<string, Journey>(); Border workSide; StackPanel workBox; ListBox workTurn; bool workRoom, pastFirst; // pastFirst: in a narrow window the list of conversations and the work take turns in the same place, and the person asked for the list
        /// The last work of a conversation that is written down. null when none is.
        Journey LastWalk_(string id) { Line l = diary.Talk.FindLast(delegate(Line x) { return (x.Topic ?? Topic.Day) == id && x.Steps != null && Walked(x.Steps) != null; }); return l == null ? null : Walked(l.Steps); }
        sealed class Effort_ { public Topic Topic; public Line Asked, Said; public Journey Walk; public DateTime At; public List<string> Files = new List<string>(); }
        /// What was done, the newest first: every answer that has steps or a file behind it.
        List<Effort_> Works_(int most)
        {
            List<Effort_> l = new List<Effort_>(); Dictionary<string, Line> asked = new Dictionary<string, Line>(); foreach (Line x in diary.Talk)
            {
                string id = x.Topic ?? Topic.Day; if (x.Mine) { asked[id] = x; continue; } Journey j = x.Steps == null ? null : Walked(x.Steps); if (j == null && (x.With == null || x.With.Count == 0)) continue; Effort_ w = new Effort_ { Topic = Topic.Get(diary, id), Said = x, Walk = j, At = Store.Time(x.Time) }; asked.TryGetValue(id, out w.Asked); if (x.With != null) w.Files.AddRange(x.With); if (w.Asked != null) l.Add(w);
            }
            l.Sort(delegate(Effort_ a, Effort_ b) { return b.At.CompareTo(a.At); }); if (l.Count > most) l.RemoveRange(most, l.Count - most); return l;
        }
        Button File_(string file, double size)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.SetResourceReference(Control.BackgroundProperty, "Fill"); DockPanel d = new DockPanel(); FrameworkElement m = Mark_(file, size); m.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(m); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(System.IO.Path.GetFileName(file), 14); t.ToolTip = t.Text; s.Children.Add(t); bool there = example || System.IO.File.Exists(file); s.Children.Add(Brief_(there ? Lang.T("Em Documentos, pasta Box Box") : Lang.T("Não está mais aqui"))); d.Children.Add(s); b.Content = d; b.IsEnabled = there; b.ToolTip = Lang.T("Abrir ") + t.Text; AutomationProperties.SetName(b, Lang.T("Arquivo criado: ") + t.Text); b.Click += delegate { Open(file); }; return b;
        }

        // ---- the work beside the talk
        void WorkOff_() { Get<Border>("TalkCard").Margin = Get<Border>("TalkPlate").Margin = Get<Border>("PastSide").Margin = new Thickness(0); if (workSide == null) return; workSide.Visibility = workTurn.Visibility = Visibility.Collapsed; }
        const double Work = 384, WorkTurn = 50;
        bool WorkRoom_ { get { double w = Get<Grid>("TalkPage").ActualWidth; if (w < 1) w = Window.Width - 64; return w >= 1100; } }
        /// The work this conversation is about: the one going on, or the last one that ended. null when there is none.
        Journey Beside_(List<Line> lines, bool works) { if (works) return running; Line l = lines.FindLast(delegate(Line x) { return x.Steps != null && Walked(x.Steps) != null; }); return l == null ? null : Walked(l.Steps); }
        void WorkMake_()
        {
            Grid page_ = Get<Grid>("TalkPage"); workBox = new StackPanel(); workBox.Margin = new Thickness(18, 4, 15, 4); ScrollViewer v = new ScrollViewer(); v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; v.Focusable = false; v.Margin = new Thickness(0, 14, 5, 14); v.Content = workBox; workSide = new Border(); workSide.Style = Get<Border>("PastSide").Style; workSide.Padding = new Thickness(0); workSide.Child = v; page_.Children.Add(workSide);
            workTurn = new ListBox(); workTurn.Style = (Style)Window.Resources["Segments"]; workTurn.HorizontalAlignment = HorizontalAlignment.Left; workTurn.VerticalAlignment = VerticalAlignment.Top; AutomationProperties.SetName(workTurn, Lang.T("O que fica ao lado da conversa")); foreach (string x in new string[] { Lang.T("Trabalho"), Lang.T("Conversas") }) { ListBoxItem i = new ListBoxItem(); i.Content = x; workTurn.Items.Add(i); } workTurn.SelectionChanged += delegate { if (loading || workTurn.SelectedIndex < 0 || pastFirst == (workTurn.SelectedIndex == 1)) return; pastFirst = workTurn.SelectedIndex == 1; shownTalk = null; TalkPage_(); }; page_.Children.Add(workTurn);
            page_.SizeChanged += delegate { if (WorkRoom_ != workRoom && page == "talk" && (workTurn.Visibility == Visibility.Visible || workSide.Visibility == Visibility.Visible)) { shownTalk = null; TalkPage_(); } };
        }
        /// Beside the talk when there is room; if not, in the place of the list of conversations, one touch away from it.
        void WorkPlace_()
        {
            workRoom = WorkRoom_; Border past = Get<Border>("PastSide"); Grid.SetColumn(workSide, workRoom ? 2 : 0); workSide.Width = workRoom ? Work : double.NaN; workSide.HorizontalAlignment = workRoom ? HorizontalAlignment.Right : HorizontalAlignment.Stretch; workSide.Margin = past.Margin = new Thickness(0, workRoom ? 0 : WorkTurn, 0, 0); Get<Border>("TalkCard").Margin = Get<Border>("TalkPlate").Margin = new Thickness(0, 0, workRoom ? Work + 14 : 0, 0); workTurn.Visibility = If(!workRoom); bool was = loading; loading = true; workTurn.SelectedIndex = pastFirst ? 1 : 0; loading = was; past.Visibility = If(workRoom || pastFirst); workSide.Visibility = If(workRoom || !pastFirst); /* hidden, it stays known, so that a wider window brings it back */
        }
        StackPanel WorkSide_(Journey j, List<Line> lines, bool works)
        {
            if (workSide == null) WorkMake_(); WorkPlace_();
            workBox.Children.Clear(); TextBlock head = Label_(works ? Lang.T("O que estou fazendo") : Lang.T("O que eu fiz"), 20); head.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); workBox.Children.Add(head); TextBlock what = Small(Up_(j.Request)); what.FontSize = 14; what.LineHeight = 20; what.Margin = new Thickness(0, 3, 0, 14); workBox.Children.Add(what); if (works) return workBox;
            int n = j.Cut; foreach (Stride x in j.Steps) n += x.Times; Grid two = new Grid(); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition()); string[][] big = { new string[] { n.ToString(), n == 1 ? Up_(Lang.T("passo")) : Up_(Lang.T("passos")) }, new string[] { Journey.Lasted(j.Ms), Lang.T("Tempo") }, new string[] { j.Bad.ToString(), j.Bad == 1 ? Lang.T("Não deu certo") : Lang.T("Não deram certo") } }; for (int i = 0; i < 3; i++) { StackPanel q = new StackPanel(); q.Children.Add(Figure_(big[i][0], 28)); TextBlock tells = Small(big[i][1]); tells.Margin = new Thickness(0, 0, 6, 0); q.Children.Add(tells); Grid.SetColumn(q, i); two.Children.Add(q); } workBox.Children.Add(two); Course_ c = Course(j, 8); c.Margin = new Thickness(0, 12, 0, 0); workBox.Children.Add(c);
            FilesOf_(lines);
            workBox.Children.Add(Part__(j.End == "ok" ? Lang.T("Como eu sei que deu certo") : Lang.T("Onde parou"))); TextBlock proof = Small(j.End == "ok" ? j.Proof ?? Lang.T("O Windows aceitou os passos, mas eu não li o resultado na tela.") : j.Said ?? Lang.T("Não consegui fazer isso.")); proof.FontSize = 14; proof.LineHeight = 20; proof.SetResourceReference(TextBlock.ForegroundProperty, "Text"); workBox.Children.Add(proof); workBox.Children.Add(Part__(Lang.T("Passo a passo"))); StackPanel rows_ = new StackPanel(); rows_.Margin = new Thickness(-10, -3, -10, 0); foreach (Stride x in j.Steps) rows_.Children.Add(Step_(j, x, true)); workBox.Children.Add(rows_);
            WorkPast_(j, lines); return workBox;
        }
        void FilesOf_(List<Line> lines)
        {
            List<string> files = new List<string>(); foreach (Line x in lines) if (!x.Mine && x.With != null) foreach (string f in x.With) if (!files.Contains(f)) files.Add(f); if (files.Count > 0) { workBox.Children.Add(Part__(files.Count == 1 ? Lang.T("Arquivo criado") : Lang.T("Arquivos criados"))); for (int i = files.Count - 1; i >= 0; i--) { Button b = File_(files[i], 40); b.Margin = new Thickness(0, 0, 0, 7); workBox.Children.Add(b); } }
        }
        /// The other works of this conversation, folded, the newest first.
        void WorkPast_(Journey j, List<Line> lines)
        {
            List<Journey> old = new List<Journey>(); foreach (Line x in lines) { Journey k = x.Steps == null ? null : Walked(x.Steps); if (k != null && k != j) old.Add(k); } if (old.Count > 0) { workBox.Children.Add(Part__(Lang.T("Antes, nesta conversa"))); old.Reverse(); foreach (Journey k in old) { StackPanel q = new StackPanel(); Fill_(q, k, true); Border p = new Border(); p.CornerRadius = new CornerRadius(12); p.SetResourceReference(Border.BackgroundProperty, "Fill"); p.Child = q; p.Margin = new Thickness(0, 0, 0, 6); q.Margin = new Thickness(0); TextBlock t = Brief_(Up_(k.Request)); t.Margin = new Thickness(2, 2, 0, 4); t.ToolTip = t.Text; workBox.Children.Add(t); workBox.Children.Add(p); } }
        }
        TextBlock Part__(string title) { TextBlock t = Label_(title, 14); t.Margin = new Thickness(0, 18, 0, 7); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); return t; }

        static string DateOf_(DateTime at) { return Up_(at.ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.')); }

        // ---- the sample
        /// Three conversations with works behind them, all invented. w: "chat" opens the first one, "half" the one that stopped, "muitos" makes a long life of it.
        internal void SampleWay_(List<string> w)
        {
            Only(); DateTime n = new DateTime(2026, 12, 25, 17, 0, 0); diary.Talk.Clear(); diary.Doing = null; diary.Deed = null; string games = Lang.T("Jogos mais vendidos da Steam"), sheet_ = @"C:\Documentos\Box Box\" + Lang.T("Mais vendidos da Steam.xlsx"), hotels = @"C:\Documentos\Box Box\" + Lang.T("Hotéis em Gramado.docx"); Topic a = diary.Topics[0], b = diary.Topics[1], c = diary.Topics[2]; a.Name = games; a.Time = "2026-12-25 17:32:00"; b.Time = "2026-12-25 11:20:00"; c.Time = "2026-12-24 21:40:00";
            Action<Topic, DateTime, bool, string, Journey, string, string> say = delegate(Topic t, DateTime at, bool mine, string text, Journey j, string file, string by) { Line l = new Line { Mine = mine, Text = text, Time = Store.Stamp(at), Topic = t.Id, By = by }; if (j != null) { l.Steps = j.Id; wayWalks[j.Id] = j; } if (file != null) l.With = new List<string> { file }; diary.Talk.Add(l); };
            DateTime y = new DateTime(2026, 12, 24, 21, 36, 0); say(c, y, true, Lang.T("Traduz meu currículo para o inglês"), null, null, null); Journey cv = WayWalk_("cv", Lang.T("Traduz meu currículo para o inglês"), "fail", Lang.T("O Word abriu uma cópia só para leitura e não aceitou salvar."), null, new string[] { Lang.T("Abrindo ") + "Word", Lang.T("Lendo as duas páginas"), Lang.T("Traduzindo o texto"), "!" + Lang.T("Salvando a cópia em inglês") }, 2100, 3400, 18200, 9000); say(c, y.AddMinutes(1), false, Lang.T("Traduzi as duas páginas, mas o Word abriu o arquivo só para leitura e não consegui salvar a cópia."), cv, null, null); c.Deed = new Deed { Request = Lang.T("Traduz meu currículo para o inglês"), Said = Lang.T("Traduzi as duas páginas, mas o Word abriu o arquivo só para leitura e não consegui salvar a cópia."), Time = Store.Stamp(y.AddMinutes(1)), Steps = cv.Id };
            DateTime m = new DateTime(2026, 12, 25, 11, 14, 0); say(b, m, true, Lang.T("Qual hotel em Gramado aceita crianças? Junta tudo num documento"), null, null, null); say(b, m.AddMinutes(3), false, Lang.T("Achei quatro. O mais barato tem café da manhã e fica a 600 m do centro."), WayWalk_("hot", Lang.T("Qual hotel em Gramado aceita crianças? Junta tudo num documento"), "ok", Lang.T("Quatro hotéis no documento."), Lang.T("O documento abriu com quatro hotéis."), new string[] { Lang.T("Pesquisando hotéis em Gramado"), Lang.T("Lendo as regras de cada um"), Lang.T("Escrevendo o documento") }, 5200, 21400, 6100), hotels, null);
            say(a, n, true, Lang.T("Abre a Steam e acha os jogos mais vendidos"), null, null, null); say(a, n.AddMinutes(1), false, Lang.T("Os três primeiros são Horta Miúda, Torre de Cinza II e Lua Baixa."), WayWalk_("top", Lang.T("Abre a Steam e acha os jogos mais vendidos"), "ok", Lang.T("Lista lida."), Lang.T("A página Mais vendidos ficou aberta na Steam."), new string[] { Lang.T("Abrindo ") + "Steam", Lang.T("Clicando em ") + Lang.T("Mais vendidos"), Lang.T("Lendo os dez primeiros") }, 3900, 900, 2600), null, null); say(a, n.AddMinutes(6), true, Lang.T("Qual deles roda melhor aqui?"), null, null, null); say(a, n.AddMinutes(6), false, Lang.T("Horta Miúda. Ele pede 4 GB de memória de vídeo, e a sua placa tem 6 GB. Torre de Cinza II pede 8 GB."), null, null, "gemini-helium, Google Gemini.");
            if (w.Contains("muitos")) for (int i = 0; i < 9; i++) { DateTime k = n.AddMinutes(8 + i); say(a, k, true, i % 3 == 0 ? Lang.T("E qual está mais barato hoje?") : i % 3 == 1 ? Lang.T("Tem algum para jogar em dois no mesmo computador?") : Lang.T("Me diz em uma frase do que trata cada um"), null, null, null); say(a, k, false, i % 3 == 0 ? Lang.T("Lua Baixa, por R$ 14,99.") : i % 3 == 1 ? Lang.T("Horta Miúda tem tela dividida para duas pessoas.") : Lang.T("Horta Miúda é uma fazenda em miniatura, Torre de Cinza II é ação em uma torre que muda a cada subida, e Lua Baixa é um mistério em uma vila de pescadores."), null, null, null); }
            say(a, n.AddMinutes(30), true, Lang.T("Põe os dez primeiros numa planilha, com o preço de cada um"), null, null, null); Journey x = WayWalk_("xls", Lang.T("Põe os dez primeiros numa planilha, com o preço de cada um"), "ok", Lang.T("Planilha pronta."), Lang.T("Abri o arquivo e contei dez linhas, todas com preço."), new string[] { Lang.T("Lendo os dez primeiros"), "!" + Lang.T("Copiando os preços da lista"), Lang.T("Abrindo a página de cada jogo"), Lang.T("Anotando preço e desconto"), Lang.T("Criando a planilha"), Lang.T("Conferindo o arquivo") }, 2400, 4100, 23800, 5200, 3300, 1900); x.Steps[1].Got = Lang.T("Três jogos apareciam sem preço na lista."); x.Steps[1].Why = Lang.T("Copiar da lista é mais rápido do que abrir cada página."); x.Steps[2].Why = Lang.T("Na página de cada jogo o preço aparece sempre."); say(a, n.AddMinutes(32), false, Lang.T("Planilha pronta: dez jogos, com preço e desconto de hoje. O mais barato é Lua Baixa, R$ 14,99, e quatro estão em promoção."), x, sheet_, null);
            if (w.Contains("muitos")) { string[] more = { Lang.T("Presente para a Ana"), Lang.T("Conta de luz de dezembro"), Lang.T("Plano de treino para correr 5 km"), Lang.T("Trocar a senha do roteador"), Lang.T("Receita de pão de fermentação natural com farinha integral"), Lang.T("Capa para o trabalho de história"), Lang.T("Comparar três monitores"), Lang.T("Carta para o condomínio") }; for (int i = 0; i < 16; i++) { Topic t = new Topic { Id = "mais" + i, Name = more[i % more.Length], Named = true, Count = 2, Time = Store.Stamp(n.AddHours(-20 - i * 31)) }; diary.Topics.Add(t); Line l = new Line { Mine = false, Text = i % 2 == 0 ? Lang.T("Pronto, ficou guardado.") : Lang.T("Quer que eu continue de onde parou?"), Time = t.Time, Topic = t.Id }; diary.Talk.Insert(0, l); if (i == 1 || i == 3) t.Deed = new Deed { Request = t.Name, Said = Lang.T("O site pediu uma confirmação que só você pode dar."), Time = t.Time }; } }
            foreach (Topic t in diary.Topics) t.Count = diary.Talk.FindAll(delegate(Line l) { return l.Topic == t.Id; }).Count; open_ = w.Contains("half") ? c.Id : w.Contains("chat") || w.Contains("steps") || w.Contains("doing") ? a.Id : Topic.Home; pastOf = null; shownTalk = null; TalkPage_();
            if (w.Contains("doing")) { running = WayWalk_("vivo", Lang.T("Coloca também a nota de cada jogo"), null, null, null, new string[] { Lang.T("Abrindo a planilha"), Lang.T("Abrindo a página de cada jogo"), "!" + Lang.T("Lendo a nota de Torre de Cinza II") }, 1800, 9400, 3000); running.Begin(Lang.T("Abrindo a página de novo"), Lang.T("A nota ainda não tinha carregado."), false, Lang.T("Loja da Steam")); say(a, new DateTime(2026, 12, 25, 17, 59, 0), true, Lang.T("Coloca também a nota de cada jogo"), null, null, null); pastOf = null; shownTalk = null; TalkPage_(); }
        }
        /// A step that begins with "!" did not work.
        static Journey WayWalk_(string id, string asked, string end, string said, string proof, string[] steps, params int[] ms)
        {
            Journey j = new Journey(); long at = 0; j.Clock = delegate { return at; }; j.Asks(asked); for (int i = 0; i < steps.Length; i++) { bool bad = steps[i][0] == '!'; Stride s = j.Begin(steps[i].TrimStart('!'), null, false, null); at += ms[i]; j.Ended(s, bad ? Lang.T("Não deu desta vez.") : null, null); } if (end != null) j.Finish(end, said, proof); j.Json(); j.Id = "way-" + id; return j;
        }
    }
}
