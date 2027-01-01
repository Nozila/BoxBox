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
        internal static Reply Later(Func<string> what) { Reply r = new Reply(Lang.T("Um instante…")); r.Later = delegate { try { return what(); } catch (HomeTrouble e) { return e.Message; } catch (PortalTrouble e) { return e.Message; } catch (CamTrouble e) { return e.Message; } catch (UriFormatException) { return Lang.T("O aparelho não respondeu. Ele está ligado?"); } catch (Exception e) { return Ui.Broke_(e); } }; return r; }
        static string Names(List<Thing> l) { List<string> n = l.ConvertAll<string>(delegate(Thing t) { return t.Title + (t.Kind != null && t.Name == null && t.Nick == null ? " (" + Lan.Kind(t.Kind) + ")" : ""); }); int more = n.Count - 15; if (more > 0) { n.RemoveRange(15, more); n.Add(Lang.T("e mais ") + more); } return string.Join(", ", n.ToArray()); }
        /// The device or the camera whose name has all these words. More than one, and only an exact name decides.
        internal static T Named<T>(List<T> l, string words, Func<T, string> name) where T : class { List<string> w = Talk.Words(words); w.RemoveAll(delegate(string x) { return Talk.In(x, "a o as os da do das dos de no na meu minha camera cameras tv televisao"); }); if (w.Count == 0) return l.Count == 1 ? l[0] : null; List<T> f = l.FindAll(delegate(T x) { List<string> n = Talk.Words(name(x)); return w.TrueForAll(delegate(string y) { return n.Contains(y); }); }); return f.Count == 1 ? f[0] : null; }

        internal static Reply Answer(string text, string all, Diary d, Around a)
        {
            if (Lang.En) all = Turn(all); return Door(all, d, a) ?? Lend.Came(text, d, a) ?? Who(all, a.Now) ?? Camera(all, a.Now) ?? CastInfo(all) ?? TvTalk.Answer(text, all, d, a, Later) ?? HomeScenes.Answer(text, all, Meant, Later) ?? Done_(Meant(all), d, a);
        }
        /// The same requests in English, turned into the ones the rules know.
        static string Turn(string all)
        {
            all = Regex.Replace(all, "^ (?:please |can you )?what (?:s|is) playing on (?:the |my )?(.+?)(?: please| now)* $", " o que esta tocando na $1 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:next (?:track|song)|skip(?: (?:the )?(?:track|song))?) on (?:the |my )?(.+?)(?: please| now)* $", " proxima musica na $1 ");
            all = Regex.Replace(all, "^ (?:please |can you )?previous (?:track|song) on (?:the |my )?(.+?)(?: please| now)* $", " musica anterior na $1 ");
            all = Regex.Replace(all, @"^ (?:please |can you )?(?:skip |go )?(forward|back)(?: (\d{1,4})(?: ?s| seconds?))? on (?:the |my )?(.+?)(?: please| now)* $", delegate(Match m) { return " " + (m.Groups[1].Value == "forward" ? "avanca" : "volta") + (m.Groups[2].Success ? " " + m.Groups[2].Value : "") + " na " + m.Groups[3].Value + " "; });
            all = Regex.Replace(all, "^ (?:please |can you )?(?:set|change) (?:the |my )?(.+?) (?:color )?to (red|green|blue|yellow|orange|purple|pink|cyan|warm white|neutral white|cool white|white)(?: please| now)* $", delegate(Match m) { string col = m.Groups[2].Value; string pt = col == "red" ? "vermelho" : col == "green" ? "verde" : col == "blue" ? "azul" : col == "yellow" ? "amarelo" : col == "orange" ? "laranja" : col == "purple" ? "roxo" : col == "pink" ? "rosa" : col == "cyan" ? "ciano" : col == "warm white" ? "branco quente" : col == "neutral white" ? "branco neutro" : col == "cool white" ? "branco frio" : "branco"; return " deixa " + m.Groups[1].Value + " " + pt + " "; });
            all = Regex.Replace(all, "^ (?:please |can you )?turn (on|off) (?:the |my )?(.+?)(?: please| now)* $", delegate(Match m) { return " " + (m.Groups[1].Value == "on" ? "liga " : "desliga ") + m.Groups[2].Value + " "; }); all = Regex.Replace(all, @"^ (?:please |can you )?set (?:the |my )?(.+?) (?:to|at) (\d+)(?: percent)? $", " coloca $1 em $2 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:who|what) (?:s|is|are)? ?(?:on|connected to|using) (?:my |the )?(?:network|wifi|wi fi) $", " quem esta na minha rede "); all = Regex.Replace(all, "^ (?:please |can you )?(?:open|show|show me) (?:my |the )?(.+?) camera $", " abre a camera $1 "); all = Regex.Replace(all, "^ (?:please |can you )?(?:what did (?:the |my )?(.+?) camera see|(?:show|open)(?: me)? (?:the |my )?(.+?) camera)( yesterday| today)? at (.+?) $", delegate(Match m) { return " mostra a camera " + m.Groups[1].Value + m.Groups[2].Value + (m.Groups[3].Value == " yesterday" ? " ontem" : "") + " as " + m.Groups[4].Value + " "; }); all = Regex.Replace(all, "^ (?:please |can you )?(?:tell|warn|alert|notify) me (?:when|if) (.+?) (?:on|at|in) the (.+?) camera $", " me avisa se $1 na camera $2 "); all = Regex.Replace(all, @"^ (?:please |can you )?open port (\d+)(?: (tcp|udp))?(?: for (?!\d|an? hour|a day)(?:the |my )?(.+?))?(?: for (\d+|an?|one) (hour|minute|day)s?)?(?: please| now)* $", delegate(Match m) { string n = m.Groups[4].Value, u = m.Groups[5].Value; return " abre a porta " + m.Groups[1].Value + " " + m.Groups[2].Value + (m.Groups[3].Success ? " para " + m.Groups[3].Value : "") + (n == "" ? "" : " por " + (n[0] == 'a' || n == "one" ? "1" : n) + (u == "hour" ? " horas" : u == "day" ? " dias" : " minutos")) + " "; }); all = Regex.Replace(all, @"^ (?:please |can you )?close port (\d+)(?: (tcp|udp))? $", " fecha a porta $1 $2 "); return Regex.Replace(all, " +", " ");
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
            Reply past = Past_(all, c, now); if (past != null) return past; if (Regex.IsMatch(all, "^ (?:o que|que|oq) (?:as |a )?cameras? (?:viu|viram|pegou|pegaram)(?: hoje)?" + Until) || Regex.IsMatch(all, "^ (?:teve|houve|tem) (?:alguma )?(?:ocorrencia|movimento) nas? cameras?(?: hoje)?" + Until)) { List<Incident> l = Incidents.All.FindAll(delegate(Incident x) { return Store.Time(x.At) > now.AddHours(-24) && x.Match != "no"; }); if (l.Count == 0) return new Reply(Lang.T("Nada nas últimas 24 horas.")); List<string> s = new List<string>(); for (int i = 0; i < l.Count && i < 6; i++) s.Add(Clock.When(Store.Time(l[i].At), now) + ", " + Sentry.Words(l[i])); return new Reply(l.Count + (l.Count == 1 ? Lang.T(" ocorrência nas últimas 24 horas:") : Lang.T(" ocorrências nas últimas 24 horas:")) + "\n" + string.Join("\n", s.ToArray())); }
            Match stop = Regex.Match(all, "^ (?:pode )?(?:para|pare|parar) de (?:vigiar|olhar) (?:a |as )?cameras?(?: (?:d[aeo] )?(.+?))?" + Until); if (stop.Success) { string which = stop.Groups[1].Value; Cam one = Named(c.All, which, delegate(Cam x) { return x.Name; }); if (one == null && which != "") return new Reply(Which(c)); int n = 0; Cams.Edit(delegate(Cams y) { foreach (Cam x in y.All) if (one == null || x.Id == one.Id) { if (x.Guard.On) n++; x.Guard.On = false; } }); return new Reply(n == 0 ? Lang.T("Nenhuma estava vigiando.") : one != null ? Lang.T("Parei de vigiar: ") + one.Name + "." : Lang.T("Parei de vigiar todas as câmeras.")); }
            Match m = Regex.Match(all, "^ (?:pode )?(?:fica de olho|vigia|vigie|vigiar)(?: n[ao]| a| o)? ?(?:camera )?(?:d[aeo] )?(.+?)(?: e (?:me )?avis[ae])?(?: (?:me avis[ae] )?(?:se|quando) (.+?))?" + Until), k = Regex.Match(all, "^ (?:pode )?(?:me )?avis[ae](?:r)?(?: me)? (?:se|quando) (.+?) na camera (?:d[aeo] )?(.+?)" + Until); string where = k.Success ? k.Groups[2].Value : m.Success ? m.Groups[1].Value : null, rule = k.Success ? k.Groups[1].Value : m.Success && m.Groups[2].Success ? m.Groups[2].Value : null;
            if (!k.Success && !m.Success) { Match p = Regex.Match(all, "^ (?:pode )?(?:me )?avis[ae](?:r)?(?: me)? (?:se|quando) ((?:aparecer|chegar|passar|entrar|tiver|vier) .+?)" + Until); if (p.Success) { foreach (Cam x in c.All) { List<string> n = Talk.Words(x.Name), w = Talk.Words(p.Groups[1].Value); if (n.Count > 0 && n.TrueForAll(delegate(string y) { return w.Contains(y); })) { where = x.Name; rule = p.Groups[1].Value; break; } } if (where == null && c.All.Count == 1 && Regex.IsMatch(all, " (?:alguem|gente|pessoa|entregador|carro|moto|cachorro) ")) { where = c.All[0].Name; rule = p.Groups[1].Value; } } }
            if (where != null) { Cam one = Named(c.All, where, delegate(Cam x) { return x.Name; }); if (one == null) return k.Success || all.Contains(" camera") ? new Reply(Which(c)) : null; rule = string.IsNullOrEmpty(rule) ? null : Talk.Upper(rule.Trim()); if (!Cams.Edit(delegate(Cams y) { Cam x = y.Find(one.Id); if (x != null) { x.Guard.Begin(); x.Guard.Rule = rule; } })) return new Reply(Lang.T("Não consegui gravar. Tente de novo.")); return new Reply(Lang.T("Vigiando: ") + one.Name + ". " + (rule == null ? Lang.T("Aviso qualquer movimento.") : Lang.T("Aviso quando: ") + rule + "." + (!Ai.Ready || !Ai.Sees || !Sentry.Near && !c.Outside ? Lang.T(" Sem uma IA que possa olhar as fotos, aviso todo movimento. Veja em Câmeras.") : ""))); }
            Match o = Regex.Match(all, Ask_ + "(?:abre|abra|abrir|ver|quero ver|mostra|olha)? ?(?:a |as |minhas? )*cameras?(?: (?:d[aeo]s? )?(.+?))?" + Until); if (!o.Success) return null; string about = o.Groups[1].Value; Cam show = Named(c.All, about, delegate(Cam x) { return x.Name; }); if (about != "" && show == null) return new Reply(Which(c)); Reply r = new Reply(show == null ? Lang.T("Abrindo as câmeras.") : Lang.T("Abrindo: ") + show.Name + "."); r.Page = show == null ? "cams" : "cams:" + show.Id; return r;
        }
        /// "o que a câmera do portão viu às 14h", "mostra a câmera do portão ontem às 22 e 30": what was kept from that moment. null when no hour was said.
        static Reply Past_(string all, Cams c, DateTime now)
        {
            if (!all.Contains(" camera") || !Regex.IsMatch(all, "^ (?:(?:pode|por favor|box|me|quero|ver) )*(?:o que|que|oq|mostra|mostre|mostrar|abre|abra|abrir|ver|volta|procura|acha) ")) return null; List<Word> t = Talk.Read(all.Trim()); int h, m, a, b; if (!Clock.Time(t, out h, out m, out a, out b)) return null; t.RemoveRange(a, b - a); string rest = " " + Talk.Join(t, 0, t.Count) + " "; int back = rest.Contains(" anteontem ") ? 2 : rest.Contains(" ontem ") ? 1 : 0; rest = Regex.Replace(rest, " (?:anteontem|ontem|hoje) ", " "); rest = Regex.Replace(rest, " +", " ");
            Match o = Regex.Match(rest, "^ (?:(?:pode|por favor|box|me|quero|ver) )*(?:o que|que|oq|mostra|mostre|mostrar|abre|abra|abrir|ver|volta|procura|acha) (?:(?:aconteceu|teve|houve|passou|na|nas|a|as|o|que|gravacao|gravacoes|video|videos|da|das) )*cameras?(?: (?:d[aeo]s? )?(.+?))?(?: (?:viu|viram|gravou|gravaram|pegou|pegaram))?(?: as| a)?" + Until); if (!o.Success) return null; string about = Regex.Replace(o.Groups[1].Value, "^(?:viu|viram|gravou|gravaram|pegou|pegaram)$", ""); Cam one = about == "" ? null : Named(c.All, about, delegate(Cam x) { return x.Name; }); if (about != "" && one == null) return new Reply(Which(c));
            DateTime when = now.Date.AddDays(-back).AddHours(h).AddMinutes(m); if (when > now) when = when.AddDays(-1); List<Incident> l = Incidents.All; if (one != null) l = l.FindAll(delegate(Incident x) { return x.Cam == one.Id; }); Incident near = Incidents.Near(l, when); string said = Clock.When(when, now); if (near == null) return new Reply(Lang.T("Não há nada guardado dessa câmera. Só fica guardado o que acontece enquanto ela está vigiando.")); DateTime at = Store.Time(near.At); double far = Math.Min(Math.Abs((at - when).TotalMinutes), Math.Abs((Store.Time(near.Until) - when).TotalMinutes)); if (when >= Store.Time(near.Film ?? near.At) && when <= Store.Time(near.Until)) far = 0; string words = Talk.Upper(Clock.When(at, now)) + ", " + Sentry.Words(near); Reply r = new Reply(far <= 10 ? words : Lang.T("Nada guardado de ") + said + Lang.T(". O mais perto: ") + Talk.Lower(words)); r.Page = "cams:" + near.Cam + "@" + (far <= 10 ? Store.Stamp(when) : near.At); return r;
        }
        static string Which(Cams c) { return Lang.T("Qual câmera? Tem ") + Talk.List(c.All.ConvertAll<string>(delegate(Cam x) { return x.Name; })) + "."; }

        // ---- the doors of the router
        static Reply Door(string all, Diary d, Around a)
        {
            Match m = Regex.Match(all, @"^ (?:pode )?(abre|abra|abrir|fecha|feche|fechar) (?:a )?porta (\d{1,5})(?: (tcp|udp))?((?: (?:n[ao] (?:meu )?(?:roteador|modem|internet)|p[a-z]* .+))*)" + Until); if (!m.Success) return Regex.IsMatch(all, Ask_ + "(?:quais|que) portas (?:estao |tem )?abertas?.*(?:roteador|modem|internet).*$") ? Later(delegate { Portal p = Find(); p.Read(); List<string> l = new List<string>(); foreach (Gap g in p.Gaps) l.Add(g.Outside + " " + g.Kind + Lang.T(" para ") + g.To + (g.Why == null ? "" : " (" + g.Why + ")")); return l.Count == 0 ? Lang.T("Nenhuma aberta por programas da casa. As abertas à mão no painel podem não aparecer.") : Lang.T("Abertas: ") + string.Join(", ", l.ToArray()) + "."; }) : null;
            int port = int.Parse(m.Groups[2].Value); if (port < 1 || port > 65535) return new Reply(Lang.T("A porta é um número de 1 a 65535.")); if (a.Alone) return new Reply(Lang.T("Abrir ou fechar porta precisa de um sim seu. Peça quando estiver aqui.")); string kind = m.Groups[3].Success ? m.Groups[3].Value.ToUpperInvariant() : "TCP"; bool open = m.Groups[1].Value.StartsWith("ab"); Subnet net = Net(); if (net == null) return new Reply(Lang.T("Não achei uma rede de casa: confira o cabo ou o Wi-Fi.")); string mine = net.Mine.ToString(); int time = 0; Thing to = null; string why = open ? Whom(m.Groups[4].Value, mine, out time, out to) : null; if (why != null) return new Reply(why); if (Igd() == null) { Reply no = new Reply(Lang.T("Ainda não conversei com o seu roteador. Olhe a rede uma vez, em Rede de casa.")); no.Page = "net"; return no; }
            Wish w = new Wish(); w.Plug = Id; w.Tool = open ? "open" : "close"; w.Data = Ai.Js().Serialize(Ai.Map("port", port, "kind", kind, "mine", mine, "seconds", time, "to", to == null ? null : to.Ip, "id", to == null ? null : to.Id)); w.Time = Store.Stamp(a.Now); d.Wish = w; d.Dirty = true; return new Reply(w.Ask = (open ? Portal.Warn(port, kind, mine, time, to) : Lang.T("Fechar a porta ") + port + " " + kind + Lang.T(" do roteador. O programa que a usa pode parar de receber conexões de fora.")) + Lang.T("\nPara fazer, diga “pode fazer”."));
        }
        /// For whom and for how long, by the end of the sentence. null when it is clear; otherwise what to ask back. Without a device of the house in it, it is this computer.
        static string Whom(string tail, string mine, out int time, out Thing to)
        {
            time = 21600; to = null; tail = " " + tail.Trim() + " "; Match m = Regex.Match(tail, @" por (\d{1,4}|uma?|duas|dois|meia) ?(h|horas?|m|min|minutos?|dias?) "); if (m.Success) { string n = m.Groups[1].Value, u = m.Groups[2].Value; double v = n == "meia" ? .5 : n.StartsWith("um") ? 1 : n.StartsWith("d") ? 2 : int.Parse(n); time = (int)(v * (u[0] == 'h' ? 3600 : u[0] == 'd' ? 86400 : 60)); if (time < 60 || time > 86400) return Lang.T("Por conversa, abro por até um dia. Por quanto tempo?"); tail = tail.Replace(m.Value, " "); }
            m = Regex.Match(tail, "^(?: n[ao] (?:meu )?(?:roteador|modem|internet))? p(?:ara|ra|ro|a|ro) (?:(?:o|a|os|as|meu|minha|no|na) )*(.+?)(?: agora| ai| por favor)* $"); if (!m.Success || Regex.IsMatch(m.Groups[1].Value, "^(?:mim|ca|aqui|este (?:pc|computador)|esse (?:pc|computador)|pc|computador|notebook)$")) return null; string who = m.Groups[1].Value; List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { return t.Here && t.Kind != "router"; }); to = Named(l, who, delegate(Thing t) { return t.Title; });
            if (to != null && to.Ip == mine) { to = null; return null; } if (to != null) return null; return Regex.IsMatch(" " + who + " ", @" (?:playstation|ps\d|xbox|console|nintendo|switch|videogame|tv|televisao|camera|cameras|celular|telefone|tablet|impressora|servidor|nas|raspberry|notebook|computador|pc) ") ? Lang.T("Não sei qual é esse aparelho. Olhe a rede em Rede de casa e diga o nome que aparece lá.") : null;
        }
        static Thing Igd() { return Lan.Now.All.Find(delegate(Thing t) { return t.Kind == "router" && Portal.Can(t); }); } static Portal Find() { Thing r = Igd(); if (r == null) throw new PortalTrouble(Lang.T("Ainda não conversei com o seu roteador. Olhe a rede uma vez, em Rede de casa."), 0); return Portal.Of(r); }
        internal static Func<Subnet> Net = Subnet.Now; // replaced by the tests
        /// After the yes of the person, with exactly what the question said.
        internal static string Sure(string tool, string data)
        {
            try { object o = Ai.Js().DeserializeObject(data); if (tool == "beam") return Lend.Sure(o); if (tool == "relay") return Relay(o); int port = Convert.ToInt32(Ai.Get(o, "port")); string kind = Ai.Get(o, "kind") as string; string to = Ai.Get(o, "to") as string; if (to != null) { Thing t = Lan.Now.Find(Ai.Get(o, "id") as string); if (t == null || t.Ip != to) return Lang.T("Esse aparelho mudou de endereço depois da pergunta. Peça de novo."); } Portal p = Find(); if (tool == "open") { p.Open(port, kind, Ai.Get(o, "mine") as string, Convert.ToInt32(Ai.Get(o, "seconds")), to); p.Read(); return (p.Gaps.Exists(delegate(Gap g) { return g.Outside == port && g.Kind == kind; }) ? Lang.T("Porta aberta: ") : Lang.T("O roteador aceitou, mas a porta não aparece na lista dele: ")) + port + " " + kind + "." + (Portal.Shared(p.Outside) ? Lang.T(" O seu provedor divide o endereço, então quem está fora ainda pode não conseguir entrar.") : ""); } p.Read(); Gap x = p.Gaps.Find(delegate(Gap g) { return g.Outside == port && g.Kind == kind; }); if (x == null) return Lang.T("Essa porta não estava aberta por UPnP."); p.Close(x); return Lang.T("Porta fechada: ") + port + " " + kind + "."; }
            catch (PortalTrouble e) { return e.Message; } catch (ArgumentException) { return Lang.T("Não consegui fazer isso."); } catch (InvalidCastException) { return Lang.T("Não consegui fazer isso."); } catch (UriFormatException) { return Lang.T("O roteador não respondeu."); } catch (Exception e) { return Ui.Broke_(e); }
        }
        // ---- televisions and speakers of the network
        /// One thing to do with one device of the house, or null when the sentence is about something else.
        internal static HomeAct Meant(string all) { return Remote(all) ?? Light(all); }
        static Reply Done_(HomeAct x, Diary d, Around a)
        {
            if (x == null) return null; Thing t = x.What == null ? Lan.Now.Find(x.Thing) : null; if (t == null || !Smart.Vague(t)) return Later(delegate { return HomeScenes.Do(x); }); if (a.Alone) return new Reply(Smart.Unsure(t) + Lang.T(" Peça uma vez quando estiver aqui, para confirmar."));
            Wish w = new Wish(); w.Plug = Id; w.Tool = "relay"; w.Data = Ai.Js().Serialize(Ai.Map("id", t.Id, "on", x.On, "bright", x.Bright)); w.Time = Store.Stamp(a.Now); d.Wish = w; d.Dirty = true; return new Reply(w.Ask = Smart.Unsure(t) + Lang.T(" Se não for, libero esse relé daqui para a frente e ") + (x.On ? Lang.T("ligo") : Lang.T("desligo")) + Lang.T(" agora.") + Lang.T("\nPara fazer, diga “pode fazer”."));
        }
        /// The yes to a relay: it is kept, and what was asked is done.
        static string Relay(object o)
        {
            string id = Ai.Get(o, "id") as string; Thing t = Lan.Now.Find(id); if (t == null) return Lang.T("Esse aparelho não está mais na lista da rede."); if (!Smart.Allow(id)) return Lang.T("Não consegui gravar. Tente de novo."); try { return HomeScenes.Do(new HomeAct { Thing = id, Name = t.Title, On = Ai.Yes(o, "on"), Bright = Convert.ToInt32(Ai.Get(o, "bright") ?? -1) }); } catch (HomeTrouble e) { return e.Message; }
        }
        static string ClockPos(double sec) { int t = Math.Max(0, (int)Math.Round(sec)); return (t / 60) + ":" + (t % 60).ToString("00"); }
        static Reply CastInfo(string all)
        {
            Match m = Regex.Match(all, "^ (?:(?:pode|por favor|me diz|me fala) )*(?:o que|oq|que)(?: musica| video| filme)? (?:esta |ta )?tocando (?:n[ao] )?(.+?)" + Until);
            if (!m.Success) return null;
            List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { return t.Door("cast") != null && t.Here; });
            Thing one = Named(l, m.Groups[1].Value, delegate(Thing x) { return x.Title; });
            if (one == null) return null;
            return Later(delegate
            {
                CastNow st = Telly.CastStatus(one);
                if (!st.HasMedia) return one.Title + ": " + Lang.T("Nada está tocando nele agora.");
                string what = st.Title ?? st.App ?? Lang.T("Tocando");
                if (st.Artist != null) what += " — " + st.Artist;
                string time = st.Position >= 0 ? " (" + ClockPos(st.Position) + (st.Duration > 0 ? " / " + ClockPos(st.Duration) : "") + ")" : "";
                return one.Title + ": " + what + time + ".";
            });
        }
        static HomeAct Remote(string all)
        {
            Match skip = Regex.Match(all, "^ (?:pode )?(pula(?: a musica| o video| de faixa)?|proxima(?: musica| faixa)?|passa(?: a musica| de faixa)?|musica anterior|faixa anterior|volta(?: a musica| de faixa)) (?:n[ao] |d[ao] )?(.+?)" + Until);
            if (skip.Success)
            {
                List<Thing> cl = Lan.Now.All.FindAll(delegate(Thing t) { return t.Door("cast") != null && t.Here; });
                Thing cOne = Named(cl, skip.Groups[2].Value, delegate(Thing x) { return x.Title; });
                if (cOne != null) { bool next = !Regex.IsMatch(skip.Groups[1].Value, "anterior|^volta"); return new HomeAct { Thing = cOne.Id, Name = cOne.Title, What = next ? "next" : "prev" }; }
            }
            Match step = Regex.Match(all, @"^ (?:pode )?(avanca|avance|avancar|adianta|volta|volte|voltar|retrocede|retroceda)(?: (\d{1,4}) ?(?:s|seg|segundos?))? (?:n[ao] |d[ao] |a |o )?(.+?)" + Until);
            if (step.Success)
            {
                List<Thing> cl = Lan.Now.All.FindAll(delegate(Thing t) { return t.Door("cast") != null && t.Here; });
                Thing cOne = Named(cl, step.Groups[3].Value, delegate(Thing x) { return x.Title; });
                if (cOne != null) { int sec = step.Groups[2].Success ? Math.Max(1, int.Parse(step.Groups[2].Value)) : 15; bool fwd = Regex.IsMatch(step.Groups[1].Value, "^(?:av|ad)"); return new HomeAct { Thing = cOne.Id, Name = cOne.Title, What = fwd ? "forward" : "rewind", Value = sec }; }
            }
            Match v = Regex.Match(all, @"^ (?:pode )?(?:coloca|coloque|poe|bota|deixa) (?:o )?volume d[ao] (.+?) (?:em|a|pra|para) (\d{1,3})(?: por cento)?" + Until), m = Regex.Match(all, "^ (?:pode )?(aumenta|abaixa|diminui|pausa|pause|continua|liga|ligue|desliga|desligue|silencia) (?:o |a )?(?:volume d[ao] |som d[ao] )?(.+?)" + Until); if (!v.Success && !m.Success) return null; List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { return Telly.Can(t).Length > 0 && (t.Kind == "tv" || t.Kind == "speaker"); }); if (l.Count == 0) return null; string who = v.Success ? v.Groups[1].Value : m.Groups[2].Value; if (!Regex.IsMatch(" " + who + " ", " (?:tv|televisao|caixa|chromecast|som) ") && l.Find(delegate(Thing x) { return Talk.Plain(x.Title) == who; }) == null) return null; Thing one = Named(l, who, delegate(Thing x) { return x.Title; }); if (one == null) return null;
            if (v.Success) return new HomeAct { Thing = one.Id, Name = one.Title, What = "volume", Value = Math.Min(100, int.Parse(v.Groups[2].Value)) }; string verb = m.Groups[1].Value, what = verb.StartsWith("aum") ? "up" : verb.StartsWith("aba") || verb.StartsWith("dim") ? "down" : verb.StartsWith("pau") ? "pause" : verb == "continua" ? "play" : verb.StartsWith("des") ? "off" : verb.StartsWith("lig") ? "wake" : "mute"; return new HomeAct { Thing = one.Id, Name = one.Title, What = what };
        }
        // ---- lights and plugs of the network
        static HomeAct LightColor(string all)
        {
            Match m = Regex.Match(all, @"^ (?:pode )?(?:muda|mude|troca|troque|coloca|coloque|poe|bota|deixa|deixe) (?:a cor d[ao] |a |o )?(.+?)(?: (?:para|pra|em|na cor|de))? (vermelh[ao]|verde|azul|amarel[ao]|laranja|rox[ao]|rosa|ciano|branc[ao] quente|luz quente|quente|branc[ao] neutr[ao]|luz neutra|neutra|branc[ao] fri[ao]|luz fria|fria|branc[ao]|(\d{4}) ?k)" + Until);
            if (!m.Success) return null;
            List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { string w = Smart.Way(t); return (w == "yeelight" || w == "hue" || w == "wled" || w == "lifx" || w == "elgato" || w == "govee" || w == "nanoleaf") && t.Here; });
            if (l.Count == 0) return null;
            string who = m.Groups[1].Value, tone = m.Groups[2].Value;
            string hex = null; int temp = 0;
            if (m.Groups[3].Success) temp = Math.Max(Smart.YeelightMinK, Math.Min(Smart.YeelightMaxK, int.Parse(m.Groups[3].Value)));
            else if (tone.Contains("quente")) temp = 2700;
            else if (tone.Contains("neutr")) temp = 4000;
            else if (tone.Contains("fri")) temp = 6500;
            else if (tone.StartsWith("vermelh")) hex = "#FF0000";
            else if (tone == "verde") hex = "#00FF00";
            else if (tone == "azul") hex = "#0000FF";
            else if (tone.StartsWith("amarel")) hex = "#FFFF00";
            else if (tone == "laranja") hex = "#FF8000";
            else if (tone.StartsWith("rox")) hex = "#8000FF";
            else if (tone == "rosa") hex = "#FF40A0";
            else if (tone == "ciano") hex = "#00FFFF";
            else if (tone.StartsWith("branc")) hex = "#FFFFFF";
            if (hex == null && temp == 0) return null;
            Thing one = Named(l, who, delegate(Thing x) { return x.Title; });
            List<string> said = Talk.Words(who); said.RemoveAll(delegate(string x) { return Talk.In(x, "a o da do de luz lampada fita"); });
            if (one != null && Smart.Way(one) != "hue") return new HomeAct { Thing = one.Id, Name = one.Title, On = true, Color = hex, Temp = temp };
            if (said.Count == 0) return null;
            string known; Thing hub = Bridge(l, said, out known);
            if (hub == null) return null;
            return new HomeAct { Thing = hub.Id, Name = hub.Door("lamp " + known), Switch = known, On = true, Color = hex, Temp = temp };
        }
        static HomeAct Light(string all)
        {
            HomeAct col = LightColor(all); if (col != null) return col;
            Match m = Regex.Match(all, @"^ (?:pode )?(liga|ligue|acende|acenda|desliga|desligue|apaga|apague|coloca|coloque|poe|deixa) (?:a |o )?(.+?)(?: (?:em|a) (\d{1,3})(?: por cento)?)?" + Until); if (!m.Success) return null; bool set = Regex.IsMatch(m.Groups[1].Value, "^(?:coloc|poe|deix)"); if (set && !m.Groups[3].Success) return null; List<Thing> l = Lan.Now.All.FindAll(delegate(Thing t) { return Smart.Way(t) != null && t.Here; }); if (l.Count == 0) return null; string who = m.Groups[2].Value; int bright = m.Groups[3].Success ? Math.Min(100, int.Parse(m.Groups[3].Value)) : -1; bool on = !Regex.IsMatch(m.Groups[1].Value, "^(?:desl|apag)"); Thing one = Named(l, who, delegate(Thing x) { return x.Title; }); List<string> said = Talk.Words(who); said.RemoveAll(delegate(string x) { return Talk.In(x, "a o da do de luz lampada tomada"); }); if (said.Count == 0) return null;
            if (one != null && Smart.Way(one) != "hue") return new HomeAct { Thing = one.Id, Name = one.Title, On = on, Bright = bright };
            string known; Thing hub = Bridge(l, said, out known); if (hub == null) return null; return new HomeAct { Thing = hub.Id, Name = hub.Door("lamp " + known), Switch = known, On = on, Bright = bright };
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
            Cams c = Cams.Now; if (!c.Afar) return null; List<object> l = new List<object>(), seen = new List<object>(); foreach (Cam x in c.All) l.Add(Ai.Map("id", x.Id, "name", x.Name, "guard", x.Guard.On)); foreach (Incident x in Incidents.All) { if (seen.Count == 30) break; if (x.Match != "no") seen.Add(Ai.Map("id", x.Id, "name", x.Name, "say", x.Say ?? Lang.T("Movimento"), "when", Clock.When(Store.Time(x.At), now))); } return Ai.Map("cams", l.ToArray(), "seen", seen.ToArray(), "lost", Incidents.Lost);
        }
    }
}
