using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The achievements on the page of the game: the person marks, unmarks, saves and goes back.
    sealed partial class Ui
    {
        string medalOf, medalNote, medalShield; List<Medal> medals_; readonly Dictionary<string, bool> medalWant = new Dictionary<string, bool>(); bool medalBusy, medalAll, medalSure; Trophies.Change medalLast;
        void ReadMedals_(string app, string name)
        {
            string seat = Seat_; medalOf = app + "|" + seat; medalWant.Clear(); medalAll = medalSure = false; medalNote = medalShield = null; medals_ = null; medalLast = null; if (example) { medals_ = new List<Medal>(); if (staged_ != "vazio") foreach (string[] v in new string[][] { new string[] { "Primeira noite", "Acenda o farol", "1" }, new string[] { "Maré baixa", "Chegue ao outro lado", "1" }, new string[] { "Sem mapa", "Termine sem olhar o mapa", "" }, new string[] { "Campeão da temporada", "Vença no servidor", "x" } }) medals_.Add(new Medal { Id = v[0], Name = v[0], Text = v[1], Got = v[2] == "1", Shut = v[2] == "x" }); medalWant["Sem mapa"] = true; return; }
            if (seat == null) return; string at = medalOf, folder = Folder; medalBusy = true; Behind_(delegate { string steam = Library.SteamFolder(); List<Medal> l = Stash.Medals(steam, seat, app); string shield = Idler.Shield_(steam, app, name, null); Trophies.Change c = Trophies.Last(folder, seat, app); Window.Dispatcher.BeginInvoke(new Action(delegate { if (medalOf != at) return; medalBusy = false; medals_ = l; medalShield = shield; medalLast = c; About_(); })); }, delegate(string say) { if (medalOf != at) return; medalBusy = false; medalNote = say; About_(); });
        }
        partial void MedalPart_(StackPanel to, GameInfo g, string app, string seat)
        {
            if (medalOf != app + "|" + seat) ReadMedals_(app, g.Name); Part_(to, Lang.T("Marcar conquistas"), medals_ == null ? null : medals_.FindAll(delegate(Medal m) { return m.Got; }).Count + Lang.T(" de ") + medals_.Count, delegate(StackPanel s)
            {
                if (medalNote != null) { TextBlock t = Small(medalNote); t.FontSize = 14; t.Margin = new Thickness(0, 4, 0, 8); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t); } if (medalBusy) { s.Children.Add(Reading_(Lang.T("Falando com a Steam"), Lang.T("Isto leva alguns segundos."))); return; } if (medals_ == null || medals_.Count == 0) { s.Children.Add(Nothing("\uE734", Lang.T("Nenhuma conquista lida"), Lang.T("Abra a página deste jogo na Steam uma vez, para ela deixar a lista neste computador."))); return; }
                string bad = Idler.Guard(medalShield); if (bad != null && !medalSure) { s.Children.Add(Small(bad)); Button all = Chip(Lang.T("Mexer mesmo assim"), delegate { medalSure = true; About_(); }); all.HorizontalAlignment = HorizontalAlignment.Left; all.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(all); return; } s.Children.Add(Small(Lang.T("Marque ou desmarque o que quiser e grave. Todos veem no seu perfil, e o contrato da Steam não permite. Guardo como estava, para desfazer.")));
                int show = medalAll || medals_.Count <= 12 ? medals_.Count : 12; for (int i = 0; i < show; i++) { Medal m = medals_[i]; bool v; CheckBox c = new CheckBox(); c.IsChecked = medalWant.TryGetValue(m.Id, out v) ? v : m.Got; c.IsEnabled = !m.Shut; c.Margin = new Thickness(0, 10, 0, 0); StackPanel p = new StackPanel(); p.Children.Add(Label_(m.Name, 14)); p.Children.Add(Small(m.Shut ? Lang.T("Só o servidor do jogo pode dar esta.") : m.Text)); c.Content = p; AutomationProperties.SetName(c, m.Name); c.Click += delegate { medalWant[m.Id] = c.IsChecked == true; About_(); }; s.Children.Add(c); }
                WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 14, 0, 0); if (medals_.Count > 12) row.Children.Add(Chip(medalAll ? Lang.T("Mostrar menos") : Lang.T("Ver as ") + medals_.Count, delegate { medalAll = !medalAll; About_(); })); Dictionary<string, bool> d = Trophies.Different(medals_, medalWant); if (d.Count > 0) row.Children.Add(Strong_(d.Count == 1 ? Lang.T("Gravar 1 mudança") : Lang.T("Gravar ") + d.Count + Lang.T(" mudanças"), delegate { Dictionary<string, bool> before = new Dictionary<string, bool>(); foreach (string k in d.Keys) before[k] = !d[k]; string folder = Folder; Medal_(app, g.Name, delegate { return Trophies.Do(folder, seat, app, d, before, Valve.Only(seat), DateTime.Now); }); })); if (medalLast != null) row.Children.Add(Chip(Lang.T("Desfazer a última mudança"), delegate { string folder = Folder; Medal_(app, g.Name, delegate { return Trophies.Undo(folder, seat, app, Valve.Only(seat)); }); })); s.Children.Add(row);
            });
        }
        void Medal_(string app, string name, Func<string> work)
        {
            if (example || medalBusy) return; if (last.Game != null || Valve.Playing() != 0) { medalNote = Lang.T("Feche o jogo, ou pare a fila de horas, antes de mexer nas conquistas."); About_(); return; } bool sure = medalSure; string at = medalOf; medalBusy = true; medalNote = null; About_(); Action<string> end = delegate(string say) { if (medalOf != at) return; medalBusy = false; ReadMedals_(app, name); medalSure = sure; medalNote = say; About_(); }; Behind_(delegate { string say = work(); Window.Dispatcher.BeginInvoke(new Action(delegate { end(say); })); }, end);
        }
    }
}
