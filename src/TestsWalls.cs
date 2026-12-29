using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static KeyValuePair<string, Wall[]> Desk_(string name, params Wall[] l) { return new KeyValuePair<string, Wall[]>(name, l); }
        /// More than one monitor, in arrangements that do not exist here: which one is shown, where a touch falls, and what happens when one of them leaves in the middle.
        static void Walls_()
        {
            Wall main = Wall.Of("casa", 0, 0, 1920, 1080); foreach (KeyValuePair<string, Wall[]> x in new KeyValuePair<string, Wall[]>[] { Desk_("um só", main), Desk_("à direita, 150%", main, Wall.Of("b", 1920, 0, 3840, 2160)), Desk_("à esquerda, com posição negativa, 125%", main, Wall.Of("b", -2560, -200, 2560, 1440)), Desk_("em cima", main, Wall.Of("b", 200, -1440, 2560, 1440)), Desk_("um em pé e outro embaixo", main, Wall.Of("b", -1080, -420, 1080, 1920), Wall.Of("c", 300, 1080, 1366, 768)) })
            {
                Rectangle all = x.Value[0].Area; foreach (Wall w in x.Value) all = Rectangle.Union(all, w.Area); string bad = ""; Walls here = Walls.None.Next(x.Value); for (int n = 0; n < here.All.Length; n++) { Rectangle r = here.All[n].Area; foreach (Point p in new Point[] { new Point(0, 0), new Point(r.Width - 1, 0), new Point(0, r.Height - 1), new Point(r.Width - 1, r.Height - 1), new Point(r.Width / 3, r.Height / 7), new Point(-50, 99999) })
                {
                    // Windows takes the mouse in 65536 parts of the whole desktop and goes back to pixels: it has to be the very same one, and of the monitor that was touched
                    Point to = Act_.Place(r, p.X, p.Y), back = new Point(all.X + (int)((long)Hands.Scale(to.X, all.X, all.Width) * all.Width / 65536), all.Y + (int)((long)Hands.Scale(to.Y, all.Y, all.Height) * all.Height / 65536)); if (back != to || !r.Contains(back)) bad += " " + here.All[n].Id + p + "=" + back; }
                }
                Check("o toque cai no pixel certo de cada monitor, " + x.Key + bad, bad == "" && here.All[0].Id == "casa");
            }

            // the list
            Wall left = Wall.Of("pé", -1080, -420, 1080, 1920), right = Wall.Of("tv", 1920, 0, 1920, 1080); Walls a = Walls.None.Next(new Wall[] { right, left, main }); Check("o principal vem primeiro, e os outros da esquerda para a direita", a.Set == 1 && a.All.Length == 3 && a.All[0] == main && a.All[1] == left && a.All[2] == right && a.Number(1) == 2 && a.Number(2) == 3); Check("nada mudou, é a mesma lista", a.Next(new Wall[] { main, Wall.Of("tv", 1920, 0, 1920, 1080), left }) == a);
            Walls b = a.Next(new Wall[] { main, right }); Check("saiu um: os outros guardam o número", b.Set == 2 && b.All.Length == 2 && b.Number(1) == 3 && b.Find(3) == 1 && b.Find(2) == -1); Check("e quem via um dos que ficaram continua nele", b.Pick(2, 1, "tv") == 1); Check("quem via o que saiu vai para o principal", b.Pick(1, 1, "pé") == 0); Check("com a lista em dia vale o que foi pedido", b.Pick(1, 2, "casa") == 1 && b.Pick(9, 2, "tv") == 0 && b.Pick(1, 0, "casa") == 1); Walls c = b.Next(new Wall[] { left, main, right }); Check("voltou: recebe o número que tinha", c.Set == 3 && c.Number(1) == 2);
            Walls moved = b.Next(new Wall[] { main, Wall.Of("tv", 1920, 0, 1280, 720) }); Check("mudou de tamanho também conta como outra lista", moved.Set == 3 && moved.Pick(0, 2, "tv") == 1); Walls none = b.Next(new Wall[0]); Check("sem monitor nenhum, não há o que mostrar", none.All.Length == 0 && none.Set == 3 && none.Pick(0, 3, "casa") == -1 && none.Pick(0, 0, null) == -1); Walls round = a; for (int i = 0; i < 255; i++) round = round.Next(i % 2 == 0 ? new Wall[] { main } : new Wall[] { main, left }); Check("a conta das listas dá a volta sem passar pelo zero", round.Set == 1);
            Func<string, bool> fine = delegate(string s) { return Act_.Read(Ai.Js().DeserializeObject(s)) != null; }; Check("o toque pode dizer de qual monitor é", Act_.Read(Ai.Js().DeserializeObject("[[\"m\",5,6,2]]"))[0].Wall == 2 && Act_.Read(Ai.Js().DeserializeObject("[[\"m\",5,6]]"))[0].Wall == -1 && !fine("[[\"m\",5,6,-1]]") && !fine("[[\"m\",5,6,\"a\"]]") && !fine("[[\"m\",5,6,1,1]]"));

            // a whole session
            Wall one = Wall.Of("casa", 0, 0, 320, 200), two = Wall.Of("pé", -120, -40, 120, 240); using (Seat_ s = new Seat_(new Wall[] { one, two }))
            {
                s.Enter(); int n = 0; Func<int, int, int, byte[]> look = delegate(int round_, int which, int set) { s.Say("look", "\"k\":" + round_ + ",\"a\":0,\"m\":" + which + ",\"s\":" + set); return s.Raw; }; Func<string, int, string> touch = delegate(string l, int set) { s.Hand.Did.Clear(); object said = s.Say("touch", "\"n\":" + n++ + ",\"s\":" + set + ",\"do\":" + l); return s.Hand.All + "|" + (Ai.Get(said, "no") ?? ""); }; Func<byte[], int, int, bool> size = delegate(byte[] x, int w, int h) { return x != null && BitConverter.ToUInt16(x, 12) == w && BitConverter.ToUInt16(x, 14) == h; };
                byte[] f = look(1, 0, 0); int now = f[27]; Check("o quadro diz qual monitor é, quantos há e de qual lista", size(f, 320, 200) && f[25] == 2 && f[26] == 0 && now > 0); object told = s.Say("walls", ""); object[] list = Ai.List(Ai.Get(told, "walls")); Check("a página recebe o lugar de cada um, sem nome nem série", Convert.ToInt32(Ai.Get(told, "set")) == now && list.Length == 2 && Ai.Js().Serialize(list[1]) == "[2,-120,-40,120,240,0]"); s.Go("walls", "{\"key\":\"x\"}"); Check("e só na sessão certa", s.Code == 409);
                f = look(2, 1, now); Check("escolheu o de pé, vê o de pé", size(f, 120, 240) && f[26] == 1); string got = touch("[[\"m\",10,30,1],[\"d\",0],[\"u\",0]]", now); Check("o toque cai nele, à esquerda e acima do principal: " + got, got == "m-110,-10 d0 u0|"); got = touch("[[\"m\",10,30,0]]", now); Check("um toque que ainda era do outro cai no outro: " + got, got == "m10,30|"); got = touch("[[\"m\",10,30]]", 0); Check("página antiga: vale o monitor que está na tela: " + got, got == "m-110,-10|");
                touch("[[\"d\",0]]", now); s.Hand.Did.Clear(); s.Walls = new Wall[] { one }; Thread.Sleep(300); f = look(2, 1, now); int then = f[27]; Check("tiraram o monitor no meio: mostra o que ficou", size(f, 320, 200) && f[25] == 1 && f[26] == 0 && then != now); Check("e solta o botão que estava apertado", s.Hand.All == "u0"); got = touch("[[\"m\",10,30,1],[\"d\",0],[\"u\",0]]", now); Check("toque mirado no que saiu não clica em nada: " + got, got == "|moved"); got = touch("[[\"t\",\"oi\"]]", now); Check("mas o que é escrito passa: " + got, got == "toi|");
                s.Walls = new Wall[0]; Thread.Sleep(300); f = look(2, 0, then); Check("sem nenhum monitor, avisa em vez de mostrar uma imagem velha", (f[1] & Frame_.Dark) != 0 && f[25] == 0 && f[27] != then); got = touch("[[\"m\",1,1,0],[\"d\",0]]", f[27]); Check("e não clica: " + got, got == "|none"); s.Walls = new Wall[] { one, two }; Thread.Sleep(300); f = look(3, 0, f[27]); Check("religou, a imagem volta", size(f, 320, 200) && (f[1] & Frame_.Dark) == 0 && f[25] == 2);
            }
            Wall[] real = Walls.Ask(); Check("lê os monitores deste computador: " + real.Length, real.Length == 0 || Array.FindAll(real, delegate(Wall w) { return w.Main; }).Length == 1 && Array.TrueForAll(real, delegate(Wall w) { return w.Area.Width > 0 && w.Id != ""; }) && Walls.Ask() == real);
        }
    }
}
