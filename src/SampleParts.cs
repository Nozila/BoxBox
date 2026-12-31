using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// The parts of the pages that only show up in some computers, for the pictures: two accounts in one store, programs that may be games, the driver, the wish list of GOG, repeated recordings, what opens with Windows. Everything is invented.
    sealed partial class Ui
    {
        bool manyHands_; /* four agents at once, to see their marks side by side */ bool covers_; /* invented covers, to see a game that has its own picture */ string sampleAt, sampleNote; bool sampleDoubts;
        void SampleParts(List<string> w)
        {
            if (w.Contains("novo")) SamplePair_(w); if (w.Contains("corpos")) SampleBodies_();
            foreach (string x in w)
            {
                if (x == "somenu") menuOnly_ = true; if (x == "day" && diary.Money.Count > 0) { Only(); diary.Money.Add(new Spend { Value = 812.4m, Title = Lang.T("Mercado"), Group = "Mercado", Time = "2026-11-14 10:00:00" }); } if (x.StartsWith("aba=")) netTab = x[4] - '0'; if (x == "foco=dia") sampleDay_ = true; else if (x.StartsWith("foco=")) focus_ = x.Substring(5); if (x.StartsWith("hub=")) hubSample_ = x.Substring(4); if (x == "capa") covers_ = true; if (x == "capas") drawn_ = true; jacketArt.Clear(); coverAsked.Clear(); if (x == "agentes") manyHands_ = true; if (x.StartsWith("efeito=")) config.Effect = x.Substring(7); if (x.StartsWith("tom=")) config.Warmth = x[4] - '0'; if (x.StartsWith("aperta=")) foreach (string k in x.Substring(7).Split('+')) Keybed.SampleDown.Add(int.Parse(k)); if (x.StartsWith("perto=")) sampleNear_ = x.Substring(6); if (x == "casa") /* what a computer in real use shows: a big library, no match open, the card at rest, a long notice and only one game to update */
                {
                    Only(); sampleRest_ = true; warmGpu_ = 56; List<Owned.Title> shelf_ = new List<Owned.Title>(); for (int i = 0; i < 1665; i++) shelf_.Add(new Owned.Title { Name = Lang.T("Jogo de exemplo ") + (i + 1), Source = "Steam", App = "99" + i }); Shelve(shelf_, 0); foreach (Insight i in book.Insights) if (i.Title != null) i.Title = i.Title.Replace(" 6 ", " 19 ").Replace(" 4 ", " 12 "); foreach (string t in new string[] { Lang.T("A memória RAM ficou cheia em 3 partidas"), Lang.T("Dois programas abrem com o Windows e pesam no jogo"), Lang.T("O driver de vídeo tem versão nova"), Lang.T("O disco C: está com pouco espaço") }) book.Insights.Add(new Insight { Title = t, Text = t, Kind = "warn", Weight = 60 });
                    loads = new List<Loads.Load> { new Loads.Load { Name = "Arena de Papel", Source = "Steam", App = "9999995", State = "old", Size = 96L << 30, Disk = "D:" } }; diary.Talk.Add(new Line { Text = Lang.T("O driver da placa de vídeo caiu, 22:55, Mar de Vidro aberto. O Windows religou a placa sozinho e o jogo continuou. É a terceira vez nesta semana, sempre com o clock acima de 2.400 MHz. Quer que eu mostre as três lado a lado?"), Time = Store.Stamp(Moment_.AddMinutes(-3)), Topic = "day" });
                }
                if (x == "cheio") { Only(); foreach (Chore c in diary.Chores) c.On = true; foreach (string t in new string[] { Lang.T("Prefiro jogar com legenda em português e o volume da voz mais alto que o da música"), Lang.T("Meu teclado é sem fio"), Lang.T("Treino às segundas e quintas") }) diary.Memories.Add(new Jot { Text = t }); cams = SampleCams(); foreach (string t in new string[] { Lang.T("Garagem"), Lang.T("Corredor da lavanderia") }) cams.All.Add(new Cam { Id = "0c0c0c" + cams.All.Count, Name = t, Ip = "192.168.0.23", Shot = "http://192.168.0.23/foto.jpg" }); loads = SampleLoads(); loads[0].Name = "Trem das Onze Luas: Edição Completa"; }
                if (x == "starts") { startsOpen = true; organ = "windows"; organPicked = true; sampleAt = "starts"; } if (x == "duvidas") { Only(); sampleDoubts = true; Installed.Doubts = new List<string[]> { new string[] { "Mesa de Luz", @"X:\exemplo\Jogos\Mesa de Luz\mesa.exe" }, new string[] { "Vento Norte", @"X:\exemplo\Jogos\Vento Norte\vento.exe" } }; }
                if (x == "duas" || x == "aviso") { Only(); Installed.Entry e = new Installed.Entry(); e.Game = new GameInfo(); e.Game.Name = "Porta Dupla"; e.Game.Source = "Steam"; e.Game.App = "9999984"; e.Game.Path = @"X:\exemplo\steamapps\common\Porta Dupla\porta.exe"; onDisk["portal-2"] = e; game = "portal-2"; sampleAt = "GameOwners"; if (x == "aviso") sampleNote = Turnstile.Before(new string[] { "Leo", "leo", "leo", "0" }, "Lua Torta") + Lang.T(" Para trocar mesmo assim, peça de novo."); }
                if (x.StartsWith("driver=")) { sampleAt = "DriverCard"; string how = x.Substring(7); news = SampleNews(); newsAt = Store.Stamp(DateTime.Now.AddHours(-1)); if (how == "lendo") asking = true; else if (how == "igual") news = new DriverNews { Version = "598.12", Date = news.Date }; else if (how == "falha") { news = new DriverNews { Problem = Lang.T("A pergunta para a NVIDIA falhou. Confira a internet e tente de novo.") }; newsAt = null; } else if (how == "notas") driverAll = true; }
                if (x.StartsWith("gog=")) { sampleAt = "gog"; string how = x.Substring(4); if (how == "novo") gogWish = new Wishes(); else if (how != "") { gogWish = new Wishes { Account = "ana" }; if (how == "lendo") gogAsking = true; else if (how == "falha") gogNote = Lang.T("A GOG não mostrou essa lista. Confira o nome e veja se a lista está aberta para todos na Privacidade da GOG."); } }
                if (x.StartsWith("voltas=")) { sampleAt = "LapBox"; string how = x.Substring(7); if (how == "uma") chosen = book.Tests.Find(delegate(Test t) { return t.Key == "battlefield-6"; }); else { double[] ms = { 23.3, 23.0, 26.2 }; for (int i = 0; i < ms.Length; i++) book.Tests.Insert(0, Imagined("gta-vi", "Vale Neon", null, "2026-12-25 17:0" + (i + 1) + ":00", ms[i], true, 11 + i)); chosen = book.Tests[0]; } }
                if (x == "arquivo=lendo") LapSay(Lang.T("Lendo o arquivo.")); if (x == "arquivo=falha") LapSay(Lang.T("O Windows não deixou ler esse arquivo."));
            }
        }
        /// How far down the part that was asked for is. The top of the page stays free, because the menu floats over it.
        double SampleDown(ScrollViewer v, double scroll)
        {
            if (sampleNote != null) Say("PickNote", sampleNote); if (sampleAt == null) return scroll; string title = sampleAt == "gog" ? Lang.T("Lista de desejos da GOG") : null; FrameworkElement e = title == null ? Window.FindName(sampleAt) as FrameworkElement ?? Titled_(v, null) : Titled_(v, title); return e == null || !v.IsAncestorOf(e) ? scroll : Math.Max(0, e.TranslatePoint(new Point(), v).Y + v.VerticalOffset - 110);
        }
        FrameworkElement Titled_(DependencyObject o, string title)
        {
            FrameworkElement e = o as FrameworkElement; TextBlock t = o as TextBlock; if (title == null ? e != null && e.Tag as string == sampleAt : t != null && t.Text == title) return e; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { FrameworkElement f = Titled_(VisualTreeHelper.GetChild(o, i), title); if (f != null) return f; } return null;
        }
    }
}
