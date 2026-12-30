using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// What the person has is still there after a crash in the middle, a file that another program holds, a file cut in half and two programs writing at once.
        static void Kept_T()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-guarda-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<string, string> at = delegate(string n) { return Path.Combine(dir, n); }; try
            {
                string f = at("boxbox.json"); Config c = new Config(); c.Repair(); c.Fps = 8; Store.Write(f, c.Json(), true); using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) { c = Config.Load(f); c.Fps = 24; }
                Check("ajustes que não abriram: o que veio no lugar não é gravado por cima", !Store.Write(f, c.Json(), true) && Config.Load(f).Fps == 8 && !File.Exists(f + ".invalido")); Check("e depois de abrir, grava como sempre", Store.Write(f, c.Json(), true) && Config.Load(f).Fps == 24);
                File.Delete(f + Store.Copy); File.Move(f, f + ".novo"); Check("queda no instante da troca: o que já estava pronto toma o lugar", Config.Load(f).Fps == 24 && File.Exists(f) && !File.Exists(f + ".novo")); File.WriteAllText(at("casa.json.novo"), "{\"All\":[{\"Na"); File.WriteAllText(at("undervolt.json.novo"), "{}"); Store.Rescue(dir); Check("metade de um arquivo não toma, nem um original que já foi devolvido", !File.Exists(at("casa.json")) && !File.Exists(at("undervolt.json")));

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
