using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace BoxBox
{
    /// Govee official local LAN API (no cloud account password required).
    /// Discovery: UDP multicast 239.255.255.250:4001 -> replies on UDP 4002. Control: UDP 4003.
    static class Govee
    {
        internal const int ScanPort = 4001, ReplyPort = 4002, ControlPort = 4003;
        internal const int MinK = 2000, MaxK = 9000;
        internal static readonly IPAddress Multicast = IPAddress.Parse("239.255.255.250");

        static int PortOf(Thing t)
        {
            int p;
            return t != null && int.TryParse(t.Door("govee"), out p) && p > 0 && p <= 65535 ? p : ControlPort;
        }

        static string CmdJson(string cmd, object data)
        {
            return Ai.Js().Serialize(Ai.Map("msg", Ai.Map("cmd", cmd, "data", data ?? new Dictionary<string, object>())));
        }

        /// Sends a Govee LAN scan packet and collects replying devices.
        internal static List<KeyValuePair<IPAddress, string>> Discover(IPAddress scanTarget, int scanPort, int listenPort, int ms)
        {
            List<KeyValuePair<IPAddress, string>> found = new List<KeyValuePair<IPAddress, string>>();
            if (scanTarget == null || (!Yard.Home(scanTarget) && !scanTarget.Equals(Multicast))) return found;
            byte[] payload = Encoding.UTF8.GetBytes(CmdJson("scan", Ai.Map("account_topic", "reserve")));

            using (UdpClient rx = new UdpClient(AddressFamily.InterNetwork))
            {
                try
                {
                    rx.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    rx.Client.Bind(new IPEndPoint(IPAddress.Any, listenPort));
                    rx.Send(payload, payload.Length, new IPEndPoint(scanTarget, scanPort));

                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < ms && found.Count < 64)
                    {
                        rx.Client.ReceiveTimeout = Math.Max(50, ms - (int)sw.ElapsedMilliseconds);
                        IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] raw = rx.Receive(ref from);
                        if (raw.Length > 8192 || !Yard.Home(from.Address)) continue;
                        try
                        {
                            object o = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(raw));
                            object data = Ai.Get(Ai.Get(o, "msg"), "data");
                            string sku = Ai.Get(data, "sku") as string ?? "Govee";
                            if (!found.Exists(delegate(KeyValuePair<IPAddress, string> x) { return x.Key.Equals(from.Address); }))
                                found.Add(new KeyValuePair<IPAddress, string>(from.Address, sku));
                        }
                        catch (ArgumentException) { }
                        catch (InvalidOperationException) { }
                    }
                }
                catch (SocketException) { }
            }
            return found;
        }

        static object Exchange(Thing t, string json, bool expectReply, int ms)
        {
            if (t == null || !Yard.Home(t.Ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            IPAddress ip;
            if (!IPAddress.TryParse(t.Ip, out ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            int port = PortOf(t);
            byte[] data = Encoding.UTF8.GetBytes(json);

            using (UdpClient u = new UdpClient(AddressFamily.InterNetwork))
            {
                try
                {
                    u.Client.ReceiveTimeout = ms;
                    u.Send(data, data.Length, new IPEndPoint(ip, port));
                    if (!expectReply) return null;
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] raw = u.Receive(ref from);
                    if (raw.Length > 16384) throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo."));
                    return Ai.Js().DeserializeObject(Encoding.UTF8.GetString(raw));
                }
                catch (SocketException) { throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); }
                catch (ArgumentException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); }
                catch (InvalidOperationException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); }
            }
        }

        static int IntOf(object o, int fallback)
        {
            try { return o == null ? fallback : Convert.ToInt32(o); }
            catch (InvalidCastException) { return fallback; }
            catch (FormatException) { return fallback; }
            catch (OverflowException) { return fallback; }
        }

        internal static List<Switch_> List(Thing t)
        {
            Lan.Settle(t);
            object o = Exchange(t, CmdJson("devStatus", null), true, 2500);
            object data = Ai.Get(Ai.Get(o, "msg"), "data");
            if (data == null) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?"));

            Switch_ sw = new Switch_
            {
                Id = "0",
                Name = t.Title,
                On = IntOf(Ai.Get(data, "onOff"), 0) != 0,
                Bright = Math.Max(0, Math.Min(100, IntOf(Ai.Get(data, "brightness"), -1)))
            };
            int ct = IntOf(Ai.Get(data, "colorTemInKelvin"), 0);
            object col = Ai.Get(data, "color");
            if (ct >= MinK && ct <= MaxK)
            {
                sw.ColorMode = 2;
                sw.Temp = ct;
            }
            else if (col != null)
            {
                int r = Math.Max(0, Math.Min(255, IntOf(Ai.Get(col, "r"), 0)));
                int g = Math.Max(0, Math.Min(255, IntOf(Ai.Get(col, "g"), 0)));
                int b = Math.Max(0, Math.Min(255, IntOf(Ai.Get(col, "b"), 0)));
                sw.ColorMode = 1;
                sw.Color = (r << 16) | (g << 8) | b;
            }
            return new List<Switch_> { sw };
        }

        internal static void Set(Thing t, bool on, int bright)
        {
            Lan.Settle(t);
            if (bright == 0) { on = false; bright = -1; }
            Exchange(t, CmdJson("turn", Ai.Map("value", on ? 1 : 0)), false, 1500);
            if (on && bright > 0)
            {
                int b = Math.Max(1, Math.Min(100, bright));
                Exchange(t, CmdJson("brightness", Ai.Map("value", b)), false, 1500);
            }
        }

        internal static void SetColor(Thing t, int r, int g, int b, int bright)
        {
            Lan.Settle(t);
            r = Math.Max(0, Math.Min(255, r));
            g = Math.Max(0, Math.Min(255, g));
            b = Math.Max(0, Math.Min(255, b));
            Exchange(t, CmdJson("turn", Ai.Map("value", 1)), false, 1500);
            Exchange(t, CmdJson("colorwc", Ai.Map("color", Ai.Map("r", r, "g", g, "b", b), "colorTemInKelvin", 0)), false, 1500);
            if (bright > 0) Exchange(t, CmdJson("brightness", Ai.Map("value", Math.Max(1, Math.Min(100, bright)))), false, 1500);
        }

        internal static void SetTemp(Thing t, int kelvin, int bright)
        {
            Lan.Settle(t);
            int k = Math.Max(MinK, Math.Min(MaxK, kelvin));
            Exchange(t, CmdJson("turn", Ai.Map("value", 1)), false, 1500);
            Exchange(t, CmdJson("colorwc", Ai.Map("color", Ai.Map("r", 0, "g", 0, "b", 0), "colorTemInKelvin", k)), false, 1500);
            if (bright > 0) Exchange(t, CmdJson("brightness", Ai.Map("value", Math.Max(1, Math.Min(100, bright)))), false, 1500);
        }
    }
}
