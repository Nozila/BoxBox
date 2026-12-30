using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// The window, third part: what was concluded from the recordings and from the check-up. Every line here is computed.
    sealed partial class Ui
    {
        static readonly string[] Holders = { "SoftText", "Cpu", "Gpu", "Track" };
        static double[] Parts(Report r) { return new double[] { r.Held, r.Cpu + r.Core, r.Gpu, r.Free }; }
        /// The parts of one whole in whole percents that add up to 100: what is left of the rounding goes to who lost the most by it. A part under 1% is said in words, and so it counts as none here.
        internal static int[] Whole(params double[] parts)
        {
            int[] r = new int[parts.Length]; double all = 0; foreach (double v in parts) all += v; if (all <= 0) return r; double kept = 0; foreach (double v in parts) if (v / all >= .01) kept += v; int left = 100; double[] lost = new double[parts.Length];
            for (int i = 0; i < parts.Length; i++) { if (parts[i] / all < .01) { lost[i] = -1; continue; } double x = parts[i] / kept * 100; r[i] = (int)Math.Floor(x + 1e-9); lost[i] = x - r[i]; left -= r[i]; } for (; left > 0; left--) { int most = 0; for (int i = 1; i < lost.Length; i++) if (lost[i] > lost[most] + 1e-9) most = i; r[most]++; lost[most] = -1; } return r;
        }
        internal static string Portion(double v, int whole) { return v > 0 && v < .01 ? Lang.T("Menos de 1%") : whole + "%"; }
        static string Percent(double v) { return v > 0 && v < .01 ? Lang.T("Menos de 1%") : Num(v * 100, "0") + "%"; }
        /// The legend of the bar, with the numbers.
        void Key(Panel to, Report r, bool whole = true)
        {
            Glide.Clear(to); double[] p = Parts(r); int[] w = Whole(p); string[] names = { Lang.T("Limite de ") + r.Cap + " FPS", Lang.T("Processador"), Lang.T("Placa de vídeo"), Lang.T("Nada segurou") }; for (int i = 0; i < 4; i++) { if (p[i] <= .004) continue; StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Margin = new Thickness(0, 0, 22, 4); Rectangle b = new Rectangle(); b.Width = b.Height = 9; b.RadiusX = b.RadiusY = 2.5; b.Margin = new Thickness(0, 1, 8, 0); b.SetResourceReference(Shape.FillProperty, Holders[i]); s.Children.Add(b); TextBlock t = Small(names[i] + " "); s.Children.Add(t); TextBlock n = new TextBlock(); n.Text = whole ? Portion(p[i], w[i]) : Percent(p[i]); n.FontSize = 13; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); to.Children.Add(s); }
        }
        void Do(string act, string about)
        {
            if (act == null) return; if (act == "starts") { startsOpen = !startsOpen; starts = null; startNote = null; organ = "windows"; organPicked = true; Starts_(); return; } if (act.StartsWith("set:")) { if (example) return; if (!Checkup.Set(act.Substring(4))) Settings_(act == "set:mode" ? "ms-settings:gaming-gamemode" : "ms-settings:gaming-gamedvr"); LookAround(); return; } if (act == "bench") Page("bench"); else if (act == "machine") Page("machine"); else if (act == "health") { MemoryPart("falls"); Page("memory"); } else if (act == "tune") { GamePart("tune"); game = about; shownGames = null; Page("games"); } else if (act == "game") { GamePart("now"); game = about; shownGames = null; Page("games"); } else if (act.StartsWith("ms-settings:")) Settings_(act);
        }
        /// One conclusion: what it is, the numbers, how sure, and what to do.
        void Say(StackPanel to, Finding f, bool named) { Say(to, f, named, false); }
        void Say(StackPanel to, Finding f, bool named, bool main)
        {
            string glyph = f.Kind == "good" ? "\uE73E" : f.Kind == "info" ? "\uE946" : "\uE7BA", color = f.Kind == "bad" ? "Bad" : f.Kind == "warn" ? "Hot" : f.Kind == "good" ? "Good" : "SoftText"; if (to.Children.Count > 0) to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 14, 0, 14); d.Children.Add(Symbol(glyph, color));
            string label = named && f.Game != null ? Lang.T("Ver no jogo") : f.Label, act = named && f.Game != null ? "game" : f.Act; if (label != null) { Button b = new Button(); b.Content = label; b.FontSize = 13; b.Padding = new Thickness(14, 6, 14, 7); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(24, 0, 0, 0); if (main) b.Style = (Style)Window.Resources["Primary"]; string about = f.Game; b.Click += delegate { Do(act, about); }; AutomationProperties.SetName(b, label + ": " + f.Title); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied((named && f.Game != null ? Of(f.Game).Name + ": " + char.ToLower(f.Title[0]) + f.Title.Substring(1) : f.Title)); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); TextBlock more = Small(""); Fold_(more, f.Text); more.Margin = new Thickness(0, 3, 0, 0); more.LineHeight = 19; more.MaxWidth = 760; more.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(more);
            if (f.Proof != null) { TextBlock p = Small(f.Sure + Lang.T(" em ", "over") + f.Proof); p.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(p); } d.Children.Add(s); to.Children.Add(d);
        }
        static Finding From(Check c) { Finding f = new Finding(); f.Kind = c.Kind; f.Title = c.Name + ": " + char.ToLower(c.Value[0]) + c.Value.Substring(1); f.Text = c.Text; f.Label = c.Label; f.Act = c.Act; f.Weight = c.Kind == "bad" ? 96 : 66; return f; }

        // ---- the first page
        /// The few things that matter most, from every game, the failures and the check-up together.
        void Best()
        {
            Compare_(); List<Finding> l = Pending(null); l.RemoveAll(delegate(Finding f) { return ledger.Quiet.Contains(Quoted(f)); }); StackPanel to = Get<StackPanel>("Noticed"); Glide.Clear(to); for (int i = 0; i < l.Count && i < 5; i++) Say(to, l[i], true); if (l.Count > 5) { to.Children.Add(Rule()); Button b = Chip(Lang.T("Ver os ") + l.Count + Lang.T(" avisos"), delegate { Page("alerts"); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 12); to.Children.Add(b); } if (l.Count > 0) Older_(to); else to.Children.Add(book.Sessions.Count == 0 || bookLost != null ? Past_("\uE9D9", Lang.T("Ainda estou conhecendo este computador"), Lang.T("Jogue alguns minutos com o Box Box aberto. As conclusões aparecem aqui, tiradas do que eu medir.")) : Nothing("\uE73E", Lang.T("Nada pedindo atenção"), Lang.T("Nada do que medi até agora precisa de ajuste.")));
        }
        /// Next to the frame rate: who is holding the game, live or in the last match.
        void Holder(Stats s, bool live)
        {
            WarnLook(s, live); StackPanel to = Get<StackPanel>("VerdictParts"); Glide.Clear(to); Report r; string key = Latest; Get<Border>("VerdictBar").SetResourceReference(Border.BackgroundProperty, live && s.SayKind > 0 ? "Hot" : "Accent");
            if (live)
            {
                Say("VerdictTitle", string.IsNullOrEmpty(s.Say) ? Lang.T("Nada segurando o jogo") : s.Say); Say("VerdictText", string.IsNullOrEmpty(s.Say) ? Lang.T("Processador e placa têm folga agora.") : s.SayMore ?? ""); if ((s.Say ?? "") != verdict) { verdict = s.Say ?? ""; Glide.Swap(Get<TextBlock>("VerdictTitle"), 0); Glide.Swap(Get<TextBlock>("VerdictText"), 40); }
                foreach (object[] m in new object[][] { new object[] { Lang.T("Núcleo mais cheio"), s.Core, "Cpu" }, new object[] { Lang.T("Placa de vídeo"), s.GpuUse, "Gpu" } }) { double v = (double)m[1]; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 6); TextBlock n = new TextBlock(); n.Text = v < 0 ? "–" : Num(v, "0") + "%"; n.FontSize = 13; n.FontWeight = FontWeights.SemiBold; DockPanel.SetDock(n, Dock.Right); d.Children.Add(n); d.Children.Add(Small((string)m[0])); to.Children.Add(d); Meter b = new Meter(); b.Height = 8; b.Set(v / 100, (string)m[2]); to.Children.Add(b); } return;
            }
            if (key == null || !book.Reports.TryGetValue(key, out r) || r.Minutes < 1) { Say("VerdictTitle", Lang.T("Quem segura o jogo")); Say("VerdictText", Lang.T("Depois de uma partida, digo aqui qual destes foi:")); foreach (string[] q in new string[][] { new string[] { "Cpu", Lang.T("Processador"), Lang.T("Cálculos do jogo") }, new string[] { "Gpu", Lang.T("Placa de vídeo"), Lang.T("Desenho da imagem") }, new string[] { "SoftText", Lang.T("Limite de FPS"), Lang.T("V-Sync ou trava ligada") } }) { DockPanel d = new DockPanel(); d.Margin = new Thickness(15, 8, 0, 0); Rectangle b = new Rectangle(); b.Width = b.Height = 9; b.RadiusX = b.RadiusY = 2.5; b.Margin = new Thickness(0, 1, 9, 0); b.SetResourceReference(Shape.FillProperty, q[0]); d.Children.Add(b); TextBlock n = new TextBlock(); n.Text = q[1]; n.FontSize = 13; n.FontWeight = FontWeights.SemiBold; n.Margin = new Thickness(0, 0, 8, 0); d.Children.Add(n); TextBlock m = Small(q[2]); m.TextWrapping = TextWrapping.NoWrap; m.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(m); to.Children.Add(d); } return; }
            Say("VerdictTitle", r.Headline); Say("VerdictText", Lang.T("Em ") + Num(Math.Max(1, r.Minutes), "0") + Lang.T(" min de ") + Of(key).Name + "."); Shares bar = new Shares(); bar.Height = 14; bar.Set(Parts(r), Holders); List<string> first = new List<string>(); foreach (Lever l in r.Levers) if (first.Count < 2) first.Add(char.ToLower(l.Name[0]) + l.Name.Substring(1)); string tip = r.Main == "lock" ? Lang.T("Solte o limite para ver do que o computador é capaz.") : first.Count > 0 ? Lang.T("Comece por ") + string.Join(Lang.T(" e "), first.ToArray()) + "." : r.Main == "cpu" ? Lang.T("Ainda não leio os ajustes deste jogo. Em geral, distância e quantidade de personagens pesam no processador, e resolução quase não.") : r.Main == "gpu" ? Lang.T("Ainda não leio os ajustes deste jogo. Em geral, resolução, sombras e efeitos pesam na placa.") : null; if (tip != null) { TextBlock h = Small(tip); h.Margin = new Thickness(17, 0, 0, 14); to.Children.Add(h); } to.Children.Add(bar); WrapPanel p = new WrapPanel(); p.Margin = new Thickness(0, 10, 0, 0); Key(p, r, false); to.Children.Add(p);
        }

        // ---- one game
        void ShowReport(string key, GameProfile p)
        {
            Report r; if (!book.Reports.TryGetValue(key, out r)) { r = new Report(); r.Key = key; r.Goal = p != null && p.Goal > 0 ? p.Goal : Analyst.Goal(key, book.Facts.Hz); GameFile f; book.Options.TryGetValue(key, out f); r.File = f; Need n = new Need(); n.Name = Lang.T("Dizer quem segura o jogo"); n.Want = 5; n.Unit = Lang.T("min de jogo"); r.Needs.Add(n); }
            GameInfo had; int played = book.Games.TryGetValue(key, out had) && had != null ? had.Seconds : 0; string stand = Analyst.Stand(r, played); bool mute = stand == "mute", known = r.Minutes >= 1; UniformGrid figures = Get<UniformGrid>("GameFigures"); Glide.Clear(figures); Get<Border>("GameSum").Visibility = If(known || mute); Get<StackPanel>("GoalRow").Visibility = If(!mute); Get<TextBlock>("FindHead").Margin = new Thickness(4, known || mute ? 34 : 6, 0, 12); foreach (string[] c in mute ? Watched_(r.Seen, played) : new string[][] { new string[] { known && r.Low > 0 ? Num(r.Low, "0") : "–", Lang.T("1% mais lentos") }, new string[] { known ? Num(r.Jerks, "0.0") : "–", Lang.T("Engasgos por minuto") }, new string[] { known ? Num(r.Reach * 100, "0") + "%" : "–", Lang.T("Do tempo na meta") }, new string[] { r.Load >= 0 ? Num(r.Load * 100, "0") + "%" : "–", Lang.T("Da força da placa") } }) { StackPanel s = new StackPanel(); TextBlock v = new TextBlock(); v.Text = c[0]; v.Style = (Style)Window.Resources["Number"]; v.FontSize = 26; s.Children.Add(v); TextBlock t = Small(c[1]); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 14, 0); s.Children.Add(t); figures.Children.Add(s); }
            Mean_(known ? r : null); Muted_(mute ? r : null, key); Finding lead = known ? Lead_(r) : null; GoalAt_(known); foreach (string n in new string[] { "ShareArea", "SpreadArea" }) Get<StackPanel>(n).Visibility = If(known); if (known) { Say("ReportTitle", lead == null ? r.Headline : lead.Title); TextBlock said = Get<TextBlock>("LeadText"); said.Visibility = If(lead != null); if (lead != null && r.Fix != null && lead.Text.Contains(r.Cure)) { string rest = Tied(lead.Text.Substring(lead.Text.IndexOf(r.Cure) + r.Cure.Length)); /* the share is right below, in the bar */ if (rest == "") said.Text = Tied(r.Cure); else Unfold(said, Tied(r.Cure) + rest, Tied(r.Cure).Length, false); said.Tag = null; } else if (lead != null) { said.Tag = null; Fold_(said, lead.Text); } LeadGo_(r, lead); Get<Shares>("ShareBar").Set(Parts(r), Holders); Key(Get<WrapPanel>("ShareKey"), r); Get<WrapPanel>("ShareKey").Visibility = Get<Shares>("ShareBar").Visibility; Get<Bars>("FpsBars").Set(r); Say("BarsNote", Num(r.Minutes, "0") + Lang.T(" min em ") + Count(r.Matches, "partida", "partidas") + (book.Part.ContainsKey(key) && book.Part[key] != null ? ", " + book.Part[key].ToLowerInvariant() : "")); }
            StackPanel to = Get<StackPanel>("FindingList"); Glide.Clear(to); foreach (Finding f in r.Findings) if (f != lead) Say(to, f, false); Learner.Notes n2; if (book.Learned.TryGetValue(key, out n2) && n2 != null && n2.Verdict != null) foreach (Insight i in book.Insights) if (i.Weight == 80 && i.Title.Contains(Of(key).Name)) Say(to, i); bool alone = to.Children.Count == 0 && (lead != null || mute); Get<Border>("FindingBox").Visibility = Get<TextBlock>("FindHead").Visibility = If(!alone); if (to.Children.Count == 0 && !alone) to.Children.Add(Past_("\uE9D9", Lang.T("Ainda sem conclusão para este jogo"), stand == "none" ? (had != null && had.Minutes > 0 ? Lang.T("Ainda não acompanhei nenhuma partida dele aqui. As horas acima vêm da loja.") : Lang.T("Ainda não acompanhei nenhuma partida dele aqui.")) : Lang.T("Preciso de mais tempo de jogo. Mais abaixo está o que falta para cada resposta.")));
            ListBox goal = Get<ListBox>("Goal"); goal.Items.Clear(); List<int> rates = new List<int> { 0, 60, 90, 120 }; if (book.Facts.Hz > 60 && !rates.Contains(book.Facts.Hz)) rates.Add(book.Facts.Hz); int mine = p == null ? 0 : p.Goal; if (mine > 0 && !rates.Contains(mine)) rates.Add(mine); foreach (int v in rates) { ListBoxItem i = new ListBoxItem(); i.Tag = v; i.Content = v == 0 ? Lang.T("Automática (") + Analyst.Goal(key, book.Facts.Hz) + ")" : v.ToString(); i.IsSelected = v == mine; goal.Items.Add(i); }
            to = Get<StackPanel>("LeverList"); Glide.Clear(to); foreach (Lever l in r.Levers) Pair(to, l.Name, l.Now + "  →  " + l.To, l.Why, l.Sure); foreach (Effect e in r.Effects) if (!r.Levers.Exists(delegate(Lever l) { return l.Name == e.Name; })) Pair(to, e.Name, e.From + "  →  " + e.To, e.Real ? Lang.T("Mudou o FPS em ") + (e.Gain > 0 ? "+" : "−") + Num(Math.Abs(e.Gain) * 100, "0.0") + "%." : Lang.T("Sem diferença que dê para separar do acaso."), Lang.T("Medido aqui")); Get<StackPanel>("LeverArea").Visibility = If(to.Children.Count > 0);
            Levels(key, r.File);
            to = Get<StackPanel>("NeedList"); Glide.Clear(to); List<Need> needs = Analyst.Left(r, played); foreach (Need n in needs) { if (to.Children.Count > 0) to.Children.Add(Rule()); Grid g = new Grid(); g.Margin = new Thickness(0, 12, 0, 12); foreach (double w in new double[] { 1.5, 1, 1.3 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(w, GridUnitType.Star); g.ColumnDefinitions.Add(c); } TextBlock a = new TextBlock(); a.Text = n.Name; a.FontWeight = FontWeights.SemiBold; a.TextWrapping = TextWrapping.Wrap; g.Children.Add(a); Meter m = new Meter(); m.Height = 6; m.Set(n.Have / n.Want, "Accent"); m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(16, 0, 20, 0); Grid.SetColumn(m, 1); g.Children.Add(m); TextBlock t = Small(Num(Math.Floor(n.Have), "0") + Lang.T(" de ") + Num(n.Want, "0") + " " + n.Unit); Grid.SetColumn(t, 2); g.Children.Add(t); to.Children.Add(g); } Get<StackPanel>("NeedArea").Visibility = If(needs.Count > 0);
        }
        /// The conclusion that answers the page: who holds the game, and what that costs. It is told at the top, and not again in the list.
        internal static Finding Lead_(Report r) { string m = r.Main; return m == "" ? null : r.Findings.Find(delegate(Finding f) { return m == "lock" ? f.Id == "lock" : f.Id == "goal" && f.Kind != "good"; }); }
        /// The goal stands with the time in each rate when there is one, and beside the title of the list when there is not.
        void GoalAt_(bool known) { StackPanel row = Get<StackPanel>("GoalRow"); DockPanel to = Get<DockPanel>(known ? "SpreadHead" : "FindTop"), from = row.Parent as DockPanel; row.VerticalAlignment = known ? VerticalAlignment.Center : VerticalAlignment.Bottom; row.Margin = new Thickness(20, 0, 0, known ? 0 : 10); if (from == to) return; from.Children.Remove(row); to.Children.Insert(0, row); }
        /// What solves it, and then how to know that it did.
        void LeadGo_(Report r, Finding lead)
        {
            StackPanel to = Get<StackPanel>("LeadGo"); to.Children.Clear(); if (lead == null) return; string about = lead.Game; if (lead.Label != null) { Button b = Act(lead.Label, delegate { Do(lead.Act, about); }); b.VerticalAlignment = VerticalAlignment.Center; to.Children.Add(b); }
            if (r.Fix != null && lead.Kind != "good") { Button b = Act(Lang.T("Ver o que trocar"), delegate { Do("tune", about); string at = r.Fix == "driver" ? "DriverArea" : "OptionBox"; Window.Dispatcher.BeginInvoke(new Action(delegate { Get<FrameworkElement>(at).BringIntoView(); }), System.Windows.Threading.DispatcherPriority.Background); }); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(0, 0, 8, 0); b.FontWeight = FontWeights.SemiBold; to.Children.Insert(0, b); }
        }
        /// The figures of a game that does not tell its frames: only what was really read, so there may be fewer of them.
        static string[][] Watched_(Watched s, int played)
        {
            List<string[]> l = new List<string[]>(); if (s == null) { l.Add(new string[] { Long(played), Lang.T("Acompanhadas aqui") }); return l.ToArray(); }
            int read = (int)(s.Minutes * 60); Func<string, double, double, string> top = delegate(string name, double mean, double most) { return name + "\n" + (most - mean >= 1.5 ? string.Format(Lang.T("Em média, pico de {0}°"), Num(most, "0")) : Lang.T("Em média")); }; /* how long every number beside it was read for; the mean and the peak only when they are two different numbers */
            l.Add(new string[] { Long(read), read < played * .9 ? Lang.T("De medição") + "\n" + string.Format(Lang.T("Em {0} de jogo aqui"), Long(played)) : Lang.T("De medição") }); if (s.CpuTemp > 0) l.Add(new string[] { Num(s.CpuTemp, "0") + "°", top(Lang.T("Processador"), s.CpuTemp, s.CpuTop) }); if (s.GpuTemp > 0) l.Add(new string[] { Num(s.GpuTemp, "0") + "°", top(Lang.T("Placa"), s.GpuTemp, s.GpuTop) });
            if (s.GpuUse > 0) l.Add(new string[] { Num(s.GpuUse, "0") + "%", Lang.T("Uso da placa") + "\n" + Lang.T("Em média") }); if (s.Video > 0) l.Add(new string[] { Num(s.Video, "0.0") + " GB", Lang.T("Memória de vídeo") + "\n" + Lang.T("No pico") }); return l.ToArray();
        }
        /// The number of the page: how many frames, on average. The other figures are what explains it, and so they are smaller.
        void Mean_(Report r)
        {
            StackPanel to = Get<StackPanel>("GameMean"); to.Children.Clear(); to.Visibility = If(r != null); if (r == null) return; TextBlock n = new TextBlock(); n.Style = (Style)Window.Resources["Number"]; n.FontSize = 64; n.LineHeight = 66; n.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; n.Text = Num(r.Fps, "0"); to.Children.Add(n); TextBlock t = new TextBlock(); t.Text = Lang.T("FPS em média"); t.FontWeight = FontWeights.SemiBold; to.Children.Add(t);
        }
        internal sealed class Tale_ { public string Title, Text, Left, Right; public double Share; public bool Cpu; }
        /// What the readings without frames answer: which part was at its limit, and for how much of the time. null when there were no readings.
        internal static Tale_ Limit_(Watched s)
        {
            if (s == null) return null; Tale_ t = new Tale_(); t.Cpu = s.Cpu > s.Gpu; t.Share = Math.Max(s.Cpu, s.Gpu); bool much = t.Share >= .4; Func<double, string, string> of = delegate(double v, string where) { return v < .005 ? Lang.T("Nunca ") + where : Percent(v) + " " + where; }; string roof = Lang.T("no teto de calor"), most = Lang.T("no máximo"); t.Left = t.Cpu ? Up_(roof) : of(s.Cpu, roof); t.Right = t.Cpu || t.Share < .005 ? of(s.Gpu, most) : Up_(most); /* the share of the one in the middle is already there, in big */
            string cost = " " + Lang.T("Sem o FPS, não sei quanto isso custou."); t.Title = !much ? t.Share < .005 ? Lang.T("Nada chegou ao limite neste jogo") : Lang.T("Quase sempre houve folga") : t.Cpu ? Lang.T("O processador ficou no teto de calor") : Lang.T("A placa trabalhou no máximo"); t.Text = !much ? t.Cpu ? Lang.T("O processador foi quem mais chegou perto, e por pouco tempo.") : t.Share < .005 ? Lang.T("Processador e placa trabalharam com folga o tempo todo que medi.") : Lang.T("A placa foi quem mais chegou ao máximo, e por pouco tempo.") : (t.Cpu ? Lang.T("Nesses momentos ele baixa o clock para esfriar.") : Lang.T("Resolução, sombras e efeitos pesam nela.")) + cost; return t;
        }
        /// The page of a game that does not tell its frames: what was read answers first, and right under it stands how to get the frames. null hides it.
        void Muted_(Report r, string key)
        {
            Get<StackPanel>("MuteArea").Visibility = If(r != null); Get<StackPanel>("EffortArea").Visibility = Visibility.Collapsed; if (r == null) return; Tale_ t = Limit_(r.Seen); Duo duo = Get<Duo>("MuteDuo"); if (t == null) duo.Set(-1, -1, "Cpu", "Gpu", 0); else duo.Set(r.Seen.Cpu, r.Seen.Gpu, "Cpu", "Gpu", 0);
            Say("MuteBig", t == null ? "–" : Num(t.Share * 100, "0") + "%"); Say("MuteWord", t == null ? Lang.T("Sem leitura") : Lang.T("Do tempo")); Say("MuteLeft", t == null ? "–" : t.Left); Say("MuteRight", t == null ? "–" : t.Right); Say("MuteTitle", t == null ? Lang.T("Só sei quanto tempo você jogou") : t.Title); Say("MuteText", t == null ? Lang.T("Nem o calor nem o uso das peças foram lidos enquanto este jogo estava aberto.") : t.Text); AutomationProperties.SetName(duo, t == null ? Lang.T("Sem leitura") : t.Title + ", " + Num(t.Share * 100, "0") + "%");
            string need = Owed_(last); StackPanel go = Get<StackPanel>("MuteGo"); go.Children.Clear(); bool shut = need != ""; Say("MuteHow", shut ? Lang.T("Falta a permissão para contar o FPS") : Lang.T("Como conseguir o FPS")); Say("MuteHowText", shut ? Lang.T("O Windows pergunta uma vez. Depois disso, a próxima partida já conta.") : Lang.T("No online, o anti-cheat costuma esconder. Grave um teste na campanha: em 1 minuto dá para saber."));
            go.Children.Add(shut ? Act(Lang.T("Liberar"), delegate { if (!example) Unlock(); }) : Act(Lang.T("Gravar um teste"), delegate { Page("bench"); })); ((Button)go.Children[0]).FontWeight = FontWeights.SemiBold; List<List<Moment>> played; if (t == null || !book.Played.TryGetValue(key, out played) || played.Count == 0) return; bool cpu = t.Cpu;
            List<Moment> m = played[0]; List<Effort.Slice> l = Effort.Cut(m, 72, delegate(Moment x) { return cpu ? x.CpuTemp : x.GpuUse; }, delegate(Moment x) { return cpu ? x.CpuLimit : x.GpuLimit; }); if (l.FindAll(delegate(Effort.Slice x) { return x.Value > 0; }).Count < 12) return; double from = 0, to = 100; if (cpu) { from = 40; foreach (Effort.Slice x in l) if (x.Value > 0) from = Math.Min(from, Math.Floor(x.Value / 10) * 10); }
            Get<StackPanel>("EffortArea").Visibility = Visibility.Visible; Get<Effort>("EffortBars").Set(l, (m[m.Count - 1].At - m[0].At) / 60, from, to, cpu ? "Cpu" : "Gpu", cpu ? "°" : "%"); Say("EffortTitle", cpu ? Lang.T("Calor do processador na última partida") : Lang.T("Uso da placa na última partida")); Say("EffortNote", cpu ? Lang.T("Aceso: no teto de calor") : Lang.T("Aceso: no máximo"));
        }
        void Pair(StackPanel to, string name, string change, string why, string sure)
        {
            if (to.Children.Count > 0) to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); FrameworkElement tag = Tag(sure); tag.VerticalAlignment = VerticalAlignment.Center; tag.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(tag, Dock.Right); d.Children.Add(tag); TextBlock c = new TextBlock(); c.Text = change; c.FontWeight = FontWeights.SemiBold; c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = name; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); TextBlock t = Small(why); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); d.Children.Add(s); to.Children.Add(d);
        }
        int Wish(string key) { GameProfile p = config.Game(key); return p == null ? 0 : p.Goal; }

        // ---- the check-up and the programs that weigh
        List<Check> checks; List<Eater> eaters; bool looking, weighing, checksLost, eatersLost; string closing; // the lost ones: the reading failed, which is not the same as finding nothing
        DateTime checksAt, eatersAt, searchedAt;
        /// How old a reading may be before it is made again when the person opens its page or comes back to the window. With a game open, the one that asks Windows for many things waits longer.
        internal static bool Stale_(DateTime read, DateTime now, int seconds, bool game) { return read > now || (now - read).TotalSeconds >= (game ? seconds * 10 : seconds); }
        /// The page was opened, or the window came to the front again: what may have changed outside is read again, so that no button has to ask for it.
        void Refresh_()
        {
            if (example || Window.WindowState == WindowState.Minimized) return; if (page == "now" && Window.IsVisible && Get<Border>("TroubleBox").Visibility == Visibility.Visible) troubleRead = true; DateTime n = DateTime.Now; if ((page == "memory" || page == "alerts" || page == "advice") && checks != null && Stale_(checksAt, n, 60, link.Stats.Game != null)) LookAround(); if (page == "memory" && eaters != null && closing == null && Stale_(eatersAt, n, 30, false)) Weigh();
            if (page == "games" && searched && onDisk.Count == 0 && Stale_(searchedAt, n, 20, false)) Search(); if (page == "friends" && palWho != null && palWho.Count == 0) { palWho = null; shownPals = null; Pals_(); }
            if (page == "settings" && part == "links" && House.On && !houseBusy && Stale_(houseAt, n, 600, link.Stats.Game != null)) HouseLearn_(House.Now.Address, true); if (page == "settings" && part == "assist") ModelsAlone_();
        }
        List<Check> seen_; // the first look while it is still coming in, one part at a time
        void LookAround()
        {
            if (looking) return; looking = true; if (example) { looking = false; return; } List<string> paths = new List<string>(); foreach (GameInfo g in book.Games.Values) if (g != null && g.Path != null) paths.Add(g.Path); Checks();
            ThreadPool.QueueUserWorkItem(delegate { List<Check> l = null; try { l = Checkup.Run(paths, delegate(List<Check> some) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (!looking || checks != null) return; seen_ = some; if (page == "alerts") Alerts_(); if (page == "memory") Xray_(); })); }); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { looking = false; seen_ = null; checksAt = DateTime.Now; checksLost = l == null || l.Count == 0; checks = checksLost ? checks ?? new List<Check>() : l; Checks(); if (page == "now") Best(); else if (page == "alerts") { Compare_(); shownAlerts = null; Alerts_(); } else if (page == "advice") Advice_(); })); });
        }
        void Checks()
        {
            if (Fails_) { checks = new List<Check>(); checksLost = true; } if (Waits_) checks = null; /* a failure brings its own button; otherwise it is read again by itself, when the person comes back */ if (page != "memory" && !example) return; Xray_(); Tucks_(); if (memoryPart == "pc") MemoryTop();
        }
        void Tasks__() { if (example) return; try { using (System.Diagnostics.Process.Start("taskmgr.exe")) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu essa janela.")); } }
        void Weigh()
        {
            if (weighing || example) { Eaters(); return; } weighing = true; Eaters(); string g = last.Game; ThreadPool.QueueUserWorkItem(delegate { List<Eater> l = null; try { l = Checkup.Heavy(g); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { weighing = false; eatersAt = DateTime.Now; closing = null; eatersLost = l == null; eaters = l ?? new List<Eater>(); Eaters(); })); });
        }
        // ---- the drivers: read from Windows, compared with what Windows Update has. Installing is done there, by the person.
        List<Drive_> drives; bool consulting, readingDrives; string askNote, askedAt;
        /// Once a day, when the part of the drivers is open and Windows already said which ones are here.
        void DriversAlone_() { if (example || page != "memory" || memoryPart != "pc" || consulting || readingDrives || drives == null || drives.Count == 0) return; if (Alone_("windows-update", 24)) AskDrivers(); }
        void ReadDrivers()
        {
            if (readingDrives) return; drives = new List<Drive_>(); if (Fails_) { Drives(); return; } if (example) { drives.Add(Drivers.From("Display", "NVIDIA GeForce RTX 4060 Laptop GPU", "32.0.15.9649", "5-5-2026", "NVIDIA", @"pci\ven_10de")); drives.Add(Drivers.From("Display", "Intel(R) Iris(R) Xe Graphics", "32.0.101.7095", "11-24-2026", "Intel", @"pci\ven_8086")); drives.Add(Drivers.From("Net", "Realtek PCIe GbE Family Controller", "10.72.524.2024", "5-24-2024", "Realtek", @"pci\ven_10ec")); drives.Add(Drivers.From("MEDIA", "Realtek High Definition Audio", "6.0.9556.1", "8-1-2023", "Realtek", @"hdaudio\func_01")); Drivers.Match_(drives, new List<string[]> { new string[] { "Intel Corporation Driver Update (32.0.101.7082)", "Intel(R) Iris(R) Xe Graphics", "2025-12-01" }, new string[] { "Realtek Net Driver Update (10.77.110.2026)", "Realtek PCIe GbE Family Controller", "2026-01-10" } }); Drives(); return; } readingDrives = true; Drives(); ThreadPool.QueueUserWorkItem(delegate { List<Drive_> l = null; try { l = Drivers.Read(); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { readingDrives = false; drives = l ?? new List<Drive_>(); Unasked.Turn t = Unasked.Get(Folder, "windows-update"); if (drives.Count > 0 && Drivers.Back(drives, Unasked.Last(t, DateTime.Now))) askedAt = t.Had; Drives(); DriversAlone_(); })); });
        }
        void AskDrivers()
        {
            if (consulting || example || drives == null) return; consulting = true; askNote = null; Drives(); List<Drive_> l = drives; string at = Folder; ThreadPool.QueueUserWorkItem(delegate { string no; try { no = Drivers.Search(l); } catch (Exception) { no = Lang.T("A pergunta ao Windows Update falhou. Tente de novo daqui a pouco."); } if (no == null) Unasked.Got(at, "windows-update", Ai.Js().Serialize(Drivers.Offers), DateTime.Now); Window.Dispatcher.BeginInvoke(new Action(delegate { consulting = false; askNote = no; if (no == null) askedAt = Store.Stamp(DateTime.Now); Drives(); })); });
        }
        void Drives()
        {
            StackPanel to = Get<StackPanel>("DriveList"); Glide.Clear(to); DateTime had = Store.Time(askedAt); Get<Button>("DriversAsk").Visibility = If(!consulting && drives.Count > 0 && (askNote != null || had == DateTime.MinValue || (DateTime.Now - had).TotalHours >= 24)); if (Fails_) drives.Clear(); int newer = 0; foreach (Drive_ d in drives) if (d.Newer > 0) newer++; Maker_(); if (!example && !consulting && askNote == null) foreach (string f in Drivers.Firmware) { TextBlock t = Small(Lang.T("O fabricante mandou firmware pelo Windows Update: ") + f + "."); t.Margin = new Thickness(0, 12, 0, 0); to.Children.Add(t); } bool looked = drives.Exists(delegate(Drive_ d) { return d.Looked; }); if (drives.Count == 0 && !readingDrives) { to.Children.Add(Failed_(Lang.T("Não consegui ler os drivers"), Lang.T("O Windows não informou nenhum driver."), Retry_(ReadDrivers))); return; }
            TextBlock top = Small(consulting ? Lang.T("Perguntando ao Windows Update. Costuma levar meio minuto.") : askNote != null ? askNote : drives.Count == 0 ? Lang.T("Lendo os drivers.") : !looked ? Lang.T("Versão e data de cada driver instalado.") : newer == 0 ? Lang.T("O Windows Update não tem nada mais novo para estas peças. O site do fabricante pode ter.") : Lang.T("O Windows Update tem versão mais nova. Se nada está dando problema, não há pressa.")); if (looked && !consulting && askNote == null && !example) top.Text += Checked_(askedAt, DateTime.Now); top.Margin = new Thickness(0, 12, 0, 10); if (newer > 0) { DockPanel p = new DockPanel(); Button go = new Button(); go.Content = Lang.T("Abrir no Windows"); go.FontSize = 13; go.Padding = new Thickness(12, 4, 12, 5); go.VerticalAlignment = VerticalAlignment.Center; go.Click += delegate { Settings_("ms-settings:windowsupdate-optionalupdates"); }; DockPanel.SetDock(go, Dock.Right); p.Children.Add(go); p.Children.Add(top); to.Children.Add(p); } else to.Children.Add(top);
            foreach (Drive_ d in drives)
            {
                to.Children.Add(Rule()); Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 9); g.MinHeight = 26; foreach (double w in new double[] { 1.1, 2.4, 1.2, 1.9 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(w, GridUnitType.Star); g.ColumnDefinitions.Add(c); } string state = d.Newer > 0 ? Lang.T("Há a ") + d.Offer : d.Newer < 0 ? Lang.T("O seu é mais novo que o do Windows") : d.Date != null ? Up_(d.Date.Value.ToString("MMM yyyy", Lang.Culture)) : ""; string[] words = { Lang.T(d.Kind), d.Name, Drivers.Said(d), state };
                for (int i = 0; i < 4; i++) { TextBlock t; if (i == 1) { t = new TextBlock(); t.Text = words[i]; t.FontWeight = FontWeights.SemiBold; } else t = Small(words[i]); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = words[i]; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 0); if (i == 3 && d.Newer > 0) { t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); t.FontWeight = FontWeights.SemiBold; } Grid.SetColumn(t, i); g.Children.Add(t); } to.Children.Add(g);
            }
            Tucks_();
        }
        Tucked[] causes, parts_; bool askedOnce; static readonly string[] OfParts = { "checks", "drivers", "maker" };
        FrameworkElement Loose_(string name) { FrameworkElement e = Get<StackPanel>(name); ((Panel)e.Parent).Children.Remove(e); return e; }
        /// The diagnosis answers first. The proofs, the whole history and the lists of what is fine are folded, each with what it has to say in one line.
        void WireMemory_()
        {
            StackPanel to = Rack_(Get<StackPanel>("CauseFine"), Lang.T("Detalhes e histórico"), null); causes = new Tucked[] {
                Tuck_(to, "weighed", "\uE9D9", Lang.T("O que aparece nas quedas mais do que o acaso explica."), delegate { int n = 0; foreach (List<Weighed> l in book.Weighed.Values) foreach (Weighed w in l) if (w.Likely) n++; return n == 0 ? Lang.T("Nada se destaca") : Count(n, "suspeita", Lang.T("suspeitas")); }, Loose_("WeighedArea")),
                Tuck_(to, "periods", "\uE787", Lang.T("O ritmo das quedas antes e depois de cada mudança no computador."), delegate { return Count(book.Diagnosis.Periods.Count, Lang.T("período"), Lang.T("períodos")); }, Loose_("PeriodList")),
                Tuck_(to, "history", "\uE81C", Lang.T("Uma por uma, com o dia, a hora e o que o Windows registrou."), delegate { int ask = book.Failures.FindAll(delegate(Failure f) { return f.How == "ask"; }).Count; return ask > 0 ? Lang.T("Preciso da sua resposta") : book.Failures.Count == 0 ? (Fails_ || !example && (bookLost != null || !bookSeen) ? Lang.T("Sem leitura") : Waits_ ? Lang.T("Lendo") : book.Pulled > 0 ? Lang.T("Só disco tirado") : Lang.T("Nenhuma")) : Count(book.Failures.Count, Lang.T("queda"), Lang.T("quedas")); }, Loose_("FallsBody")),
                Tuck_(to, "lessons", "\uE9D5", Lang.T("O que mudou o FPS, a previsão do calor e o que falta medir em cada jogo."), delegate { return Gap_() != null ? Waits_ || !Fails_ && bookLost == null ? Lang.T("Lendo") : Lang.T("Sem leitura") : lessonsFound == 0 ? Lang.T("Ainda medindo") : Count(lessonsFound, Lang.T("conclusão"), Lang.T("conclusões")); }, Loose_("LearnAll")) };
            to = Rack_(Get<StackPanel>("PartsFine"), Lang.T("O resto do computador"), null); parts_ = new Tucked[] {
                Tuck_(to, "drivers", "\uE950", Lang.T("Versão e data de cada um, e se o Windows tem mais novo."), delegate { if (drives == null || drives.Count == 0) return readingDrives ? Lang.T("Lendo") : Lang.T("Sem leitura"); int n = drives.FindAll(delegate(Drive_ d) { return d.Newer > 0; }).Count; return n > 0 ? Count(n, Lang.T("mais novo"), Lang.T("mais novos")) : Count(drives.Count, Lang.T("instalado"), Lang.T("instalados")); }, Loose_("DrivesBody")),
                Tuck_(to, "maker", "\uE7F8", Lang.T("A página oficial do modelo, para comparar a BIOS e os drivers."), delegate { return paper == null ? null : (paper.Maker + " " + paper.Model).Trim(); }, Loose_("MakerArea")) };
        }
        void WirePlan()
        {
            WireMemory_();
            Get<Button>("DriversAsk").Click += delegate { AskDrivers(); };
            ListBox goal = Get<ListBox>("Goal"); goal.SelectionChanged += delegate { ListBoxItem i = goal.SelectedItem as ListBoxItem; if (loading || i == null || game == null) return; config.Remember(game, Of(game).Name); config.Game(game).Goal = (int)i.Tag; Changed(false); book.Report(Wish); Window.Dispatcher.BeginInvoke(new Action(Detail)); };
        }
    }
}
