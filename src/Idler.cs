using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Cards and hours: one game of the person's own account counts as open in Steam, until its cards are over or the hours that were chosen are reached. It is off until the person turns it on.
    public static class Idler
    {
        /// State: "wait", "run", "done", "out" (left out, and Why says the reason). Sure: the person read the reason and wants it all the same.
        public sealed class Job { public string App { get; set; } public string Name { get; set; } public bool Cards { get; set; } public int Goal { get; set; } /* hours, in minutes */ public int From { get; set; } /* minutes it had */ public int Done { get; set; } /* seconds since then */ public int Left { get; set; } public string State { get; set; } public string Why { get; set; } public bool Sure { get; set; } public Job() { State = "wait"; Left = -1; } }
        public sealed class Queue_ { public bool On { get; set; } public bool Told { get; set; } public string Account { get; set; } public string Note { get; set; } public List<Job> Jobs { get; set; } public Queue_() { Jobs = new List<Job>(); } }
        public const string Name = "steam-horas.json"; static readonly object gate = new object();
        /// null when the file is there and did not open.
        public static Queue_ Read(string folder) { string f = folder == null ? null : Path.Combine(folder, Name); try { if (f != null && Store.There(f)) { string text = Store.Text(f); bool hurt = !Store.Sound(text); if (hurt) { if (!Store.Whole(f + Store.Copy)) return new Queue_(); text = File.ReadAllText(f + Store.Copy); } Queue_ q = Ai.Js().Deserialize<Queue_>(text); if (q == null) return null; if (hurt) q.On = false; /* it may be older than the click that stopped it */ q.Jobs = q.Jobs ?? new List<Job>(); q.Jobs.RemoveAll(delegate(Job j) { return j == null || !Regex.IsMatch(j.App ?? "", @"^\d{1,10}$"); }); return q; } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } return new Queue_(); }
        public static bool Edit(string folder, Action<Queue_> change) { lock (gate) using (Mutex m = new Mutex(false, "BoxBox.Steam.Horas")) { bool mine = false; try { try { mine = m.WaitOne(5000); } catch (AbandonedMutexException) { mine = true; } Queue_ q = mine ? Read(folder) : null; if (q == null || folder == null) return false; change(q); return Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(q), true); } finally { if (mine) m.ReleaseMutex(); } } }
        /// Puts a game in the queue. The same game twice is one: the last order counts.
        public static bool Add(string folder, string account, Job j) { return Edit(folder, delegate(Queue_ q) { if (q.Account != account) { q.Jobs.Clear(); q.Account = account; q.On = false; /* the yes was for the other account */ } q.Jobs.RemoveAll(delegate(Job x) { return x.App == j.App; }); q.Jobs.Add(j); q.Note = null; }); }

        /// Everything it touches outside, so that the tests put an imitation in the place of Steam.
        public sealed class Ways { public Func<bool> Game; public Func<string> Seat; public Func<string, string> Start; public Func<bool> Alive; public Action Stop; public Func<string, int> Drops; public Func<Job, string> Guard; public Func<Job, string> Refund; }
        public sealed class Runner
        {
            readonly string folder; readonly Ways w; readonly object turn = new object(); volatile string now; DateTime last, gamed = DateTime.MinValue, looked, failed = DateTime.MinValue, saved; int fails; double held;
            public Runner(string at, Ways ways) { folder = at; w = ways; } public string Now { get { return now; } }
            /// A game opened: it stops at once, without waiting for anything that is being asked.
            public void Halt() { now = null; w.Stop(); }
            void Rest(Job j) { if (now != null) { now = null; w.Stop(); } if (j != null) { int add = (int)held; held -= add; Mark(j.App, delegate(Job x) { x.Done += add; if (x.State == "run") x.State = "wait"; }); } }
            void Mark(string app, Action<Job> change) { Edit(folder, delegate(Queue_ q) { Job x = q.Jobs.Find(delegate(Job y) { return y.App == app; }); if (x != null) change(x); }); }
            void Say(string s, bool off) { Queue_ q = Read(folder); if (q != null && (q.Note != s || off && q.On)) Edit(folder, delegate(Queue_ x) { x.Note = s; if (off) x.On = false; }); }
            static bool Reached(Job j, double more) { return !j.Cards && j.From * 60.0 + j.Done + more >= j.Goal * 60.0; }
            /// One look. It is called every few seconds and never twice at the same time.
            public void Tick(DateTime at)
            {
                if (!System.Threading.Monitor.TryEnter(turn)) return; try
                {
                    Queue_ q = Read(folder); Job j = q == null || now == null ? null : q.Jobs.Find(delegate(Job x) { return x.App == now; }); bool alive = now != null && w.Alive(); if (now != null && alive && last <= at) held += Math.Min(60, (at - last).TotalSeconds); last = at; if (w.Game()) { gamed = at; if (now != null || q != null && q.Jobs.Exists(delegate(Job x) { return x.State == "run"; })) { Job was = j ?? (q == null ? null : q.Jobs.Find(delegate(Job x) { return x.State == "run"; })); Rest(was); Say(Lang.T("Parei porque um jogo abriu. Volto um minuto depois que ele fechar."), false); } return; }
                    if (q == null || !q.On) { if (now != null) Rest(j); return; } if (now != null && j == null) { now = null; held = 0; w.Stop(); } if (at < gamed) gamed = at; /* the clock went back: count the minute again */ if ((at - gamed).TotalSeconds < 60) return; string seat = w.Seat(); if (seat == null || seat != q.Account) { Rest(j); Say(seat == null ? Lang.T("A Steam está fechada, ou sem conta. Continuo quando ela abrir.") : Lang.T("Outra conta está aberta na Steam. A fila é da conta em que foi feita."), false); return; }
                    if (now != null && !alive) { Rest(j); fails++; failed = at; if (fails >= 3) { fails = 0; Mark(j.App, delegate(Job x) { x.State = "out"; x.Why = Lang.T("A Steam fechou este jogo três vezes."); }); } return; } if (now == null && at >= failed && (at - failed).TotalSeconds < 60) return;
                    if (now != null) { if (Reached(j, held)) { Rest(j); Mark(j.App, delegate(Job x) { x.State = "done"; }); j = null; } else if (j.Cards && Math.Abs((at - looked).TotalMinutes) >= 15) { if (!Count(j, at)) return; } else if (Math.Abs((at - saved).TotalSeconds) >= 60) { saved = at; int add = (int)held; held -= add; Mark(j.App, delegate(Job x) { x.Done += add; }); } if (now != null) return; }
                    q = Read(folder); if (q == null) return; j = q.Jobs.Find(delegate(Job x) { return x.State == "wait" || x.State == "run"; }); if (j == null) { Say(Lang.T("A fila acabou."), true); return; } if (Reached(j, 0)) { Mark(j.App, delegate(Job x) { x.State = "done"; }); return; } string why = j.Sure ? null : w.Guard(j) ?? w.Refund(j); if (why != null) { Mark(j.App, delegate(Job x) { x.State = "out"; x.Why = why; }); return; }
                    if (j.Cards && !Count(j, at)) return; if (w.Game()) return; string bad = w.Start(j.App); if (bad != null) { failed = at; if (++fails >= 3) { fails = 0; Mark(j.App, delegate(Job x) { x.State = "out"; x.Why = bad; }); } else Say(bad, false); return; } if (w.Game()) { w.Stop(); return; } fails = 0; held = 0; now = j.App; saved = at; Mark(j.App, delegate(Job x) { x.State = "run"; x.Why = null; }); Say(null, false);
                }
                finally { System.Threading.Monitor.Exit(turn); }
            }
            /// How many cards are left. False when this game does not go on now.
            bool Count(Job j, DateTime at)
            {
                int n; try { n = w.Drops(j.App); } catch (SteamNo e) { if (e.Kind == "in") { Rest(now == null ? null : j); Say(e.Message + " " + Lang.T("Sem isso não sei quando as cartas acabam, então parei."), true); return false; } looked = at; /* no answer now: what is running goes on until the next look, and what did not start waits */ if (now == null) { failed = at; Say(e.Message, false); } return now != null; }
                looked = at; if (n > 0) { Mark(j.App, delegate(Job x) { x.Left = n; }); return true; } Rest(now == null ? null : j); Mark(j.App, delegate(Job x) { x.Left = 0; x.State = n == 0 ? "done" : "out"; x.Why = n == 0 ? null : Lang.T("A página da Steam não diz quantas cartas este jogo ainda dá."); }); return false;
            }
        }

        // ---- what stays out, and why
        /// The protection against cheats that the game has. "?" when it is not known.
        internal static string Shield_(string steam, string app, string name, string exe)
        {
            bool vac = false, seen = false; if (steam != null) seen = Owned.Find(steam, app, delegate(List<string> at, string k, string v) { if (k == "category_8" && v == "1") vac = true; }); if (vac) return "VAC"; Shield.Found f = Shield.Of(exe ?? Home_(steam, app), name); return f.Name ?? (seen ? null : "?");
        }
        /// Where the game is on this computer, as a program inside its folder. null when it is not here.
        static string Home_(string steam, string app) { if (steam == null) return null; foreach (string lib in Installed.Libraries(steam)) try { string f = Path.Combine(lib, @"steamapps\appmanifest_" + app + ".acf"); if (!File.Exists(f)) continue; string dir = Library.Field(File.ReadAllText(f), "installdir"); if (dir != null) return Path.Combine(lib, @"steamapps\common\" + dir + @"\jogo.exe"); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return null; }
        internal static string Guard(string shield) { return shield == null ? null : shield == "?" ? Lang.T("Não sei se este jogo tem proteção contra trapaça. Por isso fica de fora.") : Lang.T("Tem proteção contra trapaça, ") + shield + Lang.T(". Por isso fica de fora."); }
        /// Hours take away the right to the money back: up to 14 days after the purchase and less than 2 hours of play.
        internal static string Refund(long bought, int minutes, DateTime utc) { if (minutes >= 120) return null; if (bought <= 0) return Lang.T("A Steam não diz quando você comprou. Se ainda puder pedir o dinheiro de volta, as horas tiram esse direito."); double days = (utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(bought)).TotalDays; return days < 14 ? Lang.T("Você ainda pode pedir o dinheiro de volta deste jogo, e as horas tiram esse direito.") : null; }
        internal static int Minutes(string steam, string seat, string app) { try { string f = Path.Combine(steam ?? "", @"userdata\" + Stash.Short(seat) + @"\config\localconfig.vdf"); if (!File.Exists(f)) return 0; string t; using (StreamReader r = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8)) t = r.ReadToEnd(); Owned.Share s; return Owned.Hours(t, "").TryGetValue(app, out s) ? s.Minutes : 0; } catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; } }

        /// The real ways, for the program near the clock.
        internal static Ways Real(Func<bool> game)
        {
            Process p = null; string app = null; object hold = new object(); Ways w = new Ways(); w.Game = delegate { int n = Valve.Playing(); string mine; lock (hold) mine = app; return game() || n != 0 && n.ToString() != mine; }; w.Seat = delegate { return Loads.Open ? Turnstile.Now() : null; };
            w.Stop = delegate { Process old; lock (hold) { old = p; p = null; app = null; } Valve.End(old); }; w.Alive = delegate { lock (hold) { try { return p != null && !p.HasExited; } catch (InvalidOperationException) { return false; } } }; w.Start = delegate(string a) { w.Stop(); lock (hold) app = a; Process x = Valve.Call("play", a, w.Seat()); if (x == null) { lock (hold) app = null; return Valve.Why(""); } string[] l = (Valve.Line(x, 15000) ?? "no|").Split('|'); if (l[0] != "ok") { lock (hold) app = null; Valve.End(x); return Valve.Why(l.Length > 1 ? l[1] : ""); } lock (hold) p = x; return null; };
            w.Drops = delegate(string a) { string me = Fare.Account; if (me == null) throw new SteamNo("in", Fare.Ended ? Fare.Shut : Fare.Never); if (me != w.Seat()) throw new SteamNo("in", Lang.T("A conta que entrou no Box Box não é a que está aberta na Steam.")); return Stash.Drops(me, a, Fare.Read); }; w.Guard = delegate(Job j) { return Guard(Shield_(Library.SteamFolder(), j.App, j.Name, null)); }; w.Refund = delegate(Job j) { int m = Math.Max(j.From, Minutes(Library.SteamFolder(), w.Seat(), j.App)); if (m >= 120) return null; string bad; long b = Valve.Bought(j.App, out bad); return b < 0 ? bad : Refund(b, m, DateTime.UtcNow + Fare.Skew); }; return w;
        }
    }
}
