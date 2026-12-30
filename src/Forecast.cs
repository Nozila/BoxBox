using System;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// Guesses the temperature of the graphics chip one minute ahead and keeps score against the simplest guess there
    /// is, "it stays as it is". Learning never stops, and what is recent counts more. Until it clearly wins, the window
    /// only says that it is still on trial. It never changes any setting.
    public sealed class Forecast
    {
        public const int Ahead = 60, Step = 5; const int N = 7, Wait = Ahead / Step; const double Forget = .9998, Fade = .9995;
        public const double Trial = 3 * 3600, Win = .85;
        public sealed class State { public double[] W { get; set; } public double[] P { get; set; } public double Mine { get; set; } public double Still { get; set; } public double Seconds { get; set; } }
        readonly string file; State s; readonly double[][] rows = new double[Wait][]; readonly double[] was = new double[Wait], said = new double[Wait]; int count; double clock, quick, slow, wQuick, wSlow;
        public double Next { get; private set; } // -1 when there is nothing to say
        public Forecast(string path) { file = path; s = Load(path); Next = -1; }
        static State Fresh() { State s = new State(); s.W = new double[N]; s.P = new double[N * N]; for (int i = 0; i < N; i++) s.P[i * N + i] = 100; return s; }
        public static State Load(string path)
        {
            try { if (path != null && File.Exists(path)) { State s = Store.Js().Deserialize<State>(Store.Text(path)); if (s != null && s.W != null && s.W.Length == N && s.P != null && s.P.Length == N * N && Array.TrueForAll(s.W, Fine) && Array.TrueForAll(s.P, Fine)) return s; } } catch (Exception) { } return Fresh();
        }
        static bool Fine(double v) { return !double.IsNaN(v) && !double.IsInfinity(v) && Math.Abs(v) < 1e7; }
        public static bool Ready(State s) { return s.Seconds >= Trial && s.Still > .3 && s.Mine <= s.Still * Win; }
        /// A new match, or the game was in the background: the readings in the queue no longer belong together.
        public void Break() { count = 0; clock = 0; Next = -1; }
        public void Add(Stats r, double seconds)
        {
            if (r.GpuTemp <= 0 || r.GpuWatts <= 0) { Break(); return; } if (count == 0 && clock == 0) { quick = slow = r.GpuTemp; wQuick = wSlow = r.GpuWatts; }
            double a = 1 - Math.Exp(-seconds / 8), b = 1 - Math.Exp(-seconds / 60); quick += (r.GpuTemp - quick) * a; slow += (r.GpuTemp - slow) * b; wQuick += (r.GpuWatts - wQuick) * a; wSlow += (r.GpuWatts - wSlow) * b; clock += seconds; if (clock < Step) return; clock = Math.Min(Step, clock - Step) + 1e-9;
            double[] x = { 1, (quick - 75) / 10, (quick - slow) / 3, (wQuick - 45) / 15, (wSlow - 45) / 15, r.CpuWatts > 0 ? (r.CpuWatts - 32) / 10 : 0, r.FanGpu > 0 ? (r.FanGpu - 5000) / 1500.0 : 0 }; int at = count % Wait;
            if (count >= Wait) Learn(rows[at], quick - was[at], said[at]); double p = 0; for (int i = 0; i < N; i++) p += s.W[i] * x[i]; p = Math.Max(-10, Math.Min(10, p)); rows[at] = x; was[at] = quick; said[at] = p; count++; Next = Ready(s) ? quick + p : -1;
        }
        void Learn(double[] x, double real, double guess)
        {
            double k = s.Seconds == 0 ? 1 : Math.Max(1 - Fade, (double)Step / (s.Seconds + Step)); s.Mine += (Math.Abs(real - guess) - s.Mine) * k; s.Still += (Math.Abs(real) - s.Still) * k; s.Seconds += Step;
            double[] v = new double[N]; double g = Forget, e = real; for (int i = 0; i < N; i++) { for (int j = 0; j < N; j++) v[i] += s.P[i * N + j] * x[j]; g += x[i] * v[i]; e -= s.W[i] * x[i]; }
            for (int i = 0; i < N; i++) s.W[i] += v[i] * e / g; double trace = 0; for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { s.P[i * N + j] = (s.P[i * N + j] - v[i] * v[j] / g) / Forget; if (i == j) trace += s.P[i * N + j]; }
            if (trace > 1e4) for (int i = 0; i < N * N; i++) s.P[i] *= .5; if (!Array.TrueForAll(s.W, Fine) || !Array.TrueForAll(s.P, Fine)) s = Fresh();
        }
        internal void Late() { if (file == null || !Store.Shut(file)) return; State had = Load(file); if (Store.Shut(file) || had.Seconds < s.Seconds) return; s = had; Break(); }
        public State Score { get { return s; } }
        public void Save() { Break(); if (file != null && s.Seconds > 0) Store.Write(file, Store.Js().Serialize(s)); }
        public static string Words(State s)
        {
            CultureInfo br = Lang.Culture; if (s == null || s.Seconds < 600) return Lang.T("Aprendo enquanto você joga, com temperatura, potência e ventoinhas. Ainda não tenho jogo suficiente para me avaliar.");
            string score = Lang.T("Para um minuto à frente, erro ") + s.Mine.ToString("0.0", br) + Lang.T(" °C em média. Dizer que nada muda erra ") + s.Still.ToString("0.0", br) + " °C. "; return score + (Ready(s) ? Lang.T("Já ganho com folga, então mostro a previsão durante o jogo.") : s.Seconds < Trial ? Lang.T("Preciso de 3 horas de jogo antes de confiar nisso.") : Lang.T("Ainda não ganho com folga, então não mostro a previsão."));
        }
    }
}
