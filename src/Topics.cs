using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One conversation about one thing. Its lines are in the diary, and the older ones in the file of old conversations.
    public sealed class Topic
    {
        public string Id { get; set; } public string Name { get; set; } public string Time { get; set; } public int Count { get; set; } public bool Named { get; set; } public int Told { get; set; } /* how many lines it had when the AI named it; 0: the name is of the person and never changes */ public List<string> About { get; set; } public string Doubt { get; set; } public Deed Deed { get; set; } /* Doubt: the conversation it was split from by the words alone, until the AI reads both; Deed: the last thing done on the screen for it */ // Named: by the user or by the AI, and not only cut from the first sentence; About: what it talks of, to know when it comes back
        public Topic() { About = new List<string>(); }
        public const string Day = "dia", New = "nova", Home = "inicio"; const int Most = 200, Words = 60;
        public static string Title(Diary d, string id) { if (id == null || id == Day) return Lang.T("Perguntas rápidas"); Topic t = Get(d, id); return t == null ? Lang.T("Conversa") : t.Name; }
        public static Topic Get(Diary d, string id) { return d.Topics.Find(delegate(Topic t) { return t.Id == id; }); }
        /// The conversation a sentence is in now: it may have been taken to another one after it was said. null when there is no such sentence.
        internal static string Of(Diary d, Line asked)
        {
            if (asked == null) return null; Line l = d.Talk.FindLast(delegate(Line x) { return x.Mine && x.Time == asked.Time && x.Text == asked.Text; }); string id = (l ?? asked).Topic ?? Day; return id != Day && Get(d, id) == null ? Day : id;
        }
        /// A work never ends in a conversation it did not begin in: what is said of it while it goes on stays with it. null when the sentence is not about it, or nothing is being done.
        static string Working(Diary d, string text, DateTime now) { return d.Doing == null || Math.Abs((now - Store.Time(d.Doing.Time)).TotalHours) > 12 || !Amid.Holds(text, Amid.State()) ? null : Of(d, d.Doing); }
        /// The person accepted to go to another conversation: what they said, and the answer, go there too. It is worth for the next sentence only.
        [ThreadStatic] static Diary taker; [ThreadStatic] static string taken; internal static void Takes(Diary d, string id) { taker = d; taken = id; }
        /// Where the last thing the user said is.
        public static string Now(Diary d) { for (int i = d.Talk.Count - 1; i >= 0; i--) if (d.Talk[i].Mine) return d.Talk[i].Topic ?? Day; return Day; }

        const string Joins = @"^(?:e|mas|ai|entao|agora|tambem|tb|isso|esse|essa|este|esta|desse|dessa|nesse|nessa|ele|ela|eles|elas|dele|dela|sim|nao|ok|certo|beleza|entendi|legal|perfeito|otimo|obrigad[oa]|valeu|ah|hum|got it|thanks|pode|pode ser|faz|faca|continua|continue|segue|de novo|outra vez|outro|outra|mais|menos|melhor|troca|muda|tira|poe|coloca|and|but|so|then|also|it|that|this|he|she|they|yes|no|again)\b";
        const string Starts = @"^(?:(?:oi|ei|opa|por favor|box box|entao|agora)[, ]+)*(?:qual|quais|quem|quando|quanto|quantos|quantas|onde|como|por ?que|o que|oq|me (?:ajuda|explica|diz|fala|conta|mostra)|preciso|quero|queria|escreve|escreva|cria|crie|faz um|faz uma|faca um|faca uma|monta|pesquisa|pesquise|procura|resume|traduz|planeja|what|who|when|where|how|why|which|help me|i need|i want|write|make|create|search)\b";
        /// A question that stands by itself: it needs nothing of what was said before to be understood.
        internal static bool Alone(string p, int says)
        {
            return says >= 2 && Talk.Words(p).Count >= 5 && !Regex.IsMatch(p, @"\b(?:isso|isto|esse|essa|esses|essas|ele|ela|eles|elas|dele|dela|deles|delas|disso|desse|dessa|nisso|nesse|nessa|ali|la|assim|aquele|aquela|it|that|this|them|there)\b") && (p.EndsWith("?") || Regex.IsMatch(p, @"^(?:(?:oi|ei|opa|por favor|box box|cara|mano)[, ]+)*(?:tem|existe|existem|ha|sera que|qual|quais|quem|quando|quant[oa]s?|onde|por ?que|o que|oq|is there|are there|what|who|when|where|why|which|how)\b"));
        }
        /// What began in the talk of the day and goes on becomes a conversation of its own, with its beginning.
        static string Raise(Diary d, Line first, DateTime now)
        {
            Topic t = Make(d, first.Text, now); bool on = false; foreach (Line l in d.Talk) { on |= l == first; if (!on || (l.Topic ?? Day) != Day) continue; l.Topic = t.Id; Said(d, t.Id, l.Text, now, l.Mine); } return t.Id;
        }
        /// The conversation a new sentence belongs to. Joining by mistake bothers less than breaking one in two, so it only starts another when the sentence is clearly a fresh request about something else.
        /// quick: it was answered by a rule, like the time or a reminder, and does not deserve a conversation of its own.
        /// The clock does not decide: the same thing talked of a day later is still the same conversation, and another thing a minute later is another one.
        /// What the words alone do not settle stays marked, and the AI reads the conversations and decides before the answer.
        public static string Place(Diary d, string text, DateTime now, bool quick) { if (!quick && !(taker == d && taken != null) && d.Into != New && d.Into != Home && Working(d, text, now) == null) { string tied = Tied(d, text, now, d.Talk.Count - 1); if (tied != null && (d.Into == null || d.Into == tied || !d.Picked)) { d.Into = null; d.Picked = d.Aloud = false; d.Unsure = Leans(text) && d.Topics.Count > 1 && Fluent.Judges(); Chatted(d, tied, text); return tied; } } bool set = quick || d.Into == New; string at = Worded(d, text, now, quick); return set ? at : Apart(d, text, now, at); }
        const string Chat = @"^(?:(?:oi+|ola|opa|e+ ?a[ei]|eai|fala|salve|bom dia|boa tarde|boa noite|feliz ano novo|hi|hello|hey|tudo (?:bem|bom|certo|joia)|de boas?|beleza|blz|suave|como (?:vai|voce esta|vc esta|vc ta)|(?:o que|oq|que) (?:(?:e|eh) que )?(?:voce|vc|tu) (?:faz|sabe fazer|consegue fazer|pode fazer)|quem (?:e|eh) (?:voce|vc)|(?:o que|oq) (?:e|eh) (?:voce|vc)|what can you do|who are you|how are you|box box|mano|cara)[ ?!.,]*)+$";
        /// "Me leva até eles" means what was said a moment ago, wherever in the sentence the word is. The short pointers only: in a long request it usually points inside the request itself.
        internal static bool Leans(string text) { string p = Talk.Plain(text ?? "").Trim(); return Talk.Words(p).Count <= 8 && Regex.IsMatch(Settled(p), @"\b(?:isso|isto|esses|essas|ele|ela|eles|elas|dele|dela|deles|delas|nele|nela|neles|nelas|disso|nisso|aquilo|them|those)\b"); }
        static bool Chatting(string text) { string p = Talk.Plain(text ?? "").Trim(); return p.Length > 0 && p.Length <= 80 && Regex.IsMatch(p, Chat); }
        /// The conversation that a sentence goes on with: the last one that was said, when the sentence leans on it or when all there was in it is hello. What was said last decides, and never the clock: "eles" after two days is still them. An AI that can be trusted may find what it points at somewhere else, and has to show it (Judge). end: the last line before the sentence. null when nothing ties it.
        internal static string Tied(Diary d, string text, DateTime now, int end)
        {
            if (end < 0 || end >= d.Talk.Count) return null; string at = d.Talk[end].Topic ?? Day; if (at == Day || Get(d, at) == null || d.Setup.Mates.Exists(delegate(Mate m) { return m.Topic == at; })) return null;
            if (Leans(text)) { List<string> says = Recall.Stems(text ?? ""); int far; Topic other = Best(d, says, now, at, out far); return other != null && far > 1 && Strong(far, says) ? null : at; }
            int mine = 0; for (int i = 0; i <= end; i++) { Line l = d.Talk[i]; if (!l.Mine || (l.Topic ?? Day) != at) continue; if (++mine > 3 || !Chatting(l.Text)) return null; } return mine > 0 && Get(d, at).Count <= 8 ? at : null;
        }
        /// After the hello comes what the conversation is really about, and the name follows it. The one the person gave stays.
        static void Chatted(Diary d, string id, string text) { Topic t = Get(d, id); if (t == null || t.Named && t.Told == 0 || Chatting(text) || Leans(text) || d.Talk.Exists(delegate(Line l) { return l.Mine && l.Topic == id && !Chatting(l.Text); })) return; t.Name = Title(text); t.Named = false; t.Told = 0; }
        /// What clearly has nothing to do with the open conversation leaves it at once, before any answer; an AI that can be trusted may still take it back.
        /// With no AI that can be trusted to read the conversations, the doubt is settled here: by the words in common, by how long it has been quiet, and by whether the sentence stands by itself. What has nothing to do with the conversation of another day does not enter it.
        static string Apart(Diary d, string text, DateTime now, string at)
        {
            if (!d.Unsure || at == Day || !Ai.Ready) return at; bool sure = Fluent.Judges(); if (!sure) d.Unsure = false; Topic t = Get(d, at); if (t == null) return at; if (!sure) t.Doubt = null; if (t.Count == 0 || d.Setup.Mates.Exists(delegate(Mate m) { return m.Topic == at; })) return at;
            string p = Talk.Plain(text ?? "").Trim(); List<string> says = Recall.Stems(text ?? ""); if (says.Count < 2 || Regex.IsMatch(p, Joins)) return at; List<string> hers = Recall.Stems(t.Name ?? ""), all = new List<string>(t.About); int n = 0; for (int i = d.Talk.Count - 1; i >= 0 && n < 30; i--) { if (d.Talk[i].Topic != at) continue; n++; List<string> s = Recall.Stems(d.Talk[i].Text ?? ""); all.AddRange(s); if (d.Talk[i].Mine) hers.AddRange(s); } if (n == 0) hers.AddRange(t.About);
            if (Common(says, hers) > 0 || Common(says, all) > 1) return at; /* one word that only the answer had, as "water", ties nothing */ double quiet = (now - Store.Time(t.Time)).TotalHours; bool whole = Alone(Settled(p), says.Count), acts = Reflex.Acts(text ?? ""), old = quiet >= 12 || quiet >= 3 && Store.Time(t.Time).Date != now.Date;
            if (!whole && !acts && !(old && Settled(p) == p && !Regex.IsMatch(p, Points) && (Regex.IsMatch(p, Starts) || Talk.Words(p).Count >= 5))) return at; int top; Topic back = Best(d, says, now, at, out top); if (back != null && top > 1) return back.Id; Topic made = Make(d, text, now); if (sure) made.Doubt = at; return made.Id;
        }
        const string Points = @"\b(?:isso|isto|esse|essa|esses|essas|ele|ela|eles|elas|dele|dela|deles|delas|disso|desse|dessa|nisso|nesse|nessa|ali|la|assim|aquele|aquela|it|that|this|them|there)\b";
        /// "Qual é a capital da Austrália e quantas pessoas moram lá?": what "lá" points at is in the sentence itself, so it needs nothing from before.
        static string Settled(string p) { Match m = Regex.Match(p, @"^(.+) (?:e|and) (.+)$"); return m.Success && Recall.Stems(m.Groups[1].Value).Count > 1 && !Regex.IsMatch(m.Groups[1].Value, Points) ? m.Groups[1].Value + " e " + Regex.Replace(m.Groups[2].Value, Points, "").Trim() : p; }
        static string Worded(Diary d, string text, DateTime now, bool quick)
        {
            if (taker == d && taken != null) { string to = taken; taker = null; taken = null; if (Get(d, to) != null) { d.Into = null; d.Picked = d.Unsure = d.Aloud = false; return to; } }
            { string work = Working(d, text, now); if (work != null) { d.Into = null; d.Picked = d.Unsure = d.Aloud = false; return work; } } string into = d.Into, p = Talk.Plain(text ?? "").Trim(); bool picked = d.Picked; d.Into = null; d.Picked = d.Unsure = false; if (into != null || quick) d.Aloud = false; List<string> says = Recall.Stems(text ?? ""); bool goes = Regex.IsMatch(p, Joins) || says.Count == 0, own = !goes && Alone(p, says.Count), acts = Reflex.Acts(text ?? "");
            if (into != null && into != New && (into == Day || Get(d, into) != null))
            {
                { Line heard = d.Talk.Count == 0 ? null : d.Talk[d.Talk.Count - 1]; string there = heard == null || heard.Mine ? into : heard.Topic ?? Day; if (!picked && there != into && there != Day && Get(d, there) != null && !acts && !own && (goes || says.Count < 2) && (now - Store.Time(heard.Time)).TotalMinutes < 3) return there; } /* a short answer goes to who has just spoken, and not to the conversation that stayed on the screen; the one opened by hand after that is where the person is talking */ Topic open = Get(d, into); if (quick || goes || open == null || open.Count == 0 || d.Setup.Mates.Exists(delegate(Mate m) { return m.Topic == into; })) return into; int c = Common(says, open.About), over = 0; Topic back = c > 0 || !acts && !own ? null : Best(d, says, now, into, out over); if (back != null && over > 1) { d.Unsure = !Strong(over, says); return back.Id; } /* there is already a conversation about it: another one would be the same thing twice */ d.Unsure = !Strong(c, says); if (c > 0 || !acts && !(own && Ai.Ready)) return into; Topic apart = Make(d, text, now); apart.Doubt = into; d.Unsure = true; return apart.Id;
            }
            if (into == New) return Make(d, text, now).Id; bool home = into == Home, aloud = d.Aloud && into == null; d.Aloud = false; /* from the start screen nothing goes on by itself: only the subject brings an old conversation back */
            Line mine = d.Talk.FindLast(delegate(Line l) { return l.Mine; }), end = d.Talk.Count == 0 ? null : d.Talk[d.Talk.Count - 1]; string last = mine == null ? Day : mine.Topic ?? Day; double gap = end == null || mine == null ? 1e6 : Math.Max(0, (now - Store.Time(end.Time)).TotalMinutes); if (quick) return gap < 3 && !home ? last : Day; if (aloud) { Line near_ = d.Talk.FindLast(delegate(Line l) { return (l.Topic ?? Day) == last; }); if (near_ == null || (now - Store.Time(near_.Time)).TotalMinutes >= Warm) return Spoken(d, text, p, says, last, now); } if (gap >= 15 && Regex.IsMatch(p, Hello)) return Day;
            if (home) { last = Day; goes = says.Count == 0; } if (goes && says.Count > 1) { int far = 0; Topic old = Best(d, says, now, last, out far), at_ = Get(d, last); if (old != null && far > 1 && Strong(far, says) && (at_ == null || Common(says, at_.About) == 0)) { d.Unsure = far < says.Count; return old.Id; } } /* "e o hotel de Gramado?": it goes on, but with the one that has those words, and not with the last one */
            if (last == Day && !home && gap < 15 && goes && mine != null && !Reflex.Acts(mine.Text ?? "") && (says.Count > 1 || Regex.IsMatch(p, Goes))) { Topic live = null; foreach (Topic t in d.Topics) if ((now - Store.Time(t.Time)).TotalMinutes < 15 && (live == null || string.CompareOrdinal(t.Time, live.Time) > 0)) live = t; if (live != null) { d.Unsure = true; return live.Id; } } /* the time was asked in the middle of a talk that is still warm, and the talk goes on */
            if (last == Day && !home && gap < 15 && goes && mine != null) return Reflex.Acts(mine.Text ?? "") || Recall.Stems(mine.Text ?? "").Count > 3 ? Raise(d, mine, now) : Day; if (last == Day && !home) { Topic late = null; foreach (Topic t in d.Topics) if ((now - Store.Time(t.Time)).TotalHours < Long && (late == null || string.CompareOrdinal(t.Time, late.Time) > 0)) late = t; if (late != null && goes) { d.Unsure = true; return late.Id; } } /* the time or a reminder in between does not end the subject */
            Topic cur = Get(d, last); bool on = cur != null && gap < Long * 60, fresh = Regex.IsMatch(p, Starts) || acts; int near = cur == null ? 0 : Common(says, cur.About); d.Unsure = gap >= 15 || !goes && !Strong(near, says); if (on && (goes || !own && !acts && !end.Mine && (end.Text ?? "").TrimEnd().EndsWith("?") || Strong(near, says))) return last;
            int top; Topic best = Best(d, says, now, null, out top);
            if (best != null) { d.Unsure = !Strong(top, says); return best.Id; } if (on && (near > 0 || !fresh && !own || !acts && !own && gap < 15 && p.EndsWith("?") && Talk.Words(p).Count < 5)) return last; /* "quanto tempo de forno?", right after the answer: too short to be about anything else */ if (says.Count == 0 || says.Count < 2 && !fresh) return Day; Topic made = Make(d, text, now); if (on) made.Doubt = last; d.Unsure = d.Topics.Count > 1; return made.Id;
        }
        /// The conversation that has the most of these words, the latest among equals, and enough of them to be the same thing. not: one that does not count.
        static Topic Best(Diary d, List<string> says, DateTime now, string not, out int top)
        {
            Topic best = null; top = 0; foreach (Topic t in d.Topics) { if (t.Id == not || d.Setup.Mates.Exists(delegate(Mate m) { return m.Topic == t.Id; })) continue; int c = Common(says, t.About); double days = (now - Store.Time(t.Time)).TotalDays; if (c == 0 || c < (days < 1 ? Math.Min(2, says.Count) : 2) || c * 3 < says.Count || days > 60) continue; if (c > top || c == top && string.CompareOrdinal(t.Time, best.Time) > 0) { top = c; best = t; } } return best;
        }
        /// Said out loud after a silence, with no conversation chosen: nothing says that it goes on with the last one, so only the words may take it to an old subject. The AI is not asked either: it was heard, and may be half of what was said.
        static string Spoken(Diary d, string text, string p, List<string> says, string last, DateTime now)
        {
            Topic cur = Get(d, last), best = null; int top = 0; if (cur != null && Regex.IsMatch(p, Goes) && Common(says, cur.About) == 0 && cur.Deed != null && !cur.Deed.Good && (now - Store.Time(cur.Deed.Time)).TotalHours < Long && says.Count < 3) return last; /* "continua" is about what stopped */
            foreach (Topic t in d.Topics) { int c = Common(says, t.About); double days = (now - Store.Time(t.Time)).TotalDays; if (c == 0 || days > 60 || c < 2 && (says.Count > 3 || days >= 1) || c * 3 < says.Count) continue; if (c > top || c == top && best != null && string.CompareOrdinal(t.Time, best.Time) > 0) { top = c; best = t; } }
            if (best != null) { d.Unsure = !Strong(top, says); return best.Id; } return says.Count < 2 ? Day : Make(d, text, now).Id;
        }
        const string Goes = @"^(?:(?:pode|entao|agora) )*(?:continua|continue|continuar|segue|prossiga|go on|keep going|termina|termine)\b";
        const double Warm = 3; /* minutes in which somebody who speaks is still in the same talk */ const int Long = 48; const string Hello = @"^(?:oi+|ola|opa|eai|e ai|fala|salve|bom dia|boa tarde|boa noite|hi|hello|hey|good (?:morning|evening))(?: (?:box|box box|mano|cara|tudo bem|tudo bom|beleza))*[ ?!.,]*$";
        /// Enough words in common to be sure without asking anybody.
        static bool Strong(int c, List<string> says) { return c > 0 && c * 2 >= says.Count && (c > 1 || says.Count < 2); }
        static int Common(List<string> a, List<string> b) { int n = 0; foreach (string x in new HashSet<string>(a)) if (b.Contains(x) && !Common_.Contains(x)) n++; return n; }
        /// Words that every request has: sharing "abre" does not make two things the same subject.
        static readonly HashSet<string> Common_ = new HashSet<string>(Recall.Stems("abre abra abrir faz faça fazer pedi quero quer clica clique mostra vê acha procura pesquisa manda cria escreve digita fecha tela janela programa aqui pronto achei consegui parei cheguei cliquei último problema passar nome dizer diz fala conta quanto tempo troca custa ficou fica dia hora semana mês vez coisa jeito melhor bom funciona"));
        static Topic Make(Diary d, string text, DateTime now)
        {
            // One question asked days ago and never touched again does not take a place in the list. What was said stays in the old conversations.
            d.Topics.RemoveAll(delegate(Topic x) { return x.Count <= 2 && (now - Store.Time(x.Time)).TotalDays > 30; }); Topic t = new Topic(); t.Id = Guid.NewGuid().ToString("N").Substring(0, 8); t.Name = Title(text); t.Time = Store.Stamp(now); d.Topics.Add(t); if (d.Topics.Count > Most) { d.Topics.Sort(delegate(Topic a, Topic b) { return string.CompareOrdinal(a.Time, b.Time); }); d.Topics.RemoveRange(0, d.Topics.Count - Most); } d.Dirty = true; return t;
        }
        /// A line was said in it.
        public static void Said(Diary d, string id, string text, DateTime now, bool mine = true)
        {
            Topic t = Get(d, id); if (t == null) return; t.Count++; t.Time = Store.Stamp(now); int left = mine ? Words : 8; /* a long answer would push out what the person said, which is how they come back to it */ foreach (string s in Recall.Stems(text ?? "")) if (left > 0 && s.Length > 2 && !Regex.IsMatch(s, @"^\d+$") && !t.About.Contains(s)) { t.About.Add(s); left--; } if (t.About.Count > Words) t.About.RemoveRange(Words / 2, t.About.Count - Words); // the first words say what it is about, and the last ones where it went
        }
        /// The subject of a question in a few words, taken from the question itself: without the words that only ask, and without a mark at the end.
        internal static string Title(string text)
        {
            string s = Regex.Replace(text ?? "", @"\s+", " ").Trim(), p = Talk.Plain(s); if (p.Length == s.Length) { Match m = Regex.Match(p, Asks_); if (m.Success && p.Length - m.Length > 3) { s = s.Substring(m.Length); p = p.Substring(m.Length); } m = Regex.Match(p, @"(?<=.{8})\s+(?:e|and)\s+(?=(?:quant[oa]s?|qual|quais|quem|onde|quando|como|what|who|how|where|when)\b)"); if (m.Success) s = s.Substring(0, m.Index); }
            string got = Cut(s), full = got; if (got.Length > 48) { string k = ""; foreach (string w in got.TrimEnd('…').Split(' ')) { if ((k + " " + w).Length > 48) break; k = (k + " " + w).Trim(); } if (k != "") got = Cut(k); } got = Regex.Replace(got, @"[\s.,;:!?…(\[{\-–—/]+$", ""); return got.Length > 1 ? got : full;
        }
        const string Asks_ = @"^(?:(?:oi|ola|box|por favor|entao)[ ,]+)*(?:quanto tempo (?:leva|demora|dura)(?: (?:para|pra))?|(?:qual|quais)(?: (?:e|eh|sao|era|foi))?(?: (?:o|a|os|as))?|o que (?:e|eh|sao|significa)(?: (?:um|uma|o|a|os|as))?|me (?:da|de|diz|diga|passa|passe|mostra|conta|explica)(?: (?:o|a|os|as|um|uma))?|what(?: is|'s| are)?(?: the)?|how long does it take to|how do i)\s+";
        /// A name that says nothing: broken writing, a piece of the form it was asked in, or names that nobody said in the conversation. said: what was said in it.
        internal static bool Bad(string name, string said)
        {
            string n = (name ?? "").Trim(), p = Talk.Plain(n); if (n.Length < 2 || Regex.IsMatch(n, @"[_<>{}|=\\]|[,;:(\[/\-–—]$|^[^\p{L}\p{Nd}“""(]") || n.Split('(').Length != n.Split(')').Length || Regex.IsMatch(p, @"^(?:historico|conversas?|dialogo|chat|mensagens|assunto|conversation|history)\b|^(?:pessoa|assistente|usuario|nome|user|assistant)\b.{0,3}$|\b(?:citation needed|undefined|null)\b")) return true;
            int k = Dross.Of(n, said, said); if (k != Dross.None && k != Dross.Query && k != Dross.Tongue) return true; /* a name is a few loose words, like a search */ List<string> heard = Recall.Stems(said ?? ""); if (heard.Count == 0 || Common(Recall.Stems(n), heard) > 0) return false; int own = 0; string[] w = n.Split(' '); foreach (string x in w) if (Regex.IsMatch(x, @"^\p{Lu}[\p{L}\p{Nd}]+")) own++; return own >= 3 && own == w.Length;
        }
        /// The names an AI that talks badly gave before, put right when the conversations are read. What the person named stays (Told is 0 there), and nothing that was said is touched. true: one of them changed.
        internal static bool Mend(Diary d, string folder)
        {
            bool any = false; foreach (Topic t in d.Topics) { if (!t.Named || t.Told == 0) continue; string id = t.Id; if (!Bad(t.Name, null) && !Bad(t.Name, Spoken(d.Talk.FindAll(delegate(Line l) { return l.Topic == id; })))) continue; List<Line> all = Lines(d, id, folder); Line first = all.Find(delegate(Line l) { return l.Mine && !string.IsNullOrEmpty(l.Text); }); string name = first == null ? null : Title(first.Text); if (name == null || name == t.Name || !Bad(t.Name, Spoken(all))) continue; t.Name = name; t.Named = false; t.Told = 0; d.Dirty = any = true; } return any;
        }
        static string Spoken(List<Line> l) { StringBuilder b = new StringBuilder(); foreach (Line x in l) if (b.Length < 6000) b.Append(x.Text).Append('\n'); return b.ToString(); }
        const string Fill = @"^(?:(?:oi|ei|opa|por favor|pfv|box|cara|mano|entao|agora|e|ai|voce|vc|eu|me|pode|poderia|consegue|preciso|quero|queria|gostaria|ajuda|ajude|ajudar|a|o|as|os|de|do|da|que|um|uma|pra|para|mim|no|na|abre|abra|abrir|pesquisa|pesquise|pesquisar|procura|procure|busca|busque|faz|faca|fazer|cria|crie|criar|escreve|escreva|monta|monte|explica|explique|diz|diga|fala|fale|mostra|mostre|acessa|acesse|entra|entre|please|can|you|the|open|search|for|help|to|i|want|need|make|create|write|tell|show)\s+)+";
        /// A name cut from the first sentence, for while there is no better one.
        internal static string Cut(string text)
        {
            string s = Regex.Replace(text ?? "", @"\s+", " ").Trim(), p = Talk.Plain(s); s = Regex.Split(s, @"(?<=.{12})[.!?,;:\n]")[0]; Match m = Regex.Match(p, Fill); if (p.Length == Regex.Replace(text ?? "", @"\s+", " ").Trim().Length && m.Success && m.Length < s.Length - 3) s = s.Substring(m.Length); string[] w = s.Split(' '); string got = ""; foreach (string x in w) { if ((got + " " + x).Length > 60) break; got = (got + " " + x).Trim(); } bool part = got != "" && got.Length < s.Trim().Length; if (got == "") got = s.Length > 60 ? s.Substring(0, 59) + "…" : s; got = Regex.Replace(got, @"(?:\s+(?:e|de|do|da|dos|das|a|o|as|os|que|para|pra|com|em|no|na|um|uma|the|of|to|and|for|in|with))+$", "", RegexOptions.IgnoreCase).Trim(' ', ',', '.', '?', '!', ':'); return got == "" ? Lang.T("Conversa") : Talk.Upper(got) + (part ? "…" : ""); // a sentence that was cut says so
        }
        /// The lines of one, in order, with the ones that are already in the file when they are asked for.
        public static List<Line> Lines(Diary d, string id, string folder)
        {
            Predicate<Line> its = delegate(Line l) { return (l.Topic ?? Day) == id; }; List<Line> now = d.Talk.FindAll(its); Topic t = Get(d, id); if (folder == null || id != Day && (t == null || t.Count <= now.Count)) return now; List<Line> old = Past.Load(folder).FindAll(its); if (old.Count > 200) old.RemoveRange(0, old.Count - 200); old.AddRange(now); return old;
        }
        /// Out of the screen and out of the file: erasing is erasing.
        public static void Erase(Diary d, string id, string folder) { if (folder != null) { List<string> gone = new List<string>(); foreach (Line x in d.Talk) if (x.Steps != null && (x.Topic ?? Day) == id) gone.Add(x.Steps); if (id != Day) foreach (Line x in Past.Load(folder)) if (x.Steps != null && x.Topic == id) gone.Add(x.Steps); Journal.Drop(folder, gone); } d.Talk.RemoveAll(delegate(Line l) { return (l.Topic ?? Day) == id; }); d.Topics.RemoveAll(delegate(Topic t) { return t.Id == id; }); if (d.Deed != null) d.Deed = null; if (d.Craft != null && (d.Craft.Topic ?? Day) == id) d.Craft = null; d.Dirty = true; if (folder != null) Past.Drop(folder, id); }
        /// Two that are the same thing become one.
        public static void Merge(Diary d, string from, string to)
        {
            Topic a = Get(d, from), b = Get(d, to); if (from == to || a == null || to != Day && b == null) return; foreach (Line l in d.Talk) if (l.Topic == from) l.Topic = to; if (d.Craft != null && d.Craft.Topic == from) d.Craft.Topic = to; if (d.Doing != null && d.Doing.Topic == from) d.Doing.Topic = to; if (b != null) { b.Count += a.Count; foreach (string s in a.About) if (!b.About.Contains(s) && b.About.Count < Words) b.About.Add(s); if (string.CompareOrdinal(a.Time, b.Time) > 0) b.Time = a.Time; if (b.Deed == null || a.Deed != null && string.CompareOrdinal(a.Deed.Time, b.Deed.Time) > 0) b.Deed = a.Deed; } d.Topics.Remove(a); d.Dirty = true;
        }
        /// Reads what is being said next to the conversations there are, also the ones of other days, and puts it where it belongs. Before the answer, so that the answer knows what was said and done there.
        /// true when it moved. Without an answer from the AI, it stays where the words put it.
        internal static bool Judge(Around a)
        {
            if (!Ai.Ready || a.Read == null || a.Edit == null) return false; Diary d = a.Read(); if (!d.Unsure) return false; Line said = d.Talk.FindLast(delegate(Line l) { return l.Mine; }); if (said == null) return false; string at = said.Topic ?? Day, time = said.Time, text = said.Text; List<Topic> l_ = Among(d, at, time); bool held = Tied(d, text, Store.Time(time), d.Talk.IndexOf(said) - 1) == at, leans = held && Leans(text); if (l_.Count == 0 || held && !leans) { a.Edit(delegate(Diary x) { x.Unsure = false; x.Dirty = true; }); return false; }
            string list = ""; for (int i = 0; i < l_.Count; i++) { string id = l_[i].Id, last = ""; List<Line> old = d.Talk.FindAll(delegate(Line l) { return l.Topic == id && l != said; }); for (int k = Math.Max(0, old.Count - 4); k < old.Count; k++) last += "\n  " + (old[k].Mine ? "pessoa: " : "assistente: ") + Spot.Short(old[k].Text, 130); double h = (a.Now - Store.Time(l_[i].Time)).TotalHours; list += (i + 1) + ". " + l_[i].Name + " (" + (h < 1 ? "agora há pouco" : h < 24 ? "há " + (int)h + " h" : "há " + (int)(h / 24) + " dia(s)") + ")" + (last == "" ? "\n  sobre: " + string.Join(" ", l_[i].About.GetRange(0, Math.Min(12, l_[i].About.Count)).ToArray()) : last) + "\n"; }
            int n = -1; if (Fluent.Judges()) { if (!leans) n = Ai.Subject(list, Spot.Short(text, 300)); else { string what; n = Ai.Means(list, l_.FindIndex(delegate(Topic t) { return t.Id == at; }) + 1, Spot.Short(text, 300), out what); if (n > 0 && n <= l_.Count && !Shown(d, l_[n - 1].Id, what, said)) n = -1; if (n == 0) n = -1; } } if (n < 0 || n > l_.Count) n = -1; /* what it points at was not found, or is not really there: it stays where the person was */ string to = n > 0 ? l_[n - 1].Id : null; bool moved = false; a.Edit(delegate(Diary x) { x.Unsure = false; x.Dirty = true; if (n >= 0) moved = Move(x, time, text, to, a.Now); }); return moved;
        }
        /// The words the AI says the sentence points at were really said in that conversation.
        internal static bool Shown(Diary d, string id, string what, Line but) { List<string> w = Recall.Stems(what ?? ""), had = new List<string>(); if (w.Count == 0) return false; foreach (Line l in d.Talk) if (l != but && l.Topic == id) had.AddRange(Recall.Stems(l.Text ?? "")); foreach (string x in w) if (!had.Contains(x)) return false; return true; }
        /// The ones it could be: the one it is in, the one it left and the latest others.
        internal static List<Topic> Among(Diary d, string at, string time)
        {
            List<Topic> l = d.Topics.FindAll(delegate(Topic t) { return !d.Setup.Mates.Exists(delegate(Mate m) { return m.Topic == t.Id; }) && (t.Count > 1 || d.Talk.Exists(delegate(Line x) { return x.Topic == t.Id && x.Time != time; })); }); Topic now = Get(d, at); string from = now == null ? null : now.Doubt; l.Sort(delegate(Topic a, Topic b) { int x = a.Id == at || a.Id == from ? 0 : 1, y = b.Id == at || b.Id == from ? 0 : 1; return x != y ? x - y : string.CompareOrdinal(b.Time, a.Time); }); if (l.Count > 7) l.RemoveRange(7, l.Count - 7); return l;
        }
        /// Takes the last sentence, and what was already answered to it, to another conversation. to null: to one of its own.
        internal static bool Move(Diary d, string time, string text, string to, DateTime now)
        {
            int i = d.Talk.FindLastIndex(delegate(Line l) { return l.Mine && l.Time == time && l.Text == text; }); if (i < 0) return false; string at = d.Talk[i].Topic ?? Day; Topic was = Get(d, at); if (was != null) was.Doubt = null; bool alone = was != null && !d.Talk.Exists(delegate(Line l) { return l.Topic == at && d.Talk.IndexOf(l) < i; }) && was.Count <= d.Talk.Count - i; if (to == at || to == null && (alone || at == Day) || to != null && Get(d, to) == null) return false;
            if (alone) { Merge(d, at, to); return true; } if (to == null) to = Make(d, text, now).Id; for (int k = i; k < d.Talk.Count; k++) if ((d.Talk[k].Topic ?? Day) == at) { d.Talk[k].Topic = to; if (was != null) was.Count--; Said(d, to, d.Talk[k].Text, now, d.Talk[k].Mine); } d.Dirty = true; return true;
        }
        /// The name the AI gave no longer says what is being talked of: none of its words were said in the last sentences of the person, and a good part of it came after.
        internal static bool Strayed(Diary d, Topic t)
        {
            if (!t.Named || t.Told == 0 || t.Count < t.Told + 4) return false; List<string> name = Recall.Stems(t.Name ?? ""), said = new List<string>(); int n = 0; for (int i = d.Talk.Count - 1; i >= 0 && n < 3; i--) { if (!d.Talk[i].Mine || d.Talk[i].Topic != t.Id) continue; List<string> s = Recall.Stems(d.Talk[i].Text ?? ""); if (s.Count < 2) continue; said.AddRange(s); n++; } return n >= 2 && Common(name, said) == 0;
        }
        /// Gives a short name to the one that is still called by its first sentence. One at a time, and only after there is an answer.
        public static void Baptize(Around a)
        {
            if (a.Read == null || a.Edit == null) return; Diary d = a.Read(); if (Mend(d, Past.Folder)) { a.Edit(delegate(Diary x) { Mend(x, Past.Folder); }); d = a.Read(); } if (!Ai.Ready || d.Setup.Mode == "saver") return; if (Judge(a)) return; if (!Fluent.Judges()) return; /* the name from the question is better than one from who talks badly */ Topic t = d.Topics.FindLast(delegate(Topic x) { return x.Count >= 2 && (!x.Named || Strayed(d, x) || Regex.IsMatch(Talk.Plain(x.Name ?? ""), @"^historico (?:de|da) conversas?$")); }); if (t == null) return; string id = t.Id, talk = ""; List<Line> read = Lines(d, id, null); if (t.Named && read.Count > 8) read = read.GetRange(read.Count - 8, 8); foreach (Line l in read) if (talk.Length < 900) talk += (l.Mine ? "pessoa: " : "assistente: ") + Spot.Short(l.Text, 200) + "\n"; if (talk == "") return;
            string name = Regex.Replace(Ai.Name(talk), @"[\r\n""“”.]+", " ").Trim(); a.Edit(delegate(Diary x) { Topic y = Get(x, id); if (y == null || y.Named && y.Name != t.Name) return; y.Named = true; y.Told = y.Count; if (name.Length > 2 && !Bad(name, talk) && name.Length <= 40 && name.Split(' ').Length <= 6) y.Name = Talk.Upper(name); x.Dirty = true; });
        }
    }
}
