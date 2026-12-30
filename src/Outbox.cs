using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Sends an e-mail from the account of the user, with the same app password that reads it. Nothing leaves before the user has seen who gets it,
    /// the subject and every word, and has said yes to exactly that.
    static class Outbox
    {
        public const string Id = "email-envio"; internal static string Fake; /* the server of the tests, without encryption */
        const string Letter_ = @"(?:um\s+|uma\s+|o\s+|an?\s+)?(?:novo\s+)?e-?mail";
        static readonly Regex Writes = new Regex(@"^(?:me\s+)?(?:mand(?:a|e|ar)|envi(?:a|e|ar)|send)\s+" + Letter_ + @"\s+(?:para|pra|pro|ao|à|a|to)\s+(?:(?:o|a)\s+)?(?<rest>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline),
            Answers = new Regex(@"^(?:respond(?:e|a|er)|reply\s+to)\s+(?:(?:o|a|ao|à|the|último|ultimo|last)\s+)*(?:e-?mail\s+)(?:(?:d[aeo]|from)\s+)?(?:(?:o|a)\s+)?(?<rest>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline),
            Parts = new Regex(@"^(?<to>[^:,\n]{2,80}?)(?:\s*,?\s+(?:com\s+(?:o\s+)?assunto|assunto|with\s+(?:the\s+)?subject)\s+[“""']?(?<about>[^:”""\n]{2,120}?)[”""']?)?(?:\s*:\s*|\s*,?\s+(?:dizendo|falando|avisando|contando|saying)(?:\s+que)?\s*:?\s+)(?<text>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        const string Address_ = @"^[^\s@<>,;:""]+@[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)+\z";
        internal static bool Address(string s) { return s != null && s.Length < 200 && !Regex.IsMatch(s, Turned) && Regex.IsMatch(s, Address_); }

        const string Turned = "[\\p{Cf}\\p{Cc}]"; // signs that are not seen, and that can make a line read from right to left, with another address in the place of the real one

        /// null when it does not ask to write one. say: null when the words are missing.
        internal static bool Split(string text, out bool reply, out string to, out string about, out string say)
        {
            to = about = say = null; string t = (text ?? "").Trim(); Match m = Answers.Match(t); reply = m.Success; if (!reply) m = Writes.Match(t); if (!m.Success) return false; string rest = m.Groups["rest"].Value.Trim(); Match p = Parts.Match(rest); to = (p.Success ? p.Groups["to"].Value : rest).Trim(' ', '.', ',', '"', '“', '”'); if (!p.Success) return true;
            about = p.Groups["about"].Success ? p.Groups["about"].Value.Trim() : null; say = p.Groups["text"].Value.Trim(' ', '"', '“', '”'); if (say.Length > 0) say = Talk.Upper(say); return true;
        }
        /// Where the letters go out, from where they come in.
        internal static string Server(Postbox b)
        {
            string into = string.IsNullOrEmpty(b.Server) ? Letters.Host(b.Address) : b.Server; if (string.IsNullOrEmpty(into)) return null; if (into == "imap.uol.com.br") return "smtps.uol.com.br"; if (into == "imap.bol.com.br") return "smtps.bol.com.br"; return into.StartsWith("imap.") ? "smtp." + into.Substring(5) : into;
        }

        internal static Reply Answer(string text, Diary d, Around a)
        {
            bool reply; string to, about, say; if (!Letters.On || !Split(text, out reply, out to, out about, out say)) return null; if (a.Alone) return new Reply(Lang.T("E-mail só sai com você aqui para confirmar.")); if (a.Far != null) return new Reply(Lang.T("Mandar e-mail a pedido de outro aparelho está desligado. É a mesma chave de mexer na tela, em Ajustes, Conexões."));
            if (string.IsNullOrEmpty(say)) { if (Ai.Ready && a.Read != null) { string whole = text; Reply w = new Reply(Lang.T("Escrevendo o e-mail…")); w.Mood = Mood.Thinking; w.Later = delegate { try { return Ai.Ask(whole, a.Read(), null, a, a.Step); } catch (AiError e) { return e.Say; } }; return w; } /* it writes one, and shows it before anything leaves */ return new Reply(Lang.T("O que eu escrevo para ") + to + Lang.T("? Diga tudo junto: manda um e-mail para ") + to + Lang.T(": a reunião ficou para sexta.")); }
            if (Address(to) && !reply) { d.Wish = Order(to, to, about, say, null, a.Now); d.Dirty = true; return new Reply(Tell(d.Wish, false)); }
            string who = to; DateTime at = a.Now; Reply r = new Reply(Lang.T("Procurando ") + who + Lang.T(" nos seus e-mails…")); r.Later = delegate { Wish w; string bad = Find(who, reply, about, say, at, out w); if (w == null) return bad; a.Edit(delegate(Diary x) { x.Wish = w; x.Dirty = true; }); return Kept(w, a) ? Tell(w, false) : Unkept; }; return r;
        }
        /// Whether the yes will find exactly this one. When the disk refused it, the e-mail asked for before is still there, and it is the one that would go.
        internal static bool Kept(Wish w, Around a) { if (a.Unsaved) return false; if (a.Read == null) return true; Wish x; try { x = a.Read().Wish; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } return x != null && x.Plug == w.Plug && x.Time == w.Time && x.Data == w.Data; }
        internal static string Unkept { get { return Lang.T("Não consegui guardar este e-mail para esperar o seu sim, então ele não vai sair. O disco pode estar cheio. Peça de novo."); } }
        /// Who that is, from the letters that came. More than one address with that name is a question, never a guess.
        internal static string Find(string who, bool reply, string about, string say, DateTime now, out Wish wish)
        {
            wish = null; List<Letter> l; try { l = Letters.Read(who, false, 90, 20, 0, now); } catch (IOException) { return Lang.T("Não consegui falar com o servidor do seu e-mail."); } catch (InvalidOperationException e) { return e.Message; }
            string w = " " + string.Join(" ", Talk.Words(who).ToArray()) + " "; List<Letter> from = l.FindAll(delegate(Letter x) { return x.Address.Equals(who, StringComparison.OrdinalIgnoreCase) || (" " + string.Join(" ", Talk.Words(x.From).ToArray()) + " ").Contains(w); }); if (from.Count == 0) return Lang.T("Não achei e-mail de ") + who + Lang.T(" nos últimos 90 dias. Diga o endereço inteiro.");
            List<string> all = new List<string>(); foreach (Letter x in from) { string a = Back(x); if (Address(a) && !all.Exists(delegate(string y) { return y.Equals(a, StringComparison.OrdinalIgnoreCase); })) all.Add(a); } if (all.Count == 0) return Lang.T("Esse e-mail não tem um endereço para responder.");
            if (all.Count > 1) { string s = Lang.T("Achei mais de um endereço. Repita o pedido com o certo:"); foreach (string x in all) s += "\n• " + x; return Stranger.Mark(s); }
            Letter to = from[0]; string subject = about ?? (reply ? (Regex.IsMatch(to.Subject, "^re:", RegexOptions.IgnoreCase) ? "" : "Re: ") + to.Subject : null); wish = Order(all[0], to.From, subject, say, reply ? to.Id : null, now); return null;
        }
        /// Where an answer goes: some letters ask for it somewhere else, and the user sees that address before saying yes.
        static string Back(Letter e) { return Address(e.Reply) ? e.Reply : e.Address; }
        static string Line_(string s, int most) { s = Regex.Replace(Regex.Replace(s ?? "", @"[\r\n\t\0]+", " "), Turned, "").Trim(); return s.Length > most ? s.Substring(0, most) : s; }
        internal static Wish Order(string to, string name, string subject, string text, string answers, DateTime now)
        {
            text = text.Length > 8000 ? text.Substring(0, 8000) : text; subject = Line_(subject, 150); if (subject == "") { string first = Line_(text, 400); int cut = first.IndexOfAny(new char[] { '.', '!', '?' }); if (cut > 5) first = first.Substring(0, cut); subject = first.Length > 60 ? Spot.Short(first, 60) : first; }
            Wish w = new Wish { Plug = Id, Tool = "enviar", Data = Ai.Js().Serialize(Ai.Map("para", to, "nome", Line_(name, 80), "assunto", subject, "texto", text, "resposta", answers)), Time = Store.Stamp(now) }; w.Ask = Tell(w, false); return w;
        }
        static object Read(Wish w) { try { return Ai.Js().DeserializeObject(w.Data); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        /// outside: the idea came after something of a stranger was read.
        internal static string Tell(Wish w, bool outside)
        {
            object o = Read(w); string to = Ai.Get(o, "para") as string, name = Ai.Get(o, "nome") as string; return Lang.T("Este e-mail sai da sua conta, ") + Letters.Box.Address + Lang.T(":\n• Para: ") + (string.IsNullOrEmpty(name) || name == to ? to : name + ", " + to) + Lang.T("\n• Assunto: ") + Ai.Get(o, "assunto") + Lang.T("\n• Texto: “") + Ai.Get(o, "texto") + "”" + (outside ? Lang.T("\nEsta ideia veio depois de eu ler algo de fora. Só aceite se fizer sentido para você.") : "") + Lang.T("\nPara mandar, diga “pode fazer”.");
        }
        /// Whether what was said last is this e-mail, with this address and these words.
        internal static bool Shown(string said, Wish w)
        {
            object o = Read(w); string all = Bare(said); return all.Contains(Bare(Ai.Get(o, "para") as string)) && all.Contains(Bare(Ai.Get(o, "texto") as string));
        }
        static string Bare(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
        /// The person said yes to exactly that.
        internal static Reply Go(Wish w)
        {
            object o = Read(w); string to = Ai.Get(o, "para") as string, text = Ai.Get(o, "texto") as string; if (!Address(to) || string.IsNullOrEmpty(text)) return new Reply(Lang.T("Esse pedido veio incompleto. Peça de novo.")); Reply r = new Reply(Lang.T("Mandando…")); r.Later = delegate { return Send(to, Ai.Get(o, "nome") as string, Ai.Get(o, "assunto") as string, text, Ai.Get(o, "resposta") as string); }; return r;
        }
        /// Whether it is certain that the server was never reached. A line that was cut after the talk began proves nothing: the server may already have taken the letter.
        internal static bool Never(Exception e)
        {
            for (Exception x = e; x != null; x = x.InnerException) { if (x is IOException) return false; WebException w = x as WebException; if (x is SocketException || w != null && (w.Status == WebExceptionStatus.ConnectFailure || w.Status == WebExceptionStatus.NameResolutionFailure)) return true; } return false;
        }
        static string Send(string to, string name, string subject, string text, string answers)
        {
            Postbox b = Letters.Box; string from = Fake != null && string.IsNullOrEmpty(b.Address) ? "eu@exemplo.com" : b.Address, key = Fake != null ? "x" : Thinker.Key(Letters.Slot), host = Fake ?? Server(b); if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(key) || host == null) return Lang.T("Seu e-mail ainda não está ligado. É em Ajustes, Conexões."); string[] h = host.Split(':'); string who = string.IsNullOrEmpty(name) ? to : name;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; using (SmtpClient c = new SmtpClient(h[0], h.Length > 1 ? int.Parse(h[1]) : 587)) using (MailMessage m = new MailMessage(from, to))
                {
                    c.EnableSsl = Fake == null; c.Timeout = 30000; if (Fake == null) c.Credentials = new NetworkCredential(from, key); m.Subject = Line_(subject, 150); m.SubjectEncoding = m.BodyEncoding = Encoding.UTF8; m.Body = text; if (answers != null && Regex.IsMatch(answers, @"^<[^<>\s]{3,240}>$")) { m.Headers.Add("In-Reply-To", answers); m.Headers.Add("References", answers); } c.Send(m);
                }
                return Lang.T("E-mail enviado para ") + who + ".";
            }
            catch (SmtpException e)
            {
                if (e.StatusCode == SmtpStatusCode.MustIssueStartTlsFirst || (int)e.StatusCode == 535 || e.Message.Contains("5.7")) return Lang.T("O e-mail recusou a entrada, e nada foi mandado. Use uma senha de app, não a sua senha."); if (Never(e)) return Lang.T("Não consegui falar com o servidor que envia os seus e-mails. Nada foi mandado.");
                return (int)e.StatusCode >= 400 ? Lang.T("O servidor recusou este e-mail, e nada foi mandado. Confira o endereço.") : Lang.T("A ligação caiu no meio. Não sei se o e-mail saiu: confira em Enviados antes de mandar de novo.");
            }
            catch (System.Security.Authentication.AuthenticationException) { return Lang.T("A conexão com o seu e-mail não era segura, então parei."); } catch (FormatException) { return Lang.T("Esse endereço de e-mail não parece certo."); } catch (IOException) { return Lang.T("A ligação caiu no meio. Não sei se o e-mail saiu: confira em Enviados antes de mandar de novo."); }
        }
    }
}
