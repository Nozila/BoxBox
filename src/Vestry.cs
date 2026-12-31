using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace BoxBox
{
    /// The page where the person signs in to Steam, drawn by the browser that is part of Windows. It opens with nothing of the person inside, never touches the browser they use,
    /// and what is typed in it goes only to Steam. When Steam says that somebody is in, the session is handed to Fare and the page and its folder are erased.
    sealed class Vestry : Window
    {
        [ComImport, Guid("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IWorld { [PreserveSig] int Invoke(int bad, IntPtr world); }
        [ComImport, Guid("6c4819f3-c9b7-4260-8127-c9f5bde7f68c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFrame { [PreserveSig] int Invoke(int bad, IntPtr frame); }
        [ComImport, Guid("5c4889f0-5ef6-4c5a-952c-d8f1b92d0574"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ITold { [PreserveSig] int Invoke(int bad, [MarshalAs(UnmanagedType.LPWStr)] string json); }
        sealed class World : IWorld { public Action<int, IntPtr> Do; public int Invoke(int bad, IntPtr w) { Do(bad, w); return 0; } } sealed class Frame_ : IFrame { public Action<int, IntPtr> Do; public int Invoke(int bad, IntPtr w) { Do(bad, w); return 0; } } sealed class Told_ : ITold { public Action<int, string> Do; public int Invoke(int bad, string s) { Do(bad, s); return 0; } }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Make([MarshalAs(UnmanagedType.I1)] bool one, int kind, [MarshalAs(UnmanagedType.LPWStr)] string folder, IntPtr options, IWorld done);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Seat(IntPtr me, IntPtr window, IFrame done); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Bounds(IntPtr me, Box b); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Out(IntPtr me, out IntPtr p); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Plain(IntPtr me);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Go(IntPtr me, [MarshalAs(UnmanagedType.LPWStr)] string url); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Tool(IntPtr me, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string with, ITold done);
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string f, IntPtr z, uint how); [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr m, string n);
        /// The library of the browser of Windows. null when this Windows does not have it.
        internal static string Engine()
        {
            foreach (Microsoft.Win32.RegistryHive h in new Microsoft.Win32.RegistryHive[] { Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryHive.CurrentUser }) try { using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.RegistryKey.OpenBaseKey(h, Microsoft.Win32.RegistryView.Registry32)) using (Microsoft.Win32.RegistryKey k = r.OpenSubKey(@"SOFTWARE\Microsoft\EdgeUpdate\ClientState\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}")) { string at = k == null ? null : k.GetValue("EBWebView") as string; string f = at == null ? null : Path.Combine(at, @"EBWebView\x64\EmbeddedBrowserWebView.dll"); if (f != null && File.Exists(f)) return f; } } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
            return null;
        }
        static string Home { get { return Fare.Site + "login/home/?goto="; } } const string Root = "BoxBox-steam-entrada"; readonly string Folder = Path.Combine(Path.GetTempPath(), Root + "-" + Guid.NewGuid().ToString("N").Substring(0, 8)); /* one for each time: what a fall left behind may still be held by the browser that stayed open, and must not stop the next sign in */
        readonly Action<string> done; readonly TextBlock where = new TextBlock(); readonly DispatcherTimer clock = new DispatcherTimer(); readonly List<object> alive = new List<object>(); /* Windows calls them later, so they must not be collected */ IntPtr frame, web; bool asked, over, ended; string why = ""; const double Head = 58;
        /// told: null when the person is in, or why not. "" when they closed the page.
        internal Vestry(Window owner, Action<string> told)
        {
            done = told; Owner = owner; Title = Lang.T("Entrar na Steam"); Width = 980; Height = 780; MinWidth = 520; MinHeight = 480; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false; Resources = owner.Resources; /* a window does not see the colors of its owner by itself */ FontFamily = owner.FontFamily; FontSize = owner.FontSize; SetResourceReference(BackgroundProperty, "Body"); SetResourceReference(ForegroundProperty, "Text"); StackPanel s = new StackPanel(); s.Margin = new Thickness(18, 9, 18, 0); TextBlock t = new TextBlock(); t.Text = Lang.T("Esta é a página da Steam. O Box Box não vê a sua senha nem o seu código."); t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(t); where.FontSize = 12.5; where.TextTrimming = TextTrimming.CharacterEllipsis; where.Text = Lang.T("Abrindo a página da Steam."); s.Children.Add(where); Content = s;
            clock.Interval = TimeSpan.FromSeconds(1); clock.Tick += delegate { Look(); }; SizeChanged += delegate { Fit(); }; Closing += delegate { Unseat_(); }; /* while its window still exists */ Closed += delegate { End(); };
        }
        /// null when the page is opening. Otherwise, why it cannot.
        internal string Begin()
        {
            string f = Engine(); if (f == null) return Lang.T("Este Windows não tem o WebView2, a peça da Microsoft que abre a página da Steam. Ele vem com o Microsoft Edge: atualize o Edge e tente de novo."); IntPtr m = LoadLibraryEx(f, IntPtr.Zero, 8), p = m == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(m, "CreateWebViewEnvironmentWithOptionsInternal"); if (p == IntPtr.Zero) return Lang.T("O WebView2 deste Windows não abriu.");
            Show(); Make make = (Make)Marshal.GetDelegateForFunctionPointer(p, typeof(Make)); World w = new World { Do = Made }; alive.Add(w); int bad = make(true, 0, Folder, IntPtr.Zero, w); if (bad != 0) { ended = true; Close(); return Lang.T("O WebView2 deste Windows não abriu."); } return null;
        }
        void Made(int bad, IntPtr world) { if (over) return; if (bad != 0 || world == IntPtr.Zero || !IsLoaded) { Broke(); return; } Frame_ f = new Frame_ { Do = Seated }; alive.Add(f); if (Fare.At<Seat>(world, 3)(world, new WindowInteropHelper(this).Handle, f) != 0) Broke(); }
        void Seated(int bad, IntPtr c) { if (over && bad == 0 && c != IntPtr.Zero) { Marshal.AddRef(c); Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { Fare.At<Plain>(c, 24)(c); Marshal.Release(c); })); return; } /* the window closed while the browser was opening */ if (bad != 0 || c == IntPtr.Zero || !IsLoaded) { Broke(); return; } frame = c; Marshal.AddRef(c); Fit(); if (Fare.At<Out>(c, 25)(c, out web) != 0 || web == IntPtr.Zero || Fare.At<Go>(web, 5)(web, Home) != 0) { Broke(); return; } clock.Start(); }
        void Broke() { over = true; why = Lang.T("O WebView2 deste Windows não abriu."); Leave_(); }
        /// The browser calls from inside itself. To close it right there takes the program down with it, so the call returns first and the window closes after.
        void Leave_() { clock.Stop(); Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { if (!ended) Close(); })); }
        void Fit() { if (frame == IntPtr.Zero) return; PresentationSource s = PresentationSource.FromVisual(this); FrameworkElement in_ = Content as FrameworkElement; if (s == null || s.CompositionTarget == null || in_ == null) return; System.Windows.Media.Matrix m = s.CompositionTarget.TransformToDevice; Box b; b.L = 0; b.T = (int)(Head * m.M22); b.R = (int)((in_.ActualWidth + 36) * m.M11); b.B = (int)((in_.ActualHeight + 9) * m.M22); Fare.At<Bounds>(frame, 6)(frame, b); }
        /// Only after the page left the door of Steam it is asked whether somebody is in, and only about the two sites of Steam.
        void Look()
        {
            if (web == IntPtr.Zero || over) return; IntPtr p; if (Fare.At<Out>(web, 4)(web, out p) != 0) return; string at = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); Uri u; if (!Uri.TryCreate(at, UriKind.Absolute, out u)) return; where.Text = u.Scheme == "https" ? u.Host : at; if (asked || u.Host != new Uri(Fare.Site).Host || u.AbsolutePath.StartsWith("/login")) return; asked = true;
            Told_ t = new Told_ { Do = Got }; alive.Add(t); if (Fare.At<Tool>(web, 36)(web, "Network.getCookies", "{\"urls\":[\"" + Fare.Site + "\",\"" + Fare.Door + "\"]}", t) != 0) asked = false;
        }
        internal static List<Fare.Bit> Bits(string json) { List<Fare.Bit> l = new List<Fare.Bit>(); foreach (object c in Ai.List(Ai.Get(Fare.Tree(json), "cookies"))) { string host = Ai.Str(c, "domain"); if (Fare.Hers(host) || host == new Uri(Fare.Site).Host) l.Add(new Fare.Bit { Name = Ai.Str(c, "name"), Value = Ai.Get(c, "value") as string, Host = host.TrimStart('.') }); } return l; }
        void Got(int bad, string json) { asked = false; if (over || bad != 0 || !Fare.Enter(Bits(json), DateTime.Now)) return; over = true; why = null; Leave_(); }
        void Unseat_() { over = true; clock.Stop(); IntPtr f = frame, w = web; frame = web = IntPtr.Zero; if (f == IntPtr.Zero) return; Fare.At<Plain>(f, 24)(f); if (w != IntPtr.Zero) Marshal.Release(w); Marshal.Release(f); }
        void End() { clock.Stop(); if (ended) return; ended = true; Unseat_(); DispatcherTimer t = new DispatcherTimer(); int tries = 0; t.Interval = TimeSpan.FromSeconds(2); t.Tick += delegate { if (Erase() || ++tries > 15) t.Stop(); }; t.Start(); /* the browser takes a moment to let the folder go */ done(why); }
        /// What stayed behind when the program fell in the middle of a sign in. A recent one may be in use by a window that is open.
        internal static bool Stale(DateTime made, DateTime now) { return Math.Abs((now - made).TotalHours) >= 1; }
        internal static void Sweep() { try { foreach (string f in Directory.GetDirectories(Path.GetTempPath(), Root + "*")) if (Stale(Directory.GetLastWriteTime(f), DateTime.Now)) Erase(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Nothing of the sign in stays outside the kept file.
        bool Erase() { return Erase(Folder); } static bool Erase(string at) { try { if (Directory.Exists(at)) Directory.Delete(at, true); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
    }
}
