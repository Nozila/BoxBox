using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        /// ThrottleStop with permission, and what is looked at before asking Windows for it. Nothing here is opened, and no file of ThrottleStop comes with the tests.
        static void Custody_()
        {
            System.Xml.XmlDocument d = new System.Xml.XmlDocument(); d.LoadXml(Steward.Xml(@"C:\A & B\BoxBox.exe", Custody.Mode, "PT5M", 5)); Check("ThrottleStop: a tarefa roda como o Windows, e só abre a nossa parte", d.GetElementsByTagName("UserId")[0].InnerText == "S-1-5-18" && d.GetElementsByTagName("Command")[0].InnerText == @"C:\A & B\BoxBox.exe" && d.GetElementsByTagName("Arguments")[0].InnerText == "--ts-start"); Check("aberta por um programa comum, ela não abre nada", Custody.Run() == 1);
            string root = Path.Combine(Path.GetTempPath(), "BoxBoxTeste-" + Guid.NewGuid().ToString("N")), theirs = Path.Combine(root, "deles"), kept = Path.Combine(root, "guardado"), exe = Path.Combine(theirs, "ThrottleStop.exe"), to = Path.Combine(kept, "ThrottleStop.exe"); Directory.CreateDirectory(theirs); try
            {
                File.WriteAllText(Path.Combine(theirs, "ThrottleStop.ini"), "Profile=0\r\n"); File.WriteAllText(exe, "outro programa"); Check("arquivo com o nome dele e sem assinatura não ganha permissão, e fica dito", !Custody.Take(exe, kept) && !File.Exists(to) && Directory.GetFiles(kept).Length == 1 && Custody.Refused(kept) == "assinatura");
                File.Copy(typeof(Tests).Assembly.Location, exe, true); Check("nem um programa de verdade com esse nome", !Custody.Take(exe, kept) && !File.Exists(to)); File.WriteAllText(to, "de antes"); Check("e a cópia que já estava lá não é tocada", !Custody.Take(exe, kept) && File.ReadAllText(to) == "de antes");
                using (new FileStream(exe, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) { bool stopped = false; try { Custody.Take(exe, kept); } catch (IOException) { stopped = true; } Check("com alguém escrevendo no arquivo, não lê", stopped); } Check("sem recusa, nada a dizer", Custody.Refused(theirs) == null);
            }
            finally { Wipe(root); }
            string was = "[ThrottleStop]\r\nProfileName1=Game\r\nPROCHOT_Offset0=0xA\r\nColor00=0x00FF00\r\nMinha chave=C:\\pasta\\x.exe\r\nOutra=\"x.bat\"\r\nLogFileDirectory=C:\\Users\\Ana\\registros\r\nMais=%TEMP%\\y\r\nRede=\\\\servidor\\z\r\nHotKey0=0x0\r\nFIVRVoltage00=-0.0800\r\n", now = Custody.Sift(was); Check("dos ajustes dele entram números e nomes, e não o que manda abrir ou gravar em outro lugar", now == "[ThrottleStop]\r\nProfileName1=Game\r\nPROCHOT_Offset0=0xA\r\nColor00=0x00FF00\r\nHotKey0=0x0\r\nFIVRVoltage00=-0.0800\r\n"); Check("e passar de novo não muda mais nada", Custody.Sift(now) == now);
        }
    }
}
