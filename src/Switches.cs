using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// A set of choices with a name: energy, fans, graphics chip and overlay, put in force together.
    public sealed class Preset
    {
        public string Name { get; set; } public int Key { get; set; } public int PowerMode { get; set; } public int FanMode { get; set; } public int Ceiling { get; set; } public bool GameMode { get; set; } public bool GpuTune { get; set; } public int GpuOffset { get; set; } public int GpuMemory { get; set; } public int GpuWatts { get; set; } public int GpuWarm { get; set; } public int Overlay { get; set; } public bool Light { get; set; } public string Effect { get; set; } public int Level { get; set; } public string Curve { get; set; } public string Fans { get; set; } public Dictionary<string, int> Card { get; set; } public CpuSetup Cpu { get; set; } /* null in profiles from before it existed: then it is left alone */ public string Part { get; set; } // "card": only the graphics card, the rest stays as it is
        public const int Most = 8;
        public static Preset Of(Config c, string name) { Preset p = new Preset(); p.Name = name; p.PowerMode = c.PowerMode; p.FanMode = c.FanMode; p.Ceiling = c.Ceiling; p.GameMode = c.GameMode; p.GpuTune = c.GpuTune; p.GpuOffset = c.GpuOffset; p.GpuMemory = c.GpuMemory; p.GpuWatts = c.GpuWatts; p.GpuWarm = c.GpuWarm; p.Overlay = c.Overlay; p.Light = c.On; p.Effect = c.Effect; p.Level = c.Level; p.Curve = c.GpuCurve ?? ""; p.Fans = c.GpuFans ?? ""; p.Card = new Dictionary<string, int>(c.CardSet ?? new Dictionary<string, int>()); p.Cpu = (c.Cpu ?? new CpuSetup()).Copy(); return p; } public static Preset Of(Config c, string name, bool card) { Preset p = Of(c, name); if (card) p.Part = "card"; return p; } internal bool OnlyCard { get { return Part == "card"; } }
        /// A value that already failed on this chip does not come back with an old profile, and a changed one is on trial again.
        public void Use(Config c) { if (c.GpuOffset != GpuOffset) { c.GpuClean = 0; c.GpuBefore = c.GpuAfter = 0; } if (!OnlyCard) { c.PowerMode = PowerMode; c.FanMode = FanMode; c.Ceiling = Ceiling; c.GameMode = GameMode; c.Overlay = Overlay; c.On = Light; c.Effect = Effect; c.Level = Level; if (Cpu != null) c.Cpu = Cpu.Copy(); } c.GpuTune = GpuTune; c.GpuOffset = GpuOffset; c.GpuMemory = GpuMemory; c.GpuWatts = GpuWatts; c.GpuWarm = GpuWarm; if (Curve != null) c.GpuCurve = Curve; if (Fans != null) c.GpuFans = Fans; if (Card != null) c.CardSet = new Dictionary<string, int>(Card); c.Repair(); }
        public bool Same(Config c) { return (OnlyCard || PowerMode == c.PowerMode && FanMode == c.FanMode && Ceiling == c.Ceiling && GameMode == c.GameMode && Overlay == c.Overlay && Light == c.On && Effect == c.Effect && Level == c.Level && (Cpu == null || Cpu.Same(c.Cpu))) && GpuTune == c.GpuTune && GpuOffset == c.GpuOffset && GpuMemory == c.GpuMemory && GpuWatts == c.GpuWatts && GpuWarm == c.GpuWarm && (Curve == null || Curve == (c.GpuCurve ?? "")) && (Card == null || CardKeeper.Sign(Card, "") == CardKeeper.Sign(c.CardSet, "")) && (Fans == null || Fans == (c.GpuFans ?? "")); }
        static string Megahertz(int v) { return v == 0 ? Lang.T("original") : "+" + v + " MHz"; } static string Onward(string name, string from, string to) { return name + " " + from + " → " + to; }
        /// What would change if it were used now, to be read before the click.
        public List<string> Changes(Config c)
        {
            List<string> l = new List<string>(); string off = Lang.T("desligado"), on = Lang.T("ligado"); int was = c.GpuTune ? c.GpuOffset : 0, to = GpuTune ? GpuOffset : 0; if (was != to) l.Add(Onward("undervolt", Megahertz(was), Megahertz(to))); if (GpuMemory != c.GpuMemory) l.Add(Onward(Lang.T("memória da placa"), Megahertz(c.GpuMemory), Megahertz(GpuMemory))); if (GpuWatts != c.GpuWatts) l.Add(Onward(Lang.T("limite de energia"), (c.GpuWatts == 0 ? 100 : c.GpuWatts) + "%", (GpuWatts == 0 ? 100 : GpuWatts) + "%")); if (GpuWarm != c.GpuWarm) l.Add(Onward(Lang.T("limite de temperatura"), c.GpuWarm == 0 ? Lang.T("original") : c.GpuWarm + " °C", GpuWarm == 0 ? Lang.T("original") : GpuWarm + " °C"));
            if (Curve != null && Curve != (c.GpuCurve ?? "")) l.Add(Curve == "" ? Lang.T("sai a curva de voltagem") : Lang.T("outra curva de voltagem")); if (Fans != null && Fans != (c.GpuFans ?? "")) l.Add(Fans == "" ? Lang.T("ventoinhas da placa no automático") : Lang.T("outra curva nas ventoinhas da placa"));
            if (Card != null) { Dictionary<string, int> now = c.CardSet ?? new Dictionary<string, int>(); List<string> ids = new List<string>(Card.Keys); foreach (string k in now.Keys) if (!ids.Contains(k)) ids.Add(k); foreach (string id in ids) { int a, b; bool had = now.TryGetValue(id, out a), has = Card.TryGetValue(id, out b); if (had != has || a != b) l.Add(Onward(Ui.DialName(id).ToLower(Lang.Culture), had ? a.ToString() : Lang.T("original"), has ? b.ToString() : Lang.T("original"))); } }
            if (OnlyCard) return l; if (PowerMode != c.PowerMode) l.Add(Lang.T("modo de energia")); if (FanMode != c.FanMode) l.Add(Lang.T("ventoinhas")); if (Ceiling != c.Ceiling) l.Add(Onward(Lang.T("temperatura máxima"), c.Ceiling + " °C", Ceiling + " °C")); if (GameMode != c.GameMode) l.Add(Onward(Lang.T("Modo Jogo"), c.GameMode ? on : off, GameMode ? on : off)); if (Cpu != null && !Cpu.Same(c.Cpu)) l.Add(Lang.T("processador nos jogos")); if (Overlay != c.Overlay) l.Add("overlay"); if (Light != c.On || Effect != c.Effect || Level != c.Level) l.Add(Lang.T("luz do teclado")); return l;
        }
        public static Preset Find(Config c, string name) { string n = Talk.Plain(name ?? "").Trim(); return n == "" ? null : c.Presets.Find(delegate(Preset p) { return Talk.Plain(p.Name) == n; }); }
        /// Off the plug it puts the chosen profile in force, and back on it returns to how things were. True when something changed.
        public static bool Plug(Config c, bool plugged)
        {
            if (!plugged) { Preset p = Find(c, c.OnBattery); if (p == null || c.Before != null) return false; c.Before = Of(c, ""); p.Use(c); return true; } if (c.Before == null) return false; Preset was = c.Before; c.Before = null; Preset away = Find(c, c.OnBattery); if (away != null && !away.Same(c)) return true; was.Use(c); return true; // whoever changed something by hand meanwhile keeps it
        }
    }
    /// A key that says a sentence to the assistant, as if it had been typed.
    public sealed class Combo { public int Key { get; set; } public string Text { get; set; } }

    /// The shortcuts that work anywhere, each with what it does.
    sealed class Chords : NativeWindow, IDisposable
    {
        [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint with, uint key); [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id); readonly List<Action> acts = new List<Action>(); string now = "";
        public Chords() { CreateParams p = new CreateParams(); p.Parent = new IntPtr(-3); CreateHandle(p); }
        /// Answers with the ones another program already has, or null.
        public string Listen(List<KeyValuePair<int, Action>> l)
        {
            l = l.FindAll(delegate(KeyValuePair<int, Action> x) { return x.Key != 0; }); string sign = string.Join(",", l.ConvertAll<string>(delegate(KeyValuePair<int, Action> x) { return x.Key.ToString(); }).ToArray()); bool same = sign == now; if (!same) for (int i = 0; i < acts.Count; i++) UnregisterHotKey(Handle, i + 1); acts.Clear(); foreach (KeyValuePair<int, Action> x in l) acts.Add(x.Value); if (same) return null; now = sign; string taken = null; for (int i = 0; i < l.Count; i++) if (!RegisterHotKey(Handle, i + 1, (uint)(l[i].Key >> 8) | 0x4000, (uint)(l[i].Key & 255))) taken = (taken == null ? "" : taken + Lang.T(" e ")) + Hud.Say(l[i].Key); return taken;
        }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) { int i = m.WParam.ToInt32() - 1; if (i >= 0 && i < acts.Count) acts[i](); return; } base.WndProc(ref m); } public void Dispose() { Listen(new List<KeyValuePair<int, Action>>()); DestroyHandle(); }
    }

    /// Keeps the Windows key from throwing the user out of the game. It lives on a thread of its own, only while a game is open and
    /// only when it was turned on. It looks at that one key and at nothing else: no other key is read or kept.
    sealed class WinLock
    {
        delegate IntPtr Seen(int code, IntPtr what, IntPtr data); [DllImport("user32")] static extern IntPtr SetWindowsHookEx(int kind, Seen s, IntPtr module, uint thread); [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr what, IntPtr data); [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n); [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr w, out int id);
        ApplicationContext loop; Seen seen; public Func<int> Game = delegate { return 0; };
        public void Set(bool on)
        {
            if (on == (loop != null)) return; if (!on) { ApplicationContext l = loop; loop = null; l.ExitThread(); return; } ApplicationContext mine = loop = new ApplicationContext(); Thread t = new Thread(delegate() { IntPtr h = IntPtr.Zero; seen = delegate(int code, IntPtr what, IntPtr data) { if (code >= 0) { int k = Marshal.ReadInt32(data), flags = Marshal.ReadInt32(data, 8); if (Blocks(k, flags) && Front()) return new IntPtr(1); } return CallNextHookEx(h, code, what, data); }; h = SetWindowsHookEx(13, seen, GetModuleHandle(null), 0); System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer(); watch.Interval = 500; watch.Tick += delegate { if (loop != mine) Application.ExitThread(); }; watch.Start(); Application.Run(mine); watch.Dispose(); if (h != IntPtr.Zero) UnhookWindowsHookEx(h); }); t.IsBackground = true; t.Priority = ThreadPriority.AboveNormal; t.Start();
        }
        /// What another program sends, as the recorder shortcut does, goes through.
        internal static bool Blocks(int key, int flags) { return (key == 91 || key == 92) && (flags & 0x10) == 0; }
        bool Front() { int id; GetWindowThreadProcessId(GetForegroundWindow(), out id); int g = Game(); return g != 0 && id == g; }
    }

    /// The screen, the sound and the wireless parts, each through what Windows itself offers. Nothing here needs permission.
    public static class Switches
    {
        // ---- brightness of the panel of a notebook
        static ManagementObject Wmi(string name) { ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM " + name + " WHERE Active=TRUE"); s.Options.Timeout = TimeSpan.FromSeconds(4); foreach (ManagementObject o in s.Get()) return o; return null; }
        /// -1 when the screen does not say it, as an external monitor.
        public static int Light { get { try { ManagementObject o = Wmi("WmiMonitorBrightness"); return o == null ? -1 : Convert.ToInt32(o["CurrentBrightness"]); } catch (ManagementException) { return -1; } catch (COMException) { return -1; } catch (UnauthorizedAccessException) { return -1; } } }
        public static bool Lit(int percent) { try { ManagementObject o = Wmi("WmiMonitorBrightnessMethods"); if (o == null) return false; o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(1, Math.Min(100, percent)) }); return true; } catch (ManagementException) { return false; } catch (COMException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        // ---- refresh rate
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Mode { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; public short Spec, Driver, Size, Extra; public int Fields, X, Y, Turn, Fixed; public short Color, Duplex, YRes, Option, Collate; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short Pixels; public int Bits, W, H, Flags, Hz, A, B, C, D, E, F, G, I; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string d, int n, ref Mode m); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettings(ref Mode m, int how);
        static Mode Fresh() { Mode m = new Mode(); m.Size = (short)Marshal.SizeOf(typeof(Mode)); return m; }
        public static int Hz { get { Mode m = Fresh(); return EnumDisplaySettings(null, -1, ref m) ? m.Hz : 0; } }
        /// The rates that the main screen has at the size it is now.
        public static List<int> Rates() { List<int> l = new List<int>(); Mode now = Fresh(), m = Fresh(); if (!EnumDisplaySettings(null, -1, ref now)) return l; for (int i = 0; EnumDisplaySettings(null, i, ref m); i++) if (m.W == now.W && m.H == now.H && m.Bits == now.Bits && m.Hz > 1 && !l.Contains(m.Hz)) l.Add(m.Hz); l.Sort(); return l; }
        /// Asks Windows first whether it can, and only then changes.
        public static bool Rate(int hz) { if (!Rates().Contains(hz)) return false; Mode m = Fresh(); if (!EnumDisplaySettings(null, -1, ref m)) return false; m.Hz = hz; m.Fields = 0x400000; return ChangeDisplaySettings(ref m, 2) == 0 && ChangeDisplaySettings(ref m, 1) == 0; }

        // ---- warmth of the picture
        [DllImport("gdi32")] static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] ramp); [DllImport("user32")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        /// How much of red, green and blue is left at a color temperature, 6500 being neutral.
        internal static double[] White(int k) { double t = k / 100.0, g = Math.Max(0, Math.Min(1, (99.4708025861 * Math.Log(t) - 161.1195681661) / 255)), b = t >= 66 ? 1 : t <= 19 ? 0 : Math.Max(0, Math.Min(1, (138.5177312231 * Math.Log(t - 10) - 305.0447927307) / 255)); return k >= 6500 ? new double[] { 1, 1, 1 } : new double[] { 1, g, b }; }
        /// The three tones of the screen that can be chosen, in kelvin.
        internal static int Tone(int warmth) { return warmth == 0 ? 6500 : warmth == 1 ? 4600 : 3400; }
        public static ushort[] Ramp(int k) { double[] w = White(k); ushort[] r = new ushort[768]; for (int c = 0; c < 3; c++) for (int i = 0; i < 256; i++) r[c * 256 + i] = (ushort)Math.Min(65535, i * 257 * w[c]); return r; }
        public static bool Warm(int k) { ushort[] r = Ramp(k); IntPtr dc = GetDC(IntPtr.Zero); try { return SetDeviceGammaRamp(dc, r); } finally { ReleaseDC(IntPtr.Zero, dc); } }

        // ---- sound
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class Finder { } [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IFinder { int Skip(); [PreserveSig] int Usual(int flow, int role, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IDevice { [PreserveSig] int Activate(ref Guid id, int how, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume { int A(); int B(); int C(); int D(); [PreserveSig] int Set(float v, IntPtr who); int F(); [PreserveSig] int Get(out float v); int H(); int I(); int J(); int K(); [PreserveSig] int Mute(bool m, IntPtr who); [PreserveSig] int Muted(out bool m); }
        static T Sound<T>(Func<IVolume, T> f, T none) { try { IDevice d; if (((IFinder)new Finder()).Usual(0, 1, out d) != 0) return none; Guid g = typeof(IVolume).GUID; object o; if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return none; return f((IVolume)o); } catch (COMException) { return none; } catch (InvalidCastException) { return none; } }
        /// 0 to 100, -1 without a sound device.
        public static int Volume { get { return Sound(delegate(IVolume v) { float f; return v.Get(out f) == 0 ? (int)Math.Round(f * 100) : -1; }, -1); } }
        public static bool Loud(int percent) { return Sound(delegate(IVolume v) { if (percent > 0) v.Mute(false, IntPtr.Zero); return v.Set(Math.Max(0, Math.Min(100, percent)) / 100f, IntPtr.Zero) == 0; }, false); }
        public static bool Muted { get { return Sound(delegate(IVolume v) { bool m; return v.Muted(out m) == 0 && m; }, false); } } public static bool Mute(bool on) { return Sound(delegate(IVolume v) { return v.Mute(on, IntPtr.Zero) == 0; }, false); }

        // ---- wireless
        static readonly string[] kinds = { "WiFi", "Bluetooth" };
        static object Radio(string kind)
        {
            Type t = Papers.Win("Windows.Devices.Radios.Radio"); object l = Papers.Wait(t.GetMethod("GetRadiosAsync").Invoke(null, null), typeof(IReadOnlyList<>).MakeGenericType(t)); foreach (object r in (System.Collections.IEnumerable)l) if (t.GetProperty("Kind").GetValue(r, null).ToString() == kind) return r; return null;
        }
        /// null when this computer does not have it, or does not say.
        public static bool? Air(string kind) { try { object r = Radio(kind); return r == null ? (bool?)null : r.GetType().GetProperty("State").GetValue(r, null).ToString() == "On"; } catch (Exception) { return null; } }
        public static bool Air(string kind, bool on)
        {
            try { object r = Radio(kind); if (r == null) return false; Type s = Papers.Win("Windows.Devices.Radios.RadioState"), a = Papers.Win("Windows.Devices.Radios.RadioAccessStatus"); return Papers.Wait(r.GetType().GetMethod("SetStateAsync").Invoke(r, new object[] { Enum.Parse(s, on ? "On" : "Off") }), a).ToString() == "Allowed"; } catch (Exception) { return false; }
        }

        // ---- disks
        /// Name, health and size of each disk, as Windows tells them without permission.
        public static List<string[]> Disks()
        {
            List<string[]> l = new List<string[]>(); try { ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, HealthStatus, MediaType, Size FROM MSFT_PhysicalDisk"); s.Options.Timeout = TimeSpan.FromSeconds(6); foreach (ManagementObject o in s.Get()) { int h = Convert.ToInt32(o["HealthStatus"] ?? 5), kind = Convert.ToInt32(o["MediaType"] ?? 0); l.Add(new string[] { ((o["FriendlyName"] as string) ?? "").Trim(), h + "", kind == 4 ? "SSD" : kind == 3 ? "HD" : Lang.T("Disco"), Math.Round(Convert.ToDouble(o["Size"] ?? 0) / 1e9) + " GB" }); } } catch (ManagementException) { } catch (COMException) { } catch (UnauthorizedAccessException) { } return l;
        }

        // ---- said in words
        internal static int Amount(string all) { Match m = Regex.Match(all, @" (\d{1,3})(?: por cento| %)? "); int n; return m.Success && int.TryParse(m.Groups[1].Value, out n) && n <= 100 ? n : Regex.IsMatch(all, " (?:no|ao) (?:maximo|talo) ") ? 100 : Regex.IsMatch(all, " (?:no|ao) minimo ") ? 5 : Regex.IsMatch(all, " (?:na|pela) metade ") ? 50 : -1; }
        /// Replaced by the tests, so that they do not touch the computer: what, value.
        internal static Func<string, int, int> Do = Real;
        static int Real(string what, int v) { switch (what) { case "volume?": return Volume; case "mute?": return Muted ? 1 : 0; case "volume": return Loud(v) ? 1 : 0; case "mute": return Mute(v == 1) ? 1 : 0; case "light?": return Light; case "light": return Lit(v) ? 1 : 0; case "wifi?": case "bluetooth?": bool? on = Air(what == "wifi?" ? kinds[0] : kinds[1]); return on == null ? -1 : on.Value ? 1 : 0; case "wifi": case "bluetooth": return Air(what == "wifi" ? kinds[0] : kinds[1], v == 1) ? 1 : 0; default: return 0; } }
        /// "volume em 30", "aumenta o brilho", "desliga o bluetooth", "usa o perfil Silêncio". all: the sentence in plain letters, with a space around.
        internal static Reply Answer(string all, Config c)
        {
            Match m = Regex.Match(all, @"^ (?:pode )?(?:usa|use|usar|ativa|ative|liga|ligue|troca para|troca pro|muda para|muda pro|poe|coloca)(?: o| no)? perfil (?:de |do )?(.{1,30}) $"); if (m.Success) { Preset p = Preset.Find(c, m.Groups[1].Value); if (p != null) { Reply r = new Reply(Lang.T("Perfil em uso: ") + p.Name + "."); r.Change = delegate(Config x) { Preset q = Preset.Find(x, p.Name); if (q != null) q.Use(x); }; return r; } return new Reply(c.Presets.Count == 0 ? Lang.T("Você ainda não guardou nenhum perfil. Dá para criar em Computador, Controles.") : Lang.T("Não achei esse perfil. Você tem: ") + Talk.List(c.Presets.ConvertAll<string>(delegate(Preset x) { return x.Name; })) + "."); }
            if (all.Length > 70 || Regex.IsMatch(all, " (?:quando|se|depois|todo|toda|cada|amanha|daqui|lembra|lembre|lembrar|lembrete|avisa|avise|anota|agenda|marca|tv|tvs|televisao|chromecast|spotify|deezer|tidal|vlc|itunes|player|youtube|video|musica|discord|steam|jogo|teclado|luz|luzes|traffic|trading|vendas|compras) ")) return null; bool off = Regex.IsMatch(all, "^ (?:pode )?(?:desliga|desligue|desligar|desativa|desative|desativar) "), on = Regex.IsMatch(all, "^ (?:pode )?(?:liga|ligue|ligar|ativa|ative|ativar) ");
            foreach (string[] w in new string[][] { new string[] { "wifi", " (?:wifi|wi-fi|wi fi) ", "Wi-Fi" }, new string[] { "bluetooth", " bluetooth ", "Bluetooth" } }) if ((on || off) && Regex.IsMatch(all, w[1])) { int now = Do(w[0] + "?", 0); if (now < 0) return new Reply(Lang.T("Não encontrei ") + w[2] + Lang.T(" neste computador.")); if (now == (on ? 1 : 0)) return new Reply(w[2] + (on ? Lang.T(" já está ligado.") : Lang.T(" já está desligado."))); return new Reply(Do(w[0], on ? 1 : 0) == 1 ? w[2] + (on ? Lang.T(" ligado.") : Lang.T(" desligado.")) : Lang.T("O Windows não deixou mudar o ") + w[2] + "."); }
            bool more = Regex.IsMatch(all, " (?:aumenta|aumente|aumentar|sobe|suba|subir|mais) "), less = Regex.IsMatch(all, " (?:diminui|diminua|diminuir|abaixa|abaixe|abaixar|baixa|baixe|baixar|reduz|reduza|menos) "); int to = Amount(all); foreach (string[] w in new string[][] { new string[] { "volume", " (?:volume|som) " }, new string[] { "light", " brilho (?!do teclado)" } }) if (Regex.IsMatch(all, w[1]))
            {
                bool sound = w[0] == "volume"; if (sound && Regex.IsMatch(all, "^ (?:pode )?(?:muta|mute|silencia|silencie|tira|tire|desliga|corta) ")) return new Reply(Do("mute", 1) == 1 ? Lang.T("Som desligado.") : Lang.T("Não encontrei uma saída de som.")); if (sound && Regex.IsMatch(all, "^ (?:pode )?(?:desmuta|desmute|liga|ligue|volta|volte) ") && to < 0) return new Reply(Do("mute", 0) == 1 ? Lang.T("Som ligado.") : Lang.T("Não encontrei uma saída de som."));
                bool asks = Regex.IsMatch(all, "^ (?:qual|quanto|como|em quanto) "); if (!asks && !more && !less && (to < 0 || !Regex.IsMatch(all, "^ (?:pode )?(?:volume|som|brilho|coloca|coloque|poe|bota|deixa|deixe|muda|mude|ajusta|define) "))) continue; int now = Do(w[0] + "?", 0); if (now < 0) return new Reply(sound ? Lang.T("Não encontrei uma saída de som.") : Lang.T("Esta tela não deixa o Windows mudar o brilho.")); string name = sound ? "Volume" : Lang.T("Brilho"); if (asks) return new Reply(name + Lang.T(" em ", "at") + now + "%."); if (to < 0) to = now + (more ? 10 : -10); to = Math.Max(sound ? 0 : 1, Math.Min(100, to)); return new Reply(Do(w[0], to) == 1 ? name + Lang.T(" em ", "at") + to + "%." : Lang.T("O Windows não deixou mudar isso."));
            }
            return null;
        }
    }

    /// Asks everything of the processor for a minute and tells what it held: the number that says whether the cooling is enough.
    sealed class Strain
    {
        readonly Func<Stats> read; volatile bool over; public int Seconds = 60; public volatile string Text; public volatile bool Going; public volatile int Left; public Action Changed = delegate { };
        public Strain(Func<Stats> read) { this.read = read; } public void Stop() { over = true; }
        public void Start()
        {
            if (Going) return; Going = true; over = false; Text = null; Thread t = new Thread(delegate()
            {
                List<Thread> work = new List<Thread>(); for (int i = 0; i < Environment.ProcessorCount; i++) { Thread w = new Thread(Burn); w.IsBackground = true; w.Priority = ThreadPriority.Lowest; w.Start(); work.Add(w); } List<Stats> l = new List<Stats>(); Stopwatch s = Stopwatch.StartNew(); while (!over && s.Elapsed.TotalSeconds < Seconds) { Left = Seconds - (int)s.Elapsed.TotalSeconds; Changed(); Thread.Sleep(1000); l.Add(read()); } bool cut = over; over = true; foreach (Thread w in work) w.Join(2000); Text = cut ? Lang.T("Teste parado.") : Verdict(l); Going = false; Changed();
            }); t.IsBackground = true; t.Start();
        }
        void Burn() { double x = 1.0001, y = .5; while (!over) for (int i = 0; i < 200000; i++) { x = x * 1.0000001 + y * .3; y = Math.Sqrt(x) * .7 - y * .1; if (x > 1e6) x = 1.0001; } GC.KeepAlive(y); }
        static double Mean(List<Stats> l, Func<Stats, double> f) { double s = 0; int n = 0; foreach (Stats x in l) { double v = f(x); if (v > 0) { s += v; n++; } } return n == 0 ? -1 : s / n; }
        internal static string Verdict(List<Stats> l)
        {
            if (l.Count < 12) return Lang.T("Foi curto demais para medir."); int third = l.Count / 4; List<Stats> first = l.GetRange(2, third), last = l.GetRange(l.Count - third, third); double a = Mean(first, delegate(Stats s) { return s.CpuMhz; }), b = Mean(last, delegate(Stats s) { return s.CpuMhz; }), w = Mean(last, delegate(Stats s) { return s.CpuWatts; }), top = -1; foreach (Stats s in l) top = Math.Max(top, s.CpuTemp); if (b <= 0) return Lang.T("Este computador não informa o clock do processador."); System.Globalization.CultureInfo br = Lang.Culture;
            string s1 = Lang.T("Segurou ") + (b / 1000).ToString("0.0", br) + Lang.T(" GHz em todos os núcleos") + (w > 0 ? Lang.T(" com ") + w.ToString("0", br) + " W" : "") + (top > 0 ? Lang.T(", chegando a ") + top.ToString("0", br) + " °C" : "") + ". "; double drop = a > 0 ? 1 - b / a : 0; return s1 + (drop > .08 ? Lang.T("Começou em ") + (a / 1000).ToString("0.0", br) + Lang.T(" GHz e baixou conforme esquentou: a refrigeração é o limite.") : Lang.T("Ficou estável do começo ao fim."));
        }
    }
}
