using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Draws with its own head: it studies the subject the way an illustrator does, writes the shapes, looks at what came out,
    /// says what is wrong and draws again. What it judges worse than before is thrown away. No picture comes ready from anywhere.
    internal static partial class Artist
    {
        internal const string System_ = "Você é um grande ilustrador: anatomia, perspectiva, luz, cor e composição são a sua profissão. Você vai pintar com o mouse num programa simples, então cada forma vira pinceladas de cor lisa.\nPrimeiro pense como artista, em até 120 palavras, depois de \"ESTUDO:\": o que faz alguém reconhecer isso na hora; a pose e o gesto que contam a história; a silhueta; de onde vem a luz; a paleta de 6 a 10 cores.\nDepois escreva só o desenho, em um bloco <svg viewBox=\"0 0 1000 800\">, usando apenas path (com M L C Q Z), ellipse, circle, rect, polygon, polyline e line, cada um com fill e, quando for traço, stroke e stroke-width de 4 ou mais. Sem linearGradient, filtro, imagem, transform, use, style ou opacidade.\nNão calcule a olho o que é relação entre peças: diga a relação nestes atributos, que o programa mede e acerta por você.\nid=\"cabeca\" dá nome a uma peça. em=\"cabeca\" diz em que peça esta encosta ou fica: ela é encostada e vem na frente. atras=\"cabeca\" põe esta atrás daquela.\npar=\"cabeca\" faz a outra igual, espelhada no eixo da cabeca. De cada par (olho, orelha, braço, asa, janela) escreva SÓ UMA e o que está em cima dela com em= (a pupila em=\"olho\"), que é repetido junto. De perfil ou de três quartos, não use par: escreva as duas.\nluz=\"esquerda cima\" no <svg> é de onde vem a luz, uma só para tudo. volume=\"redondo\" (ou \"suave\", ou \"brilhante\" para metal, vidro e olho) dá luz e sombra em degradê à peça: use nas 2 a 6 massas principais, e não desenhe sombra própria nelas. chao=\"sim\" na peça que pisa no chão faz a sombra dela no chão. Uma sombra ou brilho a mais é uma forma própria, em um tom da mesma cor, com tom=\"sombra\" ou tom=\"brilho\" e em= na peça.\nSuperfície: textura=\"tijolo\" (ou madeira, tabuas, grama, pelo, escama, pontos, listras, xadrez, pedra, agua, folhas, ladrilho, estrelas, neve, chuva) cobre a peça com esse material, e degrade=\"#cor\" faz a cor da peça virar essa outra de cima para baixo: céu, mar e parede ficam melhores assim. Use em poucas peças grandes, e não desenhe os tijolos um a um.\nProfundidade: <caixa x y width height fundura=\"40\" fill/> é um bloco visto em perspectiva (casa, prédio, mesa, caixote, livro): você dá só a face da frente e o programa faz as outras até o ponto de fuga, que é fuga=\"500 330\" no <svg>. repete=\"5 90 -20 0.8\" repete a peça 5 vezes, com o que ela leva em cima, cada vez andando 90 e -20 e com 0.8 do tamanho: postes, árvores, janelas, cerca. plano=\"longe\" ou plano=\"meio\" clareia o que está distante.\nTexto, só se o pedido tiver: <text x y font-size text-anchor=\"middle\" fill em=\"placa\">PALAVRA</text>; o programa faz as letras e as centraliza na peça.\nDê id em português a toda peça que tem nome. Coisa com várias peças começa pelo nome dela: arvore tronco, arvore copa. solto=\"sim\" é para o que não encosta em nada.\nTrabalhe em camadas, do fundo para a frente: chão, massas grandes, formas médias, sombras e luzes que faltarem, contorno só onde ajuda, detalhes e olhos por último. De 30 a 60 formas, com números inteiros, sem comentários nem grupos. Curvas de verdade, partes que se ligam, proporções certas, tudo dentro da folha, ocupando quase ela toda.";
        const string Again = "\n\nA imagem mostra como ele ficou de verdade. Olhe como um professor de desenho exigente. Escreva depois de \"CRÍTICA:\", em até 120 palavras, os defeitos que você VÊ: anatomia, proporção, o que está solto, escondido, confuso ou sem graça, e se a ação do pedido está clara. Depois escreva só as linhas que mudam, e nada das que já estão boas:\n12 <path .../>   (refaz a forma 12)\n12+ <path .../>   (põe uma forma nova logo depois da 12, na frente dela)\n12 fora   (tira a forma 12)\nQuem vem depois fica na frente. Se uma forma muda de lugar na ordem, tire de onde está e ponha onde deve.";
        const string Judge = "Você é um professor de desenho. A imagem tem dois desenhos do mesmo pedido, A à esquerda e B à direita. Responda só com a letra do melhor: o que se reconhece mais rápido, com as partes certas e no lugar. Se forem iguais, responda A.";
        // ---- a sheet that already has a drawing
        /// In the middle of a white sheet with the shape of the place, to cover all that was there.
        internal static Bitmap Pad(Bitmap b, int wide, int high) { double k = Math.Max((double)b.Width / wide, (double)b.Height / high); Bitmap o = new Bitmap(Math.Max(16, (int)Math.Round(wide * k)), Math.Max(16, (int)Math.Round(high * k))); using (Graphics g = Graphics.FromImage(o)) { g.Clear(Color.White); g.DrawImage(b, new Rectangle((o.Width - b.Width) / 2, (o.Height - b.Height) / 2, b.Width, b.Height)); } return o; }
        /// One color from end to end: nothing was drawn on it yet.
        internal static bool Bare(Bitmap b) { Dictionary<int, int> many = new Dictionary<int, int>(); int all = 0, top = 0; for (int y = 6; y < b.Height - 6; y += 3) for (int x = 6; x < b.Width - 6; x += 3) { int c = b.GetPixel(x, y).ToArgb(), n; many.TryGetValue(c, out n); many[c] = ++n; if (n > top) top = n; all++; } return top >= all * .995; }
        /// What goes over the drawing that is there. Fresh: the request is another drawing, that has nothing to do with it.
        internal sealed class Touch { public Bitmap Picture; public Color Key; public RectangleF At; public bool Fresh; public string Why; /* Leaf: the pieces as they are after it; Mine: no AI was needed; Undone: it goes back to how the sheet was */ public Album.Leaf Leaf; public bool Mine, Undone; }
        const string Amend_ = "\n\nA folha não está em branco: a imagem mostra o desenho que já está nela, e a folha é a imagem inteira, com o canto de cima à esquerda em 0,0. Olhe o desenho antes de tudo. As linhas finas com números são uma régua para você achar as coordenadas: não fazem parte do desenho.\nSe o pedido é outro desenho, que não tem a ver com esse, responda só: NOVO\nSe o pedido mexe nesse desenho, comece por \"ESTUDO:\" e diga, em até 80 palavras, em que ponto exato da folha fica a parte em que você vai mexer, com as coordenadas dela, de que tamanho tem que ser o que entra, como encosta no que já existe e que luz e cores combinam. Depois escreva o bloco <svg> só com as formas novas, que vão ser pintadas por cima. A forma nova que encosta no que já existe leva em=\"folha\"; o que está em cima dela usa id e em= como sempre. O que já está na folha continua lá: não refaça, não ponha fundo. Para tirar alguma coisa, cubra só ela, com formas finas que seguem o traço dela e com a cor exata do que está atrás de cada pedaço: fora do corpo, a cor do papel; por cima do corpo, a cor do corpo ali.\nPara mudar a cor do que já existe, ou apagar traços finos, não desenhe por cima: antes do <svg>, escreva uma linha por região:\ntroca x1 y1 x2 y2 #antiga #nova\nTudo o que tem a cor antiga dentro desse retângulo passa a ter a nova. Quando é para trocar em toda parte, escreva: troca tudo #antiga #nova\nFaça o retângulo justo, com um pouco de folga, e use mais de uma linha se a mesma coisa tem tons diferentes ou se o fundo muda. Se as trocas bastam, não escreva o <svg>.";
        const string Over_ = "\n\nA imagem mostra a folha com as suas formas novas já por cima do desenho que existia. As linhas finas com números são só uma régua. Olhe como um professor de desenho exigente. Escreva depois de \"CRÍTICA:\", em até 80 palavras, os defeitos que você VÊ no que entrou: lugar, tamanho, encaixe com o que já existia, se tapou o que não devia, se o pedido ficou claro. Depois escreva só as linhas que mudam:\n12 <path .../>   (refaz a forma 12)\n12+ <path .../>   (põe uma forma nova logo depois da 12)\n12 fora   (tira a forma 12)\nPara refazer as trocas de cor, escreva todas de novo, uma por linha: troca x1 y1 x2 y2 #antiga #nova\nSe está bom, não escreva linha nenhuma.";
        const string Swap_ = @"(?im)^[\s`*-]*troca\s+(?:tudo|(\d+)[\s,]+(\d+)[\s,]+(\d+)[\s,]+(\d+))[\s,]+(#[0-9a-f]{6})\b\W*(?:por|para)?\W*(#[0-9a-f]{6})\b";
        /// One color for another inside a corner of the sheet, as a shape made of the very dots that have it. An eye turns blue and a whisker goes away without a patch over it.
        internal static List<Shape> Swaps(string said, Bitmap under, SizeF sheet)
        {
            List<Shape> o = new List<Shape>(); float kx = sheet.Width / under.Width, ky = sheet.Height / under.Height; foreach (Match m in Regex.Matches(said ?? "", Swap_))
            {
                if (o.Count == 24) break; float[] v = { 0, 0, 9999, 9999 }; if (m.Groups[1].Success) for (int i = 0; i < 4; i++) v[i] = Math.Min(9999, float.Parse(m.Groups[i + 1].Value.Length > 4 ? "9999" : m.Groups[i + 1].Value)); Color a = ColorTranslator.FromHtml(m.Groups[5].Value), b = ColorTranslator.FromHtml(m.Groups[6].Value); int x1 = Math.Max(0, (int)(Math.Min(v[0], v[2]) / kx)), x2 = Math.Min(under.Width - 1, (int)(Math.Max(v[0], v[2]) / kx)), y1 = Math.Max(0, (int)(Math.Min(v[1], v[3]) / ky)), y2 = Math.Min(under.Height - 1, (int)(Math.Max(v[1], v[3]) / ky)); Shape s = new Shape(); s.Fill = b;
                for (int y = y1; y <= y2; y++) { int from = -1; for (int x = x1; x <= x2 + 1; x++) { bool has = false; if (x <= x2) { Color c = under.GetPixel(x, y); has = Math.Abs(c.R - a.R) + Math.Abs(c.G - a.G) + Math.Abs(c.B - a.B) < 70; } if (has && from < 0) from = x; if (has || from < 0) continue; float l = (from - .6f) * kx, r = (x + .6f) * kx, t = (y - .6f) * ky, d = (y + 1.6f) * ky; s.Lines.Add(new PointF[] { new PointF(l, t), new PointF(r, t), new PointF(r, d), new PointF(l, d) }); s.Closed.Add(true); from = -1; } }
                if (s.Lines.Count > 0) o.Add(s);
            }
            return o;
        }
        static string Listed(string said) { List<string> l = new List<string>(); foreach (Match m in Regex.Matches(said ?? "", Swap_)) l.Add(m.Value.Trim()); return string.Join("\n", l.ToArray()); }
        /// The colors that are really there, so that it does not have to guess them.
        internal static string Inks(Bitmap b) { Dictionary<int, int> many = new Dictionary<int, int>(); for (int y = 1; y < b.Height; y += 2) for (int x = 1; x < b.Width; x += 2) { int c = b.GetPixel(x, y).ToArgb() & 0xFFFFFF, n; many.TryGetValue(c, out n); many[c] = n + 1; } List<int> l = new List<int>(many.Keys); l.Sort(delegate(int p, int q) { return many[q].CompareTo(many[p]); }); List<Color> o = new List<Color>(); foreach (int c in l) { Color d = Color.FromArgb(c >> 16, c >> 8 & 255, c & 255); if (o.Count == 14 || many[c] < 4) break; if (!o.Exists(delegate(Color e) { return Math.Abs(e.R - d.R) + Math.Abs(e.G - d.G) + Math.Abs(e.B - d.B) < 40; })) o.Add(d); } return string.Join(" ", o.ConvertAll<string>(delegate(Color d) { return "#" + d.R.ToString("X2") + d.G.ToString("X2") + d.B.ToString("X2"); }).ToArray()); }
        /// A background nobody asked for would hide the drawing of the person.
        static List<Shape> Only(List<Shape> l, SizeF sheet, string what) { return Regex.IsMatch(Talk.Plain(what), @"\b(?:fundo|background|ceu|cenario|paisagem|sky)\b") ? l : l.FindAll(delegate(Shape p) { RectangleF b = RectangleF.Intersect(Bounds(p), new RectangleF(0, 0, sheet.Width, sheet.Height)); return b.Width < sheet.Width * .8f || b.Height < sheet.Height * .8f || p.Fill.IsEmpty; }); }
        static Bitmap Over(Bitmap under, List<Shape> l, SizeF sheet) { Bitmap b = new Bitmap(1000, Math.Max(8, (int)Math.Round(1000.0 * under.Height / under.Width))); using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(under, 0, 0, b.Width, b.Height); g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(b.Width / sheet.Width, b.Height / sheet.Height); Fill(g, l); } return b; }
        /// Where the drawing is on the sheet, with room around it: seen from near, a whisker is in its place.
        internal static Rectangle Near(Bitmap b)
        {
            Dictionary<int, int> many = new Dictionary<int, int>(); int paper = 0, top = 0; for (int y = 6; y < b.Height - 6; y += 3) for (int x = 6; x < b.Width - 6; x += 3) { int c = b.GetPixel(x, y).ToArgb(), n; many.TryGetValue(c, out n); many[c] = ++n; if (n > top) { top = n; paper = c; } }
            Color p = Color.FromArgb(paper); int l = b.Width, t = b.Height, r = 0, d = 0; for (int y = 6; y < b.Height - 6; y += 2) for (int x = 6; x < b.Width - 6; x += 2) { Color c = b.GetPixel(x, y); if (Math.Abs(c.R - p.R) + Math.Abs(c.G - p.G) + Math.Abs(c.B - p.B) < 40) continue; l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x); d = Math.Max(d, y); } Rectangle all = new Rectangle(0, 0, b.Width, b.Height); if (r <= l || d <= t) return all; Rectangle box = Rectangle.FromLTRB(l, t, r, d); box.Inflate(Math.Max(20, box.Width / 4), Math.Max(20, box.Height / 4)); box.Intersect(all); return (double)box.Width * box.Height > .7 * b.Width * b.Height || box.Width < 60 || box.Height < 60 ? all : box;
        }
        const string Proof_ = "Você confere a mudança pedida em um desenho. À esquerda está como era, à direita como ficou. Responda sim só se o pedido foi cumprido, a mudança encosta onde deve, sem nada flutuando nem sobrando pedaço do que era para sair, e o resto do desenho não foi estragado. Se não, responda não e, em até 25 palavras, o que está errado e onde.";
        /// Before one line is painted: did it come out as asked, and did it spoil nothing?
        internal static string Fair(string what, Bitmap was, Bitmap now) { using (Bitmap two = new Bitmap(1620, Math.Max(8, 800 * was.Height / was.Width))) using (Graphics g = Graphics.FromImage(two)) { g.Clear(Color.Gray); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(was, 0, 0, 800, two.Height); g.DrawImage(now, 820, 0, 800, two.Height); string said = (Ask(Proof_, "Pedido: " + what, two, 120) ?? "").Trim(); return Regex.IsMatch(said, @"^\W*sim\b", RegexOptions.IgnoreCase) ? null : Spot.Short(Regex.Replace(said, @"^\W*n[ãa]o\W*", "", RegexOptions.IgnoreCase), 220); } } /* null: it is good */
        /// Measured, before anybody is asked: a hat does not cover half of the cat. A mask or a coat does, and that is what they are for.
        internal static string Spoiled(string what, List<Shape> l, List<Shape> dyed, Bitmap under, SizeF sheet) { if (Regex.IsMatch(Talk.Plain(what), @"\b(?:cor|cores|pint\w*|color\w*|troc\w*|mud\w*|transform\w*|apag\w*|tir\w*|remov\w*|substitu\w*|refa\w*|cobr\w*|mascara|capacete|elmo|fantasia|roupa|vestid\w*|armadura|capa|casaco|cobertor|manta|mask|helmet|costume|armou?r|clothes|dress|coat|blanket|fundo|paint|change|remove|replace)\b")) return null; double part = Anatomy.Covered(l.FindAll(delegate(Shape s) { return !dyed.Contains(s); }), under, sheet); return part > .55 ? "as formas novas taparam " + (part * 100).ToString("0") + "% do desenho que já existia; o que entra tem que ser menor e ficar no seu lugar" : null; }
        /// The same picture with a ruler over it: pointing at a place is what an AI does worst.
        static Bitmap Ruled(Bitmap b, SizeF sheet) { Bitmap o = new Bitmap(b); using (Graphics g = Graphics.FromImage(o)) using (Pen p = new Pen(Color.FromArgb(90, 120, 120, 120))) using (Font f = new Font("Segoe UI", 9)) for (int i = 100; i < Math.Max(sheet.Width, sheet.Height); i += 100) { float x = i * b.Width / sheet.Width, y = i * b.Height / sheet.Height; if (i < sheet.Width) { g.DrawLine(p, x, 0, x, b.Height); g.DrawString(i.ToString(), f, Brushes.DimGray, x + 1, 0); } if (i < sheet.Height) { g.DrawLine(p, 0, y, b.Width, y); g.DrawString(i.ToString(), f, Brushes.DimGray, 0, y); } } return o; }
        /// Replaced by the lab, to follow what it thinks.
        internal static Action<string, Bitmap> Trace = delegate { };
        /// Looks at what is on the sheet and draws only what the request adds or changes.
        internal static Func<string, Bitmap, int, Action<string>, Func<bool>, Touch> Amend = delegate(string what, Bitmap page, int looks, Action<string> say, Func<bool> stop)
        {
            Rectangle near = Near(page); using (Bitmap part = page.Clone(near, page.PixelFormat)) { Touch t = Amend_On(what, part, looks, say, stop); if (t.Picture != null) t.At = new RectangleF((near.X + t.At.X * near.Width) / page.Width, (near.Y + t.At.Y * near.Height) / page.Height, t.At.Width * near.Width / page.Width, t.At.Height * near.Height / page.Height); return t; }
        };
        static Touch Amend_On(string what, Bitmap under, int looks, Action<string> say, Func<bool> stop)
        {
            Touch t = new Touch(); what = Spot.Short(Regex.Replace(what ?? "", @"\s+", " ").Trim(), 300); int high = Math.Max(8, (int)Math.Round(1000.0 * under.Height / under.Width)); string box = "0 0 1000 " + high, rule = System_.Replace("0 0 1000 800", box).Replace(" De 30 a 60 formas,", " De 3 a 30 formas,").Replace("tudo dentro da folha, ocupando quase ela toda", "do tamanho certo para o que já está na folha"); Bitmap best = null; try
            {
                say(Lang.T("Olhando o que já está na folha")); SizeF sheet = new SizeF(1000, high), z; List<Shape> l = null; string svg = "<svg viewBox=\"" + box + "\"></svg>"; List<Shape> dyed = new List<Shape>(); string dyes = ""; string inks = "\nAs cores que estão na folha: " + Inks(under); using (Bitmap clean = Over(under, new List<Shape>(), sheet)) using (Bitmap seen = Ruled(clean, sheet)) for (int i = 0; i < 2 && l == null; i++)
                {
                    string said = Ask(rule, "Pedido: " + what + inks + Amend_, seen, 6000) ?? ""; Trace(said, null); if (stop()) return t; if (said.IndexOf("<svg", StringComparison.OrdinalIgnoreCase) < 0 && Regex.IsMatch(said, @"^\W*NOVO\b")) { t.Fresh = true; return t; } List<Shape> k = Anatomy.Lean(Only(Drawn(said, out z, null, Anatomy.Uneven(what)), z, what), under, z, Anatomy.Touching(what)); bool drawn = k.Count > 0; if (!drawn) z = sheet; dyed = Swaps(said, under, z); dyes = Listed(said); if (drawn || dyed.Count > 0) { l = new List<Shape>(dyed); l.AddRange(k); if (drawn) svg = Svg(said); sheet = z; say(Thought(said, "ESTUDO")); }
                }
                if (l == null) { t.Why = Lang.T("Olhei o desenho, mas não consegui montar essa mudança. Não mexi em nada."); return t; } best = Over(under, l, sheet); string wrong = null; using (Bitmap old = Over(under, new List<Shape>(), sheet)) for (int i = 0; ; i++) try
                    {
                        Trace(null, best); wrong = Spoiled(what, l, dyed, under, sheet) ?? Fair(what, old, best); if (wrong != null) Trace("REPROVADO: " + wrong, null); if (wrong == null || i > looks || stop()) break; say(Lang.T("Olhando o desenho com olho crítico")); string said; using (Bitmap seen = Ruled(best, sheet)) said = Ask(rule, "O pedido: " + what + "\n\nQuem conferiu disse que ainda não está bom: " + wrong + (dyes == "" ? "" : "\n\nAs trocas de cor que você fez:\n" + dyes) + "\n\nAs suas formas novas, uma por linha, com o número:\n" + Numbered(svg) + inks + Over_, seen, 3000); Trace(said, null); if (stop()) return t; string next = Patch(svg, said); List<Shape> dye = Swaps(said, under, sheet); if (next == null && dye.Count == 0) continue; if (dye.Count == 0) dye = dyed; next = next ?? svg; List<Shape> k = Anatomy.Lean(Only(Drawn(next, out z, null, Anatomy.Uneven(what)), z, what), under, z, Anatomy.Touching(what)); if (k.Count == 0) z = sheet; k.InsertRange(0, dye); if (k.Count == 0) continue; Bitmap b = Over(under, k, z); say(Thought(said, "CRÍTICA")); if (Better(what, best, b)) { best.Dispose(); best = b; l = k; svg = next; sheet = z; dyed = dye; if (Listed(said) != "") dyes = Listed(said); } else b.Dispose(); if (stop()) return t;
                    }
                    catch (AiError) { break; }
                if (wrong != null) { t.Why = Lang.T("Tentei montar essa mudança, conferi e não ficou boa, então não mexi no desenho. Me diga de outro jeito, ou uma parte de cada vez."); return t; }
                if (stop()) return t; int far = -1; foreach (Color c in new Color[] { Color.FromArgb(255, 0, 255), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 255, 255), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 0, 255) }) { int near = int.MaxValue; foreach (Shape p in l) foreach (Color d in new Color[] { p.Fill, p.Ink }) if (!d.IsEmpty) near = Math.Min(near, Math.Abs(c.R - d.R) + Math.Abs(c.G - d.G) + Math.Abs(c.B - d.B)); if (near > far) { far = near; t.Key = c; } }
                RectangleF at; Clean(l, sheet, t.Key, 16, out at).Dispose(); float side = Math.Max(24, Math.Min(Easel.Side, Math.Max(at.Width / sheet.Width * under.Width, at.Height / sheet.Height * under.Height))); t.Picture = Clean(l, sheet, t.Key, side, out at); t.At = new RectangleF(at.X / sheet.Width, at.Y / sheet.Height, at.Width / sheet.Width, at.Height / sheet.Height); return t;
            }
            catch (AiError e) { t.Why = e.Say; return t; } finally { if (best != null) best.Dispose(); }
        }

        /// Who draws: the AI in use, or the one the person accepted only for this.
        internal static string Who(Thinker t) { return t.Draws != null && t.Draws != t.Use && t.Able(t.Draws) ? t.Draws : t.Use; }
        /// An AI of a few gigabytes knows what things are made of and draws them badly. When there is a key of a big one, it is worth asking, once.
        internal static Func<Thinker, bool> Offer = delegate(Thinker t) { return t.Draws == null && t.Use == Motor.Id && t.Able("gemini"); };
        internal static readonly string Question = Lang.T("Para desenhar, o Gemini faz bem melhor do que a IA deste computador. Só o que você pediu para desenhar e o próprio desenho vão para o Google, pela sua chave. Uso o Gemini nos desenhos?");
        internal static Func<bool> Ready = delegate { return Ai.Ready; };
        /// What it does not draw.
        internal static bool Proper(string what) { return !Regex.IsMatch(Talk.Plain(what ?? ""), @"\b(?:nu|nua|nus|nuas|nude\w*|naked|pelad\w*|sem roupa|sem blusa|sem camisa|porno\w*|porn\w*|sex\w*|erotic\w*|hentai|nsfw|penis|vagina|vulva|topless|seios?|peitos? de fora|bunda|orgia|estupr\w*|lingerie)\b"); }
        internal sealed class Shape { public List<PointF[]> Lines = new List<PointF[]>(); public List<bool> Closed = new List<bool>(); public Color Fill, Ink; public float Width;
            public string Id, On, Twin, Tone, Back, Grain, Text, Way, Of, Nick; public Color Blend; public PointF Vanish; public int Far; public float Deep; public float[] Again; public bool Free; /* Of: whose shadow it is; Nick: the name it was given, that its copies share */ public int Round, Tag; /* Round: 1 soft, 2 round, 3 shiny; Tag: its number in the list the AI sees, 0 when the program made it */ public bool Casts; public PointF Light = new PointF(-.6f, -.8f);
            /// All but the lines and the name.
            internal Shape Twin_() { return new Shape { Fill = Fill, Ink = Ink, Width = Width, On = On, Tone = Tone, Back = Back, Round = Round, Casts = Casts, Light = Light, Grain = Grain, Blend = Blend, Vanish = Vanish, Far = Far, Deep = Deep, Way = Way, Text = Text, Of = Of, Nick = Nick, Free = Free }; }
        }

        // ---- reading what it wrote
        const int Most = 260;
        /// The shapes of an answer. One that was cut in the middle still gives the shapes that arrived whole.
        internal static List<Shape> Read(string said, out SizeF sheet, int most = Most)
        {
            said = BoxBox.Grain.Plain(said); List<Shape> l = new List<Shape>(); sheet = new SizeF(1000, 800); int from = (said ?? "").IndexOf("<svg", StringComparison.OrdinalIgnoreCase); if (from < 0) return l; string s = said.Substring(from); int end = s.IndexOf("</svg", StringComparison.OrdinalIgnoreCase); if (end > 0) s = s.Substring(0, end);
            List<float> box = Numbers(Attr(Regex.Match(s, @"^<svg[^>]*>", RegexOptions.IgnoreCase).Value, "viewBox")); if (box.Count == 4 && box[2] > 10 && box[3] > 10 && box[2] <= 20000 && box[3] <= 20000) sheet = new SizeF(box[2], box[3]); float x0 = box.Count == 4 ? box[0] : 0, y0 = box.Count == 4 ? box[1] : 0;
            string top_ = Regex.Match(s, @"^<svg[^>]*>", RegexOptions.IgnoreCase).Value, way = Attr(top_, "estilo"); PointF light = Anatomy.From(Attr(top_, "luz"), sheet), vanish = Vista.Vanish(Attr(top_, "fuga"), sheet); int tag = 0; Func<string, string> name = delegate(string v) { v = Talk.Plain(v ?? "").Trim(' ', '#'); return v == "" ? null : v; };
            foreach (Match m in Regex.Matches(s, @"<(path|ellipse|circle|rect|polygon|polyline|line|texto|caixa)\b([^<>]*?)/?>", RegexOptions.IgnoreCase))
            {
                tag++; if (l.Count >= most) break; string kind = m.Groups[1].Value.ToLowerInvariant(), a = " " + m.Groups[2].Value; Shape p = new Shape(); p.Tag = tag; p.Light = light; p.Id = name(Attr(a, "id")); p.On = name(Attr(a, "em")); p.Twin = name(Attr(a, "par")); p.Back = name(Attr(a, "atras")); string tone = name(Attr(a, "tom")), round = name(Attr(a, "volume")), floor = name(Attr(a, "chao")); p.Tone = tone == "sombra" || tone == "brilho" ? tone : null; p.Round = round == null || round.StartsWith("n") ? 0 : round == "suave" ? 1 : round == "brilhante" ? 3 : 2; p.Casts = floor != null && !floor.StartsWith("n"); p.Nick = name(Attr(a, "nome")) ?? p.Id; p.Of = name(Attr(a, "de")); p.Grain = BoxBox.Grain.Kind(Attr(a, "textura")); p.Blend = Paint(Attr(a, "degrade"), Color.Empty); string far = name(Attr(a, "plano")), free = name(Attr(a, "solto")); p.Far = far == null ? 0 : far.StartsWith("long") ? 2 : far.StartsWith("mei") ? 1 : 0; p.Free = free != null && !free.StartsWith("n"); p.Vanish = new PointF(vanish.X - x0, vanish.Y - y0); p.Way = way; List<float> again = Numbers(Attr(a, "repete")); if (again.Count > 0) p.Again = new float[] { again[0], again.Count > 1 ? again[1] : 80, again.Count > 2 ? again[2] : 0, again.Count > 3 ? again[3] : 1 }; p.Fill = Paint(Attr(a, "fill"), kind == "line" || kind == "polyline" ? Color.Empty : Color.Black); p.Ink = Paint(Attr(a, "stroke"), Color.Empty); float w; p.Width = Number(Attr(a, "stroke-width"), out w) ? Math.Max(0, Math.Min(200, w)) : 1; if (p.Ink.IsEmpty || p.Width <= 0) p.Ink = Color.Empty; if (p.Fill.IsEmpty && p.Ink.IsEmpty) continue;
                Func<string, float> n = delegate(string k) { float v; return Number(Attr(a, k), out v) ? v : 0; };
                if (kind == "texto") { BoxBox.Grain.Write(p, BoxBox.Grain.Back(Attr(a, "diz")), n("x"), n("y"), n("font-size") <= 0 ? 60 : n("font-size"), Attr(a, "text-anchor"), Attr(a, "letra")); p.Ink = Color.Empty; if (p.Fill.IsEmpty) p.Fill = Color.FromArgb(31, 36, 51); }
                else if (kind == "caixa") { float deep, wide = n("width"), high = n("height"); if (wide <= 0 || high <= 0 || p.Fill.IsEmpty) continue; List<Shape> sides = Vista.Solid(p, n("x") - x0, n("y") - y0, wide, high, Number(Attr(a, "fundura"), out deep) ? deep : 35, p.Vanish); foreach (Shape q in sides) if (q != p) q.Tag = 0; l.AddRange(sides); continue; }
                else if (kind == "path") Follow(Attr(a, "d"), p); else if (kind == "polygon" || kind == "polyline") { List<float> f = Numbers(Attr(a, "points")); List<PointF> o = new List<PointF>(); for (int i = 0; i + 1 < f.Count; i += 2) o.Add(new PointF(f[i], f[i + 1])); Add(p, o, kind == "polygon"); }
                else if (kind == "line") Add(p, new List<PointF> { new PointF(n("x1"), n("y1")), new PointF(n("x2"), n("y2")) }, false);
                else if (kind == "rect") { float x = n("x"), y = n("y"), wide = n("width"), high = n("height"), r = Math.Min(Math.Max(n("rx"), n("ry")), Math.Min(wide, high) / 2); if (wide <= 0 || high <= 0) continue; List<PointF> o = new List<PointF>(); if (r < 1) o.AddRange(new PointF[] { new PointF(x, y), new PointF(x + wide, y), new PointF(x + wide, y + high), new PointF(x, y + high) }); else for (int c = 0; c < 4; c++) for (int i = 0; i <= 8; i++) { double t = Math.PI * (c - 1 + i / 8.0) / 2; o.Add(new PointF((c == 0 || c == 1 ? x + wide - r : x + r) + r * (float)Math.Cos(t), (c == 1 || c == 2 ? y + high - r : y + r) + r * (float)Math.Sin(t))); } Add(p, o, true); }
                else { float rx = kind == "circle" ? n("r") : n("rx"), ry = kind == "circle" ? rx : n("ry"), cx = n("cx"), cy = n("cy"); if (rx <= 0 || ry <= 0) continue; List<PointF> o = new List<PointF>(); for (int i = 0; i < 48; i++) o.Add(new PointF(cx + rx * (float)Math.Cos(Math.PI * i / 24), cy + ry * (float)Math.Sin(Math.PI * i / 24))); Add(p, o, true); }
                if (p.Lines.Count == 0) continue; if (x0 != 0 || y0 != 0) foreach (PointF[] q in p.Lines) for (int i = 0; i < q.Length; i++) q[i] = new PointF(q[i].X - x0, q[i].Y - y0); l.Add(p);
            }
            return l;
        }
        /// The shapes of an answer after the program measured them. notes: what it saw and did not decide alone.
        internal static List<Shape> Drawn(string said, out SizeF sheet, List<string> notes, bool uneven = false) { return Anatomy.Set(Read(said, out sheet), sheet, notes, uneven); }
        static string Measured(List<string> notes) { return notes == null || notes.Count == 0 ? "" : "\n\nMedido pelo programa, com os números da lista:\n- " + string.Join("\n- ", notes.GetRange(0, Math.Min(8, notes.Count)).ToArray()); }
        static void Add(Shape p, List<PointF> o, bool closed) { if (o.Count < 2 || o.Count > 20000) return; foreach (PointF q in o) if (float.IsNaN(q.X) || float.IsNaN(q.Y) || Math.Abs(q.X) > 50000 || Math.Abs(q.Y) > 50000) return; p.Lines.Add(o.ToArray()); p.Closed.Add(closed); }
        internal static string Attr(string tag, string name) { Match m = Regex.Match(tag ?? "", @"\s" + Regex.Escape(name) + "\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')", RegexOptions.IgnoreCase); return !m.Success ? null : m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; }
        static bool Number(string s, out float v) { v = 0; Match m = Regex.Match(s ?? "", @"^\s*([-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?)"); return m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }
        static List<float> Numbers(string s) { List<float> l = new List<float>(); foreach (Match m in Regex.Matches(s ?? "", @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")) { float v; if (float.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) l.Add(v); } return l; }
        static Color Paint(string s, Color none)
        {
            if (s == null) return none; s = s.Trim().ToLowerInvariant(); if (s == "" || s == "none" || s == "transparent") return Color.Empty; Match m = Regex.Match(s, "^#([0-9a-f]{3}|[0-9a-f]{6})$"); if (m.Success) { string h = m.Groups[1].Value; if (h.Length == 3) h = "" + h[0] + h[0] + h[1] + h[1] + h[2] + h[2]; return Color.FromArgb(255, Color.FromArgb(int.Parse(h, NumberStyles.HexNumber))); }
            m = Regex.Match(s, @"^rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$"); if (m.Success) return Color.FromArgb(Math.Min(255, int.Parse(m.Groups[1].Value)), Math.Min(255, int.Parse(m.Groups[2].Value)), Math.Min(255, int.Parse(m.Groups[3].Value))); Color c = Color.FromName(s); return c.IsKnownColor && !c.IsSystemColor ? Color.FromArgb(255, c) : none;
        }
        /// A path of the web, with capitals (places) and small letters (from where it is).
        static void Follow(string d, Shape p)
        {
            List<PointF> now = null; PointF at = new PointF(), first = at, bend = at; char last = ' '; Action<bool> close = delegate(bool shut) { if (now != null) Add(p, now, shut); now = null; };
            foreach (Match m in Regex.Matches(d ?? "", @"([MmLlHhVvCcSsQqTtAaZz])([^MmLlHhVvCcSsQqTtAaZz]*)"))
            {
                char c = m.Groups[1].Value[0], k = char.ToUpperInvariant(c); bool near = c != k; List<float> n = Numbers(m.Groups[2].Value); if (k == 'Z') { close(true); at = first; last = 'Z'; continue; } int need = k == 'H' || k == 'V' ? 1 : k == 'C' ? 6 : k == 'S' || k == 'Q' ? 4 : k == 'A' ? 7 : 2;
                for (int i = 0; i + need <= n.Count; i += need)
                {
                    float bx = near ? at.X : 0, by = near ? at.Y : 0; if (k == 'M' && i == 0) { close(false); at = first = new PointF(n[0] + bx, n[1] + by); now = new List<PointF> { at }; last = 'M'; continue; } if (now == null) now = new List<PointF> { at };
                    PointF to; if (k == 'H') to = new PointF(n[i] + bx, at.Y); else if (k == 'V') to = new PointF(at.X, n[i] + by); else to = new PointF(n[i + need - 2] + bx, n[i + need - 1] + by);
                    if (k == 'C' || k == 'S') { PointF a = k == 'C' ? new PointF(n[i] + bx, n[i + 1] + by) : last == 'C' ? new PointF(2 * at.X - bend.X, 2 * at.Y - bend.Y) : at, b = new PointF(n[i + need - 4] + bx, n[i + need - 3] + by); for (int j = 1; j <= 16; j++) { float t = j / 16f, u = 1 - t; now.Add(new PointF(u * u * u * at.X + 3 * u * u * t * a.X + 3 * u * t * t * b.X + t * t * t * to.X, u * u * u * at.Y + 3 * u * u * t * a.Y + 3 * u * t * t * b.Y + t * t * t * to.Y)); } bend = b; last = 'C'; }
                    else if (k == 'Q' || k == 'T') { PointF a = k == 'Q' ? new PointF(n[i] + bx, n[i + 1] + by) : last == 'Q' ? new PointF(2 * at.X - bend.X, 2 * at.Y - bend.Y) : at; for (int j = 1; j <= 14; j++) { float t = j / 14f, u = 1 - t; now.Add(new PointF(u * u * at.X + 2 * u * t * a.X + t * t * to.X, u * u * at.Y + 2 * u * t * a.Y + t * t * to.Y)); } bend = a; last = 'Q'; }
                    else if (k == 'A') { Arc(now, at, to, n[i], n[i + 1], n[i + 2], n[i + 3] != 0, n[i + 4] != 0); last = 'A'; } else { now.Add(to); last = 'L'; } at = to;
                }
            }
            close(false);
        }
        /// The arc of an ellipse between two places, by the rule of the web.
        static void Arc(List<PointF> o, PointF a, PointF b, double rx, double ry, double turn, bool large, bool sweep)
        {
            rx = Math.Abs(rx); ry = Math.Abs(ry); if (rx < .01 || ry < .01 || a == b) { o.Add(b); return; } double f = turn * Math.PI / 180, cos = Math.Cos(f), sin = Math.Sin(f), dx = (a.X - b.X) / 2.0, dy = (a.Y - b.Y) / 2.0, x = cos * dx + sin * dy, y = cos * dy - sin * dx, over = x * x / (rx * rx) + y * y / (ry * ry); if (over > 1) { rx *= Math.Sqrt(over); ry *= Math.Sqrt(over); }
            double q = Math.Sqrt(Math.Max(0, (rx * rx * ry * ry - rx * rx * y * y - ry * ry * x * x) / (rx * rx * y * y + ry * ry * x * x))) * (large == sweep ? -1 : 1), cx = q * rx * y / ry, cy = -q * ry * x / rx, mx = cos * cx - sin * cy + (a.X + b.X) / 2.0, my = sin * cx + cos * cy + (a.Y + b.Y) / 2.0, t0 = Math.Atan2((y - cy) / ry, (x - cx) / rx), t1 = Math.Atan2((-y - cy) / ry, (-x - cx) / rx), d = t1 - t0; if (sweep && d < 0) d += 2 * Math.PI; if (!sweep && d > 0) d -= 2 * Math.PI; int n = Math.Max(4, (int)Math.Ceiling(Math.Abs(d) * 10)); for (int i = 1; i <= n; i++) { double t = t0 + d * i / n, u = rx * Math.Cos(t), v = ry * Math.Sin(t); o.Add(new PointF((float)(mx + cos * u - sin * v), (float)(my + sin * u + cos * v))); }
        }
        /// The shapes on a white sheet, one over the other.
        internal static Bitmap Show(List<Shape> l, SizeF sheet, Size to)
        {
            float k = Math.Min(to.Width / sheet.Width, to.Height / sheet.Height); Bitmap b = new Bitmap(Math.Max(8, (int)(sheet.Width * k)), Math.Max(8, (int)(sheet.Height * k))); using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(k, k); Fill(g, l);
            }
            if (Square(l)) Flair.Squares(b, b.Width); return b;
        }
        static bool Square(List<Shape> l) { return l.Count > 0 && l[0].Way == "pixel"; }
        internal static void Fill(Graphics g, List<Shape> l)
        {
            foreach (Shape p in l) using (GraphicsPath path = new GraphicsPath(FillMode.Winding))
            {
                for (int i = 0; i < p.Lines.Count; i++) { path.StartFigure(); path.AddLines(p.Lines[i]); if (p.Closed[i]) path.CloseFigure(); } if (!p.Fill.IsEmpty) using (Brush f = new SolidBrush(p.Fill)) { g.FillPath(f, path); if (!p.Blend.IsEmpty) BoxBox.Grain.Paint(g, p, path, false); if (p.Round > 0) Anatomy.Shade(g, p, path); if (p.Grain != null) BoxBox.Grain.Paint(g, p, path, true); } if (!p.Ink.IsEmpty) using (Pen pen = new Pen(p.Ink, p.Width)) { pen.LineJoin = LineJoin.Round; pen.StartCap = pen.EndCap = LineCap.Round; g.DrawPath(pen, path); }
            }
        }

        /// The drawing ready to become strokes: only its own flat colors, because a soft edge is a color nobody asked for and turns into dirt around the shape, and without the empty margins, so that it fills the sheet. A drawing with a background keeps the whole sheet.
        internal static Bitmap Clean(List<Shape> l, SizeF sheet) { RectangleF at; return Clean(l, sheet, Color.White, Easel.Side, out at); }
        static RectangleF Bounds(Shape p) { RectangleF box = RectangleF.Empty; float r = p.Ink.IsEmpty ? 0 : p.Width / 2; foreach (PointF[] w in p.Lines) foreach (PointF q in w) { RectangleF one = new RectangleF(q.X - r, q.Y - r, 2 * r + .1f, 2 * r + .1f); box = box.IsEmpty ? one : RectangleF.Union(box, one); } return box; }
        /// key: what is behind the shapes. at: the part of the sheet that the picture covers.
        internal static Bitmap Clean(List<Shape> l, SizeF sheet, Color key, float side, out RectangleF at)
        {
            bool white = key.ToArgb() == Color.White.ToArgb(); RectangleF all = new RectangleF(0, 0, sheet.Width, sheet.Height), box = RectangleF.Empty; foreach (Shape p in l) if (!white || !p.Ink.IsEmpty || p.Fill.R < 246 || p.Fill.G < 246 || p.Fill.B < 246) /* white on white is not seen */ { RectangleF one = Bounds(p); if (!one.IsEmpty) box = box.IsEmpty ? one : RectangleF.Union(box, one); }
            box.Inflate(sheet.Width * .02f, sheet.Width * .02f); box = RectangleF.Intersect(all, box); if (white && (box.Width < sheet.Width / 20 || box.Height < sheet.Height / 20) || box.Width < 1 || box.Height < 1) box = all; at = box; float k = side / Math.Max(box.Width, box.Height); Bitmap b = new Bitmap(Math.Max(16, (int)Math.Round(box.Width * k)), Math.Max(16, (int)Math.Round(box.Height * k)), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(key); g.SmoothingMode = SmoothingMode.None; g.PixelOffsetMode = PixelOffsetMode.Half; g.ScaleTransform(k, k); g.TranslateTransform(-box.X, -box.Y); Fill(g, l); } if (Square(l)) Flair.Squares(b, sheet.Width * k); return b;
        }

        // ---- thinking
        /// Replaced by the tests: the rule, the text and a picture or null, and what came back.
        internal static Func<string, string, Bitmap, int, string> Ask = delegate(string rule, string text, Bitmap seen, int most)
        {
            List<object> parts = new List<object> { Ai.Map("type", "text", "text", text) }; if (seen != null) using (MemoryStream m = new MemoryStream()) { seen.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); parts.Add(Ai.Map("type", "image", "mime_type", "image/jpeg", "data", Convert.ToBase64String(m.ToArray()))); } string who = Who(Thinker.Now); return Ai.Said(who == Thinker.Now.Use ? Ai.Call(Ai.Smart, rule, parts.ToArray(), null, null, "low", most, 200000) : Ai.By(who, Ai.Smart, rule, parts.ToArray(), null, null, "low", most, 200000));
        };
        const string Tag = @"<(?:path|ellipse|circle|rect|polygon|polyline|line|texto|caixa)\b[^<>]*?/?>";
        /// The shapes one by one, as they were written.
        internal static List<string> Tags(string svg) { List<string> l = new List<string>(); foreach (Match m in Regex.Matches(svg ?? "", Tag, RegexOptions.IgnoreCase)) if (l.Count < Most) l.Add(Regex.Replace(m.Value, @"\s+", " ")); return l; }
        static string Numbered(string svg) { List<string> l = Tags(svg); StringBuilder b = new StringBuilder(); for (int i = 0; i < l.Count; i++) b.Append(i + 1).Append(' ').Append(l[i]).Append('\n'); return b.ToString(); }
        /// The same drawing with only what it asked to change. null when it asked for nothing. The numbers are the ones it saw, whatever the order it answers in.
        internal static string Patch(string svg, string said)
        {
            said = BoxBox.Grain.Plain(said); if (said.IndexOf("<svg", StringComparison.OrdinalIgnoreCase) >= 0) return Svg(said); List<string> l = Tags(svg); List<string>[] after = new List<string>[l.Count + 1]; bool any = false; foreach (string raw in (said ?? "").Split('\n'))
            {
                Match m = Regex.Match(raw, @"^[\s`*-]*(\d{1,3})\s*(\+)?\s*[:.)]?\s*(?:(fora)\b|(" + Tag + "))", RegexOptions.IgnoreCase); int n; if (!m.Success || !int.TryParse(m.Groups[1].Value, out n) || n < 0 || n > l.Count) continue; bool add = m.Groups[2].Success; if (n == 0 && !add) continue; any = true;
                if (m.Groups[3].Success) { if (!add) l[n - 1] = ""; } else if (add) { if (after[n] == null) after[n] = new List<string>(); after[n].Add(m.Groups[4].Value); } else l[n - 1] = m.Groups[4].Value;
            }
            if (!any) return null; StringBuilder b = new StringBuilder(Regex.Match(svg, @"^<svg[^>]*>", RegexOptions.IgnoreCase).Value); for (int i = 0; i <= l.Count; i++) { if (i > 0) b.Append(l[i - 1]); if (after[i] != null) foreach (string x in after[i]) b.Append(x); } return b.Append("</svg>").ToString();
        }
        static string Svg(string said) { said = BoxBox.Grain.Plain(said); int i = (said ?? "").IndexOf("<svg", StringComparison.OrdinalIgnoreCase); if (i < 0) return ""; string s = said.Substring(i); int j = s.IndexOf("</svg>", StringComparison.OrdinalIgnoreCase); if (j > 0) return s.Substring(0, j + 6); j = s.LastIndexOf("/>", StringComparison.Ordinal); return j < 0 ? "" : s.Substring(0, j + 2) + "</svg>"; }
        /// The answer ended before the drawing did: the service has a limit of size, and says nothing when it is reached.
        internal static bool Cut(string said) { return (said ?? "").IndexOf("<svg", StringComparison.OrdinalIgnoreCase) >= 0 && said.IndexOf("</svg>", StringComparison.OrdinalIgnoreCase) < 0 && Tags(Svg(said)).Count > 0; }
        /// Asks for the rest of a drawing that was cut, as many times as it takes to close it, up to three. What was already drawn is never lost.
        static string Rest(string what, string said, Action<string> say, Func<bool> stop)
        {
            if (!Cut(said)) return said; string svg = Svg(said); bool open = true; for (int i = 0; i < 3 && open && !stop(); i++)
            {
                int had = Tags(svg).Count; say(Lang.T("O desenho é grande e a resposta veio em partes. Já são ") + had + Lang.T(" formas, pedindo o resto")); string more; try { more = Ask(System_, "Desenhe: " + what + "\n\nVocê já escreveu estas formas, e a sua resposta foi cortada pelo tamanho:\n" + Numbered(svg) + "\nContinue de onde parou: escreva só as formas que faltam, na ordem, sem repetir nenhuma e sem estudar de novo. Quando o desenho estiver completo, termine com </svg>.", null, 9000) ?? ""; } catch (AiError) { break; }
                open = more.IndexOf("</svg>", StringComparison.OrdinalIgnoreCase) < 0; List<string> l = Tags(more), old = Tags(svg); l.RemoveAll(delegate(string x) { return old.Contains(x); }); if (l.Count == 0) break; svg = svg.Substring(0, svg.LastIndexOf("</svg>", StringComparison.OrdinalIgnoreCase)) + string.Concat(l.ToArray()) + "</svg>";
            }
            return said.Substring(0, said.IndexOf("<svg", StringComparison.OrdinalIgnoreCase)) + svg;
        }
        /// What it said before drawing, in one short line, for the person to follow the thinking.
        internal static string Thought(string said, string mark) { int end = (said ?? "").IndexOf("<svg", StringComparison.OrdinalIgnoreCase); string s = end < 0 ? said ?? "" : said.Substring(0, end); s = Regex.Replace(s, "```\\w*|[*#]+", ""); int i = s.IndexOf(mark, StringComparison.OrdinalIgnoreCase); if (i >= 0) s = s.Substring(i + mark.Length); s = Regex.Replace(s, @"\s+", " ").Trim(' ', ':'); Match m = Regex.Match(s, @"^.{20,}?[.;!?](?=\s|$)"); return Spot.Short(m.Success ? m.Value : s, 140); }
        /// Enough to be a drawing, and not a sheet with nothing on it.
        internal static bool Worth(List<Shape> l, Bitmap b) { if (l.Count < 3) return false; HashSet<int> seen = new HashSet<int>(); int white = 0, all = 0; for (int y = 2; y < b.Height; y += Math.Max(1, b.Height / 40)) for (int x = 2; x < b.Width; x += Math.Max(1, b.Width / 40)) { Color c = b.GetPixel(x, y); all++; if (c.R > 245 && c.G > 245 && c.B > 245) white++; seen.Add(c.ToArgb()); } return seen.Count > 1 && white < all * .985; }
        /// Somebody who was not told what it is looks at it. Without the request in the question, an AI that draws badly does not fool itself.
        static string Sight_; // what was seen the last time
        internal static bool Known(string what, Bitmap b) { return Known(what, b, false); }
        internal static bool Known(string what, Bitmap b, bool all)
        {
            string seen = Ask("Diga só o que você vê de verdade, sem supor.", all ? "O que este desenho mostra? Cite cada coisa que aparece, com a cor e onde está, em até 40 palavras." : "O que este desenho mostra? Responda em uma frase curta.", b, all ? 160 : 80); return Regex.IsMatch(Ask("Você confere se uma descrição fala da mesma coisa que um pedido. Responda só sim ou não.", "Pedido: " + what + "\nQuem viu o desenho, sem saber o pedido, disse: " + Spot.Short(Sight_ = seen ?? "", 300) + (all ? "\nA pessoa reconheceu todos os seres e objetos que o pedido cita? Detalhe de estilo não conta." : "\nA pessoa reconheceu a coisa principal do pedido?"), null, 10) ?? "", @"^\W*sim\b", RegexOptions.IgnoreCase);
        }
        static bool Better(string what, Bitmap a, Bitmap b)
        {
            using (Bitmap two = new Bitmap(1220, 500)) using (Graphics g = Graphics.FromImage(two)) { g.Clear(Color.Gray); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(a, 0, 10, 600, 480); g.DrawImage(b, 620, 10, 600, 480); return Regex.IsMatch(Ask(Judge, "Pedido: " + what, two, 60) ?? "", @"^\W*B\b"); }
        }
        // ---- from near
        const string Closer_ = "\n\nDesta vez a imagem traz o desenho AMPLIADO em quatro partes: 1 em cima à esquerda, 2 em cima à direita, 3 embaixo à esquerda, 4 embaixo à direita, com um pouco de repetição nas bordas. A régua fina mostra as coordenadas da folha. Procure o que só se vê de perto: olho, boca, mão, encaixe entre peças, contorno torto, detalhe que falta. Mude só o que está errado.";
        const string Rows_ = "Você é um professor de desenho. Cada linha numerada da imagem mostra a mesma parte de um desenho de dois jeitos, A à esquerda e B à direita. Para cada linha, em ordem, responda só o número e a letra do melhor, assim: 1 A. Se forem iguais, A.";
        /// The four corners of what was drawn, each with some of the others.
        internal static List<RectangleF> Zones(List<Shape> l, SizeF sheet)
        {
            RectangleF all = RectangleF.Empty, page = new RectangleF(0, 0, sheet.Width, sheet.Height); foreach (Shape s in l) { RectangleF b = Bounds(s); if (b.IsEmpty || b.Width > sheet.Width * .8f) continue; all = all.IsEmpty ? b : RectangleF.Union(all, b); } all = RectangleF.Intersect(all, page); if (all.Width < sheet.Width * .1f || all.Height < sheet.Height * .1f) all = page; float w = all.Width * .56f, h = all.Height * .56f; List<RectangleF> o = new List<RectangleF>(); for (int i = 0; i < 4; i++) o.Add(new RectangleF(i % 2 == 0 ? all.X : all.Right - w, i < 2 ? all.Y : all.Bottom - h, w, h)); return o;
        }
        /// One part, as large as it fits.
        internal static Bitmap Part(List<Shape> l, SizeF sheet, RectangleF of, Size to, bool ruler)
        {
            Bitmap b = new Bitmap(to.Width, to.Height); float k = Math.Min(to.Width / of.Width, to.Height / of.Height), x = of.X - (to.Width / k - of.Width) / 2, y = of.Y - (to.Height / k - of.Height) / 2; using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(k, k); g.TranslateTransform(-x, -y); Fill(g, l); if (ruler) { g.ResetTransform(); using (Pen p = new Pen(Color.FromArgb(80, 120, 120, 120))) using (Font f = new Font("Segoe UI", 9)) for (int i = 50; i < Math.Max(sheet.Width, sheet.Height); i += 50) { float u = (i - x) * k, v = (i - y) * k; if (u > 0 && u < to.Width) { g.DrawLine(p, u, 0, u, to.Height); g.DrawString(i.ToString(), f, Brushes.DimGray, u + 1, 0); } if (v > 0 && v < to.Height) { g.DrawLine(p, 0, v, to.Width, v); g.DrawString(i.ToString(), f, Brushes.DimGray, 0, v); } } } } return b;
        }
        static Bitmap Closer(List<Shape> l, SizeF sheet, List<RectangleF> parts) { Bitmap o = new Bitmap(1410, 1130); using (Graphics g = Graphics.FromImage(o)) using (Font f = new Font("Segoe UI", 20, FontStyle.Bold)) { g.Clear(Color.Gray); for (int i = 0; i < 4; i++) using (Bitmap b = Part(l, sheet, parts[i], new Size(700, 560), true)) { g.DrawImage(b, i % 2 * 710, i / 2 * 570, 700, 560); g.DrawString((i + 1).ToString(), f, Brushes.Crimson, i % 2 * 710 + 660, i / 2 * 570 + 515); } } return o; }
        /// Each change belongs to the part where it is, and each part is judged by itself: a good eye is not lost because the paw got worse. null when nothing got better.
        static string Picked(string what, string svg, string said, List<Shape> was, List<Shape> now, SizeF sheet, List<RectangleF> parts)
        {
            Dictionary<int, List<string>> by = new Dictionary<int, List<string>>(); foreach (string raw in said.Split('\n'))
            {
                Match m = Regex.Match(raw, @"^[\s`*-]*(\d{1,3})\s*(\+)?\s*[:.)]?\s*(?:fora\b|(" + Tag + "))", RegexOptions.IgnoreCase); if (!m.Success) continue; int n = int.Parse(m.Groups[1].Value); RectangleF at = RectangleF.Empty; if (!m.Groups[2].Success) { Shape s = was.Find(delegate(Shape x) { return x.Tag == n; }); if (s != null) at = Bounds(s); } if (m.Groups[3].Success) { SizeF z; List<Shape> one = Read("<svg viewBox=\"0 0 " + sheet.Width.ToString("0") + " " + sheet.Height.ToString("0") + "\">" + m.Groups[3].Value + "</svg>", out z); if (one.Count > 0) at = at.IsEmpty ? Bounds(one[0]) : RectangleF.Union(at, Bounds(one[0])); }
                int zone = 0; float most = -1; for (int i = 0; i < parts.Count; i++) { RectangleF b = RectangleF.Intersect(at, parts[i]); float a = b.Width * b.Height; if (a > most) { most = a; zone = i; } } if (!by.ContainsKey(zone)) by[zone] = new List<string>(); by[zone].Add(raw);
            }
            if (by.Count == 0) return null; List<int> rows = new List<int>(by.Keys); rows.Sort(); string answer; using (Bitmap o = new Bitmap(1010, rows.Count * 410)) using (Graphics g = Graphics.FromImage(o)) using (Font f = new Font("Segoe UI", 18, FontStyle.Bold)) { g.Clear(Color.Gray); for (int i = 0; i < rows.Count; i++) { using (Bitmap a = Part(was, sheet, parts[rows[i]], new Size(500, 400), false)) g.DrawImage(a, 0, i * 410, 500, 400); using (Bitmap b = Part(now, sheet, parts[rows[i]], new Size(500, 400), false)) g.DrawImage(b, 510, i * 410, 500, 400); g.DrawString((i + 1).ToString(), f, Brushes.Crimson, 4, i * 410 + 4); } answer = Ask(Rows_, "Pedido: " + what + "\nSão " + rows.Count + " linhas.", o, 80) ?? ""; }
            StringBuilder good = new StringBuilder(); MatchCollection said_ = Regex.Matches(answer, @"(?:\b(\d)\s*[:.)-]?\s*)?\b([AB])\b"); for (int i = 0; i < rows.Count; i++) { string vote = null; foreach (Match m in said_) if (m.Groups[1].Value == (i + 1).ToString()) vote = m.Groups[2].Value; if (vote == null && said_.Count == 1 && !said_[0].Groups[1].Success) vote = said_[0].Groups[2].Value; if (vote == "B") foreach (string x in by[rows[i]]) good.Append(x).Append('\n'); } return good.Length == 0 ? null : Patch(svg, good.ToString());
        }
        /// What was drawn the last time, piece by piece, for who keeps it.
        internal static Album.Leaf Fresh;
        /// The same drawing with the manner written in it and the words as they were asked for.
        static string Own(string said, string what) { return said == null ? null : Flair.Mark(BoxBox.Grain.Exact(Svg(said), what), what); }
        /// The whole work. looks: how many times it looks at it and tries to do better. say: what goes on, for the bar. The value is the reason when there is no picture.
        internal static Func<string, Size, int, Action<string>, Func<bool>, KeyValuePair<Bitmap, string>> Make = delegate(string what, Size to, int looks, Action<string> say, Func<bool> stop)
        {
            Fresh = null; bool small = Who(Thinker.Now) == Motor.Id; /* it goes on writing numbers until it is told to stop */ Bitmap best = null; string svg = null, study = ""; List<Shape> kept = null; SizeF page = SizeF.Empty; List<string> notes = new List<string>(); KeyValuePair<Bitmap, string> none = new KeyValuePair<Bitmap, string>(null, null); what = Spot.Short(Regex.Replace(what ?? "", @"\s+", " ").Trim(), 300); Veil.Asked = what; try
            {
                if (small) // in steps that it can do: the pieces, then their outlines, and the program glues
                {
                    say(Lang.T("Separando as peças de ") + what); List<Collage.Piece> pieces = Collage.Think(what, stop, say, looks == 0 ? 1 : 2); if (stop()) return none; if (pieces != null)
                    {
                        SizeF sheet; List<Shape> l = Drawn(svg = Own(Collage.Svg(pieces, null), what), out sheet, notes, Anatomy.Uneven(what)); Bitmap b = Show(l, sheet, to); if (Worth(l, b)) { best = b; kept = l; page = sheet; } else b.Dispose(); for (int i = 0; i < looks && best != null && !stop(); i++) try
                            {
                                say(Lang.T("Olhando o desenho com olho crítico")); List<Collage.Piece> next = Collage.Mend(pieces, Ask(Collage.Rule, "O pedido: " + what + "\n\nAs suas peças até aqui:\n" + Collage.Table(pieces) + Collage.Again, best, 700)); if (next == null || stop()) break; Collage.Outline(next, what, stop, say); string text = Own(Collage.Svg(next, null), what); List<string> seen = new List<string>(); l = Drawn(text, out sheet, seen, Anatomy.Uneven(what)); b = Show(l, sheet, to); if (Worth(l, b) && Better(what, best, b)) { best.Dispose(); best = b; kept = l; page = sheet; svg = text; pieces = next; notes = seen; } else b.Dispose();
                            }
                            catch (AiError) { break; }
                    }
                }
                for (int i = 0; i < (small ? looks == 0 ? 0 : 1 : 2) && best == null; i++) { say(Lang.T("Estudando como desenhar ") + what); string said = Ask(System_, "Desenhe: " + what + Flair.Advice(what) + (study == "" ? "" : "\n\nO seu estudo já está pronto:\n" + study + "\n\nNão estude de novo. Escreva agora o bloco <svg> inteiro."), null, small ? 3000 : 9000); if (stop()) return none; if (!small) said = Rest(what, said, say, stop); if (stop()) return none; SizeF sheet; notes.Clear(); List<Shape> l = Drawn(Own(said, what), out sheet, notes, Anatomy.Uneven(what)); Bitmap b = Show(l, sheet, to); if (Worth(l, b)) { best = b; kept = l; page = sheet; svg = Own(said, what); say(Thought(said, "ESTUDO")); } else { b.Dispose(); if ((said ?? "").IndexOf("<svg", StringComparison.OrdinalIgnoreCase) < 0) study = Spot.Short((said ?? "").Trim(), 1500); } } // a light one sometimes stops after the study
                if (best == null) return new KeyValuePair<Bitmap, string>(null, Lang.T("A inteligência artificial em uso não conseguiu montar esse desenho com cor."));
                for (int i = 0; i < looks && !small; i++) try
                    {
                        bool close = i > 0; /* first the whole, then each part from near */ say(close ? Lang.T("Olhando cada parte de perto") : Lang.T("Olhando o desenho com olho crítico")); string said; List<RectangleF> parts = close ? Zones(kept, page) : null; using (Bitmap near = close ? Closer(kept, page, parts) : null) said = Ask(System_, "O pedido: " + what + "\n\nO seu desenho até aqui, uma forma por linha, com o número dela:\n" + Numbered(svg) + Measured(notes) + (close ? Closer_ : "") + Again, near ?? best, 5000); if (stop()) break; string next = Own(Patch(svg, said), what); if (next == null) { if (close) break; continue; } /* it found nothing to change */ SizeF sheet; List<string> seen = new List<string>(); List<Shape> l = Drawn(next, out sheet, seen, Anatomy.Uneven(what)); Bitmap b = Show(l, sheet, to); if (!Worth(l, b)) { b.Dispose(); continue; } say(Thought(said, "CRÍTICA"));
                        if (close && sheet == page && said.IndexOf("<svg", StringComparison.OrdinalIgnoreCase) < 0) { b.Dispose(); string some = Picked(what, svg, said, kept, l, page, parts); if (some == null) continue; next = Own(some, what); seen.Clear(); l = Drawn(next, out sheet, seen, Anatomy.Uneven(what)); b = Show(l, sheet, to); if (Worth(l, b)) { best.Dispose(); best = b; kept = l; page = sheet; svg = next; notes = seen; } else b.Dispose(); } else if (Better(what, best, b)) { best.Dispose(); best = b; kept = l; page = sheet; svg = next; notes = seen; } else b.Dispose(); if (stop()) break;
                    }
                    catch (AiError) { break; } // what it already has is good enough to paint
                if (small && !stop() && !Known(what, best)) { best.Dispose(); return new KeyValuePair<Bitmap, string>(null, Lang.T("Com a IA deste computador, o desenho com cor saiu irreconhecível, então fiz só o contorno. Com o Gemini, em Ajustes, Voz e IA, sai bem melhor.")); }
                string note = null; if (!small && looks > 0 && !stop()) try { say(Lang.T("Conferindo se dá para reconhecer")); bool sure = Known(what, best, true); if (!sure && !stop()) // one more try, with what somebody else saw in it
                    {
                        string said = Ask(System_, "O pedido: " + what + "\n\nQuem olhou o seu desenho sem saber o pedido viu só isto: " + Spot.Short(Sight_ ?? "", 300) + "\nRefaça o que não foi reconhecido e ponha o que faltou, com tamanho e contraste para se ver na hora.\n\nO seu desenho até aqui, uma forma por linha, com o número dela:\n" + Numbered(svg) + Measured(notes) + Again, best, 5000), next = Own(Patch(svg, said), what); if (next != null && !stop()) { SizeF sheet; List<Shape> l = Drawn(next, out sheet, null, Anatomy.Uneven(what)); Bitmap b = Show(l, sheet, to); if (Worth(l, b) && Known(what, b, true)) { best.Dispose(); best = b; kept = l; page = sheet; svg = next; sure = true; } else b.Dispose(); }
                    }
                    if (!sure) note = Lang.T("Mas olhei o resultado sem saber o pedido e não reconheci o que era: não ficou bom. Diga o que mudar que eu mexo nele, ou peça de novo com mais detalhes."); } catch (AiError) { } if (stop()) { best.Dispose(); return new KeyValuePair<Bitmap, string>(null, null); } best.Dispose(); RectangleF part_; Bitmap done_ = Clean(kept, page, Color.White, BoxBox.Grain.Side(kept, page), out part_); Fresh = new Album.Leaf { What = what, Shapes = kept, Sheet = page, Box = part_, Own = done_.Size }; return new KeyValuePair<Bitmap, string>(done_, note);
            }
            catch (AiError e) { if (best != null) best.Dispose(); return new KeyValuePair<Bitmap, string>(null, e.Say); }
        };
    }
    /// The last drawing, as it was left on the sheet, kept so that it can be asked for without its white background.
    internal static class Cutout
    {
        internal const string Name = "ultimo-desenho.png";
        internal static void Keep(string folder, Bitmap sheet, string what) { if (folder == null || sheet == null) return; sheet.Save(Path.Combine(folder, Name), System.Drawing.Imaging.ImageFormat.Png); File.WriteAllText(Path.Combine(folder, Name + ".txt"), what ?? ""); }
        /// Is the sheet still the drawing that I left there?
        internal static bool Same(string folder, Bitmap sheet)
        {
            if (folder == null || sheet == null) return false; string p = Path.Combine(folder, Name); if (!File.Exists(p) || (DateTime.Now - File.GetLastWriteTime(p)).TotalHours > 2) return false; try { using (Bitmap b = new Bitmap(p)) { Runner.Left l = new Runner.Left { What = "x" }; l.See(b); return l.Is("x", sheet, DateTime.Now); } } catch (ArgumentException) { return false; }
        }
        internal static bool Wanted(string text) { string p = Talk.Plain(text ?? ""); return Sketch.Wanted(text) == null && Talk.Words(p).Count <= 16 && Regex.IsMatch(p, @"\b(?:fundo (?:transparente|invisivel)|sem (?:o )?fundo|(?:tir|remov|apag|recort)\w* (?:o |esse |todo o )?fundo|transparent background|(?:without|remove) (?:the )?background)\b") && !Regex.IsMatch(p, @"\b(?:foto|video|print|musica|som|logo|site|como|photo|how)\b"); }
        internal static Reply Answer(string text, string folder, Around a)
        {
            if (folder == null || a.Files.Count > 0 || !Wanted(text)) return null; string p = Path.Combine(folder, Name); if (!File.Exists(p) || (a.Now - File.GetLastWriteTime(p)).TotalHours > 48) return null; Reply r = new Reply(Lang.T("Recortando o desenho…")); r.Mood = Mood.Thinking; r.Later = delegate
            {
                try { string what = File.Exists(p + ".txt") ? File.ReadAllText(p + ".txt") : ""; double gone; using (Bitmap b = new Bitmap(p)) using (Bitmap o = Clear(b, out gone)) { if (o == null || gone < .04) return Lang.T("Esse desenho ocupa a folha inteira, então não sobrou fundo branco para tirar."); string to = Papers.Free(true, Talk.Upper(what == "" ? Lang.T("Desenho") : what) + Lang.T(" sem fundo"), "png"); o.Save(to, System.Drawing.Imaging.ImageFormat.Png); lock (a.Made) a.Made.Add(to); return Lang.T("Pronto, tirei o fundo branco do último desenho. A imagem está em Imagens, Box Box. No Paint ele continua como estava."); } }
                catch (IOException) { return Lang.T("Não consegui guardar a imagem."); } catch (UnauthorizedAccessException) { return Lang.T("Não consegui guardar a imagem."); } catch (ArgumentException) { return Lang.T("O desenho guardado não abriu."); } catch (System.Runtime.InteropServices.ExternalException) { return Lang.T("Não consegui guardar a imagem."); }
            }; return r;
        }
        /// Takes out the white that touches the edge. White inside the drawing, like the shine of a drop, stays. gone: how much of the sheet was background.
        internal static Bitmap Clear(Bitmap from, out double gone)
        {
            int w = from.Width, h = from.Height; gone = 0; if (w < 8 || h < 8) return null; int[] c = new int[w * h]; Rectangle all = new Rectangle(0, 0, w, h); System.Drawing.Imaging.PixelFormat f = System.Drawing.Imaging.PixelFormat.Format32bppArgb; System.Drawing.Imaging.BitmapData d = from.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadOnly, f); try { System.Runtime.InteropServices.Marshal.Copy(d.Scan0, c, 0, c.Length); } finally { from.UnlockBits(d); }
            Func<int, int> low = delegate(int v) { return Math.Min(v >> 16 & 255, Math.Min(v >> 8 & 255, v & 255)); }; bool[] off = new bool[c.Length]; Queue<int> next = new Queue<int>(); Action<int> see = delegate(int i) { if (!off[i] && low(c[i]) >= 246) { off[i] = true; next.Enqueue(i); } }; for (int x = 0; x < w; x++) { see(x); see((h - 1) * w + x); } for (int y = 0; y < h; y++) { see(y * w); see(y * w + w - 1); }
            int n = 0; while (next.Count > 0) { int i = next.Dequeue(), x = i % w; n++; if (x > 0) see(i - 1); if (x < w - 1) see(i + 1); if (i >= w) see(i - w); if (i < c.Length - w) see(i + w); } gone = (double)n / c.Length; int x0 = w, y0 = h, x1 = -1, y1 = -1; int[] o = new int[c.Length];
            for (int i = 0; i < c.Length; i++) { if (off[i]) continue; int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); bool edge = x > 0 && off[i - 1] || x < w - 1 && off[i + 1] || y > 0 && off[i - w] || y < h - 1 && off[i + w]; int v = c[i], a = edge ? Math.Max(1, 255 - low(v)) : 255; if (!edge) { o[i] = v | unchecked((int)0xFF000000); continue; } int t = a << 24; for (int s = 0; s <= 16; s += 8) t |= Math.Max(0, Math.Min(255, ((v >> s & 255) - (255 - a)) * 255 / a)) << s; o[i] = t; }
            if (x1 < 0) return null; Bitmap r = new Bitmap(w, h, f); d = r.LockBits(all, System.Drawing.Imaging.ImageLockMode.WriteOnly, f); try { System.Runtime.InteropServices.Marshal.Copy(o, 0, d.Scan0, o.Length); } finally { r.UnlockBits(d); } x0 = Math.Max(0, x0 - 8); y0 = Math.Max(0, y0 - 8); x1 = Math.Min(w - 1, x1 + 8); y1 = Math.Min(h - 1, y1 + 8); using (r) return r.Clone(new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1), f);
        }
    }
}
