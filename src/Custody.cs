using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// ThrottleStop belongs to somebody else and only works with permission. It is never brought or handed out: what opens by itself is the file the person already uses, kept on this computer where ordinary programs cannot change it.
    /// It looks for libraries that a computer may not have (the ones of AMD, for example) and can start programs written in its settings, so neither the variables of the person nor settings that came from an open folder may go in with it.
    static class Custody
    {
        public const string Mode = "--ts-start"; internal const string Maker = "CN=TechPowerUp LLC; O=TechPowerUp LLC; C=US"; const string Note = "recusado.txt", Seen = "ajustes-vistos.txt";
        static string Folder { get { return Path.GetDirectoryName(ThrottleStop.Kept); } }
        [DllImport("wtsapi32", SetLastError = true)] static extern bool WTSQueryUserToken(int session, out IntPtr token); [DllImport("advapi32", SetLastError = true)] static extern bool GetTokenInformation(IntPtr t, int what, out IntPtr value, int size, out int used); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);

        /// The name can be given to any file; the signature cannot, and Windows is who checks it.
        internal static bool Real(string exe) { if (!File.Exists(exe) || !Seal.By(exe, Maker)) return false; try { return FileVersionInfo.GetVersionInfo(exe).ProductName == "ThrottleStop"; } catch (IOException) { return false; } }
        /// Runs elevated. The file is read once, with nobody able to change it, and is only looked at after being where nobody else writes. false: it was not accepted, and the note says so.
        internal static bool Take(string exe, string folder)
        {
            Directory.CreateDirectory(folder); string to = Path.Combine(folder, "ThrottleStop.exe"), came = Path.Combine(folder, "ThrottleStop-vindo.exe"), ini = Path.Combine(Path.GetDirectoryName(exe), "ThrottleStop.ini"); try
            {
                byte[] b = Whole(exe, 100L << 20); if (b == null) { Say(folder, "assinatura"); return false; } File.WriteAllBytes(came, b); if (!Real(came)) { Say(folder, "assinatura"); return false; } if (!Setup.Put(came, to, 10)) return false; byte[] s = File.Exists(ini) ? Whole(ini, 1 << 20) : null; if (s != null) File.WriteAllBytes(Path.Combine(folder, "ThrottleStop.ini"), s); File.Delete(Path.Combine(folder, Seen)); return true;
            }
            finally { try { File.Delete(came); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        static byte[] Whole(string file, long most) { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { if (f.Length > most) return null; byte[] b = new byte[f.Length]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; return n == b.Length ? b : null; } }
        /// Runs elevated, at every Allow: the task of before opened it with the variables of the person. A copy of before that is not the real one leaves its place, and is not erased.
        internal static void Settle()
        {
            string exe = ThrottleStop.Kept; if (!File.Exists(exe)) return; if (Real(exe)) { Escort.Shut(Folder, exe, Path.Combine(Folder, "ThrottleStop.ini")); Steward.Register(ThrottleStop.TaskName, Steward.Xml(Path.Combine(Setup.New, "BoxBox.exe"), Mode, "PT5M", 5)); return; } Setup.Drop(ThrottleStop.TaskName); Say(Folder, "assinatura"); string aside = exe + ".recusado"; File.Delete(aside); File.Move(exe, aside);
        }

        /// Settings in an open folder are of whoever wrote them last. What names a program or a place does not go in; clocks, limits, colours and names of profiles do.
        internal static string Sift(string ini)
        {
            StringBuilder b = new StringBuilder(); foreach (string l in ini.Replace("\r\n", "\n").Split('\n')) { int e = l.IndexOf('='); string v = e < 0 ? "" : l.Substring(e + 1).Trim(' ', '\t', '"', '\''); if (e >= 0 && (v.IndexOfAny(new char[] { '\\', '/', ':', '%', '|', '&' }) >= 0 || Regex.IsMatch(v, @"\.(?:exe|com|bat|cmd|pif|scr|lnk|msc|cpl|vbs|vbe|js|jse|wsf|wsh|ps1|hta|dll|url)\b", RegexOptions.IgnoreCase))) continue; b.Append(l).Append("\r\n"); } return b.ToString().TrimEnd('\r', '\n') + "\r\n";
        }

        /// Started by the task, as Windows. It opens ThrottleStop as the administrator the person is, on their screen, with the variables made here, and leaves.
        internal static int Run()
        {
            if (!Escort.Alone()) return 1; string exe = ThrottleStop.Kept, ini = Path.Combine(Folder, "ThrottleStop.ini"); if (!Steward.Firm(Setup.New) || !Steward.Firm(Folder, exe, ini)) return 2; foreach (Process p in Process.GetProcessesByName("ThrottleStop")) using (p) if (ThrottleStop.PathOf(p.Id) != null) return 0; // one is enough
            if (!Real(exe)) { Say(Folder, "assinatura"); return 5; } string seen = Path.Combine(Folder, Seen); if (!File.Exists(seen)) { if (File.Exists(ini)) File.WriteAllText(ini, Sift(File.ReadAllText(ini, Encoding.Default)), Encoding.Default); File.WriteAllText(seen, ""); }
            int front = Escort.Front(); IntPtr boss = front < 0 ? IntPtr.Zero : Boss(front); if (boss == IntPtr.Zero) { Say(Folder, "conta"); return 6; } try { int r = Escort.Start(boss, true, exe, "\"" + exe + "\"", Folder, Escort.Block(Escort.Clean(Folder)), false); if (r == 0) File.Delete(Path.Combine(Folder, Note)); return r; } finally { CloseHandle(boss); }
        }
        /// The administrator side of who is at the screen; nothing when that account has none, and nobody else's is used instead.
        static IntPtr Boss(int session)
        {
            Escort.Raise(); IntPtr t, other, v; int n; if (!WTSQueryUserToken(session, out t)) return IntPtr.Zero; if (GetTokenInformation(t, 18, out v, 4, out n) && (int)v.ToInt64() == 3) { bool ok = GetTokenInformation(t, 19, out other, IntPtr.Size, out n); CloseHandle(t); if (!ok) return IntPtr.Zero; t = other; }
            using (WindowsIdentity who = new WindowsIdentity(t)) if (new WindowsPrincipal(who).IsInRole(new SecurityIdentifier("S-1-5-32-544"))) return t; CloseHandle(t); return IntPtr.Zero;
        }

        static void Say(string folder, string why) { try { File.WriteAllText(Path.Combine(folder, Note), why); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Why it does not open by itself, null when nothing was refused.
        internal static string Refused(string folder) { try { string f = Path.Combine(folder, Note); return File.Exists(f) ? File.ReadAllText(f) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        internal static string Refusal { get { string w = Refused(Folder); return w == null ? null : w == "conta" ? Lang.T("Esta conta do Windows não é de administrador, então não consigo abrir o ThrottleStop por aqui.") : Lang.T("Não abro o ThrottleStop sozinho: o arquivo encontrado não tem a assinatura da TechPowerUp, que o publica, e estava em uma pasta que qualquer programa pode mudar. Baixe da página oficial, abra e toque em Liberar, ou continue abrindo você."); } }
    }
}
