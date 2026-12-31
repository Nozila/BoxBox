using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        /// A slow computer is not a broken version. The time is pretended.
        static void Slower_()
        {
            Check("sem medida ainda, três minutos; depois, quatro vezes a abertura mais lenta daqui", Renew.Patience(new List<int>()) == 180000 && Renew.Patience(new List<int> { 2000, 3000 }) == 45000 && Renew.Patience(new List<int> { 20000, 70000, 30000 }) == 280000 && Renew.Patience(new List<int> { 500000 }) == 600000);
            Func<int, int, int, int> run = delegate(int opens, int dies, int most) { int now = 0; return Renew.Lives(delegate { return now >= opens && now < dies; }, delegate { return now >= dies; }, most, delegate(int ms) { now += ms; }); };
            Check("abre em 70 s em um PC lento: antes levava a culpa, agora é viva", run(70000, 1 << 30, 280000) == 1); Check("fechou sozinha: não espera o prazo inteiro", run(1 << 29, 3000, 280000) == 0 && run(2000, 6000, 280000) == 0); Check("ainda abrindo no fim do prazo não é o mesmo que quebrada", run(1 << 29, 1 << 30, 45000) == -1);
            Room_(delegate(string at)
            {
                string sub = Path.Combine(at, Renew.Folder), exe = Path.Combine(at, "BoxBox.exe"), from = Path.Combine(sub, "BoxBox.exe"); Directory.CreateDirectory(sub); File.WriteAllText(exe, "antiga"); File.WriteAllText(from, "nova"); Renew.Keep(at, new Renewal { Version = "9.1.0", Ready = true }); int again = 0; Func<bool> go = delegate { return Renew.Swap(at, from, delegate { return false; }, delegate { }, delegate { again++; }, false, delegate { return 180000; }); };
                bool ok = go(); Renewal r = Renew.Read(at); string said = Renew.Told(at); Check("lenta uma vez: volta a de antes, a nova não é recusada e espera um dia (" + said + ")", !ok && again == 1 && File.ReadAllText(exe) == "antiga" && r.Refused == null && r.Ready && r.Slow != null && Renew.Waits(r, DateTime.Now) && said != null && said.Contains("3 min") && !said.Contains("não abriu"));
                ok = go(); r = Renew.Read(at); Check("lenta de novo, já com o dobro do tempo: aí ela é deixada de lado", !ok && again == 2 && r.Refused != null && r.Slow == null && Renew.Told(at).Contains("não abriu"));
                for (int i = 1; i <= 9; i++) BoxBox.Opening.Learn(at, i * 1000, Renew.Opened); List<int> l = BoxBox.Opening.Past(at, Renew.Opened); Check("o tempo de abrir fica guardado à parte do da janela", l.Count == 7 && l[6] == 9000 && BoxBox.Opening.Past(at).Count == 0 && Array.IndexOf(Install.Data, Renew.Opened) >= 0); File.Delete(Path.Combine(at, Renew.Opened)); Renew.Clocked(at); Check("e é medido de verdade", BoxBox.Opening.Past(at, Renew.Opened).Count == 1);
            });
        }
        /// Back to an older version, which writes the settings without what it does not know, and forward again.
        static void Regained_()
        {
            Room_(delegate(string at)
            {
                string kept = Path.Combine(at, "versao-9.2"), far = Path.Combine(at, "versao-9.9"), now = Path.Combine(at, "boxbox.json"), talk = Path.Combine(at, Diary.Name); Directory.CreateDirectory(kept); Directory.CreateDirectory(far);
                Config full = new Config(); full.Repair(); full.GpuWarm = 80; full.IdleMinutes = 3; full.Tape.Own = true; full.Profiles["lua-torta"] = new GameProfile { Name = "Lua Torta" }; full.Profiles["mar-de-vidro"] = new GameProfile { Name = "Mar de Vidro" }; full.Presets.Add(Preset.Of(full, "Noite")); full.Repair(); int warm = full.GpuWarm; File.WriteAllText(Path.Combine(kept, "boxbox.json"), full.Json()); Config odd = full.Clone(); odd.IdleMinutes = 59; File.WriteAllText(Path.Combine(far, "boxbox.json"), odd.Json());
                Dictionary<string, object> old = (Dictionary<string, object>)Ai.Js().DeserializeObject(full.Json()); old.Remove("GpuWarm"); old["IdleMinutes"] = 12; ((Dictionary<string, object>)old["Tape"]).Remove("Own"); ((Dictionary<string, object>)old["Profiles"]).Remove("mar-de-vidro"); ((Dictionary<string, object>)((object[])old["Presets"])[0]).Remove("GpuWarm"); File.WriteAllText(now, Ai.Js().Serialize(old));
                File.WriteAllText(Path.Combine(kept, Diary.Name), "{\"City\":\"Lua\",\"Notes\":[{\"Text\":\"apagada\"}],\"Setup\":{\"Volume\":40,\"Heard\":true}}"); File.WriteAllText(talk, "{\"Notes\":[],\"Setup\":{\"Volume\":70}}");
                Check("os ajustes vêm da versão que está voltando, e não de uma mais nova que ela", Regain.From(at, "9.1", "9.2") == kept && Regain.From(at, "9.1", "9.10") == far && Regain.From(at, "9.2", "9.2") == null && Regain.From(at, "9.2", "9.1") == null && Regain.From(at, "", "") == null); int n = Regain.Give(at, "9.1", "9.2"); Config c = Config.Load(now); Diary d = Diary.Load(talk);
                Check("o que a antiga não conhecia volta (" + n + ")", n == 4 && warm > 0 && c.GpuWarm == warm && c.Tape.Own && c.Presets.Count == 1 && c.Presets[0].GpuWarm == warm && d.Setup.Heard); Check("o que a pessoa mudou na antiga fica como ela deixou", c.IdleMinutes == 12 && c.Profiles.ContainsKey("lua-torta") && !c.Profiles.ContainsKey("mar-de-vidro") && d.Setup.Volume == 70); Check("e o que ela apagou da conversa não volta", d.Notes.Count == 0 && string.IsNullOrEmpty(d.City)); Check("de novo, não há nada a devolver", Regain.Give(at, "9.1", "9.2") == 0);
                File.WriteAllText(now, "{lixo"); Check("arquivo quebrado não para a atualização", Regain.Give(at, "9.1", "9.2") == 0 && File.ReadAllText(now) == "{lixo");
            });
        }
        static void EpicSays_()
        {
            string with = Rivals.Fresh_(true), none = Rivals.Fresh_(false); Check("Epic nova: diz por que falta a lista da conta e o que dá para fazer", with.Contains("senha") && with.Contains("GOG Galaxy") && !with.Contains("instale") && none.Contains("instale o GOG Galaxy")); Uri u; Check("a lista de desejos dela abre só na página da própria Epic", Uri.TryCreate(Ui.EpicList, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == "store.epicgames.com");
        }
        /// Changing the account of Steam says what it costs before closing anything. Pretend Steam.
        static void Warned_()
        {
            string coming = "Mar de Vidro"; bool open = true; DateTime now = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc); List<string> did = new List<string>(); Turnstile.Ways w = new Turnstile.Ways { Now = delegate { return "1"; }, Open = delegate { return open; }, Playing = delegate { return false; }, Busy = delegate { return false; }, Coming = delegate { return coming; }, Clock = delegate { return now; }, Choose = delegate(string s) { did.Add("conta " + s); return true; }, Wait = delegate { }, Start = delegate(string what, string how) { did.Add(how); if (how == "-shutdown") open = false; } };
            string[] leo = { "Leo", "conta_b", "2", "1" }, bia = { "Bia", "conta_c", "3", "0" }; Func<string[], string> go = delegate(string[] who) { did.Clear(); return Turnstile.Play(w, "steam.exe", "9999991", who, delegate { }); }; Turnstile.Forget();
            string said = go(leo); Check("Steam baixando: avisa e não fecha nada (" + said + ")", said != null && said.Contains("Mar de Vidro") && did.Count == 0); now = now.AddSeconds(.3); Check("dois cliques seguidos ainda são um pedido", go(leo) != null && did.Count == 0); now = now.AddSeconds(5); Check("pedido de novo depois de avisar: troca", go(leo) == null && did.Contains("conta conta_b") && did.Contains("-shutdown"));
            Turnstile.Forget(); open = true; now = now.AddSeconds(5); go(leo); now = now.AddMinutes(4); Check("um aviso antigo não vale como sim", go(leo) != null && did.Count == 0); coming = null; Turnstile.Forget(); said = go(bia); Check("senha que a Steam não lembra é dita antes (" + said + ")", said != null && said.Contains("Bia") && said.Contains("senha") && did.Count == 0); now = now.AddSeconds(5); coming = "Lua Torta"; Check("se começou um download depois do aviso, avisa outra vez", go(bia) != null && did.Count == 0); coming = null; Turnstile.Forget(); Check("sem download e com a senha lembrada, troca direto", go(leo) == null); Turnstile.Forget();
            List<string[]> all = Depot.Accounts("\"users\"\n{\n\"76561197960265739\"\n{\n\"AccountName\" \"conta_a\"\n\"PersonaName\" \"Ana\"\n\"RememberPassword\" \"1\"\n}\n\"76561197960265750\"\n{\n\"AccountName\" \"conta_b\"\n\"PersonaName\" \"Leo\"\n\"RememberPassword\" \"0\"\n}\n\"76561197960265751\"\n{\n\"AccountName\" \"conta_c\"\n\"PersonaName\" \"Bia\"\n}\n}"); Check("lê de quem a Steam lembra a senha, e não inventa quando ela não diz", all.Count == 3 && all[0][3] == "1" && all[1][3] == "0" && all[2][3] == "");
            Room_(delegate(string at) { string apps = Path.Combine(at, "steamapps"); Directory.CreateDirectory(apps); Directory.CreateDirectory(Path.Combine(at, "logs")); Directory.CreateDirectory(Path.Combine(at, "config")); File.WriteAllText(Path.Combine(apps, "appmanifest_9999991.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"9999991\"\n\t\"name\"\t\t\"Lua Torta\"\n\t\"StateFlags\"\t\t\"1048578\"\n\t\"BytesToDownload\"\t\t\"100\"\n\t\"BytesDownloaded\"\t\t\"40\"\n}"); Check("o jogo que a Steam baixa agora, lido do que ela escreve", Loads.Coming(at, true) == "Lua Torta" && Loads.Coming(at, false) == null); File.WriteAllText(Path.Combine(at, @"logs\content_log.txt"), "[2026-05-04 12:00:00] AppID 9999991 App update changed : None"); Check("parado não conta como baixando", Loads.Coming(at, true) == null); });
        }
        /// Many saving the same file at the same moment: nobody hears that it failed, and what stays is one whole version. put: with the turn of each one, and as one that does not know the turn.
        static void Saving_()
        {
            foreach (bool turn in new bool[] { true, false }) Room_(delegate(string at)
            {
                string file = Path.Combine(at, "ajustes.json"); int bad = 0, half = 0, left = 6; bool stop = false; Func<int, int, string> text = delegate(int who, int n) { return "{\"who\":" + who + ",\"n\":" + n + ",\"x\":\"" + new string((char)('a' + who), 3000 + who * 500) + "\"}"; };
                System.Threading.Thread look = new System.Threading.Thread(delegate() { while (!System.Threading.Volatile.Read(ref stop)) try { string s = Store.Text(file); if (!s.StartsWith("{") || !s.EndsWith("\"}")) half++; } catch (IOException) { } catch (UnauthorizedAccessException) { } finally { System.Threading.Thread.Sleep(4); } }); using (System.Threading.ManualResetEvent end = new System.Threading.ManualResetEvent(false))
                {
                    for (int w = 0; w < 6; w++) { int who = w; System.Threading.Thread t = new System.Threading.Thread(delegate() { for (int n = 0; n < 25; n++) try { string s = text(who, n); if (turn || who > 0) { if (!Store.Write(file, s, n % 2 == 0)) System.Threading.Interlocked.Increment(ref bad); } else for (int i = 0; !Store.Put_(file, Encoding.UTF8.GetBytes(s), false, i == Store.Tries); i++) System.Threading.Thread.Sleep(2 + 3 * i); } catch (Exception) { System.Threading.Interlocked.Increment(ref bad); } if (System.Threading.Interlocked.Decrement(ref left) == 0) end.Set(); }); t.IsBackground = true; t.Start(); }
                    look.IsBackground = true; look.Start(); bool all = end.WaitOne(60000); System.Threading.Volatile.Write(ref stop, true); look.Join(2000); string kept = File.ReadAllText(file); Check((turn ? "seis gravando o mesmo arquivo, cada um na sua vez" : "um que não conhece a vez no meio dos outros") + ": nenhuma falha falsa (" + bad + ")", all && (turn ? bad == 0 : bad <= 3)); /* 125 writes against one that never waits for its turn: on a slow machine it wins a few times */ Check("e ninguém lê nem guarda metade", half == 0 && kept.StartsWith("{") && kept.EndsWith("\"}") && !File.Exists(file + ".novo"));
                }
            });
        }
        /// One device that thinks for too long: the others go on, and it is named. The devices are invented.
        static void Tardy_()
        {
            using (Toy a = Toy.Web(delegate { return Ok_("{\"on\":true,\"bri\":128}"); })) using (Toy slow = new Toy(delegate(Stream s) { s.ReadByte(); System.Threading.Thread.Sleep(2500); }))
            {
                Smart.Port = ":" + a.Port; Lan.Edit(delegate(Lan w) { w.All.Clear(); Thing x = new Thing { Id = "a", Ip = "127.0.0.1", Name = "Luz da sala", Here = true }, y = new Thing { Id = "y", Ip = "127.0.0.1", Name = "Abajur da Bia", Here = true }; x.Doors["wled"] = "1"; y.Doors["yeelight"] = slow.Port.ToString(); w.All.Add(x); w.All.Add(y); }); List<string> silent = new List<string>(); System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); List<HomeAct> l = HomeScenes.Snap(silent, 700); long took = t.ElapsedMilliseconds;
                Check("cena: quem passou do prazo é dito pelo nome, e os outros entram (" + string.Join(", ", silent.ToArray()) + ")", l.Count == 1 && l[0].Thing == "a" && silent.Count == 1 && silent[0].StartsWith("Abajur da Bia") && silent[0] != "Abajur da Bia" && took < 2300); System.Threading.Thread.Sleep(2600); Check("e a resposta atrasada não muda a lista já entregue", l.Count == 1 && silent.Count == 1);
                HomeScene s = new HomeScene { Name = "Noite" }; s.All.Add(new HomeAct { Thing = "a", Name = "Luz da sala", On = true }); s.All.Add(new HomeAct { Thing = "y", Name = "Abajur da Bia", On = true }); string said = HomeScenes.Run(s, 700); Check("ativar a cena também diz quem não respondeu a tempo: " + said, said.Contains("1 de 2") && said.Contains("Abajur da Bia: passou do prazo") && !said.Contains("Luz da sala:"));
            }
        }
        /// A relay with the name of the factory may be the button of a gate: one yes, once.
        static void Relays_()
        {
            Func<string, string, string, Thing> make = delegate(string name, string way, string kind) { Thing t = new Thing { Id = "r", Ip = "127.0.0.1", Name = name, Kind = kind, Here = true }; t.Doors[way] = "2"; return t; };
            foreach (string s in new string[] { "shellyplus1-a8032ab1", "Tasmota", "Relé 2", "Entrada", "Sonoff mini" }) Check("relé que não diz o que liga pergunta uma vez: " + s, Smart.Vague(make(s, "shelly", "plug")) && !Smart.Guards(make(s, "shelly", "plug"))); foreach (string s in new string[] { "Luz da varanda", "TP-LINK_Smart Plug_1A2B", "Cafeteira", "Ventilador do quarto" }) Check("nome claro não pergunta: " + s, !Smart.Vague(make(s, "kasa", "plug"))); Check("luz de verdade e portão não passam por essa pergunta", !Smart.Vague(make("shelly-1", "shelly", "light")) && !Smart.Vague(make("Sala", "wled", null)) && !Smart.Vague(make("Portão", "shelly", "plug")));
            int sets = 0; using (Toy a = Toy.Web(delegate(string q) { if (q.Contains("Switch.Set")) sets++; return Ok_("{\"switch:0\":{\"output\":false}}"); }))
            {
                Smart.Port = ":" + a.Port; Lan.Edit(delegate(Lan w) { w.All.Clear(); w.When = Store.Stamp(DateTime.Now); w.All.Add(make("Entrada", "shelly", "plug")); }); HomeAct act = new HomeAct { Thing = "r", Name = "Entrada", On = true }; HomeScene s = new HomeScene { Name = "Sair" }; s.All.Add(act); string ran = HomeScenes.Run(s); Check("cena não passa por cima da pergunta: " + ran, sets == 0 && ran.Contains("0 de 1") && ran.Contains("portão"));
                Diary d = new Diary(); Around near = new Around(); near.Now = DateTime.Now; near.Config = new Config(); near.Alone = true; string all = " liga a entrada "; Reply r = HomeTalk.Answer("liga a entrada", all, d, near); Check("sem ninguém aqui, não faz nem deixa a pergunta", r != null && r.Later == null && d.Wish == null && sets == 0); near.Alone = false; r = HomeTalk.Answer("liga a entrada", all, d, near); Check("pela conversa, pergunta antes: " + (r == null ? "" : r.Text), r != null && r.Later == null && d.Wish != null && d.Wish.Tool == "relay" && r.Text.Contains("portão") && sets == 0);
                string did = HomeTalk.Sure(d.Wish.Tool, d.Wish.Data); Check("com o sim, faz e guarda: " + did, sets == 1 && Lan.Now.Find("r").Sure); r = HomeTalk.Answer("liga a entrada", all, new Diary(), near); if (r != null && r.Later != null) r.Later(); Check("e não pergunta de novo", r != null && r.Later != null && sets == 2); Thing seen = make("Entrada", "shelly", "plug"); Lan w_ = Lan.Now; Lan.Merge(w_, new List<Thing> { seen }, w_.Gate, DateTime.Now); Check("o sim continua depois de olhar a rede outra vez", seen.Sure);
            }
        }
        /// A list that is written while it is read, so that the size of it is nowhere in memory.
        sealed class Brook : Stream
        {
            readonly byte[] head, one, foot; readonly long times; long at; public Brook(string head, string one, long times, string foot) { this.head = Encoding.UTF8.GetBytes(head); this.one = Encoding.UTF8.GetBytes(one); this.foot = Encoding.UTF8.GetBytes(foot); this.times = times; }
            public override int Read(byte[] b, int from, int n) { int got = 0; while (got < n && at < Length) { long x = at - head.Length, all = one.Length * times; b[from + got++] = x < 0 ? head[at] : x < all ? one[x % one.Length] : foot[x - all]; at++; } return got; }
            public override long Length { get { return head.Length + one.Length * times + foot.Length; } } public override long Position { get { return at; } set { at = value; } } public override bool CanRead { get { return true; } } public override bool CanSeek { get { return true; } } public override bool CanWrite { get { return false; } } public override void Flush() { } public override long Seek(long o, SeekOrigin w) { throw new NotSupportedException(); } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int x, int n) { throw new NotSupportedException(); }
        }
        static bool Broken_(Action a) { try { a(); return false; } catch (InvalidDataException) { return true; } catch (System.Xml.XmlException e) { return e.InnerException is InvalidDataException; } }
        static void Brook_()
        {
            string system = "<SupportedSystems><Brand><Display>Torta</Display><Model systemID=\"0B00\" /></Brand></SupportedSystems>"; Brook big = new Brook("<ManifestIndex>", "<GroupManifest>" + system + "<Nada>" + new string('x', 4000) + "</Nada></GroupManifest>", 12000, "<GroupManifest>" + system.Replace("0B00", "0A5B") + "<ManifestInformation path=\"Torta.cab\" /></GroupManifest></ManifestIndex>");
            GC.Collect(); long before = GC.GetTotalMemory(true), most = 0; int n = 0; string at = Packed.Place(big, "0a5b"); foreach (System.Xml.XmlElement e in Packed.Each(big, "GroupManifest")) if (++n % 2000 == 0) most = Math.Max(most, GC.GetTotalMemory(true) - before); Check("lista de " + big.Length / 1048576 + " MB lida até o fim com " + most / 1024 + " KB a mais na memória", at == "Torta.cab" && n == 12001 && most < 8 << 20); Packed.Model = null;
            Check("uma peça sozinha, um texto ou um atributo sem fim são recusados, sem encher a memória", Broken_(delegate { foreach (System.Xml.XmlElement e in Packed.Each(new Brook("<a><b>", "<c/>", 2 << 20, "</b></a>"), "b")) { } }) && Broken_(delegate { foreach (System.Xml.XmlElement e in Packed.Each(new Brook("<a><b>", "xxxx", 2 << 20, "</b></a>"), "b")) { } }) && Broken_(delegate { foreach (System.Xml.XmlElement e in Packed.Each(new Brook("<a><b c=\"", "xxxx", 2 << 20, "\" /></a>"), "b")) { } })); int k = 0; foreach (System.Xml.XmlElement e in Packed.Each(new Brook("<a><d>", "<c/>", 2 << 20, "</d><b/></a>"), "b")) k++; Check("o que não interessa passa sem ser guardado", k == 1);
        }
    }
}
