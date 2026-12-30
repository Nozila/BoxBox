using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// The part of Windows that writes and reads videos. Only what is used here has a name; the rest keeps its place in the list.
    static partial class Media_
    {
        [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAttributes { void a0(); void a1(); void a2(); void a3(); void GetUINT32(ref Guid k, out int v); void GetUINT64(ref Guid k, out long v); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void SetUINT32(ref Guid k, int v); void SetUINT64(ref Guid k, long v); void a20(); void SetGUID(ref Guid k, ref Guid v); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); }
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IType { void a0(); void a1(); void a2(); void a3(); void GetUINT32(ref Guid k, out int v); void GetUINT64(ref Guid k, out long v); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void SetUINT32(ref Guid k, int v); void SetUINT64(ref Guid k, long v); void a20(); void SetGUID(ref Guid k, ref Guid v); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); }
        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface ISample { void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void a20(); void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); void GetSampleFlags(out int f); void SetSampleFlags(int f); void GetSampleTime(out long t); void SetSampleTime(long t); void GetSampleDuration(out long t); void SetSampleDuration(long t); void GetBufferCount(out int n); void GetBufferByIndex(int i, out IBuffer b); void ConvertToContiguousBuffer(out IBuffer b); void AddBuffer(IBuffer b); }
        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IBuffer { void Lock(out IntPtr p, out int max, out int now); void Unlock(); void GetCurrentLength(out int n); void SetCurrentLength(int n); }
        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IWriter { void AddStream(IType t, out int i); void SetInputMediaType(int i, IType t, IAttributes a); void BeginWriting(); void WriteSample(int i, ISample s); void SendStreamTick(int i, long t); void PlaceMarker(int i, IntPtr c); void NotifyEndOfSegment(int i); void Flush(int i); void Finish(); }
        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IReader { void GetStreamSelection(int i, out bool on); void SetStreamSelection(int i, bool on); void GetNativeMediaType(int i, int n, out IType t); void GetCurrentMediaType(int i, out IType t); void SetCurrentMediaType(int i, IntPtr none, IType t); void SetCurrentPosition(ref Guid format, ref Value v); void ReadSample(int i, int how, out int actual, out int flags, out long time, out ISample s); void Flush(int i); void a8(); void GetPresentationAttribute(int i, ref Guid k, out Value v); }
        [StructLayout(LayoutKind.Explicit, Size = 24)] public struct Value { [FieldOffset(0)] public short Kind; [FieldOffset(8)] public long Long; }
        [DllImport("mfplat")] static extern int MFStartup(int version, int how); [DllImport("mfplat")] static extern int MFShutdown(); [DllImport("mfplat")] static extern int MFCreateMediaType(out IType t); [DllImport("mfplat")] static extern int MFCreateAttributes(out IAttributes a, int n); [DllImport("mfplat")] static extern int MFCreateSample(out ISample s); [DllImport("mfplat")] static extern int MFCreateMemoryBuffer(int n, out IBuffer b);
        [DllImport("mfreadwrite", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string file, IntPtr stream, IAttributes a, out IWriter w); [DllImport("mfreadwrite", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string file, IAttributes a, out IReader r); [DllImport("mfreadwrite")] static extern int MFCreateSourceReaderFromByteStream(IntPtr bytes, IAttributes a, out IReader r);
        static Guid G(string s) { return new Guid(s); } static Guid Four(uint n) { return new Guid(n.ToString("x8") + "-0000-0010-8000-00aa00389b71"); }
        static Guid major = G("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), sub = G("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), rate = G("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), lace = G("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), size = G("1652c33d-d6b2-4012-b834-72030849a37d"), fps = G("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), square = G("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), stride = G("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"), channels = G("37e48bf5-645e-4c5b-89de-ada9e29b696a"), hertz = G("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), bytes = G("1aab75c8-cfef-451c-ab95-ac034b8e1731"), block = G("322de230-9eeb-43bd-ab7a-ff412251541d"), bits = G("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), convert = G("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"), long_ = G("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
        static int live; static readonly object gate = new object(); static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); } static void Begin() { lock (gate) { if (live == 0) Ok(MFStartup(0x20070, 1)); live++; } } /* Windows asks for one end for each start; without it the program can break while closing */ static void End() { lock (gate) if (--live == 0) MFShutdown(); }
        static IType Kind(bool video, uint of) { IType t; Ok(MFCreateMediaType(out t)); Guid m = Four(video ? 0x73646976u : 0x73647561u), s = Four(of); t.SetGUID(ref major, ref m); t.SetGUID(ref sub, ref s); return t; }
        static IType Picture(uint of, int w, int h, int each) { IType t = Kind(true, of); t.SetUINT64(ref size, (long)w << 32 | (uint)h); if (each > 0) t.SetUINT64(ref fps, (long)each << 32 | 1u); t.SetUINT64(ref square, 1L << 32 | 1u); t.SetUINT32(ref lace, 2); return t; }
        static IType Sound(uint of, int hz) { IType t = Kind(false, of); t.SetUINT32(ref channels, 1); t.SetUINT32(ref hertz, hz); t.SetUINT32(ref bits, 16); if (of == 1) { t.SetUINT32(ref block, 2); t.SetUINT32(ref bytes, hz * 2); } else t.SetUINT32(ref bytes, 16000); return t; }
        static ISample Pack(byte[] b, int n, long at, long lasts) { IBuffer m; Ok(MFCreateMemoryBuffer(n, out m)); IntPtr p; int max, now; m.Lock(out p, out max, out now); Marshal.Copy(b, 0, p, n); m.Unlock(); m.SetCurrentLength(n); ISample s; Ok(MFCreateSample(out s)); s.AddBuffer(m); s.SetSampleTime(at); s.SetSampleDuration(lasts); Marshal.ReleaseComObject(m); return s; }

        /// Writes an MP4: H.264 with, when there is sound, AAC.
        public sealed class Writer : IDisposable
        {
            bool over; IWriter w; readonly int video, sound = -1, each; long frames, samples; readonly byte[] still; public const int Hertz = 48000; readonly int wide, high;
            public Writer(string file, int wide, int high, int each, bool loud)
            {
                Begin(); this.each = each; this.wide = wide; this.high = high; try { Ok(MFCreateSinkWriterFromURL(file, IntPtr.Zero, null, out w)); IType o = Picture(0x34363248, wide, high, each); o.SetUINT32(ref rate, wide >= 1900 ? 6000000 : 3000000); w.AddStream(o, out video); IType i = Picture(0x16, wide, high, each); i.SetUINT32(ref stride, wide * 4); w.SetInputMediaType(video, i, null); if (loud) { w.AddStream(Sound(0x1610, Hertz), out sound); w.SetInputMediaType(sound, Sound(1, Hertz), null); } w.BeginWriting(); still = new byte[wide * high * 4]; } catch (Exception) { Dispose(); if (!over) { over = true; End(); } throw; }
            }
            public double Time { get { return frames / (double)each; } }
            /// null repeats the frame before.
            public void Frame(Bitmap b)
            {
                if (b != null) { BitmapData d = b.LockBits(new Rectangle(0, 0, wide, high), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); try { for (int y = 0; y < high; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), still, y * wide * 4, wide * 4); } finally { b.UnlockBits(d); } } ISample s = Pack(still, still.Length, frames * 10000000L / each, 10000000L / each); try { w.WriteSample(video, s); } finally { Marshal.ReleaseComObject(s); } frames++;
            }
            public void Sound_(short[] pcm, int from, int n) { if (sound < 0) return; byte[] b = new byte[n * 2]; int have = Math.Max(0, Math.Min(n, pcm == null ? 0 : pcm.Length - from)); if (have > 0) Buffer.BlockCopy(pcm, from * 2, b, 0, have * 2); ISample s = Pack(b, b.Length, samples * 10000000L / Hertz, n * 10000000L / Hertz); try { w.WriteSample(sound, s); } finally { Marshal.ReleaseComObject(s); } samples += n; }
            public void Finish() { w.Finish(); }
            public void Dispose() { if (w == null) return; Marshal.ReleaseComObject(w); w = null; if (!over) { over = true; End(); } }
        }

        /// Takes pictures and the sound out of a video, whatever Windows can play.
        public sealed class Reader : IDisposable
        {
            IReader r; const int Video = -4, Audio = -3; public double Seconds; public bool Seen, Heard; int wide, high, line; readonly string file; readonly List<IDisposable> safe = new List<IDisposable>();
            /// A video that is closed on the disk is opened a piece at a time, in the memory.
            int Way(IAttributes a, out IReader x) { if (!SafeFilm.Is(file)) return MFCreateSourceReaderFromURL(file, a, out x); SafeFilm s = SafeFilm.Open(file); safe.Add(s); IntPtr b = Lent_.Bytes(s); try { return MFCreateSourceReaderFromByteStream(b, a, out x); } finally { Marshal.Release(b); } }
            public Reader(string file) { Begin(); this.file = file; IAttributes a; Ok(MFCreateAttributes(out a, 1)); a.SetUINT32(ref convert, 1); int hr; try { hr = Way(a, out r); } catch (Exception) { Let(); End(); throw; } if (hr < 0) { Let(); End(); throw new InvalidDataException("video"); } try { Value v; r.GetPresentationAttribute(-1, ref long_, out v); Seconds = v.Long / 1e7; } catch (COMException) { } r.SetStreamSelection(-2, false); }
            public bool Watch() { try { r.SetStreamSelection(-2, false); r.SetStreamSelection(Video, true); r.SetCurrentMediaType(Video, IntPtr.Zero, Kind(true, 0x16)); IType t; r.GetCurrentMediaType(Video, out t); long s; t.GetUINT64(ref size, out s); wide = (int)(s >> 32); high = (int)s; int k; try { t.GetUINT32(ref stride, out k); } catch (COMException) { k = wide * 4; } line = k; return Seen = wide > 0; } catch (COMException) { return false; } catch (InvalidCastException) { return false; } }
            /// The picture at a moment, in seconds. null at the end.
            public Bitmap At(double when)
            {
                Value v = new Value { Kind = 20, Long = (long)(when * 1e7) }; Guid none = Guid.Empty; try { r.SetCurrentPosition(ref none, ref v); } catch (COMException) { } long goal = v.Long; for (int n = 0; n < 400; n++) { int i, f; long t; ISample s; r.ReadSample(Video, 0, out i, out f, out t, out s); if ((f & 2) != 0) { if (s != null) Marshal.ReleaseComObject(s); return null; } if (s == null) continue; try { if (t < goal - 400000 && n < 399) continue; return Turn(s); } finally { Marshal.ReleaseComObject(s); } } return null;
            }
            /// The next picture and its moment, in order, without jumping. null at the end.
            public Bitmap Next(out double when) { when = 0; for (int n = 0; n < 1000; n++) { int i, f; long t; ISample s; r.ReadSample(Video, 0, out i, out f, out t, out s); if (s != null) try { when = t / 1e7; return Turn(s); } finally { Marshal.ReleaseComObject(s); } if ((f & 2) != 0) return null; } return null; }
            Bitmap Turn(ISample s) { IBuffer b; s.ConvertToContiguousBuffer(out b); IntPtr p; int max, now; b.Lock(out p, out max, out now); try { int step = Math.Abs(line); Bitmap o = new Bitmap(wide, high, PixelFormat.Format32bppRgb); BitmapData d = o.LockBits(new Rectangle(0, 0, wide, high), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); byte[] row = new byte[wide * 4]; for (int y = 0; y < high && (y + 1) * step <= now; y++) { Marshal.Copy(new IntPtr(p.ToInt64() + (long)(line < 0 ? high - 1 - y : y) * step), row, 0, row.Length); Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row.Length); } o.UnlockBits(d); return o; } finally { b.Unlock(); Marshal.ReleaseComObject(b); } }
            /// The sound from the start, one channel at 16 kHz. Empty when there is none.
            public short[] Listen(double most)
            {
                List<short> l = new List<short>(); IReader x; IAttributes a; Ok(MFCreateAttributes(out a, 1)); if (Way(a, out x) < 0) return new short[0]; try { x.SetStreamSelection(-2, false); x.SetStreamSelection(Audio, true); x.SetCurrentMediaType(Audio, IntPtr.Zero, Sound(1, 16000)); while (l.Count < most * 16000) { int i, f; long t; ISample s; x.ReadSample(Audio, 0, out i, out f, out t, out s); if (s != null) { IBuffer b; s.ConvertToContiguousBuffer(out b); IntPtr p; int max, now; b.Lock(out p, out max, out now); short[] c = new short[now / 2]; Marshal.Copy(p, c, 0, c.Length); b.Unlock(); l.AddRange(c); Marshal.ReleaseComObject(b); Marshal.ReleaseComObject(s); } if ((f & 2) != 0) break; } Heard = l.Count > 0; } catch (COMException) { } finally { Marshal.ReleaseComObject(x); } return l.ToArray();
            }
            public void Dispose() { if (r == null) return; Marshal.ReleaseComObject(r); r = null; Let(); End(); }
            void Let() { foreach (IDisposable s in safe) s.Dispose(); safe.Clear(); }
        }
    }

    /// A presentation told aloud, as a video made on this computer: nothing is sent and nothing is paid. And the way back: a video turned into
    /// a few pictures and what is said in it, so that the AI can answer about it.
    static class Film
    {
        internal const int Each = 30; internal static int Longest = 600; /* seconds */ [ThreadStatic] static int left; internal const string Kinds = "mp4 mov m4v mkv webm avi wmv";
        /// Reads a passage aloud into numbers, at the rate of the video. null when there is no voice.
        internal static Func<string, short[]> Voices = Voice; [ThreadStatic] internal static string Cast; // the voice asked for this piece of work, null for the one of the settings
        static short[] Voice(string text)
        {
            Habits h = null; if (Past.Folder != null) try { h = Diary.Load(Path.Combine(Past.Folder, Diary.Name)).Setup; } catch (IOException) { } catch (UnauthorizedAccessException) { } text = Speech.Clean(text); if (text == "") return null; if (h != null && (h.Voice == "real" || Cast != null) && Mouth.Here && !Motor.Playing()) { List<short> l = new List<short>(); int hz = 24000; try { Mouth.Seat.Ready(Mouth.Id, delegate { return Mouth.Here; }); foreach (string p in Mouth.Pieces(text)) { Mouth.Ask(p, Mouth.Voice(Cast ?? h.Actor), delegate(byte[] b, int n, int rate) { hz = rate; for (int i = 0; i + 1 < n; i += 2) l.Add(BitConverter.ToInt16(b, i)); return true; }, null); for (int i = 0; i < hz / 6; i++) l.Add(0); } if (l.Count > 0) return Stretch(l.ToArray(), hz); } catch (AiError) { } catch (System.Net.WebException) { } catch (IOException) { } }
            if (Cast != null) return null; /* the voice that was asked for did not come: another one is not put in its place, and nothing is sent to have it */ if (h != null && h.Voice == "gemini" && Ai.Ready) try { byte[] w = Speech.Wav(Ai.Speak(text, h.Speaker ?? Ai.Speakers[0], 30000), 100); short[] s = new short[(w.Length - 44) / 2]; Buffer.BlockCopy(w, 44, s, 0, s.Length * 2); return Stretch(s, BitConverter.ToInt32(w, 24)); } catch (AiError) { } return Speech.Record(text, Media_.Writer.Hertz);
        }
        internal static short[] Stretch(short[] s, int from) { int to = Media_.Writer.Hertz; if (from == to || s.Length < 2) return s; short[] o = new short[(int)((long)s.Length * to / from)]; for (int i = 0; i < o.Length; i++) { double at = (double)i * from / to; int k = Math.Min(s.Length - 2, (int)at); o[i] = (short)(s[k] + (s[k + 1] - s[k]) * (at - k)); } return o; }
        /// What is written on a slide, for the ones without a note.
        static string Told(Deck.Slide s) { List<string> l = new List<string> { s.Title }; l.AddRange(s.Lines); l.AddRange(s.Items); foreach (string[] n in s.Numbers) l.Add(n[0] + ", " + n[1]); foreach (KeyValuePair<string, double> b in s.Bars) l.Add(b.Key + ", " + Deck.Say(b.Value, s.Unit)); return string.Join(". ", l.ToArray()); }

        /// What the last video made here had no room for, in words to go after the name of the file. "" when all of it is there.
        internal static string Lacks() { int n = left; left = 0; return n == 0 ? "" : Lang.T(" O vídeo chegou ao limite de ") + Longest / 60 + Lang.T(" minutos e ficou sem os últimos slides: ") + n + "."; }
        /// Makes the video and answers where it is. step tells how far it is; stop gives up and leaves nothing behind.
        public static string Make(Deck d, string to, Func<string, short[]> voice, Action<string> step, Func<bool> stop)
        {
            if (d.Slides.Count == 0) throw new ArgumentException("empty"); left = 0; step = step ?? delegate { }; string part = to + ".fazendo.mp4"; const int wide = 1280, high = 720, sound = Media_.Writer.Hertz / Each; List<short[]> said = new List<short[]>(); bool any = false; for (int n = 0; n < d.Slides.Count; n++) { if (stop != null && stop()) return null; step(Lang.T("Gravando a narração, ") + (n + 1) + Lang.T(" de ") + d.Slides.Count + "…"); Deck.Slide s = d.Slides[n]; short[] v = voice == null ? null : voice(s.Note != "" ? s.Note : s.Cover || s.Part ? s.Title + (s.Lines.Count > 0 ? ". " + s.Lines[0] : "") : Told(s)); said.Add(v); any |= v != null && v.Length > 0; }
            bool done = false; try
            {
                using (Media_.Writer w = new Media_.Writer(part, wide, high, Each, any)) using (Bitmap b = new Bitmap(wide, high, PixelFormat.Format32bppRgb)) using (Graphics g = Graphics.FromImage(b)) using (Bitmap old = new Bitmap(wide, high, PixelFormat.Format32bppRgb)) using (Graphics keep = Graphics.FromImage(old))
                {
                    for (int n = 0; n < d.Slides.Count; n++)
                    {
                        if (stop != null && stop()) break; if (w.Time > Longest) { left = d.Slides.Count - n; break; } step(Lang.T("Montando o vídeo, ") + (n + 1) + Lang.T(" de ") + d.Slides.Count + "…"); Deck.Slide s = d.Slides[n]; short[] v = said[n]; double talk = v == null ? 0 : v.Length / (double)Media_.Writer.Hertz, words = Told(s).Split(' ').Length, lasts = Math.Max(3, talk > 0 ? talk + 1.1 : Math.Min(14, 1.8 + words / 2.7)), gap = s.Beats < 2 ? 0 : talk > 0 ? Math.Max(.16, Math.Min(6, talk * .82 / s.Beats)) : .22; int frames = (int)Math.Ceiling(lasts * Each), begin = (int)(.35 * Media_.Writer.Hertz), at = -begin; bool rest = false; for (int f = 0; f < frames; f++)
                        {
                            double t = f / (double)Each; bool moving = t < .5 + .7; for (int k = 1; k <= s.Beats; k++) { double q = t - .3 - (k - 1) * gap; if (q > -.04 && q < 1.3) moving = true; } if (moving) { g.ResetTransform(); g.ScaleTransform(wide / (float)Deck.Wide, wide / (float)Deck.Wide); d.Paint(g, s, delegate(int k) { return (t - .3 - (k - 1) * gap) / .6; }); if (n > 0 && t < .4) { g.ResetTransform(); using (ImageAttributes fade = new ImageAttributes()) { ColorMatrix m = new ColorMatrix(); m.Matrix33 = (float)(1 - t / .4); fade.SetColorMatrix(m); g.DrawImage(old, new Rectangle(0, 0, wide, high), 0, 0, wide, high, GraphicsUnit.Pixel, fade); } } rest = false; w.Frame(b); } else { w.Frame(rest ? null : b); rest = true; }
                            if (any) { if (at + sound <= 0) w.Sound_(null, 0, sound); else w.Sound_(v, Math.Max(0, at), sound); at += sound; }
                        }
                        keep.DrawImageUnscaled(b, 0, 0);
                    }
                    if (stop != null && stop()) return null; w.Finish();
                }
                File.Move(part, to); done = true; return to;
            }
            catch (COMException e) { throw new IOException("Windows could not write the video", e); }
            finally { if (!done) left = 0; if (!done) try { File.Delete(part); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        // ---- watching
        /// Up to twelve moments of a video on one picture, each with its time written on it. Cheaper than sending them one by one.
        internal static byte[] Moments(string file, out double seconds)
        {
            using (Media_.Reader r = new Media_.Reader(file))
            {
                seconds = r.Seconds; if (!r.Watch()) return null; int n = seconds < 8 ? 6 : 12, cols = 3, cw = 512, ch = 288; using (Bitmap all = new Bitmap(cols * cw, (n + cols - 1) / cols * ch, PixelFormat.Format24bppRgb)) using (Graphics g = Graphics.FromImage(all)) using (Font f = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.Black); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; bool any = false; for (int i = 0; i < n; i++) { double t = seconds <= 0 ? i : seconds * (i + .5) / n; using (Bitmap b = r.At(t)) { if (b == null) continue; any = true; double k = Math.Min(cw / (double)b.Width, ch / (double)b.Height); int w = (int)(b.Width * k), h = (int)(b.Height * k), x = i % cols * cw, y = i / cols * ch; g.DrawImage(b, x + (cw - w) / 2, y + (ch - h) / 2, w, h); string s = Clock(t); SizeF z = g.MeasureString(s, f); using (Brush q = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.FillRectangle(q, x, y, z.Width + 6, z.Height + 2); g.DrawString(s, f, Brushes.White, x + 3, y + 1); } }
                    if (!any) return null; using (MemoryStream m = new MemoryStream()) { all.Save(m, ImageFormat.Jpeg); return m.ToArray(); }
                }
            }
        }
        internal static string Clock(double s) { return (int)s / 60 + ":" + ((int)s % 60).ToString("00"); }
        internal static byte[] Wav(short[] s, int hz) { byte[] b = new byte[s.Length * 2]; Buffer.BlockCopy(s, 0, b, 0, b.Length); MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); w.Write(0x46464952); w.Write(36 + b.Length); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(hz); w.Write(hz * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(b.Length); w.Write(b); return m.ToArray(); }
        /// What is seen and said in a video, in words. Without an AI that sees, only what was said, when the voice package is here.
        public static string Watch(string request, string file, bool ai, Action<string> step)
        {
            double seconds; string seen = null, heard = null; short[] sound; try { byte[] p = null; if (step != null) step(Lang.T("Vendo o vídeo…")); p = Moments(file, out seconds); using (Media_.Reader r = new Media_.Reader(file)) sound = r.Listen(300); if (p != null && ai) try { seen = Ai.Look("Isto são momentos de um vídeo de " + Clock(seconds) + ", em ordem, com o tempo escrito em cada um. " + request, p); } catch (AiError e) { if (e.Code == 0 || e.Code == -1 || e.Code == 401 || e.Code == -7) throw; } } catch (COMException e) { throw new InvalidDataException("video", e); }
            bool talk = Loud(sound); if (talk) { if (step != null) step(Lang.T("Ouvindo o vídeo…")); heard = Hear(sound, ai); } string s = Lang.T("Vídeo de ") + Clock(seconds) + ".\n"; s += seen != null ? Lang.T("O que aparece: ") + seen + "\n" : ai ? Lang.T("(a IA escolhida não vê imagens)\n") : ""; s += heard != null && heard != "" ? Lang.T("O que é dito") + (sound.Length >= 300 * 16000 ? Lang.T(" nos primeiros 5 minutos") : "") + ": " + heard : talk ? Lang.T("(tem som, mas eu não consegui transcrever: isso precisa do pacote de voz ou do Google Gemini, em Ajustes, Voz e IA)") : Lang.T("(sem fala)"); return s;
        }
        static bool Loud(short[] s) { int n = 0; for (int i = 0; i + 1600 <= s.Length; i += 1600) { double e = 0; for (int k = 0; k < 1600; k++) e += (double)s[i + k] * s[i + k]; if (Math.Sqrt(e / 1600) > 160) n++; } return n > 4; }
        internal static string Hear(short[] s, bool ai)
        {
            if (ai && Ai.Google) try { return Ai.Hear(Wav(s, 16000), "audio/wav"); } catch (AiError) { } if (!Parcel.Ear) return null; System.Text.StringBuilder b = new System.Text.StringBuilder(); try { using (Hearer h = new Hearer(Parcel.Own)) { h.Final = delegate(string t) { b.Append(b.Length > 0 ? ". " : "").Append(t); }; short[] part = new short[Hearer.Slice]; for (int i = 0; i + part.Length <= s.Length; i += part.Length) { Array.Copy(s, i, part, 0, part.Length); h.Feed(part); } h.Finish(); } } catch (InvalidOperationException) { return null; } return b.ToString();
        }
    }
}
