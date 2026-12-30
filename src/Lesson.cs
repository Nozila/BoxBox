using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Interop;

namespace BoxBox
{
    /// What was seen while the user showed how something is done, turned into the same steps the agent already repeats. So a lesson
    /// follows the same rules as everything else: what the agent may not do, it does not do because it was taught.
    public sealed class Lesson
    {
        readonly List<Step> steps = new List<Step>(); readonly List<string> skipped = new List<string>(); string app = "", place = "", seenUrl; DateTime when; public Action Changed = delegate { };
        public int Count { get { lock (steps) return steps.Count; } }
        void Add(Step s) { lock (steps) { steps.Add(s); when = DateTime.UtcNow; } Changed(); }
        Step Last { get { lock (steps) return steps.Count == 0 ? null : steps[steps.Count - 1]; } }
        /// name: how the Start menu calls the program, null when it is not there. Coming back to a window that is already the last one adds nothing.
        public void Window(string app, string title, string name)
        {
            string at = app + "|" + (name ?? title); if (at == place) return; this.app = app; place = at; seenUrl = null; string folder = app == "explorer" ? Apps.Folder(title) : null; string to = folder != null ? title : name; Step s = to != null ? new Step("abrir", to, null) : new Step("janela", Spot.Short(title, 60).TrimEnd('…'), null); Step l = Last; if (l != null && (l.Verb == "abrir" || l.Verb == "janela") && !l.Target.Contains("/")) lock (steps) steps.RemoveAt(steps.Count - 1); Add(s); // passing by a window without doing anything there is not a step
        }
        /// The page the browser is on: where it was when the lesson got there, and where the address bar took it.
        public void Address(string url, bool typed)
        {
            url = Clean(url); if (url == null || url == seenUrl) return; bool first = seenUrl == null; seenUrl = url; if (!first && !typed) return; Step l = Last; if (first && l != null && l.Verb == "abrir" && !l.Target.Contains("/")) lock (steps) steps.RemoveAt(steps.Count - 1); Add(new Step("abrir", url, null));
        }
        /// Without what the sites hang on the address to follow people around.
        internal static string Clean(string url)
        {
            if (string.IsNullOrEmpty(url) || url.IndexOf(' ') >= 0) return null; if (!Regex.IsMatch(url, "^https?://", RegexOptions.IgnoreCase)) { if (url.Contains(":") && !Regex.IsMatch(url, @"^[\w.-]+:\d")) return null; url = "https://" + url; } Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !u.Host.Contains(".") && u.Host != "localhost") return null; List<string> keep = new List<string>(); foreach (string p in u.Query.TrimStart('?').Split('&')) { string k = p.Split('=')[0]; if (k == "" || Regex.IsMatch(k, "^(?:utm_.*|gclid|fbclid|ved|ei|sca_.*|gs_.*|sclient|oq|aqs|sourceid|source|ie|uact|sxsrf|rlz|biw|bih|dpr|iflsig|cvid|form|pc|qs|sk|sp|ghc|lq|pq|sc|token|session.*|sid|auth|key|code|state)$", RegexOptions.IgnoreCase)) continue; keep.Add(p); } return u.GetLeftPart(UriPartial.Path) + (keep.Count == 0 ? "" : "?" + string.Join("&", keep.ToArray()));
        }
        /// x and y in thousandths of the window, for what has no name.
        public void Click(string kind, string name, bool right, bool twice, int x, int y)
        {
            name = Spot.Short(name, 120).TrimEnd('…'); Step l = Last; string verb = right ? "direito" : twice ? "duplo" : "clicar"; if (twice) { if (l != null && (l.Verb == "clicar" && l.Target == name || l.Verb == "ponto" && name == "")) lock (steps) steps.RemoveAt(steps.Count - 1); }
            if (name == "") { Add(new Step("ponto", x + " " + y, app)); return; } Add(new Step(verb, name, null));
        }
        /// The text that a field had when it was left. Which keys were pressed is never known here.
        public void Field(string name, string text)
        {
            name = Spot.Short(name, 120).TrimEnd('…'); Step l = Last; if (l != null && l.Verb == "clicar" && l.Target == name) lock (steps) steps.RemoveAt(steps.Count - 1); l = Last; if (l != null && l.Verb == "escrever" && l.Target == name) lock (steps) steps.RemoveAt(steps.Count - 1); string why; Spot at = new Spot { Kind = "campo", Name = name }; if (Guard.Judge(new Step("escrever", name, text), at, new Sight(), "", "", null, out why) == Guard.Verdict.No) { Skip(Lang.T("senha, documento ou cartão, que são só seus")); return; } if (text.Length > 1500) { Skip(Lang.T("um texto longo demais")); return; } Add(new Step("escrever", name, text));
        }
        public void Key(string key) { if (key == "esc" && Last != null && Last.Verb == "tecla" && Last.Target == "esc") return; Add(new Step("tecla", key, null)); }
        /// What was not looked at, told at the end so that nobody thinks it was learned.
        public void Skip(string what) { lock (steps) if (!skipped.Contains(what)) skipped.Add(what); Changed(); }
        /// The shortcut that ends the lesson is not part of it.
        public void Cut() { lock (steps) if (steps.Count > 0 && steps[steps.Count - 1].Verb == "tecla" && (DateTime.UtcNow - when).TotalSeconds < 1.5) steps.RemoveAt(steps.Count - 1); }
        public List<string> Steps { get { lock (steps) { List<string> l = new List<string>(); int n = steps.Count; while (n > 0 && (steps[n - 1].Verb == "janela" || steps[n - 1].Verb == "abrir" && !steps[n - 1].Target.Contains("/")) && n > 1) n--; for (int i = 0; i < n; i++) l.Add(steps[i].ToString()); return l; } } }
        public string Skipped { get { lock (steps) return skipped.Count == 0 ? null : Talk.List(skipped); } }
        internal string Say { get { Step l = Last; return l == null ? Lang.T("Estou vendo. Faça do seu jeito.") : l.Verb == "escrever" ? Lang.T("Anotado: escrever em ") + Spot.Short(l.Target, 34) : l.Verb == "tecla" ? Lang.T("Anotado: tecla ") + l.Target : l.Verb == "ponto" ? Lang.T("Anotado: um clique em algo sem nome") : l.Verb == "abrir" ? Lang.T("Anotado: abrir ") + Spot.Short(l.Target.Replace("https://", "").Replace("www.", ""), 38) : l.Verb == "janela" ? Lang.T("Anotado: ir para ") + Spot.Short(l.Target, 34) : Lang.T("Anotado: clicar em ") + Spot.Short(l.Target, 34); } }

        /// "aprende a fechar o caixa", "vou te ensinar", "olha como eu faço". name: how it will be asked for, "" when it was not said.
        public static bool Wanted(string text, out string name)
        {
            if (Lang.En) text = English.Turn(text) ?? text; name = ""; string t = (text ?? "").Trim().TrimEnd('.', '!'), p = Talk.Plain(t); Match m = Regex.Match(p, @"^(?:(?:box ?box)[, ]+)?(?:aprend[ae] (?:comigo|vendo|me vendo|olhando)|(?:eu )?(?:vou|quero|posso) te (?:ensinar|mostrar)|deixa eu te (?:ensinar|mostrar)|(?:olha|ve|veja|observa) (?:como )?(?:eu )?(?:faco|fazendo)|grava (?:o que eu faco|meus passos)|aprende|aprenda)(?=$|[\s:,])[:,]?\s*(?:(?:uma|um|a|como(?: se)?(?: eu)?)(?=$|\s)\s*)?(.*)$"); if (!m.Success) return false; string rest = m.Groups[1].Value; if (rest == "" || Regex.IsMatch(rest, "^(?:coisa|tarefa|isso|algo|fazer (?:uma coisa|isso)|passo a passo)(?: nova)?$")) return Regex.IsMatch(p, "aprend[ae] (?:comigo|vendo|me vendo|olhando)|te (?:ensinar|mostrar)|faco|fazendo|grava|coisa|tarefa"); if (p.Length == t.Length) rest = t.Substring(t.Length - rest.Length); name = rest; return rest.Length <= 120;
        }
        // The names of what was taught, read again only when the file changes.
        static DateTime stamp; static string from; static readonly object gate = new object();
        /// Whether the user already showed how to do this, also with another word in the middle.
        public static bool Knows(string text)
        {
            if (Past.Folder == null) return false; string f = Path.Combine(Past.Folder, Routine.Name); lock (gate) { try { DateTime t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; if (t != stamp || f != from) { stamp = t; from = f; taught = Routine.Load(f).FindAll(delegate(Routine r) { return r.Taught; }); } } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } return taught.Count > 0 && (Routine.Find(taught, text) ?? Routine.Fit(taught, text)) != null; }
        }
        static List<Routine> taught = new List<Routine>();
        public static bool Keep(string file, string name, List<string> steps) { using (Store.Held(file)) { List<Routine> l = Routine.Load(file); string k = Routine.Key(name); l.RemoveAll(delegate(Routine r) { return Routine.Key(r.Request) == k; }); l.Add(new Routine { Request = name, Steps = steps, Time = Store.Stamp(DateTime.Now), Taught = true }); return Routine.Save(file, l); } }
    }

    /// Watches the user do something, only between "aprende" and "Terminei". It sees which button was clicked and the text a field ended up
    /// with, by the same description screen readers use. Of the keyboard it takes Enter, Esc, Tab, Delete, F1 to F12 and what goes with Ctrl or
    /// Alt; every other key is thrown away without being looked at.
    sealed class Pupil : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [StructLayout(LayoutKind.Sequential)] struct At { public int X, Y; }
        [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header); [DllImport("user32")] static extern bool GetCursorPos(out At p); [DllImport("user32")] static extern short GetAsyncKeyState(int k);
        sealed class Said { public int What, X, Y; public string Key; public DateTime At; } // What: 0 click, 1 right click, 2 key, 3 let go
        readonly HwndSource window; readonly byte[] raw = new byte[256]; readonly Queue<Said> queue = new Queue<Said>(); readonly AutoResetEvent bell = new AutoResetEvent(false); readonly Lesson lesson; readonly Hands hands; readonly Thread worker; volatile bool over; readonly Stopwatch since = Stopwatch.StartNew();
        public Pupil(Lesson l, Hands h)
        {
            lesson = l; hands = h; HwndSourceParameters p = new HwndSourceParameters("BoxBox.Lesson"); p.ParentWindow = new IntPtr(-3); p.WindowStyle = 0; window = new HwndSource(p); window.AddHook(Hook); Listen(true); worker = new Thread(Work); worker.IsBackground = true; worker.SetApartmentState(ApartmentState.MTA); worker.Start();
        }
        void Listen(bool on) { Device[] d = new Device[2]; for (int i = 0; i < 2; i++) { d[i].Page = 1; d[i].Usage = (ushort)(i == 0 ? 2 : 6); d[i].Flags = on ? 0x100u : 1u; d[i].Target = on ? window.Handle : IntPtr.Zero; } RegisterRawInputDevices(d, 2, (uint)Marshal.SizeOf(typeof(Device))); }
        IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m != 0xFF || over) return IntPtr.Zero; uint size = (uint)raw.Length; if (GetRawInputData(l, 0x10000003, raw, ref size, 24) == uint.MaxValue || size < 32) return IntPtr.Zero; Said s = null; if (!Takeover.Ours(raw) && since.ElapsedMilliseconds > 400) { int kind = BitConverter.ToInt32(raw, 0); if (kind == 0) { int b = BitConverter.ToUInt16(raw, 28), what = (b & 1) != 0 ? 0 : (b & 4) != 0 ? 1 : (b & 2) != 0 ? 3 : -1; if (what >= 0) { At p; using (Pixels.Real()) GetCursorPos(out p); s = new Said { What = what, X = p.X, Y = p.Y, At = DateTime.UtcNow }; } } else if (kind == 1 && (raw[26] & 1) == 0) { string k = Named(BitConverter.ToUInt16(raw, 30), Held(17), Held(18), Held(16), Held(91) || Held(92)); if (k != null) s = new Said { What = 2, Key = k, At = DateTime.UtcNow }; } }
            Array.Clear(raw, 0, raw.Length); if (s != null) { lock (queue) queue.Enqueue(s); bell.Set(); } return IntPtr.Zero;
        }
        static bool Held(int k) { return GetAsyncKeyState(k) < 0; }
        /// null for every key that could be part of what somebody is writing.
        internal static string Named(int key, bool ctrl, bool alt, bool shift, bool win)
        {
            if (win || ctrl && alt) return null; string bare = key == 13 ? "enter" : key == 27 ? "esc" : key == 9 ? "tab" : key == 46 ? "delete" : key >= 112 && key <= 123 ? "f" + (key - 111) : null; if (bare == "tab" && alt) return null; if (bare == null && (ctrl || alt) && (key >= 65 && key <= 90 || key >= 48 && key <= 57)) bare = ((char)key).ToString().ToLowerInvariant(); if (bare == null) return null; return (ctrl ? "ctrl+" : "") + (alt ? "alt+" : "") + (shift && bare != "tab" ? "shift+" : "") + bare;
        }
        void Work() { try { while (!over) { bell.WaitOne(180); if (over) return; Beat(); } } catch (COMException) { } catch (InvalidOperationException) { } }
        // ---- the thread that looks. Slow answers of another program never hold the mouse.
        IntPtr front; string address; object bar; string field, had, now; object focus; bool typed; Said last; int asked; bool blind;
        void Beat()
        {
            Hands.Glance g = hands.Peek(); if (g == null) { Leave(); return; } if (g.Mine) { Leave(); Drop(); return; } if (g.Shell) { Leave(); Drop(); return; } if (g.Shut != null) { if (!blind) { blind = true; Forget(); lesson.Skip(g.Shut); } Drop(); front = IntPtr.Zero; return; } blind = false;
            if (g.Window != front) { Leave(); front = g.Window; bar = null; address = null; lesson.Window(g.App, g.Title, g.Name); if (g.Browser) { bar = hands.AddressBar(g.Window); address = hands.Value(bar); lesson.Address(address, false); if (hands.Closed(g, address)) { front = IntPtr.Zero; return; } } }
            while (true) { Said s; lock (queue) s = queue.Count == 0 ? null : queue.Dequeue(); if (s == null) break; Do(s, g); }
            if (bar != null) { string a = hands.Value(bar); if (a != null && a != address && !hands.Focused(bar)) { address = a; if (hands.Closed(g, a)) { lesson.Skip(Lang.T("a página que não é para eu ver")); front = IntPtr.Zero; Forget(); return; } lesson.Address(a, typed); typed = false; } }
            Spot f = hands.Focus(); if (f == null || f.Kind != "campo" || bar != null && hands.Same(f.Thing, bar)) { Leave(); if (f != null && f.Secret) lesson.Skip(Lang.T("a senha, que é só sua")); return; } if (f.Secret) { Leave(); lesson.Skip(Lang.T("a senha, que é só sua")); return; }
            if (focus == null || !hands.Same(f.Thing, focus)) { Leave(); focus = f.Thing; field = f.Name; had = now = f.Value ?? ""; } else now = f.Value ?? "";
        }
        void Drop() { lock (queue) queue.Clear(); }
        void Forget() { focus = null; field = had = now = null; }
        /// The field was left: what it has now is the step.
        void Leave() { if (focus != null && now != had) { if (string.IsNullOrEmpty(field)) lesson.Skip(Lang.T("um campo sem nome")); else lesson.Field(field, now); } Forget(); }
        void Do(Said s, Hands.Glance g)
        {
            if (s.What == 3) { if (last != null && last.What == 0 && Math.Abs(s.X - last.X) + Math.Abs(s.Y - last.Y) > 24) lesson.Skip(Lang.T("arrastar, que eu ainda não sei repetir")); return; }
            if (s.What == 2)
            {
                if (bar != null && s.Key == "enter" && hands.Focused(bar)) { typed = true; return; } if (focus != null) { string fresh = hands.Value(focus); if (!string.IsNullOrEmpty(fresh)) now = fresh; } bool writes = focus != null; if (s.Key == "tab" || writes && Regex.IsMatch(s.Key, "^(?:delete|ctrl\\+[acvxz])$")) return; if (s.Key == "enter" && writes && now.IndexOf('\n') >= 0) return; Leave(); lesson.Key(s.Key); return;
            }
            Spot at = hands.Under(s.X, s.Y); if (at != null && at.Shell) return; if (focus != null) { string fresh = hands.Value(focus); if (!string.IsNullOrEmpty(fresh)) now = fresh; } if (at == null || at.Kind != "campo" || focus == null || !hands.Same(at.Thing, focus)) Leave(); if (bar != null && at != null && hands.Same(at.Thing, bar)) return; bool twice = last != null && last.What == 0 && s.What == 0 && (s.At - last.At).TotalMilliseconds < 420 && Math.Abs(s.X - last.X) + Math.Abs(s.Y - last.Y) < 8; last = s; asked++;
            if (at != null && at.Secret) return; lesson.Click(at == null ? "" : at.Kind, at == null ? "" : at.Name, s.What == 1, twice, g.Width < 1 ? 0 : Math.Max(0, Math.Min(1000, (s.X - g.Left) * 1000 / g.Width)), g.Height < 1 ? 0 : Math.Max(0, Math.Min(1000, (s.Y - g.Top) * 1000 / g.Height)));
        }
        /// Ends it, with the text that was still in the field.
        public void Dispose() { if (over) return; Listen(false); over = true; bell.Set(); worker.Join(1500); try { Leave(); } catch (COMException) { } window.Dispose(); }
    }
}
