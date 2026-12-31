using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// Somebody who makes the AI. Gemini is spoken to in its own form; everyone else in the form that OpenAI started and the
    /// others copied, which is also the one of the programs that run a model on this computer.
    public sealed class Maker
    {
        public readonly string Id, Name, Home, Keys, About; public readonly bool Local; Maker(string id, string name, string home, string keys, bool local, string about) { Id = id; Name = name; Home = home; Keys = keys; Local = local; About = about; }
        public static readonly Maker[] All = {
            new Maker("gemini", "Google Gemini", null, "https://aistudio.google.com/apikey", false, Lang.T("Tem chave gratuita, busca na web e voz natural.")),
            new Maker(Motor.Id, Lang.T("Direto no seu computador"), "", null, true, Lang.T("Grátis, sem chave e sem internet. Nada sai do computador.")),
            new Maker("openrouter", "OpenRouter", "https://openrouter.ai/api/v1/", "https://openrouter.ai/keys", false, Lang.T("Uma chave só para modelos de várias empresas.")),
            new Maker("openai", "OpenAI", "https://api.openai.com/v1/", "https://platform.openai.com/api-keys", false, Lang.T("Os modelos do ChatGPT, cobrados por uso.")),
            new Maker("groq", "Groq", "https://api.groq.com/openai/v1/", "https://console.groq.com/keys", false, Lang.T("Modelos abertos com resposta muito rápida.")),
            new Maker("opencode", "OpenCode Zen", "https://opencode.ai/inference/openai/v1/", "https://opencode.ai/auth", false, Lang.T("Modelos escolhidos para agentes, cobrados por uso.")),
            new Maker("opencode-go", "OpenCode Go", "https://opencode.ai/inference/go/openai/v1/", "https://opencode.ai/auth", false, Lang.T("Assinatura do OpenCode, com limite de uso por período.")),
            new Maker("ollama", Lang.T("Ollama, neste computador"), "http://localhost:11434/v1/", null, true, Lang.T("Nada sai do computador. Usa a placa de vídeo enquanto responde.")),
            new Maker("lmstudio", Lang.T("LM Studio, neste computador"), "http://localhost:1234/v1/", null, true, Lang.T("Nada sai do computador. Ligue o servidor local no LM Studio.")),
            new Maker("other", Lang.T("Outro endereço"), "", null, false, Lang.T("Qualquer serviço que fale o formato da OpenAI.")) };
        /// What each one is good for and what it is not, in facts that can be checked: how it charges, what goes with it, what it lacks here. A number only where it was measured.
        static readonly Dictionary<string, string> Uses = new Dictionary<string, string> {
            { "gemini", Lang.T("Boa para começar: tem chave gratuita, e é a única com busca na web e voz natural. Nem tão boa para usar o dia todo de graça: a chave gratuita tem limite por dia.") },
            { Motor.Id, Lang.T("Boa para o que é particular e para quando falta internet. Nem tão boa em placa com pouca memória, onde fica lenta, nem durante um jogo.") },
            { "openrouter", Lang.T("Boa para trocar de modelo sem criar outra conta: é o serviço que informa o preço de cada resposta. Nem tão boa para quem não quer pagar por uso.") },
            { "openai", Lang.T("Boa para quem já tem crédito na API da OpenAI. A assinatura do ChatGPT não vale aqui.") },
            { "groq", Lang.T("Boa para respostas rápidas. Nem tão boa para conversas longas na conta gratuita, que tem limite por minuto.") },
            { "opencode", Lang.T("Boa para comparar modelos feitos para agentes com uma chave só. Nem tão boa para quem não quer pagar por uso.") },
            { "opencode-go", Lang.T("Boa para quem já assina. É feita para agentes de programação: confira nas regras deles se o seu uso cabe.") },
            { "ollama", Lang.T("Boa para quem já tem modelos nele. Nem tão boa durante um jogo: o Box Box não consegue tirar ele da placa.") },
            { "lmstudio", Lang.T("Boa para quem já tem modelos nele. Nem tão boa durante um jogo: o Box Box não consegue tirar ele da placa.") },
            { "other", Lang.T("Boa para um serviço seu ou da sua empresa. O Box Box não conhece os limites nem o preço dele.") } };
        [ScriptIgnore] public string Suits { get { return Uses[Id]; } }
        /// How one place of the line did in our test. The program only has the measure of the automatic order of Gemini and of some models of this computer.
        internal static string Tested(Place x)
        {
            if (x.Maker == Motor.Id) { Gguf g = Array.Find(Gguf.Shelf_, delegate(Gguf y) { return y.Id == x.Model; }); return g == null ? Lang.T("Ainda não testado usando o computador.") : g.Worth; }
            return x.Maker == "gemini" && x.Model == null ? Lang.T("Usando o computador, a ordem automática terminou 85 de 100 pedidos no nosso teste, em telas de exemplo, e em 2 disse que terminou sem ter terminado.") : Lang.T("Ainda não testado usando o computador.");
        }
        public static Maker Get(string id) { return Array.Find(All, delegate(Maker m) { return m.Id == id; }) ?? All[0]; }
    }

    /// Which AI the user chose, and the one that takes over when it fails. The keys are in files of their own, encrypted.
    public sealed class Thinker
    {
        public const string File_ = "ia.json"; public string Use { get; set; } public string Draws { get; set; } /* who draws, once the person has said it */ public string Address { get; set; } public Dictionary<string, string> Models { get; set; } public string Shelf { get; set; } public bool InGame { get; set; } // Shelf: another folder for the models of this computer; InGame: answer with them even with a game open
        /// Who comes after the chosen one, in order; what each may spend; and in which situations the next takes over.
        public List<Place> Next { get; set; } public Dictionary<string, Bound> Bounds { get; set; } public Swap Rules { get; set; }
        /// The first of the others. Files from before the line had only this one, and it becomes the second of the line.
        public string Spare { get { return Next == null || Next.Count == 0 ? null : Next[0].Maker; } set { if (value == Spare) return; if (Next == null) Next = new List<Place>(); if (value == null) { Next.Clear(); return; } Place s = Next.Find(delegate(Place x) { return x != null && x.Maker == value; }); if (s != null) Next.Remove(s); Next.Insert(0, s ?? new Place(value, null)); } }
        public Thinker() { Repair(); }
        void Repair()
        {
            Use = Maker.Get(Use).Id; if (Models == null) Models = new Dictionary<string, string>(); if (Rules == null) Rules = new Swap(); Rules.Repair(); if (Bounds == null) Bounds = new Dictionary<string, Bound>(); foreach (string k in new List<string>(Bounds.Keys)) { Bound b = Bounds[k]; if (b == null || b.Tokens <= 0 && b.Cost <= 0 && !b.Eyes) Bounds.Remove(k); }
            if (Next == null) Next = new List<Place>(); HashSet<string> had = new HashSet<string> { new Place(Use, Model(Use)).Key }; Next.RemoveAll(delegate(Place x) { return x == null || x.Maker == null || Maker.Get(x.Maker).Id != x.Maker || !had.Add(Whole(x).Key); }); if (Next.Count > 11) Next.RemoveRange(11, Next.Count - 11);
        }
        Place Whole(Place x) { return new Place(x.Maker, x.Model ?? (x.Maker == "gemini" ? null : Model(x.Maker))); }
        /// The whole line, the chosen one first, each with its model.
        public List<Place> Seats() { List<Place> l = new List<Place> { new Place(Use, Model(Use)) }; foreach (Place x in Next) l.Add(Whole(x)); return l; }
        /// Puts the line in this order. The first is who thinks.
        public void Line(List<Place> l) { if (l.Count == 0) return; Use = l[0].Maker; if (l[0].Model == null) Models.Remove(Use); else Models[Use] = l[0].Model; Next = l.GetRange(1, l.Count - 1); }
        /// Another model in the same place of the line, with what was allowed to the old one; without an old one, at the end of the line.
        internal void Trade(string old, Place x)
        {
            List<Place> n = Seats(); int at = old == null ? -1 : n.FindIndex(delegate(Place y) { return y.Key == old; }); if (at < 0) { n.Add(x); Line(n); return; } bool same = n[at].Maker == x.Maker; n[at] = x; Bound b; if (same && old != x.Key && Bounds.TryGetValue(old, out b)) { Bounds.Remove(old); Bounds[x.Key] = b; } if (Rules.Talk == old) Rules.Talk = x.Key; if (Rules.Agent == old) Rules.Agent = x.Key; if (Rules.Image == old) if (same) Rules.Image = x.Key; else Looks(null); Line(n);
        }
        /// Who gets the requests with a picture first; null: the order of the line. Choosing one lets it get pictures, and leaving it takes that back: nobody keeps seeing the screen because it was chosen once.
        public void Looks(string key) { string had = Rules.Image; if (had == key) return; if (had != null && Bounds.ContainsKey(had)) Bounds[had].Eyes = false; Rules.Image = key; if (key == null) return; Bound b = Bound(key); b.Eyes = true; Bounds[key] = b; }
        public Bound Bound(string key) { Bound b; return Bounds.TryGetValue(key, out b) ? b : new Bound(); }
        /// Does this one answer without anything leaving the computer?
        internal bool Here(string id) { if (Maker.Get(id).Local) return true; Uri u; return id == "other" && Uri.TryCreate(Address ?? "", UriKind.Absolute, out u) && u.IsLoopback; }
        /// Who takes over when the chosen one fails: only the one the user picked. "Nenhuma" is nobody: a small model working in silence in the place of the chosen one is worse than an error.
        [System.Web.Script.Serialization.ScriptIgnore] public string Second { get { return Spare; } }
        public string Model(string id) { string m; return Models.TryGetValue(id, out m) && !string.IsNullOrEmpty(m) ? m : null; }
        static string folder; static Thinker now; static DateTime stamp; internal static string Lost; /* why the choice could not be read; null when it was */ static readonly object gate = new object();
        public static void Look(string where) { lock (gate) { folder = where; now = null; Lost = null; } }
        public static Thinker Now
        {
            get { lock (gate) { if (folder == null) return now ?? (now = new Thinker()); string f = Path.Combine(folder, File_); try { DateTime t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; if (now != null && t == stamp) return now; Thinker c = t == DateTime.MinValue ? new Thinker() : Store.Js().Deserialize<Thinker>(Store.Text(f)) ?? new Thinker(); c.Repair(); now = c; stamp = t; Lost = null; } catch (IOException) { Lost = Unread.Why(f); } catch (UnauthorizedAccessException) { Lost = Unread.Why(f); } catch (ArgumentException) { Lost = Broken; } catch (InvalidOperationException) { Lost = Broken; } return now ?? (now = new Thinker()); } }
        }
        static readonly string Broken = Lang.T("O arquivo ia.json está estragado. Ele continua no lugar, e uma escolha nova só é gravada depois de guardar uma cópia dele.");
        public static bool Edit(Action<Thinker> change) { Thinker had = Now; if (Lost != null) { if (Lost != Broken) return false; try { File.Copy(Path.Combine(folder, File_), Path.Combine(folder, "ia-estragado.json"), true); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } } Thinker c = Store.Js().Deserialize<Thinker>(Store.Js().Serialize(had)); change(c); c.Repair(); if (had.Address != c.Address) Relief.FreeAll("other"); /* another address is another service: what the old one refused does not count */ lock (gate) { if (folder == null) { now = c; return true; } bool ok = Store.Write(Path.Combine(folder, File_), Store.Js().Serialize(c)); now = null; return ok; } }

        // ---- the keys of the others; the one of Gemini is with Ai
        /// Each service writes its keys in its own way: the key of one pasted in the place of another is seen at once. null when it looks right.
        internal static string Odd(string id, string key) { key = (key ?? "").Trim(); string from = id == "openrouter" ? "sk-or-" : id == "groq" ? "gsk_" : id == "openai" ? "sk-" : null; return from == null || key.StartsWith(from) && !(id == "openai" && key.StartsWith("sk-or-")) ? null : Lang.T("Essa chave não parece ser daqui: as de ") + Maker.Get(id).Name.Split(',')[0] + Lang.T(" começam com ") + from + Lang.T(". Confira se copiou a certa."); }
        static string KeyFile(string id) { return folder == null ? null : Path.Combine(folder, "chave-" + id + ".dat"); }
        public static string Key(string id) { string f = KeyFile(id); if (f == null) return null; try { return File.Exists(f) ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(f), null, DataProtectionScope.CurrentUser)) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (CryptographicException) { return null; } }
        public static bool Keep(string id, string value) { Relief.FreeAll(id); if (id == "gemini") return Ai.Keep(value); string f = KeyFile(id); if (f == null) return false; try { value = (value ?? "").Trim(); if (value == "") File.Delete(f); else Store.Put(f, ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser), false); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (CryptographicException) { return false; } }
        public static bool Has(string id) { string f = id == "gemini" ? folder == null ? null : Path.Combine(folder, Ai.KeyName) : KeyFile(id); return f != null && File.Exists(f); }
        /// Can this one answer now? A local one needs no key, only a model.
        public bool Able(string id) { return Able(new Place(id, Model(id))); }
        public bool Able(Place x) { Maker m = Maker.Get(x.Maker); return m.Id == "gemini" ? Ai.Google : x.Model != null && (m.Id == Motor.Id ? Other.Fake != null || Motor.Here && Gguf.Get(x.Model) != null : m.Local || (m.Id == "other" ? Allowed(Address) : Has(m.Id))); }
        /// Without encryption only to this computer or to the home network: a key would travel in the open.
        public static bool Allowed(string address)
        {
            Uri u; if (!Uri.TryCreate(address ?? "", UriKind.Absolute, out u)) return false; if (u.Scheme == "https") return true; if (u.Scheme != "http") return false; if (u.IsLoopback) return true; IPAddress i; return IPAddress.TryParse(u.DnsSafeHost, out i) && !Web.Public(i);
        }
        public string Home(string id) { string h = id == "other" ? Address ?? "" : id == Motor.Id ? Motor.Address : Maker.Get(id).Home; return h.EndsWith("/") ? h : h + "/"; }
    }

    /// The conversation with every AI that is not Gemini. What comes in and out is in the form the rest of the program already
    /// uses, so everything the assistant and the agent do works with any of them.
    static class Other
    {
        /// Replaced by the tests: the whole address where the current maker answers.
        internal static string Fake;
        static readonly string Talk_ = Guid.NewGuid().ToString("N");
        static HttpWebRequest Open(string id, string model, string path, int ms)
        {
            Thinker c = Thinker.Now; bool own = id == Motor.Id && Fake == null; if (own) { System.Diagnostics.Stopwatch opens = System.Diagnostics.Stopwatch.StartNew(); Motor.Ready(model); if (Haste.Now != null) Haste.Now.Back(opens.ElapsedMilliseconds); } string home = Fake ?? c.Home(id); if (Fake == null && id == "other" && !Thinker.Allowed(home)) throw new AiError(-4); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q; try { q = (HttpWebRequest)WebRequest.Create(home + path); } catch (UriFormatException) { throw new AiError(-4); } catch (NotSupportedException) { throw new AiError(-4); }
            q.Timeout = q.ReadWriteTimeout = ms; q.UserAgent = "Mozilla/5.0"; if (id.StartsWith("opencode")) { q.UserAgent = "BoxBox/" + Renew.Mine; q.Headers["x-opencode-session"] = Talk_; } /* they ask every program to say its own name and which conversation it is */ q.AllowAutoRedirect = false; q.Proxy = Maker.Get(id).Local ? null : q.Proxy; q.ServicePoint.Expect100Continue = false; q.ServicePoint.UseNagleAlgorithm = false; string k = own ? Motor.Key : Thinker.Key(id); if (!string.IsNullOrEmpty(k)) q.Headers["Authorization"] = "Bearer " + k; else if (!Maker.Get(id).Local && id != "other") throw new AiError(-1); return q;
        }
        static AiError Wrong(string id, WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; if (r == null) return new AiError(e.Status == WebExceptionStatus.Timeout ? -3 : 0); string body = ""; try { using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) body = t.ReadToEnd(); } catch (IOException) { } catch (WebException) { } if (Timed != null) Timed("recusou: " + Spot.Short(body, 900)); AiError no = Quota.Judge(id, (int)r.StatusCode, body, r.Headers); r.Close(); return no; }
        /// Told of each request of this thread, so that whoever is waiting can give up on it.
        [ThreadStatic] internal static Action<HttpWebRequest> Flying;
        internal static string Send(string id, string path, string body, int ms) { return Send(id, Thinker.Now.Model(id), path, body, ms); }
        internal static string Send(string id, string model, string path, string body, int ms)
        {
            Quota.Heard = null; if (Flight.Shut) throw new AiError(-9); HttpWebRequest q = Open(id, model, path, ms); if (Flying != null) Flying(q); Flight.Out(q); try { if (body != null) { q.Method = "POST"; q.ContentType = "application/json"; byte[] b = Encoding.UTF8.GetBytes(body); q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); } using (WebResponse r = q.GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { Quota.Heard = Quota.Read(id, r.Headers); return t.ReadToEnd(); } } catch (WebException e) { throw Wrong(id, e); } catch (IOException) { throw new AiError(0); } finally { Flight.In(q); }
        }
        /// The models this one offers, as it lists them. Nothing here is written by hand, so a new model appears by itself.
        public static List<string> Offered(string id, int ms)
        {
            List<string> l = new List<string>(); if (id == "gemini") return Ai.Offered(ms); if (id == Motor.Id) { foreach (Gguf g in Gguf.Installed()) l.Add(g.Id); return l; } if (id == "openrouter") Send(id, "key", null, ms); /* its list is public: it comes even with a wrong key */ Dictionary<string, object> r; try { r = Ai.Js().DeserializeObject(Send(id, "models", null, ms)) as Dictionary<string, object>; } catch (ArgumentException) { throw new AiError(-2); } catch (InvalidOperationException) { throw new AiError(-2); } foreach (object m in Ai.List(Ai.Get(r, "data"))) { string n = Ai.Get(m, "id") as string; if (n != null && !Regex.IsMatch(n, "embed|whisper|tts|dall-e|image|moderation|rerank|transcribe|realtime|guard", RegexOptions.IgnoreCase)) l.Add(n); } l.Sort(StringComparer.OrdinalIgnoreCase); return l;
        }

        // ---- from the form of the program to theirs
        static object Part(object p) { return Ai.Get(p, "type") as string == "image" ? Ai.Map("type", "image_url", "image_url", Ai.Map("url", "data:" + Ai.Get(p, "mime_type") + ";base64," + Ai.Get(p, "data"))) : (object)Ai.Map("type", "text", "text", Ai.Get(p, "text")); }
        static string Text(object content) { string s = content as string; if (s != null) return s; StringBuilder b = new StringBuilder(); foreach (object p in Ai.List(content)) b.Append(Ai.Get(p, "text") as string); return b.ToString(); }
        internal static List<object> Messages(string system, object input)
        {
            List<object> l = new List<object>(); if (system != null) l.Add(Ai.Map("role", "system", "content", system)); if (input is string) { l.Add(Ai.Map("role", "user", "content", input)); return l; } List<object> parts = new List<object>(), calls = null; foreach (object x in Ai.List(input))
            {
                string kind = Ai.Get(x, "type") as string; if (kind != "function_call") calls = null; if (kind == "text" || kind == "image") parts.Add(Part(x)); else if (kind == "user_input") l.Add(Ai.Map("role", "user", "content", Text(Ai.Get(x, "content")))); else if (kind == "model_output") { string t = Text(Ai.Get(x, "content")); if (t != "") l.Add(Ai.Map("role", "assistant", "content", t)); }
                else if (kind == "function_call") { if (calls == null) { calls = new List<object>(); l.Add(Ai.Map("role", "assistant", "content", null, "tool_calls", calls)); } calls.Add(Ai.Map("id", Ai.Get(x, "id"), "type", "function", "function", Ai.Map("name", Ai.Get(x, "name"), "arguments", Ai.Js().Serialize(Ai.Get(x, "arguments") ?? Ai.Map())))); } else if (kind == "function_result") l.Add(Ai.Map("role", "tool", "tool_call_id", Ai.Get(x, "call_id"), "content", Text(Ai.Get(x, "result"))));
            }
            if (parts.Count > 0) l.Add(Ai.Map("role", "user", "content", parts.Exists(delegate(object p) { return Ai.Get(p, "type") as string != "text"; }) ? (object)parts : Text(parts.ToArray()))); return l;
        }
        /// How much a model of this computer may think before it answers, in tokens. 0: it answers at once. Of this thread only.
        [ThreadStatic] internal static int Deep;
        static Dictionary<string, object> Body(string id, string model, string system, object input, int most, bool stream)
        {
            string moved = null; if (id == Motor.Id && Seats.Way("fim")) system = Seats.Still(system, out moved); List<object> talk = Messages(system, input); Seats.Late(talk, moved); Dictionary<string, object> b = Ai.Map("model", model, "messages", talk); if (stream) { b["stream"] = true; if (id != "other") /* an unknown one may refuse what it does not know: there the use is not informed */ b["stream_options"] = Ai.Map("include_usage", true); } if (id == Motor.Id) { Seats.Sit(b, false); b["temperature"] = .2; if (Deep > 0) { b["chat_template_kwargs"] = Ai.Map("enable_thinking", true); b["thinking_budget_tokens"] = Deep; } } if (most > 0) b[id == Motor.Id && stream ? "max_tokens" : id == "openai" ? "max_completion_tokens" : "max_tokens"] = id == Motor.Id && stream ? most : id == Motor.Id && Deep == 0 ? most + 200 : most + 2500; /* the one in this computer does not think first unless asked to: what it writes past the size of the answer is only a model that lost the thread, for a minute */ return b; // those that think before answering spend part of it on that
        }
        static List<object> Offer(object tools) { List<object> l = new List<object>(); foreach (object t in Ai.List(tools)) l.Add(Ai.Map("type", "function", "function", Ai.Map("name", Ai.Get(t, "name"), "description", Ai.Get(t, "description"), "parameters", Ai.Get(t, "parameters")))); return l; }
        /// The same form, with no room for spaces and line breaks: left free, a model in this computer spends two words in five on them. null when the form has something this does not know how to write.
        static readonly string[] Mute = { "clicar", "duplo", "direito", "somar", "ate", "passar" };
        internal static string Tight(object shape)
        {
            IDictionary<string, object> fields = Ai.Get(shape, "properties") as IDictionary<string, object>; if (fields == null || fields.Count == 0) return null; StringBuilder root = new StringBuilder("root ::= \"{\""), rules = new StringBuilder(); int n = 0; foreach (KeyValuePair<string, object> f in fields)
            {
                if (!Regex.IsMatch(f.Key, "^[a-z_]+$")) return null; string rule = "f" + n, type = Ai.Get(f.Value, "type") as string; object most = Ai.Get(f.Value, "maxLength"); string[] only = Ai.Get(f.Value, "enum") as string[]; root.Append(n++ > 0 ? " \",\" gap" : "").Append(" \"\\\"" + f.Key + "\\\":\" gap " + rule); /* one space is allowed where the model is used to it: without it, it writes a colon inside the text and loses the thread */ rules.Append("\n" + rule + " ::= ");
                if (only != null) { for (int i = 0; i < only.Length; i++) { if (!Regex.IsMatch(only[i], @"^[\w .-]+$")) return null; rules.Append((i > 0 ? " | " : "") + "\"\\\"" + only[i] + "\\\"\""); } } else if (type == "string") rules.Append("\"\\\"\" char" + (most == null ? "*" : "{0," + most + "}") + " \"\\\"\""); else if (type == "integer") rules.Append("\"0\" | \"-\"? [1-9] [0-9]{0,8}"); else if (type == "boolean") rules.Append("\"true\" | \"false\""); else return null;
            }
            string all = root.ToString(); object act = fields.ContainsKey("acao") ? fields["acao"] : null; string[] verbs = act == null ? null : Ai.Get(act, "enum") as string[]; int cut = all.IndexOf(" \"\\\"acao\\\":\" gap f", StringComparison.Ordinal); string last = " \"\\\"texto\\\":\" gap f" + (n - 1);
            if (verbs != null && cut > 0 && all.EndsWith(last)) /* a click needs no text: small models fill it with an explanation that nobody reads, and that takes longer than the click */
            {
                string[] quiet = Array.FindAll(verbs, delegate(string v) { return Array.IndexOf(Mute, v) >= 0; }), rest = Array.FindAll(verbs, delegate(string v) { return Array.IndexOf(Mute, v) < 0; }); Match m = Regex.Match(all.Substring(cut), "^( \"\\\\\"acao\\\\\":\" gap) f\\d+(.*)$"); if (quiet.Length > 0 && rest.Length > 0 && m.Success)
                {
                    string tail = m.Groups[2].Value; Converter<string, string> say = delegate(string v) { return "\"\\\"" + v + "\\\"\""; }; root = new StringBuilder(all.Substring(0, cut) + m.Groups[1].Value + " (quiet" + tail.Substring(0, tail.Length - last.Length) + " \"\\\"texto\\\":\" gap \"\\\"\\\"\" | loud" + tail + ")"); rules.Append("\nquiet ::= " + string.Join(" | ", Array.ConvertAll(quiet, say)) + "\nloud ::= " + string.Join(" | ", Array.ConvertAll(rest, say)));
                }
            }
            return root + " \"}\"" + rules + "\ngap ::= \" \"?\nchar ::= [^\"\\\\\\x00-\\x1F] | \"\\\\\" [\"\\\\/bfnrt] | \"\\\\u\" [0-9a-fA-F] [0-9a-fA-F] [0-9a-fA-F] [0-9a-fA-F]"; /* many models write an accent as a code: without that way out, the letter was replaced by whatever could follow the bar */
        }
        /// Only makes the model read what comes before every question. Nothing is written, counted or shown.
        internal static void Prime(string id, string system, object tools) { if (Thinker.Now.Model(id) == null) return; Dictionary<string, object> b = Body(id, Thinker.Now.Model(id), Lang.En ? English.System_(system) : system, new object[] { Ai.Map("type", "user_input", "content", "Oi") }, 1, false); b["max_tokens"] = 1; b["tools"] = Offer(tools); Send(id, "chat/completions", Ai.Js().Serialize(b), 90000); if (id == Motor.Id && Fake == null) Motor.Touch(); }
        public static Dictionary<string, object> Call(string id, string system, object input, object tools, object format, int most, int ms) { return Call(id, Thinker.Now.Model(id), system, input, tools, format, most, Maker.Get(id).Local ? Math.Max(ms * 4, 60000) : ms); }
        /// ms: exactly how long to wait for it.
        internal static Dictionary<string, object> Call(string id, string which, string system, object input, object tools, object format, int most, int ms)
        {
            if (which == null) throw new AiError(-5); foreach (object t in Ai.List(tools)) if (Ai.Get(t, "type") as string == "google_search") throw new AiError(403); bool plain = false; while (true)
            {
                Dictionary<string, object> b = Body(id, which, system, input, most, false); object shape = Ai.Get(format, "schema"); if (tools != null) b["tools"] = Offer(tools);
                string tight = id == Motor.Id && Deep == 0 && !plain ? Tight(shape) : null; if (tight != null) b["grammar"] = tight; else if (shape != null) if (!plain) b["response_format"] = Ai.Map("type", "json_schema", "json_schema", Ai.Map("name", "resposta", "schema", shape)); else b["messages"] = Messages(system + "\nResponda só com um objeto JSON que siga este esquema, sem mais nada: " + Ai.Js().Serialize(shape), input);
                System.Diagnostics.Stopwatch t_ = System.Diagnostics.Stopwatch.StartNew(); try { Bill.Gate(id); string got = Send(id, which, "chat/completions", Ai.Js().Serialize(b), ms); if (Timed != null) Timed("cru: " + Spot.Short(got, 900)); if (id == Motor.Id && Fake == null) { Motor.Touch(); Motor.Pace(which, got); } Dictionary<string, object> done = Steps(got, id); Bill.Add(id, which, Ai.Get(done, "usage"), t_.ElapsedMilliseconds); return done; } catch (AiError e) { if (e.Code != 400 && e.Code != 422 && (e.Code > 0 || e.Code == -2 || e.Code == -3 || e.Code <= -10)) Bill.Fail(id, which, e.Code); if (e.Code != 400 && e.Code != 422) throw; if (tools != null && Ai.List(tools).Length > 0) { tools = null; continue; } if (shape == null || plain) throw; plain = true; } // not all of them know how to follow a form
            }
        }
        internal static string Clean(string s) { return Regex.Replace(s ?? "", "<think>.*?(?:</think>|$)", "", RegexOptions.Singleline).Trim(); }
        /// Their answer, put in the form of the program.
        internal static Dictionary<string, object> Steps(string json) { return Steps(json, "other"); }
        internal static Dictionary<string, object> Steps(string json, string id)
        {
            object r; try { r = Ai.Js().DeserializeObject(json); } catch (ArgumentException) { throw new AiError(-2); } catch (InvalidOperationException) { throw new AiError(-2); } AiError inside = Quota.Inside(id, r); if (inside != null) throw inside; object[] c = Ai.List(Ai.Get(r, "choices")); if (c.Length == 0) throw new AiError(-2); object m = Ai.Get(c[0], "message"); List<object> steps = new List<object>(); string t = Clean(Ai.Get(m, "content") as string); if (t != "") steps.Add(Ai.Map("type", "model_output", "content", new object[] { Ai.Map("type", "text", "text", t) }));
            foreach (object x in Ai.List(Ai.Get(m, "tool_calls"))) { object f = Ai.Get(x, "function"), g = Ai.Get(f, "arguments"); string s = g as string; if (s != null) try { g = Ai.Js().DeserializeObject(s); } catch (ArgumentException) { g = null; } catch (InvalidOperationException) { g = null; } steps.Add(Ai.Map("type", "function_call", "id", Ai.Get(x, "id") ?? "c" + steps.Count, "name", Ai.Get(f, "name"), "arguments", g as Dictionary<string, object> ?? Ai.Map())); } if (steps.Count == 0) throw new AiError(-2); return Ai.Map("steps", steps.ToArray(), "usage", Ai.Get(r, "usage"));
        }
        /// Line by line, for the agent to act while the rest is still being written.
        internal static Action<string> Timed; // only for the tests: where the time of an answer goes
        public static bool Stream(string id, string system, List<object> input, Action<string> line, Func<bool> stop) { return Stream(id, Thinker.Now.Model(id), system, input, line, stop, 0); }
        /// most: how long the person waits for it before the next one takes over; 0: its own time.
        internal static bool Stream(string id, string which, string system, List<object> input, Action<string> line, Func<bool> stop, int most)
        {
            Quota.Heard = null; if (which == null) throw new AiError(-5); Bill.Gate(id); System.Diagnostics.Stopwatch t_ = System.Diagnostics.Stopwatch.StartNew(); object usage = null; if (Flight.Shut) return false; HttpWebRequest q = Open(id, which, "chat/completions", most > 0 ? most : Maker.Get(id).Local ? 90000 : 20000); Flight.Out(q); try
            {
                q.Method = "POST"; q.ContentType = "application/json"; byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(Body(id, which, system, input.ToArray(), id == Motor.Id ? 400 : 1500, true))); q.ContentLength = b.Length; long open = t_.ElapsedMilliseconds; using (Stream w = q.GetRequestStream()) w.Write(b, 0, b.Length); long sent = t_.ElapsedMilliseconds;
                using (WebResponse r = q.GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { Quota.Heard = Quota.Read(id, r.Headers); if (Timed != null) Timed("preparo " + open + " ms, envio " + sent + ", resposta " + t_.ElapsedMilliseconds); bool deep = false; Ai.Lines l = new Ai.Lines(delegate(string x) { if (x.Contains("<think>")) deep = true; if (!deep) line(x); if (x.Contains("</think>")) { deep = false; x = x.Substring(x.IndexOf("</think>") + 8).Trim(); if (x != "") line(x); } }); string s; while ((s = t.ReadLine()) != null) { if (stop()) { q.Abort(); Bill.Add(id, which, usage, t_.ElapsedMilliseconds); return false; } if (!s.StartsWith("data:")) continue; s = s.Substring(5).Trim(); if (s == "[DONE]") break; if (Timed != null && s.IndexOf("\"timings\"") > 0) Timed(s.Substring(s.IndexOf("\"timings\""))); object d; try { d = Ai.Js().DeserializeObject(s); } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; } usage = Ai.Get(d, "usage") ?? usage; AiError inside = Quota.Inside(id, d); if (inside != null) { Bill.Fail(id, which, inside.Code); throw inside; } object[] c = Ai.List(Ai.Get(d, "choices")); if (c.Length > 0) l.Put(Ai.Get(Ai.Get(c[0], "delta"), "content") as string); } l.End(); Bill.Add(id, which, usage, t_.ElapsedMilliseconds); return true; }
            }
            catch (WebException e) { if (stop()) return false; AiError no_ = Wrong(id, e); Bill.Fail(id, which, no_.Code); throw no_; } catch (IOException) { if (stop()) return false; throw new AiError(0); } finally { Flight.In(q); }
        }
    }
}
