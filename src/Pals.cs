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
        internal static bool Good(string account) { return Regex.IsMatch(account ?? "", @"^7656\d{13}$"); }
        /// null, and why, when it did not work.
        public static Pals Fresh(string account, Func<string, string> ask, DateTime now, out string why)
        {
            why = null; if (!Good(account)) { why = Lang.T("Não achei essa conta."); return null; } try { List<One> l = Parse(ask("https://steamcommunity.com/profiles/" + account + "/friends/?l=" + Folio.Speech)); if (l == null) { why = Lang.T("A Steam não mostra os amigos desta conta para quem está de fora. Em Privacidade, na Steam, a lista de amigos precisa estar pública."); return null; } return new Pals { Account = account, Time = now, List = l }; } catch (InvalidOperationException) { why = Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); return null; }
        }
        /// Which account the person chose to look at. Nothing about the friends is kept.
        public static string Chosen(string folder) { try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) { string a = Ai.Str(Ai.Js().DeserializeObject(File.ReadAllText(f)), "Account"); return Good(a) ? a : null; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        public static void Choose(string folder, string account) { try { string f = Path.Combine(folder, Name); if (account == null) File.Delete(f); else if (Good(account)) Store.Write(f, Ai.Js().Serialize(Ai.Map("Account", account))); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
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

    /// Jogos, Amigos.
    sealed partial class Ui
    {
        Pals pals; string palAccount, palNote, shownPals; bool palBusy, allPals; List<string[]> palWho; DispatcherTimer palTimer; readonly Dictionary<string, ImageSource> faces = new Dictionary<string, ImageSource>();
        void ReadPals()
        {
            if (example || palBusy || palAccount == null) return; palBusy = true; string id = palAccount; ThreadPool.QueueUserWorkItem(delegate { string why = null; Pals p = null; try { p = Pals.Fresh(id, Gifts.Ask, DateTime.Now, out why); } catch (Exception e) { why = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { palBusy = false; if (id != palAccount) { ReadPals(); return; } if (p != null) pals = p; palNote = why; shownPals = null; if (page == "friends") Pals_(); })); });
        }
        void Pals_()
        {
            if (palWho == null) { palWho = example ? new List<string[]> { new string[] { "Ana", "ana", "76561197960265729" }, new string[] { "Leo", "leo", "76561197960265730" } } : Depot.Accounts(); palAccount = example ? "76561197960265729" : Pals.Chosen(Folder); if (example) pals = SamplePals(); }
            if (!example && (palTimer == null || !palTimer.IsEnabled)) { if (palTimer == null) { palTimer = new DispatcherTimer(); palTimer.Interval = TimeSpan.FromSeconds(90); palTimer.Tick += delegate { if (page != "friends") { palTimer.Stop(); return; } if (Window.IsVisible && Window.WindowState != WindowState.Minimized) ReadPals(); }; } palTimer.Start(); ReadPals(); }
            StringBuilder key = new StringBuilder(palAccount + palNote + palBusy + allPals + faces.Count); if (pals != null) foreach (Pals.One x in pals.List) if (x.State != "off") key.Append(x.Id).Append(x.State).Append(x.Game); if (key.ToString() == shownPals) return; shownPals = key.ToString(); StackPanel to = Get<StackPanel>("FriendsPart"); to.Children.Clear(); bool here = pals != null && pals.Account == palAccount || example; string[] me = palWho.Find(delegate(string[] w) { return w[2] == palAccount; });
            if (palAccount == null || !here)
            {
                Say("FriendsText", palAccount == null ? Lang.T("Quem está online e em qual jogo, sem abrir a Steam.") : palBusy ? Lang.T("Perguntando à Steam.") : palNote ?? ""); Part_(to, Lang.T("De qual conta"), null, delegate(StackPanel s) { if (palWho.Count == 0) { s.Children.Add(Nothing("\uE716", Lang.T("Nenhuma conta da Steam aqui"), Lang.T("Entre uma vez na Steam neste computador e volte. Uso só o número da conta."))); return; } TextBlock t = Small(Lang.T("Vai para a Steam só o número da conta, sem senha. Funciona quando a lista de amigos do perfil é pública. Os nomes não ficam guardados.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); s.Children.Add(PalRow(true)); }); Others_Pals(to); return;
            }
            List<Pals.One> play = pals.Of("play"), on = pals.Of("on"), off = pals.Of("off"); Say("FriendsText", (play.Count + on.Count == 0 ? Lang.T("Nenhum amigo online agora") : play.Count + Lang.T(" em jogo, ") + on.Count + " online") + (me == null ? "" : ", " + Lang.T("pela conta de ") + me[0]) + "." + (palNote == null ? "" : " " + palNote));
            if (play.Count > 0) Part_(to, Lang.T("Jogando agora"), null, delegate(StackPanel s) { foreach (Pals.One x in play) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Pal_(x)); } }); if (on.Count > 0) Part_(to, "Online", on.Count.ToString(), delegate(StackPanel s) { foreach (Pals.One x in on) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Pal_(x)); } });
            Part_(to, Lang.T("Offline"), off.Count.ToString(), delegate(StackPanel s) { if (off.Count == 0) s.Children.Add(Small(Lang.T("Ninguém."))); else if (allPals) { TextBlock t = Small(string.Join(", ", off.ConvertAll<string>(delegate(Pals.One x) { return x.Name; }).ToArray()) + "."); t.LineHeight = 21; t.Margin = new Thickness(0, 6, 0, 8); s.Children.Add(t); } if (off.Count > 0) { Button names = Chip(allPals ? Lang.T("Mostrar menos") : Lang.T("Ver os nomes"), delegate { allPals = !allPals; shownPals = null; Pals_(); }); names.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(names); } s.Children.Add(PalRow(false)); }); Others_Pals(to);
        }
        WrapPanel PalRow(bool first)
        {
            WrapPanel row = new WrapPanel(); foreach (string[] w in palWho) { string id = w[2]; if (!first && id == palAccount) continue; row.Children.Add(Chip(Lang.T("Ver os de ") + w[0], delegate { if (example) return; palAccount = id; palNote = null; pals = null; Pals.Choose(Folder, id); shownPals = null; ReadPals(); Pals_(); })); } if (palAccount != null) { row.Children.Add(Chip(Lang.T("Atualizar"), delegate { ReadPals(); })); row.Children.Add(Chip(Lang.T("Parar de mostrar"), delegate { if (example) return; Pals.Choose(Folder, null); palAccount = palNote = null; pals = null; shownPals = null; Pals_(); })); } return row;
        }
        void Others_Pals(StackPanel to) { TextBlock t = Small(Lang.T("Nas outras lojas não achei uma lista de amigos que dê para ler sem entrar na conta, então elas não aparecem aqui.")); t.LineHeight = 19; t.Margin = new Thickness(4, 14, 0, 0); to.Children.Add(t); }
        FrameworkElement Pal_(Pals.One x)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); Border f = new Border(); f.Width = f.Height = 36; f.CornerRadius = new CornerRadius(9); f.Margin = new Thickness(0, 0, 12, 0); ImageSource pic; if (x.Face != null && faces.TryGetValue(x.Face, out pic) && pic != null) f.Background = Filled(pic); else { f.SetResourceReference(Border.BackgroundProperty, "Chosen"); TextBlock i = new TextBlock(); i.Text = x.Name.Substring(0, char.IsHighSurrogate(x.Name[0]) && x.Name.Length > 1 ? 2 : 1).ToUpperInvariant(); i.FontWeight = FontWeights.SemiBold; i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; f.Child = i; Face_(x.Face); } d.Children.Add(f);
            Button b = Act(Lang.T("Conversar"), delegate { string door = Pals.Door(x); if (!example && door != null) try { System.Diagnostics.Process.Start(door); } catch (System.ComponentModel.Win32Exception) { } }); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(12, 0, 0, 0); b.ToolTip = Lang.T("Abre a conversa na Steam"); AutomationProperties.SetName(b, Lang.T("Conversar com ") + x.Name); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; TextBlock n = new TextBlock(); n.Text = x.Name; n.FontWeight = FontWeights.SemiBold; n.TextTrimming = TextTrimming.CharacterEllipsis; p.Children.Add(n); if (x.State == "play") { TextBlock g = Small(x.Game ?? Lang.T("Em um jogo")); g.TextTrimming = TextTrimming.CharacterEllipsis; g.TextWrapping = TextWrapping.NoWrap; p.Children.Add(g); } d.Children.Add(p); return d;
        }
        /// A small picture from the address of Steam only, asked once while the window is open.
        void Face_(string url) { if (example || url == null || faces.ContainsKey(url) || faces.Count > 200) return; faces[url] = null; ThreadPool.QueueUserWorkItem(delegate { byte[] b = Gifts.Image(url); ImageSource got = null; if (b != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 72; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze(); got = i; } catch (Exception) { } /* a picture that does not open only costs the picture */ if (got != null) Window.Dispatcher.BeginInvoke(new Action(delegate { faces[url] = got; shownPals = null; if (page == "friends") Pals_(); })); }); }
        static Pals SamplePals() { Only(); return new Pals { Account = "76561197960265729", Time = new DateTime(2026, 11, 20), List = new List<Pals.One> { new Pals.One { Id = "76561197960265731", Name = "Leo", State = "play", Game = "Lua Torta" }, new Pals.One { Id = "76561197960265732", Name = "Bia", State = "play", Game = "Mar de Vidro" }, new Pals.One { Id = "76561197960265733", Name = "Duda", State = "on" }, new Pals.One { Id = "76561197960265734", Name = "Rui", State = "off" } } }; }
    }
}
