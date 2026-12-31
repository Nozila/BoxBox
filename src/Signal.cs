using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Signal as one more linked device of the user, only in their Note to Self. Signal has no way for other programs, so this speaks to signal-cli, a free program (GPL-3.0) that the user installs. The key of the link belongs to signal-cli and stays in its own folder; Box Box never sees it.
    sealed class Signal_ : Courier
    {
        internal const string Site = "https://github.com/AsamK/signal-cli/releases"; readonly Leash leash = new Leash(); readonly Dictionary<string, object> got = new Dictionary<string, object>(); readonly object turn = new object(); Ends p; int next; volatile bool open; public Signal_(Phone p, Mail m) : base(p, m) { }
        internal override string Welcome(string who) { return Lang.T("Pronto. Este é o seu Box Box, na sua conversa Recado para mim. O que você escrever aqui chega a mim: peça um lembrete, pergunte como está a placa de vídeo ou o que tem para hoje. Não leio nenhuma outra conversa. O Signal não toca para estas mensagens; para avisos, prefira o painel, o Telegram ou o ntfy."); }
        static PhoneError Gone() { return new PhoneError(0, Lang.T("Sem conexão com o Signal. Continuo tentando."), 0, false); }
        /// The tests put something else here. The answer is null when it did not start.
        internal static Func<string, string, Leash, Ends> Open = delegate(string file, string args, Leash l)
        {
            ProcessStartInfo i = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Path.GetDirectoryName(file) }; Process p = Process.Start(i); l.Hold(p); p.ErrorDataReceived += delegate { }; p.BeginErrorReadLine(); return new Ends { From = p.StandardOutput, To = p.StandardInput.BaseStream, Wait = delegate(int ms) { return p.WaitForExit(ms); }, Kill = delegate { try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } p.Dispose(); } };
        };
        internal static string Clean(string number) { string n = Regex.Replace(number ?? "", @"[\s().-]", ""); return Regex.IsMatch(n, @"^\+[1-9]\d{7,14}$") ? n : null; }
        public override void Check()
        {
            P.Extra = Clean(P.Extra); if (P.Extra == null) throw new PhoneError(0, Lang.T("O número vai com o país e o DDD, como +55 11 91234-5678."), 0, true); P.Home = (P.Home ?? "").Trim().Trim('"'); string name; try { name = Path.IsPathRooted(P.Home) ? Path.GetFileName(P.Home).ToLowerInvariant() : ""; } catch (ArgumentException) { name = ""; } if (name != "signal-cli.bat" && name != "signal-cli.exe" || P.Home.StartsWith(@"\\")) throw new PhoneError(0, Lang.T("Cole o caminho inteiro do signal-cli.bat, que fica na pasta bin."), 0, true); if (!File.Exists(P.Home)) throw new PhoneError(0, Lang.T("Não achei o signal-cli nesse lugar."), 0, true);
            string line = null; try { Ends q = Open(P.Home, "--version", leash); Thread t = new Thread(delegate() { try { line = q.From.ReadLine(); } catch (IOException) { } catch (ObjectDisposedException) { } }); t.IsBackground = true; t.Start(); t.Join(30000); q.Kill(); } catch (System.ComponentModel.Win32Exception e) { throw new PhoneError(0, Lang.T("O Windows não deixou abrir o signal-cli: ") + e.Message, 0, true); } if (line == null || !line.StartsWith("signal-cli")) throw new PhoneError(0, Lang.T("O signal-cli não abriu. Ele precisa do Java 25 ou mais novo instalado."), 0, true); P.BotId = P.Extra;
        }
        void Tell(string id, string method, Dictionary<string, object> with)
        {
            Dictionary<string, object> o = Ai.Map("jsonrpc", "2.0", "id", id, "method", method); if (with != null) o["params"] = with; byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(o) + "\n"); lock (turn) { if (p == null) throw Gone(); try { p.To.Write(b, 0, b.Length); p.To.Flush(); } catch (IOException) { throw Gone(); } catch (InvalidOperationException) { throw Gone(); } }
        }
        void Step(string s, string show) { Phones.Set(P.Id, delegate(Phone x) { if (x.Token == P.Token) { x.Step = s; x.Show = show; } }); }
        bool Wanted { get { Phone x = Phones.Box.Now.Get(P.Id); return x != null && x.Token == P.Token && (x.Paired || x.Waits(DateTime.Now)); } }
        protected override void Run()
        {
            if (!Wanted) { Off.Set(); return; } string line; Ends q = null; Timer late = P.Paired ? null : new Timer(delegate { if (!Wanted && !Over) { Off.Set(); lock (turn) if (p != null) p.Kill(); } }, null, 20000, 20000); try
            {
                if (!P.Paired) Step(Lang.T("Abrindo o signal-cli…"), null); lock (turn) { if (Over) return; q = p = Open(P.Home, "--output=json jsonRpc --receive-mode=manual --ignore-attachments --ignore-stories", leash); } Tell("contas", "listAccounts", null); while ((line = Line(q)) != null)
                {
                    object o; try { o = Ai.Js().DeserializeObject(line); } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; } if (Over) continue; string id = Ai.Get(o, "id") as string, why = Ai.Get(Ai.Get(o, "error"), "message") as string; object r = Ai.Get(o, "result");
                    if (Ai.Get(o, "method") as string == "receive") { object x = Ai.Get(o, "params"); Take(Ai.Get(Ai.Get(x, "result") ?? x, "envelope")); continue; } if (id == null) continue; if (id[0] == 'n') { lock (got) { got[id] = o; System.Threading.Monitor.PulseAll(got); } continue; } if (why != null) { Step(null, null); throw id == "ligar" ? new PhoneError(0, Lang.T("O Signal não concluiu a ligação. Peça outro código."), 0, true) : new PhoneError(0, Lang.T("O signal-cli respondeu: ") + Spot.Short(why, 160), 0, false); }
                    if (id == "contas") { bool here = false; foreach (object a in Ai.List(r)) here |= Ai.Get(a, "number") as string == P.Extra; if (here) Tell("ouvir", "subscribeReceive", Ai.Map("account", P.Extra)); else if (P.Paired) { Lost(); break; } else { Step(Lang.T("Pedindo o código ao Signal…"), null); Tell("codigo", "startLink", null); } }
                    else if (id == "codigo") { string uri = Ai.Get(r, "deviceLinkUri") as string; if (uri == null || !uri.StartsWith("sgnl://linkdevice")) throw new PhoneError(0, Lang.T("O Signal não mandou o código. Tento de novo."), 0, false); Step(null, uri); Tell("ligar", "finishLink", Ai.Map("deviceLinkUri", uri, "deviceName", "Box Box")); }
                    else if (id == "ligar") { if (Ai.Get(r, "number") as string != P.Extra) { Step(null, null); throw new PhoneError(0, Lang.T("O celular que leu o código é de outro número. Confira o número e ligue de novo."), 0, true); } Step(Lang.T("Ligado. Abrindo a conversa…"), null); Tell("ouvir", "subscribeReceive", Ai.Map("account", P.Extra)); }
                    else if (id == "ouvir") { open = true; if (P.Paired) M.Note(P, null); else { P.To = P.User = P.Extra; M.Paired(P, P.Extra, P.Extra, Lang.T("você")); } }
                }
            }
            catch (System.ComponentModel.Win32Exception e) { throw new PhoneError(0, Lang.T("O Windows não deixou abrir o signal-cli: ") + e.Message, 0, true); }
            finally { if (late != null) late.Dispose(); open = false; lock (turn) p = null; if (q != null) { End(q); q.Kill(); } lock (got) System.Threading.Monitor.PulseAll(got); }
            if (!Over) throw P.Paired ? new PhoneError(0, Lang.T("A ligação com o Signal caiu. Continuo tentando."), 0, false) : new PhoneError(0, Lang.T("O signal-cli fechou antes de ligar. Veja se o Java 25 está instalado e se o signal-cli é recente: versões com mais de dois meses podem parar."), 0, false);
        }
        static string Line(Ends q) { try { return q.From.ReadLine(); } catch (IOException) { return null; } catch (ObjectDisposedException) { return null; } catch (InvalidOperationException) { return null; } }
        /// The phone took this computer out of its linked devices.
        void Lost() { Phones.Set(P.Id, delegate(Phone x) { if (x.Token != P.Token) return; x.To = x.User = x.Who = x.Code = x.CodeTime = x.Show = x.Step = null; x.Trouble = Lang.T("O Signal desconectou o Box Box. Você pode ligar de novo."); }); Off.Set(); }
        /// Only what the user wrote to themselves, on another device of theirs. Everything else is dropped without being looked at.
        void Take(object e)
        {
            if (!P.Paired || e == null || Ai.Get(e, "sourceNumber") as string != P.Extra) return; object s = Ai.Get(Ai.Get(e, "syncMessage"), "sentMessage"); if (s == null || Ai.Get(s, "groupInfo") != null || !Own(e, s)) return; string text = Ai.Get(s, "message") as string; if (string.IsNullOrEmpty(text)) { if (Ai.List(Ai.Get(s, "attachments")).Length > 0) Say(new Slip { Text = Lang.T("Pelo Signal eu só leio texto. Mande o arquivo pelo painel ou por outro canal.") }); return; }
            double at = Convert.ToDouble(Ai.Get(s, "timestamp") ?? Ai.Get(e, "timestamp") ?? 0); M.Got(this, text, Since(at), false, null, at.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "-" + Mail.Print(text));
        }
        /// To themselves: by the number, or by the identity when the phone sends no number.
        bool Own(object e, object s) { string to = Ai.Get(s, "destinationNumber") as string, id = Ai.Get(s, "destinationUuid") as string; return to != null ? to == P.Extra : id != null && id == Ai.Get(e, "sourceUuid") as string; }
        void Ask(string method, Dictionary<string, object> with)
        {
            string id = "n" + Interlocked.Increment(ref next); Tell(id, method, with); Stopwatch t = Stopwatch.StartNew(); object r; lock (got) { while (!got.TryGetValue(id, out r)) { int left = 60000 - (int)t.ElapsedMilliseconds; if (left <= 0 || Over || p == null) { PhoneError e = Gone(); e.Doubt = true; throw e; } /* signal-cli already had it, and it has no number to ask about */ System.Threading.Monitor.Wait(got, Math.Min(left, 1000)); } got.Remove(id); }
            string why = Ai.Get(Ai.Get(r, "error"), "message") as string; if (why != null) throw new PhoneError(0, Lang.T("O Signal não aceitou a mensagem."), 0, true);
        }
        /// signal-cli has no order to change the line, so it is opened again: only the one this program opened, by its own hand and never by name, and not while the phone is reading the code.
        internal override void Back(bool slept) { base.Back(slept); if (!slept || !P.Paired) return; Ends q; lock (turn) q = p; if (q == null) return; open = false; End(q); q.Kill(); }
        static void End(Ends q) { try { q.To.Close(); q.Wait(1500); } catch (IOException) { } catch (InvalidOperationException) { } }
        protected override void Post(Slip s)
        {
            for (int i = 0; i < 40 && !open && !Over; i++) Thread.Sleep(50); if (!open) throw Gone(); foreach (string t in Cut(Asked(s), 1900)) s.Part(delegate { Ask("send", Ai.Map("account", P.Extra, "noteToSelf", true, "message", t)); }); foreach (string f in s.Ready(90 << 20)) s.Part(delegate { Ask("send", Ai.Map("account", P.Extra, "noteToSelf", true, "attachment", new object[] { Crypt.Closed(f) ? "data:image/jpeg;filename=" + Path.GetFileName(f) + ";base64," + Convert.ToBase64String(Crypt.Any(f)) : f })); });
        }
        public override void Dispose() { base.Dispose(); Ends q; lock (turn) q = p; if (q != null) End(q); leash.Dispose(); }
    }
}
