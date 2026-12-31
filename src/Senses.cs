using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BoxBox
{
    /// The last time it called the user by itself: about what, the words used and the fact behind them.
    public sealed class Called { public string Key { get; set; } public string Time { get; set; } public string Text { get; set; } public string Fact { get; set; } }
    /// What this person does when called about one kind of thing. Until: they said not now; Off: never, by their word or by the switch.
    public sealed class Leaning
    {
        public string Kind { get; set; } public int Took { get; set; } public int Left { get; set; } public int Refused { get; set; } public string Last { get; set; } public string Until { get; set; } public bool Off { get; set; }
        /// How likely it is that they care, from what they did before. Without a past it is an even chance.
        internal double Worth { get { return (Took + 1.0) / (Took + Left + 2.0 * Refused + 2); } }
    }

    /// What is going on in front of the user, and asks for silence.
    public struct Company { public bool Game, Full, Meeting, Call; public bool Quiet { get { return Game || Full || Meeting || Call; } } }

    /// Everything it notices besides the matches and the crashes, always from something measured in this computer or told by the user; and the sense of when to call, which it learns from the answers.
    public static class Senses
    {
        /// Id and name of each kind of reason. The id is the first word of the key of the notice.
        public static readonly string[][] Kinds = { new string[] { "queda", "O computador ou um jogo caiu" }, new string[] { "partida", "Uma partida fora do normal" }, new string[] { "bateria", "A bateria está acabando" }, new string[] { "agenda", "Compromisso da sua agenda chegando" }, new string[] { "prazo", "Combinado que venceu" }, new string[] { "parado", "Estou esperando a sua resposta" }, new string[] { "travado", "Um pedido que ficou pelo caminho" }, new string[] { "aberta", "Uma conversa que ficou aberta" }, new string[] { "tarefa", "Uma tarefa que falhou" }, new string[] { "perdida", "Uma tarefa que passou da hora" }, new string[] { "download", "Um download demorado terminou" }, new string[] { "disco", "O disco está enchendo" }, new string[] { "defeito", "Um disco avisa que pode falhar" }, new string[] { "memoria", "A memória fica quase cheia" }, new string[] { "fundo", "Um programa escondido ocupa o processador" }, new string[] { "reinicio", "O Windows espera reiniciar há dias" }, new string[] { "prova", "O resultado de um teste das quedas" } };
        public static string Kind(string key) { return (key ?? "").Split(' ')[0]; }
        internal static Leaning Of(Diary d, string kind) { return d.Leanings.Find(delegate(Leaning x) { return x.Kind == kind; }); }
        static Leaning Make(Diary d, string kind) { Leaning l = Of(d, kind); if (l == null) d.Leanings.Add(l = new Leaning { Kind = kind }); d.Dirty = true; return l; }
        public static bool On(Diary d, string kind) { Leaning l = Of(d, kind); return l == null || !l.Off; }
        /// By the switch. Turning it on again also forgets the refusals: the person changed their mind.
        public static void Turn(Diary d, string kind, bool on) { Leaning l = Make(d, kind); l.Off = !on; if (on) { l.Until = null; l.Refused = l.Left = 0; } }

        // ---- how often to call at all, whatever the reason
        const int Rest = 2, Deep = 7; // days of peace that take one step back; the most steps it counts
        /// How many calls in a row were let pass or refused, whatever each one was about. It comes back by itself, one step every two days, and an answer cuts it by half.
        internal static int Weary(Diary d, DateTime now) { if (d.Passed <= 0) return 0; DateTime at = Store.Time(d.PassedAt); double days = at == DateTime.MinValue || at > now ? 0 : (now - at).TotalDays; return Math.Max(0, d.Passed - (int)(days / Rest)); }
        static void Tire(Diary d, bool took, DateTime now) { int n = Weary(d, now); d.Passed = took ? n / 2 : Math.Min(Deep, n + 1); d.PassedAt = d.Passed == 0 ? null : Store.Stamp(now); d.Dirty = true; }
        /// The person asked for the usual again.
        internal static void Fresh(Diary d) { d.Passed = 0; d.PassedAt = null; d.Dirty = true; }
        /// Minutes to wait between two calls: each one ignored doubles it, up to three days.
        internal static double Gap(double usual, int weary) { return Math.Min(3 * 1440, usual * Math.Pow(2, Math.Max(0, weary))); }
        /// For the settings, null when it is at its usual pace.
        internal static string Pace(Diary d, DateTime now) { int n = Weary(d, now); if (n == 0) return null; double m = Gap(d.Setup.Spark > 1 ? 15 : 60, n); string t = m < 60 ? m.ToString("0") + " min" : m < 2880 ? (m / 60).ToString("0.#", Lang.Culture) + " h" : (m / 1440).ToString("0.#", Lang.Culture) + Lang.T(" dias"); return (n == 1 ? Lang.T("Um aviso passou sem resposta, então espero pelo menos ") : string.Format(Lang.T("{0} avisos passaram sem resposta, então espero pelo menos "), n)) + t + Lang.T(" entre um e outro. Volto aos poucos, e mais depressa quando você responde."); }

        // ---- what there is to tell
        /// calendar: what the calendar of the user has for the next hours.
        public static List<Nudge> Look(Diary d, List<Event> calendar, Drain battery, List<Fetched> files, DateTime now)
        {
            List<Nudge> l = new List<Nudge>(); if (d.Setup.Spark < 1) return l; string low = battery == null ? null : battery.Say(now); if (low != null) l.Add(new Nudge { Key = "bateria " + Store.Stamp(battery.Since), Rank = 3, Grave = true, Text = low });
            if (calendar != null) foreach (Event e in calendar) // the ones marked here already ring by themselves
            {
                double left = (Store.Time(e.At) - now).TotalMinutes; if (e.Minutes >= 1440 || left <= 1 || left > 30 || d.Events.Exists(delegate(Event x) { return x.At == e.At && x.Title == e.Title; })) continue; l.Add(new Nudge { Key = "agenda " + e.At + e.Title, Rank = 3, Grave = true, Help = new Help(Lang.T("Lembrar na hora"), "ring:" + e.At + ":" + e.Title), Text = Lang.T("Daqui a ") + left.ToString("0") + Lang.T(" minutos: ") + e.Title + (string.IsNullOrEmpty(e.Place) ? "" : ", " + e.Place) + ".", Veil = Lang.T("Daqui a ") + left.ToString("0") + Lang.T(" minutos: um compromisso da sua agenda. Os detalhes estão na conversa.") });
            }
            foreach (Pact p in d.Open) { DateTime due = Store.Time(p.Due); if (due == DateTime.MinValue || !p.Mine || p.Unsure) continue; if (!p.Timed) due = due.Date.AddDays(1); double late = (now - due).TotalHours; if (late < (p.Timed ? 1 : 9) || late > 72) continue; l.Add(new Nudge { Key = "prazo " + p.Time + p.What, Rank = 2, Grave = true, Help = new Help(Lang.T("Já fiz"), "pact:" + p.Time + ":" + p.What), Text = Lang.T("Você ficou de ") + Talk.Lower(p.What.TrimEnd('.')) + Lang.T(", e o prazo passou: ") + Clock.When(Store.Time(p.Due), now) + Lang.T(". Já fez, ou quer outro dia?") }); }
            Stopped(d, now, l); Open(d, now, l); if (files != null) foreach (Fetched f in files) if (f.Minutes >= 3 || d.Setup.Spark > 1) l.Add(new Nudge { Key = "download " + f.Name + Store.Stamp(f.At), Rank = 1, Grave = true, Text = Lang.T("Terminou de baixar: ") + f.Name + ", " + Drawer.Size(f.Bytes) + (f.Sure && f.Minutes >= 3 ? Lang.T(". Levou uns ") + f.Minutes.ToString("0") + Lang.T(" minutos.") : ".") });
            return l;
        }
        /// Something asked for that stopped on the way, and nobody came back to.
        static void Stopped(Diary d, DateTime now, List<Nudge> l)
        {
            Deed best = null; string where = null; List<KeyValuePair<string, Deed>> all = d.Topics.ConvertAll<KeyValuePair<string, Deed>>(delegate(Topic t) { return new KeyValuePair<string, Deed>(t.Id, t.Deed); }); all.Add(new KeyValuePair<string, Deed>(null, d.Deed)); foreach (KeyValuePair<string, Deed> x in all)
            {
                Deed w = x.Value; if (w == null || w.Good || w.Halted || string.IsNullOrEmpty(w.Request) || string.IsNullOrEmpty(w.Stuck) || !string.IsNullOrEmpty(w.Question)) continue; double h = (now - Store.Time(w.Time)).TotalHours; if (h < (w.Cut ? 0 : .5) || h > 12 || best != null && string.CompareOrdinal(w.Time, best.Time) <= 0) continue; best = w; where = x.Key;
            }
            if (best == null || d.Talk.Exists(delegate(Line m) { return m.Mine && string.CompareOrdinal(m.Time, best.Time) > 0 && (where == null || m.Topic == where); })) return; l.Add(new Nudge { Key = "travado " + best.Time, Rank = best.Cut ? 2 : 1, Grave = true, Help = best.Cut && Midst.Replays(best.Request) ? new Help(Lang.T("Ver a conversa"), "page:talk") : new Help(best.Cut ? Lang.T("Continuar") : Lang.T("Tentar de novo"), "say:" + best.Request), Text = Lang.T("O pedido “") + Spot.Short(Deed.First(best.Request), 80) + Lang.T("” ficou pelo caminho: ") + Talk.Lower(Spot.Short(best.Stuck.TrimEnd('.'), 120)) + (best.Cut ? Lang.T(". Continuo de onde parei, sem repetir o que já foi feito?") : Lang.T(". Quer que eu tente de novo?")) });
        }
        /// A question of its own, in the middle of a conversation, that stayed without an answer. What it asked when it called by itself does not count: that would be insisting.
        static void Open(Diary d, DateTime now, List<Nudge> l)
        {
            for (int i = d.Talk.Count - 1; i > 0; i--)
            {
                Line q = d.Talk[i], before = d.Talk[i - 1]; if (q.Mine) return; double h = (now - Store.Time(q.Time)).TotalHours; if (h > 8) return; string s = (q.Text ?? "").Trim(); if (h < .35 || !s.EndsWith("?") || !before.Mine || before.Topic != q.Topic || (Store.Time(q.Time) - Store.Time(before.Time)).TotalMinutes > 10 || d.Called != null && d.Called.Text == q.Text || d.Deed != null && !string.IsNullOrEmpty(d.Deed.Question) && s.Contains(d.Deed.Question)) continue;
                int at = s.LastIndexOfAny(new char[] { '.', '!', '\n' }, Math.Max(0, s.Length - 2)); l.Add(new Nudge { Key = "aberta " + q.Time, Rank = 1, Grave = true, Text = Lang.T("Ficou uma pergunta minha sem resposta: “") + Spot.Short(s.Substring(at + 1).Trim(), 140) + "”" }); return;
            }
        }

        // ---- when to tell
        const int Dawn = 6; // before this hour nothing is started by it, whatever the hours of silence are; what the person marked still rings
        /// The one worth calling for now, null when it is better to stay quiet. Urgent (3) does not wait for its turn, and is the only one that goes through a film, a meeting or a call, without sound. With a game open, or in the small hours, not even that.
        public static Nudge Choose(List<Nudge> all, Diary d, Company scene, DateTime now)
        {
            Habits h = d.Setup; if (h.Spark < 1 || h.Mode == "saver" || h.Asleep(now) || Store.Time(d.Calm) > now || scene.Game || now.Hour < Dawn) return null; HashSet<string> told = new HashSet<string>(); foreach (string s in d.Sparks) { int i = s.LastIndexOf('|'); if (i > 0) told.Add(s.Substring(0, i)); }
            List<Nudge> l = all.FindAll(delegate(Nudge n) { return !told.Contains(n.Key) && Welcome(d, n, now); }); Nudge first = l.Find(delegate(Nudge n) { return n.Rank >= 3; }); if (first != null) return first; if (scene.Quiet) return null; List<Nudge> order = l.FindAll(delegate(Nudge n) { return n.Rank == 2; }); order.AddRange(l.FindAll(delegate(Nudge n) { return n.Rank < 2; })); return Alive.Pick(order, d.Sparks, h, now, Weary(d, now));
        }
        /// Does this person want to be called about it? After being ignored it waits longer each time before trying again.
        internal static bool Welcome(Diary d, Nudge n, DateTime now)
        {
            Leaning x = Of(d, Kind(n.Key)); if (x == null) return true; if (x.Off || Store.Time(x.Until) > now) return false; if (Store.Time(x.Until) > Store.Time(x.Last)) return true; /* the day it promised to come back */ if (n.Rank >= 3 || x.Worth >= (n.Rank == 2 ? .15 : .3)) return true; return (now - Store.Time(x.Last)).TotalDays >= Math.Min(30, 3 * (x.Left + 2 * x.Refused));
        }
        public static void Mark(Diary d, Nudge n, string say, DateTime now) { Alive.Mark(d, n, now); if (say != null) d.Called = new Called { Key = n.Key, Time = Store.Stamp(now), Text = say, Fact = n.Text }; }

        const int Wait = 15; // minutes in which an answer still is about the call
        const string Never = @"\b(?:(?:nao|nunca mais) (?:precisa )?(?:me |mais )*(?:avis|cham|fal|cont|pergunt|incomod)\w*(?: (?:mais|disso|isso|sobre isso|por isso|dessas coisas|disto))+|nunca mais (?:me )?(?:avis|cham|fal|incomod)\w*|par[ae] de (?:me )?(?:avisar|chamar|falar|contar|perguntar|incomodar)(?: (?:disso|isso|sobre isso|por isso|dessas coisas|com isso))?|(?:stop|don t) (?:telling|tell|calling|call|bothering|bother) me(?: .*)?)$", Later = @"^(?:box box )?(?:(?:nao|no) )?(?:agora nao|depois(?: eu vejo| a gente ve)?|mais tarde|outra hora|nao e hora|(?:to|estou|tou) ocupad[oa]|me deixa(?: em paz)?|nao enche|nao quero saber|not now|later|i m busy)(?: (?:nao|obrigad[oa]|valeu|por favor|thanks))?$", No = @"^(?:nao|no|nao precisa|nao quero|deixa(?: pra la| para la| quieto)?|tanto faz|ignora|never mind)(?: (?:nao|obrigad[oa]|valeu|thanks))?$";
        static bool Asks(string kind) { return kind == "parado" || kind == "aberta" || kind == "travado" || kind == "prazo"; }
        static string Flat(string s) { return string.Join(" ", Talk.Words(s).ToArray()); }
        /// 2: never again, 1: not now, 0: neither.
        internal static int Refuses(string kind, string text) { string p = Flat(text); return Regex.IsMatch(p, Never) ? 2 : Regex.IsMatch(p, Later) || !Asks(kind) && Regex.IsMatch(p, No) ? 1 : 0; } // "não" to a question is the answer to it
        const string Calm_ = @"^(?:box box )?(?:(?:fic(?:a|ar)|fique) (?:quiet[oa]|calad[oa]|em silencio)|nao (?:me )?(?:pux(?:a|e) (?:mais )?conversa|cham(?:a|e)|incomod(?:a|e)|avis(?:a|e))(?: (?:mais|nada|de nada))?|silencio|modo silencio|me deix(?:a|e) (?:quiet[oa]|em paz)|(?:be|stay|keep) quiet|do not disturb(?: me)?|don t (?:disturb|call) me) (?:(?:(?:so )?por )?(?<day>hoje)|ate (?<next>amanha)|(?:por|durante|for) (?<n>\d{1,3}|uma|um|duas|dois|tres|quatro|meia|one|two|three|half an?) (?<unit>horas?|minutos?|hours?|minutes?)|(?<day>today)|until (?<next>tomorrow))(?: por favor| please)?$", Back = @"^(?:box box )?(?:(?:ja )?pode (?:voltar a )?(?:puxar conversa|me chamar|me avisar)(?: de novo| agora)?|volta a (?:puxar conversa|me chamar|me avisar)|you can call me again)$";
        /// "fica quieto hoje", "não me chama por duas horas": silence about everything, for a time, and it comes back by itself. What the person marked, like an alarm, still rings.
        static Reply Hush(string text, Diary d, DateTime now)
        {
            string p = Flat(text); if (Store.Time(d.Calm) > now && Regex.IsMatch(p, Back)) { d.Calm = null; d.Dirty = true; return new Reply(Lang.T("Certo, volto a chamar você quando algo pedir atenção.")); } Match m = Regex.Match(p, Calm_); if (!m.Success) return null; DateTime until = now.Date.AddDays(1); if (m.Groups["next"].Success) until = until.AddHours(8); else if (m.Groups["n"].Success) { string w = m.Groups["n"].Value; int n; double much = int.TryParse(w, out n) ? n : Talk.In(w, "duas dois two") ? 2 : Talk.In(w, "tres three") ? 3 : w == "quatro" ? 4 : w == "meia" || w.StartsWith("half") ? .5 : 1; until = now.AddMinutes(m.Groups["unit"].Value.StartsWith("h") ? much * 60 : much); if (until <= now) return null; }
            d.Calm = Store.Stamp(until); d.Called = null; d.Dirty = true; return new Reply(Lang.T("Certo, não chamo você por nada até ") + Clock.When(until, now) + Lang.T(". O que você marcou, como alarme e lembrete, continua tocando."));
        }
        /// What the person says about having been called: not now, never, why. null when it is about anything else.
        public static Reply Answer(string text, Diary d, DateTime now)
        {
            Reply calm = Hush(text, d, now); if (calm != null) return calm; Called c = d.Called; if (c == null || (now - Store.Time(c.Time)).TotalMinutes > Wait || now < Store.Time(c.Time)) return null; string kind = Kind(c.Key), p = Flat(text); if (Regex.IsMatch(p, "^(?:e )?(?:por ?que|pq) (?:(?:voce|vc|tu) )?(?:me )?(?:(?:ta|esta) )?(?:chamou|avisou|avisando|falou isso|falando isso|disse isso|contando isso)$|^why (?:did you|are you) (?:call|tell|telling|calling)(?: me)?(?: that| this)?$")) return new Reply(Lang.T("Porque foi isto que eu medi ou você me contou: ") + c.Fact);
            int no = Refuses(kind, text); if (no == 0) return null; Tire(d, false, now); Leaning l = Make(d, kind); l.Last = Store.Stamp(now); d.Called = null; if (no == 2) { l.Off = true; return new Reply(Lang.T("Combinado, não chamo mais você por isso. Dá para ligar de novo em Ajustes, Voz e IA.")); }
            DateTime until = Hold(l, now); return new Reply(Lang.T("Certo. Sobre isso, fico quieto até ") + until.ToString("d", Lang.Culture) + ".");
        }
        static DateTime Hold(Leaning l, DateTime now) { l.Refused++; DateTime until = now.AddDays(Math.Min(30, Math.Pow(2, Math.Min(5, l.Refused - 1)))); l.Until = Store.Stamp(until); return until; }
        /// The button of the notice: the help was taken, or "not now", which counts as the same words said aloud. What cannot wait is not put off for days because of one refusal.
        public static void Pressed(Diary d, Nudge n, bool took, DateTime now) { string kind = Kind(n.Key); Leaning l = Make(d, kind); l.Last = Store.Stamp(now); if (took) { l.Took++; l.Refused = Math.Max(0, l.Refused - 1); } else if (n.Rank < 3) Hold(l, now); if (took || n.Rank < 3) Tire(d, took, now); if (d.Called != null && d.Called.Key == n.Key) d.Called = null; d.Dirty = true; }
        /// Looks back at the last call: did they answer it, or let it pass? Called with the user at the computer.
        public static bool Learn(Diary d, DateTime now)
        {
            Called c = d.Called; if (c == null) return false; DateTime at = Store.Time(c.Time); double passed = (now - at).TotalMinutes; bool took = false; foreach (Line m in d.Talk) { if (!m.Mine) continue; double after = (Store.Time(m.Time) - at).TotalMinutes; if (after < 0 || after > Wait) continue; if (after <= 3 || Recall.Alike(m.Text, c.Fact) > 0) { took = true; break; } }
            if (!took && passed < Wait) return false; if (!took && passed > 60) { d.Called = null; d.Dirty = true; return true; } /* nobody was here to see it: that says nothing about them */ Leaning l = Make(d, Kind(c.Key)); l.Last = c.Time; if (took) { l.Took++; l.Refused = Math.Max(0, l.Refused - 1); } else l.Left++; if (took || c.Key != null && !Regex.IsMatch(Kind(c.Key), "^(?:bateria|agenda)$")) Tire(d, took, now); /* who plugs the computer in without a word did answer */ if (l.Took + l.Left > 40) { l.Took = l.Took / 2; l.Left /= 2; } /* what was long ago counts less */ d.Called = null; return true;
        }
        /// For the settings: how it has been with this kind.
        public static string Tell(Diary d, string kind, DateTime now)
        {
            Leaning l = Of(d, kind); if (l == null) return null; if (l.Off) return null; DateTime until = Store.Time(l.Until); if (until > now) return Lang.T("Você pediu para deixar para depois. Volto em ") + until.ToString("d", Lang.Culture) + "."; int all = l.Took + l.Left; return all == 0 ? null : Lang.T("Você respondeu ") + l.Took + Lang.T(" de ") + all + (l.Worth < .3 ? Lang.T(". Por isso chamo cada vez menos.") : ".");
        }

        // ---- what is in front of the user
        [DllImport("shell32")] static extern int SHQueryUserNotificationState(out int state);
        /// Windows itself says when something fills the screen or a presentation is on.
        /// Watching something or talking to somebody: here, even without touching the mouse.
        internal static bool Present { get { return Filled || Talking(); } }
        internal static bool Filled { get { int s; return SHQueryUserNotificationState(out s) == 0 && (s == 2 || s == 3 || s == 4); } }
        public static Company Now(bool game, bool meeting) { Company s = new Company(); s.Game = game; s.Meeting = meeting; s.Full = Filled; s.Call = Talking(); return s; }
        /// Another program is using the microphone: a call, or a recording. Windows writes down when each one began and stopped; only that is read, never the sound.
        internal static bool Talking()
        {
            try
            {
                const string at = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(at)) { if (k == null) return false; foreach (string n in k.GetSubKeyNames()) if (n != "NonPackaged") using (RegistryKey x = k.OpenSubKey(n)) if (Using(x)) return true; }
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(at + @"\NonPackaged")) if (k != null) foreach (string n in k.GetSubKeyNames()) using (RegistryKey x = k.OpenSubKey(n)) { if (!Using(x)) continue; string file = Path.GetFileNameWithoutExtension(n.Substring(n.LastIndexOf('#') + 1)); if (file.Equals("BoxBox", StringComparison.OrdinalIgnoreCase)) continue; Process[] p = Process.GetProcessesByName(file); foreach (Process y in p) y.Dispose(); if (p.Length > 0) return true; } /* one that crashed stays written as if it were still using it */
            }
            catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return false;
        }
        static bool Using(RegistryKey k) { if (k == null) return false; object a = k.GetValue("LastUsedTimeStart"), b = k.GetValue("LastUsedTimeStop"); return a is long && b is long && (long)a > 0 && (long)b == 0; }
    }

    /// How fast the battery is going, measured while it goes.
    public sealed class Drain
    {
        readonly List<KeyValuePair<DateTime, int>> seen = new List<KeyValuePair<DateTime, int>>(); public DateTime Since; int now = -1;
        /// percent: -1 when there is no battery.
        public void Add(DateTime t, int percent, bool plugged) { if (plugged || percent < 0) { seen.Clear(); now = -1; return; } if (seen.Count > 0 && ((t - seen[seen.Count - 1].Key).TotalMinutes > 15 || percent > now)) seen.Clear(); /* it slept, or was charged in between */ if (seen.Count == 0) Since = t; now = percent; seen.Add(new KeyValuePair<DateTime, int>(t, percent)); seen.RemoveAll(delegate(KeyValuePair<DateTime, int> x) { return (t - x.Key).TotalMinutes > 30; }); }
        /// Minutes left at the pace of the last half hour; -1 while there is not enough to tell.
        public double Left { get { if (seen.Count < 2) return -1; double m = (seen[seen.Count - 1].Key - seen[0].Key).TotalMinutes; int gone = seen[0].Value - now; return m < 8 || gone < 2 ? -1 : now * m / gone; } }
        internal string Say(DateTime t)
        {
            if (now < 0) return null; double left = Left; if (left >= 0 && left <= 30) return (Chassis.Now.Backup ? Lang.T("No-break em ") : Lang.T("Bateria em ")) + now + Lang.T("%. No ritmo dos últimos ") + (seen[seen.Count - 1].Key - seen[0].Key).TotalMinutes.ToString("0") + Lang.T(" minutos, acaba em uns ") + left.ToString("0") + Lang.T(" minutos."); return left < 0 && now <= 10 ? Chassis.Now.Backup ? Lang.T("No-break em ") + now + Lang.T("%, e sem luz. Salve o que estiver aberto.") : Lang.T("Bateria em ") + now + Lang.T("%, e fora da tomada.") : null;
        }
    }

    public sealed class Fetched { public string Name; public DateTime At; public long Bytes; public double Minutes; public bool Sure; } // Sure: it was looked at often enough for the time to be right
    /// Notices downloads that end, by the unfinished files that browsers leave in the Downloads folder meanwhile. Only names and sizes are looked at.
    public sealed class Fetches
    {
        static readonly string[] Half = { ".crdownload", ".part", ".partial", ".opdownload", ".download" }; readonly Dictionary<string, DateTime> open = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); HashSet<string> had; DateTime last;
        public List<Fetched> Look(string folder, DateTime now)
        {
            List<Fetched> l = new List<Fetched>(); FileInfo[] all; try { DirectoryInfo d = new DirectoryInfo(folder); if (!d.Exists) return l; all = d.GetFiles(); } catch (IOException) { return l; } catch (UnauthorizedAccessException) { return l; } catch (ArgumentException) { return l; }
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); List<string> gone = new List<string>(open.Keys); List<FileInfo> fresh = new List<FileInfo>(); foreach (FileInfo f in all) { if (Array.Exists(Half, delegate(string e) { return f.Name.EndsWith(e, StringComparison.OrdinalIgnoreCase); })) { gone.Remove(f.Name); if (!open.ContainsKey(f.Name)) open[f.Name] = now; continue; } names.Add(f.Name); if (had != null && !had.Contains(f.Name)) fresh.Add(f); }
            foreach (string g in gone)
            {
                DateTime began = open[g]; open.Remove(g); string whole = Path.GetFileNameWithoutExtension(g); FileInfo to = Array.Find(all, delegate(FileInfo f) { return f.Name.Equals(whole, StringComparison.OrdinalIgnoreCase); }); if (to == null && fresh.Count == 1 && gone.Count == 1) to = fresh[0]; if (to == null) continue; /* given up, or impossible to tell which one it was */ long size; try { size = to.Length; } catch (IOException) { continue; } if (size == 0) continue; l.Add(new Fetched { Name = to.Name, At = now, Bytes = size, Minutes = (now - began).TotalMinutes, Sure = (now - last).TotalMinutes < 5 });
            }
            had = names; last = now; return l;
        }
    }
}
