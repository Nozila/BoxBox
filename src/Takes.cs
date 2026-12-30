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
            else { then(2500, "abrir", delegate { Toggle_("games"); }); then(1500, "computador", delegate { Open_("pc"); }); then(1500, "dia", delegate { Open_("day"); }); then(1500, "favoritos", delegate { Open_("mine"); }); then(1500, "fechar", delegate { Close_(); }); then(1500, "fim", delegate { }); }
            Glide.Still = Glide.Playing = false; Glide.Forget(); Window.WindowStartupLocation = WindowStartupLocation.CenterScreen; DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Input); Action next = delegate { if (todo.Count == 0) { File.WriteAllLines(file, said.ToArray()); Window.Close(); return; } t.Interval = TimeSpan.FromMilliseconds(todo.Peek().Key); t.Start(); };
            t.Tick += delegate { t.Stop(); KeyValuePair<string, Action> now = todo.Dequeue().Value; long at = Stopwatch.GetTimestamp(); now.Value(); said.Add(now.Key + " " + at + " " + (Stopwatch.GetTimestamp() - at) * 1000 / Stopwatch.Frequency); next(); };
            bool begun = false; Window.ContentRendered += delegate { if (begun) return; begun = true; next(); }; Page("now"); Window.Closed += delegate { Window.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }; Window.Show(); Window.Activate(); Dispatcher.Run(); return said.Count > 0 ? 0 : 1;
        }
    }
}
