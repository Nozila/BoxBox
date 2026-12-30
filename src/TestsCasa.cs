using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// The house again: what protects it, what is recorded, the scenes. Every device is invented, in this computer.
        static void Homestead_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<bool> home = Doorman.Home_; Func<string, byte[], string> judge = Sentry.Judge; try { Lan.Look(dir); Thinker.Look(dir); Hostile_(); Latches_(); } finally { Lan.Look(null); Thinker.Look(null); Doorman.Home_ = home; Sentry.Judge = judge; forget = false; Smart.Port = ""; Telly.Plain = false; Yard.Fresh("127.0.0.1"); Wipe(dir); }
        }
        static string Disk_() { string all = ""; foreach (string f in Directory.GetFiles(Lan.Folder)) all += Encoding.UTF8.GetString(File.ReadAllBytes(f)); return all; }
        static bool CamThrows_(Action a) { try { a(); return false; } catch (CamTrouble) { return true; } }
        /// Devices that mean harm, or that are only broken.
        static void Hostile_()
        {
            const string hidden = "Digest realm=\"a\", nonce=\"b\"", bare = "Basic realm=\"a\""; Yard.Fresh("192.168.0.4"); Uri web = new Uri("http://192.168.0.4/foto"), other = new Uri("http://192.168.0.4:8080/foto"); bool first = Yard.Prove(web, bare, "ana", "x", "GET", "/foto").StartsWith("Basic "); Yard.Prove(web, hidden, "ana", "x", "GET", "/foto"); Check("porta que já aceitou a senha escondida nunca mais a recebe aberta", first && Yard.Prove(web, bare, "ana", "x", "GET", "/foto") == null && Yard.Prove(other, bare, "ana", "x", "GET", "/foto") != null && Yard.Shies("192.168.0.4") == "80"); Yard.Fresh("192.168.0.4"); Yard.Shy_("192.168.0.4", "554"); Check("e isso volta do disco com a câmera, até a pessoa digitar a senha de novo", Yard.Prove(new Uri("rtsp://192.168.0.4/a"), bare, "ana", "x", "PLAY", "rtsp://192.168.0.4/a") == null); Yard.Fresh("192.168.0.4"); Check("senha nova começa do zero", Yard.Shies("192.168.0.4") == null && Yard.Prove(web, bare, "ana", "x", "GET", "/foto") != null);
            using (Toy t = new Toy(delegate(Stream s) { Toy.Head(s); byte[] h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: image/jpeg\r\nConnection: close\r\n\r\n"), junk = new byte[65536]; s.Write(h, 0, h.Length); while (true) s.Write(junk, 0, junk.Length); })) { int got = 0; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); Peek.Watch(new Uri("http://127.0.0.1:" + t.Port + "/"), null, null, delegate { return false; }, delegate { got++; }); Check("foto que nunca acaba é largada (" + w.ElapsedMilliseconds + " ms)", got == 0 && w.ElapsedMilliseconds < 25000); }
            byte[] blank = new byte[4000]; for (int i = 0; i < blank.Length; i++) blank[i] = 10; Check("linhas vazias sem fim não prendem o programa", CamThrows_(delegate { Peek.Parts(new MemoryStream(blank), delegate { return false; }, delegate { }); }));
            using (Toy t = new Toy(delegate(Stream s) { while (Toy.Head(s) != null) { } })) { bool leave = false; Thread k = new Thread(delegate() { try { Rtsp.Play(new Uri("rtsp://127.0.0.1:" + t.Port + "/a"), null, null, delegate { return leave; }, delegate { }); } catch (Exception) { } }); k.IsBackground = true; k.Start(); Soon_(delegate { return t.Calls > 0; }); Thread.Sleep(100); leave = true; Check("câmera muda não segura quem já foi embora", k.Join(5000)); }
            Cam c = new Cam { Id = "0d0d0d0d", Name = "Portão", Ip = "127.0.0.1", Stream = "rtsp://127.0.0.1:554/user=ana_password=segredo77_channel=1_stream=1.sdp", Big = "rtsp://127.0.0.1:554/grande" }; string real = c.Stream; Check("endereço que leva a senha dentro vai para o arquivo cifrado", Cams.Put(c, "ana", "outra-senha") && Cams.Now.Find(c.Id).Stream == Cams.Veiled && !Disk_().Contains("segredo77") && Cams.Whole(Cams.Now.Find(c.Id)).Stream == real && Cams.Whole(Cams.Now.Find(c.Id)).Big == c.Big && Cams.Secret(c.Id)[1] == "outra-senha"); Cams.Drop(c.Id); Check("e some com ela", Cams.Whole(c).Stream == null && !Thinker.Has(Cams.Slot));
            Cam old = new Cam { Id = "0e0e0e0e", Name = "Quintal", Ip = "127.0.0.1", Shot = "http://127.0.0.1/foto.jpg?usr=ana&pwd=segredo88" }; Cams.Edit(delegate(Cams x) { x.All.Add(old); }); bool was = Disk_().Contains("segredo88"); Cams.Tidy(old); Check("câmera guardada antes disso é arrumada sozinha", was && !Disk_().Contains("segredo88") && Cams.Whole(Cams.Now.Find(old.Id)).Shot.EndsWith("segredo88")); Cams.Drop(old.Id);
            string asked = ""; using (Toy t = Toy.Web(delegate(string q) { lock (blank) asked += q; return q.Contains("GetSystemDateAndTime") ? Ok_("<a><UTCDateTime><Time><Hour>3</Hour><Minute>4</Minute><Second>5</Second></Time><Date><Year>2020</Year><Month>1</Month><Day>2</Day></Date></UTCDateTime></a>") : q.Contains("GetPresets") ? Ok_("<a><Preset token='1'><Name>Rua &lt;b&gt;</Name></Preset><Preset token='2'/><Preset/></a>") : Ok_("<a/>"); }))
            {
                string at = "http://127.0.0.1:" + t.Port + "/onvif"; Onvif o = new Onvif(at, "127.0.0.1", "ana", "certa", at); o.Go("p", .5, 0, 0); string turn = asked; asked = ""; o.Go("p", 0, 0, .5); Check("girar pede só o giro, e aproximar só o zoom", turn.Contains("PanTilt x=\"0.5\"") && !turn.Contains("<t:Zoom") && asked.Contains("<t:Zoom x=\"0.5\"") && !asked.Contains("PanTilt")); Check("a senha é provada na hora da câmera, que costuma estar errada", Regex.IsMatch(turn, "<u:Created[^>]*>2020-01-")); List<string[]> l = o.Spots("p"); Check("posições guardadas na câmera", l.Count == 2 && l[0][0] == "1" && !l[0][1].Contains("<") && l[1][1] == "2");
            }
            Thing gate = new Thing { Id = "s", Ip = "127.0.0.1", Name = "Portão da garagem" }; gate.Doors["shelly"] = "2"; Thing lamp = new Thing { Id = "l", Ip = "127.0.0.1", Name = "Luz do portão" }; lamp.Doors["shelly"] = "2"; Check("relé que abre portão fica de fora, luz do portão não", Throws_(delegate { Smart.Set(gate, "switch:0", true, -1); }) && !Smart.Guards(lamp) && Smart.Guards(gate)); Telly.Plain = true; int v;
            using (Toy t = new Toy(delegate(Stream s) { for (int n = 0; n < 3; n++) { byte[] h = new byte[4]; if (s.Read(h, 0, 4) < 4) return; byte[] b = new byte[h[2] << 8 | h[3]]; int have = 0; while (have < b.Length) have += s.Read(b, have, b.Length - have); if (Telly.CastText(b).Contains("GET_STATUS")) { byte[] a = Telly.CastPack("sender-0", "urn:x", "{\"type\":\"RECEIVER_STATUS\",\"status\":{\"volume\":{\"level\":\"muito\"}}}"); s.Write(a, 0, a.Length); } } })) { Thing cast = new Thing { Id = "c", Ip = "127.0.0.1", Kind = "speaker" }; cast.Doors["cast"] = t.Port.ToString(); Check("volume que não é número vira aviso, não erro do programa", Throws_(delegate { Telly.Do(cast, "volume", -1, out v); })); }
        }
        /// Doors with an hour to close: by the router, and by this program when the router forgets.
        static void Latches_()
        {
            List<string[]> gaps = new List<string[]>(); List<string> asked = new List<string>(); using (Toy t = Router_(gaps, "203.0.113.7", asked))
            {
                string at = "http://127.0.0.1:" + t.Port + "/rootDesc.xml"; Portal p = Portal.Find(at, "127.0.0.1"); forget = true; Check("também para este computador: roteador que ignora a hora não fica com a porta aberta", Shut_(delegate { p.Open(25565, "TCP", "192.168.0.10", 3600); }) && gaps.Count == 0 && Doorman.All.Count == 0); forget = false; p.Open(25565, "TCP", "192.168.0.10", 0); Check("sem hora só quando a pessoa escolhe", gaps.Count == 1 && Doorman.All.Count == 0); gaps.Clear();
                p.Open(25565, "TCP", "192.168.0.10", 3600); Check("a hora fica escrita", Doorman.All.Count == 1 && Doorman.All[0].To == "192.168.0.10"); Lan.Edit(delegate(Lan w) { w.All.Clear(); w.All.Add(new Thing { Id = "g", Ip = "127.0.0.1", Kind = "router", Here = true, Doors = new Dictionary<string, string> { { "igd", at } } }); }); bool here = false; Doorman.Home_ = delegate { return here; }; DateTime now = DateTime.Now; int calls = t.Calls; Check("antes da hora, ninguém é incomodado", Doorman.Round(now) == 0 && t.Calls == calls); Check("em outra casa, nada é pedido a ninguém", Doorman.Round(now.AddHours(2)) == 0 && t.Calls == calls && Doorman.All.Count == 1); here = true;
                gaps.Add(new string[] { "9000", "9000", "TCP", "192.168.0.10", "Outro programa", "0" }); Doorman.Note(9000, "TCP", "192.168.0.10", now.AddHours(-3)); Check("o programa caiu e o roteador esqueceu: ao voltar, a porta é fechada, e só a que era daqui", Doorman.Round(now.AddHours(2)) == 1 && gaps.Count == 1 && gaps[0][0] == "9000" && Doorman.All.Count == 0);
            }
        }
    }
}
