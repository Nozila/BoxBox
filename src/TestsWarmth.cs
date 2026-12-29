using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace BoxBox
{
    static partial class Tests
    {
        /// A chip that also takes a temperature and tells the wait of a command.
        sealed class FakeWarm : IGpu, IWarm
        {
            public int Warm, Bad; public bool Asked, New = true; public bool WarmReady { get { return New; } } public void Extra(int d, bool lag) { Warm = d; Asked = lag; } public int WarmError { get { return Bad; } } public double Lag { get { return 31.4; } } public bool Ready { get { return true; } } public void Want(int o, int c, int g) { } public void Release() { Warm = 0; Asked = false; } public void More(int m, int w) { }
            public int Offset { get { return 0; } } public int Cap { get { return 0; } } public int Error { get { return 0; } } public bool Alive { get { return true; } } public double Fps { get { return -1; } } public double Low { get { return -1; } } public double Worst { get { return -1; } } public double Stutters { get { return -1; } }
        }
        static void Warmth_()
        {
            // ---- from a command to the picture
            Waits w = new Waits(); long at = 1000000; const long ms = 10000; Check("resposta: sem aviso do jogo, sem número", w.Now() == -1);
            for (ulong f = 1; f <= 9; f++) { at += 200 * ms; w.Take(4, 0, 0, at); w.Take(12, 8, f, at + 3 * ms); w.Take(12, 0, f, at + 5 * ms); w.Take(12, 5, f - 1, at + 9 * ms); w.Take(12, 5, f, at + (f == 5 ? 400 : 30) * ms); } Check("resposta: do comando ao quadro que o levou, e um tropeço não muda (" + w.Now() + ")", Math.Abs(w.Now() - 30) < .01);
            Check("resposta: número velho não fica na tela", w.Now(at + 20000 * ms) == -1); w.Clear(); for (ulong f = 1; f < 9; f++) { at += 200 * ms; w.Take(16, 8, f, at); w.Take(16, 5, f, at + 20 * ms); w.Take(7, 5, f, at); } Check("resposta: marca sem comando antes não vira medida", w.Now() == -1);
            for (ulong f = 20; f < 30; f++) { at += 200 * ms; w.Take(4, 0, 0, at); w.Take(16, 8, f, at); w.Take(16, 5, f, at + 18 * ms); w.Take(16, 5, f, at + 90 * ms); } Check("resposta: marcas da versão nova, e a segunda saída do mesmo quadro não conta", Math.Abs(w.Now() - 18) < .01);
            IntPtr r = Marshal.AllocHGlobal(112), data = Marshal.AllocHGlobal(16); try
            {
                using (Frames f = new Frames())
                {
                    f.Follow(77); Action<int, int, uint, long, long> say = delegate(int process, int size, uint mark, long frame, long when) { for (int i = 0; i < 112; i += 4) Marshal.WriteInt32(r, i, 0); Marshal.WriteInt32(r, 12, process); Marshal.WriteInt64(r, 16, when); Marshal.Copy(Waits.Provider.ToByteArray(), 0, IntPtr.Add(r, 24), 16); Marshal.WriteInt16(r, 86, (short)size); Marshal.WriteIntPtr(r, 96, data); Marshal.WriteInt32(data, 0, (int)mark); Marshal.WriteInt64(data, 4, frame); f.Event(r); };
                    for (int i = 1; i < 6; i++) { at += 200 * ms; say(77, 4, 1, 0, at); say(5, 4, 1, 0, at + 9 * ms); say(77, 12, 8, i, at + ms); say(5, 12, 5, i, at + 2 * ms); say(77, 12, 5, i, at + 25 * ms); } Check("resposta: lida do registro do Windows, só do jogo aberto (" + f.Waits.Now() + ")", Math.Abs(f.Waits.Now() - 25) < .01); f.Follow(78); Check("outro jogo começa do zero", f.Waits.Now() == -1);
                }
            }
            finally { Marshal.FreeHGlobal(r); Marshal.FreeHGlobal(data); }

            DateTime t0 = new DateTime(2026, 12, 29, 12, 0, 0), since = DateTime.MinValue, look = DateTime.MinValue; Check("página da máquina: primeiro diz que está lendo", Ui.Silent(true, t0, ref since, ref look) == "read"); for (int i = 1; i < 13; i++) Ui.Silent(true, t0.AddSeconds(i), ref since, ref look); Check("página da máquina: sem resposta em 12 segundos, diz que falhou", Ui.Silent(true, t0.AddSeconds(14), ref since, ref look) == "bad"); Check("página da máquina: voltar a ela recomeça a contagem", Ui.Silent(true, t0.AddSeconds(90), ref since, ref look) == "read"); Check("página da máquina: com leitura, nada a dizer", Ui.Silent(false, t0.AddSeconds(91), ref since, ref look) == ""); Check("quem cuida das ventoinhas depende do computador", Ui.FanDecides(true) != Ui.FanDecides(false));

            // ---- the temperature the card stays under
            Check("placa que não informa a faixa não oferece o limite", Nvidia.Warmth(0, 0, 0)[1] == 0 && Nvidia.Warmth(65, 65, 65)[1] == 0 && Nvidia.Warmth(65, 90, 200)[1] == 0 && Nvidia.Warmth(65, 90, 83)[2] == 83); Check("limite de temperatura fica numa faixa segura", GpuLimits.Warm(0) == 0 && GpuLimits.Warm(-3) == 0 && GpuLimits.Warm(20) == 50 && GpuLimits.Warm(200) == 95);
            Config k = new Config(); k.StartTs = false; k.Calm = false; k.Repair(); k.GpuWarm = 78; k = Config.Parse(k.Json()); Check("limite de temperatura volta do disco", k.GpuWarm == 78); Check("e não vai para outro computador", Config.Parse(Copies.Calm(k.Json())).GpuWarm == 0); Preset p = Preset.Of(k, "Frio"); k.GpuWarm = 0; Check("perfil traz o limite de temperatura", !p.Same(k) && p.Changes(k).Count == 1); p.Use(k); Check("e o coloca", k.GpuWarm == 78 && p.Same(k)); string sign = CardProof.Sign(0, "", 0, 0, 0, "", null, 78); Check("a comparação conhece o limite de temperatura: " + CardProof.Words(sign), sign == "t78" && CardProof.Words(sign).Contains("78 °C") && CardProof.Sign(0, "", 0, 0, 0, "", null) == "");
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-calor-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                FakeWarm chip = new FakeWarm(); using (Monitor m = new Monitor(new Board(), chip, null, k, Path.Combine(dir, "partidas.json")))
                {
                    m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.Drive(new Stats(), true, 1); Check("no jogo entra o limite de temperatura, e a resposta só é medida para quem pediu", chip.Warm == 78 && !chip.Asked); k.Hud.Pieces.Add("lag"); k.Steady = true; m.Apply(k); m.Drive(new Stats(), true, 1); Check("modo estabilidade deixa a placa no original", chip.Warm == 0 && chip.Asked); k.Steady = false; m.Apply(k); chip.New = false; m.Drive(new Stats(), true, 1); Check("parte com permissão antiga: nada é pedido", chip.Warm == 0); m.End(); Check("fechou o jogo, para de medir", !chip.Asked);
                }
            }
            finally { Wipe(dir); }
            Stats s = new Stats(); Check("sem leitura, a tela mostra um traço", Metric.Get("lag").Value(s) == "–" && Metric.Get("vramm").Value(s) == "–" && Metric.Get("gpuf").Value(s) == "–"); s.Lag = 31.4; s.VideoMhz = 8000; s.FanShare = 40; Check("com leitura, o número", Metric.Get("lag").Value(s) == "31 ms" && Metric.Get("vramm").Value(s) == "8000 MHz" && Metric.Get("gpuf").Value(s) == "40%");
        }
    }
}
