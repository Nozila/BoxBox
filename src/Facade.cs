using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Threading;

namespace BoxBox
{
    /// The window, telling who reads the screen only about what is on it. WPF also hands over what is hidden, and here that is every page that was ever opened: thousands of pieces,
    /// seconds for each reading, and a reading that fails because the page in sight changes meanwhile.
    public class Facade : Window
    {
        protected override AutomationPeer OnCreateAutomationPeer() { return new FacadePeer(this); }
    }

    sealed class FacadePeer : WindowAutomationPeer
    {
        readonly List<UIElement> watched = new List<UIElement>(); bool due;
        public FacadePeer(Window w) : base(w) { }
        protected override List<AutomationPeer> GetChildrenCore()
        {
            foreach (UIElement e in watched) e.IsVisibleChanged -= Turned; watched.Clear(); List<AutomationPeer> all = base.GetChildrenCore(); if (all == null) return null; bool shown = Owner.IsVisible;
            return all.FindAll(delegate(AutomationPeer p) { UIElementAutomationPeer u = p as UIElementAutomationPeer; if (u == null) return true; u.Owner.IsVisibleChanged += Turned; watched.Add(u.Owner); return !shown || u.Owner.IsVisible; });
        }
        /// A change of page turns many of them at once: the list is made again only after all of it.
        void Turned(object sender, DependencyPropertyChangedEventArgs e) { if (due) return; due = true; Owner.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { due = false; ResetChildrenCache(); })); }
    }
}
