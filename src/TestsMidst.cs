using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// A request that was being done on the screen when the program closed: it is found again, goes on from where it was, and what already had an effect is never repeated without a new yes.
    static partial class Tests
    {
        static void Midst_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-meio-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(dir); try
            {
                DateTime now = DateTime.Now, when; string go; const string ask = "preenche o cadastro da Lua Torta no site"; Func<Diary> asked = delegate { Diary x = new Diary(); x.Heard(true, "Preenche o cadastro da Lua Torta no site", now.AddMinutes(-2)); x.Begins(ask); return x; };
                Journey j = new Journey(); j.Asks(ask); Scribe s = new Scribe(dir, j, delegate { return false; }); bool born = Midst.Any(dir); j.Ended(j.Begin("Escrevendo em Nome", null, false, null), null, "Escrevi “Ana” em Nome"); j.Begin("Clicando em Avançar", null, false, null);
                Journey cut = Midst.Read(dir, out when); Check("cada passo chega ao disco antes de ser feito", born && cut != null && cut.Steps.Count == 2 && cut.Steps[1].Open && Journal.Reading(dir) == null);
                Diary d = asked(); bool found = Midst.Recover(cut, now.AddMinutes(-1), d, now, out go); d = Diary.Parse(d.Json()); Check("cortado há pouco e sem nada que pedisse o sim: continua sozinho", found && go == ask && d.Doing == null && d.Deed != null && d.Deed.Cut && !d.Deed.Good); Check("quem continua sabe o que foi feito e qual passo ninguém viu acabar: " + d.Deed.Trail.Replace("\n", " / "), d.Deed.Trail.Contains("“Ana” em Nome -> deu certo") && d.Deed.Trail.Contains("Clicando em Avançar -> o programa fechou aqui") && d.Deed.Did.Count == 1);
                Check("o caminho aprendido não recomeça do primeiro passo", Midst.Continues(d, ask) && !Midst.Continues(d, "abre o YouTube"));
                List<Nudge> l = Senses.Look(d, null, null, null, now.AddMinutes(1)).FindAll(delegate(Nudge n) { return Senses.Kind(n.Key) == "travado"; }); Check("o aviso tem o botão de continuar", l.Count == 1 && l[0].Help.Go == "say:" + ask);
                d.Begins(ask); Midst.Recover(cut, now, d, now, out go); Check("cortado de novo no mesmo pedido, espera a pessoa em vez de insistir", go == null && d.Deed.Cut);
                d = asked(); Midst.Recover(cut, now.AddHours(-9), d, now, out go); Check("depois de horas desligado, pergunta antes de mexer na tela", go == null && d.Deed != null && d.Deed.Cut);
                j.Waits("Posso enviar a mensagem para Ana Torta?"); j.Allowed(true); cut = Midst.Read(dir, out when); d = asked(); Midst.Recover(cut, now.AddMinutes(-1), d, now, out go); string again = Midst.Warn(d.Deed.Trail, "Posso enviar a mensagem para Ana Torta?"); Check("o que já teve o sim não é repetido sozinho, e a nova pergunta avisa: " + again.Replace("\n", " / "), go == null && again.Contains("pode já ter sido feito") && Midst.Warn(d.Deed.Trail, "Posso apagar o arquivo antigo?") == "Posso apagar o arquivo antigo?" && Midst.Warn(null, "Posso?") == "Posso?");
                d = asked(); d.Doing = null; Check("o que a pessoa mandou parar não volta", !Midst.Recover(cut, now, d, now, out go) && go == null && d.Deed == null);
                Midst.Leaving = true; try { s.Dispose(); } finally { Midst.Leaving = false; } bool stays = Midst.Any(dir); s = new Scribe(dir, new Journey(), delegate { return false; }); s.Dispose(); Check("fechar o programa guarda o meio do caminho, e terminar apaga", stays && !Midst.Any(dir));
            }
            finally { Midst.Leaving = false; Wipe(dir); }
            Table("tarefa cortada que pode ser refeita sozinha", new string[] { "Me diz o tempo|sim", "Resume as notícias|sim", "Organiza os downloads|não", "Me diz o tempo e manda para a Ana|não", "Abre o YouTube|não", "Apaga o teclado|não", "Confere os e-mails e encaminha os do banco|não", "Verifica a impressora e reinicia o serviço|não", "Confirma a consulta de amanhã|não", "Vê o que está ocupando espaço e limpa a lixeira|não", "Procura programas velhos e desinstala|não", "Confere a previsão do tempo|sim", "Pesquisa o preço do trigo|sim" }, delegate(string x) { return Midst.Harmless(x) ? "sim" : "não"; });
            Diary e = new Diary(); DateTime t = new DateTime(2026, 12, 26, 8, 0, 1); foreach (string x in new string[] { "Me diz o tempo", "Organiza os downloads" }) e.Chores.Add(new Chore { Id = x, Text = x, Days = 127, At = 480, Next = "2026-12-27 08:00:00", Began = Store.Stamp(t) }); Chore.Wake(e, t.AddMinutes(3)); Check("ao reabrir, a que só consulta é refeita e a que mexe em algo espera a pessoa", e.Chores[0].Missed == null && Store.Time(e.Chores[0].Next) == t.AddMinutes(3) && e.Chores[1].Missed != null && e.Chores[1].Result.StartsWith("Parou no meio")); e.Chores[0].Began = Store.Stamp(t.AddMinutes(4)); e = Diary.Parse(e.Json()); Chore.Wake(e, t.AddMinutes(9)); Check("cortada de novo ao ser refeita, para de insistir e espera a pessoa", e.Chores[0].Missed != null && !e.Chores[0].Redone && e.Chores[0].Result.StartsWith("Parou no meio"));
            Company game = new Company(); game.Game = true; Nudge urgent = new Nudge { Key = "bateria 1", Rank = 3, Text = "x" }; List<Nudge> one = new List<Nudge> { urgent }; Check("com jogo aberto e de madrugada, nem o urgente puxa assunto", Senses.Choose(one, new Diary(), game, t) == null && Senses.Choose(one, new Diary(), new Company(), t.Date.AddHours(3)) == null && Senses.Choose(one, new Diary(), new Company(), t) == urgent);
        }
    }
}
