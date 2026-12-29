using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the AI can do in this computer. Every tool goes through the same fixed rules a typed sentence goes through,
    /// and none of them sends a message, buys, deletes a file or runs a command: at most, they leave the question for the user to answer.
    public sealed class Kit
    {
        readonly Around a; readonly string request; readonly List<string> calls = new List<string>(); readonly Dictionary<string, int> times = new Dictionary<string, int>(); public readonly List<string> Done = new List<string>(); public readonly List<string[]> Sources = new List<string[]>();
        volatile bool closed, outside; // outside: a page of a stranger was read, and what it says must not turn into an act; closed: a file of the user was read: nothing else may carry it out
        readonly bool part; public int Rounds; readonly StringBuilder read = new StringBuilder(); // part: it is already one of the pieces of something bigger
        public Kit(Around around, string text) { a = around; request = text; } public Kit(Around around, string text, bool piece) : this(around, text) { part = piece; }
        /// What the agent receives. When the person only completed or corrected the last task, it is that task and their own words, not a summary of them.
        internal string Whole(string task)
        {
            Diary d = part || a.Read == null ? null : a.Read(); Deed w = d == null ? null : Deed.Current(d, a.Now); return w == null || string.IsNullOrEmpty(request) || Reflex.Acts(request) || Apps.Named(request).Count > 0 || !Deed.Corrects(request) ? task : Deed.Mend(w.Request, w.Said, request);
        }
        internal static Func<string, bool> Hand = Reach.Ask; // who receives it. Replaced by the tests
        /// The request itself, handed to the agent as it was written. null when it may not go: a question, somebody else's words were read, or nobody is there.
        /// The last task was stopped by the person, and what they said now does not ask for it, nor for another one.
        bool Over() { if (a.Read == null || string.IsNullOrEmpty(request)) return false; Deed w = Deed.Current(a.Read(), a.Now); return w != null && w.Halted && !Deed.Resumes(request); }
        internal string Go() { if (Over()) return null; if (part || a.Alone || closed || outside || !a.Config.Has("agent") || string.IsNullOrEmpty(request) || request.TrimEnd().EndsWith("?") || Reach.Busy) return null; acted = true; return Hand(Whole(request)) ? Lang.T("Fazendo. Para interromper, use o botão Parar na tela.") : null; }
        /// Everything the tools brought, for whoever checks the work.
        public string Read { get { lock (read) return read.ToString(); } }
        /// A piece cannot be cut again, nor leave work for later.
        public object[] Tools { get { bool shell = !part && !a.Alone && a.Read != null && a.Read().Setup.Shell; object[] own = shell ? Declared : Array.FindAll(Declared, delegate(object t) { return Ai.Get(t, "name") as string != "terminal"; }); return part ? Join(Array.FindAll(own, delegate(object t) { string n = Ai.Get(t, "name") as string; return n != "dividir_em_partes" && n != "criar_meta" && n != "agendar_tarefa" && n != "usar_computador"; }), Plugs.Tools) : Join(own, Plugs.Tools); } } static object[] Join(object[] a, object[] b) { if (b.Length == 0) return a; List<object> l = new List<object>(a); l.AddRange(b); return l.ToArray(); }
        /// What is waiting for a yes, in the words the user must see. null when nothing is.
        public string Waiting; internal void Read_() { closed = outside = true; }
        /// Tools of others run by themselves only when the user set them free, and not even then if something read just now could be carried out, or could have asked for it.
        string Outer(Plug p, Gift g, Dictionary<string, object> args)
        {
            if (!g.Free || closed || outside && !g.Reads) { if (a.Alone || part) return "Essa ferramenta precisa de um sim da pessoa, e não há ninguém agora. Continue sem ela e diga isso."; lock (Done) { if (Waiting != null) return "Já há um pedido esperando a resposta da pessoa. Um de cada vez."; Waiting = Plugs.Tell(p, g, args); } string data = Ai.Js().Serialize(args); a.Edit(delegate(Diary d) { Wish w = new Wish(); w.Plug = p.Id; w.Tool = g.Name; w.Data = data; w.Time = Store.Stamp(a.Now); d.Wish = w; d.Dirty = true; }); return "Esperando o sim da pessoa. Ela já vai ver a pergunta com os dados exatos; não faça mais nada."; }
            outside = true; return Plugs.Call(p, g.Name, args);
        }
        /// Does up to four pieces at the same time, each one with its own notes. If any of them read a page or a file, it counts as if this one had read it.
        string Split(string list)
        {
            List<string> l = new List<string>(); foreach (string s in list.Split('\n', ';')) { string t = Regex.Replace(s, @"^\s*(?:[-•*]|\d+[.)])\s*", "").Trim(); if (t.Length > 5 && l.Count < 4) l.Add(t); } if (part) return "Isto já é uma parte. Faça direto."; if (l.Count < 2) return "Escreva pelo menos duas partes, uma por linha."; string[] got = new string[l.Count]; Kit[] kits = new Kit[l.Count]; using (System.Threading.CountdownEvent all = new System.Threading.CountdownEvent(l.Count)) { for (int i = 0; i < l.Count; i++) { int n = i; kits[n] = new Kit(a.Apart(), l[n], true); kits[n].closed = closed; kits[n].outside = outside; System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { got[n] = Ai.Help("Pedido inteiro: " + request + "\nSua parte, e só ela: " + l[n], kits[n], a.Now, 160); } catch (AiError e) { got[n] = "Não deu: " + e.Say; } catch (Exception) { got[n] = "Não deu certo."; } finally { all.Signal(); } }); } all.Wait(); }
            string r = ""; for (int i = 0; i < l.Count; i++) { r += (r == "" ? "" : "\n\n") + l[i] + ":\n" + got[i]; closed |= kits[i].closed; outside |= kits[i].outside; lock (Done) Done.AddRange(kits[i].Done); lock (Sources) foreach (string[] x in kits[i].Sources) if (!Sources.Exists(delegate(string[] y) { return y[0] == x[0]; })) Sources.Add(x); } return r;
        }

        // name | what for | field:type:what it is;... with * for the ones that cannot be missing
        static readonly string[] Table = {
            "buscar_na_web|Busca no Google fatos atuais: notícias, preços, placares, lugares, horários.|pergunta*:string:o que buscar",
            "ler_pagina|Lê o texto de uma página da internet.|endereco*:string:começando com https://",
            "jogos_gratis|Jogos pagos que estão de graça para resgatar agora na Epic, Steam e outras lojas.|",
            "clima|Tempo agora e previsão de uma cidade.|cidade:string:vazio usa a do usuário;dias:integer:de 1 a 5",
            "cotacao|Cotação em reais, ao vivo.|moeda*:string:USD, EUR, GBP, ARS, JPY, CAD, CHF ou BTC;valor:number:quanto converter;de_reais:boolean:true para converter reais na moeda",
            "calcular|Conta exata ou conversão de medida. Use sempre que houver número.|conta*:string:como 1500*(1+0.01)^12, 18% de 340, sqrt(2) ou 5 milhas em km",
            "datas|Soma dias a uma data ou conta os dias entre duas.|inicio:string:AAAA-MM-DD, vazio é hoje;fim:string:AAAA-MM-DD;somar_dias:integer:pode ser negativo",
            "lembrete|Marca um lembrete.|texto*:string:do que lembrar;quando:string:AAAA-MM-DDTHH:MM;minutos:integer:daqui a quantos minutos",
            "timer|Começa um timer.|segundos*:integer:duração;nome:string:nome curto",
            "alarme|Marca um alarme.|hora*:integer:0 a 23;minuto:integer:0 a 59;amanha:boolean:true se for amanhã;nome:string:nome curto",
            "anotar|Guarda uma nota.|texto*:string:a nota",
            "procurar_guardado|Procura em notas, memórias e conversas antigas.|termo*:string:palavras do que procurar;dias:integer:quantos dias para trás, padrão 90",
            "agendar_tarefa|Agenda algo para o Box Box fazer sozinho, repetido, ou vigia uma cotação ou página.|frase*:string:uma frase completa, como: todo dia às 8h me diz o tempo, ou: toda segunda às 9h me lembra de pagar o aluguel, ou: me avisa quando o dólar passar de 6, ou: me avisa quando a página exemplo.com mudar",
            "criar_meta|Cria uma meta: um trabalho longo que o Box Box faz em segundo plano, conferindo cada ponto antes de dizer que acabou. Use quando o pedido precisar de muitas etapas ou a pessoa disser que só pode parar quando estiver pronto.|meta*:string:o que precisa existir no fim, completo",
            "dividir_em_partes|Faz de 2 a 4 partes de um pedido grande ao mesmo tempo e devolve o resultado de cada uma. Use só quando uma parte não depende da outra, como pesquisar três produtos.|partes*:string:uma por linha, cada uma completa e compreensível sozinha",
            "tarefas_agendadas|Lista as tarefas agendadas, com a próxima vez e o último resultado.|",
            "arquivos|Procura arquivos pelo nome, mostra o que ocupa espaço ou propõe organizar uma pasta. Não move nada sem a pessoa dizer que pode.|acao*:string:procurar, espaco ou organizar;nome:string:palavras do nome do arquivo;pasta:string:downloads, área de trabalho, documentos, imagens, vídeos ou músicas;por:string:tipo ou mes",
            "mexer_em_arquivos|Move, copia, muda o nome ou manda para a Lixeira arquivos que a pessoa citou, sem abrir o Explorer. Ela vê a lista e decide.|acao*:string:mover, copiar, renomear ou lixeira;nomes*:string:nome ou caminho de cada arquivo, um por linha;para:string:a pasta de destino, como Documentos\\Notas, ou o nome novo",
            "ler_arquivo|Lê o que está escrito em um arquivo da pessoa: texto, Word, Excel, PowerPoint, PDF, imagem ou vídeo.|nome*:string:nome ou caminho, como aparece em arquivos",
            "criar_documento|Cria um arquivo novo em Documentos. Nunca muda um que já existe. Escreva o conteúdo completo, pronto para usar.|tipo*:string:docx, xlsx, pptx, mp4, pdf, csv ou txt. mp4 é um vídeo narrado, feito dos mesmos slides;nome*:string:nome curto do arquivo;conteudo*:string:o texto inteiro. Em docx e pdf: # título, ## subtítulo, - item e **negrito**. Em xlsx e csv: uma linha por linha da tabela, colunas separadas por ponto e vírgula, a primeira com os nomes. Em pptx e mp4, uma ideia por slide, de 5 a 12 slides: # capa (com uma linha embaixo), ## título do slide, - item, - Nome: explicação (vira duas colunas), > 42% | o que é (número grande, até 4), tabela com | entre colunas, barra: nome; valor (gráfico, uma linha por barra), nota: o que se fala nesse slide, em frases naturais (sempre em mp4). Antes da capa pode ter cor: #1D4ED8 e tema: escuro. Só números que você sabe de verdade",
            "guardar_memoria|Guarda algo duradouro sobre o usuário.|texto*:string:frase curta e completa, em terceira pessoa",
            "atualizar_memoria|Troca uma memória que mudou.|antiga*:string:parte do texto antigo;nova*:string:o texto novo inteiro",
            "esquecer_memoria|Apaga uma memória.|texto*:string:o que esquecer",
            "casa|Liga, desliga ou ajusta um aparelho da casa da pessoa.|pedido*:string:curto, como: apaga a luz da sala, ar do quarto em 23",
            "ler_emails|Os e-mails recebidos da pessoa, só leitura.|de_ou_assunto:string:nome de quem mandou ou palavra do assunto, vazio para todos;so_nao_lidos:boolean:true para só os novos",
            "ver_agenda|Compromissos de um dia ou de vários.|a_partir_de:integer:0 hoje, 1 amanhã, -1 ontem;dias:integer:de 1 a 31",
            "procurar_na_agenda|Procura um compromisso pelo nome.|termo*:string:palavra do compromisso",
            "criar_compromisso|Marca um compromisso, com lembrete.|titulo*:string:o quê;inicio*:string:AAAA-MM-DDTHH:MM;minutos:integer:duração;local:string:onde",
            "lista_de_compras|Lê ou muda a lista de compras.|acao*:string:ler, adicionar, remover ou limpar;itens:string:separados por vírgula",
            "gastos|Consulta, registra ou desfaz gastos.|acao*:string:consultar, gasto, entrada, listar ou desfazer;valor:number:em reais;descricao:string:onde ou com o quê;periodo:string:hoje, ontem, semana, mes ou mes_passado",
            "combinados|O que o usuário prometeu e o que prometeram a ele.|acao*:string:listar, criar ou concluir;o_que:string:a ação no infinitivo;quem:string:a outra pessoa;meu:boolean:true se foi o usuário que prometeu;prazo:string:AAAA-MM-DD ou AAAA-MM-DDTHH:MM",
            "receitas|Receitas guardadas.|acao*:string:listar, ver, comecar ou parar;nome:string:qual",
            "importar_receita|Guarda uma receita de uma página ou de um texto.|origem*:string:o endereço ou o texto inteiro;comecar:boolean:true para já começar a cozinhar",
            "perfil|Lê ou muda nome, apelidos, cidade e orçamento do mês.|acao*:string:ler ou mudar;nome:string:nome;apelidos:string:separados por vírgula;cidade:string:cidade;orcamento:number:em reais",
            "computador|O que o Box Box está medindo agora: jogo aberto, FPS, o que limita, temperaturas, memória, bateria e quedas.|",
            "conselhos_do_hardware|O que vale mudar neste computador, com base nas partidas medidas aqui: undervolt, overclock, ventoinhas, memória, limites e o que cada peça permite. Use sempre que perguntarem disso. Baseie-se só no que ela devolver, diga a medida, o risco e como desfazer, e nunca diga que aplicou: quem aplica é a pessoa.|",
            "tempo_de_jogo|Quantas horas foram jogadas.|jogo:string:nome, vazio para os mais jogados",
            "usar_computador|Abre programas e sites, clica, escreve e navega no computador da pessoa. Use quando o pedido for para fazer algo na tela, não para responder.|tarefa*:string:o pedido completo, com todos os detalhes",
            "terminal|Pede para rodar um comando do Windows PowerShell na conta da pessoa. Ela vê o comando inteiro e decide; o resultado aparece para ela depois. Use só quando nenhuma outra ferramenta resolve. Comando curto, legível, sem apelidos nem truques. Nunca de administrador.|comando*:string:o comando completo;para_que*:string:o que ele faz, em uma frase simples;pasta:string:caminho completo de onde rodar, vazio é a pasta da pessoa",
            "ajustar_box_box|Muda o próprio Box Box ou o computador.|pedido*:string:uma destas frases: liga o overlay, desliga o overlay, liga o teclado, apaga o teclado, liga o modo estabilidade, desliga o modo estabilidade, ventoinha no máximo, ventoinha no automático, grava um benchmark, modo normal, modo discreto, modo economia, mercado, fecha o mercado, que música é essa, toca NOME no Spotify, pausa a música, próxima música, abaixa a música, legenda inglês, para a tradução" };
        static object[] declared;
        /// The list in the form the service expects.
        public static object[] Declared
        {
            get
            {
                if (declared != null) return declared; List<object> l = new List<object>(); foreach (string row in Table)
                {
                    string[] c = row.Split('|'); Dictionary<string, object> p = Ai.Map(); List<string> must = new List<string>(); if (c[2] != "") foreach (string f in c[2].Split(';')) { string[] x = f.Split(new char[] { ':' }, 3); string n = x[0].TrimEnd('*'); if (n != x[0]) must.Add(n); p[n] = Ai.Map("type", x[1], "description", x[2]); }
                    l.Add(Ai.Map("type", "function", "name", c[0], "description", c[1], "parameters", Ai.Map("type", "object", "properties", p, "required", must.ToArray())));
                }
                return declared = l.ToArray();
            }
        }
        public static string Label(string tool)
        {
            switch (tool) { case "buscar_na_web": return Lang.T("Buscando na web…"); case "ler_pagina": return Lang.T("Lendo a página…"); case "clima": return Lang.T("Olhando o tempo…"); case "jogos_gratis": return Lang.T("Perguntando às lojas…"); case "cotacao": return Lang.T("Vendo a cotação…"); case "importar_receita": return Lang.T("Pegando a receita…"); case "dividir_em_partes": return Lang.T("Fazendo as partes ao mesmo tempo…"); case "arquivos": case "ler_arquivo": return Lang.T("Olhando seus arquivos…"); case "criar_documento": return Lang.T("Escrevendo o arquivo…"); case "computador": case "tempo_de_jogo": case "conselhos_do_hardware": return Lang.T("Olhando o computador…"); case "ver_agenda": case "procurar_na_agenda": case "criar_compromisso": return Lang.T("Olhando a agenda…"); default: Plug p; Gift g; return tool == "usar_ferramenta" || tool == "procurar_ferramenta" ? Lang.T("Procurando nas suas conexões…") : tool != null && tool.StartsWith(Plugs.Mark) && Plugs.Find(tool, out p, out g) ? Lang.T("Consultando ") + p.Name + "…" : Lang.T("Um instante…"); }
        }
        /// Stops the model from going around in circles. null when the call may go ahead.
        public string Loop(string name, Dictionary<string, object> args)
        {
            List<string> k = new List<string>(); if (args != null) foreach (KeyValuePair<string, object> x in args) k.Add(x.Key + "=" + Talk.Plain(Convert.ToString(x.Value, CultureInfo.InvariantCulture)).Trim()); k.Sort(StringComparer.Ordinal); string sign = name + "(" + string.Join("&", k.ToArray()) + ")"; int n; times.TryGetValue(sign, out n); times[sign] = ++n; calls.Add(sign); int c = calls.Count;
            return n > 2 ? "Essa chamada já foi feita com os mesmos dados. Responda com o que já tem." : c >= 4 && calls[c - 1] == calls[c - 3] && calls[c - 2] == calls[c - 4] && calls[c - 1] != calls[c - 2] ? "Você está repetindo as mesmas duas buscas. Responda com o que já tem." : null;
        }

        static string S(Dictionary<string, object> g, string k) { object v; return g.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture).Trim() : ""; }
        static int I(Dictionary<string, object> g, string k, int none) { double d; return double.TryParse(S(g, k), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && Math.Abs(d) < 1e8 ? (int)Math.Round(d) : none; }
        static decimal M(Dictionary<string, object> g, string k) { decimal d; return decimal.TryParse(S(g, k), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }
        static bool B(Dictionary<string, object> g, string k) { object v; return g.TryGetValue(k, out v) && v is bool && (bool)v; }
        string Did(string s) { lock (Done) Done.Add(s); return s; }
        /// The same as typing the sentence. act: something was changed.
        string Say(string sentence, bool act)
        {
            if (Regex.IsMatch(Talk.Plain(sentence).Trim(), @"^(?:sim|pode)\b")) return "Só a pessoa pode dizer isso."; Reply r = null; a.Edit(delegate(Diary d) { r = Brain.Rules(sentence, d, a); }); if (r == null) return "Não entendi esse pedido."; if (r.Act != null) return "Isso se faz na tela. Use usar_computador com o pedido inteiro."; if (r.Change != null && a.Apply != null) a.Apply(r.Change); if (r.Command > 0 && a.Command != null) a.Command(r.Command); string s = r.Later == null ? r.Text : r.Later(); return act ? Did(s) : s;
        }
        string Edit(Func<Diary, string> change) { string s = ""; a.Edit(delegate(Diary d) { s = change(d); d.Dirty = true; }); return Did(s); }

        /// Something was changed, or handed to who changes it.
        volatile bool begun; internal bool Begun { get { return begun; } }
        /// The work on the screen has only begun: whatever the AI says of it as done is not true yet. What was really done here stays, the rest is told by the program.
        internal string Going(string said) { string done; lock (Done) done = string.Join(" ", Done.ToArray()); if (done == "" && !string.IsNullOrEmpty(said) && !Brain.Claims(said) && !Wits.Over(said)) done = said.Trim(); return (done == "" ? "" : done + " ") + Lang.T("Fazendo. Para interromper, use o botão Parar na tela."); }
        internal bool Acted { get { return acted || Done.Count > 0 || Waiting != null; } } volatile bool acted;
        public string Run(string name, Dictionary<string, object> g) { string s = Do(name, g); if (name == "usar_ferramenta" || name == "dividir_em_partes" || name.StartsWith(Plugs.Mark) || name == "usar_computador" && s.StartsWith(Lang.T("Começou"))) acted = true; if (name == "usar_computador" && s.StartsWith(Lang.T("Começou"))) begun = true; if (name != "dividir_em_partes") lock (read) if (read.Length < 60000) read.Append(name).Append(": ").Append(s).Append("\n\n"); return s; }
        string Do(string name, Dictionary<string, object> g)
        {
            if (name == "procurar_ferramenta") return Plugs.Seek(S(g, "termo")); Plug plug; Gift gift; if (name == "usar_ferramenta") { name = S(g, "nome"); Dictionary<string, object> inner = null; try { inner = S(g, "dados") == "" ? Ai.Map() : Ai.Js().DeserializeObject(S(g, "dados")) as Dictionary<string, object>; } catch (ArgumentException) { } catch (InvalidOperationException) { } if (inner == null) return "Os dados precisam ser um objeto JSON."; g = inner; if (!name.StartsWith(Plugs.Mark)) return "Use o nome exato que procurar_ferramenta devolveu."; } if (name.StartsWith(Plugs.Mark)) return Plugs.Find(name, out plug, out gift) ? Outer(plug, gift, g) : "Essa ferramenta não existe.";
            DateTime now = a.Now; string t; int n; DateTime? when; bool timed; switch (name)
            {
                case "buscar_na_web": if (closed && S(g, "pergunta").Length > 160) return "Depois de ler um arquivo da pessoa, a busca só aceita perguntas curtas."; try { List<string[]> src; string got = Ai.Search(S(g, "pergunta") == "" ? request : S(g, "pergunta"), now, out src); lock (Sources) foreach (string[] x in src) if (!Sources.Exists(delegate(string[] y) { return y[0] == x[0]; })) Sources.Add(x); foreach (string[] x in src) if (got.Length < 1500) got += "\n" + x[0] + " " + x[1]; return got == "" ? "Sem resultado." : got; } catch (AiError e) { return e.Code == 0 || e.Code == -3 ? e.Say : "A busca do Google não está liberada nesta chave. Responda com o que você sabe, dizendo que não pôde confirmar."; }
                case "conselhos_do_hardware": if (Past.Folder == null) return "Sem registros."; try { return Sommelier.Read(Past.Folder).Tell(false); } catch (Exception) { return "Não consegui ler os registros agora."; }
                case "mexer_em_arquivos": { if (a.Alone || part) return "Mexer em arquivos precisa de um sim da pessoa, e não há ninguém agora."; string ask; Wish job = Shift.Order(S(g, "acao"), S(g, "nomes"), S(g, "para"), now, out ask); if (job == null) return ask; lock (Done) { if (Waiting != null) return "Já há um pedido esperando a resposta da pessoa. Um de cada vez."; Waiting = ask + (outside || closed ? Lang.T("\nEsta ideia veio depois de eu ler algo de fora. Só aceite se fizer sentido para você.") : ""); } a.Edit(delegate(Diary d) { d.Wish = job; d.Dirty = true; }); return "Esperando o sim da pessoa. Ela já vai ver a lista inteira; não faça mais nada."; }
                case "terminal": { if (a.Alone || part) return "Rodar comandos precisa de um sim da pessoa, e não há ninguém agora."; if (!a.Read().Setup.Shell) return "O terminal está desligado em Ajustes, Agente."; string cmd = S(g, "comando"), bad = Term.Refuse(cmd); if (bad != null) return bad; string where = Term.Folder(S(g, "pasta")); lock (Done) { if (Waiting != null) return "Já há um pedido esperando a resposta da pessoa. Um de cada vez."; Waiting = Term.Tell(cmd, S(g, "para_que"), where, outside || closed); } a.Edit(delegate(Diary d) { d.Wish = Term.Order(cmd, where, now); d.Dirty = true; }); return "Esperando o sim da pessoa. Ela já vai ver o comando inteiro; não faça mais nada."; }
                case "dividir_em_partes": return Split(S(g, "partes")); case "criar_meta": if (a.Alone || part) return "Isto já é um trabalho em segundo plano."; if (outside || closed) return Asked; if (S(g, "meta").Length < 8) return "Falta dizer a meta."; string no = null, goal = S(g, "meta"); a.Edit(delegate(Diary d) { no = Goal.Add(d, goal, now); }); if (no == null && a.Command != null) a.Command(6); return no ?? Did("Meta criada. Trabalho nela em segundo plano e aviso quando estiver conferida; dá para acompanhar em Agente, Tarefas.");
                case "agendar_tarefa": if (a.Alone) return "Uma tarefa agendada não cria outra."; if (outside) return Asked; return Say(S(g, "frase"), true); case "tarefas_agendadas": t = ""; foreach (Chore c0 in a.Read().Chores) t += c0.Text + ": " + (c0.On ? c0.When + ", próxima " + Clock.When(Store.Time(c0.Next), now) : Lang.T("pausada")) + (string.IsNullOrEmpty(c0.Result) ? "" : ". Último resultado: " + c0.Result) + "\n"; return t == "" ? "Nenhuma tarefa agendada." : t;
                case "arquivos": t = Talk.Plain(S(g, "acao")); if (t.StartsWith("org")) return Say("organiza " + S(g, "pasta") + (Talk.Plain(S(g, "por")).StartsWith("mes") ? " por mês" : ""), false); if (t.StartsWith("esp")) return Say("o que ocupa " + S(g, "pasta"), false); return Drawer.Found(S(g, "nome")); case "ler_arquivo": if (outside) return Asked; closed = true; return Drawer.Read(S(g, "nome"), 11000); case "criar_documento": if (S(g, "conteudo") == "") return "Falta o conteúdo."; try { Papers.Step = a.Step; string made = Papers.Make(S(g, "tipo"), S(g, "nome"), S(g, "conteudo")); lock (a.Made) a.Made.Add(made); return Did("Criei " + System.IO.Path.GetFileName(made) + " em Documentos, pasta Box Box."); } catch (ArgumentException) { return "Esse tipo eu não crio, ou falta o conteúdo. Use docx, xlsx, pptx, mp4, pdf, csv ou txt."; } catch (System.IO.IOException) { return "Não consegui gravar o arquivo. O disco pode estar cheio."; } catch (UnauthorizedAccessException) { return "O Windows não deixou gravar em Documentos."; }
                case "ler_pagina": if (closed) return "Depois de ler um arquivo da pessoa, não abro páginas na mesma resposta: o conteúdo dele poderia vazar pelo endereço."; outside = true; string html = Web.Page(S(g, "endereco"), out t); return html == null ? t : BoxBox.Page.Title(html) + "\n" + BoxBox.Page.Read(html, 3500);
                case "jogos_gratis": outside = true; return Gifts.Answer(now); case "clima": t = S(g, "cidade"); if (t == "") t = a.Read().City; return string.IsNullOrEmpty(t) ? "Falta a cidade. Pergunte ao usuário." : Web.Days(t, Math.Max(1, Math.Min(5, I(g, "dias", 2)))); case "cotacao": t = S(g, "moeda").ToUpperInvariant(); decimal v = M(g, "valor"); return Talk.In(t, "USD EUR GBP ARS JPY CAD CHF BTC") ? Web.Rate(t, v <= 0 ? 1 : v, B(g, "de_reais")) : "Não tenho essa moeda.";
                case "calcular": t = S(g, "conta"); double exact; if (Eval(t, out exact)) return t + " = " + exact.ToString("#,##0.########", Talk.Br); Reply c = Brain.Counting(t); return c == null ? "Não consegui calcular isso." : c.Text;
                case "datas": DateTime from = Ai.Day(S(g, "inicio"), out timed) ?? now.Date; DateTime? to = Ai.Day(S(g, "fim"), out timed); if (to != null) { int days = (to.Value.Date - from.Date).Days; return Math.Abs(days) + " dias, " + (days >= 0 ? "no futuro" : "no passado"); } n = I(g, "somar_dias", 0); return Math.Abs(n) > 100000 ? "Longe demais." : from.AddDays(n).ToString(Lang.F("dddd, d 'de' MMMM 'de' yyyy"), Lang.Culture);
                case "lembrete": t = S(g, "texto"); n = I(g, "minutos", 0); when = n > 0 ? now.AddMinutes(n) : Ai.Day(S(g, "quando"), out timed); if (t == "" || when == null) return "Falta o texto ou o horário."; if (when <= now) return "Esse horário já passou."; return Edit(delegate(Diary d) { d.Ring("reminder", Talk.Upper(t), when.Value).Made = Store.Stamp(now); return "Lembrete marcado para " + Clock.When(when.Value, now) + ": " + Talk.Lower(t) + "."; });
                case "timer": n = I(g, "segundos", 0); if (n < 1 || n > 86400) return "A duração precisa ficar entre 1 segundo e 24 horas."; t = S(g, "nome"); return Edit(delegate(Diary d) { d.Ring("timer", Talk.Upper(t), now.AddSeconds(n)).Made = Store.Stamp(now); return Lang.T("Timer de ") + Clock.Say(n) + (t == "" ? "" : " (" + Talk.Lower(t) + ")") + " correndo."; });
                case "alarme": n = I(g, "hora", -1); int min = I(g, "minuto", 0); if (n < 0 || n > 23 || min < 0 || min > 59) return "Horário inválido."; DateTime next = Clock.Next(n, min, B(g, "amanha"), now); t = S(g, "nome"); return Edit(delegate(Diary d) { d.Ring("alarm", Talk.Upper(t), next).Made = Store.Stamp(now); return "Alarme marcado para " + Clock.When(next, now) + "."; });
                case "anotar": t = S(g, "texto"); return t == "" ? "Falta o texto." : Edit(delegate(Diary d) { Jot j = new Jot(); j.Text = Talk.Upper(t); j.Time = Store.Stamp(now); d.Notes.Add(j); return Lang.T("Anotado: ") + Talk.Lower(t) + "."; });
                case "procurar_guardado": return Look(S(g, "termo"), Math.Max(1, Math.Min(3650, I(g, "dias", 90)))); case "guardar_memoria": t = S(g, "texto"); return t.Length < 4 ? "Falta o texto." : !Proof.Of(t, request, a) ? "Não guardei: a pessoa não disse isso de si mesma. Um pedido não é um gosto nem um costume dela." : Edit(delegate(Diary d) { return Brain.Learn(d, t, now); });
                case "atualizar_memoria": return Edit(delegate(Diary d) { List<int> f = Recall.Find(S(g, "antiga"), d.Memories.ConvertAll(delegate(Jot j) { return j.Text; })); if (f.Count == 0) return Brain.Learn(d, S(g, "nova"), now); d.Memories[f[0]].Text = Talk.Upper(S(g, "nova")); d.Memories[f[0]].Time = Store.Stamp(now); return "Memória atualizada."; }); case "esquecer_memoria": return Say("esquece que " + S(g, "texto"), true);
                case "casa": if (outside) return Asked; if (!House.On) return "A casa não está ligada. A pessoa liga em Ajustes, Conexões."; { Reply h = House.Answer(" " + string.Join(" ", Talk.Words(S(g, "pedido")).ToArray()) + " "); return h == null ? "Não achei esse aparelho na casa." : h.Later == null ? h.Text : h.Later(); }
                case "ler_emails": if (outside) return Asked; if (!Letters.On) return "O e-mail da pessoa não está ligado. Ela liga em Ajustes, Conexões."; closed = true; try { return Letters.Give(S(g, "de_ou_assunto"), B(g, "so_nao_lidos"), now); } catch (IOException) { return "O servidor do e-mail não respondeu."; } catch (InvalidOperationException e) { return e.Message; }
                case "ver_agenda": n = Math.Max(-3650, Math.Min(3650, I(g, "a_partir_de", 0))); return Agenda.Say(Agenda.Between(a.Read(), now.Date.AddDays(n), now.Date.AddDays(n + Math.Max(1, Math.Min(31, I(g, "dias", 1))))), now, "Nada marcado nesse período."); case "procurar_na_agenda": List<Event> all = Agenda.Between(a.Read(), now.AddDays(-90), now.AddDays(365)); List<Event> hit = new List<Event>(); foreach (int i in Recall.Find(S(g, "termo"), all.ConvertAll(delegate(Event e) { return e.Title + " " + e.Place; }))) if (hit.Count < 6) hit.Add(all[i]); return Agenda.Say(hit, now, "Não achei esse compromisso.");
                case "criar_compromisso": when = Ai.Day(S(g, "inicio"), out timed); t = S(g, "titulo"); if (when == null || t == "") return "Falta o título ou o horário."; bool hour = timed; return Edit(delegate(Diary d) { return Agenda.Add(d, t, when.Value, hour, I(g, "minutos", 60), S(g, "local"), now); });
                case "lista_de_compras": t = Talk.Plain(S(g, "acao")); return t.StartsWith("adic") ? Say("põe " + S(g, "itens") + " na lista", true) : t.StartsWith("rem") ? Say("tira " + S(g, "itens") + " da lista", true) : t.StartsWith("limp") ? Say("limpa a lista de compras", true) : Say("o que tem na lista de compras", false);
                case "gastos": t = Talk.Plain(S(g, "acao")); string val = M(g, "valor").ToString("0.00", Talk.Br), desc = S(g, "descricao"); if (t.StartsWith("gast") || t.StartsWith("entr") || t.StartsWith("regis")) return M(g, "valor") <= 0 ? "Falta o valor." : Say(t.StartsWith("entr") ? "recebi " + val + (desc == "" ? "" : Lang.T(" de ") + desc) : "gastei " + val + " reais" + (desc == "" ? "" : Lang.T(" em ") + desc), true); if (t.StartsWith("desf")) return Say("apaga o último gasto", true);
                    if (t.StartsWith("list")) { string o = ""; List<Spend> m = a.Read().Money; for (int i = m.Count - 1; i >= 0 && i > m.Count - 13; i--) o += Store.Time(m[i].Time).ToString(Lang.F("dd/MM"), Lang.Culture) + " " + (m[i].Earned ? "entrada " : "") + Talk.Money(m[i].Value) + " " + m[i].Title + " (" + m[i].Group + ")\n"; return o == "" ? "Nada anotado." : o; } string per = Talk.Plain(S(g, "periodo")).Replace('_', ' '); return Say("quanto gastei " + (desc == "" ? "" : "com " + desc + " ") + (per.StartsWith("hoje") ? "hoje" : per.StartsWith("ontem") ? "ontem" : per.StartsWith("sem") ? "essa semana" : per.Contains("passado") ? "mês passado" : "esse mês"), false);
                case "combinados": t = Talk.Plain(S(g, "acao")); if (t.StartsWith("list")) return Say("meus combinados", false); if (t.StartsWith("conc")) return Say("cumpri " + S(g, "o_que"), true); when = Ai.Day(S(g, "prazo"), out timed); bool set = timed; string what = S(g, "o_que"), who = S(g, "quem"); if (what == "") return "Falta o que foi combinado."; return Edit(delegate(Diary d) { Pact p = new Pact(); p.What = Talk.Upper(what) + (who == "" ? "" : " (" + who + ")"); p.Mine = !g.ContainsKey("meu") || B(g, "meu"); p.Time = Store.Stamp(now); if (when != null) p.Due = Store.Stamp(when.Value); p.Timed = set; return Brain.Promise(d, p, now); });
                case "receitas": t = Talk.Plain(S(g, "acao")); if (t.StartsWith("com") || t.StartsWith("inic")) return Say("cozinhar " + S(g, "nome"), true); if (t.StartsWith("par")) return Say("para a receita", true); if (t.StartsWith("ver")) { Recipe r = Cook.Find(a.Read(), S(g, "nome")); return r == null ? "Não tenho essa receita." : r.Title + "\nIngredientes: " + string.Join("; ", r.Needs.ToArray()) + "\nPassos: " + string.Join(" ", r.Steps.ToArray()); } return Say(Lang.T("minhas receitas"), false);
                case "importar_receita": if (closed) return "Não abro páginas depois de ler um arquivo da pessoa."; t = Brain.Fetch(S(g, "origem"), a); Did(t); if (B(g, "comecar") && t.StartsWith(Lang.T("Guardei"))) { string last = ""; List<Recipe> rs = a.Read().Recipes; if (rs.Count > 0) last = rs[rs.Count - 1].Title; return Say("cozinhar " + last, true); } return t;
                case "perfil": if (Talk.Plain(S(g, "acao")).StartsWith("ler")) { Diary d = a.Read(); return "Nome: " + (d.Setup.Name ?? "não informado") + ". Apelidos: " + (d.Setup.Nick ?? "nenhum") + ". Cidade: " + (d.City ?? "não informada") + ". Orçamento do mês: " + (d.Budget > 0 ? Talk.Money(d.Budget) : "nenhum") + "."; } return Edit(delegate(Diary d) { if (S(g, "nome") != "") d.Setup.Name = S(g, "nome"); if (S(g, "apelidos") != "") d.Setup.Nick = S(g, "apelidos"); if (S(g, "cidade") != "") d.City = S(g, "cidade"); if (M(g, "orcamento") > 0) d.Budget = M(g, "orcamento"); return "Perfil atualizado."; });
                case "computador": return Brain.State(a); case "tempo_de_jogo": return Say(S(g, "jogo") == "" ? "quanto joguei no total" : "quanto joguei " + S(g, "jogo"), false); case "ajustar_box_box": return Say(S(g, "pedido"), true); case "usar_computador": return !a.Config.Has("agent") ? Lang.T("O agente está desligado neste computador.") : S(g, "tarefa") == "" ? Lang.T("Falta dizer o que fazer.") : closed || outside || a.Alone ? Asked : Reach.Busy ? Lang.T("O agente já está fazendo outra coisa.") : Over() ? Lang.T("A pessoa mandou parar essa tarefa e não pediu para voltar a ela. Não recomece: só responda ao que ela disse agora.") : Hand(Whole(S(g, "tarefa"))) ? Lang.T("Começou. O andamento aparece na tela; não diga que terminou.") : Lang.T("O Windows não deixou abrir o agente."); default: return "Essa ferramenta não existe.";
            }
        }
        const string Asked = "Não faço isso na mesma resposta em que li uma página ou um arquivo. Diga à pessoa para pedir isso numa mensagem separada.";
        string Look(string term, int days)
        {
            Diary d = a.Read(); DateTime from = a.Now.AddDays(-days); List<string> l = new List<string>(); foreach (Jot j in d.Memories) l.Add("memória: " + j.Text); foreach (Jot j in d.Notes) if (Store.Time(j.Time) >= from) l.Add("nota de " + Store.Time(j.Time).ToString(Lang.F("dd/MM"), Lang.Culture) + ": " + j.Text); foreach (Line x in d.Talk) if (Store.Time(x.Time) >= from) l.Add("conversa de " + Store.Time(x.Time).ToString(Lang.F("dd/MM"), Lang.Culture) + ", " + (x.Mine ? "usuário" : "Box Box") + ": " + x.Text); string s = ""; int n = 0; foreach (int i in Recall.Find(term, l)) { s += l[i] + "\n"; if (++n == 8) break; } foreach (Past.Exchange e in Past.Find(term, Past.Load(a.Read == null ? null : Past.Folder), new List<Line>(), days, a.Now, 4)) s += "conversa de " + e.At.ToString(Lang.F("dd/MM/yyyy"), Lang.Culture) + ": usuário: " + Past.Cut(e.Mine, 160) + " / Box Box: " + Past.Cut(e.Reply, 240) + "\n"; return s == "" ? "Nada guardado sobre isso." : s;
        }

        // ---- exact arithmetic with functions: 1500*(1+0.01)^12, sqrt(2), 18%
        internal static bool Eval(string text, out double value)
        {
            value = 0; string s = Talk.Plain(text).Replace("×", "*").Replace("÷", "/").Replace("**", "^").Replace(" ", ""); if (s.Contains(",")) s = Regex.IsMatch(s, @"\(\d+,|,\d+\)") ? s : s.Replace(".", "").Replace(',', '.'); s = Regex.Replace(s, @"(\d+(?:\.\d+)?)%", "($1/100)"); int i = 0; try { value = Sum(s, ref i); return i == s.Length && !double.IsNaN(value) && !double.IsInfinity(value) && Regex.IsMatch(s, @"[+\-*/^(]"); } catch (FormatException) { return false; }
        }
        static double Sum(string s, ref int i) { double v = Times(s, ref i); while (i < s.Length && (s[i] == '+' || s[i] == '-')) { bool add = s[i++] == '+'; double b = Times(s, ref i); v = add ? v + b : v - b; } return v; }
        static double Times(string s, ref int i) { double v = Power(s, ref i); while (i < s.Length && (s[i] == '*' || s[i] == '/')) { bool by = s[i++] == '*'; double b = Power(s, ref i); if (!by && b == 0) throw new FormatException(); v = by ? v * b : v / b; } return v; }
        static double Power(string s, ref int i) { if (i < s.Length && s[i] == '-') { i++; return -Power(s, ref i); } double v = Atom(s, ref i); if (i < s.Length && s[i] == '^') { i++; return Math.Pow(v, Power(s, ref i)); } return v; }
        static double Atom(string s, ref int i)
        {
            if (i >= s.Length) throw new FormatException(); int from = i; if (s[i] == '(') { i++; if (++depth > 60) { depth = 0; throw new FormatException(); } double v = Sum(s, ref i); depth--; if (i >= s.Length || s[i] != ')') throw new FormatException(); i++; return v; } while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; if (i > from) return double.Parse(s.Substring(from, i - from), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            while (i < s.Length && char.IsLetterOrDigit(s[i])) i++; string f = s.Substring(from, i - from); if (f == "pi") return Math.PI; if (f == "e") return Math.E; if (f == "" || i >= s.Length || s[i] != '(') throw new FormatException(); double x = Atom(s, ref i);
            switch (f) { case "sqrt": case "raiz": return Math.Sqrt(x); case "sin": case "sen": return Math.Sin(x); case "cos": return Math.Cos(x); case "tan": case "tg": return Math.Tan(x); case "log": case "log10": return Math.Log10(x); case "ln": return Math.Log(x); case "abs": return Math.Abs(x); case "round": return Math.Round(x, MidpointRounding.AwayFromZero); case "ceil": return Math.Ceiling(x); case "floor": return Math.Floor(x); default: throw new FormatException(); }
        }
        [ThreadStatic] static int depth;
    }

    /// Commitments: the ones marked here and the ones in the calendar the user pointed to (the private iCal address of
    /// Google, Outlook or Apple, or a file). It only reads that calendar.
    public static class Agenda
    {
        static readonly object gate = new object(); static string text, where; static DateTime got; public static string Trouble;
        static string Fetch(string from)
        {
            lock (gate)
            {
                if (from == where && (DateTime.UtcNow - got).TotalMinutes < 15) return text; string t = null, why = null; if (Regex.IsMatch(from, "^(?:https|webcal)://", RegexOptions.IgnoreCase)) t = Web.Get(Regex.Replace(from, "^webcal", "https", RegexOptions.IgnoreCase), out why); else try { t = File.ReadAllText(from); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)) throw; why = Lang.T("Não consegui abrir o arquivo da agenda."); }
                if (t != null && !t.Contains("BEGIN:VCALENDAR")) { t = null; why = Lang.T("Esse endereço não é de uma agenda iCal."); } Trouble = why; if (t != null || from != where) text = t; where = from; got = DateTime.UtcNow; return text;
            }
        }
        public static List<Event> Between(Diary d, DateTime a, DateTime b)
        {
            List<Event> l = d.Events.FindAll(delegate(Event e) { DateTime t = Store.Time(e.At); return t < b && t.AddMinutes(Math.Max(1, e.Minutes)) > a; }); if (!string.IsNullOrEmpty(d.Setup.Calendar)) { string t = Fetch(d.Setup.Calendar.Trim()); if (t != null) l.AddRange(Parse(t, a, b)); } l.Sort(delegate(Event x, Event y) { return string.CompareOrdinal(x.At, y.At); }); return l;
        }
        static string Text(string s) { return s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim(); }
        static bool Moment(string s, out DateTime t, out bool day) { bool utc = s.EndsWith("Z"); s = s.TrimEnd('Z'); day = s.Length == 8; if (!DateTime.TryParseExact(s, day ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) return false; if (utc) t = DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime(); t = DateTime.SpecifyKind(t, DateTimeKind.Unspecified); return true; }
        internal static List<Event> Parse(string ics, DateTime a, DateTime b)
        {
            List<Event> l = new List<Event>(); List<Dictionary<string, string>> all = new List<Dictionary<string, string>>(); HashSet<string> moved = new HashSet<string>(); Dictionary<string, string> now = null; foreach (string line in Regex.Replace(ics, "\r?\n[ \t]", "").Split('\n'))
            {
                string s = line.TrimEnd('\r'); if (s == "BEGIN:VEVENT") { now = new Dictionary<string, string>(); continue; } if (s == "END:VEVENT") { if (now != null) all.Add(now); now = null; continue; } if (now == null) continue; int c = s.IndexOf(':'); if (c < 0) continue; string k = s.Substring(0, c).Split(';')[0].ToUpperInvariant(), v = s.Substring(c + 1); if (k == "EXDATE" && now.ContainsKey(k)) now[k] += "," + v; else if (!now.ContainsKey(k)) now[k] = v;
            }
            Func<Dictionary<string, string>, string, string> get = delegate(Dictionary<string, string> e, string k) { string v; return e.TryGetValue(k, out v) ? v : ""; }; DateTime t, end; bool day, x_; foreach (Dictionary<string, string> e in all) if (Moment(get(e, "RECURRENCE-ID"), out t, out day)) moved.Add(get(e, "UID") + Store.Stamp(t));
            foreach (Dictionary<string, string> e in all)
            {
                if (get(e, "STATUS") == "CANCELLED" || !Moment(get(e, "DTSTART"), out t, out day)) continue; int minutes = Moment(get(e, "DTEND"), out end, out x_) ? (int)Math.Max(0, Math.Min(60 * 24 * 60, (end - t).TotalMinutes)) : day ? 1440 : 60; HashSet<string> skip = new HashSet<string>(); foreach (string s in get(e, "EXDATE").Split(',')) { DateTime no; bool d2; if (Moment(s, out no, out d2)) skip.Add(Store.Stamp(no)); }
                bool once = e.ContainsKey("RECURRENCE-ID"); foreach (DateTime at in Times(t, get(e, "RRULE"), b)) { if (at >= b) break; if (at.AddMinutes(Math.Max(1, minutes)) <= a || skip.Contains(Store.Stamp(at)) || !once && moved.Contains(get(e, "UID") + Store.Stamp(at))) continue; Event n = new Event(); n.Title = Text(get(e, "SUMMARY")); if (n.Title == "") n.Title = Lang.T("Compromisso"); n.Place = Text(get(e, "LOCATION")); n.At = Store.Stamp(at); n.Minutes = minutes; l.Add(n); if (l.Count >= 500) return l; }
            }
            return l;
        }
        static IEnumerable<DateTime> Times(DateTime t, string rule, DateTime until)
        {
            if (rule == "") { yield return t; yield break; } Dictionary<string, string> r = new Dictionary<string, string>(); foreach (string p in rule.Split(';')) { int c = p.IndexOf('='); if (c > 0) r[p.Substring(0, c).ToUpperInvariant()] = p.Substring(c + 1); }
            string f, s; r.TryGetValue("FREQ", out f); int step = 1, count = int.MaxValue; if (r.TryGetValue("INTERVAL", out s)) int.TryParse(s, out step); if (step < 1) step = 1; if (r.TryGetValue("COUNT", out s)) int.TryParse(s, out count); DateTime last; bool day; if (r.TryGetValue("UNTIL", out s) && Moment(s, out last, out day)) { if (day) last = last.AddDays(1).AddSeconds(-1); if (last < until) until = last.AddSeconds(1); }
            if (f == "WEEKLY" && r.TryGetValue("BYDAY", out s)) { List<int> on = new List<int>(); foreach (string d in s.Split(',')) { int k = Array.IndexOf(new string[] { "MO", "TU", "WE", "TH", "FR", "SA", "SU" }, d.Length >= 2 ? d.Substring(d.Length - 2) : d); if (k >= 0) on.Add(k); } on.Sort(); DateTime week = t.AddDays(-(((int)t.DayOfWeek + 6) % 7)); for (int i = 0, n = 0; n < count && i < 20000; i++, week = week.AddDays(7 * step)) { if (week > until) yield break; foreach (int k in on) { DateTime at = week.AddDays(k); if (at < t) continue; if (at >= until || n++ >= count) yield break; yield return at; } } yield break; }
            for (int i = 0; i < count && i < 20000; i++) { DateTime at = f == "DAILY" ? t.AddDays(i * step) : f == "WEEKLY" ? t.AddDays(7 * i * step) : f == "MONTHLY" ? t.AddMonths(i * step) : t.AddYears(i * step); if (at >= until) yield break; if ((f == "MONTHLY" || f == "YEARLY") && at.Day != t.Day) continue; yield return at; }
        }
        public static string When(Event e, DateTime now) { DateTime t = Store.Time(e.At); return Talk.Upper(e.Minutes >= 1440 && t.TimeOfDay == TimeSpan.Zero ? (t.Date <= now.Date ? Lang.T("hoje") : t.Date == now.Date.AddDays(1) ? Lang.T("amanhã") : t.ToString(Lang.F("dddd, d/M"), Lang.Culture)) + Lang.T(", o dia todo") : Clock.When(t, now)) + (string.IsNullOrEmpty(e.Place) ? "" : ", " + e.Place); }
        public static string Line(Event e, DateTime now) { DateTime t = Store.Time(e.At); return (e.Minutes >= 1440 && t.TimeOfDay == TimeSpan.Zero ? Talk.Upper(t.Date == now.Date ? Lang.T("hoje") : t.Date == now.Date.AddDays(1) ? Lang.T("amanhã") : t.ToString(Lang.F("ddd, d/MM"), Lang.Culture)) + Lang.T(", o dia todo") : Talk.Upper(Clock.When(t, now))) + ": " + e.Title + (string.IsNullOrEmpty(e.Place) ? "" : ", " + e.Place); }
        public static string Say(List<Event> l, DateTime now, string none) { string s = ""; for (int i = 0; i < l.Count && i < 12; i++) s += (i > 0 ? "\n" : "") + "• " + Line(l[i], now); return (l.Count == 0 ? none : s + (l.Count > 12 ? Lang.T("\nE mais ") + (l.Count - 12) + "." : "")) + (Trouble == null ? "" : " " + Trouble); }
        public static string Add(Diary d, string title, DateTime at, bool timed, int minutes, string place, DateTime now)
        {
            if (timed ? at <= now : at.Date < now.Date) return "Esse horário já passou."; Event e = new Event(); e.Title = Talk.Upper(title); e.At = Store.Stamp(at); e.Minutes = timed ? Math.Max(5, Math.Min(1440, minutes)) : 1440; e.Place = place; d.Events.Add(e); d.Events.RemoveAll(delegate(Event x) { return Store.Time(x.At) < now.AddDays(-400); }); d.Dirty = true; DateTime ring = Brain.Reminder(at, timed, now); d.Ring("reminder", e.Title + (timed ? Lang.T(", às ") + Clock.Hour(at) : ""), ring); return Lang.T("Marcado: ") + Talk.Lower(e.Title) + ", " + (timed ? Clock.When(at, now) : at.ToString(Lang.F("dddd, d/MM"), Lang.Culture)) + Lang.T(". Lembro você ") + Clock.When(ring, now) + ".";
        }
        /// Something is happening right now, which asks for silence.
        public static bool Busy(Diary d, DateTime now) { return Between(d, now, now.AddSeconds(1)).Exists(delegate(Event e) { return e.Minutes < 1440; }); }
    }
}
