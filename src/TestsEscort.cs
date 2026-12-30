using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        /// What the helper of the card receives when Windows opens it. The variables put here are marks with no effect, and who receives them is a program of Windows that only writes them down.
        static void Escort_()
        {
            string root = Path.Combine(Path.GetTempPath(), "BoxBoxTeste-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root); string[] marks = { "COR_ENABLE_PROFILING", "COR_PROFILER", "COR_PROFILER_PATH", "COMPlus_Marca", "DOTNET_Marca", "DEVPATH", "__COMPAT_LAYER", "BOXBOX_MARCA" }; Dictionary<string, string> was = new Dictionary<string, string>(); foreach (string m in new List<string>(marks) { "Path", "TEMP", "TMP" }) was[m] = Environment.GetEnvironmentVariable(m); try
            {
                foreach (string m in marks) Environment.SetEnvironmentVariable(m, m == "COR_ENABLE_PROFILING" ? "0" : "marca"); foreach (string m in new string[] { "Path", "TEMP", "TMP" }) Environment.SetEnvironmentVariable(m, was[m] + @";C:\marca");
                string sys = Environment.SystemDirectory, cmd = Path.Combine(sys, "cmd.exe"), said = Path.Combine(root, "recebeu.txt"); IDictionary<string, string> clean = Escort.Clean(root); bool none = true; foreach (KeyValuePair<string, string> x in clean) none &= Array.IndexOf(marks, x.Key) < 0 && x.Value.IndexOf("marca", StringComparison.OrdinalIgnoreCase) < 0;
                Check("ajudante da placa: nada do ambiente da pessoa entra na lista", none && clean["Path"] == sys + ";" + Path.GetDirectoryName(sys) && clean["TEMP"] == root && clean["TMP"] == root);
                int code = Escort.Open(-1, cmd, "\"" + cmd + "\" /d /c set > \"" + said + "\"", root, Escort.Block(clean)); string got = File.Exists(said) ? File.ReadAllText(said, Encoding.Default) : ""; none = true; foreach (string m in marks) none &= got.IndexOf(m, StringComparison.OrdinalIgnoreCase) < 0; Check("e o processo aberto recebe só a lista (" + code + ")", code == 0 && got.IndexOf("SystemRoot=", StringComparison.OrdinalIgnoreCase) >= 0 && none && got.IndexOf("marca", StringComparison.OrdinalIgnoreCase) < 0);
                Check("a resposta de quem foi aberto volta", Escort.Open(-1, cmd, "\"" + cmd + "\" /d /c exit 7", root, Escort.Block(clean)) == 7 && Escort.Open(-1, Path.Combine(root, "nada.exe"), "nada", root, Escort.Block(clean)) == -1);
            }
            finally { foreach (KeyValuePair<string, string> x in was) Environment.SetEnvironmentVariable(x.Key, x.Value); }
            try
            {
                List<int> l = Escort.Order(new List<int[]> { new int[] { 0, 1 }, new int[] { 3, 4 }, new int[] { 2, 0 }, new int[] { 1, 0 }, new int[] { 65536, 6 } }, 1); Check("procura quem pediu: a sessão da tela, as outras em uso e as deixadas abertas", l.Count == 3 && l[0] == 1 && l[1] == 2 && l[2] == 3);
                List<int> went = new List<int>(); int r = Escort.Serve(l, delegate(int id) { went.Add(id); return id == 2 ? 0 : 1; }); Check("para na que respondeu", r == 0 && went.Count == 2); Check("ninguém pedindo: sai", Escort.Serve(l, delegate { return 1; }) == 1); went.Clear(); Check("falha ao abrir não tenta em outra sessão", Escort.Serve(l, delegate(int id) { went.Add(id); return -1; }) == -1 && went.Count == 1);
                System.Xml.XmlDocument d = new System.Xml.XmlDocument(); d.LoadXml(Steward.Xml(@"C:\A & B\BoxBox.exe", Escort.Mode, "PT0S", 5)); Check("a tarefa da placa roda como o Windows, e não como a pessoa", d.GetElementsByTagName("UserId")[0].InnerText == "S-1-5-18" && d.GetElementsByTagName("LogonType").Count == 0 && d.GetElementsByTagName("Arguments")[0].InnerText == "--gpu-start" && d.GetElementsByTagName("ExecutionTimeLimit")[0].InnerText == "PT0S"); Check("aberta por um programa comum, ela não abre nada", Escort.Run() == 1);
                using (GpuLink k = new GpuLink("BoxBox.Teste." + Guid.NewGuid(), true)) { bool never = Escort.Asking(k); k.Beat(GpuLink.HostBeat); bool now = Escort.Asking(k); k[GpuLink.Leave] = 1; bool left = Escort.Asking(k); k[GpuLink.Leave] = 0; k[GpuLink.HostBeat] = unchecked(Environment.TickCount - 20000) | 1; Check("só atende quem está pedindo agora", !never && now && !left && !Escort.Asking(k)); }
                using (FileStream one = Escort.Only(root)) Check("uma mão na placa por vez", one != null && Escort.Only(root) == null); using (FileStream again = Escort.Only(root)) Check("e a vez fica livre depois", again != null);

                Module me = typeof(Tests).Module; string mine = me.FullyQualifiedName, copy = Path.Combine(root, "BoxBox.exe"); IntPtr at = Marshal.GetHINSTANCE(me); byte[] b = Escort.Self(mine, at); Check("primeiro Liberar: reconhece o próprio arquivo pelo que está na memória", b != null && b.Length == new FileInfo(mine).Length); if (b == null) return;
                int pe = BitConverter.ToInt32(b, 0x3C), head = pe + 24 + BitConverter.ToUInt16(b, pe + 20), from = BitConverter.ToInt32(b, head + 20), size = Math.Min(BitConverter.ToInt32(b, head + 8), BitConverter.ToInt32(b, head + 16)); bool all = true; foreach (int spot in new int[] { from, from + size / 2, from + size - 1, pe + 40 }) { byte[] other = (byte[])b.Clone(); other[spot] ^= 1; File.WriteAllBytes(copy, other); all &= Escort.Self(copy, at) == null; } Check("e recusa outro posto no lugar, mesmo com um byte de diferença", all); File.WriteAllText(copy, "outro"); Check("ou um que nem programa é", Escort.Self(copy, at) == null);
                using (new FileStream(copy, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) { bool stopped = false; try { Escort.Self(copy, at); } catch (IOException) { stopped = true; } Check("com alguém escrevendo no arquivo, não lê", stopped); }
            }
            finally { Wipe(root); }
        }
    }
}
