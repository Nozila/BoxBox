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

        /// A full disk, a held file and a cut in the middle leave the version that was there, and the old versions do not pile up.
        static void Install_()
        {
            Room_(delegate(string at)
            {
                Check("disco cheio é dito como disco cheio, e outro erro não", Install.Full(new IOException("x", unchecked((int)0x80070070))) && Install.Full(new IOException("x", unchecked((int)0x80070027))) && !Install.Full(new IOException("x", unchecked((int)0x80070020))) && Install.Why(new IOException("x", unchecked((int)0x80070070)), at).Contains("cheio") && Install.Why(new UnauthorizedAccessException(), at).Contains(at));
                string exe = Path.Combine(at, "BoxBox.exe"), from = Path.Combine(at, "nova.exe"), half = Path.Combine(at, "BoxBox-novo.exe"); File.WriteAllText(exe, "antiga"); File.WriteAllText(from, "nova"); File.WriteAllText(half, "metade de uma vez que caiu"); File.WriteAllText(Path.Combine(at, "partidas.json"), "[1]"); string wrong; using (File.Open(from, FileMode.Open, FileAccess.Read, FileShare.None)) { bool gave = false; try { Install.Over(from, exe, 200); } catch (IOException) { gave = true; } Check("sem conseguir ler a nova, a antiga fica inteira", gave && File.ReadAllText(exe) == "antiga" && !File.Exists(half)); }
                wrong = Install.Put(from, at, delegate(Config c) { c.Palette = "menta"; }); Check("instala por cima em pasta com acento e espaço, sem sobra", wrong == null && File.ReadAllText(exe) == "nova" && !File.Exists(half) && File.ReadAllText(Path.Combine(at, "partidas.json")) == "[1]" && Config.Load(Path.Combine(at, "boxbox.json")).Palette == "menta");
                for (int i = 0; i < 6; i++) { string d = Path.Combine(at, "versao-0." + i); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "BoxBox.exe"), "v" + i); File.SetLastWriteTimeUtc(Path.Combine(d, "BoxBox.exe"), new DateTime(2026, 1, 1 + i, 0, 0, 0, DateTimeKind.Utc)); File.WriteAllText(Path.Combine(d, "partidas.json"), "[" + i + "]"); } Directory.Delete(Path.Combine(at, "versao-"), true); Install.Thin(at); int whole = 0, data = 0; foreach (string d in Directory.GetDirectories(at, "versao-*")) { if (File.Exists(Path.Combine(d, "BoxBox.exe"))) whole++; if (File.Exists(Path.Combine(d, "partidas.json"))) data++; } Check("ficam as três versões mais novas, e os dados de todas (" + whole + ", " + data + ")", whole == 3 && data == 6 && File.Exists(Path.Combine(at, @"versao-0.5\BoxBox.exe")) && !File.Exists(Path.Combine(at, @"versao-0.0\BoxBox.exe")));
            });
        }

        /// A version that could not be put in place is not a version that does not open, and going back is a choice.
        static void Return_()
        {
            Room_(delegate(string at)
            {
                string sub = Path.Combine(at, Renew.Folder), exe = Path.Combine(at, "BoxBox.exe"), from = Path.Combine(sub, "BoxBox.exe"); Directory.CreateDirectory(sub); File.WriteAllText(exe, "antiga"); File.WriteAllText(from, "nova"); File.WriteAllText(Path.Combine(at, Diary.Name), "{\"City\":\"Lua\"}"); Renew.Keep(at, new Renewal { Version = "9.1.0", Ready = true }); int again = 0, opened = 0;
                bool ok; using (File.Open(from, FileMode.Open, FileAccess.Read, FileShare.None)) ok = Renew.Swap(at, from, delegate { opened++; return true; }, delegate { }, delegate { again++; }); Renewal r = Renew.Read(at); string said = Renew.Told(at); Check("não deu para trocar: a de antes reabre, a nova não leva a culpa e o motivo é dito", !ok && opened == 0 && again == 1 && File.ReadAllText(exe) == "antiga" && r.Refused == null && r.Ready && said != null && !said.Contains("não abriu") && Renew.Told(at) == null);
                Check("sozinha, só tenta de novo no dia seguinte", Renew.Waits(r, DateTime.Now) && !Renew.Waits(r, DateTime.Now.AddHours(25)) && !Renew.Waits(new Renewal(), DateTime.Now) && !Renew.Waits(r, DateTime.Now.AddHours(-2)));
                Check("sem ninguém olhando, o download que falhou não se repete a cada dez minutos", Renew.Fetch(at, null) != null && Renew.Read(at).Stuck == r.Stuck);
                ok = Renew.Swap(at, from, delegate { return true; }, delegate { }, delegate { again++; }, true); r = Renew.Read(at); Check("volta escolhida pela pessoa não vira aviso de defeito, e a conversa continua", ok && again == 1 && File.ReadAllText(exe) == "nova" && r.Said == null && r.Stuck == null && Diary.Load(Path.Combine(at, Diary.Name)).City == "Lua");
                Check("sem versão guardada não oferece a volta", Renew.Kept(at, "999.0") == null); string old = Path.Combine(at, "versao-de-antes"); Directory.CreateDirectory(old); File.Copy(Install.Self, Path.Combine(old, "BoxBox.exe")); Check("só volta para uma mais velha que esta", Renew.Kept(at, "999.0") == Renew.Mine && Renew.Kept(at, Renew.Mine) == null && Renew.Kept(at, "0.1") == null);
            });
        }

        /// What the remover takes, what it leaves, and that it says the truth about both.
        static void Uninstall_()
        {
            Room_(delegate(string at)
            {
                Action fill = delegate { foreach (string n in Install.Data) File.WriteAllText(Path.Combine(at, n), "x"); foreach (string n in new string[] { "BoxBox.exe", "chave.dat", "chave-groq.dat", "chave-novo-servico.dat", "chave-email.dat.invalido", "partidas.json.copia", "canais.dat.invalido-visto", "casa.json.novo", "mouse-antes-lua.txt", "teclado-antes-5005.txt", "boxbox-4.9-pneu-amarelo.ico" }) File.WriteAllText(Path.Combine(at, n), "x"); foreach (string d in new string[] { "medicoes", "historico", "voz", "versao-4.8" }) Directory.CreateDirectory(Path.Combine(at, d)); };
                fill(); List<string> left = Install.Take(at, true); Check("guardando os dados: saem o programa, o que baixou, as chaves e as senhas", left.Count == 0 && !File.Exists(Path.Combine(at, "BoxBox.exe")) && Directory.GetFiles(at, "chave*").Length == 0 && !Directory.Exists(Path.Combine(at, "voz")) && Directory.GetFiles(at, "*.ico").Length == 0); bool all = true; foreach (string n in Install.Data) all &= File.Exists(Path.Combine(at, n)); Check("e ficam todos os dados, as cópias e a versão de antes", all && File.Exists(Path.Combine(at, "partidas.json.copia")) && File.Exists(Path.Combine(at, "mouse-antes-lua.txt")) && Directory.Exists(Path.Combine(at, "historico")) && Directory.Exists(Path.Combine(at, "versao-4.8")));
                fill(); File.WriteAllText(Path.Combine(at, "partidas da Ana.txt"), "x"); left = Install.Take(at, false); string[] still = Directory.GetFileSystemEntries(at); Check("sem guardar: só fica o que não é dele (" + still.Length + ")", left.Count == 0 && still.Length == 1 && still[0].EndsWith("partidas da Ana.txt")); string said = Welcome.Left_(at, false, null, new List<string>()); Check("e isso é dito", said.Contains("1 item") && said.Contains(at)); Check("com dados guardados, com arquivos feitos e com modelos em outra pasta, cada um é dito", Welcome.Left_(at, true, @"D:\modelos", new List<string> { @"C:\Users\Ana\Videos\Box Box" }).Contains(@"D:\modelos") && Welcome.Left_(at, true, null, new List<string> { @"C:\Users\Ana\Videos\Box Box" }).Contains("Videos")); Check("sem nada, nada", Welcome.Left_(Path.Combine(at, "nao-existe"), false, null, new List<string>()) == Lang.T("Não ficou nada dele nesta conta."));
                fill(); using (File.Open(Path.Combine(at, "BoxBox.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) { left = Install.Take(at, false); Check("programa preso: diz qual foi, e ele continua lá para tentar de novo", left.Count == 1 && left[0] == "BoxBox.exe" && File.Exists(Path.Combine(at, "BoxBox.exe"))); } Check("na segunda vez sai", Install.Take(at, false).Count == 0 && !File.Exists(Path.Combine(at, "BoxBox.exe")));
                File.WriteAllText(Path.Combine(at, "ia.json"), "{\"Shelf\":" + Ai.Js().Serialize(Path.GetTempPath().TrimEnd('\\')) + "}"); Check("os modelos em outra pasta são achados, e os da pasta dele não contam", Install.Models(at) == Path.GetTempPath().TrimEnd('\\')); File.WriteAllText(Path.Combine(at, "ia.json"), "{\"Shelf\":" + Ai.Js().Serialize(Path.Combine(at, "modelos")) + "}"); Check("nem arquivo estragado derruba", Install.Models(at) == null); File.WriteAllText(Path.Combine(at, "ia.json"), "{"); Check("ia.json estragado", Install.Models(at) == null);
                foreach (string n in new string[] { Diary.Name, Past.Name, Renew.Name, Votes.Name, DeskBook.Name, Journal.Name, Journal.Live, Own.Name, Routine.Name, Ledger.Name, Trail.File_, Trail.Alive, Ebb.Name, Path.GetFileName(DriverBefore.File_(at)) }) Check("o removedor conhece " + n, Array.IndexOf(Install.Data, n) >= 0);
            });
        }
    }
}
