using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// The house in the conversation: who is on the network, the cameras, the doors of the router, the televisions and the lights. Fixed rules, the same for the typed sentence, for the phone and for the AI.
    static class HomeTalk
    {
        const string Ask_ = "^ (?:(?:pode|por favor|box|me diz|me fala|me mostra|mostra|lista|ve|olha|veja) )*", Until = "(?: agora| ai| por favor)*[ ]*$"; internal const string Id = "porta"; // Id: the question about a door, waiting for a yes
        /// Something that takes time, with what goes wrong said in words.
        static Reply Later(Func<string> what) { Reply r = new Reply(Lang.T("Um instante…")); r.Later = delegate { try { return what(); } catch (HomeTrouble e) { return e.Message; } catch (PortalTrouble e) { return e.Message; } catch (CamTrouble e) { return e.Message; } catch (UriFormatException) { return Lang.T("O aparelho não respondeu. Ele está ligado?"); } }; return r; }
        static string Names(List<Thing> l) { List<string> n = l.ConvertAll<string>(delegate(Thing t) { return t.Title + (t.Kind != null && t.Name == null && t.Nick == null ? " (" + Lan.Kind(t.Kind) + ")" : ""); }); int more = n.Count - 15; if (more > 0) { n.RemoveRange(15, more); n.Add(Lang.T("e mais ") + more); } return string.Join(", ", n.ToArray()); }
        /// The device or the camera whose name has all these words. More than one, and only an exact name decides.
        internal static T Named<T>(List<T> l, string words, Func<T, string> name) where T : class { List<string> w = Talk.Words(words); w.RemoveAll(delegate(string x) { return Talk.In(x, "a o as os da do das dos de no na meu minha camera cameras tv televisao"); }); if (w.Count == 0) return l.Count == 1 ? l[0] : null; List<T> f = l.FindAll(delegate(T x) { List<string> n = Talk.Words(name(x)); return w.TrueForAll(delegate(string y) { return n.Contains(y); }); }); return f.Count == 1 ? f[0] : null; }

        internal static Reply Answer(string text, string all, Diary d, Around a)
        {
            if (Lang.En) all = Turn(all); return Door(all, d, a) ?? Who(all, a.Now) ?? Camera(all, a.Now) ?? Remote(all) ?? Light(all);
        }
        /// The same requests in English, turned into the ones the rules know.
        static string Turn(string all)
        {
            all = Regex.Replace(all, "^ (?:please |can you )?(?:who|what) (?:s|is|are)? ?(?:on|connected to|using) (?:my |the )?(?:network|wifi|wi fi) $", " quem esta na minha rede "); all = Regex.Replace(all, "^ (?:please |can you )?(?:open|show|show me) (?:my |the )?(.+?) camera $", " abre a camera $1 "); all = Regex.Replace(all, "^ (?:please |can you )?(?:tell|warn|alert|notify) me (?:when|if) (.+?) (?:on|at|in) the (.+?) camera $", " me avisa se $1 na camera $2 "); all = Regex.Replace(all, @"^ (?:please |can you )?open port (\d+)(?: (tcp|udp))?.* $", " abre a porta $1 $2 "); all = Regex.Replace(all, @"^ (?:please |can you )?close port (\d+)(?: (tcp|udp))? $", " fecha a porta $1 $2 "); return Regex.Replace(all, " +", " ");
        }
        // ---- who is here
        static Reply Who(string all, DateTime now)
        {
            bool cams = Regex.IsMatch(all, Ask_ + "(?:quais|quantas|tem|que)? ?cameras (?:eu )?(?:tem|tenho|estao|ha|na|no)\\b.*(?:rede|wi ?fi|casa)" + Until), tvs = Regex.IsMatch(all, Ask_ + "(?:quais|que) (?:sao )?(?:as )?(?:minhas )?(?:tvs|televisoes|smart tvs?)\\b.*" + Until), echo = Regex.IsMatch(all, Ask_ + "(?:quais|que) (?:sao )?(?:as |os )?(?:minhas |meus )?(?:alexas?|echos?)\\b.*" + Until), who = Regex.IsMatch(all, Ask_ + "(?:quem|quais aparelhos|quantos aparelhos|quais dispositivos|quantos dispositivos|o que|que aparelhos)(?: que)? (?:e |esta |estao |ta |tao |tem |ha |usa |usando )*(?:conectad[oa]s? |ligad[oa]s? |usando )?(?:n[ao]|a|o|em) ?(?:minha |meu )?(?:rede|wi ?fi|internet)(?: de casa| da casa)?" + Until), fresh = Regex.IsMatch(all, Ask_ + "(?:tem )?(?:algum )?(?:aparelho|dispositivo|alguem) (?:novo|estranho|diferente|desconhecido) (?:n[ao]) (?:minha |meu )?(?:rede|wi ?fi)" + Until); if (!cams && !tvs && !echo && !who && !fresh) return null;
            Lan w = Lan.Now; if (w.When == null) { Reply go = new Reply(Lang.T("Ainda não olhei a sua rede. Abri a página: toque em Olhar a minha rede e eu mostro quem está nela.")); go.Page = "net"; return go; } string when = " " + Lang.T("Olhei ") + Talk.Lower(Clock.When(Store.Time(w.When), now)) + ".";
            List<Thing> l = w.All.FindAll(delegate(Thing t) { return fresh ? t.New : t.Here && (cams ? t.Kind == "camera" || t.Kind == "maybe" : tvs ? t.Kind == "tv" : echo ? t.Kind == "echo" || t.Kind == "amazon" : true); }); if (l.Count == 0) return new Reply((fresh ? Lang.T("Nenhum aparelho novo.") : Lang.T("Não vi nenhum.")) + when); l.Sort(delegate(Thing x, Thing y) { return Lan.Order(x.Kind).CompareTo(Lan.Order(y.Kind)); }); return new Reply(l.Count + (l.Count == 1 ? Lang.T(" aparelho: ") : Lang.T(" aparelhos: ")) + Names(l) + "." + when);
        }
        // ---- the cameras
        static Reply Camera(string all, DateTime now)
        {
            if (!all.Contains(" camera") && !all.Contains(" avisa") && !all.Contains(" avise") && !all.Contains(" vigia")) return null; Cams c = Cams.Now; if (c.All.Count == 0) { if (!Regex.IsMatch(all, Ask_ + "(?:abre|abra|abrir|ver|quero ver)? ?(?:a |as |minhas? )*cameras?(?: .+)?" + Until)) return null; Reply none = new Reply(Lang.T("Você ainda não colocou nenhuma câmera. Abri a página para colocar.")); none.Page = "cams"; return none; }
            if (Regex.IsMatch(all, "^ (?:o que|que|oq) (?:as |a )?cameras? (?:viu|viram|pegou|pegaram)(?: hoje)?" + Until) || Regex.IsMatch(all, "^ (?:teve|houve|tem) (?:alguma )?(?:ocorrencia|movimento) nas? cameras?(?: hoje)?" + Until)) { List<Incident> l = Incidents.All.FindAll(delegate(Incident x) { return Store.Time(x.At) > now.AddHours(-24) && x.Match != "no"; }); if (l.Count == 0) return new Reply(Lang.T("Nada nas últimas 24 horas.")); List<string> s = new List<string>(); for (int i = 0; i < l.Count && i < 6; i++) s.Add(Clock.When(Store.Time(l[i].At), now) + ", " + Sentry.Words(l[i])); return new Reply(l.Count + (l.Count == 1 ? Lang.T(" ocorrência nas últimas 24 horas:") : Lang.T(" ocorrências nas últimas 24 horas:")) + "\n" + string.Join("\n", s.ToArray())); }
            Match stop = Regex.Match(all, "^ (?:pode )?(?:para|pare|parar) de (?:vigiar|olhar) (?:a |as )?cameras?(?: (?:d[aeo] )?(.+?))?" + Until); if (stop.Success) { string which = stop.Groups[1].Value; Cam one = Named(c.All, which, delegate(Cam x) { return x.Name; }); if (one == null && which != "") return new Reply(Which(c)); int n = 0; Cams.Edit(delegate(Cams y) { foreach (Cam x in y.All) if (one == null || x.Id == one.Id) { if (x.Guard.On) n++; x.Guard.On = false; } }); return new Reply(n == 0 ? Lang.T("Nenhuma estava vigiando.") : one != null ? Lang.T("Parei de vigiar: ") + one.Name + "." : Lang.T("Parei de vigiar todas as câmeras.")); }
            Match m = Regex.Match(all, "^ (?:pode )?(?:fica de olho|vigia|vigie|vigiar)(?: n[ao]| a| o)? ?(?:camera )?(?:d[aeo] )?(.+?)(?: e (?:me )?avis[ae])?(?: (?:me avis[ae] )?(?:se|quando) (.+?))?" + Until), k = Regex.Match(all, "^ (?:pode )?(?:me )?avis[ae](?:r)?(?: me)? (?:se|quando) (.+?) na camera (?:d[aeo] )?(.+?)" + Until); string where = k.Success ? k.Groups[2].Value : m.Success ? m.Groups[1].Value : null, rule = k.Success ? k.Groups[1].Value : m.Success && m.Groups[2].Success ? m.Groups[2].Value : null;
            if (!k.Success && !m.Success) { Match p = Regex.Match(all, "^ (?:pode )?(?:me )?avis[ae](?:r)?(?: me)? (?:se|quando) ((?:aparecer|chegar|passar|entrar|tiver|vier) .+?)" + Until); if (p.Success) { foreach (Cam x in c.All) { List<string> n = Talk.Words(x.Name), w = Talk.Words(p.Groups[1].Value); if (n.Count > 0 && n.TrueForAll(delegate(string y) { return w.Contains(y); })) { where = x.Name; rule = p.Groups[1].Value; break; } } if (where == null && c.All.Count == 1 && Regex.IsMatch(all, " (?:alguem|gente|pessoa|entregador|carro|moto|cachorro) ")) { where = c.All[0].Name; rule = p.Groups[1].Value; } } }
            if (where != null) { Cam one = Named(c.All, where, delegate(Cam x) { return x.Name; }); if (one == null) return k.Success || all.Contains(" camera") ? new Reply(Which(c)) : null; rule = string.IsNullOrEmpty(rule) ? null : Talk.Upper(rule.Trim()); if (!Cams.Edit(delegate(Cams y) { Cam x = y.Find(one.Id); if (x != null) { x.Guard.On = true; x.Guard.Rule = rule; } })) return new Reply(Lang.T("Não consegui gravar. Tente de novo.")); return new Reply(Lang.T("Vigiando: ") + one.Name + ". " + (rule == null ? Lang.T("Aviso qualquer movimento.") : Lang.T("Aviso quando: ") + rule + "." + (!Ai.Ready || !Ai.Sees || !Sentry.Near && !c.Outside ? Lang.T(" Sem uma IA que possa olhar as fotos, aviso todo movimento. Veja em Câmeras.") : ""))); }
            Match o = Regex.Match(all, Ask_ + "(?:abre|abra|abrir|ver|quero ver|mostra|olha)? ?(?:a |as |minhas? )*cameras?(?: (?:d[aeo]s? )?(.+?))?" + Until); if (!o.Success) return null; string about = o.Groups[1].Value; Cam show = Named(c.All, about, delegate(Cam x) { return x.Name; }); if (about != "" && show == null) return new Reply(Which(c)); Reply r = new Reply(show == null ? Lang.T("Abrindo as câmeras.") : Lang.T("Abrindo: ") + show.Name + "."); r.Page = show == null ? "cams" : "cams:" + show.Id; return r;
        }
        static string Which(Cams c) { return Lang.T("Qual câmera? Tem ") + Talk.List(c.All.ConvertAll<string>(delegate(Cam x) { return x.Name; })) + "."; }

        // ---- the doors of the router
        static Reply Door(string all, Diary d, Around a)
        {
            Match m = Regex.Match(all, @"^ (?:pode )?(abre|abra|abrir|fecha|feche|fechar) (?:a )?porta (\d{1,5})(?: (tcp|udp))?(?: (?:n[ao] (?:meu )?(?:roteador|modem|internet)|p[a-z]* .+))?" + Until); if (!m.Success) return Regex.IsMatch(all, Ask_ + "(?:quais|que) portas (?:estao |tem )?abertas?.*(?:roteador|modem|internet).*$") ? Later(delegate { Portal p = Find(); p.Read(); List<string> l = new List<string>(); foreach (Gap g in p.Gaps) l.Add(g.Outside + " " + g.Kind + Lang.T(" para ") + g.To + (g.Why == null ? "" : " (" + g.Why + ")")); return l.Count == 0 ? Lang.T("Nenhuma aberta por programas da casa. As abertas à mão no painel podem não aparecer.") : Lang.T("Abertas: ") + string.Join(", ", l.ToArray()) + "."; }) : null;
            int port = int.Parse(m.Groups[2].Value); if (port < 1 || port > 65535) return new Reply(Lang.T("A porta é um número de 1 a 65535.")); if (a.Alone) return new Reply(Lang.T("Abrir ou fechar porta precisa de um sim seu. Peça quando estiver aqui.")); string kind = m.Groups[3].Success ? m.Groups[3].Value.ToUpperInvariant() : "TCP"; bool open = m.Groups[1].Value.StartsWith("ab"); Subnet net = Net(); if (net == null) return new Reply(Lang.T("Não achei uma rede de casa: confira o cabo ou o Wi-Fi.")); string mine = net.Mine.ToString(); if (Igd() == null) { Reply no = new Reply(Lang.T("Ainda não conversei com o seu roteador. Olhe a rede uma vez, em Rede de casa.")); no.Page = "net"; return no; }
            Wish w = new Wish(); w.Plug = Id; w.Tool = open ? "open" : "close"; w.Data = Ai.Js().Serialize(Ai.Map("port", port, "kind", kind, "mine", mine, "seconds", 21600)); w.Time = Store.Stamp(a.Now); d.Wish = w; d.Dirty = true; return new Reply((open ? Portal.Warn(port, kind, mine, 21600) : Lang.T("Fechar a porta ") + port + " " + kind + Lang.T(" do roteador. O programa que a usa pode parar de receber conexões de fora.")) + Lang.T("\nPara fazer, diga “pode fazer”."));
        }
        static Thing Igd() { return Lan.Now.All.Find(delegate(Thing t) { return t.Kind == "router" && t.Door("igd") != null; }); } static Portal Find() { Thing r = Igd(); if (r == null) throw new PortalTrouble(Lang.T("Ainda não conversei com o seu roteador. Olhe a rede uma vez, em Rede de casa."), 0); return Portal.Find(r.Door("igd"), r.Ip); }
        internal static Func<Subnet> Net = Subnet.Now; // replaced by the tests
        /// After the yes of the person, with exactly what the question said.
        internal static string Sure(string tool, string data)
        {
            try { object o = Ai.Js().DeserializeObject(data); int port = Convert.ToInt32(Ai.Get(o, "port")); string kind = Ai.Get(o, "kind") as string; Portal p = Find(); if (tool == "open") { p.Open(port, kind, Ai.Get(o, "mine") as string, Convert.ToInt32(Ai.Get(o, "seconds"))); p.Read(); return (p.Gaps.Exists(delegate(Gap g) { return g.Outside == port && g.Kind == kind; }) ? Lang.T("Porta aberta: ") : Lang.T("O roteador aceitou, mas a porta não aparece na lista dele: ")) + port + " " + kind + "." + (Portal.Shared(p.Outside) ? Lang.T(" O seu provedor divide o endereço, então quem está fora ainda pode não conseguir entrar.") : ""); } p.Read(); Gap x = p.Gaps.Find(delegate(Gap g) { return g.Outside == port && g.Kind == kind; }); if (x == null) return Lang.T("Essa porta não estava aberta por UPnP."); p.Close(x); return Lang.T("Porta fechada: ") + port + " " + kind + "."; }
            catch (PortalTrouble e) { return e.Message; } catch (ArgumentException) { return Lang.T("Não consegui fazer isso."); } catch (InvalidCastException) { return Lang.T("Não consegui fazer isso."); } catch (UriFormatException) { return Lang.T("O roteador não respondeu."); }
        }
        // ---- televisions and speakers of the network
        static Reply Remote(string all)
        {
            Match v = Regex.Match(all, @"^ (?:pode )?(?:coloca|coloque|poe|bota|deixa) (?:o )?volume d[ao] (.+?) (?:em|a|pra|para) (\d{1,3})(?: por cento)?" + Until), m = Regex.Match(all, "^ (?:pode )?(aumenta|abaixa|diminui|pausa|pause|continua|liga|ligue|desliga|desligue|silencia) (?:o |a )?(?:volume d[ao] |som d[ao] )?(.+?)" + Until); if (!v.Success && !m.Success) return null; List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { return Telly.Can(t).Length > 0 && (t.Kind == "tv" || t.Kind == "speaker"); }); if (l.Count == 0) return null; string who = v.Success ? v.Groups[1].Value : m.Groups[2].Value; if (!Regex.IsMatch(" " + who + " ", " (?:tv|televisao|caixa|chromecast|som) ") && l.Find(delegate(Thing x) { return Talk.Plain(x.Title) == who; }) == null) return null; Thing one = Named(l, who, delegate(Thing x) { return x.Title; }); if (one == null) return null;
            if (v.Success) { int to = Math.Min(100, int.Parse(v.Groups[2].Value)); return Later(delegate { int got; Telly.Do(one, "volume", to, out got); return one.Title + Lang.T(": volume em ") + got + "%."; }); } string verb = m.Groups[1].Value, what = verb.StartsWith("aum") ? "up" : verb.StartsWith("aba") || verb.StartsWith("dim") ? "down" : verb.StartsWith("pau") ? "pause" : verb == "continua" ? "play" : verb.StartsWith("des") ? "off" : verb.StartsWith("lig") ? "wake" : "mute"; string[] can = Telly.Can(one);
            return Later(delegate { int now; if ((what == "up" || what == "down") && Array.IndexOf(can, what) < 0) { Telly.Do(one, "volume", -1, out now); if (now < 0) throw new HomeTrouble(Lang.T("O aparelho não disse em que volume está.")); Telly.Do(one, "volume", Math.Max(0, Math.Min(100, now + (what == "up" ? 10 : -10))), out now); return one.Title + Lang.T(": volume em ") + now + "%."; } if (what == "pause" && Array.IndexOf(can, "pause") < 0) what = "play"; return Telly.Do(one, what, -1, out now) ?? one.Title + ": " + Talk.Lower(Telly.Name(what)) + "."; });
        }
        // ---- lights and plugs of the network
        static Reply Light(string all)
        {
            Match m = Regex.Match(all, @"^ (?:pode )?(liga|ligue|acende|acenda|desliga|desligue|apaga|apague|coloca|coloque|poe|deixa) (?:a |o )?(.+?)(?: (?:em|a) (\d{1,3})(?: por cento)?)?" + Until); if (!m.Success) return null; bool set = Regex.IsMatch(m.Groups[1].Value, "^(?:coloc|poe|deix)"); if (set && !m.Groups[3].Success) return null; List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { return Smart.Way(t) != null && t.Here; }); if (l.Count == 0) return null; string who = m.Groups[2].Value; int bright = m.Groups[3].Success ? Math.Min(100, int.Parse(m.Groups[3].Value)) : -1; bool on = !Regex.IsMatch(m.Groups[1].Value, "^(?:desl|apag)"); Thing one = Named(l, who, delegate(Thing x) { return x.Title; }); List<string> said = Talk.Words(who); said.RemoveAll(delegate(string x) { return Talk.In(x, "a o da do de luz lampada tomada"); }); if (said.Count == 0) return null;
            if (one != null && Smart.Way(one) != "hue") return Later(delegate { List<Switch_> s = Smart.List(one); if (s.Count == 0) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede.")); foreach (Switch_ x in s) Smart.Set(one, x.Id, on, bright); return one.Title + (on ? bright > 0 ? Lang.T(": ligado em ") + bright + "%." : Lang.T(": ligado.") : Lang.T(": desligado.")); });
            string known; Thing hub = Bridge(l, said, out known); if (hub == null) return null; return Later(delegate { Switch_ x = Smart.List(hub).Find(delegate(Switch_ y) { return y.Id == known; }); if (x == null) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); Smart.Set(hub, x.Id, on, bright); return x.Name + (on ? bright > 0 ? Lang.T(": ligado em ") + bright + "%." : Lang.T(": ligado.") : Lang.T(": desligado.")); });
        }
        /// The lamps behind a Hue bridge, by the names of the last time they were seen. Only then the sentence is ours; if not, it goes on to the next rule.
        static Thing Bridge(List<Thing> l, List<string> said, out string id)
        {
            id = null; Thing at = null; foreach (Thing t in l) if (Smart.Way(t) == "hue") foreach (KeyValuePair<string, string> x in t.Doors) { if (!x.Key.StartsWith("lamp ")) continue; List<string> n = Talk.Words(x.Value); if (!said.TrueForAll(delegate(string y) { return n.Contains(y); })) continue; if (at != null) return null; at = t; id = x.Key.Substring(5); } return at;
        }
        /// Only a question: nothing changes in the house because of it.
        internal static bool Only(string ask) { return Regex.IsMatch(string.Join(" ", Talk.Words(ask).ToArray()), "^(?:quem|quais|quantos|quantas|o que|oq|que|teve|houve|tem) "); }
        /// What the AI asks, in one short sentence, answered by these same rules. Never opens a door by itself: that one only leaves the question.
        internal static string Tool(string ask, Around a, out bool asks)
        {
            string all = " " + string.Join(" ", Talk.Words(ask).ToArray()) + " "; Reply r = null; bool door = asks = false; if (a.Edit == null) return "Não deu agora."; a.Edit(delegate(Diary d) { Wish had = d.Wish; r = Answer(ask, all, d, a); door = d.Wish != null && d.Wish != had && d.Wish.Plug == Id; }); asks = door; if (r == null) return "Não entendi. Exemplos: quem está na minha rede; quais câmeras tem na rede; o que as câmeras viram hoje; vigia o portão e me avisa se aparecer gente; quais portas estão abertas no roteador; aumenta o volume da tv da sala."; return r.Later != null ? r.Later() : r.Text;
        }
    }

    /// The last picture of a camera for the phone. The camera is only called while somebody is looking.
    static class Glimpse
    {
        sealed class One { public Peeper Eye; public DateTime At; } static readonly Dictionary<string, One> on = new Dictionary<string, One>(); static Timer sweep;
        internal static byte[] Take(string id)
        {
            Cam c = Cams.Now.Find(id); if (c == null) return null; One o; lock (on) { if (!on.TryGetValue(id, out o)) { if (on.Count >= 8) return null; on[id] = o = new One { Eye = new Peeper(c, false, 700, delegate { }) }; } o.At = DateTime.UtcNow; if (sweep == null) sweep = new Timer(delegate { Tidy(); }, null, 5000, 5000); }
            for (int i = 0; i < 60 && o.Eye.Last == null && o.Eye.Trouble == null; i++) Thread.Sleep(100); Shot_ s = o.Eye.Last; return s == null || (DateTime.Now - s.At).TotalSeconds > 20 ? null : s.Photo(720);
        }
        static void Tidy() { lock (on) { foreach (string id in new List<string>(on.Keys)) if ((DateTime.UtcNow - on[id].At).TotalSeconds > 15) { on[id].Eye.Dispose(); on.Remove(id); } if (on.Count == 0 && sweep != null) { sweep.Dispose(); sweep = null; } } }
        /// What the phone shows. null while the person has not let the phone see.
        internal static Dictionary<string, object> State(DateTime now)
        {
            Cams c = Cams.Now; if (!c.Afar) return null; List<object> l = new List<object>(), seen = new List<object>(); foreach (Cam x in c.All) l.Add(Ai.Map("id", x.Id, "name", x.Name, "guard", x.Guard.On)); foreach (Incident x in Incidents.All) { if (seen.Count == 30) break; if (x.Match != "no") seen.Add(Ai.Map("id", x.Id, "name", x.Name, "say", x.Say ?? Lang.T("Movimento"), "when", Clock.When(Store.Time(x.At), now))); } return Ai.Map("cams", l.ToArray(), "seen", seen.ToArray());
        }
    }
}
