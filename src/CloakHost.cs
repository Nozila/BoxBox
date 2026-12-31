using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// The program near the clock and the cover: it calls the cover, watches it, does what was asked behind it, rests the computer and tells what happened on the way back.
    sealed partial class Host
    {
        CloakBoard cloak; Process cloakRun; DateTime cloakAt; readonly System.Windows.Forms.Timer cloakTick = new System.Windows.Forms.Timer(); CloakAfter behind_; readonly Lull lull = new Lull(); LullEye lullEye; LullMeter meter_; readonly ILevers levers_ = new Levers(); bool holding, farPress; int giveBack = -1; DateTime giveUntil; ScreenLook restLook; double lullLast; readonly Stopwatch lullClock = Stopwatch.StartNew(); List<string> cloakDone = new List<string>(), cloakTold = new List<string>(); int cloakPhotos; bool lockedBy; DateTime swept_; int notHere;
        bool Covered { get { return cloak != null; } } string Home_ { get { return Path.GetDirectoryName(file); } }
        /// What is at work that a rest or a shutdown would cut. null: nothing.
        string Working_() { string s = Cloak.Working(Reach.Busy, Chore.Busy ? Math.Max(1, Chore.Doing.Count) : 0, Haul.Busy || Depot.Busy, tuner.Active || latest != null && latest.Test > 0 && latest.Test < 3); return s == "" ? null : s; }
        void CloakBegin_()
        {
            Cloak.Over = delegate { return Covered; }; Cloak.Press = delegate { Cover_(null); }; int owed = easel.Owed; if (owed >= 0) { easel.Owed = -1; giveBack = owed; giveUntil = DateTime.Now.AddSeconds(20); } lullTick.Tick += delegate { Lulling_(); int to = lull.Now == Lull.Phase.Warning ? 500 : 3000; if (lullTick.Interval != to) lullTick.Interval = to; }; lullTick.Interval = 3000; lullTick.Start(); cloakTick.Interval = 500; cloakTick.Tick += delegate { Cloaking_(); }; CloakPin.Use(Home_); try { using (CloakBoard b = new CloakBoard()) if (b.State == CloakBoard.Up && CloakBoard.Since(b.HostBeat) < 60 && Alive_(b.Cover)) { Adopt_(b); } } catch (IOException) { } Sweep_();
        }
        /// This program closed and came back with the cover on, as after an update: the cover is watched again.
        void Adopt_(CloakBoard old) { cloak = new CloakBoard(); cloakAt = DateTime.Now; cloak.HostBeat = Environment.TickCount; try { cloakRun = Process.GetProcessById(old.Cover); } catch (ArgumentException) { } behind_ = new CloakAfter(); cloakTick.Start(); }
        static bool Alive_(int id) { try { using (Process p = Process.GetProcessById(id)) return p.ProcessName.StartsWith("BoxBox", StringComparison.OrdinalIgnoreCase) && !p.HasExited; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } catch (System.ComponentModel.Win32Exception) { return false; } }
        void Sweep_() { if ((DateTime.Now - swept_).TotalHours < 1) return; swept_ = DateTime.Now; string f = config.Cloak.Album; int days = config.Cloak.CamDays; ThreadPool.QueueUserWorkItem(delegate { CloakAlbum.Sweep(f, days, DateTime.Now); }); }

        /// Covers. With a game open it does not: holding the keyboard over a game is what the protections against cheating look for. The lock of Windows is offered instead.
        void Cover_(string why)
        {
            if (quitting) return; if (Covered) { if (farPress && config.Cloak.Phone) cloak.Order = CloakBoard.OpenNow; return; } if (seat.Away || shut || Bolted.Shut == true) return; /* Windows already covers it */ if (monitor.Held) { knock.Show(Lang.T("Com um jogo aberto eu não cubro a tela, para não mexer no teclado do jogo. O login do Windows cobre."), new Help(Lang.T("Bloquear o Windows"), "lock"), Strip.Bright, delegate(bool? how) { if (how == true) levers_.Lock(); }); Over(Lang.T("Com jogo aberto, use Windows + L para cobrir a tela."), DateTime.Now); return; }
            quick.Hide(); knock.Hide(); cloak = new CloakBoard(); cloak.Clean(); cloakAt = DateTime.Now; cloakDone.Clear(); cloakTold.Clear(); cloakPhotos = 0; lockedBy = false; behind_ = new CloakAfter(); Trail.Did("capa 1"); cloak.Text = Working_(); cloakRun = Launch("--capa"); if (cloakRun == null) { Uncover_(); levers_.Lock(); Tell(Lang.T("A capa não abriu, então bloqueei o Windows.")); return; } AllowSetForegroundWindow(cloakRun.Id); try { cloakRun.PriorityClass = ProcessPriorityClass.AboveNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } cloakTick.Start();
        }
        void Uncover_() { cloakTick.Stop(); if (cloak != null) cloak.Dispose(); cloak = null; if (cloakRun != null) cloakRun.Dispose(); cloakRun = null; behind_ = null; Trail.Did("capa 0"); }
        void Cloaking_()
        {
            if (cloak == null || quitting) return; cloak.HostBeat = Environment.TickCount; cloak.Game = monitor.GameId != 0; bool alive = false; try { alive = cloakRun != null && !cloakRun.HasExited; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } double age = (DateTime.Now - cloakAt).TotalSeconds, quiet = Math.Max(CloakBoard.Since(cloak.Beat), CloakBoard.Since(cloak.HookBeat)); if ((DateTime.Now - cloakSeen).TotalSeconds > 5) cloakWoke = DateTime.Now; cloakSeen = DateTime.Now; if ((DateTime.Now - cloakWoke).TotalSeconds < 6 && age > 6) quiet = 0; /* the whole computer slept, and nobody gave signs */ CloakWatch.Do d = CloakWatch.Look(alive, cloak.State, quiet, age);
            if (d == CloakWatch.Do.Summary) { Return_(); return; } if (d == CloakWatch.Do.Lock) { if (!lockedBy) { lockedBy = true; Trail.Did("capa bloqueio" + (alive ? " travada" : " morta")); levers_.Lock(); if (alive) try { cloakRun.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } } Return_(); Tell(Lang.T("A capa parou de responder, então bloqueei o Windows.")); return; }
            if (Eyes.Dark && cloak.Handed != 0 && CloakBoard.Since(cloak.Handed) < 3) { levers_.Lit(); lull.Lit(); }
            if (cloak.Photos > cloakPhotos) { cloakPhotos = cloak.Photos; if (config.Cloak.CamPhone) { List<string> l = CloakAlbum.All(config.Cloak.Album); if (l.Count > 0) Away_(Lang.T("Mexeram no computador coberto."), l[0], "cloak"); } }
            string work = Working_(); if (config.Cloak.Doing) cloak.Text = work ?? Lang.T("Nada em andamento"); bool go = behind_.Tick(config.Cloak, age, work, cloak.Refused, .5); if (cloak.Refused) { cloak.Refused = false; Over(Lang.T("Certo, o computador continua ligado."), DateTime.Now); } if (behind_.Left == CloakAfter.Warn) Away_(CloakAfter.Coming(config.Cloak.After, behind_.Left), null, "cloak"); cloak.Coming = config.Cloak.After; cloak.Count = behind_.Left; if (go) { cloak.Count = -1; Act_(config.Cloak.After); }
        }
        DateTime cloakSeen = DateTime.Now, cloakWoke;
        void Act_(int what) { Save(); Trail.Did("capa depois " + what); LullFacts f = lullEye == null ? null : lullEye.Now(); if (f == null) using (LullEye e = new LullEye()) f = e.Now(); if (what == 1) levers_.Dark(); else if (what == 2) { if (f.CanSleep || f.Standby) levers_.Sleep(false); } else if (what == 3) levers_.Sleep(f.CanHibernate); else if (what == 4) { if (!levers_.Off()) Away_(Lang.T("O Windows não deixou desligar o computador."), null, "cloak"); } }
        /// The person is back: one short sentence, with the page for the rest of it.
        void Return_()
        {
            if (cloak == null) return; CloakReturn r = new CloakReturn(); r.From = Store.Stamp(cloakAt); r.To = Store.Stamp(DateTime.Now); int how = cloak.How; r.How = how >= 0 && how < Cloak.Ids.Length ? Cloak.Ids[how] : "windows"; r.Touches = Math.Max(0, cloak.Touches - 1); /* the last one was of who opened it */ r.Wrong = cloak.Wrong; r.Did = new List<string>(cloakDone); r.Told = new List<string>(cloakTold); foreach (string f in CloakAlbum.All(config.Cloak.Album)) { DateTime? t = CloakAlbum.When(f); if (t != null && t.Value >= cloakAt.AddSeconds(-1)) r.Photos.Add(f); } double lasted = (DateTime.Now - cloakAt).TotalSeconds; Uncover_(); LullEnd_(); if (quitting) return; r.Save(Home_); if (lasted < 20 && r.Touches == 0 && r.Wrong == 0) return; Sweep_();
            string say = r.Say(); if (say.Length > 0 && !monitor.InGame) knock.Show(say, new Help(Lang.T("Ver o resumo"), "page:cloak"), Strip.Bright, delegate(bool? yes) { if (yes == true) Open("cloak"); }, r.Wrong > 0 ? Mood.Wary : Mood.Calm);
        }
        /// Kept for the summary while it is covered. Every notice passes here.
        void Heard_(string say, bool task) { if (!Covered || string.IsNullOrEmpty(say)) return; string s = Short(say); if (cloakDone.Contains(s) || cloakTold.Contains(s)) return; List<string> l = task ? cloakDone : cloakTold; if (l.Count < 30) l.Add(s); }

        // ---- the rest
        /// Each three seconds: is it time to rest, to put the screen out, to sleep?
        void Lulling_()
        {
            if (quitting) return; LullSetup s = config.Cloak.Lull; double now = lullClock.Elapsed.TotalSeconds, passed = Math.Min(60, now - lullLast); lullLast = now; if (!s.On && config.Cloak.Idle == 0) { if (lull.Now != Lull.Phase.Awake) LullEnd_(); if (lullEye != null) { lullEye.Dispose(); lullEye = null; } return; } if (lullEye == null) lullEye = new LullEye(); if (seat.Away || shut && !Covered) { if (lull.Now != Lull.Phase.Awake) LullEnd_(); return; }
            LullFacts f = lullEye.Now(); f.Idle = Sensors.IdleSeconds(); if (Covered) f.Idle = Math.Min((DateTime.Now - cloakAt).TotalSeconds, cloak.Handed == 0 ? double.MaxValue : CloakBoard.Since(cloak.Handed)); f.Game = monitor.Held; f.Media = !Covered && Senses.Present; f.Working = Working_(); f.Heat = monitor.Temperature; f.Covered = Covered && lull.Now == Lull.Phase.Awake;
            if (!s.On) { if (!Covered && !f.Game && !f.Media && !f.Pad && f.Idle >= config.Cloak.Idle * 60 && ++notHere == 1) Cover_("idle"); if (f.Idle < 5) notHere = 0; return; } /* only the cover, with nothing else changed */
            Lull.Phase was = lull.Now; if (!lull.Tick(s, f, passed)) { Holding_(); if (lull.Now == Lull.Phase.Cover || lull.Now == Lull.Phase.Dark) { if (lull.Saves != saving) Use(); if (!f.Plugged && meter_ != null) meter_.Add(LullEye.Watts(), passed); } return; }
            Trail.Did("descanso " + lull.Now + (lull.Why == "" ? "" : " " + lull.Why)); if (lull.Now == Lull.Phase.Warning) knock.Show(Lang.T("Vou cobrir a tela e descansar em 20 segundos. Mexa no mouse para ficar."), null, Strip.Bright, delegate { }, Mood.Tired); else if (was == Lull.Phase.Warning) knock.Hide();
            if (lull.Now == Lull.Phase.Awake) { LullEnd_(); return; } if (lull.Now == Lull.Phase.Cover && was == Lull.Phase.Warning) { Cover_("lull"); if (!Covered) { LullEnd_(); return; } cloak.Lulls = true; meter_ = LullMeter.Load(Home_); Rest_(); } if (lull.Now == Lull.Phase.Dark) levers_.Dark(); Holding_(); if (lull.Now == Lull.Phase.Deep) Deep_(f);
        }
        readonly System.Windows.Forms.Timer lullTick = new System.Windows.Forms.Timer(); bool saving; void Holding_() { bool to = lull.Holds; if (to == holding) return; holding = to; levers_.Hold(to); }
        /// The screen lower and slower, through the only one who keeps how it was, and the energy through the choices in force. Nothing of the person's is changed.
        void Rest_()
        {
            Stats s = latest; int mode = s == null ? -1 : s.Mode; giveBack = config.PowerMode < 0 ? new Firmware_(lights).Mode : -1; if (giveBack < 0 && config.PowerMode < 0) giveBack = mode; ScreenLook l = new ScreenLook(); l.Light = 20; List<int> r = BoxBox.Screens_.Rates(new Screens_().At(IntPtr.Zero)); if (r.Count > 1) { int low = r.Find(delegate(int h) { return h >= 48; }); if (low > 0 && low < Switches.Hz) l.Hz = low; } l.Power = giveBack >= 0 ? giveBack + 1 : 0; restLook = l; Use(); ThreadPool.QueueUserWorkItem(delegate { ScreenLook x = restLook; if (x != null) easel.Tick(x, IntPtr.Zero, true); });
        }
        sealed class Firmware_ { readonly Firmware f; internal Firmware_(Firmware f) { this.f = f; } internal int Mode { get { try { return f.Mode; } catch (Exception) { return -1; } } } }
        void LullEnd_()
        {
            bool rested = restLook != null; lull.End(); Holding_(); if (!rested) return; restLook = null; giveUntil = DateTime.Now.AddSeconds(20); if (meter_ != null && meter_.Close(DateTime.Now)) Store.Write(Path.Combine(Home_, LullMeter.File_), Store.Js().Serialize(meter_)); meter_ = null; ThreadPool.QueueUserWorkItem(delegate { easel.Tick(null, IntPtr.Zero, false); }); Use();
        }
        void Deep_(LullFacts f) { int how = Lull.How(f); Save(); if (how == 0) { Holding_(); return; } /* nothing it can do: Windows takes care of its own time again */ string say = Lull.Told(lull.Why, how); Heard_(say, false); Away_(say, null, "cloak"); List<string> doing = Chore.Doing; if (Reach.Busy || doing.Count > 0) Midst.Leave(Home_, doing); LullEndDeep_(); System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 1500; /* time for the message to leave and for the files to be written */ t.Tick += delegate { t.Dispose(); if (!quitting) levers_.Sleep(how == 2); }; t.Start(); }
        /// Before sleeping everything goes back: the computer wakes as the person left it, even if this program is not there then.
        void LullEndDeep_() { bool deep = lull.Now == Lull.Phase.Deep; LullEnd_(); if (deep) notHere = 1; }
        /// The choices in force while it rests, over the ones of the person. With work going on, only the lights go down.
        Config Rested_(Config c)
        {
            if (restLook != null) { saving = lull.Saves; Config x = c.Clone(); x.On = false; x.Strip = false; if (saving && c.Has("pc")) x.PowerMode = 1; return x; } saving = false; if (giveBack < 0) return c; if (DateTime.Now > giveUntil || c.PowerMode >= 0) { giveBack = -1; return c; } Config y = c.Clone(); y.PowerMode = giveBack; return y; // who left the mode to the notebook gets back the one it had
        }
        void CloakQuit_() { cloakTick.Stop(); lullTick.Stop(); if (Covered) { cloak.Order = CloakBoard.Leave; levers_.Lock(); } LullEnd_(); if (lullEye != null) lullEye.Dispose(); lullEye = null; if (cloak != null) cloak.Dispose(); cloak = null; }
        void CloakWoke_(bool open) { if (Covered && open) cloak.Session = true; }
    }
}
