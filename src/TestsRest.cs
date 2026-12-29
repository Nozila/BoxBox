using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// What the ear lets go of when nobody speaks, and that nothing said is lost when it comes back. Invented sound, no microphone and none of the downloaded pieces.
    static partial class Tests
    {
        sealed class Guard_ : ILookout { internal static volatile bool On; internal static int Looks; public bool Voice(short[] raw) { Interlocked.Increment(ref Looks); return On; } public void Dispose() { } }
        sealed class Counter_ : ILight { internal int Takes; public bool Take(short[] b) { Interlocked.Increment(ref Takes); return false; } public string Whole() { return ""; } public string Part() { return ""; } public string Rest() { return ""; } public void Dispose() { } }
        /// One piece at a time, as from a microphone: many at once would look like a computer that does not keep up.
        static void Pour_(Hearer h, int many, Func<short[]> make) { for (int i = 0; i < many; i++) { Until(delegate { return h.Waiting == 0; }); h.Feed(make()); } Until(delegate { return h.Waiting == 0; }); Thread.Sleep(80); }

        static void Eased_()
        {
            Func<string, ILight> small = Hearer.Small; Func<string, Func<bool>, IFine> fine = Hearer.Fine; Func<string, bool> sharp = Hearer.Sharp; Func<ILookout> watch = Hearer.Watch; Func<bool> near = Hearer.Near; int nap = Hearer.Nap, spare = Hearer.Spare; try
            {
                int smalls = 0, watched = 0; bool here = false; List<Better_> big = new List<Better_>(); Func<int> opened = delegate { lock (big) return big.Count; }; Guard_.On = false; Hearer.Sharp = delegate { return true; }; Hearer.Small = delegate { Interlocked.Increment(ref smalls); return new Little_(); }; Hearer.Fine = delegate { Better_ f = new Better_(); lock (big) big.Add(f); return f; }; Hearer.Watch = delegate { watched++; return new Guard_(); }; Hearer.Near = delegate { return here; }; Hearer.Nap = 30; Hearer.Spare = 20;
                using (Hearer h = new Hearer("pt"))
                {
                    h.Apart = true; StringBuilder said = new StringBuilder(); h.Final = delegate(string t) { lock (said) said.Append(t); }; Func<bool> hush = delegate { if (h.Waiting == 0) h.Feed(Beep_(-1)); return h.Dozing; };
                    bool slept = Until(hush); Check("sem ninguém falando nem usando o computador, o modelo grande vai embora e fica só o vigia (" + opened() + ", " + watched + ")", slept && opened() == 1 && big[0].Gone && watched == 1); Check("com o grande pronto, o pequeno também não ocupa memória", h.Spared && smalls == 1);
                    Pour_(h, 25, delegate { return Beep_(-1); }); Check("no silêncio ele continua dormindo", h.Dozing && opened() == 1);
                    Guard_.On = true; int n = 3; Pour_(h, 3, delegate { return Beep_(n++); }); Guard_.On = false; bool back = Until(delegate { if (h.Waiting == 0) h.Feed(Beep_(-1)); return opened() == 2 && big[1].Fed > 0; }); h.Finish(); Check("quem fala com ele dormindo é ouvido desde o começo: " + (opened() > 1 ? big[1].All : "nada"), back && !h.Dozing && big[1].All == "3 4 5");
                    bool again = Until(hush); here = true; Pour_(h, 12, delegate { return Beep_(-1); }); bool ready = Until(delegate { return h.Ready; }); Pour_(h, 60, delegate { return Beep_(-1); }); Check("quando a pessoa volta ao computador ele já abre, e com ela aqui não dorme (" + opened() + ")", again && ready && !h.Dozing && opened() == 3);
                }
                Random luck = new Random(5); Better_ b = new Better_(); Hearer.Fine = delegate { return b; }; using (Hearer h = new Hearer("pt"))
                {
                    h.Apart = true; Pour_(h, 45, delegate { return Noise_(luck, 100, 0); }); int before = b.Fed; Pour_(h, 30, delegate { return Noise_(luck, 100, 0); }); int still = b.Fed; Pour_(h, 1, delegate { return Beep_(7); }); Check("o barulho constante da sala não é examinado, e a primeira palavra chega com o que veio antes dela (" + before + ", " + still + ", " + b.Fed + ")", before > 0 && still == before && b.Fed == before + 7 && b.All == "7");
                }
                foreach (bool can in new bool[] { true, false })
                {
                    Counter_ c = new Counter_(); Guard_.On = false; Hearer.Sharp = delegate { return false; }; Hearer.Small = delegate { return c; }; Hearer.Watch = delegate { return can ? new Guard_() : null; }; using (Hearer h = new Hearer("pt"))
                    {
                        h.Apart = true; Pour_(h, 45, delegate { return Noise_(luck, 1000, 0); }); int before = c.Takes; Pour_(h, 30, delegate { return Noise_(luck, 1000, 0); }); int idle = c.Takes - before; if (!can) { Check("sem o vigia, o pequeno examina o chiado como antes", h.Noisy && idle == 30); continue; }
                        Guard_.On = true; Pour_(h, 1, delegate { return Noise_(luck, 1000, 4000); }); Check("com chiado, o pequeno só trabalha quando há voz, e recebe o começo dela (" + idle + ", " + (c.Takes - before) + ")", h.Noisy && idle == 0 && c.Takes - before == 9);
                    }
                }
            }
            finally { Hearer.Small = small; Hearer.Fine = fine; Hearer.Sharp = sharp; Hearer.Watch = watch; Hearer.Near = near; Hearer.Nap = nap; Hearer.Spare = spare; Guard_.On = false; }
        }
    }
}
