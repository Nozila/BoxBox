using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What is kept of the user's own voice. Sound: the wave file; Loud: how much it is raised, in percent; Read: the sentence they read; Agreed: they said it is their voice and that it may be used.
    public sealed class OwnSound { public string Sound { get; set; } public string Time { get; set; } public string Read { get; set; } public int Loud { get; set; } public bool Agreed { get; set; } }

    /// The program speaking with the user's own voice, and only theirs. There is no way in for a file: the sample is recorded here, on their click, reading a sentence made up on the spot, and it is only kept when what was heard is that sentence. It stays encrypted on this computer, and one click erases it.
    static class Own
    {
        internal const string Id = "minha", Name = "minha-voz.dat"; internal const int Hertz = 24000, Longest = 30; internal static readonly Vault<OwnSound> Box = new Vault<OwnSound>(Name, "BoxBox.MinhaVoz");
        internal static bool Here { get { OwnSound o = Box.Now; return o.Agreed && !string.IsNullOrEmpty(o.Sound); } }
        internal static string[] Actor { get { return new string[] { Id, Lang.T("Minha voz"), Lang.T("gravada por você"), Math.Max(50, Math.Min(300, Box.Now.Loud)).ToString() }; } }
        internal static bool Erase() { if (Past.Folder == null) return false; string f = Path.Combine(Past.Folder, Name); try { File.Delete(f + ".novo"); File.Delete(f); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        // ---- the sentence to read: different each time, so that no recording made before can answer it
        static readonly string[][] Pt = { "gato|cachorro|papagaio|cavalo|macaco|coelho".Split('|'), "amarelo|cansado|curioso|enorme|elegante|teimoso".Split('|'), "padaria|escola|farmácia|praia|igreja|biblioteca".Split('|'), "janeiro|março|abril|agosto|outubro|dezembro".Split('|'), "laranja|queijo|chocolate|banana|café|arroz".Split('|'), "guarda-chuva|cobertor|violão|martelo|caderno|travesseiro".Split('|') };
        static readonly string[][] En = { "cat|dog|parrot|horse|monkey|rabbit".Split('|'), "yellow|tired|curious|huge|elegant|stubborn".Split('|'), "bakery|school|pharmacy|beach|church|library".Split('|'), "January|March|April|August|October|December".Split('|'), "oranges|cheese|chocolate|bananas|coffee|rice".Split('|'), "umbrella|blanket|guitar|hammer|notebook|pillow".Split('|') };
        internal static string Phrase(Random luck, out string[] keys)
        {
            string[] k = Array.ConvertAll(Lang.En ? En : Pt, delegate(string[] l) { return l[luck.Next(l.Length)]; }); keys = k; return Lang.En ? "Today I saw a " + k[1] + " " + k[0] + " near the " + k[2] + ", and it made me laugh! Have you ever been there in " + k[3] + "? I would take some " + k[4] + ", a good " + k[5] + ", and plenty of time to talk." : "Hoje eu vi um " + k[0] + " " + k[1] + " perto da " + k[2] + ", e achei muita graça! Você já passou por lá em " + k[3] + "? Eu levaria " + k[4] + ", um bom " + k[5] + " e bastante tempo para conversar.";
        }
        /// Whether what was heard is that sentence: most of the words in order, and most of the drawn ones among them.
        internal static bool Matches(string phrase, string[] keys, string heard)
        {
            List<string> a = Talk.Words(phrase), b = Talk.Words(heard ?? ""); int[] row = new int[b.Count + 1]; foreach (string w in a) { int last = 0; for (int i = 1; i <= b.Count; i++) { int was = row[i]; row[i] = b[i - 1] == w ? last + 1 : Math.Max(row[i], row[i - 1]); last = was; } } int hit = 0; foreach (string k in keys) { string one = Talk.Words(k)[0]; if (b.Contains(one)) hit++; } return row[b.Count] >= a.Count * .6 && hit * 2 > keys.Length;
        }

        // ---- the sound
        /// Records until told to stop. Opened only by the click of the user.
        internal static short[] Record(ISource m, Func<bool> stop, Action<double> clock) { return Record(m, stop, delegate { return false; }, clock); }
        /// quit: they gave up or are no longer looking. Then what was heard is wiped, and null comes back.
        internal static short[] Record(ISource m, Func<bool> stop, Func<bool> quit, Action<double> clock) { List<short> l = new List<short>(); short[] b = new short[Hearer.Slice]; while (!quit() && !stop() && l.Count < Longest * Hertz && m.Read(b)) { l.AddRange(b); clock(l.Count / (double)Hertz); } if (quit()) { for (int i = 0; i < l.Count; i++) l[i] = 0; return null; } return l.ToArray(); }
        const int Step = Hertz / 50;
        static double[] Levels(short[] s) { double[] l = new double[s.Length / Step]; for (int i = 0; i < l.Length; i++) { double e = 0; for (int k = 0; k < Step; k++) e += (double)s[i * Step + k] * s[i * Step + k]; l[i] = Math.Sqrt(e / Step); } return l; }
        /// How loud the speech is, without counting the silences.
        internal static double Loud(short[] s) { double[] l = Levels(s), q = (double[])l.Clone(); if (l.Length == 0) return 0; Array.Sort(q); double cut = q[q.Length * 9 / 10] / 4, e = 0; int n = 0; foreach (double x in l) if (x >= cut) { e += x * x; n++; } return n == 0 ? 0 : Math.Sqrt(e / n); }
        /// Without the silence of both ends and at the same loudness as the voices that come with the program. bad: why it does not serve, in words.
        internal static short[] Trim(short[] s, double like, out string bad)
        {
            bad = null; double[] l = Levels(s), q = (double[])l.Clone(); if (l.Length < 10) { bad = Lang.T("Foi curto demais. Leia a frase inteira, sem pressa."); return null; } Array.Sort(q); double quiet = Math.Max(1, q[q.Length / 20]), loud = q[q.Length * 9 / 10]; if (loud < 12) { bad = Lang.T("Não chegou som do microfone. Veja se ele não está mudo."); return null; } int broken = 0; foreach (short x in s) if (x >= 32700 || x <= -32700) broken++; if (broken > s.Length / 1000) { bad = Lang.T("O som estourou. Fale um pouco mais longe do microfone."); return null; } if (loud / quiet < 5.6) /* 15 decibels */ { bad = Lang.T("Tem muito barulho em volta. Tente em um lugar mais quieto."); return null; }
            double cut = Math.Sqrt(quiet * loud); int from = Array.FindIndex(l, delegate(double x) { return x > cut; }), to = Array.FindLastIndex(l, delegate(double x) { return x > cut; }), spoken = 0; foreach (double x in l) if (x > cut) spoken++; if (spoken < 150) /* three seconds, what the makers of the voice ask for */ { bad = Lang.T("Foi curto demais. Leia a frase inteira, sem pressa."); return null; } from = Math.Max(0, from - 7) * Step; to = Math.Min(l.Length, to + 8) * Step;
            short[] o = new short[to - from]; Array.Copy(s, from, o, 0, o.Length); int top = 1; foreach (short x in o) top = Math.Max(top, Math.Abs((int)x)); double up = Math.Min(30000.0 / top, like / Math.Max(1, Loud(o))); for (int i = 0; i < o.Length; i++) o[i] = (short)(o[i] * up); return o;
        }
        /// At another rate: each new point is the mean of the ones it covers.
        internal static short[] Fit(short[] s, int from, int to) { short[] o = new short[(int)((long)s.Length * to / from)]; double k = from / (double)to; for (int i = 0; i < o.Length; i++) { double a = i * k, b = Math.Min(s.Length, a + k), sum = 0, all = 0; for (int j = (int)a; j < b; j++) { double w = Math.Min(b, j + 1) - Math.Max(a, j); sum += s[j] * w; all += w; } o[i] = (short)(all > 0 ? sum / all : 0); } return o; }
        /// What was said, by the recogniser of this computer. Replaced by the tests.
        internal static Func<short[], string> Hear = delegate(short[] s) { return Film.Hear(s, false); };
        internal static double Model { get { byte[] w = Convert.FromBase64String(Mouth.Sample(Mouth.Voices[0][0])); short[] s = new short[(w.Length - 44) / 2]; Buffer.BlockCopy(w, 44, s, 0, s.Length * 2); return Loud(s); } }
        /// Free bytes where it is kept; -1 when it is not known. Replaced by the tests.
        internal static Func<long> Room = delegate { return Past.Folder == null ? -1 : Dub.Room(Path.Combine(Past.Folder, Name)); };
        /// Looked at before the person reads the sentence, and not after. null when there is room.
        internal static string Tight() { long free = Room(); return free < 0 || free >= 16L << 20 ? null : Lang.T("Falta espaço no disco: preciso de ") + 16 + Lang.T(" MB livres."); }
        /// Checks and keeps. null when it is kept; otherwise what to do about it.
        internal static string Keep(short[] raw, string phrase, string[] keys, bool agreed)
        {
            if (!agreed) return Lang.T("Falta marcar que a voz é sua."); string bad = Tight(); if (bad != null) return bad; short[] s = Trim(raw, Model, out bad); if (bad != null) return bad; string heard = null; try { heard = Hear(Fit(raw, Hertz, Hearer.Rate)); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (BadImageFormatException) { } /* pieces of the recogniser that do not fit together: out of here it would close the program */ if (heard == null) return Lang.T("O reconhecimento de voz não abriu, e sem ele eu não confirmo a frase."); if (!Matches(phrase, keys, heard)) return Lang.T("Não ouvi essa frase. Leia a nova, do jeito que está escrita."); string b = Convert.ToBase64String(Film.Wav(s, Hertz)); return Box.Edit(delegate(OwnSound o) { o.Sound = b; o.Time = Store.Stamp(DateTime.Now); o.Read = phrase; o.Loud = int.Parse(Mouth.Voices[0][3]); o.Agreed = true; }) ? null : Lang.T("Não consegui guardar a gravação.");
        }
        /// A sentence said by the engine, as numbers. Replaced by the tests.
        internal static Func<string, string[], short[]> Speak = delegate(string text, string[] who) { List<short> l = new List<short>(); Mouth.Seat.Ready(Mouth.Id, delegate { return Mouth.Here; }); Mouth.Ask(text, who, delegate(byte[] b, int n, int rate) { for (int i = 0; i + 1 < n; i += 2) l.Add(BitConverter.ToInt16(b, i)); return true; }, null); Mouth.Seat.Touch(); return l.ToArray(); };
        /// Says the same sentence with a known voice and with this one, to know how much to raise it. null when it worked.
        internal static string Weigh()
        {
            if (Motor.Playing()) return Lang.T("Guardei. Com um jogo aberto eu não experimento agora."); try { string t = Lang.T("Eu olhei com calma, e está tudo certo por aqui."); string[] known = Mouth.Voices[0]; double a = Loud(Speak(t, known)), b = Loud(Speak(t, Actor)); if (a < 1 || b < 1) return Lang.T("Guardei, mas a voz saiu muda. Grave de novo."); int up = (int)Math.Max(50, Math.Min(300, int.Parse(known[3]) * a / b)); Box.Edit(delegate(OwnSound o) { o.Loud = up; }); return null; } catch (AiError) { return Lang.T("Guardei, mas não experimentei: ") + (string.IsNullOrEmpty(Mouth.Seat.Trouble) ? Lang.T("a voz não abriu.") : Mouth.Seat.Trouble); } catch (WebException) { return Lang.T("Guardei, mas a voz parou no meio do teste."); } catch (IOException) { return Lang.T("Guardei, mas a voz parou no meio do teste."); }
        }

        // ---- asked in the conversation
        static readonly Regex Asks = new Regex(@"\b(?:clon\w+|imit\w+|copi(?:a|e|ar)|fal(?:a|e|ar) com|us(?:a|e|ar)|clone|copy|speak (?:with|in)|use)\b.{0,12}?\b(?:(?<mine>(?:a )?minha (?:propria )?voz|my (?:own )?voice)|(?:a |the )?voz d(?:o|a|e|os|as|ele|ela|esse|essa|este|esta)\b(?! (?:windows|gemini|programa|computador|google|ia|assistente|narrador|box box|clara|nina|lia|davi|otto|theo)\b).*|(?<other>\w+'s voice))");
        internal static Reply Answer(string text)
        {
            Match m = Asks.Match(Talk.Plain(text ?? "").Trim()); if (!m.Success) return null; if (!m.Groups["mine"].Success) return new Reply(Lang.T("Voz de outra pessoa eu não copio, nem com arquivo: ela não está aqui para dizer que aceita. Posso usar a sua, gravada por você em Ajustes, Voz e IA.")); Reply r = new Reply(Here ? Lang.T("A sua voz já está gravada. Escolha Minha voz em Ajustes, Voz e IA.") : Lang.T("Dá, e só com a sua. Em Ajustes, Voz e IA, escolha Voz real e depois Minha voz: você lê uma frase curta, e ela fica só neste computador.")); r.Page = "assist"; return r;
        }
    }
}
