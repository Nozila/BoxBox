using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BoxBox
{
    /// Who is online and in which game, by the public page of friends of Steam. Nobody signs in: the page only answers for a profile that lets
    /// anybody see it, and only the number of the account goes. The names stay in the memory of the window and are never written to the disk.
    public sealed class Pals
    {
        /// State: "play" in a game, "on", "off".
        public sealed class One { public string Id, Name, State, Game, Face; }
        public const string Name = "amigos.json"; const int Most = 2000;
        public List<One> List = new List<One>(); public DateTime Time; public string Account;
        static string Text(string s) { s = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(s ?? "", "<[^>]*>", " ")), @"[\p{C}\s]+", " ").Trim(); return s.Length > 80 ? s.Substring(0, 80) : s; }
        /// null when the page is not a list of friends: a closed profile, or something else in its place.
        internal static List<One> Parse(string html)
        {
            MatchCollection all = Regex.Matches(html ?? "", "class=\"selectable friend_block_v2 persona ([a-z-]+)[^\"]*\"[^>]*?data-steamid=\"(\\d{17})\""); if (all.Count == 0) return Regex.IsMatch(html ?? "", "id=\"friends_list\"|class=\"friends_list_ctn\"|class=\"[^\"]*profile_friends[^\"]*\"") && !Regex.IsMatch(html, "profile_private_info") ? new List<One>() : null;
            List<One> l = new List<One>(); for (int i = 0; i < all.Count && l.Count < Most; i++)
            {
                int from = all[i].Index, to = i + 1 < all.Count ? all[i + 1].Index : Math.Min(html.Length, from + 4000); string b = html.Substring(from, to - from), kind = all[i].Groups[1].Value; Match n = Regex.Match(b, "class=\"friend_block_content\">(.*?)<br", RegexOptions.Singleline), g = Regex.Match(b, "class=\"friend_game_link\">(.*?)</span>", RegexOptions.Singleline), f = Regex.Match(b, "<img src=\"(https://[^\"]+)\""); string name = Text(n.Groups[1].Value); if (name == "" || l.Exists(delegate(One x) { return x.Id == all[i].Groups[2].Value; })) continue;
                l.Add(new One { Id = all[i].Groups[2].Value, Name = name, State = kind == "in-game" ? "play" : kind == "online" ? "on" : "off", Game = kind == "in-game" && g.Success ? Library.Clean(Text(g.Groups[1].Value)) : null, Face = f.Success && Gifts.Fine(f.Groups[1].Value) ? f.Groups[1].Value : null });
            }
            l.Sort(delegate(One a, One b) { int x = "play on off".IndexOf(a.State, StringComparison.Ordinal).CompareTo("play on off".IndexOf(b.State, StringComparison.Ordinal)); return x != 0 ? x : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        internal static string Closed { get { return Lang.T("A Steam não mostra os amigos desta conta para quem está de fora. Em Privacidade, na Steam, a lista de amigos precisa estar pública."); } }
        internal static bool Good(string account) { return Regex.IsMatch(account ?? "", @"^7656\d{13}$"); }
        /// null, and why, when it did not work.
        public static Pals Fresh(string account, Func<string, string> ask, DateTime now, out string why)
        {
            why = null; if (!Good(account)) { why = Lang.T("Não achei essa conta."); return null; } try { List<One> l = Parse(ask("https://steamcommunity.com/profiles/" + account + "/friends/?l=" + Folio.Speech)); if (l == null) { why = Closed; return null; } return new Pals { Account = account, Time = now, List = l }; } catch (InvalidOperationException) { why = Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); return null; }
        }
        /// Which account the person chose to look at. Nothing about the friends is kept.
        public static string Chosen(string folder) { try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) { string a = Ai.Str(Ai.Js().DeserializeObject(File.ReadAllText(f)), "Account"); return Good(a) ? a : null; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        /// False when the choice was not kept.
        public static bool Choose(string folder, string account) { try { string f = Path.Combine(folder, Name); if (account == null) File.Delete(f); else if (Good(account)) return Store.Write(f, Ai.Js().Serialize(Ai.Map("Account", account))); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        internal List<One> Of(string state) { return List.FindAll(delegate(One x) { return x.State == state; }); }
        internal static string Door(One x) { return Good(x.Id) ? "steam://friends/message/" + x.Id : null; }

        /// The answer of the conversation: who is online, or what one of them is playing.
        internal string Say(string who)
        {
            if (!string.IsNullOrEmpty(who)) { string want = " " + string.Join(" ", Talk.Words(who).ToArray()) + " "; List<One> l = List.FindAll(delegate(One x) { return (" " + string.Join(" ", Talk.Words(x.Name).ToArray()) + " ").Contains(want); }); if (l.Count == 0) return Lang.T("Não achei esse nome na sua lista de amigos da Steam: ") + who + "."; List<string> s = new List<string>(); for (int i = 0; i < l.Count && i < 3; i++) s.Add(l[i].Name + (l[i].State == "play" ? l[i].Game == null ? Lang.T(" está em um jogo") : Lang.T(" está jogando ") + l[i].Game : l[i].State == "on" ? Lang.T(" está online, fora de jogo") : Lang.T(" está offline"))); return string.Join(". ", s.ToArray()) + "."; }
            List<One> play = Of("play"), on = Of("on"); if (play.Count + on.Count == 0) return List.Count == 0 ? Lang.T("A lista de amigos desta conta está vazia.") : Lang.T("Nenhum amigo online na Steam agora."); List<string> a = new List<string>(); foreach (One x in play) if (a.Count < 6) a.Add(x.Name + (x.Game == null ? "" : ", " + x.Game)); string r = play.Count == 0 ? Lang.T("Ninguém em jogo") : Lang.T("Jogando agora: ") + string.Join("; ", a.ToArray()) + (play.Count > a.Count ? Lang.T(" e mais ") + (play.Count - a.Count) : ""); return r + ". " + (on.Count == 0 ? "" : Lang.T("Online: ") + Talk.List(on.ConvertAll<string>(delegate(One x) { return x.Name; }).GetRange(0, Math.Min(6, on.Count))) + (on.Count > 6 ? Lang.T(" e mais ") + (on.Count - 6) : "") + ".");
        }
        public static string Answer(string folder, string who, DateTime now) { string a = Chosen(folder), why; if (a == null) return Lang.T("Ainda não sei de qual conta olhar. Em Jogos, Amigos, escolha a conta da Steam."); Pals p = Fresh(a, Gifts.Ask, now, out why); return p == null ? why : p.Say(who).Trim(); }
    }

    public static partial class Brain
    {
        /// "quem está online?", "o que o Leo está jogando?". null when it is not about friends.
        internal static Reply Friends(string text, string all, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:(?:quem|quais amigos|que amigos|algum amigo|tem (?:algum )?(?:amigo|alguem)|quantos amigos) (?:(?:meus?|dos meus amigos) )?(?:(?:ta|esta|tao|estao|tem) )?(?:online|jogando)(?: agora| na steam| dos meus amigos)*|(?:meus )?amigos online(?: na steam)?|(?:meus|lista de) amigos (?:da|na) steam) $")) return Slow(Lang.T("Perguntando à Steam…"), delegate { return Pals.Answer(Drawer.Folder, null, a.Now); });
            Match m = Regex.Match(all, "^ (?:(?:o que|oq|que jogo) (?:o |a )?(.+?) (?:ta|esta) jogando(?: agora)?|(?:o |a )?(.+?) (?:ta|esta) (?:online|jogando)(?: na steam| agora)+) $"); if (!m.Success) return null; string who = m.Groups[1].Value + m.Groups[2].Value; if (Talk.In(who.Split(' ')[0], "eu voce vc ele ela alguem quem gente jogo meu minha o a que isso internet pc computador servidor") || who.Split(' ').Length > 4 || Pals.Chosen(Drawer.Folder) == null) return null; return Slow(Lang.T("Perguntando à Steam…"), delegate { return Pals.Answer(Drawer.Folder, who, a.Now); });
        }
    }

    /// Jogos, Amigos: around each game that is being played, who is in it. One click on anybody opens the conversation in Steam.
    sealed partial class Ui
    {
        Pals pals; string palAccount, palNote, shownPals; bool palBusy, allPals, everyOn; List<string[]> palWho; DispatcherTimer palTimer; readonly Dictionary<string, ImageSource> faces = new Dictionary<string, ImageSource>(); readonly Dictionary<string, string> palWas = new Dictionary<string, string>(); // palWas: what each one was doing in the last drawing, so that only who changed moves
        void ReadPals()
        {
            if (example || palBusy || palAccount == null) return; palBusy = true; string id = palAccount; ThreadPool.QueueUserWorkItem(delegate { string why = null; Pals p = null; try { p = Pals.Fresh(id, Gifts.Ask, DateTime.Now, out why); } catch (Exception e) { why = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { palBusy = false; if (id != palAccount) { ReadPals(); return; } if (p != null) { pals = p; int near = 0; if (p.List != null) foreach (Pals.One o in p.List) if (o.State != "off" && near++ < 24) Face_(o.Face); } /* the pictures come with the names, and not only when somebody opens the menu */ palNote = why; shownPals = null; if (page == "friends") Pals_(); })); });
        }
        void LookAt_(string id) { if (example) return; palAccount = id; palNote = null; pals = null; palWas.Clear(); allPals = everyOn = false; Saved_(Pals.Choose(Folder, id)); shownPals = null; ReadPals(); Pals_(); }
        void Pals_()
        {
            if (palWho == null) { palWho = example ? staged_ == "semconta" ? new List<string[]>() : new List<string[]> { new string[] { "Ana", "ana", "76561197960265729" }, new string[] { "Leo", "leo", "76561197960265730" } } : Depot.Accounts(); palAccount = example ? staged_ == "conta" || staged_ == "semconta" ? null : "76561197960265729" : Pals.Chosen(Folder); if (example && palAccount != null && staged_ != "lendo" && staged_ != "falha") pals = staged_ == "" ? SamplePals() : SamplePals(staged_); if (example && staged_ == "falha") palNote = Pals.Closed; }
            if (!example && palAccount == null && palWho.Count == 1 && Unasked.On(Folder) && Unasked.Get(Folder, "amigos").Data != "nao") { palAccount = palWho[0][2]; Saved_(Pals.Choose(Folder, palAccount)); ReadPals(); } /* one account only: there is nothing to choose */
            if (!example && (palTimer == null || !palTimer.IsEnabled)) { if (palTimer == null) { palTimer = new DispatcherTimer(); palTimer.Interval = TimeSpan.FromSeconds(90); palTimer.Tick += delegate { if (page != "friends") { palTimer.Stop(); return; } if (Window.IsVisible && Window.WindowState != WindowState.Minimized) ReadPals(); }; } palTimer.Start(); ReadPals(); }
            bool here = pals != null && pals.Account == palAccount; int pics = 0; foreach (ImageSource f in faces.Values) if (f != null) pics++; StringBuilder key = new StringBuilder(palAccount + "|" + palNote + "|" + (!here && palBusy) + allPals + everyOn + pics); if (pals != null) foreach (Pals.One x in pals.List) key.Append(x.Id).Append(x.State).Append(x.Game); if (key.ToString() == shownPals) return; shownPals = key.ToString();
            StackPanel to = Get<StackPanel>("FriendsPart"); WrapPanel tools = Get<WrapPanel>("FriendsTools"); Again_(tools, delegate { PalTools(tools); }); Again_(to, delegate { to.Children.Clear(); if (palAccount == null) WhichPal(to); else if (!here) NoPals(to); else Company_(to); });
        }
        /// Whose friends these are, always at the same place: the other account is one click away.
        void PalTools(WrapPanel row)
        {
            row.Children.Clear(); if (palAccount == null) return; if (palWho.Count > 1) foreach (string[] w in palWho) { string id = w[2]; bool on = id == palAccount; Button b = Chip(w[0], delegate { if (id != palAccount) LookAt_(id); }); b.Tag = "pal-" + id; StackPanel face = new StackPanel(); face.Orientation = Orientation.Horizontal; Border small = Portrait_(w[0], null, 22); ((TextBlock)small.Child).FontSize = 11; small.Margin = new Thickness(-4, 0, 7, 0); face.Children.Add(small); TextBlock called = new TextBlock(); called.Text = w[0]; called.VerticalAlignment = VerticalAlignment.Center; face.Children.Add(called); b.Content = face; b.ToolTip = Lang.T("Ver os de ") + w[0]; AutomationProperties.SetName(b, Lang.T("Ver os de ") + w[0]); AutomationProperties.SetItemStatus(b, on ? Lang.T("Selecionada") : ""); if (on) { b.FontWeight = FontWeights.SemiBold; b.SetResourceReference(Control.BackgroundProperty, "Raised"); } row.Children.Add(b); }
            if (row.Children.Count > 0) { Border line = new Border(); line.Width = 1; line.Margin = new Thickness(5, 5, 12, 12); line.SetResourceReference(Border.BackgroundProperty, "CardEdge"); row.Children.Add(line); } /* whose friends on one side, what to do on the other */
            Button stop = Chip(Lang.T("Parar de mostrar"), delegate { if (example) return; Saved_(Pals.Choose(Folder, null)); Unasked.Got(Folder, "amigos", "nao", DateTime.Now); /* with one account only it would choose again */ palAccount = palNote = null; pals = null; shownPals = null; Pals_(); }); stop.ToolTip = Lang.T("Esquece a conta escolhida. Os nomes nunca foram guardados."); row.Children.Add(stop);
        }
        /// Before the first choice: one big button for each account, and what goes out of here when it is touched.
        void WhichPal(StackPanel to)
        {
            Say("FriendsText", Lang.T("Quem está online e em qual jogo, sem abrir a Steam.")); if (palWho.Count == 0) { Put_(to, State_("\uE716", Lang.T("Nenhuma conta da Steam aqui"), Lang.T("Entre uma vez na Steam neste computador. Quando você voltar para cá, eu olho de novo. Uso só o número da conta."))); Others_Pals(to); return; }
            DockPanel all = new DockPanel(); StackPanel what = new StackPanel(); what.Width = 340; what.Margin = new Thickness(30, 0, 0, 0); DockPanel.SetDock(what, Dock.Right); foreach (string[] f in new string[][] { new string[] { Lang.T("Sem senha"), Lang.T("Vai para a Steam só o número da conta.") }, new string[] { Lang.T("Nada guardado"), Lang.T("Os nomes ficam só nesta janela, enquanto ela está aberta.") }, new string[] { Lang.T("Lista pública"), Lang.T("Só funciona quando o perfil deixa qualquer um ver os amigos.") } }) { TextBlock t = Label_(f[0], 14); t.Margin = new Thickness(0, what.Children.Count == 0 ? 2 : 15, 0, 1); what.Children.Add(t); what.Children.Add(Small(f[1])); } all.Children.Add(what);
            StackPanel left = new StackPanel(); TextBlock ask = Large_(Lang.T("De quem são os amigos?"), 28); ask.TextWrapping = TextWrapping.Wrap; left.Children.Add(ask); WrapPanel who = new WrapPanel(); who.Margin = new Thickness(0, 18, 0, -10); foreach (string[] w in palWho) { string id = w[2]; Button b = new Button(); b.Style = (Style)Window.Resources["Leaf"]; b.Width = 226; b.Margin = new Thickness(0, 0, 10, 10); DockPanel d = new DockPanel(); FrameworkElement f = Portrait_(w[0], null, 46); f.Margin = new Thickness(0, 0, 13, 0); d.Children.Add(f); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Label_(w[0], 16)); s.Children.Add(Brief_(Lang.T("Ver os amigos"))); d.Children.Add(s); b.Content = d; AutomationProperties.SetName(b, Lang.T("Ver os de ") + w[0]); b.Click += delegate { LookAt_(id); }; who.Children.Add(b); } left.Children.Add(who); all.Children.Add(left); Border x = Slab_(all); x.Padding = new Thickness(26, 24, 26, 26); Put_(to, x); Others_Pals(to);
        }
        void NoPals(StackPanel to)
        {
            if (palNote == null) { Say("FriendsText", Lang.T("Perguntando à Steam.")); Put_(to, Beside_(new double[] { 1.9, 1 }, Ghost_(210, .34, .2, .6, .6), Ghost_(210, .3, .3, .8, .8))); return; }
            bool shut = palNote == Pals.Closed; Action more = delegate { if (example) return; palNote = null; ReadPals(); Pals_(); }; Say("FriendsText", Lang.T("Quem está online e em qual jogo, sem abrir a Steam.")); Put_(to, State_(shut ? "\uE72E" : "\uE783", shut ? Lang.T("A lista desta conta está fechada") : Lang.T("A Steam não respondeu"), palNote, shut ? Strong_(Lang.T("Abrir a privacidade na Steam"), delegate { if (!example) Open("https://steamcommunity.com/my/edit/settings"); }) : null, shut ? Act(Lang.T("Tentar de novo"), more) : Strong_(Lang.T("Tentar de novo"), more))); Others_Pals(to);
        }
        void Company_(StackPanel to)
        {
            List<Pals.One> play = pals.Of("play"), on = pals.Of("on"), off = pals.Of("off"); Say("FriendsText", (pals.List.Count == 0 ? Lang.T("A lista de amigos desta conta está vazia") : play.Count + on.Count == 0 ? Lang.T("Nenhum amigo online agora") : play.Count + Lang.T(" em jogo, ") + on.Count + " online") + "." + (palNote == null ? "" : " " + palNote)); List<KeyValuePair<string, List<Pals.One>>> tables = Tables(play);
            DockPanel left = new DockPanel(); List<FrameworkElement> stack = new List<FrameworkElement>(); int i = 0; if (tables.Count % 2 == 1) stack.Add(Table_(tables[i++], true)); for (; i < tables.Count; i += 2) stack.Add(Beside_(new double[] { 1, 1 }, Table_(tables[i], false), Table_(tables[i + 1], false)));
            Border present = on.Count == 0 ? null : Present_(on, play.Count > 0), away = off.Count == 0 ? null : Away_(off); if (pals.List.Count == 0) stack.Add(State_("\uE716", Lang.T("Nenhum amigo nesta conta"), Lang.T("A Steam respondeu, e a lista está vazia. Quando você adicionar alguém na Steam, aparece aqui."))); else if (play.Count == 0 && on.Count == 0) stack.Add(State_("\uE708", Lang.T("Ninguém online agora"), Lang.T("Quando alguém entrar na Steam, aparece aqui em até 90 segundos."))); if (play.Count == 0 && present != null) { stack.Add(present); present = null; } if (away != null) stack.Add(away);
            for (int k = 0; k < stack.Count; k++) { stack[k].Margin = new Thickness(0, k == 0 ? 0 : 14, 0, 0); if (k < stack.Count - 1) DockPanel.SetDock(stack[k], Dock.Top); left.Children.Add(stack[k]); } Put_(to, Beside_(new double[] { 1.9, 1 }, left, present)); Others_Pals(to); palWas.Clear(); foreach (Pals.One x in pals.List) palWas[x.Id] = x.State + x.Game;
        }
        /// Who is in the same game together, the fullest first. Who does not say which game goes last.
        internal static List<KeyValuePair<string, List<Pals.One>>> Tables(List<Pals.One> play)
        {
            List<KeyValuePair<string, List<Pals.One>>> l = new List<KeyValuePair<string, List<Pals.One>>>(); foreach (Pals.One x in play) { string g = x.Game ?? ""; int at = l.FindIndex(delegate(KeyValuePair<string, List<Pals.One>> t) { return string.Equals(t.Key, g, StringComparison.CurrentCultureIgnoreCase); }); if (at < 0) l.Add(new KeyValuePair<string, List<Pals.One>>(g, new List<Pals.One> { x })); else l[at].Value.Add(x); }
            l.Sort(delegate(KeyValuePair<string, List<Pals.One>> a, KeyValuePair<string, List<Pals.One>> b) { int c = (a.Key == "").CompareTo(b.Key == ""); if (c == 0) c = b.Value.Count.CompareTo(a.Value.Count); return c != 0 ? c : string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        /// The game this person also has here, by its name. null when there is none.
        string Shared_(string name) { if (string.IsNullOrEmpty(name)) return null; foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && string.Equals(g.Value.Name, name, StringComparison.OrdinalIgnoreCase)) return g.Key; foreach (KeyValuePair<string, Installed.Entry> g in onDisk) if (string.Equals(g.Value.Game.Name, name, StringComparison.OrdinalIgnoreCase)) return g.Key; foreach (KeyValuePair<string, Owned.Title> g in mine_) if (string.Equals(g.Value.Name, name, StringComparison.OrdinalIgnoreCase)) return g.Key; return null; }
        Border Table_(KeyValuePair<string, List<Pals.One>> t, bool wide)
        {
            string mine = Shared_(t.Key); DockPanel all = new DockPanel(), top = new DockPanel(); DockPanel.SetDock(top, Dock.Top); if (mine != null) { Button go = Chip(Lang.T("Ver na Biblioteca"), delegate { if (!book.Games.ContainsKey(mine) && !onDisk.ContainsKey(mine)) Get<ListBox>("ShelfKind").SelectedIndex = 1; game = mine; Page("games"); }); go.ToolTip = Lang.T("Você também tem este jogo"); AutomationProperties.SetName(go, Lang.T("Abrir este jogo na Biblioteca") + ": " + t.Key); go.Margin = new Thickness(12, 0, 0, 0); go.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(go, Dock.Right); top.Children.Add(go); }
            if (t.Key != "") { FrameworkElement cube = mine != null ? Badge(mine, Of(mine), wide ? 56 : 46) : Cube_(t.Key, null, wide ? 56 : 46); cube.Margin = new Thickness(0, 0, 15, 0); top.Children.Add(cube); } StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Large_(t.Key == "" ? Lang.T("Em um jogo") : t.Key, wide ? 26 : 19); n.ToolTip = n.Text; AutomationProperties.SetHeadingLevel(n, AutomationHeadingLevel.Level2); s.Children.Add(n); s.Children.Add(Brief_(t.Key == "" ? Lang.T("A Steam não disse qual") : t.Value.Count == 1 ? Lang.T("1 amigo jogando") : t.Value.Count + Lang.T(" amigos jogando"))); top.Children.Add(s); all.Children.Add(top);
            UniformGrid who = new UniformGrid(); who.Columns = wide && t.Value.Count > 1 ? 2 : 1; who.VerticalAlignment = VerticalAlignment.Top; who.Margin = new Thickness(-10, 12, -10, -8); foreach (Pals.One x in t.Value) who.Children.Add(Pal_(x, true)); all.Children.Add(who); return Slab_(all);
        }
        Border Present_(List<Pals.One> on, bool narrow)
        {
            DockPanel all = new DockPanel(); DockPanel top = Top_("Online", narrow ? null : Small(on.Count.ToString())); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Top; if (narrow) { TextBlock many = Large_(on.Count.ToString(), 60); many.Margin = new Thickness(-3, 4, 0, 2); s.Children.Add(many); } int most = narrow ? 8 : 24, show = everyOn || on.Count <= most ? on.Count : most; UniformGrid who = new UniformGrid(); who.Columns = narrow ? 1 : 3; who.Margin = new Thickness(-10, narrow ? 0 : 8, -10, -8); for (int i = 0; i < show; i++) who.Children.Add(Pal_(on[i], false)); s.Children.Add(who);
            if (on.Count > most) { Button more = Chip(everyOn ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + on.Count, delegate { everyOn = !everyOn; Pals_(); }); more.Tag = "every-on"; more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 16, 0, 0); s.Children.Add(more); } all.Children.Add(s); return Slab_(all);
        }
        /// Who is away: their names, in the order of the alphabet, with nothing to click.
        Border Away_(List<Pals.One> off)
        {
            const int most = 30; DockPanel all = new DockPanel(); DockPanel top = Top_(Lang.T("Offline"), Small(off.Count.ToString())); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); if (off.Count > most) { Button names = Chip(allPals ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + off.Count, delegate { allPals = !allPals; Pals_(); }); names.Tag = "every-off"; names.HorizontalAlignment = HorizontalAlignment.Left; names.VerticalAlignment = VerticalAlignment.Bottom; names.Margin = new Thickness(0, 12, 0, 0); DockPanel.SetDock(names, Dock.Bottom); all.Children.Add(names); }
            List<Pals.One> l = allPals || off.Count <= most ? off : off.GetRange(0, most); TextBlock t = Small(string.Join(", ", l.ConvertAll<string>(delegate(Pals.One x) { return x.Name; }).ToArray()) + (l.Count < off.Count ? Lang.T(" e mais ") + (off.Count - l.Count) : "") + "."); t.FontSize = 14; t.LineHeight = 23; t.Margin = new Thickness(0, 8, 0, 0); t.VerticalAlignment = VerticalAlignment.Top; all.Children.Add(t); return Slab_(all);
        }
        void Others_Pals(StackPanel to) { TextBlock t = Small(Lang.T("Nas outras lojas não achei uma lista de amigos que dê para ler sem entrar na conta, então elas não aparecem aqui.")); t.LineHeight = 19; t.Margin = new Thickness(4, 16, 0, 0); to.Children.Add(t); }
        /// The picture of somebody or, while it does not come, the first letter of the name.
        Border Portrait_(string name, string url, double size)
        {
            Border f = new Border(); f.Width = f.Height = size; f.CornerRadius = new CornerRadius(size * .3); ImageSource pic; if (url != null && faces.TryGetValue(url, out pic) && pic != null) { f.Background = Filled(pic); return f; } f.SetResourceReference(Border.BackgroundProperty, "Chosen"); TextBlock i = new TextBlock(); i.Text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, char.IsHighSurrogate(name[0]) && name.Length > 1 ? 2 : 1).ToUpperInvariant(); i.FontSize = size * .4; i.FontWeight = FontWeights.SemiBold; i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; f.Child = i; Face_(url); return f;
        }
        /// The whole line is the button, and it says what it opens.
        FrameworkElement Pal_(Pals.One x, bool big)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(10, big ? 7 : 5, 10, big ? 7 : 5); DockPanel d = new DockPanel(); FrameworkElement f = Portrait_(x.Name, x.Face, big ? 42 : 34); f.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(f); TextBlock g = Symbol("\uE8BD", "SoftText"); g.FontSize = 14; g.Width = double.NaN; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(7, 2, 0, 0); DockPanel.SetDock(g, Dock.Right); d.Children.Add(g); TextBlock say = Brief_(Lang.T("Conversar")); say.VerticalAlignment = VerticalAlignment.Center; say.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(say, Dock.Right); d.Children.Add(say); TextBlock n = Label_(x.Name, big ? 15 : 14); n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); b.Content = d;
            b.ToolTip = Lang.T("Abre a conversa na Steam"); AutomationProperties.SetName(b, Lang.T("Conversar com ") + x.Name); b.Click += delegate { string door = Pals.Door(x); if (!example && door != null) try { System.Diagnostics.Process.Start(door); } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a Steam.")); } }; string was; if (palWas.Count > 0 && (!palWas.TryGetValue(x.Id, out was) || was != x.State + x.Game)) Glide.Come(b, 0, 10, 0, 380); return b;
        }
        /// A small picture from the address of Steam only, asked once while the window is open.
        void Face_(string url) { if (example || url == null || faces.ContainsKey(url) || faces.Count > 200) return; faces[url] = null; ThreadPool.QueueUserWorkItem(delegate { byte[] b = Gifts.Image(url); ImageSource got = null; if (b != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 84; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze(); got = i; } catch (Exception) { } /* a picture that does not open only costs the picture */ if (got != null) Window.Dispatcher.BeginInvoke(new Action(delegate { faces[url] = got; shownPals = null; if (page == "friends") Pals_(); })); }); }
        static Pals SamplePals()
        {
            Only(); Pals p = new Pals { Account = "76561197960265729", Time = new DateTime(2026, 11, 20) }; string[] who = { "Leo|play|Lua Torta", "Bia|play|Lua Torta", "Caio|play|Battlefield 6", "Duda|on", "Nina|on", "Téo|on", "Iara|on", "Rui|off", "Lia|off", "Otto|off", "Malu|off", "Davi|off", "Cora|off" }; for (int i = 0; i < who.Length; i++) { string[] w = who[i].Split('|'); p.List.Add(new Pals.One { Id = (76561197960265731 + i).ToString(), Name = w[0], State = w[1], Game = w.Length > 2 ? w[2] : null }); } return p;
        }
        /// The other states of the page: "vazio" with everybody away, "parado" with nobody in a game, "muitos" with a long list.
        static Pals SamplePals(string state)
        {
            Only(); Pals p = SamplePals(); if (state == "vazio") foreach (Pals.One x in p.List) { x.State = "off"; x.Game = null; } if (state == "parado") foreach (Pals.One x in p.List) if (x.State == "play") { x.State = "on"; x.Game = null; } if (state == "muitos") { for (int i = 0; i < 120; i++) p.List.Add(new Pals.One { Id = (76561197960266000 + i).ToString(), Name = Lang.T("Amigo ") + (i + 1), State = i < 6 ? "play" : i < 30 ? "on" : "off", Game = i < 3 ? "Mar de Vidro" : i < 5 ? "Trem das Onze Luas" : null }); } return p;
        }
    }
}
