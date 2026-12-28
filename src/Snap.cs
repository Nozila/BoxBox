using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// A picture of the screen that is really taken and handed over in the conversation. Before, "tira um print" only opened
    /// the cutting tool of Windows, left the screen dark and said it was done.
    public static class Snap
    {
        const string What = @"(?:print(?:screen|zinho|s)?|printada|screenshot|captura(?: de tela)?|foto da (?:minha )?tela)", Deed_ = @"(?:tir(?:a|e|ar)|bat(?:e|a|er)|da|faz|faca|fazer|mand(?:a|e|ar)|envi(?:a|e|ar)|mostr(?:a|e|ar)|captur(?:a|e|ar)|pega|quero)", Mark = "Print ";
        /// What comes before the picture, of which program it is (null: whatever is there), and whether it is the whole screen. false when the request is another one, like sending the picture to somebody.
        internal static bool Wanted(string text, out string head, out string of, out bool whole)
        {
            head = ""; of = null; whole = true; string t = (text ?? "").Trim().TrimEnd('.', '!', '?'), low = Talk.Plain(t); if (low.Length != t.Length) t = low; // the places found in the plain text are used in the real one
            Match m = Regex.Match(low, @"^(?:(.+?)(?:\s*[,;]\s*|\s+)(?:(?:e|and)\s+)?(?:(?:depois|entao|ai)\s+)?)??(?:me\s+)?(?:" + Deed_ + @"\s+(?:me\s+)?(?:ai\s+|aqui\s+)?)?(?:(?:um|uma|o|a|outro|outra)\s+)?" + What + @"\b(.*)$"); if (!m.Success) return false; string before = m.Groups[1].Value, rest = m.Groups[2].Value;
            if (before != "" && !Regex.IsMatch(low.Substring(m.Groups[1].Length, m.Groups[2].Index - m.Groups[1].Length), @"\b" + Deed_ + @"\b")) return false; // "o que é um print" says nothing about taking one
            rest = Regex.Replace(rest, @"\s*(?:,|\be\b)\s*(?:depois\s+)?(?:me\s+)?(?:mand|envi|mostr)\w*(?:\s+(?:ele|isso|(?:o|a) (?:print|foto|imagem)))?(?=\s+(?:aqui|pra mim|para mim|no chat|na conversa)\s*$|\s*$)", ""); rest = Regex.Replace(rest, @"(?:\s+(?:aqui|agora|ai|pra mim|para mim|no chat|na conversa|por favor|pf|pfv|toda|inteira|completa))+\s*$", "");
            if (Regex.IsMatch(rest, @"^\s*(?:d?(?:a|essa|esta|minha|a minha|e)\s+tela(?:\s+(?:toda|inteira|completa|do (?:pc|computador|notebook)))?)?\s*$")) { head = t.Substring(0, before.Length); return true; }
            whole = false; if (Regex.IsMatch(rest, @"^\s*(?:d?(?:a|essa|esta)\s+janela|d?isso|d?isto)\s*$")) { head = t.Substring(0, before.Length); return true; }
            Match app = Regex.Match(rest, @"^\s*(?:da (?:tela|janela) )?d[oae]\s+(.{2,40}?)\s*$"); if (!app.Success || before != "" || Apps.Find(app.Groups[1].Value) == null) return false; of = app.Groups[1].Value; return true;
        }
        /// The steps, when no thinking is needed. null when it is not about this, or what comes before it needs thinking.
        internal static List<Step> Plan(string text, Func<string, List<Step>> first)
        {
            string head, of; bool whole; if (!Wanted(text, out head, out of, out whole)) return null; List<Step> l = new List<Step>(); if (head.Trim() != "") { l = first(head); if (l == null) return null; l = new List<Step>(l); } if (of != null) l.Add(new Step("abrir", of, null)); l.Add(new Step("foto", whole ? "tela" : "janela", null)); return l.Count > 8 ? null : l;
        }
        /// "me manda o print", "cadê o print?": the one taken a moment ago is brought again. null: there is none, or another one is wanted.
        internal static string Last(string text, Diary d, DateTime now)
        {
            if (!Regex.IsMatch(Talk.Plain(text ?? "").Trim().TrimEnd('.', '!', '?'), @"^(?:(?:e|mas|ue|entao|cara|agora)[, ]+)*(?:cade|(?:onde|aonde) (?:esta|ta|foi)|(?:me )?(?:mand|envi|mostr|pass)\w*(?: me)?(?: ai| aqui)?|quero ver|deixa eu ver) (?:o|a|esse|essa) " + What + @"(?: (?:que )?(?:(?:voce|vc|tu) )?(?:tirou|fez))?(?: (?:aqui|ai|agora|pra mim|para mim|no chat|na conversa|por favor))*$")) return null;
            for (int i = d.Talk.Count - 1; i >= 0 && (now - Store.Time(d.Talk[i].Time)).TotalHours < 2; i--) if (!d.Talk[i].Mine && d.Talk[i].With != null) foreach (string f in d.Talk[i].With) if (Path.GetFileName(f).StartsWith(Mark, StringComparison.Ordinal) && File.Exists(f)) return f; return null;
        }
        internal static Reply Answer(string text, Diary d, Around a)
        {
            string f = Last(text, d, a.Now); if (f == null) return null; Reply r = new Reply(Lang.T("Procurando o print…")); r.Later = delegate { a.Made.Add(f); return Lang.T("Aqui está o print."); }; return r;
        }
        /// Where the next one is kept. Two in the same second do not take the place of one another.
        internal static string Next(DateTime now) { string at = Path.Combine(Papers.Folder(true), Mark + now.ToString("yyyy-MM-dd HH-mm-ss")), f = at + ".png"; for (int i = 2; File.Exists(f); i++) f = at + " (" + i + ").png"; return f; }
        /// The AI said that it cannot see something that is in a program of this very computer.
        internal static bool Blind(string said) { return Regex.IsMatch(Talk.Plain(said ?? ""), @"\bnao (?:tenho|consigo|posso|sou capaz de|da para eu) (?:ter |o |como )*(?:acess\w*|ver|abrir|enxerg\w+|olhar|ler|visualiz\w+|verific\w+|consult\w+|entrar)\b|\b(?:i (?:do not|don't|can't|cannot) (?:have access|see|access|open|view))\b"); }
    }
}
