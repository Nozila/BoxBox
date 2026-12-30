using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace BoxBox
{
    /// Which account of Steam is in use, and a game opened with another one of this computer. Steam itself writes in the registry the account it opens with, and that
    /// name is the only thing changed here, with Steam closed and after the click of the person. The password is never seen: when Steam no longer remembers that account, it asks for it in its own window.
    static class Turnstile
    {
        const string Root = @"Software\Valve\Steam";
        /// What the steps look at and do. The tests put pretend ones here.
        internal sealed class Ways { public Func<string> Now; public Func<bool> Open, Playing, Busy; public Func<string, bool> Choose; public Action<string, string> Start; public Action<int> Wait; public Func<string> Coming; public Func<DateTime> Clock; }
        /// The long number of an account, from the short one Steam keeps. null when nobody is in.
        internal static string Long(object active) { long n; return active != null && long.TryParse(active.ToString(), out n) && n != 0 ? ((n & 0xFFFFFFFFL) + 76561197960265728L).ToString() : null; }
        static object Value(string at, string name) { try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(at)) return k == null ? null : k.GetValue(name); } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return null; }
        /// null: Steam is closed, or it does not say.
        internal static string Now() { return Loads.Open ? Long(Value(Root + @"\ActiveProcess", "ActiveUser")) : null; }
        static bool Playing() { object v = Value(Root, "RunningAppID"); return v is int && (int)v != 0; }
        static bool Choose(string sign) { try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root, true)) { if (k == null) return false; k.SetValue("AutoLoginUser", sign, RegistryValueKind.String); return true; } } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return false; }
        static void Start(string what, string how) { using (Process.Start(new ProcessStartInfo(what, how) { UseShellExecute = true })) { } }
        /// who: the name of the person, the one used to sign in and the long number, as Depot.Accounts gives. null: asked. Never on the thread of the window.
        internal static string Play(Ways w, string exe, string app, string[] who, Action<string> tell)
        {
            if (!Regex.IsMatch(app ?? "", @"^\d{1,10}$") || who == null || !Depot.Fit(who[1])) return Lang.T("Não achei essa conta."); try
            {
                if (w.Open() && w.Now() == who[2]) { w.Start("steam://rungameid/" + app, ""); tell(""); return null; } if (Again(who[2], app, w.Now(), w.Open(), DateTime.UtcNow)) return Lang.T("A Steam ainda está abrindo na conta ") + who[0] + Lang.T(". Se ela pedir a senha, digite só na janela dela."); if (w.Busy()) return Lang.T("Há um jogo baixando sem a Steam. Pause em Downloads ou espere terminar.");
                if (w.Open() && w.Playing()) return Lang.T("Feche primeiro o jogo que está aberto na Steam."); string first = Before(who, w.Open() && w.Coming != null ? w.Coming() : null); if (first != null && !Heard(who[2] + "|" + app + "|" + first, w.Clock == null ? DateTime.UtcNow : w.Clock())) return first + Lang.T(" Para trocar mesmo assim, peça de novo.");
                if (w.Open()) { tell(Lang.T("Fechando a Steam para abrir na conta ") + who[0] + "."); w.Start(exe, "-shutdown"); for (int i = 0; i < 60 && w.Open(); i++) w.Wait(1000); if (w.Open()) return Lang.T("A Steam não fechou. Feche a janela dela e toque de novo."); w.Wait(1500); }
                if (!w.Choose(who[1])) return Lang.T("O Windows não deixou escolher a conta da Steam. Troque por ela mesma."); w.Start(exe, "-applaunch " + app); lock (gate) { going = who[2] + "|" + app; since = DateTime.UtcNow; } tell(Lang.T("A Steam está abrindo na conta ") + who[0] + Lang.T(". Se ela pedir a senha, digite só na janela dela.")); return null;
            }
            catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir a Steam."); }
        }
        /// What the change costs, said before anything is closed. coming: the game Steam itself is bringing at this moment. null: nothing to say.
        internal static string Before(string[] who, string coming)
        {
            string s = coming == null ? null : Lang.T("A Steam está baixando ") + coming + Lang.T(". Trocar de conta para o download, e ele só continua numa conta que tenha esse jogo."); if (who.Length > 3 && who[3] == "0") s = (s == null ? "" : s + " ") + Lang.T("A Steam não lembra a senha da conta ") + who[0] + Lang.T(": ela vai pedir, e às vezes também o código do celular. Digite só na janela dela."); return s;
        }
        static string warned; static DateTime warnedAt;
        /// The same request again, after the warning had time to be read. Two quick clicks are one.
        static bool Heard(string what, DateTime utc) { lock (gate) { double s = (utc - warnedAt).TotalSeconds; if (warned == what && s >= 1 && s < 180) { warned = null; return true; } if (warned != what || s < 0 || s >= 180) { warned = what; warnedAt = utc; } return false; } }
        static string going; static DateTime since; static readonly object gate = new object();
        /// The same request once more while Steam still opens, or waits for the password: it would only close what is coming up and start all over. now: nobody is in yet.
        internal static bool Again(string seat, string app, string now, bool open, DateTime utc) { lock (gate) { double s = (utc - since).TotalSeconds; return going == seat + "|" + app && s >= 0 && s < 180 && now == null && (open || s < 15); } }
        internal static void Forget() { lock (gate) going = warned = null; }
        static int busy;
        internal static string Play(string app, string[] who, Action<string> tell)
        {
            string s = Library.SteamFolder(), exe = s == null ? null : Path.Combine(s, "steam.exe"); if (exe == null || !File.Exists(exe)) return Lang.T("Não achei a Steam neste computador."); if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return Lang.T("Já estou trocando a conta. Espere a Steam abrir.");
            try { return Play(new Ways { Now = Now, Open = delegate { return Loads.Open; }, Playing = Playing, Busy = delegate { return Depot.Busy; }, Choose = Choose, Start = Start, Wait = Thread.Sleep, Coming = Loads.Coming }, exe, app, who, tell); } finally { Interlocked.Exchange(ref busy, 0); }
        }
        /// Said after a game is opened with an account that never played it, when another one here did. null: nothing to say.
        internal static string Other(string now, Owned.Title t, List<string[]> who)
        {
            if (now == null || t == null) return null; List<Owned.Share> by = t.By.FindAll(delegate(Owned.Share s) { return s.Seat != null && s.Minutes > 0; }); if (by.Count == 0 || by.Exists(delegate(Owned.Share s) { return s.Seat == now; })) return null; string[] me = who.Find(delegate(string[] w) { return w[2] == now; }); by.Sort(delegate(Owned.Share a, Owned.Share b) { return b.Minutes.CompareTo(a.Minutes); });
            return (me == null ? Lang.T("A Steam está em outra conta") : Lang.T("A Steam está na conta ") + me[0]) + Lang.T(". Quem jogou este foi ") + by[0].Account + Lang.T(". Para trocar, toque em Jogar com esta, na lista de contas.");
        }
    }

    sealed partial class Ui
    {
        void Seated_(string app, string seat)
        {
            string at = game; if (example || seat == null) return; Action<string> tell = delegate(string s) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (game == at) Say("PickNote", s); })); }; ThreadPool.QueueUserWorkItem(delegate { string bad; try { bad = Turnstile.Play(app, Depot.Accounts().Find(delegate(string[] w) { return w[2] == seat; }), tell); } catch (Exception e) { bad = e.Message; } if (bad != null) tell(bad); });
        }
    }
}
