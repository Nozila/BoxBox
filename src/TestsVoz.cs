using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Talking with it: changing the sentence on the way, speaking over it, and it noticing things by itself. No microphone, no sound and no network.
    static partial class Tests
    {
        static void Course_()
        {
            Table("pedido corrigido no meio da frase", new string[] { "abre o Word, não, o Excel|abre o Excel", "abre o Word, quer dizer, Excel|abre o Excel", "coloca um timer de 10 minutos, quer dizer, 15 minutos|coloca um timer de 15 minutos", "coloca um timer de 10 minutos, não, 15|coloca um timer de 15 minutos", "me lembra às 8 de ligar, não, às 9|me lembra às 9 de ligar", "toca Lua Torta no Spotify, aliás, no YouTube|toca Lua Torta no YouTube", "abre o navegador e toca Lua Torta, aliás, pausa a música|abre o navegador e pausa a música", "abre o bloco de notas, não, o Paint|abre o Paint", "abre o Word, não, o Excel, não, o Paint|abre o Paint",
                "manda pra Ana que eu não vou, aliás, vou sim|manda pra Ana que eu não vou, aliás, vou sim", "pesquisa se na verdade a terra é redonda|pesquisa se na verdade a terra é redonda", "que horas são|que horas são", "não quero|não quero", "abre o Word, não?|abre o Word, não?", "acho que não|acho que não" }, delegate(string s) { return Course.Settle(s); });
            Table("pedido de que a pessoa desistiu", new string[] { "abre o Word, esquece|sim", "abre o Word, não, deixa pra lá|sim", "pesquisa voos para Lisboa esquece isso|sim", "abre o Word, não|sim", "abre a loja e cancela|não", "manda pra Ana deixa pra lá|não", "esquece isso|não", "ele vem ou não|não" }, delegate(string s) { return Course.Settle(s) == "" ? "sim" : "não"; });
            Check("à espera da correção, a frase não acabou", Course.Turning("abre o Word, quer dizer") && !Course.Turning("acho que não") && Ahead.Rest("abre o Word, quer dizer") == 12); Check("o que mudou não fica aberto", !Ahead.Wanted("Word", "abre o Excel") && Ahead.Wanted("Word", "abre o Word e escreve oi") && !Ahead.Wanted("Word", ""));
            Table("fim da conversa", new string[] { "era só isso|sim", "tchau|sim", "valeu, até mais|sim", "é isso que eu quero|não", "até amanhã às oito|não" }, delegate(string s) { return Course.Bye(s) ? "sim" : "não"; });

            DateTime t = new DateTime(2026, 5, 4, 14, 0, 0); Diary d = new Diary(); Wake w = new Wake("Marvin", null); Listener l = new Listener(); Func<string, double, string> hear = delegate(string s, double at) { Hint h = l.Hear(s, t.AddSeconds(at), d, w); return h == null ? "nada" : h.Kind + ":" + h.Text + (h.First == null ? "" : "<" + h.First); };
            string one = hear("marvin abre o navegador", 0), two = hear("e procura uma receita de bolo", 1.5), three = hear("de cenoura", 3); Check("frase dita em pedaços é uma só: " + two + " " + three, one == "command:abre o navegador" && two == "command:e procura uma receita de bolo<abre o navegador" && three == "command:de cenoura<abre o navegador e procura uma receita de bolo");
            Check("depois da pausa longa, já não é com ele", hear("e vamos sair", 9) == "nada"); hear("marvin abre o Word", 20); Check("conversa de quem está perto não entra no pedido", hear("que calor hoje", 21) == "nada" && hear("e aí cara", 21.5) == "nada"); hear("marvin abre o Word", 30); Check("para, logo depois do pedido, dispensa o nome", hear("para", 31) == "stop:"); hear("marvin abre o Word", 40); l.Hold(t.AddSeconds(40.6)); Check("conta de quando a pessoa voltou a falar, e não de quando terminou", hear("e escreve uma lista bem comprida", 46).Contains("<abre o Word"));
            int turns = 0; for (int i = 0; i < 6; i++) { l.Answered(t.AddSeconds(100 + i * 10), true, true); if (hear("quero saber mais", 102 + i * 10).StartsWith("command:")) turns++; } l.Answered(t.AddSeconds(200), true, true); Check("conversa segue enquanto a pessoa responde, e termina quando ela diz (" + turns + ")", turns == 6 && hear("era só isso", 202) == "bye:" && hear("quero saber mais", 204) == "nada");
            Breath b = new Breath(0); bool up = b.Cut(3.2), same = b.Cut(1); int high = b.More; for (int i = 0; i < 15; i++) b.Whole(); Check("aprende a pausa de cada pessoa, com limite", up && !same && high == 5 && b.More == 4 && new Breath(99).More == 6);
        }

        static void Murmur_()
        {
            const string said = "A previsão para hoje é de chuva à tarde, com máxima de 27 graus. Quer que eu marque um lembrete para levar o guarda-chuva?"; Wake w = new Wake("Box Box", null); Func<string, bool> name = delegate(string s) { return w.Match(s) != null; }; Func<Murmur> fresh = delegate { Murmur x = new Murmur(); x.Begin(1, said); return x; };
            Table("a própria voz não conta como fala da pessoa", new string[] { "a previsão para hoje é de chuva|nada", "a previzão para oje é de chuva|nada", "com máxima de vinte e sete graus|nada", "marque um lembrete para levar o guarda-chuva|nada", "a previsão para hoje para|nada", "a previsão para hoje para aí|para aí", "previsão para hoje é de deixa isso abre o navegador|deixa isso abre o navegador", "box box para|box box para", "box box que horas são|box box que horas são", "não quero|nada" }, delegate(string s) { return fresh().Left(s, name); });
            Murmur e = fresh(); bool leaks = e.Leaks; e.Begin(2, said); e.Begin(3, said); Check("com fone, em que a voz dele não volta, basta falar pouco", leaks && !e.Leaks && e.Left("não quero", name) == "não quero" && e.Left("para", name) == "para"); e.Left("a previsão para hoje é de chuva", name); e.Begin(4, said); Check("de volta à caixa de som, ele torna a desconfiar", e.Leaks);
            string was = Saying.Channel; try { Saying.Channel = "BoxBox.Teste." + Guid.NewGuid(); using (Saying a = new Saying()) using (Saying b = new Saying()) { bool none = b.Id == 0; a.Begin("Já são três da tarde."); bool during = b.Id != 0 && b.End == null && b.Text == "Já são três da tarde."; a.Over(); Check("quem escuta sabe o que está sendo dito em outro processo", none && during && b.End != null); } } finally { Saying.Channel = was; }
        }
    }
}
