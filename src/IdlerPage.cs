using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    public static partial class Brain
    {
        /// "sobe horas do Lua Torta até 20", "pega as cartas do Lua Torta", "para de subir horas". null when it is about something else.
        internal static Reply Idle_(string text, string all, Around a)
        {
            string folder = Drawer.Folder; if (Regex.IsMatch(all, Ask_ + "(?:para|pare|parar|desliga|desligue|pausa) (?:(?:de )?(?:subir|aumentar|contar|farmar|upar) (?:as )?(?:horas?|cartas?)|(?:de )?pegar (?:as )?cartas|as horas|as cartas)(?: (?:da|na) steam| dos? jogos?)* $")) { Idler.Queue_ q = Idler.Read(folder); if (q == null || !Idler.Edit(folder, delegate(Idler.Queue_ x) { x.On = false; })) return new Reply(Lang.T("Não consegui gravar a fila. Tente de novo.")); return new Reply(q.On ? Lang.T("Parei. A fila continua guardada.") : Lang.T("Já estava parado.")); }
            Match h = Regex.Match(all, Ask_ + "(?:sobe|suba|subir|aumenta|aumente|aumentar|farma|farmar|upa|upar|deixa|bota|poe) (?:as )?horas (?:d[aeo]s? |n[ao]s? |em )?(.+?) (?:ate|para|pra) (?:as |chegar a |chegar em )?(\\d{1,5})(?: (?:h|hs|hora|horas))? $"), c = h.Success ? Match.Empty : Regex.Match(all, Ask_ + "(?:pega|pegar|pegue|farma|farmar|dropa|dropar|tira|coleta|coletar) (?:as |todas as )?(?:cartas|cartinhas) (?:d[aeo]s? |n[ao]s? )(.+?) $"); if (!h.Success && !c.Success) return null; string name = (h.Success ? h : c).Groups[1].Value, seat = Turnstile.Now(); if (seat == null) return new Reply(Lang.T("Abra a Steam na sua conta primeiro.")); string steam = Library.SteamFolder(); Dictionary<string, string> names = Named_(), mine = new Dictionary<string, string>(); string file = Path.Combine(steam ?? "", @"userdata\" + Stash.Short(seat) + @"\config\localconfig.vdf"); Dictionary<string, Owned.Share> own; try { own = Owned.Hours(File.ReadAllText(file), ""); } catch (IOException) { own = new Dictionary<string, Owned.Share>(); } catch (UnauthorizedAccessException) { own = new Dictionary<string, Owned.Share>(); }
            return Queued_(folder, seat, name, h.Success ? int.Parse(h.Groups[2].Value) : 0, names, own);
        }
        internal static Reply Queued_(string folder, string seat, string name, int hours, Dictionary<string, string> names, Dictionary<string, Owned.Share> own)
        {
            string want = Talk.Plain(name).Trim(); List<string> hit = new List<string>(); foreach (KeyValuePair<string, string> n in names) { string p = Talk.Plain(n.Value).Trim(); if (p == want) { hit.Clear(); hit.Add(n.Key); break; } if (own.ContainsKey(n.Key) && want.Length > 2 && (" " + p + " ").Contains(" " + want + " ")) hit.Add(n.Key); } if (hit.Count == 0) return new Reply(Lang.T("Não achei esse jogo na sua conta da Steam: ") + name + "."); if (hit.Count > 1) { List<string> l = new List<string>(); foreach (string x in hit) if (l.Count < 5) l.Add(names[x]); return new Reply(Lang.T("Qual deles? ") + Talk.List(l) + "."); }
            string app = hit[0]; Owned.Share s; int had = own.TryGetValue(app, out s) ? s.Minutes : 0; if (hours > 0 && had >= hours * 60) return new Reply(names[app] + Lang.T(" já tem ") + (had / 60) + Lang.T(" horas.")); Idler.Queue_ q = Idler.Read(folder); if (q == null || !Idler.Add(folder, seat, new Idler.Job { App = app, Name = names[app], Cards = hours == 0, Goal = hours * 60, From = had })) return new Reply(Lang.T("Não consegui gravar a fila. Tente de novo."));
            string what = hours == 0 ? Lang.T("as cartas de ") + names[app] : Lang.T("as horas de ") + names[app] + Lang.T(" até ", "up to") + hours; if (!q.Told) { Reply r = new Reply(Lang.T("Pus na fila ") + what + ". " + Lang.T("Falta só você ler o aviso e ligar, em Perfil, Cartas e mercado.")); r.Page = "loads:cards"; return r; } Idler.Edit(folder, delegate(Idler.Queue_ x) { x.On = true; }); return new Reply(Lang.T("Certo, na fila: ") + what + ". " + Lang.T("Paro na hora se um jogo abrir."));
        }
    }

    /// Cards and hours on the page of Steam, and the hours on the page of the game.
    sealed partial class Ui
    {
        Idler.Queue_ sampleQueue; Idler.Queue_ Queue__() { return example ? sampleQueue ?? (sampleQueue = SampleQueue_()) : Idler.Read(Folder); }
        Idler.Queue_ SampleQueue_() { Only(); Idler.Queue_ q = new Idler.Queue_ { On = staged_ != "vazio" && staged_ != "desligado", Told = staged_ != "vazio", Account = SteamMe_ }; if (staged_ == "vazio") return q; q.Jobs.Add(new Idler.Job { App = "9999991", Name = "Lua Torta", Cards = true, Left = 4, State = q.On ? "run" : "wait", Done = 4300 }); q.Jobs.Add(new Idler.Job { App = "9999992", Name = "Mar de Vidro", Goal = 1200, From = 310, State = "wait" }); q.Jobs.Add(new Idler.Job { App = "9999995", Name = "Arena de Papel", Goal = 600, State = "out", Why = Idler.Guard("VAC") }); return q; }
        void Queue_Do_(Action<Idler.Queue_> change) { if (example) return; if (!Idler.Edit(Folder, change)) steamNote = Lang.T("Não consegui gravar a fila. Tente de novo."); shownSteam = null; if (page == "player") PlayerNews_(); else About_(); }
        string QueueKey_() { if (example) return ""; FileInfo f = new FileInfo(Path.Combine(Folder, Idler.Name)); return f.Exists ? f.LastWriteTimeUtc.Ticks.ToString() : ""; }
        /// The queue, and the one sentence that is said before it is turned on.
        partial void IdleTop_(StackPanel to)
        {
            Idler.Queue_ q = Queue__(); StackPanel s = new StackPanel(); if (q == null) { Put_(to, State_("\uE783", Lang.T("A fila não abriu"), Lang.T("O arquivo da fila não pôde ser lido agora."), Strong_(Lang.T("Tentar de novo"), delegate { shownSteam = null; Steam_(); }))); return; }
            Button turn = q.Jobs.Count == 0 && !q.On ? null : q.On ? Act(Lang.T("Parar"), delegate { Queue_Do_(delegate(Idler.Queue_ x) { x.On = false; }); }) : Strong_(q.Told ? Lang.T("Ligar") : Lang.T("Entendi, ligar"), delegate { Queue_Do_(delegate(Idler.Queue_ x) { x.On = x.Told = true; x.Note = null; }); }); s.Children.Add(Top_(Lang.T("Fila de cartas e horas"), turn)); s.Children.Add(Small(q.On ? Lang.T("Ligada. Um jogo por vez conta como aberto na Steam, e seus amigos veem isso. Paro na hora se um jogo abrir.") : q.Told ? Lang.T("Desligada.") : Lang.T("O contrato da Steam não permite contar horas sem jogar. Os bloqueios conhecidos foram de quem tinha muitas contas, e a decisão é sua. O jogo aparece como aberto para a Steam e para os seus amigos.")));
            if (!string.IsNullOrEmpty(q.Note)) { TextBlock t = Small(q.Note); t.Margin = new Thickness(0, 8, 0, 0); s.Children.Add(t); } if (q.Jobs.Count == 0) s.Children.Add(Nothing("\uE823", Lang.T("A fila está vazia"), Lang.T("Toque em Pegar as cartas em um jogo abaixo, ou abra a página de um jogo para escolher as horas."))); foreach (Idler.Job x in q.Jobs)
            {
                Idler.Job j = x; int min = j.From + j.Done / 60; string about = j.State == "out" ? j.Why : j.Cards ? (j.State == "done" ? Lang.T("As cartas acabaram.") : j.Left >= 0 ? Lang.T("Cartas que faltam: ") + j.Left + ". " + Long(j.Done) + Lang.T(" até agora.") : Lang.T("Cartas, até acabarem.")) : (min / 60) + Lang.T(" de ") + (j.Goal / 60) + Lang.T(" horas") + (j.State == "done" ? Lang.T(", pronto.") : "."); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 0); Button off = Act(Lang.T("Tirar"), delegate { Queue_Do_(delegate(Idler.Queue_ y) { y.Jobs.RemoveAll(delegate(Idler.Job z) { return z.App == j.App; }); }); }); AutomationProperties.SetName(off, Lang.T("Tirar") + ": " + j.Name); off.VerticalAlignment = VerticalAlignment.Center; off.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(off, Dock.Right); d.Children.Add(off); if (j.State == "out") { Button all = Sure_("idle" + j.App, Lang.T("Incluir mesmo assim"), Lang.T("Sim, incluir"), delegate { Queue_Do_(delegate(Idler.Queue_ y) { Idler.Job z = y.Jobs.Find(delegate(Idler.Job k) { return k.App == j.App; }); if (z != null) { z.Sure = true; z.State = "wait"; z.Why = null; } }); }); all.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(all, Dock.Right); d.Children.Add(all); }
                FrameworkElement cube = Cube_(j.Name, j.App, 40); cube.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(cube); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(Label_(j.Name + (j.State == "run" ? Lang.T(", contando agora") : ""), 14)); p.Children.Add(Small(about)); d.Children.Add(p); s.Children.Add(d);
            } if (q.Jobs.Exists(delegate(Idler.Job j) { return j.Cards; }) && SteamMe_ == null) { TextBlock t = Small(Lang.T("Para saber quando as cartas acabam, entre na Steam abaixo.")); t.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(t); } Put_(to, Slab_(s));
        }
        partial void IdlePart_(StackPanel to, Crest b, ref FrameworkElement side) { Idler.Queue_ q = Queue__(); if (q == null || q.Jobs.Exists(delegate(Idler.Job j) { return j.App == b.App && j.Cards && j.State != "done"; })) return; Button go = Act(Lang.T("Pegar as cartas"), delegate { if (example) return; string seat = Turnstile.Now(); if (seat != SteamMe_) { steamNote = seat == null ? Lang.T("Abra a Steam na sua conta primeiro.") : Lang.T("A conta que entrou no Box Box não é a que está aberta na Steam."); shownSteam = null; Steam_(); return; } if (!Idler.Add(Folder, seat, new Idler.Job { App = b.App, Name = b.Name, Cards = true, From = (int)(b.Hours * 60), Left = b.Left })) steamNote = Lang.T("Não consegui gravar a fila. Tente de novo."); shownSteam = null; Steam_(); }); AutomationProperties.SetName(go, Lang.T("Pegar as cartas") + ": " + b.Name); side = go; }

        // ---- on the page of the game
        string Seat_ { get { return example ? staged_ == "semconta" ? null : "76561197960265729" : Turnstile.Now(); } }
        partial void MedalPart_(StackPanel to, GameInfo g, string app, string seat);
        /// Hours of this game, and then its achievements, in the account that is open in Steam.
        void Trophy_(StackPanel to, GameInfo g, string app)
        {
            string seat = Seat_; int from = 0; foreach (Owned.Title t in titles) if (t.App == app) foreach (Owned.Share x in t.By) if (x.Seat == seat) from = x.Minutes; Idler.Queue_ q = Queue__(); Idler.Job mine = q == null ? null : q.Jobs.Find(delegate(Idler.Job j) { return j.App == app && j.State != "done"; });
            Part_(to, Lang.T("Horas na Steam"), null, delegate(StackPanel s) { if (seat == null) { s.Children.Add(Nothing("\uE716", Lang.T("A Steam está fechada, ou sem conta"), Lang.T("Abra a Steam na sua conta para contar horas ou mexer nas conquistas."))); return; } if (mine != null) { s.Children.Add(Small(mine.State == "out" ? mine.Why : Lang.T("Este jogo está na fila."))); Button see = Chip(Lang.T("Ver a fila"), delegate { OpenSteam_("cards"); }); see.HorizontalAlignment = HorizontalAlignment.Left; see.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(see); return; } s.Children.Add(Small(Lang.T("Escolha até quantas horas contar. Já tem ") + from / 60 + ".")); WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 10, 0, 0); foreach (int up in new int[] { 10, 20, 50, 100, 200, 500 }) { int goal = up; if (goal * 60 <= from) continue; row.Children.Add(Chip(Lang.T("Até ") + goal + " h", delegate { if (example) return; if (!Idler.Add(Folder, seat, new Idler.Job { App = app, Name = g.Name, Goal = goal * 60, From = from })) { Fail_(Lang.T("Não consegui gravar a fila. Tente de novo.")); return; } OpenSteam_("cards"); })); } s.Children.Add(row); });
            if (seat != null) MedalPart_(to, g, app, seat);
        }
    }

    /// The program near the clock: the queue looks around every few seconds.
    sealed partial class Host
    {
        Idler.Runner idler; System.Threading.Timer idling;
        void Idle_()
        {
            string folder = Path.GetDirectoryName(file); Vestry.Sweep(); Fare.Look(folder); idler = new Idler.Runner(folder, Idler.Real(delegate { return quitting || monitor.InGame; })); idling = new System.Threading.Timer(delegate { try { if (idler.Now != null && (quitting || monitor.InGame)) idler.Halt(); if (!quitting && (idler.Now != null || File.Exists(Path.Combine(folder, Idler.Name)))) idler.Tick(DateTime.Now); } catch (Exception) { try { idler.Halt(); } catch (Exception) { } } }, null, 5000, 3000);
        }
        void IdleEnd_() { if (idling != null) idling.Dispose(); if (idler != null) idler.Halt(); }
    }
}
