using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// The second reading. The model that writes while somebody speaks cannot see what comes next, and misses short words; when the sentence
    /// ends, this one hears all of it again at once, knowing the names of the programs of this computer. On the processor, with the same library.
    internal sealed class Again : IDisposable
    {
        const string From = "https://huggingface.co/csukuangfj/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8/resolve/1b9656b62082e659d631466eedad15e7fa75b2e0/"; internal const string Id = "releitura";
        internal static readonly string[][] Files = {
            new string[] { "tokens.txt", From + "tokens.txt", "93939", "d58544679ea4bc6ac563d1f545eb7d474bd6cfa467f0a6e2c1dc1c7d37e3c35d" },
            new string[] { "joiner.int8.onnx", From + "joiner.int8.onnx", "6355277", "cbd02f3696e9944970111fb439d9c3fd365a80374565f13f2b9c7007d253fc98" },
            new string[] { "decoder.int8.onnx", From + "decoder.int8.onnx", "11845274", "0222a86147299d4dee90edf95b6d13827edb42ad8b7c9cf0b2582f030937c0b5" },
            new string[] { "encoder.int8.onnx", From + "encoder.int8.onnx", "653312901", "75746d7d8c3c386eb12e4a853f97bc821c577f2635aba078777ed3466c5dfd2f" } };
        internal static string Folder { get { return Path.Combine(Parcel.Home, Id); } } internal static long Bytes { get { long n = 0; foreach (string[] f in Files) n += long.Parse(f[2]); return n; } }
        internal static bool Here { get { foreach (string[] f in Files) { FileInfo i = new FileInfo(Path.Combine(Folder, f[0])); if (!i.Exists || i.Length != long.Parse(f[2])) return false; } return true; } }
        internal static bool Erase() { try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        /// null when it worked; otherwise what went wrong. What came stays, and the next time goes on from there.
        internal static string Fetch(Action<double> done, Func<bool> stop)
        {
            try
            {
                long all = Bytes, before = 0, free = Gguf.Free(); if (free >= 0 && free < all + (1L << 30)) return Lang.T("Falta espaço no disco: preciso de ") + Drawer.Size(all + (1L << 30)) + "."; Directory.CreateDirectory(Folder);
                foreach (string[] f in Files) { long from = before; string no = Gguf.Fetch(f[1], Path.Combine(Folder, f[0]), long.Parse(f[2]), f[3], delegate(long n) { done((double)(from + n) / all); }, stop); if (no != null) return no; before += long.Parse(f[2]); } State(null); return null;
            }
            catch (System.Net.WebException) { return Lang.T("A internet caiu no meio. O que já veio está guardado: é só continuar."); } catch (IOException x) { return Lang.T("Não consegui gravar: ") + x.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }

        // ---- the settings of the library for whole sentences, in the order of its header (sherpa-onnx 2.0.4, c-api.h). What this program does not use is only room.
        [StructLayout(LayoutKind.Explicit, Size = 640)] struct Setup
        {
            [FieldOffset(0)] public int Rate; [FieldOffset(4)] public int Features; [FieldOffset(8)] public IntPtr Encoder; [FieldOffset(16)] public IntPtr Decoder; [FieldOffset(24)] public IntPtr Joiner;
            [FieldOffset(104)] public IntPtr Tokens; [FieldOffset(112)] public int Threads; [FieldOffset(120)] public IntPtr Provider; [FieldOffset(128)] public IntPtr Kind;
            [FieldOffset(544)] public IntPtr Method; [FieldOffset(552)] public int Paths; [FieldOffset(560)] public IntPtr Hot; [FieldOffset(568)] public float HotScore;
        }
        internal static string Shape { get { return Marshal.SizeOf(typeof(Setup)) + " " + Marshal.OffsetOf(typeof(Setup), "Tokens") + " " + Marshal.OffsetOf(typeof(Setup), "Method") + " " + Marshal.OffsetOf(typeof(Setup), "Hot"); } }
        const string D = "sherpa-onnx-c-api"; const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxCreateOfflineRecognizer(ref Setup s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOfflineRecognizer(IntPtr r);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxCreateOfflineStream(IntPtr r); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOfflineStream(IntPtr s);
        [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxAcceptWaveformOffline(IntPtr s, int rate, float[] x, int n); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDecodeOfflineStream(IntPtr r, IntPtr s);
        [DllImport(D, CallingConvention = C)] static extern IntPtr SherpaOnnxGetOfflineStreamResult(IntPtr s); [DllImport(D, CallingConvention = C)] static extern void SherpaOnnxDestroyOfflineRecognizerResult(IntPtr x);
        IntPtr rec; Again() { }
        /// The folder of work is changed for a moment because the library opens files by short names; whoever calls holds the same door as the other model.
        static Again Open(ICollection<string> names)
        {
            List<string> lines = Hints(names, File.ReadAllLines(Path.Combine(Folder, "tokens.txt"), Encoding.UTF8)); File.WriteAllText(Path.Combine(Folder, "dicas.txt"), string.Join("\n", lines.ToArray()) + "\n", new UTF8Encoding(false));
            Again a = new Again(); List<IntPtr> texts = new List<IntPtr>(); Func<string, IntPtr> text = delegate(string t) { IntPtr p = Marshal.StringToHGlobalAnsi(t); texts.Add(p); return p; }; Setup s = new Setup(); s.Rate = Hearer.Rate; s.Features = 80; s.Encoder = text("encoder.int8.onnx"); s.Decoder = text("decoder.int8.onnx"); s.Joiner = text("joiner.int8.onnx"); s.Tokens = text("tokens.txt"); s.Threads = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)); s.Provider = text("cpu"); s.Kind = text("nemo_transducer"); s.Method = text("modified_beam_search"); s.Paths = 4; if (lines.Count > 0) { s.Hot = text("dicas.txt"); s.HotScore = 3; }
            string was = Directory.GetCurrentDirectory(); try { Directory.SetCurrentDirectory(Folder); a.rec = SherpaOnnxCreateOfflineRecognizer(ref s); } finally { Directory.SetCurrentDirectory(was); foreach (IntPtr p in texts) Marshal.FreeHGlobal(p); } return a.rec == IntPtr.Zero ? null : a;
        }
        string Hear(float[] x)
        {
            IntPtr s = SherpaOnnxCreateOfflineStream(rec); try { SherpaOnnxAcceptWaveformOffline(s, Hearer.Rate, x, x.Length); SherpaOnnxDecodeOfflineStream(rec, s); IntPtr r = SherpaOnnxGetOfflineStreamResult(s); if (r == IntPtr.Zero) return ""; try { IntPtr p = Marshal.ReadIntPtr(r); return p == IntPtr.Zero ? "" : Keen.Read(p).Trim(); } finally { SherpaOnnxDestroyOfflineRecognizerResult(r); } } finally { SherpaOnnxDestroyOfflineStream(s); }
        }
        public void Dispose() { if (rec != IntPtr.Zero) SherpaOnnxDestroyOfflineRecognizer(rec); rec = IntPtr.Zero; }

        /// The library reads ":", "#" and "@" as commands of its own, so a name with one of them stays out too.
        /// The names as the model writes them: in the pieces of its own list, the longest first. One that it has no pieces for stays out.
        internal static List<string> Hints(ICollection<string> names, string[] list)
        {
            HashSet<string> parts = new HashSet<string>(); foreach (string l in list) { int at = l.LastIndexOf(' '); if (at > 0) parts.Add(l.Substring(0, at)); } List<string> all = new List<string>(); foreach (string n in names)
            {
                string left = "\u2581" + Regex.Replace(n.Trim(), @"\s+", "\u2581"); if (left.Length < 4 || left.Length > 26 || Regex.IsMatch(n, @"\d{3}|[()\[\]:#@]")) continue; List<string> made = new List<string>(); while (left != "") { int k = Math.Min(16, left.Length); while (k > 0 && !parts.Contains(left.Substring(0, k))) k--; if (k == 0) break; made.Add(left.Substring(0, k)); left = left.Substring(k); } string one = string.Join(" ", made.ToArray()); if (left == "" && !all.Contains(one)) all.Add(one); if (all.Count >= 200) break;
            }
            return all;
        }
        static readonly string[] Russian = { "а|a", "б|b", "в|v", "г|g", "д|d", "е|e", "и|i", "й|i", "к|k", "л|l", "м|m", "н|n", "о|o", "п|p", "р|r", "с|s", "т|t", "у|u", "ф|f", "ч|tch", "ш|ch" };
        /// It knows 25 languages, and one short word said alone may come in the letters of another one: "Пара" is "para".
        internal static string Latin(string s) { if (!Regex.IsMatch(s ?? "", "[\u0400-\u04FF]")) return s ?? ""; s = s.ToLowerInvariant(); foreach (string r in Russian) s = s.Replace(r.Substring(0, 1), r.Substring(2)); return Regex.IsMatch(s, "[\u0370-\u04FF]") ? "" : Talk.Upper(s); }
        internal static Func<string, bool> Mine; // does this begin with the name, and ask for something?
        /// Which of the two readings stands. The first was silent: only something that is clearly an order or an answer, because noise makes words too.
        internal static string Pick(string old, string fresh)
        {
            fresh = Latin(fresh).Trim().TrimEnd('.', ' '); old = (old ?? "").Trim(); if (Regex.Replace(fresh, @"[^\p{L}\p{Nd}]", "") == "") return old; if (old == "") return Cues.Stop(fresh) || Reflex.Plan(fresh) != null || Mine != null && Mine(fresh) || Regex.IsMatch(Talk.Plain(fresh).Trim(), "^(?:sim|nao|pode|isso|continua|yes|no)$") ? fresh : ""; Func<string, string> letters = delegate(string t) { return Regex.Replace(Talk.Plain(t), "[^a-z0-9]", ""); };
            bool more = Talk.Words(fresh).Count >= 3 && letters(fresh).Length >= letters(old).Length * 1.6; /* noise makes the first reading lose words, and not invent them */ return more || Sound.Alike(letters(old), letters(fresh)) >= .4 || Reflex.Acts(fresh) && !Reflex.Acts(old) ? fresh : old;
        }

        // ---- opened when somebody speaks, and given back when nobody does: it takes about 700 MB of memory
        static readonly object door = new object(); static Again one; static bool opening, slow; static DateTime used; internal static Func<string, bool> Wanted; // is this sentence worth reading again? null: never
        internal static bool Can { get { return Wanted != null && !slow && !Resting(DateTime.UtcNow) && Here; } }
        /// It did not open, which may be only a moment without memory or an antivirus holding the file: it is tried again, each time after a longer rest. The window is another program, so what happened is written beside the model for it to tell.
        static int failed; static DateTime next; static string Note_ { get { return Path.Combine(Folder, "estado.txt"); } }
        internal static bool Resting(DateTime now) { lock (door) return failed > 0 && now < next && next - now < TimeSpan.FromHours(2); }
        internal static void Opened(bool ok, DateTime now) { lock (door) { failed = ok ? 0 : failed + 1; next = now.AddMinutes(failed <= 1 ? 1 : failed == 2 ? 5 : failed == 3 ? 15 : 60); } State(ok ? null : "fechada"); }
        static void State(string s) { try { if (s == null) File.Delete(Note_); else File.WriteAllText(Note_, s); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// For the settings: why it is not reading again now, null when nothing is wrong.
        internal static string Trouble { get { try { string s = File.Exists(Note_) ? File.ReadAllText(Note_).Trim() : ""; return s == "fechada" ? Lang.T("Não abriu da última vez, então vale a primeira leitura. Tento de novo sozinho quando você falar. Se continuar, apague e baixe de novo.") : s == "lenta" ? Lang.T("Este computador demora demais para reler, então vale a primeira leitura. Tento de novo quando o microfone for ligado outra vez.") : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } } }
        internal static Func<bool> Soon; // is something for this program expected now, before any word?
        /// Only for what may be for this program: a door that slams or the television do not bring 700 MB to the memory, nor keep them there. text: what was understood so far.
        internal static bool Worth(string text) { Func<string, bool> want = Wanted; Func<bool> soon = Soon; return text == "" ? soon != null && soon() : want != null && want(text); }
        internal static void Warm(string text)
        {
            if (!Can || !Worth(text)) return; lock (door) { used = DateTime.UtcNow; if (one != null || opening || Monitor.Free() < 2.5) return; opening = true; } ThreadPool.QueueUserWorkItem(delegate { Again a = null; try { List<string> names = new List<string> { "Box Box", "overlay", "Paint", "Steam" }; names.AddRange(Doubt.Own); foreach (string[] n in Apps.All) names.Add(n[0]); lock (Keen.Door) a = Open(names); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } lock (door) { one = a; opening = false; } Opened(a != null, DateTime.UtcNow); });
        }
        /// Called now and then by whoever listens, in the thread that reads with it. game: one opened, and the memory is for it now, whatever was read a moment ago.
        internal static void Tidy(bool game) { Again a = null; lock (door) if (one != null && (game || (DateTime.UtcNow - used).TotalMinutes > 3)) { a = one; one = null; } if (a != null) a.Dispose(); }
        /// For the tests: is it in the memory, and one that opens nothing.
        internal static bool Held { get { lock (door) return one != null; } } internal static void Pretend() { lock (door) { one = new Again(); used = DateTime.UtcNow; } }
        /// The sentence again. It is measured each time: on a computer where it would make the person wait, it is not used any more.
        internal static string Read(string old, List<float[]> sound)
        {
            Func<string, bool> want = Wanted; if (!Can || !want(old)) return old; if (old != "") Warm(old); Again a = null; for (int i = 0; i < 24; i++) { bool soon; lock (door) { a = one; soon = opening; } if (a != null || !soon) break; Thread.Sleep(50); } /* a little patience: it began to open at the first words */ if (a == null) return old; int n = 0; foreach (float[] f in sound) n += f.Length; float[] x = new float[n + Hearer.Rate / 2]; int at = 0; foreach (float[] f in sound) { f.CopyTo(x, at); at += f.Length; }
            Stopwatch t = Stopwatch.StartNew(); string fresh = Latin(a.Hear(x)); used = DateTime.UtcNow; if (t.Elapsed.TotalSeconds > Math.Max(1.5, n * .6 / Hearer.Rate)) { if (++late >= 3) { slow = true; State("lenta"); } } else late = 0; string kept = Pick(old, fresh); if (kept != old) kept = Doubt.Blend(old, kept, Doubt.Known); if (old != "" && Third != null && Doubt.Differ(old, kept)) kept = Doubt.Vote(old, kept, Third()); Doubt.Read(old, fresh, kept); return kept;
        }
        static int late; [ThreadStatic] internal static Func<string> Third; // what the small model writes of the same sentence, asked only when the other two do not agree
    }
}
