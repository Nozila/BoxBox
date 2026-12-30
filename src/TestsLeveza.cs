using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static void Room_(Action<string> go) { string at = Path.Combine(Path.GetTempPath(), "boxbox-teste-ção " + Guid.NewGuid()); Directory.CreateDirectory(at); try { go(at); } finally { Wipe(at); } }

        /// A file of data never loses what it had: with the disk full, with somebody reading it, and after a crash that left only zeros.
        static void Writes_()
        {
            Room_(delegate(string at)
            {
                string f = Path.Combine(at, "partidas.json"), copy = f + Store.Copy; Check("gravar: o primeiro e o segundo ficam, com o de antes ao lado", Store.Write(f, "[1]") && Store.Write(f, "[1,2]") && File.ReadAllText(f) == "[1,2]" && File.ReadAllText(copy) == "[1]" && !File.Exists(f + ".novo"));
                DateTime was = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc); File.SetLastWriteTimeUtc(f, was); Check("gravar o que já está lá não acorda o disco", Store.Write(f, "[1,2]") && File.GetLastWriteTimeUtc(f) == was && File.ReadAllText(copy) == "[1]");
                File.WriteAllBytes(f, new byte[40]); Check("arquivo zerado por uma queda volta pela cópia, e o estragado fica guardado", Store.Text(f) == "[1]" && File.ReadAllText(f) == "[1]" && File.Exists(f + ".invalido") && new FileInfo(f + ".invalido").Length == 40);
                File.WriteAllText(f, ""); Check("arquivo vazio também", Store.Text(f) == "[1]"); File.WriteAllBytes(f, new byte[9]); Check("o estragado não vira cópia", Store.Write(f, "[3]") && File.ReadAllText(copy) == "[1]" && File.ReadAllText(f) == "[3]");
                string other = Path.Combine(at, "chave.dat"); Store.Put(other, new byte[] { 1, 2, 3 }, false); bool lost = false; using (File.Open(other, FileMode.Open, FileAccess.Read, FileShare.None)) try { Store.Put(other, new byte[] { 9 }, false); } catch (IOException) { lost = true; } Check("preso por outro programa: o de antes continua inteiro e nada fica pela metade", lost && File.ReadAllBytes(other).Length == 3 && !File.Exists(other + ".novo") && !File.Exists(other + Store.Copy));
                Check("só o que não se refaz ganha cópia", Store.Dear(f) && !Store.Dear(Path.Combine(at, "atualizacao.json")) && !Store.Dear(Path.Combine(at, "placa-original.json")));
                int bad = 0; List<Thread> all = new List<Thread>(); string busy = Path.Combine(at, "uso.json"); Store.Write(busy, "{\"a\":0}"); for (int i = 0; i < 4; i++) { int n = i; Thread t = new Thread(delegate() { for (int k = 0; k < 12; k++) { Store.Write(busy, "{\"a\":" + n + k + "}"); try { if (!Store.Text(busy).EndsWith("}")) Interlocked.Increment(ref bad); } catch (IOException) { } } }); all.Add(t); t.Start(); } foreach (Thread t in all) t.Join(); Check("quatro gravando ao mesmo tempo: nunca se lê a metade (" + bad + ")", bad == 0 && Store.Whole(busy));

                string talk = Path.Combine(at, Diary.Name), old = Path.Combine(at, Past.Name); bool saved; Diary.Edit(talk, delegate(Diary d) { d.Setup.Past = true; for (int i = 0; i < 85; i++) d.Heard(false, "fala " + i + ".", new DateTime(2026, 1, 1, 10, 0, 0).AddMinutes(i)); }, out saved); Check("as falas que saem da tela vão para as antigas", saved && Past.Load(at).Count == 5 && Diary.Load(talk).Talk.Count == 80);
                using (File.Open(old, FileMode.Open, FileAccess.Read, FileShare.None)) Diary.Edit(talk, delegate(Diary d) { d.Heard(false, "mais uma.", new DateTime(2026, 1, 1, 12, 0, 0)); }, out saved); Check("com o arquivo das antigas preso, a fala fica na conversa em vez de sumir", saved && Diary.Load(talk).Talk.Count == 81 && Diary.Load(talk).Talk[0].Text == "fala 5.");
                Diary.Edit(talk, delegate(Diary d) { d.Heard(false, "a última.", new DateTime(2026, 1, 1, 12, 1, 0)); }, out saved); List<Line> past = Past.Load(at); Check("e vai na próxima, sem faltar nem repetir (" + past.Count + ")", past.Count == 7 && past[5].Text == "fala 5." && past[6].Text == "fala 6.");
                Check("a mesma fala não entra duas vezes", Past.Add(at, new List<Line> { past[6] }) && Past.Load(at).Count == 7); File.AppendAllText(old, "{\"Text\":\"cor"); Check("linha cortada no meio só perde ela mesma", Past.Add(at, new List<Line> { new Line { Text = "depois do corte", Time = "2026-01-02 08:00:00" } }) && Past.Load(at).Exists(delegate(Line x) { return x.Text == "depois do corte"; }) && Past.Load(at).Count == 8);

                Vault<Phones> box = new Vault<Phones>("canais.dat", "BoxBox.Teste." + Guid.NewGuid().ToString("N")); box.Look(at); box.Edit(delegate(Phones p) { p.Push = "never"; }); string v = Path.Combine(at, "canais.dat"); File.WriteAllBytes(v, new byte[64]); box.Look(at); box.Edit(delegate(Phones p) { p.Push = "always"; }); Check("cofre que não abre fica guardado antes de começar outro, e sem cópia de quem já foi desligado", File.Exists(v + ".invalido") && new FileInfo(v + ".invalido").Length == 64 && box.Now.Push == "always" && !File.Exists(v + Store.Copy));
            });
        }
    }
}
