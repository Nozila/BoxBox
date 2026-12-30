using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace BoxBox
{
    sealed partial class Ui
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run"; static readonly string[] Names = { "now", "games", "bench", "memory", "machine", "talk", "tasks", "hud", "day", "alerts", "free", "advice", "controls", "desk", "mind", "loads", "friends", "reels", "net", "cams", "trial", "cloak", "settings" };
        static readonly string[][] Presets =
        {
            new string[] { Lang.T("Pôr do sol"), "#FF2E00", "#FF0080", "#5A00FF" }, new string[] { Lang.T("Oceano"), "#0030FF", "#00C8FF", "#00FFB0" },
            new string[] { Lang.T("Tóxico"), "#30FF00", "#C8FF00", "#00FF70" }, new string[] { "Neon", "#FF00C8", "#00E5FF" }
        };
        static string Folder { get { return System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); } }
        public readonly Window Window; Config config; readonly Link link; int version; Stats last = new Stats(); Book book = new Book(); long bookStamp = -1; bool reading, example;
        readonly SolidColorBrush[] glow = { new SolidColorBrush(), new SolidColorBrush(), new SolidColorBrush() };
        readonly SolidColorBrush[] rim = { new SolidColorBrush(), new SolidColorBrush(), new SolidColorBrush() };
        readonly DispatcherTimer preview = new DispatcherTimer();
        int selected, tick, bookTick, shownFailures = 10; bool loading, dark, unlocking; string page = "now", game, shownNow, shownGames, shownMemory;

        T Get<T>(string name) where T : class { T o = Window.FindName(name) as T; if (o == null) throw new InvalidOperationException(Lang.T("Falta ") + name); return o; }
        ListBox Effects { get { return Get<ListBox>("Effects"); } }
        EffectInfo Info { get { return EffectInfo.Get(config.Effect); } }
        EffectSettings Current { get { return config.For(config.Effect); } }

        public Ui(Link l, bool light, Book sample)
        {
            link = l; version = link.Version; config = link.Read(); if (sample != null) { example = true; Glide.Still = true; book = sample; } dark = sample == null ? Dark : !light; Scene.Wear = Palette.Get(config.Palette);
            // What lies behind is almost a million points, and none of it needs the window: it is made while the window is read, and whoever is slower sets the time. A sample is made in order, because other samples may be listening.
            System.Threading.Tasks.Task behind_ = null; if (sample == null) behind_ = System.Threading.Tasks.Task.Factory.StartNew(delegate { Scene.Load(null, dark); }); else Scene.Load(null, dark);
            using (Stream x = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) Window = (Window)XamlReader.Load(Lang.Xaml(x)); if (behind_ != null) behind_.Wait();
            { Grid veil = Get<Grid>("Veil"), pages = Get<Grid>("Pages"); Brush mask = veil.OpacityMask; under_ = mask as LinearGradientBrush; veil.OpacityMask = null; pages.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate { Brush want = Glass.Still(pages) ? null : mask; if (veil.OpacityMask != want) veil.OpacityMask = want; })); } if (sample != null) diary = SampleDiary(); Theme(); DrawKeys(); Names_(); Wire(); WireTalk(); WireVoice(); WireTabs(); WireRenew(); WireShelf(); if (sample != null) Shelve(SampleOwned(), 0); if (sample != null) { routines = SampleRoutines(); diary.Chores = SampleChores(); diary.Sites.Add(new Site { Name = "casa", Marks = new List<string> { "a" } }); diary.Goals = SampleGoals(); ledger = SampleLedger(); moved_ = SampleMoved(); } Tabs_(); if (link.Stats.Game == null) page = Area.First(config, true); Frame(); Show(); if (sample == null) Read(); Page(page);
            preview.Interval = TimeSpan.FromMilliseconds(66); preview.Tick += delegate { Paint(); }; if (!example) Glide.Away = delegate { return Window.WindowState == WindowState.Minimized || Glide.Covered(new WindowInteropHelper(Window).Handle); };
            // Full rate only while someone is using the window, slow behind other programs, slower behind a game, and only the orders of the rest when minimized.
            Window.Activated += delegate { Pace_(); Awake(true); Attend_(true); Refresh_(); };
            Window.Deactivated += delegate { Pace_(); Awake(false); }; Window.StateChanged += delegate { Pace_(); };
            preview.Start();
        }

        void Pace_()
        {
            bool low = Window.WindowState == WindowState.Minimized; TimeSpan t = TimeSpan.FromMilliseconds(Repose.Window(Window.IsActive, low, Glide.Playing)); if (preview.Interval != t) { preview.Interval = t; tick = 0; } if (beat == null) return; t = TimeSpan.FromMilliseconds(Math.Max(250, t.TotalMilliseconds)); if (beat.Interval != t) beat.Interval = t; if (low == beat.IsEnabled) beat.IsEnabled = !low; // minimized, none of what it does is seen
        }

        // ---- keyboard preview
        void DrawKeys()
        {
            string[] rows =
            {
                "Esc:1 F1:1 F2:1 F3:1 F4:1 F5:1 F6:1 F7:1 F8:1 F9:1 F10:1 F11:1 F12:1 Ins:1 Del:1 Home:1 End:1 PgUp:1 PgDn:1",
                "':1 1:1 2:1 3:1 4:1 5:1 6:1 7:1 8:1 9:1 0:1 -:1 =:1 ←:2 Num:1 /:1 *:1 -:1",
                "Tab:1.5 Q:1 W:1 E:1 R:1 T:1 Y:1 U:1 I:1 O:1 P:1 [:1 ]:1 \\:1.5 7:1 8:1 9:1 +:1",
                "Caps:1.75 A:1 S:1 D:1 F:1 G:1 H:1 J:1 K:1 L:1 ;:1 ':1 Enter:2.25 4:1 5:1 6:1 +:1",
                "Shift:2.25 Z:1 X:1 C:1 V:1 B:1 N:1 M:1 ,:1 .:1 /:1 Shift:1.75 ↑:1 1:1 2:1 3:1 Ent:1",
                "Ctrl:1.25 Fn:1 Win:1 Alt:1.25 :5.5 Alt:1 Ctrl:1 ←:1 ↓:1 →:1 0:2 .:1 Ent:1"
            };
            Canvas canvas = Get<Canvas>("Keys"); const double pitch = 756.0 / 19; const double high = 41;
            for (int r = 0; r < rows.Length; r++)
            {
                double x = 0;
                foreach (string k in rows[r].Split(' '))
                {
                    int cut = k.LastIndexOf(':'); double w = double.Parse(k.Substring(cut + 1), System.Globalization.CultureInfo.InvariantCulture) * pitch;
                    int zone = Math.Min(2, (int)((x + w / 2) / (756.0 / 3)));
                    Border under = new Border(); under.Width = w - 3; under.Height = high - 3; under.CornerRadius = new CornerRadius(6); under.Background = rim[zone];
                    Canvas.SetLeft(under, x); Canvas.SetTop(under, r * high); canvas.Children.Add(under);
                    Border cap = new Border(); cap.Width = w - 7; cap.Height = high - 7; cap.CornerRadius = new CornerRadius(4); cap.Background = new SolidColorBrush(Color.FromRgb(20, 21, 24));
                    TextBlock t = new TextBlock(); t.Text = k.Substring(0, cut); t.FontSize = t.Text.Length > 1 ? 10 : 13; t.Foreground = glow[zone]; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; cap.Child = t;
                    Canvas.SetLeft(cap, x + 2); Canvas.SetTop(cap, r * high + 2); canvas.Children.Add(cap); x += w;
                }
            }
            AutomationProperties.SetName(canvas, Lang.T("Prévia das cores do teclado"));
        }
        /// A page asked from outside: by the icon near the clock, a warning, the voice. An open menu would stay over what was asked for.
        void Bidden_(int ask) { if (ask > 0 && ask <= Link.Pages.Length) { Close_(); string to = Link.Pages[ask - 1]; bool own = to == "assist" || to == "areas"; if (own || to == "settings") Part(own ? to : "general"); Page(own ? "settings" : to); if (to == "talk") { TalkHome(true); TalkPage_(); } } }
        public void Paint()
        {
            if (link.Closing) { Window.Close(); return; }
            if (link.Version != version) { version = link.Version; config = link.Read(); Corrected(); shownGames = null; Show(); } // changed from the tray menu
            Bidden_(link.Page);
            if (Window.WindowState == WindowState.Minimized) return;
            if (tick-- <= 0) { tick = preview.Interval.TotalMilliseconds > 900 ? 0 : preview.Interval.TotalMilliseconds > 100 ? 3 : 14; if (Live(page)) ShowStats(link.Stats); else if (page == "hud" && !dragging) { last = link.Stats; Stage(); } else if (page == "desk") { last = link.Stats; Followers_(); } else if (page == "reels") { last = link.Stats; ReelState(); if (++reelTicks % 5 == 0) ReadReels(); } bool play = (Live(page) || page == "hud" || page == "desk" || page == "reels" ? last : link.Stats).Game != null; if (play != Glide.Playing) { Glide.Playing = play; Live(Window.IsActive); Pace_(); } if (bookTick-- <= 0) { bookTick = 5; Read(); } }
            string error = link.Error; Say("MatchNote", config.Match && Fails_ ? Lang.T("A conversa com os aparelhos com luz falhou. Tento de novo sozinho.") : config.Match && last != null && last.Lamps != null ? last.Lamps : config.Match && !example || Waits_ ? Lang.T("Procurando os aparelhos com luz.") : Lang.T("Teclado, mouse e microfone com luz seguem o mesmo efeito, ao mesmo tempo. Vale para Logitech, a família Redragon, teclados com QMK e o que aceita a Iluminação Dinâmica do Windows.")); bool plain = link.KeyboardType == 0 && error != null; if (plain != plainBoard) { plainBoard = plain; Tabs_(); Page(page); } Notice_((plain ? null : error) ?? Failing); if (plain) foreach (string n in new string[] { "BoardCard", "BatteryHead", "BatteryCard" }) Get<FrameworkElement>(n).Visibility = Visibility.Collapsed; if (page != "desk") return; Rgb[] shown = example && config.On ? Still_(Info, Current) : link.ReadColors(); Glow_(shown[2]);
            for (int z = 0; z < 3; z++) { if (!config.On) { glow[z].Color = Seam; rim[z].Color = Unlit; continue; } glow[z].Color = ToColor(shown[z]); rim[z].Color = ToColor(Rgb.Mix(new Rgb(.043, .047, .055), shown[z], .42)); }
        }
        static Color ToColor(Rgb c) { return Color.FromRgb(c.Byte(0), c.Byte(1), c.Byte(2)); }
        /// The files are read away from the window's own thread, and only when one of them changed.
        void Read()
        {
            if (example || reading) return; long now = Book.Stamp(Folder); if (now == bookStamp) return; bookStamp = now; reading = true; List<string> added = new List<string>(config.Games);
            ThreadPool.QueueUserWorkItem(delegate { Book b = null; string bad = null; try { b = Book.Open(Folder, added); bad = Unread.Among(Folder, Book.Files); } catch (IOException e) { bad = e.Message; } catch (Exception e) { bad = Lang.T("A leitura parou com um erro: ") + e.GetType().Name + "."; } Window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    reading = false; bool news = bad != bookLost || bad == null && !bookSeen; bookLost = bad; if (news) shownAlerts = shownAdvice = shownTests = null; if (bad != null) { bookStamp = -1; bookTick = 30; /* tried again in a while, not at every tick */ if (b == null || bookSeen) { if (news) { shownNow = shownGames = shownMemory = null; ShowBook(); } return; } } else bookSeen = true; b.Report(Wish); book = b; Corrected(); if (checks == null) LookAround(); shownNow = shownGames = shownMemory = null; ShowBook();
                })); });
        }

        // ---- state -> controls
        void Show()
        {
            if (worn != config.Palette + config.Shape) { Scene.Wear = Palette.Get(config.Palette); Scene.Load(picture, dark, words); Theme(); } loading = true; EffectInfo info = Info; EffectSettings s = Current; Rgb c; Effects.SelectedItem = info;
            foreach (KeyValuePair<string, bool> v in new Dictionary<string, bool> { { "Calm", config.Calm }, { "GpuTune", config.GpuTune }, { "GameMode", config.GameMode }, { "StartTs", config.StartTs }, { "Power", config.On }, { "Thermostat", config.Thermostat }, { "Steady", config.Steady }, { "Strip", config.Strip }, { "Match", config.Match } }) Get<CheckBox>(v.Key).IsChecked = v.Value;
            Get<CheckBox>("Calm").IsEnabled = Get<CheckBox>("StartTs").IsEnabled = config.GameMode; Get<Slider>("Offset").Value = config.GpuOffset; ShowOffset(); Pick("Ceiling", config.Ceiling); Pick("FanMode", config.FanMode); Pick("Charge", config.Charge >= 0 ? config.Charge : last.Charge); Get<DockPanel>("CeilingRow").Visibility = If(config.Thermostat);
            Get<TextBlock>("EffectName").Text = info.Name; bool travels = info.Id == "wave" || info.Id == "palette";
            Get<TextBlock>("EffectText").Text = info.Description;
            Get<StackPanel>("SpeedBox").Visibility = info.SpeedLabel == null ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("SpeedLabel").Text = info.SpeedLabel ?? ""; AutomationProperties.SetName(Get<Slider>("Speed"), info.SpeedLabel ?? Lang.T("Velocidade"));
            Get<Slider>("Speed").Value = s.Speed; Get<TextBlock>("SpeedValue").Text = Math.Round(s.Speed) + "%";
            Get<Slider>("Bright").Value = s.Brightness; Get<TextBlock>("BrightValue").Text = Math.Round(s.Brightness) + "%";
            Get<CheckBox>("Reverse").IsChecked = s.Reverse;
            Get<CheckBox>("Reverse").Visibility = link.KeyboardType == 2 && travels ? Visibility.Visible : Visibility.Collapsed;
            Get<StackPanel>("ColorBox").Visibility = info.Colors == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (info.Colors > 0)
            {
                selected = Math.Max(0, Math.Min(selected, s.Colors.Count - 1)); WrapPanel box = Get<WrapPanel>("Swatches"); box.Children.Clear();
                for (int i = 0; i < s.Colors.Count; i++)
                {
                    int index = i; Rgb.TryHex(s.Colors[i], out c); Button b = new Button(); b.Width = b.Height = 38; b.Margin = new Thickness(0, 0, 8, 8); b.Padding = new Thickness(0);
                    b.Template = Swatch; b.Background = new SolidColorBrush(ToColor(c)); b.SetResourceReference(Control.BorderBrushProperty, i == selected ? "Accent" : "Clear");
                    AutomationProperties.SetName(b, Lang.T("Cor ") + (i + 1) + ": " + s.Colors[i] + (i == selected ? Lang.T(", selecionada") : "")); b.Click += delegate { selected = index; Show(); }; box.Children.Add(b);
                }
                if (info.Colors == 8 && s.Colors.Count < 8)
                {
                    Button add = new Button(); add.Content = "+"; add.FontSize = 18; add.Width = add.Height = 38; add.Margin = new Thickness(0, 0, 8, 8); add.Padding = new Thickness(0, 0, 0, 3); AutomationProperties.SetName(add, Lang.T("Adicionar cor"));
                    add.Click += delegate { Current.Colors.Add(Current.Colors[selected]); selected = Current.Colors.Count - 1; Changed(true); }; box.Children.Add(add);
                }
                Get<Button>("Remove").Visibility = info.Colors == 8 ? Visibility.Visible : Visibility.Collapsed; Get<Button>("Remove").IsEnabled = s.Colors.Count > 1;
                Get<WrapPanel>("Palettes").Visibility = info.Colors == 8 ? Visibility.Visible : Visibility.Collapsed;
                double h, sat, v; Rgb.TryHex(s.Colors[selected], out c); c.ToHsv(out h, out sat, out v);
                if (sat > 0) Get<Slider>("Hue").Value = h * 360; Get<Slider>("Sat").Value = sat * 100; Get<TextBox>("Hex").Text = s.Colors[selected]; TintSat();
            }
            Say("About", Lang.T("Código aberto, sem conta e sem anúncio."));
            Pick("TestSeconds", config.TestSeconds); Pick("Idle", config.IdleMinutes); Pick("Fps", config.Fps); Pick("Level", config.Level); loading = false; ShowHud(); ShowParts();
        }
        void TintSat()
        {
            double h = Get<Slider>("Hue").Value / 360;
            Get<Slider>("Sat").Background = new LinearGradientBrush(Colors.White, ToColor(Rgb.Hsv(h, 1, 1)), 0);
        }
        void Pick(string list, int value)
        {
            /* the numbers are read all the time: choosing again what is already chosen would make it blink at each reading */ ListBox box = Get<ListBox>(list); ListBoxItem to = null;
            foreach (ListBoxItem i in box.Items) if ((string)i.Tag == value.ToString()) to = i; if (box.SelectedItem != to) box.SelectedItem = to;
        }
        static readonly ControlTemplate Swatch = (ControlTemplate)XamlReader.Parse(
            "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border CornerRadius='19' BorderThickness='2.5' Padding='3' BorderBrush='{TemplateBinding BorderBrush}'><Border CornerRadius='14' Background='{TemplateBinding Background}'/></Border></ControlTemplate>");

        // ---- controls -> state
        void Changed(bool redraw) { version = link.Write(config, true); if (redraw) Show(); }
        void OnList(string name, Action<int> set)
        {
            ListBox box = Get<ListBox>(name);
            box.SelectionChanged += delegate { ListBoxItem i = box.SelectedItem as ListBoxItem; if (!loading && i != null) { set(int.Parse((string)i.Tag)); Changed(true); } };
        }
        static Visibility If(bool v) { return v ? Visibility.Visible : Visibility.Collapsed; }
        bool numbers; // the page that is open shows readings
        void Reads_() { bool on = Repose.Reads(numbers, Window.WindowState == WindowState.Minimized, false); if (link.Watching != on) link.Watching = on; }
        static bool Live(string p) { return p != "settings" && p != "hud" && p != "free" && p != "loads" && p != "friends" && p != "reels" && p != "advice" && p != "controls" && p != "desk" && p != "net" && p != "cams" && p != "trial" && p != "cloak"; }
        FrameworkElement Named(string p) { return Get<FrameworkElement>(char.ToUpperInvariant(p[0]) + p.Substring(1) + "Page"); }
        static bool Moves { get { return Glide.On; } }
        string noticed;
        /// Where a page stands in the order of the bar: 1 when the user is going right, -1 when going left.
        int Side_(string from, string to) { List<string> l = new List<string>(); foreach (Area.Tab t in Area.Tabs) foreach (string[] p in Area.Open(t, config, !plainBoard)) l.Add(p[0]); l.Add("settings"); return Math.Sign(l.IndexOf(to) - l.IndexOf(from)); }
        void Page(string to)
        {
            to = Known(to); string left = page; bool moved = page != to; page = to; if (moved) Glide.Arriving(); string tab = TabOf(to); stayed[tab] = to; loading = true; loading = false; Marks_(); if (moved) { dayReply = dayAsked = null; shownTalk = null; mindNote = null; mindEdit = null; if (to == "talk") TalkHome(false); }
            foreach (string p in Names) Named(p).Visibility = If(p == to); numbers = Live(to) && to != "day" && to != "tasks" && to != "mind" || to == "hud" || to == "reels"; Reads_(); tick = 0; Show(); ShowStats(link.Stats); ShowBook(); Scenery(moved); Slide(moved); Live(Window.IsActive); told = -1; Tucks_(); Sought_(); if (moved && left == "now") TroubleLeft_(); if (moved) Refresh_(); if (moved && to == "talk" && Window.IsActive) Window.Dispatcher.BeginInvoke(new Action(delegate { Get<TextBox>("Ask").Focus(); }), System.Windows.Threading.DispatcherPriority.Input);
            if (!moved || !Moves) return;
            Glide.Enter(Named(to), Side_(left, to));
        }
        // ---- look: the window follows the Windows theme, light or dark
        static bool Dark { get { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return k == null || !(k.GetValue("AppsUseLightTheme") is int) || (int)k.GetValue("AppsUseLightTheme") == 0; } }
        static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
        internal static bool Night { get { return Dark; } }
        /// The window as it is written, without anything of the program in it. It never shows.
        internal static Window Unshown_() { using (Stream x = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) return (Window)XamlReader.Load(Lang.Xaml(x)); }
        /// The styles of the window without the window, for the installer.
        internal static ResourceDictionary Styles() { Window w = Unshown_(); ResourceDictionary r = w.Resources; w.Resources = new ResourceDictionary(); return r; }
        /// Dark or white words, whichever reads better over that color.
        internal static uint Over(uint c) { Func<int, double> part = delegate(int shift) { double v = (c >> shift & 255) / 255.0; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }; double l = .2126 * part(16) + .7152 * part(8) + .0722 * part(0); return (l + .05) / .058 > 1.05 / (l + .05) ? 0x141518u : 0xFFFFFFu; }
        internal static void Wear(ResourceDictionary r, Skin k, bool dark)
        {
            /* Raised is the chosen part of a gray track; Picked is the chosen button among loose ones, which white would erase from a white card */
            string[] names = { "Text", "SoftText", "Line", "Fill", "Hover", "Chosen", "Raised", "Picked", "Track", "Accent", "OnAccent", "Solid", "OnSolid", "Good", "Cpu", "Gpu", "Hot", "Bad", "Clear", "Body", "Card", "CardEdge", "OnArt" };
            string[] night = { "#F5F5F7", "#ABACB6", "#17FFFFFF", "#0FFFFFFF", "#0DFFFFFF", "#17FFFFFF", "#24FFFFFF", "#24FFFFFF", "#33FFFFFF", null, null, "#F5F5F7", "#141518", null, null, null, null, null, "#00FFFFFF", null, null, "#12FFFFFF", "#DDDEE4" };
            string[] day = { "#17181B", "#5B5C66", "#16000000", "#0D000000", "#0A000000", "#12000000", "#FFFFFFFF", "#30000000", "#26000000", null, null, "#17181B", "#FFFFFF", null, null, null, null, null, "#00FFFFFF", null, null, "#10000000", "#34353B" };
            Dictionary<string, uint> own = new Dictionary<string, uint> { { "Accent", k.Accent }, { "OnAccent", Over(k.Accent) }, { "Good", k.Good }, { "Cpu", k.Cpu }, { "Gpu", k.Gpu }, { "Hot", k.Hot }, { "Bad", k.Bad }, { "Body", k.Body }, { "Card", k.Card } };
            for (int i = 0; i < names.Length; i++) { SolidColorBrush b = new SolidColorBrush(own.ContainsKey(names[i]) ? Face.Of(own[names[i]]) : (Color)ColorConverter.ConvertFromString((dark ? night : day)[i])); b.Freeze(); r[names[i]] = b; }
            r["Edge"] = new LinearGradientBrush(dark ? Color.FromArgb(44, 255, 255, 255) : Color.FromArgb(16, 0, 0, 0), dark ? Color.FromArgb(12, 255, 255, 255) : Color.FromArgb(34, 0, 0, 0), 90); SolidColorBrush menu = new SolidColorBrush(dark ? Mix(Face.Of(k.Card), Colors.White, .07) : Colors.White); menu.Freeze(); r["Menu"] = menu; SolidColorBrush leaf = new SolidColorBrush(dark ? Color.FromArgb(150, 44, 45, 51) : Color.FromArgb(225, 244, 244, 247)); leaf.Freeze(); r["LeafBack"] = leaf; SolidColorBrush own_ = new SolidColorBrush(Mix(Face.Of(k.Card), Face.Of(k.Accent), dark ? .22 : .16)); own_.Freeze(); r["Mine"] = own_;
        }
        void Theme()
        {
            Skin k = Palette.Get(config.Palette).For(dark); Wear(Window.Resources, k, dark); worn = config.Palette + config.Shape; if (!example) Window.Icon = BitmapFrame.Create(new MemoryStream(Icons.Pack(config.Shape, config.Palette, 16, 20, 24, 32, 48)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); foreach (string n in new string[] { "Face", "Badge", "HelloFace" }) Get<Face>(n).Dress(Form.Get(config.Shape), k);
            IntPtr w = new WindowInteropHelper(Window).Handle; if (w != IntPtr.Zero) Corners(w); Get<Trace>("FrameTrace").InvalidateVisual(); Get<Thermal>("HeatScale").InvalidateVisual(); Backdrop();
        }
        string picture, worn; double words;
        /// The art of the game that is the subject: the one open, the one chosen in the list or, with nothing open, the last one played.
        void Scenery(bool fade)
        {
            string app = null; GameInfo g; string key = page == "games" ? game : page == "now" ? last.Key ?? Latest : null; if (key != null && book.Games.TryGetValue(key, out g)) app = g.App; string to = Art.Hero(app); double wide = page == "games" ? .82 : .62; if (to == picture && (to == null || wide == words)) return; picture = to; words = wide; Rectangle back = Get<Rectangle>("Back"), behind = Get<Rectangle>("Behind"); behind.Fill = back.Fill; Scene.Load(to, dark, words); Place(); Backdrop();
            if (!fade || !Moves) return; Glide.Run(back, UIElement.OpacityProperty, 0, 1, 0, Glide.Most, Glide.Soft, null);
        }
        void Backdrop() { if (Scene.Far == null) return; ImageBrush b = new ImageBrush(Scene.Far); b.Viewbox = Scene.Window; b.Stretch = Stretch.Fill; b.Freeze(); Get<Rectangle>("Back").Fill = b; }
        string Latest { get { Session q = book.Sessions.Find(delegate(Session x) { return x.Fps > 0; }); return q == null ? null : q.Id; } }
        void Place()
        {
            double w = Window.ActualWidth, h = Window.ActualHeight; if (w < 1 || h < 1 || Window.WindowState == WindowState.Minimized) return; Scene.Place(new Size(w, h));
        }
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int value, int size);
        [DllImport("user32")] static extern int GetWindowLong(IntPtr w, int i);
        [DllImport("user32")] static extern int SetWindowLong(IntPtr w, int i, int v);
        void Corners(IntPtr w) { int on = dark ? 1 : 0, round = 2; DwmSetWindowAttribute(w, 20, ref on, 4); DwmSetWindowAttribute(w, 33, ref round, 4); }
        readonly Mind mind = new Mind(DateTime.Now); int told = -1; DateTime toldAt; bool speaking;
        /// Each click tells the next thing it noticed; after a while it goes back to what is happening now.
        void Tell()
        {
            List<Thought> l = Mind.Say(last, book.Diagnosis.Clues, book.Insights, book.Sessions, book.Forecast); mind.Nudge(DateTime.Now); Face f = Get<Face>("Face"); f.Poke(); if (++told >= l.Count) { told = -1; ShowStats(last); return; }
            toldAt = DateTime.Now; f.Mood = l[told].Mood; Say("Headline", l[told].Title); Say("Detail", l[told].Text); 
        }
        /// The mark only turns while the window is in use, and the buttons go grey behind other windows, like every window does.
        void Awake(bool on) { Get<StackPanel>("Lights").Tag = on ? null : "away"; Live(on); if (on) mind.Nudge(DateTime.Now); }
        /// Removes the Windows title bar but keeps what people expect of it: dragging, double click, snapping, resizing.
        void Frame()
        {
            System.Windows.Shell.WindowChrome c = new System.Windows.Shell.WindowChrome(); c.CaptionHeight = 52; c.GlassFrameThickness = new Thickness(0, 0, 0, 1); c.ResizeBorderThickness = new Thickness(6); c.UseAeroCaptionButtons = false; System.Windows.Shell.WindowChrome.SetWindowChrome(Window, c);
            foreach (string n in new string[] { "Lights", "Bar", "Shade" }) System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(Get<FrameworkElement>(n), true);
            Button buddy = Get<Button>("Buddy"); buddy.Click += delegate { Tell(); }; WireFaces(); foreach (string n in new string[] { "Face", "Badge", "HelloFace" }) Get<Face>(n).Hears = delegate { return pulse == null ? 0 : pulse.Level; }; Window.PreviewMouseMove += delegate { mind.Nudge(DateTime.Now); }; Window.PreviewKeyDown += delegate { mind.Nudge(DateTime.Now); };
            Get<Button>("CloseButton").Click += delegate { Window.Close(); }; Get<Button>("MinButton").Click += delegate { Window.WindowState = WindowState.Minimized; }; Get<Button>("MaxButton").Click += delegate { Window.WindowState = Window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            DispatcherTimer away = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; away.Tick += delegate { away.Stop(); if (Window.WindowState == WindowState.Minimized) Host.Rest(); }; Window.StateChanged += delegate { Reads_(); if (Window.WindowState == WindowState.Minimized && !example) away.Start(); bool full = Window.WindowState == WindowState.Maximized; Get<Button>("MaxButton").Tag = Geometry.Parse(full ? "M12.6,8.2 L9.8,8.2 L9.8,5.4 M5.4,9.8 L8.2,9.8 L8.2,12.6" : "M9.2,5.6 L12.4,5.6 L12.4,8.8 M8.8,12.4 L5.6,12.4 L5.6,9.2"); Get<Button>("MaxButton").ToolTip = full ? Lang.T("Voltar ao tamanho anterior") : Lang.T("Ampliar"); AutomationProperties.SetName(Get<Button>("MaxButton"), full ? Lang.T("Restaurar") : Lang.T("Ampliar")); Get<Grid>("Root").Margin = new Thickness(Window.WindowState == WindowState.Maximized ? 7 : 0); Place(); }; // Windows places a maximized window slightly past the edges
            Window.SizeChanged += delegate { Place(); }; Window.Loaded += delegate { Place(); Backdrop(); Slide(false); if (example) return; Live(Window.IsActive); Get<Face>("Face").Unfold(); FirstLap(); }; Action moved = Backdrop; Scene.Changed += moved;
            Window.SourceInitialized += delegate { IntPtr w = new WindowInteropHelper(Window).Handle; SetWindowLong(w, -16, GetWindowLong(w, -16) & ~0x80000); Corners(w); };
            Microsoft.Win32.UserPreferenceChangedEventHandler changed = delegate { Window.Dispatcher.BeginInvoke(new Action(delegate { dark = Dark; Scene.Load(picture, dark, words); Theme(); })); };
            if (!example) Microsoft.Win32.SystemEvents.UserPreferenceChanged += changed; Window.Closed += delegate { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= changed; Scene.Changed -= moved; };
        }

        // ---- words
        static readonly System.Globalization.CultureInfo Br = Lang.Culture;
        void Say(string name, string text) { TextBlock t = Get<TextBlock>(name); string was = t.Text, now = Tied(text); if (was == now) return; t.Text = now; if (Telling_(name)) Glide.Said(t, was, now); }
        /// The lines that say how things are. When one of them says another thing it settles; readings and explanations just change.
        static bool Telling_(string n) { return n == "Headline" || n == "Detail" || n != "SettingTitle" && n.EndsWith("Title", StringComparison.Ordinal) || n.EndsWith("State", StringComparison.Ordinal) || n.EndsWith("Reply", StringComparison.Ordinal); }
        /// A number and its unit never end up on different lines.
        static string Tied(string s) { return s == null ? "" : s.Replace(" °C", "\u00A0°\u2060C").Replace(" MHz", "\u00A0MHz").Replace(" GB", "\u00A0GB").Replace(" FPS", "\u00A0FPS"); }
        void Tint(string name, string brush) { Get<TextBlock>(name).SetResourceReference(TextBlock.ForegroundProperty, brush); }
        static string Num(double v, string format) { return v.ToString(format, Br); }
        static string Ghz(double mhz) { return Num(mhz / 1000, "0.0") + " GHz"; }
        /// A match that went past midnight says so: Steam gives the day it ended, and this list the day it began.
        internal static string Began(Session x) { DateTime a = Store.Time(x.When), b = a.AddSeconds(x.Seconds); return a == DateTime.MinValue || a.Date == b.Date ? x.Start : x.Start + Lang.T(" até ") + b.ToString(Lang.F("dd/MM HH:mm"), Lang.Culture); }
        internal static string Long(int seconds) { return seconds < 3600 ? Math.Max(1, seconds / 60) + " min" : seconds / 3600 + " h" + (seconds % 3600 / 60 > 0 && seconds < 36000 ? " " + seconds % 3600 / 60 + " min" : ""); }
        static string Count(int n, string one, string many) { return n.ToString("#,##0", Lang.Culture) + " " + Lang.T(n == 1 ? one : many); }
        TextBlock Small(string text) { TextBlock t = new TextBlock(); t.Style = (Style)Window.Resources["Soft"]; t.Text = Tied(text); return t; }
        Border Rule() { Border b = new Border(); b.Style = (Style)Window.Resources["Rule"]; return b; }
        TextBlock Symbol(string glyph, string color) { TextBlock t = new TextBlock(); t.Style = (Style)Window.Resources["Glyph"]; t.FontSize = 18; t.Text = glyph; t.Width = 34; t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, 1, 0, 0); if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color); return t; }
        /// How sure the program is of what it says.
        FrameworkElement Tag(string text) { Border b = new Border(); b.CornerRadius = new CornerRadius(9); b.Padding = new Thickness(9, 2, 9, 3); b.VerticalAlignment = VerticalAlignment.Top; b.SetResourceReference(Border.BackgroundProperty, "Fill"); TextBlock t = Small(text); b.Child = t; return b; }
        void Row(StackPanel to, string glyph, string color, string title, string text, string right) { Row(to, glyph, color, title, text, right == null ? null : (FrameworkElement)Small(right)); }
        void Row(StackPanel to, string glyph, string color, string title, string text, FrameworkElement r)
        {
            if (to.Children.Count > 0) to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 14, 0, 14); d.Children.Add(Symbol(glyph, color)); if (r != null) { r.Margin = new Thickness(20, 1, 0, 0); DockPanel.SetDock(r, Dock.Right); d.Children.Add(r); }
            StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = title; t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); TextBlock more = Small(""); Fold_(more, text); more.Margin = new Thickness(0, 3, 0, 0); more.LineHeight = 19; more.MaxWidth = 780; more.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(more); d.Children.Add(s); to.Children.Add(d);
        }
        void Say(StackPanel to, Insight i) { Row(to, i.Kind == "good" ? "\uE73E" : i.Kind == "info" ? "\uE946" : "\uE7BA", i.Kind == "bad" ? "Bad" : i.Kind == "warn" ? "Hot" : i.Kind == "good" ? "Good" : "Text", i.Title, i.Text, (FrameworkElement)null); }

        // ---- readings
        void ShowOffset()
        {
            int used = Tuner.Probation(config.GpuOffset, config.GpuClean); Say("OffsetValue", config.GpuOffset == 0 ? Lang.T("Desligado") : "+" + config.GpuOffset + " MHz"); Get<StackPanel>("OffsetBox").IsEnabled = config.GpuTune; Get<Button>("Stock").Visibility = If(config.GpuOffset > 0);
            Say("OffsetNote", config.GpuOffset > 0 && used < config.GpuOffset ? Lang.T("Em prova: por enquanto uso +") + used + Lang.T(" MHz. Sobe depois de ") + (config.GpuClean < 10800 ? 3 : 10) + Lang.T(" horas de jogo sem falha. Até agora: ") + Long(Math.Max(60, config.GpuClean)) + "." : config.GpuBad > 0 ? "+" + config.GpuBad + Lang.T(" MHz já falhou nesta placa, então fico sempre abaixo disso.") : Lang.T("Se a placa falhar, baixo o valor sozinho e nunca volto ao que falhou."));
        }
        string judged; Mood voiced; // judged: the match it already reacted to; voiced: the face it had before the voice needed it
        /// A match that ended in the last quarter of an hour, measured against the earlier ones. The reaction is shown once.
        void Judge()
        {
            Session q = book.Sessions.Find(delegate(Session x) { return x.Fps > 0; }); if (example || q == null || q.When == judged) return; judged = q.When; DateTime end = Store.Time(q.When).AddSeconds(q.Seconds); if ((DateTime.Now - end).TotalMinutes > 15) return; int others; Mood m = Mind.Verdict(book.Sessions, out others); if (m != Mood.Calm) mind.Show(m, 12, DateTime.Now);
        }
        /// While somebody is talking to it, the face shows the conversation and not the machine.
        void VoiceFace()
        {
            if (pulse == null) return; int state = Hearing ? pulse.State : Pulse.Off; Faces_(voiced, state == Pulse.Thinking ? Mood.Thinking : state == Pulse.Speaking ? Mood.Speaking : state == Pulse.Listening && pulse.Open ? Mood.Listening : voiced);
        }
        void ShowStats(Stats s)
        {
            string was = last.Key; last = s; Judge(); if (!example) mind.Weary = Weary_(); Mood feel = mind.Feel(s, book.Failures, example ? new DateTime(2026, 12, 25, 23, 0, 0) : DateTime.Now); voiced = feel; if (pulse == null || !Hearing || pulse.State == Pulse.Off) Faces_(feel, feel); else VoiceFace(); if (was != s.Key && page == "now") Scenery(true); bool playing = s.Game != null;
            Say("StatusTime", s.Tuning ? s.TunePercent + "%" : playing ? Long(s.Played) : ""); Get<TextBlock>("StatusTime").Visibility = If(playing || s.Tuning); Say("StatusTitle", s.Tuning ? Lang.T("Testando a placa") : playing ? s.Name : !config.Has("games") ? "" : CornerWords_); Get<Ellipse>("StatusDot").Visibility = If(playing || s.Tuning || config.Has("games")); Marks_(); Get<Ellipse>("StatusDot").SetResourceReference(Shape.FillProperty, s.Tuning ? "Hot" : playing ? "Good" : "Track");
            if (page == "now") Now(s, playing); else if (page == "alerts") Alerts_(); else if (page == "games") { Get<StackPanel>("CandidateBox").Visibility = If(s.Candidate != null); Say("CandidateText", (s.Candidate ?? "") + Lang.T(" estava em tela cheia.")); Get<Button>("AddGame").Tag = s.Candidate; ShowGames(); } else if (page == "machine") { Machine(s, playing); DriverText(); } else if (page == "talk" || page == "day" || page == "tasks" || page == "mind") { TalkTick(); MindMore_(); } else if (page == "bench") TestState(s); else if (page == "memory") Health(s);
        }
        /// The same list the taskbar shows, so the two can never disagree.
        void InForce(Stats s)
        {
            UniformGrid box = Get<UniformGrid>("InForce"); List<Active> l = Active.List(config, s); while (box.Children.Count < l.Count) { StackPanel p = new StackPanel(); p.Margin = new Thickness(0, 0, 12, 0); TextBlock v = new TextBlock(); v.FontSize = 17; v.FontWeight = FontWeights.SemiBold; v.TextTrimming = TextTrimming.CharacterEllipsis; TextBlock n = Small(""); n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; n.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(v); p.Children.Add(n); box.Children.Add(p); }
            for (int i = 0; i < l.Count; i++) { StackPanel p = (StackPanel)box.Children[i]; TextBlock v = (TextBlock)p.Children[0]; v.Text = l[i].Value; v.SetResourceReference(TextBlock.ForegroundProperty, l[i].Warm ? "Hot" : "Text"); ((TextBlock)p.Children[1]).Text = l[i].Note; }
        }
        /// The part of the diagnosis that is happening now.
        void Health(Stats s)
        {
            XrayBeat_(); if (noNvidia) { Say("MarginBig", s.GpuTemp > 0 ? Num(s.GpuTemp, "0") + " °C" : "–"); Get<Thermal>("HeatScale").Visibility = Get<CheckBox>("Steady").Visibility = Visibility.Collapsed; Say("MarginText", s.GpuTemp > 0 ? Num(s.GpuTemp, "0") + Lang.T(" °C agora. Esta placa não informa o limite dela") : Lang.T("Esta placa não informa a temperatura")); return; } bool known = s.GpuTemp > 0 && s.Margin != Stats.NoMargin; double limit = known ? s.GpuTemp + s.Margin : Usage.Limit, shut = known ? limit - s.ShutAt : Usage.Danger; Get<Thermal>("HeatScale").Set(s.GpuTemp > 0 ? s.GpuTemp : -1, limit, shut); double left = shut - s.GpuTemp; Say("MarginBig", s.GpuTemp > 0 ? Num(Math.Max(0, left), "0") + " °C" : "–"); Tint("MarginBig", s.GpuTemp > 0 ? left <= 2 ? "Bad" : "Text" : "SoftText");
            Say("MarginText", s.GpuTemp <= 0 ? Lang.T("Sem leitura agora") : left <= 0 ? Num(s.GpuTemp, "0") + Lang.T(" °C, dentro da faixa em que a NVIDIA prevê desligar") : Num(s.GpuTemp, "0") + Lang.T(" °C, a ") + Num(left, "0") + Lang.T(" °C da faixa em que a NVIDIA prevê desligar") + (s.Ahead > 0 ? Lang.T(". Em um minuto: cerca de ") + Num(s.Ahead, "0") + " °C" : "")); Tint("MarginText", s.GpuTemp > 0 && left <= 2 ? "Bad" : "SoftText"); Get<CheckBox>("Steady").IsEnabled = s.Ready || config.Steady;
            Say("SteadyText", s.Ready ? Lang.T("Em qualquer jogo a placa fica em até ") + GpuLimits.Steady + Lang.T(" MHz e sem undervolt. Perde um pouco de FPS, e mostra se as quedas param. Desligar volta tudo ao normal.") : Lang.T("Para usar, primeiro toque em Liberar, na página Ao vivo."));
        }
        void Machine(Stats s, bool playing)
        {
            if (Fails_ || Waits_) s = new Stats { Ceiling = s.Ceiling }; GpuMore_(); Hold_(s); CpuSee(); Cores_(s); CurveSee(s); CardSee(s); ProofSee(); if (fanSeen != config.GpuFans + span.Fans + Setup.Curves) { fanSeen = config.GpuFans + span.Fans + Setup.Curves; FanSee(); } Tucks_(); Window.Dispatcher.BeginInvoke(new Action(MachineEven_), DispatcherPriority.Loaded); string[] modes = { Lang.T("Modo Silencioso"), Lang.T("Modo Economia"), Lang.T("Modo Desempenho"), Lang.T("Modo Entretenimento") }; Say("MachineTitle", s.Mode >= 0 ? modes[s.Mode] : Computer); Say("MachineDetail", MuteSay_(s) ?? (s.CpuTemp < 0 && s.GpuTemp <= 0 ? Lang.T("Sem leitura agora.") : s.CpuTemp <= 0 || !config.Thermostat ? "" : s.CpuTemp >= config.Ceiling - .5 ? Lang.T("No teto que você escolheu") : string.Format(Lang.T("{0} °C de folga até o teto"), Num(config.Ceiling - s.CpuTemp, "0")))); HeatSee_(s);
            loading = true; Pick("PowerMode", config.PowerMode >= 0 ? config.PowerMode : s.Mode); Pick("Charge", config.Charge >= 0 ? config.Charge : s.Charge); loading = false; Get<ListBox>("Charge").IsEnabled = s.Charge >= 0;
            Notes_(s); Say("ChargeText", s.Charge >= 0 ? Lang.T("Se ele vive na tomada, parar em 80% poupa a bateria. Volta a carregar 10 pontos abaixo.") : Lang.T("Para usar, toque em Liberar, na página Ao vivo.")); string top = config.Ceiling + " °C";
            Say("ThermoText", !config.Thermostat ? Lang.T("Desligado. O processador só freia sozinho no limite de fábrica dele.") : s.Thermo == "holding" ? Lang.T("Segurando agora em até ") + Ghz(s.ClockLimit) + Lang.T(" para ficar em ") + top + "." : s.Thermo == "ts" ? Lang.T("Descansando, porque o ThrottleStop está aberto fazendo isso. Pode fechar ele.") : s.Thermo == "battery" ? Lang.T("Descansando enquanto ele está na bateria.") : s.Thermo == "refused" ? Lang.T("O Windows não obedeceu ao limite neste computador. Use o ThrottleStop por enquanto.") : s.CpuTemp <= 0 ? Lang.T("Sem a temperatura do processador, este limite espera. Ele começa sozinho quando a leitura voltar.") : Lang.T("De prontidão. Abaixo de ") + top + Lang.T(" o processador fica totalmente livre."));
            Get<TextBlock>("ThermoText").ToolTip = Tamer.Words(book.Tune) == "" ? null : Tamer.Words(book.Tune); string tsNo = example ? null : Custody.Refusal; Get<StackPanel>("TsRow").Visibility = If(File.Exists(ThrottleStop.Prepared) || tsNo != null); Get<CheckBox>("StartTs").IsEnabled = config.GameMode && File.Exists(ThrottleStop.Prepared); Say("TsText", tsNo ?? (s.Thermo == "refused" ? Lang.T("Aqui o Windows não obedeceu ao termostato, então o ThrottleStop faz esse papel.") : config.Thermostat ? Lang.T("O termostato acima já faz esse papel. Só ligue se preferir o ThrottleStop.") : Lang.T("Só faz sentido com o termostato acima desligado."))); Say("GpuTuneText", config.GpuTune && config.GpuOffset == 0 ? Lang.T("Ligado, mas ainda sem efeito: a intensidade abaixo está em Desligado.") : Lang.T("Vale só com um jogo aberto. Reiniciar o computador também volta ao original.")); int bad = Failures.Stock(book.Failures, 7, DateTime.Now); bool measured = config.GpuBefore > 0 && config.GpuAfter > 0, risky = bad > 0 && !s.Tuning, calm = config.Steady && !s.Tuning;
            Button tune = Get<Button>("Tune"); tune.Content = s.Tuning ? Lang.T("Cancelar") : risky ? Lang.T("Testar mesmo assim") : measured ? Lang.T("Testar de novo") : Lang.T("Encontrar o ponto ideal"); tune.Style = (Style)(risky || s.Tuning ? Window.Resources[typeof(Button)] : Window.Resources["Primary"]); tune.IsEnabled = s.Ready && !playing && !calm || s.Tuning; Get<Border>("TuneBar").Visibility = If(s.Tuning); Glide.To(Get<Border>("TuneFill"), FrameworkElement.WidthProperty, Math.Max(6, Get<Border>("TuneBar").ActualWidth * s.TunePercent / 100), 1, Glide.Long); Get<StackPanel>("OffsetArea").Visibility = If(!s.Tuning); Get<StackPanel>("OffsetArea").IsEnabled = s.Ready;
            Say("TuneTitle", s.Tuning ? s.TuneText : calm ? Lang.T("Modo estabilidade ligado") : risky ? Lang.T("A placa caiu ") + Count(bad, "vez", "vezes") + Lang.T(" em 7 dias, sem ajuste nenhum") : measured ? Lang.T("No mesmo clock: ") + Num(config.GpuBefore, "0") + Lang.T(" W antes, ") + Num(config.GpuAfter, "0") + Lang.T(" W agora") : Lang.T("Descubra quanto a sua placa aguenta"));
            Say("TuneText", s.Tuning ? Lang.T("A tela pode travar por alguns segundos. Não abra jogos agora.") : calm ? Lang.T("Enquanto ele estiver ligado, em Diagnóstico, o undervolt fica parado.") : !s.Ready ? Lang.T("Primeiro toque em Liberar, na página Ao vivo.") : playing ? Lang.T("Feche o jogo para fazer o teste.") : risky ? Lang.T("Resolva isso antes: undervolt em placa instável só esconde o problema. O teste começa conferindo a placa no original e para se ela falhar.") : s.Problem ?? (measured ? Lang.T("Medido duas vezes no mesmo clock. Só fica se baixar o consumo de verdade.") : Lang.T("Leva uns 6 minutos, na tomada e sem jogo. Confere a placa no original, procura, confirma o valor e mede se valeu.")));
        }

        // ---- memory
        void ShowBook() { if (page == "now") { Best(); Scenery(false); } else if (page == "alerts") { Compare_(); Alerts_(); } else if (page == "free") Gifts_(); else if (page == "loads") Loads_(); else if (page == "friends") Pals_(); else if (page == "reels") Reels_(); else if (page == "net") Net_(); else if (page == "cams") Cams_(); else if (page == "trial") Trial_(); else if (page == "advice") Advice_(); else if (page == "controls") Controls_(); else if (page == "cloak") Cloak_(); else if (page == "desk") Desk_(); else if (page == "games") ShowGames(); else if (page == "memory") Memory(); else if (page == "bench") ShowTests(); else if (page == "talk" || page == "day" || page == "tasks" || page == "mind") { TalkTick(); MindMore_(); } else if (page == "settings") ShowParts(); }
        void Memory()
        {
            CrashLook_(); if (checks == null) LookAround(); Checks(); if (eaters == null) Weigh(); else Eaters(); if (drives == null) ReadDrivers(); else { Drives(); DriversAlone_(); } if (shownMemory != null) return; shownMemory = "x"; List<Failure> month = book.Failures.FindAll(delegate(Failure f) { return (Today - f.When).TotalDays <= 30; }); int down = month.FindAll(delegate(Failure f) { return f.Kind == "blue" || f.Kind == "black"; }).Count, driver = month.FindAll(delegate(Failure f) { return f.Kind == "driver"; }).Count, disk = month.FindAll(delegate(Failure f) { return f.Kind == "disk"; }).Count, games = month.FindAll(delegate(Failure f) { return f.Kind == "game"; }).Count;
            fallsTitle = (month.Count == 0 && Gap_() != null ? bookLost != null || Fails_ ? Lang.T("Não consegui ler o histórico") : Lang.T("Lendo o histórico") : month.Count == 0 ? Lang.T("Nenhuma queda em 30 dias") : Count(month.Count, "queda", "quedas") + Lang.T(" em 30 dias")); List<string> parts = new List<string>(); if (down > 0) parts.Add(Lang.T("o computador parou ") + Count(down, "vez", "vezes")); if (driver > 0) parts.Add(Lang.T("o driver de vídeo caiu ") + Count(driver, "vez", "vezes")); if (disk > 0) parts.Add(Lang.T("um disco sumiu ") + Count(disk, "vez", "vezes")); if (games > 0) parts.Add(games == 1 ? Lang.T("um jogo fechou sozinho") : Lang.T("jogos fecharam sozinhos ") + games + Lang.T(" vezes"));
            Diagnosis d = book.Diagnosis; fallsText = month.Count == 0 && Gap_() != null ? Lang.T("O calor da placa é lido à parte e aparece ao lado.") : parts.Count == 0 ? Watched_(month) : d.Episodes > 0 && d.Hours >= 1 ? Lang.T("Faltam umas ") + Num(Math.Ceiling(d.Need / 5) * 5, "0") + Lang.T(" horas de jogo sem queda para eu dizer que a placa ficou boa.") : ""; bool untold = month.Count == 0 && Gap_() != null; /* not read is not zero */ Get<Falls>("FallDays").Set(month, Today, month.Count == 0 && !untold ? book.Usage.Days : null); Watch_(month.Count == 0 && !untold); Get<Falls>("FallDays").Visibility = If(!untold); System.Windows.Controls.Primitives.UniformGrid counts = Get<System.Windows.Controls.Primitives.UniformGrid>("FallCounts"); counts.Children.Clear(); counts.Margin = new Thickness(0, 0, untold ? 0 : 26, 0); counts.Children.Add(Tally(untold ? -1 : down, Lang.T("Computador parou"), "Bad")); counts.Children.Add(Tally(untold ? -1 : driver, Lang.T("Driver de vídeo caiu"), "Hot")); counts.Children.Add(Tally(untold ? -1 : disk, Lang.T("Disco sumiu"), "Gpu")); counts.Children.Add(Tally(untold ? -1 : games, Lang.T("Jogo fechou sozinho"), "SoftText")); Panel tallies = (Panel)counts.Parent; for (int i = tallies.Children.Count - 1; i >= 0; i--) if ((tallies.Children[i] as FrameworkElement).Tag as string == "gap") tallies.Children.RemoveAt(i); counts.Visibility = If(!untold && month.Count > 0); if (untold) { FrameworkElement gap = Untold_(Gap_()); if (Fails_ || bookLost != null) { string why = Fails_ ? Lang.T("Outro programa está usando o arquivo ") + "partidas.json." : bookLost; Border said = State_("\uE783", Lang.T("Não sei se houve quedas"), why + Lang.T(" Nada foi apagado, e eu tento de novo sozinho."), Strong_(Lang.T("Tentar de novo"), delegate { bookStamp = -1; Read(); })); said.Background = null; said.BorderThickness = new Thickness(0); said.Padding = new Thickness(0, 4, 0, 8); gap = said; } gap.Tag = "gap"; gap.VerticalAlignment = VerticalAlignment.Center; tallies.Children.Add(gap); } MemoryPart(memoryPart);
            Clues_(d);
            StackPanel periods = Get<StackPanel>("PeriodList"); Glide.Clear(periods); foreach (Period p in d.Periods) Row(periods, "\uE787", "SoftText", p.Title, p.Text, p.From.ToString(Lang.F("d 'de' MMMM"), Lang.Culture)); causes[1].Row.Visibility = If(d.Periods.Count > 0);
            Lessons_(d); Proof_(); Weighing_(); FailureRows(); if (!askedOnce && book.Failures.Exists(delegate(Failure f) { return f.How == "ask"; })) { askedOnce = true; Open_(causes[2], true, false); } Tucks_();
        }
        /// A count with the color it has in the days below.
        FrameworkElement Tally(int n, string what, string color)
        {
            StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Style = (Style)Window.Resources["Number"]; t.FontSize = 40; t.Text = n < 0 ? "–" : n.ToString(); t.LineHeight = 44; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; if (n <= 0) t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); s.Children.Add(t); StackPanel l = new StackPanel(); l.Orientation = Orientation.Horizontal; System.Windows.Shapes.Rectangle r = new System.Windows.Shapes.Rectangle(); r.Width = r.Height = 9; r.RadiusX = r.RadiusY = 2.5; r.Margin = new Thickness(1, 1, 7, 0); r.VerticalAlignment = VerticalAlignment.Center; r.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, color); l.Children.Add(r); l.Children.Add(Small(what)); s.Children.Add(l); return s;
        }
        DateTime Today { get { return example ? new DateTime(2026, 12, 25, 18, 0, 0) : DateTime.Now; } }
        void Mine_(Failure f, bool mine) { if (!example && !Saved_(Failures.Own(System.IO.Path.Combine(Folder, "falhas.json"), f.Time, mine) > 0)) return; f.How = mine ? "mine" : "fault"; if (mine) { book.Failures.Remove(f); book.Pulled++; } book.Think(Today); shownMemory = null; shownAlerts = null; Memory(); }
        string DayOf_(DateTime t) { return t.Date == Today.Date ? Lang.T("Hoje") : t.Date == Today.Date.AddDays(-1) ? Lang.T("Ontem") : t.ToString(Lang.F("d 'de' MMMM"), Lang.Culture); }
        /// "Hoje, 17:30. 13 de dezembro, 21:42. 12 de dezembro, 22:52, 22:47 e 22:42."
        string Days_(List<Failure> l)
        {
            List<string> all = new List<string>(); for (int i = 0; i < l.Count; ) { DateTime day = l[i].When.Date; List<string> hours = new List<string>(); for (; i < l.Count && l[i].When.Date == day; i++) hours.Add(Clock.Hour(l[i].When)); all.Add(DayOf_(day) + ", " + (hours.Count == 1 ? hours[0] : string.Join(", ", hours.GetRange(0, hours.Count - 1).ToArray()) + Lang.T(" e ") + hours[hours.Count - 1]) + "."); } return string.Join(" ", all.ToArray());
        }
        void FailureRows()
        {
            int kind = Get<ListBox>("FailureKind").SelectedIndex; List<Failure> l = book.Failures.FindAll(delegate(Failure f) { return kind <= 0 || (kind == 1 ? f.Kind != "disk" && f.Kind != "game" : kind == 2 ? f.Kind == "disk" : f.Kind == "game" || f.Name != null); }); StackPanel to = Get<StackPanel>("FailureList"); Glide.Clear(to);
            List<List<Failure>> same = Failures.Alike(l); for (int i = 0; i < same.Count && i < shownFailures; i++)
            {
                List<Failure> of = same[i]; Failure f = of[0]; string glyph = f.Kind == "blue" ? "\uE7F4" : f.Kind == "black" ? "\uE7E8" : f.Kind == "disk" ? "\uEDA2" : f.Kind == "game" ? "\uE7FC" : "\uE950";
                Row(to, glyph, f.Kind == "disk" || f.Kind == "game" ? "Hot" : "Bad", f.Title + (f.Kind == "blue" && f.Code != "" ? " (" + f.Code + ")" : ""), f.Text + (f.Before == null ? "" : " " + f.Before) + (string.IsNullOrEmpty(f.Did) ? "" : " " + f.Did), of.Count == 1 ? DayOf_(f.When) + ", " + Clock.Hour(f.When) : Count(of.Count, "vez", "vezes")); bool asks = f.Kind == "disk" && f.How != "fault"; if (of.Count == 1 && !asks) continue; ((FrameworkElement)to.Children[to.Children.Count - 1]).Margin = new Thickness(0, 14, 0, 6); /* the days of the ones that are alike, in one place; the answer is still given one by one */
                if (!asks) { TextBlock days = Small(Days_(of)); days.TextWrapping = TextWrapping.Wrap; days.LineHeight = 19; days.Margin = new Thickness(34, 0, 0, 14); to.Children.Add(days); continue; }
                foreach (Failure x in of)
                {
                    Failure one = x; string when = DayOf_(one.When) + ", " + Clock.Hour(one.When); StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal; p.Margin = new Thickness(34, 0, 0, x == of[of.Count - 1] ? 8 : 0); if (of.Count > 1) { TextBlock d = new TextBlock(); d.Text = when; d.Width = 170; d.Margin = new Thickness(0, 0, 0, 7); d.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(d); }
                    Button mine = Chip(Lang.T("Fui eu que tirei"), delegate { Mine_(one, true); }); AutomationProperties.SetName(mine, Lang.T("Fui eu que tirei") + ": " + when); p.Children.Add(mine); if (one.How == "ask") p.Children.Add(Chip(Lang.T("Não fui eu"), delegate { Mine_(one, false); })); to.Children.Add(p);
                }
            }
            int took = kind == 1 || kind == 3 ? 0 : book.Pulled; if (took > 0) { TextBlock t = Small(took == 1 ? Lang.T("O disco externo foi tirado 1 vez em 30 dias. Não conto como queda.") : Lang.T("O disco externo foi tirado ") + took + Lang.T(" vezes em 30 dias. Não conto como queda.")); t.Margin = new Thickness(0, 12, 0, 12); to.Children.Add(t); }
            if (l.Count > 0) Older_(to); else to.Children.Add(Past_("\uE73E", kind == 2 ? Lang.T("Nenhum disco sumiu") : kind == 3 ? Lang.T("Nenhum jogo fechou sozinho") : kind == 1 ? Lang.T("Este computador não caiu") : Lang.T("Nenhuma queda registrada"), Lang.T("Leio os registros do Windows todo dia. Se algo cair, a causa provável aparece aqui."))); Get<Button>("MoreFailures").Visibility = If(same.Count > shownFailures); causes[2].Row.Visibility = If(book.Failures.Count > 0 || book.Pulled > 0 || Gap_() != null); // nothing ever fell: the top of the page already says it
        }

        // ---- games
        void ShowGames()
        {
            ListBox list = Get<ListBox>("GameList"); if (shownGames != last.Key + "|")
            {
                shownGames = last.Key + "|"; List<string> keys = new List<string>(book.Games.Keys); foreach (string k in config.Profiles.Keys) if (!keys.Contains(k)) keys.Add(k); keys.RemoveAll(delegate(string k) { GameInfo i; return book.Games.TryGetValue(k, out i) && i != null && i.Path != null && config.Refused.Contains(System.IO.Path.GetFileName(i.Path)); });
                if (!searched) Search(); foreach (string k in onDisk.Keys) if (!keys.Contains(k) && !config.Refused.Contains(System.IO.Path.GetFileName(onDisk[k].Game.Path))) keys.Add(k); keys.Sort(delegate(string a, string b) { if (a == last.Key != (b == last.Key)) return a == last.Key ? -1 : 1; int t = string.CompareOrdinal(Of(b).Last ?? "", Of(a).Last ?? ""); if (t != 0) return t; t = Of(b).Minutes.CompareTo(Of(a).Minutes); return t != 0 ? t : string.Compare(Of(a).Name, Of(b).Name, StringComparison.CurrentCultureIgnoreCase); }); loading = true; list.Items.Clear();
                bool none = keys.Count == 0 && (Waits_ || mine_.Count == 0 && Installed.Doubts.Count == 0); if (none) BareShelf_(); else { ShelfReads_(); jackets.Clear(); int olds = OldOnes_(); ListBoxItem old = Get<ListBoxItem>("ShelfOld"); old.Visibility = If(olds > 0); old.Content = Lang.T("Atualizar") + " " + olds; if (olds == 0) shelfOld = false; } Seeking_(); List<string> whole = keys; keys = Shelved(keys); if (wholeShelf) keys.Sort(delegate(string a, string b) { int t = Of(b).Minutes.CompareTo(Of(a).Minutes); return t != 0 ? t : string.Compare(Of(a).Name, Of(b).Name, StringComparison.CurrentCultureIgnoreCase); }); int all = keys.Count; if (all > shelfMost) keys = keys.GetRange(0, shelfMost); ShelfTop(all, keys.Count);
                foreach (string k in keys)
                {
                    GameInfo g = Of(k); ListBoxItem i = new ListBoxItem(); i.Tag = k; i.Padding = new Thickness(7, 7, 7, 8); AutomationProperties.SetName(i, g.Name); i.Content = Volume_(k, g); list.Items.Add(i);
                }
                if (game == null || !keys.Contains(game) && (keys.Count > 0 || !whole.Contains(game))) game = keys.Count > 0 ? keys[0] : null; foreach (ListBoxItem i in list.Items) if ((string)i.Tag == game) list.SelectedItem = i; loading = false; Get<ScrollViewer>("GamesBlank").Visibility = If(none); Get<Border>("GamesSide").Visibility = If(!none); Detail(); Scenery(false);
            }
        }
        /// The two letters that stand for a name. The small words in the middle are not what it is known by: "Mar de Vidro" is MV.
        internal static string Initials_(string name)
        {
            string s = "", all = ""; foreach (string w in name.Split(' ', '-', ':')) { if (w.Length == 0 || !char.IsLetterOrDigit(w[0])) continue; char c = char.ToUpperInvariant(w[0]); all += c; if (Array.IndexOf(small_, w.ToLowerInvariant()) < 0) s += c; } if (s == "") s = all; return s.Length > 2 ? s.Substring(0, 2) : s;
        }
        static readonly string[] small_ = { "de", "da", "do", "das", "dos", "e", "of", "the" };
        /// The picture of a game, or its initials when nothing on this computer has one.
        FrameworkElement Badge(string key, GameInfo g, double size)
        {
            Border b = new Border(); b.Width = b.Height = size; b.CornerRadius = new CornerRadius(size * .235); ImageSource icon = Art.Icon(key, g, example || !book.Games.ContainsKey(key) && !onDisk.ContainsKey(key) ? null : Folder); if (icon != null) { ImageBrush f = new ImageBrush(icon); f.Stretch = Stretch.UniformToFill; RenderOptions.SetBitmapScalingMode(f, BitmapScalingMode.HighQuality); b.Background = f; return b; }
            string s = Initials_(g.Name ?? key); b.SetResourceReference(Border.BackgroundProperty, "Chosen"); TextBlock t = new TextBlock(); t.Text = s; t.FontSize = size * .37; t.FontWeight = FontWeights.SemiBold; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; b.Child = t; return b;
        }
        GameInfo Of(string key) { GameInfo g; if (book.Games.TryGetValue(key, out g) && g != null) return g; Installed.Entry e; if (onDisk.TryGetValue(key, out e)) return e.Game; Owned.Title own; if (mine_.TryGetValue(key, out own)) { g = new GameInfo { Name = own.Name, Source = own.Source, App = own.App, Before = own.Minutes, BeforeFrom = own.Source }; if (own.Last > DateTime.MinValue) g.Last = Store.Stamp(own.Last); return g; } g = new GameInfo(); GameProfile p = config.Game(key); g.Name = p == null ? key : p.Name; return g; }
        string gamePart = "now", memoryPart = "falls";
        /// Which part of a long page is open.
        void GamePart(string p) { gamePart = p; bool was = loading; loading = true; foreach (ListBoxItem i in Get<ListBox>("GamePart").Items) i.IsSelected = (string)i.Tag == p; loading = was; Get<StackPanel>("GameNow").Visibility = If(p == "now"); Get<StackPanel>("GameTune").Visibility = If(p == "tune"); Get<Border>("GameLog").Visibility = If(p == "log"); Get<StackPanel>("GameAbout").Visibility = If(p == "about"); if (p == "about") About_(); }
        void MemoryPart(string p)
        {
            if (p != "pc") p = "falls"; /* a part that is no longer there opens the first one, and not an empty page */ memoryPart = p; bool was = loading; loading = true; foreach (ListBoxItem i in Get<ListBox>("MemoryPart").Items) i.IsSelected = (string)i.Tag == p; loading = was; Get<StackPanel>("MemFalls").Visibility = If(p == "falls"); Get<StackPanel>("MemPc").Visibility = If(p == "pc"); MemoryTop(); DriversAlone_();
        }
        string fallsTitle = "", fallsText = "";
        /// The heading answers the part that is open, not only the failures.
        void MemoryTop()
        {
            if (memoryPart == "falls") { Say("MemoryTitle", fallsTitle); Say("MemoryDetail", fallsText); return; }
            int low = checks == null ? 0 : checks.FindAll(delegate(Check c) { return c.Kind == "warn" || c.Kind == "bad"; }).Count; Say("MemoryTitle", checks == null ? Lang.T("Verificando este computador") : checks.Count == 0 ? Lang.T("Não consegui ler este computador") : low == 0 ? Lang.T("Este computador está em ordem") : Count(low, Lang.T("ponto pede atenção"), Lang.T("pontos pedem atenção"))); Say("MemoryDetail", Lang.T("Tela, memória, placa, discos, bateria e Windows") + (checks == null || checks.Count == 0 ? "." : Lang.T(", lidos agora. Toque numa peça para ver o que se sabe dela.")));
        }
        readonly Dictionary<ListBoxItem, int> clocks = new Dictionary<ListBoxItem, int>();
        /// The choices of clock follow the range of the chip that is here.
        void Clocks() { foreach (object o in Get<ListBox>("MaxClock").Items) { ListBoxItem i = (ListBoxItem)o; int of; if (!clocks.TryGetValue(i, out of)) clocks[i] = of = int.Parse((string)i.Tag); if (of == 0) continue; string now = GpuLimits.At(of).ToString(); if (now == (string)i.Tag) continue; i.Tag = now; i.Content = now; } }
        void Detail()
        {
            HoursBox(false); Get<Grid>("GameHead").Visibility = If(game != null); if (game == null) return; loading = true; GameInfo g = Of(game); GameProfile p = config.Game(game); string focus = p == null ? "auto" : p.Focus; Say("GameName", g.Name); Get<Border>("GameIcon").Child = Front_(game, g); List<Session> of = book.Sessions.FindAll(delegate(Session s) { return s.Id == game; }); DateTime when = Store.Time(g.Last);
            string where = g.Path == null || g.Path.Length < 2 || g.Path[1] != ':' ? "" : (g.External ? Lang.T(" No disco externo ") : Lang.T(" No disco ")).TrimEnd() + "\u00A0" + char.ToUpperInvariant(g.Path[0]) + (Directory.Exists(g.Path.Substring(0, 3)) || example ? "." : Lang.T(", que não está conectado agora.")); Get<Button>("PlayGame").Visibility = If(game != last.Key && Starter(game, g) != null); if (!book.Options.ContainsKey(game) && onDisk.ContainsKey(game)) { GameFile o = GameFile.Read(g.Path, null); if (o != null) book.Options[game] = o; } Say("GameLine", (!book.Games.ContainsKey(game) ? Lang.T("Instalado, ainda sem partidas com o Box Box.") : g.Minutes == 0 ? Lang.T("Menos de um minuto de jogo.") : Long(g.Minutes * 60) + (g.BeforeFrom == "Steam" ? Lang.T(" de jogo, pela Steam.") : g.BeforeFrom == "Você" ? Lang.T(" de jogo, a partir das horas que você informou.") : g.BeforeFrom == "Windows" ? Lang.T(" de jogo, contadas pelo Windows.") : Lang.T(" de jogo, contadas pelo Box Box."))) + (when > DateTime.MinValue ? (Moment_.Date - when.Date).Days < 2 && when.Date <= Moment_.Date ? Lang.T(" Última vez ") + Clock.Day(when, Moment_) + "." : Lang.T(" Última vez em ") + when.ToString(Lang.F("d 'de' MMMM"), Lang.Culture) + "." : "") + where); Owners(); Guarded(game, g); Known_();
            foreach (ListBoxItem i in Get<ListBox>("Focus").Items) i.IsSelected = (string)i.Tag == focus; Learner.Notes n; if (!book.Learned.TryGetValue(game, out n) || n == null) n = new Learner.Notes(); int pairs = n.Pairs == null ? 0 : n.Pairs.Count;
            Say("FocusText", focus == "cpu" ? Lang.T("O calor que sobra vai para o processador. Pode tirar um pouco da placa.") : focus == "original" ? "" : n.Verdict == "yes" ? Lang.T("Aprendi que segurar a placa aqui rende ") + n.Gain.ToString("+0.0%", Br) + Lang.T(" de FPS, então uso sempre.") : n.Verdict != null ? Lang.T("Aprendi que segurar a placa não ajuda aqui, então deixo ela livre.") : Lang.T("Quando a placa sobra, seguro o clock dela para o processador ter mais calor disponível. Vou alternando com e sem, e comparo o FPS. ") + (pairs == 0 ? Lang.T("Ainda não comparei neste jogo.") : Count(pairs, Lang.T("comparação feita"), Lang.T("comparações feitas")) + Lang.T(", preciso de pelo menos ") + Learner.Least + "."));
            int most = p == null ? 0 : p.MaxClock; Clocks(); Pick("MaxClock", most); Say("ClockText", config.Steady ? Lang.T("O modo estabilidade está ligado, então vale ele: até ") + GpuLimits.Steady + " MHz." : most == 0 ? Lang.T("A placa usa todo o clock que conseguir. Um limite esquenta menos, gasta menos e deixa mais calor para o processador.") : Lang.T("A placa fica em até ") + most + Lang.T(" MHz neste jogo. Vale só com ele aberto.")); Get<ListBox>("MaxClock").IsEnabled = last.Ready && !config.Steady;
            Get<TextBlock>("ChipHead").Visibility = Get<Border>("ChipCard").Visibility = If(!noNvidia); Get<Button>("Compare").Visibility = If(focus == "auto" && n.Verdict != null && game == last.Key);
            Stuck_(); Graphics(g, of, p); StackPanel table = Get<StackPanel>("Matches"); table.Children.Clear(); if (of.Count == 0) table.Children.Add(Past_("\uE768", Lang.T("Nenhuma partida gravada"), Lang.T("Jogue pelo menos 2 minutos. FPS, engasgos, calor e quem limitou cada partida ficam nesta lista."))); if (of.Count >= Week.Least) { double[,] hours = Week.Sum(of); string peak = Week.Peak(hours); DockPanel over = new DockPanel(); over.Margin = new Thickness(0, 12, 0, 10); TextBlock many = Small(of.Count + Lang.T(" partidas")); DockPanel.SetDock(many, Dock.Right); over.Children.Add(many); TextBlock title = new TextBlock(); title.Text = Lang.T("Quando você joga"); title.FontWeight = FontWeights.SemiBold; over.Children.Add(title); table.Children.Add(over); Week week = new Week(); week.Set(hours); System.Windows.Automation.AutomationProperties.SetName(week, Lang.T("Quando você joga") + (peak == null ? "" : ": " + peak)); table.Children.Add(week); if (peak != null) { TextBlock say = Small(peak); say.Margin = new Thickness(0, 6, 0, 12); table.Children.Add(say); } } if (of.Count > 0) table.Children.Add(Line(true, Lang.T("Partida"), "FPS", Lang.T("Engasgos por min"), "CPU", Lang.T("Placa"), Lang.T("Limite")));
            for (int k = 0; k < of.Count && k < 12; k++) { Session x = of[k]; table.Children.Add(Rule()); string limit = x.Limit() == "cpu" ? "CPU" : x.Limit() == "gpu" ? Lang.T("Placa") : x.Limit() == "lock" ? Lang.T("Preso em ") + x.LockedAt : Lang.T("Nenhum"); table.Children.Add(Line(false, Began(x) + "\n" + (x.Part != null ? Lang.T(x.Part) + ", " : "") + Long(x.Seconds) + (x.Cut ? Lang.T(", cortada") : ""), x.Fps > 0 ? x.Fps.ToString("0") + (x.Low > 0 ? "\n1%: " + x.Low.ToString("0") : "") : "–", x.Fps > 0 ? Num(x.Stutters, "0.0") : "–", Ghz(x.CpuMhz) + "\n" + x.CpuTemp.ToString("0") + " °C", x.GpuWatts.ToString("0") + " W\n" + x.GpuTemp.ToString("0") + " °C", limit)); } loading = false;
        }
        Grid Line(bool head, params string[] cells)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, head ? 14 : 11, 0, head ? 10 : 11); double[] widths = { 1.8, .7, 1.25, .9, .85, .9 };
            for (int i = 0; i < cells.Length; i++)
            {
                ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(widths[i], GridUnitType.Star); g.ColumnDefinitions.Add(c); string[] lines = cells[i].Split('\n'); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(p, i);
                TextBlock t = new TextBlock(); t.Text = lines[0]; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 0, 8, 0); if (head) { t.FontSize = 13; t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); } p.Children.Add(t); if (lines.Length > 1) p.Children.Add(Small(lines[1])); g.Children.Add(p);
            }
            return g;
        }

        // ---- controls -> state
        string owed_ = "", unlockSaid; DateTime owedAt; bool lastShown;
        /// Why the button to allow shows, "" when it does not. The part with permission renews itself, so this is for the first time, for a part of before that cannot, and for when it is off or did not manage.
        string Owed_(Stats s)
        {
            if (example) return s.Ready ? "" : "first"; if (!s.Ready) return File.Exists(Setup.Helper) ? "last" : "first"; if (s.Game != null) return owed_ == "last" ? "" : owed_; // in the middle of a game nothing new is asked
            if ((DateTime.UtcNow - owedAt).TotalSeconds > 5 || owedAt > DateTime.UtcNow) { owedAt = DateTime.UtcNow; bool lacks = !Setup.Fresh || !Setup.Gentle; owed_ = Steward.Need(Setup.Current, true, Steward.Knows(Setup.New), lacks, Steward.On(Folder), Steward.Stuck(Steward.Read(Setup.New), DateTime.UtcNow), !lastShown && Steward.Asked(Folder)); }
            if (owed_ == "last" && !lastShown && Window.IsActive) { lastShown = true; Steward.Ask(Folder); } return owed_; // asked once: the next time the window opens it is only in the settings
        }
        string OwedText_(string need)
        {
            string off = " " + Lang.T("Dá para desligar em Ajustes."); switch (need) { case "first": return Lang.T("Libera o contador de FPS, a divisão de calor e o undervolt. O Windows pergunta uma vez. Daí em diante essa parte se atualiza sozinha, pela página oficial no GitHub.") + off; case "last": return Lang.T("A parte com permissão daqui ainda não sabe se atualizar. Depois deste toque ela busca as versões novas sozinha, na página oficial no GitHub, e o Windows não pergunta de novo.") + off; case "off": return Lang.T("Você desligou em Ajustes a atualização sozinha desta parte. Por isso o Windows pergunta de novo quando ela muda."); default: return Lang.T("Ela não conseguiu se atualizar sozinha: ") + Steward.Said(Steward.Read(Setup.New).Why) + " " + Lang.T("Um toque resolve, e o Windows pergunta uma vez."); }
        }
        /// One Windows prompt installs the elevated part and, when ThrottleStop is open, a protected copy of it as a fallback.
        void Unlock()
        {
            string ts = ThrottleStop.Running(), problem = null; if (string.IsNullOrEmpty(ts) || File.Exists(ThrottleStop.Prepared)) ts = null; // never replace a copy that is already in use
            string[] planted = Escort.Planted(false); if (planted != null) { Unlocked(Escort.Warn(planted)); return; } System.Diagnostics.Process p; try { System.Diagnostics.ProcessStartInfo i = new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--prepare" + (ts == null ? "" : " \"" + ts + "\"")); i.UseShellExecute = true; i.Verb = "runas"; p = System.Diagnostics.Process.Start(i); }
            catch (System.ComponentModel.Win32Exception) { Unlocked(Lang.T("A permissão não foi dada, então nada mudou.")); return; }
            Unlocked(Lang.T("Preparando…")); Get<Button>("Unlock").IsEnabled = false; ThreadPool.QueueUserWorkItem(delegate { using (p) { bool done = p.WaitForExit(60000); int code = done ? p.ExitCode : -1; problem = code == 0 ? null : code == 5 ? Lang.T("Outro programa está segurando o arquivo antigo, talvez o antivírus. Reinicie o computador e tente de novo. Nada mudou.") : code == 7 ? Lang.T("O arquivo do Box Box mudou enquanto o Windows perguntava, então não instalei nada. Abra o Box Box de novo e tente outra vez.") : code == 9 ? Lang.T("Algo na sua conta do Windows ou na pasta do Box Box tentaria entrar junto com a permissão, então não instalei nada.") : Lang.T("Não deu certo") + (done ? Lang.T(" (código ") + code + ")" : "") + Lang.T(". Nada mudou nos seus programas. Tente de novo."); } Window.Dispatcher.BeginInvoke(new Action(delegate { Get<Button>("Unlock").IsEnabled = true; Unlocked(problem); })); });
        }
        void Unlocked(string say)
        {
            unlocking = say != null; unlockSaid = say; owedAt = DateTime.MinValue; if (page == "settings") RenewFill(); if (say != null) { Say("UnlockText", say); Say("TestUnlockText", say); } tick = 90;
        }
        void OnCheck(string name, Action<bool> set) { CheckBox c = Get<CheckBox>(name); c.Click += delegate { set(c.IsChecked == true); Changed(true); }; }
        void Wire()
        {
            WirePages(); Effects.ItemsSource = EffectInfo.All;
            Effects.SelectionChanged += delegate { EffectInfo e = Effects.SelectedItem as EffectInfo; if (loading || e == null) return; config.Effect = e.Id; config.On = true; selected = 0; Changed(true); if (page == "desk") DeskFill(); };
            foreach (string walk in new string[] { "PowerMode", "FanMode", "PlanMode" }) Walk_(Get<ListBox>(walk)); OnCheck("GameMode", delegate(bool v) { config.GameMode = v; }); OnCheck("StartTs", delegate(bool v) { config.StartTs = v; }); OnCheck("Calm", delegate(bool v) { config.Calm = v; }); OnCheck("GpuTune", delegate(bool v) { config.GpuTune = v; }); OnCheck("Steady", delegate(bool v) { config.Steady = v; }); OnCheck("Strip", delegate(bool v) { config.Strip = v; }); OnCheck("Match", delegate(bool v) { config.Match = v; }); OnList("FanMode", delegate(int v) { config.FanMode = v; }); OnList("Charge", delegate(int v) { config.Charge = v; }); OnCheck("Thermostat", delegate(bool v) { config.Thermostat = v; }); OnList("PowerMode", delegate(int v) { config.PowerMode = v; }); OnList("Ceiling", delegate(int v) { config.Ceiling = v; });
            Slider offset = Get<Slider>("Offset"); offset.ValueChanged += delegate { if (loading) return; config.GpuOffset = (int)offset.Value; config.GpuClean = 0; config.GpuBefore = config.GpuAfter = 0; ShowOffset(); Changed(false); };
            Get<Button>("Stock").Click += delegate { config.GpuOffset = 0; config.GpuBefore = config.GpuAfter = 0; Changed(true); }; Get<Button>("Tune").Click += delegate { link.Command = last.Tuning ? 2 : Failures.Stock(book.Failures, 7, DateTime.Now) > 0 ? 3 : 1; tick = 2; }; Get<Button>("Unlock").Click += delegate { Unlock(); };
            Get<Button>("AddGame").Click += delegate { string g = Get<Button>("AddGame").Tag as string; if (g != null && !config.Games.Contains(g)) { config.Games.Add(g); config.Refused.Remove(g); Changed(false); Get<StackPanel>("CandidateBox").Visibility = Visibility.Collapsed; tick = 60; } };
            ListBox games = Get<ListBox>("GameList"), focus = Get<ListBox>("Focus"), kind = Get<ListBox>("FailureKind"); games.SelectionChanged += delegate { ListBoxItem i = games.SelectedItem as ListBoxItem; if (loading || i == null) return; game = (string)i.Tag; Detail(); Get<ScrollViewer>("GameDetail").ScrollToTop(); Scenery(true); };
            focus.SelectionChanged += delegate { ListBoxItem i = focus.SelectedItem as ListBoxItem; if (loading || i == null || game == null) return; config.Remember(game, Of(game).Name); config.Game(game).Focus = (string)i.Tag; Changed(false); Detail(); }; kind.SelectedIndex = 0; kind.SelectionChanged += delegate { if (!loading) { shownFailures = 10; FailureRows(); } };
            ListBox most = Get<ListBox>("MaxClock"); most.SelectionChanged += delegate { ListBoxItem i = most.SelectedItem as ListBoxItem; if (loading || i == null || game == null) return; config.Remember(game, Of(game).Name); config.Game(game).MaxClock = int.Parse((string)i.Tag); Changed(false); Detail(); }; Get<Button>("ToMachine").Click += delegate { Page("machine"); }; Get<Button>("WarnMore").Click += delegate { Page("alerts"); };
            Get<Button>("MoreFailures").Click += delegate { shownFailures += 20; FailureRows(); }; Get<Button>("ToMemory").Click += delegate { Page("memory"); }; Get<Button>("Compare").Click += delegate { link.Command = 4; Get<Button>("Compare").Visibility = Visibility.Collapsed; }; Get<Button>("OpenFolder").Click += delegate { Open(Folder); };
            Get<MenuItem>("PickIcon").Click += delegate { if (game == null || example) return; Microsoft.Win32.OpenFileDialog o = new Microsoft.Win32.OpenFileDialog(); o.Title = Lang.T("Escolher a imagem de ") + Of(game).Name; o.Filter = Lang.T("Imagens e programas|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.exe"); if (o.ShowDialog(Window) != true) return; Say("PickNote", Art.Choose(game, Folder, o.FileName) ? "" : Lang.T("Esse arquivo não tem uma imagem que eu consiga usar.")); shownGames = null; ShowGames(); };
            Get<MenuItem>("NotGame").Click += delegate { string f = Of(game).Path; if (game == last.Key && last.Game != null) f = last.Game; if (f != null) { f = System.IO.Path.GetFileName(f); if (!config.Refused.Contains(f)) config.Refused.Add(f); config.Games.Remove(f); } config.Profiles.Remove(game); game = null; Changed(false); shownGames = null; ShowGames(); };
            ListBox some = Get<ListBox>("GamePart"), some2 = Get<ListBox>("MemoryPart"); some.SelectionChanged += delegate { ListBoxItem i = some.SelectedItem as ListBoxItem; if (loading || i == null) return; GamePart((string)i.Tag); }; some2.SelectionChanged += delegate { ListBoxItem i = some2.SelectedItem as ListBoxItem; if (loading || i == null) return; MemoryPart((string)i.Tag); };
            Button extra = Get<Button>("GameMore"); extra.ContextMenu.Resources = Window.Resources; extra.Click += delegate { extra.ContextMenu.PlacementTarget = extra; extra.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; extra.ContextMenu.VerticalOffset = 6; extra.ContextMenu.IsOpen = true; };
            CheckBox power = Get<CheckBox>("Power"); power.Click += delegate { config.On = power.IsChecked == true; Changed(true); };
            CheckBox reverse = Get<CheckBox>("Reverse"); reverse.Click += delegate { Current.Reverse = reverse.IsChecked == true; Changed(false); };
            Slider speed = Get<Slider>("Speed"), bright = Get<Slider>("Bright"), hue = Get<Slider>("Hue"), sat = Get<Slider>("Sat");
            speed.ValueChanged += delegate { if (loading) return; Current.Speed = speed.Value; Get<TextBlock>("SpeedValue").Text = Math.Round(speed.Value) + "%"; Changed(false); };
            bright.ValueChanged += delegate { if (loading) return; Current.Brightness = bright.Value; Get<TextBlock>("BrightValue").Text = Math.Round(bright.Value) + "%"; Changed(false); };
            GradientStopCollection rainbow = new GradientStopCollection(); for (int i = 0; i <= 6; i++) rainbow.Add(new GradientStop(ToColor(Rgb.Hsv(i / 6.0, 1, 1)), i / 6.0));
            hue.Background = new LinearGradientBrush(rainbow, 0);
            RoutedPropertyChangedEventHandler<double> mixed = delegate { if (loading) return; SetColor(Rgb.Hsv(hue.Value / 360, sat.Value / 100, 1), true); };
            hue.ValueChanged += mixed; sat.ValueChanged += mixed;
            TextBox hex = Get<TextBox>("Hex"); hex.TextChanged += delegate { Rgb c; if (!loading && Rgb.TryHex(hex.Text, out c)) SetColor(c, false); };
            hex.LostFocus += delegate { Show(); };
            Get<Button>("Remove").Click += delegate { if (Current.Colors.Count > 1) { Current.Colors.RemoveAt(selected); Changed(true); } };
            foreach (string[] preset in Presets)
            {
                string[] p = preset; Button b = new Button(); b.Content = p[0]; b.Padding = new Thickness(14, 6, 14, 7); b.Margin = new Thickness(0, 0, 8, 8); b.FontSize = 13;
                b.Click += delegate { Current.Colors.Clear(); for (int i = 1; i < p.Length; i++) Current.Colors.Add(p[i]); selected = 0; Changed(true); }; Get<WrapPanel>("Palettes").Children.Add(b);
            }
            OnList("Idle", delegate(int v) { config.IdleMinutes = v; }); OnList("Fps", delegate(int v) { config.Fps = v; }); OnList("Level", delegate(int v) { config.Level = v; });
            CheckBox startup = Get<CheckBox>("Startup");
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) startup.IsChecked = k != null && k.GetValue("BoxBox") != null;
            startup.Click += delegate
            {
                bool want = startup.IsChecked == true, done = false; try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) if (k != null) { if (want) k.SetValue("BoxBox", "\"" + Assembly.GetExecutingAssembly().Location + "\" --tray"); else k.DeleteValue("BoxBox", false); done = true; } } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } catch (IOException) { }
                if (!done) { startup.IsChecked = !want; Fail_(Lang.T("O Windows não deixou mudar se o Box Box abre junto com ele.")); }
            };
        }
        void SetColor(Rgb c, bool typed)
        {
            Current.Colors[selected] = c.Hex(); loading = true;
            if (typed) Get<TextBox>("Hex").Text = c.Hex();
            else { double h, s, v; c.ToHsv(out h, out s, out v); if (s > 0) Get<Slider>("Hue").Value = h * 360; Get<Slider>("Sat").Value = s * 100; }
            TintSat(); ((Button)Get<WrapPanel>("Swatches").Children[selected]).Background = new SolidColorBrush(ToColor(c)); loading = false; Changed(false);
        }
        static IEnumerable<Glass> Sheets(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { DependencyObject c = VisualTreeHelper.GetChild(o, i); if (c is Glass) yield return (Glass)c; foreach (Glass g in Sheets(c)) yield return g; } }
        /// Every text of a screen, to find the ones that are still in the other language.
        static void Written(DependencyObject o, List<string> to)
        {
            TextBlock t = o as TextBlock; string s = t == null ? null : new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text; FrameworkElement e = o as FrameworkElement; if (e != null && e.Visibility != Visibility.Visible) return; if (o is TextBox) s = ((TextBox)o).Text; if (!string.IsNullOrEmpty(s) && s.Trim().Length > 1 && !to.Contains(s)) to.Add(s); if (e != null && e.ToolTip is string && !to.Contains((string)e.ToolTip)) to.Add((string)e.ToolTip); s = AutomationProperties.GetName(o); if (!string.IsNullOrEmpty(s) && !to.Contains(s)) to.Add(s); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Written(VisualTreeHelper.GetChild(o, i), to);
        }
        int broad = 1320, tall = 800; // the pictures can show a whole page at once
        /// Renders the window to a PNG without showing it, used to check the layout.
        internal static double Fine = 1; // points of the picture for each point of the screen
        LinearGradientBrush under_; // what goes under the bar fades away
        int points; // which choice the mouse of the picture rests on
        void Render(string png, string to, double scroll)
        {
            preview.Stop(); int w = broad, h = tall; FrameworkElement root = Get<Grid>("Root"); Window.Content = null; Border back = new Border(); back.Child = root; back.Resources = Window.Resources; NameScope.SetNameScope(back, NameScope.GetNameScope(Window));
            System.Windows.Documents.TextElement.SetForeground(back, (Brush)Window.Resources["Text"]); System.Windows.Documents.TextElement.SetFontFamily(back, Window.FontFamily); System.Windows.Documents.TextElement.SetFontSize(back, 14); Page(to); Paint();
            Action settle = delegate { back.Measure(new Size(w, h)); back.Arrange(new Rect(0, 0, w, h)); back.UpdateLayout(); }; settle(); Zoom_(w); Again_(); settle(); Scene.Place(new Size(w, h)); Backdrop(); Page(to); to = page; /* the keyboard is a part of the desk */ if (speaking) Tell(); settle(); Slide(false); ScrollViewer v = Named(to) as ScrollViewer ?? Get<ScrollViewer>(to == "bench" ? "TestScroll" : "GameDetail"); v.ScrollToVerticalOffset(scroll); settle(); if (touring >= 0) { Tour(touring); settle(); }
            System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 700) { back.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(15); } if (points > 0) foreach (string y in new string[] { "PowerMode", "FanMode" }) ((ListBoxItem)Get<ListBox>(y).Items[points]).RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent }); /* the mouse rests on a choice that is not made */ settle(); scroll = SampleDown(v, scroll); if (scroll > 0) { v.ScrollToVerticalOffset(scroll); settle(); settle(); } /* choosing the game in the list goes back to the top */ foreach (Glass g in Sheets(back)) g.Follow(true); Frosted.All(back); settle();
            RenderTargetBitmap b = new RenderTargetBitmap((int)(w * Fine), (int)(h * Fine), 96 * Fine, 96 * Fine, PixelFormats.Pbgra32); b.Render(back); PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using (FileStream f = File.Create(png)) enc.Save(f); if (Environment.GetEnvironmentVariable("BOXBOX_TESTE_IDIOMA") != null) { List<string> said = new List<string>(); Written(back, said); File.WriteAllLines(png + ".txt", said.ToArray()); }
        }

        /// what: page, optionally followed by :gta or :bf, :light, :new (nothing recorded yet), :tune and :s300 (scroll). Example data only exists here.
        public static int Shot(string png, string what, int type)
        { Staged = true; Scene.Seen = delegate { return true; }; 
            using (Link l = new Link("BoxBox.Shot." + Guid.NewGuid(), true))
            {
                List<string> w = new List<string>(what.Split(':')); string effect = w.Contains("palette") ? "palette" : "wave"; Config c = new Config(); c.Layout = 4; c.Repair(); c.Effect = effect; l.KeyboardType = type; Inputs i = new Inputs(); Rgb[] f = null; Renderer r = new Renderer(3); for (int n = 0; n < 18; n++) f = r.Frame(c.Effect, c.For(c.Effect), i, .05, type == 2 ? 3 : 1);
                string real = w.Find(delegate(string x) { return x.StartsWith("real="); }); if (real != null) real = real.Substring(5).Replace('|', ':'); Grand = w.Contains("pro"); bool none_ = w.Contains("vazio"); Book b = w.Contains("new") || none_ && (w[0] == "now" || w[0] == "bench" || w[0] == "machine" || w[0] == "talk" || w[0] == "day") || (w[0] == "games" || w[0] == "memory") && (w.Contains("vazio") || w.Contains("lendo")) || w[0] == "memory" && w.Contains("falha") ? new Book() : real != null ? Book.Open(real) : Sample(); bool gta = w.Contains("gta"); if (w[0] == "memory" && w.Contains("vazio")) b.Usage = Sample().Usage; /* nothing fell, but it was being watched */ Stats s = gta || w.Contains("bf") ? Example(gta) : new Stats(); if (Grand && s.Game == null) s = Rig(false); else if (s.Game == null) { s.CpuTemp = 58; s.CpuMhz = 1900; s.CpuWatts = 11; s.CpuUse = 6; s.GpuTemp = 47; s.GpuMhz = 210; s.GpuWatts = 4; s.GpuUse = 0; s.FreeGb = 6.4; s.TotalGb = 15.7; s.Mode = 2; s.Ceiling = 95; s.Thermo = "ready"; s.Ready = !w.Contains("new") && !w.Contains("trancado"); s.FanCpu = 2380; s.FanGpu = 0; s.Charge = s.Ready ? 80 : -1; } if (none_ && w[0] == "machine") { s.Ready = false; s.Mode = -1; s.CpuTemp = s.CpuUse = s.CpuMhz = s.CpuWatts = s.GpuTemp = s.GpuUse = s.GpuMhz = s.GpuWatts = s.FanCpu = s.FanGpu = s.Charge = -1; } /* a computer that tells nothing about itself */ if (w.Contains("semplaca")) { s.GpuTemp = s.GpuUse = s.GpuMhz = s.GpuWatts = s.FanGpu = -1; s.VideoTotal = s.VideoUsed = 0; s.Cap = 0; s.GpuHot = false; } if (w.Contains("steady")) { c.Steady = s.Steady = true; s.Cap = s.Held = 1500; s.GpuMhz = 1500; s.GpuTemp = 76; s.Margin = 6; }
                if (gta && !Grand) { c.GpuOffset = 105; c.GpuBefore = 52; c.GpuAfter = 45; c.GpuClean = 4000; } if (w[0] == "desk" || w[0] == "keys") c.Match = true; if (w[0] == "controls") { c.GpuMemory = 0; Preset one = Preset.Of(c, Lang.T("Ranqueada")); one.Key = 0x670; c.Presets.Add(one); Preset two = Preset.Of(c, Lang.T("Silêncio")); two.PowerMode = 0; two.Overlay = 0; c.Presets.Add(two); c.OnBattery = two.Name; c.Combos.Add(new Combo { Key = 0x344, Text = Lang.T("abre o Discord") }); c.Combos.Add(new Combo { Key = 0x356, Text = Lang.T("volume em 20") }); } if (w.Contains("tune")) { s.Tuning = true; s.TunePercent = 42; s.TuneText = Lang.T("Testando +105 MHz em 1800 MHz"); } if (w.Contains("generic")) { s.CpuTemp = -1; s.CpuHot = false; s.Mode = -1; s.Thermo = "blind"; s.ClockLimit = 0; s.FanCpu = s.FanGpu = -1; s.Fans = -1; s.Charge = -1; l.KeyboardType = 0; l.Error = BoxBox.Machine.Notice("CLEVO", "NP50"); } if (w.Contains("radeon")) { s.GpuWatts = -1; s.GpuMhz = -1; } if (s.Cores == null) { s.Cores = new int[] { 9, 4, 12, 3, 7, 2, 6, 1, 3, 2, 4, 1, 2, 1, 3, 1 }; s.Core = 12; } if (s.VideoTotal <= 0 && !w.Contains("semplaca")) { s.VideoTotal = w.Contains("radeon") ? 8 : 6; s.VideoUsed = 1.1; } l.Stats = s; double scroll = 0; foreach (string x in w) if (x.Length > 1 && x[0] == 's' && double.TryParse(x.Substring(1), out scroll)) break;
                if (w[0] == "install") { new Application(); FrameworkElement e = BoxBox.Welcome.Shot(w); e.Measure(new Size(880, 2000)); e.Arrange(new Rect(e.DesiredSize)); System.Windows.Interop.HwndSourceParameters hp = new System.Windows.Interop.HwndSourceParameters("BoxBox"); hp.WindowStyle = 0; hp.SetSize(880, 900); System.Windows.Interop.HwndSource hs = new System.Windows.Interop.HwndSource(hp); hs.RootVisual = e; e.Arrange(new Rect(e.DesiredSize)); System.Diagnostics.Stopwatch still = System.Diagnostics.Stopwatch.StartNew(); while (still.ElapsedMilliseconds < 700) { e.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(15); } e.UpdateLayout(); RenderTargetBitmap t = new RenderTargetBitmap(1760, (int)(e.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); t.Render(e); PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(t)); using (FileStream x = File.Create(png)) p.Save(x); return 0; }
                if (w[0] == "ico") { File.WriteAllBytes(png, Icons.Pack(c.Shape, c.Palette, 16, 20, 24, 32, 40, 48, 64, 128, 256)); return 0; }
                if (w[0] == "icons")
                {
                    using (System.Drawing.Bitmap all = new System.Drawing.Bitmap(1160, 780)) using (System.Drawing.Graphics q = System.Drawing.Graphics.FromImage(all))
                    {
                        q.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; q.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; int y = 0; foreach (System.Drawing.Color back in new System.Drawing.Color[] { System.Drawing.Color.FromArgb(28, 28, 32), System.Drawing.Color.FromArgb(240, 240, 243) })
                        {
                            using (System.Drawing.Brush fill = new System.Drawing.SolidBrush(back)) q.FillRectangle(fill, 0, y, 1160, 390); int x = 20; foreach (int n in new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }) using (System.Drawing.Bitmap one = Icons.Draw(n, c.Shape, c.Palette)) { q.DrawImage(one, x, y + 20, n, n); x += n + 16; } x = 20; foreach (int n in new int[] { 16, 20, 24, 32 }) using (System.Drawing.Bitmap one = Icons.Draw(n, c.Shape, c.Palette)) { q.DrawImage(one, x, y + 170, 6 * n, 6 * n); x += 6 * n + 24; } y += 390;
                        }
                        all.Save(png);
                    }
                    return 0;
                }
                if (w[0] == "forms") { new Application(); return MarkSheet.Faces(png, !w.Contains("light")); } if (w[0] == "passages") { new Application(); return MarkSheet.Passages(png, !w.Contains("light")); } if (w[0] == "opening") return MarkSheet.Openings(png, !w.Contains("light")); if (w[0] == "marks") return MarkSheet.Icons(png, !w.Contains("light")); if (w[0] == "drawing") return MarkSheet.Drawing_(png, !w.Contains("light"));
                if (w[0] == "oops") { new Application(); Window o = Oops(Lang.T("InvalidOperationException: exemplo de mensagem do erro, só para ver a tela."), delegate { }); FrameworkElement body = (FrameworkElement)o.Content; o.Content = null; Border on = new Border(); on.Background = o.Background; System.Windows.Documents.TextElement.SetForeground(on, Brushes.White); System.Windows.Documents.TextElement.SetFontFamily(on, o.FontFamily); System.Windows.Documents.TextElement.SetFontSize(on, 14); on.Child = body; on.Width = 520; on.Measure(new Size(520, 900)); on.Arrange(new Rect(on.DesiredSize)); on.UpdateLayout(); RenderTargetBitmap t = new RenderTargetBitmap(520, (int)on.ActualHeight, 96, 96, PixelFormats.Pbgra32); t.Render(on); PngBitmapEncoder e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(t)); using (FileStream q = File.Create(png)) e.Save(q); return 0; }
                if (w[0] == "agente") return BoxBox.Bar.Shot(png); if (w[0] == "ouvida") return BoxBox.Bar.ShotHeed(png); if (w[0] == "cursor") return Sprite.Shot(png, Face.Of(Palette.Get(c.Palette).Dark.Accent)); if (w[0] == "guia") return Sheet.Shot(png, Face.Of(Palette.Get(c.Palette).Dark.Accent));
                if (w[0] == "capa") return CloakArt.Shot(png, w, c); if (w[0] == "momentos") return CloakArt.Film(png, w.Contains("jeito=b") ? "b" : "a", c); if (w[0] == "aviso") { using (System.Drawing.Bitmap b_ = CloakArt.Notices(w.Contains("light"))) b_.Save(png); return 0; }
                if (w[0] == "overlay")
                {
                    using (System.Drawing.Bitmap all = new System.Drawing.Bitmap(1240, 860)) using (System.Drawing.Graphics q = System.Drawing.Graphics.FromImage(all))
                    {
                        string scene = Art.Hero("9999981"); q.Clear(System.Drawing.Color.FromArgb(96, 112, 104)); if (scene != null) using (System.Drawing.Image back = System.Drawing.Image.FromFile(scene)) q.DrawImage(back, 0, 0, 1240, 1240 * back.Height / back.Width); Stats held = Example(false); held.Locked = 60; held.Fps = 60; held.Low = 52; held.CpuHot = false; held.CpuTemp = 88; held.GpuMhz = 1050; held.GpuUse = 94; held.GpuWatts = 26; held.Margin = 9; held.Say = Lang.T("Travado em 60 FPS"); held.SayMore = Lang.T("A placa está em 94%, a tela vai a 144 Hz."); held.SayKind = 1;
                        Stats calm = Example(true); calm.Say = Lang.T("Estável em 60 FPS"); calm.SayMore = ""; calm.SayKind = 0; s.TestLeft = 42; s.TestText = Lang.T("Média 41, 1% mais lentos 27. Salvo no Box Box."); object[][] list = { new object[] { 3, s, 20, 20, 0 }, new object[] { 3, held, 396, 20, 0 }, new object[] { 3, s, 772, 20, 2 }, new object[] { 2, calm, 20, 500, 0 }, new object[] { 2, s, 20, 570, 0 }, new object[] { 2, held, 460, 500, 3 }, new object[] { 1, s, 900, 500, 0 }, new object[] { 1, s, 900, 570, 2 } }; if (w.Contains("falha")) { Stats none = Stats.Parse(calm.Json()), old = Stats.Parse(calm.Json()), shut = Stats.Parse(calm.Json()); none.Fps = none.Low = shut.Fps = shut.Low = 0; none.Ready = none.Dark = true; none.Played = 60; shut.Ready = false; old.Stopped = "21:34"; list = new object[][] { new object[] { 3, none, 20, 20, 0 }, new object[] { 3, shut, 396, 20, 0 }, new object[] { 3, old, 772, 20, 0 }, new object[] { 2, none, 20, 500, 0 }, new object[] { 2, shut, 20, 600, 0 }, new object[] { 2, old, 20, 700, 0 }, new object[] { 1, none, 700, 500, 0 }, new object[] { 1, shut, 700, 600, 0 }, new object[] { 1, old, 700, 700, 0 } }; }
                        if (w.Contains("spoken")) held.Spoken = Lang.T("Você tem dentista hoje às 15:00 e ficou de mandar o contrato para o Rafa. Em Campinas, chuva fraca à tarde, de 20 a 31 °C. O computador está bem: nenhuma queda desde ontem."); foreach (object[] v in list) { c.Overlay = (int)v[0]; Stats t = (Stats)v[1]; t.Test = (int)v[4]; t.TestLeft = 42; t.TestText = s.TestText; using (System.Drawing.Bitmap one = Overlay.Draw(c, t, 1)) q.DrawImage(one, (int)v[2], (int)v[3], one.Width, one.Height); } all.Save(png);
                    }
                    return 0;
                }
                if (w[0] == "menu")
                {
                    using (QuickMenu m = new QuickMenu(delegate { return c; }, delegate { return s; }, delegate(string p) { return QuickMenu.Build(p, c, s, !w.Contains("generic"), true, null, null, null, null); })) using (System.Drawing.Bitmap all = new System.Drawing.Bitmap(1540, 760)) using (System.Drawing.Graphics q = System.Drawing.Graphics.FromImage(all)) { q.Clear(System.Drawing.Color.FromArgb(70, 84, 92)); c.Overlay = 2; int x = 20; foreach (string p in new string[] { "main", "light", "charge", "day" }) { using (System.Drawing.Bitmap one = m.Picture(p == "day" ? "main" : p, w.Contains("light") || p == "day", 1)) q.DrawImage(one, x, 20, one.Width, one.Height); x += 380; } all.Save(png); } return 0;
                }
                if (w[0] == "strip")
                {
                    List<Active> now = Active.List(c, s); using (System.Drawing.Bitmap all = new System.Drawing.Bitmap(1060, 480)) using (System.Drawing.Graphics q = System.Drawing.Graphics.FromImage(all))
                    {
                        q.Clear(System.Drawing.Color.FromArgb(28, 30, 38)); q.FillRectangle(System.Drawing.Brushes.WhiteSmoke, 0, 176, 1060, 74); List<Active> warm = Active.Live(c, s, 78, true); now[1].Trend = 1; now[2].Trend = -1; double[] go = { 0, .12, .3, .55, 0, .12, .3, .55 }, lid = { 1, .5, .06, 1, 1, 1, 1, 1 }; for (int n = 0; n < 8; n++) { Motion m = new Motion(); m.Go = go[n]; m.Lid = lid[n]; m.Look = n < 4 ? 0 : go[n] * 1.8; m.Was = n < 4 ? new List<Active>() : now; using (System.Drawing.Bitmap one = Strip.Draw(n < 4 ? now : warm, Mind.Glance(s), Form.Get(c.Shape), Palette.Get(c.Palette), 506, 48, false, n >= 4, m)) q.DrawImage(one, n < 4 ? 14 : 536, 260 + 54 * (n % 4), 506, 48); } using (System.Drawing.Bitmap one = Strip.Draw(warm, Mind.Glance(s), Form.Get(c.Shape), Palette.Get(c.Palette), 506, 48, true, true)) q.DrawImage(one, 536, 200, 506, 48); int[] tall = { 48, 72, 48 }, wide = { 506, 759, 506 }, y = { 14, 84, 200 }; for (int n = 0; n < 3; n++) using (System.Drawing.Bitmap one = Strip.Draw(now, Mind.Glance(s), Form.Get(c.Shape), Palette.Get(c.Palette), wide[n], tall[n], n == 2, n == 1)) q.DrawImage(one, 14, y[n], wide[n], tall[n]);
                        all.Save(png);
                    }
                    return 0;
                }
                if (real != null && File.Exists(System.IO.Path.Combine(real, "boxbox.json"))) c.Profiles = Config.Parse(File.ReadAllText(System.IO.Path.Combine(real, "boxbox.json"))).Profiles;
                l.Write(c, false); l.WriteColors(f.Length == 3 ? f : new Rgb[] { f[0], f[0], f[0] }); new Application(); Area.Film = w[0] == "trial"; if (w.Contains("mudo")) { b.Games["battlefield-6"].Seconds = 36000; foreach (Moment x in b.Played["battlefield-6"][0]) { x.Fps = x.Low = 0; x.GpuUse = 93.3 + 5 * Math.Sin(x.At / 90) + 2.4 * Math.Sin(x.At / 23); x.GpuLimit = x.GpuUse >= 95 ? 1 : 0; x.CpuTemp = 82 + x.At / 5 % 9; x.GpuTemp = 68 + x.At / 5 % 7; if (w.Contains("quente")) { x.GpuUse = 60 + x.At / 5 % 9; x.GpuLimit = 0; x.CpuLimit = x.At % 400 > 130 ? 1 : 0; x.CpuTemp = x.CpuLimit > 0 ? 95 : 84 + x.At / 5 % 6; } if (w.Contains("folga")) { x.GpuUse = 40 + x.At / 5 % 30; x.GpuLimit = 0; } if (w.Contains("cego")) x.CpuTemp = x.GpuTemp = 0; } b.Think(new DateTime(2026, 12, 25, 18, 0, 0)); } Ui ui = new Ui(l, w.Contains("light"), b); if (w.Contains("new")) ui.diary = new Diary(); ui.cloakFlags = w; if (w.Contains("agenda")) SampleWeek_(ui.diary); if (w.Contains("limpo") || none_ && (w[0] == "talk" || w[0] == "day" || w[0] == "now")) ui.diary = new Diary(); if (w.Contains("varias")) ui.SampleHalves_(ui.diary); foreach (string x in w) if (x.StartsWith("tour=")) ui.touring = int.Parse(x.Substring(5)); if (w.Contains("all") && w[0] == "games") { ui.wholeShelf = true; ui.loading = true; ui.Get<ListBox>("ShelfKind").SelectedIndex = 1; ui.loading = false; if (w.Contains("lone")) ui.game = "portal-2"; } if (w.Contains("about")) ui.gamePart = "about"; ui.sampleOutside = w.Contains("fora"); if (w.Contains("about") && !ui.sampleOutside) ui.sampleSteam = "9999991"; /* the page of a game of Steam; "fora" is the one of a game from anywhere else */ if (w[0] == "loads" && w.Contains("um")) ui.loadDisk = "C:"; ui.SteamShot_(w); if (w[0] == "games" && w.Contains("lendo") && !w.Contains("new")) ui.SampleSeek_(); if (w.Contains("xbox")) ui.leaving = new Loads.Load { Name = "Mar de Vidro", Source = "Xbox", Size = 34L << 30, Disk = "D:" }; if (w.Contains("log")) ui.gamePart = "log"; if (w.Contains("graficos")) ui.gamePart = "tune"; if (w.Contains("rate")) { ui.rating = Gguf.Shelf_[3].Id; ui.stars_ = 4; ui.ratedFor.Add(Votes.Uses[1]); ui.rateWords = Lang.T("Exemplo de avaliação."); ui.sampleLocal = "using"; } foreach (string x in new string[] { "mouse", "mic" }) if (w[0] == "desk" && w.Contains(x)) ui.device = x; foreach (string x in new string[] { "edit", "macro", "lua", "off", "asleep", "none" }) if (w[0] == "desk" && w.Contains(x)) ui.deskShot = x; if (w.Contains("x2")) Ui.Fine = 2; foreach (string x in new string[] { "vazio", "lendo", "falha", "parado", "muitos", "lista", "conta", "semconta", "comum", "regra", "aviso", "mais", "tudo", "um", "gravador", "desligado", "corte", "cortelendo", "cortefalha", "varios", "juntando", "semachar" }) if (w.Contains(x)) ui.staged_ = x; if (w[0] == "games" && w.Contains("vazio")) ui.Shelve(new List<Owned.Title>(), 0); if (w.Contains("fila") || w.Contains("sozinha")) { ui.sampleBill = Ui.SampleBill(); ui.sampleLine = Ui.SampleLine(w.Contains("sozinha"), ui.sampleBill); } foreach (string x in w) if (x.StartsWith("seat=")) ui.seatOpen = ui.sampleLine.Seats()[int.Parse(x.Substring(5))].Key; if (w.Contains("bill")) { ui.sampleBill = Ui.SampleBill(); ui.diary.Setup.Tone = "pista"; } foreach (string x in w) if (x.StartsWith("cap=")) { ui.Open_(x.Substring(4)); } else if (x.StartsWith("find=")) { ui.Open_("mine"); ui.Get<TextBox>("Find").Text = x.Substring(5); } if (w.Contains("cafe")) ui.Coffee(true); if (w[0] == "talk" && !w.Contains("new") && !none_ && !w.Contains("clip")) ui.SampleTalk(w.Contains("chat") || w.Contains("half") || w.Contains("meio") || w.Contains("mandou"), w.Contains("find"), w.Contains("half") || w.Contains("meio") || w.Contains("mandou")); if (w.Contains("steps") || w.Contains("doing")) ui.SampleWalk(w.Contains("doing")); if (w.Contains("hear")) { ui.sampleVoice = ui.sampleKey = true; ui.diary.Setup.Ear = true; ui.sampleHeard = Lang.T("abre o youtube e pesquisa"); ui.MicLook(); } if (w.Contains("clip")) ui.SampleClips(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Lang.T("recibo-farmacia.png"))); foreach (string how in new string[] { "pair", "ways", "teams", "zap", "zapqr", "phone", "door", "net", "net0", "netoff", "netaway" }) if (w.Contains(how)) ui.SamplePhones(how); if (w.Contains("xray")) { ui.startsOpen = ui.staged_ == "falha" || ui.staged_ == "vazio"; ui.MemoryPart("pc"); } if (w.Contains("plugs")) { ui.sampleLinks = SampleLinks(); ui.linkOpen = "x0"; } if (w.Contains("offer")) { string no; ui.offer = Plugs.Parse("{\"mcpServers\":{\"arquivos\":{\"command\":\"npx\",\"args\":[\"-y\",\"@modelcontextprotocol/server-filesystem\",\"C:\\\\Projetos\"]}}}", out no); } if (w.Contains("mouth")) { ui.sampleMouth = !w.Contains("get"); ui.diary.Setup.Voice = "real"; } if (w.Contains("voice")) { ui.sampleVoice = ui.sampleKey = true; ui.diary = Busy_(); ui.MicLook(); } foreach (string p in w) if (p.StartsWith("a=")) { ui.config.Areas = new List<string>(p.Substring(2).Split('+')); ui.config.Repair(); l.Write(ui.config, false); ui.Tabs_(); } if (w.Contains("empty") && w[0] == "tasks") { ui.diary.Goals.Clear(); ui.diary.Chores.Clear(); } if (w.Contains("empty") || (w[0] == "cams" || w[0] == "net") && none_) { ui.netBlank = ui.camBlank = true; ui.lan = null; ui.cams = null; ui.shownNet = ui.shownCams = null; ui.ledger = new Ledger(); ui.routines.Clear(); ui.moved_.Clear(); } foreach (string p in w) if (p.StartsWith("m=")) ui.sampleMaker = p.Substring(2); else if (p.StartsWith("l=")) ui.sampleLocal = p.Substring(2); foreach (string p in new string[] { "assist", "agent", "areas", "links" }) if (w.Contains(p)) ui.Part(p); foreach (string x in w) if (x.StartsWith("say=")) { ui.Get<TextBox>("Ask").Text = x.Substring(4).Replace('_', ' '); ui.Get<Button>("Send").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); } if (w.Contains("quem")) ui.SampleWho(); foreach (string x in new string[] { "entendendo", "pensando", "respondendo", "parei", "naodeu" }) if (w[0] == "talk" && w.Contains(x)) ui.SampleHeed(x); if (w.Contains("meio") || w.Contains("mandou")) if (w[0] == "talk") ui.SampleHalf(w.Contains("mandou")); foreach (string x in w) if (x == "open") ui.Unfold_("*"); else if (x.StartsWith("open=")) ui.Unfold_(x.Substring(5)); if (w.Contains("gtasel")) ui.game = "gta-vi"; if (w.Contains("bfsel")) ui.game = "battlefield-6"; if (real != null) { ui.onDisk = Installed.All(c.Games, c.Refused); List<string> paths = new List<string>(); foreach (GameInfo g in b.Games.Values) if (g != null && g.Path != null) paths.Add(g.Path); ui.checks = Checkup.Run(paths); ui.eaters = Checkup.Heavy("rubra.exe"); } else if (!w.Contains("new")) { ui.checks = SampleChecks(); ui.eaters = SampleEaters(); } if (w.Contains("radeon")) { ui.gpuName = "Radeon RX 7600"; ui.noNvidia = true; } if (w.Contains("desktop")) ui.Desktop(); if (w.Contains("hours")) ui.shotHours = true; if (real != null) ui.Corrected(); if (w.Contains("ondisk")) { foreach (string n in new string[] { "Torre de Cinza II", "Arena Solar", "Lua Baixa" }) { Installed.Entry q = new Installed.Entry(); q.Game = new GameInfo(); q.Game.Name = n; q.Game.Path = "C:\\Jogos\\" + n + "\\jogo.exe"; ui.onDisk[Library.Slug(n)] = q; } } if (w.Contains("trouble")) { ui.faked = true; ui.Trouble(); } if (w.Contains("away")) ui.Awake(false); ui.mind.Nudge(new DateTime(2026, 12, 25, 23, 0, 0)); ui.speaking = w.Contains("tell"); if (w.Contains("versus")) { ui.chosen = b.Tests[0]; ui.other = b.Tests[1]; } if (w.Contains("aponta")) ui.points = w.Contains("x2") ? 1 : 2; if (w[0] == "hud") { c.Overlay = 0; foreach (string q in w) if (q.Length == 2 && q[0] == 'o') c.Overlay = q[1] - '0'; foreach (string q in w) if (q.StartsWith("tam=")) c.Hud.Scale = int.Parse(q.Substring(4)); if (w.Contains("colunas")) c.Hud.Shape = 1; if (w.Contains("poucas")) c.Hud.Pieces = new List<string> { "fps", "graph", "cput", "gput", "ram" }; string[] tabs_ = { "cores", "ink", "avisos", "tips", "atalhos", "keys" }; for (int at = 0; at < 6; at += 2) if (w.Contains(tabs_[at])) ui.hudTab = tabs_[at + 1]; l.Write(c, false); ui.config = c; } foreach (string x in w) { if (x.StartsWith("h=")) ui.tall = int.Parse(x.Substring(2)); if (x.StartsWith("w=")) ui.broad = int.Parse(x.Substring(2)); if (x.StartsWith("x=")) { ui.GamePart(x.Substring(2)); ui.MemoryPart(x.Substring(2)); } } if (w.Contains("cost")) return ui.Cost(png); if (w.Contains("menu")) return ui.Menu_(png); if (w.Contains("abre")) return ui.Opens_(png, w.Contains("pronto")); if (w.Contains("walk")) return ui.Walk(png); ui.SampleParts(w); foreach (string x in w) if (x.StartsWith("filme=")) return ui.Takes_(png, x.Substring(6)); if (w.Contains("larguras")) return ui.Cuts_(png, new double[] { 900, 1100, 1320 }); ui.Render(png, w[0], scroll); return 0;
            }
        }
        /// The menu in a real window, outside the screen: how long the first and the second opening hold the window, and whether a tile told again loses something.
        int Menu_(string file)
        {
            Window.WindowStartupLocation = WindowStartupLocation.Manual; Window.Left = -9000; Window.Top = 100; Window.ShowActivated = false; Window.ShowInTaskbar = false; Window.Show(); List<string> said = new List<string>(); string lost = "";
            foreach (bool still in new bool[] { false, true }) { Glide.Still = still; foreach (string id in new string[] { "mine", "agent", "games", "pc", "day", "settings", "games" }) { System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); Open_(id); Window.UpdateLayout(); said.Add(id + ": " + t.ElapsedMilliseconds + " ms"); lost += Lost_(id); } Close_(); }
            { string odd = Turn__(); said.Add(odd == "" ? "troca de aba: tudo junto, legível e parado no fim; " + proved_ : "troca de aba: " + odd); lost += odd; }
            said.Add(lost == "" ? "nada se perdeu" : "perdeu: " + lost); File.WriteAllLines(file, said.ToArray()); Window.Close(); return lost == "" ? 0 : 1;
        }
        int followed_; /// Closing: while the panel is still tall, what was in it is still there, down to its edge.
        string Hollow_(string at)
        {
            StackPanel deck = Get<StackPanel>("Deck"); double h = Capsule.ActualHeight, room = h - 61; if (room < 60) return ""; if (Capsule.HasAnimatedProperties) followed_++; LinearGradientBrush soft = deck.OpacityMask as LinearGradientBrush; if (soft != null && deck.TranslatePoint(soft.EndPoint, Capsule).Y > h) return at + ": os cartões são cortados pela borda; "; double low = deck.TranslatePoint(new Point(0, deck.ActualHeight), Capsule).Y; if (leaves.Count == 0 || deck.Opacity < .15) return at + ": fechando vazio, com " + h.ToString("0") + " de altura; "; return low < h - 30 ? at + ": os cartões não acompanham a borda, " + low.ToString("0") + " em " + h.ToString("0") + "; " : "";
        }
        string proved_ = ""; int looked_, between_; /// Every word that can be seen on the panel, in whatever moment it is: whole inside it and inside the room of the tiles, and the chosen one, with its number, whole inside the drop.
        string Halves_(string when)
        {
            looked_++; string bad = ""; double w = Capsule.ActualWidth, h = Capsule.ActualHeight; if (Capsule.HasAnimatedProperties && (Math.Abs(w - Capsule.Width) > 3 || Math.Abs(w - (double)Capsule.GetAnimationBaseValue(FrameworkElement.WidthProperty)) > 3)) between_++; FrameworkElement roll = Get<FrameworkElement>("TilesAt"), inked = Get<FrameworkElement>("Inked"), deck_ = Get<FrameworkElement>("Deck"); LinearGradientBrush melts = deck_.OpacityMask as LinearGradientBrush; Action<DependencyObject, double, bool> go = null; go = delegate(DependencyObject o, double lit, bool within)
            {
                UIElement u = o as UIElement; if (u == null || o == inked || u.Visibility != Visibility.Visible) return; lit *= u.Opacity; if (lit < .02) return; if (o == roll) within = true; TextBlock t = o as TextBlock; if (t != null && t.ActualWidth > 0 && t.Text.Trim() != "" && bad == "")
                {
                    Rect r = t.TransformToAncestor(Capsule).TransformBounds(new Rect(t.RenderSize)), room = new Rect(0, 0, w, h); if (within) { Rect inner = roll.TransformToAncestor(Capsule).TransformBounds(new Rect(roll.RenderSize)); room.Intersect(inner); } if (!room.IsEmpty) room.Inflate(1, 1); /* closing, a word under the edge is already melting: what cannot be is one that is whole and cut */ if (melts != null && deck_.IsAncestorOf(t) && r.Bottom > deck_.TranslatePoint(melts.StartPoint, Capsule).Y) return; if (!room.Contains(r)) bad = when + ": \"" + t.Text + "\" pela metade, " + r + " em " + room + "; ";
                }
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) go(VisualTreeHelper.GetChild(o, i), lit, within);
            }; go(Capsule, 1, false);
            Button to = ways_.Find(delegate(Button b) { return (string)b.Tag == Lit_; }); RectangleGeometry drop = inked.Clip as RectangleGeometry; if (to != null && drop != null) { double x = to.TranslatePoint(new Point(), Get<StackPanel>("Nav")).X; Rect r = drop.Rect; if (r.Left > x + 1 || r.Right < x + to.ActualWidth - 1) bad += when + ": a marca não cobre a palavra e o número, " + r.Left.ToString("0") + " a " + r.Right.ToString("0") + " em vez de " + x.ToString("0") + " a " + (x + to.ActualWidth).ToString("0") + "; "; } return bad;
        }
        /// Goes from one part to another in the menu and looks at every moment of the way: the search keeps to the edge of the panel, the old words are gone before
        /// the new ones, no number is one that was never read, the chosen word is dark only inside the drop, and in the end nothing is left running.
        string Turn__()
        {
            Func<bool> was = Glide.Allowed; Glide.Allowed = delegate { return true; }; Glide.Forget(); Glide.Still = false; string bad = "", now = null; System.Diagnostics.Stopwatch since = new System.Diagnostics.Stopwatch(); bool filled = false; /* what is looked at is what gets drawn: the sizes of a picture are only settled when it is about to be shown */ EventHandler look = delegate { if (now == null || bad.Length > 1500) return; string at = now + " aos " + since.ElapsedMilliseconds + " ms"; bad += Halves_(at); if (filled && !leaves.Exists(delegate(Leaf_ x) { return x.Cell.Visibility == Visibility.Visible && x.Cell.Opacity > .1; })) bad += at + ": o painel vazio; "; if (now == "fechando") bad += Hollow_(at); }; CompositionTarget.Rendering += look; Action<int> run = delegate(int ms) { DispatcherFrame f = new DispatcherFrame(); DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Background); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }; try
            {
                Open_("games"); run(900); FrameworkElement foot = Get<FrameworkElement>("Foot"), roll = Get<FrameworkElement>("TilesAt"); Grid tiles = Get<Grid>("Tiles"); Func<double> gap = delegate { return Capsule.ActualHeight - foot.TranslatePoint(new Point(0, foot.ActualHeight), Capsule).Y; }; double rest = gap(), high = Capsule.ActualHeight; int seen = 0; foreach (string id in new string[] { "pc", "games", "day" })
                {
                    Open_(id); now = id; filled = true; since.Restart(); List<Count_> counts = new List<Count_>(); List<string> read = new List<string>(); foreach (Leaf_ x in leaves) foreach (FrameworkElement k in x.Kept.Values) { Count_ c = k as Count_; if (c != null) { counts.Add(c); read.Add(c.Text); } }
                    System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 520)
                    {
                        run(8); if (Math.Abs(gap() - rest) > 2) bad += id + " aos " + w.ElapsedMilliseconds + " ms: a busca a " + gap().ToString("0") + " da borda, e não a " + rest.ToString("0") + "; "; if (Math.Abs(Capsule.ActualHeight - high) > 3) seen++; if (foot.ActualWidth > Capsule.ActualWidth - 12) bad += id + ": a busca cortada dos lados, " + foot.ActualWidth.ToString("0") + " em " + Capsule.ActualWidth.ToString("0") + "; ";
                        RectangleGeometry hole = Get<StackPanel>("Inked").Clip as RectangleGeometry; double at = ((TranslateTransform)Window.FindName("SlideAt")).X; if (hole == null || Math.Abs(hole.Rect.X - at) > 1.5) bad += id + ": a palavra escura saiu da pílula; "; for (int i = 0; i < counts.Count; i++) if (counts[i].Text != read[i] && counts[i].IsLoaded) bad += id + ": número que não foi lido, " + counts[i].Text + "; ";
                    }
                    run(400); now = null; filled = false; if (Glide.Moving != 0) bad += id + ": " + Glide.Moving + " movimentos sem fim; "; foreach (Leaf_ x in leaves) if (x.Cell.Opacity != 1 || x.Cell.Visibility != Visibility.Visible || x.Cell.CacheMode != null) { bad += id + ": " + x.Id + " não terminou; "; break; }
                }
                if (seen == 0) bad += "o painel não mudou de altura, então nada foi provado; "; { ListBox modes = Get<ListBox>("PowerMode"); int blinks = 0; bool held = loading; loading = true; Pick("PowerMode", 2); SelectionChangedEventHandler see = delegate { blinks++; }; modes.SelectionChanged += see; Pick("PowerMode", 2); Pick("PowerMode", 2); modes.SelectionChanged -= see; loading = held; if (blinks > 0 || modes.SelectedItem == null) bad += "o modo escolhido pisca a cada leitura; "; } for (int n = 0; n < 3; n++) { Close_(); now = "fechando"; since.Restart(); run(450); Toggle_(n == 0 ? "games" : n == 1 ? "day" : "mine"); now = "abrindo"; since.Restart(); run(600); now = null; if (gated_.Count > 0 || Get<FrameworkElement>("Foot").Visibility != Visibility.Visible) bad += "aberto, algo não entrou; "; } if (between_ < 20) bad += "só " + between_ + " momentos com o painel no meio do caminho, de " + looked_ + ", então nada foi provado" + (Glide.Playing ? " (com um jogo aberto nada se mexe: a cena tem de ser sem jogo)" : "") + "; "; if (followed_ < 3 && !Glide.Playing) bad += "só " + followed_ + " momentos fechando com o painel ainda alto, então nada foi provado; "; proved_ = followed_ + " momentos do fechamento, " + looked_ + " momentos olhados, " + between_ + " com o painel no meio do caminho"; Close_(); run(700); if (Glide.Moving != 0 || Get<Border>("Shade").Visibility == Visibility.Visible) bad += "fechado, algo continua; ";
                /* a dot that comes or goes while the page stays: the drop and the menu follow the words */ UIElement dot = ((StackPanel)ways_.Find(delegate(Button b) { return (string)b.Tag == "games"; }).Content).Children[1]; double before = Capsule.ActualWidth; Visibility had = dot.Visibility; foreach (string id in new string[] { "memory", "games" }) { Page(id); run(700); for (int i = 0; i < 2; i++)
                {
                    dot.Visibility = dot.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; run(600); for (int k = 0; k < 20 && Glide.Moving != 0; k++) run(50); /* the program also reads its own dots, at any moment: what counts is where things stop */ StackPanel nav = Get<StackPanel>("Nav"); Button on = ways_.Find(delegate(Button b) { return (string)b.Tag == Lit_; }); double x = on.TranslatePoint(new Point(), nav).X, drop = ((TranslateTransform)Window.FindName("SlideAt")).X, wide = Get<Border>("Slide").ActualWidth, left = nav.TranslatePoint(new Point(), Capsule).X, right = Capsule.ActualWidth - left - nav.ActualWidth;
                    if (Math.Abs(x - drop) > 1 || Math.Abs(wide - on.ActualWidth) > 1) bad += id + ": a pílula ficou em " + drop.ToString("0") + " com " + wide.ToString("0") + " de largura, e a palavra em " + x.ToString("0") + " com " + on.ActualWidth.ToString("0") + "; "; if (Math.Abs(left - right) > 1.5) bad += id + ": o menu tem " + left.ToString("0") + " de um lado e " + right.ToString("0") + " do outro; ";
                } }
                dot.Visibility = had; Open_("games"); run(600); Bidden_(Array.IndexOf(Link.Pages, "memory") + 1); run(700); if (part_ != null || page != "memory") bad += "uma página pedida de fora ficou atrás do menu; "; TextBlock star = (TextBlock)((StackPanel)((Border)Get<StackPanel>("Inked").Children[0]).Child).Children[1]; if (star.FontFamily.Source != Get<TextBlock>("BadgeStar").FontFamily.Source) bad += "a estrela escura perdeu a fonte dos ícones; "; return bad;
            }
            finally { CompositionTarget.Rendering -= look; Glide.Allowed = was; Glide.Forget(); }
        }
        /// How much the movement of the window costs: a real window, outside the screen and never in front, that is used like a hurried person would and then left alone. The numbers go to a file.
        int Cost(string file)
        {
            Window.WindowStartupLocation = WindowStartupLocation.Manual; Window.Left = -9000; Window.Top = 100; Window.ShowActivated = false; Window.ShowInTaskbar = false; Window.Show(); System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess(); List<string> said = new List<string>();
            Action<int> run = delegate(int ms) { System.Windows.Threading.DispatcherFrame f = new System.Windows.Threading.DispatcherFrame(); System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f); };
            Action<string, int, Action> take = delegate(string name, int ms, Action a) { me.Refresh(); double was = me.TotalProcessorTime.TotalMilliseconds; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { if (a != null) a(); run(1000); } me.Refresh(); double cpu = me.TotalProcessorTime.TotalMilliseconds - was; said.Add(name + ": " + (cpu / w.ElapsedMilliseconds * 100 / Environment.ProcessorCount).ToString("0.00", Br) + Lang.T("% do processador, ") + (me.PrivateMemorySize64 >> 20) + " MB"); };
            string[] tour = { "alerts", "games", "now", "machine", "day", "now" }; int n = 0; Action turn = delegate { Page(tour[n++ % tour.Length]); }; run(2500); for (int i = 0; i < 6; i++) { turn(); run(250); }
            foreach (bool still in new bool[] { true, false, true, false }) { Glide.Still = still; take(still ? Lang.T("trocando de tela a cada segundo, sem movimento") : Lang.T("trocando de tela a cada segundo, com movimento"), 9000, turn); } take("parada", 6000, null); File.WriteAllLines(file, said.ToArray()); Window.Close(); return 0;
        }
        /// Invented numbers exist only for the pictures and the tests. The program the user opens never sets this, and asking for them there is an error.
        internal static bool Staged; static void Only() { if (!Staged) throw new InvalidOperationException("Dado de exemplo fora de um teste."); }
        internal static Stats Example(bool cpu)
        {
            Only(); if (Grand) return Rig(true); Stats s = new Stats(); s.Game = cpu ? "vale.exe" : "rubra.exe"; s.Key = cpu ? "gta-vi" : "battlefield-6"; s.Name = cpu ? "Vale Neon" : "Frente Rubra"; s.Part = cpu ? null : "Campanha"; s.Played = cpu ? 4320 : 1500; s.CpuTemp = 95; s.CpuMhz = cpu ? 3260 : 2830; s.CpuWatts = cpu ? 37 : 32; s.CpuUse = 57; s.Ceiling = 95; s.CpuHot = true; s.GpuTemp = cpu ? 71 : 86; s.GpuMhz = 1695; s.GpuWatts = cpu ? 34 : 45; s.GpuUse = cpu ? 89 : 99; s.GpuHot = !cpu; s.Margin = cpu ? 11 : -4; s.FanCpu = 6417; s.FanGpu = 6057; s.Charge = 80;
            s.FreeGb = 1; s.TotalGb = 15.7; s.Mode = 2; s.Thermo = "holding"; s.ClockLimit = 3250; s.Ready = cpu; s.Fps = cpu ? 41 : 63; s.Low = cpu ? 27 : 44; s.Cap = cpu ? 1695 : 0; s.Offset = cpu ? 75 : 0; s.Stutters = 14; s.Worst = 31; s.Heavy.Add("Steam " + Num(1.3, "0.0") + " GB"); s.Heavy.Add("Chrome " + Num(1.2, "0.0") + " GB"); if (!cpu) s.Candidate = "outrojogo.exe"; Random r = new Random(5); List<int> u = new List<int>(), p = new List<int>(); double v = 10000 / s.Fps; for (int i = 0; i < 120; i++) { v += (10000 / s.Fps - v) * .1 + (r.NextDouble() - .5) * 26; u.Add((int)v); p.Add((int)(v * (r.NextDouble() < .07 ? 2.2 + r.NextDouble() : 1.2))); } s.Usual = u.ToArray(); s.Peaks = p.ToArray(); s.Core = cpu ? 98 : 71; s.Cores = cpu ? new int[] { 98, 41, 83, 37, 74, 32, 69, 28, 44, 39, 51, 30, 62, 35, 48, 33 } : new int[] { 71, 38, 64, 41, 59, 33, 66, 30, 42, 37, 45, 31, 50, 36, 40, 29 }; s.VideoTotal = 6; s.VideoUsed = cpu ? 5.2 : 5.8; s.Hz = 144; Watcher w = new Watcher(); for (int i = 0; i < 90; i++) { Stats t = Parse(s); t.CpuTemp -= 3 + 3 * Math.Sin(i / 7.0); t.GpuTemp -= Math.Round((90 - i) * .12 + 2 * Math.Sin(i / 11.0)); t.Core += r.Next(-6, 3); t.GpuUse = Math.Min(100, t.GpuUse + r.Next(-4, 4)); t.VideoUsed -= (90 - i) * .006; t.FreeGb += (90 - i) * .01; w.Add(t); } w.Add(s); return s;
        }
        static Stats Parse(Stats s) { return Stats.Parse(s.Json()); }
        static Failure Fell(string time, string kind, string code, string title, string text, string key, string name, string before) { Failure f = new Failure(); f.Time = time; f.Kind = kind; f.Code = code; f.Title = title; f.Text = text; f.Game = key; f.Name = name; f.Before = before; return f; }
        static List<Check> SampleChecks()
        { Only();
            List<Check> l = new List<Check>(); foreach (string[] v in Grand ? RigChecks() : new string[][] { new string[] { "warn", Lang.T("Taxa da tela"), "60 Hz", Lang.T("A tela aceita 144 Hz nesta resolução. Hoje os quadros acima de 60 não aparecem."), Lang.T("Mudar no Windows"), "ms-settings:display-advanced" }, new string[] { "good", Lang.T("Memória RAM"), Lang.T("16 GB a 3200 MT/s, 2 pentes"), Lang.T("Na velocidade nominal e em dois canais ou mais."), null, null }, new string[] { "good", "Resizable BAR", Lang.T("Ligado"), Lang.T("O processador enxerga a memória de vídeo inteira de uma vez."), null, null }, new string[] { "good", Lang.T("Ligação da placa"), "PCIe 4.0 x8", Lang.T("Todas as pistas que ela aceita estão em uso."), null, null }, new string[] { "info", Lang.T("Agendamento de GPU por hardware"), Lang.T("Desligado"), Lang.T("A geração de quadros da NVIDIA só funciona com ele ligado. Fora isso, meça antes de decidir."), Lang.T("Abrir no Windows"), "ms-settings:display-advancedgraphics" } }) { Check c = new Check(); c.Kind = v[0]; c.Name = v[1]; c.Value = v[2]; c.Text = v[3]; c.Label = v[4]; c.Act = v[5]; c.Id = v[1] == Lang.T("Taxa da tela") ? "hz" : v[1] == Lang.T("Memória RAM") ? "ram" : v[1] == "Resizable BAR" ? "bar" : v[1] == Lang.T("Ligação da placa") ? "pcie" : "hags"; l.Add(c); } l.Find(delegate(Check c) { return c.Id == "ram"; }).Many = 2; Check seen = l.Find(delegate(Check c) { return c.Id == "hz"; }); seen.Fill = Grand ? 1 : 60 / 144.0; seen.Size = Grand ? 240 : 144; l.AddRange(SampleDisks()); return l;
        }
        /// The disks, the battery and the switches of Windows of the example.
        static List<Check> SampleDisks()
        {
            List<Check> l = new List<Check>(); foreach (object[] v in new object[][] { new object[] { "C", Grand ? 1863.0 : 476.0, Grand ? 912.0 : 118.0, 2 }, new object[] { "D", Grand ? 3726.0 : 931.0, Grand ? 1240.0 : 388.0, 1 } }) { double size = (double)v[1], free = (double)v[2]; int n = (int)v[3]; Check c = new Check(); c.Id = "disk" + v[0]; c.Kind = "good"; c.Name = Lang.T("Disco ") + v[0] + (n == 1 ? Lang.T(" com 1 jogo") : Lang.T(" com ") + n + Lang.T(" jogos")); c.Value = Num(free, "#,0") + Lang.T(" GB livres"); c.Text = "SSD NVMe" + Lang.T(" de ") + Num(size, "0") + " GB" + Lang.T(", sem defeito informado."); c.Fill = 1 - free / size; c.Size = size; l.Add(c); }
            l.Add(new Check { Id = "mode", Kind = "good", Name = Lang.T("Modo de Jogo do Windows"), Value = Lang.T("Ligado"), Text = Lang.T("O Windows segura atualizações enquanto você joga.") }); l.Add(new Check { Id = "dvr", Kind = "good", Name = Lang.T("Gravação em segundo plano"), Value = Lang.T("Desligada"), Text = Lang.T("O Windows não está gravando seus jogos sem você pedir.") }); l.Add(new Check { Id = "plan", Kind = "good", Name = Lang.T("Plano de energia"), Value = Lang.T("Equilibrado"), Text = Lang.T("Não segura o processador na tomada.") }); l.Add(new Check { Id = "start", Kind = "info", Name = Lang.T("Programas que abrem com o Windows"), Value = "3", Text = Lang.T("Cada um ocupa um pouco de RAM desde que você liga o computador."), Label = Lang.T("Escolher quais"), Act = "starts" });
            if (!Grand) l.Add(new Check { Id = "battery", Kind = "good", Name = Lang.T("Saúde da bateria"), Value = Num(.86, "0%"), Text = Lang.T("Hoje cabem ") + "46" + Lang.T(" dos ") + "54" + Lang.T(" Wh de fábrica") + Lang.T(", depois de ") + 212 + Lang.T(" ciclos."), Fill = .86 }); return l;
        }
        static List<Eater> SampleEaters() { Only(); List<Eater> l = new List<Eater>(); foreach (object[] v in new object[][] { new object[] { "Steam", 1.3, 1.2, true }, new object[] { "Google Chrome", 1.1, 3.4, true }, new object[] { "Discord", .6, .8, true }, new object[] { "Wallpaper Engine", .3, 2.1, false } }) { Eater e = new Eater(); e.Name = (string)v[0]; e.Gb = (double)v[1]; e.Cpu = (double)v[2]; e.Window = (bool)v[3]; l.Add(e); } return l; }
        static Book Sample()
        { Only();
            if (Grand) return RigBook(); Book b = new Book(); b.Crashes.Swaps.Add(new Swap_ { Time = "2026-12-22 14:10:00", Package = "video.inf_amd64_b", Class = "Display", Maker = "NVIDIA", Version = "32.0.15.9812", Date = "2026-11-18" }); b.Crashes.Swaps.Insert(0, new Swap_ { Time = "2026-06-02 09:00:00", Package = "video.inf_amd64_a", Class = "Display", Maker = "NVIDIA", Version = "32.0.15.9130", Date = "2026-05-05" }); b.Crashes.All.Add(new Crash_ { Time = "2026-12-22 14:10:05", Exe = "EditorDeFotos.exe", Module = "nvml.dll", Package = "video.inf_amd64_a", Code = "c0000005", Life = 7200, From = "windows" }); b.Crashes.All.Add(new Crash_ { Time = "2026-12-25 16:02:11", Exe = "Arena Solar.exe", Module = "Arena Solar.exe", Code = "c0000005", Life = 4, From = "windows" }); b.Facts.Hz = 144; b.Facts.VideoTotal = 6; b.Options["battlefield-6"] = GameFile.Parse("x", "frostbite", new string[] { "GstRender.ResolutionWidth 1920", "GstRender.ResolutionHeight 1080", "GstRender.ResolutionHertz 60", "GstRender.VSyncMode 1", "GstRender.FrameRateLimiterEnable 0", "GstRender.OverallGraphicsQuality 6", "GstRender.SunShadowQuality 2", "GstRender.TextureQuality 0", "GstRender.MeshQuality 2", "GstRender.EffectsQuality 0", "GstRender.LightingQuality 1", "GstRender.TerrainQuality 1", "GstRender.UndergrowthQuality 2", "GstRender.ReflectionQuality 1", "GstRender.AmbientOcclusion 2", "GstRender.VolumetricQuality 0", "GstRender.NvidiaUpscalingTechnique 1", "GstRender.AMDNvidiaUpscalingQuality 0", "GstRender.NvidiaLowLatency 1" }); GameInfo g = new GameInfo(); g.Name = "Vale Neon"; g.Path = @"E:\Jogos\Vale Neon\vale.exe"; g.Before = 1200; g.BeforeFrom = "Windows"; g.Seconds = 9000; g.External = true; g.Last = "2026-12-25 17:50:00"; b.Games["gta-vi"] = g; g = new GameInfo(); g.Name = "Frente Rubra"; g.App = "9999981"; g.Path = @"C:\Program Files (x86)\Steam\steamapps\common\Frente Rubra\SP\rubra.exe"; g.Before = 160; g.BeforeFrom = "Steam"; g.Last = "2026-12-25 17:49:00"; b.Games["battlefield-6"] = g;
            g = new GameInfo(); g.Name = "Arena Solar"; g.App = "9999982"; g.Before = 3660; g.BeforeFrom = "Steam"; g.Path = @"C:\x\Arena Solar.exe"; b.Games["overwatch"] = g; g = new GameInfo(); g.Name = "Estrada de Sal"; g.App = "9999983"; g.Before = 250; g.BeforeFrom = "Steam"; g.Path = @"D:\x\sal.exe"; g.Last = "2026-12-25 15:14:00"; b.Games["days-gone"] = g;
            foreach (bool cpu in new bool[] { true, false }) for (int k = 0; k < 4; k++) { Stats s = Example(cpu); Session x = new Session(); x.Id = s.Key; x.Game = s.Game; x.Name = s.Name; x.Part = s.Part; x.When = "2026-12-" + (25 - k) + " " + (17 - k) + ":10:00"; x.Start = Store.Time(x.When).ToString(Lang.F("dd/MM HH:mm"), Lang.Culture); s.Fps -= k * 2; for (int i = 0; i < 2400 + k * 900; i++) { s.Stutters = i / 40; x.Add(s, 1); } x.Cut = !cpu && k == 0; b.Sessions.Add(x); }
            List<Moment> m = new List<Moment>(); Random r = new Random(9); for (int i = 0; i < 400; i++) { Moment t = new Moment(); t.At = i * 5; t.CpuUse = 54 + 6 * Math.Sin(i / 20.0); t.Fps = 40 + 8 * Math.Sin(i / 30.0) + r.NextDouble() * 4; t.Worst = 1000 / t.Fps * (r.NextDouble() < .1 ? 2.6 : 1.2); t.CpuTemp = 95; t.CpuMhz = 3200; t.GpuTemp = 72; t.FreeGb = 2; t.Stutters = .2; m.Add(t); } b.Moments["gta-vi"] = m; foreach (Moment t in m) { t.GpuUse = 78; t.GpuMhz = 1690; t.CpuLimit = 1; t.Low = t.Fps * .68; t.Video = 5.1; t.Core = 97; t.CpuMhz = 2900 + 300 * Math.Sin(t.At / 150) + 40 * r.NextDouble(); t.FreeGb = 1.2 + r.NextDouble() * 2; } b.Played["gta-vi"] = new List<List<Moment>> { m }; List<Moment> bf = new List<Moment>(); for (int i = 0; i < 240; i++) { Moment t = new Moment(); t.At = 35 + i * 5; t.Fps = r.NextDouble() < .8 ? 59.6 + r.NextDouble() * .7 : 46 + r.NextDouble() * 13; t.Low = t.Fps * .8; t.GpuUse = 94; t.GpuMhz = 1050; t.GpuTemp = 74; t.CpuTemp = 90; t.CpuMhz = 2900; t.Video = 4.2; t.FreeGb = 2; t.Core = 80; bf.Add(t); } b.Played["battlefield-6"] = new List<List<Moment>> { bf }; b.Moments["battlefield-6"] = bf;
            string video = Lang.T("O agendador de vídeo do Windows encontrou um erro."); b.Failures.Add(Fell("2026-12-25 17:49:40", "driver", "", Lang.T("O driver da placa de vídeo caiu"), Lang.T("A placa parou de responder e o Windows reiniciou o driver. Por isso a tela pisca ou apaga, e o jogo costuma fechar. Frente Rubra fechou junto."), "battlefield-6", "Frente Rubra", Lang.T("Logo antes: CPU a 95 °C, placa a 85 °C e 1785 MHz, 1,2 GB de RAM livre, placa sem ajuste."))); b.Failures.Add(Fell("2026-12-25 17:30:13", "blue", "0x119", Lang.T("Tela azul"), video, null, null, null)); b.Failures.Add(Fell("2026-12-24 20:59:18", "game", "c0000409", Lang.T("Estrada de Sal fechou sozinho"), Lang.T("O próprio jogo detectou um erro grave e fechou."), "days-gone", "Estrada de Sal", null));
            foreach (string t in new string[] { "23 13:39:20", "20 12:40:00", "19 11:51:45", "17 11:59:39" }) b.Failures.Add(Fell("2026-12-" + t, "disk", "E:", Lang.T("O disco ") + "E:" + Lang.T(" travou e se desconectou"), Lang.T("O Windows mandou ele recomeçar antes de perder contato, e tirar o cabo não costuma deixar esse sinal. Pode ser o cabo, a porta USB ou a caixa do disco.") + " Vale Neon" + Lang.T(" fechou junto."), "gta-vi", "Vale Neon", null)); Failure asked = b.Failures.Find(delegate(Failure f) { return f.Kind == "disk"; }); asked.How = "ask"; asked.Title = Lang.T("O disco ") + "E:" + Lang.T(" saiu com ") + "Vale Neon" + Lang.T(" aberto"); asked.Text = Lang.T("Ele não travou antes. Se foi você que tirou, me diga e eu paro de contar.") + " Vale Neon" + Lang.T(" fechou junto."); b.Pulled = 6; foreach (string t in new string[] { "13 21:42:17", "12 22:52:36", "12 22:47:33", "12 22:42:44" }) b.Failures.Add(Fell("2026-12-" + t, "blue", "0x119", Lang.T("Tela azul"), video, null, null, null)); b.Failures.Add(Fell("2026-12-10 18:29:57", "black", "", Lang.T("Desligou ou travou sem aviso"), Lang.T("O Windows não teve tempo de registrar o motivo. Pode ser tela preta, falta de energia ou o botão de ligar segurado."), null, null, null));
            foreach (string[] v in new string[][] { new string[] { "driver", "598.12", "2026-12-03 23:40:00", Lang.T("Driver da NVIDIA 598.12") }, new string[] { "windows", "26100.4000", "2026-12-04 01:10:00", "Windows 26100.4000" }, new string[] { "steady", "1", "2026-12-25 17:55:00", Lang.T("Modo estabilidade ligado") } }) { Change x = new Change(); x.Kind = v[0]; x.Value = v[1]; x.Time = v[2]; x.Text = v[3]; b.Changes.Add(x); }
            for (int i = 7; i <= 25; i++) { Day x = new Day(); x.Seconds = 13000 + i % 4 * 1500; x.Warm = x.Seconds * (i == 25 ? .84 : .2); x.Hot = i == 25 ? 6100 : 0; x.Top = i == 25 ? 90 : 84; x.Heat = x.Seconds * (i >= 24 ? 84 : 80); x.Clock = x.Seconds * (i >= 24 ? 1614 : 2005); b.Usage.Days["2026-12-" + i.ToString("00")] = x; }
            b.Tests.Add(Imagined("gta-vi", "Vale Neon", null, "2026-12-25 16:40:00", 23.1, true, 4)); b.Tests.Add(Imagined("gta-vi", "Vale Neon", null, "2026-12-25 16:22:00", 25.4, true, 8)); b.Tests.Add(Imagined("battlefield-6", "Frente Rubra", "Online", "2026-12-24 21:05:00", 12.4, false, 3)); Learner.Notes n = new Learner.Notes(); for (int i = 0; i < 12; i++) n.Pairs.Add(.04 + i % 3 * .01); Learner.Judge(n); b.Learned["gta-vi"] = n; b.Forecast = new Forecast.State(); b.Forecast.Seconds = 7300; b.Forecast.Mine = 1.6; b.Forecast.Still = 1.9; b.Think(new DateTime(2026, 12, 25, 18, 0, 0)); return b;
        }

        /// What appears with the right button on the icon of the taskbar. It is not worth stopping the window for.
        static void Menu_(Application app)
        {
            try { System.Windows.Shell.JumpList l = new System.Windows.Shell.JumpList(); string exe = Assembly.GetExecutingAssembly().Location; foreach (string[] x in new string[][] { new string[] { "talk", Lang.T("Conversar") }, new string[] { "now", Lang.T("Ver o desempenho") }, new string[] { "controls", Lang.T("Controles e perfis") }, new string[] { "games", Lang.T("Abrir um jogo") }, new string[] { "tasks", Lang.T("Tarefas marcadas") } }) { System.Windows.Shell.JumpTask t = new System.Windows.Shell.JumpTask(); t.Title = x[1]; t.ApplicationPath = t.IconResourcePath = exe; t.Arguments = "--page=" + x[0]; l.JumpItems.Add(t); } System.Windows.Shell.JumpList.SetJumpList(app, l); l.Apply(); } catch (COMException) { } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { }
        }
        /// Windows shows a new window empty, in white, until the first picture of it is ready. So it is kept behind the curtain until that picture is on the screen, and both change places at once. Whatever happens, it is never hidden for long.
        static Action Behind_(Window w, Action then)
        {
            IntPtr h = IntPtr.Zero; bool told = false; Action reveal = delegate { if (told) return; told = true; int off = 0; if (h != IntPtr.Zero) DwmSetWindowAttribute(h, 13, ref off, 4); then(); }; DispatcherTimer late = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromSeconds(4) }; late.Tick += delegate { late.Stop(); reveal(); };
            w.SourceInitialized += delegate { h = new WindowInteropHelper(w).Handle; int on = 1; DwmSetWindowAttribute(h, 13, ref on, 4); late.Start(); }; int drawn = 0; EventHandler each = null; each = delegate { if (++drawn < 3) return; CompositionTarget.Rendering -= each; late.Stop(); reveal(); }; bool asked = false; return delegate { if (asked) return; asked = true; CompositionTarget.Rendering += each; };
        }
        public static int Run()
        {
            Link l; try { l = new Link("BoxBox", false); } catch (FileNotFoundException) { return 1; } // only the tray process opens the window
            System.Diagnostics.Process host; try { host = System.Diagnostics.Process.GetProcessById(l.Host); } catch (ArgumentException) { return 1; }
            System.Diagnostics.Stopwatch built = System.Diagnostics.Stopwatch.StartNew(); Stats then = l.Stats; Opening curtain = Opening.Wanted(then != null && then.Game != null, Senses.Filled, Opening.Past(Folder)) ? Opening.Start(Night, !SystemParameters.ClientAreaAnimation) : null; Action ready = delegate { if (curtain != null) curtain.Done(); };
            Application app = new Application(); Ui ui = null; bool failed = false;
            // When the graphics driver restarts, Windows refuses drawing calls for a moment. That must not close the window.
            app.DispatcherUnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e) { if (e.Exception is COMException) { e.Handled = true; return; } try { File.WriteAllText(System.IO.Path.Combine(Folder, "erro-da-janela.txt"), DateTime.Now + "\r\n" + e.Exception); } catch (IOException) { } catch (UnauthorizedAccessException) { } ready(); if (failed) return; failed = true; e.Handled = true; app.ShutdownMode = ShutdownMode.OnExplicitShutdown; try { if (ui != null) ui.Window.Hide(); Window oops = Oops(e.Exception.GetType().Name + ": " + e.Exception.Message, delegate { System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location); }); oops.Closed += delegate { app.Shutdown(); }; oops.Show(); } catch (Exception) { app.Shutdown(); } };
            ui = new Ui(l, false, null); app.ShutdownMode = ShutdownMode.OnMainWindowClose; app.MainWindow = ui.Window; bool seen = false; Action show = Behind_(ui.Window, ready); ui.Window.ContentRendered += delegate { show(); if (seen) return; seen = true; int took = (int)built.ElapsedMilliseconds; ThreadPool.QueueUserWorkItem(delegate { Opening.Learn(Folder, took); }); }; ui.Window.Closed += delegate { ready(); };
            host.EnableRaisingEvents = true; host.Exited += delegate { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); };
            Menu_(app); ui.Window.Show(); ui.Window.Activate(); app.Run(); return 0;
        }
    }
}
