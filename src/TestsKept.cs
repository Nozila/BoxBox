using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// Fails until it is told to stop: for how long it waits before trying again.
        sealed class Deaf_ : Courier { internal int Tried, Cut; internal double Told; internal string At; internal Deaf_(Mail m) : base(new Phone { Id = "surdo", On = true, To = "1", User = "1" }, m) { } protected override void Run() { Interlocked.Increment(ref Tried); if (At != null) { Rest("GET", At, null, null, 60000, true); return; } throw new PhoneError(0, "caiu", Told, false); } protected override void Post(Slip s) { } public override void Check() { } }
        /// Says what it was told to say, for as many times as asked, and keeps what went.
        sealed class Mute_ : Courier { internal int Code, Times, Tried; internal bool Torn; internal readonly List<string> Went = new List<string>(); internal Mute_(Mail m) : base(new Phone { Id = "mudo", On = true, To = "1", User = "1" }, m) { } protected override void Run() { } public override void Check() { } protected override void Post(Slip s) { string t = s.Text; s.Part(delegate { Tried++; if (Torn && t == "rasgada") throw new IOException("x"); if (Times > 0 && !s.Notice) { Times--; throw new PhoneError(Code, "x", 0, false); } lock (Went) Went.Add(t); }); } }
        static void Long_T()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-longe-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<int, double> gap = Courier.Gap; Mail m = null; Mute_ c = null; try
            {
                Doubts.Look(dir); Courier.Gap = delegate { return .01; }; m = new Mail(delegate { return new Around(); }, delegate { return false; }, delegate { return false; }); c = new Mute_(m) { Code = 0, Times = 30 }; Mute_ d = c; Func<int> n = delegate { lock (d.Went) return d.Went.Count; }; c.Say(new Slip { Text = "Beber água", At = DateTime.Now.AddMinutes(-20) }); Check("muito tempo sem internet: a mensagem não some, e a hora dela aparece uma vez", Soon_(delegate { return n() == 1; }, 8000) && d.Tried == 31 && d.Went[0].EndsWith("Beber água") && d.Went[0].Split('(').Length == 2);
                c.Code = 500; c.Times = 9; c.Say(new Slip { Text = "recusada" }); c.Say(new Slip { Text = "seguinte" }); Check("recusada muitas vezes: não segura as outras, e ele diz que não foi", Soon_(delegate { return n() == 3; }, 8000) && d.Went.Contains("seguinte") && d.Went.Exists(delegate(string s) { return s.Contains("Não consegui mandar"); }) && !d.Went.Contains("recusada")); Check("e ela ainda pode ir", c.Resend("manda de novo") && Soon_(delegate { return n() == 4; }, 5000) && d.Went[3] == "recusada" && !c.Resend("manda de novo"));
                c.Torn = true; c.Say(new Slip { Text = "rasgada" }); c.Say(new Slip { Text = "depois" }); Check("arquivo que não abre não derruba o programa nem a fila", Soon_(delegate { return n() == 6; }, 5000) && d.Went.Contains("depois"));
            }
            finally { Courier.Gap = gap; if (c != null) c.Dispose(); if (m != null) m.Dispose(); Wipe(dir); }
        }
        static bool Soon_(Func<bool> yes, int ms) { for (int i = 0; i < ms / 20; i++) { if (yes()) return true; Thread.Sleep(20); } return yes(); }
        /// Sleeping, waking, and another user of Windows.
        static void Woke_T()
        {
            Presence_ s = new Presence_(); s.Told(Microsoft.Win32.SessionSwitchReason.SessionLock); bool there = s.Shut; bool back = s.Told(Microsoft.Win32.SessionSwitchReason.SessionUnlock); Check("bloquear e desbloquear", there && back && !s.Shut);
            s.Told(Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect); there = s.Shut; back = s.Told(Microsoft.Win32.SessionSwitchReason.ConsoleConnect); Check("outro usuário entrou, e este voltou sem o Windows dizer que desbloqueou", there && back && !s.Shut);
            s.Told(Microsoft.Win32.SessionSwitchReason.SessionLock); s.Told(Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect); back = s.Told(Microsoft.Win32.SessionSwitchReason.ConsoleConnect); Check("voltou para a tela de senha: ainda não está aqui", !back && s.Shut && s.Told(Microsoft.Win32.SessionSwitchReason.SessionUnlock) && !s.Shut);
            s.Told(Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect); Check("acesso de longe também conta como estar aqui", s.Told(Microsoft.Win32.SessionSwitchReason.RemoteConnect) && !s.Shut && !s.Told(Microsoft.Win32.SessionSwitchReason.SessionLogon));

            Mail m = new Mail(delegate { return new Around(); }, delegate { return false; }, delegate { return false; }); Deaf_ d = new Deaf_(m); try { d.Start(); Check("celular sem rede: tenta duas vezes e espera", Soon_(delegate { return d.Tried == 2; }, 5000)); Thread.Sleep(300); int n = d.Tried; d.Back(false); Check("acordou: tenta de novo na hora, e não oito segundos depois", n == 2 && Soon_(delegate { return d.Tried > 2; }, 1500)); } finally { d.Dispose(); }
            d = new Deaf_(m) { Told = 60 }; try { d.Start(); Soon_(delegate { return d.Tried == 1; }, 3000); d.Back(true); Thread.Sleep(600); Check("quando foi o serviço que pediu para esperar, espera", d.Tried == 1); } finally { d.Dispose(); }
            System.Net.Sockets.TcpListener dead = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); dead.Start(); d = new Deaf_(m) { At = "http://127.0.0.1:" + ((System.Net.IPEndPoint)dead.LocalEndpoint).Port + "/" }; try { d.Start(); Check("a linha está aberta e ninguém fala", Soon_(delegate { return dead.Pending(); }, 5000) && d.Tried == 1); Thread.Sleep(300); d.Back(false); Thread.Sleep(500); Check("a tela que só voltou não corta a linha", d.Tried == 1); d.Back(true); Check("depois de dormir, a linha de antes é largada e outra é aberta", Soon_(delegate { return d.Tried > 1; }, 4000)); } finally { d.Dispose(); dead.Stop(); m.Dispose(); }
        }
        sealed class Shared_ : IGpu, IPart
        {
            internal int Orders, Leaves, Holds, Parts; public bool Ready { get { return true; } } public void Want(int o, int c, int g) { Orders++; } public void Release() { Leaves++; } public void More(int m, int w) { Orders++; } public int Offset { get { return 0; } } public int Cap { get { return 0; } } public int Error { get { return 0; } } public bool Alive { get { return true; } }
            public double Fps { get { return -1; } } public double Low { get { return -1; } } public double Worst { get { return -1; } } public double Stutters { get { return -1; } } public void Part() { Parts++; } public void Stay() { } public void Hold() { Holds++; } public bool Hasty { get { return false; } }
        }
        /// Two users of Windows with the program open: only the one in front touches lights, fans and card.
        static void Users_T()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-dois-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                Config k = new Config(); k.StartTs = false; k.Calm = false; k.PowerMode = 0; k.FanMode = 2; k.Repair(); Board b = new Board(); Shared_ g = new Shared_(); double use = 95; string book = Path.Combine(dir, "partidas.json");
                using (Monitor m = new Monitor(b, g, null, k, book))
                {
                    m.Use_ = delegate { return use; }; m.Begin(7, @"Z:\lua.exe", new Found("Lua Torta", "teste")); m.Drive(new Stats(), true, 3); bool mine = g.Orders > 0 && b.Max; int orders = g.Orders; b.Modes.Clear(); m.Yielded = true; m.Yield_(3); m.Drive(new Stats(), true, 3); m.Brake(true, DateTime.Now); m.Yield_(3);
                    Check("outro usuário na frente, com jogo aberto aqui: as ventoinhas são soltas e a placa não recebe ordem nenhuma", mine && !b.Max && b.Modes.Count == 0 && g.Orders == orders && g.Leaves == 0 && g.Holds == 2 && m.Read().Problem == Monitor.Behind_);
                    m.End(); for (int i = 0; i < 300; i++) m.Yield_(3); Check("o jogo daqui fechou, e o do outro está puxando a placa: ainda nenhuma ordem", g.Leaves == 0 && g.Orders == orders && b.Modes.Count == 0 && m.Owing); use = 5; m.Yield_(3); m.Yield_(3); bool early = g.Leaves == 0; m.Yield_(5); m.Yield_(5); Check("a placa descansou: devolve uma vez", early && g.Leaves == 1 && !m.Owing);
                    m.Yielded = false; m.Yield_(3); Check("voltou: o modo e as ventoinhas dele voltam, e o aviso some", b.Modes.Count == 1 && b.Modes[0] == 0 && b.Max && m.Read().Problem == null);
                }
                b = new Board(); g = new Shared_(); using (Monitor m = new Monitor(b, g, null, k, book)) { m.Yielded = true; m.Yield_(3); m.Yielded = false; m.Yield_(3); m.Yield_(3); Check("sem jogo, ir e voltar não manda nada à placa", g.Orders == 0 && g.Leaves == 0); }

                foreach (bool open in new bool[] { true, false }) { b = new Board(); g = new Shared_(); using (Monitor m = new Monitor(b, g, null, k, book)) { m.Use_ = delegate { return 95; }; m.Begin(7, @"Z:\lua.exe", new Found("Lua Torta", "teste")); m.Yielded = true; m.Yield_(3); if (!open) m.End(); b.Modes.Clear(); m.End(true); m.Leave_(); Handover left = m.After; Check("fechar por trás, " + (open ? "com o jogo que acabou de sair" : "devendo a placa") + ": nenhuma ordem, e fica escrito", g.Leaves == 0 && g.Parts == 1 && b.Modes.Count == 0 && left != null && left.Rest && left.Mode == 0 && left.Kept && !m.Owing); } Handover.Gone(dir); }
                { Func<int, string> path = Handover.PathOf; Handover.PathOf = delegate(int id) { return id == 9 ? @"Z:\farol.exe" : null; }; try { b = new Board(); g = new Shared_(); using (Monitor m = new Monitor(b, g, null, k, book)) { m.Use_ = delegate { return 3; }; m.Yielded = true; m.Begin(7, @"Z:\lua.exe", new Found("Lua Torta", "teste")); m.End(); m.Hidden_(9); for (int i = 0; i < 100; i++) m.Yield_(3); Check("jogo aberto que ainda não veio à frente: placa parada não basta", m.Owing && g.Leaves == 0); m.Leave_(); Check("e fechar o programa também não a solta", g.Leaves == 0 && g.Parts == 1 && m.After != null && m.After.Pid == 9 && m.After.Playing); } } finally { Handover.PathOf = path; Handover.Gone(dir); } }
                Presence_.Crowd = delegate { return true; }; b = new Board(); g = new Shared_(); use = 95; using (Monitor m = new Monitor(b, g, null, k, book)) { m.Use_ = delegate { return use; }; m.Begin(7, @"Z:\lua.exe", new Found("Lua Torta", "teste")); b.Modes.Clear(); m.End(); for (int i = 0; i < 100; i++) m.Yield_(3); bool still = g.Leaves == 0; use = 2; for (int i = 0; i < 5; i++) m.Yield_(3); Check("outro usuário ficou aberto por trás: o modo volta na hora, e a placa só em descanso", still && g.Leaves == 1 && b.Modes.Count == 1); m.Leave_(); Check("sem nada na placa, fechar não deixa nada devendo", m.After == null); }
                Presence_.Crowd = delegate { return false; };

                Fake light = new Fake(); Config c = new Config(); c.Effect = "wave"; c.Fps = 30; c.Repair(); Engine e = new Engine(light, new Sensors(), c); e.Idle = delegate { return 0; }; e.Start(); Check("as luzes andam", Soon_(delegate { return light.Calls > 5; }, 5000)); e.Locked(true); e.Yielded = true; Thread.Sleep(300); int n = light.Calls; Thread.Sleep(700); Check("outro usuário na frente: nem uma cor sai daqui, nem o preto", light.Calls == n); e.Yielded = false; e.Locked(false); Check("voltou: as luzes voltam", Soon_(delegate { return light.Calls > n + 5; }, 5000)); e.Yielded = true; Thread.Sleep(300); n = light.Calls; e.Dispose(); Check("fechar por trás não mexe nas luzes do outro", light.Calls == n);
                PretendLamp p = new PretendLamp(); using (Lamps s = new Lamps()) { s.Idle = delegate { return 0; }; s.Find = delegate { return new List<ILamp> { p }; }; s.Enable(true); s.Show(new Rgb[] { new Rgb(1, 0, 0) }); Check("o teclado de fora segue", Soon_(delegate { return p.Sets > 0; }, 5000)); s.Yielded = true; Check("e é devolvido", Soon_(delegate { return p.Frees > 0 && p.Closes > 0; }, 5000)); int sets = p.Sets; for (int i = 0; i < 5; i++) { s.Show(new Rgb[] { new Rgb(0, i / 5.0, 1) }); Thread.Sleep(60); } bool quiet = p.Sets == sets; s.Yielded = false; Check("sem uma cor até a volta", quiet && Soon_(delegate { return p.Sets > sets; }, 5000)); }

                Missed_ late = new Missed_(); late.Add(new string[] { "Beber água", "Beber água" }); late.Add(new string[] { "Regar a horta" }); string quiet_ = late.Take(true), told_ = late.Take(false); Check("lembrete que venceu com outro usuário na tela é dito na volta, uma vez: " + told_, quiet_ == null && told_ != null && told_.EndsWith("Beber água; Regar a horta") && late.Take(false) == null);
                Presence_ q = new Presence_(); bool none = q.Really(true); q.Told(Microsoft.Win32.SessionSwitchReason.SessionLock); bool locked = q.Shut && !q.Away; q.Told(Microsoft.Win32.SessionSwitchReason.SessionUnlock); q.Really(false); Check("aviso perdido: a pergunta ao Windows acerta, e bloquear não é dar lugar a outro", !none && locked && q.Away && q.Really(true) && !q.Away); Check("o microfone só abre para quem está na frente", Ears.Listens(true, false) && !Ears.Listens(true, true) && !Ears.Listens(false, false));
            }
            finally { Presence_.Crowd = delegate { return false; }; Wipe(dir); }
        }
        /// Who does not get the turn does nothing, and what was learned and did not open comes back by itself.
        static void Turns_T()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-vez-" + Guid.NewGuid()), was = Drawer.Folder; int wait = Drawer.Patience; Directory.CreateDirectory(dir); try
            {
                Drawer.Folder = dir; bool ran = false; ManualResetEvent held = new ManualResetEvent(false), go = new ManualResetEvent(false); Thread other = new Thread((ThreadStart)delegate { using (Mutex m = new Mutex(false, "BoxBox.Arquivos")) { m.WaitOne(); held.Set(); go.WaitOne(10000); m.ReleaseMutex(); } }); other.Start(); held.WaitOne(5000);
                Drawer.Patience = 150; string said = Drawer.Alone(delegate { ran = true; return "feito"; }); Check("outro programa da casa está movendo arquivos: este não mexe e diz", !ran && said != "feito"); go.Set(); other.Join(); Drawer.Patience = 5000; Check("quando a vez chega, faz", Drawer.Alone(delegate { ran = true; return "feito"; }) == "feito" && ran);

                Journey j = new Journey { Id = "um" }; j.Steps.Add(new Stride { Say = "Abrindo o Farol", State = "ok" }); Journey k = new Journey { Id = "dois" }; k.Steps.Add(new Stride { Say = "Abrindo a Lua Torta", State = "ok" }); Check("passos guardados", Journal.Keep(dir, j)); bool kept; using (new FileStream(Path.Combine(dir, Journal.Name), FileMode.Open, FileAccess.Read, FileShare.None)) kept = Journal.Keep(dir, k); Check("passos que não abriram não são trocados por um só", !kept && Journal.Load(dir).Count == 1 && Journal.Keep(dir, k) && Journal.Load(dir).Count == 2);

                string f = Path.Combine(dir, "aprendido.json"), t = Path.Combine(dir, "nucleos.json"), g = Path.Combine(dir, "jogos.json"); Store.Write(f, "{\"lua\":{\"Pairs\":[0.1,0.2,0.3],\"Gain\":0.2}}"); Store.Write(t, "{\"Chip\":\"Exemplo\",\"Fast\":150,\"Fast2\":150,\"Small\":90,\"Small2\":90,\"Seconds\":5000,\"Calm\":900}"); Store.Write(g, "{\"lua\":{\"Name\":\"Lua\",\"Seconds\":3600,\"Matches\":2}}");
                Learner l; Ratio r; Shelf s; using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) using (new FileStream(t, FileMode.Open, FileAccess.Read, FileShare.None)) using (new FileStream(g, FileMode.Open, FileAccess.Read, FileShare.None)) { l = new Learner(f); r = new Ratio(t, "Exemplo", true); s = new Shelf(g); l.Late(); Check("ainda preso: nada muda", l.Of("lua").Pairs.Count == 0 && !r.Late()); }
                l.Note("mar", .1); Check("o pouco que veio depois não apaga o que não abriu", File.ReadAllText(f).Contains("0.3") && !File.ReadAllText(f).Contains("mar")); l.Late(); bool back = r.Late(); s.Late(); Check("abriu: o que foi aprendido volta sozinho, junto do novo", l.Of("lua").Pairs.Count == 3 && l.Of("mar").Pairs.Count == 1 && back && r.By == "seen" && Shelf.Read(g)["lua"].Seconds == 3600); l.Note("mar", .1); Dictionary<string, Learner.Notes> n = Learner.Load(f); Check("e volta a ser gravado", n["lua"].Pairs.Count == 3 && n["mar"].Pairs.Count == 2);
            }
            finally { Drawer.Folder = was; Drawer.Patience = wait; Wipe(dir); }
        }
        /// What the person has is still there after a crash in the middle, a file that another program holds, a file cut in half and two programs writing at once.
        static void Kept_T()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-guarda-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<string, string> at = delegate(string n) { return Path.Combine(dir, n); }; try
            {
                string f = at("boxbox.json"); Config c = new Config(); c.Repair(); c.Fps = 8; Store.Write(f, c.Json(), true); using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) { c = Config.Load(f); c.Fps = 30; }
                Check("ajustes que não abriram: o que veio no lugar não é gravado por cima", !Store.Write(f, c.Json(), true) && Config.Load(f).Fps == 8 && !File.Exists(f + ".invalido")); Check("e depois de abrir, grava como sempre", Store.Write(f, c.Json(), true) && Config.Load(f).Fps == 30);
                File.Delete(f + Store.Copy); File.Move(f, f + ".novo"); Check("queda no instante da troca: o que já estava pronto toma o lugar", Config.Load(f).Fps == 30 && File.Exists(f) && !File.Exists(f + ".novo")); File.WriteAllText(at("casa.json.novo"), "{\"All\":[{\"Na"); File.WriteAllText(at("undervolt.json.novo"), "{}"); Store.Rescue(dir); Check("metade de um arquivo não toma, nem um original que já foi devolvido", !File.Exists(at("casa.json")) && !File.Exists(at("undervolt.json")));

                f = at("partidas.json"); Store.Write(f, "[{\"Id\":\"lua\",\"Name\":\"Lua Torta\",\"When\":\"2026-05-01 10:00:00\"}]"); string two = "[{\"Id\":\"lua\",\"Name\":\"Lua Torta\",\"When\":\"2026-05-01 10:00:00\"},{\"Id\":\"mar\",\"Name\":\"Mar de Vidro\",\"When\":\"2026-05-02 10:00:00\"}]"; Store.Write(f, two); File.WriteAllText(f, two.Substring(0, two.Length - 20)); Check("cortado no fim: volta a versão de antes", !Store.Whole(f) && Session.Load(f).Count == 1 && File.Exists(f + ".invalido"));
                byte[] zeros = System.Text.Encoding.UTF8.GetBytes(two); for (int i = 60; i < zeros.Length; i++) zeros[i] = 0; File.WriteAllBytes(f, zeros); Check("com zeros no lugar do fim, também", Session.Load(f).Count == 1);
                string plain = at("visto.json"); File.WriteAllText(plain, "{\"a\":[1,"); Store.Write(plain, "{}"); Check("o que estava quebrado é guardado antes de escrever por cima", File.Exists(plain + ".invalido") && File.ReadAllText(plain) == "{}");

                f = at("jogos.json"); Store.Write(f, "{\"lua\":{\"Name\":\"Lua Torta\",\"Seconds\":7200,\"Matches\":3}}"); Shelf s; using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) s = new Shelf(f); s.Closed(new Found("Mar", "Steam"), 600); s.Closed(new Found("Lua", "Steam"), 60); Dictionary<string, GameInfo> g = Shelf.Read(f); Check("jogos que não abriram no começo: as horas de antes e as de agora ficam juntas", g.Count == 2 && g["lua"].Seconds == 7260 && g["lua"].Matches == 4 && g["mar"].Seconds == 600);

                f = at(Diary.Name); bool ok; string page = new string('a', 20000); Diary.Edit(f, delegate(Diary d) { for (int i = 0; i < 120; i++) d.Notes.Add(new Jot { Text = i + page, Time = "2026-05-01 10:00:00" }); d.Dirty = true; }, out ok); Check("conversa com mais de dois milhões de letras grava e abre", ok && Diary.Load(f).Notes.Count == 120 && !File.Exists(f + ".invalido"));

                f = at("procurado.json"); Unasked.Got(dir, "um", "1", DateTime.Now); Thread other = new Thread((ThreadStart)delegate { Unasked.Got(dir, "tres", "3", DateTime.Now); }); using (Store.Held(f)) { other.Start(); Thread.Sleep(200); Store.Write(f, "{\"um\":{\"Data\":\"1\"},\"dois\":{\"Data\":\"2\"}}"); } other.Join(); Check("dois programas mudam a mesma lista, e nenhuma mudança se perde", Unasked.Get(dir, "um").Data == "1" && Unasked.Get(dir, "dois").Data == "2" && Unasked.Get(dir, "tres").Data == "3");
                f = at("rotinas.json"); List<Routine> l = new List<Routine> { new Routine { Request = "abre a Lua Torta", Steps = new List<string> { "abrir Lua Torta" }, Time = Store.Stamp(DateTime.Now) } }; Routine.Save(f, l); Lesson.Keep(f, "abre o Farol", new List<string> { "abrir Farol" }); Routine.Mark(f, "abre a Lua Torta", true); l = Routine.Load(f); Check("o que foi ensinado enquanto outra tarefa andava não some", l.Count == 2 && l.Find(delegate(Routine r) { return r.Request == "abre a Lua Torta"; }).Used == 1);

                Stall.Edit(dir, delegate(Stall.Notes n) { n.Rule.On = true; n.Rule.Never.Add("753/Carta"); n.Rule.Approved = n.Rule.Sign; n.Sales.Add(new Sale { App = "753", Asset = "9", State = "live", Time = Store.Stamp(DateTime.Now) }); }); Stall.Edit(dir, delegate(Stall.Notes n) { n.Rule.On = false; }); File.WriteAllBytes(at(Stall.Name), new byte[900]); Stall.Notes back = Stall.Read(dir); Check("registro de vendas perdido numa queda: volta o que foi vendido e o que nunca vender, sem o sim de antes", back != null && back.Sales.Count == 1 && back.Rule.Never.Contains("753/Carta") && !back.Rule.On && back.Rule.Approved == "" && back.Said != null); Stall.Edit(dir, delegate(Stall.Notes n) { }); Check("e volta a poder ser gravado", Store.Whole(at(Stall.Name)) && !Stall.Read(dir).Rule.On);
                Idler.Add(dir, "7", new Idler.Job { App = "9999991", Name = "Lua Torta" }); Idler.Edit(dir, delegate(Idler.Queue_ q) { q.On = true; }); Idler.Edit(dir, delegate(Idler.Queue_ q) { q.On = false; }); File.WriteAllText(at(Idler.Name), "{\"On\":true,\"Jo"); Idler.Queue_ now = Idler.Read(dir); Check("fila das horas também, e parada", now != null && now.Jobs.Count == 1 && !now.On);
            }
            finally { Wipe(dir); }
        }
    }
}
