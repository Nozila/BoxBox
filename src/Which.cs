using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What somebody means when they answer "which one?": a position, a color, any of them, or a name. The rest of the
    /// sentence, like a code said along with it, is not part of the name.
    public sealed class Which
    {
        public const int None = -1, Last = -2, Middle = -3; public int At = None, Also = None; /* Also: the position said along with the color */ public string Color, Name = ""; // At: counted from zero, or one of the above
        static readonly string[] Orders = { "primeir[oa]|first|1[oa]?", "segund[oa]|second|2[oa]?", "terceir[oa]|third|3[oa]?", "quart[oa]|fourth|4[oa]?", "quint[oa]|fifth|5[oa]?", "sext[oa]|sixth|6[oa]?" };
        static readonly string[][] Colors = { new string[] { "white", "branc[oa]s?|branquinh[oa]|clarinh[oa]|(?:fundo|foto|mais) clar[oa]|white" }, new string[] { "black", "pret[oa]s?|escur[oa]s?|negr[oa]s?|black|dark" }, new string[] { "red", "vermelh[oa]s?|red" }, new string[] { "orange", "laranjas?|orange" }, new string[] { "yellow", "amarel[oa]s?|dourad[oa]s?|yellow|gold" }, new string[] { "green", "verdes?|green" }, new string[] { "blue", "azu[li]s?|azul|blue" }, new string[] { "purple", "rox[oa]s?|lilas|violeta|purple" }, new string[] { "pink", "rosas?|pink" }, new string[] { "gray", "cinzas?|gr[ae]y" } };
        const string Lead = @"^(?:(?:pode ser|pode usar|eu quero|quero|usa|use|usar|entra|entre|entrar|escolhe|escolha|escolher|seleciona|clica|vai|coloca|sim|é|e|a|o|as|os|na|no|da|do|com|em|conta|perfil|chamad[ao]|nome|the|use|pick|account)[ ,:]+)+";

        public static Which Read(string answer)
        {
            Which c = new Which(); string s = Regex.Replace(answer ?? "", @"\s+", " ").Trim(), p = Talk.Plain(s); string head = Regex.Split(p, @"[,;.!?]| e (?:o|a|os|as|com|se|depois|ai|usa|usar|coloca|bota)\b| mas | que | and ")[0].Trim(); if (head == "") head = p; bool few = head.Split(' ').Length <= 8;
            c.Name = Regex.Replace(Regex.Split(s, @"[,;.!?]| e (?:o|a|os|as|com|se|depois|usa|usar|coloca|bota)\b| mas | que | and ", RegexOptions.IgnoreCase)[0].Trim(), Lead, "", RegexOptions.IgnoreCase).Trim(' ', '"', '“', '”', '\''); if (!few) return c;
            foreach (string[] k in Colors) if (Regex.IsMatch(head, @"\b(?:" + k[1] + @")\b")) { c.Color = k[0]; break; } bool right = Regex.IsMatch(head, @"\b(?:direita|right)\b"); int bare = -1; for (int i = 0; i < Orders.Length; i++) if (Regex.IsMatch(head, @"\b(?:" + Orders[i] + @")\b") && !(Regex.IsMatch(head, @"\d") && !Regex.IsMatch(head, @"^(?:(?:a|o|conta|numero|opcao|e|perfil|number|usa|use|usar|pode|ser|quero|foto|imagem) )*\d[ao]?$"))) { bare = i; break; }
            if (bare >= 0) c.At = right && bare > 0 ? -10 - bare : right ? Last : bare; else if (Regex.IsMatch(head, @"\b(?:ultim[ao]|last)\b") || right) c.At = Last; else if (Regex.IsMatch(head, @"\b(?:esquerda|left)\b")) c.At = 0; else if (Regex.IsMatch(head, @"\b(?:do meio|central|middle)\b")) c.At = Middle; else if (Regex.IsMatch(head, @"\b(?:qualquer|tanto faz|(?:voce|vc) (?:que )?(?:escolhe|decide|sabe)|a que quiser|any|whatever|either)\b")) c.At = 0; if (c.Color != null) { c.Also = c.At; c.At = None; } return c;
        }
        /// The account the user already described in the request itself, in few words: "a de fundo branco no seletor" is not to be asked again. Empty when nothing was said.
        public static string Told(string request)
        {
            string p = Regex.Replace(Talk.Plain(request ?? ""), @"\bme conta\b", " "), color = null, order = null; Match n = Regex.Match(p, @"\b(?:conta|perfil|usuario)\s+(?:(?:d[ao] )?steam\s+)?(?:chamad[oa]|de nome|com (?:o )?nome(?: de)?)\s+([\w.-]{2,30})"); if (n.Success) return n.Groups[1].Value;
            foreach (string part in Regex.Split(p, @"[,;.!?\n]| e (?=(?:descobr|ach|list|ve|mostr|abr|entr|dentro|me |diz|pega)\w*)"))
            {
                if (!Regex.IsMatch(part, @"\b(?:contas?|perfil|usuario|account|profile|seletor)\b")) continue; foreach (string[] k in Colors) { Match m = Regex.Match(part, @"\b(?:" + k[1] + @")\b"); if (m.Success && color == null) color = m.Value; }
                Match o = Regex.Match(part, @"\b(?:primeir[oa]|segund[oa]|terceir[oa]|quart[oa]|ultim[oa]|first|second|third|last)\b"); if (o.Success && order == null) order = o.Value;
            }
            return color == null ? order ?? "" : order == null ? "de fundo " + color : order + " de fundo " + color;
        }
        /// The position in a row of so many, or -1.
        public int In(int count) { int i = At == Last ? count - 1 : At == Middle ? count % 2 == 1 ? count / 2 : -1 : At <= -10 ? count - 1 - (-10 - At) : At; return i >= 0 && i < count ? i : -1; }

        /// The pictures that are there to be chosen, in the order they are read. The small ones around them are decoration.
        public static List<Spot> Row(Sight s)
        {
            List<Spot> l = s.Spots.FindAll(delegate(Spot x) { return x.Kind == "imagem" && x.W >= 60 && x.H >= 60; }); if (l.Count == 0) l = s.Spots.FindAll(delegate(Spot x) { return x.Kind == "imagem" && x.W >= 32 && x.H >= 32; }); if (l.Count == 0) l = Cards(s); int most = 0; foreach (Spot x in l) most = Math.Max(most, x.W * x.H); l.RemoveAll(delegate(Spot x) { return x.W * x.H * 2 < most; }); l.Sort(delegate(Spot a, Spot b) { return Math.Abs(a.Y + a.H / 2 - b.Y - b.H / 2) > Math.Min(a.H, b.H) / 2 ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X); }); return l;
        }

        /// Some programs describe each account as a button or an item, and not as a picture: the biggest ones that have the same size.
        static List<Spot> Cards(Sight s)
        {
            List<Spot> all = s.Spots.FindAll(delegate(Spot x) { return (x.Kind == "item" || x.Kind == "botão" || x.Kind == "link") && x.W >= 48 && x.H >= 48 && x.W < x.H * 3; }), best = new List<Spot>(); foreach (Spot a in all) { Spot one = a; List<Spot> g = all.FindAll(delegate(Spot x) { return Math.Abs(x.W - one.W) <= 12 && Math.Abs(x.H - one.H) <= 12; }); if (g.Count > 1 && (best.Count == 0 || a.W * a.H > best[0].W * best[0].H)) best = g; } return best;
        }
        static bool Is(string color, Color c)
        {
            double v = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, low = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0, s = v == 0 ? 0 : (v - low) / v, h = c.GetHue(); if (color == "white") return v > .8 && s < .16; if (color == "black") return v < .22; if (color == "gray") return s < .16 && v >= .22 && v <= .8; if (s < .28 || v < .25) return false;
            switch (color) { case "red": return h >= 345 || h < 15; case "orange": return h >= 15 && h < 42; case "yellow": return h >= 42 && h < 70; case "green": return h >= 70 && h < 170; case "blue": return h >= 170 && h < 260; case "purple": return h >= 260 && h < 300; case "pink": return h >= 300 && h < 345; default: return false; }
        }
        /// How much of the border of a picture, which is where its background shows, has that color.
        internal static double Share(Bitmap b, Rectangle r, string color)
        {
            r.Intersect(new Rectangle(0, 0, b.Width, b.Height)); if (r.Width < 12 || r.Height < 12) return 0; int all = 0, hit = 0, edge = 2; for (int y = r.Top + edge; y < r.Bottom - edge; y += 2) for (int x = r.Left + edge; x < r.Right - edge; x += 2) { double u = Math.Abs((x - r.Left) * 2.0 / r.Width - 1), v = Math.Abs((y - r.Top) * 2.0 / r.Height - 1); if (Math.Max(u, v) < .55) continue; all++; if (Is(color, b.GetPixel(x, y))) hit++; } return all == 0 ? 0 : (double)hit / all;
        }
        /// The one that stands out by that color. Two alike, or none: null.
        public static Spot ByColor(byte[] picture, Sight s, List<Spot> row, string color)
        {
            if (picture == null || color == null) return null; try
            {
                using (MemoryStream m = new MemoryStream(picture)) using (Bitmap b = new Bitmap(m))
                {
                    int[] f = s.Frame ?? new int[] { s.Left, s.Top, s.Width, s.Height }; if (f[2] <= 0 || f[3] <= 0) return null; double kx = (double)b.Width / f[2], ky = (double)b.Height / f[3], top = 0, next = 0; Spot best = null; foreach (Spot p in row) { double v = Share(b, new Rectangle((int)((p.X - f[0]) * kx), (int)((p.Y - f[1]) * ky), (int)(p.W * kx), (int)(p.H * ky)), color); if (v > top) { next = top; top = v; best = p; } else next = Math.Max(next, v); } return top >= .3 && top - next >= .15 ? best : null;
                }
            }
            catch (ArgumentException) { return null; }
        }

        const string Hidden = @"\b(?:codigos?|pin|senha|code|password|token)\b";
        /// The answer as it can be kept: a code or a password never stays written in the conversation.
        public static string Veil(string question, string answer)
        {
            if (string.IsNullOrEmpty(answer)) return answer; string q = Talk.Plain(question ?? ""), a = Talk.Plain(answer); if (Regex.IsMatch(q, @"\b(?:senha|password|token)\b")) return "••••"; return Regex.IsMatch(q + " " + a, Hidden) ? Regex.Replace(answer, @"\d(?:[ -]?\d){2,}", "••••") : answer;
        }
        /// A code said inside a request is never kept written either.
        public static string Cover(string text) { return string.IsNullOrEmpty(text) ? text : Regex.Replace(text, @"((?:c[oó]digo (?:d[aeo] )?(?:fam[ií]lia|steam|acesso)|\b(?:family|steam|access) code\b|\bpin\b|\bsenha\b|\bpass(?:word|code)\b)[^\d\n]{0,12})\d{4,8}\b", "$1••••", RegexOptions.IgnoreCase); }
        /// The answer carries something that may not be learned nor written down.
        public static bool Secret(string question, string answer) { return Veil(question, answer) != answer; }
    }

    /// The last thing done on the screen: what was asked, how it ended and, when it stopped for lack of an answer, what it
    /// was asking. It is what makes "a primeira", said later and anywhere, continue the task.
    public sealed class Deed
    {
        string request; /* a code said in it is never written, here or in the file */ public string Request { get { return request; } set { request = Which.Cover(value); } } public string Question { get; set; } public string Said { get; set; } public string Time { get; set; } public string Trail { get; set; } public string Stuck { get; set; } public List<string> Did { get; set; } public bool Good { get; set; } public bool Quit { get; set; } public string Steps { get; set; } public bool Cut { get; set; } /* Cut: the program closed in the middle of it; Quit: it stopped because the person wanted; Steps: the walk it left in the conversation; Trail: every step and what it caused, for whoever goes on; Did: the same in the words of a person; Stuck: what stopped it */
        public const char Mark = '\u0002'; public bool Fresh(DateTime now) { double m = (now - Store.Time(Time)).TotalMinutes; return !string.IsNullOrEmpty(Request) && m > -1 && m < 15; }
        /// The one of the conversation in use, for as long as somebody comes back to it; without one there, the last of all, for a few minutes.
        internal static Deed Current(Diary d, DateTime now) { string id = d.Into != null && d.Into != Topic.New && Topic.Get(d, d.Into) != null ? d.Into : Topic.Now(d); Topic t = Topic.Get(d, id); if (t != null && t.Deed != null && !string.IsNullOrEmpty(t.Deed.Request) && (now - Store.Time(t.Deed.Time)).TotalHours < 48) return t.Deed; return d.Deed != null && d.Deed.Fresh(now) ? d.Deed : null; }
        /// Was the end of it the last thing said in its conversation? Then what comes next is about it, whatever the hour.
        internal bool Ends(Diary d, DateTime now) { if (Fresh(now)) return true; string id = d.Into != null && Topic.Get(d, d.Into) != null ? d.Into : Topic.Now(d), end = Talk.Plain(Spot.Short(Question ?? Said, 60)); Line l = d.Talk.FindLast(delegate(Line x) { return !x.Mine && (x.Topic ?? Topic.Day) == id; }); return l != null && end != "" && (Talk.Plain(Spot.Short(l.Text, 60)) == end || Talk.Plain(Spot.Short(l.Text, 60)) == Talk.Plain(Spot.Short(Said, 60))); }
        /// "pode ser uma nega maluca", said while it works: the same task, with that changed. Only makes sense with something going on.
        static readonly Regex rather_ = new Regex(@"^\s*(?:(?:ah|ai|ei|n[aã]o|mas|e|olha|cara|mano|box box|wait|no)[,. ]+)*(?:na verdade|pensando (?:bem|melhor)|mudei de id[eé]ia|melhor(?: ainda)?,|actually|on second thought)[,.: ]+", RegexOptions.IgnoreCase);
        /// "Na verdade, desenha uma árvore": what is wanted now, without the turn of phrase. null when it is not said that way.
        internal static string Rather(string text) { Match m = rather_.Match(text ?? ""); string s = m.Success ? text.Substring(m.Length).Trim() : ""; return Talk.Words(s).Count < 2 || s.EndsWith("?") ? null : s; }
        public static bool Amends(string text)
        {
            string p = Talk.Plain(text ?? "").Trim().TrimEnd('.', '!', ' '); return p != "" && !p.EndsWith("?") && Talk.Words(p).Count >= 2 && Talk.Words(p).Count <= 30 && Reflex.Plan(text) == null && Songs.Parse(text) == null && (Regex.IsMatch(p, @"^(?:(?:ah|ai|ei|nao|mas|e|olha|cara|mano|box box|na verdade|alias|entao|melhor|pensando bem|actually|no|wait)[,. ]+)*(?:pode ser |troca |troque |muda |mude |em vez d|ao inves d|no lugar d|prefiro |quero (?:que seja |uma? |outr[oa] |com |sem )|que seja |tem que ser |so que |sem |com (?:mais|menos) |mais (?:clar|escur|barat|perto|curt|long|simpl|rapid)|menos |esquece .{3,40} (?:e|faz|quero) |instead |make it |change (?:it )?to |rather |i.d rather |without |(?:faz|faca|deixa|bota|coloca|poe|usa|pinta|make|do|put|paint) (?:ele|ela|eles|elas|isso|isto|it|them|that)\b)") || Regex.IsMatch(p, @"^(?:.{0,24}[, ])?(?:na verdade|alias|melhor|pensando bem|actually)[, ]+(?!que |qual|quem|quando|onde|quant|como |por ?que |what|who|when|where|how|why)\S+ \S"));
        }
        /// The person told it to stop. It does not come back by itself, nor with a loose "pronto".
        [System.Web.Script.Serialization.ScriptIgnore] public bool Halted { get { return Quit || Said == Lang.T("Parei. Nada mais vai ser feito."); } }
        /// What is still open in it, in the words of the screen. null when it ended well or when the person did not want it any more: that is no problem to show.
        [System.Web.Script.Serialization.ScriptIgnore] internal string Half { get { return Good || Halted ? null : string.IsNullOrEmpty(Question) ? Lang.T("Parou no meio") : Lang.T("Espera a sua resposta"); } }
        internal static bool Resumes(string text) { return Reflex.Acts(text) || Reflex.Plan(text) != null || Corrects(text) || Regex.IsMatch(Talk.Plain(text ?? ""), @"\b(?:continu\w*|retom\w*|recomec\w*|de novo|novamente|outra vez|volta a|segue|prossig\w*|refaz\w*|tent[ae]\w*|desenh\w*|continue|resume|again|go on|retry)\b"); }
        /// The request and the answer in one line, and back.
        public static string Join(string request, string answer) { return request + Mark + answer; }
        public static string Split(string text, out string answer) { int i = (text ?? "").IndexOf(Mark); answer = i < 0 ? null : text.Substring(i + 1); return i < 0 ? text : text.Substring(0, i); }
        /// "eu falei level, não horas": the same task again, with the words of the person. Nobody rewrites them on the way.
        public const string Wrong = ". Correção da pessoa: ";
        public static string Mend(string request, string said, string text) { return (request ?? "").TrimEnd('.', ' ') + Wrong + text.Trim().TrimEnd('.') + (string.IsNullOrEmpty(said) || Regex.IsMatch(said, "^(?:Cheguei|Parei|Tentei|I got|Stopped|I tried)") ? "" : " (a resposta “" + Spot.Short(said, 120) + "” estava errada)"); }
        public static string First(string request) { int i = (request ?? "").IndexOf(Wrong, StringComparison.Ordinal); return i < 0 ? request : request.Substring(0, i); }
        public static bool Corrects(string text)
        {
            string p = Talk.Plain(text ?? "").Trim(); return p != "" && !p.EndsWith("?") && Talk.Words(p).Count <= 30 && Regex.IsMatch(p, @"^(?:(?:nao|nn|n|no|cara|mano|po|poxa|mas|ue|but|dude)[,.! ]+)*(?:eu (?:falei|pedi|disse|perguntei|quis dizer)(?! (?:com|pr[ao]|para) )|(?:isso )?(?:ta|esta) errad[oa]|errou|errad[oa]\b|nao (?:era|foi|e) (?:isso|ess[ea]|o que)|nao (?:pedi|falei|perguntei) |(?:tu|vc|voce) (?:so|apenas|esqueceu|parou|nao (?:fez|clicou|abriu|terminou|desenhou|escreveu|mandou|salvou))\b|(?:agora |agr )?falta |era (?:pra|para) |quis dizer |faltou |(?:(?:isso|isto|esse desenho|o desenho|ele|ela)(?: ai)? )?(?:(?:nao|nn|n) (?:se )?parec\w* (?:com )?(?:nada|o que|oq|com o que|(?:um|uma) )|(?:nao|nn|n) ficou (?:bom|boa|igual|parecid|como)|(?:nao|nn|n) tem nada a ver|(?:ta|esta|ficou) (?:muito |bem )?(?:horrivel|ruim|pessim|feio|feia|nada a ver))|i (?:said|asked|meant) |(?:that.?s |it.?s )?wrong\b|(?:that.?s )?not what i )");
        }
        /// "onde vc travou?", "qual sua dúvida?", "por que parou?": the person asks about the work itself, and not about a game or the computer.
        internal static bool Itself(string text)
        {
            string p = " " + Regex.Replace(Talk.Plain(text ?? ""), @"[^a-z0-9]+", " ").Trim() + " "; const string stop = @"trav\w+|empac\w+|parou|parando|parado|errou|falhou|conseguiu|tentou|duvida|dificuldade|problema|perdido|perdeu"; if (Talk.Words(p).Count > 14 || Regex.IsMatch(p, @" (?:jogo|pc|computador|notebook|windows|fps|internet|placa|processador|game) ")) return false;
            return Regex.IsMatch(p, @" (?:onde|aonde|por ?que|porque|pq|qual|quais|o que|oq|como|em que|where|why|what) .*(?:vc|voce|tu|sua|teu|tua|you|your) (?:\w+ ){0,3}(?:" + stop + @"|fez|fazendo|stuck|stopped|failed|did|problem) ") || Regex.IsMatch(p, @" (?:onde|por ?que|porque|pq|o que|oq) (?:que )?(?:trav\w+|empac\w+|parou|deu errado|falhou|aconteceu) $") || Regex.IsMatch(p, @" (?:vc|voce|tu) (?:ta |esta )?(?:trav\w+|empac\w+|perdido) ");
        }
        /// What it did and where it stopped, from what was written down while it worked. No AI: it cannot remember it differently.
        internal string Tell() { return Tell(false); }
        /// The conversation, other than this one, where something was left: what stopped comes before what ended. null when there is none.
        internal static Topic Elsewhere(Diary d, string here, DateTime now)
        {
            Topic best = null; foreach (Topic t in d.Topics) { if (t.Id == here || t.Deed == null || string.IsNullOrEmpty(t.Deed.Request) || Math.Abs((now - Store.Time(t.Deed.Time)).TotalHours) > 48) continue; if (best == null || !t.Deed.Good && best.Deed.Good || t.Deed.Good == best.Deed.Good && string.CompareOrdinal(t.Deed.Time, best.Deed.Time) > 0) best = t; } return best;
        }
        /// away: told from another conversation, where "tenta de novo" would not reach it.
        internal string Tell(bool away)
        {
            string s = Lang.T("No pedido “") + Spot.Short(First(Request), 90) + "”, "; if (Did == null || Did.Count == 0) s += Lang.T("não cheguei a fazer nenhum passo."); else s += Talk.List(Did.Count > 6 ? Did.GetRange(Did.Count - 6, 6) : Did) + "."; if (Good) return s + Lang.T(" Terminei, até onde eu vi na tela."); if (!string.IsNullOrEmpty(Question)) return s + Lang.T(" Parei esperando a sua resposta: ") + Question; if (!string.IsNullOrEmpty(Stuck)) s += Lang.T(" Travei aqui: ") + Talk.Lower(Stuck.TrimEnd('.')) + "."; else if (!string.IsNullOrEmpty(Said)) s += " " + Said.TrimEnd('.') + "."; return away ? s : s + Lang.T(" Diga o que faltou, ou “tenta de novo”, e eu continuo daí.");
        }
        /// Is this sentence the answer that was missing? Another request or another question is not.
        public static bool Answers(string text)
        {
            string p = Talk.Plain(text ?? "").Trim(); return p != "" && Talk.Words(p).Count <= 30 && !p.EndsWith("?") && !Reflex.Acts(text) && Reflex.Plan(text) == null && !Regex.IsMatch(p, @"^(?:pode )?(?:continua|continuar|continue|segue|prossiga|go on|keep going|(?:tenta|tente|faz|faca|try)(?: isso)? (?:de novo|outra vez|novamente|again))[ .!]*$") /* asking to go on answers nothing */ && !Regex.IsMatch(p, @"^(?:quem|quando|quanto|quantos|quantas|onde|por ?que|como|o que|oq|que horas|deixa|esquece|esqueca|cancela|nao precisa|obrigad[oa]|valeu|who|when|what|why|how|never mind|forget it)\b");
        }
    }
}
