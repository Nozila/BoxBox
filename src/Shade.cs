using System;
using System.IO;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// Draws the copy of the screen again inside the chip: turned the right way, out of HDR or kept in it. Only used when the screen needs it; the ordinary one is copied as it is.
    sealed class Shade : IDisposable
    {
        public const int Plain = 0, Calm = 1, Luma = 2, Chroma = 3; static readonly string[] Names = { "Plain", "Calm", "Luma", "Chroma" };
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Program(IntPtr t, byte[] code, UIntPtr n, IntPtr link, out IntPtr o); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int View(IntPtr t, IntPtr what, byte[] desc, out IntPtr o); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Room(IntPtr t, int[] desc, IntPtr first, out IntPtr o); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Way(IntPtr t, byte[] desc, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Put(IntPtr t, int slot, int n, ref IntPtr what); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Use(IntPtr t, IntPtr program, IntPtr none, int zero); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void One(IntPtr t, IntPtr what); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Mode(IntPtr t, int how); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Draw_(IntPtr t, int n, int from); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Aim(IntPtr t, int n, ref IntPtr to, IntPtr depth); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Frame(IntPtr t, int n, float[] v); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Wash(IntPtr t, IntPtr view, float[] color); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Send(IntPtr t, IntPtr to, int sub, IntPtr box, float[] data, int row, int depth); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void State(IntPtr t, IntPtr what, IntPtr a, uint b); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void State3(IntPtr t, IntPtr what, uint a);
        readonly Chip_ chip; IntPtr cover, soft, how; readonly IntPtr[] ways = new IntPtr[4];
        static byte[] Code(string name) { using (Stream s = typeof(Shade).Assembly.GetManifestResourceStream("Shade-" + name)) { if (s == null) throw new TapeTrouble(Lang.T("Falta uma parte do programa para gravar esta tela.")); byte[] b = new byte[s.Length]; int at = 0, n; while ((n = s.Read(b, at, b.Length - at)) > 0) at += n; return b; } }
        public Shade(Chip_ c)
        {
            chip = c; try { byte[] b = Code("Cover"); Mf.Need(Chip_.At<Program>(c.Device, 12)(c.Device, b, new UIntPtr((uint)b.Length), IntPtr.Zero, out cover), "CreateVertexShader"); for (int i = 0; i < ways.Length; i++) { b = Code(Names[i]); Mf.Need(Chip_.At<Program>(c.Device, 15)(c.Device, b, new UIntPtr((uint)b.Length), IntPtr.Zero, out ways[i]), "CreatePixelShader"); }
                Mf.Need(Chip_.At<Room>(c.Device, 3)(c.Device, new int[] { 32, 0, 4, 0, 0, 0 }, IntPtr.Zero, out how), "CreateBuffer"); /* 32 bytes, for constants */ byte[] s = new byte[52]; BitConverter.GetBytes(0x15).CopyTo(s, 0); for (int i = 4; i < 16; i += 4) s[i] = 3; s[20] = 1; s[24] = 1; BitConverter.GetBytes(float.MaxValue).CopyTo(s, 48); Mf.Need(Chip_.At<Way>(c.Device, 23)(c.Device, s, out soft), "CreateSamplerState"); /* linear, and the edge repeated outside */ } catch { Dispose(); throw; }
        }
        IntPtr See(IntPtr texture) { IntPtr v; Mf.Need(Chip_.At<View>(chip.Device, 7)(chip.Device, texture, null, out v), "CreateShaderResourceView"); return v; }
        IntPtr Paper(IntPtr texture, int format) { byte[] d = new byte[20]; BitConverter.GetBytes(format).CopyTo(d, 0); d[4] = 4; IntPtr v; Mf.Need(Chip_.At<View>(chip.Device, 9)(chip.Device, texture, d, out v), "CreateRenderTargetView"); return v; } // a flat texture, first level
        /// Where each place of the screen is in the copy, for each way Windows has of turning a screen: 2 a quarter, 3 half, 4 three quarters.
        internal static float[] Turn(int turned) { switch (turned) { case 2: return new float[] { 0, 1, -1, 0, 0, 1 }; case 3: return new float[] { -1, 0, 0, -1, 1, 1 }; case 4: return new float[] { 0, -1, 1, 0, 1, 0 }; default: return new float[] { 1, 0, 0, 1, 0, 0 }; } }
        /// from: a copy of the screen. to: format says how the texture is seen, because one with two layers is painted in two times. at: x, y, width and height of the picture inside it; what is left around is painted with empty.
        public void Paint(IntPtr from, IntPtr to, int format, int way, int turned, float white, float peak, int[] at, float[] empty)
        {
            IntPtr x = chip.Context, eye = IntPtr.Zero, paper = IntPtr.Zero, none = IntPtr.Zero; try
            {
                eye = See(from); paper = Paper(to, format); float[] t = Turn(turned), all = new float[8]; t.CopyTo(all, 0); all[6] = white; all[7] = Math.Max(1.001f, peak); Chip_.At<Send>(x, 48)(x, how, 0, IntPtr.Zero, all, 0, 0);
                Chip_.At<Aim>(x, 33)(x, 1, ref paper, IntPtr.Zero); if (empty != null) Chip_.At<Wash>(x, 50)(x, paper, empty); Chip_.At<Frame>(x, 44)(x, 1, new float[] { at[0], at[1], at[2], at[3], 0, 1 }); Chip_.At<One>(x, 43)(x, IntPtr.Zero); Chip_.At<State>(x, 35)(x, IntPtr.Zero, IntPtr.Zero, 0xFFFFFFFF); Chip_.At<State3>(x, 36)(x, IntPtr.Zero, 0); Chip_.At<One>(x, 17)(x, IntPtr.Zero); Chip_.At<Mode>(x, 24)(x, 4);
                Chip_.At<Use>(x, 11)(x, cover, IntPtr.Zero, 0); Chip_.At<Put>(x, 7)(x, 0, 1, ref how); Chip_.At<Use>(x, 9)(x, ways[way], IntPtr.Zero, 0); Chip_.At<Put>(x, 16)(x, 0, 1, ref how); Chip_.At<Put>(x, 8)(x, 0, 1, ref eye); Chip_.At<Put>(x, 10)(x, 0, 1, ref soft); Chip_.At<Draw_>(x, 13)(x, 3, 0); Chip_.At<Put>(x, 8)(x, 0, 1, ref none); Chip_.At<Aim>(x, 33)(x, 1, ref none, IntPtr.Zero); // let go, so that the next one can use it the other way around
            }
            finally { Chip_.Drop(ref eye); Chip_.Drop(ref paper); }
        }
        /// The biggest place with the shape of the screen inside a picture of another shape, in even numbers because color is kept for each two.
        internal static int[] Inside(int w, int h, int wide, int high) { double k = Math.Min(wide / (double)w, high / (double)h); int a = Math.Min(wide, Math.Max(2, (int)Math.Round(w * k / 2) * 2)), b = Math.Min(high, Math.Max(2, (int)Math.Round(h * k / 2) * 2)); return new int[] { (wide - a) / 4 * 2, (high - b) / 4 * 2, a, b }; }
        public void Dispose() { Chip_.Drop(ref cover); Chip_.Drop(ref soft); Chip_.Drop(ref how); for (int i = 0; i < ways.Length; i++) { IntPtr p = ways[i]; ways[i] = IntPtr.Zero; Chip_.Drop(ref p); } }
    }
}
