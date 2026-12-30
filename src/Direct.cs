using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// The shortest way to a place: an address that is already the result, a screen of Windows that opens by its name.
    internal static class Direct
    {
        const string Types = @"(?:introduz\w*|digit\w*|insir\w*|inserir|enter|type) (?:um |uma |o |a |an )?"; static readonly Regex Spoken = new Regex(@"\bbarra de enderec\w*|\baddress (?:and search )?bar\b|\b" + Types + @"(?:enderec\w*|address|url)\b"); // Spoken: a request about the bar itself
        /// How each browser names it. "Digite o endereço" alone is what a page asks for, to deliver something: only next to a search, and saying in which site, it is the browser.
        static readonly Regex Bar = new Regex(@"\bbarra de enderec\w*|\baddress (?:and search )?bar\b|\b(?:pesquis\w*|procur\w*|busqu\w*|busc\w*|search)\b (?:(?:com|no|na|with|on|using) (?:o |a )?[\w.-]+ (?:ou|or) " + Types + @"(?:enderec\w*|address|url)|.{0,30}\b(?:ou|or) " + Types + @"url)\b");
        /// The bar of the browser, and not a field of a page that asks for the address of somebody.
        internal static bool IsBar(Spot at, Sight w) { return at != null && w != null && at.Kind == "campo" && !at.Secret && Guard.Browser(w.App) && (Bar.IsMatch(Talk.Plain(at.Name)) || w.Address != "" && at.Value == w.Address && Regex.IsMatch(Talk.Plain(at.Name), @"\b(?:address|url|location|enderec\w*)\b")); }
        /// The bar, when what is going to be typed with no field named falls in it: a key put the cursor there, or a click did. null when it does not, or nobody can tell.
        internal static Spot Aimed(Step s, Spot at, Sight w, List<Step> done)
        {
            if (at != null || s.Verb != "escrever" || !string.IsNullOrEmpty(s.Target) || w == null || !Guard.Browser(w.App)) return null; int n = done.Count - 1; while (n >= 0 && (done[n].Verb == "escrever" && string.IsNullOrEmpty(done[n].Target) || done[n].Verb == "tecla" && Regex.IsMatch(Talk.Plain(done[n].Target ?? "").Trim(), @"^(?:(?:ctrl\+a|backspace|delete|del|home|end|shift\+home|shift\+end)(?:\s+|$))+$"))) n--; /* these leave the cursor where it was */ if (n < 0) return null; Step last = done[n]; Spot bar = w.Spots.Find(delegate(Spot x) { return IsBar(x, w); }); if (last.Verb == "tecla") { List<string> keys = Strokes.Each(last.Target); if (keys.Count == 0 || !Regex.IsMatch(keys[keys.Count - 1], @"^(?:ctrl\+[lektn]|alt\+d|f6|ctrl\+shift\+n)$")) return null; } else if (last.Verb != "clicar" && last.Verb != "duplo" || bar == null || Spot.Short(bar.Name, 120).TrimEnd('…') != last.Target) return null;
            if (bar != null) return bar; Spot one = new Spot(); one.Id = -1; one.Kind = "campo"; one.Name = "Barra de endereço"; return one;
        }
        /// Where the bar would go with this text. null when it is an order of the browser itself, or nothing.
        internal static string Goes(string text)
        {
            string t = (text ?? "").Trim(); if (t == "" || t.Length > 300 || t.IndexOf('\n') >= 0 || t.IndexOf("\\n", StringComparison.Ordinal) >= 0) return null; if (Regex.IsMatch(t, @"^https?://\S+$", RegexOptions.IgnoreCase)) return t; if (Regex.IsMatch(t, @"^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase)) return null;
            return Regex.IsMatch(t, @"^(?:[\w-]+\.)+[a-z]{2,24}(?:[/?#]\S*)?$", RegexOptions.IgnoreCase) && !Regex.IsMatch(t, @"^[^/?#]*\.(?:pdf|docx?|xlsx?|pptx?|txt|png|jpe?g|zip|rar|mp[34]|exe|csv)$", RegexOptions.IgnoreCase) ? "https://" + t : Apps.Site("google", t);
        }
        static readonly Regex Runs = new Regex(@"^\W*(?:(?:javascript|vbscript|livescript)\s*:\s*\S|data\s*:\s*[a-z]+/|file\s*:\s*[/\\]|view-source\s*:)", RegexOptions.IgnoreCase);
        /// What is typed in the bar goes somewhere, so it is judged as what it is: an address. null when it is not the bar, or it is only words to search for.
        internal static Step Typed(Step s, Spot at, Sight w)
        {
            if (s.Verb != "escrever" || w == null || !Guard.Browser(w.App) || at != null && !IsBar(at, w)) return null; string t = ""; foreach (string line in (s.Text ?? "").Replace("\\n", "\n").Split('\n')) if ((t = Talk.Clear(line.Trim())) != "") break; /* the end of a line confirms: the first one is where it goes */ if (Runs.IsMatch(t)) return new Step("abrir", t, null); if (at == null) return null; string to = Leads(t); return to == null ? null : new Step("abrir", to, null);
        }
        /// The address that a browser reads in this text, which is more than a clean one: with a port, with spaces, without the two bars or of any length. null when it would only search for it.
        internal static string Leads(string t)
        {
            Match m = Regex.Match(t, @"^(https?:)[/\\]*([^\s/?#\\]+(?:[/?#\\].*)?)$", RegexOptions.IgnoreCase); if (m.Success) return m.Groups[1].Value.ToLowerInvariant() + "//" + m.Groups[2].Value.Replace(" ", "%20");
            return Regex.IsMatch(t, @"^(?:[\w%-]+\.)+[a-z]{2,24}(?::\d{1,5})?(?:[/?#\\].*)?$", RegexOptions.IgnoreCase) && !Regex.IsMatch(t, @"^[^/?#]*\.(?:pdf|docx?|xlsx?|pptx?|txt|png|jpe?g|zip|rar|mp[34]|exe|csv)$", RegexOptions.IgnoreCase) ? "https://" + t.Replace(" ", "%20") : null;
        }
        /// Writing in the bar of the browser would take the person's page away: the same place opens in a tab of its own, in one step and by the rules that every address goes through. null when it is not that.
        internal static Step Tab(Step s, Spot at, Sight w, Step last, string request)
        {
            if (!Method.On("aba") || s.Verb != "escrever" || w == null || w.Shut != null || !Guard.Browser(w.App) || Spoken.IsMatch(Talk.Plain(request ?? ""))) return null; bool blind = at == null && string.IsNullOrEmpty(s.Target) && last != null && last.Verb == "tecla" && Regex.IsMatch(last.Target ?? "", @"^(?:ctrl\+l|alt\+d|f6)$", RegexOptions.IgnoreCase); if (!blind && !IsBar(at, w)) return null; string to = Goes(s.Text); return to == null ? null : new Step("abrir", to, null);
        }

        /// Things that have a screen of their own in Windows and a name that means nothing else.
        static readonly string[] Plain_ = { "bluetooth", "wifi", "wi-fi", "wi fi", "papel de parede", "luz noturna", "night light", "nao perturbe", "nao incomodar", "modo aviao", "barra de tarefas", "tela de bloqueio", "windows update", "area de transferencia", "aplicativos padrao", "programas padrao" };
        const string Turns_ = @"(?:lig|deslig|ativ|desativ|configur|ajust)(?:a|e|ue|ar)|turn|set", Sets_ = Turns_ + @"|(?:mud|troc|troqu|coloc|coloqu|conect|desconect|escond|mostr)(?:a|e|ue|ar)|bot[ae]|botar|poe|por|ponha|tir[ae]|tirar|deix[ae]|deixar|change";
        /// Is it the setting that is to be changed, and here? The order comes first and the name is what it is about: "responde que o wifi está desligado", "muda o papel de parede da conversa" and "coloca o link na área de transferência" only have the words.
        static bool Its(string t, string name)
        {
            Match m = Regex.Match(t, @"(?:^\W*|\b(?:e|favor|pode|poderia|consegue|voce|quero|queria|preciso|agora|box|please|you),? )(?:me )?(?:" + (name == "area de transferencia" ? Turns_ : Sets_) + @") (?:(?:o|os|a|as|um|uma|outro|outra|meu|minha|esse|essa|este|esta|no|na|em|modo|cor|cores|de|do|da|on|off|the|my|pra|para|mim) ){0,5}" + Regex.Escape(name) + @"\b(.*)$"); if (!m.Success) return false;
            return !Regex.IsMatch(m.Groups[1].Value, @"^ (?:d[aeo]s?|dess[ea]|dest[ea]|n[ao]s?|ness[ea]|nest[ea]|of|in) (?!(?:(?:meu|minha|the|my) )?(?:windows|pc|computador|notebook|note|laptop|maquina|sistema|computer|area de trabalho|desktop|fones?|headset|caixa|caixinha|mouse|teclado|controle)\b)");
        }
        /// "liga a luz noturna": the screen of Windows that has it, before looking for it in whatever is open. null when what is in front already speaks of it, when the request names a program or another device, or when it is about finding something and not about setting it.
        internal static Step Panel(string request, Sight now)
        {
            if (!Method.On("direto")) return null; string t = Talk.Plain(request ?? ""), found = null, name = null; if (Regex.IsMatch(t, @"\b(?:procur\w*|pesquis\w*|busc\w*|busque|ach[ae]|baix\w*|download|sites?|google|internet|celular|telefone|tv|televisao|carro|iphone|android|tablet|roteador|jogo|video)\b|https?:")) return null;
            foreach (string p in Plain_) if (Regex.IsMatch(t, @"\b" + Regex.Escape(p) + @"\b")) { string to = Apps.Panel("configuracoes de " + p); if (to == null) continue; if (found != null && found != to) return null; found = to; name = p; } if (found == null || Apps.Named(request).Count > 0) return null;
            if (!Its(t, name)) return null; if (now != null && now.Shut == null) { List<string> w = Talk.Words(name); Predicate<string> says = delegate(string x) { List<string> has = Talk.Words(Talk.Plain(x ?? "")); return w.TrueForAll(delegate(string y) { return y == "de" || has.Contains(y); }); }; if (says(now.Title) || now.Spots.Exists(delegate(Spot x) { return says(x.Name); })) return null; } return new Step("abrir", found, null);
        }

        // ---- how each site searches, learned from the address it went to
        static readonly object gate = new object(); static Dictionary<string, string> known = new Dictionary<string, string>(); static string path; internal const string File_ = "buscas.json";
        /// Beside what else it learned. null: only while the program is open.
        internal static void Use(string routines)
        {
            string f = string.IsNullOrEmpty(routines) ? null : Path.Combine(Path.GetDirectoryName(routines) ?? "", File_); if (f == null) return; lock (gate) { bool late = f == path && Store.Shut(f); if (f == path && (!late || (DateTime.UtcNow - tried).TotalMinutes < 2)) return; Dictionary<string, string> since = late ? known : new Dictionary<string, string>(); tried = DateTime.UtcNow; path = f; known = new Dictionary<string, string>(); try { if (File.Exists(f)) known = Store.Js().Deserialize<Dictionary<string, string>>(Store.Text(f)) ?? known; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } foreach (KeyValuePair<string, string> x in since) known[x.Key] = x.Value; }
        }
        static DateTime tried; /* when it did not open, it is asked for again a little later */
        internal static void Forget() { lock (gate) { known = new Dictionary<string, string>(); path = null; } }
        static string Label(string host) { string[] p = Guard.Site(host).Split('.'); return p[0]; }
        /// The address with a place for the words, when the text that was typed is one of its values. Nothing else of the address stays: it may be of the person. null when the text is not there.
        internal static string Shape(string address, string text)
        {
            string want = Talk.Plain(text ?? "").Trim(); if (want.Length < 2 || want.Length > 60 || string.IsNullOrEmpty(address)) return null; string a = Regex.IsMatch(address, "^https?://", RegexOptions.IgnoreCase) ? address : "https://" + address; Uri u; if (!Uri.TryCreate(a, UriKind.Absolute, out u) || u.Host.IndexOf('.') < 0 || u.UserInfo != "" || !u.IsDefaultPort || u.AbsolutePath.Length > 60 || !Common.IsMatch(u.AbsolutePath)) return null;
            foreach (string pair in u.Query.TrimStart('?').Split('&')) { int i = pair.IndexOf('='); if (i < 1 || !Regex.IsMatch(pair.Substring(0, i), @"^[A-Za-z_-]{1,24}$")) continue; string v; try { v = Uri.UnescapeDataString(pair.Substring(i + 1).Replace('+', ' ')); } catch (UriFormatException) { continue; } if (Talk.Plain(v).Trim() == want) return Regex.IsMatch(pair.Substring(0, i), @"^(?:q|qs|k|s|w|st|kw|_nkw|ntt|term|text|texto|palavras?|field-keywords)$|quer|search|busc|pesq|keyw", RegexOptions.IgnoreCase) ? "https://" + u.Host + u.AbsolutePath + "?" + pair.Substring(0, i) + "={0}" : null; } return null;
        }
        /// Only names that every site uses for a search. Any other piece of a path may be the name of the person, and is not written down.
        static readonly Regex Common = new Regex(@"^/?(?:(?:[a-z]{1,2}|[a-z]{2}-[a-z]{2}|search\w*|catalogsearch|busca\w*|pesquisa\w*|procura\w*|results?|resultados?|list|lista|find|index|catalog\w*|products?|produtos?|shop|loja|store|items?|itens|sch|web|all|todos)(?:\.(?:html?|php|aspx?|jsp))?(?:/|$))*$", RegexOptions.IgnoreCase);
        /// A window that the person opened so that nothing of it is kept.
        internal static bool Hidden(Sight s) { Predicate<string> says = delegate(string x) { return Regex.IsMatch(Talk.Plain(x ?? ""), @"\b(?:inprivate|incognito|anonim[ao]|navegacao priva(?:da|tiva)|private (?:browsing|window)|janela priva(?:da|tiva)|privativ[ao])\b|\(private\)"); }; return says(s.Title) || s.Spots.Exists(delegate(Spot x) { return x.Kind != "texto" && x.Kind != "link" && x.Kind != "item" && x.Name.Length < 40 && says(x.Name); }); }
        /// After something was typed in a page and the page went somewhere else in the same site.
        internal static void Learn(Sight before, Sight now, string typed)
        {
            if (!Method.On("direto") || before == null || now == null || before.Shut != null || now.Shut != null || !Guard.Browser(now.App) || before.Address == now.Address || Guard.Host(before.Address) == "" || Guard.Site(Guard.Host(before.Address)) != Guard.Site(Guard.Host(now.Address)) || Hidden(before) || Hidden(now)) return; string s = Shape(now.Address, typed); if (s == null) return; string host = Guard.Host(s), name = Label(host); if (name.Length < 4 || Guard.Shut("chrome", "", s, null) != null) return;
            lock (gate) { string had; if (known.TryGetValue(name, out had) && had == s) return; if (known.Count >= 60) known.Clear(); known[name] = s; if (path != null) Store.Write(path, Store.Js().Serialize(known), true); } Method.Did("direto");
        }
        /// "loja tal": the address of its search, when it was seen before.
        internal static string Site(string name, string query)
        {
            if (string.IsNullOrEmpty(query) || !Method.On("direto")) return null; string whole = Regex.Replace(Talk.Plain(name ?? "").Trim(), "^(?:o |a )", ""); foreach (string n in new string[] { whole, Regex.Replace(whole, "^(?:site|pagina|loja) (?:d[aeo] )?", "") }) { string k = n.Replace(" ", "").Replace("-", ""); if (k.Length < 4 || n == whole && n.IndexOf(' ') < 0) continue; /* "na casa" is a place in the house, "no site da casa" is a site */ lock (gate) foreach (KeyValuePair<string, string> p in known) if (p.Key.Replace("-", "") == k) return p.Value.Replace("{0}", Uri.EscapeDataString(query)); } return null;
        }
    }

    public sealed partial class Runner
    {
        bool opened_; // the address went to a tab of its own, and the enter that comes right after it has nothing left to confirm
        /// The last text that was written, when the last thing done was to confirm it: with a key, or with a click.
        string Typed_() { for (int i = done.Count - 1; i >= 0 && i >= done.Count - 3; i--) if (done[i].Verb == "escrever" && !done[i].Code) return done[i].Text; return null; }
    }
}
