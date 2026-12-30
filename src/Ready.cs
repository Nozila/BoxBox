using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Is the screen still being filled? Then it is not the time to think about it.
    internal static class Ready
    {
        static readonly Regex Wait = new Regex(@"^(?:carregando|loading|aguarde|please wait|abrindo|processando|buscando)\b[^\d%]{0,18}$"), Stop = new Regex(@"^(?:parar|interromper|stop)\b.*\b(?:carreg\w*|load\w*)\b");
        internal static bool Busy(Sight s, string request)
        {
            if (s == null || s.Shut != null) return false; if (Regex.IsMatch(Talk.Plain(s.Title).Trim(), @"^(?:carregando|loading)\b") || Guard.Browser(s.App) && s.Spots.Exists(delegate(Spot x) { return x.Kind == "botão" && !x.Off && Stop.IsMatch(Talk.Plain(x.Name).Trim()); })) return true; string ask = Talk.Plain(request ?? ""); return s.Spots.Exists(delegate(Spot x) { if (x.Kind != "texto" && x.Kind != "escrito") return false; string n = Talk.Plain(x.Name).Trim().TrimEnd('.', '…', ' '); return Wait.IsMatch(n) && !ask.Contains(n); });
        }
    }

    public sealed partial class Runner
    {
        readonly HashSet<string> endless = new HashSet<string>(); const int Given_ = 3;
        /// Until the page finished coming: twelve seconds at most, five without anything moving, and once for each window that never finishes. After three that did not finish it stops waiting in this task: a title that counts, "Baixando 12%", is another window at each look.
        void Load_()
        {
            if (!Method.On("carga") || endless.Count >= Given_ || !Ready.Busy(sight, request) || endless.Contains(sight.App + "\n" + sight.Title)) return; Method.Did("carga"); int most = Patience < 1000 ? 500 : 12000, calm = Patience < 1000 ? 250 : 5000; Stopwatch all = Stopwatch.StartNew(), still = Stopwatch.StartNew(); string was = sight.Mark; while (true) { Thread.Sleep(Patience < 1000 ? 1 : 150); Check(); sight = hands.Look(); if (!Ready.Busy(sight, request)) return; if (sight.Mark != was) { was = sight.Mark; still.Restart(); } if (all.ElapsedMilliseconds > most || still.ElapsedMilliseconds > calm) { endless.Add(sight.App + "\n" + sight.Title); return; } }
        }
        /// The screen as soon as it is not the one of before; what takes longer than ms is taken for nothing.
        Sight Stir_(Sight was, int ms) { Stopwatch w = Stopwatch.StartNew(); int most = Patience < 1000 ? 5 : ms; while (true) { Pause(60); Check(); Sight now = hands.Look(); if (now.Shut != null || now.Mark != was.Mark || w.ElapsedMilliseconds >= most) return now; } }
    }
}
