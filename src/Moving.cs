using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace BoxBox
{
    /// A screen that moves all over, as video. Every picture depends on the ones before it, so the page has to receive them all, and Fresh starts again from a whole one.
    interface IMover : IDisposable { int Wide { get; } int High { get; } /* null: this picture gave nothing to send */ byte[] Next(IntPtr bits, int stride, int width, int height, out bool whole); void Fresh(); /* bits a second */ void Rate(int bits); }

    static partial class Media_
    {
        [ComImport, Guid("bf94c121-5b05-4e6f-8000-ba598961414d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ITransform { void a0(); void a1(); void a2(); void a3(); void GetOutputStreamInfo(int id, out Room r); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void SetInputType(int id, IType t, int how); void SetOutputType(int id, IType t, int how); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void ProcessMessage(int what, IntPtr p); void ProcessInput(int id, ISample s, int how); [PreserveSig] int ProcessOutput(int how, int n, ref Out_ o, out int status); }
        [ComImport, Guid("901db4c7-31ce-41a2-85dc-8fa0bf41b8da"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICodec { [PreserveSig] int a0(ref Guid k); [PreserveSig] int a1(ref Guid k); void a2(); void a3(); void a4(); void a5(); [PreserveSig] int SetValue(ref Guid k, [In, MarshalAs(UnmanagedType.Struct)] ref object v); }
        [StructLayout(LayoutKind.Sequential)] struct Room { public int Flags, Size, Alignment; } [StructLayout(LayoutKind.Sequential)] struct Out_ { public int Id; public IntPtr Sample; public int Status; public IntPtr Events; }
        static Guid quick = G("9c27891a-ed7a-40e1-88e8-b22727a024ee"), mode = G("1c0608e9-370c-4710-8a58-cb6181c42423"), mean = G("f7222374-2144-4815-b550-a37f8e12ee52"), again = G("398c1b98-8353-475a-9ef2-8f265d260345"), group = G("95f31b26-95a4-41aa-9303-246a7fc6eef1"), speed = G("98332df8-03cd-476b-89fa-3f9e442dec9f"), profile = G("ad76a80b-2d5c-4e0b-b375-64e520137036");

        /// H.264 by the encoder that comes with Windows, asked by its name: it is the one that works on the processor, so the graphics card of a game is never touched. Baseline and one picture out for each one in, which is what the page can show without waiting.
        public sealed class Mover : IMover
        {
            static readonly Guid name = new Guid("6ca50344-051a-4ded-9779-a43305165e35"); ITransform t; ICodec c; bool on; readonly int wide, high, hands; readonly int[] page; readonly byte[] yuv; byte[] seen = new byte[0]; long turn; int room; bool whole = true; public int Wide { get { return wide; } } public int High { get { return high; } }
            /// null when Windows does not have it, like in the N editions without the media pack.
            public static Mover Make(int wide, int high, int bits) { try { return new Mover(wide & ~1, high & ~1, bits); } catch (COMException) { } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (InvalidCastException) { } catch (ArgumentException) { } catch (UnauthorizedAccessException) { } catch (NotImplementedException) { } return null; }
            Mover(int w, int h, int bits)
            {
                wide = w; high = h; hands = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)); page = new int[w * h]; yuv = new byte[w * h * 3 / 2]; Begin(); on = true; try
                {
                    t = (ITransform)Activator.CreateInstance(System.Type.GetTypeFromCLSID(name, true)); c = t as ICodec; Set(quick, true); Set(mode, 0u); Set(mean, (uint)bits); Set(group, 6000u); Set(speed, 0u); IType o = Picture(0x34363248, w, h, 30); o.SetUINT32(ref rate, bits); o.SetUINT32(ref profile, 66); t.SetOutputType(0, o, 0); t.SetInputType(0, Picture(0x3231564E, w, h, 30), 0); Room r; t.GetOutputStreamInfo(0, out r); room = Math.Max(r.Size, w * h * 2); t.ProcessMessage(0x10000000, IntPtr.Zero); t.ProcessMessage(0x10000003, IntPtr.Zero);
                }
                catch (Exception) { Dispose(); throw; }
            }
            bool Set(Guid k, object v) { return c != null && c.SetValue(ref k, ref v) >= 0; }
            public void Rate(int bits) { Set(mean, (uint)bits); } public void Fresh() { whole = true; }
            public byte[] Next(IntPtr bits, int stride, int width, int height, out bool key)
            {
                key = false; Shade(bits, stride, width, height); if (whole) Set(again, 1u); whole = false; ISample s = Media_.Pack(yuv, yuv.Length, turn * 333333, 333333); turn++; try { t.ProcessInput(0, s, 0); } finally { Marshal.ReleaseComObject(s); } MemoryStream all = null; while (true)
                {
                    IBuffer b; Ok(MFCreateMemoryBuffer(room, out b)); ISample o; Ok(MFCreateSample(out o)); o.AddBuffer(b); IntPtr p = Marshal.GetComInterfaceForObject(o, typeof(ISample)); try
                    {
                        Out_ d = new Out_(); d.Sample = p; int status; int hr = t.ProcessOutput(0, 1, ref d, out status); if (d.Events != IntPtr.Zero) Marshal.Release(d.Events); if (hr == unchecked((int)0xC00D6D72)) break; /* it wants more */ Ok(hr); IntPtr at; int max, n; b.Lock(out at, out max, out n); try { if (seen.Length < n) seen = new byte[n + n / 2]; Marshal.Copy(at, seen, 0, n); } finally { b.Unlock(); } if (all == null) all = new MemoryStream(); all.Write(seen, 0, n);
                    }
                    finally { Marshal.Release(p); Marshal.ReleaseComObject(o); Marshal.ReleaseComObject(b); }
                }
                if (all == null) return null; byte[] r = all.ToArray(); key = Key(r); return r;
            }
            /// A whole picture brings its own description in front (7) and is the only kind the page can begin from (5).
            internal static bool Key(byte[] b) { bool told = false; for (int i = 0; i + 3 < b.Length; i++) if (b[i] == 0 && b[i + 1] == 0 && b[i + 2] == 1) { int k = b[i + 3] & 31; if (k == 7) told = true; else if (k == 5) return told; else if (k == 1) return false; i += 3; } return false; }
            /// From the colors of the screen to the ones of video (BT.709), half the size each way when the video is smaller. A few hands, never more than half of the processor.
            void Shade(IntPtr bits, int stride, int width, int height)
            {
                int step = width >= wide * 2 ? 2 : 1, bands = Math.Max(1, Math.Min(hands * 2, high / 2)); ParallelOptions how = new ParallelOptions(); how.MaxDegreeOfParallelism = hands; Parallel.For(0, bands, how, delegate(int band)
                {
                    int from = high / 2 * band / bands * 2, to = high / 2 * (band + 1) / bands * 2; int[] a = step == 2 ? new int[wide * 2] : null, b = step == 2 ? new int[wide * 2] : null; for (int y = from; y < to; y++)
                    {
                        int at = y * wide; if (step == 1) Marshal.Copy(new IntPtr(bits.ToInt64() + (long)y * stride), page, at, wide); else { Marshal.Copy(new IntPtr(bits.ToInt64() + 2L * y * stride), a, 0, a.Length); Marshal.Copy(new IntPtr(bits.ToInt64() + (2L * y + 1) * stride), b, 0, b.Length); for (int x = 0; x < wide; x++) page[at + x] = Half(Half(a[2 * x], a[2 * x + 1]), Half(b[2 * x], b[2 * x + 1])); }
                        for (int i = at; i < at + wide; i++) { int p = page[i]; yuv[i] = (byte)(((p >> 16 & 255) * 47 + (p >> 8 & 255) * 157 + (p & 255) * 16 + 4224) >> 8); } if ((y & 1) == 0) continue; int up = at - wide, uv = wide * high + (y >> 1) * wide;
                        for (int x = 0; x < wide; x += 2) { int p = Half(Half(page[up + x], page[up + x + 1]), Half(page[at + x], page[at + x + 1])), r = p >> 16 & 255, g = p >> 8 & 255, e = p & 255; yuv[uv + x] = (byte)((-26 * r - 86 * g + 112 * e + 32896) >> 8); yuv[uv + x + 1] = (byte)((112 * r - 102 * g - 10 * e + 32896) >> 8); }
                    }
                });
            }
            static int Half(int a, int b) { return ((a & 0xFEFEFE) >> 1) + ((b & 0xFEFEFE) >> 1); }
            public void Dispose() { if (t != null) Marshal.ReleaseComObject(t); t = null; c = null; if (on) { on = false; End(); } }
        }
    }
}
