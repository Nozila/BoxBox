using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One test the person agreed to do, kept from one day to the next.
    public sealed class Attempt
    {
        public string Id { get; set; } public string Group { get; set; } public string Title { get; set; } public string Sign { get; set; } public string Begun { get; set; } public string Ended { get; set; }
        /// null: going on. limpa: the falls stopped and it can be told; confirmada: they stopped, and came back with it; voltou: they stopped and came back without it; caiu: it fell during the test; memoria: the memory test found errors; limpomemoria: it found none; feita: the person had done it before, and it fell after; parada: left halfway; pulada: another one was wanted first.
        public string Result { get; set; } public double Hours { get; set; } public double Need { get; set; } public string Fell { get; set; } public string Undo { get; set; }
        public bool Going { get { return Result == null; } } public bool Answered { get { return Result != null && Result != "parada" && Result != "pulada"; } } public bool Cured { get { return Result == "limpa" || Result == "confirmada"; } }
        public string Verdict { get { return Result == "limpa" ? Lang.T("As quedas pararam") : Result == "confirmada" ? Lang.T("Confirmado: era isso") : Result == "voltou" ? Lang.T("Parou por um tempo e voltou a cair") : Result == "caiu" ? Lang.T("Continuou caindo: não era só isso") : Result == "memoria" ? Lang.T("O teste achou erros na memória") : Result == "limpomemoria" ? Lang.T("O teste não achou erros na memória") : Result == "feita" ? Lang.T("Feito antes, e caiu de novo depois") : Result == "parada" ? Lang.T("Parado antes de responder") : Lang.T("Em andamento"); } }
    }

    /// A test the program may suggest. It is always the person who does it, everything can be put back, and nothing here makes the processor weaker or moves a voltage.
    public sealed class Idea
    {
        public string Id, Title, What, Answers, Undo, Sign; /* the thing it takes away, as Weighed.Key says it */ public double Weight; public bool Once; /* answered by the test itself, and not by the days after it */ internal Predicate<Change> Done; internal Predicate<Happening> Seen; public string Why = "";
    }

    /// How often it fell before.
    sealed class Rate { public double Hours, Longest; public int Falls; public bool Loaded; public DateTime From; public double Need { get { return Math.Max(Diagnosis.Enough(Hours, Falls), Longest); } } }
    /// Where a test is right now.
    sealed class Standing { public string State; /* wait, run, fell, clean, faulty, sound */ public double Hours, Need, Luck = 1; public DateTime From, Fell; public string Text = ""; }

    /// The proof by elimination: one test at a time, compared with the rhythm of the falls before it.
    static class Proving
    {
        public const string Name = "provas.json"; static readonly CultureInfo Br = Lang.Culture; public static readonly string[] Groups = { "placa", "sistema", "disco", "jogo" };
        public static List<Attempt> Load(string folder) { try { string f = Path.Combine(folder, Name); if (File.Exists(f)) { List<Attempt> l = Store.Js().Deserialize<List<Attempt>>(Store.Text(f)); if (l != null) { l.RemoveAll(delegate(Attempt a) { return a == null || a.Id == null || a.Group == null || Store.Time(a.Begun) == DateTime.MinValue; }); return l; } } } catch (Exception) { } return new List<Attempt>(); }
        public static bool Save(string folder, List<Attempt> l) { return Store.Write(Path.Combine(folder, Name), Store.Js().Serialize(l)); }
        static string H(double h) { return h < 1 ? Math.Round(h * 60).ToString("0") + " min" : h.ToString(h < 10 ? "0.#" : "0", Br) + " h"; }
        static string On(DateTime t) { return t.ToString(Lang.F("dd/MM HH:mm"), Br); }

        /// The rhythm until a moment. Falls in play are counted against hours of play; as soon as one came outside it, against the hours the computer was on.
        public static Rate Pace(Ground g, string group, DateTime until, bool plain = false)
        {
            List<DateTime> all = g.Moments_(group).FindAll(delegate(DateTime t) { return t < until; }); if (all.Count == 0) return null; List<Slot> load = g.Loaded(); bool work = !plain && (group == "placa" || group == "jogo") && load.Count > 0; List<DateTime> l = work ? all.FindAll(delegate(DateTime t) { return t >= load[0].From; }) : all; if (work && (l.Count < 2 || l.Exists(delegate(DateTime t) { return !Slots.Has(load, t, 600); }))) { work = false; l = all; }
            List<Slot> on = work ? load : Slots.Since(g.Awake.On, Ground.Earliest(g.Now), g.Now); if (on.Count == 0 || l.Count == 0) return null; Rate r = new Rate { Loaded = work, From = on[0].From, Falls = l.Count, Hours = Slots.Between(on, on[0].From, until) }; DateTime last = on[0].From; foreach (DateTime t in l) { r.Longest = Math.Max(r.Longest, Slots.Between(on, last, t)); last = t; } r.Longest = Math.Max(r.Longest, Slots.Between(on, last, until)); return r;
        }

        /// Which test is worth doing, the best first. What the records already accuse comes before what is only usual.
        public static List<Idea> Ideas(Ground g, string group, List<Weighed> weighed)
        {
            List<Idea> l = new List<Idea>(); Action<double, string, string, string, string, string, string> add = delegate(double weight, string id, string sign, string title, string what, string answers, string undo) { if (!l.Exists(delegate(Idea x) { return x.Id == id; })) l.Add(new Idea { Weight = weight, Id = id, Sign = sign, Title = title, What = what, Answers = answers, Undo = undo }); };
            Failure last = g.Falls.FindLast(delegate(Failure f) { return Cross.Of(f) == group; }); if (last == null) return l; if (group == "placa" && last.Offset > 0) { add(100, "original", null, Lang.T("Voltar a placa de vídeo ao original"), Lang.T("Desligue o undervolt em Desempenho e siga usando como sempre."), Lang.T("Se as quedas vêm do ajuste ou de antes dele."), Lang.T("Ligar de novo a mesma chave.")); l[0].Done = delegate(Change c) { return c.Kind == "undervolt" && c.Value == "0"; }; }
            foreach (Weighed w in weighed) if (w.Likely || w.State == "open" && w.With >= 2 && (double)w.With / w.Falls > w.Share) { int n = l.Count; Blamed(w, g.Laptop, w.State == "strong" ? 90 : w.State == "weak" ? 80 : 30, add); for (int i = n; i < l.Count; i++) if (w.Likely) l[i].Why = w.Title + ". " + w.Text; }
            bool gone = g.Falls.Exists(delegate(Failure f) { return f.Gone; }), black = g.Falls.Exists(delegate(Failure f) { return f.Kind == "black"; }); Predicate<string> free = delegate(string kind) { return !weighed.Exists(delegate(Weighed w) { return w.Kind == kind && w.State == "out"; }); };
            string drain = g.Laptop ? Lang.T("Desligue o computador, tire da tomada e segure o botão de ligar por 40 segundos. Depois ligue normalmente.") : Lang.T("Desligue o computador, tire o cabo da tomada e segure o botão de ligar por 40 segundos. Depois ligue normalmente."), wall = g.Laptop ? Lang.T("Ligue o carregador direto na parede, em outra tomada, sem régua, extensão nem adaptador.") : Lang.T("Ligue o computador direto na parede, em outra tomada, sem régua, extensão nem nobreak.");
            if (group == "placa" || group == "sistema") { add(gone ? 60 : black ? 50 : 40, "descarga", null, Lang.T("Descarregar a energia que sobra nas peças"), drain, Lang.T("Se uma peça ficou presa em um estado ruim, que reiniciar não limpa."), Lang.T("Não há o que desfazer: nada é mudado.")); add(black ? 48 : 35, "tomada", null, Lang.T("Usar outra tomada"), wall, Lang.T("Se a energia que chega ao computador participa das quedas."), Lang.T("Voltar para a tomada de antes.")); }
            if (group == "placa")
            {
                List<Failure> card = g.Falls.FindAll(delegate(Failure f) { return f.Graphics; }); bool other = Diagnosis.Under(card, g.Changes).Count > 1; Change now = g.Changes.FindLast(delegate(Change c) { return c.Kind == "driver" || c.Kind.StartsWith("video-"); });
                if (!other) { add(45, "driverplaca", null, Lang.T("Outra versão do driver da placa de vídeo"), Lang.T("Baixe uma versão mais antiga no site do fabricante da placa e escolha a instalação limpa. O Box Box não troca o driver por você."), Lang.T("Se a culpa é da versão instalada. Caindo com duas versões, o driver sozinho sai da lista."), now == null ? Lang.T("Instalar de novo a versão de hoje.") : Lang.T("Instalar de novo a de hoje: ") + now.Text + "."); l[l.Count - 1].Done = delegate(Change c) { return c.Kind == "driver" || c.Kind.StartsWith("video-"); }; }
                if (free("placa_c") && free("placaquente")) add(28, "calor", null, CoolTitle, Cool, CoolAnswers, Lang.T("Não há o que desfazer: nada é mudado."));
                if (g.Nvidia && !card.Exists(delegate(Failure f) { return f.Steady; })) { add(25, "estabilidade", null, Lang.T("Usar o modo estabilidade"), Lang.T("Ligue a chave Modo estabilidade, nesta página. Ele só segura o clock da placa de vídeo, dentro do normal dela. O processador fica livre."), Lang.T("Se a placa cai até sem esforço. Caindo assim, sobra a própria placa ou a energia dela."), Lang.T("Desligar a mesma chave.")); l[l.Count - 1].Done = delegate(Change c) { return c.Kind == "steady" && c.Value == "1"; }; }
            }
            if (group == "sistema") { bool ram = g.Falls.Exists(delegate(Failure f) { return f.Kind == "blue" && !f.Graphics && Array.IndexOf(new string[] { "0x1A", "0x50", "0xA", "0xD1", "0x1E", "0x124" }, f.Code) >= 0; }); add(ram ? 70 : 42, "memoria", null, Lang.T("O teste de memória do Windows"), Lang.T("Salve tudo, procure Diagnóstico de Memória do Windows no menu Iniciar e escolha reiniciar agora. Leva uns 20 minutos, e eu leio o resultado depois."), Lang.T("Se a memória do computador tem erros."), Lang.T("Não há o que desfazer: nada é mudado.")); Idea m = l.Find(delegate(Idea x) { return x.Id == "memoria"; }); m.Once = true; m.Seen = delegate(Happening h) { return h.Kind == "memoria"; }; }
            if (group == "disco") { add(60, "cabo", null, Lang.T("Trocar o cabo do disco"), Lang.T("Copie antes o que for importante. Depois use outro cabo, no mesmo lugar."), Lang.T("Se o cabo é que falha."), Lang.T("Voltar o cabo de antes.")); add(55, "porta", null, Lang.T("Usar outra porta USB"), Lang.T("Ligue o disco em outra porta, direto no computador, sem hub."), Lang.T("Se a porta ou o hub é que falha."), Lang.T("Voltar para a porta de antes.")); }
            if (group == "jogo") { add(60, "arquivos", null, Lang.T("Conferir os arquivos do jogo"), Lang.T("Na loja em que o jogo foi instalado, use a opção de verificar ou reparar os arquivos."), Lang.T("Se algum arquivo do jogo está estragado."), Lang.T("Não há o que desfazer: a loja só repõe o que falta.")); add(40, "sobreposicao", null, Lang.T("Jogar sem nada desenhando sobre o jogo"), Lang.T("Desligue as sobreposições da loja, do programa de voz e do Box Box."), Lang.T("Se um programa que desenha sobre o jogo é que o derruba."), Lang.T("Ligar de novo cada uma.")); }
            l.Sort(delegate(Idea a, Idea b) { int c = b.Weight.CompareTo(a.Weight); return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id); }); return l;
        }
        static string CoolTitle { get { return Lang.T("Dar mais ar ao computador"); } }
        static string Cool { get { return Lang.T("Com ele desligado, limpe as saídas de ar. Depois use em superfície dura, com a traseira levantada e nada tapando a ventilação."); } }
        static string CoolAnswers { get { return Lang.T("Se o calor participa das quedas."); } }
        /// The test that takes away one thing the records point at.
        static void Blamed(Weighed w, bool laptop, double weight, Action<double, string, string, string, string, string, string> add)
        {
            string same = Lang.T("Se as quedas param quando isso não está presente."), back = Lang.T("Voltar a usar como antes."), what = w.Kind == "instalou" ? Happenings.Low(w.Value) : ""; switch (w.Kind)
            {
                case "ia": if (w.Value.StartsWith("placa")) add(weight, "ia", w.Key, Lang.T("Deixar a IA local fora da placa de vídeo"), Lang.T("Em Ajustes, Voz e IA, passe o modelo para o processador ou deixe a IA desligada por uns dias."), same, Lang.T("Voltar a mesma opção.")); break;
                case "leitura": add(weight, "leitura", w.Key, Lang.T("Usar a placa com o Box Box fechado"), Lang.T("Feche o Box Box, no ícone perto do relógio, antes de jogar. As quedas continuam sendo anotadas pelo Windows, e eu leio quando você abrir de novo."), Lang.T("Se a leitura da placa pelo Box Box participa das quedas."), Lang.T("Abrir o Box Box.")); break;
                case "acordou": add(weight, "suspensao", w.Key, Lang.T("Desligar em vez de suspender"), laptop ? Lang.T("Por uns dias, desligue o computador quando parar de usar, e não feche a tampa com ele ligado.") : Lang.T("Por uns dias, desligue o computador quando parar de usar."), Lang.T("Se as quedas vêm de como ele acorda."), Lang.T("Voltar a suspender.")); break;
                case "ligadoha": add(weight, "reiniciar", w.Key, Lang.T("Reiniciar uma vez por dia"), Lang.T("Use Reiniciar, no menu Iniciar. Desligar nem sempre recomeça o Windows do zero."), Lang.T("Se as quedas vêm de muito tempo ligado."), Lang.T("Não há o que desfazer: nada é mudado.")); break;
                case "bateria": add(weight, "natomada", w.Key, Lang.T("Usar só na tomada"), Lang.T("Por uns dias, não use o computador na bateria."), Lang.T("Se as quedas vêm da bateria."), back); break;
                case "trocou": add(weight, "carregador", w.Key, Lang.T("Não mexer no carregador com ele ligado"), Lang.T("Ligue ou tire o carregador só com o computador desligado."), Lang.T("Se as quedas vêm da troca entre tomada e bateria."), back); break;
                case "instalou": if (w.Value != "Vídeo" && w.Value != "Outro") add(weight, "driver:" + w.Value, null, Lang.T("Voltar o driver de ") + what, Lang.T("No Gerenciador de Dispositivos, abra o aparelho, escolha Driver e Reverter Driver. Se a opção estiver apagada, o fabricante do computador tem a versão antiga."), Lang.T("Se a culpa é da versão que entrou antes das quedas."), Lang.T("Atualizar o mesmo driver de novo.")); break;
                case "aparelho": add(weight, "aparelho:" + w.Value, w.Key, Lang.T("Deixar um aparelho USB desligado"), w.Title + Lang.T(". Tire pelo ícone de remover com segurança e use sem ele por uns dias."), same, Lang.T("Ligar o aparelho de novo.")); break;
                case "mexeu": case "falhou": add(weight, "usb", w.Key, Lang.T("Usar só os aparelhos USB que precisa"), Lang.T("Tire hubs, adaptadores e o que não estiver usando, com o computador desligado."), Lang.T("Se um aparelho USB participa das quedas."), Lang.T("Ligar os aparelhos de novo, um por vez.")); break;
                case "programa": add(weight, "programa:" + w.Value, w.Key, Lang.T("Ficar sem um programa: ") + Path.GetFileNameWithoutExtension(w.Value), Lang.T("Não abra esse programa por uns dias. Não precisa desinstalar."), same, Lang.T("Abrir o programa de novo.")); break;
                case "qual": add(weight, "jogo:" + w.Value, w.Key, Lang.T("Dar um descanso a um jogo: ") + w.Title, Lang.T("Jogue outros por uns dias, pelo mesmo tempo de sempre."), Lang.T("Se as quedas são desse jogo ou de qualquer um."), Lang.T("Jogar de novo.")); break;
                case "placa_c": case "placa_w": case "placaquente": case "cpu_c": case "cpu_w": case "cpuquente": add(weight, "calor", null, CoolTitle, Cool, CoolAnswers, Lang.T("Não há o que desfazer: nada é mudado.")); break;
                case "ram": case "memoria": add(weight, "fechar", null, Lang.T("Deixar mais memória livre"), Lang.T("Antes de jogar, feche o navegador e os programas que não vai usar."), Lang.T("Se as quedas vêm da memória cheia."), Lang.T("Abrir os programas de novo.")); break;
                case "video": add(weight, "texturas", w.Key, Lang.T("Baixar a qualidade das texturas"), Lang.T("Nas opções do jogo, desça as texturas um nível, até a memória da placa não encher."), Lang.T("Se as quedas vêm da memória da placa cheia."), Lang.T("Voltar as texturas ao nível de antes.")); break;
            }
        }

        /// The kind of fall being looked into and the next test, or null when there is nothing to test now. group comes back null when there is no rhythm to compare with.
        public static Idea Next(Ground g, Dictionary<string, List<Weighed>> weighed, List<Attempt> done, out string group)
        {
            group = null; if (done.Exists(delegate(Attempt a) { return a.Going; })) return null; List<KeyValuePair<string, int>> order = new List<KeyValuePair<string, int>>(); foreach (string x in Groups) { List<DateTime> l = g.Moments_(x); if (l.Count >= 2 && !Solved(g, done, x) && !done.Exists(delegate(Attempt a) { return a.Group == x && a.Result == "memoria"; }) /* there it is already known: it goes to repair */) order.Add(new KeyValuePair<string, int>(x, l.FindAll(delegate(DateTime t) { return t > g.Now.AddDays(-30); }).Count)); }
            order.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { int c = (a.Key == "disco" || a.Key == "jogo").CompareTo(b.Key == "disco" || b.Key == "jogo"); /* what takes the whole computer down comes first */ if (c == 0) c = b.Value.CompareTo(a.Value); return c != 0 ? c : Array.IndexOf(Groups, a.Key).CompareTo(Array.IndexOf(Groups, b.Key)); }); foreach (KeyValuePair<string, int> x in order)
            {
                string of = x.Key; if (group == null) group = of; List<Weighed> w; List<Idea> l = Ideas(g, of, weighed.TryGetValue(of, out w) ? w : new List<Weighed>()); Idea one = l.Find(delegate(Idea i) { return !done.Exists(delegate(Attempt a) { return a.Id == i.Id && a.Group == of; }); }) ?? l.Find(delegate(Idea i) { return !done.Exists(delegate(Attempt a) { return a.Id == i.Id && a.Group == of && a.Answered; }); }); if (one != null) { group = of; return one; }
            }
            return null;
        }
        /// The last test of this kind ended well, and nothing has fallen since.
        internal static bool Solved(Ground g, List<Attempt> done, string group) { return done.Exists(delegate(Attempt a) { return a.Group == group && a.Cured && !g.Moments_(group).Exists(delegate(DateTime t) { return t > Store.Time(a.Ended); }); }); }
        public static Attempt Begin(Idea i, string group, DateTime now) { return new Attempt { Id = i.Id, Group = group, Title = i.Title, Sign = i.Sign, Undo = i.Undo, Begun = Store.Stamp(now) }; }

        static Idea Again(Ground g, Attempt a, List<Weighed> w) { return Ideas(g, a.Group, w).Find(delegate(Idea i) { return i.Id == a.Id; }); }
        /// When the thing being taken away was there after all.
        static List<Slot> There(Ground g, string sign, List<Weighed> w)
        {
            if (string.IsNullOrEmpty(sign)) return new List<Slot>(); Weighed x = w.Find(delegate(Weighed y) { return y.Key == sign; }); if (x != null) return x.On; int i = sign.IndexOf('|'); string kind = i < 0 ? sign : sign.Substring(0, i), value = i < 0 ? "" : sign.Substring(i + 1); return kind == "aparelho" ? g.Of("usb:" + value, null) : kind == "programa" ? g.Of("janela", value) : kind == "qual" ? g.Of("jogo", value) : g.Of(kind, value);
        }
        /// What the days since the beginning of the test say. Hours with the thing still there do not count, and neither does a fall in them.
        public static Standing See(Attempt a, Ground g, List<Weighed> w)
        {
            Standing s = new Standing(); DateTime begun = Store.Time(a.Begun); s.From = begun; Idea idea = Again(g, a, w); string id = a.Id; bool driver = id.StartsWith("driver:"); string of = driver ? id.Substring(7) : null;
            if (id == "memoria") { Happening h = g.Facts.FindLast(delegate(Happening x) { return x.Kind == "memoria" && x.When >= begun; }); s.State = h == null ? "wait" : h.Value == "ok" ? "sound" : "faulty"; s.Text = h == null ? Lang.T("Ainda não vi o resultado do teste. Ele aparece sozinho aqui depois que o Windows reiniciar.") : h.Value == "ok" ? Lang.T("O Windows testou a memória e não achou erros. Isso não descarta tudo, mas tira ela da frente.") : Lang.T("O Windows achou erros na memória. Leve isto à assistência."); return s; }
            Predicate<Change> done = idea == null ? null : idea.Done; if (done != null || driver)
            {
                DateTime at = DateTime.MinValue; if (done != null) foreach (Change c in g.Changes) if (!c.First && done(c) && c.When >= begun.AddDays(-1) && c.When > at) at = c.When; if (driver) foreach (Happening h in g.Facts) if (h.Kind == "driver" && !h.First && Happenings.Group(h) == of && h.When >= begun.AddDays(-1) && h.When > at) at = h.When;
                if (at == DateTime.MinValue) { s.State = "wait"; s.Text = Lang.T("Ainda não vi essa mudança neste computador. A conta começa quando ela aparecer."); return s; } s.From = at > begun ? at : begun;
            }
            Rate r = Pace(g, a.Group, s.From, id == "leitura"); /* with Box Box closed nobody measures the play: Windows still says when it was on */ if (r == null || r.Falls < 2) { s.State = "wait"; s.Text = Lang.T("Não há quedas suficientes de antes para comparar."); return s; } s.Need = r.Need; List<Slot> there = There(g, a.Sign, w), on = Slots.Since(r.Loaded ? g.Loaded() : g.Awake.On, s.From, g.Now), good = Slots.Less(on, there); s.Hours = Slots.Hours(good); double lost = Slots.Hours(on) - s.Hours; s.Luck = Math.Pow(r.Hours / (r.Hours + s.Hours), r.Falls);
            List<DateTime> after = g.Moments_(a.Group).FindAll(delegate(DateTime t) { return t > s.From; }); foreach (Failure f in g.Falls) { if (Cross.Of(f) != a.Group) continue; DateTime t = g.Awake.Fell(f); if (t > s.From && !after.Contains(t)) after.Add(t); } /* a fall soon after the last one before the test still answers it */ after.Sort(); DateTime fell = after.Find(delegate(DateTime t) { return !Slots.Has(there, t, 90); });
            string kind = r.Loaded ? Lang.T(" de uso pesado") : Lang.T(" ligado"), before = Lang.T("Antes eram ") + r.Falls + Lang.T(" momentos de queda em ") + H(r.Hours) + kind + "."; if (fell != default(DateTime)) { s.State = "fell"; s.Fell = fell; s.Text = Lang.T("Caiu de novo em ") + On(fell) + Lang.T(", com o teste valendo. Isso não explica as quedas sozinho. ") + before; return s; }
            List<string> also = new List<string>(); foreach (Change c in g.Changes) if (!c.First && c.When > s.From.AddMinutes(5) && !c.Kind.StartsWith("versao:") && (done == null || !done(c)) && !also.Contains(c.Text)) also.Add(c.Text); foreach (Change c in g.Installed()) if (c.When > s.From.AddMinutes(5) && !(driver && c.Kind.StartsWith("inf:" + of + "|")) && !also.Contains(c.Text)) also.Add(c.Text);
            string mixed = (lost > .1 ? " " + H(lost) + Lang.T(" não entraram na conta, porque aquilo ainda estava presente.") : "") + (after.Count > 0 ? Lang.T(" Caiu com aquilo presente, e isso não conta contra o teste.") : "") + (also.Count > 0 ? Lang.T(" Durante o teste também mudou: ") + string.Join(", ", also.GetRange(0, Math.Min(4, also.Count)).ToArray()) + Lang.T(". Não dá para separar um do outro.") : "");
            if (s.Hours >= s.Need && s.Hours > 0) { s.State = "clean"; s.Text = Lang.T("Já dá para concluir: ") + H(s.Hours) + kind + Lang.T(" sem queda. ") + before + Lang.T(" A chance de ser só sorte é de menos de ") + Math.Max(1, Math.Ceiling(s.Luck * 100)).ToString("0") + "%." + mixed; return s; }
            s.State = "run"; s.Text = Lang.T("Sem queda até aqui: ") + H(s.Hours) + Lang.T(" de ") + H(s.Need) + kind + Lang.T(" que preciso para concluir. ") + before + (r.Longest > Diagnosis.Enough(r.Hours, r.Falls) ? Lang.T(" Já houve ") + H(r.Longest) + Lang.T(" seguidas sem cair antes do teste, então ele precisa passar disso.") : "") + mixed; return s;
        }
        /// Writes down what is already answered. True when something changed.
        public static bool Settle(List<Attempt> l, Ground g, Dictionary<string, List<Weighed>> weighed)
        {
            bool any = false; foreach (Attempt a in l)
            {
                List<Weighed> w; if (!weighed.TryGetValue(a.Group, out w)) w = new List<Weighed>(); if (a.Result == "limpa") { DateTime end = Store.Time(a.Ended); List<DateTime> after = g.Moments_(a.Group).FindAll(delegate(DateTime t) { return t > end; }); if (after.Count == 0) continue; a.Result = !string.IsNullOrEmpty(a.Sign) && Slots.Has(There(g, a.Sign, w), after[0], 90) ? "confirmada" : "voltou"; a.Fell = Store.Stamp(after[0]); any = true; continue; }
                if (!a.Going) continue; Standing s = See(a, g, w); string r = s.State == "fell" ? "caiu" : s.State == "clean" ? "limpa" : s.State == "faulty" ? "memoria" : s.State == "sound" ? "limpomemoria" : null; if (r == null) continue; a.Result = r; a.Hours = s.Hours; a.Need = s.Need; a.Ended = Store.Stamp(s.State == "fell" ? s.Fell : g.Now); if (s.State == "fell") a.Fell = a.Ended; any = true;
            }
            return any;
        }
        /// What is worth saying without being asked: only that a test has its answer.
        public static List<Nudge> Look(List<Attempt> l, Ground g, Dictionary<string, List<Weighed>> weighed)
        {
            List<Nudge> r = new List<Nudge>(); foreach (Attempt a in l) { if (!a.Going) continue; List<Weighed> w; if (!weighed.TryGetValue(a.Group, out w)) w = new List<Weighed>(); Standing s = See(a, g, w); if (s.State == "run" || s.State == "wait") continue; r.Add(new Nudge { Key = "prova " + a.Id + a.Begun + s.State, Rank = 2, Grave = true, Text = Lang.T("O teste “") + a.Title + Lang.T("” já tem resposta. ") + s.Text + Lang.T(" O próximo passo está em Diagnóstico.") }); } return r;
        }
        public static Dictionary<string, List<Weighed>> WeighAll(Ground g) { Dictionary<string, List<Weighed>> d = new Dictionary<string, List<Weighed>>(); foreach (string x in Groups) d[x] = Weigh.Of(g, x); return d; }
        /// Read from the folder, for the program near the clock. Nothing is done while no test is going on.
        public static List<Nudge> Look(string folder, DateTime now)
        {
            List<Attempt> l = Load(folder); if (!l.Exists(delegate(Attempt a) { return a.Going; })) return new List<Nudge>(); Ground g = Ground.Of(Happenings.Load(folder), BoxBox.Trail.Read(folder), BoxBox.Trail.Last(folder), Failures.Load(Path.Combine(folder, "falhas.json")), Changes.Load(Path.Combine(folder, "mudancas.json")), Session.Load(Path.Combine(folder, "partidas.json")), null, Shelf.Read(Path.Combine(folder, "jogos.json")), now); g.Laptop = WindowsPower.Portable; g.Nvidia = DriverProfile.Present; return Look(l, g, WeighAll(g));
        }
    }
}
