using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// A card made of paper: it writes down every order it gets, and refuses the ones it is told to.
        sealed class PaperChip : IChip
        {
            public readonly List<string> Said = new List<string>(); public int Load = 95, Sick; string plan = "";
            int Got(string s) { Said.Add(s); return Sick; } public int Shift(int v) { return Got("s" + v); } public int Limit(int v) { return Got("l" + v); } public int Memory(int v) { return Got("m" + v); } public int Watts(int v) { return Got("w" + v); } public int Warm(int v) { return Got("t" + v); }
            public int Blow(FanLine f) { if (!Said.Contains("f")) Said.Add("f"); return 50; } public void Calm() { if (Said.Contains("f")) Said.Add("f0"); } public bool Holds(string p) { return plan == p; } public int Draw(string p) { plan = p; return Got("c"); } public int Undraw() { plan = ""; return Got("c0"); } public int Use() { return Load; } public void Close() { }
            public string All { get { return string.Join(" ", Said.ToArray()); } }
        }
        static void Gentle_()
        {
            // ---- only what is different
            PaperChip c = new PaperChip(); GpuHand h = new GpuHand(c, null, null); h.Set(0, 0, "", 0, 0, 0); h.Wind(null); h.Breathe(); h.Free(); Check("placa sem ajuste: abrir e fechar não manda nada (" + c.All + ")", c.Said.Count == 0 && !h.Any);
            h.Set(90, 1500, "", 0, 0, 0); h.Set(90, 1500, "", 0, 0, 0); h.Set(90, 1605, "", 0, 0, 0); Check("só vai o que mudou (" + c.All + ")", c.All == "l1500 s90 l1605"); h.Free(); Check("o que foi posto volta, com o limite por último (" + c.All + ")", c.All == "l1500 s90 l1605 s0 l0" && !h.Any); h.Free(); Check("e volta uma vez só", c.Said.Count == 5);
            c = new PaperChip(); c.Sick = 3; h = new GpuHand(c, null, null); h.Set(90, 1500, "", 0, 0, 0); Check("ordem recusada é avisada e desfeita, e o que não voltou não é esquecido (" + c.All + ")", h.Error == 3 && c.All == "l1500 s90 s0 l0" && h.Any); c.Sick = 0; h.Free(); Check("e volta quando a placa aceita", !h.Any);

            string dir = Path.Combine(Path.GetTempPath(), "boxbox-calma-" + Guid.NewGuid().ToString("N")), mark = Path.Combine(dir, "uso.txt"), channel = "BoxBox.Teste.Gpu." + Guid.NewGuid(); Directory.CreateDirectory(dir); Func<int, string> path = Handover.PathOf; string home = Trail.Home, card = Deeds.Card; Func<string, bool> open = Handover.Game; try
            {
                c = new PaperChip(); h = new GpuHand(c, null, mark); h.Set(90, 0, "", 0, 0, 0); c = new PaperChip(); h = new GpuHand(c, null, mark); Check("parte com permissão derrubada: a próxima sabe o que ficou", h.Shift == 90 && c.Said.Count == 0); h.Set(0, 0, "", 0, 0, 0); Check("e devolve", c.All == "s0" && !File.Exists(mark)); File.WriteAllText(mark, "1000|90|0"); Check("o que ficou antes de o Windows reiniciar não conta", new GpuHand(new PaperChip(), null, mark).Shift == 0);

                // ---- the elevated side, with a game open and the program leaving
                using (GpuLink link = new GpuLink(channel, true))
                {
                    double now = 0; bool playing = true, others = false; Action<int, Action<int>> turn = delegate(int seconds, Action<int> each) { double end = now + seconds; int step = 0; try { GpuServe.Run(link, h, c, delegate { return playing; }, delegate { return others; }, delegate { }, delegate { return now; }, delegate { now += .2; if (each != null) each(step++); if (now >= end) throw new TimeoutException(); }); } catch (TimeoutException) { } };
                    Action fresh = delegate { c = new PaperChip(); h = new GpuHand(c, null, null); link.Beat(GpuLink.HostBeat); link[GpuLink.Leave] = 0; link[GpuLink.WantOffset] = 90; link[GpuLink.WantCap] = 1500; link[GpuLink.Order]++; turn(1, null); }; fresh(); Check("a parte com permissão põe o pedido (" + c.All + ")", c.All == "l1500 s90" && link[GpuLink.Cap] == 1500 && link[GpuLink.Done] == link[GpuLink.Order]);
                    link[GpuLink.Leave] = 2; turn(300, null); Check("fechado com o jogo aberto: com a placa cheia nada é mandado (" + c.All + ")", c.Said.Count == 2); link[GpuLink.Leave] = 0; link.Beat(GpuLink.HostBeat); turn(5, null); Check("aberto de novo no meio do jogo: continua sem ordem nenhuma", c.Said.Count == 2);
                    link[GpuLink.Leave] = 2; c.Load = 10; turn(9, null); int early = c.Said.Count; turn(15, null); Check("a placa descansou: volta, e espera antes disso (" + early + ", " + c.All + ")", early == 2 && c.All == "l1500 s90 s0 l0"); 
                    fresh(); link[GpuLink.Leave] = 2; turn(3000, null); Check("a espera não tem prazo: nem depois de 50 minutos sai ordem no meio da partida", c.Said.Count == 2 && h.Any); c.Sick = 5; c.Load = 5; double from = now; turn(300, null); Check("placa em descanso que recusa: não insiste para sempre", now - from < 90 && h.Any); c.Sick = 0; h.Free(); fresh(); link[GpuLink.Leave] = 2; playing = false; double at = now; turn(30, null); Check("o jogo fechou: a parte sai na hora, e quem a chamou devolve", now - at < 1); h.Free(); Check("tudo no original", !h.Any);
                    others = true; foreach (int why in new int[] { 1, 2, 0 }) { fresh(); link[GpuLink.Leave] = why; if (why == 0) link[GpuLink.HostBeat] = 0; turn(900, null); int sent = c.Said.Count; c.Load = 5; turn(9, null); bool early_ = c.Said.Count == sent; at = now; turn(60, null); Check("outro usuário no computador e a placa cheia: nenhuma ordem, por mais que peçam para sair (" + why + ", " + c.All + ")", sent == 2 && early_ && !h.Any && now - at < 15); }
                    others = false; playing = true;
                    fresh(); link[GpuLink.HostBeat] = 0; turn(100, null); Check("programa sumiu com o jogo aberto: espera do mesmo jeito", c.Said.Count == 2); fresh(); link[GpuLink.Leave] = 1; at = now; turn(30, null); Check("pedido para sair já: sai já", now - at < 1); c = new PaperChip(); h = new GpuHand(c, null, null); link[GpuLink.HostBeat] = 0; link[GpuLink.Leave] = 0; at = now; turn(30, null); Check("sem ajuste, perder o sinal de vida não manda nada", c.Said.Count == 0 && now - at < 1);

                    // ---- the side that asks
                    link.Beat(GpuLink.HelperBeat); link[GpuLink.Leave] = 2; link[GpuLink.WantOffset] = 90; link[GpuLink.WantCap] = 1500; int order = link[GpuLink.Order]; GpuControl g = new GpuControl(new GpuLink(channel, true), true, true); g.Want(90, 1500, 7); Check("o programa que abre assume o que está na placa sem ordem nova", link[GpuLink.Order] == order && link[GpuLink.Leave] == 0 && link[GpuLink.WantCap] == 1500); ((IPart)g).Part(); g.Dispose(); Check("fechar com o jogo aberto não tira nada", link[GpuLink.Order] == order && link[GpuLink.Leave] == 2 && link[GpuLink.WantOffset] == 90);
                    link.Beat(GpuLink.HelperBeat); g = new GpuControl(new GpuLink(channel, true), true, false); g.Want(90, 1500, 7); ((IPart)g).Part(); Check("parte de versão antiga: alguém precisa ficar respondendo", ((IPart)g).Hasty && link[GpuLink.Leave] == 0); g.Dispose(); g = new GpuControl(new GpuLink(channel, true), false, true); g.Dispose(); Check("quem só lê não mexe no que está em uso", link[GpuLink.WantOffset] == 90 && link[GpuLink.Leave] == 0);
                }

                // ---- the notebook: closing and opening with a game in progress
                string exe = @"Z:\jogo.exe", book = Path.Combine(dir, "partidas.json"); Handover.PathOf = delegate(int id) { return id == 7 ? exe : null; }; Config k = new Config(); k.StartTs = false; k.Calm = false; k.PowerMode = 0; k.FanMode = 1; k.Repair(); Board b = new Board(); FakeGpu f = new FakeGpu(); f.On = true;
                Handover kept; using (Monitor m = new Monitor(b, f, null, k, book)) { m.Begin(7, exe, new Found("X", "teste")); b.Modes.Clear(); m.End(true); kept = m.After; Check("fechado no meio do jogo: o modo e as ventoinhas ficam", b.Modes.Count == 0 && b.Max && kept != null && kept.Mode == 0 && kept.Sent == 2 && kept.Fans && kept.Owes); } Handover read = Handover.Read(dir); Check("e fica escrito o que falta devolver", read != null && read.Playing && read.Mode == 0 && read.Exe == exe);
                b = new Board(); b.Max = true; using (Monitor m = new Monitor(b, new FakeGpu(), null, k, book)) { m.Settling(); Check("aberto com o jogo em andamento: nada é mandado de novo", b.Modes.Count == 0 && b.Max && m.GameId == 7 && Handover.Read(dir) == null); m.End(); Check("o jogo fechou: agora volta", b.Modes.Count == 1 && b.Modes[0] == 0 && !b.Max); }
                read.Keep(dir); b = new Board(); b.Max = true; read.Back(b, dir); Check("sem o programa, quem ficou esperando devolve", b.Modes.Count == 1 && b.Modes[0] == 0 && !b.Max && Handover.Read(dir) == null); read.Boot -= 5000; Check("depois de reiniciar, o jogo anotado não é mais o mesmo", !read.Playing);
                using (Monitor m = new Monitor(b = new Board(), new FakeGpu(), null, k, book)) { m.Begin(8, @"Z:\outro.exe", new Found("Y", "teste")); b.Modes.Clear(); m.End(true); Check("se o jogo já tinha fechado, tudo volta na hora", m.After == null && b.Modes.Count == 1 && b.Modes[0] == 0); }

                // ---- what the disk did not take, and another user on the computer
                read = new Handover { Pid = 7, Exe = exe, Boot = Handover.Booted, Mode = 0, Sent = 2, Fans = true }; Handover.Gone(dir); Store.Write(Path.Combine(dir, Handover.Name), "{}"); using (new FileStream(Path.Combine(dir, Handover.Name), FileMode.Open, FileAccess.Read, FileShare.None)) Check("não gravou o que falta devolver: fica sabendo", !read.Keep(dir) && !read.Kept); Handover taken = Handover.Unpack(read.Pack()); Check("e quem espera recebe em mãos", taken != null && taken.Playing && taken.Mode == 0 && taken.Fans && Handover.Unpack("não é") == null); Handover.Gone(dir);
                int lets = 0; double busy = 95; Action let = delegate { lets++; }; Func<double> use = delegate { return busy; }; taken.Beat = true; b = new Board(); b.Max = true; Presence_.Crowd = delegate { return true; }; bool done = taken.Turn(b, dir, false, use, 1, let); Handover.PathOf = delegate { return null; }; for (int i = 0; i < 900; i++) done |= taken.Turn(b, dir, false, use, 1, let); Check("o jogo daqui fechou e o do outro usuário puxa a placa: nada volta", !done && lets == 0 && b.Max && b.Modes.Count == 0);
                busy = 3; for (int i = 0; i < 9; i++) taken.Turn(b, dir, false, use, 1, let); int soon = lets; for (int i = 0; i < 9; i++) done |= taken.Turn(b, dir, false, use, 1, let); Check("a placa descansou: ela volta uma vez, e o notebook espera a pessoa", soon == 0 && lets == 1 && !done && b.Max && b.Modes.Count == 0); done = taken.Turn(b, dir, true, use, 1, let); Check("a pessoa voltou: o modo e as ventoinhas também", done && !b.Max && b.Modes.Count == 1 && b.Modes[0] == 0 && lets == 1); Presence_.Crowd = delegate { return false; };

                // ---- never a new version with a game open
                Handover.Game = delegate { return true; }; Check("com jogo aberto não atualiza, nem volta à versão de antes", !Renew.Go(dir, true) && !Renew.Go(dir, false) && Renew.Back(dir) == Handover.Busy); int looks = 0; Handover.Game = delegate { return ++looks < 4; }; Handover.Hold(dir, 1); Check("a volta automática espera o jogo fechar", looks == 4);

                // ---- what was done before a fall
                Deeds.Card = Path.Combine(dir, "placa.txt"); DateTime t = new DateTime(2026, 5, 20, 21, 0, 0); File.WriteAllLines(Path.Combine(dir, Trail.File_), new string[] { "2026-05-20 20:00:00\tinicio\t", "2026-05-20 20:59:40\tfez\tcooler 1", "2026-05-20 20:59:50\tfim\tnormal" }); File.WriteAllLines(Deeds.Card, new string[] { "2026-05-20 20:58:00\tfez\tdeslocamento 90", "2026-05-20 20:59:51\tfez\tlimite 0" });
                string near = Deeds.Near(dir, t, false); Check("a queda conta o que o programa fez logo antes: " + near, near.Contains("fechou às 20:59:50") && near.Contains("tirou o limite de clock da placa às 20:59:51") && near.Contains("ventoinhas no máximo") && !near.Contains("+90") && near.Contains("não prova")); Check("fora dos 30 segundos não é citado", Deeds.Near(dir, t.AddMinutes(5), false) == "");
                File.AppendAllText(Path.Combine(dir, Trail.File_), "2026-05-20 22:00:00\tinicio\t\r\n2026-05-20 22:10:00\tfim\tcorte\r\n2026-05-20 22:14:00\tinicio\t\r\n"); File.AppendAllText(Deeds.Card, "2026-05-20 22:10:40\tfez\tcurva\r\n2026-05-20 22:14:05\tfez\tlimite 1500\r\n"); near = Deeds.Near(dir, t.AddMinutes(73), true); Check("tela azul: conta o que foi feito até parar, e não depois de voltar: " + near, near.Contains("curva de voltagem da placa às 22:10:40") && !near.Contains("1500")); Check("queda sem o programa aberto não inventa", Deeds.Near(dir, t.AddDays(3), true) == "");
                { Suspect.Find(Trail.Read(dir), t.AddDays(1), new List<Failure>()); Trail.Home = dir; Trail.Begin(DateTime.Now); Trail.Did("modo 2"); Trail.End(DateTime.Now); Trail.Did("modo 0"); List<string> l = Trail.Read(dir); Check("o que é feito ao fechar também fica escrito", l[l.Count - 1].EndsWith("\tfez\tmodo 0") && l[l.Count - 2].EndsWith("\tfim\tnormal")); }
            }
            finally { Presence_.Crowd = delegate { return false; }; Handover.PathOf = path; Handover.Game = open; Trail.Home = home; Deeds.Card = card; Wipe(dir); }
        }
    }
}
