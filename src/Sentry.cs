using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Movement, measured by the difference between pictures. Cheap, in the processor. It learns how much each camera trembles by itself, so that nothing here was tuned for one of them.
    sealed class Stir
    {
        internal const int Across = 64, Down = 36; const int Cells = Across * Down; readonly double[] usual = new double[Cells], shake = new double[Cells]; int seen, held; readonly double least; public double Share;
        public Stir(int sense) { least = sense == 1 ? .04 : sense == 3 ? .006 : .015; }
        /// The picture in few cells, each one the average of its dots.
        internal static double[] Small(Shot_ s)
        {
            double[] sum = new double[Cells]; int[] n = new int[Cells]; int jumpX = Math.Max(1, s.Wide / 320), jumpY = Math.Max(1, s.High / 180); for (int y = 0; y < s.High; y += jumpY) { int row = y * Down / s.High * Across; for (int x = 0; x < s.Wide; x += jumpX) { int i = (y * s.Wide + x) * 4, c = row + x * Across / s.Wide; sum[c] += s.Dots[i] * .114 + s.Dots[i + 1] * .587 + s.Dots[i + 2] * .299; n[c]++; } } for (int i = 0; i < Cells; i++) if (n[i] > 0) sum[i] /= n[i]; return sum;
        }
        /// True while something moves. A light that is turned on, or the camera going to night mode, changes everything at once: that is learned again, not told.
        public bool Look(double[] now)
        {
            if (seen == 0) { Array.Copy(now, usual, Cells); seen = 1; return false; } double[] off = new double[Cells]; for (int i = 0; i < Cells; i++) off[i] = now[i] - usual[i]; double[] order = (double[])off.Clone(); Array.Sort(order); double all = order[Cells / 2]; int moved = 0, learning = seen < 12 ? 1 : 0; bool[] hit = new bool[Cells]; for (int i = 0; i < Cells; i++) { hit[i] = Math.Abs(off[i] - all) > 8 + 4 * shake[i]; if (hit[i]) moved++; } Share = moved / (double)Cells;
            if (learning == 0 && (Share > .6 || Math.Abs(all) > 40)) { seen = 1; held = 0; Share = 0; Array.Copy(now, usual, Cells); return false; }
            for (int i = 0; i < Cells; i++) { double k = learning == 1 ? .25 : hit[i] ? .01 : .06; usual[i] += off[i] * k; if (!hit[i] || learning == 1) shake[i] += (Math.Min(30, Math.Abs(off[i] - all)) - shake[i]) * k; } seen = Math.Min(seen + 1, 1000); if (learning == 1) { Share = 0; return false; } held = Share >= least ? Math.Min(held + 1, 4) : Math.Max(0, held - 1); return held >= 2;
        }
    }

    /// Something that a camera saw.
    public sealed class Incident { public string Id { get; set; } public string Cam { get; set; } public string Name { get; set; } public string At { get; set; } public string Until { get; set; } public double Share { get; set; } public string Say { get; set; } public string Rule { get; set; } public string Match { get; set; } /* yes, no, or why nobody could tell */ public bool Told { get; set; } public string Film { get; set; } /* when its video begins, some seconds before; null without one */ public string Lack { get; set; } /* why it has no video, when it should */ public bool More { get; set; } /* goes on from the one before */ public string Ack { get; set; } /* what the person said of it: ok, no when it was for nothing, null while nobody saw it */ }
    public static class Incidents
    {
        public const string File_ = "ocorrencias.json", Photos = "ocorrencias"; static readonly object gate = new object(); internal static string Home { get { return Lan.Folder == null ? null : Path.Combine(Lan.Folder, Photos); } } static string At { get { return Lan.Folder == null ? null : Path.Combine(Lan.Folder, File_); } }
        internal static string Lost { get { return Unread.Why(At); } }
        public static long Stamp { get { string f = At; return f == null || !File.Exists(f) ? 0 : File.GetLastWriteTimeUtc(f).Ticks; } }
        /// The newest first.
        public static List<Incident> All { get { bool read; return Read_(out read); } }
        /// read: false when the list is there and did not open now. Who is going to write must not take that for an empty one.
        static List<Incident> Read_(out bool read) { read = true; string f = At; for (int i = 0; f != null; i++) try { if (!Store.There(f)) break; /* in the middle of a swap it is away for an instant, and that is not an empty list */ List<Incident> l = Ai.Js().Deserialize<List<Incident>>(Crypt.Text(f)) ?? new List<Incident>(); l.RemoveAll(delegate(Incident x) { return x == null || x.Id == null || !Regex.IsMatch(x.Id, "^[0-9a-f-]{10,40}$"); }); return l; } catch (Foreign) { break; } catch (IOException) { if (i == 15) { read = false; break; } Thread.Sleep(30); } catch (UnauthorizedAccessException) { if (i == 15) { read = false; break; } Thread.Sleep(30); } catch (ArgumentException) { break; } catch (InvalidOperationException) { break; } return new List<Incident>(); }
        internal static string Photo(string id) { return Home == null || !Regex.IsMatch(id ?? "", "^[0-9a-f-]{10,40}$") ? null : Path.Combine(Home, id + ".jpg"); }
        /// The photo itself, open only in the memory. null when it is no longer there, or is of another account.
        internal static byte[] Look(string id) { string f = Photo(id); try { return f == null || !File.Exists(f) ? null : Crypt.Any(f); } catch (Foreign) { return null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        /// Where its video is, there or not.
        internal static string Video(string id) { string f = Photo(id); return f == null ? null : Path.ChangeExtension(f, ".mp4"); }
        /// The one that was happening at that moment, or the closest. The list can be of one camera or of all.
        internal static Incident Near(List<Incident> l, DateTime when)
        {
            Incident best = null; double far = double.MaxValue; foreach (Incident x in l) { DateTime a = Store.Time(x.Film ?? x.At), b = Store.Time(x.Until); if (b < a) b = a; double d = when < a ? (a - when).TotalSeconds : when > b ? (when - b).TotalSeconds : 0; if (d < far) { far = d; best = x; } } return best;
        }
        internal static bool Edit(Action<List<Incident>> change) { if (At == null) return false; using (Mutex m = new Mutex(false, "BoxBox.Ocorrencias")) { bool mine = false; try { try { mine = m.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; } if (!mine || Unread.Why(At) != null) return false; /* what did not open is never written over */ lock (gate) { bool read; List<Incident> l = Read_(out read); if (!read) return false; change(l); return Store.Write(At, Ai.Js().Serialize(l)); } } finally { if (mine) m.ReleaseMutex(); } } }
        internal static bool Add(Incident x, byte[] photo) { try { Directory.CreateDirectory(Home); if (photo != null) File.WriteAllBytes(Photo(x.Id), Crypt.Shut(photo)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (InvalidOperationException) { } /* Windows did not close it: better without the photo than with it open */ return Edit(delegate(List<Incident> l) { l.Insert(0, x); }); }
        /// The person saw them, or said that they were for nothing. how: ok, no, or null to put them back.
        internal static bool Answer(List<string> ids, string how) { return Edit(delegate(List<Incident> l) { foreach (Incident x in l) if (ids.Contains(x.Id)) x.Ack = how; }); }
        internal static bool Drop(string id) { bool done = Edit(delegate(List<Incident> l) { l.RemoveAll(delegate(Incident x) { return id == null || x.Id == id; }); }); if (done) Sweep(new Cams(), DateTime.Now, true); /* a list that did not open would make every photo look forgotten */ return done; }
        /// Takes away what is older than the person chose, and then the oldest ones until it fits. Only files of this folder, and only the ones named by the program.
        internal static void Sweep(Cams c, DateTime now) { Sweep(c, now, false); }
        /// One that is open in another program, or still being recorded, stays for the next time and does not hold the others.
        static bool Gone(FileInfo x) { try { if (File.Exists(x.FullName)) File.Delete(x.FullName); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        static void Sweep(Cams c, DateTime now, bool strays)
        {
            string home = Home; if (home == null || !Directory.Exists(home)) return; try
            {
                List<FileInfo> f = new List<FileInfo>(); foreach (string p in Directory.GetFiles(home)) if ((p.EndsWith(".jpg") || p.EndsWith(".mp4")) && Regex.IsMatch(Path.GetFileNameWithoutExtension(p), "^[0-9a-f-]{10,40}$")) f.Add(new FileInfo(p)); f.Sort(delegate(FileInfo a, FileInfo b) { return string.CompareOrdinal(a.Name, b.Name); }); if (strays) { HashSet<string> known = new HashSet<string>(All.ConvertAll<string>(delegate(Incident x) { return x.Id; })); foreach (FileInfo x in f) if (!known.Contains(Path.GetFileNameWithoutExtension(x.Name))) Gone(x); return; }
                long room = (long)(c.Room * (1L << 30)), sum = 0; foreach (FileInfo x in f) sum += x.Length; HashSet<string> gone = new HashSet<string>(); foreach (string kind in new string[] { ".mp4", ".jpg" }) foreach (FileInfo x in f) { if (sum <= room) break; if (x.Extension != kind) continue; long size = x.Length; if (!Gone(x)) continue; sum -= size; if (kind == ".jpg") gone.Add(Path.GetFileNameWithoutExtension(x.Name)); } /* the oldest videos leave first: a photo is small and still tells what happened */
                DateTime old = now.AddDays(-c.Days); HashSet<string> late = new HashSet<string>(); Edit(delegate(List<Incident> l) { l.RemoveAll(delegate(Incident x) { bool go = gone.Contains(x.Id) || Store.Time(x.At) < old; if (go) late.Add(x.Id); return go; }); if (l.Count > 3000) { for (int i = 3000; i < l.Count; i++) late.Add(l[i].Id); l.RemoveRange(3000, l.Count - 3000); } }); foreach (FileInfo x in f) if (late.Contains(Path.GetFileNameWithoutExtension(x.Name)) || x.LastWriteTime < old && Lost == null) Gone(x);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// Watches the cameras the person asked to be watched. Lives with the program near the clock, so it goes on with the window closed.
    sealed class Sentry : IDisposable
    {
        /// Whether a picture may be shown to the AI that is chosen: one of this computer always; one of the internet, only after the person turned that on.
        internal static bool Near { get { Thinker t = Thinker.Now; return t.Seats().TrueForAll(delegate(Place x) { return t.Here(x.Maker); }); } }
        /// The question to the AI. Replaced by the tests.
        internal static Func<string, byte[], string> Judge = delegate(string rule, byte[] photo) { return Ai.Guard(rule, photo); };
        /// yes, no or null, and what it saw in words.
        internal static string Verdict(string said, out string saw) { said = (said ?? "").Trim(); saw = null; Match m = Regex.Match(said, @"^\W*(sim|n[aã]o|yes|no)\b[\s\p{P}]*", RegexOptions.IgnoreCase); string rest = Yard.Clean(m.Success ? said.Substring(m.Length) : said); saw = rest == null ? null : Talk.Upper(rest); return !m.Success ? null : m.Groups[1].Value.ToLowerInvariant() == "sim" || m.Groups[1].Value.ToLowerInvariant() == "yes" ? "yes" : "no"; }
        internal static bool Due(Guarding g, int hour) { return g.On && (g.From == g.To || (g.From < g.To ? hour >= g.From && hour < g.To : hour >= g.From || hour < g.To)); }

        /// One camera on duty.
        internal sealed class Post
        {
            internal Cam Cam; internal Peeper Eye; internal string Mark; readonly Stir stir; readonly Sentry all; Shot_ best; double most; DateTime began = DateTime.MinValue, moved = DateTime.MinValue, last = DateTime.MinValue; internal const int Silence = 60; /* seconds without a picture that end what was happening */ Incident now; internal readonly Reel Reel; internal Peeper Whole; internal const int Longest = 600; /* seconds of one file */ public Post(Cam c, Sentry s) { Cam = c; all = s; stir = new Stir(c.Guard.Sense); if (c.Guard.Film > 0 && c.Stream != null) Reel = new Reel(); }
            /// Starts the file of what is happening. The seconds from before were already in the memory.
            void Film(Incident x, DateTime at) { if (Reel == null) return; double before = Reel.Begin(Incidents.Video(x.Id)); if (before >= 0) x.Film = Store.Stamp(at.AddSeconds(-before)); else x.Lack = Reel.Trouble; }
            internal void Cut() { if (Reel != null) Reel.End(); }
            void Over(DateTime end) { if (now == null) return; string id = now.Id, till = Store.Stamp(end); now = null; Cut(); /* here, and not later: another one could begin in the meantime */ ThreadPool.QueueUserWorkItem(delegate { try { Incidents.Edit(delegate(List<Incident> l) { Incident x = l.Find(delegate(Incident y) { return y.Id == id; }); if (x != null) x.Until = till; }); Incidents.Sweep(Cams.Now, DateTime.Now); } catch (Exception) { } }); }
            /// Movement that does not end: another file, so that none of them is huge.
            void Next(Shot_ s, DateTime at) { Incident x = new Incident { Id = at.ToString("yyyyMMdd-HHmmss-") + Cam.Id, Cam = Cam.Id, Name = Cam.Name, At = Store.Stamp(at), Until = Store.Stamp(at), More = true, Match = now.Match == "no" ? "no" : null }; string id = now.Id, till = x.At; now = x; Film(x, at); byte[] photo = s.Photo(1280); ThreadPool.QueueUserWorkItem(delegate { try { Incidents.Edit(delegate(List<Incident> l) { Incident y = l.Find(delegate(Incident z) { return z.Id == id; }); if (y != null) y.Until = till; }); Incidents.Add(x, photo); Incidents.Sweep(Cams.Now, DateTime.Now); } catch (Exception) { } }); }
            /// A picture arrived. The one with most movement of the first two seconds is the one that is kept.
            internal void See(Shot_ s, DateTime at)
            {
                if (last != DateTime.MinValue && began != DateTime.MinValue && (at - last).TotalSeconds > Silence) { Over(moved); began = DateTime.MinValue; best = null; } last = at; /* the camera was out: what it sees now is another event, and not hours of the same one */ bool on = stir.Look(Stir.Small(s)); if (!Due(Cam.Guard, at.Hour)) { began = DateTime.MinValue; best = null; Over(at); return; } if (on) { moved = at; if (began == DateTime.MinValue) { began = at; most = -1; } if (now == null && stir.Share > most) { most = stir.Share; best = s; } }
                if (began != DateTime.MinValue && now == null && best != null && (at - began).TotalSeconds >= 2) { now = new Incident { Id = at.ToString("yyyyMMdd-HHmmss-") + Cam.Id, Cam = Cam.Id, Name = Cam.Name, At = Store.Stamp(began), Until = Store.Stamp(at), Share = Math.Round(most, 3), Rule = string.IsNullOrEmpty(Cam.Guard.Rule) ? null : Cam.Guard.Rule }; Film(now, at); all.Found(Cam, now, best.Photo(1280)); best = null; }
                if (now != null && Reel != null && Reel.Long > Longest) Next(s, at); if (began != DateTime.MinValue && (at - moved).TotalSeconds > 20) { Over(moved); began = DateTime.MinValue; best = null; }
            }
        }
        /// The camera is not looked at any more. Closing the file is not done here: who asked may be the window.
        static void Leave(Post p) { p.Eye.Dispose(); if (p.Whole != null) p.Whole.Dispose(); ThreadPool.QueueUserWorkItem(delegate { try { p.Cut(); } catch (Exception) { } }); }
        readonly Func<bool> game; readonly Action<string, bool> tell; readonly Dictionary<string, Post> posts = new Dictionary<string, Post>(); readonly object turn = new object(), thinking = new object(); long seen = -1; bool playing, gone; Timer timer; DateTime swept; int waiting;
        /// tell: what to say, and whether the phone hears it too.
        public Sentry(Func<bool> game, Action<string, bool> tell) { this.game = game; this.tell = tell; }
        /// The words and the file of the photo, to the phones the person connected. Only for the cameras where that was turned on.
        internal Action<string, string> Send;
        public void Start() { timer = new Timer(delegate { try { Look(); } catch (Exception) { } /* a camera with a problem must not close the program */ }, null, 6000, 5000); }
        /// Milliseconds between two looks. With no camera on guard there is only the wait for somebody to switch one on.
        internal static int Every(int cameras) { return cameras == 0 ? 20000 : 5000; } int every = 5000;
        internal void Look()
        {
            if (!Monitor_()) return; try
            {
                if (gone) return; long now = Cams.Stamp; bool play = game(); if (now != seen || play != playing)
                {
                    seen = now; playing = play; Cams c = Cams.Now; HashSet<string> keep = new HashSet<string>(); foreach (Cam x in c.All) { if (!x.Guard.On) continue; Cam cam = x; string mark = Store.Steady(x) + play; keep.Add(x.Id); Post old; if (posts.TryGetValue(x.Id, out old)) { if (old.Mark == mark) continue; Leave(old); } Post p = new Post(cam, this) { Mark = mark }; posts[x.Id] = p; Reel r = p.Reel; Action<byte[], long, bool> keep_ = null; if (r != null) keep_ = r.Take; bool whole = r != null && cam.Guard.Film == 2 && cam.Big != null && cam.Big != cam.Stream; if (whole) p.Whole = new Peeper(cam, true, 1000, null, true, keep_);
                        p.Eye = new Peeper(play && cam.Shot != null && (r == null || whole) ? new Cam { Id = cam.Id, Ip = cam.Ip, Shot = cam.Shot } : cam, false, play ? 1500 : 500, delegate(Shot_ s) { p.See(s, DateTime.Now); }, play, whole ? null : keep_); } foreach (string id in new List<string>(posts.Keys)) if (!keep.Contains(id)) { Leave(posts[id]); posts.Remove(id); }
                }
                if ((DateTime.Now - swept).TotalHours >= 1) { swept = DateTime.Now; Incidents.Sweep(Cams.Now, DateTime.Now); } int next = Every(posts.Count); if (timer != null && next != every) { every = next; timer.Change(next, next); }
            }
            finally { System.Threading.Monitor.Exit(turn); }
        }
        bool Monitor_() { return System.Threading.Monitor.TryEnter(turn); }
        /// Something moved. Only one picture at a time goes to the AI; with too many waiting, the event is kept and told without a description.
        internal void Found(Cam c, Incident x, byte[] photo)
        {
            if (Interlocked.Increment(ref waiting) > 6) { Interlocked.Decrement(ref waiting); x.Match = Lang.T("havia muitos avisos ao mesmo tempo"); End(c, x, photo); return; } ThreadPool.QueueUserWorkItem(delegate { try { lock (thinking) { if (x.Rule != null) Think(x, photo); End(c, x, photo); } } catch (Exception) { } finally { Interlocked.Decrement(ref waiting); } });
        }
        void Think(Incident x, byte[] photo)
        {
            if (!Ai.Ready) { x.Match = Lang.T("não há IA escolhida"); return; } if (!Ai.Sees) { x.Match = Lang.T("a IA escolhida não vê imagens"); return; } if (!Near && !Cams.Now.Outside) { x.Match = Lang.T("a IA escolhida é da internet, e você não ligou o envio de imagens"); return; } if (Near && game()) { x.Match = Lang.T("há um jogo aberto, e a IA daqui dividiria a placa com ele"); return; }
            try { string saw, v = Verdict(Judge(x.Rule, photo), out saw); x.Say = saw; x.Match = v ?? Lang.T("a IA não se decidiu"); } catch (AiError e) { x.Match = e.Say; }
        }
        void End(Cam c, Incident x, byte[] photo)
        {
            x.Told = x.Match != "no"; Incidents.Add(x, photo); if (!x.Told || gone) return; string file = Incidents.Photo(x.Id); bool shown = c.Guard.Phone && c.Guard.Picture && Send != null && photo != null && File.Exists(file); tell(Words(x), c.Guard.Phone && !shown); if (shown) Send(Words(x), file);
        }
        /// What is told: what was seen, or that it moved and why nobody could say more.
        internal static string Words(Incident x) { return x.Name + ": " + (x.Rule == null ? Lang.T("houve movimento.") : x.Match == "yes" ? x.Say ?? Lang.T("apareceu o que você pediu para vigiar.") : Lang.T("houve movimento. Não conferi se é o que você pediu: ") + (x.Match ?? "").TrimEnd('.') + "."); }
        public void Dispose() { gone = true; if (timer != null) timer.Dispose(); lock (turn) { List<Post> l = new List<Post>(posts.Values); posts.Clear(); using (CountdownEvent left = new CountdownEvent(1)) { foreach (Post x in l) { Post p = x; p.Eye.Dispose(); if (p.Whole != null) p.Whole.Dispose(); left.AddCount(); new Thread(delegate() { try { if (p.Reel != null) p.Reel.End(); } catch (Exception) { } try { left.Signal(); } catch (ObjectDisposedException) { } }) { IsBackground = true }.Start(); } left.Signal(); left.Wait(3000); /* the files close well when the program closes */ } } }
    }
}
