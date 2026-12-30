using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// A game that did not open, or that the notes of a newer driver name, beside the driver that is here and the newest one of the maker. It only shows and opens the official page: nothing is ever installed from here.
    sealed class Stuck
    {
        public string Brand, Game, Here, HereDate, There, ThereDate, State, Title, Text, Page; public bool Cited, Fell; // State: newer, same, unsure (both are known and cannot be compared), asking, failed, none
        static bool Above(string there, string here) { Version a, b; return Version.TryParse(there ?? "", out a) && Version.TryParse(here ?? "", out b) && a > b; }
        static bool Match_(string there, string here) { Version a, b; return Version.TryParse(there ?? "", out a) && Version.TryParse(here ?? "", out b) && a == b; }
        static bool Alike(string a, string b) { return a.Split('.').Length == b.Split('.').Length; } // the package of AMD has three numbers and Windows shows four: they are two different countings
        /// fell: the game closed while opening and never opened since. swapped: the driver was changed after that. null: there is nothing to say in the card of this game.
        public static Stuck Of(string game, string brand, string here, string hereDate, DriverNews news, bool fell, bool swapped, bool asking)
        {
            if (brand == null || here == null) return null; Stuck k = new Stuck { Game = game, Brand = brand, Here = here, HereDate = hereDate, Fell = fell, Page = Crash.Page(brand) }; if (news != null && news.Problem == null && news.Version != null) { k.There = news.Version; k.ThereDate = news.Date; if (news.Page != null) k.Page = news.Page; }
            k.State = k.There != null ? !Alike(k.There, here) ? "unsure" : Above(k.There, here) ? "newer" : Match_(k.There, here) || Above(here, k.There) ? "same" : "unsure" : asking ? "asking" : news != null && news.Problem != null ? "failed" : "none"; string cites = null; if (k.State == "newer") foreach (DriverRelease r in news.All) if (Above(r.Version, here) && (r.Games.Exists(delegate(string g) { return DriverRelease.Same(g, game); }) || r.Fixes.Exists(delegate(string f) { return DriverRelease.About(f, new string[] { game }) != null; }))) cites = r.Version; k.Cited = cites != null; if (!fell && !k.Cited) return null;
            k.Title = fell ? game + Lang.T(" fechou ao abrir") : Lang.T("Há um driver preparado para ") + game; string note = k.Cited ? Lang.T("As notas da ") + cites + Lang.T(" citam este jogo. ") : "";
            k.Text = swapped ? Lang.T("O driver foi trocado depois da queda. Abra o jogo de novo antes de mexer em mais nada.") + (k.State == "newer" ? Lang.T(" Se continuar, há um mais novo.") : "") :
                k.State == "newer" ? note + (fell ? Lang.T("Se o jogo pediu um driver mais novo, é este o caminho.") : Lang.T("Troque antes de jogar, se quiser o que ela corrigiu.")) :
                k.State == "same" ? Lang.T("O driver já é o mais novo, então a causa deve ser outra. Confira os arquivos do jogo pela loja e veja as quedas em Diagnóstico.") :
                k.State == "unsure" ? Lang.T("O Windows mostra outra numeração, então compare pela data no site.") :
                k.State == "asking" ? Lang.T("Perguntando para a ") + brand + Lang.T(" qual é o mais novo.") : k.State == "failed" ? news.Problem :
                brand == "Intel" ? Lang.T("O site da Intel não responde a programas. Abra a página dela para ver o mais novo.") : Lang.T("Ainda não perguntei qual é o mais novo."); return k;
        }

        /// The newest Adrenalin, from the name of the installer in the official page. Nothing of this computer goes in the question.
        internal static DriverNews Radeon(string html)
        {
            DriverNews n = new DriverNews(); Version best = null; foreach (Match m in Regex.Matches(html ?? "", @"amd-software-adrenalin-edition-(\d{2}\.\d{1,2}\.\d{1,2})-", RegexOptions.IgnoreCase)) { Version v; if (Version.TryParse(m.Groups[1].Value, out v) && (best == null || v > best)) { best = v; n.Version = m.Groups[1].Value; } } if (n.Version == null) n.Problem = Lang.T("A AMD respondeu de um jeito que não entendi. Abra a página dela."); return n;
        }
        internal static DriverNews AskRadeon() { string why, html = Web.Get(Crash.Page("AMD"), out why); return html == null ? new DriverNews { Problem = Lang.T("Não consegui falar com a AMD. Confira a internet e tente de novo.") } : Radeon(html); }
        /// The number of the package of AMD, which is not the one Windows shows. null when it was not written down.
        internal static string Adrenalin()
        {
            try { using (Microsoft.Win32.RegistryKey c = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) if (c != null) foreach (string n in c.GetSubKeyNames()) if (n.Length == 4) using (Microsoft.Win32.RegistryKey k = c.OpenSubKey(n)) { string v = k == null || Crash.Brand(k.GetValue("DriverDesc") as string) != "AMD" ? null : k.GetValue("RadeonSoftwareVersion") as string; if (v != null && Regex.IsMatch(v, @"^\d{2}\.\d{1,2}\.\d{1,2}$")) return v; } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } return null;
        }
    }

    /// The window: that card, over the parts of the page of a game.
    sealed partial class Ui
    {
        DriverNews radeon; bool radeonRead, radeonBusy; string stuckDrawn, adrenalin;
        void AskRadeon_()
        {
            if (radeonBusy || example) return; radeonBusy = true; string at = Folder; ThreadPool.QueueUserWorkItem(delegate { DriverNews n; try { n = Stuck.AskRadeon(); } catch (Exception) { n = new DriverNews { Problem = Lang.T("Não consegui falar com a AMD. Confira a internet e tente de novo.") }; } if (n.Problem == null) Unasked.Got(at, "radeon", n.Version, DateTime.Now); Window.Dispatcher.BeginInvoke(new Action(delegate { radeonBusy = false; if (n.Problem == null || radeon == null || radeon.Problem != null) radeon = n; Stuck_(); })); });
        }
        /// The clue of the diagnosis about this game: it is there only while the game has not opened again.
        Clue Closed_(GameInfo g) { foreach (Clue c in book.Diagnosis.Clues) if (c.Exe != null && (g.Path != null && g.Path.EndsWith("\\" + c.Exe, StringComparison.OrdinalIgnoreCase) || c.Title == g.Name + Lang.T(" fechou ao abrir"))) return c; return null; }
        void Stuck_()
        {
            StackPanel to = Get<StackPanel>("StuckBox"); Stuck k = null; if (game != null && config.Has("pc"))
            {
                GameInfo g = Of(game); Clue c = Closed_(g); bool fell = c != null, swapped = fell && c.Kind == "info"; Swap_ later, now = Crash.InForce(book.Crashes, example ? Today : DateTime.Now, out later); string brand = now == null ? null : Crash.Brand(now.Maker); if (brand != null) now = book.Crashes.Now.Find(delegate(Swap_ x) { return Crash.Brand(x.Maker) == brand; }) ?? now; string here = now == null ? null : now.Version; DriverNews n = null; bool wait = false;
                if (brand == "NVIDIA") { if (example) { if (news == null) news = SampleNews(); } else { NewsAlone_(); DateTime since; here = Changes.Driver(out since) ?? Changes.Short(here); } if (example) here = Changes.Short(here); n = news; wait = asking; }
                else if (brand == "AMD" && !example) { if (!radeonRead) { radeonRead = true; adrenalin = Stuck.Adrenalin(); string v = Unasked.Last(Unasked.Get(Folder, "radeon"), DateTime.Now); if (v != null) radeon = new DriverNews { Version = v }; } if (fell && !radeonBusy && Alone_("radeon", 24)) AskRadeon_(); here = adrenalin ?? here; n = radeon; wait = radeonBusy; }
                k = Stuck.Of(g.Name, brand, here, now == null ? null : now.Date, n, fell, swapped, wait);
            }
            string key = k == null ? "" : game + k.State + k.Title + k.Text + k.Here + k.There; if (key == stuckDrawn) return; stuckDrawn = key; to.Children.Clear(); if (k == null) return;
            Grid all = new Grid(); all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) }); all.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 0, 24, 0); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Large_(k.Title, 22); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); TextBlock m = Small(k.Text); m.FontSize = 14; m.LineHeight = 21; m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(0, 5, 0, 0); AutomationProperties.SetLiveSetting(m, AutomationLiveSetting.Polite); s.Children.Add(m);
            string page_ = k.Page; List<UIElement> ways = new List<UIElement>(); Action open = delegate { if (!example) Open(page_); }; bool nv = k.Brand == "NVIDIA"; Button go = k.State == "newer" || k.State == "none" && k.Brand == "Intel" ? Strong_(Lang.T("Abrir na ") + k.Brand, open) : Act(Lang.T("Abrir na ") + k.Brand, open); go.IsEnabled = page_ != null; ways.Add(go); if ((k.State == "failed" || k.State == "none") && k.Brand != "Intel") ways.Add(Act(k.State == "failed" ? Lang.T("Tentar de novo") : Lang.T("Procurar"), delegate { if (example) return; if (nv) { if (!asking) AskNews(false); } else AskRadeon_(); Stuck_(); })); WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 14, 0, 0); foreach (Button b in ways) { b.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(b); } s.Children.Add(row); TextBlock never = Small(Lang.T("O Box Box nunca instala driver sozinho.")); never.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(never); all.Children.Add(s);
            StackPanel two = new StackPanel(); two.VerticalAlignment = VerticalAlignment.Center; Action<string, string, string, bool> put = delegate(string head, string version, string date, bool strong) { TextBlock h = Small(head); TextBlock v = Large_(version, version.Length > 10 ? 22 : 30); if (!strong) v.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); h.Margin = new Thickness(0, two.Children.Count == 0 ? 0 : 12, 0, 1); two.Children.Add(h); two.Children.Add(v); if (date != null) two.Children.Add(Small(date)); AutomationProperties.SetName(v, head + ": " + version); };
            DateTime made; string born = DateTime.TryParseExact(k.HereDate ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out made) ? Lang.T("De ") + made.ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture) : null; put(Lang.T("Driver instalado"), k.Here, born, k.State != "newer"); put(Lang.T("O mais novo da ") + k.Brand, k.There ?? "–", k.ThereDate == null ? k.State == "asking" ? Lang.T("Perguntando") : null : Lang.T("De ") + Dated_(k.ThereDate), k.State == "newer"); Grid.SetColumn(two, 1); all.Children.Add(two);
            Border box = Slab_(all); box.Padding = new Thickness(24, 20, 24, 20); box.Margin = new Thickness(0, 0, 0, 18); to.Children.Add(box);
        }
    }
}
