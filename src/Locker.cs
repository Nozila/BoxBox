using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace BoxBox
{
    /// One message of who keeps the accounts, in the way it is said there (nucleo/cofre/src/fields.rs): a number, a size and the bytes, as many times as needed. What is inside is erased when it is let go of.
    /// What becomes text cannot be erased by .NET, so a value only becomes text to be shown.
    sealed class Missive : IDisposable
    {
        /// The same numbers of nucleo/cofre/src/serve.rs.
        internal const byte Word = 1, Who = 2, Alias = 3, Name = 4, User = 5, Site = 6, Password = 7, Otp = 8, Notes = 9, Key = 10, Part = 11, Act = 12, About = 13, Question = 14, Signed = 15, Said = 16, Known = 17, Value = 18, State = 23, View = 24, Master = 26, Paper = 27, Good = 30, Left = 31, File = 32, Signer = 33, Top = 34, Frame = 35, Field = 36, Hidden = 37, What = 38, Area = 39;
        readonly List<KeyValuePair<byte, byte[]>> all = new List<KeyValuePair<byte, byte[]>>();
        internal Missive() { }
        internal Missive(string word, string who) { Put(Word, word); Put(Who, who); }
        internal Missive Put(byte tag, byte[] value) { all.Add(new KeyValuePair<byte, byte[]>(tag, value ?? new byte[0])); return this; }
        internal Missive Put(byte tag, string value) { return Put(tag, new UTF8Encoding(false).GetBytes(value ?? "")); }
        /// null when it is not there.
        internal byte[] Get(byte tag) { foreach (KeyValuePair<byte, byte[]> p in all) if (p.Key == tag) return p.Value; return null; }
        internal List<byte[]> All(byte tag) { List<byte[]> l = new List<byte[]>(); foreach (KeyValuePair<byte, byte[]> p in all) if (p.Key == tag) l.Add(p.Value); return l; }
        internal string Text(byte tag) { byte[] b = Get(tag); return b == null ? "" : Encoding.UTF8.GetString(b); }
        internal long Number(byte tag) { byte[] b = Get(tag); return b == null || b.Length != 8 ? -1 : BitConverter.ToInt64(b, 0); }
        internal byte[] Pack()
        {
            int n = 0; foreach (KeyValuePair<byte, byte[]> p in all) n += p.Value.Length + 5; byte[] o = new byte[n]; int at = 0;
            foreach (KeyValuePair<byte, byte[]> p in all) { o[at] = p.Key; Buffer.BlockCopy(BitConverter.GetBytes(p.Value.Length), 0, o, at + 1, 4); Buffer.BlockCopy(p.Value, 0, o, at + 5, p.Value.Length); at += p.Value.Length + 5; } return o;
        }
        /// null when a size does not fit in what there is.
        internal static Missive Read(byte[] b)
        {
            Missive s = new Missive(); int at = 0; while (at < b.Length) { if (b.Length - at < 5) { s.Dispose(); return null; } int n = BitConverter.ToInt32(b, at + 1); if (n < 0 || n > b.Length - at - 5) { s.Dispose(); return null; } byte[] v = new byte[n]; Buffer.BlockCopy(b, at + 5, v, 0, n); s.all.Add(new KeyValuePair<byte, byte[]>(b[at], v)); at += n + 5; } return s;
        }
        public void Dispose() { foreach (KeyValuePair<byte, byte[]> p in all) Array.Clear(p.Value, 0, p.Value.Length); all.Clear(); }
    }

    /// This side of the talk with who keeps the accounts, that is another program, opened by Windows (nucleo/cofre). It asks for things to be done and hears a word back; a value only comes when the person said yes to it.
    /// Nothing in the program uses it yet.
    sealed class Locker : IDisposable
    {
        internal const string Pipe = "BoxBox.Cofre", Windows = "S-1-5-18", Person = "pessoa", Ai = "ia"; const int Most = 40 << 20;
        /// Off until the person turns it on.
        internal static bool On = false;
        readonly NamedPipeClientStream pipe; readonly object gate = new object(); bool dead;
        Locker(NamedPipeClientStream p) { pipe = p; }

        internal static Locker Enter(out string why) { if (!On) { why = "desligado"; return null; } return Enter(Pipe, Windows, 2000, out why); }
        /// Nothing is said before knowing who answers: the owner of the pipe is written by Windows, and an ordinary program cannot say that it is Windows. null: why says what happened.
        internal static Locker Enter(string name, string owner, int ms, out string why)
        {
            NamedPipeClientStream p = null; Locker l = null; why = null; try
            {
                // Only identification: who answers cannot act as the person. ReadWrite is what the door there gives, and does not have the right of making another pipe.
                p = new NamedPipeClientStream(".", name, PipeAccessRights.ReadWrite, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification, HandleInheritability.None); p.Connect(ms);
                IdentityReference who = p.GetAccessControl().GetOwner(typeof(SecurityIdentifier)); if (who == null || who.Value != owner) { why = "outro"; return null; } l = new Locker(p); return l;
            }
            catch (TimeoutException) { why = "ausente"; } catch (IOException) { why = "ausente"; } catch (UnauthorizedAccessException) { why = "recusado"; } catch (InvalidOperationException) { why = "ausente"; } finally { if (l == null && p != null) p.Dispose(); }
            return null;
        }

        static Missive Bad(string word) { return new Missive().Put(Missive.Word, word); }
        /// Never null. The first word is "ok" or the reason, the same words of nucleo/cofre/src/fault.rs. After a silence or a lie about the size nothing else is said in this pipe: what came next could be the answer of before.
        internal Missive Ask(Missive what, int ms)
        {
            lock (gate)
            {
                if (dead) return Bad("rede"); byte[] b = what.Pack(), all = new byte[b.Length + 4], size = new byte[4], back = null; Stopwatch t = Stopwatch.StartNew(); Buffer.BlockCopy(BitConverter.GetBytes(b.Length), 0, all, 0, 4); Buffer.BlockCopy(b, 0, all, 4, b.Length); Array.Clear(b, 0, b.Length); string bad = "rede"; bool still = false;
                try
                {
                    if (all.Length - 4 > Most) return Bad("grande"); // nothing was said, so the pipe is as it was
                    dead = true; IAsyncResult w = pipe.BeginWrite(all, 0, all.Length, null, null); if (!w.AsyncWaitHandle.WaitOne(Rest(t, ms))) { still = true; return Bad("rede"); } pipe.EndWrite(w);
                    if (!Fill(size, t, ms)) return Bad("rede"); int n = BitConverter.ToInt32(size, 0); if (n < 0 || n > Most) return Bad("grande"); back = new byte[n]; if (!Fill(back, t, ms)) { back = null; return Bad("rede"); }
                    Missive s = Missive.Read(back); if (s == null || s.Get(Missive.Word) == null) return Bad("pedido"); dead = false; return s;
                }
                catch (IOException) { return Bad(bad); } catch (ObjectDisposedException) { return Bad(bad); } catch (InvalidOperationException) { return Bad(bad); } catch (OperationCanceledException) { return Bad(bad); }
                finally { if (!still) Array.Clear(all, 0, all.Length); if (back != null) Array.Clear(back, 0, back.Length); if (dead) pipe.Dispose(); }
            }
        }
        static int Rest(Stopwatch t, int ms) { return (int)Math.Max(1, ms - t.ElapsedMilliseconds); }
        bool Fill(byte[] b, Stopwatch t, int ms) { for (int at = 0; at < b.Length; ) { IAsyncResult r = pipe.BeginRead(b, at, b.Length - at, null, null); if (!r.AsyncWaitHandle.WaitOne(Rest(t, ms))) return false; int n = pipe.EndRead(r); if (n <= 0) return false; at += n; } return true; }
        /// Only the word: what came with it is erased.
        internal string Do(Missive what, int ms = 10000) { using (what) using (Missive s = Ask(what, ms)) return s.Text(Missive.Word); }

        // ---- what is asked
        internal string State(out bool made, out bool open) { made = open = false; using (Missive s = Ask(new Missive("estado", Person), 5000)) { byte[] b = s.Get(Missive.State); if (b != null && b.Length == 2) { made = b[0] == 1; open = b[1] == 1; } return s.Text(Missive.Word); } }
        internal sealed class Account { public string Alias, Name; public readonly List<string> Places = new List<string>(), Has = new List<string>(); }
        /// The nicknames and where each one is used. An AI is told no user.
        internal string List(string who, List<Account> to)
        {
            using (Missive s = Ask(new Missive("listar", who), 10000)) { foreach (byte[] v in s.All(Missive.View)) using (Missive a = Missive.Read(v)) { if (a == null) continue; Account x = new Account { Alias = a.Text(Missive.Alias), Name = a.Text(Missive.Name) }; foreach (byte[] p in a.All(Missive.Site)) x.Places.Add(Encoding.UTF8.GetString(p)); foreach (byte[] h in a.All(Missive.Part)) x.Has.Add(Encoding.UTF8.GetString(h)); to.Add(x); } return s.Text(Missive.Word); }
        }
        /// The parts of an account that open, and what the person is asked about.
        internal const byte APassword = 1, ACode = 2, SomeNotes = 3, Shows = 1, Enrolls = 8;
        static string Part_(byte part) { return part == APassword ? "senha" : part == ACode ? "codigo" : part == SomeNotes ? "notas" : "chave"; }
        /// Shows it to the person. sign: what the finger, the face or the PIN of Windows says about these bytes; null when the person gave up. The value is of who asked, that erases it.
        internal string Show(string alias, byte part, Func<byte[], byte[]> sign, out byte[] value)
        {
            value = null; using (Missive q = Ask(new Missive("perguntar", Person).Put(Missive.Alias, alias).Put(Missive.Act, new byte[] { Shows }).Put(Missive.About, Part_(part)), 10000))
            {
                if (q.Text(Missive.Word) != "ok") return q.Text(Missive.Word); byte[] ask = q.Get(Missive.Question), by = ask == null ? null : sign(ask); if (by == null) return "sem-confirmar";
                using (Missive s = Ask(new Missive("mostrar", Person).Put(Missive.Alias, alias).Put(Missive.Part, new byte[] { part }).Put(Missive.Question, ask).Put(Missive.Signed, by), 10000)) { byte[] v = s.Get(Missive.Value); if (s.Text(Missive.Word) == "ok" && v != null) value = (byte[])v.Clone(); return s.Text(Missive.Word); }
            }
        }
        /// The code of now, for five minutes after a yes to see it. good: for how many seconds this one still is; left: in how many another yes is needed.
        internal string Code(string alias, out string code, out int good, out int left) { code = null; good = left = 0; using (Missive s = Ask(new Missive("codigo", Person).Put(Missive.Alias, alias), 5000)) { if (s.Text(Missive.Word) == "ok") { code = s.Text(Missive.Value); good = (int)s.Number(Missive.Good); left = (int)s.Number(Missive.Left); } return s.Text(Missive.Word); } }
        internal string Hide(string alias) { return Do(new Missive("esconder", Person).Put(Missive.Alias, alias)); }
        /// The key of the person, only the half that everybody may see, as PKCS#1.
        /// words: the code on paper, that comes when the chest is made, or the master password. Without them another program could be the first one to put its own key here.
        internal string Enroll(byte[] pkcs1, byte[] words)
        {
            using (Missive q = Ask(new Missive("perguntar", Person).Put(Missive.Alias, "").Put(Missive.Act, new byte[] { Enrolls }).Put(Missive.About, ""), 10000)) { if (q.Text(Missive.Word) != "ok") return q.Text(Missive.Word); return Do(new Missive("confirmar-com", Person).Put(Missive.Known, new Missive().Put(1, pkcs1).Pack()).Put(Missive.Question, q.Get(Missive.Question)).Put(Missive.Said, (byte[])words.Clone()), 30000); }
        }
        /// Before filling: is this account of this page, of every piece of page around the field, and is the field one for this? what: "usuario", "senha" or "codigo". The rule is only there, in nucleo/cofre: here is only said where the keyboard is. "ok" gives nothing: it is not a value nor a permission.
        internal string Fits(string who, string alias, string what, Stand at)
        {
            if (at == null) return "sem-lugar"; Missive s = new Missive("conferir", who).Put(Missive.Alias, alias).Put(Missive.What, what).Put(Missive.File, at.File).Put(Missive.Signer, at.Signer).Put(Missive.Field, at.Field).Put(Missive.Hidden, new byte[] { (byte)(at.Hidden ? 1 : 0) });
            byte[] area = new byte[16]; int i = 0; foreach (int n in new int[] { at.Area.Left, at.Area.Top, at.Area.Width, at.Area.Height }) Buffer.BlockCopy(BitConverter.GetBytes(n), 0, area, i++ * 4, 4); s.Put(Missive.Area, area); if (at.Top != null) { s.Put(Missive.Top, at.Top); foreach (string f in at.Frames) s.Put(Missive.Frame, f); } return Do(s);
        }
        public void Dispose() { lock (gate) { dead = true; pipe.Dispose(); } }
    }

    /// Where the keyboard is, as Windows and the browser tell it.
    sealed class Stand
    {
        /// The program and who signed it, empty when nobody did. Top: the page, null outside of a page. Frames: every page from the field to the outside, the last one is Top.
        public string File = "", Signer = "", Top, Field = ""; public readonly List<string> Frames = new List<string>(); public bool Hidden; public Rectangle Area; public IntPtr Window; internal object Thing;
    }
}
