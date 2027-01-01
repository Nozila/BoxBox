using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace BoxBox
{
    /// A device of the house. Proof: what it did to be called what it is called; without one it has no kind.
    public sealed class Thing
    {
        public string Id { get; set; } public string Mac { get; set; } public string Ip { get; set; } public string Name { get; set; } public string Nick { get; set; } public string Kind { get; set; } public string Proof { get; set; } public string Brand { get; set; } public string Model { get; set; } public string First { get; set; } public string Last { get; set; } public bool New { get; set; } public bool Sure { get; set; } /* the person said this relay is not a gate */ public bool Here { get; set; } public List<int> Open { get; set; } public List<string> Offers { get; set; } /* what it said it does on the network, in names a person knows */ public Dictionary<string, string> Doors { get; set; } // Doors: how to talk to it, by kind of talk
        public Thing() { Open = new List<int>(); Offers = new List<string>(); Doors = new Dictionary<string, string>(); }
        public string Title { get { return Nick ?? Name ?? Model ?? (Brand != null ? Lang.T("Aparelho ") + Brand : Lang.T("Não identificado")); } }
        public string Door(string kind) { string s; return Doors.TryGetValue(kind, out s) ? s : null; }
    }

    /// The network this computer is in now.
    sealed class Subnet
    {
        public IPAddress Mine, Gate; public string Id; public int Bits; public int Category = -1, Online = -1 /* whether Windows reaches the internet by it: 1, 0 or -1 */; // Category, as Windows has it: 0 public, 1 private, 2 of a company, -1 unknown
        static uint Number(IPAddress i) { byte[] b = i.GetAddressBytes(); return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]); } static IPAddress Back_(uint n) { return new IPAddress(new byte[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n }); }
        /// Never more than 1022 addresses: in a bigger network, only the ones around this computer.
        uint Mask { get { int b = Math.Max(22, Math.Min(30, Bits)); return uint.MaxValue << 32 - b; } }
        public bool Has(IPAddress i) { return i != null && i.AddressFamily == AddressFamily.InterNetwork && (Number(i) & Mask) == (Number(Mine) & Mask); }
        public List<IPAddress> All() { List<IPAddress> l = new List<IPAddress>(); uint from = Number(Mine) & Mask, to = from | ~Mask; for (uint n = from + 1; n < to; n++) l.Add(Back_(n)); return l; }

        [DllImport("iphlpapi")] static extern int GetBestInterface(uint to, out int which);
        /// null when there is no home network: no cable nor Wi-Fi, or an address that is not a private one. A tunnel to somewhere else is not the house.
        public static Subnet Now()
        {
            int best; if (GetBestInterface(0x08080808, out best) != 0) best = -1; Subnet found = null; try
            {
                foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType != NetworkInterfaceType.Ethernet && n.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 && n.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet) continue; IPInterfaceProperties p = n.GetIPProperties(); IPAddress gate = null; foreach (GatewayIPAddressInformation g in p.GatewayAddresses) if (Yard.Home(g.Address) && !IPAddress.IsLoopback(g.Address)) { gate = g.Address; break; } if (gate == null) continue;
                    foreach (UnicastIPAddressInformation u in p.UnicastAddresses) { if (!Yard.Home(u.Address) || IPAddress.IsLoopback(u.Address)) continue; uint m = Number(u.IPv4Mask); int bits = 0; while (m != 0) { bits += (int)(m & 1); m >>= 1; } Subnet s = new Subnet { Mine = u.Address, Gate = gate, Id = n.Id, Bits = bits }; if (!s.Has(gate)) continue; IPv4InterfaceProperties v = p.GetIPv4Properties(); if (found == null || v != null && v.Index == best) found = s; break; }
                }
            }
            catch (NetworkInformationException) { } if (found != null) { int net; found.Category = Kind(found.Id, out net); found.Online = net; } return found;
        }
        /// What the person told Windows about this network: a public one is a café, a hotel or an airport.
        static int Kind(string id, out int net)
        {
            net = -1; object list = null; try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")); list = Activator.CreateInstance(t); foreach (object c in (System.Collections.IEnumerable)Call(list, "GetNetworkConnections")) { if (new Guid(Call(c, "GetAdapterId").ToString()) != new Guid(id)) continue; net = Convert.ToBoolean(c.GetType().InvokeMember("IsConnectedToInternet", System.Reflection.BindingFlags.GetProperty, null, c, null)) ? 1 : 0; return Convert.ToInt32(Call(Call(c, "GetNetwork"), "GetCategory")); }
            }
            catch (COMException) { } catch (System.Reflection.TargetInvocationException) { } catch (MissingMemberException) { } catch (InvalidCastException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { } finally { if (list != null && Marshal.IsComObject(list)) Marshal.ReleaseComObject(list); } return -1;
        }
        static object Call(object o, string what) { return o.GetType().InvokeMember(what, System.Reflection.BindingFlags.InvokeMethod, null, o, null); }
    }

    /// The only things done on the network. Replaced by the tests, which never touch a real one.
    interface IAir
    {
        byte[] Mac(IPAddress ip); bool Knock(IPAddress ip, int port, int ms); List<KeyValuePair<IPAddress, byte[]>> Call(IPAddress to, int port, byte[] what, int ms); Back Get(Uri u, int most, int ms); object Plug(string ip);
    }
    sealed class Air : IAir
    {
        readonly IPAddress mine; public Air(IPAddress mine) { this.mine = mine; }
        [DllImport("iphlpapi")] static extern int SendARP(int to, int from, byte[] mac, ref int size);
        public byte[] Mac(IPAddress ip) { byte[] m = new byte[6]; int n = 6; return SendARP(BitConverter.ToInt32(ip.GetAddressBytes(), 0), 0, m, ref n) == 0 && n == 6 && !Array.TrueForAll(m, delegate(byte b) { return b == 0; }) ? m : null; }
        public bool Knock(IPAddress ip, int port, int ms) { if (!Yard.Home(ip)) return false; using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)) try { IAsyncResult r = s.BeginConnect(ip, port, null, null); if (!r.AsyncWaitHandle.WaitOne(ms)) return false; s.EndConnect(r); return true; } catch (SocketException) { return false; } catch (ObjectDisposedException) { return false; } }
        public List<KeyValuePair<IPAddress, byte[]>> Call(IPAddress to, int port, byte[] what, int ms)
        {
            List<KeyValuePair<IPAddress, byte[]>> l = new List<KeyValuePair<IPAddress, byte[]>>(); if (!Yard.Home(to) && to.GetAddressBytes()[0] != 239 && !to.Equals(Lan.Bonjour)) return l; using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)) try
            {
                s.Bind(new IPEndPoint(mine, 0)); s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 2); if (!Yard.Home(to)) s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, BitConverter.ToInt32(mine.GetAddressBytes(), 0)); s.ReceiveBufferSize = 1 << 18; s.IOControl(-1744830452, new byte[4], null); /* a closed port of one does not end the wait for the others */ s.SendTo(what, new IPEndPoint(to, port)); Stopwatch w = Stopwatch.StartNew(); byte[] b = new byte[9200];
                while (l.Count < 600) { int left = ms - (int)w.ElapsedMilliseconds; if (left <= 0 || !s.Poll(left * 1000, SelectMode.SelectRead)) break; EndPoint from = new IPEndPoint(IPAddress.Any, 0); int n; try { n = s.ReceiveFrom(b, ref from); } catch (SocketException) { continue; } byte[] c = new byte[n]; Array.Copy(b, c, n); l.Add(new KeyValuePair<IPAddress, byte[]>(((IPEndPoint)from).Address, c)); }
            }
            catch (SocketException) { } return l;
        }
        public object Plug(string ip) { try { return Ai.Get(Ai.Get(Smart.Kasa(new Thing { Ip = ip }, "{\"system\":{\"get_sysinfo\":{}}}"), "system"), "get_sysinfo"); } catch (HomeTrouble) { return null; } }
        public Back Get(Uri u, int most, int ms) { return Yard.Ask(u, "GET", null, null, null, null, most, ms); }
    }

    /// What one device let out during a look around.
    sealed class Clues
    {
        public readonly List<string> Services = new List<string>(), Targets = new List<string>(); public readonly Dictionary<string, string> Text = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); public readonly Dictionary<string, string> Named = new Dictionary<string, string>(); // Services: by mDNS; Targets: by SSDP; Named: how it is called in each service
        public string Location, Deep, /* the description of a router that speaks TR-064 */ Server = "", Friendly, Maker, Model, Device = "", Camera, CameraName, Net, Router, Page, Plug; public bool Tasmota;
        public bool Has(string service) { return Services.Exists(delegate(string s) { return s.StartsWith(service, StringComparison.OrdinalIgnoreCase); }); } public bool Aims(string part) { return Targets.Exists(delegate(string s) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }); }
        public string T(string k) { string v; return Text.TryGetValue(k, out v) ? Yard.Clean(v) : null; } public string N(string service) { string v; return Named.TryGetValue(service, out v) ? Yard.Clean(v) : null; }
    }

    /// The network of the house: who is on it, by what each one says of itself. Only the network of this computer is looked at, at a light pace, and only after the person asks for the first time.
    public sealed class Lan
    {
        public const string File_ = "rede.json"; public List<Thing> All { get; set; } public string Gate { get; set; } /* the router of the network the person asked to look at */ public int Every { get; set; } /* minutes between looks by itself; 0 never */ public string When { get; set; } public string Cut { get; set; } public bool Blind { get; set; } /* the person does not want the way measured with the page closed */ public bool Around { get; set; } /* the person asked to see the other Wi-Fis */ // Cut: why the last look stopped before the end
        public Lan() { All = new List<Thing>(); }
        static string folder; internal static void Look(string where) { folder = where; } internal static string Folder { get { return folder; } } static readonly object gate = new object();
        static string At { get { return folder == null ? null : Path.Combine(folder, File_); } }
        /// Why the list did not open; null when it did or when there is none yet.
        internal static string Lost { get { return Unread.Why(At); } }
        public static long Stamp { get { string f = At; return f == null || !File.Exists(f) ? 0 : File.GetLastWriteTimeUtc(f).Ticks; } }
        public static Lan Now
        {
            get
            {
                string f = At; for (int i = 0; f != null && i < 4; i++) try { if (!Store.There(f)) break; /* in the middle of a swap it is away for an instant, and that is not an empty list */ Lan l = Ai.Js().Deserialize<Lan>(Store.Text(f)); if (l == null || l.All == null) break; l.All.RemoveAll(delegate(Thing t) { return t == null || t.Id == null || !Yard.Home(t.Ip); }); foreach (Thing t in l.All) { if (t.Open == null) t.Open = new List<int>(); if (t.Offers == null) t.Offers = new List<string>(); if (t.Doors == null) t.Doors = new Dictionary<string, string>(); } return l; } catch (IOException) { Thread.Sleep(30); } catch (UnauthorizedAccessException) { Thread.Sleep(30); } catch (ArgumentException) { break; } catch (InvalidOperationException) { break; } return new Lan();
            }
        }
        /// The window and the program near the clock write the same file, so each one waits for its turn.
        public static bool Edit(Action<Lan> change) { if (folder == null) return false; using (Mutex m = new Mutex(false, "BoxBox.Rede")) { bool mine = false; try { try { mine = m.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; } if (!mine || Unread.Why(At) != null) return false; /* what did not open is never written over */ lock (gate) { Lan l = Now; change(l); return Store.Write(At, Ai.Js().Serialize(l)); } } finally { if (mine) m.ReleaseMutex(); } } }
        public Thing Find(string id) { return All.Find(delegate(Thing t) { return t.Id == id; }); }

        // ---- questions, as each protocol writes them
        internal static readonly IPAddress Bonjour = new IPAddress(new byte[] { 224, 0, 0, 251 }), Shout = new IPAddress(new byte[] { 239, 255, 255, 250 });
        static readonly string[] Asked = { "_services._dns-sd._udp", "_googlecast._tcp", "_airplay._tcp", "_raop._tcp", "_hap._tcp", "_ipp._tcp", "_printer._tcp", "_spotify-connect._tcp", "_amzn-wplay._tcp", "_amzn-alexa._tcp", "_androidtvremote2._tcp", "_hue._tcp", "_shelly._tcp", "_wled._tcp", "_elg._tcp", "_nanoleafapi._tcp", "_esphomelib._tcp", "_matter._tcp", "_matterc._udp", "_axis-video._tcp", "_rtsp._tcp", "_smb._tcp", "_sonos._tcp", "_home-assistant._tcp", "_companion-link._tcp", "_workstation._tcp", "_http._tcp" };
        /// kind: 12 asks for a name, 33 for the state of a Windows name.
        internal static byte[] Question(int kind, bool alone, params string[] names)
        {
            MemoryStream m = new MemoryStream(); m.Write(new byte[] { 0, 0, (byte)(alone ? 1 : 0), 0, (byte)(names.Length >> 8), (byte)names.Length, 0, 0, 0, 0, 0, 0 }, 0, 12); foreach (string n in names) { foreach (string part in n.Split('.')) { byte[] b = Encoding.UTF8.GetBytes(part); m.WriteByte((byte)b.Length); m.Write(b, 0, b.Length); } m.WriteByte(0); m.Write(new byte[] { 0, (byte)kind, (byte)(alone ? 0 : 0x80), 1 }, 0, 4); } return m.ToArray();
        }
        internal static byte[] Search(string what) { return Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: " + what + "\r\n\r\n"); }
        internal static byte[] Probe(string id) { return Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?><e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:w=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\"><e:Header><w:MessageID>uuid:" + id + "</w:MessageID><w:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header><e:Body><d:Probe><d:Types>dn:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>"); }

        // ---- answers
        internal sealed class Record { public string Name, Text; public int Type, Port; public List<string> More = new List<string>(); }
        static string Name_(byte[] b, ref int at)
        {
            StringBuilder s = new StringBuilder(); int i = at, jumps = 0; bool gone = false; while (true) { if (i >= b.Length) return null; int n = b[i]; if (n == 0) { i++; break; } if ((n & 0xC0) == 0xC0) { if (i + 1 >= b.Length || ++jumps > 12) return null; if (!gone) at = i + 2; gone = true; i = (n & 63) << 8 | b[i + 1]; continue; } if (n > 63 || i + 1 + n > b.Length || s.Length + n > 255) return null; if (s.Length > 0) s.Append('.'); s.Append(Encoding.UTF8.GetString(b, i + 1, n)); i += 1 + n; } if (!gone) at = i; return s.ToString();
        }
        /// Everything a DNS answer says. What does not fit in it is left out, never read past the end.
        internal static List<Record> Records(byte[] b)
        {
            List<Record> l = new List<Record>(); if (b == null || b.Length < 12 || (b[2] & 0x80) == 0) return l; int at = 12, asks = b[4] << 8 | b[5], all = (b[6] << 8 | b[7]) + (b[8] << 8 | b[9]) + (b[10] << 8 | b[11]); for (int i = 0; i < asks; i++) { if (Name_(b, ref at) == null) return l; at += 4; }
            for (int i = 0; i < all && i < 400; i++)
            {
                Record r = new Record(); r.Name = Name_(b, ref at); if (r.Name == null || at + 10 > b.Length) return l; r.Type = b[at] << 8 | b[at + 1]; int size = b[at + 8] << 8 | b[at + 9]; at += 10; if (at + size > b.Length) return l; int p = at; at += size;
                if (r.Type == 12) r.Text = Name_(b, ref p); else if (r.Type == 33 && size > 6) { r.Port = b[p + 4] << 8 | b[p + 5]; p += 6; r.Text = Name_(b, ref p); } else if (r.Type == 16) { while (p < at) { int n = b[p++]; if (p + n > at) break; if (n > 0) r.More.Add(Encoding.UTF8.GetString(b, p, n)); p += n; } } else if (r.Type == 1 && size == 4) r.Text = new IPAddress(new byte[] { b[p], b[p + 1], b[p + 2], b[p + 3] }).ToString(); l.Add(r);
            }
            return l;
        }
        internal static void Bonjour_(byte[] b, Clues c)
        {
            foreach (Record r in Records(b))
            {
                Match m = Regex.Match(r.Name ?? "", @"^(?:(.+)\.)?(_[\w-]+\._(?:tcp|udp))\.local$", RegexOptions.IgnoreCase); if (r.Type == 12 && r.Text != null) { Match t = Regex.Match(r.Text, @"^(?:(.+)\.)?(_[\w-]+\._(?:tcp|udp))\.local$", RegexOptions.IgnoreCase); if (!t.Success) continue; Service(c, t.Groups[2].Value, t.Groups[1].Success ? t.Groups[1].Value : null); } else if (m.Success && (r.Type == 33 || r.Type == 16)) { Service(c, m.Groups[2].Value, m.Groups[1].Success ? m.Groups[1].Value : null); if (r.Port > 0) c.Text["port " + m.Groups[2].Value.ToLowerInvariant()] = r.Port.ToString(); foreach (string s in r.More) { int e = s.IndexOf('='); if (e > 0 && c.Text.Count < 200) { c.Text[m.Groups[2].Value.ToLowerInvariant() + " " + s.Substring(0, e)] = s.Substring(e + 1); } } }
            }
        }
        static void Service(Clues c, string s, string name) { s = s.ToLowerInvariant(); if (s == "_dns-sd._udp" || c.Services.Count > 60) return; if (!c.Services.Contains(s)) c.Services.Add(s); if (name != null && !name.StartsWith("_") && !c.Named.ContainsKey(s)) c.Named[s] = name; }
        /// Headers of a SSDP answer. The address it points to is only kept when it is of the device itself.
        internal static void Ssdp(byte[] b, string ip, Clues c)
        {
            string[] l = Encoding.UTF8.GetString(b, 0, Math.Min(b.Length, 4096)).Split('\n'); if (!l[0].StartsWith("HTTP/1.") && !l[0].StartsWith("NOTIFY")) return; bool deep = Array.Exists(l, delegate(string x) { return Regex.IsMatch(x, @"^(?:ST|NT|USN):.*dslforum-org", RegexOptions.IgnoreCase); }); foreach (string x in l) { int i = x.IndexOf(':'); if (i < 1) continue; string k = x.Substring(0, i).Trim().ToUpperInvariant(), v = x.Substring(i + 1).Trim(); if ((k == "ST" || k == "NT" || k == "USN") && c.Targets.Count < 80) c.Targets.Add(v); else if (k == "SERVER") c.Server = v; else if (k == "LOCATION") { Uri u; if (!Uri.TryCreate(v, UriKind.Absolute, out u) || u.Host != ip) continue; if (deep) c.Deep = v; else if ((c.Location == null || v.IndexOf("rootDesc", StringComparison.OrdinalIgnoreCase) >= 0)) c.Location = v; } } if (deep) c.Targets.RemoveAll(delegate(string x) { return x.IndexOf("dslforum-org", StringComparison.OrdinalIgnoreCase) >= 0; }); /* it is not the same door as the one without a password */
        }
        /// The lamps of Yeelight have a call of their own, in another door.
        internal static void Bulb(byte[] b, string ip, Clues c) { string s = Encoding.UTF8.GetString(b, 0, Math.Min(b.Length, 4096)); Match m = Regex.Match(s, @"^Location:\s*yeelight://([\d.]+):(\d{1,5})\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline); if (!m.Success || m.Groups[1].Value != ip) return; c.Text["yeelight"] = m.Groups[2].Value; Match k = Regex.Match(s, @"^model:\s*(\w{1,30})\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline); if (k.Success) c.Model = k.Groups[1].Value; }
        internal static void Describe(byte[] xml, Clues c) { XmlDocument d = Yard.Xml(xml); c.Friendly = Yard.One(d, "friendlyName") ?? c.Friendly; c.Maker = Yard.One(d, "manufacturer") ?? c.Maker; c.Model = Yard.One(d, "modelName") ?? c.Model; foreach (XmlElement e in Yard.All(d, "deviceType")) c.Device += " " + e.InnerText; foreach (XmlElement e in Yard.All(d, "serviceType")) c.Device += " " + e.InnerText; if (c.Device.Length > 4000) c.Device = c.Device.Substring(0, 4000); }
        /// The answer of a camera to the call of ONVIF.
        internal static void Match_(byte[] xml, string ip, Clues c)
        {
            XmlDocument d = Yard.Xml(xml); string at = Yard.All(d, "XAddrs").Count == 0 ? null : Yard.All(d, "XAddrs")[0].InnerText; if (at == null) return; foreach (string s in at.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) { Uri u = Yard.Own(s, ip); if (u != null) { c.Camera = u.AbsoluteUri; break; } }
            if (Yard.All(d, "Scopes").Count > 0) foreach (Match m in Regex.Matches(Yard.All(d, "Scopes")[0].InnerText, @"onvif://www\.onvif\.org/(name|hardware)/(\S+)")) { string v = Yard.Clean(Uri.UnescapeDataString(m.Groups[2].Value)); if (m.Groups[1].Value == "name") c.CameraName = v; else c.Model = v; }
        }
        /// The name a computer with Windows gives to itself.
        internal static string Windows_(byte[] b) { if (b == null || b.Length < 57 || (b[2] & 0x80) == 0) return null; int n = b[56]; for (int i = 0; i < n && 57 + i * 18 + 18 <= b.Length; i++) { int p = 57 + i * 18; if (b[p + 15] == 0 && (b[p + 16] & 0x80) == 0) return Yard.Clean(Encoding.ASCII.GetString(b, p, 15)); } return null; }
        internal static readonly byte[] WindowsAsk = Encoding.ASCII.GetBytes("\0\x01\0\0\0\x01\0\0\0\0\0\0 CKAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\0\0!\0\x01");

        // ---- brands
        /// The first three bytes of the physical address, only the ones known for sure. From the public list of the IEEE: https://standards-oui.ieee.org/
        static readonly string[][] Makers = { new string[] { "Raspberry Pi", "B827EB DCA632 E45F01" }, new string[] { "Espressif", "240AC4 30AEA4 A4CF12" }, new string[] { "Philips Hue", "001788" }, new string[] { "Sonos", "000E58 5CAAFD" }, new string[] { "Hikvision", "4419B6 C056E3 BCAD28" }, new string[] { "Dahua", "3CEF8C 4C11BF" }, new string[] { "Axis", "00408C ACCC8E" }, new string[] { "TP-Link", "50C7BF" }, new string[] { "Google", "F4F5D8" }, new string[] { "Amazon", "44650D FC65DE" } };
        internal static string Brand_(string mac) { string k = (mac ?? "").Replace(":", ""); if (k.Length < 6) return null; k = k.Substring(0, 6); foreach (string[] m in Makers) if (m[1].Contains(k)) return m[0]; return null; }
        /// Phones and new computers invent an address for each network, and say so in the address itself.
        internal static bool Invented(string mac) { byte b; return mac != null && mac.Length > 2 && byte.TryParse(mac.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out b) && (b & 2) != 0; }

        /// What it is, by what it did. Nothing proved, nothing said.
        internal static void Tell(Thing t, Clues c, bool router, bool self)
        {
            Action<string, string> is_ = delegate(string kind, string proof) { if (t.Kind != null) return; t.Kind = kind; t.Proof = proof; }; string said = Lang.T("Anunciou o serviço "), md = c.T("_googlecast._tcp md"); t.Kind = t.Proof = null; string own = Brand_(t.Mac);
            if (router) is_("router", Lang.T("É por ele que esta casa sai para a internet.")); if (self) is_("computer", Lang.T("É este computador."));
            if (c.Camera != null) { is_("camera", Lang.T("Respondeu como câmera pelo ONVIF.")); t.Doors["onvif"] = c.Camera; } if (c.Has("_axis-video")) is_("camera", said + "_axis-video.");
            if (c.Aims("InternetGatewayDevice") && c.Location != null) t.Doors["igd"] = c.Location; if (c.Deep != null) t.Doors["tr64"] = c.Deep; if (c.Location != null && (c.Aims("MediaRenderer") || c.Device.Contains("MediaRenderer"))) t.Doors["av"] = c.Location;
            if (c.Aims("roku:ecp")) { is_("tv", Lang.T("Respondeu como Roku pelo SSDP.")); t.Doors["roku"] = "http://" + t.Ip + ":8060/"; }
            if (c.Has("_googlecast")) { t.Doors["cast"] = c.T("port _googlecast._tcp") ?? "8009"; is_(md != null && Regex.IsMatch(md, "Home|Mini|Audio|Hub", RegexOptions.IgnoreCase) ? "speaker" : "tv", said + "Google Cast" + (md == null ? "." : ": " + md + ".")); }
            if (c.Has("_amzn-wplay")) is_("tv", said + "Fire TV."); if (c.Has("_amzn-alexa")) is_("echo", said + "Alexa."); if (c.Has("_androidtvremote2")) { t.Doors["androidtv"] = c.T("port _androidtvremote2._tcp") ?? "6466"; is_("tv", said + "Android TV."); }
            string apple = c.T("_airplay._tcp model") ?? c.T("_raop._tcp am"); if (apple != null) t.Doors["airplay"] = "7000"; if (apple != null && apple.StartsWith("AudioAccessory")) is_("speaker", Lang.T("Anunciou AirPlay como HomePod.")); else if (apple != null && apple.StartsWith("AppleTV")) is_("tv", Lang.T("Anunciou AirPlay como Apple TV.")); else if (apple != null && Regex.IsMatch(apple, "^(?:Mac|iMac)")) is_("computer", Lang.T("Anunciou AirPlay como Mac.")); else if (apple != null) is_("tv", Lang.T("Anunciou AirPlay: ") + apple + ".");
            if (Regex.IsMatch(c.Maker ?? "", "Samsung", RegexOptions.IgnoreCase) && t.Open.Contains(8001)) t.Doors["samsung"] = "8002"; if (c.Aims("lge-com:service:webos") || Regex.IsMatch(c.Maker ?? "", "^LG", RegexOptions.IgnoreCase) && (t.Open.Contains(3000) || t.Open.Contains(3001))) { t.Doors["lg"] = "3001"; is_("tv", Lang.T("Respondeu como TV da LG pelo SSDP.")); }
            if (c.Has("_hue")) { is_("hub", said + "Philips Hue."); t.Doors["hue"] = "1"; } if (c.Has("_shelly") || (c.N("_http._tcp") ?? "").StartsWith("shelly", StringComparison.OrdinalIgnoreCase)) { is_("plug", said + "Shelly."); t.Doors["shelly"] = c.T("_http._tcp gen") ?? c.T("_shelly._tcp gen") ?? "1"; } if (c.Has("_wled")) { is_("light", said + "WLED."); t.Doors["wled"] = "1"; }
            if (c.T("yeelight") != null) { is_("light", Lang.T("Respondeu como lâmpada Yeelight.")); t.Doors["yeelight"] = c.T("yeelight"); } if (c.T("lifx") != null) { is_("light", Lang.T("Respondeu como luz LIFX.")); t.Doors["lifx"] = c.T("lifx"); } if (c.T("govee") != null) { is_("light", Lang.T("Respondeu como luz Govee.")); t.Doors["govee"] = c.T("govee"); } if (c.Has("_elg")) { is_("light", said + "Elgato Key Light."); t.Doors["elgato"] = c.T("port _elg._tcp") ?? Elgato.DefaultPort.ToString(); } if (c.Has("_nanoleafapi")) { is_("light", said + "Nanoleaf."); t.Doors["nanoleaf"] = c.T("port _nanoleafapi._tcp") ?? Nanoleaf.DefaultPort.ToString(); } if (c.Plug != null) { is_("plug", Lang.T("Respondeu como tomada da TP-Link.")); t.Doors["kasa"] = "9999"; } if (c.Tasmota) { is_("plug", Lang.T("A página dele diz que usa Tasmota.")); t.Doors["tasmota"] = "1"; }
            if (c.Has("_sonos")) is_("speaker", said + "Sonos."); if (c.Has("_ipp") || c.Has("_printer")) is_("printer", said + Lang.T("de impressão.")); if (c.Has("_home-assistant")) is_("hub", said + "Home Assistant."); if (c.Has("_esphomelib")) is_("gadget", said + "ESPHome.");
            if (c.Device.Contains("MediaRenderer") || c.Aims("dial-multiscreen-org")) is_("tv", Lang.T("Respondeu pelo SSDP como aparelho que toca vídeo ou som.")); if (c.Device.Contains("Printer")) is_("printer", Lang.T("Respondeu como impressora pelo SSDP.")); if (c.Device.Contains("InternetGatewayDevice") || c.Device.Contains("WLANAccessPoint")) is_("router", Lang.T("Respondeu como roteador pelo SSDP."));
            if (c.Has("_hap")) { string ci = c.T("_hap._tcp ci"); is_(ci == "17" || ci == "18" ? "camera" : ci == "5" ? "light" : ci == "7" ? "plug" : ci == "2" ? "hub" : "gadget", Lang.T("Anunciou ser acessório do Apple Casa.")); t.Doors["hap"] = "1"; } if (c.Has("_matter")) { is_("gadget", Lang.T("Anunciou ser aparelho Matter.")); t.Doors["matter"] = "1"; }
            if (t.Open.Contains(554) || t.Open.Contains(8554)) { t.Doors["rtsp"] = t.Open.Contains(554) ? "554" : "8554"; is_("maybe", Lang.T("Tem aberta a porta ") + t.Doors["rtsp"] + Lang.T(", usada por câmeras. Pode ser uma.")); } if (t.Open.Contains(37777) || t.Open.Contains(34567)) is_("maybe", Lang.T("Tem aberta a porta ") + (t.Open.Contains(37777) ? "37777" : "34567") + Lang.T(", usada por câmeras. Pode ser uma."));
            if (c.Net != null) is_("computer", Lang.T("Respondeu com nome de rede do Windows.")); if (c.Has("_smb") || c.Has("_workstation")) is_("computer", said + Lang.T("de arquivos.")); if (c.Has("_companion-link")) is_("apple", said + Lang.T("dos aparelhos da Apple."));
            if (own == "Amazon") is_("amazon", Lang.T("O endereço físico é da Amazon: Echo, Fire TV ou Kindle.")); else if (own != null && t.Kind == null) t.Proof = Lang.T("Só se sabe a marca, pelo começo do endereço físico."); else if (t.Kind == null) t.Proof = Invented(t.Mac) ? Lang.T("Deve ser um celular ou notebook: os novos escondem a marca.") : Lang.T("Está na rede, mas não disse o que é.");
            string dig = c.N("_googlecast._tcp"); t.Name = Yard.Clean(c.CameraName ?? c.Plug ?? c.T("_googlecast._tcp fn") ?? c.N("_airplay._tcp") ?? c.N("_amzn-wplay._tcp") ?? c.N("_androidtvremote2._tcp") ?? c.Friendly ?? c.N("_hap._tcp") ?? c.N("_ipp._tcp") ?? c.N("_wled._tcp") ?? c.N("_smb._tcp") ?? c.N("_companion-link._tcp") ?? c.N("_http._tcp") ?? dig ?? c.Net ?? c.Router ?? c.Page); t.Brand = Yard.Clean(c.Maker) ?? own; t.Model = Yard.Clean(c.Model ?? md ?? apple); t.Offers = Offers_(t, c);
        }

        /// What it can be used for from here, by what it announced and by the doors that answered.
        static List<string> Offers_(Thing t, Clues c)
        {
            List<string> l = new List<string>(); Action<bool, string> put = delegate(bool has, string name) { if (has && !l.Contains(name)) l.Add(name); }; put(t.Door("onvif") != null, "ONVIF"); put(t.Door("rtsp") != null || c.Has("_rtsp"), "RTSP"); put(c.Has("_googlecast"), "Google Cast"); put(c.Has("_airplay") || c.Has("_raop"), "AirPlay"); put(t.Door("av") != null, "DLNA"); put(c.Has("_spotify-connect"), "Spotify Connect"); put(c.Has("_ipp") || c.Has("_printer"), Lang.T("Impressão")); put(c.Has("_smb"), Lang.T("Arquivos")); put(c.Has("_hap"), "Apple Casa"); put(c.Has("_matter"), "Matter"); put(c.Has("_amzn-alexa"), "Alexa"); put(t.Door("igd") != null, "UPnP"); put(t.Door("tr64") != null, "TR-064");
            foreach (string[] x in new string[][] { new string[] { "hue", "Philips Hue" }, new string[] { "shelly", "Shelly" }, new string[] { "wled", "WLED" }, new string[] { "tasmota", "Tasmota" }, new string[] { "kasa", "Kasa" }, new string[] { "yeelight", "Yeelight" }, new string[] { "lifx", "LIFX" }, new string[] { "elgato", "Elgato" }, new string[] { "govee", "Govee" }, new string[] { "nanoleaf", "Nanoleaf" }, new string[] { "roku", "Roku" }, new string[] { "androidtv", "Android TV" } }) put(t.Door(x[0]) != null, x[1]); put(t.Open.Contains(8123), "Home Assistant"); put(t.Open.Contains(80) || t.Open.Contains(443) || t.Open.Contains(8080), Lang.T("Página própria")); return l;
        }

        // ---- the look around
        static readonly int[] Doors_ = { 80, 443, 554, 8554, 8080, 8000, 8001, 3000, 3001, 8060, 8123, 9999, 34567, 37777, 55443 };
        static void Each<T>(List<T> l, int at_once, Func<bool> halt, Action<T> go)
        {
            int next = -1, left = at_once; using (ManualResetEvent done = new ManualResetEvent(false)) { for (int i = 0; i < at_once; i++) { Thread t = new Thread(delegate() { try { while (!halt()) { int n = Interlocked.Increment(ref next); if (n >= l.Count) break; try { go(l[n]); } catch (Exception) { } /* one device that answers nonsense must not take the program down */ } } finally { if (Interlocked.Decrement(ref left) == 0) done.Set(); } }, 262144); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); } done.WaitOne(); }
        }
        /// The router gives another address to a device whenever it wants. Before talking to one: is it still the same one there? If not, where is it now? null: it is where it was, or it is not in the house.
        internal static string Moved(Subnet net, IAir air, Thing t)
        {
            IPAddress was; if (IPAddress.TryParse(t.Ip ?? "", out was)) { byte[] m = air.Mac(was); if (m != null && Mac_(m) == t.Mac) return null; } string at = null; Each(net.All(), 24, delegate { return at != null; }, delegate(IPAddress i) { if (i.Equals(net.Mine) || i.Equals(was)) return; byte[] m = air.Mac(i); if (m != null && Mac_(m) == t.Mac) at = i.ToString(); }); return at;
        }
        /// The same device in another address: what it said of itself goes along.
        internal static void Put(Thing t, string ip) { string old = t.Ip; foreach (string k in new List<string>(t.Doors.Keys)) t.Doors[k] = Regex.Replace(t.Doors[k] ?? "", "(?<=://)" + Regex.Escape(old ?? "?") + "(?=[:/]|$)", ip); t.Ip = ip; t.Here = true; t.Last = Store.Stamp(DateTime.Now); }
        static readonly Dictionary<string, DateTime> lost_ = new Dictionary<string, DateTime>();
        /// Only in the network the person asked to look at, and only by the number the device was made with: one that changes it on purpose cannot be found by it.
        internal static void Settle(Thing t)
        {
            IPAddress i; if (t.Mac == null || Invented(t.Mac) || IPAddress.TryParse(t.Ip ?? "", out i) && IPAddress.IsLoopback(i)) return; lock (lost_) { DateTime d; if (lost_.TryGetValue(t.Id, out d) && (DateTime.UtcNow - d).TotalSeconds < 20) return; } Subnet net = Subnet.Now(); if (net == null || net.Category == 0) return; Air air = new Air(net.Mine); byte[] gate = air.Mac(net.Gate); if ((gate == null ? net.Gate.ToString() : Mac_(gate)) != Now.Gate) return;
            string at = Moved(net, air, t); if (at == null) { byte[] m = air.Mac(IPAddress.Parse(t.Ip)); if (m == null || Mac_(m) != t.Mac) lock (lost_) lost_[t.Id] = DateTime.UtcNow; return; } Put(t, at); string id = t.Id; Edit(delegate(Lan w) { Thing x = w.Find(id); if (x != null) Put(x, at); });
        }
        internal static string Mac_(byte[] m) { return BitConverter.ToString(m).Replace('-', ':'); }
        /// Everybody that answers now. step: from 0 to 100. halt: a game was opened, or the person said to stop.
        internal static List<Thing> Scan(Subnet net, IAir air, Func<bool> halt, Action<int> step)
        {
            Dictionary<string, Thing> here = new Dictionary<string, Thing>(); Dictionary<string, Clues> clues = new Dictionary<string, Clues>(); object turn = new object(); Func<IPAddress, Clues> of = delegate(IPAddress i) { lock (turn) { Clues c; string k = i.ToString(); if (!clues.TryGetValue(k, out c)) clues[k] = c = new Clues(); return c; } }; List<IPAddress> all = net.All(); int seen = 0;
            Each(all, 24, halt, delegate(IPAddress i) { byte[] m = i.Equals(net.Mine) ? null : air.Mac(i); lock (turn) if (m != null || i.Equals(net.Mine)) here[i.ToString()] = new Thing { Ip = i.ToString(), Mac = m == null ? null : Mac_(m) }; step(Interlocked.Increment(ref seen) * 45 / all.Count); }); if (halt()) return null;
            List<string> asked = new List<string>(); foreach (string s in Asked) asked.Add(s + ".local"); Action<IPAddress, int, byte[], int, Action<Clues, string, byte[]>> hear = delegate(IPAddress to, int port, byte[] what, int ms, Action<Clues, string, byte[]> take) { foreach (KeyValuePair<IPAddress, byte[]> a in air.Call(to, port, what, ms)) { if (!net.Has(a.Key)) continue; Clues c = of(a.Key); lock (c) take(c, a.Key.ToString(), a.Value); lock (turn) { string k = a.Key.ToString(); if (!here.ContainsKey(k)) here[k] = new Thing { Ip = k }; } } };
            List<Action> calls = new List<Action> { delegate { hear(Bonjour, 5353, Question(12, false, asked.ToArray()), 2500, delegate(Clues c, string ip, byte[] b) { Bonjour_(b, c); }); }, delegate { for (int n = 0; n < 2; n++) hear(Shout, 1900, Search("ssdp:all"), 3000, delegate(Clues c, string ip, byte[] b) { Ssdp(b, ip, c); }); }, delegate { for (int n = 0; n < 2; n++) hear(Shout, 3702, Probe(Guid.NewGuid().ToString()), 2000, delegate(Clues c, string ip, byte[] b) { Match_(b, ip, c); }); }, delegate { hear(Shout, 1982, Search("wifi_bulb"), 2000, delegate(Clues c, string ip, byte[] b) { Bulb(b, ip, c); }); }, delegate { foreach (KeyValuePair<IPAddress, int> lx in Lifx.Discover(IPAddress.Broadcast, Lifx.DefaultPort, 1500)) { if (!net.Has(lx.Key)) continue; Clues c = of(lx.Key); lock (c) c.Text["lifx"] = lx.Value.ToString(); lock (turn) { string k = lx.Key.ToString(); if (!here.ContainsKey(k)) here[k] = new Thing { Ip = k }; } } }, delegate { foreach (KeyValuePair<IPAddress, string> gv in Govee.Discover(Govee.Multicast, Govee.ScanPort, Govee.ReplyPort, 1500)) { if (!net.Has(gv.Key)) continue; Clues c = of(gv.Key); lock (c) { c.Text["govee"] = Govee.ControlPort.ToString(); if (c.Model == null) c.Model = gv.Value; } lock (turn) { string k = gv.Key.ToString(); if (!here.ContainsKey(k)) here[k] = new Thing { Ip = k }; } } } }; Each(calls, 3, halt, delegate(Action a) { a(); }); step(55); if (halt()) return null;
            List<Thing> l = new List<Thing>(here.Values); seen = 0; Each(l, 8, halt, delegate(Thing t)
            {
                IPAddress i = IPAddress.Parse(t.Ip); Clues c = of(i); if (!i.Equals(net.Mine)) { foreach (int p in Doors_) if (!halt() && air.Knock(i, p, 350)) t.Open.Add(p); }
                string told = c.Location ?? c.Deep; Uri u = told == null ? null : Yard.Own(told, t.Ip); if (u != null) { Back b = air.Get(u, 262144, 3000); if (b != null && b.Code == 200) Describe(b.Body, c); }
                if (c.Services.Count == 0 && c.Friendly == null && !i.Equals(net.Mine)) { foreach (KeyValuePair<IPAddress, byte[]> a in air.Call(i, 137, WindowsAsk, 700)) if (a.Key.Equals(i)) c.Net = Windows_(a.Value); byte[] q = i.GetAddressBytes(); foreach (KeyValuePair<IPAddress, byte[]> a in air.Call(net.Gate, 53, Question(12, true, q[3] + "." + q[2] + "." + q[1] + "." + q[0] + ".in-addr.arpa"), 700)) foreach (Record r in Records(a.Value)) if (r.Type == 12 && r.Text != null && a.Key.Equals(net.Gate)) c.Router = Yard.Clean(r.Text.Split('.')[0]); }
                if (c.Friendly == null && c.Camera == null && (i.Equals(net.Gate) || c.Services.Count == 0) && t.Open.Contains(80)) { Back b = air.Get(new Uri("http://" + t.Ip + "/"), 65536, 2500); Match m = b == null || b.Code != 200 ? Match.Empty : Regex.Match(b.Text, @"<title[^>]*>([^<]{2,80})</title>", RegexOptions.IgnoreCase); if (m.Success) c.Page = Yard.Clean(WebUtility.HtmlDecode(m.Groups[1].Value)); if (b != null && b.Code == 200 && b.Text.Contains("Tasmota") && b.Text.Contains("Theo Arends")) c.Tasmota = true; }
                if (t.Open.Contains(9999)) { object plug = air.Plug(t.Ip); if (plug != null) { c.Plug = Yard.Clean(Ai.Get(plug, "alias") as string) ?? "TP-Link"; c.Model = Yard.Clean(Ai.Get(plug, "model") as string) ?? c.Model; } }
                Tell(t, c, i.Equals(net.Gate), i.Equals(net.Mine)); if (i.Equals(net.Mine)) t.Name = Environment.MachineName; t.Id = t.Mac ?? "ip " + t.Ip; step(55 + Interlocked.Increment(ref seen) * 45 / l.Count);
            }); return halt() ? null : l;
        }
        /// Puts a look together with what was known. Gives back who had never been seen; on the first look of a network, nobody is news.
        internal static List<Thing> Merge(Lan w, List<Thing> l, string router, DateTime now)
        {
            bool first = w.When == null || w.Gate != router; if (w.Gate != router) w.All.Clear(); w.Gate = router; w.When = Store.Stamp(now); w.Cut = null; List<Thing> news = new List<Thing>(); foreach (Thing t in w.All) t.Here = false;
            foreach (Thing t in l) { Thing old = w.Find(t.Id); t.Here = true; t.First = old == null ? Store.Stamp(now) : old.First; t.Last = Store.Stamp(now); if (old == null) { t.New = !first; if (t.New) news.Add(t); } else { t.New = old.New; t.Nick = old.Nick; t.Sure = old.Sure; if (t.Name == null) t.Name = old.Name; if (t.Kind == null && old.Kind != null) { t.Kind = old.Kind; t.Proof = old.Proof; t.Brand = t.Brand ?? old.Brand; t.Model = t.Model ?? old.Model; } foreach (KeyValuePair<string, string> d in old.Doors) if (!t.Doors.ContainsKey(d.Key) && d.Key != "rtsp") t.Doors[d.Key] = d.Value; w.All.Remove(old); } w.All.Add(t); }
            w.All.RemoveAll(delegate(Thing t) { return !t.Here && t.Nick == null && Invented(t.Mac) && (now - Store.Time(t.Last)).TotalDays > 30; }); return news;
        }
        static int busy; internal static bool Busy { get { return busy != 0; } } internal static int Done; internal static volatile bool Stop;
        /// The person's own look: null when it went well, or why not. open: they were told that the network is a public one and want it even so.
        internal static string Run(Func<bool> game, bool open, out List<Thing> news)
        {
            news = new List<Thing>(); if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return Lang.T("Já estou olhando a rede."); try
            {
                Stop = false; Done = 0; if (game()) return Lang.T("Com um jogo aberto eu não olho a rede. Tente quando fechar."); Subnet net = Subnet.Now(); if (net == null) return Lang.T("Não achei uma rede de casa: confira o cabo ou o Wi-Fi."); if (net.Category == 0 && !open) return Public; Air air = new Air(net.Mine); List<Thing> l = Scan(net, air, delegate { return Stop || game(); }, delegate(int p) { Done = Math.Max(Done, p); });
                if (l == null) { string why = game() ? Lang.T("Parei porque um jogo abriu.") : Lang.T("Parei no meio, como você pediu."); Edit(delegate(Lan w) { w.Cut = why; }); return why; } byte[] m = air.Mac(net.Gate); string router = m == null ? net.Gate.ToString() : Mac_(m); List<Thing> n = news; bool ok = Edit(delegate(Lan w) { if (w.Gate != router) Nerve.Forget(); /* the story kept was of another network */ n.AddRange(Merge(w, l, router, DateTime.Now)); }); return ok ? null : Lang.T("Não consegui gravar. Tente de novo.");
            }
            finally { busy = 0; }
        }
        internal static readonly string Public = Lang.T("O Windows marca esta rede como pública. Só olho se ela for sua e você confirmar.");
        /// By itself, from the program near the clock: only the network the person already looked at, never a public one and never over a game. null when it was not the time.
        internal static List<Thing> Round(Func<bool> game)
        {
            Lan w = Now; if (w.Every <= 0 || w.Gate == null || (DateTime.Now - Store.Time(w.When)).TotalMinutes < w.Every || game()) return null; Subnet net = Subnet.Now(); if (net == null || net.Category == 0) return null; byte[] m = new Air(net.Mine).Mac(net.Gate); if ((m == null ? net.Gate.ToString() : Mac_(m)) != w.Gate) return null; List<Thing> news; return Run(game, false, out news) == null ? news : null;
        }
        /// Kind, name for one, and picture.
        static readonly string[][] Kinds = { new string[] { "router", Lang.T("Roteador"), "\uE968" }, new string[] { "computer", Lang.T("Computador"), "\uE977" }, new string[] { "camera", Lang.T("Câmera"), "\uE722" }, new string[] { "maybe", Lang.T("Talvez câmera"), "\uE722" }, new string[] { "tv", Lang.T("TV ou caixa de TV"), "\uE7F4" }, new string[] { "speaker", Lang.T("Caixa de som"), "\uE7F5" }, new string[] { "echo", "Echo", "\uE7F5" }, new string[] { "amazon", "Amazon", "\uE7F5" }, new string[] { "printer", Lang.T("Impressora"), "\uE749" }, new string[] { "hub", Lang.T("Central da casa"), "\uE80F" }, new string[] { "light", Lang.T("Luz"), "\uEA80" }, new string[] { "plug", Lang.T("Tomada ou relé"), "\uE945" }, new string[] { "gadget", Lang.T("Acessório"), "\uE950" }, new string[] { "apple", "Apple", "\uE8EA" } };
        internal static string Kind(string id) { string[] k = Array.Find(Kinds, delegate(string[] x) { return x[0] == id; }); return k == null ? Lang.T("Não identificado") : k[1]; } internal static string Glyph(string id) { string[] k = Array.Find(Kinds, delegate(string[] x) { return x[0] == id; }); return k == null ? "\uE9CE" : k[2]; }
        internal static int Order(string id) { int i = Array.FindIndex(Kinds, delegate(string[] x) { return x[0] == id; }); return i < 0 ? 99 : i; }
    }
}
