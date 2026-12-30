using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BoxBox
{
    /// Two places in the engine for the AI that works by looking: the pictures stay in one, and the small questions go to the other, so that a question no longer throws away what was already read for the pictures.
    /// Off unless a test asks for it: BOXBOX_TESTE_LUGARES=2 opens with two, 1 opens with one and takes its time, "medir" gives a turn to each and then keeps the faster. Whether it is worth it is measured in each computer, and nothing here comes from the one where it was written.
    internal static class Seats
    {
        internal const int Enough = 20, Most = 200; const int Days = 30; const double Worse = 1.05; // two that are not clearly slower may stay
        internal static Func<string> Asked = delegate { return Environment.GetEnvironmentVariable("BOXBOX_TESTE_LUGARES"); };
        /// Ways of not reading the same thing again that change what the model gets, only to be measured, separated by commas in BOXBOX_TESTE_RELER: "fim" sends what changes in a conversation (the hour, what is open, the memories) with the message, and not before the tools; "reabriu" starts the pictures again with the screen of now when the engine closed in the middle of a task, because all the old ones would have to be read again.
        internal static Func<string> Ways = delegate { return Environment.GetEnvironmentVariable("BOXBOX_TESTE_RELER"); };
        internal static bool Way(string name) { return Array.IndexOf((Ways() ?? "").Split(','), name) >= 0; }
        internal static string Home; static string Book { get { return Path.Combine(Home ?? Path.Combine(Parcel.Home, ".."), "ia-lugares.txt"); } } static readonly object gate = new object();
        /// Both places share the memory of the conversation, which is already the biggest part, so it does not grow. Without the last one, the engine would empty the place that is resting at each question, and nothing would be gained.
        internal const string Two = " -np 2 --kv-unified --no-cache-idle-slots", One = " -np 1";
        /// One look: when, how many places, tokens read, ms reading, tokens written, ms writing, tokens it had already read and used again, pictures sent. Only numbers, and nothing of what was asked. A line with no look says that two did not open.
        internal sealed class Look { public DateTime When; public string Key; public int Places; public double Read, ReadMs, Wrote, WroteMs, Kept; public int Pictures; public bool Fell { get { return Wrote <= 0; } } }
        internal static string Key(string model) { return model + "@" + (Motor.Own.Spared ? "processador" : Motor.Where); }
        static List<Look> Load()
        {
            List<Look> l = new List<Look>(); try { if (File.Exists(Book)) foreach (string s in File.ReadAllLines(Book)) { string[] p = s.Split('\t'); Look x = new Look(); double[] n = new double[4]; if (p.Length != 7 && p.Length != 9 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out x.When) || !int.TryParse(p[2], out x.Places)) continue; bool good = true; for (int i = 0; i < 4; i++) good &= double.TryParse(p[3 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]); if (!good) continue; x.Key = p[1]; x.Read = n[0]; x.ReadMs = n[1]; x.Wrote = n[2]; x.WroteMs = n[3]; if (p.Length == 9) { double.TryParse(p[7], NumberStyles.Float, CultureInfo.InvariantCulture, out x.Kept); int.TryParse(p[8], out x.Pictures); } if (x.When > DateTime.Now.AddDays(-Days)) l.Add(x); } }
            catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        static void Add(Look x)
        {
            lock (gate) try { List<Look> l = Load(); l.Add(x); while (l.FindAll(delegate(Look y) { return y.Key == x.Key && y.Places == x.Places; }).Count > Most) l.Remove(l.Find(delegate(Look y) { return y.Key == x.Key && y.Places == x.Places; })); Store.Write(Book, string.Join("\r\n", l.ConvertAll<string>(delegate(Look y) { return string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss}\t{1}\t{2}\t{3:0}\t{4:0}\t{5:0}\t{6:0}\t{7:0}\t{8}", y.When, y.Key, y.Places, y.Read, y.ReadMs, y.Wrote, y.WroteMs, y.Kept, y.Pictures); }).ToArray())); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        /// How many places this engine opens with. Never two for a model that does not look at pictures: it has nothing to protect.
        internal static int Pick(string model)
        {
            string a = (Asked() ?? "").Trim(); if (a != "2" && a != "medir" || model == null || !Native.Trained.Contains(model)) return 1; string key = Key(model); List<Look> l = Load().FindAll(delegate(Look x) { return x.Key == key; }); if (l.Exists(delegate(Look x) { return x.Fell; })) return 1;
            List<Look> one = l.FindAll(delegate(Look x) { return x.Places == 1; }), two = l.FindAll(delegate(Look x) { return x.Places == 2; }); if (one.Count >= Enough && two.Count >= Enough) { double w = (Sum(one, 2) + Sum(two, 2)) / (one.Count + two.Count); return Cost(two, w) <= Cost(one, w) * Worse ? 2 : 1; }
            return a == "2" || two.Count < one.Count ? 2 : 1;
        }
        static double Sum(List<Look> l, int what) { double s = 0; foreach (Look x in l) s += what == 0 ? x.ReadMs : what == 1 ? x.WroteMs : x.Wrote; return s; }
        /// Milliseconds of a look: what it takes to read, and to write as much as the looks of both sides write. What is written changes with the request, and is not the fault of the places.
        internal static double Cost(List<Look> l, double wrote) { double n = Sum(l, 2); return l.Count == 0 || n <= 0 ? double.MaxValue : Sum(l, 0) / l.Count + Sum(l, 1) / n * wrote; }
        /// The engine did not open with two, or ran out of memory with them: one, for a month.
        internal static void Fell(string model) { Add(new Look { When = DateTime.Now, Key = Key(model), Places = 2 }); }
        /// The times of a look, as the engine gives them, for every look: without this, nobody could tell how much of the wait was reading the same thing again.
        internal static void Took(string model, int places, object times, object usage = null, int pictures = 0)
        {
            if (times == null || model == null || places < 1) return; try { Look x = new Look { When = DateTime.Now, Key = Key(model), Places = places, Read = Convert.ToDouble(Ai.Get(times, "prompt_n")), ReadMs = Convert.ToDouble(Ai.Get(times, "prompt_ms")), Wrote = Convert.ToDouble(Ai.Get(times, "predicted_n")), WroteMs = Convert.ToDouble(Ai.Get(times, "predicted_ms")) }; x.Kept = Kept(usage); x.Pictures = pictures; if (x.Wrote > 0 && x.WroteMs > 0) Add(x); } catch (InvalidCastException) { } catch (FormatException) { }
        }
        /// How many tokens of a request had been read before, as the service itself says. 0 when it says nothing.
        internal static long Kept(object usage) { object v = Ai.Get(Ai.Get(usage, "prompt_tokens_details"), "cached_tokens"); try { return v == null ? 0 : Math.Max(0, Convert.ToInt64(v, CultureInfo.InvariantCulture)); } catch (FormatException) { return 0; } catch (InvalidCastException) { return 0; } catch (OverflowException) { return 0; } }
        static readonly string[] Moves = { "\nEstado agora: ", "\n\nO que você sabe:", "\n\nAgora é " };
        /// The instructions of the conversation without what changes from one message to the next, which goes to moved. The tools are written after the instructions, so one minute more on the clock made all of them be read again. Anything that is not that text stays as it is.
        internal static string Still(string system, out string moved)
        {
            moved = null; if (system == null || system.IndexOf(Moves[2], StringComparison.Ordinal) < 0) return system; int at = system.Length; foreach (string m in Moves) { int i = system.IndexOf(m, StringComparison.Ordinal); if (i >= 0 && i < at) at = i; } int end = system.EndsWith(English.Order, StringComparison.Ordinal) ? system.Length - English.Order.Length : system.Length; if (at >= end) return system; moved = system.Substring(at, end - at).Trim(); return system.Substring(0, at) + system.Substring(end);
        }
        /// The messages with what changes in the last one of the person, before what they said.
        internal static void Late(List<object> messages, string moved)
        {
            for (int i = messages.Count - 1; i >= 0 && moved != null; i--) { Dictionary<string, object> m = messages[i] as Dictionary<string, object>; if (Ai.Get(m, "role") as string != "user") continue; string head = "(Do programa, e não da pessoa:\n" + moved + ")\n\n", text = Ai.Get(m, "content") as string; if (text != null) m["content"] = head + text; else { List<object> l = new List<object>(Ai.List(Ai.Get(m, "content"))); l.Insert(0, Ai.Map("type", "text", "text", head)); m["content"] = l.ToArray(); } return; }
        }
        /// Which place a call goes to: 0 the pictures, 1 everything else. With one place alone nothing is said, because naming it makes the engine look for a better start of the conversation in a worse way.
        internal static void Sit(Dictionary<string, object> body, bool looks) { if (Motor.Own.Places == 2) body["id_slot"] = looks ? 0 : 1; }
        /// What was measured here, in one line, for the report of the tests.
        internal static string Say(string model) { string key = Key(model); List<Look> l = Load().FindAll(delegate(Look x) { return x.Key == key; }); string s = ""; for (int n = 1; n < 3; n++) { List<Look> of = l.FindAll(delegate(Look x) { return x.Places == n && !x.Fell; }); if (of.Count > 0) { double read = 0, kept = 0; foreach (Look x in of) { read += x.Read; kept += x.Kept; } s += "; com " + n + ": " + of.Count + " olhadas, " + (read / of.Count).ToString("0") + " tokens lidos, " + (kept / of.Count).ToString("0") + " aproveitados, " + Cost(of, Sum(of, 2) / of.Count).ToString("0") + " ms"; } } return "lugares agora: " + Motor.Own.Places + s + (l.Exists(delegate(Look x) { return x.Fell; }) ? "; com 2 não coube" : ""); }
    }
}
