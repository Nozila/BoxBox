using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BoxBox
{
    /// How the other parts talk to the agent: a request goes in, what it is doing comes out.
    public sealed class Reach : IDisposable
    {
        const int Size = 32768; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; readonly EventWaitHandle bell; internal static string Channel = "BoxBox.Agent";
        public Reach() { map = MemoryMappedFile.CreateOrOpen(Channel, Size); view = map.CreateViewAccessor(); bell = new EventWaitHandle(false, EventResetMode.AutoReset, Channel + ".Order"); }
        public const int Off = 0, Idle = 1, Running = 2, Asking = 3; public const int Show = 1, Do = 2, Halt = 3, Said = 4;
        public int State { get { return view.ReadByte(0); } set { view.Write(0, (byte)value); } } public int Order { get { int o = view.ReadByte(1); view.Write(1, (byte)0); return o; } } public bool Sure { get { return view.ReadByte(3) != 0; } set { view.Write(3, (byte)(value ? 1 : 0)); } } /* the question takes only yes or no */ public void Tell(bool yes, string text) { Request = (yes ? "+" : "-") + text; Send(Said); } public bool Told { get { return view.ReadByte(2) != 0; } } // Told: the conversation already has the request
        public int Process_ { get { return view.ReadInt32(4); } set { view.Write(4, value); } } public long Target { get { return view.ReadInt64(8); } set { view.Write(8, value); } } public int Game { get { return view.ReadInt32(16); } set { view.Write(16, value); } }
        public string Request { get { return Text(64); } set { Text(64, value); } } public string Say { get { return Text(20000); } set { Text(20000, value); } }
        string Text(int at) { byte[] b = new byte[Math.Max(0, Math.Min(12000, view.ReadInt32(at)))]; view.ReadArray(at + 4, b, 0, b.Length); return Encoding.UTF8.GetString(b); } void Text(int at, string s) { s = s ?? ""; if (s.Length > 4000) s = s.Substring(0, 4000); byte[] b = Encoding.UTF8.GetBytes(s); view.WriteArray(at + 4, b, 0, b.Length); view.Write(at, b.Length); }
        public WaitHandle Bell { get { return bell; } } public void Send(int order) { view.Write(1, (byte)order); bell.Set(); } public void Dispose() { view.Dispose(); map.Dispose(); bell.Dispose(); }

        [DllImport("user32")] static extern bool AllowSetForegroundWindow(int process); static Reach one; static readonly object gate = new object();
        public static Reach One { get { lock (gate) return one ?? (one = new Reach()); } }
        bool Alive { get { int id = Process_; if (id == 0) return false; try { using (Process p = Process.GetProcessById(id)) return !p.HasExited && p.ProcessName == "BoxBox"; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } catch (System.ComponentModel.Win32Exception) { return false; } } }
        public static bool Busy { get { Reach r = One; int s = r.State; return (s == Running || s == Asking) && r.Alive; } }
        /// Starts the agent when it is not there and gives it the order. False when Windows did not let it start.
        internal static bool Call(int order, string request, bool told)
        {
            Reach r = One; if (request != null) r.Request = request; r.view.Write(2, (byte)(told ? 1 : 0)); if (r.Alive) { AllowSetForegroundWindow(r.Process_); r.Send(order); return true; } if (order == Halt) return true; r.State = Off; r.Send(order); try { using (Process p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--agent") { UseShellExecute = false })) AllowSetForegroundWindow(p.Id); return true; } catch (System.ComponentModel.Win32Exception) { return false; }
        }
        public static bool Ask(string request) { return Call(Do, request, true); } public static void Stop() { if (Busy) Call(Halt, null, false); }
        internal static bool Enough(string text) { return Regex.IsMatch(Talk.Plain(text ?? "").Trim().TrimEnd('.', '!'), "^(?:(?:box,? ?box)[ ,]+)?(?:para|pare|parar|chega|cancela|cancele|stop|para (?:tudo|ai|com isso)|pode parar|cancela (?:tudo|isso))$"); }
    }

    /// Notices that the user is using the mouse or the keyboard. It only looks at whether something real moved: which key was
    /// pressed is never read, and what the agent itself sends does not count, because it carries a mark.
    sealed class Takeover : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header); [DllImport("user32")] static extern short GetAsyncKeyState(int k);
        readonly HwndSource window; readonly Action taken; readonly byte[] raw = new byte[256]; bool on; int moved; long mouse = -9999, key = -9999, told; static readonly Stopwatch clock = Stopwatch.StartNew(); Stopwatch since = Stopwatch.StartNew(), first = new Stopwatch();
        public Takeover(Action a) { taken = a; HwndSourceParameters p = new HwndSourceParameters("BoxBox.Takeover"); p.ParentWindow = new IntPtr(-3); p.WindowStyle = 0; window = new HwndSource(p); window.AddHook(Hook); }
        public void Watch(bool v) { if (v) { since.Restart(); moved = 0; first.Reset(); } if (v == on) return; on = v; Device[] d = new Device[2]; for (int i = 0; i < 2; i++) { d[i].Page = 1; d[i].Usage = (ushort)(i == 0 ? 2 : 6); d[i].Flags = v ? 0x100u : 1u; d[i].Target = v ? window.Handle : IntPtr.Zero; } RegisterRawInputDevices(d, 2, (uint)Marshal.SizeOf(typeof(Device))); }
        IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m != 0xFF || !on) return IntPtr.Zero; uint size = (uint)raw.Length; if (GetRawInputData(l, 0x10000003, raw, ref size, 24) == uint.MaxValue || size < 32) return IntPtr.Zero; long now = clock.ElapsedMilliseconds; if (!Ours(raw)) { int kind = BitConverter.ToInt32(raw, 0); if (kind == 1 && (raw[26] & 1) == 0) Interlocked.Exchange(ref key, now); else if (kind == 0) Interlocked.Exchange(ref mouse, now); if (kind == 1 && (raw[26] & 1) == 0 && !(BitConverter.ToUInt16(raw, 24) == 0)) Interlocked.Exchange(ref typed, now); } bool real = Real(raw, ref moved, first, since.ElapsedMilliseconds); Array.Clear(raw, 0, raw.Length); if (real && now - told > 150) { told = now; taken(); } return IntPtr.Zero;
        }
        /// The mark the agent leaves on what it sends. A touchpad can come without a device, so the device alone does not tell who it was.
        internal const int Stamp = 0x0B0B05; internal static bool Ours(byte[] raw) { int kind = BitConverter.ToInt32(raw, 0); return BitConverter.ToInt32(raw, kind == 0 ? 44 : 36) == Stamp; }
        long typed = -9999; public long Typed { get { return Interlocked.Read(ref typed); } } public long Now { get { return clock.ElapsedMilliseconds; } } // when a real key last went down
        /// Nobody is using the mouse or typing: only then does the agent borrow them.
        public bool Calm { get { long now = clock.ElapsedMilliseconds; return Still(now - Interlocked.Read(ref mouse), now - Interlocked.Read(ref key), GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(4) < 0); } }
        internal static bool Still(long mouse, long key, bool held) { return !held && mouse > 450 && key > 900; }
        /// The first half second does not count: the hand is still leaving the key that started it.
        internal static bool Real(byte[] raw, ref int moved, Stopwatch first, long ms)
        {
            if (Ours(raw)) return false; int kind = BitConverter.ToInt32(raw, 0); if (ms < 500) return false; if (kind == 1) return (raw[26] & 1) == 0; if (kind != 0) return false; if ((BitConverter.ToUInt16(raw, 28) & 0x0155) != 0) return true; if (!first.IsRunning || first.ElapsedMilliseconds > 450) { first.Restart(); moved = 0; } moved += Math.Abs(BitConverter.ToInt32(raw, 36)) + Math.Abs(BitConverter.ToInt32(raw, 40)); return moved > 70;
        }
        public void Dispose() { Watch(false); window.Dispose(); }
    }

    /// The agent on the screen: the field that the shortcut opens, the line that tells what it is doing, and the question
    /// before anything that cannot be undone. It lives in a process of its own, only while it is being used.
    sealed partial class Bar
    {
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32")] static extern int SetWindowLong(IntPtr h, int i, int v); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
        readonly string folder; Link link; Reach reach; Config config = new Config(); Skin skin; readonly Window window = new Window(); Window halo; readonly Border card = new Border(); readonly StackPanel body = new StackPanel(); readonly Face face = new Face(); readonly TextBox box = new TextBox(); readonly TextBlock hint = new TextBlock(), line = new TextBlock(), small = new TextBlock(); readonly StackPanel buttons = new StackPanel(), under = new StackPanel(); Button yes, no, stop; readonly DockPanel head = new DockPanel();
        readonly DispatcherTimer hide = new DispatcherTimer(), pace = new DispatcherTimer(), rest = new DispatcherTimer(), calm = new DispatcherTimer(); Pointer pointer; Runner runner; Takeover takeover; string last; IntPtr before; TaskWait answer; bool closing; readonly Stopwatch time = new Stopwatch(); string shownStep = "";
        sealed class TaskWait { public readonly ManualResetEvent Done = new ManualResetEvent(false); public string Text; public bool Yes; }

        static Brush B(uint c, double a) { Color x = Face.Of(c); x.A = (byte)(255 * a); SolidColorBrush b = new SolidColorBrush(x); b.Freeze(); return b; }
        Bar(string folder, Config c) { this.folder = folder; config = c; Build(); }
        void Build()
        {
            skin = Palette.Get(config.Palette).Dark; window.WindowStyle = WindowStyle.None; window.AllowsTransparency = true; window.Background = Brushes.Transparent; window.ShowInTaskbar = false; window.Topmost = true; window.ResizeMode = ResizeMode.NoResize; window.SizeToContent = SizeToContent.WidthAndHeight; window.Title = "Box Box"; window.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); window.FontSize = 14; window.UseLayoutRounding = true; TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
            card.CornerRadius = new CornerRadius(22); card.Background = B(skin.Card, .985); card.BorderBrush = B(0xFFFFFF, .13); card.BorderThickness = new Thickness(1); card.Margin = new Thickness(30, 18, 30, 42); card.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 34, ShadowDepth = 10, Direction = 270, Opacity = .5 }; card.Child = body; window.Content = card;
            face.Dress(Form.Get(config.Shape), skin); DockPanel.SetDock(face, Dock.Left); head.Children.Add(face); small.Foreground = B(0xABACB6, 1); small.FontSize = 12.5; small.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(small, Dock.Right); head.Children.Add(small); buttons.Orientation = Orientation.Horizontal; buttons.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(buttons, Dock.Right); yes = Push(Lang.T("Fazer"), true, delegate { Reply(true); }); no = Push(Lang.T("Não"), false, delegate { Reply(false); }); stop = Push(Lang.T("Parar"), false, delegate { Halt(Lang.T("Parei. Nada mais vai ser feito.")); }); buttons.Children.Add(no); buttons.Children.Add(yes); buttons.Children.Add(stop); calm.Interval = TimeSpan.FromSeconds(4); calm.Tick += delegate { if (card.IsMouseOver) return; calm.Stop(); if (runner != null && answer == null) Handle_(false); }; head.Children.Add(buttons);
            Grid middle = new Grid(); middle.VerticalAlignment = VerticalAlignment.Center; box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0); box.Foreground = B(0xF5F5F7, 1); box.CaretBrush = B(skin.Accent, 1); box.SelectionBrush = B(skin.Accent, .5); box.FontSize = 18; box.MaxLength = 1200; box.TextWrapping = TextWrapping.Wrap; box.MaxHeight = 130; AutomationProperties.SetName(box, Lang.T("O que o Box Box deve fazer")); hint.Text = Lang.T("O que você quer que eu faça?"); hint.Foreground = B(0x8D8F99, 1); hint.FontSize = 18; hint.IsHitTestVisible = false; hint.Margin = new Thickness(3, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; line.Foreground = B(0xF5F5F7, 1); line.FontSize = 15; line.TextWrapping = TextWrapping.Wrap; line.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetLiveSetting(line, AutomationLiveSetting.Assertive); middle.Children.Add(line); middle.Children.Add(hint); middle.Children.Add(box); head.Children.Add(middle); body.Children.Add(head); under.Orientation = Orientation.Horizontal; under.Margin = new Thickness(70, 0, 16, 14); body.Children.Add(under);
            box.TextChanged += delegate { hint.Visibility = box.Text == "" && box.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed; under.Visibility = box.Text == "" && under.Children.Count > 0 && box.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed; };
            box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; string t = box.Text.Trim(); if (t == "") return; if (taped != null) KeepPlay(t, null); else if (naming) Learned(true, t); else if (answer != null) { answer.Text = t; answer.Done.Set(); } else Start(t, false); } else if (e.Key == Key.Up && box.Text == "" && last != null) { e.Handled = true; box.Text = last; box.CaretIndex = last.Length; } };
            window.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; if (Gaming) Quit_(); else if (answer != null || lesson != null || guide != null) Reply(false); else Away(true); } }; window.Deactivated += delegate { if (guide != null && !closing && box.Visibility == Visibility.Visible) Leading(); else if (runner == null && answer == null && lesson == null && guide == null && !Gaming && !closing && box.Visibility == Visibility.Visible) Away(false); }; window.SizeChanged += delegate { Place(); }; hide.Tick += delegate { hide.Stop(); Away(false); }; pace.Interval = TimeSpan.FromMilliseconds(100); pace.Tick += delegate { small.Text = time.Elapsed.TotalSeconds.ToString("0.0", Talk.Br) + " s"; }; rest.Tick += delegate { rest.Stop(); if (runner == null && lesson == null && guide == null && vigil == null && !Gaming && !window.IsVisible) Application.Current.Shutdown(); };
        }
        Button Push(string text, bool main, Action click)
        {
            Button b = new Button(); b.Content = text; b.Margin = new Thickness(8, 0, 0, 0); b.Cursor = Cursors.Hand; b.FontWeight = FontWeights.SemiBold; b.FontSize = 13.5; FrameworkElementFactory f = new FrameworkElementFactory(typeof(Border)); f.SetValue(Border.CornerRadiusProperty, new CornerRadius(16)); f.SetValue(Border.PaddingProperty, new Thickness(16, 7, 16, 8)); f.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty)); b.Background = main ? B(skin.Accent, 1) : B(0xFFFFFF, .1); f.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); ControlTemplate t = new ControlTemplate(typeof(Button)); t.VisualTree = f; b.Template = t; b.Foreground = main ? B(0x141518, 1) : B(0xF5F5F7, 1); b.Click += delegate { click(); }; return b;
        }

        // ---- the faces it has
        /// how: "ask" the field, "run" the line while it works, "sure" a question with two buttons, "word" a question to write, "done" the end.
        void Look(string how, string text, double wide)
        {
            bool field = how == "ask" || how == "word", run = how == "run"; face.Width = face.Height = field ? 38 : 30; face.Margin = new Thickness(field ? 18 : 14, field ? 13 : 10, field ? 14 : 12, field ? 13 : 10); face.Mood = how == "run" ? Mood.Thinking : how == "sure" || how == "word" ? Mood.Startled : how == "done" ? Mood.Happy : Mood.Calm; head.Width = wide; box.Visibility = field ? Visibility.Visible : Visibility.Collapsed; box.Margin = new Thickness(0, how == "word" ? 26 : 0, 14, 0); hint.Text = how == "word" ? Lang.T("Escreva a resposta") : Lang.T("O que você quer que eu faça?"); hint.Margin = new Thickness(3, how == "word" ? 26 : 0, 0, 0); hint.Visibility = field && box.Text == "" ? Visibility.Visible : Visibility.Collapsed; line.Visibility = how == "ask" ? Visibility.Collapsed : Visibility.Visible; line.VerticalAlignment = how == "word" ? VerticalAlignment.Top : VerticalAlignment.Center; line.Margin = new Thickness(how == "word" ? 3 : 0, how == "word" ? 0 : 9, 16, how == "word" ? 30 : 10); line.Text = text ?? ""; buttons.Visibility = how == "sure" ? Visibility.Visible : Visibility.Collapsed; yes.Visibility = no.Visibility = Visibility.Visible; stop.Visibility = Visibility.Collapsed; calm.Stop(); buttons.Margin = new Thickness(0, 0, 14, 0); small.Visibility = run || how == "done" ? Visibility.Visible : Visibility.Collapsed; small.Margin = new Thickness(0, 0, 18, 0); under.Children.Clear(); card.CornerRadius = new CornerRadius(field ? 24 : 25);
            if (how == "ask") foreach (string s in Ideas()) { string say = s; Button b = Push(say, false, delegate { Start(say, false); }); b.FontSize = 12.5; b.FontWeight = FontWeights.Normal; b.Margin = new Thickness(0, 0, 8, 0); under.Children.Add(b); } if (how == "word") foreach (string s in Choices(text)) { string pick = s; Button b = Push(pick, false, delegate { Picked(pick); }); b.FontSize = 13; b.Margin = new Thickness(0, 0, 8, 0); under.Children.Add(b); } under.Visibility = under.Children.Count > 0 && box.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        }
        void Picked(string s) { if (answer != null) { answer.Text = s; answer.Done.Set(); } else { box.Text = s; box.CaretIndex = s.Length; box.Focus(); } }
        /// "Qual Rafa: Rafael Lima ou Rafaela Souza?" brings its own answers: each one becomes a button.
        internal static List<string> Choices(string q)
        {
            List<string> l = new List<string>(); if (q == null) return l; Match m = Regex.Match(q, @":\s*([^:?]+)\?\s*$", RegexOptions.Singleline); if (!m.Success) return l; foreach (string p in Regex.Split(m.Groups[1].Value, @"\s*(?:,\s*(?:ou|or)\s|,|;|\n|\s(?:ou|or)\s)\s*")) { string t = Regex.Replace(p, @"^(?:\d+[.)]|[-•])\s*", "").Trim(' ', '.', '"', '“', '”'); if (t.Length == 0) continue; if (t.Length > 34 || l.Contains(t)) { l.Clear(); return l; } l.Add(t); }
            if (l.Count < 2 || l.Count > 4 || string.Join("", l.ToArray()).Length > 66) l.Clear(); return l;
        }
        /// The three most used routines; before there are any, three that work without a key.
        List<string> Ideas() { List<string> l = new List<string>(); if (folder != null) { List<Routine> r = Routine.Load(Path.Combine(folder, Routine.Name)); r.Sort(delegate(Routine a, Routine b) { return b.Used.CompareTo(a.Used); }); foreach (Routine x in r) if (l.Count < 3 && x.Request.Length < 34) l.Add(x.Request); } foreach (string s in new string[] { Lang.T("abre o YouTube e pesquisa lofi"), Lang.T("abre os downloads"), Lang.T("configurações de som") }) if (l.Count < 3) l.Add(s == "configurações de som" ? Lang.T("abre as configurações de som") : s); return l; }
        void Place()
        {
            if (folder == null) return; System.Drawing.Rectangle a = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea; PresentationSource s = PresentationSource.FromVisual(window); double k = s == null ? 1 : s.CompositionTarget.TransformToDevice.M11; bool field = box.Visibility == Visibility.Visible; window.Left = a.Left / k + (a.Width / k - window.ActualWidth) / 2; window.Top = field ? a.Top / k + a.Height / k * .26 : a.Top / k - 2;
        }
        /// Clicks go through while it works, so that it never stands in the way of what it is doing.
        void Ghost(bool on) { Ghost(on, on); }
        /// The user is there: the way of stopping shows up beside what is being done, and goes away when they leave it alone.
        void Touched() { if (runner == null || answer != null) return; calm.Stop(); calm.Start(); if (stop.Visibility != Visibility.Visible) Handle_(true); }
        void Handle_(bool on)
        {
            yes.Visibility = no.Visibility = Visibility.Collapsed; stop.Visibility = buttons.Visibility = on ? Visibility.Visible : Visibility.Collapsed; Ghost(!on, true); if (on && SystemParameters.ClientAreaAnimation) { DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)); a.FillBehavior = FillBehavior.Stop; stop.BeginAnimation(UIElement.OpacityProperty, a); }
        }
        /// Before the agent borrows the mouse or the keyboard: waits for the user to let go of them. Runs on the thread of the work.
        void Yield_(Runner r)
        {
            Takeover t = takeover; if (t == null || t.Calm) return; r.Rest(true); Stopwatch w = Stopwatch.StartNew(); bool said = false; try { while (!t.Calm) { if (r.Stopped) throw new OperationCanceledException(); if (!said && w.ElapsedMilliseconds > 1500) { said = true; Tell(r, Lang.T("Você está usando o computador. Continuo quando soltar.")); } if (w.Elapsed.TotalMinutes > 10) { halted = Lang.T("Esperei dez minutos pelo mouse e parei. Peça de novo quando puder."); r.Stop(); } Thread.Sleep(30); } } finally { r.Rest(false); } if (said) Tell(r, null);
        }
        void Tell(Runner r, string s) { window.Dispatcher.BeginInvoke(new Action(delegate { if (runner == r && answer == null) line.Text = s ?? shownStep; })); }
        /// Takes the pointer of the agent to where it is going to act, and waits for it to get there.
        void Aim(Runner r, Step s, Spot at, Sight w)
        {
            int x, y; if (!Hands.Point(s, at, w, out x, out y)) return; bool shows = Hands.Shows(x, y, w); string then = s.Verb == "escrever" ? "type" : s.Verb == "passar" || s.Verb == "rolar" ? "rest" : "press"; int ms = 0; window.Dispatcher.Invoke(new Action(delegate { if (runner != r) return; if (!shows) { if (pointer != null) pointer.Hide(); return; } if (pointer == null) pointer = new Pointer(); System.Drawing.Rectangle a = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(x, y)).WorkingArea; ms = pointer.Go(x, y, then, Face.Of(skin.Accent), new Point(a.Left + a.Width / 2, a.Top + 40)); })); if (ms > 0) Thread.Sleep(ms); if (Pointer.Slow > 1) Thread.Sleep(450);
        }
        void Ghost(bool on, bool still) { IntPtr h = new WindowInteropHelper(window).EnsureHandle(); int s = GetWindowLong(h, -20) & ~(0x20 | 0x8000000); SetWindowLong(h, -20, s | 0x80 | (on ? 0x20 : 0) | (still ? 0x8000000 : 0)); }
        void Up(bool focus) { hide.Stop(); rest.Stop(); Ghost(!focus && !buttons.IsVisible && buttons.Visibility != Visibility.Visible); window.ShowActivated = focus; bool was = window.IsVisible; window.Show(); window.UpdateLayout(); Place(); face.Awake = SystemParameters.ClientAreaAnimation; if (focus) { window.Activate(); SetForegroundWindow(new WindowInteropHelper(window).Handle); box.Focus(); Keyboard.Focus(box); } if (!was && SystemParameters.ClientAreaAnimation) { DoubleAnimation d = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110)); d.FillBehavior = FillBehavior.Stop; card.BeginAnimation(UIElement.OpacityProperty, d); if (focus) Glide.Pop(card, .96); } }
        /// back: gives the attention back to the window that had it.
        void Away(bool back) { hide.Stop(); pace.Stop(); face.Awake = false; window.Hide(); if (back && before != IntPtr.Zero) SetForegroundWindow(before); Rest(); }
        void Rest() { rest.Stop(); if (!config.Agent.Ready) { rest.Interval = TimeSpan.FromMinutes(5); rest.Start(); } }
        /// The colors and the shape of now: the bar may have been open since before they changed.
        void Wear() { skin = Palette.Get(config.Palette).Dark; card.Background = B(skin.Card, .985); face.Dress(Form.Get(config.Shape), skin); box.CaretBrush = B(skin.Accent, 1); box.SelectionBrush = B(skin.Accent, .5); if (yes != null) yes.Background = B(skin.Accent, 1); }
        void Open_() { config = link.Read(); Wear(); IntPtr f = GetForegroundWindow(); if (f != new WindowInteropHelper(window).EnsureHandle()) before = f; box.Text = ""; Look("ask", null, 640); Up(true); if (Ai.Ready) ThreadPool.QueueUserWorkItem(delegate { Ai.Warm(); }); }

        // ---- working
        string DiaryFile { get { return Path.Combine(folder, Diary.Name); } }
        /// The answer may have been typed in the conversation itself, and then it is already there.
        void Answered(string q, string a) { string t = Which.Veil(q, Talk.Upper(a)); Note(delegate(Diary d) { DateTime now = DateTime.Now; for (int i = d.Talk.Count - 1; i >= 0 && d.Talk.Count - i < 4; i--) if (d.Talk[i].Mine && Talk.Plain(d.Talk[i].Text) == Talk.Plain(t) && Math.Abs((now - Store.Time(d.Talk[i].Time)).TotalSeconds) < 20) return; d.Heard(true, t, now); }); }
        /// How the task ended, for what is said next to be understood.
        void Settled(string request, string question, string said) { Note(delegate(Diary d) { d.Deed = new Deed { Request = request, Question = question, Said = Spot.Short(said, 300), Time = Store.Stamp(DateTime.Now) }; d.Dirty = true; }); }
        void Write(string mine, string reply) { Note(delegate(Diary d) { if (mine != null) d.Heard(true, Talk.Upper(mine), DateTime.Now); if (reply != null) d.Heard(false, reply, DateTime.Now); }); }
        void Note(Action<Diary> change) { try { bool ok; Diary.Edit(DiaryFile, change, out ok); link.Command = 6; } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        void Start(string text, bool told)
        {
            if (guide != null) { if (Reach.Enough(text)) { Halt(Lang.T("Parei de guiar.")); return; } if (Regex.IsMatch(Talk.Plain(text), "^(?:ja fiz|fiz|feito|pronto|proximo|proxima|continua|e agora|segue)[.!?]*$")) guide.Next(); else guide.Say(text); Leading(); return; } if (runner != null || Gaming) return; last = text; config = link.Read(); Wear(); if (Reach.Enough(text)) { Away(true); return; } try { Reflex.Near = Reflex.About(Diary.Load(DiaryFile), DateTime.Now); } catch (IOException) { } catch (UnauthorizedAccessException) { } string name; if (Lesson.Wanted(text, out name)) { if (!LearnPlay(name)) Learn(name); return; } if (Play(text, told)) return; if (Guide.Wanted(text)) { Lead(text, told); return; } bool direct = Vigil.Wanted(text) != null || Lesson.Knows(text) || Reflex.Plan(text) != null; if (told || direct) { Work(text, told); return; }
            Look("run", Lang.T("Um instante…"), 460); time.Restart(); pace.Start(); Up(false); if (before != IntPtr.Zero) SetForegroundWindow(before); ThreadPool.QueueUserWorkItem(delegate
            {
                Reply r = null; string say = null; Around a = new Around(); try
                {
                    a.Stats = link.Stats ?? new Stats(); a.Config = config; a.Now = DateTime.Now; Dictionary<string, GameInfo> g = Shelf.Read(Path.Combine(folder, "jogos.json")); if (g != null) a.Games = g; a.Falls = Failures.Load(Path.Combine(folder, "falhas.json")); a.Read = delegate { return Diary.Load(DiaryFile); }; a.Edit = delegate(Action<Diary> c) { bool ok; Diary.Edit(DiaryFile, c, out ok); link.Command = 6; }; a.Apply = delegate(Action<Config> c) { Config x = link.Read(); c(x); link.Write(x, true); }; a.Command = delegate(int c) { link.Command = c; }; a.Step = delegate(string s) { window.Dispatcher.BeginInvoke(new Action(delegate { line.Text = s; })); };
                    bool saved; Diary.Edit(DiaryFile, delegate(Diary d) { r = Brain.Answer(text, d, a); d.Heard(true, Talk.Upper(text), a.Now); if (r.Later == null && r.Act == null) d.Heard(false, r.Text, a.Now); }, out saved); if (r.Act == null) { if (r.Change != null) a.Apply(r.Change); if (r.Page != null) { link.Page = Array.IndexOf(Link.Pages, r.Page) + 1; link.Command = 7; } else if (r.Command > 0) link.Command = r.Command; else link.Command = 6; say = r.Text; if (r.Later != null) { say = r.Later(); Write(null, say); } }
                }
                catch (IOException) { say = Lang.T("Outro programa está usando o arquivo da conversa. Tente de novo."); } catch (UnauthorizedAccessException) { say = Lang.T("O Windows não deixou abrir o arquivo da conversa."); } catch (Exception) { say = Lang.T("Não consegui a resposta agora. Tente de novo."); }
                window.Dispatcher.BeginInvoke(new Action(delegate { if (r != null && r.Act != null) Work(r.Act, true); else if (!Reach.Busy) End(say, true); }));
            });
        }
        void Work(string text, bool told)
        {
            string given; text = Deed.Split(text, out given); string until = Vigil.Wanted(text); if (until != null) { Lookout(until, text, told); return; } if (runner != null || guide != null || lesson != null || Gaming || Play(text, told)) return; if (Guide.Wanted(text) && !Lesson.Knows(text)) { Lead(text, told); return; } last = text; config = link.Read(); Wear(); Diary d; try { d = Diary.Load(DiaryFile); } catch (IOException) { d = new Diary(); } catch (UnauthorizedAccessException) { d = new Diary(); } IntPtr target = before; before = IntPtr.Zero; Hands hands = new Hands(config.Agent.Never, delegate { return reach.Game; }, target); Runner r = runner = new Runner(hands, text, Path.Combine(folder, Routine.Name), config.Agent.Never); r.Given = given; if (!told) Write(text, null); int speed = config.Agent.Pace; Pointer.Slow = speed == 1 ? 2.4 : speed == 2 ? .45 : 1; r.Eyes = config.Agent.Eyes; Reflex.Near = Reflex.About(d, DateTime.Now); List<string> talked = new List<string>(); string subject = Topic.Now(d); for (int i = d.Talk.Count - 1; i >= 0 && talked.Count < 8 && (DateTime.Now - Store.Time(d.Talk[i].Time)).TotalMinutes < (subject == Topic.Day ? 10 : 60); i--) if (d.Talk[i].Text != text && (d.Talk[i].Topic ?? Topic.Day) == subject) talked.Insert(0, (d.Talk[i].Mine ? "pessoa: " : "você: ") + Spot.Short(d.Talk[i].Text, 200)); r.Talked = string.Join("\n", talked.ToArray()); r.Smart = d.Setup.Mode != "saver"; Guard.Buys = d.Setup.Buy; bool ring = config.Agent.Halo; reach.State = Reach.Running;
            r.Step_ = delegate(string s, Spot at) { reach.Say = s; window.Dispatcher.BeginInvoke(new Action(delegate { if (runner != r) return; if (shownStep != s) Glide.Swap(line, 0); shownStep = s; line.Text = s; if (ring && at != null) Halo(at); if (pointer != null && s == Lang.T("Pensando")) pointer.Think(); })); }; hands.Yield = delegate { Yield_(r); }; hands.Aside = delegate(bool away) { window.Dispatcher.Invoke(new Action(delegate { Ghost(away || stop.Visibility != Visibility.Visible, true); })); }; if (ring) r.Aim = delegate(Step s, Spot at, Sight w) { Aim(r, s, at, w); }; r.Ask = delegate(string q) { return Wait(r, q, true).Yes; }; r.Question = delegate(string q) { return Wait(r, q, false).Text; };
            Look("run", Lang.T("Começando"), 460); time.Restart(); pace.Start(); Up(false); if (target != IntPtr.Zero) SetForegroundWindow(target); if (takeover == null) takeover = new Takeover(Touched); takeover.Watch(true); Gaze gaze = new Gaze(); r.Still = delegate { return gaze.Still; }; r.Moves = delegate { return gaze.Count; };
            Thread t = new Thread(delegate()
            {
                bool good = false; string say; try { say = r.Run(out good); } catch (Exception e) { say = Lang.T("Algo deu errado e eu parei: ") + e.GetType().Name + "."; } finally { gaze.Dispose(); } if (r.Stopped && halted != null) say = halted; Write(null, say); Settled(text, good || r.Stopped ? null : r.Open, say); window.Dispatcher.BeginInvoke(new Action(delegate { if (runner != r) return; runner = null; takeover.Watch(false); calm.Stop(); if (pointer != null) pointer.Hide(); halted = null; reach.State = Reach.Idle; End(r.Way == "pesquisa" && good ? Lang.T("Pronto. O resultado está na conversa.") : say, good); })); if (good) try { Around a = new Around(); a.Read = delegate { return Diary.Load(DiaryFile); }; a.Edit = delegate(Action<Diary> c) { Note(c); }; Topic.Baptize(a); } catch (AiError) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start();
        }
        // ---- showing the way
        Guide guide; Ink ink; string leadSay = "";
        /// The user clicks and this only points. The mouse is theirs all the time, so here moving it stops nothing.
        void Lead(string text, bool told)
        {
            last = text; config = link.Read(); Wear(); IntPtr target = before; before = IntPtr.Zero; Hands hands = new Hands(config.Agent.Never, delegate { return reach.Game; }, IntPtr.Zero); Guide g = guide = new Guide(hands, text); g.Eyes = config.Agent.Eyes; if (ink == null) ink = new Ink(); Color accent = Face.Of(skin.Accent); reach.State = Reach.Running; reach.Say = leadSay = Lang.T("Olhando a tela…"); Leading(); if (target != IntPtr.Zero) SetForegroundWindow(target);
            g.Show = delegate(string s, List<Sign> marks) { List<Sign> copy = new List<Sign>(marks); window.Dispatcher.BeginInvoke(new Action(delegate { if (guide != g) return; reach.Say = leadSay = s; face.Mood = Mood.Focus; if (box.Visibility != Visibility.Visible) line.Text = s; ink.Draw(s, copy, accent); })); }; g.Thinking = delegate { window.Dispatcher.BeginInvoke(new Action(delegate { if (guide != g) return; face.Mood = Mood.Thinking; ink.Hide(); })); };
            Thread t = new Thread(delegate() { bool good = false; string say; try { say = g.Run(out good); } catch (Exception e) { say = Lang.T("Algo deu errado e eu parei de guiar: ") + e.GetType().Name + "."; } Write(told ? null : text, say); window.Dispatcher.BeginInvoke(new Action(delegate { if (guide != g) return; guide = null; ink.Hide(); no.Content = Lang.T("Não"); reach.State = Reach.Idle; time.Reset(); End(say, good); small.Text = ""; })); }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start();
        }
        void Leading() { yes.Content = Lang.T("Já fiz"); no.Content = Lang.T("Parar"); pace.Stop(); small.Text = ""; Look("sure", leadSay, 560); face.Mood = Mood.Focus; Up(false); }
        // ---- learning
        Lesson lesson; Pupil watcher; string lessonName; bool naming;
        /// Watches until the user says it is over. The bar stays on top and never takes the keyboard.
        void Learn(string name)
        {
            if (runner != null || lesson != null) return; config = link.Read(); Wear(); lessonName = name; naming = false; IntPtr target = before; before = IntPtr.Zero; lesson = new Lesson(); Lesson l = lesson; reach.State = Reach.Running; reach.Say = Lang.T("Estou vendo você fazer."); yes.Content = Lang.T("Terminei"); no.Content = Lang.T("Cancelar"); Look("sure", l.Say, 560); face.Mood = Mood.Listening; Up(false); if (target != IntPtr.Zero) SetForegroundWindow(target);
            l.Changed = delegate { window.Dispatcher.BeginInvoke(new Action(delegate { if (lesson != l || naming) return; line.Text = l.Say; small.Text = l.Count == 0 ? "" : l.Count == 1 ? Lang.T("1 passo") : l.Count + Lang.T(" passos"); })); }; small.Text = ""; watcher = new Pupil(l, new Hands(config.Agent.Never, delegate { return reach.Game; }, IntPtr.Zero));
        }
        /// keep: whether it is to be learned. text: the name, when it was asked for.
        void Learned(bool keep, string text)
        {
            Lesson l = lesson; if (l == null) return; if (watcher != null) { watcher.Dispose(); watcher = null; } List<string> steps = l.Steps; if (!keep) { Forget_(Lang.T("Tudo bem, não guardei nada.")); return; } if (steps.Count == 0) { Forget_(Lang.T("Não vi nenhum passo que eu saiba repetir.")); return; }
            string name = lessonName == "" ? (text ?? "").Trim() : lessonName; if (name == "") { if (naming) { Forget_(Lang.T("Sem um nome, não guardei.")); return; } naming = true; box.Text = ""; Look("word", Lang.T("Vi ") + (steps.Count == 1 ? Lang.T("1 passo") : steps.Count + Lang.T(" passos")) + Lang.T(". Como você vai pedir isso?"), 620); Up(true); return; }
            bool ok = Lesson.Keep(Path.Combine(folder, Routine.Name), name, steps); string say = !ok ? Lang.T("O Windows não me deixou guardar. Tente de novo.") : Lang.T("Aprendi em ") + (steps.Count == 1 ? Lang.T("1 passo") : steps.Count + Lang.T(" passos")) + Lang.T(". Peça “") + name + Lang.T("” e eu faço igual.") + (l.Skipped == null ? "" : Lang.T(" Ficou de fora: ") + l.Skipped + "."); Write(null, say); lesson = null; naming = false; no.Content = Lang.T("Não"); reach.State = Reach.Idle; time.Reset(); End(say, ok); small.Text = "";
        }
        void Forget_(string say) { lesson = null; naming = false; no.Content = Lang.T("Não"); reach.State = Reach.Idle; time.Reset(); End(say, false); small.Text = ""; }
        volatile string halted; void Halt(string why) { if (Quit_()) return; if (guide != null) { guide.Stop(); return; } if (lesson != null) { Learned(false, null); return; } Runner r = runner; if (r == null) return; halted = why; r.Stop(); if (answer != null) Reply(false); }
        /// A question in the middle of the work. It is written in the conversation, and so is the answer. No answer to a yes or no in a minute and a half is a no; one that takes words waits four minutes.
        TaskWait Wait(Runner r, string q, bool sure)
        {
            TaskWait w = new TaskWait(); Write(null, q); reach.Say = q; reach.Sure = sure; reach.State = Reach.Asking; window.Dispatcher.Invoke(new Action(delegate { takeover.Watch(false); pace.Stop(); time.Stop(); answer = w; box.Text = ""; yes.Content = Lang.T("Fazer"); Look(sure ? "sure" : "word", q, sure ? 560 : 620); before = GetForegroundWindow(); Up(!sure); if (sure) System.Media.SystemSounds.Asterisk.Play(); })); bool came = w.Done.WaitOne(sure ? 90000 : 240000); if (came && !r.Stopped && (sure || !string.IsNullOrEmpty(w.Text))) Answered(q, sure ? w.Yes ? Lang.T("Pode fazer.") : Lang.T("Não.") : w.Text);
            window.Dispatcher.Invoke(new Action(delegate { answer = null; if (r.Stopped) return; Look("run", shownStep, 460); time.Start(); pace.Start(); Up(false); if (before != IntPtr.Zero) SetForegroundWindow(before); before = IntPtr.Zero; takeover.Watch(true); })); reach.State = Reach.Running; return w;
        }
        void Reply(bool ok) { if (Pacted(ok)) return; if (guide != null) { if (box.Visibility == Visibility.Visible) Leading(); else if (ok) guide.Next(); else guide.Stop(); return; } if (lesson != null) { Learned(ok, null); return; } TaskWait w = answer; if (w == null) return; w.Yes = ok; if (!ok) w.Text = null; w.Done.Set(); }
        void End(string say, bool good) { time.Stop(); pace.Stop(); reach.Say = say; double t = time.Elapsed.TotalSeconds; Look("done", say, Math.Max(300, Math.Min(620, 130 + say.Length * 7.6))); face.Mood = good ? Mood.Better : Mood.Startled; small.Text = t.ToString("0.0", Talk.Br) + " s"; Up(false); hide.Interval = TimeSpan.FromSeconds(Math.Min(16, 2.6 + say.Length / 16.0)); hide.Start(); }
        /// A ring around what is being used, so that the user can follow.
        void Halo(Spot at)
        {
            if (at.W < 4 || at.H < 4 || at.W > 2400 || at.X < -30000) return; if (halo == null) { halo = new Window(); halo.WindowStyle = WindowStyle.None; halo.AllowsTransparency = true; halo.Background = Brushes.Transparent; halo.ShowInTaskbar = false; halo.ShowActivated = false; halo.Topmost = true; halo.ResizeMode = ResizeMode.NoResize; halo.IsHitTestVisible = false; halo.Title = "Box Box"; Border b = new Border(); b.CornerRadius = new CornerRadius(9); b.BorderThickness = new Thickness(2.5); b.BorderBrush = B(skin.Accent, 1); b.Background = B(skin.Accent, .12); halo.Content = b; IntPtr n = new WindowInteropHelper(halo).EnsureHandle(); SetWindowLong(n, -20, GetWindowLong(n, -20) | 0x20 | 0x80 | 0x8000000); }
            IntPtr h = new WindowInteropHelper(halo).Handle; if (!halo.IsVisible) halo.Show(); SetWindowPos(h, new IntPtr(-1), at.X - 4, at.Y - 4, at.W + 8, at.H + 8, 0x10); DoubleAnimation d = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(520)); d.Completed += delegate { if (halo.Opacity < .02) halo.Hide(); }; halo.BeginAnimation(UIElement.OpacityProperty, d);
        }

        // ---- life
        void Obey() { switch (reach.Order) { case Reach.Show: if (recorder != null) Taped(null); else if (Gaming) Quit_(); else if (guide != null) { if (box.Visibility == Visibility.Visible) Leading(); else { box.Text = ""; Look("word", Lang.T("Pergunte, ou diga o que mudou. O guia continua."), 620); before = GetForegroundWindow(); Up(true); } } else if (lesson != null) { if (!naming) { lesson.Cut(); Learned(true, null); } } else if (runner != null) Halt(Lang.T("Parei. Nada mais vai ser feito.")); else if (window.IsVisible && box.Visibility == Visibility.Visible) Away(true); else Open_(); break; case Reach.Do: { string t = reach.Request; bool told = reach.Told; if (runner != null || lesson != null || Gaming) return; before = told ? IntPtr.Zero : before; Start(t, told); break; } case Reach.Said: { TaskWait w = answer; string t = reach.Request; if (w == null || t == "") break; w.Yes = t[0] == '+' || !reach.Sure; w.Text = t.Substring(1); w.Done.Set(); break; } case Reach.Halt: if (vigil != null && runner == null) { vigil.Stop(); break; } Halt(Lang.T("Parei. Nada mais vai ser feito.")); break; } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static int Run(string folder)
        {
            bool first; using (Mutex one = new Mutex(true, "BoxBox.Agent.One", out first))
            {
                if (!first) return 0; Link l; try { l = new Link("BoxBox", false); } catch (FileNotFoundException) { return 1; } Process host; try { host = Process.GetProcessById(l.Host); } catch (ArgumentException) { return 1; } Ai.Use(folder); Application app = new Application(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown; app.DispatcherUnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e) { try { File.WriteAllText(Path.Combine(folder, "erro-do-agente.txt"), DateTime.Now + "\r\n" + e.Exception); } catch (IOException) { } catch (UnauthorizedAccessException) { } e.Handled = true; app.Shutdown(2); };
                Bar b = new Bar(folder, l.Read()); b.link = l; b.reach = Reach.One; b.reach.Process_ = Process.GetCurrentProcess().Id; b.reach.State = Reach.Idle; host.EnableRaisingEvents = true; host.Exited += delegate { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }; ThreadPool.RegisterWaitForSingleObject(b.reach.Bell, delegate { app.Dispatcher.BeginInvoke(new Action(b.Obey)); }, null, -1, false); ThreadPool.QueueUserWorkItem(delegate { int n = Apps.All.Count; }); b.Rest(); app.Run(); b.closing = true; if (b.vigil != null) b.vigil.Stop(); if (b.recorder != null) b.recorder.Dispose(); if (b.player != null) b.player.Stop(); if (b.guide != null) b.guide.Stop(); if (b.watcher != null) b.watcher.Dispose(); if (b.runner != null) b.runner.Stop(); if (b.takeover != null) b.takeover.Dispose(); if (b.pointer != null) b.pointer.Dispose(); b.reach.State = Reach.Off; b.reach.Process_ = 0; GC.KeepAlive(one); return 0;
            }
        }
        /// The five faces in one picture, for looking at the design.
        internal static int Shot(string png)
        {
            object[][] all = { new object[] { "ask", null, 640.0, "" }, new object[] { "ask", null, 640.0, Lang.T("manda para o Rafa no WhatsApp que chego às 15h") }, new object[] { "run", Lang.T("Escrevendo em Mensagem"), 460.0, "" }, new object[] { "run", Lang.T("Clicando em Exportar"), 460.0, "mexeu" }, new object[] { "sure", Lang.T("Enter aqui pode enviar a mensagem. Envio?"), 560.0, "" }, new object[] { "word", Lang.T("Qual Rafa: Rafael Lima ou Rafaela Souza?"), 620.0, "" }, new object[] { "sure", Lang.T("Anotado: escrever em Pesquisar produtos"), 560.0, "aula" }, new object[] { "sure", Lang.T("Clique em Salvar como"), 560.0, "guia" }, new object[] { "done", Lang.T("Mensagem enviada para Rafael Lima."), 390.0, "" }, new object[] { "done", Lang.T("O último passo de uma compra ou pagamento é seu. Deixei tudo pronto até aqui."), 620.0, "" } };
            DrawingVisual v = new DrawingVisual(); double y = 10; using (DrawingContext c = v.RenderOpen()) { c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(70, 84, 96), Color.FromRgb(196, 200, 190), 60), null, new Rect(0, 0, 760, 930)); foreach (object[] a in all) { Bar b = new Bar(null, new Config()); b.config.Repair(); b.box.Text = (string)a[3]; b.Look((string)a[0], (string)a[1], (double)a[2]); b.small.Text = Lang.T("1,4 s"); if ((string)a[3] == "mexeu") { b.box.Text = ""; b.Handle_(true); } if ((string)a[3] == "aula") { b.yes.Content = Lang.T("Terminei"); b.no.Content = Lang.T("Cancelar"); b.small.Text = Lang.T("3 passos"); b.face.Mood = Mood.Listening; b.box.Text = ""; } if ((string)a[3] == "guia") { b.yes.Content = Lang.T("Já fiz"); b.no.Content = Lang.T("Parar"); b.small.Text = ""; b.face.Mood = Mood.Focus; b.box.Text = ""; } b.window.Content = null; FrameworkElement e = b.card; e.Measure(new Size(900, 400)); e.Arrange(new Rect(e.DesiredSize)); e.UpdateLayout(); RenderTargetBitmap r = new RenderTargetBitmap((int)Math.Ceiling(e.DesiredSize.Width) + 2, (int)Math.Ceiling(e.DesiredSize.Height) + 2, 96, 96, PixelFormats.Pbgra32); r.Render(e); c.DrawImage(r, new Rect((760 - r.Width) / 2, y, r.Width, r.Height)); y += r.Height - 34; } }
            RenderTargetBitmap whole = new RenderTargetBitmap(760, 930, 96, 96, PixelFormats.Pbgra32); whole.Render(v); PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(whole)); using (FileStream f = File.Create(png)) p.Save(f); return 0;
        }
    }
}
