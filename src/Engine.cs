using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    public struct Rgb
    {
        public double R, G, B; // 0..1
        public Rgb(double r, double g, double b) { R = r; G = g; B = b; }
        public Rgb Scale(double k) { return new Rgb(R * k, G * k, B * k); }
        public static Rgb Mix(Rgb a, Rgb b, double t)
        {
            t = Clamp(t);
            return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        }
        public static double Clamp(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
        public byte Byte(int channel)
        {
            double v = channel == 0 ? R : (channel == 1 ? G : B);
            return (byte)Math.Round(Clamp(v) * 255);
        }
        public string Hex() { return "#" + Byte(0).ToString("X2") + Byte(1).ToString("X2") + Byte(2).ToString("X2"); }
        public static bool TryHex(string s, out Rgb c)
        {
            c = new Rgb(0, 0, 0);
            if (s == null) return false;
            s = s.Trim().TrimStart('#');
            int v;
            if (s.Length != 6 || !int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v)) return false;
            c = new Rgb(((v >> 16) & 255) / 255.0, ((v >> 8) & 255) / 255.0, (v & 255) / 255.0);
            return true;
        }
        public static Rgb Hsv(double h, double s, double v)
        {
            h = (h - Math.Floor(h)) * 6;
            int i = (int)h; double f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            switch (i % 6)
            {
                case 0: return new Rgb(v, t, p);
                case 1: return new Rgb(q, v, p);
                case 2: return new Rgb(p, v, t);
                case 3: return new Rgb(p, q, v);
                case 4: return new Rgb(t, p, v);
                default: return new Rgb(v, p, q);
            }
        }
        public void ToHsv(out double h, out double s, out double v)
        {
            double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B)), d = max - min;
            v = max; s = max <= 0 ? 0 : d / max; h = 0;
            if (d <= 0) return;
            if (max == R) h = (G - B) / d; else if (max == G) h = 2 + (B - R) / d; else h = 4 + (R - G) / d;
            h /= 6; if (h < 0) h += 1;
        }
    }

    public interface ILights
    {
        string Error { get; }
        int KeyboardType { get; }
        bool Set(int zone, Rgb c);
        bool SetLevel(int level); // 1..4, overall backlight
    }

    /// The machine-wide part of the firmware: power mode and processor temperature.
    public interface IPower
    {
        int Mode { get; }            // 0..3, 2 = performance, -1 = unknown
        bool SetMode(int mode);
        double CpuTemperature { get; } // -1 = unknown
        int[] Fans { get; }          // rpm of the processor's and the graphics chip's fan at the last temperature reading, or null
        int FansSaved { get; }       // what the vendor's app left chosen, 1 = maximum
        bool SetFans(bool max);
        int Charge { get; }          // the battery stops charging at this percentage; 0 = no limit, -1 = not available
        bool SetCharge(int stop);
    }

    /// Which computer this is. Fan, power mode, battery and keyboard commands were only proven on the boards listed here,
    /// and the same number can mean something else on a similar board, so everywhere else they are never sent.
    public static class Machine
    {
        static readonly string[] Tested = { "GIGABYTE|G5 MF" };
        static string Bios(string value) { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) return ((k == null ? null : k.GetValue(value) as string) ?? "").Trim(); }
        public static readonly string Maker = Bios("SystemManufacturer"), Model = Bios("SystemProductName"); public static readonly bool Known = Supports(Maker, Model);
        public static bool Supports(string maker, string model) { return Array.IndexOf(Tested, (maker ?? "").Trim().ToUpperInvariant() + "|" + (model ?? "").Trim().ToUpperInvariant()) >= 0; }
        public static string Notice(string maker, string model) { return Lang.T("Ainda não testei o Box Box neste computador (") + (maker + " " + model).Trim() + (WindowsPower.Portable ? Lang.T("). Por segurança, cores do teclado, ventoinhas, modo de energia, bateria e termostato ficam desligados.") : Lang.T("). Por segurança, luzes, ventoinhas, modo de energia e termostato ficam desligados.")); }
    }

    /// Talks to the keyboard through the vendor library that is already installed with Control Center.
    /// Command 103 takes one uint32: zone(F0/F1/F2) &lt;&lt; 24 | B &lt;&lt; 16 | R &lt;&lt; 8 | G.
    public sealed class Firmware : ILights, IPower
    {
        const string Dll = "InsydeDCHU.dll";
        /// Our own protected copy first, so that Control Center is not needed; its folder only until that copy exists.
        public static string Library { get { string own = Path.Combine(Setup.Folder, Dll); return File.Exists(own) ? own : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"ControlCenter\" + Dll); } }
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string f, IntPtr h, uint flags);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr h, string n);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int GetBuffer(int cmd, byte[] buffer);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int SetData(int cmd, byte[] data, int length);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int ReadSettings(int page, int offset, int length, byte[] buffer);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Exchange(int cmd, byte[] question, int length, byte[] answer);
        /// The battery limit only exists in the library of the newer vendor app. Setup keeps a copy of that one too.
        public const string Newer = "InsydeDCHU7.dll"; public static string NewerPath { get { return Path.Combine(Setup.Folder, Newer); } }
        SetData set; GetBuffer get; ReadSettings settings; Exchange exchange; bool lookedNewer; volatile int[] fans; readonly object busy = new object(); readonly byte[] scratch = new byte[4096];
        public string Error { get; private set; }
        public int KeyboardType { get; private set; }

        public Firmware()
        {
            if (!Machine.Known) { Error = Machine.Notice(Machine.Maker, Machine.Model); return; }
            string path = Library;
            if (!File.Exists(path)) { Error = Lang.T("Não encontrei a biblioteca do notebook (") + Dll + Lang.T("). Instale o Control Center uma vez e toque em Liberar para o Box Box guardar a cópia dele."); return; }
            IntPtr h = LoadLibraryEx(path, IntPtr.Zero, 0x1100); // library's own folder + default directories
            if (h == IntPtr.Zero) { Error = Lang.T("O Windows não carregou a InsydeDCHU.dll (erro ") + Marshal.GetLastWin32Error() + ")."; return; }
            IntPtr g = GetProcAddress(h, "GetDCHU_Data_Buffer"), s = GetProcAddress(h, "SetDCHU_Data");
            if (g == IntPtr.Zero || s == IntPtr.Zero) { Error = Lang.T("Esta versão da InsydeDCHU.dll não tem as funções esperadas."); return; }
            get = (GetBuffer)Marshal.GetDelegateForFunctionPointer(g, typeof(GetBuffer));
            byte[] spec = new byte[4096];
            // The firmware sometimes answers with zeros right after boot, so ask again like the vendor app does.
            for (int i = 0; i < 5; i++) { get(13, spec); if (spec[15] != 0) break; Thread.Sleep(100); }
            KeyboardType = spec[15];
            if (KeyboardType != 2 && KeyboardType != 6 && KeyboardType != 22)
            {
                Error = Lang.T("O firmware informou um teclado do tipo ") + KeyboardType + Lang.T(", que este app não controla.");
                return;
            }
            IntPtr a = GetProcAddress(h, "ReadAppSettings"); if (a != IntPtr.Zero) settings = (ReadSettings)Marshal.GetDelegateForFunctionPointer(a, typeof(ReadSettings));
            set = (SetData)Marshal.GetDelegateForFunctionPointer(s, typeof(SetData));
        }

        /// The mode Control Center saved: page 1, offset 1. It stores "quiet" as 4 while the command calls it 0.
        public int Mode
        {
            get
            {
                if (settings == null) return -1;
                lock (busy) { scratch[0] = 255; settings(1, 1, 1, scratch); return scratch[0] == 4 ? 0 : scratch[0] <= 3 ? scratch[0] : -1; }
            }
        }
        /// Command 121, sub-command 25, exactly as the vendor app sends it.
        public static byte[] ModeWord(int mode) { return new byte[] { (byte)mode, 0, 0, 25 }; }
        public bool SetMode(int mode)
        {
            if (set == null || mode < 0 || mode > 3) return false;
            lock (busy) return set(121, ModeWord(mode), 4) != 0;
        }
        public double CpuTemperature
        {
            get
            {
                if (set == null) return -1;
                lock (busy) { Array.Clear(scratch, 0, 64); get(12, scratch); int t = scratch[18]; fans = new int[] { Rpm(scratch, 2), Rpm(scratch, 4) }; return t >= 15 && t <= 110 ? t : -1; } // same value ThrottleStop shows
            }
        }

        /// The board counts the time between two pulses of the fan, high byte first.
        public static int Rpm(byte[] b, int at) { int t = b[at] << 8 | b[at + 1]; return t == 0 ? 0 : 2156250 / t; }
        public int[] Fans { get { return fans; } }
        public int FansSaved { get { if (settings == null) return -1; lock (busy) { scratch[0] = 255; settings(4, 5, 1, scratch); return scratch[0] == 255 ? -1 : scratch[0]; } } }
        /// Command 121, sub-command 1. The other values were tried on this board and left out: they slow the fans down even at 95 degrees.
        public static byte[] FanWord(bool max) { return new byte[] { (byte)(max ? 1 : 0), 0, 0, 1 }; }
        public bool SetFans(bool max) { if (set == null) return false; lock (busy) return set(121, FanWord(max), 4) != 0; }

        bool Newest()
        {
            if (exchange != null) return true; if (set == null || lookedNewer && !File.Exists(NewerPath)) return false; lookedNewer = true; if (!File.Exists(NewerPath)) return false;
            IntPtr h = LoadLibraryEx(NewerPath, IntPtr.Zero, 0x1100), p = h == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(h, "SetDCHU_DataEx"); if (p == IntPtr.Zero) return false; exchange = (Exchange)Marshal.GetDelegateForFunctionPointer(p, typeof(Exchange)); return true;
        }
        /// 30 asks: enabled, start and stop, then the values this board accepts.
        byte[] AskCharge() { byte[] q = new byte[256], a = new byte[256]; q[0] = 30; exchange(4, q, 256, a); return a; }
        public int Charge { get { lock (busy) { if (!Newest()) return -1; byte[] a = AskCharge(); return a[2] < 40 || a[2] > 100 ? -1 : a[0] == 0 ? 0 : a[2]; } } }
        /// 31 writes. Charging starts again ten points below the stop. Only values the board itself listed are sent, and the result is read back.
        public bool SetCharge(int stop)
        {
            lock (busy)
            {
                if (!Newest()) return false; byte[] a = AskCharge(), q = new byte[256]; int from = stop == 0 ? 95 : stop - 10, to = stop == 0 ? 100 : stop; if (Array.IndexOf(a, (byte)from, 16, 16) < 0 || Array.IndexOf(a, (byte)to, 32, 16) < 0) return false;
                q[0] = 31; q[1] = (byte)(stop == 0 ? 0 : 1); q[2] = (byte)from; q[3] = (byte)to; exchange(4, q, 256, new byte[256]); a = AskCharge(); return stop == 0 ? a[0] == 0 : a[0] == 1 && a[2] == stop;
            }
        }

        public static uint Pack(int type, int zone, Rgb c)
        {
            uint r = c.Byte(0), g = c.Byte(1), b = c.Byte(2);
            // Same limits the vendor app applies: half range on single-zone boards, less blue on the others.
            if (type == 6 || type == 22) { r /= 2; g /= 2; b /= 2; }
            else b = (uint)Math.Round(b * 0.784313725490196);
            return (uint)(0xF0 + zone) << 24 | b << 16 | r << 8 | g;
        }

        // The four steps the vendor app uses on this board; 191 is its maximum.
        public static readonly byte[] Levels = { 47, 95, 143, 191 };
        public bool SetLevel(int level)
        {
            if (set == null || level < 1 || level > 4) return false;
            lock (busy) return set(103, new byte[] { Levels[level - 1], 0, 0, 0xF4 }, 4) != 0;
        }

        public bool Set(int zone, Rgb c)
        {
            if (set == null) return false;
            lock (busy) return set(103, BitConverter.GetBytes(Pack(KeyboardType, zone, c)), 4) != 0;
        }
    }

    public sealed class EffectInfo
    {
        public string Id, Name, Description, SpeedLabel; public int Colors; public string[] Defaults;
        public string Title { get { return Name; } } public string[] Shades { get { return Defaults; } } // for the list in the window
        public override string ToString() { return Name; }
        public EffectInfo(string id, string name, string description, int colors, string speed, params string[] defaults)
        { Id = id; Name = name; Description = description; Colors = colors; SpeedLabel = speed; Defaults = defaults; }

        // Colors: 0 = the effect picks its own, 8 = free palette, otherwise a fixed count.
        public static readonly EffectInfo[] All =
        {
            new EffectInfo("wave", Lang.T("Ciclo arco-íris"), Lang.T("Passa por todas as cores sem parar."), 0, Lang.T("Velocidade")),
            new EffectInfo("palette", Lang.T("Ciclo de cores"), Lang.T("Passa só pelas cores que você escolher."), 8, Lang.T("Velocidade"), "#FF2E00", "#FF0080", "#5A00FF"),
            new EffectInfo("aurora", "Aurora", Lang.T("As cores se misturam devagar, sem repetir um padrão."), 8, Lang.T("Velocidade"), "#00FF7A", "#00A0FF", "#8A00FF"),
            new EffectInfo("static", Lang.T("Cor fixa"), Lang.T("Uma cor só, sem animação."), 1, null, "#00FF00"),
            new EffectInfo("breath", Lang.T("Respiração"), Lang.T("Acende e apaga devagar, trocando de cor a cada ciclo."), 8, Lang.T("Velocidade"), "#00C8FF", "#7A00FF"),
            new EffectInfo("heart", Lang.T("Batimento"), Lang.T("Dois pulsos seguidos, como um coração. A 1ª cor é o fundo, a 2ª é o pulso."), 2, Lang.T("Ritmo"), "#140004", "#FF0028"),
            new EffectInfo("typing", Lang.T("Digitação"), Lang.T("Pisca a cada tecla. A 1ª cor é o fundo, a 2ª é o toque."), 2, Lang.T("Rapidez do apagar"), "#08002A", "#00FFC8"),
            new EffectInfo("keys", Lang.T("Arco-íris por tecla"), Lang.T("Cada tecla empurra o teclado para a próxima cor."), 0, Lang.T("Rapidez da troca")),
            new EffectInfo("audio", Lang.T("Som"), Lang.T("Segue o volume do que está tocando no computador."), 2, Lang.T("Rapidez da queda"), "#12002E", "#FF0050"),
            new EffectInfo("screen", Lang.T("Tela"), Lang.T("Copia a cor média do que aparece na tela principal."), 0, Lang.T("Rapidez da troca")),
            new EffectInfo("fire", Lang.T("Fogo"), Lang.T("Brasa com tremulação irregular."), 2, Lang.T("Agitação"), "#FF1A00", "#FF7A00"),
            new EffectInfo("storm", Lang.T("Tempestade"), Lang.T("Fundo escuro com relâmpagos aleatórios."), 2, Lang.T("Frequência dos raios"), "#000A30", "#C8DCFF"),
            new EffectInfo("cpu", Lang.T("Uso da CPU"), Lang.T("Da 1ª à última cor conforme o processador trabalha."), 8, Lang.T("Rapidez da troca"), "#00FF50", "#FFB000", "#FF0000"),
            new EffectInfo("heat", Lang.T("Temperatura da CPU"), Lang.T("Da 1ª à última cor, de 50 a 95 °C."), 8, Lang.T("Rapidez da troca"), "#0060FF", "#00FF50", "#FFB000", "#FF0000")
        };
        public static EffectInfo Get(string id)
        {
            foreach (EffectInfo e in All) if (e.Id == id) return e;
            return All[0];
        }
    }

    public sealed class EffectSettings
    {
        public List<string> Colors { get; set; }
        public double Speed { get; set; }
        public double Brightness { get; set; }
        public bool Reverse { get; set; }
        public EffectSettings() { Colors = new List<string>(); Speed = 50; Brightness = 100; }
    }

    public sealed class GameProfile
    {
        public string Name { get; set; }
        public int Goal { get; set; }    // frames per second the player wants, 0 = automatic
        public int Hours { get; set; }        // minutes of play the person says the game had, 0 = trust the counting
        public int HoursAt { get; set; }      // seconds this program had counted at that moment; what comes after is added
        public string Focus { get; set; } // auto, cpu or original
        public string Kind { get; set; }  // fast (reaction decides), calm (a story) or null = the program works it out
        public CpuSetup Cpu { get; set; } // choices for the processor only in this game, null = the ones for all games
        public Dictionary<string, int> Card { get; set; } // the same for a card of AMD or of Intel
        public ScreenLook Look { get; set; } public int Watts { get; set; } // how the screen is in this game, null = as it is; share of the energy limit, 0 = the general one
        public int Panel { get; set; } // the overlay only in this game: 0 as in the others, or the level plus one
        public int MaxClock { get; set; } // MHz the graphics chip may reach in this game, 0 = free
        public void Repair(string exe) { if (Cpu != null) Cpu.Repair(); if (string.IsNullOrEmpty(Name)) Name = Path.GetFileNameWithoutExtension(exe); if (Focus != "cpu" && Focus != "original") Focus = "auto"; MaxClock = GpuLimits.Cap(MaxClock); Watts = GpuLimits.Watts(Watts); if (Look != null) { Look.Repair(); if (Look.Empty) Look = null; } if (Goal < 30 || Goal > 360) Goal = 0; if (Panel < 0 || Panel > Hud.Own + 1) Panel = 0; if (Kind != "fast" && Kind != "calm") Kind = null; }
    }

    public sealed class Config
    {
        public string Effect { get; set; }
        public bool On { get; set; }
        public int Fps { get; set; }
        public int Level { get; set; }          // overall backlight, 1..4
        public int IdleMinutes { get; set; }    // 0 = never
        public bool Match { get; set; }         // other things with lights follow the keyboard; off until the person asks, because they may have their own colours
        public Dictionary<string, LampTaste> Lamps { get; set; } // which of them follow and how each one is corrected, by name
        public Dictionary<string, string> Boards { get; set; } // the shape in which each keyboard from outside is drawn, by its model
        public MouseSetup Mouse { get; set; }   // what was chosen for the mouse; nothing is in force until the person turns it on
        public bool GameMode { get; set; }      // performance mode while a game is open
        public bool StartTs { get; set; }       // open the prepared ThrottleStop together with the game
        public bool Calm { get; set; }          // helper programs run in Windows' efficient mode while a game is open
        public bool Thermostat { get; set; }    // hold the processor at Ceiling without ThrottleStop
        public int Ceiling { get; set; }        // °C
        public int PowerMode { get; set; }      // -1 = whatever the firmware has saved
        public int FanMode { get; set; }        // 0 = automatic, 1 = maximum while a game is open, 2 = maximum, 3 = maximum only while it is hot
        public int Charge { get; set; }         // stop charging at this percentage, 0 = no limit, -1 = leave as it is
        public List<string> Pins { get; set; } // the pages the person keeps at hand in the menu; null for who never chose
        public string Language { get; set; }    // "pt", "en" or "auto" for the one of Windows; null in files from before there was a choice, which are in Portuguese
        public bool Strip { get; set; }         // readout on the taskbar
        public int Overlay { get; set; } public int Corner { get; set; } // monitors over the game: 0 off, 1 frame rate, 2 smart, 3 everything; corner 0 to 3, left to right and top to bottom
        public Hud Hud { get; set; }            // how they look; Corner was the place before this existed
        public int TestSeconds { get; set; }    // length of a benchmark
        public int Tour { get; set; } /* the guided tour this person already saw */ public string Palette { get; set; } public string Shape { get; set; } // colors of the program and body of the assistant
        public int Layout { get; set; }         // version of this file
        public List<string> Refused { get; set; } // programs the user said are not games
        public int GpuBad { get; set; }         // lowest undervolt that already failed on this chip, 0 = none
        public int GpuClean { get; set; }       // seconds played without a failure with the undervolt in force
        public bool Steady { get; set; }        // while the falls are not explained: no undervolt and a low clock
        public int Dictate { get; set; } public bool DictateNeat { get; set; } // the key that starts and ends the dictation, 0 for none; Neat: written at the end, with the signs put by the AI
        public bool GpuTune { get; set; }       // use the undervolt in games
        public int GpuMemory { get; set; } public int GpuWatts { get; set; } public int GpuWarm { get; set; } /* °C the card of NVIDIA tries to stay under, 0 = as it came */ public bool DriverWatch { get; set; } public int Updates { get; set; } /* a new version of this program: 0 puts it in by itself, 1 only tells, 2 never asks */ // MHz more on the memory of the chip; share of its energy limit, 0 = all; ask once a week for a newer driver
        public List<Preset> Presets { get; set; } public string OnBattery { get; set; } public Preset Before { get; set; } public List<Combo> Combos { get; set; } // Before: how things were before the plug was pulled
        public TapeSetup Tape { get; set; } // recording of the games
        public CloakSetup Cloak { get; set; } // the privacy cover
        public int Warmth { get; set; } public bool WarmNight { get; set; } public bool WinLock { get; set; } // tone of the screen, 0 neutral to 2
        public CpuSetup Cpu { get; set; }       // what Windows does with the processor while a game is open; empty = nothing is changed
        public CpuSetup CpuFor(string game) { GameProfile g = Game(game); return g != null && g.Cpu != null ? g.Cpu : Cpu; }
        /// After a fall: what touches the chip goes away, in every game. What only changes the picture stays. True when there was something.
        public bool CardDrop() { bool had = false; List<Dictionary<string, int>> all = new List<Dictionary<string, int>> { CardSet }; foreach (GameProfile g in Profiles.Values) if (g.Card != null) all.Add(g.Card); foreach (Dictionary<string, int> c in all) foreach (string k in new List<string>(c.Keys)) if (!CardLook.Has(k)) { c.Remove(k); had = true; } return had; }
        public Dictionary<string, int> CardFor(string game) { GameProfile g = Game(game); return g != null && g.Card != null ? g.Card : CardSet; }
        public string GpuCurve { get; set; }    // the curve the person drew, "mV:MHz;...", "" = none
        public string GpuCurveOk { get; set; }  // the last one that passed the test; only that one is ever used in a game
        public List<string> GpuCurveBad { get; set; } // the ones that failed, in a test or in a game
        public Dictionary<string, int> CardSet { get; set; } // what was chosen for a card of AMD or of Intel, by the name of each choice; empty = as shipped
        public bool CardAccepted { get; set; }  // the warning Intel asks a person to accept
        public string GpuFans { get; set; }     // fans of the card, "temperature:percent;...", "" = the card decides
        /// Drawn, tested and never failed: in a game it takes the place of the plain undervolt.
        public bool CurveGood() { return !string.IsNullOrEmpty(GpuCurve) && GpuCurve == GpuCurveOk && !GpuCurveBad.Contains(GpuCurve); }
        public void CurveFailed(string c) { if (string.IsNullOrEmpty(c)) return; if (!GpuCurveBad.Contains(c)) GpuCurveBad.Add(c); if (GpuCurveBad.Count > 20) GpuCurveBad.RemoveAt(0); if (GpuCurveOk == c) GpuCurveOk = ""; }
        public int GpuOffset { get; set; }      // MHz added to the voltage curve, 0 = as shipped
        public double GpuBefore { get; set; } public double GpuAfter { get; set; } // watts at 1800 MHz, measured by the test
        public List<string> Games { get; set; } // programs the user marked as games
        public Dictionary<string, GameProfile> Profiles { get; set; } // by the key of the game
        public Dictionary<string, EffectSettings> Effects { get; set; }
        public List<string> Areas { get; set; } public AgentSetup Agent { get; set; } // the parts in use, null = all of them
        public bool Has(string area) { return Areas == null || Areas.Contains(area); }
        /// What is really done, with the parts that were left out turned off. The user's own choices stay as they are.
        public Config Working()
        {
            if (Areas == null) return this; Config c = Clone(); if (!Has("games") || !Has("pc")) { c.Cpu = new CpuSetup(); foreach (GameProfile g in c.Profiles.Values) { g.Cpu = null; g.Card = null; } } if (!Has("games")) { c.Overlay = 0; c.Tape = new TapeSetup(); c.GameMode = c.GpuTune = c.Steady = c.StartTs = false; } if (!Has("pc")) { c.Thermostat = c.Strip = c.WinLock = false; c.Warmth = 0; c.FanMode = 0; c.PowerMode = c.Charge = -1; c.Mouse = new MouseSetup { Low = false }; } return c;
        }
        public Config() { Cloak = new CloakSetup(); Cpu = new CpuSetup(); CardSet = new Dictionary<string, int>(); GpuCurve = GpuCurveOk = GpuFans = ""; GpuCurveBad = new List<string>(); Effect = "wave"; On = true; Fps = 15; Level = 4; PowerMode = Charge = -1; Strip = true; Palette = Shape = ""; TestSeconds = 60; Presets = new List<Preset>(); Combos = new List<Combo>(); GameMode = true; Thermostat = true; Ceiling = 95; Refused = new List<string>(); Calm = true; GpuTune = true; Games = new List<string>(); Profiles = new Dictionary<string, GameProfile>(); Effects = new Dictionary<string, EffectSettings>(); }

        public GameProfile Game(string key) { GameProfile g; return key != null && Profiles.TryGetValue(key.ToLowerInvariant(), out g) ? g : null; }
        /// Remembers a game the first time it opens. Returns true when something changed.
        public bool Remember(string exe, string name)
        {
            GameProfile g = Game(exe); if (g != null) return false; g = new GameProfile(); g.Name = name; g.Repair(exe); Profiles[exe.ToLowerInvariant()] = g; return true;
        }
        public EffectSettings For(string id)
        {
            EffectSettings s;
            if (!Effects.TryGetValue(id, out s) || s == null)
            {
                s = new EffectSettings(); s.Colors.AddRange(EffectInfo.Get(id).Defaults); Effects[id] = s;
            }
            return s;
        }

        public void Repair()
        {
            Updates = Math.Max(0, Math.Min(2, Updates)); if (Cpu == null) Cpu = new CpuSetup(); Cpu.Repair(); GpuCurve = VoltPlan.Clean(GpuCurve); GpuCurveOk = VoltPlan.Clean(GpuCurveOk); if (GpuCurveBad == null) GpuCurveBad = new List<string>(); GpuCurveBad.RemoveAll(string.IsNullOrEmpty); GpuFans = FanLine.Parse(GpuFans).Text; if (CardSet == null) CardSet = new Dictionary<string, int>(); if (Mouse == null) Mouse = new MouseSetup(); Mouse.Repair(); if (Lamps == null) Lamps = new Dictionary<string, LampTaste>(); LampTaste.Repair(Lamps); if (Tape == null) Tape = new TapeSetup(); Tape.Repair(); if (Cloak == null) Cloak = new CloakSetup(); Cloak.Repair(); if (Effects == null) Effects = new Dictionary<string, EffectSettings>();
            if (Pins != null) { List<string> kept = new List<string>(); foreach (string s in Pins) if (!string.IsNullOrEmpty(s) && s.Length <= 20 && !kept.Contains(s) && kept.Count < 24) kept.Add(s); Pins = kept; }
            if (Games == null) Games = new List<string>(); if (Presets == null) Presets = new List<Preset>(); Presets.RemoveAll(delegate(Preset p) { return p == null || string.IsNullOrEmpty(p.Name) || p.Name.Length > 40; }); if (Presets.Count > Preset.Most) Presets.RemoveRange(Preset.Most, Presets.Count - Preset.Most); if (Combos == null) Combos = new List<Combo>(); Combos.RemoveAll(delegate(Combo x) { return x == null || string.IsNullOrEmpty(x.Text) || x.Text.Length > 200; }); if (Combos.Count > 12) Combos.RemoveRange(12, Combos.Count - 12); Warmth = Math.Max(0, Math.Min(2, Warmth)); GpuMemory = GpuLimits.Memory(GpuMemory); GpuWarm = GpuLimits.Warm(GpuWarm); GpuWatts = GpuLimits.Watts(GpuWatts);
            if (Profiles == null) Profiles = new Dictionary<string, GameProfile>();
            List<string> bad = new List<string>(); foreach (KeyValuePair<string, GameProfile> g in Profiles) if (g.Value == null) bad.Add(g.Key); else g.Value.Repair(g.Key); foreach (string b in bad) Profiles.Remove(b);
            if (Agent == null) Agent = new AgentSetup(); Agent.Repair(); if (Areas != null) { Areas.RemoveAll(delegate(string a) { return BoxBox.Area.Get(a) == null; }); Areas = new List<string>(new HashSet<string>(Areas)); if (Areas.Count == 0 || Areas.Count == BoxBox.Area.All.Length) Areas = null; }
            if (Language != "en" && Language != "auto" && Language != "pt") Language = null; if (Refused == null) Refused = new List<string>(); if (Ceiling < 90 || Ceiling > 97) Ceiling = 95;
            if (PowerMode < -1 || PowerMode > 3) PowerMode = -1;
            if (FanMode < 0 || FanMode > 3) FanMode = 0; if (Charge != 0 && Charge != 60 && Charge != 70 && Charge != 80 && Charge != 90) Charge = -1;
            if (Layout < 3)
            {
                // Before, each program had its own entry and ThrottleStop did the job of the thermostat.
                Layout = 3; StartTs = false; List<string> old = new List<string>(); foreach (string k in Profiles.Keys) if (k.EndsWith(".exe")) old.Add(k);
                foreach (string k in old) { GameProfile g = Profiles[k]; Profiles.Remove(k); string key = BoxBox.Library.Slug(g.Name); if (!Profiles.ContainsKey(key)) Profiles[key] = g; }
            }
            GpuBad = Math.Max(0, GpuBad); GpuOffset = GpuLimits.Offset(GpuBad > 0 ? Math.Min(GpuOffset, Math.Max(0, GpuBad - 30)) : GpuOffset);
            if (Overlay < 0 || Overlay > BoxBox.Hud.Own) Overlay = 0; if (Corner < 0 || Corner > 3) Corner = 0; if (Hud == null) { Hud = new Hud(); Hud.X = Corner % 2 * 100; Hud.Y = Corner / 2 * 100; } Hud.Repair(); if (TestSeconds != 30 && TestSeconds != 120) TestSeconds = 60;
            Layout = Math.Max(Layout, 4); Palette = BoxBox.Palette.All[0].Id; Shape = Form.All[0].Id; // both are read only so that an older file opens: the identity is one, and any other name goes back to it
            Effect = EffectInfo.Get(Effect).Id;
            Fps = Fps <= 8 ? 8 : (Fps <= 20 ? 15 : 30);
            IdleMinutes = Math.Max(0, IdleMinutes);
            if (Level < 1 || Level > 4) Level = 4;
            foreach (EffectInfo e in EffectInfo.All)
            {
                EffectSettings s = For(e.Id); Rgb c;
                if (s.Colors == null) s.Colors = new List<string>();
                s.Colors.RemoveAll(delegate(string x) { return !Rgb.TryHex(x, out c); });
                for (int i = s.Colors.Count; i < e.Defaults.Length && (e.Colors != 8 || s.Colors.Count == 0); i++) s.Colors.Add(e.Defaults[i]);
                s.Speed = Math.Max(0, Math.Min(100, s.Speed)); s.Brightness = Math.Max(0, Math.Min(100, s.Brightness));
            }
        }

        public static Config Load(string file)
        {
            Store.Rescue(Path.GetDirectoryName(Path.GetFullPath(file))); bool open = true; try { if (Store.There(file)) return Store.Parsed<Config>(file, delegate(string s) { if (!Store.Sound(s)) throw new InvalidDataException(); return Parse(s); }); } catch (IOException) { open = false; } catch (UnauthorizedAccessException) { open = false; } catch (Exception) { Store.Aside(file); }
            if (!open || File.Exists(file)) { try { if (Store.Whole(file + Store.Copy)) return Parse(File.ReadAllText(file + Store.Copy)); } catch (Exception) { } /* the settings of a moment before are better than none */ }
            Config c = Parse(""); c.Language = "auto"; return c;
        }
        public static Config Parse(string json) { Config c = Store.Js().Deserialize<Config>(json) ?? new Config(); c.Repair(); return c; }
        public string Json() { return Store.Js().Serialize(this); }
        public Config Clone() { return Parse(Json()); }
    }

    /// Live readings an effect may need. Levels are 0..1.
    public sealed class Inputs
    {
        public double Key, Audio, Cpu, Heat; public int Presses;
        public Rgb[] Screen = { new Rgb(), new Rgb(), new Rgb() };
    }

    public sealed class Renderer
    {
        double phase, flash, nextFlash, audio, cpu, hue, hueTarget; int breath, presses = -1;
        readonly double[] ember = { .5, .5, .5 }; readonly Rgb[] screen = new Rgb[3];
        readonly Random random;
        public Renderer(int seed) { random = new Random(seed); }

        public static double Rate(double speed) { return 0.15 * Math.Pow(20, speed / 100); } // 0.15x .. 3x

        static Rgb Along(Rgb[] p, double x) // open gradient, 0..1
        {
            if (p.Length == 1) return p[0];
            double at = Rgb.Clamp(x) * (p.Length - 1); int i = Math.Min((int)at, p.Length - 2);
            return Rgb.Mix(p[i], p[i + 1], at - i);
        }
        static Rgb Loop(Rgb[] p, double x) // closed gradient
        {
            double at = (x - Math.Floor(x)) * p.Length; int i = (int)at % p.Length;
            return Rgb.Mix(p[i], p[(i + 1) % p.Length], at - (int)at);
        }

        public Rgb[] Frame(string id, EffectSettings s, Inputs input, double dt, int zones)
        {
            double rate = Rate(s.Speed), dir = s.Reverse ? -1 : 1;
            Rgb[] p = new Rgb[Math.Max(1, s.Colors.Count)];
            for (int i = 0; i < s.Colors.Count; i++) Rgb.TryHex(s.Colors[i], out p[i]);
            Rgb first = p[0], second = p.Length > 1 ? p[1] : p[0];
            Rgb[] o = new Rgb[zones];
            phase += dt * rate;

            if (id == "breath")
            {
                double cycle = phase * 0.4;
                if (cycle >= 1) { phase = (cycle % 1) / 0.4; breath++; cycle %= 1; }
                double level = Math.Pow((1 - Math.Cos(cycle * 2 * Math.PI)) / 2, 1.8);
                for (int z = 0; z < zones; z++) o[z] = p[breath % p.Length].Scale(level);
            }
            else if (id == "storm")
            {
                nextFlash -= dt * rate;
                if (nextFlash <= 0)
                {
                    flash = 1;
                    nextFlash = random.NextDouble() < .45 ? .12 + random.NextDouble() * .12 : 1.5 + random.NextDouble() * 5;
                }
                for (int z = 0; z < zones; z++) o[z] = Rgb.Mix(first, second, flash);
                flash *= Math.Exp(-dt * 9);
            }
            else if (id == "audio")
            {
                audio = Math.Max(input.Audio, audio * Math.Exp(-dt * 6 * rate));
                for (int z = 0; z < zones; z++) o[z] = Rgb.Mix(first, second, Math.Pow(audio, 1.3));
            }
            else if (id == "aurora")
            {
                double at = .5 + .5 * Math.Sin(phase * .9 + 1.7 * Math.Sin(phase * .37)), level = .775 + .225 * Math.Sin(phase * 1.3 + Math.Sin(phase * .53));
                for (int z = 0; z < zones; z++) o[z] = Along(p, at).Scale(level);
            }
            else if (id == "heart")
            {
                double beat = phase * 1.5 % 1, strong = (beat - .15) / .06, weak = (beat - .42) / .08;
                double level = Math.Exp(-strong * strong) + .6 * Math.Exp(-weak * weak);
                for (int z = 0; z < zones; z++) o[z] = Rgb.Mix(first, second, level);
            }
            else if (id == "keys")
            {
                if (presses >= 0) hueTarget += (input.Presses - presses) * .09;
                presses = input.Presses; hue += (hueTarget - hue) * (1 - Math.Exp(-dt * 12 * rate));
                for (int z = 0; z < zones; z++) o[z] = Rgb.Hsv(hue, 1, .5 + .5 * input.Key);
            }
            else if (id == "cpu" || id == "heat")
            {
                cpu += ((id == "cpu" ? input.Cpu : input.Heat) - cpu) * (1 - Math.Exp(-dt * 2 * rate));
                for (int z = 0; z < zones; z++) o[z] = Along(p, cpu);
            }
            else for (int z = 0; z < zones; z++)
            {
                double x = zones == 1 ? 0 : z / 3.0;
                switch (id)
                {
                    case "wave": o[z] = Rgb.Hsv(phase * .2 - x * dir * .8, 1, 1); break;
                    case "palette": o[z] = Loop(p, phase * .2 - x * dir * .8); break;
                    case "typing": o[z] = Rgb.Mix(first, second, input.Key); break;
                    case "screen": screen[z] = Rgb.Mix(screen[z], input.Screen[zones == 1 ? 1 : z], 1 - Math.Exp(-dt * 5 * rate)); o[z] = screen[z]; break;
                    case "fire":
                        ember[z] += (random.NextDouble() - ember[z]) * (1 - Math.Exp(-dt * 14 * rate));
                        o[z] = Rgb.Mix(first, second, ember[z]).Scale(.35 + .65 * ember[z]); break;
                    default: o[z] = first; break;
                }
            }
            for (int z = 0; z < zones; z++) o[z] = o[z].Scale(s.Brightness / 100);
            return o;
        }
    }

    /// Runs the current effect on its own thread. Each firmware call costs about 5 ms of processor time, so the
    /// loop sends only visible changes and sleeps for longer whenever the light is standing still.
    public sealed class Engine : IDisposable
    {
        readonly ILights lights; readonly Sensors sensors; readonly Thread thread; readonly object gate = new object(); readonly int zones;
        readonly AutoResetEvent wake = new AutoResetEvent(false); volatile bool stopping, locked, refresh; public volatile bool Gentle; Config config; double dim = 1;
        public volatile string Failure; public Action<Rgb[], string> Report; public Func<double> Idle = delegate { return Sensors.IdleSeconds(); }; internal Func<bool> Dark = delegate { return Eyes.Dark; };
        Rgb[] shown = { new Rgb(), new Rgb(), new Rgb() };
        public Engine(ILights l, Sensors s, Config c) { lights = l; sensors = s; config = c.Clone(); zones = l.KeyboardType == 2 ? 3 : 1; thread = new Thread(Run, 256 * 1024); thread.IsBackground = true; thread.Priority = ThreadPriority.AboveNormal; /* it sleeps almost all the time, and has to wake on time when the computer is busy */ }
        public void Start() { thread.Start(); }
        public void Wake() { wake.Set(); }
        public void Apply(Config c) { Config copy = c.Clone(); lock (gate) config = copy; wake.Set(); }
        public void Locked(bool v) { locked = v; wake.Set(); }
        /// Another user of Windows has the screen: the light is of the program of that one, and not a colour leaves here, not even black.
        public bool Yielded { set { if (yielded == value) return; if (!value) refresh = true; yielded = value; wake.Set(); } } volatile bool yielded;
        public void Refresh() { refresh = true; wake.Set(); }
        public Rgb[] Shown { get { lock (gate) return (Rgb[])shown.Clone(); } }

        /// Largest difference in any channel between two firmware words.
        public static int Distance(uint a, uint b)
        {
            int d = 0; for (int s = 0; s < 24; s += 8) d = Math.Max(d, Math.Abs((int)(a >> s & 255) - (int)(b >> s & 255)));
            return d;
        }

        [DllImport("kernel32")] static extern IntPtr GetCurrentThread(); [DllImport("kernel32")] static extern bool GetThreadTimes(IntPtr t, out long born, out long gone, out long kernel, out long user);
        /// Processor time of this thread so far, in milliseconds.
        static double Spent() { long a, b, k, u; return GetThreadTimes(GetCurrentThread(), out a, out b, out k, out u) ? (k + u) / 10000.0 : 0; }

        void Run()
        {
            Config done = null; double cost = 0, spent = Spent(); int turns = 0; // done: the settings of the last colour sent; cost: what each colour costs on this computer
            Renderer renderer = new Renderer(Environment.TickCount); string last = null; uint[] sent = new uint[3], previous = new uint[3]; int level = 0, failures = 0;
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); double before = 0, resend = 0, still = 0, due = -1; bool blind = lights.KeyboardType == 0 && lights.Error != null; /* no keyboard of ours here: the colours are only for the other things on the desk */
            using (Metre pace = new Metre(wake)) while (!stopping)
            {
                Config c; double real = clock.Elapsed.TotalSeconds, now = due >= 0 && real - due < .25 ? Math.Max(before, due) : real, passed = now - before, dt = Math.Min(.25, passed); before = now;
                lock (gate) c = config;
                if (c.Effect != last) { renderer = new Renderer(Environment.TickCount); last = c.Effect; still = 0; }
                if (!c.Has("keys") || yielded) { last = null; due = -1; wake.WaitOne(); before = clock.Elapsed.TotalSeconds; continue; } // left out: the light is not touched
                EffectSettings s = c.For(c.Effect);
                bool visible = c.On && !locked && (c.IdleMinutes == 0 || Idle() < c.IdleMinutes * 60);
                if (c == done && !refresh && failures == 0 && Repose.Holds(c.Effect, Dark(), visible && dim == 1)) { due = -1; wake.WaitOne(5000); before = clock.Elapsed.TotalSeconds; continue; } // the screen coming back, or a new setting, wakes it at once
                done = c; if (++turns >= 150) { double all_ = Spent(); cost = (all_ - spent) / turns; spent = all_; turns = 0; } // the clock of Windows for this counts in steps of 16 ms, so it takes many colours to know
                dim = Rgb.Clamp(dim + (visible ? dt : -dt) * 2.5);
                Rgb[] frame = dim > 0 ? renderer.Frame(c.Effect, s, sensors.Read(c.Effect, dt, Renderer.Rate(s.Speed)), dt, zones) : new Rgb[zones];
                for (int z = 0; z < zones; z++) frame[z] = frame[z].Scale(dim);

                // Repeat now and then so the light comes back if another program changed it.
                resend -= passed; bool force = refresh || resend <= 0; if (force) { refresh = false; resend = 30; }
                // Sent only when it changes, so the Fn brightness keys keep working afterwards.
                if (level != c.Level && !blind) { level = c.Level; try { lights.SetLevel(level); } catch (Exception e) { Failure = e.Message; } }
                still += passed;
                for (int z = 0; z < zones; z++)
                {
                    uint word = Firmware.Pack(lights.KeyboardType, z, frame[z]); bool settled = word == previous[z]; previous[z] = word;
                    if (!settled) still = 0;
                    // Tiny steps wait until they add up to something the eye can see, or until the color stops moving.
                    if (!force && (word == sent[z] || (!settled && !Repose.Steady(c.Effect) && Distance(word, sent[z]) < 3))) continue;
                    sent[z] = word; if (blind) continue; bool ok = false; string why = Lang.T("O firmware recusou o comando de cor.");
                    try { ok = lights.Set(z, frame[z]); } catch (Exception e) { why = e.Message; }
                    failures = ok ? 0 : failures + 1; if (failures == 0) Failure = null; else if (failures == 10) Failure = why;
                }
                Rgb[] all = zones == 3 ? frame : new Rgb[] { frame[0], frame[0], frame[0] };
                lock (gate) shown = all;
                if (Report != null) Report(all, Failure);

                double alone = Idle(); // each color costs about 2 ms inside the maker's driver, so nobody at the computer means fewer of them
                double step = 1.0 / Repose.Even(Repose.Light(c.Fps, Gentle, alone, c.Effect, s.Speed, s.Colors.Count, cost), c.Effect, s.Speed, s.Brightness / 100), wait = -1;
                if (failures >= 10) wait = 2; else if (blind && !c.Match) wait = 10; // do not hammer a firmware that is saying no, nor work for nobody: there is no light of ours to change
                else if (still > .5) wait = Repose.Still(c.Effect, visible, dim, locked || !c.On);
                if (wait > 0) { due = -1; wake.WaitOne((int)Math.Max(1, wait * 1000)); continue; }
                real = clock.Elapsed.TotalSeconds; due = Metre.Next(now, real, step); if (pace.Wait(due - real)) due = -1;
            }
        }

        public void Dispose()
        {
            stopping = true; wake.Set(); if (!thread.Join(2000)) return;
            // Leave a steady color behind instead of a frozen animation frame.
            Config c; lock (gate) c = config; if (!c.Has("keys") || yielded) return; EffectSettings s = c.For(c.Effect); Rgb rest;
            if (s.Colors.Count == 0 || !Rgb.TryHex(s.Colors[s.Colors.Count > 1 && c.Effect != "breath" ? 1 : 0], out rest)) rest = new Rgb(0, .8, 1);
            if (!c.On) rest = new Rgb();
            for (int z = 0; z < zones; z++) lights.Set(z, rest.Scale(s.Brightness / 100));
        }
    }
}
