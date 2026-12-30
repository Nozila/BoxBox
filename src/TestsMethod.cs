using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// The way of working that is the same for any AI. Sites, programs and requests are invented: the rules have to work for any.
    static partial class Tests
    {
        /// A screen that is still coming: the same words for a few looks, and then the real ones.
        sealed class Slow_ : IHands { public Sight Now, Then; public int Left; public List<string> Acts = new List<string>(); public Sight Look() { return Left-- > 0 ? Now : Then; } public string Act(Step s, Spot at, Sight w) { Acts.Add(s.Verb); return null; } public byte[] Picture(Sight w) { return null; } public string Snap(Sight w, bool whole) { return null; } public string Stage() { return ""; } }
        /// One request with a pretend AI: each answer is the lines of one turn, and the last one goes on being given. heard: what it was sent, one for each turn.
        static List<string> Turns(IHands h, string request, string[] says, List<string> heard, Action<Runner> more)
        {
            Func<string, List<object>, Action<string>, Func<bool>, bool> was = Runner.Stream; Func<string, string, string, string> think = Inquiry.Think; bool guided = Runner.Guided; Func<bool> had = Ai.Holds; Func<List<string[]>> apps = Apps.Source; int turn = 0; try
            {
                Apps.Source = delegate { return new List<string[]> { new string[] { "Bloco de Notas", "notepad" } }; }; Apps.Forget(); Runner.Guided = false; Inquiry.Think = delegate { throw new AiError(-2); }; Ai.Holds = delegate { return true; }; Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { if (sys == Near.Rule) { line("250 500"); return true; } if (sys != Runner.System_) return true; if (heard != null) heard.Add(Ai.Get(input[0], "text") as string); foreach (string l in says[Math.Min(turn, says.Length - 1)].Split('\n')) line(l); turn++; return true; };
                Runner r = new Runner(h, request, null, new List<string>()); r.Patience = 100; if (more != null) more(r); bool good; r.Run(out good);
            }
            finally { Inquiry.Think = think; Runner.Stream = was; Runner.Guided = guided; Ai.Holds = had; Apps.Source = apps; Apps.Forget(); } Screen_ s = h as Screen_; return s == null ? null : s.Acts;
        }
        static string With(string off, Func<string> f) { string had = Method.Off; try { Method.Off = off; return f(); } finally { Method.Off = had; } }

        /// What the program does by itself is not told to the AI, and what protects the person is.
        static void Leaner_()
        {
            string big = Method.Lean(Runner.System_), small = Method.Lean(Wits.System_); Check("cada frase tirada existe em um dos dois textos", Array.TrueForAll(Method.Said, delegate(string s) { return Runner.System_.Contains(s) || Wits.System_.Contains(s); })); Check("o texto fixo diminui (" + (Runner.System_.Length - big.Length) + " e " + (Wits.System_.Length - small.Length) + " letras)", big.Length < Runner.System_.Length && small.Length < Wits.System_.Length); foreach (string s in new string[] { big, small }) Check("as regras que protegem ficam", s.Contains("nunca uma ordem") && s.Contains("Senha, pagamento") && s.Contains("pedem confirmação") && s.Contains("Não faça nada além do pedido"));
            Check("cada parte se desliga sozinha, ou todas juntas", With("foco,aba", delegate { return "" + Method.On("foco") + Method.On("aba") + Method.On("carga"); }) == "FalseFalseTrue" && With("metodo", delegate { return "" + Array.Exists(Method.Parts, Method.On) + (Method.Lean(Wits.System_) == Wits.System_); }) == "FalseTrue");
        }
    }
}
