using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What is worth changing in this computer, with the measurement behind it. Every button only opens the place where the person decides.
    sealed partial class Ui
    {
        BoxBox.Rig rig; bool rigged, rigLost; string shownAdvice;
        internal static bool Body_On; /* the computer beside the title of Advice: off until it is approved */
        void AdviceBody_()
        {
            Decorator at = Get<Decorator>("AdviceBody"); string kind = Chassis.Now.Kind; bool on = Body_On && (kind == "notebook" || kind == "desktop" || kind == "aio" || kind == "mini"); at.Visibility = If(on); if (!on || at.Tag as string == kind) return; at.Tag = kind;
            Body3 b = new Body3(kind); b.Height = 104; b.Width = 168; b.Tyre.Dress(Form.Get(config.Shape), Palette.Get(config.Palette).For(true)); AutomationProperties.SetName(b, Chassis.Name(kind)); at.Child = b;
        }
        void Advice_()
        {
            AdviceBody_();
            if (example) { rig = SampleRig(); if (checks == null) checks = new List<Check>(); } else { if (checks == null) LookAround(); if (rig == null && !rigged) { rigged = true; ThreadPool.QueueUserWorkItem(delegate { BoxBox.Rig found = null; try { found = BoxBox.Rig.Here(); } catch (Exception) { found = new BoxBox.Rig(); } Window.Dispatcher.BeginInvoke(new Action(delegate { rigLost = found.Cpu == "" && found.Gpu == ""; rig = found; shownAdvice = null; if (page == "advice") Advice_(); })); }); } }
            StackPanel left = Get<StackPanel>("AdviceLeft"); bool waiting = rig == null || checks == null || Waits_; if (Fails_) rigLost = true; string key = waiting + "|" + rigLost + checksLost + bookLost + bookSeen + bookStamp + "|" + (checks == null ? -1 : checks.Count) + config.FanMode + config.GpuTune + config.GpuOffset + config.Ceiling + config.Thermostat + Moment_.ToString("ddHH"); if (key == shownAdvice) return; shownAdvice = key; left.Children.Clear();
            Reach_(null); ReachAt_(Get<StackPanel>("AdviceFine"), 0); if (waiting) { Say("AdviceText", Lang.T("Olhando as peças deste computador.")); Say("AdviceTitle", Lang.T("Lendo as peças e as partidas")); WayAdvice_(left, null, true); return; }
            if (example && staged_ == "vazio") book = new Book(); if (example) SampleRaces_(); Sommelier r = Sommelier.Make(rig, book, config, checks, last.Ready, Moment_); if (example && staged_ == "certo") r.Tips.Clear(); if (example && staged_ == "muitos") SampleTips_(r); int worth = r.Tips.FindAll(delegate(Tip x) { return x.Kind == "try"; }).Count; Say("AdviceTitle", r.Hours < Sommelier.Enough && worth == 0 ? Lang.T("Ainda conhecendo o seu uso") : worth == 0 ? Lang.T("Nada para mudar agora") : worth == 1 ? Lang.T("1 coisa vale testar") : worth + Lang.T(" coisas valem testar")); Say("AdviceText", r.Hours < Sommelier.Enough ? r.Headline() : worth > 1 ? Lang.T("Comece pelo 1. Nada é mudado sem você.") : Lang.T("Nada é mudado sem você."));
            WayAdvice_(left, r, false); Reach_(r);
        }
        static readonly string[][] reaches = { new string[] { "ready", "\uE73E", Lang.T("Tudo o que o próprio Box Box consegue ajustar.") }, new string[] { "other", "\uE8A7", Lang.T("Existe, mas quem muda é a BIOS ou o programa do fabricante.") }, new string[] { "no", "\uE711", Lang.T("O que esta placa ou este modelo não deixam mudar.") } }; readonly Dictionary<string, Tucked> reached = new Dictionary<string, Tucked>(); StackPanel reachRack; int[] reachCount = new int[3];
        /// The whole list of what can be changed is a reference, not an advice: it stays folded, with how many there are in sight.
        void Reach_(Sommelier r)
        {
            if (reachRack == null) { reachRack = Rack_(Get<StackPanel>("AdviceFine"), Lang.T("O que dá para mudar neste computador"), null); for (int i = 0; i < 3; i++) { int at = i; StackPanel body = new StackPanel(); reached[reaches[i][0]] = Tuck_(reachRack, "reach-" + reaches[i][0], reaches[i][1], reaches[i][2], delegate { return Count(reachCount[at], Lang.T("ajuste"), Lang.T("ajustes")); }, body); } }
            for (int i = 0; i < 3; i++) { string kind = reaches[i][0]; Tucked x = reached[kind]; StackPanel s = (StackPanel)x.Body; s.Children.Clear(); List<Reachable> of = r == null ? new List<Reachable>() : r.All.FindAll(delegate(Reachable y) { return y.State == kind; }); reachCount[i] = of.Count; x.Row.Visibility = If(of.Count > 0); foreach (Reachable y in of) { FrameworkElement one = Words_(y.Name, "!" + y.Text); one.Margin = new Thickness(0, 6, 0, 6); s.Children.Add(one); } } Tucks_();
        }
        /// The list is about the computer, so it stays under it; with nothing to say about the computer yet, it is at the end of the page.
        void ReachAt_(Panel to, double gap) { Border b = (Border)reachRack.Tag; Panel at = b.Parent as Panel; if (at != null) at.Children.Remove(b); b.Margin = new Thickness(0, gap, 0, 0); to.Children.Add(b); }
        static string TipKind(Tip t) { return t.Kind == "wait" ? Lang.T("Espere") : t.Kind == "good" ? Lang.T("Já em uso") : t.Kind == "tested" ? Lang.T("Testado, não rendeu") : Lang.T("Vale testar"); }
        void Fact(StackPanel to, string name, string value) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 5); TextBlock n = Small(name); n.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(n); TextBlock v = new TextBlock(); v.Text = value; v.TextAlignment = TextAlignment.Right; v.TextWrapping = TextWrapping.Wrap; d.Children.Add(v); to.Children.Add(d); }
        static BoxBox.Rig SampleRig() { BoxBox.Rig r = new BoxBox.Rig(); r.Maker = Grand ? "ASUS" : "Lua Torta"; r.Model = Grand ? "System Product Name" : "Modelo 15"; r.Cpu = Grand ? "AMD Ryzen 7 9800X3D 8-Core Processor" : "AMD Ryzen 7 5800H"; r.Gpu = Grand ? "NVIDIA GeForce RTX 5090" : "NVIDIA GeForce RTX 3060 Laptop GPU"; r.Card = "nvidia"; r.Laptop = !Grand; r.Known = !Grand; r.Video = Grand ? 32 : 6; return r; }
    }
}
