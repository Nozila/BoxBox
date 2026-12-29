using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// What it notices by itself about the health of the computer, with invented processes, and how it is told to be quiet.
    static partial class Tests
    {
        static void Upkeep_()
        {
            DateTime now = new DateTime(2026, 5, 4, 15, 0, 0); Func<Upkeep> fresh = delegate { Upkeep x = new Upkeep(); x.Window = delegate(int id) { return id == 9; }; x.Label = delegate(Toil t) { return t.Name; }; return x; }; Func<List<Nudge>, string> kinds = delegate(List<Nudge> l) { return string.Join(" ", l.ConvertAll<string>(delegate(Nudge n) { return Senses.Kind(n.Key); }).ToArray()); };
            // minutes: how long it goes on; cores: how much of them each second; step: minutes between two looks
            Func<int, string, double, int, int, double, List<Nudge>> run = delegate(int id, string name, double cores, int minutes, int step, double open) { Upkeep u = fresh(); int m = 0; for (; m <= minutes; m += step) u.Add(now.AddMinutes(m), new List<Toil> { new Toil { Id = id, Name = name, Cpu = 5000 + m * 60000.0 * cores, Gb = 6 }, new Toil { Id = 77, Name = "calmo", Cpu = 100, Gb = .2 } }, open, open * 16); return u.Tell(now.AddMinutes(m - step), 8); };
            List<Nudge> got = run(5, "luatorta", 2, 14, 2, .5); Check("programa escondido que não larga o processador, com o número medido: " + (got.Count > 0 ? got[0].Text : "nada"), kinds(got) == "fundo" && got[0].Text.StartsWith("luatorta") && got[0].Text.Contains("25") && got[0].Text.Contains("14") && Senses.Kind(got[0].Key) == "fundo");
            Check("pouco tempo, pouco uso, com janela, do Windows ou com o PC dormindo no meio não contam", kinds(run(5, "luatorta", 2, 8, 2, .5)) == "" && kinds(run(5, "luatorta", .3, 20, 2, .5)) == "" && kinds(run(9, "luatorta", 2, 20, 2, .5)) == "" && kinds(run(5, "TiWorker", 2, 20, 2, .5)) == "" && kinds(run(5, "svchost", 2, 20, 2, .5)) == "" && kinds(run(5, "luatorta", 2, 40, 10, .5)) == "");
            { Upkeep u = fresh(); for (int m = 0; m <= 20; m += 2) u.Add(now.AddMinutes(m), new List<Toil> { new Toil { Id = 5, Name = "luatorta", Cpu = (m < 10 ? m : 10) * 120000.0, Gb = 1 } }, .5, 8); Check("quem já parou não é acusado", kinds(u.Tell(now.AddMinutes(20), 8)) == ""); u.Forget(); Check("depois de um jogo, a conta recomeça", kinds(u.Tell(now, 8)) == ""); }
            got = run(5, "luatorta", .1, 10, 2, .04); Check("memória quase cheia por muito tempo, e quem mais usa: " + (got.Count > 0 ? got[0].Text : "nada"), kinds(got) == "memoria" && got[0].Text.Contains("luatorta") && kinds(run(5, "luatorta", .1, 4, 2, .04)) == "" && kinds(run(5, "luatorta", .1, 10, 2, .2)) == "");
            { Upkeep u = fresh(); u.Slow(new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>("Disco Lua", 1) }, true, 5.5); got = u.Tell(now, 8); bool both = kinds(got) == "defeito reinicio" && got[0].Text.Contains("Disco Lua") && got[0].Rank == 2 && got[1].Text.Contains("5"); u.Slow(new List<KeyValuePair<string, int>>(), true, 1); Check("disco que avisa defeito vem antes, e reinício só depois de dias", both && kinds(u.Tell(now, 8)) == ""); }
            foreach (string k in "defeito memoria fundo reinicio prova".Split(' ')) if (!Array.Exists(Senses.Kinds, delegate(string[] x) { return x[0] == k; })) Check("sem botão para calar: " + k, false);
            Company free = new Company(), film = new Company(); film.Full = true; Nudge low = new Nudge { Key = "fundo a 1", Grave = true, Text = "x" }, urgent = new Nudge { Key = "bateria 1", Rank = 3, Grave = true, Text = "y" }; List<Nudge> two = new List<Nudge> { low, urgent }, one = new List<Nudge> { low }; Diary d = new Diary(); Check("em jogo, filme ou reunião nada disso aparece", Senses.Choose(one, d, free, now) == low && Senses.Choose(one, d, film, now) == null);
            Table("silêncio pedido com as próprias palavras, até quando", new string[] { "fica quieto hoje|05/05 00:00", "não me chama por duas horas|04/05 17:00", "não puxa conversa hoje|05/05 00:00", "me deixa em paz por 30 minutos|04/05 15:30", "silêncio por meia hora|04/05 15:30", "não me avisa nada até amanhã|05/05 08:00", "fica quieto|nada", "não me chama de Leo|nada", "o carro fica quieto hoje|nada" }, delegate(string s) { Diary x = new Diary(); return Senses.Answer(s, x, now) == null || x.Calm == null ? null : Store.Time(x.Calm).ToString("dd/MM HH:mm", System.Globalization.CultureInfo.InvariantCulture); });
            Reply said = Senses.Answer("fica quieto hoje", d, now); bool quiet = said != null && Senses.Choose(two, d, free, now.AddHours(3)) == null && Senses.Choose(two, d, free, now.AddHours(10)) != null && Diary.Parse(d.Json()).Calm == d.Calm; Reply back = Senses.Answer("pode me chamar de novo", d, now.AddHours(1)); Check("quieto por um tempo é quieto para tudo, passa sozinho e volta quando a pessoa quer", quiet && back != null && d.Calm == null && Senses.Choose(two, d, free, now.AddHours(1)) == urgent);
        }
    }
}
