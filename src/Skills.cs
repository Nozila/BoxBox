using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// The languages it translates and captions. Id: the one the voice models use.
    public sealed class Tongue
    {
        public string Id, Name; public Tongue(string id, string name) { Id = id; Name = name; } /* how it is shown; Name is how it is understood */ public string Shown { get { return Lang.T(Name); } }
        public static readonly Tongue[] All = { new Tongue("en", "inglês"), new Tongue("es", "espanhol"), new Tongue("fr", "francês"), new Tongue("it", "italiano"), new Tongue("de", "alemão"), new Tongue("ja", "japonês"), new Tongue("cn", "chinês"), new Tongue("ko", "coreano"), new Tongue("pt", "português") };
        public const string Words = "ingles|espanhol|castelhano|frances|italiano|alemao|japones|chines|mandarim|coreano|portugues";
        public static Tongue Get(string idOrName) { string n = Talk.Plain(idOrName); if (n == "castelhano") n = "espanhol"; if (n == "mandarim") n = "chines"; return Array.Find(All, delegate(Tongue t) { return t.Id == n || Talk.Plain(t.Name) == n; }); }
    }

    /// The newer things it does: market, kitchen, agenda, translation, facts, habits, and the free conversation when there is a key.
    public static partial class Brain
    {
        static Reply Slow(string wait, Func<string> work) { Reply r = new Reply(wait); r.Mood = Mood.Thinking; r.Later = delegate { try { return work(); } catch (AiError e) { return e.Say; } }; return r; }
        static string NoKey { get { return new AiError(-1).Say; } }

        /// Closes what was left open: a market trip nobody talks about, a recipe forgotten on the stove. Returns what to say about it.
        public static string Tidy(Diary d, DateTime now)
        {
            if (d.Stove != null && (now - Store.Time(d.Stove.Time)).TotalMinutes > Cook.Minutes) { d.Stove = null; d.Dirty = true; } return d.Trip != null && (now - Store.Time(d.Trip.Time)).TotalMinutes > Market.Minutes ? Market.Close(d, now) : null;
        }

        // ---- market
        const string CloseTrip = "^ (?:(?:fecha|fechar|encerra|encerrar|termina|terminar|terminei|acabou|acabei|finaliza|finalizar) (?:o |as |a )?(?:mercado|compras|compra)|terminei|ja paguei|passei no caixa) $", TotalTrip = "^ (?:(?:qual (?:e )?)?(?:o )?total|quanto (?:ta|esta|deu|da|ja deu|ja foi)(?: ate agora| o total| tudo)?) $", UndoTrip = "^ (?:tira|apaga|remove|cancela|desfaz) (?:o |esse )?(?:ultimo|isso)(?: item)? $";
        /// Is this about the trip that is open? Lets the voice take it without being called by name.
        public static bool Buying(string text) { string all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; return Regex.IsMatch(all, CloseTrip + "|" + TotalTrip + "|" + UndoTrip) || Market.Looks(text) && Market.Parse(text) != null; }
        static Reply Buy(string text, string all, Diary d, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:(?:abre|abrir|inicia|iniciar|comeca|comecar|ativa|liga|cheguei|to|tou|estou|vou|entra|entrar) (?:em |no |o |pro |ao )?)?(?:modo (?:de )?(?:mercado|compras)|mercado) $"))
            {
                if (d.Trip != null) return new Reply(Lang.T("O mercado já está aberto. Total até agora: ") + Talk.Money(d.Trip.Total) + "."); d.Trip = new Trip(); d.Trip.Time = Store.Stamp(a.Now); d.Dirty = true; List<string> l = d.Missing.ConvertAll<string>(delegate(Item i) { return Talk.Lower(i.Name); });
                return new Reply(Lang.T("Mercado aberto. Vá dizendo o que pega, assim: arroz 5 quilos 25 reais. Eu somo e aviso o que rende mais.") + (l.Count > 0 ? Lang.T(" Na lista: ") + Talk.List(l) + "." : "") + Lang.T(" No fim, diga \"fecha o mercado\"."));
            }
            List<Good> o = Market.Options(text); if (o.Count >= 2) { string c = Market.Compare(o); if (c != null) return new Reply(c); } if (d.Trip == null) return null; if (Regex.IsMatch(all, CloseTrip)) return new Reply(Market.Close(d, a.Now));
            Trip t = d.Trip; if (Regex.IsMatch(all, TotalTrip)) return new Reply("Total: " + Talk.Money(t.Total) + ", " + Count(t.Goods.Count, "item", "itens") + "."); if (Regex.IsMatch(all, UndoTrip)) { if (t.Goods.Count == 0) return new Reply(Lang.T("O carrinho está vazio.")); Good g = t.Goods[t.Goods.Count - 1]; t.Goods.RemoveAt(t.Goods.Count - 1); d.Dirty = true; return new Reply(Lang.T("Tirei ") + Talk.Lower(g.Name) + ". Total: " + Talk.Money(t.Total) + "."); }
            string out_ = After(text, "(?:tira|tirar|remove|remover|devolvi|desisti)(?: do| da| de)?(?: o| a| os| as)?"); if (!string.IsNullOrEmpty(out_) && Grocery.Parse(text) == null) { string first = Grocery.Key(out_).Split(' ')[0]; int i = t.Goods.FindLastIndex(delegate(Good g) { return Grocery.Key(g.Name).Split(' ')[0] == first; }); if (i >= 0) { string name = t.Goods[i].Name; t.Goods.RemoveAt(i); d.Dirty = true; return new Reply(Lang.T("Tirei ") + Talk.Lower(name) + ". Total: " + Talk.Money(t.Total) + "."); } }
            if (Purse.Parse(text) != null || Grocery.Parse(text) != null || Clock.Parse(text) != null || Sums.Convert(text) != null || !Market.Looks(text)) return null; Good n = Market.Parse(text); if (n == null) return null; t.Goods.Add(n); t.Time = Store.Stamp(a.Now); d.Dirty = true; return new Reply(Market.Added(t, n));
        }

        // ---- kitchen
        /// A recipe that was pasted whole.
        static Reply Paper(string text, string all, Diary d, Around a)
        {
            if (text.IndexOf('\n') < 0) return null; if (all.Contains(" ingrediente")) { Recipe r = Cook.FromText(text); if (r != null) return new Reply(Keep(d, r, a.Now)); } if (a.Read == null || !Regex.IsMatch(all, " (?:ingredientes?|receita|preparo|colher|colheres|xicaras?|forno) ")) return null; return Ai.Ready ? Slow(Lang.T("Organizando a receita…"), delegate { return Fetch(text, a); }) : new Reply(Lang.T("Não consegui separar os ingredientes do preparo. Escreva \"Ingredientes\" e \"Modo de preparo\" antes de cada parte."));
        }
        static string Keep(Diary d, Recipe r, DateTime now) { Cook.Save(d, r, now); return Lang.T("Guardei ") + r.Title + ": " + (r.Needs.Count > 0 ? Count(r.Needs.Count, "ingrediente", "ingredientes") + Lang.T(" e ") : "") + Count(r.Steps.Count, "passo", "passos") + Lang.T(". Diga \"cozinhar ") + Talk.Lower(r.Title) + Lang.T("\" para começar."); }
        /// A recipe out of an address or of a text, organized by the AI when the page does not say it in the usual way.
        public static string Fetch(string source, Around a)
        {
            Match m = Regex.Match(source, @"https?://\S+|\b[\w-]+(?:\.[\w-]+)*\.(?:com|br|net|org)(?:/\S*)?", RegexOptions.IgnoreCase); Recipe r; if (m.Success && source.Length < 700) { string why, html = Web.Page(m.Value, out why); if (html == null) return why; r = Cook.FromPage(html, m.Value); if (r == null && Ai.Ready) { string t = Page.Read(html, 6000); r = t.Length < 80 ? null : Ai.Structure(t); if (r != null) r.Source = m.Value; } if (r == null) return Lang.T("Não achei uma receita nessa página.") + (Ai.Ready ? "" : Lang.T(" Tente colar o texto dela aqui.")); }
            else { r = Cook.FromText(source); if (r == null) r = Ai.Structure(source); if (r == null) return Lang.T("Isso não parece uma receita."); }
            string say = ""; a.Edit(delegate(Diary d) { say = Keep(d, r, a.Now); }); return say;
        }
        static Reply Kitchen(string text, string all, Diary d, Around a)
        {
            if (d.Stove != null) { string c = Cook.Command(text); if (c != null) { string s = Cook.Do(d, c, text, a.Now); if (s != null) return new Reply(s); } if (Regex.IsMatch(all, "^ (?:fim|sair|acabou|terminei) $")) return new Reply(Cook.Do(d, "end", text, a.Now)); }
            if (Regex.IsMatch(text, @"^\s*https?://\S+\s*$") || Regex.IsMatch(text, @"https?://\S+") && all.Contains(" receita ")) return a.Read == null ? null : Slow(Lang.T("Pegando a receita…"), delegate { return Fetch(text, a); });
            if (Regex.IsMatch(all, "^ (?:(?:quais (?:sao )?|mostra |ver |lista )?(?:as )?minhas receitas|receitas|cozinhar|modo cozinha) $")) { if (d.Recipes.Count == 0) return new Reply(Lang.T("Você ainda não tem receitas. Cole aqui o texto de uma, ou o endereço da página.")); string s = Lang.T("Suas receitas:"); for (int i = d.Recipes.Count - 1; i >= 0 && i >= d.Recipes.Count - 12; i--) s += "\n• " + d.Recipes[i].Title; return new Reply(s + Lang.T("\nDiga \"cozinhar\" e o nome.")); }
            string gone = After(text, "(?:apaga|apague|exclui|exclua|remove|remova|joga fora) a receita(?: de| do| da)?"); if (!string.IsNullOrEmpty(gone)) { Recipe r = Cook.Find(d, gone); if (r == null) return new Reply("Não tenho essa receita."); d.Recipes.Remove(r); if (d.Stove != null && d.Stove.Title == r.Title) d.Stove = null; d.Dirty = true; return new Reply(Lang.T("Apaguei a receita ") + r.Title + "."); }
            string name = After(text, "(?:vamos |quero |bora |pode )?(?:cozinhar|preparar|(?:fazer|comecar|comeca|abrir|abre|inicia|le|ler) a receita(?: de| do| da)?|receita (?:de|do|da))(?: a| o)?"); if (string.IsNullOrEmpty(name)) return null; Recipe x = Cook.Find(d, name); if (x != null) return new Reply(Cook.Start(d, x, a.Now));
            if (all.StartsWith(" preparar ")) return null; return new Reply(Lang.T("Não tenho receita de ") + Talk.Lower(name) + Lang.T(". Cole aqui o texto de uma, ou o endereço da página, que eu guardo e leio passo a passo."));
        }

        // ---- what was heard around
        static Reply Recap(string all, Around a)
        {
            if (!Regex.IsMatch(all, "^ (?:o que (?:eu )?perdi|resume (?:a conversa|ai|isso|o que falaram)|resumo da conversa|o que (?:falaram|disseram|foi dito|estavam falando|ele disse|ela disse|ele falou|ela falou)|recapitula|me situa|do que (?:estao|estavam|tao) falando) $")) return null; string heard = a.Heard == null ? "" : a.Heard(120); if (heard == "") return new Reply(a.Heard == null ? Lang.T("Só sei o que foi dito quando o microfone está ligado. Fica em Ajustes, Voz e IA.") : Lang.T("Não ouvi nada nos últimos 2 minutos.")); if (Ai.Ready) return Slow(Lang.T("Resumindo…"), delegate { return Ai.Recap(heard); }); string[] w = heard.Split(' '); return new Reply(Lang.T("O que ouvi por último: “") + string.Join(" ", w, Math.Max(0, w.Length - 30), Math.Min(30, w.Length)) + "”");
        }
        static Reply Facts(string text, string all, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:(?:sera que )?(?:isso|isto) (?:e|procede|e mesmo) ?(?:verdade|fake|mentira|real)?|e (?:verdade|fake|mentira) isso|(?:checa|confere|verifica|cheque|confira|verifique) (?:isso|essa|ai|isso ai|essa informacao|se (?:isso )?e verdade)) $")) { string heard = a.Heard == null ? "" : a.Heard(120); if (!Ai.Ready) return new Reply(NoKey); if (heard == "") return new Reply(Lang.T("Conferir o quê? Escreva a frase inteira: é verdade que a Lua se afasta da Terra?")); return Slow(Lang.T("Conferindo…"), delegate { string c = Ai.Claim(heard); return c == null ? Lang.T("Não achei nenhuma afirmação que dê para conferir no que foi dito agora.") : Ai.Check(c, DateTime.Now).Full; }); }
            string s = After(text, "(?:sera que )?(?:e verdade (?:que|mesmo que)|e fake que|e mentira que|(?:checa|confere|verifica|cheque|confira|verifique) (?:se|que|isso|pra mim se)|checagem)"); if (string.IsNullOrEmpty(s) || Talk.Words(s).Count < 2) return null; return Ai.Ready ? Slow(Lang.T("Conferindo…"), delegate { return Ai.Check(Talk.Upper(s), a.Now).Full; }) : new Reply(NoKey);
        }

        // ---- translation
        static Reply Translate(string text, string all)
        {
            Match m = Regex.Match(all, "^ (?:como (?:que )?(?:se |eu |e que se )?(?:fala|falo|diz|digo|escreve|escrevo|e)|traduz|traduza|traduzir|traducao de) (.+) (?:em|para|pra|pro)(?: o)? (" + Tongue.Words + ") $"); string to = null, what = null; if (m.Success) { to = m.Groups[2].Value; what = Middle(text, m.Groups[1].Value); }
            else { m = Regex.Match(all, "^ (?:traduz|traduza|traduzir)(?: isso| isto)? (?:em|para|pra|pro)(?: o)? (" + Tongue.Words + ") (.+) $"); if (m.Success) { to = m.Groups[1].Value; what = Middle(text, m.Groups[2].Value); } else { what = After(text, "(?:traduz|traduza|traduzir|traducao de|o que (?:significa|quer dizer))"); if (string.IsNullOrEmpty(what)) return null; to = Regex.IsMatch(what, "[ãõç]", RegexOptions.IgnoreCase) || Regex.IsMatch(" " + Talk.Plain(what) + " ", " (?:que|nao|uma|para|voce|meu|minha|com|eu|esta|bom|de) ") && !all.StartsWith(" o que ") ? "ingles" : "portugues"; } }
            string lang = Tongue.Get(to).Name; return Ai.Ready ? Slow(Lang.T("Traduzindo…"), delegate { return Ai.Translate(what, lang == "português" ? Lang.T("português do Brasil") : lang, null); }) : new Reply(NoKey);
        }
        /// The stretch of the original text that corresponds to some of its plain words.
        static string Middle(string text, string plain)
        {
            MatchCollection w = Regex.Matches(text, @"[\p{L}\p{Nd}]+"); string[] p = plain.Trim().Split(' '); for (int i = 0; i + p.Length <= w.Count; i++) { int k = 0; while (k < p.Length && Talk.Plain(w[i + k].Value) == p[k]) k++; if (k == p.Length) { int end = w[i + k - 1].Index + w[i + k - 1].Length; if (end < text.Length && "?!.".IndexOf(text[end]) >= 0) end++; return text.Substring(w[i].Index, end - w[i].Index); } } return plain;
        }
        static Reply Captions(string all, Diary d)
        {
            if (Regex.IsMatch(all, "^ (?:para|pare|parar|desliga|desligar|tira|tirar|encerra|fecha) (?:a |as |de )?(?:legenda|legendas|traducao|traduzir)(?: ao vivo)? $")) { bool was = d.Setup.Listen != null; d.Setup.Listen = null; if (was) d.Dirty = true; return new Reply(was ? Lang.T("Legenda desligada.") : Lang.T("A legenda já estava desligada.")); }
            Match m = Regex.Match(all, "^ (?:liga |ligar |ativa |comeca |mostra |poe |quero )?(?:a |as )?(?:legenda|legendas|traducao ao vivo|traducao simultanea|traduz ao vivo)(?: ao vivo)?(?: em| do| de| para| pro)?(?: (" + Tongue.Words + "))? $"); if (!m.Success) return null; Tongue t = Tongue.Get(m.Groups[1].Success ? m.Groups[1].Value : "en"); Parcel p = Parcel.Get(t.Id); if (!Parcel.Get("motor").Here || !p.Here) return new Reply(Lang.T("Para legendar ") + t.Shown + Lang.T(" falta baixar ") + p.Size + Lang.T(" MB de reconhecimento de voz. O botão está em Ajustes, Voz e IA."));
            d.Setup.Listen = t.Id; d.Captions.Clear(); d.Dirty = true; return new Reply(Lang.T("Legenda ligada: ouço ") + (d.Setup.Room ? Lang.T("o microfone") : Lang.T("o som do computador")) + Lang.T(" em ") + t.Name + (t.Id == Parcel.Own ? Lang.T(" e escrevo o que é dito.") : Ai.Ready ? Lang.T(" e traduzo para português.") : Lang.T(". Sem uma IA eu mostro só o original.")) + Lang.T(" Diga \"para a legenda\" para desligar."));
        }

        // ---- how the assistant behaves
        static Reply Habit(string text, string all, Diary d, Around a)
        {
            Habits h = d.Setup; Match m = Regex.Match(all, "^ (?:(?:liga|ativa|entra em|entra no|coloca em|volta pro|volta para o) )?(?:o )?modo (normal|discreto|silencioso|economia|economico) $"); if (m.Success) { string w = m.Groups[1].Value, was_ = h.Mode; h.Mode = w == "normal" ? "normal" : w.StartsWith("econ") ? "saver" : "quiet"; if (h.Mode == was_) return new Reply(h.Mode == "normal" ? Lang.T("Já estou no modo normal. Não mudei nada.") : h.Mode == "quiet" ? Lang.T("Já estou no modo discreto. Não mudei nada.") : Lang.T("Já estou no modo economia. Não mudei nada.")); d.Dirty = true; return new Reply(h.Mode == "normal" ? Lang.T("Modo normal.") : h.Mode == "quiet" ? Lang.T("Modo discreto: não falo nem toco som, só escrevo.") : Lang.T("Modo economia: nada de inteligência artificial sozinha, respostas mais curtas. Se você pedir, eu faço.")); }
            if (Regex.IsMatch(all, "^ (?:para|pare|parar) de (?:me )?(?:ouvir|escutar) $|^ (?:desliga|desligar|desligue) o (?:microfone|ouvido) $")) { bool was = h.Ear; h.Ear = false; d.Dirty = true; return new Reply(was ? Lang.T("Microfone desligado. Para ligar de novo, use Ajustes, Voz e IA.") : Lang.T("O microfone já está desligado.")); }
            if (Regex.IsMatch(all, "^ (?:liga|ligar|ligue|ativa|abre) o (?:microfone|ouvido) $|^ (?:pode )?(?:me )?(?:ouve|ouca|ouvir|escuta|escute) (?:por voz|minha voz)? ?$")) { if (!Parcel.Ear) return new Reply(Lang.T("Para eu ouvir, falta baixar o reconhecimento de voz em português, ") + (Parcel.Get("motor").Size + Parcel.Get(Parcel.Own).Size) + Lang.T(" MB. O botão está em Ajustes, Voz e IA.")); h.Ear = true; d.Dirty = true; return new Reply(Lang.T("Microfone ligado. Me chame de ") + h.Wake + Lang.T(". Nada do que ouço sai do computador como áudio.")); }
            if (Regex.IsMatch(all, "^ (?:para|pare) de falar(?: em voz alta)? $|^ (?:nao fala|sem voz|so escreve) $")) { h.Voice = "off"; d.Dirty = true; return new Reply(Lang.T("Certo, só escrevo.")); }
            string s = After(text, "(?:eu )?(?:me chamo|meu nome e|pode me chamar de|me chama de|me chame de)"); if (!string.IsNullOrEmpty(s) && s.Length <= 40) { h.Name = Name_(s); d.Dirty = true; return new Reply(Lang.T("Prazer, ") + h.Name.Split(' ')[0] + "."); }
            s = After(text, "(?:o )?(?:seu nome (?:agora )?(?:e|vai ser)|vou te chamar de|quero te chamar de|te chamo de)"); if (string.IsNullOrEmpty(s) || s.Length > 24) return null; if (Wake.Key(s).Length < 4) return new Reply(Lang.T("Esse nome é curto demais para eu reconhecer pela voz. Escolha um com 4 letras ou mais.")); h.Wake = Name_(s); h.Learned.Clear(); d.Dirty = true; return new Reply(Lang.T("Combinado, agora eu atendo por ") + h.Wake + ".");
        }
        static string Name_(string s) { string[] w = s.Trim(' ', '.', '!', ',').Split(' '); for (int i = 0; i < w.Length; i++) w[i] = Talk.Upper(w[i]); return string.Join(" ", w); }
        /// "me avisa quando falarem prazo".
        static Reply Watch(string text, string all, Diary d)
        {
            if (!Regex.IsMatch(all, "^ (?:me )?(?:avisa|avise|alerta|alerte|cutuca)(?: me)? (?:quando|se|sempre que|toda vez que) (?:alguem |eu |ele |ela |eles )?(?:falar|falarem|ouvir|disser|disserem|mencionar|mencionarem) ")) return null; List<string> w = Rule.Terms(text); if (w.Count == 0) return new Reply(Lang.T("Avisar quando falarem o quê? Escreva assim: me avisa quando falarem \"prazo\".")); d.Setup.Rules.Add(Rule.Own(Talk.Upper(Talk.List(w)), w, null)); d.Dirty = true; return new Reply(Lang.T("Gatilho criado: aviso quando ouvir ") + Talk.List(w.ConvertAll<string>(delegate(string x) { return "“" + x + "”"; })) + "." + (d.Setup.Ear ? "" : Lang.T(" Só funciona com o microfone ligado, em Ajustes, Voz e IA.")));
        }
        static Reply Selling(string text, string all, Diary d, Around a)
        {
            Habits h = d.Setup; if (Regex.IsMatch(all, "^ (?:encerra|encerrar|fecha|termina|terminei|acabou|desliga) (?:a |o )?(?:venda|negociacao|negociador|modo venda|modo vendas) $"))
            {
                if (string.IsNullOrEmpty(h.Selling)) return new Reply(Lang.T("O negociador já está desligado.")); Product p = h.Products.Find(delegate(Product x) { return x.Name == h.Selling; }); string heard = a.Heard == null ? "" : a.Heard(7200); h.Selling = null; d.Dirty = true; if (p == null || heard.Length < 80 || !Ai.Ready || a.Edit == null) return new Reply(Lang.T("Negociador desligado.")); return Slow(Lang.T("Resumindo a conversa…"), delegate { string s = Ai.Sold(p, heard); a.Edit(delegate(Diary x) { x.Notes.Add(Make(Lang.T("Venda de ") + p.Name + "\n" + s, a.Now)); x.Dirty = true; }); return s + Lang.T("\nFicou nas notas."); });
            }
            Match m = Regex.Match(all, "^ (?:(?:liga|ativa|inicia|comeca|abre) (?:o )?)?(?:modo vendas?|negociador)(?: (?:para |pra |do |da |de |com )?(.+))? $"); if (!m.Success) return null; if (h.Products.Count == 0) return new Reply(Lang.T("Cadastre primeiro o que você vende, em Ajustes, Voz e IA. Eu uso o preço e os diferenciais para dar as dicas.")); Product best = h.Products[0]; if (m.Groups[1].Success) { List<int> f = Recall.Find(m.Groups[1].Value, h.Products.ConvertAll<string>(delegate(Product x) { return x.Name; })); if (f.Count == 0) return new Reply(Lang.T("Não tenho esse produto cadastrado.")); best = h.Products[f[0]]; }
            if (!Ai.Ready) return new Reply(NoKey); h.Selling = best.Name; h.Rules.Find(delegate(Rule r) { return r.Id == "vendas"; }).On = true; d.Dirty = true; return new Reply(Lang.T("Negociador ligado para ") + best.Name + Lang.T(". Escrevo dicas na tela quando o cliente falar de preço, prazo ou dúvida.") + (h.Ear ? "" : Lang.T(" Falta ligar o microfone, em Ajustes, Voz e IA.")) + Lang.T(" No fim, diga \"encerra a venda\"."));
        }

        // ---- agenda
        static Reply Dates(string text, string all, Diary d, Around a)
        {
            Match m = Regex.Match(all, "^ (?:(?:minha |a |ver (?:a )?|mostra (?:a )?)?(?:minha )?agenda|o que (?:eu )?tenho(?: marcado)?|(?:meus )?compromissos|o que tem na (?:minha )?agenda)(?: (?:pra |para |de |da |na |no )?(hoje|amanha|depois de amanha|ess[ea] semana|esta semana|semana|semana que vem|proxima semana|mes))? $");
            if (m.Success && !(all.StartsWith(" o que ") && (!m.Groups[1].Success || m.Groups[1].Value == "hoje") && !all.Contains(" agenda ")))
            {
                string w = m.Groups[1].Value; DateTime from = w == "hoje" ? a.Now : w == "amanha" ? a.Now.Date.AddDays(1) : w == "depois de amanha" ? a.Now.Date.AddDays(2) : w.EndsWith("vem") || w.StartsWith("proxima") ? a.Now.Date.AddDays(7 - (int)a.Now.DayOfWeek) : a.Now, to = w == "hoje" ? a.Now.Date.AddDays(1) : w == "amanha" || w.StartsWith("depois") ? from.AddDays(1) : w == "mes" ? a.Now.AddDays(31) : w.EndsWith("vem") || w.StartsWith("proxima") ? from.AddDays(7) : a.Now.Date.AddDays(7);
                Func<string> say = delegate { return Agenda.Say(Agenda.Between(a.Read == null ? d : a.Read(), from, to), a.Now, Lang.T("Nada marcado ") + (w == "" ? Lang.T("nos próximos 7 dias") : w == "amanha" ? Lang.T("para amanhã") : w == "hoje" ? Lang.T("para hoje") : Lang.T("nesse período")) + "."); }; return string.IsNullOrEmpty(d.Setup.Calendar) || a.Read == null ? new Reply(say()) : Slow(Lang.T("Olhando a agenda…"), say);
            }
            string s = After(text, "(?:pode )?(?:marca|marque|marcar|agenda|agende|agendar)(?: na agenda| pra mim)?(?: um| uma| o| a)?"); if (string.IsNullOrEmpty(s) || Regex.IsMatch(all, " (?:timers?|temporizador|cronometro|alarmes?|despertador|contagem) ")) return null; List<Word> t = Talk.Read(s); bool timed; DateTime? due = Clock.Take(t, a.Now, out timed); string title = Talk.Join(t, 0, t.Count).Trim(' ', ','); if (due == null && Clock.Parse(text) != null || title == "") return null; if (due == null) return new Reply(Lang.T("Para quando? Escreva tudo junto: marca ") + Talk.Lower(title) + Lang.T(" sexta às 15h.")); return new Reply(Agenda.Add(d, title, due.Value, timed, 60, null, a.Now));
        }

        // ---- the day, told by the AI when there is one
        /// The ways of asking for it. With other words around, only what is of the day counts: "me dá um resumo" is of what was being talked about.
        static readonly Regex Dawn = new Regex("^ (?:(?:oi|ei|opa|por favor|box box|entao|agora) )*(?:bom dia|meu resumo|resumo|me atualiza|briefing|(?:(?:me|voce|vc|pode|poderia|consegue|quero|queria|preciso|gostaria de|da|dar|de|passa|passar|manda|mandar|mostra|mostrar|faz|fazer|monta|montar|conta|contar|diz|dizer|fala|falar|ver|le|ler|traz|qual e|cade) )*(?:o |um |meu )*resum(?:o|inho) (?:da manha|do dia|do meu dia|de hoje|da tarde|da noite|diario|matinal)(?: (?:de agora|de hoje|agora|por favor|pra mim|para mim|ai))*|(?:o que|oq) (?:e que )?(?:eu )?(?:tenho|tem) (?:(?:pra|para) )?(?:fazer |mim )?hoje|como (?:esta|ta|vai ser|e) (?:o )?meu dia(?: hoje)?) $");
        /// The day, at once: it is all here already. The mail and the weather have a few seconds, and so has the AI, which only makes the text better and only when it is ready and fast.
        static Reply Today_(Diary d, Around a)
        {
            bool post = a.Mail == null && Letters.On, sky = !string.IsNullOrEmpty(d.City), mind = Ai.Ready && d.Setup.Mode != "saver" && Fluent.Swift(); if (a.Read == null || !post && !sky && !mind && string.IsNullOrEmpty(d.Setup.Calendar)) return new Reply(Summary(d, a)); string city = d.City; DateTime now = a.Now;
            return Slow(Lang.T("Montando seu resumo…"), delegate
            {
                Soon mail = post ? Soon.Begin(delegate { return Letters.Today(now); }) : null, air = sky ? Soon.Begin(delegate { return Web.Weather(city, false); }) : null; if (post) a.Mail = delegate { return mail.Within(2500); }; bool late = false; Soon told = mind ? Soon.Begin(delegate { return Brief(a, delegate { return Volatile.Read(ref late); }); }) : null, own = Soon.Begin(delegate { return Summary(a.Read(), a); });
                string plain = own.Within(4000); if (plain == null) { Diary bare = Diary.Parse(a.Read().Json()); bare.Setup.Calendar = null; plain = Summary(bare, a); } /* the agenda of the internet did not come: the rest does not wait for it */ string best = told == null ? null : told.Within(5000); Volatile.Write(ref late, true); if (best != null && best != "") return best; string out_ = air == null ? null : air.Within(3000); return out_ != null && out_.Contains("°") ? plain + "\n• " + out_ : plain;
            });
        }
        static readonly Regex Shell = new Regex(@"^\s*(?:(?:oi|ei|opa|por favor|pfv|box box|ent[aã]o|agora)[, ]+)*(?:(?:voc[eê]\s+|vc\s+)?(?:pode|consegue|quero|queria|preciso)\s+)?(?:me\s+)?(?:d[aá]|dar|diz|dizer|diga|fala|falar|fale|mostra|mostre|mostrar|ver|passa|l[eê]|leia|ler|conta|qual\s+[eé]|quais\s+s[aã]o|como\s+(?:est[aá]|t[aá]))\s+(?:(?:a[ií]|pra\s+mim|para\s+mim)\s+)?(?:(?:a|o|as|os)\s+)?(?=\S)", RegexOptions.IgnoreCase), Kept_ = new Regex(@"^(?:(?:minha|minhas|meu|meus) )?(?:agenda|compromissos|lista de compras|tarefas|lembretes|alarmes|anotacoes|notas|gastos|previsao|clima)\b");
        /// "me mostra a minha agenda de amanhã": what the program itself keeps is asked for in many ways, and none of them needs an AI. Only what is read: nothing is done from here.
        internal static Reply Bared(string text, Diary d, Around a) { Match m = Shell.Match(text ?? ""); if (!m.Success) return null; string core = text.Substring(m.Length); core = Regex.Replace(core, @"\s*(?:por favor|pfv|agora|pra mim|para mim)\s*[.!?]*\s*$", "", RegexOptions.IgnoreCase); if (core == text || core.IndexOf(':') >= 0 || Talk.Words(core).Count > 7 || !Kept_.IsMatch(Talk.Plain(core))) return null; Reply r = Rules(core, d, a); return r == null || r.Act != null || r.Change != null || r.Command > 0 ? null : r; }
        public static string Brief(Around a) { return Brief(a, null); }
        /// late: nobody waits for it any more, and then it marks nothing.
        static string Brief(Around a, Func<bool> late)
        {
            Diary d = a.Read(); if (a.Mail == null) a.Mail = delegate { return Letters.Today(a.Now); }; string plain = Summary(d, a); if (!Ai.Ready || d.Setup.Mode == "saver" || Fluent.Alone() != null) return plain; try
            {
                Converter<Event, string> line = delegate(Event e) { return Agenda.Line(e, a.Now); }; string news = string.IsNullOrEmpty(d.City) ? "" : Web.Weather(d.City, false); try { List<string[]> from; news += " " + Ai.Search("As três principais notícias do Brasil hoje, em uma frase cada", a.Now, out from); } catch (AiError) { }
                List<KeyValuePair<DateTime, string>> warn; string s = Ai.Morning(d, Agenda.Between(d, a.Now, a.Now.Date.AddDays(1)).ConvertAll<string>(line), Agenda.Between(d, a.Now.Date.AddDays(1), a.Now.Date.AddDays(2)).ConvertAll<string>(line), news.Trim(), plain, a.Now, out warn); if (late != null && late()) return null; if (Dross.Of(s, plain + "\n" + news, null) != Dross.None) return plain; if (warn.Count > 0 && a.Edit != null) a.Edit(delegate(Diary x) { foreach (KeyValuePair<DateTime, string> w in warn) if (!x.Alarms.Exists(delegate(Alarm y) { return y.At == Store.Stamp(w.Key) || Recall.Alike(y.Text, w.Value) > .6; })) x.Ring("reminder", w.Value.TrimEnd('.'), w.Key); }); return s;
            }
            catch (AiError) { return plain; }
        }
        /// Everything being measured, for the AI. Only what is known.
        public static string State(Around a)
        {
            Stats s = a.Stats; StringBuilder b = new StringBuilder(Computer(" status ", a).Text); if (s.Game != null && !string.IsNullOrEmpty(s.Say)) b.Append(Lang.T("\nO que segura o jogo: ") + s.Say + ". " + s.SayMore); if (s.Game != null && s.Low > 0) b.Append(Lang.T("\n1% mais lentos: ") + N(s.Low, "0") + " FPS."); foreach (string q in new string[] { " quanto ram livre ", " bateria ", " ventoinhas ", " quedas " }) { Reply r = Computer(q, a); if (r != null) b.Append("\n" + r.Text); } Config c = a.Config; b.Append("\nOverlay " + (c.Overlay > 0 ? Lang.T("ligado") : Lang.T("desligado")) + Lang.T(", luz do teclado ") + (c.On ? Lang.T("ligada") : Lang.T("apagada")) + Lang.T(", modo estabilidade ") + (c.Steady ? Lang.T("ligado") : Lang.T("desligado")) + "."); return b.ToString();
        }

        /// Anything else, when the user has a key.
        static Reply Free(string text, Diary d, Around a)
        {
            if (!Ai.Ready || a.Read == null) return null; if (d.Stove != null && Regex.IsMatch(Talk.Plain(text), @"^(?:posso|como|quanto|quantos|qual|o que|precisa|da pra|tem que|por que|porque|e se|que)\b")) { Recipe r = Cook.Now(d); if (r != null) { int step = d.Stove.Step; return Slow(Lang.T("Um instante…"), delegate { return Ai.CookHelp(r, step, text); }); } }
            string heard = a.Heard != null && d.Setup.Heard ? a.Heard(120) : null; return Slow(Lang.T("Pensando…"), delegate { return Ai.Ask(text, a.Read(), heard, a, a.Step); });
        }
    }
}
