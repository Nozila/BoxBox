using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// What the driver of AMD does with the screens themselves, through the public ADLX: FreeSync, whole pixels and the strength of the colors. One choice stands for every screen of the card,
    /// so it is only offered while all of them that accept it say the same. Written from the public headers, and not yet proven on a real card.
    sealed class RadeonScreen
    {
        internal delegate uint Many(IntPtr me); internal delegate int One(IntPtr me, uint i, out IntPtr o);
        /// id|place in the services|does it have it|read|write|range, only for a number
        static readonly string[] Table = { "freesync|9|3|4|5", "wholepixels|13|3|4|5", "colorat|16|7|9|10|8" }; readonly Dictionary<string, List<IntPtr>> parts = new Dictionary<string, List<IntPtr>>();
        static T At<T>(IntPtr o, int slot) where T : class { return RadeonTune.At<T>(o, slot); } static bool Good(int r) { return RadeonTune.Good(r); }
        /// held: where every object taken goes, to be given back at the end.
        public RadeonScreen(IntPtr services, List<IntPtr> held)
        {
            IntPtr list; if (services == IntPtr.Zero || !Good(At<RadeonLook.Whole>(services, 4)(services, out list)) || list == IntPtr.Zero) return; held.Add(list); uint n = At<Many>(list, 3)(list);
            for (uint i = 0; i < Math.Min(n, 8); i++) { IntPtr shown; if (!Good(At<One>(list, 11)(list, i, out shown)) || shown == IntPtr.Zero) continue; held.Add(shown); foreach (string t in Table) { string[] p = t.Split('|'); IntPtr o; byte may; if (!Good(At<RadeonLook.Each>(services, int.Parse(p[1]))(services, shown, out o)) || o == IntPtr.Zero) continue; held.Add(o); if (!Good(At<RadeonLook.Yes>(o, int.Parse(p[2]))(o, out may)) || may == 0) continue; List<IntPtr> l; if (!parts.TryGetValue(p[0], out l)) parts[p[0]] = l = new List<IntPtr>(); l.Add(o); } }
        }
        static string[] Row(string id) { return Array.Find(Table, delegate(string t) { return t.StartsWith(id + "|"); }).Split('|'); }
        public bool Has(string id) { return parts.ContainsKey(id); }
        static int? Read(IntPtr o, string[] p) { int slot = int.Parse(p[3]), v; byte on; return p.Length > 5 ? Good(At<RadeonLook.Get_>(o, slot)(o, out v)) ? v : (int?)null : Good(At<RadeonLook.Yes>(o, slot)(o, out on)) ? on != 0 ? 1 : 0 : (int?)null; }
        /// null when a screen did not answer, or when they are not all alike: then there is no single original to go back to.
        public int? Get(string id) { List<IntPtr> l; if (!parts.TryGetValue(id, out l)) return null; int? all = null; foreach (IntPtr o in l) { int? v = Read(o, Row(id)); if (v == null || all != null && all != v) return null; all = v; } return all; }
        /// All of them or none: a screen that refuses takes the others back.
        public int Set(string id, int v)
        {
            List<IntPtr> l; if (!parts.TryGetValue(id, out l)) return -1; int? was = Get(id); string[] p = Row(id); Func<IntPtr, int, int> put = delegate(IntPtr o, int to) { int slot = int.Parse(p[4]); return p.Length > 5 ? At<RadeonLook.Put>(o, slot)(o, to) : At<RadeonLook.Turn>(o, slot)(o, (byte)(to > 0 ? 1 : 0)); };
            for (int i = 0; i < l.Count; i++) { int r = put(l[i], v); if (Good(r)) continue; for (int k = 0; k < i && was != null; k++) put(l[k], was.Value); return r; } return 0;
        }
        public int Count(string id) { List<IntPtr> l; return parts.TryGetValue(id, out l) ? l.FindAll(delegate(IntPtr o) { return Read(o, Row(id)) != null; }).Count : 0; }
        /// One by one: what somebody changed on one of them stays, and one that is off does not hold the others.
        public int GiveBack(string id, int put, int before)
        {
            List<IntPtr> l; if (!parts.TryGetValue(id, out l)) return -1; string[] p = Row(id); int slot = int.Parse(p[4]), bad = 0; foreach (IntPtr o in l) { if (Read(o, p) != put) continue; int r = p.Length > 5 ? At<RadeonLook.Put>(o, slot)(o, before) : At<RadeonLook.Turn>(o, slot)(o, (byte)(before > 0 ? 1 : 0)); if (!Good(r)) bad = r; } return bad;
        }
        public void Add(List<Dial_> to)
        {
            foreach (string t in Table) { string[] p = t.Split('|'); int? now = Get(p[0]); if (now == null) continue; if (p.Length == 5) { to.Add(CardLook.Turn(p[0], now.Value > 0)); continue; } int min = int.MinValue, max = int.MaxValue, step = 1; bool ok = true; foreach (IntPtr o in parts[p[0]]) { RadeonLook.Span s; if (!Good(At<RadeonLook.Range>(o, int.Parse(p[5]))(o, out s))) { ok = false; break; } min = Math.Max(min, s.Min); max = Math.Min(max, s.Max); step = Math.Max(step, s.Step); } Dial_ d = ok ? CardLook.Level(p[0], null, now.Value, min, max, step) : null; if (d != null) to.Add(d); }
        }
    }

    /// The same for Intel: how the screen follows the game (VRR, which Intel calls Arc Sync), through the public IGCL.
    sealed class ArcScreen
    {
        internal delegate int List_(IntPtr device, ref uint n, IntPtr[] list); const int Info = 24, Profile = 28; readonly List<IntPtr> screens = new List<IntPtr>(); readonly ArcLook.Pass get, set;
        public ArcScreen(IntPtr device, List_ all, ArcLook.Pass info, ArcLook.Pass get, ArcLook.Pass set)
        {
            this.get = get; this.set = set; if (device == IntPtr.Zero || all == null || info == null || get == null || set == null) return; uint n = 0; if (all(device, ref n, null) != 0 || n == 0 || n > 32) return; IntPtr[] l = new IntPtr[n]; if (all(device, ref n, l) != 0) return;
            foreach (IntPtr o in l) { if (o == IntPtr.Zero) continue; IntPtr b = Clean(Info); try { if (info(o, b) == 0 && Marshal.ReadByte(b, 5) != 0) screens.Add(o); } finally { Marshal.FreeHGlobal(b); } } // an output with nothing plugged in answers with an error
        }
        static IntPtr Clean(int size) { IntPtr p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i += 4) Marshal.WriteInt32(p, i, 0); Marshal.WriteInt32(p, 0, size); return p; }
        public bool Has(string id) { return id == "arcsync" && screens.Count > 0; }
        int? Now(IntPtr o) { IntPtr b = Clean(Profile); try { return get(o, b) == 0 ? Marshal.ReadInt32(b, 8) : (int?)null; } finally { Marshal.FreeHGlobal(b); } }
        public int? Get(string id) { int? all = null; foreach (IntPtr o in screens) { int? v = Now(o); if (v == null || all != null && all != v) return null; all = v; } return all; }
        public int Set(string id, int v) { if (!Has(id)) return -1; int? was = Get(id); for (int i = 0; i < screens.Count; i++) { int r = Put(screens[i], v); if (r == 0) continue; for (int k = 0; k < i && was != null; k++) Put(screens[k], was.Value); return r; } return 0; }
        public int Count(string id) { return Has(id) ? screens.FindAll(delegate(IntPtr o) { return Now(o) != null; }).Count : 0; }
        public int GiveBack(string id, int put, int before) { if (!Has(id)) return -1; int bad = 0; foreach (IntPtr o in screens) if (Now(o) == put) { int r = Put(o, before); if (r != 0) bad = r; } return bad; }
        int Put(IntPtr o, int v) { IntPtr b = Clean(Profile); try { get(o, b); Marshal.WriteInt32(b, 8, v); return set(o, b); } finally { Marshal.FreeHGlobal(b); } }
        /// A range somebody made by hand (7) has numbers of its own, which this would lose, so then nothing is offered.
        public void Add(List<Dial_> to) { int? now = Get("arcsync"); Dial_ d = now == null ? null : CardLook.Pick("arcsync", now.Value, delegate { return true; }); if (d != null) to.Add(d); }
    }
}
