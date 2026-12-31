using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// A command in PowerShell, only after the user reads it and says yes. One yes is worth one command. What protects here is that yes; the list below only stops what nobody should accept by distraction.
    static class Term
    {
        internal const string Id = "terminal"; const int Most = 1500; internal static int Limit = 120000; internal static string Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
        static readonly string[][] Rules = {
            new string[] { @"-verb\s+runas|\brunas\b|\bsudo\b|\bgsudo\b|\bpsexec", Lang.T("Comando de administrador é você quem roda. Eu uso só a permissão da sua conta.") },
            new string[] { @"mppreference|\bdefender\b|advfirewall|netfirewall|\bamsi\b|smartscreen|enablelua|executionpolicy|kaspersky|\bavp\b|disable-?windowsoptionalfeature|controlledfolderaccess", Lang.T("Isso mexe na proteção do computador. Eu não faço.") },
            new string[] { @"-e(?:nc?|ncodedcommand)?\s+[a-z0-9+/=]{16,}|frombase64string|invoke-expression|\biex\b|downloadstring|\bmshta\b|\brundll32\b|\bregsvr32\b|\bcertutil\b.*-(?:urlcache|decode)|\bbitsadmin\b|start-bitstransfer|add-type|reflection\.assembly|\[char\]", Lang.T("Esse comando esconde o que faz ou traz código de fora para rodar. Eu não rodo.") },
            new string[] { @"\bdiskpart\b|\bbcdedit\b|\bvssadmin\b|\bwbadmin\b|\bcipher\b.*/w|format-volume|clear-disk|initialize-disk|remove-partition|\bformat(?:\.com)?\s+[a-z]:|\bfsutil\b|\bmanage-bde\b", Lang.T("Isso pode apagar um disco ou impedir o Windows de ligar. Eu não rodo.") },
            new string[] { @"\bcmdkey\b|\bvaultcmd\b|get-storedcredential|\blsass\b|login data|\bcookies\b|chave-\w+\.dat|canais\.dat|\.ssh\b|protecteddata|get-credential|\bsam\b.*\bsave\b|passwordvault", Lang.T("Isso chega perto de senhas e chaves guardadas. Eu não rodo.") },
            new string[] { @"clear-eventlog|remove-eventlog|\bwevtutil\b.*\bcl\b", Lang.T("Isso apaga registros do Windows que servem para achar problemas. Eu não rodo.") } };
        /// Why a command is not even offered; null when it can be shown to the user.
        internal static string Refuse(string c)
        {
            if (string.IsNullOrEmpty(c) || c.Trim() == "") return Lang.T("Falta o comando."); if (c.Length > Most) return Lang.T("Esse comando é longo demais para conferir na tela. Divida."); foreach (char x in c) if (char.IsControl(x) && x != '\n' && x != '\t' || char.GetUnicodeCategory(x) == System.Globalization.UnicodeCategory.Format) return Lang.T("O comando tem letras que não aparecem na tela. Eu não rodo.");
            string s = Regex.Replace(c.Replace("`", "").Replace("^", ""), @"\s+", " ").ToLowerInvariant(), bare = Regex.Replace(s, "[\"'+]", ""); foreach (string[] r in Rules) if (Regex.IsMatch(s, r[0]) || Regex.IsMatch(bare, r[0])) return r[1];
            if (c.IndexOf('\n') < 0) bare = Bared(bare); if (Regex.IsMatch(bare, @"\b(?:remove-item|ri|rm|rmdir|rd|del|erase)\b") && Regex.IsMatch(bare, @"(?:^|\s)(?:[a-z]:\\?(?:\*|\s|$)|\\(?:\s|$|\*)|~\\?(?:\*|\s|$)|\$home\\?(?:\*|\s|;|$)|\$env:(?:userprofile|systemroot|windir|programfiles|appdata|localappdata|systemdrive)\\?(?:\*|\s|;|$)|[a-z]:\\(?:windows|users|program files(?: \(x86\))?)(?:\\?\*|\\?\s|\\?;|\\?$))")) return Lang.T("Isso apagaria uma pasta inteira do Windows ou sua. Eu não rodo."); return null;
        }
        /// Without the commands between ";" that only read, like "ls ~": the folder that they name is not the one that is deleted. One that is not surely only that stays: with a pipe, a block, a variable that is filled or an option that is not in this list.
        static string Bared(string bare)
        {
            if (bare.Contains("$$")) return bare; List<string> l = new List<string>(Regex.Split(bare, @";|&&|\|\|")); l.RemoveAll(delegate(string c) { return Regex.IsMatch(c, @"^\s*(?:ls|dir|gci|get-childitem|cat|gc|get-content|test-path)(?: +(?:-(?:force|recurse|name|file|directory|la|al|l|a|r)|[^\s|&={}()<>,-][^\s|&={}()<>,]*))*\s*$"); }); return string.Join(";", l.ToArray());
        }
        /// Something that cannot be undone gets said, so that the yes is not given without seeing it.
        internal static string Risk(string c) { string s = " " + Talk.Plain(c) + " "; return Regex.IsMatch(s, @"\b(?:remove-\w+|ri|rm|rmdir|rd|del|erase|clear-(?:content|recyclebin))\b") ? Lang.T("Apaga coisas, sem passar pela Lixeira.") : Regex.IsMatch(s, @"\b(?:shutdown|restart-computer|stop-computer|logoff)\b") ? Lang.T("Desliga ou reinicia o computador.") : Regex.IsMatch(s, @"\b(?:stop-process|kill|taskkill|spps|stop-service)\b") ? Lang.T("Fecha programas, e o que não foi salvo se perde.") : Regex.IsMatch(s, @"\b(?:reg|set-itemproperty|new-itemproperty|sp)\b") ? Lang.T("Muda configurações do Windows.") : Regex.IsMatch(s, @"\b(?:winget|choco|scoop|npm|pip|msiexec|install-\w+|uninstall-\w+)\b") ? Lang.T("Instala ou remove programas.") : Regex.IsMatch(s, @"\b(?:invoke-webrequest|iwr|curl|wget|invoke-restmethod|irm|ssh|scp|ftp|git push)\b") ? Lang.T("Conversa com a internet.") : null; }
        internal static string Folder(string f) { if (!string.IsNullOrEmpty(f)) try { f = Environment.ExpandEnvironmentVariables(f.Trim().Trim('"')); if (Path.IsPathRooted(f) && !f.StartsWith(@"\\") && Directory.Exists(f)) return Path.GetFullPath(f); } catch (ArgumentException) { } catch (NotSupportedException) { } return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
        /// The question, made here and not by the AI: the command goes whole.
        internal static string Tell(string command, string why, string folder, bool stranger) { why = Regex.Replace(why ?? "", @"\s+", " ").Trim(); if (why.Length > 160) why = why.Substring(0, 160) + "…"; string risk = Risk(command); return Lang.T("Posso rodar isto no terminal, em ") + folder + "?\n\n" + command.Trim() + "\n" + (why == "" ? "" : Lang.T("\nPara: ") + why) + (risk == null ? "" : Lang.T("\nAtenção: ") + risk) + (stranger ? Lang.T("\nEsta ideia veio depois de eu ler algo de fora. Só aceite se fizer sentido para você.") : "") + Lang.T("\nPara rodar uma vez, diga “pode fazer”."); }
        /// What the user typed as a command, without any AI in the middle.
        internal static string Typed(string text) { Match m = Regex.Match(text ?? "", @"^\s*(?:box box,?\s+)?(?:roda|rode|rodar|executa|execute|executar)\s+(?:(?:isso|este comando|esse comando|o comando|um comando)\s+)?(?:no|pelo|em)\s+(?:terminal|powershell)\s*:?\s+(.+)$|^\s*(?:box box,?\s+)?(?:roda|rode|executa|execute)\s+o\s+comando\s*:?\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); return !m.Success ? null : (m.Groups[1].Success ? m.Groups[1] : m.Groups[2]).Value.Trim(); }
        internal static Wish Order(string command, string folder, DateTime now) { return new Wish { Plug = Id, Tool = "comando", Data = Ai.Js().Serialize(Ai.Map("comando", command.Trim(), "pasta", folder)), Time = Store.Stamp(now), Ask = Tell(command, null, folder, false) }; }
        internal static Reply Typed(string text, Diary d, Around a)
        {
            string c = Typed(text); if (c == null || a.Alone) return null; if (!d.Setup.Shell) return new Reply(Lang.T("O terminal está desligado. Você liga em Ajustes, Agente, e mesmo assim eu mostro cada comando antes.")); string no = Refuse(c); if (no != null) return new Reply(no); string f = Folder(null); d.Wish = Order(c, f, a.Now); d.Dirty = true; return new Reply(Tell(c, null, f, false));
        }
        /// After the yes. Everything is checked again, because the settings may have changed.
        internal static Reply Go(Wish w, Diary d)
        {
            object o = null; try { o = Ai.Js().DeserializeObject(w.Data); } catch (ArgumentException) { } string c = Ai.Get(o, "comando") as string, f = Folder(Ai.Get(o, "pasta") as string), no = !d.Setup.Shell ? Lang.T("O terminal foi desligado em Ajustes.") : Refuse(c); if (no != null) return new Reply(no); Reply r = new Reply(Lang.T("Rodando…")); r.Later = delegate { int code; string got = Run(c, f, out code); Keep(c, code); got = got.Trim(); string end = code == 0 ? Lang.T("Pronto.") : code == int.MinValue ? Lang.T("Passou de ") + Limit / 60000 + Lang.T(" minutos e eu parei.") : Lang.T("Terminou com erro (") + code + ")."; return got == "" ? end + Lang.T(" O comando não escreveu nada.") : end + "\n\n" + (got.Length > 1500 ? got.Substring(0, 1000) + "\n…\n" + got.Substring(got.Length - 450) : got); }; return r;
        }
        internal static string Run(string command, string folder, out int code)
        {
            ProcessStartInfo i = new ProcessStartInfo(Exe, "-NoLogo -NoProfile -NonInteractive -Command " + Quote("[Console]::OutputEncoding=[Text.Encoding]::UTF8\n" + command)); i.WorkingDirectory = folder; i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = i.RedirectStandardError = i.RedirectStandardInput = true; i.StandardOutputEncoding = i.StandardErrorEncoding = Encoding.UTF8; Leash.Bare(i.EnvironmentVariables); StringBuilder b = new StringBuilder(); DataReceivedEventHandler add = delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (b) if (b.Length < 200000) b.AppendLine(e.Data); };
            try { using (Leash leash = new Leash()) using (Process p = Process.Start(i)) { bool held = leash.Hold(p); p.OutputDataReceived += add; p.ErrorDataReceived += add; p.BeginOutputReadLine(); p.BeginErrorReadLine(); p.StandardInput.Close(); if (p.WaitForExit(Limit)) { leash.Spare(); p.WaitForExit(2000); code = p.ExitCode; } else { code = int.MinValue; if (!held) Leash.End(p); } } }
            catch (System.ComponentModel.Win32Exception e) { code = -1; return e.Message; } catch (InvalidOperationException e) { code = -1; return e.Message; } lock (b) return b.ToString();
        }
        /// One argument exactly as it was written, by the rules every Windows program follows to read it.
        internal static string Quote(string s) { return "\"" + Regex.Replace(Regex.Replace(s, "(\\\\*)\"", "$1$1\\\""), @"(\\+)$", "$1$1") + "\""; }
        internal static string Log { get { return Past.Folder == null ? null : Path.Combine(Past.Folder, "comandos.txt"); } }
        static void Keep(string c, int code) { string f = Log; if (f == null) return; try { if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString(Lang.F("dd/MM/yyyy HH:mm"), Lang.Culture) + (code == 0 ? "" : Lang.T("  (erro)")) + "\r\n" + Secrets.Cover(c.Trim()).Replace("\n", "\r\n") + "\r\n\r\n", Encoding.UTF8); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
