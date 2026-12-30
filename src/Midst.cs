using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The request that is being done on the screen, written to the disk before each step and after it. If the program closes or the light goes out, this is what tells
    /// how far it went: what was done is not done again, and the step that nobody saw end is looked at before anything else.
    static class Midst
    {
        internal const string Name = "passos-no-meio.json"; const string Agreed = "Já teve o sim da pessoa e pode já ter sido feito: "; const int Soon = 15; // minutes in which going on by itself still is what the person expects
        /// This program is closing with the work in the middle: it is left as it is, and it is not the person who stopped it.
        internal static volatile bool Leaving;
        /// The person chose Sair with the agent at work: that is stopping it. It is written beside the request, with the goals that were in the middle of a turn, because an update, a restart of Windows and a fall also close the program, and those go on.
        internal const string Out = "saiu-no-meio.txt";
        internal static void Leave(string folder, List<string> working) { try { Store.Put(Path.Combine(folder, Out), System.Text.Encoding.UTF8.GetBytes(string.Join("\n", working.ToArray())), false); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// null when nobody stopped it.
        internal static List<string> Stopped(string folder) { try { string f = Path.Combine(folder, Out); return File.Exists(f) ? new List<string>(Crypt.Text(f).Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        internal static void Forget(string folder) { try { File.Delete(Path.Combine(folder, Out)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        static string At(string folder) { return Path.Combine(folder, Name); }
        internal static void Gone(string folder) { try { File.Delete(At(folder)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        internal static bool Any(string folder) { return folder != null && File.Exists(At(folder)); }
        internal static Journey Read(string folder, out DateTime when) { when = DateTime.MinValue; try { if (!Any(folder)) return null; when = File.GetLastWriteTime(At(folder)); return Journey.Parse(Crypt.Text(At(folder))); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }

        /// What was going on becomes something that can be continued. go: the request, when it is right to go on without asking. false: there was nothing in the middle.
        internal static bool Recover(Journey j, DateTime when, Diary d, DateTime now, out string go, bool stopped = false)
        {
            go = null; if (j == null || j.End != null || d.Doing == null) return false; string request = Request(j, d.Doing); if (string.IsNullOrEmpty(request)) { d.Doing = null; d.Dirty = true; return false; }
            Stride open = j.Steps.FindLast(delegate(Stride s) { return s.Open; }); List<string> agreed = Allowed(j); bool again = d.Deed != null && d.Deed.Cut && Talk.Plain(d.Deed.Request) == Talk.Plain(request), begun = open != null && open.State == "now";
            Deed w = new Deed { Request = request, Time = Store.Stamp(now), Did = Did(j), Trail = Which.Cover(Trail(j, agreed)), Cut = true, Steps = j.Id, Said = stopped ? Lang.T("Você saiu do Box Box no meio.") : Lang.T("O programa fechou no meio."), Stuck = begun ? Lang.T("o programa fechou enquanto eu fazia isto: ") + Talk.Lower(open.Say) : Lang.T("o programa fechou no meio") };
            Topic of = Topic.Get(d, d.Doing.Topic ?? Topic.Day); d.Deed = w; if (of != null) of.Deed = w; d.Doing = null; d.Dirty = true;
            double gone = (now - when).TotalMinutes; if (gone >= 0 && gone <= Soon && !stopped && !again && agreed.Count == 0 && !Replays(request)) go = request; return true;
        }
        /// As it was asked, unless something secret was taken out of it or it did not fit.
        static string Request(Journey j, Line doing) { string s = (j.Request ?? "").Trim(); return s != "" && s.Length < 300 && !s.EndsWith("…") && s.IndexOf('•') < 0 ? s : doing.Text; }
        /// A fixed list of steps, or a path learned before, would start from the first one again.
        internal static bool Replays(string request) { List<Step> l = Reflex.Plan(request); return l != null && l.Count > 1; }
        static List<string> Allowed(Journey j) { string yes = Lang.T(" Você deixou."); return j.Steps.FindAll(delegate(Stride s) { return s.Asked != null && s.Asked.EndsWith(yes) && s.State != "fail" && s.State != "none"; }).ConvertAll<string>(delegate(Stride s) { return s.Asked.Substring(0, s.Asked.Length - yes.Length); }); }
        static List<string> Did(Journey j) { return j.Steps.FindAll(delegate(Stride s) { return s.State == "ok"; }).ConvertAll<string>(delegate(Stride s) { return Talk.Lower(s.Act ?? s.Say); }); }
        /// For the AI that goes on. The end is what matters most, so the beginning is what goes away when it is long.
        static string Trail(Journey j, List<string> agreed)
        {
            List<string> l = j.Steps.ConvertAll<string>(delegate(Stride s) { return (s.Act ?? s.Say) + " -> " + (s.State == "ok" ? "deu certo" + (s.Got == null ? "" : ": " + s.Got) : s.State == "none" ? "nada mudou na tela" : s.State == "fail" ? "falhou: " + s.Got : s.State == "now" ? "o programa fechou aqui; olhe na tela se já aconteceu antes de repetir" : "não foi feito"); });
            string all = string.Join("\n", l.ToArray()); if (all.Length > 1300) all = "…" + all.Substring(all.Length - 1300); foreach (string s in agreed) all = Agreed + s + "\n" + all; return all;
        }
        /// A question for something that already had a yes before the program closed says so. The second yes is the person's, and never a repetition nobody noticed.
        internal static string Warn(string before, string question)
        {
            if (string.IsNullOrEmpty(before)) return question; foreach (string s in before.Split('\n')) if (s.StartsWith(Agreed) && Recall.Alike(s.Substring(Agreed.Length), question) >= .4) return question + Lang.T("\nAtenção: você já tinha deixado isto antes de o programa fechar, e pode já ter sido feito. Confira antes."); return question;
        }
        /// The same request, continued after being cut: the way learned before would begin again from the first step.
        internal static bool Continues(Diary d, string text) { Deed w = Deed.Current(d, DateTime.Now); return w != null && w.Cut && !w.Good && Talk.Plain(Deed.First(text)) == Talk.Plain(Deed.First(w.Request)); }

        /// A task that only looks and tells. Doing it again after it was cut harms nobody; anything else waits for the person.
        internal static bool Harmless(string text)
        {
            string p = Talk.Plain(text ?? "").Trim(); return Regex.IsMatch(p, @"^(?:me (?:diz|diga|fala|fale|conta|conte|mostra|mostre|traz|traga|resum\w+)|resum[aei]\w*|pesquis\w+|busc\w+|busque|procur\w+|verifi\w+|confer\w+|ve|veja|olh[ae]|qual|quais|quanto|quantos|quantas|como|previsao|clima|tempo|cotacao|noticias)\b") && !Regex.IsMatch(p, @"\b(?:envi\w*|mand\w*|apag\w*|exclu\w*|remov\w*|delet\w*|compr\w*|pag(?:a|ar|ue|o)|assin\w*|salv\w*|cri(?:a|ar|e)|escrev\w*|anot\w*|marc\w*|agend\w*|reserv\w*|mov(?:e|er|a)|organiz\w*|lig(?:a|ar|ue)|deslig\w*|abr\w+|fech\w*|toc(?:a|ar)|toque|post\w*|public\w*|respond\w*|preench\w*|coloc\w*|bot(?:a|e)|poe|baix\w*|atualiz\w*|instal\w*|roda|rode|execut\w*|encaminh\w*|repass\w*|reinici\w*|desinstal\w*|renome\w*|cancel\w*|compartilh\w*|limp(?:a|e|ar)|imprim\w*|(?:des)?ativ(?:a|e|ar)|(?:des)?conect\w*|copi(?:a|e|ar)|col(?:a|e|ar)|troc\w*|mud(?:a|e|ar)|alter(?:a|e|ar)|aplic(?:a|ar)|aplique|confirm\w*|aceit(?:a|e|ar)|recus\w*|cli(?:ca|car|que)|apert(?:a|e|ar)|inscrev\w*|cadastr\w*|transf\w*|convert\w*|grav(?:a|e|ar)|edit(?:a|e|ar)|corrig\w*|corrij\w*|inici(?:a|e|ar)|aument\w*|diminu\w*|vend(?:a|e|er)|doa|doe|doar|jog(?:a|ar|ue)|pint(?:a|e|ar)|desenh\w*)\b") && Reflex.Plan(text) == null;
        }
    }
}
