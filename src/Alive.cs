using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Something that was measured and may be worth calling the user for, without being asked.
    public sealed class Nudge { public Help Help; /* what one click does about it, when it is not the usual of its kind */ public string Key, Text, Veil; /* Veil: what to show when others may be looking at the screen */ public int Rank = 1; /* 3: cannot wait; 2: soon; 1: whenever there is room; grave: worth saying even when the AI has nothing to add */ public bool Grave; }

    /// What makes it speak first. It looks at what is already written down, never at the screen, and only between matches.
    /// The facts come from here; an AI that runs in this computer decides whether they are worth an interruption and says it
    /// in its own words. Nothing goes to the internet because of this.
    public static class Alive
    {
        /// Where the subject of a notice is on the phone, by the first word of its key.
        internal static string Page(string key) { switch ((key ?? "").Split(' ')[0]) { case "queda": case "prova": case "defeito": return "falls"; case "partida": return "games"; case "tarefa": case "perdida": return "tasks"; case "agenda": case "prazo": return "day"; case "bateria": case "memoria": case "fundo": case "reinicio": case "disco": return "pc"; default: return "talk"; } }
        public static string[] Levels { get { return new string[] { Lang.T("Nunca"), Lang.T("Às vezes"), Lang.T("Bastante") }; } }
        static string Clock_(DateTime t) { return t.ToString("t", Lang.Culture); }

        /// Everything new, the most serious first. level 2 also tells about what went as usual.
        public static List<Nudge> Look(int level, List<Session> played, List<Failure> falls, List<Chore> chores, Deed deed, double free, DateTime now) { return Look(level, played, falls, chores, deed, free, now, null); }
        public static List<Nudge> Look(int level, List<Session> played, List<Failure> falls, List<Chore> chores, Deed deed, double free, DateTime now, List<Suspect> suspects, List<Change> changes = null)
        {
            List<Nudge> l = new List<Nudge>(); if (level < 1) return l;
            Failure f = null; foreach (Failure x in falls) { double h = (now - Store.Time(x.Time)).TotalHours; if (h >= 0 && h < 12 && (f == null || Store.Time(x.Time) > Store.Time(f.Time))) f = x; }
            if (f != null)
            {
                int n = 0; foreach (Failure x in falls) { double days = (now - Store.Time(x.Time)).TotalDays; if (x.Kind == f.Kind && days >= 0 && days < 7) n++; } string game = f.Name ?? f.Game; Suspect first_ = suspects == null ? null : suspects.Find(delegate(Suspect x) { return x.Likely; }); DateTime since; string driver = first_ == null ? null : Changes.Driver(out since);
                List<Failure> card = falls.FindAll(delegate(Failure x) { return x.Graphics && x.When <= now && (now - x.When).TotalDays < 60; }); List<KeyValuePair<string, int>> tried = !f.Graphics || changes == null ? new List<KeyValuePair<string, int>>() : Diagnosis.Under(card, changes);
                l.Add(new Nudge { Key = "queda " + f.Time + f.Kind, Rank = 2, Grave = true, Text = (f.Title ?? "").TrimEnd('.') + ", " + Clock_(Store.Time(f.Time)) + (string.IsNullOrEmpty(game) ? "" : ", " + game) + ". " + (n > 1 ? Lang.T("Já são ") + n + Lang.T(" em 7 dias. ") : "") + (first_ == null ? Lang.T("O que havia logo antes está em Computador, Diagnóstico.") : Lang.T("Principal suspeito: ") + first_.Title + ". " + first_.Text + (first_.Kind == "ia" && first_.Value.StartsWith("placa") ? Lang.T(" Por isso a IA passou para o processador. Dá para voltar em Ajustes, Voz e IA.") : "")) + (tried.Count < 2 ? "" : Lang.T(" Não é uma versão do driver da NVIDIA: a placa já caiu com ") + string.Join(Lang.T(" e com "), tried.ConvertAll(delegate(KeyValuePair<string, int> x) { return x.Key; }).ToArray()) + ".") });
            }
            Session s = null; foreach (Session x in played) if (x.When != null && x.Seconds >= 900 && x.Fps > 0 && (s == null || Store.Time(x.When) > Store.Time(s.When))) s = x;
            if (s != null)
            {
                double ago = (now - Store.Time(s.When).AddSeconds(s.Seconds)).TotalMinutes; if (ago > 1 && ago < 45)
                {
                    List<double> usual = new List<double>(); for (int i = played.Count - 1; i >= 0 && usual.Count < 5; i--) { Session x = played[i]; if (x != s && x.Id == s.Id && x.Part == s.Part && x.Fps > 0 && x.Seconds >= 900) usual.Add(x.Fps); } double mean = 0; foreach (double x in usual) mean += x / usual.Count; double gap = usual.Count < 2 ? 0 : s.Fps / mean - 1; bool odd = Math.Abs(gap) >= .08, hot = s.Hot > 0;
                    if (level > 1 || odd || hot) l.Add(new Nudge { Key = "partida " + s.When, Grave = hot, Text = s.Title() + ": " + Ui.Long(s.Seconds) + ", " + s.Fps.ToString("0") + Lang.T(" FPS em média e ") + s.Low.ToString("0") + Lang.T(" no 1% mais lento.") + (odd ? " " + Math.Abs(gap * 100).ToString("0") + (gap < 0 ? Lang.T("% abaixo do seu normal.") : Lang.T("% acima do seu normal.")) : "") + (s.CpuLimit > .6 ? Lang.T(" O processador foi o limite em ") + (s.CpuLimit * 100).ToString("0") + Lang.T("% do tempo.") : s.GpuLimit > .6 ? Lang.T(" A placa foi o limite em ") + (s.GpuLimit * 100).ToString("0") + Lang.T("% do tempo.") : "") + (hot ? Lang.T(" A placa chegou perto da temperatura em que ela se desliga.") : "") });
                }
            }
            foreach (Chore c in chores) if (!c.On && c.Fails >= 3 && c.Last != null && (now - Store.Time(c.Last)).TotalDays < 2) l.Add(new Nudge { Key = "tarefa " + c.Id + c.Last, Grave = true, Help = new Help(Lang.T("Ligar de novo"), "chore:on:" + c.Id), Text = Lang.T("Parei a tarefa “") + Spot.Short(c.Text, 80) + Lang.T("” depois de ") + c.Fails + Lang.T(" falhas. ") + (string.IsNullOrEmpty(c.Result) ? "" : c.Result.TrimEnd('.') + ". ") + Lang.T("Dá para ligar de novo em Agente, Tarefas.") });
            foreach (Chore c in chores) { DateTime was = Store.Time(c.Missed); if (was == DateTime.MinValue || was > now || (now - was).TotalDays > 4) continue; bool cut = c.Result == Lang.T("Parou no meio: o programa fechou"); l.Add(new Nudge { Key = "perdida " + c.Id + c.Missed, Rank = 2, Grave = true, Help = new Help(Lang.T("Fazer agora"), "chore:now:" + c.Id), Text = cut ? Lang.T("O programa fechou no meio de “") + Spot.Short(c.Text, 80) + Lang.T("”, ") + Clock.When(was, now) + Lang.T(". Não repeti sozinho, porque uma parte pode ter sido feita.") : Lang.T("Passou a hora de “") + Spot.Short(c.Text, 80) + Lang.T("”, ") + Clock.When(was, now) + Lang.T(", e eu não fiz: o Box Box não estava rodando.") }); }
            if (deed != null && !string.IsNullOrEmpty(deed.Question) && deed.Fresh(now) && (now - Store.Time(deed.Time)).TotalMinutes > 4) l.Add(new Nudge { Key = "parado " + deed.Time, Rank = 2, Grave = true, Text = Lang.T("Ainda estou esperando a sua resposta para continuar “") + Spot.Short(Deed.First(deed.Request), 80) + "”: " + Spot.Short(deed.Question, 120) });
            if (free >= 0 && free < 12) l.Add(new Nudge { Key = "disco " + now.Year + "-" + now.DayOfYear / 7, Grave = true, Text = Lang.T("O disco do Windows está com ") + free.ToString("0.0", Lang.Culture) + Lang.T(" GB livres. Atualização e jogo novo podem falhar por falta de espaço.") });
            return l;
        }

        /// Not twice about the same thing, not too often, and not while the user asked for silence. said: "key|time", the oldest first.
        public static Nudge Pick(List<Nudge> l, List<string> said, Habits h, DateTime now) { return Pick(l, said, h, now, 0); }
        /// weary: how many in a row were ignored, about anything. What is serious waits less than what is only news.
        internal static Nudge Pick(List<Nudge> l, List<string> said, Habits h, DateTime now, int weary)
        {
            if (h.Spark < 1 || h.Mode == "saver" || h.Asleep(now)) return null; int today = 0; DateTime last = DateTime.MinValue; HashSet<string> keys = new HashSet<string>(); foreach (string s in said) { int i = s.LastIndexOf('|'); if (i < 0) continue; DateTime t = Store.Time(s.Substring(i + 1)); keys.Add(s.Substring(0, i)); if (t.Date == now.Date) today++; if (t > last) last = t; }
            int most = h.Spark > 1 ? 10 : 4; double gap = h.Spark > 1 ? 15 : 60, gone = last == DateTime.MinValue || last > now ? double.MaxValue : (now - last).TotalMinutes; return l.Find(delegate(Nudge n) { int w = n.Rank >= 2 ? Math.Max(0, weary - 2) : weary; return today < (n.Rank >= 2 ? most : Math.Max(1, most >> Math.Min(w, 8))) && gone >= Senses.Gap(gap, w) && !keys.Contains(n.Key); });
        }
        public static void Mark(Diary d, Nudge n, DateTime now) { d.Sparks.Add(n.Key + "|" + Store.Stamp(now)); if (d.Sparks.Count > 60) d.Sparks.RemoveRange(0, d.Sparks.Count - 60); d.Dirty = true; }

        const string Say_ = "Você é o Box Box, um assistente que mora no computador da pessoa e às vezes puxa conversa. Aconteceu algo e você decide se vale interromper.\nfalar: false se é rotina, se ela já sabe pela conversa recente ou se não muda nada para ela.\nmensagem: uma ou duas frases curtas, como um amigo que entende de PC. Diga o que aconteceu e por que importa. Pode terminar com uma pergunta curta. Use só os fatos e os números dados: não invente causa, conselho nem número. Não prometa fazer nada.";
        /// In the words of the AI of this computer, or as it was measured when there is none. What is grave is always said as it was measured: there the AI has nothing to decide. null: it thought about it and it is not worth it.
        internal static string Say(Nudge n, List<Line> talk, bool local)
        {
            if (!local || n.Grave) return n.Text; System.Text.StringBuilder b = new System.Text.StringBuilder(); for (int i = Math.Max(0, talk.Count - 6); i < talk.Count; i++) b.Append(talk[i].Mine ? "Pessoa: " : "Você: ").Append(Spot.Short(talk[i].Text, 160)).Append('\n'); Dictionary<string, object> r; Relief.Inside = true; /* nobody asked: it does not leave this computer */ try { r = Ai.Json(Inquiry.Think(Say_ + (Lang.En ? " Write in English." : ""), "Fato medido: " + n.Text + "\n\nConversa recente:\n" + b, "falar:boolean,mensagem:string:300")); } catch (AiError) { return n.Text; } finally { Relief.Inside = false; }
            if (!Ai.Yes(r, "falar")) return null; string s = Ai.Str(r, "mensagem").Trim(); return Faithful(s, n.Text) ? s : n.Text;
        }
        /// Every number that it says has to be one of those that were measured.
        internal static bool Faithful(string s, string fact) { if (s.Length < 12 || s.Length > 320) return false; HashSet<string> known = new HashSet<string>(); foreach (Match m in Regex.Matches(fact, @"\d+(?:[.,:]\d+)*")) known.Add(m.Value); foreach (Match m in Regex.Matches(s, @"\d+(?:[.,:]\d+)*")) if (!known.Contains(m.Value)) return false; return true; }
    }
}
