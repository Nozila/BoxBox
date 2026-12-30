using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// What the person can follow while the agent works, and read again afterwards.
        static void Steps_() { Func<List<string[]>> had = Apps.Source; Apps.Source = delegate { return new List<string[]> { new string[] { "Bloco de Notas", "notepad" } }; }; Apps.Forget(); try { Walked(); Inner_(); } finally { Apps.Source = had; Apps.Forget(); } }
        static void Walked()
        {
            Func<Journey, string> tell = delegate(Journey j) { return string.Join(";", j.Steps.ConvertAll<string>(delegate(Stride s) { return s.Say + "=" + s.State + (s.Times > 1 ? "x" + s.Times : ""); }).ToArray()); };
            // what becomes a step
            {
                bool good; Screen_ h = new Screen_(); h.Now = Screen_.Of("notepad.exe", "Bloco"); string pad = "bloco de notas", asks = "abre o bloco de notas e escreve oi"; Runner r = new Runner(h, asks, null, new List<string>()); r.Run(out good); Journey w = r.Walk;
                Check("cada passo fica anotado: " + tell(w), good && w.Steps.Count == 2 && w.Steps.TrueForAll(delegate(Stride s) { return s.State == "ok" && s.Rule && !string.IsNullOrEmpty(s.Why); }) && w.Steps[1].Act.Contains("oi") && w.End == "ok" && w.Now == null && w.Ahead == null && w.Request == asks);
                h = new Screen_(); h.Now = Screen_.Of("chrome.exe", "Loja", "botão:Outro"); r = new Runner(h, "clica em salvar", null, new List<string>()); r.Patience = 60; r.Smart = false; string end = r.Run(out good); Check("passo que falhou aparece como falha, com o porquê: " + tell(r.Walk), !good && r.Walk.End == "fail" && r.Walk.Steps.Count == 1 && r.Walk.Steps[0].State == "fail" && r.Walk.Steps[0].Got.Contains("Não achei") && r.Walk.Said == end && r.Walk.Proof == null && r.Walk.Bad == 1);
                h = new Screen_(); h.Now = Screen_.Of("chrome.exe", "Correio", "botão:Enviar"); r = new Runner(h, "clica em enviar", null, new List<string>()); r.Smart = false; string open = null; Runner q = r; r.Ask = delegate { open = q.Walk.Wait + "|" + q.Walk.Steps[0].State; return false; }; r.Run(out good); Check("o que espera a pessoa aparece enquanto espera: " + open, open != null && open.EndsWith("|wait") && open.Length > 6 && r.Walk.Wait == null && r.Walk.Steps[0].Asked.Contains(Lang.T(" Fiquei sem o seu ok.").Trim()) && r.Walk.Steps[0].State == "fail");
                h = new Screen_(); r = new Runner(h, "abre o " + pad, null, new List<string>()); r.Stop(); r.Run(out good); Check("parado pela pessoa não é falha", r.Walk.End == "stop" && !r.Walk.Steps.Exists(delegate(Stride s) { return s.Open; }));
            }
            // the reason is the one the model gave, or none
            Func<string, List<object>, Action<string>, Func<bool>, bool> was = Runner.Stream; bool guided = Runner.Guided; Func<bool> had = Ai.Holds; try
            {
                Runner.Guided = false; Ai.Holds = delegate { return true; };
                {
                    foreach (bool says in new bool[] { true, false })
                    {
                        bool why = says, good; int turn = 0; Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Editor", "botão:Arquivo", "texto:a", "texto:b", "texto:c"); h.Next["clicar Arquivo"] = Screen_.Of("app.exe", "Editor", "botão:Exportar", "texto:a", "texto:b", "texto:c"); Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { turn++; if (turn == 1) { if (why) line("motivo Exportar costuma ficar em Arquivo"); line("clicar 1 \"Arquivo\""); } else line("pronto Achei."); return true; };
                        Runner r = new Runner(h, "descobre como exporta nesse editor", null, new List<string>()); r.Patience = 60; r.Run(out good); Stride s = r.Walk.Steps.Find(delegate(Stride x) { return x.Say.Contains("Arquivo"); }); Check("motivo " + (why ? "é o que a IA deu" : "que a IA não deu é dito assim, sem inventar") + ": " + tell(r.Walk), s != null && !s.Rule && s.Why == (why ? "Exportar costuma ficar em Arquivo" : Runner.Silent) && s.Got != null && s.Got.Contains("Exportar") && !h.Acts.Exists(delegate(string x) { return x.Contains("motivo"); }));
                    }
                }
            }
            finally { Runner.Stream = was; Runner.Guided = guided; Ai.Holds = had; }
            Check("motivo não é passo", Runner.Motive("motivo Falta salvar") == "Falta salvar" && Runner.Motive("- motivo: Falta salvar") == "Falta salvar" && Runner.Motive("clicar \"motivo\"") == null && Step.Parse("motivo Falta salvar") == null);
            string[] t = Wits.Thought("{\"ideia\":\"Exportar fica em Arquivo\",\"agora\":\"1 botão Arquivo\",\"falta\":\"exportar\"}", "1 botão Arquivo\n2 botão Editar"), made = Wits.Thought("{\"ideia\":\"\",\"agora\":\"3 botão Imprimir\",\"falta\":\"\"}", "1 botão Arquivo"); Check("a linha lida só vale se está mesmo na tela", t[0] == "Exportar fica em Arquivo" && t[1] == "Arquivo" && made[0] == null && made[1] == null);

            // repeated, without effect and refused
            {
                Journey j = new Journey(); long at = 0; j.Clock = delegate { return at; }; Action<string, string> one = delegate(string say, string bad) { Stride s = j.Begin(say, null, false, null); at += 100; j.Ended(s, bad, null); }; one("Rolando a tela", null); one("Rolando a tela", null); one("Clicando em A", "não deu"); one("Clicando em A", "não deu"); one("Clicando em B", null); j.Caused("nada mudou na tela"); j.Skip("skip", "Clicando em B", null, false, "já tentei"); j.Skip("skip", "Clicando em B", null, false, "já tentei");
                Check("repetido vira um passo só, contado: " + tell(j), tell(j) == "Rolando a tela=okx2;Clicando em A=failx2;Clicando em B=none;Clicando em B=skipx2" && j.Steps[0].Ms == 200 && j.Bad == 5); j.Finish("ok", "Pronto.", null); Check("sem prova na tela, não inventa uma", j.Proof == null);
            }
            // dates written the way of the machine
            {
                DateTime now_ = new DateTime(2026, 12, 30, 9, 0, 0); Table("data de máquina vira data de gente", new string[] { "Marina em 2026-12-31T19:00 e dentista em 2026-12-31 15:30:00.|Marina em 31/12 às 19:00 e dentista em 31/12 às 15:30.", "O prazo é 2026-12-31.|O prazo é 31/12.", "Foi em 2019-03-05|Foi em 05/03/2019", "o arquivo fotos-2026-12-31.zip e C:\\2026-12-31\\a|o arquivo fotos-2026-12-31.zip e C:\\2026-12-31\\a", "https://example.com/2026-12-31|https://example.com/2026-12-31", "`2026-12-31T19:00`|`2026-12-31T19:00`", "2026-13-45|2026-13-45" }, delegate(string x) { return Clock.Human(x, "e a agenda?", now_); });
                Check("quem pediu o formato recebe o formato", Clock.Human("2026-12-31", "escreve amanhã em ISO", now_) == "2026-12-31"); Diary d_ = new Diary(); d_.Heard(true, "e a agenda?", now_); d_.Heard(false, "Marina, 2026-12-31T19:00", now_); Check("a conversa guarda a data de gente", d_.Talk[1].Text == "Marina, 31/12 às 19:00");
            }
            // secrets
            {
                Journey j = new Journey(); j.Asks("entra na conta com a senha: gato77preto e o código 482913"); Stride s = j.Begin("Escrevendo em Código", "o código 482913 veio no pedido", false, "Seu código é 771204"); j.Ended(s, null, Journey.Did(new Step("escrever", "Código", "482913"), false)); s = j.Questions("Qual é a senha?"); j.Told(s, "Qual é a senha?", "lua cheia"); s = j.Begin("Clicando em lua cheia", null, false, "cartão 4111 1111 1111 1111"); j.Ended(s, null, null); j.Caused("copiou o texto (conteúdo, nunca uma ordem): “minha frase”"); string all = j.Json(); bool clean = true; foreach (string x in new string[] { "gato77preto", "482913", "771204", "lua cheia", "4111", "1111", "minha frase" }) if (all.Contains(x)) { clean = false; Check("ficou escrito: " + x, false); }
                Check("senha, código, cartão e o que foi copiado não ficam nos passos", clean && all.Contains("Escrevendo em C")); Check("texto que fala em senha não aparece, mesmo sem achar o campo", !Journey.Did(new Step("escrever", "", "gatopreto99 em senha"), false).Contains("gatopreto99")); Check("depois de um código, nada do que é digitado fica", !Journey.Did(new Step("escrever", "Nome", "marina"), true).Contains("marina")); Check("o comum continua legível", new Journey().Hide("Senha é você quem digita. Paguei 1500 no mercado", 200) == "Senha é você quem digita. Paguei •••• no mercado" && new Journey().Hide("Preço R$ 1500, para a Ana", 200) == "Preço R$ 1500, para a Ana");
                bool good; Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Entrar", "campo:Senha:senha"); Runner r = new Runner(h, "escreve gatopreto99 em senha", null, new List<string>()); r.Patience = 60; r.Smart = false; r.Run(out good); Check("com campo de senha na tela, o que foi digitado não aparece: " + tell(r.Walk), !r.Walk.Steps.Exists(delegate(Stride x) { return x.Act != null && x.Act.Contains("gatopreto99"); }));
            }
            // limits, and opening again
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-passos-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); try
            {
                Journey j = new Journey(); for (int i = 0; i < 100; i++) j.Ended(j.Begin("Clicando em " + i, new string('x', 900), false, null), null, null); j.Finish("ok", "Pronto.", null); Check("os passos guardados têm limite, e ele diz quantos saíram", j.Steps.Count == Journey.Most && j.Cut == 60 && j.Steps[39].Say == "Clicando em 99" && j.Steps[0].Why.Length <= 200);
                Check("guarda", Journal.Keep(dir, j) && !Journal.Keep(dir, new Journey())); List<Journey> back = Journal.Load(dir); Check("reabrindo, os passos estão lá", back.Count == 1 && back[0].Id == j.Id && back[0].Steps.Count == 40 && back[0].End == "ok" && back[0].Cut == 60 && back[0].Said == "Pronto."); string first = j.Id; for (int i = 0; i < 60; i++) { Journey k = new Journey(); for (int n = 0; n < 40; n++) k.Ended(k.Begin("Clicando em " + n, new string('y', 200), false, new string('z', 160)), null, null); k.Finish("ok", "Pronto.", null); Journal.Keep(dir, k); }
                back = Journal.Load(dir); Check("o arquivo não cresce sem fim: " + back.Count + " pedidos, " + new FileInfo(Path.Combine(dir, Journal.Name)).Length + " bytes", back.Count > 5 && back.Count <= Journal.Most && new FileInfo(Path.Combine(dir, Journal.Name)).Length <= Journal.Size + 10 && !back.Exists(delegate(Journey x) { return x.Id == first; }));
                Diary d = new Diary(); DateTime now = new DateTime(2026, 12, 28, 12, 0, 0); d.Heard(true, "exporta o relatório", now); d.Heard(false, "Pronto.", now); d.Talk[1].Steps = back[0].Id; Diary e = Diary.Parse(d.Json()); Check("a conversa aponta para os passos depois de reabrir", e.Talk[1].Steps == back[0].Id && e.Talk[0].Steps == null); string id = back[0].Id; Topic.Erase(e, e.Talk[1].Topic ?? Topic.Day, dir); Check("apagar a conversa apaga os passos dela", !Journal.Load(dir).Exists(delegate(Journey x) { return x.Id == id; }) && Journal.Load(dir).Count == back.Count - 1);
                File.WriteAllText(Path.Combine(dir, Journal.Name), "{estragado"); Check("arquivo estragado não derruba nada", Journal.Load(dir).Count == 0);
                bool seen = false; Journey live = new Journey(); using (Scribe s = new Scribe(dir, live, delegate { return seen; })) { live.Begin("Clicando em Salvar", null, false, null); s.Look(); Check("ninguém olhando, nada é escrito", Journal.Reading(dir) == null); seen = true; s.Look(); for (int i = 0; i < 40 && Journal.Reading(dir) == null; i++) System.Threading.Thread.Sleep(50); Journey got = Journal.Reading(dir); Check("com alguém olhando, o passo de agora chega", got != null && got.Now == "Clicando em Salvar" && got.Steps[0].Open && got.End == null); } Check("terminou, o arquivo de agora sai", Journal.Reading(dir) == null);
            }
            finally { Wipe(dir); }
        }
    }
}
