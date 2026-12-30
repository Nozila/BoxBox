using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// What is known about one game besides playing it: what it is, when it came out, the news of its updates and its price. What Steam left on
    /// this disk comes first; the public page is only asked when the person opens this part, and the answer is kept.
    public sealed class Folio
    {
        public sealed class Item { public string Title { get; set; } public string Text { get; set; } public string Link { get; set; } public string Time { get; set; } public bool Patch { get; set; } }
        public string App { get; set; } public string Time { get; set; } public string Text { get; set; } public string Maker { get; set; } public string Seller { get; set; } public string Kinds { get; set; } public string Out { get; set; } public string Price { get; set; } public string Before { get; set; } public int Cut { get; set; } public bool Free { get; set; } public bool Soon { get; set; } public string Cover { get; set; } public List<Item> News { get; set; } public Folio() { News = new List<Item>(); }
        internal bool Old(DateTime now) { DateTime t = Store.Time(Time); return t == DateTime.MinValue || t > now || (now - t).TotalHours >= 12; }
        internal static string Words(string s, int most) { s = Regex.Replace(Regex.Replace(s ?? "", @"\{STEAM_CLAN_IMAGE\}\S*|\[/?[a-z0-9*]+(?:=[^\]]*)?\]|<[^>]*>|https?://\S+", " ", RegexOptions.IgnoreCase), @"\s+", " "); s = Regex.Replace(WebUtility.HtmlDecode(s), @"[\p{C}\s]+", " ").Trim(' ', '-'); if (s.Length <= most) return s; int cut = s.LastIndexOf(' ', most); return s.Substring(0, cut > most / 2 ? cut : most).TrimEnd(',', '.', ' ', ';') + "…"; }
        internal static string Names(object o, string of) { List<string> l = new List<string>(); foreach (object x in Ai.List(o)) { string s = of == null ? x as string : Ai.Str(x, of); if (!string.IsNullOrEmpty(s) && l.Count < 4) l.Add(Words(s, 40)); } return l.Count == 0 ? null : string.Join(", ", l.ToArray()); }
        /// The public page of the store.
        internal static bool Details(string json, string app, Folio f)
        {
            object d; try { d = Ai.Get(Ai.Js().DeserializeObject(json), app); } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } if (!(Ai.Get(d, "success") is bool) || !(bool)Ai.Get(d, "success")) return false; d = Ai.Get(d, "data"); f.Text = Words(Ai.Str(d, "short_description"), 420); f.Maker = Names(Ai.Get(d, "developers"), null); f.Seller = Names(Ai.Get(d, "publishers"), null); f.Kinds = Names(Ai.Get(d, "genres"), "description");
            object r = Ai.Get(d, "release_date"), p = Ai.Get(d, "price_overview"), cut = Ai.Get(p, "discount_percent"); f.Out = Words(Ai.Str(r, "date"), 40); f.Soon = Ai.Get(r, "coming_soon") is bool && (bool)Ai.Get(r, "coming_soon"); f.Free = Ai.Get(d, "is_free") is bool && (bool)Ai.Get(d, "is_free"); f.Price = p == null ? null : Words(Ai.Str(p, "final_formatted"), 30); f.Before = p == null ? null : Words(Ai.Str(p, "initial_formatted"), 30); f.Cut = cut is int ? Math.Max(0, Math.Min(100, (int)cut)) : 0; string pic = Ai.Str(d, "header_image"); f.Cover = Gifts.Fine(pic) ? pic : null; return true;
        }
        internal static bool Told(string json, string app, Folio f)
        {
            object n; try { n = Ai.Get(Ai.Js().DeserializeObject(json), "appnews"); } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } if (n == null) return false; List<Item> l = new List<Item>(); foreach (object x in Ai.List(Ai.Get(n, "newsitems")))
            {
                string id = Ai.Str(x, "gid"), t = Words(Ai.Str(x, "title"), 110); long when; if (t == "" || !Regex.IsMatch(id, @"^\d{1,20}$") || !long.TryParse(Convert.ToString(Ai.Get(x, "date"), CultureInfo.InvariantCulture), out when) || when <= 0 || when > 4102444800L || l.Count >= 6) continue; bool patch = Array.IndexOf(Ai.List(Ai.Get(x, "tags")), "patchnotes") >= 0; string body = Words(Ai.Str(x, "contents"), 260); if (body.StartsWith(t)) body = body.Substring(t.Length).TrimStart(' ', '.', ':', '-');
                l.Add(new Item { Title = t, Text = body, Patch = patch, Link = "https://store.steampowered.com/news/app/" + app + "/view/" + id, Time = Store.Stamp(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(when).ToLocalTime()) });
            } f.News = l; return true;
        }
        static string Near(string folder, string app, string kind) { return Path.Combine(folder, "fichas", app + kind); } static bool Good(string app) { return Regex.IsMatch(app ?? "", @"^\d{1,10}$"); }
        public static Folio Read(string folder, string app) { if (folder == null || !Good(app)) return null; try { string f = Near(folder, app, ".json"); if (!File.Exists(f)) return null; Folio x = Ai.Js().Deserialize<Folio>(File.ReadAllText(f)); if (x == null || x.App != app) return null; x.News = x.News ?? new List<Item>(); x.News.RemoveAll(delegate(Item i) { return i == null || i.Title == null || i.Link == null || !Gifts.Good(i.Link); }); return x; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        internal static string Land { get { try { string s = RegionInfo.CurrentRegion.TwoLetterISORegionName.ToLowerInvariant(); return Regex.IsMatch(s, "^[a-z]{2}$") ? s : "us"; } catch (ArgumentException) { return "us"; } } } internal static string Speech { get { return Lang.En ? "english" : "brazilian"; } }
        /// Two questions with the number of the game and nothing else. What does not answer keeps what was there.
        public static Folio Fresh(string folder, string app, Func<string, string> ask, DateTime now)
        {
            if (!Good(app)) return null; Folio f = Read(folder, app) ?? new Folio { App = app }; bool any = false; try { any = Details(ask("https://store.steampowered.com/api/appdetails?appids=" + app + "&cc=" + Land + "&l=" + Speech), app, f); } catch (InvalidOperationException) { } try { any |= Told(ask("https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=" + app + "&count=6&maxlength=400&feeds=steam_community_announcements"), app, f); } catch (InvalidOperationException) { }
            if (!any) return null; f.Time = Store.Stamp(now); if (folder != null) { try { Directory.CreateDirectory(Path.Combine(folder, "fichas")); Store.Write(Near(folder, app, ".json"), Ai.Js().Serialize(f)); if (f.Cover != null && Picture(app) == null && !File.Exists(Near(folder, app, ".jpg"))) { byte[] b = Gifts.Image(f.Cover); if (b != null) File.WriteAllBytes(Near(folder, app, ".jpg"), b); } } catch (IOException) { } catch (UnauthorizedAccessException) { } } return f;
        }
        /// The tall picture Steam already has on this disk.
        internal static string Picture(string app) { string s = Library.SteamFolder(); if (s == null || !Good(app)) return null; try { string d = Path.Combine(s, @"appcache\librarycache\" + app); if (Directory.Exists(d)) foreach (string n in new string[] { "library_600x900.jpg", "library_capsule.jpg", "library_header.jpg", "header.jpg" }) foreach (string f in Directory.GetFiles(d, n, SearchOption.AllDirectories)) return f; } catch (IOException) { } catch (UnauthorizedAccessException) { } return null; }
        internal static string Cover_(string folder, string app) { string s = Picture(app); if (s != null || folder == null || !Good(app)) return s; s = Near(folder, app, ".jpg"); return File.Exists(s) ? s : null; }
    }

    /// The achievements of one game for one account, as Steam left them on this disk.
    public sealed class Feats
    {
        public sealed class One { public string Name, Text; public double Rare; public DateTime When; }
        public string Who; public int Got, Total; public readonly List<One> Last = new List<One>(), Next = new List<One>();
        static double D(object o) { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static One Of(object x) { One o = new One { Name = Ai.Str(x, "strName"), Text = Ai.Str(x, "strDescription"), Rare = D(Ai.Get(x, "flAchieved")) }; double t = D(Ai.Get(x, "rtUnlocked")); if (t > 0 && t < 4102444800.0) o.When = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t).ToLocalTime(); return o; }
        internal static Feats Parse(string json, string who)
        {
            try
            {
                foreach (object pair in Ai.List(Ai.Js().DeserializeObject(json))) { object[] p = Ai.List(pair); if (p.Length < 2 || !"achievements".Equals(p[0])) continue; object d = Ai.Get(p[1], "data"); Feats f = new Feats { Who = who, Got = (int)D(Ai.Get(d, "nAchieved")), Total = (int)D(Ai.Get(d, "nTotal")) }; if (f.Total <= 0 || f.Got < 0 || f.Got > f.Total) return null; foreach (string k in new string[] { "vecHighlight", "vecAchievedHidden" }) foreach (object x in Ai.List(Ai.Get(d, k))) { One o = Of(x); if (o.Name != "" && o.When > DateTime.MinValue) f.Last.Add(o); } foreach (object x in Ai.List(Ai.Get(d, "vecUnachieved"))) { One o = Of(x); if (o.Name != "" && !(Ai.Get(x, "bHidden") is bool && (bool)Ai.Get(x, "bHidden"))) f.Next.Add(o); }
                    f.Last.Sort(delegate(One a, One b) { return b.When.CompareTo(a.When); }); f.Next.Sort(delegate(One a, One b) { return b.Rare.CompareTo(a.Rare); }); return f; }
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (InvalidCastException) { } catch (OverflowException) { } return null;
        }
        /// One for each account that has it. Steam only writes the file when the page of the game was opened in it once.
        public static List<Feats> All(string app)
        {
            List<Feats> l = new List<Feats>(); string s = Library.SteamFolder(); if (s == null || !Regex.IsMatch(app ?? "", @"^\d{1,10}$")) return l; List<string[]> who = Depot.Accounts(); try { string users = Path.Combine(s, "userdata"); if (Directory.Exists(users)) foreach (string u in Directory.GetDirectories(users)) { string f = Path.Combine(u, @"config\librarycache\" + app + ".json"), id = Path.GetFileName(u); ulong n; if (!File.Exists(f) || !ulong.TryParse(id, out n)) continue; string[] me = who.Find(delegate(string[] w) { return w[2] == (n + 76561197960265728UL).ToString(); }); Feats x = Parse(File.ReadAllText(f), me == null ? Lang.T("Conta ") + id : me[0]); if (x != null) l.Add(x); } } catch (IOException) { } catch (UnauthorizedAccessException) { } l.Sort(delegate(Feats a, Feats b) { return b.Got.CompareTo(a.Got); }); return l;
        }
    }

    /// The part "Sobre" of the page of a game.
    sealed partial class Ui
    {
        string aboutOf; Folio about; List<Feats> feats; Build aboutBuild; bool aboutBusy, aboutSilent; string aboutPic; List<string> aboutPlaces;
        void About_()
        {
            StackPanel to = Get<StackPanel>("GameAbout"); if (game == null) return; GameInfo g = Of(game); string app = sampleOutside ? null : g.App ?? (example ? null : Library.SteamApp(g.Name)), at = game; if (app != null && !Regex.IsMatch(app, @"^\d{1,10}$")) app = null; if (aboutOf != game) { aboutOf = game; about = null; feats = null; aboutBuild = null; aboutPic = null; aboutSilent = false; aboutPlaces = null; if (example) SampleFolio(); else if (app != null) Study(app, at); else feats = new List<Feats>(); }
            to.Children.Clear(); if (app == null) { Foreign_(to, g); Saves_(to, g); Others_(to, g); return; }
            bool more = about != null, disk = aboutBuild != null; Part_(to, Lang.T("Sobre"), aboutBusy ? Lang.T("Atualizando") : more ? Lang.T("Visto ") + Clock.When(Store.Time(about.Time), Moment_) : null, delegate(StackPanel s)
            {
                DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 10, 0, 6); if (aboutPic != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 300; i.UriSource = new Uri(aboutPic); i.EndInit(); i.Freeze(); bool tall = i.PixelHeight > i.PixelWidth; Border b = new Border(); b.CornerRadius = new CornerRadius(10); b.Width = tall ? 124 : 230; b.Height = b.Width * i.PixelHeight / i.PixelWidth; b.Background = Filled(i); b.VerticalAlignment = VerticalAlignment.Top; b.Margin = new Thickness(0, 0, 22, 0); DockPanel.SetDock(b, Dock.Left); d.Children.Add(b); } catch (Exception) { } // a broken picture only costs the picture
                StackPanel p = new StackPanel(); if (more && !string.IsNullOrEmpty(about.Text)) { TextBlock t = new TextBlock(); t.Text = about.Text; t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 21; t.Margin = new Thickness(0, 0, 0, 12); p.Children.Add(t); }
                List<string[]> facts = new List<string[]>(); string date = more && !string.IsNullOrEmpty(about.Out) ? about.Out : disk && aboutBuild.Released > DateTime.MinValue ? aboutBuild.Released.ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture) : null; if (date != null) facts.Add(new string[] { more && about.Soon ? Lang.T("Sai em") : Lang.T("Saiu em"), date }); if (more && about.Maker != null) facts.Add(new string[] { Lang.T("Estúdio"), about.Maker }); if (more && about.Seller != null && about.Seller != about.Maker) facts.Add(new string[] { Lang.T("Editora"), about.Seller }); if (more && about.Kinds != null) facts.Add(new string[] { Lang.T("Gênero"), about.Kinds }); if (disk && aboutBuild.Liked > 0) facts.Add(new string[] { Lang.T("Avaliações na Steam"), aboutBuild.Liked + Lang.T("% positivas") }); if (disk && aboutBuild.Critics > 0) facts.Add(new string[] { "Metacritic", aboutBuild.Critics.ToString() }); if (disk && aboutBuild.When > DateTime.MinValue) facts.Add(new string[] { Lang.T("Última atualização"), aboutBuild.When.ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture) }); if (more && about.Price != null) facts.Add(new string[] { Lang.T("Preço agora"), about.Price + (about.Cut > 0 ? ", " + about.Cut + Lang.T("% a menos que ") + about.Before : "") }); else if (more && about.Free) facts.Add(new string[] { Lang.T("Preço agora"), Lang.T("Gratuito") });
                foreach (string[] f in facts) { DockPanel r = new DockPanel(); r.Margin = new Thickness(0, 3, 0, 3); TextBlock a = Small(f[0]); a.Width = 170; r.Children.Add(a); TextBlock v = new TextBlock(); v.Text = f[1]; v.TextWrapping = TextWrapping.Wrap; r.Children.Add(v); p.Children.Add(r); } if (facts.Count == 0 && !more) p.Children.Add(aboutBusy ? Reading_(Lang.T("Lendo a ficha do jogo"), Lang.T("Lendo o que a Steam publica sobre este jogo.")) : Failed_(Lang.T("A Steam não respondeu"), Lang.T("Não havia cópia guardada da ficha deste jogo. Confira a internet e tente de novo."), Retry_(delegate { Study(app, at); About_(); }))); else if (aboutSilent) p.Children.Add(Small(Lang.T("A Steam não respondeu agora. Isto é da última vez."))); d.Children.Add(p); s.Children.Add(d);
            });
            if (!OnDisk_(game)) Install_(to, g, app); Saves_(to, g); if (feats != null) foreach (Feats f in feats) Feats_(to, f); Trophy_(to, g, app); if (feats != null && feats.Count == 0 && !example) { TextBlock t = Small(Lang.T("Conquistas: a Steam só as guarda neste disco depois que a página do jogo é aberta nela uma vez.")); t.Margin = new Thickness(4, 14, 0, 0); to.Children.Add(t); } else if (feats == null && !aboutBusy && !example) { TextBlock t = Note_(Lang.T("Não consegui ler as conquistas guardadas neste disco."), "Hot"); t.Margin = new Thickness(4, 14, 0, 0); to.Children.Add(t); }
            if (more && about.News.Count > 0) Part_(to, Lang.T("Notícias e atualizações"), null, delegate(StackPanel s) { foreach (Folio.Item n in about.News) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(News_(n)); } }); else if (more) Part_(to, Lang.T("Notícias e atualizações"), null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE789", Lang.T("Nenhuma notícia deste jogo"), Lang.T("O estúdio não publicou nada na Steam. Se publicar, aparece aqui."))); }); Others_(to, g);
        }
        void Study(string app, string at)
        {
            string folder = Folder; aboutBusy = true; ThreadPool.QueueUserWorkItem(delegate { Folio f = null; List<Feats> l = new List<Feats>(); Build b = null; string pic = null; List<string> places = new List<string>(); try { f = Folio.Read(folder, app); l = Feats.All(app); b = Depot.OnDisk(app); pic = Folio.Cover_(folder, app); string s = Library.SteamFolder(); if (s != null) places = Installed.Libraries(s); } catch (Exception) { l = null; /* not read, which is not the same as having none */ } bool ask = f == null || f.Old(DateTime.Now); Show_(at, f, l, b, pic, places, ask, false); if (!ask) return; Folio x = null; try { x = Folio.Fresh(folder, app, Gifts.Ask, DateTime.Now); } catch (Exception) { } Show_(at, x ?? f, l, b, Folio.Cover_(folder, app), places, false, x == null); });
        }
        void Show_(string at, Folio f, List<Feats> l, Build b, string pic, List<string> places, bool busy, bool silent) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (aboutOf != at) return; about = f; feats = l; aboutBuild = b; aboutPic = pic; aboutPlaces = places; aboutBusy = busy; aboutSilent = silent; if (page == "games" && game == at && Get<StackPanel>("GameAbout").Visibility == Visibility.Visible) About_(); })); }
        FrameworkElement News_(Folio.Item n)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 2, -10, 2); StackPanel p = new StackPanel(); DockPanel top = new DockPanel(); TextBlock w = Small((n.Patch ? Lang.T("Atualização") + ", " : "") + Store.Time(n.Time).ToString(Lang.F("dd/MM/yyyy"), Lang.Culture)); w.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(w, Dock.Right); top.Children.Add(w); TextBlock t = new TextBlock(); t.Text = n.Title; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; top.Children.Add(t); p.Children.Add(top); if (!string.IsNullOrEmpty(n.Text)) { TextBlock x = Small(n.Text); x.LineHeight = 19; x.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(x); } b.Content = p; b.ToolTip = Lang.T("Abrir no navegador"); AutomationProperties.SetName(b, n.Title); b.Click += delegate { if (Gifts.Good(n.Link)) Open(n.Link); }; return b;
        }
        void Feats_(StackPanel to, Feats f)
        {
            Part_(to, Lang.T("Conquistas"), f.Who, delegate(StackPanel s)
            {
                DockPanel top = new DockPanel(); top.Margin = new Thickness(0, 10, 0, 0); TextBlock pc = new TextBlock(); pc.Text = f.Got * 100 / f.Total + "%"; pc.FontWeight = FontWeights.SemiBold; DockPanel.SetDock(pc, Dock.Right); top.Children.Add(pc); TextBlock n = new TextBlock(); n.Text = f.Got + Lang.T(" de ") + f.Total; n.FontWeight = FontWeights.SemiBold; top.Children.Add(n); s.Children.Add(top); Meter m = new Meter(); m.Height = 6; m.Set(f.Got / (double)f.Total, "Accent"); m.Margin = new Thickness(0, 9, 0, 12); s.Children.Add(m);
                Grid two = new Grid(); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions[1].Width = new GridLength(28); two.ColumnDefinitions.Add(new ColumnDefinition()); int col = 0; foreach (bool last_ in new bool[] { true, false }) { List<Feats.One> l = last_ ? f.Last : f.Next; if (l.Count == 0) continue; StackPanel p = new StackPanel(); p.Children.Add(Small(last_ ? Lang.T("As últimas") : Lang.T("As mais comuns que faltam"))); for (int i = 0; i < l.Count && i < 4; i++) { Feats.One o = l[i]; StackPanel q = new StackPanel(); q.Margin = new Thickness(0, 9, 0, 0); TextBlock a = new TextBlock(); a.Text = o.Name; a.FontWeight = FontWeights.SemiBold; a.TextTrimming = TextTrimming.CharacterEllipsis; q.Children.Add(a); string more = (last_ ? o.When.ToString(Lang.F("dd/MM/yyyy"), Lang.Culture) + ", " : "") + (o.Rare > 0 ? o.Rare.ToString("0.0", Br) + Lang.T("% dos jogadores têm") : ""); q.Children.Add(Small((o.Text == "" ? "" : o.Text.TrimEnd('.') + ". ") + Talk.Upper(more.TrimEnd(',', ' ')))); p.Children.Add(q); } Grid.SetColumn(p, col); col += 2; two.Children.Add(p); } if (col > 0) s.Children.Add(two);
            });
        }
        /// One that is not here: how big it is, and where it can go without opening the store.
        void Install_(StackPanel to, GameInfo g, string app)
        {
            Build b = aboutBuild; if (b == null || b.Size <= 0) return; Part_(to, Lang.T("Para instalar"), null, delegate(StackPanel s)
            {
                Depot.Work w = example ? new Depot.Work { Proven = "ana" } : Depot.Read(); bool direct = b.Folder != null && w.Proven != null && (example || Depot.Here && !Loads.Open); TextBlock t = Small(Lang.T("Ocupa cerca de ") + Drawer.Size(b.Size) + (b.Get > 0 ? Lang.T(" e baixa ") + Drawer.Size(b.Get) : "") + ". " + (direct ? Lang.T("Escolha o disco para baixar por aqui.") : Lang.T("Com o SteamCMD, em Downloads, e a Steam fechada, baixo por aqui e você escolhe o disco."))); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); WrapPanel row = new WrapPanel(); if (direct && aboutPlaces != null) foreach (string l in aboutPlaces) { string lib = l; if (l.Length < 2 || l[1] != ':') continue; long[] room = example ? new long[] { 412L << 30, 931L << 30 } : Loads.Disk(l.Substring(0, 2)); if (room == null) continue; Button c = Chip(Lang.T("Baixar em ") + l.Substring(0, 2).ToUpperInvariant() + ", " + Drawer.Size(room[0]) + Lang.T(" livres"), delegate { if (example) return; Work_(delegate { return Depot.Bring(app, g.Name, lib, b.Folder, true, false); }); Page("loads"); }); c.IsEnabled = room[0] > b.Size + (1L << 30); if (!c.IsEnabled) c.ToolTip = Lang.T("O jogo não cabe."); row.Children.Add(c); } else row.Children.Add(Chip(Lang.T("Ver em Downloads"), delegate { if (!example) Page("loads"); })); s.Children.Add(row);
            });
        }
        void SampleFolio()
        {
            Only(); string name = Of(game).Name; bool moon = name == "Lua Torta"; /* no other game gets a story that is not its own */ about = new Folio { App = "9999991", Time = Store.Stamp(Moment_.AddMinutes(-40)), Text = moon ? Lang.T("Uma lua que não para no lugar, uma cidade que gira com ela e alguém que precisa consertar as duas antes do amanhecer.") : Lang.T("Aqui fica a descrição que a loja dá para este jogo."), Maker = moon ? "Estúdio Torto" : Lang.T("Estúdio de exemplo"), Kinds = Lang.T("Aventura"), Out = new DateTime(2023, 8, 11).ToString(Lang.F("dd/MM/yyyy"), Lang.Culture), Price = "R$ 36,99", Before = "R$ 73,99", Cut = 50 }; about.News.Add(new Folio.Item { Title = moon ? Lang.T("Versão 1.4: o bairro das marés") : Lang.T("Versão 1.4"), Text = moon ? Lang.T("Uma região nova, menos espera ao carregar e o conserto do elevador que parava.") : Lang.T("Menos espera ao carregar e consertos."), Link = "https://store.steampowered.com/news/", Time = "2026-11-18 14:00:00", Patch = true }); about.News.Add(new Folio.Item { Title = Lang.T("Trilha sonora já disponível"), Text = "", Link = "https://store.steampowered.com/news/", Time = "2026-10-02 14:00:00" });
            aboutBuild = new Build { Size = 61L << 30, Get = 42L << 30, Folder = name, Liked = 91, When = new DateTime(2026, 11, 18) }; aboutPlaces = new List<string> { @"C:\Steam", @"D:\Steam" }; Feats f = new Feats { Who = "Ana", Got = 18, Total = 42 }; foreach (string n in new string[] { Lang.T("Primeira volta"), Lang.T("Maré alta") }) f.Last.Add(new Feats.One { Name = n, Text = "", Rare = 62.5 - f.Last.Count * 20, When = new DateTime(2026, 11, 20 - f.Last.Count) }); foreach (string n in new string[] { Lang.T("Sem perder o chão"), Lang.T("Relojoeiro") }) f.Next.Add(new Feats.One { Name = n, Text = "", Rare = 31.5 - f.Next.Count * 9 }); feats = new List<Feats> { f };
        }
    }
}
