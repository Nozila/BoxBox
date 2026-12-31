using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// The parts of Windows that compress pictures and sound and write the file: Media Foundation. Only what is used has a name; the rest keeps its place in the list.
    static class Mf
    {
        [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IAttr
        {
            void a0(); void a1(); void a2(); void a3(); [PreserveSig] int GetUINT32(ref Guid k, out int v); [PreserveSig] int GetUINT64(ref Guid k, out long v); void a6(); [PreserveSig] int GetGUID(ref Guid k, out Guid v); void a8(); void a9(); [PreserveSig] int GetAllocatedString(ref Guid k, [MarshalAs(UnmanagedType.LPWStr)] out string s, out int n); void a11(); [PreserveSig] int GetBlob(ref Guid k, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] b, int n, out int had); void a13(); void a14(); void a15(); void a16(); void a17();
            void SetUINT32(ref Guid k, int v); void SetUINT64(ref Guid k, long v); void a20(); void SetGUID(ref Guid k, ref Guid v); void a22(); void SetBlob(ref Guid k, byte[] b, int n); void SetUnknown(ref Guid k, [MarshalAs(UnmanagedType.IUnknown)] object o); void a25(); void a26(); void a27(); void a28(); void CopyAllItems(IAttr to);
        }
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IType { }
        [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IBuffer { [PreserveSig] int Lock(out IntPtr p, out int most, out int now); [PreserveSig] int Unlock(); [PreserveSig] int GetCurrentLength(out int n); [PreserveSig] int SetCurrentLength(int n); [PreserveSig] int GetMaxLength(out int n); }
        [ComImport, Guid("7dc9d5f9-9ed9-44ec-9bbf-0600bb589fbb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IFlat { void a0(); void a1(); void a2(); void a3(); [PreserveSig] int GetContiguousLength(out int n); }
        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface ISample
        {
            void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void a20(); void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29();
            void GetSampleFlags(out int f); void SetSampleFlags(int f); [PreserveSig] int GetSampleTime(out long t); void SetSampleTime(long t); [PreserveSig] int GetSampleDuration(out long t); void SetSampleDuration(long t); void GetBufferCount(out int n); void GetBufferByIndex(int i, out IBuffer b); void ConvertToContiguousBuffer(out IBuffer b); void AddBuffer(IBuffer b);
        }
        [StructLayout(LayoutKind.Sequential)] internal struct OutInfo { public int Flags, Size, Align; } [StructLayout(LayoutKind.Sequential)] internal struct OutData { public int Stream; public IntPtr Sample; public int Status; public IntPtr Events; }
        [ComImport, Guid("bf94c121-5b05-4e6f-8000-ba598961414d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface ITransform
        {
            void a0(); void a1(); void a2(); void a3(); [PreserveSig] int GetOutputStreamInfo(int id, out OutInfo i); [PreserveSig] int GetAttributes(out IAttr a); void a6(); void a7(); void a8(); void a9(); [PreserveSig] int GetInputAvailableType(int id, int i, out IType t); [PreserveSig] int GetOutputAvailableType(int id, int i, out IType t); [PreserveSig] int SetInputType(int id, IType t, int flags); [PreserveSig] int SetOutputType(int id, IType t, int flags); void a14(); [PreserveSig] int GetOutputCurrentType(int id, out IType t); void a16(); void a17(); void a18(); void a19();
            [PreserveSig] int ProcessMessage(int what, IntPtr with); [PreserveSig] int ProcessInput(int id, ISample s, int flags); [PreserveSig] int ProcessOutput(int flags, int n, ref OutData d, out int status);
        }
        [ComImport, Guid("2cd0bd52-bcd5-4b89-b62c-eadc0c031e7d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IEvents { [PreserveSig] int GetEvent(int flags, out IEvent e); }
        [ComImport, Guid("df598932-f10c-4e39-bba2-c308f101daa3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IEvent
        {
            void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void a20(); void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); [PreserveSig] int GetKind(out int kind); void b1(); [PreserveSig] int GetStatus(out int r);
        }
        [ComImport, Guid("7fee9e9a-4a89-47a6-899c-b6a53a70fb67"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IActivate
        {
            void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void a20(); void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); [PreserveSig] int ActivateObject(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int ShutdownObject();
        }
        [ComImport, Guid("901db4c7-31ce-41a2-85dc-8fa0bf41b8da"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface ICodec { void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); [PreserveSig] int SetValue(ref Guid k, [In, MarshalAs(UnmanagedType.Struct)] ref object v); }
        [StructLayout(LayoutKind.Sequential)] internal struct Spot { public int Left, Top, Right, Bottom; } [ComImport, Guid("a3f675d5-6119-4f7f-a100-1d8b280f0efb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IPlace { [PreserveSig] int SetBorderColor(ref int color); [PreserveSig] int SetSourceRectangle(IntPtr r); [PreserveSig] int SetDestinationRectangle(ref Spot r); }
        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IWriter { void AddStream(IType t, out int i); void SetInputMediaType(int i, IType t, IAttr a); void BeginWriting(); void WriteSample(int i, ISample s); void a4(); void a5(); void a6(); void a7(); [PreserveSig] int End(); }
        [ComImport, Guid("eb533d5d-2db6-40f8-97a9-494692014f07"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IManager { void a0(); void a1(); void a2(); void a3(); void ResetDevice(IntPtr device, int token); }
        [DllImport("mfplat")] static extern int MFStartup(int version, int flags); [DllImport("mfplat", PreserveSig = false)] internal static extern void MFCreateMediaType(out IType t); [DllImport("mfplat", PreserveSig = false)] internal static extern void MFCreateAttributes(out IAttr a, int n); [DllImport("mfplat", PreserveSig = false)] internal static extern void MFCreateSample(out ISample s); [DllImport("mfplat", PreserveSig = false)] internal static extern void MFCreateMemoryBuffer(int n, out IBuffer b); [DllImport("mfplat", PreserveSig = false)] internal static extern void MFCreateDXGIDeviceManager(out int token, out IManager m); [DllImport("mfplat", PreserveSig = false)] internal static extern void MFCreateDXGISurfaceBuffer(ref Guid id, IntPtr texture, int sub, bool bottomUp, out IBuffer b);
        [DllImport("mfreadwrite", CharSet = CharSet.Unicode, PreserveSig = false)] internal static extern void MFCreateSinkWriterFromURL(string file, IntPtr stream, IAttr a, out IWriter w);
        [StructLayout(LayoutKind.Sequential)] internal struct Kind { public Guid Major, Sub; } [DllImport("mfplat")] internal static extern int MFTEnum2(Guid category, int flags, IntPtr input, ref Kind output, IAttr a, out IntPtr list, out int n); [DllImport("mfplat")] internal static extern int MFTEnumEx(Guid category, int flags, ref Kind input, IntPtr output, out IntPtr list, out int n);
        internal static Guid G(string s) { return new Guid(s); } internal static Guid Four(string s) { return new Guid(s[0] | s[1] << 8 | s[2] << 16 | s[3] << 24, 0, 16, 128, 0, 0, 170, 0, 56, 155, 113); } internal static Guid Wave(int n) { return new Guid(n, 0, 16, 128, 0, 0, 170, 0, 56, 155, 113); }
        internal static readonly Guid Major = G("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = G("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), Rate = G("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Interlace = G("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), Size = G("1652c33d-d6b2-4012-b834-72030849a37d"), Fps = G("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), Aspect = G("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), Stride = G("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"), Profile = G("ad76a80b-2d5c-4e0b-b375-64e520137036"), Spacing = G("c16eb52b-73a1-476f-8d62-839d6a020652"), Whole = G("c9173739-5e56-461c-b713-46fb995cb95f"), Range = G("c21b8ee5-b956-4071-8daf-325edf5cab11"), Matrix = G("3e23d450-2c75-4d25-a00e-b91670d12327"), Primaries = G("dbfbe4d7-0740-4ee0-8192-850ab0e21935"), Transfer = G("5fb0fce9-be5c-4935-a811-ec838f8eed93"),
            Channels = G("37e48bf5-645e-4c5b-89de-ada9e29b696a"), PerSecond = G("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), Bytes = G("1aab75c8-cfef-451c-ab95-ac034b8e1731"), Block = G("322de230-9eeb-43bd-ab7a-ff412251541d"), Bits = G("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), Payload = G("bfbabe79-7434-4d1c-94f0-72a3b9e17188"), Level = G("7632f0e6-9538-4d61-acda-ea29c8c14456"),
            Video = G("73646976-0000-0010-8000-00aa00389b71"), Audio = G("73647561-0000-0010-8000-00aa00389b71"), Clean = G("9cdf01d8-a0f0-43ba-b077-eaa06cbd728a"), Decode = G("73a954d4-09e2-4861-befc-94bd97c08e6e"), Async = G("f81a699a-649a-497d-8c73-29f8fed6ad7a"), Unlock = G("e5666d6b-3422-4eb6-a421-da7db1f8e207"), Friendly = G("314ffbae-5b41-4c95-9c19-4e7d586face3"), Luid = G("1d39518c-e220-4da8-a07f-ba172552d6b1"), Encoders = G("f79eac7d-e545-4387-bdee-d647d7bde42a"), Container = G("150ff23f-4abc-478b-ac4f-e1916fba1cca"), Mp4 = G("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a"), Parts = G("9ba876f1-419f-4b77-a1e0-35959d9d4004"), Calm = G("08b845d8-2b74-4afe-9d53-be16d2d5ae4f"), Sequence = G("3c036de7-3ad0-4c9e-9216-ee6d6ac21cb3"), Quick = G("9c27891a-ed7a-40e1-88e8-b22727a024ee"), Decoders = G("d6c02d4b-6833-45b4-971a-05a4b04bab91");
        static bool ready; internal static void Start() { lock (typeof(Mf)) { if (ready) return; Need(MFStartup(0x20070, 1), "MFStartup"); ready = true; } }
        internal static void Need(int r, string what) { if (r < 0) throw new TapeTrouble(Lang.T("O Windows não deixou gravar. ") + what + " (0x" + r.ToString("X8") + ")."); }
        internal static void Put(object o, Guid k, int v) { ((IAttr)o).SetUINT32(ref k, v); } internal static void Put(object o, Guid k, int a, int b) { ((IAttr)o).SetUINT64(ref k, (long)a << 32 | (uint)b); } internal static void Put(object o, Guid k, Guid v) { ((IAttr)o).SetGUID(ref k, ref v); }
        internal static int Of(object o, Guid k, int none) { int v; return ((IAttr)o).GetUINT32(ref k, out v) == 0 ? v : none; }
        internal static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }
        internal static IType Picture(Guid sub, int w, int h, int fps) { IType t; MFCreateMediaType(out t); Put(t, Major, Video); Put(t, Sub, sub); Put(t, Size, w, h); Put(t, Fps, fps, 1); Put(t, Aspect, 1, 1); Put(t, Interlace, 2); return t; }
        internal static IType Pcm() { IType t; MFCreateMediaType(out t); Put(t, Major, Audio); Put(t, Sub, Wave(1)); Put(t, Channels, 2); Put(t, PerSecond, Mixer.Rate); Put(t, Bits, 16); Put(t, Block, 4); Put(t, Bytes, Mixer.Rate * 4); Put(t, Whole, 1); return t; }
        internal static ISample Wrap(byte[] b, long at, long lasts) { IBuffer m; MFCreateMemoryBuffer(b.Length, out m); IntPtr p; int most, now; Need(m.Lock(out p, out most, out now), "Lock"); Marshal.Copy(b, 0, p, b.Length); m.Unlock(); m.SetCurrentLength(b.Length); return Wrap(m, at, lasts); }
        /// The sample keeps the buffer; ours is let go at once, or the memory of the chip would fill until the collector came.
        internal static ISample Wrap(IBuffer m, long at, long lasts) { ISample s; MFCreateSample(out s); s.AddBuffer(m); Free(m); s.SetSampleTime(at); s.SetSampleDuration(lasts); return s; }
        internal static byte[] Unwrap(ISample s) { IBuffer b; s.ConvertToContiguousBuffer(out b); try { IntPtr p; int most, now; Need(b.Lock(out p, out most, out now), "Lock"); byte[] r = new byte[now]; Marshal.Copy(p, r, 0, now); b.Unlock(); return r; } finally { Free(b); } }
        /// H.264 marks a picture that needs no other with this kind of piece. Used when the encoder does not say it.
        internal static bool Fresh(byte[] b, int codec) { if (codec == 2) { try { foreach (int[] o in Mp4Speech.Obus(b)) if (o[0] == 1) return true; } catch (System.IO.InvalidDataException) { } return false; } bool hevc = codec == 1; for (int i = 0; i + 4 < b.Length && i < 4096; i++) if (b[i] == 0 && b[i + 1] == 0 && b[i + 2] == 1) { int k = hevc ? b[i + 3] >> 1 & 63 : b[i + 3] & 31; if (hevc ? k >= 16 && k <= 21 : k == 5) return true; if (hevc ? k < 10 : k == 1) return false; } return false; }
    }

    /// One step of the line: something goes in, something else comes out. The ones made by the processor answer at once; the ones made by a chip answer when they can.
    sealed class Pass : IDisposable
    {
        const int More = unchecked((int)0xC00D6D72), Changed = unchecked((int)0xC00D6D61), Busy = unchecked((int)0xC00D36B5), Quiet = unchecked((int)0xC00D3E80); public readonly Mf.ITransform T; readonly Mf.IEvents events; readonly Mf.IActivate from; int wanted, ready; bool drained; public readonly string Name; public Guid Want; /* the only colors that serve; empty takes the first it offers */ public bool Unfit;
        public Pass(object o, Mf.IActivate from) { T = (Mf.ITransform)o; this.from = from; Mf.IAttr a; if (T.GetAttributes(out a) == 0 && a != null) { if (Mf.Of(a, Mf.Async, 0) == 1) { Mf.Put(a, Mf.Unlock, 1); events = (Mf.IEvents)o; } Mf.Free(a); } if (from != null) { string s; int n; Guid k = Mf.Friendly; if (((Mf.IAttr)from).GetAllocatedString(ref k, out s, out n) == 0) Name = s; } }
        public static Pass Of(string id) { return new Pass(Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id))), null); }
        public void Begin() { T.ProcessMessage(0x10000000, IntPtr.Zero); T.ProcessMessage(0x10000003, IntPtr.Zero); } // begin streaming, start of stream
        /// Chooses, among what it offers, the colors asked in Want.
        public bool Shape() { for (int i = 0; i < 32; i++) { Mf.IType t; if (T.GetOutputAvailableType(0, i, out t) != 0 || t == null) return false; try { Guid k = Mf.Sub, g; if (((Mf.IAttr)t).GetGUID(ref k, out g) == 0 && g == Want) return T.SetOutputType(0, t, 0) == 0; } finally { Mf.Free(t); } } return false; }
        /// Reads what the chip has said. False when it has nothing to say.
        bool Hear() { Mf.IEvent e; int r = events.GetEvent(1, out e); if (r == Quiet) return false; Mf.Need(r, "GetEvent"); try { int kind, bad; e.GetKind(out kind); if (e.GetStatus(out bad) == 0) Mf.Need(bad, Name); if (kind == 601) wanted++; else if (kind == 602) ready++; else if (kind == 603) drained = true; } finally { Mf.Free(e); } return true; }
        /// Answers false when the chip was too busy to take it.
        public bool Feed(Mf.ISample s, Action<Mf.ISample> give, int patience)
        {
            if (events == null) { int r = T.ProcessInput(0, s, 0); if (r == Busy) { while (Out(give)) { } r = T.ProcessInput(0, s, 0); } Mf.Need(r, "ProcessInput"); while (Out(give)) { } return true; }
            int from = Environment.TickCount; while (true) { while (Hear()) { } while (ready > 0) { ready--; Out(give); } if (wanted > 0) break; if (unchecked(Environment.TickCount - from) > patience) return false; Thread.Sleep(1); } wanted--; Mf.Need(T.ProcessInput(0, s, 0), "ProcessInput"); while (Hear()) { } while (ready > 0) { ready--; Out(give); } return true;
        }
        bool Out(Action<Mf.ISample> give)
        {
            Mf.OutInfo i; Mf.Need(T.GetOutputStreamInfo(0, out i), "GetOutputStreamInfo"); bool own = (i.Flags & 0x300) != 0; Mf.OutData d = new Mf.OutData(); Mf.ISample mine = null; int status; if (!own) { Mf.IBuffer b; Mf.MFCreateMemoryBuffer(Math.Max(1024, i.Size), out b); mine = Mf.Wrap(b, 0, 0); d.Sample = Marshal.GetComInterfaceForObject(mine, typeof(Mf.ISample)); }
            int r = T.ProcessOutput(0, 1, ref d, out status); if (d.Events != IntPtr.Zero) Marshal.Release(d.Events); Mf.ISample got = mine; if (d.Sample != IntPtr.Zero) { if (own) got = (Mf.ISample)Marshal.GetObjectForIUnknown(d.Sample); Marshal.Release(d.Sample); }
            try { if (r == More) return false; if (r == Changed) { if (Want != Guid.Empty) { if (!Shape()) { Unfit = true; Mf.Need(r, "SetOutputType"); } return true; } Mf.IType t; Mf.Need(T.GetOutputAvailableType(0, 0, out t), "GetOutputAvailableType"); Mf.Need(T.SetOutputType(0, t, 0), "SetOutputType"); Mf.Free(t); return true; } Mf.Need(r, "ProcessOutput"); if (got != null) give(got); return true; } finally { Mf.Free(got); }
        }
        public void End(Action<Mf.ISample> give) { T.ProcessMessage(0x10000002, IntPtr.Zero); T.ProcessMessage(1, IntPtr.Zero); if (events == null) { while (Out(give)) { } return; } int from = Environment.TickCount; while (!drained && unchecked(Environment.TickCount - from) < 2000) { if (!Hear()) Thread.Sleep(1); while (ready > 0) { ready--; Out(give); } } }
        public void Dispose() { T.ProcessMessage(0, IntPtr.Zero); if (from != null) from.ShutdownObject(); Mf.Free(T); Mf.Free(from); }
    }

    /// A picture that is in the memory of the chip or, without one, in the memory of the computer.
    interface IPicture { IntPtr Device { get; } /* the chip, zero without one */ long Luid { get; } Mf.IBuffer Buffer(bool chip); /* in HDR, ten bits, in the size of the video */ Mf.IBuffer Ten(int wide, int high); double[] Screen { get; } }

    /// Colors to the ones videos use, in the size of the video, and then compressed. The chip does both without the picture ever leaving its memory; the processor does it when there is no chip for this.
    sealed class PictureCoder : ICoder
    {
        readonly ILens lens; readonly TapePlan plan; readonly Pass press; Pass turn; int wide, high; object manager; bool chip; public string Name { get; private set; } public bool Hardware { get { return chip; } } public int Refused;
        PictureCoder(ILens l, TapePlan p, Pass c, object m, string name) { lens = l; plan = p; press = c; manager = m; chip = m != null; Name = name; Turn(); press.Begin(); }
        static readonly Guid Nv12 = Mf.Four("NV12"), P010 = Mf.Four("P010"), Rgb = Mf.Wave(22), Transform_ = new Guid("bf94c121-5b05-4e6f-8000-ba598961414d");
        /// The encoders of the very chip that draws the screen, so that nothing is copied from one chip to another.
        static readonly string[] Four_ = { "H264", "HEVC", "AV01" };
        static List<Mf.IActivate> Chips(long luid, int codec)
        {
            Mf.Start(); List<Mf.IActivate> l = new List<Mf.IActivate>(); Mf.IAttr a; Mf.MFCreateAttributes(out a, 1); Guid k = Mf.Luid; a.SetBlob(ref k, BitConverter.GetBytes(luid), 8); Mf.Kind o = new Mf.Kind(); o.Major = Mf.Video; o.Sub = Mf.Four(Four_[codec]); IntPtr list; int n; int r = Mf.MFTEnum2(Mf.Encoders, 4 | 0x40, IntPtr.Zero, ref o, a, out list, out n); Mf.Free(a); if (r != 0 || list == IntPtr.Zero) return l; // hardware, the best first
            for (int i = 0; i < n; i++) { IntPtr p = Marshal.ReadIntPtr(list, i * IntPtr.Size); l.Add((Mf.IActivate)Marshal.GetObjectForIUnknown(p)); Marshal.Release(p); } Marshal.FreeCoTaskMem(list); return l;
        }
        public static bool Any(long luid, int codec) { List<Mf.IActivate> l = Chips(luid, codec); foreach (Mf.IActivate a in l) Mf.Free(a); return l.Count > 0; }
        public static PictureCoder Make(ILens lens, TapePlan p, bool chip)
        {
            Mf.Start(); IPicture at = (IPicture)lens; if (chip && at.Device != IntPtr.Zero) foreach (TapePlan way in p.Ways()) foreach (Mf.IActivate a in Chips(at.Luid, way.Codec))
            {
                object o; Guid id = Transform_; if (a.ActivateObject(ref id, out o) != 0) { Mf.Free(a); continue; } Pass c = null; Mf.IManager m = null; try { c = new Pass(o, a); int token; Mf.MFCreateDXGIDeviceManager(out token, out m); m.ResetDevice(at.Device, token); IntPtr u = Marshal.GetIUnknownForObject(m); int r = c.T.ProcessMessage(2, u); Marshal.Release(u); Mf.Need(r, "D3D11"); Set(c, way); p.Take(way); return new PictureCoder(lens, p, c, m, c.Name ?? Lang.T("Placa de vídeo")); } catch (TapeTrouble) { } catch (COMException) { } catch (InvalidCastException) { } if (c != null) c.Dispose(); Mf.Free(m); // this one does not do it: the next
            }
            Pass soft = Pass.Of("6ca50344-051a-4ded-9779-a43305165e35"); p.Codec = 0; p.Hdr = false; Set(soft, p); return new PictureCoder(lens, p, soft, null, Lang.T("Processador"));
        }
        static void Set(Pass c, TapePlan p)
        {
            Mf.IType o = Mf.Picture(Mf.Four(Four_[p.Codec]), p.Wide, p.High, p.Fps); Mf.Put(o, Mf.Rate, p.Bitrate); if (p.Codec == 0) Mf.Put(o, Mf.Profile, 100); else if (p.Hdr) Mf.Put(o, Mf.Profile, 2); /* Main 10 in HEVC, and Main with ten bits in AV1 */ Mf.Put(o, Mf.Spacing, p.Fps * 2); Colors(o, p.Hdr); Mf.ICodec k = c.T as Mf.ICodec; if (k != null) { Tell(k, "1c0608e9-370c-4710-8a58-cb6181c42423", 1u); Tell(k, "f7222374-2144-4815-b550-a37f8e12ee52", (uint)p.Bitrate); Tell(k, "9651eae4-39b9-4ebf-85ef-d7f444ec7465", (uint)(p.Bitrate * 1.5)); Tell(k, "95f31b26-95a4-41aa-9303-246a7fc6eef1", (uint)(p.Fps * 2)); Tell(k, "8d390aac-dc5c-4200-b57f-814d04babab2", 0u); } // changing rate with a ceiling, a whole picture each two seconds, and no picture that depends on a later one
            Mf.Need(c.T.SetOutputType(0, o, 0), "SetOutputType"); Mf.Free(o); Mf.IType i = Mf.Picture(p.Hdr ? P010 : Nv12, p.Wide, p.High, p.Fps); Colors(i, p.Hdr); Mf.Need(c.T.SetInputType(0, i, 0), "SetInputType"); Mf.Free(i);
        }
        static void Colors(Mf.IType t, bool hdr) { Mf.Put(t, Mf.Matrix, hdr ? 4 : 1); Mf.Put(t, Mf.Primaries, hdr ? 9 : 2); Mf.Put(t, Mf.Transfer, hdr ? 15 : 5); Mf.Put(t, Mf.Range, 2); } // BT.709, 16 to 235: what every player expects; in HDR, BT.2020 with the curve of ST 2084
        static void Tell(Mf.ICodec k, string id, object v) { Guid g = new Guid(id); k.SetValue(ref g, ref v); } // an encoder without one of these keeps its own way
        /// The screen can change size in the middle; the video keeps the one it started with, and a screen of another shape goes in the middle of it, with black around instead of stretched.
        void Turn()
        {
            if (plan.Hdr || turn != null && wide == lens.Wide && high == lens.High) return; if (turn != null) turn.Dispose(); wide = lens.Wide; high = lens.High; turn = Pass.Of("88753b26-5b24-49bd-b2e7-0c445c78c982"); if (chip) { IntPtr u = Marshal.GetIUnknownForObject(manager); int r = turn.T.ProcessMessage(2, u); Marshal.Release(u); Mf.Need(r, "D3D11"); }
            Mf.IType i = Mf.Picture(Rgb, wide, high, plan.Fps); if (!chip) Mf.Put(i, Mf.Stride, wide * 4); Mf.Put(i, Mf.Range, 1); Mf.Need(turn.T.SetInputType(0, i, 0), "SetInputType"); Mf.Free(i); Mf.IType o = Mf.Picture(Nv12, plan.Wide, plan.High, plan.Fps); Colors(o, false); Mf.Need(turn.T.SetOutputType(0, o, 0), "SetOutputType"); Mf.Free(o); Mf.IPlace at = turn.T as Mf.IPlace; if (at != null) { int[] r = Shade.Inside(wide, high, plan.Wide, plan.High); Mf.Spot s = new Mf.Spot(); s.Left = r[0]; s.Top = r[1]; s.Right = r[0] + r[2]; s.Bottom = r[1] + r[3]; int black = unchecked((int)0xFF000000); at.SetBorderColor(ref black); at.SetDestinationRectangle(ref s); } turn.Begin();
        }
        /// What the file has to know. The headers may not be there before the first picture; then they are taken from inside it.
        public Mp4Kind Type { get { Mp4Kind k = new Mp4Kind(); k.Codec = plan.Codec == 2 ? "av01" : plan.Codec == 1 ? "hvc1" : "avc1"; k.Hdr = plan.Hdr; k.Screen = plan.Hdr ? ((IPicture)lens).Screen : null; k.Name = Lang.T("Imagem"); k.Wide = plan.Wide; k.High = plan.High; k.Fps = plan.Fps; Mf.IType t; if (press.T.GetOutputCurrentType(0, out t) == 0 && t != null) try { byte[] b = new byte[4096]; int had; Guid g = Mf.Sequence; if (((Mf.IAttr)t).GetBlob(ref g, b, b.Length, out had) == 0 && had > 0) { Array.Resize(ref b, had); k.Setup = b; } } finally { Mf.Free(t); } return k; } }
        public void Press(byte[] none, long at, long lasts, Action<Packet> give)
        {
            if (plan.Hdr) { Mf.ISample h = Mf.Wrap(((IPicture)lens).Ten(plan.Wide, plan.High), at, lasts); try { if (!press.Feed(h, delegate(Mf.ISample p) { give(Pack(p, plan.Codec)); }, 100)) Refused++; } finally { Mf.Free(h); } return; } Turn(); Mf.ISample s = Mf.Wrap(((IPicture)lens).Buffer(chip), at, lasts); try { turn.Feed(s, delegate(Mf.ISample n) { n.SetSampleTime(at); n.SetSampleDuration(lasts); if (!press.Feed(n, delegate(Mf.ISample p) { give(Pack(p, plan.Codec)); }, 100)) Refused++; }, 100); } finally { Mf.Free(s); }
        }
        internal static Packet Pack(Mf.ISample s, int codec) { Packet p = new Packet(); long t; s.GetSampleTime(out t); p.At = t; s.GetSampleDuration(out t); p.For = t; Guid d = Mf.Decode; if (((Mf.IAttr)s).GetUINT64(ref d, out t) == 0) p.Decode = t; p.Data = Mf.Unwrap(s); int c = Mf.Of(s, Mf.Clean, -1); p.Key = c >= 0 ? c == 1 : Mf.Fresh(p.Data, codec); return p; }
        public void End(Action<Packet> give) { press.End(delegate(Mf.ISample p) { give(Pack(p, plan.Codec)); }); }
        public void Dispose() { if (turn != null) turn.Dispose(); press.Dispose(); Mf.Free(manager); }
    }

    /// The sound, always by the processor: it costs almost nothing.
    sealed class SoundCoder : ICoder
    {
        readonly Pass p; public string Name { get { return "AAC"; } } public bool Hardware { get { return false; } }
        public SoundCoder() { Mf.Start(); p = Pass.Of("93af0c51-2275-45d2-a35b-f2ba21caed00"); Mf.IType i = Mf.Pcm(), o; Mf.Need(p.T.SetInputType(0, i, 0), "AAC"); Mf.Free(i); Mf.MFCreateMediaType(out o); Mf.Put(o, Mf.Major, Mf.Audio); Mf.Put(o, Mf.Sub, Mf.Wave(0x1610)); Mf.Put(o, Mf.Bits, 16); Mf.Put(o, Mf.PerSecond, Mixer.Rate); Mf.Put(o, Mf.Channels, 2); Mf.Put(o, Mf.Bytes, 24000); Mf.Put(o, Mf.Payload, 0); Mf.Put(o, Mf.Level, 0x29); Mf.Need(p.T.SetOutputType(0, o, 0), "AAC"); Mf.Free(o); p.Begin(); }
        public Mp4Kind Type { get { return Mp4Kind.Aac(Lang.T("Som")); } }
        static Packet Pack(Mf.ISample s) { Packet k = PictureCoder.Pack(s, 0); k.Sound = k.Key = true; k.Decode = long.MinValue; return k; }
        public void Press(byte[] pcm, long at, long lasts, Action<Packet> give) { Mf.ISample s = Mf.Wrap(pcm, at, lasts); try { p.Feed(s, delegate(Mf.ISample o) { give(Pack(o)); }, 100); } finally { Mf.Free(s); } }
        public void End(Action<Packet> give) { p.End(delegate(Mf.ISample o) { give(Pack(o)); }); } public void Dispose() { p.Dispose(); }
        /// A piece of quiet as this encoder writes it, to fill where a video has no sound. null when it cannot be made.
        public static byte[] Quiet() { byte[] last = null; try { using (SoundCoder c = new SoundCoder()) for (int i = 0; i < 8; i++) c.Press(new byte[Mixer.Frame * 4], i * 213333L, 213333, delegate(Packet p) { last = p.Data; }); } catch (TapeTrouble) { } catch (COMException) { } return last; }
    }

    /// The MP4 of Windows, for the cameras, which already come compressed. growing: made of parts that stand alone, so that a power cut takes only the last seconds. The recorder of games has its own, in Mp4.cs.
    sealed class FilmFile : IFilm
    {
        Mf.IWriter w; readonly int video, sound = -1; long bytes; SafeFilm safe; IntPtr way; readonly object gate = new object();
        /// secret: what is written never touches the disk open.
        public FilmFile(string file, object v, object s, bool growing, bool secret = false)
        {
            Mf.Start(); if (secret) try { safe = SafeFilm.Make(file); way = Lent_.Bytes(safe); } catch (System.IO.IOException) { Dispose(); throw; } Mf.IAttr a; Mf.MFCreateAttributes(out a, 2); Mf.Put(a, Mf.Container, growing ? Mf.Parts : Mf.Mp4); Mf.Put(a, Mf.Calm, 1); try { Mf.MFCreateSinkWriterFromURL(secret ? null : file, way, a, out w); w.AddStream((Mf.IType)v, out video); w.SetInputMediaType(video, (Mf.IType)v, null); if (s != null) { w.AddStream((Mf.IType)s, out sound); w.SetInputMediaType(sound, (Mf.IType)s, null); } w.BeginWriting(); } catch (COMException e) { Dispose(); throw new TapeTrouble(Lang.T("Não consegui criar o vídeo: ") + e.Message); } finally { Mf.Free(a); }
        }
        public long Bytes { get { return Interlocked.Read(ref bytes); } }
        public void Write(Packet p) { lock (gate) { if (w == null || p.Sound && sound < 0) return; byte[] b = p.Bytes(); Mf.ISample s = Mf.Wrap(b, p.At, p.For); try { if (p.Key) Mf.Put(s, Mf.Clean, 1); if (p.Decode >= 0) { Guid k = Mf.Decode; ((Mf.IAttr)s).SetUINT64(ref k, p.Decode); } w.WriteSample(p.Sound ? sound : video, s); Interlocked.Add(ref bytes, b.Length); } finally { Mf.Free(s); } } }
        public void Close() { lock (gate) if (w != null) Mf.Need(w.End(), Lang.T("O vídeo não fechou")); }
        public void Dispose() { lock (gate) { Mf.Free(w); w = null; if (way != IntPtr.Zero) { Marshal.Release(way); way = IntPtr.Zero; } if (safe != null) { SafeFilm s = safe; safe = null; s.Dispose(); } } }
    }
}
