using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// One look at how long the way takes. In milliseconds; -1 when nobody answered and -2 when it was not asked. A line of the day also has how many were asked and how many got lost.
    sealed class Pulse_ { public DateTime At; public double Gate = -2, Out = -2, Dns = -2; public int Asked = 1, LostGate, LostOut; public double Down, Up; /* bits a second that were passing by at that moment */ }
    /// A stretch of the day without an answer. Router: not even the router answered.
    sealed class Break_ { public DateTime From, To; public bool Router; }
    /// Somebody this computer talks to, by a program. Name comes from what Windows itself already looked up; nothing is asked outside to know it.
    sealed class Mouth_ { public IPAddress Ip; public int Port; public string Name; public DateTime Since; public bool Home; }
    sealed class Talker { public string Name, Path; public readonly List<Mouth_> To = new List<Mouth_>(); }
    /// A port that this computer answers by. Wide: from the whole network, and not only from this computer.
    sealed class Ear_ { public int Port; public string Kind, Name, Path; public bool Wide; }
    sealed class Resolver_ { public string Ip; public double Ms = -2; public DateTime At; }
    /// One Wi-Fi around, without its name.
    sealed class Radio_ { public int Channel, Mhz, Rssi; public bool Mine; }
    sealed class Card_ { public string Name, About; public bool Air; public long Down, Up; public double In, Out; public bool Main; }
    /// How this computer is connected now, as Windows tells it.
    sealed class Bond
    {
        public string Id, Net, Card, Kind, Band, Safe; public bool Air; public double Rx, Tx; /* Mb/s */ public int Rssi, Channel, Bits, Mtu; public string V4, Gate, Mac; public List<string> V6 = new List<string>(), Dns = new List<string>(); public DateTime Since, Lease; public int Online = -1, Category = -1, Shield = -1; /* the firewall: 1 on, 0 off */ public long Bad; /* packets thrown away or broken since the card came up */
    }

    /// The questions that leave this computer. Replaced by the tests, which never touch a real network.
    interface IProbe { double Ping(IPAddress to, int ttl, int ms, out IPAddress who); double Dns(IPAddress server, int ms); }
    sealed class Probe_ : IProbe
    {
        /// The clock is ours: Windows rounds to whole milliseconds, and tells nothing at all of the ones that end on the way.
        public double Ping(IPAddress to, int ttl, int ms, out IPAddress who)
        {
            who = null; try { using (Ping p = new Ping()) { Stopwatch w = Stopwatch.StartNew(); PingReply r = p.Send(to, ms, new byte[32], new PingOptions(ttl, true)); double took = w.Elapsed.TotalMilliseconds; if (r.Status != IPStatus.Success && r.Status != IPStatus.TtlExpired && r.Status != IPStatus.TimeExceeded) return -1; who = r.Address; return took; } } catch (PingException) { return -1; } catch (InvalidOperationException) { return -1; }
        }
        /// The same name Windows asks for to know whether there is internet, asked to the server that this computer already uses.
        public double Dns(IPAddress server, int ms)
        {
            using (Socket s = new Socket(server.AddressFamily, SocketType.Dgram, ProtocolType.Udp)) try { s.ReceiveTimeout = ms; byte[] q = Lan.Question(1, true, "www.msftconnecttest.com"), b = new byte[2048]; Random r = new Random(); q[0] = (byte)r.Next(256); q[1] = (byte)r.Next(256); s.Connect(new IPEndPoint(server, Nerve.DnsPort)); Stopwatch w = Stopwatch.StartNew(); s.Send(q); while (w.ElapsedMilliseconds < ms) { int n = s.Receive(b); if (n >= 12 && b[0] == q[0] && b[1] == q[1] && (b[2] & 0x80) != 0) return w.Elapsed.TotalMilliseconds; } return -1; } catch (SocketException) { return -1; } catch (ObjectDisposedException) { return -1; }
        }
    }

    /// The network of this computer, measured while its page is open: how long the way takes, who is using it, by which ports it answers. It stops with a game open. With the page closed, one short look every two minutes keeps the story of the day.
    sealed class Nerve : IDisposable
    {
        internal const int Kept = 300; internal static int DnsPort = 53; internal const string File_ = "pulso.txt"; internal static readonly IPAddress Nowhere = new IPAddress(new byte[] { 192, 0, 2, 1 }); // an address kept for examples, that belongs to nobody: what is sent to it ends on the way, on purpose
        readonly object turn = new object(); readonly IProbe probe; readonly Func<bool> game; readonly Func<List<string>> house; volatile bool over; Thread quick, slow; internal volatile bool Around; // Around: the person asked to see the other Wi-Fis
        internal readonly List<Pulse_> Pulses = new List<Pulse_>(); internal readonly List<double[]> Flow = new List<double[]>(); /* bits a second, down and up */ internal List<Pulse_> Day = new List<Pulse_>(), Weeks = new List<Pulse_>(); /* the last 24 hours, and the last 7 days */ internal Usual Usual = new Usual(); internal Burden Full; internal Bond Bond; internal List<Talker> Talkers; internal List<Ear_> Ears; internal List<Resolver_> Resolvers = new List<Resolver_>(); internal List<Radio_> Radios; internal List<Card_> Cards = new List<Card_>(); internal readonly Dictionary<string, KeyValuePair<double, DateTime>> Near = new Dictionary<string, KeyValuePair<double, DateTime>>();
        internal DateTime BondAt, TalkAt, RadioAt, FlowAt; internal bool Paused, Read, RadioShut; internal string Target; internal bool Named; /* Target: who is being measured on the other side; Named: it is the DNS in use, and not the first machine of the provider */
        internal Nerve(IProbe probe, Func<bool> game, Func<List<string>> house) { this.probe = probe; this.game = game; this.house = house; }
        internal void Start() { quick = Go(Quick_); slow = Go(Slow_); } static Thread Go(ThreadStart what) { Thread t = new Thread(what, 262144); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); return t; }
        public void Dispose() { over = true; }
        /// The page reads everything at once, under the same key.
        internal void With(Action<Nerve> read) { lock (turn) read(this); }

        void Quick_()
        {
            IPAddress gate = null, to = null; int ttl = 64, tick = 0, odd = 0; string was = null; long[] had = null; Stopwatch clock = Stopwatch.StartNew(); double last = 0; while (!over)
            {
                double begin = clock.Elapsed.TotalSeconds; bool shut = game(); lock (turn) Paused = shut; if (shut) { had = null; Rest(2000); continue; } try
                {
                    Bond b; lock (turn) b = Bond; if (b == null || b.Gate == null) { gate = null; had = null; Rest(700); continue; }
                    if (was != b.Id + b.Gate) { was = b.Id + b.Gate; gate = IPAddress.Parse(b.Gate); to = null; had = null; lock (turn) { Pulses.Clear(); Flow.Clear(); Near.Clear(); Target = null; Full = null; } IPAddress x; probe.Ping(gate, 64, 800, out x); /* the first one wakes the card and measures nothing */ }
                    if (to == null && tick % 30 == 0) { string named; if (Aim(probe, b, out to, out ttl, out named)) lock (turn) { Target = named; Named = ttl == 64; } }
                    IPAddress who; Pulse_ t = new Pulse_ { At = DateTime.Now }; t.Gate = probe.Ping(gate, 64, 900, out who); if (to != null) t.Out = probe.Ping(to, ttl, 900, out who); lock (turn) { Pulses.Add(t); if (Pulses.Count > Kept) Pulses.RemoveAt(0); }
                    long[] now = Bytes(b.Id); double at = clock.Elapsed.TotalSeconds; if (now != null) { if (had != null && at > last) lock (turn) { Flow.Add(new double[] { Math.Max(0, now[0] - had[0]) * 8 / (at - last), Math.Max(0, now[1] - had[1]) * 8 / (at - last) }); if (Flow.Count > Kept) Flow.RemoveAt(0); FlowAt = DateTime.Now; t.Down = Flow[Flow.Count - 1][0]; t.Up = Flow[Flow.Count - 1][1]; if (tick % 5 == 0) Full = Doctor_.Full(Pulses) ?? Full; } had = now; last = at; }
                    if (tick % 2 == 1) { List<string> l = house(); if (l.Count > 0) { string ip = l[odd++ % l.Count]; IPAddress i; if (IPAddress.TryParse(ip, out i) && Yard.Home(i)) { double ms = probe.Ping(i, 64, 400, out who); lock (turn) Near[ip] = new KeyValuePair<double, DateTime>(ms, DateTime.Now); } } }
                }
                catch (Exception e) { if (e is OutOfMemoryException) throw; } /* a card that leaves in the middle must not take the program down */ tick++; Rest(Math.Max(60, 1000 - (int)((clock.Elapsed.TotalSeconds - begin) * 1000)));
            }
        }
        void Slow_()
        {
            int tick = 0; Dictionary<string, string> names = new Dictionary<string, string>(); Dictionary<int, string[]> known = new Dictionary<int, string[]>(); Dictionary<string, long[]> before = new Dictionary<string, long[]>(); Stopwatch clock = Stopwatch.StartNew(); double last = 0; while (!over)
            {
                if (game()) { Rest(2000); continue; }
                Try(delegate { if (tick % 5 != 0) return; Bond b = Bond_(Around); lock (turn) { Bond = b; BondAt = DateTime.Now; Read = true; } });
                Try(delegate { double at = clock.Elapsed.TotalSeconds; List<Card_> l = Cards_(before, at - last); last = at; lock (turn) Cards = l; });
                Try(delegate { if (tick % 10 == 0) names = Names(); List<Talker> l; List<Ear_> e; Tables(known, names, out l, out e); lock (turn) { Talkers = l; Ears = e; TalkAt = DateTime.Now; } }); Try(delegate { if (tick % 20 != 0) return; DateTime moment = DateTime.Now; List<Pulse_> weeks = Story(moment, 24 * 7), day = weeks.FindAll(delegate(Pulse_ x) { return x.At > moment.AddHours(-24); }); Usual common = Doctor_.Normal(weeks, moment); lock (turn) { Day = day; Weeks = weeks; Usual = common; } });
                Try(delegate { Bond b; lock (turn) b = Bond; if (tick % 10 != 0 || b == null) return; List<Resolver_> l = new List<Resolver_>(); foreach (string s in b.Dns) { IPAddress i; if (l.Count == 4 || !IPAddress.TryParse(s, out i)) continue; l.Add(new Resolver_ { Ip = s, Ms = probe.Dns(i, 1500), At = DateTime.Now }); } lock (turn) Resolvers = l; });
                Try(delegate { Bond b; lock (turn) b = Bond; if (tick % 20 != 0 || !Around || b == null || !b.Air) return; bool shut; List<Radio_> l = Air_(b.Id, out shut); if (l != null) { Radio_ own = l.Find(delegate(Radio_ r) { return r.Mine; }); if (own != null) b.Band = Band(own.Channel, own.Mhz, b.Rx); } lock (turn) { Radios = l; RadioShut = shut; RadioAt = DateTime.Now; } }); tick++; Rest(3000);
            }
        }
        /// Asked now: the answer comes in the next turn.
        internal void LookAround() { Around = true; ThreadPool.QueueUserWorkItem(delegate { Try(delegate { Bond b; lock (turn) b = Bond; if (b == null || !b.Air) return; bool shut; List<Radio_> l = Air_(b.Id, out shut); Bond more = shut ? null : Bond_(true); lock (turn) { Radios = l; RadioShut = shut; RadioAt = DateTime.Now; if (more != null) Bond = more; } }); }); }
        void Rest(int ms) { for (int i = 0; i < ms && !over; i += 100) Thread.Sleep(Math.Min(100, ms - i)); }
        static void Try(Action a) { try { a(); } catch (Exception e) { if (e is OutOfMemoryException) throw; } }

        // ---- the sums, the same for the page and for the tests
        internal static double Middle(IEnumerable<double> all) { List<double> l = new List<double>(); foreach (double d in all) if (d >= 0) l.Add(d); if (l.Count == 0) return -1; l.Sort(); int n = l.Count / 2; return l.Count % 2 == 1 ? l[n] : (l[n - 1] + l[n]) / 2; }
        /// How much one answer differs from the one before it, on average: what makes a call choppy even when the way is short. -1 with less than two in a row.
        internal static double Shake(IList<double> l) { double sum = 0; int n = 0; for (int i = 1; i < l.Count; i++) if (l[i] >= 0 && l[i - 1] >= 0) { sum += Math.Abs(l[i] - l[i - 1]); n++; } return n == 0 ? -1 : sum / n; }
        /// From 0 to 1; -1 when nothing was asked.
        internal static double Lost(List<Pulse_> l, bool router) { int asked = 0, lost = 0; foreach (Pulse_ b in l) { double v = router ? b.Gate : b.Out; if (v < -1.5) continue; asked += b.Asked; lost += b.Asked == 1 ? v < 0 ? 1 : 0 : router ? b.LostGate : b.LostOut; } return asked == 0 ? -1 : lost / (double)asked; }
        /// The stretches without an answer. Without a look for more than ten minutes, the computer was off or playing, and nothing is said of that time.
        internal static List<Break_> Breaks(List<Pulse_> l)
        {
            List<Break_> r = new List<Break_>(); Break_ now = null; DateTime before = DateTime.MinValue; foreach (Pulse_ b in l) { if (now != null && (b.At - before).TotalMinutes > 10) { now.To = before; now = null; } bool gone = b.Out == -1 || b.Out < -1.5 && b.Gate == -1 && b.Dns < 0; /* a router that never answers this is not a fall */ if (gone && now == null) { now = new Break_ { From = b.At, Router = true }; r.Add(now); } if (gone) { now.To = b.At; if (b.Gate >= 0) now.Router = false; } else if (now != null) { now.To = b.At; now = null; } before = b.At; } return r;
        }
        /// Two of the frequencies of a Wi-Fi share numbers, so without the frequency itself some of them stay open.
        internal static string Band(int channel, int mhz, double mbps) { if (mhz > 0) return mhz < 3000 ? "2,4 GHz" : mhz < 5925 ? "5 GHz" : "6 GHz"; if (channel <= 0) return null; if (channel <= 14) return channel % 4 == 1 && mbps > 700 ? "6 GHz" : "2,4 GHz"; return channel % 4 == 0 && channel <= 144 ? "5 GHz" : channel == 149 || channel == 153 || channel == 157 || channel == 161 || channel == 165 ? null : "6 GHz"; }
        internal static int Channel(int mhz) { return mhz == 2484 ? 14 : mhz < 3000 ? (mhz - 2407) / 5 : mhz == 5935 ? 2 : mhz >= 5945 ? (mhz - 5950) / 5 : (mhz - 5000) / 5; }

        // ---- who is measured on the other side
        /// The DNS in use, when it is outside and answers; if not, the first machine of the provider. For that one the packet goes to an address of nobody and ends there: no company is asked anything.
        internal static bool Aim(IProbe p, Bond b, out IPAddress to, out int ttl, out string named)
        {
            IPAddress who; foreach (string s in b.Dns) { IPAddress i; if (!IPAddress.TryParse(s, out i) || !Web.Public(i)) continue; if (p.Ping(i, 64, 900, out who) >= 0) { to = i; ttl = 64; named = s; return true; } }
            for (int n = 2; n <= 5; n++) if (p.Ping(Nowhere, n, 900, out who) >= 0 && who != null && !Yard.Home(who)) { to = Nowhere; ttl = n; named = who.ToString(); return true; } to = null; ttl = 0; named = null; return false;
        }

        // ---- the story of the day, kept in this computer
        static string At { get { return Lan.Folder == null ? null : Path.Combine(Lan.Folder, File_); } }
        internal static string Write(Pulse_ b) { Func<double, string> n = delegate(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }; return b.At.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture) + ";" + n(b.Gate) + ";" + n(b.Out) + ";" + n(b.Dns) + ";" + b.Asked + ";" + b.LostGate + ";" + b.LostOut; }
        internal static Pulse_ Parse(string s) { string[] p = (s ?? "").Split(';'); DateTime t; double g, o, d; int a, x, y; if (p.Length != 7 || !DateTime.TryParseExact(p[0], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out o) || !double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out d) || !int.TryParse(p[4], out a) || !int.TryParse(p[5], out x) || !int.TryParse(p[6], out y) || a < 1) return null; return new Pulse_ { At = t, Gate = g, Out = o, Dns = d, Asked = a, LostGate = x, LostOut = y }; }
        internal static List<Pulse_> Story(DateTime now, int hours = 24) { List<Pulse_> l = new List<Pulse_>(); string f = At; if (f == null || !File.Exists(f)) return l; try { foreach (string s in File.ReadAllLines(f)) { Pulse_ b = Parse(s); if (b != null && b.At > now.AddHours(-hours) && b.At <= now.AddMinutes(1)) l.Add(b); } } catch (IOException) { } catch (UnauthorizedAccessException) { } return l; }
        static void Keep(Pulse_ b) { string f = At; if (f == null) return; try { File.AppendAllText(f, Write(b) + "\n"); if (new FileInfo(f).Length < 393216) return; /* a week is some 5000 lines, of 40 letters */ string[] all = File.ReadAllLines(f); if (all.Length > 5600) { string[] left = new string[5100]; Array.Copy(all, all.Length - left.Length, left, 0, left.Length); Store.Write(f, string.Join("\n", left) + "\n"); } } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        internal static void Forget() { string f = At; if (f != null) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        static int beating;
        /// By itself, from the program near the clock: only the network the person already asked to look at, never a public one and never with a game open. Six small questions, and nothing until the next time.
        internal static bool Round(Func<bool> game, IProbe probe = null, Bond given = null)
        {
            Lan w = Lan.Now; if (w.Blind || w.Gate == null || game() || Interlocked.CompareExchange(ref beating, 1, 0) != 0) return false; try
            {
                Bond b = given; if (b == null) { Subnet net = Subnet.Now(); if (net == null || net.Category == 0) return false; byte[] m = new Air(net.Mine).Mac(net.Gate); if ((m == null ? net.Gate.ToString() : Lan.Mac_(m)) != w.Gate) return false; b = new Bond { Gate = net.Gate.ToString(), Dns = Servers(net.Id) }; }
                IProbe p = probe ?? new Probe_(); IPAddress gate = IPAddress.Parse(b.Gate), to, who; int ttl; string named; p.Ping(gate, 64, 800, out who); bool aimed = Aim(p, b, out to, out ttl, out named); List<double> a = new List<double>(), o = new List<double>(); for (int i = 0; i < 3 && !game(); i++) { a.Add(p.Ping(gate, 64, 900, out who)); if (aimed) o.Add(p.Ping(to, ttl, 900, out who)); } if (a.Count < 3) return false;
                Pulse_ t = new Pulse_ { At = DateTime.Now, Asked = 3, Gate = Middle(a), LostGate = a.FindAll(delegate(double x) { return x < 0; }).Count }; if (aimed) { t.Out = Middle(o); t.LostOut = o.FindAll(delegate(double x) { return x < 0; }).Count; } else { Pulse_ had = Story(DateTime.Now).FindLast(delegate(Pulse_ x) { return x.Out > -1.5; }); if (had != null) { t.Out = -1; t.LostOut = 3; } } /* it answered before and does not now: that is the news */ IPAddress d = b.Dns.Count == 0 ? null : IPAddress.Parse(b.Dns[0]); if (d != null) t.Dns = p.Dns(d, 1500); if (t.Out == -1 && t.Dns >= 0 && d != null && Web.Public(d)) { t.Out = -2; t.LostOut = 0; } /* the way is open, it is only that machine that does not answer this */ Keep(t); return true;
            }
            finally { beating = 0; }
        }
        static List<string> Servers(string id) { List<string> l = new List<string>(); foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) if (n.Id == id) foreach (IPAddress i in n.GetIPProperties().DnsAddresses) if (!i.IsIPv6SiteLocal) l.Add(i.ToString()); return l; }

        // ---- what Windows tells of the connection
        [DllImport("iphlpapi")] static extern int GetIfEntry2(IntPtr row); [DllImport("wlanapi")] static extern int WlanOpenHandle(uint version, IntPtr no, out uint got, out IntPtr h); [DllImport("wlanapi")] static extern int WlanCloseHandle(IntPtr h, IntPtr no); [DllImport("wlanapi")] static extern void WlanFreeMemory(IntPtr p); [DllImport("wlanapi")] static extern int WlanQueryInterface(IntPtr h, ref Guid card, int what, IntPtr no, out int size, out IntPtr data, IntPtr kind); [DllImport("wlanapi")] static extern int WlanGetNetworkBssList(IntPtr h, ref Guid card, IntPtr ssid, int kind, bool safe, IntPtr no, out IntPtr list);
        static long[] Bytes(string id) { foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) if (n.Id == id) { IPInterfaceStatistics s = n.GetIPStatistics(); return new long[] { s.BytesReceived, s.BytesSent }; } return null; }
        static List<Card_> Cards_(Dictionary<string, long[]> before, double span)
        {
            Subnet net = Subnet.Now(); List<Card_> l = new List<Card_>(); foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue; IPInterfaceStatistics s = n.GetIPStatistics(); if (s.BytesReceived + s.BytesSent == 0) continue; Card_ c = new Card_ { Name = n.Name, About = n.Description, Air = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211, Down = s.BytesReceived, Up = s.BytesSent, Main = net != null && net.Id == n.Id }; long[] had; if (before.TryGetValue(n.Id, out had) && span > .5) { c.In = Math.Max(0, c.Down - had[0]) * 8 / span; c.Out = Math.Max(0, c.Up - had[1]) * 8 / span; } before[n.Id] = new long[] { c.Down, c.Up }; l.Add(c); } l.Sort(delegate(Card_ a, Card_ b) { int x = b.Main.CompareTo(a.Main); return x != 0 ? x : (b.Down + b.Up).CompareTo(a.Down + a.Up); }); return l;
        }
        /// all: the person let the name of the Wi-Fi be asked, which Windows may count as knowing where the computer is.
        internal static Bond Bond_(bool all)
        {
            Subnet net = Subnet.Now(); if (net == null) return null; Bond b = new Bond { Id = net.Id, V4 = net.Mine.ToString(), Gate = net.Gate.ToString(), Bits = net.Bits, Online = net.Online, Category = net.Category }; foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.Id != net.Id) continue; b.Air = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; b.Card = n.Description; b.Rx = b.Tx = n.Speed / 1e6; byte[] mac = n.GetPhysicalAddress().GetAddressBytes(); if (mac.Length == 6) b.Mac = Lan.Mac_(mac); IPInterfaceProperties p = n.GetIPProperties(); foreach (IPAddress i in p.DnsAddresses) if (!i.IsIPv6SiteLocal && !b.Dns.Contains(i.ToString())) b.Dns.Add(i.ToString()); foreach (UnicastIPAddressInformation u in p.UnicastAddresses) { if (u.Address.AddressFamily == AddressFamily.InterNetworkV6 && !u.Address.IsIPv6LinkLocal) b.V6.Add(u.Address.ToString()); if (u.Address.Equals(net.Mine) && u.PrefixOrigin == PrefixOrigin.Dhcp) b.Lease = DateTime.Now.AddSeconds(Math.Min(u.DhcpLeaseLifetime, 315360000)); } IPv4InterfaceProperties v = p.GetIPv4Properties(); if (v != null) { b.Mtu = v.Mtu; Row(b, v.Index); }
            }
            Known(b); if (b.Air) Wlan(b, all); b.Shield = Wall(b.Category); return b;
        }
        /// The two speeds of the connection, that Windows keeps apart, and what was thrown away.
        static void Row(Bond b, int index) { IntPtr r = Marshal.AllocHGlobal(1352); try { for (int i = 0; i < 1352; i += 8) Marshal.WriteInt64(r, i, 0); Marshal.WriteInt32(r, 8, index); if (GetIfEntry2(r) != 0) return; long up = Marshal.ReadInt64(r, 1192), down = Marshal.ReadInt64(r, 1200); if (up > 0 && down > 0) { b.Tx = up / 1e6; b.Rx = down / 1e6; } b.Bad = Marshal.ReadInt64(r, 1232) + Marshal.ReadInt64(r, 1240) + Marshal.ReadInt64(r, 1304) + Marshal.ReadInt64(r, 1312); } catch (EntryPointNotFoundException) { } finally { Marshal.FreeHGlobal(r); } }
        static object Ask(object o, string what, BindingFlags how, params object[] with) { return o.GetType().InvokeMember(what, how, null, o, with); }
        /// The name Windows gave to this network and since when it is connected to it.
        static void Known(Bond b)
        {
            object list = null; try { list = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))); foreach (object c in (System.Collections.IEnumerable)Ask(list, "GetNetworkConnections", BindingFlags.InvokeMethod)) { if (new Guid(Ask(c, "GetAdapterId", BindingFlags.InvokeMethod).ToString()) != new Guid(b.Id)) continue; object net = Ask(c, "GetNetwork", BindingFlags.InvokeMethod); b.Net = Yard.Clean(Ask(net, "GetName", BindingFlags.InvokeMethod) as string); object[] t = { 0u, 0u, 0u, 0u }; ParameterModifier m = new ParameterModifier(4); for (int i = 0; i < 4; i++) m[i] = true; net.GetType().InvokeMember("GetTimeCreatedAndConnected", BindingFlags.InvokeMethod, null, net, t, new ParameterModifier[] { m }, null, null); long at = (long)Convert.ToUInt32(t[3]) << 32 | Convert.ToUInt32(t[2]); if (at > 0) b.Since = DateTime.FromFileTimeUtc(at).ToLocalTime(); return; } } catch (COMException) { } catch (TargetInvocationException) { } catch (MissingMemberException) { } catch (InvalidCastException) { } catch (FormatException) { } catch (ArgumentException) { } catch (OverflowException) { } finally { if (list != null && Marshal.IsComObject(list)) Marshal.ReleaseComObject(list); }
        }
        /// The firewall of Windows for this kind of network.
        static int Wall(int category) { object o = null; try { Type t = Type.GetTypeFromProgID("HNetCfg.FwPolicy2"); if (t == null) return -1; o = Activator.CreateInstance(t); return Convert.ToBoolean(Ask(o, "FirewallEnabled", BindingFlags.GetProperty, category == 0 ? 4 : category == 2 ? 1 : 2)) ? 1 : 0; } catch (COMException) { } catch (TargetInvocationException) { } catch (MissingMemberException) { } catch (InvalidCastException) { } catch (UnauthorizedAccessException) { } finally { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } return -1; }
        static void Wlan(Bond b, bool all)
        {
            uint got; IntPtr h, p; int size; if (WlanOpenHandle(2, IntPtr.Zero, out got, out h) != 0) return; try
            {
                Guid g = new Guid(b.Id); if (WlanQueryInterface(h, ref g, 0x10000102, IntPtr.Zero, out size, out p, IntPtr.Zero) == 0) { b.Rssi = Marshal.ReadInt32(p); WlanFreeMemory(p); } if (WlanQueryInterface(h, ref g, 8, IntPtr.Zero, out size, out p, IntPtr.Zero) == 0) { b.Channel = Marshal.ReadInt32(p); WlanFreeMemory(p); } b.Band = Band(b.Channel, 0, b.Rx);
                if (!all && Guarded || WlanQueryInterface(h, ref g, 7, IntPtr.Zero, out size, out p, IntPtr.Zero) != 0) return; try { if (size < 604) return; b.Kind = Kind(Marshal.ReadInt32(p, 568)); b.Safe = Safe(Marshal.ReadInt32(p, 588) != 0, Marshal.ReadInt32(p, 596)); } finally { WlanFreeMemory(p); }
            }
            catch (EntryPointNotFoundException) { } finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
        /// From this Windows on, the names of the Wi-Fis around count as knowing where the computer is, and it asks the person. So it is only asked for after they touch the button.
        internal static bool Guarded { get { try { return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0")) >= 26100; } catch (Exception) { return true; } } }
        internal static string Kind(int phy) { return phy == 4 ? "Wi-Fi 1" : phy == 5 ? "Wi-Fi 1" : phy == 6 ? "Wi-Fi 3" : phy == 7 ? "Wi-Fi 4" : phy == 8 ? "Wi-Fi 5" : phy == 10 ? "Wi-Fi 6" : phy == 11 ? "Wi-Fi 7" : null; }
        internal static string Safe(bool on, int how) { return !on || how == 1 ? Lang.T("Sem senha") : how == 2 ? "WEP" : how == 3 || how == 4 ? "WPA" : how == 6 || how == 7 ? "WPA2" : how == 8 || how == 9 || how == 11 ? "WPA3" : how == 10 ? "OWE" : null; }
        /// What the card already heard of the other Wi-Fis: no new search is started. shut: Windows did not allow it.
        static List<Radio_> Air_(string id, out bool shut)
        {
            shut = false; uint got; IntPtr h, p; if (WlanOpenHandle(2, IntPtr.Zero, out got, out h) != 0) return null; try { Guid g = new Guid(id); int size; string own = null; IntPtr c; if (WlanQueryInterface(h, ref g, 7, IntPtr.Zero, out size, out c, IntPtr.Zero) == 0) { if (size >= 566) own = Hex(c, 560); WlanFreeMemory(c); } int bad = WlanGetNetworkBssList(h, ref g, IntPtr.Zero, 3, false, IntPtr.Zero, out p); if (bad != 0) { shut = bad == 5; return null; } try { byte[] b = new byte[Math.Max(8, Math.Min(4 << 20, Marshal.ReadInt32(p)))]; Marshal.Copy(p, b, 0, b.Length); return Radios_(b, own); } finally { WlanFreeMemory(p); } } catch (EntryPointNotFoundException) { return null; } finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
        static string Hex(IntPtr p, int at) { byte[] b = new byte[6]; Marshal.Copy(new IntPtr(p.ToInt64() + at), b, 0, 6); return BitConverter.ToString(b); }
        internal static List<Radio_> Radios_(byte[] b, string own) { List<Radio_> l = new List<Radio_>(); int n = b.Length < 8 ? 0 : BitConverter.ToInt32(b, 4); for (int i = 0; i < n && 8 + (i + 1) * 360 <= b.Length; i++) { int at = 8 + i * 360, mhz = BitConverter.ToInt32(b, at + 92) / 1000; if (mhz < 2400 || mhz > 7200) continue; l.Add(new Radio_ { Mhz = mhz, Channel = Channel(mhz), Rssi = BitConverter.ToInt32(b, at + 56), Mine = own != null && BitConverter.ToString(b, at + 40, 6) == own }); } return l; }

        // ---- who is using it
        [DllImport("iphlpapi")] static extern int GetExtendedTcpTable(IntPtr t, ref int size, bool order, int family, int kind, int no); [DllImport("iphlpapi")] static extern int GetExtendedUdpTable(IntPtr t, ref int size, bool order, int family, int kind, int no);
        static byte[] Table(bool tcp, bool six) { for (int i = 0, size = 65536; i < 4; i++) { IntPtr p = Marshal.AllocHGlobal(size); try { int bad = tcp ? GetExtendedTcpTable(p, ref size, false, six ? 23 : 2, 8, 0) : GetExtendedUdpTable(p, ref size, false, six ? 23 : 2, 1, 0); if (bad == 122) { size += 8192; continue; } if (bad != 0) return new byte[4]; byte[] b = new byte[size]; Marshal.Copy(p, b, 0, size); return b; } finally { Marshal.FreeHGlobal(p); } } return new byte[4]; }
        /// A line of a table of Windows, whichever of the four it came from.
        internal sealed class Line_ { public IPAddress Mine, To; public int Port, Far, Pid, State; public DateTime Since; public bool Tcp; }
        internal static List<Line_> Lines(byte[] b, bool tcp, bool six)
        {
            List<Line_> l = new List<Line_>(); if (b.Length < 4) return l; int n = BitConverter.ToInt32(b, 0), each = tcp ? six ? 192 : 160 : six ? 28 : 12, from = tcp ? 8 : 4; Func<int, int> port = delegate(int at) { return b[at] << 8 | b[at + 1]; }; Func<int, IPAddress> ip = delegate(int at) { byte[] x = new byte[six ? 16 : 4]; Array.Copy(b, at, x, 0, x.Length); return new IPAddress(x); }; for (int i = 0; i < n && from + (i + 1) * each <= b.Length; i++)
            {
                int at = from + i * each; Line_ r = new Line_ { Tcp = tcp }; long since = 0; if (tcp && six) { r.Mine = ip(at); r.Port = port(at + 20); r.To = ip(at + 24); r.Far = port(at + 44); r.State = BitConverter.ToInt32(b, at + 48); r.Pid = BitConverter.ToInt32(b, at + 52); since = BitConverter.ToInt64(b, at + 56); } else if (tcp) { r.State = BitConverter.ToInt32(b, at); r.Mine = ip(at + 4); r.Port = port(at + 8); r.To = ip(at + 12); r.Far = port(at + 16); r.Pid = BitConverter.ToInt32(b, at + 20); since = BitConverter.ToInt64(b, at + 24); } else { r.Mine = ip(at); r.Port = port(at + (six ? 20 : 4)); r.Pid = BitConverter.ToInt32(b, at + (six ? 24 : 8)); } if (since > 0) try { r.Since = DateTime.FromFileTimeUtc(since).ToLocalTime(); } catch (ArgumentOutOfRangeException) { } if (r.To != null && r.To.IsIPv4MappedToIPv6) r.To = r.To.MapToIPv4(); l.Add(r);
            }
            return l;
        }
        static void Tables(Dictionary<int, string[]> known, Dictionary<string, string> names, out List<Talker> talk, out List<Ear_> ears) { List<Line_> l = new List<Line_>(); foreach (bool tcp in new bool[] { true, false }) foreach (bool six in new bool[] { false, true }) l.AddRange(Lines(Table(tcp, six), tcp, six)); HashSet<int> seen = new HashSet<int>(); foreach (Line_ x in l) seen.Add(x.Pid); foreach (int gone in new List<int>(known.Keys)) if (!seen.Contains(gone)) known.Remove(gone); Sort(l, delegate(int pid) { string[] w; if (!known.TryGetValue(pid, out w)) known[pid] = w = Who(pid); return w; }, names, out talk, out ears); }
        /// The lines put together by program: with whom each one speaks and the ports each one answers by.
        internal static void Sort(List<Line_> l, Func<int, string[]> who, Dictionary<string, string> names, out List<Talker> talk, out List<Ear_> ears)
        {
            Dictionary<string, Talker> by = new Dictionary<string, Talker>(); Dictionary<string, Ear_> open = new Dictionary<string, Ear_>(); foreach (Line_ x in l)
            {
                bool own = IPAddress.IsLoopback(x.Mine); if (x.Tcp && x.State == 2 || !x.Tcp) { if (!x.Tcp && x.Port >= 49152) continue; /* the ones that Windows lends for an answer */ string[] w = who(x.Pid); string k = (x.Tcp ? "TCP" : "UDP") + x.Port + w[0]; Ear_ e; if (!open.TryGetValue(k, out e)) open[k] = e = new Ear_ { Port = x.Port, Kind = x.Tcp ? "TCP" : "UDP", Name = w[0], Path = w[1] }; if (!own) e.Wide = true; continue; }
                if (x.State != 5 || x.To == null || IPAddress.IsLoopback(x.To)) continue; string[] p = who(x.Pid); Talker t; if (!by.TryGetValue(p[0], out t)) by[p[0]] = t = new Talker { Name = p[0], Path = p[1] }; string name; names.TryGetValue(x.To.ToString(), out name); t.To.Add(new Mouth_ { Ip = x.To, Port = x.Far, Name = name, Since = x.Since, Home = !Web.Public(x.To) });
            }
            talk = new List<Talker>(by.Values); foreach (Talker t in talk) t.To.Sort(delegate(Mouth_ a, Mouth_ b) { return b.Since.CompareTo(a.Since); }); talk.Sort(delegate(Talker a, Talker b) { int c = b.To.Count.CompareTo(a.To.Count); return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); }); ears = new List<Ear_>(open.Values); ears.Sort(delegate(Ear_ a, Ear_ b) { int c = b.Wide.CompareTo(a.Wide); if (c == 0) c = a.Port.CompareTo(b.Port); return c != 0 ? c : string.CompareOrdinal(a.Kind, b.Kind); });
        }
        /// Name and file of a program. The services share one name: which of them it is, Windows only tells to an administrator.
        static string[] Who(int pid)
        {
            if (pid == 4 || pid == 0) return new string[] { "Windows", null }; string path = ThrottleStop.PathOf(pid); if (path == null) try { using (Process p = Process.GetProcessById(pid)) return new string[] { p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase) ? Lang.T("Serviços do Windows") : p.ProcessName, null }; } catch (ArgumentException) { return new string[] { Lang.T("Programa que já fechou"), null }; } catch (InvalidOperationException) { return new string[] { Lang.T("Programa que já fechou"), null }; }
            string file = Path.GetFileNameWithoutExtension(path); if (file.Equals("svchost", StringComparison.OrdinalIgnoreCase) || file.Equals("services", StringComparison.OrdinalIgnoreCase) || file.Equals("lsass", StringComparison.OrdinalIgnoreCase) || file.Equals("wininit", StringComparison.OrdinalIgnoreCase)) return new string[] { Lang.T("Serviços do Windows"), null }; string said = null; try { said = Yard.Clean(FileVersionInfo.GetVersionInfo(path).FileDescription); } catch (IOException) { } catch (UnauthorizedAccessException) { } return new string[] { said == null || said.Length < 3 || said.Length > 40 ? file : said, path };
        }
        /// The names this computer looked up a while ago, kept by Windows. Reading them asks nothing to anybody.
        static Dictionary<string, string> Names()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(); using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\StandardCimv2", "SELECT Entry, Data, Type FROM MSFT_DNSClientCache")) using (ManagementObjectCollection all = s.Get()) foreach (ManagementBaseObject o in all) using (o) { string name = o["Entry"] as string, ip = o["Data"] as string; IPAddress i; if (string.IsNullOrEmpty(name) || !IPAddress.TryParse(ip ?? "", out i)) continue; d[i.ToString()] = Yard.Clean(name.TrimEnd('.')); } return d;
        }
        /// "cdn7.exemplo.com.br" is told as exemplo.com.br: who it is, and not which of its machines.
        internal static string House(string host) { string[] p = (host ?? "").Split('.'); if (p.Length < 3) return host; string last = p[p.Length - 1], mid = p[p.Length - 2]; int n = last.Length == 2 && (mid.Length <= 3 || mid == "info") ? 3 : 2; return n >= p.Length ? host : string.Join(".", p, p.Length - n, n); }
        /// What a port is usually for. Only the ones that are the same everywhere.
        internal static string Port(int port) { switch (port) { case 53: return Lang.T("Nomes da internet"); case 80: case 8080: return Lang.T("Página"); case 443: return Lang.T("Página protegida"); case 135: return Lang.T("Pedidos entre computadores"); case 137: case 138: case 139: case 445: return Lang.T("Arquivos e impressoras"); case 500: case 4500: return "VPN"; case 554: return Lang.T("Vídeo de câmera"); case 1900: case 3702: case 5353: case 5355: case 5357: return Lang.T("Achar aparelhos na rede"); case 3389: return Lang.T("Tela do Windows à distância"); case 5900: return Lang.T("Tela à distância"); case 7680: return Lang.T("Atualizações entre computadores"); case 22: return Lang.T("Comandos à distância"); case 123: return Lang.T("Acertar o relógio"); case 27036: case 27031: return Lang.T("Steam em casa"); case 1883: case 8883: return Lang.T("Aparelhos inteligentes"); case 5222: case 5228: return Lang.T("Mensagens"); case 993: case 995: case 465: case 587: return Lang.T("E-mail"); default: return null; } }
    }
}
