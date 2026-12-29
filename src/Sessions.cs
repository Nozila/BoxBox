using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// One conversation that Claude, Codex or Antigravity keeps on this computer, read from the file the tool itself writes.
    /// Last: what the file proves about its end: "busy" (something was asked and there is no end yet), "ask" (it asked the person), "done", "bad" (stopped with an error) or null.
    sealed class Seat
    {
        public string Tool, Id, Key, File, Folder, Cwd, Last, Mode; public DateTime At; public readonly List<string[]> Said = new List<string[]>(); // Said: "me" or "it", the text and the time
        internal string Named, First; internal long Size; internal DateTime Stamp; internal bool Deep, Child, Known; internal readonly Dictionary<string, string> Open = new Dictionary<string, string>();
        /// The files say when something began and when it ended, but not that a program closed in the middle. So "working" needs a sign from the last two minutes, and an older one is no sign at all.
        public string State(DateTime now) { return Last == "ask" ? "wait" : Last == "done" ? "done" : Last == "bad" ? "bad" : Last == "busy" && (now - At).TotalSeconds < 120 ? "work" : ""; }
    }

    /// The conversations of the coding tools of this computer, for the panel on the phone. Reads only when somebody asks, only the end of the files and only the ones that changed. Never opens settings, sign-in or key files, and never talks to the services of the tools.
    /// None of these formats is promised by its maker, so whatever is not recognized is left out and never guessed.
    static class Sessions
    {
        internal const int Most = 12, Days = 7; const int Small = 262144, Large = 1048576, Whole = 4194304;
        /// Where the folders of the tools are. The tests put another one here.
        internal static string Home; static readonly object gate = new object(); static readonly Dictionary<string, Seat> kept = new Dictionary<string, Seat>(StringComparer.OrdinalIgnoreCase); static readonly string[] Tools = { "claude", "codex", "antigravity" }; internal static int Reads;
        static string User { get { return Home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static string Root(string variable, string folder) { string v = Home != null ? null : Environment.GetEnvironmentVariable(variable); return !string.IsNullOrEmpty(v) && Path.IsPathRooted(v) ? v : Path.Combine(User, folder); }
        internal static string Name(string tool) { return tool == "claude" ? "Claude" : tool == "codex" ? "Codex" : "Antigravity"; }
        static string[] Roots(string tool) { return tool == "claude" ? new string[] { Path.Combine(Root("CLAUDE_CONFIG_DIR", ".claude"), "projects") } : tool == "codex" ? new string[] { Path.Combine(Root("CODEX_HOME", ".codex"), "sessions") } : new string[] { Path.Combine(User, @".gemini\antigravity\brain"), Path.Combine(User, @".gemini\antigravity-cli\brain"), Path.Combine(User, @".gemini\antigravity-ide\brain") }; }

        // ---- which files
        static bool Real(FileSystemInfo f) { return (f.Attributes & FileAttributes.ReparsePoint) == 0; } // a link could lead anywhere
        static List<FileInfo> Files(string tool, DateTime now)
        {
            List<FileInfo> l = new List<FileInfo>(); foreach (string r in Roots(tool)) try { DirectoryInfo d = new DirectoryInfo(r); if (!d.Exists) continue; if (tool == "codex") Walk(d, 4, l); else foreach (DirectoryInfo x in d.GetDirectories()) { if (!Real(x)) continue; if (tool == "claude") { Walk(x, 0, l); continue; } FileInfo f = new FileInfo(Path.Combine(x.FullName, @".system_generated\logs\transcript.jsonl")); if (f.Exists && Real(f)) l.Add(f); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            l.RemoveAll(delegate(FileInfo f) { try { f.Refresh(); return !f.Exists || f.LastWriteTimeUtc < now.ToUniversalTime().AddDays(-Days); } catch (IOException) { return true; } catch (UnauthorizedAccessException) { return true; } }); /* what the folder says about a file still open for writing can be old, so each one is asked */ l.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); }); return l;
        }
        static void Walk(DirectoryInfo d, int deep, List<FileInfo> to) { try { foreach (FileInfo f in d.GetFiles("*.jsonl")) if (Real(f) && f.Extension == ".jsonl") to.Add(f); if (deep > 0) foreach (DirectoryInfo x in d.GetDirectories()) if (Real(x)) Walk(x, deep - 1, to); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        // ---- reading
        /// The lines of the beginning or of the end of a file that another program may be writing now. A line cut in half, or that is not what it should be, is skipped.
        static List<object> Lines(string file, int most, bool end)
        {
            byte[] b; int n = 0, at = 0; bool cut; using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { long size = s.Length; cut = size > most; b = new byte[(int)Math.Min(most, size)]; if (end && cut) s.Seek(size - most, SeekOrigin.Begin); while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) break; n += k; } }
            if (end && cut) { while (at < n && b[at] != 10) at++; at++; } List<object> l = new List<object>(); while (at < n) { int to = Array.IndexOf(b, (byte)10, at, n - at); if (to < 0) to = n; if (to > at) try { object o = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(b, at, to - at)); if (o is Dictionary<string, object>) l.Add(o); } catch (ArgumentException) { } catch (InvalidOperationException) { } at = to + 1; } return l;
        }
        static string Str(object o, string name) { return Ai.Get(o, name) as string; }
        static DateTime When(string s) { DateTime t; return s != null && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t.ToLocalTime() : DateTime.MinValue; }
        /// deep: enough of the end to read the last messages, and not only to know how it stands.
        static Seat Read(string tool, FileInfo f, bool deep)
        {
            Seat s; string path = f.FullName; long size = f.Length; DateTime stamp = f.LastWriteTimeUtc; if (kept.TryGetValue(path, out s) && s.Size == size && s.Stamp == stamp && (s.Deep || !deep)) return s; string named = s == null ? null : s.Named, first = s == null ? null : s.First, cwd = s == null ? null : s.Cwd; bool known = s != null, child = s != null && s.Child;
            try
            {
                Reads++; foreach (int most in deep ? new int[] { Large, Whole } : new int[] { Small, Whole }) { s = new Seat(); s.Tool = tool; s.File = path; s.Id = BoxBox.Board.Hash(path.ToLowerInvariant()).Substring(0, 16).Replace('+', '-').Replace('/', '_'); s.Key = Key(tool, path); s.Size = size; s.Stamp = stamp; s.Deep = deep; s.Named = named; s.First = first; s.Cwd = cwd; s.Child = child; foreach (object o in Lines(path, most, true)) Take(s, o); if (size <= most || s.Said.Count >= (deep ? 6 : 1) && s.Last != null) break; }
                if (!known || s.Named == null && s.First == null) { Seat h = new Seat(); h.Tool = tool; foreach (object o in Lines(path, 131072, false)) Take(h, o); s.Child |= h.Child; s.Known |= h.Known; s.Cwd = s.Cwd ?? h.Cwd; s.Named = s.Named ?? h.Named; string[] ask = h.Said.Find(delegate(string[] x) { return x[0] == "me"; }); s.First = ask == null ? s.First : ask[1]; }
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
            if (s.At == DateTime.MinValue) s.At = stamp.ToLocalTime(); if (s.Open.Count > 0 && s.Last == "busy") s.Last = "ask"; if (s.Said.Count > 40) s.Said.RemoveRange(0, s.Said.Count - 40); if (s.Cwd != null) { string c = s.Cwd.TrimEnd('\\', '/'); s.Folder = Short(c.Substring(c.LastIndexOfAny(new char[] { '\\', '/' }) + 1), 60); } kept[path] = s; return s;
        }
        static string Key(string tool, string path) { if (tool == "antigravity") return Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(path)))); Match m = Regex.Match(Path.GetFileNameWithoutExtension(path), Id + "$"); return m.Success ? m.Value : null; }
        const string Id = "[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}";
        static void Take(Seat s, object o) { DateTime t = When(Str(o, "timestamp") ?? Str(o, "created_at")); if (s.Tool == "claude") Claude(s, o, t); else if (s.Tool == "codex") Codex(s, o, t); else Antigravity(s, o, t); }
        static void Beat(Seat s, DateTime t) { s.Known = true; if (t > s.At) s.At = t; }
        static void Say(Seat s, bool me, string text, DateTime t) { text = (text ?? "").Trim(); if (text == "") return; if (text.Length > 20000) text = text.Substring(0, 20000); s.Said.Add(new string[] { me ? "me" : "it", text, t == DateTime.MinValue ? "" : Store.Stamp(t) }); if (s.Said.Count > 200) s.Said.RemoveRange(0, 100); }
        static string Text(object content, string kinds) { if (content is string) return (string)content; StringBuilder b = new StringBuilder(); foreach (object x in Ai.List(content)) if (kinds.Contains("|" + Str(x, "type") + "|") && Str(x, "text") != null) b.Append(b.Length == 0 ? "" : "\n").Append(Str(x, "text")); return b.ToString(); }
        /// What the tools put around what the person wrote is not shown as if the person had written it.
        static string Mine(string t) { t = Regex.Replace(t ?? "", @"<(system-reminder|local-command-caveat|environment_context|user_instructions)>.*?</\1>", "", RegexOptions.Singleline).Trim(); return Regex.IsMatch(t, @"^(?:<(?:command-|local-command-|task-notification|bash-|environment_context|user_instructions|permissions|turn_aborted|system-reminder)|# AGENTS\.md)") ? "" : t; }

        /// ~/.claude/projects/<folder>/<session>.jsonl, the place that https://code.claude.com/docs/en/sessions gives.
        static void Claude(Seat s, object o, DateTime t)
        {
            string kind = Str(o, "type"); if (kind == "custom-title") { s.Named = Str(o, "customTitle") ?? s.Named; s.Known = true; return; } if (kind == "ai-title") { if (s.Named == null) s.Named = Str(o, "aiTitle"); return; } if (kind == "permission-mode") { s.Mode = Str(o, "permissionMode") ?? s.Mode; return; } if (kind == "mode") { if (Str(o, "mode") == "plan") s.Mode = "plan"; return; }
            if (kind != "user" && kind != "assistant" || Ai.Yes(o, "isSidechain")) return; object m = Ai.Get(o, "message"), content = Ai.Get(m, "content"); if (content == null) return; Beat(s, t); s.Cwd = Str(o, "cwd") ?? s.Cwd; s.Mode = Str(o, "permissionMode") ?? s.Mode;
            if (kind == "assistant")
            {
                foreach (object x in Ai.List(content)) if (Str(x, "type") == "tool_use" && (Str(x, "name") == "AskUserQuestion" || Str(x, "name") == "ExitPlanMode") && Str(x, "id") != null) s.Open[Str(x, "id")] = ""; Say(s, false, Text(content, "|text|"), t); string stop = Str(m, "stop_reason"); s.Last = Ai.Yes(o, "isApiErrorMessage") ? "bad" : stop == "end_turn" || stop == "stop_sequence" || stop == "max_tokens" || stop == "refusal" ? "done" : "busy"; if (s.Last != "busy") s.Open.Clear(); return;
            }
            foreach (object x in Ai.List(content)) if (Str(x, "type") == "tool_result" && Str(x, "tool_use_id") != null) s.Open.Remove(Str(x, "tool_use_id")); if (Ai.Yes(o, "isMeta") || Ai.Yes(o, "isCompactSummary") || Ai.Yes(o, "isVisibleInTranscriptOnly")) return; string text = Text(content, "|text|"); if (text.TrimStart().StartsWith("[Request interrupted by user")) { s.Last = "done"; s.Open.Clear(); return; } text = Mine(text); if (text != "") s.Open.Clear(); Say(s, true, text, t); s.Last = "busy";
        }
        /// ~/.codex/sessions/<year>/<month>/<day>/rollout-<date>-<session>.jsonl: each line has a time, a type and a payload.
        static void Codex(Seat s, object o, DateTime t)
        {
            object p = Ai.Get(o, "payload"); string kind = Str(o, "type"), what = Str(p, "type"); if (!(p is Dictionary<string, object>)) return; if (kind == "session_meta") { s.Known = true; s.Cwd = Str(p, "cwd") ?? s.Cwd; s.Child |= Ai.Get(Ai.Get(p, "source"), "subagent") != null || Str(p, "thread_source") == "subagent"; return; } if (kind == "turn_context") { s.Cwd = Str(p, "cwd") ?? s.Cwd; return; }
            if (kind == "event_msg") { if (what == "task_started" || what == "turn_started") { Beat(s, t); s.Last = "busy"; } else if (what == "task_complete" || what == "turn_complete") { Beat(s, t); s.Last = Ai.Get(p, "error") != null ? "bad" : "done"; s.Open.Clear(); } else if (what == "turn_aborted") { Beat(s, t); s.Last = "done"; s.Open.Clear(); } return; }
            if (kind != "response_item") return; Beat(s, t); string call = Str(p, "call_id"); if (what == "function_call" && Str(p, "name") == "request_user_input" && call != null) s.Open[call] = ""; else if (what == "function_call_output" && call != null) s.Open.Remove(call); if (what != "message") return; string who = Str(p, "role"); if (who == "user") Say(s, true, Mine(Text(Ai.Get(p, "content"), "|input_text|text|")), t); else if (who == "assistant") Say(s, false, Text(Ai.Get(p, "content"), "|output_text|text|"), t);
        }
        /// <app data>/brain/<conversation>/.system_generated/logs/transcript.jsonl, the place that https://antigravity.google/docs/hooks gives.
        static void Antigravity(Seat s, object o, DateTime t)
        {
            string kind = Str(o, "type"), text = Str(o, "content"); if (kind == null || Ai.Get(o, "step_index") == null) return; if (kind == "SYSTEM_MESSAGE" || kind == "EPHEMERAL_MESSAGE" || kind == "CHECKPOINT" || kind == "CONVERSATION_HISTORY") return; Beat(s, t); s.Open.Clear();
            if (kind == "USER_INPUT") { Match m = Regex.Match(text ?? "", "<USER_REQUEST>(.*?)(?:</USER_REQUEST>|$)", RegexOptions.Singleline); Say(s, true, m.Success ? m.Groups[1].Value : Regex.IsMatch(text ?? "", @"^\s*<[A-Z_]{3,}>") ? "" : text, t); s.Last = "busy"; }
            else if (kind == "PLANNER_RESPONSE") { object[] calls = Ai.List(Ai.Get(o, "tool_calls")); Say(s, false, text, t); foreach (object c in calls) if (Str(c, "name") == "ask_question" || Str(c, "name") == "ask_permission") s.Open["ask"] = ""; if (calls.Length > 0 || !string.IsNullOrEmpty(text)) s.Last = calls.Length > 0 || Str(o, "status") == "RUNNING" ? "busy" : "done"; }
            else s.Last = kind == "ERROR_MESSAGE" ? "bad" : "busy";
        }
        /// Names that live outside the conversations: the one Codex gives to each thread, and the folder of the last conversation of the command line of Antigravity.
        static Dictionary<string, string> Names(string tool)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); string f = tool == "codex" ? Path.Combine(Root("CODEX_HOME", ".codex"), "session_index.jsonl") : tool == "antigravity" ? Path.Combine(User, @".gemini\antigravity-cli\cache\last_conversations.json") : null; if (f == null) return d;
            try { if (File.Exists(f)) foreach (object o in Lines(f, Small, true)) if (tool == "codex") { if (Str(o, "id") != null && Str(o, "thread_name") != null) d[Str(o, "id")] = Str(o, "thread_name"); } else foreach (KeyValuePair<string, object> x in (Dictionary<string, object>)o) if (x.Value is string) d[(string)x.Value] = x.Key; } catch (IOException) { } catch (UnauthorizedAccessException) { } return d;
        }

        // ---- what leaves this computer
        /// Keys, tokens and passwords, by how they begin, by the name in front of them or by looking like nothing a person writes. It would rather hide too much.
        internal static string Mask(string s)
        {
            if (string.IsNullOrEmpty(s)) return s; const string Dots = "••••"; s = Regex.Replace(s, @"-----BEGIN [A-Z ]*PRIVATE KEY.*?(?:-----END [A-Z ]*PRIVATE KEY[A-Z ]*-----|\z)", Dots, RegexOptions.Singleline); s = Regex.Replace(s, @"(\w://[^\s:/@]*:)[^\s@/]+@", "$1" + Dots + "@"); s = Regex.Replace(s, @"\b(Bearer|Basic)\s+(?=\S*\d|\S{20})[\w.~+/=-]{8,}", "$1 " + Dots, RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\b(?:sk|pk|rk)[-_][\w-]{12,}|\b(?:gh[pousr]_|github_pat_|glpat-|xox[a-z]-|xapp-|hf_|npm_|pypi-|shpat_|dop_v1_|AIza|AQ\.|ya29\.|AKIA|ASIA|SG\.)[\w.-]{10,}|\beyJ[\w-]{8,}\.[\w.-]{8,}|\b\d{8,10}:[\w-]{30,}", Dots); s = Regex.Replace(s, @"(--?(?:password|passwd|token|api-?key|secret|senha)[ =]+)\S+", "$1" + Dots, RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"((?:senha|password|passwd|passphrase|pwd|secret|segredo|token|api[_ -]?key|access[_ -]?key|private[_ -]?key|chave|credential|cookie)[\w-]*\\*[""']?\s*(?:[:=]|é\b|is\b)\s*)(?:\\*""[^""\n]{3,}""|'[^'\n]{3,}'|[^\s""',;]{3,})", "$1" + Dots, RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"[A-Za-z0-9+_=-]{32,}", delegate(Match m) { return Regex.IsMatch(m.Value, "[a-z]") && Regex.IsMatch(m.Value, "[A-Z]") && Regex.IsMatch(m.Value, @"\d") || Regex.IsMatch(m.Value, "^[0-9a-fA-F]{40,}$") ? Dots : m.Value; }); return Which.Cover(s);
        }
        static string Short(string s, int most) { s = Regex.Replace(Mask(s ?? ""), @"\s+", " ").Trim(); return s.Length > most ? s.Substring(0, most - 1).TrimEnd() + "…" : s; }
        static Dictionary<string, object> Row(Seat s, Dictionary<string, string> names, DateTime now)
        {
            string title = s.Named, other; if (s.Key != null && names.TryGetValue(s.Key, out other)) if (s.Tool == "codex") title = other; else if (s.Cwd == null) { other = other.TrimEnd('\\', '/'); s.Folder = Short(other.Substring(other.LastIndexOfAny(new char[] { '\\', '/' }) + 1), 60); } title = Short(title ?? s.First, 90); return Ai.Map("id", s.Id, "title", title == "" ? Lang.T("Conversa sem nome") : title, "folder", s.Folder ?? "", "at", Store.Stamp(s.At), "state", s.State(now));
        }
        /// All of them, by tool. state: "on", "none" (nothing in the last days), "new" (files that are not in a form known here) or "missing" (the tool never kept anything on this computer).
        internal static object[] List(DateTime now)
        {
            lock (gate)
            {
                List<object> all = new List<object>(); HashSet<string> live = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (string tool in Tools)
                {
                    bool here = Array.Exists(Roots(tool), Directory.Exists); List<object> rows = new List<object>(); int odd = 0; List<FileInfo> files = here ? Files(tool, now) : new List<FileInfo>(); Dictionary<string, string> names = files.Count == 0 ? new Dictionary<string, string>() : Names(tool); foreach (FileInfo f in files) { if (rows.Count == Most) break; Seat s = Read(tool, f, false); if (s == null) continue; live.Add(s.File); if (s.Child || Crew.Has(s.Key)) continue; if (!s.Known) { odd++; continue; } rows.Add(Row(s, names, now)); }
                    rows.Sort(delegate(object a, object b) { return string.CompareOrdinal(Str(b, "at"), Str(a, "at")); }); all.Add(Ai.Map("tool", tool, "name", Name(tool), "state", !here ? "missing" : rows.Count > 0 ? "on" : odd > 0 ? "new" : "none", "list", rows.ToArray()));
                }
                foreach (string k in new List<string>(kept.Keys)) if (!live.Contains(k)) kept.Remove(k); all.AddRange(Crew.Groups()); return all.ToArray();
            }
        }
        static Seat Find(string id, bool deep) { foreach (Seat s in new List<Seat>(kept.Values)) if (s.Id == id) { FileInfo f = new FileInfo(s.File); return f.Exists ? Read(s.Tool, f, deep) : null; } return null; }
        /// The last messages of one of the listed ones, asked by a code that says nothing about where the file is. null when it is not there.
        internal static Dictionary<string, object> One(string id, bool reply, DateTime now)
        {
            Dictionary<string, object> mine = Crew.One(id, reply); if (mine != null) return mine; lock (gate)
            {
                Seat s = Find(id, true); if (s == null) { List(now); s = Find(id, true); } if (s == null) return null; Dictionary<string, object> r = Row(s, Names(s.Tool), now); r["tool"] = s.Tool; r["name"] = Name(s.Tool); List<object> said = new List<object>(); foreach (string[] x in s.Said) { string t = Mask(x[1]); said.Add(new object[] { x[0] == "me", t.Length > 3000 ? t.Substring(0, 3000) + "…" : t, x[2] }); } r["said"] = said.ToArray(); string why = reply ? Why(s, now) : null; r["can"] = reply && why == null; r["why"] = why; string bad; r["note"] = notes.TryGetValue(s.Id, out bad) ? bad : null; r["going"] = going.Contains(s.Id); return r;
            }
        }
        internal static void Forget() { lock (gate) { kept.Clear(); notes.Clear(); going.Clear(); } }

        // ---- writing to one of them, by the command line of the tool itself
        // Only Claude: claude -p --resume <session>, https://code.claude.com/docs/en/headless. Codex has "codex exec resume", but no documented way to know that the same conversation is open in its app, and two programs in one conversation can lose messages.
        // Nothing here widens what the tool may do: it always starts in the mode that asks for everything, even if the conversation or the settings were in a wider one, and what would need a yes is refused by the tool, because nobody is there to give it.
        static readonly Dictionary<string, string> notes = new Dictionary<string, string>(); static readonly HashSet<string> going = new HashSet<string>();
        /// Runs a program and gives back its exit code and what it wrote. The tests put another one here: the real tools are never opened by a test.
        internal static Func<string, string, string, string, int, KeyValuePair<int, string>> Run = Run_; internal static Func<string, string> Where = Where_;
        /// With administrator rights the tool would get them too.
        internal static Func<bool> Raised = delegate { using (WindowsIdentity i = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); };
        static string Why(Seat s, DateTime now)
        {
            if (s.Tool == "antigravity") return Lang.T("O Antigravity não oferece um jeito oficial de escrever em uma conversa do aplicativo dele. Aqui dá para ler."); if (s.Tool == "codex") return Lang.T("O Codex não informa se a conversa está aberta no computador, e escrever pelos dois lados pode perder mensagens. Aqui dá para ler."); if (s.Key == null || !Regex.IsMatch(s.Key, "^" + Id + "$") || s.Cwd == null || !Path.IsPathRooted(s.Cwd) || !Directory.Exists(s.Cwd)) return Lang.T("Não achei a pasta desta conversa no computador."); if (s.Mode == null) return Lang.T("Não consegui ver com que permissões esta conversa roda. Continue no computador."); if (s.Mode == "plan") return Lang.T("Esta conversa está no modo de planejamento. Continue no computador."); if (going.Contains(s.Id)) return Lang.T("A última mensagem ainda está sendo respondida."); string state = s.State(now); if (state == "wait") return Lang.T("Ela espera uma resposta que só dá para dar no computador."); if (state != "done" && state != "bad") return Lang.T("Só dá para escrever quando a resposta termina."); return (now - s.At).TotalSeconds < 60 ? Lang.T("Acabou de terminar. Espere um minuto para escrever.") : null;
        }
        /// null when it went. The answer comes by the file of the conversation, like all the others.
        internal static string Send(string id, string text, DateTime now)
        {
            Seat s; string exe; text = (text ?? "").Trim(); if (Crew.One(id, false) != null) return Crew.Send(id, text); if (text == "" || text.Length > 4000) return Lang.T("A mensagem precisa ter entre 1 e 4.000 letras."); if (text[0] == '/' || text[0] == '!') return Lang.T("Comandos que começam com / ou ! só no computador."); if (Raised()) return Lang.T("O Box Box está aberto como administrador, e a ferramenta ganharia esse poder. Abra sem isso para escrever daqui.");
            lock (gate) { s = Find(id, true); if (s == null) return Lang.T("Não encontrei esta conversa."); string why = Why(s, now); if (why != null) return why; exe = Where(s.Tool); if (exe == null) return Lang.T("Não encontrei a linha de comando no computador: ") + s.Tool + "."; going.Add(s.Id); notes.Remove(s.Id); }
            Thread t = new Thread(delegate() { string bad; try { bad = Send_(s, exe, text); } catch (Exception e) { bad = e.Message; } lock (gate) { going.Remove(s.Id); if (bad != null) notes[s.Id] = Short(bad, 300); } }); t.IsBackground = true; t.Start(); return null;
        }
        static string Send_(Seat s, string exe, string text)
        {
            // Two programs in the same conversation lose messages of each other, so the tool itself says first which ones are open. Without that answer nothing is sent.
            KeyValuePair<int, string> l = Run(exe, "agents --json", s.Cwd, "", 20000); object[] open = null; try { open = l.Key == 0 ? Ai.Js().DeserializeObject(l.Value.Trim()) as object[] : null; } catch (ArgumentException) { } catch (InvalidOperationException) { } if (open == null) return Lang.T("Não consegui conferir se esta conversa está aberta no computador, então não mandei. Pode faltar atualizar o Claude Code."); foreach (object o in open) if (string.Equals(Str(o, "sessionId"), s.Key, StringComparison.OrdinalIgnoreCase)) return Lang.T("Esta conversa está aberta no computador, então não mandei: escrever pelos dois lados perde mensagens.");
            KeyValuePair<int, string> r = Run(exe, "-p --resume " + s.Key + " --permission-mode default --permission-prompts none --output-format json", s.Cwd, text, Limit); object got = null; try { got = Ai.Js().DeserializeObject(r.Value.Trim()); } catch (ArgumentException) { } catch (InvalidOperationException) { } return r.Key == 0 && !Ai.Yes(got, "is_error") ? null : r.Key == int.MinValue ? Lang.T("Passou de 30 minutos e eu parei.") : Lang.T("O Claude não respondeu: ") + (Str(got, "result") ?? r.Value);
        }
        const int Limit = 1800000;
        /// Only full folders of the PATH and the place where the installer of Claude puts it.
        static string Where_(string tool)
        {
            List<string> l = new List<string>((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')); l.Add(Path.Combine(User, @".local\bin")); foreach (string end in new string[] { ".exe", ".cmd" }) foreach (string x in l) try { string d = x.Trim().Trim('"'); if (d.Length < 3 || d[1] != ':' || d[2] != '\\') continue; string f = Path.Combine(d, tool + end); if (File.Exists(f)) return f; } catch (ArgumentException) { } return null;
        }
        /// What the person wrote goes by the input of the program and never in its line of arguments, so no letter of it can become an option or a command.
        static KeyValuePair<int, string> Run_(string exe, string args, string folder, string input, int limit)
        {
            bool script = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase); ProcessStartInfo i = new ProcessStartInfo(script ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : exe, script ? "/d /s /c \"\"" + exe + "\" " + args + "\"" : args); i.WorkingDirectory = folder; i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardInput = i.RedirectStandardOutput = i.RedirectStandardError = true; i.StandardOutputEncoding = i.StandardErrorEncoding = Encoding.UTF8; StringBuilder said = new StringBuilder(), bad = new StringBuilder();
            using (Leash leash = new Leash()) using (Process p = Process.Start(i))
            {
                bool held = leash.Hold(p); p.OutputDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (said) if (said.Length < 1000000) said.AppendLine(e.Data); }; p.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (said) if (bad.Length < 20000) bad.AppendLine(e.Data); }; p.BeginOutputReadLine(); p.BeginErrorReadLine(); byte[] b = Encoding.UTF8.GetBytes(input); try { p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.BaseStream.Flush(); p.StandardInput.Close(); } catch (IOException) { } // it may have ended before reading
                if (p.WaitForExit(limit)) { leash.Spare(); p.WaitForExit(); lock (said) return new KeyValuePair<int, string>(p.ExitCode, said.ToString().Trim() == "" || p.ExitCode != 0 && bad.Length > 0 ? bad.ToString() : said.ToString()); }
                if (!held) Leash.End(p); lock (said) return new KeyValuePair<int, string>(int.MinValue, said.ToString());
            }
        }
    }
}
