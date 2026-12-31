using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Keys, tokens, passwords and codes inside a text, in one place for everybody: what is written to the disk, what goes to a log, what leaves for an AI and what is lent to another program.
    /// It knows them by how they begin, by the word in front of them and by looking like nothing a person writes. No filter gets everything right: a password that is a common word, said without the word password near it, goes by.
    static class Secrets
    {
        internal const string Dots = "••••"; const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Pem = new Regex(@"(?<s>-----BEGIN [A-Z ]*PRIVATE KEY.*?(?:-----END [A-Z ]*PRIVATE KEY[A-Z ]*-----|\z))", RegexOptions.Singleline), Door = new Regex(@"\w://[^\s:/@]*:(?<s>[^\s@/]+)@"), Bearer = new Regex(@"\b(?:Bearer|Basic)\s+(?=\S*\d|\S{20})(?<s>[\w.~+/=-]{8,})", Any), Flag = new Regex(@"--?(?:password|passwd|token|api-?key|secret|senha)[ =]+(?<s>\S+)", Any),
            Made = new Regex(@"\b(?<s>(?:sk|pk|rk)[-_](?=[\w-]*[\dA-Z])[\w-]{12,}|(?:gh[pousr]_|github_pat_|glpat-|xox[a-z]-|xapp-|hf_|gsk_|xai-|pplx-|r8_|npm_|pypi-|shpat_|dop_v1_|dckr_pat_|whsec_|lin_api_|ntn_|sntrys_|ATATT3|AIza|AQ\.|ya29\.|AKIA|ASIA|SG\.|AGE-SECRET-KEY-)[\w.-]{10,}|eyJ[\w-]{8,}\.[\w.-]{8,}|\d{8,10}:[\w-]{30,}|[MNO][\w-]{22,27}\.[\w-]{6}\.[\w-]{25,45}|otpauth://\S+)"), Rough = new Regex(@"\b(?<s>(?:sk|pk|rk)[-_][\w-]{12,})");
        const string Kinds = @"(?:c[oó]digo (?:d[aeo] )?(?:fam[ií]lia|steam|acesso|verifica[cç][aã]o|confirma[cç][aã]o|seguran[cç]a|autentica[cç][aã]o|ativa[cç][aã]o|recupera[cç][aã]o|login|entrada|desbloqueio|whatsapp|telegram|sms|banco|2fa)|\b(?:family|steam|access|verification|confirmation|security|login|sign-?in|auth(?:entication)?|one[- ]time|unlock|recovery|backup|sms|2fa) code\b|\botp\b|\bpin\b|\bsenha\b|\bpass(?:word|code)\b)", Digits = @"(?:\d{4,8}|\d{3}[ -]\d{3}|\d{4}[ -]\d{4})\b(?![.,]?\d)";
        static readonly Regex[] Codes = { new Regex(Kinds + @"[^\d\n]{0,12}(?<s>" + Digits + ")", Any), new Regex(@"\b(?:c[oó]digo|code)\s*(?:é|eh|is|[:=])\s*(?:[A-Z]-)?(?<s>" + Digits + ")", Any), new Regex(@"(?<![\d.,/-])(?:[A-Z]-)?(?<s>\d{4,8}|\d{3}[ -]\d{3})\s+(?:é|eh|is)\s+(?:o |a |the )?(?:meu |minha |seu |sua |my |your )?(?:[\p{L}]+ ){0,2}(?:c[oó]digo|senha|pin|code|password|passcode)\b", Any), new Regex(@"\b(?:cvv|cvc)\b\D{0,10}(?<s>\d{3,4})\b", Any) },
            Lettered = { new Regex(Kinds + @"\s*(?:é|eh|is|[:=])?\s*(?<s>(?-i:(?=[A-Z0-9]*[A-Z])(?=[A-Z0-9]*\d)[A-Z0-9]{5,10}))\b", Any) };
        static readonly Regex Named = new Regex(@"(?<!\p{L})(?<w>senha|password|passwd|passphrase|passcode|pwd|pin|segredo|secret|token|api[_ -]?key|access[_ -]?key|private[_ -]?key|client[_ -]?secret|chave|credential|credencial|cookie)(?<of>[\w-]*(?: [\w.-]+){0,4}?)[\\""'“”]{0,3}\s*(?<c>[:=]|(?:é|eh|is|era|was)\b)\s*[\\""'“]{0,3}(?<s>[^\s""'”,;|]{3,})(?=(?<rest>[^\n]*))", Any), Next = new Regex(@"(?<!\p{L})(?:senha|password|passcode|token)\s+(?:(?:d[aeo]s?|of|for|the) [\w.-]+ )?(?<s>(?=[^\s]*\d)(?=[^\s]*\p{L})[^\s""'”,;:]{6,})", Any);
        static readonly Regex Known = new Regex(@"(?:senha|password|passwd|passphrase|pwd|secret|segredo|token|api[_ -]?key|access[_ -]?key|private[_ -]?key|chave|credential|cookie)[\w-]*\\*[""']?\s*(?:[:=]|é\b|is\b)\s*(?<s>\\*""[^""\n]{3,}""|'[^'\n]{3,}'|[^\s""',;]{3,})", Any), Card = new Regex(@"(?<![\d.,\[-])(?<s>[3-6]\d{12,18}|[4-6]\d{3}(?<g>[ -])\d{4}\k<g>\d{4}\k<g>\d{4}|3\d{3}[ -]\d{6}[ -]\d{5})(?![\d-]|[ .,]\d)"), Odd = new Regex(@"(?<s>[A-Za-z0-9+_=-]{32,})");
        /// After "a senha é", a word that speaks of the password and is not one.
        static readonly Regex About = new Regex(@"^(?:obrigat|fort|frac|curt|long|grand|pequen|errad|cert[ao]|incorret|corret|inv[aá]lid|v[aá]lid|diferent|igual|mesm|nov[ao]|antig|velh|necess|importan|f[aá]ci|dif[ií]ci|segur|insegur|padr|vazi|expir|venc|secret|privad|p[uú]blic|pesso|tempor|aquel|ess[ae]|est[ae]|iss|ist|uma?\b|n[aã]o|sim\b|qua[ln]|onde|como|que\b|sua|seu|minha|meu|pedid|exigid|guardad|salv|cifrad|digit|escrit|vej|ver\b|mud|troc|usad|compart|apen|s[oó]\b|muito|bem\b|simples|alguma|nenhum|wrong|right|correct|incorrect|invalid|valid|requir|weak|strong|too\b|not\b|same|differ|new\b|old\b|empty|expir|miss|need|here|there|case|your|my\b|the\b|used|safe|saved|stored|easy|hard|long|short|very|really|null|true|false|none|undefined|string)", Any), Holder = new Regex(@"^(?:https?:|\$|%|<|\{|\(|\*|•|\[)", Any), Product = new Regex(@"^(?:windows|win|android|ios|office|ps|xbox|wifi|v|h|mp|usb|ipv|web)[\d.]+\w?$", Any);

        static bool Strong(string v) { bool digit = false, letter = false, sign = false, turn = false; for (int i = 0; i < v.Length; i++) { char c = v[i]; digit |= char.IsDigit(c); letter |= char.IsLetter(c); sign |= i > 0 && i < v.Length - 1 && "@#$%&*!?+=~^_".IndexOf(c) >= 0; turn |= i > 0 && char.IsUpper(c) && char.IsLower(v[i - 1]); } return v.Length >= 5 && letter && (digit || sign || turn) && !Product.IsMatch(v); }
        static bool Luhn(string s) { int n = 0, sum = 0; for (int i = s.Length - 1; i >= 0; i--) { if (!char.IsDigit(s[i])) continue; int d = s[i] - '0'; if (n++ % 2 == 1) { d *= 2; if (d > 9) d -= 9; } sum += d; } return n >= 14 && n <= 19 && sum % 10 == 0; }
        /// One long piece without a break, with capitals, small letters and numbers in it. A name of a file with dashes is not that.
        static bool Random_(string s) { foreach (string p in s.Split('-', '_', '=', '+')) if (p.Length >= 20 && Regex.IsMatch(p, "[a-z]") && Regex.IsMatch(p, "[A-Z]") && Regex.IsMatch(p, @"\d.*\D.*\d")) return true; return false; }
        static bool Taken(string v) { return v.StartsWith("••") || v.StartsWith("[segredo-"); }
        static string Swap(string s, Regex r, Func<Match, string> what, Func<string, string> put)
        {
            return r.Replace(s, delegate(Match m) { Group g = m.Groups["s"]; string v = what == null ? g.Value : what(m); if (string.IsNullOrEmpty(v) || Taken(v)) return m.Value; int at = g.Index - m.Index; return m.Value.Substring(0, at) + put(v) + m.Value.Substring(at + v.Length); });
        }
        /// "mudei a senha em 2025": a year, and not the password.
        static bool Year(string v, string before) { return Regex.IsMatch(v, "^(?:19|20)\\d\\d$") && Regex.IsMatch(before, @"\b(?:em|in|de|desde|since|at[eé]|ano|of)\s*$", RegexOptions.IgnoreCase); }
        /// "senha errada: nega", "wrong password: refuses": it says what happens then, and not which one it is. One with a number or a sign in it is still covered.
        static readonly Regex Judged = new Regex(@"^ (?:errad|incorret|inv[aá]lid|expirad|vencid|esquecid|perdid|wrong|incorrect|invalid|expired|forgotten|lost)", Any), Judge = new Regex(@"\b(?:wrong|incorrect|invalid|expired|forgotten|lost|bad)\s+$", Any);
        static string Tidy(string v) { return v.TrimEnd('.', '!', '?', ')', ']', '}', '”', '"', '\'', '\\'); }
        /// More words that speak of the password, for when the sentence has nothing else that says it is one.
        static readonly Regex Told = new Regex(@"^(?:(?:mais|menos|t[aã]o|bem|meio|quase|sempre|nunca|ainda|j[aá]|toda|todo|tudo|algo|coisa|boa|bom|ruim|p[eé]ssim|[oó]tim|horr[ií]v|perfeit|legal|chat|estranh|esquisit|confus|b[aá]sic|complex|complicad|tranquil|gen[eé]ric|[oó]bvi|in[uú]til|opcional|aleat[oó]ri|num[eé]ric|alfanum|[uú]nic|individual|coletiv|geral|comum|provis[oó]ri|definitiv|permanente|atual|anterior|pr[oó]xim|[uú]ltim|primeir|segund|outr|minh|noss|dele|dela|deles|delas|del[ae]s|voc[eê]|ele|ela|tua|teu|particular|desnecess|indispens|essencial|fundamental|obsolet|suficiente|insuficiente|excelente|sens[ií]v|mai[uú]scul|min[uú]scul|sorte|problema|assunto|parte|motivo|chave|dado|tipo|melhor|pior|maior|menor|igualzinh|pra|para|por|de|do|da|no|na|em|com|sem|se|e|ou|mas|porque|quando|good|bad|great|fine|okay|ok|obvious|optional|random|numeric|unique|shared|common|default|simple|complex|basic|ready|useless|current|previous|next|last|first|other|another|better|worse|longer|shorter|stronger|weaker|only|always|never|already|still|just|in|on|for|with|without|to|at|and|or|but|if|when|because|what|where|who|how|why|which|this|that|these|those|his|her|their|our|mine|yours|enough|hidden|kept|shown|sent|gone|lost|written|stolen|broken|known|set|given|taken|blank|empty|safe|case-sensitive|a|an|no|now|then|also|all|some|any|one|something|nothing)$|\p{L}{2,}(?:[ai]d[ao]s?|[áaií]vel|[áaií]veis|mente|ed|ing|able|ible)$|(?:p[eé]ssim|[oó]tim|perfeit|chat|estranh|esquisit|confus|b[aá]sic|complicad|tranquil|gen[eé]ric|[oó]bvi|aleat[oó]ri|num[eé]ric|alfanum|[uú]nic|coletiv|provis[oó]ri|definitiv|desnecess|obsolet|mai[uú]scul|min[uú]scul|[uú]ltim|primeir|pr[oó]xim|outr|noss|minh|horr[ií]v|sens[ií]v|indispens|problem[aá]tic|priv|fr[aá]g|dif|f[aá]c)\p{L}*$)", Any);
        static string Worth(string text, Match m)
        {
            string v = Tidy(m.Groups["s"].Value), w = m.Groups["w"].Value.ToLowerInvariant(), rest = m.Groups["rest"].Value.Trim(); bool pass = Regex.IsMatch(w, "^(?:senha|pass|pwd|pin)"), sign = m.Groups["c"].Value == ":" || m.Groups["c"].Value == "="; if (v.Length < 3 || Holder.IsMatch(v)) return null; if (!pass) return Strong(v) && v.Length >= 8 ? v : null;
            if (Strong(v)) return v; if (About.IsMatch(v)) return null; if (Regex.IsMatch(v, @"^\d{4,12}$") && !Year(v, m.Groups["of"].Value)) return v; if (Judged.IsMatch(m.Groups["of"].Value) || Judge.IsMatch(text.Substring(0, m.Index))) return null; bool mine = sign || Regex.IsMatch(text.Substring(0, m.Index), @"\b(?:minha|nossa|my|our)\s+$", RegexOptions.IgnoreCase); if (!mine && Regex.IsMatch(m.Groups["c"].Value, "^(?:é|eh|is|era|was)$", Any)) { string near = rest.TrimStart('”', '"', '\''); int q = m.Groups["s"].Index - m.Index - 1; bool quoted = q >= 0 && "\"'“".IndexOf(m.Value[q]) >= 0; /* "a senha é girafa, e abre o site": the sentence itself says that what comes is the password, and the word does not describe one */ mine = quoted || !Told.IsMatch(v) && (near == "" || ".,;!)".IndexOf(near[0]) >= 0 || Regex.IsMatch(near, @"^(?:e|and|then|a[ií]|agora|depois)\b", Any)) && !Asked(text, m.Index); }
            return mine && Regex.IsMatch(v, @"^\p{L}{4,}$") && (rest == "" || ".,;!)”\"'".IndexOf(rest[0]) >= 0 || Regex.IsMatch(rest, @"^(?:e|and|then|a[ií]|agora|depois)\b", Any)) ? v : null;
        }
        /// "qual a senha é…", "se a senha é…", "quando a senha é…": nothing is being told.
        static bool Asked(string text, int at) { return Regex.IsMatch(text.Substring(0, at), @"\b(?:qual|quais|que|se|quando|como|onde|why|if|when|what|which|whether)\s+(?:a|o|the|sua|your)?\s*$", Any); }
        /// Every secret of the text goes through put, and what it gives back takes the place. wide: it would rather hide too much, for what goes out without the person looking.
        internal static string Each(string s, bool wide, Func<string, string> put)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 4) return s; s = Known_(s, put); if (wide) { s = Swap(s, Rough, null, put); s = Swap(s, Known, null, put); s = Swap(s, Odd, delegate(Match m) { string v = m.Value; return Regex.IsMatch(v, "[a-z]") && Regex.IsMatch(v, "[A-Z]") && Regex.IsMatch(v, @"\d") || Regex.IsMatch(v, "^[0-9a-fA-F]{40,}$") ? v : null; }, put); }
            else { string t = s; s = Swap(s, Named, delegate(Match m) { return Worth(t, m); }, put); s = Swap(s, Next, delegate(Match m) { string v = Tidy(m.Groups["s"].Value); return v.Length >= 6 && Strong(v) && !About.IsMatch(v) ? v : null; }, put); string u = s; s = Swap(s, Odd, delegate(Match m) { return Random_(m.Value) && !Inside(u, m.Index) ? m.Value : null; }, put); }
            foreach (Regex r in Codes) s = Swap(s, r, delegate(Match m) { Group g = m.Groups["s"]; return Year(g.Value, m.Value.Substring(0, g.Index - m.Index)) ? null : g.Value; }, put); foreach (Regex r in Lettered) s = Swap(s, r, null, put); return Swap(s, Card, delegate(Match m) { return Luhn(m.Value) ? m.Value : null; }, put);
        }
        static string Known_(string s, Func<string, string> put) { foreach (Regex r in new Regex[] { Pem, Door, Bearer, Made, Flag }) s = Swap(s, r, null, put); return s; }
        /// In the middle of an address: the long name of a document there is what the person asked to open.
        static bool Inside(string s, int at) { int i = at; while (i > 0 && !char.IsWhiteSpace(s[i - 1])) i--; return s.IndexOf("://", i, at - i, StringComparison.Ordinal) >= 0; }
        static readonly Func<string, string> dots = delegate { return Dots; };
        /// For what is kept.
        internal static string Cover(string s) { if (string.IsNullOrEmpty(s)) return s; if (s == asked) return given; string r = Each(s, false, dots); asked = s; given = r; return r; } [ThreadStatic] static string asked, given; /* the screen asks for the same sentence many times */
        /// For what leaves this computer without the person looking.
        internal static string Wide(string s) { return Each(s, true, dots); }
        /// Only what the services make: for words of the program itself, that may be the very password the person asked for.
        internal static string Keys(string s) { return string.IsNullOrEmpty(s) ? s : Known_(s, dots); }

        /// What went wrong, for a log. The reader of JSON puts the whole file in its message, and with it a conversation would go to a log in plain words.
        internal static string Fault(Exception e)
        {
            string s = e == null ? "" : e.ToString(); for (Exception x = e; x != null; x = x.InnerException) { string m = x.Message ?? ""; int i = m.IndexOf(':'); if (i > 0 && (x is ArgumentException || x is InvalidOperationException) && (x.StackTrace ?? "").Contains("JavaScript")) s = s.Replace(m, m.Substring(0, i) + "…"); }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); if (home.Length > 3) s = Regex.Replace(s, Regex.Escape(home), "%USERPROFILE%", RegexOptions.IgnoreCase); s = Wide(s); return s.Length > 20000 ? s.Substring(0, 20000) + "…" : s;
        }
    }

    /// What an AI on the internet sees in the place of each secret. It works with the name, and here the name becomes the secret again: the code that has to be typed is typed, and never left this computer. One for each request.
    sealed class Alias
    {
        readonly List<string> all = new List<string>(); internal int Count { get { return all.Count; } } static string Name(int i) { return "[segredo-" + (i + 1) + "]"; }
        string Put(string v) { int i = all.IndexOf(v); if (i < 0) { i = all.Count; all.Add(v); } return Name(i); }
        internal string Out(string s) { return Again(Secrets.Each(s, false, Put)); }
        /// The same value said again in another place, without the word that gave it away.
        internal string Again(string s) { if (string.IsNullOrEmpty(s)) return s; for (int i = 0; i < all.Count; i++) if (all[i].Length >= 4 && s.IndexOf(all[i], StringComparison.Ordinal) >= 0) { string n = Name(i); s = Regex.Replace(s, @"(?<![\p{L}\p{N}]|\d[.,/:-])" + Regex.Escape(all[i]) + @"(?![\p{L}\p{N}]|[.,/:-]\d)", delegate { return n; }); } return s; }
        internal string In(string s) { if (all.Count == 0 || string.IsNullOrEmpty(s)) return s; string b = s.TrimStart(); bool json = b.StartsWith("{") || Regex.IsMatch(b, @"^\[\s*[\[{""]"); /* an answer in JSON is still words here, and the value has to fit in it */ return Regex.Replace(s, @"\[?\bsegredo[-_ ]?(\d{1,3})\b\]?", delegate(Match m) { int i; return int.TryParse(m.Groups[1].Value, out i) && i > 0 && i <= all.Count && (m.Value[0] == '[' || m.Value.Contains("-")) ? json ? Inner_(all[i - 1]) : all[i - 1] : m.Value; }, RegexOptions.IgnoreCase); }
        static string Inner_(string v) { string q = Ai.Js().Serialize(v); return q.Substring(1, q.Length - 2); }
        /// What is not made of words: pictures, sounds, and the notes of the service itself, that come back to it as they were.
        static bool Skip(string key) { return key == "data" || key == "signature" || key == "thought_signature" || key == "encrypted_content" || key == "url" || key == "mime_type" || key == "id" || key == "call_id" || key == "type" || key == "name"; }
        object Walk(object o, Func<string, string> f)
        {
            string s = o as string; if (s != null) return f(s); Dictionary<string, object> d = o as Dictionary<string, object>; if (d != null) { Dictionary<string, object> r = new Dictionary<string, object>(); foreach (KeyValuePair<string, object> x in d) r[x.Key] = Skip(x.Key) ? x.Value : Walk(x.Value, f); return r; }
            List<object> l = o as List<object>; if (l != null) return l.ConvertAll<object>(delegate(object x) { return Walk(x, f); }).ToArray(); object[] a = o as object[]; return a == null ? o : Array.ConvertAll<object, object>(a, delegate(object x) { return Walk(x, f); });
        }
        /// Twice: a value that only gives itself away at the end may have been said before.
        internal object Out(object o) { o = Walk(o, Out); return all.Count == 0 ? o : Walk(o, Again); } internal object In(object o) { return all.Count == 0 ? o : Walk(o, In); }
        internal string Rule { get { return all.Count == 0 ? "" : Lang.En ? "\nWhere it says [segredo-1], [segredo-2] and so on, there is a code or a password of the person that stays on this computer. Write that name exactly as it is, with the brackets, wherever the value should go, and never ask for it nor try to guess it." : "\nOnde está escrito [segredo-1], [segredo-2] e assim por diante, há um código ou uma senha da pessoa que não sai deste computador. Escreva esse nome exatamente assim, com os colchetes, onde o valor deveria ir, e nunca peça nem tente adivinhar o que é."; } }
    }
}
