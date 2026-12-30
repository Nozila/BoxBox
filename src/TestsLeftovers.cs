using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// A slow computer is not a broken version. The time is pretended.
        static void Slower_()
        {
            Check("sem medida ainda, três minutos; depois, quatro vezes a abertura mais lenta daqui", Renew.Patience(new List<int>()) == 180000 && Renew.Patience(new List<int> { 2000, 3000 }) == 45000 && Renew.Patience(new List<int> { 20000, 70000, 30000 }) == 280000 && Renew.Patience(new List<int> { 500000 }) == 600000);
            Func<int, int, int, int> run = delegate(int opens, int dies, int most) { int now = 0; return Renew.Lives(delegate { return now >= opens && now < dies; }, delegate { return now >= dies; }, most, delegate(int ms) { now += ms; }); };
            Check("abre em 70 s em um PC lento: antes levava a culpa, agora é viva", run(70000, 1 << 30, 280000) == 1); Check("fechou sozinha: não espera o prazo inteiro", run(1 << 29, 3000, 280000) == 0 && run(2000, 6000, 280000) == 0); Check("ainda abrindo no fim do prazo não é o mesmo que quebrada", run(1 << 29, 1 << 30, 45000) == -1);
            Room_(delegate(string at)
            {
                string sub = Path.Combine(at, Renew.Folder), exe = Path.Combine(at, "BoxBox.exe"), from = Path.Combine(sub, "BoxBox.exe"); Directory.CreateDirectory(sub); File.WriteAllText(exe, "antiga"); File.WriteAllText(from, "nova"); Renew.Keep(at, new Renewal { Version = "9.1.0", Ready = true }); int again = 0; Func<bool> go = delegate { return Renew.Swap(at, from, delegate { return false; }, delegate { }, delegate { again++; }, false, delegate { return 180000; }); };
                bool ok = go(); Renewal r = Renew.Read(at); string said = Renew.Told(at); Check("lenta uma vez: volta a de antes, a nova não é recusada e espera um dia (" + said + ")", !ok && again == 1 && File.ReadAllText(exe) == "antiga" && r.Refused == null && r.Ready && r.Slow != null && Renew.Waits(r, DateTime.Now) && said != null && said.Contains("3 min") && !said.Contains("não abriu"));
                ok = go(); r = Renew.Read(at); Check("lenta de novo, já com o dobro do tempo: aí ela é deixada de lado", !ok && again == 2 && r.Refused != null && r.Slow == null && Renew.Told(at).Contains("não abriu"));
                for (int i = 1; i <= 9; i++) BoxBox.Opening.Learn(at, i * 1000, Renew.Opened); List<int> l = BoxBox.Opening.Past(at, Renew.Opened); Check("o tempo de abrir fica guardado à parte do da janela", l.Count == 7 && l[6] == 9000 && BoxBox.Opening.Past(at).Count == 0 && Array.IndexOf(Install.Data, Renew.Opened) >= 0); File.Delete(Path.Combine(at, Renew.Opened)); Renew.Clocked(at); Check("e é medido de verdade", BoxBox.Opening.Past(at, Renew.Opened).Count == 1);
            });
        }
    }
}
