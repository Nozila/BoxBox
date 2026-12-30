using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// The page of now with no game open. It answers how the last match went against the usual ones, and the games of this computer open from it with one click.
    sealed partial class Ui
    {
        string jumpKey, jumping; DateTime jumpAt; // jumping: the game that was asked to open and has not appeared yet
        /// How that game runs on this computer, without the match being told. 0 when there are fewer than two others to compare with.
        internal static double Usual_(List<Session> all, Session q) { double sum = 0; int n = 0; foreach (Session x in all) if (x != q && x.Id == q.Id && x.Part == q.Part && Mind.Fair(x)) { sum += x.Fps; n++; } return n < 2 ? 0 : sum / n; }
        /// The title and the text of the page while nothing is played. Everything in it was measured. null: the page says what it always said.
        string[] Rest_(Stats s, Session q)
        {
            if (s.Game != null || s.Tuning || s.Problem != null) return null; if (q == null) return Gap_() != null ? null : new string[] { s.Headline(), Lang.T("Depois da primeira partida, aqui fica o FPS que ela fez, o calor e quem segurou o jogo.") };
            string t = string.Format(Lang.T("Terminou {0}, depois de {1}."), Clock.When(Store.Time(q.When).AddSeconds(q.Seconds), Moment_), Long(q.Seconds)); double usual = Mind.Fair(q) ? Usual_(book.Sessions, q) : 0; if (usual > 0) t += " " + (Math.Abs(q.Fps / usual - 1) < .05 ? Lang.T("É o seu normal neste jogo.") : string.Format(Lang.T("O seu normal neste jogo é {0} FPS."), Num(usual, "0"))); return new string[] { q.Title(), t };
        }
        /// The last ones played first, then the ones that are here and were never opened. Only what opens now.
        List<string> Ready_(int most)
        {
            List<string> l = new List<string>(); foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && !string.IsNullOrEmpty(g.Value.Last) && Allowed_(g.Value)) l.Add(g.Key); l.Sort(delegate(string a, string b) { return string.CompareOrdinal(book.Games[b].Last, book.Games[a].Last); });
            List<string> never = new List<string>(); foreach (KeyValuePair<string, Installed.Entry> e in onDisk) if (!l.Contains(e.Key) && Allowed_(e.Value.Game)) never.Add(e.Key); never.Sort(delegate(string a, string b) { int t = Of(b).Minutes.CompareTo(Of(a).Minutes); return t != 0 ? t : string.Compare(Of(a).Name, Of(b).Name, StringComparison.CurrentCultureIgnoreCase); }); l.AddRange(never);
            List<string> r = new List<string>(); foreach (string k in l) { if (r.Count == most) break; if (Starter(k, Of(k)) != null) r.Add(k); } return r;
        }
        bool Allowed_(GameInfo g) { return g != null && (g.Path == null || !config.Refused.Contains(System.IO.Path.GetFileName(g.Path))); }
        /// q: the last match, whose game opens from the title. The others stand in their own line, and without a match the first of them takes the button.
        void Jump_(Stats s, Session q)
        {
            Border box = Get<Border>("JumpBox"); StackPanel head = Get<StackPanel>("HeadGo"); bool show = s.Game == null && !s.Tuning && config.Has("games"); if (!show) { if (box.Visibility == Visibility.Visible) box.Visibility = Visibility.Collapsed; jumpKey = jumping = null; string open = s.Game == null || !config.Has("games") ? null : s.Key; if (open != null && head.Children.Count == 1 && head.Tag as string == open) return; head.Children.Clear(); head.Tag = open; if (open != null) head.Children.Add(More_(open)); return; }
            if (jumping != null && (DateTime.Now - jumpAt).TotalSeconds > 25) jumping = null; double wide = Get<Grid>("Root").ActualWidth; if (wide < 1) wide = Window.Width; int most = wide < 860 ? 2 : wide < 1120 ? 3 : 4; if (!searched && !example && book.Games.Count == 0 && (bookSeen || bookLost != null)) Search();
            if (example && staged_ == "lista" && book.Games.Count == 0 && onDisk.Count == 0) foreach (string n in new string[] { "Lua Torta", "Mar de Vidro", "Trem das Onze Luas" }) onDisk[Library.Slug(n)] = new Installed.Entry { Game = new GameInfo { Name = n, Source = "Steam", Path = @"D:\x\" + n + ".exe" }, Open = "x" };
            string first = q == null ? null : q.Id, key = bookStamp + "|" + onDisk.Count + "|" + searching + searchLost + "|" + most + "|" + jumping + "|" + config.Refused.Count + "|" + first + "|" + Moment_.ToString("ddHHmm"); if (key == jumpKey) return; jumpKey = key; List<string> l = Ready_(most + 1); if (first != null) l.Remove(first); if (l.Count > most) l.RemoveRange(most, l.Count - most);
            Again_(head, delegate { head.Tag = null; head.Children.Clear(); if (first != null) head.Children.Add(More_(first)); if (first != null && Starter(first, Of(first)) != null) head.Children.Add(Playing_(first, Of(first))); }); box.Visibility = If(l.Count > 0 || q == null && Gap_() == null); box.Padding = l.Count == 0 ? new Thickness(22, 18, 22, 18) : new Thickness(10, 8, 10, 8); Again_(box, delegate { box.Child = l.Count == 0 ? NoGame_() : Games_(l, q == null); });
        }
        /// To the page of the game, with everything that was concluded about it.
        Button More_(string key) { Button b = Act(Lang.T("Detalhes"), delegate { if (!example) Do("game", key); }); b.Tag = "more-" + key; b.FontSize = 14; b.Padding = new Thickness(20, 10, 20, 11); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(0, 0, 10, 0); AutomationProperties.SetName(b, Lang.T("Detalhes") + ": " + (Of(key).Name ?? key)); return b; }
        Button Playing_(string key, GameInfo g)
        {
            bool opens = jumping == key; Button go = Strong_(opens ? Lang.T("Abrindo…") : Lang.T("Jogar"), delegate { Jumped_(key); }); go.IsEnabled = !opens; go.Tag = "jump-first"; go.FontSize = 15; go.Padding = new Thickness(26, 10, 26, 11); go.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(go, Lang.T("Jogar ", "do") + (g.Name ?? key)); return go;
        }
        FrameworkElement NoGame_()
        {
            bool reads = searching || !searched && !example && bookLost == null || Waits_, bad = searchLost && !searching; DockPanel d = new DockPanel(); StackPanel two = new StackPanel(); two.Orientation = Orientation.Horizontal; two.VerticalAlignment = VerticalAlignment.Center; two.Margin = new Thickness(20, 0, 0, 0);
            if (!reads) { Button hand = Act(Lang.T("Adicionar jogo"), delegate { Page("games"); ByHand(); }), again = Act(Lang.T("Procurar de novo"), Search); again.Margin = new Thickness(0, 0, 8, 0); again.Visibility = If(bad); two.Children.Add(again); two.Children.Add(hand); } DockPanel.SetDock(two, Dock.Right); d.Children.Add(two);
            TextBlock g = Symbol(bad ? "\uE783" : reads ? "\uE895" : "\uE7FC", bad ? "Hot" : "SoftText"); g.FontSize = 26; g.Width = 48; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0); d.Children.Add(g); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Label_(bad ? Lang.T("A procura pelos jogos parou no meio") : reads ? Lang.T("Procurando os seus jogos") : Lang.T("Nenhum jogo encontrado neste computador"), 16));
            TextBlock t = Small(bad ? Lang.T("Abra o jogo do seu jeito: ele entra aqui sozinho.") : reads ? Lang.T("Nas lojas e nos discos deste computador.") : Lang.T("Abra um jogo do seu jeito e ele entra aqui sozinho, mesmo sem loja.")); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); d.Children.Add(s); return d;
        }
        /// One line, each game a button. lead: the first one is bigger, with the button in yellow, because nothing above it opens a game.
        FrameworkElement Games_(List<string> l, bool lead)
        {
            Grid all = new Grid(); for (int i = 0; i < l.Count; i++) all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 && lead ? l.Count == 1 ? 1 : 1.9 : 1, GridUnitType.Star) }); if (lead)
            {
                string first = l[0]; GameInfo f = Of(first); DockPanel d = new DockPanel(); d.Margin = new Thickness(12, 8, 14, 8); FrameworkElement pic = Badge(first, f, 62); pic.Margin = new Thickness(0, 0, 16, 0); d.Children.Add(pic); Button go = Playing_(first, f); go.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go);
                StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Large_(f.Name ?? first, 23); n.ToolTip = f.Name; s.Children.Add(n); TextBlock a = Brief_(Since_(f)); a.Margin = new Thickness(0, 2, 0, 0); a.ToolTip = a.Text; s.Children.Add(a); d.Children.Add(s); all.Children.Add(d);
            }
            for (int i = lead ? 1 : 0; i < l.Count; i++)
            {
                string k = l[i]; GameInfo g = Of(k); Session q = book.Sessions.Find(delegate(Session x) { return x.Id == k && x.Fps > 0; }); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Tag = "jump-" + k; b.Padding = new Thickness(12, 9, 14, 10); b.IsEnabled = jumping != k; b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = Lang.T("Jogar ", "do") + (g.Name ?? k); AutomationProperties.SetName(b, Lang.T("Jogar ", "do") + (g.Name ?? k)); DockPanel p = new DockPanel(); FrameworkElement cube = Badge(k, g, 42); cube.Margin = new Thickness(0, 0, 13, 0); p.Children.Add(cube);
                TextBlock play = Symbol("\uE768", "SoftText"); play.FontSize = 13; play.Width = double.NaN; play.Margin = new Thickness(1, 0, 0, 0); play.HorizontalAlignment = HorizontalAlignment.Center; play.VerticalAlignment = VerticalAlignment.Center; Border round = new Border(); round.Width = round.Height = 34; round.CornerRadius = new CornerRadius(17); round.Margin = new Thickness(8, 0, 0, 0); round.VerticalAlignment = VerticalAlignment.Center; round.SetResourceReference(Border.BackgroundProperty, "Fill"); round.Child = play; DockPanel.SetDock(round, Dock.Right); p.Children.Add(round); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(Label_(g.Name ?? k, 14.5)); w.Children.Add(Brief_(jumping == k ? Lang.T("Abrindo…") : q != null ? Num(q.Fps, "0") + Lang.T(" FPS na última") : g.Minutes > 0 ? string.Format(Lang.T("{0} jogados"), Long(g.Minutes * 60)) : Lang.T("Ainda não medido"))); p.Children.Add(w); b.Content = p; b.Click += delegate { Jumped_(k); }; Grid.SetColumn(b, i); all.Children.Add(b);
            }
            return all;
        }
        string Since_(GameInfo g) { DateTime t = Store.Time(g.Last ?? ""); string much = g.Minutes > 0 ? string.Format(Lang.T("{0} jogados"), Long(g.Minutes * 60)) : ""; return t == DateTime.MinValue ? much == "" ? Lang.T("Instalado, ainda sem partidas") : much : Talk.Upper(Clock.When(t, Moment_)) + (much == "" ? "" : ", " + much); }
        void Jumped_(string key)
        {
            if (example) return; jumping = key; jumpAt = DateTime.Now; if (!Start(key)) { jumping = null; Fail_(Lang.T("O Windows não conseguiu abrir este jogo. Abra pela loja dele.")); } jumpKey = null; if (page == "now") ShowStats(last);
        }

        // ---- the page itself
        string verdict; Dictionary<string, FrameworkElement> chip = new Dictionary<string, FrameworkElement>(); string chipMode;
        void Now(Stats s, bool playing)
        {
            Session q = book.Sessions.Find(delegate(Session x) { return x.Fps > 0; }); string[] rest = Rest_(s, q); Jump_(s, q); if (told < 0 || (DateTime.Now - toldAt).TotalSeconds > 16) { told = -1; bool named = playing && !s.Tuning; Say("Headline", rest != null ? rest[0] : named ? s.Name ?? s.Headline() : s.Headline()); Say("Detail", rest != null ? rest[1] : named ? (Played_(s) + " " + s.Problem).Trim() : s.Problem == null ? s.Detail() : (s.Detail() + " " + s.Problem).Trim()); }
            string need = Owed_(s); Get<Border>("UnlockBox").Visibility = If(need != "" || unlocking); if (need != "" || unlocking) { if (need == "") need = "last"; Say("UnlockTitle", need == "first" ? Lang.T("Libere os controles do computador") : need == "last" ? Lang.T("Falta um último Liberar") : Lang.T("Atualize a parte com permissão")); if (!unlocking) Say("UnlockText", OwedText_(need)); }
            bool live = playing && s.Usual.Length > 1; List<Moment> m = null; if (!playing && q != null) book.Moments.TryGetValue(q.Id, out m); bool past = !playing && q != null, games = config.Has("games"), gap = !playing && Gap_() != null && games; Get<Grid>("PlayRow").Visibility = If(games && !gap && (playing || past)); Gapped_(gap); foreach (string n in new string[] { "NoticedHead", "NoticedBox" }) Get<FrameworkElement>(n).Visibility = If(games && !gap && known_);
            double fps = live ? s.Fps : past ? q.Fps : 0, low = live ? s.Low : past ? q.Low : 0; Say("FpsBig", fps > 0 ? fps.ToString("0") : "–"); Get<TextBlock>("FpsWord").Visibility = If(fps > 0); Say("FpsLow", low > 0 ? Lang.T("1% mais lentos: ") + low.ToString("0") : fps > 0 && past ? Lang.T("Média da partida") : ""); if (Get<Grid>("PlayRow").Visibility == Visibility.Visible) { Holder(s, playing, live, q); Frames_(s, playing, live, q, m); }
            InForce(s); Chips_(s, playing); foreach (string n in new string[] { "ToMachine_", "InForceBox" }) Get<FrameworkElement>(n).Visibility = If(playing && config.Has("pc")); /* at rest nothing holds or is held, and the line above already has the mode */
        }
        string Played_(Stats s) { string t = s.Played < 60 ? Lang.T("Acabou de abrir") : string.Format(Lang.T("Jogando há {0}"), Long(s.Played)); return t + (s.Stutters > 0 ? Lang.T(", com ") + Count((int)s.Stutters, "engasgo", "engasgos") : "") + "."; }
        /// The history that did not open, or is still being read, takes the place of the whole piece: it is said once, and not in each card.
        void Gapped_(bool gap)
        {
            StackPanel to = Get<StackPanel>("PlayGap"); string is_ = !gap ? "" : Fails_ || bookLost != null ? "bad" + bookLost : "read"; to.Visibility = If(gap); if (is_ == to.Tag as string) return; to.Tag = is_; to.Children.Clear(); if (!gap) return; if (is_ == "read") { to.Children.Add(State_("\uE895", Lang.T("Lendo o histórico"), Lang.T("Leva alguns segundos."))); return; }
            to.Children.Add(State_("\uE783", Lang.T("Não consegui ler as partidas"), (bookLost ?? Lang.T("Outro programa está usando o arquivo ") + "partidas.json.") + Lang.T(" Nada foi apagado, e eu tento de novo sozinho."), Strong_(Lang.T("Tentar de novo"), delegate { if (example) return; bookStamp = -1; Read(); })));
        }
        /// Each frame of now, or of the last match.
        void Frames_(Stats s, bool playing, bool live, Session q, List<Moment> m)
        {
            Trace trace = Get<Trace>("FrameTrace"); if (live)
            {
                double u = s.Usual[s.Usual.Length - 1] / 10.0, w = 0; foreach (int p in s.Peaks) w = Math.Max(w, p / 10.0); Say("TraceTitle", Lang.T("Tempo de cada quadro")); Say("TraceText", Lang.T("Agora ") + Num(u, "0.0") + Lang.T(" ms, pior dos últimos minutos ") + Num(w, "0") + " ms"); trace.Set(s.Usual, s.Peaks); shownNow = null; return;
            }
            if (playing) { Say("TraceTitle", s.Dark ? Lang.T("Sem contagem de quadros") : Lang.T("Esperando os primeiros quadros")); Say("TraceText", s.Dark ? "" : Lang.T("O tempo de cada quadro aparece aqui.")); trace.Set(null, null); shownNow = null; return; }
            string key = q.Id + q.When + (m == null ? 0 : m.Count); if (key == shownNow) return; shownNow = key; Say("TraceTitle", Lang.T("Tempo de cada quadro")); if (m == null || m.Count <= 12) { Say("TraceText", Lang.T("Esta partida não guardou os quadros.")); trace.Set(null, null); return; }
            Say("TraceText", q.Stutters >= .1 ? Num(q.Stutters, "0.0") + Lang.T(" engasgos por minuto") : Lang.T("Sem engasgos")); List<int> usual = new List<int>(), worst = new List<int>(); int from = Math.Max(0, m.Count - 720), each = Math.Max(1, (m.Count - from) / 180); for (int i = from; i + each <= m.Count; i += each) { double f = 0, top = 0; int n = 0; for (int j = i; j < i + each; j++) if (m[j].Fps > 0) { f += m[j].Fps; n++; top = Math.Max(top, m[j].Worst); } if (n == 0) continue; usual.Add((int)(10000 * n / f)); worst.Add((int)Math.Max(10 * top, usual[usual.Count - 1])); } trace.Set(usual.ToArray(), worst.ToArray());
        }
        /// Who is holding the game. Live, the bands are how busy each side is; after a match, how much of the time each one was the limit.
        void Holder(Stats s, bool playing, bool live, Session q)
        {
            WarnLook(s, live); Duo duo = Get<Duo>("PlayDuo"); Action<string, string, string, string> under = delegate(string a, string b, string c, string d) { Say("LeftShare", a); Say("LeftName", b); Say("RightShare", c); Say("RightName", d); AutomationProperties.SetName(duo, b + ": " + a + ". " + d + ": " + c + "."); };
            if (playing)
            {
                string say = !live ? s.Dark ? Lang.T("Este jogo não deixa contar os quadros") : Lang.T("Medindo") : string.IsNullOrEmpty(s.Say) ? Lang.T("Nada segurando o jogo") : s.Say; Say("VerdictTitle", say); Say("VerdictText", !live ? s.Dark ? s.NoFrames(Setup.Fresh) : Lang.T("A primeira resposta sai em alguns segundos.") : string.IsNullOrEmpty(s.Say) ? Lang.T("Processador e placa têm folga agora.") : s.SayMore ?? ""); if (say != verdict) { verdict = say; Glide.Swap(Get<TextBlock>("VerdictTitle"), 0); Glide.Swap(Get<TextBlock>("VerdictText"), 40); }
                duo.Set(s.Core / 100, s.GpuUse / 100, "Cpu", "Gpu", 0); under(s.Core < 0 ? "–" : Num(s.Core, "0") + "%", Lang.T("Núcleo mais cheio"), s.GpuUse < 0 ? "–" : Num(s.GpuUse, "0") + "%", Lang.T("Placa de vídeo")); return;
            }
            Report r; verdict = null; if (!book.Reports.TryGetValue(q.Id, out r) || r.Minutes < 1) { duo.Set(-1, -1, "Cpu", "Gpu", 0); under("–", Lang.T("Processador"), "–", Lang.T("Placa de vídeo")); Say("VerdictTitle", Lang.T("Ainda não sei quem segurou")); Say("VerdictText", Lang.T("Preciso de pelo menos um minuto de jogo medido.")); return; }
            List<string> first = new List<string>(); foreach (Lever l in r.Levers) if (first.Count < 2) first.Add(char.ToLower(l.Name[0]) + l.Name.Substring(1)); string tip = r.Main == "lock" ? Lang.T("Solte o limite para ver do que o computador é capaz.") : first.Count > 0 ? Lang.T("Comece por ") + string.Join(Lang.T(" e "), first.ToArray()) + "." : r.Main == "cpu" ? Lang.T("Distância e quantidade de personagens pesam nele. Resolução, quase nada.") : r.Main == "gpu" ? Lang.T("Resolução, sombras e efeitos pesam nela.") : Lang.T("Processador e placa se revezaram.");
            double[] p = Parts(r); duo.Set(p[1], p[2], "Cpu", "Gpu", 0); under(Percent(p[1]), Lang.T("Limite do processador"), Percent(p[2]), Lang.T("Limite da placa")); Say("VerdictTitle", r.Headline); Say("VerdictText", tip + (p[0] > .004 && r.Main != "lock" ? " " + string.Format(Lang.T("O limite de {0} FPS segurou {1} do tempo."), r.Cap, Percent(p[0])) : ""));
        }

        // ---- the two chips
        TextBlock Seen_(string key, double size, bool strong) { TextBlock t = new TextBlock(); t.FontSize = size; if (strong) t.FontWeight = FontWeights.SemiBold; else t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); t.TextTrimming = TextTrimming.CharacterEllipsis; System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); chip[key] = t; return t; }
        void Tell_(string key, string text) { Tell_(key, text, null); }
        void Tell_(string key, string text, string tint) { FrameworkElement e; if (!chip.TryGetValue(key, out e)) return; TextBlock t = (TextBlock)e; text = Tied(text); if (t.Text != text) { t.Text = text; t.ToolTip = text; } if (tint != null) t.SetResourceReference(TextBlock.ForegroundProperty, tint); }
        void Chips_(Stats s, bool playing)
        {
            Grid to = Get<Grid>("ChipRow"); double wide = Get<Grid>("Root").ActualWidth; if (wide < 1) wide = Window.Width; string mode = playing ? "play" : wide < 1100 ? "rest3" : "rest6"; if (mode != chipMode) { chipMode = mode; chip.Clear(); to.Children.Clear(); to.ColumnDefinitions.Clear(); if (playing) Facing_(to); else Resting_(to, wide < 1100 ? 3 : 6); }
            double used = s.TotalGb - s.FreeGb, full = s.VideoTotal > 0 ? s.VideoUsed / s.VideoTotal : 0; string cpu = s.CpuTemp < 0 ? "–" : Num(s.CpuTemp, "0") + "°", gpu = s.GpuTemp <= 0 ? "–" : Num(s.GpuTemp, "0") + "°", clock0 = s.CpuMhz > 0 ? Num(s.CpuMhz / 1000, "0.00") + " GHz" : "–", clock1 = s.GpuMhz > 0 ? Num(s.GpuMhz / 1000, "0.00") + " GHz" : "–", watts0 = s.CpuWatts > 0 ? Num(s.CpuWatts, "0") + " W" : "–", watts1 = s.GpuWatts > 0 ? Num(s.GpuWatts, "0") + " W" : "–"; Tell_("cpu", cpu, s.CpuHot ? "Hot" : "Text"); Tell_("gpu", gpu, s.Near || s.GpuHot && s.Cap == 0 ? "Hot" : "Text");
            string mode_ = s.Mode < 0 ? null : new string[] { Lang.T("Silencioso"), Lang.T("Economia"), Lang.T("Desempenho"), Lang.T("Entretenimento") }[s.Mode], plug = s.Unplugged ? Lang.T("Na bateria") : Lang.T("Na tomada"); if (!playing)
            {
                Tell_("cpuText", cpu == "–" && watts0 == "–" ? Lang.T("Sem leitura") : clock0 + (watts0 == "–" ? "" : ", " + watts0)); Tell_("gpuText", gpu == "–" ? Lang.T("Sem leitura") : watts1 == "–" ? clock1 : watts1); Tell_("fan", s.FanCpu < 0 ? "–" : s.FanCpu == 0 ? Lang.T("Paradas") : Num(s.FanCpu, "#,0") + " rpm"); Tell_("fanText", s.FanCpu < 0 ? Lang.T("Sem leitura") : s.FanGpu > 0 ? Lang.T("Placa: ") + Num(s.FanGpu, "#,0") + " rpm" : s.FanCpu == 0 ? Lang.T("Silêncio") : Lang.T("Placa: parada"));
                Tell_("ram", s.FreeGb < 0 ? "–" : Num(s.FreeGb, "0.0") + " GB"); Tell_("ramText", s.FreeGb < 0 ? Lang.T("Sem leitura") : string.Format(Lang.T("Livres de {0} GB"), Num(s.TotalGb, "0.0"))); Tell_("video", full <= 0 ? "–" : Num(s.VideoTotal - s.VideoUsed, "0.0") + " GB"); Tell_("videoText", full <= 0 ? Lang.T("Sem leitura") : string.Format(Lang.T("Livres de {0} GB"), Num(s.VideoTotal, "0"))); Tell_("plug", mode_ ?? plug); Tell_("plugText", mode_ == null ? "" : plug + (!s.Unplugged && s.Charge > 0 ? Lang.T(", até ") + s.Charge + "%" : ""), s.Unplugged ? "Hot" : "SoftText"); return;
            }
            Func<int, int[]> old = delegate(int i) { return s.Past != null && s.Past.Length > i ? s.Past[i] : null; }; ((Spark)chip["cpuPast"]).Set(old(4), s.CpuHot ? "Hot" : "Cpu"); ((Spark)chip["gpuPast"]).Set(old(5), s.Near ? "Hot" : "Gpu"); Tell_("cpuName", cpuName); Tell_("gpuName", gpuName);
            Tell_("cpuState", s.CpuTemp < 0 ? Lang.T("Temperatura não informada") : s.ClockLimit > 0 ? Lang.T("Termostato segurando em ") + Num(s.Ceiling, "0") + " °C" : s.CpuHot ? Lang.T("No teto de ") + Num(s.Ceiling, "0") + " °C" : Lang.T("Livre, abaixo de ") + Num(s.Ceiling, "0") + " °C", s.CpuHot ? "Hot" : "SoftText");
            Tell_("gpuState", s.GpuTemp < 0 ? Lang.T("Temperatura não informada") : s.Near ? Lang.T("Perto do limite de desligar") : s.Held > 0 ? Lang.T("Presa em até ") + s.Held + " MHz" + (s.Careful ? Lang.T(", enquanto a IA trabalha") : s.Steady ? Lang.T(", modo estabilidade") : Lang.T(", como você escolheu")) : s.Cap > 0 ? Lang.T("Até ") + s.Cap + Lang.T(" MHz, pela CPU") : s.GpuHot ? Lang.T("Reduzida por calor") : s.GpuPower ? Lang.T("No limite de potência") : s.GpuSpare ? Lang.T("Sobrando, clock reduzido") : Lang.T("Livre"), s.Near || s.GpuHot && s.Cap == 0 ? "Hot" : "SoftText");
            Tell_("use0", s.CpuUse < 0 ? "–" : Num(s.CpuUse, "0") + "%"); Tell_("use1", s.GpuUse < 0 ? "–" : Num(s.GpuUse, "0") + "%"); ((Meter)chip["use0Bar"]).Set(Math.Max(0, s.CpuUse) / 100, "Cpu"); ((Meter)chip["use1Bar"]).Set(Math.Max(0, s.GpuUse) / 100, "Gpu"); double all = Math.Max(0, s.CpuWatts) + Math.Max(0, s.GpuWatts); Tell_("watts0", watts0); Tell_("watts1", watts1); ((Meter)chip["watts0Bar"]).Set(all > 0 ? Math.Max(0, s.CpuWatts) / all : 0, "Cpu"); ((Meter)chip["watts1Bar"]).Set(all > 0 ? Math.Max(0, s.GpuWatts) / all : 0, "Gpu");
            Tell_("clock0", clock0); Tell_("clock1", clock1); Tell_("fan0", s.FanCpu < 0 ? "" : s.FanCpu == 0 ? Lang.T("Ventoinha parada") : string.Format(Lang.T("Ventoinha a {0}"), Num(s.FanCpu, "#,0"))); Tell_("fan1", s.FanGpu < 0 ? "" : s.FanGpu == 0 ? Lang.T("Ventoinha parada") : string.Format(Lang.T("Ventoinha a {0}"), Num(s.FanGpu, "#,0")));
            Tell_("plug", plug + (!s.Unplugged && s.Charge > 0 ? Lang.T(", até ") + s.Charge + "%" : ""), s.Unplugged ? "Hot" : "SoftText"); Tell_("ram", s.FreeGb < 0 ? "–" : Num(used, "0.0") + Lang.T(" de ") + Num(s.TotalGb, "0.0") + " GB"); ((Meter)chip["ramBar"]).Set(s.TotalGb > 0 ? used / s.TotalGb : 0, s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory ? "Hot" : "Accent"); Tell_("ramText", s.FreeGb < 0 ? Lang.T("Sem leitura") : s.Heavy.Count > 0 ? Lang.T("Fora o jogo: ") + string.Join(", ", s.Heavy.ToArray()) : Num(s.FreeGb, "0.0") + Lang.T(" GB livres"));
            double force = Facts.Load(s.GpuUse, s.GpuMhz, book.Facts.Best); Tell_("video", full > 0 ? Num(s.VideoUsed, "0.0") + Lang.T(" de ") + Num(s.VideoTotal, "0.0") + " GB" : "–"); ((Meter)chip["videoBar"]).Set(full, full >= .95 ? "Hot" : "Gpu"); Tell_("videoText", full <= 0 ? Lang.T("Este driver não informa") : full >= .95 ? Lang.T("Quase cheia") : Num(s.VideoTotal - s.VideoUsed, "0.0") + Lang.T(" GB livres")); if (force >= 0) chip["use1"].ToolTip = Tied(Lang.T("Usando ") + Percent(force) + Lang.T(" da força que ela já mostrou aqui")); int busy = 0; foreach (int v in s.Cores ?? new int[0]) if (v >= 95) busy++; Tell_("core", s.Cores == null || s.Cores.Length == 0 ? "–" : busy == 0 ? Lang.T("Nenhum cheio") : string.Format(busy == 1 ? Lang.T("1 cheio de {0}") : Lang.T("{1} cheios de {0}"), s.Cores.Length, busy)); ((Cores)chip["cores"]).Set(s.Cores);
        }
        /// Processor on the left, graphics card on the right, like the bands above, and what is compared in the middle: each number is beside the one it is measured against.
        void Facing_(Grid to)
        {
            StackPanel all = new StackPanel(); Action<string, FrameworkElement, FrameworkElement, double> line = delegate(string name, FrameworkElement west, FrameworkElement east, double above)
            {
                Grid g = new Grid(); g.Margin = new Thickness(0, above, 0, 0); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) }); g.ColumnDefinitions.Add(new ColumnDefinition()); if (name != "") { TextBlock t = Small(name); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 1); g.Children.Add(t); } g.Children.Add(west); Grid.SetColumn(east, 2); g.Children.Add(east); all.Children.Add(g);
            };
            Func<string, string, string, bool, FrameworkElement> head = delegate(string name, string ink, string model, bool west) { DockPanel d = new DockPanel(); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 9; dot.Margin = west ? new Thickness(0, 2, 9, 0) : new Thickness(9, 2, 0, 0); dot.SetResourceReference(Shape.FillProperty, ink); DockPanel.SetDock(dot, west ? Dock.Left : Dock.Right); d.Children.Add(dot); TextBlock t = new TextBlock(); t.Text = name; t.Style = (Style)Window.Resources["CardHead"]; DockPanel.SetDock(t, west ? Dock.Left : Dock.Right); d.Children.Add(t); TextBlock m = Seen_(model, 13, false); m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(12, 2, 12, 0); m.TextAlignment = west ? TextAlignment.Left : TextAlignment.Right; d.Children.Add(m); return d; };
            Func<string, double, FrameworkElement, bool, FrameworkElement> side = delegate(string key, double size, FrameworkElement rest_, bool west) { DockPanel d = new DockPanel(); TextBlock t = Seen_(key, size, size < 30); if (size > 30) { t.Style = (Style)Window.Resources["Number"]; t.FontSize = size; t.LineHeight = size + 2; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); } t.MinWidth = size > 30 ? 84 : 66; t.TextAlignment = west ? TextAlignment.Right : TextAlignment.Left; t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, west ? Dock.Right : Dock.Left); d.Children.Add(t); rest_.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(rest_); return d; };
            Func<string, bool, FrameworkElement> bar = delegate(string key, bool west) { Meter m = new Meter(); m.Height = 12; chip[key] = m; if (west) { m.RenderTransformOrigin = new Point(.5, .5); m.RenderTransform = new ScaleTransform(-1, 1); } return m; }; Func<string, bool, FrameworkElement> past = delegate(string key, bool west) { Spark p = new Spark(); p.Height = 48; p.Tag = "heat"; p.Margin = west ? new Thickness(0, 0, 12, 0) : new Thickness(12, 0, 0, 0); chip[key] = p; return p; }; Func<string, bool, FrameworkElement> word = delegate(string key, bool west) { TextBlock t = Seen_(key, 13, false); t.TextAlignment = west ? TextAlignment.Left : TextAlignment.Right; return t; };
            line("", head(Lang.T("Processador"), "Cpu", "cpuName", true), head(Lang.T("Placa de vídeo"), "Gpu", "gpuName", false), 0); line(Lang.T("Temperatura"), side("cpu", 50, past("cpuPast", true), true), side("gpu", 50, past("gpuPast", false), false), 12); TextBlock a = Seen_("cpuState", 13, false), b = Seen_("gpuState", 13, false); a.TextAlignment = TextAlignment.Right; line("", a, b, 3); line(Lang.T("Uso"), side("use0", 15.5, bar("use0Bar", true), true), side("use1", 15.5, bar("use1Bar", false), false), 20); line(Lang.T("Consumo"), side("watts0", 15.5, bar("watts0Bar", true), true), side("watts1", 15.5, bar("watts1Bar", false), false), 15); line(Lang.T("Clock"), side("clock0", 15.5, word("fan0", true), true), side("clock1", 15.5, word("fan1", false), false), 15);
            StackPanel kept = new StackPanel(); kept.Children.Add(new Header_(CardHead_(Lang.T("Memória e núcleos")), Seen_("plug", 13, false))); Action<string, string, string, FrameworkElement, string, double> full = delegate(string name, string key, string low, FrameworkElement draw, string text, double above) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, above, 0, 7); TextBlock v = Seen_(key, 13, true); DockPanel.SetDock(v, Dock.Right); d.Children.Add(v); d.Children.Add(Small(name)); kept.Children.Add(d); chip[low] = draw; kept.Children.Add(draw); if (text == null) return; TextBlock t = Seen_(text, 13, false); t.Margin = new Thickness(0, 5, 0, 0); kept.Children.Add(t); };
            Meter one = new Meter(), two = new Meter(); one.Height = two.Height = 12; Cores many = new Cores(); many.Height = 26; full("RAM", "ram", "ramBar", one, "ramText", 9); full(Lang.T("Memória de vídeo"), "video", "videoBar", two, "videoText", 11); full(Lang.T("Núcleos"), "core", "cores", many, null, 11);
            Border left = Slab_(all), right = Slab_(kept); left.Padding = new Thickness(24, 18, 24, 20); Grid pair = Beside_(new double[] { 1.9, 1 }, left, right); to.Children.Add(pair);
        }
        TextBlock CardHead_(string text) { TextBlock t = new TextBlock(); t.Text = text; t.Style = (Style)Window.Resources["CardHead"]; return t; }
        /// Nobody asks a resting computer for its whole panel: one line says that everything is fine, and where it is not.
        void Resting_(Grid to, int across)
        {
            UniformGrid g = new UniformGrid(); g.Columns = across; string[][] all = { new string[] { Lang.T("Processador"), "cpu", "cpuText" }, new string[] { Lang.T("Placa de vídeo"), "gpu", "gpuText" }, new string[] { Lang.T("Ventoinhas"), "fan", "fanText" }, new string[] { "RAM", "ram", "ramText" }, new string[] { Lang.T("Memória de vídeo"), "video", "videoText" }, new string[] { Lang.T("Energia"), "plug", "plugText" } };
            for (int i = 0; i < all.Length; i++) { StackPanel s = new StackPanel(); s.Margin = new Thickness(0, i >= across ? 16 : 0, 14, 0); s.Children.Add(Brief_(all[i][0])); TextBlock v = Seen_(all[i][1], 20, true); v.Margin = new Thickness(0, 2, 0, 1); s.Children.Add(v); s.Children.Add(Seen_(all[i][2], 13, false)); g.Children.Add(s); } DockPanel d = new DockPanel(); if (config.Has("pc")) { Button go = Act(Lang.T("Ajustar"), delegate { Page("machine"); }); go.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(go, Dock.Right); d.Children.Add(go); } d.Children.Add(g); Border b = Slab_(d); b.Padding = new Thickness(24, 16, 22, 17); to.Children.Add(b);
        }

        // ---- the page of performance: the same instrument, with the heat of the two chips
        void HeatSee_(Stats s)
        {
            Func<double, double> part = delegate(double t) { return t <= 0 ? -1 : Math.Max(.03, Math.Min(1, (t - 30) / 75)); }; Action<string, double, double, double> say = delegate(string at, double t, double mhz, double w) { Say(at, t > 0 ? Num(t, "0") + "°" : "–"); string more = (mhz > 0 ? Ghz(mhz) : "") + (w > 0 ? (mhz > 0 ? ", " : "") + Num(w, "0") + " W" : ""); Say(at + "Text", more == "" ? Lang.T("Sem leitura") : more); };
            Get<Duo>("HeatDuo").Set(part(s.CpuTemp), part(s.GpuTemp), s.CpuHot ? "Hot" : "Cpu", s.Near ? "Hot" : "Gpu", config.Thermostat ? (config.Ceiling - 30) / 75.0 : 0); say("HeatLeft", s.CpuTemp, s.CpuMhz, s.CpuWatts); say("HeatRight", s.GpuTemp, s.GpuMhz, s.GpuWatts); AutomationProperties.SetName(Get<Duo>("HeatDuo"), Lang.T("Processador") + ": " + Get<TextBlock>("HeatLeft").Text + ". " + Lang.T("Placa de vídeo") + ": " + Get<TextBlock>("HeatRight").Text + ".");
        }
        /// What the chosen step of each scale does, and how the fans are now.
        void Notes_(Stats s)
        {
            Func<string, string> of = delegate(string n) { ListBoxItem i = Get<ListBox>(n).SelectedItem as ListBoxItem; return i == null ? "" : BoxBox.Tile.GetNote(i); }; string fans = s.FanCpu > 0 ? Num(s.FanCpu, "#,0") + (s.FanGpu > 0 ? Lang.T(" e ") + Num(s.FanGpu, "#,0") : "") + " rpm" : s.FanCpu == 0 ? Lang.T("paradas agora") : "", mode = of("FanMode"); Say("PowerText", of("PowerMode")); Say("FanText", mode == "" ? Up_(fans) : fans == "" ? mode : mode + ", " + fans);
        }
    }
}
