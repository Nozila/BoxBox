using System;

namespace BoxBox
{
    static partial class Tests
    {
        /// What an empty page promises has to come out of the same reading that the task itself uses.
        static void Vacant_T()
        {
            DateTime now = new DateTime(2026, 12, 25, 18, 0, 0); Chore c; DateTime at = Ui.Next__("todo dia às 8h me diz o tempo", now, out c); Check("página sem nada: a primeira vez é amanhã às 8h", at == new DateTime(2026, 12, 26, 8, 0, 0) && c != null);
            at = Ui.Next__("todo dia às 22h apaga o teclado", now, out c); Check("página sem nada: o que ainda cabe hoje fica para hoje", at == new DateTime(2026, 12, 25, 22, 0, 0)); Check("página sem nada: sem hora não promete hora", Ui.Next__("me diz o tempo", now, out c) == DateTime.MinValue && c == null);
            Check("página sem nada: o nome da peça sai curto", Ui.Short__("Intel(R) Core(TM) i7-9750H CPU @ 2.60GHz") == "Core i7-9750H" && Ui.Short__("NVIDIA GeForce RTX 3060 Laptop GPU") == "RTX 3060" && Ui.Short__(null) == "");
        }
    }
}
