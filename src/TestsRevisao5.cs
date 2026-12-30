using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        sealed class OldCard_ : ICard { public int Asked, Left; public bool Falls; public bool Read(Stats s) { Asked++; if (Falls) throw new AccessViolationException(); return true; } public void Dispose() { Left++; } }
        /// The driver of AMD or of Intel changed with the program open. Pretend cards and versions.
        static void OldCards_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-troca-" + Guid.NewGuid()), kept = Path.Combine(dir, "placa-original.json"); Directory.CreateDirectory(dir); Func<string> ask = Cards.Amd.Ask; try
            {
                string v = "1"; DriverWatch w = new DriverWatch(delegate { return v; }); OldCard_ c = new OldCard_(); CardGuard g = new CardGuard(c, w); Check("AMD e Intel: com o driver de sempre, a placa é lida", g.Read(new Stats()) && c.Asked == 1); w.Seen("2"); Check("trocado com o programa aberto: a biblioteca velha não é mais chamada, nem para fechar", !g.Read(new Stats()) && c.Asked == 1); g.Dispose(); Check("e fica quieta até o programa reabrir", c.Left == 0 && w.Gone);
                w = new DriverWatch(delegate { return v; }); c = new OldCard_ { Falls = true }; g = new CardGuard(c, w); Check("queda no meio da troca não leva o programa", !g.Read(new Stats()) && !g.Read(new Stats()) && c.Asked == 1 && w.Gone); Check("sem driver desses, nada muda", new CardGuard(new OldCard_(), new DriverWatch(delegate { return null; })).Read(new Stats()));
                Cards.Amd.Forget(); Cards.Amd.Ask = delegate { return v; }; FakeCard f = new FakeCard(); Func<string, ICardTune> open = delegate { return new TuneGuard(f, Cards.Amd); }; Dictionary<string, int> want = new Dictionary<string, int> { { "power", -5 } }; CardKeeper k = new CardKeeper(kept, "amd", open); k.Set(want, "", false); Check("ajuste entra como antes", f.Now["power"] == -5 && k.Error == 0 && File.Exists(kept)); int n = f.Writes; Cards.Amd.Seen("2"); k.Set(null, "", false);
                Check("driver trocado com o ajuste em uso: não chama a biblioteca velha e o original continua escrito", f.Writes == n && File.Exists(kept)); k.Set(want, "", false); Check("e a pessoa lê o motivo certo", k.Error == CardKeeper.Swapped && CardKeeper.Why(k.Error).Contains("trocado") && f.Writes == n); DateTime t = new DateTime(2026, 5, 4, 14, 0, 0, DateTimeKind.Utc); v = "2"; Check("reabre só com o driver novo parado há um minuto", CardLib.Any && !CardLib.Settled(t) && !CardLib.Settled(t.AddSeconds(30)) && CardLib.Settled(t.AddSeconds(61))); Cards.Amd.Forget(); Check("sem troca nenhuma, não reabre", !CardLib.Settled(t.AddSeconds(200)));
                new CardKeeper(kept, "amd", open).Restore(); Check("reaberto, a placa volta ao original", f.Now["power"] == 0 && !File.Exists(kept));
            }
            finally { Cards.Amd.Ask = ask; Cards.Amd.Forget(); Wipe(dir); }
        }
    }
}
