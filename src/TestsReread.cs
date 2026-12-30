using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// What the engine has to read again at each step. It uses again only what is the same from the very start of the text, so one word changed at the top costs everything after it: here two looks in a row are compared, and a common step may bring one new picture and no more.
    static partial class Tests
    {
        /// The messages as the engine reads them, in order. Each picture is a mark and its own bytes.
        static string Flat_(List<object> messages) { StringBuilder b = new StringBuilder(); foreach (object m in messages) { b.Append("\n[" + Ai.Get(m, "role") + "]"); object c = Ai.Get(m, "content"); if (c is string) { b.Append(c); continue; } foreach (object p in Ai.List(c)) b.Append(Ai.Get(p, "type") as string == "text" ? Ai.Get(p, "text") : "\u0001" + Ai.Get(Ai.Get(p, "image_url"), "url") + "\u0002"); } return b.ToString(); }
        /// Where the two stop being the same.
        static int Same_(string a, string b) { int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++; return i; }
        static int Pictures_(string s) { return s.Split('\u0001').Length - 1; }
        /// What is wrong in what is read again, look by look; empty when nothing is. fresh: the look starts again with one picture, and only the instructions stay.
        static string Again_(List<string> looks, Func<int, bool> fresh)
        {
            string bad = ""; for (int i = 1; i < looks.Count; i++) { int at = Same_(looks[i - 1], looks[i]); string kept = looks[i].Substring(0, at), rest = looks[i].Substring(at); bool seen = looks[i].IndexOf('\u0001') >= 0; if (seen && Pictures_(rest) != 1) bad += (i + 1) + ": " + Pictures_(rest) + " imagens; "; if (kept.IndexOf("If finishing, use action=terminate.", StringComparison.Ordinal) < 0) bad += (i + 1) + ": as instruções; "; if (!fresh(i) && kept.IndexOf("what can already be seen.", StringComparison.Ordinal) < 0) bad += (i + 1) + ": o pedido; "; } return bad;
        }
        static void Reread_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<List<object>, string> looks = Native.Ask; Func<string> ways = Seats.Ways; Func<int> engine = Native.Engine; Func<bool> playing = Motor.Playing, had = Ai.Holds, fits = Native.Fits; Func<string, string, string, string> think = Inquiry.Think; string way = null; int open = 7; try
            {
                Seats.Ways = delegate { return way; }; Native.Engine = delegate { return open; }; List<string> sent = new List<string>(); string call = "<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"click\", \"coordinate\": [10, 10]}}</tool_call>"; Native.Ask = delegate(List<object> m) { sent.Add(Flat_(m)); return "<think>Look " + sent.Count + "</think>\nAction: Click “Ala " + sent.Count + "”.\n" + call; };
                Func<string, int, List<string>> walk = delegate(string request, int times) { sent.Clear(); Native n = new Native(); for (int i = 0; i < times; i++) n.Next(request, Rows__("botão:Ala " + (i + 1), "texto:Visitas " + i * 3, "botão:Voltar"), new byte[] { 1, 2, (byte)i }, i % 3 == 1 ? "Your last action worked: " + i : null); return new List<string>(sent); };
                List<string> one = walk("abre a ala do jardim", 9), two = walk("fecha a porta da cozinha", 1); Func<int, bool> four = delegate(int i) { return i % 4 == 0; }; string bad = Again_(one, four); Check("um passo comum lê uma imagem nova, e não o começo inteiro: " + bad, one.Count == 9 && bad == ""); Check("de um pedido para outro, as instruções são as mesmas", Again_(new List<string> { one[0], two[0] }, delegate { return true; }) == "");
                List<string> clock = new List<string>(); for (int i = 0; i < 3; i++) clock.Add("\n[system]Agora são 10:0" + i + one[i]); Check("e a prova acusa uma hora escrita no começo", Again_(clock, four) != "");
                Func<string, string> walk_ = delegate(string how) { way = how; sent.Clear(); Native n = new Native(); string l = ""; int[] pids = { 0, 7, 7, 0, 9, 9 }; for (int i = 0; i < pids.Length; i++) { open = pids[i]; n.Next("abre a ala do jardim", Rows__("botão:Ala " + i), new byte[] { 1, 2, (byte)i }, null); l += Pictures_(sent[i]); } way = null; open = 7; return l; };
                string plain = walk_(null), fresh = walk_("reabriu"); Check("o motor fechou no meio: como sempre, ou, no teste, recomeça da tela de agora (" + plain + ", " + fresh + ")", plain == "123412" && fresh == "123123");
                Ai.Use(dir); Ai.Holds = delegate { return true; }; Native.Fits = delegate { return true; }; Inquiry.Think = delegate { throw new AiError(-2); }; Motor.Playing = delegate { return false; }; Thinker.Edit(delegate(Thinker t) { t.Line(new List<Place> { new Place(Motor.Id, "mage-4b") }); }); Screen_ h = new Screen_(); h.Photo = new byte[] { 9, 9 }; Func<int, Sight> room = delegate(int i) { return Screen_.Of("app.exe", "Sala " + i, "botão:Ala " + i, "texto:a" + i, "texto:b", "texto:c"); }; h.Now = room(1); for (int i = 1; i < 6; i++) h.Next["clicar Ala " + i] = room(i + 1);
                sent.Clear(); bool good; Runner r = new Runner(h, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; Native.Ask = delegate(List<object> m) { sent.Add(Flat_(m)); return sent.Count > 5 ? "Action: Done.\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"terminate\", \"status\": \"failure\", \"msg_to_user\": \"x\"}}</tool_call>" : "<think>x</think>\nAction: Click “Ala " + sent.Count + "”.\n" + call; }; r.Run(out good); bad = Again_(sent, four); Check("numa tarefa inteira também (" + sent.Count + " olhadas): " + bad, sent.Count >= 3 && bad == "");
                const string fixed_ = "Você é o Box Box.\nUse as ferramentas direto."; Func<string, string> told = delegate(string minute) { return fixed_ + "\nEstado agora: 2 receitas.\n\nO que você sabe:\n- Gosta de chá\n\nAgora é terça, " + minute + "."; }; string moved, still = Seats.Still(told("10:01"), out moved); List<object> talk = Other.Messages(still, new object[] { Ai.Map("type", "user_input", "content", "oi"), Ai.Map("type", "function_result", "call_id", "a", "result", "b") }); Seats.Late(talk, moved); string flat = Flat_(talk);
                Check("na conversa, no teste, o que muda vai com a mensagem e nada se perde: " + flat, still == fixed_ && flat.Contains("[user](Do programa, e não da pessoa:\nEstado agora: 2 receitas.") && flat.Contains("Gosta de chá") && flat.Contains("10:01.)\n\noi") && flat.EndsWith("[tool]b")); string none; Check("instrução sem hora fica como está, e a ordem de falar inglês não sai do lugar", Seats.Still(fixed_, out none) == fixed_ && none == null && Seats.Still(told("10:02") + English.Order, out none) == fixed_ + English.Order && none.EndsWith("10:02."));
            }
            finally { Native.Ask = looks; Seats.Ways = ways; Native.Engine = engine; Motor.Playing = playing; Ai.Holds = had; Native.Fits = fits; Inquiry.Think = think; Relief.Working = null; Ai.Use(Path.Combine(Path.GetTempPath(), "boxbox-nada")); Wipe(dir); }
        }
    }
}
