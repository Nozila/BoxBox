using System;
using System.Collections.Generic;
using System.Threading;

namespace BoxBox
{
    /// What the agent presses, what it understands of what it is told to press, and what it answers. Sentences and screens are invented: the rules have to work for any.
    static partial class Tests
    {
        /// An old button of Windows whose click takes long, as the one that opens a box does: pressing it does not wait. The buttons here are never shown.
        static void Press_()
        {
            Check("o que é botão antigo do Windows, pelo tipo da janela", Hands.Old("Button") && Hands.Old("WindowsForms10.BUTTON.app.0.1a2b3c_r8_ad1") && !Hands.Old("ToolbarWindow32") && !Hands.Old("ButtonBar") && !Hands.Old("") && !Hands.Old(null));
            IntPtr button = IntPtr.Zero, field = IntPtr.Zero; ManualResetEvent made = new ManualResetEvent(false), hit = new ManualResetEvent(false), end = new ManualResetEvent(false); System.Windows.Forms.ApplicationContext loop = null; Thread t = new Thread(delegate()
            {
                using (System.Windows.Forms.Button b = new System.Windows.Forms.Button()) using (System.Windows.Forms.TextBox x = new System.Windows.Forms.TextBox()) { b.Click += delegate { hit.Set(); end.WaitOne(5000); }; b.CreateControl(); x.CreateControl(); button = b.Handle; field = x.Handle; loop = new System.Windows.Forms.ApplicationContext(); made.Set(); System.Windows.Forms.Application.Run(loop); }
            }); t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); made.WaitOne(10000); System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); bool? went = Hands.Knock(button); long ms = w.ElapsedMilliseconds; bool pressed = hit.WaitOne(5000); bool? other = Hands.Knock(field), none = Hands.Knock(IntPtr.Zero); end.Set(); loop.ExitThread();
            Check("apertar não espera o que o botão faz, e só vale para botão (" + ms + " ms)", went == true && pressed && ms < 1500 && other == null && none == null);
        }
    }
}
