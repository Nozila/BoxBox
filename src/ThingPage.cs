using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The window: what can be done with one device of the house, inside its own row.
    sealed partial class Ui
    {
        string thingNote; int thingMark; bool thingBusy; readonly Dictionary<string, int> loudness = new Dictionary<string, int>(); readonly Dictionary<string, List<Switch_>> lamps_ = new Dictionary<string, List<Switch_>>();
        string MoreKey() { return thingMark + "|" + thingNote + thingBusy; }
        /// Something asked of a device, away from the window. What goes wrong is said in its row.
        void Thing_(Thing t, Func<string> what) { if (example || thingBusy) return; thingBusy = true; thingNote = null; ThreadPool.QueueUserWorkItem(delegate { string say; try { say = what(); } catch (HomeTrouble e) { say = e.Message; } catch (UriFormatException) { say = Lang.T("O aparelho não respondeu. Ele está ligado?"); } catch (Exception e) { say = Broke_(e); } /* what a stranger answers never closes the window */ Window.Dispatcher.BeginInvoke(new Action(delegate { thingBusy = false; if (openThing == t.Id) thingNote = say; thingMark++; NetFill(); })); }); NetFill(); }
        /// The row was opened: asks how it is now. Only the ones that answer without showing anything on a screen.
        void Meet_(Thing t)
        {
            if (!t.Here) return; string way = Smart.Way(t); if (way != null && !Smart.Waits(t)) Thing_(t, delegate { List<Switch_> l = Smart.List(t); lock (lamps_) lamps_[t.Id] = l; return null; }); else if (Array.IndexOf(Telly.Can(t), "volume") >= 0 && t.Door("lg") == null) Thing_(t, delegate { int v; Telly.Do(t, "volume", -1, out v); lock (loudness) loudness[t.Id] = v; return null; });
        }
        void Doors_(StackPanel to, Thing t)
        {
            if (t.Kind == "camera" || t.Kind == "maybe") { Button see = Act(Lang.T("Ver esta câmera"), delegate { if (example) return; camAt = t.Ip; camDoor = t.Door("onvif"); camName = t.Nick ?? t.Name; camUser = null; camNew = true; camNote = null; shownCams = null; Page("cams"); }); see.HorizontalAlignment = HorizontalAlignment.Left; see.Margin = new Thickness(0, 6, 0, 4); to.Children.Add(see); }
            if (t.Here) Remote_(to, t); Lend_(to, t); string way = Smart.Way(t); if (way != null && t.Here) Lamps_(to, t); string more = way == null ? Honest_(t) : null; if (more != null) to.Children.Add(Note_(more, null)); if (thingNote != null) to.Children.Add(Note_(thingNote, "Hot"));
        }
        /// What is seen but cannot be commanded from here, and what does it instead.
        internal static string Honest_(Thing t)
        {
            if (t.Kind == "echo" || t.Kind == "amazon") return Lang.T("A Amazon não dá a um programa de computador um jeito oficial de mandar no Echo. Aqui eu mostro se ele está na rede; para controlar, ligue ao Home Assistant e depois a ele em Ajustes, Conexões.");
            if ((t.Model ?? "").StartsWith("AudioAccessory")) return Lang.T("O HomePod só aceita comandos dos aparelhos da Apple. Aqui eu mostro se ele está na rede.");
            if (t.Door("matter") != null || t.Door("hap") != null) return Lang.T("Ele já pertence a uma central, como o Apple Casa ou o Google Home, e só obedece a ela. Pelo Home Assistant, o Box Box também controla."); return null;
        }
        void Remote_(StackPanel to, Thing t)
        {
            string[] can = Telly.Can(t); if (can.Length == 0) return; WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 8, 0, 0); foreach (string x in can)
            {
                string what = x; if (what == "volume") { int now; bool known; lock (loudness) known = loudness.TryGetValue(t.Id, out now) && now >= 0; if (example) { now = 30; known = true; } for (int s = -5; s <= 5; s += 10) { int by = s; Button b = Chip(by < 0 ? Lang.T("Volume −") : Lang.T("Volume +"), delegate { Thing_(t, delegate { int v; bool had; lock (loudness) had = loudness.TryGetValue(t.Id, out v) && v >= 0; if (!had) Telly.Do(t, "volume", -1, out v); if (v < 0) throw new HomeTrouble(Lang.T("O aparelho não disse em que volume está.")); Telly.Do(t, "volume", Math.Max(0, Math.Min(100, v + by)), out v); lock (loudness) loudness[t.Id] = v; return null; }); }); if (by > 0 && known) { TextBlock n = Small(now + "%"); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(0, 0, 7, 7); w.Children.Add(n); } w.Children.Add(b); } continue; }
                Button c = Chip(Telly.Name(what), delegate { Thing_(t, delegate { int v; return Telly.Do(t, what, -1, out v); }); }); AutomationProperties.SetName(c, Telly.Name(what) + ", " + t.Title); w.Children.Add(c);
            }
            to.Children.Add(w); if ((t.Door("samsung") != null || t.Door("lg") != null) && Pockets.Get(Telly.Slot, t.Id) == null) to.Children.Add(Note_(Lang.T("No primeiro toque, a TV pergunta na tela dela se este computador pode. Aceite por lá."), null));
        }
        void Lamps_(StackPanel to, Thing t)
        {
            if (Smart.Guards(t)) { to.Children.Add(Note_(Smart.Shut, null)); return; }
            if (!example && Smart.Vague(t)) { to.Children.Add(Note_(Smart.Unsure(t) + Lang.T(" Se não abrir nem fechar a casa, libere uma vez."), "Hot")); Button free = Act(Lang.T("Não é portão, pode usar"), delegate { if (Saved_(Smart.Allow(t.Id))) { t.Sure = true; Meet_(t); } thingMark++; NetFill(); }); free.HorizontalAlignment = HorizontalAlignment.Left; free.Margin = new Thickness(0, 4, 0, 4); AutomationProperties.SetName(free, Lang.T("Não é portão, pode usar") + ", " + t.Title); to.Children.Add(free); return; }
            if (!example && Smart.Waits(t)) { to.Children.Add(Note_(Smart.Way(t) == "nanoleaf" ? Lang.T("Segure o botão de ligar no Nanoleaf por 5 segundos até piscar e tente de novo.") : thingBusy ? Lang.T("Aperte agora o botão redondo da ponte Hue. Espero até 30 segundos.") : Lang.T("Toque em Ligar e aperte o botão redondo da ponte Hue. Eu espero até 30 segundos."), null)); Button go = Act(Lang.T("Ligar", "connect"), delegate { Thing_(t, delegate { string bad = Smart.Pair(t, 30, delegate(int ms) { System.Threading.Thread.Sleep(ms); }); if (bad != null) return bad; List<Switch_> all = Smart.List(t); lock (lamps_) lamps_[t.Id] = all; return null; }); }); go.IsEnabled = !thingBusy; go.HorizontalAlignment = HorizontalAlignment.Left; to.Children.Add(go); return; }
            List<Switch_> l; lock (lamps_) if (!lamps_.TryGetValue(t.Id, out l)) l = example ? new List<Switch_> { new Switch_ { Id = "0", Name = t.Title, On = true, Bright = 60 } } : new List<Switch_>(); if (l.Count == 0 && thingNote == null) to.Children.Add(Note_(thingBusy ? Lang.T("Perguntando ao aparelho.") : Lang.T("Ele respondeu sem nenhuma lâmpada ou tomada para ligar. Se você colocou uma agora, feche e abra esta linha."), null)); foreach (Switch_ x in l)
            {
                Switch_ s = x; Action<bool, int> set = delegate(bool on, int bright) { Thing_(t, delegate { Smart.Set(t, s.Id, on, bright); List<Switch_> all = Smart.List(t); lock (lamps_) lamps_[t.Id] = all; return null; }); }; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 6, 0, 0); StackPanel side = new StackPanel(); side.Orientation = Orientation.Horizontal; DockPanel.SetDock(side, Dock.Right);
                if (s.On && s.Bright > 0) foreach (int p in new int[] { 25, 50, 100 }) { int to_ = p; Button b = Chip(to_ + "%", delegate { set(true, to_); }); AutomationProperties.SetName(b, s.Name + ", " + to_ + "%"); side.Children.Add(b); } Button turn = Chip(s.On ? Lang.T("Desligar") : Lang.T("Ligar"), delegate { set(!s.On, -1); }); AutomationProperties.SetName(turn, (s.On ? Lang.T("Desligar") : Lang.T("Ligar")) + " " + s.Name); side.Children.Add(turn); d.Children.Add(side); TextBlock n = Small(s.Name + ": " + (s.On ? s.Bright > 0 ? Lang.T("ligado em ") + s.Bright + "%" : Lang.T("ligado") : Lang.T("desligado"))); n.VerticalAlignment = VerticalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(n); to.Children.Add(d);
            }
        }
    }
}
