using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Something to be done at certain hours, or something to keep an eye on. It is kept in the diary and done by the program
    /// near the clock, which sleeps until the next one.
    public sealed class Chore
    {
        public string Id { get; set; } public string Text { get; set; } public string Next { get; set; } public string Last { get; set; } public string Result { get; set; } public bool On { get; set; }
        public int Days { get; set; } public int Of { get; set; } public int At { get; set; } public int Every { get; set; } // Days: one bit for each day of the week; Of: day of the month; At: minutes after midnight; Every: minutes between one and the next
        public string Then { get; set; } [System.Web.Script.Serialization.ScriptIgnore] public string News; /* Then: what to do when it happens, "" to only tell; News: what happened just now */ [System.Web.Script.Serialization.ScriptIgnore] public bool Waits { get { return Eye != null && (Eye.StartsWith("file|") || Eye.StartsWith("app|") || Moments.Is(Eye)); } } public bool One { get; set; } /* what it waits for is told or done one time only */
        public string Eye { get; set; } public string Seen { get; set; } // Eye: what is being watched, "rate|USD|over|6", "page|address|" (any change) or "page|address|words"; Seen: how it was the last time
        public int Fails { get; set; } public int Wait { get; set; } // Wait: times it was put off, for a game or for the internet
        public string Once { get; set; } public string Pending { get; set; } public string After { get; set; } public string Began { get; set; } public string Missed { get; set; } public bool Redone { get; set; } /* it was cut and is being done again by itself, which happens once: it may be what brings the computer down */ // Once: the one time it is for, null when it repeats; Pending: what already happened and still has to be answered; After: the turn that comes after the one that was put off; Began: it is being done since then; Missed: when it should have been done and was not
        [System.Web.Script.Serialization.ScriptIgnore] public string Took; // the hour it was marked for, when it was taken to be done
        public const int Most = 40, Least = 5, Trust = 3; public Chore() { On = true; }

        // ---- when
        static readonly string[] Week = { "domingo", "segunda", "terca", "quarta", "quinta", "sexta", "sabado" };
        const string Dayname = "(?:domingo|segunda|terca|quarta|quinta|sexta|sabado)(?:-feira| feira)?s?", When_ = "(?:tod[oa]s? (?:os |as )?(?:dias? (?:uteis|util|de semana)|dias? \\d{1,2}(?: do mes)?|dias?|manhas?|tardes?|noites?|horas?|" + Dayname + "(?:(?: ,)? (?:e |e toda |e todo )?" + Dayname + ")*)|diariamente|de segunda a (?:sexta|sabado)|(?:nos |aos )?(?:dias uteis|dias de semana|fins de semana|fim de semana)|de hora em hora|a cada (?:\\d+ |uma? |duas |dois |tres |quatro |cinco |seis |dez |quinze |vinte |trinta |meia )?(?:minutos?|horas?|hora|dias?))";
        static int Number(string w) { string[] n = { "zero", "um", "dois", "tres", "quatro", "cinco", "seis" }; int v; if (int.TryParse(w, out v)) return v; if (w == "uma") return 1; if (w == "duas") return 2; if (w == "dez") return 10; if (w == "quinze") return 15; if (w == "vinte") return 20; if (w == "trinta") return 30; return Math.Max(1, Array.IndexOf(n, w)); }

        /// Takes the "when" out of a sentence. null when it does not say to repeat. rest: what is left to do.
        internal static Chore Schedule(string text, DateTime now, out string rest)
        {
            rest = null; List<Word> t = Talk.Read(text); StringBuilder all = new StringBuilder(); List<int> starts = new List<int>(); foreach (Word w in t) { starts.Add(all.Length); all.Append(w.N).Append(' '); } Match m = Regex.Match(all.ToString(), "(?:^|(?<= ))" + When_ + " "); if (!m.Success) return null; string s = m.Value.Trim(); int a = starts.IndexOf(m.Index), b = starts.FindIndex(delegate(int i) { return i >= m.Index + m.Length; }); if (a < 0) return null; if (b < 0) b = t.Count; Chore c = new Chore(); int hour = 9 * 60; Match n;
            if (s == "de hora em hora" || Regex.IsMatch(s, "^tod[oa]s? (?:as )?horas?$")) c.Every = 60; else if ((n = Regex.Match(s, @"^a cada (?:(\S+) )?(minuto|hora|dia)s?$")).Success) { string how = n.Groups[1].Value; int v = how == "" ? 1 : how == "meia" ? 0 : Number(how); if (n.Groups[2].Value == "dia") { if (v == 1) c.Days = 127; else c.Every = v * 1440; } else c.Every = v == 0 ? 30 : v * (n.Groups[2].Value == "hora" ? 60 : 1); }
            else if ((n = Regex.Match(s, @"dias? (\d{1,2})")).Success) { c.Of = int.Parse(n.Groups[1].Value); if (c.Of < 1 || c.Of > 31) return null; } else if (Regex.IsMatch(s, "uteis|util|de semana$") && !s.Contains("fi")) c.Days = 62; else if (Regex.IsMatch(s, "fi(?:m|ns) de semana")) c.Days = 65; else if (s == "de segunda a sexta") c.Days = 62; else if (s == "de segunda a sabado") c.Days = 126; else { foreach (Match d in Regex.Matches(s, Dayname)) c.Days |= 1 << Array.FindIndex(Week, delegate(string w) { return d.Value.StartsWith(w); }); if (c.Days == 0) c.Days = 127; if (s.Contains("manha")) hour = 8 * 60; else if (s.Contains("tarde")) hour = 14 * 60; else if (s.Contains("noite")) hour = 20 * 60; }
            t.RemoveRange(a, b - a); if (c.Every == 0 || c.Every >= 1440) { int h, min, from, to; if (Clock.Time(t, out h, out min, out from, out to)) { hour = h * 60 + min; t.RemoveRange(from, to - from); } c.At = hour; } else c.Every = Math.Max(Least, Math.Min(1439, c.Every)); while (t.Count > 0 && (Talk.In(t[0].N, "e as de que") || t[0].N == ",")) t.RemoveAt(0); rest = Talk.Join(t, 0, t.Count).Trim(' ', ',', '.'); c.Plan(now); return c;
        }
        /// Marks the next time, always in the future.
        public void Plan(DateTime now)
        {
            DateTime d; if (Waits) { Next = After = null; return; } if (Once != null) { Next = Once; return; } if (Every > 0 && Every < 1440) d = now.AddMinutes(Every); else if (Every > 0) { d = Store.Time(After ?? Next); d = (d == DateTime.MinValue ? now : d).Date.AddMinutes(At); while (d <= now) d = d.AddDays(Math.Max(1, Every / 1440)); } /* counted from the turn before, and not from today: done after midnight, it would come a day early */ else if (Of > 0) { DateTime first = new DateTime(now.Year, now.Month, 1); do { d = first.AddDays(Math.Min(Of, DateTime.DaysInMonth(first.Year, first.Month)) - 1).AddMinutes(At); first = first.AddMonths(1); } while (d <= now); }
            else { d = now.Date.AddMinutes(At); int bits = (Days & 127) == 0 ? 127 : Days; while (d <= now || (bits >> (int)d.DayOfWeek & 1) == 0) d = d.AddDays(1); } Next = Store.Stamp(d); After = null;
        }
        /// Right now, asked by the person. The turn that was marked stays marked.
        public void Soon(DateTime now) { if (After == null && Every >= 1440) After = Next; if (Once != null) { if (Store.Time(Once) <= now) Once = Store.Stamp(now); On = true; } if (Waits) { On = true; Pending = Lang.T("Você pediu para fazer agora"); } Fails = Wait = 0; Missed = null; Next = Store.Stamp(now); }
        /// Marked for later than it could ever be: the clock of the computer was wrong when it was marked, and was put right since.
        bool Far(DateTime at, DateTime now) { if (Once != null || Waits) return false; if (Often) return at > now.AddMinutes(Math.Max(Later, 2 * Every) + 5); Chore c = new Chore { Days = Days, Of = Of, At = At, Every = Every }; if (Every > 0) return at > now.AddDays(Every / 1440 + 1); c.Plan(now); c.Plan(Store.Time(c.Next)); return at > Store.Time(c.Next); }
        bool Often { get { return Every > 0 && Every < 1440; } }
        static string Hour(int m) { return m / 60 + ":" + (m % 60).ToString("00"); }
        public string When
        {
            get
            {
                if (Moments.Is(Eye)) return Moments.Say(Eye); if (Waits) return Eye.StartsWith("file|") ? Lang.T("quando chega um arquivo") : Eye.EndsWith("close") ? Lang.T("quando fecha") : Lang.T("quando abre"); if (Once != null) return Lang.T("uma vez, ") + Clock.When(Store.Time(Once), DateTime.Now); if (Every > 0 && Every < 1440) return Every % 60 == 0 ? Every == 60 ? Lang.T("de hora em hora") : Lang.T("a cada ") + Every / 60 + Lang.T(" horas") : Lang.T("a cada ") + Every + Lang.T(" minutos"); string at = Lang.T(" às ") + Hour(At); if (Every > 0) return Lang.T("a cada ") + Every / 1440 + Lang.T(" dias") + at; if (Of > 0) return string.Format(Lang.T("todo dia {0}"), Lang.En ? English.Nth(Of) : Of.ToString()) + at; if (Days == 127) return Lang.T("todo dia") + at; if (Days == 62) return Lang.T("de segunda a sexta") + at; if (Days == 65) return Lang.T("nos fins de semana") + at; List<string> l = new List<string>(); for (int i = 1; i <= 7; i++) if ((Days >> i % 7 & 1) == 1) l.Add(Lang.Day((DayOfWeek)(i % 7))); return (l.Count == 1 && (Days == 64 || Days == 1) ? Lang.T("todo ") : Lang.T("toda ")) + Talk.List(l) + at;
            }
        }

        /// It was for one time only, and that time came and went well. It is not stopped: there is nothing left for it to do.
        internal bool Over { get { return !On && (Once != null || One) && Began == null && Missed == null && Fails == 0 && Last != null; } }
        /// How it is, in one line: when the next turn is, or what became of it when there is no next one.
        internal string State(DateTime now)
        {
            if (On) return Waits ? When : Clock.When(Store.Time(Next), now); if (Began != null) return Lang.T("Fazendo agora"); if (Once == null && !One) return Lang.T("Parada"); if (Missed != null) return Lang.T("Não fiz"); if (Fails > 0) return Lang.T("Falhou"); return Last == null ? Lang.T("Parada") : Lang.T("Feita") + ", " + Clock.When(Store.Time(Last), now);
        }

        // ---- what to watch
        static readonly string[][] Coins = { new string[] { "USD", "dolar" }, new string[] { "EUR", "euro" }, new string[] { "GBP", "libra" }, new string[] { "BTC", "bitcoin" } };
        static string Coin(string id) { return id == "USD" ? Lang.T("dólar") : id == "EUR" ? "euro" : id == "GBP" ? Lang.T("libra") : "bitcoin"; }
        /// "me avisa quando o dólar passar de 6", "me avisa quando a página x mudar". null when it is not one of the things it knows how to watch by itself.
        internal static Chore Watch(string text, DateTime now)
        {
            string all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; if (!Regex.IsMatch(all, "^ (?:me )?(?:avisa|avise|alerta|alerte|fica de olho|fique de olho|vigia|vigie|monitora|monitore)(?: me)? ")) return null; Chore c = new Chore(); c.Text = Talk.Upper(text.Trim().TrimEnd('.')); foreach (string[] k in Coins) if (all.Contains(" " + k[1] + " "))
            {
                Match m = Regex.Match(Talk.Plain(text), @"(passar|passe|subir|suba|acima|maior|chegar|chegue|atingir|bater|cair|caia|baixar|baixe|abaixo|menor|menos)[^\d]*?([\d.]+(?:,\d+)?)( mil)?"); decimal v; if (!m.Success || !decimal.TryParse(m.Groups[2].Value.TrimEnd('.'), NumberStyles.Number, Talk.Br, out v) || v <= 0) return null; if (m.Groups[2].Value.IndexOf(',') < 0 && Regex.IsMatch(m.Groups[2].Value, @"^\d+\.\d{1,2}$")) v = decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); if (m.Groups[3].Success) v *= 1000; bool over = !Regex.IsMatch(m.Groups[1].Value, "cair|caia|baix|menor|menos"); c.Eye = "rate|" + k[0] + "|" + (over ? "over" : "under") + "|" + v.ToString(CultureInfo.InvariantCulture); c.Every = 15; c.Next = Store.Stamp(now.AddSeconds(2)); return c;
            }
            Match u = Regex.Match(text, @"(?:https?://)?[\w-]+(?:\.[\w-]+)+(?:/[^\s,]*)?", RegexOptions.IgnoreCase); if (!u.Success) return null; string site = u.Value.TrimEnd('.'), words = null; Match w = Regex.Match(text, "[\"“]([^\"”]{2,80})[\"”]"); if (w.Success) words = w.Groups[1].Value; else { w = Regex.Match(text.Remove(u.Index, u.Length), @"(?:aparecer|tiver|aparecerem|disser|mostrar)\s+(?:a palavra |o texto |escrito )?(.{2,60}?)(?:\s+(?:em|no|na|nesse|nessa|n[oa] p[aá]gina|n[oa] site)\s*)?$", RegexOptions.IgnoreCase); if (w.Success) words = w.Groups[1].Value.Trim(); else if (!Regex.IsMatch(all, " (?:mudar|mude|mudanca|mudancas|atualizar|alterar|novidade|novidades|olho|vigia|vigie|monitora|monitore) ")) return null; }
            if (words != null) words = Regex.Replace(words, @"\s+(?:em|no|na)(?:\s+(?:p[aá]gina|site))?$", "", RegexOptions.IgnoreCase).Replace("|", " "); c.Eye = "page|" + site + "|" + words; c.Every = 30; c.Next = Store.Stamp(now.AddSeconds(2)); return c;
        }
        internal static Func<string, decimal> Bid = delegate(string coin) { return Web.Bid(coin); }; internal static Func<string, string> Text_ = delegate(string address) { string why, html = Web.Page(address, out why); if (html == null) throw new InvalidOperationException(why); return Page.Read(html, 60000); };
        /// Looks once. null when there is nothing to say. over: it has found what it was looking for and is done.
        internal string Peek(out bool over)
        {
            over = false; string[] p = Eye.Split('|'); if (p[0] == "mail") { long last = 0; long.TryParse(Seen, out last); List<Letter> l = Letters.Read(p[1] == "" ? null : p[1], false, 2, 8, last, DateTime.Now); bool begun = Seen != null; foreach (Letter e in l) last = Math.Max(last, e.Uid); Seen = last.ToString(); Result = begun && l.Count > 0 ? Lang.T("Chegou") : Lang.T("Nada novo"); if (!begun || l.Count == 0) return null; return Stranger.Mark(l.Count == 1 ? Lang.T("Chegou e-mail de ") + l[0].From + ": " + Spot.Short(l[0].Subject, 90) : Lang.T("Chegaram ") + l.Count + Lang.T(" e-mails, o último de ") + l[0].From + "."); } if (p[0] == "rate") { decimal v = Bid(p[1]), to = decimal.Parse(p[3], CultureInfo.InvariantCulture); Seen = v.ToString(CultureInfo.InvariantCulture); Result = Talk.Upper(Coin(p[1])) + Lang.T(" a ") + Talk.Money(v); if (p[2] == "over" ? v < to : v > to) return null; over = true; return Lang.T("O ") + Coin(p[1]) + (p[2] == "over" ? Lang.T(" chegou a ") : Lang.T(" caiu para ")) + Talk.Money(v) + Lang.T(". Você pediu para avisar em ") + Talk.Money(to) + "."; }
            string t = Regex.Replace(Text_(p[1]) ?? "", @"\s+", " ").Trim(), site = Regex.Replace(p[1], "^https?://(?:www\\.)?", "").Split('/')[0]; if (t.Length < 20) throw new InvalidOperationException(Lang.T("A página veio vazia.")); if (p[2] != "") { over = Talk.Plain(t).Contains(Talk.Plain(p[2])); Result = over ? Lang.T("Apareceu") : Lang.T("Ainda não apareceu"); return over ? "“" + p[2] + Lang.T("” apareceu em ") + site + "." : null; }
            string was = Seen; Seen = Sign(t); Result = was == null ? Lang.T("Guardei como a página está agora") : was == Seen ? Lang.T("Sem mudança") : Lang.T("Mudou"); return was == null || was == Seen ? null : Lang.T("A página ") + site + Lang.T(" mudou desde a última vez que olhei.");
        }
        /// Numbers that move by themselves, like clocks and counters, would make every page look new.
        static string Sign(string t) { t = Regex.Replace(Talk.Plain(t), @"\b\d{1,2}[:h]\d{2}(?::\d{2})?\b|\b(?:ha|a) \d+ (?:segundos?|minutos?|horas?)\b|\b\d+ (?:online|visualizacoes|views|curtidas)\b", ""); using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(t)), 0, 12); }

        // ---- talking about them
        /// Waits for a task that was erased: it would wait forever, so it stops and says why.
        internal static void Orphans(Diary d) { foreach (Chore c in d.Chores) if (c.On && c.Eye != null && c.Eye.StartsWith("task|") && c.Pending == null && !d.Chores.Exists(delegate(Chore x) { return x.Id == c.Eye.Split('|')[1]; })) { c.On = false; c.Result = Lang.T("A tarefa que vinha antes foi apagada"); d.Dirty = true; } }
        internal static Chore Same(Diary d, string about) { List<int> f = Recall.Find(about, d.Chores.ConvertAll<string>(delegate(Chore c) { return c.Text; })); return f.Count == 0 ? null : d.Chores[f[0]]; }
        const string Polite = @"^(?:eu quero que (?:voc[eê] )?|quero que (?:voc[eê] )?|preciso que (?:voc[eê] )?|voc[eê] |por favor,? )", Others = @"\b(?:alarmes?|lembretes?|timers?|temporizador|despertador\w*|cronometro|compromissos?|reuni(?:ao|oes)|agenda|eventos?|consultas?|tarefas?|metas?)\b",
            First = @"^(?:me (?:diz|diga|fala|fale|conta|conte|mostra|mostre|manda|mande|traz|traga)|abr[ae]|toca|toque|lig(?:a|ue)|deslig(?:a|ue)|apag(?:a|ue)|acend[ae]|fech[ae]|paus[ae]|grav[ae]|resum[ae]|verifi(?:ca|que)|confer[ei]|confira|organiz[ae]|limp[ae]|aument[ae]|diminu[ai]|abaix[ae]|mud[ae]|tro(?:ca|que)|ativ[ae]|desativ[ae]|reinici[ae]|bloquei[ae]|suspend[ae]|baix[ae]|atualiz[ae]|pesquis[ae]|bus(?:ca|que)|procur[ae]|colo(?:ca|que)|poe|bota|faz|faca|roda|rode)\b(?! (?:para|pra|pro) )", // with the hour in front, there is no doubt that it says when to do it
            End_ = @"^(?:abr[ae]|toca|toque|lig(?:a|ue)|deslig(?:a|ue)|apag(?:a|ue) (?:a |as |o |os )?(?:luz|luzes|tecla\w*|leds?|tela|musica|som|abajur|lampada\w*)|acend[ae]|fech[ae]|paus[ae]|aument[ae]|diminu[ai]|abaix[ae]|ativ[ae]|desativ[ae]|reinici[ae]|bloquei[ae]|suspend[ae]|baix[ae]|atualiz[ae])\b(?! (?:para|pra|pro) )(?!.*\b(?:pesquis|procur|busc|passage|compr|reserv|marc|agend)\w*)"; // at the end the hour may belong to what is asked for, like the weather of tomorrow at eight
        /// "amanhã às 8h abre o YouTube", "desliga a luz às 23h", "daqui a 2 horas me diz o tempo": one time and no more. null when the hour is not when to do something.
        internal static Chore Single(string text, DateTime now, out string rest)
        {
            rest = null; string p = Talk.Plain(text ?? "").Trim(); if (p.EndsWith("?") || p.Length > 300 || Regex.IsMatch(p, Others) || Regex.IsMatch(p, @"\bde \S+ em \S+ (?:minutos?|horas?|dias?)\b")) return null; string again; if (Schedule(text, now, out again) != null) return null; /* it repeats */ Predicate<Word> comma = delegate(Word w) { return w.N == ","; }; List<Word> t = Talk.Read(text), was = new List<Word>(t); bool timed; DateTime? at = Clock.Take(t, now, out timed); if (at == null || !timed) return null; List<Word> left = t.FindAll(delegate(Word w) { return !comma(w); }), had = was.FindAll(delegate(Word w) { return !comma(w); }); int gone = had.Count - left.Count; if (gone < 1 || left.Count == 0) return null; bool front = true, back = true; for (int i = 0; i < left.Count; i++) { if (left[i].Raw != had[i].Raw) back = false; if (left[i].Raw != had[i + gone].Raw) front = false; } if (!front && !back || back && !front && (Talk.In(had[left.Count].N, "das da do dos de") || Talk.In(left[left.Count - 1].N, "das da do dos de para pra"))) return null;
            while (t.Count > 0 && (t[0].N == "," || t[0].N == "e")) t.RemoveAt(0); rest = Regex.Replace(Talk.Join(t, 0, t.Count).Trim(' ', ',', '.'), Polite, "", RegexOptions.IgnoreCase); if (rest.Length < 5 || Reminder(rest) != null || !Regex.IsMatch(Talk.Plain(rest), front ? First : End_)) return null; Chore c = new Chore(); c.At = at.Value.Hour * 60 + at.Value.Minute; c.Once = c.Next = Store.Stamp(at.Value); c.Text = Talk.Upper(rest); return c;
        }
        /// Something to be done once, at an hour. It has to come before the rules that would do it right now.
        internal static Reply Later_(string text, Diary d, Around a)
        {
            if (a.Alone) return null; string rest; Chore c = Single(text, a.Now, out rest); if (c == null) return null; if (Store.Time(c.Once) <= a.Now) return new Reply(Lang.T("Esse horário já passou. Diga outro, e eu faço nele.")); string lacks; if (!Can(rest, d, a, out lacks)) return new Reply(lacks ?? Lang.T("Ainda não sei fazer “") + rest + Lang.T("” sem uma inteligência artificial. Escolha uma em Ajustes, Voz e IA, e eu agendo."));
            string bad = Add(d, c); if (bad != null) return new Reply(bad); return new Reply(Lang.T("Combinado, uma vez só: ") + Clock.When(Store.Time(c.Once), a.Now) + "." + (Reflex.Plan(c.Text) != null ? Lang.T(" Se você estiver jogando, espero o jogo fechar.") : "") + Lang.T(" Para mudar, está em Agente, Tarefas."));
        }
        public static Reply Answer(string text, string all, Diary d, Around a)
        {
            Reply single = Later_(text, d, a); if (single != null) return single;
            if (Regex.IsMatch(all, "^ (?:(?:quais (?:sao )?|mostra |ver )?(?:as )?(?:minhas |suas )?(?:tarefas|automacoes|rotinas)(?: agendadas| marcadas)?|o que (?:voce )?(?:ta|esta) (?:vigiando|agendado)) $")) { if (d.Chores.Count == 0) return new Reply(Lang.T("Nenhuma tarefa agendada. Diga, por exemplo: todo dia às 8h me diz o tempo.")); string s = Lang.T("Suas tarefas:"); foreach (Chore c in d.Chores) s += "\n• " + c.Text + ", " + (c.On ? c.When : Talk.Lower(c.State(a.Now))); Reply list = new Reply(s); list.Page = "tasks"; return list; }
            string which = Brain.After(text, "(?:apaga|apague|cancela|cancele|remove|remova|exclui|exclua)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?"); if (!string.IsNullOrEmpty(which)) { Chore c = Same(d, which); if (c == null) return new Reply(Lang.T("Não tenho essa tarefa.")); d.Chores.Remove(c); d.Dirty = true; return new Reply(Lang.T("Apaguei a tarefa: ") + Talk.Lower(c.Text) + "."); }
            which = Brain.After(text, "(?:pausa|pause|para|pare|desliga|desligue)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?"); bool stop = !string.IsNullOrEmpty(which); if (!stop) which = Brain.After(text, "(?:liga|ligue|continua|continue|volta|retoma)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?"); if (!string.IsNullOrEmpty(which)) { Chore c = Same(d, which); if (c == null) return new Reply(Lang.T("Não tenho essa tarefa.")); c.Turn(!stop, a.Now); d.Dirty = true; return new Reply(stop ? Lang.T("Pausei: ") + Talk.Lower(c.Text) + "." : Lang.T("Voltou a valer, ") + c.When + "."); }
            Chore n = Watch(text, a.Now); string then_, eye = n != null ? null : Happens.Eye(text, out then_); if (n == null && eye != null) { Happens.Eye(text, out then_); if (eye.StartsWith("mail|") && !Letters.On) { Reply off = new Reply(Lang.T("Seu e-mail ainda não está ligado. É em Ajustes, Conexões.")); off.Page = "links"; return off; } string no; if (then_ != "" && !Can(then_, d, a, out no)) return new Reply(no ?? Lang.T("Ainda não sei fazer “") + then_ + Lang.T("” sem uma inteligência artificial. Escolha uma em Ajustes, Voz e IA, e eu agendo.")); n = new Chore(); n.Text = Talk.Upper(text.Trim().TrimEnd('.')); n.Eye = eye; n.Then = then_; if (eye.StartsWith("mail|")) { n.Every = 5; n.Next = Store.Stamp(a.Now.AddSeconds(2)); } } if (n == null) { string rest; n = Schedule(text, a.Now, out rest); if (n == null) return null; rest = Regex.Replace(rest, Polite, "", RegexOptions.IgnoreCase); if (rest.Length < 3) return new Reply(Lang.T("Fazer o quê, ") + n.When + Lang.T("? Escreva tudo junto: todo dia às 8h me diz o tempo.")); if (!Asks(rest, all)) return null; n.Text = Talk.Upper(rest); if (Lang.En) rest = English.Turn(rest) ?? rest; string lacks = null; if (Reminder(rest) == null && !Can(rest, d, a, out lacks)) return new Reply(lacks ?? Lang.T("Ainda não sei fazer “") + rest + Lang.T("” sem uma inteligência artificial. Escolha uma em Ajustes, Voz e IA, e eu agendo.")); }
            string bad = Add(d, n); if (bad != null) return new Reply(bad); if (n.Eye != null && n.Then != null) return new Reply(Lang.T("Combinado. ") + (n.Then == "" ? Lang.T("Aviso assim que acontecer.") : Lang.T("Assim que acontecer, eu faço: ") + Talk.Lower(n.Then) + ".") + Lang.T(" Para parar, está em Agente, Tarefas.")); if (n.Eye != null) return new Reply(Lang.T("Fico de olho ") + n.When + Lang.T(" e aviso aqui. Para parar, está em Agente, Tarefas.")); return new Reply(Lang.T("Combinado: ", "task") + n.When + Lang.T(". A próxima é ") + Clock.When(Store.Time(n.Next), a.Now) + "." + (Reflex.Plan(n.Text) != null ? Lang.T(" Se você estiver jogando, espero o jogo fechar.") : ""));
        }
        public static string Add(Diary d, Chore c) { if (d.Chores.Count >= Most) return Lang.T("Você já tem ") + Most + Lang.T(" tarefas. Apague alguma em Agente, Tarefas."); c.Id = Guid.NewGuid().ToString("N").Substring(0, 8); d.Chores.Add(c); d.Dirty = true; return null; }
        /// "todo dia eu corro" tells something, it does not ask for it.
        internal static bool Asks(string rest, string all) { if (Lang.En) { if (English.Acts(rest)) return true; rest = English.Turn(rest) ?? rest; } string f = Talk.Words(rest).Count == 0 ? "" : Talk.Words(rest)[0]; return !Talk.In(f, "eu ele ela a o os as eles elas nos tem fico vou estou tenho acordo trabalho jogo corro gasto e foi era") && !all.TrimEnd().EndsWith(" ?") && (Reminder(rest) != null || Reflex.Acts(rest) || Reflex.Plan(rest) != null || Regex.IsMatch(Talk.Plain(rest), @"^(?:me |abr|toc|lig|deslig|apag|grav|resum|verific|confer|ve |veja|olh|busc|pesquis|procur|mostr|diz|diga|fal|cont|traz|traga|faz|faca|organiz|limp|como|quanto|quantos|qual|quais|o que|previsao|clima|tempo|cotacao|modo|ventoinha|noticias|envi|mand|coloc|poe|bot)")); }
        internal static bool Can(string rest, Diary d, Around a, out string lacks) { lacks = null; if (Reflex.Plan(rest) != null) return true; Around b = new Around(); b.Config = a.Config; b.Stats = a.Stats; b.Now = a.Now; b.Games = a.Games; b.Falls = a.Falls; Diary x = new Diary(); x.City = d.City; try { Reply r = Brain.Rules(rest, x, b); if (r != null && r.Text.StartsWith(Lang.T("De qual cidade"))) { lacks = Lang.T("De qual cidade? Diga “moro em Campinas” e peça de novo, ou escreva a cidade: todo dia às 8h me diz o tempo em Campinas."); return false; } return r != null || Ai.Ready; } catch (NullReferenceException) { return true; } } // it knows the sentence, it only lacked what a real answer needs
        /// The text of a reminder that repeats, said as it is. null when it is something to do.
        internal static string Reminder(string text) { if (Lang.En) text = English.Turn(text) ?? text; string s = Brain.After(text, "(?:me )?(?:lembra|lembre|lembrar|avisa|avise)(?: me)?(?: de que| de| pra| para| que| do| da)?"); return string.IsNullOrEmpty(s) ? null : Talk.Upper(s) + "."; }
        public void Turn(bool on, DateTime now) { On = on; Fails = Wait = 0; Pending = Missed = null; if (on && Once != null && Store.Time(Once) <= now) Once = Store.Stamp(Clock.Next(Store.Time(Once).Hour, Store.Time(Once).Minute, false, now)); /* the hour has passed: the next one like it */ if (on) if (Waits) { Next = null; if (Moments.Is(Eye)) Seen = null; } else if (Eye != null) Next = Store.Stamp(now.AddSeconds(2)); else Plan(now); }

        // ---- doing
        /// Takes the ones whose time has come and marks the next time of each. One that was missed by hours, with the computer off or asleep, is not done late by itself, and is written down as missed; a reminder is still said, once, with the hour it was for.
        internal static List<Chore> Due(Diary d, DateTime now)
        {
            if (d.Chores.RemoveAll(delegate(Chore c) { return (c.Once != null || c.One && c.Last != null) && !c.On && c.Began == null && (now - Store.Time(c.Last ?? c.Once)).TotalDays > 3; }) > 0) d.Dirty = true; /* done, and seen */ Orphans(d); List<Chore> l = new List<Chore>(); foreach (Chore c in d.Chores)
            {
                if (!c.On || c.Waits && c.Pending == null) continue; DateTime at = Store.Time(c.Next); if (at > now) { if (c.Far(at, now)) { c.Next = c.After = null; c.Plan(now); d.Dirty = true; } continue; }
                bool late = c.Eye == null && !c.Often && (now - at).TotalHours > 6; c.Took = c.Next; c.Plan(now); d.Dirty = true; if (c.Once != null) c.On = false; if (late && Reminder(c.Text) == null) { c.Result = Lang.T("Perdida: o Box Box não estava rodando nessa hora"); c.Missed = c.Took ?? Store.Stamp(now); c.Wait = c.Fails = 0; continue; } c.Missed = null; c.Began = Store.Stamp(now); l.Add(c); if (l.Count >= 4) break;
            }
            return l;
        }
        public static double Left(Diary d, DateTime now) { double s = -1; foreach (Chore c in d.Chores) if (c.On && (!c.Waits || c.Pending != null)) { double x = Math.Max(.2, (Store.Time(c.Next) - now).TotalSeconds); if (s < 0 || x < s) s = x; } return s; }
        /// Called once, when the program opens: what it was doing when it closed. Nobody knows how far that went, so it is not done again by itself: it is written down for the person to decide. Looking again, telling something again or saying a reminder again harms nobody.
        internal static void Wake(Diary d, DateTime now, bool stopped = false)
        {
            foreach (Chore c in d.Chores) { if (c.Began == null) continue; string at = c.Began; c.Began = null; d.Dirty = true; if (c.Eye != null && c.Pending == null) { if (!c.Waits) c.Next = Store.Stamp(now); continue; } if (c.Eye == null && (Reminder(c.Text) != null || !stopped && !c.Redone && Midst.Harmless(c.Text))) { c.Redone = c.On = true; c.Next = Store.Stamp(now); continue; } c.Redone = false; c.Pending = null; c.Missed = at; c.Result = Lang.T("Parou no meio: o programa fechou"); if (c.Waits) c.Next = null; }
        }
        // What is being done right now, in this program. The same one is never done twice at the same time, even when it takes longer than the time between one turn and the next.
        static readonly HashSet<string> doing = new HashSet<string>(); internal static bool Take(string id) { lock (doing) return doing.Add(id ?? ""); } internal static void Free(string id) { lock (doing) doing.Remove(id ?? ""); }
        internal static List<string> Doing { get { lock (doing) return new List<string>(doing); } }
        /// A task is being done now. A goal does not count: each turn of it is written down, and it goes on from there.
        internal static bool Busy { get { lock (doing) foreach (string id in doing) if (!id.StartsWith("meta ")) return true; return false; } }
        /// What came of doing one. Say: to be told; null when there is nothing new.
        public sealed class Outcome { public string Say, Act; public bool Off, Bad; }
        const int Later = 10, Patience = 18;
        /// Does it. busy: a game is open, and whatever needs the screen waits for it to close.
        public Outcome Run(Around a, bool busy)
        {
            Outcome o = new Outcome(); Last = Store.Stamp(a.Now); a.Alone = a.Lent = true; bool ends = false, first = Wait == 0; if (Once != null) On = true; try
            {
                string todo = Text; if (Eye != null) { string got = Pending; if (got == null) { got = Waits ? News : Peek(out ends); Fails = Wait = 0; } else { string[] eye = Eye.Split('|'); ends = eye[0] == "rate" || eye[0] == "page" && eye[2] != ""; } if (string.IsNullOrEmpty(Then) || got == null) { if (ends || One && got != null) On = false; if (Waits) Pending = null; o.Say = got == null || !Waits ? got : got + "."; if (Waits) Result = o.Say; return o; } Pending = got; /* it happened: from here on it is not looked for again until it is answered */ todo = Then; } string say = Reminder(todo); DateTime at = Store.Time(Took); if (say != null && Eye == null && first && !Often && at != DateTime.MinValue && (a.Now - at).TotalMinutes >= 2) say += Lang.T(" Era ") + Clock.When(at, a.Now) + "."; if (say == null)
                {
                    Reply r = null; a.Edit(delegate(Diary d) { r = Brain.Answer(todo, d, a); }); if (r.Act != null) { if (busy) { Hold(o, a.Now, Lang.T("Esperando o jogo fechar")); if (Wait == 1) o.Say = Lang.T("Está na hora de “") + Talk.Lower(todo) + Lang.T("”. Faço quando o jogo fechar."); return o; } o.Act = r.Act; Result = Lang.T("Feita na tela"); Done(ends); return o; } if (r.Lost) throw new InvalidOperationException(r.Text);
                    if (r.Change != null && a.Apply != null) a.Apply(r.Change); if (r.Command > 0 && a.Command != null) a.Command(r.Command); say = r.Later == null ? r.Text : r.Later();
                }
                Done(ends); bool same = Eye == null && Every > 0 && Every < 1440 && Seen == say; if (Eye == null) Seen = say; /* for what is watched, Seen is how it was, and writing over it would make the same thing happen again and again */ Result = Short(say); if (!same) o.Say = say; return o;
            }
            catch (AiError e) { if (e.Code == 0 || e.Code == -3 || e.Code == -7 || e.Code == 429 || e.Code >= 500) { Hold(o, a.Now, e.Say); return o; } return Broke(o, e.Say); } catch (System.Net.WebException) { Hold(o, a.Now, Lang.T("Sem internet")); return o; } catch (InvalidOperationException e) { return Broke(o, e.Message); } catch (Exception e) { if ((e is System.IO.IOException || e is System.Net.Sockets.SocketException) && Eye != null && Eye.StartsWith("mail|") && Pending == null) { Hold(o, a.Now, Lang.T("O servidor do e-mail não respondeu")); return o; } return Broke(o, Lang.T("Não deu certo (") + e.GetType().Name + ")."); }
        }
        void Done(bool ends) { Fails = Wait = 0; Pending = null; if (ends || Once != null || One) On = false; if (Waits) Next = null; }
        /// Put off for a while. After three hours of that it gives up on this turn, and says so when somebody was counting on it.
        void Hold(Outcome o, DateTime now, string why)
        {
            Result = why; if (After == null && Every >= 1440) After = Next; if (++Wait <= Patience) { Next = Store.Stamp(now.AddMinutes(Later)); return; } if (Pending != null || Eye == null && !Often) o.Say = Lang.T("Desisti de “") + Talk.Lower(Pending == null ? Text : Then) + Lang.T("” desta vez: ") + Talk.Lower(why.TrimEnd('.')) + "."; Result = why.TrimEnd('.') + Lang.T(". Fica para a próxima"); Wait = 0; Pending = null; Plan(now); if (Once != null || One) { On = false; Result = why; }
        }
        Outcome Broke(Outcome o, string why)
        {
            o.Bad = true; Fails++; Result = Short(why); if (Waits) Pending = null; if (Once != null || One) { On = false; o.Off = true; o.Say = Lang.T("Não consegui “") + Talk.Lower(Text) + "”: " + why; return o; } if (Fails >= Trust) { On = false; Pending = null; o.Off = true; o.Say = Lang.T("Pausei a tarefa “") + Talk.Lower(Text) + Lang.T("” depois de ") + Trust + Lang.T(" tentativas: ") + why; } return o;
        }
        static string Short(string s) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length > 160 ? s.Substring(0, 160).TrimEnd() + "…" : s; }
        /// Puts what happened back in the diary; the user may have changed or erased the task meanwhile.
        public void Settle(Diary d) { Chore c = d.Chores.Find(delegate(Chore x) { return x.Id == Id; }); if (c == null) return; c.Last = Last; c.Result = Result; if (!Moments.Is(Eye)) c.Seen = Seen; /* the guard writes its own */ c.Fails = Fails; c.Wait = Wait; c.Pending = Pending; c.Began = c.Missed = null; c.Redone = false; d.Dirty = true; if (Once != null) { c.On = On && Wait > 0; c.Next = c.On ? Next : c.Once; return; } if (!On) c.On = false; else if (Wait > 0 && c.On) { c.Next = Next; c.After = After; } else if (c.Waits) c.Next = null; }
    }
}
