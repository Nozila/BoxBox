using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// What the pages keep folded: found by the words of the person, and the columns that end together.
        static void Folds_()
        {
            string lost = "", twice = ""; HashSet<string> ids = new HashSet<string>(); foreach (string[] f in Folds.All) { if (Folds.Find(f[0], f[2]) != f[1]) lost += f[1] + "; "; if (!ids.Add(f[1])) twice += f[1] + "; "; if (!Ui.Calls.ContainsKey(f[0])) lost += f[0] + "; "; } Check("dobrados: cada um é achado pelo próprio título" + (lost == "" ? "" : ": " + lost), lost == ""); Check("dobrados: nenhum nome repetido" + (twice == "" ? "" : ": " + twice), twice == "");
            Table("dobrados: a busca abre o que a palavra pede", new string[] { "machine|curva de undervolt|curve", "machine|undervolt|curve", "machine|TURBO|cpu", "machine|núcleos|cpu", "machine|pl1|volts", "machine|ventoinhas|fans", "machine|driver novo|fine", "machine|zzz|nada", "machine||nada", "controls|undervolt|nada", "controls|ssd|health", "controls|planilhas|health", "controls|sair da tomada|nada", "controls|tomada|presets", "advice|bios|reach-other", "memory|bios|maker", "memory|driver|drivers", "memory|tela azul|nada", "memory|causa|weighed", "#general|cores|looks", "#general|pasta|kept", "#general|cafe|about", "#assist|legenda|captions", "#assist|orçamento|me", "#assist|silêncio|speaking", "#assist|personalidade|manner", "#links|mcp|tools", "#links|spotify|music", "#links|gmail|mail" }, delegate(string q) { int c = q.IndexOf('|'); return Folds.Find(q.Substring(0, c), q.Substring(c + 1)); });
            Dictionary<string, string> calls = new Dictionary<string, string>(Ui.Calls); Folds.Teach(calls); string once = calls["machine"]; Folds.Teach(calls); Check("dobrados: a busca do menu aprende as palavras uma vez só", once == calls["machine"] && once.Contains("speed shift") && once.StartsWith(Ui.Calls["machine"].Substring(0, 20)));
            int[] at = Folds.Level(new double[] { 300, 320, 240, 90, 130 }); double l = 0, r = 0; double[] high = { 300, 320, 240, 90, 130 }; for (int i = 0; i < 5; i++) if (at[i] == 0) l += high[i]; else r += high[i]; Check("colunas: terminam juntas", at[0] == 0 && Math.Abs(l - r) <= 40);
            at = Folds.Level(new double[] { 200, 200, 200, 200 }); Check("colunas: entre iguais vale a ordem de leitura", at[0] == 0 && at[1] == 1 && at[2] == 0 && at[3] == 1); Check("colunas: um cartão ou nenhum não quebra", Folds.Level(new double[0]).Length == 0 && Folds.Level(new double[] { 50 })[0] == 0);
            at = Folds.Level(new double[] { 500, 100, 100, 100 }); DayNext_(); DateTime late = new DateTime(2026, 12, 25, 14, 0, 0); Check("conversa: tarefa parada continua por dois dias, depois precisa ser pedida de novo", Ui.Fresh_(new Deed { Time = "2026-12-24 09:00:00" }, late) && !Ui.Fresh_(new Deed { Time = "2026-12-20 09:00:00" }, late)); Check("colunas: um cartão alto fica sozinho", at[0] == 0 && at[1] == 1 && at[2] == 1 && at[3] == 1);
        }
        static void DayNext_()
        {
            DateTime now = new DateTime(2026, 12, 25, 14, 0, 0); List<Event> ev = new List<Event> { new Event { Title = "Dentista", At = "2026-12-25 15:00:00", Minutes = 60 }, new Event { Title = "Aula", At = "2026-12-25 13:30:00", Minutes = 60 }, new Event { Title = "Café com a Marina", At = "2026-12-25 09:00:00", Minutes = 30 }, new Event { Title = "Feriado", At = "2026-12-25 00:00:00", Minutes = 1440 }, new Event { Title = "Longe", At = "2027-02-01 10:00:00", Minutes = 30 } };
            List<Alarm> al = new List<Alarm> { new Alarm { Kind = "reminder", Text = "Lembrar do dentista", At = "2026-12-25 14:30:00" }, new Alarm { Kind = "alarm", Text = "", At = "2026-12-26 07:00:00" } }; List<Pact> pacts = new List<Pact> { new Pact { What = "Mandar o contrato para o Rafa", Due = "2026-12-26 00:00:00" }, new Pact { What = "Sem data" } };
            List<Event> l = Ui.Ahead_(now, 7, ev, al, pacts); string said = string.Join("; ", l.ConvertAll<string>(delegate(Event e) { return e.Title; }).ToArray()); Check("dia: o que vem a seguir, em ordem, sem o que passou e sem repetir: " + said, said == "Aula; Dentista; Feriado; " + Lang.T("Alarme") + "; Mandar o contrato para o Rafa"); Check("dia: sem nada marcado, a lista fica vazia", Ui.Ahead_(now, 7, new List<Event>(), new List<Alarm>(), new List<Pact>()).Count == 0);
        }
    }
}
