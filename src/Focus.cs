using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What of a long page is worth telling: when everything does not fit, what the request speaks of comes first, instead of whatever happens to be written at the top.
    internal static class Focus
    {
        static bool Tells(Spot s) { return !(s.Name == "" && s.Value == null && s.Kind != "campo" && s.Kind != "imagem"); }
        static int Match(string name, List<string> ask) { if (string.IsNullOrEmpty(name) || ask.Count == 0) return 0; List<string> has = Talk.Words(Talk.Plain(name)); int n = 0; foreach (string a in ask) if (Method.Same(a, has)) n++; return n; }
        static Sight Copy(Sight s, List<Spot> l) { Sight c = new Sight { Read = s.Read, App = s.App, Title = s.Title, Address = s.Address, Shut = s.Shut, Spots = l, Rest = s.Rest, Others = s.Others, Window = s.Window, Left = s.Left, Top = s.Top, Width = s.Width, Height = s.Height, Deep = s.Deep, Sides = s.Sides, Kin = s.Kin, Frame = s.Frame, Texts = s.Texts }; return c; }
        /// The things that stay, in the order they are on the screen. size: what each one costs; most: how much there is. null when all of them fit.
        static List<Spot> Pick(List<Spot> all, List<string> ask, Func<Spot, int> size, int most)
        {
            int sum = 0; foreach (Spot s in all) sum += size(s); if (sum <= most) return null; int[] worth = new int[all.Count]; for (int i = 0; i < all.Count; i++)
            {
                Spot s = all[i]; int same = Match(s.Name + " " + (s.Secret ? "" : s.Value), ask), own = s.Kind == "campo" || s.Kind == "caixa" || s.Kind == "opção" || s.Kind == "lista" ? 40 : s.Kind == "botão" || s.Kind == "aba" || s.Kind == "menu" ? 30 : s.Kind == "texto" ? (s.Name.Length > 40 || Regex.IsMatch(s.Name, @"\d") ? 26 : 12) : 20; worth[i] = Math.Max(worth[i], same > 0 ? 100 + 10 * same : own); if (same > 0) for (int k = i + 1; k <= i + 2 && k < all.Count; k++) worth[k] = Math.Max(worth[k], 60); /* what is written right after it is what it says */
            }
            List<int> order = new List<int>(); for (int i = 0; i < all.Count; i++) order.Add(i); order.Sort(delegate(int a, int b) { int c = worth[b].CompareTo(worth[a]); return c != 0 ? c : a.CompareTo(b); }); bool[] kept = new bool[all.Count]; int left = most; foreach (int i in order) { int n = size(all[i]); if (n > left) continue; kept[i] = true; left -= n; } List<Spot> l = new List<Spot>(); for (int i = 0; i < all.Count; i++) if (kept[i]) l.Add(all[i]); return l;
        }
        /// The screen in words, like Sight.List, which it is, letter by letter, while everything fits.
        internal static string List(Sight s, string request, int most)
        {
            if (!Method.On("foco") || s.Shut != null) return s.List(most); List<string> ask = Method.About(request); HashSet<string> named = new HashSet<string>(); foreach (Spot x in s.Spots) if (x.Kind != "texto") named.Add(x.Name); List<Spot> all = s.Spots.FindAll(delegate(Spot x) { return Tells(x) && (x.Kind != "texto" || named.Add(x.Name)); }), few = Pick(all, ask, delegate(Spot x) { return x.Line.Length + 1; }, most); string far = Far(s, ask); if (few != null || far != "") Method.Did("foco");
            return (few == null ? s.List(most) : Copy(s, few).List(int.MaxValue) + "\n(há mais coisas, role para ver)") + far;
        }
        /// The same for an AI that receives a list with a fixed number of things.
        internal static Sight Few(Sight s, string request, int most)
        {
            if (!Method.On("foco") || s == null || s.Shut != null) return s; List<Spot> l = Pick(s.Spots.FindAll(delegate(Spot x) { return x.Name != "" || x.Kind == "campo"; }), Method.About(request), delegate { return 1; }, most); if (l == null) return s; Method.Did("foco"); return Copy(s, l);
        }
        /// What the request names and is below or above what can be seen: it can be used by its name, without going down the page to find it. Only what says more of the request than anything in sight.
        static string Far(Sight s, List<string> ask)
        {
            if (ask.Count == 0 || s.Rest.Count == 0) return ""; int best = 0; HashSet<string> had = new HashSet<string>(); foreach (Spot x in s.Spots) { had.Add(x.Name); if (Method.Usable(x)) best = Math.Max(best, Match(x.Name, ask)); } int need = Math.Max(best + 1, ask.Count > 2 ? 2 : 1); List<string> l = new List<string>(); foreach (Spot x in s.Rest) { if (l.Count == 6) break; if (!Method.Usable(x) || x.Name.Length < 3 || x.Name.Length > 90 || Match(x.Name, ask) < need || !had.Add(x.Name)) continue; l.Add("- " + x.Kind + " " + Spot.Short(x.Name, 90)); }
            return l.Count == 0 ? "" : "\n\nFora da vista, use pelo nome, sem número:\n" + string.Join("\n", l.ToArray());
        }
        /// The stretch of the page that speaks of the question and is not in sight, without the menus: reading it is cheaper than going down the page one screen at a time. null when there is none.
        internal static string Reading(Sight s, string request)
        {
            if (!Method.On("longe") || s == null || s.Shut != null || s.Texts.Count < 12) return null; List<string> ask = Method.About(request); if (ask.Count == 0) return null; HashSet<string> seen = new HashSet<string>(), once = new HashSet<string>(); foreach (Spot x in s.Spots) seen.Add(x.Name.Replace('\n', ' ')); bool hidden = false; List<string> l = new List<string>(); for (int i = 0; i < s.Texts.Count; i++)
            {
                string t = s.Texts[i].Trim(); if (t == "" || !once.Add(t)) continue; int same = Match(t, ask); if (same > 0 && !seen.Contains(s.Texts[i])) hidden = true; Predicate<int> small = delegate(int k) { return k < 0 || k >= s.Texts.Count || s.Texts[k].Length < 25 && !Regex.IsMatch(s.Texts[k], @"\d"); }; if (same == 0 && small(i) && small(i - 1) && small(i + 1)) continue; l.Add(t); /* short words among short words, with no number, are a menu */
            }
            return !hidden || l.Count < 2 ? null : "Janela: " + s.App + " - " + Spot.Short(s.Title, 120) + "\n" + Inquiry.Stretch(string.Join("\n", l.ToArray()), request, 3500);
        }
    }
}
