using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// One request that came from a phone or from a messenger. What it asked is not here: only its number, a print of it and how it ended.
    public sealed class Asked
    {
        public string Id { get; set; } public string Sum { get; set; } public string Time { get; set; } public string Run { get; set; } public string State { get; set; } public int Code { get; set; } public string Said { get; set; } // Run: the time the program was open when it came; Said: the answer, when it is short
        /// "doing"; "done"; "doubt": it began and nobody knows whether it was done; "void": the phone gave up on it before it arrived, so it may never happen.
        internal Asked Copy(string state) { return new Asked { Id = Id, Sum = Sum, Time = Time, Run = Run, State = state, Code = Code, Said = Said }; }
    }
    public sealed class Asks { public List<Asked> All { get; set; } public Asks() { All = new List<Asked>(); } }

    /// The same request may come twice: a network that repeats, a service that delivers again, a program that was closed in the middle. It is done once, and whoever asks again hears the same answer.
    /// What was left in the middle is never done again by itself, because sending or buying twice is worse than asking.
    sealed class Once
    {
        internal const int Most = 400, Days = 3, Short = 2000; internal static readonly Once Box = new Once(new Vault<Asks>("pedidos.dat", "BoxBox.Pedidos"));
        readonly Vault<Asks> kept; readonly string run = Guid.NewGuid().ToString("N").Substring(0, 12); readonly List<Asked> here = new List<Asked>(); readonly object gate = new object();
        public Once(Vault<Asks> v) { kept = v; }
        public void Look(string folder) { lock (gate) { here.Clear(); kept.Look(folder); } }
        /// The number is chosen by the phone, so each phone only reaches its own.
        internal static string Key(string who, string number) { return Mail.Print(who) + "-" + number; }
        /// null: it is new, and whoever called has to do it and then say how it ended. Otherwise what became of it, or "other" when the number was already used for something else.
        public string Enter(string id, string sum, DateTime now)
        {
            lock (gate) { Asked a = Find(id); if (a != null) return a.State != "void" && a.Sum != sum ? "other" : a.State; Put(new Asked { Id = id, Sum = sum, Time = Store.Stamp(now), Run = run, State = "doing" }, now); return null; }
        }
        /// Done, whatever the answer was.
        public void Leave(string id, int code, string said) { End(id, "done", code, said != null && said.Length > Short ? null : said); }
        /// It stopped in the middle.
        public void Broke(string id) { End(id, "doubt", 0, null); }
        /// The phone never got an answer and asks. One that did not arrive until now is closed here, so that "it did not arrive" stays true even if it is still on the way.
        public Asked Sure(string id, DateTime now) { lock (gate) { Asked a = Find(id); if (a == null) { a = new Asked { Id = id, Time = Store.Stamp(now), Run = run, State = "void" }; Put(a, now); } return a.Copy(a.State); } }
        public Asked Get(string id) { lock (gate) { Asked a = Find(id); return a == null ? null : a.Copy(a.State); } }
        /// Waits for the first one to end, so that the second gets its answer.
        public Asked Wait(string id, int ms) { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); lock (gate) while (true) { Asked a = Find(id); int left = ms - (int)w.ElapsedMilliseconds; if (a == null || a.State != "doing" || left <= 0) return a == null ? null : a.Copy(a.State); System.Threading.Monitor.Wait(gate, left); } }

        Asked Find(string id) { Asked a = here.Find(delegate(Asked x) { return x.Id == id; }); if (a != null) return a; a = kept.Now.All.Find(delegate(Asked x) { return x.Id == id; }); return a == null ? null : a.State == "doing" && a.Run != run ? a.Copy("doubt") : a; }
        /// Written down before it is done: a program that dies in the middle finds it here when it opens again. A disk that refuses does not stop the request, which then is only remembered while the program is open.
        void Put(Asked a, DateTime now) { here.Add(a); if (here.Count > Most) here.RemoveAt(0); Asked copy = a.Copy(a.State); kept.Edit(delegate(Asks x) { x.All.RemoveAll(delegate(Asked y) { return y.Id == copy.Id || (now - Store.Time(y.Time)).TotalDays > Days; }); x.All.Add(copy); if (x.All.Count > Most) x.All.RemoveRange(0, x.All.Count - Most); }); }
        void End(string id, string state, int code, string said)
        {
            lock (gate) { Asked a = here.Find(delegate(Asked x) { return x.Id == id; }); if (a != null) { a.State = state; a.Code = code; a.Said = said; } kept.Edit(delegate(Asks x) { Asked y = x.All.Find(delegate(Asked z) { return z.Id == id; }); if (y != null) { y.State = state; y.Code = code; y.Said = said; } }); System.Threading.Monitor.PulseAll(gate); }
        }
    }
}
