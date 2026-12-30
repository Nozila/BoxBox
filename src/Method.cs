using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The way of working that does not depend on which AI is thinking: what the program can settle by itself is settled here, and only what is left becomes words for the AI. Each part can be turned off, to compare with and without it.
    internal static class Method
    {
        internal static readonly string[] Parts = { "aba", "direto", "foco", "longe", "busca", "cego", "espero", "efeito", "desvio", "carga", "perto", "partes", "enxuto" };
        /// The parts that are off, with commas between them; "metodo" is all of them. Only to compare.
        internal static volatile string Off = Without(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable("BOXBOX_TESTE_SEM"));
        /// Only when the program was opened to be tested: a variable that was left in Windows, or put there by another program, does not take from the person what keeps the agent from answering a question that nobody read.
        internal static string Without(string[] args, string asked) { return args != null && args.Length > 1 && args[1] == "--test" ? asked ?? "" : ""; }
        static readonly Dictionary<string, int> used = new Dictionary<string, int>();
        internal static bool On(string part) { string off = Off; return off == "" || off != "metodo" && Array.IndexOf(off.Split(','), part) < 0; }
        /// How many times each part really did something: a part that never acts explains no difference.
        internal static void Did(string part) { lock (used) { int n; used.TryGetValue(part, out n); used[part] = n + 1; } }
        internal static string Told() { lock (used) { List<string> l = new List<string>(); foreach (string p in Parts) { int n; if (!On(p)) l.Add(p + " desligado"); else if (used.TryGetValue(p, out n)) l.Add(p + " " + n); } return l.Count == 0 ? "nenhuma vez" : string.Join(", ", l.ToArray()); } }
        internal static void Forget() { lock (used) used.Clear(); }
        /// What the program now does by itself, or says at the moment it matters, leaves the text that goes with every step.
        internal static readonly string[] Said = { "- Os números valem só para a última tela recebida.\n", "Se terminou, use pronto. Se precisa ver o resultado, termine com ler. ", " Não repita o que já foi feito.", " Depois você vê a tela de novo.", " Tente outro lugar: outro menu, a busca do programa, o botão direito, as configurações, rolar." };
        internal static string Lean(string system) { if (system == null) return null; if (On("enxuto")) foreach (string s in Said) system = system.Replace(s, ""); return On("espero") ? system.Replace("opcional, antes deles: eu confiro e aviso se não apareceu", "opcional, antes de cada passo: se não aparecer, eu paro ali") : system; }
        /// The words of a request that say what it is about, without the ones that are in any request.
        internal static List<string> About(string request)
        {
            List<string> l = new List<string>(); foreach (string w in Talk.Words(Talk.Plain(request ?? ""))) if ((w.Length > 3 || w.Length > 1 && Regex.IsMatch(w, @"^\d+$")) && !Filler.IsMatch(w) && !Does.IsMatch(w) && !l.Contains(w)) l.Add(w); return l;
        }
        static readonly Regex Filler = new Regex(@"^(?:para|pela|pelo|esse|essa|este|esta|isso|isto|aqui|agora|favor|minhas?|meus|suas?|seus|dele|dela|dess[ea]s?|dest[ea]s?|ness[ea]s?|nest[ea]s?|mesmo|logo|gente|quando|quanto|quanta|quantos|quantas|qual|quais|quem|onde|como|porque|sobre|mais|menos|muito|todos?|todas?|tudo|depois|entao|tambem|quero|queria|preciso|pode|tela|janela|pagina|programa|aplicativo|site|with|this|that|from|your|please|what|which|when|where|have|then|also|page|window|screen)$");
        /// A verb that orders something to be done.
        internal const string Verbs = Reflex.More + "|salv(?:a|e|ar)|grav(?:a|e|ar)|apag(?:a|ue|ar)|remov(?:e|a|er)|aument(?:a|e|ar)|diminu(?:i|a|ir)|ativ(?:a|e|ar)|desativ(?:a|e|ar)|imprim(?:e|a|ir)|export(?:a|e|ar)|compartilh(?:a|e|ar)|fix(?:a|e|ar)|anot(?:a|e|ar)|agend(?:a|e|ar)|cancel(?:a|e|ar)|confirm(?:a|e|ar)|paus(?:a|e|ar)|silenci(?:a|e|ar)|convid(?:a|e|ar)|avis(?:a|e|ar)|bot(?:a|e|ar)|ponha|orden(?:a|e|ar)|filtr(?:a|e|ar)|save|delete|remove|rename|print|export|share|add|send|turn|set|open|close|create|mark|pause|mute";
        static readonly Regex Does = new Regex("^(?:" + Verbs + ")$");
        internal static bool Same(string word, List<string> l) { return l.Exists(delegate(string x) { return Wits.Twin_(x, word); }); }
        internal static bool Usable(Spot s) { return !s.Off && (s.Kind == "botão" || s.Kind == "link" || s.Kind == "item" || s.Kind == "menu" || s.Kind == "aba" || s.Kind == "opção" || s.Kind == "caixa" || s.Kind == "lista" || s.Kind == "campo"); }
        internal static readonly Regex Search = new Regex(@"^(?!.*\b(?:filtr\w*|substitu\w*|replace)\b).*\b(?:pesquis\w*|busc\w*|buscar|procur\w*|localizar|search|find)\b");
    }
}
