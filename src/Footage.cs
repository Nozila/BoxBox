using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// What the video says about itself before the first picture: its size and the pieces a file has to carry. Written from the standards: https://www.itu.int/rec/T-REC-H.264 and https://www.itu.int/rec/T-REC-H.265
    static class Sps
    {
        sealed class Bits
        {
            readonly byte[] b; int at; public bool Over; public Bits(byte[] raw, int skip) { MemoryStream m = new MemoryStream(); int zeros = 0; for (int i = skip; i < raw.Length && i < 1024; i++) { if (zeros >= 2 && raw[i] == 3) { zeros = 0; continue; } zeros = raw[i] == 0 ? zeros + 1 : 0; m.WriteByte(raw[i]); } b = m.ToArray(); }
            public int One() { if (at >> 3 >= b.Length) { Over = true; return 0; } int x = b[at >> 3] >> 7 - (at & 7) & 1; at++; return x; } public int Read(int n) { int v = 0; while (n-- > 0) v = v << 1 | One(); return v; } public void Skip(int n) { at += n; if (at >> 3 > b.Length) Over = true; }
            public long U() { int zeros = 0; while (One() == 0) if (Over || ++zeros > 31) { Over = true; return 0; } long v = 1; while (zeros-- > 0) v = v << 1 | (uint)One(); return v - 1; } public long S() { long v = U(); return (v & 1) == 1 ? (v + 1) / 2 : -v / 2; }
        }
        /// The size of the picture, or false when the piece makes no sense.
        internal static bool Size(byte[] nal, bool hevc, out int wide, out int high)
        {
            wide = high = 0; if (nal == null || nal.Length < 6) return false; Bits b = new Bits(nal, hevc ? 2 : 1); long w, h, l = 0, r = 0, t = 0, d = 0; int color = 1, across = 2, down = 2; if (hevc)
            {
                b.Skip(4); int more = b.Read(3); b.Skip(1 + 96); int[] has = new int[8], level = new int[8]; for (int i = 0; i < more; i++) { has[i] = b.One(); level[i] = b.One(); } if (more > 0) for (int i = more; i < 8; i++) b.Skip(2); for (int i = 0; i < more; i++) b.Skip(has[i] * 88 + level[i] * 8);
                b.U(); color = (int)b.U(); if (color == 3) b.One(); w = b.U(); h = b.U(); if (b.One() == 1) { l = b.U(); r = b.U(); t = b.U(); d = b.U(); } across = color == 1 || color == 2 ? 2 : 1; down = color == 1 ? 2 : 1;
            }
            else
            {
                int kind = b.Read(8); b.Skip(16); b.U(); if (Array.IndexOf(new int[] { 100, 110, 122, 244, 44, 83, 86, 118, 128, 138, 139, 134, 135 }, kind) >= 0) { color = (int)b.U(); if (color == 3) b.One(); b.U(); b.U(); b.One(); if (b.One() == 1) for (int i = 0; i < (color == 3 ? 12 : 8) && !b.Over; i++) if (b.One() == 1) { long last = 8, next = 8; for (int j = 0; j < (i < 6 ? 16 : 64) && !b.Over; j++) { if (next != 0) next = (last + b.S() + 256) & 255; if (next != 0) last = next; } } }
                b.U(); long order = b.U(); if (order == 0) b.U(); else if (order == 1) { b.One(); b.S(); b.S(); long n = b.U(); for (long i = 0; i < n && i < 256 && !b.Over; i++) b.S(); } b.U(); b.One(); w = (b.U() + 1) * 16; h = (b.U() + 1) * 16; int whole = b.One(); h *= 2 - whole; if (whole == 0) b.One(); b.One(); if (b.One() == 1) { l = b.U(); r = b.U(); t = b.U(); d = b.U(); } across = color == 1 || color == 2 ? 2 : 1; down = (color == 1 ? 2 : 1) * (2 - whole);
            }
            w -= (l + r) * across; h -= (t + d) * down; if (b.Over || w < 16 || h < 16 || w > 8192 || h > 8192) return false; wide = (int)w; high = (int)h; return true;
        }
        /// Each piece of a picture: where it begins, after the mark, and how long it is. Stops at the first one with picture in it when head is asked.
        internal static List<int[]> Cut(byte[] b, bool hevc, bool head)
        {
            List<int[]> l = new List<int[]>(); int from = -1; for (int i = 0; i + 3 < b.Length; i++) { if (b[i] != 0 || b[i + 1] != 0 || b[i + 2] != 1) continue; if (from >= 0) l.Add(new int[] { from, i - from - (b[i - 1] == 0 ? 1 : 0) }); from = i + 3; int k = Kind(b, from, hevc); if (head && (hevc ? k < 32 : k >= 1 && k <= 5)) { l.Add(new int[] { from, b.Length - from }); return l; } i += 3; } if (from >= 0) l.Add(new int[] { from, b.Length - from }); return l;
        }
        static int Kind(byte[] b, int at, bool hevc) { return hevc ? b[at] >> 1 & 63 : b[at] & 31; }
        /// Whether this picture needs no other to be opened.
        internal static bool Key(byte[] b, bool hevc) { List<int[]> l = Cut(b, hevc, true); if (l.Count == 0) return false; int k = Kind(b, l[l.Count - 1][0], hevc); return hevc ? k >= 16 && k <= 23 : k == 5; }
        /// The pieces the file carries in its head, with their marks, and the size. null when they are not all there.
        internal static byte[] Head(byte[] b, bool hevc, out int wide, out int high)
        {
            wide = high = 0; MemoryStream m = new MemoryStream(); int seen = 0; foreach (int[] c in Cut(b, hevc, true)) { int k = Kind(b, c[0], hevc), which = hevc ? k == 32 ? 1 : k == 33 ? 2 : k == 34 ? 4 : 0 : k == 7 ? 2 : k == 8 ? 4 : 0; if (which == 0) continue; if (which == 2) { byte[] s = new byte[c[1]]; Array.Copy(b, c[0], s, 0, c[1]); if (!Size(s, hevc, out wide, out high)) return null; } seen |= which; m.Write(new byte[] { 0, 0, 0, 1 }, 0, 4); m.Write(b, c[0], c[1]); } return seen == (hevc ? 7 : 6) ? m.ToArray() : null;
        }
    }

    /// The last seconds of a camera, always in the memory, and the file of what is happening now. The video is kept as it came: nothing is opened nor compressed again, so that it costs almost nothing, with a game open too.
    sealed class Reel
    {
        internal const int Before = 6; /* seconds kept from before the movement */ internal const long Most = 24 << 20; /* bytes of memory for that, for one camera */ const long Tick = 10000000; static readonly Guid Told = new Guid("3c036de7-3ad0-4c9e-9216-ee6d6ac21cb3");
        sealed class Bit { public byte[] Data; public long At; public bool Key; } readonly LinkedList<Bit> past = new LinkedList<Bit>(); long weight, clock, checked_; bool hevc; FilmFile film; Bit held; readonly object gate = new object(); string file; public volatile string Trouble;
        internal int Held { get { lock (gate) return past.Count; } } internal long Weight { get { lock (gate) return weight; } }
        /// How long the open file already is, in seconds. 0 without one.
        public double Long { get { lock (gate) return film == null ? 0 : clock / (double)Tick; } } public bool On { get { lock (gate) return film != null; } }
        /// How much of the disk always stays free. Replaced by the tests.
        internal static Func<string, bool> Room = delegate(string folder) { try { DriveInfo d = new DriveInfo(Path.GetPathRoot(folder)); return d.AvailableFreeSpace > Math.Max(2L << 30, d.TotalSize / 100 * 3); } catch (ArgumentException) { return true; } /* a folder of the network */ catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } };
        /// One picture that arrived, compressed.
        public void Take(byte[] b, long at, bool isHevc)
        {
            lock (gate)
            {
                if (isHevc != hevc) { Close(); past.Clear(); weight = 0; hevc = isHevc; } Bit x = new Bit { Data = b, At = at, Key = Sps.Key(b, hevc) }; if (past.Count > 0 && Math.Abs(at - past.Last.Value.At) > 60 * Tick) { past.Clear(); weight = 0; } /* the camera started again */ if (past.Count == 0 && !x.Key) { if (film != null) Put(x); return; }
                past.AddLast(x); weight += b.Length; while (true) { LinkedListNode<Bit> n = past.First.Next; while (n != null && !n.Value.Key) n = n.Next; bool heavy = weight > Most; if (n == null) { if (heavy) { past.Clear(); weight = 0; } break; } if (!heavy && at - n.Value.At < Before * Tick) break; while (past.First != n) { weight -= past.First.Value.Data.Length; past.RemoveFirst(); } } if (film != null) Put(x);
            }
        }
        /// Starts a file with the seconds from before. Gives back how many they were, or -1 when there will be no video, with the reason in Trouble.
        public double Begin(string to)
        {
            lock (gate)
            {
                Close(); Trouble = null; if (past.Count == 0) { Trouble = Lang.T("a câmera ainda não tinha mandado vídeo inteiro"); return -1; } if (!Room(Path.GetDirectoryName(to))) { Trouble = Lang.T("o disco está quase cheio"); return -1; } int w, h; byte[] head = Sps.Head(past.First.Value.Data, hevc, out w, out h); if (head == null) { Trouble = Lang.T("não entendi o vídeo desta câmera"); return -1; }
                Mf.IType t = null; try { Directory.CreateDirectory(Path.GetDirectoryName(to)); Mf.Start(); t = Mf.Picture(Mf.Four(hevc ? "HEVC" : "H264"), w, h, 15); Guid k = Told; ((Mf.IAttr)t).SetBlob(ref k, head, head.Length); try { film = new FilmFile(to, t, null, true, true); /* in pieces: what was already written opens even if the light goes out */ } catch (TapeTrouble) { film = new FilmFile(to, t, null, false, true); } }
                catch (Exception e) { if (!(e is TapeTrouble || e is COMException || e is IOException || e is UnauthorizedAccessException || e is InvalidCastException)) throw; Trouble = Lang.T("o Windows não gravou este vídeo"); film = null; Wipe(to); return -1; } finally { if (t != null) Mf.Free(t); }
                file = to; clock = checked_ = 0; held = null; double before = (past.Last.Value.At - past.First.Value.At) / (double)Tick; foreach (Bit x in past) { Put(x); if (film == null) return -1; } return Math.Max(0, before);
            }
        }
        /// Writes the one before, now that it is known how long it stayed on the screen.
        void Put(Bit x)
        {
            Bit b = held; held = x; if (b == null) return; long lasts = x.At - b.At; if (lasts <= 0) lasts = Tick / 30; lasts = Math.Min(lasts, 30 * Tick); try { film.Write(new Packet { At = clock, For = lasts, Key = b.Key, Data = b.Data }); clock += lasts; if (film.Bytes - checked_ > 8 << 20) { checked_ = film.Bytes; if (!Room(Path.GetDirectoryName(file))) { Close(); Trouble = Lang.T("o disco está quase cheio"); } } } catch (Exception e) { if (!(e is COMException || e is TapeTrouble || e is IOException)) throw; Trouble = Lang.T("o Windows não gravou este vídeo"); held = null; Close(); }
        }
        void Close()
        {
            FilmFile f = film; film = null; Bit last = held; held = null; if (f == null) return; try { if (last != null) f.Write(new Packet { At = clock, For = Tick / 15, Key = last.Key, Data = last.Data }); f.Close(); } catch (COMException) { } catch (TapeTrouble) { } finally { try { f.Dispose(); } catch (IOException) { Trouble = Lang.T("o Windows não gravou este vídeo"); } } file = null;
        }
        public void End() { lock (gate) Close(); }
        static void Wipe(string f) { try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// Shows a video that was kept, at the speed it happened, and jumps to any moment. Everything in a thread of its own; the pictures arrive through give.
    sealed class Replay : IDisposable
    {
        readonly string file; readonly Action<Shot_> give; readonly AutoResetEvent wake = new AutoResetEvent(false); readonly object gate = new object(); double jump; bool off, paused; public volatile string Trouble; double now, seconds;
        public double Now { get { lock (gate) return now; } } public double Seconds { get { lock (gate) return seconds; } } public bool Paused { get { lock (gate) return paused; } }
        /// long_: how long it should be, for a file that does not say.
        public Replay(string file, double from, double long_, Action<Shot_> give) { this.file = file; this.give = give; jump = Math.Max(0, from); seconds = long_; Thread t = new Thread(Run); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); }
        public void Go(double to) { lock (gate) { jump = Math.Max(0, Math.Min(to, Math.Max(0, seconds - .1))); now = jump; } wake.Set(); }
        public void Pause(bool on) { lock (gate) { paused = on; if (!on && jump < 0 && now >= seconds - .2) jump = 0; } wake.Set(); }
        void Run()
        {
            try
            {
                using (Media_.Reader r = new Media_.Reader(file))
                {
                    if (!r.Watch()) { Trouble = Lang.T("Este Windows não tem com o que abrir este vídeo. Se a câmera usa H.265, faltam as extensões da Microsoft."); return; } if (r.Seconds > 0) lock (gate) seconds = r.Seconds; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); double begun = 0; bool fresh = true; while (true)
                    {
                        double to; bool still; lock (gate) { if (off) return; to = jump; jump = -1; still = paused; } double when; System.Drawing.Bitmap b; if (to >= 0) { b = r.At(to); when = to; fresh = true; } else if (still) { fresh = true; wake.WaitOne(500); continue; } else b = r.Next(out when);
                        if (b == null) { lock (gate) { if (jump < 0) { paused = true; if (to < 0) now = seconds; } } continue; } using (b) { if (fresh) { begun = when; w.Restart(); fresh = false; } int early = (int)((when - begun) * 1000 - w.ElapsedMilliseconds); if (early > 0 && wake.WaitOne(Math.Min(early, 30000))) { lock (gate) if (off || jump >= 0) continue; } if (early < -400) { begun = when; w.Restart(); } Shot_ s = Shot_.Of(b); lock (gate) { if (off) return; if (jump < 0) now = when; } if (s != null) give(s); }
                    }
                }
            }
            catch (InvalidDataException) { Trouble = Lang.T("Este vídeo ainda está sendo gravado, ou não ficou inteiro."); } catch (Foreign e) { Trouble = e.Message; } catch (Exception) { Trouble = Lang.T("Este vídeo não abriu."); }
        }
        public void Dispose() { lock (gate) off = true; wake.Set(); }
    }
}
