using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What is said while something is being done: whether it belongs to that work, changes it, stops it or has to wait for its turn.
    static class Amid
    {
        public const int None = 0, Works = 1, Asks = 2, Sure = 3; /* the agent: nothing, working, waiting for words, waiting for a yes or a no */
        /// Replaced by the tests, that never start an agent.
        internal static Func<int> State = Now_;
        static int Now_() { if (!Reach.Busy) return None; Reach r = Reach.One; return r.State != Reach.Asking ? Works : r.Sure ? Sure : Asks; }
        const string Nod = @"^(?:sim|pode|pode sim|sim pode|faz|faca|pode fazer|ok|isso|nao|nao pode|nao faz|nao faca|cancela|yes|no|go ahead)[.! ]*$";
        /// Said about the work that is going on, and so kept in its conversation, whichever one is open on the screen.
        internal static bool Holds(string text, int state)
        {
            return state != None && (state == Asks || Reach.Ends(text) || Deed.Corrects(text) || Deed.Amends(text) || Deed.Itself(text) || state == Sure && Regex.IsMatch(Talk.Plain(text ?? "").Trim(), Nod));
        }
        public const int Stop = 1, Mend = 2, Next = 3;
        /// Written while the answer to something else is still being thought about: it gives that up, changes it or is another thing, that waits.
        internal static int Read(string text) { return Reach.Ends(text) ? Stop : Deed.Corrects(text) || Deed.Amends(text) ? Mend : Next; }
        /// Puts what was said in the line of what comes next. True when what is being done has to stop because of it. A change goes over the ones that were already made, and what was waiting its turn goes on waiting.
        internal static bool Take(string doing, string said, List<string> line)
        {
            string other = Deed.Rather(said); if (other != null && Sketch.Wanted(other) != null) { line.Insert(0, other); return true; } /* another drawing, and not a change in that one */ bool whole = said.Contains(Deed.Wrong); if (!whole && !Deed.Corrects(said) && !Deed.Amends(said)) { string p = Talk.Plain(said).Trim(); line.RemoveAll(delegate(string x) { return Talk.Plain(x).Trim() == p; }); line.Add(said); return false; }
            string first = Talk.Plain(Deed.First(whole ? said : doing) ?? "").Trim(); int at = line.FindIndex(delegate(string x) { return Talk.Plain(Deed.First(x)).Trim() == first; }); if (!whole) said = Deed.Mend(at >= 0 ? line[at] : doing, null, said); if (at >= 0) line.RemoveAt(at); line.Insert(0, said); return true;
        }
    }
}
