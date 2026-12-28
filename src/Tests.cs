using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// BoxBox.exe --test report.txt : checks everything that does not need the real keyboard.
    static partial class Tests
    {
        sealed class Fake : ILights
        {
            public int Type = 6, Calls; public List<int> Levels = new List<int>(); public bool SetLevel(int l) { lock (Words) Levels.Add(l); return Accept; }
             public bool Accept = true; public List<uint> Words = new List<uint>();
            public string Error { get { return null; } }
            public int KeyboardType { get { return Type; } }
            public bool Set(int z, Rgb c) { lock (Words) { Calls++; Words.Add(Firmware.Pack(Type, z, c)); } return Accept; }
        }
        static readonly List<string> log = new List<string>(); static int failed;
        static void Check(string name, bool ok) { lock (log) { log.Add((ok ? "ok    " : "FALHA ") + name); if (!ok) failed++; } }

        /// The antivirus may still be looking at a file that was just written.
        static void Wipe(string folder) { for (int i = 0; ; i++) try { Directory.Delete(folder, true); return; } catch (IOException) { if (i == 20) throw; Thread.Sleep(100); } catch (UnauthorizedAccessException) { if (i == 20) throw; Thread.Sleep(100); } }

        /// part: 0 everything, 1 to 6 pieces that do not depend on each other and can run at the same time.
        public static int Run(string report, int part)
        { Ui.Staged = true;
            Reach.Channel = "BoxBox.Teste.Agente." + Guid.NewGuid(); /* never the one of the program that is open on this computer */ try { if (part < 2) { Timed(Engine_); foreach (Action a in new Action[] { Talking, Asking, Shopping, Cooking, Hearing, Parcels, Thinking, Honest_, Gifts_, Graphics, Diagnosing, Forecasting, Feeling, Shelves, Heat, Remembering, Learning }) Timed(a); } if (part == 0 || part == 2) Timed(Cooling); if (part == 0 || part == 2) Timed(Elsewhere); if (part == 0 || part == 2) foreach (Action a in new Action[] { English_, Agent_, Sight_, Lesson_, Moves_, Term_, Hardware_, Guide_, Alone_, Parts, Installing, Moving, Opening }) Timed(a); if (part == 0 || part == 3) Timed(Living); if (part == 0 || part == 4) Timed(All); if (part == 0 || part == 5) Timed(Performance); if (part == 0 || part == 6) foreach (Action a in new Action[] { Scheduling, Recalling, Filing, Adapting, Makers_, Local_, Goals_, Warning_, Mouth_, Plugs_ }) Timed(a); } catch (Exception e) { Check("exceção: " + e, false); }
            if (part == 0 || part == 9) { Timed(Net_); Timed(Away_); Timed(Panel_); Timed(Phones_); } if (part == 0 || part == 13) { Timed(Vault_); Timed(Lines_); Timed(Whats); } if (part == 14) WhatsReal(); if (part == 18) Live_(); if (part == 19) Draw_(); if (part == 0 || part == 11) { Timed(Bill_); Timed(Papers_); Timed(Slides_); } if (part == 10) Look_(); if (part == 7) Timed(Loud_); if (part == 12) Timed(Think_); if (part == 15) Timed(Real_); if (part == 16) Timed(Lab_); if (part == 17) Timed(Chat_); if (part == 8) Timed(Online_); int bad; string[] all; lock (log) { bad = failed; log.Add(bad == 0 ? "TUDO OK (" + log.Count + ")" : bad + " FALHA(S)"); all = log.ToArray(); }
            File.WriteAllLines(report, all); return bad == 0 ? 0 : 1; /* the code always says the same as the report */
        }

        static void Timed(Action a) { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); try { a(); } catch (Exception e) { Check("exceção em " + a.Method.Name + ": " + e, false); } log.Add("      " + a.Method.Name + ": " + (w.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s"); }

        [DllImport("user32")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        static void Pump(int ms) { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(5); } }
        static void Keys(string effect)
        {
            Fake fake = new Fake(); Config k = new Config(); k.Repair(); k.Effect = effect; k.Fps = 30; Sensors s = new Sensors(); Engine n = new Engine(fake, s, k); s.Wake = n.Wake;
            int heard = 0; using (KeyWatcher keys = new KeyWatcher(delegate { heard++; s.KeyPressed(); }))
            {
                keys.Enable(true); n.Start(); Pump(1500); // long enough for the loop to be in its slow, waiting state
                Rgb quiet = n.Shown[0]; int before = fake.Calls; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); long delay = -1;
                keybd_event(0x87, 0, 0, UIntPtr.Zero); keybd_event(0x87, 0, 2, UIntPtr.Zero); // F24: no program uses it
                double most = 0; while (w.ElapsedMilliseconds < 450) { Pump(5); if (delay < 0 && fake.Calls > before) delay = w.ElapsedMilliseconds; Rgb c = n.Shown[0]; most = Math.Max(most, Math.Abs(c.R - quiet.R) + Math.Abs(c.G - quiet.G) + Math.Abs(c.B - quiet.B)); }
                Check(effect + " reage a uma tecla real (mudança " + most.ToString("0.00") + ", " + delay + " ms)", most > .3 && delay >= 0 && delay < 100);
                Check(effect + " conta um toque por tecla (" + heard + ")", heard >= 1); keys.Enable(false); Pump(50); heard = 0; keybd_event(0x87, 0, 0, UIntPtr.Zero); keybd_event(0x87, 0, 2, UIntPtr.Zero); Pump(200);
                Check(effect + " desligado não escuta o teclado", heard == 0); n.Dispose();
            }
        }

        sealed class Board : IPower { public int Saved = 2; public List<int> Modes = new List<int>(); public int Mode { get { return Saved; } } public bool SetMode(int m) { Modes.Add(m); return true; } public double CpuTemperature { get { return 61; } } public bool Max; public int Limit; public int[] Fans { get { return new int[] { 3000, 2900 }; } } public int FansSaved { get { return 0; } } public bool SetFans(bool m) { Max = m; return true; } public int Charge { get { return Limit; } } public bool SetCharge(int s) { Limit = s; return true; } }
        sealed class FakeGpu : IGpu
        {
            public bool On; public int Shift, Limit, Leaves; public bool Ready { get { return On; } } public void Want(int o, int c, int g) { Shift = o; Limit = c; } public void Release() { Shift = Limit = 0; Leaves++; } public int Memory, Watts; public void More(int m, int w) { Memory = m; Watts = w; }
            public int Offset { get { return Shift; } } public int Cap { get { return Limit; } } public int Error { get { return 0; } } public bool Alive { get { return On; } } public double Fps { get { return -1; } } public double Low { get { return -1; } } public double Worst { get { return -1; } } public double Stutters { get { return -1; } }
        }
        /// A machine where the game asks for a fixed amount of graphics work: less clock means more use.
        static int Play(Balancer b, string focus, double work, bool hot, int seconds, double fpsLoss, out double lowest)
        {
            lowest = 9999; int cap = b.Cap; Stats s = new Stats(); s.CpuHot = hot;
            for (int t = 0; t < seconds; t += 3) { s.GpuMhz = cap == 0 ? 2100 : Math.Min(2100, cap); s.GpuUse = Math.Min(100, work / s.GpuMhz * 100); s.Fps = 60 * (cap == 0 ? 1 : 1 - fpsLoss) * Math.Min(1, s.GpuMhz / work); s.Cap = cap; cap = b.Step(s, focus, 3); if (cap > 0) lowest = Math.Min(lowest, cap); }
            return cap;
        }
        /// Other computers, the settings of the games, the overlay's preferences and the menu.
        static void Elsewhere()
        {
            byte[] b = new byte[8 + 48 + 2 + 48 + 2 + 4 + 2]; b[8] = 4; b[9] = 48; b[8 + 0x14] = 0x94; b[8 + 0x15] = 0x11; b[8 + 0x18] = 0x41; b[58] = 4; b[59] = 48; b[58 + 0x14] = 0xFF; b[58 + 0x15] = 0xFF; b[108] = 127; b[109] = 4;
            Check("clock máximo vem da tabela da placa-mãe e pula soquete vazio", Chip.Fastest(b) == 4500); Check("tabela cortada não derruba", Chip.Fastest(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 4, 48, 0 }) == 0); Check("processador daqui tem limites que fazem sentido (" + Chip.Base + " a " + Chip.Top + ")", Chip.Base >= 400 && Chip.Top > Chip.Base && Chip.Small(3000) <= 3000);
            Zones z = new Zones(); Func<double, double, double> zone = delegate(double a, double c) { return z.Take(new KeyValuePair<string, double>[] { new KeyValuePair<string, double>("fixa", (a + 273.15) * 10), new KeyValuePair<string, double>("viva", (c + 273.15) * 10) }); }; Check("zona parada não vira temperatura", zone(28, 50) < 0 && zone(28, 52) < 0); double heat = zone(28, 61); Check("zona que se mexe vira temperatura", Math.Abs(heat - 61) < .2); Check("absurdos ficam de fora", zone(200, -20) < 0);
            Check("modo de energia do Windows é lido", WindowsPower.Mode >= -1 && WindowsPower.Mode <= 2); Check("modo inexistente é recusado", !WindowsPower.Set(7));
            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder); try
            {
                string lib = Path.Combine(folder, "steam"), other = Path.Combine(folder, "outro"); Directory.CreateDirectory(Path.Combine(lib, "steamapps")); File.WriteAllText(Path.Combine(lib, @"steamapps\libraryfolders.vdf"), "\"0\" { \"path\" \"" + lib.Replace(@"\", @"\\") + "\" } \"1\" { \"path\" \"" + other.Replace(@"\", @"\\") + "\" }"); List<string> libs = Installed.Libraries(lib); Check("bibliotecas da Steam em outros discos", libs.Count == 2 && libs[1] == other);
                string game = Path.Combine(folder, @"jogo\Bin\Win64"); Directory.CreateDirectory(game); File.WriteAllBytes(Path.Combine(folder, @"jogo\Start.exe"), new byte[300 * 1024]); File.WriteAllBytes(Path.Combine(game, "Real-Shipping.exe"), new byte[900 * 1024]); File.WriteAllBytes(Path.Combine(game, "CrashReport.exe"), new byte[2000 * 1024]); Check("acha o programa de verdade do jogo", Path.GetFileName(Installed.Biggest(Path.Combine(folder, "jogo"))) == "Real-Shipping.exe"); Check("pasta que não existe não derruba", Installed.Biggest(Path.Combine(folder, "nada")) == null);
                string file = Path.Combine(folder, "PROFSAVE_profile"), first = "GstRender.OverallGraphicsQuality 6\r\nGstRender.SunShadowQuality 2\r\nGstRender.VSyncMode 1\r\nOutra.Coisa 7\r\n"; File.WriteAllText(file, first); GameFile g = GameFile.Again(GameFile.Parse(file, "frostbite", first.Split('\n'))); Option shadow = g.Options.Find(delegate(Option o) { return o.Choices != null && o.Choices.Count > 1 && o.Choices.Exists(delegate(Choice c) { return c.Set != null && string.Join(" ", c.Set).Contains("SunShadowQuality"); }); });
                Check("ajuste do jogo aparece com nome", shadow != null && !shadow.Now.StartsWith("Nível")); if (shadow != null) { Choice pick = shadow.Choices.Find(delegate(Choice c) { return c.Name != shadow.Now; }); string wrong = Editor.Apply(folder, g, "nao-existe-boxbox.exe", new Choice[] { pick }); Option now = GameFile.Again(g).Get(shadow.Id); Check("escreve no arquivo do jogo e confere", wrong == null && now != null && now.Now == pick.Name); Check("o resto do arquivo fica igual", File.ReadAllText(file).Contains("Outra.Coisa 7\r\n")); Check("sabe que mexeu", Editor.Touched(folder, file) > 0); Check("desfazer devolve o arquivo original", Editor.Undo(folder, g, "nao-existe-boxbox.exe") == null && File.ReadAllText(file) == first && Editor.Touched(folder, file) == 0);
                    Check("com o programa aberto não escreve", Editor.Apply(folder, g, System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName, new Choice[] { pick }) != null && File.ReadAllText(file) == first); File.SetAttributes(file, FileAttributes.ReadOnly); Check("somente leitura é respeitado", Editor.Apply(folder, g, "nao-existe-boxbox.exe", new Choice[] { pick }) != null); File.SetAttributes(file, FileAttributes.Normal); }
            }
            finally { Wipe(folder); }
            Config old = new Config(); old.Hud = null; old.Corner = 3; old.Repair(); Check("canto antigo do overlay vira posição", old.Hud != null && old.Hud.X == 100 && old.Hud.Y == 100); old.Hud.Scale = 9000; old.Hud.Back = -5; old.Hud.Pieces = null; old.Hud.Text = "nada"; old.Hud.Repair(); Check("overlay com valores estranhos se conserta", old.Hud.Scale <= 300 && old.Hud.Back >= 0 && old.Hud.Pieces != null && old.Hud.Text == "");
            Stats s = new Stats(); foreach (int level in new int[] { 1, 2, 3, 4 }) foreach (int scale in new int[] { 70, 100, 180 }) { old.Overlay = level; old.Hud.Scale = scale; old.Hud.Repair(); using (System.Drawing.Bitmap p = Overlay.Draw(old, s, 1)) if (p == null || p.Width < 8 || p.Width > 2400) Check("overlay " + level + " em " + scale + "%", false); } Check("overlay desenha em todos os modelos e tamanhos, mesmo sem leitura", true);
            { Config c = new Config(); c.Repair(); c.Overlay = 2; Stats calm = Ui.Demo(5), warm = Ui.Demo(5); warm.Say = "Aviso"; warm.SayMore = "Por quê"; warm.SayKind = 1; Unfold f = new Unfold(); f.Take(c, calm, false); bool first = !f.Moving && f.Open == 0; f.Take(c, warm, false); int up = 0, down = 0, shut, half; while (f.Moving && up < 50) { f.Step(); up++; } bool open = f.Open == 1; f.Take(c, calm, false); f.Step(); bool stays = f.Shown == warm; half = High(c, f); while (f.Moving && down < 50) { f.Step(); down++; } shut = High(c, f); f.Take(c, warm, true); Check("o aviso abre e fecha aos poucos, sem sumir com o texto antes (" + up + " e " + down + " quadros)", first && open && stays && f.Shown == warm && !f.Moving && up > 3 && down > 2 && up < 12 && shut < half && half <= High(c, f));
            bool sane = true; for (int t = 0; t <= 75; t++) { Stats d = Ui.Demo(t); sane &= d.Fps > 40 && d.Fps < 144 && d.Low < d.Fps && d.GpuUse <= 100 && d.CpuTemp < 95 && d.Usual.Length == 120; } Check("a demonstração da prévia tem números possíveis do começo ao fim", sane); }
            bool all = true; foreach (string page in new string[] { "main", "overlay", "light" }) foreach (bool here in new bool[] { true, false }) { if (QuickMenu.Build(page, old, s, here, here, null, null, null, null).Count == 0) all = false; } Check("menu do botão direito monta em qualquer computador", all);
        }
        static void Graphics()
        {
            double low; Balancer b = new Balancer();
            Check("GPU cheia nunca é segurada", Play(b, "auto", 2400, true, 600, 0, out low) == 0 && low == 9999);
            int cap = Play(b, "auto", 1200, true, 300, 0, out low); Check("CPU no limite: a placa desce até quase encher (" + cap + " MHz, " + (120000.0 / cap).ToString("0") + "%)", cap >= 1270 && cap <= 1430);
            Check("cena pesada devolve o clock", Play(b, "auto", 2300, true, 60, 0, out low) == 0);
            Check("CPU fria não segura a placa", Play(new Balancer(), "auto", 1000, false, 300, 0, out low) == 0 && low == 9999);
            Check("perfil Original nunca segura", Play(new Balancer(), "original", 800, true, 300, 0, out low) == 0 && low == 9999);
            Check("Mais CPU age antes do Automático", Play(new Balancer(), "cpu", 1850, true, 120, 0, out low) > 0 && Play(new Balancer(), "auto", 1850, true, 120, 0, out low) == 0);
            b = new Balancer(); Play(b, "auto", 1200, true, 45, .15, out low); Check("perdeu FPS: desfaz e espera", b.Cap == 0 && low < 9999); Check("não tenta de novo em seguida", Play(b, "auto", 1200, true, 120, .15, out low) == 0 && low == 9999);
            Check("nunca passa do piso", Play(new Balancer(), "cpu", 100, true, 900, 0, out low) == GpuLimits.MinCap);
            Check("limites de segurança", GpuLimits.Offset(5000) == GpuLimits.MaxOffset && GpuLimits.Offset(-50) == 0 && GpuLimits.Cap(1) == GpuLimits.MinCap && GpuLimits.Cap(0) == 0 && GpuLimits.Cap(99999) == GpuLimits.MaxCap);
            Check("escolha com folga", Tuner.Choose(195) == 150 && Tuner.Choose(105) == 60 && Tuner.Choose(45) == 0 && Tuner.Choose(0) == 0);

            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder); string book = Path.Combine(folder, "p.json"), mark = Path.Combine(folder, "ajuste-em-uso");
            try
            {
                Config c = new Config(); c.StartTs = false; c.Calm = false; c.GpuOffset = 90; c.GpuClean = 99999; c.Remember("x", "X"); FakeGpu g = new FakeGpu(); g.On = true; Stats s = new Stats();
                using (Monitor m = new Monitor(new Board(), g, null, c, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.Drive(s, true, 3); Check("jogo aberto usa o undervolt e deixa a marca", g.Shift == 90 && File.Exists(mark) && m.Interrupted); m.End(); Check("jogo fechado volta ao original e tira a marca", g.Shift == 0 && g.Leaves > 0 && !File.Exists(mark)); }
                c.Game("x").Focus = "original"; using (Monitor m = new Monitor(new Board(), g, null, c, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.Drive(s, true, 3); Check("perfil Original não aplica undervolt", g.Shift == 0 && !File.Exists(mark)); m.End(); }
                c.Game("x").Focus = "auto"; g.On = false; using (Monitor m = new Monitor(new Board(), g, null, c, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.Drive(s, true, 3); Check("sem permissão não tenta mexer na placa", g.Shift == 0); m.End(); }
            }
            finally { Wipe(folder); }
            Config p = Config.Parse("{\"GpuOffset\":9999,\"Profiles\":{\"a.exe\":null,\"b.exe\":{\"Focus\":\"lixo\"}}}"); Check("perfis inválidos corrigidos", p.GpuOffset == GpuLimits.MaxOffset && p.Profiles.Count == 1 && p.Game("B").Focus == "auto" && p.Game("b").Name == "b");
            using (Frames f = new Frames()) { long at = 1; double fps, slow; for (int i = 0; i < 990; i++) f.Add(at += 166667); for (int i = 0; i < 10; i++) f.Add(at += 500000); for (int i = 0; i < 60; i++) f.Add(at += 166667); f.Read(out fps, out slow); Check("FPS e 1% mais lentos (" + fps.ToString("0.0") + ", " + slow.ToString("0.0") + ")", Math.Abs(fps - 60) < .5 && Math.Abs(slow - 20) < .5); }
            using (Frames f = new Frames()) { const int own = unchecked((int)0xca11c036), core = unchecked((int)0x802ec45a); double fps, slow; long at = 1; f.Follow(77); for (int i = 0; i < 300; i++) { at += 100000; f.Take(core, 184, 77, at); f.Take(core, 184, 5, at + 3); f.Take(core, 168, 77, at + 4); } f.Read(out fps, out slow); Check("jogo que não informa os quadros é contado pelo Windows (" + fps.ToString("0.0") + ")", Math.Abs(fps - 100) < 1);
                for (int i = 0; i < 300; i++) { at += 166667; f.Take(own, 42, 77, at); f.Take(core, 184, 77, at + 20000); } f.Read(out fps, out slow); Check("as duas fontes juntas não contam em dobro (" + fps.ToString("0.0") + ")", Math.Abs(fps - 60) < 1); f.Follow(78); for (int i = 0; i < 300; i++) f.Take(core, 184, 78, at += 200000); f.Read(out fps, out slow); Check("outro jogo começa do zero", Math.Abs(fps - 50) < 1); }
            Lamp lamp = new Lamp(); for (int i = 0; i < 60; i++) lamp.Add(false, -1, 1); Check("menu parado não é falta de medição", !lamp.Dark); for (int i = 0; i < 20; i++) lamp.Add(true, -1, 1); Check("jogo desenhando sem quadros contados é dito na tela", lamp.Dark && new Stats { Ready = true, Dark = true }.NoFrames(true).StartsWith("O Windows não")); lamp.Add(true, 60, 1); Check("chegou o primeiro quadro, o aviso some", !lamp.Dark);
            string etl = null; foreach (string e in Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\Logs\waasmedic", "*.etl")) etl = e;
            if (etl == null) log.Add("PULADO leitura de eventos: nenhuma gravação do Windows"); else using (Frames f = new Frames()) Check("lê os eventos de uma gravação do Windows (" + (f.Consume(etl) && f.Wait(8000) ? f.Events : -1) + ")", f.Events > 0);
            int wrong; int r = Load.Run("Intel", 4096, null, 5, out wrong); if (r == 10 || r == 11) log.Add("PULADO teste de estabilidade no vídeo integrado: sem OpenCL da Intel"); else Check("contas do teste repetem o mesmo resultado (código " + r + ", " + wrong + " erradas)", r == 0 && wrong == 0);
            Background calm = new Background(); Check("fundo: nunca mexe em voz, gravação ou jogo", !Background.Eligible("Discord") && !Background.Eligible("obs64") && !Background.Eligible("bf6") && !Background.Eligible("ThrottleStop") && Background.Eligible("steamwebhelper"));
            using (Link a = new Link("BoxBox.Teste3", true)) { a.Command = 1; Check("pedido da janela é lido uma vez", a.Command == 1 && a.Command == 0); }
        }

        static void Shelves()
        {
            Check("nome vira a mesma chave com ou sem marcas", Library.Slug("Battlefield™ 6") == "battlefield-6" && Library.Slug("Assassin's Creed® Valhalla") == "assassins-creed-valhalla" && Library.Slug("Pokémon: Ação") == "pokemon-acao" && Library.Slug("™") == "jogo");
            Found g = Library.Identify(@"F:\Jogos\GTA VI\vodka.exe", null, null), h = Library.Identify(@"H:\Outra\vodka.exe", null, null); Check("GTA VI de qualquer pasta ou letra de disco, mas não o lançador", g != null && g.Key == "gta-vi" && h.Key == g.Key && Library.Identify(@"F:\GTA VI\vodka-launcher.exe", null, null) == null);
            Check("não confunde lançador e programa comum", Library.Identify(@"C:\Riot Games\Riot Client\RiotClientServices.exe", null, null) == null && Library.Identify(@"C:\Program Files (x86)\Steam\steam.exe", null, null) == null && Library.Identify(@"C:\Windows\explorer.exe", null, null) == null && Library.Identify(@"C:\x\steamapps\common\wallpaper_engine\ui32.exe", null, null) == null && Library.Identify(null, null, null) == null);
            Check("navegador e vídeo em tela cheia não são suspeitos", !Library.Suspect(@"C:\x\chrome.exe") && !Library.Suspect(@"C:\x\vlc.exe") && !Library.Suspect(@"C:\Windows\System32\a.exe") && Library.Suspect(@"C:\x\jogo.exe"));
            Check("programa marcado entra, programa recusado sai", Library.Identify(@"C:\q\Meu.exe", new string[] { "meu.exe" }, null) != null && Library.Identify(@"F:\GTA VI\vodka.exe", null, new string[] { "VODKA.EXE" }) == null);
            string root = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); try
            {
                string apps = Path.Combine(root, "steamapps"), game = Path.Combine(apps, @"common\Battlefield 6"); Directory.CreateDirectory(Path.Combine(game, "SP")); File.WriteAllText(Path.Combine(game, "bf6.exe"), ""); File.WriteAllText(Path.Combine(game, @"SP\bf6.exe"), "");
                File.WriteAllText(Path.Combine(apps, "appmanifest_2807960.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"2807960\"\n\t\"name\"\t\t\"Battlefield™ 6\"\n\t\"installdir\"\t\t\"Battlefield 6\"\n}");
                Found on = Library.Identify(Path.Combine(game, "bf6.exe"), null, null), sp = Library.Identify(Path.Combine(game, @"SP\bf6.exe"), null, null);
                Check("BF6: online e campanha são o mesmo jogo, com a parte certa (" + on.Name + ": " + on.Part + ", " + sp.Part + ")", on.Key == "battlefield-6" && sp.Key == on.Key && on.Name == "Battlefield 6" && on.App == "2807960" && on.Part == "Online" && sp.Part == "Campanha");
                string shelfFile = Path.Combine(root, "jogos.json"); Shelf shelf = new Shelf(shelfFile); shelf.Opened(on, Path.Combine(game, "bf6.exe")); shelf.Closed(on, 600); shelf.Closed(sp, 1200); GameInfo i = Shelf.Read(shelfFile)["battlefield-6"]; Check("tempo soma as duas partes", i.Minutes == 30 && i.Matches == 2); Check("acha pelo programa com o disco desligado", shelf.Named(@"Q:\sumiu\bf6.exe").Key == "battlefield-6" && shelf.Named(@"Q:\outro.exe") == null);
                i.Before = 100; i.BeforeFrom = "Steam"; Check("tempo da Steam não conta em dobro", i.Minutes == 100); i.BeforeFrom = "Windows"; Check("tempo do Windows soma com o nosso", i.Minutes == 130);
                GameProfile said = new GameProfile(); said.Hours = 38 * 60; said.HoursAt = i.Seconds + 1500; i.Correct(said); Check("horas informadas valem durante a partida", i.Minutes == 38 * 60 && i.BeforeFrom == "Você"); i.Seconds += 3600; i.Correct(said); Check("depois da partida soma só o que veio depois (" + i.Minutes + ")", i.Minutes == 38 * 60 + 35); GameInfo st = new GameInfo(); st.Before = 50; st.BeforeFrom = "Steam"; st.Correct(said); Check("não mexe nas horas da Steam", st.Minutes == 50);
                Check("lê as horas do jeito que a pessoa escreve", GameInfo.Clock("38") == 2280 && GameInfo.Clock("37,5") == 2250 && GameInfo.Clock("37:50") == 2270 && GameInfo.Clock("37 h 50 min") == 2270 && GameInfo.Clock("38 horas") == 2280 && GameInfo.Clock("0 h 40") == 40 && GameInfo.Clock("abc") == -1 && GameInfo.Clock("-3") == -1 && GameInfo.Clock("") == -1);
            }
            finally { Wipe(root); }
            Dictionary<string, int> m = new Dictionary<string, int>(); Library.SteamParse("\"UserLocalConfigStore\"{\"Software\"{\"apps\"{\"730\"{\"LastPlayed\"\"1\"\"Playtime\"\"123\"}\"10\"{\"cloud\"{\"x\"\"9\"}\"Playtime\"\"7\"\"y\"\"\\\"z\"}}}}", m); Library.SteamParse("{\"730\"{\"Playtime\"\"2\"}}", m); Check("lê o tempo da Steam e soma as contas", m.Count == 2 && m["730"] == 125 && m["10"] == 7);
            string nv = NvCatalog.Name(@"C:\x\bf6.exe"); log.Add("      catálogo da NVIDIA para bf6.exe: " + (nv ?? "sem resposta"));
        }

        sealed class FakePlan : IClockLimit { public int Now, Sets, Restores; public bool Deaf; public bool Set(int mhz) { Now = mhz; Sets++; return true; } public void Restore() { Now = 0; Restores++; } }
        /// A processor whose heat grows with the clock. work: 1 = everything it can do.
        static void Warm(Thermostat t, FakePlan p, ref double temp, double full, double work, int seconds, out double hottest, out double clock, out double mean)
        {
            hottest = clock = mean = 0; int n = 0; for (int i = 0; i < seconds; i++)
            {
                double mhz = p.Now > 0 && !p.Deaf ? Math.Min(full, p.Now) : full, goal = 48 + work * 58 * Math.Pow(mhz / 3500, 2.3); for (int k = 0; k < 4; k++) temp += (Math.Min(goal, 100 + (goal - 100) * .1) - temp) * .12; t.Tick(Math.Round(temp), mhz, 95, 1); if (i >= seconds / 2) { hottest = Math.Max(hottest, temp); clock += mhz; mean += temp; n++; }
            }
            clock /= n; mean /= n;
        }
        static void Heat()
        {
            FakePlan p = new FakePlan(); Thermostat t = new Thermostat(p); double temp = 60, hot, clock, mean; Warm(t, p, ref temp, 3500, 1, 240, out hot, out clock, out mean); double ideal = 3500 * Math.Pow((95 - 48) / 58.0, 1 / 2.3);
            Check("termostato segura em 95 °C (máx. " + hot.ToString("0.0") + ", média " + mean.ToString("0.0") + ")", hot <= 97.5 && mean >= 93); Check("e entrega quase todo o clock possível (" + clock.ToString("0") + " de " + ideal.ToString("0") + " MHz)", clock > ideal * .97);
            Check("não fica trocando o limite à toa (" + p.Sets + " trocas em 240 s)", p.Sets < 120); Warm(t, p, ref temp, 3500, .5, 60, out hot, out clock, out mean); Check("carga leve: processador livre de novo", t.Limit == 0 && p.Now == 0 && clock == 3500);
            {
                FakePlan q = new FakePlan(); Thermostat u = new Thermostat(q); Random any = new Random(4); double real_ = 60, peak = 0, sum = 0; for (int i = 0; i < 600; i++)
                {
                    double work = 1 + .03 * Math.Sin(i / 7.0) + .03 * (any.NextDouble() * 2 - 1), mhz = q.Now > 0 ? Math.Min(3500, q.Now) : 3500, goal = 48 + work * 58 * Math.Pow(mhz / 3500, 2.3); for (int k = 0; k < 4; k++) real_ += (Math.Min(goal, 100 + (goal - 100) * .1) - real_) * .12; u.Tick(Math.Round(real_), mhz, 95, 1); if (i >= 60) { peak = Math.Max(peak, real_); sum += mhz; }
                }
                Check("carga que oscila: poucas trocas e o mesmo clock (" + q.Sets + " trocas em 10 min, máx. " + peak.ToString("0.0") + ", " + (sum / 540).ToString("0") + " MHz)", q.Sets < 100 && peak < 99 && sum / 540 > ideal * .99);
            }
            p = new FakePlan(); t = new Thermostat(p); temp = 60; Warm(t, p, ref temp, 3500, .7, 200, out hot, out clock, out mean); Check("abaixo de 95 °C nunca limita nada", p.Sets == 0 && clock == 3500);
            int asked = 0; double real = 95, windows = 95; Thermometer m = new Thermometer(delegate { asked++; return real; }, delegate { return windows; }); for (int i = 0; i < 600; i++) m.Read(1, 95); Check("temperatura vem do Windows e confere com o firmware a cada 20 s (" + asked + " leituras em 10 min)", asked >= 29 && asked <= 32 && m.Quick);
            real = 70; windows = 95; int waited = 0; while (m.Read(1, 95) != 70 && waited < 60) waited++; for (int i = 0; i < 6; i++) m.Read(1, 95); asked = 0; bool right = true; for (int i = 0; i < 60; i++) right &= m.Read(1, 95) == 70; Check("se o Windows errar, o firmware manda e é lido com calma (" + waited + " s para notar, " + asked + " leituras por minuto)", waited <= 21 && !m.Quick && right && asked <= 13);
            m = new Thermometer(delegate { return -1; }, delegate { return -1; }); Check("sem nenhuma leitura, não inventa", m.Read(1, 95) == -1);
            p = new FakePlan(); p.Deaf = true; t = new Thermostat(p); temp = 60; Warm(t, p, ref temp, 3500, 1, 120, out hot, out clock, out mean); Check("se o Windows não obedece, percebe, avisa e desfaz", !t.Obeyed && p.Now == 0);
            p = new FakePlan(); t = new Thermostat(p); temp = 60; for (int i = 0; i < 100; i++) t.Tick(100, 2500, 95, 1); Check("nunca desce do piso", p.Now >= Thermostat.Floor && p.Now < 2500); t.Tick(-1, -1, 95, 1); Check("sem leitura, solta o processador", p.Now == 0);
        }

        static Failures.Raw Raw(string from, DateTime t, params string[] p) { Failures.Raw r = new Failures.Raw(); r.From = from; r.Time = t; r.P = p; return r; }
        static void Remembering()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                string past = Path.Combine(dir, "historico"); Stats s = new Stats(); s.Game = "bf6.exe"; s.CpuTemp = 95; s.GpuTemp = 84; s.GpuMhz = 1785; s.GpuUse = 99; s.FreeGb = 1.2; s.Fps = 60; s.Low = 40; s.Worst = 30; s.Stutters = 0; s.Offset = 60;
                DateTime start = new DateTime(2026, 12, 25, 17, 0, 0); Recorder w = new Recorder(past); w.Begin("battlefield-6", start); string name = w.Name; for (int i = 0; i < 60; i++) { s.Stutters += i % 10 == 0 ? 1 : 0; s.Worst = i == 30 ? 180 : 30; w.Add(s, 1); }
                List<Moment> read = Recorder.Read(Path.Combine(past, name)); double worst = 0, stutters = 0; foreach (Moment m in read) { worst = Math.Max(worst, m.Worst); stutters += m.Stutters; } // still open, as in a crash
                Check("partida é gravada enquanto acontece (" + read.Count + " linhas)", read.Count >= 9 && read[0].Fps == 60 && read[0].GpuTemp == 84 && worst == 180 && stutters >= 5); Check("a gravação sabe que não terminou", Recorder.Lost(past) == name);
                DateTime st; string key; Check("nome do arquivo diz quando e qual jogo", Recorder.Split(name, out st, out key) && st == start && key == "battlefield-6"); w.End(); Check("partida fechada não fica pendente", Recorder.Lost(past) == null);

                File.WriteAllText(Path.Combine(past, Recorder.Unfinished), name); List<string> many = new List<string>(File.ReadAllLines(Path.Combine(past, name))); for (int i = 0; i < 40; i++) { string[] c = many[many.Count - 1].Split(';'); c[0] = (70 + i * 5).ToString(); many.Add(string.Join(";", c)); } File.WriteAllLines(Path.Combine(past, name), many.ToArray());
                string book = Path.Combine(dir, "partidas.json"); Config off = new Config(); off.Repair(); off.GameMode = false; using (Monitor m = new Monitor(new Board(), new FakeGpu(), null, off, book)) { m.Start(); for (int i = 0; i < 60 && !File.Exists(book); i++) Thread.Sleep(50); }
                List<Session> back = Session.Load(book); Check("partida cortada por uma queda é recuperada", back.Count == 1 && back[0].Cut && back[0].Id == "battlefield-6" && back[0].Seconds > 200 && Math.Abs(back[0].Fps - 60) < .1 && Recorder.Lost(past) == null);

                Func<string, Found> who = delegate(string p) { return p.EndsWith("vodka.exe") ? new Found("GTA VI", "t") : p.EndsWith("bf6.exe") ? new Found("Battlefield 6", "t") : null; }; List<Failures.Raw> raw = new List<Failures.Raw>(); DateTime a = start;
                raw.Add(Raw("Microsoft-Windows-WER-SystemErrorReporting", a, "0x00000113 (0x19, 0x2, 0x10de, 0x28a1)")); raw.Add(Raw("Microsoft-Windows-Kernel-Power", a.AddSeconds(-20), "275")); raw.Add(Raw("Microsoft-Windows-Kernel-Power", a.AddHours(-5), "0"));
                for (int i = 0; i < 12; i++) raw.Add(Raw("nvlddmkm", a.AddHours(1).AddSeconds(i * .4), "")); raw.Add(Raw("Application Error", a.AddHours(1).AddSeconds(3), "bf6.exe", "", "", "", "", "", "c0000005", "", "", "", @"C:\B\bf6.exe"));
                raw.Add(Raw("disk", a.AddHours(2), @"\Device\Harddisk2\DR2")); raw.Add(Raw("Ntfs", a.AddHours(2).AddSeconds(2), "F:", "x")); raw.Add(Raw("Application Error", a.AddHours(2).AddSeconds(1), "vodka-launcher.exe", "", "", "", "", "", "c0000006", "", "", "", @"F:\G\vodka-launcher.exe"));
                raw.Add(Raw("Application Error", a.AddHours(3), "notepad.exe", "", "", "", "", "", "c0000005", "", "", "", @"C:\Windows\notepad.exe")); raw.Add(Raw("Application Hang", a.AddHours(4), "vodka.exe", "", "", "", "", @"F:\G\vodka.exe"));
                List<Failure> f = Failures.Group(raw, who); string kinds = ""; foreach (Failure x in f) kinds += x.Kind + " "; Check("muitas linhas do Windows viram um evento cada (" + kinds.Trim() + ")", kinds == "black blue driver disk game ");
                Check("tela azul de vídeo é reconhecida e explicada", f[1].Code == "0x113" && f[1].Graphics && f[1].Text.Contains("placa de vídeo")); Check("driver que levou o jogo junto é um evento só", f[2].Name == "Battlefield 6" && f[2].Text.Contains("fechou junto")); Check("disco externo culpado, com letra e jogo", f[3].Code == "F:" && f[3].Name == "GTA VI"); Check("jogo travado", f[4].Title == "GTA VI travou");
                {
                    Func<DateTime, string, Failures.Raw> usb = delegate(DateTime t, string size) { string[] p = new string[14]; p[12] = size; p[13] = "7"; return Raw("Microsoft-Windows-Partition", t, p); }; Func<int, bool, int, bool, string> way = delegate(int came, bool froze, int gone, bool play) { DateTime t = a.AddDays(3); List<Failures.Raw> seen = new List<Failures.Raw>(); seen.Add(Raw("Ntfs", t, @"F:\$Mft")); seen.Add(usb(t.AddSeconds(gone), "0")); if (came > 0) seen.Add(usb(t.AddSeconds(gone + came), "256060514304")); if (froze) { Failures.Raw x = Raw("UASPStor", t.AddSeconds(-20), @"\Device\RaidPort8"); x.Id = 129; seen.Add(x); } if (play) seen.Add(Raw("Application Error", t.AddSeconds(2), "vodka.exe", "", "", "", "", "", "c0000006", "", "", "", @"F:\G\vodka.exe")); List<Failure> g = Failures.Group(seen, who); return g.Count == 1 ? g[0].How : g.Count + " eventos"; };
                    string ways = way(5000, false, 1, false) + " " + way(0, false, 1, false) + " " + way(5000, true, 1, false) + " " + way(3, false, 1, false) + " " + way(5000, false, 1, true) + " " + f[3].How; Check("disco tirado não é defeito, e o que travou ou piscou continua sendo: " + ways, ways == "pulled pulled hung blink ask lost");
                    string put = Path.Combine(dir, "tirado.json"); List<Failure> some = new List<Failure>(); foreach (string h in new string[] { "ask", "lost", "hung", "pulled" }) some.Add(new Failure { Time = Store.Stamp(a.AddHours(some.Count)), Kind = "disk", Code = "F:", How = h, Title = "x", Text = "y" }); File.WriteAllText(put, Ai.Js().Serialize(some)); Check("o que foi tirado não entra nas falhas", Failures.Load(put).Count == 3 && Failures.All(put).Count == 4);
                    Check("outra conversa não mexe nisso", Failures.Answer(" quem tirou o ssd ", put, a) == null && Failures.Answer(" fui eu que fiz o bolo ", put, a) == null && Failures.Answer(" nao fui eu que tirei o ssd ", put, a) == null); Reply mine = Failures.Answer(" cara o ssd fui eu que tirei ", put, a.AddDays(1)); Check("dizer que foi você tira da conta e deixa só o que travou: " + (mine == null ? "nada" : mine.Text), mine != null && Failures.Load(put).Count == 1 && Failures.Load(put)[0].How == "hung"); Check("apontar uma delas vale mesmo se travou", Failures.Own(put, some[2].Time, true) == 1 && Failures.Load(put).Count == 0);
                }
                Check("falhas sem ajuste contam contra a placa, não contra o undervolt", Failures.Stock(f, 7, a.AddDays(1)) == 2 && Failures.Stock(f, 7, a.AddDays(30)) == 0); f[2].Offset = 60; Check("falha com undervolt é separada", Failures.Stock(f, 7, a.AddDays(1)) == 1);
                string all = Path.Combine(dir, "falhas.json"); List<Failure> real = Failures.Update(all, past, who); int again = Failures.Update(all, past, who).Count; log.Add("      falhas reais dos últimos 60 dias neste notebook: " + real.Count); Check("ler de novo não repete nada", again == 0 && Failures.Load(all).Count == real.Count);
                Dictionary<string, GameInfo> info = new Dictionary<string, GameInfo>(); List<Session> ses = new List<Session>(); List<Failure> bad = new List<Failure>(); for (int i = 0; i < 3; i++) { bad.Add(f[1]); bad.Add(f[3]); }
                List<Insight> says = Insights.Find(bad, ses, null, null, info, a.AddDays(1)); Check("aponta a placa instável e o disco, nessa ordem", says.Count == 2 && says[0].Title.Contains("3 vezes") && says[1].Title.Contains("F:")); Check("sem dados não inventa conclusão", Insights.Find(new List<Failure>(), ses, null, null, info, a).Count == 0);
                List<Moment> mix = new List<Moment>(); for (int i = 0; i < 400; i++) { Moment m = new Moment(); m.Fps = 60; m.CpuTemp = 95; bool low = i < 200; m.FreeGb = low ? 1 : 3; m.Stutters = low ? .5 : .1; m.GpuTemp = low ? 84 : 70; m.CpuMhz = low ? 2900 : 3300; mix.Add(m); } Dictionary<string, List<Moment>> md = new Dictionary<string, List<Moment>>(); md["x"] = mix; Session one = new Session(); one.Id = "x"; one.Name = "X"; ses.Add(one);
                says = Insights.Find(new List<Failure>(), ses, md, null, info, a); Check("percebe placa quente com CPU lenta", says.Exists(delegate(Insight x) { return x.Title.Contains("Placa fria"); }));
            }
            finally { Wipe(dir); }
        }

        /// Plays a game where holding the graphics chip changes the frames by "gain", under noise and slow changes of scene.
        static Learner.Notes Try(double gain, int seed)
        {
            Learner l = new Learner(null); l.Begin("x"); Random r = new Random(seed); bool held = true; double scene = 60; for (int t = 0; t < 90 * 90 && l.Of("x").Verdict == null; t++) { scene += (60 - scene) * .004 + (r.NextDouble() - .5) * 1.2; held = l.Allow(scene * (held ? 1 + gain : 1) * (1 + (r.NextDouble() - .5) * .1), true, 1); } return l.Of("x");
        }
        static void Learning()
        {
            int right = 0, wrong = 0, none = 0; for (int i = 0; i < 40; i++) { string v = Try(.05, i).Verdict; if (v == "yes") right++; else if (v == "no") wrong++; } Check("aprende que ajuda quando rende 5% (" + right + " de 40, " + wrong + " ao contrário)", right >= 34 && wrong == 0);
            right = wrong = 0; for (int i = 0; i < 40; i++) { string v = Try(-.05, i).Verdict; if (v == "no") right++; else if (v == "yes") wrong++; } Check("aprende que atrapalha quando custa 5% (" + right + " de 40)", right >= 34 && wrong == 0);
            for (int i = 0; i < 60; i++) { string v = Try(0, i).Verdict; if (v == "yes" || v == "no") none++; } Check("sem diferença real, quase nunca se engana (" + none + " de 60)", none <= 4);
            Balancer b = new Balancer(); double low; int cap = Play(b, "auto", 1200, true, 300, 0, out low); b.Pause(); Stats s = new Stats(); s.CpuHot = true; s.GpuMhz = 2100; s.GpuUse = 57; Check("volta ao mesmo ponto na comparação seguinte", b.Cap == 0 && b.Step(s, "auto", 1) == cap);
            Check("undervolt novo começa mais baixo e sobe com horas limpas", Tuner.Probation(105, 0) == 75 && Tuner.Probation(105, 5 * 3600) == 90 && Tuner.Probation(105, 11 * 3600) == 105 && Tuner.Probation(0, 0) == 0 && Tuner.Probation(30, 0) == 15); Check("só vale se o consumo cair de verdade", Tuner.Worth(52, 51, 45) && !Tuner.Worth(52, 48, 47) && !Tuner.Worth(52, 52, 51.5) && !Tuner.Worth(-1, 52, 45));
            Config c = Config.Parse("{\"GpuOffset\":120,\"GpuBad\":90}"); Check("nunca volta ao valor que já falhou", c.GpuOffset == 60); c = Config.Parse("{\"StartTs\":true,\"Profiles\":{\"vodka.exe\":{\"Name\":\"GTA VI\",\"Focus\":\"cpu\"},\"bf6.exe\":{\"Name\":\"Battlefield 6\"}}}"); Check("perfis antigos continuam valendo", c.Game("gta-vi").Focus == "cpu" && c.Game("battlefield-6") != null && c.Profiles.Count == 2 && !c.StartTs && c.Thermostat && c.Ceiling == 95);
            using (Frames f = new Frames()) { long at = 1; for (int i = 0; i < 300; i++) f.Add(at += i % 60 == 59 ? 900000 : 166667); Check("conta engasgos e guarda o pior quadro (" + f.Stutters + ")", f.Stutters == 5 && Math.Abs(f.Worst() - 90) < .1 && f.Worst() == 0); f.Follow(1); at = 1; for (int i = 0; i < 300; i++) f.Add(at += 330000); Check("30 FPS estável não é engasgo", f.Stutters == 0); }
        }
        /// The recorder of Windows, imitated: the file exists and is held while it records.
        static void Clips_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<int, bool> was = Clip.Press; FileStream held = null; int pressed = 0; try
            {
                bool obeys = true; Clip.Press = delegate(int k) { pressed++; if (!obeys) return true; if (held == null) held = new FileStream(Path.Combine(dir, "jogo " + pressed + ".mp4"), FileMode.CreateNew, FileAccess.Write, FileShare.None); else { held.Write(new byte[1048576], 0, 1048576); held.Dispose(); held = null; } return true; }; Func<bool> yes = delegate { return true; };
                Check("parar sem gravar não começa uma gravação", Clip.Do(Clip.Stop, "GTA VI", yes, dir, 600).StartsWith("Não estou gravando") && pressed == 0); Check("sem o jogo na frente não aperta nada", Clip.Do(Clip.Toggle, "GTA VI", delegate { return false; }, dir, 200).StartsWith("O jogo não voltou") && pressed == 0);
                Func<int, bool> film = Clip.Press; int key = 0; Clip.Press = delegate(int k) { key = k; File.WriteAllText(Path.Combine(dir, "foto.png"), "x"); return true; }; string shot = Clip.Do(Clip.Photo, "GTA VI", yes, dir, 600); Clip.Press = film; Check("tira foto do jogo: " + shot, key == 0x2C && shot == "Foto salva: foto.png." && Clip.Asked(" tira um print do jogo ") == Clip.Photo && Clip.Asked(" tira uma foto da familia ") == 0);
                Check("grava o jogo", Clip.Do(Clip.Toggle, "GTA VI", yes, dir, 600).StartsWith("Gravando GTA VI") && pressed == 1); string end = Clip.Do(Clip.Stop, "GTA VI", yes, dir, 600); Check("para e diz qual é o vídeo: " + end, end == "Vídeo salvo: jogo 1.mp4, 1,0 MB." && pressed == 2); obeys = false; Check("se o Windows não grava, avisa em vez de dizer que gravou", Clip.Do(Clip.Toggle, "GTA VI", yes, dir, 300).StartsWith("O gravador do Windows não começou"));
            }
            finally { Clip.Press = was; if (held != null) held.Dispose(); Directory.Delete(dir, true); }
        }
        /// Monitors, overlay, benchmark, driver and recommendations.
        static void Watch()
        {
            int[] sixty = new int[40], loose = new int[40]; Random r = new Random(2); for (int i = 0; i < 40; i++) { sixty[i] = 167 + r.Next(-1, 2); loose[i] = 150 + r.Next(-20, 40); } Check("percebe o FPS travado em 60", Watcher.Locked(sixty) == 60 && Watcher.Locked(loose) == 0 && Watcher.Locked(new int[3]) == 0);
            Stats s = new Stats(); s.Game = "x.exe"; s.GpuUse = 94; s.CpuHot = true; s.Usual = sixty; s.Hz = 144; Check("60 FPS numa tela de 144 Hz vira aviso", Watcher.Judge(s).Id == "locked" && Watcher.Judge(s).Text.Contains("144")); s.Hz = 60; Check("60 FPS numa tela de 60 Hz não vira aviso", Watcher.Judge(s).Kind == 0);
            s.Usual = loose; s.Core = 99; s.GpuUse = 60; s.CpuHot = false; Check("um núcleo cheio com a placa sobrando", Watcher.Judge(s).Id == "core"); s.VideoTotal = 6; s.VideoUsed = 5.9; s.Lately = 3; Check("memória de vídeo cheia com engasgo passa na frente", Watcher.Judge(s).Id == "video" && Watcher.Judge(s).Kind == 2); Check("sem jogo não conclui nada", Watcher.Judge(new Stats()).Title == "");
            Watcher w = new Watcher(); s = new Stats(); s.Game = "x.exe"; s.GpuUse = 99; w.Add(s); string first = s.Say; for (int i = 0; i < 3; i++) { s = Stats.Parse(s.Json()); s.GpuUse = 60; s.Core = 99; w.Add(s); } bool held = s.Say == first; s = Stats.Parse(s.Json()); w.Add(s); Check("a conclusão só muda depois de se repetir", first == "A placa é o limite" && held && s.Say == "Um núcleo está lotado"); for (int i = 0; i < 200; i++) w.Add(s); Check("guarda só o último minuto e meio, e cabe na memória compartilhada (" + s.Json().Length + ")", s.Past[0].Length == Watcher.Kept && s.Json().Length < 20000);
            Config c = new Config(); c.Repair(); s.Fps = 141; s.Low = 88; s.Usual = loose; s.Peaks = loose; for (c.Overlay = 1; c.Overlay <= Hud.Own; c.Overlay++) using (System.Drawing.Bitmap b = Overlay.Draw(c, s, 1)) Check("overlay " + c.Overlay + " desenha com cantos transparentes (" + b.Width + "x" + b.Height + ")", b.GetPixel(0, 0).A < 40 && b.GetPixel(b.Width / 2, 6).A > 200);
            {
                System.Drawing.Rectangle room = new System.Drawing.Rectangle(0, 0, 1920, 1080); System.Drawing.Size size = new System.Drawing.Size(400, 200); string off = ""; Hud h = new Hud(); foreach (int x in new int[] { 0, 13, 50, 77, 100 }) foreach (int y in new int[] { 0, 31, 50, 100 }) { h.X = x; h.Y = y; System.Drawing.Rectangle at = Overlay.Place(h, room, size, 1); System.Drawing.Point back = Grip.Share(at.Location, size, room, 18); if (Math.Abs(back.X - x) > 1 || Math.Abs(back.Y - y) > 1) off += " " + x + "," + y + "=" + back; if (!room.Contains(Grip.Spot(at, room, 30))) off += " canto fora em " + x + "," + y; }
                Check("arrastar o painel no jogo guarda o lugar certo, com o canto sempre na tela" + off, off == ""); Check("arrastar para fora da tela para na borda", Grip.Share(new System.Drawing.Point(-900, 5000), size, room, 18) == new System.Drawing.Point(0, 100)); Check("só o canto recebe clique, e nem ele pega o foco", (Grip.Styles & 0x20) == 0 && (Grip.Styles & 0x8000000) != 0 && new Hud().Grip); foreach (string[] m in Ui.Meanings) if (m[1] == "" || m[2] == "") Check("legenda completa", false);
            }
            Check("o clique atravessa o overlay e ele nunca pega o foco", (Overlay.Styles & 0x20) != 0 && (Overlay.Styles & 0x8000000) != 0); c.Overlay = 9; c.Corner = -1; c.TestSeconds = 7; c.Repair(); Check("overlay com valor estranho fica desligado", c.Overlay == 0 && c.Corner == 0 && c.TestSeconds == 60);
            using (FrameRing a = new FrameRing("BoxBox.Teste.Quadros", true)) using (FrameRing b = new FrameRing("BoxBox.Teste.Quadros", false))
            {
                int at = a.Count; List<int> got = new List<int>(); for (int i = 0; i < 9000; i++) b.Push(i / 1000.0); a.Take(ref at, got); Check("quadros atravessam a memória, e o excesso perde só os mais velhos", got.Count == 8192 && got[8191] == 8999 && got[0] == 808);
                string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Bench t = new Bench(a, folder); s = new Stats(); t.Toggle(); t.Tick(c, s, false, 1); Check("benchmark sem jogo explica", s.Test == 3 && s.TestText.Contains("Abra um jogo"));
                s.Game = "x.exe"; s.Key = "x"; s.Name = "X"; s.CpuWatts = 30; s.GpuWatts = 30; t.Toggle(); t.Tick(c, s, false, 1); bool waited = s.Test == 1; t.Tick(c, s, true, 1); t.Tick(c, s, true, 1); bool began = s.Test == 2; for (int i = 0; i < 61 && t.State == 2; i++) { for (int k = 0; k < 100; k++) b.Push(10); t.Tick(c, s, true, 1); } List<Test> all = Test.Load(folder);
                Check("espera o jogo, grava 1 minuto e salva", waited && began && t.State == 3 && all.Count == 1 && all[0].Frames.Length == 6000 && Math.Abs(all[0].Sum.Fps - 100) < .01 && !all[0].Cut && Math.Abs(all[0].Sum.PerWatt - 100 / 60.0) < .01); for (int i = 0; i < 12; i++) t.Tick(c, s, true, 1); Check("o aviso do resultado some sozinho", s.Test == 0);
                t.Toggle(); for (int i = 0; i < 10; i++) t.Tick(c, s, true, 1); Check("sem quadros avisa em vez de gravar vazio", s.Test == 3 && s.TestText.Contains("Liberar") && Test.Load(folder).Count == 1); File.WriteAllText(Path.Combine(folder, "20260101-000000_x.json"), "{lixo"); Check("teste estragado é pulado", Test.Load(folder).Count == 1); Wipe(folder);
            }
            Test one = new Test(), two = new Test(); List<int> f = new List<int>(); for (int i = 0; i < 4000; i++) f.Add(i % 100 == 50 ? 40000 : 10000); one.Frames = f.ToArray(); one.Key = two.Key = "x"; Figures z = one.Sum; Check("1% mais lentos, engasgos e tempo perdido (" + z.Low.ToString("0.0") + ", " + z.Stutters + ")", Math.Abs(z.Low - 25) < .01 && z.Stutters == 40 && Math.Abs(z.Lost - 40 * 30 / 41200.0) < .001 && Math.Abs(z.Reached(.5) - 100) < .01);
            bool real; two.Frames = f.ConvertAll(delegate(int v) { return (int)(v * 1.1); }).ToArray(); Figures.Compare(one, two, out real); Check("10% de diferença é de verdade", real); Test p = Ui.Imagined("x", "X", null, "2026-12-25 10:00:00", 20, true, 1), q = Ui.Imagined("x", "X", null, "2026-12-25 10:00:00", 20.05, true, 2); Figures.Compare(p, q, out real); Check("diferença pequena é tratada como acaso", !real);
            DriverNews n = DriverNews.Parse("{\"Success\":\"1\",\"IDS\":[{\"downloadInfo\":{\"Version\":\"622.10\",\"ReleaseDateTime\":\"2026 dezembro 20\",\"DetailsURL\":\"https://www.nvidia.com/pt-br/drivers/details/1/\",\"DownloadURLFileSize\":\"1.04 GB\"}}]}"); Check("entende a resposta da NVIDIA", n.Problem == null && n.Version == "622.10" && n.Page != null && DriverNews.Newer(n.Version, "621.47") && !DriverNews.Newer("621.47", "621.47"));
            n = DriverNews.Parse("{\"IDS\":[{\"downloadInfo\":{\"Version\":\"622.10\",\"ReleaseDateTime\":\"\",\"DownloadURLFileSize\":\"\",\"DetailsURL\":\"https://www.nvidia.com.exemplo.br/x\"}}]}"); Check("não abre endereço de fora da NVIDIA", n.Page == null && DriverNews.Parse("<html>").Problem != null && DriverNews.Parse("{}").Problem != null); Check("sabe qual é a placa", DriverNews.Code("NVIDIA GeForce RTX 4050 Laptop GPU") == 1008 && DriverNews.Code("Radeon") == 0);
            Check("ajuda antiga continua valendo, menos para medir quadro a quadro", Setup.Enough("3.1.0.0", new Version(3, 1)) && !Setup.Enough("3.1.0.0", new Version(3, 2)) && !Setup.Enough(null, new Version(3, 1)));
            Dictionary<uint, uint> d = DriverProfile.Read("boxbox-teste-nao-existe.exe"); if (d == null) log.Add("PULADO ajustes do driver: sem placa NVIDIA"); else { int kept = DriverProfile.Write("boxbox-teste-nao-existe.exe", DriverProfile.Limit, 60, false); Check("o driver aceita um limite de FPS por jogo, sem salvar (" + kept + ")", kept == 0 && DriverProfile.Read("boxbox-teste-nao-existe.exe").Count == 0); }
        }
        static void Performance()
        {
            Stats s = new Stats();
            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
            try
            {
                string ini = Path.Combine(folder, "ThrottleStop.ini"), exe = Path.Combine(folder, "ThrottleStop.exe"); Check("sem ini o teto é 100", ThrottleStop.Ceiling(exe) == 100);
                File.WriteAllText(ini, "[ThrottleStop]\r\nProfile=1\r\nPROCHOT_Offset0=0x5\r\nPROCHOT_Offset1=0xA\r\nPROCHOT_Activate=1\r\n"); Check("teto do perfil salvo no TS", ThrottleStop.Ceiling(exe) == 90);
                File.WriteAllText(ini, "Profile=0\r\nPROCHOT_Offset0=lixo\r\n"); Check("ini estranho não derruba", ThrottleStop.Ceiling(exe) == 100);
                string book = Path.Combine(folder, "novas.json"); Config off = new Config(); off.GameMode = false;
                using (Monitor m = new Monitor(new Board(), new FakeGpu(), null, off, book))
                {
                    m.Begin(1, @"Z:\curto.exe", new Found("Curto", "teste")); m.Current.Add(s, 60); m.End(); Check("partida curta não é guardada", !File.Exists(book));
                    s.CpuTemp = 88; for (int i = 0; i < 65; i++) { m.Begin(1, @"Z:\j" + i + ".exe", new Found("J", "teste")); m.Current.Add(s, 150); m.End(); }
                }
                { List<Session> back = Session.Load(book); Check("partidas guardadas e lidas, a mais nova primeiro", back.Count == 65 && back[0].Game == "j64.exe" && back[0].Id == "j" && back[0].Seconds == 150 && back[0].CpuTemp == 88); GameInfo j = Shelf.Read(Path.Combine(folder, "jogos.json"))["j"]; Check("jogo soma partidas de programas diferentes", j.Matches == 65); }
                string kept = Path.Combine(folder, "partidas.json"); File.WriteAllText(kept, "{lixo"); using (Monitor m = new Monitor(new Board(), new FakeGpu(), null, new Config(), kept)) Check("histórico corrompido não derruba e é guardado", Session.Load(kept).Count == 0 && File.Exists(kept + ".invalido"));
            }
            finally { Wipe(folder); }
            foreach (int saved in new int[] { 2, 3, 0 })
            {
                Board board = new Board(); board.Saved = saved; Config g = new Config(); g.StartTs = false; string place = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(place); string none = Path.Combine(place, "p.json");
                using (Monitor m = new Monitor(board, new FakeGpu(), null, g, none)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.End(); m.End(); }
                Check("modo salvo " + saved + ": liga desempenho e desfaz só o que mudou", string.Join(",", board.Modes) == (saved == 2 ? "2" : "2," + saved));
                board.Modes.Clear(); g.GameMode = false; using (Monitor m = new Monitor(board, new FakeGpu(), null, g, none)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.End(); } Check("modo salvo " + saved + ": desligado não mexe em nada", board.Modes.Count == 0); Wipe(place);
            }
            Watch();
            Check("comando de desempenho = 02 00 00 19", BitConverter.ToString(Firmware.ModeWord(2)) == "02-00-00-19");
            s = new Stats(); s.Game = "x.exe"; s.GpuUse = 92; s.GpuMhz = 1125; s.GpuSpare = s.CpuHot = true; Check("92% de uso com clock reduzido não engana: é a CPU", s.Limit() == "cpu" && s.Detail().Contains("1,1 GHz")); s.CpuHot = false; Check("sobrando sem CPU quente não acusa a CPU", s.Limit() == "" && s.Headline() == "A placa de vídeo está sobrando");
            s = new Stats(); s.Game = "x.exe"; s.GpuUse = 99; s.GpuHot = true; Check("diz quando a GPU é o limite", s.Headline().StartsWith("A placa de vídeo é o limite") && s.Detail().Contains("calor"));
            s.GpuUse = 60; s.CpuHot = true; Check("diz quando a CPU é o limite", s.Headline().StartsWith("O processador é o limite")); s.CpuHot = false; Check("não culpa a CPU sem prova", s.Headline() == "A placa de vídeo está sobrando");
            s.FreeGb = 1; Check("avisa RAM baixa", s.Detail().Contains("1,0 GB de RAM")); Check("sem jogo não acusa ninguém", new Stats().Headline() == "Nenhum jogo aberto");
            Session q = new Session(); s.CpuTemp = 90; s.GpuUse = 99; q.Add(s, 1); s.CpuTemp = 80; s.GpuUse = 50; q.Add(s, 1); s.CpuTemp = -1; q.Add(s, 1); Check("médias ignoram leituras ausentes", q.CpuTemp == 85 && Math.Abs(q.GpuLimit - 1 / 3.0) < 1e-9 && q.Seconds == 3);
            s.Usual = new int[] { 167, 200 }; Stats r = Stats.Parse(s.Json()); Check("leituras vão e voltam", r.Game == "x.exe" && r.Usual.Length == 2 && r.Usual[1] == 200 && r.FreeGb == 1);
            using (Link a = new Link("BoxBox.Teste2", true)) using (Link b = new Link("BoxBox.Teste2", false)) { Config c = new Config(); c.Repair(); c.Games.Add("meu.exe"); a.Write(c, false); a.Stats = s; b.Watching = true; Check("leituras e configuração não se misturam na memória", b.Stats.Game == "x.exe" && b.Read().Games[0] == "meu.exe" && a.Watching && a.Changed.WaitOne(0)); }
            System.Xml.XmlDocument x = new System.Xml.XmlDocument(); x.LoadXml(Setup.TaskXml(@"C:\A & B\ThrottleStop.exe", "--gpu", "S-1-5-21")); Check("tarefa é XML válido", x.InnerText.Contains(@"C:\A & B\ThrottleStop.exe") && x.GetElementsByTagName("Arguments")[0].InnerText == "--gpu");
            { string at = Path.Combine(Path.GetTempPath(), "boxbox-troca-" + Guid.NewGuid()); Directory.CreateDirectory(at); try { string a = Path.Combine(at, "novo.txt"), b = Path.Combine(at, "ajudante.txt"); File.WriteAllText(a, "novo"); File.WriteAllText(b, "velho"); using (File.Open(b, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) Check("arquivo que outro programa só mantém aberto é trocado mesmo assim", Setup.Put(a, b, 1) && File.ReadAllText(b) == "novo"); File.WriteAllText(b, "velho"); using (File.Open(b, FileMode.Open, FileAccess.Read, FileShare.Read)) Check("arquivo preso de verdade fica como estava", !Setup.Put(a, b, 1) && File.Exists(b)); Check("e continua com o que tinha", File.ReadAllText(b) == "velho" && Setup.Put(a, b, 1) && Directory.GetFiles(at).Length == 2); } finally { Wipe(at); } }
            Check("preparar recusa outro programa", ThrottleStop.Install(@"C:\Windows\notepad.exe") == 2 && ThrottleStop.Install(null) == 2 && Setup.Prepare(@"C:\Windows\notepad.exe") == 2);
        }

        static void Cooling()
        {
            Check("ventoinhas no máximo = 01 00 00 01, automático = 00 00 00 01", BitConverter.ToString(Firmware.FanWord(true)) == "01-00-00-01" && BitConverter.ToString(Firmware.FanWord(false)) == "00-00-00-01");
            byte[] tach = new byte[8]; tach[2] = 1; tach[3] = 80; Check("rotação sai do tempo entre dois pulsos", Firmware.Rpm(tach, 2) == 6417 && Firmware.Rpm(tach, 4) == 0);
            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder); string book = Path.Combine(folder, "p.json"); try
            {
                Board b = new Board(); Config c = new Config(); c.StartTs = false; c.Calm = false; c.FanMode = 1; using (Monitor m = new Monitor(b, new FakeGpu(), null, c, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); bool on = b.Max; m.End(); Check("máximo nos jogos liga e desliga com o jogo", on && !b.Max); }
                c.FanMode = 0; b = new Board(); b.Max = true; using (Monitor m = new Monitor(b, new FakeGpu(), null, c, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.End(); Check("no automático não manda nada às ventoinhas", b.Max); }
                Config k = new Config(); k.GameMode = false; k.FanMode = 2; k.Charge = 80; b = new Board(); Stats last = null; using (Monitor m = new Monitor(b, new FakeGpu(), null, k, book)) { m.Glance = delegate(Config x, Stats y) { last = y; }; m.Start(); for (int i = 0; i < 60 && last == null; i++) Thread.Sleep(50); bool max = b.Max; Check("limite de carga é gravado uma vez e lido de volta", b.Limit == 80 && last != null && last.Charge == 80); Check("painel recebe o que está em vigor (" + (last == null ? "nada" : last.Mode + ", " + last.Fans + ", " + last.FanCpu) + ")", last != null && last.Mode == 2 && last.Fans == 1 && last.FanCpu == 3000 && (last.GpuTemp < 0 || last.Game != null) && max); last = null; b.Saved = 0; m.Seen = true; for (int i = 0; i < 80 && (last == null || last.Mode != 0); i++) Thread.Sleep(50); Check("tecla Fn que troca o modo aparece no painel", last != null && last.Mode == 0); }
                Check("ao sair, as ventoinhas voltam ao automático", !b.Max);
                Config s = new Config(); s.StartTs = false; s.Calm = false; s.GpuOffset = 90; s.GpuClean = 99999; s.Steady = true; s.Remember("x", "X"); FakeGpu g = new FakeGpu(); g.On = true; Stats r = new Stats(); r.GpuUse = 99;
                using (Monitor m = new Monitor(new Board(), g, null, s, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.Drive(r, true, 3); Check("modo estabilidade: 1500 MHz e nenhum undervolt", g.Limit == 1500 && g.Shift == 0 && !m.Interrupted); r.Cap = 1500; m.Drive(r, true, 3); Check("e a tela diz por quê", r.Held == 1500); m.End(); Check("fechou o jogo, a placa volta ao original", g.Limit == 0); }
                s.Steady = false; s.Game("x").MaxClock = 1650; r = new Stats(); r.GpuUse = 99; using (Monitor m = new Monitor(new Board(), g, null, s, book)) { m.Begin(1, @"Z:\x.exe", new Found("X", "teste")); m.Drive(r, true, 3); Check("clock máximo do jogo vale junto com o undervolt", g.Limit == 1650 && g.Shift == 90); m.End(); }
            }
            finally { Wipe(folder); }
            Config bad = Config.Parse("{\"FanMode\":8,\"Charge\":33}"); Check("ventoinha e carga fora da lista são recusadas", bad.FanMode == 0 && bad.Charge == -1 && bad.Strip);
            Config a = new Config(); a.Repair(); Stats t = new Stats(); t.Mode = 2; t.CpuTemp = 95; t.Thermo = "holding"; t.ClockLimit = 3250; t.Game = "x"; t.Name = "GTA VI"; t.GpuTemp = 71; t.Cap = 1695; t.Fans = 1; t.Charge = 0; List<Active> l = Active.List(a, t);
            Check("barra de tarefas diz o que está em vigor", l.Count == 5 && l[0].Value == "Desempenho" && l[0].Note == "GTA VI" && l[1].Note == "CPU até 3,25 GHz" && l[1].Warm && l[2].Note == "Placa até 1695 MHz" && l[3].Value == "Máximo" && l[4].Value == "100%");
            t = new Stats(); t.CpuTemp = 50; l = Active.List(a, t); Check("sem jogo a placa fica em repouso", l[2].Value == "Repouso" && l[0].Note == "Sem jogo" && l[4].Value == "–"); using (System.Drawing.Bitmap p = Strip.Draw(l, Mood.Calm, Form.All[0], Palette.All[0], 506, 48, false, false)) Check("fundo do painel é transparente, texto não", p.GetPixel(500, 24).A <= 2 && p.GetPixel(153, 24).A > 200 && p.GetPixel(10, 24).A > 200);
        }

        /// A chip whose heat follows its power with a delay is predictable; one that wanders at random is not, and the program must notice the difference.
        static void Forecasting()
        {
            Func<bool, int, double, Forecast> run = delegate(bool physics, int hours, double broken) { Forecast f = new Forecast(null); Random r = new Random(7); double t = 70, w = 40; for (int i = 0; i < hours * 1200; i++) { if (r.NextDouble() < .012) w = 25 + r.NextDouble() * 40; if (physics) t += (40 + w * .8 - t) * (1 - Math.Exp(-3 / 70.0)); else t = Math.Max(50, Math.Min(90, t + (r.NextDouble() - .5) * .9)); Stats s = new Stats(); s.GpuTemp = Math.Round(t); s.GpuWatts = i * 3 < broken ? -1 : w + r.NextDouble(); f.Add(s, 3); } return f; };
            Forecast good = run(true, 8, 0), luck = run(false, 8, 0); Check("previsão aprende o que é previsível (" + good.Score.Mine.ToString("0.0") + " contra " + good.Score.Still.ToString("0.0") + " °C)", Forecast.Ready(good.Score) && good.Next > 50 && good.Next < 95); Check("previsão não se gaba do que é acaso (" + luck.Score.Mine.ToString("0.0") + " contra " + luck.Score.Still.ToString("0.0") + " °C)", !Forecast.Ready(luck.Score) && luck.Next < 0);
            Check("com menos de três horas fica em prova", !Forecast.Ready(run(true, 2, 0).Score)); Check("sem leitura não aprende nem prevê", run(true, 1, 99999).Score.Seconds == 0); good.Break(); Check("ao trocar de jogo a previsão some", good.Next < 0);
            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder); try { string p = Path.Combine(folder, "previsao.json"); Store.Write(p, "{\"W\":[1,2],\"P\":null}"); Check("arquivo de previsão estragado é ignorado", Forecast.Load(p).W.Length == 7 && Forecast.Load(p).Seconds == 0); } finally { Wipe(folder); }
        }
        static void Feeling()
        {
            DateTime t = new DateTime(2026, 12, 25, 18, 0, 0); Mind m = new Mind(t); Stats s = new Stats(); List<Failure> none = new List<Failure>(), fell = new List<Failure>(); fell.Add(Fall(t.AddMinutes(-10), "blue", 80)); fell[0].Code = "0x113"; Check("sem jogo e com alguém na janela: calmo", m.Feel(s, none, t) == Mood.Calm); Check("ninguém mexe por um minuto e meio: dorme", m.Feel(s, none, t.AddSeconds(95)) == Mood.Asleep); m.Nudge(t.AddSeconds(96)); Check("mexeu o mouse: acorda", m.Feel(s, none, t.AddSeconds(97)) == Mood.Calm);
            Check("queda da placa há pouco: abalado", m.Feel(s, fell, t.AddSeconds(98)) == Mood.Hurt); Check("queda de ontem não conta", m.Feel(s, fell, t.AddMinutes(60)) != Mood.Hurt); t = t.AddHours(2); s = new Stats(); s.Game = "x"; s.Stutters = 5; Check("abriu um jogo: feliz, depois concentrado", m.Feel(s, none, t) == Mood.Happy && m.Feel(s, none, t.AddSeconds(8)) == Mood.Focus);
            s.Stutters = 9; Check("vários engasgos seguidos: leva um susto e passa", m.Feel(s, none, t.AddSeconds(9)) == Mood.Startled && m.Feel(s, none, t.AddSeconds(25)) == Mood.Focus); s.CpuTemp = 95; s.CpuHot = true; Check("CPU no teto é rotina, não alarme", m.Feel(s, none, t.AddSeconds(26)) == Mood.Focus); s.GpuTemp = 86; s.Margin = -4; Check("placa acima do limite: com calor, na janela e na barra", m.Feel(s, none, t.AddSeconds(27)) == Mood.Hot && Mind.Glance(s) == Mood.Hot);
            List<Session> ran = new List<Session>(); Action<double, double, double, int> match = delegate(double fps, double low, double locked, int seconds) { Session x = new Session(); x.Id = "gta-vi"; x.Name = "GTA VI"; x.Fps = fps; x.Low = low; x.Lock = locked; x.Seconds = seconds; ran.Insert(0, x); }; int others;
            match(40, 25, 0, 1800); match(41, 26, 0, 1800); match(50, 31, 0, 1800); Check("com poucas partidas não fala em recorde", Mind.Verdict(ran, out others) == Mood.Calm); match(42, 27, 0, 1800); Check("partida normal não ganha festa", Mind.Verdict(ran, out others) == Mood.Calm && others == 3); match(47, 30, 0, 1800); Check("acima da média: melhor, não recorde", Mind.Verdict(ran, out others) == Mood.Better); match(55, 33, 0, 1800); Check("acima de todas: recorde, e o texto diz entre quantas", Mind.Verdict(ran, out others) == Mood.Record && Mind.Say(new Stats(), new List<Clue>(), new List<Insight>(), ran, null)[0].Text.Contains("entre 6 partidas")); match(60, 58, 1, 1800); Check("preso num limite de FPS não é recorde", Mind.Verdict(ran, out others) == Mood.Calm); ran.RemoveAt(0); match(90, 60, 0, 200); Check("partida curta não é recorde", Mind.Verdict(ran, out others) == Mood.Calm);
            Skin k = Palette.All[0].Dark; Check("a faixa do pneu muda de cor com o que acontece", k.Band(Mood.Calm) == k.A1 && k.Band(Mood.Thinking) == k.A1 && new HashSet<uint> { k.Band(Mood.Calm), k.Band(Mood.Listening), k.Band(Mood.Better), k.Band(Mood.Record), k.Band(Mood.Hurt) }.Count == 5); bool sides = Form.All[0].Id == "pneu" && Form.All[0].Front.Count == 2; for (int b = 0; b < 2 && sides; b++) { double[] band = Form.All[0].Front[b].P; for (int i = 0; i < band.Length; i += 2) sides &= (b == 0 ? band[i] : -band[i]) > 80; } Check("as faixas do pneu ficam nas laterais", sides); double floor = 0; double[] empty = Form.Tread(1); for (int i = 1; i < empty.Length; i += 2) floor = Math.Max(floor, empty[i]); Check("pneu murcho baixa sem sair do quadro", floor < 215 && floor > 170);
            Config old = Config.Parse("{\"Layout\":3,\"Shape\":\"arco\",\"Palette\":\"lima\"}"), own = Config.Parse("{\"Layout\":3,\"Shape\":\"gota\",\"Palette\":\"menta\"}"), back = Config.Parse("{\"Layout\":4,\"Shape\":\"arco\",\"Palette\":\"lima\"}"); Check("quem tinha a marca antiga passa para o pneu, quem escolheu outra fica com ela", old.Shape == "pneu" && old.Palette == "amarelo" && own.Shape == "gota" && own.Palette == "menta" && back.Shape == "arco" && back.Palette == "lima");
            Check("sem dados ele admite que sabe pouco", Mind.Say(new Stats(), new List<Clue>(), new List<Insight>(), new List<Session>(), null).Count == 1); string many = Mind.Brief("Uma frase inteira que diz o principal do que aconteceu ontem. " + new string('x', 90) + " " + new string('y', 90) + "."); Check("fala curta, sem cortar palavra", many == "Uma frase inteira que diz o principal do que aconteceu ontem." && Mind.Brief("Curta.") == "Curta.");
        }
        /// Readings with a known cause, so that the engine can be held to it. f gets the index and random numbers.
        static List<Moment> Readings(int n, int seed, Action<Moment, int, Random> f) { Random r = new Random(seed); List<Moment> l = new List<Moment>(); for (int i = 0; i < n; i++) { Moment m = new Moment(); m.At = 35 + i * 5; m.Fps = 80; m.Low = 60; m.CpuTemp = 80; m.CpuMhz = 3500; m.CpuUse = 50; m.CpuWatts = 30; m.GpuTemp = 70; m.GpuMhz = 2000; m.GpuUse = 80; m.GpuWatts = 60; m.FreeGb = 6; m.Video = 3; m.Core = 70; f(m, i, r); l.Add(m); } return l; }
        static Report Study(List<Moment> m, GameFile file, int goal) { Facts f = new Facts(); f.Hz = 144; f.Best = 2100; f.VideoTotal = 6; return Analyst.Make("jogo", "Jogo", new List<List<Moment>> { m }, f, file, null, goal, 0); }
        static bool Has(Report r, string id) { return r.Findings.Exists(delegate(Finding x) { return x.Id == id; }); }
        static void Engine_()
        {
            Report r = Study(new List<Moment>(), null, 0); Check("sem partidas o motor não conclui nada e diz o que falta", r.Findings.Count == 0 && r.Levers.Count == 0 && r.Needs.Count > 0 && r.Main == ""); r = Study(Readings(30, 1, delegate(Moment m, int i, Random q) { m.Fps = 59.8; }), null, 144); Check("com 2 minutos de jogo ainda não conclui", r.Findings.Count == 0);
            Action<Moment, int, Random> held = delegate(Moment m, int i, Random q) { m.Fps = q.NextDouble() < .8 ? 59.4 + q.NextDouble() * .9 : 48 + q.NextDouble() * 10; m.GpuMhz = 1000; m.GpuUse = 94; m.CpuLimit = 1; };
            GameFile bf = GameFile.Parse("x", "frostbite", new string[] { "GstRender.ResolutionHertz 60.000000", "GstRender.VSyncMode 1", "GstRender.FrameRateLimiterEnable 0", "GstRender.FrameRateLimit 240.0", "GstRender.SunShadowQuality 2", "GstRender.TextureQuality 0", "lixo", "Outro.Coisa 3" }); r = Study(Readings(200, 2, held), bf, 144);
            Check("jogo preso em 60 é limite, e não o processador", r.Main == "lock" && r.Cap == 60 && Has(r, "lock") && r.Cpu + r.Core < .25); Check("aponta os 60 Hz lidos no arquivo do jogo", r.Findings[0].Text.Contains("60 Hz") && r.Levers.Exists(delegate(Lever l) { return l.To == "144 Hz"; })); Check("94% de uso a 1 GHz é menos da metade da força da placa", r.Load > .4 && r.Load < .5); r = Study(Readings(200, 2, held), bf, 60); Check("preso em 60 com meta de 60 está certo", r.Findings.Exists(delegate(Finding x) { return x.Id == "lock" && x.Kind == "good"; }) && r.Levers.Count == 0);
            r = Study(Readings(200, 3, delegate(Moment m, int i, Random q) { m.Fps = 70 + q.NextDouble() * 60; }), null, 60); Check("FPS solto não vira limite", r.Cap == 0 && r.Held == 0); bool any = false; for (int k = 0; k < 60; k++) { r = Study(Readings(300, 100 + k, delegate(Moment m, int i, Random q) { m.Fps = 80 + q.NextDouble() * 25; m.FreeGb = 1 + q.NextDouble() * 3; m.Video = 5 + q.NextDouble(); m.Stutters = q.NextDouble() < .1 ? 1 : 0; m.CpuLimit = 1; m.CpuMhz = 3000 + q.NextDouble() * 500; }), null, 60); if (Has(r, "ram") || Has(r, "video") || Has(r, "clock")) any = true; } Check("em 60 partidas ao acaso não inventa nenhuma ligação", !any);
            r = Study(Readings(400, 5, delegate(Moment m, int i, Random q) { m.Fps = 80 + q.NextDouble() * 25; m.FreeGb = 1 + q.NextDouble() * 3; m.Stutters = q.NextDouble() < (m.FreeGb < 2 ? .4 : .05) ? 1 : 0; }), null, 60); Check("liga engasgos à falta de RAM quando é verdade", Has(r, "ram")); r = Study(Readings(400, 6, delegate(Moment m, int i, Random q) { m.Fps = 80 + q.NextDouble() * 25; m.Video = 4 + q.NextDouble() * 2; m.Stutters = q.NextDouble() < (m.Video > 5.64 ? .5 : .05) ? 1 : 0; }), bf, 60); Check("liga engasgos à memória de vídeo cheia", Has(r, "video"));
            r = Study(Readings(400, 7, delegate(Moment m, int i, Random q) { m.CpuMhz = 2600 + q.NextDouble() * 1000; m.Fps = m.CpuMhz / 40 * (.97 + q.NextDouble() * .06); m.CpuLimit = 1; m.GpuUse = 60; }), null, 120); Finding c = r.Findings.Find(delegate(Finding x) { return x.Id == "clock"; }); Check("mede quanto valem 100 MHz do processador (" + (c == null ? "nada" : c.Title) + ")", c != null && c.Title.Contains("2,5 FPS")); Check("processador no limite pede ajustes de processador", r.Main == "cpu" && Has(r, "goal"));
            GameFile ue = GameFile.Parse("x", "unreal", new string[] { "[ScalabilityGroups]", "sg.ResolutionQuality=100.000000", "sg.ShadowQuality=3", "sg.ViewDistanceQuality=3", "sg.TextureQuality_BEND_STUDIO=3", "bUseVSync=False", "ResolutionSizeX=1920", "ResolutionSizeY=1080", "FrameRateLimit=0.000000" }); Check("lê as opções de um jogo feito em Unreal", ue.Options.Count == 8 && ue.Find("sync").Now == "Desligado" && ue.Find("texture").Now == "Épico" && ue.Find("limit").Now == "Sem limite"); r = Study(Readings(300, 8, delegate(Moment m, int i, Random q) { m.Fps = 40 + q.NextDouble() * 6; m.GpuUse = 99; m.GpuLimit = 1; }), ue, 60); Check("placa no limite sugere escala, e nunca distância de visão", r.Main == "gpu" && r.Levers.Exists(delegate(Lever l) { return l.Name == "Escala da imagem" && l.To == "85%"; }) && !r.Levers.Exists(delegate(Lever l) { return l.Name == "Distância de visão"; }));
            Check("arquivo estranho não vira lista", GameFile.Parse("x", "unreal", new string[] { "oi", "a=b" }) == null); Test a = Ui.Imagined("jogo", "Jogo", null, "2026-12-25 16:40:00", 15, false, 4), b = Ui.Imagined("jogo", "Jogo", null, "2026-12-25 16:22:00", 18, false, 8); a.Settings = new Dictionary<string, string> { { "Sombras", "Baixo" }, { "Reflexos", "Alto" } }; b.Settings = new Dictionary<string, string> { { "Sombras", "Alto" }, { "Reflexos", "Alto" } }; List<Effect> e = Analyst.Measure(new List<Test> { a, b }); Check("dois testes com um ajuste diferente medem esse ajuste", e.Count == 1 && e[0].Name == "Sombras" && e[0].Real && e[0].Gain > .15); a.Settings["Reflexos"] = "Baixo"; Check("dois ajustes mudados ao mesmo tempo não provam nada", Analyst.Measure(new List<Test> { a, b }).Count == 0);
            Moment t = Moment.Parse("5;60;50;20;0;80;3000;50;30;70;1000;90;30;2;0;0;1;0;0"); Check("lê partidas gravadas por versões antigas", t != null && t.Video < 0 && t.Core < 0 && t.Margin == Stats.NoMargin); t.Video = 4.5; t.Core = 97; Moment u = Moment.Parse(t.Line()); Check("memória de vídeo e núcleo entram na gravação", u != null && u.Video == 4.5 && u.Core == 97);
            Session s = new Session(); s.CpuLimit = .97; List<Moment> old = Readings(200, 2, held); Analyst.Recount(s, old); Check("partida antiga tem o limite contado de novo", s.Limit() == "lock" && s.LockedAt == 60 && s.CpuLimit < .3); Check("reconhece canais de memória pelos nomes da placa-mãe", Checkup.Channels(new List<string> { "BANK 0 Controller0-ChannelA-DIMM0", "BANK 0 Controller1-ChannelA-DIMM0" }) == 2 && Checkup.Channels(new List<string> { "P0 CHANNEL A DIMM 0", "P0 CHANNEL B DIMM 0" }) == 2 && Checkup.Channels(new List<string> { "BANK 0 DIMM_A1", "BANK 1 DIMM_A2" }) == 1 && Checkup.Channels(new List<string> { "qualquer coisa" }) == 0); Check("encurta o nome das peças", Ui.Short("12th Gen Intel(R) Core(TM) i5-12500H") == "Core i5-12500H" && Ui.Short("AMD Ryzen 7 5800X 8-Core Processor") == "Ryzen 7 5800X" && Ui.Short("NVIDIA GeForce RTX 4050 Laptop GPU") == "RTX 4050");
        }
        static Failure Fall(DateTime t, string kind, int temp) { Failure f = new Failure(); f.Time = Store.Stamp(t); f.Kind = kind; f.Code = kind == "blue" ? "0x113" : ""; f.GpuTemp = temp; f.Title = f.Text = ""; return f; }
        static Change Turn(DateTime t, string kind, string value, string text) { Change c = new Change(); c.Time = Store.Stamp(t); c.Kind = kind; c.Value = value; c.Text = text; return c; }
        static void Diagnosing()
        {
            Check("sorte e azar: contas conferem", Math.Abs(Diagnosis.AtMost(0, 3, .5) - .125) < 1e-9 && Math.Abs(Diagnosis.AtLeast(3, 3, .5) - .125) < 1e-9 && Math.Abs(Diagnosis.AtMost(2, 4, .5) - .6875) < 1e-9);
            Check("poucas horas limpas não provam nada", Diagnosis.Compare(70, 5, 20, 0) == null); Check("muitas horas limpas provam", Diagnosis.Compare(70, 5, 60, 0) == "better"); Check("quedas demais depois da mudança: piorou", Diagnosis.Compare(70, 1, 20, 6) == "worse"); double need = Diagnosis.Enough(70, 5); Check("horas pedidas batem com a conta (" + need.ToString("0.0") + ")", Diagnosis.Compare(70, 5, need + 1, 0) == "better" && Diagnosis.Compare(70, 5, need - 2, 0) == null);
            DateTime now = new DateTime(2026, 12, 25, 18, 0, 0); Dictionary<string, Day> days = new Dictionary<string, Day>(); for (int i = 7; i <= 25; i++) { Day d = new Day(); d.Seconds = 14400; d.Warm = i == 25 ? 12600 : 2900; d.Hot = i == 25 ? 6100 : 0; days["2026-12-" + i.ToString("00")] = d; }
            List<Failure> f = new List<Failure>(); foreach (int m in new int[] { 0, 5, 10 }) f.Add(Fall(new DateTime(2026, 12, 12, 22, 42, 0).AddMinutes(m), "blue", 80)); f.Add(Fall(new DateTime(2026, 12, 25, 17, 30, 0), "blue", 85)); f.Add(Fall(new DateTime(2026, 12, 20, 10, 0, 0), "game", 0)); List<Change> c = new List<Change>(); c.Add(Turn(new DateTime(2026, 12, 3, 23, 0, 0), "driver", "621.47", "Driver da NVIDIA 621.47")); c.Add(Turn(new DateTime(2026, 12, 4, 1, 0, 0), "windows", "26300.1", "Windows 26300.1"));
            Diagnosis r = Diagnosis.Make(f, days, c, now); Check("conta só falhas da placa e junta as que vêm em sequência (" + r.Falls + " em " + r.Episodes + ")", r.Falls == 4 && r.Episodes == 2); Check("horas de jogo somadas (" + r.Hours.ToString("0.0") + ")", r.Hours > 74 && r.Hours < 76.1);
            Check("sem ajuste, o undervolt está descartado", r.Clues.Exists(delegate(Clue x) { return x.Sure == "Descartado"; })); Check("driver e Windows juntos: não culpa um só", r.Clues.Exists(delegate(Clue x) { return x.Sure == "Suspeita" && x.Text.Contains("chegaram juntos"); })); Check("uma queda quente em quatro não culpa o calor", r.Clues.Exists(delegate(Clue x) { return x.Title == "O calor" && x.Sure == "Sem prova"; })); Check("percebe que a placa está mais quente que o normal", r.Clues.Exists(delegate(Clue x) { return x.Title.Contains("mais quente"); })); Check("mudanças do mesmo dia são um período só", r.Periods.Count == 1 && r.Periods[0].Falls == 2);
            foreach (Failure x in f) if (x.Kind == "blue") x.GpuTemp = 88; r = Diagnosis.Make(f, days, c, now); Check("todas quentes: aí o calor vira suspeita", r.Clues.Exists(delegate(Clue x) { return x.Title == "O calor" && x.Sure == "Suspeita"; })); f[3].Steady = true; f[3].Offset = 30; r = Diagnosis.Make(f, days, c, now); Check("queda com undervolt e queda no modo estabilidade mudam o diagnóstico", r.Clues.Exists(delegate(Clue x) { return x.Title == "O undervolt"; }) && r.Clues.Exists(delegate(Clue x) { return x.Title.Contains("própria placa"); }));
            Func<double, string> hotter = delegate(double mhz) { foreach (KeyValuePair<string, Day> d in days) { bool late = string.CompareOrdinal(d.Key, "2026-12-24") >= 0; d.Value.Heat = d.Value.Seconds * (late ? 84 : 80); d.Value.Clock = d.Value.Seconds * (late ? mhz : 2005); } Clue q = Diagnosis.Make(f, days, c, now).Clues.Find(delegate(Clue x) { return x.Title.StartsWith("A placa está mais quente"); }); return q == null ? "" : q.Text; };
            Check("mais quente com clock menor é apontado", hotter(1614).Contains("de 80 para 84 °C") && hotter(1614).Contains("de 2,0 para 1,6 GHz")); Check("mais quente trabalhando igual não vira defeito", hotter(2000).Length > 0 && !hotter(2000).Contains("não está trabalhando"));
            r = Diagnosis.Make(new List<Failure>(), new Dictionary<string, Day>(), new List<Change>(), now); Check("sem dados não acusa nada", r.Clues.Count == 0 && r.Periods.Count == 0 && r.Need == 0);
            List<Change> l = new List<Change>(); bool a = Changes.Note(l, "steady", "0", "0", now, "x"), b = Changes.Note(l, "steady", "1", "0", now, "ligado"), again = Changes.Note(l, "steady", "1", "0", now.AddHours(1), "ligado"), off = Changes.Note(l, "steady", "0", "0", now.AddHours(2), "desligado"); Check("anota só quando muda", !a && b && !again && off && l.Count == 2); Check("versão do driver como as pessoas conhecem", Changes.Short("32.0.16.2147") == "621.47");
            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder); try
            {
                string log1 = Path.Combine(folder, "2026-12-25.txt"); List<string> rows = new List<string>(); rows.Add("DATE TIME MULTI C0% CKMOD CPU GPU"); for (int i = 0; i < 120; i++) rows.Add(now.AddSeconds(i - 120).ToString("yyyy-MM-dd  HH:mm:ss") + "  30.00   57.0   100.0  2994   95  1785   " + (i < 60 ? 80 : 88) + "   1.0500  32.0  extra coluna"); File.WriteAllLines(log1, rows.ToArray()); List<string> dirs = new List<string>(); dirs.Add(folder); string uso = Path.Combine(folder, "uso.json"); Usage u = Usage.Update(uso, dirs); Day d; u.Days.TryGetValue("2026-12-25", out d);
                Check("lê o registro do ThrottleStop (" + (d == null ? "nada" : d.Seconds + " s, " + d.Warm + " quentes, " + d.Hot + " no limite") + ")", d != null && d.Seconds == 120 && d.Warm == 60 && d.Hot == 60 && d.Top == 88); Usage.Reading near; Check("acha a leitura logo antes de uma queda", Usage.Near(dirs, now.AddSeconds(30), out near) && near.Temp == 88 && near.Mhz == 1785 && !Usage.Near(dirs, now.AddMinutes(10), out near));
                string dump = Path.Combine(folder, "a.mdmp"); using (BinaryWriter w = new BinaryWriter(File.Create(dump))) { w.Write(0x504D444Du); w.Write(0u); w.Write(2u); w.Write(32u); w.Write(new byte[16]); w.Write(6u); w.Write(0u); w.Write(56u); w.Write(4u); w.Write(0u); w.Write(80u); w.Write(1u); w.Write(0u); w.Write(0x887a0005u); w.Write(new byte[12]); w.Write(1u); w.Write(new byte[20]); w.Write(120u); w.Write(new byte[12]); byte[] n = System.Text.Encoding.Unicode.GetBytes(@"C:\J\bf6.exe"); w.Write(n.Length); w.Write(n); } string exe, code; Check("lê programa e erro de um arquivo de queda", Dump.Read(dump, out exe, out code) && exe.EndsWith("bf6.exe") && code == "887a0005"); File.WriteAllText(dump, "lixo"); Check("arquivo estranho não derruba", !Dump.Read(dump, out exe, out code));
            }
            finally { Wipe(folder); }
        }

        static void All()
        {
            Check("só o modelo testado recebe comandos do firmware", Machine.Supports("GIGABYTE", "G5 MF") && Machine.Supports("Gigabyte ", "g5 mf") && !Machine.Supports("GIGABYTE", "G5 KF") && !Machine.Supports("CLEVO", "G5 MF") && !Machine.Supports("", "") && !Machine.Supports(null, null));
            Check("pacote vermelho zona única = F0007F00", Firmware.Pack(6, 0, new Rgb(1, 0, 0)) == 0xF0007F00);
            Check("pacote verde zona 1 = F100007F", Firmware.Pack(6, 1, new Rgb(0, 1, 0)) == 0xF100007F);
            Check("pacote azul zona 2 = F27F0000", Firmware.Pack(6, 2, new Rgb(0, 0, 1)) == 0xF27F0000);
            Check("pacote branco 3 zonas = F0C8FFFF", Firmware.Pack(2, 0, new Rgb(1, 1, 1)) == 0xF0C8FFFF);
            Rgb c; double h, s, v;
            Check("hex ida e volta", Rgb.TryHex("#12AB9F", out c) && c.Hex() == "#12AB9F");
            Check("hex inválido recusado", !Rgb.TryHex("#12AB", out c) && !Rgb.TryHex("zzzzzz", out c) && !Rgb.TryHex(null, out c));
            Rgb.TryHex("#3366CC", out c); c.ToHsv(out h, out s, out v); Check("hsv ida e volta", Rgb.Hsv(h, s, v).Hex() == "#3366CC");

            foreach (EffectInfo e in EffectInfo.All)
                foreach (int zones in new int[] { 1, 3 })
                {
                    Config cfg = new Config(); cfg.Repair(); Renderer r = new Renderer(1); Inputs input = new Inputs(); bool bounded = true; double jump = 0;
                    Rgb[] prev = null; HashSet<string> seen = new HashSet<string>();
                    for (int i = 0; i < 2000; i++)
                    {
                        input.Key = (i % 100) / 100.0; input.Presses = i / 10; input.Audio = (i % 50) / 50.0; input.Cpu = input.Heat = i / 2000.0; input.Screen[zones == 1 ? 1 : i % 3] = Rgb.Hsv(i / 400.0, 1, 1);
                        Rgb[] f = r.Frame(e.Id, cfg.For(e.Id), input, .05, zones);
                        foreach (Rgb x in f) if (!(x.R >= 0 && x.R <= 1.000001 && x.G >= 0 && x.G <= 1.000001 && x.B >= 0 && x.B <= 1.000001)) bounded = false;
                        seen.Add(f[0].Hex());
                        if (prev != null) jump = Math.Max(jump, Math.Abs(f[0].R - prev[0].R) + Math.Abs(f[0].G - prev[0].G) + Math.Abs(f[0].B - prev[0].B));
                        prev = f;
                    }
                    Check(e.Id + "/" + zones + " dentro dos limites", bounded);
                    if (e.Id == "storm") Check("storm/" + zones + " tem raios e volta ao fundo", seen.Contains(e.Defaults[1]) && seen.Contains(e.Defaults[0]));
                    else Check(e.Id + "/" + zones + (e.Id == "static" ? " parado" : " se move"), e.Id == "static" ? seen.Count == 1 : seen.Count > 20);
                    if (e.Id == "wave" || e.Id == "palette" || e.Id == "aurora" || e.Id == "breath") Check(e.Id + "/" + zones + " sem saltos", jump < .2);
                }
            {
                Config cfg = new Config(); cfg.Repair(); Rgb[] f = new Renderer(1).Frame("wave", cfg.For("wave"), new Inputs(), .05, 3);
                Check("onda em 3 zonas tem 3 cores", f[0].Hex() != f[1].Hex() && f[1].Hex() != f[2].Hex());
            }

            string file = Path.GetTempFileName();
            try
            {
                Config a = new Config(); a.Effect = "breath"; a.Fps = 8; a.For("breath").Colors.Clear(); a.For("breath").Colors.Add("#010203"); File.WriteAllText(file, a.Json());
                Config b = Config.Load(file); Check("configuração salva e lida", b.Effect == "breath" && b.Fps == 8 && b.For("breath").Colors.Count == 1 && b.For("breath").Colors[0] == "#010203");
                File.WriteAllText(file, "{lixo"); Check("configuração corrompida não derruba", Config.Load(file).Effect == "wave");
                File.WriteAllText(file, "{\"Effect\":\"nada\",\"Fps\":900,\"Effects\":{\"typing\":{\"Colors\":[\"x\"],\"Speed\":-5}}}");
                b = Config.Load(file); Check("valores inválidos corrigidos", b.Effect == "wave" && b.Fps == 30 && b.For("typing").Colors.Count == 2 && b.For("typing").Speed == 0);
            }
            finally { File.Delete(file); if (File.Exists(file + ".invalido")) File.Delete(file + ".invalido"); }
            string safe = Path.Combine(Path.GetTempPath(), "boxbox-queda-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Config first = new Config(); first.Fps = 8; Store.Write(safe, first.Json(), true); first.Fps = 30; Store.Write(safe, first.Json(), true);
                Check("a versão anterior dos ajustes fica guardada", Config.Load(safe).Fps == 30 && Config.Load(safe + Store.Copy).Fps == 8);
                File.WriteAllBytes(safe, new byte[2602]); Check("ajustes zerados por uma queda voltam da cópia", !Store.Whole(safe) && Config.Load(safe).Fps == 8);
                Store.Write(safe, first.Json(), true); Check("arquivo zerado não toma o lugar da cópia boa", Config.Load(safe).Fps == 30 && Store.Whole(safe + Store.Copy) && Config.Load(safe + Store.Copy).Fps == 8);
            }
            finally { foreach (string end in new string[] { "", ".invalido", ".novo", Store.Copy }) if (File.Exists(safe + end)) File.Delete(safe + end); }

            Fake fake = new Fake(); Config k = new Config(); k.Effect = "static"; k.Fps = 30; k.Repair(); Engine n = new Engine(fake, new Sensors(), k); double idle = 0; n.Idle = delegate { return idle; }; n.Start(); Thread.Sleep(1200);
            Check("cor fixa não repete envios (" + fake.Calls + ")", fake.Calls <= 14);
            int before = fake.Calls; k.Effect = "wave"; n.Apply(k); Thread.Sleep(1500); int rate = fake.Calls - before;
            Check("onda respeita o limite de quadros (" + rate + " em 1,5 s)", rate > 20 && rate <= 50); idle = 300; Thread.Sleep(200); before = fake.Calls; Thread.Sleep(1500); rate = fake.Calls - before; Check("sem ninguém no computador a onda manda menos cores (" + rate + " em 1,5 s)", rate >= 6 && rate <= 11); idle = 0;
            k.On = false; n.Apply(k); Thread.Sleep(900); uint lastWord; lock (fake.Words) lastWord = fake.Words[fake.Words.Count - 1]; Check("desligar apaga", lastWord == 0xF0000000);
            n.Dispose();
            Fake bad = new Fake(); bad.Accept = false; k.On = true; n = new Engine(bad, new Sensors(), k); n.Start(); for (int w = 0; w < 80 && (w < 15 || n.Failure == null); w++) Thread.Sleep(100); // a busy computer may take longer to try enough times
            Check("falha é informada e os envios diminuem (" + bad.Calls + ")", n.Failure != null && bad.Calls <= 14); n.Dispose();

            using (Link host = new Link("BoxBox.Teste", true)) using (Link window = new Link("BoxBox.Teste", false))
            {
                Config w = new Config(); w.Repair(); w.Effect = "aurora"; w.For("aurora").Colors[0] = "#ABCDEF"; int version = window.Write(w, true);
                Check("janela -> núcleo: aviso, versão e configuração", host.Changed.WaitOne(0) && host.Version == version && host.Read().Effect == "aurora" && host.Read().For("aurora").Colors[0] == "#ABCDEF");
                host.Error = "Falhou é ç"; host.WriteColors(new Rgb[] { new Rgb(1, 0, 0), new Rgb(0, 1, 0), new Rgb(0, 0, 1) });
                Check("núcleo -> janela: erro e cores", window.Error == "Falhou é ç" && window.ReadColors()[1].Hex() == "#00FF00"); host.Error = null; Check("erro some quando resolve", window.Error == null);
            }
            Check("distância entre cores", Engine.Distance(0xF0007F00, 0xF0007D01) == 2 && Engine.Distance(0xF07F0000, 0xF0000000) == 127);
        }
        /// What people really say, line by line, and what has to be understood from it.
        static void Talking()
        {
            string bad = ""; Action<string, string> sum = delegate(string say, string want) { Sums.Result r = Sums.Solve(say); string got = r == null ? "nada" : r.Shown; if (got != want) bad += " [" + say + ": " + got + " em vez de " + want + "]"; }; string[] list =
            {
                "trezentos e vinte vezes doze|3.840", "duas vezes três|6", "dois mais três vezes quatro|14", "dez por cento de dois mil e quinhentos|250", "dois mil e quinhentos com dez por cento de desconto|2.250", "mil e duzentos em dez vezes|120 por parcela", "o dobro de quarenta|80", "meia dúzia vezes quatro|24", "vinte e cinco ao quadrado|625", "cem dividido por três|33,33", "1.500 menos 1,5|1.498,5",
                "dez dividido por zero|nada", "o jogo foi dois a um|nada", "três mais|nada", "320 x 12|3.840", "320 × 12|3.840", "320*12|3.840", "quanto é dois mais dois|4", "15% de 3.400|510", "10% de desconto em 2.500|2.250", "cem mais dez por cento|110", "metade de cem|50", "um terço de noventa|30", "o triplo de sete|21", "raiz de cento e quarenta e quatro|12", "três ao cubo|27", "dois e meio vezes dois|5",
                "dois vírgula cinco vezes quatro|10", "um milhão menos um|999.999", "duzentas mais trezentas|500", "R$ 1.000 menos R$ 1,50|R$ 998,50", "2,40 por 60|nada", "raiz(144) + 2^3|20", "(3+4)*2|14", "-5 + 8|3", "2^3^2|512"
            };
            foreach (string l in list) sum(l.Split('|')[0], l.Split('|')[1]); Check(list.Length + " contas faladas dão o resultado certo" + bad, bad == ""); Sums.Result w = Sums.Solve("dois mais dois é cinco"), y = Sums.Solve("dois mais dois é quatro"); Check("percebe a conta errada e a certa", w.Wrong && w.Value == 4 && y.Right && !y.Wrong);
            Check("converte unidades", Sums.Convert("100 graus celsius em fahrenheit") == "100 °C = 212 °F" && Sums.Convert("1 kg em libras").Contains("2,2") && Sums.Convert("10 km em milhas").StartsWith("10 km = 6,21") && Sums.Convert("quantos mb tem 2 gb") == "2 GB = 2.048 MB" && Sums.Convert("2 kg em metros") == null);

            bad = ""; list = new string[]
            {
                "timer de 10 minutos|timer 600", "timer de 10 minutos pro arroz|timer 600 Arroz", "timer do arroz de 12 minutos|timer 720 Arroz", "marca meia hora|timer 1800", "timer de uma hora e meia|timer 5400", "cronômetro de dez minutos e meio|timer 630", "timer de 1 hora e 20 minutos|timer 4800", "me avisa em 90 segundos|timer 90", "colocar timer de 5 minutos|timer 300", "taimer de 10 minutos|timer 600",
                "me acorda às 6 e meia|alarm 6:30", "me acorda às seis e meia|alarm 6:30", "alarme amanhã às 7:15|alarm 7:15 +", "alarme às 7h30|alarm 7:30", "alarme às 8 da noite|alarm 20:0", "alarme pra academia às 6|alarm 6:0 Academia", "cancela o timer|cancel-timer", "desliga os alarmes|cancel-alarm", "quanto falta no timer|status",
                "quanto falta pro natal|nada", "quanto é 10 vezes 5|nada", "me lembra de ligar pro dentista em 10 minutos|nada", "coloca um alarme|nada", "conta uma piada|nada"
            };
            foreach (string l in list) { Clock.Order o = Clock.Parse(l.Split('|')[0]); string got = o == null ? "nada" : (o.Kind + (o.Kind == "timer" ? " " + o.Seconds : o.Kind == "alarm" ? " " + o.Hour + ":" + o.Minute + (o.Tomorrow ? " +" : "") : "") + (o.Label == null ? "" : " " + o.Label)); if (got != l.Split('|')[1]) bad += " [" + l + ": " + got + "]"; } Check(list.Length + " pedidos de timer e alarme" + bad, bad == ""); Check("tempo por extenso", Clock.Say(5400) == "1 hora e 30 minutos" && Clock.Say(45) == "45 segundos");

            bad = ""; list = new string[]
            {
                "põe leite e ovo na lista|add Leite,Ovo", "coloca café, açúcar e papel higiênico na lista|add Café,Açúcar,Papel higiênico", "acabou o café|add Café", "tá acabando o detergente|add Detergente", "preciso comprar pilha|add Pilha", "anota na lista leite|add Leite", "tira o pão da lista|remove Pão", "já comprei o leite|remove Leite", "o que tem na lista|read ", "o que falta comprar|read ", "limpa a lista|clear ", "colocar leite na lista|add Leite", "pode colocar café na lista|add Café",
                "acabou o mercado|nada", "falta 5 minutos|nada", "anota comprar pilha|nada", "quanto é 10 vezes 5|nada"
            };
            foreach (string l in list) { Grocery.Order o = Grocery.Parse(l.Split('|')[0]); string got = o == null ? "nada" : o.Kind + " " + string.Join(",", o.Items.ToArray()); if (got != l.Split('|')[1]) bad += " [" + l + ": " + got + "]"; } Check(list.Length + " pedidos da lista de compras" + bad, bad == "" && Grocery.Key("Ovos") == Grocery.Key("ovo"));

            bad = ""; list = new string[]
            {
                "gastei 40 no uber|spend 40 Uber Transporte", "eu gastei 40 no uber|spend 40 Uber Transporte", "paguei 120 de luz|spend 120 Luz Casa e contas", "comprei um tênis por 300|spend 300 Tênis Compras", "gastei 35 reais e 90 centavos no almoço|spend 35.9 Almoço Alimentação", "paguei R$ 89,90 na farmácia|spend 89.90 Farmácia Saúde", "gastei trinta reais no bar|spend 30 Bar Lazer", "recebi 3 mil de salário|earn 3000 Salário Entrada", "gastei 250 na steam|spend 250 Steam Jogos",
                "quanto gastei hoje|sum today", "quanto gastei esse mês|sum month", "quanto gastei com uber essa semana|sum week Transporte", "quanto gastei mês passado|sum lastMonth", "apaga o último gasto|undo", "meu orçamento é 2 mil|budget 2000", "gastei muito tempo|nada", "passei 3 horas jogando|nada", "timer de 10 minutos|nada", "quanto é 10 vezes 5|nada"
            };
            foreach (string l in list) { Purse.Order o = Purse.Parse(l.Split('|')[0]); string got = o == null ? "nada" : o.Kind + (o.Kind == "sum" ? " " + o.Period : o.Value > 0 ? " " + o.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "") + (o.Title == null ? "" : " " + o.Title) + (o.Group == null ? "" : " " + o.Group); if (got != l.Split('|')[1]) bad += " [" + l + ": " + got + "]"; } Check(list.Length + " pedidos de gastos" + bad, bad == "");

            DateTime wed = new DateTime(2026, 10, 28, 10, 0, 0); Check("hora do lembrete de um combinado", Brain.Reminder(null, false, wed) == new DateTime(2026, 10, 29, 9, 0, 0) && Brain.Reminder(new DateTime(2026, 10, 28, 15, 0, 0), true, wed) == new DateTime(2026, 10, 28, 14, 0, 0) && Brain.Reminder(new DateTime(2026, 10, 30), false, wed) == new DateTime(2026, 10, 30, 9, 0, 0) && Brain.Reminder(new DateTime(2026, 10, 28, 10, 20, 0), true, wed) == new DateTime(2026, 10, 28, 10, 15, 0));
            string[] know = { "A filha se chama Bia e estuda de manhã", "Gosta de tomar café sem açúcar", "Trabalha como engenheiro de software" }; List<int> hit = Recall.Find("quantos filhos ele tem?", know); Check("acha a memória pelo sentido da palavra (filhos, filha)", hit.Count == 1 && hit[0] == 0); Check("reconhece a mesma memória dita de outro jeito", Recall.Alike("A esposa se chama Ana", "a esposa dele se chama Ana") >= .6 && Recall.Alike("A esposa se chama Ana", "Gosta de café sem açúcar") == 0);
        }

        /// Whole conversations, from what is typed to what is kept.
        static void Asking()
        {
            Around a = new Around(); a.Config.Repair(); a.Now = new DateTime(2026, 12, 25, 14, 0, 0); a.Stats = Ui.Example(false); a.Stats.Name = "GTA VI"; a.Stats.Key = "gta-vi"; a.Stats.Fps = 41; a.Stats.Low = 27; a.Stats.Say = "A placa é o limite"; a.Stats.SayMore = "Placa a 99%."; GameInfo gta = new GameInfo(); gta.Name = "GTA VI"; gta.Before = 2280; gta.BeforeFrom = "Você"; a.Games["gta-vi"] = gta; gta = new GameInfo(); gta.Name = "Overwatch"; gta.Before = 3660; gta.BeforeFrom = "Steam"; a.Games["overwatch"] = gta; Diary d = new Diary(); string bad = ""; int n = 0;
            Action<string, string> ask = delegate(string say, string want) { n++; Reply r = Brain.Answer(say, d, a); d.Heard(false, r.Text, a.Now); if (!r.Text.Contains(want)) bad += " [" + say + ": " + r.Text + "]"; };
            { Around quiet = new Around(); Reply no = Brain.Answer("já joguei esse", new Diary(), quiet); Check("já joguei esse responde a uma sugestão, não pergunta as horas", no == null || no.Lost || no.Later != null); Check("quanto já joguei continua sendo pergunta", Brain.Answer("quanto eu já joguei no total?", new Diary(), quiet).Text == Lang.T("Ainda não contei nenhuma partida.")); }
            ask("quantos fps?", "GTA VI está a 41 FPS, com os momentos mais lentos em 27"); ask("Box Box, o que tá segurando o jogo?", "A placa é o limite"); ask("quanto joguei gta", "GTA VI: 38 h"); ask("quantas horas tenho de overwatch", "Overwatch: 61 h, segundo a Steam"); ask("quais jogos eu mais joguei no total", "Overwatch, 61 h"); ask("temperatura", "Processador a"); ask("teve alguma queda?", "Nenhuma queda");
            ask("me lembra de pausar em 40 minutos", "hoje às 14:40: pausar"); ask("me lembra de ligar pro dentista amanhã às 9", "amanhã às 9:00: ligar pro dentista"); ask("me lembra de pagar a luz sexta", "às 9:00: pagar a luz"); ask("timer de 10 minutos pro arroz", "Toca às 14:10"); ask("me acorda às 7", "Alarme amanhã às 7:00"); ask("quanto falta no timer", "faltam 10 minutos"); ask("cancela o timer", "Timer cancelado"); ask("cancela o timer", "Não há timer"); if (d.Alarms.Count != 4) bad += " [ficaram " + d.Alarms.Count + " alarmes]";
            ask("anota trocar a pasta térmica", "Anotado: trocar a pasta térmica"); ask("minhas notas", "Trocar a pasta térmica"); ask("lembra que minha placa tem 6 GB", "Guardei"); ask("o que você sabe sobre placa", "Minha placa tem 6 GB"); ask("esquece que minha placa tem 6 GB", "Esqueci"); ask("o que você sabe sobre mim", "ainda não me pediu"); ask("põe leite e ovo na lista", "Coloquei leite e ovo"); ask("põe ovos na lista", "já estava"); ask("já comprei o leite", "Falta 1 item"); ask("o que falta comprar", "Na lista: ovo.");
            ask("meu orçamento é 1000", "R$ 1.000,00"); ask("gastei 500 na steam", "No mês: R$ 500,00."); ask("gastei 350 no mercado", "85% do orçamento"); ask("gastei 200 no uber", "Passou do orçamento"); ask("quanto gastei esse mês", "R$ 1.050,00"); ask("apaga o último gasto", "Apaguei R$ 200,00, Uber"); ask("quanto gastei com jogos esse mês", "R$ 500,00 com jogos");
            ask("fiquei de mandar o contrato pro Rafa segunda", "Lembro você segunda às 9:00"); ask("meus combinados", "Você ficou de mandar o contrato pro Rafa"); ask("já entreguei o contrato", "Marquei como feito"); ask("meus combinados", "Nenhum combinado"); ask("bom dia", "Lista de compras: 1 item"); ask("quantos dias faltam pro ano novo", "Faltam 7 dias"); ask("que dia é hoje", "sexta-feira, 25 de dezembro"); ask("15% de 340", "= 51"); ask("quantas milhas tem 10 km", "6,21"); ask("ajuda", "Alguns exemplos"); ask("repete", "Alguns exemplos"); ask("clima amanhã", "De qual cidade?");
            Check(n + " conversas do começo ao fim" + bad, bad == ""); Reply x = Brain.Answer("liga o overlay", d, a); Config c = a.Config.Clone(); if (x.Change != null) x.Change(c); Check("liga o overlay por texto", c.Overlay == 2); x = Brain.Answer("apaga o teclado", d, a); if (x.Change != null) x.Change(c); Check("apaga o teclado por texto", !c.On); x = Brain.Answer("grava um benchmark", d, a); Check("pede um benchmark", x.Command == 5); Check("pede o vídeo do jogo", Clip.Asked(" grava o jogo ") == Clip.Toggle && Clip.Asked(" pode gravar minha gameplay ") == Clip.Toggle && Clip.Asked(" para de gravar ") == Clip.Stop && Clip.Asked(" salva os ultimos 30 segundos ") == Clip.Last && Clip.Asked(" clipa isso ") == Clip.Last && Clip.Asked(" grava um benchmark ") == 0 && Clip.Asked(" grava que a senha mudou ") == 0 && Clip.Asked(" faz um video sobre o jogo ") == 0); Clips_(); x = Brain.Answer("abre o diagnóstico", d, a); Check("abre uma página", x.Page == "memory");
            x = Brain.Answer("qual o sentido da vida", d, a); Check("o que não sabe, diz que não sabe", x.Lost); x = Brain.Answer("quanto tá o dólar", d, a); Check("cotação só vai à internet depois, fora da resposta", x.Later != null); a.Stats = new Stats(); Check("sem jogo, não inventa FPS", Brain.Answer("fps", d, a).Text == "Nenhum jogo aberto agora.");
            foreach (string odd in new string[] { "", " ", "?", "e", "de", "1", "%", "((((", "999999999999999999999999999999", "9^9^9^9", "timer de 99999999999 horas", "gastei", "me lembra de", "anota", "às", "dia 31/02", "quantos dias faltam para 31/02", "clima em", "lista", new string('9', 5000), "\u0000\uFFFF" }) { try { if (string.IsNullOrEmpty(Brain.Answer(odd, new Diary(), a).Text)) bad += " [" + odd + " sem resposta]"; } catch (Exception e) { bad += " [" + (odd.Length > 40 ? "longo" : odd) + ": " + e.GetType().Name + "]"; } } Check("entrada estranha nunca derruba" + bad, bad == "");

            Check("lê a resposta do serviço de cotação", Web.Rate("{\"USDBRL\":{\"bid\":\"5.4321\",\"pctChange\":\"-0.35\"}}", "USD", 1, false) == "1 USD = R$ 5,43. Hoje: -0,35%." && Web.Rate("{\"USDBRL\":{\"bid\":\"5\"}}", "USD", 100, true).StartsWith("R$ 100,00 = 20 USD")); string sky = Web.Weather("{\"current\":{\"temperature_2m\":28.4,\"apparent_temperature\":30,\"weather_code\":2},\"daily\":{\"weather_code\":[61,95],\"temperature_2m_max\":[31,27.6],\"temperature_2m_min\":[20,19],\"precipitation_probability_max\":[40,null]}}", "Campinas", false); Check("lê a previsão do tempo", sky == "Campinas agora: 28 °C, sensação de 30 °C, parcialmente nublado. Hoje: chuva fraca, de 20 a 31 °C, 40% de chance de chuva. Amanhã: tempestade, de 19 a 28 °C.");
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                string file = Path.Combine(dir, Diary.Name); bool ok; Diary.Edit(file, delegate(Diary t) { }, out ok); Check("só perguntar não cria arquivo", ok && !File.Exists(file)); List<Thread> all = new List<Thread>(); for (int i = 0; i < 4; i++) { int who = i; Thread t = new Thread((ThreadStart)delegate { for (int k = 0; k < 10; k++) { bool s; Diary.Edit(file, delegate(Diary z) { Brain.Answer("anota coisa " + who + " " + k, z, a); }, out s); } }); all.Add(t); t.Start(); } foreach (Thread t in all) t.Join();
                Diary back = Diary.Load(file); Check("40 anotações de 4 lados ao mesmo tempo, nenhuma perdida", back.Notes.Count == 40); back = Diary.Edit(file, delegate(Diary t) { t.Ring("timer", "Arroz", a.Now.AddMinutes(1)); t.Ring("reminder", "Água", a.Now.AddMinutes(9)); }, out ok); List<Alarm> due = back.Due(a.Now.AddMinutes(2)); Check("só toca o que venceu e o resto continua marcado", due.Count == 1 && Diary.Say(due[0]) == "Acabou o tempo: Arroz." && back.Alarms.Count == 1); Check("dá para adiar o que tocou", Brain.Answer("adia 5 minutos", back, a).Text.Contains("5 minutos") && back.Alarms[0].Text == "Arroz");
                HashSet<string> rung = new HashSet<string>(); List<string> say = new List<string>(); Diary.Edit(file, delegate(Diary t) { t.Alarms.Clear(); t.Ring("alarm", "", a.Now.AddHours(-3)); t.Ring("timer", "", a.Now); t.Ring("reminder", "Água", a.Now.AddSeconds(90)); }, out ok); double wait = Diary.Check(file, a.Now, rung, say); Check("toca na hora, avisa do que passou com o computador desligado e dorme até o próximo", say.Count == 2 && say[0].Contains("Era hoje às 11:00") && say[1] == "Acabou o tempo do timer." && wait == 90); say.Clear(); wait = Diary.Check(file, a.Now.AddSeconds(91), rung, say); Check("não repete o que já tocou e para de acordar quando acaba", say.Count == 1 && say[0] == "Água." && wait == -1 && Diary.Load(file).Talk.Count >= 3);
                Config off = new Config(); off.Repair(); off.Overlay = 0; Config loud = Host.Loud(off); Check("lembrete aparece no jogo mesmo com o overlay desligado, sem mudar a escolha", loud.Overlay == 2 && loud.Hud.Tips && off.Overlay == 0);
                File.WriteAllText(file, "{lixo"); Check("arquivo estragado vira cópia e começa de novo", Diary.Load(file).Notes.Count == 0 && File.Exists(file + ".invalido"));
            }
            finally { Wipe(dir); }
        }
        static void Living()
        {
            Fake lv = new Fake(); Config lc = new Config(); lc.Repair(); lc.Effect = "static"; lc.Fps = 30; Engine le = new Engine(lv, new Sensors(), lc); le.Start(); Thread.Sleep(300); lc.Level = 2; le.Apply(lc); Thread.Sleep(300); le.Dispose();
            Check("brilho geral enviado só quando muda (" + string.Join(",", lv.Levels) + ")", string.Join(",", lv.Levels) == "4,2");
            bool playing = false; foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses()) using (p) playing |= Library.Identify(ThrottleStop.PathOf(p.Id), null, null) != null;
            if (playing) log.Add("PULADO os 6 testes que simulam teclas: há um jogo aberto"); else { Keys("typing"); Keys("keys"); }
            Sensors live = new Sensors(); foreach (string id in new string[] { "audio", "screen", "cpu" }) { Inputs i = null; for (int j = 0; j < 4; j++) { i = live.Read(id, .6, 1); Thread.Sleep(60); }
                log.Add("      leitura " + id + ": audio " + i.Audio.ToString("0.00") + " cpu " + i.Cpu.ToString("0.00") + " tela " + i.Screen[1].Hex()); }
        }
    }
}
