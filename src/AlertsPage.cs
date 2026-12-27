using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace BoxBox
{
    /// Everything that is wrong now, what to do about each thing, and what is already behind.
    sealed partial class Ui
    {
        Ledger ledger = new Ledger(); string shownAlerts; bool hushed;
        /// What the recordings, the failures and the check-up found, the most important first. source: "r" from the matches, "c" from the check-up.
        List<Finding> Pending(string source)
        {
            List<Finding> l = new List<Finding>(); if (source != "c") { foreach (Insight i in book.Insights) if (i.Weight >= 60 && i.Kind != "good" && i.Kind != "info") { Finding f = new Finding(); f.Kind = i.Kind; f.Title = i.Title; f.Text = i.Text; f.Weight = i.Weight; f.Label = Lang.T("Ver as quedas"); f.Act = "health"; l.Add(f); } foreach (Report r in book.Reports.Values) { int n = 0; foreach (Finding f in r.Findings) if ((f.Kind == "warn" || f.Kind == "bad") && n++ < 2) l.Add(f); } }
            if (source != "r" && checks != null) foreach (Check c in checks) if (c.Kind == "warn" || c.Kind == "bad") { Finding f = From(c); f.Id = c.Id; l.Add(f); } l.Sort(delegate(Finding a, Finding b) { return b.Weight.CompareTo(a.Weight); }); return l;
        }
        string Quoted(Finding f) { return Ledger.Id(checks != null && Pending("c").Exists(delegate(Finding x) { return x.Title == f.Title; }) ? "c" : "r", f); }
        /// Writes down what appeared and what is gone since the last time. Nothing is closed by a source that was not read yet.
        void Compare_()
        {
            if (example) return; bool read = book.Sessions.Count > 0 || book.Failures.Count > 0, looked = checks != null; if (!read && !looked) return; DateTime now = DateTime.Now; Ledger l = Ledger.Edit(Folder, delegate(Ledger x) { if (read) x.Standing("r", Pending("r"), delegate(string g) { return Of(g).Name; }, now); if (looked) x.Standing("c", Pending("c"), delegate(string g) { return Of(g).Name; }, now); }); if (l != null) ledger = l;
        }
        string verdict;
        void WarnLook(Stats s, bool live)
        {
            int n = !live || s.Warns == null ? 0 : s.Warns.Count; Get<Button>("WarnMore").Visibility = If(n > 1); if (n < 2) return; Say("WarnCount", Lang.T("Aviso ") + (s.Turn + 1) + Lang.T(" de ") + n + Lang.T(". Ver todos")); StackPanel to = Get<StackPanel>("WarnDots"); while (to.Children.Count > n) to.Children.RemoveAt(n); while (to.Children.Count < n) { Rectangle e = new Rectangle(); e.Width = e.Height = 6; e.RadiusX = e.RadiusY = 3; e.Margin = new Thickness(5, 0, 0, 0); to.Children.Add(e); } for (int i = 0; i < n; i++) { Rectangle e = (Rectangle)to.Children[i]; e.SetResourceReference(Shape.FillProperty, i == s.Turn ? "Hot" : "Track"); double wide = i == s.Turn ? 16 : 6; if ((double)e.GetAnimationBaseValue(FrameworkElement.WidthProperty) != wide) Glide.To(e, FrameworkElement.WidthProperty, wide, 1, 240); }
        }
        string Since(string from) { DateTime t = Store.Time(from); if (t == DateTime.MinValue) return ""; int s = (int)(Moment_ - t).TotalSeconds; return s < 60 ? Lang.T("Começou agora") : Lang.T("Há ") + Long(s); }
        void Alerts_()
        {
            if (!example) { if (checks == null) LookAround(); Ledger l = Ledger.Read(Folder); if (l != null) ledger = l; } List<Warn> now = last.Game == null || last.Warns == null ? new List<Warn>() : last.Warns; List<Finding> todo = new List<Finding>(), quiet = new List<Finding>(); foreach (Finding f in Pending(null)) (ledger.Quiet.Contains(Quoted(f)) ? quiet : todo).Add(f);
            string key = last.Name + "|" + hushed + "|" + looking + "|" + (checks != null) + "|" + Moment_.ToString("HHmm") + ledger.List.Count + ledger.Quiet.Count; foreach (Warn w in now) key += w.Id + w.Text; foreach (Finding f in todo) key += f.Title; foreach (Seen x in ledger.List) if (!x.Open) key += x.To; if (key == shownAlerts) return; shownAlerts = key;
            int all = now.Count + todo.Count; Say("AlertsText", all == 0 ? Lang.T("Nada pedindo atenção agora.") : (now.Count == 0 ? "" : Count(now.Count, Lang.T("acontecendo agora"), Lang.T("acontecendo agora"))) + (now.Count > 0 && todo.Count > 0 ? ", " : "") + (todo.Count == 0 ? "" : Count(todo.Count, Lang.T("para resolver"), Lang.T("para resolver"))) + ".");
            StackPanel left = Get<StackPanel>("AlertsLeft"), right = Get<StackPanel>("AlertsRight"); left.Children.Clear(); right.Children.Clear();
            Part_(left, Lang.T("Acontecendo agora"), last.Game == null ? null : last.Name, delegate(StackPanel s) { if (now.Count == 0) { s.Children.Add(last.Game == null ? Nothing("\uE7FC", Lang.T("Nenhum jogo aberto"), Lang.T("Com um jogo aberto, eu acompanho calor, memória, energia e limites de FPS ao mesmo tempo. Cada problema aparece aqui na hora.")) : Nothing("\uE73E", Lang.T("Tudo certo com o jogo"), Lang.T("Nenhum limite, calor ou falta de memória atrapalhando neste momento."))); return; } foreach (Warn w in now) Live__(s, w); });
            Part_(left, Lang.T("Para resolver"), looking ? Lang.T("Conferindo o computador") : null, delegate(StackPanel s) { if (todo.Count == 0) s.Children.Add(book.Sessions.Count == 0 && checks == null ? Nothing("\uE9D9", Lang.T("Ainda estou conhecendo este computador"), Lang.T("Jogue alguns minutos com o app aberto. O que precisar de ajuste aparece aqui, tirado do que eu medir.")) : Nothing("\uE73E", Lang.T("Nada pendente"), Lang.T("O que eu medi nas partidas e conferi no Windows está em ordem."))); foreach (Finding f in todo) Todo_(s, f, false); if (quiet.Count > 0) { if (todo.Count > 0) s.Children.Add(Rule()); Button b = Chip(hushed ? Lang.T("Esconder os silenciados") : Count(quiet.Count, "silenciado", "silenciados"), delegate { hushed = !hushed; shownAlerts = null; Alerts_(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 4); s.Children.Add(b); if (hushed) foreach (Finding f in quiet) Todo_(s, f, true); } });
            List<Seen> done = ledger.List.FindAll(delegate(Seen x) { return !x.Open; }); done.Sort(delegate(Seen a, Seen b) { return string.CompareOrdinal(b.To, a.To); }); int week = done.FindAll(delegate(Seen x) { return !x.Left && (Moment_ - Store.Time(x.To)).TotalDays <= 7; }).Count;
            Part_(right, Lang.T("O que já passou"), week == 0 ? null : week + Lang.T(" em 7 dias"), delegate(StackPanel s) { if (done.Count == 0) { s.Children.Add(Nothing("\uE81C", Lang.T("Nada por aqui ainda"), Lang.T("Quando um problema acabar, ele fica nesta lista com o antes e o depois."))); return; } for (int i = 0; i < done.Count && i < 14; i++) { if (i > 0) s.Children.Add(Rule()); Gone_(s, done[i]); } });
        }
        void Live__(StackPanel to, Warn w)
        {
            if (to.Children.Count > 1) to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); d.Children.Add(Symbol("\uE7BA", w.Kind == 2 ? "Bad" : "Hot")); string act = w.Id == "ram" || w.Id == "heat" ? "health" : w.Id == "cpuheat" ? "machine" : w.Id == "video" || w.Id == "core" || w.Id == "locked" ? "tune" : null; if (act != null && (act == "tune" || config.Has("pc"))) { Button b = new Button(); b.Content = act == "tune" ? Lang.T("Ver os gráficos") : act == "machine" ? Lang.T("Abrir Desempenho") : Lang.T("Abrir Diagnóstico"); b.FontSize = 13; b.Padding = new Thickness(14, 6, 14, 7); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(24, 0, 0, 0); string about = last.Key, id = w.Id; b.Click += delegate { if (id == "ram") { MemoryPart("pc"); Page("memory"); } else Do(act, about); }; AutomationProperties.SetName(b, b.Content + ": " + w.Title); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            StackPanel s = new StackPanel(); DockPanel top = new DockPanel(); TextBlock t = new TextBlock(); t.Text = Tied(w.Title); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; top.Children.Add(t); TextBlock a = Small(Since(w.Since)); a.FontSize = 12; a.Margin = new Thickness(10, 1, 0, 0); a.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(a); s.Children.Add(top); if (!string.IsNullOrEmpty(w.Text)) { TextBlock m = Small(w.Text); m.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(m); } if (!string.IsNullOrEmpty(w.Fix)) { TextBlock f = new TextBlock(); f.Text = Tied(w.Fix); f.FontSize = 13; f.TextWrapping = TextWrapping.Wrap; f.LineHeight = 19; f.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(f); } d.Children.Add(s); to.Children.Add(d);
        }
        void Todo_(StackPanel to, Finding f, bool off)
        {
            int had = to.Children.Count; if (had > 1) to.Children.Add(Rule()); StackPanel one = new StackPanel(); Say(one, f, true); string id = Quoted(f); DockPanel row = (DockPanel)one.Children[0]; Button b = Tiny(off ? "\uE7ED" : "\uE74F", (off ? Lang.T("Voltar a avisar: ") : Lang.T("Não avisar mais: ")) + f.Title, true, delegate { Ledger l = Ledger.Edit(Folder, delegate(Ledger x) { x.Hush(id, !off); }); if (l != null) ledger = l; shownAlerts = null; Alerts_(); }); b.ToolTip = off ? Lang.T("Voltar a avisar") : Lang.T("Não avisar mais"); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); row.Children.Insert(0, b); if (off) row.Opacity = .65; to.Children.Add(one);
        }
        void Gone_(StackPanel to, Seen x)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 10, 0, 10); TextBlock g = Symbol(x.Left ? "\uE81C" : "\uE73E", x.Left ? "SoftText" : "Good"); g.FontSize = 14; g.Width = 26; d.Children.Add(g); StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(x.Title); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); string more = x.How + (x.Times > 1 ? ", " + x.Times + Lang.T(" vezes") : "") + (x.Seconds >= 60 ? ", " + Long(x.Seconds) + Lang.T(" no total") : ""); TextBlock m = Small(more); m.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(m); TextBlock w = Small((x.Game == null ? "" : x.Game + ", ") + Clock.When(Store.Time(x.To), Moment_)); w.FontSize = 12; w.Opacity = .85; w.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(w); d.Children.Add(s); to.Children.Add(d);
        }
        static Ledger SampleLedger()
        {
            Only(); Ledger l = new Ledger(); foreach (object[] v in Grand ? RigAlerts() : new object[][] { new object[] { "r:gta-vi:heat", "gta-vi", "GTA VI", Lang.T("GTA VI está esquentando mais que antes"), "2026-12-20 20:00:00", "2026-12-23 21:10:00", 1, 0, null, null, false }, new object[] { "battery", "battlefield-6", "Battlefield 6", Lang.T("Na bateria"), "2026-12-24 21:00:00", "2026-12-24 21:04:00", 1, 240, "bateria", "tomada", false }, new object[] { "ram", "gta-vi", "GTA VI", Lang.T("RAM quase no fim"), "2026-12-25 16:30:00", "2026-12-25 16:41:00", 3, 520, Lang.T("0,7 GB livres"), Lang.T("3,2 GB livres"), false }, new object[] { "video", "gta-vi", "GTA VI", Lang.T("Memória de vídeo quase cheia"), "2026-12-25 16:20:00", "2026-12-25 17:05:00", 1, 2700, Lang.T("5,8 GB em uso"), Lang.T("5,9 GB em uso"), true } }) { Seen s = new Seen(); s.Id = (string)v[0]; s.Key = (string)v[1]; s.Game = (string)v[2]; s.Title = (string)v[3]; s.From = (string)v[4]; s.To = (string)v[5]; s.Times = (int)v[6]; s.Seconds = (int)v[7]; s.Before = (string)v[8]; s.After = (string)v[9]; s.Left = (bool)v[10]; l.List.Add(s); } return l;
        }
    }
}
