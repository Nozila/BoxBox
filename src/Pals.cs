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
                l.Add(new One { Id = all[i].Groups[2].Value, Name = name, State = kind == "in-game" ? "play" : kind == "online" ? "on" : "off", Game = kind == "in-game" && g.Success ? Library.Clean(Text(g.Groups[1].Value)) : null, Face = f.Success && Gifts.Fine(f.Groups[1].Value) ? Regex.Replace(f.Groups[1].Value, "_medium(?=\\.jpg$)", "_full") /* the medium one has 64 dots, and here it is seen bigger */ : null });
            }
            l.Sort(delegate(One a, One b) { int x = "play on off".IndexOf(a.State, StringComparison.Ordinal).CompareTo("play on off".IndexOf(b.State, StringComparison.Ordinal)); if (x == 0) x = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); return x != 0 ? x : string.CompareOrdinal(a.Id, b.Id); /* two with the same name keep their places */ }); return l;
        }
        internal static string Closed { get { return Lang.T("A Steam não mostra os amigos desta conta para quem está de fora. Em Privacidade, na Steam, a lista de amigos precisa estar pública."); } }
        internal static bool Good(string account) { return Regex.IsMatch(account ?? "", @"^7656\d{13}$"); }
        /// null, and why, when it did not work.
        public static Pals Fresh(string account, Func<string, string> ask, DateTime now, out string why)
        {
            why = null; if (!Good(account)) { why = Lang.T("Não achei essa conta."); return null; } try { List<One> l = Parse(ask("https://steamcommunity.com/profiles/" + account + "/friends/?l=" + Folio.Speech)); if (l == null) { why = Closed; return null; } return new Pals { Account = account, Time = now, List = l }; } catch (InvalidOperationException) { why = Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); return null; }
        }
        /// Which account the person chose to look at. Nothing about the friends is kept.
        public static string Chosen(string folder) { try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) { string a = Ai.Str(Ai.Js().DeserializeObject(Crypt.Text(f)), "Account"); return Good(a) ? a : null; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        /// False when the choice was not kept.
        public static bool Choose(string folder, string account) { try { string f = Path.Combine(folder, Name); if (account == null) File.Delete(f); else if (Good(account)) return Store.Write(f, Ai.Js().Serialize(Ai.Map("Account", account))); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// What the drawing depends on, whatever the order of the answer: the same friends doing the same things are not drawn again.
        internal string Sign() { List<string> l = List.ConvertAll<string>(delegate(One x) { return x.Id + "\t" + x.State + "\t" + x.Game + "\t" + x.Name; }); l.Sort(string.CompareOrdinal); return string.Join("\n", l.ToArray()); }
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
        Pals pals; string palAccount, palNote, shownPals; bool palBusy, allPals, everyOn, palSized; List<string[]> palWho; DispatcherTimer palTimer; readonly Dictionary<string, ImageSource> faces = new Dictionary<string, ImageSource>(); readonly Dictionary<string, string> palWas = new Dictionary<string, string>(); // palWas: what each one was doing in the last drawing, so that only who changed moves
        void ReadPals()
        {
            if (example || palBusy || palAccount == null) return; palBusy = true; string id = palAccount; ThreadPool.QueueUserWorkItem(delegate { string why = null; Pals p = null; Meets met = null; try { p = Pals.Fresh(id, Gifts.Ask, DateTime.Now, out why); if (p != null) met = Meets.Note(Folder, p, DateTime.Now); } catch (Exception e) { why = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { palBusy = false; if (id != palAccount) { ReadPals(); return; } if (p != null) { pals = p; meets_ = met ?? meets_; int near = 0; if (p.List != null) foreach (Pals.One o in p.List) if (o.State != "off" && near++ < 24) Face_(o.Face); } /* the pictures come with the names, and not only when somebody opens the menu */ palNote = why; if (page == "games" && p != null) Known_(); if (page == "friends") Pals_(); PlayerNews_(); /* only what changed draws it again */ })); });
        }
        void LookAt_(string id) { if (example) return; palAccount = id; palNote = null; pals = null; PalsForget_(); palWas.Clear(); allPals = everyOn = false; Saved_(Pals.Choose(Folder, id)); shownPals = null; ReadPals(); Pals_(); }
        void Pals_()
        {
            if (palWho == null) { palWho = example ? staged_ == "semconta" ? new List<string[]>() : new List<string[]> { new string[] { "Ana", "ana", "76561197960265729" }, new string[] { "Leo", "leo", "76561197960265730" } } : Depot.Accounts(); palAccount = example ? staged_ == "conta" || staged_ == "semconta" ? null : "76561197960265729" : Pals.Chosen(Folder); if (example && palAccount != null && staged_ != "lendo" && staged_ != "falha") pals = staged_ == "" ? SamplePals() : SamplePals(staged_); if (example && staged_ == "falha") palNote = scarce_ ? Lang.T("Sem resposta. Tento de novo sozinho.") : Pals.Closed; if (example && scarce_ && pals != null) pals.List.Clear(); }
            if (!example && palAccount == null && palWho.Count == 1 && Unasked.On(Folder) && Unasked.Get(Folder, "amigos").Data != "nao") { palAccount = palWho[0][2]; Saved_(Pals.Choose(Folder, palAccount)); ReadPals(); } /* one account only: there is nothing to choose */
            if (!palSized) { palSized = true; Get<ScrollViewer>("FriendsPage").SizeChanged += delegate { if (page == "friends" && pals != null) Pals_(); }; }
            if (!example && (palTimer == null || !palTimer.IsEnabled)) { if (palTimer == null) { palTimer = new DispatcherTimer(); palTimer.Interval = TimeSpan.FromSeconds(90); palTimer.Tick += delegate { if (page != "friends") { palTimer.Stop(); return; } if (Window.IsVisible && Window.WindowState != WindowState.Minimized) ReadPals(); }; } palTimer.Start(); ReadPals(); }
            bool here = pals != null && pals.Account == palAccount; int pics = 0; foreach (ImageSource f in faces.Values) if (f != null) pics++; if (here) PalSay_(); else Say("FriendsTitle", Lang.T("Amigos")); string key = palAccount + "|" + (here ? "" : palNote) + "|" + (!here && palBusy) + allPals + everyOn + pics + "," + callTick_ + "|" + (int)(PalRoom_ / 50) + "\n" + (pals == null ? null : pals.Sign()); if (key == shownPals) return; shownPals = key; /* one answer that did not come only changes the line at the top */
            StackPanel to = Get<StackPanel>("FriendsPart"); WrapPanel tools = Get<WrapPanel>("FriendsTools"); Again_(tools, delegate { PalTools(tools); }); Again_(to, delegate { to.Children.Clear(); if (palAccount == null) WhichPal(to); else if (!here) NoPals(to); else Company_(to); });
        }
        /// Whose friends these are, always at the same place: the other account is one click away.
        void PalTools(WrapPanel row)
        {
            row.Children.Clear(); if (palAccount == null) return; if (palWho.Count > 1) foreach (string[] w in palWho) { string id = w[2]; bool on = id == palAccount; Button b = Chip(w[0], delegate { if (id != palAccount) LookAt_(id); }); b.Tag = "pal-" + id; StackPanel face = new StackPanel(); face.Orientation = Orientation.Horizontal; Border small = SeatFace_(w[0], id, 22); TextBlock letter = small.Child as TextBlock; if (letter != null) letter.FontSize = 11; small.Margin = new Thickness(-4, 0, 7, 0); face.Children.Add(small); TextBlock called = new TextBlock(); called.Text = w[0]; called.VerticalAlignment = VerticalAlignment.Center; face.Children.Add(called); b.Content = face; b.ToolTip = Lang.T("Ver os de ") + w[0]; AutomationProperties.SetName(b, Lang.T("Ver os de ") + w[0]); AutomationProperties.SetItemStatus(b, on ? Lang.T("Selecionada") : ""); if (on) { b.FontWeight = FontWeights.SemiBold; b.SetResourceReference(Control.BackgroundProperty, "Picked"); } row.Children.Add(b); }
            if (row.Children.Count > 0) { Border line = new Border(); line.Width = 1; line.Margin = new Thickness(5, 5, 12, 12); line.SetResourceReference(Border.BackgroundProperty, "CardEdge"); row.Children.Add(line); } /* whose friends on one side, what to do on the other */ if (example || Library.SteamFolder() != null) { Button list = Chip(Lang.T("Abrir na Steam"), delegate { if (!example) Open("steam://open/friends"); }); list.ToolTip = Lang.T("Abre a janela dela, com as conversas."); row.Children.Add(list); }
            Button stop = Chip(Lang.T("Parar de mostrar"), delegate { if (example) return; Saved_(Pals.Choose(Folder, null)); Meets.Forget(Folder); PalsForget_(); Unasked.Got(Folder, "amigos", "nao", DateTime.Now); /* with one account only it would choose again */ palAccount = palNote = null; pals = null; shownPals = null; Pals_(); }); stop.ToolTip = Lang.T("Esquece a conta escolhida e as horas de cada amigo. Os nomes nunca foram guardados."); row.Children.Add(stop);
        }
        /// Before the first choice: one big button for each account, and what goes out of here when it is touched.
        /// Where Steam lets the person in: its own window, or its page when it is not on this computer.
        internal static string Door__(bool here) { return here ? "steam://open/main" : "https://store.steampowered.com/about/"; }
        Button Enter_() { bool here = example || Library.SteamFolder() != null; return Strong_(here ? Lang.T("Abrir a Steam") : Lang.T("Ver a página da Steam"), delegate { Open(Door__(here)); }); }
        void WhichPal(StackPanel to)
        {
            Say("FriendsText", Lang.T("Quem está online e em qual jogo, sem abrir a Steam.")); if (palWho.Count == 0) { StackPanel more_ = new StackPanel(); Others_Pals(more_); FrameworkElement one = more_.Children.Count == 1 && more_.Children[0] is Border ? Loose__((FrameworkElement)more_.Children[0]) : null; LostPals_(to, "\uE716", Lang.T("Nenhuma conta da Steam aqui"), Lang.T("Entre uma vez na Steam neste computador. Quando você voltar para cá, eu olho de novo. Uso só o número da conta."), one, Enter_()); if (one == null) Others_Pals(to); return; }
            StackPanel left = new StackPanel(); TextBlock ask = Large_(Lang.T("De quem são os amigos?"), 34); ask.TextWrapping = TextWrapping.Wrap; left.Children.Add(ask); UniformGrid who = new UniformGrid(); who.Columns = palWho.Count == 1 ? 1 : 2; who.Margin = new Thickness(0, 20, -10, -10); foreach (string[] w in palWho)
            {
                string id = w[2]; Button b = new Button(); b.Style = (Style)Window.Resources["Leaf"]; b.Padding = new Thickness(18, 18, 18, 18); b.Margin = new Thickness(0, 0, 10, 10); DockPanel d = new DockPanel(); FrameworkElement f = Held_(new Pals.One { Name = w[0], State = "on" }, 88); f.Margin = new Thickness(0, 0, 18, 0); d.Children.Add(f); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Large_(w[0], 24); n.ToolTip = w[0]; s.Children.Add(n); s.Children.Add(Brief_(Lang.T("Ver os amigos"))); d.Children.Add(s); b.Content = d; AutomationProperties.SetName(b, Lang.T("Ver os de ") + w[0]); b.Click += delegate { LookAt_(id); }; who.Children.Add(b);
            } left.Children.Add(who);
            StackPanel what = new StackPanel(); what.Children.Add(Top_(Lang.T("O que sai deste computador"), null)); foreach (string[] f in new string[][] { new string[] { Lang.T("Só números de conta"), Lang.T("O seu e, para escrever os convites, o dos seus amigos. Vão para a Steam, sem senha.") }, new string[] { Lang.T("Nenhum nome guardado"), Lang.T("No disco, cifrado, fica só a que horas e em que jogo cada número apareceu.") }, new string[] { Lang.T("Lista pública"), Lang.T("Só funciona quando o perfil deixa qualquer um ver os amigos.") } }) { TextBlock t = Label_(f[0], 14.5); t.Margin = new Thickness(0, 14, 0, 1); what.Children.Add(t); what.Children.Add(Small(f[1])); }
            Border x = Slab_(left); x.Padding = new Thickness(26, 24, 26, 26); Put_(to, Beside_(new double[] { 1.9, 1 }, x, Slab_(what))); Put_(to, InSteam_(false)); Others_Pals(to);
        }
        void NoPals(StackPanel to)
        {
            if (palNote == null) { Say("FriendsText", Lang.T("Perguntando à Steam.")); Awaited_(to); return; }
            bool shut = palNote == Pals.Closed; Action more = delegate { if (example) return; palNote = null; ReadPals(); Pals_(); }; Say("FriendsText", Lang.T("Quem está online e em qual jogo, sem abrir a Steam.")); Button try_ = shut ? Act(Lang.T("Tentar de novo"), more) : Strong_(Lang.T("Tentar de novo"), more); Border state = Band__(shut ? "\uE72E" : "\uE783", shut ? Lang.T("A lista desta conta está fechada") : Lang.T("A Steam não respondeu"), shut ? Lang.T("A Steam só mostra os amigos desta conta para quem entra nela.") : palNote, shut ? new Button[] { Strong_(Lang.T("Abrir a privacidade na Steam"), delegate { Open("https://steamcommunity.com/my/edit/settings"); }), try_ } : new Button[] { try_ }), others = InSteam_(true);
            Put_(to, state); if (!shut) { Put_(to, Fold__(700, 1, 1.35, others, Solo__(false, 0, null))); return; } StackPanel steps = new StackPanel(); steps.Children.Add(Top_(Lang.T("Como abrir a lista"), null)); string[] how = { Lang.T("Abra a privacidade na Steam, com esta conta."), Lang.T("Em Lista de amigos, escolha Público."), Lang.T("Volte para cá. Eu confiro sozinho a cada 90 segundos.") };
            for (int i = 0; i < how.Length; i++) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 0); TextBlock n = Large_((i + 1).ToString(), 24); n.MinWidth = 26; n.Margin = new Thickness(0, 0, 8, 0); n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); TextBlock t = new TextBlock(); t.Text = Tied(how[i]); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 20; t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); steps.Children.Add(d); } StackPanel ways = new StackPanel(); Put_(ways, Slab_(steps)); Put_(ways, others); Put_(to, Fold__(700, 1, 1.35, ways, Solo__(false, 0, null)));
        }
        /// What Steam itself opens, and the other accounts of this computer when there is one to look at instead.
        Border InSteam_(bool accounts)
        {
            List<Button> l = new List<Button>(); if (accounts) foreach (string[] w in palWho) { string id = w[2]; if (id != palAccount && l.Count < 2) l.Add(Exit_(SeatFace_(w[0], id, 24), Lang.T("Ver os de ") + w[0], Lang.T("A outra conta deste computador."), delegate { LookAt_(id); })); }
            if (example || Library.SteamFolder() != null) { if (!accounts) l.Add(Exit_("\uE716", Lang.T("Lista de amigos na Steam"), Lang.T("Abre a janela dela, com as conversas."), delegate { Open("steam://open/friends"); })); l.Add(Exit_("\uE8FA", Lang.T("Adicionar um amigo"), Lang.T("Abre a página da Steam que procura pelo nome ou pelo código."), delegate { Open("https://steamcommunity.com/my/friends/add"); })); }
            return Exits_(Lang.T("Direto na Steam"), 2, l.ToArray());
        }
        void PalSay_()
        {
            int play = pals.Of("play").Count, on = pals.Of("on").Count; Say("FriendsTitle", pals.List.Count == 0 ? Lang.T("Amigos") : play > 0 ? play == 1 ? Lang.T("1 amigo jogando agora") : play + Lang.T(" amigos jogando agora") : on == 0 ? Lang.T("Ninguém online agora") : on == 1 ? Lang.T("1 amigo online") : on + Lang.T(" amigos online"));
            Say("FriendsText", palNote ?? (pals.List.Count == 0 ? Lang.T("Quem está online e em qual jogo, sem abrir a Steam.") : play > 0 ? on == 0 ? Lang.T("Mais ninguém online.") : Lang.T("Mais ") + on + " online." : on > 0 ? Lang.T("Ninguém em jogo por enquanto.") : Lang.T("Quem entrar na Steam aparece aqui em até 90 segundos.")));
        }
        const string AddPal = "https://steamcommunity.com/my/friends/add";
        /// Who is playing comes first and by game, held by the yellow bands; then who is only online; who is away stays small, at the bottom.
        void Company_(StackPanel to)
        {
            List<Pals.One> play = pals.Of("play"), on = pals.Of("on"), off = pals.Of("off"); if (pals.List.Count == 0) { LostPals_(to, "\uE716", Lang.T("Nenhum amigo nesta conta"), Lang.T("Quando você adicionar alguém na Steam, aparece aqui."), InSteam_(true), Strong_(Lang.T("Adicionar um amigo"), delegate { if (!example) Open(AddPal); })); return; }
            if (BarePals_(to)) return; List<KeyValuePair<string, List<Pals.One>>> tables = Tables(play); double wide = to.ActualWidth, room = PalRoom_; if (wide < 1) wide = Window.Width - 64;
            Roomy_(to, tables, on); if (Tall_(to, wide) + 14 * Math.Max(0, to.Children.Count - 1) > room) { to.Children.Clear(); Tight_(to, tables, on, wide, room); } /* what decides is whether who is online still fits in what is seen first, and not how many they are */
            if (off.Count > 0) { StackPanel s = new StackPanel(); Button add = on.Count > 0 ? null : Act(Lang.T("Adicionar um amigo"), delegate { if (!example) Open(AddPal); }); s.Children.Add(Top_("Offline, " + off.Count, add)); FrameworkElement l = Away_(off); l.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(l); Border b = Slab_(s); b.Padding = new Thickness(22, 17, 22, 14); Put_(to, b); }
            palWas.Clear(); foreach (Pals.One x in pals.List) palWas[x.Id] = x.State + x.Game;
        }
        /// How much of the page is seen before turning the wheel, without the title.
        double PalRoom_ { get { double high = Get<ScrollViewer>("FriendsPage").ActualHeight; return (high < 1 ? Window.Height : high) - 175; } }
        void Roomy_(StackPanel to, List<KeyValuePair<string, List<Pals.One>>> tables, List<Pals.One> on)
        {
            int odd = tables.Count % 2; bool paired = odd == 1 && on.Count > 0 && on.Count <= 7 && tables[0].Value.Count <= 2; /* one game with one or two in it does not fill a line: who is online stands beside it */ if (odd == 1) Put_(to, paired ? (FrameworkElement)Beside_(new double[] { 1, 1 }, Slab_(Table_(tables[0], false)), Slab_(Online_(on, true, true))) : Slab_(Table_(tables[0], true))); for (int i = odd; i < tables.Count; i += 2) Put_(to, Beside_(new double[] { 1, 1 }, Slab_(Table_(tables[i], false)), Slab_(Table_(tables[i + 1], false))));
            if (on.Count > 0 && !paired) Put_(to, Slab_(Online_(on, tables.Count > 0, false)));
        }
        /// With many of them: each game is a line, two by two when few are in it, and who is online fills the rest of what is seen first.
        void Tight_(StackPanel to, List<KeyValuePair<string, List<Pals.One>>> tables, List<Pals.One> on, double wide, double room)
        {
            if (tables.Count > 0)
            {
                StackPanel s = new StackPanel(); for (int i = 0; i < tables.Count; i++) { bool two = i + 1 < tables.Count && tables[i].Value.Count <= 2 && tables[i + 1].Value.Count <= 2; if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(two ? (FrameworkElement)Beside_(new double[] { 1, 1 }, Row_(tables[i]), Row_(tables[i + 1])) : Row_(tables[i])); if (two) i++; } Border b = Slab_(s); b.Padding = new Thickness(22, 8, 22, 8); Put_(to, b);
            }
            if (on.Count == 0) return; double used = Tall_(to, wide); int rows = Math.Max(2, (int)((room - used - 14 - 64) / 50)), each = Cell_(wide - 28, rows, on.Count + 1), lanes = Lanes_(wide - 28, each, 99), most = rows * lanes - 1; if (on.Count > most) most = Math.Max(lanes, (rows - 1) * lanes) - 1; int show = everyOn || on.Count <= most ? on.Count : most;
            StackPanel all = new StackPanel(); Button more = on.Count <= most ? null : Chip(everyOn ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + on.Count, delegate { everyOn = !everyOn; Pals_(); }); if (more != null) { more.Tag = "every-on"; more.Margin = new Thickness(0); } all.Children.Add(Top_(tables.Count > 0 ? Lang.T("Online, fora de jogo") : "Online", more)); UniformGrid who = Fitted_(each); who.Margin = new Thickness(-8, 4, -8, 0); for (int i = 0; i < show; i++) who.Children.Add(Slim_(on[i], 40)); who.Children.Add(Invite_(true, 40)); all.Children.Add(who); Border c = Slab_(all); c.Padding = new Thickness(22, 14, 22, 8); Put_(to, c);
        }
        /// The widest place for each name with which everybody still fits.
        internal static int Cell_(double wide, int rows, int many) { foreach (int each in new int[] { 300, 250 }) if (Lanes_(wide, each, 99) * rows >= many) return each; return 205; }
        Border Row_(KeyValuePair<string, List<Pals.One>> t)
        {
            string mine = Shared_(t.Key), called = t.Key == "" ? Lang.T("Em um jogo") : t.Key; DockPanel d = new DockPanel(); DockPanel left = new DockPanel(); left.Width = 214; FrameworkElement cube = mine != null ? Badge(mine, Of(mine), 40) : t.Key == "" ? Plate_("\uE7FC", 40, "Text") : Cube_(t.Key, null, 40); cube.Margin = new Thickness(0, 0, 12, 0); left.Children.Add(cube); StackPanel n = new StackPanel(); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(0, 0, 10, 0); TextBlock name = Label_(called, 15); name.ToolTip = called; n.Children.Add(name); n.Children.Add(Brief_(t.Key == "" ? Lang.T("A Steam não disse qual") : t.Value.Count == 1 ? Lang.T("1 amigo jogando") : t.Value.Count + Lang.T(" amigos jogando"))); left.Children.Add(n);
            if (mine == null) d.Children.Add(left); else { Button go = new Button(); go.Style = (Style)Window.Resources["Row"]; go.Padding = new Thickness(6, 4, 0, 4); go.Margin = new Thickness(-6, 0, 0, 0); go.VerticalAlignment = VerticalAlignment.Center; go.Content = left; go.ToolTip = Lang.T("Abrir este jogo na Biblioteca"); AutomationProperties.SetName(go, Lang.T("Abrir este jogo na Biblioteca") + ": " + t.Key); go.Click += delegate { ToGame_(mine); }; d.Children.Add(go); }
            UniformGrid who = Fitted_(165, t.Value.Count); who.VerticalAlignment = VerticalAlignment.Center; foreach (Pals.One x in t.Value) who.Children.Add(Slim_(x, 44)); d.Children.Add(who); Border b = new Border(); b.Padding = new Thickness(0, 7, 0, 7); b.Child = d; return b;
        }
        void ToGame_(string mine) { if (!book.Games.ContainsKey(mine) && !onDisk.ContainsKey(mine)) Get<ListBox>("ShelfKind").SelectedIndex = 1; game = mine; Page("games"); }
        /// One person in one line, with all the room of the column for the name.
        FrameworkElement Slim_(Pals.One x, double size)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(8, 5, 6, 5); DockPanel d = new DockPanel(); FrameworkElement f = Held_(x, size); f.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(f); DockPanel n = new DockPanel(); n.HorizontalAlignment = HorizontalAlignment.Left; TextBlock g = Bubble_(Symbol("\uE8BD", "SoftText")); DockPanel.SetDock(g, Dock.Right); n.Children.Add(g); TextBlock name = Label_(Plainly_(x.Name), 14.5); name.VerticalAlignment = VerticalAlignment.Center; n.Children.Add(name); d.Children.Add(n); b.Content = d; Talks_(b, x); return b;
        }
        /// Who is online and in no game, with the place of the next one at the end.
        FrameworkElement Online_(List<Pals.One> on, bool named, bool half)
        {
            const int most = 23; int show = everyOn || on.Count <= most ? on.Count : most, total = show + 1; bool near = !half && total <= 4; StackPanel s = new StackPanel(); if (named) s.Children.Add(Top_(Lang.T("Online, fora de jogo"), null)); UniformGrid who = new Tiers_(); who.Columns = half ? total <= 5 ? total : 4 : total <= 7 ? total : 8; who.Margin = new Thickness(-8, named ? 10 : 2, -8, 0); double size = half ? total == 5 ? 68 : 76 : total <= 8 ? 104 : 72; for (int i = 0; i < show; i++) who.Children.Add(near ? Near_(on[i]) : Pal_(on[i], size)); who.Children.Add(Invite_(near, size)); s.Children.Add(who);
            if (on.Count > most) { Button all = Chip(everyOn ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + on.Count, delegate { everyOn = !everyOn; Pals_(); }); all.Tag = "every-on"; all.HorizontalAlignment = HorizontalAlignment.Left; all.Margin = new Thickness(0, 12, 0, 0); s.Children.Add(all); } return s;
        }
        /// As many columns as fit, so that a short list fills the width and a narrow window never cuts a name.
        internal static int Lanes_(double wide, double each, int most) { return Math.Max(1, Math.Min(most, (int)(wide / each))); }
        static UniformGrid Fitted_(double each, int most = 99) { UniformGrid g = new Tiers_(); g.Columns = Lanes_(900, each, most); g.VerticalAlignment = VerticalAlignment.Top; g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { int n = Lanes_(e.NewSize.Width, each, most); if (g.Columns != n) g.Columns = n; }; return g;
        }
        /// Who is in the same game together, the fullest first. Who does not say which game goes last.
        internal static List<KeyValuePair<string, List<Pals.One>>> Tables(List<Pals.One> play)
        {
            List<KeyValuePair<string, List<Pals.One>>> l = new List<KeyValuePair<string, List<Pals.One>>>(); foreach (Pals.One x in play) { string g = x.Game ?? ""; int at = l.FindIndex(delegate(KeyValuePair<string, List<Pals.One>> t) { return string.Equals(t.Key, g, StringComparison.CurrentCultureIgnoreCase); }); if (at < 0) l.Add(new KeyValuePair<string, List<Pals.One>>(g, new List<Pals.One> { x })); else l[at].Value.Add(x); }
            l.Sort(delegate(KeyValuePair<string, List<Pals.One>> a, KeyValuePair<string, List<Pals.One>> b) { int c = (a.Key == "").CompareTo(b.Key == ""); if (c == 0) c = b.Value.Count.CompareTo(a.Value.Count); return c != 0 ? c : string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        /// The game this person also has here, by its name. null when there is none.
        string Shared_(string name) { if (string.IsNullOrEmpty(name)) return null; foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && string.Equals(g.Value.Name, name, StringComparison.OrdinalIgnoreCase)) return g.Key; foreach (KeyValuePair<string, Installed.Entry> g in onDisk) if (string.Equals(g.Value.Game.Name, name, StringComparison.OrdinalIgnoreCase)) return g.Key; foreach (KeyValuePair<string, Owned.Title> g in mine_) if (string.Equals(g.Value.Name, name, StringComparison.OrdinalIgnoreCase)) return g.Key; return null; }
        /// One game: what it is on one side, who is in it on the other.
        FrameworkElement Table_(KeyValuePair<string, List<Pals.One>> t, bool alone)
        {
            string mine = Shared_(t.Key), called = t.Key == "" ? Lang.T("Em um jogo") : t.Key; DockPanel all = new DockPanel(); StackPanel left = new StackPanel(); left.Width = alone && t.Value.Count < 3 ? 300 : 186; left.Margin = new Thickness(0, 0, alone ? 18 : 12, 0); left.VerticalAlignment = VerticalAlignment.Center; FrameworkElement cube = mine != null ? Badge(mine, Of(mine), 64) : t.Key == "" ? Plate_("\uE7FC", 64, "Text") : Cube_(t.Key, null, 64); cube.HorizontalAlignment = HorizontalAlignment.Left; cube.Margin = new Thickness(0, 0, 0, 12); left.Children.Add(cube); TextBlock n = Large_(called, 20); n.TextWrapping = TextWrapping.Wrap; n.MaxHeight = 44; n.ToolTip = called; left.Children.Add(n); left.Children.Add(Brief_(t.Key == "" ? Lang.T("A Steam não disse qual") : t.Value.Count == 1 ? Lang.T("1 amigo jogando") : t.Value.Count + Lang.T(" amigos jogando")));
            if (mine != null) { Button go = Act(Lang.T("Ver o jogo"), delegate { ToGame_(mine); }); go.ToolTip = Lang.T("Você também tem este jogo"); AutomationProperties.SetName(go, Lang.T("Abrir este jogo na Biblioteca") + ": " + t.Key); go.Margin = new Thickness(0, 12, 0, 0); go.HorizontalAlignment = HorizontalAlignment.Left; left.Children.Add(go); }
            all.Children.Add(left); if (t.Value.Count == 1 || alone && t.Value.Count <= 3) { UniformGrid near = new UniformGrid(); near.Columns = alone ? Math.Max(2, t.Value.Count) : 1; near.VerticalAlignment = VerticalAlignment.Center; foreach (Pals.One x in t.Value) near.Children.Add(Near_(x)); all.Children.Add(near); return all; } WrapPanel who = new WrapPanel(); who.VerticalAlignment = VerticalAlignment.Center; foreach (Pals.One x in t.Value) { FrameworkElement e = Pal_(x, alone ? 104 : 84); e.Width = alone ? 150 : 120; who.Children.Add(e); } all.Children.Add(who); return all;
        }
        /// Who is away: small, in the order of the alphabet. A message can still be left for them.
        FrameworkElement Away_(List<Pals.One> off)
        {
            bool roomy = off.Count == pals.List.Count; int most = roomy ? 20 : 15; StackPanel all = new StackPanel(); int show = allPals || off.Count <= most + 5 ? off.Count : most; double size = roomy ? 52 : 32; UniformGrid g = Fitted_(roomy ? 270 : 210); g.Margin = new Thickness(-8, 0, -8, 0); for (int i = 0; i < show; i++)
            {
                Pals.One x = off[i]; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(8, roomy ? 9 : 5, 10, roomy ? 9 : 5); DockPanel d = new DockPanel(); Border f = Round_(x, size); f.Opacity = .75; f.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(f); TextBlock n = Brief_(Plainly_(x.Name)); n.FontSize = roomy ? 16 : 14; n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); b.Content = d; Talks_(b, x); g.Children.Add(b);
            }
            all.Children.Add(g); if (off.Count > most + 5) { Button names = Chip(allPals ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + off.Count, delegate { allPals = !allPals; Pals_(); }); names.Tag = "every-off"; names.HorizontalAlignment = HorizontalAlignment.Left; names.Margin = new Thickness(0, 10, 0, 4); all.Children.Add(names); } return all;
        }
        void Others_Pals(StackPanel to) { TextBlock t = Small(Lang.T("Nas outras lojas não achei uma lista de amigos que dê para ler sem entrar na conta, então elas não aparecem aqui.")); t.LineHeight = 19; t.Margin = new Thickness(4, 16, 0, 0); to.Children.Add(t); }
        Border Round_(Pals.One x, double size) { Border b = Portrait_(x.Name, x.Face, size); b.CornerRadius = new CornerRadius(size / 2); return b; }
        FrameworkElement Held_(Pals.One x, double size) { Hug h = new Hug { Width = size, Height = size, Ink = x.State == "play" ? "Accent" : "SoftText" }; Border b = Round_(x, Math.Round(size * .78)); b.HorizontalAlignment = HorizontalAlignment.Center; b.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(b); return h; }
        /// Touching anybody opens the conversation in Steam.
        void Talks_(Button b, Pals.One x)
        {
            b.Cursor = System.Windows.Input.Cursors.Hand; b.ToolTip = x.Name + "\n" + Lang.T("Abre a conversa na Steam"); AutomationProperties.SetName(b, Lang.T("Conversar com ") + x.Name); b.Click += delegate { string door = Pals.Door(x); if (!example && door != null) try { System.Diagnostics.Process.Start(door); } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a Steam.")); } }; string was; if (palWas.Count > 0 && (!palWas.TryGetValue(x.Id, out was) || was != x.State + x.Game)) Glide.Come(b, 0, 10, 0, 380);
        }
        static TextBlock Bubble_(TextBlock g) { g.FontSize = 13; g.Width = double.NaN; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(7, 2, 0, 0); return g; }
        /// The picture, and the name under it with what a touch does.
        FrameworkElement Pal_(Pals.One x, double size)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(6, 10, 6, 10); StackPanel s = new StackPanel(); FrameworkElement f = Held_(x, size); f.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(f); DockPanel d = new DockPanel(); d.HorizontalAlignment = HorizontalAlignment.Center; d.Margin = new Thickness(0, 9, 0, 0); TextBlock g = Bubble_(Symbol("\uE8BD", "SoftText")); DockPanel.SetDock(g, Dock.Right); d.Children.Add(g); d.Children.Add(Label_(Plainly_(x.Name), size > 90 ? 15 : 14)); s.Children.Add(d); b.Content = s; Talks_(b, x); return b;
        }
        /// With few of them, each one has room to be read from afar.
        FrameworkElement Near_(Pals.One x)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 10, 12, 10); DockPanel d = new DockPanel(); FrameworkElement f = Held_(x, 96); f.Margin = new Thickness(0, 0, 16, 0); d.Children.Add(f); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Large_(Plainly_(x.Name), 20); n.TextWrapping = TextWrapping.Wrap; n.LineHeight = 25; n.MaxHeight = 50; s.Children.Add(n); StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(0, 3, 0, 0); row.Children.Add(Brief_(Lang.T("Conversar"))); row.Children.Add(Bubble_(Symbol("\uE8BD", "SoftText"))); s.Children.Add(row); d.Children.Add(s); b.Content = d; Talks_(b, x); return b;
        }
        /// The place of the next one, at the end of the row.
        FrameworkElement Invite_(bool near, double size)
        {
            bool line = near && size < 60; if (near && !line) size = 96; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = line ? new Thickness(8, 5, 6, 5) : near ? new Thickness(10, 10, 12, 10) : new Thickness(6, 10, 6, 10); Hug h = new Hug { Width = size, Height = size, Ink = "Track" }; TextBlock plus = Symbol("\uE710", "SoftText"); plus.Width = double.NaN; plus.FontSize = Math.Round(size * .24); plus.Margin = new Thickness(0); plus.HorizontalAlignment = HorizontalAlignment.Center; plus.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(plus); TextBlock n = Label_(Lang.T("Adicionar"), line ? 14.5 : near ? 16 : 14); n.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); Panel p; if (near) { DockPanel d = new DockPanel(); h.Margin = new Thickness(0, 0, line ? 11 : 16, 0); n.VerticalAlignment = VerticalAlignment.Center; p = d; } else { p = new StackPanel(); h.HorizontalAlignment = n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 9, 0, 0); } p.Children.Add(h); p.Children.Add(n); b.Content = p; b.ToolTip = Lang.T("Abre a página da Steam que procura pelo nome ou pelo código."); AutomationProperties.SetName(b, Lang.T("Adicionar um amigo")); b.Click += delegate { if (!example) Open(AddPal); }; return b;
        }
        /// The shape of the page while Steam does not answer.
        void Awaited_(StackPanel to)
        {
            StackPanel s = new StackPanel(); UniformGrid who = new UniformGrid(); who.Columns = 6; for (int i = 0; i < 6; i++) { Hug h = new Hug { Width = 104, Height = 104, Ink = "Track", Margin = new Thickness(0, 12, 0, 40) }; Border b = new Border(); b.Width = b.Height = 81; b.CornerRadius = new CornerRadius(41); b.SetResourceReference(Border.BackgroundProperty, "Fill"); h.Children.Add(b); who.Children.Add(h); } s.Children.Add(who); Put_(to, Slab_(s)); Put_(to, Ghost_(170, .12, .9, .7));
        }
        /// The picture of somebody or, while it does not come, the first letter of the name.
        /// The first letter or number of a name: the drawings that people put before it are too wide for a circle.
        internal static string Initial_(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?"; for (int i = 0; i < name.Length; i++) if (char.IsLetterOrDigit(name, i)) return name.Substring(i, char.IsHighSurrogate(name[i]) && i + 1 < name.Length ? 2 : 1).ToUpperInvariant(); return name.Substring(0, char.IsHighSurrogate(name[0]) && name.Length > 1 ? 2 : 1);
        }
        /// The few signs that are drawn much bigger than the line, and would cover what is under them, stay only in the full name of the tip.
        internal static string Plainly_(string name) { string s = Regex.Replace(name ?? "", "[\uA9C1-\uA9CD\uFDFD]|\uD808[\uDC00-\uDFFF]|\uD809[\uDC00-\uDFFF]", "").Trim(); return s == "" ? name : s; }
        Border Portrait_(string name, string url, double size)
        {
            Border f = new Border(); f.Width = f.Height = size; f.CornerRadius = new CornerRadius(size * .3); ImageSource pic; if (url != null && faces.TryGetValue(url, out pic) && pic != null) { f.Background = Filled(pic); return f; } f.SetResourceReference(Border.BackgroundProperty, "Chosen"); TextBlock i = new TextBlock(); i.Text = Initial_(name); i.FontSize = size * .4; i.FontWeight = FontWeights.SemiBold; i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; f.Child = i; Face_(url); return f;
        }
        /// A small picture from the address of Steam only, asked once while the window is open.
        void Face_(string url) { string seat = url != null && url.StartsWith(SteamWho.Mark) ? url.Substring(SteamWho.Mark.Length) : null; if (example || url == null || faces.ContainsKey(url) || seat == null && faces.Count > 200) return; faces[url] = null; faceWait++; ThreadPool.QueueUserWorkItem(delegate { string said = null; byte[] b = null; try { b = seat == null ? Gifts.Image(url) : SteamWho.Picture(Library.SteamFolder(), seat, Unasked.On(Folder), Gifts.Ask, Gifts.Image, out said); } catch (Exception) { } ImageSource got = null; if (b != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 144; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze(); got = i; } catch (Exception) { } /* a picture that does not open only costs the picture */ Window.Dispatcher.BeginInvoke(new Action(delegate { faceWait--; if (got != null) faces[url] = got; if (seat != null) { if (said != null) seatSaid[seat] = said; if (got != null || said != null) Seated_(); return; } if (page == "friends" && (faceWait == 0 || (DateTime.UtcNow - faceDrawn).TotalSeconds > 2)) { faceDrawn = DateTime.UtcNow; Pals_(); } })); }); } int faceWait; DateTime faceDrawn; /* the pictures come together, and not one drawing for each */
        static Pals SamplePals()
        {
            Only(); Pals p = new Pals { Account = "76561197960265729", Time = new DateTime(2026, 11, 20) }; string[] who = { "Leo|play|Lua Torta", "Bia|play|Lua Torta", "Caio|play|Frente Rubra", "Duda|on", "Nina|on", "Téo|on", "Iara|on", "Rui|off", "Lia|off", "Otto|off", "Malu|off", "Davi|off", "Cora|off" }; for (int i = 0; i < who.Length; i++) { string[] w = who[i].Split('|'); p.List.Add(new Pals.One { Id = (76561197960265731 + i).ToString(), Name = w[0], State = w[1], Game = w.Length > 2 ? w[2] : null }); } return p;
        }
        /// People write their names in every way: long, with drawings, in other alphabets.
        static string Far(int i) { string[] odd = { "꧁ Capitão Meia-Noite do Farol ꧂", "Александра", "ひかり", "xX_Trovao_do_Cerrado_Xx", "김하늘", "★ Mel ★", "O Maior Colecionador de Conchas", "سلمى" }; return i % 3 == 0 ? odd[i / 3 % odd.Length] + (i / 3 < odd.Length ? "" : " " + i) : Lang.T("Amigo ") + (i + 1); }
        /// The other states of the page: "vazio" with everybody away, "parado" with nobody in a game, "comum" as most days are, with a few online and most away, "muitos" with a long list.
        static Pals SamplePals(string state)
        {
            Only(); Pals p = SamplePals(); if (state == "vazio") foreach (Pals.One x in p.List) { x.State = "off"; x.Game = null; } if (state == "parado") foreach (Pals.One x in p.List) if (x.State == "play") { x.State = "on"; x.Game = null; } if (state == "um") foreach (Pals.One x in p.List) if (x.Name == "Bia" || x.Name == "Caio") { x.State = "off"; x.Game = null; } if (state == "comum") { for (int i = 0; i < p.List.Count; i++) { p.List[i].State = i < 5 ? "on" : "off"; p.List[i].Game = null; if (i == 1) p.List[i].Name = Far(0); if (i == 3) p.List[i].Name = Far(9); } for (int i = 0; i < 23; i++) p.List.Add(new Pals.One { Id = (76561197960266000 + i).ToString(), Name = Far(i), State = "off" }); } if (state == "muitos") { for (int i = 0; i < 120; i++) p.List.Add(new Pals.One { Id = (76561197960266000 + i).ToString(), Name = Far(i), State = i < 6 ? "play" : i < 30 ? "on" : "off", Game = i < 3 ? "Mar de Vidro" : i < 5 ? "Trem das Onze Luas" : null }); } return p;
        }
    }
}
