using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A screen that is only memory, so nothing of whoever runs the tests is ever looked at.
        sealed class FakeEye : IEye
        {
            internal static int Takes, Open; internal static readonly int[] Mouse = { 5, 6 }; readonly Rectangle r; readonly IntPtr bits; internal static Action<IntPtr, int> Paint; internal static object Turn = new object();
            public FakeEye(Rectangle w) { r = w; bits = Marshal.AllocHGlobal(w.Width * w.Height * 4); for (int i = 0; i < w.Width * w.Height; i++) Marshal.WriteInt32(bits, i * 4, 0x204060); Interlocked.Increment(ref Open); }
            public Rectangle Where { get { return r; } } public IntPtr Bits { get { return bits; } } public int Stride { get { return r.Width * 4; } }
            public bool Take() { Interlocked.Increment(ref Takes); lock (Turn) if (Paint != null) { Paint(bits, Stride); Paint = null; } return true; } public bool Cursor(out int x, out int y) { x = Mouse[0]; y = Mouse[1]; return true; } public void Dispose() { Marshal.FreeHGlobal(bits); Interlocked.Decrement(ref Open); }
        }
        sealed class FakeWrist : IWrist
        {
            internal readonly List<string> Did = new List<string>(); internal bool Password, Dark; internal string Game; void Add(string s) { lock (Did) Did.Add(s); } internal string All { get { lock (Did) return string.Join(" ", Did.ToArray()); } }
            public void Move(Point p) { Add("m" + p.X + "," + p.Y); } public void Button(int w, bool d) { Add((d ? "d" : "u") + w); } public void Wheel(int d, int r) { Add("w" + d); } public void Key(int k, int w) { Add("k" + k + "+" + w); } public void Text(string s) { Add("t" + s); } public bool Secret() { return Password; } public bool Here() { return !Dark; } public string Barred() { return Game; } public void Lock() { Add("lock"); }
        }
        sealed class FakeSill : ISill
        {
            internal int Asked, Shown, Hidden; internal bool Broken; internal Action<bool> Answer; internal Action Stop, Taken; internal string Clip = "texto daqui"; public bool Ask(string w, int s, Action<bool> a) { Asked++; Answer = a; return true; } public bool Show(string w, Action s, Action t) { if (Broken) return false; Shown++; Stop = s; Taken = t; return true; } public void Hide() { Hidden++; } public string Read() { return Clip; } public bool Write(string t) { Clip = t; return true; } public void Dispose() { }
        }
        static byte[] Pixels_(int w, int h) { return new byte[w * h * 4]; }
        static List<Rectangle> Quilted_(int cols, int rows, params int[] on) { bool[] d = new bool[cols * rows]; foreach (int i in on) d[i] = true; return Quilt.Join(d, cols, rows, cols * 64, rows * 64, 24); }

        /// The live screen: what goes, how often, who is let in and who is not.
        static void Stream_()
        {
            // ---- what changed
            int wide = 200, high = 130; IntPtr page = Marshal.AllocHGlobal(wide * high * 4); try
            {
                Marshal.Copy(Pixels_(wide, high), 0, page, wide * high * 4); using (Quilt q = new Quilt(wide, high))
                {
                    List<Rectangle> l = q.Changed(page); Check("tela ao vivo: a primeira vez manda tudo, de uma vez só", l.Count == 1 && l[0] == new Rectangle(0, 0, wide, high)); foreach (Rectangle r in l) q.Sent(page, r, 58); Check("tela parada não manda nada", q.Changed(page).Count == 0);
                    Marshal.WriteInt32(page, (70 * wide + 150) * 4, 0xFFFFFF); l = q.Changed(page); Check("um ponto mudado manda só o quadrado dele", l.Count == 1 && l[0] == new Rectangle(128, 64, 64, 64)); foreach (Rectangle r in l) q.Sent(page, r, 58); Check("e só uma vez", q.Changed(page).Count == 0); Marshal.WriteInt32(page, (129 * wide + 199) * 4, 0xFFFFFF); l = q.Changed(page); Check("o canto cortado também conta", l.Count == 1 && l[0] == new Rectangle(192, 128, 8, 2)); foreach (Rectangle r in l) q.Sent(page, r, 58);
                    int sharp = 0; for (int i = 0; i < 20; i++) { l = q.Blurred(5); if (l.Count == 0) break; foreach (Rectangle r in l) { q.Sent(page, r, 85); sharp++; } } Check("com a tela parada, o que foi borrado volta nítido e para", sharp > 1 && q.Blurred(5).Count == 0); q.Forget(); Check("celular perdido recebe tudo de novo", q.Changed(page).Count == 1);
                }
                IPacker j = new Jpeg(); byte[] small = j.Pack(page, wide * 4, new Rectangle(64, 0, 64, 64), 50, 50), full = j.Pack(page, wide * 4, new Rectangle(64, 0, 64, 64), 50, 100); using (Image a = Image.FromStream(new System.IO.MemoryStream(small))) using (Image b = Image.FromStream(new System.IO.MemoryStream(full))) Check("cada pedaço é uma imagem inteira, e menor quando a rede pede", a.Width == 32 && a.Height == 32 && b.Width == 64 && b.Height == 64);
            }
            finally { Marshal.FreeHGlobal(page); }
            Check("quadrados vizinhos viram um pedaço", Quilted_(10, 6, 0, 1, 10, 11).Count == 1 && Quilted_(10, 6, 0, 1, 10, 11)[0] == new Rectangle(0, 0, 128, 128)); Check("separados, dois", Quilted_(10, 6, 0, 59).Count == 2); List<int> chess = new List<int>(); for (int i = 0; i < 30 * 34; i++) if ((i / 30 + i % 30) % 2 == 0) chess.Add(i); List<Rectangle> many = Quilted_(30, 34, chess.ToArray()); Rectangle around = many[0]; foreach (Rectangle r in many) around = Rectangle.Union(around, r); Check("nunca passa de 24 pedaços, e nada fica de fora (" + many.Count + ")", many.Count <= 24 && around == new Rectangle(0, 0, 30 * 64, 34 * 64));

            // ---- how good
            Rhythm p = new Rhythm(); for (int i = 0; i < 60; i++) p.Heard(40, 50000); int best = p.Level; for (int i = 0; i < 6; i++) p.Heard(420, 50000); int bad = p.Level, cut = p.Quality; Check("ida e volta subiu, a qualidade cai (" + best + " para " + bad + ")", best == 0 && bad > best && cut < 85); for (int i = 0; i < 90; i++) p.Heard(40, 50000); Check("melhorou, ela volta", p.Level == 0);
            Rhythm far = new Rhythm(); for (int i = 0; i < 80; i++) far.Heard(260, 50000); Check("longe, mas firme, não perde qualidade", far.Level == 0 && far.Delay > 250); Rhythm lost = new Rhythm(); for (int i = 0; i < 40; i++) lost.Heard(i < 5 ? 40 : 5000, 50000); Check("rede péssima: pequeno, devagar e um pedido por vez", lost.Level == 5 && lost.Every == 100 && lost.Ahead == 1); lost.Heard(-5, 1); lost.Heard(9e9, 1); Check("medida impossível é ignorada", lost.Level == 5);

            // ---- where
            Rectangle left = new Rectangle(-1920, 40, 1920, 1080); Check("o toque cai no monitor certo, mesmo à esquerda do principal", Act_.Place(left, 0, 0) == new Point(-1920, 40) && Act_.Place(left, 1919, 1079) == new Point(-1, 1119)); Check("e nunca sai dele", Act_.Place(left, 99999, -5) == new Point(-1, 40));
            Check("teclas só da lista", Act_.Code("a") == 65 && Act_.Code("f12") == 123 && Act_.Code("f13") == 0 && Act_.Code("esc") == 27 && Act_.Code("sleep") == 0 && Act_.Code("") == 0 && Act_.Code(null) == 0); Func<string, bool> fine = delegate(string s) { return Act_.Read(Ai.Js().DeserializeObject(s)) != null; };
            Check("pedido torto não faz nada", fine("[[\"m\",1,2],[\"d\",0],[\"u\",0],[\"t\",\"olá\"],[\"k\",\"c\",1]]") && !fine("[[\"m\",\"1\",2]]") && !fine("[[\"d\",7]]") && !fine("[[\"k\",\"sleep\",0]]") && !fine("[[\"x\",1]]") && !fine("[\"m\"]") && !fine("{}") && !fine("[[\"t\",\"" + new string('a', 501) + "\"]]") && !fine("[[\"m\",1,2],[\"z\",1]]"));
            Check("tecla de verdade no computador é percebida", Sill.Typed(5000, 1000, 1000, 1000) && !Sill.Typed(5000, 4990, 1000, 1000) && !Sill.Typed(5000, 1000, 5010, 1000) && !Sill.Typed(5000, 1000, 1000, 5000));

            // ---- who
            long[] clock = { 100000 }; bool locked = false; Phones box = new Phones(); Door d = box.Door; d.On = true; Guest marina = new Guest { Print = "p1", Who = "marina" }, rafa = new Guest { Print = "p2", Who = "rafa" }; d.Guests.Add(marina); d.Guests.Add(rafa); FakeSill sill = new FakeSill(); FakeWrist hand = new FakeWrist(); Rectangle wall = new Rectangle(0, 0, 320, 200); FakeEye.Takes = 0;
            using (Live v = new Live(delegate { return d; }, delegate(Action<Phones> a) { a(box); }, delegate { return locked; }, delegate { return clock[0]; }, sill, delegate { return new Rectangle[] { wall }; }, delegate(Rectangle r) { return new FakeEye(r); }, hand, new Jpeg()))
            {
                int code = 0; byte[] raw = null; Func<Guest, string, string, object> go = delegate(Guest g, string what, string body) { return v.Do(what, Ai.Js().DeserializeObject(body), g, out code, out raw); }; Func<object, string> key = delegate(object o) { return Ai.Get(o, "key") as string; }, state = delegate(object o) { return Ai.Get(o, "state") as string; };
                go(marina, "ask", "{}"); Check("desligado, ninguém entra nem pergunta", code == 403 && sill.Asked == 0); go(marina, "look", "{\"key\":\"x\",\"k\":1}"); Check("desligado, a tela nem é olhada", code == 403 && raw == null && FakeEye.Takes == 0 && FakeEye.Open == 0); d.Live = true;
                go(marina, "look", "{\"key\":null,\"k\":1}"); Check("sem pedir, não recebe nada", code == 409 && raw == null && FakeEye.Takes == 0); object r1 = go(marina, "ask", "{}"); Check("pedir faz a pergunta no computador", state(r1) == "asking" && sill.Asked == 1 && key(r1) == null); go(marina, "look", "{\"k\":1}"); go(marina, "touch", "{\"n\":0,\"do\":[[\"d\",0]]}"); Check("enquanto não respondem, nem tela nem mouse", code == 409 && FakeEye.Takes == 0 && hand.All == ""); go(rafa, "ask", "{}"); Check("um de cada vez", code == 409 && sill.Asked == 1);
                sill.Answer(false); r1 = go(marina, "how", "{}"); Check("recusado, fica sabendo", state(r1) == "off" && Ai.Get(r1, "why") as string == "no" && FakeEye.Takes == 0); go(marina, "ask", "{}"); Check("e não insiste por um minuto", code == 429 && sill.Asked == 1); clock[0] += Live.Quiet + 1; go(marina, "ask", "{}"); clock[0] += Live.Prompt + 1; v.Tick(); Check("sem resposta em 30 segundos é não", v.State == "off"); sill.Answer(true); Check("sim atrasado não abre nada", v.State == "off"); clock[0] += Live.Quiet + 1;
                go(marina, "ask", "{}"); sill.Broken = true; sill.Answer(true); Check("sem o aviso na tela, não há sessão", v.State == "off"); sill.Broken = false; clock[0] += Live.Quiet + 1; go(marina, "ask", "{}"); sill.Answer(true); string k = key(go(marina, "how", "{}")); Check("permitido, começa com o aviso na tela", v.State == "on" && k != null && k.Length == 32 && sill.Shown == 1); Check("outro celular não vê a chave nem usa ela", key(go(rafa, "how", "{}")) == null && go(rafa, "look", "{\"key\":\"" + k + "\",\"k\":1}") != null && code == 409 && raw == null && FakeEye.Takes == 0);

                // the picture
                Func<int, int, byte[]> look = delegate(int epoch, int ack) { go(marina, "look", "{\"key\":\"" + k + "\",\"k\":" + epoch + ",\"a\":" + ack + "}"); return raw; }; byte[] f = look(1, 0); Check("o primeiro quadro traz a tela inteira", f != null && f[0] == 1 && BitConverter.ToUInt16(f, 2) == 1 && BitConverter.ToInt32(f, 4) == 1 && BitConverter.ToInt32(f, 8) == 1 && BitConverter.ToUInt16(f, 12) == 320 && BitConverter.ToUInt16(f, 14) == 200 && f[Frame_.Head + 12] == 0xFF && f[Frame_.Head + 13] == 0xD8 && f.Length == Frame_.Head + 12 + BitConverter.ToInt32(f, Frame_.Head + 8));
                f = look(1, 1); Check("parada, volta só com o que faltava de nitidez", f != null && BitConverter.ToInt32(f, 8) == 2 && BitConverter.ToUInt16(f, 18) == 6); int at = BitConverter.ToInt32(f, 8), before = FakeEye.Takes; List<byte[]> got = new List<byte[]>(); int refused = 0; List<Thread> all = new List<Thread>(); int stamp = 0; for (int i = 0; i < 6; i++) { Thread t = new Thread(delegate() { int c; byte[] b; v.Do("look", Ai.Js().DeserializeObject("{\"key\":\"" + k + "\",\"k\":1,\"a\":0}"), marina, out c, out b); lock (got) if (b != null) got.Add(b); else refused++; }); all.Add(t); }
                foreach (Thread t in all) t.Start(); Thread.Sleep(250); Check("a fila nunca cresce: três pedidos esperam, o resto é recusado (" + refused + ")", refused >= 3); for (int i = 0; i < 40; i++) { lock (FakeEye.Turn) FakeEye.Paint = delegate(IntPtr b, int s) { stamp++; Marshal.WriteInt32(b, 40, stamp * 7919); }; Thread.Sleep(10); } foreach (Thread t in all) t.Join(6000); int newest = 0; foreach (byte[] b in got) newest = Math.Max(newest, BitConverter.ToInt32(b, 8)); Check("e cada pedido leva um quadro só, o mais novo (" + got.Count + ")", got.Count <= 3 && newest == at + got.Count); Check("olhar de uma vez antiga é ignorado", look(5, 0) != null && look(4, 0) == null);

                // the mouse and the keyboard
                Func<int, string, object> touch = delegate(int n, string list) { return go(marina, "touch", "{\"key\":\"" + k + "\",\"n\":" + n + ",\"do\":" + list + "}"); }; touch(0, "[[\"m\",10,20],[\"d\",0],[\"u\",0],[\"t\",\"ação\"],[\"k\",\"c\",1]]"); Check("clica, escreve e usa atalho: " + hand.All, hand.All == "m10,20 d0 u0 tação k67+1"); hand.Did.Clear(); Thread later = new Thread(delegate() { Thread.Sleep(60); int c; byte[] b; v.Do("touch", Ai.Js().DeserializeObject("{\"key\":\"" + k + "\",\"n\":1,\"do\":[[\"t\",\"a\"]]}"), marina, out c, out b); }); later.Start(); touch(2, "[[\"t\",\"b\"]]"); later.Join(); Check("o que chega fora de ordem é feito na ordem: " + hand.All, hand.All == "ta tb"); hand.Did.Clear(); touch(1, "[[\"t\",\"a\"]]"); Check("repetido não vale de novo", hand.All == "");
                hand.Password = true; clock[0] += 1; Thread.Sleep(280); object said = touch(3, "[[\"m\",1,1],[\"t\",\"segredo\"]]"); Check("em campo de senha não escreve", hand.All == "m1,1" && Ai.Get(said, "no") as string == "secret"); hand.Password = false; hand.Did.Clear(); Thread.Sleep(280); hand.Game = "não"; said = touch(4, "[[\"d\",0]]"); Check("em jogo com anti-cheat só mostra", hand.All == "" && Ai.Get(said, "no") as string == "game"); hand.Game = null; hand.Dark = true; said = touch(5, "[[\"t\",\"sim\"]]"); Check("na tela de permissão do Windows não escreve", hand.All == "" && Ai.Get(said, "no") as string == "dark"); f = look(5, 1); Check("nem mostra", f != null && (f[1] & Frame_.Dark) != 0 && BitConverter.ToUInt16(f, 2) == 0); hand.Dark = false;
                touch(6, "[[\"d\",0]]"); sill.Taken(); Check("quem está no computador manda: o botão é solto na hora", hand.All == "d0 u0"); said = touch(7, "[[\"m\",3,3]]"); Check("e o celular espera", hand.All == "d0 u0" && Ai.Get(said, "no") as string == "yield"); clock[0] += Live.Yields + 1; touch(8, "[[\"m\",3,3],[\"d\",0]]"); Check("depois volta", hand.All == "d0 u0 m3,3 d0"); clock[0] += Live.Loose + 1; v.Tick(); Check("botão esquecido apertado é solto", hand.All == "d0 u0 m3,3 d0 u0");
                go(marina, "clip", "{\"key\":\"" + k + "\"}"); Check("traz o texto copiado só quando pedem", code == 200); go(marina, "clip", "{\"key\":\"" + k + "\",\"text\":\"veio do celular\"}"); Check("e leva", sill.Clip == "veio do celular");

                // the end
                rafa.Trust = true; v.Tick(); Check("ninguém se torna de confiança durante uma sessão", !rafa.Trust && v.State == "on"); clock[0] += Live.Idle + 1; go(marina, "how", "{}"); look(5, 2); v.Tick(); Check("10 minutos só olhando, acaba", v.State == "off" && Ai.Get(go(marina, "how", "{}"), "why") as string == "idle"); before = FakeEye.Takes; Check("e a chave antiga não serve mais", look(5, 3) == null && code == 409 && FakeEye.Takes == before); Soon_(delegate { return FakeEye.Open == 0; }); Check("nada da tela fica guardado", FakeEye.Open == 0);
                rafa.Trust = true; string k2 = key(go(rafa, "ask", "{}")); int asked = sill.Asked; Check("de confiança entra sem pergunta, mas com o aviso", v.State == "on" && k2 != null && sill.Asked == asked && sill.Shown == 2); clock[0] += Live.Gone + 1; v.Tick(); Check("celular que sumiu cai em 20 segundos", v.State == "off"); go(rafa, "ask", "{}"); sill.Stop(); Check("Parar encerra na hora", v.State == "off"); go(rafa, "ask", "{}"); Check("e segura até quem é de confiança por um minuto", code == 429); clock[0] += Live.Quiet + 1;
                go(rafa, "ask", "{}"); locked = true; v.Tick(); Check("computador bloqueado encerra", v.State == "off"); go(rafa, "ask", "{}"); Check("e não abre bloqueado", code == 423); locked = false; go(rafa, "ask", "{}"); d.Guests.Remove(rafa); v.Tick(); Check("desconectado em Ajustes, cai", v.State == "off"); d.Guests.Add(rafa); go(rafa, "ask", "{}"); d.Live = false; v.Tick(); Check("desligado em Ajustes, cai", v.State == "off");
            }
            // what the program itself costs, for the report of the tests: a real copy of the screen of the test machine is compared and packed, and thrown away
            try { Rectangle main = Eye.All()[0]; using (Eye e = new Eye(main)) using (Quilt q = new Quilt(main.Width, main.Height)) { Stopwatch w = Stopwatch.StartNew(); bool ok = e.Take(); double a = w.Elapsed.TotalMilliseconds; if (ok) { q.Changed(e.Bits); q.Sent(e.Bits, new Rectangle(new Point(), main.Size), 58); w.Restart(); int n = q.Changed(e.Bits).Count; double b = w.Elapsed.TotalMilliseconds; w.Restart(); byte[] j = new Jpeg().Pack(e.Bits, e.Stride, new Rectangle(new Point(), main.Size), 58, 100); Check("copiar a tela levou " + a.ToString("0.0") + " ms, comparar " + b.ToString("0.0") + " ms e fechar inteira " + w.Elapsed.TotalMilliseconds.ToString("0.0") + " ms (" + main.Width + "x" + main.Height + ", " + (j.Length >> 10) + " KB)", n == 0 && j.Length > 100); } } } catch (InvalidOperationException) { }
        }
    }
}
