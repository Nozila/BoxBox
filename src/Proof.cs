using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What the choices for the graphics card really changed, from matches that were played: the same game with them and without them, side by side.
    static class CardProof
    {
        public const string Mixed = "misto"; public const int Need = 3;
        public sealed class Line_ { public string Id, Name, Unit; public double Before, After; public int Verdict; /* 1 better, -1 worse, 0 nothing beyond what changes from one match to another */ }
        public sealed class Result { public string Sign; public int With, Without; public bool Capped; public int CapAt; public List<Line_> Lines = new List<Line_>(); public bool Ready { get { return With >= Need && Without >= Need; } } }

        /// Short name of what was in force. "" is the card as it came. Each part starts with a letter: u undervolt, k drawn curve, m memory, w watts, c clock, f fans, x choices for AMD or Intel, t temperature.
        public static string Sign(int offset, string curve, int memory, int watts, int clock, string fans, Dictionary<string, int> card, int warm = 0)
        {
            List<string> l = new List<string>(); if (!string.IsNullOrEmpty(curve)) l.Add("k" + Hash(curve)); else if (offset > 0) l.Add("u" + offset); if (memory > 0) l.Add("m" + memory); if (watts > 0 && watts < 100) l.Add("w" + watts); if (clock > 0) l.Add("c" + clock); if (!string.IsNullOrEmpty(fans)) l.Add("f" + Hash(fans)); string x = CardKeeper.Sign(card, ""); if (x != "") l.Add("x" + x); if (warm > 0) l.Add("t" + warm); return string.Join(" ", l.ToArray());
        }
        static string Hash(string s) { uint h = 2166136261; foreach (char c in s) h = unchecked((h ^ c) * 16777619); return h.ToString("x8", CultureInfo.InvariantCulture); }
        /// A match in which the choices changed halfway says nothing about any of them.
        public static string Mark(string was, string now) { return was == null || was == now ? now : Mixed; }
        /// The same, for the person.
        public static string Words(string sign)
        {
            List<string> l = new List<string>(); foreach (string p in (sign ?? "").Split(' ')) { if (p.Length < 2) continue; string v = p.Substring(1); switch (p[0]) { case 'u': l.Add("undervolt +" + v + " MHz"); break; case 'k': l.Add(Lang.T("curva desenhada")); break; case 'm': l.Add(Lang.T("memória +") + v + " MHz"); break; case 'w': l.Add(v + Lang.T("% dos watts")); break; case 'c': l.Add(Lang.T("até ") + v + " MHz"); break; case 't': l.Add(Lang.T("até ") + v + " °C"); break; case 'f': l.Add(Lang.T("ventoinhas com curva própria")); break; case 'x': foreach (string one in v.Split(',')) { string[] q = one.Split('='); int put; if (q.Length == 2 && int.TryParse(q[1], out put)) l.Add((CardLook.Has(q[0]) ? CardLook.Name(q[0]) : Ui.DialName(q[0]).ToLower(Lang.Culture)) + " " + CardLook.Say(q[0], put).ToLower(Lang.Culture)); } break; } } return string.Join(", ", l.ToArray());
        }

        static bool Counts(Session s, string game) { return s.Id == game && s.Seconds >= 600 && !s.Cut && s.CardSign != null && s.CardSign != Mixed; }
        /// The choices to look at in this game: the ones in force today if they were already played, otherwise the last ones that were. null: none was.
        public static string Latest(List<Session> all, string game, string today) { string last = null; DateTime when = DateTime.MinValue; foreach (Session s in all) { if (!Counts(s, game) || s.CardSign == "") continue; if (s.CardSign == today) return today; DateTime t = Store.Time(s.When); if (last == null || t > when) { last = s.CardSign; when = t; } } return last; }

        /// Only matches that can be compared: the same choices for the processor, and both sides free or both held at the same rate. null when there is no match with the choices.
        public static Result Compare(List<Session> all, string game, string sign)
        {
            if (string.IsNullOrEmpty(sign)) return null; Session model = null; foreach (Session s in all) if (Counts(s, game) && s.CardSign == sign && (model == null || Store.Time(s.When) > Store.Time(model.When))) model = s; if (model == null) return null; Result best = null; List<Session> a = null, b = null;
            foreach (bool held in new bool[] { false, true })
            {
                List<Session> with = new List<Session>(), without = new List<Session>(); int cap = 0; if (held) foreach (Session s in all) if (cap == 0 && Counts(s, game) && s.CardSign == sign && s.Lock >= .4) cap = s.LockedAt; if (held && cap == 0) continue;
                foreach (Session s in all) { if (!Counts(s, game) || (s.CpuSign ?? "") != (model.CpuSign ?? "") || s.Lock >= .4 != held || held && Math.Abs(s.LockedAt - cap) > 1) continue; if (s.CardSign == sign) with.Add(s); else if (s.CardSign == "") without.Add(s); }
                if (best != null && (best.Ready || Math.Min(with.Count, Need) + Math.Min(without.Count, Need) <= Math.Min(best.With, Need) + Math.Min(best.Without, Need))) continue; best = new Result { Sign = sign, With = with.Count, Without = without.Count, Capped = held, CapAt = cap }; a = without; b = with;
            }
            if (!best.Ready) return best;
            Add(best, "fps", Lang.T("FPS médio"), "", a, b, delegate(Session s) { return s.Fps; }, 1, .02, 0); Add(best, "low", Lang.T("1% mais lentos"), " FPS", a, b, delegate(Session s) { return s.Low; }, 1, .03, 0); Add(best, "temp", Lang.T("Temperatura da placa"), " °C", a, b, delegate(Session s) { return s.GpuTemp; }, -1, 0, 1.5);
            Add(best, "watts", Lang.T("Energia da placa"), " W", a, b, delegate(Session s) { return s.GpuWatts; }, -1, .03, 0); Add(best, "each", Lang.T("FPS por watt"), "", a, b, delegate(Session s) { return s.Fps > 0 && s.GpuWatts > 0 ? s.Fps / s.GpuWatts : 0; }, 1, .03, 0); Add(best, "clock", Lang.T("Clock da placa"), " MHz", a, b, delegate(Session s) { return s.GpuMhz; }, 0, .02, 0); return best;
        }
        /// way: 1 more is better, -1 less is better, 0 only a number. A reading that is missing in most matches leaves the line out.
        static void Add(Result r, string id, string name, string unit, List<Session> before, List<Session> after, Converter<Session, double> of, int way, double share, double least)
        {
            List<double> a = before.ConvertAll<double>(of), b = after.ConvertAll<double>(of); a.RemoveAll(delegate(double v) { return v <= 0; }); b.RemoveAll(delegate(double v) { return v <= 0; }); if (a.Count < Need || b.Count < Need) return; a.Sort(); b.Sort(); Line_ l = new Line_ { Id = id, Name = name, Unit = unit, Before = a[a.Count / 2], After = b[b.Count / 2] };
            double noise = Math.Max(Math.Max(Spread(a), Spread(b)), Math.Max(l.Before * share, least)); if (way != 0 && Math.Abs(l.After - l.Before) >= noise) l.Verdict = Math.Sign(l.After - l.Before) * way; r.Lines.Add(l);
        }
        static double Spread(List<double> l) { return (l[l.Count * 3 / 4] - l[l.Count / 4]) / 2; }

        /// The conclusion, only with what moved more than it moves by itself.
        public static string Title(Result r)
        {
            if (!r.Ready) return Lang.T("Ainda sem comparação neste jogo"); List<string> good = new List<string>(), bad = new List<string>(); foreach (Line_ l in r.Lines) { if (l.Verdict == 0 || l.Id == "each") continue; double d = Math.Abs(l.After - l.Before); bool up = l.After > l.Before; string s = l.Id == "fps" || l.Id == "low" ? (d / l.Before * 100).ToString("0", Lang.Culture) + (l.Id == "fps" ? up ? Lang.T("% mais FPS") : Lang.T("% menos FPS") : up ? Lang.T("% a mais nos quadros mais lentos") : Lang.T("% a menos nos quadros mais lentos")) : d.ToString("0", Lang.Culture) + l.Unit + (up ? Lang.T(" a mais") : Lang.T(" a menos")); (l.Verdict > 0 ? good : bad).Add(s); }
            if (good.Count + bad.Count == 0) return Lang.T("Nenhuma diferença clara com este ajuste"); string g = string.Join(", ", good.ToArray()), b = string.Join(", ", bad.ToArray()); return bad.Count == 0 ? Lang.T("Melhorou: ") + g : good.Count == 0 ? Lang.T("Piorou: ") + b : Lang.T("Melhorou: ") + g + Lang.T(". Em troca: ") + b;
        }
        public static string Text(Result r)
        {
            if (!r.Ready) { List<string> l = new List<string>(); if (r.With < Need) l.Add(More(Need - r.With) + Lang.T(" com o ajuste")); if (r.Without < Need) l.Add(More(Need - r.Without) + Lang.T(" no original")); return Lang.T("Faltam ", "items") + string.Join(Lang.T(" e "), l.ToArray()) + Lang.T(", de 10 minutos ou mais.") + (r.Without < Need ? " " + Lang.T("Para jogar no original, desligue o ajuste acima e ligue de novo depois.") : ""); }
            return Lang.T("Valor do meio de ") + r.Without + Lang.T(" partidas no original e ") + r.With + Lang.T(" com o ajuste.") + (r.Capped ? " " + Lang.T("O jogo ficou preso em ") + r.CapAt + Lang.T(" FPS dos dois lados, então o ganho aparece no calor e na energia.") : "") + " " + Lang.T("Se você mudou os gráficos do jogo entre elas, a comparação não vale.");
        }
        static string More(int n) { return n == 1 ? Lang.T("1 partida") : n + Lang.T(" partidas"); }
    }

    sealed partial class Ui
    {
        ComboBox proofGame; TextBlock proofTitle, proofText, proofWhat; Border proofDot; Grid proofGrid; string proofKey, proofPick, proofNow;
        /// What the general choices would be called in a match, for the ones in force to come first.
        string ProofToday(string g) { GameProfile p = config.Game(g); return noNvidia ? CardProof.Sign(0, "", 0, 0, 0, config.GpuFans, config.CardFor(g)) : CardProof.Sign(config.GpuTune ? Tuner.Probation(config.GpuOffset, config.GpuClean) : 0, config.GpuTune && config.CurveGood() ? config.GpuCurve : "", config.GpuMemory, p != null && p.Watts > 0 ? p.Watts : config.GpuWatts, p == null ? 0 : p.MaxClock, config.GpuFans, null, config.GpuWarm); }
        void WireProof()
        {
            StackPanel p = new StackPanel(); DockPanel top = new DockPanel(); proofGame = new ComboBox(); proofGame.Width = 230; AutomationProperties.SetName(proofGame, Lang.T("Jogo da comparação")); proofGame.SelectionChanged += delegate { ComboBoxItem i = proofGame.SelectedItem as ComboBoxItem; if (loading || i == null) return; proofPick = (string)i.Tag; proofKey = null; ProofSee(); }; DockPanel.SetDock(proofGame, Dock.Right); top.Children.Add(proofGame);
            p.Children.Add(top); DockPanel line = new DockPanel(); line.VerticalAlignment = VerticalAlignment.Center; line.Margin = new Thickness(0, 0, 20, 0); proofDot = new Border(); proofDot.Width = proofDot.Height = 9; proofDot.CornerRadius = new CornerRadius(4.5); proofDot.VerticalAlignment = VerticalAlignment.Top; proofDot.Margin = new Thickness(0, 6, 10, 0); line.Children.Add(proofDot); proofTitle = new TextBlock(); proofTitle.FontSize = 15; proofTitle.FontWeight = FontWeights.SemiBold; proofTitle.TextWrapping = TextWrapping.Wrap; line.Children.Add(proofTitle); top.Children.Add(line);
            proofWhat = Small(""); proofWhat.Margin = new Thickness(0, 5, 0, 0); p.Children.Add(proofWhat); proofGrid = new Grid(); proofGrid.Margin = new Thickness(0, 12, 0, 4); foreach (double w in new double[] { 1.7, 1, 1, 1 }) proofGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); p.Children.Add(proofGrid); proofText = Small(""); proofText.Margin = new Thickness(0, 6, 0, 0); p.Children.Add(proofText); Tuck_(FineRack, "proof", "\uE9D9", Lang.T("O que mudou em FPS, calor e energia, medido nas suas partidas."), delegate { return proofNow; }, p);
        }
        void ProofCell(int row, int col, string text, bool strong, string color) { TextBlock t; if (strong) { t = new TextBlock(); t.Text = Tied(text); t.FontWeight = FontWeights.SemiBold; } else t = Small(text); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 5, 14, 5); if (col > 0) t.TextAlignment = TextAlignment.Right; if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color); Grid.SetRow(t, row); Grid.SetColumn(t, col); proofGrid.Children.Add(t); }
        /// An invented game, only for the screen of example.
        static List<Session> ProofSample(string g) { List<Session> l = new List<Session>(); for (int i = 0; i < 8; i++) { bool on = i % 2 == 1; l.Add(new Session { Id = g, Name = "Lua Torta", Seconds = 1800, CardSign = on ? "u105" : "", Fps = 71 + i % 3 + (on ? 1 : 0), Low = 52 + i % 3, GpuTemp = on ? 78 : 83, GpuWatts = on ? 62 : 71, GpuMhz = on ? 1905 : 1860, When = "2026-12-0" + (i + 1) + " 20:00:00" }); } return l; }
        void ProofSee()
        {
            string sum = config.GpuTune + "|" + config.GpuOffset + "|" + config.GpuCurve + "|" + config.GpuMemory + "|" + config.GpuWatts + "|" + config.GpuWarm + "|" + config.GpuFans + "|" + CardKeeper.Sign(config.CardFor(proofPick), "") + "|" + book.Sessions.Count + "|" + book.Games.Count + "|" + noNvidia + "|" + proofPick; if (sum == proofKey) return; proofKey = sum; if (proofTitle == null) WireProof(); List<Session> all = example ? ProofSample("lua-torta") : book.Sessions;
            List<string> games = new List<string>(); foreach (Session s in all) if (s.Id != null && !string.IsNullOrEmpty(s.CardSign) && s.CardSign != CardProof.Mixed && !games.Contains(s.Id)) games.Add(s.Id); string at = proofPick != null && games.Contains(proofPick) ? proofPick : null; if (at == null) { int most = -1; foreach (string g in games) { CardProof.Result x = CardProof.Compare(all, g, CardProof.Latest(all, g, ProofToday(g))); int n = x == null ? 0 : Math.Min(x.With, CardProof.Need) + Math.Min(x.Without, CardProof.Need); if (n > most) { most = n; at = g; } } }
            bool was = loading; loading = true; try { proofGame.Items.Clear(); foreach (string g in games) { ComboBoxItem i = new ComboBoxItem { Content = example ? "Lua Torta" : Of(g).Name, Tag = g }; proofGame.Items.Add(i); if (g == at) proofGame.SelectedItem = i; } } finally { loading = was; } proofGame.Visibility = If(games.Count > 1); proofGrid.Children.Clear(); proofGrid.RowDefinitions.Clear(); CardProof.Result r = at == null ? null : CardProof.Compare(all, at, CardProof.Latest(all, at, ProofToday(at))); proofGrid.Visibility = If(r != null && r.Ready); proofWhat.Visibility = If(r != null);
            if (r == null) { proofNow = Lang.T("Sem partidas com ajuste"); proofDot.SetResourceReference(Border.BackgroundProperty, "Track"); proofTitle.Text = Lang.T("Nenhuma partida com ajuste da placa ainda"); proofText.Text = Tied(Lang.T("Jogue 3 partidas de 10 minutos com o ajuste e 3 no original, no mesmo jogo. Aqui aparece o que mudou em FPS, calor e energia, medido no seu computador.")); return; }
            int good = 0, bad = 0; foreach (CardProof.Line_ l in r.Lines) if (l.Verdict > 0) good++; else if (l.Verdict < 0) bad++; proofNow = !r.Ready ? Lang.T("Faltam partidas") : good > 0 && bad > 0 ? Lang.T("Ganhos e perdas") : good > 0 ? Lang.T("Melhor com o ajuste") : bad > 0 ? Lang.T("Pior com o ajuste") : Lang.T("Sem diferença clara"); proofDot.SetResourceReference(Border.BackgroundProperty, !r.Ready || good + bad == 0 ? "Track" : bad > 0 ? "Hot" : "Good"); proofTitle.Text = Tied(CardProof.Title(r)); proofText.Text = Tied(CardProof.Text(r)); proofWhat.Text = Tied((example ? "Lua Torta" : Of(at).Name) + ": " + CardProof.Words(r.Sign) + "."); if (!r.Ready) return;
            for (int i = 0; i <= r.Lines.Count; i++) proofGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); ProofCell(0, 1, Lang.T("Original"), false, null); ProofCell(0, 2, Lang.T("Com o ajuste"), false, null); ProofCell(0, 3, Lang.T("Diferença"), false, null);
            for (int i = 0; i < r.Lines.Count; i++) { CardProof.Line_ l = r.Lines[i]; string f = l.Id == "each" ? "0.00" : "0"; double d = l.After - l.Before; ProofCell(i + 1, 0, l.Name, false, null); ProofCell(i + 1, 1, Num(l.Before, f) + l.Unit, false, null); ProofCell(i + 1, 2, Num(l.After, f) + l.Unit, true, null); ProofCell(i + 1, 3, l.Verdict == 0 && l.Id != "clock" ? Lang.T("Igual") : Num(Math.Abs(d), f) == Num(0, f) ? Lang.T("Igual") : (d > 0 ? "+" : "−") + Num(Math.Abs(d), f) + l.Unit, l.Verdict != 0, l.Verdict > 0 ? "Good" : l.Verdict < 0 ? "Hot" : null); }
        }
    }
}
