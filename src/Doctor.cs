using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// What is common in this network: the middle of the last days, at this time of the day when there is enough of it. -1 where nothing was measured.
    sealed class Usual { public double Gate = -1, Out = -1, Dns = -1; public int Looks, Days; public bool Hour; /* only the looks near this hour were used */ public bool Known { get { return Looks > 0; } } }
    /// One stretch of the way and how it is. Grade: -1 not measured, 0 as always, 1 above what is common, 2 failing.
    sealed class Leg_ { public string Id; public double Ms = -1, Usual = -1, Lost = -1, Shake = -1; public int Grade = -1; public bool Slow, Leaks; }
    /// One day of the week: how long the answers took and how many times they stopped.
    sealed class Stay { public DateTime Day; public double Low = -1, Middle = -1, High = -1, Lost = -1; public int Looks, Falls; }
    /// What a busy line does to the answers. Extra: how many milliseconds more than with it at rest.
    sealed class Burden { public double Extra, Rate; public DateTime At; }
    /// The channel in use against the best one of the same band.
    sealed class Lane_ { public int Own, Best, OwnRivals, BestRivals, OwnLoud, BestLoud; /* the loudest of the others, in dBm */ public bool Move; }

    /// The conclusions of the network, made only of what was measured. Nothing here knows any brand, plan or price: the measure of each network is itself.
    static class Doctor_
    {
        internal const int Enough = 60; // two hours of looks: with less than that, there is no "common" yet
        internal static Usual Normal(List<Pulse_> all, DateTime now)
        {
            List<Pulse_> old = all.FindAll(delegate(Pulse_ p) { return p.At < now.AddHours(-1); }), near = old.FindAll(delegate(Pulse_ p) { double h = Math.Abs((p.At.TimeOfDay - now.TimeOfDay).TotalHours); return Math.Min(h, 24 - h) <= 1.5; }); Usual u = new Usual(); if (old.Count < Enough) return u; HashSet<DateTime> days = new HashSet<DateTime>(); foreach (Pulse_ p in near) days.Add(p.At.Date); if (near.Count >= Enough && days.Count > 1) { old = near; u.Hour = true; } else { days.Clear(); foreach (Pulse_ p in old) days.Add(p.At.Date); }
            u.Gate = Of(old, 0); u.Out = Of(old, 1); u.Dns = Of(old, 2); u.Looks = old.Count; u.Days = days.Count; return u;
        }
        static double Of(List<Pulse_> l, int what) { List<double> v = new List<double>(); foreach (Pulse_ p in l) v.Add(what == 0 ? p.Gate : what == 1 ? p.Out : p.Dns); return Nerve.Middle(v); }
        /// Above what is common only when it is so in proportion and also in milliseconds: from 1 to 3 ms is three times as much, and nobody feels it.
        internal static bool Slow(double ms, double usual, double times, double least) { return ms >= 0 && usual >= 0 && ms > usual * times && ms > usual + least; }
        static int Leak(double lost) { return lost >= .05 ? 2 : lost >= .02 ? 1 : 0; }
        /// The way, cut in its stretches: until the router, from it to the internet, and the names. What is lost or late before the router is not charged to the provider.
        internal static List<Leg_> Way(List<Pulse_> l, double dns, Usual u)
        {
            Leg_ a = new Leg_ { Id = "gate", Usual = u.Gate }, b = new Leg_ { Id = "net", Usual = u.Out }, c = new Leg_ { Id = "names", Usual = u.Dns, Ms = dns }; List<double> gate = new List<double>(), outs = new List<double>(); foreach (Pulse_ p in l) { gate.Add(p.Gate); outs.Add(p.Out); } int from = Math.Max(0, l.Count - 60); a.Ms = Nerve.Middle(gate.GetRange(from, l.Count - from)); b.Ms = Nerve.Middle(outs.GetRange(from, l.Count - from)); a.Shake = Nerve.Shake(gate); b.Shake = Nerve.Shake(outs); a.Lost = Nerve.Lost(l, true); b.Lost = Nerve.Lost(l, false);
            if (l.Count >= 10) { bool answers = gate.Exists(delegate(double v) { return v >= 0; }), known = u.Gate >= 0 || answers; a.Slow = Slow(a.Ms, u.Gate, 2.5, 6); a.Grade = !known ? -1 : Math.Max(a.Slow ? 1 : 0, Leak(a.Lost)); a.Leaks = Leak(a.Lost) > 0 && known; double more = known && a.Lost > 0 ? b.Lost - a.Lost : b.Lost, extra = b.Ms - Math.Max(0, a.Ms), common = u.Out - Math.Max(0, u.Gate); b.Slow = u.Out >= 0 && Slow(extra, common, 1.6, 12); b.Leaks = Leak(more) > 0; b.Grade = b.Lost < 0 ? -1 : Math.Max(b.Slow ? 1 : 0, Leak(more)); }
            c.Slow = Slow(dns, u.Dns, 3, 40); c.Grade = dns < -1.5 ? -1 : dns == -1 ? 2 : c.Slow ? 1 : 0; return new List<Leg_> { a, b, c };
        }
        /// The first stretch that fails, because what comes after it depends on it; if none does, the first that is above what is common.
        internal static Leg_ Worst(List<Leg_> l) { return l.Find(delegate(Leg_ s) { return s.Grade == 2; }) ?? l.Find(delegate(Leg_ s) { return s.Grade == 1; }); }

        /// How the answers get when the line is busy, out of what already passed by: nothing is downloaded to know it. null while the line was not busy enough.
        internal static Burden Full(List<Pulse_> l)
        {
            double down = 0, up = 0; foreach (Pulse_ p in l) { down = Math.Max(down, p.Down); up = Math.Max(up, p.Up); } bool d = down >= 5e6, u = up >= 2e6; if (!d && !u) return null; List<double> busy = new List<double>(), calm = new List<double>(); DateTime at = DateTime.MinValue; double rate = 0; foreach (Pulse_ p in l) { double share = Math.Max(d ? p.Down / down : 0, u ? p.Up / up : 0); if (p.Out < 0) continue; if (share >= .6) { busy.Add(p.Out); at = p.At; rate = Math.Max(rate, d && p.Down / down >= .6 ? p.Down : p.Up); } else if (share <= .15) calm.Add(p.Out); }
            return busy.Count < 10 || calm.Count < 10 ? null : new Burden { Extra = Math.Max(0, Nerve.Middle(busy) - Nerve.Middle(calm)), At = at, Rate = rate };
        }

        /// The days, the oldest first. A day without looks has none, and is not a day without falls.
        internal static List<Stay> Week(List<Pulse_> all, DateTime now, int days)
        {
            List<Stay> r = new List<Stay>(); for (int i = days - 1; i >= 0; i--) { DateTime day = now.Date.AddDays(-i); List<Pulse_> l = all.FindAll(delegate(Pulse_ p) { return p.At.Date == day; }); Stay s = new Stay { Day = day, Looks = l.Count }; r.Add(s); if (l.Count == 0) continue; List<double> v = new List<double>(); foreach (Pulse_ p in l) if (p.Out >= 0) v.Add(p.Out); v.Sort(); if (v.Count > 0) { s.Low = v[(int)((v.Count - 1) * .1)]; s.Middle = Nerve.Middle(v); s.High = v[(int)((v.Count - 1) * .9)]; } s.Lost = Nerve.Lost(l, false); s.Falls = Nerve.Breaks(l).Count; } return r;
        }

        /// How crowded a place of the air is. Who is loud and in the very same place counts whole; in 5 GHz, who is in the same block of 80 MHz counts half.
        static double Crowd(List<Radio_> l, int channel, bool low, out int rivals, out int loud)
        {
            double sum = 0; rivals = 0; loud = -100; foreach (Radio_ r in l) { if (r.Mine || r.Mhz < 3000 != low || r.Mhz >= 5925) continue; double over = low ? Math.Max(0, 1 - Math.Abs(r.Channel - channel) / 5.0) : r.Channel == channel ? 1 : Block(r.Channel) == Block(channel) ? .5 : 0; if (over <= 0) continue; rivals++; loud = Math.Max(loud, r.Rssi); sum += over * Math.Max(0, Math.Min(1.2, (r.Rssi + 95) / 50.0)); } return sum;
        }
        static int Block(int c) { return c < 149 ? (c - 36) / 16 : 100 + (c - 149) / 16; }
        /// Only the channels every router may use: from 52 to 144 a radar makes it leave, and the Wi-Fi drops. null in 6 GHz, which is still empty, and when ours is not among them.
        internal static Lane_ Lane(List<Radio_> l)
        {
            Radio_ own = l == null ? null : l.Find(delegate(Radio_ r) { return r.Mine; }); if (own == null || own.Mhz >= 5925) return null; bool low = own.Mhz < 3000; int n, loud; Lane_ r_ = new Lane_ { Own = own.Channel, Best = own.Channel }; double mine = Crowd(l, own.Channel, low, out n, out loud), best = mine; r_.OwnRivals = r_.BestRivals = n; r_.OwnLoud = r_.BestLoud = loud; foreach (int c in low ? new int[] { 1, 6, 11 } : new int[] { 36, 40, 44, 48, 149, 153, 157, 161 }) { double v = Crowd(l, c, low, out n, out loud); if (v < best - .001) { best = v; r_.Best = c; r_.BestRivals = n; r_.BestLoud = loud; } } r_.Move = mine - best >= .35; if (!r_.Move) { r_.Best = r_.Own; r_.BestRivals = r_.OwnRivals; } return r_;
        }
    }
}
