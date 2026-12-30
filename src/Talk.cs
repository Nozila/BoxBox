using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One word of what was said: as it was written and without accents or capitals.
    public struct Word { public string Raw, N, Before; /* Before: what was written between it and the last one */ public Word(string raw) { Raw = raw; N = Talk.Plain(raw); Before = null; } public bool Digit { get { return Raw.Length > 0 && Raw[0] >= '0' && Raw[0] <= '9'; } } }

    /// Understanding everyday Portuguese without any model and without the internet: words, numbers and lists.
    public static class Talk
    {
        public static CultureInfo Br { get { return Lang.Culture; } }
        static readonly Regex Cut = new Regex(@"r\$|\d+(?:[.,]\d+)*|\p{L}+(?:-\p{L}+)*|[+\-*/×÷^()%=,?]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        const string Twin = "\u0430a\u0435e\u043Eo\u0440p\u0441c\u0445x\u0443y\u0456i\u0455s\u0458j\u0501d\u04BBh\u043Ak\u0442t\u043Cm\u03BFo\u03B1a\u03BDv\u03C1p\u03B9i\u03BAk\u03C5u\u0410A\u0412B\u0415E\u041AK\u041CM\u041DH\u041EO\u0420P\u0421C\u0422T\u0425X\u0406I\u0391A\u0392B\u0395E\u0399I\u039AK\u039CM\u039DN\u039FO\u03A1P\u03A4T\u03A7X";
        /// What the eye reads: without the characters nobody sees, with the wide and fancy letters made plain and, in the middle of a word, the letter of another alphabet taken for the one it imitates. A name written to look like another one is that other one.
        internal static string Clear(string s)
        {
            if (string.IsNullOrEmpty(s)) return s; bool odd = false; foreach (char c in s) if (c >= 0x2000 || c == 0xAD || c >= 0x34F && c < 0x530 || c == 0x115F || c == 0x1160 || c == 0x180E) { odd = true; break; } if (!odd) return s;
            StringBuilder b = new StringBuilder(); for (int i = 0; i < s.Length; i++) { char c = s[i]; if (c == 0x3002) { b.Append('.'); continue; } if (c == 0x34F || c == 0x115F || c == 0x1160 || c == 0x180E || c == 0x3164 || c == 0xFFA0 || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format) continue; if (c == 0xD835 && i + 1 < s.Length) { b.Append(Form(s.Substring(i++, 2), NormalizationForm.FormKC)); continue; } if (c >= 0xFF01 && c <= 0xFF61 || c >= 0x24B6 && c <= 0x24E9) { string k = Form(c.ToString(), NormalizationForm.FormKC); b.Append(k == "\u3002" ? "." : k); continue; } b.Append(c); }
            return Regex.Replace(b.ToString(), @"\w+", delegate(Match m) { string w = m.Value; if (!Regex.IsMatch(w, "[A-Za-z]") || !Regex.IsMatch(w, "[\u0370-\u052F]")) return w; StringBuilder o = new StringBuilder(); foreach (char c in w) { int at = -1; for (int i = 0; i < Twin.Length; i += 2) if (Twin[i] == c) at = i; o.Append(at < 0 ? c : Twin[at + 1]); } return o.ToString(); });
        }
        public static string Plain(string s)
        {
            s = Clear(s); StringBuilder b = new StringBuilder(); foreach (char c in Form(s, NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c)); return Form(b.ToString(), NormalizationForm.FormC);
        }
        /// Half an emoji, or a character that does not exist, makes Windows refuse the whole text.
        static string Form(string s, NormalizationForm f) { s = s ?? ""; try { return s.Normalize(f); } catch (ArgumentException) { StringBuilder b = new StringBuilder(); foreach (char c in s) if (!char.IsSurrogate(c) && c < 0xFFF0) b.Append(c); try { return b.ToString().Normalize(f); } catch (ArgumentException) { return ""; } } }
        public static List<Word> Read(string text) { List<Word> l = new List<Word>(); string s = Form(text, NormalizationForm.FormC); int end = 0; foreach (Match m in Cut.Matches(s)) { Word w = new Word(m.Value); w.Before = Regex.Replace(s.Substring(end, m.Index - end), @"\s+", " "); end = m.Index + m.Length; l.Add(w); } return l; }
        /// Only letters and digits, for comparing.
        public static List<string> Words(string text) { List<string> l = new List<string>(); foreach (Match m in Regex.Matches(Plain(text), @"[\p{L}\p{Nd}]+")) l.Add(m.Value); return l; }
        public static string Join(List<Word> t, int from, int to) { StringBuilder b = new StringBuilder(); for (int i = Math.Max(0, from); i < to && i < t.Count; i++) { if (b.Length > 0) b.Append(t[i].Before ?? (t[i].Raw != "," && t[i].Raw != "?" && t[i].Raw != "%" ? " " : "")); b.Append(t[i].Raw); } return b.ToString(); }
        public static string Upper(string s) { return string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0], Br) + s.Substring(1); }
        public static string Lower(string s) { return string.IsNullOrEmpty(s) ? "" : s.Length > 1 && char.IsUpper(s[1]) ? s : char.ToLower(s[0], Br) + s.Substring(1); }
        /// "café, leite e pão".
        public static string List(IList<string> l) { if (l.Count == 0) return ""; if (l.Count == 1) return l[0]; StringBuilder b = new StringBuilder(l[0]); for (int i = 1; i < l.Count; i++) b.Append(i == l.Count - 1 ? Lang.T(" e ") : ", ").Append(l[i]); return b.ToString(); }
        public static bool In(string w, string set) { return (" " + set + " ").Contains(" " + w + " "); }

        public static int Distance(string a, string b)
        {
            int[] p = new int[b.Length + 1]; for (int j = 0; j <= b.Length; j++) p[j] = j;
            for (int i = 1; i <= a.Length; i++) { int[] c = new int[b.Length + 1]; c[0] = i; for (int j = 1; j <= b.Length; j++) c[j] = Math.Min(Math.Min(p[j], c[j - 1]) + 1, p[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)); p = c; } return p[b.Length];
        }

        // ---- numbers
        static readonly Dictionary<string, int[]> Names = MakeNames(); // word -> value and size: 1 unit, 2 ten, 3 hundred, 0 teen
        static Dictionary<string, int[]> MakeNames()
        {
            Dictionary<string, int[]> d = new Dictionary<string, int[]>(); Action<string, int, int, int> add = delegate(string words, int first, int step, int size) { int v = first; foreach (string w in words.Split(' ')) { foreach (string one in w.Split('/')) d[one] = new int[] { v, size }; v += step; } };
            add("zero um/uma dois/duas tres quatro cinco seis sete oito nove", 0, 1, 1); add("dez onze doze treze catorze/quatorze quinze dezesseis/dezeseis dezessete dezoito dezenove", 10, 1, 0);
            add("vinte trinta quarenta cinquenta sessenta setenta oitenta noventa", 20, 10, 2); add("cem/cento duzentos/duzentas trezentos/trezentas quatrocentos/quatrocentas quinhentos/quinhentas seiscentos/seiscentas setecentos/setecentas oitocentos/oitocentas novecentos/novecentas", 100, 100, 3); return d;
        }
        /// "1.500" is fifteen hundred, "2.5" and "1,5" are fractions, "2.500,50" has both.
        public static bool Literal(string s, out decimal v)
        {
            if (Lang.En && Regex.IsMatch(s, @"^\d{1,3}(?:,\d{3})+(?:\.\d+)?$|^\d+\.\d{3}$")) s = s.Replace(",", ""); else if (s.Contains(",")) s = s.Replace(".", "").Replace(',', '.'); else if (Regex.IsMatch(s, @"^\d{1,3}(\.\d{3})+$")) s = s.Replace(".", ""); return decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v);
        }
        static bool And(List<Word> t, int i) { return i < t.Count && t[i].Raw == "e"; }
        /// Reads a number, in digits or in words, that starts at i.
        public static bool Number(List<Word> t, int i, out decimal v, out int next)
        {
            v = 0; next = i; if (i < 0 || i >= t.Count) return false; if (t[i].N == "meia" && i + 1 < t.Count && t[i + 1].N == "duzia") { v = 6; next = i + 2; return true; }
            if (t[i].Digit)
            {
                if (!Literal(t[i].Raw, out v)) return false; next = i + 1;
                if (next < t.Count && t[next].N == "mil") { v *= 1000; next++; } else if (next < t.Count && In(t[next].N, "milhao milhoes")) { v *= 1000000; next++; }
            }
            else
            {
                decimal total = 0, group = 0; int room = 4; bool any = false, thousand = false; int j = i;
                while (j < t.Count)
                {
                    int k = any && And(t, j) ? j + 1 : j; if (k >= t.Count) break; int[] n; string w = t[k].N;
                    if (Names.TryGetValue(w, out n)) { int size = n[1] == 0 ? 2 : n[1]; if (size >= room || any && n[0] == 0) break; group += n[0]; room = n[1] == 0 || n[1] == 1 ? 1 : n[1]; any = true; j = k + 1; continue; }
                    if (w == "mil" && !thousand && k == j) { total += (any && group > 0 ? group : 1) * 1000; group = 0; room = 4; any = thousand = true; j = k + 1; continue; }
                    if (In(w, "milhao milhoes") && any && group > 0 && k == j) { total += group * 1000000; group = 0; room = 4; j = k + 1; continue; } break;
                }
                if (!any) return false; v = total + group; next = j;
            }
            if (And(t, next) && next + 1 < t.Count && In(t[next + 1].N, "meia meio") && v == Math.Floor(v)) { v += .5m; next += 2; }
            else if (next + 1 < t.Count && t[next].N == "virgula")
            {
                int k = next + 1; string zeros = ""; while (k < t.Count && t[k].N == "zero") { zeros += "0"; k++; } decimal f = 0; int after = k; if (k < t.Count && t[k].Digit) { zeros += t[k].Raw; after = k + 1; } else if (Number(t, k, out f, out after)) zeros += f.ToString("0", CultureInfo.InvariantCulture); decimal part;
                if (zeros != "" && decimal.TryParse("0." + zeros, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out part)) { v += part; next = Math.Max(k, after); }
            }
            if (next < t.Count && Talk.In(t[next].N, "duzia duzias")) { v *= 12; next++; } return true;
        }
        public static string Say(decimal v) { return Math.Round(v, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", Br); }
        /// The currency of the region set in Windows when the program is in English; real otherwise.
        static string Sign { get { if (!Lang.En) return "R$ "; string s; try { s = RegionInfo.CurrentRegion.CurrencySymbol; } catch (ArgumentException) { s = "$"; } return s.Length == 1 ? s : s + " "; } }
        /// An amount typed with its sign, "$1,500.00", as the reader of numbers knows it.
        public static string Coin(string s) { return Regex.Replace(s ?? "", @"(?<![\p{L}])[$€£¥]\s*(?=\d)", "R$ "); }
        public static string Money(decimal v) { return (v < 0 ? "-" : "") + Sign + Math.Abs(Math.Round(v, 2, MidpointRounding.AwayFromZero)).ToString("#,##0.00", Br); }
        /// "R$ 35,90", "40 reais", "35 reais e 90 centavos", "2 mil". from and to: where it is.
        public static bool Cash(List<Word> t, out decimal v, out int from, out int to)
        {
            v = 0; from = to = 0; for (int i = 0; i < t.Count; i++)
            {
                bool one = In(t[i].N, "um uma"), said = i + 1 < t.Count && In(t[i + 1].N, "real reais mil"); if (one && !said || !Number(t, i, out v, out to)) continue; from = i;
                if (to < t.Count && In(t[to].N, "real reais conto contos pila pilas")) { to++; decimal c; int n; if (And(t, to) && Number(t, to + 1, out c, out n) && c < 100) { v += c / 100; to = n; if (to < t.Count && In(t[to].N, "centavo centavos")) to++; } }
                if (from > 0 && t[from - 1].N == "r$") from--; return true;
            }
            return false;
        }
    }

    /// Arithmetic as people say it: "15% de 340", "mil menos dez por cento", "3 mil em 12 vezes", "raiz de 144".
    public static class Sums
    {
        struct Part { public char K; public decimal V; public Part(char k, decimal v) { K = k; V = v; } } // n number, + - * / ^, p percent of, d discount, m increase, f times over V, r root, 2 3 powers, ( ), = equals, | anything else
        const string More = "acrescimo aumento juros imposto taxa gorjeta", Less = "desconto descontos";
        static readonly Dictionary<string, int> Shares = new Dictionary<string, int> { { "terco", 3 }, { "tercos", 3 }, { "quarto", 4 }, { "quartos", 4 }, { "quinto", 5 }, { "quintos", 5 }, { "sexto", 6 }, { "oitavo", 8 }, { "decimo", 10 }, { "decimos", 10 } };

        static bool Has(List<Word> t, int i, string n) { return i < t.Count && t[i].N == n; }
        static char Adjust(List<Word> t, int i) { return i >= t.Count ? ' ' : Talk.In(t[i].N, Less) ? 'd' : Talk.In(t[i].N, More) ? 'm' : ' '; }
        static bool Percent(List<Word> t, int i, out int next) { next = i; if (Has(t, i, "%")) { next = i + 1; return true; } if (Has(t, i, "por") && Has(t, i + 1, "cento")) { next = i + 2; return true; } return false; }

        static List<Part> Lower(List<Word> t, out bool money, out bool split)
        {
            List<Part> o = new List<Part>(); money = split = false; int i = 0; while (i < t.Count)
            {
                decimal a, b; int n, m; string w = t[i].N; if (w == "r$" || Talk.In(w, "real reais")) { money = true; i++; continue; }
                if (Talk.In(w, "dobro triplo quadruplo metade")) { o.Add(new Part('n', w == "dobro" ? 2 : w == "triplo" ? 3 : w == "quadruplo" ? 4 : 1)); o.Add(new Part('f', w == "metade" ? 2 : 1)); i++; if (i < t.Count && Talk.In(t[i].N, "de do da")) i++; continue; }
                if (Talk.Number(t, i, out a, out n))
                {
                    int share; if (n < t.Count && Shares.TryGetValue(t[n].N, out share) && Has(t, n + 1, "de")) { o.Add(new Part('n', a)); o.Add(new Part('f', share)); i = n + 2; continue; }
                    if (Percent(t, n, out m))
                    {
                        char adjust = Has(t, m, "de") ? Adjust(t, m + 1) : ' '; if (adjust != ' ') { int k = m + 2; if (k < t.Count && Talk.In(t[k].N, "em no na sobre de do da para")) k++; if (Has(t, k, "r$")) { money = true; k++; } if (Talk.Number(t, k, out b, out k)) { o.Add(new Part('n', b)); o.Add(new Part(adjust, 0)); o.Add(new Part('n', a)); i = k; continue; } }
                        if (m < t.Count && Talk.In(t[m].N, "de do da")) { o.Add(new Part('n', a)); o.Add(new Part('p', 0)); i = m + 1; continue; }
                        if (o.Count >= 2 && (o[o.Count - 1].K == '+' || o[o.Count - 1].K == '-') && o[o.Count - 2].K == 'n') { o[o.Count - 1] = new Part(o[o.Count - 1].K == '+' ? 'm' : 'd', 0); o.Add(new Part('n', a)); i = m; continue; }
                        o.Add(new Part('n', a / 100)); i = m; continue;
                    }
                    o.Add(new Part('n', a)); i = n; continue;
                }
                char was = o.Count > 0 ? o[o.Count - 1].K : ' '; char s = w.Length == 1 && "+-*/^()".Contains(w) ? w[0] : w == "×" || w == "x" || w == "vezes" ? '*' : w == "÷" ? '/' : w == "mais" ? '+' : w == "menos" ? '-' : ' '; if (s != ' ') { o.Add(new Part(s, 0)); i++; continue; }
                if (Talk.In(w, "dividido dividida") && (Has(t, i + 1, "por") || Has(t, i + 1, "entre"))) { o.Add(new Part('/', 0)); i += 2; continue; }
                if (w == "ao" && Has(t, i + 1, "quadrado") || w == "ao" && Has(t, i + 1, "cubo")) { o.Add(new Part(t[i + 1].N == "cubo" ? '3' : '2', 0)); i += 2; continue; }
                if (w == "raiz") { o.Add(new Part('r', 0)); i++; if (Has(t, i, "quadrada")) i++; if (Has(t, i, "de")) i++; continue; }
                if (w == "em" && Talk.Number(t, i + 1, out a, out n) && n < t.Count && Talk.In(t[n].N, "vezes x parcelas")) { o.Add(new Part('/', 0)); o.Add(new Part('n', a)); split = true; i = n + 1; continue; }
                if (w == "com" && was == 'n') { if (Talk.Number(t, i + 1, out a, out n) && Percent(t, n, out m)) { if (Has(t, m, "de")) m++; char d = Adjust(t, m); if (d != ' ') { o.Add(new Part(d, 0)); o.Add(new Part('n', a)); i = m + 1; continue; } } char d2 = Adjust(t, i + 1); if (d2 != ' ' && Has(t, i + 2, "de") && Talk.Number(t, i + 3, out a, out n) && Percent(t, n, out m)) { o.Add(new Part(d2, 0)); o.Add(new Part('n', a)); i = m; continue; } }
                if (w == "=" || Talk.In(t[i].Raw.ToLowerInvariant(), "é são dá") || w == "igual") { o.Add(new Part('=', 0)); i++; if (w == "igual" && Has(t, i, "a")) i++; continue; }
                o.Add(new Part('|', 0)); i++;
            }
            return o;
        }

        static int Rank(char k) { return k == '+' || k == '-' ? 1 : k == 'p' ? 3 : k == '^' ? 5 : k == '~' || k == 'r' ? 4 : k == '(' ? 0 : 2; }
        static decimal Root(decimal x) { if (x < 0) throw new ArithmeticException(); if (x == 0) return 0; decimal g = (decimal)Math.Sqrt((double)x); for (int i = 0; i < 4; i++) g = (g + x / g) / 2; return g; }
        static void Reduce(Stack<decimal> v, Stack<Part> ops)
        {
            Part o = ops.Pop(); decimal b = v.Pop(); if (o.K == '~') { v.Push(-b); return; } if (o.K == 'r') { v.Push(Root(b)); return; } decimal a = v.Pop();
            switch (o.K)
            {
                case '+': v.Push(a + b); break; case '-': v.Push(a - b); break; case '*': v.Push(a * b); break; case '/': v.Push(a / b); break; case 'p': v.Push(a * b / 100); break;
                case 'f': v.Push(a * b / o.V); break; case 'd': v.Push(a * (100 - b) / 100); break; case 'm': v.Push(a * (100 + b) / 100); break;
                case '^': double p = Math.Pow((double)a, (double)b); if (double.IsNaN(p) || Math.Abs(p) > 1e24) throw new ArithmeticException(); v.Push((decimal)p); break; default: throw new ArithmeticException();
            }
        }
        static bool Work(List<Part> l, out decimal value)
        {
            value = 0; Stack<decimal> v = new Stack<decimal>(); Stack<Part> ops = new Stack<Part>(); bool want = true; try
            {
                foreach (Part x in l)
                {
                    if (x.K == 'n') { if (!want) return false; v.Push(x.V); want = false; continue; }
                    if (x.K == 'r' || x.K == '(') { if (!want) return false; ops.Push(x); continue; }
                    if (x.K == ')') { if (want) return false; while (ops.Count > 0 && ops.Peek().K != '(') Reduce(v, ops); if (ops.Count == 0) return false; ops.Pop(); continue; }
                    if (x.K == '2' || x.K == '3') { if (want) return false; decimal b = v.Pop(); v.Push(x.K == '2' ? b * b : b * b * b); continue; }
                    if (want) { if (x.K == '-') { ops.Push(new Part('~', 0)); continue; } if (x.K == '+') continue; return false; }
                    while (ops.Count > 0 && (Rank(ops.Peek().K) > Rank(x.K) || Rank(ops.Peek().K) == Rank(x.K) && x.K != '^')) Reduce(v, ops); ops.Push(x); want = true;
                }
                if (want) return false; while (ops.Count > 0) { if (ops.Peek().K == '(') return false; Reduce(v, ops); } value = v.Pop(); return v.Count == 0;
            }
            catch (ArithmeticException) { return false; } catch (InvalidOperationException) { return false; }
        }
        static bool Sum(List<Part> l) { int n = 0; bool two = false, one = false; foreach (Part p in l) { if (p.K == 'n') n++; else if (p.K == 'r' || p.K == '2' || p.K == '3') one = true; else if (p.K != '(' && p.K != ')') two = true; } return n >= 2 && two || n >= 1 && one; }
        static string Write(List<Part> l)
        {
            StringBuilder b = new StringBuilder(); for (int i = 0; i < l.Count; i++)
            {
                Part p = l[i]; string s = p.K == 'n' ? Talk.Say(p.V) : p.K == '-' ? "−" : p.K == '*' ? "×" : p.K == '/' ? "÷" : p.K == 'p' ? Lang.T("% de") : p.K == 'f' ? p.V == 1 ? "×" : "× 1/" + Talk.Say(p.V) + " ×" : p.K == 'd' ? "− %" : p.K == 'm' ? "+ %" : p.K == 'r' ? "√" : p.K == '2' ? "²" : p.K == '3' ? "³" : p.K.ToString();
                if ((p.K == 'd' || p.K == 'm') && i + 1 < l.Count) { s = (p.K == 'd' ? "− " : "+ ") + Talk.Say(l[++i].V) + "%"; } if (b.Length > 0 && p.K != '2' && p.K != '3' && p.K != ')' && p.K != 'p' && l[Math.Max(0, i - 1)].K != '(' && l[Math.Max(0, i - 1)].K != 'r') b.Append(' '); b.Append(s);
            }
            return b.ToString();
        }
        public sealed class Result { public decimal Value; public string Shown, Line; public bool Wrong, Right; } // Wrong: the person said a different answer; Right: the same
        /// null when there is no complete sum in the text.
        public static Result Solve(string text)
        {
            bool money, split; List<Part> all = Lower(Talk.Read(text), out money, out split), best = null; all.Add(new Part('|', 0)); decimal? claim = null; List<Part> now = new List<Part>(), before = null;
            foreach (Part p in all)
            {
                if (p.K != '|' && p.K != '=') { now.Add(p); continue; }
                if (Sum(now) && (best == null || now.Count >= best.Count)) { best = now; claim = null; } else if (before != null && before == best && now.Count == 1 && now[0].K == 'n') claim = now[0].V;
                before = p.K == '=' ? now : null; now = new List<Part>();
            }
            decimal v; if (best == null || !Work(best, out v)) return null; v = Math.Round(v, 2, MidpointRounding.AwayFromZero); Result r = new Result(); r.Value = v; r.Shown = (money ? Talk.Money(v) : Talk.Say(v)) + (split ? Lang.T(" por parcela") : ""); r.Line = Write(best) + " = " + r.Shown;
            if (claim != null) { r.Right = Math.Round(claim.Value, 2) == v; r.Wrong = !r.Right; } return r;
        }

        // ---- units
        static readonly Dictionary<string, object[]> Units = MakeUnits(); // word -> kind, factor, label
        static Dictionary<string, object[]> MakeUnits()
        {
            Dictionary<string, object[]> d = new Dictionary<string, object[]>(); Action<string, string, double, string> add = delegate(string words, string kind, double f, string label) { foreach (string w in words.Split(' ')) d[w] = new object[] { kind, f, label }; };
            add("mg miligrama miligramas", "g", .001, "mg"); add("g grama gramas", "g", 1, "g"); add("kg quilo quilos quilograma quilogramas", "g", 1000, "kg"); add("tonelada toneladas", "g", 1e6, "t"); add("lb lbs libra libras", "g", 453.59237, "lb"); add("oz onca oncas", "g", 28.349523, "oz");
            add("mm milimetro milimetros", "m", .001, "mm"); add("cm centimetro centimetros", "m", .01, "cm"); add("m metro metros", "m", 1, "m"); add("km quilometro quilometros", "m", 1000, "km"); add("polegada polegadas pol", "m", .0254, "pol"); add("pe pes ft", "m", .3048, "pés"); add("jarda jardas", "m", .9144, "jardas"); add("milha milhas mi", "m", 1609.344, "milhas");
            add("ml mililitro mililitros", "l", .001, "ml"); add("l litro litros", "l", 1, "L"); add("xicara xicaras", "l", .24, "xícaras"); add("galao galoes", "l", 3.78541, "galões"); add("kmh", "v", 1 / 3.6, "km/h"); add("mph", "v", .44704, "mph");
            add("kb", "b", 1024, "KB"); add("mb mega megas", "b", 1048576, "MB"); add("gb giga gigas", "b", 1073741824, "GB"); add("tb tera teras", "b", 1099511627776, "TB"); add("celsius c", "t", 0, "°C"); add("fahrenheit f", "t", 1, "°F"); add("kelvin k", "t", 2, "K"); return d;
        }
        /// "10 km em milhas", "quantos gramas tem 2 libras". null when it is not about units.
        public static string Convert(string text)
        {
            List<Word> t = Talk.Read(text.Replace("km/h", "kmh").Replace("°", " ")); object[] from = null, to = null; decimal v = 0; int after = 0; for (int i = 0; i < t.Count && from == null; i++) { int n; if (!Talk.In(t[i].N, "um uma") && Talk.Number(t, i, out v, out n) || Talk.In(t[i].N, "um uma") && Talk.Number(t, i, out v, out n)) { if (n < t.Count && Talk.In(t[n].N, "grau graus")) n++; if (n < t.Count && Units.TryGetValue(t[n].N, out from)) after = n + 1; } } if (from == null) return null;
            if (after + 1 < t.Count && Talk.In(t[after].N, "em para pra")) { int k = after + 1; if (Talk.In(t[k].N, "grau graus") && k + 1 < t.Count) k++; Units.TryGetValue(t[k].N, out to); } else for (int i = 0; i + 1 < t.Count && to == null; i++) if (Talk.In(t[i].N, "quantos quantas")) Units.TryGetValue(t[i + 1].N, out to);
            if (to == null || (string)to[0] != (string)from[0]) return null; double x = (double)v, a = (double)from[1], b = (double)to[1], r; if ((string)from[0] == "t") { double c = a == 1 ? (x - 32) * 5 / 9 : a == 2 ? x - 273.15 : x; r = b == 1 ? c * 9 / 5 + 32 : b == 2 ? c + 273.15 : c; } else r = x * a / b;
            return Talk.Say(v) + " " + from[2] + " = " + (Math.Abs(r) >= .01 || r == 0 ? Talk.Say((decimal)r) : r.ToString("0.######", Talk.Br)) + " " + to[2];
        }
    }

    /// Times as people say them: "10 minutos", "amanhã às 7 e meia", "sexta às 15h".
    public static class Clock
    {
        public sealed class Order { public string Kind; public int Seconds, Hour = -1, Minute; public bool Tomorrow; public string Label; } // timer, alarm, cancel-timer, cancel-alarm, status
        const string Timers = "timer timers temporizador cronometro taimer contagem", Alarms = "alarme alarmes despertador desperta despertar acorda acordar", Stops = "cancela cancelar cancele desliga desligar desligue apaga apague apagar tira tirar para pare parar", Marks = "marca marque marcar conta contar conte coloca coloque colocar poe bota bote botar ativa ative ativar cria crie criar inicia inicie iniciar comeca comecar";
        static bool Any(List<Word> t, string set) { foreach (Word w in t) if (Talk.In(w.N, set)) return true; return false; }
        static int Unit(string w) { return Talk.In(w, "hora horas h") ? 3600 : Talk.In(w, "minuto minutos min minutinho minutinhos") ? 60 : Talk.In(w, "segundo segundos seg s") ? 1 : Talk.In(w, "dia dias") ? 86400 : 0; }

        /// Adds up number and unit pairs. from and to: the stretch it took.
        public static int Span(List<Word> t, out int from, out int to)
        {
            int total = 0; from = -1; to = 0; int i = 0; while (i < t.Count)
            {
                decimal v; int n, u; if (t[i].N == "meia" && i + 1 < t.Count && t[i + 1].N == "hora") { total += 1800; if (from < 0) from = i; to = i += 2; continue; }
                if (!Talk.Number(t, i, out v, out n) || n >= t.Count || (u = Unit(t[n].N)) == 0 || v > 100000) { i++; continue; } if (from < 0) from = i; int s = (int)(v * u); n++; if (n + 1 < t.Count && t[n].N == "e" && Talk.In(t[n + 1].N, "meia meio")) { s += u / 2; n += 2; } total += s; to = i = n;
            }
            return total;
        }
        /// "às 7", "7h30", "seis e meia", "8 da noite", "meio-dia". from and to: the stretch it took.
        public static bool Time(List<Word> t, out int hour, out int minute, out int from, out int to) { bool exact; return Time(t, out hour, out minute, out from, out to, out exact); }
        /// How long "pm", "p.m.", "am" or "a.m." is at this place, 0 when it is not there.
        static int Half(List<Word> t, int n) { return n >= t.Count ? 0 : Talk.In(t[n].N, "am pm") ? 1 : n + 1 < t.Count && Talk.In(t[n].N, "a p") && t[n + 1].N == "m" ? 2 : 0; }
        /// exact: the sentence leaves no doubt between morning and evening.
        public static bool Time(List<Word> t, out int hour, out int minute, out int from, out int to, out bool exact)
        {
            exact = true; hour = minute = 0; from = to = 0; int start = -1; for (int i = 0; i < t.Count; i++) { if (t[i].N == "meio-dia" || t[i].N == "meia-noite") { hour = t[i].N == "meio-dia" ? 12 : 0; from = i > 0 && Talk.In(t[i - 1].N, "as ao a pro pra") ? i - 1 : i; to = i + 1; return true; } if (start < 0 && Talk.In(t[i].N, "as pras pra para pelas") && i + 1 < t.Count) { decimal x; int y; if (Talk.Number(t, i + 1, out x, out y)) start = i; } }
            for (int i = start < 0 ? 0 : start + 1; i < t.Count; i++)
            {
                decimal v; int n; if (!Talk.Number(t, i, out v, out n)) continue; bool sure = start >= 0; hour = (int)v; minute = v - hour == .5m ? 30 : 0; if (n < t.Count && Talk.In(t[n].N, "h hora horas")) { sure = true; n++; } if (n < t.Count && t[n].Digit || Half(t, n) > 0) sure = true; if (!sure || hour > 23) { i = n - 1; continue; }
                decimal m; int k; if (minute == 0 && n < t.Count) { if (t[n].N == "e" && n + 1 < t.Count && Talk.In(t[n + 1].N, "meia meio")) { minute = 30; n += 2; } else if (t[n].N == "e" && Talk.Number(t, n + 1, out m, out k) && m < 60) { minute = (int)m; n = k; } else if (t[n].Digit && Talk.Number(t, n, out m, out k) && m < 60) { minute = (int)m; n = k; } } if (n < t.Count && Talk.In(t[n].N, "min minuto minutos")) n++;
                if (n + 1 < t.Count && Talk.In(t[n].N, "da de") && Talk.In(t[n + 1].N, "tarde noite madrugada manha")) { if (Talk.In(t[n + 1].N, "tarde noite")) { if (hour < 12) hour += 12; } else if (hour == 12) hour = 0; n += 2; } else if (Half(t, n) > 0) { if (t[n].N[0] == 'p') { if (hour < 12) hour += 12; } else if (hour == 12) hour = 0; n += Half(t, n); } else exact = hour < 1 || hour > 11; from = start >= 0 ? start : i; to = n; return true;
            }
            return false;
        }
        static string Label(List<Word> t, string keys)
        {
            int i = 0; while (i < t.Count && !Talk.In(t[i].N, keys)) i++; for (i++; i < t.Count && (!Talk.In(t[i].N, "do da pro pra para pelo pela") || i + 1 < t.Count && Talk.In(t[i + 1].N, "tarde noite madrugada manha")); i++) { } i++; if (i < t.Count && Talk.In(t[i].N, "o a os as")) i++; int from = i; decimal v; int n; while (i < t.Count && !Talk.In(t[i].N, "de em as por daqui e amanha hoje meia") && !Talk.Number(t, i, out v, out n)) i++;
            return i > from && i - from <= 4 ? Talk.Upper(Talk.Join(t, from, i)) : null;
        }
        /// null when it is not about timers or alarms.
        public static Order Parse(string text)
        {
            List<Word> t = Talk.Read(text); if (t.Count == 0) return null; bool timer = Any(t, Timers), alarm = Any(t, Alarms); Order o = new Order(); int a, b, h, m;
            if (Talk.In(t[0].N, Stops) || t.Count > 1 && t[0].N == "pode" && Talk.In(t[1].N, Stops)) { if (!timer && !alarm) return null; o.Kind = timer ? "cancel-timer" : "cancel-alarm"; return o; }
            if (Any(t, "falta faltam") && (timer || Any(t, "tempo") && t.Count <= 5)) { o.Kind = "status"; return o; }
            if (alarm) { if (!Time(t, out h, out m, out a, out b)) return null; o.Kind = "alarm"; o.Hour = h; o.Minute = m; o.Tomorrow = Any(t, "amanha"); o.Label = Label(t, Alarms); return o; }
            string all = " " + Talk.Plain(text) + " "; bool start = Talk.In(t[0].N, Marks) || t.Count > 1 && Talk.In(t[1].N, Marks), warn = all.Contains(" me avisa em ") || all.Contains(" me avise em "); if (!timer && !start && !warn) return null; int s = Span(t, out a, out b); if (s <= 0 || s > 86400) return null;
            if (!timer && !warn && b < t.Count) return null; o.Kind = "timer"; o.Seconds = s; o.Label = Label(t, Timers); return o;
        }
        public static string Say(int seconds)
        {
            int d = seconds / 86400, h = seconds % 86400 / 3600, m = seconds % 3600 / 60, s = seconds % 60; List<string> l = new List<string>(); if (d > 0) l.Add(d == 1 ? Lang.T("1 dia") : d + Lang.T(" dias")); if (h > 0) l.Add(h == 1 ? Lang.T("1 hora") : h + Lang.T(" horas")); if (m > 0) l.Add(m == 1 ? Lang.T("1 minuto") : m + Lang.T(" minutos")); if (s > 0) l.Add(s == 1 ? Lang.T("1 segundo") : s + Lang.T(" segundos")); return l.Count == 0 ? Lang.T("0 segundos") : Talk.List(l);
        }
        /// The next time the clock shows this hour, or the one of tomorrow.
        public static DateTime Next(int hour, int minute, bool tomorrow, DateTime now) { DateTime d = now.Date.AddHours(hour).AddMinutes(minute); return tomorrow ? d.AddDays(1) : d <= now.AddSeconds(30) ? d.AddDays(1) : d; }
        static readonly string[] Week = { "domingo", "segunda", "terca", "quarta", "quinta", "sexta", "sabado" };
        /// Finds when something is and takes those words out of the sentence. timed: an hour was given. null when there is no date.
        public static DateTime? Take(List<Word> t, DateTime now, out bool timed)
        {
            timed = false; int a, b, h, m; int s = Span(t, out a, out b); if (s > 0 && a > 0 && Talk.In(t[a - 1].N, "em daqui a")) { while (a > 0 && Talk.In(t[a - 1].N, "em daqui a")) a--; t.RemoveRange(a, b - a); timed = s % 86400 != 0; DateTime d = now.AddSeconds(s); return timed ? d : d.Date; }
            DateTime? day = null; for (int i = 0; i < t.Count && day == null; i++)
            {
                int n = 1; string w = t[i].N.Replace("-feira", ""); if (w == "hoje") day = now.Date; else if (w == "amanha") { day = now.Date.AddDays(i >= 2 && t[i - 1].N == "de" && t[i - 2].N == "depois" ? 2 : 1); if (i >= 2 && t[i - 1].N == "de" && t[i - 2].N == "depois") { i -= 2; n = 3; } }
                else if (Array.IndexOf(Week, w) >= 0 && (i == 0 || !Talk.In(t[i - 1].N, "toda todo"))) { int ahead = (Array.IndexOf(Week, w) - (int)now.DayOfWeek + 7) % 7; day = now.Date.AddDays(ahead == 0 ? 7 : ahead); }
                else if (w == "dia" && i + 1 < t.Count && t[i + 1].Digit || t[i].Digit && i + 2 < t.Count && t[i + 1].N == "/" && t[i + 2].Digit) { int at = w == "dia" ? i + 1 : i, d, mon = now.Month, year = now.Year; if (!int.TryParse(t[at].Raw, out d) || d < 1 || d > 31) continue; n = at + 1 - i; bool month = false; if (at + 2 < t.Count && t[at + 1].N == "/" && int.TryParse(t[at + 2].Raw, out mon)) { n = at + 3 - i; month = true; } else mon = now.Month; if (mon < 1 || mon > 12) continue; for (int tries = 0; tries < 13; tries++) { if (d <= DateTime.DaysInMonth(year, mon) && new DateTime(year, mon, d) >= now.Date) { day = new DateTime(year, mon, d); break; } if (month) year++; else if (++mon > 12) { mon = 1; year++; } } }
                if (day != null) { if (i > 0 && Talk.In(t[i - 1].N, "na no em ate pra para")) { i--; n++; } t.RemoveRange(i, n); }
            }
            bool exact; if (!Time(t, out h, out m, out a, out b, out exact)) return day; timed = true; t.RemoveRange(a, b - a); DateTime on = (day ?? now.Date).AddHours(h).AddMinutes(m); if (!exact && on.Date == now.Date && on <= now && on.AddHours(12) > now) return on.AddHours(12); /* seven has passed this morning, so it is the one of tonight */ return day != null ? on : Next(h, m, false, now);
        }
        /// "hoje às 15:00", "amanhã às 9:00", "sexta às 8:00", "30/12 às 9:00".
        /// The hour as the reader of the language writes it.
        public static string Hour(DateTime d) { return d.ToString(Lang.F("H:mm"), Lang.En ? CultureInfo.InvariantCulture : Talk.Br); }
        /// Only the day, for what has no hour.
        public static string Day(DateTime d, DateTime now) { int days = (d.Date - now.Date).Days; return days == 0 ? Lang.T("hoje") : days == 1 ? Lang.T("amanhã") : days == -1 ? Lang.T("ontem") : days > 1 && days < 7 ? Lang.Day(d.DayOfWeek) : d.ToString(Lang.F("dd/MM"), Lang.Culture); }
        public static string When(DateTime d, DateTime now)
        {
            return Day(d, now) + Lang.T(" às ") + Hour(d);
        }
        const string Machine = @"(?<![\w/\\.:=""'-])(\d{4}-\d\d-\d\d)(?:[T ](\d\d:\d\d)(?::\d\d(?:\.\d+)?)?(Z|[+-]\d\d:?\d\d)?)?(?![\w/\\:""'-]|\.\w)";
        /// The dates that an AI copies as the computer writes them ("2026-12-31T19:00") become the ones people write ("31/12 às 19:00"). What is inside code, a link or the name of a file stays,
        /// and so does everything when the person was the one who wrote a date like that or asked for the format.
        public static string Human(string text, string asked, DateTime now)
        {
            if (string.IsNullOrEmpty(text) || !Regex.IsMatch(text, Machine) || Regex.IsMatch(asked ?? "", @"\d{4}-\d\d-\d\d|\biso\b|\bformat", RegexOptions.IgnoreCase)) return text; string[] parts = Regex.Split(text, @"(```.*?(?:```|$)|`[^`\n]*`)", RegexOptions.Singleline); for (int i = 0; i < parts.Length; i++) if (!parts[i].StartsWith("`")) parts[i] = Regex.Replace(parts[i], Machine, delegate(Match m)
            {
                DateTime d; bool timed = m.Groups[2].Success; if (!DateTime.TryParseExact(m.Groups[1].Value + (timed ? " " + m.Groups[2].Value : ""), timed ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return m.Value;
                string zone = m.Groups[3].Value; if (zone != "") { TimeSpan off = TimeSpan.Zero; if (zone != "Z") { int k = int.Parse(zone.Substring(1, 2)) * 60 + int.Parse(zone.Substring(zone.Length - 2)); if (k > 840) return m.Value; off = TimeSpan.FromMinutes(zone[0] == '-' ? -k : k); } d = new DateTimeOffset(d, off).LocalDateTime; }
                return d.ToString(Math.Abs((d - now).TotalDays) < 180 ? Lang.F("dd/MM") : Lang.F("dd/MM/yyyy"), Lang.Culture) + (timed ? Lang.T(" às ") + Hour(d) : "");
            }); return string.Concat(parts);
        }
    }

    /// "põe leite e ovo na lista", "acabou o café", "o que tem na lista".
    public static class Grocery
    {
        public sealed class Order { public string Kind; public List<string> Items = new List<string>(); } // add, remove, read, clear
        const string Add = "poe coloca coloque colocar bota bote botar adiciona adicione adicionar inclui inclua incluir acrescenta acrescente acrescentar anota anote anotar joga jogar mete", Take = "tira tire tirar remove remova remover apaga apague apagar risca risque riscar", Articles = "o a os as um uma uns umas de do da dos das mais pra para", Not = "mercado compras feira bateria tempo paciencia reuniao aula jogo filme dinheiro lista isso aquilo tudo nada fps ram memoria espaco", Hours = "minuto minutos hora horas segundo segundos dia dias semana semanas";
        public static Order Parse(string text)
        {
            List<Word> t = Talk.Read(text); t.RemoveAll(delegate(Word w) { return w.Raw == "?"; }); for (int i = 0; i < 3 && t.Count > 0 && Talk.In(t[0].N, "eu pode me vai por favor"); i++) t.RemoveAt(0); if (t.Count == 0) return null; string first = t[0].N, all = ""; foreach (Word w in t) all += w.N + " "; int list = t.FindIndex(delegate(Word w) { return w.N == "lista"; }); Order o = new Order();
            if (list > 0 && Talk.In(first, "limpa limpar zera zerar esvazia esvaziar")) { o.Kind = "clear"; return o; }
            if (list >= 0 && Talk.In(first, "o oque que le ler leia qual quais fala mostra como lista minha") && !t.Exists(delegate(Word w) { return Talk.In(w.N, Add) || Talk.In(w.N, Take); }) || all.StartsWith("o que falta comprar") || all.StartsWith("que falta comprar")) { o.Kind = "read"; return o; }
            int from = -1; if (list > 0 && Talk.In(first, Take)) { o.Kind = "remove"; from = 1; } else if (all.StartsWith("ja comprei ")) { o.Kind = "remove"; from = 2; } else if (list > 0 && Talk.In(first, Add)) { o.Kind = "add"; from = 1; }
            else foreach (string s in new string[] { "acabou", "acabaram", "ta acabando", "esta acabando", "preciso comprar", "precisa comprar", "tem que comprar", "temos que comprar", "falta comprar", "faltou" }) if (from < 0 && all.StartsWith(s + " ")) { o.Kind = "add"; from = s.Split(' ').Length; }
            if (from < 0) return null; o.Items = Items(t, from, list); return o.Items.Count == 0 ? null : o;
        }
        static List<string> Items(List<Word> t, int from, int list)
        {
            int to = t.Count; if (list >= from) { to = list; while (to > from && Talk.In(t[to - 1].N, "na da pra para a nossa minha")) to--; if (to == from) { from = list + 1; to = t.Count; } } List<string> l = new List<string>(); List<Word> one = new List<Word>();
            for (int i = from; i <= to; i++)
            {
                if (i < to && t[i].Raw != "," && t[i].Raw != "e") { one.Add(t[i]); continue; } while (one.Count > 0 && Talk.In(one[0].N, Articles)) one.RemoveAt(0); while (one.Count > 0 && Talk.In(one[one.Count - 1].N, "ai tambem hoje agora por favor")) one.RemoveAt(one.Count - 1);
                string name = Talk.Join(one, 0, one.Count); if (one.Count > 0 && one.Count <= 5 && name.Length >= 2 && !Talk.In(Talk.Plain(name), Not) && !one.Exists(delegate(Word w) { return Talk.In(w.N, Hours); })) l.Add(Talk.Upper(name)); one.Clear();
            }
            return l;
        }
        /// Joins repeated things: no accent, no article, simple singular.
        public static string Key(string name) { List<string> w = Talk.Words(name); w.RemoveAll(delegate(string x) { return Talk.In(x, Articles); }); if (w.Count > 0 && w[w.Count - 1].Length > 3 && w[w.Count - 1].EndsWith("s")) w[w.Count - 1] = w[w.Count - 1].Substring(0, w[w.Count - 1].Length - 1); return string.Join(" ", w.ToArray()); }
    }

    /// "gastei 40 no uber", "quanto gastei esse mês", "apaga o último gasto".
    public static class Purse
    {
        public sealed class Order { public string Kind, Title, Group, Period; public decimal Value; } // spend, earn, sum, undo, budget
        static readonly string[][] Groups =
        {
            new string[] { "Transporte", "uber,99,taxi,gasolina,combustivel,etanol,alcool,posto,onibus,metro,trem,estacionamento,pedagio,passagem,bilhete,corrida,ipva,oficina,mecanico,lava jato,lyft,cab,fuel,petrol,bus,train,subway,parking,toll,flight,mechanic,car wash" },
            new string[] { "Mercado", "mercado,supermercado,feira,acougue,hortifruti,sacolao,atacadao,assai,groceries,grocery,supermarket,butcher,costco,walmart" },
            new string[] { "Alimentação", "almoco,jantar,janta,lanche,ifood,restaurante,padaria,cafe,pizza,hamburguer,sushi,marmita,delivery,acai,sorvete,comida,cafezinho,rappi,lunch,dinner,breakfast,snack,snacks,restaurant,bakery,coffee,burger,food,takeout,ice cream,doordash" },
            new string[] { "Casa e contas", "aluguel,condominio,luz,energia,agua,gas,internet,iptu,faxina,diarista,conta de,rent,mortgage,electricity,power bill,water bill,cleaning" },
            new string[] { "Saúde", "farmacia,remedio,medico,consulta,dentista,exame,plano de saude,academia,terapia,psicologo,pharmacy,medicine,doctor,dentist,gym,therapy" },
            new string[] { "Assinaturas", "netflix,spotify,amazon prime,prime,disney,hbo,max,youtube,icloud,assinatura,chatgpt,celular,plano,game pass,gamepass,subscription,phone bill" },
            new string[] { "Jogos", "jogo,jogos,steam,epic,skin,dlc,xbox,playstation,game,games,nintendo" },
            new string[] { "Lazer", "cinema,bar,show,cerveja,balada,ingresso,viagem,hotel,festa,role,chopp,movie,movies,beer,concert,ticket,tickets,trip,party" },
            new string[] { "Compras", "roupa,tenis,sapato,loja,shopee,shein,mercado livre,presente,camisa,calca,eletronico,mouse,teclado,headset,ssd,clothes,shoes,shirt,pants,gift,amazon,keyboard,monitor" },
            new string[] { "Educação", "curso,escola,faculdade,livro,mensalidade,material,course,school,college,book,books,tuition" }, new string[] { "Pets", "racao,veterinario,pet shop,petshop,banho e tosa,vet,pet food" }
        };
        public static string Guess(string text)
        {
            string all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; if (all.Contains(" mercado livre ")) return "Compras"; if (all.Contains(" plano de saude ")) return "Saúde"; foreach (string[] g in Groups) foreach (string w in g[1].Split(',')) if (all.Contains(" " + w + " ")) return g[0]; return "Outros";
        }
        static string Named(string text) { string all = " " + Talk.Plain(text) + " "; foreach (string[] g in Groups) if (all.Contains(" " + Talk.Plain(g[0]) + " ")) return g[0]; string s = Guess(text); return s == "Outros" ? null : s; }
        const string Skip = "no na nos nas em de do da dos das com pro pra para pelo pela o a os as um uma uns umas reais real r$ conto contos pila pilas por hoje ontem agora ai so centavos centavo";
        public static Order Parse(string text)
        {
            List<Word> t = Talk.Read(text); t.RemoveAll(delegate(Word w) { return w.Raw == "?" || w.Raw == ","; }); for (int i = 0; i < 3 && t.Count > 0 && Talk.In(t[0].N, "eu hoje ontem agora ja acabei de pode"); i++) t.RemoveAt(0); if (t.Count == 0) return null; string first = t[0].N, all = ""; foreach (Word w in t) all += w.N + " "; Order o = new Order();
            if (Talk.In(first, "apaga apague cancela cancele tira desfaz remove") && Regex.IsMatch(all, "ultim[oa] (gasto|lancamento|despesa|entrada)")) { o.Kind = "undo"; return o; }
            decimal v; int a, b; if (all.Contains("orcamento") && !all.StartsWith("quanto") && Talk.Cash(t, out v, out a, out b) && v > 0 && Whole_(t, a, b)) { o.Kind = "budget"; o.Value = v; return o; }
            if (Regex.IsMatch(all, "^(quanto (que )?(eu )?(ja )?gastei|meus gastos|total de gastos|quanto foi .*gast)"))
            {
                o.Kind = "sum"; o.Period = all.Contains("mes passado") ? "lastMonth" : all.Contains("ontem") ? "yesterday" : all.Contains("hoje") ? "today" : all.Contains("semana") ? "week" : "month"; int at = t.FindIndex(delegate(Word w) { return Talk.In(w.N, "com no na de em"); }); if (at >= 0) o.Group = Named(Talk.Join(t, at + 1, t.Count)); return o;
            }
            bool earn = Talk.In(first, "recebi receber ganhei ganhar entrou caiu vendi vender"); if (!earn && !Talk.In(first, "gastei gastar paguei pagar comprei comprar torrei deixei investi doei transferi passei") || !Talk.Cash(t, out v, out a, out b) || v <= 0 || v >= 10000000) return null;
            if (Clock_(t, b)) return null; string name = Clean(t, b, t.Count); if (name == "" && a > 1) name = Clean(t, 1, a); o.Kind = earn ? "earn" : "spend"; o.Value = v; o.Group = earn ? "Entrada" : Guess(name == "" ? text : name); o.Title = name != "" ? Talk.Upper(name) : earn ? "Entrada" : o.Group; return o;
        }
        /// The whole sentence is about the budget of the month. "uma planilha para a reforma com orçamento de 8 mil" speaks of another one, and must not change this.
        static bool Whole_(List<Word> t, int from, int to) { for (int i = 0; i < t.Count; i++) if ((i < from || i >= to) && t[i].N != "" && char.IsLetterOrDigit(t[i].N[0]) && !Talk.In(t[i].N, Own_)) return false; return true; }
        const string Own_ = "orcamento meu minha o a novo do da de no em para pra pro por este esse deste desse neste nesse mes mensal cada todo e ser vai seja fica sera agora hoje quero queria coloca coloque bota bote poe define defina muda mude ajusta ajuste marca marque troca troque anota anote limite total gastos meus com reais real r$ conto contos pila favor";
        /// "passei 3 horas jogando" is time, not money.
        static bool Clock_(List<Word> t, int at) { return at < t.Count && Talk.In(t[at].N, "hora horas h minuto minutos min dia dias semana semanas mes meses ano anos vezes fps kg quilos pontos partidas"); }
        static string Clean(List<Word> t, int from, int to)
        {
            while (from < to && Talk.In(t[from].N, Skip)) from++; while (to > from && Talk.In(t[to - 1].N, Skip)) to--; return Talk.Join(t, from, Math.Min(to, from + 5));
        }
        /// First instant in and first instant out of a period.
        public static DateTime[] Range(string period, DateTime now)
        {
            DateTime d = now.Date, m = new DateTime(now.Year, now.Month, 1); switch (period) { case "today": return new DateTime[] { d, d.AddDays(1) }; case "yesterday": return new DateTime[] { d.AddDays(-1), d }; case "week": d = d.AddDays(-(int)d.DayOfWeek); return new DateTime[] { d, d.AddDays(7) }; case "lastMonth": return new DateTime[] { m.AddMonths(-1), m }; } return new DateTime[] { m, m.AddMonths(1) };
        }
        public static string Say(string period) { return period == "today" ? Lang.T("hoje") : period == "yesterday" ? Lang.T("ontem") : period == "week" ? Lang.T("nesta semana") : period == "lastMonth" ? Lang.T("no mês passado") : Lang.T("neste mês"); }
    }
}
