using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The power mode of Windows itself (the one in its Settings). It exists on any computer and needs no driver and no permission.
    public static class WindowsPower
    {
        [DllImport("powrprof")] static extern uint PowerSetActiveOverlayScheme(Guid scheme); [DllImport("powrprof")] static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);
        static readonly Guid[] Modes = { new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new Guid("ded574b5-45a0-4f42-8737-46345c09c238") };
        /// 0 efficiency, 1 balanced, 2 performance, -1 unknown.
        public static int Mode { get { try { Guid g; if (PowerGetEffectiveOverlayScheme(out g) != 0) return -1; int at = Array.IndexOf(Modes, g); return at < 0 ? 1 : at; } catch (EntryPointNotFoundException) { return -1; } } }
        public static bool Set(int mode) { try { return mode >= 0 && mode < 3 && PowerSetActiveOverlayScheme(Modes[mode]) == 0; } catch (EntryPointNotFoundException) { return false; } }
        /// Whether it is a computer that goes with the person. A battery alone does not say it: the one of a no-break shows up the same way.
        public static bool Portable { get { return Chassis.Now.Portable; } }
    }

    /// The window on computers that are not the one it was born on: other boards, other graphics chips, desktops.
    sealed partial class Ui
    {
        internal bool noNvidia, plainBoard; bool dressedBoard;
        string Computer { get { return !example ? Chassis.Now.Word : desktop ? Lang.T("Computador") : Lang.T("Notebook"); } }
        bool desktop;
        internal void Desktop() { desktop = true; Get<ListBoxItem>("FailureMine").Content = Computer; Get<Border>("BatteryCard").Visibility = Visibility.Collapsed; foreach (ListBoxItem i in Get<ListBox>("FanMode").Items) if ((string)i.Tag == "0") BoxBox.Tile.SetNote(i, FanDecides(true)); }
        /// Who drives the fans when nobody asks for anything.
        internal static string FanDecides(bool desk) { string k = Staged ? "" : Chassis.Now.Kind; return k == "handheld" || k == "tablet" || k == "vm" || k == "unknown" ? Lang.T("O computador decide") : desk ? Lang.T("Placa-mãe decide") : Lang.T("Notebook decide"); }
        void WireElsewhere()
        {
            if (example && Grand) Desktop(); if (!example) { noNvidia = !DriverProfile.Present; if (!WindowsPower.Portable) Desktop(); }
            ListBox m = Get<ListBox>("PlanMode"); m.SelectionChanged += delegate { ListBoxItem i = m.SelectedItem as ListBoxItem; if (loading || i == null || example) return; Say("PlanText", WindowsPower.Set(int.Parse((string)i.Tag)) ? Lang.T("É o modo do próprio Windows, que existe em qualquer computador.") : Lang.T("O Windows não aceitou a troca neste computador.")); };
        }
        /// Called with the machine page open. Everything that depends on the board or on the chip is decided here.
        void Elsewhere()
        {
            if (!noNvidia) ChipSay_(); else { Get<Border>("OtherGpu").Visibility = Visibility.Visible; Get<Border>("TuneCard").Visibility = Get<Border>("DriverCard").Visibility = Visibility.Collapsed; }
            Get<Border>("PlanCard").Visibility = If(plainBoard); if (plainBoard) { int now = example ? 1 : WindowsPower.Mode; loading = true; foreach (ListBoxItem i in Get<ListBox>("PlanMode").Items) i.IsSelected = (string)i.Tag == now.ToString(); loading = false; }
            CardSay_();
            if (plainBoard && !dressedBoard) { dressedBoard = true; Say("GameModeText", noNvidia ? Lang.T("Reconhece o jogo, mede a partida e cuida dos programas de fundo. Desfaz tudo quando o jogo fecha.") : Lang.T("Reconhece o jogo e divide o calor entre processador e placa. Desfaz tudo quando o jogo fecha.")); Get<StackPanel>("PlanNote").Children.Add(Nothing("\uE72E", desktop ? Lang.T("As ventoinhas do gabinete ficam com a placa-mãe") : Lang.T("Ventoinhas, bateria e luz do teclado ficam com o programa do fabricante"), Lang.T("Cada placa-mãe usa comandos próprios, e um comando errado pode desligar uma ventoinha. O Box Box só envia os que já foram testados no seu modelo") + (example ? "." : " (" + (BoxBox.Machine.Maker + " " + BoxBox.Machine.Model).Trim() + ")."))); }
        }
    }
}
