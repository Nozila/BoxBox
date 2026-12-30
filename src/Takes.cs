using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace BoxBox
{
    sealed partial class Ui
    {
        /// The window with the sample in it, in the middle of the screen, used by nobody: somebody else films the screen meanwhile. Each thing it does is written with the
        /// moment it was asked for, in the clock that the whole computer shares, so the pictures can be counted from there. Only on a borrowed computer: it covers the screen.
        int Takes_(string file, string what)
        {
            Only(); List<string> said = new List<string>(); Queue<KeyValuePair<int, KeyValuePair<string, Action>>> todo = new Queue<KeyValuePair<int, KeyValuePair<string, Action>>>(); Action<int, string, Action> then = delegate(int wait, string name, Action go) { todo.Enqueue(new KeyValuePair<int, KeyValuePair<string, Action>>(wait, new KeyValuePair<string, Action>(name, go))); };
            if (what == "pagina") { then(2500, "computador", delegate { Page("machine"); }); then(2000, "biblioteca", delegate { Page("games"); }); then(2000, "agora", delegate { Page("now"); }); then(2000, "fim", delegate { }); }
            else { rehearsed_ = true; /* as in the program: the menu made ready before the click */ then(6000, "abrir", delegate { Toggle_("games"); }); then(1500, "computador", delegate { Open_("pc"); }); then(1500, "dia", delegate { Open_("day"); }); then(1500, "favoritos", delegate { Open_("mine"); }); then(1500, "fechar", delegate { Close_(); }); then(1500, "fim", delegate { }); }
            Glide.Still = Glide.Playing = false; Glide.Forget(); Window.WindowStartupLocation = WindowStartupLocation.CenterScreen; DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Input); Action next = delegate { if (todo.Count == 0) { File.WriteAllLines(file, said.ToArray()); Window.Close(); return; } t.Interval = TimeSpan.FromMilliseconds(todo.Peek().Key); t.Start(); };
            t.Tick += delegate { t.Stop(); KeyValuePair<string, Action> now = todo.Dequeue().Value; long at = Stopwatch.GetTimestamp(); now.Value(); said.Add(now.Key + " " + at + " " + (Stopwatch.GetTimestamp() - at) * 1000 / Stopwatch.Frequency); next(); };
            bool begun = false; Window.ContentRendered += delegate { if (begun) return; begun = true; next(); }; Page("now"); Window.Closed += delegate { Window.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }; Window.Show(); Window.Activate(); Dispatcher.Run(); return said.Count > 0 ? 0 : 1;
        }
        bool rehearsed_; /// How long the menu takes to answer a click, the first time and the ones after it: in a window outside the screen, with the sample in it, by the same way a click goes. With the work done before, or without it, so that the two can be compared on the same computer.
        int Opens_(string file, bool ready)
        {
            Only(); Glide.Allowed = delegate { return true; }; Glide.Still = Glide.Playing = false; Glide.Forget(); rehearsed_ = ready; Window.WindowStartupLocation = WindowStartupLocation.Manual; Window.Left = -9000; Window.Top = 100; Window.ShowActivated = false; Window.ShowInTaskbar = false; Page("now"); Window.Show(); List<string> said = new List<string>();
            Action<int> run = delegate(int ms) { DispatcherFrame f = new DispatcherFrame(); DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Background); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); };
            List<double> frames = new List<double>(); Stopwatch w = new Stopwatch(); double grown = -1, full = -1, last = 0; EventHandler look = delegate { double at = w.Elapsed.TotalMilliseconds; if (at - last < .5) return; frames.Add(at - last); last = at; if (grown < 0 && Capsule.ActualHeight > Shut__ + 2) grown = at; if (full < 0 && leaves.Exists(delegate(Leaf_ x) { return x.Cell.Visibility == Visibility.Visible; })) full = at; };
            run(1500); if (ready) { Ready_(); for (int i = 0; i < 300 && !aheadDone_; i++) run(200); said.Add(aheadDone_ ? "preparo: " + aheadCount_ + " pedaços, " + aheadTime_.ToString("0") + " ms ao todo, o mais longo com " + aheadMost_.ToString("0.0") + " ms (" + aheadAt_ + ")" : "o preparo não terminou"); run(300); } double[] first = null, most = null; System.Windows.Media.CompositionTarget.Rendering += look; try
            {
                foreach (string id in new string[] { "mine", "games", "pc", "day" }) for (int i = 0; i < 4; i++)
                {
                    frames.Clear(); grown = full = -1; last = 0; w.Restart(); Toggle_(id); run(600); frames.Sort(); double[] got = new double[] { grown, full, frames.Count == 0 ? -1 : frames[frames.Count - 1] }; said.Add(id + " " + (i + 1) + ": painel aos " + got[0].ToString("0") + " ms, cartões aos " + got[1].ToString("0") + " ms, quadro mais longo " + got[2].ToString("0") + " ms");
                    if (id == "mine") { if (i == 0) first = got; else if (most == null || got[1] > most[1]) most = got; } Close_(); run(500);
                }
            }
            finally { System.Windows.Media.CompositionTarget.Rendering -= look; }
            bool bad = ready && (!aheadDone_ || first[1] > most[1] * 1.5 + 34); if (ready) said.Add(bad ? "a primeira abertura ainda é mais lenta que as outras" : "a primeira abertura é como as outras"); File.WriteAllLines(file, said.ToArray()); Window.Close(); return bad ? 1 : 0;
        }
    }
}
