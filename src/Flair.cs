using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The manner of a drawing. The words of the request say it, or else the subject does: a face is not made the way a street is. Each one has what to tell who draws and what the program does by itself.
    internal static class Flair
    {
        static readonly string[][] ways = {
            new string[] { "pixel", @"\b(?:pixel ?art|pixelad[oa]|pixels|8 ?bits?|16 ?bits?)\b", "Estilo pixel art: a folha vira uma grade de 64 quadrados de largura. Use formas grandes e retas, nada mais fino do que 16, poucas cores fortes, silhueta clara e sem volume." },
            new string[] { "colorir", @"\b(?:(?:para|pra) (?:colorir|pintar)|de colorir|so (?:o )?contorno|line ?art|coloring|colouring|outline only)\b", "Estilo página para colorir: cada coisa é uma área fechada, com espaço para pintar dentro. Escreva as formas cheias como sempre: o programa deixa só o contorno. Sem sombra, sem textura, sem detalhe miúdo." },
            new string[] { "lapis", @"\b(?:a lapis|(?:com|de|no) lapis|grafite|preto e branco|esboco|croqui|pencil|charcoal|carvao|black and white|sketchy)\b", "Estilo lápis: só tons de cinza, luz e sombra bem marcadas, contorno fino e escuro onde a forma vira." },
            new string[] { "chapado", @"\b(?:minimalist\w*|flat|chapad[oa]|logotipo|logo|icone|icon|simples|geometric[oa]|basic[oa]|poucos? (?:tracos?|riscos?|linhas?|detalhes?)|few (?:lines|strokes))\b", "Estilo chapado: de 6 a 20 formas geométricas limpas, 3 a 5 cores, muito espaço vazio em volta, sem textura, sem volume e sem contorno." },
            new string[] { "quadrinho", @"\b(?:quadrinhos?|hq|gibi|comics?|cartum|cartoon|desenho animado|manga|anime)\b", "Estilo quadrinho: contorno escuro em volta de cada peça grande, cores fortes e lisas, expressão exagerada, pose com movimento. O contorno quem põe é o programa: não o desenhe." },
            new string[] { "fofo", @"\b(?:fof[oa]s?|fofinh[oa]s?|kawaii|infantil|para crianca|cute|bebe)\b", "Estilo fofo: cabeça grande, com quase metade da altura, corpo pequeno e redondo, olhos grandes, afastados e abaixo do meio do rosto, bochechas rosadas, cores claras, cantos redondos." } };
        internal const string Portrait = "retrato", Land = "paisagem";
        static readonly Regex person = new Regex(@"\b(?:retrato|rosto|pessoa|mulher|homem|menin[oa]|moc[oa]|senhor[a]?|velh[oa]|garot[oa]|crianca|portrait|face of|woman|man|girl|boy)\b"), bust = new Regex(@"\b(?:retrato|rosto|busto|cara de|portrait|face)\b"), land = new Regex(@"\b(?:paisagem|cenario|praia|floresta|cidade|rua|estrada|montanhas?|campo|fazenda|deserto|lago|rio|cachoeira|por do sol|nascer do sol|noite|quarto|sala|cozinha|ceu|jardim|parque|vila|castelo|landscape|beach|forest|city|street|road|mountains?|sunset|night|room|garden)\b");
        /// The name of the manner, "" when the subject asks for none in special.
        internal static string Of(string what) { string s = Talk.Plain(what ?? ""); foreach (string[] w in ways) if (Regex.IsMatch(s, w[1])) return w[0]; return bust.IsMatch(s) ? Portrait : land.IsMatch(s) ? Land : ""; }
        /// What is said to who draws, after the rule that is the same for all.
        internal static string Advice(string what)
        {
            string way = Of(what), s = Talk.Plain(what ?? ""), o = ""; foreach (string[] w in ways) if (w[0] == way) o = "\n" + w[2]; if (bust.IsMatch(s)) o += "\nRetrato de uma pessoa inventada: rosto oval um pouco mais alto do que largo, olhos na metade da altura da cabeça, com a distância de um olho entre eles, base do nariz na metade entre os olhos e o queixo, boca um terço abaixo do nariz, orelhas da linha dos olhos à do nariz. Dê id a cabeca, cabelo atras, cabelo, sobrancelha, olho, iris, pupila, nariz, boca, orelha, pescoco, roupa. O cabelo é uma massa com forma, com 2 ou 3 mechas em outro tom; a sombra do pescoço e a do lado do nariz dão o volume; o fundo é uma cor lisa que faz o rosto saltar."; else if (person.IsMatch(s)) o += "\nPessoa inventada, de corpo inteiro: de 6 a 7 cabeças e meia de altura (criança, 4 a 5), quadril no meio do corpo, mãos na altura do meio da coxa, peso apoiado em um pé, roupa com dobras em outro tom."; if (land.IsMatch(s)) o += "\nCenário: a folha toda pintada, em três distâncias, com a mais longe mais clara e menor (plano=\"longe\", plano=\"meio\" e a da frente sem nada), a linha do horizonte fora do meio, e um caminho para o olho seguir até o assunto."; if (Grain.Wanted(what).Count > 0) o += "\nO pedido tem palavras para aparecer no desenho: escreva-as com <text>, exatamente como foram pedidas, sobre uma peça que as mostre bem."; return o;
        }
        /// The manner goes written in the drawing itself, so that it is still there when a piece is changed days later.
        internal static string Mark(string svg, string what) { string way = Of(what); if (string.IsNullOrEmpty(svg) || way == "" || way == Portrait || way == Land) return svg; return Regex.Replace(svg, @"^<svg\b(?![^>]*\sestilo=)", "<svg estilo=\"" + way + "\"", RegexOptions.IgnoreCase); }
        /// What a manner does to the shapes, after they are all in their places.
        internal static void Dress(List<Artist.Shape> l, SizeF sheet)
        {
            string way = l.Count == 0 ? null : l[0].Way; if (string.IsNullOrEmpty(way)) return; float full = Math.Max(sheet.Width, sheet.Height); for (int i = l.Count - 1; i >= 0; i--)
            {
                Artist.Shape s = l[i]; bool scene = Vista.Scene(s, sheet); if (way == "chapado" || way == "pixel") { s.Round = 0; if (way == "chapado") { s.Grain = null; s.Blend = Color.Empty; } /* flat is flat: no bricks and no fading, whatever was written */ if (way == "pixel" && !s.Ink.IsEmpty) s.Width = Math.Max(s.Width, full / 64); }
                else if (way == "lapis") { s.Fill = Gray(s.Fill); s.Ink = Gray(s.Ink); s.Blend = Gray(s.Blend); if (!s.Fill.IsEmpty && s.Ink.IsEmpty && !scene && s.Tone == null && s.Of == null && s.Text == null && Anatomy.Area(s) > full * full * .0011) { s.Ink = Color.FromArgb(52, 52, 52); s.Width = full * .0045f; } }
                else if (way == "quadrinho") { if (!s.Fill.IsEmpty && s.Ink.IsEmpty && !scene && s.Tone == null && s.Of == null && s.Text == null && Anatomy.Area(s) > full * full * .0011) { s.Ink = Color.FromArgb(28, 26, 38); s.Width = full * .006f; } }
                else if (way == "colorir") { if (s.Tone != null || s.Of != null) { l.RemoveAt(i); continue; } bool eye = !s.Fill.IsEmpty && s.Fill.GetBrightness() < .22f && Anatomy.Area(s) < full * full * .0035; if (eye) { s.Round = 0; continue; } s.Round = 0; s.Grain = null; s.Blend = Color.Empty; if (!s.Fill.IsEmpty) { s.Fill = Color.White; if (!scene || Anatomy.Box(s).Y > sheet.Height * .05f) { s.Ink = Color.FromArgb(24, 24, 28); s.Width = full * .0065f; } } else { s.Ink = Color.FromArgb(24, 24, 28); s.Width = Math.Max(4, Math.Min(s.Width, full * .0065f)); } }
            }
        }
        internal static Color Gray(Color c) { if (c.IsEmpty) return c; int v = (int)Math.Round(.3 * c.R + .59 * c.G + .11 * c.B); return Color.FromArgb(v, v, v); }
        /// Squares: the color in the middle of each one takes all of it.
        internal static void Squares(Bitmap b, float across)
        {
            int n = 64; float each = Math.Max(3, across / n); for (int j = 0; j * each < b.Height; j++) for (int i = 0; i * each < b.Width; i++) { int x0 = (int)(i * each), y0 = (int)(j * each), x1 = Math.Min(b.Width, (int)((i + 1) * each)), y1 = Math.Min(b.Height, (int)((j + 1) * each)); if (x1 <= x0 || y1 <= y0) continue; Color c = b.GetPixel((x0 + x1) / 2, (y0 + y1) / 2); for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) b.SetPixel(x, y, c); }
        }
        // ---- a face
        static Artist.Shape Named(List<Artist.Shape> l, string words) { return l.Find(delegate(Artist.Shape s) { return s.Id != null && !s.Fill.IsEmpty && Regex.IsMatch(s.Id, "^(?:" + words + ")$"); }); }
        /// Where the eyes, the nose and the mouth are in a face seen from the front, told by the measure of people and not by the eye of who wrote the numbers. Only what is far from its place moves, and the exaggerations of a cartoon are left alone.
        internal static void Face(List<Artist.Shape> l)
        {
            Artist.Shape head = Named(l, "cabeca|rosto|face"); if (head == null) return; RectangleF h = Anatomy.Box(head); Artist.Shape eye = Named(l, "olho|olhos|eye"); if (eye == null || h.Height < 40 || h.Height < h.Width * .95f) return; Action<string, float, float, float> put = delegate(string words, float low, float high, float to) { foreach (Artist.Shape s in l.FindAll(delegate(Artist.Shape x) { return x.Id != null && Regex.IsMatch(x.Id, "^(?:" + words + ")(?: 2)?$"); })) { float at = (Anatomy.Middle(s).Y - h.Y) / h.Height; if (at >= low && at <= high || at < 0 || at > 1) continue; Anatomy.Shift(l, s, 0, (to - at) * h.Height); } };
            put("olho|olhos|eye", .42f, .58f, .5f); float e = (Anatomy.Middle(eye).Y - h.Y) / h.Height; put("sobrancelha|sobrancelhas|eyebrow", e - .2f, e - .055f, e - .11f); put("nariz|nose", e + .08f, e + .25f, e + .18f); put("boca|labios|mouth", e + .24f, e + .36f, e + .29f); put("orelha|orelhas|ear", e - .04f, e + .15f, e + .06f);
        }
    }
}
