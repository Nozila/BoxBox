using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// The fans of some computers only know automatic and maximum. This does the useful part of a curve with those two: full speed near the limit of any of the two chips, and automatic again only when both have cooled well below it, so that the noise does not come and go.
    sealed class Breeze
    {
        double up, down; public bool On { get; private set; }
        public void See(double cpu, double cpuTop, double gpu, double gpuTop, double passed)
        {
            bool near = cpu > 0 && cpu >= cpuTop - 6 || gpu > 0 && gpu >= gpuTop - 4, far = (cpu <= 0 || cpu < cpuTop - 15) && (gpu <= 0 || gpu < gpuTop - 12) && (cpu > 0 || gpu > 0); up = near ? up + passed : 0; down = far ? down + passed : 0; if (!On && up >= 5) On = true; else if (On && down >= 45) On = false;
        }
    }
    /// Notices that a game is drawing and no frame is being counted, so that the screens say it instead of promising a number that is not coming.
    sealed class Lamp
    {
        double dark; public bool Dark { get { return dark >= 20; } }
        /// busy: the game is in front and the graphics chip is working.
        public bool Add(bool busy, double fps, double seconds) { if (fps > 0) dark = 0; else if (busy) dark += seconds; return Dark; }
    }

    /// One reading of the machine. Negative numbers mean "not known right now".
    public sealed class Stats
    {
        public double CpuTemp { get; set; } public double CpuMhz { get; set; } public double CpuWatts { get; set; } public double CpuUse { get; set; }
        public double GpuTemp { get; set; } public double GpuMhz { get; set; } public double GpuWatts { get; set; } public double GpuUse { get; set; } public double VideoMhz { get; set; } public int FanShare { get; set; } public double Lag { get; set; } // clock of its memory; its fans in percent; milliseconds from a command to the frame leaving the game; -1 = not known
        public double FreeGb { get; set; } public double TotalGb { get; set; }
        public double Ceiling { get; set; } public bool CpuHot { get; set; } public bool GpuHot { get; set; } public bool GpuPower { get; set; }
        public bool GpuSpare { get; set; }       // the driver lowered the clock for lack of work
        public int Mode { get; set; }            // firmware power mode, 2 = performance
        public bool Ts { get; set; }             // ThrottleStop is running
        public string Game { get; set; }         // file name of the game being followed
        public string Stopped { get; set; }      // the time of the last reading, when they stopped coming; only the panel over the game writes it, in its own copy
        public string Name { get; set; }         // the same game, as people call it
        public string Key { get; set; }          // its identity, the same for all of its programs
        public string Part { get; set; }         // "Campanha", "Online" or null
        public int Played { get; set; }          // seconds since it opened
        public double Fps { get; set; } public double Low { get; set; } public double Worst { get; set; } public double Stutters { get; set; } public double Mean { get; set; } public double Lowest { get; set; } /* average and 0.1% of the match so far, 0 or less = not yet */ // worst frame of the last second in ms, stutters since it opened
        public int[] Usual { get; set; } public int[] Peaks { get; set; } // last two minutes, tenths of a millisecond
        public int ClockLimit { get; set; } public string Thermo { get; set; } // MHz asked by the thermostat; off, ready, holding, ts, battery or refused
        public int LearnPairs { get; set; } public string LearnVerdict { get; set; } public double LearnGain { get; set; }
        public int Offset { get; set; } public int Cap { get; set; } // in force on the graphics chip right now
        public bool Ready { get; set; }          // the elevated part is installed and current
        public bool Tuning { get; set; } public int TunePercent { get; set; } public string TuneText { get; set; }
        public string Peak { get; set; } public double PeakUse { get; set; } public string PeakTime { get; set; } // who used the graphics chip the most in the last minutes, outside a game
        public List<string> Heavy { get; set; }  // helper programs holding the most memory
        public string Candidate { get; set; }    // last full screen program that is not known as a game
        public LampSeen[] Followers { get; set; } public string Lamps { get; set; } // the other things that follow the light of the keyboard, said to the person
        public int MouseLeft { get; set; } // battery of the wireless mouse, only when it is low; -1 = fine or not known
        public string Problem { get; set; } public bool Dark { get; set; } // Dark: the game has been drawing for a while and no frame was counted
        public const int NoMargin = 99;          // degrees left until NVIDIA's own limit for normal use; negative means past it
        public int Margin { get; set; } public int ShutAt { get; set; } public int Held { get; set; } // Held: the clock was chosen by the user or by the stability mode
        public bool Careful { get; set; } /* held because the AI is working on a chip that already fell */ public bool Steady { get; set; } public double Ahead { get; set; } // temperature of the graphics chip expected in a minute, -1 while the forecast is on trial
        public int Fans { get; set; } public int FanCpu { get; set; } public int FanGpu { get; set; } // 1 = told to run at maximum; rpm, -1 = not known
        public double Core { get; set; } public int[] Cores { get; set; } // busiest logical processor and all of them, percent
        public int[] Clocks { get; set; } public int[] Away { get; set; } public double Share { get; set; } public string ShareBy { get; set; } [ScriptIgnore] public double[] Tops; // of each logical processor: MHz now, and 1 when Windows put it away; how far the small cores go against the fast ones and where that came from (Ratio); the highest of each kind in this reading, percent
        public int Locked { get; set; }          // the frame rate the game is being held at, 0 = none
        public string Dlss { get; set; } public string Made { get; set; } public string Reflex { get; set; } // what the game has written in its own file, null = not known
        [ScriptIgnore] public string Exe;        // full path of the game
        public double VideoUsed { get; set; } public double VideoTotal { get; set; } // memory of the graphics chip, GB
        public int Hz { get; set; } public bool Unplugged { get; set; } public double Lately { get; set; } // fastest rate of the screen; stutters in the last seconds
        public int[][] Past { get; set; } [System.Web.Script.Serialization.ScriptIgnore] public string Spoken { get; set; } /* what the assistant is saying over the game; not part of the readings */ public Stats Aside(string text) { Stats s = (Stats)MemberwiseClone(); s.Spoken = text; return s; } public string Say { get; set; } public string SayMore { get; set; } public int SayKind { get; set; } public List<Warn> Warns { get; set; } public int Turn { get; set; } // filled by Watcher: Warns is everything wrong now, Turn the one being shown
        public int Test { get; set; } public int TestLeft { get; set; } public string TestText { get; set; } // benchmark: 0 nothing, 1 waiting, 2 recording, 3 result
        public string CpuHold { get; set; } public double CpuPromise { get; set; } public int CpuWhy { get; set; } public int CpuMarks { get; set; } // what holds the processor (Rein.Reasons); the least any core promises against its own normal, percent; the marks that explain a drop, and all the marks there are
        public double Rest1 { get; set; } public double Rest2 { get; set; } public double Rest3 { get; set; } public double Idle { get; set; } public int Parked { get; set; } // share of the time in each level of rest, percent; cores put away by Windows
        public int Charge { get; set; }          // battery limit in force, 0 = none, -1 = not available
        public TapeState Tape { get; set; } // the recorder, null while it is not in use
        public Stats() { CpuHold = ""; CpuPromise = Rest1 = Rest2 = Rest3 = Idle = -1; CpuMarks = Parked = -1; Core = Ahead = VideoUsed = VideoMhz = Lag = FanShare = -1; MouseLeft = FanCpu = FanGpu = Charge = -1; Margin = NoMargin; ShutAt = -5; Worst = Stutters = -1; Thermo = "off"; Usual = Peaks = new int[0]; CpuTemp = CpuMhz = CpuWatts = CpuUse = GpuTemp = GpuMhz = GpuWatts = GpuUse = FreeGb = TotalGb = Fps = Low = Mode = -1; Heavy = new List<string>(); }

        public const double LowMemory = 1.5;
        /// Why there is no frame rate, in the words of the screens. fresh: the part with permission already listens to both sources.
        public string NoFrames(bool fresh) { return !Ready ? Lang.T("Libere a parte com permissão em Início para eu contar os quadros.") : !Dark ? Lang.T("Ainda estou contando os primeiros quadros.") : fresh ? Lang.T("O Windows não está informando os quadros deste jogo. O resto continua medido.") : Lang.T("Este jogo não informa os quadros do jeito que o contador instalado lê. Em Início, atualize a parte com permissão."); }
        /// "gpu", "cpu", or "" when nothing clearly holds the game back. The use percentage alone misleads: with little to
        /// do the driver lowers the chip's own clock, and a slow clock looks busy. That case is GpuSpare.
        public string Limit()
        {
            if (Game == null || GpuUse < 0) return ""; if (Locked > 0) return "lock"; if (Cap > 0 && Held == 0) return "cpu";
            bool spare = GpuSpare || GpuUse < 88; if (spare) return CpuHot ? "cpu" : ""; return GpuUse >= 95 ? "gpu" : "";
        }
        public string Headline()
        {
            if (Game == null) return Lang.T("Nenhum jogo aberto");
            if (GpuUse < 0) return Lang.T("Sem leitura da placa de vídeo");
            if (Cap > 0 && Held == 0) return Lang.T("A placa de vídeo está cedendo calor para o processador");
            string l = Limit(); if (l == "lock") return Hz >= Locked * 1.15 ? Lang.T("Preso em ") + Locked + Lang.T(" FPS por um limite") : Lang.T("Estável em ") + Locked + " FPS"; if (l == "gpu") return Lang.T("A placa de vídeo é o limite agora"); if (l == "cpu") return Lang.T("O processador é o limite agora");
            return GpuSpare || GpuUse < 88 ? Lang.T("A placa de vídeo está sobrando") : Lang.T("Processador e placa de vídeo equilibrados");
        }
        public string Detail()
        {
            if (Game == null) return Lang.T("Abra um jogo para ver quem está segurando o desempenho.");
            CultureInfo br = Lang.Culture; string s = "", l = Limit(), clock = GpuMhz > 0 ? (GpuMhz / 1000).ToString("0.0", br) + " GHz" : "";
            if (Cap > 0 && Held == 0) s = Lang.T("O processador é o limite neste jogo. A placa está em até ") + Cap + Lang.T(" MHz, o bastante para o que ele consegue mandar.");
            else if (l == "lock") s = Lang.T("A placa trabalha a ") + GpuUse.ToString("0") + Lang.T("% em ") + clock + (Hz >= Locked * 1.15 ? Lang.T(". Quem segura é o limite do jogo, o V-Sync ou o driver, e a sua tela vai a ") + Hz + " Hz." : Lang.T(", e o FPS não sai do lugar.")); else if (l == "gpu") s = Held > 0 ? Lang.T("Ela está presa em até ") + Held + " MHz" + (Steady ? Lang.T(" pelo modo estabilidade.") : Lang.T(", como você escolheu.")) : GpuHot ? Lang.T("Ela está reduzindo o clock por calor.") : GpuPower ? Lang.T("Ela chegou ao limite de potência.") : Lang.T("Mais processador não aumentaria o FPS neste momento.");
            else if (l == "cpu") s = Lang.T("Ele está no teto de temperatura. ") + (GpuSpare ? Lang.T("A placa está sobrando e já baixou o próprio clock para ") + clock + ". " : Lang.T("A placa está sobrando. ")) + Lang.T("Se o jogo tem limite de FPS ou V-Sync, isso é normal.");
            else if (GpuUse >= 0 && (GpuSpare || GpuUse < 88)) s = Lang.T("Pode ser limite de FPS, V-Sync, menu, carregamento ou o processador.");
            else if (GpuUse >= 0) s = Lang.T("Nenhum dos dois está sobrando muito.");
            if (FreeGb >= 0 && FreeGb < LowMemory && !(Say ?? "").StartsWith(Lang.T("Pouca RAM"))) s += Lang.T(" Restam só ") + FreeGb.ToString("0.0", br) + Lang.T(" GB de RAM, o que pode causar travadas.") + (Heavy.Count > 0 ? Lang.T(" Fora o jogo, quem mais ocupa: ") + string.Join(", ", Heavy.ToArray()) + "." : "");
            if (Near && !(Say ?? "").StartsWith(Lang.T("Placa perto"))) s += Lang.T(" A placa está a ") + (Margin <= ShutAt ? "0" : (Margin - ShutAt).ToString()) + Lang.T(" °C da faixa em que a NVIDIA prevê desligar."); return s.Trim();
        }
        /// Within two degrees of where NVIDIA says the chip switches itself off.
        public bool Near { get { return Margin != NoMargin && Margin <= ShutAt + 2; } }
        public string Json() { return Store.Js().Serialize(this); }
        public static Stats Parse(string json) { return string.IsNullOrEmpty(json) ? new Stats() : Store.Js().Deserialize<Stats>(json) ?? new Stats(); }
    }

    /// Averages of one match, so that two configurations can be compared with numbers.
    public sealed class Session
    {
        public string Game { get; set; } public string Start { get; set; } public int Seconds { get; set; }
        public string Id { get; set; } public string Part { get; set; } public string When { get; set; } public string File { get; set; }
        public bool Cut { get; set; }            // the notebook or the driver went down in the middle
        public double Stutters { get; set; }     // per minute
        public double Warm { get; set; } public double Hot { get; set; } // seconds with the graphics chip past its limit for normal use, and near switching off
        double exact, stuttersAt = -1, stutters;
        public double CpuTemp { get; set; } public double CpuMhz { get; set; } public double CpuWatts { get; set; }
        public double GpuTemp { get; set; } public double GpuMhz { get; set; } public double GpuWatts { get; set; }
        public string Name { get; set; } public double Fps { get; set; } public double Low { get; set; } public double Capped { get; set; } public int Offset { get; set; }
        public double GpuLimit { get; set; } public double CpuLimit { get; set; } public double LowMemory { get; set; } public double Lock { get; set; } public int LockedAt { get; set; } // share of the time, 0..1; Lock: held at LockedAt frames per second
        public double HeldHeat { get; set; } public double HeldPower { get; set; } public double Deep { get; set; } public double Promise { get; set; } public double CpuSeen { get; set; } public string CpuSign { get; set; } /* the choices for the processor in force, "" = none */ public string CardSign { get; set; } /* the same for the graphics card; null = not known */ // processor: share of the time held by heat and by energy, and in deep rest; the least it promised, percent; seconds with a reading
        readonly int[] counts = new int[15];
        static double Mean(double old, double v, ref int n) { if (v < 0) return old; n++; return old + (v - old) / n; }
        public static List<Session> Load(string file)
        {
            try { if (System.IO.File.Exists(file)) { List<Session> l = Store.Js().Deserialize<List<Session>>(Store.Text(file)) ?? new List<Session>(); l.RemoveAll(delegate(Session s) { return s == null; }); foreach (Session s in l) if (s.Id == null) s.Id = Library.Slug(s.Title()); return l; } }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Exception) { try { System.IO.File.Copy(file, file + ".invalido", true); } catch (IOException) { } catch (UnauthorizedAccessException) { } } return new List<Session>();
        }
        public void Add(Stats s, double seconds)
        {
            exact += seconds; Seconds = (int)Math.Round(exact); if (s.Stutters >= 0) { if (stuttersAt >= 0 && s.Stutters > stuttersAt) stutters += s.Stutters - stuttersAt; stuttersAt = s.Stutters; Stutters = stutters / Math.Max(1, exact / 60); }
            if (s.GpuTemp >= Usage.Limit) Warm += seconds; if (s.GpuTemp >= Usage.Danger || s.Near) Hot += seconds;
            CpuTemp = Mean(CpuTemp, s.CpuTemp, ref counts[0]); CpuMhz = Mean(CpuMhz, s.CpuMhz, ref counts[1]); CpuWatts = Mean(CpuWatts, s.CpuWatts, ref counts[2]);
            GpuTemp = Mean(GpuTemp, s.GpuTemp, ref counts[3]); GpuMhz = Mean(GpuMhz, s.GpuMhz, ref counts[4]); GpuWatts = Mean(GpuWatts, s.GpuWatts, ref counts[5]);
            Fps = Mean(Fps, s.Fps, ref counts[9]); Low = Mean(Low, s.Low, ref counts[10]); Capped = Mean(Capped, s.Cap > 0 ? 1 : 0, ref counts[11]); Offset = Math.Max(Offset, s.Offset);
            if (!string.IsNullOrEmpty(s.CpuHold)) { double all = CpuSeen + seconds; HeldHeat += ((Rein.Hot(s.CpuHold) ? 1 : 0) - HeldHeat) * seconds / all; HeldPower += ((Rein.Fed(s.CpuHold) ? 1 : 0) - HeldPower) * seconds / all; CpuSeen = all; if (s.CpuPromise > 0) Promise = Promise <= 0 ? s.CpuPromise : Math.Min(Promise, s.CpuPromise); } Deep = Mean(Deep, s.Rest3 < 0 ? -1 : s.Rest3 / 100, ref counts[13]);
            GpuLimit = Mean(GpuLimit, s.GpuUse < 0 ? -1 : s.Limit() == "gpu" ? 1 : 0, ref counts[6]);
            CpuLimit = Mean(CpuLimit, s.GpuUse < 0 ? -1 : s.Limit() == "cpu" ? 1 : 0, ref counts[7]);
            Lock = Mean(Lock, s.GpuUse < 0 ? -1 : s.Locked > 0 ? 1 : 0, ref counts[12]); if (s.Locked > 0) LockedAt = s.Locked; LowMemory = Mean(LowMemory, s.FreeGb < 0 ? -1 : s.FreeGb < Stats.LowMemory ? 1 : 0, ref counts[8]);
        }
        /// "gpu", "cpu" or "" when neither held the game back for most of the time.
        public string Limit() { return Lock >= .4 && Lock >= GpuLimit && Lock >= CpuLimit ? "lock" : GpuLimit >= .5 ? "gpu" : CpuLimit >= .5 ? "cpu" : ""; }
        public string Title() { return Name ?? Path.GetFileNameWithoutExtension(Game); }
    }

    /// NVIDIA's own library. Asking it anything keeps the graphics chip awake, so it is only used on demand.
    sealed partial class Nvidia
    {
        [StructLayout(LayoutKind.Sequential)] struct Use { public uint Gpu, Memory; }
        [DllImport("nvml", EntryPoint = "nvmlInit_v2")] static extern int Init();
        [DllImport("nvml", EntryPoint = "nvmlShutdown")] static extern int Shutdown();
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] static extern int Handle(uint i, out IntPtr d);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetUtilizationRates")] static extern int Utilization(IntPtr d, out Use u);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetTemperature")] static extern int Temperature(IntPtr d, int sensor, out uint t);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetPowerUsage")] static extern int Power(IntPtr d, out uint mw);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetMaxClockInfo")] static extern int Highest(IntPtr d, int kind, out uint mhz);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetClockInfo")] static extern int Clock(IntPtr d, int kind, out uint mhz);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetCurrentClocksThrottleReasons")] static extern int Reasons(IntPtr d, out ulong r);
        [StructLayout(LayoutKind.Sequential)] struct Shift { public uint Version, Kind, State; public int Value, Min, Max; }
        [DllImport("nvml", EntryPoint = "nvmlDeviceSetClockOffsets")] static extern int SetOffset(IntPtr d, ref Shift s);
        [DllImport("nvml", EntryPoint = "nvmlDeviceSetGpuLockedClocks")] static extern int SetCap(IntPtr d, uint min, uint max);
        [DllImport("nvml", EntryPoint = "nvmlDeviceResetGpuLockedClocks")] static extern int ClearCap(IntPtr d);
        [StructLayout(LayoutKind.Sequential)] struct Room { public uint Version; public int Left; }
        [StructLayout(LayoutKind.Sequential)] struct Field { public uint Id, Scope; public long Time, Delay; public uint Type, Result; public long Value; }
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetMarginTemperature")] static extern int MarginOf(IntPtr d, ref Room r);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetFieldValues")] static extern int Fields(IntPtr d, int n, [In, Out] Field[] f);
        [StructLayout(LayoutKind.Sequential)] struct Space { public ulong Total, Free, Used; } [DllImport("nvml", EntryPoint = "nvmlDeviceGetMemoryInfo")] static extern int MemoryOf(IntPtr d, out Space m);
        public bool Missing { get { return broken; } } IntPtr device; bool open, broken, noMargin; int shut = int.MinValue;
        bool Open()
        {
            if (!CardLib.Same()) { broken = true; open = false; return false; } if (broken || open) return open; if (Init() != 0) { broken = true; return false; } open = true;
            if (Handle(0, out device) != 0) { Close(); broken = true; } else try { uint most; if (Highest(device, 0, out most) == 0) GpuLimits.Learn((int)most, true); } catch (EntryPointNotFoundException) { } return open;
        }
        /// Only the elevated helper may, through GpuHand, which knows what is in force and in which order they go. Both vanish by themselves on a restart.
        [HandleProcessCorruptedStateExceptions] public int Shifted(int offset)
        {
            try { if (!Open()) return 999; Shift s = new Shift(); s.Version = 24 | 1 << 24; s.Value = GpuLimits.Offset(offset); return SetOffset(device, ref s); } // graphics clock, state P0
            catch (AccessViolationException) { CardLib.Fell(); broken = true; return 995; } catch (DllNotFoundException) { return 998; } catch (EntryPointNotFoundException) { return 997; }
        }
        [HandleProcessCorruptedStateExceptions] public int Capped(int cap)
        {
            try { if (!Open()) return 999; cap = GpuLimits.Cap(cap); return cap > 0 ? SetCap(device, 210, (uint)cap) : ClearCap(device); }
            catch (AccessViolationException) { CardLib.Fell(); broken = true; return 995; } catch (DllNotFoundException) { return 998; } catch (EntryPointNotFoundException) { return 997; }
        }
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetClockOffsets")] static extern int GetOffset(IntPtr d, ref Shift s); [DllImport("nvml", EntryPoint = "nvmlDeviceGetPowerManagementLimitConstraints")] static extern int PowerRange(IntPtr d, out uint least, out uint most); [DllImport("nvml", EntryPoint = "nvmlDeviceSetPowerManagementLimit")] static extern int PowerSet(IntPtr d, uint mw);
        /// How far the memory may go and how many watts the chip takes, 0 when the driver does not let it change.
        public struct Span { public int Memory, Least, Watts, Fans, FanLeast, WarmLeast, WarmMost, WarmNow; } // Fans: how many this card lets a program drive; none in most notebooks
        [HandleProcessCorruptedStateExceptions] public Span Reach() { Span r = new Span(); try { if (!Open()) return r; Shift s = new Shift(); s.Version = 24 | 1 << 24; s.Kind = 2; if (GetOffset(device, ref s) == 0) r.Memory = Math.Max(0, s.Max); uint a, b; if (PowerRange(device, out a, out b) == 0 && b > a) { r.Least = (int)a / 1000; r.Watts = (int)b / 1000; } uint n, low, high; if (FanCount(device, out n) == 0 && n > 0 && FanRange(device, out low, out high) == 0 && high > low) { r.Fans = (int)n; r.FanLeast = (int)low; } int[] w = WarmRange(); r.WarmLeast = w[0]; r.WarmMost = w[1]; r.WarmNow = w[2]; } catch (AccessViolationException) { CardLib.Fell(); broken = true; return new Span(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } return r; }
        /// Only the elevated helper may. watts: share of the most this chip takes; 0 leaves it the way it came. What was never changed is never written.
        [HandleProcessCorruptedStateExceptions] public int Memory(int memory)
        {
            try { if (!Open()) return 999; if (memory <= 0 && !moved) return 0; Shift s = new Shift(); s.Version = 24 | 1 << 24; s.Kind = 2; s.Value = Math.Min(GpuLimits.Memory(memory), Reach().Memory); int e = SetOffset(device, ref s); moved = memory > 0 || e != 0; return e; }
            catch (AccessViolationException) { CardLib.Fell(); broken = true; return 995; } catch (DllNotFoundException) { return 998; } catch (EntryPointNotFoundException) { return 997; }
        }
        [HandleProcessCorruptedStateExceptions] public int Watts(int watts)
        {
            try { if (!Open()) return 999; if (watts <= 0 && !held) return 0; Span r = Reach(); if (r.Watts <= 0) return 0; if (full == 0) PowerNow(device, out full); uint to = watts > 0 ? (uint)Math.Max(r.Least, r.Watts * watts / 100) * 1000 : full; int e = to == 0 ? 0 : PowerSet(device, to); held = watts > 0 || e != 0; return e; }
            catch (AccessViolationException) { CardLib.Fell(); broken = true; return 995; } catch (DllNotFoundException) { return 998; } catch (EntryPointNotFoundException) { return 997; }
        }
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetPowerManagementLimit")] static extern int PowerNow(IntPtr d, out uint mw); [DllImport("nvml", EntryPoint = "nvmlDeviceGetEnforcedPowerLimit")] static extern int PowerReal(IntPtr d, out uint mw); readonly double[] watts = { -1, -1 }, steady = { -1, 0 }; double limit = -1; bool moved, held; uint full; // full: the limit found before the first change
        double used; Stopwatch usedAge;
        /// Did the driver restart? 15: the chip is gone. 999 alone is not enough: driver 610.88 gives it for the use in one of each four questions, while everything else is answered, and the whole card went blank on the screen because of that.
        internal static bool Restarted(int use, int heat) { return use == 15 || use == 999 && heat != 0; }
        [HandleProcessCorruptedStateExceptions] public void Read(Stats s)
        {
            if (broken) return;
            try
            {
                if (!Open()) return;
                Use u; uint v; ulong r; int first = Utilization(device, out u);
                uint heat; int warm = Temperature(device, 0, out heat); if (Restarted(first, warm)) { Close(); return; } // open it again next time
                if (first == 0) { s.GpuUse = used = u.Gpu; usedAge = Stopwatch.StartNew(); } else if (usedAge != null && usedAge.ElapsedMilliseconds < 15000) s.GpuUse = used;
                if (warm == 0) s.GpuTemp = heat;
                Left(s); Space m; if (MemoryOf(device, out m) == 0) { s.VideoUsed = m.Used / 1073741824.0; s.VideoTotal = m.Total / 1073741824.0; } if (limit <= 0) { uint now, set, least, most; int a = PowerReal(device, out now), b = PowerNow(device, out set), c = PowerRange(device, out least, out most); limit = Cards.Ceiling(a == 0 ? now : 0, b == 0 ? set : 0, c == 0 ? most : 0); } /* asked again until it answers: a card that is waking up does not */ bool odd = false; if (Power(device, out v) == 0) { odd = limit > 0 && v / 1000.0 > limit * 2; double w = Cards.Steady(steady, Cards.Sane(watts, v / 1000.0, limit)); if (w >= 0) s.GpuWatts = w; }
                if (Clock(device, 0, out v) == 0) s.GpuMhz = v; Aside(s);
                if (Reasons(device, out r) == 0) { s.GpuHot = (r & 0x60) != 0; s.GpuPower = (r & 0x84) != 0 && !odd; /* "at the limit" comes together with the 590 W that are not there */ s.GpuSpare = (r & 1) != 0; }
            }
            catch (AccessViolationException) { CardLib.Fell(); broken = true; } catch (DllNotFoundException) { broken = true; }
            catch (EntryPointNotFoundException) { broken = true; }
        }
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetNumFans")] static extern int FanCount(IntPtr d, out uint n); [DllImport("nvml", EntryPoint = "nvmlDeviceGetMinMaxFanSpeed")] static extern int FanRange(IntPtr d, out uint least, out uint most); [DllImport("nvml", EntryPoint = "nvmlDeviceSetFanSpeed_v2")] static extern int FanSet(IntPtr d, uint fan, uint percent); [DllImport("nvml", EntryPoint = "nvmlDeviceSetDefaultFanSpeed_v2")] static extern int FanFree(IntPtr d, uint fan);
        uint blowing; int blown = -1;
        /// Only the elevated helper may. NVIDIA warns that from the first order on the temperature is ours to watch, so any doubt gives the fans back to the card. Percent, or the error with the sign changed.
        [HandleProcessCorruptedStateExceptions] public int Blow(FanLine line)
        {
            try
            {
                if (!Open()) return -999; uint n, least, most, t; int r = FanCount(device, out n); if (r != 0 || n == 0) return -(r == 0 ? 3 : r); if (FanRange(device, out least, out most) != 0) { least = 30; most = 100; } r = Temperature(device, 0, out t); if (r != 0) return -r; int v = line.At(t, (int)least, Usage.Limit); if (v < 0) return -2; v = Math.Min(v, (int)most); if (v == blown) return v;
                blowing = n; for (uint i = 0; i < n; i++) if ((r = FanSet(device, i, (uint)v)) != 0) return -r; return blown = v;
            }
            catch (AccessViolationException) { CardLib.Fell(); broken = true; return -995; } catch (DllNotFoundException) { return -998; } catch (EntryPointNotFoundException) { return -997; }
        }
        /// The fans go back to the card itself.
        [HandleProcessCorruptedStateExceptions] public void Calm() { blown = -1; if (blowing == 0) return; try { if (Open()) for (uint i = 0; i < blowing; i++) FanFree(device, i); } catch (AccessViolationException) { CardLib.Fell(); broken = true; blowing = 0; } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } blowing = 0; }
        /// Older drivers do not have it; then the rest goes on without it.
        void Left(Stats s)
        {
            if (noMargin) return; try
            {
                if (shut == int.MinValue) { Field[] f = { new Field() }; f[0].Id = 193; shut = Fields(device, 1, f) == 0 && f[0].Result == 0 && (int)f[0].Value < 0 ? (int)f[0].Value : -5; }
                Room r = new Room(); r.Version = 8 | 1 << 24; if (MarginOf(device, ref r) == 0) { s.Margin = r.Left; s.ShutAt = shut; if (s.GpuTemp > 0) Usage.Learn((int)s.GpuTemp + r.Left, (int)s.GpuTemp + r.Left - shut, true); } else noMargin = true;
            }
            catch (EntryPointNotFoundException) { noMargin = true; }
        }
        [HandleProcessCorruptedStateExceptions] public void Close() { if (open) { open = false; if (CardLib.Same()) try { Shutdown(); } catch (AccessViolationException) { CardLib.Fell(); broken = true; } } }
    }

    /// Windows' own counters: watts, clock and use of the processor, without a driver and without administrator rights.
    sealed class Counters : IDisposable
    {
        [StructLayout(LayoutKind.Explicit)] struct Value { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Number; }
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter); // same names in any Windows language
        [DllImport("pdh")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh")] static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out Value v);
        [DllImport("pdh")] static extern uint PdhCloseQuery(IntPtr query);
        IntPtr query, zones; readonly IntPtr packages; readonly IntPtr zone, watts, use, nominal, pace, promise, marks, parked, rest1, rest2, rest3, idle; readonly Zones unknown = new Zones(); readonly IntPtr[] cores = new IntPtr[Math.Min(64, Environment.ProcessorCount)]; Stopwatch age;
        public Counters()
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out zones) != 0 || PdhAddEnglishCounter(zones, Machine.Known ? @"\Thermal Zone Information(\_TZ.TZ0)\High Precision Temperature" : @"\Thermal Zone Information(*)\High Precision Temperature", IntPtr.Zero, out zone) != 0) zone = IntPtr.Zero;
            if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) { query = IntPtr.Zero; return; }
            watts = Add(@"\Energy Meter(RAPL_Package0_PKG)\Power"); if (watts == IntPtr.Zero) packages = Add(@"\Energy Meter(*)\Power"); use = Add(@"\Processor Information(_Total)\% Processor Time"); nominal = Add(@"\Processor Information(0,0)\Processor Frequency");
            for (int i = 0; i < cores.Length; i++) cores[i] = Add(@"\Processor Information(0," + i + @")\% Processor Time");
            pace = Add(@"\Processor Information(*)\% Processor Performance"); // of the speed without boost, even while Windows shows another number as the frequency
            promise = Add(@"\Processor Information(*)\% Performance Limit"); marks = Add(@"\Processor Information(*)\Performance Limit Flags"); parked = Add(@"\Processor Information(*)\Parking Status"); rest1 = Add(@"\Processor Information(_Total)\% C1 Time"); rest2 = Add(@"\Processor Information(_Total)\% C2 Time"); rest3 = Add(@"\Processor Information(_Total)\% C3 Time"); idle = Add(@"\Processor Information(_Total)\% Idle Time");
        }
        internal readonly Rein Rein = new Rein(); static List<KeyValuePair<string, double>> Every(IntPtr c) { List<KeyValuePair<string, double>> l = new List<KeyValuePair<string, double>>(); Adapter.Each(c, delegate(string n, double v) { l.Add(new KeyValuePair<string, double>(n, v)); }); return l; }
        IntPtr Add(string path) { IntPtr c; return PdhAddEnglishCounter(query, path, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero; }
        static double Get(IntPtr c) { Value v; return c != IntPtr.Zero && PdhGetFormattedCounterValue(c, 0x8200, IntPtr.Zero, out v) == 0 && v.Status <= 1 ? v.Number : -1; }
        /// The processor temperature as Windows knows it, or -1.
        public double Temperature() { if (zone == IntPtr.Zero || PdhCollectQueryData(zones) != 0) return -1; if (!Machine.Known) { List<KeyValuePair<string, double>> l = new List<KeyValuePair<string, double>>(); Adapter.Each(zone, delegate(string n, double v) { l.Add(new KeyValuePair<string, double>(n, v)); }); return unknown.Take(l); } double t = Math.Round(Get(zone) / 10 - 273.15); return t >= 15 && t <= 110 ? t : -1; }
        public void Read(Stats s)
        {
            if (query == IntPtr.Zero || PdhCollectQueryData(query) != 0) return;
            bool first = age == null || age.ElapsedMilliseconds > 10000; age = Stopwatch.StartNew(); if (first) return; // every value is a difference between two readings
            double w = packages == IntPtr.Zero ? Get(watts) : Package(packages), mhz = Get(nominal); if (w >= 0) s.CpuWatts = w / 1000; s.CpuUse = Get(use); s.Cores = new int[cores.Length]; for (int i = 0; i < cores.Length; i++) { double c = Math.Max(0, Math.Min(100, Get(cores[i]))); s.Cores[i] = (int)Math.Round(c); s.Core = Math.Max(s.Core, c); }
            Rein.Cores(s, Every(promise), Every(marks)); s.Rest1 = Get(rest1); s.Rest2 = Get(rest2); s.Rest3 = Get(rest3); s.Idle = Get(idle); if (parked != IntPtr.Zero) { s.Parked = 0; s.Away = new int[cores.Length]; foreach (KeyValuePair<string, double> p in Every(parked)) if (p.Key.IndexOf("_Total", StringComparison.OrdinalIgnoreCase) < 0 && p.Value > 0) { s.Parked++; int at = Rein.First(p.Key); if (at >= 0 && at < cores.Length) s.Away[at] = 1; } }
            Dictionary<string, double> now = new Dictionary<string, double>(); foreach (KeyValuePair<string, double> p in Every(pace)) if (p.Value > 0) now[p.Key] = p.Value; double full = Chip.Promise > 0 ? Chip.Promise : mhz; if (now.Count == 0 || full <= 0) return; // the "frequency" of a thread drops now and then to that of a slower state, and multiplying by it told less clock than there was
            s.Clocks = new int[cores.Length]; for (int i = 0; i < cores.Length; i++) { double v; if (now.TryGetValue("0," + i, out v)) s.Clocks[i] = (int)Math.Round(v * full / 100); } double fast = Heart.Fast(Heart.Here, now); if (fast < 0) { double sum = 0; int n = 0; foreach (KeyValuePair<string, double> p in now) if (Rein.First(p.Key) >= 0) { sum += p.Value; n++; } fast = n == 0 ? -1 : sum / n; } if (fast > 0) s.CpuMhz = fast * full / 100; s.Tops = Heart.Peaks(Heart.Here, now);
        }
        /// The meter of the whole processor on boards that give it another name.
        static double Package(IntPtr c) { double best = -1; Adapter.Each(c, delegate(string n, double v) { string u = (n ?? "").ToUpperInvariant(); if (u.Contains("PKG") || u.Contains("PACKAGE") || u.Contains("SOCKET")) best = Math.Max(best, v); }); return best; }
        public void Dispose() { if (zones != IntPtr.Zero) { PdhCloseQuery(zones); zones = IntPtr.Zero; } if (query != IntPtr.Zero) { PdhCloseQuery(query); query = IntPtr.Zero; } }
    }

    public sealed class ThrottleStop
    {
        [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int n);
        /// Works for elevated and protected programs too: it asks only for the name, never for access to the program.
        public static string PathOf(int id)
        {
            IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return null;
            try { StringBuilder s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : null; } finally { CloseHandle(h); }
        }
        public static string Running()
        {
            string found = null; foreach (Process p in Process.GetProcessesByName("ThrottleStop")) using (p) found = found ?? PathOf(p.Id) ?? "";
            return found;
        }
        public const string TaskName = @"BoxBox\ThrottleStop";
        public static string Kept { get { return Path.Combine(Setup.New, @"ThrottleStop\ThrottleStop.exe"); } }
        public static string Prepared { get { return Setup.Old ? Path.Combine(Before.Folder, @"ThrottleStop\ThrottleStop.exe") : Kept; } }

        /// Temperature at which this ThrottleStop makes the processor slow down: 100 minus the offset of the saved profile.
        public static double Ceiling(string exe)
        {
            string profile = "0"; Dictionary<string, string> v = new Dictionary<string, string>();
            try { foreach (string l in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(exe), "ThrottleStop.ini"))) { int e = l.IndexOf('='); if (e > 0) v[l.Substring(0, e).Trim()] = l.Substring(e + 1).Trim(); } }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            string x; int offset; if (v.TryGetValue("Profile", out x)) profile = x;
            if (!v.TryGetValue("PROCHOT_Offset" + profile, out x) || !x.StartsWith("0x") || !int.TryParse(x.Substring(2), NumberStyles.HexNumber, null, out offset) || offset < 0 || offset > 40) return 100;
            return v.TryGetValue("PROCHOT_Activate", out x) && x == "0" ? 100 : 100 - offset;
        }

        /// Keeps the ThrottleStop of the person in a folder only administrators can change, from where a task opens it without
        /// the permission prompt. Leaving it in Documents would let any program swap the file and gain full access.
        public static int Install(string exe)
        {
            if (!Valid(exe)) return 2; if (!string.Equals(Path.GetFullPath(exe), Kept, StringComparison.OrdinalIgnoreCase)) Custody.Take(exe, Path.GetDirectoryName(Kept)); return 0; // refused: the rest of the part with permission does not wait for it, and the page says why
        }
        public static bool Valid(string exe) { return exe != null && File.Exists(exe) && Path.GetFileName(exe).Equals("ThrottleStop.exe", StringComparison.OrdinalIgnoreCase); }
        /// Only the prepared copy is opened by itself, because it is the only one that never interrupts with a prompt.
        public static bool Start() { return File.Exists(Prepared) && Setup.RunTask(Setup.Old ? Before.TsTask : TaskName); }
    }

    /// What is in front of the user, and how much of the graphics chip a program is using.
    static class Front
    {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr w, out int id);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out Rect r);
        [DllImport("user32")] static extern int GetSystemMetrics(int i);
        public static int Program(out bool full)
        {
            int id; Rect r; IntPtr w = GetForegroundWindow(); full = false; if (w == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(w, out id); full = GetWindowRect(w, out r) && r.L <= 0 && r.T <= 0 && r.R >= GetSystemMetrics(0) && r.B >= GetSystemMetrics(1); return id;
        }
    }

    /// 3D work of one program, in percent. Only exists while an unknown full screen program is being looked at.
    sealed class Busy : IDisposable
    {
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
        [DllImport("pdh")] static extern uint PdhCloseQuery(IntPtr query);
        IntPtr query, counter; int id;
        public double Use(int process)
        {
            if (process != id) { Dispose(); id = process; if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0 || PdhAddEnglishCounter(query, @"\GPU Engine(pid_" + process + @"_*engtype_3D)\Utilization Percentage", IntPtr.Zero, out counter) != 0) { counter = IntPtr.Zero; return 0; } PdhCollectQueryData(query); return 0; }
            if (counter == IntPtr.Zero || PdhCollectQueryData(query) != 0) return 0; uint size = 0, n; PdhGetFormattedCounterArray(counter, 0x200, ref size, out n, IntPtr.Zero); if (size == 0 || size > 1 << 20) return 0;
            IntPtr b = Marshal.AllocHGlobal((int)size); try { double sum = 0; if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out n, b) != 0) return 0; for (int i = 0; i < n; i++) if (Marshal.ReadInt32(b, i * 24 + 8) <= 1) sum += BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16)); return sum; } finally { Marshal.FreeHGlobal(b); }
        }
        public void Dispose() { if (query != IntPtr.Zero) PdhCloseQuery(query); query = counter = IntPtr.Zero; id = 0; }
    }

    /// Follows the machine from its own slow thread. Without a game or the window open it only looks at which program is
    /// in front and at the temperature, every three seconds.
    public sealed class Monitor : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] sealed class MemoryInfo { public uint Size = 64, Load; public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, Extended; }
        [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In, Out] MemoryInfo m);
        readonly IPower firmware; readonly IGpu control; readonly IClockLimit plan; internal CpuPlan Choices; internal CardKeeper Card; readonly Thermostat thermostat; readonly Tamer tamer; readonly Thermometer meter; double temperature = -1; readonly string folder, file; readonly Thread thread; readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Ratio ratio; readonly Forecast forecast; readonly Nvidia gpu = new Nvidia(); readonly Adapter other = new Adapter(); readonly Counters counters = new Counters(); readonly Busy busy = new Busy(); readonly Balancer balance = new Balancer(); readonly Background background = new Background(); readonly Recorder recorder; readonly Learner learner; readonly Shelf shelf;
        readonly List<Session> sessions = new List<Session>(); readonly List<string> heavy = new List<string>(); readonly List<int> usual = new List<int>(), peaks = new List<int>();
        bool held_; volatile bool stopping, watching, again; volatile Config config; volatile int gameId; Found found; Session session; string game, candidate, problem, ts, ceilingOf, thermo = "off"; DateTime opened; bool shifted, allowed = true, refusal; int before = -1, chosen = -1; double ceiling = 100, suspicion, scanIn = 12, over; bool learnt;
        readonly Written written = new Written(); Lamp lamp = new Lamp(); string path; Stopwatch swept, tsAge; readonly Stopwatch ceilingAge = Stopwatch.StartNew(); Thread scan;
        public Action<Stats> Report; public Action<string, string> Met; public Action<string> Learned; public Action<int, string> Lowered; public Action<int> Clean; public Action<Failure> Broke; public Action<int> Scorched; public Func<bool> Tuning; public Action<bool> Playing; public Action<Stats> Extra;
        internal Session Current { get { return session; } } public bool InGame { get { return gameId != 0; } }
        public string FailureFile { get { return Path.Combine(folder, "falhas.json"); } } public string History { get { return Path.Combine(folder, "historico"); } }
        string Marker { get { return Path.Combine(folder, "ajuste-em-uso"); } }
        /// The notebook went down while the undervolt was on. Taken as a sign that it was too much.
        public bool Interrupted { get { return File.Exists(Marker); } }
        /// What stayed in force because the program closed with a game open, null when nothing had to.
        public Handover After { get; private set; } /// A game is open, also one that is not in front since the program opened.
        public bool Held { get { return GameId != 0 || Behind; } }
        Handover owed; bool unsettled; volatile int behind; bool Behind { get { if (behind != 0 && Handover.PathOf(behind) == null) behind = 0; return behind != 0; } } // behind: a game that was already open when the program opened, and is not in front yet
        void Mark(bool on) { if (on == shifted) return; shifted = on; try { if (on) File.WriteAllText(Marker, ""); else File.Delete(Marker); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public void ForgetInterruption() { try { File.Delete(Marker); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        /// limit may be null: then the processor is never touched.
        public Monitor(IPower p, IGpu g, IClockLimit limit, Config c, string sessionFile)
        {
            if (limit is PowerPlan) Choices = new CpuPlan(Path.Combine(Path.GetDirectoryName(sessionFile), "energia-original.json"), new WindowsPlans()); if (limit is PowerPlan) cardFile = Path.Combine(Path.GetDirectoryName(sessionFile), "placa-original.json"); firmware = p; control = g; plan = limit; thermostat = limit == null ? null : new Thermostat(limit); config = c.Clone(); tamer = new Tamer(Path.Combine(Path.GetDirectoryName(sessionFile), "termostato.json"), Chip.Name); if (thermostat != null) thermostat.Use(tamer.Use); chosen = config.PowerMode; meter = new Thermometer(delegate { return firmware.CpuTemperature; }, counters.Temperature); /* elsewhere that sensor may be some other part of the board */ file = sessionFile; folder = Path.GetDirectoryName(file);
            recorder = new Recorder(History); learner = new Learner(Path.Combine(folder, "aprendido.json")); forecast = new Forecast(Path.Combine(folder, "previsao.json")); ratio = new Ratio(Path.Combine(folder, "nucleos.json"), Chip.Name, Chip.Mixed); if (limit is PowerPlan) Chip.Share = ratio.Share; shelf = new Shelf(Path.Combine(folder, "jogos.json"));
            thread = new Thread(Run, 512 * 1024); thread.IsBackground = true; thread.Priority = ThreadPriority.AboveNormal; // it holds the temperature, so a full processor must not starve it
            sessions.AddRange(Session.Load(file));
        }
        public void Start() { thread.Start(); }
        public void Apply(Config c) { Config was = config; config = c.Clone(); if (was.Steady != c.Steady || was.GpuOffset != c.GpuOffset || was.GpuTune != c.GpuTune) scanIn = 4; wake.Set(); }
        public bool Watching { set { if (watching != value) { watching = value; wake.Set(); } } }
        public double Temperature { get { return Interlocked.CompareExchange(ref temperature, 0, 0); } }
        /// The readout on the taskbar is on screen, so the numbers have to be fresh even with nothing going on.
        public bool Seen { set { if (seen != value) { seen = value; if (value) wake.Set(); } } }
        /// The window is open, even if nobody can see it: the complete reading rests, but heat and the clock limit are looked at as often as before.
        public bool Opened { set { if (openedWindow != value) { openedWindow = value; if (value) wake.Set(); } } } volatile bool openedWindow;
        /// After sleep the board goes back to its own choices.
        public void Resend() { resend = true; wake.Set(); }
        /// Another user of Windows has the screen. The fans of the notebook go back to automatic at once and nothing else is asked. The card is different: with a game open an order may make the driver fall, so what is there stays as it is until the game closes and the card rests.
        public bool Yielded { set { if (yielded == value) return; yielded = value; wake.Set(); } } volatile bool yielded; bool gave, due; double calm = -1; int left_ = -1; internal Func<double> Use_; internal bool Owing { get { return due; } }
        /// Only the card is asked: the whole reading also counts who was heavy, and it is already done once in each round.
        double Busy_() { Stats s = new Stats(); gpu.Read(s); if (gpu.Missing) other.Read(s); return s.GpuUse; }
        void Hold_() { IPart p = control as IPart; if (p != null) p.Hold(); }
        internal void Yield_(double passed)
        {
            if (yielded != gave)
            {
                gave = yielded; if (gave) { if (thermostat != null) thermostat.Off(); if (fansMax) { Trail.Did("cooler 0"); if (firmware.SetFans(false)) fansMax = false; } }
                else { int to = gameId != 0 ? before >= 0 ? 2 : -1 : Behind ? -1 : config.PowerMode >= 0 ? config.PowerMode : left_; left_ = -1; resend = false; chosen = gameId == 0 && !Behind ? config.PowerMode : chosen; if (to >= 0) Send(to); else Cool(true); } // whoever was there may have chosen another mode
            }
            if (yielded && gameId != 0) Hold_(); if (gameId != 0 || careful && !yielded || Tuning != null && Tuning()) due = false; if (!due) return;
            Hold_(); if (Behind) { calm = -1; return; } /* open, only not in front: a menu is not the end of the match */ double use = Use_ != null ? Use_() : Busy_(); calm = Parting.Calm(use, calm, passed); if (calm < Parting.Rest) return; due = false; calm = -1; control.Release(); if (Card != null) { Card.Set(null, "", false); if (Card.Left || Card.Owes) Card.Restore(); } // the game that closed was of this user, and the other one may have another open: the card has to be resting
        }
        internal static string Behind_ { get { return Lang.T("Outro usuário do Windows está na tela. As luzes, as ventoinhas e a placa ficam com ele, e a escuta da voz está parada. Volto a cuidar de tudo quando você voltar."); } }
        public Action<Config, Stats> Glance; public Action<Config, Stats, bool, double> Testing; readonly Watcher watcher = new Watcher(); int hz; Stopwatch hzAge; public int GameId { get { return gameId != 0 ? gameId : near; } } volatile int near; // near: a game in front while the part for games is off, which only matters to keep the agent away from it
        volatile bool seen, resend; int real = -1, modeSaved = -2, fansSaved = -2, charge = -1, chargeAsked = -1, fanWanted = -1; bool fansMax; Stopwatch chargeAge;
        bool Send(int mode) { Trail.Did("modo " + mode); if (!firmware.SetMode(mode)) return false; real = mode; Cool(true); return true; }
        readonly Breeze breeze = new Breeze(); double chipHeat = -1;
        /// Sent only when something changes, so another program that sets the fans afterwards is respected.
        void Cool(bool again) { bool max = config.FanMode == 2 || config.FanMode == 1 && gameId != 0 || config.FanMode == 3 && breeze.On; if (max == fansMax && !(again && max) || gameId == 0 && Behind || yielded) return; Trail.Did("cooler " + (max ? 1 : 0)); if (firmware.SetFans(max)) fansMax = max; else problem = Lang.T("O firmware não aceitou o comando das ventoinhas."); }
        /// What is really in force: the last thing sent from here, unless the Fn keys or the vendor's app changed it later.
        void Panel(Stats s)
        {
            if (panelAge == null || panelAge.ElapsedMilliseconds >= Repose.Panel(watching || gameId != 0, seen, seen ? Sensors.IdleSeconds() : 0, Eyes.Dark)) { panelAge = Stopwatch.StartNew(); Panel_(); } // only the Fn keys or the app of the maker change these two, so with nobody looking there is no hurry
            if (chargeAge == null || chargeAge.ElapsedMilliseconds > 30000) { chargeAge = Stopwatch.StartNew(); charge = firmware.Charge; } int[] rpm = firmware.Fans; if (rpm != null) { s.FanCpu = rpm[0]; s.FanGpu = rpm[1]; } s.Mode = real; s.Fans = fansMax ? 1 : 0; s.Charge = charge; s.Steady = config.Steady; s.CpuTemp = temperature;
        }
        Stopwatch panelAge;
        void Panel_()
        {
            int m = firmware.Mode, f = firmware.FansSaved; if (m != modeSaved) { if (modeSaved != -2 || real < 0) real = m; modeSaved = m; } if (f != fansSaved) { if (fansSaved != -2) fansMax = f == 1; fansSaved = f; }
        }
        void Board()
        {
            if (yielded) return; if (resend) { resend = false; if (real >= 0 && (gameId != 0 || config.PowerMode >= 0)) Send(real); else Cool(true); } if (fanWanted != config.FanMode) { fanWanted = config.FanMode; Cool(false); }
            if (config.Charge >= 0 && config.Charge != chargeAsked) { int now = firmware.Charge; if (now >= 0) { chargeAsked = config.Charge; if (now != config.Charge && !firmware.SetCharge(config.Charge)) problem = Lang.T("O firmware não aceitou o limite de carga da bateria."); chargeAge = null; } }
        }
        static bool Plugged { get { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline; } }
        void FindTs(int age) { if (tsAge == null || tsAge.ElapsedMilliseconds > age) { ts = ThrottleStop.Running(); tsAge = Stopwatch.StartNew(); } } // listing every program is the expensive part
        /// Nothing going on: the graphics chip is left asleep, and only what costs almost nothing is read.
        Stats Quiet() { Stats s = new Stats(); FindTs(120000); Panel(s); s.Ts = ts != null; s.Thermo = thermostat == null || !config.Thermostat ? "off" : s.Ts ? "ts" : !Plugged ? "battery" : thermostat.Obeyed ? "ready" : "refused"; return s; }
        public void Resume() { wake.Set(); }
        public void CompareAgain() { again = true; wake.Set(); }

        void Run()
        {
            Trail.Home = folder; Trail.Begin(DateTime.Now); if (plan != null) plan.Restore(); if (Choices != null) Choices.Restore(); FindCard(); Recover(); Settling();
            Ledger.Edit(folder, delegate(Ledger l) { l.Begun(DateTime.Now); }); watcher.Turns.Began = delegate(Warn w, Stats s) { Ledger.Edit(folder, delegate(Ledger l) { l.Begin(w, s.Key ?? s.Game, s.Name ?? s.Game, Watcher.Measure(w.Id, s), DateTime.Now); }); }; watcher.Turns.Ended = delegate(string id, Stats s, int seconds, bool left) { Ledger.Edit(folder, delegate(Ledger l) { l.End(id, s.Key ?? s.Game, Watcher.Measure(id, s), seconds, left, DateTime.Now); }); };
            if (Chip.Mixed) ThreadPool.QueueUserWorkItem(delegate { try { told = (int)(Ratio.Ask(Heart.Here, Chip.Told ? Chip.Top : 0) * 10000); } catch (Exception) { } }); // without it, only the measuring is left
            Stopwatch clock = Stopwatch.StartNew(); double last = 0, look = -3, cool = 0, ports = -60, unread = 0; bool warm = false; Signs signs = new Signs();
            while (!stopping)
            {
                try
                {
                    double now = clock.Elapsed.TotalSeconds, passed = Math.Min(10, now - last); last = now; Interlocked.Exchange(ref temperature, meter.Read(passed, config.Ceiling)); if (now - look >= 2.9) { Look(now - look); signs.Front(Ahead(), now - look); look = now; } if (now - ports >= 60) { ports = now; Ports.Tell(Ports.Now(), Trail.Set); }
                    Trail.Beat(DateTime.Now, Repose.Alive(Eyes.Dark, gameId != 0 || Behind, held_)); Trail.Set("jogo", gameId == 0 ? "" : game); Trail.Set("energia", Plugged ? "tomada" : "bateria"); bool card = Motor.OnCard(); /* the AI of this computer keeps the chip awake, and rests by the temperature it is told */ Trail.Set("leitura", !gpu.Missing && (watching || gameId != 0 || warm || card) ? "placa" : ""); meter.Often = watching; Yield_(passed); Board(); if (gameId == 0 && Behind) { IPart part = control as IPart; if (part != null) part.Stay(); } else if (gameId == 0 && unsettled && !yielded) Settle(); if (chosen != config.PowerMode && !(gameId == 0 && Behind) && !yielded) { chosen = config.PowerMode; if (chosen >= 0) { if (gameId == 0 || before < 0) Send(chosen); else before = chosen; } }
                    if (scanIn > 0 && (scanIn -= passed) <= 0) Scan(); if ((unread += passed) > 21600 && gameId == 0) { unread = 0; Scan(); } /* a computer that stays on for days still has to be read */ Brake(card, DateTime.Now); held_ = card; Relearn(passed);
                    if (watching || gameId != 0 || warm || card)
                    {
                        Stats s = Read(); chipHeat = s.GpuTemp; signs.See(s, passed, DateTime.Now); bool front = gameId != 0 && InFront(); s.Locked = Watcher.Locked(front ? usual.ToArray() : null); s.Exe = path; Heat(s, passed); Ratio_(s, passed); counters.Rein.Judge(s, passed); Drive(s, front, passed); if (careful) { s.Careful = true; if (s.Cap > 0) s.Held = s.Cap; }
                        if (gameId != 0) { if (front) { session.Add(s, passed); recorder.Add(s, passed); forecast.Add(s, passed); s.Ahead = forecast.Next; Trace(s); s.Usual = usual.ToArray(); s.Peaks = peaks.ToArray(); } else { recorder.Skip(passed); forecast.Break(); } }
                        s.Usual = usual.ToArray(); s.Peaks = peaks.ToArray(); watcher.Add(s); if (Testing != null) Testing(config, s, front, passed); if (Report != null) Report(s); if (Glance != null) Glance(config, s);
                    }
                    else { chipHeat = -1; signs.See(null, passed, DateTime.Now); gpu.Close(); if (Report != null) Report(new Stats { CpuTemp = temperature, Problem = yielded ? Behind_ : null }); /* the last reading does not stay there as if it were of now: a card that had cooled went on being told as hot */ if (Glance != null) Glance(config, config.Strip ? Quiet() : new Stats()); }
                    breeze.See(temperature, config.Ceiling, chipHeat, Usage.Limit, passed); if (config.FanMode == 3) Cool(false);
                    bool hot = thermostat != null && config.Thermostat && (thermostat.Limit > 0 || temperature >= config.Ceiling - 6); cool = hot ? 0 : cool + passed; warm = Stays(warm, hot, cool); // near the limit it would open and close the graphics chip again and again
                }
                catch (Exception e) { problem = e.Message; }
                wake.WaitOne(Pace(watching || openedWindow, gameId != 0, warm || held_, seen, seen ? Sensors.IdleSeconds() : 0));
            }
            Trail.End(DateTime.Now); End(true); Leave_(); if (Choices != null) Choices.Restore(); if (Card != null) { if (After != null && (After.Card != null || After.Rest)) Card.Let(); else Card.Dispose(); Card = null; } if (thermostat != null) thermostat.Off(); if (fansMax && (After == null || After.Pid == 0) && !Behind) { Trail.Did("cooler 0"); firmware.SetFans(false); } gpu.Close(); other.Dispose(); busy.Dispose();
        }
        /// The first look at the computer. With a game already open nothing is sent again that is already there: the match goes on from where the program left it, or from how it is.
        internal void Settling()
        {
            Handover had = owed = Handover.Read(folder); int id = 0; bool full; if (had != null && had.Playing) { id = had.Pid; if (config.Has("games")) { Found f = new Found(had.Title, "Box Box"); f.Key = had.Key; f.Part = had.Part; if (Card != null && had.Card != null) Card.Adopt(had.Card); real = had.Sent; fansMax = had.Fans; owed = null; Handover.Gone(folder); Begin(id, had.Exe, f, had); return; } }
            if (id == 0) { id = Front.Program(out full); string p = id == 0 ? null : ThrottleStop.PathOf(id); if (p == null || Library.Identify(p, config.Games, config.Refused) == null) id = 0; } if (id != 0) { behind = id; unsettled = true; chosen = -9; real = firmware.Mode; fansMax = firmware.FansSaved == 1; return; } /* the mode of the person goes out when it closes */
            if (had != null && had.Rest && Math.Abs(had.Boot - Handover.Booted) < 120 || Card != null && (Card.Left || Card.Owes) && Presence_.Crowd()) { due = true; calm = -1; } /* what stayed on the card still waits for it to rest */ if (yielded) unsettled = true; else Settle();
        }
        void Settle()
        {
            Handover had = owed; owed = null; unsettled = false; if (had != null) { if (config.PowerMode < 0 && had.Mode >= 0 && had.Mode != had.Sent) Send(had.Mode); if (had.Fans) firmware.SetFans(false); Handover.Gone(folder); } if (Card != null && !due && (Card.Left || Card.Owes)) Card.Restore(); chosen = config.PowerMode; if (chosen >= 0) Send(chosen); else if (firmware.FansSaved == 0) firmware.SetFans(false); // nothing else sends the mode after a boot
        }
        /// How long to rest between two readings. The strip on the taskbar is read each second only while there is somebody at the computer.
        internal static int Pace(bool open, bool playing, bool warm, bool strip, double idle) { return open || playing || warm || strip && idle < 120 ? 1000 : 3000; }
        /// The file of the program in front, for the trail that stays in this computer. "" for a game, which has its own line, and for the desktop.
        string Ahead() { bool full; int id = gameId != 0 ? 0 : Front.Program(out full); string p = id == 0 ? null : ThrottleStop.PathOf(id); p = p == null ? "" : Path.GetFileName(p); return p.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) || p.Equals("BoxBox.exe", StringComparison.OrdinalIgnoreCase) ? "" : p; }
        internal bool InFront() { bool full; return Front.Program(out full) == gameId; }
        static bool Has(List<string> l, string exe) { return l != null && l.Exists(delegate(string e) { return string.Equals(e, exe, StringComparison.OrdinalIgnoreCase); }); }
        readonly Plain_ plain = new Plain_(); Found Known_(string path) { Config c = config; return plain.Ask(path, c.Games, c.Refused, DateTime.UtcNow, delegate { return Library.Identify(path, c.Games, c.Refused); }); }
        void Look(double passed)
        {
            bool off = !config.Has("games"); if (off) { if (gameId != 0) End(); bool any; int at = Front.Program(out any); string of = at == 0 ? null : ThrottleStop.PathOf(at); near = of != null && Known_(of) != null ? at : 0; return; } near = 0;
            if (gameId != 0) { string now = ThrottleStop.PathOf(gameId); if (now == null || Path.GetFileName(now) != game || Has(config.Refused, game)) End(); else return; }
            if (yielded) { suspicion = 0; return; } bool full; int id = Front.Program(out full); string path = id == 0 ? null : ThrottleStop.PathOf(id); if (path == null) { suspicion = 0; return; }
            Found f = Known_(path); if (f != null) { Begin(id, path, f); return; }
            string exe = Path.GetFileName(path); if (!full || !Library.Suspect(path) || Has(config.Refused, exe)) { suspicion = 0; busy.Dispose(); return; } if (candidate != exe) suspicion = 0; candidate = exe;
            // Full screen and drawing hard for half a minute is what a game does.
            suspicion = busy.Use(id) >= 30 ? suspicion + passed : 0; if (suspicion < 30) return; suspicion = 0; if (Learned != null) Learned(exe); f = Library.Guess(path); f.Part = Library.PartOf(path); Begin(id, path, f);
        }

        /// The thermostat only rests when ThrottleStop is doing the same job, or on battery.
        internal void Heat(Stats s, double passed)
        {
            if (thermostat == null) return; bool plugged = Plugged;
            if (!config.Thermostat || s.Ts || !plugged || yielded) { thermostat.Off(); thermo = !config.Thermostat || yielded ? "off" : s.Ts ? "ts" : "battery"; if (!config.Thermostat) { thermostat.Trust(); refusal = false; } }
            else
            {
                int was = thermostat.Limit; thermostat.Tick(s.CpuTemp, s.CpuMhz, config.Ceiling, passed); if (thermostat.Obeyed && was > 0 && thermostat.Limit > 0) { if (tamer.Add(s.CpuTemp, s.CpuMhz, config.Ceiling, thermostat.Limit == was ? 0 : 1, passed)) thermostat.Use(tamer.Use); } else tamer.Break(); thermo = !thermostat.Obeyed ? "refused" : thermostat.Limit > 0 ? "holding" : "ready";
                if (!thermostat.Obeyed && !refusal) { refusal = true; bool opens = ThrottleStop.Start(); problem = Lang.T("O Windows não obedeceu ao limite de temperatura. ") + (opens ? Lang.T("Pedi ao Windows para abrir o ThrottleStop, que cuida disso.") : Lang.T("Abra o ThrottleStop por enquanto.")); }
            }
            s.ClockLimit = thermostat.Limit; s.Thermo = thermo;
        }
        volatile int told; int heard;
        /// How far the small cores go is only learned with nothing holding the processor: a limit, heat, the battery or a choice of the person would teach a wrong proportion.
        void Ratio_(Stats s, double passed)
        {
            bool turned = false; if (told != heard) { heard = told; ratio.Told(told / 10000.0); turned = true; } bool free = s.ClockLimit == 0 && !s.Unplugged && !s.CpuHot && (s.CpuPromise < 0 || s.CpuPromise > 97) && (Choices == null || Choices.InForce == ""); if (free && s.Tops != null) turned |= ratio.Add(s.Tops[0], s.Tops[1], passed); if (turned && plan is PowerPlan) Chip.Share = ratio.Share; s.Share = ratio.Share; s.ShareBy = ratio.By;
        }
        /// Everything that is adjusted while a game runs, besides the power mode and the temperature.
        /// Reading the graphics chip wakes it, so it stops only after two minutes far from the limit.
        internal static bool Stays(bool was, bool hot, double cool) { return hot || was && cool < 120; }
        bool careful, fell; DateTime askedFell; internal bool IsCareful { get { return careful; } }
        /// With no game open, a chip that already fell on this computer works at the clock of the stability mode while the AI uses it. In a game, who decides is the game. The clock comes back like after one: only with the card at rest.
        internal void Brake(bool ai, DateTime now)
        {
            if (yielded) { if (careful && !ai) { careful = false; due = gameId == 0; calm = -1; } else if (careful) Hold_(); return; }
            bool tuning = Tuning != null && Tuning(); if (ai && Math.Abs((now - askedFell).TotalMinutes) >= 5) { askedFell = now; fell = Motor.Fallen(folder, now); }
            if (ai && fell && gameId == 0 && !tuning && control.Ready) { careful = true; control.More(0, 0); control.Want(0, GpuLimits.Steady, 0); if (control.Error != 0) problem = Lang.T("O driver da NVIDIA recusou o ajuste (código ") + control.Error + Lang.T("). A placa está no original."); return; }
            if (!careful) return; careful = false; if (gameId == 0 && !tuning) { due = true; calm = -1; }
        }
        /// The choices of the person for the processor, only with a game open. Sent when they change, never again and again.
        void Choose() { if (Choices == null || refusedCpu != null && refusedCpu == Wanted.Sign()) return; CpuSetup c = Wanted; if (Choices.Set(c)) { refusedCpu = null; if (session != null) session.CpuSign = session.CpuSign == null || session.CpuSign == c.Sign() ? c.Sign() : "misto"; } else { refusedCpu = c.Sign(); problem = Lang.T("O Windows não aceitou os ajustes do processador. Ficou tudo como estava."); } }
        string cardFile;
        /// Radeon and Arc only, and only where there is no NVIDIA: that one has its own way here.
        void FindCard() { if (cardFile == null || Card != null || DriverProfile.Present) return; string who; using (Adapter a = new Adapter()) { a.Read(new Stats()); who = Cards.Maker(a.Name); } if (who == "amd" || who == "intel") Card = new CardKeeper(cardFile, who, CardKeeper.For); }
        void Tune_()
        {
            if (Card == null) return; GameProfile p = found == null ? null : config.Game(found.Key); Dictionary<string, int> set = config.CardFor(found == null ? null : found.Key); bool on = config.GameMode && !config.Steady && (set.Count > 0 || config.GpuFans != "") && (p == null || p.Focus != "original"); Card.Set(on ? set : null, on ? config.GpuFans : "", config.CardAccepted); if (on && Card.Error != 0) problem = CardKeeper.Why(Card.Error); else if (on && Card.Clash != null) problem = Lang.T("O driver não deixou ligado, porque não funciona junto com outra escolha: ") + Card.Clash + "."; if (config.GameMode) Signed(on && Card.Error != 0 ? CardProof.Mixed : on ? CardProof.Sign(0, "", 0, 0, 0, config.GpuFans, set) : ""); if (Card.On && Card.Error == 0 && (CardKeeper.Deep(set) || config.GpuFans != "")) { tuned = true; Mark(true); } /* what only changes the picture does not take the blame for a fall */ else if (tuned) { tuned = false; Mark(false); }
        }
        bool tuned;
        /// Written with the match, so that later the ones with these choices can be compared with the ones without.
        void Signed(string sign) { if (session != null) session.CardSign = CardProof.Mark(session.CardSign, sign); }
        CpuSetup Wanted { get { return config.GameMode && found != null ? config.CpuFor(found.Key) ?? new CpuSetup() : new CpuSetup(); } } string refusedCpu;
        internal void Drive(Stats s, bool front, double seconds)
        {
            if (yielded) return; if (gameId != 0) { Choose(); Tune_(); } if (gameId == 0 || Tuning != null && Tuning()) return; if (again) { again = false; learner.Again(found.Key); }
            if (swept == null || swept.ElapsedMilliseconds > 45000) { swept = Stopwatch.StartNew(); background.Apply(config.GameMode && config.Calm, gameId, heavy); if (!config.GameMode || !config.Calm) background.Undo(); }
            bool steady = config.Steady; if (!config.GameMode && !steady || !control.Ready) { balance.Reset(); control.Release(); if (!tuned) Mark(false); return; }
            GameProfile p = config.Game(found.Key); string focus = p == null ? "auto" : p.Focus; int hold = steady ? GpuLimits.Steady : p == null ? 0 : p.MaxClock, offset = !steady && config.GpuTune && focus != "original" ? Tuner.Probation(config.GpuOffset, config.GpuClean) : 0; ICurve pen = control as ICurve; bool drawn = !steady && config.GpuTune && focus != "original" && pen != null && pen.CurveReady && config.CurveGood(); if (drawn) offset = 0; // the drawn curve takes the place of the plain one
            if (steady || focus == "original") balance.Reset();
            else if (front)
            {
                bool slack = s.CpuHot && s.GpuUse >= 0 && (s.GpuSpare || s.GpuUse < 90); allowed = focus != "auto" || (hold > 0 ? learner.Of(found.Key).Verdict == "yes" : learner.Allow(s.Fps, allowed ? balance.Cap > 0 : slack, seconds));
                if (!allowed) balance.Pause(); else { balance.Step(s, focus, seconds); if (balance.Lost < 0 && focus == "auto" && hold == 0) learner.Note(found.Key, balance.Lost); balance.Lost = 0; }
            }
            int cap = balance.Cap; if (hold > 0 && (cap == 0 || hold <= cap)) { cap = hold; if (s.Cap == hold) s.Held = hold; } over = s.Cap > 0 && s.Cap == cap && s.GpuMhz > s.Cap + 45 ? over + seconds : 0; if (over > 15) problem = Lang.T("A placa passou do clock pedido. O driver não está obedecendo ao limite.");
            bool faster = !steady && focus != "original" && config.GpuMemory > 0 && Setup.Extras; if (offset > 0 || faster || drawn) Mark(true); if (pen != null) { pen.Curve(drawn ? config.GpuCurve : ""); pen.Fans(pen.CurveReady ? config.GpuFans : ""); if (drawn && pen.CurveError != 0) problem = VoltCurve.Why(pen.CurveError); else if (config.GpuFans != "" && pen.FanError != 0) problem = Lang.T("A placa não aceitou a curva das ventoinhas (código ") + pen.FanError + Lang.T("). Ela voltou a cuidar sozinha."); } control.More(steady || focus == "original" ? 0 : config.GpuMemory, steady || focus == "original" ? 0 : p != null && p.Watts > 0 ? p.Watts : config.GpuWatts); IWarm heat = control as IWarm; int warm = steady || focus == "original" || heat == null || !heat.WarmReady ? 0 : config.GpuWarm; if (heat != null) { heat.Extra(warm, config.Hud != null && config.Hud.Pieces != null && config.Hud.Pieces.Contains("lag")); if (warm > 0 && heat.WarmError != 0) problem = Lang.T("A placa não aceitou o limite de temperatura (código ") + heat.WarmError + Lang.T("). Ela segue com o original."); } control.Want(offset, cap, gameId); s.Dark = lamp.Add(front && s.GpuUse >= 20, s.Fps, seconds); if (offset == 0 && !faster && !drawn) Mark(false); bool plain = steady || focus == "original"; Signed(control.Error != 0 || drawn && pen.CurveError != 0 ? CardProof.Mixed : CardProof.Sign(offset, drawn ? config.GpuCurve : "", faster ? config.GpuMemory : 0, plain || !Setup.Extras ? 0 : p != null && p.Watts > 0 ? p.Watts : config.GpuWatts, hold, pen != null && pen.CurveReady && pen.FanError == 0 ? config.GpuFans : "", null, warm > 0 && heat.WarmError == 0 ? warm : 0)); Learner.Notes n = learner.Of(found.Key); s.LearnPairs = n.Pairs.Count; s.LearnVerdict = n.Verdict; s.LearnGain = n.Gain;
            if (control.Error != 0) problem = Lang.T("O driver da NVIDIA recusou o ajuste (código ") + control.Error + Lang.T("). A placa está no original.");
        }
        void Trace(Stats s) { if (s.Fps <= 0) return; usual.Add((int)(10000 / s.Fps)); peaks.Add((int)(10 * Math.Max(1000 / s.Fps, s.Worst))); if (usual.Count > 120) { usual.RemoveAt(0); peaks.RemoveAt(0); } }

        internal void Begin(int id, string exe, Found f, Handover had = null)
        {
            bool open = had != null || behind == id; behind = 0; path = exe; string name = Path.GetFileName(exe); found = f; game = name; opened = DateTime.UtcNow; swept = null; balance.Reset(); if (open && !careful && control.Cap > 0) balance.Take(control.Cap); usual.Clear(); peaks.Clear(); candidate = null; problem = null; allowed = true; lamp = new Lamp(); gameId = id; if (Met != null) Met(f.Key, f.Name); if (Playing != null) Playing(true);
            session = new Session(); session.Game = name; session.Id = f.Key; session.Name = f.Name; session.Part = f.Part; session.Start = DateTime.Now.ToString(Lang.F("dd/MM HH:mm"), Lang.Culture); session.When = Store.Stamp(DateTime.Now); shelf.Opened(f, exe); recorder.Begin(f.Key, DateTime.Now); session.File = recorder.Name; learner.Begin(f.Key);
            if (!config.GameMode) { Cool(false); return; }
            // Sent even when the saved mode is already performance: after a boot the saved and the real mode may differ.
            if (had == null) had = owed; before = had != null && had.Mode >= 0 ? had.Mode : config.PowerMode >= 0 ? config.PowerMode : firmware.Mode; if (open && (owed == null && had != null ? had.Sent : firmware.Mode) == 2) { real = 2; Cool(false); } /* it was open before the program, and it is already like that */ else if (!Send(2)) { problem = Lang.T("O firmware não aceitou o modo desempenho."); before = -1; }
            if (config.StartTs && ThrottleStop.Running() == null) ThrottleStop.Start();
        }
        /// Closing with nothing of this user open and somebody else on the computer: their game may be on the card, so it goes back when the card rests, by the elevated side or by the part that waits.
        internal void Leave_()
        {
            if (After == null && Behind) // a game that was open before this program, and never came to the front: what is on the card from before stays until it ends
            {
                Handover b = After = owed ?? new Handover(); owed = null; b.Pid = behind; b.Exe = Handover.PathOf(behind); b.Boot = Handover.Booted; b.Rest = true; b.Key = b.Title = b.Part = null; if (b.Mode < 0) b.Mode = left_; if (Card != null && (Card.On || Card.Left)) { b.Brand = Card.Brand; b.Card = Card.Sign_; } IPart on = control as IPart; if (on != null) { on.Part(); b.Beat = on.Hasty; } else control.Release(); due = careful = false; if (b.Owes) b.Keep(folder); return;
            }
            if (After != null || !yielded && !Presence_.Crowd() || !due && !careful && left_ < 0 && (Card == null || !Card.On && !Card.Left)) return; Handover h = After = owed ?? new Handover(); owed = null; h.Pid = 0; h.Rest = true; h.Boot = Handover.Booted; if (left_ >= 0) h.Mode = left_; /* what the time before still owed was not given back yet */ if (Card != null && (Card.On || Card.Left)) { h.Brand = Card.Brand; h.Card = Card.Sign_; }
            if (due || careful) { IPart part = control as IPart; if (part != null) { part.Part(); h.Beat = part.Hasty; } else control.Release(); } due = careful = false; h.Keep(folder);
        }
        internal void End(bool closing = false)
        {
            if (gameId == 0) return; int id = gameId; string of = closing ? Handover.PathOf(id) : null; bool stays = of != null && string.Equals(of, path, StringComparison.OrdinalIgnoreCase); /* the game goes on without the program: what is on stays until it ends */ bool share = yielded || Presence_.Crowd(), wait = share && !stays; /* the game that closed was of this user, and another one may have theirs open: the card waits for a rest */ if (Testing != null) Testing(config, new Stats(), false, 0); gameId = 0; game = null; if (Playing != null) Playing(false); bool used = shifted; if (stays) { Handover h = After = new Handover(); h.Pid = id; h.Exe = path; h.Key = found.Key; h.Title = found.Name; h.Part = found.Part; h.Boot = Handover.Booted; h.Mode = before != real ? before : -1; h.Sent = real; h.Fans = fansMax; h.Rest = share; if (Card != null && Card.On) { h.Brand = Card.Brand; h.Card = Card.Sign_; } IPart part = control as IPart; if (part != null) { part.Part(); h.Beat = part.Hasty; } else control.Release(); h.Keep(folder); } else if (Card != null && !wait) Card.Set(null, "", false); tuned = false; if (Choices != null) Choices.Restore(); refusedCpu = null; if (wait) { due = true; calm = -1; if (yielded) { if (before >= 0 && before != 2) left_ = before; before = -1; } } else if (!stays) control.Release(); balance.Reset(); background.Undo(); heavy.Clear(); Mark(false); recorder.End(); forecast.Save(); shelf.Closed(found, (int)Math.Max(0, (DateTime.UtcNow - opened).TotalSeconds));
            if (used) { if (Tuner.DriverErrors(opened) > 0) { if (Lowered != null) Lowered(30, Lang.T("O driver de vídeo teve um erro durante o jogo. Baixei o ajuste da placa em 30 MHz.")); } else if (Clean != null && session.Seconds >= 300) Clean(session.Seconds); }
            if (!stays) { if (before >= 0 && before != 2) Send(before); before = -1; Cool(false); } // only undo what was changed here
            if (session.Hot >= 60 && Scorched != null) Scorched((int)(session.Hot / 60)); Keep(session); session = null; scanIn = 10; // Windows takes a moment to write down why a program closed
        }
        /// For the tests: a game that was already open.
        internal void Hidden_(int id) { behind = id; }
        /// They did not open at the start.
        void Matches_() { if (!Store.Shut(file)) return; List<Session> had = Session.Load(file); foreach (Session x in had) if (!sessions.Exists(delegate(Session y) { return y.When == x.When; })) sessions.Add(x); }
        internal const double Later = 120; double waited;
        /// What this computer taught and did not open when the program started: asked for again each two minutes, and never written over meanwhile. Costs nothing when everything opened.
        internal void Relearn(double passed)
        {
            if ((waited += passed) < Later) return; waited = 0; tamer.Late(); if (thermostat != null) thermostat.Use(tamer.Use); forecast.Late(); learner.Late(); shelf.Late(); Matches_(); if (ratio.Late() && plan is PowerPlan) Chip.Share = ratio.Share;
        }
        void Keep(Session s)
        {
            if (s == null || s.Seconds < 120) return; Matches_(); sessions.Insert(0, s); if (sessions.Count > 200) sessions.RemoveRange(200, sessions.Count - 200); if (!Store.Write(file, Store.Js().Serialize(sessions))) problem = Lang.T("Não consegui salvar a partida.");
        }
        /// The last match was cut by a crash: rebuild it from what had already reached the disk.
        void Recover()
        {
            try
            {
                string name = Recorder.Lost(History), key; DateTime start; if (name == null) return; if (Recorder.Split(name, out start, out key))
                {
                    List<Moment> all = Recorder.Read(Path.Combine(History, name)); if (all.Count > 0)
                    {
                        int seconds = (int)all[all.Count - 1].At; string title = shelf.Recovered(key, seconds); Session s = new Session(); s.Id = key; s.Name = title ?? key; s.Game = key; s.Start = start.ToString(Lang.F("dd/MM HH:mm"), Lang.Culture); s.When = Store.Stamp(start); s.File = name; s.Cut = true;
                        foreach (Moment m in all) s.Add(m.ToStats(), 5.5); Keep(s);
                    }
                }
                recorder.End();
            }
            catch (Exception e) { problem = e.Message; }
        }
        /// Reads what Windows wrote down since the last time. Slow, so it has its own thread.
        void Scan()
        {
            if (scan != null && scan.IsAlive || !config.Has("pc")) return; Config now = config; List<string> added = now.Games, refused = now.Refused; bool first = !learnt; learnt = true;
            scan = new Thread(delegate()
            {
                try
                {
                    bool known = File.Exists(FailureFile); List<string> logs = Usage.Folders(); List<Failure> fresh = Failures.Update(FailureFile, History, delegate(string path) { return Library.Identify(path, added, refused) ?? shelf.Named(path); }, logs); Usage.Update(Path.Combine(folder, "uso.json"), logs); Changes.Update(Path.Combine(folder, "mudancas.json"), now, DateTime.Now); Happenings.Update(folder, DateTime.Now); if (first) shelf.Learn(added, refused);
                    if (!known || Broke == null) return; Failure worst = null; foreach (Failure f in fresh) if ((DateTime.Now - f.When).TotalMinutes < 30 && f.Kind != "hardware" && (worst == null || f.Kind == "blue" || f.Kind == "driver" && worst.Kind != "blue")) worst = f; if (worst != null) Broke(worst);
                }
                catch (Exception e) { problem = Lang.T("Não consegui ler as falhas do Windows: ") + e.Message; }
            }, 1024 * 1024); scan.IsBackground = true; scan.Priority = ThreadPriority.Lowest; scan.Start();
        }
        /// All the memory of this computer, in GB. -1 when Windows does not say.
        internal static double Free(out double whole) { MemoryInfo m = new MemoryInfo(); whole = 0; if (!GlobalMemoryStatusEx(m)) return 99; whole = m.Total / 1073741824.0; return m.Free / 1073741824.0; }
        internal static double Free() { MemoryInfo m = new MemoryInfo(); return GlobalMemoryStatusEx(m) ? m.Free / 1073741824.0 : 99; }
        internal static double Ram() { MemoryInfo m = new MemoryInfo(); return GlobalMemoryStatusEx(m) ? m.Total / 1073741824.0 : -1; }
        public Stats Read()
        {
            Stats s = new Stats(); MemoryInfo m = new MemoryInfo(); if (GlobalMemoryStatusEx(m)) { s.FreeGb = m.Free / 1073741824.0; s.TotalGb = m.Total / 1073741824.0; }
            FindTs(15000); s.Ts = ts != null; if (ts != ceilingOf || ceilingAge.ElapsedMilliseconds > 30000) { ceilingOf = ts; ceiling = string.IsNullOrEmpty(ts) ? 100 : ThrottleStop.Ceiling(ts); ceilingAge.Restart(); }
            counters.Read(s); Panel(s); s.Ceiling = !s.Ts && thermostat != null && config.Thermostat && thermostat.Obeyed ? config.Ceiling : ceiling; s.CpuHot = s.CpuTemp >= s.Ceiling - 2; gpu.Read(s); if (gpu.Missing) other.Read(s); s.Unplugged = !Plugged; if (hzAge == null || hzAge.ElapsedMilliseconds > 60000) { hzAge = Stopwatch.StartNew(); hz = Watcher.Fastest(); } s.Hz = hz;
            s.Game = game; if (game != null) { s.Name = found.Name; s.Key = found.Key; s.Part = found.Part; written.Fill(s, path, found.Part); s.Played = (int)(DateTime.UtcNow - opened).TotalSeconds; } s.Fps = control.Fps; s.Low = control.Low; s.Worst = control.Worst; s.Stutters = control.Stutters; IWarm extra = control as IWarm; if (extra != null) s.Lag = extra.Lag; s.Offset = control.Offset; s.Cap = control.Cap; s.Ready = control.Ready;
            Blame.Watch(s); s.Heavy.AddRange(heavy); if (Extra != null) Extra(s); s.Candidate = candidate; if (problem != null) s.Problem = problem; if (yielded) s.Problem = Behind_; return s;
        }
        public void Dispose() { stopping = true; wake.Set(); if (thread.IsAlive) thread.Join(5000); else { gpu.Close(); busy.Dispose(); } counters.Dispose(); }
    }
}
