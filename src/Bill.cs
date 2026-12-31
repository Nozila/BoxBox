using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What one model did in one day. Tokens and cost are only what the service itself reported.
    public sealed class Used { public string Day { get; set; } public string Maker { get; set; } public string Model { get; set; } public int Calls { get; set; } public int Fails { get; set; } public int Last { get; set; } /* the code of the last refusal, to know why */ public string Said { get; set; } /* and what the service said then */ public long In { get; set; } public long Kept { get; set; } /* of those, the ones it had read before and did not read again */ public long Out { get; set; } public long Ms { get; set; } public double Cost { get; set; } public int Blind { get; set; } /* answers of who did not say how many tokens */ public long Peak { get; set; } /* the most tokens in one minute */ }

    /// The running tab of the AI, and the most the user lets it do in a day. Written by the window, the voice and the
    /// program near the clock. What was asked is never kept here, only how much.
    public sealed class Bill
    {
        public const string Name = "consumo.json", Rules = "regras"; const int Keep = 90;
        public List<Used> List { get; set; } public List<Rest> Rests { get; set; } public List<Tick> Ticks { get; set; } public List<Quota> Told { get; set; } public int Most { get; set; } // Most: calls a day to services of the internet, 0 for no limit
        public Bill() { Repair(); } void Repair() { if (List == null) List = new List<Used>(); List.RemoveAll(delegate(Used u) { return u == null || u.Day == null || u.Maker == null; }); if (Rests == null) Rests = new List<Rest>(); Rests.RemoveAll(delegate(Rest r) { return r == null || r.Key == null; }); if (Ticks == null) Ticks = new List<Tick>(); if (Told == null) Told = new List<Quota>(); Told.RemoveAll(delegate(Quota q) { return q == null || q.Kind == null; }); if (Most < 0) Most = 0; }
        static string folder; static Bill now; static DateTime stamp; static readonly object gate = new object(); internal static Func<DateTime> Clock = delegate { return DateTime.Now; };
        public static void Look(string where) { lock (gate) { folder = where; now = null; } }
        static string Key(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static Bill Now
        {
            get { lock (gate) { if (folder == null) return new Bill(); string f = Path.Combine(folder, Name); try { DateTime t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; if (now != null && t == stamp) return now; now = Read(f); stamp = t; } catch (IOException) { } catch (UnauthorizedAccessException) { } return now ?? new Bill(); } }
        }
        static Bill Read(string f) { Bill b = null; try { if (File.Exists(f)) b = Store.Js().Deserialize<Bill>(Store.Text(f)); } catch (ArgumentException) { } catch (InvalidOperationException) { } b = b ?? new Bill(); b.Repair(); return b; }
        /// Never in the way of an answer: when the disk refuses, that call goes uncounted.
        public static bool Edit(Action<Bill> change)
        {
            string at; lock (gate) at = folder; if (at == null || !Directory.Exists(at)) return false; using (Mutex m = new Mutex(false, "BoxBox.Bill"))
            {
                bool mine = false; try { try { mine = m.WaitOne(1500); } catch (AbandonedMutexException) { mine = true; } if (!mine) return false; string f = Path.Combine(at, Name); Bill b = Read(f); change(b); b.Repair(); string old = Key(Clock().AddDays(-Keep)); b.List.RemoveAll(delegate(Used u) { return string.CompareOrdinal(u.Day, old) < 0; }); DateTime now_ = Clock(); b.Ticks.RemoveAll(delegate(Tick t) { return t == null || Math.Abs((now_ - Store.Time(t.At)).TotalSeconds) >= 60; }); b.Rests.RemoveAll(delegate(Rest r) { return (now_ - Store.Time(r.Until)).TotalHours > 24; }); b.Told.RemoveAll(delegate(Quota q) { return (now_ - Store.Time(q.At)).TotalHours > 48; }); bool ok = Store.Write(f, Store.Js().Serialize(b)); lock (gate) now = null; return ok; }
                catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } finally { if (mine) m.ReleaseMutex(); }
            }
        }
        static void Put(string maker, string model, Action<Bill, Used> add) { string day = Key(Clock()); List<Quota> heard = Quota.Heard; Quota.Heard = null; Edit(delegate(Bill b) { if (heard != null) foreach (Quota q in heard) { Quota n = q; n.Maker = maker; n.Model = model; b.Told.RemoveAll(delegate(Quota x) { return x.Maker == maker && x.Model == model && x.Kind == n.Kind && x.Per == n.Per; }); b.Told.Add(n); } Used u = b.List.Find(delegate(Used x) { return x.Day == day && x.Maker == maker && x.Model == model; }); if (u == null) { u = new Used { Day = day, Maker = maker, Model = model }; b.List.Add(u); } add(b, u); }); }

        // ---- told by the calls
        /// Before anything leaves the computer. Models of this computer are never held back.
        internal static void Gate(string maker) { if (Maker.Get(maker).Local) return; Bill b = Now; if (b.Most > 0 && b.Today(false).Calls >= b.Most) throw new AiError(-6); }
        /// usage: as the service wrote it, in the form of Google or in the one of OpenAI.
        internal static void Add(string maker, string model, object usage, long ms)
        {
            long i = Whole(usage, "total_input_tokens") + Whole(usage, "total_tool_use_tokens") + Whole(usage, "prompt_tokens"), o = Whole(usage, "total_output_tokens") + Whole(usage, "total_thought_tokens") + Whole(usage, "completion_tokens"); long kept = Math.Min(i, Seats.Kept(usage)); double cost = 0; object c = Ai.Get(usage, "cost"); if (maker == "openrouter" && c != null) try { cost = Math.Max(0, Convert.ToDouble(c, CultureInfo.InvariantCulture)); } catch (FormatException) { } catch (InvalidCastException) { }
            string at = Store.Stamp(Clock()); Put(maker, model, delegate(Bill b, Used u) { if (i + o > 0) b.Ticks.Add(new Tick { At = at, Maker = maker, Model = model, Tokens = i + o }); long minute = b.Minute(maker, model); u.Calls++; u.In += i; u.Kept += kept; u.Out += o; u.Ms += ms; u.Cost += cost; if (i + o == 0) u.Blind++; u.Peak = Math.Max(u.Peak, minute); });
        }
        static long Whole(object usage, string name) { object v = Ai.Get(usage, name); try { return v == null ? 0 : Math.Max(0, Convert.ToInt64(v, CultureInfo.InvariantCulture)); } catch (FormatException) { return 0; } catch (InvalidCastException) { return 0; } catch (OverflowException) { return 0; } }
        internal static void Fail(string maker, string model, int code) { string said = Quota.Words; Quota.Words = null; Put(maker, model, delegate(Bill b, Used u) { u.Fails++; u.Last = code; if (said != null) u.Said = said; }); }
        /// An answer that came from the fixed rules, without asking any AI.
        internal static void Free() { Put(Rules, null, delegate(Bill b, Used u) { u.Calls++; }); }

        // ---- told to the user
        static bool Fits(string maker, string model, string a, string b) { return a == maker && (model == null ? b == null || Array.IndexOf(Ai.Speech, b) < 0 && Array.IndexOf(Ai.Painters, b) < 0 : b == model); }
        /// Tokens in the last sixty seconds. Without a model: all the ones that think for that service.
        public long Minute(string maker, string model) { DateTime n = Clock(); long all = 0; foreach (Tick t in Ticks) if (t != null && Fits(maker, model, t.Maker, t.Model) && Math.Abs((n - Store.Time(t.At)).TotalSeconds) < 60) all += t.Tokens; return all; }
        public Used Day(string maker, string model) { string day = Key(Clock()); return Sum(delegate(Used u) { return u.Day == day && Fits(maker, model, u.Maker, u.Model); }); }
        /// What the service itself said of its limits, still worth something: a limit whose time passed is not what is left now.
        public List<Quota> Limits(string maker, string model) { DateTime n = Clock(); return Told.FindAll(delegate(Quota q) { return Fits(maker, model, q.Maker, q.Model) && (q.Until == null ? (n - Store.Time(q.At)).TotalMinutes < 60 : Store.Time(q.Until) > n); }); }
        public Used Sum(Predicate<Used> which) { Used s = new Used(); foreach (Used u in List) if (which(u)) { s.Calls += u.Calls; s.Fails += u.Fails; s.In += u.In; s.Kept += u.Kept; s.Out += u.Out; s.Ms += u.Ms; s.Cost += u.Cost; s.Blind += u.Blind; s.Peak = Math.Max(s.Peak, u.Peak); } return s; }
        public Used Today(bool local) { string day = Key(Clock()); return Sum(delegate(Used u) { return u.Day == day && u.Maker != Rules && (local || !Maker.Get(u.Maker).Local); }); }
        public Used Since(int days) { string from = Key(Clock().AddDays(1 - days)); return Sum(delegate(Used u) { return u.Maker != Rules && string.CompareOrdinal(u.Day, from) >= 0; }); }
        public int Alone(int days) { string from = Key(Clock().AddDays(1 - days)); return Sum(delegate(Used u) { return u.Maker == Rules && string.CompareOrdinal(u.Day, from) >= 0; }).Calls; }
        /// Calls of each of the last days, today last.
        public double[] Each(int days) { double[] v = new double[days]; for (int i = 0; i < days; i++) { string d = Key(Clock().AddDays(i + 1 - days)); v[i] = Sum(delegate(Used u) { return u.Maker != Rules && u.Day == d; }).Calls; } return v; }
        /// One row for each model, the most used first.
        public List<Used> Models(int days)
        {
            string from = Key(Clock().AddDays(1 - days)); List<Used> l = new List<Used>(); foreach (Used u in List) { if (u.Maker == Rules || string.CompareOrdinal(u.Day, from) < 0) continue; string a = u.Maker, b = u.Model; if (l.Exists(delegate(Used x) { return x.Maker == a && x.Model == b; })) continue; Used s = Sum(delegate(Used x) { return x.Maker == a && x.Model == b && string.CompareOrdinal(x.Day, from) >= 0; }); s.Maker = a; s.Model = b; l.Add(s); } l.Sort(delegate(Used x, Used y) { return y.Calls != x.Calls ? y.Calls.CompareTo(x.Calls) : string.CompareOrdinal(x.Model, y.Model); }); return l;
        }
        static readonly CultureInfo Br = Lang.Culture;
        public static string Big(long n) { if (Lang.En && n >= 1000) return n < 999500 ? (n / 1000.0).ToString(n < 10000 ? "0.#" : "0", Br) + "k" : (n / 1000000.0).ToString("0.#", Br) + "M"; return n < 1000 ? n.ToString() : n < 999500 ? (n / 1000.0).ToString(n < 10000 ? "0.#" : "0", Br) + " mil" : (n / 1000000.0).ToString("0.#", Br) + (n < 1950000 ? " milhão" : " milhões"); }
        public static string Times(int n) { return n == 0 ? Lang.T("nenhuma consulta") : n == 1 ? Lang.T("1 consulta") : n.ToString("N0", Br) + Lang.T(" consultas"); }
        /// "12 consultas, 8,4 mil tokens, 1,9 s em média". Leaves out what nobody reported.
        public static string Tell(Used u) { List<string> l = new List<string>(); l.Add(Times(u.Calls)); if (u.In + u.Out > 0) l.Add(Big(u.In + u.Out) + " tokens"); if (u.Calls > 0 && u.Ms > 0) l.Add((u.Ms / 1000.0 / u.Calls).ToString("0.0", Br) + Lang.T(" s em média")); if (u.Cost > 0) l.Add("US$ " + u.Cost.ToString(u.Cost < 1 ? "0.000" : "0.00", Br)); if (u.Fails > 0) l.Add(u.Fails + (u.Fails == 1 ? Lang.T(" falha") : Lang.T(" falhas"))); return string.Join(", ", l.ToArray()); }

        internal static Reply Answer(string all)
        {
            if (!Regex.IsMatch(all, @"^ (?:quanto (?:eu )?(?:usei|gastei|consumi|foi usado) (?:de |da |com a |com )?(?:ia|inteligencia artificial|tokens?)|(?:qual (?:e |foi )?)?(?:o )?(?:meu )?(?:uso|consumo) (?:de |da )(?:ia|inteligencia artificial|tokens?)|quantos tokens (?:eu )?(?:usei|gastei))(?: (?:hoje|(?:este|esse|nesse|neste|no) mes|esta semana|essa semana|ate agora))? $")) return null;
            Bill b = Now; bool month = all.Contains(" mes "), week = all.Contains(" semana "); Used u = month ? b.Since(30) : week ? b.Since(7) : b.Today(true); int alone = b.Alone(month ? 30 : week ? 7 : 1); string when = month ? Lang.T("Nos últimos 30 dias") : week ? Lang.T("Nos últimos 7 dias") : Lang.T("Hoje");
            if (u.Calls + u.Fails == 0) return new Reply(when + Lang.T(" não houve consulta à IA.") + (alone > 0 ? " " + (alone == 1 ? Lang.T("1 resposta saiu") : alone + Lang.T(" respostas saíram")) + Lang.T(" só com as regras do programa.") : "")); return new Reply(when + ": " + Tell(u) + "." + (alone > 0 ? Lang.T(" Outras ") + alone + Lang.T(" respostas saíram sem IA.") : "") + (!month && !week && b.Most > 0 ? Lang.T(" O limite que você pôs é ") + b.Most + Lang.T(" por dia.") : ""));
        }
    }

    /// The way of speaking the user picked. It changes how things are said, never what is true or what may be done.
    public static class Manner
    {
        public static readonly string[][] All = {
            new string[] { "", Lang.T("Equilibrado"), Lang.T("Natural, caloroso e direto."), "natural, caloroso e direto" },
            new string[] { "pista", Lang.T("Engenheiro de pista"), Lang.T("Como no rádio da corrida: curto, preciso, primeiro o que importa."), "como um engenheiro de corrida no rádio: frases curtas, calmas e precisas, primeiro o que decide e depois o porquê, com um toque de pista de vez em quando" },
            new string[] { "parceiro", Lang.T("Parceiro"), Lang.T("Como um amigo: leve, com humor e gíria na medida."), "como um amigo próximo: leve, bem-humorado, com gíria brasileira na medida e sem forçar" },
            new string[] { "calmo", Lang.T("Calmo"), Lang.T("Paciente, explica com cuidado e sem pressa."), "calmo e paciente, explicando com cuidado, sem pressa e sem jargão" },
            new string[] { "animado", Lang.T("Animado"), Lang.T("Cheio de energia, comemora o que deu certo."), "animado e cheio de energia, comemorando o que deu certo, sem exagerar quando o assunto é sério" },
            new string[] { "formal", "Formal", Lang.T("Polido e completo, sem gíria."), "formal e polido, em português cuidado, sem gíria" } };
        public static int At(string id) { return Math.Max(0, Array.FindIndex(All, delegate(string[] m) { return m[0] == (id ?? ""); })); }
        /// How many words an answer may have.
        public static int Room(Habits h, int normal) { return h.Mode == "saver" ? Math.Min(normal, 28) : h.Length < 0 ? normal * 3 / 5 : h.Length > 0 ? normal * 2 : normal; }
        public static string Tell(Habits h) { string s = All[At(h.Tone)][3]; return string.IsNullOrEmpty(h.Style) ? s : s + ". A pessoa também pediu, sobre o jeito de falar: “" + h.Style.Replace('“', '"').Replace('”', '"') + "”. Isso muda só o jeito, nunca os fatos, os números, as ferramentas nem as regras daqui"; }
        /// "fala mais curto", "seja mais animado", "volta ao jeito normal".
        internal static Reply Answer(string all, Diary d)
        {
            Match m = Regex.Match(all, "^ (?:box box )?(?:pode )?(?:fala|fale|falar|responde|responda|responder|seja|ser|fica|fique|quero que (?:voce )?(?:fale|responda|seja)) (?:comigo )?(?:de (?:um )?jeito |de forma |como (?:um )?|um pouco )?(mais curto|mais direto|menos|mais resumido|mais longo|mais completo|mais detalhado|com mais detalhes|engenheiro(?: de (?:pista|corrida))?|parceiro|amigo|(?:mais )?calmo|(?:mais )?animado|(?:mais )?formal|(?:mais )?informal|normal|equilibrado)(?: (?:comigo|por favor|daqui pra frente|de agora em diante|sempre))? $"); if (!m.Success) return null; string s = m.Groups[1].Value; Habits h = d.Setup; d.Dirty = true;
            if (Regex.IsMatch(s, "curto|direto|menos|resumido")) { h.Length = Math.Max(-1, h.Length - 1); return new Reply(h.Length < 0 ? Lang.T("Certo. Respostas curtas.") : Lang.T("Certo. Volto ao tamanho normal.")); } if (Regex.IsMatch(s, "longo|completo|detalh")) { h.Length = Math.Min(1, h.Length + 1); return new Reply(h.Length > 0 ? Lang.T("Certo. Vou responder com mais detalhes.") : Lang.T("Certo. Volto ao tamanho normal.")); }
            h.Tone = s.Contains("engenheiro") ? "pista" : s.Contains("informal") || s == "parceiro" || s == "amigo" ? "parceiro" : s.Contains("calmo") ? "calmo" : s.Contains("animado") ? "animado" : s.Contains("formal") ? "formal" : ""; if (h.Tone == "") h.Length = 0; return new Reply(Lang.T("Certo. Jeito de falar: ") + All[At(h.Tone)][1].ToLowerInvariant() + "." + (Ai.Ready ? "" : Lang.T(" Vale quando uma IA estiver ligada; as respostas prontas continuam iguais.")));
        }
    }
}
