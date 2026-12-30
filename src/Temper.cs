using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Which face goes with what is really going on. Every place asks here, so the same thing never has two faces, and nothing shows up without a reason.
    /// What went wrong is never a glad one, and what was not checked is not proud.
    static class Temper
    {
        // ---- while it works
        /// The sentences it says about itself that are not actions on the screen. The first one that fits counts.
        static readonly KeyValuePair<Mood, string[]>[] says =
        {
            Says(Mood.Drawing, "Desenhando", "Pintando, camada ", "Pensando no desenho", "Criando a imagem…", "Recortando o desenho…", "Recortando a peça: "), Says(Mood.Reading, "Lendo"),
            Says(Mood.Searching, "Buscando na web…", "Procurando", "Procurando ", "Procurando nas suas conexões…", "Pesquisando", "Pesquisando como fazer", "Comparando", "Perguntando às lojas…"),
            Says(Mood.Curious, "Olhando…", "Olhando ", "Olhando a agenda…", "Olhando de perto", "A tela mudou, olhando de novo", "Conferindo", "Vendo a cotação…", "Vendo o vídeo…", "Vendo quem está usando…", "Vendo as opções de ", "Vendo o que aparece em ", "Vendo o que aparece com o mouse em cima", "Abrindo ", "Abrindo…"), Says(Mood.Intent, "Escrevendo", "Montando", "Melhorando o que faltou…", "Refazendo com os seus critérios…")
        };
        static KeyValuePair<Mood, string[]> Says(Mood m, params string[] l) { return new KeyValuePair<Mood, string[]>(m, l); }
        /// kind: what Gist made of the sentence.
        internal static Mood Step(byte kind, string say)
        {
            if (Begins(say, "Lendo")) return Mood.Reading; if (Begins(say, "Parando…")) return Mood.Calm; switch (kind) { case Gist.Draws: return Mood.Drawing; case Gist.Searches: case Gist.Compares: return Mood.Searching; case Gist.Opens: case Gist.Looks: case Gist.Shoots: return Mood.Curious; case Gist.Clicks: case Gist.Writes: case Gist.Keys: case Gist.Scrolls: case Gist.Drags: return Mood.Intent; case Gist.Waits: return Mood.Calm; }
            if (!string.IsNullOrEmpty(say)) foreach (KeyValuePair<Mood, string[]> x in says) foreach (string s in x.Value) if (say.StartsWith(Lang.T(s).TrimEnd('…'), StringComparison.Ordinal)) return x.Key; return Mood.Thinking;
        }
        /// queued: something else was asked and waits for this to end.
        internal static Mood Working(string say, bool queued) { return queued ? Mood.Hurry : Step(Gist.Of(say), say); }

        // ---- what it says
        static bool Has(string text, params string[] l) { if (!string.IsNullOrEmpty(text)) foreach (string s in l) if (text.IndexOf(Lang.T(s), StringComparison.Ordinal) >= 0) return true; return false; }
        static bool Begins(string text, params string[] l) { if (!string.IsNullOrEmpty(text)) foreach (string s in l) if (text.StartsWith(Lang.T(s).TrimEnd('…', '.'), StringComparison.Ordinal)) return true; return false; }
        /// Money, passwords, somebody else's window: what the guard of the agent says, word for word.
        internal static bool Risky(string text) { return Has(text, "? Isso pode gastar ", "? Não vi um total aqui, então confira se isso já cobra.", "O último passo de uma compra ou pagamento é seu.", "Não achei o total na tela, então o último passo fica com você.", "Banco, pagamento, aposta e tela de login ficam só com você. Eu não leio nem mexo.", "Terminal, senhas e segurança do Windows ficam só com você.", "Isso levaria o que está na tela para a internet.", "Esta janela é de outro assistente ("); }
        /// It says that it could not. The sentences are the ones of the program, and of the service of the AI, never a guess about what an AI wrote.
        internal static bool Failed(string text) { return Begins(text, "Não consegui ", "Não consegui a resposta agora. Tente de novo.", "Não consegui cumprir a meta inteira: ", "Não consegui fazer isso.", "Algo deu errado: ", "Algo deu errado e eu parei: ", "Algo deu errado e eu parei de guiar: ", "O Windows não deixou ", "O Windows não deixou abrir o agente.", "O Windows não deixou abrir o arquivo da conversa.", "O Windows não me deixou guardar. Tente de novo.", "Outro programa está usando o arquivo da conversa. Tente de novo.", "A resposta não chegou. Tente de novo.", "Ainda não leio ") || AiError.Is(text); }
        /// sure: only a yes or a no is missing. Otherwise it needs words.
        internal static Mood Asking(string question, bool sure) { return Risky(question) ? Mood.Wary : sure ? Mood.Waiting : Mood.Doubt; }
        /// halted: the person wanted it to stop, and that is nobody's mistake. proven: the result was seen on the screen and no step went wrong.
        internal static Mood Ended(string say, bool good, bool halted, bool proven) { return halted ? Mood.Calm : Risky(say) ? Mood.Wary : !good || Failed(say) ? Mood.Sheepish : proven ? Mood.Proud : Mood.Better; }
        /// The face beside an answer in the conversation. end: how the steps of that work ended, null when there were none. met, all: the points that it held itself to. own: what the answer itself asked for.
        internal static Mood Said(string say, string end, bool proven, int met, int all, bool asks, Mood own)
        {
            if (Risky(say)) return Mood.Wary; if (end == "ask" || asks) return Mood.Doubt; if (end == "stop") return Mood.Calm; if (end == "fail" || Failed(say)) return Mood.Sheepish; if (end == "ok") return proven ? Mood.Proud : Mood.Better; if (all > 0) return met == all ? Mood.Proud : Mood.Calm; return own == Mood.Thinking ? Mood.Calm : own;
        }
        /// How much is kept for later. When an answer makes it grow, something was agreed.
        internal static int Kept(Diary d) { return d.Alarms.Count + d.Chores.Count + d.Goals.Count + d.Events.Count + d.Pacts.Count; }

        // ---- pages
        /// The state of a whole page, by the sign it had: could not read, all in order, reading, or simply nothing there.
        internal static Mood Page(string glyph, string title) { if (glyph == "\uE783") return Mood.Sheepish; if (glyph == "\uE73E") return Mood.Proud; Mood m = glyph == "\uE895" ? Step(Gist.Works, title) : Mood.Calm; return m == Mood.Thinking ? Mood.Calm : m; }
        internal static Mood Goal(string state) { return state == "met" ? Mood.Party : state == "stuck" ? Mood.Sheepish : Mood.Calm; }

        // ---- by itself
        /// The kind of a notice: queda, bateria, download.
        internal static Mood Notice(string kind, bool hot)
        {
            switch (kind) { case "queda": case "defeito": return Mood.Hurt; case "partida": return hot ? Mood.Hot : Mood.Calm; case "bateria": return Mood.Tired; case "download": return Mood.Happy; case "memoria": case "disco": return Mood.Startled; case "parado": case "aberta": return Mood.Doubt; case "travado": case "tarefa": case "perdida": return Mood.Sheepish; case "agenda": case "prazo": case "reinicio": return Mood.Waiting; case "fundo": case "prova": return Mood.Curious; default: return Mood.Calm; }
        }
        /// For the icon by the clock, seen from the corner of the eye: only what lasts. asks: null when it is not asking.
        internal static Mood Tray(Mood machine, bool works, bool asks, string say, bool sure) { return machine == Mood.Focus ? machine : asks ? Asking(say, sure) : works ? Mood.Thinking : machine; }
        /// The battery is about to end, with nothing plugged in. The same measure of who warns about it.
        internal static bool Weary(int percent, bool plugged) { return !plugged && percent >= 0 && percent <= 10; }

        static object stood; static int stoodAt; static readonly object gate = new object();
        /// Another AI of the line took over a moment ago, because the first one could not.
        internal static bool Switched { get { Relief.Said last = Relief.Last; if (last == null || last.Stood == false) return false; lock (gate) { if (!ReferenceEquals(last, stood)) { stood = last; stoodAt = Environment.TickCount; } return unchecked((uint)(Environment.TickCount - stoodAt)) < 3000; } }
        }
    }
}
