using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace BoxBox
{
    /// One screen in use now. Inner: it is a part of the computer.
    public sealed class Pane
    {
        public string Name = "", Device = ""; public bool Inner, Main; public int Wide, High, Hz, Most; // Most: the fastest it takes at this size
        [DllImport("user32")] static extern int GetDisplayConfigBufferSizes(int flags, out int paths, out int modes); [DllImport("user32")] static extern int QueryDisplayConfig(int flags, ref int paths, [Out] byte[] p, ref int modes, [Out] byte[] m, IntPtr t); [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(byte[] b);
        /// By the plug: 6, 11, 13 and the highest bit are the cables that only exist inside of a computer.
        internal static bool Within(uint plug) { return plug == 6 || plug == 11 || plug == 13 || plug == 0x80000000; }
        static byte[] Ask(int what, int size, byte[] p, int from) { byte[] b = new byte[size]; BitConverter.GetBytes(what).CopyTo(b, 0); BitConverter.GetBytes(size).CopyTo(b, 4); Buffer.BlockCopy(p, from, b, 8, 12); return DisplayConfigGetDeviceInfo(b) == 0 ? b : null; }
        static string Words(byte[] b, int at, int bytes) { return b == null ? "" : Encoding.Unicode.GetString(b, at, bytes).Split('\0')[0].Trim(); }
        internal static List<Pane> All()
        {
            List<Pane> l = new List<Pane>(); byte[] p = null, m = null; int np = 0, nm = 0, r = 122; for (int again = 0; again < 3 && r == 122; again++) { if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return l; p = new byte[np * 72]; m = new byte[nm * 64]; r = QueryDisplayConfig(2, ref np, p, ref nm, m, IntPtr.Zero); } if (r != 0) return l;
            for (int i = 0; i < np; i++)
            {
                int at = i * 72; Pane s = new Pane(); s.Inner = Within(BitConverter.ToUInt32(p, at + 36)); s.Device = Words(Ask(1, 84, p, at), 20, 64); s.Name = Words(Ask(2, 420, p, at + 20), 36, 128); uint mode = BitConverter.ToUInt32(p, at + 12); if (mode < nm && BitConverter.ToInt32(m, (int)mode * 64) == 1) { int q = (int)mode * 64; s.Wide = BitConverter.ToInt32(m, q + 16); s.High = BitConverter.ToInt32(m, q + 20); s.Main = BitConverter.ToInt32(m, q + 28) == 0 && BitConverter.ToInt32(m, q + 32) == 0; }
                if (s.Device != "") { s.Hz = new Screens_().Hz(s.Device); foreach (int hz in Screens_.Rates(s.Device)) s.Most = Math.Max(s.Most, hz); } l.Add(s);
            } return l;
        }
        public string Title { get { return Inner ? Lang.T("Tela do computador") : Name == "" ? Lang.T("Monitor") : Name; } }
        public string Size { get { return Wide <= 0 ? "" : Wide + " × " + High; } }
    }

    /// One keyboard, whatever the number of parts Windows sees in it.
    public sealed class Keypad
    {
        /// Which model it is, as in "vid_046d&pid_c33f". Two of the same model share it: what tells one from another is a serial number, and that is never asked.
        public string Id = "", Name = "", Home = "desk"; public int Twin; public bool Inside, Doubt, Air, Slab; /* Home: "in" is a part of the notebook, "out" was connected to it, "doubt" is when the signs do not agree, and "desk" is any keyboard of a computer that has none of its own; Twin: 2 for the second one with the same name */ internal readonly List<IntPtr> Parts = new List<IntPtr>(); // Doubt: may be only the buttons of a mouse or the empty plug of an old keyboard; Air: with no cable
        /// The size it seems to have, by its own name: "tkl" without the numbers, "small" without the arrows block, "" when the name does not say.
        internal static string Guess(string name) { string s = (name ?? "").ToLowerInvariant(); return Regex.IsMatch(s, @"\btkl\b|tenkeyless|\b87\b|\b80 ?%") ? "tkl" : Regex.IsMatch(s, @"\b(?:60|61|63|64|65|66|67|68|75|84) ?%|\b(?:60|65|75) ?%|\bmini\b|\bcompact\b|\bnuphy\b") ? "small" : ""; }
        public string Title { get { return (Inside ? Slab ? Lang.T("Teclado do tablet") : Lang.T("Teclado do notebook") : Name != "" ? Name : Home == "doubt" ? Lang.T("Teclado") : Lang.T("Teclado externo")) + (Twin > 1 ? " " + Twin : ""); } }
        /// Whose it is, in two words. "" where the question makes no sense, and the name is what tells one from another.
        public string Place { get { return Home == "in" ? Slab ? Lang.T("Do tablet") : Lang.T("Do notebook") : Home == "out" ? Lang.T("De fora") : Home == "doubt" ? Lang.T("Não sei se é o do notebook") : ""; } }
    }
    public sealed class Earpiece { public string Name = "", Kind = "other"; public bool Hears, Main; } // Kind: phones, headset, mic, speakers, screen or other; Hears: the sound comes in

    /// Everything that is connected to the computer now, and can change at any moment.
    public sealed class Attached
    {
        public List<Keypad> Keyboards = new List<Keypad>(); public List<Pane> Panes = new List<Pane>(); public List<Earpiece> Sound = new List<Earpiece>(); public int Mice; public bool Pad, Touch, Lid, Shut, Docked, Slate, Plugged = true, Ups; public string Used; // Used: the id of the keyboard that sent the last key to this window
        /// What is shown: the ones that are certain, and the doubtful ones only after they were used, or when there is no other.
        public List<Keypad> Boards { get { List<Keypad> l = Keyboards.FindAll(delegate(Keypad k) { return !k.Doubt; }); if (l.Count == 0 && Keyboards.Count > 0) l.Add(Keyboards.Find(delegate(Keypad k) { return !k.Inside; }) ?? Keyboards[0]); return l; } }
        /// The one in the hands of the person: the last that was used here, or else the one that somebody took the trouble to connect.
        public Keypad Front { get { List<Keypad> l = Boards; return l.Find(delegate(Keypad k) { return k.Id == Used; }) ?? l.Find(delegate(Keypad k) { return !k.Inside; }) ?? (l.Count == 0 ? null : l[0]); } }
        public bool Outer { get { return Panes.Exists(delegate(Pane p) { return !p.Inner; }); } }
        /// A notebook used as a desktop: closed, with the picture on a monitor.
        public bool Clamshell { get { return Lid && Shut && Outer; } }

        // ---- what Windows lists, with no key and no movement in it
        internal sealed class Thing { public string Path = "", Box = "", Name = "", Bus = ""; public int Kind, Page, Usage, Keys, Stay; /* Bus: acpi, i2c, usb, bt or root, by who is above it; Stay: 1 Windows says it never leaves, 2 it can be pulled out, 0 nobody said */ public bool Inside; public IntPtr Handle; } // Kind: 0 mouse, 1 keyboard, 2 anything else; Box: what is the same for all the parts of one device, kept only while they are put together
        internal static string Model(string path)
        {
            string s = (path ?? "").ToLowerInvariant(); Match m = Regex.Match(s, @"vid[_&](?:[0-9a-f]{2})?([0-9a-f]{4}).{1,2}pid[_&]([0-9a-f]{4})"); if (m.Success) return "vid_" + m.Groups[1].Value + "&pid_" + m.Groups[2].Value; m = Regex.Match(s, @"^\\\\\?\\([a-z]+)#([^#]+)"); return m.Success ? m.Groups[1].Value + "_" + m.Groups[2].Value : "";
        }
        /// "\\?\HID#VID_1&PID_2#7&3#{guid}" is, for the rest of Windows, "HID\VID_1&PID_2\7&3".
        internal static string Instance(string path) { string s = path ?? ""; if (s.StartsWith(@"\\?\") || s.StartsWith(@"\??\")) s = s.Substring(4); int g = s.LastIndexOf("#{", StringComparison.Ordinal); if (g > 0) s = s.Substring(0, g); return s.Replace('#', '\\'); }
        static readonly Regex unreal = new Regex(@"root#|rdp_|terminput|virtual|vhf|remote_", RegexOptions.IgnoreCase), says = new Regex(@"key|tecl|\bkb\b|board", RegexOptions.IgnoreCase), dull = new Regex(@"^(?:usb|hid|bluetooth|wireless|2\.4g?)?[ -]*(?:composite|input|receiver|wireless|usb|hid|keyboard|teclado|device|dongle|dispositivo)(?: (?:device|receiver|keyboard|de entrada usb))?$", RegexOptions.IgnoreCase);
        static readonly Regex radio = new Regex(@"receiver|receptor|wireless|sem fio|unifying|\bbolt\b|lightspeed|\b2\.4", RegexOptions.IgnoreCase), own_ = new Regex(@"built[- ]?in|internal|integrated|integrado|interno", RegexOptions.IgnoreCase);
        static string BusOf(Thing t) { if (t.Bus != "") return t.Bus; string s = t.Path.ToLowerInvariant(); return s.Contains(@"\acpi#") ? "acpi" : s.Contains("bth") || s.Contains("00001812") ? "bt" : s.Contains("vid") ? "usb" : s.Contains(@"\hid#") ? "i2c" : ""; }
        /// A part of the notebook, or something connected to it? No sign is enough alone: a maker may solder the keyboard to the USB, and an empty plug of an old keyboard looks like one that exists. On anything that is not surely a notebook or a tablet, none is ever called the one of the notebook.
        internal static string HomeOf(Chassis c, Thing t)
        {
            if (c.Kind != "notebook" && c.Kind != "tablet" || !c.Sure && !c.Told && !c.Of.Cell && !c.Of.Lid) return "desk"; string bus = BusOf(t), name = t.Name ?? ""; if (bus == "bt") return "out"; int n = bus == "acpi" || bus == "i2c" ? 4 : 0; if (t.Inside) n += 3; else if (bus == "usb") n--; n += t.Stay == 1 ? 1 : t.Stay == 2 ? -2 : 0; if (own_.IsMatch(name)) n += 4; if (radio.IsMatch(name)) n -= 4;
            if (n < 0 && !radio.IsMatch(name)) foreach (string w in Regex.Split((c.Of.Model ?? "").ToLowerInvariant(), "[^a-z]+")) if (w.Length > 3 && w != "notebook" && w != "laptop" && w != "gaming" && (c.Of.Maker ?? "").ToLowerInvariant().IndexOf(w, StringComparison.Ordinal) < 0 && Regex.IsMatch(name, @"\b" + w + @"\b", RegexOptions.IgnoreCase)) return "doubt"; /* it has the name of the notebook itself */
            return n >= 3 ? "in" : n < 0 ? "out" : "doubt";
        }
        internal static Attached Sort(List<Thing> all, bool portable, ICollection<string> used) { return Sort(all, new Chassis { Kind = portable ? "notebook" : "desktop", Sure = true }, used); }
        /// Puts the parts together and says what each one is. used: the keyboards that already sent a key to this window.
        internal static Attached Sort(List<Thing> all, Chassis c, ICollection<string> used)
        {
            bool portable = c.Portable; HashSet<Keypad> wired = new HashSet<Keypad>(); Attached a = new Attached(); Dictionary<string, Keypad> of = new Dictionary<string, Keypad>(); HashSet<string> mice = new HashSet<string>(), pads = new HashSet<string>(); Func<Thing, string> box = delegate(Thing t) { return t.Box != "" ? t.Box : Model(t.Path); };
            foreach (Thing t in all) { if (unreal.IsMatch(t.Path)) continue; if (t.Kind == 2 && t.Page == 0x0D) { if (t.Usage == 5) { a.Pad |= t.Inside && portable; pads.Add(box(t)); } else if (t.Usage == 4) a.Touch = true; } }
            foreach (Thing t in all) { if (t.Kind != 0 || unreal.IsMatch(t.Path)) continue; if (t.Inside) { a.Pad |= portable; continue; } string b = box(t); if (!pads.Contains(b)) mice.Add(b); } a.Mice = mice.Count;
            foreach (Thing t in all)
            {
                if (t.Kind != 1 || t.Bus == "root" || unreal.IsMatch(t.Path) || t.Keys > 0 && t.Keys < 30) continue; /* a few keys are the buttons of a case, a headset or a remote */ string home = HomeOf(c, t), bus = BusOf(t); bool plug = bus == "acpi", inside = home == "in" || plug; string b = inside ? "inside" : t.Inside ? Model(t.Path) : box(t); /* everything the computer calls its own has the same box */ Keypad k; if (!of.TryGetValue(b, out k)) { of[b] = k = new Keypad(); k.Home = home; k.Inside = home == "in"; k.Id = inside ? "inside" : Model(t.Path); k.Doubt = plug && !portable; a.Keyboards.Add(k); }
                k.Parts.Add(t.Handle); string name = (t.Name ?? "").Trim(); if (!inside && (bus == "bt" || radio.IsMatch(name))) k.Air = true; if (!inside && bus == "usb" && !radio.IsMatch(name)) wired.Add(k); if (!inside && k.Name == "" && !dull.IsMatch(name)) k.Name = name; if (!inside && mice.Contains(b) && !says.IsMatch(name)) k.Doubt = true;
            }
            foreach (Keypad k in a.Keyboards) k.Slab = c.Kind == "tablet"; foreach (Keypad k in a.Keyboards) if (used != null && used.Contains(k.Id)) k.Doubt = false;
            if (c.Kind == "notebook" && !a.Keyboards.Exists(delegate(Keypad k) { return k.Home == "in"; })) foreach (Keypad k in wired) if (k.Home == "out" && !k.Doubt) k.Home = "doubt"; /* every notebook has a keyboard: when none was recognised, it may be one of these */
            Dictionary<string, int> same = new Dictionary<string, int>(); foreach (Keypad k in a.Boards) { int n; string t = k.Title; same.TryGetValue(t, out n); same[t] = ++n; k.Twin = n; } return a;
        }

        // ---- asking
        [StructLayout(LayoutKind.Sequential)] struct Near { public IntPtr Device; public uint Kind; } [StructLayout(LayoutKind.Sequential)] struct Tag { public Guid Set; public uint Id; public Tag(string set, uint id) { Set = new Guid(set); Id = id; } }
        [DllImport("user32")] static extern uint GetRawInputDeviceList([Out] Near[] all, ref uint count, uint size); [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetRawInputDeviceInfoW")] static extern uint NameOf(IntPtr device, uint what, StringBuilder to, ref uint size); [DllImport("user32", EntryPoint = "GetRawInputDeviceInfoW")] static extern uint FactsOf(IntPtr device, uint what, byte[] to, ref uint size); [DllImport("user32")] static extern int GetSystemMetrics(int n);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNode(out uint node, string id, int flags); [DllImport("cfgmgr32")] static extern int CM_Get_Parent(out uint node, uint of, int flags); [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID(uint node, StringBuilder to, int size, int flags); [DllImport("cfgmgr32", EntryPoint = "CM_Get_DevNode_PropertyW")] static extern int Property(uint node, ref Tag what, out uint type, byte[] to, ref uint size, uint flags);
        static readonly Tag Local = new Tag("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 4), Whole = new Tag("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2), Bus = new Tag("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4), Friendly = new Tag("a45c254e-df1c-4efd-8020-67d146a850e0", 14), Leaves = new Tag("a45c254e-df1c-4efd-8020-67d146a850e0", 33);
        static byte[] Get(uint node, Tag what) { byte[] b = new byte[512]; uint n = 512, kind; return Property(node, ref what, out kind, b, ref n, 0) != 0 || n == 0 || n > 512 ? null : Cut(b, (int)n); } static byte[] Cut(byte[] b, int n) { byte[] r = new byte[n]; Array.Copy(b, r, n); return r; }
        static string Text(byte[] b) { return b == null ? "" : Encoding.Unicode.GetString(b).Split('\0')[0].Trim(); }
        /// Who is above it says how it is connected, and the one that is on the cable says whether it can be pulled out.
        static void Above(Thing t, uint node)
        {
            for (int i = 0; i < 6; i++)
            {
                StringBuilder id = new StringBuilder(260); if (CM_Get_Device_ID(node, id, 260, 0) != 0) return; string s = id.ToString().ToUpperInvariant(); t.Bus = s.StartsWith(@"ROOT\") ? "root" : s.StartsWith("BTH") ? "bt" : s.StartsWith(@"USB\") ? "usb" : s.StartsWith(@"ACPI\") ? i == 0 ? "acpi" : "i2c" : ""; if (t.Bus != "" && !(t.Bus == "usb" && s.Contains("&MI_"))) { byte[] b = Get(node, Leaves); if (b != null && b.Length == 4) { int v = BitConverter.ToInt32(b, 0); t.Stay = v == 1 ? 1 : v == 2 || v == 3 ? 2 : 0; } return; } uint up; if (CM_Get_Parent(out up, node, 0) != 0) return; node = up;
            }
        }
        /// The name the device says it has is in the part of it that is nearer to the cable.
        static void Look(Thing t)
        {
            uint node; if (CM_Locate_DevNode(out node, Instance(t.Path), 0) != 0) return; byte[] own = Get(node, Local), box = Get(node, Whole); t.Inside = own != null && own[0] != 0; t.Box = box != null && box.Length == 16 ? new Guid(box).ToString() : ""; if (t.Kind != 1) return; Above(t, node); if (t.Inside) return;
            for (int i = 0; i < 5; i++) { StringBuilder id = new StringBuilder(260); if (CM_Get_Device_ID(node, id, 260, 0) != 0) return; string s = id.ToString().ToUpperInvariant(); if (i > 0 && (s.StartsWith(@"USB\ROOT") || s.StartsWith(@"PCI\") || s.StartsWith(@"ACPI\") || s.StartsWith(@"BTHUSB") || s.StartsWith(@"BTH\MS_"))) return; string name = Text(Get(node, Bus)); if (name == "" && s.StartsWith("BTH")) name = Text(Get(node, Friendly)); if (name != "" && name.Length < 80 && !(s.StartsWith(@"USB\VID") && t.Name != "" && !dull.IsMatch(t.Name) && dull.IsMatch(name))) t.Name = name; if (s.StartsWith(@"USB\VID") && !s.Contains("&MI_")) return; uint up; if (CM_Get_Parent(out up, node, 0) != 0) return; node = up; }
        }
        static List<Thing> Things()
        {
            List<Thing> l = new List<Thing>(); uint n = 0, each = (uint)Marshal.SizeOf(typeof(Near)); GetRawInputDeviceList(null, ref n, each); if (n == 0) return l; Near[] all = new Near[n + 8]; n += 8; uint got = GetRawInputDeviceList(all, ref n, each); if (got == uint.MaxValue) return l;
            for (int i = 0; i < got; i++) { Thing t = new Thing(); t.Kind = (int)all[i].Kind; t.Handle = all[i].Device; uint size = 512; StringBuilder name = new StringBuilder(512); if (NameOf(t.Handle, 0x20000007, name, ref size) == uint.MaxValue) continue; t.Path = name.ToString(); byte[] b = new byte[32]; b[0] = 32; size = 32; if (FactsOf(t.Handle, 0x2000000b, b, ref size) != uint.MaxValue) { if (t.Kind == 1) t.Keys = BitConverter.ToInt32(b, 28); else if (t.Kind == 2) { t.Page = BitConverter.ToUInt16(b, 20); t.Usage = BitConverter.ToUInt16(b, 22); } } if (t.Kind == 2 && t.Page != 0x0D) continue; Look(t); l.Add(t); } return l;
        }
        internal static Attached Here(ICollection<string> used)
        {
            Chassis c = Chassis.Now; Attached a; try { a = Sort(Things(), c, used); } catch (DllNotFoundException) { a = new Attached(); } catch (EntryPointNotFoundException) { a = new Attached(); }
            try { a.Panes = Pane.All(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } try { a.Sound = SoundEnds.All(); } catch (COMException) { } catch (InvalidCastException) { }
            a.Lid = c.Of.Lid; a.Ups = c.Of.Ups && !c.Of.Cell; a.Docked = c.Portable && GetSystemMetrics(0x2004) != 0; a.Slate = c.Kind == "tablet" && GetSystemMetrics(0x2003) == 0; a.Plugged = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline; return a;
        }
    }

    /// The places where the sound goes out and comes in, with the shape each one says it has.
    static class SoundEnds
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Finder { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFinder { [PreserveSig] int All(int flow, int state, out IMany all); [PreserveSig] int Usual(int flow, int role, out IEnd end); [PreserveSig] int One(string id, out IEnd end); [PreserveSig] int Hear(INews who); [PreserveSig] int Leave(INews who); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMany { [PreserveSig] int Count(out int n); [PreserveSig] int Item(int i, out IEnd end); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnd { [PreserveSig] int Activate(ref Guid id, int how, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Facts(int how, out IFacts f); [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFacts { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, IntPtr key); [PreserveSig] int Value(ref Key k, out Any v); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid Set; public int Id; } [StructLayout(LayoutKind.Explicit, Size = 24)] struct Any { [FieldOffset(0)] public short Kind; [FieldOffset(8)] public IntPtr Text; [FieldOffset(8)] public uint Number; } [DllImport("ole32")] static extern int PropVariantClear(ref Any v);
        [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface INews { [PreserveSig] int State([MarshalAs(UnmanagedType.LPWStr)] string id, int s); [PreserveSig] int Came([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int Left([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int Usual(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int Fact([MarshalAs(UnmanagedType.LPWStr)] string id, Key k); }
        [ComVisible(true)] public sealed class News : INews, IDisposable
        {
            readonly Action told; IFinder at; internal News(Action a) { told = a; try { at = (IFinder)new Finder(); at.Hear(this); } catch (COMException) { at = null; } catch (InvalidCastException) { at = null; } }
            int INews.State(string id, int s) { told(); return 0; } int INews.Came(string id) { told(); return 0; } int INews.Left(string id) { told(); return 0; } int INews.Usual(int flow, int role, string id) { told(); return 0; } int INews.Fact(string id, Key k) { return 0; }
            public void Dispose() { IFinder f = at; at = null; if (f != null) try { f.Leave(this); } catch (COMException) { } }
        }
        internal static string Kind(int form) { return form == 3 ? "phones" : form == 5 ? "headset" : form == 4 ? "mic" : form == 1 ? "speakers" : form == 9 ? "screen" : "other"; }
        internal static List<Earpiece> All()
        {
            List<Earpiece> l = new List<Earpiece>(); IFinder f = (IFinder)new Finder(); for (int flow = 0; flow < 2; flow++) { IMany m; int n; if (f.All(flow, 1, out m) != 0 || m.Count(out n) != 0) continue; IEnd main; string first = null; if (f.Usual(flow, 0, out main) == 0) main.Id(out first); for (int i = 0; i < n; i++) { IEnd e; IFacts p; if (m.Item(i, out e) != 0 || e.Facts(0, out p) != 0) continue; Earpiece x = new Earpiece(); x.Hears = flow == 1; string id; x.Main = first != null && e.Id(out id) == 0 && id == first; Any v; Key k = new Key { Set = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 }; if (p.Value(ref k, out v) == 0) { if (v.Kind == 31) x.Name = Marshal.PtrToStringUni(v.Text) ?? ""; PropVariantClear(ref v); } k = new Key { Set = new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), Id = 0 }; if (p.Value(ref k, out v) == 0) { if (v.Kind == 19) x.Kind = Kind((int)v.Number); PropVariantClear(ref v); } l.Add(x); } } return l;
        }
    }

    /// Follows what is connected while the window is open. Windows itself tells when something changes: nothing is asked again until then. To know which of two keyboards is being used, it takes from each message
    /// only which device sent it: the part with the key is never asked for, nothing is kept, and with another program in front nothing arrives.
    sealed class Sockets : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [DllImport("user32")] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header);
        [DllImport("user32", SetLastError = true)] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid what, uint flags); [DllImport("user32")] static extern bool UnregisterPowerSettingNotification(IntPtr h); static readonly Guid lid_ = new Guid("ba3e0f4d-b817-4094-a2d1-d56379e6a0f3");
        Attached now = new Attached(); readonly HashSet<string> used = new HashSet<string>(); IntPtr last, lidAsk; string lastId; bool shut, reading, again, gone, listens; readonly DispatcherTimer rest = new DispatcherTimer(); HwndSource source; Window window; SoundEnds.News news; internal int Reads; public bool Ready;
        public Attached Now { get { return now; } } public event Action Changed; internal Func<ICollection<string>, Attached> Ask = Attached.Here;
        internal Sockets() { rest.Interval = TimeSpan.FromMilliseconds(500); rest.Tick += delegate { rest.Stop(); Read(); }; }
        public void Follow(Window w) { window = w; if (new WindowInteropHelper(w).Handle != IntPtr.Zero) Begin(); else w.SourceInitialized += delegate { Begin(); }; w.Closed += delegate { Dispose(); }; w.Activated += delegate { Listen(true); }; w.Deactivated += delegate { Listen(false); }; }
        void Begin() { if (source != null || gone) return; IntPtr h = new WindowInteropHelper(window).Handle; source = HwndSource.FromHwnd(h); if (source == null) return; source.AddHook(Heard); Guid g = lid_; lidAsk = RegisterPowerSettingNotification(h, ref g, 0); news = new SoundEnds.News(delegate { window.Dispatcher.BeginInvoke(new Action(Soon)); }); Read(); if (window.IsActive) Listen(true); }
        /// Many messages come when one thing is connected, so it is read once, a moment after the last one.
        internal void Soon() { if (gone) return; rest.Stop(); rest.Start(); }
        void Listen(bool on) { if (listens == on || source == null) return; listens = on; Device d = new Device(); d.Page = 1; d.Usage = 6; d.Flags = on ? 0u : 1u; d.Target = IntPtr.Zero; RegisterRawInputDevices(new Device[] { d }, 1, (uint)Marshal.SizeOf(typeof(Device))); }
        internal void Read()
        {
            if (gone) return; if (reading) { again = true; return; } reading = true; Reads++; List<string> had = new List<string>(used); Dispatcher d = Dispatcher.CurrentDispatcher; System.Threading.ThreadPool.QueueUserWorkItem(delegate { Attached a; try { a = Ask(had); } catch (Exception) { a = null; } d.BeginInvoke(new Action(delegate { reading = false; if (a != null && !gone) { bool fresh = !Ready; Ready = true; foreach (Keypad k in a.Keyboards) if (!fresh && !k.Inside && !k.Doubt && !now.Keyboards.Exists(delegate(Keypad o) { return o.Id == k.Id; })) lastId = null; /* somebody has just connected it: it goes to the front until another one is used */ a.Used = lastId; a.Shut = a.Lid && shut; now = a; last = IntPtr.Zero; Tell(); } if (again) { again = false; Read(); } })); });
        }
        void Tell() { Action a = Changed; if (a != null) a(); }
        internal void Used(IntPtr device)
        {
            if (device == IntPtr.Zero || device == last) return; last = device; Keypad k = now.Keyboards.Find(delegate(Keypad x) { return x.Parts.Contains(device); }); if (k == null) return; bool news_ = used.Add(k.Id) && k.Doubt; k.Doubt = false; if (k.Id == lastId && !news_) return; lastId = now.Used = k.Id; Tell();
        }
        IntPtr Heard(IntPtr h, int what, IntPtr w, IntPtr l, ref bool done)
        {
            switch (what)
            {
                case 0x219: case 0x7E: Soon(); break; case 0x1A: string s = null; try { s = l == IntPtr.Zero ? null : Marshal.PtrToStringUni(l); } catch (AccessViolationException) { } if (s == "ConvertibleSlateMode" || s == "SystemDockMode") Soon(); break;
                case 0x218: if (w.ToInt64() == 0x0A) { if (now.Plugged != (System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline)) Soon(); } else if (w.ToInt64() == 0x8013 && l != IntPtr.Zero && (Guid)Marshal.PtrToStructure(l, typeof(Guid)) == lid_) { bool is_ = Marshal.ReadInt32(l, 20) == 0; if (is_ != shut) { shut = is_; now.Shut = now.Lid && shut; if (Ready) Tell(); } } break;
                case 0xFF: byte[] head = new byte[24]; uint size = 24; if (GetRawInputData(l, 0x10000005, head, ref size, 24) == 24 && BitConverter.ToInt32(head, 0) == 1) Used(new IntPtr(BitConverter.ToInt64(head, 8))); break; /* 0x10000005 asks for who sent it, and only for that */
            } return IntPtr.Zero;
        }
        public void Dispose() { if (gone) return; gone = true; rest.Stop(); Listen(false); if (source != null) source.RemoveHook(Heard); if (lidAsk != IntPtr.Zero) UnregisterPowerSettingNotification(lidAsk); if (news != null) news.Dispose(); }
    }
}
