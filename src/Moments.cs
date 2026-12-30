using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BoxBox
{
    /// A place the person gave a name to. Marks: a print of the router of each network that is there; the address itself is not kept, and nothing asks the internet where this is.
    public sealed class Site { public string Name { get; set; } public List<string> Marks { get; set; } public Site() { Marks = new List<string>(); } }

    /// What can be waited for besides an hour, a file and a program: arriving at a place, coming back to the computer, a game that opens or closes, the power and the battery.
    /// "quando eu chegar em casa me lembra de tirar o lixo", "me avisa quando a bateria chegar a 20%". Once, unless the person says always.
    static class Moments
    {
        const string When = "(?:quando|sempre que|toda vez que|assim que|logo que|na hora que|se)", Places = "casa|trabalho|escritorio|empresa|firma|loja|faculdade|escola|curso|oficina|consultorio", Pc = "(?:pc|computador|note|notebook)";
        const string Arrive = @"(?:eu )?(?:chegar|voltar|estiver|tiver)(?: de volta)? (?:em|no|na|pra|para|para o|para a|pro|ao|a) (?:minha |meu )?(?<place>" + Places + @")", Back = @"(?:eu )?(?:(?:voltar|sentar|retornar|mexer)(?: (?:aqui|(?:pro|para o|ao|no|do) " + Pc + @"))?|ligar (?:o |meu |esse |este )?" + Pc + ")", Closed = @"(?:(?:eu )?(?:fechar|sair d|parar d|terminar d|acabar d|terminar|acabar)(?:o |e |esse |este |essa )?(?: ?(?:o |esse |este |a |essa )?(?:jogo|partida|jogar))|(?:o jogo|a partida) (?:fechar|acabar|terminar))",
            Opened = @"(?:(?:eu )?(?:abrir (?:um |o )?jogo|comecar a jogar|for jogar)|(?:o|um) jogo abrir)", Low = @"(?:a )?bateria (?:chegar|cair|baixar|descer|estiver|ficar|bater)(?: (?:a|em|para|pra|com|abaixo de|menor que|nos))* (?<n>\d{1,2})(?: ?%| por cento)?", Full = @"(?:(?:a )?bateria (?:encher|carregar|estiver cheia|terminar de carregar|acabar de carregar)|(?:o )?" + Pc + " (?:terminar|acabar) de carregar)", Out = @"(?:(?:eu )?tirar (?:o " + Pc + " )?da tomada|(?:faltar|acabar|cair) (?:a )?(?:luz|energia))", In = @"(?:(?:eu )?(?:ligar|colocar|por|botar) (?:o " + Pc + @" )?na tomada|(?:a )?(?:luz|energia) voltar|voltar a (?:luz|energia))",
            Any = "(?:(?<at>" + Arrive + ")|(?<out>" + Out + ")|(?<in>" + In + ")|(?<shut>" + Closed + ")|(?<open>" + Opened + ")|(?<low>" + Low + ")|(?<full>" + Full + ")|(?<back>" + Back + "))";
        static readonly Regex First = new Regex("^" + When + " " + Any + @"(?:\s*,\s*|\s+)(?:e |entao )?(?<then>.{4,})$"), Last = new Regex(@"^(?<then>.{4,}?)\s*,?\s+" + When + " " + Any + "$");
        internal static bool Is(string eye) { return eye != null && Regex.IsMatch(eye, @"^(?:place|back|game|power|task)\|"); }
        internal static bool Always(string text) { return Regex.IsMatch(Talk.Plain(text ?? ""), @"\b(?:sempre que|toda vez que)\b"); }
        /// eye and what to do then, "" to only tell. null when it is about something else.
        internal static string Eye(string text, out string then)
        {
            then = ""; string t = Regex.Replace(text ?? "", @"\s+", " ").Trim(), p; if (t.EndsWith("?") || t.Length > 300) return null; t = t.TrimEnd('.', '!'); p = Talk.Plain(t); if (p.Length != t.Length) return null; Match m = First.Match(p); if (!m.Success) m = Last.Match(p); if (!m.Success) return null;
            then = t.Substring(m.Groups["then"].Index, m.Groups["then"].Length).Trim(' ', ','); then = Regex.Replace(then, @"^(?:[eE]|[eE]nt[aã]o) ", ""); if (Regex.IsMatch(Talk.Plain(then), @"^(?:d[aeo]s?|n[ao]s?|pr[ao]|para|com|em|ate|pelo|pela)\b")) return null; /* "quando eu voltar do mercado": it was only the beginning of another thing */ if (Regex.IsMatch(Talk.Plain(then), "^(?:e )?(?:me )?(?:avisa|avise|fala|fale|diz|diga|chama|chame)(?: me)?$|^(?:let me know|notify me|alert me|tell me|warn me)$")) then = "";
            if (m.Groups["at"].Success) return "place|" + m.Groups["place"].Value; if (m.Groups["out"].Success) return "power|off"; if (m.Groups["in"].Success) return "power|on"; if (m.Groups["shut"].Success) return "game|close"; if (m.Groups["open"].Success) return "game|open"; if (m.Groups["full"].Success) return "power|full"; if (m.Groups["low"].Success) { int n = int.Parse(m.Groups["n"].Value); return n < 1 ? null : "power|" + n; } return "back|";
        }
        static readonly Regex Next_ = new Regex(@"^(?:quando|sempre que|toda vez que|assim que|logo que|depois que) (?:a |minha |a minha )?(?:tarefa|rotina) (?:d[aeo]s? |que |de que )?(?<name>.+?) (?:terminar|acabar|rodar|for feita|ficar pronta|estiver pronta)(?:\s*,\s*|\s+)(?:e |entao )?(?<then>.{4,})$");
        /// "quando a tarefa do tempo terminar, me lembra de levar o guarda-chuva": one task after the other. It always points to one that already exists, so there is no way to make a circle. no: why it cannot be.
        internal static string Next(string text, Diary d, out string then, out string no)
        {
            then = ""; no = null; string t = Regex.Replace(text ?? "", @"\s+", " ").Trim().TrimEnd('.', '!'), p = Talk.Plain(t); if (t.EndsWith("?") || t.Length > 300 || p.Length != t.Length) return null; Match m = Next_.Match(p); if (!m.Success) return null; then = t.Substring(m.Groups["then"].Index, m.Groups["then"].Length).Trim(' ', ','); Chore c = Chore.Same(d, t.Substring(m.Groups["name"].Index, m.Groups["name"].Length));
            if (c == null) no = Lang.T("Não tenho essa tarefa. Veja as que existem em Agente, Tarefas."); else if (c.Eye != null && !c.Waits) no = Lang.T("Essa tarefa só fica de olho em algo, e não termina. Escolha outra."); else if (Reflex.Plan(c.Text) != null || c.Result == Lang.T("Feita na tela")) no = Lang.T("Essa tarefa é feita na tela, e ali eu ainda não sei dizer a hora em que ela terminou. Escolha outra."); return c == null ? "task||" : "task|" + c.Id + "|" + c.Text.Replace('|', ' ');
        }
        /// The same, as the person reads it.
        internal static string Say(string eye)
        {
            string[] p = eye.Split('|'); switch (p[0]) { case "place": return Lang.T("quando você chegar: ") + Spell(p[1]); case "back": return Lang.T("quando você voltar ao computador"); case "task": return Lang.T("quando terminar a tarefa “") + p[2] + "”"; case "game": return p[1] == "open" ? Lang.T("quando um jogo abrir") : Lang.T("quando o jogo fechar"); default: return p[1] == "off" ? Lang.T("quando sair da tomada") : p[1] == "on" ? Lang.T("quando voltar para a tomada") : p[1] == "full" ? Lang.T("quando a bateria encher") : Lang.T("quando a bateria chegar a ") + p[1] + "%"; }
        }

        // ---- places
        /// "estou em casa", "aqui é o meu trabalho": the name of where the computer is now. null when it is about something else.
        internal static string Named(string text) { Match m = Regex.Match(Talk.Plain(text ?? "").Trim().TrimEnd('.', '!'), "^(?:(?:eu )?(?:ja )?(?:to|tou|estou|cheguei) (?:aqui )?(?:em|no|na) (?:minha |meu )?|(?:aqui|esta rede|essa rede|este lugar|esse lugar) (?:e|eh) (?:a |o )?(?:minha |meu )?)(" + Places + ")$"); return m.Success ? m.Groups[1].Value : null; }
        internal static Site Of(Diary d, string name) { return d.Sites.Find(delegate(Site s) { return s.Name == name; }); }
        /// A network belongs to one place only, and the last word of the person is the one that counts.
        internal static bool Learn(Diary d, string name, string mark) { if (string.IsNullOrEmpty(mark)) return false; Site s = Of(d, name); if (s != null && s.Marks.Contains(mark)) return false; foreach (Site x in d.Sites) x.Marks.Remove(mark); d.Sites.RemoveAll(delegate(Site x) { return x.Marks.Count == 0 && x.Name != name; }); if (s == null) d.Sites.Add(s = new Site { Name = name }); s.Marks.Add(mark); if (s.Marks.Count > 6) s.Marks.RemoveAt(0); d.Dirty = true; return true; }
        static readonly object gate = new object(); static string seen; static int seenAt; static bool looked;
        /// The print of the network of now, null when there is none. Replaced by the tests.
        internal static Func<string> Here = delegate
        {
            lock (gate)
            {
                int now = Environment.TickCount; if (looked && unchecked(now - seenAt) < 20000) return seen; string mark = null; try { Subnet s = Subnet.Now(); byte[] mac = s == null || s.Gate == null ? null : new Air(s.Mine).Mac(s.Gate); mark = mac == null ? null : Print(mac); } catch (System.Net.NetworkInformation.NetworkInformationException) { } catch (System.Net.Sockets.SocketException) { } seen = mark; seenAt = now; looked = true; return seen;
            }
        };
        internal static string Print(byte[] mac) { using (SHA256 h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.ASCII.GetBytes("boxbox lugar " + BitConverter.ToString(mac))), 0, 12); }

        // ---- talking about it
        internal static Reply Answer(string text, Diary d, Around a)
        {
            if (a.Alone) return null; Reply r = Marks(text, d, a); if (r != null) return r; if (Lang.En) text = English.Turn(text) ?? text; string name = Named(text); if (name == null || a.Away) return null; /* said from the phone, it is the phone that is there */
            bool asked = d.Chores.Exists(delegate(Chore c) { return c.On && c.Eye == "place|" + name; }); if (!asked && !Regex.IsMatch(Talk.Plain(text).Trim(), "^(?:esta|essa) rede ")) return null; /* "I am home" is only something said, unless a task waits for that place */
            string mark = Here(); if (mark == null) return new Reply(Lang.T("Não achei a rede deste lugar. Ligue o Wi-Fi ou o cabo e diga de novo.")); if (!Learn(d, name, mark)) return new Reply(Lang.T("Este lugar eu já conheço: ") + Spell(name) + "."); r = new Reply(Lang.T("Anotei este lugar pela rede: ") + Spell(name) + Lang.T(". Daqui em diante percebo quando o computador chega aqui.")); r.Page = "tasks"; return r;
        }
        /// The task itself, marked. null when the sentence is not about one of these, or only tells something, like "quando eu chegar em casa eu ligo".
        static Reply Marks(string text, Diary d, Around a)
        {
            string pt = Lang.En ? English.Turn(text) ?? text : text, then, eye = Eye(pt, out then), no; if (eye == null) { eye = Next(pt, d, out then, out no); if (no != null) return new Reply(no); } if (eye == null || then != "" && !Chore.Asks(then, " " + Talk.Plain(then) + " ")) return null; if (then != "" && Chore.Reminder(then) == null && !Chore.Can(then, d, a, out no)) return new Reply(no ?? Lang.T("Ainda não sei fazer “") + then + Lang.T("” sem uma inteligência artificial. Escolha uma em Ajustes, Voz e IA, e eu agendo."));
            if (eye.StartsWith("power|") && Power().Key < 0) return new Reply(Lang.T("Este computador não tem bateria, então isso nunca aconteceria."));
            Chore c = new Chore { Text = Talk.Upper(text.Trim().TrimEnd('.')), Eye = eye, Then = then, One = !Always(pt) }; string bad = Chore.Add(d, c); if (bad != null) return new Reply(bad); Reply r = new Reply(Agreed(c, d)); r.Page = "tasks"; return r;
        }
        /// A place, written the way it is read.
        internal static string Spell(string name) { switch (name) { case "casa": return Lang.T("casa"); case "trabalho": return Lang.T("trabalho"); case "escritorio": return Lang.T("escritório"); case "empresa": return Lang.T("empresa"); case "firma": return Lang.T("firma"); case "loja": return Lang.T("loja"); case "faculdade": return Lang.T("faculdade"); case "escola": return Lang.T("escola"); case "curso": return Lang.T("curso"); case "oficina": return Lang.T("oficina"); case "consultorio": return Lang.T("consultório"); default: return name; } }
        /// Percent of the battery, -1 without one; and whether it is on the cable. Replaced by the tests.
        internal static Func<KeyValuePair<int, bool>> Power = delegate { PowerStatus p = SystemInformation.PowerStatus; return new KeyValuePair<int, bool>(p.BatteryLifePercent > 1 || (p.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 ? -1 : (int)Math.Round(p.BatteryLifePercent * 100), p.PowerLineStatus != PowerLineStatus.Offline); };
        /// When the person came into Windows: whoever is here after that has come back, even if this program was only updated in between. MinValue when it is not known.
        internal static DateTime Entered()
        {
            DateTime first = DateTime.MinValue; int mine; using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess()) mine = me.SessionId; foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("explorer")) using (p) try { if (p.SessionId == mine && (first == DateTime.MinValue || p.StartTime < first)) first = p.StartTime; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } return first;
        }
        /// What is told when it is marked. A place that has no network yet asks for it once.
        internal static string Agreed(Chore c, Diary d)
        {
            string what = string.IsNullOrEmpty(c.Then) ? Lang.T("aviso você") : Chore.Reminder(c.Then) != null ? Lang.T("lembro você: ") + Talk.Lower(Chore.Reminder(c.Then).TrimEnd('.')) : Lang.T("eu faço: ") + Talk.Lower(c.Then), s = Lang.T("Combinado. ") + Talk.Upper(c.When) + ", " + what + "." + (c.One ? Lang.T(" Uma vez só.") : ""); if (!c.Eye.StartsWith("place|")) return s; Site at = Of(d, c.Eye.Substring(6)); if (at == null || at.Marks.Count == 0) return s + Lang.T(" Ainda não conheço a rede desse lugar: quando estiver lá, diga uma vez, por exemplo, “estou em casa”."); string here = Here(); if (here != null && at.Marks.Contains(here)) s += Lang.T(" O computador já está lá agora, então vale para a próxima vez que ele sair e voltar. Se ele não sai daí, prefira “quando eu voltar ao computador”."); return s;
        }
    }

    /// The part of the guard that knows how the computer was, for what has to change to count.
    sealed partial class Watchman
    {
        internal Func<bool> Game = delegate { return false; }; internal Func<double> Idle = Sensors.IdleSeconds; internal Func<string> Here = delegate { return Moments.Here(); }; internal volatile List<Site> Sites = new List<Site>(); internal volatile List<Chore> Others = new List<Chore>(); internal Func<DateTime> Entered = Moments.Entered; internal Func<KeyValuePair<int, bool>> Power = delegate { return Moments.Power(); };
        const int Left = 300, Near = 20; // seconds: away for this long, and back
        /// Forgets the ones that are no longer waiting: turned on again days later, one of them must not believe that something has just changed.
        internal void Keep(List<Chore> l) { foreach (string k in new List<string>(was.Keys)) if (!l.Exists(delegate(Chore c) { return k == c.Id + c.Eye; })) was.Remove(k); }
        /// What just happened for this task, or null. What it has to remember through a restart goes in Seen; while the program is open, what it remembers here is what counts, because the diary may be a step behind.
        public string Look(Chore c, DateTime now)
        {
            if (!Moments.Is(c.Eye)) return Look(c.Id, c.Eye, now.ToUniversalTime()); string[] p = c.Eye.Split('|'); string key = c.Id + c.Eye; object old; bool known = was.TryGetValue(key, out old), on;
            if (p[0] == "place")
            {
                string here = Here() ?? ""; Site s = Sites.Find(delegate(Site x) { return x.Name == p[1]; }); bool there = here != "" && s != null && s.Marks.Contains(here); if (known) c.Seen = (string)old; string past = c.Seen; if (here == "") { if (past != null) was[key] = past; return null; } /* a network that drops for a moment is not leaving */ was[key] = c.Seen = there ? "there" : "away"; if (!there || past != "away") return null; return Lang.T("Você chegou: ") + Moments.Spell(p[1]);
            }
            if (p[0] == "task")
            {
                Chore x = Others.Find(delegate(Chore y) { return y.Id == p[1]; }); if (x == null) return null; if (known) c.Seen = (string)old; else if (c.Seen == null) c.Seen = x.Last ?? ""; bool ended = x.Began == null && (x.Last ?? "") != c.Seen; if (ended) c.Seen = x.Last ?? ""; was[key] = c.Seen; return !ended || x.Fails > 0 || x.Wait > 0 || x.Missed != null || x.Result == Lang.T("Feita na tela") ? null : Lang.T("Terminou a tarefa “") + x.Text + "”";
            }
            if (p[0] == "back")
            {
                double idle = Idle(); if (!known) old = c.Seen != null && Store.Time(c.Seen) < Entered(); /* it was marked before they came into Windows: whoever is here has come back */ if (c.Seen == null) c.Seen = Store.Stamp(now); bool gone = (bool)old; if (idle >= Left && !Game()) gone = true; /* a game played on a gamepad leaves the mouse still */ if (gone && idle < Near) { was[key] = false; c.Seen = Store.Stamp(now); return Lang.T("Você voltou ao computador"); } was[key] = gone; return null;
            }
            if (p[0] == "game") { on = Game(); was[key] = on; return !known || (bool)old == on || on != (p[1] == "open") ? null : on ? Lang.T("O jogo abriu") : Lang.T("O jogo fechou"); }
            KeyValuePair<int, bool> now_ = Power(); int n; if (p[1] == "off" || p[1] == "on") { on = now_.Value; was[key] = on; return !known || (bool)old == on || on != (p[1] == "on") ? null : on ? Lang.T("O computador voltou para a tomada") : Lang.T("O computador saiu da tomada"); }
            if (now_.Key < 0) return null; bool full = p[1] == "full"; on = full ? now_.Value && now_.Key >= 100 : int.TryParse(p[1], out n) && !now_.Value && now_.Key <= n; bool then = known ? (bool)old : c.Seen == "yes" || full && c.Seen == null; was[key] = on; string mark = on ? "yes" : "no"; if (c.Seen != mark) c.Seen = mark; return !on || then ? null : full ? Lang.T("A bateria encheu") : Lang.T("Bateria em ") + now_.Key + "%";
        }
    }
}
