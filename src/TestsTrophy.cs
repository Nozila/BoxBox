using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// Achievements changed in an imitated Steam, with the way back.
        static void Trophy_T()
        {
            DateTime t = new DateTime(2026, 12, 29, 10, 0, 0); string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                List<Medal> l = new List<Medal> { new Medal { Id = "A", Got = true }, new Medal { Id = "B" }, new Medal { Id = "C", Shut = true } }; Dictionary<string, bool> want = Trophies.Different(l, new Dictionary<string, bool> { { "A", true }, { "B", true }, { "C", true } }); Check("só o que muda, e nunca a do servidor", want.Count == 1 && want["B"]); Dictionary<string, bool> live = new Dictionary<string, bool> { { "A", true }, { "B", false } }; bool copied = false; string fail = null; Trophies.Setter set = delegate(string app, Dictionary<string, bool> go, out Dictionary<string, bool> prior) { copied = File.Exists(Path.Combine(dir, Trophies.Name)); prior = null; if (fail != null) return fail; prior = new Dictionary<string, bool>(); foreach (KeyValuePair<string, bool> x in go) { prior[x.Key] = live[x.Key]; live[x.Key] = x.Value; } return null; };
                Trophies.Do(dir, "7", "9", want, new Dictionary<string, bool> { { "B", false } }, set, t); Check("a cópia vem antes da mudança", copied && live["B"] && Trophies.Last(dir, "7", "9") != null); Trophies.Undo(dir, "7", "9", set); Check("desfazer volta como estava", !live["B"] && live["A"] && Trophies.Last(dir, "7", "9") == null); fail = "não"; Check("se a Steam nega, nada a desfazer", Trophies.Do(dir, "7", "9", want, new Dictionary<string, bool>(), set, t) == "não" && Trophies.Last(dir, "7", "9") == null); File.WriteAllText(Path.Combine(dir, Trophies.Name), "{x"); File.WriteAllText(Path.Combine(dir, Trophies.Name + Store.Copy), "{x"); fail = null; Trophies.Do(dir, "7", "9", want, new Dictionary<string, bool>(), set, t); Check("sem onde guardar a cópia, não muda", !live["B"]); File.Delete(Path.Combine(dir, Trophies.Name)); File.Delete(Path.Combine(dir, Trophies.Name + Store.Copy)); Trophies.Do(dir, "7", "9", want, new Dictionary<string, bool>(), set, t); File.WriteAllText(Path.Combine(dir, Trophies.Name), "{x"); Check("estragado com cópia boa: recupera, e a última mudança ainda se desfaz", live["B"] && Trophies.Last(dir, "7", "9") != null && File.Exists(Path.Combine(dir, Trophies.Name + ".invalido"))); Trophies.Undo(dir, "7", "9", set); Check("e volta como estava", !live["B"]);
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
