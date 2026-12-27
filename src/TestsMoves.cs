using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static byte[] Key_(int scan, int flags) { byte[] r = new byte[48]; r[0] = 1; BitConverter.GetBytes((ushort)scan).CopyTo(r, 24); BitConverter.GetBytes((ushort)flags).CopyTo(r, 26); return r; }
        static byte[] Mouse_(int buttons, int x, int y, int data) { byte[] r = new byte[48]; BitConverter.GetBytes((ushort)buttons).CopyTo(r, 28); BitConverter.GetBytes((short)data).CopyTo(r, 30); BitConverter.GetBytes(x).CopyTo(r, 36); BitConverter.GetBytes(y).CopyTo(r, 40); return r; }
        /// Actions taught in a game: the anti-cheat, what is kept, and that it stops. No key is ever sent from here.
        static void Moves_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                Func<string, string, string, string> game = delegate(string name, string exe, string mark) { string root = Path.Combine(dir, "common\\" + name), e = Path.Combine(root, exe); Directory.CreateDirectory(Path.GetDirectoryName(e)); File.WriteAllText(e, ""); if (mark != null) { string m = Path.Combine(root, mark); Directory.CreateDirectory(Path.GetDirectoryName(m)); File.WriteAllText(m, ""); } return e; };
                string free = game("Livre", @"bin\x64\livre.exe", null), eac = game("Um", @"bin\um.exe", @"EasyAntiCheat\a.dll"), be = game("Dois", "dois.exe", @"x\BattlEye\BEService_x64.exe"), ea = game("Tres", "tres.exe", "EAAntiCheat.GameServiceLauncher.exe"); Shield.Forget();
                Check("reconhece anti-cheat pela pasta do jogo inteiro", Shield.Of(eac, "Um").Name == "Easy Anti-Cheat" && Shield.Of(be, "Dois").Name == "BattlEye" && Shield.Of(ea, "Tres").Name == "EA Javelin"); Check("jogo sem anti-cheat é liberado", Shield.Of(free, "Livre").Name == null && Shield.Of(free, "Livre").Sure && Shield.Why(free, "Livre") == null); Check("sem conseguir conferir, não repete", Shield.Why(null, "X") != null && Shield.Why(Path.Combine(dir, @"common\sumiu\a.exe"), "X") != null); Check("jogo online conhecido é recusado mesmo sem arquivo à vista", Shield.Why(null, "Counter-Strike 2").Contains("VAC") && Shield.Why(free, "VALORANT") != null && Shield.Of(free, "Overwatch 2").Name != null);

                Taper r = new Taper(delegate { return true; }, delegate { return new int[] { 500, 250 }; }); r.Take(Key_(0x11, 0), 0); r.Take(Key_(0x11, 0), 30); r.Take(Key_(0x11, 0), 60); r.Take(Mouse_(0, 3, -2, 0), 100); r.Take(Mouse_(0, 4, 0, 0), 103); r.Take(Key_(0x11, 1), 900); r.Take(Mouse_(1, 0, 0, 0), 1000); r.Take(Mouse_(2, 0, 0, 0), 1080); r.Take(Mouse_(0x400, 0, 0, -120), 1200); r.Take(Key_(0x48, 2), 1300); r.Take(Key_(0x5B, 2), 1400); byte[] ours = Key_(0x1E, 0); BitConverter.GetBytes(Takeover.Stamp).CopyTo(ours, 36); r.Take(ours, 1450); r.Take(Key_(0x1D, 0), 1500); r.Take(Key_(0x2A, 0), 1520); r.Take(Key_(0x39, 0), 1560);
                List<Beat> l = r.Result(new int[] { 0x1D, 0x2A, 0x39 }); string all = string.Join(" ", l.ConvertAll<string>(delegate(Beat b) { return b.Kind + ":" + b.A; }).ToArray()); Check("grava teclas, movimento e cliques, sem repetição, sem a tecla Windows e sem o atalho (" + all + ")", all == "0:17 2:7 1:17 6:500 3:0 4:0 5:-120 0:328 1:328"); Check("segurar uma tecla mantém o tempo", l[2].At - l[0].At == 900);
                List<Beat> held = Plays.Trim(new List<Beat> { new Beat(0, Beat.Down, 0x2A, 0), new Beat(5000, Beat.Down, 0x11, 0) }, new int[0]); Check("o que ficou apertado é solto no fim", held.Count == 4 && held[2].Kind == Beat.Up && held[3].Kind == Beat.Up);

                Tape t = new Tape(); t.Name = "farmar madeira"; t.Key = "livre"; t.Game = "Livre"; t.Beats = l; int n; Check("entende quantas vezes", Plays.Asked("repete farmar madeira 20 vezes", out n) == "farmar madeira" && n == 20 && Plays.Asked("farmar madeira sem parar", out n) == "farmar madeira" && n == 0 && Plays.Asked("Box Box, faz farmar madeira três vezes", out n) == "farmar madeira" && n == 3 && Plays.Asked("farmar madeira 9999 vezes", out n) != null && n == Plays.Times);
                Plays.Edit(dir, delegate(Plays m) { m.List.Add(t); m.List.Add(new Tape { Name = "quebrada", Key = "x", Raw = new List<int> { 5, 1 } }); m.Agreed["livre"] = "2026-12-26 10:00:00"; }); Plays back = Plays.Read(dir); Check("guarda e lê de volta, sem o que veio estragado", back.List.Count == 1 && back.List[0].Beats.Count == l.Count && back.Agreed.ContainsKey("livre")); string was = Past.Folder; Past.Folder = dir;
                try { Around a = new Around(); Reply no = Brain.Answer("farmar madeira 5 vezes", new Diary(), a); Check("sem o jogo aberto, pede para abrir", no.Act == null && no.Text.Contains("Livre")); a.Stats.Game = "livre.exe"; a.Stats.Key = "livre"; Check("com o jogo aberto, manda repetir", Brain.Answer("farmar madeira 5 vezes", new Diary(), a).Act != null); Check("outra frase não vira jogada", Plays.Known("quanto custa a madeira", "livre") == null); } finally { Past.Folder = was; }

                Tape quick = new Tape(); quick.Beats = new List<Beat> { new Beat(0, Beat.Down, 0x11, 0), new Beat(20, Beat.Move, 5, 0), new Beat(60, Beat.Up, 0x11, 0) }; List<Beat> sent = new List<Beat>(); int done; Player p = new Player(quick, 2, delegate { return true; }, delegate { return false; }); p.Send = delegate(Beat b) { sent.Add(b); }; Check("repete o número de vezes pedido", p.Run(out done) == "done" && done == 2 && sent.Count == 6);
                Tape slow = new Tape(); slow.Beats = new List<Beat> { new Beat(0, Beat.Down, 0x11, 0), new Beat(0, Beat.Press, 0, 0), new Beat(9000, Beat.Up, 0x11, 0) }; foreach (string how in new string[] { "stop", "touch", "left" }) { sent.Clear(); bool now = false; string h = how; p = new Player(slow, 0, delegate { return !(now && h == "left"); }, delegate { return now && h == "touch"; }); p.Send = delegate(Beat b) { sent.Add(b); }; Player q = p; Timer bell = new Timer(delegate { now = true; if (h == "stop") q.Stop(); }, null, 120, -1); Stopwatch w = Stopwatch.StartNew(); string why = p.Run(out done); bell.Dispose(); Check("para na hora e solta tudo: " + how + " (" + w.ElapsedMilliseconds + " ms)", why == how && w.ElapsedMilliseconds < 600 && sent.Count == 4 && sent[2].Kind == Beat.Up && sent[3].Kind == Beat.Loose); }
            }
            finally { Shield.Forget(); Wipe(dir); }
        }
    }
}
