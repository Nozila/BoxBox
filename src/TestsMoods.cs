using System;
using System.Collections.Generic;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static readonly Mood[] every_ = (Mood[])Enum.GetValues(typeof(Mood));
        /// Each face is another one also where it is smallest, and none of the ones for something wrong looks like a party.
        static void Faces_()
        {
            string near = "", nameless = "", gay = ""; Skin k = Palette.All[0].Dark; HashSet<string> names = new HashSet<string>(); for (int i = 0; i < every_.Length; i++) { for (int j = i + 1; j < every_.Length; j++) { int far = MarkSheet.Apart(24, every_[i], every_[j]); if (far < 8) near += " " + every_[i] + "=" + every_[j] + " (" + far + ")"; } if (Moods.Name(every_[i]) == "" || Moods.When(every_[i]) == "" || !names.Add(Moods.Name(every_[i]))) nameless += " " + every_[i]; }
            Check("cada expressão se distingue a 24 px, sem contar a cor da faixa" + near, near == ""); Check("toda expressão tem nome e quando aparece" + nameless, nameless == ""); foreach (Mood m in new Mood[] { Mood.Sheepish, Mood.Hurt, Mood.Startled, Mood.Doubt, Mood.Wary, Mood.Hot, Mood.Tired }) if (k.Band(m) == k.Band(Mood.Better) || k.Band(m) == k.Band(Mood.Record)) gay += " " + m; Check("cara de erro nunca usa a cor de coisa boa" + gay, gay == "");
        }
        /// From one to another, by hand, at the pace of the clock: it arrives, it can be interrupted, and then it stands still.
        static void Passing_()
        {
            string wrong = "", busy = ""; int cut = 0, most = 0; Exception bad = null; Thread ui = new Thread(delegate()
            {
                try
                {
                    foreach (Mood m in every_)
                    {
                        Face f = new Face(); f.Width = f.Height = 108; f.Measure(new System.Windows.Size(108, 108)); f.Arrange(new System.Windows.Rect(0, 0, 108, 108)); f.Mood_(Mood.Thinking); double t = 0; while (t < 1.2) f.Move(t += .033); f.Mood_(m); while (t < 1.29) f.Move(t += .033); f.Mood_(Mood.Calm); f.Mood_(m); while (t < 3) f.Move(t += .033); if (f.Shown != m) wrong += " " + m; int was = f.Draws; double from = t; while (t < from + 6) f.Move(t += .033); double each = (f.Draws - was) / 6.0; most = Math.Max(most, (int)Math.Ceiling(each)); if (each > 16) busy += " " + m + " (" + each.ToString("0") + ")";
                    }
                    Face quick = new Face(); quick.Width = quick.Height = 108; quick.Measure(new System.Windows.Size(108, 108)); quick.Arrange(new System.Windows.Rect(0, 0, 108, 108)); double at = 0; foreach (Mood m in every_) { quick.Mood_(m); quick.Move(at += .033); } quick.Mood_(Mood.Proud); while (at < 3) quick.Move(at += .033); cut = quick.Shown == Mood.Proud ? 1 : 0;
                }
                catch (Exception e) { bad = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(60000);
            Check("toda expressão chega, mesmo interrompida no meio" + wrong + (bad == null ? "" : ": " + bad), ended && bad == null && wrong == ""); Check("trocar de expressão a cada quadro termina na última", cut == 1); Check("nenhuma desenha sem parar, a que mais desenha faz " + most + " por segundo" + busy, busy == "");
        }
        /// Out of sight, a change of mood draws nothing until somebody can see it, and without animations it is only another still face.
        static void Unseen_()
        {
            Exception bad = null; int hidden = -1, seen = -1, still = -1; Thread ui = new Thread(delegate()
            {
                try
                {
                    System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; System.Windows.Interop.HwndSourceParameters p = new System.Windows.Interop.HwndSourceParameters("BoxBox.Teste.Escondido", 200, 200); p.WindowStyle = 0; using (System.Windows.Interop.HwndSource s = new System.Windows.Interop.HwndSource(p))
                    {
                        System.Windows.Controls.Grid g = new System.Windows.Controls.Grid(); Face f = new Face(); f.Width = f.Height = 104; g.Children.Add(f); s.RootVisual = g; g.UpdateLayout(); f.Visibility = System.Windows.Visibility.Hidden; int from = f.Draws; foreach (Mood m in every_) f.Mood = m; f.Mood = Mood.Proud; Wait_(200); hidden = f.Draws - from; from = f.Draws; f.Visibility = System.Windows.Visibility.Visible; Wait_(50); seen = f.Shown == Mood.Proud ? f.Draws - from : -2; from = f.Draws; f.Mood = Mood.Thinking; Wait_(1600); still = f.Shown == Mood.Thinking ? f.Draws - from : -2;
                    }
                }
                catch (Exception e) { bad = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(20000); Check("escondido, mudar de expressão não desenha nada (" + hidden + ") e ao aparecer desenha uma vez (" + seen + ")" + (bad == null ? "" : ": " + bad), ended && bad == null && hidden == 0 && seen == 1); Check("sem animações, trocar é um desenho só (" + still + ")", still == 1);
        }
    }
}
