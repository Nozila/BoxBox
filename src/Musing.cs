using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Runtime.Remoting.Messaging;
using System.Text;

namespace BoxBox
{
    /// What was asked by voice and what is being done about it now, for the bar and the window to show and to stop. It lives in memory, never on the disk.
    public sealed class Musing : IDisposable
    {
        const int Size = 32768; internal static string Channel = "BoxBox.Musing"; internal static Func<DateTime> Clock = delegate { return DateTime.UtcNow; }; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view;
        public Musing() { map = MemoryMappedFile.CreateOrOpen(Channel, Size); view = map.CreateViewAccessor(); }
        public const int None = 0, Hearing = 1, Thinking = 2, Answering = 3, Done = 4, Halted = 5, Failed = 6, Handed = 7; // Hearing: it was called and waits for the request; Handed: the agent does it on the screen, and tells of it by itself
        public int State { get { return view.ReadInt32(0); } } public int Id { get { return view.ReadInt32(4); } } int Owner { get { return view.ReadInt32(8); } } DateTime Began { get { return new DateTime(view.ReadInt64(16), DateTimeKind.Utc); } } DateTime Ended { get { return new DateTime(view.ReadInt64(24), DateTimeKind.Utc); } }
        /// Asked: the request as it was understood; Who: who thinks; Step: what is taking time; Said: how it ended. Kept: the conversation already has the request.
        public string Asked { get { return Text(64, 2000); } } public string Who { get { return Text(2100, 300); } } public string Step { get { return Text(2500, 900); } set { Text(2500, 900, value); } } public string Said { get { return Text(3500, 24000); } } public bool Kept { get { return view.ReadInt32(32) != 0; } set { view.Write(32, value ? 1 : 0); } }
        string Text(int at, int most) { int n = Math.Max(0, Math.Min(most, view.ReadInt32(at))); byte[] b = new byte[n]; view.ReadArray(at + 4, b, 0, n); return Encoding.UTF8.GetString(b); }
        void Text(int at, int most, string s) { s = s ?? ""; byte[] b = Encoding.UTF8.GetBytes(s); while (b.Length > most) { s = s.Substring(0, Math.Max(0, s.Length - Math.Max(1, (b.Length - most) / 3))); b = Encoding.UTF8.GetBytes(s); } view.WriteArray(at + 4, b, 0, b.Length); view.Write(at, b.Length); }
        /// A new one begins, and what was asked of the one before no longer counts. Returns its number.
        public int Begin(int state, string asked, string who)
        {
            int id = Id + 1; view.Write(0, None); Text(64, 2000, asked); Text(2100, 300, who); Step = ""; Text(3500, 24000, ""); Kept = false; view.Write(8, Process.GetCurrentProcess().Id); view.Write(16, Clock().Ticks); view.Write(24, 0L); view.Write(4, id); view.Write(0, state); return id;
        }
        /// It was heard again, better.
        public void Heard(string asked) { Text(64, 2000, asked); }
        public void Answer(string said) { Text(3500, 24000, said); view.Write(0, Answering); }
        public void End(int state, string said) { if (said != null) Text(3500, 24000, said); view.Write(24, Clock().Ticks); view.Write(0, state); }
        /// The person wants it to stop. Whoever is thinking sees it in a moment, and only if it is still the same request.
        public void Stop() { view.Write(12, Id); } public bool Stopping { get { int id = view.ReadInt32(12); return id != 0 && id == Id && Going(State); } }
        /// The bar says whether it is showing this one: Seen when it is, Refused when it cannot, because somebody is writing on it or it is showing something else. Whoever thinks looks at both, so that what was asked always shows up somewhere.
        internal void See() { view.Write(36, Id); } internal void Refuse() { view.Write(40, Id); } internal bool Seen { get { return Id != 0 && view.ReadInt32(36) == Id; } } internal bool Refused { get { return Id != 0 && view.ReadInt32(40) == Id; } }
        static bool Going(int s) { return s == Hearing || s == Thinking || s == Answering; }
        /// Something is going on, and the process that does it is there: one that fell does not go on "thinking" for ever.
        public bool Live { get { if (!Going(State)) return false; int id = Owner; if (id == Process.GetCurrentProcess().Id) return true; try { using (Process p = Process.GetProcessById(id)) return !p.HasExited; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } catch (System.ComponentModel.Win32Exception) { return false; } } }
        /// It is going on, or ended a moment ago: opening the program now is to see it.
        public bool Fresh { get { int s = State; return s != None && s != Hearing && (Live || !Going(s) && Math.Abs((Clock() - Ended).TotalMinutes) < 2); } }
        public double Seconds { get { int s = State; double n = ((Going(s) ? Clock() : Ended) - Began).TotalSeconds; return n < 0 || n > 86400 ? 0 : n; } }
        /// "Pensando há 12 s", for every place that shows it.
        internal static string Tell(int state, double seconds, string step) { if (state == Hearing) return Lang.T("Ouvindo…"); if (state == Answering) return Lang.T("Respondendo"); string s = seconds < 1 ? Lang.T("Pensando…") : Lang.T("Pensando há ") + (seconds < 60 ? (int)seconds + " s" : (int)seconds / 60 + " min " + (int)seconds % 60 + " s"); step = (step ?? "").TrimEnd('…', '.', ' '); return step == "" || step == Lang.T("Pensando") || step == Lang.T("Um instante") ? s : s + ". " + step + "."; }
        /// Who would think of it now, in a few words.
        internal static string Mind() { try { if (!Ai.Ready) return ""; Place x = Relief.Front("talk"); Maker m = Maker.Get(x.Maker); return x.Name + (m.Local ? Lang.T(", neste computador") : Lang.T(", pela internet")); } catch (Exception) { return ""; } }
        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    /// Holds together every request to an AI made for one thing the person asked, in whichever thread it is made, so that stopping it stops all of them and nothing else that uses the same AI.
    sealed class Tether
    {
        const string Name = "BoxBox.Tether"; readonly List<HttpWebRequest> out_ = new List<HttpWebRequest>(); bool cut;
        /// The one of the work this code is part of. It goes along to the threads that the work starts.
        internal static Tether Now { get { return CallContext.LogicalGetData(Name) as Tether; } }
        internal bool Gone { get { lock (out_) return cut; } }
        internal void Out(HttpWebRequest q) { lock (out_) { if (cut) throw new AiError(-9); out_.Add(q); } } internal void In(HttpWebRequest q) { lock (out_) out_.Remove(q); }
        internal void Cut() { HttpWebRequest[] all; lock (out_) { cut = true; all = out_.ToArray(); } foreach (HttpWebRequest q in all) q.Abort(); }
        internal T Hold<T>(Func<T> work) { object was = CallContext.LogicalGetData(Name); CallContext.LogicalSetData(Name, this); try { return work(); } finally { if (was == null) CallContext.FreeNamedDataSlot(Name); else CallContext.LogicalSetData(Name, was); } }
        /// What is about to be done was already given up.
        internal void Check() { if (Gone) throw new AiError(-9); }
        /// The same hands, that let go when it is stopped: nothing is written, changed or ordered after that.
        internal void Tie(Around a)
        {
            Action<Action<Diary>> edit = a.Edit; Action<Action<Config>> apply = a.Apply; Action<int> command = a.Command; Action<string> step = a.Step; if (edit != null) a.Edit = delegate(Action<Diary> c) { Check(); edit(c); }; if (apply != null) a.Apply = delegate(Action<Config> c) { Check(); apply(c); }; if (command != null) a.Command = delegate(int c) { Check(); command(c); }; if (step != null) a.Step = delegate(string s) { if (!Gone) step(s); };
        }
    }

    /// One request made by voice, from being understood to being answered. Over: it was answered, stopped or joined to a longer one, and only the first of the three happens.
    sealed class Errand
    {
        internal readonly string Text; internal readonly Tether Tether = new Tether(); internal volatile bool Kept; Line asked; /* the sentence of it, in the conversation */ volatile bool over; internal Errand(string text) { Text = text; } internal bool Over { get { return over; } }
        /// Written once in the conversation.
        internal void Keep(Diary d, string text, DateTime now) { if (Kept) return; Kept = true; d.Aloud = true; d.Heard(true, Talk.Upper(text), now); asked = d.Talk[d.Talk.Count - 1]; }
        /// What is answered to it, where it was asked, even if another subject was talked of while it was being thought about.
        internal void Says(Diary d, string text, DateTime now, List<string> with) { d.Under(asked, text, now, with); }
        /// True for the one that ended it.
        internal bool End() { lock (Tether) { if (over) return false; return over = true; } }
        internal bool Stop() { bool mine = End(); if (mine) Tether.Cut(); return mine; }
        /// Waits for what is already being opened, and only then it is over, for the agent to take. False: it was stopped or joined to a longer one meanwhile, so nothing is handed over.
        internal bool After(System.Threading.Thread opening, int most) { Stopwatch w = Stopwatch.StartNew(); while (opening != null && !over && w.ElapsedMilliseconds < most && !opening.Join(50)) { } return End(); }
    }
}
