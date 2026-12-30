using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        static void Dials_()
        {
            List<Moment> run = new List<Moment> { new Moment { At = 40 }, new Moment { At = 41 }, new Moment { At = 42 } }; Check("a prévia que está no segundo 7 de uma partida não derruba a página quando outra, que começa no 40, toma o lugar", Ui.Upto(run, 7).Count == 1 && Ui.Upto(run, 7)[0].At == 40 && Ui.Upto(run, 41).Count == 2 && Ui.Upto(run, 99).Count == 3 && Ui.Upto(new List<Moment>(), 7).Count == 0);
            uint typed; Check("limite digitado vai para o jogo em que foi digitado, mesmo com um clique em outro antes de confirmar", Ui.Typed_("97", 60, "a", "a", out typed) == 1 && typed == 97 && Ui.Typed_(" 97 ", 60, "a", "b", out typed) == 2 && typed == 97 && Ui.Typed_("97", 60, "*", "a", out typed) == 2 && Ui.Typed_("60", 60, "a", "b", out typed) == 0 && Ui.Typed_("7", 60, "a", "b", out typed) == 0 && Ui.Typed_("", 60, "a", "b", out typed) == 0 && Ui.Typed_(null, 60, "a", "a", out typed) == 0);
            List<Dial> all = Dial.All(144); string twice = "", lost = "", odd = ""; HashSet<uint> seen = new HashSet<uint>(); HashSet<string> names = new HashSet<string>(); foreach (Dial d in all)
            {
                foreach (uint id in d.Ids) if (!seen.Add(id)) twice += d.Name + " "; if (!names.Add(d.Name)) twice += d.Name + " "; if (d.Names.Count != d.Values.Count) odd += d.Name + " ";
                for (int i = 0; i < d.Values.Count; i++) { if (d.Values[i].Length != d.Ids.Length) { odd += d.Name + " "; continue; } Dictionary<uint, uint> now = new Dictionary<uint, uint>(); for (int k = 0; k < d.Ids.Length; k++) if (d.Values[i][k] != null) now[d.Ids[k]] = d.Values[i][k].Value; if (d.At(now) != i) lost += d.Name + ":" + d.Names[i] + " "; }
            }
            Check("nenhum ajuste do driver aparece duas vezes: " + twice, twice == ""); Check("toda escolha tem um valor para cada ajuste: " + odd, odd == ""); Check("toda escolha gravada é reconhecida na volta: " + lost, lost == "");
            Dial sync = all.Find(delegate(Dial d) { return d.Name == "V-Sync"; }); Dictionary<uint, uint> on = new Dictionary<uint, uint> { { DriverProfile.Sync, Dial.SyncOn }, { 0x005A375C, 0x96861077 } }; Check("V-Sync ligado pelo painel da NVIDIA é o mesmo ligado", sync.Names[sync.At(on)] == Lang.T("Ligado")); on[0x005A375C] = 0x99941284; Check("e o adaptável não se confunde com ele", sync.Names[sync.At(on)] == Lang.T("Adaptável"));
            Dial made = all.Find(delegate(Dial d) { return d.Ids[0] == Dial.Made; }), boost = all.Find(delegate(Dial d) { return d.Ids[0] == Dial.Boost; }); Check("mais de um quadro criado só na série 50", made.Fits("NVIDIA GeForce RTX 5070") && !made.Fits("NVIDIA GeForce RTX 4050 Laptop GPU") && !made.Fits("")); Check("limite na bateria só em notebook", boost.Fits("NVIDIA GeForce RTX 4050 Laptop GPU") && !boost.Fits("NVIDIA GeForce RTX 4070"));
            Dial cache = all.Find(delegate(Dial d) { return d.General; }); Check("o espaço dos shaders é um só para o computador", cache != null && cache.Ids[0] == 0x00AC8497 && cache.Values[1][0] == 5120u); Check("limite de FPS digitado: de 20 a 1000", Dial.Limit(20) && Dial.Limit(97) && Dial.Limit(1000) && !Dial.Limit(19) && !Dial.Limit(1001) && !Dial.Limit(0));
        }
    }
}
