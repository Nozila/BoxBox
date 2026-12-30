using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A pretend page of releases and a pretend protected folder. The "program" is a text with its name and number, and nothing of it is ever opened.
        sealed class Stand_
        {
            const string List = "https://api.github.com/repos/Nozila/BoxBox/releases?per_page=10", Files = "https://github.com/Nozila/BoxBox/releases/download/", Far = "https://release-assets.githubusercontent.com/";
            public readonly string Home; public readonly Dictionary<string, Steward.Web> Web = new Dictionary<string, Steward.Web>(); public readonly List<string> Went = new List<string>(), Tried = new List<string>(); readonly List<string> releases = new List<string>(); public DateTime Now = new DateTime(2027, 1, 3, 12, 0, 0); public bool Game, Answers = true; public Action Between = delegate { }; public string Key = "";
            public Stand_(string root) { Home = Path.Combine(root, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Home); File.WriteAllText(To, "Box Box|4.9.0.0"); }
            public string To { get { return Path.Combine(Home, "BoxBox.exe"); } } public string Next { get { return Path.Combine(Home, @"nova\BoxBox.exe"); } } public string Has { get { return File.ReadAllText(To); } }
            public static string Sum(string s) { using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant(); }
            public static Steward.Web Page(string s) { return new Steward.Web { Code = 200, Body = Encoding.UTF8.GetBytes(s) }; } public static Steward.Web Turn(string to) { return new Steward.Web { Code = 302, Place = to }; }
            /// One release, as GitHub shows it: each file is a step away, at another address.
            public Stand_ Out(string tag, string body = null, string sum = null, bool draft = false, string digest = null, string sign = null)
            {
                body = body ?? "Box Box|" + tag.Substring(1) + ".0"; string at = Files + tag + "/"; releases.Insert(0, "{\"tag_name\":\"" + tag + "\",\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":true,\"published_at\":\"2027-01-02T10:00:00Z\",\"assets\":[{\"name\":\"BoxBox.exe\",\"browser_download_url\":\"https://exemplo.com/outro.exe\"" + (digest == null ? "" : ",\"digest\":\"sha256:" + digest + "\"") + "},{\"name\":\"SHA256SUMS.txt\"}" + (sign == null ? "" : ",{\"name\":\"BoxBox.exe.assinatura\"}") + "]}"); Web[List] = Page("[" + string.Join(",", releases.ToArray()) + "]");
                Web[at + "BoxBox.exe"] = Turn(Far + tag + "/exe?x=1"); Web[Far + tag + "/exe?x=1"] = Page(body); Web[at + "SHA256SUMS.txt"] = Turn(Far + tag + "/sums"); Web[Far + tag + "/sums"] = Page((sum ?? Sum(body)) + "  BoxBox.exe\r\n"); if (sign != null) Web[at + "BoxBox.exe.assinatura"] = Page(sign); return this;
            }
            public Steward Made()
            {
                Steward s = new Steward(Home); s.Get = delegate(string url, long most) { lock (Went) Went.Add(url); Steward.Web w; return Web.TryGetValue(url, out w) ? w : new Steward.Web { Code = 404 }; }; s.Busy = delegate { return Game; }; s.Safe = delegate { return true; }; s.Who = delegate(string f) { string[] p = File.ReadAllText(f).Split('|'); return new string[] { p[0], p.Length > 1 ? p[1] : null }; };
                s.Answers = delegate(string f) { Tried.Add(File.ReadAllText(f)); return Answers; }; s.Between = delegate { Between(); }; s.Clock = delegate { return Now; }; s.Key = Key; return s;
            }
            public string Knock() { return Made().Turn(); }
            public bool Same(string why) { return Knock() == why && Has == "Box Box|4.9.0.0" && Tried.Count == 0; }
        }
        /// The part with permission renews itself, and nobody else can use that to run anything.
        static void Steward_()
        {
            string root = Path.Combine(Path.GetTempPath(), "BoxBoxTeste-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root); try
            {
                Stand_ x = new Stand_(root).Out("v4.8.0").Out("v4.10.0"); Check("parte com permissão: a publicada e maior entra sozinha", x.Knock() == null && x.Has == "Box Box|4.10.0.0" && x.Tried.Count == 1 && !File.Exists(x.Next)); StewardNote n = Steward.Read(x.Home); Check("e a troca fica anotada, da qual para a qual", n.From == "4.9.0" && n.To == "4.10.0" && n.When == Store.Stamp(x.Now) && n.Fails == 0 && n.Why == null);
                Check("o endereço do arquivo sai do número, e não do que a resposta diz", !x.Went.Exists(delegate(string u) { return u.Contains("exemplo.com"); }));
                Check("versão menor não entra", new Stand_(root).Out("v4.8.0").Same("nada")); Check("versão igual não entra", new Stand_(root).Out("v4.9.0", "Box Box|4.9.0.0 outra").Same("nada")); Check("rascunho não entra", new Stand_(root).Out("v4.10.0", null, null, true).Same("nada")); Check("número com caminho dentro não vale como versão", new Stand_(root).Out("v4.10.0/../../x", "Box Box|4.10.0.0").Same("nada"));
                Check("impressão digital errada não entra", new Stand_(root).Out("v4.10.0", null, Stand_.Sum("outro")).Same("soma")); Check("a página e a lista têm de dizer a mesma impressão digital", new Stand_(root).Out("v4.10.0", null, null, false, Stand_.Sum("outro")).Same("soma")); string h = Stand_.Sum("a"); Check("duas linhas sobre o programa valem como nenhuma", Steward.Line(h + "  BoxBox.exe\n") == h && Steward.Line(h + "  BoxBox.exe\n" + Stand_.Sum("b") + "  BoxBox.exe\n") == null && Steward.Line(h + "  BoxBox.exe.txt") == null && Steward.Line("") == null);
                Check("arquivo de outro programa não entra", new Stand_(root).Out("v4.10.0", "Outro|4.10.0.0").Same("versao")); Check("programa antigo com número novo na página não entra", new Stand_(root).Out("v4.10.0", "Box Box|4.8.0.0").Same("versao"));

                foreach (string bad in new string[] { "https://exemplo.com/x", "http://release-assets.githubusercontent.com/x", "https://github.com.exemplo.com/x", "https://github.com@exemplo.com/x", "https://github.com:8443/x", "file:///C:/x.exe", @"\\exemplo\x.exe" }) { x = new Stand_(root).Out("v4.10.0"); x.Web["https://github.com/Nozila/BoxBox/releases/download/v4.10.0/BoxBox.exe"] = Stand_.Turn(bad); foreach (string u in new string[] { bad, "https://github.com.exemplo.com/x", "https://exemplo.com/x" }) x.Web[u] = Stand_.Page("Box Box|4.10.0.0"); Check("não segue para fora do GitHub: " + bad, x.Same("host") && !x.Went.Contains(bad)); }
                x = new Stand_(root).Out("v4.10.0"); x.Web["https://github.com/Nozila/BoxBox/releases/download/v4.10.0/BoxBox.exe"] = Stand_.Turn("/Nozila/BoxBox/releases/download/v4.10.0/BoxBox.exe"); Check("volta sem fim de endereços para", x.Same("host") && x.Went.Count < 12);
                x = new Stand_(root).Out("v4.10.0"); x.Web["https://release-assets.githubusercontent.com/v4.10.0/sums"].Body = new byte[70000]; Check("resposta maior do que o limite é recusada", x.Same("tamanho")); string stop = null; try { Steward.Take(new MemoryStream(new byte[200000]), 100000, 60); } catch (Steward.Stop e) { stop = e.Why; } Check("e a leitura para no limite, sem guardar o resto", stop == "tamanho" && Steward.Take(new MemoryStream(new byte[90000]), 100000, 60).Length == 90000);

                x = new Stand_(root).Out("v4.10.0"); Stand_ y = x; x.Between = delegate { File.WriteAllText(y.Next, "Box Box|4.10.0.0 trocado"); }; Check("arquivo trocado entre conferir e pôr no lugar não entra", x.Same("trocado") && !File.Exists(x.Next));
                string away = Path.Combine(root, "fora"); Directory.CreateDirectory(away); x = new Stand_(root).Out("v4.10.0"); Junction_(Path.Combine(x.Home, "nova"), away); Check("atalho de pasta no caminho para tudo antes de escrever", Directory.Exists(Path.Combine(x.Home, "nova")) && x.Same("pasta") && x.Went.Count == 0 && Directory.GetFiles(away).Length == 0); Directory.Delete(Path.Combine(x.Home, "nova"));
                x = new Stand_(root).Out("v4.10.0"); y = x; string late = Path.Combine(y.Home, "nova"); x.Between = delegate { Directory.Delete(late, true); Junction_(late, away); File.WriteAllText(Path.Combine(away, "BoxBox.exe"), "Box Box|4.10.0.0"); }; Check("e também o que aparece no meio", x.Same("pasta") || Steward.Read(x.Home).Why == "trocado" && x.Has == "Box Box|4.9.0.0"); Directory.Delete(late);
                Check("pasta que um programa comum pode mudar não serve", !Steward.Firm(root) && Steward.Firm(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));

                x = new Stand_(root).Out("v4.10.0"); x.Game = true; Check("com jogo aberto nem procura, nem gasta a vez", x.Same("jogo") && x.Went.Count == 0 && Steward.Read(x.Home).Tried == null); x.Game = false; y = x; x.Between = delegate { y.Game = true; }; Check("jogo que abriu durante o download também espera", x.Same("jogo") && Steward.Read(x.Home).Fails == 0); int went = x.Went.Count; x.Game = false; x.Between = delegate { }; x.Now = x.Now.AddHours(2); Check("e depois entra sem baixar de novo", x.Knock() == null && x.Has == "Box Box|4.10.0.0" && !x.Went.GetRange(went, x.Went.Count - went).Exists(delegate(string u) { return u.EndsWith("BoxBox.exe"); }));
                Check("jogo conhecido pelo endereço, em qualquer sessão", Library.Looks(@"D:\SteamLibrary\steamapps\common\Lua Torta\lua.exe") && Library.Looks(@"E:\Jogos\Lua Torta\lua.exe") && !Library.Looks(@"C:\Program Files\Editor\editor.exe") && !Library.Looks(@"C:\Program Files\Epic Games\Launcher\EpicGamesLauncher.exe"));

                x = new Stand_(root).Out("v4.10.0"); x.Answers = false; Check("a nova que não responde sai, e a de antes volta", x.Knock() == "resposta" && x.Has == "Box Box|4.9.0.0" && x.Tried.Count == 1 && !File.Exists(x.Next)); x.Now = x.Now.AddHours(2); Check("e essa versão não é tentada de novo", x.Knock() == "nada" && x.Tried.Count == 1 && Steward.Stuck(Steward.Read(x.Home), x.Now)); x.Answers = true; x.Out("v4.11.0"); x.Now = x.Now.AddHours(2); Check("mas a seguinte é", x.Knock() == null && x.Has == "Box Box|4.11.0.0" && !Steward.Stuck(Steward.Read(x.Home), x.Now));

                x = new Stand_(root).Out("v4.8.0"); y = x; List<Thread> all = new List<Thread>(); for (int i = 0; i < 12; i++) { Thread t = new Thread(delegate() { y.Knock(); }); all.Add(t); t.Start(); } foreach (Thread t in all) t.Join(); for (int i = 0; i < 12; i++) x.Knock(); Check("rajada de pedidos: uma pergunta ao GitHub por hora", x.Went.Count == 1 && x.Knock() == "cedo"); x.Now = x.Now.AddMinutes(61); x.Knock(); Check("e na hora seguinte pergunta de novo", x.Went.Count == 2);
                x = new Stand_(root).Out("v4.10.0"); Directory.CreateDirectory(Path.Combine(x.Home, Steward.Name)); Check("sem onde anotar a vez, não procura: não haveria limite", x.Same("disco") && x.Went.Count == 0);

                System.Xml.XmlDocument d = new System.Xml.XmlDocument(); d.LoadXml(Steward.Xml(@"C:\A & B\BoxBox.exe", Steward.Mode, "PT1H", 7)); Check("quem pede não consegue passar nada: a tarefa tem um argumento fixo e roda como o sistema", d.GetElementsByTagName("Arguments")[0].InnerText == Steward.Mode && !d.InnerXml.Contains("$(") && d.GetElementsByTagName("UserId")[0].InnerText == "S-1-5-18" && d.GetElementsByTagName("Triggers")[0].ChildNodes.Count == 0);
                System.Security.AccessControl.RawSecurityDescriptor rules = new System.Security.AccessControl.RawSecurityDescriptor(Steward.Rules); bool only = true; foreach (System.Security.AccessControl.CommonAce a in rules.DiscretionaryAcl) if (a.SecurityIdentifier.Value != "S-1-5-18" && a.SecurityIdentifier.Value != "S-1-5-32-544") only &= (a.AccessMask & 0x500D0156) == 0; Check("e quem usa o computador só lê e inicia a tarefa, sem poder mudá-la", only && rules.DiscretionaryAcl.Count == 3);
                Check("aberta por um programa comum, ela não faz nada", Steward.Run() == 1); Check("a nova responde sem tocar na placa", Steward.Live() == Steward.Answer);

                x = new Stand_(root).Out("v4.10.0"); x.Web.Clear(); Check("sem internet não conta como falha, e só uma semana assim chama a pessoa", x.Same("rede") && !Steward.Stuck(Steward.Read(x.Home), x.Now.AddDays(1)) && Steward.Stuck(Steward.Read(x.Home), x.Now.AddDays(8))); x = new Stand_(root).Out("v4.10.0", null, Stand_.Sum("outro")); for (int i = 0; i < 3; i++) { Check("falha " + (i + 1) + ": ainda não chama", !Steward.Stuck(Steward.Read(x.Home), x.Now)); x.Knock(); x.Now = x.Now.AddHours(2); } Check("três falhas seguidas chamam, com o motivo", Steward.Stuck(Steward.Read(x.Home), x.Now) && Steward.Said(Steward.Read(x.Home).Why).Contains("publicado"));
                using (RSACryptoServiceProvider key = new RSACryptoServiceProvider(2048)) // made here and thrown away here
                {
                    key.PersistKeyInCsp = false; string pub = key.ToXmlString(false), body = "Box Box|4.10.0.0"; Func<string, string> sign = delegate(string t) { return Convert.ToBase64String(key.SignData(Encoding.ASCII.GetBytes(Steward.Sworn(t, Stand_.Sum(body))), "SHA256")); };
                    x = new Stand_(root).Out("v4.10.0", null, null, false, null, sign("v4.10.0")); x.Key = pub; Check("com chave do dono, a assinada entra", x.Knock() == null && x.Has == body); x = new Stand_(root).Out("v4.10.0"); x.Key = pub; Check("a sem assinatura não", x.Same("assinatura")); x = new Stand_(root).Out("v4.10.0", null, null, false, null, sign("v4.9.5")); x.Key = pub; Check("nem a assinada para outro número", x.Same("assinatura")); x = new Stand_(root).Out("v4.10.0", null, null, false, null, "lixo"); x.Key = pub; Check("nem com lixo no lugar", x.Same("assinatura"));
                }

                Check("botão Liberar: na primeira vez, e uma única vez para a parte que não sabe se atualizar", Steward.Need(false, false, false, true, true, false, false) == "first" && Steward.Need(true, true, false, true, true, false, false) == "last" && Steward.Need(true, true, false, true, true, false, true) == "");
                Check("depois do sim, versão nova que ainda não chegou não pede nada", Steward.Need(true, true, true, true, true, false, false) == "" && Steward.Need(true, true, true, false, false, false, false) == ""); Check("volta a pedir com ela desligada ou depois de falhar", Steward.Need(true, true, true, true, false, false, true) == "off" && Steward.Need(true, true, true, true, true, true, true) == "stuck" && Steward.Need(true, true, true, false, true, true, true) == "");
                Check("só bate na porta quando a parte é mais antiga, sem jogo e com a chave ligada", Steward.Worth(true, true, "4.10", "4.9", false, false) && !Steward.Worth(true, true, "4.10", "4.10.0.0", false, false) && !Steward.Worth(true, true, "4.9", "4.10", false, false) && !Steward.Worth(true, false, "4.10", "4.9", false, false) && !Steward.Worth(false, true, "4.10", "4.9", false, false) && !Steward.Worth(true, true, "4.10", "4.9", true, false) && !Steward.Worth(true, true, "4.10", "4.9", false, true));
                Steward.On(root, false); bool off = Steward.On(root); Steward.On(root, true); Check("a chave dos Ajustes fica guardada", !off && Steward.On(root) && !Steward.Knows(root)); string told = Steward.Story(new StewardNote { From = "4.9.0", To = "4.10.0", When = Store.Stamp(DateTime.UtcNow) }, true, true, "4.10", DateTime.UtcNow); Check("a última troca aparece em uma linha", told.Contains("4.9") && told.Contains("4.10") && !told.Contains("4.9.0") && Steward.Story(new StewardNote(), false, true, "4.9", DateTime.UtcNow).Contains("último"));
            }
            finally { Wipe(root); }
        }
        static void Junction_(string from, string to) { using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c mklink /J \"" + from + "\" \"" + to + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); } }
    }
}
