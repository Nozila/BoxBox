using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A thing of Logitech that exists only here and is made of whatever parts a test needs. It answers each question and also speaks by itself.
        sealed class PretendGear : Logi.IWire, Logi.IEar
        {
            public readonly List<int> Have = new List<int> { 0x0001, 0x0005 }; public string Name = "Aparelho Inventado"; public int Kind = 3, Mode = 1, Dpi = 800, Rate = 3, Spy, Light, Writes, Period, Strength, Persist = -1; public byte Effect = 0xEE; public byte[] Colour = new byte[3], Map = { 1, 2, 3, 4, 5, 6, 7, 8 }; public bool Mute; public byte Who = 1;
            public readonly Dictionary<int, bool> Taken = new Dictionary<int, bool>(); public readonly Dictionary<int, byte[]> Memory = new Dictionary<int, byte[]>(); public int Broken = -1; int sector, at; Action<byte[]> ear; readonly Queue<byte[]> say = new Queue<byte[]>(); static readonly int[] cids = { 0x50, 0x51, 0x52, 0x53, 0x56, 0xD7 };
            public PretendGear(params int[] more) { Have.AddRange(more); } public void Close() { } public byte[] Hear(int ms) { lock (say) return say.Count > 0 ? say.Dequeue() : null; } public void Listen(Action<byte[]> a) { ear += a; }
            byte Place(int f) { return (byte)(Have.IndexOf(f) + 1); }
            /// What it says when a button goes down or up.
            public void Says(int feature, params byte[] p) { byte[] r = new byte[20]; r[0] = 0x11; r[1] = Who; r[2] = Place(feature); Array.Copy(p, 0, r, 4, p.Length); if (ear != null) ear(r); }
            public void Send(byte[] b)
            {
                if (Mute || b[1] != Who) return; int fn = b[3] >> 4, f = b[2] == 0 ? 0 : Have[b[2] - 1]; byte[] p = new byte[16]; bool no = false;
                switch (f << 4 | fn)
                {
                    case 0x00000: p[0] = Place(b[4] << 8 | b[5]); break; case 0x00001: p[0] = 4; break; case 0x00050: p[0] = (byte)Name.Length; break; case 0x00051: for (int i = 0; i < 16 && b[4] + i < Name.Length; i++) p[i] = (byte)Name[b[4] + i]; break; case 0x00052: p[0] = (byte)Kind; break; case 0x10041: p[0] = 64; break;
                    case 0x22011: Array.Copy(new byte[] { 0, 0, 0x64, 0xE0, 0x32, 0x64, 0 }, p, 7); break; case 0x22012: p[1] = (byte)(Dpi >> 8); p[2] = (byte)Dpi; break; case 0x22013: Dpi = b[5] << 8 | b[6]; break;
                    case 0x22021: p[2] = 3; break; case 0x22022: { byte[] all = { 0, 100, 0xE0, 1, 0, 200, 0xE0, 5, 0x03, 0xE8, 0xE0, 50, 0xAF, 0xC8, 0, 0 }; p[2] = b[6]; for (int i = 0; i < 12 && b[6] * 12 + i < all.Length; i++) p[3 + i] = all[b[6] * 12 + i]; break; } case 0x22025: p[1] = (byte)(Dpi >> 8); p[2] = (byte)Dpi; p[9] = 2; break; case 0x22026: Dpi = b[5] << 8 | b[6]; if ((b[7] << 8 | b[8]) != Dpi || b[9] != 2) no = true; break;
                    case 0x80600: p[0] = 0x8B; break; case 0x80601: p[0] = (byte)(Rate == 3 ? 1 : Rate); break; case 0x80602: Rate = b[4]; break; case 0x80611: p[1] = 0x4F; break; case 0x80612: p[0] = (byte)Rate; break; case 0x80613: Rate = b[4]; break;
                    case 0x81100: p[0] = (byte)Map.Length; break; case 0x81101: Spy = 1; break; case 0x81102: Spy = 0; break; case 0x81103: Array.Copy(Map, p, Map.Length); break; case 0x81104: Array.Copy(b, 4, Map, 0, Map.Length); break;
                    case 0x1B040: p[0] = (byte)cids.Length; break; case 0x1B041: p[1] = (byte)cids[b[4]]; p[4] = (byte)(b[4] < 2 ? 0x01 : b[4] == 5 ? 0xA1 : 0x31); break; case 0x1B042: { bool on; Taken.TryGetValue(b[5], out on); p[1] = b[5]; p[2] = (byte)(on ? 1 : 0); break; } case 0x1B043: if ((b[6] & 2) == 0) no = true; else Taken[b[5]] = (b[6] & 1) != 0; break;
                    case 0x80700: p[0] = 1; break; case 0x80701: p[3] = 3; break; case 0x80702: p[1] = b[5]; p[3] = new byte[] { 0, 1, 0x0A }[b[5]]; break; case 0x80707: p[0] = p[1] = (byte)Light; break; case 0x80708: Light = b[4]; break; case 0x80703: Effect = b[5]; Array.Copy(b, 6, Colour, 0, 3); Period = b[9] << 8 | b[10]; Strength = b[12]; Persist = b[16]; break;
                    case 0x81000: Array.Copy(new byte[] { 1, 2, 1, 5, 1, (byte)Map.Length, 16, 0, 255 }, p, 9); break; case 0x81001: Mode = b[4]; break; case 0x81002: p[0] = (byte)Mode; break; case 0x81003: break; case 0x81004: p[1] = 1; break;
                    case 0x81005: { byte[] m; int s = b[4] << 8 | b[5], o = b[6] << 8 | b[7]; if (!Memory.TryGetValue(s, out m)) { m = new byte[255]; for (int i = 0; i < 255; i++) m[i] = 0xFF; } if (o + 16 > 255) no = true; else Array.Copy(m, o, p, 0, 16); break; }
                    case 0x81006: sector = b[4] << 8 | b[5]; at = 0; Memory[sector] = new byte[255]; Writes++; if (Mode != 1) no = true; break; case 0x81007: for (int i = 0; i < 16 && at < 255; i++, at++) Memory[sector][at] = (byte)(b[4 + i] ^ (sector == Broken ? 1 : 0)); break; case 0x81008: break;
                    default: no = true; break;
                }
                byte[] r = new byte[20]; Array.Copy(b, r, 4); if (no) { r[2] = 0xFF; r[3] = b[2]; r[4] = b[3]; r[5] = 5; } else Array.Copy(p, 0, r, 4, 16); lock (say) say.Enqueue(r);
            }
        }
        static byte[] Sealed(byte[] b) { int s = Onboard.Sum(b); b[b.Length - 2] = (byte)(s >> 8); b[b.Length - 1] = (byte)s; return b; }
        static byte[] Page_(byte fill) { byte[] b = new byte[255]; for (int i = 0; i < 255; i++) b[i] = fill; return b; }
        /// A mouse whose memory has one profile in use and another one, on part 2, with a macro on part 15.
        static PretendGear Rememberer()
        {
            PretendGear g = new PretendGear(0x2201, 0x8060, 0x8100, 0x8110); byte[] list = Page_(0xFF), one = Page_(0xFF), two; new byte[] { 0, 1, 1, 0, 0, 2, 1, 0 }.CopyTo(list, 0); one[0] = 1; one[1] = 1; one[2] = 0; for (int i = 0; i < 5; i++) { int v = new int[] { 400, 800, 1600, 3200, 0 }[i]; one[3 + i * 2] = (byte)v; one[4 + i * 2] = (byte)(v >> 8); } one[28] = 60; one[29] = 0; one[30] = 0x2C; one[31] = 1; for (int i = 0; i < 8; i++) { one[32 + i * 4] = 0x80; one[33 + i * 4] = 1; one[34 + i * 4] = 0; one[35 + i * 4] = (byte)(1 << i); } for (int z = 0; z < 4; z++) for (int i = 0; i < 11; i++) one[208 + z * 11 + i] = (byte)(i == 0 ? 3 : 0);
            two = (byte[])one.Clone(); two[32 + 7 * 4] = 0; two[33 + 7 * 4] = 15; two[34 + 7 * 4] = 0; two[35 + 7 * 4] = 0; g.Memory[0] = Sealed(list); g.Memory[1] = Sealed(one); g.Memory[2] = Sealed(two); g.Memory[15] = Sealed(Page_(7)); return g;
        }
        static Duty Work(string kind, int key = 0, string text = null, int mode = 0) { return new Duty { Kind = kind, Key = key, Text = text, Mode = mode }; }
        static string Beaten(List<Beat> l) { return string.Join(" ", l.ConvertAll<string>(delegate(Beat b) { return "" + "du-pl"[b.Kind == Beat.Down ? 0 : b.Kind == Beat.Up ? 1 : b.Kind == Beat.Press ? 3 : b.Kind == Beat.Loose ? 4 : 2] + b.A; }).ToArray()); }

        static void Buttons_()
        {
            // the choices
            MouseSheet s = new MouseSheet { App = "Lua.EXE", Dpi = 1500, Rate = 3000, Levels = new List<int> { 3200, 800, 1600, 800, 5, 400, 6400, 12800 }, Aim = -4 }; s.Duties["4"] = Work("key", 0x243); s.Duties["5"] = Work("nada"); s.Duties["x"] = Work("next"); s.Repair(); Check("escolhas do mouse: até cinco níveis, em ordem e sem repetir, e o que não presta sai", string.Join(",", s.Levels.ConvertAll<string>(delegate(int v) { return v.ToString(); }).ToArray()) == "400,800,1600,3200,6400" && s.Aim == 0 && s.Rate == 0 && s.App == "lua.exe" && s.Duties.Count == 1 && s.Start == 2);
            s.Duties["1"] = Work("next"); s.Repair(); Check("nenhum trabalho tira o clique esquerdo de vez", !s.Duties.ContainsKey("1") && s.Duties.ContainsKey("4")); s.Buttons = new List<int> { 1, 2, 1 }; s.Duties["1"] = Work("next"); s.Repair(); Check("com outro botão fazendo o clique, pode", s.Duties.ContainsKey("1") && s.Plain(3)[0] == 0 && s.Plain(3)[2] == 1);
            Config c = new Config(); c.Repair(); c.Mouse.Levels.Add(800); c.Mouse.Duties["4"] = Work("key", 0x243); c.Mouse.Light.Mode = "breath"; Config back = Config.Parse(c.Json()); Check("botões, níveis e luz ficam guardados", back.Mouse.Levels.Count == 1 && back.Mouse.Duties["4"].Key == 0x243 && back.Mouse.Light.Mode == "breath" && back.Mouse.Same(c.Mouse) && c.Mouse.Copy().Same(c.Mouse));
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-mesa-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                Check("os perfis de programas têm arquivo próprio", DeskBook.Edit(dir, delegate(DeskBook b) { b.Sheets.Add(s.For("Lua Torta", "lua.exe")); b.Sheets.Add(s.For("Outra", "lua.exe")); b.Macros.Add(new Tape { Name = "Pulo", Beats = new List<Beat> { new Beat(0, Beat.Down, 0x39, 0), new Beat(40, Beat.Up, 0x39, 0) } }); b.Macros.Add(new Tape { Name = "Vazia" }); }) && DeskBook.Read(dir).Sheets.Count == 1 && DeskBook.Read(dir).Of("lua.exe").Name == "Lua Torta" && DeskBook.Read(dir).Macros.Count == 1 && DeskBook.Read(dir).Macro("pulo") != null && DeskBook.Stamp(dir) != 0); File.WriteAllText(Path.Combine(dir, DeskBook.Name), "{estragado"); Check("arquivo estragado não derruba nada", DeskBook.Read(dir).Sheets.Count == 0);

                // macros
                List<Beat> raw = new List<Beat> { new Beat(500, Beat.Down, 0x1E, 0), new Beat(510, Beat.Move, 4, 4), new Beat(560, Beat.Up, 0x1E, 0), new Beat(900, Beat.Press, 0, 0), new Beat(950, Beat.Loose, 0, 0) }; List<Beat> neat = DeskBook.Neat(raw, 0, true); Check("a gravação da macro começa no zero e não leva o movimento nem o clique em Terminar", Beaten(neat) == "d30 u30" && neat[0].At == 0 && neat[1].At == 60); Check("todos os tempos iguais", DeskBook.Neat(raw, 25, false)[3].At == 75); Check("mudar uma espera empurra o resto", DeskBook.Wait(DeskBook.Neat(raw, 0, false), 1, 100)[2].At == 440); Check("tirar um passo leva a outra metade dele", Beaten(DeskBook.Without(DeskBook.Neat(raw, 0, false), 0)) == "p0 l0" && Beaten(DeskBook.Without(DeskBook.Neat(raw, 0, false), 3)) == "d30 u30");
                Check("atalho desce em ordem e sobe ao contrário", Beaten(Doer.Chord(0x643)) == "d29 d42 d46 u46 u42 u29"); Check("volume não tem lugar no teclado e vai pelo número", Doer.Place(0xAF) == (0x1000 | 0xAF) && Doer.Place(0x26) == 0x148);

                // the hands
                MouseSheet w = new MouseSheet(); w.Duties["4"] = Work("key", 0x243); w.Duties["5"] = Work("click", 1, null, 2); w.Duties["6"] = Work("macro", 0, "Pulo", 1); w.Duties["7"] = Work("text", 0, "oi"); w.Duties["8"] = Work("aim"); w.Duties["3"] = Work("macro", 0, "Pulo", 0); List<Beat> sent = new List<Beat>(); List<string> told = new List<string>(), aims = new List<string>(), wrote = new List<string>(); string no = null; Tape jump = new Tape { Name = "Pulo", Key = "mesa", Beats = new List<Beat> { new Beat(0, Beat.Down, 0x39, 0), new Beat(20, Beat.Up, 0x39, 0) } };
                Func<string> all = delegate { lock (sent) return Beaten(sent); }; Action none = delegate { lock (sent) sent.Clear(); }; using (Doer d = new Doer())
                {
                    d.For = w.For; d.Macro = delegate(string n) { return n == "Pulo" ? jump : null; }; d.Refuse = delegate { return no; }; d.Tell = delegate(string t) { told.Add(t); }; d.Aim = delegate(bool on) { aims.Add(on ? "sim" : "não"); }; d.Write = delegate(string t) { wrote.Add(t); }; d.Send = delegate(Beat b) { lock (sent) sent.Add(b); };
                    d.Press(4, true); d.Quiet(500); Check("a tecla fica presa enquanto o botão está preso", all() == "d29 d46"); d.Press(4, false); d.Quiet(500); Check("e sobe com ele", all() == "d29 d46 u46 u29"); none(); d.Press(5, true); d.Press(5, false); d.Quiet(500); Check("clique que fica preso até o próximo toque", all() == "p0"); d.Press(5, true); d.Press(5, false); d.Quiet(500); Check("e solta no segundo", all() == "p0 l0"); none();
                    d.Press(6, true); Check("macro repete enquanto segura", Soon(delegate { return all().Length > 30; })); d.Press(6, false); d.Quiet(500); Thread.Sleep(80); int had = all().Length; Thread.Sleep(150); Check("e para ao soltar, sem tecla presa", all().Length == had && all().EndsWith("u57")); none(); d.Press(3, true); d.Press(3, false); Check("macro de uma vez vai até o fim mesmo com toque curto", Soon(delegate { return all() == "d57 u57"; })); none();
                    no = "não pode"; d.Press(6, true); d.Press(7, true); d.Press(4, true); d.Press(4, false); d.Quiet(500); Check("onde macro não pode, ela não sai e a pessoa sabe; a tecla simples continua", all() == "d29 d46 u46 u29" && told.Count == 2 && wrote.Count == 0); no = null; d.Press(7, true); Check("texto", Soon(delegate { return wrote.Count == 1 && wrote[0] == "oi"; })); d.Press(8, true); d.Quiet(500); d.Press(8, false); d.Quiet(500); Check("mira só enquanto segura", string.Join(",", aims.ToArray()) == "sim,não"); none(); d.Press(5, true); d.Quiet(500); d.Loose(); d.Quiet(500); Check("trocar de programa solta tudo", all() == "p0 l0");
                }

                // the rules of the games
                File.WriteAllText(Path.Combine(dir, "BoxBox.nada"), ""); int game = 0, front = 7; string games = Path.Combine(dir, "jogos"), exe = Path.Combine(games, "Lua Torta", "lua.exe"); Directory.CreateDirectory(Path.GetDirectoryName(exe)); File.WriteAllText(exe, ""); Func<Referee> judge = delegate { Referee j = new Referee(delegate { return game; }, delegate { return new string[] { "lua-torta", "Lua Torta" }; }, dir); j.Before = delegate { return front; }; j.Place = delegate { return exe; }; return j; }; Duty play = Work("macro", 0, "Pulo");
                Check("fora de jogo a macro pode", judge().Why(play) == null); game = 7; string why = judge().Why(play); Check("em jogo sem o termo aceito, não", why != null && why.Contains("termo") && why.Contains("Lua Torta")); Plays.Edit(dir, delegate(Plays m) { m.Agreed["lua-torta"] = "hoje"; }); Check("com o termo aceito, pode", judge().Why(play) == null); Check("texto nunca, dentro do jogo", judge().Why(Work("text", 0, "oi")) != null); front = 9; Check("com outro programa na frente do jogo, pode", judge().Why(play) == null); front = 7; File.WriteAllText(Path.Combine(games, "Lua Torta", "EasyAntiCheat_Setup.exe"), ""); Shield.Forget(); why = judge().Why(play); Check("com anti-cheat, nem com o termo", why != null && why.Contains("anti-cheat")); Check("o programa da frente pelo nome do arquivo", judge().App == "lua.exe");
                Inside(dir);
            }
            finally { Directory.Delete(dir, true); }
            Speakers();
        }

        /// The memory of the mouse.
        static void Inside(string dir)
        {
            byte[] nine = System.Text.Encoding.ASCII.GetBytes("123456789\0\0"); Check("a soma é a do fabricante", Onboard.Sum(nine) == 0x29B1); bool pairs = true; for (int s = 1; s < 0x59; s++) { int u = Onboard.Usage(s); if (u != 0) pairs &= Onboard.Scan(u) == s; } Check("teclas do Windows viram as do USB e voltam", pairs && Onboard.Usage(0x1E) == 4 && Onboard.Usage(0x39) == 0x2C && Onboard.Usage(0x58) == 0x45 && Onboard.Usage(0x53) == 0x63 && Onboard.Usage(0x148) == 0x52 && Onboard.Usage(0x15B) == 0xE3 && Onboard.Scan(0xE0) == 0x1D);
            PretendGear g = Rememberer(); string file = Path.Combine(dir, "mouse-antes-teste.txt"); byte[] one = (byte[])g.Memory[1].Clone(), two = (byte[])g.Memory[2].Clone(); MouseWire m = MouseWire.Find(g); Onboard o = m == null ? null : m.Own; Check("reconhece a memória do mouse sem gravar nada", o != null && o.Size == 255 && o.Profiles == 5 && o.Buttons == 8 && g.Writes == 0 && Onboard.Whole(o.Read(1))); if (o == null) return;
            Tape t = new Tape { Name = "Pulo", Key = "mesa", Beats = new List<Beat> { new Beat(0, Beat.Down, 0x39, 0), new Beat(300, Beat.Up, 0x39, 0) } }; Func<string, Tape> macro = delegate(string n) { return n == "Pulo" ? t : null; }; MouseSheet w = new MouseSheet { Rate = 2, Dpi = 1600, Levels = new List<int> { 800, 1600 }, Aim = 400 }; w.Duties["4"] = Work("key", 0x643); w.Duties["5"] = Work("macro", 0, "Pulo", 1); w.Duties["6"] = Work("open", 0, @"C:\lua.exe"); w.Duties["7"] = Work("aim"); w.Light.Mode = "fixed"; w.Light.Color = "#FF8000"; w.Light.Rest = 2; w.Repair(); List<string> left = new List<string>(); string no = o.Save(w, macro, file, left); byte[] now = g.Memory[1];
            Check("grava, confere e guarda a cópia do que havia", no == null && Onboard.Whole(now) && File.Exists(file) && now[0] == 2 && now[1] == 1 && now[2] == 2 && (now[3] | now[4] << 8) == 800 && (now[7] | now[8] << 8) == 400 && now[9] == 0); Check("tecla com Ctrl e Shift, mira e botões que ficaram", now[44] == 0x80 && now[45] == 2 && now[46] == 3 && now[47] == 6 && now[56] == 0x90 && now[57] == 7 && now[32] == 0x80 && now[35] == 1); Check("o que o mouse não faz sozinho é dito", left.Count == 1 && left[0].Contains("6") && now[55] == one[55]);
            byte[] reel = g.Memory.ContainsKey(14) ? g.Memory[14] : new byte[255]; Check("a macro vai para uma parte que nenhum perfil usa", now[48] == 0 && now[49] == 14 && Onboard.Whole(reel) && BitConverter.ToString(reel, 0, 11) == "43-00-2C-40-01-2C-44-00-2C-02-FF" && g.Memory[15][0] == 7 && Bytes_(g.Memory[2], two)); Check("luz e tempo até apagar", now[208] == 1 && now[209] == 255 && now[210] == 128 && now[219] == 1 && now[30] == 120 && now[28] == 60);
            w.Duties.Remove("4"); o.Save(w, macro, file, new List<string>()); Check("botão que perdeu o trabalho volta ao que era", g.Memory[1][44] == 0x80 && g.Memory[1][45] == 1 && g.Memory[1][47] == 8); Check("devolver deixa cada byte como estava", o.Give(file) && Bytes_(g.Memory[1], one) && !File.Exists(file)); g.Broken = 1; no = o.Save(w, macro, file, new List<string>()); Check("gravação que volta diferente é dita, e a cópia fica", no != null && File.Exists(file)); g.Broken = -1; Check("e dá para devolver depois", o.Give(file) && Bytes_(g.Memory[1], one));
            w.Duties["5"].Mode = 0; List<Beat> many = new List<Beat>(); for (int i = 0; i < 60; i++) { many.Add(new Beat(i * 40, Beat.Down, 0x1E, 0)); many.Add(new Beat(i * 40 + 20, Beat.Up, 0x1E, 0)); } Check("macro que não cabe fica com o programa", Onboard.Reel(many, 0, 255) == null && Onboard.Reel(new List<Beat> { new Beat(0, Beat.Down, 0x10AF, 0) }, 0, 255) == null); g.Memory[1][40] ^= 1; g.Memory.Remove(0x101); Check("memória que não se entende não é tocada", o.Save(w, macro, file, new List<string>()) != null && !File.Exists(file)); PretendGear odd = new PretendGear(0x2201); Check("mouse sem memória não oferece gravar", MouseWire.Find(odd).Own == null);
        }
        static bool Bytes_(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        /// Buttons that speak, newer mice, lights of the older kind and more keyboards.
        static void Speakers()
        {
            PretendGear g = new PretendGear(0x2201, 0x8060, 0x8100, 0x8110, 0x1D4B); MouseWire m = MouseWire.Find(g); List<string> heard = new List<string>(); int woke = 0; m.Pressed = delegate(int k, bool d) { heard.Add(k + (d ? "+" : "-")); }; m.Woke = delegate { woke++; }; MouseSheet w = new MouseSheet(); w.Duties["4"] = Work("key", 0x243); Check("botão com trabalho do programa deixa de fazer o dele", m.Take(w) && g.Map[3] == 0 && g.Map[4] == 5 && g.Spy == 1 && g.Mode == 2); g.Says(0x8110, 0, 8); g.Says(0x8110, 0, 9); g.Says(0x8110, 0, 1); g.Says(0x8110, 0, 0); Check("e o mouse conta quando ele desce e sobe", string.Join(" ", heard.ToArray()) == "4+ 1+ 4- 1-"); g.Says(0x1D4B, 1); Check("mouse que acordou avisa", woke == 1); m.Free(); Check("no fim, os botões voltam", g.Map[3] == 4 && g.Spy == 0 && g.Mode == 1);
            g = new PretendGear(0x2202, 0x8061, 0x1B04) { Name = "Mouse Novo" }; m = MouseWire.Find(g); MouseState s = m == null ? new MouseState() : m.Read(); Check("mouse mais novo: resolução larga, taxa acima de 1000 e botões pelo nome", s.Low == 100 && s.High == 45000 && s.Step == 50 && s.Rate == 1 && string.Join(",", Array.ConvertAll<int, string>(s.Rates, delegate(int v) { return v.ToString(); })) == "8000,1,2,4,8" && string.Join(",", Array.ConvertAll<int, string>(s.Ids, delegate(int v) { return v.ToString("X"); })) == "52,53,56"); if (m == null) return;
            w = new MouseSheet { Dpi = 1630, Rate = 8000 }; w.Duties["83"] = Work("next"); w.Repair(); heard.Clear(); m.Pressed = delegate(int k, bool d) { heard.Add(k + (d ? "+" : "-")); }; Check("e obedece", m.Take(w) && g.Dpi == 1650 && g.Rate == 6 && g.Taken[0x53] && !g.Taken.ContainsKey(0x52) && m.Trouble == null); g.Says(0x1B04, 0, 0x53); g.Says(0x1B04); Check("botão com nome também conta", string.Join(" ", heard.ToArray()) == "83+ 83-"); m.Free(); Check("e devolve tudo", g.Dpi == 800 && g.Rate == 3 && !g.Taken[0x53]); Check("taxas ditas por segundo", MouseWire.Hertz(1) == 1000 && MouseWire.Hertz(8) == 125 && MouseWire.Hertz(4000) == 4000 && MouseWire.Hertz(0) == 0);

            g = new PretendGear(0x8070, 0x1004) { Name = "Teclado Inventado", Kind = 0 }; List<Logi> l = Logi.All(g); Check("luz do tipo antigo é achada pelo que o aparelho anuncia", l.Count == 1 && string.Join(",", Logi.Kinds(g, 1)) == "fixed,breath"); if (l.Count != 1) return; MouseLight light = new MouseLight { Mode = "breath", Color = "#0080FF", Period = 3000, Strength = 70 }; Check("respiração feita pelo próprio aparelho, sem gravar", l[0].Wear(light, false) && g.Effect == 2 && g.Colour[1] == 128 && g.Period == 3000 && g.Strength == 70 && g.Persist == 0 && g.Light == 1 && l[0].Kept); light.Mode = "cycle"; Check("efeito que ele não tem vira a cor parada", l[0].Wear(light, false) && g.Effect == 1); Check("apagado por falta de uso", l[0].Wear(light, true) && g.Colour[2] == 0); l[0].Free(); Check("e a luz volta a ser dele", g.Light == 0 && !l[0].Kept);
            Gear one = MouseWire.Look(g, 1); Check("outro aparelho: nome, tipo, bateria e luz", one != null && one.Name == "Teclado Inventado" && one.Kind == 0 && one.Percent == 64 && one.Lights.Length == 2); Check("receptor, cabo e Bluetooth falam a mesma língua", Logi.Speaks(new Hid.Port { Path = "hid#vid_046d&pid_c539", Page = 0xFF00, Usage = 2, Out = 20 }) && Logi.Speaks(new Hid.Port { Path = "hid#{1812}_dev_vid&02046d_pid&b034", Page = 0xFF43, Usage = 0x202, Out = 20 }) && !Logi.Speaks(new Hid.Port { Path = "hid#vid_046d&pid_0aaf", Page = 0xFF43, Usage = 0x702, Out = 20 }) && !Logi.Speaks(new Hid.Port { Path = "hid#vid_1234&pid_c539", Page = 0xFF00, Usage = 2, Out = 20 }));

            g = new PretendGear(0x8070) { Name = "Mouse Solto" }; double idle = 0; Lamps lamps = new Lamps(); lamps.Idle = delegate { return idle; }; lamps.Find = delegate { List<ILamp> f = new List<ILamp>(); foreach (Logi x in Logi.All(g)) f.Add(x); f.Add(new PretendLamp()); return f; }; try
            {
                light = new MouseLight { Mode = "fixed", Color = "#00FF00", Rest = 5 }; lamps.Own(light, "Mouse Solto"); Check("a luz escolhida chega ao mouse sem seguir o teclado", Soon(delegate { return g.Light == 1 && g.Colour[1] == 255; }) && lamps.Story == null); idle = 400; Check("sem ninguém, apaga no tempo escolhido", Soon(delegate { return g.Colour[1] == 0; })); idle = 0; Check("e volta com a pessoa", Soon(delegate { return g.Colour[1] == 255; })); lamps.Own(null, null); Check("sem escolha, a luz é do mouse", Soon(delegate { return g.Light == 0; }));
            }
            finally { lamps.Dispose(); }
            Family();
        }
        /// A newer keyboard of the same family: three groups of settings, the second one in use.
        sealed class PretendNewer : Logi.IWire
        {
            public byte[] Kept = new byte[256]; public int Writes; readonly Queue<byte[]> say = new Queue<byte[]>(); public PretendNewer() { Kept[0] = 1; new byte[] { 5, 3, 2, 0, 0, 10, 20, 30 }.CopyTo(Kept, 0x41); } public void Close() { } public byte[] Hear(int ms) { return say.Count > 0 ? say.Dequeue() : null; }
            public void Send(byte[] b) { byte[] r = new byte[64]; r[0] = 4; r[3] = b[3]; int at = b[5] | b[6] << 8; if (b[3] == 5) Array.Copy(Kept, at, r, 8, b[4]); if (b[3] == 6) { Array.Copy(b, 8, Kept, at, b[4]); Writes++; } say.Enqueue(r); }
        }
        static void Family()
        {
            string file = Path.Combine(Path.GetTempPath(), "boxbox-teclado-" + Guid.NewGuid() + ".txt"); try
            {
                PretendNewer b = new PretendNewer(); Sonix k = Sonix.Open(b, "", file, true); Check("teclado mais novo da família é lido no grupo em uso", k != null && b.Writes == 0); if (k == null) return; Check("a cor vai só para esse grupo", k.Set(new Rgb[] { new Rgb(), new Rgb(1, 0, 0), new Rgb() }) && b.Kept[0x41] == 6 && b.Kept[0x46] == 255 && b.Kept[0] == 1 && b.Kept[1] == 0 && b.Kept[0x81] == 0); k.Free(); Check("e volta ao que era", b.Kept[0x41] == 5 && b.Kept[0x46] == 10 && !File.Exists(file)); b.Kept[0] = 9; Check("resposta sem sentido deixa o teclado em paz", Sonix.Open(b, "", file, true) == null);
                Func<string, Hid.Port> at = delegate(string id) { return new Hid.Port { Path = "hid#vid_" + id.Substring(0, 4) + "&pid_" + id.Substring(5) + "&mi_01", Page = 0xFF1C, Usage = 0x92, Out = 64 }; }; Check("a família é reconhecida e cada modelo tem a sua cópia", Sonix.Mine(at("320F:5000")) && Sonix.Mine(at("0C45:652F")) && Sonix.Newer(at("320F:5055")) && !Sonix.Newer(at("0C45:5004")) && Sonix.NoteFor(at("0C45:5004")) == Sonix.Note && Sonix.NoteFor(at("320F:5000")) != Sonix.Note);
            }
            finally { File.Delete(file); }
        }
    }
}
