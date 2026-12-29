using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// What holds the processor back, from the counters of Windows and nothing else: no driver, no permission, nothing is changed.
    /// The meaning of each mark is the one Microsoft writes for LimitReasons in pep_x.h: 1 heat outside the zones of Windows, 2 power,
    /// 4 a clock or a voltage tied to another part. A mark that is not in that list is shown as a number, without a conclusion.
    sealed class Rein
    {
        public const int Heat = 1, Power = 2, Device = 4;
        /// The reasons, in the order they are written in the record of the match.
        internal static readonly string[] Reasons = { "", "free", "light", "thermostat", "hot", "heat", "power", "device", "other", "watts" };
        readonly Dictionary<string, double> usual = new Dictionary<string, double>(); readonly Queue<double[]> run = new Queue<double[]>(); double most, age;

        /// The small cores of a hybrid processor promise less all the time, and that is not a brake: each core is only compared with the most it already promised on this computer.
        public void Cores(Stats s, IEnumerable<KeyValuePair<string, double>> promised, IEnumerable<KeyValuePair<string, double>> marks)
        {
            Dictionary<string, int> mark = new Dictionary<string, int>(); if (marks != null) foreach (KeyValuePair<string, double> m in marks) if (One(m.Key) && m.Value >= 0) { mark[m.Key] = (int)m.Value; s.CpuMarks = Math.Max(0, s.CpuMarks) | (int)m.Value; }
            double worst = -1; int why = 0; if (promised != null) foreach (KeyValuePair<string, double> p in promised)
            {
                if (!One(p.Key) || p.Value <= 0 || p.Value > 1000) continue; double top; if (!usual.TryGetValue(p.Key, out top) || p.Value > top) usual[p.Key] = top = p.Value; double left = p.Value / top * 100; if (worst < 0 || left < worst) worst = left; int bits; if (left <= 97 && mark.TryGetValue(p.Key, out bits)) why |= bits;
            }
            s.CpuPromise = worst; s.CpuWhy = worst < 0 || worst > 97 ? 0 : why;
        }
        /// The number of a thread of the first group, from its name in the counters. -1 for the sums and for the other groups.
        internal static int First(string name) { int n; return name != null && name.StartsWith("0,") && int.TryParse(name.Substring(2), out n) ? n : -1; }
        static bool One(string name) { return name != null && name.IndexOf("_Total", StringComparison.OrdinalIgnoreCase) < 0; }

        /// Called with every reading, after the thermostat had its turn. What is known for sure comes before what is only likely.
        public void Judge(Stats s, double seconds)
        {
            bool still = Still(s, seconds); s.CpuHold = s.CpuUse < 0 && s.CpuPromise < 0 ? "" : s.ClockLimit > 0 ? "thermostat" : s.CpuPromise >= 0 && s.CpuPromise <= 97 ? (s.CpuWhy & Heat) != 0 ? "heat" : (s.CpuWhy & Power) != 0 ? "power" : (s.CpuWhy & Device) != 0 ? "device" : "other" : s.CpuHot && s.CpuTemp > 0 ? "hot" : still ? "watts" : s.CpuUse < 0 ? "" : s.CpuUse < 50 && s.Core < 90 ? "light" : "free";
        }
        /// Full of work, cool, below its top clock, and the watts do not move: the way a limit of energy looks from the outside.
        bool Still(Stats s, double seconds)
        {
            age += seconds; if (s.CpuUse < 75 || s.CpuWatts <= 0 || s.CpuMhz <= 0 || s.CpuMhz > Chip.Top * .93 || s.CpuTemp > 0 && s.Ceiling > 0 && s.CpuTemp > s.Ceiling - 8) { run.Clear(); return false; }
            run.Enqueue(new double[] { age, s.CpuWatts }); while (run.Count > 1 && age - run.Peek()[0] > 25) run.Dequeue(); double low = double.MaxValue, high = 0, sum = 0; foreach (double[] r in run) { low = Math.Min(low, r[1]); high = Math.Max(high, r[1]); sum += r[1]; } double mean = sum / run.Count; if (run.Count < 10 || age - run.Peek()[0] < 18) return false; most = Math.Max(most, mean); return high - low <= mean * .05 && mean >= most * .95;
        }

        // ---- in words
        public static bool Held(string reason) { return reason == "thermostat" || Hot(reason) || Fed(reason) || reason == "device" || reason == "other"; }
        public static bool Hot(string reason) { return reason == "thermostat" || reason == "hot" || reason == "heat"; }
        public static bool Fed(string reason) { return reason == "power" || reason == "watts"; }
        public static string Title(Stats s)
        {
            switch (s.CpuHold)
            {
                case "thermostat": return Lang.T("O termostato está segurando o clock"); case "hot": return Lang.T("No teto de temperatura"); case "heat": return Lang.T("O computador baixou o clock garantido por calor"); case "power": return Lang.T("O computador baixou o clock garantido por energia"); case "device": return Lang.T("Preso ao clock de outra peça"); case "other": return Lang.T("O clock garantido caiu, sem motivo conhecido"); case "watts": return Lang.T("Parece o limite de energia"); case "light": return Lang.T("Nada segura: há pouco trabalho"); case "free": return Lang.T("Nada segura o processador"); default: return Lang.T("Sem leitura agora");
            }
        }
        public static string Text(Stats s)
        {
            string percent = s.CpuPromise >= 0 ? s.CpuPromise.ToString("0", Lang.Culture) + "%" : "", mark = Lang.T(" Marca do Windows: ") + s.CpuWhy + "."; switch (s.CpuHold)
            {
                case "thermostat": return Lang.T("O Box Box baixou o clock para até ") + s.ClockLimit + Lang.T(" MHz para ficar na temperatura que você escolheu.");
                case "hot": return s.CpuTemp.ToString("0", Lang.Culture) + Lang.T(" °C, perto do máximo de ") + s.Ceiling.ToString("0", Lang.Culture) + Lang.T(" °C. A partir daqui, só refrigeração dá mais clock.");
                case "heat": return Lang.T("O Windows recebeu a ordem de garantir só ") + percent + Lang.T(" do normal, com calor como motivo.") + mark; case "power": return Lang.T("O Windows recebeu a ordem de garantir só ") + percent + Lang.T(" do normal, com energia como motivo.") + mark; case "device": return Lang.T("O Windows garante só ") + percent + Lang.T(" do normal, porque o clock ou a voltagem está ligado a outra peça.") + mark;
                case "other": return Lang.T("O Windows garante só ") + percent + Lang.T(" do normal.") + (s.CpuWhy == 0 ? Lang.T(" Ele não disse o motivo.") : mark + Lang.T(" Esse número não está na documentação, então não concluo nada."));
                case "watts": return Lang.T("Cheio de trabalho e sem calor, mas os watts pararam em ") + s.CpuWatts.ToString("0", Lang.Culture) + Lang.T(". Costuma ser o limite de energia do fabricante. É uma dedução, não uma leitura."); case "light": return Lang.T("Ele descansa entre uma tarefa e outra, então o clock e os watts caem."); case "free": return Lang.T("Sem teto de temperatura e sem aviso de limite do Windows."); default: return Lang.T("O Windows não informou os contadores do processador.");
            }
        }
        /// About one match. null when nothing held it for long enough to matter.
        public static string Past(Session q)
        {
            if (q == null || q.CpuSeen < 60) return null; string heat = (q.HeldHeat * 100).ToString("0", Lang.Culture) + "%", fed = (q.HeldPower * 100).ToString("0", Lang.Culture) + "%"; return q.HeldHeat < .05 && q.HeldPower < .05 ? Lang.T("nada segurou o processador") : q.HeldHeat >= .05 && q.HeldPower >= .05 ? Lang.T("calor em ") + heat + Lang.T(" do tempo e energia em ") + fed : q.HeldHeat >= .05 ? Lang.T("calor em ") + heat + Lang.T(" do tempo") : Lang.T("energia em ") + fed + Lang.T(" do tempo");
        }
    }
}
