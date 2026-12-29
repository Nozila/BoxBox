using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// Where the live screen is allowed, and for which phones it does not ask.
    sealed partial class Ui
    {
        FrameworkElement LiveBox()
        {
            CheckBox main = Switch_(Lang.T("Usar este computador pelo celular"), false, delegate { bool v = !Phones_.Door.Live; LiveSet(v, delegate(Phones x) { x.Door.Live = v; }); }); StackPanel all = new StackPanel(), rows_ = new StackPanel(); all.Children.Add(Line(Lang.T("Usar este computador pelo celular"), Lang.T("Tela ao vivo, mouse e teclado. Cada vez que um celular pede, a pergunta aparece aqui, e um aviso fica na tela enquanto alguém estiver vendo."), main));
            all.Children.Add(rows_); assistShow.Add(delegate
            {
                Door d = Phones_.Door; main.IsChecked = d.Live; all.Visibility = If(d.On && d.Guests.Count > 0); rows_.Children.Clear(); if (!d.Live) return; foreach (Guest g in d.Guests) { string print = g.Print; bool on = g.Trust; rows_.Children.Add(Item(Lang.T("Entrar sem perguntar: ") + g.Who, "", on ? Lang.T("Quem estiver com esse celular desbloqueado entra direto. O aviso na tela continua.") : Lang.T("Só pode ser ligado com a tela ao vivo encerrada."), null, Switch_(Lang.T("Entrar sem perguntar: ") + g.Who, on, delegate { LiveSet(!on, delegate(Phones x) { foreach (Guest y in x.Door.Guests) if (y.Print == print) y.Trust = !on; }); }))); }
            }); return all;
        }
        /// Closing is for anybody. Opening is only for a real hand at this computer.
        void LiveSet(bool opens, Action<Phones> change) { if (opens && !example && !Sill.Hand()) { phoneNote = Lang.T("Isso só se liga com o mouse ou o teclado deste computador."); ShowAssist(); return; } PhoneSet(change); }
    }
}
