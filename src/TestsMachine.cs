using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        static List<KeyValuePair<string, double>> Pairs_(params object[] l) { List<KeyValuePair<string, double>> r = new List<KeyValuePair<string, double>>(); for (int i = 0; i < l.Length; i += 2) r.Add(new KeyValuePair<string, double>((string)l[i], Convert.ToDouble(l[i + 1]))); return r; }
        static void Machine_()
        {
            Rein r = new Rein(); Func<Stats> busy = delegate { Stats x = new Stats(); x.CpuUse = 60; x.Core = 95; x.CpuTemp = 70; x.Ceiling = 95; x.CpuMhz = Chip.Top; x.CpuWatts = 30; return x; };
            Stats s = busy(); r.Cores(s, Pairs_("0,0", 100, "0,1", 72, "_Total", 86, "0,_Total", 86), Pairs_("0,0", 0, "0,1", 2, "_Total", 2)); r.Judge(s, 1); Check("núcleo menor promete menos sempre, e isso não é freio (" + s.CpuHold + ")", s.CpuPromise == 100 && s.CpuWhy == 0 && s.CpuMarks == 2 && s.CpuHold == "free");
            s = busy(); r.Cores(s, Pairs_("0,0", 60, "0,1", 72), Pairs_("0,0", 1, "0,1", 2)); r.Judge(s, 1); Check("garantia caiu por calor", s.CpuPromise == 60 && s.CpuWhy == 1 && s.CpuHold == "heat" && Rein.Text(s).Contains("60%"));
            s = busy(); r.Cores(s, Pairs_("0,0", 60, "0,1", 72), Pairs_("0,0", 2, "0,1", 2)); r.Judge(s, 1); Check("garantia caiu por energia", s.CpuHold == "power" && Rein.Fed(s.CpuHold)); s = busy(); r.Cores(s, Pairs_("0,0", 60), Pairs_("0,0", 4)); r.Judge(s, 1); Check("clock ligado a outra peça", s.CpuHold == "device");
            s = busy(); r.Cores(s, Pairs_("0,0", 60), Pairs_("0,0", 64)); r.Judge(s, 1); Check("marca sem documentação vira número, sem conclusão", s.CpuHold == "other" && Rein.Text(s).Contains("64") && Rein.Text(s).Contains("não concluo")); s = busy(); r.Cores(s, Pairs_("0,0", 60), Pairs_()); r.Judge(s, 1); Check("queda sem marca não inventa motivo", s.CpuHold == "other" && Rein.Text(s).Contains("não disse"));
            s = busy(); s.ClockLimit = 3000; r.Judge(s, 1); Check("termostato vem primeiro", s.CpuHold == "thermostat" && Rein.Hot(s.CpuHold)); s = busy(); s.CpuTemp = 94; s.CpuHot = true; r.Judge(s, 1); Check("no teto de temperatura", s.CpuHold == "hot"); s = busy(); s.CpuUse = 8; s.Core = 20; r.Judge(s, 1); Check("pouco trabalho não é limite", s.CpuHold == "light"); s = new Stats(); r.Judge(s, 1); Check("sem leitura não conclui", s.CpuHold == "" && Rein.Title(s) == Lang.T("Sem leitura agora"));
            Rein w = new Rein(); string last = ""; for (int i = 0; i < 30; i++) { s = busy(); s.CpuUse = 98; s.CpuMhz = Chip.Top * .7; s.CpuWatts = 45 + (i % 2) * .4; w.Judge(s, 1); if (i == 5) Check("poucos segundos não bastam para falar em energia", s.CpuHold == "free"); last = s.CpuHold; } Check("watts parados com tudo cheio e frio: parece energia", last == "watts" && Rein.Text(s).Contains("dedução")); for (int i = 0; i < 30; i++) { s = busy(); s.CpuUse = 98; s.CpuMhz = Chip.Top * .7; s.CpuWatts = 30 + i % 9 * 2; w.Judge(s, 1); } Check("watts que variam não são limite", s.CpuHold == "free");

            Session q = new Session(); for (int i = 0; i < 100; i++) { s = busy(); s.CpuHold = i < 30 ? "hot" : i < 40 ? "power" : "free"; s.CpuPromise = i == 35 ? 80 : 100; s.Rest3 = 20; q.Add(s, 1); } Check("a partida guarda quanto o processador foi segurado", Math.Abs(q.HeldHeat - .3) < .001 && Math.Abs(q.HeldPower - .1) < .001 && q.Promise == 80 && Math.Abs(q.Deep - .2) < .001 && Rein.Past(q).Contains("30%") && Rein.Past(q).Contains("10%")); Check("partida curta não vira conclusão", Rein.Past(new Session()) == null);
            Moment m = new Moment(); m.Promise = 80; m.Mark = 2; m.Hold = Array.IndexOf(Rein.Reasons, "power"); m.Deep = 12.5; Moment back = Moment.Parse(m.Line()); Check("motivo volta do disco", back != null && back.Promise == 80 && back.ToStats().CpuHold == "power" && back.ToStats().CpuWhy == 2 && back.Deep == 12.5); string[] all = m.Line().Split(';'); Moment old = Moment.Parse(string.Join(";", all, 0, 22)); Check("gravação antiga continua sendo lida", old != null && old.Promise == -1 && old.ToStats().CpuHold == "" && Moment.Parse(string.Join(";", all, 0, 19)) != null && Moment.Parse(string.Join(";", all, 0, 21)) == null);
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-maquina-" + Guid.NewGuid()); Recorder rec = new Recorder(dir); try { rec.Begin("jogo", DateTime.Now); string file = Path.Combine(dir, rec.Name); for (int i = 0; i < 6; i++) { s = busy(); s.Fps = 60; s.CpuHold = i == 0 ? "free" : "hot"; s.CpuPromise = 90 + i; s.CpuWhy = 1; s.Rest3 = 10; rec.Add(s, 1); } rec.End(); List<Moment> l = Recorder.Read(file); Check("o registro leva o motivo que mais apareceu e a menor garantia", l.Count == 1 && l[0].Promise == 90 && l[0].ToStats().CpuHold == "hot" && l[0].Mark == 1 && l[0].Deep == 10); } finally { Wipe(dir); }
            using (Counters c = new Counters()) { s = new Stats(); c.Read(s); System.Threading.Thread.Sleep(600); c.Read(s); if (s.CpuUse < 0) log.Add("PULADO contadores do processador: este Windows não respondeu"); else Check("contadores do Windows: garantia " + s.CpuPromise + ", marcas " + s.CpuMarks + ", descanso " + s.Rest1.ToString("0") + "/" + s.Rest2.ToString("0") + "/" + s.Rest3.ToString("0") + ", guardados " + s.Parked, s.CpuPromise <= 100 && s.Rest3 <= 100.5 && s.Parked <= Environment.ProcessorCount); }
            Machines_();
        }
        static void Machines_() { }
    }
}
