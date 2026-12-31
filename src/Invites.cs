using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// A game somebody played in the last two weeks, by the public profile. Ever: hours since the first day; 0 when it was only seen from here.
    public sealed class Taste { public string App, Name; public double Recent, Ever; }

    /// At what time each friend is usually there, and in which games they were seen. It only holds numbers of accounts and hours, never a name, and it is closed on the disk.
    public sealed class Meets
    {
        public sealed class One { public int[] On { get; set; } public string At { get; set; } public Dictionary<string, string> Games { get; set; } public One() { On = new int[24]; Games = new Dictionary<string, string>(); } }
        public const string Name = "amigos-horas.json"; const int Most = 500, Few = 3; static readonly object gate = new object();
        public string Account { get; set; } public string At { get; set; } public int[] Looks { get; set; } public Dictionary<string, One> All { get; set; } public Meets() { Looks = new int[24]; All = new Dictionary<string, One>(); }
        public static Meets Load(string folder)
        {
            try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) { Meets m = Ai.Js().Deserialize<Meets>(Crypt.Text(f)); if (m != null && m.Looks != null && m.Looks.Length == 24 && m.All != null) return m; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Meets();
        }
        /// One look at the list. Many looks in the same hour are one, or an evening with the page open would weigh as a month.
        internal void Seen(Pals p, DateTime now)
        {
            if (Account != p.Account) { Account = p.Account; At = null; Looks = new int[24]; All = new Dictionary<string, One>(); } string stamp = now.ToString("yyyy-MM-dd HH"), day = now.ToString("yyyy-MM-dd"); if (At != stamp) { At = stamp; Looks[now.Hour]++; }
            foreach (Pals.One x in p.List) { One o; if (x.State == "off") continue; if (!All.TryGetValue(x.Id, out o) || o == null || o.On == null || o.On.Length != 24) { if (All.Count >= Most) continue; All[x.Id] = o = new One(); } if (o.At != stamp) { o.At = stamp; o.On[now.Hour]++; } if (x.Game != null && (o.Games.Count < 12 || o.Games.ContainsKey(x.Game))) o.Games[x.Game] = day; }
        }
        public static Meets Note(string folder, Pals p, DateTime now) { lock (gate) { Meets m = Load(folder); m.Seen(p, now); try { Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(m)); } catch (IOException) { } catch (UnauthorizedAccessException) { } return m; } }
        public static void Forget(string folder) { lock (gate) try { File.Delete(Path.Combine(folder, Name)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// The hour in which this one was there most of the times somebody looked: hour, times seen, times looked. null while it was not looked at enough, which is not the same as never being there.
        internal int[] Usual(string id)
        {
            One o; if (!All.TryGetValue(id, out o) || o == null || o.On == null || o.On.Length != 24) return null; int best = -1; double rate = 0; for (int h = 0; h < 24; h++) { if (Looks[h] < Few || o.On[h] < Few) continue; double r = Math.Min(1, o.On[h] / (double)Looks[h]); if (r >= .5 && r > rate + .001) { rate = r; best = h; } } return best < 0 ? null : new int[] { best, Math.Min(o.On[best], Looks[best]), Looks[best] };
        }
        /// Once an hour, with no game open: without it the hours would only be learned with the page open.
        internal static void Look(string folder, DateTime now, bool game) { string who = Pals.Chosen(folder), why; if (who == null || !Unasked.May(folder, "amigos-horas", 1, now, game)) return; Pals p = Pals.Fresh(who, Gifts.Ask, now, out why); if (p == null) return; Note(folder, p, now); Unasked.Got(folder, "amigos-horas", null, now); }
    }

    /// What Steam's own files say of a game: whether it is played alone, with others, or both, what kind it is and what it is like.
    public sealed class Trait { public bool Alone, Many; public readonly List<string> Kinds = new List<string>(), Tags = new List<string>(); public int Liked; }

    public static class Invites
    {
        // ---- what the friend plays
        /// null: a closed profile, or something else in its place. Empty: it is open, and tells of no game in two weeks.
        internal static List<Taste> Recent(string xml)
        {
            if (xml == null || !xml.Contains("<steamID64>") || !xml.Contains("<privacyState>public</privacyState>")) return null; List<Taste> l = new List<Taste>(); foreach (Match m in Regex.Matches(xml, "<mostPlayedGame>(.*?)</mostPlayedGame>", RegexOptions.Singleline))
            {
                Func<string, string> of = delegate(string tag) { Match x = Regex.Match(m.Groups[1].Value, "<" + tag + @">\s*(?:<!\[CDATA\[(.*?)\]\]>|([^<]*))\s*</" + tag + ">", RegexOptions.Singleline); return (x.Groups[1].Value + x.Groups[2].Value).Trim(); }; Func<string, double> hours = delegate(string tag) { double v; return double.TryParse(of(tag).Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v > 0 && v < 1e6 ? v : 0; };
                string name = Library.Clean(of("gameName")); Match app = Regex.Match(of("gameLink"), @"/app/(\d{1,10})"); if (name == "" || name.Length > 120) continue; l.Add(new Taste { Name = name, App = app.Success ? app.Groups[1].Value : null, Recent = hours("hoursPlayed"), Ever = hours("hoursOnRecord") });
            } l.Sort(delegate(Taste a, Taste b) { return b.Recent.CompareTo(a.Recent); }); return l;
        }

        // ---- one invitation
        /// Who, which game, and what is known on both sides. Key: the game in the library here, null when it is not there. Hour: -1 when it is not known.
        internal sealed class Call { public Pals.One Who; public string Key, Game, App; public Taste His; public int Minutes; public DateTime Last; public int Hour = -1, Seen, Looked, Kind; public bool Alone, Asked; public string Text; }
        internal const int Both = 0, He = 1, Me = 2, Back = 3, New = 4, Story = 5, Only = 6, Mine = 7, Bare = 8, Wish = 9;
        /// Which of the two sides is the reason to call. Only what was read decides.
        internal static int Kind_(Call c, DateTime now)
        {
            if (c.Game == null) return Bare; if (c.His == null) return c.Asked ? Wish : Mine; if (c.Key == null) return Only; if (c.Alone) return Story; if (c.Minutes <= 0) return New; if (c.Last > DateTime.MinValue && (now - c.Last).TotalDays > 14) return Back; if (c.His.Ever >= 20 && c.His.Ever * 60 >= c.Minutes * 3.0) return He; if (c.His.Ever > 0 && c.Minutes >= 600 && c.Minutes >= c.His.Ever * 180) return Me; return Both;
        }
        static string H_(double hours) { return Math.Max(1, Math.Round(hours)).ToString("#,##0", Lang.Culture) + " h"; }
        internal static string Ago(DateTime at, DateTime now) { int d = Math.Max(1, (int)(now - at).TotalDays); return d < 14 ? d + (d == 1 ? Lang.T(" dia") : Lang.T(" dias")) : d < 60 ? d / 7 + Lang.T(" semanas") : d < 730 ? d / 30 + Lang.T(" meses") : d / 365 + Lang.T(" anos"); }
        /// The words. turn: how many of the same kind already came before, so that no two friends get the same sentence.
        internal static string Say(Call c, int turn, DateTime now)
        {
            string[] all; bool hot = c.His != null && c.His.Recent >= 5; switch (c.Kind)
            {
                case Both: all = new string[] { Lang.T("{0}, nós dois estamos em {1} esses dias. Bora junto {3}?"), Lang.T("{0}, vi que você também está em {1}. Fecha uma comigo {3}?"), Lang.T("{0}, chega de {1} cada um por si. Dupla {3}?") }; break;
                case He: all = new string[] { Lang.T("{0}, você tem {2} de {1} e eu só {4}. Me carrega {3}?"), Lang.T("{0}, com {2} de {1} nas costas, me ensina {3}?"), Lang.T("{0}, preciso de alguém bom em {1}, e as suas {2} dizem tudo. Topa {3}?") }; break;
                case Me: all = new string[] { Lang.T("{0}, já passei de {4} em {1}. Quer uma dupla {3}?"), Lang.T("{0}, vi você em {1}. Já tenho {4} nele, bora junto {3}?"), Lang.T("{0}, tenho {4} de treino em {1}. Topa testar {3}?") }; break;
                case Back: all = new string[] { Lang.T("{0}, faz {5} que eu não abro {1}. Se você for, eu volto {3}."), Lang.T("{0}, ver você em {1} me deu vontade de voltar. Bora {3}?"), Lang.T("{0}, larguei {1} há {5}. Me puxa de volta {3}?") }; break;
                case New: all = new string[] { Lang.T("{0}, eu tenho {1} e nunca abri. Me mostra {3}?"), Lang.T("{0}, {1} está parado na minha biblioteca. Começo {3} com você?"), Lang.T("{0}, vale começar {1}? Com você junto, eu abro {3}.") }; break;
                case Story: all = c.Minutes > 0 ? new string[] { Lang.T("{0}, eu também joguei {1}. Em que parte você está?"), Lang.T("{0}, sem contar o final: o que está achando de {1}?") } : new string[] { Lang.T("{0}, vi você em {1}. Vale eu começar o meu?"), Lang.T("{0}, {1} está na minha fila. Começo hoje ou espero?") }; break;
                case Only: all = hot ? new string[] { Lang.T("{0}, {2} de {1} em duas semanas! O que te prendeu?"), Lang.T("{0}, vi que você está em {1}. Vale a pena para eu pegar também?") } : new string[] { Lang.T("{0}, vi que você está em {1}. Vale a pena para eu pegar também?"), Lang.T("{0}, {1} dá para jogar em dupla? Fiquei com vontade.") }; break;
                case Mine: all = new string[] { Lang.T("{0}, estou em {1} esses dias. Você joga?"), Lang.T("{0}, falta gente para {1} {3}. Você tem?"), Lang.T("{0}, se você tiver {1}, me chama {3}.") }; break;
                case Wish: all = new string[] { Lang.T("{0}, bora de {1} {3}?"), Lang.T("{0}, topa {1} {3}?") }; break; /* the person chose the game, and nothing says that the friend has it */
                default: all = new string[] { Lang.T("{0}, bora jogar alguma coisa {3}?"), Lang.T("{0}, qual é o jogo da vez aí?"), Lang.T("{0}, me diz um jogo e eu entro {3}.") }; break;
            }
            string when = c.Hour < 0 ? Lang.T("quando você entrar") : string.Format(Lang.T("às {0}"), Clock.Hour(now.Date.AddHours(c.Hour))), his = c.His == null ? "" : H_(c.Kind == Only ? c.His.Recent : c.His.Ever); return string.Format(all[turn % all.Length], Called(c.Who.Name), c.Game, his, when, H_(c.Minutes / 60.0), c.Last > DateTime.MinValue ? Ago(c.Last, now) : "");
        }
        /// The name as somebody would write it in a message: without the drawings around it, and only the first word when it is long.
        internal static string Called(string name) { string s = Regex.Replace(Ui.Plainly_(name), @"^[^\p{L}\p{N}]+|[^\p{L}\p{N}]+$", ""); if (s == "") return name; int at = s.IndexOf(' '); return s.Length > 18 && at > 1 ? s.Substring(0, at) : s; }
        /// Why this one, in the words of what was read.
        internal static string Proof(Call c)
        {
            string s = c.His == null ? Lang.T("O perfil não diz o que joga.") : c.His.Recent > 0 ? string.Format(Lang.T("{0} de {1} em duas semanas."), H_(c.His.Recent), c.Game) : string.Format(Lang.T("Visto em {0} por aqui."), c.Game); if (c.Kind == Only) s += " " + Lang.T("Você não tem."); else if (c.Key != null && c.His != null) s += " " + (c.Minutes > 0 ? string.Format(Lang.T("Você tem {0}."), H_(c.Minutes / 60.0)) : Lang.T("Você tem e nunca abriu.")); return s;
        }
        /// The order: whoever has a game in common first, and among them who has an hour.
        internal static int Weight(Call c) { return (c.Kind <= New ? 40 : c.Kind == Story ? 24 : c.Kind == Only ? 20 : c.Kind == Mine ? 4 : 0) + (c.Hour >= 0 ? 10 : 0) + (c.His == null ? 0 : (int)Math.Min(8, c.His.Recent / 3)); }
        internal static void Order(List<Call> l, DateTime now)
        {
            l.Sort(delegate(Call a, Call b) { int w = Weight(b).CompareTo(Weight(a)); return w != 0 ? w : string.Compare(a.Who.Name, b.Who.Name, StringComparison.CurrentCultureIgnoreCase); }); Dictionary<int, int> turns = new Dictionary<int, int>(); foreach (Call c in l) { int n; turns.TryGetValue(c.Kind, out n); turns[c.Kind] = n + 1; c.Text = Say(c, n, now); }
        }

        // ---- to play alone
        internal sealed class Own { public string Key, Name; public int Minutes, Span, Got, Total; public DateTime Last; public bool Here; public Trait Is; }
        internal sealed class Pick { public string Key, Why; public bool Here; }
        internal static string Kind(string id) { switch (id) { case "1": return Lang.T("Ação"); case "2": return Lang.T("Estratégia"); case "3": return "RPG"; case "9": return Lang.T("Corrida"); case "18": return Lang.T("Esportes"); case "25": return Lang.T("Aventura"); case "28": return Lang.T("Simulação"); default: return null; } }
        /// The game the person plays most that is of the same kind as this one, and that kind. null when none is near.
        internal static string[] Like(Own x, List<Own> all)
        {
            Own best = null; string kind = null; int most = 0; foreach (Own y in all) { if (y == x || y.Is == null || y.Minutes < 300) continue; string same = y.Is.Kinds.Find(delegate(string k) { return Kind(k) != null && x.Is.Kinds.Contains(k); }); if (same == null) continue; int near = y.Is.Tags.FindAll(delegate(string t) { return x.Is.Tags.Contains(t); }).Count; if (near < 3) continue; int score = near * 100000 + Math.Min(99999, y.Minutes); if (score > most) { most = score; best = y; kind = Kind(same); } } return best == null ? null : new string[] { kind, best.Name, H_(best.Minutes / 60.0) };
        }
        /// Up to most games that are played alone, each with the one reason it is here for, in turns so that the reasons are not all the same. What is on the disk comes first. free: minutes until something is expected, and what.
        internal static List<Pick> Alone(List<Own> all, int most, int free, string until, DateTime now)
        {
            List<Own> pool = all.FindAll(delegate(Own x) { return x.Is != null && x.Is.Alone && !x.Is.Many && !(x.Total > 0 && x.Got >= x.Total); }); if (pool.Count < 3) pool.AddRange(all.FindAll(delegate(Own x) { return x.Is != null && x.Is.Alone && x.Is.Many; })); List<Pick> l = new List<Pick>(); HashSet<string> used = new HashSet<string>(); foreach (bool here in new bool[] { true, false })
            {
                List<KeyValuePair<Own, string>>[] by = new List<KeyValuePair<Own, string>>[4]; for (int i = 0; i < 4; i++) by[i] = new List<KeyValuePair<Own, string>>(); foreach (Own x in pool)
                {
                    if (x.Here != here) continue; double days = x.Last == DateTime.MinValue ? -1 : (now - x.Last).TotalDays; string[] like = Like(x, all); if (days > 14 && x.Minutes >= 30) by[0].Add(new KeyValuePair<Own, string>(x, string.Format(Lang.T("Parou há {0}, com {1}"), Ago(x.Last, now), Ui.Long(x.Minutes * 60)) + (x.Total > 0 ? string.Format(Lang.T(" e {0} de {1} conquistas"), x.Got, x.Total) : "")));
                    if (x.Minutes <= 0 && days < 0) by[1].Add(new KeyValuePair<Own, string>(x, Lang.T("Nunca aberto") + (like != null ? string.Format(Lang.T(". {0}, como {1}"), like[0], like[1]) : x.Is.Liked >= 80 ? string.Format(Lang.T(". {0}% gostaram na Steam"), x.Is.Liked) : "")));
                    if (x.Span > 0 && x.Span <= free && until != null) by[2].Add(new KeyValuePair<Own, string>(x, string.Format(Lang.T("Suas partidas duram {0}: cabe {1}"), Ui.Long(x.Span * 60), until)));
                    if (days >= 0 && days <= 14) by[3].Add(new KeyValuePair<Own, string>(x, string.Format(Lang.T("Continue: {0} até agora, última vez {1}"), Ui.Long(Math.Max(1, x.Minutes) * 60), Clock.Day(x.Last, now)))); else if (like != null) by[3].Add(new KeyValuePair<Own, string>(x, string.Format(Lang.T("{0}, como {1}, onde você tem {2}"), like[0], like[1], like[2])));
                }
                by[0].Sort(delegate(KeyValuePair<Own, string> a, KeyValuePair<Own, string> b) { return b.Key.Last.CompareTo(a.Key.Last); }); by[1].Sort(delegate(KeyValuePair<Own, string> a, KeyValuePair<Own, string> b) { int w = (b.Value.Contains(". ") ? 1 : 0).CompareTo(a.Value.Contains(". ") ? 1 : 0); return w != 0 ? w : b.Key.Is.Liked.CompareTo(a.Key.Is.Liked); }); by[3].Sort(delegate(KeyValuePair<Own, string> a, KeyValuePair<Own, string> b) { return b.Key.Last.CompareTo(a.Key.Last); });
                for (bool more = true; more && l.Count < most; ) { more = false; foreach (List<KeyValuePair<Own, string>> g in by) { int at = g.FindIndex(delegate(KeyValuePair<Own, string> p) { return !used.Contains(p.Key.Key); }); if (at < 0 || l.Count >= most) continue; used.Add(g[at].Key.Key); l.Add(new Pick { Key = g[at].Key.Key, Why = g[at].Value, Here = here }); more = true; } }
            } return l;
        }

        // ---- the sheets of Steam
        static readonly HashSet<string> together = new HashSet<string> { "1", "9", "20", "24", "27", "36", "37", "38", "39", "47", "48", "49" };
        internal static void Trait_(Trait t, List<string> at, string k, string v)
        {
            if (at.Count < 2 || at[1] != "common") return; if (at.Count == 2) { int n; if (k == "review_percentage" && int.TryParse(v, out n)) t.Liked = Math.Max(0, Math.Min(100, n)); return; } if (at.Count != 3) return; if (at[2] == "category" && k.StartsWith("category_") && v == "1") { string id = k.Substring(9); if (id == "2") t.Alone = true; else if (together.Contains(id)) t.Many = true; } else if (at[2] == "genres") t.Kinds.Add(v); else if (at[2] == "store_tags" && t.Tags.Count < 10) t.Tags.Add(v);
        }
        /// Only the games asked for: the files have everything Steam ever showed here.
        internal static Dictionary<string, Trait> Traits(string steam, HashSet<string> want)
        {
            Dictionary<string, Trait> l = new Dictionary<string, Trait>(); if (steam == null || want.Count == 0) return l; Action<string, List<string>, string, string> tell = delegate(string app, List<string> at, string k, string v) { Trait t; if (!l.TryGetValue(app, out t)) l[app] = t = new Trait(); Trait_(t, at, k, v); }; string many = Path.Combine(steam, @"appcache\appinfo"), one = Path.Combine(steam, @"appcache\appinfo.vdf"); List<string> files = new List<string>(); try { if (Directory.Exists(many)) files.AddRange(Directory.GetFiles(many, "appinfo_*.vdf")); if (files.Count == 0 && File.Exists(one)) files.Add(one); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (string f in files) try { Owned.Each(File.ReadAllBytes(f), want, tell); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return l;
        }
    }
}
