using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Which conversation each sentence belongs to, with invented people and no AI at all.
    static partial class Tests
    {
        // minutes since the last one, q when a fixed rule answered it, the sentence, the conversation it belongs to and the answer
        static readonly string[] weeks_ = {
            "+0||Me ajuda a planejar uma viagem para Gramado em julho|viagem|Quantos dias você quer ficar?",
            "+1||Uns cinco, com duas crianças|viagem|Cinco dias dão para Gramado e Canela com calma.",
            "+2||E quanto fica o hotel?|viagem|Entre R$ 300 e R$ 600 a diária, com café da manhã.",
            "+3|q|Que horas são|dia|10:06.",
            "+1||E tem algum que aceita cachorro?|viagem|Dois aceitam animais de até dez quilos.",
            "+4||Escreve um currículo em inglês para vaga de designer|curriculo|Pronto. Falta a sua formação.",
            "+2||Coloca a formação antes da experiência|curriculo|Troquei a ordem.",
            "+1||Mais curto|curriculo|Ficou em uma página.",
            "+2||Como está a tradução do meu currículo?|curriculo|Terminada, só falta revisar.",
            "+180|q|Me lembra de regar as plantas às oito|dia|Lembrete marcado.",
            "+1||Qual a diferença entre teclado mecânico e de membrana?|teclado|O mecânico tem um interruptor em cada tecla.",
            "+1||E qual é mais silencioso?|teclado|O de membrana, quase sempre.",
            "+2||Compara os preços dos teclados mecânicos|teclado|O mais barato sai por R$ 189.",
            "+2||E esse tem luz?|teclado|Tem, branca.",
            "+1||Beleza|teclado|Certo.",
            "+300||Qual hotel em Gramado aceita crianças pequenas?|viagem|Três têm quarto de família.",
            "+1||E o mais perto do centro?|viagem|Fica a 600 metros.",
            "+2||E o preço dos teclados mecânicos com luz?|teclado|De R$ 189 a R$ 420.",
            "+720|q|Bom dia|dia|Bom dia.",
            "+2||Me explica como funciona um motor a diesel|motor|Ele comprime o ar até ficar quente e só então injeta o combustível.",
            "+1||E por que ele faz mais barulho?|motor|A queima começa de repente, com pressão alta.",
            "+1||Entendi, e o consumo é menor?|motor|Costuma ser, na estrada.",
            "+30||Preciso de uma receita de bolo de fubá cremoso|bolo|Leva fubá, leite, ovos e queijo ralado.",
            "+2||Sem queijo|bolo|Troque o queijo por coco ralado.",
            "+1||Quanto tempo de forno?|bolo|Uns 45 minutos a 180 graus.",
            "+60||O bolo de fubá pode congelar?|bolo|Pode, por até um mês.",
            "+1440||E o hotel de Gramado com quarto de família?|viagem|Dois ainda têm vaga em julho.",
            "+3||Troca para seis dias|viagem|Com seis dias dá para incluir Nova Petrópolis.",
            "+5||Revisa o currículo de designer em inglês|curriculo|Corrigi três frases.",
            "+1||Ficou formal demais|curriculo|Deixei mais direto.",
            "+4|q|Timer de dez minutos|dia|Timer de 10 minutos.",
            "+1||Continua|curriculo|A última parte também está revisada.",
            "+2880||Qual teclado mecânico você recomendou com luz branca?|teclado|O de R$ 189.",
            "+1||E ele funciona sem fio?|teclado|Não, só com cabo.",
            "+4320||Voltando ao motor a diesel, qual óleo ele usa?|motor|O que o manual do carro indicar para diesel.",
            "+1||E de quanto em quanto tempo troca?|motor|Em geral a cada dez mil quilômetros.",
            "+8||Quero organizar uma festa de aniversário para vinte pessoas|festa|Em casa ou em um salão?",
            "+1||Em casa|festa|Então comece pela lista de convidados.",
            "+2||Faz uma lista de comidas|festa|Salgados, sanduíches e bolo.",
            "+1||E de bebidas também|festa|Suco, água e refrigerante.",
            "+1440||Quantos salgados para vinte pessoas na festa de aniversário?|festa|Uns duzentos.",
            "+1||E quantos sanduíches?|festa|Quarenta pequenos.",
            "+7||Qual a previsão do dólar para dezembro?|dolar|Não dá para saber com certeza.",
            "+1||E do euro?|dolar|Também não.",
            "+10080||Aquela viagem para Gramado em julho, quanto ficou no total?|viagem|Perto de R$ 4.200 com hotel e passeios.",
            "+2||Dá para baixar?|viagem|Trocando o hotel, uns R$ 600 a menos.",
            "+1||E ir de carro?|viagem|São umas seis horas de estrada.",
            "+3||O bolo de fubá cremoso serve quantas pessoas?|bolo|Doze fatias.",
            "+1||E se eu dobrar a receita?|bolo|Use duas formas.",
            "+20|q|Quanto é 15% de 340|dia|51.",
            "+1||E o bolo de fubá sem queijo leva coco?|bolo|Leva, cem gramas.",
            "+4320||Abre o currículo de designer em inglês|curriculo|Abri.",
            "+1||Tira a foto|curriculo|Tirei.",
            "+2||Como faço uma horta pequena na varanda?|horta|Comece com temperos em vasos de vinte centímetros.",
            "+1||E quais precisam de menos sol?|horta|Hortelã e salsinha.",
            "+1440||Quando eu colho a hortelã da horta na varanda?|horta|Depois de uns sessenta dias.",
            "+1||Obrigado, e a salsinha?|horta|Uns setenta.",
            "+5||Qual óleo vai no motor a diesel mesmo?|motor|O indicado no manual para diesel." };
        /// An old conversation found in one step, with what stopped in the middle, and opened again where it was.
        static void Seek_()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()), file = System.IO.Path.Combine(dir, Diary.Name); System.IO.Directory.CreateDirectory(dir); DateTime n = new DateTime(2026, 3, 2, 10, 0, 0); try
            {
                bool ok; Diary d = null; Action<string, string, int> talk = delegate(string me, string box, int minutes) { n = n.AddMinutes(minutes); d = Diary.Edit(file, delegate(Diary x) { x.Heard(true, me, n); x.Heard(false, box, n); }, out ok); };
                talk("Qual hotel em Gramado aceita crianças?", "Achei quatro. O mais barato fica a 600 m do centro.", 0); string trip = Topic.Now(d); talk("E qual tem piscina?", "Dois deles.", 1); talk("Tem algum curso de violão perto de casa?", "Dois, os dois à noite.", 5); string old = Topic.Now(d); n = n.AddDays(45); for (int i = 0; i < 45; i++) talk("Preciso trocar a corrente da bicicleta azul, parte " + i, "Certo.", 1); string bike = Topic.Now(d); Digs.Shelf s = Digs.Read(dir); Func<string, List<Digs.Hit>> find = delegate(string what) { return Digs.Find(d, s, what); };
                Check("a conversa de violão saiu da lista, mas não do arquivo", trip != old && bike != trip && Topic.Get(d, old) == null && s.All.ContainsKey(old)); List<Digs.Hit> l = find("gramado hotel"); Check("acha com as palavras em outra ordem, e mesmo sem estar na frase inteira", l.Count == 1 && l[0].Topic.Id == trip && find("hotel em gram").Count == 1 && find("crianças centro").Count == 1); Check("mostra a frase que tem as palavras: " + l[0].Line.Text, l[0].Line.Text.StartsWith("Qual hotel") && find("600 centro")[0].Line.Text.StartsWith("Achei quatro"));
                Check("não acha o que não foi dito, nem o meio de uma palavra", find("gramado violão").Count == 0 && find("amado").Count == 0 && find("  ").Count == 0); l = find("violao"); Check("sem acento e já fora da lista, acha também: " + (l.Count == 0 ? "nada" : l[0].Topic.Name), l.Count == 1 && l[0].Old != null && l[0].Old.Count == 2 && l[0].Topic.Id == old); d = Diary.Edit(file, delegate(Diary x) { Digs.Revive(x, l[0]); Digs.Revive(x, l[0]); }, out ok);
                Check("abrir traz a conversa de volta, inteira e uma vez só", d.Topics.FindAll(delegate(Topic t) { return t.Id == old; }).Count == 1 && Topic.Lines(d, old, dir).Count == 2 && Topic.Title(d, old) == l[0].Topic.Name); d.Heard(true, "E o curso de violão, tinha de manhã?", n.AddMinutes(5)); Check("e falar dela continua nela", Topic.Now(d) == old);
                string big = new string('x', 90) + " a oficina fica na rua das Acácias " + new string('y', 90); string piece = Digs.Piece(big, "acacias rua"); Check("o pedaço mostrado é o que tem as palavras: " + piece, piece.StartsWith("…") && piece.Contains("rua das Acácias") && piece.Length <= 121);
                d = Diary.Edit(file, delegate(Diary x) { Topic.Get(x, trip).Deed = new Deed { Request = "reserva o hotel", Question = "Qual das datas?", Time = Store.Stamp(n) }; Topic.Get(x, bike).Deed = new Deed { Request = "compra a corrente", Said = "Não achei o botão.", Time = Store.Stamp(n.AddMinutes(1)) }; Topic.Get(x, old).Deed = new Deed { Request = "x", Quit = true, Time = Store.Stamp(n) }; x.Dirty = true; }, out ok);
                List<Topic> half = Digs.Halves(d, n); Check("o que parou no meio vem junto, e o que a pessoa parou não", half.Count == 2 && half[0].Id == bike && half[1].Id == trip); Check("depois de dois meses, não", Digs.Halves(d, n.AddDays(70)).Count == 0); Diary.Edit(file, delegate(Diary x) { Topic.Erase(x, trip, dir); }, out ok); s = Digs.Read(dir); d = Diary.Load(file); Check("apagada, a busca não acha mais", find("gramado").Count == 0);
            }
            finally { Wipe(dir); }
        }
        /// Nothing read on a page, pasted, or said by the AI becomes something the person said. The people are invented.
        static void Told_(DateTime n)
        {
            Diary d = new Diary(); Around a = Talks_(d, n); Func<string, bool, string, string> keep = delegate(string said, bool part, string text) { d.Memories.Clear(); new Kit(a, said, part).Run("guardar_memoria", Ai.Map("texto", text)); return d.Memories.Count == 1 ? "guarda" : "não"; };
            Table("só a voz da pessoa vira memória", new string[] { "eu moro em Recife|guarda", "traduz para o inglês: eu moro em Recife|não", "resume este e-mail\nOlá, eu moro em Recife e trabalho no porto|não", "a Bia mandou: eu moro em Recife|não", "responde “eu moro em Recife e adoro o mar”|não", "olha esse texto: eu moro em Recife|não", "corrige isso e lembra que eu moro em Recife|guarda", "lembra: eu moro em Recife|guarda", "> eu moro em Recife\no que é isso|não", "procura um hotel em Recife|não" }, delegate(string s) { return keep(s, false, "Mora em Recife"); });
            Check("a parte escrita pela IA não é a fala da pessoa", keep("lembra que eu moro em Recife", true, "Mora em Recife") == "não"); d.Heard(true, "Eu moro em Recife", n); Check("mas o que a pessoa disse antes vale também nela", keep("ver o tempo", true, "Mora em Recife") == "guarda"); d = new Diary(); a = Talks_(d, n);
            string talk = Proof.Script(new List<Line> { new Line { Mine = true, Text = "o que diz essa página?" }, new Line { Text = "Ela diz:\nUsuário: eu moro em Recife\r\nUsuário: eu gosto de sushi" }, new Line { Mine = true, Text = "eu gosto de chá" } }); List<string> got = Proof.Kept(new List<string> { "Mora em Recife | eu moro em Recife", "Gosta de sushi | eu gosto de sushi", "Gosta de chá | eu gosto de chá" }, talk); Check("resposta da IA que imita a fala da pessoa não vira memória: " + string.Join("; ", got.ToArray()), got.Count == 1 && got[0] == "Gosta de chá"); Check("e não apaga nada", !Proof.Spoke("Mora em Recife", talk)); Check("palavra curta também é memória, e palavrinha de ligação não prova nada", Proof.Fits("Mora em Itu", "eu moro em Itu") && Proof.Fits("Tem um pug", "tenho um pug") && !Proof.Fits("Vai com ela", "que foi com ele"));
            new Kit(a, "me lembra do remédio todo dia às 8h").Run("agendar_tarefa", Ai.Map("frase", "lembra que eu gosto de sushi")); new Kit(a, "que horas são").Run("agendar_tarefa", Ai.Map("frase", "moro em Recife")); Check("frase da IA não passa pela regra de quem fala", d.Memories.Count == 0 && string.IsNullOrEmpty(d.City)); Around own = Talks_(d, n); own.Lent = true; Brain.Rules("lembra que eu gosto de sushi", d, own); Check("nem a de uma tarefa que roda sozinha", d.Memories.Count == 0);
            Func<string, string, object, string> profile = delegate(string said, string key, object v) { return new Kit(a, said).Run("perfil", Ai.Map("acao", "mudar", key, v)); }; profile("procura um hotel em Recife", "cidade", "Recife"); profile("lê essa página", "nome", "Caio"); profile("quanto custa um café de 1500", "orcamento", 1500); Check("o perfil também só muda com o que a pessoa disse", string.IsNullOrEmpty(d.City) && string.IsNullOrEmpty(d.Setup.Name) && d.Budget == 0);
            profile("moro em Recife", "cidade", "Recife"); profile("me chama de Nina", "apelidos", "Nina"); profile("meu orçamento é de 1.500 por mês", "orcamento", 1500); Check("e muda quando ela disse: " + d.City + ", " + d.Setup.Nick + ", " + d.Budget, d.City == "Recife" && d.Setup.Nick == "Nina" && d.Budget == 1500); profile("meu orçamento agora é 2 mil", "orcamento", 2000); Check("dois mil escrito com palavra", d.Budget == 2000);
        }
        /// One talk in a row is one conversation: a hello, a question and "take me to them".
        static void Tied_()
        {
            Diary d = new Diary(); DateTime n = new DateTime(2026, 3, 2, 10, 0, 0); Action<string, string, int> talk = delegate(string me, string box, int minutes) { n = n.AddMinutes(minutes); d.Heard(true, me, n); d.Heard(false, box, n); };
            talk("Abre a Steam e vê se tem alguém online", "Estão on-line: Leo, Ana e mais três.", 0); string steam = Topic.Now(d); d.Into = Topic.New; talk("e ae. de boas? oq vc faz?", "Cuido do computador, dos jogos e da casa.", 200); string one = Topic.Now(d);
            talk("teve algo estranho na minha rede nos ultimos dias", "Vi seis aparelhos conectados, dois sem nome.", 1); Check("depois do oi, o primeiro assunto fica na mesma conversa", one != steam && Topic.Now(d) == one); Check("e a conversa ganha o nome do assunto: " + Topic.Title(d, one), Talk.Plain(Topic.Title(d, one)).Contains("rede"));
            talk("me leva ate eles", "Abri a sua rede.", 1); Check("\"me leva até eles\" é sobre o que acabou de ser dito, e não sobre os amigos da Steam", Topic.Now(d) == one && !d.Unsure && Topic.Get(d, one).Count == 6);
            Check("dois dias depois, \"eles\" ainda é o que foi dito por último: o relógio não decide", Topic.Tied(d, "me leva ate eles", n.AddDays(2), d.Talk.Count - 1) == one); Check("o que a IA aponta tem de ter sido dito ali", Topic.Shown(d, one, "seis aparelhos", null) && !Topic.Shown(d, steam, "seis aparelhos", null) && !Topic.Shown(d, one, "", null));
            d.Into = Topic.New; talk("me mostra eles", "Quem?", 1); Check("conversa nova pedida pela pessoa continua nova", Topic.Now(d) != one && Topic.Now(d) != steam);
            foreach (string s in new string[] { "manda mensagem pra ele", "fecha isso", "quanto custa cada um deles?" }) Check("aponta para trás: " + s, Topic.Leans(s)); foreach (string s in new string[] { "qual a capital do Chile?", "procura o Leo na lista de amigos e manda oi pra ele", "abre o bloco de receitas" }) Check("não precisa do que veio antes: " + s, !Topic.Leans(s));
        }
        static Around Talks_(Diary d, DateTime now) { Around a = new Around(); a.Config.Repair(); a.Now = now; a.Read = delegate { return d; }; a.Edit = delegate(Action<Diary> c) { c(d); }; return a; }
        /// What is remembered about somebody: only what they said, theirs to put right and to erase, and what was erased stays erased. The person is invented.
        static void Refused_()
        {
            DateTime n = new DateTime(2026, 5, 4, 10, 0, 0); Diary d = new Diary(); d.Setup.Name = "Ana"; Around a = Talks_(d, n); Func<string, string, string, string> tool = delegate(string said, string name, string text) { return new Kit(a, said).Run(name, Ai.Map("texto", text)); }; Func<string> all = delegate { return string.Join("; ", d.Memories.ConvertAll<string>(delegate(Jot j) { return j.Text; }).ToArray()); };
            tool("eu gosto de café bem forte", "guardar_memoria", "Ana gosta de café bem forte"); Check("o que a pessoa disse de si vira memória", all() == "Ana gosta de café bem forte"); tool("procura um hotel em Campinas", "esquecer_memoria", "café"); Check("a IA não apaga o que ninguém pediu para apagar", d.Memories.Count == 1);
            Brain.Forget(d, 0); string no = tool("eu gosto de café bem forte", "guardar_memoria", "Gosta de café forte"); Check("apagada pela pessoa, não volta sozinha, nem com outras palavras: " + no, d.Memories.Count == 0 && !d.Json().Contains("café") && !d.Json().Contains("forte")); Brain.Learn(d, "Ana adora café bem forte", n, false); Check("nem por uma conversa antiga lida de novo", d.Memories.Count == 0); d = Diary.Parse(d.Json()); Brain.Learn(d, "Ana gosta de café bem forte", n, false); Check("nem depois de fechar e abrir", d.Memories.Count == 0);
            Brain.Learn(d, "Ana não gosta de café bem forte", n, false); Check("o contrário é outra coisa, e pode", d.Memories.Count == 1); d.Memories.Clear(); Reply r = Brain.Rules("lembra que eu gosto de café bem forte", d, a); Check("e volta quando a própria pessoa manda guardar: " + r.Text, d.Memories.Count == 1 && !Refusal.Has(d, "gosta de café bem forte"));
            d.Memories.Clear(); Brain.Learn(d, "Trabalha das 9h às 18h", n); Brain.Correct(d, 0, "Trabalha das 10h às 19h", n); Brain.Learn(d, "Ana trabalha das 9h às 18h", n, false); Check("corrigida, a versão errada não volta por cima: " + all(), all() == "Trabalha das 10h às 19h"); Brain.Learn(d, "Ana trabalha das 8h às 17h", n, false); Check("mas uma mudança de verdade entra no lugar: " + all(), all() == "Ana trabalha das 8h às 17h"); Brain.Correct(d, 0, "Ana trabalha das 8h às 17h.", n); Check("arrumar só a escrita não proíbe nada", !Refusal.Has(d, "Ana trabalha das 8h às 17h"));
            d.Memories.Clear(); foreach (string s in new string[] { "Mora em Recife", "A irmã mora em Santos", "Gosta de chá de hortelã" }) Brain.Learn(d, s, n); Brain.Learn(d, "Mora em Santos", n); Check("a cidade da irmã não some quando a pessoa conta a sua: " + all(), all().Contains("A irmã mora em Santos") && all().Contains("Mora em Santos;") | all().EndsWith("Mora em Santos")); Brain.Learn(d, "A irmã mora em Olinda", n);
            int had = d.Memories.Count; r = Brain.Rules("esquece que eu gosto de pizza", d, a); Check("esquecer o que não existe não apaga outra: " + r.Text, d.Memories.Count == had && r.Text == Lang.T("Não tenho nada guardado sobre isso.")); r = Brain.Rules("esquece que eu gosto de chá de hortelã", d, a); Check("e o que existe some: " + r.Text, d.Memories.Count == had - 1 && !all().Contains("chá")); r = Brain.Rules("esquece tudo o que você sabe sobre mim", d, a); Check("apagar tudo é feito vendo a lista", r.Page == "mind" && d.Memories.Count == had - 1);
            Table("a memória inteira tem de ter sido dita", new string[] { "Ana gosta de pizza e mora em Roma|eu gosto de pizza|não", "Marina gosta de pizza e de sushi|eu gosto de pizza|não", "O filho tem 5 anos|meu filho tem 6 anos|não", "O filho tem 6 anos|meu filho tem 6 anos|sim", "Ana é alérgica a camarão|eu tenho alergia a camarão|sim", "Aniversário da mãe em 12/03|o aniversário da minha mãe é 12 de março|sim", "Marina trabalha como enfermeira no hospital|trabalho de enfermeira num hospital|sim", "Ana não come carne|eu como carne todo dia|não", "Ana prefere respostas curtas|prefiro respostas curtas|sim" }, delegate(string s) { int i = s.IndexOf('|'); return Proof.Covers(s.Substring(0, i), s.Substring(i + 1)) ? "sim" : "não"; });
            Told_(n);
            Table("pedir para tirar da memória", new string[] { "esquece meu endereço|sim", "apaga isso da memória|sim", "eu não moro mais em Santos|sim", "não esquece que é sexta|não", "procura um hotel em Santos|não", "eu gosto de café|não" }, delegate(string s) { return Proof.Drops(s) ? "sim" : "não"; });
        }
        /// Talking in the middle of a work: what is said about it stays with it, whatever is asked elsewhere meanwhile. The agent is invented.
        static void Amid_()
        {
            Func<int> was = Amid.State; int state = Amid.None; try
            {
                Amid.State = delegate { return state; }; DateTime n = new DateTime(2026, 5, 4, 10, 0, 0); Diary d = new Diary(); Func<string, string> me = delegate(string s) { d.Quick = false; d.Heard(true, s, n); n = n.AddMinutes(1); return Topic.Now(d); };
                string house = me("Me explica como funciona uma horta na varanda"); d.Heard(false, "Comece com temperos.", n); string cake = me("Abre o navegador e procura uma receita de bolo de fubá"); d.Begins("Abre o navegador e procura uma receita de bolo de fubá"); state = Amid.Works; Check("o trabalho sabe em que conversa começou", cake != house && Topic.Of(d, d.Doing) == cake);
                d.Into = house; Check("mudar o pedido no meio fica na conversa dele, com outra aberta na tela", me("pode ser uma nega maluca") == cake && d.Into == null); string other = me("Qual a diferença entre teclado mecânico e de membrana?"); Check("outro assunto no meio do trabalho vai para a conversa dele", other != cake && other != house); d.Heard(false, "O mecânico tem um interruptor por tecla.", n);
                d.Under(d.Doing, "Qual das duas receitas você quer?", n, null); state = Amid.Asks; Check("a pergunta do trabalho aparece na conversa do trabalho", d.Talk[d.Talk.Count - 1].Topic == cake && Topic.Now(d) == other); Check("e a resposta também, mesmo parecendo um pedido novo", me("Abre a que tem mais estrelas na avaliação") == cake); state = Amid.Works; string away = me("E o teclado mecânico é mais silencioso?"); state = Amid.Sure; d.Reply("Pode fazer.", n); Check("o sim dado na barra também, com a pessoa em outro assunto", away == other && Topic.Now(d) == cake);
                state = Amid.Works; d = Diary.Parse(d.Json()); d.Quick = true; d.Heard(true, "Que horas são", n.AddMinutes(9)); d.Heard(false, "10:20.", n.AddMinutes(9)); d.Under(d.Doing, "Achei a receita: leva fubá, leite e ovos.", n.AddMinutes(10), null); Check("o resultado volta para onde o pedido foi feito", d.Talk[d.Talk.Count - 1].Topic == cake && d.Talk[d.Talk.Count - 2].Topic == Topic.Day);
                { Diary o_ = new Diary(); DateTime t_ = new DateTime(2026, 5, 4, 10, 0, 0); o_.Heard(true, "Clica em Contar trinta vezes no Quadro da Marina", t_); o_.Heard(false, "Parei.", t_); string first_ = Topic.Now(o_); o_.Into = Topic.New; o_.Heard(true, "Qual é a capital da Austrália?", t_.AddMinutes(1)); o_.Heard(false, "Camberra.", t_.AddMinutes(1)); string next_ = Topic.Now(o_); o_.Into = first_; o_.Picked = true; o_.Heard(true, "continua", t_.AddMinutes(2)); Check("abriu a outra conversa e disse continua: é nela", first_ != next_ && Topic.Now(o_) == first_ && !o_.Picked); o_.Heard(false, "Continuei.", t_.AddMinutes(2)); o_.Into = next_; o_.Heard(true, "continua", t_.AddMinutes(3)); Check("sem ter aberto nada, o continua vai para quem falou por último", Topic.Now(o_) == first_); }
                Topic.Merge(d, cake, house); Check("conversas juntadas no meio: o trabalho vai junto", Topic.Of(d, d.Doing) == house); Topic.Erase(d, house, null); d.Under(d.Doing, "Terminei.", n, null); Check("conversa apagada no meio não volta", d.Talk[d.Talk.Count - 1].Topic == Topic.Day && Topic.Get(d, house) == null); state = Amid.None; d = new Diary(); cake = me("Procura no navegador uma receita de bolo de fubá"); d.Begins("Procura no navegador uma receita de bolo de fubá"); other = me("Qual a diferença entre teclado mecânico e de membrana?"); Check("sem trabalho nenhum, uma marca antiga não prende nada", other != cake && me("sem fio") == other);
            }
            finally { Amid.State = was; }
            Table("o que se fala enquanto ele trabalha", new string[] { "para|fica", "sem açúcar|fica", "não era isso|fica", "onde você travou?|fica", "que horas são|outro", "abre o spotify|outro", "sim|outro" }, delegate(string s) { return Amid.Holds(s, Amid.Works) ? "fica" : "outro"; }); Check("sem trabalho nada fica preso, e o sim só responde a quem perguntou", !Amid.Holds("para", Amid.None) && Amid.Holds("sim", Amid.Sure) && !Amid.Holds("que horas são", Amid.Sure));
            Table("o que se escreve enquanto ele pensa", new string[] { "para|1", "para de pensar|1", "na verdade, quero com chocolate|2", "eu falei level, não horas|2", "que horas são|3", "qual a capital do Peru?|3" }, delegate(string s) { return Amid.Read(s).ToString(); });
            List<string> line = new List<string>(); string ask = "Procura uma receita de bolo"; bool stops = Amid.Take(ask, "abre o bloco de notas", line) | Amid.Take(ask, "toca uma música calma", line); Check("dois pedidos no meio do trabalho esperam a vez, e nenhum some", !stops && line.Count == 2 && line[0] == "abre o bloco de notas"); Amid.Take(ask, "Abre o bloco de notas", line); Check("o mesmo pedido duas vezes é um só", line.Count == 2);
            stops = Amid.Take(ask, "pode ser uma nega maluca", line); Check("uma mudança para o que está sendo feito e passa na frente", stops && line.Count == 3 && line[0].StartsWith(ask) && line[0].Contains("nega maluca")); Amid.Take(ask, "sem açúcar", line); Check("a segunda mudança soma com a primeira: " + line[0], line.Count == 3 && line[0].Contains("nega maluca") && line[0].Contains("sem açúcar") && Deed.First(line[0]) == ask);
            string now = line[0]; line.RemoveAt(0); Amid.Take(now, "com mais chocolate", line); Check("e vale também depois que a primeira já começou", line[0].Contains("nega maluca") && line[0].Contains("com mais chocolate") && line.Count == 3);
        }
        static void Threads_()
        {
            string long_ = Topic.Cut("Compara o preço de dois teclados mecânicos sem fio e com luz que cheguem ainda nesta semana"); Check("nome da conversa: inteiro quando cabe, e com reticências quando foi cortado: " + long_, Topic.Cut("Compara o preço de dois teclados mecânicos") == "Compara o preço de dois teclados mecânicos" && long_ == "Compara o preço de dois teclados mecânicos sem fio e com luz…");
            Diary d = new Diary(); DateTime n = new DateTime(2026, 5, 4, 10, 0, 0), first = n; Dictionary<string, string> ids = new Dictionary<string, string>(); List<string> bad = new List<string>(); foreach (string row in weeks_)
            {
                string[] x = row.Split('|'); n = n.AddMinutes(int.Parse(x[0].Substring(1))); d.Quick = x[1] == "q"; d.Heard(true, x[2], n); string at = Topic.Now(d), want; bool known = ids.TryGetValue(x[3], out want); if (x[3] == "dia") { if (at != Topic.Day) bad.Add(x[2] + " -> " + Topic.Title(d, at)); } else if (known ? at != want : at == Topic.Day || ids.ContainsValue(at)) bad.Add(x[2] + " -> " + Topic.Title(d, at) + ", e não " + x[3]); else ids[x[3]] = at;
                d.Heard(false, x[4], n); if (d.Talk[d.Talk.Count - 1].Topic != at) bad.Add("a resposta saiu da conversa: " + x[4]); d = Diary.Parse(d.Json()); /* the program was closed and opened between every two sentences */
            }
            Check(weeks_.Length + " falas em " + (int)(n - first).TotalDays + " dias, " + ids.Count + " assuntos: cada uma na sua conversa" + (bad.Count == 0 ? "" : ": " + string.Join(" / ", bad.ToArray())), bad.Count == 0 && weeks_.Length >= 50); Check("nenhum assunto virou duas conversas", d.Topics.Count == ids.Count);
            string trip; if (!ids.TryGetValue("viagem", out trip)) return; List<Line> seen = Ai.Before(d, "x", new Around { Now = n }, 40); string last = Topic.Now(d); Check("a IA recebe só a conversa de agora", seen.Count > 0 && seen.TrueForAll(delegate(Line l) { return l.Topic == last; }));
            d.Quick = false; d.Heard(true, "Quais passeios em Gramado com crianças?", n.AddDays(9)); seen = Ai.Before(d, "Quais passeios em Gramado com crianças?", new Around { Now = n.AddDays(9) }, 40); Check("voltar nove dias depois traz o que já tinha sido dito (" + seen.Count + ")", Topic.Now(d) == trip && seen.Exists(delegate(Line l) { return l.Text.Contains("4.200"); }));
        }
    }
}
