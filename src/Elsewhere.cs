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
        [DllImport("powrprof")] static extern uint PowerSetActiveOverlayScheme(ref Guid scheme); [DllImport("powrprof")] static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);
        static readonly Guid[] Modes = { new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new Guid("ded574b5-45a0-4f42-8737-46345c09c238") };
        /// 0 efficiency, 1 balanced, 2 performance, -1 unknown.
        [DllImport("powrprof")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme); [DllImport("powrprof")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme); [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p); static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        static Guid Plan { get { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty; Guid g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g; } }
        /// The old plans of the control panel decide by themselves: under them Windows says yes to a change of mode and changes nothing. -1: the plan leaves it to the mode.
        internal static int Fixed(Guid plan) { return plan == new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c") || plan == new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61") ? 2 : plan == new Guid("a1841308-3541-4fab-bc81-f71556f20b4a") ? 0 : -1; }
        public static int Mode { get { int f = Fixed(Plan); if (f >= 0) return f; try { Guid g; if (PowerGetEffectiveOverlayScheme(out g) != 0) return -1; int at = Array.IndexOf(Modes, g); return at < 0 ? 1 : at; } catch (EntryPointNotFoundException) { return -1; } } }
        /// True only when it can be read back afterwards: a yes from Windows is not proof.
        public static bool Set(int mode)
        {
            if (mode < 0 || mode > 2) return false; if (Mode == mode) return true; Guid was = Plan; if (Fixed(was) >= 0) { Guid b = Balanced; if (PowerSetActiveScheme(IntPtr.Zero, ref b) != 0) return false; if (mode == 1 && Fixed(Plan) < 0 && Mode == 1) return true; }
            try { Guid to = Modes[mode]; if (PowerSetActiveOverlayScheme(ref to) == 0) for (int i = 0; i < 6; i++) { if (Mode == mode) return true; System.Threading.Thread.Sleep(30); } } catch (EntryPointNotFoundException) { }
            if (Fixed(was) >= 0) PowerSetActiveScheme(IntPtr.Zero, ref was); /* half of a change is worse than none */ return false;
        }
        /// Whether it is a computer that goes with the person. A battery alone does not say it: the one of a no-break shows up the same way.
        public static bool Portable { get { return Chassis.Now.Portable; } }
    }

    /// The window on computers that are not the one it was born on: other boards, other graphics chips, desktops.
    sealed partial class Ui
    {
        internal bool noNvidia, plainBoard; bool dressedBoard;
        string Computer { get { return !example ? Chassis.Now.Word : desktop ? Lang.T("Computador") : Lang.T("Notebook"); } }
        bool desktop;
        internal void Desktop() { desktop = true; Get<ListBoxItem>("FailureMine").Content = Computer; Get<Border>("BatteryCard").Visibility = Visibility.Collapsed; foreach (ListBoxItem i in Get<ListBox>("FanMode").Items) if ((string)i.Tag == "0") BoxBox.Tile.SetNote(i, FanDecides(true)); foreach (ListBoxItem i in Get<ListBox>("PowerMode").Items) if ((string)i.Tag == "1") BoxBox.Tile.SetNote(i, Suited.Saves(Suited.Here)); }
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
            if (plainBoard && !dressedBoard) { dressedBoard = true; Say("GameModeText", noNvidia ? Lang.T("Reconhece o jogo, mede a partida e cuida dos programas de fundo. Desfaz tudo quando o jogo fecha.") : Lang.T("Reconhece o jogo e divide o calor entre processador e placa. Desfaz tudo quando o jogo fecha.")); Get<StackPanel>("PlanNote").Children.Add(Nothing("\uE72E", Suited.Others(Suited.Here), Lang.T("Cada placa-mãe usa comandos próprios, e um comando errado pode desligar uma ventoinha. O Box Box só envia os que já foram testados no seu modelo") + (example ? "." : " (" + (BoxBox.Machine.Maker + " " + BoxBox.Machine.Model).Trim() + ")."))); }
        }
    }
}
