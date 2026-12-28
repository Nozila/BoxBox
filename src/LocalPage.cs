using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace BoxBox
{
    /// Settings, Voice and AI: the models that run on this computer. Choosing, downloading, using and erasing happen here,
    /// without any other program.
    partial class Ui
    {
        List<Gguf> here = new List<Gguf>(), found; bool counted, seeking, bigger; string modelNote, lookNote, erasing, fetching, fetchText, trying, sampleLocal; double fetchPart, video = -1, ram = 8; long freeDisk = -1; volatile bool fetchStop; Border fetchFill; TextBlock fetchLine;
        bool OwnMaker { get { return (example ? sampleMaker : Thinker.Now.Use) == Motor.Id; } }

        void LocalBox()
        {
            StackPanel page = board, host = new StackPanel(), list = new StackPanel(), others = new StackPanel(); page.Children.Add(host); board = host; bool was = first; first = false; assistShow.Add(delegate { host.Visibility = If(OwnMaker); if (!OwnMaker) return; if (!counted) { counted = true; Count_(); } ModelRows(list); FoundRows(others); });
            TextBox words = new TextBox(); words.Width = 220; words.MaxLength = 60; AutomationProperties.SetName(words, Lang.T("Procurar outros modelos")); Action look = delegate { LookUp(words.Text.Trim()); }; words.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; look(); } }; Button go = Act(Lang.T("Procurar"), look); assistShow.Add(delegate { go.IsEnabled = !seeking; });
            Button move = Act(Lang.T("Mudar a pasta"), PickShelf), open = Act(Lang.T("Abrir"), delegate { if (!example) Open(Gguf.Home); }); assistShow.Add(delegate { move.IsEnabled = fetching == null; open.Visibility = If(example ? sampleLocal != null : Directory.Exists(Gguf.Home)); });
            Box(Lang.T("Modelos deste computador"), Word(delegate { return modelNote; }, "Hot"), list,
                Live_(Lang.T("Procurar outros"), delegate { return seeking ? Lang.T("Procurando nas contas oficiais…") : lookNote ?? Lang.T("Só nas contas dos fabricantes no Hugging Face: Alibaba, Google, Mistral, IBM, Microsoft, NVIDIA, Liquid AI e Hugging Face."); }, Side(Hinted(words, "qwen, gemma, phi…"), go)), others,
                Live_(Lang.T("Onde guardar"), delegate { return (example ? @"C:\BoxBox\modelos" : Gguf.Home) + (freeDisk >= 0 ? ". " + Drawer.Size(freeDisk) + Lang.T(" livres nesse disco.") : "."); }, Side(open, move)),
                Switch(Lang.T("Responder com um jogo aberto"), Lang.T("Desligado, o modelo sai da placa de vídeo assim que um jogo abre. Ligado, ele divide a placa com o jogo."), delegate { return !example && Thinker.Now.InGame; }, delegate(bool v) { if (!example) Thinker.Edit(delegate(Thinker t) { t.InGame = v; }); }),
                Word(delegate { return Lang.T("Os modelos vêm da conta de quem fez, e cada arquivo é conferido pela impressão digital publicada antes de ser usado. O motor que roda eles é o llama.cpp, de código aberto. Depois de 5 minutos sem uso, ele fecha e devolve a memória."); }, null)); board = page; first = was;
        }
        /// What this computer has: the memory of the graphics chip, the free disk and the models that are already here.
        void Count_()
        {
            if (example) { video = 6; ram = 15.7; freeDisk = 24L << 30; if (sampleLocal != null) { Gguf g = Gguf.Shelf_[3]; g.Speed = sampleLocal == "using" ? 41.5 : 0; here = new List<Gguf>(); if (sampleLocal != "getting") here.Add(g); else { fetching = Gguf.Shelf_[4].Id; fetchPart = .43; fetchText = Lang.T("1,7 de 4,0 GB, 21 MB/s, faltam 2 minutos"); } } return; }
            ThreadPool.QueueUserWorkItem(delegate { double v = video; if (v < 0) using (Adapter a = new Adapter()) { a.Read(new Stats()); v = a.Memory; } Stats s = link.Stats; List<Gguf> l = Gguf.Installed(); long free = Gguf.Free(); DateTime since; bool fits = Motor.Suits(Changes.Driver(out since)); Window.Dispatcher.BeginInvoke(new Action(delegate { suits = fits; video = v; if (s != null && s.TotalGb > 1) ram = s.TotalGb; here = l; freeDisk = free; ShowAssist(); })); });
        }
        string FitWord(Gguf g) { int f = Gguf.Fit(g.Bytes, video, ram); return video < 0 ? "" : f == 0 ? Lang.T(" Cabe inteiro na sua placa de vídeo.") : f == 2 ? Lang.T(" Grande demais para este computador.") : video < 1.5 ? Lang.T(" Roda pelo processador, mais devagar.") : Lang.T(" Não cabe todo na placa: usa também a memória e responde mais devagar."); }
        string Chosen { get { return example ? sampleLocal == "using" ? Gguf.Shelf_[3].Id : null : Thinker.Now.Model(Motor.Id); } }

        void ModelRows(StackPanel to)
        {
            Gguf best = video < 0 ? null : Gguf.Best(video, ram, freeDisk < 0 ? long.MaxValue : freeDisk); List<Gguf> l = new List<Gguf>(here); int big = 0; if (best != null && !here.Exists(delegate(Gguf h) { return h.Id == best.Id; })) l.Add(best); foreach (Gguf g in Gguf.Shelf_) { Gguf x = g; if (l.Exists(delegate(Gguf h) { return h.Id == x.Id; })) continue; if (Gguf.Fit(g.Bytes, video, ram) > 0 && !bigger && fetching != g.Id) { big++; continue; } l.Add(g); }
            string now = fetching + "/" + Chosen + "/" + erasing + "/" + trying + "/" + bigger + "/" + video + "/" + (best == null ? "" : best.Id) + "/" + EngineRow_ + Fast_ + Studied + (!example && Motor.Calm()); foreach (Gguf g in l) now += "," + g.Id + g.Speed + (g.Boost != null && g.Boosted); if (to.Tag as string == now) { FetchLook(); return; } to.Tag = now; to.Children.Clear(); fetchFill = null; fetchLine = null; int n = 0;
            foreach (Gguf g in l) { if (n++ > 0) to.Children.Add(Rule()); to.Children.Add(ModelRow(g, g == best)); Gguf x = g; if (g.Boost != null && here.Exists(delegate(Gguf h) { return h.Id == x.Id; })) to.Children.Add(BoostRow(g)); } if (EngineRow_ && here.Count > 0) { to.Children.Add(Rule()); to.Children.Add(EngineRow()); } if (here.Count > 0 && !example) { to.Children.Add(Rule()); to.Children.Add(PlaceRow()); } if (here.Count > 0 || Studied) { to.Children.Add(Rule()); to.Children.Add(StudioRow()); } if (big > 0 || bigger) { to.Children.Add(Rule()); Button b = Chip(bigger ? Lang.T("Mostrar só os que cabem na placa") : big == 1 ? Lang.T("Mostrar 1 modelo maior") : Lang.T("Mostrar ") + big + Lang.T(" modelos maiores"), delegate { bigger = !bigger; ShowAssist(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 11, 0, 11); to.Children.Add(b); } FetchLook();
        }
        FrameworkElement ModelRow(Gguf g, bool best)
        {
            bool have = here.Exists(delegate(Gguf h) { return h.Id == g.Id; }), used = have && Chosen == g.Id, busy = fetching == g.Id; double part = have || example ? 0 : g.Part; string about = g.About + " " + Drawer.Size(g.Bytes) + "." + (have ? used ? trying == g.Id ? Lang.T(" Testando…") : g.Speed > 0 ? Lang.T(" Em uso, escreveu a ") + g.Speed.ToString("0", Talk.Br) + Lang.T(" tokens por segundo.") : Lang.T(" Em uso.") : Lang.T(" Pronto para usar.") : FitWord(g));
            StackPanel side; if (busy) { Button stop = Act(Lang.T("Cancelar"), delegate { fetchStop = true; }); side = Side(stop); } else if (have) { Button erase = Tiny("\uE74D", Lang.T("Apagar ") + g.Name, true, delegate { erasing = g.Id; ShowAssist(); }); side = erasing == g.Id ? Side(Act(Lang.T("Não"), delegate { erasing = null; ShowAssist(); }), Act(Lang.T("Apagar ") + Drawer.Size(g.Bytes), delegate { erasing = null; EraseModel(g); })) : used ? Side(Act(Lang.T("Testar"), delegate { TryModel(g); }), erase) : Side(Act(Lang.T("Usar"), delegate { UseModel(g.Id); }), erase); }
            else { Button get = Act(part > .001 ? Lang.T("Continuar, ") + (int)(part * 100) + "%" : Lang.T("Baixar"), delegate { FetchModel(g); }); get.IsEnabled = fetching == null; if (best && here.Count == 0) get.Style = (Style)Window.Resources["Primary"]; AutomationProperties.SetName(get, Lang.T("Baixar ") + g.Name); side = Side(get); }
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.Inlines.Add(new System.Windows.Documents.Run(g.Name) { FontWeight = FontWeights.SemiBold }); System.Windows.Documents.Run by = new System.Windows.Documents.Run("  " + g.By + (best && !have ? Lang.T(", o recomendado para o seu computador") : "")); by.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "SoftText"); name.Inlines.Add(by); s.Children.Add(name);
            if (busy) { fetchLine = Small(""); AutomationProperties.SetLiveSetting(fetchLine, AutomationLiveSetting.Polite); s.Children.Add(fetchLine); Border track = new Border(); track.Height = 4; track.CornerRadius = new CornerRadius(2); track.Margin = new Thickness(0, 7, 0, 2); track.SetResourceReference(Border.BackgroundProperty, "Track"); Border fill = fetchFill = new Border(); fill.CornerRadius = new CornerRadius(2); fill.HorizontalAlignment = HorizontalAlignment.Left; fill.SetResourceReference(Border.BackgroundProperty, "Accent"); track.Child = fill; track.SizeChanged += delegate { FetchLook(); }; s.Children.Add(track); } else { TextBlock t = Small(Tied(about)); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); } d.Children.Add(s); return d;
        }
        /// The accelerator of a model that is already here, right under it.
        FrameworkElement BoostRow(Gguf g)
        {
            string id = g.Id + "+"; bool busy = fetching == id, have = !example && g.Boosted; StackPanel side; if (busy) side = Side(Act(Lang.T("Cancelar"), delegate { fetchStop = true; })); else if (have) side = Side(Tiny("\uE74D", Lang.T("Apagar o acelerador"), true, delegate { EraseBoost(g); })); else { Button get = Act(Lang.T("Baixar"), delegate { FetchBoost(g); }); get.IsEnabled = fetching == null; AutomationProperties.SetName(get, Lang.T("Baixar o acelerador")); side = Side(get); }
            DockPanel d = new DockPanel(); d.Margin = new Thickness(18, 0, 0, 13); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.Text = Lang.T("Acelerador"); s.Children.Add(name); if (busy) { fetchLine = Small(""); fetchFill = null; AutomationProperties.SetLiveSetting(fetchLine, AutomationLiveSetting.Polite); s.Children.Add(fetchLine); } else { TextBlock t = Small(Tied(have ? Lang.T("Ligado. As respostas longas saem mais rápido, com o mesmo conteúdo.") : Lang.T("Opcional. As respostas longas saem mais rápido, com o mesmo conteúdo. Ocupa mais 0,6 GB da memória da placa. ") + Drawer.Size(g.Boost.Bytes) + ".")); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); } d.Children.Add(s); return d;
        }
        bool suits; bool EngineRow_ { get { return example ? true : suits; } } bool Fast_ { get { return !example && Motor.Nvidia; } } const string FastId = "motor-nvidia";
        /// The engine made for the graphics chip of this computer, and what the record of the falls says about the one in use.
        FrameworkElement EngineRow()
        {
            bool busy = fetching == FastId, have = Fast_; StackPanel side; if (busy) side = Side(Act(Lang.T("Cancelar"), delegate { fetchStop = true; })); else if (have) side = Side(Tiny("\uE74D", Lang.T("Voltar ao motor comum"), true, delegate { ThreadPool.QueueUserWorkItem(delegate { bool ok = Motor.EraseFast(); Window.Dispatcher.BeginInvoke(new Action(delegate { modelNote = ok ? null : Lang.T("O arquivo ainda está em uso. Tente de novo em alguns segundos."); ShowAssist(); })); }); })); else { Button get = Act(Lang.T("Baixar"), FetchFast_); get.IsEnabled = fetching == null; AutomationProperties.SetName(get, Lang.T("Baixar o motor da NVIDIA")); side = Side(get); }
            Suspect s = book == null ? null : book.Suspects.Find(delegate(Suspect x) { return x.Kind == "ia" && x.Likely && x.Value.StartsWith("placa"); }); string why = s == null ? "" : " " + s.Title + ": " + char.ToLower(s.Text[0]) + s.Text.Substring(1);
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.Text = Lang.T("Motor da NVIDIA"); p.Children.Add(name); if (busy) { fetchLine = Small(""); fetchFill = null; AutomationProperties.SetLiveSetting(fetchLine, AutomationLiveSetting.Polite); p.Children.Add(fetchLine); } else { TextBlock t = Small(Tied((have ? Lang.T("Em uso. Os modelos falam com a placa pelo caminho da própria NVIDIA.") : Lang.T("Opcional. Os modelos falam com a placa pelo caminho da própria NVIDIA, em vez do que serve para todas. ") + Drawer.Size(Motor.FastBytes) + ".") + why)); t.TextWrapping = TextWrapping.Wrap; p.Children.Add(t); } d.Children.Add(p); return d;
        }
        /// Where the AI runs. After a fall of the graphics chip with the AI on it, it moves to the processor by itself and says so here.
        FrameworkElement PlaceRow()
        {
            DateTime fell; bool calm = Motor.Calm(out fell); Action<bool> set = delegate(bool chip) { ThreadPool.QueueUserWorkItem(delegate { bool ok = Motor.Choose(chip); Window.Dispatcher.BeginInvoke(new Action(delegate { modelNote = ok ? null : Lang.T("O Windows não deixou gravar essa escolha."); ShowAssist(); })); }); };
            StackPanel side = Side(Act(calm ? Lang.T("Usar a placa") : Lang.T("Usar o processador"), delegate { set(calm); })); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.Text = calm ? Lang.T("A IA está no processador") : Lang.T("A IA está na placa de vídeo"); p.Children.Add(name);
            TextBlock t = Small(Tied(!calm ? Lang.T("É o mais rápido. Se a placa cair com a IA ligada, ela passa sozinha para o processador.") : fell > DateTime.MinValue ? Lang.T("A placa caiu com a IA ligada em ") + fell.ToString("dd/MM, HH:mm") + Lang.T(". No processador a IA responde mais devagar e não encosta na placa.") : Lang.T("Foi você que escolheu. Ela responde mais devagar e não encosta na placa."))); t.TextWrapping = TextWrapping.Wrap; p.Children.Add(t); d.Children.Add(p); return d;
        }
        bool Studied { get { return !example && Studio.Here(); } } const string StudioId = "desenho";
        /// The one that imagines pictures, for the agent to draw with color. It is large, so it is only brought when the user wants it.
        FrameworkElement StudioRow()
        {
            bool busy = fetching == StudioId, have = Studied; StackPanel side; if (busy) side = Side(Act(Lang.T("Cancelar"), delegate { fetchStop = true; })); else if (have) side = Side(Tiny("\uE74D", Lang.T("Apagar o desenho com cor"), true, delegate { ThreadPool.QueueUserWorkItem(delegate { bool ok = Studio.Erase(); Window.Dispatcher.BeginInvoke(new Action(delegate { modelNote = ok ? null : Lang.T("O arquivo ainda está em uso. Tente de novo em alguns segundos."); counted = false; ShowAssist(); })); }); })); else { Button get = Act(Lang.T("Baixar"), FetchStudio); get.IsEnabled = fetching == null; AutomationProperties.SetName(get, Lang.T("Baixar o desenho com cor")); side = Side(get); }
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.Text = Lang.T("Desenho com cor e sombra"); p.Children.Add(name); if (busy) { fetchLine = Small(""); fetchFill = null; AutomationProperties.SetLiveSetting(fetchLine, AutomationLiveSetting.Polite); p.Children.Add(fetchLine); } else { TextBlock t = Small(Tied(have ? Lang.T("Pronto. Peça “desenha um gato no Paint” e o agente cria a imagem na hora e pinta com o mouse.") + (Studio.Took(Studio.Learned) > 0 ? Lang.T(" Neste PC, a última imagem levou ") + Studio.Took(Studio.Learned).ToString("0") + " s." : "") : Lang.T("Opcional. O agente cria a imagem na hora, neste computador, e pinta com o mouse. Sem ele, faz só o contorno. ") + Drawer.Size(example ? 5762920914L : Studio.Bytes) + ".")); t.TextWrapping = TextWrapping.Wrap; p.Children.Add(t); } d.Children.Add(p); return d;
        }
        void FetchStudio()
        {
            if (example || fetching != null) return; if (freeDisk >= 0 && freeDisk < Studio.Bytes + (2L << 30)) { modelNote = Lang.T("Falta espaço nesse disco para baixar o desenho com cor."); ShowAssist(); return; } fetching = StudioId; fetchPart = 0; fetchText = null; modelNote = null; fetchStop = false; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate
            {
                long next = 0; Stopwatch t = Stopwatch.StartNew(); string bad = Studio.Fetch(delegate(double p, long all) { if (t.ElapsedMilliseconds < next) return; next = t.ElapsedMilliseconds + 250; string text = Drawer.Size((long)(p * all)) + Lang.T(" de ") + Drawer.Size(all); Window.Dispatcher.BeginInvoke(new Action(delegate { fetchPart = p; fetchText = text; FetchLook(); })); }, delegate { return fetchStop; });
                Window.Dispatcher.BeginInvoke(new Action(delegate { fetching = null; modelNote = bad == Gguf.Stopped ? null : bad; counted = false; ShowAssist(); }));
            });
        }
        void FetchFast_()
        {
            if (example || fetching != null) return; fetching = FastId; fetchPart = 0; fetchText = null; modelNote = null; fetchStop = false; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate
            {
                long next = 0; Stopwatch t = Stopwatch.StartNew(); string bad = Motor.FetchFast(delegate(double p) { if (t.ElapsedMilliseconds < next) return; next = t.ElapsedMilliseconds + 250; string text = Drawer.Size((long)(p * Motor.FastBytes)) + Lang.T(" de ") + Drawer.Size(Motor.FastBytes); Window.Dispatcher.BeginInvoke(new Action(delegate { fetchPart = p; fetchText = text; FetchLook(); })); }, delegate { return fetchStop; });
                Window.Dispatcher.BeginInvoke(new Action(delegate { fetching = null; modelNote = bad == Gguf.Stopped ? null : bad; ShowAssist(); }));
            });
        }
        void FetchBoost(Gguf g)
        {
            if (example || fetching != null) return; fetching = g.Id + "+"; fetchPart = 0; fetchText = null; modelNote = null; fetchStop = false; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate
            {
                long next = 0; Stopwatch t = Stopwatch.StartNew(); string bad = g.FetchBoost(delegate(double p) { if (t.ElapsedMilliseconds < next) return; next = t.ElapsedMilliseconds + 250; string text = Drawer.Size((long)(p * g.Boost.Bytes)) + Lang.T(" de ") + Drawer.Size(g.Boost.Bytes); Window.Dispatcher.BeginInvoke(new Action(delegate { fetchPart = p; fetchText = text; FetchLook(); })); }, delegate { return fetchStop; }); if (bad == null && Motor.Model == g.Id) Motor.Stop(); /* it opens again with it at the next question */
                Window.Dispatcher.BeginInvoke(new Action(delegate { fetching = null; modelNote = bad == Gguf.Stopped ? null : bad; counted = false; ShowAssist(); }));
            });
        }
        void EraseBoost(Gguf g) { if (example) return; ThreadPool.QueueUserWorkItem(delegate { if (Motor.Model == g.Id) Motor.Stop(); bool ok = g.EraseBoost(); Window.Dispatcher.BeginInvoke(new Action(delegate { modelNote = ok ? null : Lang.T("O arquivo ainda está em uso. Tente de novo em alguns segundos."); counted = false; ShowAssist(); })); }); }
        void FetchLook() { if (fetchLine != null) fetchLine.Text = fetchText ?? Lang.T("Preparando…"); if (fetchFill != null) fetchFill.Width = Math.Max(0, ((Border)fetchFill.Parent).ActualWidth * Math.Min(1, fetchPart)); }

        /// The engine first, when it is missing, and then the model. What came stays here when it is interrupted.
        void FetchModel(Gguf g)
        {
            if (example || fetching != null) return; fetching = g.Id; fetchPart = 0; fetchText = null; modelNote = null; fetchStop = false; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate
            {
                Func<bool> stop = delegate { return fetchStop; }; Stopwatch t = Stopwatch.StartNew(); double from = -1; long next = 0; Action<string, double, long> show = delegate(string what, double part, long bytes) { if (from < 0) from = part; if (t.ElapsedMilliseconds < next) return; next = t.ElapsedMilliseconds + 250; double speed = (part - from) * bytes / Math.Max(.5, t.Elapsed.TotalSeconds), left = speed > 1 ? (1 - part) * bytes / speed : -1; string text = what + Drawer.Size((long)(part * bytes)) + Lang.T(" de ") + Drawer.Size(bytes) + (t.ElapsedMilliseconds < 1500 || speed < 1 ? "" : ", " + Drawer.Size((long)speed) + "/s, " + (left < 60 ? Lang.T("menos de 1 minuto") : left < 5400 ? Lang.T("faltam ") + Math.Ceiling(left / 60) + Lang.T(" minutos") : Lang.T("faltam ") + Math.Round(left / 3600) + Lang.T(" horas"))); Window.Dispatcher.BeginInvoke(new Action(delegate { fetchPart = part; fetchText = text; FetchLook(); })); };
                string bad = null; if (!Motor.Here) { bad = Motor.Fetch(delegate(double p) { show(Lang.T("Motor: "), p, Motor.Kit.Bytes); }, stop); t.Restart(); from = -1; next = 0; } if (bad == null) bad = g.Fetch(delegate(double p) { show("", p, g.Bytes); }, stop);
                Window.Dispatcher.BeginInvoke(new Action(delegate { fetching = null; modelNote = bad == Gguf.Stopped ? null : bad; if (bad == null && !Thinker.Now.Able(Motor.Id)) UseModel(g.Id); counted = false; ShowAssist(); }));
            });
        }
        void UseModel(string id) { if (example) return; modelNote = null; if (!Thinker.Edit(delegate(Thinker t) { t.Models[Motor.Id] = id; })) modelNote = Lang.T("Não consegui gravar a escolha."); shownTalk = null; ShowAssist(); }
        void EraseModel(Gguf g) { if (example) return; bool used = Chosen == g.Id; if (used) UseModel(null); ThreadPool.QueueUserWorkItem(delegate { if (Motor.Model == g.Id) Motor.Stop(); bool ok = g.Erase(); Window.Dispatcher.BeginInvoke(new Action(delegate { modelNote = ok ? null : Lang.T("O arquivo ainda está em uso. Tente de novo em alguns segundos."); counted = false; ShowAssist(); })); }); }
        void TryModel(Gguf g) { if (example || trying != null) return; trying = g.Id; modelNote = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { Other.Call(Motor.Id, Lang.T("Responda em português do Brasil."), Lang.T("Conte em duas frases curtas o que é uma placa de vídeo."), null, null, 200, 60000); } catch (AiError e) { bad = e.Say; } Window.Dispatcher.BeginInvoke(new Action(delegate { trying = null; modelNote = bad; counted = false; ShowAssist(); })); }); }
        void PickShelf()
        {
            if (example) return; using (System.Windows.Forms.FolderBrowserDialog f = new System.Windows.Forms.FolderBrowserDialog()) { f.Description = Lang.T("Onde guardar os próximos modelos. Os que já estão aqui continuam funcionando de onde estão."); f.SelectedPath = Gguf.Home; if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; string to = f.SelectedPath; if (new DirectoryInfo(to).GetFileSystemInfos().Length > 0 && Path.GetFileName(to) != "modelos") to = Path.Combine(to, "modelos"); Thinker.Edit(delegate(Thinker t) { t.Shelf = to; }); } counted = false; ShowAssist();
        }

        // ---- others
        void LookUp(string words)
        {
            if (seeking || example) return; seeking = true; lookNote = null; found = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { List<Gguf> l = null; string bad = null; try { l = Gguf.Look(words); } catch (InvalidOperationException e) { bad = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { seeking = false; found = l; lookNote = bad ?? (l.Count == 0 ? Lang.T("Nenhum fabricante tem um modelo de conversa com esse nome.") : l.Count == 1 ? Lang.T("1 modelo encontrado.") : l.Count + Lang.T(" modelos, do mais baixado ao menos.")); ShowAssist(); })); });
        }
        void FoundRows(StackPanel to)
        {
            List<Gguf> l = found ?? new List<Gguf>(); to.Visibility = If(l.Count > 0); string now = fetching + "/" + video + "/" + here.Count; foreach (Gguf g in l) now += "," + g.Id + g.Bytes + g.About; if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); int n = 0; foreach (Gguf x in l)
            {
                Gguf g = x; if (n++ > 0) to.Children.Add(Rule()); if (g.Bytes > 0) { to.Children.Add(here.Exists(delegate(Gguf h) { return h.Id == g.Id; }) || fetching == g.Id ? Line(g.Name + ", " + g.By, fetching == g.Id ? Lang.T("Baixando, veja no começo da lista.") : Lang.T("Já está neste computador."), new Border()) : ModelRow(g, false)); continue; }
                Button size = Act(Lang.T("Ver tamanho"), null_); size.Click += delegate { size.IsEnabled = false; ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { if (!g.Open()) bad = Lang.T("Esse não tem um arquivo que o motor consiga usar."); } catch (InvalidOperationException e) { bad = e.Message; } catch (ArgumentException) { bad = Lang.T("O site respondeu de um jeito que eu não entendi."); } Window.Dispatcher.BeginInvoke(new Action(delegate { g.About = bad ?? g.About; ShowAssist(); })); }); }; to.Children.Add(Line(g.Name + ", " + g.By, g.About, g.About != null ? (FrameworkElement)new Border() : size));
            }
        }
    }
}
