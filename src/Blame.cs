using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Who is using the graphics chip or the processor. A number alone never answers "why": this looks at the programs behind
    /// it, and remembers the last peak, because by the time somebody asks it is usually over.
    public static class Blame
    {
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
        [DllImport("pdh")] static extern uint PdhCloseQuery(IntPtr query);
        /// Percent of the busiest part of the chip, by program, the biggest first. Takes a second. Replaced by the tests.
        internal static Func<List<KeyValuePair<string, double>>> Graphics = Look;
        static List<KeyValuePair<string, double>> Look()
        {
            List<KeyValuePair<string, double>> all = new List<KeyValuePair<string, double>>(); IntPtr q, c; if (PdhOpenQuery(null, IntPtr.Zero, out q) != 0) return all; try
            {
                if (PdhAddEnglishCounter(q, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out c) != 0 || PdhCollectQueryData(q) != 0) return all; Thread.Sleep(900); if (PdhCollectQueryData(q) != 0) return all;
                uint size = 0, n; PdhGetFormattedCounterArray(c, 0x200, ref size, out n, IntPtr.Zero); if (size == 0 || size > 1 << 23) return all; Dictionary<string, double> part = new Dictionary<string, double>(); IntPtr b = Marshal.AllocHGlobal((int)size); try
                {
                    if (PdhGetFormattedCounterArray(c, 0x200, ref size, out n, b) != 0) return all; for (int i = 0; i < n; i++)
                    {
                        if (Marshal.ReadInt32(b, i * 24 + 8) > 1) continue; double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16)); if (v < .5) continue; Match m = Regex.Match(Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * 24)) ?? "", @"^pid_(\d+)_.*?_(eng_\d+)?_?engtype_(.*)$"); if (!m.Success) continue; string k = m.Groups[1].Value + "|" + m.Groups[3].Value; double had; part.TryGetValue(k, out had); part[k] = had + v;
                    }
                }
                finally { Marshal.FreeHGlobal(b); }
                Dictionary<string, double> top = new Dictionary<string, double>(), named = new Dictionary<string, double>(); foreach (KeyValuePair<string, double> x in part) { string id = x.Key.Split('|')[0]; double had; if (!top.TryGetValue(id, out had) || had < x.Value) top[id] = x.Value; } foreach (KeyValuePair<string, double> x in top) { string s = Label(int.Parse(x.Key)); double had; named.TryGetValue(s, out had); named[s] = Math.Min(100, had + x.Value); } foreach (KeyValuePair<string, double> x in named) all.Add(x); all.Sort(delegate(KeyValuePair<string, double> x, KeyValuePair<string, double> y) { return y.Value.CompareTo(x.Value); }); return all;
            }
            finally { PdhCloseQuery(q); }
        }
        /// The name people know. The files of Windows and the engine of the local AI say nothing by themselves.
        internal static string Known(string file, string tells)
        {
            string f = (file ?? "").ToLowerInvariant(); if (f == "llama-server" || f == "ollama" || f == "ollama_llama_server") return Lang.T("um modelo de IA local"); if (f == "dwm") return Lang.T("o desenho das janelas do Windows"); if (f == "boxbox") return "Box Box"; if (f == "system" || f == "") return "Windows"; tells = (tells ?? "").Trim(); return tells.Length > 1 && tells.Length <= 34 && !tells.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? tells : char.ToUpperInvariant(file[0]) + file.Substring(1);
        }
        static string Label(int id) { try { using (Process p = Process.GetProcessById(id)) { string t = null; try { t = p.MainModule.FileVersionInfo.FileDescription; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } catch (System.IO.FileNotFoundException) { } return Known(p.ProcessName, t); } } catch (ArgumentException) { return Lang.T("um programa que já fechou"); } catch (InvalidOperationException) { return Lang.T("um programa que já fechou"); } }

        // ---- the last peak outside a game, kept by the program near the clock
        static readonly object gate = new object(); static string who; static double use; static DateTime at; static Stopwatch last; static int busy;
        internal static void Watch(Stats s)
        {
            if (s.Game == null && s.GpuUse >= 40 && (last == null || last.ElapsedMilliseconds > 8000) && Interlocked.CompareExchange(ref busy, 1, 0) == 0) { last = Stopwatch.StartNew(); double seen = s.GpuUse; ThreadPool.QueueUserWorkItem(delegate { try { List<KeyValuePair<string, double>> l = Graphics(); if (l.Count > 0 && l[0].Value >= 15) lock (gate) { who = l[0].Key; use = Math.Max(seen, l[0].Value); at = DateTime.Now; } } finally { busy = 0; } }); }
            lock (gate) if (who != null && (DateTime.Now - at).TotalMinutes < 15) { s.Peak = who; s.PeakUse = use; s.PeakTime = Store.Stamp(at); }
        }
        const string Why = @" (?:por ?que|pq|porq|porque|quem|o que|oq|que programa|qual programa|qual app|qual o motivo|motivo|why|what|who) ", Work = @" (?:uso|usa|usam|usando|usou|alt[oa]|quente|chei[oa]|100|talo|puxando|consumindo|consumo|comendo|gastando|ocupando|pesando|trabalhando|esquentando|esquentou|tanto|tanta|barulho|using|high|hot|usage) ";
        /// Is it asking for the reason, and not for the number? "gpu", "cpu" or null.
        internal static string Asked(string all)
        {
            string[] w = all.Trim().Split(' '); if (w.Length > 14 || !Regex.IsMatch(" " + string.Join(" ", w, 0, Math.Min(4, w.Length)) + " ", Why) || !Regex.IsMatch(all, Work) || Regex.IsMatch(all, " (?:amd|nvidia|intel|radeon|rtx|gtx|comprar|compro|compra|preco|amigo|amiga|dele|dela|melhor|jogos) ")) return null; /* the reason comes first in a question; "compra um notebook porque..." is something else */ if (Regex.IsMatch(all, " (?:placa|gpu|video) ")) return "gpu"; return Regex.IsMatch(all, " (?:processador|cpu|pc|computador|notebook) ") ? "cpu" : null;
        }
        internal static Reply Answer(string all, Around a)
        {
            string what = Asked(all); if (what == null) return null; Stats s = a.Stats; Reply r = new Reply(Lang.T("Vendo quem está usando…")); r.Mood = Mood.Thinking; DateTime now = a.Now; r.Later = delegate { return what == "gpu" ? Chip(s, Graphics(), now) : Processor(s, Checkup.Heavy(null)); }; return r;
        }
        static string N(double v) { return v.ToString("0", Lang.Culture); }
        static string Names(List<KeyValuePair<string, double>> l) { return Talk.List(l.ConvertAll<string>(delegate(KeyValuePair<string, double> x) { return x.Key + " (" + N(x.Value) + "%)"; })); }
        internal static string Chip(Stats s, List<KeyValuePair<string, double>> l, DateTime now)
        {
            l = l.FindAll(delegate(KeyValuePair<string, double> x) { return x.Value >= 5; }); if (l.Count > 3) l = l.GetRange(0, 3); string hot = s.GpuTemp >= 82 ? Lang.T(" Ela está a ") + N(s.GpuTemp) + " °C." : "";
            if (s.Game != null) return Lang.T("Quem usa é o jogo, ") + (s.Name ?? s.Game) + "." + (s.GpuUse >= 90 ? Lang.T(" Perto de 100% é o esperado em jogo: a placa está rendendo tudo e não fica esperando o processador.") : "") + hot;
            if (l.Count > 0) return Lang.T("Agora quem usa a placa é ") + Names(l) + "." + (l[0].Value >= 40 ? Lang.T(" Fechando, o uso cai.") : "") + hot;
            if (s.Peak != null) { DateTime t = Store.Time(s.PeakTime); return Lang.T("Agora a placa está livre. O pico foi ") + Clock.When(t, now) + Lang.T(", com ") + N(s.PeakUse) + Lang.T("%, e quem usava era ") + s.Peak + "." + hot; }
            return Lang.T("Agora nada está usando a placa. Se havia um pico, já passou, e eu não vi de quem era.") + hot;
        }
        internal static string Processor(Stats s, List<Eater> l)
        {
            l = new List<Eater>(l); l.RemoveAll(delegate(Eater e) { return e.Cpu < 2; }); l.Sort(delegate(Eater x, Eater y) { return y.Cpu.CompareTo(x.Cpu); }); if (l.Count > 3) l.RemoveRange(3, l.Count - 3); string hot = s.CpuTemp >= 85 ? Lang.T(" Ele está a ") + N(s.CpuTemp) + " °C." : ""; if (l.Count == 0) return Lang.T("Nenhum programa seu está pesando no processador agora.") + hot;
            return Lang.T("Quem mais usa o processador agora: ") + Names(l.ConvertAll<KeyValuePair<string, double>>(delegate(Eater e) { return new KeyValuePair<string, double>(Known(e.Name, e.Label), e.Cpu); })) + "." + hot;
        }
        /// For the conversation with an AI and for "como está o PC": the reason next to the number.
        internal static string Tell(Stats s, DateTime now) { if (s.Game != null || s.Peak == null) return ""; DateTime t = Store.Time(s.PeakTime); return s.GpuUse >= 40 && (now - t).TotalSeconds < 40 ? Lang.T(" Quem usa a placa: ") + s.Peak + "." : ""; }
    }
}
