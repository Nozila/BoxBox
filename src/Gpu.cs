using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// What the rest of the app needs from the graphics chip. Zero always means "as NVIDIA ships it".
    public interface IGpu
    {
        bool Ready { get; }
        void Want(int offset, int cap, int game); // also the sign of life the elevated side waits for
        void Release(); void More(int memory, int watts); // MHz on the memory, share of the energy limit; 0 = as shipped
        int Offset { get; } int Cap { get; } int Error { get; } bool Alive { get; }
        double Fps { get; } double Low { get; } double Worst { get; } double Stutters { get; }
    }

    public static class GpuLimits
    {
        public const int MaxOffset = 195, MaxMemory = 1000; const int First = 3105; static int top = First; static bool told;
        /// The highest clock this chip has, in MHz, said by the chip itself. The first one this was written on only stands in until it answers.
        public static int MaxCap { get { return top; } } public static int MinCap { get { return At(1200); } } public static int Steady { get { return At(1500); } }
        /// The same point of the range of this chip that a clock was in the range of the first one, in steps of 15 like the driver has them.
        public static int At(int mhz) { return mhz <= 0 ? 0 : (int)Math.Round(mhz * (double)top / First / 15) * 15; }
        internal static void Learn(int mhz, bool live) { if (mhz < 600 || mhz > 6000 || told && !live) return; top = mhz; told |= live; } internal static bool Told { get { return told; } }
        public static int Memory(int v) { return Math.Max(0, Math.Min(MaxMemory, v)); }
        public static int Watts(int v) { return v <= 0 || v >= 100 ? 0 : Math.Max(40, v); }
        public static int Warm(int v) { return v <= 0 ? 0 : Math.Max(50, Math.Min(95, v)); } // the card still puts it inside its own range
        public static int Offset(int v) { return Math.Max(0, Math.Min(MaxOffset, v)); }
        public static int Cap(int v) { return v <= 0 ? 0 : Math.Max(MinCap, Math.Min(MaxCap, v)); }
    }

    /// Numbers shared with the elevated helper. The ordinary process creates it; the helper only reads four
    /// integers from it and limits each one, so nothing written here can make it do anything else.
    sealed class GpuLink : IDisposable
    {
        public const int HostBeat = 0, WantOffset = 1, WantCap = 2, Order = 3, Game = 4, Leave = 5, WantMemory = 6, WantWatts = 7, MoreError = 19, HelperBeat = 10, Offset = 11, Cap = 12, Done = 13, Error = 14, Fps = 15, Low = 16, Worst = 17, Stutters = 18, CurveCount = 20, CurveError = 21, CurveOn = 22, FanCount = 23, FanError = 24, FanNow = 25, WantWarm = 26, WarmError = 27, WantLag = 28, Lag = 29, FansAt = 40, CurveAt = 64;
        readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view;
        public GpuLink(string name, bool create) { map = create ? MemoryMappedFile.CreateOrOpen(name, 4096) : MemoryMappedFile.OpenExisting(name); view = map.CreateViewAccessor(); }
        public int this[int i] { get { return i * 4 + 4 > view.Capacity ? 0 : view.ReadInt32(i * 4); } set { if (i * 4 + 4 <= view.Capacity) view.Write(i * 4, value); } } // the other side may be of a version with less room
        /// Pairs of small numbers, a list that both sides cut at the same size.
        public void Put(int count, int at, IList<int[]> l, int most) { int n = Math.Min(most, l.Count); for (int i = 0; i < n; i++) { this[at + 2 * i] = l[i][0]; this[at + 2 * i + 1] = l[i][1]; } this[count] = n; }
        public string Text(int count, int at, int most) { int n = Math.Max(0, Math.Min(most, this[count])); StringBuilder b = new StringBuilder(); for (int i = 0; i < n; i++) b.Append(i > 0 ? ";" : "").Append(this[at + 2 * i]).Append(':').Append(this[at + 2 * i + 1]); return b.ToString(); }
        public void Beat(int slot) { this[slot] = Environment.TickCount | 1; }
        public int Age(int slot) { int v = this[slot]; return v == 0 ? int.MaxValue : unchecked(Environment.TickCount - v); }
        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    /// Ordinary side: asks, never touches the chip.
    public sealed class GpuControl : IGpu, ICurve, IWarm, IPart, IDisposable
    {
        public const string Channel = "BoxBox.Gpu";
        readonly GpuLink link; Stopwatch started; bool asked, parted; readonly bool gentle;
        public GpuControl() : this(true) { }
        /// own false: only to read, beside the one that decides.
        internal GpuControl(bool own) : this(new GpuLink(Setup.Old ? Before.Gpu : Channel, true), own, Setup.Gentle) { }
        /// The elevated side may still be there, looking after a game this program was closed in the middle of. What it holds is taken over as it is, and asking for the same again orders nothing.
        internal GpuControl(GpuLink l, bool own, bool gentle_)
        {
            link = l; gentle = gentle_; if (!own) return; if (Alive && link[GpuLink.Leave] != 1) { curve = VoltPlan.Clean(link.Text(GpuLink.CurveCount, GpuLink.CurveAt, VoltPlan.Most)); fans = FanLine.Parse(link.Text(GpuLink.FanCount, GpuLink.FansAt, FanLine.Most)).Text; asked = true; if (gentle) link[GpuLink.Leave] = 2; else link.Beat(GpuLink.HostBeat); return; }
            link[GpuLink.Leave] = 1; link[GpuLink.CurveCount] = link[GpuLink.FanCount] = link[GpuLink.WantOffset] = link[GpuLink.WantCap] = link[GpuLink.WantMemory] = link[GpuLink.WantWatts] = link[GpuLink.WantWarm] = link[GpuLink.WantLag] = 0;
        }
        /// Leaving with a game open: nothing is taken away now. The elevated side does it when the card rests or the game closes.
        void IPart.Part() { if (asked && Alive) { parted = true; if (gentle) link[GpuLink.Leave] = 2; } else Release(); } void IPart.Stay() { if (asked && !gentle && link[GpuLink.Leave] == 0 && Alive) link.Beat(GpuLink.HostBeat); } void IPart.Hold() { if (asked && Alive) link.Beat(GpuLink.HostBeat); } bool IPart.Hasty { get { return parted && !gentle; } }
        bool IWarm.WarmReady { get { return Setup.Warms; } } int IWarm.WarmError { get { return Alive ? link[GpuLink.WarmError] : 0; } } double IWarm.Lag { get { return Alive && link[GpuLink.Lag] > 0 ? link[GpuLink.Lag] / 10.0 : -1; } }
        void IWarm.Extra(int degrees, bool lag) { degrees = GpuLimits.Warm(degrees); link[GpuLink.WantLag] = lag ? 1 : 0; if (link[GpuLink.WantWarm] == degrees) return; link[GpuLink.WantWarm] = degrees; link[GpuLink.Order]++; }
        public bool Ready { get { return Setup.Current; } }
        public bool Alive { get { int a = link.Age(GpuLink.HelperBeat); return a >= -50 && a < 3000; } }
        public void Want(int offset, int cap, int game)
        {
            offset = GpuLimits.Offset(offset); cap = GpuLimits.Cap(cap); link[GpuLink.Leave] = 0; link[GpuLink.Game] = game; asked = true;
            if (link[GpuLink.WantOffset] != offset || link[GpuLink.WantCap] != cap) { link[GpuLink.WantOffset] = offset; link[GpuLink.WantCap] = cap; link[GpuLink.Order]++; }
            link.Beat(GpuLink.HostBeat);
            if (!Alive && (started == null || started.ElapsedMilliseconds > 6000)) { started = Stopwatch.StartNew(); Setup.RunTask(Setup.Old ? Before.GpuTask : Setup.GpuTask); }
        }
        public void More(int memory, int watts) { memory = GpuLimits.Memory(memory); watts = GpuLimits.Watts(watts); if (link[GpuLink.WantMemory] == memory && link[GpuLink.WantWatts] == watts) return; link[GpuLink.WantMemory] = memory; link[GpuLink.WantWatts] = watts; link[GpuLink.Order]++; }
        string curve = "", fans = ""; public bool CurveReady { get { return Setup.Curves; } } public int CurveError { get { return Alive ? link[GpuLink.CurveError] : 0; } } public bool CurveOn { get { return Alive && link[GpuLink.CurveOn] == 1; } }
        /// The curve drawn by the person; "" takes it away. Kept in force by the same sign of life as everything else.
        public void Curve(string plan) { plan = VoltPlan.Clean(plan); if (plan == curve) return; curve = plan; List<int[]> l = new List<int[]>(); foreach (KeyValuePair<int, int> x in VoltPlan.Parse(plan)) l.Add(new int[] { x.Key, x.Value }); link.Put(GpuLink.CurveCount, GpuLink.CurveAt, l, VoltPlan.Most); link[GpuLink.Order]++; }
        public void Fans(string line) { FanLine f = FanLine.Parse(line); if (f.Text == fans) return; fans = f.Text; link.Put(GpuLink.FanCount, GpuLink.FansAt, f.Points, FanLine.Most); link[GpuLink.Order]++; }
        public int FanNow { get { return Alive ? link[GpuLink.FanNow] : 0; } } public int FanError { get { return Alive ? link[GpuLink.FanError] : 0; } }
        public int MoreError { get { return Alive ? link[GpuLink.MoreError] : 0; } }
        public void Release() { curve = fans = ""; link[GpuLink.CurveCount] = link[GpuLink.FanCount] = link[GpuLink.WantMemory] = link[GpuLink.WantWatts] = link[GpuLink.WantWarm] = link[GpuLink.WantLag] = 0; if (!asked) return; asked = false; link[GpuLink.WantOffset] = link[GpuLink.WantCap] = 0; link[GpuLink.Order]++; link[GpuLink.Leave] = 1; }
        /// The helper has carried out the last order.
        public bool Settled { get { return Alive && link[GpuLink.Done] == link[GpuLink.Order]; } }
        public int Offset { get { return Alive ? link[GpuLink.Offset] : 0; } }
        public int Cap { get { return Alive ? link[GpuLink.Cap] : 0; } }
        public int Error { get { return Alive ? link[GpuLink.Error] : 0; } }
        public double Fps { get { return Alive && link[GpuLink.Fps] > 0 ? link[GpuLink.Fps] / 10.0 : -1; } }
        public double Low { get { return Alive && link[GpuLink.Low] > 0 ? link[GpuLink.Low] / 10.0 : -1; } }
        public double Worst { get { return Alive && link[GpuLink.Worst] > 0 ? link[GpuLink.Worst] / 10.0 : -1; } }
        public double Stutters { get { return Alive && link[GpuLink.Fps] > 0 ? link[GpuLink.Stutters] : -1; } }
        public void Dispose() { if (!parted) Release(); link.Dispose(); }
    }

    /// Elevated side, started by the task. It lives only while a game or the stability test needs it and always
    /// puts back what it changed before leaving. If the ordinary side goes silent, it leaves on its own: with the game closed and the card resting (Parting).
    static class GpuHelper
    {
        public static int Run()
        {
            GpuLink link = Asked(GpuControl.Channel) ?? Asked(Before.Gpu); if (link == null) return 1; /* nobody asks in this session */ using (FileStream one = Escort.Only(Setup.New)) { if (one == null) { link.Dispose(); return 3; } return Run(link); }
        }
        static GpuLink Asked(string name) { GpuLink l; try { l = new GpuLink(name, false); } catch (FileNotFoundException) { return null; } catch (UnauthorizedAccessException) { return null; } if (Escort.Asking(l)) return l; l.Dispose(); return null; }
        static int Run(GpuLink link)
        {
            FrameRing ring = null; try { ring = new FrameRing(FrameRing.Channel, false); } catch (FileNotFoundException) { try { ring = new FrameRing(Before.Frames, false); } catch (FileNotFoundException) { } }
            RealChip chip = new RealChip(); GpuHand hand = new GpuHand(chip, Deeds.Ordered, Path.Combine(Setup.New, "placa-em-uso.txt")); Frames frames = null; int game = 0; Stopwatch second = Stopwatch.StartNew(), clock = Stopwatch.StartNew(); Action listen = delegate
            {
                if (link[GpuLink.Game] != game) { game = link[GpuLink.Game]; if (game != 0 && frames == null) { frames = new Frames(); if (ring != null) frames.Each = ring.Push; if (!frames.Start()) { frames.Dispose(); frames = null; } } if (frames != null) frames.Follow(game); link[GpuLink.Fps] = link[GpuLink.Low] = link[GpuLink.Lag] = 0; } if (frames != null) frames.Listen(link[GpuLink.WantLag] == 1);
                if (frames != null && second.ElapsedMilliseconds >= 1000) { second.Restart(); double fps, low; frames.Read(out fps, out low); link[GpuLink.Fps] = (int)(fps * 10); link[GpuLink.Low] = (int)(low * 10); link[GpuLink.Worst] = (int)(frames.Worst() * 10); link[GpuLink.Stutters] = frames.Stutters; link[GpuLink.Lag] = (int)(Math.Max(0, frames.Waits.Now()) * 10); }
            };
            try { GpuServe.Run(link, hand, chip, delegate(int id) { return id != 0 && ThrottleStop.PathOf(id) != null; }, Presence_.Crowd, listen, delegate { return clock.Elapsed.TotalSeconds; }, Thread.Sleep); }
            finally { hand.Free(); chip.Close(); if (frames != null) frames.Dispose(); if (ring != null) ring.Dispose(); link[GpuLink.CurveOn] = link[GpuLink.FanNow] = link[GpuLink.Offset] = link[GpuLink.Cap] = link[GpuLink.Fps] = link[GpuLink.Low] = link[GpuLink.Lag] = link[GpuLink.HelperBeat] = 0; link.Dispose(); }
            return 0;
        }
    }

    /// Everything that needs administrator rights is installed once, in a folder ordinary programs cannot change.
    public static class Setup
    {
        public const string GpuTask = @"BoxBox\GPU";
        public static string New { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BoxBox"); } }
        /// The part installed is the one from before the change of name. It keeps working until the user allows the new one.
        public static bool Old { get { return !File.Exists(Path.Combine(New, "BoxBox.exe")) && File.Exists(Before.Helper); } }
        public static string Folder { get { return Old ? Before.Folder : New; } }
        public static string Helper { get { return Old ? Before.Helper : Path.Combine(New, "BoxBox.exe"); } }
        static string FileVersion(string file) { try { return FileVersionInfo.GetVersionInfo(file).FileVersion; } catch (IOException) { return null; } }
        /// The oldest helper that still understands this program, and the oldest one that hands over every frame. Only a change in the helper itself asks the user for permission again.
        static readonly Version Least = new Version(3, 1), Frames = new Version(3, 2), Both = new Version(4, 1), Fine = new Version(4, 5), Drawn = new Version(4, 5, 2), Warmer = new Version(4, 7), Quiet = new Version(4, 9); static bool known, every, both, fine, drawn, warmer, quiet; /* the installed helper orders only what is different, and does not take everything away in the middle of a game */ public static bool Gentle { get { return Current && quiet && !Old; } } public static bool Warms { get { return Current && warmer && !Old; } } /* the installed helper knows the temperature limit and the wait of a command */ /* drawn: the installed helper knows the curve point by point and the fans */ public static bool Curves { get { return Current && drawn && !Old; } } /* the installed helper knows the memory and the energy limit */ public static bool Extras { get { return Current && fine && !Old; } } static Stopwatch looked;
        /// The installed helper also listens to the graphics kernel.
        public static bool Fresh { get { return Current && both && !Old; } }
        public static bool EveryFrame { get { return Current && every; } }
        internal static bool Enough(string version, Version least) { Version v; return System.Version.TryParse(version ?? "", out v) && v >= least; }
        public static bool Current { get { if (looked == null || looked.ElapsedMilliseconds > 5000) { looked = Stopwatch.StartNew(); string v = File.Exists(Helper) ? FileVersion(Helper) : null; known = Enough(v, Least); every = Enough(v, Frames); both = Enough(v, Both); fine = Enough(v, Fine); drawn = Enough(v, Drawn); warmer = Enough(v, Warmer); quiet = Enough(v, Quiet); } return known; } }

        /// Runs elevated, after the single Windows prompt. ts may be null.
        public static int Prepare(string ts)
        {
            if (ts != null && !ThrottleStop.Valid(ts)) return 2; if (Escort.Planted(true) != null) return 9; // too late for who already came in with it, and still no reason to go on
            byte[] mine = Escort.Self(Assembly.GetExecutingAssembly().Location, Marshal.GetHINSTANCE(typeof(Setup).Module)); if (mine == null) return 7; /* the folder it opened from is one that anybody writes in: only the very bytes that were allowed go on */ bool old = Directory.Exists(Before.Folder), cooling = false; string folder = New, came = Path.Combine(New, "BoxBox-vindo.exe"), helper = Path.Combine(New, "BoxBox.exe"), was = Path.Combine(Before.Folder, @"ThrottleStop\ThrottleStop.exe"); Directory.CreateDirectory(folder); foreach (string t in new string[] { GpuTask, Before.GpuTask, Steward.Task }) Schtasks("/End /TN \"" + t + "\"");
            try { File.WriteAllBytes(came, mine); if (!Put(came, helper, 10)) return 5; } finally { try { File.Delete(came); } catch (IOException) { } catch (UnauthorizedAccessException) { } } if (!Escort.Shut(folder)) return 8;
            string dll = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"ControlCenter\InsydeDCHU.dll"), own = Path.Combine(folder, "InsydeDCHU.dll"); foreach (string f in new string[] { "InsydeDCHU.dll", Firmware.Newer }) { string from = Path.Combine(Before.Folder, f), to = Path.Combine(folder, f); if (File.Exists(from) && !File.Exists(to)) File.Copy(from, to); } if (File.Exists(dll) && !File.Exists(own)) File.Copy(dll, own);
            string newer = NewerLibrary(); if (newer != null) try { File.Copy(newer, Path.Combine(folder, Firmware.Newer), true); } catch (IOException) { } catch (UnauthorizedAccessException) { } // in use, or not readable: only the battery limit depends on it
            int r = 0; try { Steward.Register(GpuTask, Steward.Xml(helper, Escort.Mode, "PT0S", 5)); } catch (Exception) { return 6; } /* never again as the person */ Steward.Settle(folder); /* from here on it renews itself */ if (ts == null && File.Exists(was) && !File.Exists(ThrottleStop.Kept)) { ts = was; cooling = string.Equals(ThrottleStop.Running(), was, StringComparison.OrdinalIgnoreCase); }
            if (ts != null) r = ThrottleStop.Install(ts); if (r != 0) return r; try { Custody.Settle(); } catch (Exception) { return 6; } if (old) { Before.Retire(Schtasks); if (cooling) RunTask(ThrottleStop.TaskName); } return 0;
        }
        /// A program that only keeps the old file open lets it change its name, and the new one takes the place. false: nothing changed.
        internal static bool Put(string from, string to, int tries)
        {
            foreach (string left in Directory.GetFiles(Path.GetDirectoryName(to), Path.GetFileName(to) + ".antigo*")) try { File.Delete(left); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            for (int i = 0; i < tries; i++) try { File.Copy(from, to, true); return true; } catch (IOException) { Thread.Sleep(300); }
            if (!File.Exists(to)) return false; string old = to + ".antigo" + DateTime.UtcNow.Ticks; try { File.Move(to, old); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
            try { File.Copy(from, to, false); } catch (IOException) { try { File.Delete(to); File.Move(old, to); } catch (IOException) { } return false; } try { File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { } return true; // what is still open goes away in the next update
        }
        /// Where Windows installed the vendor's Fn key app. The address comes from the user's registry, so only the protected folder is accepted.
        static string NewerLibrary()
        {
            string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"WindowsApps\CLEVOCO.FnhotkeysandOSD_");
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")) if (k != null) foreach (string n in k.GetSubKeyNames()) if (n.StartsWith("CLEVOCO.FnhotkeysandOSD_", StringComparison.OrdinalIgnoreCase)) using (Microsoft.Win32.RegistryKey p = k.OpenSubKey(n))
            {
                string root = p.GetValue("PackageRootFolder") as string; if (root == null) continue; string f = Path.GetFullPath(Path.Combine(root, @"FnKey\CC40\InsydeDCHU.dll")); if (f.StartsWith(home, StringComparison.OrdinalIgnoreCase) && File.Exists(f)) return f;
            }
            return null;
        }
        public static int Register(string task, string exe, string arguments)
        {
            string xml = Path.Combine(New, "tarefa.xml"); File.WriteAllText(xml, TaskXml(exe, arguments, System.Security.Principal.WindowsIdentity.GetCurrent().User.Value), Encoding.Unicode);
            try { return Schtasks("/Create /F /TN \"" + task + "\" /XML \"" + xml + "\""); } finally { File.Delete(xml); }
        }
        public static string TaskXml(string exe, string arguments, string user)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers/><Principals><Principal id=\"Author\"><UserId>" + user +
                "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings><Actions Context=\"Author\"><Exec><Command>" +
                System.Security.SecurityElement.Escape(exe) + "</Command>" + (string.IsNullOrEmpty(arguments) ? "" : "<Arguments>" + System.Security.SecurityElement.Escape(arguments) + "</Arguments>") + "<WorkingDirectory>" + System.Security.SecurityElement.Escape(Path.GetDirectoryName(exe)) + "</WorkingDirectory></Exec></Actions></Task>";
        }
        static int Schtasks(string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args); i.UseShellExecute = false; i.CreateNoWindow = true;
            using (Process p = Process.Start(i)) { if (!p.WaitForExit(15000)) return 3; return p.ExitCode; }
        }
        /// Runs elevated, for the uninstaller: the two tasks and the folder that Prepare made. Returns 0 when nothing is left.
        public static int Clean()
        {
            foreach (string t in new string[] { GpuTask, ThrottleStop.TaskName, Steward.Task }) { Schtasks("/End /TN \"" + t + "\""); Schtasks("/Delete /F /TN \"" + t + "\""); } Escort.End(Path.Combine(New, "BoxBox.exe")); Escort.End(ThrottleStop.Kept);
            if (Directory.Exists(Before.Folder)) Before.Retire(Schtasks); for (int i = 0; Directory.Exists(New); i++) try { Directory.Delete(New, true); } catch (IOException) { if (i == 20) return 5; Thread.Sleep(300); } catch (UnauthorizedAccessException) { if (i == 20) return 5; Thread.Sleep(300); } return 0;
        }
        internal static void Drop(string task) { Schtasks("/Delete /F /TN \"" + task + "\""); }
        public static bool RunTask(string task) { return Schtasks("/Run /TN \"" + task + "\"") == 0; }
    }

    /// Counts the frames a game presents, from the events Windows itself publishes. Nothing enters the game.
    public sealed class Frames : IDisposable
    {
        const string Session = "BoxBoxFrames"; static readonly Guid Dxgi = new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9"), Kernel = new Guid("802ec45a-1e99-4b83-9920-87c98277ba9d");
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate void Callback(IntPtr record);
        [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int StartTrace(out ulong handle, string name, IntPtr properties);
        [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int ControlTrace(ulong handle, string name, IntPtr properties, uint code);
        [DllImport("advapi32")] static extern int EnableTraceEx2(ulong handle, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr parameters);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern ulong OpenTrace(IntPtr logfile);
        [DllImport("advapi32")] static extern int ProcessTrace(ulong[] handles, uint count, IntPtr from, IntPtr to);
        [DllImport("advapi32")] static extern int CloseTrace(ulong handle);
        ulong session, trace = ulong.MaxValue; Callback callback; Thread thread; volatile int game; readonly object gate = new object(); readonly double[] times = new double[6000]; int count, next, stutters; public Action<double> Each; long last, seen; double sum, usual, worst; public int Stutters { get { return stutters; } }
        public long Events { get { return seen; } }

        static IntPtr Properties()
        {
            const int size = 120 + 2 * 128; IntPtr p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i += 4) Marshal.WriteInt32(p, i, 0);
            Marshal.WriteInt32(p, 0, size); Marshal.WriteInt32(p, 40, 1); Marshal.WriteInt32(p, 44, 0x20000); Marshal.WriteInt32(p, 48, 64); Marshal.WriteInt32(p, 52, 4); Marshal.WriteInt32(p, 56, 16);
            Marshal.WriteInt32(p, 64, 0x100); Marshal.WriteInt32(p, 68, 1); Marshal.WriteInt32(p, 116, 120); return p; // real time, flushed every second
        }
        public bool Start()
        {
            IntPtr p = Properties(); try { ControlTrace(0, Session, p, 1); } finally { Marshal.FreeHGlobal(p); } // left over from a crash
            p = Properties(); try { if (StartTrace(out session, Session, p) != 0) { session = 0; return false; } } finally { Marshal.FreeHGlobal(p); }
            Guid g = Dxgi; if (EnableTraceEx2(session, ref g, 1, 5, 2, 0, 0, IntPtr.Zero) != 0) return false;
            Second(); return Consume(null);
        }
        /// The first source speaks from inside the game, and some games keep it silent: the ones that do not use DirectX, and some online ones. The graphics kernel of Windows also writes down each frame, with the program it came from. Only that one event is asked for, and it is only counted while the first source says nothing.
        void Second()
        {
            IntPtr b = Marshal.AllocHGlobal(80); for (int i = 0; i < 80; i += 4) Marshal.WriteInt32(b, i, 0); Guid k = Kernel;
            try
            {
                IntPtr filter = IntPtr.Add(b, 48), ids = IntPtr.Add(b, 64); Marshal.WriteByte(ids, 0, 1); Marshal.WriteInt16(ids, 2, 1); Marshal.WriteInt16(ids, 4, 184); // let in one event
                Marshal.WriteInt64(filter, 0, ids.ToInt64()); Marshal.WriteInt32(filter, 8, 6); Marshal.WriteInt32(filter, 12, unchecked((int)0x80000200)); Marshal.WriteInt32(b, 0, 2); Marshal.WriteIntPtr(b, 32, filter); Marshal.WriteInt32(b, 40, 1);
                EnableTraceEx2(session, ref k, 1, 4, 0x8000000, 0, 0, b); // refused: the first source goes on alone
            }
            finally { Marshal.FreeHGlobal(b); }
        }
        /// file is only used by the tests, to read a recording made by Windows.
        public bool Consume(string file)
        {
            IntPtr log = Marshal.AllocHGlobal(448), name = Marshal.StringToHGlobalUni(file ?? Session); for (int i = 0; i < 448; i += 4) Marshal.WriteInt32(log, i, 0);
            callback = Event; Marshal.WriteIntPtr(log, file == null ? 8 : 0, name); Marshal.WriteInt32(log, 28, file == null ? 0x10000100 : 0x10000000); Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(callback));
            trace = OpenTrace(log); Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(name); if (trace == ulong.MaxValue) return false;
            thread = new Thread(delegate() { ProcessTrace(new ulong[] { trace }, 1, IntPtr.Zero, IntPtr.Zero); }); thread.IsBackground = true; thread.Start(); return true;
        }
        public bool Wait(int ms) { return thread == null || thread.Join(ms); }
        internal void Event(IntPtr r)
        {
            seen++; if (Marshal.ReadInt32(r, 24) == Waits.Source) { if (Marshal.ReadInt32(r, 12) != game || game == 0) return; int size = (ushort)Marshal.ReadInt16(r, 86); IntPtr data = Marshal.ReadIntPtr(r, 96); if (data != IntPtr.Zero && size >= 4) Waits.Take(size, (uint)Marshal.ReadInt32(data), size >= 12 ? (ulong)Marshal.ReadInt64(data, 4) : 0, Marshal.ReadInt64(r, 16)); return; }
            Take(Marshal.ReadInt32(r, 24), (ushort)Marshal.ReadInt16(r, 40), Marshal.ReadInt32(r, 12), Marshal.ReadInt64(r, 16));
        }
        /// The game only writes the waits down while somebody listens, and it is asked only when the person put that number on the screen.
        public void Listen(bool yes) { if (yes == listening || session == 0) return; listening = yes; Guid g = Waits.Provider; EnableTraceEx2(session, ref g, yes ? 1u : 0u, 5, 0, 0, 0, IntPtr.Zero); if (!yes) Waits.Clear(); }
        bool listening; public readonly Waits Waits = new Waits();
        bool inside; // the game itself is telling
        internal void Take(int source, int id, int process, long at)
        {
            if (process != game || process == 0) return; if (source == unchecked((int)0xca11c036) && id == 42) { if (!inside) { int g = game; Follow(g); inside = true; } Add(at); } // a game that starts late is counted from here, not twice
            else if (source == unchecked((int)0x802ec45a) && id == 184 && !inside) Add(at);
        }
        /// Moment of one frame, in units of 100 ns.
        public void Add(long at)
        {
            lock (gate) { double ms = (at - last) / 10000.0; last = at; if (ms <= 0 || ms > 5000) return; if (Each != null) Each(ms); worst = Math.Max(worst, ms); if (usual > 0 && ms > 25 && ms > 2.5 * usual) stutters++; else usual = usual == 0 ? ms : usual * .95 + ms * .05; if (ms > 1000) return; if (count == times.Length) sum -= times[next]; else count++; times[next] = ms; sum += ms; next = (next + 1) % times.Length; while (sum > 60000 && count > 1) { sum -= times[(next - count + times.Length) % times.Length]; count--; } }
        }
        public void Follow(int id) { Waits.Clear(); lock (gate) { inside = false; game = id; count = next = stutters = 0; last = 0; sum = usual = worst = 0; } }
        /// The longest frame since the last question, in milliseconds.
        public double Worst() { lock (gate) { double w = worst; worst = 0; return w; } }
        /// Frames per second over the last second, and what the slowest 1% of the last minute amounts to.
        public void Read(out double fps, out double low)
        {
            lock (gate)
            {
                fps = low = 0; if (count < 5) return; double recent = 0; int n = 0; while (n < count && recent < 1000) recent += times[(next - ++n + times.Length) % times.Length];
                fps = n * 1000.0 / recent; if (count < 200) return;
                double[] all = new double[count]; for (int i = 0; i < count; i++) all[i] = times[(next - 1 - i + times.Length) % times.Length];
                Array.Sort(all); int worst = Math.Max(1, count / 100); double t = 0; for (int i = 0; i < worst; i++) t += all[count - 1 - i]; low = worst * 1000.0 / t;
            }
        }
        public void Dispose()
        {
            if (session != 0) { IntPtr p = Properties(); try { ControlTrace(session, null, p, 1); } finally { Marshal.FreeHGlobal(p); } session = 0; }
            if (trace != ulong.MaxValue) { CloseTrace(trace); trace = ulong.MaxValue; } if (thread != null) thread.Join(2000);
        }
    }

    /// Decides how much of the shared cooling the graphics chip may use. When the processor is held back by heat and
    /// the graphics chip has work to spare, its clock ceiling comes down until it is nearly full, never past that.
    public sealed class Balancer
    {
        int cap, kept; double needs, calm, wait, before, after, watch, top; public int Cap { get { return cap; } }
        /// Natural logarithm of the frames kept after a step that had to be undone; 0 when nothing was undone.
        public double Lost;
        /// Lets the chip go free for a while and remembers where it was.
        public void Pause() { if (cap > 0) kept = cap; cap = 0; needs = calm = watch = 0; }
        /// The limit that was already there when the program opened in the middle of a game: it goes on from it instead of taking it away at once.
        public void Take(int now) { Reset(); cap = GpuLimits.Cap(now); }
        public void Reset() { cap = kept = 0; needs = calm = wait = watch = top = 0; }
        static int Round(double v) { return GpuLimits.Cap((int)Math.Round(v / 15) * 15); }
        /// focus: "auto" acts only on clear slack, "cpu" also gives away the last few percent, "original" never acts.
        public int Step(Stats s, string focus, double seconds)
        {
            if (focus == "original") { Reset(); return 0; }
            if (s.GpuUse < 0 || s.GpuMhz <= 0) return cap;
            bool eager = focus == "cpu"; double start = eager ? 92 : 85, aim = eager ? 95 : 90;
            if (cap == 0) top = Math.Max(top * .995, s.GpuMhz); if (cap == 0 && kept > 0 && s.CpuHot && s.GpuUse < start) { cap = kept; kept = 0; before = s.Fps; after = 0; watch = 12; return cap; }
            wait = Math.Max(0, wait - seconds);
            if (watch > 0 && s.Fps > 0) // did the last step cost frames?
            {
                after = after == 0 ? s.Fps : after * .6 + s.Fps * .4; watch -= seconds;
                if (watch <= 0 && before > 0 && after < before * .94) { Lost = Math.Log(after / before); cap = kept = 0; wait = 180; needs = 0; return 0; }
            }
            else if (watch > 0) watch -= seconds;
            if (cap > 0 && s.GpuUse >= 97) { Raise(1.2); return cap; }
            if (cap > 0 && s.GpuUse >= aim + 2) { Raise(1.07); return cap; }
            calm = s.CpuHot ? 0 : calm + seconds; if (cap > 0 && calm >= 30) { calm = 20; Raise(1.1); return cap; }
            needs = s.CpuHot && s.GpuUse < (cap == 0 ? start : aim - 6) ? needs + seconds : 0;
            if (needs >= 12 && wait <= 0 && watch <= 0)
            {
                needs = 0; int from = cap == 0 ? (int)s.GpuMhz : cap, to = Round(Math.Max(from * .85, s.GpuMhz * s.GpuUse / aim));
                if (to < from) { before = s.Fps; after = 0; watch = 12; cap = to; }
            }
            return cap;
        }
        void Raise(double k) { watch = 0; needs = 0; int to = Round(cap * k); cap = to >= top ? 0 : to; }
    }

    /// Work with a known answer: the same sums over and over. A chip with too little voltage starts getting some of
    /// them wrong before it crashes. Runs in its own process, so a driver failure takes only this down.
    static class Load
    {
        const string Source =
            "__kernel void burn(__global uint* o, uint n){ uint i=get_global_id(0); uint h=i*2654435761u+1u; float4 a=(float4)(i*1e-6f+0.1f,i*2e-6f+0.2f,0.3f,0.4f), b=(float4)(0.7f,0.6f,0.5f,i*3e-7f);" +
            "for(uint k=0;k<n;k++){ a=mad(a,(float4)(0.9983f,-0.9971f,0.9967f,-0.9989f),b); b=mad(b,(float4)(-0.9979f,0.9961f,0.9991f,-0.9973f),a*0.25f); h=h*1664525u+1013904223u; h^=as_uint(a.x)+as_uint(b.w); h=rotate(h,7u)^(as_uint(a.z)>>3); }" +
            "o[i]=h^as_uint(a.y)^as_uint(b.y); }";
        [DllImport("OpenCL")] static extern int clGetPlatformIDs(uint n, IntPtr[] p, out uint count);
        [DllImport("OpenCL")] static extern int clGetPlatformInfo(IntPtr p, uint what, UIntPtr size, byte[] value, out UIntPtr used);
        [DllImport("OpenCL")] static extern int clGetDeviceIDs(IntPtr p, ulong kind, uint n, IntPtr[] d, out uint count);
        [DllImport("OpenCL")] static extern IntPtr clCreateContext(IntPtr properties, uint n, IntPtr[] d, IntPtr notify, IntPtr data, out int e);
        [DllImport("OpenCL")] static extern IntPtr clCreateCommandQueue(IntPtr c, IntPtr d, ulong properties, out int e);
        [DllImport("OpenCL")] static extern IntPtr clCreateProgramWithSource(IntPtr c, uint n, string[] source, IntPtr lengths, out int e);
        [DllImport("OpenCL")] static extern int clBuildProgram(IntPtr p, uint n, IntPtr[] d, string options, IntPtr notify, IntPtr data);
        [DllImport("OpenCL")] static extern IntPtr clCreateKernel(IntPtr p, string name, out int e);
        [DllImport("OpenCL")] static extern IntPtr clCreateBuffer(IntPtr c, ulong flags, UIntPtr size, IntPtr host, out int e);
        [DllImport("OpenCL")] static extern int clSetKernelArg(IntPtr k, uint i, UIntPtr size, ref IntPtr v);
        [DllImport("OpenCL")] static extern int clSetKernelArg(IntPtr k, uint i, UIntPtr size, ref uint v);
        [DllImport("OpenCL")] static extern int clEnqueueNDRangeKernel(IntPtr q, IntPtr k, uint dims, IntPtr offset, UIntPtr[] global, IntPtr local, uint n, IntPtr wait, IntPtr e);
        [DllImport("OpenCL")] static extern int clEnqueueReadBuffer(IntPtr q, IntPtr b, uint block, UIntPtr offset, UIntPtr size, uint[] to, uint n, IntPtr wait, IntPtr e);
        public const int Ready = 0, Passes = 1, Wrong = 2, Leave = 3, Beat = 4;

        /// link may be null in the tests. Returns 0 when it was told to stop, anything else is a failure.
        public static int Run(string vendor, int items, GpuLink link, int passes, out int wrong)
        {
            wrong = 0; int e; uint n; if (clGetPlatformIDs(0, null, out n) != 0 || n == 0) return 10; IntPtr[] all = new IntPtr[n]; clGetPlatformIDs(n, all, out n); IntPtr platform = IntPtr.Zero; byte[] text = new byte[256]; UIntPtr used;
            foreach (IntPtr p in all) if (clGetPlatformInfo(p, 0x0903, new UIntPtr(256), text, out used) == 0 && Encoding.ASCII.GetString(text, 0, (int)used).IndexOf(vendor, StringComparison.OrdinalIgnoreCase) >= 0) { platform = p; break; }
            IntPtr[] device = new IntPtr[1]; if (platform == IntPtr.Zero || clGetDeviceIDs(platform, 4, 1, device, out n) != 0) return 11;
            IntPtr c = clCreateContext(IntPtr.Zero, 1, device, IntPtr.Zero, IntPtr.Zero, out e); if (e != 0) return 12; IntPtr q = clCreateCommandQueue(c, device[0], 0, out e); if (e != 0) return 13;
            IntPtr program = clCreateProgramWithSource(c, 1, new string[] { Source }, IntPtr.Zero, out e); if (e != 0 || clBuildProgram(program, 1, device, "", IntPtr.Zero, IntPtr.Zero) != 0) return 14;
            IntPtr k = clCreateKernel(program, "burn", out e); if (e != 0) return 15; IntPtr b = clCreateBuffer(c, 1, new UIntPtr((uint)items * 4), IntPtr.Zero, out e); if (e != 0) return 16;
            uint[] right = new uint[items], now = new uint[items]; uint loops = 200; clSetKernelArg(k, 0, new UIntPtr((uint)IntPtr.Size), ref b);
            Func<uint[], bool> pass = delegate(uint[] to) { return clSetKernelArg(k, 1, new UIntPtr(4), ref loops) == 0 && clEnqueueNDRangeKernel(q, k, 1, IntPtr.Zero, new UIntPtr[] { new UIntPtr((uint)items) }, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero) == 0 && clEnqueueReadBuffer(q, b, 1, UIntPtr.Zero, new UIntPtr((uint)items * 4), to, 0, IntPtr.Zero, IntPtr.Zero) == 0; };
            if (!pass(now)) return 17; // short passes keep the desktop responsive and far from the driver's own time limit
            for (int i = 0; i < 12 && link != null; i++) { Stopwatch w = Stopwatch.StartNew(); if (!pass(now)) return 17; if (w.ElapsedMilliseconds >= 40) break; loops = Math.Min(400000, loops * 2); }
            if (!pass(right) || !pass(now) || Different(right, now) > 0) return 18; // the reference is made before any change
            if (link != null) link[Ready] = 1;
            for (int i = 0; link == null ? i < passes : link[Leave] == 0; i++)
            {
                if (!pass(now)) return 19; if (Different(right, now) > 0) { wrong++; if (link != null) link[Wrong] = wrong; }
                if (link != null) { link[Passes] = i + 1; if (link.Age(Beat) > 8000) return 20; } // the one that asked is gone
            }
            return 0;
        }
        static int Different(uint[] a, uint[] b) { int d = 0; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) d++; return d; }
    }

    /// Finds how far the voltage curve of this particular chip can be shifted. Every chip is different, so it is measured.
    public sealed class Tuner
    {
        public sealed class Result { public int Offset; public double Before = -1, After = -1; public string Text; public bool Ok; public int Bad; public string Curve; /* the drawn curve that was tested, null = the search for the ideal point */ }
        readonly GpuControl gpu; volatile bool cancel; Thread thread; public volatile bool Active; public volatile int Percent; public volatile string Text; public Action<Result> Finished;
        static readonly int[] Steps = { 45, 75, 105, 135, 165, 195 }, Points_ = { 1400, 1800, 2200, 0 }; static int[] Points { get { return Array.ConvertAll<int, int>(Points_, GpuLimits.At); } } public const int Margin = 45;
        public Tuner(GpuControl g) { gpu = g; }
        public static int Choose(int good) { return good - Margin < 15 ? 0 : good - Margin; }
        /// Worth keeping only when the watts drop by more than the measurement itself wobbles, and by at least 3%.
        public static bool Worth(double before, double again, double after) { double low = Math.Min(before, again), noise = Math.Abs(before - again); return before > 0 && again > 0 && after > 0 && low - after > Math.Max(noise, low * .03); }
        /// A new value starts lower and only reaches what the test found after hours of play without a failure.
        public static int Probation(int offset, int cleanSeconds) { int less = cleanSeconds < 3 * 3600 ? 30 : cleanSeconds < 10 * 3600 ? 15 : 0; return offset <= 0 ? 0 : Math.Max(Math.Min(offset, 15), offset - less); }
        /// A value that failed before, in a test or in a game, is never tried again.
        public int Bad;
        public void Cancel() { cancel = true; }
        public void Stop() { cancel = true; if (thread != null) thread.Join(8000); }
        /// With a curve, only that one is tested: nothing is searched and nothing is chosen in the place of the person.
        public void Start(string curve = null)
        {
            if (Active) return; if (curve != null) curve = VoltPlan.Clean(curve); if (curve == "") return; Active = true; cancel = false; Percent = 0; Text = Lang.T("Preparando");
            thread = new Thread(delegate() { Result r; try { r = Work(curve); } catch (Exception e) { r = new Result(); r.Curve = curve; r.Text = Lang.T("O teste parou: ") + e.Message; } gpu.Release(); Text = r.Text; Active = false; if (Finished != null) Finished(r); }); thread.IsBackground = true; thread.Start();
        }
        static bool OnBattery { get { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Online; } }

        Result Work(string curve)
        {
            Result r = new Result(); r.Curve = curve; if (OnBattery) { r.Text = Lang.T("Ligue o carregador para fazer o teste."); return r; }
            string name = "BoxBox.Load." + Guid.NewGuid(); Nvidia read = new Nvidia(); Process load = null; DateTime from = DateTime.UtcNow; int good = 0; bool failed = false;
            using (GpuLink l = new GpuLink(name, true)) try
            {
                l.Beat(Load.Beat); gpu.Want(0, 0, 0); if (!Until(delegate { return gpu.Settled; }, l, 15000)) { r.Text = Lang.T("A parte com permissão não respondeu. Libere os controles de novo."); return r; }
                ProcessStartInfo i = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--load " + name); i.UseShellExecute = false; i.CreateNoWindow = true; load = Process.Start(i); load.PriorityClass = ProcessPriorityClass.BelowNormal;
                Text = Lang.T("Calculando a referência no original"); if (!Until(delegate { return l[Load.Ready] == 1 || load.HasExited; }, l, 30000) || load.HasExited) { r.Text = Lang.T("Não consegui usar a placa para o teste."); return r; }
                Percent = 3; Text = Lang.T("Conferindo a placa no original"); // a chip that already fails as shipped must not be blamed on the voltage
                foreach (int cap in new int[] { 0, GpuLimits.At(1800), 0 }) if (!Holds(read, l, load, 0, cap, 8)) { if (cancel) break; r.Text = Lang.T("A placa falhou no original, sem ajuste nenhum. Isso é problema de driver, energia ou da própria placa. Undervolt só pioraria."); return r; }
                r.Before = Watts(read, l, load, 0); if (cancel) { r.Text = Lang.T("Teste cancelado. Nada mudou."); return r; }
                if (curve != null) return Drawn_(r, read, l, load, from);
                int total = Steps.Length * Points.Length + 12, at = 0;
                foreach (int offset in Steps)
                {
                    if (Bad > 0 && offset >= Bad) break;
                    foreach (int cap in Points)
                    {
                        Percent = 5 + 90 * at++ / total; Text = Lang.T("Testando +") + offset + " MHz" + (cap == 0 ? Lang.T(" no clock livre") : Lang.T(" em ", "at") + cap + " MHz");
                        if (!Holds(read, l, load, offset, cap, 6)) { failed = true; break; } if (cancel) { r.Text = Lang.T("Teste cancelado. Nada mudou."); return r; }
                    }
                    if (failed) { r.Bad = offset; break; } good = offset;
                }
                if (failed && load.HasExited) { r.Offset = Choose(good); r.Ok = r.Offset > 0; r.Text = r.Ok ? Lang.T("A placa falhou em +") + Next(good) + Lang.T(" MHz. Fiquei bem abaixo, em +") + r.Offset + " MHz." : Lang.T("Sua placa não aceitou o ajuste. Ela fica no original."); return r; }
                r.Offset = Choose(good); if (r.Offset == 0) { r.Text = Lang.T("Sua placa não aceitou o ajuste. Ela fica no original."); return r; }
                for (int n = 0; n < 12; n++) // the chosen value has to hold for longer than the search did
                {
                    int cap = Points[n % Points.Length]; Percent = 5 + 90 * (total - 12 + n) / total; Text = Lang.T("Confirmando +") + r.Offset + " MHz";
                    if (!Holds(read, l, load, r.Offset, cap, 8)) { r.Offset = 0; r.Text = Lang.T("O valor escolhido não passou na confirmação. A placa fica no original."); return r; } if (cancel) { r.Offset = 0; r.Text = Lang.T("Teste cancelado. Nada mudou."); return r; }
                }
                Text = Lang.T("Mudando a carga de repente"); // games jump between clocks all the time, and that is where weak settings fail
                for (int n = 0; n < 24; n++) if (!Holds(read, l, load, r.Offset, Points[n * 3 % Points.Length], 1)) { r.Bad = r.Offset; r.Offset = 0; r.Text = cancel ? Lang.T("Teste cancelado. Nada mudou.") : Lang.T("O valor escolhido falhou nas mudanças rápidas de carga. A placa fica no original."); return r; }
                r.After = Watts(read, l, load, r.Offset); double again = Watts(read, l, load, 0); if (DriverErrors(from) > 0) { r.Offset = 0; r.Text = Lang.T("O Windows registrou um erro do driver durante o teste. A placa fica no original."); return r; }
                if (!Worth(r.Before, again, r.After)) { r.Offset = 0; r.Text = Lang.T("O ajuste passou, mas não baixou o consumo de verdade. A placa fica no original."); return r; } r.Before = (r.Before + again) / 2;
                r.Ok = true; r.Text = Lang.T("Pronto: +") + r.Offset + Lang.T(" MHz passou no teste, com folga de ") + (good - r.Offset) + " MHz."; return r;
            }
            finally { gpu.Curve(""); gpu.Want(0, 0, 0); l[Load.Leave] = 1; if (load != null) { if (!load.WaitForExit(4000)) load.Kill(); load.Dispose(); } read.Close(); Percent = 100; }
        }
        /// The curve somebody drew: the same work and the same rules of the search, at clocks along the whole curve, and then the jumps between them.
        Result Drawn_(Result r, Nvidia read, GpuLink l, Process load, DateTime from)
        {
            gpu.Curve(r.Curve); int total = Points.Length * 3 + 24, at = 0; string failed = Lang.T("A curva falhou no teste. A placa voltou ao original, e esta curva não será usada."); for (int turn = 0; turn < 3; turn++) foreach (int cap in Points)
            {
                Percent = 5 + 85 * at++ / total; Text = Lang.T("Testando a sua curva") + (cap == 0 ? Lang.T(" no clock livre") : Lang.T(" em ", "at") + cap + " MHz"); bool ok = Holds(read, l, load, 0, cap, 8); if (cancel) { r.Text = Lang.T("Teste cancelado. Nada mudou."); return r; } if (gpu.CurveError != 0 || !gpu.CurveOn) { r.Text = gpu.CurveError != 0 ? VoltCurve.Why(gpu.CurveError) : Lang.T("A curva não entrou em uso. Atualize a parte com permissão."); return r; } if (!ok) { r.Bad = 1; r.Text = failed; return r; }
            }
            Text = Lang.T("Mudando a carga de repente"); for (int n = 0; n < 24; n++) { Percent = 5 + 85 * at++ / total; if (!Holds(read, l, load, 0, Points[n * 3 % Points.Length], 1)) { r.Bad = cancel ? 0 : 1; r.Text = cancel ? Lang.T("Teste cancelado. Nada mudou.") : failed; return r; } }
            r.After = Watts(read, l, load, 0); gpu.Curve(""); double again = Watts(read, l, load, 0); if (cancel) { r.Text = Lang.T("Teste cancelado. Nada mudou."); return r; } if (DriverErrors(from) > 0) { r.Bad = 1; r.Text = Lang.T("O Windows registrou um erro do driver durante o teste. A placa fica no original."); return r; }
            if (again > 0 && r.Before > 0) r.Before = (r.Before + again) / 2; r.Ok = true; r.Text = Lang.T("A sua curva passou no teste."); return r;
        }
        static int Next(int good) { foreach (int s in Steps) if (s > good) return s; return good; }
        bool Until(Func<bool> ok, GpuLink l, int ms) { Stopwatch w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms && !cancel) { l.Beat(Load.Beat); gpu.Want(Asked, AskedCap, 0); if (ok()) return true; Thread.Sleep(100); } return false; }
        int Asked, AskedCap;
        /// The same clock before and after, so that the difference in watts comes from the voltage alone.
        double Watts(Nvidia read, GpuLink l, Process load, int offset)
        {
            int mid = GpuLimits.At(1800); Asked = offset; AskedCap = mid; if (!Until(delegate { return gpu.Settled; }, l, 5000)) return -1; double sum = 0; int n = 0; Stopwatch w = Stopwatch.StartNew();
            while (w.ElapsedMilliseconds < 9000 && !cancel && !load.HasExited) { l.Beat(Load.Beat); gpu.Want(offset, mid, 0); Thread.Sleep(250); if (w.ElapsedMilliseconds < 3000) continue; Stats s = new Stats(); read.Read(s); if (s.GpuWatts > 0) { sum += s.GpuWatts; n++; } }
            return n == 0 ? -1 : sum / n;
        }
        bool Holds(Nvidia read, GpuLink l, Process load, int offset, int cap, int seconds)
        {
            Asked = offset; AskedCap = cap; if (!Until(delegate { return gpu.Settled || load.HasExited; }, l, 5000)) return cancel; if (gpu.Error != 0) throw new InvalidOperationException(Lang.T("o driver recusou o ajuste (código ") + gpu.Error + ").");
            int wrong = l[Load.Wrong], passes = l[Load.Passes]; Stopwatch w = Stopwatch.StartNew(), stuck = Stopwatch.StartNew();
            while (w.ElapsedMilliseconds < seconds * 1000 && !cancel)
            {
                l.Beat(Load.Beat); gpu.Want(offset, cap, 0); Thread.Sleep(150); if (load.HasExited || l[Load.Wrong] != wrong) return false;
                if (l[Load.Passes] != passes) { passes = l[Load.Passes]; stuck.Restart(); } else if (stuck.ElapsedMilliseconds > 3000) return false;
                Stats s = new Stats(); read.Read(s); if (s.GpuTemp > 90) throw new InvalidOperationException(Lang.T("a placa passou de 90 °C. Tente com ele mais frio."));
            }
            return true;
        }
        /// Errors the graphics driver reported to Windows since a moment.
        public static int DriverErrors(DateTime utc)
        {
            int n = 0; long ms = (long)Math.Max(1000, (DateTime.UtcNow - utc).TotalMilliseconds);
            try
            {
                using (EventLogReader r = new EventLogReader(new EventLogQuery("System", PathType.LogName, "*[System[Provider[@Name='nvlddmkm' or @Name='Display'] and TimeCreated[timediff(@SystemTime) <= " + ms + "]]]")))
                    for (EventRecord e; n < 50 && (e = r.ReadEvent()) != null; e.Dispose()) n++;
            }
            catch (EventLogException) { } catch (UnauthorizedAccessException) { }
            return n;
        }
    }

    /// Asks Windows to run well known helper programs in its efficient mode while a game is open. They keep working,
    /// on fewer watts. Never touches the game, voice chat, recording, security or the system.
    public sealed class Background
    {
        static readonly HashSet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "steamwebhelper", "steam", "EpicGamesLauncher", "EpicWebHelper", "EADesktop", "EABackgroundService", "UbisoftConnect", "upc", "UplayWebCore", "RiotClientServices", "RiotClientUx", "GalaxyClient", "chrome", "msedge", "firefox", "brave", "opera", "msedgewebview2", "OneDrive", "Dropbox", "GoogleDriveFS", "WhatsApp", "Telegram", "Teams", "ms-teams", "Code", "node", "Notion", "Spotify", "PhoneExperienceHost", "Widgets", "vodka-launcher" };
        [StructLayout(LayoutKind.Sequential)] struct Throttle { public uint Version, Control, State; }
        [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32")] static extern bool SetProcessInformation(IntPtr h, int kind, ref Throttle t, int size);
        [DllImport("kernel32")] static extern bool GetProcessInformation(IntPtr h, int kind, ref Throttle t, int size);
        readonly Dictionary<int, DateTime> changed = new Dictionary<int, DateTime>();
        public int Count { get { return changed.Count; } }
        static bool Set(int id, bool on) { IntPtr h = OpenProcess(0x1200, false, id); if (h == IntPtr.Zero) return false; try { Throttle t = new Throttle(); t.Version = 1; if (on && GetProcessInformation(h, 4, ref t, 12) && t.State != 0) return false; t.Version = 1; t.Control = t.State = on ? 1u : 0u; return SetProcessInformation(h, 4, ref t, 12); } finally { CloseHandle(h); } }
        public static bool Eligible(string name) { return Known.Contains(name); }
        /// Also returns, through heavy, the programs besides the game that hold the most memory.
        public void Apply(bool calm, int game, List<string> heavy)
        {
            Dictionary<string, long> size = new Dictionary<string, long>(); int me = Process.GetCurrentProcess().SessionId;
            foreach (Process p in Process.GetProcesses()) using (p) try
            {
                if (p.Id == game || p.SessionId != me) continue; string n = p.ProcessName; long old; size.TryGetValue(n, out old); size[n] = old + p.PrivateMemorySize64;
                if (calm && Eligible(n) && !changed.ContainsKey(p.Id)) { DateTime born = p.StartTime; if (Set(p.Id, true)) changed[p.Id] = born; }
            }
            catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            if (heavy == null) return; heavy.Clear(); List<KeyValuePair<string, long>> l = new List<KeyValuePair<string, long>>(size); l.Sort(delegate(KeyValuePair<string, long> a, KeyValuePair<string, long> b) { return b.Value.CompareTo(a.Value); });
            foreach (KeyValuePair<string, long> x in l) if (Eligible(x.Key) && x.Value > 250L << 20 && heavy.Count < 3) heavy.Add(Friendly(x.Key) + " " + (x.Value / 1073741824.0).ToString("0.0", Lang.Culture) + " GB");
        }
        static string Friendly(string n) { return n == "steamwebhelper" ? "Steam" : n == "msedgewebview2" ? "Edge WebView" : n == "chrome" ? "Chrome" : n == "msedge" ? "Edge" : n; }
        public void Undo()
        {
            foreach (KeyValuePair<int, DateTime> c in changed) try { using (Process p = Process.GetProcessById(c.Key)) if (p.StartTime == c.Value) Set(c.Key, false); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            changed.Clear();
        }
    }
}
