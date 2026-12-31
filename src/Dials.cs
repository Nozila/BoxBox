using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace BoxBox
{
    /// One setting of NVIDIA's driver. Ids and values go together when one choice needs more than one setting.
    sealed class Dial
    {
        public string Name, About; public bool Free, General, Fifty, Laptop; public uint[] Ids; public List<string> Names = new List<string>(); public List<uint?[]> Values = new List<uint?[]>(); // null = the way NVIDIA ships it
        Dial(string name, string about, params uint[] ids) { Name = name; About = about; Ids = ids; Add(Lang.T("Padrão"), new uint?[ids.Length]); }
        Dial Add(string name, params uint?[] v) { Names.Add(name); Values.Add(v); return this; }
        const uint Tear = 0x005A375C, TearOff = 0x96861077, TearOn = 0x99941284; internal const uint Boost = 0x10115C8C, Upscale = 0x10444444, Made = 0x104D6667;
        /// Marks where a choice makes sense. Free: any number inside a range, so the driver has no list to check it with. General: one for the whole computer. Fifty and Laptop: only cards that have the function.
        Dial Only(bool free, bool general, bool fifty, bool laptop) { Free = free; General = general; Fifty = fifty; Laptop = laptop; return this; }
        internal const uint GSync = 0x10A879CF, GSyncAsk = 0x10A879AC, Smooth = 0xB0D384C0, Aniso = 0x101E61A9, SyncOff = 0x08416747, SyncOn = 0x47814940; const uint Dlss = 0x10E41E01, DlssModel = 0x10E41DF3, Rays = 0x10E41E02, RaysModel = 0x10E41DF7, Frames = 0x10E41E03, AnisoMode = 0x10D2BB16;
        /// The names of the levels are ours; the numbers are the ones the driver itself lists, and a number it does not list is not offered.
        public static List<Dial> All(int hz)
        {
            List<Dial> l = new List<Dial>(); Dial d = new Dial(Lang.T("Limite de FPS"), Lang.T("Segura o jogo mesmo quando ele não tem essa opção."), DriverProfile.Limit); List<uint> caps = new List<uint> { 30, 40, 45, 60, 72, 75, 90, 100, 120, 141, 144, 165, 180, 237, 240, 360 }; caps.RemoveAll(delegate(uint c) { return c > Math.Max(60, hz); }); if (hz > 63 && !caps.Contains((uint)hz - 3)) caps.Add((uint)hz - 3); caps.Sort(); foreach (uint c in caps) d.Add(c + "", c); l.Add(d);
            l.Add(new Dial("V-Sync", Lang.T("Evita imagem cortada, mas soma atraso."), DriverProfile.Sync, Tear).Add(Lang.T("Desligado"), SyncOff, null).Add(Lang.T("Ligado"), SyncOn, null).Add(Lang.T("Adaptável"), SyncOn, TearOn).Add(Lang.T("Rápido"), 0x18888888, null).Add(Lang.T("Metade da tela"), 0x32610244, null).Add(Lang.T("Um terço da tela"), 0x71271021, null).Add(Lang.T("Um quarto da tela"), 0x13245256, null)); // adaptive lets go of the screen when the FPS falls below it
            l.Add(new Dial("G-SYNC", Lang.T("Deixa a tela acompanhar o jogo, quando ela tem G-SYNC. Taxa fixa desliga isso."), GSync, GSyncAsk).Add(Lang.T("Taxa fixa"), 4, 4)); // the names and numbers of NvApiDriverSettings.h, public
            l.Add(new Dial(Lang.T("Baixa latência"), Lang.T("Diminui a fila de quadros. Com Reflex no jogo, não precisa."), DriverProfile.Queue).Add(Lang.T("Ligado"), 1));
            l.Add(new Dial(Lang.T("Energia da placa"), Lang.T("Máximo evita quedas de clock e gasta mais."), DriverProfile.Power).Add(Lang.T("Adaptável"), 0).Add(Lang.T("Máximo"), 1).Add(Lang.T("Constante"), 3).Add("Normal", 5));
            d = new Dial(Lang.T("Modelo do DLSS"), Lang.T("Troca a versão que veio no jogo pela do driver."), Dlss, DlssModel).Add(Lang.T("Mais recente"), 1, 0xFFFFFF); foreach (uint m in new uint[] { 5, 10, 11, 12, 13 }) d.Add(Lang.T("Modelo ") + (char)('A' + m - 1), 1, m); l.Add(d);
            l.Add(new Dial(Lang.T("Reconstrução de raios"), Lang.T("Só muda jogos com ray tracing e esse recurso."), Rays, RaysModel).Add(Lang.T("Mais recente"), 1, 0xFFFFFF)); l.Add(new Dial(Lang.T("Geração de quadros"), Lang.T("Usa a versão do driver no lugar da do jogo."), Frames).Add(Lang.T("Ligado"), 1));
            l.Add(new Dial(Lang.T("Filtro anisotrópico"), Lang.T("Deixa o chão nítido ao longe. Custa pouco."), AnisoMode, Aniso).Add("2x", 1, 2).Add("4x", 1, 4).Add("8x", 1, 8).Add("16x", 1, 16)); l.Add(new Dial(Lang.T("Qualidade das texturas"), Lang.T("Quanto o driver simplifica o filtro."), 0x00CE2691).Add(Lang.T("Alta qualidade"), 0xFFFFFFF6).Add(Lang.T("Qualidade"), 0).Add(Lang.T("Desempenho"), 0xA).Add(Lang.T("Alto desempenho"), 0x14));
            l.Add(new Dial(Lang.T("Suavização FXAA"), Lang.T("Alisa as bordas da imagem inteira."), 0x1074C972).Add(Lang.T("Ligado"), 1)); l.Add(new Dial(Lang.T("Driver em vários núcleos"), Lang.T("O driver divide o próprio trabalho."), 0x20C1221E).Add(Lang.T("Ligado"), 1).Add(Lang.T("Desligado"), 2)); l.Add(new Dial(Lang.T("Taxa da tela"), Lang.T("O que vale quando o jogo pede uma taxa menor."), 0x0064B541).Add(Lang.T("A mais alta"), 1)); l.Add(new Dial(Lang.T("Buffer triplo"), Lang.T("Só tem efeito em jogos OpenGL com V-Sync."), 0x20FDD1F9).Add(Lang.T("Ligado"), 1)); l.Add(new Dial("Smooth Motion", Lang.T("O driver cria quadros no meio, em jogos sem geração própria."), Smooth).Add(Lang.T("Ligado"), 1)); l.Add(new Dial(Lang.T("Resizable BAR"), Lang.T("O processador alcança toda a memória da placa. Ajuda em alguns jogos e atrapalha em outros."), 0x000F00BA).Add(Lang.T("Ligado"), 1).Add(Lang.T("Desligado"), 0));
            l.Add(new Dial(Lang.T("Escala com nitidez"), Lang.T("Escolha no jogo uma resolução menor: o driver aumenta a imagem até a da tela."), Upscale).Add(Lang.T("Ligado"), 1).Add(Lang.T("Desligado"), 0)); l.Add(new Dial(Lang.T("Qualidade do DLSS"), Lang.T("Vale no lugar da opção do jogo, e com raios também."), 0x10AFB768, 0x10BD9423).Add("DLAA", 4, 4).Add(Lang.T("Qualidade"), 2, 2).Add(Lang.T("Equilibrado"), 1, 1).Add(Lang.T("Desempenho"), 0, 0).Add(Lang.T("Ultra desempenho"), 5, 5));
            l.Add(new Dial(Lang.T("Quadros criados"), Lang.T("Quantos a placa cria em cada jogo com geração de quadros. A resposta não melhora."), Made).Add("2x", 1).Add("3x", 2).Add("4x", 3).Only(true, false, true, false)); d = new Dial(Lang.T("Limite sem você mexer"), Lang.T("Baixa o FPS quando você para de jogar por um tempo."), 0x10835016).Only(true, false, false, false); foreach (uint c in new uint[] { 20, 30, 60 }) d.Add(c + "", c); l.Add(d); d = new Dial(Lang.T("Limite na bateria"), Lang.T("Vale fora da tomada, com o Battery Boost do driver."), Boost).Only(true, false, false, true); foreach (uint c in new uint[] { 30, 40, 45, 60 }) d.Add(c + "", c); l.Add(d);
            l.Add(new Dial(Lang.T("Sombra de contato"), Lang.T("Só em jogos antigos que a NVIDIA preparou. Pesa bastante."), 0x00667329, 0x00664339).Add(Lang.T("Baixa"), 1, 1).Add(Lang.T("Média"), 2, 1).Add(Lang.T("Alta"), 3, 1)); l.Add(new Dial("MFAA", Lang.T("Bordas lisas pela metade do custo, só com MSAA ligado no jogo."), 0x0098C1AC).Add(Lang.T("Ligado"), 1)); l.Add(new Dial(Lang.T("Textura sem cintilar"), Lang.T("Impede o jogo de forçar textura mais afiada do que deve."), 0x0019BB68).Add(Lang.T("Ligado"), 1));
            d = new Dial(Lang.T("Espaço dos shaders"), Lang.T("Quanto do disco o driver usa para não montar tudo de novo."), 0x00AC8497).Only(true, true, false, false); foreach (uint gb in new uint[] { 5, 10, 50, 100 }) d.Add(gb + " GB", gb * 1024); d.Add(Lang.T("Sem limite"), 0xFFFFFFFF); l.Add(d); return l;
        }
        static uint[] ids; public static uint[] Everything { get { if (ids == null) { List<uint> l = new List<uint>(); foreach (Dial d in All(360)) l.AddRange(d.Ids); ids = l.ToArray(); } return ids; } }
        /// Which choice is in force; -1 when the driver holds something else.
        public int At(Dictionary<uint, uint> now) { for (int i = 0; i < Values.Count; i++) { bool same = true; for (int k = 0; k < Ids.Length; k++) { uint v; bool has = now.TryGetValue(Ids[k], out v); uint? w = Values[i][k]; if (w == null ? has && !(Ids[k] == Tear && v == TearOff) : !has || v != w.Value) same = false; } if (same) return i; } return -1; }
        public static bool Limit(uint v) { return v >= 20 && v <= 1000; }
        public bool Fits(string chip) { return (!Fifty || chip.Contains("RTX 50")) && (!Laptop || chip.Contains("Laptop")); }
        /// Drops what this driver does not know.
        public static List<Dial> Known(int hz) { List<Dial> l = All(hz); string chip = DriverNews.Chip() ?? ""; l.RemoveAll(delegate(Dial d) { return !d.Fits(chip); }); foreach (Dial d in l) for (int k = 0; k < d.Ids.Length; k++) { HashSet<uint> ok = DriverProfile.Allowed(d.Ids[k]); if (ok == null) { d.Values.Clear(); break; } if (d.Free || d.Ids[k] == DriverProfile.Limit || d.Ids[k] == DriverProfile.Queue || d.Ids[k] == Aniso) continue; for (int i = d.Values.Count - 1; i > 0; i--) if (d.Values[i][k] != null && !ok.Contains(d.Values[i][k].Value)) { d.Values.RemoveAt(i); d.Names.RemoveAt(i); } } l.RemoveAll(delegate(Dial d) { return d.Values.Count < 2; }); return l; }
    }

    /// The window, fourth part: the settings of the game and of the driver.
    sealed partial class Ui
    {
        /// Name on the left, choice on the right, and under the name what is recommended or what it does.
        FrameworkElement Row(string name, string sub, bool strong, IList<string> names, int at, string shown, bool open, Action<int> pick)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 7, 24, 7); g.ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinition right = new ColumnDefinition(); right.Width = new GridLength(names != null && names.Count > 1 ? Broad_(at < 0 ? new List<string>(names) { shown ?? Lang.T("Outro") } : names, 172, 250) : 172); g.ColumnDefinitions.Add(right);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(0, 0, 14, 0); TextBlock n = new TextBlock(); n.Text = name; n.FontWeight = FontWeights.SemiBold; n.TextWrapping = TextWrapping.Wrap; s.Children.Add(n); if (sub != null) { TextBlock t = Small(sub); if (strong) { t.SetResourceReference(TextBlock.ForegroundProperty, "Accent"); } s.Children.Add(t); } g.Children.Add(s);
            if (names != null && names.Count > 1) { ComboBox c = new ComboBox(); int off = at < 0 ? 1 : 0; if (off == 1) c.Items.Add(shown ?? Lang.T("Outro")); foreach (string x in names) c.Items.Add(x); c.SelectedIndex = at + off; c.IsEnabled = open; c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, name); c.SelectionChanged += delegate { int i = c.SelectedIndex - off; if (!loading && i >= 0 && i != at) pick(i); }; Grid.SetColumn(c, 1); g.Children.Add(c); }
            else { TextBlock v = new TextBlock(); v.Text = shown; v.TextTrimming = TextTrimming.CharacterEllipsis; v.VerticalAlignment = VerticalAlignment.Center; v.Margin = new Thickness(13, 0, 0, 0); Grid.SetColumn(v, 1); g.Children.Add(v); } return g;
        }
        /// How high a level is, in blocks under the name: with all of them drawn, what weighs in this game is seen before anything is read. Only for what goes from light to heavy.
        static void Height_(FrameworkElement row, Option o)
        {
            if (o.At < 0 || o.Choices.Count < 2 || o.Role != "cpu" && o.Role != "gpu" && o.Role != "both" && o.Role != "texture") return; StackPanel all = new StackPanel(); all.Orientation = Orientation.Horizontal; all.Margin = new Thickness(0, 5, 0, 0); all.ToolTip = o.At + 1 + Lang.T(" de ") + o.Choices.Count; for (int i = 0; i < o.Choices.Count; i++) { Border b = new Border(); b.Width = 15; b.Height = 5; b.CornerRadius = new CornerRadius(2); b.Margin = new Thickness(0, 0, 3, 0); b.SetResourceReference(Border.BackgroundProperty, i <= o.At ? "SoftText" : "Track"); all.Children.Add(b); } ((StackPanel)((Grid)row).Children[0]).Children.Insert(1, all);
        }
        static TextBlock Group(string s, bool first) { TextBlock t = new TextBlock(); t.Text = s; t.FontWeight = FontWeights.SemiBold; t.FontSize = 13; t.Margin = new Thickness(0, first ? 0 : 18, 0, 4); t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); return t; }

        // ---- the game's own file
        string levelNote, levelOf; int step;
        static bool Idle_(string name, string value) { return (name.Contains("FSR") || name.Contains("XeSS") || name.Contains("Multi Frame")) && value == "Off" || name == "Resolution" || value.StartsWith("Controlled"); }
        void Levels(string key, GameFile f)
        {
            GameInfo g = Of(key); Advice a; book.Advice.TryGetValue(key, out a); if (levelOf != key) { levelOf = key; levelNote = null; step = a == null ? 0 : a.At > 0 ? a.At : (a.Steps.Count + 1) / 2; } bool playing = !example && g.Path != null && Editor.Running(g.Path); Dictionary<string, string> want = a == null || step < 1 ? null : a.Steps[Math.Min(step, a.Steps.Count) - 1]; bool was = loading; loading = true;
            StackPanel to = Get<StackPanel>("OptionList"); to.Children.Clear(); int differ = 0, by = 0; List<string> groups = new List<string>(), seen = new List<string>(); if (f != null) foreach (Option o in f.Options) if (o.Role != "raw" && !groups.Contains(o.Group)) groups.Add(o.Group); groups.Sort(delegate(string x, string y) { return Array.IndexOf(Order, x).CompareTo(Array.IndexOf(Order, y)); });
            foreach (string group in groups)
            {
                to.Children.Add(Group(group, to.Children.Count == 0)); UniformGrid u = new UniformGrid(); u.Columns = 2; foreach (Option o in f.Options)
                {
                    if (o.Role == "raw" || o.Group != group) continue; string goal = null; bool other = false; Option one = o; if (want != null && o.Nv != "" && want.TryGetValue(o.Nv, out goal)) { seen.Add(o.Nv); Choice c = o.Called(goal); if (o.Nv == "Graphics Quality" || o.Nv == "Quality Preset") goal = null; else { other = c == null ? o.At < 0 || !GameFile.Same(o.Now, a.Say(goal)) : c != o.Choices[Math.Max(0, o.At)] || o.At < 0; if (other && c != null && o.Open) differ++; else if (other && !GameFile.Same(goal, "Auto")) by++; } }
                    List<string> names = new List<string>(); foreach (Choice c in o.Choices) names.Add(c.Name); FrameworkElement line = Row(o.Name, goal == null ? null : (other ? "NVIDIA: " : Lang.T("Como a NVIDIA: ")) + a.Say(goal) + (o.Role == "scale" ? "%" : ""), other, o.Open ? names : null, o.At, o.Now, !playing, delegate(int i) { Put(key, new Choice[] { one.Choices[i] }, one.Name + Lang.T(" agora é ") + char.ToLower(one.Choices[i].Name[0]) + one.Choices[i].Name.Substring(1) + "."); }); Height_(line, o); u.Children.Add(line);
                }
                to.Children.Add(u);
            }
            if (want != null) { UniformGrid u = new UniformGrid(); u.Columns = 2; foreach (KeyValuePair<string, string> w in want) { if (seen.Contains(w.Key) || Idle_(w.Key, w.Value)) continue; string n; if (!a.Names.TryGetValue(w.Key, out n)) n = w.Key; u.Children.Add(Row(n.Replace("NVIDIA RTX: ", ""), null, false, null, -1, a.Say(w.Value), false, null)); } if (u.Children.Count > 0) { to.Children.Add(Group(f == null ? Lang.T("O que a NVIDIA recomenda") : Lang.T("Recomendado, para mudar dentro do jogo"), to.Children.Count == 0)); to.Children.Add(u); } }
            bool ladder = a != null && a.Steps.Count > 1; Get<StackPanel>("LadderBox").Visibility = If(ladder); if (ladder)
            {
                Slider s = Get<Slider>("Ladder"); s.Minimum = 1; s.Maximum = a.Steps.Count; s.Value = step; Say("LadderTitle", a.At == 0 ? Lang.T("Posição ") + step + Lang.T(" de ") + a.Steps.Count : step == a.At ? Lang.T("Recomendado pela NVIDIA para a ") + (gpuName == "" ? Lang.T("sua placa") : gpuName) : Lang.T("Posição ") + step + Lang.T(" de ") + a.Steps.Count + Lang.T(", mais ") + (step > a.At ? Lang.T("bonita e pesada") : Lang.T("leve")) + Lang.T(" que a recomendada")); Say("LadderText", (a.Screen == null ? Lang.T("A NVIDIA não tem recomendação para esta resolução.") : Lang.T("Em ", "at") + a.Screen + ".") + " " + (f == null ? Lang.T("Não leio o arquivo deste jogo, então mude por dentro dele.") : differ == 0 ? Lang.T("O jogo já está assim.") : Count(differ, Lang.T("ajuste diferente do seu"), Lang.T("ajustes diferentes dos seus")) + ".") + (a.At > 0 && step != a.At ? Lang.T(" A recomendada é a ") + a.At + "." : ""));
                Button go = Get<Button>("LadderGo"); go.Visibility = If(f != null); go.IsEnabled = differ > 0 && !playing; go.Content = differ == 0 ? Lang.T("Tudo igual") : differ == 1 ? Lang.T("Aplicar 1 ajuste") : Lang.T("Aplicar os ") + differ;
            }
            int kept = f == null || example ? 0 : Editor.Touched(Folder, f.Path); Get<Button>("LevelUndo").Visibility = If(kept > 0); Get<Button>("LevelUndo").IsEnabled = !playing; Get<Border>("OptionBox").Visibility = If(f != null || a != null); Get<Border>("OptionEmpty").Visibility = If(f == null && a == null); ListBox part = Get<ListBox>("OptionPart"); part.Visibility = If(f != null && f.Kind == "frostbite"); if (f != null && f.Kind == "frostbite") foreach (ListBoxItem i in part.Items) i.IsSelected = f.Path.EndsWith((string)i.Tag, StringComparison.OrdinalIgnoreCase); loading = was;
            Say("OptionNote", playing ? Lang.T("O jogo está aberto. Feche para mudar por aqui, porque ele grava o arquivo de novo ao sair.") : levelNote ?? (f == null ? "" : f.Warn ?? Lang.T("Lido do arquivo do próprio jogo. Cada mudança guarda o valor de antes, é conferida depois de gravar e vale quando o jogo abrir."))); Get<TextBlock>("OptionNote").Visibility = If(Get<TextBlock>("OptionNote").Text != "");
            Say("OptionEmptyText", g.Path == null || !example && !File.Exists(g.Path) ? Lang.T("Não encontrei este jogo no disco agora. Conecte o disco dele ou abra o jogo uma vez.") : Lang.T("Este jogo guarda os ajustes de um jeito que ainda não sei ler com certeza, e prefiro não adivinhar. Já leio Battlefield 6, Overwatch, Cyberpunk 2077, Red Dead Redemption 2, Counter-Strike 2, Days Gone e os jogos feitos em Unreal.") + (Advice.Installed || gpuName.IndexOf("RTX") < 0 && gpuName.IndexOf("GTX") < 0 ? "" : Lang.T(" Com o NVIDIA App instalado, mostro também o que a NVIDIA recomenda.")));
        }
        static readonly string[] Order = { "", Lang.T("Tela"), Lang.T("Imagem"), "Ray tracing", Lang.T("Qualidade"), Lang.T("Avançado"), Lang.T("Câmera") };
        void Put(string key, IList<Choice> picks, string done)
        {
            GameFile f; if (example || !book.Options.TryGetValue(key, out f) || f == null) return; string r = Editor.Apply(Folder, f, Of(key).Path, picks); levelNote = r ?? done + Lang.T(" Vale quando o jogo abrir."); Reread(key);
        }
        void Reread(string key) { GameFile f; if (book.Options.TryGetValue(key, out f) && f != null) book.Options[key] = GameFile.Again(f); book.Report(Wish); Window.Dispatcher.BeginInvoke(new Action(delegate { if (game == key) Detail(); })); }
        void ApplyStep()
        {
            string key = game; GameFile f; Advice a; if (key == null || !book.Options.TryGetValue(key, out f) || f == null || !book.Advice.TryGetValue(key, out a) || a == null || step < 1) return; List<Choice> l = new List<Choice>(); foreach (Option o in f.Options) { string goal; if (!o.Open || o.Nv == "" || !a.Steps[step - 1].TryGetValue(o.Nv, out goal)) continue; Choice c = o.Called(goal); if (c != null && (o.At < 0 || c != o.Choices[o.At])) l.Add(c); } if (l.Count > 0) Put(key, l, Count(l.Count, Lang.T("ajuste gravado e conferido"), Lang.T("ajustes gravados e conferidos")) + ".");
        }

        // ---- the driver
        Dictionary<uint, uint> driver; string driverOf, driverNote; List<Dial> dials; bool everyGame;
        void Graphics(GameInfo g, List<Session> of, GameProfile p)
        {
            ShowReport(game, p); Fits(g, p); LookShow(g); string exe = g.Path; WinRows(exe); bool nvidia = example || DriverProfile.Present; Get<StackPanel>("DriverArea").Visibility = If(exe != null && nvidia); if (exe == null || !nvidia) return; string scope = everyGame ? "*" : game; if (driverOf != scope) { driverOf = scope; driver = null; driverNote = null; if (example) { driver = new Dictionary<uint, uint>(); dials = Dial.All(book.Facts.Hz); } else { string ask = everyGame ? null : exe; int hz = book.Facts.Hz; ThreadPool.QueueUserWorkItem(delegate { List<Dial> l = null; Dictionary<uint, uint> d = null; try { l = Dial.Known(hz); d = DriverProfile.Read(ask); } catch (Exception) { d = null; } Window.Dispatcher.BeginInvoke(new Action(delegate { if (driverOf != scope) return; driver = d; dials = l; if (d == null) driverNote = Lang.T("Não consegui ler os ajustes do driver."); DriverRows(); })); }); } } DriverRows();
        }
        void DriverRows()
        {
            UniformGrid u = Get<UniformGrid>("DriverList"); u.Children.Clear(); if (driver == null && driverNote != null && !example) { Button b = Retry_(delegate { driverOf = null; Detail(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 12); u.Children.Add(b); } bool was = loading; loading = true; int mine = 0, quiet = 0, hidden = 0; if (dials != null && driver != null) { List<Dial> order = dials.FindAll(delegate(Dial d) { return !d.General || everyGame; }), rest = order.FindAll(delegate(Dial d) { return d.At(driver) == 0; }); order.RemoveAll(rest.Contains); order.AddRange(rest); /* what was changed comes first, and what is at the default beyond the usual ones waits */ foreach (Dial d in order) { Dial one = d; int at = d.At(driver); if (at != 0) mine++; else if (quiet++ >= 6 && !everyDial) { hidden++; continue; } if (d.Ids[0] == DriverProfile.Limit) { u.Children.Add(LimitRow(d, at)); continue; } u.Children.Add(Row(d.Name, d.About, false, d.Names, at, Lang.T("Outro valor"), true, delegate(int i) { Turn(one, i); })); } } loading = was; Button wider = Get<Button>("DriverRest"); wider.Visibility = If(hidden > 0 || everyDial && quiet > 6); wider.Content = hidden > 0 ? Lang.T("Ver os outros ") + hidden + Lang.T(", todos no padrão") : Lang.T("Mostrar menos"); Get<Button>("DriverReset").Visibility = If(mine > 0); Get<Button>("DriverUndo").Visibility = If(!example && game != null && DriverBefore.Back(Folder, everyGame ? null : Of(game).Path, driver).Count > 0);
            Say("DriverNote", driver == null && driverNote == null ? Lang.T("Lendo o driver.") : driverNote ?? (everyGame ? Lang.T("Vale para todo jogo que não tiver um ajuste próprio. São os mesmos ajustes do NVIDIA App.") : Lang.T("São os mesmos ajustes do NVIDIA App, e um aparece no outro. Valem na próxima vez que o jogo abrir.")));
        }
        bool typing, everyDial;
        /// The limit takes any number, not only the ones on the list.
        FrameworkElement LimitRow(Dial d, int at)
        {
            uint now; driver.TryGetValue(DriverProfile.Limit, out now); List<string> names = new List<string>(d.Names); names.Add(Lang.T("Outro número")); if (!typing) return Row(d.Name, d.About, false, names, at, now + "", true, delegate(int i) { if (i < d.Names.Count) { Turn(d, i); return; } typing = true; Window.Dispatcher.BeginInvoke(new Action(DriverRows)); });
            Grid g = (Grid)Row(d.Name, Lang.T("De 20 a 1000. Enter confirma."), false, null, -1, "", true, null); g.Children.RemoveAt(1); TextBox t = new TextBox(); t.MaxLength = 4; t.Text = now > 0 ? now + "" : ""; t.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(t, d.Name); string mine = everyGame ? "*" : game, exe = everyGame || game == null ? null : Of(game).Path; Action end = delegate { if (!typing) return; typing = false; uint v; int way = Typed_(t.Text, now, mine, everyGame ? "*" : game, out v); if (way == 1) Free(d, v); else if (way == 2 && !example && (exe != null || mine == "*")) { Drive(exe, One_(d, v), null); driverOf = null; Detail(); } else DriverRows(); };
            t.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; end(); } else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; t.Text = ""; end(); } }; t.LostKeyboardFocus += delegate { Window.Dispatcher.BeginInvoke(end); }; t.Loaded += delegate { t.Focus(); t.SelectAll(); }; Grid.SetColumn(t, 1); g.Children.Add(t); return g;
        }
        /// Leaving the box with a click on another game confirms the number, and by then the other game is the one on the screen. 0: nothing to write, 1: write it here, 2: write it in the game it was typed for, which is not the one shown any more.
        internal static int Typed_(string text, uint now, string mine, string shown, out uint v) { return !uint.TryParse((text ?? "").Trim(), out v) || v == now || !Dial.Limit(v) ? 0 : mine == shown ? 1 : 2; }
        static Dictionary<uint, uint?> One_(Dial d, uint v) { return new Dictionary<uint, uint?> { { d.Ids[0], v } }; }
        void Free(Dial d, uint v) { if (example || game == null || driver == null) { DriverRows(); return; } Drive(everyGame ? null : Of(game).Path, One_(d, v), d.Name + Lang.T(" guardado no driver e conferido.")); }
        void Turn(Dial d, int to)
        {
            if (example || game == null || driver == null) return; string exe = everyGame ? null : Of(game).Path; Dictionary<uint, uint?> set = new Dictionary<uint, uint?>(); for (int k = 0; k < d.Ids.Length; k++) set[d.Ids[k]] = d.Values[to][k]; Drive(exe, set, d.Name + Lang.T(" guardado no driver e conferido."));
        }
        bool Drive(string exe, Dictionary<uint, uint?> set, string done)
        {
            fitOf = null; Dictionary<uint, uint> before = DriverProfile.Read(exe); if (before == null || !DriverBefore.Keep(Folder, exe, before, set.Keys)) { driverNote = before == null ? Lang.T("Não consegui ler os ajustes do driver.") : Lang.T("Não consegui guardar os valores originais, então não mudei nada."); Window.Dispatcher.BeginInvoke(new Action(DriverRows)); return false; }
            int r = DriverProfile.WriteAll(exe, set, true); driver = DriverProfile.Read(exe) ?? driver; driverNote = r == 0 ? done : r == -137 ? Lang.T("O Windows não deixou mudar o driver sem permissão de administrador. Nada mudou.") : Lang.T("O driver recusou a mudança (código ") + r + Lang.T("). Nada mudou."); Window.Dispatcher.BeginInvoke(new Action(DriverRows)); return r == 0;
        }

        void WireDials()
        {
            Slider s = Get<Slider>("Ladder"); s.ValueChanged += delegate { int v = (int)Math.Round(s.Value); if (loading || v == step || game == null) return; step = v; GameFile f; book.Options.TryGetValue(game, out f); Levels(game, f); }; Get<Button>("LadderGo").Click += delegate { ApplyStep(); };
            Get<Button>("LevelUndo").Click += delegate { GameFile f; if (game == null || !book.Options.TryGetValue(game, out f) || f == null) return; string r = Editor.Undo(Folder, f, Of(game).Path); levelNote = r ?? Lang.T("Voltei os ajustes que o Box Box tinha mudado."); Reread(game); };
            ListBox part = Get<ListBox>("OptionPart"); part.SelectionChanged += delegate { ListBoxItem i = part.SelectedItem as ListBoxItem; if (loading || i == null || game == null || example) return; string key = game; book.Options[key] = GameFile.Read(Of(key).Path, (string)i.Tag == "bf6sp_profile" ? "Campanha" : "Online"); levelNote = null; Window.Dispatcher.BeginInvoke(new Action(delegate { GameFile f; book.Options.TryGetValue(key, out f); Levels(key, f); })); };
            ListBox scope = Get<ListBox>("DriverScope"); scope.SelectionChanged += delegate { ListBoxItem i = scope.SelectedItem as ListBoxItem; if (loading || i == null || game == null) return; everyGame = (string)i.Tag == "all"; Graphics(Of(game), null, config.Game(game)); };
            Get<Button>("DriverReset").Click += delegate { if (example || game == null || driver == null || dials == null) return; Dictionary<uint, uint?> set = new Dictionary<uint, uint?>(); foreach (Dial d in dials) if (d.At(driver) != 0) foreach (uint id in d.Ids) set[id] = null; Drive(everyGame ? null : Of(game).Path, set, Lang.T("Voltei tudo ao padrão da NVIDIA.")); };
        }
    }
}
