using System;
using System.Collections.Generic;
using System.Text;

namespace BoxBox
{
    /// A QR code, made here so that a private address never goes to a site that draws them. Bytes, correction level M, up to 331 letters.
    static class Qr
    {
        static readonly int[] All = { 26, 44, 70, 100, 134, 172, 196, 242, 292, 346, 404, 466, 532 }, Fix = { 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22 }, Blocks = { 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9 };
        static readonly int[][] Marks = { new int[0], new int[] { 6, 18 }, new int[] { 6, 22 }, new int[] { 6, 26 }, new int[] { 6, 30 }, new int[] { 6, 34 }, new int[] { 6, 22, 38 }, new int[] { 6, 24, 42 }, new int[] { 6, 26, 46 }, new int[] { 6, 28, 50 }, new int[] { 6, 30, 54 }, new int[] { 6, 32, 58 }, new int[] { 6, 34, 62 } };

        /// true is dark. null when the text is too long.
        public static bool[,] Make(string text)
        {
            byte[] b = Encoding.UTF8.GetBytes(text); int v = 1; while (v <= 13 && b.Length + (v < 10 ? 2 : 3) > All[v - 1] - Fix[v - 1] * Blocks[v - 1]) v++; if (v > 13) return null; int room = All[v - 1] - Fix[v - 1] * Blocks[v - 1]; List<bool> bits = new List<bool>(); Action<int, int> put = delegate(int x, int n) { for (int i = n - 1; i >= 0; i--) bits.Add((x >> i & 1) != 0); }; put(4, 4); put(b.Length, v < 10 ? 8 : 16); foreach (byte x in b) put(x, 8); put(0, Math.Min(4, room * 8 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false); for (int i = 0; bits.Count < room * 8; i++) put(i % 2 == 0 ? 0xEC : 0x11, 8);
            byte[] data = new byte[room]; for (int i = 0; i < bits.Count; i++) if (bits[i]) data[i / 8] |= (byte)(128 >> i % 8); byte[] all = Weave(data, v); int size = v * 4 + 17; bool[,] best = null; int low = int.MaxValue; for (int mask = 0; mask < 8; mask++) { bool[,] m = Draw(all, v, size, mask); int p = Ugly(m, size); if (p < low) { low = p; best = m; } } return best;
        }
        /// The data in blocks, each one with its correction, all mixed so that a stain spoils a little of each.
        static byte[] Weave(byte[] data, int v)
        {
            int n = Blocks[v - 1], fix = Fix[v - 1], small = data.Length / n, longer = data.Length % n, at = 0; List<byte[]> d = new List<byte[]>(), e = new List<byte[]>(); for (int i = 0; i < n; i++) { byte[] x = new byte[small + (i >= n - longer ? 1 : 0)]; Array.Copy(data, at, x, 0, x.Length); at += x.Length; d.Add(x); e.Add(Correct(x, fix)); } List<byte> all = new List<byte>(); for (int i = 0; i <= small; i++) foreach (byte[] x in d) if (i < x.Length) all.Add(x[i]); for (int i = 0; i < fix; i++) foreach (byte[] x in e) all.Add(x[i]); return all.ToArray();
        }
        internal static int Times(int a, int b) { int r = 0; for (int i = 7; i >= 0; i--) { r = r << 1 ^ (r >> 7) * 0x11D; r ^= (b >> i & 1) * a; } return r; }
        internal static byte[] Correct(byte[] data, int n)
        {
            int[] g = new int[n]; g[n - 1] = 1; int root = 1; for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { g[j] = Times(g[j], root); if (j + 1 < n) g[j] ^= g[j + 1]; } root = Times(root, 2); } byte[] r = new byte[n]; foreach (byte x in data) { int f = x ^ r[0]; Array.Copy(r, 1, r, 0, n - 1); r[n - 1] = 0; for (int i = 0; i < n; i++) r[i] ^= (byte)Times(g[i], f); } return r;
        }
        /// The number that says the level and the mask, with its own correction.
        internal static int Format(int mask) { int r = mask; for (int i = 0; i < 10; i++) r = r << 1 ^ (r >> 9) * 0x537; return (mask << 10 | r) ^ 0x5412; }
        internal static int Version(int v) { int r = v; for (int i = 0; i < 12; i++) r = r << 1 ^ (r >> 11) * 0x1F25; return v << 12 | r; }
        static bool[,] Draw(byte[] all, int v, int size, int mask)
        {
            bool[,] m = new bool[size, size], used = new bool[size, size]; Action<int, int, bool> set = delegate(int x, int y, bool on) { m[x, y] = on; used[x, y] = true; }; for (int i = 0; i < size; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
            foreach (int[] c in new int[][] { new int[] { 3, 3 }, new int[] { size - 4, 3 }, new int[] { 3, size - 4 } }) for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++) { int far = Math.Max(Math.Abs(dx), Math.Abs(dy)), x = c[0] + dx, y = c[1] + dy; if (x >= 0 && x < size && y >= 0 && y < size) set(x, y, far != 2 && far != 4); }
            int[] a = Marks[v - 1]; for (int i = 0; i < a.Length; i++) for (int j = 0; j < a.Length; j++) { if (i == 0 && j == 0 || i == 0 && j == a.Length - 1 || i == a.Length - 1 && j == 0) continue; for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) set(a[i] + dx, a[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1); }
            int f = Format(mask); Func<int, bool> bit = delegate(int i) { return (f >> i & 1) != 0; }; for (int i = 0; i <= 5; i++) set(8, i, bit(i)); set(8, 7, bit(6)); set(8, 8, bit(7)); set(7, 8, bit(8)); for (int i = 9; i < 15; i++) set(14 - i, 8, bit(i)); for (int i = 0; i < 8; i++) set(size - 1 - i, 8, bit(i)); for (int i = 8; i < 15; i++) set(8, size - 15 + i, bit(i)); set(8, size - 8, true);
            if (v >= 7) { int w = Version(v); for (int i = 0; i < 18; i++) { bool on = (w >> i & 1) != 0; int far = size - 11 + i % 3, near = i / 3; set(far, near, on); set(near, far, on); } }
            int n = 0; for (int right = size - 1; right >= 1; right -= 2) { if (right == 6) right = 5; for (int s = 0; s < size; s++) for (int j = 0; j < 2; j++) { int x = right - j, y = (right + 1 & 2) == 0 ? size - 1 - s : s; if (used[x, y]) continue; bool on = n < all.Length * 8 && (all[n >> 3] >> 7 - (n & 7) & 1) != 0; n++; m[x, y] = on ^ Flip(mask, x, y); } } return m;
        }
        internal static bool Flip(int mask, int x, int y) { switch (mask) { case 0: return (x + y) % 2 == 0; case 1: return y % 2 == 0; case 2: return x % 3 == 0; case 3: return (x + y) % 3 == 0; case 4: return (x / 3 + y / 2) % 2 == 0; case 5: return x * y % 2 + x * y % 3 == 0; case 6: return (x * y % 2 + x * y % 3) % 2 == 0; default: return ((x + y) % 2 + x * y % 3) % 2 == 0; } }
        /// How hard it would be for a camera: long runs, blocks, things that look like a corner and too much of one color.
        static int Ugly(bool[,] m, int size)
        {
            int p = 0, dark = 0; for (int way = 0; way < 2; way++) for (int i = 0; i < size; i++) { int run = 0, past = 0; bool last = false; for (int j = 0; j < size; j++) { bool on = way == 0 ? m[j, i] : m[i, j]; if (j > 0 && on == last) { run++; if (run == 5) p += 3; else if (run > 5) p++; } else { run = 1; last = on; } past = (past << 1 | (on ? 1 : 0)) & 0x7FF; if (j >= 10 && (past == 0x05D || past == 0x5D0)) p += 40; } } for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { if (m[x, y]) dark++; if (x + 1 < size && y + 1 < size && m[x, y] == m[x + 1, y] && m[x, y] == m[x, y + 1] && m[x, y] == m[x + 1, y + 1]) p += 3; } return p + Math.Abs(dark * 20 - size * size * 10) / (size * size) * 10;
        }
    }
}
