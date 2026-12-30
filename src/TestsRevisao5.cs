using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        sealed class OldCard_ : ICard { public int Asked, Left; public bool Falls; public bool Read(Stats s) { Asked++; if (Falls) throw new AccessViolationException(); return true; } public void Dispose() { Left++; } }
        /// The driver of AMD or of Intel changed with the program open. Pretend cards and versions.
        static void OldCards_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-troca-" + Guid.NewGuid()), kept = Path.Combine(dir, "placa-original.json"); Directory.CreateDirectory(dir); Func<string> ask = Cards.Amd.Ask; try
            {
                string v = "1"; DriverWatch w = new DriverWatch(delegate { return v; }); OldCard_ c = new OldCard_(); CardGuard g = new CardGuard(c, w); Check("AMD e Intel: com o driver de sempre, a placa é lida", g.Read(new Stats()) && c.Asked == 1); w.Seen("2"); Check("trocado com o programa aberto: a biblioteca velha não é mais chamada, nem para fechar", !g.Read(new Stats()) && c.Asked == 1); g.Dispose(); Check("e fica quieta até o programa reabrir", c.Left == 0 && w.Gone);
                w = new DriverWatch(delegate { return v; }); c = new OldCard_ { Falls = true }; g = new CardGuard(c, w); Check("queda no meio da troca não leva o programa", !g.Read(new Stats()) && !g.Read(new Stats()) && c.Asked == 1 && w.Gone); Check("sem driver desses, nada muda", new CardGuard(new OldCard_(), new DriverWatch(delegate { return null; })).Read(new Stats()));
                Cards.Amd.Forget(); Cards.Amd.Ask = delegate { return v; }; FakeCard f = new FakeCard(); Func<string, ICardTune> open = delegate { return new TuneGuard(f, Cards.Amd); }; Dictionary<string, int> want = new Dictionary<string, int> { { "power", -5 } }; CardKeeper k = new CardKeeper(kept, "amd", open); k.Set(want, "", false); Check("ajuste entra como antes", f.Now["power"] == -5 && k.Error == 0 && File.Exists(kept)); int n = f.Writes; Cards.Amd.Seen("2"); k.Set(null, "", false);
                Check("driver trocado com o ajuste em uso: não chama a biblioteca velha e o original continua escrito", f.Writes == n && File.Exists(kept)); k.Set(want, "", false); Check("e a pessoa lê o motivo certo", k.Error == CardKeeper.Swapped && CardKeeper.Why(k.Error).Contains("trocado") && f.Writes == n); DateTime t = new DateTime(2026, 5, 4, 14, 0, 0, DateTimeKind.Utc); v = "2"; Check("reabre só com o driver novo parado há um minuto", CardLib.Any && !CardLib.Settled(t) && !CardLib.Settled(t.AddSeconds(30)) && CardLib.Settled(t.AddSeconds(61))); Cards.Amd.Forget(); Check("sem troca nenhuma, não reabre", !CardLib.Settled(t.AddSeconds(200)));
                new CardKeeper(kept, "amd", open).Restore(); Check("reaberto, a placa volta ao original", f.Now["power"] == 0 && !File.Exists(kept));
            }
            finally { Cards.Amd.Ask = ask; Cards.Amd.Forget(); Wipe(dir); }
        }
        static void Again5_()
        {
            DateTime t = new DateTime(2026, 5, 4, 14, 0, 0); Check("dois cliques em Jogar abrem o jogo uma vez só", Ui.Twice("lua", "lua", t, t.AddSeconds(.3)) && !Ui.Twice("lua", "lua", t, t.AddSeconds(4)) && !Ui.Twice("mar", "lua", t, t.AddSeconds(.3)) && !Ui.Twice("lua", null, DateTime.MinValue, t) && !Ui.Twice("lua", "lua", t, t.AddHours(-1)));
        }
        static void Back5_() { Check("versão que a pessoa deixou não volta sozinha, com ou sem o zero no fim", Renew.Same("4.8.0", "4.8") && Renew.Same("v4.8.1", "4.8.1") && !Renew.Same("4.8.1", "4.8") && !Renew.Same("4.8.0", null) && !Renew.Same(null, "4.8")); }
        static void Folder5_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-pasta-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                File.WriteAllText(Path.Combine(dir, "BoxBox.exe"), "x"); Check("pasta só com o programa serve", Install.Refuse(dir) == null); File.WriteAllText(Path.Combine(dir, "partidas.json"), "[]"); Check("e com o que é dele também", Install.Refuse(dir) == null); Directory.CreateDirectory(Path.Combine(dir, "copias")); Check("programa baixado ao lado de uma pasta da pessoa: não instala ali, porque remover levaria a pasta dela", Install.Refuse(dir) != null); File.WriteAllText(Path.Combine(dir, "boxbox.json"), "{}"); Check("com os ajustes dele, a pasta é dele", Install.Refuse(dir) == null);
                File.Delete(Path.Combine(dir, "boxbox.json")); Directory.Delete(Path.Combine(dir, "copias")); File.WriteAllText(Path.Combine(dir, "foto da Ana.jpg"), "x"); Check("nem ao lado de um arquivo dela", Install.Refuse(dir) != null);
            }
            finally { Wipe(dir); }
        }
        /// Two chips in one computer, and two games with the same file name.
        static void Blamed5_()
        {
            Func<string, string[]> look = Crash.Look; try
            {
                Crash.Look = delegate(string p) { return p.StartsWith("igd") ? new string[] { "Display", "32.0.101.1", "2026-01-01", "Intel Corporation" } : new string[4]; }; DateTime t = new DateTime(2026, 12, 20, 20, 30, 0); Crash.Shelf_ s = new Crash.Shelf_(); s.Now.Add(new Swap_ { Class = "Display", Maker = "NVIDIA", Version = "32.0.15.9649", Date = "2026-05-05" }); s.Now.Add(new Swap_ { Class = "Display", Maker = "Intel Corporation", Version = "32.0.101.1", Date = "2026-01-01" });
                s.All.Add(new Crash_ { Time = Store.Stamp(t.AddHours(-2)), Exe = "Lua.exe", Module = "igd10um64.dll", Package = "igd.inf_amd64_a", Life = 4, From = "windows", Game = "Lua Torta" }); Dictionary<string, List<Slot>> trail = new Dictionary<string, List<Slot>>(); List<Clue> l = Crash.Clues(s, trail, null, t); Check("queda dentro do driver da Intel não culpa o da NVIDIA: " + (l.Count == 0 ? "" : l[0].Text), l.Count == 1 && l[0].Go == Crash.Page("Intel") && l[0].Text.Contains("32.0.101.1") && !l[0].Text.Contains("596.49"));
                Dictionary<string, GameInfo> games = new Dictionary<string, GameInfo> { { "a", new GameInfo { Name = "Mar de Vidro", Path = @"D:\mar\Game.exe" } }, { "b", new GameInfo { Name = "Lua Torta", Path = @"D:\lua\Game.exe" } } }; s.All.Clear(); foreach (string g in new string[] { "Lua Torta", "Mar de Vidro", "Lua Torta" }) s.All.Add(new Crash_ { Time = Store.Stamp(t.AddMinutes(s.All.Count * 5 - 60)), Exe = "Game.exe", Module = "Game.exe", Life = 4, From = "windows", Game = g });
                l = Crash.Clues(s, trail, games, t); Clue lua = l.Find(delegate(Clue x) { return x.Title.StartsWith("Lua Torta"); }), mar = l.Find(delegate(Clue x) { return x.Title.StartsWith("Mar de Vidro"); }); Check("dois jogos com o mesmo nome de arquivo: cada queda no seu", l.Count == 2 && lua != null && lua.Text.StartsWith("2 vezes") && mar != null && mar.Text.StartsWith("Foi em")); Check("sem saber qual dos dois foi, não escolhe um", Crash.Title(new Crash_ { Exe = "Game.exe", From = "windows" }, games) == null); games.Remove("a"); Check("com um só, é ele", Crash.Title(new Crash_ { Exe = "Game.exe", From = "windows" }, games) == "Lua Torta");
            }
            finally { Crash.Look = look; }
        }
        /// The file of a store that stops answering in the middle, as when the store is writing in it.
        static void CutBase_()
        {
            const string cut = "abs(1 - 9223372036854775807 - id)" /* a question that only breaks while it is being answered */; string dir = Path.Combine(Path.GetTempPath(), "boxbox-corte-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                string db = Path.Combine(dir, "butler.db"); Action<string[]> say = delegate(string[] all) { Galaxy.Open(db, true, delegate(IntPtr d) { foreach (string q in all) if (!Galaxy.Ask(d, q, null)) Check("banco de teste cortado: " + q, false); }); };
                say(new string[] { "CREATE TABLE games(id INTEGER, title TEXT, classification TEXT)", "INSERT INTO games VALUES(1,'Lua Torta','game'),(2,'Mar de Vidro','game')", "CREATE TABLE caves(id TEXT, game_id INTEGER, seconds_run INTEGER, last_touched_at TEXT, installed_size INTEGER, install_location_id TEXT, install_folder_name TEXT, custom_install_folder TEXT)", "INSERT INTO caves VALUES('c-1',1,0,NULL,5,'','','D:\\itch\\lua')", "CREATE TABLE install_locations(id TEXT, path TEXT)", "CREATE TABLE download_keys(id INTEGER, game_id INTEGER, owner_id INTEGER)", "INSERT INTO download_keys VALUES(1,2,70)" });
                int rows = 0; bool half = false, none = true, whole = false; Galaxy.Open(db, false, delegate(IntPtr d) { half = Galaxy.Ask(d, "SELECT " + cut + " FROM games ORDER BY rowid", delegate { rows++; }); bool stopped; none = Galaxy.Ask(d, "SELECT x FROM nada", null, out stopped) || stopped; whole = Galaxy.Ask(d, "SELECT 1", null, out stopped) && !stopped; }); Check("resposta que para no meio não passa por completa", !half && rows == 1 && !none && whole);
                bool broken; List<Owned.Title> before = ItchHall.Titles(db, out broken); Check("itch.io inteiro: " + before.Count, !broken && before.Count == 2); say(new string[] { "DROP TABLE download_keys", "CREATE VIEW download_keys AS SELECT id, 2 AS game_id, " + cut + " AS owner_id FROM games" }); List<Owned.Title> now = ItchHall.Titles(db, out broken); Check("itch.io: a lista da conta parou no meio, e isso é dito", broken);
                now.Clear(); now.Add(new Owned.Title { Name = "Trem", Source = "GOG" }); Owned.Carry(now, before, new List<string> { ItchHall.Store, "GOG" }); Check("e os jogos dela continuam na estante", now.Count == 3 && now.Exists(delegate(Owned.Title t) { return t.Name == "Mar de Vidro"; }));
                say(new string[] { "DROP TABLE caves", "CREATE VIEW caves AS SELECT 'c-1' AS id, 1 AS game_id, 0 AS seconds_run, NULL AS last_touched_at, " + cut + " AS installed_size, '' AS install_location_id, '' AS install_folder_name, 'D:\\itch\\lua' AS custom_install_folder FROM games" }); ItchHall.Read(db, out broken); Check("itch.io: instalados cortados no meio também não viram lista vazia", broken);
            }
            finally { Wipe(dir); }
        }
    }
}
