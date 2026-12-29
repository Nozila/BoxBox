using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What Windows itself lets anybody choose about the processor. -1 leaves each one the way it is in the power plan, and that is how everything starts.
    public sealed class CpuSetup
    {
        public int Epp { get; set; }    // 0 = speed first, 100 = energy first (what ThrottleStop calls Speed Shift EPP)
        public int Boost { get; set; }  // 0 off, 1 on, 2 aggressive, 3 to 6 the other modes Windows documents
        public int Awake { get; set; }  // least share of the cores that Windows keeps out of the parking, percent
        public int Min { get; set; } public int Max { get; set; } // state of the processor, percent
        public int Auto { get; set; }   // 1: the processor picks its own clock (Speed Shift, CPPC), 0: Windows asks for each one
        public CpuSetup() { Epp = Boost = Awake = Min = Max = Auto = -1; }
        public static CpuSetup Quick() { CpuSetup c = new CpuSetup(); c.Epp = 0; c.Boost = 2; c.Awake = 100; return c; }
        public bool Any { get { return Epp >= 0 || Boost >= 0 || Awake >= 0 || Min >= 0 || Max >= 0 || Auto >= 0; } }
        /// Chosen by hand it is allowed, but never without saying what it costs.
        public bool Weaker { get { return Boost == 0 || Max >= 0 && Max < 100; } }
        public void Repair() { Epp = Fit(Epp, 0, 100); Boost = Boost < 0 || Boost > 6 ? -1 : Boost; Auto = Auto < 0 || Auto > 1 ? -1 : Auto; Awake = Fit(Awake, 0, 100); Max = Fit(Max, 50, 100); Min = Fit(Min, 0, Max >= 0 ? Max : 100); }
        static int Fit(int v, int from, int to) { return v < 0 ? -1 : Math.Max(from, Math.Min(to, v)); }
        /// Short name of a set of choices, written with the match so that two of them can be compared.
        public string Sign() { return Any ? "e" + Epp + "b" + Boost + "a" + Awake + "m" + Min + "x" + Max + (Auto >= 0 ? "s" + Auto : "") : ""; }
        internal int[] All() { return new int[] { Epp, Boost, Awake, Min, Max, Auto }; }
        public CpuSetup Copy() { CpuSetup c = new CpuSetup(); c.Epp = Epp; c.Boost = Boost; c.Awake = Awake; c.Min = Min; c.Max = Max; c.Auto = Auto; return c; }
        public bool Same(CpuSetup o) { return Sign() == (o == null ? "" : o.Sign()); }
    }

    /// The power plans of Windows, so that the tests never touch the real ones.
    interface IPlans { bool Active(out Guid plan); bool Overlay(out Guid mode); int Read(Guid plan, Guid setting); bool Write(Guid plan, Guid setting, int value); bool Commit(); }

    sealed class WindowsPlans : IPlans
    {
        [DllImport("powrprof")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme); [DllImport("powrprof")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value); [DllImport("powrprof")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport("powrprof")] static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme); [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p); static Guid group = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        public bool Active(out Guid g) { IntPtr p; g = Guid.Empty; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return false; g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return true; }
        /// The mode of the Settings of Windows lies over the plan, and where it has a value of its own, that is the one in force.
        public bool Overlay(out Guid g) { g = Guid.Empty; try { return PowerGetEffectiveOverlayScheme(out g) == 0 && g != Guid.Empty; } catch (EntryPointNotFoundException) { return false; } }
        public int Read(Guid plan, Guid setting) { uint v; return PowerReadACValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, out v) == 0 && v <= int.MaxValue ? (int)v : -1; }
        public bool Write(Guid plan, Guid setting, int value) { return PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, (uint)value) == 0; }
        public bool Commit() { Guid g; return Active(out g) && PowerSetActiveScheme(IntPtr.Zero, ref g) == 0; }
    }

    /// Puts the choices in force while a game is open and takes them away afterwards. What was there is on the disk before the first change, so it also comes back
    /// after a fall. A value that somebody changed in the meantime is respected and stays.
    sealed class CpuPlan
    {
        /// Each choice with its setting for the small cores and for the big ones, as Microsoft names them: PERFEPP, PERFBOOSTMODE, CPMINCORES, PROCTHROTTLEMIN, PROCTHROTTLEMAX and PERFAUTONOMOUS.
        internal static readonly Guid[][] Settings = { new Guid[] { new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863"), new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6864") }, new Guid[] { new Guid("be337238-0d82-4146-a960-4f3749d470c7") }, new Guid[] { new Guid("0cc5b647-c1df-4637-891a-dec35c318583"), new Guid("0cc5b647-c1df-4637-891a-dec35c318584") }, new Guid[] { new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c"), new Guid("893dee8e-2bef-41e0-89c6-b55d0929964d") }, new Guid[] { new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec"), new Guid("bc5038f7-23e0-4960-96da-33abaf5935ed") }, new Guid[] { new Guid("8baa4a8a-14c6-4451-8e8b-14bdbd197537") } };
        public sealed class Was { public string Plan { get; set; } public string Setting { get; set; } public int Before { get; set; } public int Put { get; set; } }
        readonly string file; readonly IPlans plans; string now = ""; public bool Refused { get; private set; } public string InForce { get { return now; } }
        public CpuPlan(string path, IPlans p) { file = path; plans = p; }
        List<Was> Kept() { try { return File.Exists(file) ? new JavaScriptSerializer().Deserialize<List<Was>>(File.ReadAllText(file)) ?? new List<Was>() : new List<Was>(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new List<Was>(); }
        /// null or empty takes everything back. False when Windows refused; then nothing stays changed.
        public bool Set(CpuSetup c)
        {
            string want = c == null ? "" : c.Sign(); if (want == now) return true; if (File.Exists(file)) Restore(); now = ""; if (want == "") { Refused = false; return true; }
            Guid plan, over; if (!plans.Active(out plan)) { Refused = true; return false; } List<Guid> to = new List<Guid> { plan }; if (plans.Overlay(out over)) to.Add(over); List<Was> l = new List<Was>(); int[] all = c.All();
            foreach (Guid p in to) for (int i = 0; i < all.Length; i++) if (all[i] >= 0) foreach (Guid s in Settings[i]) { int v = plans.Read(p, s); if (v >= 0 && v != all[i]) l.Add(new Was { Plan = p.ToString(), Setting = s.ToString(), Before = v, Put = all[i] }); }
            if (l.Count == 0) { now = want; Refused = false; return true; } if (!Store.Write(file, new JavaScriptSerializer().Serialize(l))) { Refused = true; return false; }
            bool ok = true; foreach (Was w in l) if (!plans.Write(new Guid(w.Plan), new Guid(w.Setting), w.Put) && w.Plan == plan.ToString()) ok = false; ok &= plans.Commit(); if (!ok) { Restore(); Refused = true; return false; } now = want; Refused = false; return true;
        }
        public void Restore()
        {
            now = ""; if (!File.Exists(file)) return; bool all = true; foreach (Was w in Kept()) { Guid p, s; if (w == null || !Guid.TryParse(w.Plan, out p) || !Guid.TryParse(w.Setting, out s) || w.Before < 0 || plans.Read(p, s) != w.Put) continue; if (!plans.Write(p, s, w.Before)) all = false; }
            plans.Commit(); if (all) try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } // refused: the file stays, and the next start tries again
        }
        /// What is in force right now, for the screen. The big cores speak for all of them.
        internal static CpuSetup Look(IPlans p)
        {
            CpuSetup c = new CpuSetup(); Guid plan, over; if (!p.Active(out plan)) return c; bool above = p.Overlay(out over); int[] v = new int[Settings.Length]; for (int i = 0; i < v.Length; i++) { v[i] = -1; foreach (Guid s in Settings[i]) { int x = above ? p.Read(over, s) : -1; if (x < 0) x = p.Read(plan, s); if (x >= 0) v[i] = x; } } c.Epp = v[0]; c.Boost = v[1]; c.Awake = v[2]; c.Min = v[3]; c.Max = v[4]; c.Auto = v[5]; return c;
        }

        /// Matches of one game with these choices against the ones without any. null while there are not three of each; 0 when the difference is smaller than what changes from one match to another.
        internal static double? Worth(List<Session> all, string game, string sign)
        {
            List<double> with = new List<double>(), without = new List<double>(); foreach (Session s in all) if (s.Id == game && s.Fps > 0 && s.Seconds >= 600 && !s.Cut && s.Lock < .4) { if (s.CpuSign == sign) with.Add(s.Fps); else if (string.IsNullOrEmpty(s.CpuSign)) without.Add(s.Fps); } if (string.IsNullOrEmpty(sign) || with.Count < 3 || without.Count < 3) return null;
            with.Sort(); without.Sort(); double a = with[with.Count / 2], b = without[without.Count / 2], gain = a / b - 1, noise = Math.Max(Spread(with), Spread(without)); return Math.Abs(gain) < Math.Max(.02, noise) ? 0 : gain;
        }
        static double Spread(List<double> l) { return (l[l.Count * 3 / 4] - l[l.Count / 4]) / 2 / l[l.Count / 2]; }
    }
}
