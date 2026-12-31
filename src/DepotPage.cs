using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// Downloads, the part that works with the store closed: get SteamCMD, sign in, ask what is out of date and bring it.
    sealed partial class Ui
    {
        Depot.Work depotOf; List<string[]> depotWho; string depotAt = "", depotNote, depotLast = ""; bool picking, depotHere; // depotAt: what is being done now, "" when nothing; depotLast: what depotNote is about, to be said beside the button that began it, "" for a download
        void Direct_(StackPanel to)
        {
            if (example) { depotHere = true; depotOf = depotOf ?? new Depot.Work { Account = "ana", Proven = "ana", Seen = Store.Stamp(Moment_.AddMinutes(-12)) }; depotWho = depotWho ?? new List<string[]> { new string[] { "Ana", "ana", "1" }, new string[] { "Leo", "leo", "2" } }; } else { depotOf = Depot.Read(); depotHere = Depot.Here; if (depotWho == null) depotWho = Depot.Accounts(); }
            if (!example && Library.SteamFolder() == null) return; string[] me = depotWho.Find(delegate(string[] w) { return w[1] == depotOf.Proven; }); bool ready = depotHere && depotOf.Proven != null;
            Part_(to, Lang.T("Sem abrir a Steam"), ready ? (me == null ? depotOf.Proven : me[0]) : null, delegate(StackPanel s)
            {
                string say = depotAt == "sign" && !depotHere ? Lang.T("Baixando o SteamCMD da Valve.") : depotAt == "sign" ? Lang.T("Entre na janela do SteamCMD. A senha vai do teclado para a Valve: o Box Box não lê aquela janela.") : !depotHere ? Lang.T("O SteamCMD é o programa da própria Valve para baixar jogos sem a loja. Com ele o Box Box procura, baixa, pausa e continua daqui. Ele vem junto na primeira vez que for preciso: menos de 1 MB da Valve, e depois ele mesmo se completa.") : !ready ? Lang.T("Procurar atualizações já funciona. Para baixar, escolha a conta e digite a senha na janela do SteamCMD.") : Lang.T("Baixo com a Steam fechada. Para jogar, muitos jogos ainda pedem que ela esteja aberta por trás.");
                TextBlock t = Small(say); t.LineHeight = 19; t.Margin = new Thickness(0, 0, 0, 12); /* the title brings its own space, and the other stores start at the same line */ s.Children.Add(t); WrapPanel row = new WrapPanel(); if (depotAt == "")
                {
                    {
                        if (!ready || picking) foreach (string[] w in depotWho) { string id = w[1]; Button b = Chip(Lang.T("Entrar como ") + w[0], delegate { picking = false; Depot_("sign", delegate { string no = Depot.Need(); if (no != null) return no; depotHere = true; return Depot.SignIn(id) ? Lang.T("Entrada feita. O SteamCMD guarda a sessão, sem a senha.") : Lang.T("A entrada não terminou. Confira a senha e o código do Steam Guard e tente de novo."); }); }); row.Children.Add(b); } else row.Children.Add(Chip(Lang.T("Trocar de conta"), delegate { picking = true; Loads_(); }));
                        if (!ready && depotWho.Count == 0) s.Children.Add(Small(Lang.T("Nenhuma conta entrou na Steam neste computador ainda."))); if (picking) row.Children.Add(Chip(Lang.T("Remover o SteamCMD"), delegate { picking = false; Depot_("gone", delegate { return Depot.Erase() ? Lang.T("Removido, com a sessão guardada nele. Os jogos ficaram.") : Lang.T("Ele está em uso. Pause o download e tente de novo."); }); }));
                    }
                }
                if (row.Children.Count > 0) s.Children.Add(row); string more = depotLast == "" || depotLast == "ask" ? null : depotNote; /* what is about the games is said beside them */ if (more != null) { TextBlock n = Small(more); AutomationProperties.SetLiveSetting(n, AutomationLiveSetting.Polite); s.Children.Add(n); }
            });
        }
        DateTime closedAt = DateTime.MinValue;
        /// What nobody has to click for: handing to Steam what already came, and asking what is out of date. Only with this page open, Steam closed and no game.
        void DepotAlone_()
        {
            if (example || loads == null) return; if (link.Stats.Game != null) { ThreadPool.QueueUserWorkItem(delegate { Depot.Give(); }); closedAt = DateTime.MinValue; return; }
            if (loads.Exists(delegate(Loads.Load x) { return x.Direct && x.State == "close"; })) { if (Loads.Open) closedAt = DateTime.MinValue; else if (closedAt == DateTime.MinValue) closedAt = DateTime.Now; /* Steam writes its notes until the end */ else if ((DateTime.Now - closedAt).TotalSeconds >= 5) { closedAt = DateTime.Now.AddMinutes(1); Work_(delegate { return Depot.Finish(); }); } return; }
            closedAt = DateTime.MinValue; if (!depotHere || depotAt != "" || depotOf == null || depotOf.State != "" || !AskOld_ || Haul.Busy || !loads.Exists(delegate(Loads.Load x) { return x.Source == "Steam" && x.App != null; }) || Loads.Open || !Alone_("steam", 1)) return;
            List<Loads.Load> l = new List<Loads.Load>(loads); string at = Folder; Depot_("ask", delegate { int n = Depot.CheckAlone(l); if (n >= 0) Unasked.Got(at, "steam", "", DateTime.Now); return null; });
        }
        bool AskOld_ { get { return Old_(depotOf == null ? null : depotOf.Seen, Moment_); } }
        internal static bool Old_(string seen, DateTime n) { DateTime t = Store.Time(seen); return t == DateTime.MinValue || t > n || (n - t).TotalHours >= 1; }
        /// What changes the buttons of the page without any store having written anything: the hour that went by, and Steam opened or closed.
        internal static string Clock_(string seen, DateTime n, bool steam) { return "|" + Old_(seen, n) + steam; }
        /// One thing at a time, away from the window. What comes back is said under the buttons.
        void Depot_(string what, Func<string> go)
        {
            if (example || depotAt != "") return; depotAt = depotLast = what; depotNote = null; Loads_(); Behind_(delegate { string told; try { told = go(); } catch (InvalidOperationException e) { told = e.Message; } catch (IOException e) { told = e.Message; } catch (System.ComponentModel.Win32Exception) { told = Lang.T("O Windows não deixou abrir o SteamCMD."); } Window.Dispatcher.BeginInvoke(new Action(delegate { depotAt = ""; depotNote = told; if (page == "loads") { Loads_(); ReadLoads(); } })); }, delegate(string say) { depotAt = ""; depotNote = say; if (page == "loads") { Loads_(); ReadLoads(); } });
        }
        /// The download itself. The page keeps working, and shows how far it is.
        void Work_(Func<string> go) { depotNote = null; depotLast = ""; Behind_(delegate { string told = go(); Window.Dispatcher.BeginInvoke(new Action(delegate { depotNote = told; depotLast = ""; shownLoads = null; shownGames = null; searched = false; if (page == "loads") ReadLoads(); })); }, delegate(string say) { depotNote = say; depotLast = ""; shownLoads = null; shownGames = null; searched = false; if (page == "loads") ReadLoads(); }); }
        bool Direct_(Loads.Load x) { return !example && x.Source == "Steam" && x.Folder != null && depotHere && depotOf != null && depotOf.Proven != null && !Loads.Open; }
        void Bring_(Loads.Load x, bool check) { Depot.Work w = Depot.Read(); string lib = w.App == x.App && w.Lib != null ? w.Lib : Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(x.Folder))), dir = Path.GetFileName(x.Folder); Work_(delegate { return Depot.Bring(x.App, x.Name, lib, dir, w.App == x.App && w.Fresh, check); }); }
    }
}
