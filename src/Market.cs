using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One thing said at the market: "arroz 5 quilos 25 reais", "2 pacotes de café de 500 gramas 18,90 cada". Zero means it was not said.
    public sealed class Good
    {
        public string Name { get; set; } public int Count { get; set; } public decimal Size { get; set; } public string Unit { get; set; } public decimal Price { get; set; } // Size: of one package, in kg, L or un; Price: of one package
        [ScriptIgnore] public decimal Total { get { return Price * Math.Max(1, Count); } }
        [ScriptIgnore] public decimal Each { get { return Price > 0 && Size > 0 ? Price / Size : 0; } }
        [ScriptIgnore] public string Group { get { List<string> w = Talk.Words(Name); return w.Count == 0 ? "" : w[0]; } }
    }
    /// A visit to the market that is still going on.
    public sealed class Trip { public List<Good> Goods { get; set; } public string Time { get; set; } public Trip() { Goods = new List<Good>(); } [ScriptIgnore] public decimal Total { get { decimal t = 0; foreach (Good g in Goods) t += g.Total; return t; } } }

    /// Adds up what is being bought and tells which package is really cheaper, by weight, volume or unit.
    public static class Market
    {
        public const int Minutes = 45; // a trip nobody talks about for this long is over
        static readonly Dictionary<string, object[]> Units = MakeUnits();
        static Dictionary<string, object[]> MakeUnits()
        {
            Dictionary<string, object[]> d = new Dictionary<string, object[]>(); Action<string, string, decimal> add = delegate(string words, string unit, decimal by) { foreach (string w in words.Split(' ')) d[w] = new object[] { unit, by }; };
            add("quilo quilos kilo kilos kg quilograma quilogramas k", "kg", 1); add("grama gramas g gr", "kg", .001m); add("litro litros l lt", "L", 1); add("ml mililitro mililitros", "L", .001m); add("unidade unidades un rolo rolos ovos folhas capsulas", "un", 1); return d;
        }
        const string Packs = "pacote pacotes caixa caixas lata latas garrafa garrafas fardo fardos saco sacos pote potes vidro vidros embalagem embalagens bandeja bandejas x", Reais = "reais real conto contos pila pilas", Cents = "centavo centavos";
        const string Empty = "de do da dos das com cada por o a os as um uma e no na peguei pegando pego coloquei levei levando levo comprei comprando ta custa custando ou versus contra sai saiu deu preco valor mercado item mais aqui r$ duzia duzias";
        const string Asking = "qual quais compensa compensar vale mais a pena o que box me fala diz melhor entre rende custa sai";
        static bool In(string w, string set) { return Talk.In(w, set); }

        /// null when there is no product, or neither a price nor a size.
        public static Good Parse(string text) { Good g = Segment(Talk.Read(text)); return g == null || g.Name == "" ? null : g; }
        /// Money or a measure in the sentence: enough to take it as something being bought while a trip is open.
        public static bool Looks(string text) { foreach (Word w in Talk.Read(text)) if (w.N == "r$" || In(w.N, Reais) || In(w.N, Cents) || Units.ContainsKey(w.N)) return true; return false; }

        /// "arroz de 1 kg por 23 ou 1,5 kg por 30": two or more packages that can be compared, or none.
        public static List<Good> Options(string text)
        {
            List<List<Word>> parts = new List<List<Word>>(); parts.Add(new List<Word>()); List<Word> t = Talk.Read(text); bool or = t.Exists(delegate(Word w) { return In(w.N, "ou versus vs contra"); });
            for (int i = 0; i < t.Count; i++)
            {
                if (In(t[i].N, "ou versus vs contra")) { parts.Add(new List<Word>()); continue; }
                if (!or && i > 0 && i + 1 < t.Count && (t[i].Raw == "e" && In(t[i + 1].N, "o a os as um uma") || (t[i].N == "o" || t[i].N == "a") && In(t[i + 1].N, "outro outra") || t[i].N == "ja" && t[i + 1].N == "o")) { parts.Add(new List<Word>()); i++; continue; } parts[parts.Count - 1].Add(t[i]);
            }
            List<Good> l = new List<Good>(); if (parts.Count < 2) return l; string last = ""; foreach (List<Word> p in parts) { Good g = Segment(p); if (g == null) continue; List<string> name = new List<string>(); foreach (string w in g.Name.Split(' ')) if (w != "" && !In(Talk.Plain(w), Asking)) name.Add(w); g.Name = string.Join(" ", name.ToArray()); if (g.Name == "") g.Name = last; else last = g.Name; if (g.Each > 0) l.Add(g); }
            foreach (Good g in l) if (g.Unit != l[0].Unit) return new List<Good>(); if (l.Count < 2) l.Clear(); return l;
        }

        static Good Segment(List<Word> t)
        {
            List<string> name = new List<string>(); int count = 0; decimal size = 0, price = 0; string unit = null; decimal? wait = null; bool money = false; int i = 0;
            Action settle = delegate { if (wait == null) return; decimal v = wait.Value; wait = null; if (count == 0 && size == 0 && price == 0 && name.Count == 0 && v == Math.Floor(v) && v >= 1 && v <= 50) count = (int)v; else if (price == 0) price = v; };
            while (i < t.Count)
            {
                string w = t[i].N; decimal v, c; int n, m; object[] u; if (w == "r$") { money = true; i++; continue; }
                bool half = In(w, "meio meia") && !(i + 1 < t.Count && In(t[i + 1].N, "duzia")); if (half) { v = .5m; n = i + 1; } else if (!Talk.Number(t, i, out v, out n)) n = i;
                if (n > i)
                {
                    settle(); if (In(t[n - 1].N, "duzia duzias")) { size = v; unit = "un"; i = n; continue; } string after = n < t.Count ? t[n].N : ""; bool and = n + 1 < t.Count && t[n].Raw == "e"; i = n;
                    if (money || In(after, Reais)) { if (In(after, Reais)) i++; price = v; money = false; if (i + 1 < t.Count && t[i].Raw == "e" && Talk.Number(t, i + 1, out c, out m) && c < 100) { price += c / 100; i = m; if (i < t.Count && In(t[i].N, Cents)) i++; } }
                    else if (In(after, Cents)) { price += v / 100; i++; }
                    else if (Units.TryGetValue(after, out u)) { size = v * (decimal)u[1]; unit = (string)u[0]; i++; if (i + 1 < t.Count && t[i].Raw == "e" && In(t[i + 1].N, "meio meia")) { size = (v + .5m) * (decimal)u[1]; i += 2; } }
                    else if (In(after, Packs)) { count = (int)Math.Max(1, Math.Min(9999, v)); i++; }
                    else if (and && price == 0 && Talk.Number(t, n + 1, out c, out m) && c < 100 && (m >= t.Count || In(t[m].N, Empty))) { price = v + c / 100; i = m; }
                    else wait = v; continue;
                }
                if (In(w, "duzia duzias")) { size = 12; unit = "un"; i++; continue; } if (Units.TryGetValue(w, out u) && size == 0 && ((string)u[0] != "un" || name.Count > 0)) { size = (decimal)u[1]; unit = (string)u[0]; i++; continue; }
                if (!In(w, Packs) && !In(w, Empty) && !In(w, Reais) && !In(w, Cents) && w.Length > 0 && char.IsLetter(w[0])) { if (wait != null && name.Count == 0 && price == 0 && count == 0 && wait.Value == Math.Floor(wait.Value) && wait.Value >= 1 && wait.Value < 9999) { count = (int)wait.Value; wait = null; } name.Add(t[i].Raw.ToLower(Talk.Br)); } i++;
            }
            settle(); if (price == 0 && size == 0) return null; Good g = new Good(); g.Name = string.Join(" ", name.ToArray()); g.Count = Math.Max(1, count); g.Size = size; g.Unit = unit; g.Price = price; return g;
        }

        static string Base(string unit) { return unit == "kg" ? Lang.T("o quilo") : unit == "L" ? Lang.T("o litro") : Lang.T("cada"); }
        public static string Size(decimal v, string unit) { return unit == "un" ? Talk.Say(v) + Lang.T(" un") : v < 1 ? Talk.Say(v * 1000) + (unit == "kg" ? " g" : " ml") : Talk.Say(v) + " " + unit; }
        static int Less(decimal cheap, decimal dear) { return (int)Math.Round((dear - cheap) / dear * 100, MidpointRounding.AwayFromZero); }
        /// Which of the packages is worth it. null when they cannot be compared.
        public static string Compare(List<Good> l)
        {
            if (l.Count < 2) return null; Good best = l[0], worst = l[0]; foreach (Good g in l) { if (g.Each < best.Each) best = g; if (g.Each > worst.Each) worst = g; } if (best.Each == worst.Each) return Lang.T("Dá no mesmo: ") + Talk.Money(best.Each) + " " + Base(best.Unit) + ".";
            return Lang.T("O de ") + Size(best.Size, best.Unit) + Lang.T(" rende mais: ") + Talk.Money(best.Each) + " " + Base(best.Unit) + Lang.T(", contra ") + Talk.Money(worst.Each) + ". " + Less(best.Each, worst.Each) + Lang.T("% mais barato.");
        }
        /// What to say after something goes in the basket.
        public static string Added(Trip t, Good g)
        {
            string s = Talk.Upper(g.Name) + (g.Price > 0 ? ": " + Talk.Money(g.Total) : Lang.T(" anotado")) + (g.Each > 0 && g.Size != 1 ? ", " + Talk.Money(g.Each) + " " + Base(g.Unit) : "") + "."; Good rival = null; foreach (Good x in t.Goods) if (x != g && x.Group == g.Group && x.Unit == g.Unit && x.Each > 0 && (rival == null || x.Each < rival.Each)) rival = x;
            if (rival != null && g.Each > 0 && rival.Each != g.Each) { bool me = g.Each < rival.Each; s += " " + (me ? Lang.T("Esse") : Talk.Upper(rival.Name) + Lang.T(" de ") + Size(rival.Size, rival.Unit)) + Lang.T(" rende mais, ") + Less(me ? g.Each : rival.Each, me ? rival.Each : g.Each) + Lang.T("% mais barato."); } return s + " Total: " + Talk.Money(t.Total) + ".";
        }
        public static string Line(Good g) { return (g.Count > 1 ? g.Count + "x " : "") + Talk.Upper(g.Name) + (g.Size > 0 ? " " + Size(g.Size, g.Unit) : "") + (g.Price > 0 ? ", " + Talk.Money(g.Total) : "") + (g.Each > 0 && g.Size != 1 ? " (" + Talk.Money(g.Each) + "/" + g.Unit + ")" : ""); }
        /// Ends the trip: the list becomes a note, the total becomes spending and what was bought leaves the shopping list.
        public static string Close(Diary d, DateTime now)
        {
            Trip t = d.Trip; d.Trip = null; d.Dirty = true; if (t == null || t.Goods.Count == 0) return Lang.T("Mercado fechado, sem nada anotado."); string note = Lang.T("Mercado, ") + Talk.Money(t.Total); foreach (Good g in t.Goods) note += "\n• " + Line(g); Jot j = new Jot(); j.Text = note; j.Time = Store.Stamp(now); d.Notes.Add(j);
            if (t.Total > 0) { Spend s = new Spend(); s.Value = t.Total; s.Title = Lang.T("Mercado"); s.Group = Lang.T("Mercado"); s.Time = Store.Stamp(now); d.Money.Add(s); } int gone = 0; foreach (Good g in t.Goods) foreach (Item i in d.Missing) if (Grocery.Key(i.Name).Split(' ')[0] == Grocery.Key(g.Name).Split(' ')[0]) { i.Done = true; gone++; }
            return Lang.T("Mercado fechado: ") + (t.Goods.Count == 1 ? "1 item" : t.Goods.Count + Lang.T(" itens")) + (t.Total > 0 ? ", " + Talk.Money(t.Total) + Lang.T(", já nos gastos") : "") + Lang.T(". A lista ficou nas notas.") + (gone > 0 ? Lang.T(" Risquei ") + (gone == 1 ? "1 item" : gone + Lang.T(" itens")) + Lang.T(" da lista de compras.") : "");
        }
    }
}
