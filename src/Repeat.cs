using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BoxBox
{
    /// The agent inside a game: shown once, repeats when asked. Only with the promise of the user for that game, never where there
    /// is an anti-cheat, and any key stops it.
    sealed partial class Bar
    {
        [StructLayout(LayoutKind.Sequential)] struct Pt { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct Rc { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct Seen_ { public int Size, Flags; public IntPtr Shape; public Pt At; }
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int id); [DllImport("user32")] static extern bool GetCursorInfo(ref Seen_ c); [DllImport("user32")] static extern bool GetClientRect(IntPtr h, out Rc r); [DllImport("user32")] static extern bool ClientToScreen(IntPtr h, ref Pt p); [DllImport("user32")] static extern bool SetCursorPos(int x, int y); [DllImport("user32")] static extern uint MapVirtualKey(uint k, uint how);
        sealed class Played { public int Id; public IntPtr Window; public string Exe, Key, Name; }
        Taper recorder; Played ground; string tapeName; List<Beat> taped; Player player; Action<bool> pact;
        static int Owner(IntPtr h) { int id; if (h == IntPtr.Zero) return 0; GetWindowThreadProcessId(h, out id); return id; }
        /// The game that is open. front: only when it was in front when the bar was called.
        Played Ground(bool front)
        {
            int id = reach.Game; if (id == 0 || front && Owner(before) != id) return null; Played p = new Played(); p.Id = id; p.Exe = ThrottleStop.PathOf(id); Stats s = link.Stats ?? new Stats(); p.Key = s.Key ?? (p.Exe == null ? null : Library.Slug(Path.GetFileNameWithoutExtension(p.Exe))); p.Name = s.Name ?? (p.Exe == null ? Lang.T("este jogo") : Path.GetFileNameWithoutExtension(p.Exe)); if (Owner(before) == id) p.Window = before; else try { using (System.Diagnostics.Process g = System.Diagnostics.Process.GetProcessById(id)) p.Window = g.MainWindowHandle; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } return p.Key == null ? null : p;
        }
        static bool Pointed(IntPtr window, out Rc box, out Pt at) { Seen_ c = new Seen_(); c.Size = Marshal.SizeOf(typeof(Seen_)); bool on = GetCursorInfo(ref c) && c.Flags == 1; at = c.At; Pt zero = new Pt(); GetClientRect(window, out box); ClientToScreen(window, ref zero); box.L = zero.X; box.T = zero.Y; return on && box.R > 0 && box.B > 0; }
        static int[] Share(IntPtr window) { Rc b; Pt p; if (!Pointed(window, out b, out p)) return null; return new int[] { Math.Max(0, Math.Min(1000, (p.X - b.L) * 1000 / b.R)), Math.Max(0, Math.Min(1000, (p.Y - b.T) * 1000 / b.B)) }; }
        /// A question on the bar that waits for one of the two buttons. Enter alone never says yes.
        void Pact(string q, string ok, Action<bool> then) { pact = then; reach.Say = q; reach.State = Reach.Running; yes.Content = ok; no.Content = Lang.T("Não"); Look("sure", q, 640); face.Mood = Mood.Startled; box.Text = ""; Up(true); no.Focus(); }
        bool Pacted(bool ok) { Action<bool> p = pact; if (p == null) return false; pact = null; yes.Content = Lang.T("Fazer"); no.Content = Lang.T("Não"); reach.State = Reach.Idle; p(ok); return true; }
        void Over(string say, bool good) { reach.State = Reach.Idle; Write(null, say); End(say, good); small.Text = ""; }
        /// The promise, asked once for each game.
        void Agree(Played g, Action then)
        {
            string why = Shield.Why(g.Exe, g.Name); if (why != null) { Over(why, false); return; } if (Plays.Read(folder).Agreed.ContainsKey(g.Key)) { then(); return; } Pact(Plays.Terms, Lang.T("Concordo"), delegate(bool ok) { if (!ok) { Over(Lang.T("Tudo bem. Sem esse acordo eu não repito nada em ") + g.Name + ".", false); return; } if (!Plays.Edit(folder, delegate(Plays m) { m.Agreed[g.Key] = Store.Stamp(DateTime.Now); })) { Over(Lang.T("O Windows não me deixou guardar o acordo. Tente de novo."), false); return; } then(); });
        }
        /// True when the lesson is about the game that is in front.
        bool LearnPlay(string name)
        {
            Played g = Ground(true); if (g == null) return false; Agree(g, delegate { ground = g; tapeName = name; taped = null; reach.State = Reach.Running; reach.Say = Lang.T("Vendo você jogar."); Look("run", Lang.T("Pode fazer. ") + Hud.Say(config.Agent.Key) + Lang.T(" termina."), 460); face.Mood = Mood.Listening; buttons.Visibility = Visibility.Collapsed; Up(false); time.Restart(); pace.Start(); before = IntPtr.Zero; SetForegroundWindow(g.Window); recorder = new Taper(delegate { return Owner(GetForegroundWindow()) == g.Id; }, delegate { return Share(g.Window); }, true); recorder.Ended = delegate(string why) { window.Dispatcher.BeginInvoke(new Action(delegate { Taped(why); })); }; }); return true;
        }
        /// The keys of our own shortcut, or the ones that take somebody out of a game, are not part of the sequence.
        ICollection<int> Leaving(string why) { List<int> l = new List<int>(); if (why == "left") { l.Add(0x38); l.Add(0x0F); return l; } if (why != null) return l; int k = config.Agent.Key, with = k >> 8; l.Add((int)MapVirtualKey((uint)(k & 255), 0)); if ((with & 2) != 0) l.Add(0x1D); if ((with & 1) != 0) l.Add(0x38); if ((with & 4) != 0) l.Add(0x2A); return l; }
        /// why: null when the shortcut ended it, "left" when the game lost the front, "long" when it got too long.
        void Taped(string why)
        {
            if (recorder == null) return; taped = recorder.Result(Leaving(why)); recorder.Dispose(); recorder = null; pace.Stop(); time.Stop(); if (taped.Count == 0) { ground = null; Over(Lang.T("Não vi nenhuma tecla nem clique no jogo."), false); return; } if (tapeName == "") { box.Text = ""; Look("word", Lang.T("Vi ") + Plays.Long(taped[taped.Count - 1].At) + Lang.T(". Como você vai pedir isso?"), 620); before = ground.Window; Up(true); return; } KeepPlay(tapeName, why);
        }
        void KeepPlay(string name, string why)
        {
            Played g = ground; List<Beat> l = taped; ground = null; taped = null; int n; name = Plays.Asked(name, out n); if (name.Length > 60) name = name.Substring(0, 60).Trim(); if (name == "") { Over(Lang.T("Sem um nome, não guardei."), false); return; } Tape t = new Tape(); t.Name = name; t.Key = g.Key; t.Game = g.Name; t.Time = Store.Stamp(DateTime.Now); t.Beats = l; bool ok = Plays.Edit(folder, delegate(Plays m) { string k = Routine.Key(name); m.List.RemoveAll(delegate(Tape x) { return x.Key == g.Key && Routine.Key(x.Name) == k; }); m.List.Add(t); }); SetForegroundWindow(g.Window);
            Over(!ok ? Lang.T("O Windows não me deixou guardar. Tente de novo.") : (why == "long" ? Lang.T("Parei em três minutos, que é o máximo. ") : "") + Lang.T("Aprendi, ") + Plays.Long(t.Ms) + Lang.T(". No jogo, peça “") + name + Lang.T(" 10 vezes”."), ok);
        }
        /// Repeats a sequence. False when the request is not one of them.
        bool Play(string text, bool told)
        {
            Stats s = link.Stats ?? new Stats(); Tape t = Plays.Known(text, s.Key); if (t == null) return false; int n; Plays.Asked(text, out n); Played g = Ground(false); if (!told) Write(text, null); if (g == null || g.Key != t.Key) { Over(Lang.T("Isso eu aprendi em ") + t.Game + Lang.T(". Abra o jogo e peça de novo."), false); return true; }
            Agree(g, delegate
            {
                if (g.Window == IntPtr.Zero) { Over(Lang.T("Não achei a janela do jogo."), false); return; } reach.State = Reach.Running; if (takeover == null) takeover = new Takeover(Touched); takeover.Watch(true); before = IntPtr.Zero; Look("run", Lang.T("Começando"), 560); Up(false); time.Restart(); pace.Start(); SetForegroundWindow(g.Window); long from = takeover.Now; Player p = null; System.Diagnostics.Stopwatch wait = System.Diagnostics.Stopwatch.StartNew(); Func<bool> front = delegate { return Owner(GetForegroundWindow()) == g.Id; };
                p = player = new Player(t, n, delegate { if (front()) return true; return wait.ElapsedMilliseconds < 1500; }, delegate { return takeover.Typed > from + 700; }); p.Put = delegate(int x, int y) { Rc b; Pt at; if (Pointed(g.Window, out b, out at)) SetCursorPos(b.L + b.R * x / 1000, b.T + b.B * y / 1000); };
                p.Round = delegate(int round) { string say = t.Name + (n == 0 ? ", " + round + Lang.T("ª vez") : n == 1 ? "" : ", " + round + Lang.T(" de ") + n) + Lang.T(". Qualquer tecla para."); reach.Say = say; window.Dispatcher.BeginInvoke(new Action(delegate { if (player == p) line.Text = Talk.Upper(say); })); };
                Thread work = new Thread(delegate()
                {
                    for (int i = 0; i < 40 && !front(); i++) Thread.Sleep(50); int done; string why = front() ? p.Run(out done) : Never(out done); Plays.Edit(folder, delegate(Plays m) { Tape x = Plays.Find(m, t.Name, t.Key); if (x != null) x.Used++; }); string times = done == 1 ? Lang.T("1 vez") : done + Lang.T(" vezes"), say = why == "done" ? Lang.T("Pronto, repeti ") + times + "." : (why == "touch" ? Lang.T("Você apertou uma tecla e eu parei") : why == "left" ? Lang.T("O jogo saiu da frente e eu parei") : why == "time" ? Lang.T("Uma hora repetindo, então parei") : Lang.T("Parei")) + (done == 0 ? Lang.T(" antes de completar uma vez.") : Lang.T(", depois de repetir ") + times + ".");
                    window.Dispatcher.BeginInvoke(new Action(delegate { if (player != p) return; player = null; takeover.Watch(false); Over(say, why == "done"); }));
                }); work.IsBackground = true; work.Priority = ThreadPriority.AboveNormal; work.Start();
            }); return true;
        }
        static string Never(out int done) { done = 0; return "left"; }
        bool Gaming { get { return player != null || recorder != null || taped != null || pact != null; } }
        /// Everything of a game that is going on ends here. True when there was something.
        bool Quit_() { if (player != null) { player.Stop(); return true; } if (recorder != null) { recorder.Dispose(); recorder = null; ground = null; Over(Lang.T("Tudo bem, não guardei nada."), false); return true; } if (taped != null) { taped = null; ground = null; Over(Lang.T("Tudo bem, não guardei nada."), false); return true; } return pact != null && Pacted(false); }
    }
}
