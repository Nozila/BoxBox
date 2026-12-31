using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// What answers to the hand and to the voice: the mouse and the microphone of the desk, the covers of the menu and the way to a camera.
        static void Touch_()
        {
            Polls.Count c = new Polls.Count(); for (int i = 0; i < 200; i++) c.Take(i / 1000.0); Check("taxa medida: menos de um quarto de segundo não diz nada", c.Hertz == 0 && c.Moving(.2)); for (int i = 200; i < 1000; i++) c.Take(i / 1000.0); Check("taxa medida: mil avisos por segundo (" + c.Hertz + ")", Math.Abs(c.Hertz - 1000) <= 8); for (int i = 0; i < 60; i++) c.Take(1 + i / 100.0); Check("taxa medida: a mão mais devagar não baixa o que já foi medido agora", c.Hertz >= 990);
            c = new Polls.Count(); for (int i = 0; i < 40; i++) c.Take(i * .2); Check("taxa medida: movimento picado não vira taxa", c.Hertz == 0 && !c.Moving(8)); c = new Polls.Count(); for (int i = 0; i < 125; i++) c.Take(i / 125.0); Check("taxa medida: 125 por segundo (" + c.Hertz + ")", Math.Abs(c.Hertz - 125) <= 5);
            double at = 0, v = 0, most = 0; for (int i = 0; i < 30; i++) { at = Ui.Sway(at, ref v, 14); most = Math.Max(most, at); } bool held = most <= 9 && at > 4; for (int i = 0; i < 120; i++) at = Ui.Sway(at, ref v, 0); Check("mouse do desenho: vai com a mão, não passa da linha e volta ao lugar", held && Math.Abs(at) < .05 && Math.Abs(v) < .05);
            Dictionary<int, int> slots = new Dictionary<int, int>(); List<int> over = Ui.Placed(new int[] { 1, 2, 3, 4, 5, 6, 7 }, slots); Check("mouse do desenho: cinco botões com linha, os outros à parte e na ordem", slots.Count == 5 && over.Count == 2 && over[0] == 6 && over[1] == 7 && new HashSet<int>(slots.Values).Count == 5);
            Check("voz: silêncio, baixo, bom e estourando", Decibel.Judge(Decibel.Of(0)) == 0 && Decibel.Judge(Decibel.Of(.01)) == 1 && Decibel.Judge(Decibel.Of(.2)) == 2 && Decibel.Judge(Decibel.Of(.95)) == 3 && Close_(Decibel.Of(1), 0) && Close_(Decibel.Part(1), 1) && Decibel.Part(0) == 0 && Decibel.Part(.5) > Decibel.Part(.1));
            bool whole = true; for (double now = 0; now < 6; now += .05) { List<KeyValuePair<double, double>> l = new List<KeyValuePair<double, double>>(); for (int i = 0; i < 6; i++) { double left, wide; BoxBox.Passing.Stand(BoxBox.Passing.Far(i, now, 6), 150, 60, out left, out wide); l.Add(new KeyValuePair<double, double>(left, wide)); } l.Sort(delegate(KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return a.Key.CompareTo(b.Key); }); for (int i = 1; i < l.Count; i++) whole &= Math.Abs(l[i - 1].Key + l[i - 1].Value + 8 - l[i].Key) < .001; whole &= l[0].Key <= .001 && l[0].Key + l[0].Value >= -8.001; } Check("capas passando: uma do lado da outra, sem buraco em nenhum momento", whole); Check("capas passando: a da frente é a da vez", Close_(BoxBox.Passing.Far(2, 2, 5), 0) && Close_(BoxBox.Passing.Far(1, 2, 5), 4) && BoxBox.Passing.Far(1, 1.3, 5) < 0);
            Lan w = new Lan(); Action<string, string, bool> put = delegate(string ip, string kind, bool here) { w.All.Add(new Thing { Id = ip, Ip = ip, Kind = kind, Here = here }); }; put("192.168.0.30", "maybe", true); put("192.168.0.31", "camera", true); put("192.168.0.32", "tv", true); put("192.168.0.33", "camera", false); put("192.168.0.34", "camera", true); Cams have = new Cams(); have.All.Add(new Cam { Id = "x", Ip = "192.168.0.34" }); List<Thing> seen = Ui.Unput_(w, have); Check("câmera achada: só as que respondem e ainda não estão na lista, as certas primeiro", seen.Count == 2 && seen[0].Ip == "192.168.0.31" && seen[1].Kind == "maybe"); Check("câmera achada: o usuário só vem escrito onde ele costuma ser esse", Ui.CamUser_(new Thing { Brand = "Intelbras" }) == "admin" && Ui.CamUser_(new Thing { Brand = "TP-Link" }) == "" && Ui.CamUser_(new Thing { Name = "Tapo C200" }) == "" && Ui.CamUser_(new Thing()) == "admin");
        }
    }
}
