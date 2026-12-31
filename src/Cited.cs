using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// A plain question of fact that the AI could not answer: a sum is done by the program, and what is written in Wikidata or Wikipedia is told as it is there, with the address.
    /// Nothing is worked out from a text: only a property that has a name there is read, so what is not there stays without an answer. Only the subject goes out, never the sentence of
    /// the person, and only when the person already has an AI of the internet in the line. Who keeps everything in this computer is not taken out of it.
    static class Cited
    {
        /// What: the property, "text" for what a thing is, null when that part was not understood. Of: the subject, "" when it is the answer of the part before.
        internal sealed class Want { public string What, Of; }
        const string Pre = @"^(?:(?:oi|ola|box|e|ai|entao|por favor|me (?:diz|diga|fala|fale|conta|responde)|(?:voce |vc )?sabe(?: me dizer)?|please|tell me|do you know)[ ,]+)*", Of_ = @"(?:d[oae]s? |of (?:the )?)", Art = @"(?:o |a |os |as |um |uma |the |an )?";
        static readonly Regex Part = new Regex(@"\s+(?:e|and)\s+(?=(?:quant[oa]s?|qual|quais|quem|onde|quando|como|o que|what|who|how|where|when)\b)"), Trait = new Regex(@"^(?:(?:qual|quais)(?: (?:e|eh|sao|era|foi))?|what(?: is|'s| are)?) " + Art + @"(capital|moedas?|currency|idiomas?|linguas?|languages?|continentes?|continent|populacao|population|altura|altitude|height|area|autora?|author)(?: (?:oficial|oficiais|atual|total))? " + Of_ + "(.+)$"),
            Folk = new Regex(@"^(?:quant[oa]s (?:pessoas|habitantes|moradores)|how many people)(?: (?:tem|ha|moram|vivem|existem|live))?(?: (?:em|n[oa]s?|in))?(?: (?:o|a|os|as|the))?(?: (.+))?$"), Did = new Regex(@"^(?:quem(?: (?:foi|e) que)?|who) (escreveu|wrote|pintou|painted|dirigiu|directed|compos|composed|inventou|invented|descobriu|discovered|fundou|founded) " + Art + @"(?:(?:livro|romance|filme|quadro|musica) )?(.+)$"),
            Is = new Regex(@"^(?:(?:o que|oque|what) (?:e|eh|sao|significa|is|are)|(?:quem|who) (?:e|foi|is|was)) " + Art + "(.+)$"), There = new Regex("^(?:la|ali|nela|nele|there)$"), Near = new Regex(@"\b(?:meu|minha|meus|minhas|nosso|nossa|seu|sua|seus|suas|isso|isto|esse|essa|este|esta|aquel[ea]|aquilo|el[ea]s?|voces?|vc|eu|aqui|agora|hoje|ou|que|melhor(?:es)?|pior(?:es)?|my|your|our|this|that|it|he|she|you|here|now|today|or|best|worst)\b");
        static readonly Dictionary<string, string> Props = new Dictionary<string, string> { { "capital", "P36" }, { "moeda", "P38" }, { "currency", "P38" }, { "idioma", "P37" }, { "lingua", "P37" }, { "language", "P37" }, { "continente", "P30" }, { "continent", "P30" }, { "populacao", "P1082" }, { "population", "P1082" }, { "altura", "P2044" }, { "altitude", "P2044" }, { "height", "P2044" }, { "area", "P2046" }, { "autor", "P50" }, { "autora", "P50" }, { "author", "P50" }, { "escreveu", "P50" }, { "wrote", "P50" }, { "pintou", "P170" }, { "painted", "P170" }, { "dirigiu", "P57" }, { "directed", "P57" }, { "compos", "P86" }, { "composed", "P86" }, { "inventou", "P61" }, { "invented", "P61" }, { "descobriu", "P61" }, { "discovered", "P61" }, { "fundou", "P112" }, { "founded", "P112" } };
        static string Named(string p) { switch (p) { case "P36": return Lang.T("Capital"); case "P38": return Lang.T("Moeda"); case "P37": return Lang.T("Idioma oficial"); case "P30": return Lang.T("Continente"); case "P1082": return Lang.T("População"); case "P2044": case "P2048": return Lang.T("Altura"); case "P2046": return Lang.T("Área"); case "P50": return Lang.T("Autor"); case "P170": return Lang.T("Criador"); case "P57": return Lang.T("Direção"); case "P86": return Lang.T("Composição"); case "P61": return Lang.T("Invenção ou descoberta"); default: return Lang.T("Fundação"); } }

        /// The parts of the question. Empty when none of them is one that has a place to be looked up.
        internal static List<Want> Read(string asked)
        {
            List<Want> l = new List<Want>(); string s = Regex.Replace(asked ?? "", @"\s+", " ").Trim().TrimEnd('?', '!', '.', ' '), p = Talk.Plain(s); if (p.Length != s.Length || s.Length > 160) return l; Match pre = Regex.Match(p, Pre); s = s.Substring(pre.Length); p = p.Substring(pre.Length); int from = 0; List<int[]> cuts = new List<int[]>(); foreach (Match m in Part.Matches(p)) { cuts.Add(new int[] { from, m.Index }); from = m.Index + m.Length; } cuts.Add(new int[] { from, p.Length }); bool any = false;
            foreach (int[] c in cuts)
            {
                string t = p.Substring(c[0], c[1] - c[0]), what = null; Group of = null; Match m; if ((m = Trait.Match(t)).Success) { string k = m.Groups[1].Value; if (!Props.TryGetValue(k, out what)) Props.TryGetValue(k.TrimEnd('s'), out what); of = m.Groups[2]; } else if ((m = Folk.Match(t)).Success) { what = "P1082"; of = m.Groups[1]; } else if ((m = Did.Match(t)).Success) { what = Props[m.Groups[1].Value]; of = m.Groups[2]; } else if ((m = Is.Match(t)).Success) { what = "text"; of = m.Groups[1]; }
                string who = of == null ? "" : of.Value.Trim(); bool back = what != null && (who == "" || There.IsMatch(who)); if (back && l.Count == 0 || what == null || !back && (Near.IsMatch(who) || who.Length < 2 || Talk.Words(who).Count > 6 || !Regex.IsMatch(who, @"^[\p{L}\p{Nd} .'-]+$"))) { l.Add(new Want()); continue; } any = true; l.Add(new Want { What = what, Of = back ? "" : s.Substring(c[0] + of.Index, of.Length).Trim() });
            }
            if (!any) l.Clear(); return l;
        }
        /// The person already sends what they ask to a service of the internet, and did not choose to talk only with one of this computer.
        internal static bool Allowed()
        {
            if (Relief.Inside) return false; Thinker c = Thinker.Now; List<Place> l = c.Seats(); if (c.Rules.Kind && c.Rules.Talk != null) { Place x = l.Find(delegate(Place y) { return y.Key == c.Rules.Talk; }); if (x != null && c.Here(x.Maker)) return false; } return l.Exists(delegate(Place y) { return !c.Here(y.Maker) && (y.Key == l[0].Key || c.Able(y)); });
        }
        /// The name of somebody the person knows does not go out as a question.
        static bool Known(List<Want> l, Diary d) { return l.Exists(delegate(Want w) { if (w.What != "text") return false; string n = Talk.Plain(w.Of); return n == Talk.Plain(d.Setup.Name ?? "") || d.Memories.Exists(delegate(Jot j) { return Regex.IsMatch(Talk.Plain(j.Text ?? ""), @"\b" + Regex.Escape(n) + @"\b"); }); }); }
        /// The answer, or null: it is not for here, it may not go out, it is not there, or they did not answer in time.
        internal static string Try(string asked, Diary d, Around a, Action<string> step)
        {
            if (a.Files.Count > 0 || a.Mate != null || a.Alone || !Dross.Simple(asked)) return null; Reply sum = Brain.Counting(asked); if (sum != null) { Relief.Mine = null; return sum.Text; } List<Want> l = Read(asked); if (l.Count == 0 || !Allowed() || Known(l, d)) return null;
            if (step != null) step(Lang.T("Procurando na Wikipédia…")); bool links = !a.Spoken; string got = Soon.Begin(delegate { return Answer(l, links, Leaflet.Ask); }).Within(9000); if (Flight.Shut) throw new AiError(-9); if (got != null) Relief.Mine = null; return got;
        }

        // ---- what is written there
        sealed class Thing { public string Id, Name, About, Page; }
        static string Tongue { get { return Lang.En ? "en" : "pt"; } }
        const string Kinds = @"^(?:monte|rio|lago|ilha|cidade d[eo]|pais|mount|river|lake|island) ";
        /// The ones that are really called that, in the order they were given.
        static List<Thing> Find(string name, Func<string, string> ask)
        {
            List<string> ids = new List<string>(); foreach (object x in Ai.List(Ai.Get(Leaflet.Told(Leaflet.Data + "wbsearchentities&type=item&limit=6&language=" + Tongue + "&uselang=" + Tongue + "&search=" + Leaflet.E(name), ask), "search"))) { string id = Ai.Str(x, "id"); if (Regex.IsMatch(id, @"^Q\d+$") && !ids.Contains(id)) ids.Add(id); } List<Thing> l = new List<Thing>(); if (ids.Count == 0) return l; string bare = Regex.Replace(Talk.Plain(name), Kinds, "");
            object all = Items(ids, "labels|aliases|descriptions|sitelinks", ask); foreach (string id in ids) { object x = Ai.Get(all, id); string about = Ai.Str(Ai.Get(Ai.Get(x, "descriptions"), Tongue), "value"); if (x == null || Regex.IsMatch(Talk.Plain(about), "desambiguacao|disambiguation") || !Leaflet.Called(x, Leaflet.Bare(name)) && !Leaflet.Called(x, Leaflet.Bare(bare))) continue; l.Add(new Thing { Id = id, Name = Leaflet.Label(x, "labels"), About = about, Page = Ai.Str(Ai.Get(Ai.Get(x, "sitelinks"), Tongue + "wiki"), "title") }); } return l;
        }
        static object Items(List<string> ids, string props, Func<string, string> ask) { return Ai.Get(Leaflet.Told(Leaflet.Data + "wbgetentities&props=" + Leaflet.E(props) + "&languages=" + Leaflet.E("pt-br|pt|en|mul") + (props.Contains("sitelinks") ? "&sitefilter=" + Tongue + "wiki" : "") + "&ids=" + Leaflet.E(string.Join("|", ids.ToArray())), ask), "entities"); }
        static object Value(object claim) { return Ai.Get(Ai.Get(Ai.Get(claim, "mainsnak"), "datavalue"), "value"); }
        static bool Has(object claim, string p) { return Ai.List(Ai.Get(Ai.Get(claim, "qualifiers"), p)).Length > 0; }
        static int Year(object claim) { int y = 0; foreach (object q in Ai.List(Ai.Get(Ai.Get(claim, "qualifiers"), "P585"))) { Match m = Regex.Match(Ai.Str(Ai.Get(Ai.Get(q, "datavalue"), "value"), "time"), @"^\+(\d{4})-"); if (m.Success) y = Math.Max(y, int.Parse(m.Groups[1].Value)); } return y; }
        static bool Count_(object value, out decimal n) { return decimal.TryParse(Ai.Str(value, "amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out n); }
        /// The value of one property, in words. what ended, was withdrawn or is only about a part is left out. next: the thing it names, when it is one alone.
        static string Tell(Thing t, string p, Func<string, string> ask, out Thing next)
        {
            next = null; List<object> l = new List<object>(), best = new List<object>(); foreach (object c in Ai.List(Ai.Get(Ai.Get(Leaflet.Told(Leaflet.Data + "wbgetclaims&entity=" + t.Id + "&property=" + p, ask), "claims"), p))) { string rank = Ai.Str(c, "rank"); if (Value(c) == null || rank == "deprecated" || Has(c, "P582") || p == "P1082" && (Has(c, "P518") || Has(c, "P21"))) continue; l.Add(c); if (rank == "preferred") best.Add(c); } if (l.Count == 0) return null; decimal n;
            if (p == "P1082") { object last = l[0]; foreach (object c in l) if (Year(c) > Year(last)) last = c; /* the one marked as the best is often an old one */ int y = Year(last); return Count_(Value(last), out n) && n > 0 ? n.ToString("N0", Lang.Culture) + (y > 0 ? Lang.T(", em ") + y : "") : null; }
            if (best.Count > 0) l = best; if (p == "P2044" || p == "P2046") { string unit = Ai.Str(Value(l[0]), "unit"); unit = unit.Substring(unit.LastIndexOf('/') + 1); unit = unit == "Q11573" ? " m" : unit == "Q828224" ? " km" : unit == "Q712226" ? " km²" : null; return unit != null && Count_(Value(l[0]), out n) ? n.ToString("#,##0.##", Lang.Culture) + unit : null; }
            List<string> ids = new List<string>(); foreach (object c in l) { string id = Ai.Str(Value(c), "id"); if (Regex.IsMatch(id, @"^Q\d+$") && !ids.Contains(id)) ids.Add(id); } if (ids.Count == 0 || ids.Count > 12) return null; object all = Items(ids, "labels", ask); List<string> names = new List<string>(); foreach (string id in ids) { string w = Leaflet.Label(Ai.Get(all, id), "labels"); if (w == "") return null; names.Add(Talk.Upper(w)); } if (ids.Count == 1) next = new Thing { Id = ids[0], Name = names[0] }; return string.Join(", ", names.ToArray());
        }
        /// The first sentences of its page.
        static string Text(Thing t, Func<string, string> ask)
        {
            if (t.Page == "") return null; foreach (KeyValuePair<string, object> x in Ai.Get(Ai.Get(Leaflet.Told("https://" + Tongue + ".wikipedia.org/w/api.php?format=json&action=query&prop=extracts&exintro=1&explaintext=1&exchars=500&redirects=1&titles=" + Leaflet.E(t.Page), ask), "query"), "pages") as Dictionary<string, object> ?? new Dictionary<string, object>()) { string s = Folio.Words(Ai.Str(x.Value, "extract"), 420); if (s != "") return s; } return null;
        }
        internal static string Answer(List<Want> wants, bool links, Func<string, string> ask)
        {
            StringBuilder b = new StringBuilder(); List<string> from = new List<string>(); Thing last = null; bool missed = false, wiki = false, data = false; string shown = null; foreach (Want w in wants)
            {
                string got = null; Thing of = null, next = null; if (w.What != null) { List<Thing> l = w.Of == "" ? last == null ? new List<Thing>() : new List<Thing> { last } : Find(w.Of, ask); for (int i = 0; i < l.Count && i < 3 && got == null; i++) { of = l[i]; got = w.What == "text" ? Text(of, ask) : Tell(of, w.What, ask, out next); } } if (got == null) { missed = true; continue; }
                string at; if (w.What == "text") { wiki = true; b.Append(b.Length > 0 ? "\n" : "").Append(got); at = "https://" + Tongue + ".wikipedia.org/wiki/" + Leaflet.E(of.Page.Replace(' ', '_')); } else { data = true; if (shown == null) b.Append(b.Length > 0 ? "\n" : "").Append(of.Name).Append(string.IsNullOrEmpty(of.About) ? "" : ", " + of.About).Append("."); /* which of the ones with that name it is */ b.Append("\n").Append(Named(w.What)).Append(shown == null || shown == of.Id ? "" : Lang.T(" de ") + of.Name).Append(": ").Append(got).Append("."); if (shown == null) shown = of.Id; at = "https://www.wikidata.org/wiki/" + of.Id; } if (!from.Contains(at)) from.Add(at); last = next ?? of;
            }
            if (b.Length == 0) return null; if (missed) b.Append("\n").Append(Lang.T("O resto da pergunta eu não achei lá.")); b.Append("\n\n").Append(Lang.T("Fonte: ")).Append(wiki && data ? Lang.T("Wikipédia e Wikidata") : wiki ? Lang.T("Wikipédia") : "Wikidata"); if (links) foreach (string f in from) b.Append("\n").Append(f); else b.Append("."); return b.ToString();
        }
    }
}
