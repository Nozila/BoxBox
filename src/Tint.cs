using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// How the screen should be in one game. Everything is done on the screen, after the picture is ready: the game is not touched and shows what it always showed.
    public sealed class ScreenLook
    {
        public int Gamma { get; set; } public int Bright { get; set; } public int Contrast { get; set; } // percent away from how the screen is, 0 = as it is
        public int Hdr { get; set; } public int Hz { get; set; } public int Fit { get; set; } // Hdr: 0 as it is, 1 on, 2 off; Hz: 0 as it is; Fit, what a smaller picture does: 0 as it is, 1 keeps the shape, 2 fills, 3 in the middle
        [System.Web.Script.Serialization.ScriptIgnore] public int Light { get; set; } [System.Web.Script.Serialization.ScriptIgnore] public int Power { get; set; } /* asked only by the rest, never kept with a game: brightness of the panel in percent, 0 as it is; and 1 + the mode of the board that was there, for it to be given back after a fall */ public int Vivid { get; set; } /* how much stronger or weaker the colors are, percent */ public const int MostVivid = 60; public const int MostGamma = 20, MostBright = 15, MostContrast = 15;
        static int In(int v, int most) { return Math.Max(-most, Math.Min(most, v)); }
        public void Repair() { Light = Power = 0; Gamma = In(Gamma, MostGamma); Bright = In(Bright, MostBright); Contrast = In(Contrast, MostContrast); Vivid = In(Vivid, MostVivid); if (Hdr < 0 || Hdr > 2) Hdr = 0; if (Hz < 24 || Hz > 1000) Hz = 0; if (Fit < 0 || Fit > 3) Fit = 0; }
        public bool Curved { get { return Gamma != 0 || Bright != 0 || Contrast != 0; } } public bool Empty { get { return !Curved && Vivid == 0 && Hdr == 0 && Hz == 0 && Fit == 0 && Light == 0 && Power == 0; } }
        /// From 0 to 1, black to white. Black stays black, white never passes white and the order never changes, so nothing hidden becomes visible: only the balance of the tones moves, as with the buttons of the screen itself.
        public double Tone(double x) { x = Math.Max(0, Math.Min(1, x)); double y = Math.Pow(x, 1 / (1 + Gamma / 100.0)); double k = Contrast / 100.0; y += k * (y * y * (3 - 2 * y) - y); return Math.Max(0, Math.Min(1, y * (1 + Bright / 100.0))); }
        /// The table Windows multiplies each color by, five by five. A gray stays the same gray and the light of each color is kept: only the distance to the gray changes.
        internal static float[] Mix(int vivid) { double s = 1 + vivid / 100.0; double[] light = { .2126, .7152, .0722 }; float[] m = new float[25]; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) m[i * 5 + j] = (float)((1 - s) * light[i] + (i == j ? s : 0)); m[18] = m[24] = 1; return m; }
        /// Over what the screen already had, so that a calibration and the warm tone go on.
        public ushort[] Over(ushort[] was) { ushort[] r = new ushort[768]; for (int c = 0; c < 3; c++) for (int i = 0; i < 256; i++) { double at = Tone(i / 255.0) * 255; int a = (int)at, b = Math.Min(255, a + 1); r[c * 256 + i] = (ushort)Math.Round(was[c * 256 + a] + (was[c * 256 + b] - was[c * 256 + a]) * (at - a)); } return r; }
    }

    /// What Windows lets be read and changed on one screen. The tests put another in its place.
    interface IScreens { int Light(string screen); bool Light(string screen, int percent); string At(IntPtr window); ushort[] Curve(string screen); bool Curve(string screen, ushort[] c); int Hdr(string screen); bool Hdr(string screen, bool on); int Hz(string screen); bool Hz(string screen, int hz); int Fit(string screen); bool Fit(string screen, int how); bool Vivid(int percent, int left); /* left: what a run that ended badly may have left there; on every screen at once: Windows has no other way. False when it refused, or when somebody else is already changing the colors */ }

    /// Puts a screen the way a game asked and back the way it was: on leaving the game, on closing the program and, because what was there is written to the disk first, on the next start after a power cut.
    sealed class Easel_ : IDisposable
    {
        public sealed class Was { public string Screen { get; set; } public string Curve { get; set; } public int Hdr { get; set; } public int Hz { get; set; } public int Fit { get; set; } public int Vivid { get; set; } public int Light { get; set; } public int Power { get; set; } }
        /// The mode of the board from before a rest that ended badly; -1 when nothing is owed.
        public int Owed = -1; /* what was left was of the rest, and not of a game */ public bool Rested; readonly IScreens screens; readonly string file; readonly object gate = new object(); Was was; ushort[] first, mine; ScreenLook look; bool shown, tinted, refused; public string Problem { get; private set; } public bool On { get { return was != null; } }
        public Easel_(IScreens s, string file) { screens = s; this.file = file; }
        static string Pack(ushort[] c) { if (c == null) return null; byte[] b = new byte[c.Length * 2]; Buffer.BlockCopy(c, 0, b, 0, b.Length); return Convert.ToBase64String(b); }
        static ushort[] Open(string s) { if (string.IsNullOrEmpty(s)) return null; try { byte[] b = Convert.FromBase64String(s); if (b.Length != 1536) return null; ushort[] c = new ushort[768]; Buffer.BlockCopy(b, 0, c, 0, b.Length); return c; } catch (FormatException) { return null; } }
        bool Write() { return Store.Write(file, Store.Js().Serialize(was)); }
        static bool Same(ushort[] a, ushort[] b) { if (a == null || b == null) return a == b; for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] - b[i]) > 256) return false; return true; } // some drivers keep only the higher bits
        /// Called at each reading. want: null or empty without a game. front: the colors are only there with the game in front; the rest stays until it closes, because changing it makes the screen blink.
        public void Tick(ScreenLook want, IntPtr window, bool front)
        {
            lock (gate)
            {
                if (want == null || want.Empty) { Back(); return; } if (was == null) { if (!front) return; Begin(want, window); if (was == null) return; } else if (!Same(want, look)) Turn(want);
                bool own = look.Curved || look.Vivid != 0, hdr = own && front && screens.Hdr(was.Screen) == 1, curve = look.Curved && front && !hdr; if (curve && first != null) { ushort[] now = screens.Curve(was.Screen); if (!shown || Same(now, first)) { mine = look.Over(first); screens.Curve(was.Screen, mine); shown = true; } } else if (shown) { screens.Curve(was.Screen, first); shown = false; } // Windows forgets the curve when the resolution changes; if another program put its own, it is left alone
                bool strong = look.Vivid != 0 && front && !hdr; if (strong && !tinted && !refused) { if (screens.Vivid(look.Vivid, 0)) tinted = true; else { refused = true; Problem = Lang.T("O Windows não deixou mudar a força das cores. O filtro de cor do Windows ou a Lupa podem estar ligados."); } } else if (!strong) Plain_();
                Problem = hdr ? Lang.T("Com o HDR ligado o Windows não garante cor e brilho, então deixei como estava.") : Problem;
            }
        }
        void Plain_() { if (tinted) screens.Vivid(0, 0); tinted = false; }
        static readonly int[] Shapes = { 0, 4, 3, 2 }; // the numbers of Windows: shape kept, stretched, centered
        static bool Same(ScreenLook a, ScreenLook b) { return a.Gamma == b.Gamma && a.Bright == b.Bright && a.Contrast == b.Contrast && a.Vivid == b.Vivid && a.Hdr == b.Hdr && a.Hz == b.Hz && a.Fit == b.Fit && a.Light == b.Light; }
        static ScreenLook Copy(ScreenLook a) { return new ScreenLook { Gamma = a.Gamma, Bright = a.Bright, Contrast = a.Contrast, Vivid = a.Vivid, Hdr = a.Hdr, Hz = a.Hz, Fit = a.Fit, Light = a.Light, Power = a.Power }; }
        void Begin(ScreenLook want, IntPtr window)
        {
            string s = screens.At(window); if (s == null) return; was = new Was { Screen = s, Hdr = screens.Hdr(s), Hz = screens.Hz(s), Fit = screens.Fit(s), Vivid = want.Vivid, Light = want.Light > 0 ? screens.Light(s) : -1, Power = want.Power }; first = screens.Curve(s); was.Curve = Pack(first); if (!Write()) { was = null; first = null; Problem = Lang.T("Não consegui guardar como a tela estava, então não mudei nada."); return; } look = new ScreenLook(); Problem = null; Turn(want);
        }
        void Turn(ScreenLook want)
        {
            Problem = null; string s = was.Screen; refused = false; if (want.Vivid != look.Vivid) { Plain_(); if (was.Vivid != want.Vivid) { was.Vivid = want.Vivid; Write(); } } if (want.Hdr != look.Hdr) { int to = want.Hdr == 0 ? was.Hdr : want.Hdr == 1 ? 1 : 0; if (was.Hdr < 0) Problem = Lang.T("Esta tela não tem HDR."); else if (screens.Hdr(s) != to && !screens.Hdr(s, to == 1)) Problem = Lang.T("O Windows não deixou mudar o HDR."); }
            if (want.Hz != look.Hz) { int to = want.Hz == 0 ? was.Hz : want.Hz; if (to > 0 && screens.Hz(s) != to && !screens.Hz(s, to)) Problem = Lang.T("A tela não aceitou ") + to + " Hz."; } if (want.Fit != look.Fit) { int to = want.Fit == 0 ? was.Fit : Shapes[want.Fit]; if (to > 0 && screens.Fit(s) != to && !screens.Fit(s, to)) Problem = Lang.T("O driver não aceitou mudar a escala da tela."); } if (want.Light != look.Light) { if (was.Light <= 0 && want.Light > 0 && look.Light == 0) { was.Light = screens.Light(s); Write(); } int to = want.Light == 0 ? was.Light : Math.Min(want.Light, was.Light); if (was.Light > 0 && to > 0) screens.Light(s, to); } if (shown) { screens.Curve(s, first); shown = false; } look = Copy(want);
        }
        /// The warm tone changed while a game has its own colors: the new tone becomes what they go over. False when nobody is using the screen.
        public bool Under(ushort[] tone) { lock (gate) { if (was == null || first == null) return false; first = tone; was.Curve = Pack(tone); Write(); shown = false; if (!look.Curved) screens.Curve(was.Screen, first); return true; } }
        public void Back() { lock (gate) { if (was == null) return; Plain_(); refused = false; Return(was, look, shown ? first : null); was = null; first = mine = null; shown = false; Problem = null; try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
        void Return(Was w, ScreenLook used, ushort[] curve) { if (used == null || used.Light != 0) if (w.Light > 0) screens.Light(w.Screen, w.Light); if (used == null) { Rested = w.Light > 0 || w.Power > 0; if (w.Power > 0) Owed = w.Power - 1; } if (used == null || used.Fit != 0) if (w.Fit > 0 && screens.Fit(w.Screen) != w.Fit) screens.Fit(w.Screen, w.Fit); if (used == null || used.Hz != 0) if (w.Hz > 0 && screens.Hz(w.Screen) != w.Hz) screens.Hz(w.Screen, w.Hz); if (used == null || used.Hdr != 0) if (w.Hdr >= 0 && screens.Hdr(w.Screen) != w.Hdr) screens.Hdr(w.Screen, w.Hdr == 1); if (curve != null) screens.Curve(w.Screen, curve); }
        /// The program or the computer went off with a game open. True when something had to be put back.
        public bool Recover()
        {
            lock (gate) { if (!File.Exists(file)) return false; Was w = null; try { w = Store.Js().Deserialize<Was>(File.ReadAllText(file)); } catch (IOException) { return false; } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { return false; } if (w != null && !string.IsNullOrEmpty(w.Screen)) { Return(w, null, Open(w.Curve)); if (w.Vivid != 0) screens.Vivid(0, w.Vivid); } try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } return w != null; }
        }
        public void Dispose() { Back(); }
    }

    /// The real screens, through what Windows documents. Changes of rate and of scale are asked for without being saved, so a restart alone already undoes them.
    sealed class Screens_ : IScreens
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public int Size, L, T, R, B, l, t, r, b, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; } [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr w, int how); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref Info i);
        [DllImport("gdi32", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string device, string port, IntPtr mode); [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc); [DllImport("gdi32")] static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] r); [DllImport("gdi32")] static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] r);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Mode { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; public short Spec, Driver, Size, Extra; public int Fields, X, Y, Turn, Fixed; public short Color, Duplex, YRes, Option, Collate; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short Pixels; public int Bits, W, H, Flags, Hz, A, B, C, D, E, F, G, I; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string d, int n, ref Mode m); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string d, ref Mode m, IntPtr w, int how, IntPtr p);
        [DllImport("user32")] static extern int GetDisplayConfigBufferSizes(int flags, out int paths, out int modes); [DllImport("user32")] static extern int QueryDisplayConfig(int flags, ref int paths, [Out] byte[] p, ref int modes, [Out] byte[] m, IntPtr t); [DllImport("user32")] static extern int SetDisplayConfig(int paths, byte[] p, int modes, byte[] m, int flags); [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(byte[] b); [DllImport("user32")] static extern int DisplayConfigSetDeviceInfo(byte[] b);
        [DllImport("Magnification")] static extern bool MagInitialize(); [DllImport("Magnification")] static extern bool MagGetFullscreenColorEffect([Out] float[] m); [DllImport("Magnification")] static extern bool MagSetFullscreenColorEffect(float[] m); bool lens; float[] put;
        /// The same way Windows makes its own color filters. A filter that is already there, for who needs it to see, is never replaced.
        public bool Vivid(int percent, int left)
        {
            try { if (!lens && !(lens = MagInitialize())) return false; float[] now = new float[25], plain = ScreenLook.Mix(0), want = ScreenLook.Mix(percent); if (!MagGetFullscreenColorEffect(now)) return false; if (!Near(now, plain) && (put == null || !Near(now, put)) && (left == 0 || !Near(now, ScreenLook.Mix(left)))) return false; if (!MagSetFullscreenColorEffect(want)) return false; put = percent == 0 ? null : want; return true; } catch (DllNotFoundException) { return false; } catch (EntryPointNotFoundException) { return false; }
        }
        static bool Near(float[] a, float[] b) { for (int i = 0; i < 25; i++) if (Math.Abs(a[i] - b[i]) > .01f) return false; return true; }
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); public static IntPtr Front() { return GetForegroundWindow(); }
        const int Path_ = 72, Mode_ = 64;
        public string At(IntPtr window) { Info i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); return GetMonitorInfo(MonitorFromWindow(window, window == IntPtr.Zero ? 1 : 2), ref i) ? i.Name : null; }
        static T With<T>(string s, Func<IntPtr, T> f, T none) { IntPtr dc = CreateDC("DISPLAY", s, null, IntPtr.Zero); if (dc == IntPtr.Zero) return none; try { return f(dc); } finally { DeleteDC(dc); } }
        public int Light(string s) { return Switches.Light; } public bool Light(string s, int percent) { return Switches.Lit(percent); } // only the panel of a notebook has it, whichever screen is the main one
        public ushort[] Curve(string s) { return With<ushort[]>(s, delegate(IntPtr dc) { ushort[] r = new ushort[768]; return GetDeviceGammaRamp(dc, r) ? r : null; }, null); } public bool Curve(string s, ushort[] c) { return c != null && With<bool>(s, delegate(IntPtr dc) { return SetDeviceGammaRamp(dc, c); }, false); }
        static Mode Fresh() { Mode m = new Mode(); m.Size = (short)Marshal.SizeOf(typeof(Mode)); return m; }
        public int Hz(string s) { Mode m = Fresh(); return EnumDisplaySettings(s, -1, ref m) ? m.Hz : 0; }
        public static List<int> Rates(string s) { List<int> l = new List<int>(); Mode now = Fresh(), m = Fresh(); if (!EnumDisplaySettings(s, -1, ref now)) return l; for (int i = 0; EnumDisplaySettings(s, i, ref m); i++) if (m.W == now.W && m.H == now.H && m.Bits == now.Bits && m.Hz > 1 && !l.Contains(m.Hz)) l.Add(m.Hz); l.Sort(); return l; }
        public bool Hz(string s, int hz) { if (!Rates(s).Contains(hz)) return false; Mode m = Fresh(); if (!EnumDisplaySettings(s, -1, ref m)) return false; m.Hz = hz; m.Fields = 0x400000; return ChangeDisplaySettingsEx(s, ref m, IntPtr.Zero, 2, IntPtr.Zero) == 0 && ChangeDisplaySettingsEx(s, ref m, IntPtr.Zero, 0, IntPtr.Zero) == 0; }
        /// The place of this screen among the ones in use; -1 when it is not there.
        static int Find(string s, out byte[] p, out int np, out byte[] m, out int nm)
        {
            p = m = null; np = nm = 0; for (int again = 0; again < 3; again++) { if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return -1; p = new byte[np * Path_]; m = new byte[nm * Mode_]; int r = QueryDisplayConfig(2, ref np, p, ref nm, m, IntPtr.Zero); if (r == 122) continue; if (r != 0) return -1; break; }
            for (int i = 0; i < np; i++) { byte[] b = Ask(1, 84, p, i * Path_); if (DisplayConfigGetDeviceInfo(b) == 0 && System.Text.Encoding.Unicode.GetString(b, 20, 64).Split('\0')[0] == s) return i; } return -1;
        }
        /// A question starts with what is asked, its size and which screen: the eight bytes of the chip and the number.
        static byte[] Ask(int what, int size, byte[] p, int from) { byte[] b = new byte[size]; BitConverter.GetBytes(what).CopyTo(b, 0); BitConverter.GetBytes(size).CopyTo(b, 4); Buffer.BlockCopy(p, from, b, 8, 12); return b; }
        /// 1 on, 0 off, -1 when the screen does not have it.
        public int Hdr(string s) { byte[] p, m, b; int np, nm, i = Find(s, out p, out np, out m, out nm); if (i < 0) return -1; int at = i * Path_ + 20; b = Ask(15, 36, p, at); if (DisplayConfigGetDeviceInfo(b) == 0) { int v = BitConverter.ToInt32(b, 20); return (v & 16) == 0 ? -1 : BitConverter.ToInt32(b, 32) == 2 ? 1 : 0; } b = Ask(9, 32, p, at); if (DisplayConfigGetDeviceInfo(b) != 0) return -1; int w = BitConverter.ToInt32(b, 20); return (w & 1) == 0 || (w & 8) != 0 ? -1 : (w & 2) != 0 ? 1 : 0; }
        public bool Hdr(string s, bool on) { byte[] p, m, b; int np, nm, i = Find(s, out p, out np, out m, out nm); if (i < 0) return false; int at = i * Path_ + 20; b = Ask(16, 24, p, at); b[20] = (byte)(on ? 1 : 0); if (DisplayConfigSetDeviceInfo(b) == 0) return true; b = Ask(10, 24, p, at); b[20] = (byte)(on ? 1 : 0); return DisplayConfigSetDeviceInfo(b) == 0; } // the first is the one of Windows 11 24H2, the second the one from before
        /// How bright Windows draws the white of ordinary programs in a screen in HDR: 1000 is 80 nits. 0 when it does not say.
        public int White(string s) { byte[] p, m, b; int np, nm, i = Find(s, out p, out np, out m, out nm); if (i < 0) return 0; b = Ask(11, 24, p, i * Path_ + 20); return DisplayConfigGetDeviceInfo(b) == 0 ? BitConverter.ToInt32(b, 20) : 0; }
        public int Fit(string s) { byte[] p, m; int np, nm, i = Find(s, out p, out np, out m, out nm); return i < 0 ? 0 : BitConverter.ToInt32(p, i * Path_ + 44); }
        public bool Fit(string s, int how) { byte[] p, m; int np, nm, i = Find(s, out p, out np, out m, out nm); if (i < 0 || how < 1) return false; BitConverter.GetBytes(how).CopyTo(p, i * Path_ + 44); return SetDisplayConfig(np, p, nm, m, 0x80 | 0x20 | 0x400) == 0; } // applied, not saved
    }

    /// The window: the screen and the energy of the card in one game.
    sealed partial class Ui
    {
        readonly List<Action> lookShow = new List<Action>(); List<int> lookHz = new List<int>(); int lookHdr = -1; bool lookRead;
        ScreenLook Look_ { get { GameProfile p = config.Game(game); return p == null || p.Look == null ? new ScreenLook() : p.Look; } }
        void Look_Set(Action<ScreenLook> a) { if (game == null) return; config.Remember(game, Of(game).Name); GameProfile p = config.Game(game); if (p.Look == null) p.Look = new ScreenLook(); a(p.Look); p.Look.Repair(); if (p.Look.Empty) p.Look = null; }
        void WireLook()
        {
            StackPanel to = Get<StackPanel>("LookArea"); TextBlock head = new TextBlock(); head.Style = (Style)Window.Resources["Head"]; head.Text = Lang.T("Tela e energia neste jogo"); to.Children.Add(head); Pair_(to); rows = lookShow; first = true; after = delegate(bool all) { Changed(false); Look__(); };
            Box(Lang.T("Cor e brilho"), Line(Lang.T("Gama"), Lang.T("Clareia ou escurece os tons do meio. O preto continua preto."), Slide(-ScreenLook.MostGamma, ScreenLook.MostGamma, 2, "%", delegate { return Look_.Gamma; }, delegate(int v) { Look_Set(delegate(ScreenLook l) { l.Gamma = v; }); }, Lang.T("Original"))), Line(Lang.T("Contraste"), null, Slide(-ScreenLook.MostContrast, ScreenLook.MostContrast, 1, "%", delegate { return Look_.Contrast; }, delegate(int v) { Look_Set(delegate(ScreenLook l) { l.Contrast = v; }); }, Lang.T("Original"))), Line(Lang.T("Luz da imagem"), null, Slide(-ScreenLook.MostBright, ScreenLook.MostBright, 1, "%", delegate { return Look_.Bright; }, delegate(int v) { Look_Set(delegate(ScreenLook l) { l.Bright = v; }); }, Lang.T("Original"))), Line(Lang.T("Força das cores"), "!" + Lang.T("Mais viva ou mais apagada. Vale em todas as telas enquanto o jogo está na frente. Em tela cheia exclusiva pode não aparecer; use janela sem bordas."), Slide(-ScreenLook.MostVivid, ScreenLook.MostVivid, 5, "%", delegate { return Look_.Vivid; }, delegate(int v) { Look_Set(delegate(ScreenLook l) { l.Vivid = v; }); }, Lang.T("Original"))));
            TextBlock how = Small(Lang.T("Mexe só na tela, com o jogo na frente, e volta sozinho ao sair, mesmo depois de uma queda de energia. A força das cores usa o recurso do próprio Windows, não o Digital Vibrance da NVIDIA. Se o jogo perder fluidez, volte ela para Original.")); how.Margin = new Thickness(0, 11, 0, 11); StackPanel card = (StackPanel)((Border)pair[0].Children[0]).Child; card.Children.Add(Rule()); card.Children.Add(how);
            ComboBox rate = new ComboBox(); rate.Width = 190; lookShow.Add(delegate { rate.Items.Clear(); rate.Items.Add(Lang.T("Como está")); foreach (int h in lookHz) rate.Items.Add(h + " Hz"); rate.SelectedIndex = Look_.Hz == 0 ? 0 : 1 + lookHz.IndexOf(Look_.Hz); }); rate.SelectionChanged += delegate { int i = rate.SelectedIndex; if (loading || i < 0) return; Look_Set(delegate(ScreenLook l) { l.Hz = i == 0 ? 0 : lookHz[i - 1]; }); Changed(false); };
            FrameworkElement hdr = Below_("HDR", Line("HDR", Lang.T("Liga ou desliga pelo Windows ao abrir. A tela pisca na troca."), null), Steps_(new string[] { Lang.T("Como está"), Lang.T("Ligado"), Lang.T("Desligado") }, new string[] { Lang.T("Não mexe"), Lang.T("Liga ao abrir"), Lang.T("Desliga ao abrir") }, delegate { return Look_.Hdr; }, delegate(int v) { Look_Set(delegate(ScreenLook l) { l.Hdr = v; }); })); lookShow.Add(delegate { hdr.Visibility = If(example || lookHdr >= 0); });
            Box(Lang.T("Tela"), Line(Lang.T("Taxa de atualização"), null, rate), hdr, Line(Lang.T("Escala da imagem"), Lang.T("O que acontece quando o jogo usa uma resolução menor que a da tela."), Options(new string[] { Lang.T("Como está"), Lang.T("Manter a proporção"), Lang.T("Encher a tela"), Lang.T("No meio, sem escala") }, delegate { return Look_.Fit; }, delegate(int v) { Look_Set(delegate(ScreenLook l) { l.Fit = v; }); })));
            string[] levels = new string[Hud.Levels.Length + 1]; levels[0] = Lang.T("Como nos outros"); Hud.Levels.CopyTo(levels, 1); Box(Lang.T("Painel sobre o jogo"), Line(Lang.T("O que aparece"), Lang.T("Vale só neste jogo. O atalho de trocar o modelo também passa a valer só nele."), Options(levels, delegate { GameProfile p = config.Game(game); return p == null ? 0 : p.Panel; }, delegate(int v) { if (game == null) return; config.Remember(game, Of(game).Name); config.Game(game).Panel = v; })));
            StackPanel was = board; FrameworkElement watts = Line(Lang.T("Limite de energia"), "!" + Lang.T("Em Original vale o limite geral, de Computador, Desempenho."), Slide(40, 100, 5, "%", delegate { GameProfile p = config.Game(game); return p == null || p.Watts == 0 ? 100 : p.Watts; }, delegate(int v) { if (game == null) return; config.Remember(game, Of(game).Name); config.Game(game).Watts = v >= 100 ? 0 : v; })); int less = filled[1] < filled[0] - .1 ? 1 : 0; Box(Lang.T("Energia da placa"), watts); UIElement power = pair[less].Children[pair[less].Children.Count - 1]; lookShow.Add(delegate { power.Visibility = If(!noNvidia && (example || span.Watts > 0)); bool open = example || Setup.Extras && !config.Steady; watts.IsEnabled = open; watts.Opacity = open ? 1 : .5; }); board = was; Pair_(null);
        }
        void Look__() { bool was = loading; loading = true; try { foreach (Action a in lookShow) a(); } finally { loading = was; } }
        /// With the game chosen on the page. What the screen accepts is read once, away from the window.
        void LookShow(GameInfo g)
        {
            Get<StackPanel>("LookArea").Visibility = If(g.Path != null || example); if (example) lookHz = new List<int> { 60, 144 }; else if (!lookRead) { lookRead = true; Behind_(delegate { Screens_ s = new Screens_(); string at = s.At(IntPtr.Zero); int h = at == null ? -1 : s.Hdr(at); List<int> l = at == null ? new List<int>() : Screens_.Rates(at); Window.Dispatcher.BeginInvoke(new Action(delegate { lookHdr = h; lookHz = l; Look__(); })); }, delegate(string say) { lookRead = false; Fail_(say + Lang.T(" Não consegui ler o que a tela aceita. Tento de novo ao abrir outro jogo.")); }); GpuMore_(); } Look__();
        }
    }
}
