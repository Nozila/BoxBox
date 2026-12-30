using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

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
                { string one = Path.Combine(dir, "preso.txt"); File.WriteAllText(one, "x"); using (new FileStream(one, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { List<string> who = Holding.Of(one); Check("estados: o Windows diz quem está com o arquivo: " + string.Join(", ", who.ToArray()), who.Count > 0 && who[0] != ""); } Check("estados: arquivo que não existe não está com ninguém", Holding.Of(Path.Combine(dir, "nada.txt")).Count == 0); }
                Check("estados: solto, volta a abrir", Unread.Among(dir, Book.Files) == null && Unread.Among(null, Book.Files) == null); string folder = Path.Combine(dir, "pasta"); Directory.CreateDirectory(folder); string no = Unread.Why(folder); Check("estados: recusa do Windows é dita como recusa", no != null && no.StartsWith(Lang.T("O Windows não deixou abrir o arquivo ")));

                Lan.Look(dir); Check("estados: rede e câmeras sem arquivo estão vazias, sem erro", Lan.Lost == null && Cams.Lost == null && Incidents.Lost == null); Check("estados: grava a primeira vez", Lan.Edit(delegate(Lan l) { l.Every = 30; }) && Cams.Edit(delegate(Cams c) { c.Days = 60; }) && Incidents.Edit(delegate(List<Incident> l) { }));
                foreach (string name in new string[] { Lan.File_, Cams.File_, Incidents.File_ })
                {
                    string at = Path.Combine(dir, name), had = File.ReadAllText(at); bool lost, kept; using (new FileStream(at, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { lost = (name == Lan.File_ ? Lan.Lost : name == Cams.File_ ? Cams.Lost : Incidents.Lost) != null; kept = name == Lan.File_ ? Lan.Edit(delegate(Lan l) { l.Every = 0; }) : name == Cams.File_ ? Cams.Edit(delegate(Cams c) { c.Days = 3; }) : Incidents.Drop(null); }
                    Check("estados: " + name + " preso avisa, diz que não gravou e continua inteiro", lost && !kept && File.ReadAllText(at) == had);
                }
                Check("estados: solto, grava de novo", Lan.Edit(delegate(Lan l) { l.Every = 60; }) && Lan.Now.Every == 60 && Cams.Now.Days == 60);

                Gifts g = Gifts.Edit(dir, delegate(Gifts x) { x.Took.Add("epic:a"); }); string gifts = Path.Combine(dir, Gifts.Name); Check("estados: o que foi resgatado foi gravado", !g.Unsaved && !File.ReadAllText(gifts).Contains("Unsaved")); using (new FileStream(gifts, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) g = Gifts.Edit(dir, delegate(Gifts x) { x.Took.Clear(); }); Check("estados: sem conseguir gravar, avisa e não perde o que havia", g.Unsaved && Gifts.Read(dir).Took.Contains("epic:a"));
                g = Gifts.Mark(dir, "epic:b"); bool marked = !g.Unsaved && g.Took.Contains("epic:b"); using (new FileStream(gifts, FileMode.Open, FileAccess.Read, FileShare.Read)) g = Gifts.Mark(dir, "epic:c"); Check("estados: jogo marcado como pego que não gravou não aparece como pego, e avisa", marked && g.Unsaved && g.Took.Contains("epic:b") && !g.Took.Contains("epic:c")); g = Gifts.Mark(dir, "epic:b"); Check("estados: tirar a marca também grava", !g.Unsaved && !Gifts.Read(dir).Took.Contains("epic:b"));
                Check("estados: escolher a conta diz se gravou", Pals.Choose(dir, "76561197960265729") && Pals.Choose(dir, null) && Pals.Choose(dir, null) && Pals.Choose(dir, "76561197960265729")); using (new FileStream(Path.Combine(dir, Pals.Name), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Check("estados: conta presa não finge que esqueceu", !Pals.Choose(dir, null));
                Ledger w = Ledger.Edit(dir, delegate(Ledger x) { x.Hush("r::teste", true); }); Check("estados: aviso silenciado foi gravado", w != null && !w.Unsaved && Ledger.Read(dir).Quiet.Contains("r::teste")); using (new FileStream(Path.Combine(dir, Ledger.Name), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Check("estados: avisos presos não viram lista vazia", Ledger.Read(dir) == null);

                Check("estados: o que não abriu é dito pelo que era", Ui.Shut_("ms-settings:sound", false).Contains("configurações") && Ui.Shut_("https://exemplo.invalid/", false).Contains("navegador") && Ui.Shut_("steam://run/1", false).Contains("Steam") && Ui.Shut_(Path.Combine(dir, "sumiu.txt"), true) == Lang.T("Não encontrei mais ") + "sumiu.txt." && Ui.Shut_(dir, false) == Lang.T("O Windows não abriu a pasta.") && Ui.Shut_(f, false).Contains("partidas.json") && !Ui.Shut_(f, false).Contains(dir)); Check("estados: erro que ninguém esperava vira frase", Ui.Broke_(new InvalidOperationException("x")) == Ui.Broke_(new InvalidOperationException()));
                string root = @"Software\BoxBoxTeste-" + Guid.NewGuid().ToString("N"), starts = Path.Combine(dir, "inicializar"); Directory.CreateDirectory(starts); File.WriteAllText(Path.Combine(starts, "Lua Torta.lnk"), ""); using (RegistryKey mine = Registry.CurrentUser.CreateSubKey(root)) try
                {
                    string shut; List<Start> l = Starts.All(mine, mine, starts, null, out shut); Check("estados: início do Windows lido inteiro não tem motivo", l.Count == 1 && shut == null && Starts.All(mine, mine, Path.Combine(dir, "nada"), null, out shut).Count == 0 && shut == null);
                    DirectoryInfo at = new DirectoryInfo(starts); FileSystemAccessRule no_ = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ListDirectory, AccessControlType.Deny); DirectorySecurity rule = at.GetAccessControl(); rule.AddAccessRule(no_); at.SetAccessControl(rule); try { l = Starts.All(mine, mine, starts, null, out shut); Check("estados: pasta recusada não vira nenhum programa: " + shut, l.Count == 0 && shut == Lang.T("O Windows não me deixou ler ") + Lang.T("a pasta Inicializar") + "."); } finally { rule = at.GetAccessControl(); rule.RemoveAccessRule(no_); at.SetAccessControl(rule); }
                }
                finally { Registry.CurrentUser.DeleteSubKeyTree(root, false); }
                int asked = 0; Mice mice = new Mice(null); mice.Idle = delegate { return 0; }; mice.Hub = delegate { return false; }; mice.Find = delegate { asked++; throw new InvalidOperationException("teste"); }; try { mice.Apply(Wish(1600, 1)); Check("estados: leitura do mouse que quebra não derruba o programa e tenta de novo", Soon(delegate { return asked > 0; }) && Ui.MouseBlank(new MouseState { Where = "bad" })[0] != Ui.MouseBlank(new MouseState { Where = "shut" })[0]); } finally { mice.Dispose(); }
                int seen = 0; Lamps lamps = new Lamps(); lamps.Idle = delegate { return 0; }; lamps.Find = delegate { seen++; throw new InvalidOperationException("teste"); }; try { lamps.Enable(true); lamps.Show(new Rgb[] { new Rgb(1, 0, 0) }); Check("estados: luz que quebra é dita, sem derrubar o programa", Soon(delegate { return seen > 0 && lamps.Story == Lang.T("A conversa com os aparelhos com luz falhou. Tento de novo sozinho."); })); } finally { lamps.Dispose(); }
                Config c_ = new Config(); c_.Repair(); c_.Overlay = 1; Stats z = new Stats { Game = "lua.exe", Ready = true }; string wait = Overlay.Note(c_, z); z.Dark = true; string dark = Overlay.Note(c_, z); z.Ready = false; string locked = Overlay.Note(c_, z); z.Ready = true; z.Dark = false; z.Fps = 60; bool calm = Overlay.Note(c_, z) == null; z.Stopped = "21:34"; Check("estados: sobre o jogo, o traço no lugar do FPS diz por quê", wait != null && dark != null && locked != null && wait != dark && dark != locked && calm && Overlay.Note(c_, z).EndsWith("21:34") && Overlay.Note(c_, new Stats()) == null);

                string falls = Path.Combine(dir, "falhas.json"); File.WriteAllText(falls, "[{\"Time\":\"2026-12-20 10:00:00\",\"Kind\":\"disk\",\"Code\":\"F:\"},{\"Time\":\"2026-12-21 10:00:00\",\"Kind\":\"disk\",\"Code\":\"F:\"}]"); Check("estados: marcar quem tirou o disco diz se achou e gravou", Failures.Own(falls, "2026-12-20 10:00:00", true) == 1 && Failures.Own(falls, "2026-01-01 10:00:00", true) == 0); using (new FileStream(falls, FileMode.Open, FileAccess.Read, FileShare.Read)) Check("estados: quando o disco recusa, não diz que gravou", Failures.Own(falls, "2026-12-21 10:00:00", false) == -1);
            }
            finally { Lan.Look(was); Directory.Delete(dir, true); }
        }
    }
}
