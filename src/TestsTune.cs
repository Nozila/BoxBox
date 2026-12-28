using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// An invented computer: how fast it heats, how hot it wants to get at full clock and how much its load shakes.
        sealed class Oven { public double Quick, Goal, Shape, Shake, Free, Temp = 70; readonly Random any; public Oven(int seed) { any = new Random(seed); } public double Next(int i, double mhz) { double work = 1 + Shake * Math.Sin(i / 7.0) + Shake * (any.NextDouble() * 2 - 1), to = 45 + work * (Goal - 45) * Math.Pow(mhz / Free, Shape); Temp += (Math.Min(to, 100 + (to - 100) * .1) - Temp) * Quick; return Math.Round(Temp); } }
        static Tamer Cook_(Oven o, int seconds, out string story)
        {
            Tamer u = new Tamer(null, "teste"); u.Later = delegate(Action a) { a(); return true; }; FakePlan p = new FakePlan(); Thermostat t = new Thermostat(p); t.Use(u.Use); story = u.Now.Phase; for (int i = 0; i < seconds; i++)
            {
                double mhz = p.Now > 0 ? Math.Min(o.Free, p.Now) : o.Free, temp = o.Next(i, mhz); int was = t.Limit; t.Tick(temp, mhz, 90, 1); if (was > 0 && t.Limit > 0) { if (u.Add(temp, mhz, 90, was == t.Limit ? 0 : 1, 1)) t.Use(u.Use); } else u.Break(); if (!story.EndsWith(u.Now.Phase)) story += " " + u.Now.Phase;
            }
            return u;
        }
        static void Learned_()
        {
            string story; Oven[] many = { new Oven(4) { Quick = .4, Goal = 106, Shape = 2.3, Shake = .04, Free = 3500 }, new Oven(5) { Quick = .08, Goal = 112, Shape = 1.6, Shake = .08, Free = 5200 }, new Oven(6) { Quick = .2, Goal = 125, Shape = 2.8, Shake = .05, Free = 4400 } };
            int won = 0; List<string> chosen = new List<string>(); foreach (Oven o in many) { Tamer u = Cook_(o, 2400, out story); Tamer.State s = u.Now; string g = s.Now.Soft + "/" + s.Now.Down + "/" + s.Now.Up + "/" + s.Now.Dead + "/" + s.Now.Rise + "/" + s.Now.Wait; chosen.Add(g); bool kept = s.Phase == "kept"; won += kept ? 1 : 0; Check("aprende um computador desconhecido e ajusta para ele: " + story + ", " + g + (s.Was == null ? "" : ", trocas/min " + s.Was.Rate.ToString("0.0") + " -> " + s.Is.Rate.ToString("0.0") + ", clock " + s.Was.Mhz.ToString("0") + " -> " + s.Is.Mhz.ToString("0") + ", média " + s.Was.Temp.ToString("0.0") + " -> " + s.Is.Temp.ToString("0.0")), kept ? s.Is.Rate < s.Was.Rate * .9 && s.Is.Mhz > s.Was.Mhz * .99 && s.Is.Temp < s.Was.Temp + 1 : s.Now.Soft == 1 && s.Now.Down == 35 && s.Now.Rise == 50); } Check("melhora algum deles, e nunca piora (" + won + " de " + many.Length + ")", won > 0);
            Check("cada computador tem o seu ajuste (" + string.Join(" | ", chosen.ToArray()) + ")", new HashSet<string>(chosen).Count > 1);
            List<double[]> noise = new List<double[]>(); Random any = new Random(3); for (int i = 0; i < 600; i++) noise.Add(new double[] { 90 + any.Next(-3, 4), 2500 + any.Next(800), 1 }); List<double> rest; Tamer.Model m = Tamer.Fit(noise, out rest); Check("leitura que não segue o clock não vira ajuste", m == null || Tamer.Choose(m, rest, new Gains(), 3500, 90) == null || m.B < 1);
            Tamer.Score a = new Tamer.Score { Seconds = 600, Heat = 600 * 90, Sets = 150, Over = 6 }, b = new Tamer.Score { Seconds = 600, Heat = 600 * 90, Sets = 60, Over = 6 }; Check("no teste de verdade só fica o que melhora", Tamer.Better(a, b) && !Tamer.Better(b, a)); b.Heat = 600 * 87; Check("e o que tira desempenho sai", !Tamer.Better(a, b)); b.Heat = 600 * 90; b.Over = 60; Check("e o que esquenta mais sai", !Tamer.Better(a, b));
            string f = Path.Combine(Path.GetTempPath(), "boxbox-termo-" + Guid.NewGuid().ToString("N") + ".json"); try { File.WriteAllText(f, "{\"Chip\":\"x\",\"Phase\":\"kept\",\"Now\":{\"Soft\":9,\"Down\":900}}"); Check("arquivo estranho não vira ajuste", Tamer.Load(f).Now.Soft == 1 && Tamer.Load(f).Phase == "learn"); File.WriteAllText(f, "{\"Chip\":\"x\",\"Phase\":\"kept\",\"Now\":{\"Soft\":0.4,\"Down\":10,\"Up\":10,\"Dead\":0,\"Rise\":75,\"Fall\":50,\"Wait\":2}}"); Check("processador trocado começa do zero", new Tamer(f, "x").Use.Soft == .4 && new Tamer(f, "y").Use.Soft == 1); } finally { File.Delete(f); }
        }
        static void Trailed()
        {
            { int top_ = GpuLimits.MaxCap; GpuLimits.Learn(3105, true); bool first = GpuLimits.MinCap == 1200 && GpuLimits.Steady == 1500 && GpuLimits.At(1800) == 1800 && GpuLimits.At(1650) == 1650; GpuLimits.Learn(2010, true); bool less = GpuLimits.Cap(99999) == 2010 && GpuLimits.Steady < 1000 && GpuLimits.Steady % 15 == 0 && GpuLimits.MinCap < GpuLimits.Steady; GpuLimits.Learn(40, true); less &= GpuLimits.MaxCap == 2010; GpuLimits.Learn(top_, true); Check("limites de clock acompanham a placa de cada um", first && less); }
            Check("limite de calor só aceita o que faz sentido para uma placa", Usage.Fits(82, 87) && Usage.Fits(90, 98) && !Usage.Fits(0, 0) && !Usage.Fits(90, 80) && !Usage.Fits(300, 310)); int a_ = Usage.Limit, b_ = Usage.Danger; Usage.Learn(90, 98, false); bool other = Usage.Limit == 90 && Usage.Danger == 98; Usage.Learn(5, 6, false); other &= Usage.Limit == 90; Usage.Learn(a_, b_, false); Check("e usa o limite que a própria placa informa", other && Usage.Limit == a_);
            // Twelve invented days of four hours: the AI on the graphics chip one tenth of the time, a game half of it, and falls that only come with the AI.
            List<string> l = new List<string>(); List<Failure> falls = new List<Failure>(); DateTime day = new DateTime(2026, 3, 1, 10, 0, 0); Func<DateTime, string> at = delegate(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss"); };
            Action<bool> build = delegate(bool guilty) { l.Clear(); falls.Clear(); for (int i = 0; i < 12; i++) { DateTime d = day.AddDays(i); l.Add(at(d) + "\tinicio\t"); l.Add(at(d.AddMinutes(60)) + "\tjogo\tcorrida.exe"); l.Add(at(d.AddMinutes(180)) + "\tjogo\t"); l.Add(at(d.AddMinutes(200)) + "\tia\tplaca Vulkan"); bool fell = i % 3 == 0; DateTime end = guilty || !fell ? d.AddMinutes(224) : d.AddMinutes(100 + i); if (!guilty && fell) { l.RemoveAt(l.Count - 1); l.RemoveAt(l.Count - 1); } else if (!fell) l.Add(at(end) + "\tia\t"); l.Add(at(end) + "\tfim\t" + (fell ? "corte" : "normal")); if (fell) falls.Add(new Failure { Kind = "blue", Code = "0x113", Time = at(end.AddMinutes(2)) }); } };
            build(true); List<Suspect> s = Suspect.Find(l, day.AddDays(20), falls); Suspect ai = s.Find(delegate(Suspect x) { return x.Kind == "ia"; }), game = s.Find(delegate(Suspect x) { return x.Kind == "jogo"; }); Check("aponta sozinho o que estava ligado nas quedas: " + (ai == null ? "nada" : ai.Text), ai != null && ai.Strong && s[0] == ai && ai.With == 4 && ai.Falls == 4 && ai.Share < .15); Check("e não culpa o que só passa muito tempo ligado", game == null || !game.Likely);
            build(false); s = Suspect.Find(l, day.AddDays(20), falls); Check("quedas sem a IA não culpam a IA", !s.Exists(delegate(Suspect x) { return x.Kind == "ia" && x.With > 0; }));
            Check("com uma queda só não acusa ninguém", Suspect.Find(l, day.AddDays(20), falls.GetRange(0, 1)).Count == 0); Diagnosis g = Diagnosis.Make(falls, new Dictionary<string, Day>(), new List<Change>(), day.AddDays(13), null); Check("sem registro o diagnóstico segue igual", g.Clues.Count > 0);
            build(true); s = Suspect.Find(l, day.AddDays(20), falls); g = Diagnosis.Make(falls, new Dictionary<string, Day>(), new List<Change>(), day.AddDays(13), s); Check("a suspeita aparece no diagnóstico", g.Clues.Exists(delegate(Clue x) { return x.Title == ai.Title && x.Sure == "Suspeita"; }));
            Nudge told = Alive.Look(1, new List<Session>(), falls, new List<Chore>(), null, 200, falls[3].When.AddMinutes(9), s).Find(delegate(Nudge x) { return x.Key.StartsWith("queda"); }); Check("o aviso da queda já diz o suspeito: " + (told == null ? "nada" : told.Text), told != null && told.Text.Contains(ai.Title)); Check("o motor da NVIDIA só é oferecido a quem pode usar", Motor.Suits("621.47") && !Motor.Suits("472.12") && !Motor.Suits(null));
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-rastro-" + Guid.NewGuid().ToString("N")), was = Trail.Home; Directory.CreateDirectory(dir); try
            {
                Trail.Home = dir; DateTime t0 = DateTime.Now.AddMinutes(-30); Trail.Begin(t0); Trail.Set("jogo", "a.exe"); Trail.Set("jogo", "a.exe"); Trail.Beat(t0.AddMinutes(10)); Trail.Home = null; Trail.Home = dir; Trail.Begin(DateTime.Now); List<string> r = Trail.Read(dir); Check("depois de uma queda, o fim fica no último sinal de vida (" + r.Count + " linhas)", r.Count == 4 && r[2].EndsWith("\tfim\tcorte") && r[3].Contains("\tinicio\t") && r[1].EndsWith("\tjogo\ta.exe")); Trail.End(DateTime.Now); Trail.Home = null; Trail.Home = dir; Trail.Begin(DateTime.Now); Check("fechado direito não vira queda", Trail.Read(dir).FindAll(delegate(string x) { return x.EndsWith("corte"); }).Count == 1);
            }
            finally { Trail.Home = was; Directory.Delete(dir, true); }
        }
    }
}
