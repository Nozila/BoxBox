using System;
using System.Collections.Generic;
using System.Drawing;

namespace BoxBox
{
    static partial class Tests
    {
        static Wall Panel__(string id, int x, int y, int w, int h, int bar) { Wall r = Wall.Of(id, x, y, w, h); r.Work = new Rectangle(x, y, w, h - bar); return r; }
        static Rectangle Rect_(string s) { string[] p = s.Trim().Split(' '); return p.Length < 4 ? Rectangle.Empty : new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3])); }
        static Point Spot_(string s) { string[] p = s.Trim().Split(' '); return new Point(int.Parse(p[0]), int.Parse(p[1])); }

        /// Two monitors, or three, that do not exist here: the way of what is dragged, where the person is and where a notice goes.
        static void Span_()
        {
            // casa: 1920x1080 at 100%; alto: 3840x2160 at 200% on the right and higher up; pé: standing on the left, at 125%
            Wall home = Panel__("casa", 0, 0, 1920, 1080, 48), tall = Panel__("alto", 1920, -600, 3840, 2160, 96), standing = Panel__("pé", -1080, -420, 1080, 1920, 60); Wall[] all = { home, tall, standing }; Rectangle[] walls = Span.Areas(all); Rectangle desk = Rectangle.Union(Rectangle.Union(walls[0], walls[1]), walls[2]);
            Table("em qual monitor está o ponto", new string[] { "0 0|0", "1919 1079|0", "1920 0|1", "1920 -600|1", "5759 1559|1", "5760 0|-1", "-1 0|2", "-1080 -420|2", "-1080 1499|2", "-1080 1500|-1", "500 -1|-1", "500 1080|-1" }, delegate(string s) { return Span.On(walls, Spot_(s)).ToString(); });
            Table("ponto que não existe vai para o lugar mais perto que existe", new string[] { "10 10|10,10", "500 -30|500,0", "500 1200|500,1079", "1900 -300|1920,-300", "9000 0|5759,0", "-1081 1501|-1080,1499", "-5000 -5000|-1080,-420" }, delegate(string s) { Point p = Span.Near(walls, Spot_(s)); return p.X + "," + p.Y; }); Check("sem monitor nenhum, o ponto fica como está", Span.Near(new Rectangle[0], new Point(5, 6)) == new Point(5, 6));

            foreach (string t in new string[] { "100 100 1800 1000", "1800 900 5700 1500", "5700 -590 10 1070", "-1070 1490 5750 -590", "-1 1400 1920 1550", "1919 0 1920 0", "300 300 300 300" })
            {
                Rectangle q = Rect_(t); Point from = new Point(q.X, q.Y), to = new Point(q.Width, q.Height); List<Point> way = Span.Route(walls, from, to); bool cross = Span.On(walls, from) != Span.On(walls, to), on = way.TrueForAll(delegate(Point p) { return Span.On(walls, p) >= 0; }), same = way.TrueForAll(delegate(Point p) { Point back = new Point(desk.X + (int)((long)Hands.Scale(p.X, desk.X, desk.Width) * desk.Width / 65536), desk.Y + (int)((long)Hands.Scale(p.Y, desk.Y, desk.Height) * desk.Height / 65536)); return back == p; });
                Check("arrastar de " + from + " para " + to + ": sempre sobre um monitor, e termina no lugar exato (" + way.Count + " passos)", on && way[way.Count - 1] == to && way.Count >= 16 && way.Count <= 48 && (cross || way.Count == 16)); Check("e o Windows devolve cada passo no mesmo pixel: " + t, same);
            }
            Check("para longe, o passo é curto", Span.Route(walls, new Point(100, 500), new Point(3700, 500)).Count == 40); Check("lugar fora dos monitores não tem caminho", Span.Route(walls, new Point(500, 1200), new Point(10, 10)) == null && Span.Route(walls, new Point(10, 10), new Point(6000, 0)) == null); List<Point> blind = Span.Route(new Rectangle[0], new Point(10, 10), new Point(170, 330)); Check("sem saber dos monitores, vai em linha reta, como antes", blind.Count == 16 && blind[7] == new Point(90, 170) && blind[15] == new Point(170, 330));
            Table("de um programa para outro, só o que sai de uma pasta", new string[] { "explorer sim|sim", "explorer não|sim", "Explorer.EXE não|sim", "chrome não|não", "chrome sim|sim", " não|não" }, delegate(string s) { return Span.May(s.Substring(0, s.LastIndexOf(' ')), s.EndsWith("sim")) ? "sim" : "não"; }); Check("programa sem nome não arrasta para outro", !Span.May(null, false));

            // letting go only where it was asked
            Func<int, string> drop = delegate(int right) { int tries = 0, drops = 0, cancels = 0; Point here = new Point(100, 500), fell = here; List<Point> way = Span.Route(walls, here, new Point(3700, 500)); Carry.End end = Carry.Go(here, way, delegate(Point p) { here = p; }, delegate { return false; }, delegate { return true; }, delegate { return true; }, delegate { return ++tries >= right; }, delegate { }, delegate { cancels++; }, delegate { drops++; fell = here; }); return end + " " + fell.X + "," + fell.Y + " " + drops + cancels; };
            Check("chegou ao outro monitor: solta lá: " + drop(1), drop(1) == "Dropped 3700,500 10"); Check("chegou na segunda tentativa: solta lá também", drop(2) == "Dropped 3700,500 10"); Check("não chegou: devolve ao lugar: " + drop(9), drop(9) == "Missed 100,500 10");

            // where the person is: window in front ; mouse
            Table("em qual monitor a pessoa está", new string[] { "10 10 800 600;3000 0|0", "2000 0 800 600;10 10|1", "-1000 0 500 500;10 10|2", "1500 0 1000 500;10 10|1", "1200 0 1000 500;3000 10|0", ";3000 10|1", ";-5 0|2", ";500 -30|0", ";|0", "9000 9000 50 50;3000 10|1", "-32000 -32000 160 28;-5 0|2" }, delegate(string s) { string[] p = s.Split(';'); return Span.Person(all, Rect_(p[0]), p[1] == "" ? (Point?)null : Spot_(p[1])).ToString(); });
            Check("sem o principal na lista, vale o primeiro; sem nenhum, nada", Span.Person(new Wall[] { standing }, Rectangle.Empty, null) == 0 && Span.Person(new Wall[0], Rectangle.Empty, new Point(1, 1)) == -1); Check("o principal não precisa ser o primeiro da lista", Span.Person(new Wall[] { standing, tall, home }, Rectangle.Empty, null) == 2);

            // where our windows go, in the scale of each one: the question 420x196 and the notice 480x48, at 100%, 200% and 125%
            double[] scale = { 1, 2, 1.25 }; for (int i = 0; i < 3; i++) { double z = scale[i]; Size q = new Size((int)(420 * z), (int)(196 * z)), n = new Size((int)(480 * z), (int)(48 * z)); Point c = Span.Corner(all[i].Work, q, (int)(20 * z)), t = Span.Top(all[i].Work, n, (int)(8 * z)); Check("a pergunta cabe inteira em " + all[i].Id + ", sem cobrir a barra: " + c, all[i].Work.Contains(new Rectangle(c, q)) && c.X + q.Width == all[i].Work.Right - (int)(20 * z) && c.Y + q.Height == all[i].Work.Bottom - (int)(20 * z)); Check("o aviso fica no alto e no meio de " + all[i].Id + ": " + t, all[i].Work.Contains(new Rectangle(t, n)) && Math.Abs(t.X - all[i].Work.X - (all[i].Work.Right - t.X - n.Width)) <= 1 && t.Y == all[i].Work.Y + (int)(8 * z)); }
            Rectangle small = new Rectangle(1920, 100, 300, 150); Check("em um monitor pequeno demais, começa na borda dele e não no vizinho", Span.Corner(small, new Size(420, 196), 20) == new Point(1920, 100) && Span.Top(small, new Size(480, 200), 8) == new Point(1920, 100)); Check("escala do monitor vira número", Pixels.Of(144, 96) == 1.5 && Pixels.Of(0, 96) == 1 && Pixels.Scale(0, 0) >= .25);

            // the notice goes after the person, but not at once
            Heel h = new Heel(); Check("o aviso não foge de quem só passou pelo outro monitor", !h.Step("casa", "alto", 0) && !h.Step("casa", "alto", 1000) && !h.Step("casa", "casa", 1100) && !h.Step("casa", "alto", 1300) && !h.Step("casa", "alto", 2400)); Check("quem ficou lá leva o aviso, uma vez", h.Step("casa", "alto", 2600) && !h.Step("alto", "alto", 2700)); Check("mudar de monitor no meio começa a conta de novo", !h.Step("casa", "alto", 5000) && !h.Step("casa", "pé", 6100) && !h.Step("casa", "pé", 7000) && h.Step("casa", "pé", 7400) && !h.Step("casa", null, 9999));
            Wall[] real = Walls.Ask(); Check("a parte livre fica dentro de cada monitor daqui", Array.TrueForAll(real, delegate(Wall w) { return w.Work.Width > 0 && w.Area.Contains(w.Work); }));
        }
    }
}
