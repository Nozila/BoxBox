using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A mouse of Logitech that exists only here, behind a receiver as number 1: two zones, and the steady colour is effect 1 of each.
        sealed class PretendMouse : Logi.IWire
        {
            public byte Control = 2, Events = 6; public bool Asleep, Forgot; public int Colours, Stored; public byte[] Shown = new byte[6]; readonly Queue<byte[]> say = new Queue<byte[]>();
            public void Close() { } public byte[] Hear(int ms) { return say.Count > 0 ? say.Dequeue() : null; }
            public void Send(byte[] b)
            {
                if (Asleep || b[1] != 1) return; say.Enqueue(new byte[] { 0x11, 1, 6, 0, 9, 9, 9, 9 }); // something else it had to say, that is no answer
                byte[] r = new byte[20]; Array.Copy(b, r, 4); int fn = b[3] >> 4; byte[] p = new byte[16]; bool no = false;
                if (b[2] == 0 && fn == 1) p[0] = 4; else if (b[2] == 0) p[0] = (byte)(b[4] == 0x80 && b[5] == 0x71 ? 7 : b[4] == 0 && b[5] == 5 ? 3 : 0);
                else if (b[2] == 3) { byte[] n = Encoding.ASCII.GetBytes("Mouse de Teste Sem Fio"); if (fn == 0) p[0] = (byte)n.Length; else Array.Copy(n, b[4], p, 0, Math.Min(16, n.Length - b[4])); }
                else if (b[2] == 7 && fn == 0) { p[0] = b[4]; p[1] = b[5]; if (b[4] == 0xFF) p[2] = 2; else if (b[5] == 0xFF) p[4] = 4; else p[3] = new byte[] { 0, 1, 3, 10 }[b[5]]; }
                else if (b[2] == 7 && fn == 5) { if (b[4] == 1) { Control = b[5]; Events = b[6]; } p[0] = b[4]; p[1] = Control; p[2] = Events; }
                else if (b[2] == 7 && fn == 1) { if ((Control & 1) == 0 || b[5] != 1) no = true; else { Colours++; if ((b[16] & 2) != 0) Stored++; Array.Copy(b, 6, Shown, b[4] * 3, 3); } }
                if (no) { r[2] = 0xFF; r[3] = b[2]; r[4] = b[3]; r[5] = 5; } else Array.Copy(p, 0, r, 4, 16); say.Enqueue(r);
            }
        }
        sealed class PretendLamp : ILamp { public int Sets, Frees, Closes; public bool Works = true; public Rgb[] Last; public string Name { get { return "Teclado de Teste"; } } public double Gap { get { return 0; } } public bool Lasting; public bool Keeps { get { return Lasting; } } public bool Set(Rgb[] f) { Sets++; Last = f; return Works; } public void Free() { Frees++; } public void Close() { Closes++; } }
        /// A keyboard that keeps its light in a memory, as the real one answered on 2026-12-28.
        sealed class PretendBoard : Logi.IWire
        {
            public byte[] Kept = { 17, 4, 2, 0, 255, 255, 0, 0 }; public int Writes; public bool Dumb; bool open; readonly Queue<byte[]> say = new Queue<byte[]>(); public void Close() { } public byte[] Hear(int ms) { return say.Count > 0 ? say.Dequeue() : null; }
            public void Send(byte[] b) { int sum = 0; for (int i = 3; i < 64; i++) sum += b[i]; if (Dumb || b.Length != 64 || b[0] != 4 || b[1] != (byte)sum || b[2] != (byte)(sum >> 8)) return; if (b[3] == 1) open = true; if (b[3] == 2) open = false; byte[] r = new byte[64]; r[0] = 4; r[3] = b[3]; if (b[3] == 5) Array.Copy(Kept, 0, r, 8, 8); if (b[3] == 6 && open) { Array.Copy(b, 8, Kept, 0, 8); Writes++; } say.Enqueue(new byte[64]); say.Enqueue(r); }
        }
        static void Boards()
        {
            string file = Path.Combine(Path.GetTempPath(), "boxbox-teclado-" + Guid.NewGuid() + ".txt"); try
            {
                PretendBoard b = new PretendBoard(); string old = string.Join(",", Array.ConvertAll<byte, string>(b.Kept, delegate(byte x) { return x.ToString(); })); Func<string> now = delegate { return string.Join(",", Array.ConvertAll<byte, string>(b.Kept, delegate(byte x) { return x.ToString(); })); }; Rgb[] f = { new Rgb(), new Rgb(1, 1, 0), new Rgb() };
                Sonix k = Sonix.Open(b, "Draconic", file); Check("teclado do cabo é lido sem ser mudado", k != null && b.Writes == 0 && !File.Exists(file)); if (k == null) return; Check("a cor do meio vai para ele e é confirmada", k.Set(f) && now() == "6,4,3,0,0,255,255,0" && File.Exists(file)); Check("a mesma cor não gasta a memória dele de novo", k.Set(f) && b.Writes == 1);
                {
                    Config wave = new Config(); wave.Repair(); wave.Effect = "wave"; wave.On = true; byte[] twin_ = Sonix.Twin(wave); Check("efeito que não para vira o efeito do próprio teclado", twin_ != null && twin_[0] == 2 && twin_[4] == 1 && k.Wear(twin_) && now().StartsWith("2,")); int wrote = b.Writes; Check("e é gravado uma vez só", k.Wear(twin_) && b.Writes == wrote); wave.Effect = "static"; Check("cor fixa segue a cor", Sonix.Twin(wave) == null); wave.Effect = "wave"; wave.On = false; Check("luz apagada não vira efeito", Sonix.Twin(wave) == null);
                    using (Lamps many = new Lamps()) { many.Calm = .2; many.Idle = delegate { return 0; }; many.Find = delegate { return new List<ILamp> { k }; }; k.Set(f); wrote = b.Writes; many.Like(twin_); many.Enable(true); for (int i_ = 0; i_ < 30; i_++) { double v_ = i_ / 30.0; many.Show(new Rgb[] { new Rgb(v_, 1, 0), new Rgb(1, v_, 0), new Rgb(0, 1, v_) }); System.Threading.Thread.Sleep(60); } Check("com o arco-íris andando, o teclado do cabo recebe uma gravação e não trinta", now().StartsWith("2,") && b.Writes == wrote + 1); }
                    k.Set(f);
                }
                Sonix again = Sonix.Open(b, "Draconic", file); again.Free(); Check("mesmo depois de o programa cair, a luz dele volta ao que era", now() == old && !File.Exists(file)); b.Dumb = true; Check("teclado que não responde fica em paz", Sonix.Open(b, "", file) == null && !k.Set(f));
                Check("só o teclado provado é aceito", Sonix.Mine(new Hid.Port { Path = "hid#VID_0C45&PID_5004&mi_01&col04", Page = 0xFF1C, Usage = 0x92, Out = 64 }) && !Sonix.Mine(new Hid.Port { Path = "hid#vid_0c45&pid_7016", Page = 0xFF1C, Usage = 0x92, Out = 64 }));
            }
            finally { File.Delete(file); }
            PretendLamp p = new PretendLamp { Lasting = true }; double idle = 0; Lamps s = new Lamps(); try { s.Idle = delegate { return idle; }; s.Calm = .8; s.Find = delegate { return new List<ILamp> { p }; }; s.Enable(true); for (int i = 0; i < 12; i++) { s.Show(new Rgb[] { new Rgb(i / 12.0, 0, 0), new Rgb(0, i / 12.0, 0), new Rgb() }); Thread.Sleep(120); } Check("efeito que se mexe não vai para a memória do teclado", p.Sets == 0); Check("a cor que ficou parada vai", Soon(delegate { return p.Sets == 1; })); idle = 90; Thread.Sleep(1300); Check("sem ninguém, o teclado fica como está", p.Frees == 0); s.Enable(false); Check("ao desligar, ele volta ao que era", Soon(delegate { return p.Frees == 1; })); } finally { s.Dispose(); }
        }
        static bool Soon(Func<bool> f) { for (int i = 0; i < 60; i++) { if (f()) return true; Thread.Sleep(50); } return f(); }
        static void Lit()
        {
            Boards();
            PretendMouse m = new PretendMouse(); List<Logi> l = Logi.All(m); Check("acha o mouse atrás do receptor, com nome e tudo", l.Count == 1 && l[0].Name == "Mouse de Teste Sem Fio"); Rgb[] f = { new Rgb(1, 0, 0), new Rgb(0, 1, 0), new Rgb(1, .8, 0) };
            bool ok = l.Count == 1 && l[0].Set(f); Check("o mouse segue a ponta direita do teclado, nas duas zonas", ok && m.Shown[0] == 255 && m.Shown[1] == 204 && m.Shown[2] == 0 && m.Shown[3] == 255 && m.Shown[4] == 204); if (!ok) return;
            m.Control = 2; Check("mouse que dormiu e esqueceu quem manda volta a obedecer", l[0].Set(f) && m.Control == 3); Check("nenhuma cor é gravada na memória do mouse", m.Colours == 4 && m.Stored == 0); l[0].Free(); Check("no fim, o controle da luz volta para o mouse como estava", m.Control == 2 && m.Events == 6); m.Asleep = true; Check("mouse dormindo não vira cor mandada", !l[0].Set(f)); Check("receptor sem mouse não inventa aparelho", Logi.All(m).Count == 0);
            m = new PretendMouse(); m.Control = 3; l = Logi.All(m); l[0].Set(f); l[0].Free(); Check("controle esquecido por um programa que fechou é devolvido", m.Control == 2);
            { LampTaste own = new LampTaste { Color = "#0000FF", Light = 50 }; own.Repair(); Rgb[] shows = own.Dress(f), out_ = own.Dress(new Rgb[3]); Check("cor própria: não segue a mesa, mas apaga com ela", shows.Length == 3 && shows[0].Byte(2) > 100 && shows[0].Byte(0) == 0 && Lamps.Far(shows, new Rgb[] { shows[2], shows[1], shows[0] }) == 0 && Lamps.Word(out_[0]) == 0); own.Color = "azul"; own.Repair(); Check("cor própria estragada volta a seguir a mesa", own.Color == null && Lamps.Far(own.Dress(f), own.Fit(f)) == 0); }
            byte[] b = Row.Colour(51, 5, 299, f[2]); Check("cor no formato aberto do Windows", b.Length == 51 && b[0] == 5 && b[1] == 1 && b[2] == 0 && b[3] == 0 && b[4] == 43 && b[5] == 1 && b[6] == 255 && b[7] == 204 && b[8] == 0 && b[9] == 255);
            PretendLamp p = new PretendLamp(); double idle = 0; int looks = 0; Lamps s = new Lamps(); s.Again = .2; s.Idle = delegate { return idle; }; s.Find = delegate { looks++; return new List<ILamp> { p }; };
            try
            {
                s.Show(f); Thread.Sleep(300); Check("sem a pessoa ligar, nem procura aparelho", looks == 0 && p.Sets == 0 && s.Story == null); s.Enable(true); Check("ligou: a cor chega e o nome aparece", Soon(delegate { return p.Sets > 0; }) && p.Last[2].Byte(0) == 255 && s.Story.Contains("Teclado de Teste"));
                Thread.Sleep(400); int sets = p.Sets; Thread.Sleep(600); Check("cor parada não fica sendo repetida", p.Sets == sets); f = new Rgb[] { new Rgb(), new Rgb(), new Rgb(0, 0, 1) }; s.Show(f); Check("cor nova chega", Soon(delegate { return p.Sets > sets; }));
                idle = 90; Check("sem ninguém no computador, solta a luz para o mouse poder dormir", Soon(delegate { return p.Frees > 0; })); sets = p.Sets; Thread.Sleep(1200); Check("e não manda mais nada", p.Sets == sets); idle = 0; Check("quando a pessoa volta, a cor volta", Soon(delegate { return p.Sets > sets; }));
                p.Works = false; s.Show(new Rgb[] { new Rgb(), new Rgb(), new Rgb(1, 1, 1) }); Check("aparelho que parou de responder é largado", Soon(delegate { return p.Closes > 0; })); p.Works = true; int seen = looks; Check("e procurado de novo", Soon(delegate { return looks > seen || looks > 1; })); int free = p.Frees; Soon(delegate { return p.Last[2].Byte(1) == 255; }); s.Enable(false); Check("desligou: devolve a luz", Soon(delegate { return p.Frees > free && s.Story == null; }));
            }
            finally { s.Dispose(); }
        }
    }
}
