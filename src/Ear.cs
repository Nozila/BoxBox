using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Something the assistant notices by itself while it listens. Kind: sum, name, words, meaning, promise, fact or sale. Ask: what the AI has to confirm.
    public sealed class Rule
    {
        public string Id { get; set; } public string Kind { get; set; } public string Name { get; set; } public List<string> Words { get; set; } public string Ask { get; set; } public bool On { get; set; } public int Cool { get; set; } public int From { get; set; } public int To { get; set; } // From and To: hours; equal means the whole day
        public Rule() { Words = new List<string>(); }
        public static bool Ai(string kind) { return kind == "meaning" || kind == "promise" || kind == "fact" || kind == "sale"; }
        public bool Now(DateTime t) { return From == To || (From < To ? t.Hour >= From && t.Hour < To : t.Hour >= From || t.Hour < To); }
        static Rule Make(string id, string kind, string name, int cool, params string[] words) { Rule r = new Rule(); r.Id = id; r.Kind = kind; r.Name = name; r.Cool = cool; r.Words.AddRange(words); return r; }
        /// The ones that come with the program, all off: nothing around the user is examined until the user asks for it.
        public static List<Rule> Shelf()
        {
            return new List<Rule> { Make("contas", "sum", Lang.T("Contas faladas"), 0), Make("nome", "name", Lang.T("Meu nome"), 30), Make("reuniao", "words", Lang.T("Palavras de reunião"), 30, "orçamento", "prazo", "decisão"), Make("ajuda", "words", Lang.T("Pedido de ajuda"), 20, "socorro", "me ajuda", "emergência"), Make("combinados", "promise", Lang.T("Combinados ouvidos"), 20), Make("fatos", "fact", Lang.T("Checagem de fatos"), 0), Make("vendas", "sale", Lang.T("Negociador"), 20) };
        }
        public static string About(string id)
        {
            switch (id)
            {
                case "contas": return Lang.T("Alguém diz uma conta perto de você e o resultado aparece."); case "nome": return Lang.T("Avisa quando falarem seu nome ou apelido."); case "reuniao": return Lang.T("Avisa quando surgir uma destas palavras."); case "ajuda": return Lang.T("Avisa forte se alguém pedir socorro.");
                case "combinados": return Lang.T("“Te mando amanhã” vira um combinado com lembrete."); case "fatos": return Lang.T("Confere sozinho o que parece notícia, no máximo 10 vezes por hora."); case "vendas": return Lang.T("Sopra uma dica quando o cliente fala de preço ou diz que vai pensar."); default: return Lang.T("Criado por você.");
            }
        }
        /// "avisa quando falarem 'prazo' ou 'multa'": the words to wait for, or none.
        public static List<string> Terms(string text)
        {
            List<string> l = new List<string>(); foreach (Match m in Regex.Matches(text, "[\"“”']([^\"“”']{2,40})[\"“”']")) l.Add(m.Groups[1].Value.Trim().ToLower(Talk.Br)); if (l.Count > 0) return l; Match v = Regex.Match(text, @"\b(?:falar|falarem|ouvir|disser|disserem|mencionar|mencionarem)\s+(?:de |em |sobre )?(.+)$", RegexOptions.IgnoreCase); if (!v.Success) return l;
            foreach (string p in Regex.Split(v.Groups[1].Value, @",|\sou\s|\se\s", RegexOptions.IgnoreCase)) { string w = p.Trim(' ', '.', '!', '?', ';').ToLower(Talk.Br); if (w.Length > 1 && w.Split(' ').Length <= 3) l.Add(w); } return l;
        }
        public static Rule Own(string name, List<string> words, string ask) { Rule r = Make("meu-" + Guid.NewGuid().ToString("N").Substring(0, 8), ask == null ? "words" : "meaning", name.Length > 40 ? name.Substring(0, 40) + "…" : name, 30, words.ToArray()); r.Ask = ask; r.On = true; return r; }
    }

    /// The name that calls the assistant, in the ways a small voice model writes it.
    public sealed class Wake
    {
        readonly string target; readonly HashSet<string> known = new HashSet<string>();
        public Wake(string name, IEnumerable<string> learned) { target = Key(name); if (target == "") target = "boxbox"; known.Add(target); if (target == "boxbox") foreach (string v in new string[] { "boxeboxe", "boxebox", "voxvox", "bocsbocs", "boksboks", "voxb", "avoxb", "boxb", "xoxbox", "xobox" }) known.Add(v); if (learned != null) foreach (string s in learned) { string k = Key(s); if (k.Length >= 3) known.Add(k); } }
        public static string Key(string s) { StringBuilder b = new StringBuilder(); foreach (char c in Talk.Plain(s)) if (char.IsLetter(c)) b.Append(c); return b.ToString(); }
        /// Written by ear, the name is twice the same short sound. Heard through hiss, sometimes only one of them is left.
        const string Half = "[bvx]o(?:x|cs|ks|cks|ss|s|z)e?"; static readonly Regex Twice = new Regex("^(?:a|e|ei|ey|he|hey|oi|o)?" + Half + Half + "$"), Crisp = new Regex("x|cs|ks|cks"), Left = new Regex("^(?:" + Half + "|vou?|vock?)$");
        /// Hiss covers first what is sharp, the "ks" that ends each half, and leaves the two open sounds: "vó, vó", "vovó", "vós ó". Measured with two voices: it is what is written instead of the name, with the order after it right.
        static readonly Regex Faint = new Regex("^(?:a|e|ei|ey|em|he|hey|oi|o|k)?[bv]o(?:x|cs|ks|cks|ss|s|z)?e?(?:[bv]o(?:x|cs|ks|cks|ss|s|z)?e?|o)$");
        /// What only somebody talking to a computer says right after calling it. Used when the name is in doubt, so it is short on purpose.
        static readonly Regex Asks = new Regex(@"^(?:que horas? (?:sao|estao|e|tem)\b|que dia e hoje\b|como (?:esta|ta|anda) (?:o|a|meu|minha) (?:computador|pc|notebook|processador|placa|temperatura|jogo)\b|qual (?:e )?a (?:temperatura|hora|previsao)\b|quanto (?:e|sao|da) \d|(?:coloca|coloque|bota|aumenta|aumente|abaixa|abaixe|diminui|sobe|baixa|poe) (?:o |a |um )?(?:volume|brilho|som)\b|(?:anota|me lembra|lembra de|me avisa|pausa) )");
        /// Orders that are only given to a computer, and the things of it that the other ones are done to. "Vó, abre a porta" is said to a person: the order alone does not tell, and what is opened does.
        static readonly Regex Screen = new Regex(@"^(?:pesquis|clic|cliq|digit|minimiz|maximiz|acess|renome|instal|desenh|rabisc|google|search|click|type|minimize|maximize|install|draw)"), Machine = new Regex(@"\b(?:arquivos?|pastas?|abas?|sites?|paginas?|programas?|aplicativos?|apps?|planilhas?|navegador|chrome|edge|word|excel|whatsapp|zap|discord|youtube|gmail|spotify|instagram|google|steam|paint|downloads?|e ?mails?|bloco de notas|calculadora|computador|pc|notebook|internet|wi ?fi|bluetooth|volume|brilho|videos?|musicas?|playlists?|configuracoes|ajustes|prints?|jogos?|overlay|microfone|files?|folders?|tabs?|browser|website|notepad|calculator|computer|settings|music|games?)\b");
        static bool Its(string rest, string first)
        {
            string p = string.Join(" ", Talk.Words(rest).ToArray()); if (Regex.IsMatch(p, @"^vai? \p{L}+[aei]r\b")) return false; /* "vai abrir a janela" tells what somebody will do */ if (Screen.IsMatch(first) || Machine.IsMatch(p) || Apps.Named(p).Count > 0) return true; Match m = Regex.Match(p, @"^\p{L}+ (?:(?:o|a|os|as|um|uma|meu|minha|the|my) )?(.+?)(?: (?:e|and|pra|para) .*)?$"); return m.Success && Exists(m.Groups[1].Value);
        }
        static bool Called(string rest) { string first = Regex.Match(Talk.Plain(rest), @"\p{L}+").Value; return Asks.IsMatch(string.Join(" ", Talk.Words(rest).ToArray()) + " ") || !first.EndsWith("r") /* "vou abrir" is somebody saying what they will do */ && !Talk.In(first, "agora ai entao por favor pode voce poderia consegue quero que me ei oi") && Reflex.Acts(rest) && Its(rest, first); }
        bool Is(string k, bool noisy) { return known.Contains(k) || target == "boxbox" && Twice.IsMatch(k) && (noisy || Crisp.IsMatch(k)) || target.Length >= 6 && k.Length >= 5 && Talk.Distance(k, target) <= 1; }
        static readonly Regex Starts = new Regex(@"^(?:a|e|ei|em|en|k|x)?[bvpmx]o\p{L}{0,8}$");
        /// Through hiss: may this have been said to it? Something at the beginning sounds like the first half of the name, or it asks for something. Whoever only talks in the same room is not worth a second reading, which takes 700 MB. Measured with two voices and strong hiss: it lets 33 of 34 calls go by, and six tenths of what was said around stay out.
        internal static bool Perhaps(string text) { List<string> w = Talk.Words(text ?? ""); for (int i = 0; i < w.Count && i < 2; i++) if (Starts.IsMatch(w[i]) && !Talk.In(w[i], "vou voce voces por porque bom boa pois pode posso")) return true; return Clear(text); }
        /// Before the name, what somebody says to get its attention.
        static readonly Regex Hail = new Regex(@"^(?:ei|ey|oi+|ok|okay|ola|alo|opa|he|hey|hi|hello|e|ai|ah|eh|entao|agora|escuta|olha|fala|bom|boa|dia|tarde|noite|por|favor|mano|cara|good|morning)$");
        /// Words that ask for another one: after them, the name is what is being talked of. "usar o Box Box", "falando do Box Box".
        static readonly Regex Binds = new Regex(@"^(?:o|a|os|as|um|uma|no|na|do|da|de|ao|pelo|pela|pro|pra|para|com|sem|em|que|ou|e|esse|este|aquele|meu|seu|nosso|chama|chamado|the|of|to|with|my|this|(?:\p{L}{2,}(?:ar|er|ir)))$");
        /// What a computer is told or asked, and what a person only comments is not. It looks at the form of the sentence, never at a list of requests.
        static readonly Regex Orders = new Regex(@"^(?:" + Reflex.More + @"|aument[ae]r?|abaix[ae]r?|diminu[ia]r?|sob[ea]|paus[ae]r?|par[ae]|cancel[ae]r?|toc[ae]r?|cont[ae]|calcul[ae]r?|traduz[ai]?r?|resum[ae]|anot[ae]r?|lembr[ae]r?|avis[ae]|acord[ae]|explic[ae]r?|mostr[ae]r?|dig[ae]|repet[ei]|repita|ajud[ae]r?|desenh[ae]r?|guard[ae]|apag[au]e?|tir[ae]|confer[ei]|confira|verifi(?:ca|que)|list[ae]|continu[ae]|ve|veja|le|leia|open|close|play|stop|pause|show|tell|set|turn|search|find|write|remind|create)$");
        static readonly Regex Questions = new Regex(@"^(?:que (?:horas?|dia|data|musica|jogo)|qual|quais|quem|quando|quant[oa]s?|onde|como (?:e |esta|ta|anda|vai|foi|que |eu |se |faz|faco)|por ?que|o que|oq|cade|sera que|tem (?:como|algum|alguma)|da (?:pra|para)|what|who|when|where|why|how|which|is|are|can you|do i|does)\b");
        static readonly Regex Polite = new Regex(@"^(?:(?:por favor|entao|agora|ai|ei|oi|voce (?:pode|consegue)|(?:pode|poderia|consegue)(?: me)?|(?:eu )?(?:quero|queria|preciso)(?: que)?(?: voce)?|me|please)\s+)+");
        /// Verbs that mostly say what something does, "faz tudo sozinho", "vai ficar bom", unless what comes next is the thing asked for.
        static readonly Regex Tells = new Regex(@"^(?:faz|us[ae]|ajuda|vai|va|joga|segue|resolve|serve)\s+(?!(?:um|uma|isso|isto|eu|me|meu|minha|pra mim|no|na|pro site)\b)");
        /// Orders whose verb also tells what something does, "roda bem", "salva o dia": they only count with the thing they are done to right after. And the ones with no verb at all.
        static readonly Regex Does = new Regex(@"^(?:(?:pul|mut|desmut|silenci|reinici|grav|bot|ativ|desativ|escolh|rod|trav|destrav|bloquei|desbloquei|pass|esvazi|agend|registr)(?:a|e|ar|er) (?:me |mais )?(?:o|a|os|as|um|uma|ess[ea]s?|est[ea]s?|isso|isto|meus?|minhas?|pr[ao]|\d+)\b|(?:salv|limp|deix)[ae] (?:o |a |os |as |ess[ea] |est[ea] )?(?:ultim[oa]s?|clipe|video|jogada|lixeira|tela|area|volume|brilho|som|janela)\b|(?:pul|mut|desmut|silenci)[ae]$|proxim[ao](?: (?:musica|faixa|video))?$|(?:musica|faixa) anterior$|modo \w+$|(?:timer|alarme) (?:de|para|pra|as|em) |(?:eu )?(?:quero|queria|preciso) (?:ouvir|saber|ver) )");
        /// Money is told in the first person: the name can never be who spent it, so it was said to call.
        static readonly Regex Mine = new Regex(@"^(?:(?:eu|hoje|ontem|ja|agora|acabei de) )*(?:gastei|gastar|paguei|pagar|comprei|comprar|torrei|recebi|receber|ganhei|ganhar|vendi|vender)\b"), Plays = new Regex(@"^(?:joga|jogar|joga (?:a[ií]|comigo)) (?:o |a )?(.+)$");
        /// Something the computer runs short of, said as the whole object of a short order: "libera espaço no disco". What tells how the computer is, "usa memória", is no order, and what goes on after it is somebody describing.
        static readonly Regex Room = new Regex(@"^(?!(?:us|gast|ocup|consom|com|pesa|precis|falt|sobr|acab|cust|tem|vaz)[aei]*[aei]? )\p{L}{4,}[ae]r? (?:mais |um pouco de |um |o |a )?(?:espaco|memoria|ram|memoria ram|cache|disco|ssd|hd|armazenamento|arquivos temporarios|temporarios)(?: (?:n|d)?(?:o|a|esse|este|meu|minha) (?:meu )?(?:disco|ssd|hd|pc|computador|notebook|maquina|placa|placa de video|c|d))?(?: (?:pra|para) mim| agora| ai)?$");
        /// The whole of it is the name of something this computer has.
        static bool Exists(string name) { string n = name.Trim(); if (n.Length < 3 || Sound.Usual(n)) return false; if (Apps.Site(n, null) != null) return true; string[] a = Apps.Find(n); if (a == null) return false; string p = Talk.Plain(a[0]).Trim(); return p == n || p.StartsWith(n + " ") || !(" " + p + " ").Contains(" " + n + " "); }
        /// What sounds like a comment and can only be for the computer, by who does it and by what it is done to.
        static bool Stands(string rest, string p)
        {
            if (Room.IsMatch(p)) return true; if (Mine.IsMatch(p)) return Purse.Parse(rest) != null; Match m = Plays.Match(p); if (m.Success) return Exists(m.Groups[1].Value); return p.Split(' ').Length <= 4 && Exists(p);
        }
        /// Is this clearly an order or a question, and not a piece of what somebody was telling somebody else?
        internal static bool Clear(string rest)
        {
            if (string.IsNullOrEmpty(rest)) return false; string p = string.Join(" ", Talk.Words(rest).ToArray()); if (p == "") return false; if (Cues.Stop(rest) || Course.Bye(rest) || Asks.IsMatch(p + " ") || Does.IsMatch(p) || Stands(rest, p)) return true; bool asked = Polite.IsMatch(p); p = Polite.Replace(p, ""); string[] w = p.Split(' '); if (Questions.IsMatch(p) || Does.IsMatch(p)) return true; if (w.Length < 2) return Orders.IsMatch(p) && rest.IndexOf(' ') < 0 || asked && Orders.IsMatch(p);
            if (w[0].EndsWith("r") && !asked) return Reflex.Acts(rest); /* "facilitar a vida" tells, it does not ask */ if (Regex.IsMatch(p, @"^vai? \p{L}+[aei]r\b")) return Orders.IsMatch(w[1]) && Reflex.Acts(string.Join(" ", w, 1, w.Length - 1)); /* "vai ficar bom" tells what will be */ if (Tells.IsMatch(p)) return Reflex.Acts(Regex.Replace(rest, @"\s+com\s.*$", "", RegexOptions.IgnoreCase)); /* "faz tudo junto com o jogo": "junto com" is no address */ if (Orders.IsMatch(w[0])) return !Regex.IsMatch(w[1], "^(?:e|muito|bem|mal|mais|demais|sempre|nunca|sentido|parte|tempo|falta|very|well|a lot)$"); return Reflex.Acts(rest) || rest.TrimEnd().EndsWith("?") && w.Length > 2;
        }
        /// How it is or what it is doing, told to somebody else: "o Box Box tá mandando aviso demais. Resolve isso aí". The order at the end is for who is listening, not for it.
        static readonly Regex Told = new Regex(@"^(?:ta|esta|tava|estava|ficou|fica|vive|anda|continua) (?:\p{L}+ndo|muito|meio|todo|toda|sem|com|bem|mal|bom|ruim|lento|travado|aberto|fechado)\b");
        /// Was the name said to call it, or is it only what is being talked of? before: the words in front of it; rest: what came after.
        /// busy: another program is listening to this microphone, so what is said is most likely for somebody else.
        static bool Called(string[] w, int at, int used, string rest, bool busy)
        {
            if (Told.IsMatch(Talk.Plain(rest)) && !rest.TrimEnd().EndsWith("?")) return false;
            int free = 0; while (free < at && Hail.IsMatch(Key(w[free]))) free++; bool begins = free == at; if (begins && used == 2 && Key(w[at]) == "o" || at == 1 && w[0].Trim(',', '!').ToLower(Talk.Br) == "ô") return Clear(rest); if (begins) return !busy || Clear(rest); if (busy) return false;
            string last = w[at - 1], key = Key(last); bool pause = last.Length > 0 && ".!?…,;:".IndexOf(last[last.Length - 1]) >= 0; if (pause) return Clear(rest); return (Talk.In(key, "ei oi ok hey") || at <= 2 && !Binds.IsMatch(key)) && Clear(rest);
        }
        /// What came after the name; null when it was not called: the name was not said, or was said in the middle of something else.
        public string Match(string text) { return Match(text, false); }
        /// noisy: the microphone hisses, and what is left of the name is enough when an order for the computer comes right after it.
        public string Match(string text, bool noisy) { return Match(text, noisy, false); }
        public string Match(string text, bool noisy, bool busy)
        {
            string[] w = (text ?? "").Split(new char[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries); for (int i = 0; i < w.Length; i++)
            {
                string k = Key(w[i]); int used = Is(k, noisy) ? 1 : i + 1 < w.Length && k.Length > 0 && k.Length <= 4 && Is(k + Key(w[i + 1]), noisy) ? 2 : 0; if (used == 0 && target == "boxbox" && i <= 1 && (k == "box" || k == "boxe") && ",!".IndexOf(w[i][w[i].Length - 1]) >= 0 && (i == 0 || Talk.In(Key(w[0]), "ei oi ok ola"))) used = 1; /* who writes down what was said sometimes drops the repeated word */ if (used == 0 && target == "boxbox" && i == 0 && w.Length > 2 && Talk.In(k, "vox vos voc vock vocs voks box boxe bocs boks bos boss") && Reflex.Acts(string.Join(" ", w, 1, w.Length - 1))) used = 1; /* with noise only half of the name is left, but what follows is an order */ if (used == 0 && noisy && target == "boxbox" && (i == 0 || i == 1 && Talk.In(Key(w[0]), "e ei ai oi ok he hey")) && i + 1 < w.Length && Left.IsMatch(k) && Called(string.Join(" ", w, i + 1, w.Length - i - 1))) used = 1; if (used == 0 && noisy && target == "boxbox" && i <= 1) { string near = ""; for (int n = 1; n <= 3 && i + n < w.Length; n++) { near += Key(w[i + n - 1]); if (Faint.IsMatch(near) && Called(string.Join(" ", w, i + n, w.Length - i - n))) used = n; } } if (used == 0) continue; int next = i + used;
                string rest = string.Join(" ", w, next, w.Length - next).Trim(' ', ',', '.', ':', '!', ';', '…', '-'); if (rest == "" && i > 0) { string said = string.Join(" ", w, 0, i); if (Cues.Stop(said.TrimEnd(',', '.', '!', ' '))) return said.TrimEnd(',', '.', '!', ' '); } /* "para, Box Box" */ if (Called(w, i, used, rest, busy)) return rest; i = next - 1;
            }
            return null;
        }
        /// Worth learning as another way of writing the name? Everyday words are not.
        public bool Plausible(string heard, out string sample)
        {
            sample = ""; string best = null; int least = 99; string[] w = (heard ?? "").Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); for (int i = 0; i < w.Length; i++) for (int two = 0; two < 2; two++) { string k = Key(w[i]) + (two == 1 && i + 1 < w.Length ? Key(w[i + 1]) : ""); if (k.Length < 4 || Talk.In(k, Common)) continue; int d = Talk.Distance(k, target); if (two == 1 && d > 1) continue; if (d < least) { least = d; best = k; } } if (best == null || least > Math.Max(2, target.Length / 3)) return false; sample = best; return true;
        }
        const string Common = "carne cerca certo perna verde servir sério quero agora outra outro ouvir ouviu ouvido hoje este esse isso para pera terra serra certa cerveja mesmo sempre";
    }

    /// Signs in a sentence that are worth a closer look. They only filter; whoever decides is the AI or the user.
    public static class Cues
    {
        static bool Any(string text, string[] cues) { string n = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; foreach (string c in cues) if (n.Contains(c)) return true; return false; }
        static readonly string[] Promises = " vou te | vou mandar| vou enviar| vou passar| vou ligar| vou verificar| vou resolver| vou pagar| vou levar| vou trazer| vou devolver| vou retornar| vou responder| vou confirmar| te mando| te envio| te passo| te ligo| te retorno| te aviso| te devolvo| te pago| te respondo| te confirmo| te chamo| te levo| te trago| fico de | fico devendo| pode deixar que eu| deixa comigo| prometo| combinado| eu resolvo| eu levo| eu trago| eu mando| eu pago| amanha eu | mando amanha| mando hoje| envio amanha| sem falta".Split('|');
        public static bool Promise(string text) { return Talk.Words(text).Count >= 3 && Any(text, Promises); }
        static readonly string[] Sales = " caro| preco| valor| quanto custa| quanto fica| quanto sai| desconto| abaixa| baixar| parcel| a vista| pix| boleto| orcamento| vou pensar| pensar melhor| ver com| falar com meu| falar com minha| concorrente| outra empresa| outro lugar| mais barato| achei por| prazo| entrega| frete| garantia| contrato| nao sei| nao tenho certeza| agora nao| mais pra frente| depois eu| sem dinheiro| apertado| fechar| fechado| proposta| condicao| condicoes| cancelar| multa| teste| experimentar| funciona| suporte".Split('|');
        public static bool Sale(string text) { return Any(text, Sales); }
        static readonly string[] Facts = "segundo |pesquisa|estudo|comprovad|cientista| dados |estatistic|ibge| oms | onu |noticia|saiu que|dizem que|falaram que|li que|vi que|e verdade que|e fato|governo|presidente|ministro| lei |aprovad|proibid|morreu|faleceu|anunciou|vacina| causa | cura |aumentou| caiu |recorde|maior do mundo|menor do mundo|primeiro pais|bilho|milho|por cento|inflacao|dolar| pib |eleicao| stf |congresso|guerra".Split('|'), Opinions = "eu acho|acho que|na minha opiniao|eu gosto|prefiro|talvez|sera que".Split('|');
        /// Three or more: it looks like something that can be checked.
        public static int Fact(string text)
        {
            List<string> w = Talk.Words(text); if (w.Count < 6 || text.TrimEnd().EndsWith("?")) return 0; string n = " " + string.Join(" ", w.ToArray()) + " "; int s = 0; foreach (string c in Facts) if (n.Contains(c)) s += 2; if (Regex.IsMatch(n, @"\d")) s++; if (text.Contains("%") || n.Contains(" anos ") || n.Contains(" mil ")) s++; if (Regex.IsMatch(n, @" (?:19|20)\d\d ")) s++; foreach (string c in Opinions) if (n.Contains(c)) s -= 3; return Math.Max(0, s);
        }
        /// The user's name or a nickname, with one wrong letter in the longer ones.
        public static bool Named(string text, IEnumerable<string> names)
        {
            string all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; foreach (string name in names) { string k = string.Join(" ", Talk.Words(name).ToArray()); if (k.Length < 2) continue; if (all.Contains(" " + k + " ")) return true; if (k.Length >= 6 && k.IndexOf(' ') < 0) foreach (string w in all.Split(' ')) if (w.Length >= 5 && w[0] == k[0] && Talk.Distance(w, k) <= 1) return true; } return false;
        }
        /// The person stopped to breathe in the middle of the sentence: "me lembra de", "quanto eu gastei com".
        public static bool Unfinished(string text)
        {
            string t = (text ?? "").Trim(); if (t == "" || t.EndsWith("?") || t.EndsWith("!")) return false; if (t.EndsWith(",") || t.EndsWith(":")) return true; string[] raw = t.ToLower(Talk.Br).Split(' '); if (raw.Length < 2 || raw.Length > 18) return false; string last = raw[raw.Length - 1].Trim('.', ';'); if (last == "é" || last == "dá" || last == "tá") return false; return Talk.In(Talk.Plain(last), "e ou mas porque por que de do da dos das para pra pro com sem em no na nos nas se quando enquanto como onde sobre entre ate um uma uns umas o a os as meu minha");
        }
        public static bool Stop(string text) { List<string> w = Talk.Words(text); if (w.Count == 0 || w.Count > 4) return false; string all = string.Join(" ", w.ToArray()); return Regex.IsMatch(all, "^(?:para|parar|pare|cancela|cancelar|cancele|silencio|chega|basta|interrompe)(?: ai| ja| agora)?$|^(?:fica quieto|fica quieta|cala a boca|pode parar|para de falar)$"); }
        /// Words the voice model does not have come out as others that sound like them.
        public static string Mend(string text)
        {
            string s = " " + (text ?? "") + " "; foreach (string[] m in Fixes) s = Regex.Replace(s, m[0], m[1], RegexOptions.IgnoreCase); return s.Trim();
        }
        static readonly string[][] Fixes = { new string[] { @"(?<= )(?![bvx]o)(\p{L}{1,3})(?: \1)+ (?=\1\p{L})", "" }, /* "co co co coloca": what hiss does to the beginning of a word */ new string[] { @"^( (?:(?:ei|oi|ok) )?(?:box box |boxe boxe ))a nota(?= )", "$1anota" }, new string[] { @"^( (?:(?:ei|oi|ok) )?(?:box box |boxe boxe ))abril(?= \p{L})(?! (?:de|do|da|e|foi|tem|vai|é) )", "$1abre o" }, new string[] { @"(?<= )(?:gemeu|dia meu|hoje meu|ge meio|gê meio|gi meio)(?= $)", "gmail" }, new string[] { @"(?<=^ | )(?:taimer|tainer|time|tá em)(?= (?:de|da|do|pra|para|por|com|\p{L}+ (?:minuto|segundo|hora)))", "timer" }, new string[] { @"(?<= )(?:over ?lei|over ?lay|óver ?lei|ouvir lei)(?= )", "overlay" }, new string[] { @"(?<= )(?:efe|f) ?(?:pê|p|pe) ?(?:esse|s|ésse)(?= )", "fps" }, new string[] { @"(?<= )(?:gê|g|jê) ?(?:tê|t|te) ?(?:á|a|ah)(?= |$)", "gta" }, new string[] { @"(?<= )(?:bench ?mark|bem marque|bente marque)(?= )", "benchmark" }, new string[] { @"(?<= )(?:rã|r a m)(?= )", "ram" } };
    }

    /// What to do about something that was heard. Kind: command, call (only the name), stop, bye (the conversation is over), note or rule. First: the request that this one goes on with, said a moment before; Gap: tenths of a second between the two.
    public sealed class Hint { public string Kind, Text, First; public double Gap; public Rule Rule; public Hint(string kind, string text) { Kind = kind; Text = text; } }

    /// Follows a conversation sentence by sentence and decides which ones are for the assistant. It keeps the last two
    /// minutes in memory, never on the disk, and has no microphone of its own, so that every decision can be tested.
    public sealed class Listener
    {
        sealed class Said { public DateTime At; public string Text; }
        readonly List<Said> past = new List<Said>(), claims = new List<Said>(); readonly Dictionary<string, DateTime> cool = new Dictionary<string, DateTime>(); readonly Dictionary<string, List<DateTime>> hour = new Dictionary<string, List<DateTime>>();
        DateTime awake, held, noting, summed, saidAt, after, hinted; string part, note, sum, said; int follow; // hinted: the name alone was said while another program listens too, so only an order right after it counts; said: the last request, for the next piece of it; after: when somebody began to speak again
        public bool Awake(DateTime now) { return now < awake || now < noting; }
        /// A request was left in the middle, and its end may still come.
        internal bool Halfway { get { return part != null; } }
        /// What was said in the last seconds, oldest first.
        public string Recent(int seconds, DateTime now) { StringBuilder b = new StringBuilder(); foreach (Said s in past) if ((now - s.At).TotalSeconds <= seconds) b.Append(b.Length > 0 ? ". " : "").Append(s.Text); return b.ToString(); }
        public void Forget() { past.Clear(); }
        /// Somebody pressed the button to speak: the name is not needed.
        public void Call(DateTime now, int seconds) { follow = 0; awake = now.AddSeconds(seconds); }
        /// Somebody is in the middle of a sentence: do not give up on it yet.
        public void Hold(DateTime now)
        {
            if (now < awake && awake < now.AddSeconds(2)) { if (awake != reached) since = now; if ((now - since).TotalSeconds < Most) awake = reached = now.AddSeconds(2); } if (part != null && (now - split).TotalSeconds < Most) held = now; if (said != null && after <= saidAt && now > saidAt) after = now;
        }
        /// Seconds: longer than the longest sentence heard at once. Music or a television sound like somebody speaking and never write a word, and the request would wait for its end for ever, with the program listening to everybody.
        const int Most = 30; DateTime reached, since, split; // reached: until where Hold took it, since when; split: when the request was left in the middle
        /// After answering, it listens a little longer without needing the name: twice in a row at most or, in a conversation, for as long as the person goes on answering.
        public void Answered(DateTime end, bool on, bool chat = false) { said = null; if (on && follow < (chat ? 60 : 2)) { follow++; awake = end.AddSeconds(8); } else awake = DateTime.MinValue; }
        /// It was stopped: neither the half of a sentence that was waiting for its end nor the rest of the last request come back after that.
        public void Drop() { part = said = null; }
        Hint Stopped() { Drop(); awake = DateTime.MinValue; return new Hint("stop", ""); }
        public void Note(DateTime now) { noting = now.AddSeconds(30); note = ""; awake = DateTime.MinValue; }

        /// To be called from time to time: a sentence that was waiting for its end, or a spoken note whose time is up.
        public Hint Tick(DateTime now)
        {
            if (part != null && (now - held).TotalSeconds >= 1.25) { string p = part; part = null; return Asked(p, now); } if (noting != DateTime.MinValue && now >= noting) { noting = DateTime.MinValue; string n = note; note = null; return new Hint("note", (n ?? "").Trim()); } return null;
        }
        Hint Asked(string text, DateTime now) { said = text; saidAt = now; return new Hint("command", text); }
        /// The rest of a request that seemed finished: "abre o navegador", a breath, "e procura uma receita". Nothing when it is about something else.
        Hint Grow(string text, DateTime now)
        {
            if (said == null) return null; double gap = ((after > saidAt ? after : now) - saidAt).TotalSeconds; if (gap > 2.5 || (now - saidAt).TotalSeconds > 15) { said = null; return null; } if (Cues.Stop(text)) { said = null; return new Hint("stop", ""); } if (!Course.Goes(text)) return null; Hint h = new Hint("command", text); h.First = said; h.Gap = Math.Max(0, gap * 10); said = Course.Join(said, text); saidAt = now; return h;
        }
        /// The sentence before this one ended waiting for a name: "para todo mundo usar o", a breath, "Box Box". It is still that sentence.
        bool Hung(DateTime now) { if (past.Count == 0) return false; Said s = past[past.Count - 1]; return (now - s.At).TotalSeconds < 4 && !s.Text.TrimEnd().EndsWith(",") && Cues.Unfinished(s.Text); }
        /// busy: another program is using the microphone, so more is asked of what is taken as a request.
        public Hint Hear(string text, DateTime now, Diary d, Wake wake, bool noisy = false, bool busy = false)
        {
            text = Cues.Mend(text); if (text == "") return null; int keep = string.IsNullOrEmpty(d.Setup.Selling) ? 120 : 7200; past.RemoveAll(delegate(Said x) { return (now - x.At).TotalSeconds > keep; }); string tail = wake.Match(text, noisy, busy); if (tail != null && now >= awake && Hung(now) && !Wake.Clear(tail)) tail = null; if (busy && tail == null) { if (wake.Match(text, noisy) == "") { hinted = now.AddSeconds(5); return null; } if (now < hinted && Wake.Clear(text)) tail = text; } if (tail != null) hinted = DateTime.MinValue;
            if (part != null && (now - held).TotalSeconds < 4 && tail == null) { tail = part + " " + text; part = null; }
            if (now < noting) { if (tail != null && Cues.Stop(tail) || Cues.Stop(text)) { noting = now; return Tick(now); } note += (note == "" ? "" : " ") + text; return null; }
            if (tail == null) { Hint more = Grow(text, now); if (more != null) return more; }
            if (tail != null)
            {
                follow = 0; if (tail == "") { awake = now.AddSeconds(8); return new Hint("call", ""); } if (Cues.Stop(tail)) return Stopped(); if (Course.Bye(tail)) { awake = DateTime.MinValue; return new Hint("bye", ""); } if (Cues.Unfinished(tail) || Course.Turning(tail)) { part = tail; held = split = now; awake = now.AddSeconds(8); return null; } awake = DateTime.MinValue; return Asked(tail, now);
            }
            if (now < awake && (!busy || follow == 0 || Wake.Clear(text))) { if (Cues.Stop(text)) return Stopped(); if (follow > 0 && Course.Bye(text)) { awake = DateTime.MinValue; return new Hint("bye", ""); } if (follow == 0 || Talk.Words(text).Count >= 2 || Talk.In(Talk.Plain(text), "sim nao quero pode claro repete total proximo volta obrigado valeu")) { if (Cues.Unfinished(text) || Course.Turning(text)) { part = text; held = split = now; return null; } awake = DateTime.MinValue; return Asked(text, now); } }
            if (d.Stove != null && Cook.Command(text) != null || d.Trip != null && Brain.Buying(text)) return new Hint("command", text);
            Said s = new Said(); s.At = now; s.Text = text; past.Add(s); return Watch(text, now, d);
        }
        bool Free(Rule r, DateTime now) { DateTime t; return !cool.TryGetValue(r.Id, out t) || (now - t).TotalSeconds >= r.Cool; }
        bool Few(string kind, int most, DateTime now) { List<DateTime> l; if (!hour.TryGetValue(kind, out l)) hour[kind] = l = new List<DateTime>(); l.RemoveAll(delegate(DateTime t) { return (now - t).TotalHours >= 1; }); if (l.Count >= most) return false; l.Add(now); return true; }
        Hint Watch(string text, DateTime now, Diary d)
        {
            foreach (Rule r in d.Setup.Rules)
            {
                if (!r.On || !r.Now(now) || !Free(r, now) || Rule.Ai(r.Kind) && d.Setup.Mode == "saver") continue; string say = text; switch (r.Kind)
                {
                    case "sum": Sums.Result x = Sums.Solve(text); if (x == null || x.Line == sum && (now - summed).TotalSeconds < 8) continue; sum = x.Line; summed = now; say = x.Line; break;
                    case "name": if (!Cues.Named(text, d.Setup.Names())) continue; break; case "sale": if (string.IsNullOrEmpty(d.Setup.Selling) || !Cues.Sale(text)) continue; break; case "promise": if (!Cues.Promise(text) || !Few(r.Kind, 12, now)) continue; break;
                    case "fact": if (Cues.Fact(text) < 3) continue; claims.RemoveAll(delegate(Said c) { return (now - c.At).TotalMinutes > 30; }); if (claims.Exists(delegate(Said c) { return Recall.Alike(c.Text, text) > .6; }) || !Few(r.Kind, 10, now)) continue; Said s = new Said(); s.At = now; s.Text = text; claims.Add(s); break;
                    default: string all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; if (!r.Words.Exists(delegate(string w) { string k = string.Join(" ", Talk.Words(w).ToArray()); return k != "" && all.Contains(" " + k + " "); })) continue; break;
                }
                cool[r.Id] = now; Hint h = new Hint("rule", say); h.Rule = r; return h;
            }
            return null;
        }
    }
}
