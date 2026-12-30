using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// The way from the button to the words, with invented sound: what is said while the ear opens, which part failed, and which way into the computer is better. No microphone.
    static partial class Tests
    {
        /// A microphone that gives the pieces it was told to, and then ends or goes on with the last one.
        sealed class Inlet_ : ISource { readonly Func<int, short[]> make; int n; internal volatile bool Closed; internal Inlet_(Func<int, short[]> make) { this.make = make; } public bool Read(short[] b) { short[] s = make(n++); if (s == null) return false; s.CopyTo(b, 0); Thread.Sleep(1); return true; } public void Dispose() { Closed = true; } }
        static short[] Noise_(Random luck, double loud, double tone) { short[] b = new short[Hearer.Slice]; for (int i = 0; i < b.Length; i++) b[i] = (short)Math.Max(-32768, Math.Min(32767, loud * Math.Sqrt(-2 * Math.Log(1 - luck.NextDouble())) * Math.Cos(2 * Math.PI * luck.NextDouble()) + tone * Math.Sin(2 * Math.PI * 440 * i / Hearer.Rate))); return b; }

        static void Opening_()
        {
            foreach (string how in new string[] { "abre a tempo", "não abre", "demora demais", "a pessoa para antes" })
            {
                Little_ l = new Little_(); l.End = 4; Better_ f = new Better_(); using (ManualResetEvent ready = new ManualResetEvent(false)) { Hearer.Small = delegate { return l; }; bool none = how == "não abre"; Hearer.Fine = delegate { ready.WaitOne(60000); return none ? null : f; }; StringBuilder said = new StringBuilder(); using (Hearer h = new Hearer("pt"))
                    {
                        h.Apart = true; h.Final = delegate(string t) { lock (said) said.Append("[" + t + "]"); }; Func<string> now = delegate { lock (said) return said.ToString(); }; for (int i = 0; i < 10; i++) h.Feed(Beep_(i)); bool drained = Until(delegate { return h.Waiting == 0 && l.Count == 10; }); bool kept = now() == "" && h.Pending && h.Talking;
                        if (how == "demora demais") { for (int i = 0; i < Hearer.Patience + 5; i++) h.Feed(Beep_(-1)); bool gave = Until(delegate { return now() == "[leve]"; }); ready.Set(); Check("ouvido atento que demora demais não segura a frase para sempre " + now(), drained && kept && gave && !h.Pending); continue; }
                        if (how == "a pessoa para antes") { Thread late = new Thread(delegate() { Thread.Sleep(100); ready.Set(); }); late.Start(); h.Finish(); late.Join(); Check("quem para de ditar antes de o ouvido abrir não perde o que disse " + now(), drained && kept && now() == "[fim]" && f.All == "0 1 2 3 4 5 6 7 8 9"); continue; }
                        ready.Set(); if (none) { bool gave = Until(delegate { if (h.Waiting == 0) h.Feed(Beep_(-1)); return now() == "[leve]"; }); Check("sem o ouvido atento, vale o que o leve escreveu " + now(), drained && kept && gave); continue; }
                        bool up = Until(delegate { if (h.Waiting == 0) h.Feed(Beep_(-1)); return f.Fed > 0; }); h.Feed(Beep_(11)); h.Finish(); Check("o que foi dito enquanto o ouvido atento abria chega a ele desde o começo, uma vez só: " + f.All + " " + now(), drained && kept && up && f.All == "0 1 2 3 4 5 6 7 8 9 11" && now() == "[fim]");
                    } }
            }
            { /* the good ear becomes ready exactly between the two looks at it: there used to be a second one opened over the first */
                Little_ l = new Little_(); Hearer.Small = delegate { return l; }; int opened = 0; bool open = false; Hearer.Fine = delegate { Interlocked.Increment(ref opened); return new Better_(); }; using (Hearer h = new Hearer("pt")) { h.Apart = true; int looks = 0; h.Light = delegate { if (++looks == 2) Until(delegate { return h.Ready; }); return false; }; for (int i = 0; i < 6; i++) h.Feed(Beep_(-1)); h.Finish(); open = h.Ready; } Check("o ouvido atento abre uma vez só, mesmo ficando pronto no meio da conferência (" + opened + ")", opened == 1 && open);
            }
        }

        static void Faults_()
        {
            Func<string, bool> sharp = Hearer.Sharp; Hearer.Sharp = delegate { return false; }; Hearer.Small = delegate { return new Little_(); }; Random luck = new Random(11); try
            {
                Table("qual parte falhou, pelo som", new string[] { "0 0|1", "3 0|2", "1100 0|3", "40 0|6", "30 900|4" }, delegate(string s) { string[] p = s.Split(' '); using (Hearer h = new Hearer("pt")) { for (int i = 0; i < 40; i++) h.Feed(Noise_(luck, double.Parse(p[0]), i >= 15 && i < 30 ? double.Parse(p[1]) : 0)); return h.Trace.Fault.ToString(); } });
            }
            finally { Hearer.Sharp = sharp; }
            Audition a = new Audition(); Check("sem nenhum pedaço de som, foi o microfone", a.Fault == Audition.Silent); a.Pieces = 50; a.Waiting = true; Check("o ouvido que não abriu a tempo é dito", a.Fault == Audition.Opening); a.Words = 2; Check("com palavras não há falha", a.Fault == Audition.Fine); HashSet<string> all = new HashSet<string>(); for (int i = 1; i <= 6; i++) all.Add(Audition.Say(i)); Check("cada falha tem a sua frase", all.Count == 6 && !all.Contains(""));
            using (Hearer low = new Hearer("pt")) { double quiet = 0, voice = 0; for (int i = 0; i < 30; i++) { low.Feed(Noise_(luck, 4, i >= 20 ? 150 : 0)); if (i == 19) quiet = low.Level; voice = low.Level; } Check("quem tem microfone baixo também vê as barras se mexerem (" + quiet.ToString("0.00") + ", " + voice.ToString("0.00") + ")", quiet < .15 && voice > .5); }
        }

        static void Paths_()
        {
            short[] two = new short[Hearer.Slice * 2], same = new short[two.Length]; for (int i = 0; i < Hearer.Slice; i++) { short v = (short)(3000 * Math.Sin(i * .17)); two[2 * i] = v; two[2 * i + 1] = (short)-v; same[2 * i] = same[2 * i + 1] = v; } Check("microfone com um lado invertido não some ao virar um canal só", Gate.Loud(new Blend().Join(two, 2)) > 2000 && Gate.Loud(new Blend().Join(same, 2)) > 2000 && new Blend().Join(two, 1).Length == two.Length);
            { Func<string, bool> was_ = Again.Wanted; Func<bool> soon_ = Again.Soon; try { Again.Wanted = delegate(string t) { return t.StartsWith("box"); }; Again.Soon = delegate { return false; }; bool deaf = !Again.Worth("") && !Again.Worth("que calor") && Again.Worth("box box abre"); Again.Soon = delegate { return true; }; Check("a segunda leitura só ocupa memória quando a fala é com o programa", deaf && Again.Worth("")); } finally { Again.Wanted = was_; Again.Soon = soon_; } }
            { string home_ = Parcel.Home, at_ = Path.Combine(Path.GetTempPath(), "boxbox-releitura-" + Guid.NewGuid()); try { Parcel.Home = at_; Directory.CreateDirectory(Again.Folder); DateTime t_ = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc); Again.Opened(false, t_); bool rests = Again.Resting(t_.AddSeconds(30)), back = !Again.Resting(t_.AddSeconds(61)), said = Again.Trouble != null; Again.Opened(false, t_); bool more_ = Again.Resting(t_.AddMinutes(4)) && !Again.Resting(t_.AddMinutes(6)); Again.Opened(true, t_); Check("a segunda leitura que não abriu tenta de novo mais tarde, e os Ajustes dizem", rests && back && said && more_ && !Again.Resting(t_) && Again.Trouble == null); } finally { Again.Opened(true, DateTime.UtcNow); Parcel.Home = home_; Wipe(at_); } }
            Check("a segunda leitura fala com a biblioteca no formato dela " + Again.Shape, IntPtr.Size != 8 || Again.Shape == "640 104 544 560"); Table("qual das duas leituras vale", new string[] { "Abri o navegador|Abre o navegador.|Abre o navegador", "|Пара.|Para", "|Wow, eh.|", "|Para.|Para", "Abre um têni que desenho um gato|Abre o Paint e desenha um gato.|Abre o Paint e desenha um gato", "Liga o overlay||Liga o overlay", "Pode ser uma nega maluca|Oh nein.|Pode ser uma nega maluca", "Pode ser de cenoura|Thank you so much.|Pode ser de cenoura", "Que cor|Que horas são agora em Lisboa.|Que horas são agora em Lisboa", "Ao mesmo|Aumenta o volume bem alto.|Aumenta o volume bem alto" }, delegate(string row) { string[] p_ = row.Split('|'); return Again.Pick(p_[0], p_[1]); });
            { Func<string, bool> mine_ = Again.Mine; try { Again.Mine = delegate(string t) { return t.StartsWith("Vó, vó, me"); }; Check("a primeira leitura não ouviu nada, e a segunda ouviu o nome e um pedido: vale; barulho virado palavra, não", Again.Pick("", "Vó, vó, me lembra de regar as plantas.") == "Vó, vó, me lembra de regar as plantas" && Again.Pick("", "Vó, vó, chegou.") == ""); } finally { Again.Mine = mine_; } }
            { List<string> h_ = Again.Hints(new string[] { "Paint", "Pa: int", "Steam", "Qwx", "Nome Comprido Demais Para Ser Dica", "Paint" }, new string[] { "<blk> 0", "\u2581Pa 1", "int 2", "\u2581Ste 3", "am 4", "\u2581S 5" }); Check("nomes de programas viram dica nas peças do modelo [" + string.Join(";", h_.ToArray()) + "]", h_.Count == 2 && h_[0] == "\u2581Pa int" && h_[1] == "\u2581Ste am"); }
            Weight w = Keen.Sure("{ \"text\": \" abre o navegador\", \"tokens\": [\"a\",\"b\"], \"ys_probs\": [-0.2, -0.4], \"is_final\": false }"), no = Keen.Sure("{ \"text\": \"\", \"ys_probs\": [] }"); Check("lê quanta certeza o ouvido atento teve", w.Text == "abre o navegador" && w.Tokens == 2 && Math.Abs(w.Sure + .3) < .001 && no.Tokens == 0 && Keen.Sure("x").Tokens == 0);
            DateTime day = new DateTime(2026, 5, 4); Func<string, Ways> made = delegate(string s) { Ways l = new Ways(); foreach (string p in s.Split(' ')) { string[] q = p.Split('='); Weight x = new Weight(); x.Sure = -int.Parse(q[1]) / 100.0; x.Tokens = q.Length > 2 ? int.Parse(q[2]) : 30; l.Add("m", q[0], x, day); } return Ways.Parse(l.Text, day.AddDays(2)); };
            Table("o caminho do microfone, pelo que foi medido", new string[] { "conversa=20 fala=25 mapa=70|conversa não", "conversa=60 fala=20 mapa=70|fala sim", "conversa=20 fala=60 mapa=70|conversa sim", "conversa=20 fala=17 mapa=24|conversa não", "conversa=5=6 fala=40 mapa=20|mapa não", "conversa=20 conversa=20 conversa=20 fala=25 mapa=24|conversa sim", "conversa=20|conversa não" }, delegate(string s) { Ways l = made(s); return l.Best("m", false) + (l.Settled("m", false) ? " sim" : " não"); }); Ways c = made("conversa=20 fala=30 mapa=70"); Check("quem escuta o tempo todo nunca usa o modo de chamada, a medida é de cada microfone e vale um mês", c.Best("m", true) == "fala" && c.Best("outro", false) == null && Ways.Parse(c.Text, day.AddDays(40)).Best("m", false) == null);
            Weight bad = new Weight(), good = new Weight(); bad.Tokens = 20; bad.Sure = -.9; bad.Text = "errado"; good.Tokens = 9; good.Sure = -.2; good.Text = "certo"; Check("só palavras boas de outro caminho são aproveitadas", Routes.Rescue(new Weight[] { bad, null, good }) == "certo" && Routes.Rescue(new Weight[] { bad, null }) == null);

            Func<string, ISource> make = Routes.Make; Func<string> which = Routes.Which; string home = Parcel.Home, dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); bool always = Routes.Always; try
            {
                Parcel.Home = dir; Routes.Always = false; Routes.Which = delegate { return "m"; }; Dictionary<string, Inlet_> open = new Dictionary<string, Inlet_>(); Routes.Make = delegate(string way) { if (way == Ways.Call) throw new IOException(); int v = way == Ways.Speech ? 0 : 7; Inlet_ s = new Inlet_(delegate(int i) { return Beep_(v == 0 ? -1 : v); }); lock (open) open[way] = s; return s; };
                short[] b = new short[Hearer.Slice]; using (Routes r = new Routes()) { string first = r.Way; for (int i = 0; i < 16; i++) r.Read(b); Check("caminho que não abre é pulado, e o que não dá som nenhum é trocado: " + first + ", " + r.Way, first == Ways.Speech && r.Way == Ways.Old && r.Read(b) && Little_.Number(b) == 7 && open[Ways.Speech].Closed); }
                Routes.Make = delegate(string way) { int v = way == Ways.Call ? 1 : way == Ways.Speech ? 2 : 3; Inlet_ s = new Inlet_(delegate(int i) { return Beep_(v); }); lock (open) open[way] = s; return s; }; using (Routes r = new Routes())
                {
                    r.Measure(); string[] names = null; List<short[]> clips = null; bool full = Until(delegate { r.Read(b); clips = r.Clips(out names); return clips.Count == 3 && clips.TrueForAll(delegate(short[] x) { return x != null && x.Length >= Hearer.Rate; }); }); Check("os outros caminhos ouvem a mesma frase ao lado, e quem está ouvindo vai por último", full && string.Join(" ", names) == "fala mapa conversa" && Little_.Number(clips[0]) == 2 && Little_.Number(clips[2]) == 1);
                    Little_ l = new Little_(); Better_ f = new Better_(); Func<string, bool> sharp = Hearer.Sharp; Hearer.Sharp = delegate { return true; }; Hearer.Small = delegate { return l; }; Hearer.Fine = delegate { return f; }; Weight[] got = null; try { using (Hearer h = new Hearer("pt")) { h.Apart = true; bool up = Until(delegate { if (h.Waiting == 0) h.Feed(Beep_(-1)); return f.Fed > 0; }); int fed = f.Fed; f.During = delegate { h.Feed(Beep_(8)); }; h.Weigh(clips, delegate(Weight[] x) { got = x; }); bool done = Until(delegate { return got != null; }); h.Finish(); Check("compara os caminhos sem deixar de ouvir quem fala", up && done && got.Length == 3 && got[0].Text == "2" && got[1].Text == "3" && got[2].Text == "1" && f.All == "8 8 8"); } } finally { Hearer.Sharp = sharp; }
                    bool settled = got != null && r.Note(names, got); Check("o melhor caminho fica anotado, só com números", settled && !r.Measuring && Ways.Load().Best("m", false) == "fala"); foreach (string line in File.ReadAllLines(Ways.Notes)) if (!System.Text.RegularExpressions.Regex.IsMatch(line, @"^m\|(?:fala|mapa|conversa)\|\d+\|\d+\|-?[\d.]+\|2\d{3}-\d\d-\d\d$")) Check("linha estranha na anotação: " + line, false);
                }
                using (Routes r = new Routes()) Check("na próxima vez já começa pelo melhor", r.Way == "fala" && !r.Unsettled); foreach (Inlet_ s in open.Values) if (!s.Closed) Check("um caminho ficou aberto", false);
            }
            finally { Routes.Make = make; Routes.Which = which; Routes.Always = always; Parcel.Home = home; Wipe(dir); }
        }
    }
}
