using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        sealed class PaperScreens : IScreens
        {
            public int Bright = 80; public int Light(string s) { return Bright; } public bool Light(string s, int p) { Bright = p; Did.Add("brilho"); return true; } public ushort[] C = Flat(); public int H, R = 144, F = 1; public bool NoHdr; public List<string> Did = new List<string>(); public static ushort[] Flat() { ushort[] c = new ushort[768]; for (int i = 0; i < 768; i++) c[i] = (ushort)(i % 256 * 257); return c; }
            public string At(IntPtr w) { return "tela"; } public ushort[] Curve(string s) { return (ushort[])C.Clone(); } public bool Curve(string s, ushort[] c) { C = (ushort[])c.Clone(); Did.Add("cor"); return true; } public int Hdr(string s) { return NoHdr ? -1 : H; } public bool Hdr(string s, bool on) { H = on ? 1 : 0; Did.Add("hdr"); return true; } public int Hz(string s) { return R; } public bool Hz(string s, int hz) { if (hz != 60 && hz != 144) return false; R = hz; Did.Add("hz"); return true; } public int Fit(string s) { return F; } public bool Fit(string s, int how) { F = how; Did.Add("escala"); return true; } public int V; public bool Filter; public bool Vivid(int p, int left) { if (Filter) return false; V = p; Did.Add("viva"); return true; }
        }
        static void Tint_()
        {
            ScreenLook l = new ScreenLook { Gamma = 20, Bright = 15, Contrast = 15 }; bool up = true, dark = true; foreach (int sign in new int[] { 1, -1 }) { ScreenLook x = new ScreenLook { Gamma = 20 * sign, Bright = 15 * sign, Contrast = 15 * sign }; ushort[] c = x.Over(PaperScreens.Flat()); for (int i = 1; i < 256; i++) { if (c[i] < c[i - 1]) up = false; if (Math.Abs(c[i] - i * 257) > 32768) up = false; } if (c[0] != 0) dark = false; } Check("cor do jogo: a ordem dos tons não muda, e o Windows aceita a curva", up); Check("o preto continua preto", dark); Check("sem ajuste, nada muda", string.Join(",", Array.ConvertAll(new ScreenLook().Over(PaperScreens.Flat()), delegate(ushort u) { return u + ""; })) == string.Join(",", Array.ConvertAll(PaperScreens.Flat(), delegate(ushort u) { return u + ""; }))); l = new ScreenLook { Gamma = 500, Hdr = 9, Hz = 5, Fit = -1 }; l.Repair(); Check("exagero é cortado", l.Gamma == ScreenLook.MostGamma && l.Hdr == 0 && l.Hz == 0 && l.Fit == 0);
            string file = Path.Combine(Path.GetTempPath(), "boxbox-tela-" + Guid.NewGuid() + ".json"); try
            {
                PaperScreens s = new PaperScreens(); Easel_ e = new Easel_(s, file); l = new ScreenLook { Gamma = 10, Hz = 60, Hdr = 0, Fit = 2 }; e.Tick(l, IntPtr.Zero, false); Check("nada muda antes de o jogo ir para a frente", s.Did.Count == 0 && !File.Exists(file)); e.Tick(l, IntPtr.Zero, true); Check("aplica cor, taxa e escala, e anota antes como era", s.C[128] > 128 * 257 && s.R == 60 && s.F == 3 && File.Exists(file)); int n = s.Did.Count; e.Tick(l, IntPtr.Zero, true); Check("não repete o que já está feito", s.Did.Count == n); e.Tick(l, IntPtr.Zero, false); Check("fora do jogo a cor volta e a taxa fica", s.C[128] == 128 * 257 && s.R == 60); e.Tick(l, IntPtr.Zero, true); s.C = PaperScreens.Flat(); e.Tick(l, IntPtr.Zero, true); Check("se o Windows esquece a curva, ela volta", s.C[128] > 128 * 257);
                ushort[] foreign = PaperScreens.Flat(); for (int i = 0; i < 768; i++) foreign[i] = (ushort)(foreign[i] / 2); s.C = foreign; e.Tick(l, IntPtr.Zero, true); Check("a cor de outro programa é respeitada", s.C[128] == foreign[128]); s.C = PaperScreens.Flat(); e.Tick(null, IntPtr.Zero, false); Check("ao fechar o jogo tudo volta", s.C[128] == 128 * 257 && s.R == 144 && s.F == 1 && !File.Exists(file) && !e.On);
                e.Tick(l, IntPtr.Zero, true); Easel_ after = new Easel_(s, file); Check("depois de uma queda, a próxima abertura devolve a tela", after.Recover() && s.C[128] == 128 * 257 && s.R == 144 && s.F == 1 && !File.Exists(file) && !after.Recover());
                s = new PaperScreens(); e = new Easel_(s, file); e.Tick(l, IntPtr.Zero, true); ushort[] warm = Switches.Ramp(3400); Check("o tom quente entra por baixo da cor do jogo", e.Under(warm)); e.Tick(l, IntPtr.Zero, true); Check("e os dois valem juntos", s.C[512 + 200] < s.C[200]); e.Back(); Check("na volta fica o tom quente", s.C[512 + 200] == warm[512 + 200] && !e.Under(warm));
                s = new PaperScreens { NoHdr = true }; e = new Easel_(s, file); e.Tick(new ScreenLook { Hdr = 1 }, IntPtr.Zero, true); Check("tela sem HDR diz isso", e.Problem != null && e.Problem.Contains("não tem HDR")); e.Back(); s = new PaperScreens(); e = new Easel_(s, file); e.Tick(new ScreenLook { Hdr = 1, Gamma = 10 }, IntPtr.Zero, true); Check("com HDR, a curva não é tocada", s.H == 1 && s.C[128] == 128 * 257 && e.Problem != null); e.Tick(new ScreenLook { Gamma = 10 }, IntPtr.Zero, true); Check("tirar o HDR no meio volta ao que era", s.H == 0 && s.C[128] > 128 * 257); e.Dispose(); Check("fechar o programa devolve", s.C[128] == 128 * 257);
                e = new Easel_(s, Path.Combine(file, "pasta-que-nao-existe", "x")); s.Did.Clear(); e.Tick(l, IntPtr.Zero, true); Check("sem poder anotar como era, não muda nada", s.Did.Count == 0 && e.Problem != null); File.WriteAllText(file, "lixo"); Check("anotação estragada não derruba", !new Easel_(s, file).Recover() && !File.Exists(file));
                Config c = Config.Parse("{\"Profiles\":{\"lua\":{\"Name\":\"Lua Torta\",\"Watts\":70,\"Look\":{\"Gamma\":8}},\"torta\":{\"Name\":\"Torta\",\"Watts\":3,\"Look\":{}}}}"); Check("cada jogo guarda a sua tela e a sua energia", Config.Parse(c.Json()).Game("lua").Look.Gamma == 8 && c.Game("lua").Watts == 70 && c.Game("torta").Look == null && c.Game("torta").Watts != 3);
            }
            finally { try { File.Delete(file); } catch (IOException) { } }
        }
    }
}
