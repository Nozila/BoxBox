using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// How the agent is going, for whoever is far: a few kinds of action, each one a number. What was typed, seen or read never gets in, because there is no place for it: the sentence of the agent is only used to choose the number.
    sealed class Gist
    {
        internal const byte Works = 1, Thinks = 2, Looks = 3, Opens = 4, Clicks = 5, Writes = 6, Keys = 7, Scrolls = 8, Drags = 9, Waits = 10, Draws = 11, Searches = 12, Compares = 13, Shoots = 14, Began = 20, AsksOk = 21, AsksWord = 22, Back = 23, Done = 24, Stopped = 25, Broke_ = 26, Lost = 27; internal const int Room = 28, Most = 40;
        static readonly string[] names = { "", "Trabalhando na tela", "Pensando", "Olhando a tela", "Abrindo um programa ou uma página", "Clicando", "Escrevendo", "Usando o teclado", "Rolando a tela", "Arrastando", "Esperando a tela mudar", "Desenhando", "Pesquisando", "Comparando", "Tirando o print", "", "", "", "", "", "Começou", "Perguntou se pode seguir", "Fez uma pergunta", "Voltou ao trabalho", "Terminou", "Parou", "Parou sem avisar" };
        /// The beginning of each sentence that the agent says while it works. Whatever is not here is only "working".
        static readonly KeyValuePair<string, byte>[] says = { Say("Pensando", Thinks), Say("Abrindo ", Opens), Say("Indo para ", Opens), Say("Clicando em ", Clicks), Say("Botão direito em ", Clicks), Say("Selecionando também ", Clicks), Say("Selecionando até ", Clicks), Say("Escolhendo a conta", Clicks), Say("Escrevendo", Writes), Say("Apertando ", Keys), Say("Rolando a tela", Scrolls), Say("Arrastando ", Drags), Say("Segurando o clique", Drags), Say("Esperando ", Waits), Say("Desenhando ", Draws), Say("Pintando, camada ", Draws), Say("Pesquisando como fazer", Searches), Say("Comparando: ", Compares), Say("Tirando o print", Shoots), Say("Olhando ", Looks), Say("Olhando a tela", Looks), Say("Olhando as fotos", Looks), Say("Lendo a lista", Looks), Say("Vendo as opções de ", Looks), Say("Vendo o que aparece em ", Looks), Say("Vendo o nome desta imagem", Looks), Say("Vendo o que aparece com o mouse em cima", Looks), Say("A tela mudou, olhando de novo", Looks) };
        static KeyValuePair<string, byte> Say(string s, byte kind) { return new KeyValuePair<string, byte>(s, kind); }
        internal static byte Of(string say) { if (!string.IsNullOrEmpty(say)) foreach (KeyValuePair<string, byte> x in says) if (say.StartsWith(Lang.T(x.Key), StringComparison.Ordinal)) return x.Value; return Works; }

        readonly List<int[]> all = new List<int[]>(); /* kind and how many times in a row */ readonly object gate = new object(); int seen = -1, cut, steps; bool over = true, broke; int brokeAt;
        /// count: how many facts the agent has told since ever; ring: the last ones, each in its place. going: it said that it is working; alive: it really is there.
        internal void Take(int count, byte[] ring, bool going, bool alive)
        {
            lock (gate)
            {
                if (seen < 0) { seen = Math.Max(0, count - Room); if (going && alive) over = false; } if (count < seen) seen = 0; if (count - seen > Room) { Put(Lost, count - seen - Room); seen = count - Room; }
                for (; seen < count; seen++) { byte k = ring[seen % Room]; if (k == Began) { all.Clear(); cut = steps = 0; over = broke = false; } if (k == 0 || k >= names.Length || names[k] == "") continue; if (k < Began) steps++; Put(k, 1); if (k == Done || k == Stopped) over = true; }
                if (going && !alive && !over) { over = broke = true; brokeAt = Environment.TickCount; Put(Broke_, 1); }
            }
        }
        /// Thinking between two steps says nothing once the step came.
        void Put(int kind, int times)
        {
            int n = all.Count - 1; if (n >= 0 && all[n][0] == Thinks && kind != Thinks) { all.RemoveAt(n); n--; } if (n >= 0 && all[n][0] == kind) { all[n][1] += times; return; } all.Add(new int[] { kind, times }); if (all.Count > Most) { cut += all[0][1]; all.RemoveAt(0); }
        }
        internal bool Over { get { lock (gate) return over; } }
        /// The agent went away in the middle of a task without a last word.
        internal bool Broke { get { lock (gate) return broke && unchecked((uint)(Environment.TickCount - brokeAt)) < 600000; } }
        /// Another task was just asked: the end of the one before is no longer news.
        internal void Next() { lock (gate) if (broke) { broke = false; all.Clear(); cut = steps = 0; } }
        internal static string Unknown { get { return Lang.T("O agente parou no meio sem avisar. Não sei se o último passo foi feito, e não repito sozinho. Confira na tela do computador antes de pedir de novo."); } }
        static string Word(int[] x) { return x[0] == Lost ? Lang.T("Faltou ver ") + x[1] + (x[1] == 1 ? Lang.T(" passo") : Lang.T(" passos")) : Lang.T(names[x[0]]) + (x[1] > 1 ? " (" + x[1] + "×)" : ""); }
        /// What it is doing now, in one line.
        internal string Now { get { lock (gate) return all.Count == 0 || over ? Lang.T("Trabalhando na tela") : Word(all[all.Count - 1]); } }
        /// For who asks in the middle: "Agora: Clicando. 12 passos até aqui."
        internal string Brief { get { lock (gate) return all.Count == 0 || over ? "" : Lang.T("Agora: ") + Word(all[all.Count - 1]) + ". " + steps + (steps == 1 ? Lang.T(" passo até aqui.") : Lang.T(" passos até aqui.")); } }
        /// cut: how many of the first ones no longer fit; the ones nobody saw say so in their own place.
        internal Dictionary<string, object> Tell() { lock (gate) return all.Count == 0 ? null : Ai.Map("list", all.ConvertAll<object>(delegate(int[] x) { return Word(x); }).ToArray(), "cut", cut, "over", over, "broke", broke ? Unknown : null, "n", seen); }
    }
}
