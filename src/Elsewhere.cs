using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Cerne
{
    /// The power mode of Windows itself (the one in its Settings). It exists on any computer and needs no driver and no permission.
    public static class WindowsPower
    {
        [DllImport("powrprof")] static extern uint PowerSetActiveOverlayScheme(Guid scheme); [DllImport("powrprof")] static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);
        [StructLayout(LayoutKind.Sequential)] struct Battery { public byte Plug, Flag, Percent, Saver; public int Left, Full; } [DllImport("kernel32")] static extern bool GetSystemPowerStatus(out Battery b);
        static readonly Guid[] Modes = { new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new Guid("ded574b5-45a0-4f42-8737-46345c09c238") };
        /// 0 efficiency, 1 balanced, 2 performance, -1 unknown.
        public static int Mode { get { try { Guid g; if (PowerGetEffectiveOverlayScheme(out g) != 0) return -1; int at = Array.IndexOf(Modes, g); return at < 0 ? 1 : at; } catch (EntryPointNotFoundException) { return -1; } } }
        public static bool Set(int mode) { try { return mode >= 0 && mode < 3 && PowerSetActiveOverlayScheme(Modes[mode]) == 0; } catch (EntryPointNotFoundException) { return false; } }
        public static bool Portable { get { Battery b; return !GetSystemPowerStatus(out b) || (b.Flag & 128) == 0; } }
    }

    /// The window on computers that are not the one it was born on: other boards, other graphics chips, desktops.
    sealed partial class Ui
    {
        internal bool noNvidia, plainBoard; bool dressed, dressedBoard;
        string Computer { get { return desktop ? "Computador" : "Notebook"; } }
        bool desktop;
        internal void Desktop() { desktop = true; TextBlock t = Get<TextBlock>("MachineTab"); t.Text = "Computador"; AutomationProperties.SetName((DependencyObject)Get<ListBoxItem>("MachineItem"), "Computador"); }
        void WireElsewhere()
        {
            if (!example) { noNvidia = !DriverProfile.Present; if (!WindowsPower.Portable) Desktop(); }
            ListBox m = Get<ListBox>("PlanMode"); m.SelectionChanged += delegate { ListBoxItem i = m.SelectedItem as ListBoxItem; if (loading || i == null || example) return; Say("PlanText", WindowsPower.Set(int.Parse((string)i.Tag)) ? "É o modo do próprio Windows, que existe em qualquer computador." : "O Windows não aceitou a troca neste computador."); };
        }
        /// Called with the machine page open. Everything that depends on the board or on the chip is decided here.
        void Elsewhere()
        {
            Get<Border>("OtherGpu").Visibility = If(noNvidia); if (noNvidia) { Get<Border>("TuneCard").Visibility = Get<Border>("DriverCard").Visibility = Visibility.Collapsed; }
            Get<Border>("PlanCard").Visibility = If(plainBoard); if (plainBoard) { int now = example ? 1 : WindowsPower.Mode; loading = true; foreach (ListBoxItem i in Get<ListBox>("PlanMode").Items) i.IsSelected = (string)i.Tag == now.ToString(); loading = false; }
            if (noNvidia && !dressed) { dressed = true; Get<Border>("OtherGpu").Child = Nothing("\uE950", (gpuName == "" ? "Placa de vídeo" : gpuName) + ": lida pelo Windows, sem ajuste de driver", "Temperatura, uso e memória vêm do próprio Windows. Undervolt e ajustes do driver só funcionam em placas da NVIDIA. O resto do Cerne é igual: FPS, overlay, benchmark e os gráficos de cada jogo."); }
            if (plainBoard && !dressedBoard) { dressedBoard = true; Say("GameModeText", noNvidia ? "Reconhece o jogo, mede a partida e cuida dos programas de fundo. Desfaz tudo quando o jogo fecha." : "Reconhece o jogo e divide o calor entre processador e placa. Desfaz tudo quando o jogo fecha."); Get<StackPanel>("PlanNote").Children.Add(Nothing("\uE72E", "Ventoinhas, bateria e luz do teclado ficam com o programa do fabricante", "Cada placa-mãe usa comandos próprios, e um comando errado pode desligar uma ventoinha. O Cerne só envia os que já foram testados no seu modelo" + (example ? "." : " (" + (Cerne.Machine.Maker + " " + Cerne.Machine.Model).Trim() + ")."))); }
        }
    }
}
