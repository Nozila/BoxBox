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
    }
}
