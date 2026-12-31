using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// The conversations that no longer fit on the screen, one message per line in a file that only grows, and how to find
    /// something in them. Reading it needs no AI: it is the same search used on the notes.
    public static class Past
    {
        public const string Name = "conversas-antigas.txt"; public static string Folder; const long Most = 24 << 20;
        /// A question and what was answered, which is what somebody remembers of a conversation.
        public sealed class Exchange { public DateTime At; public string Mine = "", Reply = ""; }

        /// Puts the lines that fell off the conversation in the file. Past 24 MB, years of talk, the older half goes. What is written is closed by Windows, a piece in each line, so that the file can grow without being opened whole.
        /// False when the disk did not take them: then they stay in the conversation, and are not lost. The ones already there, from a time when only the conversation could not be written, do not go twice.
        public static bool Add(string folder, List<Line> lines)
        {
            if (lines.Count == 0) return true; string f = Path.Combine(folder, Name); using (Store.Held(f)) try
            {
                int small; bool torn; HashSet<string> there = End(f, out small, out torn); JavaScriptSerializer j = Store.Js(); List<string> fresh = new List<string>(); foreach (Line l in lines) if (!there.Contains(Key(l))) fresh.Add(j.Serialize(l)); if (fresh.Count == 0) return true;
                if (File.Exists(f) && new FileInfo(f).Length > Most) { List<string> all = Open(f, true); Store.Put(f, Lines(all.GetRange(all.Count / 2, all.Count - all.Count / 2)), false); torn = false; } else if (small >= Loose) { Store.Put(f, Lines(Open(f, true)), false); torn = false; } byte[] n = Lines(fresh); if (torn) { byte[] cut = new byte[n.Length + 1]; cut[0] = 10; Buffer.BlockCopy(n, 0, cut, 1, n.Length); n = cut; } /* the last time was cut in the middle: only that line is lost */
                using (FileStream o = new FileStream(f, FileMode.Append, FileAccess.Write, FileShare.Read)) { long was = o.Length; try { o.Write(n, 0, n.Length); o.Flush(true); } catch (IOException) { o.SetLength(was); throw; } } return true; /* it is on the disk before it leaves the conversation */
            } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        const int Loose = 150 /* small pieces at the end before they become a few large ones */, Piece = 65536; 
        /// The lines as they go to the disk: closed, many in each piece. One that did not open here goes back exactly as it was.
        static byte[] Lines(List<string> l)
        {
            StringBuilder all = new StringBuilder(), now = new StringBuilder(); Action close = delegate { if (now.Length > 0) all.Append(Crypt.Row(now.ToString())).Append('\n'); now.Length = 0; }; foreach (string s in l) { if (Crypt.IsRow(s)) { close(); all.Append(s).Append('\n'); continue; } if (now.Length > 0) now.Append('\n'); now.Append(s); if (now.Length > Piece) close(); } close(); return Encoding.ASCII.GetBytes(all.ToString());
        }
        /// Every line, open. keep: the pieces that do not open here come too, closed, for who is going to write the file again.
        static List<string> Open(string f, bool keep) { List<string> l = new List<string>(); foreach (string s in File.ReadLines(f)) { string[] x = Crypt.Unrow(s); if (x != null) l.AddRange(x); else if (keep) l.Add(s); } return l; }
        /// What makes two lines the same one. Never the text that .NET writes: the order of the properties in it changes while the program is open, when the memory is tidied up, and a line already there looked new and went twice.
        internal static string Key(Line l) { return string.Join("\0", new string[] { l.Mine ? "1" : "0", l.Out ? "1" : "0", l.Text ?? "\u0001", l.Time ?? "\u0001", l.Topic ?? "\u0001", l.Steps ?? "\u0001", l.By ?? "\u0001", l.With == null ? "\u0001" : string.Join("\u0002", l.With.ToArray()) }); }
        /// The last piece of the file, enough to know what the last time left there. small: how many closed pieces are in it; torn: it does not end where a line ends.
        static HashSet<string> End(string f, out int small, out bool torn)
        {
            small = 0; torn = false; HashSet<string> had = new HashSet<string>(); if (!File.Exists(f)) return had; string tail; using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { s.Seek(-Math.Min(s.Length, 262144), SeekOrigin.End); using (StreamReader r = new StreamReader(s, Encoding.UTF8)) tail = r.ReadToEnd(); }
            torn = tail != "" && !tail.EndsWith("\n"); JavaScriptSerializer j = Store.Js(); foreach (string s in tail.Split('\n')) { if (Crypt.IsRow(s)) small++; string[] x = Crypt.Unrow(s.TrimEnd('\r')); if (x != null) foreach (string y in x) { if (y.Length < 5) continue; try { Line l = j.Deserialize<Line>(y); if (l != null) had.Add(Key(l)); } catch (ArgumentException) { } catch (InvalidOperationException) { } } } return had;
        }
        static bool Closed(string f) { using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) for (string x; (x = r.ReadLine()) != null; ) if (x.Length > 0 && !Crypt.IsRow(x)) return false; return true; }
        /// The file from when it was in plain words, or with lines that an older version added: all of it closed, compared before the old one goes. True when nothing is left to do.
        internal static bool Settle(string folder)
        {
            string f = Path.Combine(folder, Name); if (!File.Exists(f) && !File.Exists(f + Crypt.Old)) return true; using (Store.Held(f)) return Crypt.Settle(f, delegate(byte[] b) { return Lines(Split(b)); }, delegate(byte[] b) { return Encoding.UTF8.GetBytes(string.Join("\n", Split(b).ToArray())); }, Closed);
        }
        static List<string> Split(byte[] b) { List<string> l = new List<string>(); foreach (string s in Encoding.UTF8.GetString(b).Split('\n')) { string t = s.TrimEnd('\r'); if (t.Trim('\0', ' ', '\uFEFF') == "") continue; string[] x = Crypt.Unrow(t); if (x != null) l.AddRange(x); else l.Add(t); } return l; }
        public static List<Line> Load(string folder)
        {
            List<Line> l = new List<Line>(); if (folder == null) return l; string f = Path.Combine(folder, Name); JavaScriptSerializer j = Store.Js(); try { if (File.Exists(f)) foreach (string s in Open(f, false)) { if (s.Length < 5) continue; try { Line x = j.Deserialize<Line>(s); if (x != null && x.Text != null) l.Add(x); } catch (ArgumentException) { } catch (InvalidOperationException) { } } } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        /// Every line in plain words, for the copy that goes to another computer.
        internal static string Plain(string folder) { string f = Path.Combine(folder, Name); return File.Exists(f) ? string.Join("\n", Open(f, false).ToArray()) + "\n" : null; }
        internal static byte[] Shut(string text) { return Lines(Split(Encoding.UTF8.GetBytes(text))); }
        public static bool Erase(string folder) { try { List<string> gone = new List<string>(); foreach (Line x in Load(folder)) if (x.Steps != null) gone.Add(x.Steps); File.Delete(Path.Combine(folder, Name)); File.Delete(Path.Combine(folder, Name + Crypt.Between)); Journal.Drop(folder, gone); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// Takes one conversation out of the file.
        public static void Drop(string folder, string topic)
        {
            string f = Path.Combine(folder, Name); if (topic == BoxBox.Topic.Day || !File.Exists(f)) return; string mark = "\"Topic\":\"" + topic + "\""; using (Store.Held(f)) try { List<string> keep = new List<string>(); foreach (string s in Open(f, true)) if (s.IndexOf(mark, StringComparison.Ordinal) < 0) keep.Add(s); Store.Put(f, Lines(keep), false); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        public static long Size(string folder) { try { FileInfo f = new FileInfo(Path.Combine(folder, Name)); return f.Exists ? f.Length : 0; } catch (IOException) { return 0; } }

        internal static List<Exchange> Pair(IEnumerable<Line> lines)
        {
            List<Exchange> l = new List<Exchange>(); Exchange now = null; foreach (Line x in lines) { DateTime at = Store.Time(x.Time); if (x.Mine || now == null || (at - now.At).TotalMinutes > 10) { now = new Exchange(); now.At = at; l.Add(now); } if (x.Mine) now.Mine = x.Text; else now.Reply += (now.Reply == "" ? "" : " ") + x.Text; } return l;
        }
        /// The exchanges that have to do with the question, the best first; the same thing asked many times comes once, the last.
        public static List<Exchange> Find(string about, List<Line> old, List<Line> open, int days, DateTime now, int most)
        {
            List<Line> all = new List<Line>(old); all.AddRange(open); List<Exchange> l = Pair(all); if (days > 0) l.RemoveAll(delegate(Exchange e) { return (now - e.At).TotalDays > days; }); List<Exchange> got = new List<Exchange>(); foreach (int i in Recall.Find(about, l.ConvertAll<string>(delegate(Exchange e) { return e.Mine + " " + e.Reply; })))
            {
                Exchange e = l[i]; if (Searching(e.Mine)) continue; int same = got.FindIndex(delegate(Exchange x) { return x.Mine != "" && Talk.Plain(x.Mine) == Talk.Plain(e.Mine); }); if (same >= 0) { if (e.At > got[same].At) got[same] = e; continue; } got.Add(e); if (got.Count >= most) break;
            }
            return got;
        }
        const string Ask = "^(?:box box )?(?:o que (?:a gente|nos|eu e voce|eu)?(?: ja)? ?(?:conversou|conversamos|falou|falamos|falei|disse|perguntei|pedi)(?: com voce| pra voce)? (?:sobre|de|do|da)|quando (?:foi que )?(?:eu|a gente)? ?(?:falei|falou|perguntei|pedi|falamos)(?: sobre| de| do| da)?|(?:eu )?ja (?:falei|perguntei|pedi)(?: sobre| de| do| da)?|(?:procura|procure|busca|busque|acha|ache)(?: nas| na| em)? (?:nossas |nossa |minhas )?(?:conversas?|historico)(?: antigas?)?(?: por| sobre| de| do| da)?)(?: o| a| os| as)?";
        static bool Searching(string s) { return Regex.IsMatch(string.Join(" ", Talk.Words(s ?? "").ToArray()) + " ", Ask + " "); }
        /// What was asked about, when the sentence is a question about old conversations. null when it is not.
        internal static string About(string text) { string s = Brain.After(text, Ask.Substring(1)); return string.IsNullOrEmpty(s) ? null : s; }
        internal static string Cut(string s, int n) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length <= n ? s : s.Substring(0, n).TrimEnd() + "…"; }
        public static string Tell(List<Exchange> l, DateTime now)
        {
            if (l.Count == 0) return Lang.T("Não achei nada sobre isso nas nossas conversas."); string s = l.Count == 1 ? Lang.T("Achei uma conversa:") : Lang.T("Achei ") + l.Count + Lang.T(" conversas:"); foreach (Exchange e in l) s += "\n• " + (e.At == DateTime.MinValue ? "" : Talk.Upper(Clock.When(e.At, now)) + (e.At.Year != now.Year ? Lang.T(" de ") + e.At.Year : "") + ": ") + (e.Mine == "" ? "" : "“" + Cut(e.Mine, 90) + "” ") + Cut(e.Reply, 160); return s;
        }
        public static Reply Answer(string text, Diary d, Around a)
        {
            string about = About(text); if (about == null) return null; List<Line> open = new List<Line>(d.Talk); string folder = a.Read == null ? null : Folder; Reply r = new Reply(Lang.T("Procurando…")); r.Mood = Mood.Thinking; r.Later = delegate { return Tell(Find(about, Load(folder), open, 0, a.Now, 4), a.Now); }; return r;
        }
    }
}
