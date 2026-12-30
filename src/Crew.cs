using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// An agent that the person chose, already installed on this computer. Path: the program itself, found when it was chosen, so that another with the same name never takes its place.
    public sealed class Rower { public string Id { get; set; } public string Name { get; set; } public string Path { get; set; } public List<string> Args { get; set; } public string Folder { get; set; } /* the last one it worked in */ public bool Met { get; set; } public bool Loads { get; set; } public bool Resumes { get; set; } public bool? Lists { get; set; } /* null: nobody asked it yet */ public bool Pictures { get; set; } public bool Files { get; set; } /* what it said of itself the last time it was opened */ public Rower() { Args = new List<string>(); } internal string Says { get { string s = Pipe.Quote(Path ?? ""); foreach (string a in Args) s += " " + Pipe.Quote(a); return s; } } }
    /// What the window asks of the program near the clock, which is the one that keeps the conversations. Kind: open, load, list, say, pick, stop or close. Key: the conversation to open again; Files: what the person picked to go along.
    public sealed class Bid { public string Kind { get; set; } public string To { get; set; } public string Folder { get; set; } public string Text { get; set; } public int N { get; set; } public string Option { get; set; } public string Time { get; set; } public string Key { get; set; } public List<string> Files { get; set; } }
    /// A conversation that was opened here and can be opened again. Only its number, its name and its folder: what was said stays with the agent.
    public sealed class Bygone { public string Agent { get; set; } public string Key { get; set; } public string Title { get; set; } public string Cwd { get; set; } public string At { get; set; } public string Bad { get; set; } /* in what the agent itself told: why it does not open from here */ }
    public sealed class Roster { public List<Rower> All { get; set; } public List<Bid> Bids { get; set; } public List<Bygone> Past { get; set; } public Roster() { All = new List<Rower>(); Bids = new List<Bid>(); Past = new List<Bygone>(); } }
    public sealed class Afloat { public List<Seance> Live { get; set; } public List<Roll> Rolls { get; set; } /* what each agent said that it keeps */ public string Trouble { get; set; } public Afloat() { Live = new List<Seance>(); Rolls = new List<Roll>(); } }

    /// The program of an agent, running: what it says, what it hears, how to close it and the last thing it wrote about an error.
    sealed class Boat { public Stream From, To; public Action End; public Func<string> Last; }

    /// The agents that speak the Agent Client Protocol. Only what the person chose is opened, in the folder they chose; nothing is downloaded, installed or updated, and no account or key of theirs is read.
    static class Crew
    {
        internal const int Most = 4, Old = 30;
        /// Box: the chosen ones and what the window asked; Air: the conversations of now, written by the program near the clock for the window to show.
        internal static readonly Vault<Roster> Box = new Vault<Roster>("agentes.dat", "BoxBox.Agentes"); internal static readonly Vault<Afloat> Air = new Vault<Afloat>("agentes-agora.dat", "BoxBox.AgentesAgora");
        static readonly object gate = new object(); static readonly List<KeyValuePair<Seance, Helm>> on = new List<KeyValuePair<Seance, Helm>>(); static readonly List<Muster> asked = new List<Muster>(); static DateTime seen = DateTime.MinValue.AddTicks(1); static string trouble; static readonly HashSet<string> told = new HashSet<string>();
        /// Opens the program. The tests put an invented one here.
        internal static Func<Rower, string, Boat> Start = Start_; internal static Action<string> Notice = delegate { };
        internal static void Look_(string folder) { Box.Look(folder); Air.Look(folder); }

        // ---- choosing one
        /// The command of those whose maker or project says it, from https://agentclientprotocol.com/get-started/agents and from the registry of the protocol. Only looked for here, never fetched.
        internal static readonly string[][] Known = { new string[] { "Gemini CLI", "gemini", "--acp" }, new string[] { "GitHub Copilot", "copilot", "--acp --stdio" }, new string[] { "Claude", "claude-agent-acp", "" }, new string[] { "Codex", "codex-acp", "" }, new string[] { "OpenCode", "opencode", "acp" }, new string[] { "Kimi", "kimi", "acp" }, new string[] { "Mistral Vibe", "vibe-acp", "" }, new string[] { "Junie", "junie", "--acp true" }, new string[] { "Kiro", "kiro-cli", "acp" }, new string[] { "Augment", "auggie", "--acp" }, new string[] { "Grok", "grok", "agent stdio" }, new string[] { "Hermes", "hermes", "acp" }, new string[] { "OpenHands", "openhands", "acp" }, new string[] { "Goose", "goose", "acp" }, new string[] { "Qwen Code", "qwen", "--acp" }, new string[] { "Cline", "cline", "--acp" }, new string[] { "Cursor", "cursor-agent", "acp" }, new string[] { "Kilo", "kilo", "acp" }, new string[] { "Qoder", "qoder", "--acp" }, new string[] { "CodeBuddy", "codebuddy", "--acp" }, new string[] { "Pi", "pi-acp", "" }, new string[] { "OpenClaw", "openclaw", "acp" }, new string[] { "Devin", "devin", "acp" }, new string[] { "Amp", "amp-acp", "" } };
        /// The ones that do not speak the protocol by themselves: the program, the piece that speaks for it and where its project keeps it.
        internal static readonly string[][] Mute = { new string[] { "Claude Code", "claude", "claude-agent-acp", "https://github.com/agentclientprotocol/claude-agent-acp" }, new string[] { "Codex", "codex", "codex-acp", "https://github.com/agentclientprotocol/codex-acp" } };
        /// Installed here, but without the piece. They would be missing from the list with no reason given.
        internal static List<string[]> Lacking() { List<string[]> l = new List<string[]>(); foreach (string[] k in Mute) if (Where(k[1]) != null && Where(k[2]) == null) l.Add(k); return l; }
        internal static Func<string, string> Where = Pipe.Find;
        /// The ones already installed. Only the names of the files are looked at; none of them is opened.
        internal static List<Rower> Here() { List<Rower> l = new List<Rower>(); foreach (string[] k in Known) { string f = Where(k[1]); if (f != null) l.Add(new Rower { Name = k[0], Path = f, Args = Plugs.Words(k[2]) }); } return l; }
        /// Commands that fetch a program before running it, or that run whatever they are given.
        const string Fetch = "^(?:npx|npm|pnpm|pnpx|yarn|bunx|bun|uvx|uv|pipx|pip|deno|docker|podman|cmd|powershell|pwsh|wscript|cscript|mshta|rundll32|regsvr32|msiexec|winget|choco|scoop|curl|wsl|bash|sh)$";
        /// A command written by the person. null in bad when it serves.
        internal static Rower Parse(string text, out string bad)
        {
            bad = null; List<string> w = Plugs.Words((text ?? "").Trim()); if (w.Count == 0) { bad = Lang.T("Escreva o programa do agente."); return null; } if (w.Exists(delegate(string a) { return Regex.IsMatch(a, @"^(?:&&?|\|\|?|;|<|>>?)$"); })) { bad = Lang.T("Cole um comando só, sem juntar outro com &, | ou >."); return null; }
            string name; try { name = Path.GetFileNameWithoutExtension(w[0]); if (w[0].StartsWith(@"\\")) { bad = Lang.T("Só abro programas deste computador."); return null; } } catch (ArgumentException) { bad = Lang.T("Esse comando não serve."); return null; }
            if (Array.Find(Mute, delegate(string[] k) { return string.Equals(k[1], name, StringComparison.OrdinalIgnoreCase); }) != null) { string[] k_ = Array.Find(Mute, delegate(string[] k) { return string.Equals(k[1], name, StringComparison.OrdinalIgnoreCase); }); bad = k_[0] + Lang.T(" não fala este protocolo sozinho. O programa que se escolhe aqui é o ") + k_[2] + Lang.T(", do projeto do protocolo."); return null; } if (Regex.IsMatch(name, Fetch, RegexOptions.IgnoreCase)) { bad = Lang.T("Esse comando baixa ou roda qualquer coisa. Escolha o programa do agente, já instalado."); return null; } string f = Where(w[0]); if (f == null || !Regex.IsMatch(f, @"\.(?:exe|cmd|bat)$", RegexOptions.IgnoreCase)) { bad = Lang.T("Não achei esse programa neste computador. Instale pelo site de quem fez e volte aqui: o Box Box não baixa nem instala."); return null; }
            Rower r = new Rower(); r.Path = f; w.RemoveAt(0); r.Args = w; string[] known = Array.Find(Known, delegate(string[] k) { return string.Equals(k[1], name, StringComparison.OrdinalIgnoreCase); }); r.Name = known != null ? known[0] : Talk.Upper(Peer.Row(name, 40)); if (known != null && w.Count == 0) r.Args = Plugs.Words(known[2]); return r;
        }
        internal static bool Add(Rower r) { return Box.Edit(delegate(Roster x) { if (x.All.Exists(delegate(Rower y) { return y.Says == r.Says; })) return; r.Id = "a" + Phone.Secret(8); x.All.Add(r); }); }
        internal static bool Drop(string id) { return Box.Edit(delegate(Roster x) { x.All.RemoveAll(delegate(Rower y) { return y.Id == id; }); x.Past.RemoveAll(delegate(Bygone y) { return y.Agent == id; }); }); }
        /// Only from this list: the agent keeps its own.
        internal static bool Forget(string agent, string key) { return Box.Edit(delegate(Roster x) { x.Past.RemoveAll(delegate(Bygone y) { return y.Agent == agent && y.Key == key; }); }); }
        /// The newest first, without the ones that are open now.
        internal static List<Bygone> Before(Roster r, List<Seance> live) { List<Bygone> l = r.Past.FindAll(delegate(Bygone y) { return r.All.Exists(delegate(Rower a) { return a.Id == y.Agent; }) && !live.Exists(delegate(Seance s) { return !s.Over && s.Agent == y.Agent && s.Key == y.Key; }); }); l.Sort(delegate(Bygone a, Bygone b) { return string.CompareOrdinal(b.At, a.At); }); return l; }
        /// The ones that only the agent knows of: neither open now nor in the list above.
        internal static List<Bygone> Theirs(Roster r, Afloat a, string agent) { Roll x = a.Rolls.Find(delegate(Roll y) { return y.Agent == agent; }); if (x == null) return new List<Bygone>(); return x.All.FindAll(delegate(Bygone y) { return !r.Past.Exists(delegate(Bygone z) { return z.Agent == agent && z.Key == y.Key; }) && !a.Live.Exists(delegate(Seance s) { return !s.Over && s.Agent == agent && s.Key == y.Key; }); }); }
        /// Why an agent does not work in this folder. null when it may.
        internal static string Bad(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder) || folder.Replace('/', '\\').StartsWith(@"\\") /* also "//server/folder": the agent tells it, and only looking would already knock at another computer */ || !Directory.Exists(folder)) return Lang.T("Escolha uma pasta que exista neste computador."); string f = Path.GetFullPath(folder).TrimEnd('\\') + "\\"; if (f.Length < 4) return Lang.T("Escolha uma pasta, não o disco inteiro.");
                foreach (Environment.SpecialFolder s in new Environment.SpecialFolder[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }) { string x = Environment.GetFolderPath(s); if (x != "" && f.StartsWith(x.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return Lang.T("Essa pasta é do Windows ou dos programas. Escolha a do seu trabalho."); }
                string me = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\') + "\\"; if (me.StartsWith(f, StringComparison.OrdinalIgnoreCase)) return Lang.T("Aí dentro estão todos os seus arquivos. Escolha só a pasta do trabalho."); return null;
            }
            catch (ArgumentException) { } catch (NotSupportedException) { } catch (IOException) { } return Lang.T("Escolha uma pasta que exista neste computador.");
        }

        // ---- the window asks
        internal static bool Ask(Bid b) { b.Time = Store.Stamp(DateTime.Now); return Box.Edit(delegate(Roster x) { if (x.Bids.Count < 50) x.Bids.Add(b); }); }

        // ---- the program near the clock does
        /// Costs one look at a date when nothing changed. What waited more than a minute is not done: the moment has passed.
        internal static void Look()
        {
            DateTime t = Box.Stamp; List<Bid> todo; lock (gate) { if (t == seen) return; bool first = seen == DateTime.MinValue.AddTicks(1); seen = t; if (first) { Afloat was = Air.Now; if (was.Live.Count > 0 || was.Rolls.Count > 0) Air.Edit(delegate(Afloat x) { x.Live.Clear(); x.Rolls.Clear(); x.Trouble = null; }); } if (Box.Now.Bids.Count == 0) return; todo = null; if (!Box.Edit(delegate(Roster x) { todo = new List<Bid>(x.Bids); x.Bids.Clear(); })) { seen = t.AddTicks(-1); return; } }
            ThreadPool.QueueUserWorkItem(delegate { lock (doing) foreach (Bid b in todo) Say(Math.Abs((DateTime.Now - Store.Time(b.Time)).TotalSeconds) < 60 ? Do(b) : Lang.T("O pedido passou da hora. Tente de novo.")); });
        }
        static readonly object doing = new object(); static void Say(string bad) { lock (gate) { if (trouble == bad) return; trouble = bad; } Changed(); }
        static string Do(Bid b) { if (b.Kind == "open") return Open(b.To, b.Folder, b.Text, b.Files); if (b.Kind == "load") return Reopen(b.To, b.Key); if (b.Kind == "list") return Seek(b.To); if (b.Kind == "say") return Send(b.To, b.Text, b.Files); if (b.Kind == "pick") return Pick(b.To, b.N, b.Option, b.Text, false); Helm h = Find(b.To); if (h == null) return null; if (b.Kind == "stop") h.Stop(); else if (b.Kind == "close") { h.Dispose(); lock (gate) on.RemoveAll(delegate(KeyValuePair<Seance, Helm> x) { return x.Value == h; }); Changed(); } return null; }
        static Helm Find(string id) { lock (gate) return on.Find(delegate(KeyValuePair<Seance, Helm> x) { return x.Key.Id == id; }).Value; }
        internal static string Open(string agent, string folder, string text) { return Open(agent, folder, text, null); }
        internal static string Open(string agent, string folder, string text, List<string> files)
        {
            text = (text ?? "").Trim(); if (text == "" || text.Length > 20000) return Lang.T("A mensagem precisa ter entre 1 e 20.000 letras."); string bad; List<Enclosure> with = Enclosure.Take(files, true, out bad); if (bad != null) return bad; return Launch(agent, folder, Peer.Row(text, 90), delegate(Helm h) { h.Open(text, with); });
        }
        /// One of those that were opened here before, or that the agent has just said that it keeps. A number from anywhere else opens nothing.
        internal static string Reopen(string agent, string key)
        {
            Roster all = Box.Now; Bygone y = all.Past.Find(delegate(Bygone x) { return x.Agent == agent && x.Key == key; }); if (y == null) foreach (Roll l in Told_()) if (y == null && l.Agent == agent) y = l.All.Find(delegate(Bygone x) { return x.Key == key; }); if (y == null) return Lang.T("Não encontrei esta conversa."); if (Now().Exists(delegate(Seance s) { return !s.Over && s.Agent == agent && s.Key == key; })) return Lang.T("Esta conversa já está aberta."); return Launch(agent, y.Cwd, y.Title, delegate(Helm h) { h.Reopen(key); });
        }
        static List<Roll> Told_() { List<Muster> l; lock (gate) l = new List<Muster>(asked); return l.ConvertAll<Roll>(delegate(Muster m) { return m.Copy(); }); }
        /// Opens the agent only to hear which conversations it keeps, and closes it. It works in the folder of the last time; without one, in the temporary folder.
        internal static string Seek(string agent)
        {
            Rower r = Box.Now.All.Find(delegate(Rower x) { return x.Id == agent; }); if (r == null) return Lang.T("Esse agente não está mais na lista."); if (r.Lists == false) return Lang.T("Este agente não oferece a lista das conversas dele. Dá para ver no programa dele."); if (Sessions.Raised()) return Lang.T("O Box Box está aberto como administrador, e o agente ganharia esse poder. Abra sem isso.");
            lock (gate) if (asked.Exists(delegate(Muster m) { return m.Agent == agent && !m.Over; })) return null; string folder = Bad(r.Folder) == null ? r.Folder : Path.GetTempPath(); Boat w; try { w = Start(r, folder); } catch (PlugError e) { return e.Message; }
            Muster n = null; n = new Muster(new Roll { Id = Phone.Secret(8), Agent = agent }, new Seance { Agent = agent, Over = true }, new Peer(w.From, w.To), w.End, w.Last, Bad, delegate { Seance s = n.Met; if (s.Met) Keep(new List<Seance> { s }); Changed(); }, Helm.Slow); lock (gate) { asked.RemoveAll(delegate(Muster m) { return m.Agent == agent; }); asked.Add(n); } n.Go(); Changed(); return null;
        }
        static string Launch(string agent, string folder, string title, Action<Helm> go)
        {
            Rower r = Box.Now.All.Find(delegate(Rower x) { return x.Id == agent; }); if (r == null) return Lang.T("Esse agente não está mais na lista."); string bad = Bad(folder); if (bad != null) return bad; if (Sessions.Raised()) return Lang.T("O Box Box está aberto como administrador, e o agente ganharia esse poder. Abra sem isso.");
            lock (gate) { if (on.FindAll(delegate(KeyValuePair<Seance, Helm> x) { return !x.Value.Closed; }).Count >= Most) return Lang.T("Já são 4 conversas abertas. Feche uma antes."); } Boat w; try { w = Start(r, folder); } catch (PlugError e) { return e.Message; }
            Seance s = new Seance { Id = Phone.Secret(16), Agent = r.Id, Name = r.Name, Cwd = folder, Title = title }; Helm h = new Helm(s, w.From, w.To, w.End, w.Last, Changed); lock (gate) { while (on.Count >= 12) { int gone = on.FindIndex(delegate(KeyValuePair<Seance, Helm> x) { return x.Value.Closed; }); if (gone < 0) break; on.RemoveAt(gone); } on.Add(new KeyValuePair<Seance, Helm>(s, h)); } go(h); Box.Edit(delegate(Roster x) { Rower y = x.All.Find(delegate(Rower z) { return z.Id == agent; }); if (y != null) y.Folder = folder; }); return null;
        }
        internal static string Send(string id, string text) { return Send(id, text, null); }
        internal static string Send(string id, string text, List<string> files) { Helm h = Find(id); if (h == null) return Lang.T("Não encontrei esta conversa."); string bad; List<Enclosure> with = Enclosure.Take(files, true, out bad); return bad ?? h.Send(text, with); }
        internal static string Pick(string id, int n, string option, string words, bool far) { Helm h = Find(id); return h == null ? Lang.T("Não encontrei esta conversa.") : h.Pick(n, option, words, far); }
        internal static void Quit() { List<KeyValuePair<Seance, Helm>> l; List<Muster> m; lock (gate) { m = new List<Muster>(asked); asked.Clear(); l = new List<KeyValuePair<Seance, Helm>>(on); on.Clear(); told.Clear(); trouble = null; seen = DateTime.MinValue.AddTicks(1); } foreach (KeyValuePair<Seance, Helm> x in l) x.Value.Dispose(); foreach (Muster x in m) x.Dispose(); }
        /// At most one writing a second, however fast the agent speaks.
        static bool due; static void Changed() { lock (due_) { if (due) return; due = true; } Timer t = null; t = new Timer(delegate { lock (due_) due = false; t.Dispose(); Publish(); }, null, 1000, Timeout.Infinite); } static readonly object due_ = new object();
        static void Publish()
        {
            List<Seance> l = Now(); List<Roll> told_ = Told_(); Keep(l); string say; lock (gate) { say = trouble; foreach (Seance s in l) if (s.Query != null && told.Add(s.Id + "/" + s.Query.N)) { string who = s.Name; ThreadPool.QueueUserWorkItem(delegate { Notice(who + Lang.T(" espera uma resposta sua. Veja em Ajustes, Conexões.")); }); } } if (l.Count == 0 && told_.Count == 0 && say == null && Air.Stamp == DateTime.MinValue) return; Air.Edit(delegate(Afloat x) { x.Live = l; x.Rolls = told_; x.Trouble = say; });
        }
        /// Writes down what each agent said of itself and which conversations can be opened again. Touches the disk only when something is new.
        static void Keep(List<Seance> l)
        {
            Roster r; if (l.Count == 0 || !Box.Read(out r) || !Note(r, l, false)) return; Box.Edit(delegate(Roster x) { Note(x, l, true); });
        }
        static bool Note(Roster r, List<Seance> l, bool write)
        {
            bool any = false; foreach (Seance s in l)
            {
                Rower a = r.All.Find(delegate(Rower x) { return x.Id == s.Agent; }); if (a == null) continue; if (s.Met && !(a.Met && a.Loads == s.Loads && a.Resumes == s.Resumes && a.Lists == s.Lists && a.Pictures == s.Pictures && a.Files == s.Files)) { any = true; if (write) { a.Met = true; a.Loads = s.Loads; a.Resumes = s.Resumes; a.Lists = s.Lists; a.Pictures = s.Pictures; a.Files = s.Files; } }
                if (s.Over || string.IsNullOrEmpty(s.Key)) continue; Bygone y = r.Past.Find(delegate(Bygone x) { return x.Agent == s.Agent && x.Key == s.Key; }); if (y != null && y.Title == s.Title && (y.At == s.At || s.State == "work")) continue; any = true; if (!write) continue; if (y == null) r.Past.Add(y = new Bygone { Agent = s.Agent, Key = s.Key, Cwd = s.Cwd }); y.Title = s.Title; y.At = s.At;
            }
            if (write && r.Past.Count > Old) { r.Past.Sort(delegate(Bygone a, Bygone b) { return string.CompareOrdinal(b.At, a.At); }); r.Past.RemoveRange(Old, r.Past.Count - Old); } return any;
        }
        internal static List<Seance> Now() { List<KeyValuePair<Seance, Helm>> l; lock (gate) l = new List<KeyValuePair<Seance, Helm>>(on); return l.ConvertAll<Seance>(delegate(KeyValuePair<Seance, Helm> x) { return x.Value.Copy(); }); }

        /// The program, kept on a leash: it ends with the conversation, and with Box Box. The keys that Windows keeps for other programs do not go along.
        static Boat Start_(Rower r, string folder)
        {
            if (!File.Exists(r.Path)) throw new PlugError(Lang.T("O programa do agente não está mais no lugar. Escolha de novo.")); bool batch = Regex.IsMatch(r.Path, @"\.(cmd|bat)$", RegexOptions.IgnoreCase); string line = ""; foreach (string a in r.Args) { if (batch && Regex.IsMatch(a, "[\"%&|<>^\r\n]")) throw new PlugError(Lang.T("Esse comando tem um sinal que o Windows não passa com segurança: ") + a); line += (line == "" ? "" : " ") + Pipe.Quote(a); }
            ProcessStartInfo i = new ProcessStartInfo(r.Path, line) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = folder }; Leash.Bare(i.EnvironmentVariables); Leash leash = new Leash(); Process p; try { p = Process.Start(i); } catch (System.ComponentModel.Win32Exception e) { leash.Dispose(); throw new PlugError(Lang.T("O Windows não deixou abrir: ") + e.Message); }
            bool held = leash.Hold(p); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } string last = ""; p.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null && e.Data.Trim().Length > 3) last = e.Data; }; p.BeginErrorReadLine();
            return new Boat { From = p.StandardOutput.BaseStream, To = p.StandardInput.BaseStream, Last = delegate { return last; }, End = delegate { ThreadPool.QueueUserWorkItem(delegate { try { p.StandardInput.Close(); if (!p.WaitForExit(1500) && !held) Leash.End(p); } catch (IOException) { } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } leash.Dispose(); p.Dispose(); }); } };
        }

        // ---- beside the conversations that Sessions finds
        internal const string Mark = "acp-";
        static Dictionary<string, object> Row(Seance s) { return Ai.Map("id", s.Id, "title", s.Title == "" ? Lang.T("Conversa sem nome") : Sessions.Mask(s.Title ?? ""), "folder", Sessions.Mask(s.Folder), "at", s.At, "state", s.State); }
        /// In the same form: one group for each agent that was chosen.
        internal static List<object> Groups() { List<object> l = new List<object>(); List<Seance> all = Now(); foreach (Rower r in Box.Now.All) { List<object> rows = new List<object>(); foreach (Seance s in all) if (s.Agent == r.Id) rows.Add(Row(s)); rows.Reverse(); l.Add(Ai.Map("tool", Mark + r.Id, "name", r.Name, "state", rows.Count > 0 ? "on" : "none", "list", rows.ToArray())); } return l; }
        /// The agent also writes its own file. The conversation opened here is shown once, as the one that can be answered.
        internal static bool Has(string key) { if (key == null) return false; lock (gate) if (on.Count == 0) return false; return Now().Exists(delegate(Seance s) { return string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase); }); }
        internal static Dictionary<string, object> One(string id, bool reply)
        {
            Helm h = Find(id); if (h == null) return null; Seance s = h.Copy(); Dictionary<string, object> r = Row(s); r["tool"] = Mark + s.Agent; r["name"] = s.Name; r["live"] = true; List<object> said = new List<object>(), doing = new List<object>(); foreach (string[] x in s.Said.GetRange(Math.Max(0, s.Said.Count - 40), Math.Min(40, s.Said.Count))) { string t = Sessions.Mask(x[1]); said.Add(new object[] { x[0] == "me", t.Length > 3000 ? t.Substring(0, 3000) + "…" : t, x[2] }); } foreach (string[] x in s.Doing) doing.Add(new object[] { x[0], Sessions.Mask(x[1]) });
            r["said"] = said.ToArray(); r["doing"] = doing.ToArray(); r["can"] = reply && !s.Over && (s.State == "done" || s.State == "bad"); r["why"] = !reply || Ai.Yes(r, "can") ? null : s.Over ? Lang.T("Esta conversa já foi fechada.") : s.Query != null ? null : Lang.T("Só dá para escrever quando a resposta termina."); r["note"] = null; r["tell"] = s.Note == null ? null : Sessions.Mask(s.Note); r["going"] = false;
            if (s.Query != null && reply) { List<object> lines = new List<object>(), options = new List<object>(); bool hid = false; foreach (string[] x in s.Query.Lines) { string t = Sessions.Mask(x[1]); hid |= t != x[1]; lines.Add(new object[] { x[0], t }); } if (hid) lines.Add(new object[] { Lang.T("Atenção"), Lang.T("Escondi uma parte que parece segredo. Para permitir, veja no computador.") }); /* nobody allows what is not seen whole */ foreach (Option_ c in s.Query.Options) if (!hid || !c.Yes) options.Add(Ai.Map("id", c.Id, "name", c.Name, "yes", c.Yes)); r["ask"] = Ai.Map("n", s.Query.N, "title", s.Query.Title, "lines", lines.ToArray(), "options", options.ToArray(), "write", s.Query.Write); } return r;
        }
    }
}
