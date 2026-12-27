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
            TextBox words = new TextBox(); words.Width = 220; words.MaxLength = 60; AutomationProperties.SetName(words, "Procurar outros modelos"); Action look = delegate { LookUp(words.Text.Trim()); }; words.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; look(); } }; Button go = Act("Procurar", look); assistShow.Add(delegate { go.IsEnabled = !seeking; });
            Button move = Act("Mudar a pasta", PickShelf), open = Act("Abrir", delegate { if (!example) Open(Gguf.Home); }); assistShow.Add(delegate { move.IsEnabled = fetching == null; open.Visibility = If(example ? sampleLocal != null : Directory.Exists(Gguf.Home)); });
            Box("Modelos deste computador", Word(delegate { return modelNote; }, "Hot"), list,
                Live_("Procurar outros", delegate { return seeking ? "Procurando nas contas oficiais…" : lookNote ?? "Só nas contas dos fabricantes no Hugging Face: Alibaba, Google, Mistral, IBM, Microsoft, NVIDIA, Liquid AI e Hugging Face."; }, Side(Hinted(words, "qwen, gemma, phi…"), go)), others,
                Live_("Onde guardar", delegate { return (example ? @"C:\BoxBox\modelos" : Gguf.Home) + (freeDisk >= 0 ? ". " + Drawer.Size(freeDisk) + " livres nesse disco." : "."); }, Side(open, move)),
                Switch("Responder com um jogo aberto", "Desligado, o modelo sai da placa de vídeo assim que um jogo abre. Ligado, ele divide a placa com o jogo.", delegate { return !example && Thinker.Now.InGame; }, delegate(bool v) { if (!example) Thinker.Edit(delegate(Thinker t) { t.InGame = v; }); }),
                Word(delegate { return "Os modelos vêm da conta de quem fez, e cada arquivo é conferido pela impressão digital publicada antes de ser usado. O motor que roda eles é o llama.cpp, de código aberto. Depois de 5 minutos sem uso, ele fecha e devolve a memória."; }, null)); board = page; first = was;
        }
        /// What this computer has: the memory of the graphics chip, the free disk and the models that are already here.
        void Count_()
        {
            if (example) { video = 6; ram = 15.7; freeDisk = 24L << 30; if (sampleLocal != null) { Gguf g = Gguf.Shelf_[3]; g.Speed = sampleLocal == "using" ? 41.5 : 0; here = new List<Gguf>(); if (sampleLocal != "getting") here.Add(g); else { fetching = Gguf.Shelf_[4].Id; fetchPart = .43; fetchText = "1,7 de 4,0 GB, 21 MB/s, faltam 2 minutos"; } } return; }
            ThreadPool.QueueUserWorkItem(delegate { double v = video; if (v < 0) using (Adapter a = new Adapter()) { a.Read(new Stats()); v = a.Memory; } Stats s = link.Stats; List<Gguf> l = Gguf.Installed(); long free = Gguf.Free(); Window.Dispatcher.BeginInvoke(new Action(delegate { video = v; if (s != null && s.TotalGb > 1) ram = s.TotalGb; here = l; freeDisk = free; ShowAssist(); })); });
        }
        string FitWord(Gguf g) { int f = Gguf.Fit(g.Bytes, video, ram); return video < 0 ? "" : f == 0 ? " Cabe inteiro na sua placa de vídeo." : f == 2 ? " Grande demais para este computador." : video < 1.5 ? " Roda pelo processador, mais devagar." : " Não cabe todo na placa: usa também a memória e responde mais devagar."; }
        string Chosen { get { return example ? sampleLocal == "using" ? Gguf.Shelf_[3].Id : null : Thinker.Now.Model(Motor.Id); } }

        void ModelRows(StackPanel to)
        {
            Gguf best = video < 0 ? null : Gguf.Best(video, ram, freeDisk < 0 ? long.MaxValue : freeDisk); List<Gguf> l = new List<Gguf>(here); int big = 0; if (best != null && !here.Exists(delegate(Gguf h) { return h.Id == best.Id; })) l.Add(best); foreach (Gguf g in Gguf.Shelf_) { Gguf x = g; if (l.Exists(delegate(Gguf h) { return h.Id == x.Id; })) continue; if (Gguf.Fit(g.Bytes, video, ram) > 0 && !bigger && fetching != g.Id) { big++; continue; } l.Add(g); }
            string now = fetching + "/" + Chosen + "/" + erasing + "/" + trying + "/" + bigger + "/" + video + "/" + (best == null ? "" : best.Id); foreach (Gguf g in l) now += "," + g.Id + g.Speed; if (to.Tag as string == now) { FetchLook(); return; } to.Tag = now; to.Children.Clear(); fetchFill = null; fetchLine = null; int n = 0;
            foreach (Gguf g in l) { if (n++ > 0) to.Children.Add(Rule()); to.Children.Add(ModelRow(g, g == best)); } if (big > 0 || bigger) { to.Children.Add(Rule()); Button b = Chip(bigger ? "Mostrar só os que cabem na placa" : big == 1 ? "Mostrar 1 modelo maior" : "Mostrar " + big + " modelos maiores", delegate { bigger = !bigger; ShowAssist(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 11, 0, 11); to.Children.Add(b); } FetchLook();
        }
        FrameworkElement ModelRow(Gguf g, bool best)
        {
            bool have = here.Exists(delegate(Gguf h) { return h.Id == g.Id; }), used = have && Chosen == g.Id, busy = fetching == g.Id; double part = have || example ? 0 : g.Part; string about = g.About + " " + Drawer.Size(g.Bytes) + "." + (have ? used ? trying == g.Id ? " Testando…" : g.Speed > 0 ? " Em uso, escreveu a " + g.Speed.ToString("0", Talk.Br) + " tokens por segundo." : " Em uso." : " Pronto para usar." : FitWord(g));
            StackPanel side; if (busy) { Button stop = Act("Cancelar", delegate { fetchStop = true; }); side = Side(stop); } else if (have) { Button erase = Tiny("\uE74D", "Apagar " + g.Name, true, delegate { erasing = g.Id; ShowAssist(); }); side = erasing == g.Id ? Side(Act("Não", delegate { erasing = null; ShowAssist(); }), Act("Apagar " + Drawer.Size(g.Bytes), delegate { erasing = null; EraseModel(g); })) : used ? Side(Act("Testar", delegate { TryModel(g); }), erase) : Side(Act("Usar", delegate { UseModel(g.Id); }), erase); }
            else { Button get = Act(part > .001 ? "Continuar, " + (int)(part * 100) + "%" : "Baixar", delegate { FetchModel(g); }); get.IsEnabled = fetching == null; if (best && here.Count == 0) get.Style = (Style)Window.Resources["Primary"]; AutomationProperties.SetName(get, "Baixar " + g.Name); side = Side(get); }
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.Inlines.Add(new System.Windows.Documents.Run(g.Name) { FontWeight = FontWeights.SemiBold }); System.Windows.Documents.Run by = new System.Windows.Documents.Run("  " + g.By + (best && !have ? ", o recomendado para o seu computador" : "")); by.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "SoftText"); name.Inlines.Add(by); s.Children.Add(name);
            if (busy) { fetchLine = Small(""); AutomationProperties.SetLiveSetting(fetchLine, AutomationLiveSetting.Polite); s.Children.Add(fetchLine); Border track = new Border(); track.Height = 4; track.CornerRadius = new CornerRadius(2); track.Margin = new Thickness(0, 7, 0, 2); track.SetResourceReference(Border.BackgroundProperty, "Track"); Border fill = fetchFill = new Border(); fill.CornerRadius = new CornerRadius(2); fill.HorizontalAlignment = HorizontalAlignment.Left; fill.SetResourceReference(Border.BackgroundProperty, "Accent"); track.Child = fill; track.SizeChanged += delegate { FetchLook(); }; s.Children.Add(track); } else { TextBlock t = Small(Tied(about)); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); } d.Children.Add(s); return d;
        }
        void FetchLook() { if (fetchLine != null) fetchLine.Text = fetchText ?? "Preparando…"; if (fetchFill != null) fetchFill.Width = Math.Max(0, ((Border)fetchFill.Parent).ActualWidth * Math.Min(1, fetchPart)); }

        /// The engine first, when it is missing, and then the model. What came stays here when it is interrupted.
        void FetchModel(Gguf g)
        {
            if (example || fetching != null) return; fetching = g.Id; fetchPart = 0; fetchText = null; modelNote = null; fetchStop = false; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate
            {
                Func<bool> stop = delegate { return fetchStop; }; Stopwatch t = Stopwatch.StartNew(); double from = -1; long next = 0; Action<string, double, long> show = delegate(string what, double part, long bytes) { if (from < 0) from = part; if (t.ElapsedMilliseconds < next) return; next = t.ElapsedMilliseconds + 250; double speed = (part - from) * bytes / Math.Max(.5, t.Elapsed.TotalSeconds), left = speed > 1 ? (1 - part) * bytes / speed : -1; string text = what + Drawer.Size((long)(part * bytes)) + " de " + Drawer.Size(bytes) + (t.ElapsedMilliseconds < 1500 || speed < 1 ? "" : ", " + Drawer.Size((long)speed) + "/s, " + (left < 60 ? "menos de 1 minuto" : left < 5400 ? "faltam " + Math.Ceiling(left / 60) + " minutos" : "faltam " + Math.Round(left / 3600) + " horas")); Window.Dispatcher.BeginInvoke(new Action(delegate { fetchPart = part; fetchText = text; FetchLook(); })); };
                string bad = null; if (!Motor.Here) { bad = Motor.Fetch(delegate(double p) { show("Motor: ", p, Motor.Kit.Bytes); }, stop); t.Restart(); from = -1; next = 0; } if (bad == null) bad = g.Fetch(delegate(double p) { show("", p, g.Bytes); }, stop);
                Window.Dispatcher.BeginInvoke(new Action(delegate { fetching = null; modelNote = bad == Gguf.Stopped ? null : bad; if (bad == null && !Thinker.Now.Able(Motor.Id)) UseModel(g.Id); counted = false; ShowAssist(); }));
            });
        }
        void UseModel(string id) { if (example) return; modelNote = null; if (!Thinker.Edit(delegate(Thinker t) { t.Models[Motor.Id] = id; })) modelNote = "Não consegui gravar a escolha."; shownTalk = null; ShowAssist(); }
        void EraseModel(Gguf g) { if (example) return; bool used = Chosen == g.Id; if (used) UseModel(null); ThreadPool.QueueUserWorkItem(delegate { if (Motor.Model == g.Id) Motor.Stop(); bool ok = g.Erase(); Window.Dispatcher.BeginInvoke(new Action(delegate { modelNote = ok ? null : "O arquivo ainda está em uso. Tente de novo em alguns segundos."; counted = false; ShowAssist(); })); }); }
        void TryModel(Gguf g) { if (example || trying != null) return; trying = g.Id; modelNote = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { Other.Call(Motor.Id, "Responda em português do Brasil.", "Conte em duas frases curtas o que é uma placa de vídeo.", null, null, 200, 60000); } catch (AiError e) { bad = e.Say; } Window.Dispatcher.BeginInvoke(new Action(delegate { trying = null; modelNote = bad; counted = false; ShowAssist(); })); }); }
        void PickShelf()
        {
            if (example) return; using (System.Windows.Forms.FolderBrowserDialog f = new System.Windows.Forms.FolderBrowserDialog()) { f.Description = "Onde guardar os próximos modelos. Os que já estão aqui continuam funcionando de onde estão."; f.SelectedPath = Gguf.Home; if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; string to = f.SelectedPath; if (new DirectoryInfo(to).GetFileSystemInfos().Length > 0 && Path.GetFileName(to) != "modelos") to = Path.Combine(to, "modelos"); Thinker.Edit(delegate(Thinker t) { t.Shelf = to; }); } counted = false; ShowAssist();
        }

        // ---- others
        void LookUp(string words)
        {
            if (seeking || example) return; seeking = true; lookNote = null; found = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { List<Gguf> l = null; string bad = null; try { l = Gguf.Look(words); } catch (InvalidOperationException e) { bad = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { seeking = false; found = l; lookNote = bad ?? (l.Count == 0 ? "Nenhum fabricante tem um modelo de conversa com esse nome." : l.Count == 1 ? "1 modelo encontrado." : l.Count + " modelos, do mais baixado ao menos."); ShowAssist(); })); });
        }
        void FoundRows(StackPanel to)
        {
            List<Gguf> l = found ?? new List<Gguf>(); to.Visibility = If(l.Count > 0); string now = fetching + "/" + video + "/" + here.Count; foreach (Gguf g in l) now += "," + g.Id + g.Bytes + g.About; if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); int n = 0; foreach (Gguf x in l)
            {
                Gguf g = x; if (n++ > 0) to.Children.Add(Rule()); if (g.Bytes > 0) { to.Children.Add(here.Exists(delegate(Gguf h) { return h.Id == g.Id; }) || fetching == g.Id ? Line(g.Name + ", " + g.By, fetching == g.Id ? "Baixando, veja no começo da lista." : "Já está neste computador.", new Border()) : ModelRow(g, false)); continue; }
                Button size = Act("Ver tamanho", null_); size.Click += delegate { size.IsEnabled = false; ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { if (!g.Open()) bad = "Esse não tem um arquivo que o motor consiga usar."; } catch (InvalidOperationException e) { bad = e.Message; } catch (ArgumentException) { bad = "O site respondeu de um jeito que eu não entendi."; } Window.Dispatcher.BeginInvoke(new Action(delegate { g.About = bad ?? g.About; ShowAssist(); })); }); }; to.Children.Add(Line(g.Name + ", " + g.By, g.About, g.About != null ? (FrameworkElement)new Border() : size));
            }
        }
    }
}
