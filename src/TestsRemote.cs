using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        sealed class FakeMover : IMover
        {
            internal static int Made, Open; internal bool Restart = true; internal int Asked; readonly int w, h; public FakeMover(int x, int y) { w = x; h = y; Made++; Open++; } public int Wide { get { return w; } } public int High { get { return h; } }
            public byte[] Next(IntPtr bits, int stride, int width, int height, out bool whole) { whole = Restart; Restart = false; return new byte[] { 0, 0, 1, (byte)(whole ? 0x67 : 0x61), 1, 2, 3, 4 }; } public void Fresh() { Restart = true; } public void Rate(int bits) { Asked = bits; } public void Dispose() { Open--; }
        }
        /// A whole live session of invention: one phone, already let in.
        sealed class Seat_ : IDisposable
        {
            internal readonly long[] Clock = { 100000 }; internal readonly Phones Box = new Phones(); internal readonly Guest Leo = new Guest { Print = "p1", Who = "Leo" }; internal readonly FakeSill Sill = new FakeSill(); internal readonly FakeWrist Hand = new FakeWrist(); internal readonly Live Live; internal string Key; internal int Code; internal byte[] Raw;
            public Seat_(Rectangle wall) { Door d = Box.Door; d.On = d.Live = true; d.Guests.Add(Leo); Live = new Live(delegate { return Box.Door; }, delegate(Action<Phones> a) { a(Box); }, delegate { return false; }, delegate { return Clock[0]; }, Sill, delegate { return new Rectangle[] { wall }; }, delegate(Rectangle r) { return new FakeEye(r); }, Hand, new Jpeg()); }
            internal object Go(string what, string body) { return Live.Do(what, Ai.Js().DeserializeObject(body), Leo, out Code, out Raw); }
            internal void Enter() { Go("ask", "{}"); Sill.Answer(true); Key = Ai.Get(Go("how", "{}"), "key") as string; }
            internal object Say(string what, string rest) { return Go(what, "{\"key\":\"" + Key + "\"" + (rest == "" ? "" : "," + rest) + "}"); }
            public void Dispose() { Live.Dispose(); }
        }
        static void Shake_(int salt) { lock (FakeEye.Turn) FakeEye.Paint = delegate(IntPtr b, int s) { for (int i = 0; i < s / 4 * 200; i += 7) Marshal.WriteInt32(b, i * 4, unchecked((i + 1) * salt * 7919) & 0xFFFFFF); }; }

        /// The time told to the page, and the screen that moves as video.
        static void Moving_()
        {
            List<Rectangle> cells = Quilt.Cells(new List<Rectangle> { new Rectangle(64, 0, 1856, 1080), new Rectangle(0, 0, 64, 64) }); long area = 0; foreach (Rectangle r in cells) area += r.Width * r.Height; Check("pedaço grande é cortado para várias mãos, sem sobrar nem faltar", cells.Count == 21 && area == 1856 * 1080 + 64 * 64 && cells.TrueForAll(delegate(Rectangle r) { return r.Width <= 512 && r.Height <= 256; }));
            Rhythm p = new Rhythm(); for (int i = 0; i < 80; i++) p.Heard(20, 50000); int quick = p.Every; for (int i = 0; i < 60; i++) p.Worked(10); int fair = p.Every; for (int i = 0; i < 60; i++) p.Worked(80); Check("o ritmo segue o que este computador aguenta: " + quick + ", " + fair + " e " + p.Every + " ms", quick == 16 && fair >= 24 && fair < 33 && p.Every == 33);
            using (Seat_ s = new Seat_(new Rectangle(0, 0, 320, 200)))
            {
                s.Enter(); s.Live.Moves = delegate(int w, int h, int bits) { return new FakeMover(w, h); }; Func<int, int, string, byte[]> look = delegate(int round, int ack, string more) { s.Say("look", "\"k\":" + round + ",\"a\":" + ack + more); return s.Raw; };
                byte[] f = look(1, 0, ""); Check("página antiga recebe o quadro antigo", f != null && f[0] == 1 && f[24] == 1); f = look(2, 0, ",\"v\":2"); Check("página nova recebe os tempos", f != null && f[0] == 2 && BitConverter.ToUInt16(f, 2) == 1 && f[Frame_.Long + 12] == 0xFF && f[Frame_.Long + 13] == 0xD8); uint came = BitConverter.ToUInt32(f, 28), shot = BitConverter.ToUInt32(f, 32), left = BitConverter.ToUInt32(f, 44); Check("e eles andam para a frente", came <= shot && shot <= left && left - came < 100000);
                Check("quem não abre vídeo só recebe imagem", FakeMover.Made == 0); f = look(3, 0, ",\"v\":2,\"h\":1"); Check("a tela inteira nova vai como vídeo, começando do começo", f[24] == 2 && (f[1] & Frame_.Whole) != 0 && FakeMover.Made == 1 && BitConverter.ToUInt16(f, Frame_.Long + 4) == 320 && BitConverter.ToUInt16(f, Frame_.Long + 6) == 200); Shake_(3); f = look(3, 1, ",\"v\":2,\"h\":1"); Check("o seguinte depende dele", f[24] == 2 && (f[1] & Frame_.Whole) == 0);
                f = look(3, 2, ",\"v\":2,\"h\":1"); Check("parou, volta nítida em imagem", f != null && f[24] == 1 && BitConverter.ToUInt16(f, 2) > 0); f = look(4, 0, ",\"v\":2,\"h\":1"); Check("página que se perdeu recebe um começo novo do mesmo vídeo", f[24] == 2 && (f[1] & Frame_.Whole) != 0 && FakeMover.Made == 1); Thread.Sleep(700); look(4, 1, ",\"v\":2,\"h\":1"); lock (FakeEye.Turn) FakeEye.Paint = delegate(IntPtr b, int st) { Marshal.WriteInt32(b, 8, 0x123456); }; f = null; for (int i = 0; i < 2; i++) { f = look(4, 1, ",\"v\":2,\"h\":1"); if (f == null || f[24] == 2) break; } Check("uma letra escrita não vira vídeo", f != null && f[24] == 1);
                s.Live.Moves = delegate(int w, int h, int bits) { return null; }; object at = Ai.Get(s.Say("touch", "\"n\":0,\"do\":[]"), "at"); Check("o toque volta com a hora do computador", at != null && Convert.ToInt64(at) > left); s.Live.End("phone"); Soon_(delegate { return FakeMover.Open == 0 && FakeEye.Open == 0; }); Check("no fim, nada do vídeo fica", FakeMover.Open == 0 && FakeEye.Open == 0); s.Clock[0] += Live.Quiet + 1; s.Enter(); f = look(1, 0, ",\"v\":2,\"h\":1"); Check("Windows sem o codificador continua em imagens", f != null && f[24] == 1);
            }
            // the encoder of Windows itself, with pictures made here
            string said = null; Thread t = new Thread(delegate() { said = Encoded_(); }); t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join(60000); Check("vídeo do Windows: " + said, said != null && !said.StartsWith("não"));
        }
        static string Encoded_()
        {
            const int w = 1366, h = 768; IntPtr p = Marshal.AllocHGlobal(w * h * 4); try { using (Media_.Mover m = Media_.Mover.Make(w, h, 5000000)) { if (m == null) return "este Windows não tem, e a tela segue em imagens"; int[] row = new int[w]; bool ok = true; double sum = 0; int bytes = 0; Stopwatch s = new Stopwatch(); for (int n = 0; n < 20; n++) { for (int y = 0; y < h; y++) { for (int x = 0; x < w; x++) row[x] = (x + n * 9 & 255) << 16 | (y & 255) << 8 | (x + y & 255); Marshal.Copy(row, 0, new IntPtr(p.ToInt64() + (long)y * w * 4), w); } if (n == 10) m.Fresh(); bool whole; s.Restart(); byte[] b = m.Next(p, w * 4, w, h, out whole); sum += s.Elapsed.TotalMilliseconds; ok &= b != null && whole == (n == 0 || n == 10); bytes += b == null ? 0 : b.Length; } return (ok ? "cada quadro sai na hora, em " : "não saiu na hora, ") + (sum / 20).ToString("0.0") + " ms, " + (bytes / 20 >> 10) + " KB (" + w + "x" + h + ")"; } }
            finally { Marshal.FreeHGlobal(p); }
        }
    }
}
