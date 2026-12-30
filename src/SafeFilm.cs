using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Com = System.Runtime.InteropServices.ComTypes;

namespace BoxBox
{
    /// A big file that is closed on the disk and read and written in any place, as if it were not: the video of a camera never touches the disk open, not even while it is being recorded.
    /// A key made for this file, that only this account of Windows opens, and then pieces of 64 KB. Each one is closed apart and carries the proof that nobody changed it, so that a fall only loses the last one.
    sealed class SafeFilm : Stream
    {
        internal const string Mark = "BOXBOX-FILME-1\n"; const int Top = 1024, Room = 65536, Side = 16 + 4 + 32, Whole = Room + Side; sealed class Piece { public long N = -1; public byte[] Data = new byte[Room]; public int Used; public bool Dirty; public long Seen; }
        readonly FileStream file; readonly byte[] key = new byte[32], proof = new byte[32]; readonly Piece[] near = { new Piece(), new Piece(), new Piece(), new Piece() }; readonly object gate = new object(); long at, length, turn; bool shut; readonly bool writes;
        SafeFilm(FileStream f, bool writes) { file = f; this.writes = writes; }
        internal static bool Is(string path) { try { using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { byte[] b = new byte[Mark.Length]; return Fill(f, b, 0, b.Length) == b.Length && Encoding.ASCII.GetString(b) == Mark; } } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        static int Fill(Stream f, byte[] b, int from, int n) { int got = 0, k; while (got < n && (k = f.Read(b, from + got, n - got)) > 0) got += k; return got; }
        /// A new one, in the place of what was there.
        internal static SafeFilm Make(string path)
        {
            byte[] both = new byte[64]; using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(both); byte[] closed = Crypt.Shut(both), head = new byte[Top]; if (Mark.Length + 4 + closed.Length > Top) throw new IOException("key"); Encoding.ASCII.GetBytes(Mark, 0, Mark.Length, head, 0); Buffer.BlockCopy(BitConverter.GetBytes(closed.Length), 0, head, Mark.Length, 4); Buffer.BlockCopy(closed, 0, head, Mark.Length + 4, closed.Length);
            SafeFilm s = new SafeFilm(new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete), true); try { s.Keys(both); s.file.Write(head, 0, Top); s.file.Flush(true); return s; } catch (Exception) { s.Dispose(); throw; }
        }
        /// Foreign: another account closed it. InvalidDataException: it is not one of these, or it was cut in the beginning.
        internal static SafeFilm Open(string path)
        {
            SafeFilm s = new SafeFilm(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), false); try
            {
                byte[] head = new byte[Top]; if (Fill(s.file, head, 0, Top) < Top || Encoding.ASCII.GetString(head, 0, Mark.Length) != Mark) throw new InvalidDataException(); int n = BitConverter.ToInt32(head, Mark.Length); if (n < 1 || n > Top - Mark.Length - 4) throw new InvalidDataException(); byte[] closed = new byte[n]; Buffer.BlockCopy(head, Mark.Length + 4, closed, 0, n); byte[] both = Crypt.Open(closed); if (both.Length != 64) throw new InvalidDataException(); s.Keys(both);
                long last = (s.file.Length - Top) / Whole; while (last > 0) { Piece p = s.near[0]; if (s.Load(p, last - 1)) { s.length = (last - 1) * Room + p.Used; break; } last--; } return s; /* what was being written when the light went out does not prove itself, and is left out */
            }
            catch (Exception) { s.Dispose(); throw; }
        }
        void Keys(byte[] both) { Buffer.BlockCopy(both, 0, key, 0, 32); Buffer.BlockCopy(both, 32, proof, 0, 32); Array.Clear(both, 0, 64); }
        byte[] Sum(long n, byte[] b, int count) { using (HMACSHA256 h = new HMACSHA256(proof)) { byte[] i = BitConverter.GetBytes(n); h.TransformBlock(i, 0, 8, null, 0); h.TransformFinalBlock(b, 0, count); return h.Hash; } }
        AesCryptoServiceProvider Cipher(byte[] iv) { return new AesCryptoServiceProvider { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.None, Key = key, IV = iv }; }
        bool Load(Piece p, long n)
        {
            byte[] b = new byte[Whole]; file.Position = Top + n * Whole; if (Fill(file, b, 0, Whole) < Whole) return false; byte[] sum = Sum(n, b, Whole - 32); int odd = 0; for (int i = 0; i < 32; i++) odd |= sum[i] ^ b[Whole - 32 + i]; if (odd != 0) return false;
            byte[] iv = new byte[16]; Buffer.BlockCopy(b, 0, iv, 0, 16); using (AesCryptoServiceProvider a = Cipher(iv)) using (ICryptoTransform t = a.CreateDecryptor()) p.Data = t.TransformFinalBlock(b, 20, Room); p.N = n; p.Used = Math.Max(0, Math.Min(Room, BitConverter.ToInt32(b, 16))); p.Dirty = false; return true;
        }
        void Save(Piece p)
        {
            if (!p.Dirty) return; byte[] b = new byte[Whole], iv = new byte[16]; using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(iv); Buffer.BlockCopy(iv, 0, b, 0, 16); Buffer.BlockCopy(BitConverter.GetBytes(p.Used), 0, b, 16, 4); using (AesCryptoServiceProvider a = Cipher(iv)) using (ICryptoTransform t = a.CreateEncryptor()) t.TransformBlock(p.Data, 0, Room, b, 20); Buffer.BlockCopy(Sum(p.N, b, Whole - 32), 0, b, Whole - 32, 32); file.Position = Top + p.N * Whole; file.Write(b, 0, Whole); p.Dirty = false;
        }
        /// The piece with this number, from the memory or from the disk. A few stay near, because who writes a video goes back now and then to complete what it had left open.
        Piece Get(long n)
        {
            Piece old = near[0]; foreach (Piece p in near) { if (p.N == n) { p.Seen = ++turn; return p; } if (p.Seen < old.Seen) old = p; } Save(old); old.N = -1; old.Seen = ++turn; if (n * Room < length) { if (!Load(old, n)) throw new IOException(Lang.T("Um pedaço deste vídeo não abre.")); return old; } Array.Clear(old.Data, 0, Room); old.N = n; old.Used = 0; old.Dirty = false; return old;
        }
        public override int Read(byte[] b, int from, int n)
        {
            lock (gate) { int got = 0; while (n > 0 && at < length) { Piece p = Get(at / Room); int i = (int)(at % Room), k = (int)Math.Min(Math.Min(n, Room - i), length - at); Buffer.BlockCopy(p.Data, i, b, from, k); from += k; n -= k; at += k; got += k; } return got; }
        }
        public override void Write(byte[] b, int from, int n)
        {
            if (!writes) throw new NotSupportedException(); lock (gate) { if (at > length) SetLength(at); while (n > 0) { Piece p = Get(at / Room); int i = (int)(at % Room), k = Math.Min(n, Room - i); Buffer.BlockCopy(b, from, p.Data, i, k); p.Used = Math.Max(p.Used, i + k); p.Dirty = true; if (p.Used == Room) Save(p); /* a full one does not wait for the light to go out */ from += k; n -= k; at += k; length = Math.Max(length, at); } }
        }
        /// Only grows, with nothing inside: nobody here makes one shorter.
        public override void SetLength(long to) { lock (gate) { if (!writes) throw new NotSupportedException(); while (length < to) { Piece p = Get(length / Room); int k = (int)Math.Min(Room, to - length / Room * Room); p.Used = Math.Max(p.Used, k); p.Dirty = true; length = length / Room * Room + k; } } }
        public override void Flush() { lock (gate) { if (!writes || shut) return; foreach (Piece p in near) Save(p); file.Flush(true); } }
        public override long Seek(long to, SeekOrigin from) { lock (gate) { long x = from == SeekOrigin.Begin ? to : from == SeekOrigin.Current ? at + to : length + to; if (x < 0) throw new IOException(); return at = x; } }
        public override long Position { get { lock (gate) return at; } set { Seek(value, SeekOrigin.Begin); } } public override long Length { get { lock (gate) return length; } } public override bool CanRead { get { return true; } } public override bool CanSeek { get { return true; } } public override bool CanWrite { get { return writes; } }
        protected override void Dispose(bool now) { if (now) lock (gate) if (!shut) { try { Flush(); } finally { shut = true; file.Dispose(); Array.Clear(key, 0, 32); Array.Clear(proof, 0, 32); foreach (Piece p in near) Array.Clear(p.Data, 0, Room); } } base.Dispose(now); }

        // ---- the ones from before
        static byte[] Print(Stream s, out long size) { using (SHA256 h = SHA256.Create()) { byte[] b = new byte[Room]; int n; size = 0; while ((n = s.Read(b, 0, Room)) > 0) { h.TransformBlock(b, 0, n, null, 0); size += n; } h.TransformFinalBlock(b, 0, 0); return h.Hash; } }
        static FileStream Look(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }
        static bool Drop(string f) { try { File.Delete(f); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// One video that is open on the disk: the same way as the other files, a piece at a time because it may be big. The old one only goes away after the new one was read back, compared, put in its place and compared again.
        internal static bool Settle(string path)
        {
            string next = path + Crypt.Next, old = path + Crypt.Old; try
            {
                if (File.Exists(old)) { if (!File.Exists(path)) File.Move(old, path); else if (Is(path)) { long a, b; bool same; using (SafeFilm s = Open(path)) using (FileStream o = Look(old)) { same = Crypt.Alike(Print(s, out a), Print(o, out b)); same |= Blank(old); } if (!same) return false; Crypt.Wipe(old); } } if (File.Exists(next)) Drop(next); if (!File.Exists(path) || Is(path)) return true;
                DateTime when = File.GetLastWriteTimeUtc(path); long size, got; byte[] was; using (FileStream from = Look(path)) { if (from.Length == 0) return true; if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))).AvailableFreeSpace < from.Length + (512L << 20)) return false; using (SafeFilm to = Make(next)) from.CopyTo(to, Room); from.Position = 0; was = Print(from, out size); }
                Func<string, bool> good = delegate(string f) { using (SafeFilm s = Open(f)) return Crypt.Alike(Print(s, out got), was) && got == size; }; if (!good(next)) { Drop(next); return false; } File.Replace(next, path, old); if (!good(path)) { File.Replace(old, path, null); return false; } try { File.SetLastWriteTimeUtc(path, when); } catch (IOException) { } Crypt.Wipe(old); return true;
            }
            catch (IOException) { Drop(next); return false; } catch (UnauthorizedAccessException) { Drop(next); return false; } catch (InvalidOperationException) { Drop(next); return false; } catch (ArgumentException) { Drop(next); return false; } /* a folder of the network has no letter */
        }
        /// It was already being written over with zeros when the light went out.
        static bool Blank(string f) { using (FileStream s = Look(f)) { byte[] b = new byte[4096]; int n = Fill(s, b, 0, b.Length); for (int i = 0; i < n; i++) if (b[i] != 0) return false; return true; } }
        /// The photos and the videos of the cameras. Slow on purpose: there may be gigabytes.
        internal static int Folder(string home)
        {
            int left = 0; try { if (!Directory.Exists(home)) return 0; foreach (string e in new string[] { ".jpg", ".mp4" }) { System.Collections.Generic.HashSet<string> all = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (string f in Directory.GetFiles(home, "*" + e + "*")) { string n = f; foreach (string x in new string[] { Crypt.Old, Crypt.Next }) if (n.EndsWith(x)) n = n.Substring(0, n.Length - x.Length); if (n.EndsWith(e, StringComparison.OrdinalIgnoreCase) && System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(n), "^[0-9a-f-]{10,40}$")) all.Add(n); /* only the ones the program named */ } foreach (string f in all) { bool ok; if (e == ".mp4") ok = Settle(f); else using (Store.Held(f)) ok = Crypt.Settle(f); if (!ok) left++; System.Threading.Thread.Sleep(15); } } } catch (IOException) { left++; } catch (UnauthorizedAccessException) { left++; } return left;
        }
        /// A copy that opens anywhere, where the person chose. null when it went well.
        internal static string Copy(string from, string to)
        {
            try { using (Stream s = Is(from) ? (Stream)Open(from) : new MemoryStream(Crypt.Any(from))) using (FileStream o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None)) s.CopyTo(o, Room); return null; } catch (Foreign e) { return e.Message; } catch (InvalidDataException) { return Lang.T("Este vídeo ainda está sendo gravado, ou não ficou inteiro."); } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }
    }

    /// The same file, in the way Windows asks for one when it makes or shows a video.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class Lent_ : Com.IStream
    {
        const int Refused = unchecked((int)0x80030001); readonly Stream s; readonly object gate = new object(); internal Lent_(Stream s) { this.s = s; }
        static void Tell(IntPtr p, long n) { if (p != IntPtr.Zero) Marshal.WriteInt64(p, n); }
        public void Read(byte[] b, int n, IntPtr got) { lock (gate) { int k = s.Read(b, 0, n); if (got != IntPtr.Zero) Marshal.WriteInt32(got, k); } }
        public void Write(byte[] b, int n, IntPtr put) { lock (gate) { s.Write(b, 0, n); if (put != IntPtr.Zero) Marshal.WriteInt32(put, n); } }
        public void Seek(long to, int from, IntPtr at) { lock (gate) Tell(at, s.Seek(to, (SeekOrigin)from)); }
        public void SetSize(long n) { lock (gate) if (n > s.Length) s.SetLength(n); }
        public void Commit(int how) { lock (gate) s.Flush(); } public void Revert() { }
        public void Stat(out Com.STATSTG t, int how) { lock (gate) { t = new Com.STATSTG(); t.type = 2; t.cbSize = s.Length; t.grfMode = s.CanWrite ? 2 : 0; } }
        public void CopyTo(Com.IStream to, long n, IntPtr read, IntPtr put) { lock (gate) { byte[] b = new byte[65536]; long all = 0; int k; while (all < n && (k = s.Read(b, 0, (int)Math.Min(b.Length, n - all))) > 0) { to.Write(b, k, IntPtr.Zero); all += k; } Tell(read, all); Tell(put, all); } }
        public void Clone(out Com.IStream x) { x = null; Marshal.ThrowExceptionForHR(Refused); } public void LockRegion(long a, long n, int how) { Marshal.ThrowExceptionForHR(Refused); } public void UnlockRegion(long a, long n, int how) { Marshal.ThrowExceptionForHR(Refused); }

        [DllImport("mfplat")] static extern int MFCreateMFByteStreamOnStream(Com.IStream s, out IntPtr b); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetText(IntPtr t, ref Guid k, [MarshalAs(UnmanagedType.LPWStr)] string v);
        /// What Media Foundation takes. It says that it is an MP4, because there is no name to tell it by. Whoever asked lets it go with Marshal.Release.
        internal static IntPtr Bytes(Stream s)
        {
            IntPtr b, a; int r = MFCreateMFByteStreamOnStream(new Lent_(s), out b); if (r < 0) throw new IOException("0x" + r.ToString("X8")); Guid attributes = new Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), kind = new Guid("fc358289-3cb6-460c-a424-b6681260375a"); if (Marshal.QueryInterface(b, ref attributes, out a) == 0) try { ((SetText)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(a), 25 * IntPtr.Size), typeof(SetText)))(a, ref kind, "video/mp4"); } finally { Marshal.Release(a); } return b;
        }
    }
}
