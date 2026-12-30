using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BoxBox
{
    /// The connection and the memory window of any graphics chip, of any maker, asked to Windows itself: the library of NVIDIA only answers for its own. The chip is not touched, so one that sleeps stays asleep.
    static class Lane
    {
        /// Width and speed: 0 when unknown. Window: the biggest piece of its memory the processor sees at once, in GB.
        internal sealed class Card { public string Id, Name; public int Width, MostWidth, Speed, MostSpeed; public double Window = -1; public bool Nvidia { get { return (Id ?? "").IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0; } } }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Family; public uint Id; public Key(uint id) { Family = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"); Id = id; } } // the properties Windows keeps of a PCI device
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int size, string filter, int flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, int size, int flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, int flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node, ref Key key, out uint type, byte[] to, ref int size, int flags);
        [DllImport("cfgmgr32")] static extern int CM_Get_First_Log_Conf(out IntPtr conf, uint node, int kind); [DllImport("cfgmgr32")] static extern int CM_Free_Log_Conf_Handle(IntPtr conf);
        [DllImport("cfgmgr32")] static extern int CM_Get_Next_Res_Des(out IntPtr next, IntPtr from, int wanted, out int got, int flags); [DllImport("cfgmgr32")] static extern int CM_Free_Res_Des_Handle(IntPtr one);
        [DllImport("cfgmgr32")] static extern int CM_Get_Res_Des_Data_Size(out int size, IntPtr one, int flags); [DllImport("cfgmgr32")] static extern int CM_Get_Res_Des_Data(IntPtr one, byte[] to, int size, int flags);
        const string Screens = "{4d36e968-e325-11ce-bfc1-08002be10318}"; const int ByClass = 0x200, Here = 0x100, Number = 7 /* the type of a whole number of 32 bits */;

        static int Ask(uint node, uint id) { Key k = new Key(id); byte[] b = new byte[4]; int size = 4; uint type; return CM_Get_DevNode_PropertyW(node, ref k, out type, b, ref size, 0) == 0 && type == Number && size == 4 ? BitConverter.ToInt32(b, 0) : 0; }
        static double Widest(uint node)
        {
            IntPtr conf; if (CM_Get_First_Log_Conf(out conf, node, 2) != 0) return -1; double best = -1; try
            {
                foreach (int kind in new int[] { 1, 7 }) { IntPtr at = conf, next; int got; for (int i = 0; i < 32 && CM_Get_Next_Res_Des(out next, at, kind, out got, 0) == 0; i++) { if (at != conf) CM_Free_Res_Des_Handle(at); at = next; int size; if (CM_Get_Res_Des_Data_Size(out size, next, 0) != 0 || size < 24 || size > 4096) continue; byte[] b = new byte[size]; if (CM_Get_Res_Des_Data(next, b, size, 0) == 0) best = Math.Max(best, Gb(b)); } if (at != conf) CM_Free_Res_Des_Handle(at); }
            }
            finally { CM_Free_Log_Conf_Handle(conf); } return best;
        }
        /// From the first to the last address, as Windows describes a piece of memory of a device.
        internal static double Gb(byte[] b) { ulong from = BitConverter.ToUInt64(b, 8), to = BitConverter.ToUInt64(b, 16); return to <= from ? -1 : (to - from + 1) / 1073741824.0; }
        internal static List<Card> All()
        {
            List<Card> l = new List<Card>(); int n; if (CM_Get_Device_ID_List_SizeW(out n, Screens, ByClass | Here) != 0 || n < 2 || n > 1 << 20) return l; char[] b = new char[n]; if (CM_Get_Device_ID_ListW(Screens, b, n, ByClass | Here) != 0) return l;
            foreach (string id in new string(b).Split('\0')) { uint node; if (!id.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) || CM_Locate_DevNodeW(out node, id, 0) != 0) continue; Card c = new Card { Id = id, Speed = Ask(node, 9), Width = Ask(node, 10), MostSpeed = Ask(node, 11), MostWidth = Ask(node, 12), Window = Widest(node) }; l.Add(c); } return l;
        }
        /// Only for a card with memory and a connection of its own, and only what was really read. memory: GB of the biggest chip, from the registry.
        internal static void Tell(List<Card> all, double memory, Action<string, string, string, string, string, string, string, string> put)
        {
            Card c = null; foreach (Card x in all) if (!x.Nvidia && x.MostWidth > 0 && (c == null || x.MostWidth > c.MostWidth)) c = x; if (c == null) return;
            if (c.Window > 0 && memory >= 2) { bool on = c.Window >= memory * .9; put("bar", Lang.T("Peças"), on ? "good" : "info", "Resizable BAR", on ? Lang.T("Ligado") : Lang.T("Desligado"), on ? Lang.T("O processador enxerga a memória de vídeo inteira de uma vez.") : Lang.T("Se a BIOS tiver a opção, alguns jogos ganham FPS com ela. Meça antes e depois."), null, null); }
            if (c.Width > 0) put("pcie", Lang.T("Peças"), c.Width < c.MostWidth ? "warn" : "good", Lang.T("Ligação da placa"), "PCIe " + (c.MostSpeed > 0 ? c.MostSpeed + ".0 " : "") + "x" + c.Width, c.Width < c.MostWidth ? Lang.T("Ela aceita x") + c.MostWidth + Lang.T(". Pode ser economia de energia: confira de novo com um jogo aberto.") : Lang.T("Todas as pistas que ela aceita estão em uso."), null, null);
        }
    }
}
