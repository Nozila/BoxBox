using System;
using System.Collections.Generic;
using System.Drawing;

namespace BoxBox
{
    static partial class Tests
    {
        /// A drawing takes the time of what was asked for: few lines are quick, many details take longer, and the time left is told.
        static void Pacing_()
        {
            Table("quanto capricho o pedido pede", new string[] { "Desenha uma casa com telhado no Paint, poucos traços|0", "desenha um gato bem simples|0", "desenha um rabisco de um sol|0", "desenha um gato|1", "desenha uma casa com telhado|1", "desenha um castelo com muitos detalhes|2", "desenha um dragão detalhado|2", "desenha um leão realista|3", "draw a cat, few lines|0" }, delegate(string s) { return Easel.Depth(s).ToString(); });
            Table("dizer o capricho não é outra tarefa", new string[] { "desenha um gato no Paint, poucos traços|sim", "desenha um gato, bem simples|sim", "desenha um gato em poucos traços no paint|sim", "desenha um gato no paint com muitos detalhes, por favor|sim", "desenha um gato no paint e salva|não", "desenha um gato, poucos traços, e manda para o Rafa|não" }, delegate(string s) { return Sketch.Whole(s, "um gato") ? "sim" : "não"; });
            List<string> line = new List<string>(); bool stops = Amid.Take("desenha uma casa no Paint", "na verdade, desenha uma árvore", line); Check("mudar de desenho no meio para o de antes e começa o outro", Deed.Amends("na verdade, desenha uma árvore") && stops && line.Count == 1 && line[0] == "desenha uma árvore"); line.Clear(); stops = Amid.Take("clica em Azul", "na verdade, em vez de azul pode ser verde", line); Check("e a correção do que está sendo feito continua sendo correção", stops && line.Count == 1 && line[0].Contains("Azul") && line[0].Contains("verde"));
            Check("quem desenha fica sabendo do capricho, uma vez só", Easel.Asked("um gato", Easel.Few) == "um gato, em poucos traços" && Easel.Asked("um gato simples", Easel.Few) == "um gato simples" && Easel.Asked("um gato", Easel.Usual) == "um gato" && Flair.Of(Easel.Asked("uma casa", Easel.Few)) == "chapado");
            Func<string, Bitmap> house = delegate(string what) { SizeF z; RectangleF at; List<Artist.Shape> l = Artist.Drawn(Flair.Mark(MarkSheet.House_, what), out z, null); return Artist.Clean(l, z, Color.White, Easel.Side, out at); };
            using (Bitmap rich = house("uma casa")) using (Bitmap plain = house("uma casa, em poucos traços"))
            {
                Easel old = Easel.Plan(rich), usual = Easel.Plan(rich, Color.Empty, false, Easel.Usual), quick = Easel.Plan(plain, Color.Empty, false, Easel.Few), real = Easel.Plan(rich, Color.Empty, false, Easel.Real); Func<Easel, string> tell = delegate(Easel e) { return e.Coats.Count + " camadas, " + e.Count + " riscos, " + e.Left(0).ToString("0") + " s"; };
                Check("casa cheia de textura cabe no tempo: antes " + tell(old) + "; agora " + tell(usual), usual.Left(0) <= Easel.Budget(Easel.Usual) * 1.25 && usual.Coats.Count < old.Coats.Count); Check("em poucos traços é rápida: " + tell(quick), quick.Left(0) <= Easel.Budget(Easel.Few) * 1.25 && quick.Coats.Count <= 60); Check("realista leva mais tempo e tem mais camadas: " + tell(real), real.Left(0) >= usual.Left(0) && real.Coats.Count >= usual.Coats.Count);
                using (Bitmap a = new Bitmap(rich, usual.Wide, usual.High)) using (Bitmap b = new Bitmap(plain, quick.Wide, quick.High)) Check("e as cores continuam no lugar: " + usual.Alike(a).ToString("0.00") + " e " + quick.Alike(b).ToString("0.00"), usual.Alike(a) > .7 && quick.Alike(b) > .8);
                using (Bitmap before = old.Show()) { int was = old.Coats.Count; old.Join(); int off = 0, all = 0; using (Bitmap after = old.Show()) for (int y = 0; y < old.High; y += 3) for (int x = 0; x < old.Wide; x += 3) { all++; if (before.GetPixel(x, y) != after.GetPixel(x, y)) off++; } Check("juntar camadas da mesma cor não muda o desenho: de " + was + " para " + old.Coats.Count + ", " + off + " de " + all + " pontos", old.Coats.Count < was && off * 500 <= all); }
                double guess = quick.Left(3); for (int i = 0; i < 3; i++) quick.Took(quick.Coats[i], 4, 3); double slow = quick.Left(3); quick.Trim(3, 20); Check("computador mais lento é medido nas primeiras camadas, e o plano encolhe: " + guess.ToString("0") + " s, " + slow.ToString("0") + " s, " + quick.Left(3).ToString("0") + " s", slow > guess * 1.5 && quick.Left(3) < slow && quick.Coats.Count > 3);
            }
            using (Bitmap b = new Bitmap(640, 480)) // two eyes are small and are never what is left out
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) { g.Clear(Color.White); g.FillEllipse(Brushes.Orange, 170, 90, 300, 300); g.FillEllipse(Brushes.Black, 250, 190, 26, 36); g.FillEllipse(Brushes.Black, 364, 190, 26, 36); } Easel e = Easel.Plan(b, Color.Empty, false, Easel.Few); e.Trim(0, 1); Check("sem tempo nenhum, os olhos ficam", e.Coats.Exists(delegate(Coat c) { return c.Ink.R + c.Ink.G + c.Ink.B < 60; }) && e.Coats.Exists(delegate(Coat c) { return c.Ink.R > 200; }));
            }
            Check("o tempo é dito como gente diz: " + Easel.Say(3) + ", " + Easel.Say(38) + ", " + Easel.Say(70) + ", " + Easel.Say(170), Easel.Say(38) == "40 s" && Easel.Say(70) == "1 minuto" && Easel.Say(170) == "3 minutos");
        }
    }
}
