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
        Depot.Work depotOf; List<string[]> depotWho; string depotAt = "", depotNote; bool picking, depotHere; // depotAt: what is being done now, "" when nothing
        void Direct_(StackPanel to)
        {
            if (example) { depotHere = true; depotOf = depotOf ?? new Depot.Work { Account = "ana", Proven = "ana", Seen = Store.Stamp(Moment_.AddMinutes(-12)) }; depotWho = depotWho ?? new List<string[]> { new string[] { "Ana", "ana", "1" }, new string[] { "Leo", "leo", "2" } }; } else { depotOf = Depot.Read(); depotHere = Depot.Here; if (depotWho == null) depotWho = Depot.Accounts(); }
            if (!example && Library.SteamFolder() == null) return; string[] me = depotWho.Find(delegate(string[] w) { return w[1] == depotOf.Proven; }); bool ready = depotHere && depotOf.Proven != null; DateTime seen = Store.Time(depotOf.Seen);
            Part_(to, Lang.T("Sem abrir a Steam"), ready ? (me == null ? depotOf.Proven : me[0]) : null, delegate(StackPanel s)
            {
                string say = depotAt == "get" ? Lang.T("Baixando o SteamCMD da Valve.") : depotAt == "ask" ? Lang.T("Perguntando à Steam a versão de cada jogo. A primeira vez demora mais, porque o SteamCMD se atualiza.") : depotAt == "sign" ? Lang.T("Entre na janela do SteamCMD. A senha vai do teclado para a Valve: o Box Box não lê aquela janela.") : !depotHere ? Lang.T("O SteamCMD é o programa da própria Valve para baixar jogos sem a loja. Com ele o Box Box procura, baixa, pausa e continua daqui. São menos de 1 MB da Valve, e depois ele mesmo se completa.") : !ready ? Lang.T("Procurar atualizações já funciona. Para baixar, escolha a conta e digite a senha na janela do SteamCMD.") : Lang.T("Baixo com a Steam fechada. Para jogar, muitos jogos ainda pedem que ela esteja aberta por trás.");
                TextBlock t = Small(say); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); WrapPanel row = new WrapPanel(); if (depotAt == "")
                {
                    if (!depotHere) row.Children.Add(Chip(Lang.T("Baixar o SteamCMD"), delegate { Depot_("get", delegate { return Depot.Fetch(null); }); }));
                    else
                    {
                        row.Children.Add(Chip(Lang.T("Procurar atualizações"), delegate { List<Loads.Load> l = new List<Loads.Load>(loads); Depot_("ask", delegate { int n = Depot.Check(l); return n + Lang.T(n == 1 ? " jogo conferido." : " jogos conferidos."); }); }));
                        if (!ready || picking) foreach (string[] w in depotWho) { string id = w[1]; Button b = Chip(Lang.T("Entrar como ") + w[0], delegate { picking = false; Depot_("sign", delegate { return Depot.SignIn(id) ? Lang.T("Entrada feita. O SteamCMD guarda a sessão, sem a senha.") : Lang.T("A entrada não terminou. Confira a senha e o código do Steam Guard e tente de novo."); }); }); row.Children.Add(b); } else row.Children.Add(Chip(Lang.T("Trocar de conta"), delegate { picking = true; Loads_(); }));
                        if (!ready && depotWho.Count == 0) s.Children.Add(Small(Lang.T("Nenhuma conta entrou na Steam neste computador ainda."))); if (picking) row.Children.Add(Chip(Lang.T("Remover o SteamCMD"), delegate { picking = false; Depot_("gone", delegate { return Depot.Erase() ? Lang.T("Removido, com a sessão guardada nele. Os jogos ficaram.") : Lang.T("Ele está em uso. Pause o download e tente de novo."); }); }));
                    }
                }
                if (row.Children.Count > 0) s.Children.Add(row); string more = depotNote ?? depotOf.Why ?? (seen > DateTime.MinValue ? Lang.T("Conferido ") + Clock.When(seen, Moment_) + "." : null); if (more != null) { TextBlock n = Small(more); AutomationProperties.SetLiveSetting(n, AutomationLiveSetting.Polite); s.Children.Add(n); }
            });
        }
        /// One thing at a time, away from the window. What comes back is said under the buttons.
        void Depot_(string what, Func<string> go)
        {
            if (example || depotAt != "") return; depotAt = what; depotNote = null; Loads_(); ThreadPool.QueueUserWorkItem(delegate { string say; try { say = go(); } catch (InvalidOperationException e) { say = e.Message; } catch (IOException e) { say = e.Message; } catch (System.ComponentModel.Win32Exception) { say = Lang.T("O Windows não deixou abrir o SteamCMD."); } Window.Dispatcher.BeginInvoke(new Action(delegate { depotAt = ""; depotNote = say; if (page == "loads") { Loads_(); ReadLoads(); } })); });
        }
        /// The download itself. The page keeps working, and shows how far it is.
        void Work_(Func<string> go) { depotNote = null; ThreadPool.QueueUserWorkItem(delegate { string say = go(); Window.Dispatcher.BeginInvoke(new Action(delegate { depotNote = say; shownLoads = null; shownGames = null; searched = false; if (page == "loads") ReadLoads(); })); }); }
        bool Direct_(Loads.Load x) { return !example && x.Source == "Steam" && x.Folder != null && depotHere && depotOf != null && depotOf.Proven != null && !Loads.Open; }
        void Bring_(Loads.Load x, bool check) { Depot.Work w = Depot.Read(); string lib = w.App == x.App && w.Lib != null ? w.Lib : Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(x.Folder))), dir = Path.GetFileName(x.Folder); Work_(delegate { return Depot.Bring(x.App, x.Name, lib, dir, w.App == x.App && w.Fresh, check); }); }
    }
}
