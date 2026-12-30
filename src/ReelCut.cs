using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// Pictures of two moments of a video, always the last ones asked: who drags a bar passes through hundreds. The video is opened once and read by the processor.
    sealed class Stills : IDisposable
    {
        readonly string file; readonly Action<int, BitmapSource> give; readonly AutoResetEvent wake = new AutoResetEvent(false); readonly double[] want = { -1, -1 }; readonly object gate = new object(); volatile bool over;
        public Stills(string file, Action<int, BitmapSource> give) { this.file = file; this.give = give; Thread t = new Thread(Work); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Name = "imagens do corte"; t.Start(); }
        public void Ask(int which, double at) { lock (gate) want[which] = at; wake.Set(); }
        void Work()
        {
            try { using (Media_.Reader r = new Media_.Reader(file)) { if (!r.Watch()) { give(-1, null); return; } while (!over) { int w = -1; double at = 0; lock (gate) for (int i = 0; i < 2 && w < 0; i++) if (want[i] >= 0) { w = i; at = want[i]; want[i] = -1; } if (w < 0) { wake.WaitOne(); continue; } using (System.Drawing.Bitmap b = r.At(at)) if (b != null) give(w, Small(b)); } } }
            catch (InvalidDataException) { give(-1, null); } catch (COMException) { give(-1, null); } catch (InvalidCastException) { give(-1, null); } catch (DllNotFoundException) { give(-1, null); } catch (ArgumentException) { give(-1, null); }
        }
        static BitmapSource Small(System.Drawing.Bitmap b) { int w = Math.Min(760, b.Width), h = Math.Max(1, (int)((long)b.Height * w / b.Width)); using (System.Drawing.Bitmap s = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(s)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.DrawImage(b, 0, 0, w, h); } BitmapData d = s.LockBits(new System.Drawing.Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb); try { BitmapSource i = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, d.Scan0, d.Stride * h, d.Stride); i.Freeze(); return i; } finally { s.UnlockBits(d); } } }
        public void Dispose() { over = true; wake.Set(); }
    }

    sealed partial class Ui
    {
        /// What is being cut: until the file is read, only its name.
        sealed class Trim_ { public Reel_ Of; public Mp4Movie Film; public List<double> Doors; public double From, To, All; public string Bad; public Stills Look; public bool Blind; public BitmapSource[] Seen = new BitmapSource[2]; public Action<int> Shown; }
        Trim_ trim; TextBox reelFind; FrameworkElement reelSeek; readonly List<string> picked = new List<string>(); bool marking, dropping; string reelBusy; double reelDone; volatile bool reelStop; Meter reelMeter;
        string Sought { get { return reelFind == null ? "" : reelFind.Text.Trim(); } }
        /// The field stays while everything below it is drawn again, so that nobody loses the letters being typed.
        FrameworkElement ReelSeek_()
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 0, 14, 0); g.Width = 290; g.VerticalAlignment = VerticalAlignment.Center; reelFind = new TextBox(); reelFind.FontSize = 14; reelFind.Padding = new Thickness(38, 9, 14, 10); reelFind.MaxLength = 80; AutomationProperties.SetName(reelFind, Lang.T("Procurar nas gravações")); g.Children.Add(reelFind); TextBlock s = Symbol("\uE721", "SoftText"); s.Width = double.NaN; s.FontSize = 14; s.Margin = new Thickness(14, 0, 0, 0); s.HorizontalAlignment = HorizontalAlignment.Left; s.VerticalAlignment = VerticalAlignment.Center; s.IsHitTestVisible = false; g.Children.Add(s); TextBlock hint = Small(Lang.T("Procurar por jogo, dia ou nome")); hint.FontSize = 14; hint.Margin = new Thickness(40, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false; g.Children.Add(hint);
            reelFind.TextChanged += delegate { hint.Visibility = If(reelFind.Text == ""); if (loading) return; reelMost = 12; ReelGrid(); }; reelFind.PreviewKeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Escape && reelFind.Text != "") { reelFind.Text = ""; e.Handled = true; } }; return reelSeek = g;
        }
        /// Only the pictures: the states of cutting, choosing and searching.
        void StageReels_() { if (!example || reels == null || reels.Count == 0 || trim != null || marking) return; if (staged_ == "varios" || staged_ == "juntando") { marking = true; foreach (Reel_ r in reels) if (!r.Photo && picked.Count < 3) picked.Add(r.File); } if (staged_ == "juntando") { reelBusy = Lang.T("Juntando 3 vídeos."); reelDone = .4; } if (staged_ == "semachar" && Sought == "") reelFind.Text = "zebra"; if (staged_ == "corte" || staged_ == "cortelendo" || staged_ == "cortefalha") { trim = new Trim_ { Of = reels[0] }; if (staged_ == "cortefalha") trim.Bad = Lang.T("Não entendi este vídeo: ") + Path.GetFileName(reels[0].File) + "."; if (staged_ == "corte") { trim.Doors = new List<double>(); for (int i = 0; i < 48; i++) trim.Doors.Add(i * 2); trim.All = trim.To = 95; trim.From = 62; } } }
        string ReelKey_() { return "|" + Sought + "|" + marking + dropping + string.Join(";", picked.ToArray()) + "|" + reelBusy + "|" + (trim == null ? "" : trim.Of.File + (trim.Doors != null) + trim.Bad); }

        // ---- cutting
        void Trim__(Reel_ r)
        {
            Untrim_(false); reelDid = null; Trim_ t = trim = new Trim_ { Of = r }; Get<ScrollViewer>("ReelsPage").ScrollToTop(); ReelGrid(); if (example) return;
            ThreadPool.QueueUserWorkItem(delegate { Mp4Movie m = null; string bad = null; try { m = Splice.Look(r.File); } catch (TapeTrouble e) { bad = e.Message; } catch (IOException) { bad = Lang.T("O arquivo está aberto em outro programa ou saiu do lugar."); } catch (UnauthorizedAccessException) { bad = Lang.T("O Windows não deixou ler este vídeo."); } catch (OutOfMemoryException) { bad = Lang.T("Este vídeo é grande demais para cortar agora."); }
                Window.Dispatcher.BeginInvoke(new Action(delegate { if (trim != t) return; t.Bad = bad; if (m != null) { t.Film = m; t.Doors = Mp4.Doors(m); t.All = t.To = m.Picture.Ends; t.From = Splice.Door(t.Doors, Math.Max(0, t.All - 30)); t.Look = new Stills(r.File, delegate(int side, BitmapSource i) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (trim != t) return; if (side < 0) t.Blind = true; else t.Seen[side] = i; if (t.Shown != null) t.Shown(side); })); }); } ReelGrid(); })); });
        }
        void Untrim_(bool draw) { if (trim != null && trim.Look != null) trim.Look.Dispose(); trim = null; if (draw) ReelGrid(); }
        Border Trimmer_()
        {
            Trim_ t = trim; if (t.Bad != null) return State_("\uE783", Lang.T("Não dá para cortar este vídeo"), t.Bad, Act(Lang.T("Voltar"), delegate { Untrim_(true); })); if (t.Doors == null) return Slab_(Reading_(Lang.T("Lendo o vídeo"), Lang.T("Procurando os pontos em que dá para cortar sem perder qualidade.")));
            StackPanel all = new StackPanel(); all.Children.Add(Top_(Lang.T("Cortar"), Small(Called_(t.Of)))); UniformGrid_ two = new UniformGrid_(); all.Children.Add(two); two.Margin = new Thickness(0, 12, -14, 0); TextBlock result = Large_("", 24), about = Small(Lang.T("O começo anda de imagem inteira em imagem inteira, e por isso nada perde qualidade. O original continua na pasta.")); Border[] pics = new Border[2]; TextBlock[] says = new TextBlock[2]; Slider[] bars = new Slider[2]; bool moving = false; Button save = null;
            Action<int> show = delegate(int side) { for (int i = 0; i < 2; i++) { if (t.Seen[i] != null) Fill__(pics[i], t.Seen[i]); ((UIElement)pics[i].Child).Visibility = If(t.Blind); } }; Action tell = delegate { says[0].Text = Lang.T("Começo") + "  " + Splice.Span(t.From); says[1].Text = Lang.T("Fim") + "  " + Splice.Span(t.To); long n = t.All <= 0 ? 0 : (long)(t.Of.Bytes * (t.To - t.From) / t.All); result.Text = string.Format(Lang.T("Fica com {0}, cerca de {1}"), Splice.Span(t.To - t.From), Drawer.Size(n)); if (save != null) save.IsEnabled = t.To - t.From >= .5 && (t.From > .02 || t.To < t.All - .02); };
            Action<double, double> set = delegate(double a, double b) { moving = true; t.To = Math.Max(Math.Min(b, t.All), Math.Min(.5, t.All)); t.From = Splice.Door(t.Doors, Math.Max(0, Math.Min(a, t.To - .5))); bars[0].Value = t.From; bars[1].Value = t.To; moving = false; tell(); if (t.Look != null) { t.Look.Ask(0, t.From); t.Look.Ask(1, Math.Max(0, t.To - .05)); } };
            for (int i = 0; i < 2; i++)
            {
                int side = i; StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 0, 14, 0); Border p = pics[i] = new Border(); p.CornerRadius = new CornerRadius(12); p.Height = 200; p.SizeChanged += delegate { double tall = Math.Round(p.ActualWidth * 9 / 16); if (tall > 0 && Math.Abs(p.Height - tall) > 1) p.Height = tall; }; if (example) p.Background = Track(i == 0 ? .3 : .7); else p.SetResourceReference(Border.BackgroundProperty, "Track"); TextBlock none = Small(Lang.T("Este computador não mostra a imagem deste vídeo, mas o corte funciona do mesmo jeito.")); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(20); none.VerticalAlignment = VerticalAlignment.Center; none.TextAlignment = TextAlignment.Center; none.Visibility = Visibility.Collapsed; p.Child = none; s.Children.Add(p); TextBlock w = says[i] = Label_("", 15); w.Margin = new Thickness(0, 9, 0, 3); s.Children.Add(w); Slider bar = bars[i] = new Slider(); bar.Maximum = t.All; bar.SmallChange = i == 0 ? 2 : .5; bar.LargeChange = 10; AutomationProperties.SetName(bar, i == 0 ? Lang.T("Começo do corte") : Lang.T("Fim do corte")); s.Children.Add(bar); two.Children.Add(s);
                bar.ValueChanged += delegate { if (moving) return; if (side == 0) set(bar.Value, Math.Max(t.To, bar.Value + .5)); else set(Math.Min(t.From, bar.Value - .5), bar.Value); };
            }
            result.Margin = new Thickness(0, 16, 0, 3); all.Children.Add(result); all.Children.Add(about); WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 14, 0, 0); save = Strong_(Lang.T("Guardar o corte"), delegate { if (example) return; double a = t.From, b = t.To; string f = t.Of.File; Untrim_(false); Busy_(Lang.T("Cortando o vídeo."), delegate(Func<double, bool> step) { string made = Splice.Cut(f, a, b, step); return made == null ? null : Lang.T("Corte guardado: ") + Path.GetFileName(made) + "."; }); }); row.Children.Add(save);
            foreach (int last_ in new int[] { 15, 30, 60 }) { int n = last_; if (t.All > n + 2) row.Children.Add(Act(string.Format(Lang.T("Últimos {0} s"), n), delegate { set(t.All - n, t.All); })); } row.Children.Add(Act(Lang.T("Desistir"), delegate { Untrim_(true); })); foreach (UIElement e in row.Children) ((Button)e).Margin = new Thickness(0, 0, 9, 0); all.Children.Add(row); t.Shown = show; set(t.From, t.To); show(-1); return Slab_(all);
        }
        sealed class UniformGrid_ : System.Windows.Controls.Primitives.UniformGrid { public UniformGrid_() { Rows = 1; } }

        // ---- choosing many
        void Pick__(Reel_ r) { if (!picked.Remove(r.File)) picked.Add(r.File); dropping = false; ReelGrid(); }
        void Unpick_() { marking = dropping = false; picked.Clear(); }
        List<Reel_> Picked_() { List<Reel_> l = reels == null ? new List<Reel_>() : reels.FindAll(delegate(Reel_ r) { return picked.Contains(r.File); }); l.Sort(delegate(Reel_ a, Reel_ b) { return a.When.CompareTo(b.When); }); return l; }
        /// The mark over a picture that can be chosen.
        void Mark__(Border pic, Reel_ r) { bool on = picked.Contains(r.File); TextBlock g = Symbol(on ? "\uE73E" : "", null); g.Width = double.NaN; g.FontSize = 13; g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; Border b = new Border(); b.Width = b.Height = 26; b.CornerRadius = new CornerRadius(13); b.BorderThickness = new Thickness(2); b.BorderBrush = Brushes.White; b.HorizontalAlignment = HorizontalAlignment.Right; b.VerticalAlignment = VerticalAlignment.Top; b.Margin = new Thickness(10); b.Child = g; if (on) { b.SetResourceReference(Border.BackgroundProperty, "Accent"); g.SetResourceReference(TextBlock.ForegroundProperty, "OnAccent"); } else b.Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)); Grid both = new Grid(); UIElement was = pic.Child; pic.Child = null; if (was != null) both.Children.Add(was); both.Children.Add(b); pic.Child = both; }
        /// What can be done with the ones chosen.
        Border Chosen_()
        {
            List<Reel_> l = Picked_(); long n = 0; int films = 0; foreach (Reel_ r in l) { n += r.Bytes; if (!r.Photo) films++; } DockPanel d = new DockPanel(); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center;
            if (reelBusy != null) { Button stop = Act(Lang.T("Parar"), delegate { reelStop = true; }); stop.VerticalAlignment = VerticalAlignment.Center; stop.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(stop, Dock.Right); d.Children.Add(stop); TextBlock t = Label_(reelBusy, 15); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t); reelMeter = new Meter(); reelMeter.Height = 8; reelMeter.Margin = new Thickness(0, 9, 0, 2); reelMeter.Set(reelDone, "Text"); s.Children.Add(reelMeter); d.Children.Add(s); return Slab_(d); }
            StackPanel act; if (dropping) { Button yes = Strong_(Lang.T("Mandar para a Lixeira"), ThrowMany_), no = Act(Lang.T("Ficar"), delegate { dropping = false; ReelGrid(); }); act = Side(yes, no); } else { Button join = Strong_(Lang.T("Juntar"), Join_), del = Act(Lang.T("Apagar"), delegate { dropping = true; ReelGrid(); }), end = Act(Lang.T("Desistir"), delegate { Unpick_(); ReelGrid(); }); join.IsEnabled = films > 1 && films == l.Count; del.IsEnabled = l.Count > 0; act = Side(join, del, end); } act.VerticalAlignment = VerticalAlignment.Center; act.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(act, Dock.Right); d.Children.Add(act);
            TextBlock big = Label_(dropping ? string.Format(Lang.T("Mandar {0} para a Lixeira?"), Count(l.Count, "arquivo", "arquivos")) : l.Count == 0 ? Lang.T("Toque no que quer escolher") : Count(l.Count, "escolhido", "escolhidos") + ", " + Drawer.Size(n), 15); AutomationProperties.SetLiveSetting(big, AutomationLiveSetting.Polite); s.Children.Add(big); s.Children.Add(Small(dropping ? Lang.T("Dá para trazer de volta pela Lixeira do Windows.") : films < l.Count ? Lang.T("Fotos dá para apagar. Só vídeos se juntam.") : Lang.T("Juntar põe um depois do outro, do mais antigo para o mais novo, em um vídeo novo."))); d.Children.Add(s); return Slab_(d);
        }
        void Join_() { if (example) return; List<string> l = Picked_().ConvertAll<string>(delegate(Reel_ r) { return r.File; }); if (l.Count < 2) return; Unpick_(); Busy_(string.Format(Lang.T("Juntando {0} vídeos."), l.Count), delegate(Func<double, bool> step) { string made = Splice.Join(l, step); return made == null ? null : Lang.T("Vídeo novo: ") + Path.GetFileName(made) + "."; }); }
        void ThrowMany_() { if (example) return; List<Reel_> l = Picked_(); int done = 0; foreach (Reel_ r in l) { if (!Reels.Mine(T.Home, r.File) || !Shift.Bin(r.File)) continue; done++; reelPics.Remove("428|" + r.File); reelPics.Remove("960|" + r.File); reels.Remove(r); } Unpick_(); reelDid = done == l.Count ? string.Format(Lang.T("Mandei {0} para a Lixeira."), Count(done, "arquivo", "arquivos")) : string.Format(Lang.T("Mandei {0} de {1} para a Lixeira. Os outros podem estar abertos em outro programa."), done, l.Count); ReelGrid(); }
        /// Work with files, away from the window, that can be stopped.
        void Busy_(string say, Func<Func<double, bool>, string> job)
        {
            if (reelBusy != null) return; reelBusy = say; reelDone = 0; reelStop = false; reelDid = null; ReelGrid(); ThreadPool.QueueUserWorkItem(delegate { string end; try { end = job(delegate(double part) { reelDone = part; Window.Dispatcher.BeginInvoke(new Action(delegate { if (reelMeter != null && reelBusy != null) reelMeter.Set(part, "Text"); })); return !reelStop; }) ?? Lang.T("Parei. Nada foi mudado."); } catch (TapeTrouble e) { end = e.Message; } catch (IOException) { end = Lang.T("O disco não deixou guardar o vídeo novo. O original continua inteiro."); } catch (UnauthorizedAccessException) { end = Lang.T("O Windows não deixou escrever na pasta das gravações."); } catch (OutOfMemoryException) { end = Lang.T("Faltou memória para juntar tudo. Escolha menos vídeos."); }
                Window.Dispatcher.BeginInvoke(new Action(delegate { reelBusy = null; reelMeter = null; reelDid = end; ReelGrid(); ReadReels(); })); });
        }
    }
}
