using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// Asks NVIDIA which driver is the newest one for this chip. Only when the user clicks: the request carries the family of
    /// the chip and the version of Windows, nothing else. Box Box never downloads or installs a driver by itself.
    public sealed class DriverNews
    {
        public string Version, Date, Size, Page, Problem; public List<DriverRelease> All = new List<DriverRelease>(); // the last ones, the newest first
        const string Service = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&osID=135&languageCode=1046&beta=0&isWHQL=1&dltype=-1&dch=1&upCRD=0&qnf=0&sort1=0&numberOfResults=10&pfid=";
        /// The codes NVIDIA's own site uses. Every chip of a family gets the same package, so one code per family is enough.
        internal static int Code(string chip) { bool laptop = chip.Contains("Laptop"); Match m = Regex.Match(chip, @"RTX (\d)0\d0"); if (!m.Success) return 0; int family = m.Groups[1].Value[0] - '0'; return family == 4 ? laptop ? 1008 : 1023 : family == 5 && laptop ? 1079 : 0; }
        /// Any other chip is looked up in the list of products of NVIDIA itself, by name.
        internal static int Listed(string xml, string chip) { string n = chip.Replace("NVIDIA ", "").Trim(); foreach (string want in new string[] { n, n.Replace(" GPU", ""), n.Replace(" with Max-Q Design", "") }) { Match m = Regex.Match(xml, "<Name>(?:NVIDIA )?" + Regex.Escape(want) + @"</Name>\s*<Value>(\d{1,5})</Value>", RegexOptions.IgnoreCase); if (m.Success) return int.Parse(m.Groups[1].Value); } return 0; }
        static int Look(string chip) { try { string x = Bring("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3"); return x == null ? 0 : Listed(x, chip); } catch (WebException) { } catch (IOException) { } return 0; }
        static string Bring(string url) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 12000; q.UserAgent = "Mozilla/5.0"; using (WebResponse r = q.GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return t.ReadToEnd(); }
        public static DriverNews Ask(string chip)
        {
            DriverNews n = new DriverNews(); int code = Code(chip ?? ""); if (code == 0 && chip != null) code = Look(chip); if (code == 0) { n.Problem = Lang.T("Ainda não sei procurar o driver desta placa. O site da NVIDIA mostra o mais novo."); return n; }
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(Service + code); q.Timeout = q.ReadWriteTimeout = 12000; q.UserAgent = "Mozilla/5.0"; using (WebResponse r = q.GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return Parse(t.ReadToEnd()); }
            catch (WebException) { n.Problem = Lang.T("Não consegui falar com a NVIDIA. Confira a internet e tente de novo."); } catch (IOException) { n.Problem = Lang.T("A resposta da NVIDIA veio cortada. Tente de novo."); } return n;
        }
        static bool Own(string page) { Uri u; return page != null && Uri.TryCreate(page, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == "www.nvidia.com"; }
        /// The answer as it is kept between one window and the next, and back. null when what is kept is of no use.
        internal string Kept { get { return Ai.Js().Serialize(this); } }
        internal static DriverNews Back(string kept) { if (kept == null) return null; try { DriverNews n = Ai.Js().Deserialize<DriverNews>(kept); double v; if (n == null || n.Problem != null || n.All == null || n.All.Contains(null) || !double.TryParse(n.Version, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return null; if (!Own(n.Page)) n.Page = null; foreach (DriverRelease r in n.All) if (!Own(r.Page)) r.Page = null; return n; } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        internal static DriverNews Parse(string json)
        {
            DriverNews n = new DriverNews(); try
            {
                Dictionary<string, object> all = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); object ids; System.Collections.ArrayList l = all != null && all.TryGetValue("IDS", out ids) ? ids as System.Collections.ArrayList : null; Dictionary<string, object> d = l == null || l.Count == 0 ? null : ((Dictionary<string, object>)l[0])["downloadInfo"] as Dictionary<string, object>;
                if (d != null) { n.Version = d["Version"] as string; n.Date = d["ReleaseDateTime"] as string; n.Size = d["DownloadURLFileSize"] as string; n.Page = d["DetailsURL"] as string; } if (!Own(n.Page)) n.Page = null; double v; if (n.Version == null || !double.TryParse(n.Version, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) n.Version = null;
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (KeyNotFoundException) { }
            if (n.Version != null) n.Every(json); if (n.Version == null) n.Problem = Lang.T("A NVIDIA respondeu de um jeito que não entendi."); return n;
        }
        /// Every version of the answer with its notes. One that cannot be read is left out, and the others stay.
        void Every(string json)
        {
            object ids; Dictionary<string, object> all = new JavaScriptSerializer { MaxJsonLength = 20000000 }.Deserialize<Dictionary<string, object>>(json); if (!all.TryGetValue("IDS", out ids)) return; foreach (object o in (System.Collections.IEnumerable)ids)
            {
                Dictionary<string, object> x = o as Dictionary<string, object>, d; object v; if (x == null || !x.TryGetValue("downloadInfo", out v) || (d = v as Dictionary<string, object>) == null) continue; Func<string, string> get = delegate(string k) { object w; return d.TryGetValue(k, out w) ? w as string : null; }; DriverRelease r = new DriverRelease { Version = get("Version"), Date = get("ReleaseDateTime"), Size = get("DownloadURLFileSize") }; if (r.Version == null || !Regex.IsMatch(r.Version, @"^\d{3}\.\d{2}$") || All.Exists(delegate(DriverRelease y) { return y.Version == r.Version; })) continue; r.Read(get("ReleaseNotes")); All.Add(r);
            }
            All.Sort(delegate(DriverRelease a, DriverRelease b) { return string.CompareOrdinal(b.Version, a.Version); });
        }
        public static bool Newer(string there, string here) { double a, b; return double.TryParse(there, NumberStyles.Float, CultureInfo.InvariantCulture, out a) && double.TryParse(here, NumberStyles.Float, CultureInfo.InvariantCulture, out b) && a > b + .001; }
        public static string Chip() { try { using (Microsoft.Win32.RegistryKey c = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) if (c != null) foreach (string n in c.GetSubKeyNames()) if (n.Length == 4) using (Microsoft.Win32.RegistryKey k = c.OpenSubKey(n)) { string d = k == null ? null : k.GetValue("DriverDesc") as string; if (d != null && d.StartsWith("NVIDIA")) return d; } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } return null; }
    }

    /// The settings NVIDIA's driver keeps for each game, the same ones its own app and control panel write.
    public static class DriverProfile
    {
        public const uint Limit = 0x10835002, Sync = 0x00A879CF, Power = 0x1057EB71, Queue = 0x007BA09E;
        [DllImport("nvapi64", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Out(out IntPtr s); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int One(IntPtr s); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Two(IntPtr s, IntPtr p, IntPtr v);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Find(IntPtr s, IntPtr name, out IntPtr p, IntPtr app); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Create(IntPtr s, IntPtr about, out IntPtr p); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Get(IntPtr s, IntPtr p, uint id, IntPtr v); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Drop(IntPtr s, IntPtr p, uint id); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Common(IntPtr s, out IntPtr p); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int List_(uint id, ref uint most, IntPtr v);
        const int App = 20492, Value = 12320, About = 4116, Name = 4096;
        static T Call<T>(uint id) where T : class { IntPtr p = Query(id); if (p == IntPtr.Zero) throw new EntryPointNotFoundException(); return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
        static IntPtr Clean(int size, int version) { IntPtr p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i += 4) Marshal.WriteInt32(p, i, 0); if (version > 0) Marshal.WriteInt32(p, 0, size | version << 16); return p; }
        static void Write(IntPtr p, int at, string s) { byte[] b = Encoding.Unicode.GetBytes(s.Length > 2000 ? s.Substring(0, 2000) : s); Marshal.Copy(b, 0, IntPtr.Add(p, at), b.Length); }
        static bool? present; public static bool Present { [HandleProcessCorruptedStateExceptions] get { if (present == null && !CardLib.Same()) return false; if (present == null) try { present = Query(0x0150E828) != IntPtr.Zero && Call<Plain>(0x0150E828)() == 0; } catch (AccessViolationException) { CardLib.Fell(); return false; } catch (DllNotFoundException) { present = false; } catch (EntryPointNotFoundException) { present = false; } return present.Value; } }
        /// Opens the driver's book at the page of this program, or at the page for every program when there is no name. The page is only created when something will be written.
        [HandleProcessCorruptedStateExceptions] static int Open(string exe, bool make, Func<IntPtr, IntPtr, int> work)
        {
            if (!CardLib.Same()) return CardLib.Old; IntPtr s = IntPtr.Zero, name = IntPtr.Zero, app = IntPtr.Zero, about = IntPtr.Zero; try
            {
                int r = Call<Plain>(0x0150E828)(); if (r != 0) return r; if ((r = Call<Out>(0x0694D52E)(out s)) != 0) return r; if ((r = Call<One>(0x375DBD6B)(s)) != 0) return r; IntPtr p; if (exe == null) { r = Call<Common>(0xDA8466A0)(s, out p); return r != 0 ? r : work(s, p); }
                exe = Path.GetFileName(exe).ToLowerInvariant(); name = Clean(Name, 0); Write(name, 0, exe); app = Clean(App, 4); r = Call<Find>(0xEEE566B2)(s, name, out p, app);
                if (r == -166 && make) { about = Clean(About, 1); Write(about, 4, "BoxBox " + exe); if ((r = Call<Create>(0xCC176068)(s, about, out p)) != 0) return r; Marshal.FreeHGlobal(app); app = Clean(App, 4); Write(app, 8, exe); Write(app, 8 + Name, exe); r = Call<Two>(0x4347A9DE)(s, p, app); }
                return r != 0 ? r : work(s, p);
            }
            catch (AccessViolationException) { CardLib.Fell(); return CardLib.Old; } catch (DllNotFoundException) { return -999; } catch (EntryPointNotFoundException) { return -998; }
            finally { if (s != IntPtr.Zero && !CardLib.Gone) Call<One>(0xDAD9CFF8)(s); foreach (IntPtr m in new IntPtr[] { name, app, about }) if (m != IntPtr.Zero) Marshal.FreeHGlobal(m); }
        }
        /// The values this driver lists for a setting; null when it does not know the setting.
        [HandleProcessCorruptedStateExceptions] public static HashSet<uint> Allowed(uint id)
        {
            if (!CardLib.Same()) return null; const int one = 4100, most = 120; IntPtr b = IntPtr.Zero; try { if (Call<Plain>(0x0150E828)() != 0) return null; int size = 12 + one * (most + 1); b = Clean(size, 1); uint n = most; if (Call<List_>(0x2EC39F90)(id, ref n, b) != 0) return null; HashSet<uint> l = new HashSet<uint>(); for (int i = 0; i < Math.Min(n, most); i++) l.Add((uint)Marshal.ReadInt32(b, 12 + one * (i + 1))); return l; } catch (AccessViolationException) { CardLib.Fell(); return null; } catch (DllNotFoundException) { return null; } catch (EntryPointNotFoundException) { return null; } finally { if (b != IntPtr.Zero) Marshal.FreeHGlobal(b); }
        }
        /// What was chosen for this game, or for every game when there is no name; a setting left as NVIDIA ships it is not in the answer. Null when the driver cannot be read.
        public static Dictionary<uint, uint> Read(string exe)
        {
            Dictionary<uint, uint> d = new Dictionary<uint, uint>(); int r = Open(exe, false, delegate(IntPtr s, IntPtr p) { foreach (uint id in Dial.Everything) { IntPtr v = Clean(Value, 1); try { if (Call<Get>(0x73BF8338)(s, p, id, v) == 0 && (exe == null || Marshal.ReadInt32(v, 4108) == 0) && Marshal.ReadInt32(v, 4112) == 0) d[id] = (uint)Marshal.ReadInt32(v, 8220); } finally { Marshal.FreeHGlobal(v); } } return 0; }); return r == 0 || r == -166 ? d : null;
        }
        public static int Write(string exe, uint id, uint? value, bool keep) { return WriteAll(exe, new Dictionary<uint, uint?> { { id, value } }, keep); }
        /// A null value puts the setting back the way NVIDIA ships it. 0 when the driver kept all of them; otherwise nothing is saved.
        public static int WriteAll(string exe, Dictionary<uint, uint?> set, bool keep)
        {
            bool make = false; foreach (uint? v in set.Values) if (v != null) make = true; int all = Open(exe, make, delegate(IntPtr s, IntPtr p)
            {
                foreach (KeyValuePair<uint, uint?> w in set)
                {
                    int r; if (w.Value == null) { r = Call<Drop>(0x53F0381E)(s, p, w.Key); if (r != 0) r = Call<Drop>(0xE4A26362)(s, p, w.Key); if (r == -160) r = 0; }
                    else { IntPtr v = Clean(Value, 1); try { Marshal.WriteInt32(v, 4100, (int)w.Key); Marshal.WriteInt32(v, 8220, (int)w.Value.Value); r = Call<Two>(0x577DD202)(s, p, v); if (r == 0) { IntPtr back = Clean(Value, 1); try { r = Call<Get>(0x73BF8338)(s, p, w.Key, back); if (r == 0 && (uint)Marshal.ReadInt32(back, 8220) != w.Value.Value) r = -997; } finally { Marshal.FreeHGlobal(back); } } } finally { Marshal.FreeHGlobal(v); } }
                    if (r != 0) return r;
                }
                return keep ? Call<One>(0xFCBC7E14)(s) : 0;
            }); return !make && all == -166 ? 0 : all;
        }
    }
}
