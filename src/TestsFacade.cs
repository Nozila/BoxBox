using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace BoxBox
{
    static partial class Tests
    {
        static string Heard_(AutomationPeer p) { List<string> l = new List<string>(); Hear_(p, l); l.Sort(StringComparer.Ordinal); return string.Join(" ", l.ToArray()); }
        static void Hear_(AutomationPeer p, List<string> to) { List<AutomationPeer> all = p.GetChildren(); if (all != null) foreach (AutomationPeer x in all) { ButtonAutomationPeer b = x as ButtonAutomationPeer; if (b != null) to.Add(b.GetName()); else Hear_(x, to); } }
        static ScrollViewer Leafed_(string name) { ScrollViewer s = new ScrollViewer(); Button b = new Button(); AutomationProperties.SetName(b, name); s.Content = b; return s; }
        /// A real window, outside the screen and never in front: whoever reads the screen gets the page in sight, and the other one only after it is turned to.
        internal static void Fronts_()
        {
            Facade f = new Facade(); f.WindowStartupLocation = WindowStartupLocation.Manual; f.Left = f.Top = -30000; f.Width = f.Height = 300; f.ShowActivated = f.ShowInTaskbar = false; Grid g = new Grid(); ScrollViewer one = Leafed_("um"), two = Leafed_("dois"); two.Visibility = Visibility.Collapsed; g.Children.Add(one); g.Children.Add(two); f.Content = g;
            try
            {
                f.Show(); Wait_(60); AutomationPeer p = UIElementAutomationPeer.CreatePeerForElement(f); Check("leitor de tela: só a página à vista (" + Heard_(p) + ")", Heard_(p) == "um" && p.GetClassName() == "Window");
                one.Visibility = Visibility.Collapsed; two.Visibility = Visibility.Visible; Wait_(120); Check("leitor de tela: trocou de página, trocou o que é lido (" + Heard_(p) + ")", Heard_(p) == "dois");
                one.Visibility = Visibility.Visible; Wait_(120); Check("leitor de tela: as duas à vista, as duas lidas (" + Heard_(p) + ")", Heard_(p) == "dois um");
                g.Children.Remove(one); f.UpdateLayout(); two.Visibility = Visibility.Collapsed; Wait_(120); Check("leitor de tela: nada à vista, nada lido (" + Heard_(p) + ")", Heard_(p) == "");
            }
            finally { f.Close(); }
        }
    }
}
