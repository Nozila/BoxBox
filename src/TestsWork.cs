using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Cerne
{
    /// Tests of what the agent does alone, of the old conversations, of the files, of the paths that adapt and of the other AIs.
    /// The files are made in a temporary folder and the AI is a small server on this computer.
    static partial class Tests
    {
        static Around At(DateTime now) { Around a = new Around(); a.Now = now; return a; }
        static string Flat(string s) { return " " + string.Join(" ", Talk.Words(s).ToArray()) + " "; }
        static Reply Told(string s, Diary d, DateTime now) { return Chore.Answer(s, Flat(s), d, At(now)); }

        static void Scheduling()
        {
            DateTime now = new DateTime(2026, 12, 25, 17, 52, 0); // a Friday
            Table("frases viram horário e tarefa", new string[] {
                "todo dia às 8h me diz o tempo|todo dia às 8:00 > 26/12 08:00 > Me diz o tempo", "me diz o tempo todo dia às 8h|todo dia às 8:00 > 26/12 08:00 > Me diz o tempo", "toda segunda às 9h abre o Gmail|toda segunda às 9:00 > 28/12 09:00 > Abre o Gmail",
                "toda segunda e quinta às 19:30 abre o YouTube|toda segunda e quinta às 19:30 > 28/12 19:30 > Abre o YouTube", "de segunda a sexta às 7h me diz quanto está o dólar|de segunda a sexta às 7:00 > 28/12 07:00 > Me diz quanto está o dólar", "todo dia 5 às 9h me lembra de pagar o aluguel|todo dia 5 às 9:00 > 05/01 09:00 > Me lembra de pagar o aluguel",
                "todo dia 31 às 9h me lembra do cartão|todo dia 31 às 9:00 > 31/12 09:00 > Me lembra do cartão", "a cada 2 horas me lembra de beber água|a cada 2 horas > 25/12 19:52 > Me lembra de beber água", "de hora em hora me diz quem usa a RAM|de hora em hora > 25/12 18:52 > Me diz quem usa a RAM", "a cada 1 minuto me diz o tempo|a cada 5 minutos > 25/12 17:57 > Me diz o tempo",
                "toda noite às 23h apaga o teclado|todo dia às 23:00 > 25/12 23:00 > Apaga o teclado", "nos fins de semana às 10h me diz o tempo|nos fins de semana às 10:00 > 26/12 10:00 > Me diz o tempo", "todo domingo às 20h me lembra do lixo|todo domingo às 20:00 > 27/12 20:00 > Me lembra do lixo",
                "todo dia eu corro no parque|nada", "me lembra de pausar em 40 minutos|nada", "gastei 40 no iFood|nada", "abre o YouTube|nada", "o dia foi bom|nada" }, delegate(string s) { Diary d = new Diary(); d.City = "Campinas"; Reply r = Told(s, d, now); if (d.Chores.Count == 0) return r == null ? null : r.Text; Chore c = d.Chores[0]; return c.When + " > " + Store.Time(c.Next).ToString("dd/MM HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " > " + c.Text; });
            Table("pedidos de vigiar", new string[] { "me avisa quando o dólar passar de 6|rate|USD|over|6", "me avisa se o dólar cair abaixo de 5,20|rate|USD|under|5.20", "fica de olho no bitcoin e avisa se chegar a 500 mil|rate|BTC|over|500000", "me avisa quando a página exemplo.com/fila mudar|page|exemplo.com/fila|", "me avisa quando aparecer ingresso na página exemplo.com|page|exemplo.com|ingresso", "me avisa quando “em estoque” aparecer em https://loja.com/p1|page|https://loja.com/p1|em estoque", "me avisa quando falarem prazo|nada", "me avisa quando der 10 minutos|nada" }.Select_(), delegate(string s) { Chore c = Chore.Watch(s, now); return c == null ? null : c.Eye.Replace('|', '/'); });
            Check("sem cidade, pergunta antes de marcar", Told("todo dia às 8h me diz o tempo", new Diary(), now).Text.StartsWith("De qual cidade")); Diary all = new Diary(); all.City = "Campinas"; Told("todo dia às 8h me diz o tempo", all, now); Told("me avisa quando o dólar passar de 6", all, now); Check("não atropela o que já existia", Brain.Rules("me avisa quando falarem prazo", new Diary(), At(now)) != null && Brain.Rules("me lembra de pausar em 40 minutos", new Diary(), At(now)).Text.IndexOf("ombin") < 0); string list = Told("minhas tarefas", all, now).Text; Check("lista as tarefas", list.Contains("Me diz o tempo, todo dia às 8:00") && list.Contains("a cada 15 minutos"));
            Told("pausa a tarefa do tempo", all, now); Check("pausa pelo assunto", !all.Chores[0].On && all.Chores[1].On); Told("apaga a tarefa do dólar", all, now); Check("apaga pelo assunto", all.Chores.Count == 1 && all.Chores[0].Text == "Me diz o tempo"); Told("liga a tarefa do tempo", all, now); Check("volta a valer", all.Chores[0].On); Diary back = Diary.Parse(all.Json()); Check("tarefa sobrevive ao disco", back.Chores.Count == 1 && back.Chores[0].When == "todo dia às 8:00");

            // When the time comes
            Diary due = new Diary(); due.City = "Campinas"; Told("todo dia às 8h me diz o tempo", due, now); Told("a cada 2 horas me lembra de beber água", due, now); Check("antes da hora nada acontece", Chore.Due(due, now.AddMinutes(30)).Count == 0); List<Chore> l = Chore.Due(due, now.AddHours(2.1)); Check("na hora sai só a que venceu, com a próxima já marcada", l.Count == 1 && Store.Time(l[0].Next) > now.AddHours(4)); l = Chore.Due(due, new DateTime(2026, 12, 26, 18, 0, 0)); Check("a que passou com o computador desligado não toca atrasada", !l.Exists(delegate(Chore c) { return c.Text == "Me diz o tempo"; }) && due.Chores[0].Result.StartsWith("Perdida")); Check("o programa dorme até a próxima", Math.Abs(Chore.Left(due, now) - (Store.Time(due.Chores[0].Next) < Store.Time(due.Chores[1].Next) ? Store.Time(due.Chores[0].Next) - now : Store.Time(due.Chores[1].Next) - now).TotalSeconds) < 1);

            // Doing it
            Func<string, decimal> bid = Chore.Bid; Func<string, string> page = Chore.Text_; try
            {
                Diary d = new Diary(); Told("me avisa quando o dólar passar de 6", d, now); Chore c = d.Chores[0]; Chore.Bid = delegate { return 5.4m; }; Chore.Outcome o = c.Run(At(now), false); Check("abaixo do valor fica quieto", o.Say == null && c.On && c.Result.Contains("5,4")); Chore.Bid = delegate { return 6.1m; }; o = c.Run(At(now), false); Check("avisa uma vez e para", o.Say.Contains("chegou a") && !c.On);
                Told("me avisa quando a página exemplo.com mudar", d, now); c = d.Chores[1]; string text = "Fila aberta agora, 12:30, com 15 vagas livres"; Chore.Text_ = delegate { return text; }; o = c.Run(At(now), false); bool first = o.Say == null; text = "Fila aberta agora, 12:45, com 15 vagas livres"; o = c.Run(At(now), false); bool clock = o.Say == null; text = "Fila aberta agora, 12:50, com 14 vagas livres"; o = c.Run(At(now), false); Check("página: guarda, ignora o relógio e avisa a mudança", first && clock && o.Say != null && c.On);
                Chore.Text_ = delegate { throw new WebException("x", WebExceptionStatus.NameResolutionFailure); }; o = c.Run(At(now), false); Check("sem internet tenta de novo, sem contar erro", o.Say == null && c.Fails == 0 && c.Wait == 1 && Store.Time(c.Next) == now.AddMinutes(10)); Chore.Text_ = delegate { throw new InvalidOperationException("Página fora do ar."); }; o = null; for (int i = 0; i < 3; i++) o = c.Run(At(now), false); Check("três erros pausam e contam", !c.On && o.Off && o.Say.StartsWith("Pausei"));
                Told("a cada 2 horas me lembra de beber água", d, now); Around a = At(now); a.Edit = delegate(Action<Diary> f) { f(d); }; a.Read = delegate { return d; }; o = d.Chores[2].Run(a, false); Check("lembrete repetido fala o texto", o.Say == "Beber água."); Told("todo dia às 8h abre o YouTube", d, now); c = d.Chores[3]; o = c.Run(a, true); Check("com jogo aberto, o que usa a tela espera", o.Act == null && o.Say.Contains("quando o jogo fechar") && c.Wait == 1); o = c.Run(a, true); Check("espera sem repetir o aviso", o.Say == null && c.Wait == 2); o = c.Run(a, false); Check("com a tela livre, passa ao agente", o.Act != null && c.Wait == 0);
                bool lights = false; a.Apply = delegate { lights = true; }; Told("toda noite às 23h apaga o teclado", d, now); d.Chores[4].Run(a, false); Check("muda o ajuste de verdade", lights);
            }
            finally { Chore.Bid = bid; Chore.Text_ = page; }
        }

        static void Recalling()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cerne-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                string f = Path.Combine(dir, "conversa.json"); bool ok; DateTime t = new DateTime(2026, 3, 2, 10, 0, 0); Diary.Edit(f, delegate(Diary d) { d.Heard(true, "qual hotel a gente escolheu em Gramado?", t); d.Heard(false, "Vocês ficaram com o Hotel Serra Azul, por causa do café da manhã.", t); for (int i = 0; i < 60; i++) { d.Heard(true, "quanto é " + i + " mais 2", t.AddHours(i + 1)); d.Heard(false, i + 2 + ".", t.AddHours(i + 1)); } }, out ok);
                List<Line> old = Past.Load(dir); Check("o que saiu da tela vai para o arquivo", old.Count == 42 && Diary.Load(f).Talk.Count == 80 && old[1].Text.Contains("Serra Azul")); DateTime now = new DateTime(2026, 12, 25, 17, 0, 0); List<Past.Exchange> l = Past.Find("hotel de Gramado", old, Diary.Load(f).Talk, 0, now, 4); Check("acha a pergunta com a resposta, meses depois", l.Count > 0 && l[0].Reply.Contains("Serra Azul")); Check("respeita o período pedido", Past.Find("hotel de Gramado", old, new List<Line>(), 30, now, 4).Count == 0);
                Diary.Edit(f, delegate(Diary d) { d.Setup.Past = false; for (int i = 0; i < 10; i++) d.Heard(true, "outra " + i, now); }, out ok); Check("desligado, não guarda", Past.Load(dir).Count == 42); Check("apagar apaga", Past.Erase(dir) && Past.Load(dir).Count == 0);
            }
            finally { Wipe(dir); }
            Table("perguntas sobre conversas antigas", new string[] { "o que a gente falou sobre o hotel?|hotel", "o que eu perguntei sobre viagem|viagem", "procura nas conversas o nome do mecânico|nome do mecânico", "quando eu falei de Gramado?|Gramado", "o que eu falei|nada", "quando é o natal|nada", "procura o arquivo contrato|nada" }, delegate(string s) { return Past.About(s); });
        }

        static void Filing()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cerne-teste-" + Guid.NewGuid()), down = Path.Combine(dir, "Downloads"); string was = Drawer.Folder; Directory.CreateDirectory(down); Directory.CreateDirectory(Path.Combine(dir, "Documents")); Drawer.Fake = Drawer.Folder = dir; DateTime now = DateTime.Now; try
            {
                Action<string, string> put = delegate(string n, string s) { string p = Path.Combine(down, n); File.WriteAllText(p, s); File.SetLastWriteTime(p, new DateTime(2026, 11, 3, 10, 0, 0)); }; foreach (string n in new string[] { "foto.JPG", "nota fiscal.pdf", "setup.exe", "dados.xyz", "filme.mkv", "baixando.crdownload", "atalho.lnk" }) put(n, n); File.WriteAllText(Path.Combine(down, "agora.txt"), "novo"); Directory.CreateDirectory(Path.Combine(down, "Imagens")); File.WriteAllText(Path.Combine(down, "Imagens", "foto.JPG"), "a que já estava");
                Diary d = new Diary(); Around a = At(now); Reply r = Drawer.Answer("organiza os downloads", Flat("organiza os downloads"), d, a); Check("mostra antes e não move nada", r.Text.Contains("5 arquivos") && r.Text.Contains("pode organizar") && File.Exists(Path.Combine(down, "foto.JPG"))); r = Drawer.Answer("pode organizar", Flat("pode organizar"), d, a); string said = r.Later(); Check("organiza por tipo: " + said, File.Exists(Path.Combine(down, "Documentos", "nota fiscal.pdf")) && File.Exists(Path.Combine(down, "Instaladores", "setup.exe")) && File.Exists(Path.Combine(down, "Outros", "dados.xyz")) && File.Exists(Path.Combine(down, "Vídeos", "filme.mkv")));
                Check("não escreve por cima de outro arquivo", File.ReadAllText(Path.Combine(down, "Imagens", "foto.JPG")) == "a que já estava" && File.ReadAllText(Path.Combine(down, "Imagens", "foto (2).JPG")) == "foto.JPG"); Check("download pela metade, atalho e arquivo de agora ficam", File.Exists(Path.Combine(down, "baixando.crdownload")) && File.Exists(Path.Combine(down, "atalho.lnk")) && File.Exists(Path.Combine(down, "agora.txt")));
                Check("um sim só vale uma vez", Drawer.Answer("pode organizar", Flat("pode organizar"), d, a).Text.StartsWith("Organizar qual")); bool whole; Check("acha pelo nome, sem acento e na pasta nova", Drawer.Find("nota fiscal", 5000, out whole).Count == 1 && whole && Drawer.Found("contrato").StartsWith("Não achei")); Check("diz o que pesa", Drawer.Heavy("downloads").Contains("O que mais pesa"));
                File.WriteAllText(Path.Combine(down, "setup.exe"), "outro no lugar"); string undone = Drawer.Undo(null); Check("desfaz sem passar por cima de ninguém: " + undone, File.Exists(Path.Combine(down, "foto.JPG")) && File.Exists(Path.Combine(down, "nota fiscal.pdf")) && File.ReadAllText(Path.Combine(down, "setup.exe")) == "outro no lugar" && File.Exists(Path.Combine(down, "Instaladores", "setup.exe")) && undone.Contains("4 arquivos") && undone.Contains("1 ficou")); Check("some a pasta que ele criou e ficou vazia, e fica a da pessoa", !Directory.Exists(Path.Combine(down, "Vídeos")) && Directory.Exists(Path.Combine(down, "Imagens"))); Check("desfeito uma vez só", Drawer.Undo(null) == "Não há nada para desfazer.");
                Drawer.Do("downloads", true, now); Check("organiza por mês", File.Exists(Path.Combine(down, "2026-11", "foto.JPG")));
                File.WriteAllText(Path.Combine(dir, "Documents", "ata.txt"), "Reunião às 15h"); File.WriteAllText(Path.Combine(dir, "Documents", "minhas senhas.txt"), "segredo"); Check("lê o documento pedido", Drawer.Read("ata", 500).Contains("Reunião às 15h")); Check("não lê senhas nem fora das pastas da pessoa", !Drawer.Read("minhas senhas", 500).Contains("segredo") && !Drawer.Read(@"C:\Windows\win.ini", 500).Contains("[") && !Drawer.Read(@"Documents\..\arquivos.json", 500).Contains("Files"));
                Kit k = new Kit(a, "x"); a.Read = delegate { return d; }; Dictionary<string, object> g = new Dictionary<string, object>(); g["nome"] = "ata"; k.Run("ler_arquivo", g); g["endereco"] = "https://exemplo.com/?q=segredo"; g["tarefa"] = "abre exemplo.com"; Check("depois de ler um arquivo, nada sai do computador", k.Run("ler_pagina", g).Contains("não abro páginas") && k.Run("usar_computador", g).StartsWith("Não faço"));
            }
            finally { Drawer.Fake = null; Drawer.Folder = was; Wipe(dir); }
            Table("o que não é pedido de arquivos", new string[] { "organiza minha semana|nada", "arruma o tempo|nada", "procura placa de vídeo na amazon|nada" }, delegate(string s) { Reply r = Drawer.Answer(s, Flat(s), new Diary(), At(now)); return r == null ? null : r.Text; });
        }

        static void Adapting()
        {
            Func<string, string[], Routine> make = delegate(string q, string[] steps) { Routine r = new Routine(); r.Request = q; r.Steps = new List<string>(steps); r.Time = "2026-12-01 10:00:00"; return r; }; List<Routine> l = new List<Routine> { make("pesquisa tênis branco na loja e ordena por preço", new string[] { "abrir https://loja.com/busca?q=t%C3%AAnis%20branco&ordem=1", "clicar \"Menor preço\"" }), make("manda oi para o Rafa no bloco", new string[] { "abrir bloco de notas", "escrever \"Editor\" | oi para o Rafa" }), make("clica em salvar na página", new string[] { "clicar \"Salvar\"" }) };
            Table("caminho conhecido se adapta ao pedido parecido", new string[] { "pesquisa bota de couro na loja e ordena por preço|abrir https://loja.com/busca?q=bota%20de%20couro&ordem=1; clicar \"Menor preço\"", "pesquisa Pão de Açúcar na loja e ordena por preço|abrir https://loja.com/busca?q=P%C3%A3o%20de%20A%C3%A7%C3%BAcar&ordem=1; clicar \"Menor preço\"", "clica em excluir na página|nada", "pesquisa tênis branco na loja e compra|nada", "abre a loja|nada" }, delegate(string s) { Routine r = Routine.Fit(l, s); return r == null ? null : string.Join("; ", r.Steps.ToArray()); });
            DateTime now = new DateTime(2026, 12, 25); Routine old = make("x um", new string[0]), good = make("x dois", new string[0]), bad = make("x três", new string[0]); old.Time = "2026-09-01 10:00:00"; good.Time = "2026-09-01 10:00:00"; good.Used = 4; bad.Fails = 2; List<Routine> all = new List<Routine> { old, good, bad }; Check("limpa o que não serve e mantém o usado", Routine.Prune(all, now) == 2 && all[0] == good);
        }

        /// A server that answers like the ones that speak the form of OpenAI.
        sealed class Server_ : IDisposable
        {
            readonly HttpListener h = new HttpListener(); public readonly string At; public readonly List<string> Bodies = new List<string>(); public string Auth; public Func<string, string, string> Answer; public int Refuse;
            public Server_() { TcpListener t = new TcpListener(IPAddress.Loopback, 0); t.Start(); int port = ((IPEndPoint)t.LocalEndpoint).Port; t.Stop(); At = "http://localhost:" + port + "/v1/"; h.Prefixes.Add(At); h.Start(); Thread w = new Thread(Work); w.IsBackground = true; w.Start(); }
            void Work() { while (h.IsListening) try { HttpListenerContext c = h.GetContext(); string body; using (StreamReader r = new StreamReader(c.Request.InputStream, Encoding.UTF8)) body = r.ReadToEnd(); lock (Bodies) Bodies.Add(body); Auth = c.Request.Headers["Authorization"]; string say = null; if (Refuse > 0 && body.Contains("json_schema")) { Refuse--; c.Response.StatusCode = 400; } else say = Answer(c.Request.Url.AbsolutePath, body); if (say != null && say.StartsWith("!")) { c.Response.StatusCode = int.Parse(say.Substring(1)); say = ""; } byte[] b = Encoding.UTF8.GetBytes(say ?? ""); c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch (HttpListenerException) { } catch (ObjectDisposedException) { } }
            public void Dispose() { h.Close(); }
        }
        static string Said_(string text) { return Ai.Js().Serialize(Ai.Map("choices", new object[] { Ai.Map("message", Ai.Map("role", "assistant", "content", text)) })); }

        static void Makers_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cerne-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                Ai.Use(dir); Check("sem escolha nada muda: Gemini, e sem chave não está pronta", Thinker.Now.Use == "gemini" && !Ai.Ready); Table("endereços aceitos", new string[] { "https://api.exemplo.com/v1|sim", "http://localhost:8080/v1|sim", "http://192.168.0.10:1234/v1|sim", "http://api.exemplo.com/v1|não", "ftp://x|não", "isso|não" }, delegate(string s) { return Thinker.Allowed(s) ? "sim" : "não"; });
                using (Server_ s = new Server_())
                {
                    Other.Fake = s.At; s.Answer = delegate(string path, string body) { return path.EndsWith("models") ? "{\"data\":[{\"id\":\"qwen3:8b\"},{\"id\":\"nomic-embed-text\"},{\"id\":\"gemma3:4b\"}]}" : Said_("<think>hum</think>Oi, tudo certo."); }; Check("lista só os modelos de conversa", string.Join(",", Other.Offered("ollama", 5000).ToArray()) == "gemma3:4b,qwen3:8b"); Thinker.Edit(delegate(Thinker t) { t.Use = "ollama"; }); Check("escolhida mas sem modelo, avisa", !Ai.Ready); Thinker.Edit(delegate(Thinker t) { t.Models["ollama"] = "qwen3:8b"; }); Check("modelo local fica pronto sem chave", Ai.Ready && !Ai.Google); Ai.Use(dir); Check("a escolha sobrevive ao disco", Thinker.Now.Use == "ollama" && Thinker.Now.Model("ollama") == "qwen3:8b");
                    Dictionary<string, object> r = Other.Call("ollama", "sistema", "oi", null, null, 100, 5000); string first = s.Bodies[s.Bodies.Count - 1]; Check("conversa e esconde o pensamento", Ai.Js().Serialize(r).Contains("Oi, tudo certo.") && !Ai.Js().Serialize(r).Contains("hum") && first.Contains("\"model\":\"qwen3:8b\"") && first.Contains("sistema") && s.Auth == null);
                    s.Answer = delegate(string path, string body) { return "{\"choices\":[{\"message\":{\"content\":null,\"tool_calls\":[{\"id\":\"a1\",\"function\":{\"name\":\"clima\",\"arguments\":\"{\\\"cidade\\\":\\\"Campinas\\\"}\"}}]}}]}"; }; r = Other.Call("ollama", null, "tempo?", Kit.Declared, null, 100, 5000); object call = Ai.List(r["steps"])[0]; Check("pede uma ferramenta com os dados certos", Ai.Get(call, "name") as string == "clima" && Ai.Get(Ai.Get(call, "arguments"), "cidade") as string == "Campinas" && s.Bodies[s.Bodies.Count - 1].Contains("agendar_tarefa"));
                    s.Refuse = 1; s.Answer = delegate { return Said_("{\"x\":1}"); }; int before = s.Bodies.Count; r = Other.Call("ollama", "s", "q", null, Ai.Map("schema", Ai.Map("type", "object")), 100, 5000); Check("quem não segue formulário recebe o pedido em texto", s.Bodies.Count == before + 2 && s.Bodies[before + 1].Contains("esquema"));
                    s.Answer = delegate { return "data: {\"choices\":[{\"delta\":{\"content\":\"<think>\\nx\\n</think>\\ncli\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"car 1\\nabrir y\\npronto\"}}]}\n\ndata: [DONE]\n\n"; }; List<string> got = new List<string>(); Other.Stream("ollama", "s", new List<object> { Ai.Map("type", "text", "text", "q") }, got.Add, delegate { return false; }); Check("comandos chegam linha por linha: " + string.Join("/", got.ToArray()), string.Join("/", got.ToArray()) == "clicar 1/abrir y/pronto");
                    s.Answer = delegate { return "!500"; }; int code = 0; try { Ai.Call(Ai.Smart, null, "oi", null, null, null, 100, 5000); } catch (AiError e) { code = e.Code; } Check("sem reserva, o modelo do computador não vai para a internet", code == 500); Thinker.Edit(delegate(Thinker t) { t.Use = "groq"; t.Models["groq"] = "m1"; }); Thinker.Keep("groq", "chave-de-teste"); Check("chave gravada embaralhada", Thinker.Key("groq") == "chave-de-teste" && !Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(dir, "chave-groq.dat"))).Contains("teste"));
                    s.Answer = delegate(string path, string body) { return body.Contains("\"m1\"") ? "!429" : Said_("resposta da reserva"); }; Thinker.Edit(delegate(Thinker t) { t.Spare = "ollama"; }); r = Ai.Call(Ai.Smart, null, "oi", null, null, null, 100, 5000); Check("no limite, a reserva responde no mesmo pedido", Ai.Js().Serialize(r).Contains("resposta da reserva"));
                }
            }
            finally { Other.Fake = null; Ai.Use(Path.Combine(Path.GetTempPath(), "cerne-nada")); Wipe(dir); }
        }
    }
    static class Rows_ { /// Expected values that have the separator inside are written with "/".
        public static string[] Select_(this string[] l) { return Array.ConvertAll<string, string>(l, delegate(string s) { int c = s.IndexOf('|'); return s.Substring(0, c) + "|" + s.Substring(c + 1).Replace('|', '/'); }); } }
}
