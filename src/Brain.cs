using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What the assistant answers, and what has to happen because of it.
    public sealed class Reply
    {
        public string Text; public Mood Mood = Mood.Calm; public Action<Config> Change; public int Command; public string Page, Act; // Page: where the window should go; Act: something for the agent to do on the screen
        Func<string> later; public Func<string> Later { get { return later; } set { later = Relief.Signed(value); } } // the answer depends on the internet; Text is what to show meanwhile
        public bool Lost;                        // it did not understand
        public Reply(string text) { Text = text; }
    }

    /// What it can look at to answer. All of it was measured or told by the user.
    public sealed class Around { public Stats Stats = new Stats(); public Config Config = new Config(); public Dictionary<string, GameInfo> Games = new Dictionary<string, GameInfo>(); public List<Failure> Falls = new List<Failure>(); public Mate Mate; /* who the sentence was for */ public Func<string> Mail; /* one line about the e-mail, for the summary */ public DateTime Now = DateTime.Now;
        // What an answer that takes time, or a tool of the AI, uses to act: the diary on the disk, the settings, the program near the clock.
        public List<string> Files = new List<string>(), Made = new List<string>(); /* Files: what came with the message; Made: what was created to answer it */ public bool Spoken; /* it came by voice, and may have been misheard */ public string Far; /* asked from a phone that may not touch this computer: what to say instead */ public bool Alone; /* a scheduled task is being done, with nobody there */ public Func<Diary> Read; public Action<Action<Diary>> Edit; public bool Unsaved; /* the last Edit did not reach the disk */ public Action<Action<Config>> Apply; public Action<int> Command; public Func<int, string> Heard; public Action<string> Step;
        /// The same, for a piece of work done with nobody there.
        public Around Apart() { Around x = (Around)MemberwiseClone(); x.Alone = true; x.Step = null; return x; } } // Heard: what was said around in the last seconds; Step: what is taking time

    /// Understands a request and answers it with fixed rules: the same question always gets the same kind of answer, and
    /// what it does not know, it says it does not know.
    public static partial class Brain
    {
        static readonly CultureInfo Br = Talk.Br;
        static string N(double v, string f) { return v.ToString(f, Br); }
        static bool Has(string all, params string[] any) { foreach (string s in any) if (all.Contains(" " + s + " ")) return true; return false; }
        static string Count(int n, string one, string many) { return n + " " + Lang.T(n == 1 ? one : many); }
        /// Cuts the beginning of a sentence, word by word, when it matches. null when it does not.
        internal static string After(string text, string pattern) { List<Word> t = Talk.Read(text); string all = ""; List<int> ends = new List<int>(); foreach (Word w in t) { all += w.N + " "; ends.Add(all.Length); } Match m = Regex.Match(all, "^(?:" + pattern + ") "); if (!m.Success) return null; int skip = ends.FindIndex(delegate(int e) { return e >= m.Length; }) + 1; return Talk.Join(t, skip, t.Count).Trim(' ', ',', '?'); }

        public static Reply Answer(string text, Diary d, Around a)
        {
            d.Quick = false; if (a.Files.Count > 0) return Lend.Came((text ?? "").Trim(), d, a) ?? Hand.Came((text ?? "").Trim(), a) ?? Papers.Answer((text ?? "").Trim(), d, a); text = (text ?? "").Trim(); bool paper = text.IndexOf('\n') >= 0; if (text.Length > (paper ? 8000 : 600)) text = text.Substring(0, paper ? 8000 : 600); text = Regex.Replace(text, @"^(?:(?:oi|ei|ok|ol[aá]|opa)[ ,]+)?(?:box,? ?box\b)[ ,:!]*", "", RegexOptions.IgnoreCase); if (text == "") return new Reply(Lang.T("Oi. O que você precisa?"));
            if (Reach.Ends(text) || Lang.En && Reach.Ends(English.Turn(text) ?? "")) { if (Reach.Busy) { Reach.Stop(); return Slow(Lang.T("Parando…"), delegate { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); while (Reach.Busy && w.ElapsedMilliseconds < 7000) System.Threading.Thread.Sleep(50); return Reach.Busy ? Lang.T("Mandei parar, mas o agente ainda não confirmou. Use o botão Parar na tela.") : Lang.T("Parei."); }); } if (Reach.Shuts(text, true)) { Reach.Call(Reach.Halt, null, false); return new Reply(Lang.T("Não tem nada rodando agora.")); } }
            if (a.Read != null && !a.Alone && Reach.Busy && Reach.One.State == Reach.Asking) { Reach r_ = Reach.One; if (!r_.Sure) { r_.Tell(true, text); return new Reply(Lang.T("Certo, vou continuar.")); } bool yes = Regex.IsMatch(Talk.Plain(text), "^(?:sim|pode|pode sim|sim pode|faz|faca|pode fazer|ok|isso|yes|go ahead)[.!]*$"); if (yes || Regex.IsMatch(Talk.Plain(text), "^(?:nao|nao pode|nao faz|nao faca|cancela|no)[.!]*$")) { r_.Tell(yes, ""); return new Reply(yes ? Lang.T("Certo, vou continuar.") : Lang.T("Certo, não faço.")); } }
            if (a.Read != null && !a.Alone && Reach.Busy && Reach.One.State == Reach.Running && (Deed.Amends(text) || Deed.Corrects(text))) { Reply m_ = new Reply(Lang.T("Certo, mudando o pedido.")); m_.Act = text; return m_; }
            if (Vigil.Ends(text)) { Reach.Call(Reach.Halt, null, false); return new Reply(Lang.T("Certo, parei de olhar a tela.")); } if (a.Config.Has("agent") && !a.Alone && Vigil.Wanted(text) != null) { Reply v = new Reply(Lang.T("Estou de olho na tela.")); v.Act = text; return v; }
            if (a.Config.Has("agent") && !a.Alone && Preview.Wanted(text)) { Reply p = new Reply(Lang.T("Montando o plano. Não vou mexer em nada.")); p.Act = text; return p; }
            Mate mate = Ai.Ready && a.Read != null ? Mate.Find(text, d.Setup) : null; if (mate != null) { d.Into = mate.Topic; if (Topic.Get(d, mate.Topic) == null) d.Topics.Add(new Topic { Id = mate.Topic, Name = mate.Name, Named = true, Time = Store.Stamp(a.Now) }); a.Mate = mate; string whole = text; return Slow(mate.Name + "…", delegate { return Ai.Ask(whole, a.Read(), null, a, a.Step); }); }
            string said = text; if (Lang.En) text = English.Turn(text) ?? text;
            Reply r = Senses.Answer(text, d, a.Now) ?? Crafted(said, d, a) ?? Plugs.Answer(text, d, a) ?? Texts.Answer(said, d, a) ?? Own.Answer(said) ?? Dub.Came(said, a) ?? Term.Typed(text, d, a) ?? Papers.Draw(text, d, a) ?? Cutout.Answer(text, Past.Folder, a) ?? Mend(text, d, a) ?? Snap.Answer(text, d, a) ?? Itself(text, d, a) ?? (Ai.Ready && a.Read != null && (Double(text) || Works(text, a)) ? null : Fixed(text, d, a)) ?? Resume(text, d, a) ?? Doing(text, d, a) ?? Free(said, d, a); if (r == null) { r = new Reply(Lang.T("Isso eu ainda não sei responder. Escreva \"ajuda\" para ver o que eu entendo. Com uma inteligência artificial, em Ajustes, Voz e IA, eu respondo perguntas livres.")); r.Lost = true; r.Mood = Mood.Thinking; } return r;
        }
        /// The person corrects what the agent has just answered: the first request goes on, and not a new one made from the wrong answer.
        internal static Reply Mend(string text, Diary d, Around a)
        {
            Deed w = Deed.Current(d, a.Now); if (w == null || w.Question != null || string.IsNullOrEmpty(w.Said) || !a.Config.Has("agent") || !Ai.Ready || !Deed.Corrects(text)) return null; string id = d.Into != null && Topic.Get(d, d.Into) != null ? d.Into : Topic.Now(d); Line last = d.Talk.FindLast(delegate(Line l) { return !l.Mine && (l.Topic ?? Topic.Day) == id; }); if (last == null || Talk.Plain(Spot.Short(last.Text, 60)) != Talk.Plain(Spot.Short(w.Said, 60))) return null;
            Reply r = new Reply(Lang.T("Certo, entendi errado. Vou de novo, com o seu pedido inteiro.")); r.Act = Deed.Mend(w.Request, w.Said, text); r.Mood = Mood.Thinking; return r;
        }
        /// Asked about its own work: what is written down is said, and what is happening now if it is still working.
        internal static Reply Itself(string text, Diary d, Around a)
        {
            if (!Deed.Itself(text) || !a.Config.Has("agent")) return null; if (a.Read != null && !a.Alone && Reach.Busy) return new Reply(Lang.T("Ainda estou trabalhando. Agora: ") + Reach.One.Say.TrimEnd('.') + "."); Deed w = Deed.Current(d, a.Now) ?? d.Deed; if (w == null || string.IsNullOrEmpty(w.Request) || Math.Abs((a.Now - Store.Time(w.Time)).TotalHours) > 48) return null; Reply r = new Reply(w.Tell()); r.Mood = Mood.Thinking; return r;
        }
        /// The answer to what the agent was asking when it stopped, said anywhere: the task goes on from there.
        internal static Reply Resume(string text, Diary d, Around a)
        {
            Deed w = Deed.Current(d, a.Now); if (w == null || w.Question == null || !w.Ends(d, a.Now) || !a.Config.Has("agent") || !Deed.Answers(text)) return null; Reply r = new Reply(Lang.T("Entendi. Continuo de onde parei.")); r.Act = Deed.Join(w.Request, text); r.Mood = Mood.Thinking; w.Question = null; if (d.Deed != null && d.Deed.Time == w.Time) d.Deed.Question = null; d.Dirty = true; return r;
        }
        /// A task inside a program, with several parts, is for the agent. A fixed rule would catch one word of it, like "jogados", and answer something else.
        internal static bool Works(string text, Around a) { return a.Config.Has("agent") && Reflex.Acts(text) && Talk.Words(text).Count >= 7 && Apps.Named(text).Count > 0 && Songs.Parse(text) == null && !Regex.IsMatch(Talk.Plain(text), @"\b(?:lembr\w*|anot\w*|timer|alarme|despert\w*|cronometr\w*)\b"); }
        /// "faz o que eu pedi": the last request, done for real this time.
        internal static bool Asked(string text) { return Regex.IsMatch(Talk.Plain(text ?? "").Trim().TrimEnd('.', '!', '?'), @"^(?:(?:mas|cara|po|mano|nao|entao|so|agora)[, ]+)*(?:faz|faca|fazer|executa|cumpre|do|just do)(?: ai| logo| entao| direito| so)* (?:o que|oq|o q|aquilo que|what)(?: eu| i)?(?: te| ja)? (?:pedi|falei|mandei|disse|asked|said)(?: \w+){0,3}$"); }
        static Reply Fixed(string text, Diary d, Around a) { Reply r = Rules(text, d, a); d.Quick = r != null; if (r != null && r.Later == null && r.Act == null) Bill.Free(); return r; }
        /// Something to be done on the screen goes to the agent. Without a key, only what it knows how to do by itself.
        static Reply Doing(string text, Diary d, Around a)
        {
            if (a.Config.Has("agent")) text = Apps.Heard(text); Reflex.Near = Reflex.About(d, a.Now); if (!a.Config.Has("agent") || Papers.Wanted(text) && Ai.Ready) return null; { Deed over = Regex.IsMatch(Talk.Plain(text ?? "").Trim(), @"^(?:pode )?(?:continua|continuar|continue|segue|prossiga|go on|keep going)[ .!]*$") ? Deed.Current(d, a.Now) : null; if (over != null && over.Good) return new Reply(Lang.T("Esse pedido eu já terminei. Se quiser mudar alguma coisa, me diga o quê.")); } text = Again(text, d, a) ?? text; if (Lang.En) text = English.Turn(text) ?? text; string lesson; if (Lesson.Wanted(text, out lesson)) { Reply l = new Reply(Lang.T("Estou vendo. Faça do seu jeito e clique em Terminei.")); l.Act = text; return l; } if (Guide.Wanted(text)) { Reply g = new Reply(Lang.T("Vou mostrando na tela. É você quem clica.")); g.Act = text; return g; } Tape play = Plays.Known(text, a.Stats.Key); if (play != null) { if (a.Stats.Game == null || a.Stats.Key != play.Key) return new Reply(Lang.T("Isso eu aprendi em ") + play.Game + Lang.T(". Abra o jogo e peça de novo.")); Reply t = new Reply(Lang.T("Repetindo em ") + play.Game + Lang.T(". Qualquer tecla para.")); t.Act = text; return t; } bool study = Ai.Ready && Inquiry.Wanted(text), sure = study || Ai.Ready && Seeing(text) || Lesson.Knows(text) || Reflex.Plan(text) != null || Reflex.Draws(text) && (Ai.Ready || Artist.Ready()); if (!sure && !(Reflex.Acts(text) && Ai.Ready)) return null; Reply r = new Reply(study ? Lang.T("Pesquisando. Vou ler os sites e trazer o resultado para cá. Para interromper, use o botão Parar na tela.") : Lang.T("Fazendo. Para interromper, use o botão Parar na tela.")); r.Act = text; r.Mood = Mood.Thinking; return r;
        }
        /// "olha a tela direito": the last request goes again, looking at what is there now. Without one, it tells what it sees.
        internal static bool Seeing(string text) { return Regex.IsMatch(Talk.Plain(text ?? "").Trim().TrimEnd('.', '!', '?'), @"^(?:(?:mas|cara|po|mano|nao)[, ]+)*(?:(?:olh|v[ei]|vej|analis|observ|enxerg)\w* (?:bem )?(?:a |pra |para a |na )?(?:minha )?tela(?: \w+){0,3}|(?:o que|oq) (?:tem|voce (?:ve|esta vendo|ta vendo)|esta aparecendo|ta aparecendo) (?:n?a )?(?:minha )?tela(?: \w+){0,2}|tenta (?:de novo|outra vez|novamente)(?: \w+){0,3})$"); }
        /// "eu já tenho a Steam instalada": the answer to a request that went looking for it somewhere else. The request itself, to be done again.
        internal static string Again(string text, Diary d, Around a)
        {
            if (Seeing(text) || Asked(text)) { for (int i = d.Talk.Count - 1; i >= 0 && (a.Now - Store.Time(d.Talk[i].Time)).TotalMinutes < 10; i--) if (d.Talk[i].Mine && d.Talk[i].Text != text && !Seeing(d.Talk[i].Text) && !Asked(d.Talk[i].Text)) { string t_ = d.Talk[i].Text; if (d.Deed != null && d.Deed.Fresh(a.Now) && Which.Cover(d.Deed.Request) == t_) t_ = d.Deed.Request; return Reflex.Acts(t_) ? t_ : null; } return null; }
            Match m = Regex.Match(Talk.Plain(text).Trim().TrimEnd('.', '!'), @"^(?:(?:mas|nao|ue|po|cara)[, ]+)*(?:eu )?(?:ja )?(?:tenho|esta|ta) (?:ja )?(.+?) (?:ja )?(?:instalad[oa]|baixad[oa])(?: .*)?$|^(?:(?:mas|nao)[, ]+)*(?:o |a )?(.+?) (?:ja )?(?:esta|ta) (?:ja )?instalad[oa](?: .*)?$"); if (!m.Success) return null; string app = Apps.Bare(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value); if (Apps.Find(app) == null) return null;
            for (int i = d.Talk.Count - 1; i >= 0 && (a.Now - Store.Time(d.Talk[i].Time)).TotalMinutes < 10; i--) if (d.Talk[i].Mine && d.Talk[i].Text != text && Talk.Plain(d.Talk[i].Text).Contains(app) && Reflex.Acts(d.Talk[i].Text)) return d.Talk[i].Text; return "abre " + app;
        }
        /// The fixed rules, in the order that decides between two readings of the same sentence. null when none of them applies.
        public static Reply Rules(string text, Diary d, Around a)
        {
            string over = Tidy(d, a.Now), all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; if (over != null) d.Heard(false, over, a.Now);
            return Stores(text, all, d, a) ?? Sommelier.Answer(text) ?? Switches.Answer(all, a.Config) ?? Letters.Answer(text, all, a) ?? House.Answer(all) ?? HomeTalk.Answer(text, all, d, a) ?? Hand.Answer(text, all, a) ?? Paper(text, all, d, a) ?? Bill.Answer(all) ?? Manner.Answer(all, d) ?? Goal.Answer(text, all, d, a) ?? Chore.Answer(text, all, d, a) ?? Marked(all, d, a) ?? Amend(text, all, d, a) ?? Unmark(text, d, a.Now) ?? Past.Answer(text, d, a) ?? Drawer.Answer(text, all, d, a) ?? Kitchen(text, all, d, a) ?? Failures.Answer(all, Past.Folder == null ? null : System.IO.Path.Combine(Past.Folder, "falhas.json"), a.Now) ?? Blame.Answer(all, a) ?? Repeat(all, d) ?? Recap(all, a) ?? Songs.Answer(text, a) ?? Captions(all, d) ?? Translate(text, all) ?? Habit(text, all, d, a) ?? Selling(text, all, d, a) ?? Buy(text, all, d, a) ?? Shopping(text, d) ?? Money(text, d, a) ?? Watch(text, all, d) ?? Kept(text, all, d, a) ?? Facts(text, all, a) ?? Promises(text, all, d, a) ?? Dates(text, all, d, a) ?? Timers(text, all, d, a) ?? Commands(all, a) ?? Calendar(all, a.Now) ?? Outside(text, all, d) ?? Computer(all, a) ?? Morning(all, d, a) ?? Counting(text) ?? Greeting(all, d, a) ?? Manners(all);
        }
        static Reply Repeat(string all, Diary d) { if (!Regex.IsMatch(all, "^ (repete|repita|repetir|fala de novo|o que voce disse) $")) return null; Line l = d.Talk.FindLast(delegate(Line x) { return !x.Mine; }); return new Reply(l == null ? Lang.T("Ainda não falei nada hoje.") : l.Text); }

        // ---- lists, money, notes
        static Reply Shopping(string text, Diary d)
        {
            Grocery.Order o = Grocery.Parse(text); if (o == null) return null; List<Item> now = d.Missing; if (o.Kind == "clear") { int n = d.Shopping.Count; d.Shopping.Clear(); d.Dirty = true; return new Reply(n == 0 ? Lang.T("A lista já estava vazia.") : Lang.T("Lista limpa.")); }
            if (o.Kind == "read") { List<string> l = new List<string>(); foreach (Item i in now) l.Add(Talk.Lower(i.Name)); return new Reply(l.Count == 0 ? Lang.T("A lista de compras está vazia.") : Lang.T("Na lista: ") + Talk.List(l) + "."); }
            List<string> done = new List<string>(), had = new List<string>(); foreach (string name in o.Items)
            {
                string key = Grocery.Key(name); Item old = now.Find(delegate(Item i) { return Grocery.Key(i.Name) == key; }) ?? (o.Kind == "remove" ? now.Find(delegate(Item i) { return Grocery.Key(i.Name).Split(' ')[0] == key.Split(' ')[0] && key.Split(' ')[0].Length >= 3; }) : null);
                if (o.Kind == "remove") { if (old == null) had.Add(Talk.Lower(name)); else { old.Done = true; done.Add(Talk.Lower(old.Name)); } } else if (old != null) had.Add(Talk.Lower(name)); else { d.Shopping.RemoveAll(delegate(Item i) { return i.Done && Grocery.Key(i.Name) == key; }); Item x = new Item(); x.Name = name; d.Shopping.Add(x); done.Add(Talk.Lower(name)); }
            }
            if (done.Count > 0) d.Dirty = true; int left = d.Missing.Count; string tail = left == 0 ? Lang.T(" Não falta mais nada.") : " " + (left == 1 ? Lang.T("Falta 1 item.") : Lang.T("Faltam ") + left + Lang.T(" itens.")); if (o.Kind == "remove") return new Reply(done.Count == 0 ? Lang.T("Não achei ") + Talk.List(had) + Lang.T(" na lista.") : Lang.T("Risquei ") + Talk.List(done) + "." + tail); return new Reply(done.Count == 0 ? Talk.Upper(Talk.List(had)) + Lang.T(" já estava na lista.") : Lang.T("Coloquei ") + Talk.List(done) + Lang.T(" na lista."));
        }
        /// The biggest groups first: "Mercado R$ 320,00, jogos R$ 249,90".
        static string Split(Diary d, string period, DateTime now) { Dictionary<string, decimal> g = new Dictionary<string, decimal>(); DateTime[] r = Purse.Range(period, now); foreach (Spend s in d.Money) { DateTime at = Store.Time(s.Time); if (s.Earned || at < r[0] || at >= r[1]) continue; string k = Talk.Lower(Lang.T(s.Group ?? s.Title ?? "outros")); decimal v; g.TryGetValue(k, out v); g[k] = v + s.Value; } List<string> l = new List<string>(g.Keys); l.Sort(delegate(string x, string y) { return g[y].CompareTo(g[x]); }); List<string> say = new List<string>(); foreach (string k in l) if (say.Count < 4) say.Add(k + " " + Talk.Money(g[k])); return Talk.Upper(string.Join(", ", say.ToArray())) + (l.Count > 4 ? Lang.T(" e outros.") : "."); }
        static Reply Money(string text, Diary d, Around a)
        {
            Purse.Order o = Purse.Parse(text); if (o == null) return null; if (o.Kind == "budget") { d.Budget = o.Value; d.Dirty = true; return new Reply(Lang.T("Orçamento do mês: ") + Talk.Money(o.Value) + Lang.T(". Aviso quando chegar em 80%.")); }
            if (o.Kind == "undo") { if (d.Money.Count == 0) return new Reply(Lang.T("Não há nenhum lançamento para apagar.")); Spend l = d.Money[d.Money.Count - 1]; d.Money.RemoveAt(d.Money.Count - 1); d.Dirty = true; return new Reply(Lang.T("Apaguei ") + Talk.Money(l.Value) + ", " + Lang.T(l.Title) + "."); }
            if (o.Kind == "sum") { decimal t = d.Spent(o.Period, o.Group, a.Now); string what = o.Group == null ? "" : Lang.T(" com ") + Talk.Lower(Lang.T(o.Group)); return new Reply(t == 0 ? Lang.T("Nenhum gasto") + what + Lang.T(" anotado ") + Purse.Say(o.Period) + "." : Lang.T("Você gastou ") + Talk.Money(t) + what + " " + Purse.Say(o.Period) + "." + (o.Group == null && o.Period == "month" && d.Budget > 0 ? Lang.T(" São ") + N((double)(t / d.Budget * 100), "0") + Lang.T("% do orçamento.") : "") + (t > 0 && o.Group == null && Regex.IsMatch(Talk.Plain(text), @"\b(?:com o que|com que|em que|no que|onde)\b") ? " " + Split(d, o.Period, a.Now) : "")); }
            decimal before = d.Spent("month", null, a.Now); Spend s = new Spend(); s.Value = o.Value; s.Title = o.Title; s.Group = o.Group; s.Earned = o.Kind == "earn"; s.Time = Store.Stamp(a.Now); d.Money.Add(s); d.Dirty = true; Reply r = new Reply((s.Earned ? Lang.T("Anotei a entrada de ") : Lang.T("Anotei ")) + Talk.Money(s.Value) + (s.Earned && s.Title == "Entrada" ? "" : ", " + Lang.T(s.Title)) + "."); if (s.Earned) return r; decimal now = before + s.Value; r.Text += Lang.T(" No mês: ") + Talk.Money(now) + ".";
            if (d.Budget > 0) if (before < d.Budget && now >= d.Budget) { r.Text += Lang.T(" Passou do orçamento de ") + Talk.Money(d.Budget) + "."; r.Mood = Mood.Startled; } else if (before < d.Budget * .8m && now >= d.Budget * .8m) r.Text += Lang.T(" Já são ") + N((double)(now / d.Budget * 100), "0") + Lang.T("% do orçamento."); return r;
        }
        static Reply Kept(string text, string all, Diary d, Around a)
        {
            string s = After(text, "(?:pode )?(?:lembre-se|lembra|guarda|guarde|memoriza|memorize|aprende|aprenda) (?:de )?que"); if (!string.IsNullOrEmpty(s)) return new Reply(Learn(d, s, a.Now));
            s = After(text, "(?:eu )?moro em"); if (!string.IsNullOrEmpty(s) && s.Length <= 60) { d.City = Talk.Upper(s); d.Dirty = true; return new Reply(Lang.T("Certo, você mora em ") + d.City + Lang.T(". Uso isso para a previsão do tempo.")); }
            s = After(text, "(?:esquece|esqueca|esquecer) (?:de )?(?:que|sobre|o|a)"); if (!string.IsNullOrEmpty(s)) { List<int> f = Recall.Find(s, d.Memories.ConvertAll(delegate(Jot x) { return x.Text; })); if (f.Count == 0) return new Reply(Lang.T("Não tenho nada guardado sobre isso.")); string gone = d.Memories[f[0]].Text; d.Memories.RemoveAt(f[0]); d.Dirty = true; return new Reply(Lang.T("Esqueci: ") + Talk.Lower(gone) + "."); }
            if (Regex.IsMatch(all, "^ (?:o que voce (?:sabe|lembra)(?: sobre mim| de mim)?|minhas memorias|suas memorias) $")) return new Reply(d.Memories.Count == 0 ? Lang.T("Você ainda não me pediu para guardar nada. Diga, por exemplo: lembra que minha placa tem 6 GB.") : Lang.T("Eu sei que:") + Bullets(d.Memories, 8));
            s = After(text, "(?:o que voce (?:sabe|lembra) (?:sobre|do|da|de)|voce lembra (?:do|da|de|que|qual|quando|onde))"); if (!string.IsNullOrEmpty(s)) return Search(s, d);
            s = After(text, "(?:procura|procure|busca|busque|acha) (?:nas|em) (?:minhas )?(?:notas|anotacoes)(?: por| sobre)?"); if (!string.IsNullOrEmpty(s)) return Search(s, d);
            if (Regex.IsMatch(all, "^ (?:(?:le|leia|mostra|quais (?:sao )?|ver )?(?:as )?minhas (?:notas|anotacoes)|o que eu anotei) $")) return new Reply(d.Notes.Count == 0 ? Lang.T("Você ainda não anotou nada.") : Lang.T("Suas notas:") + Bullets(d.Notes, 6));
            s = After(text, "(?:pode |por favor )?(?:anota|anote|anotar)(?: ai| aqui| isso| pra mim| para mim)?(?: que)?"); if (s == null) return null; if (s == "") return new Reply(Lang.T("Anotar o quê? Escreva tudo junto: anota trocar a pasta térmica.")); d.Notes.Add(Make(s, a.Now)); d.Dirty = true; return new Reply(Lang.T("Anotado: ") + Talk.Lower(s) + ".");
        }
        /// Keeps something for good, in place of what it already knew about the same thing.
        public static string Learn(Diary d, string s, DateTime now)
        {
            s = s.Trim(' ', '.'); Jot old = d.Memories.Find(delegate(Jot x) { return Recall.Alike(x.Text, s) >= .6; }); if (old != null) { old.Text = Talk.Upper(s); old.Time = Store.Stamp(now); } else d.Memories.Add(Make(s, now)); if (d.Memories.Count > 300) d.Memories.RemoveAt(0); d.Dirty = true; return old != null ? Lang.T("Atualizei o que eu sabia: ") + Talk.Lower(s) + "." : Lang.T("Guardei: ") + Talk.Lower(s) + ".";
        }
        static Jot Make(string text, DateTime now) { Jot j = new Jot(); j.Text = Talk.Upper(text); j.Time = Store.Stamp(now); return j; }
        static string Bullets(List<Jot> l, int most) { string s = ""; for (int i = l.Count - 1; i >= Math.Max(0, l.Count - most); i--) s += "\n• " + l[i].Text; return l.Count > most ? s + Lang.T("\nE mais ") + (l.Count - most) + "." : s; }
        static Reply Search(string s, Diary d) { List<Jot> l = new List<Jot>(d.Memories); l.AddRange(d.Notes); List<int> f = Recall.Find(s, l.ConvertAll(delegate(Jot x) { return x.Text; })); if (f.Count == 0) return new Reply(Lang.T("Não achei nada sobre isso no que você guardou.")); string o = ""; for (int i = 0; i < f.Count && i < 4; i++) o += (f.Count > 1 ? "\n• " : "") + l[f[i]].Text; return new Reply(f.Count > 1 ? Lang.T("Achei:") + o : o + "."); }

        static Reply Promises(string text, string all, Diary d, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:(?:quais (?:sao )?)?(?:os )?meus combinados|combinados|o que (?:eu )?(?:prometi|fiquei de fazer|combinei)|o que (?:me )?prometeram) $")) { List<Pact> o = d.Open; if (o.Count == 0) return new Reply(Lang.T("Nenhum combinado em aberto.")); string s = Lang.T("Em aberto:"); foreach (Pact p in o) s += "\n• " + Say(p, a.Now); return new Reply(s); }
            string done = After(text, "(?:ja )?(?:cumpri|conclui|resolvi|terminei|entreguei)(?: o combinado(?: de)?)?"); if (!string.IsNullOrEmpty(done) && d.Open.Count > 0) { List<Pact> o = d.Open; List<int> f = Recall.Find(done, o.ConvertAll(delegate(Pact p) { return p.What; })); if (f.Count > 0) { o[f[0]].Done = true; d.Dirty = true; return new Reply(Lang.T("Marquei como feito: ") + Talk.Lower(o[f[0]].What) + "."); } }
            string mine = After(text, "(?:eu )?(?:fiquei de|prometi|combinei de|me comprometi a)"), theirs = null; if (mine == null && Regex.IsMatch(all, "^ (?:o |a )?[a-z]+ (?:ficou|ficaram) de (?:me )?")) theirs = text; if (string.IsNullOrEmpty(mine) && theirs == null) return null;
            List<Word> t = Talk.Read(mine ?? theirs); bool timed; DateTime? due = Clock.Take(t, a.Now, out timed); Pact n = new Pact(); n.What = Talk.Upper(Talk.Join(t, 0, t.Count).Trim(' ', ',')); if (n.What.Length < 3) return null; n.Mine = mine != null; n.Time = Store.Stamp(a.Now); if (due != null) n.Due = Store.Stamp(due.Value); n.Timed = timed; return new Reply(Promise(d, n, a.Now));
        }
        /// Keeps a promise and marks the reminder for it.
        public static string Promise(Diary d, Pact n, DateTime now)
        {
            DateTime due = Store.Time(n.Due); d.Pacts.Add(n); if (d.Pacts.Count > 200) d.Pacts.RemoveAt(0); DateTime ring = Reminder(due == DateTime.MinValue ? (DateTime?)null : due, n.Timed, now); d.Ring("reminder", n.Unsure ? Lang.T("Combinado: ") + Talk.Lower(n.What) : n.Mine ? Lang.T("Você ficou de ") + Talk.Lower(n.What) : n.What, ring); return Lang.T("Combinado guardado. Lembro você ") + Clock.When(ring, now) + ".";
        }
        static string Say(Pact p, DateTime now) { DateTime t = Store.Time(p.Due); return (p.Unsure ? p.What : p.Mine ? Lang.T("Você ficou de ") + Talk.Lower(p.What) : p.What) + (t == DateTime.MinValue ? "" : t < now ? Lang.T(", venceu ") + Clock.When(t, now) : Lang.T(", até ") + Clock.When(t, now)); }
        /// With an hour, one hour before, or fifteen minutes when it is close. Only a day: nine in the morning. Nothing: tomorrow at nine.
        public static DateTime Reminder(DateTime? due, bool timed, DateTime now)
        {
            DateTime floor = now.AddMinutes(15), t = due == null ? now.Date.AddDays(1).AddHours(9) : !timed ? due.Value.Date.AddHours(9) : due.Value.AddHours(-1); if (due != null && timed && t < floor) t = due.Value.AddMinutes(-15); return t < floor ? floor : t;
        }

        // ---- time
        static Reply Timers(string text, string all, Diary d, Around a)
        {
            string s = After(text, "(?:adia|adie|adiar|soneca)(?: isso| mais| por| em| pra daqui a)*"); if (s != null) { if (string.IsNullOrEmpty(d.Last)) return new Reply(Lang.T("Não há nada que tenha tocado para adiar.")); int x, y, sec = Clock.Span(Talk.Read(s), out x, out y); if (sec <= 0) sec = 600; d.Ring("reminder", d.Last, a.Now.AddSeconds(sec)); return new Reply(Lang.T("Adiei para daqui a ") + Clock.Say(sec) + "."); }
            s = After(text, "(?:pode )?(?:me )?(?:lembra|lembre|lembrar|avisa|avise)(?: me)?(?: de| pra| para| sobre| do| da)"); if (string.IsNullOrEmpty(s)) { string at = After(text, "(?:me )(?:lembra|lembre|avisa|avise)"); if (!string.IsNullOrEmpty(at) && Clock.Parse(text) == null) s = at; }
            if (!string.IsNullOrEmpty(s))
            {
                List<Word> t = Talk.Read(s); bool timed; DateTime? due = Clock.Take(t, a.Now, out timed); while (t.Count > 0 && Talk.In(t[0].N, "de pra para que")) t.RemoveAt(0); string what = Talk.Upper(Talk.Join(t, 0, t.Count).Trim(' ', ',')); if (what == "") return new Reply(Lang.T("Lembrar de quê? Escreva tudo junto: me lembra de pausar em 40 minutos.")); bool none = due == null; DateTime when = none ? a.Now.Date.AddDays(1).AddHours(9) : timed ? due.Value : due.Value.Date == a.Now.Date ? a.Now.AddHours(1) : due.Value.AddHours(9);
                if (when <= a.Now) return new Reply(Lang.T("Esse horário já passou. Diga outro.")); d.Ring("reminder", what, when).Made = Store.Stamp(a.Now); return new Reply(Lang.T("Lembro você ") + Clock.When(when, a.Now) + ": " + Talk.Lower(what) + "." + (none ? Lang.T(" Você não disse quando, então escolhi amanhã cedo.") : ""));
            }
            if (Regex.IsMatch(all, "^ (?:(?:quais (?:sao )?)?(?:os )?meus (?:lembretes|alarmes|timers)|lembretes|alarmes) $")) return Pending(d, a.Now); Clock.Order o = Clock.Parse(text); if (o == null) return null;
            if (o.Kind == "status") return Pending(d, a.Now);
            if (o.Kind.StartsWith("cancel")) { string kind = o.Kind.Substring(7); int n = d.Alarms.RemoveAll(delegate(Alarm x) { return x.Kind == kind; }); if (n > 0) d.Dirty = true; return new Reply(n == 0 ? kind == "timer" ? Lang.T("Não há timer correndo.") : Lang.T("Não há alarme marcado.") : kind == "timer" ? n == 1 ? Lang.T("Timer cancelado.") : n + Lang.T(" timers cancelados.") : n == 1 ? Lang.T("Alarme cancelado.") : n + Lang.T(" alarmes cancelados.")); }
            if (o.Kind == "timer") { d.Ring("timer", o.Label, a.Now.AddSeconds(o.Seconds)).Made = Store.Stamp(a.Now); return new Reply(Lang.T("Timer de ") + Clock.Say(o.Seconds) + (o.Label == null ? "" : " (" + Talk.Lower(o.Label) + ")") + Lang.T(". Toca às ") + Clock.Hour(a.Now.AddSeconds(o.Seconds)) + "."); }
            DateTime next = Clock.Next(o.Hour, o.Minute, o.Tomorrow, a.Now); d.Ring("alarm", o.Label, next).Made = Store.Stamp(a.Now); return new Reply(Lang.T("Alarme ") + Clock.When(next, a.Now) + (o.Label == null ? "" : ", " + Talk.Lower(o.Label)) + Lang.T(". Toca se o computador estiver ligado."));
        }
        static Reply Pending(Diary d, DateTime now) { if (d.Marks.Count == 0) return new Reply(Lang.T("Nada marcado.")); string s = Lang.T("Marcado:"); foreach (Alarm x in d.Marks) { DateTime t = Store.Time(x.At); s += "\n• " + (x.Kind == "timer" ? "Timer" + (x.Text == "" ? "" : " (" + Talk.Lower(x.Text) + ")") + Lang.T(": faltam ") + Clock.Say(Math.Max(1, (int)(t - now).TotalSeconds)) : (x.Text == "" ? Lang.T("Alarme") : x.Text) + ", " + Clock.When(t, now)); } return new Reply(s); }
        static Reply Calendar(string all, DateTime now)
        {
            if (Has(all, "que horas sao", "que hora e", "me diz as horas")) return new Reply(Lang.T("São ") + Clock.Hour(now) + "."); if (Has(all, "que dia e hoje", "qual a data", "data de hoje", "que dia da semana e hoje")) return new Reply(Lang.T("Hoje é ") + now.ToString(Lang.F("dddd, d 'de' MMMM 'de' yyyy"), Lang.Culture) + ".");
            Match m = Regex.Match(all, @"^ (?:que dia (?:e|vai ser|sera)|qual (?:e )?a data) daqui a (\d+) dias "); int n; if (m.Success && int.TryParse(m.Groups[1].Value, out n) && n < 100000) return new Reply(Lang.T("Vai ser ") + now.AddDays(n).ToString(Lang.F("dddd, d 'de' MMMM 'de' yyyy"), Lang.Culture) + ".");
            m = Regex.Match(all, @"^ quantos dias (?:faltam|falta|tem|ate)(?: ate| para| pra| pro)?(?: o| a)? (.+) $"); if (!m.Success) return null; string to = m.Groups[1].Value.Trim(); DateTime d; int day, month;
            if (to == "natal") { day = 25; month = 12; } else if (to == "ano novo" || to == "reveillon") { day = 1; month = 1; } else { Match x = Regex.Match(to, @"^(\d{1,2}) (?:de )?(\d{1,2}|janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro)$"); if (!x.Success) return null; day = int.Parse(x.Groups[1].Value); if (!int.TryParse(x.Groups[2].Value, out month)) month = Array.IndexOf("janeiro fevereiro marco abril maio junho julho agosto setembro outubro novembro dezembro".Split(' '), x.Groups[2].Value) + 1; }
            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(2028, month)) return null; int year = now.Year; while (day > DateTime.DaysInMonth(year, month) || new DateTime(year, month, day) < now.Date) year++; d = new DateTime(year, month, day); int left = (d - now.Date).Days; return new Reply(left == 0 ? Lang.T("É hoje.") : (left == 1 ? Lang.T("Falta 1 dia") : Lang.T("Faltam ") + left + Lang.T(" dias")) + Lang.T(". Cai ") + (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday ? Lang.T("num ") : Lang.T("numa ")) + d.ToString(Lang.F("dddd"), Lang.Culture) + ".");
        }

        // ---- the computer
        static Reply Do(string text, Action<Config> change) { Reply r = new Reply(text); r.Change = change; r.Mood = Mood.Happy; return r; }
        static Reply Go(string text, string page) { Reply r = new Reply(text); r.Page = page; return r; }
        static Reply Commands(string all, Around a)
        {
            bool off = Regex.IsMatch(all, "^ (?:pode )?(?:desliga|desligue|desligar|apaga|apague|apagar|esconde|esconda|esconder|tira|tire|desativa|desative) "), on = Regex.IsMatch(all, "^ (?:pode )?(?:liga|ligue|ligar|acende|acenda|acender|mostra|mostre|mostrar|ativa|ative|ativar|coloca|poe|bota) "); Config c = a.Config;
            if (off || on)
            {
                if (Has(all, "overlay", "painel", "monitor", "monitores")) { if (off) return c.Overlay == 0 ? new Reply(Lang.T("O overlay já está desligado.")) : Do(Lang.T("Overlay desligado."), delegate(Config x) { x.Overlay = 0; }); return c.Overlay > 0 ? new Reply(Lang.T("O overlay já está ligado. Aparece quando um jogo abre.")) : Do(Lang.T("Overlay ligado. Aparece quando um jogo abre."), delegate(Config x) { x.Overlay = 2; }); }
                if (Has(all, "luz", "luzes", "teclado", "led", "leds", "rgb")) return c.On == on ? new Reply(on ? Lang.T("A luz do teclado já está ligada.") : Lang.T("A luz do teclado já está apagada.")) : Do(on ? Lang.T("Luz do teclado ligada.") : Lang.T("Luz do teclado apagada."), delegate(Config x) { x.On = on; });
                if (Has(all, "estabilidade")) return c.Steady == on ? new Reply(Lang.T("O modo estabilidade já está ") + (on ? Lang.T("ligado.") : Lang.T("desligado."))) : Do(on ? Lang.T("Modo estabilidade ligado: sem undervolt e com o clock da placa mais baixo, até você desligar.") : Lang.T("Modo estabilidade desligado."), delegate(Config x) { x.Steady = on; });
                if (Has(all, "barra de tarefas", "barra")) return Do(on ? Lang.T("Os números voltaram para a barra de tarefas.") : Lang.T("Tirei os números da barra de tarefas."), delegate(Config x) { x.Strip = on; });
            }
            if (Has(all, "ventoinha", "ventoinhas", "cooler", "coolers", "fan", "fans")) { if (a.Stats.Fans < 0 && Has(all, "maximo", "maxima", "automatico", "automatica", "normal")) return new Reply(Lang.T("Neste computador eu não consigo controlar as ventoinhas.")); if (a.Stats.Fans >= 0 && Has(all, "calor", "quente", "esquentar", "temperatura") && !Has(all, "qual", "quanto", "quantos", "como")) return Do(Lang.T("Ventoinhas pelo calor: vão ao máximo quando esquentar e voltam sozinhas."), delegate(Config x) { x.FanMode = 3; }); if (Has(all, "maximo", "maxima")) return Do(Lang.T("Ventoinhas no máximo. Vai fazer barulho. Para voltar, diga: ventoinha no automático."), delegate(Config x) { x.FanMode = 2; }); if (Has(all, "automatico", "automatica", "normal")) return Do(Lang.T("Ventoinhas no automático."), delegate(Config x) { x.FanMode = 0; }); }
            int clip = Clip.Asked(all); if (clip != 0) { if (a.Stats.Game == null) return new Reply(Lang.T("Abra um jogo primeiro. A gravação é do jogo que está rodando.")); if (!Clip.Here && (a.Config == null || !a.Config.Tape.Own)) return new Reply(Lang.T("O gravador de jogos do Windows não está neste computador. Ele vem com a Xbox Game Bar, na Microsoft Store.")); Reply v = new Reply(clip == Clip.Stop ? Lang.T("Vou parar a gravação.") : clip == Clip.Last ? Lang.T("Vou salvar os últimos segundos.") : Lang.T("Vou gravar assim que o jogo estiver na frente. Para parar, diga: para de gravar.")); v.Command = clip; return v; }
            if (Regex.IsMatch(all, "^ (?:pode )?(?:grava|grave|gravar|comeca|comece|inicia|inicie|faz|faca|roda|rode|para|pare) (?:um |o |uma )?(?:benchmark|teste|gravacao) ")) { if (a.Stats.Game == null) return new Reply(Lang.T("Abra um jogo primeiro. O benchmark grava o jogo que está rodando.")); Reply r = new Reply(a.Stats.Test > 0 && a.Stats.Test < 3 ? Lang.T("Parei a gravação.") : Lang.T("Gravando ") + c.TestSeconds + Lang.T(" segundos. O resultado fica em Benchmark.")); r.Command = 5; return r; }
            if (Regex.IsMatch(all, "^ (?:abre|abra|abrir|vai para|vai pra|mostra|mostre|ir para|ver) ")) foreach (string[] p in new string[][] { new string[] { "games", "jogos", "biblioteca" }, new string[] { "bench", "benchmark", "benchmarks", "testes" }, new string[] { "memory", "diagnostico", "falhas", "quedas" }, new string[] { "machine", "notebook", "computador", "bateria" }, new string[] { "keys", "teclado", "cores do teclado" }, new string[] { "assist", "ajustes do assistente", "ajustes da voz", "assistente" }, new string[] { "settings", "ajustes", "configuracoes" }, new string[] { "now", "agora", "inicio" } }) for (int i = 1; i < p.Length; i++) if (all.EndsWith(" " + p[i] + " ")) return Go(Lang.T("Abrindo."), p[0]);
            return null;
        }
        /// "Is it too hot?" wants a yes or a no. The measure is the ceiling the program itself uses for the processor, and the range where NVIDIA starts to slow the card down.
        static string Judge(Stats s, Config c, bool cpu, bool gpu)
        {
            string said = ""; if (cpu && s.CpuTemp > 0) { double top = c.Ceiling > 0 ? c.Ceiling : 95, left = top - s.CpuTemp; said = (left < 1 ? Lang.T("Está no teto") : left < 8 ? Lang.T("Está quente, perto do teto") : Lang.T("Não, está tranquilo")) + Lang.T(": processador a ") + N(s.CpuTemp, "0") + " °C, " + (left < 1 ? Lang.T("e o limite é ") + N(top, "0") + " °C." : N(left, "0") + Lang.T(" °C abaixo do teto de ") + N(top, "0") + " °C."); }
            if (gpu && s.GpuTemp > 0) said += (said == "" ? s.GpuTemp >= 82 ? Lang.T("Está quente: placa") : Lang.T("Não, está tranquilo: placa") : s.GpuTemp >= 82 ? Lang.T(" Já a placa está quente,") : Lang.T(" A placa está bem,")) + Lang.T(" a ") + N(s.GpuTemp, "0") + " °C" + (s.GpuTemp >= 82 ? "." : Lang.T(", longe dos 82 °C em que ela começa a se segurar.")); return said == "" ? null : said;
        }
        /// Two requests in one sentence, like "anota X e me fala Y": with an AI ready, it does both.
        internal static bool Double(string text) { return Regex.IsMatch(Talk.Plain(text), @"^(?:anota|anote|poe|coloca|marca|lembra|guarda|gastei|me lembra)\b.{4,}\be (?:me |depois |tambem |aproveita e |ja )?(?:fala|diz|conta|explica|responde|pesquisa|traduz|calcula|resume|sugere|recomenda)\b"); }
        static string Heat(string what, double t, string more) { return what + Lang.T(" a ") + N(t, "0") + " °C" + more; }
        static Reply Computer(string all, Around a)
        {
            Stats s = a.Stats; bool play = s.Game != null; string game = s.Name ?? Lang.T("o jogo");
            if (Regex.IsMatch(all, "^ (?:(?:mas|po|cara|mano|ah|eu) )*(?:ja|nunca|nao|tambem) (?:tinha )?(?:joguei|jogado) ") && !Has(all, "quanto", "quantas", "tempo", "horas")) return null; // "já joguei esse" answers a suggestion; it asks for nothing
            if (Regex.IsMatch(all, " (?:joguei|jogado|jogados|jogou|jogadas|tempo de jogo) ") || Regex.IsMatch(all, " quantas horas (?:tenho|eu tenho|de) ")) return Played(all, a);
            if (Has(all, "caiu", "crash", "crashou", "quedas", "queda", "tela azul", "tela preta", "travou o pc", "falhas")) { DateTime from = a.Now.AddDays(-30); List<Failure> f = a.Falls.FindAll(delegate(Failure x) { return x.When >= from && x.When <= a.Now; }); if (f.Count == 0) return new Reply(Lang.T("Nenhuma queda registrada pelo Windows nos últimos 30 dias.")); f.Sort(delegate(Failure x, Failure y) { return y.When.CompareTo(x.When); }); int g = f.FindAll(delegate(Failure x) { return x.Graphics; }).Count; Reply r = new Reply(Count(f.Count, "queda", "quedas") + Lang.T(" nos últimos 30 dias") + (g > 0 ? ", " + g + Lang.T(" da placa de vídeo") : "") + Lang.T(". A última foi ") + Clock.When(f[0].When, a.Now) + ": " + Talk.Lower(f[0].Title) + Lang.T(". Os detalhes estão em Diagnóstico.")); r.Mood = Mood.Hurt; return r; }
            if (Has(all, "fps", "quadros", "frame rate", "framerate")) { if (!play) return new Reply(Lang.T("Nenhum jogo aberto agora.")); if (s.Fps <= 0) return new Reply(s.NoFrames(Setup.Fresh)); return new Reply(game + Lang.T(" está a ") + N(s.Fps, "0") + " FPS" + (s.Low > 0 ? Lang.T(", com os momentos mais lentos em ") + N(s.Low, "0") : "") + "." + (string.IsNullOrEmpty(s.Say) ? "" : " " + s.Say + ".")); }
            if (Has(all, "limitando", "segurando", "gargalo", "travando", "engasgando", "lento", "lerdo", "lag", "lagado", "engasgos", "por que ta ruim") && !Deed.Itself(all)) { if (!play) return new Reply(Lang.T("Abra o jogo e pergunte de novo. Eu só respondo com o que estou medindo.")); return new Reply(string.IsNullOrEmpty(s.Say) ? s.Headline() + ". " + s.Detail() : s.Say + ". " + (s.SayMore ?? "")); }
            if (Has(all, "ram", "memoria ram") || Has(all, "memoria") && !Has(all, "memoria de video", "video") && Has(all, "quanto", "quanta", "livre", "sobrando", "usando")) { if (s.FreeGb < 0) return new Reply(Lang.T("Não estou conseguindo ler a memória.")); return new Reply(Lang.T("Livre: ") + N(s.FreeGb, "0.0") + Lang.T(" de ") + N(s.TotalGb, "0.0") + " GB." + (s.FreeGb < Stats.LowMemory ? Lang.T(" É pouco.") : "") + (s.Heavy != null && s.Heavy.Count > 0 ? Lang.T(" Quem mais ocupa: ") + string.Join(", ", s.Heavy.ToArray()) + "." : "")); }
            if (Has(all, "bateria", "carga", "tomada")) { System.Windows.Forms.PowerStatus p = System.Windows.Forms.SystemInformation.PowerStatus; if ((p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0) return new Reply(Lang.T("Este computador não tem bateria.")); return new Reply(Lang.T("Bateria em ") + N(p.BatteryLifePercent * 100, "0") + "%, " + (p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? Lang.T("na tomada") : Lang.T("fora da tomada")) + "." + (s.Charge > 0 ? Lang.T(" A carga para em ") + s.Charge + "%." : "")); }
            bool gpu = Has(all, "placa", "gpu", "placa de video", "vram", "memoria de video"), cpu = Has(all, "processador", "cpu", "clock"); string c = s.CpuTemp > 0 ? Heat(Lang.T("Processador"), s.CpuTemp, s.CpuMhz > 0 ? ", " + N(s.CpuMhz / 1000, "0.0") + " GHz" : "") : null, v = s.GpuTemp > 0 ? Heat(Lang.T("Placa"), s.GpuTemp, (s.GpuUse >= 0 ? ", " + N(s.GpuUse, "0") + Lang.T("% de uso") : "") + (s.VideoTotal > 0 ? ", " + N(s.VideoUsed, "0.0") + Lang.T(" de ") + N(s.VideoTotal, "0.0") + Lang.T(" GB de memória") : "")) : null;
            if (Has(all, "temperatura", "temperaturas", "temp", "quente", "esquentando", "calor", "graus", "fritando") || gpu || cpu) { string t = gpu && !cpu ? v : cpu && !gpu ? c : c == null ? v : v == null ? c : c + ". " + v; if (t == null) return new Reply(gpu ? Lang.T("A placa está dormindo ou não informa a temperatura agora.") : Lang.T("Não estou conseguindo ler essa temperatura.")); string judge = Regex.IsMatch(all, " (?:muito quente|quente demais|ta quente|esta quente|esquentando|fritando|normal|preocupante|perigoso|seguro|alta|alto) ") ? Judge(s, a.Config, cpu || !gpu, gpu || !cpu) : null; Reply r = new Reply(judge ?? t + "."); if (s.Near) { r.Text += Lang.T(" A placa está perto do limite em que desliga sozinha."); r.Mood = Mood.Hot; } return r; }
            if (Has(all, "ventoinha", "ventoinhas", "cooler", "coolers")) return new Reply(s.FanCpu < 0 && s.FanGpu < 0 ? Lang.T("Este computador não informa a rotação das ventoinhas.") : Lang.T("Ventoinhas: ") + (s.FanCpu >= 0 ? s.FanCpu + Lang.T(" rpm no processador") : "") + (s.FanCpu >= 0 && s.FanGpu >= 0 ? Lang.T(" e ") : "") + (s.FanGpu >= 0 ? s.FanGpu + Lang.T(" rpm na placa") : "") + ".");
            if (Regex.IsMatch(all, "^ (?:como (?:ta|esta) (?:o )?(?:pc|computador|notebook|jogo)|status|que jogo (?:ta|esta) (?:aberto|rodando)) $")) return new Reply((play ? game + Lang.T(" aberto há ") + Clock.Say(Math.Max(60, s.Played / 60 * 60)) + (s.Fps > 0 ? Lang.T(", a ") + N(s.Fps, "0") + " FPS" : "") + ". " : Lang.T("Nenhum jogo aberto. ")) + (c == null ? "" : c + ". ") + (v == null ? "" : v + ".") + Blame.Tell(s, a.Now)); return null;
        }
        static Reply Played(string all, Around a)
        {
            GameInfo best = null; int most = 0; foreach (GameInfo g in a.Games.Values) { if (g == null) continue; int hit = 0; List<string> name = Talk.Words(g.Name); foreach (string w in name) if (all.Contains(" " + w + " ") && !Talk.In(w, "de o a the of do da")) hit += w.Length; if (hit == 0) { string brief = ""; foreach (string w in name) brief += w[0]; if (brief.Length > 1 && all.Contains(" " + brief + " ")) hit = 3; } if (hit > most) { most = hit; best = g; } }
            GameInfo now; if (best == null && a.Stats.Key != null && !Has(all, "total", "todos", "mais", Lang.T("ao todo")) && a.Games.TryGetValue(a.Stats.Key, out now)) best = now; if (best != null) return new Reply(best.Minutes < 1 ? Lang.T("Ainda não tenho tempo de jogo de ") + best.Name + "." : best.Name + ": " + Hours(best.Minutes) + (best.BeforeFrom == "Você" ? Lang.T(", contando o que você corrigiu.") : best.BeforeFrom == "Steam" ? Lang.T(", segundo a Steam.") : "."));
            List<GameInfo> l = new List<GameInfo>(); foreach (GameInfo g in a.Games.Values) if (g != null && g.Minutes > 0) l.Add(g); if (l.Count == 0) return new Reply(Lang.T("Ainda não contei nenhuma partida.")); l.Sort(delegate(GameInfo x, GameInfo y) { return y.Minutes.CompareTo(x.Minutes); }); string s = Lang.T("Os que você mais jogou:"); for (int i = 0; i < l.Count && i < 4; i++) s += "\n• " + l[i].Name + ", " + Hours(l[i].Minutes); return new Reply(s);
        }
        static string Hours(int minutes) { return minutes < 60 ? minutes + " min" : (minutes / 60).ToString("#,##0", Br) + " h" + (minutes < 6000 && minutes % 60 > 0 ? " " + minutes % 60 + " min" : ""); }

        static Reply Morning(string all, Diary d, Around a)
        {
            if (!Regex.IsMatch(all, "^ (?:bom dia|meu resumo|resumo|resumo do dia|o que tenho (?:pra )?hoje|me atualiza|briefing) $")) return null; if (a.Read != null && (!string.IsNullOrEmpty(d.Setup.Calendar) || Ai.Ready && d.Setup.Mode != "saver")) return Slow(Lang.T("Montando seu resumo…"), delegate { return Brief(a); }); return new Reply(Summary(d, a));
        }
        /// Each kind apart: a disk that went away is not a computer that fell.
        internal static string Fell(List<Failure> l)
        {
            List<string> s = new List<string>(); int blue = 0, driver = 0; Dictionary<string, int> games = new Dictionary<string, int>(), disks = new Dictionary<string, int>(); foreach (Failure f in l) { if (f.Kind == "disk") { string k = f.Code ?? ""; int n; disks.TryGetValue(k, out n); disks[k] = n + 1; } else if (f.Kind == "game") { string k = f.Name ?? f.Game ?? f.Title; int n; games.TryGetValue(k, out n); games[k] = n + 1; } else if (f.Kind == "driver") driver++; else blue++; }
            if (blue > 0) s.Add(blue == 1 ? Lang.T("o computador caiu 1 vez") : Lang.T("o computador caiu ") + blue + Lang.T(" vezes")); if (driver > 0) s.Add(driver == 1 ? Lang.T("o driver de vídeo reiniciou 1 vez") : Lang.T("o driver de vídeo reiniciou ") + driver + Lang.T(" vezes")); foreach (KeyValuePair<string, int> g in games) s.Add(g.Key.EndsWith(Lang.T(" fechou sozinho")) ? g.Key : g.Key + Lang.T(" fechou sozinho") + (g.Value > 1 ? " " + g.Value + Lang.T(" vezes") : "")); foreach (KeyValuePair<string, int> d in disks) s.Add((d.Key == "" ? Lang.T("um disco") : Lang.T("o disco ") + d.Key) + Lang.T(" se desconectou ") + (d.Value == 1 ? Lang.T("1 vez") : d.Value + Lang.T(" vezes"))); return s.Count == 0 ? null : Talk.List(s);
        }
        /// The summary of the day: what is due, what is open, how the money goes and what happened to the computer.
        public static string Summary(Diary d, Around a)
        {
            StringBuilder s = new StringBuilder((a.Now.Hour < 5 ? Lang.T("Boa madrugada") : a.Now.Hour < 12 ? Lang.T("Bom dia") : a.Now.Hour < 18 ? Lang.T("Boa tarde") : Lang.T("Boa noite")) + Lang.T(". Hoje é ") + a.Now.ToString(Lang.F("dddd, d 'de' MMMM"), Lang.Culture) + "."); int items = 0; Action<string> add = delegate(string t) { s.Append("\n• " + t); items++; };
            foreach (Event e in Agenda.Between(d, a.Now, a.Now.Date.AddDays(1))) add(Agenda.Line(e, a.Now)); foreach (Alarm x in d.Marks) if (Store.Time(x.At).Date == a.Now.Date) add(Clock.Hour(Store.Time(x.At)) + ", " + (x.Text == "" ? x.Kind == "timer" ? "timer" : Lang.T("alarme") : Talk.Lower(x.Text))); foreach (Pact p in d.Open) { DateTime t = Store.Time(p.Due); if (t == DateTime.MinValue || t.Date <= a.Now.Date) add(Say(p, a.Now)); } int left = d.Missing.Count; if (left > 0) add(Lang.T("Lista de compras: ") + Count(left, "item", "itens"));
            decimal spent = d.Spent("month", null, a.Now); if (spent > 0) add(Lang.T("Gastos do mês: ") + Talk.Money(spent) + (d.Budget > 0 ? Lang.T(" de ") + Talk.Money(d.Budget) : "")); string fell = Fell(a.Falls.FindAll(delegate(Failure f) { return f.When >= a.Now.AddDays(-1) && f.When <= a.Now; })); if (fell != null) add(Lang.T("Nas últimas 24 horas: ") + fell); string post = a.Mail == null ? null : a.Mail(); if (post != null) add(post); if (items == 0) s.Append(Lang.T(" Nada marcado.")); return s.ToString();
        }
        public static Reply Counting(string text)
        {
            string u = Sums.Convert(text); if (u != null) return new Reply(u); Sums.Result r = Sums.Solve(text); return r == null ? null : new Reply(r.Right ? Lang.T("Isso mesmo: ") + r.Line : r.Wrong ? Lang.T("Na verdade, ") + r.Line : r.Line);
        }
        static Reply Manners(string all)
        {
            if (Regex.IsMatch(all, "^ (?:valeu|obrigado|obrigada|brigado|vlw|show|perfeito|boa) $")) { Reply r = new Reply(Lang.T("Por nada.")); r.Mood = Mood.Happy; return r; }
            if (!Regex.IsMatch(all, "^ (?:ajuda|socorro|comandos|o que voce (?:faz|sabe fazer|entende|consegue fazer)|help) $")) return null;
            return new Reply(Lang.T("Alguns exemplos do que eu entendo:\n• Jogo: quantos FPS, o que está segurando, quanto joguei GTA\n• Computador: temperatura, quem usa a RAM, liga o overlay, apaga o teclado, grava um benchmark\n• Tempo: timer de 10 minutos, me acorda às 7, me lembra de pausar em 40 minutos\n• Anotar: anota X, lembra que X, põe café na lista, fiquei de mandar X sexta\n• Dinheiro: gastei 40 no iFood, quanto gastei este mês, 15% de 340\n• Agenda: marca dentista terça às 15h, minha agenda de amanhã\n• Mercado: to no mercado, arroz 5 quilos 25 reais, fecha o mercado\n• Cozinha: minhas receitas, cozinhar bolo, próximo, começa o timer\n• Sozinho: todo dia às 8h me diz o tempo, me avisa quando o dólar passar de 6, minhas tarefas\n• Arquivos: organiza os downloads, acha o arquivo contrato, o que ocupa os vídeos\n• Lembrar: o que a gente falou sobre X\n• Internet, só quando você pede: clima em Campinas, quanto está o dólar\n• Com uma inteligência artificial: perguntas livres, traduz X para inglês, é verdade que X, legenda em inglês"));
        }

        // ---- the internet, only when asked
        static readonly Dictionary<string, string> Coins = new Dictionary<string, string> { { "dolar", "USD" }, { "dolares", "USD" }, { "usd", "USD" }, { "euro", "EUR" }, { "euros", "EUR" }, { "libra esterlina", "GBP" }, { "iene", "JPY" }, { "ienes", "JPY" }, { "bitcoin", "BTC" }, { "bitcoins", "BTC" }, { "btc", "BTC" }, { "peso argentino", "ARS" }, { "pesos argentinos", "ARS" }, { "dolar canadense", "CAD" }, { "franco suico", "CHF" } };
        static Reply Outside(string text, string all, Diary d)
        {
            if (Regex.IsMatch(all, " (?:jogo|jogos|game|games) (?:\\w+ ){0,3}(?:gratis|gratuito|gratuitos|de graca) ") && !Regex.IsMatch(all, " (?:nao|sem|anota|lembra|lembre|lembrete) ")) { Reply f = new Reply(Lang.T("Perguntando às lojas…")); f.Mood = Mood.Thinking; f.Later = delegate { return Gifts.Answer(DateTime.Now); }; return f; }
            string coin = null; int size = 0; foreach (KeyValuePair<string, string> c in Coins) if (Has(all, c.Key) && c.Key.Length > size) { coin = c.Value; size = c.Key.Length; }
            if (coin != null && Regex.IsMatch(all, " (?:quanto|cotacao|valor|preco|converte|converter|em|vale) ")) { decimal v; List<Word> t = Talk.Read(text); int n; decimal amount = 1; for (int i = 0; i < t.Count; i++) if (!Talk.In(t[i].N, "um uma") && Talk.Number(t, i, out v, out n)) { amount = v; break; } bool back = Regex.IsMatch(all, " reais em ") || Regex.IsMatch(all, " reais (?:da|dao|sao|valem) "); Reply r = new Reply(Lang.T("Vendo a cotação…")); r.Mood = Mood.Thinking; r.Later = delegate { return Web.Rate(coin, amount, back); }; return r; }
            if (!Regex.IsMatch(all, " (?:clima|previsao|chover|chove|chuva|tempo (?:hoje|amanha|em|la fora)|(?:diz|diga|fala|fale|mostra|mostre|ve|veja|como (?:ta|esta|vai estar)) o tempo|temperatura (?:em|la fora|na rua)|vai fazer (?:sol|frio|calor)) ") || Has(all, "previsao de calor", "tempo de jogo")) return null; List<Word> w = Talk.Read(text); string city = d.City; for (int i = 0; i + 1 < w.Count; i++) if (w[i].N == "em") { int to = i + 1; while (to < w.Count && !Talk.In(w[to].N, "hoje amanha agora essa nessa esta nesta ?") && w[to].Raw != ",") to++; if (to > i + 1) city = Talk.Join(w, i + 1, to); }
            if (string.IsNullOrEmpty(city)) return new Reply(Lang.T("De qual cidade? Diga \"clima em Campinas\" ou \"moro em Campinas\" para eu não perguntar mais.")); bool next = Has(all, "amanha"); Reply o = new Reply(Lang.T("Olhando o tempo…")); o.Mood = Mood.Thinking; o.Later = delegate { return Web.Weather(city, next); }; return o;
        }
    }

    /// The two services the assistant can ask, neither needing an account. Nothing about the user or the computer goes along, only the city or the currency.
    public static class Web
    {
        static string Get(string url) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 9000; q.UserAgent = "Mozilla/5.0"; using (WebResponse r = q.GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return t.ReadToEnd(); }
        /// An address on the internet, never one of this computer or of the home network.
        internal static bool Outside(Uri u) { if (u.Scheme != "http" && u.Scheme != "https" || !u.IsDefaultPort) return false; try { IPAddress[] l = Dns.GetHostAddresses(u.DnsSafeHost); foreach (IPAddress i in l) if (!Public(i)) return false; return l.Length > 0; } catch (System.Net.Sockets.SocketException) { return false; } catch (ArgumentException) { return false; } }
        internal static bool Public(IPAddress i)
        {
            if (i.IsIPv4MappedToIPv6) i = i.MapToIPv4(); byte[] b = i.GetAddressBytes(); if (b.Length == 4) return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 || b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 192 && b[1] == 168 || b[0] == 100 && b[1] >= 64 && b[1] < 128); return !(IPAddress.IsLoopback(i) || i.IsIPv6LinkLocal || i.IsIPv6SiteLocal || i.IsIPv6Multicast || i.Equals(IPAddress.IPv6Any) || (b[0] & 254) == 252);
        }
        /// The text at an address the user or the AI gave. null, and why, when it could not be read.
        public static string Page(string url, out string why) { return Fetch(url, 2 << 20, out why); }
        public static string Get(string url, out string why) { return Fetch(url, 8 << 20, out why); }
        static string Fetch(string url, int most, out string why)
        {
            why = null; url = (url ?? "").Trim(); if (!Regex.IsMatch(url, "^https?://", RegexOptions.IgnoreCase)) url = "https://" + url; Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u)) { why = Lang.T("Esse endereço não está certo."); return null; } ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; try
            {
                for (int hop = 0; hop < 6; hop++)
                {
                    if (!Outside(u)) { why = Lang.T("Não consegui abrir esse endereço."); return null; } HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u); q.Timeout = q.ReadWriteTimeout = 12000; q.UserAgent = "Mozilla/5.0"; q.AllowAutoRedirect = false; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; using (HttpWebResponse r = (HttpWebResponse)q.GetResponse())
                    {
                        int code = (int)r.StatusCode; if (code >= 300 && code < 400) { Uri next; if (!Uri.TryCreate(u, r.Headers["Location"] ?? "", out next) || u.Scheme == "https" && next.Scheme != "https") { why = Lang.T("Esse endereço leva a outro que eu não abro."); return null; } u = next; continue; }
                        string kind = (r.ContentType ?? "").ToLowerInvariant(); if (kind != "" && !kind.StartsWith("text/") && !kind.Contains("html") && !kind.Contains("json") && !kind.Contains("xml") && !kind.Contains("calendar")) { why = Lang.T("Esse endereço não é uma página de texto."); return null; } MemoryStream m = new MemoryStream(); byte[] b = new byte[16384]; using (Stream s = r.GetResponseStream()) { int n; while ((n = s.Read(b, 0, b.Length)) > 0 && m.Length < most) m.Write(b, 0, n); } byte[] all = m.ToArray();
                        Match set = Regex.Match(kind, @"charset=""?([\w-]+)"); if (!set.Success) set = Regex.Match(Encoding.ASCII.GetString(all, 0, Math.Min(all.Length, 4096)), @"charset=[""']?([\w-]+)", RegexOptions.IgnoreCase); Encoding e = Encoding.UTF8; if (set.Success) try { e = Encoding.GetEncoding(set.Groups[1].Value); } catch (ArgumentException) { } return e.GetString(all);
                    }
                }
                why = Lang.T("Esse endereço dá voltas demais."); return null;
            }
            catch (WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; why = r != null ? Lang.T("A página respondeu com erro ") + (int)r.StatusCode + "." : Lang.T("Não consegui acessar a internet agora."); return null; } catch (IOException) { why = Lang.T("A conexão caiu no meio. Tente de novo."); return null; } catch (NotSupportedException) { why = Lang.T("Esse endereço não está certo."); return null; }
        }
        static Dictionary<string, object> Read(string json) { return new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        static double D(object o) { return o == null ? double.NaN : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static string R(object o) { double v = D(o); return double.IsNaN(v) ? "?" : v.ToString("0", Talk.Br); }
        static string Safe(Func<string> ask, string fail) { try { return ask() ?? fail; } catch (WebException) { return Lang.T("Não consegui acessar a internet agora."); } catch (IOException) { return fail; } catch (KeyNotFoundException) { return fail; } catch (InvalidCastException) { return fail; } catch (FormatException) { return fail; } catch (ArgumentException) { return fail; } catch (NullReferenceException) { return fail; } catch (InvalidOperationException) { return fail; } }

        /// What one unit is worth now, in reais.
        public static decimal Bid(string coin) { try { return decimal.Parse((string)((Dictionary<string, object>)Read(Get("https://economia.awesomeapi.com.br/json/last/" + coin + "-BRL"))[coin + "BRL"])["bid"], NumberStyles.Float, CultureInfo.InvariantCulture); } catch (KeyNotFoundException) { throw new InvalidOperationException(Lang.T("O serviço de cotação não respondeu direito.")); } catch (InvalidCastException) { throw new InvalidOperationException(Lang.T("O serviço de cotação não respondeu direito.")); } catch (FormatException) { throw new InvalidOperationException(Lang.T("O serviço de cotação não respondeu direito.")); } }
        public static string Rate(string coin, decimal amount, bool fromReais) { return Safe(delegate { return Rate(Get("https://economia.awesomeapi.com.br/json/last/" + coin + "-BRL"), coin, amount, fromReais); }, Lang.T("O serviço de cotação não respondeu direito. Tente daqui a pouco.")); }
        internal static string Rate(string json, string coin, decimal amount, bool fromReais)
        {
            Dictionary<string, object> o = (Dictionary<string, object>)Read(json)[coin + "BRL"]; decimal bid = decimal.Parse((string)o["bid"], NumberStyles.Float, CultureInfo.InvariantCulture), move; if (bid <= 0) return null; string change = decimal.TryParse(o.ContainsKey("pctChange") ? o["pctChange"] as string : null, NumberStyles.Float, CultureInfo.InvariantCulture, out move) ? Lang.T(" Hoje: ") + (move > 0 ? "+" : "") + Talk.Say(move) + "%." : ""; string one = "1 " + coin + " = " + (bid < .1m ? "R$ " + bid.ToString("0.0000", Talk.Br) : Talk.Money(bid)) + ".";
            if (fromReais) { decimal r = amount / bid; return Talk.Money(amount) + " = " + (r < .01m ? r.ToString("0.########", Talk.Br) : Talk.Say(r)) + " " + coin + ". " + one; } return amount == 1 ? one + change : Talk.Say(amount) + " " + coin + " = " + Talk.Money(amount * bid) + ". " + one;
        }
        public static string Weather(string city, bool tomorrow)
        {
            return Safe(delegate { object[] found = Place(city); if (found == null) return Lang.T("Não achei a cidade ") + city + "."; return Weather(Get("https://api.open-meteo.com/v1/forecast?latitude=" + found[1] + "&longitude=" + found[2] + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=3"), (string)found[0], tomorrow); }, Lang.T("O serviço do tempo não respondeu direito. Tente daqui a pouco."));
        }
        /// The weather day by day, for the AI to talk about.
        public static string Days(string city, int days)
        {
            return Safe(delegate { object[] f = Place(city); if (f == null) return Lang.T("Não achei a cidade ") + city + "."; Dictionary<string, object> o = Read(Get("https://api.open-meteo.com/v1/forecast?latitude=" + f[1] + "&longitude=" + f[2] + "&current=temperature_2m,apparent_temperature,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=" + days)), now = (Dictionary<string, object>)o["current"], d = (Dictionary<string, object>)o["daily"]; object[] t = (object[])d["time"], hi = (object[])d["temperature_2m_max"], lo = (object[])d["temperature_2m_min"], rain = (object[])d["precipitation_probability_max"], sky = (object[])d["weather_code"]; string s = f[0] + Lang.T(" agora: ") + R(now["temperature_2m"]) + " °C, " + Sky((int)D(now["weather_code"])) + "."; for (int i = 0; i < t.Length; i++) s += "\n" + t[i] + ": " + Sky((int)D(sky[i])) + ", " + R(lo[i]) + Lang.To + R(hi[i]) + Lang.T(" °C, chuva ") + R(rain[i]) + "%"; return s; }, Lang.T("O serviço do tempo não respondeu direito."));
        }
        static object[] Place(string city) { Dictionary<string, object> all = Read(Get("https://geocoding-api.open-meteo.com/v1/search?count=1&language=pt&format=json&name=" + Uri.EscapeDataString(city.Split(',')[0].Trim()))); object[] l = all.ContainsKey("results") ? all["results"] as object[] : null; if (l == null || l.Length == 0) return null; Dictionary<string, object> p = (Dictionary<string, object>)l[0]; return new object[] { (string)p["name"], D(p["latitude"]).ToString("0.####", CultureInfo.InvariantCulture), D(p["longitude"]).ToString("0.####", CultureInfo.InvariantCulture) }; }
        internal static string Weather(string json, string place, bool tomorrow)
        {
            Dictionary<string, object> o = Read(json), now = (Dictionary<string, object>)o["current"], days = (Dictionary<string, object>)o["daily"]; object[] high = (object[])days["temperature_2m_max"], low = (object[])days["temperature_2m_min"], rain = (object[])days["precipitation_probability_max"], sky = (object[])days["weather_code"]; Func<int, string> day = delegate(int i) { return Sky((int)D(sky[i])) + Lang.T(", de ") + R(low[i]) + Lang.To + R(high[i]) + " °C" + (rain[i] == null ? "" : ", " + R(rain[i]) + Lang.T("% de chance de chuva")) + "."; };
            return tomorrow ? place + Lang.T(" amanhã: ") + day(1) : place + Lang.T(" agora: ") + R(now["temperature_2m"]) + Lang.T(" °C, sensação de ") + R(now["apparent_temperature"]) + " °C, " + Sky((int)D(now["weather_code"])) + Lang.T(". Hoje: ") + day(0) + Lang.T(" Amanhã: ") + day(1);
        }
        static string Sky(int c) { return c == 0 ? Lang.T("céu limpo") : c == 1 ? Lang.T("quase sem nuvens") : c == 2 ? Lang.T("parcialmente nublado") : c == 3 ? Lang.T("encoberto") : c == 45 || c == 48 ? Lang.T("neblina") : c >= 51 && c <= 57 ? Lang.T("garoa") : c == 61 ? Lang.T("chuva fraca") : c == 63 ? Lang.T("chuva") : c >= 65 && c <= 67 ? Lang.T("chuva forte") : c >= 71 && c <= 77 || c == 85 || c == 86 ? Lang.T("neve") : c >= 80 && c <= 82 ? Lang.T("pancadas de chuva") : c >= 95 ? Lang.T("tempestade") : Lang.T("tempo variável"); }
    }
}
