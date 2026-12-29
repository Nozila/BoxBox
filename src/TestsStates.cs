using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// Empty and failed are different things: a file that did not open says so, and is never written over by an empty one.
        static void States_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()), was = Lan.Folder; Directory.CreateDirectory(dir); try
            {
                string f = Path.Combine(dir, "partidas.json"); Check("estados: arquivo que não existe é vazio, e não erro", Unread.Why(f) == null && Unread.Why(null) == null && Unread.Why(Path.Combine(dir, "nada", "x.json")) == null); File.WriteAllText(f, "[]"); Check("estados: arquivo que abre não tem motivo", Unread.Why(f) == null);
                using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read)) Check("estados: quem só lê junto não atrapalha", Unread.Why(f) == null);
                using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { string why = Unread.Why(f); Check("estados: arquivo preso por outro programa diz isso e o nome dele: " + why, why != null && why.StartsWith(Lang.T("Outro programa está usando o arquivo ")) && why.Contains("partidas.json") && !why.Contains(dir)); Check("estados: o histórico acha o arquivo que não abriu", Array.IndexOf(Book.Files, "partidas.json") >= 0 && Unread.Among(dir, Book.Files) == why); }
                Check("estados: solto, volta a abrir", Unread.Among(dir, Book.Files) == null && Unread.Among(null, Book.Files) == null); string folder = Path.Combine(dir, "pasta"); Directory.CreateDirectory(folder); string no = Unread.Why(folder); Check("estados: recusa do Windows é dita como recusa", no != null && no.StartsWith(Lang.T("O Windows não deixou abrir o arquivo ")));

                Lan.Look(dir); Check("estados: rede e câmeras sem arquivo estão vazias, sem erro", Lan.Lost == null && Cams.Lost == null && Incidents.Lost == null); Check("estados: grava a primeira vez", Lan.Edit(delegate(Lan l) { l.Every = 30; }) && Cams.Edit(delegate(Cams c) { c.Days = 60; }) && Incidents.Edit(delegate(List<Incident> l) { }));
                foreach (string name in new string[] { Lan.File_, Cams.File_, Incidents.File_ })
                {
                    string at = Path.Combine(dir, name), had = File.ReadAllText(at); bool lost, kept; using (new FileStream(at, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { lost = (name == Lan.File_ ? Lan.Lost : name == Cams.File_ ? Cams.Lost : Incidents.Lost) != null; kept = name == Lan.File_ ? Lan.Edit(delegate(Lan l) { l.Every = 0; }) : name == Cams.File_ ? Cams.Edit(delegate(Cams c) { c.Days = 3; }) : Incidents.Drop(null); }
                    Check("estados: " + name + " preso avisa, diz que não gravou e continua inteiro", lost && !kept && File.ReadAllText(at) == had);
                }
                Check("estados: solto, grava de novo", Lan.Edit(delegate(Lan l) { l.Every = 60; }) && Lan.Now.Every == 60 && Cams.Now.Days == 60);

                Gifts g = Gifts.Edit(dir, delegate(Gifts x) { x.Took.Add("epic:a"); }); string gifts = Path.Combine(dir, Gifts.Name); Check("estados: o que foi resgatado foi gravado", !g.Unsaved && !File.ReadAllText(gifts).Contains("Unsaved")); using (new FileStream(gifts, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) g = Gifts.Edit(dir, delegate(Gifts x) { x.Took.Clear(); }); Check("estados: sem conseguir gravar, avisa e não perde o que havia", g.Unsaved && Gifts.Read(dir).Took.Contains("epic:a"));
                Check("estados: escolher a conta diz se gravou", Pals.Choose(dir, "76561197960265729") && Pals.Choose(dir, null) && Pals.Choose(dir, null) && Pals.Choose(dir, "76561197960265729")); using (new FileStream(Path.Combine(dir, Pals.Name), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Check("estados: conta presa não finge que esqueceu", !Pals.Choose(dir, null));
                Ledger w = Ledger.Edit(dir, delegate(Ledger x) { x.Hush("r::teste", true); }); Check("estados: aviso silenciado foi gravado", w != null && !w.Unsaved && Ledger.Read(dir).Quiet.Contains("r::teste")); using (new FileStream(Path.Combine(dir, Ledger.Name), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Check("estados: avisos presos não viram lista vazia", Ledger.Read(dir) == null);

                string falls = Path.Combine(dir, "falhas.json"); File.WriteAllText(falls, "[{\"Time\":\"2026-12-20 10:00:00\",\"Kind\":\"disk\",\"Code\":\"F:\"},{\"Time\":\"2026-12-21 10:00:00\",\"Kind\":\"disk\",\"Code\":\"F:\"}]"); Check("estados: marcar quem tirou o disco diz se achou e gravou", Failures.Own(falls, "2026-12-20 10:00:00", true) == 1 && Failures.Own(falls, "2026-01-01 10:00:00", true) == 0); using (new FileStream(falls, FileMode.Open, FileAccess.Read, FileShare.Read)) Check("estados: quando o disco recusa, não diz que gravou", Failures.Own(falls, "2026-12-21 10:00:00", false) == -1);
            }
            finally { Lan.Look(was); Directory.Delete(dir, true); }
        }
    }
}
