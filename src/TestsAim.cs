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
        /// What a small AI says that was asked, in English, and the names it types.
        static void Gloss_()
        {
            Check("tradução que troca um nome ou um número não vale", Native.Fair("marca o dentista com a Dra. Pedreira", "marcar", "Schedule the dentist with Dr. Quarry") == null && Native.Fair("coloca 40 minutos no forno", "colocar", "Set the oven to 14 minutes") == null && Native.Fair("coloca 40 minutos no forno", "colocar", "Set the oven to 40 minutes") == "Set the oven to 40 minutes.");
            Check("tradução que fala do serviço, e não do pedido, também não", Native.Fair("para de tocar isso", "parar", "Finish the current task") == null && Native.Fair("marca essa tarefa como feita", "marcar", "Mark the task as done") == "Mark the task as done.");
            Check("nome do pedido é digitado como foi dito", Native.Spelled("vê o tempo em Serra Bonita", "escrever 2 \"Cidade\" | Serra Bonite\ntecla enter") == "escrever 2 \"Cidade\" | Serra Bonita\ntecla enter" && Native.Spelled("chama a Marina e o Marino", "escrever - | Marino") == "escrever - | Marino" && Native.Spelled("troca Marina por outra", "escrever - | Marine") == "escrever - | Marine" && Native.Spelled("avisa a Marina que eu chego", "escrever - | Eu chegou") == "escrever - | Eu chegou" && Native.Spelled("x", null) == null);
        }
        /// Things one under the other, each 200 wide and 40 high: the first in the middle of (200,120), the next in (200,220) and so on.
        static Sight Rows__(params string[] things) { Sight w = Screen_.Of("horta.exe", "Horta", things); w.Width = w.Height = 1000; for (int i = 0; i < w.Spots.Count; i++) { Spot s = w.Spots[i]; s.X = 100; s.Y = 100 + 100 * i; s.W = 200; s.H = 40; } return w; }
        static string Click_(string act, int x, int y, Sight w) { return new Native().Lines("<think>x</think>\nAction: " + act + "\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"click\", \"coordinate\": [" + x + "," + y + "]}}</tool_call>", act, w); }
        /// What it says it clicks, what it is for, and the point: which of them is worth.
        static void Aim_()
        {
            Sight w = Rows__("opção:Regar cedo", "opção:Regar tarde", "botão:Salvar", "botão:Fotos e vídeos"); string a = Click_("Click the Save button to store the current “Regar tarde” selection.", 200, 320, w), b = Click_("Click the button to confirm “Regar cedo”.", 200, 320, w), c = Click_("Click the Save button.", 200, 120, w), d = Click_("Click “Regar tarde” and then save.", 200, 320, w), e = Click_("Select an option to use “Regar cedo”.", 900, 900, w), f = Click_("Click \"Fotos e vídeos\".", 200, 120, w), g = Click_("Go to Salvar.", 900, 900, w);
            Check("clica no que disse que ia clicar, e não no que disse para quê (" + a + " / " + b + ")", a == "clicar 3 \"Salvar\"" && b == a); Check("o nome em outra língua também é nome (" + c + ")", c == a); Check("o que vem depois não muda o clique (" + d + ")", d == "clicar 2 \"Regar tarde\""); Check("sem nada no ponto, vale o nome que sobrou (" + e + " / " + g + ")", e == "clicar 1 \"Regar cedo\"" && g == a); Check("nome entre aspas não é cortado (" + f + ")", f == "clicar 4 \"Fotos e vídeos\""); Check("sem para quê, a frase fica inteira", Native.Head("Click “Ir para casa and back”.") == "Click “Ir para casa and back”." && Native.Head("Go to the settings page.") == "Go to the settings page." && Native.Head(null) == "");
        }


    }
}
