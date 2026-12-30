using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// The whole match, frame by frame, without keeping the frames: how many took each time, in steps of a twentieth of a millisecond. It is what the average and the 0.1% of the match are made of.
    sealed class Stint
    {
        const int Steps = 20, Room = 1000 * Steps; /* a second: longer than that is a loading screen or the game out of sight, not a slow frame */ public const int Least = 2000; // the same as in a benchmark: with fewer, one frame in a thousand is one or two frames
        readonly int[] many = new int[Room + 1]; readonly List<int> fresh = new List<int>(); string of; int at = -1; double time; int count;
        public void Clear(int from) { Array.Clear(many, 0, many.Length); time = 0; count = 0; at = from; }
        /// microseconds
        internal void Add(int frame) { if (frame <= 0 || frame > 1000000) return; many[Math.Min(Room, (int)Math.Round(frame * Steps / 1000.0))]++; time += frame / 1000.0; count++; }
        public double Mean { get { return count < 60 || time <= 0 ? -1 : count * 1000 / time; } }
        /// The average of the slowest part of the frames, the way a benchmark counts it.
        public double Slowest(double part) { if (count < Least) return -1; int want = Math.Max(1, (int)(count * part)), left = want; double t = 0; for (int i = Room; i >= 0 && left > 0; i--) if (many[i] > 0) { int n = Math.Min(left, many[i]); t += n * (double)i / Steps; left -= n; } return t <= 0 ? -1 : want * 1000 / t; }
        public void Look(FrameRing ring, Stats s)
        {
            string now = s.Game == null ? null : s.Key + "|" + s.Part; if (now != of) { of = now; Clear(ring.Count); } s.Mean = s.Lowest = -1; if (now == null) return; if (at < 0) at = ring.Count; fresh.Clear(); ring.Take(ref at, fresh); foreach (int f in fresh) Add(f); s.Mean = Mean; s.Lowest = Slowest(.001);
        }
    }
}
