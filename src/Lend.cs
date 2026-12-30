using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// One file of the person, lent to one television while it plays. The television comes to get it here, over the network of the house; nothing goes through the internet.
    /// Only that file, only for that television, at an address drawn by lot that stops being worth anything when it ends.
    static class Lend
    {
        /// What televisions open without help, with the name each kind has on the wire.
        static readonly string[][] Kinds = { new string[] { "mp4", "video/mp4" }, new string[] { "m4v", "video/mp4" }, new string[] { "webm", "video/webm" }, new string[] { "mkv", "video/x-matroska" }, new string[] { "mov", "video/quicktime" }, new string[] { "avi", "video/x-msvideo" }, new string[] { "mp3", "audio/mpeg" }, new string[] { "m4a", "audio/mp4" }, new string[] { "aac", "audio/aac" }, new string[] { "flac", "audio/flac" }, new string[] { "wav", "audio/wav" }, new string[] { "ogg", "audio/ogg" }, new string[] { "jpg", "image/jpeg" }, new string[] { "jpeg", "image/jpeg" }, new string[] { "png", "image/png" }, new string[] { "gif", "image/gif" }, new string[] { "webp", "image/webp" } };
        internal static string Kind(string file) { string e = Path.GetExtension(file ?? "").TrimStart('.').ToLowerInvariant(); string[] k = Array.Find(Kinds, delegate(string[] x) { return x[0] == e; }); return k == null ? null : k[1]; }
        internal static string Filter { get { return Lang.T("Vídeo, música e foto") + "|" + string.Join(";", Array.ConvertAll(Kinds, delegate(string[] k) { return "*." + k[0]; })); } }
        internal static bool Can(Thing t) { return t != null && t.Here && (t.Door("cast") != null || t.Door("av") != null); }
        /// null when it can go; otherwise what to say.
        internal static string Bad(string file, Thing t)
        {
            if (!Can(t)) return Lang.T("Esse aparelho não aceita arquivo pela rede."); if (Kind(file) == null) return Lang.T("As TVs não abrem esse tipo de arquivo. Servem vídeo mp4, webm ou mkv, música e foto."); try { if (!File.Exists(file) || new FileInfo(file).Length == 0) return Lang.T("Esse arquivo não está mais aqui."); } catch (IOException) { return Lang.T("Esse arquivo não está mais aqui."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou abrir esse arquivo."); } return null;
        }
        /// The words of the question, the same ones on the page and in the conversation.
        internal static string Warn(string file, Thing t) { return Lang.T("Mandar “") + Path.GetFileName(file) + "” (" + Drawer.Size(new FileInfo(file).Length) + Lang.T(") para ") + t.Title + Lang.T(". A TV busca só esse arquivo neste computador, pela rede da casa, sem passar pela internet. Se o Windows perguntar se o Box Box pode receber conexões, aceite apenas em redes privadas."); }

        // ---- lending
        sealed class Loan : IDisposable
        {
            readonly TcpListener ear; readonly string file, kind; readonly IPAddress only; internal readonly string Address, Thing, Name; internal readonly ManualResetEvent Came = new ManualResetEvent(false); int inside; DateTime last = DateTime.UtcNow; readonly Timer watch; volatile bool over;
            public Loan(string file, Thing t, IPAddress mine)
            {
                this.file = file; kind = Kind(file); Thing = t.Id; Name = Path.GetFileName(file); only = IPAddress.Parse(t.Ip); if (!Yard.Home(mine) || !Yard.Home(only)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede.")); byte[] b = new byte[16]; using (System.Security.Cryptography.RandomNumberGenerator g = System.Security.Cryptography.RandomNumberGenerator.Create()) g.GetBytes(b); ear = new TcpListener(mine, 0); ear.ExclusiveAddressUse = true; ear.Start(8);
                Address = "http://" + mine + ":" + ((IPEndPoint)ear.LocalEndpoint).Port + "/" + BitConverter.ToString(b).Replace("-", "").ToLowerInvariant() + Path.GetExtension(file).ToLowerInvariant(); Thread r = new Thread(Run); r.IsBackground = true; r.Start(); watch = new Timer(delegate { if (Volatile.Read(ref inside) == 0 && (DateTime.UtcNow - last).TotalMinutes > Rest) Stop(this); }, null, 15000, 15000);
            }
            void Run() { try { while (!over) { TcpClient c = ear.AcceptTcpClient(); if (over || !((IPEndPoint)c.Client.RemoteEndPoint).Address.Equals(only) || Volatile.Read(ref inside) >= 6) { c.Close(); continue; } Interlocked.Increment(ref inside); ThreadPool.QueueUserWorkItem(delegate { try { using (c) { c.ReceiveTimeout = 10000; c.SendTimeout = 600000; /* a paused film keeps the line waiting */ Serve(c.GetStream()); } } catch (IOException) { } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { } finally { last = DateTime.UtcNow; Interlocked.Decrement(ref inside); } }); } } catch (SocketException) { } catch (InvalidOperationException) { } }
            void Serve(Stream s)
            {
                StringBuilder h = new StringBuilder(); while (!h.ToString().EndsWith("\r\n\r\n")) { int x = s.ReadByte(); if (x < 0 || h.Length > 8192) return; h.Append((char)x); } string q = h.ToString(); Match m = Regex.Match(q, @"^(GET|HEAD) (\S+) HTTP/1\.[01]\r\n"); if (!m.Success || m.Groups[2].Value != new Uri(Address).AbsolutePath) { Head(s, "404 Not Found", 0, ""); return; }
                using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long all = f.Length, from = 0, to = all - 1; Match r = Regex.Match(q, @"\r\nRange:\s*bytes=(\d*)-(\d*)\s*\r\n", RegexOptions.IgnoreCase); bool part = false; if (r.Success && (r.Groups[1].Length > 0 || r.Groups[2].Length > 0)) { long a, b; bool one = long.TryParse(r.Groups[1].Value, out a), two = long.TryParse(r.Groups[2].Value, out b); part = true; if (!one) { from = Math.Max(0, all - b); if (!two || b == 0) from = all; } else { from = a; if (two) to = Math.Min(to, b); } if (from > to || from >= all) { Head(s, "416 Range Not Satisfiable", 0, "Content-Range: bytes */" + all + "\r\n"); return; } }
                    Head(s, part ? "206 Partial Content" : "200 OK", to - from + 1, part ? "Content-Range: bytes " + from + "-" + to + "/" + all + "\r\n" : ""); Came.Set(); if (m.Groups[1].Value == "HEAD") return; f.Position = from; byte[] buf = new byte[65536]; long left = to - from + 1; while (left > 0 && !over) { int n = f.Read(buf, 0, (int)Math.Min(buf.Length, left)); if (n <= 0) return; s.Write(buf, 0, n); left -= n; last = DateTime.UtcNow; }
                }
            }
            void Head(Stream s, string code, long size, string more) { byte[] b = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + "\r\nContent-Type: " + kind + "\r\nContent-Length: " + size + "\r\nAccept-Ranges: bytes\r\nConnection: close\r\ntransferMode.dlna.org: " + (kind.StartsWith("image") ? "Interactive" : "Streaming") + "\r\ncontentFeatures.dlna.org: " + Features + "\r\n" + more + "\r\n"); s.Write(b, 0, b.Length); s.Flush(); }
            public void Dispose() { over = true; watch.Dispose(); ear.Stop(); }
        }
        const string Features = "DLNA.ORG_OP=01;DLNA.ORG_CI=0;DLNA.ORG_FLAGS=01700000000000000000000000000000"; internal static double Rest = 20; /* minutes without anybody asking for it */ internal static int Patience = 12000; static readonly object gate = new object(); static Loan now;
        internal static string Playing(string thing) { Loan l = now; return l != null && l.Thing == thing ? l.Name : null; } internal static string At { get { Loan l = now; return l == null ? null : l.Address; } }
        /// Nothing more leaves this computer.
        internal static void Stop() { Stop(null); }
        static void Stop(Loan only) { Loan l; lock (gate) { l = now; if (l == null || only != null && l != only) return; now = null; } l.Dispose(); }
        /// Replaced by the tests.
        internal static Func<IPAddress> Mine = delegate { Subnet n = HomeTalk.Net(); return n == null ? null : n.Mine; };
        /// After the yes. Gives back what to say, and only says it is playing when the television really came for the file.
        internal static string Go(string file, Thing t)
        {
            string bad = Bad(file, t); if (bad != null) throw new HomeTrouble(bad); IPAddress mine = Mine(); if (mine == null) throw new HomeTrouble(Lang.T("Não achei uma rede de casa: confira o cabo ou o Wi-Fi.")); Stop(); Loan l; try { l = new Loan(file, t, mine); } catch (SocketException) { throw new HomeTrouble(Lang.T("O Windows não deixou este computador servir o arquivo.")); } lock (gate) now = l;
            try { string title = Path.GetFileNameWithoutExtension(file); if (t.Door("cast") != null) Telly.CastFile(t, l.Address, Kind(file), title); else Telly.AvFile(t, l.Address, Kind(file), title, Sheet(l.Address, Kind(file), title, new FileInfo(file).Length)); }
            catch (Exception e) { Stop(l); if (e is IOException || e is SocketException || e is InvalidOperationException) throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); if (e is System.Security.Authentication.AuthenticationException) throw new HomeTrouble(Lang.T("O aparelho recusou a conversa.")); throw; }
            if (!l.Came.WaitOne(Patience)) { Stop(l); throw new HomeTrouble(Lang.T("A TV aceitou, mas não conseguiu buscar o arquivo. O mais comum é o Firewall do Windows: permita o Box Box em redes privadas e tente de novo.")); }
            return Lang.T("Mandei “") + l.Name + Lang.T("” para ") + t.Title + Lang.T(". O arquivo sai deste computador: deixe o Box Box aberto enquanto toca.");
        }
        /// The label a DLNA television wants to read before opening.
        internal static string Sheet(string address, string kind, string title, long size) { return "<DIDL-Lite xmlns=\"urn:schemas-upnp-org:metadata-1-0/DIDL-Lite/\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:upnp=\"urn:schemas-upnp-org:metadata-1-0/upnp/\"><item id=\"1\" parentID=\"0\" restricted=\"1\"><dc:title>" + Yard.Safe(title) + "</dc:title><upnp:class>object.item." + (kind.StartsWith("video") ? "videoItem" : kind.StartsWith("audio") ? "audioItem.musicTrack" : "imageItem.photo") + "</upnp:class><res size=\"" + size + "\" protocolInfo=\"http-get:*:" + kind + ":" + Features + "\">" + Yard.Safe(address) + "</res></item></DIDL-Lite>"; }

        // ---- the conversation
        /// To which television a sentence wants to send the file that came with it. null when it is about something else.
        internal static string Asks(string text)
        {
            string all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; Match m = Regex.Match(all, "^ (?:pode |por favor |box |please |can you )*(?:manda|mande|mandar|envia|envie|passa|passe|toca|toque|tocar|poe|coloca|coloque|bota|mostra|mostre|abre|abra|joga|roda|send|play|cast|show|put) (?:(?:esse|esta|este|essa|isso|isto|o|a|meu|minha|this|the|it|my) )?(?:(?:video|filme|arquivo|musica|audio|foto|imagem|clipe|movie|file|song|photo|picture|clip) )?(?:para|pra|pro|n[ao]|to|on) (?:o |a |the |my |minha |meu )*(.*?(?:tv|televisao|chromecast|caixa|speaker|tele)(?: .+?)?)(?: agora| ai| por favor| please| now)* $"); return m.Success ? m.Groups[1].Value : null;
        }
        /// files: what came with the sentence, or what came just before it. Only leaves the question.
        internal static Reply Came(string text, Diary d, Around a)
        {
            string who = Asks(text); if (who == null) return null; List<Thing> l = Lan.Now.All.FindAll(Can); if (l.Count == 0) { if (a.Files.Count == 0) return null; Reply none = new Reply(Lang.T("Não vi na rede nenhuma TV que aceite arquivo. Olhe a rede uma vez, em Rede de casa, com a TV ligada.")); none.Page = "net"; return none; }
            string file = a.Files.Count == 1 ? a.Files[0] : null; if (a.Files.Count > 1) return new Reply(Lang.T("Mande um arquivo por vez para a TV.")); if (file == null) { Line w = d.Talk.FindLast(delegate(Line x) { return x.With != null && x.With.Count == 1; }); if (w != null && Math.Abs((a.Now - Store.Time(w.Time)).TotalMinutes) <= 30) file = w.With[0]; } if (file == null) return Regex.IsMatch(Talk.Plain(text), @"\b(?:ess[ea]|est[ea]|this) (?:video|filme|arquivo|musica|foto|imagem|clipe|movie|file|song|photo|picture|clip)\b") ? new Reply(Lang.T("Qual arquivo? Anexe aqui na conversa e peça de novo.")) : null;
            if (a.Alone) return new Reply(Lang.T("Mandar arquivo para a TV precisa de um sim seu. Peça quando estiver aqui.")); string temp = Path.Combine(Path.GetTempPath(), "boxbox-anexos") + "\\"; if (file.StartsWith(temp, StringComparison.OrdinalIgnoreCase) && file.IndexOf('\\', temp.Length) > 0) return new Reply(Lang.T("Esse arquivo chegou pelo celular e eu não guardo cópia dele. Mande um que esteja neste computador."));
            Thing t = l.Count == 1 && Regex.IsMatch(who, "^(?:smart )?(?:tv|televisao|chromecast|caixa|speaker)$") ? l[0] : HomeTalk.Named(l, who, delegate(Thing x) { return x.Title; }); if (t == null) return new Reply(Lang.T("Para qual? Aceitam arquivo: ") + Talk.List(l.ConvertAll<string>(delegate(Thing x) { return x.Title; })) + "."); string bad = Bad(file, t); if (bad != null) return new Reply(bad);
            Wish k = new Wish(); k.Plug = HomeTalk.Id; k.Tool = "beam"; k.Data = Ai.Js().Serialize(Ai.Map("file", file, "id", t.Id, "ip", t.Ip)); k.Time = Store.Stamp(a.Now); d.Wish = k; d.Dirty = true; return new Reply(k.Ask = Warn(file, t) + Lang.T("\nPara fazer, diga “pode fazer”."));
        }
        internal static string Sure(object data) { try { Thing t = Lan.Now.Find(Ai.Get(data, "id") as string); if (t == null || t.Ip != Ai.Get(data, "ip") as string) return Lang.T("Esse aparelho mudou de endereço depois da pergunta. Peça de novo."); return Go(Ai.Get(data, "file") as string, t); } catch (HomeTrouble e) { return e.Message; } catch (UriFormatException) { return Lang.T("O aparelho não respondeu. Ele está ligado?"); } }
    }

    sealed partial class Ui
    {
        string beamFile, beamFor;
        /// Inside the row of a television: choose, read what is going to happen, and only then send.
        void Lend_(StackPanel to, Thing t)
        {
            if (!Lend.Can(t)) return; string on = example ? null : Lend.Playing(t.Id); if (on != null) { to.Children.Add(Note_(Lang.T("Mandando daqui: ") + on, null)); Button off = Act(Lang.T("Parar de mandar"), delegate { Thing_(t, delegate { Lend.Stop(); int v; try { if (Array.IndexOf(Telly.Can(t), "stop") >= 0) Telly.Do(t, "stop", -1, out v); } catch (HomeTrouble) { } /* the file is already closed here, whatever the television says */ return null; }); }); off.HorizontalAlignment = HorizontalAlignment.Left; off.Margin = new Thickness(0, 2, 0, 4); to.Children.Add(off); return; }
            if (beamFor == t.Id && beamFile != null) { string file = beamFile, bad = Lend.Bad(file, t); to.Children.Add(Note_(bad ?? Lend.Warn(file, t), bad == null ? null : "Hot")); Button no = Act(Lang.T("Cancelar"), delegate { beamFile = null; thingMark++; NetFill(); }); if (bad != null) { no.HorizontalAlignment = HorizontalAlignment.Left; to.Children.Add(no); return; } StackPanel two = Side(Act(Lang.T("Mandar para a TV"), delegate { beamFile = null; Thing_(t, delegate { return Lend.Go(file, t); }); }), no); two.Margin = new Thickness(0, 2, 0, 4); to.Children.Add(two); return; }
            Button pick = Act(thingBusy ? Lang.T("Um instante…") : Lang.T("Mandar um arquivo"), delegate { if (example || thingBusy) return; Microsoft.Win32.OpenFileDialog o = new Microsoft.Win32.OpenFileDialog(); o.Title = Lang.T("Escolher o que a TV vai tocar"); o.Filter = Lend.Filter; if (o.ShowDialog(Window) != true) return; beamFile = o.FileName; beamFor = t.Id; thingNote = null; thingMark++; NetFill(); }); pick.HorizontalAlignment = HorizontalAlignment.Left; pick.Margin = new Thickness(0, 6, 0, 0); pick.IsEnabled = !thingBusy; to.Children.Add(pick); to.Children.Add(Small(Lang.T("Um vídeo, uma música ou uma foto deste computador. Antes de ir, eu mostro o que vai.")));
        }
    }
}
