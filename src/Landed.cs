using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the program sees by itself at the end of a task: that a line came to say what was asked, that it is being done again, and which line of a list came last or won.
    /// Each rule answers only when the screen leaves one reading. In any doubt it says null, and the AI goes on deciding.
    internal static class Landed
    {
        static readonly Regex Row_ = new Regex(@"(?m)^\s*(?:\d+ )?texto (.+?)(?:\s*\[[^\]]*\])*\s*$"), Tab_ = new Regex(@"(?m)^\s*(?:\d+ )?aba (.+?) \[selecionad[ao]\]\s*$"), Item_ = new Regex(@"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$");
        static readonly Regex Orders = new Regex(@"\b(?:" + Wits.Light_ + @"|anot(?:a|e|ar)|escrev(?:e|a|er)|avis(?:a|e|ar)|abr(?:e|a|ir)|fech(?:a|e|ar)|apag(?:a|ue|ar)|cri(?:a|e|ar)|compr(?:a|e|ar)|imprim(?:e|a|ir)|envi(?:a|e|ar)|traz|traga|trazer|tir(?:a|e|ar)|set|put|change|make|open|close|add|write|send)\b");
        static readonly string[] Units = { "zero", "um", "dois", "tres", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez" };
        static readonly Regex Small = new Regex("^(?:de|da|do|das|dos|em|na|no|nas|nos|a|o|as|os|e|com|para|pra|por|ao|hoje|agora|the|of|in|at|to|and|is|now|today)$");
        /// The lines of a screen that tell something. Kept from every screen it went through, to know which one is new.
        internal static List<string> Rows(string screen) { List<string> l = new List<string>(); foreach (Match m in Row_.Matches(screen ?? "")) l.Add(m.Groups[1].Value.Trim()); foreach (Match m in Tab_.Matches(screen ?? "")) l.Add(m.Groups[1].Value.Trim()); return l; }
        static string Number(string w) { if (w == "normal" || w == "original" || w == "default" || w == "standard") return "padrao"; int i = w == "uma" ? 1 : w == "duas" ? 2 : Array.IndexOf(Units, w); return i < 0 ? w : i.ToString(); }
        static bool Digits(string w) { return Regex.IsMatch(w, @"^\d+$"); }
        /// What is wanted, without what is refused ("inteira não"), without how it was ("tá em polegada", "de terça pra quinta") and without what goes away ("troca a Ana por Bia").
        internal static string Wanted(string request)
        {
            string t = Regex.Replace(Talk.Plain(request ?? ""), @"\b(um|dois|tres|quatro|cinco|\d+) e meio\b", delegate(Match h) { return Number(h.Groups[1].Value) + ",5"; }); t = Regex.Replace(t, @"(?:^|(?<=[,.;:!]))[^,.;:!]*\bnao (?:quero|queria|precis\w+|gosto|gostei|interessa)\b\s*(?=[,.;:!]|$)", " "); t = Regex.Replace(t, @"(?:^|(?<=[,.;:!]))[^,.;:!]*\bnao\b\s*(?=[,.;:!]|$)", " "); t = Regex.Replace(t, @"\b(?:nao|sem|nunca|em vez d[eoa]|no lugar d[eoa]|menos|exceto|not|without|instead of|except)\b[^,.;:!]*", " ");
            t = Regex.Replace(t, @"\b(?:ta|esta|estao|tava|estava|era|is|was) (?:(?:em|no|na|com|in|on|at) )?[\p{L}\d]+", " "); t = Regex.Replace(t, @"\b(?:de|do|da|from) [\p{L}\d]+ (?=(?:pra|para|pro|to)\b(?! (?:mim|eu|elas?|eles?|a gente|nos|me|us|him|her)\b))", " "); /* "de terça pra quinta", and not "um de meia pra mim" */ return Regex.Replace(t, @"\b(troc\w*|troqu\w*|substitu\w*|replace) (?:(?:o|a|os|as|the) )?[\p{L}\d]+ (?=(?:por|pelo|pela|with|by)\b)", "$1 ");
        }
        /// "Bota em centímetro": "Régua em polegadas" became "Régua em centímetros". The new line, or null. Every word that changed has to be of the request, and every number of the request has to be there.
        internal static string Turned(string request, ICollection<string> was, string screen)
        {
            if (was == null || Runner.Asks(request) || Wits.Asked(request) || Wits.Then(request) != null) return null; string t = Wanted(request); if (Regex.IsMatch(t, @"\b(?:depois|tambem|cada|todos|todas|then|also|each|all|every)\b|\be (?:o|a|os|as|um|uma|pro|pra|no|na)\b") || Orders.Matches(t).Count > 1) return null;
            List<string> ask = Talk.Words(t).ConvertAll<string>(Number), old = new List<string>(); foreach (string w in was) old.AddRange(Talk.Words(w)); foreach (Match m in Regex.Matches((request ?? "").Trim(), @"(?<=[\p{Ll},] )\p{Lu}\p{Ll}{2,}")) if (Talk.Plain(screen).IndexOf(Talk.Plain(m.Value), StringComparison.Ordinal) < 0) return null; /* somebody was named, and is not here */
            foreach (string line in Rows(screen))
            {
                if (was.Contains(line)) continue; List<string> now = Talk.Words(line).ConvertAll<string>(Number); if (ask.Exists(delegate(string w) { return Digits(w) && w != "1" && !now.Contains(w); })) continue;
                if (Whole(line, ask, old)) return line;
                foreach (string before in was)
                {
                    List<string> then = Talk.Words(before).ConvertAll<string>(Number); if (!now.Exists(delegate(string w) { return w.Length > 3 && !Digits(w) && then.Contains(w); })) continue; List<string> fresh = now.FindAll(delegate(string w) { return !then.Contains(w) && !Small.IsMatch(w); }); if (fresh.Count == 0 || !then.Exists(delegate(string w) { return !now.Contains(w); })) continue;
                    if (fresh.Exists(delegate(string w) { return w.Length > 3 || Digits(w); }) && fresh.TrueForAll(delegate(string w) { return ask.Exists(delegate(string x) { return Digits(w) || w.Length < 4 ? x == w : Wits.Twin_(x, w); }); })) return line;
                }
            }
            return null;
        }
        static readonly Regex Cash = new Regex(@"(?:R\$|US\$|\$|€)\s?\d[\d.,]*");
        /// "Racha em três partes iguais", and a line came saying "3 partes de R$ 30,00": every word of it is of the request, and what it costs is only what follows. The number has to be there, or a word more.
        static bool Whole(string line, List<string> ask, List<string> old)
        {
            List<string> l = Talk.Words(Cash.Replace(line, " ")).ConvertAll<string>(Number).FindAll(delegate(string w) { return !Small.IsMatch(w); }); int words = 0, numbers = 0; bool fresh = false; foreach (string w in l) { string k = w; if (!ask.Exists(delegate(string x) { return Digits(k) || k.Length < 4 ? x == k : Wits.Twin_(x, k); })) return false; if (Digits(k)) numbers++; else if (k.Length > 3) words++; if (!old.Contains(k)) fresh = true; } return fresh && words > 0 && words + numbers > 1 && numbers > 0;
        }
        /// "No total, quanto deu o conserto?", with "Mão de obra: R$ 120,00" and "Madeira: R$ 85,00": all of them, when all are money that was charged and nothing on the screen says it by itself.
        internal static string Total(string request, List<object[]> figures)
        {
            if (!Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:no total|ao todo|tudo junto|somando tudo|in total|altogether)\b") || Regex.IsMatch(Talk.Plain(request), @"\b(?:falt\w*|sobr\w+|rest\w+|left|menos|sem|without)\b")) return null; List<object[]> all = figures.FindAll(delegate(object[] o) { return ((string)o[2]).EndsWith("$") || (string)o[2] == "€"; });
            if (all.Count < 2 || all.Count > 8 || all.Exists(delegate(object[] o) { return (string)o[2] != (string)all[0][2] || Regex.IsMatch(Talk.Plain((string)o[0]), @"\b(?:descont\w*|pag[oa]s?|entrada|sinal|saldo|limite|troco|antes|media|cada|parcela|por|orcamento|total|subtotal|credito|devolv\w*|discount|paid|balance|limit|average|each|per|budget)\b"); })) return null; return Wits.Sum("soma", null, all);
        }
        static readonly Regex Seats = new Regex(@"(\d+) (?:lugares|vagas|assentos|cadeiras|pessoas no maximo|seats|spots|places)\b"), Taken = new Regex(@"(\d+) (?:ocupad|inscrit|vendid|reservad|preenchid|confirmad|taken|sold|booked|filled)\w*");
        /// "Ainda cabe mais gente no barco das dez?", with "Barco das 10:00, 12 lugares, 10 ocupados": yes, and how many. The only line that has both and is the one asked about.
        internal static string Room(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!t.Contains("?") || !Regex.IsMatch(t, @"\b(?:cabe|cabem|tem (?:vagas?|lugar(?:es)?)|(?:vagas?|lugar(?:es)?) (?:livres?|sobrando)|(?:esta|ta) (?:cheio|cheia|lotad[oa])|lotou|any (?:seats|room)|is there room|full)\b") || Regex.IsMatch(t, @"\b(?:qual|quais|quant[oa]s?|which|how many)\b")) return null; string one = null; int free = 0, of = 0, rows = 0; List<string> ask = Talk.Words(t).ConvertAll<string>(Number); string hour = Wits.Hour_(request);
            foreach (Match m in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:item|texto) (.+?)(?:\s*\[[^\]]*\])*\s*$")) { string l = m.Groups[1].Value, p = Talk.Plain(l); Match a = Seats.Match(p), b = Taken.Match(p); if (!a.Success || !b.Success) continue; rows++; Match h = Regex.Match(p, @"(?<!\d)(\d{1,2})(?::|h)(\d{2})?(?!\d)"); bool it = h.Success ? ask.Contains(int.Parse(h.Groups[1].Value).ToString()) && (!h.Groups[2].Success || h.Groups[2].Value == "00") || hour != null && Regex.IsMatch(p, hour) : Talk.Words(Regex.Split(l, "[,:]")[0]).Exists(delegate(string w) { return w.Length > 3 && ask.Exists(delegate(string x) { return x == w; }); }); if (!it) continue; if (one != null) return null; one = l; of = int.Parse(a.Groups[1].Value); free = of - int.Parse(b.Groups[1].Value); }
            if (one == null || free < 0) return null; bool full = Regex.IsMatch(t, @"\b(?:cheio|cheia|lotad[oa]|lotou|full)\b"); return (free > 0 != full ? Lang.T("Sim") : Lang.T("Não")) + ". " + one.TrimEnd('.') + ".";
        }
        /// "Em que página fala de vazamento?", and the line says "Instalação, página 5": it is about something else. True when what the question is about is neither in the line nor in the name of the window.
        internal static bool Offtopic(string request, string line, string screen)
        {
            if (!Runner.Asks(request)) return false; Match m = Regex.Match(Talk.Plain(request ?? ""), @"\b(?:fala|falam|trata|tratam|explica|explicam|ensina|talks|tells|explains) (?:mal |bem )?(?:como (?:se |eu )?[a-z]{2,}[aei]r )?(?:(?:de|do|da|dos|das|sobre|about|of|a|o|as|os|the|como) )*([a-z]{4,})"); if (!m.Success) return false; string head = Regex.Match(screen ?? "", @"^Janela: [^\r\n]*").Value; return !Talk.Words((line ?? "") + " " + head).Exists(delegate(string w) { return Wits.Twin_(w, m.Groups[1].Value); });
        }
        static readonly Regex Day_ = new Regex(@"(?<![\d/])(\d{1,2})/(\d{1,2})/(\d{4})(?![\d/])");
        static DateTime? Dated_(string s) { Match m = Day_.Match(s ?? ""); DateTime d; return m.Success && DateTime.TryParseExact(m.Value, "d/M/yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? (DateTime?)d : null; }
        /// "A farinha de milho tá vencida?", with "Farinha de milho, vence em 15/03/2027": the calendar answers, and not a guess. Today is what the screen says it is, or what the clock says. The only line whose whole name was asked about.
        internal static string Stale(string request, string screen, DateTime today)
        {
            string t = Talk.Plain(request ?? ""); if (!t.Contains("?") || Regex.IsMatch(t, @"\b(?:qual|quais|quant[oa]s?|quando|que dia|which|when|how)\b")) return null; bool gone = Regex.IsMatch(t, @"\b(?:vencid[oa]s?|venceu|venceram|expirou|expirad[oa]s?|expired|fora da validade|passou da validade)\b"), good = Regex.IsMatch(t, @"\b(?:(?:na|dentro da) validade|ainda (?:vale|esta valend\w+|ta valend\w+)|still valid)\b"); if (gone == good) return null;
            Match now = Regex.Match(Talk.Plain(screen ?? ""), @"\b(?:hoje|today)(?: e| is)?:? (\d{1,2}/\d{1,2}/\d{4})"); if (now.Success) today = Dated_(now.Groups[1].Value) ?? today; List<string> ask = Talk.Words(t); string one = null; DateTime end = today;
            foreach (Match m in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:item|texto) (.+?)(?:\s*\[[^\]]*\])*\s*$")) { string l = m.Groups[1].Value; DateTime? d = Dated_(l); if (d == null || Day_.Matches(l).Count != 1 || !Regex.IsMatch(Talk.Plain(l), @"\b(?:venc|valid|expir)")) continue; List<string> name = Talk.Words(Regex.Split(l, "[,:;(]")[0]).FindAll(delegate(string w) { return w.Length > 2 && !Small.IsMatch(w) && !Regex.IsMatch(w, "^(?:venc|valid|expir)"); }); if (name.Count == 0 || !name.TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return a == w || Wits.Twin_(a, w); }); })) continue; if (one != null) return null; one = l; end = d.Value; }
            return one == null ? null : (end.Date < today.Date == gone ? Lang.T("Sim") : Lang.T("Não")) + ". " + one.TrimEnd('.') + ".";
        }
        /// "Sopa em vez de macarrão", and the button only takes away, with another one beside it that changes one thing for another. That one, or null.
        internal static string Swap(string request, string label, IEnumerable<string> others)
        {
            if (Regex.IsMatch(Talk.Plain(label ?? "").Trim(), @"^(?:inserir|adicionar|incluir|criar|nov[oa]|insert|add|create|new)\b") && Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:som(?:e|ir) com|acab(?:a|e|ar) com|tir(?:a|e|ar)|remov(?:a|e|er)|apag(?:a|ue|ar)|exclu(?:a|i|ir)|elimin(?:a|e|ar)|get rid of|remove|delete)\b") && !Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:p[oô]e|ponha|bot(?:a|e)|coloc(?:a|que|ar)|inclu\w+|insir\w+|inser\w+|adicion\w+|cri(?:a|e|ar)|nov[oa]s?|add|insert|create|new|put)\b")) { List<string> want = Talk.Words(request); foreach (string o in others) { List<string> w = Talk.Words(o ?? ""); if (w.Count > 1 && Regex.IsMatch(w[0], "^(?:tirar|remover|apagar|excluir|eliminar|deletar|remove|delete|erase)$") && w.Exists(delegate(string x) { return x != w[0] && x.Length > 3 && want.Contains(x); })) return o; } return null; }
            if (!Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:em vez d[eoa]s?|no lugar d[eoa]s?|instead of|rather than|(?:troc|substitu|replac)\w* .+ (?:por|pel[oa]|with|by))\b") || !Regex.IsMatch(Talk.Plain(label ?? "").Trim(), @"^(?:tirar|remover|apagar|excluir|deletar|remove|delete|erase)\b")) return null; foreach (string o in others) if (Regex.IsMatch(Talk.Plain(o ?? "").Trim(), @"^(?:trocar|mudar|substituir|alterar|change|replace|swap)\b")) return o; return null;
        }
        static readonly Regex Kept_ = new Regex(@"\b(?:aplicad|salv[ao]|enviad|guardad|gravad|concluid|atualizad|applied|saved|sent|updated)\w*\b");
        /// "Acaba com essa vibração": "Aplicar" was pressed and a new line says "Alterações aplicadas: vibração desligada". That line, or null when it says that it failed, or that it went the other way.
        internal static string Applied(string request, string pressed, ICollection<string> was, string screen)
        {
            if (pressed == null || was == null || Runner.Asks(request) || Wits.Then(request) != null || !Regex.IsMatch(Talk.Plain(pressed).Trim(), @"^(?:aplicar|salvar|confirmar|concluir|guardar|gravar|enviar|ok|apply|save|confirm|done|send)\b")) return null; List<string> ask = Talk.Words(Wanted(request)).FindAll(delegate(string w) { return w.Length > 4; }); int way = Wits.Toward(request);
            foreach (string line in Rows(screen)) { string p = Talk.Plain(line); if (was.Contains(line) || !Kept_.IsMatch(p) || Regex.IsMatch(p, @"\b(?:nao|sem|erro|falh\w+|not|error|failed)\b") || way > 0 && Regex.IsMatch(p, @"\b(?:deslig|desativ)\w+|\boff\b") || way < 0 && Regex.IsMatch(p, @"\b(?:ligad|ativad)\w*|\bon\b")) continue; if (Talk.Words(line).Exists(delegate(string w) { return w.Length > 4 && !Kept_.IsMatch(w) && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); }); })) return line; } return null;
        }
        /// "Quem vai cantar o solo?", with "Regência: Ana" and "Solo: Helena": the line that has the very name of what was asked. Only one can have it.
        internal static string Role(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"^\W*(?:e )?(?:quem|who)\b") || Regex.IsMatch(t, @"\b(?:nao|not|mais|menos|most|least)\b")) return null; List<string> ask = Talk.Words(t); string one = null; int rows = 0;
            foreach (Match m in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:texto|item) (\p{L}[\p{L} ]{2,30}): (\p{Lu}[\p{L} ]{1,40})\s*$")) { rows++; List<string> l = Talk.Words(m.Groups[1].Value).FindAll(delegate(string w) { return !Small.IsMatch(w); }); if (l.Count == 0 || !l.TrueForAll(delegate(string w) { return ask.Contains(w); })) continue; if (one != null) return null; one = m.Groups[1].Value + ": " + m.Groups[2].Value.Trim(); } return rows < 2 ? null : one;
        }
        /// What the program answers by itself from what is on the screen, before any AI: room, expiry, who does what, the next dose, how many instalments.
        internal static string Sure(string request, string screen) { return Room(request, screen) ?? Stale(request, screen, DateTime.Today) ?? Role(request, screen) ?? Dose(request, screen) ?? Parts(request, screen) ?? Grew(request, screen) ?? Tally(request, screen) ?? Lead(request, screen) ?? Out(request, screen) ?? Rose(request, screen) ?? Stocked(request, screen); }
        /// "Que horas ele toma o xarope de novo?", with "De 6 em 6 horas" and "Última dose: hoje, 08:00": the next one is a sum. null when the screen says it by itself or there is more than one of each.
        internal static string Dose(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""), s = Talk.Plain(screen ?? ""); if (!Regex.IsMatch(t, @"\b(?:que horas|quando|what time|when)\b") || !Regex.IsMatch(t, @"\b(?:de novo|outra vez|proxim[oa]s?|again|next)\b") || Regex.IsMatch(s, @"\b(?:proxim[oa]|next)\b[^\r\n]*\d{1,2}[:h]\d{2}")) return null;
            MatchCollection every = Regex.Matches(s, @"\b(?:de \d{1,2} em|a cada|every) (\d{1,2}) ?(?:h|horas?|hours?)\b"), last = Regex.Matches(s, @"\b(?:ultim[oa]|last)\b[^\r\n\d]*(\d{1,2})[:h](\d{2})\b"); if (every.Count != 1 || last.Count != 1) return null; int n = int.Parse(every[0].Groups[1].Value), h = int.Parse(last[0].Groups[1].Value), m = int.Parse(last[0].Groups[2].Value); if (n < 1 || n > 24 || h > 23 || m > 59) return null; int to = h + n; return (to % 24).ToString("00") + ":" + m.ToString("00") + (to > 23 ? Lang.T(" do dia seguinte") : "") + ".";
        }
        /// "Quantos andares a obra subiu esse ano?", with "Em janeiro: 4 andares" and "Hoje: 11 andares": what is there now less what there was. Only with one line of each, of the same thing.
        internal static string Grew(string request, string screen)
        {
            Match q = Regex.Match(Talk.Plain(request ?? ""), @"\b(?:quant[oa]s?|how (?:many|much)) (?:mais )?([\p{L}]{3,})?.*\b(subiu|cresceu|aumentou|engordou|ganhou|avancou|baixou|caiu|diminuiu|emagreceu|perdeu|grew|gained|rose|lost|dropped)\b"); if (!q.Success) return null; bool less = Regex.IsMatch(q.Groups[2].Value, "^(?:baix|cai|dimin|emag|perd|lost|drop)"); double was = 0, now = 0; string unit = null, last = null, said = null; int olds = 0, news = 0;
            foreach (string line in Rows(screen)) { Match m = Regex.Match(Talk.Plain(line), @"^(.{2,30}?): (\d{1,6}(?:,\d+)?) ?([\p{L}]{1,20})\b"); if (!m.Success) continue; double v = double.Parse(m.Groups[2].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture); if (Regex.IsMatch(m.Groups[1].Value, @"\b(?:hoje|agora|atual|atualmente|now|today|current)\b")) { now = v; last = m.Groups[3].Value; said = Regex.Match(line, @": \d+(?:,\d+)? ?(\p{L}+)").Groups[1].Value; news++; } else if (Regex.IsMatch(m.Groups[1].Value, @"\b(?:antes|inicio|comeco|inicial|ano passado|mes passado|(?:em|no|na|in) (?:janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro)|before|start|initial|last (?:year|month))\b")) { was = v; unit = m.Groups[3].Value; olds++; } }
            if (olds != 1 || news != 1 || !Wits.Twin_(unit, last) && unit != last || (less ? was <= now : now <= was)) return null; string asked = q.Groups[1].Value; if (asked != "" && asked != last && !Wits.Twin_(asked, last) && last.Length > 2) return null; return Math.Abs(now - was).ToString("0.##", Lang.Culture) + " " + said + ".";
        }
        /// "Quando é o próximo eclipse que dá pra ver daqui?", answered with "20/01, não visível daqui" when the next line says "visível daqui": the first one that does not deny it. null: nothing to correct.
        internal static string Denied(string request, string says, string screen)
        {
            if (Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:nao|sem|not|without)\b") || !Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:proxim[oa]|primeir[oa]|next|first)\b.*\b(?:que|com|that|with)\b")) return null; Match m = Regex.Match(Talk.Plain(says ?? ""), @"\bnao ([\p{L}]{4,})\b"); if (!m.Success) return null;
            List<string> rows = Rows(screen); foreach (Match i_ in Item_.Matches(screen ?? "")) rows.Add(i_.Groups[1].Value.Trim()); int at = rows.FindIndex(delegate(string r) { return Talk.Plain(says).Contains(Talk.Plain(Regex.Split(r, ", ")[0])) && Regex.IsMatch(Talk.Plain(r), @"\bnao " + m.Groups[1].Value + @"\b"); }); if (at < 0) return null; for (int i = at + 1; i < rows.Count; i++) { string p = Talk.Plain(rows[i]); if (Regex.IsMatch(p, @"\b" + m.Groups[1].Value + @"\b") && !Regex.IsMatch(p, @"\bnao " + m.Groups[1].Value + @"\b")) return rows[i].TrimEnd('.') + "."; } return null;
        }
        /// "Nesse ônibus tem wifi?", with "Sua passagem: leito, 22:00" and an item "Leito, 22:00": what is asked is about that one, and it opens. Only when one item alone is it.
        static string Own(string request, Sight seen, Predicate<string> past)
        {
            if (!Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:nesse|nessa|neste|nesta|desse|dessa|deste|desta|esse|essa|este|esta|meu|minha|my|this)\b")) return null; Spot one = null; foreach (Spot t in seen.Spots) { Match m = Regex.Match(Talk.Plain(t.Name ?? ""), @"^(?:sua|seu|minha|meu|your|my) [^:]{2,30}: (.{3,})$"); if (t.Kind != "texto" || !m.Success) continue; List<string> is_ = Talk.Words(m.Groups[1].Value); foreach (Spot s in seen.Spots) { if (s.Off || s.Kind != "item") continue; List<string> w = Talk.Words(s.Name ?? ""); if (w.Count == 0 || !w.TrueForAll(delegate(string x) { return is_.Contains(x); })) continue; if (one != null && one != s) return null; one = s; } }
            return one == null || past != null && past(one.Name) ? null : one.Name;
        }
        /// The words that say what is wanted: not the orders, not what was refused, not the small ones.
        internal static List<string> Asked(string request) { return Talk.Words(Wanted(request)).FindAll(delegate(string w) { return w.Length > 3 && !Small.IsMatch(w) && !Orders.IsMatch(w); }); }
        /// "Topa a troca com o Caio, a da Ana eu não quero", with "Ana quer a 45" and "Caio quer a 45": the only item that has what is wanted, and that the title does not have already. null when none or more than one does.
        internal static string Only(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request)) return null; List<string> ask = Asked(request), head = Talk.Words(seen.Title ?? ""); string one = null; foreach (Spot x in seen.Spots) { if (x.Off || x.Kind != "item" || string.IsNullOrEmpty(x.Name) || !Talk.Words(x.Name).Exists(delegate(string w) { return w.Length > 3 && !head.Exists(delegate(string h) { return Wits.Twin_(h, w); }) && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); }); })) continue; if (one != null) return null; one = x.Name; } return one == null || past != null && past(one) ? null : one;
        }
        /// "Quantas colmeias estão vazias?", with "Colmeia A, cheia" and "Colmeia B, vazia": the lines that say so are counted here. Only when every item of the list is one of them and says how it is.
        internal static string Tally(string request, string screen)
        {
            Match q = Regex.Match(Talk.Plain(request ?? ""), @"^\W*(?:quant[oa]s|how many) ([\p{L}]{3,}) (?:ja |ainda |still )?(?:estao|tao|sao|ficaram|continuam|are) (?:de |do |da )?([\p{L}]{4,})\W*$"); if (!q.Success) return null; int n = 0, all = 0; foreach (Match m in Item_.Matches(screen ?? "")) { string l = m.Groups[1].Value; int c = l.LastIndexOf(", ", StringComparison.Ordinal); if (c < 1 || !Talk.Words(l.Substring(0, c)).Exists(delegate(string w) { return Wits.Twin_(w, q.Groups[1].Value); })) return null; List<string> how = Talk.Words(l.Substring(c + 2)); if (how.Count == 0) return null; all++; if (how.Count == 1 && Wits.Twin_(how[0], q.Groups[2].Value)) n++; else if (how.Exists(delegate(string w) { return Wits.Twin_(w, q.Groups[2].Value); })) return null; /* "quase vazia" is for somebody else to judge */ } return all < 2 || n == 0 ? null : n + " " + Regex.Match(request, @"\p{L}+\s+(\p{L}+)").Groups[1].Value + ".";
        }
        /// "Dá pra pagar em 10 vezes?", with "Cartão: em até 12 vezes sem juros": yes, and the line that says it.
        internal static string Parts(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); Match m = Regex.Match(t, @"\b(?:em|in) (\d{1,2}) ?(?:x|vezes|parcelas|installments|payments)\b[^?]*\?"); if (!m.Success) return null; string one = null; int most = 0; foreach (Match r in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:texto|item) (.+?)(?:\s*\[[^\]]*\])*\s*$")) { Match k = Regex.Match(Talk.Plain(r.Groups[1].Value), @"\b(?:ate|up to) (\d{1,2}) ?(?:x|vezes|parcelas|installments|payments)\b"); if (!k.Success) continue; if (one != null) return null; one = r.Groups[1].Value.TrimEnd('.'); most = int.Parse(k.Groups[1].Value); } return one == null ? null : (int.Parse(m.Groups[1].Value) <= most ? Lang.T("Sim") : Lang.T("Não")) + ". " + one + ".";
        }
        /// "Avisa que eu não vou poder ir": "Não vou" was pressed, and now it says "Sua resposta: não vou". The words of the button are of the request, and they became the state. That line, or null.
        internal static string Echo(string request, string pressed, ICollection<string> was, string screen)
        {
            string p = Talk.Plain(pressed ?? "").Trim(); if (was == null || Talk.Words(p).Count < 2 || Runner.Asks(request) || !Wits.Single(request) || !Regex.IsMatch(Talk.Plain(request ?? ""), @"\b" + Regex.Escape(p) + @"\b")) return null; foreach (string line in Rows(screen)) { int c = line.IndexOf(": ", StringComparison.Ordinal); if (c > 0 && !was.Contains(line) && Talk.Plain(line.Substring(c + 2)).Trim().TrimEnd('.') == p) return line; } return null;
        }
        /// "Acrescenta uma linha no fim dessa tabela": "Inserir linha abaixo" was pressed, and a new line says "Linha 6, vazia, no fim da tabela". Three things of the request in one line that was not there, right after the button that speaks of the first. A question, or a button that only opens something, is not a result.
        internal static string Many(string request, string pressed, ICollection<string> was, string screen)
        {
            List<string> name = Talk.Words(pressed ?? ""); if (was == null || name.Count < 2 || !Regex.IsMatch(name[0], "^[a-z]{3,}[aei]r$") || Regex.IsMatch(name[0], "^(?:abrir|ver|mostrar|exibir|editar|buscar|procurar|filtrar|voltar|escolher|selecionar)$") || Runner.Asks(request) || Wits.Asked(request) || !Wits.Single(request) || Regex.IsMatch(Talk.Plain(screen ?? ""), @"(?m)^\s*\d+ botao (?:sim|confirm|cancel|continu|yes|" + name[0].Substring(0, Math.Min(4, name[0].Length)) + ")")) return null;
            List<string> ask = Talk.Words(Wanted(request)).FindAll(delegate(string w) { return w.Length > 2 && !Small.IsMatch(w) && !Orders.IsMatch(w); }); if (!name.Exists(delegate(string w) { return w != name[0] && w.Length > 3 && ask.Contains(w); })) return null; foreach (string line in Rows(screen)) { if (was.Contains(line) || line.Contains("?") || Regex.IsMatch(Talk.Plain(line), @"\b(?:nao|sem|antes|erro|falh\w+|not|error|failed|before)\b")) continue; HashSet<string> same = new HashSet<string>(); foreach (string w in Talk.Words(line)) if (ask.Contains(w)) same.Add(w); if (same.Count > 2) return line; } return null;
        }
        /// "Quem tá na frente?", "qual tá curando há mais tempo?", with "Marina, 47 pontos" in every line: the most or the least of the one thing that all of them count. null in a tie, or when the lines do not count the same thing.
        internal static string Lead(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:qual|que|quem|which|who)\b") || Regex.IsMatch(t, @"\b(?:nao|not|segund[oa]|second|quant[oa]s?)\b")) return null; string unit = null, best = null; double top = 0; bool tie = false, low = Regex.IsMatch(t, @"\b(?:menos|em ultimo|na lanterna|least|fewest)\b"), first = Regex.IsMatch(t, @"\b(?:na frente|na lideranca|liderando|lidera|ganhando|em primeiro|em ultimo|na lanterna|leading|winning)\b"); int n = 0;
            foreach (Match m in Item_.Matches(screen ?? "")) { string line = m.Groups[1].Value; MatchCollection all = Regex.Matches(line, @"\d+(?:,\d+)?"); Match c = Regex.Match(Talk.Plain(line), @", (?:ha )?(\d{1,6}(?:,\d+)?) ([a-z]{3,})\W*$"); if (!c.Success || Regex.Matches(line.Substring(line.LastIndexOf(", ", StringComparison.Ordinal) + 2), @"\d+(?:,\d+)?").Count != 1 || all.Count == 0) return null; string u = c.Groups[2].Value; if (unit != null && !Wits.Twin_(unit, u)) return null; unit = unit ?? u; double v = double.Parse(c.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture); n++; if (best == null || (low ? v < top : v > top)) { best = line; top = v; tie = false; } else if (v == top) tie = true; }
            if (n < 2 || tie) return null; bool time = Regex.IsMatch(unit, "^(?:min(?:uto)?s?|horas?|dias?|semanas?|mes|meses|anos?|days?|hours?|weeks?|months?|years?)$"); Match of = Regex.Match(t, @"\b(?:mais|menos|most|more|least|fewest) ([a-z]{3,})\b"); bool ok = first ? Regex.IsMatch(unit, "^(?:pontos?|pts|vitorias?|gols?|points?|wins?|goals?)$") : of.Success && (time && Regex.IsMatch(of.Groups[1].Value, "^(?:tempo|time)$") || Wits.Twin_(of.Groups[1].Value, unit)); return ok ? best : null;
        }
        /// "Que cor acabou?", with "Azul, 120" and "Verde, 0": the one that has none left, when it is only one.
        internal static string Out(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:qual|que|which|what)\b.*\b(?:acabou|acabaram|zerou|zeraram|esgotou|esgotaram|em falta|ran out)\b") || Regex.IsMatch(t, @"\b(?:nao|not|quase|que (?:horas?|dia))\b")) return null; string one = null; int n = 0; foreach (Match m in Item_.Matches(screen ?? "")) { Match c = Regex.Match(m.Groups[1].Value, @"^(\D+), (\d{1,6})(?: \p{L}+)?$"); if (!c.Success) return null; n++; if (int.Parse(c.Groups[2].Value) != 0) continue; if (one != null) return null; one = c.Groups[1].Value.Trim(); } return n < 2 || one == null ? null : one + ".";
        }
        static readonly string[] Months = { "janeiro", "fevereiro", "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro" };
        /// "Quanto a conta subiu desse mês pro anterior?", with one line for each month: this one less the one before it. The month before is found by its name, and not by its place in the list.
        internal static string Rose(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); Match q = Regex.Match(t, @"\bquanto\b.*\b(subiu|aumentou|encareceu|baixou|caiu|diminuiu)\b"); if (!q.Success || !Regex.IsMatch(t, @"\b(?:d?est[ea]|d?ess[ea]) mes\b.*\b(?:anterior|passado)\b|\bmes (?:passado|anterior)\b") || Regex.IsMatch(t, @"%|\bpor ?cento\b|\bporcentagem\b")) return null; bool less = Regex.IsMatch(q.Groups[1].Value, "^(?:baix|cai|dimin)"); decimal[] cost = new decimal[12]; int[] seen = new int[12]; int now = -1; string coin = null;
            foreach (Match m in Item_.Matches(screen ?? "")) { string p = Talk.Plain(m.Groups[1].Value); int at = Array.FindIndex(Months, delegate(string x) { return Regex.IsMatch(p, "^" + x + @"\b"); }); MatchCollection c = Regex.Matches(m.Groups[1].Value, @"(R\$|US\$|€) ?(\d+(?:\.\d{3})*),(\d{2})\b"); if (at < 0 || c.Count != 1 || coin != null && coin != c[0].Groups[1].Value) return null; coin = c[0].Groups[1].Value; cost[at] = decimal.Parse(c[0].Groups[2].Value.Replace(".", "") + "." + c[0].Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture); seen[at]++; if (Regex.IsMatch(p, @"\b(?:este|esse) mes\b|\bmes atual\b")) { if (now >= 0) return null; now = at; } }
            if (now < 0) return null; int was = (now + 11) % 12; if (seen[now] != 1 || seen[was] != 1) return null; decimal d = less ? cost[was] - cost[now] : cost[now] - cost[was]; return d <= 0 ? null : coin + " " + d.ToString("N2", Lang.Culture) + ".";
        }
        /// "Tem tomada pra carregar o notebook?", with "Tomadas: 8, nas mesas": yes, and the line that says it. What it is for may follow the name of the thing; which kind of it may not, because the line does not tell.
        internal static string Stocked(string request, string screen)
        {
            Match q = Regex.Match(Talk.Plain(request ?? "").Trim(), @"\btem ([a-z]{4,})(?: (?:pra|para) [a-z]+[aei]r\b[^?\d]*)?\s*\?$"); if (!q.Success) return null; string one = null, what = q.Groups[1].Value; foreach (Match r in Regex.Matches(screen ?? "", @"(?m)^\s*\d+ (.+?)(?:\s*\[[^\]]*\])*\s*$")) { string line = Regex.Replace(r.Groups[1].Value, @"^\S+ ", ""); if (!Talk.Words(line).Exists(delegate(string w) { return Wits.Twin_(w, what); })) continue; if (one != null) return null; one = line; } Match c = one == null ? Match.Empty : Regex.Match(Talk.Plain(one), @"^([a-z]+): (\d{1,5})\b(?![.,:/]\d)"); if (!c.Success || !Wits.Twin_(c.Groups[1].Value, what) || Regex.IsMatch(Talk.Plain(one), @"\b(?:nao|sem|quebrad\w+|desligad\w+|ocupad\w+|not|broken)\b")) return null; return (int.Parse(c.Groups[2].Value) > 0 ? Lang.T("Sim") : Lang.T("Não")) + ". " + one.TrimEnd('.') + ".";
        }
        /// "Soma um gol nosso no placar": "Gol nosso" was pressed and "Nosso time 1" is now "Nosso time 2". One count went up by one, it is the one that the button and the request speak of, and nothing else changed: it is done, and pressing anything else would spoil it.
        internal static string Scored(string request, string pressed, string start, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (string.IsNullOrEmpty(start) || Runner.Asks(request) || Wits.Then(request) != null || !Regex.IsMatch(t, @"\b(?:som[ae]|somar|mais um|mais uma|marca|conta|adiciona|acrescenta|aumenta|add|count)\b") || Regex.IsMatch(t, @"\d|\b(?:dois|duas|tres|quatro|cinco|two|three)\b")) return null; Func<string, Dictionary<string, int>> of = delegate(string s) { Dictionary<string, int> d = new Dictionary<string, int>(); foreach (string line in s.Split('\n')) { string row = Regex.Replace(line.Trim(), @"^(?:Janela: (?:\S+\.exe - )?|\d+ texto )", ""); if (row == line.Trim()) continue; foreach (Match m in Regex.Matches(Talk.Plain(row), @"([a-z][a-z ]*[a-z]):? (\d{1,5})\b(?![:/.]\d)")) { string k = m.Groups[1].Value; if (d.ContainsKey(k)) return null; d[k] = int.Parse(m.Groups[2].Value); } } return d; }; Dictionary<string, int> was = of(start), now = of(screen ?? ""); if (was == null || now == null || was.Count == 0 || was.Count != now.Count) return null;
            string up = null; foreach (KeyValuePair<string, int> x in now) { int old; if (!was.TryGetValue(x.Key, out old)) return null; if (old == x.Value) continue; if (x.Value != old + 1 || up != null) return null; up = x.Key; } if (up == null) return null; List<string> ask = Talk.Words(t), name = Talk.Words(pressed ?? ""); return Talk.Words(up).Exists(delegate(string w) { return w.Length > 3 && ask.Contains(w) && name.Contains(w); }) ? Talk.Upper(up) + ": " + now[up] : null;
        }
        /// "Manda servir meu café no quarto", and it went to "Sem café da manhã" with "Servir no quarto" beside it: the option that has two things of the request, when the one it chose has none. What the title already says tells one from the other in nothing. null in any doubt.
        internal static string Choice(string request, string label, Sight seen)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request) || !seen.Spots.Exists(delegate(Spot x) { return x.Kind == "opção" && x.Name == label; })) return null; List<string> ask = Talk.Words(Wanted(request)).FindAll(delegate(string w) { return w.Length > 3 && !Small.IsMatch(w); }), head = Talk.Words(seen.Title ?? ""); Func<string, int> same = delegate(string n) { return Talk.Words(n ?? "").FindAll(delegate(string w) { return w.Length > 3 && !head.Exists(delegate(string h) { return Wits.Twin_(h, w); }) && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); }); }).Count; }; if (same(label) > 0) return null; string one = null; foreach (Spot x in seen.Spots) { if (x.Kind != "opção" || x.Off || x.Name == label || same(x.Name) < 2) continue; if (one != null) return null; one = x.Name; } return one;
        }
        /// "Some com a idade do meu perfil": the box "Mostrar idade" was cleared, and "Salvar perfil" is still there. The button that keeps it, when the box is the one of the request and is now as it was asked for. null when it is not, or when it was already pressed.
        internal static string Ticked(string request, string last, Sight seen, Predicate<string> past)
        {
            string t = Talk.Plain(request ?? ""); if (string.IsNullOrEmpty(last) || seen == null || seen.Shut != null || Runner.Asks(request) || !Wits.Single(request) || Regex.IsMatch(t, @"\b(?:nao|sem|without|don't) (?:\w+ )?(?:salv|grav|aplic|sav|apply)")) return null; List<Spot> l = seen.Spots.FindAll(delegate(Spot x) { return x.Kind == "caixa" && x.Mark != null; }); Spot box = l.Find(delegate(Spot x) { return x.Name == last; }); if (box == null) return null; List<string> ask = Talk.Words(t).FindAll(delegate(string w) { return w.Length > 3; }); Func<string, int> same = delegate(string n) { return Talk.Words(n).FindAll(delegate(string w) { return w.Length > 3 && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); }); }).Count; }; int most = same(last); if (most == 0 || l.Exists(delegate(Spot x) { return x != box && same(x.Name) >= most; })) return null;
            bool away = Regex.IsMatch(t, @"\b(?:some|suma|sumir|escond\w+|tir[ae]|tirar|ocult\w+|deslig\w+|desativ\w+|desmar\w+|hide|remove|disable)\b"), come = Regex.IsMatch(t, @"\b(?:mostr\w+|exib\w+|lig[aou]\w*|ativ\w+|marc\w+|show|enable)\b"), hides = Regex.IsMatch(Talk.Plain(last), @"^(?:ocultar|esconder|nao|hide)\b"); if (away == come) return null; if ((come != hides) == box.Mark.StartsWith("des")) return null; List<Spot> keep = seen.Spots.FindAll(delegate(Spot x) { return x.Kind == "botão" && !x.Off && Regex.IsMatch(Talk.Plain(x.Name).Trim(), @"^(?:salvar|gravar|aplicar|save|apply)(?: [a-z]+){0,2}$"); }); return keep.Count != 1 || past(keep[0].Name) ? null : keep[0].Name;
        }
        /// "Tira a falta da Helena", and the line still says "Helena, falta justificada": what had to go is there, beside the name. That line, or null.
        internal static string Still(string request, string screen)
        {
            if (Runner.Asks(request)) return null; Match m = Regex.Match(Talk.Plain(request ?? ""), @"\b(?:tir(?:a|e|ar)|remov(?:a|e|er)|apag(?:a|ue|ar)|remove|delete|clear) (?:a|o|as|os|the|essa|esse) ([a-z]{4,}) (?:del[ae]|d[aoe]|from|of)\b"); if (!m.Success) return null; List<string> who = new List<string>(); foreach (Match n in Regex.Matches((request ?? "").Trim(), @"(?<=[\p{Ll},.] )\p{Lu}\p{Ll}{2,}")) who.Add(Talk.Plain(n.Value)); if (who.Count != 1) return null;
            foreach (Match r in Item_.Matches(screen ?? "")) { List<string> l = Talk.Words(r.Groups[1].Value); if (l.Contains(who[0]) && l.Contains(m.Groups[1].Value) && l.IndexOf(who[0]) < l.IndexOf(m.Groups[1].Value)) return r.Groups[1].Value.Trim(); } return null;
        }
        /// "Fechei uma aba sem querer": "Reabrir aba fechada" was pressed, and there is a line that was not there, saying "reaberta". What was pressed has to be about what was asked, by two words.
        internal static string Redid(string request, string pressed, ICollection<string> was, string screen)
        {
            if (pressed == null || was == null || Runner.Asks(request) || Wits.Asked(request)) return null; List<string> name = Talk.Words(pressed), ask = Talk.Words(request ?? ""); if (name.Count < 2 || !Regex.IsMatch(name[0], "^[a-z]{4,}[aei]r$")) return null; List<string> about = name.FindAll(delegate(string w) { return w != name[0] && w.Length > 2 && !Small.IsMatch(w) && ask.Exists(delegate(string x) { return x == w || x.Length > 4 && w.Length > 4 && x.Substring(0, 4) == w.Substring(0, 4); }); }); if (about.Count < 2) return null;
            Regex did = new Regex("^" + name[0].Substring(0, 4) + "[a-z]*(?:[aiu]d|rt|st|it)[oa]s?$"); foreach (string line in Rows(screen)) if (!was.Contains(line) && Talk.Words(line).Exists(delegate(string w) { return did.IsMatch(w); })) return line; return null;
        }
        /// "A máquina já lavou tudo, agora é só secar", and the screen says "Lavando": it is doing again what was already done. What it says, or null.
        internal static string Again(string request, string screen)
        {
            Match m = Regex.Match(Talk.Plain(request ?? ""), @"\bja (?:foi |foram )?([a-z]{3,}?)(?:ou|eu|iu|aram|eram|iram|ei|ad[oa]s?|id[oa]s?)\b"); if (!m.Success || m.Groups[1].Value.Length < 3) return null; Match on = Regex.Match(Talk.Plain(screen ?? ""), @"(?m)^(?:janela: |\s*(?:\d+ )?texto )[^\r\n]*?\b(" + Regex.Escape(m.Groups[1].Value) + @"(?:ando|endo|indo))\b"); return on.Success ? "a tela diz “" + on.Groups[1].Value + "”, e isso a pessoa disse que já foi feito: pare e faça o que falta" : null;
        }
        /// "Vai ter intérprete na palestra de abertura?", and the list has "Palestra de abertura, 09:00": the answer is inside. The only one that says two words of the question, and that was not opened yet.
        internal static Spot Inside(string request, Sight seen, Predicate<string> past)
        {
            return seen == null || seen.Shut != null || !Runner.Asks(request) ? null : Named_(request, seen, past);
        }
        /// "Encerra a votação da fachada", in front of a list with "Cor da fachada, aberta" and with no button that does it: it is inside that line. The line, or null.
        internal static string Entry(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null) return null; if (Runner.Asks(request)) return Own(request, seen, past); List<string> all = Talk.Words(request ?? ""); if (seen.Spots.Exists(delegate(Spot x) { if (x.Off || x.Kind != "botão" && x.Kind != "menu") return false; List<string> w = Talk.Words(x.Name ?? ""); return w.Count > 0 && w[0].Length > 3 && all.Exists(delegate(string a) { return a.Length > 3 && a.Substring(0, 4) == w[0].Substring(0, 4); }); })) return null; Spot s = Named_(request, seen, past); return s == null ? null : s.Name;
        }
        static Spot Named_(string request, Sight seen, Predicate<string> past)
        {
            List<string> ask = Talk.Words(request ?? "").FindAll(delegate(string w) { return w.Length > 3; }); Spot best = null; int most = 1; bool tie = false;
            foreach (Spot x in seen.Spots) { if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "item" && x.Kind != "link" && x.Kind != "aba" || past(x.Name)) continue; HashSet<string> same = new HashSet<string>(); foreach (string w in Talk.Words(x.Name)) if (w.Length > 3 && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); })) same.Add(w); if (same.Count < 2 || same.Count < most) continue; tie = same.Count == most && best != null; most = same.Count; best = x; } if (best != null || tie) return tie ? null : best;
            /* "encerra a votação da fachada", with "Cor da fachada, aberta": one word is enough when it is of one item alone, and not of the whole window */ List<string> head = Talk.Words(seen.Title ?? ""); foreach (Spot x in seen.Spots) { if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "item" || !Talk.Words(x.Name).Exists(delegate(string w) { return w.Length > 4 && !Orders.IsMatch(w) && !head.Exists(delegate(string h) { return Wits.Twin_(h, w); }) && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); }); })) continue; if (best != null) return null; best = x; } return best != null && past(best.Name) ? null : best;
        }
        static readonly Regex Day = new Regex(@"(?<![\d/])(\d{1,2})/(\d{1,2})(?:/(\d{4}))?(?![\d/])");
        /// "Qual nasceu por último", "quem ganhou a votação": the row, by its dates or its numbers. Every row has to have one, and only one.
        internal static string First(string request, string says, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:qual|quais|que|quem|which|what|who)\b") || Regex.IsMatch(t, @"\b(?:nao|penultim\w*|segund[oa]|terceir[oa]|proxim[oa]s?|da (?:lista|fila)|not|second|third|next)\b")) return null;
            bool late = Regex.IsMatch(t, @"\bpor ultimo\b|\bultim[oa]\b|\bmais recente\b|\b(?:last|latest|newest)\b"), early = Regex.IsMatch(t, @"\bprimeir[oa]\b|\bmais antig[oa]\b|\b(?:first|oldest|earliest)\b"), won = Regex.IsMatch(t, @"\b(?:ganhou|venceu|vencedor\w*|mais votad[oa]s?|won|winner)\b"), lost = Regex.IsMatch(t, @"\b(?:perdeu|menos votad[oa]s?|lost)\b"); if ((late ? 1 : 0) + (early ? 1 : 0) + (won ? 1 : 0) + (lost ? 1 : 0) != 1) return null;
            string best = null, unit = null, say = Talk.Plain(says ?? ""); double top = 0; bool tie = false, named = false, years = false, bare = false, winter = false, turn = false; int n = 0; foreach (Match m in Item_.Matches(screen ?? ""))
            {
                string l = m.Groups[1].Value, who = Talk.Plain(Regex.Split(l, @"[,:]")[0]).Trim(); double v; if (who.Length > 1 && Regex.IsMatch(say, @"(?<![\p{L}\d])" + Regex.Escape(who) + @"(?![\p{L}\d])")) named = true;
                if (late || early) { MatchCollection d = Day.Matches(l); if (d.Count != 1) return null; int day = int.Parse(d[0].Groups[1].Value), month = int.Parse(d[0].Groups[2].Value); if (month < 1 || month > 12 || day < 1 || day > 31) return null; if (d[0].Groups[3].Success) years = true; else bare = true; if (month > 10) winter = true; if (month < 3) turn = true; v = (d[0].Groups[3].Success ? int.Parse(d[0].Groups[3].Value) * 400 : 0) + month * 32 + day; }
                else { MatchCollection d = Regex.Matches(l, @"(?<![\d.,:/])(\d+(?:\.\d{3})*(?:,\d+)?)(?![\d/:])\s?(%|\p{L}+)?"); if (d.Count != 1) return null; string u = Talk.Plain(d[0].Groups[2].Value).TrimEnd('s'); if (unit != null && unit != u) return null; unit = u; v = double.Parse(d[0].Groups[1].Value.Replace(".", "").Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture); }
                n++; if (best == null || (late || won ? v > top : v < top)) { best = l; top = v; tie = false; } else if (v == top) tie = true;
            }
            if (n < 2 || tie || !named || years && bare || bare && winter && turn) return null; /* without the year, December may be before January or after it */ if ((won || lost) && !Regex.IsMatch(unit ?? "", "^(?:voto|ponto|%|vote|point|pt)$")) return null; /* who won by time is who took less */ return best;
        }
    }
}
