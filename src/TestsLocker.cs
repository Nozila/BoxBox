using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Uia;

namespace BoxBox
{
    static partial class Tests
    {
        /// Somebody who answers in a pipe of this computer. say: what goes back, byte by byte; null: silence.
        static string Answerer_(Func<byte[], byte[]> say, List<byte[]> heard, out string owner, out Thread run)
        {
            string name = "BoxBox.Teste.Cofre." + Guid.NewGuid(); NamedPipeServerStream p = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None); owner = p.GetAccessControl().GetOwner(typeof(SecurityIdentifier)).Value;
            run = new Thread(delegate() { try { using (p) { p.WaitForConnection(); for (; ; ) { byte[] size = new byte[4]; if (!Whole_(p, size)) return; byte[] b = new byte[BitConverter.ToInt32(size, 0)]; if (!Whole_(p, b)) return; lock (heard) heard.Add(b); byte[] back = say(b); if (back == null) { Thread.Sleep(1500); return; } p.Write(back, 0, back.Length); p.Flush(); } } } catch (IOException) { } catch (ObjectDisposedException) { } });
            run.IsBackground = true; run.Start(); return name;
        }
        static bool Whole_(Stream s, byte[] b) { for (int at = 0; at < b.Length; ) { int n = s.Read(b, at, b.Length - at); if (n <= 0) return false; at += n; } return true; }
        static byte[] Sized_(byte[] b) { byte[] o = new byte[b.Length + 4]; Buffer.BlockCopy(BitConverter.GetBytes(b.Length), 0, o, 0, 4); Buffer.BlockCopy(b, 0, o, 4, b.Length); return o; }

        /// The side of the program that talks with who keeps the accounts, and what is looked at before filling. With the real one it is LockerReal_.
        static void Locker_()
        {
            Missive s = new Missive("juntar", "pessoa").Put(Missive.Name, "Horta da Ana, é").Put(Missive.Site, "a").Put(Missive.Site, "b").Put(Missive.Notes, ""); byte[] b = s.Pack(); Missive r = Missive.Read(b); Check("cofre: a mensagem volta igual", r != null && r.Text(Missive.Name) == "Horta da Ana, é" && r.All(Missive.Site).Count == 2 && r.Get(Missive.Notes).Length == 0 && r.Get(Missive.Key) == null && b[0] == 1 && b[1] == 6);
            int odd = 0; for (int i = 1; i < b.Length; i++) { byte[] cut = new byte[i]; Buffer.BlockCopy(b, 0, cut, 0, i); Missive q = Missive.Read(cut); if (q != null && q.Get(Missive.Notes) != null) odd++; } Check("cofre: mensagem cortada ou com tamanho mentiroso não é lida", odd == 0 && Missive.Read(new byte[] { 1, 255, 255, 255, 255, 0 }) == null && Missive.Read(new byte[] { 1, 255, 255, 255, 127, 0 }) == null);
            byte[] inside = r.Get(Missive.Name); r.Dispose(); Check("cofre: o que estava na mensagem é apagado", Array.TrueForAll(inside, delegate(byte x) { return x == 0; }) && r.Get(Missive.Name) == null);

            string why, owner; Thread run; List<byte[]> heard = new List<byte[]>(); Check("cofre: desligado de fábrica", !Locker.On && Locker.Enter(out why) == null && why == "desligado"); Stopwatch t = Stopwatch.StartNew(); Check("cofre: sem ninguém atendendo, desiste logo", Locker.Enter("BoxBox.Teste.Nada." + Guid.NewGuid(), Locker.Windows, 300, out why) == null && why == "ausente" && t.ElapsedMilliseconds < 3000);
            Func<byte[], byte[]> ok = delegate { return Sized_(new Missive().Put(Missive.Word, "ok").Pack()); }; string name = Answerer_(ok, heard, out owner, out run); Check("cofre: outro programa atendendo no lugar do Windows é recusado antes de ouvir qualquer coisa", Locker.Enter(name, Locker.Windows, 2000, out why) == null && why == "outro" && run.Join(3000) && heard.Count == 0);
            name = Answerer_(ok, heard, out owner, out run); using (Locker l = Locker.Enter(name, owner, 2000, out why)) { bool made, open; Check("cofre: conversa com quem é o certo, mais de uma vez", l != null && l.Do(new Missive("estado", "ia")) == "ok" && l.State(out made, out open) == "ok" && !made && !open && heard.Count == 2 && Missive.Read(heard[0]).Text(Missive.Who) == "ia"); }
            foreach (KeyValuePair<string, byte[]> bad in new Dictionary<string, byte[]> { { "grande", new byte[] { 255, 255, 255, 127 } }, { "pedido", Sized_(new byte[] { 1, 9, 0, 0, 0, 65 }) } }) { byte[] say = bad.Value; name = Answerer_(delegate { return say; }, heard, out owner, out run); using (Locker l = Locker.Enter(name, owner, 2000, out why)) Check("cofre: resposta que mente (" + bad.Key + ") encerra a conversa", l != null && l.Do(new Missive("estado", "ia")) == bad.Key && l.Do(new Missive("estado", "ia")) == "rede"); }
            name = Answerer_(delegate { return null; }, heard, out owner, out run); using (Locker l = Locker.Enter(name, owner, 2000, out why)) { t = Stopwatch.StartNew(); Check("cofre: quem não responde não prende o programa", l != null && l.Do(new Missive("estado", "ia"), 300) == "rede" && t.ElapsedMilliseconds < 1400); }

            // where the keyboard is
            Func<Stand> make = delegate { Stand x = new Stand { File = @"C:\x\msedge.exe", Signer = "Microsoft Corporation", Top = "https://fotos.example.com/", Field = "42.7", Hidden = true, Window = (IntPtr)5, Area = new Rectangle(1, 2, 3, 4) }; x.Frames.Add("https://fotos.example.com/"); return x; };
            Action<Stand>[] moves = { delegate(Stand x) { x.Top = "https://example.org/"; }, delegate(Stand x) { x.Frames[0] = "https://example.org/"; }, delegate(Stand x) { x.Frames.Add("https://fotos.example.com/"); }, delegate(Stand x) { x.Field = "42.8"; }, delegate(Stand x) { x.Hidden = false; }, delegate(Stand x) { x.Window = (IntPtr)6; }, delegate(Stand x) { x.File = @"C:\y\msedge.exe"; }, delegate(Stand x) { x.Signer = ""; } };
            int same = 0; foreach (Action<Stand> m in moves) { Stand x = make(); m(x); if (Doorstep.Same(make(), x)) same++; } Stand far = make(); far.Area = new Rectangle(1, 90, 3, 4); Check("cofre: qualquer mudança de página, quadro, campo ou programa para no meio; rolar a página não", same == 0 && Doorstep.Same(make(), far) && !Doorstep.Same(null, make()));
            string mine = System.Reflection.Assembly.GetExecutingAssembly().Location, edge = Edge_(); Check("cofre: programa sem assinatura não tem dono (" + Doorstep.Signer(mine) + ")", Doorstep.Signer(mine) == "" && Doorstep.Signer(@"C:\nao\existe.exe") == ""); if (edge != null) Check("cofre: o navegador é reconhecido por quem o assinou", Doorstep.Signer(edge) == "Microsoft Corporation");

            // the picture
            Func<object, Rectangle?> find = Shroud.Find; Func<IntPtr, bool> lives = Shroud.Lives; Func<IntPtr, Point> corner = Shroud.Corner; Func<int> clock = Shroud.Clock; try
            {
                Rectangle? now = new Rectangle(140, 70, 40, 10); int tick = 1000; bool mute = false, alive = true; Shroud.Lives = delegate { return alive; }; Shroud.Corner = delegate { return new Point(100, 50); }; Shroud.Clock = delegate { return tick; }; Shroud.Find = delegate { if (mute) throw new TimeoutException(); return now; };
                Func<Bitmap> draw = delegate { Bitmap x = new Bitmap(200, 100, PixelFormat.Format24bppRgb); using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(x)) g.Clear(Color.White); return x; }; IntPtr w = (IntPtr)5;
                Func<IntPtr, int, int, string> at = delegate(IntPtr h, int x, int y) { using (Bitmap p = Shroud.Over(h, new Point(100, 50), draw)) return p == null ? "nada" : p.GetPixel(x, y).R == 255 ? "claro" : "coberto"; };
                Shroud.Clear(); Check("cobrir: sem campo a cobrir a foto fica como é", at(w, 50, 25) == "claro"); Stand f = make(); f.Window = w; f.Area = now.Value; Shroud.Put(f); Shroud.Put(f); Check("cobrir: o campo some e o resto fica", Shroud.Count == 1 && at(w, 50, 25) == "coberto" && at(w, 36, 16) == "coberto" && at(w, 33, 25) == "claro" && at(w, 50, 38) == "claro" && at(IntPtr.Zero, 50, 25) == "coberto"); Check("cobrir: outra janela não é tocada", at((IntPtr)6, 50, 25) == "claro");
                now = new Rectangle(240, 70, 40, 10); Check("cobrir: a página rolou, a cobertura vai junto", at(w, 150, 25) == "coberto" && at(w, 50, 25) == "claro"); using (Bitmap p = Shroud.Over(w, Point.Empty, delegate { now = new Rectangle(140, 70, 40, 10); return draw(); })) Check("cobrir: rolando durante a foto, cobre os dois lugares", p.GetPixel(150, 25).R != 255 && p.GetPixel(50, 25).R != 255);
                mute = true; Check("cobrir: se não dá para saber onde está, não há foto", at(w, 50, 25) == "nada" && at((IntPtr)6, 50, 25) == "claro"); mute = false; Check("cobrir: o que está no campo também não é lido em palavras", Shroud.Hides(new Rectangle(142, 71, 9, 8), null) && Shroud.Hides(new Rectangle(0, 0, 5, 5), delegate { return "42.7"; }) && !Shroud.Hides(new Rectangle(0, 0, 5, 5), delegate { return "42.9"; }) && !Shroud.Hides(new Rectangle(0, 0, 1000, 1000), null));
                now = null; bool still = at(w, 50, 25) == "coberto"; tick += Shroud.Stay; still &= at(w, 50, 25) == "coberto"; tick++; Check("cobrir: a página refez o campo, o lugar fica coberto por dois minutos", still && at(w, 50, 25) == "claro" && Shroud.Count == 0); now = f.Area; Shroud.Put(f); alive = false; Check("cobrir: a janela fechou, nada mais a cobrir", at(w, 50, 25) == "claro" && Shroud.Count == 0);
            }
            finally { Shroud.Clear(); Shroud.Find = find; Shroud.Lives = lives; Shroud.Corner = corner; Shroud.Clock = clock; }
        }
        static string Edge_() { foreach (string v in new string[] { "ProgramFiles(x86)", "ProgramFiles" }) { string f = Path.Combine(Environment.GetEnvironmentVariable(v) ?? "", @"Microsoft\Edge\Application\msedge.exe"); if (File.Exists(f)) return f; } return null; }

        // ---- with the real one, only in a machine of GitHub (nucleo/cofre/prova/maquina.ps1)
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string title); [StructLayout(LayoutKind.Sequential)] struct Corners_4 { public int L, T, R, B; } [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Corners_4 b);
        /// The half of a key that everybody may see, as Windows Hello gives it: a list of two numbers.
        static byte[] Pkcs1_(RSAParameters k)
        {
            Func<byte, byte[], byte[]> piece = delegate(byte kind, byte[] v) { List<byte> o = new List<byte>(); o.Add(kind); if (v.Length > 255) { o.Add(0x82); o.Add((byte)(v.Length >> 8)); } else if (v.Length > 127) o.Add(0x81); o.Add((byte)v.Length); o.AddRange(v); return o.ToArray(); };
            Func<byte[], byte[]> number = delegate(byte[] v) { List<byte> o = new List<byte>(v); if (v[0] > 127) o.Insert(0, 0); return piece(2, o.ToArray()); }; List<byte> two = new List<byte>(number(k.Modulus)); two.AddRange(number(k.Exponent)); return piece(0x30, two.ToArray());
        }
        static void LockerReal_()
        {
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") { Check("só nas máquinas do GitHub", false); return; } const string word = "SENHA-inventada-4Tz"; string why, alias; Locker l = Locker.Enter(Locker.Pipe, Locker.Windows, 5000, out why); Check("ligado: o cofre atende e é o Windows (" + why + ")", l != null); if (l == null) return; using (l)
            {
                bool made, open; l.State(out made, out open); Check("ligado: ainda não existe", !made && !open); byte[] paper; using (Missive s = l.Ask(new Missive("criar", Locker.Person), 20000)) { paper = (byte[])(s.Get(Missive.Paper) ?? new byte[0]).Clone(); Check("ligado: criado, com o código do papel (" + s.Text(Missive.Word) + ")", s.Text(Missive.Word) == "ok" && s.Text(Missive.Paper).Length == 44); } l.State(out made, out open); Check("ligado: existe e está aberto", made && open);
                // A key of the test in the place of Windows Hello, that needs a person.
                using (RSACryptoServiceProvider key = new RSACryptoServiceProvider(2048), other = new RSACryptoServiceProvider(2048))
                {
                    key.PersistKeyInCsp = other.PersistKeyInCsp = false; Func<byte[], byte[]> sign = delegate(byte[] q) { return key.SignData(q, "SHA256"); }; byte[] half = Pkcs1_(key.ExportParameters(false)); string first_ = l.Do(new Missive("confirmar-com", Locker.Person).Put(Missive.Known, new Missive().Put(1, half).Pack())), wrong = l.Enroll(half, Encoding.ASCII.GetBytes("AAAA-AAAA")), right = l.Enroll(half, paper); Array.Clear(paper, 0, paper.Length); Check("ligado: a chave de quem confirma só entra com o papel (" + first_ + ", " + wrong + ", " + right + ")", first_ == "sem-confirmar" && wrong == "sem-confirmar" && right == "ok");
                    using (Missive s = l.Ask(new Missive("juntar", Locker.Person).Put(Missive.Name, "Fotos da Ana").Put(Missive.User, "ana@example.com").Put(Missive.Site, "fotos.example.com").Put(Missive.Password, word).Put(Missive.Otp, "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"), 10000)) { alias = s.Text(Missive.Alias); Check("ligado: conta guardada (" + s.Text(Missive.Word) + ")", s.Text(Missive.Word) == "ok" && alias.StartsWith("conta-")); }
                    List<Locker.Account> seen = new List<Locker.Account>(); Check("ligado: a IA vê o nome e o lugar, e não o usuário", l.List(Locker.Ai, seen) == "ok" && seen.Count == 1 && seen[0].Alias == alias && seen[0].Name == "Fotos da Ana" && seen[0].Places.Contains("fotos.example.com") && seen[0].Has.Contains("senha") && !seen[0].Has.Contains("ana@example.com"));
                    byte[] v; string r = l.Show(alias, Locker.APassword, sign, out v); Check("ligado: com a assinatura, a senha aparece (" + r + ")", r == "ok" && v != null && Encoding.UTF8.GetString(v) == word); r = l.Show(alias, Locker.APassword, delegate(byte[] q) { return other.SignData(q, "SHA256"); }, out v); Check("ligado: com a assinatura de outro, não (" + r + ")", r == "sem-confirmar" && v == null); Check("ligado: quem desiste não vê", l.Show(alias, Locker.APassword, delegate { return null; }, out v) == "sem-confirmar" && v == null);
                    string code; int good, left; Check("ligado: sem um sim, o código não aparece", l.Code(alias, out code, out good, out left) == "sem-confirmar" && code == null); r = l.Show(alias, Locker.ACode, sign, out v); string first = l.Code(alias, out code, out good, out left); Check("ligado: um sim e o código segue à vista por cinco minutos (" + r + ", " + first + ", " + left + " s)", r == "ok" && first == "ok" && Regex.IsMatch(code, "^[0-9]{6}$") && good >= 1 && good <= 30 && left > 280 && left <= 300);
                    Check("ligado: quem fecha antes, fechou", l.Hide(alias) == "ok" && l.Code(alias, out code, out good, out left) == "sem-confirmar"); l.Show(alias, Locker.ACode, sign, out v); Check("ligado: trancar também fecha", l.Do(new Missive("trancar", Locker.Person)) == "ok" && l.Code(alias, out code, out good, out left) == "trancado" && l.Do(new Missive("abrir", Locker.Person)) == "ok" && l.Code(alias, out code, out good, out left) == "sem-confirmar");
                }
                Browser_(l, alias);
            }
        }
        /// A real browser, with pages of this computer that answer as example.com. Nothing goes to the internet.
        static void Browser_(Locker l, string alias)
        {
            X509Certificate2 cert = null; X509Store store = new X509Store(StoreName.My, StoreLocation.CurrentUser); store.Open(OpenFlags.ReadOnly); foreach (X509Certificate2 c in store.Certificates) if (c.FriendlyName == "boxbox-prova") cert = c; store.Close(); string edge = Edge_(); Check("navegador: tem o que precisa", cert != null && edge != null); if (cert == null || edge == null) return;
            const string fields = "<body style='background:#fff;margin:40px'><p><input aria-label='Usuario'></p><p><input type=password aria-label='Senha'></p><p><input aria-label='Codigo' value='287082' style='font:40px Arial;color:#000;width:300px'></p>";
            Dictionary<string, string> pages = new Dictionary<string, string> { { "/certa", "<title>Prova certa</title>" + fields }, { "/dentro", "<title>Prova dentro</title><body style='background:#fff'><iframe width=600 height=400 src='https://fotos.example.com/certa'></iframe>" }, { "/anuncio", "<title>Prova anuncio</title><body style='background:#fff'><iframe width=600 height=400 src='https://example.org/certa'></iframe>" }, { "/mente", "<title>Prova mente</title><body style='background:#fff'><div role=document aria-label='https://fotos.example.com/' aria-valuetext='https://fotos.example.com/'>" + fields.Substring(fields.IndexOf("<p>")) + "</div>" } };
            pages["/igual"] = "<title>Prova igual</title><body style='background:#fff'><iframe width=600 height=400 src='https://fotos.example.com/certa'></iframe>"; pages["/branco"] = "<title>Prova branco</title><body style='background:#fff'><iframe id=q width=600 height=400 src='about:blank'></iframe><script>q.contentDocument.write(\"" + fields + "\")</script>";
            TcpListener door = new TcpListener(IPAddress.Loopback, 0); door.Start(); int port = ((IPEndPoint)door.LocalEndpoint).Port; Thread serve = new Thread(delegate() { try { for (; ; ) { TcpClient k = door.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(delegate { Serve_(k, cert, pages); }); } } catch (SocketException) { } catch (InvalidOperationException) { } }); serve.IsBackground = true; serve.Start(); string room = Folder_(); try
            {
                foreach (string[] c in new string[][] { new string[] { "https://fotos.example.com/certa", "Prova certa", "ok" }, new string[] { "https://fotos.example.com/igual", "Prova igual", "ok" }, new string[] { "https://fotos.example.com/branco", "Prova branco", "sem-lugar" }, new string[] { "https://example.org/dentro", "Prova dentro", "lugar-novo" }, new string[] { "https://fotos.example.com/anuncio", "Prova anuncio", "lugar-novo" }, new string[] { "https://example.org/mente", "Prova mente", "lugar-novo sem-lugar" } })
                {
                    IntPtr h = IntPtr.Zero; using (Process p = Process.Start(edge, "--no-first-run --no-default-browser-check --disable-sync --force-renderer-accessibility --ignore-certificate-errors --window-size=900,700 \"--host-resolver-rules=MAP * 127.0.0.1:" + port + "\" \"--user-data-dir=" + Path.Combine(room, c[1].Replace(" ", "")) + "\" --app=" + c[0])) try
                    {
                        Stopwatch t = Stopwatch.StartNew(); while (h == IntPtr.Zero && t.ElapsedMilliseconds < 40000) { h = FindWindow(null, c[1]); Thread.Sleep(200); } Stand s = null; if (h != IntPtr.Zero) for (int i = 0; i < 40 && (s == null || s.Top == null || !s.Hidden); i++) { Hands.Front(h); Focus_(h, "Senha"); Thread.Sleep(300); s = Doorstep.Look(); }
                        Check("navegador, " + c[1] + ": a página e os quadros são lidos (" + (h == IntPtr.Zero ? "sem janela" : s == null ? "sem campo" : s.Signer + " " + s.Top + " [" + string.Join(" ", s.Frames.ToArray()) + "] " + s.Hidden + " " + s.Area) + ")", s != null && s.Top == c[0] && s.Hidden && s.Signer == "Microsoft Corporation" && s.Area.Width > 20); if (s == null) continue;
                        string r = l.Fits(Locker.Ai, alias, "senha", s); Check("navegador, " + c[1] + ": o cofre responde " + r, Array.IndexOf(c[2].Split(' '), r) >= 0); if (c[1] != "Prova certa") continue; Check("navegador: senha não entra onde aparece", Look_("Codigo", h, false) != null && l.Fits(Locker.Ai, alias, "senha", Look_("Codigo", h, false)) == "campo-errado");
                        Stand k = Look_("Codigo", h, false); Check("navegador: o código entra no campo dele", k != null && l.Fits(Locker.Ai, alias, "codigo", k) == "ok"); if (k == null) continue; int dark = Dark_(h, k.Area); Shroud.Put(k); try { int after = Dark_(h, k.Area); object seen = Focused_(h, k); Check("navegador: na foto para a IA o código some (" + dark + " pontos escuros antes, " + after + " depois)", dark > 200 && after == 0); Check("navegador: e não é lido em palavras", (bool)seen); } finally { Shroud.Clear(); }
                    }
                    finally { try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } Thread.Sleep(500); }
                }
            }
            finally { door.Stop(); try { Gone_(room); } catch (IOException) { } }
        }
        static Stand Look_(string name, IntPtr h, bool hidden) { Stand s = null; for (int i = 0; i < 15 && (s == null || s.Hidden != hidden); i++) { Focus_(h, name); Thread.Sleep(200); s = Doorstep.Look(); } return s; }
        static void Focus_(IntPtr h, string name) { try { IUIAutomation ui = (IUIAutomation)Activator.CreateInstance(Type.GetTypeFromCLSID(Doorstep.Uia_)); IUIAutomationElement e = ui.ElementFromHandle(h).FindFirst(TreeScope.TreeScope_Descendants, ui.CreatePropertyCondition(30005, name)); if (e != null) e.SetFocus(); } catch (COMException) { } catch (InvalidOperationException) { } }
        /// The value of the field, by the way the program reads it for the AI. True: it said nothing.
        static object Focused_(IntPtr h, Stand k) { Hands a = new Hands(new List<string>(), null, IntPtr.Zero); bool was; Shroud.Clear(); was = a.Value(k.Thing) == "287082"; Shroud.Put(k); return was && a.Value(k.Thing) == null; }
        static int Dark_(IntPtr h, Rectangle area) { using (Pixels.Real()) { Corners_4 f; GetWindowRect(h, out f); using (Bitmap b = Hands.Shot(h, f.R - f.L, f.B - f.T)) { if (b == null) return -1; int n = 0; for (int y = Math.Max(0, area.Top - f.T); y < Math.Min(b.Height, area.Bottom - f.T); y++) for (int x = Math.Max(0, area.Left - f.L); x < Math.Min(b.Width, area.Right - f.L); x++) if (b.GetPixel(x, y).R < 80) n++; return n; } } }
        static void Serve_(TcpClient k, X509Certificate2 cert, Dictionary<string, string> pages)
        {
            try { using (k) using (SslStream s = new SslStream(k.GetStream(), false)) { s.AuthenticateAsServer(cert, false, SslProtocols.Tls12, false); StringBuilder b = new StringBuilder(); byte[] one = new byte[4096]; while (b.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0) { int n = s.Read(one, 0, one.Length); if (n <= 0) return; b.Append(Encoding.ASCII.GetString(one, 0, n)); } string page; string[] w = b.ToString().Split(' '); bool has = pages.TryGetValue(w.Length > 1 ? w[1] : "", out page); byte[] body = Encoding.UTF8.GetBytes(has ? page : ""), head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (has ? "200 OK" : "404 Not Found") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n"); s.Write(head); s.Write(body); s.Flush(); } }
            catch (IOException) { } catch (AuthenticationException) { } catch (InvalidOperationException) { }
        }
    }
}
