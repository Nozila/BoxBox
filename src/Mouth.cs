using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// The real voice: Qwen3-TTS, an open model of Alibaba (Apache 2.0), run by the same engine as the models that talk. Everything happens on this computer.
    /// It reads whole passages at once, because the tone comes from the meaning, and the sound comes out while the rest is still being made.
    public static class Mouth
    {
        public const string Id = "voz-real"; internal static string Channel = "BoxBox.Voz"; public static readonly Berth Seat = new Berth(delegate { return Channel; });
        public static readonly Gguf Pack = Make(); static Gguf Make()
        {
            Gguf g = new Gguf(); g.Id = Id; g.Name = "Qwen3-TTS 1.7B"; g.By = "Alibaba"; g.Repo = "ggml-org/Qwen3-TTS-12Hz-1.7B-Base-GGUF"; g.Rev = "ca27d74bc954b73dadab5b71ca265d87fc861a7c"; g.where = Parcel.Home;
            g.Files = new List<Slab> { new Slab { Name = "Qwen3-TTS-12Hz-1.7B-Base-Q4_K_M.gguf", Bytes = 1035965280, Print = "8d18c94acb2addd042f97da63c98be144eafa76d0d9495177eab65130cf85129" }, new Slab { Name = "mmproj-Qwen3-TTS-12Hz-1.7B-Base-Q8_0.gguf", Bytes = 446422912, Print = "6fd65188839bcd6ecc91b277ad471e22a0edfada4699a0fe82f1165c18cfcce2", Eyes = true } }; return g;
        }
        /// Id, name, how it sounds and, in percent, how much it is raised for all to come out equally loud, measured in the same text. Each has a sample inside this program. Nobody recorded them: they were made by a computer, from a description.
        public static readonly string[][] Voices = { new string[] { "clara", "Clara", Lang.T("elegante e calma"), "120" }, new string[] { "nina", "Nina", Lang.T("rouca e próxima"), "165" }, new string[] { "lia", "Lia", Lang.T("jovem e doce"), "185" }, new string[] { "davi", "Davi", Lang.T("de podcast, tranquila"), "180" }, new string[] { "otto", "Otto", Lang.T("grave, de cinema"), "145" }, new string[] { "theo", "Theo", Lang.T("jovem e animada"), "130" } };
        public static string[] Voice(string id) { if (id == Own.Id && Own.Here) return Own.Actor; return Array.Find(Voices, delegate(string[] v) { return v[0] == id; }) ?? Voices[0]; }
        public static bool Here { get { return Motor.Here && Pack.Here; } }
        public static long Bytes { get { return Pack.Bytes + (Motor.Here ? 0 : Motor.Kit.Bytes); } }
        public static string Fetch(Action<double> done, Func<bool> stop)
        {
            double part = Motor.Here ? 0 : (double)Motor.Kit.Bytes / Bytes; string bad = Motor.Here ? null : Motor.Fetch(delegate(double p) { done(p * part); }, stop); return bad ?? Pack.Fetch(delegate(double p) { done(part + p * (1 - part)); }, stop);
        }
        public static bool Erase() { Seat.Stop(); for (int i = 0; ; i++) { if (Pack.Erase()) return true; if (i == 20) return false; Thread.Sleep(150); } }

        // ---- the engine
        public const double Needs = 3.6; // GB of video memory, measured while it speaks
        internal static string Arguments(int port) { return "-m \"" + Pack.At(Pack.Files[0]) + "\" --mmproj \"" + Pack.At(Pack.Files[1]) + "\" --host 127.0.0.1 --port " + port + " -np 1 -c 2048" + (Motor.Calm() ? Motor.Off : " -ngl 99") + " --no-ui --offline"; }
        /// Free memory of the graphics chip, in GB, or -1 when Windows does not say. The first reading of the counters is always empty.
        internal static Func<double> Room = delegate { try { using (Adapter a = new Adapter()) { Stats s = new Stats(); for (int i = 0; i < 3 && s.VideoTotal <= 0; i++) { a.Read(s); Thread.Sleep(60); } return s.VideoTotal <= 0 ? -1 : s.VideoTotal - s.VideoUsed; } } catch (Exception) { return -1; } };
        /// The processor alone takes longer than the speech itself, so without a graphics chip with room this voice stays quiet and the one of Windows speaks. With a game open too: the chip belongs to the game.
        internal static int Serve(string folder) { double free = -1; return Seat.Run(Id, !Here || (free = Room()) < Needs ? null : new Func<int, string>(Arguments), delegate { return false; }, !Here ? Lang.T("Os arquivos da voz não estão mais aqui. Baixe de novo em Ajustes, Voz e IA.") : free < 0 ? Lang.T("O Windows não informou a memória da placa de vídeo.") : Lang.T("A placa de vídeo está com ") + free.ToString("0.0", Lang.Culture) + Lang.T(" GB livres, e esta voz precisa de ") + Needs.ToString("0.0", Lang.Culture) + " GB."); }
        /// Loads it before the first sentence is asked, so that the answer does not wait.
        public static void Warm(Habits h) { if (h.Voice != "real" || h.Mode == "quiet" || !Here || Seat.Model == Id) return; string[] who = Voice(h.Actor); ThreadPool.QueueUserWorkItem(delegate { if (!Motor.Playing()) try { Seat.Ready(Id, delegate { return Here; }); Ask("Oi.", who, delegate { return true; }, null); Seat.Touch(); } catch (AiError) { } catch (WebException) { } catch (IOException) { } }); }

        // ---- speaking
        /// Why the last try did not come out, null when it did.
        public static string Trouble;
        /// False when it could not say anything: whoever asked uses another voice.
        public static bool Say(string text, Habits h)
        {
            Trouble = null; if (!Here) { Trouble = Lang.T("Falta baixar a voz."); return false; } if (Motor.Playing()) { Trouble = Lang.T("Com um jogo aberto, a placa fica com o jogo."); return false; } Speaker_ o = null; bool said = false, over = false; Thread hush = new Thread(delegate() { while (!over) { if (Speech.Stop) { Speaker_ x = o; if (x != null) { x.Hush(); return; } } Thread.Sleep(20); } }); hush.IsBackground = true; hush.Start(); /* the next piece of sound may take a while to arrive, and silence cannot wait for it */ try
            {
                Seat.Ready(Id, delegate { return Here; }); foreach (string p in Pieces(text)) { if (Speech.Stop) break; int up = int.Parse(Voice(h.Actor)[3]) * h.Volume / 100; Ask(p, Voice(h.Actor), delegate(byte[] b, int n, int rate) { if (Speech.Stop) return false; if (o == null) o = new Speaker_(rate, up); if (n > 0) said = true; o.Write(b, n); while (o.Waiting > 6000 && !Speech.Stop) Thread.Sleep(40); return !Speech.Stop; }, null); Seat.Touch(); }
            }
            catch (AiError) { Trouble = Seat.Trouble; if (string.IsNullOrEmpty(Trouble)) Trouble = Lang.T("A voz não abriu."); } catch (WebException) { Trouble = Lang.T("A voz parou no meio."); } catch (IOException e) { Trouble = e.Message; }
            finally { over = true; if (o != null) { while (o.Waiting > 0 && !Speech.Stop) Thread.Sleep(30); o.Dispose(); } if (said) Seat.Touch(); } return said;
        }
        /// One passage. take gets the sound as it is made, 16 bits and one channel, and answers false to give up.
        internal static bool Ask(string text, string[] voice, Func<byte[], int, int, bool> take, string address)
        {
            Dictionary<string, object> d = new Dictionary<string, object>(); d["input"] = text; d["lang"] = Lang.En ? "en" : "pt"; d["response_format"] = "pcm16"; d["stream"] = true; d["seed"] = 5; d["speaker_ref_b64"] = Sample(voice[0]);
            byte[] body = Encoding.UTF8.GetBytes(Ai.Js().Serialize(d)); HttpWebRequest q = (HttpWebRequest)WebRequest.Create((address ?? Seat.Address) + "tts"); q.Method = "POST"; q.ContentType = "application/json"; q.Proxy = null; q.Timeout = 60000; q.ReadWriteTimeout = 30000; q.ServicePoint.Expect100Continue = false; if (address == null) q.Headers["Authorization"] = "Bearer " + Seat.Key; q.ContentLength = body.Length; using (Stream s = q.GetRequestStream()) s.Write(body, 0, body.Length);
            using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) using (Stream s = r.GetResponseStream())
            {
                Match m = Regex.Match(r.ContentType ?? "", @"rate=(\d+)"); int rate = m.Success ? int.Parse(m.Groups[1].Value) : 24000, n, odd = 0; byte[] b = new byte[16384]; while ((n = s.Read(b, odd, b.Length - odd)) > 0) { n += odd; odd = n & 1; byte left = b[n - 1]; if (!take(b, n - odd, rate)) { q.Abort(); return false; } if (odd == 1) b[0] = left; } return true;
            }
        }
        static readonly Dictionary<string, string> samples = new Dictionary<string, string>();
        internal static string Sample(string voice)
        {
            if (voice == Own.Id) return Own.Box.Now.Sound ?? Sample(Voices[0][0]);
            string name = "voz-" + voice + ".wav"; lock (samples) { string s; if (samples.TryGetValue(name, out s)) return s; using (Stream r = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (MemoryStream m = new MemoryStream()) { r.CopyTo(m); s = Convert.ToBase64String(m.ToArray()); } samples[name] = s; return s; }
        }

        // ---- what to say
        /// The passages, in words. The first is short, so that the sound starts soon, but long enough to cover the time the next one takes. The others go whole, for the tone to follow the idea.
        internal static List<string> Pieces(string text)
        {
            List<string> l = new List<string>(); string now = ""; foreach (string raw in Regex.Split(text ?? "", @"(?<=[.!?…])\s+")) foreach (string x in Short(raw.Trim())) { if (!Regex.IsMatch(x, @"[\p{L}\p{N}]")) continue; if (now.Length >= (l.Count == 0 ? First : 260) || now.Length + x.Length > 380 && now != "") { l.Add(now); now = ""; } now += (now == "" ? "" : " ") + x; }
            if (now.Length > 0 && now.Length < First && l.Count > 0 && l[l.Count - 1].Length + now.Length < 420) l[l.Count - 1] += " " + now; else if (now != "") l.Add(now); return l.ConvertAll<string>(Aloud);
        }
        const int First = 38;
        /// A sentence too long is cut at a comma.
        static List<string> Short(string s) { List<string> l = new List<string>(); while (s.Length > 360) { int at = s.LastIndexOfAny(new char[] { ',', ';', ':' }, 340); if (at < 80) at = s.LastIndexOf(' ', 340); if (at < 80) break; l.Add(s.Substring(0, at + 1).Trim()); s = s.Substring(at + 1).Trim(); } l.Add(s); return l; }

        // ---- numbers and signs in words, because the voice reads better what is written the way it is said
        static readonly string[] ones = "zero um dois três quatro cinco seis sete oito nove dez onze doze treze catorze quinze dezesseis dezessete dezoito dezenove".Split(' '), tens = "  vinte trinta quarenta cinquenta sessenta setenta oitenta noventa".Split(' '), hundreds = " cento duzentos trezentos quatrocentos quinhentos seiscentos setecentos oitocentos novecentos".Split(' '), months = "janeiro fevereiro março abril maio junho julho agosto setembro outubro novembro dezembro".Split(' ');
        internal static string Number(long n, bool she)
        {
            if (n < 0) return "menos " + Number(-n, she); if (n >= 1000000000) return Digits(n.ToString()); if (n >= 1000000) { long m = n / 1000000, r = n % 1000000; return Number(m, false) + (m == 1 ? " milhão" : " milhões") + (r == 0 ? "" : (r <= 100 || r % 100000 == 0 ? " e " : " ") + Number(r, she)); }
            if (n >= 1000) { long m = n / 1000, r = n % 1000; return (m == 1 ? "mil" : Number(m, she) + " mil") + (r == 0 ? "" : (r <= 100 || r % 100 == 0 ? " e " : " ") + Number(r, she)); } if (n == 100) return "cem"; if (n > 100) { string h = hundreds[n / 100]; if (she && n >= 200) h = h.Replace("tos", "tas"); return h + (n % 100 == 0 ? "" : " e " + Number(n % 100, she)); }
            if (n >= 20) return tens[n / 10] + (n % 10 == 0 ? "" : " e " + Number(n % 10, she)); return she && n == 1 ? "uma" : she && n == 2 ? "duas" : ones[n];
        }
        static string Digits(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s) if (c >= '0' && c <= '9') b.Append(b.Length > 0 ? " " : "").Append(ones[c - '0']); return b.ToString(); }
        static bool She(string next) { next = Talk.Plain(next); return next.Length > 2 && (next.EndsWith("a") || next.EndsWith("as") || next.EndsWith("oes") || next.EndsWith("ades") || next.EndsWith("vezes") || next.EndsWith("agens")) && !Regex.IsMatch(next, "^(?:dias?|(?:pro|sis|te|gra|progra|dra|poe|esque|ma|cli|pla|idio)(?:blema|tema|ma|pa|neta)s?|gramas?|programas?|sistemas?|mapas?|aviões|milhoes|bilhoes)$"); }
        static readonly string[][] Units = { new string[] { "GHz", "gigahertz" }, new string[] { "MHz", "megahertz" }, new string[] { "Hz", "hertz" }, new string[] { "GB", "gigas" }, new string[] { "MB", "megas" }, new string[] { "TB", "teras" }, new string[] { "km/h", "quilômetros por hora" }, new string[] { "km", "quilômetros" }, new string[] { "kg", "quilos" }, new string[] { "cm", "centímetros" }, new string[] { "ms", "milissegundos" }, new string[] { "min", "minutos" }, new string[] { "ml", "mililitros" }, new string[] { "W", "watts" }, new string[] { "°C", "graus" }, new string[] { "°", "graus" }, new string[] { "%", "por cento" }, new string[] { "FPS", "quadros por segundo" } };
        static readonly string[][] Signs = { new string[] { "CPU", "processador" }, new string[] { "GPU", "placa de vídeo" }, new string[] { "SSD", "ésse ésse dê" }, new string[] { "PC", "pê cê" }, new string[] { "IA", "i á" }, new string[] { "USB", "u ésse bê" }, new string[] { "FPS", "quadros por segundo" }, new string[] { "GTA VI", "gê tê á seis" }, new string[] { "BF6", "Battlefield seis" }, new string[] { "RTX", "érre tê xis" }, new string[] { "PDF", "pê dê éfe" }, new string[] { "vs", "contra" }, new string[] { "etc", "etcétera" } };
        internal static string Aloud(string s)
        {
            if (Lang.En) return Regex.Replace(s.Replace("*", "").Replace("#", "").Replace("_", " "), @"\s+", " ").Trim(); // the voice reads English numbers well as they are
            s = s.Replace('\u00A0', ' ').Replace("\u2060", ""); foreach (string[] x in Signs) s = Regex.Replace(s, @"(?<![\p{L}\d])" + x[0] + @"(?![\p{L}\d])", x[1]); s = Regex.Replace(s, @"(?<!\d)\+?(?:\(\d{2}\) ?)?\d{4,5}-\d{4}(?!\d)", delegate(Match m) { return Digits(m.Value); });
            s = Regex.Replace(s, @"R\$ ?(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{2}))?(?!\d)", delegate(Match m) { long n = long.Parse(m.Groups[1].Value.Replace(".", "")); int c = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0; string a = n == 0 && c > 0 ? "" : Number(n, false) + (n == 1 ? " real" : n >= 1000000 && n % 1000000 == 0 ? " de reais" : " reais"); return a + (c == 0 ? "" : (a == "" ? "" : " e ") + Number(c, false) + (c == 1 ? " centavo" : " centavos")); });
            s = Regex.Replace(s, @"(?<![\d/])(\d{1,2})/(\d{1,2})(?:/(\d{4}))?(?![\d/])", delegate(Match m) { int d = int.Parse(m.Groups[1].Value), n = int.Parse(m.Groups[2].Value); return d < 1 || d > 31 || n < 1 || n > 12 ? m.Value : (d == 1 ? "primeiro" : Number(d, false)) + Lang.T(" de ") + months[n - 1] + (m.Groups[3].Success ? Lang.T(" de ") + Number(long.Parse(m.Groups[3].Value), false) : ""); });
            s = Regex.Replace(s, @"(?<![\d:.,])([01]?\d|2[0-3])(?::|h)([0-5]\d)(?![\d:])", delegate(Match m) { int h = int.Parse(m.Groups[1].Value), n = int.Parse(m.Groups[2].Value); return Number(h, true) + (n == 0 ? h == 1 ? " hora" : Lang.T(" horas") : " e " + Number(n, false)); }); s = Regex.Replace(s, @"(?<![\d:.,])(\d{1,3}) ?h(?![\p{L}\d])", delegate(Match m) { int h = int.Parse(m.Groups[1].Value); return Number(h, true) + (h == 1 ? " hora" : Lang.T(" horas")); });
            s = Regex.Replace(s, @"(\d)[ºo](?![\p{L}\d])|(\d)ª", delegate(Match m) { string[] first = "zero primeiro segundo terceiro quarto quinto sexto sétimo oitavo nono".Split(' '); bool she = m.Groups[2].Success; string w = first[int.Parse((she ? m.Groups[2] : m.Groups[1]).Value)]; return she ? w.Substring(0, w.Length - 1) + "a" : w; });
            s = Regex.Replace(s, @"(?<![\p{L}\d.,])([-−]?)(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d+))?(?: ?(" + string.Join("|", Array.ConvertAll(Units, delegate(string[] u) { return Regex.Escape(u[0]); })) + @")(?![\p{L}\d/]))?(?=( \p{L}+)?)", delegate(Match m)
            {
                string whole = m.Groups[2].Value, unit = m.Groups[4].Success ? Array.Find(Units, delegate(string[] u) { return u[0] == m.Groups[4].Value; })[1] : null, n; if (whole.Length > 1 && whole[0] == '0' || whole.Replace(".", "").Length > 9) n = Digits(whole); else { long v = long.Parse(whole.Replace(".", "")); n = Number(v, unit == null && She(m.Groups[5].Value.Trim())); if (v == 1 && unit != null && !m.Groups[3].Success && unit.EndsWith("s") && unit != "graus") unit = unit.Substring(0, unit.Length - 1); if (v == 1 && unit == "graus" && !m.Groups[3].Success) unit = "grau"; }
                if (m.Groups[3].Success) { string part = m.Groups[3].Value; n += " vírgula " + (part[0] == '0' || part.Length > 2 ? Digits(part) : Number(long.Parse(part), false)); } return (m.Groups[1].Value != "" ? "menos " : "") + n + (unit == null ? "" : " " + unit);
            });
            return Regex.Replace(s.Replace("&", " e ").Replace("+", " mais ").Replace(" = ", " igual a ").Replace(" x ", " por ").Replace("*", "").Replace("#", "").Replace("_", " "), @"\s+", " ").Trim();
        }
    }

    /// Plays sound that is still being made. What is written waits in line; closing it is silence at once.
    sealed class Speaker_ : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
        [DllImport("winmm")] static extern int waveOutOpen(out IntPtr h, uint device, ref Format f, IntPtr call, IntPtr data, uint flags); [DllImport("winmm")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr header, int size); [DllImport("winmm")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr header, int size); [DllImport("winmm")] static extern int waveOutWrite(IntPtr h, IntPtr header, int size); [DllImport("winmm")] static extern int waveOutReset(IntPtr h); [DllImport("winmm")] static extern int waveOutClose(IntPtr h); [DllImport("winmm")] static extern int waveOutPause(IntPtr h); [DllImport("winmm")] static extern int waveOutRestart(IntPtr h);
        const int Head = 48; IntPtr h; readonly int rate, volume; readonly Queue<IntPtr> line = new Queue<IntPtr>(); int waiting, early; bool held = true; readonly object door = new object();
        public Speaker_(int hz, int loud) { rate = hz; volume = loud; Format f = new Format(); f.Tag = f.Channels = 1; f.Rate = (uint)hz; f.Bits = 16; f.Align = 2; f.Bytes = f.Rate * 2; if (waveOutOpen(out h, uint.MaxValue, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) throw new IOException(Lang.T("Sem saída de som.")); waveOutPause(h); }
        /// Milliseconds of sound still to be played.
        public int Waiting { get { lock (door) return Left(); } }
        /// Silence at once, from any thread.
        public void Hush() { lock (door) if (h != IntPtr.Zero) waveOutReset(h); }
        int Left() { if (held && waiting > 0) Go(); while (line.Count > 0 && (Marshal.ReadInt32(line.Peek(), 24) & 1) != 0) { IntPtr p = line.Dequeue(); waiting -= Marshal.ReadInt32(p, 8); waveOutUnprepareHeader(h, p, Head); Marshal.FreeHGlobal(p); } return (int)(waiting * 1000L / 2 / rate); }
        void Go() { held = false; waveOutRestart(h); }
        /// The first quarter of a second is kept until it is whole, so that the start does not stutter.
        public void Write(byte[] b, int n)
        {
            if (n >= 2) lock (door) Put(b, n);
        }
        void Put(byte[] b, int n)
        {
            IntPtr p = Marshal.AllocHGlobal(Head + n); for (int i = 0; i < Head; i += 8) Marshal.WriteInt64(p, i, 0); if (volume != 100) for (int i = 0; i + 1 < n; i += 2) { short x = Gain(BitConverter.ToInt16(b, i), volume); b[i] = (byte)x; b[i + 1] = (byte)(x >> 8); } Marshal.Copy(b, 0, new IntPtr(p.ToInt64() + Head), n); Marshal.WriteIntPtr(p, 0, new IntPtr(p.ToInt64() + Head)); Marshal.WriteInt32(p, 8, n);
            if (waveOutPrepareHeader(h, p, Head) != 0 || waveOutWrite(h, p, Head) != 0) { Marshal.FreeHGlobal(p); throw new IOException(Lang.T("Sem saída de som.")); } line.Enqueue(p); waiting += n; early += n; if (held && early > rate / 2) Go();
        }
        /// Louder without breaking: near the top the sound bends instead of being cut.
        internal static short Gain(short x, int percent) { double v = x * percent / 100.0, a = Math.Abs(v); if (a > 24000) a = 24000 + 8000 * Math.Tanh((a - 24000) / 8000); return (short)(v < 0 ? -a : a); }
        public void Dispose() { lock (door) Close(); }
        void Close() { if (h == IntPtr.Zero) return; waveOutReset(h); foreach (IntPtr p in line) { waveOutUnprepareHeader(h, p, Head); Marshal.FreeHGlobal(p); } line.Clear(); waveOutClose(h); h = IntPtr.Zero; }
    }
}
