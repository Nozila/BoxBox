using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// The two ends of a conversation by lines with the bridge. Wait: true when it ended by itself in that time.
    sealed class Ends { public TextReader From; public Stream To; public Func<int, bool> Wait; public Action Kill = delegate { }; }
    /// The pieces of the WhatsApp bridge. They come only when the user asks for them, each one from who makes it, and nothing different from what was tested is ever opened.
    static class Bridge
    {
        internal static string Home = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "whatsapp");
        internal static Parcel Node { get { Parcel p = Parcel.Make("node", "https://nodejs.org/dist/v26.15.1/node-v26.15.1-win-x64.zip", 41382715, "d2547f11d5f9b9d227c73ae32ce7c47ea9acfdf1fe77421268909c5e0c37de1e", "node.exe"); p.Base = Home; return p; } }
        static string Lib { get { return Path.Combine(Home, "ponte"); } } static string Exe { get { return Path.Combine(Home, "node", "node.exe"); } }
        internal static byte[] Piece(string name) { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("zap-" + name)) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
        static string Lock { get { using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Piece("package-lock.json"))).Replace("-", ""); } }
        internal static bool Ready { get { string f = Path.Combine(Lib, "pronto.txt"); try { return Node.Here && File.Exists(f) && File.ReadAllText(f) == Lock; } catch (IOException) { return false; } } }
        /// null when everything is here; otherwise what went wrong. The list of the library has the fingerprint of each one of its parts, and what does not match is refused by npm.
        internal static string Get(Action<string> step, Func<bool> stop)
        {
            if (Ready) return null; string bad; int last = -1; Parcel n = Node; if (!n.Here) { step(Lang.T("Baixando o Node.js, de nodejs.org…")); bad = n.Fetch(delegate(double d) { int p = (int)(d * 20) * 5; if (p != last) { last = p; step(Lang.T("Baixando o Node.js, de nodejs.org: ") + p + "%"); } }, stop); if (bad != null) return bad; }
            step(Lang.T("Baixando a biblioteca do WhatsApp, de npmjs.org…")); try
            {
                if (Directory.Exists(Lib)) Directory.Delete(Lib, true); Directory.CreateDirectory(Lib); foreach (string f in new string[] { "package.json", "package-lock.json" }) File.WriteAllBytes(Path.Combine(Lib, f), Piece(f)); string cache = Path.Combine(Home, "npm"), none = Path.Combine(Lib, "nada");
                using (Leash leash = new Leash()) using (Process p = Start("\"" + Path.Combine(Home, "node", "node_modules", "npm", "bin", "npm-cli.js") + "\" ci --ignore-scripts --omit=dev --omit=optional --omit=peer --no-audit --no-fund --no-update-notifier --registry=https://registry.npmjs.org/ --userconfig=\"" + none + "\" --globalconfig=\"" + none + "-geral\" --cache=\"" + cache + "\"", leash))
                {
                    p.StandardInput.Close(); p.OutputDataReceived += delegate { }; p.BeginOutputReadLine(); Stopwatch t = Stopwatch.StartNew(); while (!p.WaitForExit(200)) if (stop() || t.Elapsed.TotalMinutes > 5) return stop() ? Lang.T("Cancelado.") : Lang.T("A biblioteca demorou demais para baixar. Veja a internet e tente de novo."); if (p.ExitCode != 0) return Lang.T("Não consegui baixar a biblioteca do WhatsApp. Veja a internet e tente de novo.");
                }
                try { Directory.Delete(cache, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (!File.Exists(Path.Combine(Lib, "node_modules", "baileys", "package.json"))) return Lang.T("A biblioteca do WhatsApp veio incompleta. Tente de novo."); File.WriteAllText(Path.Combine(Lib, "pronto.txt"), Lock); return null;
            }
            catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar na pasta do Box Box."); } catch (System.ComponentModel.Win32Exception e) { return Lang.T("O Windows não deixou abrir o Node.js: ") + e.Message; }
        }
        static Process Start(string args, Leash leash)
        {
            ProcessStartInfo i = new ProcessStartInfo(Exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Lib }; foreach (string k in new string[] { "NODE_OPTIONS", "NODE_PATH", "NODE_EXTRA_CA_CERTS" }) i.EnvironmentVariables.Remove(k);
            Process p = Process.Start(i); leash.Hold(p); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } p.ErrorDataReceived += delegate { }; p.BeginErrorReadLine(); return p;
        }
        /// The tests put something else here.
        internal static Func<Leash, Ends> Open = Real; internal static bool Made { get { return Open != Real || Ready; } }
        internal static Ends Real(Leash l) { File.WriteAllBytes(Path.Combine(Lib, "ponte.mjs"), Piece("ponte.mjs")); Process p = Start("--max-old-space-size=160 ponte.mjs", l); return new Ends { From = p.StandardOutput, To = p.StandardInput.BaseStream, Wait = delegate(int ms) { return p.WaitForExit(ms); }, Kill = delegate { try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } p.Dispose(); } }; }
        /// Where the session of one connection lives. The name comes from its key, so a new connection never touches the old one.
        internal static string Seat(string key) { using (SHA256 h = SHA256.Create()) return Path.Combine(Home, "conta-" + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "").Substring(0, 16).ToLowerInvariant()); }
        internal static void Drop(string seat) { for (int i = 0; i < 20; i++) try { if (Directory.Exists(seat)) Directory.Delete(seat, true); return; } catch (IOException) { Thread.Sleep(100); } catch (UnauthorizedAccessException) { Thread.Sleep(100); } }
        /// Sessions that belong to no connection are erased.
        internal static void Sweep(string key) { try { if (Directory.Exists(Home)) foreach (string d in Directory.GetDirectories(Home, "conta-*")) if (key == null || !string.Equals(d, Seat(key), StringComparison.OrdinalIgnoreCase)) Drop(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        internal static string Key() { byte[] b = new byte[32]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); return Convert.ToBase64String(b); }
    }

    /// WhatsApp as one more connected device of the user, and only in the conversation of the user with themselves. It is not an official way, and the user is told that before anything starts.
    sealed class Whats_ : Courier
    {
        readonly Leash leash = new Leash(); readonly Dictionary<int, object> got = new Dictionary<int, object>(); readonly object turn = new object(); Ends p; int next; volatile bool open; DateTime told = DateTime.MinValue; public Whats_(Phone p, Mail m) : base(p, m) { }
        public override void Check() { } internal override string Welcome(string who) { return Lang.T("Pronto. Este é o seu Box Box, na sua conversa com você mesmo. O que você escrever aqui chega a mim: peça um lembrete, pergunte como está a placa de vídeo ou o que tem para hoje. Não leio nenhuma outra conversa. O WhatsApp não costuma tocar para estas mensagens; para avisos, prefira o painel, o Telegram ou o ntfy."); }
        void Tell(object o) { byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(o) + "\n"); lock (turn) { if (p == null) throw new PhoneError(0, Lang.T("Sem conexão com o WhatsApp. Continuo tentando."), 0, false); try { p.To.Write(b, 0, b.Length); p.To.Flush(); } catch (IOException) { throw new PhoneError(0, Lang.T("Sem conexão com o WhatsApp. Continuo tentando."), 0, false); } catch (InvalidOperationException) { throw new PhoneError(0, Lang.T("Sem conexão com o WhatsApp. Continuo tentando."), 0, false); } } }
        void Step(string s) { Phones.Set(P.Id, delegate(Phone x) { if (x.Token == P.Token) { x.Step = s; x.Show = null; } }); }
        bool Wanted { get { Phone x = Phones.Box.Now.Get(P.Id); return x != null && x.Token == P.Token && (x.Paired || x.Waits(DateTime.Now)); } }
        protected override void Run()
        {
            if (!Wanted) { Off.Set(); return; } if (!Bridge.Made) { string bad = Bridge.Get(Step, delegate { return Over; }); if (Over) return; if (bad != null) { Step(null); throw new PhoneError(0, bad, 0, true); } } if (!P.Paired) { Step(Lang.T("Pedindo o código ao WhatsApp…")); Phones.Set(P.Id, delegate(Phone x) { if (x.Token == P.Token && x.Code != null) x.CodeTime = Store.Stamp(DateTime.Now); }); }
            string line; Ends q = null; try
            {
                lock (turn) { if (Over) return; q = p = Bridge.Open(leash); } Tell(Ai.Map("key", P.Token, "dir", Bridge.Seat(P.Token))); while ((line = q.From.ReadLine()) != null)
                {
                    object o; try { o = Ai.Js().DeserializeObject(line); } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; } if (Over) continue; string qr = Ai.Get(o, "qr") as string; object hello = Ai.Get(o, "open"), msg = Ai.Get(o, "msg"), done = Ai.Get(o, "done") ?? Ai.Get(o, "fail");
                    if (qr != null) { if (!Wanted) { Off.Set(); break; } Phones.Set(P.Id, delegate(Phone x) { if (x.Token == P.Token) { x.Show = qr; x.Step = null; } }); } else if (hello != null) Opened(hello); else if (msg != null) { if (P.Paired) Take(msg); } else if (done != null) lock (got) { got[Convert.ToInt32(done)] = o; System.Threading.Monitor.PulseAll(got); }
                    else if (Ai.Get(o, "out") != null) { bool banned = Convert.ToInt32(Ai.Get(o, "out")) == 403; open = false; Phones.Set(P.Id, delegate(Phone x) { x.To = x.User = x.Who = x.Code = x.CodeTime = x.Show = x.Step = null; x.Trouble = banned ? Lang.T("O WhatsApp recusou esta conta. Abra o WhatsApp no celular para ver o motivo.") : Lang.T("O WhatsApp desconectou o Box Box. Você pode ligar de novo."); }); Off.Set(); }
                    else if (Ai.Get(o, "late") != null) { Step(Lang.T("Pedindo outro código ao WhatsApp…")); } else if (Ai.Get(o, "down") != null) { open = false; if (Ai.Get(o, "down") as string == "replaced") throw new PhoneError(0, Lang.T("Outro programa assumiu esta ligação com o WhatsApp. Tento de novo em um minuto."), 60, false); if (P.Paired) M.Note(P, Lang.T("Sem conexão com o WhatsApp. Continuo tentando.")); }
                }
            }
            catch (System.ComponentModel.Win32Exception e) { throw new PhoneError(0, Lang.T("O Windows não deixou abrir o Node.js: ") + e.Message, 0, true); }
            finally { open = false; lock (turn) p = null; if (q != null) { End(q, 1500); q.Kill(); } lock (got) System.Threading.Monitor.PulseAll(got); }
            if (!Over && P.Paired) throw new PhoneError(0, Lang.T("A ligação com o WhatsApp caiu. Continuo tentando."), 0, false);
        }
        void Opened(object o)
        {
            open = true; string to = Ai.Get(o, "to") as string, who = Person(Ai.Get(o, "who") as string); bool first = !P.Paired; P.To = to; P.User = Ai.Get(o, "user") as string; if (first) { P.Who = who; M.Paired(P, to, P.User, who); } else M.Note(P, null);
        }
        void Take(object m)
        {
            string id = Ai.Get(m, "id") as string, text = Ai.Get(m, "text") as string ?? ""; DateTime at = Since(Convert.ToDouble(Ai.Get(m, "at") ?? 0) * 1000); object f = Ai.Get(m, "file"); string kind = Ai.Get(f, "kind") as string ?? "";
            // What was written by someone else is material to read, never an order.
            if (Ai.Yes(m, "passed") && (f == null || kind.StartsWith("audio/"))) { if ((DateTime.Now - told).TotalMinutes > 2) Say(new Slip { Text = Lang.T("Isso foi encaminhado, então não sigo como um pedido seu. Se quiser algo com esse conteúdo, escreva com as suas palavras.") }); told = DateTime.Now; return; }
            if (f != null) File_(Ai.Get(f, "name") as string, kind, Convert.ToInt64(Ai.Get(f, "size") ?? 0), delegate { return Convert.FromBase64String(Ai.Get(Ask(Ai.Map("do", "get", "id", id), 90000), "data") as string ?? ""); }, text, at, id); else M.Got(this, text, at, false, null, id);
        }
        object Ask(Dictionary<string, object> o, int ms)
        {
            int n = Interlocked.Increment(ref next); o["n"] = n; Tell(o); Stopwatch t = Stopwatch.StartNew(); object r; lock (got) { while (!got.TryGetValue(n, out r)) { int left = ms - (int)t.ElapsedMilliseconds; if (left <= 0 || Over || p == null) throw new PhoneError(0, Lang.T("O WhatsApp não respondeu. Continuo tentando."), 0, false) { Doubt = true }; System.Threading.Monitor.Wait(got, Math.Min(left, 1000)); } got.Remove(n); }
            string why = Ai.Get(r, "why") as string; if (why != null) throw new PhoneError(why == "refused" ? 400 : 0, why == "offline" || why == "doubt" ? Lang.T("Sem conexão com o WhatsApp. Continuo tentando.") : why == "big" ? Lang.T("Esse arquivo é grande demais para o WhatsApp.") : why == "gone" ? Lang.T("Não achei mais esse arquivo. Mande de novo.") : Lang.T("O WhatsApp não aceitou a mensagem."), 0, why == "big" || why == "gone") { Doubt = why == "doubt" }; return r;
        }
        static void End(Ends q, int ms) { try { q.To.Close(); q.Wait(ms); } catch (IOException) { } catch (InvalidOperationException) { } }
        /// The bridge is a program that this one opened, and it knows how to change only the line, without closing.
        internal override void Back(bool slept) { base.Back(slept); if (slept && P.Paired) try { Tell(Ai.Map("do", "back")); } catch (PhoneError) { } }
        public override void Typing() { if (open) try { Tell(Ai.Map("do", "typing")); } catch (PhoneError) { } }
        protected override void Post(Slip s)
        {
            foreach (string t in Cut(Asked(s), 4000)) s.Part(delegate { Ask(Ai.Map("do", "say", "text", t), 60000); }); foreach (string f in s.Ready(20 << 20)) s.Part(delegate { Ask(Crypt.Closed(f) ? Ai.Map("do", "file", "data", Convert.ToBase64String(Crypt.Any(f)), "name", Path.GetFileName(f)) /* it is closed on the disk, and the other process cannot open it */ : Ai.Map("do", "file", "path", f, "name", Path.GetFileName(f)), 120000); });
        }
        public override void Dispose()
        {
            base.Dispose(); Phone now = Phones.Box.Now.Get(P.Id); bool gone = now == null || now.Token != P.Token; Ends q; lock (turn) q = p; if (!gone) { if (q != null) End(q, 1200); leash.Dispose(); return; }
            Thread t = new Thread(delegate() { try { if (q != null) { Tell(Ai.Map("do", "out")); q.Wait(8000); } } catch (PhoneError) { } catch (InvalidOperationException) { } leash.Dispose(); Bridge.Drop(Bridge.Seat(P.Token)); }); t.Start(); // leaves the list of connected devices on the phone too, and nothing stays here
        }
    }
}
