using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// What the review after the sixth found in the agent and in the voice. Names, sites and screens are invented.
    static partial class Tests
    {
        /// A program that was opened before the sentence ended, and a sentence that never became a request.
        static void Early7_()
        {
            DateTime t = new DateTime(2026, 5, 4, 14, 0, 0); Func<double, string, int> closes = delegate(double ago, string final) { return Ahead.Astray(new List<KeyValuePair<string, DateTime>> { new KeyValuePair<string, DateTime>("Word", t.AddSeconds(-ago)) }, final, t).Count; };
            Check("a frase mudou de ideia: o que abriu antes do fim se fecha", closes(3, "abre o Excel") == 1 && closes(3, "") == 1 && closes(3, "abre o Word e escreve oi") == 0); Check("o que abriu em uma frase antiga não é fechado pelo próximo pedido", closes(31, "que horas são") == 0 && closes(3000, "abre o Excel") == 0 && closes(-60, "abre o Excel") == 0);
            Listener l = new Listener(); Wake w = new Wake("Marvin", null); Diary d = new Diary(); l.Hear("marvin me lembra de", t, d, w); bool half = l.Halfway; l.Hear("comprar leite", t.AddSeconds(1), d, w); Check("sabe quando o pedido ainda espera o fim", half && !l.Halfway);
        }
    }
}
