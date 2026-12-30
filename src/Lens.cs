using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// The chip that draws the screen and the pictures it keeps. Called by the place each function has in Microsoft's own list, because declaring hundreds of them to use ten would help nobody.
    sealed class Chip_ : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Enum(IntPtr t, uint i, out IntPtr o); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Desc(IntPtr t, IntPtr d); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Make(IntPtr t, ref Texture d, IntPtr first, out IntPtr o); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Copy(IntPtr t, IntPtr to, IntPtr from); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Map_(IntPtr t, IntPtr r, uint sub, int how, uint flags, out Mapped m); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Unmap_(IntPtr t, IntPtr r, uint sub); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Read(IntPtr t, out Texture d); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Safe(IntPtr t, int on); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int State(IntPtr t);
        [StructLayout(LayoutKind.Sequential)] internal struct Texture { public int Wide, High, Mips, Array, Format, Count, Quality, Usage, Bind, Cpu, Misc; } [StructLayout(LayoutKind.Sequential)] internal struct Mapped { public IntPtr Data; public int Row, Depth; }
        [DllImport("dxgi")] static extern int CreateDXGIFactory1(ref Guid id, out IntPtr f); [DllImport("d3d11")] static extern int D3D11CreateDevice(IntPtr adapter, int kind, IntPtr module, int flags, IntPtr levels, int n, int sdk, out IntPtr device, out int level, out IntPtr context);
        internal static T At<T>(IntPtr o, int place) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), place * IntPtr.Size), typeof(T)); }
        internal static void Drop(ref IntPtr p) { if (p != IntPtr.Zero) Marshal.Release(p); p = IntPtr.Zero; }
        public IntPtr Device, Context, Output; public string Name; public long Luid; public int Vendor, Turned;
        /// The chip and the output of this screen. monitor zero: the one made by the processor, which only the tests use.
        public Chip_(IntPtr monitor)
        {
            if (monitor == IntPtr.Zero) { int l; Mf.Need(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out Device, out l, out Context), "D3D11"); Name = "WARP"; return; }
            Guid id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); IntPtr f; Mf.Need(CreateDXGIFactory1(ref id, out f), "DXGI"); IntPtr info = Marshal.AllocHGlobal(512); try
            {
                for (uint i = 0; Device == IntPtr.Zero; i++)
                {
                    IntPtr a; if (At<Enum>(f, 12)(f, i, out a) != 0) break; try { for (uint k = 0; ; k++) { IntPtr o; if (At<Enum>(a, 7)(a, k, out o) != 0) break; if (At<Desc>(o, 7)(o, info) == 0 && Marshal.ReadIntPtr(info, 88) == monitor) { Turned = Marshal.ReadInt32(info, 84); At<Desc>(a, 10)(a, info); Name = Marshal.PtrToStringUni(info); Vendor = Marshal.ReadInt32(info, 256); Luid = Marshal.ReadInt64(info, 296); int l, r = D3D11CreateDevice(a, 0, IntPtr.Zero, 0x820, IntPtr.Zero, 0, 7, out Device, out l, out Context); if (r < 0) r = D3D11CreateDevice(a, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out Device, out l, out Context); if (r < 0) Drop(ref o); Mf.Need(r, "D3D11"); Output = o; break; } Drop(ref o); } } finally { Drop(ref a); }
                }
            }
            finally { Marshal.FreeHGlobal(info); Drop(ref f); } if (Device == IntPtr.Zero) throw new TapeTrouble(Lang.T("Não encontrei a placa que desenha a tela deste jogo."));
            IntPtr m; Guid many = new Guid("9b7e4e00-342c-4106-a19f-4f2704f689f0"); if (Marshal.QueryInterface(Context, ref many, out m) == 0) { At<Safe>(m, 5)(m, 1); Drop(ref m); } // the encoder works with it at the same time as us
        }
        public IntPtr New(int w, int h, bool read) { Texture d = new Texture(); d.Wide = w; d.High = h; d.Mips = d.Array = d.Count = 1; d.Format = 87; if (read) { d.Usage = 3; d.Cpu = 0x30000; } else d.Bind = 0x28; IntPtr t; Mf.Need(At<Make>(Device, 5)(Device, ref d, IntPtr.Zero, out t), "CreateTexture2D"); return t; }
        public static Texture Size(IntPtr texture) { Texture d; At<Read>(texture, 10)(texture, out d); return d; }
        public void Paste(IntPtr to, IntPtr from) { At<Copy>(Context, 47)(Context, to, from); }
        public Mapped Open(IntPtr t, bool write) { Mapped m; Mf.Need(At<Map_>(Context, 14)(Context, t, 0, write ? 2 : 1, 0, out m), "Map"); return m; } public void Close(IntPtr t) { At<Unmap_>(Context, 15)(Context, t, 0); }
        /// Did the chip fall or leave?
        public bool Gone { get { return At<State>(Device, 39)(Device) != 0; } }
        public void Dispose() { Drop(ref Output); Drop(ref Context); Drop(ref Device); }
    }

    /// Looks at the screen through the copy that Windows itself offers, the Desktop Duplication. Nothing is put inside the game, there is no hook and no file of the game is touched: it is the way video calls show a screen.
    sealed class ScreenLens : ILens, IPicture
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Dup(IntPtr t, IntPtr device, out IntPtr d); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Next(IntPtr t, uint wait, IntPtr info, out IntPtr r); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Done(IntPtr t);
        [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr w, int how); [DllImport("kernel32", EntryPoint = "RtlMoveMemory")] static extern void Move(IntPtr to, IntPtr from, UIntPtr n); static readonly Guid Tex = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        const int Wait = unchecked((int)0x887A0027), Lost = unchecked((int)0x887A0026), Denied = unchecked((int)0x80070005), Full = unchecked((int)0x887A0022), Never = unchecked((int)0x887A0004); readonly Chip_ chip; IntPtr dup, kept, still; readonly IntPtr info = Marshal.AllocHGlobal(64); bool any; int lostAt; bool lost;
        public int Wide { get; private set; } public int High { get; private set; } public string Chip { get { return chip.Name; } } public IntPtr Device { get { return chip.Device; } } public long Luid { get { return chip.Luid; } } public int Vendor { get { return chip.Vendor; } }
        public ScreenLens(IntPtr window)
        {
            chip = new Chip_(MonitorFromWindow(window, window == IntPtr.Zero ? 1 : 2)); try { if (chip.Turned > 1) throw new TapeTrouble(Lang.T("Esta tela está girada, e ainda não sei gravar assim.")); int r = Join(); if (r < 0) throw new TapeTrouble(r == Never ? Lang.T("O Windows não deixa copiar esta tela por esta placa. Em notebooks com duas placas, escolha a placa econômica para o Box Box em Configurações do Windows, Tela, Elementos gráficos.") : r == Full ? Lang.T("Já há programas demais copiando esta tela. Feche outro gravador e tente de novo.") : Lang.T("O Windows não deixou copiar a tela agora") + " (0x" + r.ToString("X8") + ")."); for (int i = 0; i < 10 && Look(100) < 0; i++) { } if (Wide == 0) throw new TapeTrouble(Lang.T("A tela não mandou nenhuma imagem.")); } catch { Dispose(); throw; }
        }
        int Join() { Guid id = new Guid("00cddea8-939b-4b83-a340-a685226666cc"); IntPtr o; int r = Marshal.QueryInterface(chip.Output, ref id, out o); if (r < 0) return r; try { return Chip_.At<Dup>(o, 22)(o, chip.Device, out dup); } finally { Chip_.Drop(ref o); } }
        /// The game going to the whole screen, or the screen changing size, ends the copy; it begins again by itself.
        public int Look(int wait)
        {
            if (dup == IntPtr.Zero) { if (chip.Gone) throw new TapeTrouble(Lang.T("A placa de vídeo parou de responder e voltou, então a gravação terminou.")); if (!lost) { lost = true; lostAt = Environment.TickCount; } else if (unchecked(Environment.TickCount - lostAt) > 20000) throw new TapeTrouble(Lang.T("A tela deixou de ser copiada por mais de 20 segundos, então a gravação terminou.")); if (Join() < 0) { dup = IntPtr.Zero; Thread.Sleep(30); return any ? 0 : -1; } lost = false; }
            IntPtr r; int e = Chip_.At<Next>(dup, 8)(dup, (uint)wait, info, out r); if (e == Wait) return any ? 0 : -1; if (e < 0) { Chip_.Drop(ref dup); return any ? 0 : -1; }
            try
            {
                if (Marshal.ReadInt64(info) == 0 && any) return 0; /* only the mouse moved */ IntPtr t; Guid id = Tex; Mf.Need(Marshal.QueryInterface(r, ref id, out t), "Texture2D"); try { Chip_.Texture d = Chip_.Size(t); if (d.Format != 87) throw new TapeTrouble(Lang.T("Esta tela está em um formato de cor que ainda não sei gravar. Desligue o HDR para gravar.")); if (kept == IntPtr.Zero || d.Wide != Wide || d.High != High) { Chip_.Drop(ref kept); Chip_.Drop(ref still); kept = chip.New(d.Wide, d.High, false); Wide = d.Wide; High = d.High; } chip.Paste(kept, t); any = true; } finally { Chip_.Drop(ref t); }
            }
            finally { Chip_.Drop(ref r); Chip_.At<Done>(dup, 14)(dup); } return 1;
        }
        public Mf.IBuffer Buffer(bool onChip) { if (!onChip) return Pixels(chip, kept, ref still, Wide, High); Mf.IBuffer b; Guid id = Tex; Mf.MFCreateDXGISurfaceBuffer(ref id, kept, 0, false, out b); int n; if (((Mf.IFlat)b).GetContiguousLength(out n) == 0) b.SetCurrentLength(n); return b; }
        /// The picture brought to the memory of the computer, line by line because the chip leaves a gap at the end of each.
        internal static Mf.IBuffer Pixels(Chip_ chip, IntPtr from, ref IntPtr still, int wide, int high)
        {
            if (still == IntPtr.Zero) still = chip.New(wide, high, true); chip.Paste(still, from); Mf.IBuffer b; Mf.MFCreateMemoryBuffer(wide * high * 4, out b); IntPtr p; int most, now; Mf.Need(b.Lock(out p, out most, out now), "Lock"); Chip_.Mapped m = chip.Open(still, false); try { for (int y = 0; y < high; y++) Move(IntPtr.Add(p, y * wide * 4), new IntPtr(m.Data.ToInt64() + (long)y * m.Row), new UIntPtr((uint)(wide * 4))); } finally { chip.Close(still); b.Unlock(); } b.SetCurrentLength(wide * high * 4); return b;
        }
        /// A photo, without loss, exactly as it is on the screen.
        public void Photo(string file) { Mf.IBuffer b = Buffer(false); try { IntPtr p; int most, now; Mf.Need(b.Lock(out p, out most, out now), "Lock"); try { Save(p, Wide, High, file); } finally { b.Unlock(); } } finally { Mf.Free(b); } }
        internal static void Save(IntPtr p, int w, int h, string file) { Directory.CreateDirectory(Path.GetDirectoryName(file)); using (Bitmap m = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, p)) m.Save(file, ImageFormat.Png); }
        public void Dispose() { Chip_.Drop(ref kept); Chip_.Drop(ref still); Chip_.Drop(ref dup); chip.Dispose(); Marshal.FreeHGlobal(info); }
    }

    /// Sound from Windows: of one game and what it opened, of everything, or of the microphone. Always in 48000 a second and two channels, turned into that by Windows.
    sealed class SoundEar : IEar
    {
        [ComImport, Guid("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IClient { [PreserveSig] int Initialize(int share, int flags, long length, long period, ref Format f, IntPtr session); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); [PreserveSig] int Start(); [PreserveSig] int Stop(); void a9(); void a10(); [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("c8adbd64-e71e-48a0-a4de-185c395cd317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICatch { [PreserveSig] int GetBuffer(out IntPtr p, out int frames, out int flags, out long place, out long when); [PreserveSig] int ReleaseBuffer(int frames); [PreserveSig] int GetNextPacketSize(out int n); }
        [ComImport, Guid("72a22d78-cde4-431d-b8cc-843a71199b6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IGoing { [PreserveSig] int GetActivateResult(out int r, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("41d949ab-9862-444a-80f6-c261334da5eb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IDone { void ActivateCompleted(IGoing g); } [ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IAgile { }
        sealed class Bell : IDone, IAgile { public readonly ManualResetEvent Rang = new ManualResetEvent(false); public void ActivateCompleted(IGoing g) { Rang.Set(); } }
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public short Tag, Channels; public int Rate, Bytes; public short Block, Bits, More; } [StructLayout(LayoutKind.Sequential)] struct Variant { public short Kind, a, b, c; public int Size; public IntPtr Data; }
        [DllImport("mmdevapi", CharSet = CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string path, ref Guid id, ref Variant v, IDone d, out IGoing g);
        IClient client; ICatch taker; public string Problem { get; private set; } public int Parts { get { return 1; } } short[] room = new short[4800];
        /// kind: 1 the game, 2 everything, 3 the microphone, 5 everything but the game. A sound that cannot be opened never stops the picture: it says why.
        public SoundEar(int kind, int process)
        {
            try
            {
                Guid id = typeof(IClient).GUID; object o; int r; if (kind == 1 || kind == 5) { r = Of(process, kind == 5, ref id, out o); if (r < 0 || o == null) { Problem = Lang.T("Este Windows não separa o som do jogo, então o vídeo fica sem som. Dá para escolher Tudo que toca."); return; } } else { Switches.IDevice d; if (((Switches.IFinder)new Switches.Finder()).Usual(kind == 3 ? 1 : 0, 0, out d) != 0) { Problem = kind == 3 ? Lang.T("Não encontrei um microfone.") : Lang.T("Não encontrei uma saída de som."); return; } if (d.Activate(ref id, 23, IntPtr.Zero, out o) != 0) { Problem = Lang.T("O Windows não deixou ouvir."); return; } }
                client = (IClient)o; Format f = new Format(); f.Tag = 1; f.Channels = 2; f.Rate = Mixer.Rate; f.Block = 4; f.Bits = 16; f.Bytes = Mixer.Rate * 4; r = client.Initialize(0, unchecked((int)0x88000000) | (kind == 3 ? 0 : 0x20000), 2000000, 0, ref f, IntPtr.Zero); Guid t = typeof(ICatch).GUID; if (r < 0 || client.GetService(ref t, out o) != 0) { Problem = kind == 3 ? Lang.T("O Windows não deixou usar o microfone. Veja em Configurações do Windows, Privacidade.") : Lang.T("O Windows não deixou ouvir."); Dispose(); return; } taker = (ICatch)o; client.Start();
            }
            catch (COMException) { Problem = Lang.T("O Windows não deixou ouvir."); Dispose(); } catch (InvalidCastException) { Problem = Lang.T("O Windows não deixou ouvir."); Dispose(); } catch (EntryPointNotFoundException) { Problem = Lang.T("O Windows não deixou ouvir."); }
        }
        static int Of(int process, bool others, ref Guid id, out object o)
        {
            o = null; IntPtr p = Marshal.AllocHGlobal(12); try { Marshal.WriteInt32(p, 0, 1); Marshal.WriteInt32(p, 4, process); Marshal.WriteInt32(p, 8, others ? 1 : 0); /* this process and the ones it opened, or all the others */ Variant v = new Variant(); v.Kind = 65; v.Size = 12; v.Data = p; Bell b = new Bell(); IGoing g; int r = ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref id, ref v, b, out g); if (r < 0) return r; if (!b.Rang.WaitOne(3000)) { p = IntPtr.Zero; return -1; } int how; r = g.GetActivateResult(out how, out o); return r < 0 ? r : how; } finally { if (p != IntPtr.Zero) Marshal.FreeHGlobal(p); }
        }
        public void Drain(Action<int, short[], int> give)
        {
            if (taker == null) return; int n; while (true) { int r = taker.GetNextPacketSize(out n); if (r < 0) { Problem = Lang.T("O aparelho de som mudou no meio da gravação, então o resto fica sem som."); Dispose(); return; } if (n == 0) return; IntPtr p; int frames, flags; long a, b; if (taker.GetBuffer(out p, out frames, out flags, out a, out b) < 0) return; if (room.Length < frames * 2) room = new short[frames * 2]; if ((flags & 2) != 0) Array.Clear(room, 0, frames * 2); else Marshal.Copy(p, room, 0, frames * 2); taker.ReleaseBuffer(frames); give(0, room, frames * 2); }
        }
        public void Dispose() { if (client != null) client.Stop(); Mf.Free(taker); Mf.Free(client); taker = null; client = null; }
    }

    /// Everything above put together, for real use.
    sealed class Studio : IStudio
    {
        public ILens Lens(IntPtr window) { return new ScreenLens(window); } public bool Hardware(ILens l, bool hevc) { return PictureCoder.Any(((IPicture)l).Luid, hevc) || hevc && PictureCoder.Any(((IPicture)l).Luid, false); }
        public ICoder Coder(ILens l, TapePlan p) { return PictureCoder.Make(l, p, p.High > 720 || p.Fps > 30 || Hardware(l, p.Hevc)); } public ICoder Voice() { return new SoundCoder(); } public IFilm Film(string f, Mp4Kind v, Mp4Kind[] s, bool growing) { return new Mp4Film(f, v, s, growing); } public IEar Ear(int kind, int process) { return kind == Deck_.Talk ? (IEar)new CallEar(process) : new SoundEar(kind, process); } public void Photo(ILens l, string file) { ((ScreenLens)l).Photo(file); }
    }
}
