using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// What the pages keep closed, because it is rarely used. Nothing in it is lost: the search of the menu knows the words of each one and opens it.
    public static class Folds
    {
        /// Page, name, title and the words people use for it. The order here is the order on the screen.
        internal static readonly string[][] All = {
            new string[] { "machine", "fine", Lang.T("Ajuste fino, só nos jogos"), "memoria watts limite temperatura aviso driver novo memory limit temperature" },
            new string[] { "machine", "curve", Lang.T("Voltagem e clock, ponto a ponto"), "curva undervolt mv volts curve voltage" },
            new string[] { "machine", "fans", Lang.T("Ventoinhas da placa"), "curva ventoinha fans" },
            new string[] { "machine", "cpu", Lang.T("Processador nos jogos"), "turbo epp speed shift nucleos plano cores plan" },
            new string[] { "machine", "cores", Lang.T("Núcleo por núcleo"), "cada nucleo rapidos pequenos clock ghz performance efficiency each core" },
            new string[] { "machine", "proof", Lang.T("Antes e depois do ajuste da placa"), "comparar ganho resultado compare gain" },
            new string[] { "machine", "volts", Lang.T("Limite de energia e voltagem do processador"), "pl1 pl2 throttlestop" },
            new string[] { "controls", "presets", Lang.T("Opções dos perfis"), "tomada bateria viagem plug" },
            new string[] { "controls", "health", Lang.T("Saúde do computador"), "teste processador discos ssd planilhas historico csv strain disks sheets" },
            new string[] { "cloak", "cloakshow", Lang.T("O que aparece nela"), "relogio recado nota andamento clock note" },
            new string[] { "cloak", "cloakcam", Lang.T("Foto de quem mexer"), "webcam camera foto photo" },
            new string[] { "cams", "camkeep", Lang.T("Guarda e privacidade"), "guardar dias espaço nuvem celular keep days space privacy" },
            new string[] { "advice", "reach-ready", Lang.T("Dá para mudar aqui"), "ajustes lista undervolt settings list" },
            new string[] { "advice", "reach-other", Lang.T("Fora do Box Box"), "bios xmp expo bar" },
            new string[] { "advice", "reach-no", Lang.T("Não dá neste computador"), "bloqueado locked" },
            new string[] { "memory", "weighed", Lang.T("O que estava presente nas quedas"), "causa suspeita cause suspect" },
            new string[] { "memory", "periods", Lang.T("Antes e depois de cada mudança"), "ritmo rhythm" },
            new string[] { "memory", "history", Lang.T("Todas as quedas"), "historico lista registro tela preta history black" },
            new string[] { "memory", "lessons", Lang.T("O que já aprendi com as partidas"), "aprendizado previsao calor learning forecast" },
            new string[] { "memory", "checks", Lang.T("O que está em ordem"), "raio x bateria tela windows iniciar startup checks" },
            new string[] { "memory", "drivers", Lang.T("Drivers das peças"), "driver versao audio rede version" },
            new string[] { "memory", "maker", Lang.T("Fabricante e BIOS"), "modelo suporte serial model support" },
            new string[] { "tasks", "skills", Lang.T("O que eu aprendi a fazer"), "rotina ensinada ensinar repetir passos routine teach repeat" },
            new string[] { "tasks", "files", Lang.T("Organizar arquivos"), "downloads pasta area trabalho desfazer mover files folder desktop undo" },
            new string[] { "mind", "learned", Lang.T("O que eu aprendi a fazer"), "rotina ensinada ensinar repetir passos tarefas routine teach repeat tasks" },
            new string[] { "mind", "call", Lang.T("Como me chamar"), "atalho parar mouse shortcut stop" },
            new string[] { "#general", "dyes", Lang.T("O que cada cor quer dizer"), "cores legenda significado faixa pneu verde roxo colors meaning legend band" },
            new string[] { "#general", "kept", Lang.T("O que fica guardado"), "pasta dados privacidade folder data privacy" },
            new string[] { "#general", "about", Lang.T("Apresentação e apoio"), "volta cafe doar tour coffee donate" },
            new string[] { "#assist", "swap", Lang.T("Quando trocar"), "fila ordem limite demora reserva outra assume queue order switch fallback" },
            new string[] { "#assist", "manner", Lang.T("Jeito de falar"), "personalidade tom curto humor personality tone short" },
            new string[] { "#assist", "me", Lang.T("Você e o seu dia"), "nome apelido cidade orcamento resumo agenda ical economia name city budget calendar" },
            new string[] { "#assist", "keeps", Lang.T("O que eu guardo das conversas"), "aprender historico privacidade apagar learn history privacy" },
            new string[] { "#assist", "mates", Lang.T("Seus assistentes"), "ajudantes criar helpers create" },
            new string[] { "#assist", "bill", Lang.T("Uso da IA"), "consultas tokens preco gasto cobranca calls price" },
            new string[] { "#assist", "listening", Lang.T("Ajustes de escuta"), "ouvido pronuncia ouvir listen hearing" },
            new string[] { "#assist", "speaking", Lang.T("Ajustes da fala"), "velocidade silencio speed quiet" },
            new string[] { "#assist", "rules", Lang.T("Avisos sobre o que é dito por perto"), "palavras escuta words" },
            new string[] { "#assist", "captions", Lang.T("Legenda e tradução ao vivo"), "traduzir subtitles translate captions" },
            new string[] { "#assist", "goods", Lang.T("O que você vende"), "negociador produtos vender sell products" },
            new string[] { "#links", "mail", Lang.T("E-mail"), "gmail imap correio mail" },
            new string[] { "#links", "house", Lang.T("Casa inteligente"), "home assistant luz tomada alexa lights" },
            new string[] { "#links", "music", "Spotify", "musica tocar playlist music play" },
            new string[] { "#links", "agents", Lang.T("Agentes de programação"), "agente codigo acp programar conversa coding agent" },
            new string[] { "#links", "tools", Lang.T("Ferramentas externas"), "mcp conexao plugin servidor tools server" },
            new string[] { "#links", "remote", Lang.T("Usar outro computador daqui"), "remoto convite notebook acesso remote invite laptop" },
            new string[] { "#agent", "taught", Lang.T("O que eu aprendi a fazer"), "rotina ensinar tarefa repetir routine teach repeat" },
            new string[] { "#agent", "plays", Lang.T("Dentro dos jogos"), "farmar macro anti cheat offline gravar farm record" },
            new string[] { "#areas", "share", Lang.T("Tarefas ensinadas"), "exportar importar passar export import share" },
            new string[] { "#areas", "leave", Lang.T("Tirar o Box Box deste computador"), "desinstalar uninstall" } };

        /// The one on this page that answers for what was typed: every word has to begin a word of it. null when none does.
        internal static string Find(string page, string said)
        {
            string q = Flat(said); if (q == "") return null; string[] want = Array.FindAll(q.Split(' '), delegate(string w) { return w.Length > 2; }); if (want.Length == 0) return null; string best = null; int most = 0; foreach (string[] f in All)
            {
                if (f[0] != page) continue; string name = " " + Flat(f[2]), more = name + " " + Flat(f[3]); int n = 1; foreach (string w in want) { if (!more.Contains(" " + w)) { n = 0; break; } if (name.Contains(" " + w)) n++; } if (n > most) { most = n; best = f[1]; }
            }
            return best;
        }
        static string Flat(string s) { return System.Text.RegularExpressions.Regex.Replace(Talk.Plain(s ?? "").Replace("-", ""), "[^a-z0-9]+", " ").Trim(); }
        /// The search looks for pages: each one also answers for what is folded in it.
        internal static void Teach(IDictionary<string, string> calls) { lock (All) foreach (string[] f in All) { string had; if (!calls.TryGetValue(f[0], out had)) continue; string more = Flat(f[2]) + " " + f[3]; if (!had.Contains(more)) calls[f[0]] = had + " " + more; } }

        /// In which of two columns each card goes, so that they end as close together as they can. The first stays on the left, and between equals the order of reading wins.
        internal static int[] Level(double[] high)
        {
            int n = Math.Min(high.Length, 12); int[] at = new int[high.Length]; double all = 0, best = double.MaxValue; foreach (double h in high) all += h; if (n < 2) return at; for (int way = 0; way < 1 << (n - 1); way++)
            {
                double right = 0; int turns = 0; for (int i = 1; i < n; i++) { bool there = (way >> (i - 1) & 1) == 1; if (there) right += high[i]; if (there != (i % 2 == 1)) turns++; } double off = Math.Abs(all - 2 * right) + turns * 6; if (off < best - .01) { best = off; for (int i = 1; i < n; i++) at[i] = way >> (i - 1) & 1; }
            }
            return at;
        }
    }

    sealed partial class Ui
    {
        sealed class Tucked { public string Id, Page; public StackPanel Row; public Button Head; public FrameworkElement Body; public TextBlock Say, Arrow; public Func<string> Now; public Border Rack; public bool Open; public Action Opens; /* the person opened it: what it needs is read now */ }
        readonly List<Tucked> tucked = new List<Tucked>(); string opened_ = ""; Border boxed;
        /// The card that holds the folded ones. It hides when none of them applies to this computer.
        StackPanel Rack_(StackPanel to, string title, string about)
        {
            Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(22, 17, 22, 8); b.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, 0, 0); StackPanel s = new StackPanel(); s.Tag = b; TextBlock t = new TextBlock(); t.Text = title; t.Style = (Style)Window.Resources["CardHead"]; s.Children.Add(t); if (about != null) { TextBlock m = Small(about); m.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(m); } StackPanel all = new StackPanel(); all.Margin = new Thickness(0, 9, 0, 0); all.Tag = b; s.Children.Add(all); b.Child = s; to.Children.Add(b); return all;
        }
        /// Takes the rows out of the card made last, without its title.
        StackPanel Emptied_() { Border b = boxed; StackPanel s = (StackPanel)b.Child; b.Child = null; ((Panel)b.Parent).Children.Remove(b); s.Children.RemoveAt(0); return s; }
        /// Closed, it says what it is for and how it is now. now: null when there is nothing to say.
        Tucked Tuck_(StackPanel rack, string id, string glyph, string about, Func<string> now, FrameworkElement body)
        {
            int place = Array.FindIndex(Folds.All, delegate(string[] f) { return f[1] == id; }); Tucked x = new Tucked { Id = id, Page = Folds.All[place][0], Now = now, Body = body, Rack = (Border)rack.Tag, Row = new StackPanel() }; string title = Folds.All[place][2]; x.Row.Tag = place; x.Row.Children.Add(Rule()); DockPanel d = new DockPanel();
            x.Arrow = new TextBlock(); x.Arrow.Text = "\uE70D"; x.Arrow.Style = (Style)Window.Resources["Glyph"]; x.Arrow.FontSize = 12; x.Arrow.Margin = new Thickness(14, 0, 2, 0); x.Arrow.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); x.Arrow.RenderTransformOrigin = new Point(.5, .5); DockPanel.SetDock(x.Arrow, Dock.Right); d.Children.Add(x.Arrow); x.Say = new TextBlock(); x.Say.FontSize = 13; x.Say.MaxWidth = 200; x.Say.TextTrimming = TextTrimming.CharacterEllipsis; x.Say.VerticalAlignment = VerticalAlignment.Center; x.Say.Margin = new Thickness(18, 0, 0, 0); DockPanel.SetDock(x.Say, Dock.Right); d.Children.Add(x.Say); d.Children.Add(Symbol(glyph, "SoftText")); ((TextBlock)d.Children[2]).VerticalAlignment = VerticalAlignment.Center;
            StackPanel w = new StackPanel(); TextBlock t = new TextBlock(); t.Text = title; t.FontSize = 15.5; t.TextWrapping = TextWrapping.Wrap; w.Children.Add(t); TextBlock m = Small(about); m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(0, 1, 0, 0); w.Children.Add(m); d.Children.Add(w); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 3, -10, 3); b.Content = d; b.Click += delegate { Open_(x, !x.Open, true); }; x.Head = b; x.Row.Children.Add(b);
            body.Margin = new Thickness(34, 2, 0, 14); body.Visibility = Visibility.Collapsed; x.Row.Children.Add(body); int at = 0; while (at < rack.Children.Count && (int)((FrameworkElement)rack.Children[at]).Tag < place) at++; rack.Children.Insert(at, x.Row); tucked.Add(x); if (opened_ == "*" || opened_ == id) Open_(x, true, false); Named_(x); return x;
        }
        Tucked Tuck_(StackPanel rack, string id, string glyph, string about, Func<string> now) { return Tuck_(rack, id, glyph, about, now, Emptied_()); }
        void Named_(Tucked x) { AutomationProperties.SetName(x.Head, Folds.All[(int)x.Row.Tag][2] + (x.Say.Text == "" ? "" : ": " + x.Say.Text) + ". " + (x.Open ? Lang.T("Aberto") : Lang.T("Fechado"))); }
        void Open_(Tucked x, bool open, bool move)
        {
            if (x.Open == open) return; x.Open = open; double turned = open ? 180 : 0; RotateTransform r = x.Arrow.RenderTransform as RotateTransform; if (r == null || r.IsFrozen) x.Arrow.RenderTransform = r = new RotateTransform(0); double from = r.Angle; Glide.Halt(r, RotateTransform.AngleProperty); r.Angle = turned; if (move && Glide.On) { Glide.Shift(x.Row, delegate { x.Body.Visibility = If(open); }); Glide.Run(r, RotateTransform.AngleProperty, from, turned, 0, Glide.Long, Glide.Swift, null); if (open) Glide.Come(x.Body, 0, -Glide.Near, 0, Glide.Calm); } else x.Body.Visibility = If(open); Named_(x); if (x == agentsFold_) Window.Dispatcher.BeginInvoke(new Action(ShowAssist), DispatcherPriority.Loaded); /* the question above is asked in one place only */ if (open && !example && x.Opens != null) x.Opens(); Window.Dispatcher.BeginInvoke(new Action(delegate { Frosted.Follow(false); }), DispatcherPriority.Loaded);
        }
        /// For the pictures: "*" opens all of them.
        void Unfold_(string id) { opened_ = id; foreach (Tucked x in tucked) if (id == "*" || x.Id == id) Open_(x, true, false); }
        /// The words at the right follow what is true now.
        void Tucks_()
        {
            string at = page == "settings" ? "#" + part : page; List<Border> seen = new List<Border>(), all = new List<Border>(); foreach (Tucked x in tucked) { if (x.Page != at) continue; string say = x.Now == null ? null : x.Now(); if (x.Say.Text != (say ?? "")) { x.Say.Text = say ?? ""; Named_(x); } if (!all.Contains(x.Rack)) all.Add(x.Rack); if (x.Row.Visibility == Visibility.Visible) seen.Add(x.Rack); } foreach (Border b in all) b.Visibility = If(seen.Contains(b)); Dim_();
        }
        /// Someone looked for it in the menu: the page opens with it in sight.
        void Sought_()
        {
            if (!finding) return; string at = page == "settings" ? "#" + part : page, id = Folds.Find(at, Get<TextBox>("Find").Text); if (id != null) Window.Dispatcher.BeginInvoke(new Action(delegate { Reveal_(id); }), DispatcherPriority.Background);
        }
        void Reveal_(string id)
        {
            if (id == "checks") { MemoryPart("pc"); return; } /* the computer drawn at the top is the answer */ FrameworkElement seen_; if (spots_.TryGetValue(id, out seen_)) { Sight_(seen_); return; } /* it is never folded */ Tucked x = tucked.Find(delegate(Tucked y) { return y.Id == id; }); if (x == null || x.Row.Visibility != Visibility.Visible) return; if (page == "memory") MemoryPart(Array.IndexOf(OfParts, id) >= 0 ? "pc" : "falls"); Open_(x, true, true); x.Row.UpdateLayout(); DependencyObject o = x.Row; while (o != null && !(o is ScrollViewer)) o = VisualTreeHelper.GetParent(o); ScrollViewer v = o as ScrollViewer; if (v == null) return; try { v.ScrollToVerticalOffset(x.Row.TransformToAncestor((Visual)v.Content).Transform(new Point()).Y - 100); } catch (InvalidOperationException) { } x.Head.Focus();
        }

        // ---- two columns that end together
        readonly Dictionary<Grid, string> evened = new Dictionary<Grid, string>();
        /// Two columns of cards that nearly end together do end together: the last card of the shorter one takes what is missing. A bigger difference stays as it is, because a card with a hole in it is worse.
        void Flush_(Panel left, Panel right, double most)
        {
            Window.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (left.ActualWidth < 60 || right.ActualWidth < 60) return; Border[] last = new Border[2]; double[] high = new double[2]; Panel[] both = { left, right }; for (int i = 0; i < 2; i++) foreach (UIElement e in both[i].Children) if (e.Visibility == Visibility.Visible) last[i] = e as Border; foreach (Border b in last) if (b != null) b.MinHeight = 0;
                left.UpdateLayout(); for (int i = 0; i < 2; i++) foreach (UIElement e in both[i].Children) if (e.Visibility == Visibility.Visible) high[i] += e.DesiredSize.Height; int less = high[0] < high[1] ? 0 : 1; double gap = high[1 - less] - high[less]; if (last[less] == null || gap < .5 || gap > most || Math.Abs(left.TranslatePoint(new Point(), right).X) < 60) return; last[less].MinHeight = last[less].ActualHeight + gap;
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        /// Shares the cards between two columns by the height each one has now. Done again only when a card comes or goes, or when the window changes.
        void Even_(Grid g, params FrameworkElement[] cards)
        {
            if (g.ActualWidth < 100) return; StackPanel left = (StackPanel)g.Children[0], right = (StackPanel)g.Children[1]; List<FrameworkElement> l = new List<FrameworkElement>(); string key = Math.Round(g.ActualWidth / 30).ToString(); for (int i = 0; i < cards.Length; i++) if (cards[i].Visibility == Visibility.Visible) { l.Add(cards[i]); key += "|" + i; } string was; if (evened.TryGetValue(g, out was) && was == key) return; evened[g] = key;
            double[] high = new double[l.Count]; for (int i = 0; i < high.Length; i++) { bool here = left.Children.Contains(l[i]); l[i].Measure(new Size((here ? left : right).ActualWidth, double.PositiveInfinity)); high[i] = l[i].DesiredSize.Height; } int[] at = Folds.Level(high); int[] n = new int[2]; bool same = true; for (int i = 0; i < l.Count; i++) { StackPanel to = at[i] == 0 ? left : right; same &= to.Children.Contains(l[i]) && to.Children.IndexOf(l[i]) >= n[at[i]]; n[at[i]] = to.Children.IndexOf(l[i]) + 1; } Flush_(left, right, 60); if (same) return; foreach (FrameworkElement e in cards) ((Panel)e.Parent).Children.Remove(e); for (int i = 0; i < l.Count; i++) (at[i] == 0 ? left : right).Children.Add(l[i]); foreach (FrameworkElement e in cards) if (e.Parent == null) left.Children.Add(e);
        }
    }
}
