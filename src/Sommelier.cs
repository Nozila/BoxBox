using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The parts of this computer, asked to Windows.
    public sealed class Rig
    {
        public string Maker = "", Model = "", Cpu = "", Gpu = "", Card = ""; public double Video = -1, Ram = -1; public bool Laptop = true, Known, Mixed; public int Threads; // Card: nvidia, amd, intel or ""
        public static Rig Here()
        {
            Rig r = new Rig(); r.Maker = Machine.Maker; r.Model = Machine.Model; r.Known = Machine.Known; r.Laptop = WindowsPower.Portable; r.Mixed = Chip.Mixed; r.Threads = Environment.ProcessorCount; using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) if (k != null) r.Cpu = (k.GetValue("ProcessorNameString") as string ?? "").Trim();
            r.Gpu = DriverProfile.Present ? DriverNews.Chip() ?? "" : ""; using (Adapter a = new Adapter()) { a.Read(new Stats()); r.Video = a.Memory; if (r.Gpu == "") r.Gpu = a.Name; } r.Card = Cards.Maker(r.Gpu); return r;
        }
        public bool Intel { get { return Cpu.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0; } } public bool Amd { get { return Cpu.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0; } }
        /// A chip with memory of its own; the one inside the processor has almost none.
        public bool Real { get { return Card == "nvidia" || Video >= 2; } }
        public string Computer { get { string s = (Maker + " " + Model).Trim(); return Laptop || !Regex.IsMatch(s, @"^(?:$|.*(?:To be filled|System Product Name|Default string))", RegexOptions.IgnoreCase) ? s == "" ? "Este computador" : s : "Computador de mesa"; } }
        /// Who else can move what this program does not, by the maker of the machine.
        public string Program
        {
            get
            {
                string m = Maker.ToUpperInvariant(); foreach (string[] x in new string[][] { new string[] { "ASUS", "Armoury Crate ou G-Helper" }, new string[] { "LENOVO", "Lenovo Vantage ou Legion Toolkit" }, new string[] { "HP", "OMEN Gaming Hub" }, new string[] { "HEWLETT", "OMEN Gaming Hub" }, new string[] { "ALIENWARE", "Alienware Command Center" }, new string[] { "DELL", "Alienware Command Center" }, new string[] { "MICRO-STAR", "MSI Center" }, new string[] { "MSI", "MSI Center" }, new string[] { "ACER", "PredatorSense ou NitroSense" }, new string[] { "GIGABYTE", "Gigabyte Control Center" }, new string[] { "RAZER", "Razer Synapse" } }) if (m.StartsWith(x[0]) || m.Contains(" " + x[0])) return Laptop || x[0] == "ALIENWARE" ? x[1] : "BIOS ou Fan Control"; return Laptop ? "programa do fabricante" : "BIOS ou Fan Control";
            }
        }
    }

    /// One thing this computer allows, and who does it. State: ready (here), other (another program) or no.
    public sealed class Reachable { public string Name, State, Text; }

    /// One recommendation. It is never carried out from here: Page only opens the place where the person decides.
    public sealed class Tip
    {
        public string Id, Kind, Title, What, Proof, Gain, Risk, Undo, Label, Page; public double Weight; // Kind: try, wait, good
        public string Say() { StringBuilder b = new StringBuilder(Title).Append(". ").Append(What); foreach (string[] x in new string[][] { new string[] { "Medido aqui", Proof }, new string[] { "Ganho", Gain }, new string[] { "Risco", Risk }, new string[] { "Para desfazer", Undo } }) if (x[1] != null) b.Append(" ").Append(x[0]).Append(": ").Append(x[1]); return b.ToString(); }
    }

    /// Reads what was recorded on this computer and says what is worth changing in it, what to leave alone and why. It has no way of
    /// changing anything: undervolt and overclock always end in the hands of the person.
    public sealed class Sommelier
    {
        static readonly CultureInfo Br = new CultureInfo("pt-BR"); static string N(double v, string f) { return v.ToString(f, Br); } static string P(double v) { return (v * 100).ToString("0", Br) + "%"; }
        public Rig Rig; public List<Tip> Tips = new List<Tip>(); public List<Reachable> All = new List<Reachable>(); public double Hours, Gpu, Cpu, Lock, Short, CpuTemp = -1, GpuTemp = -1, GpuWatts = -1; public int Matches;
        public const double Enough = 1; /* hours of play before anything is recommended from the matches */
        void Add(double weight, string id, string kind, string title, string what, string proof, string gain, string risk, string undo, string label, string page) { Tip t = new Tip(); t.Weight = weight; t.Id = id; t.Kind = kind; t.Title = title; t.What = what; t.Proof = proof; t.Gain = gain; t.Risk = risk; t.Undo = undo; t.Label = label; t.Page = page; Tips.Add(t); }
        static string Times(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        internal static Sommelier Make(Rig rig, Book b, Config c, List<Check> checks, bool ready, DateTime now)
        {
            Sommelier r = new Sommelier(); r.Rig = rig; List<Session> l = b.Sessions.FindAll(delegate(Session s) { DateTime t = Store.Time(s.When); return s.Seconds >= 300 && t > now.AddDays(-45) && t <= now.AddDays(1); }); double all = 0, ct = 0, ctw = 0, gt = 0, gtw = 0, gw = 0, gww = 0;
            foreach (Session s in l) { double w = s.Seconds; all += w; r.Gpu += w * s.GpuLimit; r.Cpu += w * s.CpuLimit; r.Lock += w * s.Lock; r.Short += w * s.LowMemory; if (s.CpuTemp > 0) { ct += w * s.CpuTemp; ctw += w; } if (s.GpuTemp > 0) { gt += w * s.GpuTemp; gtw += w; } if (s.GpuWatts > 0) { gw += w * s.GpuWatts; gww += w; } }
            r.Hours = all / 3600; r.Matches = l.Count; if (all > 0) { r.Gpu /= all; r.Cpu /= all; r.Lock /= all; r.Short /= all; } if (ctw > 0) r.CpuTemp = ct / ctw; if (gtw > 0) r.GpuTemp = gt / gtw; if (gww > 0) r.GpuWatts = gw / gww; r.Reach(c, ready); r.Pour(b, c, checks, now, l); r.Tips.Sort(delegate(Tip x, Tip y) { return y.Weight.CompareTo(x.Weight); }); return r;
        }

        void Pour(Book b, Config c, List<Check> checks, DateTime now, List<Session> l)
        {
            string seen = N(Hours, Hours < 10 ? "0.#" : "0") + " h em " + Times(Matches, "partida", "partidas"); List<Failure> falls = b.Failures.FindAll(delegate(Failure f) { return (f.Graphics || f.Kind == "blue" || f.Kind == "hardware") && f.When <= now && f.When >= now.AddDays(-30); }); int bare = falls.FindAll(delegate(Failure f) { return f.Offset == 0; }).Count; bool unsteady = falls.Count > 0, enough = Hours >= Enough;
            // One rule above all the others: with the computer falling at its original settings, moving a voltage or a clock would only hide the reason.
            if (unsteady) Add(96, "steady", "wait", "Undervolt e overclock: ainda não", "Com quedas sem explicação, mexer em voltagem ou clock confunde a causa. Resolva isso antes, um passo de cada vez.", Times(falls.Count, "queda grave", "quedas graves") + " nos últimos 30 dias" + (bare == falls.Count ? ", " + (bare == 1 ? "com" : "todas com") + " a placa no original." : ", " + bare + " com a placa no original."), "Nenhum por enquanto." + (b.Diagnosis.Need > 0 ? " Volto a sugerir depois de " + N(b.Diagnosis.Need, "0") + " h de jogo sem queda." : " Volto a sugerir com 30 dias sem queda."), null, null, "Ver as quedas", "memory");
            else if (enough && Rig.Real) Card_(c, seen);
            if (enough) Processor(b, c, seen, unsteady, l);
            Clue dirt = b.Diagnosis.Clues.Find(delegate(Clue x) { return x.Text.Contains("E ela não está trabalhando mais"); }); if (dirt != null) Add(84, "clean", "try", "Limpar as saídas de ar e ver a pasta térmica", "A placa esquenta mais fazendo menos, e isso aponta para o resfriamento. Comece por ar comprimido nas saídas, com o computador desligado. A troca da pasta é o passo seguinte, de preferência numa assistência.", Regex.Replace(dirt.Text, " Pode ser o jogo.*$", ""), "A temperatura e o clock voltarem ao que já foram neste computador.", Rig.Laptop ? "Abrir o notebook pode afetar a garantia." : "Baixo, com o computador fora da tomada.", null, "Ver o diagnóstico", "memory");
            Check ram = checks == null ? null : checks.Find(delegate(Check x) { return x.Id == "ram" && x.Kind == "warn"; }); if (ram != null) { bool one = ram.Value.Contains("um pente"); Add(Cpu >= .3 ? 78 : 50, "ram", "try", one ? "Um segundo pente de memória" : "Ligar o perfil da memória na BIOS", ram.Text, ram.Value + (enough ? ". O processador segurou os jogos em " + P(Cpu) + " do tempo." : "."), enough && Cpu < .15 ? "Pequeno aqui: quem segura os seus jogos não é o processador." : "Aparece quando o processador é o limite. Grave um benchmark antes e outro depois.", one ? "Compre o mesmo tipo e a mesma velocidade, e confira se há encaixe livre." : "Se o computador não ligar com o perfil, a BIOS volta sozinha ou pelo reset dela.", one ? "Tirar o pente." : "Voltar o perfil para Auto na BIOS.", null, null); }
            else if (enough && Short >= .15) Add(66, "more", "try", "Mais memória RAM, ou menos programas abertos", "Feche navegador e lançadores antes de jogar. Se continuar curto, mais memória resolve.", "Sobrou menos de 1,5 GB em " + P(Short) + " do tempo, em " + seen + ".", "Menos engasgos nos trechos em que ela acaba. A média de FPS quase não muda.", "Só o custo da peça.", null, "Ver o que ocupa", "memory");
            Session held = l.Find(delegate(Session s) { return s.Lock >= .4 && s.LockedAt > 0 && b.Facts.Hz >= s.LockedAt * 1.15 && s.GpuLimit < .3; }); if (held != null) Add(74, "hz", "try", held.Title() + " está preso em " + held.LockedAt + " FPS", "Solte o limite nas opções de vídeo do jogo: taxa de atualização, V-Sync ou limite de FPS.", "Ficou em " + held.LockedAt + " FPS em " + P(held.Lock) + " da última partida assim, numa tela de " + b.Facts.Hz + " Hz.", "Até " + b.Facts.Hz + " FPS, se o processador e a placa derem conta. Isso só aparece soltando.", "Mais calor e mais barulho.", "Voltar a opção no jogo.", "Abrir a biblioteca", "games");
            Check bar = checks == null ? null : checks.Find(delegate(Check x) { return x.Id == "bar" && x.Value == "Desligado"; }); if (bar != null && enough && Gpu >= .4) Add(40, "bar", "try", "Ligar o Resizable BAR na BIOS", "Deixa o processador enxergar a memória de vídeo inteira. Nem toda BIOS tem a opção.", "Desligado agora, e a placa é o limite em " + P(Gpu) + " do tempo.", "Muda por jogo, e em alguns piora. Meça antes e depois.", "Mexer na BIOS. Anote o que estava antes.", "Desligar a mesma opção.", null, null);
        }

        /// The graphics chip, only when nothing is falling.
        void Card_(Config c, string seen)
        {
            string load = "A placa segurou o jogo em " + P(Gpu) + " do tempo" + (GpuTemp > 0 ? ", com média de " + N(GpuTemp, "0") + " °C" : "") + (GpuWatts > 0 ? " e " + N(GpuWatts, "0") + " W" : "") + ", em " + seen + ".";
            if (Rig.Card == "nvidia" && c.GpuTune && c.GpuOffset > 0) Add(30, "uv-on", "good", "Undervolt de +" + c.GpuOffset + " MHz em uso", "Deixe como está. O teste já parou antes do ponto em que esta placa erra.", c.GpuBefore > 0 && c.GpuAfter > 0 ? "A 1800 MHz ela foi de " + N(c.GpuBefore, "0") + " para " + N(c.GpuAfter, "0") + " W." : N(c.GpuClean / 3600.0, "0.#") + " h de jogo sem falha com ele.", null, null, "Desligar a chave volta ao original na hora.", "Ver o ajuste", "machine");
            else if (Gpu >= .3 || GpuTemp >= 78)
            {
                string gain = "O mesmo clock com menos watts, ou mais clock com os mesmos. Quanto, só medindo: cada placa é diferente. No FPS, aparece nos " + P(Gpu) + " do tempo em que ela é o limite.", risk = "Se passar do ponto, o jogo fecha ou a tela pisca. Voltagem menor não desgasta a peça.";
                if (Rig.Card == "nvidia") Add(Gpu >= .5 ? 82 : 60, "uv", "try", "Undervolt da placa de vídeo", "Em Desempenho, Encontrar o ponto ideal sobe a curva aos poucos, para no primeiro erro e recua com folga. Feche o jogo antes.", load, gain, risk, "Desligar a chave volta ao original na hora. Reiniciar também.", "Abrir Desempenho", "machine");
                else if (Rig.Card == "amd") Add(Gpu >= .5 ? 82 : 60, "uv", "try", "Undervolt da placa de vídeo", "No AMD Software, em Desempenho, Ajuste, Personalizado: baixe a voltagem máxima de 25 em 25 mV e jogue uma hora a cada passo. No primeiro erro, volte dois passos.", load, gain, risk, "Restaurar o padrão no próprio AMD Software.", null, null);
                else if (Rig.Card == "intel") Add(Gpu >= .5 ? 70 : 50, "uv", "try", "Limite de potência da placa Intel", "No programa de gráficos da Intel, em Desempenho, suba o limite de potência aos poucos e grave um benchmark a cada passo.", load, "Só aparece se ela estiver batendo no limite de potência. O benchmark responde.", "Mais calor.", "Restaurar o padrão no mesmo programa.", null, null);
            }
            if (Gpu >= .5 && GpuTemp > 0 && GpuTemp < 80 && Rig.Card != "intel") Add(46, "oc", "try", "Overclock da memória de vídeo", (Rig.Card == "nvidia" ? "No MSI Afterburner, suba" : "No AMD Software, em Ajuste, suba") + " a memória de 100 em 100 MHz e grave um benchmark a cada passo. Pare quando o FPS deixar de subir.", load + " Há folga de temperatura.", "Muda muito de placa para placa. Se o benchmark disser que a diferença é acaso, não vale o risco.", "Memória no limite não trava: ela corrige erros em silêncio e o FPS cai. Por isso se mede.", "Voltar o valor para zero.", "Abrir o Benchmark", "bench");
        }

        /// The processor. Nothing here takes watts or clock away from it: only better cooling, or the same clock with less voltage.
        void Processor(Book b, Config c, string seen, bool unsteady, List<Session> l)
        {
            bool hot = CpuTemp > 0 && CpuTemp >= (Rig.Known ? c.Ceiling : 90) - 6; if (Cpu < .2 || !hot) return; string proof = "O processador segurou o jogo em " + P(Cpu) + " do tempo, com média de " + N(CpuTemp, "0") + " °C, em " + seen + ".", worth = "Grave um benchmark antes e outro depois."; double best = 0;
            foreach (Session s in l) { Report r; if (s.Id == null || !b.Reports.TryGetValue(s.Id, out r) || r.Minutes <= best) continue; Finding f = r.Findings.Find(delegate(Finding x) { return x.Id == "clock"; }); if (f != null) { best = r.Minutes; worth = "Em " + s.Title() + ": " + f.Title.Substring(0, 1).ToLowerInvariant() + f.Title.Substring(1) + "."; } }
            if (Rig.Known && c.FanMode == 0) Add(80, "fans", "try", "Ventoinhas no máximo durante o jogo", "Tira mais calor do processador sem mexer no clock nem nos watts dele.", proof, worth, "Só o barulho.", "Voltar para Automático.", "Abrir Desempenho", "machine"); else if (!Rig.Known) Add(70, "fans", "try", "Ventoinhas mais fortes durante o jogo", "Aqui eu não controlo as ventoinhas. O caminho é " + (Rig.Laptop ? "o " : "a ") + Rig.Program + ".", proof, worth, "Só o barulho.", "Voltar para o automático.", null, null);
            if (unsteady) return; string gain = "Mais clock no mesmo calor. " + worth, risk = "Passando do ponto vem tela azul ou travamento. Salve tudo antes e teste por algumas horas.";
            if (Rig.Intel) Add(68, "cpu-uv", "try", "Ver se dá para baixar a voltagem do processador", "No ThrottleStop, em FIVR, olhe se aparece Locked. Em muitos notebooks a BIOS bloqueia, e aí não há caminho por programa. Se estiver livre, comece em −30 mV e desça de 10 em 10.", proof, gain, risk, "Tirar o valor e reiniciar.", null, null); else if (Rig.Amd) Add(68, "cpu-uv", "try", "Curve Optimizer do processador", (Rig.Laptop ? "Se a BIOS tiver a opção" : "Na BIOS, em Precision Boost Overdrive") + ", use um valor negativo para todos os núcleos, de 5 em 5.", proof, gain, risk, "Voltar para zero na BIOS.", null, null);
        }

        /// What can be changed on this very computer, from what it is.
        void Reach(Config c, bool ready)
        {
            Action<string, string, string> put = delegate(string name, string state, string text) { Reachable x = new Reachable(); x.Name = name; x.State = state; x.Text = text; All.Add(x); }; string by = Rig.Program, other = "Pel" + (by.StartsWith("BIOS") ? "a " : "o ") + by + ". Neste modelo eu ainda não testei os comandos.", unlock = ready ? "" : " Falta liberar a parte com permissão, em Início.";
            put("Modo de energia", "ready", Rig.Known ? "O do próprio notebook, e muda sozinho com o jogo." : "O do Windows."); put("Ventoinhas", Rig.Known ? "ready" : "other", Rig.Known ? "Automático ou no máximo." : other); if (Rig.Laptop) { put("Luz do teclado", Rig.Known ? "ready" : "other", Rig.Known ? "Três zonas, cores e efeitos." : other); put("Limite de carga da bateria", Rig.Known ? "ready" : "other", Rig.Known ? "Se a biblioteca nova do fabricante estiver instalada." : other); }
            put("Teto de temperatura do processador", Rig.Known ? "ready" : "no", Rig.Known ? "Hoje em " + c.Ceiling + " °C" + (c.Thermostat ? "." : ", desligado.") : "Depende de uma temperatura confiável, e aqui o Windows não garante uma.");
            put("Voltagem do processador", "other", Rig.Intel ? "ThrottleStop, se a BIOS não bloquear." : Rig.Amd ? "Curve Optimizer, na BIOS." : "Só o que a BIOS oferecer.");
            if (Rig.Card == "nvidia") { put("Undervolt da placa", "ready", "Com teste próprio, que para no primeiro erro." + unlock); put("Limite de clock da placa", "ready", "Por jogo ou no modo estabilidade." + unlock); put("Memória da placa", "other", "Overclock pelo MSI Afterburner."); put("Ajustes do driver por jogo", "ready", "Os mesmos do aplicativo da NVIDIA."); } else if (Rig.Card == "amd" || Rig.Card == "intel") put("Clock, voltagem e memória da placa", "other", (Rig.Card == "amd" ? "AMD Software, em Desempenho, Ajuste." : "Programa de gráficos da Intel, em Desempenho.") + " Aqui eu só leio."); put("Gráficos dentro dos jogos", "ready", "Nos jogos em que reconheço o arquivo de ajustes."); put("Peças que dá para trocar", "other", Rig.Laptop ? "Memória RAM e SSD, na maioria dos notebooks. Placa e processador costumam ser soldados." : "Todas. A que mais segura os seus jogos aparece nos conselhos, quando houver partidas medidas.");
        }

        /// The one sentence above everything.
        public string Headline() { return Hours < Enough ? "Preciso de pelo menos 1 hora de jogo medida para recomendar algo com base no seu uso." : "Com base em " + N(Hours, Hours < 10 ? "0.#" : "0") + " h de jogo dos últimos 45 dias. " + (Lock >= .4 && Lock >= Gpu && Lock >= Cpu ? "Um limite de FPS segurou os jogos em " + P(Lock) + " do tempo." : Gpu >= Cpu ? "A placa segurou em " + P(Gpu) + " do tempo e o processador em " + P(Cpu) + "." : "O processador segurou em " + P(Cpu) + " do tempo e a placa em " + P(Gpu) + "."); }
        /// Everything in words, for the conversation. about: "", "gpu" or "cpu".
        public string Tell(bool brief)
        {
            StringBuilder b = new StringBuilder(brief ? "" : Rig.Computer + ". Processador: " + Rig.Cpu + ". Placa: " + Rig.Gpu + ".\n"); b.Append(Headline()).Append("\n"); int n = 0; foreach (Tip t in Tips) { if (brief && n == 3) break; n++; b.Append("\n").Append(brief ? t.Title + ". " + (t.Proof ?? t.What) : "- [" + (t.Kind == "wait" ? "esperar" : t.Kind == "good" ? "já feito" : "vale testar") + "] " + t.Say()); } if (n == 0 && Hours >= Enough) b.Append("\nNada para mudar agora: nenhuma medida pede ajuste.");
            if (brief) return b.Append("\n\nO passo a passo, o risco e como desfazer estão em Computador, Conselhos. Eu não aplico nada disso sozinho.").ToString(); b.Append("\n\nO que dá para mudar neste computador:"); foreach (Reachable x in All) b.Append("\n- ").Append(x.Name).Append(" (").Append(x.State == "ready" ? "no Box Box" : x.State == "other" ? "fora do Box Box" : "não dá").Append("): ").Append(x.Text); return b.ToString();
        }

        /// The whole reading, from the files of the program. It takes a second or two, so never on the thread of a window.
        internal static Sommelier Read(string folder) { Config c = Config.Load(Path.Combine(folder, "boxbox.json")); Book b = Book.Open(folder); List<string> games = new List<string>(); foreach (GameInfo g in b.Games.Values) if (g != null && g.Path != null) games.Add(g.Path); return Make(Rig.Here(), b, c, Checkup.Run(games), Setup.Current, DateTime.Now); }
        /// "vale a pena fazer undervolt?", "o que dá para melhorar no meu notebook?". The answer comes from the measurements, with or without an AI.
        internal static bool Asked(string text)
        {
            string s = Talk.Plain(text); if (Regex.IsMatch(s, @"\b(?:o que e|oq e|como funciona|significa)\b")) return false; return Regex.IsMatch(s, @"\b(?:undervolt|undervolting|overclock|overclocking|curve optimizer|pasta termica)\b") && !Regex.IsMatch(s, @"\b(?:desliga|desligar|liga|ligar|tira|tirar)\b") || Regex.IsMatch(s, @"\b(?:conselho|conselhos|sommelier|dica|dicas)\b.*\b(?:hardware|pc|notebook|computador|placa|processador)\b") || Regex.IsMatch(s, @"\b(?:o que|oq|que)\b.*\b(?:da para|da pra|posso|consigo|vale)\b.*\b(?:melhorar|customizar|personalizar|ajustar|otimizar|trocar)\b.*\b(?:hardware|pc|notebook|computador|placa|processador)\b");
        }
        internal static Reply Answer(string text) { if (!Asked(text) || Past.Folder == null) return null; Reply r = new Reply("Vou olhar as suas partidas e as peças."); r.Mood = Mood.Thinking; string at = Past.Folder; r.Later = delegate { try { return Read(at).Tell(true); } catch (Exception) { return "Não consegui ler os registros agora. Tente de novo em instantes."; } }; return r; }
    }
}
