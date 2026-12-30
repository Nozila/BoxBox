using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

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
            string t = string.Format(Lang.T("Terminou {0}, depois de {1}."), Clock.When(Store.Time(q.When).AddSeconds(q.Seconds), Moment_), Long(q.Seconds)); double usual = Mind.Fair(q) ? Usual_(book.Sessions, q) : 0; if (usual > 0) t += " " + (Math.Abs(q.Fps / usual - 1) < .05 ? Lang.T("É o seu normal neste jogo.") : string.Format(Lang.T("O seu normal neste jogo é {0} FPS."), Num(usual, "0"))); return new string[] { string.Format(Lang.T("{0} FPS na última partida de {1}"), Num(q.Fps, "0"), q.Title()), t };
        }
        /// The last ones played first, then the ones that are here and were never opened. Only what opens now.
        List<string> Ready_(int most)
        {
            List<string> l = new List<string>(); foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && !string.IsNullOrEmpty(g.Value.Last) && Allowed_(g.Value)) l.Add(g.Key); l.Sort(delegate(string a, string b) { return string.CompareOrdinal(book.Games[b].Last, book.Games[a].Last); });
            List<string> never = new List<string>(); foreach (KeyValuePair<string, Installed.Entry> e in onDisk) if (!l.Contains(e.Key) && Allowed_(e.Value.Game)) never.Add(e.Key); never.Sort(delegate(string a, string b) { int t = Of(b).Minutes.CompareTo(Of(a).Minutes); return t != 0 ? t : string.Compare(Of(a).Name, Of(b).Name, StringComparison.CurrentCultureIgnoreCase); }); l.AddRange(never);
            List<string> r = new List<string>(); foreach (string k in l) { if (r.Count == most) break; if (Starter(k, Of(k)) != null) r.Add(k); } return r;
        }
        bool Allowed_(GameInfo g) { return g != null && (g.Path == null || !config.Refused.Contains(Path.GetFileName(g.Path))); }
        void Jump_(Stats s)
        {
            Border box = Get<Border>("JumpBox"); bool show = s.Game == null && !s.Tuning && config.Has("games"); if (!show) { if (box.Visibility == Visibility.Visible) box.Visibility = Visibility.Collapsed; jumpKey = jumping = null; Get<Grid>("PlayRow").Margin = new Thickness(0, 22, 0, 0); return; }
            if (jumping != null && (DateTime.Now - jumpAt).TotalSeconds > 25) jumping = null; double wide = Get<Grid>("Root").ActualWidth; if (wide < 1) wide = Window.Width; int most = wide < 860 ? 2 : wide < 1120 ? 3 : 4; if (!searched && !example && book.Games.Count == 0 && (bookSeen || bookLost != null)) Search();
            if (example && staged_ == "lista" && book.Games.Count == 0 && onDisk.Count == 0) foreach (string n in new string[] { "Lua Torta", "Mar de Vidro", "Trem das Onze Luas" }) onDisk[Library.Slug(n)] = new Installed.Entry { Game = new GameInfo { Name = n, Source = "Steam", Path = @"D:\x\" + n + ".exe" }, Open = "x" };
            string key = bookStamp + "|" + onDisk.Count + "|" + searching + searchLost + "|" + most + "|" + jumping + "|" + config.Refused.Count + "|" + Moment_.ToString("ddHHmm"); if (key == jumpKey) return; jumpKey = key; List<string> l = Ready_(most); box.Visibility = Visibility.Visible; Get<Grid>("PlayRow").Margin = new Thickness(0, 14, 0, 0); Again_(box, delegate { box.Child = l.Count == 0 ? NoGame_() : Games_(l); });
        }
        FrameworkElement NoGame_()
        {
            bool reads = searching || !searched && !example && bookLost == null || Waits_, bad = searchLost && !searching; DockPanel d = new DockPanel(); StackPanel two = new StackPanel(); two.Orientation = Orientation.Horizontal; two.VerticalAlignment = VerticalAlignment.Center; two.Margin = new Thickness(20, 0, 0, 0);
            if (!reads) { Button hand = Act(Lang.T("Adicionar jogo"), delegate { Page("games"); ByHand(); }), again = Act(Lang.T("Procurar de novo"), Search); again.Margin = new Thickness(0, 0, 8, 0); again.Visibility = If(bad); two.Children.Add(again); two.Children.Add(hand); } DockPanel.SetDock(two, Dock.Right); d.Children.Add(two);
            TextBlock g = Symbol(bad ? "\uE783" : reads ? "\uE895" : "\uE7FC", bad ? "Hot" : "SoftText"); g.FontSize = 26; g.Width = 48; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0); d.Children.Add(g); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Label_(bad ? Lang.T("A procura pelos jogos parou no meio") : reads ? Lang.T("Procurando os seus jogos") : Lang.T("Nenhum jogo encontrado neste computador"), 16));
            TextBlock t = Small(bad ? Lang.T("Abra o jogo do seu jeito: ele entra aqui sozinho.") : reads ? Lang.T("Nas lojas e nos discos deste computador.") : Lang.T("Abra um jogo do seu jeito e ele entra aqui sozinho, mesmo sem loja.")); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); d.Children.Add(s); return d;
        }
        /// The last one with its own button, and the others in a line each. All of them open the game.
        FrameworkElement Games_(List<string> l)
        {
            Grid all = new Grid(); for (int i = 0; i < l.Count; i++) all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? l.Count == 1 ? 1 : 1.9 : 1, GridUnitType.Star) }); string first = l[0]; GameInfo f = Of(first); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 0, l.Count == 1 ? 0 : 22, 0); FrameworkElement pic = Badge(first, f, 62); pic.Margin = new Thickness(0, 0, 16, 0); d.Children.Add(pic);
            bool opens = jumping == first; Button go = Strong_(opens ? Lang.T("Abrindo…") : Lang.T("Jogar"), delegate { Jumped_(first); }); go.IsEnabled = !opens; go.Tag = "jump-first"; go.FontSize = 15; go.Padding = new Thickness(24, 10, 24, 11); go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(16, 0, 0, 0); AutomationProperties.SetName(go, Lang.T("Jogar ", "do") + (f.Name ?? first)); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Large_(f.Name ?? first, 23); n.ToolTip = f.Name; s.Children.Add(n); TextBlock a = Brief_(Since_(f)); a.Margin = new Thickness(0, 2, 0, 0); a.ToolTip = a.Text; s.Children.Add(a); d.Children.Add(s); all.Children.Add(d);
            for (int i = 1; i < l.Count; i++)
            {
                string k = l[i]; GameInfo g = Of(k); Session q = book.Sessions.Find(delegate(Session x) { return x.Id == k && x.Fps > 0; }); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Tag = "jump-" + k; b.Padding = new Thickness(12, 9, 10, 10); b.IsEnabled = jumping != k; b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = Lang.T("Jogar ", "do") + (g.Name ?? k); AutomationProperties.SetName(b, Lang.T("Jogar ", "do") + (g.Name ?? k)); DockPanel p = new DockPanel(); FrameworkElement cube = Badge(k, g, 40); cube.Margin = new Thickness(0, 0, 12, 0); p.Children.Add(cube);
                TextBlock play = Symbol("\uE768", "SoftText"); play.FontSize = 14; play.Width = double.NaN; play.VerticalAlignment = VerticalAlignment.Center; play.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(play, Dock.Right); p.Children.Add(play); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(Label_(g.Name ?? k, 14.5)); w.Children.Add(Brief_(jumping == k ? Lang.T("Abrindo…") : q != null ? Num(q.Fps, "0") + " FPS" : g.Minutes > 0 ? string.Format(Lang.T("{0} jogados"), Long(g.Minutes * 60)) : Lang.T("Ainda não medido"))); p.Children.Add(w); b.Content = p; b.Click += delegate { Jumped_(k); };
                Border edge = new Border(); edge.BorderThickness = new Thickness(i == 1 ? 1 : 0, 0, 0, 0); edge.SetResourceReference(Border.BorderBrushProperty, "Line"); edge.Padding = new Thickness(i == 1 ? 10 : 2, 0, 0, 0); edge.Child = b; Grid.SetColumn(edge, i); all.Children.Add(edge);
            }
            return all;
        }
        string Since_(GameInfo g) { DateTime t = Store.Time(g.Last ?? ""); string much = g.Minutes > 0 ? string.Format(Lang.T("{0} jogados"), Long(g.Minutes * 60)) : ""; return t == DateTime.MinValue ? much == "" ? Lang.T("Instalado, ainda sem partidas") : much : Talk.Upper(Clock.When(t, Moment_)) + (much == "" ? "" : ", " + much); }
        void Jumped_(string key)
        {
            if (example) return; jumping = key; jumpAt = DateTime.Now; if (!Start(key)) { jumping = null; Fail_(Lang.T("O Windows não conseguiu abrir este jogo. Abra pela loja dele.")); } jumpKey = null; Jump_(last);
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
            string fans = s.FanCpu > 0 ? Num(s.FanCpu, "#,0") + (s.FanGpu > 0 ? Lang.T(" e ") + Num(s.FanGpu, "#,0") : "") + " rpm" : s.FanCpu == 0 ? Lang.T("paradas agora") : ""; Say("FanText", Up_(fans)); /* only what is measured: what each choice does is written in it */
        }
    }
}
