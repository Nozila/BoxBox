using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyCompany("Nozila")] [assembly: AssemblyTitle("Box Box")]
[assembly: AssemblyDescription("Agente, jogos e controle do computador")]
[assembly: AssemblyProduct("Box Box")]
[assembly: AssemblyCopyright("Copyright (C) 2026 Nozila. Licença GPL-3.0")]
[assembly: AssemblyVersion("5.2.3.0")]

namespace BoxBox
{
    /// Shared memory between the two processes: the small one that drives the light and the window, which only
    /// exists while it is open. Layout: 0 version, 4 host id, 8 keyboard type, 12 colors (3 x RGB), 24 flags,
    /// 25 window is showing live numbers, 26 request from the window,
    /// 28 error length, 32 error, 4096 config length, 4100 config as JSON, 40960 readings length, 40964 readings as JSON.
    public sealed class Link : IDisposable
    {
        const int Size = 65536, StatsAt = 40960;
        readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; readonly Mutex gate; readonly EventWaitHandle changed;
        readonly byte[] colors = new byte[9]; string error = "\0";
        public Link(string name, bool create)
        {
            map = create ? MemoryMappedFile.CreateOrOpen(name + ".Link", Size) : MemoryMappedFile.OpenExisting(name + ".Link");
            view = map.CreateViewAccessor(); gate = new Mutex(false, name + ".Link.Gate");
            changed = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Changed");
        }
        public WaitHandle Changed { get { return changed; } }
        public int Version { get { return view.ReadInt32(0); } }
        public int Host { get { return view.ReadInt32(4); } set { view.Write(4, value); } }
        public int KeyboardType { get { return view.ReadInt32(8); } set { view.Write(8, value); } }
        public bool Closing { get { return view.ReadByte(24) != 0; } set { view.Write(24, (byte)(value ? 1 : 0)); } }

        /// One request from the window: 1 = look for the best voltage shift, 2 = stop looking, 3 = look even though the chip
        /// has been failing, 4 = compare again in the current game, 5 = start or stop a benchmark. Reading it clears it.
        public int Waiting { get { return view.ReadByte(26); } } // the order nobody took yet; reading Command takes it
        public int Command { get { int c = view.ReadByte(26); if (c != 0) view.Write(26, (byte)0); return c; } set { view.Write(26, (byte)value); changed.Set(); } }
        /// Where the window should go, asked by the menu near the clock. Reading it clears it.
        public int Heading { get { return view.ReadByte(27); } } // the same, without taking it: a look is not an arrival
        public int Page { get { int p = view.ReadByte(27); if (p != 0) view.Write(27, (byte)0); return p; } set { view.Write(27, (byte)value); } }
        public static readonly string[] Pages = { "now", "games", "bench", "memory", "machine", "keys", "settings", "hud", "talk", "assist", "day", "areas", "tasks", "alerts", "free", "advice", "controls", "mind", "desk", "loads", "friends", "reels", "net", "cams", "trial", "cloak", "models", "player" };
        public bool Watching { get { return view.ReadByte(25) != 0; } set { view.Write(25, (byte)(value ? 1 : 0)); changed.Set(); } }
        public Stats Stats
        {
            get { string s = ""; Locked(delegate { s = Text(StatsAt, Size - StatsAt - 4); }); return BoxBox.Stats.Parse(s); }
            set { string s = value.Json(); Locked(delegate { Text(StatsAt, s, Size - StatsAt - 4); }); }
        }

        void Locked(Action a)
        {
            try { gate.WaitOne(); } catch (AbandonedMutexException) { } // the other side died while holding it; the lock is ours now
            try { a(); } finally { gate.ReleaseMutex(); }
        }
        public void WriteColors(Rgb[] c)
        {
            for (int i = 0; i < 9; i++) colors[i] = c[i / 3].Byte(i % 3);
            view.WriteArray(12, colors, 0, 9);
        }
        public Rgb[] ReadColors()
        {
            view.ReadArray(12, colors, 0, 9); Rgb[] c = new Rgb[3];
            for (int z = 0; z < 3; z++) c[z] = new Rgb(colors[z * 3] / 255.0, colors[z * 3 + 1] / 255.0, colors[z * 3 + 2] / 255.0);
            return c;
        }
        public string Error
        {
            get { string s = null; Locked(delegate { s = Text(28, 4000); }); return s == "" ? null : s; }
            set { if (value == error) return; error = value; Locked(delegate { Text(28, value ?? "", 4000); }); }
        }
        public Config Read() { string s = ""; Locked(delegate { s = Text(4096, StatsAt - 4100); }); return Config.Parse(s); }
        /// Returns the version just written, so the writer can tell its own change from the other side's.
        public int Write(Config c, bool tellHost)
        {
            int v = 0; Locked(delegate { Text(4096, c.Json(), StatsAt - 4100); v = Version + 1; view.Write(0, v); });
            if (tellHost) changed.Set();
            return v;
        }
        string Text(int at, int max) { byte[] b = new byte[Math.Max(0, Math.Min(max, view.ReadInt32(at)))]; view.ReadArray(at + 4, b, 0, b.Length); return Encoding.UTF8.GetString(b); }
        void Text(int at, string s, int max)
        {
            byte[] b = Encoding.UTF8.GetBytes(s); if (b.Length > max) throw new InvalidOperationException(Lang.T("Texto grande demais para a memória compartilhada."));
            view.Write(at, b.Length); view.WriteArray(at + 4, b, 0, b.Length);
        }
        public void Dispose() { view.Dispose(); map.Dispose(); gate.Dispose(); changed.Dispose(); }
    }

    /// Tells that some key went down, never which one. Registered only while an effect reacts to typing.
    public sealed class KeyWatcher : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct RawDevice { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(RawDevice[] d, uint n, uint size);
        [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header);
        readonly Action pressed; readonly byte[] raw = new byte[128]; bool on;
        public KeyWatcher(Action a) { pressed = a; CreateParams p = new CreateParams(); p.Parent = new IntPtr(-3); CreateHandle(p); } // message-only window
        public void Enable(bool v)
        {
            if (v == on) return; on = v;
            RawDevice d = new RawDevice(); d.Page = 1; d.Usage = 6; d.Flags = v ? 0x100u : 1u; d.Target = v ? Handle : IntPtr.Zero; // keyboards, also in the background
            RegisterRawInputDevices(new RawDevice[] { d }, 1, (uint)Marshal.SizeOf(typeof(RawDevice)));
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00FF && on)
            {
                uint size = (uint)raw.Length, header = (uint)(8 + 2 * IntPtr.Size);
                // Only the up/down bit is looked at. The key code in the same block is never read.
                if (GetRawInputData(m.LParam, 0x10000003, raw, ref size, header) != uint.MaxValue && (raw[header + 2] & 1) == 0) pressed();
                Array.Clear(raw, 0, raw.Length);
            }
            base.WndProc(ref m);
        }
        public void Dispose() { Enable(false); DestroyHandle(); }
    }

    /// The shortcut that calls the agent from anywhere.
    sealed class Summon : NativeWindow, IDisposable
    {
        [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint with, uint key); [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id); readonly Action pressed; int held;
        public Summon(Action a) { pressed = a; CreateParams p = new CreateParams(); p.Parent = new IntPtr(-3); CreateHandle(p); }
        /// False when another program already has it.
        public bool Listen(int key) { if (key == held) return true; if (held != 0) UnregisterHotKey(Handle, 1); held = 0; if (key == 0) return true; if (!RegisterHotKey(Handle, 1, (uint)(key >> 8) | 0x4000, (uint)(key & 255))) return false; held = key; return true; }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) { pressed(); return; } base.WndProc(ref m); } public void Dispose() { Listen(0); DestroyHandle(); }
    }

    /// The process that stays: light engine and tray icon. It never loads the window toolkit.
    sealed partial class Host
    {
        readonly string file; Config config; readonly Firmware lights = new Firmware(); readonly Sensors sensors = new Sensors(); readonly Engine engine; readonly Monitor monitor; readonly GpuControl gpu = new GpuControl(); readonly Tuner tuner; string note;
        readonly Link link = new Link("BoxBox", true); readonly KeyWatcher keys; readonly NotifyIcon tray = new NotifyIcon(); QuickMenu quick; volatile Stats latest; Mail mail; volatile bool shut; int hidden = 2; bool playing;
        readonly System.Windows.Forms.Timer save = new System.Windows.Forms.Timer(), settle = new System.Windows.Forms.Timer(); readonly SynchronizationContext ui; Process window; Strip strip; Overlay overlay; readonly Bench bench; readonly FrameRing ring = new FrameRing(Setup.Old ? Before.Frames : FrameRing.Channel, true); DateTime scorched; bool told, quitting;

        readonly Stint stint = new Stint(); string Playing_ { get { Stats s = latest; return s == null || s.Game == null ? null : s.Key; } }
        [DllImport("user32")] static extern bool AllowSetForegroundWindow(int process);
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32")] static extern bool ShowWindow(IntPtr w, int how);
        [DllImport("user32")] static extern bool IsIconic(IntPtr w);
        [DllImport("kernel32")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
        /// Gives back to Windows the memory that is not being used.
        internal static void Rest() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); SetProcessWorkingSetSize(new IntPtr(-1), new IntPtr(-1), new IntPtr(-1)); }

        readonly Lamps lamps = new Lamps(); readonly Booth booth; readonly Glim glim = new Glim(); readonly Knock knock = new Knock(); Easel_ easel; readonly Mice mice = new Mice(new MiceBoard("BoxBox", true));
        public Host(string path, bool open, EventWaitHandle show, EventWaitHandle leave)
        {
            file = path; config = Config.Load(file); ui = SynchronizationContext.Current;
            link.Closing = false; link.Host = Process.GetCurrentProcess().Id; link.KeyboardType = lights.KeyboardType; link.Error = lights.Error; link.Write(config, false);
            engine = new Engine(lights, sensors, config);
            engine.Report = delegate(Rgb[] c, string failure) { link.WriteColors(c); lamps.Show(c); link.Error = lights.Error ?? failure; };
            sensors.Temperature = delegate { return monitor.Temperature; };
            tuner = new Tuner(gpu); tuner.Finished = delegate(Tuner.Result r) { ui.Post(delegate { note = r.Ok ? null : r.Text; if (r.Curve != null) { config = link.Read(); if (r.Bad > 0) config.CurveFailed(r.Curve); else if (r.Ok) { config.GpuCurveOk = r.Curve; config.GpuTune = true; config.GpuBefore = r.Before; config.GpuAfter = r.After; note = r.Text; } Mine(); return; } if (r.Bad > 0) { config = link.Read(); config.GpuBad = config.GpuBad == 0 ? r.Bad : Math.Min(config.GpuBad, r.Bad); if (!r.Ok) Mine(); } if (r.Ok) { config = link.Read(); if (r.Bad > 0) config.GpuBad = config.GpuBad == 0 ? r.Bad : Math.Min(config.GpuBad, r.Bad); config.GpuClean = 0; config.GpuOffset = r.Offset; config.GpuBefore = r.Before; config.GpuAfter = r.After; config.GpuTune = true; Mine(); } }, null); };
            monitor = new Monitor(lights, gpu, new PowerPlan(Path.Combine(Path.GetDirectoryName(file), "processador-original.json")), config, Path.Combine(Path.GetDirectoryName(file), "partidas.json")); link.Watching = false; monitor.Report = delegate(Stats s) { link.Stats = s; };
            bench = new Bench(ring, Path.Combine(Path.GetDirectoryName(file), "testes")); monitor.Testing = bench.Tick; monitor.Playing = delegate(bool on) { ui.Post(delegate { playing = on; Keys_(); Extras_(config.Working()); }, null); engine.Gentle = on && config.GameMode && config.Calm; };
            easel = new Easel_(new Screens_(), Path.Combine(Path.GetDirectoryName(file), "tela-antes.json")); if (easel.Recover()) note = easel.Rested ? Lang.T("O computador tinha ficado no descanso. Voltei o brilho e a energia ao que eram antes.") : Lang.T("A tela tinha ficado com os ajustes de um jogo. Voltei ao que era antes."); booth = new Booth(new Studio(), Path.Combine(Path.GetTempPath(), "BoxBox-fita"), delegate(string say) { ui.Post(delegate { if (quitting) return; Over(say, DateTime.Now); if (!monitor.InGame) Tell(say); }, null); }); booth.Memo = Path.Combine(Path.GetDirectoryName(file), "gravador-custo.txt"); booth.Front = monitor.InFront; booth.Falls = delegate { return Failures.Stock(Failures.Load(monitor.FailureFile), 7, DateTime.Now); }; string reels = config.Tape.Home; ThreadPool.QueueUserWorkItem(delegate { List<string> back = Reels.Rescue(reels); if (back.Count > 0) ui.Post(delegate { if (!quitting) Tell(Lang.T("Recuperei a gravação que estava aberta quando o computador desligou: ") + Path.GetFileName(back[0]) + "."); }, null); });
            monitor.Tuning = delegate { return tuner.Active; }; monitor.Extra = delegate(Stats s) { s.Tuning = tuner.Active; s.TunePercent = tuner.Percent; s.TuneText = tuner.Text; s.Lamps = lamps.Story; s.Followers = lamps.Seen; s.MouseLeft = mice.Left; if (s.Problem == null) s.Problem = note; };
            monitor.Met = delegate(string key, string name) { tuner.Cancel(); ui.Post(delegate { config = link.Read(); if (config.Remember(key, name)) Mine(); }, null); };
            monitor.Learned = delegate(string exe) { ui.Post(delegate { config = link.Read(); if (!config.Games.Contains(exe)) { config.Games.Add(exe); Mine(); } }, null); };
            monitor.Clean = delegate(int seconds) { ui.Post(delegate { config = link.Read(); config.GpuClean += seconds; Mine(); }, null); };
            monitor.Broke = delegate(Failure f) { ui.Post(delegate { if (!monitor.InGame) Tell(f.Title + ". " + f.Text); }, null); };
            monitor.Lowered = delegate(int by, string why) { ui.Post(delegate { Lower(by, why); }, null); };
            if (monitor.Interrupted) { monitor.ForgetInterruption(); bool drawn = config.CurveGood(); if (drawn) { config.CurveFailed(config.GpuCurve); note = Lang.T("O computador desligou com a sua curva ligada. Ela não será mais usada."); link.Write(config, false); } else if (config.GpuMemory > 0) { config.GpuMemory = 0; note = Lang.T("O computador desligou com a memória da placa acelerada. Voltei a memória ao original."); link.Write(config, false); } if (config.CardDrop()) { note = Lang.T("O computador desligou com o ajuste da placa ligado. Voltei tudo ao original."); link.Write(config, false); } if (!drawn && config.GpuOffset > 0) { config.GpuBad = config.GpuBad == 0 ? config.GpuOffset : Math.Min(config.GpuBad, config.GpuOffset); config.GpuClean = 0; config.GpuOffset = Math.Max(0, config.GpuOffset - 30); note = Lang.T("O computador desligou com o ajuste da placa ligado. Por segurança, baixei em 30 MHz."); link.Write(config, false); } }
            mice.Weak = delegate(MouseState m) { ui.Post(delegate { if (!quitting && !monitor.InGame) Tell(Lang.T("Bateria do mouse em cerca de ") + m.Percent + Lang.T("%. Ligue o cabo quando puder.")); }, null); };
            string place = Path.GetDirectoryName(file); long seenDesk = -1; Referee judge = new Referee(delegate { return monitor.GameId; }, delegate { Stats now = latest; return new string[] { now == null ? null : now.Key, now == null ? null : now.Name }; }, place); mice.Folder = place; mice.Front = delegate { return judge.App; }; mice.Refuse = judge.Why; mice.Shine = lamps.Own; mice.Book = delegate { long at = DeskBook.Stamp(place); if (at == seenDesk) return null; seenDesk = at; return DeskBook.Read(place); };
            mice.Tell_ = delegate(string t) { ui.Post(delegate { if (!quitting) Over(t, DateTime.Now); }, null); }; mice.Ready = delegate { ui.Post(delegate { if (!quitting && !monitor.InGame) Tell(Lang.T("O mouse está carregado. Pode tirar o cabo.")); }, null); };
            summon = new Summon(delegate { Reach.Call(Reach.Show, null, false); }); sensors.Wake = engine.Wake; keys = new KeyWatcher(sensors.KeyPressed);

            Dress(); tray.Text = "Box Box"; tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };
            quick = new QuickMenu(delegate { return config; }, delegate { return latest; }, delegate(string page) { return QuickMenu.Build(page, config, latest ?? new Stats(), lights.KeyboardType != 0, true, delegate(Action<Config> change) { config = link.Read(); change(config); Mine(); }, delegate(string to) { Open(to); }, delegate { bench.Toggle(); monitor.Resume(); }, Leave_); });
            tray.MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Right) quick.Pop(Cursor.Position); }; tray.Visible = true;

            pulse.Interval = 120000; pulse.Tick += delegate { bool back = seat.Really(Presence_.Here()); Places_(); if (back) Back_(false); Again_(); Muse(); Beat_(); }; pulse.Start();
            strip = new Strip(Open, quick.Pop, delegate(bool on) { monitor.Seen = on; }); overlay = new Overlay(delegate { config = link.Read(); Hud.Put(config, Playing_, (Hud.Level(config, Playing_) + 1) % (Hud.Own + 1)); Mine(); }, delegate { bench.Toggle(); monitor.Resume(); }, delegate { config = link.Read(); int was = Hud.Level(config, Playing_); Hud.Put(config, Playing_, was > 0 ? 0 : hidden); if (was > 0) hidden = was; Mine(); }); strip.Switched = delegate { overlay.Check(false); }; overlay.Placed = delegate(int x, int y) { config = link.Read(); config.Hud.X = x; config.Hud.Y = y; Mine(); }; monitor.Glance = delegate(Config c, Stats s) { latest = s; Reach.One.Game = monitor.GameId; Mood see = Seen_(s); if (see != trayMood) ui.Post(delegate { if (quitting) return; trayMood = see; Dress(); }, null); strip.Tick(c, s); s.Tape = booth.Look(s.Fps, s.Name ?? s.Game); TapeState reel = s.Tape; if (s.Game != null && knock.Shown) ui.Post(delegate { knock.Hide(); }, null); if (reel != null || glim.Shown) ui.Post(delegate { if (!quitting) glim.Tick(reel, config.Tape.Corner, monitor.InFront()); }, null); GameProfile own = s.Game == null ? null : config.Game(s.Key); ScreenLook rests = restLook; if (rests != null) easel.Tick(rests, IntPtr.Zero, true); else easel.Tick(own == null || !config.Has("games") ? null : own.Look, Screens_.Front(), s.Game != null && monitor.InFront()); if (s.Problem == null && easel.Problem != null) s.Problem = easel.Problem; stint.Look(ring, s); c = Hud.For(c, s.Key); string news = ringing; if (news != null && s.Game != null) { c = Loud(c); s = s.Aside(news); } overlay.Tick(c, s, monitor.GameId); }; bell.Tick += delegate { Ring(); };
            monitor.Scorched = delegate(int minutes) { ui.Post(delegate { if (quitting || scorched == DateTime.Today || monitor.InGame) return; scorched = DateTime.Today; Tell(Lang.T("A placa ficou ") + (minutes == 1 ? Lang.T("1 minuto") : minutes + Lang.T(" minutos")) + Lang.T(" na faixa em que a NVIDIA prevê desligar. Veja o que fazer em Diagnóstico.")); }, null); };
            save.Interval = 800; save.Tick += delegate { save.Stop(); Save(); };
            // Startup touches a lot of memory that is never used again; hand it back once.
            settle.Interval = 4000; settle.Tick += delegate { settle.Stop(); Rest(); }; settle.Start(); string home = Path.GetDirectoryName(file); Ai.Use(home); mail = new Mail(delegate { Around a = Near(Path.Combine(home, Diary.Name)); Action<Action<Diary>> keep = a.Edit; a.Edit = delegate(Action<Diary> c) { keep(c); ui.Post(delegate { if (!quitting) Ring(); }, null); }; a.Falls = Failures.Load(monitor.FailureFile); a.Games = Arbiter.Games(Path.Combine(home, "jogos.json"), config.Games); return a; }, delegate { return shut || Sensors.IdleSeconds() > 300 && !monitor.InGame; }, delegate { return shut; }); mail.Desk = new Desk { Config = config, State = delegate { Dictionary<string, object> r = null; ui.Send(delegate { r = Panel_(config, latest ?? new Stats(), lights.KeyboardType != 0); }, null); return r; }, Press = delegate(string page, string name) { bool ok = false; ui.Send(delegate { if (quitting) return; foreach (QuickMenu.Item i in Offer(page)) if (i.Name == name && (i.Tile || i.Check || i.Glyph == null) && i.Enabled && i.Do != null) { farPress = true; try { i.Do(); } finally { farPress = false; } ok = true; break; } }, null); return ok; }, Watched = delegate(bool on) { ui.Post(delegate { if (!quitting) monitor.Watching = on || link.Watching; }, null); } };
            On(link.Changed, delegate { monitor.Watching = Repose.Reads(link.Watching, false, Eyes.Dark); int c = link.Command; if (c == 1 || c == 3 || c == 40 || c == 41) { int bad = config.Steady ? 0 : Failures.Stock(Failures.Load(monitor.FailureFile), 7, DateTime.Now); if (config.Steady) note = Lang.T("O modo estabilidade está ligado. Desligue antes de procurar um undervolt."); else if ((c == 1 || c == 40) && bad > 0) note = Lang.T("A placa caiu ") + (bad == 1 ? Lang.T("1 vez") : bad + Lang.T(" vezes")) + Lang.T(" nos últimos 7 dias sem ajuste nenhum. Resolva isso antes do undervolt."); else { note = null; tuner.Bad = config.GpuBad; tuner.Start(c >= 40 ? link.Read().GpuCurve : null); } } else if (c == 2) tuner.Cancel(); else if (c == 4) monitor.CompareAgain(); else if (c == 5) { bench.Toggle(); monitor.Resume(); } else if (c == 6) Ring(); else if (c == 7) Open(); else if (c == Cloak.Order) Cover_(null); else if (c >= Clip.Toggle && c <= Clip.Go) Film_(c); int had = config.GpuOffset; config = link.Read(); if (had != config.GpuOffset) note = null; Use(); }); On(show, Open); On(leave, delegate { if (!monitor.Held) Quit(); }); /* asked from outside: an update, an installer. Never in the middle of a game; the person has the menu for that */
            Microsoft.Win32.SystemEvents.SessionSwitch += delegate(object o, Microsoft.Win32.SessionSwitchEventArgs e)
            {
                bool back = seat.Told(e.Reason); if (back) { engine.Refresh(); monitor.Resend(); } Places_(); if (back) ui.Post(delegate { Back_(false); }, null); if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) ui.Post(delegate { CloakWoke_(true); }, null); /* the other user may have another program that changed the lights and the card */
            };
            Microsoft.Win32.SystemEvents.PowerModeChanged += delegate(object o, Microsoft.Win32.PowerModeChangedEventArgs e) { engine.Refresh(); ui.Post(delegate { if (e.Mode == Microsoft.Win32.PowerModes.Resume) warm = 0; Rounds(Repose.Whole(false, e.Mode == Microsoft.Win32.PowerModes.Resume)); if (e.Mode == Microsoft.Win32.PowerModes.Resume) Back_(true); }, null); if (e.Mode == Microsoft.Win32.PowerModes.Resume) monitor.Resend(); };
            Microsoft.Win32.SystemEvents.SessionEnding += delegate { Trail.End(DateTime.Now); easel.Back(); Save(); mice.Rest(); monitor.ForgetInterruption(); };
            sentry = new Sentry(delegate { return monitor.InGame; }, delegate(string say, bool phone) { ui.Post(delegate { if (quitting) return; Over(say, DateTime.Now); if (!monitor.InGame) Tell(Short(say)); if (phone) Away_(say, null, "cams"); }, null); }); sentry.Send = delegate(string say, string photo) { ui.Post(delegate { if (!quitting) Away_(say, photo, "cams"); }, null); }; if (config.Has("day")) sentry.Start(); Doorman.Start();
            eyes = new Eyes(delegate(bool dark) { if (quitting) return; engine.Wake(); monitor.Watching = Repose.Reads(link.Watching, false, dark); if (!dark) { strip.Check(); monitor.Resume(); Back_(false); } }); /* some notebooks only turn the screen off to sleep, and never say that they slept */
            seat.Really(Presence_.Here()); Places_(); Use(); save.Stop(); engine.Start(); monitor.Start(); rounds.Interval = Repose.First; rounds.Tick += delegate { rounds.Interval = Repose.Round; Rounds(Repose.Whole(true, false)); }; rounds.Start(); CloakBegin_(); Use(); Idle_(); Rounds(Repose.Whole(false, false)); if (open && !Covered) Open(); ui.Post(delegate { if (!quitting) Ring(); }, null); // the diary is read after the window was asked to open, and not before
        }
        readonly Sentry sentry; readonly Eyes eyes;
        /// The network of the house, by itself, only when the person asked for that. Somebody that had never been there is told once.
        void House_() { if (!config.Has("day") || monitor.InGame) return; ThreadPool.QueueUserWorkItem(delegate { List<Thing> l; try { l = Lan.Round(delegate { return quitting || monitor.InGame; }); } catch (Exception) { return; } if (l == null || l.Count == 0) return; string say = l.Count == 1 ? Lang.T("Aparelho novo na sua rede: ") + l[0].Title + " (" + l[0].Ip + "). " + l[0].Proof : l.Count + Lang.T(" aparelhos novos na sua rede. Veja em Dia a dia, Rede de casa."); ui.Post(delegate { if (quitting) return; if (!monitor.InGame) Tell(Short(say)); Away_(say); }, null); }); }
        /// How long the way to the internet takes, one short look at a time, so that the page of the network can tell the story of the day.
        void Beat_() { if (!config.Has("day") || monitor.InGame) return; ThreadPool.QueueUserWorkItem(delegate { try { Nerve.Round(delegate { return quitting || monitor.InGame; }); } catch (Exception) { } }); }
        void On(WaitHandle h, Action a) { ThreadPool.RegisterWaitForSingleObject(h, delegate { ui.Post(delegate { if (!quitting) a(); }, null); }, null, -1, false); }
        void Lower(int by, string why) { config = link.Read(); if (config.CurveGood()) { config.CurveFailed(config.GpuCurve); note = Lang.T("O driver da placa falhou com a sua curva ligada. Ela não será mais usada."); Mine(); return; } if (config.CardDrop()) { note = Lang.T("O driver da placa falhou com o seu ajuste ligado. Voltei tudo ao original."); Mine(); return; } config.GpuBad = config.GpuBad == 0 ? config.GpuOffset : Math.Min(config.GpuBad, config.GpuOffset); config.GpuClean = 0; config.GpuOffset = Math.Max(0, config.GpuOffset - by); note = why; Mine(); }
        void Mine() { link.Write(config, false); Use(); }
        void Keys_() { if (overlay == null || quitting) return; string taken = overlay.Listen(playing, config.Hud); if (taken != null) note = Lang.T("Outro programa já usa ") + taken + Lang.T(". Escolha outro atalho em Jogos, Overlay."); }
        readonly Summon summon; Process agent;
        /// The shortcut of the agent, and the agent itself kept open when the user asked for that.
        void Agent_() { bool on = config.Has("agent"); if (!summon.Listen(on ? config.Agent.Key : 0)) note = Lang.T("Outro programa já usa ") + Hud.Say(config.Agent.Key) + Lang.T(". Escolha outro atalho em Ajustes, Agente."); if (on && config.Agent.Ready && (agent == null || agent.HasExited)) agent = Launch("--agent"); }
        string worn; readonly Chords chords = new Chords(); readonly WinLock winlock = new WinLock(); int warm; bool? plugged; DateTime lookedDriver;
        /// The shortcuts of the user, the key that is locked, the tone of the screen and what changes with the plug.
        void Extras_(Config c)
        {
            List<KeyValuePair<int, Action>> l = new List<KeyValuePair<int, Action>>(); foreach (Preset x in config.Presets) { Preset p = x; l.Add(new KeyValuePair<int, Action>(p.Key, delegate { config = link.Read(); Preset q = Preset.Find(config, p.Name); if (q == null) return; q.Use(config); Mine(); Over(Lang.T("Perfil em uso: ") + q.Name, DateTime.Now); if (!monitor.InGame) Tell(Lang.T("Perfil em uso: ") + q.Name + "."); })); } if (config.Has("agent") || config.Has("day")) foreach (Combo x in config.Combos) { string t = x.Text; l.Add(new KeyValuePair<int, Action>(x.Key, delegate { Spoken_(t); })); }
            booth.Apply(c.Tape, playing ? monitor.GameId : 0, latest == null ? null : latest.Name ?? latest.Game); if (playing && (Clip.Here || c.Tape.Own)) { Hud h = config.Hud; l.Add(new KeyValuePair<int, Action>(h.KeyFilm, delegate { Film_(Clip.Toggle); })); l.Add(new KeyValuePair<int, Action>(h.KeyLast, delegate { Film_(Clip.Last); })); l.Add(new KeyValuePair<int, Action>(h.KeyPhoto, delegate { Film_(Clip.Photo); })); if (c.Tape.Own) l.Add(new KeyValuePair<int, Action>(h.KeyPause, delegate { Film_(Clip.Pause); })); }
            if (config.Cloak.Key != 0) l.Add(new KeyValuePair<int, Action>(config.Cloak.Key, delegate { Cover_(null); })); if (config.Dictate != 0) l.Add(new KeyValuePair<int, Action>(config.Dictate, Dictation)); string taken = chords.Listen(l); if (taken != null) note = Lang.T("Outro programa já usa ") + taken + Lang.T(". Escolha outro atalho em Computador, Controles."); winlock.Game = delegate { return monitor.GameId; }; winlock.Set(playing && c.WinLock); Tone(c);
        }
        /// Not over a game: typing by itself there is what the protections against cheating look for.
        void Dictation() { if (Dictate.Halt()) return; if (monitor.InGame) { Over(Lang.T("O ditado não funciona com jogo aberto."), DateTime.Now); return; } if (!Parcel.Ear) { Tell(Lang.T("Baixe a voz em Ajustes, Voz e IA para ditar.")); return; } using (Launch("--dictate")) { } }
        void Tone(Config c) { int h = DateTime.Now.Hour, to = c.WarmNight && h >= 6 && h < 19 ? 0 : c.Warmth; if (to == warm) return; warm = to; int k = Switches.Tone(to); if (!easel.Under(Switches.Ramp(k))) Switches.Warm(k); }
        /// A sentence that came from a key: the same path of the conversation, and the answer as a notice.
        void Spoken_(string text)
        {
            string where = Path.Combine(Path.GetDirectoryName(file), Diary.Name); Around a = Near(where); ThreadPool.QueueUserWorkItem(delegate { Action<string> tell = delegate(string x) { ui.Post(delegate { if (quitting) return; Over(Short(x), DateTime.Now); if (!monitor.InGame) Tell(Short(x)); }, null); }; string say = null; try { Ai.Use(Path.GetDirectoryName(file)); Reply r = null; a.Edit(delegate(Diary d) { r = Brain.Answer(text, d, a); }); if (r == null) return; if (r.Change != null) a.Apply(r.Change); if (r.Command != 0) a.Command(r.Command); if (r.Act != null) { Reach.Ask(r.Act); return; } say = r.Text; if (r.Later != null) { if (!string.IsNullOrEmpty(say)) tell(say); say = r.Later(); } } catch (AiError e) { say = e.Say; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Exception) { say = Lang.T("Não consegui fazer isso."); } /* nothing that goes wrong here may close the program */ if (!string.IsNullOrEmpty(say)) tell(say); });
        }
        /// Called now and then: the plug, the hour and, once a week when asked for, the driver.
        /// whole: also what is heavy (Repose.Whole). The cable is seen every time.
        void Rounds(bool whole)
        {
            if (quitting) return; bool on = SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline; if (plugged == null || plugged != on) { plugged = on; config = link.Read(); if (Preset.Plug(config, on)) Mine(); } Tone(config.Working()); if (!renewTold) { renewTold = true; string told = Renew.Told(Path.GetDirectoryName(file)); if (told != null) Tell(told); } if (!whole) return; Renew_(); Part_(); House_(); Stroll_(); Fluent_(); if (!monitor.InGame) ThreadPool.QueueUserWorkItem(delegate { try { if (Depot.Waiting) Depot.Finish(); } catch (Exception) { } }); /* what came with Steam open is handed over after it closes */ if (!config.DriverWatch || monitor.InGame || (DateTime.Now - lookedDriver).TotalHours < 6) return; lookedDriver = DateTime.Now; string stamp = Path.Combine(Path.GetDirectoryName(file), "driver-visto.txt"); ThreadPool.QueueUserWorkItem(delegate
            {
                try { string seen = File.Exists(stamp) ? File.ReadAllText(stamp) : ""; if (File.Exists(stamp) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(stamp)).TotalDays < 7) return; DateTime since; string mine = Changes.Driver(out since); if (mine == null) return; string chip = DriverNews.Chip(); DriverNews n = DriverNews.Ask(chip); if (n.Problem != null) return; DriverCase why = n.Version == seen ? null : DriverCase.Of(mine, since, n, Path.GetDirectoryName(file), chip, DateTime.Now); bool worth = why != null && why.Worth; Store.Write(stamp, worth ? n.Version : seen); if (worth) /* a version with nothing for this person is not news */ ui.Post(delegate { if (!quitting) Tell(Lang.T("Saiu o driver ") + n.Version + Lang.T(" da NVIDIA. Você usa o ") + mine + ". " + why.Text + Lang.T(" Veja em Computador, Desempenho.")); }, null); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            });
        }
        /// The driver of the card was changed with the program open. The library it loaded belongs to the old one, so it opens again by itself, with nothing of the person's on the screen.
        void Again_()
        {
            if (!CardLib.Any || quitting || Covered) return; bool open = false; try { open = window != null && !window.HasExited; } catch (InvalidOperationException) { } if (!CardLib.Settled(DateTime.UtcNow) || !CardLib.Free(monitor.Held, open, Reach.Busy || Speech.Busy || Chore.Busy || tuner.Active || Haul.Busy, knock.Shown, Sensors.IdleSeconds())) return;
            try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Install.Self, "--reopen quiet") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { }
        }
        DateTime knocked;
        /// The part with permission is older than this program: it is told to look for the published one. It takes no order about which, and here nobody waits for the answer.
        void Part_()
        {
            string home = Path.GetDirectoryName(file), part = Setup.New; if (monitor.Held || (DateTime.UtcNow - knocked).TotalMinutes < 61 || !Setup.Current || !Steward.Knows(part)) return; double use = link.Stats.GpuUse; bool others = Presence_.Crowd() && (use < 0 || use >= Parting.Light); /* the game of another user is not seen from here */
            if (!Steward.Worth(true, Steward.On(home), Renew.Mine, Install.Number(Setup.Helper), false, others)) return; knocked = DateTime.UtcNow; ThreadPool.QueueUserWorkItem(delegate { try { if (!Handover.Game(home)) Setup.RunTask(Steward.Task); } catch (System.ComponentModel.Win32Exception) { } catch (IOException) { } });
        }
        /// Whether the model of this computer can hold a conversation is measured when nobody is here: no game, nothing being done, the charger in, and the graphics chip idle.
        void Fluent_()
        {
            Func<bool> still = delegate { return !quitting && !monitor.Held && !Reach.Busy && !Speech.Busy && !Chore.Busy && Sensors.IdleSeconds() >= 5 && SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline; }; if (Sensors.IdleSeconds() < 180 || !still()) return;
            ThreadPool.QueueUserWorkItem(delegate { try { Func<bool> start = delegate { double use = link.Stats.GpuUse; return still() && use < 20 && Monitor.Free() > 3 && !Handover.Game(Path.GetDirectoryName(file)); }; Fluent.Tend(start, still); } catch (Exception) { } /* not measured now: another time */ });
        }
        volatile bool renewing; bool renewTold;
        /// Once a day asks for a newer version. By itself it only goes in with the window closed, no game and nobody at the computer.
        void Renew_()
        {
            string home = Path.GetDirectoryName(file); if (config.Updates == 2 || renewing || monitor.Held || Covered) return; bool alone = config.Updates == 0; Func<bool> calm = delegate { bool open = false; try { Process w = window; open = w != null && !w.HasExited; } catch (InvalidOperationException) { } return Renew.Calm(monitor.Held, open, Reach.Busy || Speech.Busy, Sensors.IdleSeconds(), Covered); }; bool first = calm(); renewing = true; ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Renewal r = Renew.Read(home); string had = r.Version; if (Renew.Due(r, DateTime.Now)) { if (Renew.Look(home) != null) return; r = Renew.Read(home); } if (r.Version == null || !Renew.Newer(r.Version, Renew.Mine) || Renew.Same(r.Version, r.Refused)) return;
                    if (!alone) { if (had != r.Version) { string v = r.Version; ui.Post(delegate { if (!quitting) Tell(Lang.T("Saiu o Box Box ") + v + Lang.T(". Para atualizar, abra Ajustes, Sobre.")); }, null); } return; }
                    if (Renew.Fetch(home, null) == null && first && calm()) Renew.Go(home, false); /* asked again: the download takes minutes, and the cover may have gone up meanwhile */
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { } finally { renewing = false; }
            });
        }
        readonly System.Windows.Forms.Timer rounds = new System.Windows.Forms.Timer();
        /// The icon near the clock and the shortcuts follow the shape and the colors. The strip, the menu and the overlay read them at each drawing.
        volatile Mood trayMood = Mood.Calm;
        /// The icon by the clock: the machine, or the agent when it works or waits for an answer.
        static Mood Seen_(Stats s) { bool works = Reach.Busy; Reach r = Reach.One; return Temper.Tray(Mind.Glance(s), works, works && r.State == Reach.Asking, works ? r.Say : null, works && r.Sure); }
        void Dress() { string now = config.Shape + config.Palette; bool other = now != worn; if (!other && trayMood == trayWorn) return; worn = now; trayWorn = trayMood; Icons.Wear(tray, config.Shape, config.Palette, trayWorn); if (other) Icons.Fresh(Path.GetDirectoryName(file), config.Shape, config.Palette); }
        Mood trayWorn = Mood.Calm;
        void Use() { Config c = Rested_(config.Working()); Dress(); Keys_(); Extras_(c); Agent_(); keys.Enable(c.Has("keys") && c.On && (c.Effect == "typing" || c.Effect == "keys")); engine.Apply(c); lamps.Like(Sonix.Twin(c)); lamps.Taste(c.Lamps); lamps.Enable(c.Has("keys") && c.Match); mice.Apply(c.Mouse); monitor.Apply(c); save.Stop(); save.Start(); }
        void Save()
        {
            if (Store.Shut(file)) { Config had = Config.Load(file); if (!Store.Shut(file)) { config = had; Mine(); Tell(Lang.T("As suas preferências não abriram quando o Box Box começou. Agora abriram, e voltaram a valer.")); return; } }
            if (!Store.Write(file, config.Json(), true)) Tell(Lang.T("Não consegui salvar as preferências. Veja se o disco está cheio ou se a pasta do Box Box está protegida."));
        }
        readonly System.Windows.Forms.Timer bell = new System.Windows.Forms.Timer(); volatile string ringing; DateTime quiet; bool woke; /* what it was doing when it closed was already looked at */ readonly HashSet<string> rung = new HashSet<string>(); // ringing: what is being shown over the game
        /// Says what has come due and sleeps until the next one. With nothing marked, it does not wake at all.
        readonly Presence_ seat = new Presence_();
        /// Two users of Windows may have this program open at the same time. Only the one of who is in front touches lights, fans and card.
        void Places_() { bool away = seat.Away; if (shut != seat.Shut) { shut = seat.Shut; engine.Locked(shut); } if (away) tuner.Cancel(); engine.Yielded = away; lamps.Yielded = away; monitor.Yielded = away; }
        /// Somebody is here again: what came due meanwhile is said now, and the phone is listened to now, and not when the clocks of before end.
        readonly Missed_ missed = new Missed_();
        void Back_(bool slept) { if (quitting) return; string late = missed.Take(seat.Away); if (late != null) { Over(late, DateTime.Now); Tell(Short(late)); } Ring(); mail.Back(slept); }
        void Ring()
        {
            if (quitting) return; mail.Look(); bell.Stop(); DateTime now = DateTime.Now; if (ringing != null && now >= quiet) ringing = null; string where = Path.Combine(Path.GetDirectoryName(file), Diary.Name); double wait = ringing != null ? (quiet - now).TotalSeconds : -1; try
            {
                if (!woke) { bool kept; string home = Path.GetDirectoryName(where); stopped = Midst.Stopped(home); if (File.Exists(where)) Diary.Edit(where, delegate(Diary d) { Chore.Wake(d, now, stopped != null); Goal.Wake(d, now, stopped); }, out kept); woke = true; Middle_(where); if (!Midst.Any(home)) stopped = null; Midst.Forget(home); } List<string> say = new List<string>(); Diary.News news; double left = Diary.Check(where, now, rung, say, out news); if (left >= 0) wait = wait < 0 ? left : Math.Min(wait, left); if (!config.Has("day") && !config.Has("agent")) { bell.Stop(); return; } if (say.Remove(Diary.Summary)) Morning(where, news.Aloud); if (news.Chores.Count > 0) Work_(where, news.Chores, news.Aloud); Look_(where, news.Aloud); if (news.Goal != null) Pursue(where, news.Goal, news.Aloud); if (news.Listening && config.Has("agent")) Listen();
                if (seat.Away) { missed.Add(say); if (news.Show != null && !news.Soft) missed.Add(new string[] { news.Show }); } if (say.Count > 0) { Over(say[say.Count - 1], now); wait = left >= 0 ? Math.Min(left, 20) : 20; string all = string.Join("\n", say.ToArray()); Tell(Short(all)); Away_(all, null, "day"); if (news.Aloud) Aloud(); else if (!seat.Away) System.Media.SystemSounds.Exclamation.Play(); } else if (news.Show != null) { Over(news.Show, now); wait = left >= 0 ? Math.Min(left, 20) : 20; Stats s = latest; if (!news.Soft && (s == null || s.Game == null)) Tell(Short(news.Show)); }
            }
            catch (IOException) { wait = 5; } catch (UnauthorizedAccessException) { wait = 60; }
            if (wait >= 0) { bell.Interval = (int)(Math.Min(60, Math.Max(.2, wait)) * 1000); bell.Start(); } // at most a minute, because a sleeping computer stops the count
        }
        /// What the agent was doing when it was cut. A moment ago, with nothing that needed a yes: it goes on. Otherwise the notice with the button waits for the person.
        void Middle_(string where)
        {
            string folder = Path.GetDirectoryName(where); if (quitting || Reach.Busy || !Midst.Any(folder)) return; DateTime when, now = DateTime.Now; Journey j = Midst.Read(folder, out when); if (j == null && (now - when).TotalMinutes < 1) return; /* it is being written */ string go = null; bool ok; try { Diary.Edit(where, delegate(Diary d) { bool cut = Midst.Recover(j, when, d, now, out go, stopped != null); if (go != null && (monitor.InGame || !config.Has("agent"))) go = null; if (cut && go != null) d.Told(Lang.T("O programa fechou no meio do pedido. Continuo de onde parei: ") + Talk.Lower(Spot.Short(go, 90)) + ".", now); }, out ok); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
            if (!ok) return; stopped = null; Midst.Gone(folder); if (go != null) Reach.Ask(go);
        }
        /// The buttons of the menu near the clock, which are the same ones on the phone.
        List<QuickMenu.Item> Offer(string page) { return QuickMenu.Build(page, config, latest ?? new Stats(), lights.KeyboardType != 0, true, delegate(Action<Config> change) { config = link.Read(); change(config); Mine(); }, delegate { }, delegate { bench.Toggle(); monitor.Resume(); }, delegate { }); }
        /// What the phone shows about the computer.
        internal static Dictionary<string, object> Panel_(Config c, Stats s, bool lights)
        {
            List<object> tiles = new List<object>(), warns = new List<object>(); Dictionary<string, object> pages = Ai.Map(); Action<Action<Config>> none = delegate { }; foreach (QuickMenu.Item i in QuickMenu.Build("main", c, s, lights, true, none, null, null, null)) if (i.Tile) { tiles.Add(Ai.Map("name", i.Name, "state", i.State, "on", i.On, "can", i.Enabled, "glyph", ((int)i.Glyph[0]).ToString("x4"), "page", i.Page)); if (i.Page == null) continue; List<object> l = new List<object>(); foreach (QuickMenu.Item o in QuickMenu.Build(i.Page, c, s, lights, true, none, null, null, null)) if (o.Glyph == null) l.Add(new object[] { o.Name, o.Check, o.Note }); pages[i.Page] = l.ToArray(); }
            if (s.Game != null && s.Warns != null) foreach (Warn w in s.Warns) warns.Add(new object[] { w.Title, w.Text, w.Fix }); if (s.Problem != null) warns.Add(new object[] { Lang.T("Ajuste não aplicado"), s.Problem, null });
            return Ai.Map("pc", Ai.Map("game", s.Game == null ? null : s.Name ?? s.Game, "part", Lang.T(s.Part), "fps", s.Fps, "low", s.Low, "headline", s.Headline(), "idle", Lang.T("Tudo calmo por aqui."), "played", s.Played < 60 ? null : Ui.Long(s.Played), "cpuUse", s.CpuUse, "cpuTemp", s.CpuTemp, "cpuWatts", s.CpuWatts, "cpuHot", s.CpuHot, "gpuUse", s.GpuUse, "gpuTemp", s.GpuTemp, "gpuWatts", s.GpuWatts, "gpuHot", s.GpuHot, "ram", Math.Round(s.TotalGb - s.FreeGb, 1), "ramAll", Math.Round(s.TotalGb, 1), "video", Math.Round(s.VideoUsed, 1), "videoAll", Math.Round(s.VideoTotal, 1), "warns", warns.ToArray(), "tiles", tiles.ToArray(), "pages", pages));
        }
        /// To the phone too, when the user is not here.
        void Away_(string s, string photo = null, string page = "talk") { Heard_(s, page == "tasks"); mail.Push(s, delegate { return Diary.Load(Path.Combine(Path.GetDirectoryName(file), Diary.Name)).Setup.Asleep(DateTime.Now); }, photo == null ? null : new List<string> { photo }, page); }
        static string Short(string s) { return s.Length > 240 ? s.Substring(0, 240) + "…" : s; }
        void Over(string text, DateTime now) { ringing = text; quiet = now.AddSeconds(Math.Min(20, 5 + text.Length / 12)); }
        Process voice; DateTime voiceAt;
        internal static Process Launch(string mode) { try { return Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, mode) { UseShellExecute = false }); } catch (System.ComponentModel.Win32Exception) { return null; } }
        /// Starts the process that listens, when the user turned the microphone or the captions on. If it dies right away it is not started again and again.
        void Listen()
        {
            if (quitting || voice != null && !voice.HasExited || (DateTime.Now - voiceAt).TotalSeconds < 4 || !Parcel.Get("motor").Here) return; voiceAt = DateTime.Now; Process p = voice = Launch("--voice"); if (p == null) return; p.EnableRaisingEvents = true; p.Exited += delegate { ui.Post(delegate { if (!quitting && p.ExitCode != 0 && (DateTime.Now - voiceAt).TotalSeconds > 30) Ring(); }, null); };
        }
        /// Speaks the last line of the conversation in a process of its own, so that this one stays small.
        void Aloud() { if (seat.Away || Covered) return; /* another person would hear it */ using (Launch("--say")) { } }
        readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer(); volatile bool musing; readonly Drain battery = new Drain(); readonly Fetches fetches = new Fetches(); readonly List<Fetched> landed = new List<Fetched>(); readonly Upkeep upkeep = new Upkeep();
        DateTime proved; List<Nudge> proofs = new List<Nudge>(); // the test of the falls that is going on, looked at every half an hour
        /// Every two minutes: measures what only time shows, like the battery going and the downloads and, with the user at the computer, looks for something worth calling them for.
        void Muse()
        {
            if (quitting || musing || !config.Has("day") && !config.Has("agent")) return; musing = true; Middle_(Path.Combine(Path.GetDirectoryName(file), Diary.Name)); bool idle = Sensors.IdleSeconds() > 180, away = Reach.Busy || shut || idle && !Senses.Present; /* somebody watching a film does not touch the mouse, and still has to know that the battery is ending */ PowerStatus p = SystemInformation.PowerStatus; int charge = p.BatteryLifePercent > 1 || (p.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 ? -1 : (int)Math.Round(p.BatteryLifePercent * 100); bool cable = p.PowerLineStatus != PowerLineStatus.Offline; string folder = Path.GetDirectoryName(file), where = Path.Combine(folder, Diary.Name); ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Diary d = Diary.Load(where); if (d.Setup.Spark < 1) return; DateTime now = DateTime.Now; if (config.Has("games")) Meets.Look(folder, now, monitor.InGame); battery.Add(now, charge, cable); if (!monitor.InGame) { landed.RemoveAll(delegate(Fetched x) { return (now - x.At).TotalMinutes > 45; }); landed.AddRange(fetches.Look(Drawer.Downloads, now)); upkeep.Read(now); } else upkeep.Forget(); bool kept; if (away) { if (d.Called != null && (now - Store.Time(d.Called.Time)).TotalMinutes < 15) Diary.Edit(where, delegate(Diary x) { x.Called = null; x.Dirty = true; }, out kept); return; } /* they left before they could answer */ if (d.Called != null && !idle) d = Diary.Edit(where, delegate(Diary x) { Senses.Learn(x, now); }, out kept); Ai.Use(folder); List<Event> soon = string.IsNullOrEmpty(d.Setup.Calendar) ? null : Agenda.Between(d, now, now.AddHours(1)); Company scene = Senses.Now(monitor.InGame, soon != null && Agenda.Busy(d, now)); double free = -1; try { free = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace / 1073741824.0; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    List<Nudge> all = Senses.Look(d, soon, battery, landed, now); all.AddRange(Alive.Look(d.Setup.Spark, Arbiter.Played(folder, config.Games), Failures.Load(monitor.FailureFile), d.Chores, d.Deed, free, now, Cross.Latest(folder, Failures.Load(monitor.FailureFile), now), Changes.Load(Path.Combine(folder, "mudancas.json")))); if (d.Setup.Spark > 0 && !monitor.InGame && (now - proved).TotalMinutes > 30) { proved = now; proofs = Proving.Look(folder, now); } all.AddRange(proofs); if (!monitor.InGame) all.AddRange(upkeep.Tell(now, Environment.ProcessorCount)); Nudge n = Senses.Choose(all, d, scene, now); if (n == null) return; bool urgent = n.Rank >= 3; string say = urgent ? n.Text : Alive.Say(n, d.Talk, Ai.Ready && Maker.Get(Thinker.Now.Use).Local); if (quitting || monitor.InGame) return; // a match began while it was thinking: later
                    bool ok; Diary.Edit(where, delegate(Diary x) { if (scene.Quiet) Alive.Mark(x, n, now); else Senses.Mark(x, n, say, DateTime.Now); if (say != null) x.Told(say, DateTime.Now); }, out ok); if (say == null || !ok) return; bool aloud = d.Setup.Voice != "off" && d.Setup.Mode == "normal";
                    ui.Post(delegate { if (quitting) return; if (scene.Quiet || monitor.InGame) { string seen = n.Veil ?? say; Over(seen, DateTime.Now); if (!monitor.InGame) Tell(Short(seen)); return; } /* what cannot wait is written, and makes no noise over a game, a film or a meeting */ Knock_(where, n, Short(say)); Away_(say, null, Alive.Page(n.Key)); if (aloud) Aloud(); else System.Media.SystemSounds.Asterisk.Play(); }, null);
                }
                catch (Exception) { } /* a notice that did not come out closes nothing */ finally { musing = false; }
            });
        }
        /// The notice with its button. Letting it pass is an answer too, and Senses reads it later.
        void Knock_(string where, Nudge n, string say)
        {
            if (Covered) { Heard_(say, false); return; } Help h = Knock.Of(n); knock.Show(say, h, Strip.Bright, delegate(bool? how)
            {
                if (how == null || quitting) return; DateTime now = DateTime.Now; string open = null, back = null; bool ok = false; try { Diary.Edit(where, delegate(Diary d) { Senses.Pressed(d, n, how == true, now); if (how == true && h != null) back = Knock.Do(h.Go, d, now, out open); if (back != null) d.Told(back, now); }, out ok); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (!ok) { Tell(Lang.T("Não consegui gravar isso agora. Tente de novo pela janela.")); return; } if (back != null) { Tell(Short(back)); Ring(); return; } if (open == null) return; string[] p = open.Split(new char[] { ':' }, 2); if (p[0] == "page") Open(p[1]); else if (p[0] == "say") Spoken_(p[1]); else try { using (Process.Start(p[0] == "folder" ? Drawer.Downloads : p[1])) { } } catch (System.ComponentModel.Win32Exception) { } catch (IOException) { }
            }, Temper.Notice(Senses.Kind(n.Key), n.Grave));
        }
        /// The summary of the day, made apart because it may ask the internet.
        void Morning(string where, bool aloud)
        {
            Around a = new Around(); a.Stats = latest ?? new Stats(); a.Config = config; a.Now = DateTime.Now; a.Read = delegate { return Diary.Load(where); }; a.Edit = delegate(Action<Diary> c) { bool ok; Diary.Edit(where, c, out ok); }; string folder = Path.GetDirectoryName(file); ThreadPool.QueueUserWorkItem(delegate
            {
                string s; try { Ai.Use(folder); a.Falls = Failures.Load(monitor.FailureFile); s = Brain.Brief(a); a.Edit(delegate(Diary d) { d.Told(s, DateTime.Now); }); } catch (Exception) { return; } ui.Post(delegate { if (quitting) return; Over(s, DateTime.Now); Away_(s); if (!monitor.InGame) Tell(Short(s)); if (aloud) Aloud(); }, null);
            });
        }
        readonly System.Windows.Forms.Timer glance = new System.Windows.Forms.Timer(); Watchman watchman = new Watchman(); List<Chore> waiting = new List<Chore>(); bool loud;
        /// The tasks that wait for something to happen are looked at every 6 seconds, and only while there is one.
        void Look_(string where, bool aloud)
        {
            loud = aloud; try { Diary d = Diary.Load(where); waiting = d.Chores.FindAll(delegate(Chore c) { return c.On && c.Waits; }); watchman.Sites = d.Sites; watchman.Others = d.Chores; } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; } if (waiting.Exists(delegate(Chore c) { return c.Eye.StartsWith("task|") && !watchman.Others.Exists(delegate(Chore x) { return x.Id == c.Eye.Split('|')[1]; }); })) { bool kept; try { Diary.Edit(where, delegate(Diary d) { Chore.Orphans(d); }, out kept); } catch (IOException) { } catch (UnauthorizedAccessException) { } } if (waiting.Count == 0) { glance.Stop(); watchman = new Watchman(); return; } if (glance.Enabled) return; glance.Interval = 6000; glance.Tick -= Glance_; glance.Tick += Glance_; glance.Start(); Glance_(null, null);
        }
        int glancing; /* one look at a time, out of the way of the window, and more seldom during a game */
        void Glance_(object o, EventArgs e)
        {
            if (quitting) return; int every = monitor.InGame ? 30000 : 6000; if (glance.Interval != every) glance.Interval = every; if (Interlocked.CompareExchange(ref glancing, 1, 0) != 0) return; List<Chore> list = waiting; Watchman w = watchman; w.Game = delegate { return monitor.InGame; }; string where = Path.Combine(Path.GetDirectoryName(file), Diary.Name); ThreadPool.QueueUserWorkItem(delegate
            {
                List<Chore> now = new List<Chore>(), moved = new List<Chore>(); try { w.Keep(list); foreach (Chore c in list) { string was = c.Seen, s = w.Look(c, DateTime.Now); if (c.Seen != was) moved.Add(c); if (s != null) { c.News = s; now.Add(c); } } bool ok; if (moved.Count > 0) Diary.Edit(where, delegate(Diary d) { foreach (Chore c in moved) { Chore x = d.Chores.Find(delegate(Chore y) { return y.Id == c.Id; }); if (x != null && x.On && x.Seen != c.Seen) { x.Seen = c.Seen; d.Dirty = true; } } }, out ok); } catch (Exception) { } finally { Interlocked.Exchange(ref glancing, 0); } if (now.Count > 0) ui.Post(delegate { if (!quitting) Work_(where, now, loud); }, null);
            });
        }
        /// Does the tasks whose time has come, one after the other, out of the way of the rest. What needs the screen goes to the agent.
        Around Near(string where)
        {
            Around a = new Around(); a.Stats = latest ?? new Stats(); a.Config = config; a.Now = DateTime.Now; a.Read = delegate { return Diary.Load(where); }; a.Edit = delegate(Action<Diary> c) { bool ok = false; try { Diary.Edit(where, c, out ok); } finally { a.Unsaved = !ok; } }; a.Apply = delegate(Action<Config> c) { ui.Post(delegate { if (quitting) return; config = link.Read(); c(config); Mine(); }, null); }; a.Command = delegate(int c) { ui.Post(delegate { if (!quitting) link.Command = c; }, null); }; return a;
        }
        void Work_(string where, List<Chore> l, bool aloud)
        {
            l = l.FindAll(delegate(Chore c) { return c.News != null || Chore.Take(c.Id); }); if (l.Count == 0) return; Around a = Near(where); string folder = Path.GetDirectoryName(file); ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> held = l.FindAll(delegate(Chore c) { return c.News == null; }).ConvertAll<string>(delegate(Chore c) { return c.Id; }); try
                {
                    Ai.Use(folder); a.Falls = Failures.Load(monitor.FailureFile); a.Games = Arbiter.Games(Path.Combine(folder, "jogos.json"), config.Games); foreach (Chore x in l)
                    {
                        Chore c = x; if (c.News != null) { int tries = 0; bool mine = false; while (!quitting && !(mine = Chore.Take(c.Id)) && tries++ < 600) Thread.Sleep(1000); if (!mine) continue; held.Add(c.Id); } /* what happened while it was still busy with the last time waits for its turn, and is not lost */
                        a.Now = DateTime.Now; Chore.Outcome o = c.Run(a, monitor.InGame || Reach.Busy); /* asked for each one: the one before may have taken minutes, and a game may have been opened since */ a.Edit(delegate(Diary d) { c.Settle(d); if (o.Say != null) d.Told(o.Say, DateTime.Now); if (o.Act != null) d.Told(Lang.T("Hora da tarefa: ") + Talk.Lower(c.Text) + ".", DateTime.Now); }); if (o.Act != null) { Reach.Ask(o.Act); Thread.Sleep(1500); for (int i = 0; i < 300 && Reach.Busy && !quitting; i++) Thread.Sleep(1000); } Chore.Free(c.Id); held.Remove(c.Id);
                        string say = o.Say; if (say != null) ui.Post(delegate { if (quitting) return; Over(say, DateTime.Now); Away_(say, null, "tasks"); if (!monitor.InGame) Tell(Short(say)); if (aloud) Aloud(); else System.Media.SystemSounds.Asterisk.Play(); }, null);
                    }
                }
                catch (Exception) { } /* nothing that goes wrong in a task may close the program */ finally { foreach (string id in held) Chore.Free(id); } ui.Post(delegate { if (!quitting) Ring(); }, null);
            });
        }
        /// Works on a goal, one turn after the other, writing each turn down: closing the program loses at most the turn that was going.
        void Pursue(string where, Goal g, bool aloud)
        {
            if (!Chore.Take("meta " + g.Id)) return; /* a turn that took longer than its time, or a computer that slept in the middle: the one who has it goes on */ Around a = Near(where); a.Alone = true; string folder = Path.GetDirectoryName(file); Thread t = new Thread(delegate()
            {
                try
                {
                    Ai.Use(folder); a.Falls = Failures.Load(monitor.FailureFile); a.Games = Arbiter.Games(Path.Combine(folder, "jogos.json"), config.Games); bool more = true, mine = true; while (more && mine && !quitting) { a.Now = DateTime.Now; a.Stats = latest ?? new Stats(); more = g.Turn(a); if (more) g.Next = Store.Stamp(DateTime.Now.AddMinutes(25)); a.Edit(delegate(Diary d) { mine = g.Settle(d); if (mine && !g.Going) d.Told(g.Said, DateTime.Now); }); } while (mine && !g.Going && monitor.InGame && !quitting) Thread.Sleep(5000); /* good news waits for the match to end */
                    if (mine && !g.Going) ui.Post(delegate { if (quitting) return; string say = g.State == "met" ? Lang.T("Meta cumprida: ") + Talk.Lower(g.Text) + "." : Lang.T("Parei a meta com ") + g.Met + Lang.T(" de ") + g.Points.Count + Lang.T(" pontos: ") + Talk.Lower(g.Text) + "."; Over(say, DateTime.Now); Away_(g.Said ?? say, null, "tasks"); if (!monitor.InGame) Tell(Short(say)); if (!aloud) System.Media.SystemSounds.Asterisk.Play(); }, null);
                }
                catch (Exception) { } finally { Chore.Free("meta " + g.Id); } ui.Post(delegate { if (!quitting) Ring(); }, null);
            }); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();
        }
        /// A reminder appears over the game even with the overlay off or without warnings, and only while it is being said.
        internal static Config Loud(Config c) { Config x = c.Clone(); x.Hud.Tips = true; if (x.Overlay < 2 || x.Overlay == Hud.Own && !x.Hud.Pieces.Contains("tip")) x.Overlay = 2; return x; }
        /// The video of the game, made by the recorder of Windows. The answer shows where the user is looking: over the game, or by the clock.
        void Film_(int what)
        {
            Stats s = latest; if (s == null || s.Game == null) { Tell(Lang.T("Abra um jogo primeiro. A gravação é do jogo que está rodando.")); return; } string name = s.Name ?? s.Game; if (config.Tape.Own) { booth.Do(what); return; } ThreadPool.QueueUserWorkItem(delegate { string say = Clip.Do(what, name, monitor.InFront, Clip.Folder, 20000); ui.Post(delegate { if (quitting) return; Over(say, DateTime.Now); if (!monitor.InGame) Tell(say); }, null); });
        }
        void Tell(string s) { if (Covered) { Heard_(s, false); return; } /* over the cover it would show what it says */ tray.ShowBalloonTip(4000, "Box Box", s, ToolTipIcon.None); }
        void Open() { Open(null); }
        /// page: where the window should be when it appears, null for wherever it is.
        void Open(string page)
        {
            if (page != null) link.Page = Array.IndexOf(Link.Pages, page) + 1;
            if (window != null && !window.HasExited)
            {
                window.Refresh(); IntPtr h = window.MainWindowHandle; if (h == IntPtr.Zero) return; // still starting
                if (IsIconic(h)) ShowWindow(h, 9);
                SetForegroundWindow(h); return;
            }
            window = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--window") { UseShellExecute = false });
            AllowSetForegroundWindow(window.Id); window.EnableRaisingEvents = true;
            monitor.Opened = true; window.Exited += delegate { ui.Post(delegate { if (!quitting) { link.Watching = false; monitor.Watching = false; monitor.Opened = false; } if (told || quitting) return; told = true; Tell(Lang.T("O Box Box continua cuidando dos jogos e do teclado. Para fechar de vez, use o ícone perto do relógio.")); }, null); };
        }
        List<string> stopped; // what was at work when the person chose Sair the last time, until it is told; null: nothing
        /// Sair, chosen by the person. With the agent at work it is also stopping it: it waits for the button to go on.
        void Leave_() { string folder = Path.GetDirectoryName(file); List<string> doing = Chore.Doing; if (Reach.Busy || doing.Count > 0 || Midst.Any(folder)) Midst.Leave(folder, doing); Quit(); }
        void Quit()
        {
            if (quitting) return; CloakQuit_(); quitting = true; IdleEnd_(); link.Closing = true; sentry.Dispose(); eyes.Dispose(); save.Stop(); Save(); quick.Dispose(); booth.Dispose(); glim.Dispose(); knock.Dispose(); easel.Dispose(); strip.Dispose(); overlay.Dispose(); tray.Visible = false; tray.Dispose(); keys.Dispose(); summon.Dispose(); tuner.Stop(); monitor.Dispose(); Handover after = monitor.After; if (after != null && after.Owes) try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Install.Self, "--after " + System.Diagnostics.Process.GetCurrentProcess().Id + " " + after.Pack()) { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { if (!after.Kept) after.Board(new Firmware()); } /* neither written down nor waited for: the notebook goes back now, and the card stays as it is */ gpu.Dispose(); engine.Dispose(); lamps.Dispose(); mice.Dispose(); ring.Dispose(); bell.Dispose(); mail.Dispose(); Application.ExitThread();
        }
    }

    /// The program's own icon, drawn by the same code as the face: near the clock, on the window and on the shortcuts.
    /// The picture inside the program file itself is fixed, made by tools\icone.ps1.
    static class Icons
    {
        [DllImport("user32")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("shell32")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int what, uint flags, string a, IntPtr b);
        internal static System.Drawing.Bitmap Draw(int n, string shape, string palette, Mood mood = Mood.Calm) { System.Drawing.Bitmap b = new System.Drawing.Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb); using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) { g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; Mark.Paint(g, 0, 0, n, mood, Form.Get(shape), Palette.Get(palette).Dark); } return b; }
        /// For the clock, at the exact size it asks for. The one shown before is given back to Windows.
        public static void Wear(NotifyIcon tray, string shape, string palette, Mood mood) { System.Drawing.Icon old = tray.Icon; using (System.Drawing.Bitmap b = Draw(SystemInformation.SmallIconSize.Width, shape, palette, mood)) tray.Icon = System.Drawing.Icon.FromHandle(b.GetHicon()); if (old != null) { DestroyIcon(old.Handle); old.Dispose(); } }
        /// An icon file with these sizes.
        public static byte[] Pack(string shape, string palette, params int[] sizes)
        {
            List<byte[]> all = new List<byte[]>(); foreach (int n in sizes) using (System.Drawing.Bitmap b = Draw(n, shape, palette)) using (MemoryStream m = new MemoryStream()) { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); all.Add(m.ToArray()); }
            using (MemoryStream m = new MemoryStream()) using (BinaryWriter w = new BinaryWriter(m)) { w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length); int at = 6 + 16 * sizes.Length; for (int i = 0; i < sizes.Length; i++) { w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32); w.Write((uint)all[i].Length); w.Write((uint)at); at += all[i].Length; } foreach (byte[] b in all) w.Write(b); w.Flush(); return m.ToArray(); }
        }
        static string Name() { return "boxbox-" + Assembly.GetExecutingAssembly().GetName().Version.ToString(2) + "-caixas.ico"; } // the last word changes when the drawing does
        /// Explorer remembers the picture of a program by its place on the disk and keeps showing the old one after a change. A picture in a
        /// file with a new name has no memory to fight, so the shortcuts point to it. Only shortcuts to this very program are touched.
        public static void Fresh(string folder, string shape, string palette)
        {
            string exe = Assembly.GetExecutingAssembly().Location, made = Path.Combine(folder, Name()); if (File.Exists(made)) return;
            Thread t = new Thread(delegate()
            {
                try
                {
                    File.WriteAllBytes(made, Pack(shape, palette, 16, 20, 24, 32, 40, 48, 64, 128, 256)); foreach (string link in Links(exe)) { Point(link, null, null, made); SHChangeNotify(0x2000, 5, link, IntPtr.Zero); }
                    foreach (string old in Directory.GetFiles(folder, "boxbox-*.ico")) if (!old.Equals(made, StringComparison.OrdinalIgnoreCase)) File.Delete(old); SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                }
                catch (Exception) { } // the picture is not worth stopping for
            }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static readonly Environment.SpecialFolder Data = Environment.SpecialFolder.ApplicationData;
        /// Every shortcut of this user that opens this program.
        public static List<string> Links(string exe)
        {
            List<string> l = new List<string>(); foreach (string p in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Environment.GetFolderPath(Data), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"), Path.Combine(Environment.GetFolderPath(Data), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\StartMenu") }) if (Directory.Exists(p)) foreach (string link in Directory.GetFiles(p, "*.lnk")) if (string.Equals(Target(link), exe, StringComparison.OrdinalIgnoreCase)) l.Add(link); return l;
        }
        static object Shortcut(string link) { object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link }); }
        static string Target(string link) { object l = Shortcut(link); return l.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, l, null) as string; }
        /// Writes a shortcut. What is null stays as it was.
        public static void Point(string link, string exe, string about, string icon)
        {
            object l = Shortcut(link); Type t = l.GetType(); Action<string, string> set = delegate(string n, string v) { if (v != null) t.InvokeMember(n, BindingFlags.SetProperty, null, l, new object[] { v }); }; set("TargetPath", exe); set("WorkingDirectory", exe == null ? null : Path.GetDirectoryName(exe)); set("Description", about); set("IconLocation", icon == null ? null : icon + ",0"); t.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }
    }

    static class Program
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "GetModuleHandleW")] static extern IntPtr Loaded(string name); [DllImport("kernel32")] static extern IntPtr GetCurrentProcess(); [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr p, int code);
        /// The PDF reader of Windows breaks while it is being taken down on computers with no graphics card (d3d10warp, in the end of the process). When it was used, everything of ours is already closed here, so the process leaves without waiting for it.
        [STAThread] static int Main(string[] args) { int code = Go(args); if (Loaded("Windows.Data.Pdf.dll") != IntPtr.Zero) TerminateProcess(GetCurrentProcess(), code); return code; }
        static int Go(string[] args)
        {
            string mode = args.Length > 0 ? args[0] : ""; if (Array.IndexOf(new string[] { "--test", "--shot", "--probe", "--slides", "--painel", "--prepare", "--gpu" }, mode) >= 0) Lang.Use(Environment.GetEnvironmentVariable("BOXBOX_TESTE_IDIOMA") == "en" ? "en" : "pt"); // the tests are written in Portuguese, and so is what the helper answers
            if (mode == Escort.Mode) { try { return Escort.Run(); } catch (Exception) { return 4; } } if (mode == Custody.Mode) { try { return Custody.Run(); } catch (Exception) { return 4; } } if (mode == Steward.Mode) { try { return Steward.Run(); } catch (Exception) { return 4; } } if (mode == Steward.Alive) { try { return Steward.Live(); } catch (Exception) { return 4; } } // before anything that reads what is the person's
            if (mode == "--test" && args.Length >= 2) return RunTests(args[1], args.Length > 2 ? int.Parse(args[2]) : 0);
            if (mode == "--shot" && args.Length == 4) return RunShot(args[1], args[2], args[3]);
            if (mode == "--probe" && args.Length == 2) return Probe(args[1]);
            if (mode == "--slides" && args.Length == 3) return RunSlides(args[1], args[2]);
            if (mode == "--painel" && args.Length == 2) return Board.Export(Path.GetFullPath(args[1]));
            if (mode == "--prepare") { try { return Setup.Prepare(args.Length > 1 ? args[1] : null); } catch (Exception) { return 4; } }
            if (mode == "--gpu") return GpuHelper.Run(); if (mode == "--steam") return Valve.Run(args); if (mode == "--after") { int was; return Handover.Wait(Path.GetDirectoryName(Install.Self), args.Length > 1 && int.TryParse(args[1], out was) ? was : 0, args.Length > 2 ? args[2] : null); }
            if (mode == "--load" && args.Length == 2) { int wrong; using (GpuLink l = new GpuLink(args[1], false)) return Load.Run("NVIDIA", 262144, l, 0, out wrong); }
            if (mode == "--window") return RunWindow();
            if (mode == "--voice") return RunVoice(args.Length > 1 && args[1] == "once");
            if (mode == "--say") return RunSay();
            if (mode == "--dictate") return RunDictate();
            if (mode == "--restore" && args.Length == 2) return RunRestore(args[1]);
            if (mode == "--agent") return RunAgent(); if (mode == "--capa") return RunCloak();
            if (mode == "--mcp") return RunMcp();
            if (mode == "--motor" && args.Length == 2) return Motor.Run(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), args[1]);
            if (mode == "--startup") { try { return Starts.Permitted(args); } catch (Exception) { return 4; } } // with permission: one program that opens for everybody
            if (mode == "--clean") { try { return Setup.Clean(); } catch (Exception) { return 4; } }
            if (mode == "--renew" && args.Length == 2) return Renew.Run(args[1] == "window"); if (mode == "--uninstall") return RunRemove(args);
            if (mode == "--install" || mode == "" && Install.Loose(Install.Self, null)) return RunInstall(args.Length > 1 ? args[1] : null); if (mode == "--reopen") { Thread.Sleep(1200); /* the choice is written to the disk a moment after it is made */ string at = Path.GetDirectoryName(Install.Self); if (Handover.Game(at)) return 0; Install.Quit(at); /* a slow part of it may still be leaving, and that is no reason to stay closed */ using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Install.Self, args.Length > 1 && args[1] == "quiet" ? "--tray" : "") { UseShellExecute = false, WorkingDirectory = at })) { } return 0; }
            return RunHost(mode);
        }
        // Kept apart so that the host never loads the assemblies only the others need.
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunTests(string report, int part) { return Tests.Run(report, part); }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunShot(string png, string effect, string type) { return Ui.Shot(png, effect, int.Parse(type)); }
        /// A text into a presentation: a folder gets the slides as pictures too.
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunDictate() { return Dictate.Run(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
        /// Closes the program, puts the copy in place and opens it again, whatever happened to the copy.
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunRestore(string from) { string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), bad = Install.Quit(folder) ? Copies.Load(folder, from) : Handover.Game(folder) ? Handover.Busy : Lang.T("O Box Box não fechou. Tente de novo."); using (Host.Launch("")) { } if (bad != null) MessageBox.Show(bad, "Box Box"); return bad == null ? 0 : 4; }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunSlides(string from, string to) { Deck d = Deck.Parse(File.ReadAllText(from)); Directory.CreateDirectory(to); using (FileStream f = File.Create(Path.Combine(to, "slides.pptx"))) d.Save(f); for (int i = 0; i < d.Slides.Count; i++) using (System.Drawing.Bitmap b = d.Picture(i, 960)) b.Save(Path.Combine(to, "slide" + (i + 1) + ".png")); string v = Path.Combine(to, "video.mp4"); if (File.Exists(v)) File.Delete(v); Film.Make(d, v, Film.Voices, null, null); return 0; }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunInstall(string tongue) { string at = Install.Found(), l = tongue == "pt" || tongue == "en" ? tongue : at == null ? "" : Lang.Chosen(at); Welcome.Tongue = tongue == "pt" || tongue == "en" ? tongue : null; Lang.Use(l == "" ? Lang.Windows : l); return Welcome.Run(at, false); }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunRemove(string[] args) { return Install.Remove(args); }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunWindow() { return Ui.Run(); }

        [MethodImpl(MethodImplOptions.NoInlining)] static int RunVoice(bool once) { return Ears.Run(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), once); }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunCloak() { return CloakRun.Run(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunAgent() { return Bar.Run(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunSay()
        {
            string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); try { Ai.Use(folder); Diary d = Diary.Load(Path.Combine(folder, Diary.Name)); Line l = d.Talk.FindLast(delegate(Line x) { return !x.Mine; }); if (l != null && !Speech.Say(l.Text, d.Setup)) System.Media.SystemSounds.Exclamation.Play(); return 0; } catch (IOException) { return 1; } catch (UnauthorizedAccessException) { return 1; }
        }

        /// Writes five real readings to a file, without a window and without changing anything.
        static int Probe(string report)
        {
            Firmware f = new Firmware(); Config c = new Config(); c.GameMode = false; c.Repair(); List<string> lines = new List<string>();
            using (Monitor m = new Monitor(f, new GpuControl(false), null, c, Path.Combine(Path.GetTempPath(), "boxbox-nao-existe.json"))) for (int i = 0; i < 5; i++)
            {
                Stopwatch w = Stopwatch.StartNew(); Stats s = m.Read(); long ms = w.ElapsedMilliseconds;
                lines.Add(ms + " ms; firmware " + f.CpuTemperature + " C; " + s.Json()); Thread.Sleep(1000);
            }
            Stats plain = new Stats(); using (Adapter a = new Adapter()) { for (int i = 0; i < 3; i++) { a.Read(plain); Thread.Sleep(700); } lines.Add("placa pelo Windows: " + a.Name + ", " + plain.GpuTemp.ToString("0.0") + " C, " + plain.GpuUse.ToString("0") + "%, " + plain.VideoUsed.ToString("0.00") + Lang.T(" de ") + plain.VideoTotal.ToString("0.00") + " GB"); } using (Arc_ intel = new Arc_()) { Stats own = new Stats(); bool ok = false; for (int i = 0; i < 3; i++) { ok = intel.Read(own); Thread.Sleep(700); } lines.Add("driver da Intel: " + (ok ? intel.Name + ", " + own.GpuMhz.ToString("0") + " MHz, " + own.GpuTemp.ToString("0") + " C, " + own.GpuWatts.ToString("0.0") + " W, " + own.GpuUse.ToString("0") + "%" : "sem resposta")); } lines.Add("processador: base " + Chip.Base + ", maximo " + Chip.Top + ", nucleos mistos " + Chip.Mixed);
            string temp = Path.Combine(Path.GetTempPath(), "boxbox-diagnostico-" + Guid.NewGuid() + ".json"); Shelf shelf = new Shelf(temp); Stopwatch t = Stopwatch.StartNew(); shelf.Learn(c.Games, c.Refused); lines.Add("jogos: " + t.ElapsedMilliseconds + " ms");
            foreach (KeyValuePair<string, GameInfo> g in Shelf.Read(temp)) lines.Add("  " + g.Key + " | " + g.Value.Name + " | " + g.Value.Source + " | " + g.Value.Minutes / 60 + " h (" + g.Value.BeforeFrom + ")" + (g.Value.External ? " | externo" : "") + " | " + g.Value.Path); File.Delete(temp);
            t.Restart(); Dictionary<string, Installed.Entry> disk = Installed.All(c.Games, c.Refused); lines.Add("instalados: " + t.ElapsedMilliseconds + " ms"); foreach (KeyValuePair<string, Installed.Entry> g in disk) lines.Add("  " + g.Key + " | " + g.Value.Game.Name + " | " + g.Value.Game.Source + " | " + g.Value.Open + " | " + g.Value.Game.Path);
            t.Restart(); List<Failures.Raw> raw = Failures.Read(DateTime.Now.AddDays(-60)); List<Failure> all = Failures.Group(raw, delegate(string p) { return Library.Identify(p, c.Games, c.Refused); }); lines.Add("falhas: " + raw.Count + " registros, " + all.Count + " eventos, " + t.ElapsedMilliseconds + " ms");
            foreach (Failure x in all) lines.Add("  " + x.Time + " | " + x.Kind + " | " + x.Code + " | " + x.Title + " | " + x.Text); File.WriteAllLines(report, lines.ToArray()); return 0;
        }

        /// From the menu of the pinned icon: the copy that is running opens its window there.
        static void Send_(string page) { int i = Array.IndexOf(Link.Pages, page); try { using (Link l = new Link("BoxBox", false)) { if (i >= 0) l.Page = i + 1; l.Command = 7; } } catch (FileNotFoundException) { } }
        [MethodImpl(MethodImplOptions.NoInlining)] static int RunMcp() { return Usher.Run(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
        static int RunHost(string mode)
        {
            EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "BoxBox.Open"), leave = new EventWaitHandle(false, EventResetMode.AutoReset, "BoxBox.Quit");
            bool first; Mutex one = new Mutex(true, "BoxBox.Host", out first);
            if (!first) { if (mode == "--cobrir") { try { using (Link l = new Link("BoxBox", false)) l.Command = Cloak.Order; } catch (FileNotFoundException) { } return 0; } if (mode.StartsWith("--page=")) { Send_(mode.Substring(7)); return 0; } if (mode == "--quit") leave.Set(); else if (mode != "--tray") show.Set(); return 0; }
            if (mode == "--quit") return 0;
            Application.EnableVisualStyles(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            Before.Quit(); Before.Adopt(Path.GetDirectoryName(Install.Self)); Install.Keep(Install.Self); string mine_ = Path.GetDirectoryName(Install.Self); Crypt.All(mine_); Thread late_ = new Thread(delegate() { Crypt.Behind(mine_); }); late_.IsBackground = true; late_.Priority = ThreadPriority.BelowNormal; late_.Start();
            Host host = new Host(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "boxbox.json"), mode != "--tray", show, leave); string at = Path.GetDirectoryName(Install.Self); int to_ = mode.StartsWith("--page=") ? Array.IndexOf(Link.Pages, mode.Substring(7)) : -1; if (to_ >= 0) try { using (Link l = new Link("BoxBox", false)) l.Page = to_ + 1; } catch (FileNotFoundException) { } /* the same place when it was closed: the window reads it when it opens */ ThreadPool.QueueUserWorkItem(delegate { Renew.Clocked(at); });
            Application.Run(); GC.KeepAlive(host); GC.KeepAlive(one); return 0;
        }
    }
}
