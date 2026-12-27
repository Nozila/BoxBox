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
        public string Then { get; set; } [System.Web.Script.Serialization.ScriptIgnore] public string News; /* Then: what to do when it happens, "" to only tell; News: what happened just now */ [System.Web.Script.Serialization.ScriptIgnore] public bool Waits { get { return Eye != null && (Eye.StartsWith("file|") || Eye.StartsWith("app|")); } }
        public string Eye { get; set; } public string Seen { get; set; } // Eye: what is being watched, "rate|USD|over|6", "page|address|" (any change) or "page|address|words"; Seen: how it was the last time
        public int Fails { get; set; } public int Wait { get; set; } // Wait: times it was put off, for a game or for the internet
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
            DateTime d; if (Every > 0 && Every < 1440) d = now.AddMinutes(Every); else if (Every > 0) { d = now.Date.AddMinutes(At); if (d <= now) d = d.AddDays(Math.Max(1, Every / 1440)); } else if (Of > 0) { DateTime first = new DateTime(now.Year, now.Month, 1); do { d = first.AddDays(Math.Min(Of, DateTime.DaysInMonth(first.Year, first.Month)) - 1).AddMinutes(At); first = first.AddMonths(1); } while (d <= now); }
            else { d = now.Date.AddMinutes(At); int bits = (Days & 127) == 0 ? 127 : Days; while (d <= now || (bits >> (int)d.DayOfWeek & 1) == 0) d = d.AddDays(1); } Next = Store.Stamp(d);
        }
        static string Hour(int m) { return m / 60 + ":" + (m % 60).ToString("00"); }
        public string When
        {
            get
            {
                if (Waits) return Eye.StartsWith("file|") ? Lang.T("quando chega um arquivo") : Eye.EndsWith("close") ? Lang.T("quando fecha") : Lang.T("quando abre"); if (Every > 0 && Every < 1440) return Every % 60 == 0 ? Every == 60 ? Lang.T("de hora em hora") : Lang.T("a cada ") + Every / 60 + Lang.T(" horas") : Lang.T("a cada ") + Every + Lang.T(" minutos"); string at = Lang.T(" às ") + Hour(At); if (Every > 0) return Lang.T("a cada ") + Every / 1440 + Lang.T(" dias") + at; if (Of > 0) return Lang.T("todo dia ") + Of + at; if (Days == 127) return Lang.T("todo dia") + at; if (Days == 62) return Lang.T("de segunda a sexta") + at; if (Days == 65) return Lang.T("nos fins de semana") + at; List<string> l = new List<string>(); for (int i = 1; i <= 7; i++) if ((Days >> i % 7 & 1) == 1) l.Add(Lang.Day((DayOfWeek)(i % 7))); return (l.Count == 1 && (Days == 64 || Days == 1) ? Lang.T("todo ") : Lang.T("toda ")) + Talk.List(l) + at;
            }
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
            over = false; string[] p = Eye.Split('|'); if (p[0] == "mail") { long last = 0; long.TryParse(Seen, out last); List<Letter> l = Letters.Read(p[1] == "" ? null : p[1], false, 2, 8, last, DateTime.Now); bool begun = Seen != null; foreach (Letter e in l) last = Math.Max(last, e.Uid); Seen = last.ToString(); Result = begun && l.Count > 0 ? Lang.T("Chegou") : Lang.T("Nada novo"); if (!begun || l.Count == 0) return null; return l.Count == 1 ? Lang.T("Chegou e-mail de ") + l[0].From + ": " + Spot.Short(l[0].Subject, 90) : Lang.T("Chegaram ") + l.Count + Lang.T(" e-mails, o último de ") + l[0].From + "."; } if (p[0] == "rate") { decimal v = Bid(p[1]), to = decimal.Parse(p[3], CultureInfo.InvariantCulture); Seen = v.ToString(CultureInfo.InvariantCulture); Result = Talk.Upper(Coin(p[1])) + Lang.T(" a ") + Talk.Money(v); if (p[2] == "over" ? v < to : v > to) return null; over = true; return Lang.T("O ") + Coin(p[1]) + (p[2] == "over" ? Lang.T(" chegou a ") : Lang.T(" caiu para ")) + Talk.Money(v) + Lang.T(". Você pediu para avisar em ") + Talk.Money(to) + "."; }
            string t = Regex.Replace(Text_(p[1]) ?? "", @"\s+", " ").Trim(), site = Regex.Replace(p[1], "^https?://(?:www\\.)?", "").Split('/')[0]; if (t.Length < 20) throw new InvalidOperationException(Lang.T("A página veio vazia.")); if (p[2] != "") { over = Talk.Plain(t).Contains(Talk.Plain(p[2])); Result = over ? Lang.T("Apareceu") : Lang.T("Ainda não apareceu"); return over ? "“" + p[2] + Lang.T("” apareceu em ") + site + "." : null; }
            string was = Seen; Seen = Sign(t); Result = was == null ? Lang.T("Guardei como a página está agora") : was == Seen ? Lang.T("Sem mudança") : Lang.T("Mudou"); return was == null || was == Seen ? null : Lang.T("A página ") + site + Lang.T(" mudou desde a última vez que olhei.");
        }
        /// Numbers that move by themselves, like clocks and counters, would make every page look new.
        static string Sign(string t) { t = Regex.Replace(Talk.Plain(t), @"\b\d{1,2}[:h]\d{2}(?::\d{2})?\b|\b(?:ha|a) \d+ (?:segundos?|minutos?|horas?)\b|\b\d+ (?:online|visualizacoes|views|curtidas)\b", ""); using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(t)), 0, 12); }

        // ---- talking about them
        static Chore Same(Diary d, string about) { List<int> f = Recall.Find(about, d.Chores.ConvertAll<string>(delegate(Chore c) { return c.Text; })); return f.Count == 0 ? null : d.Chores[f[0]]; }
        public static Reply Answer(string text, string all, Diary d, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:(?:quais (?:sao )?|mostra |ver )?(?:as )?(?:minhas |suas )?(?:tarefas|automacoes|rotinas)(?: agendadas| marcadas)?|o que (?:voce )?(?:ta|esta) (?:vigiando|agendado)) $")) { if (d.Chores.Count == 0) return new Reply(Lang.T("Nenhuma tarefa agendada. Diga, por exemplo: todo dia às 8h me diz o tempo.")); string s = Lang.T("Suas tarefas:"); foreach (Chore c in d.Chores) s += "\n• " + c.Text + ", " + (c.On ? c.When : Lang.T("pausada")); Reply list = new Reply(s); list.Page = "tasks"; return list; }
            string which = Brain.After(text, "(?:apaga|apague|cancela|cancele|remove|remova|exclui|exclua)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?"); if (!string.IsNullOrEmpty(which)) { Chore c = Same(d, which); if (c == null) return new Reply(Lang.T("Não tenho essa tarefa.")); d.Chores.Remove(c); d.Dirty = true; return new Reply(Lang.T("Apaguei a tarefa: ") + Talk.Lower(c.Text) + "."); }
            which = Brain.After(text, "(?:pausa|pause|para|pare|desliga|desligue)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?"); bool stop = !string.IsNullOrEmpty(which); if (!stop) which = Brain.After(text, "(?:liga|ligue|continua|continue|volta|retoma)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?"); if (!string.IsNullOrEmpty(which)) { Chore c = Same(d, which); if (c == null) return new Reply(Lang.T("Não tenho essa tarefa.")); c.Turn(!stop, a.Now); d.Dirty = true; return new Reply(stop ? Lang.T("Pausei: ") + Talk.Lower(c.Text) + "." : Lang.T("Voltou a valer, ") + c.When + "."); }
            Chore n = Watch(text, a.Now); string then_, eye = n != null ? null : Happens.Eye(text, out then_); if (n == null && eye != null) { Happens.Eye(text, out then_); if (eye.StartsWith("mail|") && !Letters.On) { Reply off = new Reply(Lang.T("Seu e-mail ainda não está ligado. É em Ajustes, Conexões.")); off.Page = "links"; return off; } string no; if (then_ != "" && !Can(then_, d, a, out no)) return new Reply(no ?? Lang.T("Ainda não sei fazer “") + then_ + Lang.T("” sem uma inteligência artificial. Escolha uma em Ajustes, Voz e IA, e eu agendo.")); n = new Chore(); n.Text = Talk.Upper(text.Trim().TrimEnd('.')); n.Eye = eye; n.Then = then_; if (eye.StartsWith("mail|")) { n.Every = 5; n.Next = Store.Stamp(a.Now.AddSeconds(2)); } } if (n == null) { string rest; n = Schedule(text, a.Now, out rest); if (n == null) return null; rest = Regex.Replace(rest, @"^(?:eu quero que (?:voc[eê] )?|quero que (?:voc[eê] )?|preciso que (?:voc[eê] )?|voc[eê] |por favor,? )", "", RegexOptions.IgnoreCase); if (rest.Length < 3) return new Reply(Lang.T("Fazer o quê, ") + n.When + Lang.T("? Escreva tudo junto: todo dia às 8h me diz o tempo.")); if (!Asks(rest, all)) return null; n.Text = Talk.Upper(rest); if (Lang.En) rest = English.Turn(rest) ?? rest; string lacks = null; if (Reminder(rest) == null && !Can(rest, d, a, out lacks)) return new Reply(lacks ?? Lang.T("Ainda não sei fazer “") + rest + Lang.T("” sem uma inteligência artificial. Escolha uma em Ajustes, Voz e IA, e eu agendo.")); }
            string bad = Add(d, n); if (bad != null) return new Reply(bad); if (n.Eye != null && n.Then != null) return new Reply(Lang.T("Combinado. ") + (n.Then == "" ? Lang.T("Aviso assim que acontecer.") : Lang.T("Assim que acontecer, eu faço: ") + Talk.Lower(n.Then) + ".") + Lang.T(" Para parar, está em Agente, Tarefas.")); if (n.Eye != null) return new Reply(Lang.T("Fico de olho ") + n.When + Lang.T(" e aviso aqui. Para parar, está em Agente, Tarefas.")); return new Reply(Lang.T("Combinado: ") + n.When + Lang.T(". A próxima é ") + Clock.When(Store.Time(n.Next), a.Now) + "." + (Reflex.Plan(n.Text) != null ? Lang.T(" Se você estiver jogando, espero o jogo fechar.") : ""));
        }
        public static string Add(Diary d, Chore c) { if (d.Chores.Count >= Most) return Lang.T("Você já tem ") + Most + Lang.T(" tarefas. Apague alguma em Agente, Tarefas."); c.Id = Guid.NewGuid().ToString("N").Substring(0, 8); d.Chores.Add(c); d.Dirty = true; return null; }
        /// "todo dia eu corro" tells something, it does not ask for it.
        static bool Asks(string rest, string all) { if (Lang.En) { if (English.Acts(rest)) return true; rest = English.Turn(rest) ?? rest; } string f = Talk.Words(rest).Count == 0 ? "" : Talk.Words(rest)[0]; return !Talk.In(f, "eu ele ela a o os as eles elas nos tem fico vou estou tenho acordo trabalho jogo corro gasto e foi era") && !all.TrimEnd().EndsWith(" ?") && (Reminder(rest) != null || Reflex.Acts(rest) || Reflex.Plan(rest) != null || Regex.IsMatch(Talk.Plain(rest), @"^(?:me |abr|toc|lig|deslig|apag|grav|resum|verific|confer|ve |veja|olh|busc|pesquis|procur|mostr|diz|diga|fal|cont|traz|traga|faz|faca|organiz|limp|como|quanto|quantos|qual|quais|o que|previsao|clima|tempo|cotacao|modo|ventoinha|noticias|envi|mand|coloc|poe|bot)")); }
        static bool Can(string rest, Diary d, Around a, out string lacks) { lacks = null; if (Reflex.Plan(rest) != null) return true; Around b = new Around(); b.Config = a.Config; b.Stats = a.Stats; b.Now = a.Now; b.Games = a.Games; b.Falls = a.Falls; Diary x = new Diary(); x.City = d.City; try { Reply r = Brain.Rules(rest, x, b); if (r != null && r.Text.StartsWith(Lang.T("De qual cidade"))) { lacks = Lang.T("De qual cidade? Diga “moro em Campinas” e peça de novo, ou escreva a cidade: todo dia às 8h me diz o tempo em Campinas."); return false; } return r != null || Ai.Ready; } catch (NullReferenceException) { return true; } } // it knows the sentence, it only lacked what a real answer needs
        /// The text of a reminder that repeats, said as it is. null when it is something to do.
        internal static string Reminder(string text) { if (Lang.En) text = English.Turn(text) ?? text; string s = Brain.After(text, "(?:me )?(?:lembra|lembre|lembrar|avisa|avise)(?: me)?(?: de que| de| pra| para| que| do| da)?"); return string.IsNullOrEmpty(s) ? null : Talk.Upper(s) + "."; }
        public void Turn(bool on, DateTime now) { On = on; Fails = Wait = 0; if (on) if (Waits) Next = null; else if (Eye != null) Next = Store.Stamp(now.AddSeconds(2)); else Plan(now); }

        // ---- doing
        /// Takes the ones whose time has come and marks the next time of each. One that was missed by hours, with the computer off, is skipped.
        internal static List<Chore> Due(Diary d, DateTime now)
        {
            List<Chore> l = new List<Chore>(); foreach (Chore c in d.Chores) { DateTime at = Store.Time(c.Next); if (!c.On || c.Waits || at > now) continue; bool late = c.Eye == null && c.Wait == 0 && (now - at).TotalHours > (c.Every > 0 && c.Every < 1440 ? 1e6 : 6); c.Plan(now); d.Dirty = true; if (late) { c.Result = Lang.T("Perdida: o computador estava desligado"); continue; } l.Add(c); if (l.Count >= 4) break; } return l;
        }
        public static double Left(Diary d, DateTime now) { double s = -1; foreach (Chore c in d.Chores) if (c.On && !c.Waits) { double x = Math.Max(.2, (Store.Time(c.Next) - now).TotalSeconds); if (s < 0 || x < s) s = x; } return s; }
        /// What came of doing one. Say: to be told; null when there is nothing new.
        public sealed class Outcome { public string Say, Act; public bool Off, Bad; }
        const int Later = 10, Patience = 18;
        /// Does it. busy: a game is open, and whatever needs the screen waits for it to close.
        public Outcome Run(Around a, bool busy)
        {
            Outcome o = new Outcome(); Last = Store.Stamp(a.Now); a.Alone = true; try
            {
                string todo = Text; if (Eye != null) { bool over = false; string got = Waits ? News : Peek(out over); if (over) On = false; Fails = Wait = 0; if (string.IsNullOrEmpty(Then) || got == null) { o.Say = got == null || !Waits ? got : got + "."; if (Waits) Result = o.Say; return o; } todo = Then; } string say = Reminder(todo); if (say == null)
                {
                    Reply r = null; a.Edit(delegate(Diary d) { r = Brain.Answer(todo, d, a); }); if (r.Act != null) { if (busy) { Hold(a.Now, Lang.T("Esperando o jogo fechar")); if (Wait == 1) o.Say = Lang.T("Está na hora de “") + Talk.Lower(todo) + Lang.T("”. Faço quando o jogo fechar."); return o; } o.Act = r.Act; Result = Lang.T("Feita na tela"); Fails = Wait = 0; return o; } if (r.Lost) throw new InvalidOperationException(r.Text);
                    if (r.Change != null && a.Apply != null) a.Apply(r.Change); if (r.Command > 0 && a.Command != null) a.Command(r.Command); say = r.Later == null ? r.Text : r.Later();
                }
                Fails = Wait = 0; bool same = Every > 0 && Every < 1440 && Seen == say; Seen = say; Result = Short(say); if (!same) o.Say = say; return o;
            }
            catch (AiError e) { if (e.Code == 0 || e.Code == -3 || e.Code == 429) { Hold(a.Now, e.Say); return o; } return Broke(o, e.Say); } catch (System.Net.WebException) { Hold(a.Now, Lang.T("Sem internet")); return o; } catch (InvalidOperationException e) { return Broke(o, e.Message); } catch (Exception e) { return Broke(o, Lang.T("Não deu certo (") + e.GetType().Name + ")."); }
        }
        void Hold(DateTime now, string why) { Result = why; if (++Wait > Patience) { Wait = 0; Result = why + Lang.T(". Fica para a próxima"); Plan(now); } else Next = Store.Stamp(now.AddMinutes(Later)); }
        Outcome Broke(Outcome o, string why) { o.Bad = true; Fails++; Result = Short(why); if (Fails >= Trust) { On = false; o.Off = true; o.Say = Lang.T("Pausei a tarefa “") + Talk.Lower(Text) + Lang.T("” depois de ") + Trust + Lang.T(" tentativas: ") + why; } return o; }
        static string Short(string s) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length > 160 ? s.Substring(0, 160).TrimEnd() + "…" : s; }
        /// Puts what happened back in the diary; the user may have changed or erased the task meanwhile.
        public void Settle(Diary d) { Chore c = d.Chores.Find(delegate(Chore x) { return x.Id == Id; }); if (c == null) return; c.Last = Last; c.Result = Result; c.Seen = Seen; c.Fails = Fails; c.Wait = Wait; if (!On) c.On = false; else if (Wait > 0 && c.On) c.Next = Next; d.Dirty = true; }
    }
}
