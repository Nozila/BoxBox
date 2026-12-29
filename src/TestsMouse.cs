using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A wireless mouse that exists only here, number 1 behind its receiver. It starts obeying its own memory, as a real one does.
        sealed class PretendRodent : Logi.IWire
        {
            public int Mode = 1, Dpi = 3000, Rate = 1, Volts = 3824, Flags, Saved, Sent, Changes, Percent = -1; public byte[] List = { 0, 0, 0x64, 0xE0, 0x32, 0x64, 0 }, Map = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }; public bool Asleep, NoHost, NoDpi, NoMemory, Closed, Slow; readonly Queue<byte[]> say = new Queue<byte[]>();
            static readonly int[] have = { 0x0001, 0x0005, 0x1001, 0x2201, 0x8060, 0x8100, 0x8110, 0x1004 };
            public void Close() { Closed = true; } public byte[] Hear(int ms) { lock (say) return say.Count > 0 ? say.Dequeue() : null; }
            /// It lost the power for a moment: what was not in its memory is gone.
            public void Slept() { Mode = 1; Dpi = 3000; Rate = 1; for (int i = 0; i < Map.Length; i++) Map[i] = (byte)(i + 1); }
            public void Send(byte[] b)
            {
                Sent++; if (Asleep || b[1] != 1) return; int fn = b[3] >> 4; byte[] p = new byte[16]; bool no = false; int f = b[2] == 0 ? 0 : b[2] <= have.Length ? have[b[2] - 1] : -1;
                if (f == 0 && fn == 1) { p[0] = 4; p[1] = 2; p[2] = b[6]; } else if (f == 0) { int want = b[4] << 8 | b[5]; if (want == 0x8100 && NoMemory || want == 0x1004 && Percent < 0) want = -1; p[0] = (byte)(Array.IndexOf(have, want) + 1); }
                else if (f == 5) { byte[] n = System.Text.Encoding.ASCII.GetBytes("Mouse Inventado"); if (fn == 0) p[0] = (byte)n.Length; else Array.Copy(n, b[4], p, 0, Math.Min(16, n.Length - b[4])); }
                else if (f == 0x1001) { p[0] = (byte)(Volts >> 8); p[1] = (byte)Volts; p[2] = (byte)Flags; } else if (f == 0x1004 && fn == 1) { p[0] = (byte)Percent; }
                else if (f == 0x2201 && fn == 1) Array.Copy(List, p, List.Length); else if (f == 0x2201 && fn == 2) { p[1] = (byte)(Dpi >> 8); p[2] = (byte)Dpi; p[3] = 3; p[4] = 0x20; }
                else if (f == 0x2201 && fn == 3) { if (NoDpi) no = true; else { Changes++; Dpi = b[5] << 8 | b[6]; p[1] = b[5]; p[2] = b[6]; } }
                else if (f == 0x8060 && fn == 0) p[0] = 0x8B; else if (f == 0x8060 && fn == 1) p[0] = (byte)Rate; else if (f == 0x8060 && fn == 2) { if (Mode == 1 && !NoMemory) no = true; else { Changes++; Rate = b[4]; } }
                else if (f == 0x8100 && fn == 2) p[0] = (byte)Mode; else if (f == 0x8100 && fn == 1) { if (NoHost && b[4] == 2) no = true; else { Changes++; if (Mode != b[4]) { Mode = b[4]; Dpi = Mode == 2 ? 800 : 3000; Rate = Mode == 2 ? 8 : 1; } } } else if (f == 0x8100 && fn >= 5 && fn <= 8) Saved++;
                else if (f == 0x8110 && fn == 0) p[0] = (byte)Map.Length; else if (f == 0x8110 && fn == 3) Array.Copy(Map, p, Map.Length); else if (f == 0x8110 && fn == 4) { if (Mode != 2 && !NoMemory) no = true; else { Changes++; Array.Copy(b, 4, Map, 0, Map.Length); } }
                else no = true; byte[] r = new byte[20]; Array.Copy(b, r, 4); if (no) { r[2] = 0xFF; r[3] = b[2]; r[4] = b[3]; r[5] = 5; } else Array.Copy(p, 0, r, 4, 16); lock (say) { say.Enqueue(new byte[] { 0x11, 1, 4, 0, 1, 2, 3, 4 }); say.Enqueue(r); } if (Slow) Thread.Sleep(1); // first something it says by itself, that is no answer; Slow: the time of the radio, when another question could get in between
            }
        }
        /// The microphone, which hands over each answer only when the next question arrives, with old bytes left at the end of it.
        sealed class PretendYeti : Logi.IWire
        {
            public byte Muted = 1, Gain = 40, Phones = 55, Pattern = 2, Blend = 30; public int Changes; public readonly List<string> Painted = new List<string>(); byte[] held; readonly Queue<byte[]> say = new Queue<byte[]>(); static readonly int[] have = { 0x0001, 0x0003, 0x0005, 0x8070, 0x8330, 0x8350, 0x8360, 0x8370 };
            public void Close() { } public byte[] Hear(int ms) { return say.Count > 0 ? say.Dequeue() : null; }
            public void Send(byte[] b)
            {
                if (held != null) say.Enqueue(held); byte[] r = new byte[20], p = new byte[16]; for (int i = 0; i < 16; i++) p[i] = 0x69; Array.Copy(b, r, 4); int fn = b[3] >> 4, f = b[2] == 0 ? 0 : have[b[2] - 1]; bool no = false;
                if (f == 0) { p[0] = fn == 1 ? (byte)4 : (byte)(Array.IndexOf(have, b[4] << 8 | b[5]) + 1); } else if (f == 1) { if (fn == 0) p[0] = 8; else if (b[4] == 0) no = true; else { p[0] = (byte)(have[b[4] - 1] >> 8); p[1] = (byte)have[b[4] - 1]; } }
                else if (f == 0x8070) { if (fn == 0) p[0] = 2; else if (fn == 1) p[3] = 2; else if (fn == 2) { p[0] = b[4]; p[1] = b[5]; p[2] = 0; p[3] = (byte)(b[5] == 1 ? 1 : 3); } else if (fn == 3) Painted.Add(b[4] + ":" + b[5] + ":" + b[6] + "," + b[7] + "," + b[8] + ":" + b[16]); else no = true; }
                else if (f == 0x8330) { if (fn == 2) { Pattern = b[4]; Changes++; } p[0] = Pattern; } else if (f == 0x8350) { if (b[4] == 1) { Blend = b[6]; Changes++; } p[0] = b[4]; p[1] = 0; p[2] = Blend; }
                else if (fn == 2) { p[0] = 0; p[1] = b[5]; bool yes = f == 0x8370 && b[5] == 0; p[2] = yes ? (byte)0 : (byte)2; p[3] = yes ? Muted : f == 0x8370 ? Gain : Phones; } else if (fn == 3) { p[0] = 0; p[1] = b[5]; p[2] = b[6]; Changes++; if (f == 0x8360) Phones = b[6]; else if (b[5] == 0) Muted = b[6]; else Gain = b[6]; } else no = true;
                if (no) { r[2] = 0xFF; r[3] = b[2]; r[4] = b[3]; r[5] = 2; } else Array.Copy(p, 0, r, 4, 16); held = r;
            }
        }
        static MouseSetup Wish(int dpi, int rate, params int[] buttons) { MouseSetup s = new MouseSetup(); s.On = true; s.Dpi = dpi; s.Rate = rate; s.Buttons = buttons.Length == 0 ? null : new List<int>(buttons); return s; }

        static void Rodents()
        {
            bool down = true; for (int v = 3400; v < 4300; v++) down &= MouseWire.Percent(v) <= MouseWire.Percent(v + 1); Check("bateria pela tensão: pontos da curva, sempre crescente", down && MouseWire.Percent(4186) == 100 && MouseWire.Percent(3811) == 50 && MouseWire.Percent(3824) == 53 && MouseWire.Percent(3671) == 10 && MouseWire.Percent(3400) == 0); Check("tensão impossível não vira porcentagem", MouseWire.Percent(0) == -1 && MouseWire.Percent(65535) == -1);
            int low, high, step; int[] exact; bool ok = MouseWire.Values(new byte[] { 0, 0, 0x64, 0xE0, 0x32, 0x64, 0, 0 }, out low, out high, out step, out exact); Check("sensibilidade em faixa: 100 a 25600, de 50 em 50", ok && low == 100 && high == 25600 && step == 50 && exact.Length == 0); Check("valor pedido vai para o mais perto da faixa", MouseWire.Near(1630, low, high, step, exact) == 1650 && MouseWire.Near(5, low, high, step, exact) == 100 && MouseWire.Near(99999, low, high, step, exact) == 25600);
            ok = MouseWire.Values(new byte[] { 0, 0x03, 0x20, 0x06, 0x40, 0x01, 0x90, 0, 0 }, out low, out high, out step, out exact); Check("sensibilidade em valores fixos", ok && step == 0 && string.Join(",", Array.ConvertAll<int, string>(exact, delegate(int v) { return v.ToString(); })) == "400,800,1600" && MouseWire.Near(1100, low, high, step, exact) == 800); Check("lista vazia não vira faixa", !MouseWire.Values(new byte[16], out low, out high, out step, out exact)); Check("taxas de resposta de 1, 2, 4 e 8 ms", string.Join(",", Array.ConvertAll<int, string>(MouseWire.Every(0x8B), delegate(int v) { return v.ToString(); })) == "1,2,4,8");

            PretendRodent r = new PretendRodent(); MouseWire m = MouseWire.Find(r); MouseState s = m == null ? null : m.Read(); Check("lê bateria, sensibilidade, taxa, modo e botões", s != null && s.Name == "Mouse Inventado" && s.Percent == 53 && s.Power == 0 && !s.Exact && s.Dpi == 3000 && s.High == 25600 && s.Rate == 1 && s.Mode == 1 && s.Buttons.Length == 12 && !s.Held); Check("ler não muda nada no mouse", r.Changes == 0 && r.Saved == 0); if (s == null) return;
            r.Flags = 0x80; s = m.Read(); Check("no cabo, a tensão não vira porcentagem", s.Power == 1 && s.Percent == -1 && s.Millivolts == 3824); r.Flags = 0x81; Check("carga completa", m.Read().Power == 2); r.Flags = 0; r.Percent = 71; s = MouseWire.Find(r).Read(); Check("mouse que informa a porcentagem não é estimado", s.Percent == 71 && s.Exact); r.Percent = -1;

            Check("aplica as escolhas e confere lendo de volta", m.Take(Wish(1630, 2, 1, 2, 3, 5, 4)) && r.Mode == 2 && r.Dpi == 1650 && r.Rate == 2 && r.Map[3] == 5 && r.Map[4] == 4 && r.Map[11] == 12 && m.Read().Held && m.Read().Trouble == null); int n = r.Changes; m.Take(Wish(1630, 2, 1, 2, 3, 5, 4)); Check("o que já está certo não é mandado de novo", r.Changes == n);
            r.Slept(); Check("mouse que dormiu e esqueceu recebe tudo de novo", m.Take(Wish(1630, 2)) && r.Mode == 2 && r.Dpi == 1650); Check("no fim, tudo volta ao que era", m.Free() && r.Mode == 1 && r.Dpi == 3000 && r.Rate == 1 && r.Map[3] == 4 && r.Map[4] == 5 && !m.Read().Held); Check("a memória do mouse nunca é gravada", r.Saved == 0);
            m.Take(Wish(0, 0)); Check("sem escolher nada, o ponteiro continua igual", r.Mode == 2 && r.Dpi == 3000 && r.Rate == 1); m.Free();
            r = new PretendRodent { Mode = 2, Dpi = 900 }; m = MouseWire.Find(r); m.Take(Wish(1600, 1)); m.Free(); Check("comando esquecido por um programa que fechou volta para o mouse", r.Mode == 1);
            r = new PretendRodent { NoHost = true }; m = MouseWire.Find(r); m.Take(Wish(800, 1)); n = r.Changes; m.Take(Wish(800, 1)); s = m.Read(); Check("mouse que recusa o comando fica como estava, e a tela conta", r.Dpi == 3000 && r.Mode == 1 && s.Trouble != null && !s.Held && r.Changes == n); m.Free(); Check("desligar limpa o aviso", m.Read().Trouble == null);
            r = new PretendRodent { NoDpi = true }; m = MouseWire.Find(r); m.Take(Wish(1600, 2)); s = m.Read(); Check("recusa só da sensibilidade é dita pelo nome", s.Trouble != null && s.Trouble.Contains("sensibilidade") && !s.Trouble.Contains("taxa") && r.Rate == 2);
            r = new PretendRodent { NoMemory = true }; m = MouseWire.Find(r); m.Take(Wish(1600, 2)); Check("mouse sem memória própria também obedece", r.Dpi == 1600 && r.Rate == 2 && m.Read().Mode == -1); m.Free(); Check("e recebe os valores de volta", r.Dpi == 3000 && r.Rate == 1);
            r.Asleep = true; Check("mouse dormindo não inventa leitura nem aceita escolha", m.Read() == null && !m.Take(Wish(400, 1)) && MouseWire.Find(r) == null); Check("nunca fica sem os dois cliques", Ui.Rewired(null, 12, 0, 0) == null && Ui.Rewired(null, 12, 1, 1) == null && Ui.Rewired(null, 12, 3, 5)[3] == 5 && !MouseWire.Safe(new List<int> { 1, 3 }) && !MouseWire.Safe(new List<int> { 1, 2, 99 }));
            Config c = new Config(); c.Repair(); Check("nada é mudado no mouse até a pessoa ligar", !c.Mouse.On && c.Mouse.Low); c.Mouse = Wish(1600, 2, 1, 1); c.Repair(); Check("escolha de botões estragada no arquivo é ignorada", c.Mouse.Buttons == null && c.Mouse.Dpi == 1600 && Config.Parse(c.Json()).Mouse.Dpi == 1600); c.Areas = new List<string> { "day" }; Check("sem o setor Computador, o mouse fica em paz", !c.Working().Mouse.On && !c.Working().Mouse.Low && c.Mouse.On);

            r = new PretendRodent { Slow = true }; m = MouseWire.Find(r); int wrong = 0; Thread[] two = new Thread[2]; for (int i = 0; i < 2; i++) { int who = i; two[i] = new Thread((ThreadStart)delegate { for (int k = 0; k < 40; k++) { byte[] p = who == 0 ? Logi.Ask(r, 1, 4, 2, 0) : Logi.Ask(r, 1, 3, 0); if (p == null || (who == 0 ? (p[1] << 8 | p[2]) != 3000 : (p[0] << 8 | p[1]) != 3824)) Interlocked.Increment(ref wrong); } }); two[i].Start(); } foreach (Thread t in two) t.Join(); Check("dois perguntando ao mesmo tempo: cada um recebe a sua resposta (" + wrong + " erradas)", wrong == 0);
            Keeper(); Yetis(); Desks();
        }
        /// The thread that follows the mouse: when it asks, when it stays quiet and what it leaves behind.
        static void Keeper()
        {
            PretendRodent r = new PretendRodent(); double idle = 0; bool hub = false; int weak = 0; string name = "BoxBox.Teste." + Guid.NewGuid(); using (MiceBoard host = new MiceBoard(name, true)) using (MiceBoard window = new MiceBoard(name, false))
            {
                Mice k = new Mice(host); k.Often = k.Holding = k.Seldom = 60; k.Idle = delegate { return idle; }; k.Hub = delegate { return hub; }; k.Find = delegate { return MouseWire.Find(r); }; k.Weak = delegate { weak++; }; try
                {
                    Thread.Sleep(200); Check("sem nada ligado e sem ninguém olhando, nem pergunta", r.Sent == 0); window.Look(); Check("a página aberta basta para ler", Soon(delegate { return window.Read().Where == "here" && window.Read().Dpi == 3000; }) && r.Changes == 0);
                    k.Apply(Wish(1600, 1)); Check("a escolha chega ao mouse e a janela fica sabendo", Soon(delegate { return r.Dpi == 1600 && window.Read().Held; })); r.Slept(); Check("voltou do sono: a escolha volta sozinha", Soon(delegate { return r.Dpi == 1600 && r.Mode == 2; }));
                    r.Volts = 3650; Check("bateria baixa avisa uma vez só", Soon(delegate { return weak > 0; }) && k.Left >= 0 && k.Left <= 15); Thread.Sleep(400); Check("e não repete", weak == 1); r.Volts = 4000; Check("carregado, o aviso some", Soon(delegate { return k.Left == -1; }));
                    r.Asleep = true; Check("mouse que parou de responder aparece como dormindo", Soon(delegate { return window.Read().Where == "asleep" && window.Read().Dpi == 1600; })); r.Asleep = false; Soon(delegate { return window.Read().Where == "here"; });
                    k.Apply(new MouseSetup()); Check("desligou: devolve", Soon(delegate { return r.Mode == 1 && r.Dpi == 3000; })); k.Apply(Wish(800, 1)); Soon(delegate { return r.Dpi == 800; }); k.Rest(); Check("com o Windows fechando, devolve antes", r.Mode == 1 && r.Dpi == 3000);
                    k.Apply(Wish(1200, 1)); Soon(delegate { return r.Dpi == 1200; }); hub = true; Check("G HUB aberto: larga o mouse e avisa", Soon(delegate { return window.Read().Where == "hub"; })); int sent = r.Sent; Thread.Sleep(300); Check("e não fala mais com ele", r.Sent == sent); hub = false; Check("G HUB fechou: assume de novo", Soon(delegate { return window.Read().Where == "here" && r.Dpi == 1200; }));
                }
                finally { k.Dispose(); } Check("ao fechar o Box Box, o mouse fica como era", r.Mode == 1 && r.Dpi == 3000 && r.Saved == 0);
                r = new PretendRodent(); idle = 90; k = new Mice(null); k.Holding = k.Seldom = 60; k.Idle = delegate { return idle; }; k.Hub = delegate { return false; }; k.Find = delegate { return MouseWire.Find(r); }; try { k.Apply(Wish(1600, 1)); Thread.Sleep(400); Check("sem ninguém no computador, deixa o mouse dormir", r.Sent == 0); idle = 0; Check("quando a pessoa volta, a escolha já está valendo", Soon(delegate { return r.Dpi == 1600; })); } finally { k.Dispose(); }
            }
        }
        static void Yetis()
        {
            PretendYeti p = new PretendYeti(); YetiMic y = YetiMic.Open(p); YetiState s = y == null ? new YetiState() : y.Read(); Check("cor das luzes do microfone: só quando pedida, em cada zona e sem gravar", s.Lights && p.Painted.Count == 0 && y.Light(new Rgb(1, 0, 0)) && string.Join(" ", p.Painted.ToArray()) == "0:1:255,0,0:0 1:1:255,0,0:0"); Check("lê o microfone que só responde na pergunta seguinte", s.Muted == 1 && s.Gain == 40 && s.Phones == 55 && s.Pattern == 2 && s.Blend == 30); string report = y == null ? "" : y.Report(); Check("ler e conferir não mudam nada nele", p.Changes == 0 && report.Contains("8370") && report.Contains("8=8370") && p.Muted == 1); if (y == null) return;
            Check("ganho, fone, mistura e padrão confirmados pela resposta", y.Gain(62) && p.Gain == 62 && y.Phones(20) && p.Phones == 20 && y.Blend(75) && p.Blend == 75 && y.Pattern(4) && p.Pattern == 4 && p.Muted == 1); Check("valor fora do limite não é mandado", y.Gain(900) && p.Gain == 100 && !y.Pattern(7) && p.Pattern == 4); Check("mudo do aparelho", y.Mute(false) && p.Muted == 0 && y.Mute(true) && p.Muted == 1);
            Check("receptor de mouse não passa por microfone", !YetiMic.Mine(new Hid.Port { Path = "hid#vid_046d&pid_c539", Page = 0xFF00, Usage = 2, Out = 20 }) && YetiMic.Mine(new Hid.Port { Path = "hid#VID_046D&PID_0AAF&mi_03", Page = 0xFF43, Usage = 0x702, Out = 20 }) && !YetiMic.Mine(new Hid.Port { Path = "hid#vid_046d&pid_0afc", Page = 0xFF43, Usage = 0x702, Out = 20 }));
        }
        static void Desks()
        {
            List<string> said = new List<string>(); foreach (string w in new string[] { "", "none", "hub", "asleep", "off" }) { string[] b = Ui.MouseBlank(new MouseState { Where = w }); if (b[0] != "" && b[1] != "" && !said.Contains(b[0])) said.Add(b[0]); } Check("cada situação sem leitura tem o próprio texto", said.Count == 5); string[] c = Ui.MouseCharge(new MouseState { Percent = 53, Millivolts = 3824, Power = 0 }); Check("bateria estimada aparece como estimada", c[0] == "≈ 53%" && c[1].Contains("Estimado") && c[1].Contains("3,82 V") && Ui.MouseCharge(new MouseState())[0] == "–" && Ui.MouseCharge(new MouseState { Percent = 71, Exact = true, Power = 0 })[0] == "71%");
            Stats s = Ui.Example(false); int before = Watcher.Every(s).Count; s.MouseLeft = 9; List<Watcher.Verdict> l = Watcher.Every(s); Watcher.Verdict v = l.Find(delegate(Watcher.Verdict x) { return x.Id == "mouse"; }); Check("bateria do mouse entra nos avisos do jogo", l.Count == before + 1 && v != null && v.Text.Contains("9%") && v.Fix != "" && new Stats().MouseLeft == -1);
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-mouse-" + Guid.NewGuid()), bad = ""; Directory.CreateDirectory(dir); try { foreach (string what in new string[] { "desk", "keys:light", "desk:mouse", "desk:mouse:edit", "desk:mouse:macro:en", "desk:mouse:lua:light", "desk:mic:en", "desk:desktop:generic:radeon:new:empty" }) { string png = Path.Combine(dir, what.Replace(":", "-") + ".png"); ProcessStartInfo i = new ProcessStartInfo(Install.Self, "--shot \"" + png + "\" " + what + " 0"); i.UseShellExecute = false; i.CreateNoWindow = true; using (Process p = Process.Start(i)) { if (!p.WaitForExit(30000)) { p.Kill(); bad += " " + what + " (demorou)"; } else if (p.ExitCode != 0 || !File.Exists(png)) bad += " " + what; } } } finally { Directory.Delete(dir, true); } Check("a mesa abre com cada aparelho escolhido e sem nenhum" + bad, bad == "");
        }
    }
}
