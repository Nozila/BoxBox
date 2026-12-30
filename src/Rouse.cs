using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One computer of the house that is on calls another one that sleeps, because a phone asked. Off until the person turns it on in both: the one that sleeps tells its physical address to the phones that are connected, and the one that is awake only calls who it already saw in the network of the house.
    static class Rouse
    {
        internal const int Pause = 5; /* seconds between two calls */ static readonly object gate = new object(); static string[] own; static DateTime ownAt, called;
        internal static void Forget() { lock (gate) { own = null; called = DateTime.MinValue; } }
        /// The adapters that are in the network of the house now. The cable first, because it is the one that usually wakes.
        internal static Func<string[]> Ask = delegate
        {
            List<string> l = new List<string>(); try { foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) { bool air = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; if (n.OperationalStatus != OperationalStatus.Up || !air && n.NetworkInterfaceType != NetworkInterfaceType.Ethernet && n.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet) continue; bool home = false; foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses) home |= Yard.Home(g.Address); byte[] m = n.GetPhysicalAddress().GetAddressBytes(); if (home && m.Length == 6 && l.Count < 4) l.Insert(air ? l.Count : 0, Lan.Mac_(m)); } } catch (NetworkInformationException) { } return l.ToArray();
        };
        /// What the phone keeps to be able to call this computer later. Asked to Windows once a minute at most.
        internal static string[] Mine(DateTime now) { lock (gate) { if (own == null || Math.Abs((now - ownAt).TotalSeconds) > 60) { own = Ask(); ownAt = now; } return own; } }
        /// 200: called; 400: that is not an address; 403: it is off here; 404: never seen in this house; 429: called a moment ago; 500: the network did not take it.
        internal static int Call(Door d, object macs, DateTime now)
        {
            if (!d.Wake) return 403; object[] l = macs as object[]; if (l == null || l.Length == 0 || l.Length > 4 || !Array.TrueForAll(l, delegate(object o) { return o is string && Regex.IsMatch((string)o, "^[0-9A-F]{2}(?::[0-9A-F]{2}){5}$"); })) return 400;
            List<string> known = new List<string>(); foreach (Thing t in Lan.Now.All) if (t.Mac != null && Array.IndexOf(l, t.Mac) >= 0) known.Add(t.Mac); if (known.Count == 0) return 404; lock (gate) { if (Math.Abs((now - called).TotalSeconds) < Pause) return 429; called = now; } try { foreach (string m in known) Telly.Send(Telly.Magic(m)); } catch (SocketException) { return 500; } return 200;
        }
    }
}
