using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace BoxBox
{
    /// LIFX local LAN protocol v2 over UDP port 56700 (36-byte little-endian header).
    /// Official reference: https://lan.developer.lifx.com/docs/introduction
    static class Lifx
    {
        internal const int DefaultPort = 56700;
        const int HeaderSize = 36;
        const ushort Protocol = 1024;
        const ushort MsgGetService = 2, MsgStateService = 3;
        const ushort MsgSetPower = 21, MsgGet = 101, MsgSetColor = 102, MsgState = 107;
        const uint SourceId = 0x424F5842; // "BOXB"
        internal const int MinK = 1500, MaxK = 9000;

        static int PortOf(Thing t)
        {
            int p;
            return t != null && int.TryParse(t.Door("lifx"), out p) && p > 0 && p <= 65535 ? p : DefaultPort;
        }

        internal static byte[] BuildPacket(ushort msgType, byte[] payload, bool tagged, bool resRequired, byte seq, byte[] target8)
        {
            int payLen = payload == null ? 0 : payload.Length;
            int total = HeaderSize + payLen;
            byte[] b = new byte[total];

            // Frame (8 bytes)
            b[0] = (byte)(total & 0xFF);
            b[1] = (byte)((total >> 8) & 0xFF);
            ushort flags = (ushort)(Protocol | (1 << 12) | (tagged ? (1 << 13) : 0)); // addressable=1
            b[2] = (byte)(flags & 0xFF);
            b[3] = (byte)((flags >> 8) & 0xFF);
            Buffer.BlockCopy(BitConverter.GetBytes(SourceId), 0, b, 4, 4);

            // Frame Address (16 bytes)
            if (target8 != null && target8.Length == 8) Buffer.BlockCopy(target8, 0, b, 8, 8);
            b[22] = (byte)(resRequired ? 1 : 0);
            b[23] = seq;

            // Protocol Header (12 bytes)
            b[32] = (byte)(msgType & 0xFF);
            b[33] = (byte)((msgType >> 8) & 0xFF);

            if (payLen > 0) Buffer.BlockCopy(payload, 0, b, HeaderSize, payLen);
            return b;
        }

        internal static bool ParsePacket(byte[] b, int len, out ushort msgType, out byte[] payload)
        {
            msgType = 0;
            payload = null;
            if (b == null || len < HeaderSize || len > 4096) return false;
            int declared = b[0] | (b[1] << 8);
            if (declared < HeaderSize || declared > len) return false;
            msgType = (ushort)(b[32] | (b[33] << 8));
            int payLen = declared - HeaderSize;
            payload = new byte[payLen];
            if (payLen > 0) Buffer.BlockCopy(b, HeaderSize, payload, 0, payLen);
            return true;
        }

        static byte[] MakeHsbk(ushort hue, ushort sat, ushort bri, ushort kelvin, uint durationMs)
        {
            byte[] p = new byte[13];
            // reserved byte p[0] = 0
            p[1] = (byte)(hue & 0xFF); p[2] = (byte)(hue >> 8);
            p[3] = (byte)(sat & 0xFF); p[4] = (byte)(sat >> 8);
            p[5] = (byte)(bri & 0xFF); p[6] = (byte)(bri >> 8);
            p[7] = (byte)(kelvin & 0xFF); p[8] = (byte)(kelvin >> 8);
            Buffer.BlockCopy(BitConverter.GetBytes(durationMs), 0, p, 9, 4);
            return p;
        }

        /// Sends a GetService UDP broadcast/unicast and collects devices replying with StateService (UDP service = 1).
        internal static List<KeyValuePair<IPAddress, int>> Discover(IPAddress target, int port, int ms)
        {
            List<KeyValuePair<IPAddress, int>> found = new List<KeyValuePair<IPAddress, int>>();
            if (target == null || (!Yard.Home(target) && !target.Equals(IPAddress.Broadcast))) return found;
            byte[] req = BuildPacket(MsgGetService, null, true, true, 1, null);
            using (UdpClient u = new UdpClient(AddressFamily.InterNetwork))
            {
                try
                {
                    if (target.Equals(IPAddress.Broadcast)) u.EnableBroadcast = true;
                    u.Client.ReceiveTimeout = Math.Max(100, ms);
                    u.Send(req, req.Length, new IPEndPoint(target, port));
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < ms && found.Count < 64)
                    {
                        u.Client.ReceiveTimeout = Math.Max(50, ms - (int)sw.ElapsedMilliseconds);
                        IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] resp = u.Receive(ref from);
                        if (!Yard.Home(from.Address)) continue;
                        ushort mt; byte[] pay;
                        if (!ParsePacket(resp, resp.Length, out mt, out pay) || mt != MsgStateService || pay.Length < 5) continue;
                        if (pay[0] != 1) continue; // UDP service only
                        int p = BitConverter.ToInt32(pay, 1);
                        if (p > 0 && p <= 65535 && !found.Exists(delegate(KeyValuePair<IPAddress, int> x) { return x.Key.Equals(from.Address); }))
                            found.Add(new KeyValuePair<IPAddress, int>(from.Address, p));
                    }
                }
                catch (SocketException) { }
            }
            return found;
        }

        static byte[] Exchange(Thing t, ushort msgType, byte[] payload, ushort expectType, int ms)
        {
            if (t == null || !Yard.Home(t.Ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            IPAddress ip;
            if (!IPAddress.TryParse(t.Ip, out ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            int port = PortOf(t);
            byte[] pkt = BuildPacket(msgType, payload, false, expectType != 0, 1, null);
            using (UdpClient u = new UdpClient(AddressFamily.InterNetwork))
            {
                try
                {
                    u.Client.ReceiveTimeout = ms;
                    IPEndPoint ep = new IPEndPoint(ip, port);
                    u.Send(pkt, pkt.Length, ep);
                    if (expectType == 0) return null;
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] resp = u.Receive(ref from);
                    ushort mt; byte[] pay;
                    if (!ParsePacket(resp, resp.Length, out mt, out pay) || mt != expectType)
                        throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo."));
                    return pay;
                }
                catch (SocketException) { throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); }
            }
        }

        internal static List<Switch_> List(Thing t)
        {
            Lan.Settle(t);
            byte[] pay = Exchange(t, MsgGet, null, MsgState, 2500);
            if (pay == null || pay.Length < 12) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?"));

            ushort hue = BitConverter.ToUInt16(pay, 0);
            ushort sat = BitConverter.ToUInt16(pay, 2);
            ushort bri = BitConverter.ToUInt16(pay, 4);
            ushort kelvin = BitConverter.ToUInt16(pay, 6);
            ushort power = BitConverter.ToUInt16(pay, 10);

            string label = t.Title;
            if (pay.Length >= 44)
            {
                string raw = Encoding.UTF8.GetString(pay, 12, 32).TrimEnd('\0', ' ');
                if (raw.Length > 0) label = Yard.Clean(raw) ?? t.Title;
            }

            Switch_ sw = new Switch_
            {
                Id = "0",
                Name = label,
                On = power > 0,
                Bright = Math.Max(1, Math.Min(100, (int)Math.Round(bri * 100.0 / 65535.0)))
            };
            if (sat < 3000 && kelvin >= MinK && kelvin <= MaxK)
            {
                sw.ColorMode = 2;
                sw.Temp = kelvin;
            }
            else
            {
                sw.ColorMode = 1;
                Rgb rgb = Rgb.Hsv(hue / 65535.0, sat / 65535.0, 1.0);
                sw.Color = (rgb.Byte(0) << 16) | (rgb.Byte(1) << 8) | rgb.Byte(2);
            }
            return new List<Switch_> { sw };
        }

        internal static void Set(Thing t, bool on, int bright)
        {
            Lan.Settle(t);
            if (bright == 0) { on = false; bright = -1; }
            if (bright > 100) bright = 100;

            if (on && bright > 0)
            {
                ushort bri = (ushort)Math.Round(bright * 65535.0 / 100.0);
                ushort hue = 0, sat = 0, kelvin = 3500;
                try
                {
                    byte[] cur = Exchange(t, MsgGet, null, MsgState, 1500);
                    if (cur != null && cur.Length >= 8)
                    {
                        hue = BitConverter.ToUInt16(cur, 0);
                        sat = BitConverter.ToUInt16(cur, 2);
                        kelvin = BitConverter.ToUInt16(cur, 6);
                        if (kelvin < MinK || kelvin > MaxK) kelvin = 3500;
                    }
                }
                catch (HomeTrouble) { }
                Exchange(t, MsgSetColor, MakeHsbk(hue, sat, bri, kelvin, 300), 0, 2000);
            }
            ushort level = on ? (ushort)65535 : (ushort)0;
            Exchange(t, MsgSetPower, BitConverter.GetBytes(level), 0, 2000);
        }

        internal static void SetColor(Thing t, int r, int g, int b, int bright, int ms)
        {
            Lan.Settle(t);
            r = Math.Max(0, Math.Min(255, r));
            g = Math.Max(0, Math.Min(255, g));
            b = Math.Max(0, Math.Min(255, b));
            double h, s, v;
            new Rgb(r / 255.0, g / 255.0, b / 255.0).ToHsv(out h, out s, out v);
            int pct = bright > 0 ? Math.Min(100, bright) : 100;
            ushort hue = (ushort)Math.Round(h * 65535.0);
            ushort sat = (ushort)Math.Round(s * 65535.0);
            ushort bri = (ushort)Math.Round(pct * 65535.0 / 100.0);
            uint dur = (uint)Math.Max(0, Math.Min(60000, ms));
            Exchange(t, MsgSetColor, MakeHsbk(hue, sat, bri, 3500, dur), 0, 2000);
            Exchange(t, MsgSetPower, BitConverter.GetBytes((ushort)65535), 0, 2000);
        }

        internal static void SetTemp(Thing t, int kelvin, int bright, int ms)
        {
            Lan.Settle(t);
            ushort k = (ushort)Math.Max(MinK, Math.Min(MaxK, kelvin));
            int pct = bright > 0 ? Math.Min(100, bright) : 100;
            ushort bri = (ushort)Math.Round(pct * 65535.0 / 100.0);
            uint dur = (uint)Math.Max(0, Math.Min(60000, ms));
            Exchange(t, MsgSetColor, MakeHsbk(0, 0, bri, k, dur), 0, 2000);
            Exchange(t, MsgSetPower, BitConverter.GetBytes((ushort)65535), 0, 2000);
        }
    }
}
