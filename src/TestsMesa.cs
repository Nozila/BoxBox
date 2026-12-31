using System;
using System.Collections.Generic;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A keyboard with QMK that exists only here. Anything it was not supposed to be told is counted.
        sealed class PretendKeyboard : Logi.IWire
        {
            public int Version = 12, Strange, Sent; public byte Channel = 3, Strength = 180, Effect = 9, Hue = 30, Full = 200; public bool Closed; readonly Queue<byte[]> say = new Queue<byte[]>(); public void Close() { Closed = true; } public byte[] Hear(int ms) { return say.Count > 0 ? say.Dequeue() : null; }
            public void Send(byte[] b)
            {
                byte[] r = (byte[])b.Clone(); if (b.Length != 33 || b[0] != 0) { Strange++; return; } if (b[1] == 1) { r[2] = (byte)(Version >> 8); r[3] = (byte)Version; } else if (b[1] != 7 && b[1] != 8) { Strange++; r[1] = 0xFF; } else if (b[2] != Channel) r[1] = 0xFF;
                else if (b[1] == 8) { if (b[3] == 1) r[4] = Strength; else if (b[3] == 2) r[4] = Effect; else if (b[3] == 4) { r[4] = Hue; r[5] = Full; } else Strange++; } else { Sent++; if (b[3] == 1) Strength = b[4]; else if (b[3] == 2) Effect = b[4]; else if (b[3] == 4) { Hue = b[4]; Full = b[5]; } else Strange++; } say.Enqueue(r);
            }
        }
        static bool Close_(double a, double b) { return Math.Abs(a - b) < .0001; }
        static void Mesa_()
        {
            // equal steps
            Check("ritmo: o próximo passo é um passo depois", Close_(Metre.Next(1, 1.02, .1), 1.1)); Check("ritmo: atraso pula passos e volta à mesma grade", Close_(Metre.Next(1, 1.35, .1), 1.4) && Close_(Metre.Next(1, 3.01, .1), 3.1)); Random dice = new Random(7); double due = 0, now = 0; bool grid = true, ahead = true; for (int i = 0; i < 500; i++) { now += dice.NextDouble() * .2; due = Metre.Next(due, now, 1 / 15.0); grid &= Close_(due * 15, Math.Round(due * 15)); ahead &= due > now; now = due + dice.NextDouble() * .01; } Check("ritmo: com o computador ocupado, nenhum passo sai da grade", grid && ahead);
            using (AutoResetEvent bell = new AutoResetEvent(false)) using (Metre m = new Metre(bell)) { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); bool called = m.Wait(.05); Check("ritmo: espera dormindo até a hora", !called && w.ElapsedMilliseconds >= 45); bell.Set(); Check("ritmo: e acorda antes quando é chamado", m.Wait(5)); }
            Check("ritmo: arco-íris lento não repete a mesma cor, e o rápido fica no pedido", Repose.Even(30, "wave", 0, 1) < 13 && Repose.Even(30, "wave", 0, 1) >= 8 && Repose.Even(30, "wave", 80, 1) == 30 && Repose.Even(3, "wave", 0, 1) == 3 && Repose.Even(30, "fire", 0, 1) == 30);

            // the open standard of Windows
            HashSet<int> pairs = new HashSet<int>(); Action<int, int[]> has = delegate(int report, int[] l) { foreach (int u in l) pairs.Add(report << 16 | u); }; has(1, new int[] { 3, 4, 5, 6, 7, 8 }); has(2, new int[] { 0x21 }); has(3, new int[] { 0x21, 0x23, 0x24, 0x25, 0x27, 0x26 }); has(4, new int[] { 3, 0x55, 0x21, 0x51, 0x52, 0x53, 0x54 }); has(5, new int[] { 0x55, 0x61, 0x62, 0x51, 0x52, 0x53, 0x54 }); has(6, new int[] { 0x71 }); Dictionary<int, int> slots = new Dictionary<int, int>(); slots[2] = 1; slots[3] = 1; slots[4] = 8; Check("luz do Windows: cada relatório é achado, mesmo com a contagem em dois deles", BitConverter.ToString(Row.Sort(pairs, slots)) == "01-02-03-04-05-06"); slots[4] = 4; Check("luz do Windows: formato diferente do conhecido não é usado luz por luz", Row.Sort(pairs, slots)[3] == 0);
            Rgb[] zones = { Rgb.Hsv(.9, 1, 1), Rgb.Hsv(.1, 1, 1), Rgb.Hsv(.3, 1, 1) }; Check("luz do Windows: entre duas cores vai pelo caminho curto, sem cinza", Lamps.Far(new Rgb[] { Row.Between(zones, .25) }, new Rgb[] { Rgb.Hsv(0, 1, 1) }) <= 1 && Lamps.Far(new Rgb[] { Row.Between(zones, 1) }, new Rgb[] { zones[2] }) <= 1 && Lamps.Far(new Rgb[] { Row.Between(zones, 0) }, new Rgb[] { zones[0] }) <= 1);
            Rgb[] many = new Rgb[300]; many[299] = new Rgb(1, 0, 0); many[2] = new Rgb(0, 0, 1); byte[] eight = Row.Eight(51, 4, new List<int> { 2, 299 }, many, true); Check("luz do Windows: várias luzes de uma vez", eight.Length == 51 && eight[0] == 4 && eight[1] == 2 && eight[2] == 1 && eight[3] == 2 && eight[5] == 43 && eight[6] == 1 && eight[19] == 0 && eight[21] == 255 && eight[22] == 255 && eight[23] == 255 && eight[25] == 0 && eight[26] == 255);

            // keyboards with the open firmware
            PretendKeyboard k = new PretendKeyboard(); Via v = Via.Open(k, ""); Check("QMK: lê o teclado sem mudar nada", v != null && k.Sent == 0 && k.Strange == 0); if (v == null) return; Rgb[] f = { new Rgb(), new Rgb(1, 0, 0), new Rgb() }; Check("QMK: cor parada, com a cor do meio", v.Set(f) && k.Effect == 1 && k.Hue == 0 && k.Full == 255 && k.Strength == 255); int sent = k.Sent; Check("QMK: a mesma cor não é mandada de novo", v.Set(f) && k.Sent == sent); v.Free(); Check("QMK: devolve como estava, sem gravar nem mandar comando de fora da lista", k.Effect == 9 && k.Hue == 30 && k.Full == 200 && k.Strength == 180 && k.Strange == 0);
            k = new PretendKeyboard { Channel = 2 }; Check("QMK: fita de luz também", Via.Open(k, "") != null && k.Strange == 0); Check("QMK: versão que não conheço fica em paz", Via.Open(new PretendKeyboard { Version = 14 }, "") == null && Via.Open(new PretendKeyboard { Version = 9 }, "") == null && Via.Open(new PretendKeyboard { Channel = 5 }, "") == null); Check("QMK: só a porta certa", Via.Mine(new Hid.Port { Page = 0xFF60, Usage = 0x61, Out = 33 }) && !Via.Mine(new Hid.Port { Page = 0xFF60, Usage = 0x62, Out = 33 }));

            // who follows
            LampTaste t = new LampTaste { Light = 50, Warm = 40 }; Rgb c = t.Fit(new Rgb(1, 1, 1)); Check("acerto de cor: força e tom", Close_(c.R, .5) && Close_(c.G, .5) && Close_(c.B, .3)); t = new LampTaste { Light = 5, Warm = -90 }; t.Repair(); Check("acerto de cor tem limite", t.Light == 20 && t.Warm == -40); Config g = new Config(); g.Repair(); g.Lamps["Mouse"] = new LampTaste { On = false, Light = 70 }; g.Lamps["Nada"] = null; g.Repair(); g = Config.Parse(g.Json()); Check("e fica guardado", g.Lamps.Count == 1 && !g.Lamps["Mouse"].On && g.Lamps["Mouse"].Light == 70);
            PretendYeti y = new PretendYeti(); PretendLamp p = new PretendLamp(); Lamps s = new Lamps(); s.Idle = delegate { return 0; }; s.Dark = delegate { return false; }; s.Plugged = delegate { return 1; }; s.Find = delegate { return new List<ILamp> { p, new Blue(delegate { return YetiMic.Open(y); }) }; }; try
            {
                s.Show(new Rgb[] { new Rgb(1, 1, 1), new Rgb(1, 1, 1), new Rgb(1, 1, 1) }); s.Enable(true); Check("mesma cor: o microfone só entra quando a pessoa escolhe", Soon(delegate { return p.Sets > 0 && s.Seen.Length == 2; }) && !Array.Find(s.Seen, delegate(LampSeen x) { return x.Kind == "mic"; }).On && y.Painted.Count == 0);
                Dictionary<string, LampTaste> all = new Dictionary<string, LampTaste>(); all[Blue.Called] = new LampTaste(); all[p.Name] = new LampTaste { On = false }; s.Taste(all); Check("mesma cor: quem saiu volta à luz dele", Soon(delegate { return p.Frees > 0; })); Thread.Sleep(900); Check("mesma cor: no mudo, o vermelho do microfone fica", y.Painted.Count == 0); y.Muted = 0; s.Show(new Rgb[] { new Rgb(0, 0, 1), new Rgb(0, 0, 1), new Rgb(0, 0, 1) }); Check("mesma cor: sem mudo, a cor chega", Soon(delegate { lock (y.Painted) return y.Painted.Count >= 2; }) && y.Painted[0].Contains("0,0,255")); int sets = p.Sets; all[p.Name].On = true; all[p.Name].Light = 50; s.Taste(all); Check("mesma cor: quem voltou recebe a cor já acertada", Soon(delegate { return p.Sets > sets; }) && p.Last[0].Byte(2) == 128);
            }
            finally { s.Dispose(); }
            Layers_(); Touch_();
        }
        /// The second work of the buttons, the screens and the battery.
        static void Layers_()
        {
            MouseSheet w = new MouseSheet(); w.Duties["6"] = Work("shift"); w.Second["4"] = Work("key", 0x243); w.Second["1"] = Work("key", 0x243); w.Second["6"] = Work("next"); w.Second["5"] = Work("shift"); w.Repair(); Check("segunda camada: os dois cliques e o próprio botão dela ficam iguais", w.Second.Count == 1 && w.Layered && w.For(4, true).Key == 0x243 && w.For(4, false) == null && w.For(6, true).Kind == "shift"); MouseSheet other = w.For("Lua Torta", "lua.exe"); Check("segunda camada vai junto para o perfil de um jogo", other.Second.Count == 1 && other.Layered);
            PretendGear g = new PretendGear(0x2201, 0x8060, 0x8100, 0x8110); MouseWire m = MouseWire.Find(g); Check("segunda camada: solto, o botão faz o dele", m != null && m.Take(w) && g.Map[3] == 4 && g.Map[5] == 0); if (m == null) return; Check("segunda camada: preso, o botão para de fazer o dele, e volta ao soltar", m.Shift(w, true) && g.Map[3] == 0 && g.Map[0] == 1 && g.Map[4] == 5 && m.Shift(w, false) && g.Map[3] == 4); m.Shift(w, true); m.Free(); Check("segunda camada: no fim tudo volta", g.Map[3] == 4 && g.Map[5] == 6);
            List<Beat> sent = new List<Beat>(); bool layer = false; Func<string> all = delegate { lock (sent) return Beaten(sent); }; using (Doer d = new Doer()) { d.For = delegate(int b) { return w.For(b, layer); }; d.Layer = delegate(bool on) { layer = on; }; d.Send = delegate(Beat b) { lock (sent) sent.Add(b); }; d.Press(4, true); d.Press(4, false); d.Quiet(500); Check("segunda camada: sem o botão dela, nada é feito pelo programa", all() == ""); d.Press(6, true); d.Press(4, true); d.Press(6, false); d.Press(4, false); d.Quiet(500); Check("segunda camada: soltar na ordem trocada não deixa tecla presa", all() == "d29 d46 u46 u29" && !layer); d.Press(6, true); d.Quiet(500); d.Loose(); d.Quiet(500); Check("segunda camada: trocar de programa solta", !layer); }

            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "boxbox-mesa-" + Guid.NewGuid() + ".txt"); try
            {
                g = Rememberer(); byte[] was = (byte[])g.Memory[1].Clone(); Onboard o = MouseWire.Find(g).Own; w.Light.Mode = "breath"; w.Light.Curve = 3; w.Repair(); List<string> left = new List<string>(); string no = o.Save(w, delegate { return null; }, file, left); byte[] n = g.Memory[1]; Check("segunda camada na memória do mouse, cada botão no lugar dele", no == null && left.Count == 0 && n[52] == 0x90 && n[53] == 0x0B && n[108] == 0x80 && n[109] == 2 && n[110] == 1 && n[111] == 6 && n[112] == n[48] && n[115] == n[51] && Onboard.Whole(n)); Check("curva da respiração", n[208] == 0x0A && n[214] == 3); Check("e devolver deixa como estava", o.Give(file) && Bytes_(g.Memory[1], was));
            }
            finally { System.IO.File.Delete(file); }
            Check("mouse no fim da bateria não é gravado", Mice.Faint(new MouseState { Percent = 6, Power = 0 }) && !Mice.Faint(new MouseState { Percent = 6, Power = 1 }) && !Mice.Faint(new MouseState { Percent = 40, Power = 0 }) && !Mice.Faint(new MouseState()));

            PretendRodent r = new PretendRodent(); string at = "AAA0001"; Mice k = new Mice(null); k.Holding = k.Seldom = 60; k.Idle = delegate { return 0; }; k.Hub = delegate { return false; }; k.Under = delegate { return at; }; k.Find = delegate { return MouseWire.Find(r); }; try { MouseSetup u = Wish(1600, 1); u.Screens["BBB0002"] = 400; k.Apply(u); Check("sensibilidade por tela: na outra, a de sempre", Soon(delegate { return r.Dpi == 1600; })); at = "BBB0002"; Check("sensibilidade por tela: muda ao passar para ela", Soon(delegate { return r.Dpi == 400; })); at = "AAA0001"; Check("sensibilidade por tela: e volta", Soon(delegate { return r.Dpi == 1600; })); } finally { k.Dispose(); } Check("tela reconhecida pelo modelo, sem número de série", Nearby.Model(@"MONITOR\abc1234\{4d36e96e}\0001") == "ABC1234" && Nearby.Model("") == null);

            Ebb e = new Ebb(); DateTime day = new DateTime(2026, 5, 20); MouseState b_ = new MouseState { Percent = 80, Power = 0 }; double hours = e.Take(b_, true, day, null); bool early = hours == -1; for (int i = 1; i <= 120; i++) { b_.Percent = 80 - i / 12; hours = e.Take(b_, true, day.AddMinutes(i), null); if (i == 30) early &= hours == -1; } Check("horas de bateria: só depois de medir, e pelo ritmo de verdade (" + hours.ToString("0.0") + ")", early && Close_(hours, 14)); for (int i = 1; i <= 60; i++) hours = e.Take(b_, false, day.AddMinutes(120 + i), null); Check("horas de bateria: parado não conta como uso", Close_(hours, 14)); b_.Power = 1; Check("horas de bateria: no cabo não diz nada", e.Take(b_, true, day.AddHours(5), null) == -1);

            MouseSheet s = new MouseSheet(); Func<int, int> near = delegate(int v) { return v; }; Ui.Ready_(s, "next", 1600, near); s.Repair(); Check("próxima sensibilidade já vem com a lista", s.Levels.Count == 3 && s.Levels[0] == 800 && s.Dpi == 1600); Ui.Ready_(s, "aim", 1600, near); Check("mira já vem com a dela", s.Aim == 800); Check("página: a segunda camada recusa o que não faz sentido", !Ui.Under_(s, 1, "key", Work("key", 0x243)) && !Ui.Under_(s, 4, "none", null) && Ui.Under_(s, 4, "key", Work("key", 0x243)) && s.Second.Count == 1 && Ui.Under_(s, 4, "", null) && s.Second.Count == 0);
            Check("desenho: cada parte é um botão deste mouse, ou nenhum", Ui.PartId(3, new int[] { 1, 2, 3, 4, 5 }) == 5 && Ui.PartId(4, new int[] { 1, 2, 3, 4, 5 }) == 4 && Ui.PartId(4, new int[] { 1, 2, 3 }) == 0 && Ui.PartId(0, new int[] { 0x52, 0x53 }) == 0 && Ui.PartId(4, new int[] { 0x52, 0x53 }) == 0x53 && Ui.PartId(0, new int[0]) == 0);
        }
    }
}
