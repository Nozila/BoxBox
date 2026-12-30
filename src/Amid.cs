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
    }
}
