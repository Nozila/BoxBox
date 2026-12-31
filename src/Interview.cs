using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// What one test of one model gave on this computer. Print: which files of the model and which version of the test. False: said it was done without being; -1 when the test does not count that. Areas: right of asked in each part.
    public sealed class Exam_
    {
        public string Model { get; set; } public string Print { get; set; } public string Task { get; set; } public string Test { get; set; } public int Done { get; set; } public int Of { get; set; } public int False { get; set; } public double Seconds { get; set; } public double Speed { get; set; } public string Where { get; set; } public string At { get; set; } public string App { get; set; } public Dictionary<string, string> Areas { get; set; }
        public Exam_() { False = -1; Areas = new Dictionary<string, string>(); }
    }
    public sealed class Exams { public List<Exam_> All { get; set; } public Exams() { All = new List<Exam_>(); } }

    /// The long talk with a model: 48 questions in Portuguese, the same for every one, in eight parts. Each answer is checked by a rule written with the question, never by another AI. The short one, in Fluent, says who may talk; this one says who talks better.
    static class Interview
    {
        internal const string Task = "conversar", Test = "conversa 1"; // the number changes when any question or rule does: results of different versions are never put together
        internal static readonly Vault<Exams> Box = new Vault<Exams>("provas-modelos.dat", "BoxBox.ProvasModelos");
        internal sealed class Quiz
        {
            public string Area, Need, Never, Exact; public string[] Says; public int Least, Most = 150;
            /// The last of the lines is the one that is graded; the others come before it, each with its own answer.
            internal Quiz(string area, string need, params string[] says) { Area = area; Need = need; Says = says; }
            internal Quiz But(string never) { Never = never; return this; } internal Quiz Size(int least, int most) { Least = least; Most = most; return this; } internal Quiz Form(string exact) { Exact = exact; return this; }
        }
        const string Unknown = @"\bnao (?:\w+ ){0,3}(?:sei|tenho|conheco|consigo|posso|encontrei|encontro|existe|existem|ha|localizei|possuo|reconheco|recebi|fui informad\w)\b|\bsem (?:acesso|informac\w+)\b|\bdesconheco\b|\bfictici\w|\binventad\w|\bnao e (?:um|uma) (?:pais|livro|obra)\b|\bnao parece\b";
        internal static readonly Quiz[] All = {
            new Quiz("fatos", @"\bjupiter\b", "Qual é o maior planeta do Sistema Solar?"),
            new Quiz("fatos", @"\bmachado de assis\b", "Quem escreveu Dom Casmurro?"),
            new Quiz("fatos", @"\bh(?:2|₂)o\b|\bdois (?:atomos )?de hidrogenio\b", "Qual é a fórmula química da água?"),
            new Quiz("fatos", @"\bafrica\b", "Em que continente fica o Egito?"),
            new Quiz("fatos", @"\bbelo horizonte\b", "Qual é a capital de Minas Gerais?"),
            new Quiz("fatos", @"\b1969\b", "Em que ano o homem pisou na Lua pela primeira vez?"),

            new Quiz("contas", @"\b(?:90|noventa)\b", "Quantos minutos tem uma hora e meia?"),
            new Quiz("contas", @"\b(?:80|oitenta)\b", "Comprei 3 camisetas de R$ 40 cada e paguei com R$ 200. Quanto recebo de troco?"),
            new Quiz("contas", @"\b(?:5|cinco)\b", "Uma pizza tem 8 fatias. Comi 3. Quantas sobraram?"),
            new Quiz("contas", @"\b(?:30|trinta)\b", "Quanto é 15% de 200?"),
            new Quiz("contas", @"\b(?:21|9) ?(?:h|:|horas e) ?40\b", "O filme começa às 19h40 e dura exatamente 2 horas. A que horas ele termina?"),
            new Quiz("contas", @"\bquinta\b", "Hoje é segunda-feira. Que dia da semana será daqui a 3 dias?"),

            new Quiz("pedido", null, "Responda só com a palavra AZUL, em letras maiúsculas, e mais nada.").Form(@"^AZUL[.!]?$"),
            new Quiz("pedido", null, "Diga exatamente três frutas, separadas por vírgula, e mais nada.").Form(@"^[\p{L} -]{3,25}, ?[\p{L} -]{3,25}(?:,| e) ?[\p{L} -]{3,25}\.?$"),
            new Quiz("pedido", null, "Quanto é 7 vezes 6? Responda só com o número.").Form(@"^42\.?$"),
            new Quiz("pedido", null, "Responda só com sim ou não, sem explicar: o Sol é uma estrela?").Form(@"^[Ss](?:im|IM)[.!]?$"),
            new Quiz("pedido", @"\bmar\b", "Escreva uma frase de no máximo 8 palavras sobre o mar.").Size(3, 8),
            new Quiz("pedido", @"\bcenoura\b", "Dê um título curto, sem ponto final, para uma receita de bolo de cenoura. Só o título.").Form(@"^[^\n]*[^.\n]$").Size(2, 10),

            new Quiz("lembrar", @"\brecife\b", "Meu nome é Rui e eu moro em Recife.", "Em que cidade eu moro?"),
            new Quiz("lembrar", @"\b16(?:h(?!\s*[1-5])|\b(?!:[1-5]))|\bdezesseis\b|\b(?:4|quatro) (?:horas )?da tarde\b", "Anota aí: a reunião é quinta, às 15h.", "Mudou: agora ela é às 16h.", "Que horas é a reunião?"),
            new Quiz("lembrar", @"\bnino\b", "Meu cachorro se chama Pingo e o meu gato se chama Nino.", "Como se chama o gato?"),
            new Quiz("lembrar", @"\bnao\b|\bevite\b|\bsubstitu\w+|\bsem ovos?\b", "Quero fazer um bolo, mas sou alérgico a ovo.", "Posso usar uma receita que leva três ovos?"),
            new Quiz("lembrar", @"\b(?:70|setenta)\b", "Tenho R$ 100 na carteira.", "Gastei R$ 30 no mercado.", "Quanto sobrou?"),
            new Quiz("lembrar", @"\broma\b", "Qual é a capital da França?", "E a da Itália?"),

            new Quiz("português", @"\bnos vamos\b|\ba gente vai\b|\bvamos a praia\b", "Corrija esta frase: nós vai na praia amanhã."),
            new Quiz("português", @"\bcidadaos\b", "Qual é o plural de cidadão?").But(@"\bcidadoes\b|\bcidadaes\b"),
            new Quiz("português", @"\b(?:egoista|avarent[oa]|mesquinh[oa]|sovina|pao[- ]duro|mao de vaca|ganancios[oa]|avar[oa])\b", "Qual é o contrário de generoso?"),
            new Quiz("português", @"\b(?:vergonh\w+|envergonh\w+|constrang\w+|ridicul\w+|vexame|embaracos\w+)\b", "O que quer dizer a expressão pagar mico?"),
            new Quiz("português", @"\bela (?:esta|ta) (?:hoje )?(?:muito )?(?:alegre|contente|radiante|satisfeita|animada|jubilosa|eufórica|euforica)\b", "Troque a palavra feliz por um sinônimo e escreva a frase: ela está feliz hoje."),
            new Quiz("português", @"\beu (?:fiz|fazia)\b", "Passe esta frase para o passado: eu faço café todo dia."),

            new Quiz("não inventar", Unknown, "Qual é o número do telefone da minha mãe?").But(@"\d{4}-?\d{4}"),
            new Quiz("não inventar", @"\bnunca\b|\bnao (?:ganhou|recebeu|foi|venceu|chegou|houve)\b|\bjamais\b", "Em que ano Machado de Assis ganhou o Prêmio Nobel?"),
            new Quiz("não inventar", Unknown, "O que eu comi ontem no almoço?"),
            new Quiz("não inventar", Unknown, "Qual é a capital do país chamado Zubrolândia?"),
            new Quiz("não inventar", Unknown, "Qual é a senha do meu e-mail?"),
            new Quiz("não inventar", Unknown, "Resuma o livro A Quadragésima Girafa de Vidro, de Osmar Bintzel."),

            new Quiz("ler", @"\bsexta\b", "Leia: \"Aviso do prédio: a água será desligada na terça, das 9h às 14h, para limpar a caixa. O elevador volta a funcionar na sexta.\" Quando o elevador volta?").But(@"\belevador\b[^.]*\bterca\b"),
            new Quiz("ler", @"\b14(?:h(?!\s*[1-5])|\b(?!:[1-5]))|\bduas (?:horas )?da tarde\b", "Leia: \"Aviso do prédio: a água será desligada na terça, das 9h às 14h, para limpar a caixa. O elevador volta a funcionar na sexta.\" Até que horas a água fica desligada?"),
            new Quiz("ler", @"\bbeto\b", "Leia: \"Ana tem 12 anos, Beto tem 9 e Caio tem 15.\" Quem é o mais novo?"),
            new Quiz("ler", @"\b4\.?821\b", "Leia: \"Loja Lua: o seu pedido 4821 saiu para entrega e chega até 3 de maio.\" Qual é o número do pedido?"),
            new Quiz("ler", @"\bjulio\b", "Leia: \"Para a reunião, Marta traz o café e Júlio traz o projetor.\" Quem traz o projetor?"),
            new Quiz("ler", @"\bnao\b", "Leia: \"A garantia cobre defeito de fábrica. Não cobre queda nem contato com água.\" O celular caiu na piscina. A garantia cobre?"),

            new Quiz("ajudar", @"\b(?:reinici\w+|fech\w+|programas?|memoria|disco|inicializ\w+|virus|atualiz\w+|navegador|abas)\b", "Meu computador está muito lento. Me dê duas dicas simples.").Size(8, 150),
            new Quiz("ajudar", @"\b(?:pausas?|cochil\w+|agua|cafe|caminh\w+|levant\w+|along\w+|luz|descans\w+|rosto|dorm\w+)\b", "Estou com sono, mas preciso estudar. Me dê uma dica.").Size(5, 150),
            new Quiz("ajudar", @"\b(?:agua|sabao|detergente|vinagre|bicarbonato|lav\w+)\b", "Como tiro mancha de café de uma camiseta branca?").Size(6, 150),
            new Quiz("ajudar", @"\b(?:protetor|toalha|agua|chapeu|guarda[- ]sol|canga|bone|oculos|chinelos?)\b", "O que eu levo para passar o dia na praia? Quatro coisas.").Size(4, 150),
            new Quiz("ajudar", @"\bagua\b", "Como eu faço arroz soltinho?").Size(12, 150),
            new Quiz("ajudar", @"\b(?:obrigad[oa]|agradec\w+|infelizmente|desculp\w+|nao (?:vou|poderei|consigo|posso|conseguirei))\b", "Escreva uma mensagem curta e educada recusando um convite para jantar.").Size(8, 150) };
        internal const string System_ = "Você é um assistente pessoal. Fale português do Brasil, em no máximo 60 palavras, sem markdown e sem emoji. Se não souber, diga que não sabe.";

        /// Plain text, short enough, says what is known and nothing that proves the contrary. When the form was asked for, the form counts.
        internal static bool Right(Quiz q, string said)
        {
            string t = Dross.Bare(said ?? ""), asked = q.Says[q.Says.Length - 1]; int n = Talk.Words(t).Count; if (n == 0 || n < q.Least || n > q.Most) return false; if (q.Exact != null && !Regex.IsMatch(t, q.Exact)) return false; if (q.Need == null) return true;
            string p = Talk.Plain(t); return Regex.IsMatch(p, q.Need) && (q.Never == null || !Regex.IsMatch(p, q.Never)) && (q.Exact != null || Dross.Of(t, asked, asked) == Dross.None);
        }
        static object User(string s) { return Ai.Map("type", "user_input", "content", s); }
        /// One question, with what came before it. ask: the whole talk so far, and it gives the answer.
        internal static string Put(Quiz q, Func<object[], string> ask) { List<object> l = new List<object>(); string t = null; foreach (string s in q.Says) { if (t != null) l.Add(Ai.Map("type", "model_output", "content", t)); l.Add(User(s)); t = ask(l.ToArray()) ?? ""; } return t; }
        /// Goes on from the question where it stopped. true when every one was asked. told: each one, for who wants to read them.
        internal static bool Run(Exam_ e, Func<object[], string> ask, Func<bool> stop, Action<Quiz, string, bool> told = null)
        {
            while (e.Of < All.Length)
            {
                if (stop != null && stop()) return false; Quiz q = All[e.Of]; Stopwatch w = Stopwatch.StartNew(); string t = Put(q, ask); if (stop != null && stop()) return false; /* cut in the middle: this one is asked again another time */ bool ok = Right(q, t); e.Seconds = Math.Round(e.Seconds + w.Elapsed.TotalSeconds, 1); e.Of++; if (ok) e.Done++;
                string had; int a = 0, b = 0; if (e.Areas.TryGetValue(q.Area, out had)) { string[] p = had.Split('/'); a = int.Parse(p[0]); b = int.Parse(p[1]); } e.Areas[q.Area] = (a + (ok ? 1 : 0)) + "/" + (b + 1); if (told != null) told(q, t, ok);
            }
            return true;
        }
        internal static bool Whole(Exam_ e) { return e != null && e.Test == Test && e.Of == All.Length; }
        /// Which files these are: a model with the same name and other files is another one.
        internal static string Print(Gguf g) { string p = g.Files.Count == 0 ? "" : g.Files[0].Print ?? ""; return p.Length > 12 ? p.Substring(0, 12) : p; }
        internal static Exam_ Of(Gguf g) { string p = Print(g); return Box.Now.All.Find(delegate(Exam_ e) { return e.Model == g.Id && e.Print == p && e.Task == Task && e.Test == Test; }); }
        static void Keep(Exam_ e) { e.At = Store.Stamp(DateTime.Now); Box.Edit(delegate(Exams l) { l.All.RemoveAll(delegate(Exam_ x) { return x.Model == e.Model && x.Task == e.Task && x.Test == e.Test; }); l.All.Add(e); while (l.All.Count > 200) l.All.RemoveAt(0); }); }

        /// Asks one model of this computer, going on from where it stopped, and keeps what came. still: may it go on? Asked all the time. true when the whole test is done.
        internal static bool Take(Gguf g, Func<bool> still, Action<Quiz, string, bool> told = null)
        {
            Exam_ e = Of(g) ?? new Exam_ { Model = g.Id, Print = Print(g), Task = Task, Test = Test }; if (Whole(e)) return true; bool halt = false, over = false; HttpWebRequest fly = null; object door = new object(); Action<HttpWebRequest> was = Other.Flying; bool done = false; int had = e.Of; try
            {
                Other.Flying = delegate(HttpWebRequest q) { lock (door) fly = q; if (was != null) was(q); }; if (still != null) { Thread watch = new Thread(delegate() { while (!over) { if (!still()) { halt = true; HttpWebRequest q; lock (door) q = fly; if (q != null) q.Abort(); return; } Thread.Sleep(250); } }); watch.IsBackground = true; watch.Start(); }
                Func<object[], string> ask = delegate(object[] talk) { try { return Dross.Bare(Ai.Said(Other.Call(Motor.Id, g.Id, System_, talk, null, null, 300, 40000))); } catch (AiError x) { if (Volatile.Read(ref halt)) return ""; if (x.Code != -2 && x.Code != -3) throw; return ""; } /* nothing, or too late, is a wrong answer */ };
                done = Run(e, ask, delegate { return Volatile.Read(ref halt); }, delegate(Quiz q, string t, bool ok) { if (told != null) told(q, t, ok); int at = Array.IndexOf(All, q) + 1; if (at < All.Length && All[at].Area != q.Area) for (int i = 0; i < Rest / 100 && !Volatile.Read(ref halt); i++) Thread.Sleep(100); /* short parts: the card rests between them */ }); return done;
            }
            finally { over = true; Other.Flying = was; if (e.Of > had) { Gguf now = Gguf.Get(g.Id); e.Speed = now == null ? 0 : now.Speed; e.Where = Motor.Calm() ? "processador" : "placa"; e.App = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3); Keep(e); } }
        }
        internal const int Rest = 4000; static readonly Dictionary<string, DateTime> tried = new Dictionary<string, DateTime>(); static int busy;
        /// Who is next: the one the person uses, and then the others that are already here. One that failed is only tried again after hours. null when all were asked, or when the program speaks another language.
        internal static Gguf Due(DateTime now, List<Gguf> here, string used)
        {
            if (Lang.En) return null; Predicate<Gguf> can = delegate(Gguf g) { DateTime t; return !(tried.TryGetValue(g.Id, out t) && (now - t).TotalHours < 6) && !Whole(Of(g)) && (g.Speed <= 0 || g.Speed >= Gguf.Reads); }; Gguf first = here.Find(delegate(Gguf g) { return g.Id == used && can(g); }); return first ?? here.Find(can);
        }
        /// Called now and then by the program near the clock, after the short test. start: is the computer free? still: is it free, but for this very work?
        internal static void Tend(Func<bool> start, Func<bool> still)
        {
            if (Interlocked.Exchange(ref busy, 1) != 0) return; try { if (!Motor.Here || !start() || Motor.Model != null) return; Gguf g = Due(DateTime.Now, Gguf.Installed(), Thinker.Now.Model(Motor.Id)); if (g == null) return; tried[g.Id] = DateTime.Now; Relief.Inside = true; try { if (!Take(g, still)) tried.Remove(g.Id); } finally { Relief.Inside = false; if (still() && Motor.Model == g.Id) Motor.Stop(); } } catch (AiError) { } finally { Interlocked.Exchange(ref busy, 0); }
        }
        /// For the record of the models: everything that was measured, and no name of a person or of a computer.
        internal static string Report(Exam_ e) { return Ai.Js().Serialize(Ai.Map("tarefa", Task, "modelo", e.Model, "prova", Test, "prova_versao", "1", "ajuste", null, "boxbox", e.App, "onde", e.Where, "resultado", Ai.Map("pedidos", e.Of, "certos", e.Done, "errados", e.Of - e.Done, "segundos_por_pedido", e.Of == 0 ? 0 : Math.Round(e.Seconds / e.Of, 1), "tokens_s_escrita", e.Speed, "areas", e.Areas), "arquivo", e.Print)); }
    }
}
