using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BoxBox
{
    /// The other pages while they have nothing of their own, made of the same pieces as the first six.
    sealed partial class Ui
    {
        // ---- live: before the first match, what is going to happen when a game opens
        StackPanel nowBare; string nowBareSaid;
        void BareNow_(Stats s, bool on)
        {
            Grid row = Get<Grid>("PlayRow"); row.Visibility = If(!on); if (nowBare == null) { if (!on) return; nowBare = new StackPanel(); nowBare.Margin = new Thickness(0, 14, 0, 0); StackPanel all = (StackPanel)row.Parent; all.Children.Insert(all.Children.IndexOf(row) + 1, nowBare); } nowBare.Visibility = If(on); if (!on) { nowBareSaid = null; return; }
            int games = Handy_().Count; int hz = HzNow_, best = HzBest_; string key = config.GameMode + "|" + config.Calm + config.Overlay + T.Own + T.Replay + s.Ready + hz + best + "|" + games + "|" + Moment_.ToString("ddHH") + dark; if (key == nowBareSaid) return; nowBareSaid = key; Border given = games == 0 ? Given__() : null, when = Opening__(s, hz, best); Again_(nowBare, delegate { nowBare.Children.Clear(); Put_(nowBare, given == null ? (FrameworkElement)when : Fold__(720, 1, 1, given, when)); });
        }
        Border Opening__(Stats s, int hz, int best)
        {
            StackPanel all = new StackPanel(); all.Children.Add(Top_(Lang.T("Quando um jogo abrir"), null)); UniformGrid g = Fitted_(340); g.Margin = new Thickness(0, 4, -26, -4); Action<string, string, string, string, Action> one = delegate(string glyph, string name, string now, string way, Action go) { Button b = way == null ? null : Act(way, delegate { if (!example) go(); }); if (b != null) AutomationProperties.SetName(b, way + ": " + name); FrameworkElement e = Line__(Glyph__(glyph), name, now, b); e.Margin = new Thickness(0, 9, 26, 9); g.Children.Add(e); };
            one("\uE9D9", Lang.T("Conto cada quadro"), s.Ready ? Lang.T("Liberado neste computador") : Lang.T("Falta o Liberar, aqui em cima"), null, null); if (config.Has("pc")) one("\uE7FC", Lang.T("Modo Jogo"), config.GameMode ? config.Calm ? Lang.T("Ligado, e acalma os programas de fundo") : Lang.T("Ligado") : Lang.T("Desligado"), Lang.T("Mudar"), delegate { Page("machine"); }); one("\uE7F4", Lang.T("Overlay"), config.Overlay == 0 ? Lang.T("Desligado") : Hud.Levels[Math.Min(Hud.Levels.Length - 1, config.Overlay)], config.Overlay == 0 ? Lang.T("Ligar") : Lang.T("Mudar"), delegate { Page("hud"); }); one("\uE8B2", Lang.T("Gravador"), !T.Own ? Lang.T("Desligado") : T.Replay ? string.Format(Lang.T("Guarda os últimos {0} s"), T.Seconds) : Lang.T("Só quando você pedir"), T.Own ? Lang.T("Mudar") : Lang.T("Ver"), delegate { Page("reels"); }); if (hz > 0) one("\uE7F4", string.Format(Lang.T("Tela em {0} Hz"), hz), best > hz * 1.05 ? Lang.T("Aceita ") + best + " Hz" : Lang.T("No máximo dela"), best > hz * 1.05 ? Lang.T("Mudar") : null, delegate { Settings_("ms-settings:display-advanced"); });
            all.Children.Add(g); return Slab_(all);
        }

        // ---- free: each place that was asked, and what it said
        Border Looked__(bool asking, bool lost, int others)
        {
            StackPanel s = new StackPanel(); DateTime when = Store.Time(gifts.Time); s.Children.Add(Top_(Lang.T("Onde eu olhei"), when == DateTime.MinValue || asking ? null : Small(Talk.Upper(Clock.When(when, Moment_))))); UniformGrid g = Fitted_(300); g.Margin = new Thickness(0, 5, -26, -4); foreach (string[] x in new string[][] { new string[] { "Epic Games", "Epic Games", Gifts.Front }, new string[] { "Steam", "Steam", "https://store.steampowered.com/search/?maxprice=free&specials=1" }, new string[] { "GamerPower", Lang.T("Outras lojas"), Gifts.Credit } })
            {
                string link = x[2]; bool mute = lost || gifts.Silent.Contains(x[0]), list = x[0] == "GamerPower"; string say = asking ? Lang.T("Perguntando agora") : mute ? Lang.T("Não respondeu") : list ? others > 0 ? Count(others, Lang.T("jogo"), Lang.T("jogos")) : Lang.T("Nenhuma promoção agora") : Lang.T("Nenhum jogo pago de graça agora"); FrameworkElement mark = list ? Glyph__("\uE8EC") : Logo(Shops.Of(x[0]), 22, "Text"); mark.Width = 24; Button b = Act(Lang.T("Abrir"), delegate { Open(link); }); AutomationProperties.SetName(b, Lang.T("Abrir") + " " + x[1]); FrameworkElement e = Line__(!asking && mute ? Sure__(false) : mark, x[1], say, b); e.Margin = new Thickness(0, 9, 26, 9); g.Children.Add(e);
            }
            s.Children.Add(g); return Slab_(s);
        }

        // ---- gallery: before the first recording, how each thing is and where it is changed
        Border FirstReel__()
        {
            StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("Antes da primeira gravação"), null)); Action set = delegate { reelTurn.SelectedIndex = 1; }; Func<string, FrameworkElement> to = delegate(string name) { Button b = Act(Lang.T("Mudar"), set); AutomationProperties.SetName(b, Lang.T("Mudar") + ": " + name); return b; }; int bare = 0; foreach (int k in new int[] { H.KeyFilm, H.KeyLast, H.KeyPhoto }) if (k == 0) bare++; string home = example ? @"D:\Vídeos\Box Box" : T.Home; Loads.Room room = Rooms_().Find(delegate(Loads.Room r) { return home.StartsWith(r.Disk, StringComparison.OrdinalIgnoreCase); });
            string keys = Lang.T("Atalhos"), where = Lang.T("Pasta"), past = Lang.T("O que acabou de passar"); s.Children.Add(Line__(Glyph__("\uE765"), keys, bare == 0 ? Lang.T("Os três já têm tecla") : bare == 1 ? Lang.T("Falta 1 de 3") : string.Format(Lang.T("Faltam {0} de 3"), bare), to(keys))); s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE8B7"), where, home + (room == null ? "" : ", " + Drawer.Size(room.Free) + Lang.T(" livres")) + (T.MostGb > 0 ? ". " + string.Format(Lang.T("Uso até {0} GB"), T.MostGb) : ""), to(where))); s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE81C"), past, T.Replay || example ? string.Format(Lang.T("Guarda os últimos {0} s"), T.Seconds) : Lang.T("Desligado"), to(past)));
            string caught = example ? "x" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Captures"); if (example || Directory.Exists(caught)) { s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE8B2"), Lang.T("Vídeos do gravador do Windows"), Lang.T("Ficam em outra pasta, Vídeos, Capturas."), Act(Lang.T("Abrir"), delegate { Open(caught); }))); } return Slab_(s);
        }

        // ---- alerts: what is watched while a game is open, each one with how it is now
        Border Watch__(Stats s)
        {
            List<FrameworkElement> l = new List<FrameworkElement>(); if (s.CpuTemp > 0) l.Add(Reading__(Lang.T("Processador"), Num(s.CpuTemp, "0") + "°", s.Ceiling > 0 ? string.Format(Lang.T("Aviso no teto de {0} °C"), Num(s.Ceiling, "0")) : Lang.T("Aviso no teto dele"), s.CpuHot)); if (s.GpuTemp > 0) l.Add(Reading__(Lang.T("Placa de vídeo"), Num(s.GpuTemp, "0") + "°", Lang.T("Aviso perto de desligar"), s.GpuHot)); if (s.FreeGb >= 0 && s.TotalGb > 0) l.Add(Reading__(Lang.T("RAM livre"), Num(s.FreeGb, "0.0") + " GB", string.Format(Lang.T("Aviso abaixo de {0} GB"), Num(Stats.LowMemory, "0.0")), s.FreeGb < Stats.LowMemory)); if (s.VideoTotal > 0) l.Add(Reading__(Lang.T("Memória de vídeo"), Num(s.VideoTotal - s.VideoUsed, "0.0") + " GB", Lang.T("Aviso quase cheia"), false)); int hz = HzNow_; if (hz > 0) l.Add(Reading__(Lang.T("Tela"), hz + " Hz", Lang.T("Aviso se o FPS travar abaixo"), false)); if (l.Count == 0) return null;
            StackPanel all = new StackPanel(); all.Children.Add(Top_(Lang.T("Com um jogo aberto, eu acompanho"), Small(Lang.T("Como está agora")))); UniformGrid g = Fitted_(205); g.Margin = new Thickness(0, 12, -18, -8); foreach (FrameworkElement e in l) { e.Margin = new Thickness(0, 0, 18, 12); g.Children.Add(e); } all.Children.Add(g); return Slab_(all);
        }

        // ---- memories: what is known without anybody telling it, because it is read here
        void ReadHere__(StackPanel to)
        {
            if (cpuName == "" && gpuName == "") Names_(); List<string[]> l = new List<string[]>(); string pc = string.Join(", ", new List<string> { cpuName, gpuName, last.TotalGb > 0 ? Num(Math.Round(last.TotalGb), "0") + " GB de RAM" : "" }.FindAll(delegate(string x) { return x != ""; }).ToArray()); if (pc != "") l.Add(new string[] { Lang.T("Computador"), pc.Replace(" GB de RAM", Lang.T(" GB de RAM")) }); List<string> disks_ = Rooms_().ConvertAll<string>(delegate(Loads.Room r) { return r.Disk + " " + Drawer.Size(r.Free) + Lang.T(" livres"); }); if (disks_.Count > 0) l.Add(new string[] { Lang.T("Discos"), string.Join(", ", disks_.ToArray()) });
            string most = null; foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && g.Value.Minutes > 0 && (most == null || g.Value.Minutes > book.Games[most].Minutes)) most = g.Key; if (most != null && config.Has("games")) l.Add(new string[] { Lang.T("Mais jogado"), book.Games[most].Name + ", " + Long(book.Games[most].Minutes * 60) }); if (l.Count == 0) return;
            Part_(to, Lang.T("O que eu já leio aqui, sem você contar"), null, delegate(StackPanel s) { foreach (string[] x in l) { if (s.Children.Count > 1) s.Children.Add(Rule()); TextBlock v = new TextBlock(); v.Text = Tied(x[1]); v.TextWrapping = TextWrapping.Wrap; v.FontSize = 15.5; s.Children.Add(Fact_(x[0], v)); } });
        }

        // ---- tests of the agent
        void BareTrial_(StackPanel to, string bad, string at, bool open, Action home, Action read)
        {
            if (bad != null) Put_(to, Band__("\uE783", Lang.T("Não consegui ler as medições"), bad + Lang.T(" Nada foi apagado."), Strong_(Lang.T("Tentar de novo"), read))); StackPanel s = new StackPanel(); s.Children.Add(Top_(bad != null ? Lang.T("Onde eu procuro") : Lang.T("Nenhuma medição gravada ainda"), null)); if (bad == null) { TextBlock t = Small(Lang.T("As medições do agente só são gravadas quando quem mede pede. Quando houver uma, ela aparece aqui sozinha.")); t.FontSize = 14; t.LineHeight = 20; t.Margin = new Thickness(0, 4, 0, 8); s.Children.Add(t); }
            s.Children.Add(Line__(Glyph__("\uE838"), Lang.T("Pasta das medições"), at, Side(open ? Act(Lang.T("Abrir"), delegate { Open(at); }) : new Button { Visibility = Visibility.Collapsed }, Act(Lang.T("Escolher outra"), TrialFolder_)))); if (home != null) { s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE7A7"), Lang.T("Pasta do Box Box"), Lang.T("A que fica junto do programa."), Act(Lang.T("Voltar"), home))); } Put_(to, Slab_(s)); Put_(to, TrialKey_());
        }

        // ---- controls: what the first profile would keep, as it is now
        FrameworkElement Keeps__()
        {
            Preset p = Preset.Of(config, "", false); List<FrameworkElement> l = new List<FrameworkElement>(); string off = Lang.T("Desligado"); Action<string, string> one = delegate(string n, string v) { FrameworkElement e = Part__(n, v, null, false); e.Margin = new Thickness(0, 6, 18, 6); l.Add(e); }; if (config.Has("pc")) { int m = p.PowerMode >= 0 ? p.PowerMode : last.Mode; if (!plainBoard) { if (m >= 0) one(Lang.T("Energia"), Active.Modes[Math.Min(3, m)]); one(Lang.T("Ventoinhas"), new string[] { Lang.T("Automático"), Lang.T("Nos jogos"), Lang.T("Máximo"), Lang.T("Pelo calor") }[Math.Max(0, Math.Min(3, p.FanMode))]); if (p.Ceiling > 0) one(Lang.T("Temperatura máxima"), p.Ceiling + " °C"); } one(Lang.T("Placa de vídeo"), p.GpuTune && p.GpuOffset > 0 ? "+" + p.GpuOffset + " MHz" : Lang.T("Original")); one(Lang.T("Modo Jogo"), p.GameMode ? Lang.T("Ligado") : off); }
            one(Lang.T("Overlay"), p.Overlay == 0 ? off : Hud.Levels[Math.Min(Hud.Levels.Length - 1, p.Overlay)]); if (HasBoard) one(Lang.T("Luz do teclado"), p.Light ? EffectInfo.Get(p.Effect).Name : Lang.T("Apagada")); UniformGrid g = Fitted_(150); g.Margin = new Thickness(0, 3, -18, 7); foreach (FrameworkElement e in l) g.Children.Add(e); return g;
        }

        // ---- pages whose drawing is decided somewhere else: each one here is a card or a page of its own, that takes one line to be put in its place
        /// Two of them have a fixed place in the window, and the picture puts them there.
        void Apart_(string page) { if (page == "hud") { StackPanel p = Get<StackPanel>("HudPart"); StackPanel on = (StackPanel)p.Parent; FrameworkElement e = BareHud_(); e.Margin = new Thickness(0, 0, 0, 14); on.Children.Insert(on.Children.IndexOf(p), e); } else if (page == "desk") { StackPanel info = Get<StackPanel>("MouseInfo"); info.Children.Clear(); info.Children.Add(BareDesk_()); } }

        /// The conversation, for who never talked to him: questions that already have an answer here, with the answer of now, and what he does.
        FrameworkElement BareTalk_(List<string> does)
        {
            StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("Isto eu já sei responder"), null)); List<string[]> l = new List<string[]>(); List<string> pc = new List<string>(); if (last.CpuTemp > 0) pc.Add(Num(last.CpuTemp, "0") + Lang.T(" °C no processador")); if (last.FreeGb >= 0) pc.Add(Num(last.FreeGb, "0.0") + Lang.T(" GB de RAM livres")); if (pc.Count > 0) l.Add(new string[] { "\uE977", Lang.T("Como está o PC?"), string.Join(", ", pc.ToArray()) }); List<Loads.Room> rooms = Rooms_(); if (rooms.Count > 0) l.Add(new string[] { "\uEDA2", Lang.T("Quanto espaço tenho livre?"), Drawer.Size(rooms[0].Free) + Lang.T(" livres em ") + rooms[0].Disk }); if (config.Has("games")) { List<Freebie> free = Given_(); if (free.Count > 0) l.Add(new string[] { "\uE8EC", Lang.T("Que jogos estão de graça?"), string.Join(", ", free.ConvertAll<string>(delegate(Freebie f) { return f.Title; }).ToArray()) }); }
            foreach (string[] x in l) { string say = x[1]; if (s.Children.Count > 1) s.Children.Add(Rule()); Button b = Act(Lang.T("Perguntar"), delegate { if (!example) AskFor(say); }); AutomationProperties.SetName(b, Lang.T("Perguntar") + ": " + say); s.Children.Add(Line__(Glyph__(x[0]), say, x[2], b)); } StackPanel can = new StackPanel(); can.Children.Add(Top_(Lang.T("Isto eu faço para você"), null)); foreach (string x in does) { string say = x; if (can.Children.Count > 1) can.Children.Add(Rule()); Button b = Act(Lang.T("Usar"), delegate { Put_(say); }); AutomationProperties.SetName(b, Lang.T("Usar") + ": " + say); can.Children.Add(Line__(null, say, null, b)); } return Fold__(720, 1.2, 1, Slab_(s), Slab_(can));
        }
        /// The advices before the first hour measured: how much is left, which game to open, and what can be put right today without measuring.
        void BareAdvice_(StackPanel to, Sommelier r)
        {
            Put_(to, Hours_(r)); StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("O que já dá para conferir hoje"), null)); int hz = HzNow_, best = HzBest_; if (hz > 0) { bool low = best > hz * 1.05; s.Children.Add(Line__(Sure__(!low), string.Format(Lang.T("Tela em {0} Hz"), hz), low ? Lang.T("Aceita ") + best + " Hz" : Lang.T("No máximo dela"), low ? Act(Lang.T("Mudar"), delegate { Settings_("ms-settings:display-advanced"); }) : null)); } foreach (Loads.Room x in Rooms_()) { bool tight = x.Free < x.All / 10; s.Children.Add(Line__(Sure__(!tight), Lang.T("Disco ") + x.Disk.TrimEnd(':'), Drawer.Size(x.Free) + Lang.T(" livres") + (tight ? Lang.T(", quase cheio") : ""), tight ? Act(Lang.T("Ver"), delegate { Settings_("ms-settings:storagesense"); }) : null)); } if (last.FreeGb >= 0) s.Children.Add(Line__(Sure__(last.FreeGb >= Stats.LowMemory), "RAM", Num(last.FreeGb, "0.0") + Lang.T(" GB livres"), null)); Put_(to, Fold__(720, 1, 1, Slab_(s), Meanwhile__(Lang.T("Um jogo para começar a contar"), 4)));
        }
        /// The cameras, beside the form: what the network already showed, and the kinds that work.
        Border BareCams_(Lan w)
        {
            StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("Não sabe o endereço?"), null)); int here = w == null ? 0 : w.All.FindAll(delegate(Thing t) { return t.Here; }).Count; bool seen = w != null && w.When != null; s.Children.Add(Line__(Glyph__("\uE968"), seen ? Count(here, Lang.T("aparelho na sua rede"), Lang.T("aparelhos na sua rede")) : Lang.T("Ainda não olhei a sua rede"), seen ? Lang.T("Nenhum respondeu como câmera. ") + Lang.T("Última olhada ") + Talk.Lower(Clock.When(Store.Time(w.When), Moment_)) : Lang.T("Um ou dois minutos, e nada sai do computador."), Act(Lang.T("Procurar"), delegate { if (example) return; Page("net"); LookAt_(false); }))); foreach (string[] x in new string[][] { new string[] { "ONVIF", Lang.T("Vídeo, giro e posições. Intelbras, Hikvision, Dahua, TP-Link Tapo e muitas outras.") }, new string[] { "RTSP", Lang.T("Só o vídeo, quando a câmera dá um endereço que começa com rtsp.") }, new string[] { Lang.T("Foto pela rede"), Lang.T("Câmeras simples, que mostram uma foto em um endereço.") } }) { s.Children.Add(Rule()); s.Children.Add(Line__(null, x[0], x[1], null)); } return Slab_(s);
        }
        /// The overlay while it is off: what it would show right now, and the level that turns it on.
        Border BareHud_()
        {
            StackPanel s = new StackPanel(); s.Children.Add(Top_(config.Overlay == 0 ? Lang.T("Desligado. Ligado, ele mostraria isto agora") : Lang.T("O que ele mostra agora"), null)); UniformGrid now = Fitted_(190); now.Margin = new Thickness(0, 12, -18, 0); now.Children.Add(Reading__("FPS", "–", Lang.T("Conta com um jogo aberto"), false)); if (last.CpuTemp > 0) now.Children.Add(Reading__(Lang.T("Processador"), Num(last.CpuTemp, "0") + "°", last.CpuMhz > 0 ? Num(last.CpuMhz / 1000.0, "0.0") + " GHz" : null, last.CpuHot)); if (last.GpuTemp > 0) now.Children.Add(Reading__(Lang.T("Placa de vídeo"), Num(last.GpuTemp, "0") + "°", last.GpuMhz > 0 ? Num(last.GpuMhz, "0") + " MHz" : null, last.GpuHot)); if (last.FreeGb >= 0) now.Children.Add(Reading__(Lang.T("RAM livre"), Num(last.FreeGb, "0.0") + " GB", string.Format(Lang.T("De {0} GB"), Num(last.TotalGb, "0.0")), last.FreeGb < Stats.LowMemory)); s.Children.Add(now);
            ListBox l = new ListBox(); l.Style = (Style)Window.Resources["Tiles"]; l.Margin = new Thickness(0, 16, 0, 0); AutomationProperties.SetName(l, Lang.T("Quanto ele mostra")); for (int i = 0; i < Hud.Levels.Length; i++) { ListBoxItem x = new ListBoxItem(); x.Content = Hud.Levels[i]; BoxBox.Tile.SetGlyph(x, LevelSigns[i]); BoxBox.Tile.SetNote(x, Hud.Notes[i]); AutomationProperties.SetName(x, Hud.Levels[i]); AutomationProperties.SetHelpText(x, Hud.Notes[i]); l.Items.Add(x); } l.SelectedIndex = config.Overlay; l.SelectionChanged += delegate { if (l.SelectedIndex >= 0 && l.SelectedIndex != config.Overlay) Level_(l.SelectedIndex); }; s.Children.Add(l); return Slab_(s);
        }
        /// The devices of the house before the first look: the two that Windows already tells, and the button that finds the others.
        Border BareNet_(string bad)
        {
            StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("Aparelhos em casa"), null)); if (bad != null) s.Children.Add(Note_(bad, "Hot")); if (netWire != null) { s.Children.Add(Line__(Glyph__("\uE977"), Lang.T("Este computador"), netWire[0], null)); if (netWire[1] != null) { string gate = netWire[1]; s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE839"), Lang.T("Roteador"), gate, Act(Lang.T("Abrir o painel"), delegate { if (!example) Open("http://" + gate); }))); } s.Children.Add(Rule()); }
            s.Children.Add(Line__(Glyph__("\uE721"), Lang.T("E os outros?"), Lang.T("Nome, fabricante e porta aberta de cada um. Um ou dois minutos, e nada sai do computador."), Strong_(Lang.T("Olhar agora"), delegate { if (!example) LookAt_(false); }))); return Slab_(s);
        }
        /// The desk without a mouse that can be talked to: what is here, and what the mouse needs to appear.
        FrameworkElement BareDesk_()
        {
            StackPanel s = new StackPanel(); string[] w = MouseBlank(new MouseState { Where = "none" }); s.Children.Add(Large_(w[0], 20)); ((TextBlock)s.Children[0]).TextWrapping = TextWrapping.Wrap; FrameworkElement plug = Line__(Glyph__("\uE962"), Lang.T("No cabo ou no receptor"), Lang.T("Ligue na USB, e ele aparece aqui sozinho."), null); plug.Margin = new Thickness(0, 14, 0, 9); s.Children.Add(plug); s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE702"), Lang.T("Por Bluetooth"), Lang.T("Só os que falam a língua da marca por ele."), Act(Lang.T("Ver no Windows"), delegate { Settings_("ms-settings:bluetooth"); }))); s.Children.Add(Rule()); s.Children.Add(Line__(Glyph__("\uE713"), Lang.T("Mouse de outra marca"), Lang.T("Velocidade e botões ficam no Windows."), Act(Lang.T("Abrir"), delegate { Settings_("ms-settings:mousetouchpad"); }))); return s;
        }
    }
}
