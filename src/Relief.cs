using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One place in the line: a service and one of its models. Without a model: of Gemini, the order the program uses; of the others, the one chosen for that service.
    public sealed class Place
    {
        public string Maker { get; set; } public string Model { get; set; } public Place() { } internal Place(string maker, string model) { Maker = maker; Model = string.IsNullOrEmpty(model) ? null : model; }
        [ScriptIgnore] public string Key { get { return Maker + "/" + Model; } }
        /// What the person calls it.
        [ScriptIgnore] public string Name { get { if (Model == null) return Maker == "gemini" ? Lang.T("Gemini, automático") : BoxBox.Maker.Get(Maker).Name.Split(',')[0]; if (Maker != Motor.Id) return Model; string id = Model; Gguf g = Array.Find(Gguf.Shelf_, delegate(Gguf x) { return x.Id == id; }); return g == null ? id : g.Name; } }
    }
    /// What the person allows to one place of the line, in a day. 0: no ceiling. Eyes: it may get pictures even when who comes first is on this computer.
    public sealed class Bound { public long Tokens { get; set; } public double Cost { get; set; } public bool Eyes { get; set; } }
    /// In which situations the next of the line takes over. One that is off stops the request and says why.
    public sealed class Swap
    {
        public bool Minute { get; set; } public bool Day { get; set; } public bool Down { get; set; } public bool Slow { get; set; } public bool Cap { get; set; } public bool Kind { get; set; } public bool Game { get; set; } public bool Full { get; set; }
        public int Wait { get; set; } // seconds before it is slow; 0: the time that each request already has
        public int Back { get; set; } // when the one that stopped is asked again: 0 as soon as it can, 1 after an hour, 2 the next day, 3 only when told
        public string Talk { get; set; } public string Agent { get; set; } public string Image { get; set; } // who goes first in each kind of request, by its key; null: the order of the line
        public Swap() { Minute = Day = Down = Slow = Cap = Kind = Game = Full = true; }
        internal void Repair() { Wait = Math.Max(0, Math.Min(600, Wait)); Back = Math.Max(0, Math.Min(3, Back)); }
        internal bool On(string why) { return why == "minute" ? Minute : why == "day" ? Day : why == "slow" ? Slow : why == "cap" ? Cap : why == "game" ? Game : why == "full" ? Full : Down; }
        internal string For(string kind, bool pictures) { return pictures && Image != null ? Image : kind == "agent" ? Agent : Talk; }
    }
    /// Who is resting, until when and why. In the file of the running tab, so that the window, the voice and the agent know the same.
    public sealed class Rest { public string Key { get; set; } public string Until { get; set; } public string Why { get; set; } public int Times { get; set; } }
    /// The use of one answer, kept for a minute.
    public sealed class Tick { public string At { get; set; } public string Maker { get; set; } public string Model { get; set; } public long Tokens { get; set; } }
    /// A limit exactly as the service told it. What it did not say is -1 or null, and is shown as not informed.
    public sealed class Quota
    {
        public string Maker { get; set; } public string Model { get; set; } public string Kind { get; set; } public string Per { get; set; } public long Most { get; set; } public long Left { get; set; } public string Until { get; set; } public string At { get; set; } // Kind: requests or tokens; Per: minute, day or null
        public Quota() { Most = Left = -1; }
        /// What came with the last answer of this thread, waiting to be written down with its use.
        [ThreadStatic] internal static List<Quota> Heard;
        static long Whole(string s) { double d; return s != null && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 0 && d < 1e15 ? (long)d : -1; }
        /// "1m26.4s", "120ms", "37", a date or the seconds since 1970: each service has its own way of saying when. -1 when it is none of them.
        internal static double Span(string s, DateTime utc)
        {
            s = (s ?? "").Trim(); if (s == "") return -1; double d; DateTime zero = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc); if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d < 0 ? -1 : d > 1e14 ? -1 : d > 1e11 ? Math.Max(0, d / 1000 - (utc - zero).TotalSeconds) : d > 1e9 ? Math.Max(0, d - (utc - zero).TotalSeconds) : d;
            if (Regex.IsMatch(s, @"^(?:\d+(?:\.\d+)?(?:ms|d|h|m|s))+$")) { double all = 0; foreach (Match m in Regex.Matches(s, @"(\d+(?:\.\d+)?)(ms|d|h|m|s)")) { double n = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); string u = m.Groups[2].Value; all += u == "ms" ? n / 1000 : u == "s" ? n : u == "m" ? n * 60 : u == "h" ? n * 3600 : n * 86400; } return all; }
            DateTime t; return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? Math.Max(0, (t - utc).TotalSeconds) : -1;
        }
        static Quota One(string kind, string per, string most, string left, string reset) { Quota q = new Quota { Kind = kind, Per = per, Most = Whole(most), Left = Whole(left) }; if (q.Most < 0 && q.Left < 0) return null; double s = Span(reset, DateTime.UtcNow); DateTime now = Bill.Clock(); if (s >= 0 && s < 86400 * 62) q.Until = Store.Stamp(now.AddSeconds(Math.Ceiling(s))); q.At = Store.Stamp(now); return q; }
        /// From the headers of any answer, good or bad.
        internal static List<Quota> Read(string maker, NameValueCollection h)
        {
            List<Quota> l = new List<Quota>(); if (h == null) return l; foreach (string k in new string[] { "requests", "tokens" }) { Quota q = One(k, maker == "groq" ? k == "requests" ? "day" : "minute" : null /* Groq writes in its manual which is which; the others are not guessed */, h["x-ratelimit-limit-" + k], h["x-ratelimit-remaining-" + k], h["x-ratelimit-reset-" + k]); if (q != null) l.Add(q); }
            if (l.Count == 0) { Quota q = One("requests", null, h["x-ratelimit-limit"], h["x-ratelimit-remaining"], h["x-ratelimit-reset"]); if (q != null) l.Add(q); } return l;
        }
        /// The model is no longer there, said in the words of each one; the account may not use it; the service took offence at the request; and a way of asking that this model does not know, which is worth another try without it.
        static readonly Regex Gone = new Regex(@"model_not_found|model_decommissioned|decommissioned|not a valid model|no endpoints found for|model [^""]{0,120}(?:does not exist|not found|no longer (?:available|supported))|models/\S+ is not found", RegexOptions.IgnoreCase), Kept_ = new Regex(@"subscription required|data policy|guardrail restriction|terms acceptance|model_terms_required|location is not supported|unsupported_country|not have access to (?:the )?model", RegexOptions.IgnoreCase), Unfit = new Regex(@"no endpoints found that support", RegexOptions.IgnoreCase);
        /// Some answer that all went well and put the refusal in the words, whole or in the middle of what they were writing. null when there is none.
        internal static AiError Inside(string maker, object root)
        {
            object e = Ai.Get(root, "error"); if (e == null) { object[] c = Ai.List(Ai.Get(root, "choices")); e = c.Length == 0 ? null : Ai.Get(c[0], "error"); } if (e == null) return null; int n; if (!int.TryParse(Convert.ToString(Ai.Get(e, "code"), CultureInfo.InvariantCulture), out n) || n < 400 || n > 599) n = 500; List<Quota> had = Heard; AiError no = Judge(maker, n, Ai.Js().Serialize(Ai.Map("error", e)), null); if (Heard == null || Heard.Count == 0) Heard = had; return no;
        }
        static readonly Regex Daily_ = new Regex(@"per[-_ ]?day|daily|\b[RT]PD\b|insufficient_quota|insufficient credits", RegexOptions.IgnoreCase), Full_ = new Regex(@"exceed_context_size|context_length_exceeded|maximum context length|context (?:window|size|length)[^""]{0,80}(?:exceed|full|too long)|exceed(?:s|ed)? [^""]{0,30}context (?:window|size|length)|token count[^""]{0,80}exceeds|prompt is too long", RegexOptions.IgnoreCase);
        /// The refusal of a service, understood: which limit it was, for how long, or that the conversation does not fit in the model.
        internal static AiError Judge(string maker, int code, string body, NameValueCollection h)
        {
            body = body ?? ""; List<Quota> l = Read(maker, h); if (code == 413 /* too large to be taken, whatever the words */ || code >= 400 && code != 429 && Full_.IsMatch(body)) { Heard = l; return new AiError(-10); } if (code == 400 && body.Contains("API_KEY_INVALID")) code = 401; else if (code == 404 && Unfit.IsMatch(body)) code = 400; else if ((code == 400 || code == 403 || code == 404) && Kept_.IsMatch(body)) code = -13; else if (code == 400 && Gone.IsMatch(body)) code = 404;
            else if (code == 403) { object meta = Ai.Get(Ai.Get(Root(body), "error"), "metadata"); if (Ai.Get(meta, "limit_source") != null) code = 402; /* the ceiling put on this key, in the site of the service */ else if (Ai.List(Ai.Get(meta, "reasons")).Length > 0) code = -14; } AiError e = new AiError(code); if (code != 429 && code != 402) { Heard = l; return e; }
            Match own = Regex.Match(body, "\"X-RateLimit-Limit\"\\s*:\\s*\"?(\\d+)[^{}]*?\"X-RateLimit-Reset\"\\s*:\\s*\"?(\\d+)", RegexOptions.IgnoreCase); if (own.Success && l.Count == 0) { Quota q = One("requests", null, own.Groups[1].Value, "0", own.Groups[2].Value); if (q != null) l.Add(q); }
            object root = Root(body); bool named = false; Words = Scrub(Ai.Get(Ai.Get(root, "error"), "message") as string ?? body); foreach (object d in Ai.List(Ai.Get(Ai.Get(root, "error"), "details"))) foreach (object v in Ai.List(Ai.Get(d, "violations"))) { string id = Ai.Get(v, "quotaId") as string ?? ""; named |= id.Contains("PerDay"); string metric = Ai.Get(v, "quotaMetric") as string ?? ""; Quota q = One(Regex.IsMatch(metric + id, "token", RegexOptions.IgnoreCase) ? "tokens" : "requests", id.Contains("PerDay") ? "day" : id.Contains("PerMinute") ? "minute" : null, Convert.ToString(Ai.Get(v, "quotaValue"), CultureInfo.InvariantCulture), "0", null); if (q != null) l.Add(q); }
            e.Daily = code == 402 || Daily_.IsMatch(body); double wait = h == null ? -1 : Span(h["Retry-After"], DateTime.UtcNow); if (wait < 0) { Match m = Regex.Match(body, "\"retryDelay\"\\s*:\\s*\"([\\d.]+)"); if (!m.Success) m = Regex.Match(body, @"(?:retry|try again) (?:in|after) ((?:\d+(?:\.\d+)?(?:ms|d|h|m|s))+)", RegexOptions.IgnoreCase); if (m.Success) wait = Span(m.Groups[1].Value, DateTime.UtcNow); } if (code == 429 && maker == "gemini" && e.Daily && !named) { e.Daily = false; if (wait < 0) wait = 59; } /* the word "day" somewhere in its text is not the limit of the day: the same model answered seconds after being taken for finished until tomorrow. Only the name of the quota says it */ if (wait < 0 || e.Daily) foreach (Quota q in l) if (q.Left == 0 && q.Until != null) wait = Math.Max(wait, (Store.Time(q.Until) - Bill.Clock()).TotalSeconds);
            if (e.Daily && maker == "gemini") wait = Midnight(DateTime.UtcNow); /* its manual: the limit of the day starts again at midnight in the Pacific */ if (wait > 3600) e.Daily = true; e.Pause = wait < 0 ? 0 : (int)Math.Min(86400 * 31, Math.Ceiling(wait) + 1); foreach (Quota q in l) if (q.Left == 0 && q.Until == null && e.Pause > 0) q.Until = Store.Stamp(Bill.Clock().AddSeconds(e.Pause)); Heard = l; return e;
        }
        /// What the last refusal of this thread said, to be written down with it: without that nobody can tell later which limit it was. Nothing that looks like a key stays in it.
        [ThreadStatic] internal static string Words;
        internal static string Scrub(string s) { return Spot.Short(Regex.Replace(Regex.Replace(s ?? "", @"\b(?:AIza|sk-|gsk_|AQ\.)\S+|[A-Za-z0-9_\-]{32,}|\b\d{9,}\b", "…"), @"\s+", " ").Trim(), 300); }
        static object Root(string body) { object root = null; try { root = Ai.Js().DeserializeObject(body); } catch (ArgumentException) { } catch (InvalidOperationException) { } object[] many = Ai.List(root); return many.Length > 0 ? many[0] : root; }
        internal static double Midnight(DateTime utc) { try { DateTime there = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time")); return (there.Date.AddDays(1) - there).TotalSeconds; } catch (TimeZoneNotFoundException) { return 3600; } catch (InvalidTimeZoneException) { return 3600; } }
    }

    /// The line of AIs. Each request goes to the first that can take it; the next one only enters in the situations the person left on, and the answer says who gave it and why.
    static class Relief
    {
        internal delegate T Ask_<T>(Place seat, object input, int most, bool alone);
        /// Only the ones of this computer may answer what this thread asks: nobody asked for it, so it does not leave.
        [ThreadStatic] internal static bool Inside;
        /// "agent" while the agent works: what it checks along the way is part of the same job.
        internal static volatile string Working;
        internal sealed class Said { public string Who, Why; public Place Once; /* the warning in it is given only once */ public bool Stood; /* in the place of another one */ internal string Line { get { return Who + "." + (Why == null ? "" : " " + Why + "."); } } }
        [ThreadStatic] static Said mine; internal static Said Mine { get { return mine; } set { mine = value; } } internal static volatile Said Last; /* Gave: who answered the last request of this thread */ [ThreadStatic] internal static Place Gave;

        // ---- why, and for how long
        internal static string Why(AiError e) { return e.Code == -7 ? "game" : e.Code == -6 || e.Code == -11 ? "cap" : e.Code == -3 ? "slow" : e.Code == -10 ? "full" : e.Code == 402 || e.Code == 429 && e.Daily ? "day" : e.Code == 429 ? "minute" : e.Code == 401 || e.Code == 403 ? "key" : e.Code == 404 ? "gone" : e.Code == -13 ? "plan" : e.Code == -14 ? "rules" : "down"; }
        internal static string Word(string why) { return why == "minute" ? Lang.T("limite de uso") : why == "day" ? Lang.T("limite do dia ou do crédito") : why == "slow" ? Lang.T("demorou demais") : why == "cap" ? Lang.T("chegou ao teto que você pôs") : why == "game" ? Lang.T("espera o jogo fechar") : why == "full" ? Lang.T("a conversa não cabe nela") : why == "eyes" ? Lang.T("não tem permissão para receber imagens") : why == "sight" ? Lang.T("não entende imagens") : why == "key" ? Lang.T("a chave foi recusada") : why == "gone" ? Lang.T("o modelo saiu do serviço") : why == "plan" ? Lang.T("a sua conta não tem acesso a este modelo") : why == "rules" ? Lang.T("o serviço não aceitou este pedido") : Lang.T("não respondeu direito"); }
        /// Until when it rests. What only has to do with this request, like a conversation that is too long, is no reason to rest.
        internal static DateTime? Until(AiError e, int times, int back, DateTime now)
        {
            string why = Why(e); if (why == "game" || why == "full" || why == "cap" || why == "rules" || e.Code == -2) return null; DateTime t = why == "minute" ? now.AddSeconds(Math.Max(e.Pause > 0 ? e.Pause : 60, times < 2 ? 0 : Math.Min(3600, 60 << Math.Min(6, 2 * (times - 1))))) /* refused again and again with no answer in between: it is a longer limit than it says */ : why == "day" ? now.AddSeconds(e.Pause > 0 ? e.Pause : 3600) : e.Code == 0 ? now.AddSeconds(20) : why == "key" || why == "gone" || why == "plan" ? now.AddHours(1) /* time does not fix it: a new key, or another model, calls it back at once */ : e.Pause > 0 ? now.AddSeconds(e.Pause) : Ai.Back_(now, e.Code, times);
            DateTime least = back == 1 ? now.AddHours(1) : back == 2 ? now.Date.AddDays(1) : back == 3 ? new DateTime(9999, 1, 1) : now; return t > least ? t : least;
        }
        static readonly Dictionary<string, Rest> loose = new Dictionary<string, Rest>(); // when there is no folder to write in
        internal static Rest Kept(string key) { Rest r; lock (loose) if (loose.TryGetValue(key, out r)) return r; return Bill.Now.Rests.Find(delegate(Rest x) { return x.Key == key; }); }
        /// Resting right now, or null.
        internal static Rest Of(string key) { Rest r = Kept(key); return r != null && Store.Time(r.Until) > Bill.Clock() ? r : null; }
        internal static void Put(Rest r) { bool ok = Bill.Edit(delegate(Bill b) { b.Rests.RemoveAll(delegate(Rest x) { return x.Key == r.Key; }); b.Rests.Add(r); }); lock (loose) if (ok) loose.Remove(r.Key); /* what was kept apart while the file was busy is older */ else loose[r.Key] = r; }
        /// It answered, or the person called it back.
        internal static void Free(string key) { lock (loose) loose.Remove(key); if (Bill.Now.Rests.Exists(delegate(Rest x) { return x.Key == key; })) Bill.Edit(delegate(Bill b) { b.Rests.RemoveAll(delegate(Rest x) { return x.Key == key; }); }); }
        /// A new key: what the old one was refused does not count.
        internal static void FreeAll(string maker) { lock (loose) foreach (string k in new List<string>(loose.Keys)) if (k.StartsWith(maker + "/")) loose.Remove(k); if (Bill.Now.Rests.Exists(delegate(Rest x) { return x.Key.StartsWith(maker + "/"); })) Bill.Edit(delegate(Bill b) { b.Rests.RemoveAll(delegate(Rest x) { return x.Key.StartsWith(maker + "/"); }); }); }
        internal static void Forget() { lock (loose) loose.Clear(); lock (owner) owner.Clear(); lock (signed) signed.Clear(); mine = Last = null; }
        internal static string Hour(string until) { DateTime t = Store.Time(until), now = Bill.Clock(); return t.Year > 9000 ? Lang.T("você chamar de volta") : t.Date == now.Date ? Clock.Hour(t) : t.ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.') + ", " + Clock.Hour(t); }

        // ---- before asking
        /// The ceiling the person put, or the game that is open. null: it may be asked.
        internal static AiError Barred(Thinker c, Place x)
        {
            if (x.Maker == Motor.Id && !c.InGame && Motor.Playing()) return new AiError(-7); Bound b = c.Bound(x.Key); if (b.Tokens <= 0 && b.Cost <= 0) return null; Used u = Bill.Now.Day(x.Maker, x.Model); return b.Tokens > 0 && u.In + u.Out >= b.Tokens || b.Cost > 0 && u.Cost >= b.Cost ? new AiError(-11) : null;
        }
        internal static bool Pictures(object input) { return Array.Exists(Ai.List(input), delegate(object x) { return Ai.Get(x, "type") as string == "image"; }); }
        /// Only of the models of this computer it is known for sure that they do not see.
        internal static bool Sees(Place x) { if (x.Maker != Motor.Id) return true; Gguf g = Gguf.Get(x.Model); return g != null && g.Sees; }
        /// Is there anybody in the line that may get a picture and understands it?
        internal static bool Sight(Thinker c) { List<Place> l = c.Seats(); if (Sees(l[0])) return true; if (!c.Rules.Kind) return false; bool home = c.Here(l[0].Maker); for (int i = 1; i < l.Count; i++) if (c.Able(l[i]) && Sees(l[i]) && (!home || c.Here(l[i].Maker) || c.Bound(l[i].Key).Eyes)) return true; return false; }
        /// Who would take a request of this kind now, without asking anybody.
        internal static Place Front(string kind)
        {
            Thinker c = Thinker.Now; List<Place> l = Line(c, kind, false); foreach (Place x in l) { if (l.Count > 1) { Rest r = Of(x.Key); if (r != null && c.Rules.On(r.Why)) continue; AiError e = Barred(c, x); if (e != null && c.Rules.On(Why(e))) continue; } return x; } return l[0];
        }
        /// The first of the person always stays, even without a key, for the reason to be told. The others only when they are ready.
        static List<Place> Line(Thinker c, string kind, bool pictures)
        {
            List<Place> l = c.Seats(); for (int i = l.Count - 1; i > 0; i--) if (!c.Able(l[i])) l.RemoveAt(i); if (Inside) l.RemoveAll(delegate(Place x) { return !c.Here(x.Maker); }); string want = c.Rules.Kind ? c.Rules.For(kind, pictures) : null; int at = want == null ? -1 : l.FindIndex(delegate(Place x) { return x.Key == want; }); if (at > 0) { Place x = l[at]; l.RemoveAt(at); l.Insert(0, x); } return kind == "agent" || pictures ? l : Fluent.Sort(c, l);
        }

        // ---- asking
        /// The notes of a tool belong to who asked for it: the others get them in plain words.
        static readonly Dictionary<string, string> owner = new Dictionary<string, string>();
        static bool Owns(string key, object input, bool front) { string id = null, who; foreach (object x in Ai.List(input)) if (Ai.Get(x, "type") as string == "function_call") id = Ai.Get(x, "id") as string; lock (owner) return id != null && owner.TryGetValue(id, out who) ? who == key : front; }
        static void Own(object got, string key) { foreach (object x in Ai.List(Ai.Get(got, "steps"))) if (Ai.Get(x, "type") as string == "function_call") { string id = Ai.Get(x, "id") as string; if (id == null) continue; lock (owner) { if (owner.Count > 300) owner.Clear(); owner[id] = key; } } }
        /// stream: a picture that may not go is left out and the words go on. quit: the person said stop. spoke: part of the answer was already used, so nobody can start over.
        internal static T Go<T>(string kind, object input, int ms, bool stream, Func<bool> quit, Func<bool> spoke, Ask_<T> ask)
        {
            Thinker c = Thinker.Now; Swap s = c.Rules; bool pics = Pictures(input), mid = Ai.Got(input), waited = false; Gave = null; string chief = c.Seats()[0].Key; bool home = c.Here(c.Use); List<Place> line = Line(c, Working ?? kind, pics); if (line.Count == 0) throw new AiError(-1); Stopwatch clock = Stopwatch.StartNew(); AiError first; string front; List<Place> shut;
            again: first = null; front = null; double soon = 0; List<Place> go = new List<Place>(), late = new List<Place>(); foreach (Place x in line) { Rest r = line.Count > 1 ? Of(x.Key) : null; if (r == null || !s.On(r.Why)) go.Add(x); else { late.Add(x); if (x == line[0]) front = Word(r.Why) + Lang.T(", descansa até ") + Hour(r.Until); } } shut = go.Count == 0 ? new List<Place>() : late.FindAll(delegate(Place x) { Rest r = Of(x.Key); return r != null && (r.Why == "minute" || r.Why == "day"); }); late.RemoveAll(delegate(Place x) { return shut.Contains(x); }); /* at the limit it is out until its hour: asked before, it only makes the person wait */ go.AddRange(late); // whoever rests is only asked again when nobody else could answer
            for (int i = 0; i < go.Count; i++)
            {
                Place x = go[i]; bool more = i + 1 < go.Count, told = false; object give = input; string why = null; if (pics && line.Count > 1)
                {
                    if (home && !c.Here(x.Maker) && !c.Bound(x.Key).Eyes) { give = Ai.Stay(give); if (Pictures(give)) if (stream) give = Ai.Blind(give); else why = "eyes"; } if (why == null && s.Kind && more && !Sees(x)) why = "sight"; if (!c.Here(x.Maker)) give = Ai.Unmarked(give); if (why != null) { if (x == line[0]) front = Word(why); continue; }
                }
                AiError e = Barred(c, x); if (e == null && Fluent.Spare && Fluent.Frail(c, x)) throw new AiError(-3) { Who = x.Maker }; /* the whole request, with its tools, makes it lose the thread: there is a short one for it */ if (e == null) try
                {
                    if (mid && (first != null || !Owns(x.Key, input, x == line[0]))) { told = true; give = Ai.Told(give); } int most = s.Slow && s.Wait > 0 && more && (stream || ms < 90000) ? s.Wait * 1000 : 0; /* a long job, like a drawing, has its own time; the agent answering line by line is not one, and there the person is waiting */ T got; Ai.Spoke = Ai.Slip = null;
                    try { got = ask(x, give, most, line.Count == 1); } catch (AiError z) { if (!mid || told || z.Code != 400 && z.Code != -2 && z.Code < 500 || Flight.Shut) throw; got = ask(x, Ai.Told(give), most, line.Count == 1); }
                    if (quit != null && quit()) return got; if (Kept(x.Key) != null) Free(x.Key); Own(got, x.Key); Gave = x; Note(c, x, line[0], chief, front, first); return got;
                }
                catch (AiError z) { e = z; }
                if (e.Code == -9 || Flight.Shut || spoke != null && spoke()) throw e; e.Who = x.Maker; e.Which = x.Model == null ? null : x.Name; why = Why(e); Rest had = Kept(x.Key); int times = (had == null ? 0 : had.Times) + 1; DateTime? until = Until(e, times, line.Count > 1 ? s.Back : 0, Bill.Clock()); if (until != null) Put(new Rest { Key = x.Key, Until = Store.Stamp(until.Value), Why = why, Times = times }); if (e.Pause > 0 && (e.Code == 429 || e.Code >= 500) && (soon == 0 || e.Pause < soon)) soon = e.Pause;
                if (first == null) first = e; if (x == line[0]) front = Word(why); if (!s.On(why)) throw e;
            }
            if (first == null && shut.Count > 0) { line = shut; goto again; } if (first == null) throw new AiError(-12); bool alone = line.Count == 1 && line[0].Maker == "gemini"; /* it already waited by itself */ if (!waited && !alone && Ai.Worth_(soon, stream ? 99 : (ms - clock.ElapsedMilliseconds) / 1000.0 - 3)) { waited = true; for (int n = 0; n < soon * 10 && !Flight.Shut; n++) { if (quit != null && quit()) return default(T); Thread.Sleep(100); Ai.Hold(100); } if (!Flight.Shut) goto again; } throw first;
        }

        // ---- telling
        static void Note(Thinker c, Place x, Place front, string chief, string why, AiError first)
        {
            Said n = new Said(); string maker = BoxBox.Maker.Get(x.Maker).Name.Split(',')[0], model = Ai.Spoke != null && x.Maker == "gemini" ? Ai.Spoke : x.Name; n.Who = model == maker ? maker : model + ", " + maker; bool stood = x.Key != front.Key; n.Stood = stood; if (stood) n.Why = Lang.T("No lugar de ") + front.Name + ": " + (why ?? Word("down")); else if (x.Key != chief) n.Why = Working != null ? Lang.T("Você pôs ela para este tipo de pedido") : Fluent.Instead(c, x, c.Seats()[0]) ?? Lang.T("Você pôs ela para este tipo de pedido"); else if (Ai.Slip != null) n.Why = Ai.Slip;
            if (stood) Ai.Stood = (first != null ? first.Say : Talk.Upper(front.Name) + ": " + why + ".") + Lang.T(" Quem trabalhou foi a reserva: ") + x.Name + "."; bool once = false; string warn = Working != null ? null : Fluent.Warn(c, x, out once); if (warn != null) { n.Why = n.Why == null ? warn : n.Why + ". " + warn; if (once) n.Once = x; } mine = Last = n;
        }
        /// The engine of this computer was asked by the agent itself, outside the line.
        internal static void Straight(Place x) { if (Working != null) Last = new Said { Who = x.Name + ", " + BoxBox.Maker.Get(x.Maker).Name.Split(',')[0] }; }
        static readonly List<string[]> signed = new List<string[]>();
        internal static void Sign(string text, string line) { if (string.IsNullOrEmpty(text) || line == null) return; lock (signed) { signed.RemoveAll(delegate(string[] x) { return x[0] == text; }); signed.Add(new string[] { text, line }); if (signed.Count > 12) signed.RemoveAt(0); } }
        /// Who gave this answer. null when no AI did.
        internal static string By(string text) { lock (signed) { string[] f = signed.Find(delegate(string[] x) { return x[0] == text; }); return f == null ? null : f[1]; } }
        /// An answer that comes later carries the name of who gave it.
        internal static Func<string> Signed(Func<string> later) { if (later == null) return null; return delegate { mine = null; string s = later(); if (mine != null) { Sign(s, mine.Line); if (mine.Once != null) Fluent.Told(mine.Once); } return s; }; }
        /// The agent began, and ended with these words. Whoever stood in is already in the words, with the reason.
        internal static void Begin() { Last = null; Ai.Stood = null; Working = "agent"; }
        internal static void End(string say) { Working = null; Said n = Last; if (n != null) Sign(say, Ai.Stood != null ? n.Who + "." : n.Line); }
    }
}
