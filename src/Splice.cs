using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// Finds, cuts and joins what was recorded. The pictures are copied as they are: nothing is compressed again, so nothing gets worse and it takes seconds. The originals are never touched.
    static class Splice
    {
        /// Replaced by the tests: a piece of quiet, already compressed.
        internal static Func<byte[]> Quiet = SoundCoder.Quiet;
        /// Every word has to be in the name of the game, of the file, in the date or in the kind.
        internal static List<Reel_> Find(List<Reel_> all, string words)
        {
            string w = Talk.Plain(words ?? "").Trim(); if (w == "") return all; string[] each = w.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return all.FindAll(delegate(Reel_ r) { string t = Talk.Plain(r.Game + " " + Path.GetFileNameWithoutExtension(r.File) + " " + r.When.ToString("dd/MM/yyyy dddd MMMM HH:mm", Lang.Culture) + " " + (r.Photo ? Lang.T("Foto") : Lang.T("Vídeo"))); foreach (string x in each) if (t.IndexOf(x, StringComparison.Ordinal) < 0) return false; return true; });
        }
        /// "Lua Torta 2026-12-29 21-05-10 corte.mp4", and never over another one.
        internal static string Beside(string file, string what) { string at = Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + " " + what), f = at + ".mp4"; for (int i = 2; File.Exists(f); i++) f = at + " (" + i + ").mp4"; return f; }
        static void Room(string file, long bytes) { try { DriveInfo d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(file))); if (d.AvailableFreeSpace - bytes < 1L << 30) throw new TapeTrouble(Lang.T("Não há espaço no disco para o vídeo novo. O original continua inteiro.")); } catch (ArgumentException) { } }
        static Mp4Movie Open(string file) { try { Mp4Movie m = Mp4Movie.Read(file); if (m.Picture == null || m.Picture.Bits.Count == 0) throw Mp4Eye.Bad(); return m; } catch (InvalidDataException) { throw new TapeTrouble(Lang.T("Não entendi este vídeo: ") + Path.GetFileName(file) + "."); } }
        public static Mp4Movie Look(string file) { return Open(file); }
        static long Weigh(List<Mp4Line> l) { long n = 0; foreach (Mp4Line x in l) foreach (Mp4Bit b in x.Bits) n += b.Size; return n; }
        /// How much a cut weighs, before making it.
        internal static long Weigh(Mp4Movie m, double from, double to) { return Weigh(Mp4.Cut(m, from, to)); }
        /// Answers with the new file, or null when it was given up.
        public static string Cut(string file, double from, double to, Func<double, bool> step) { Mp4Movie m = Open(file); List<Mp4Line> l = Mp4.Cut(m, from, to); string f = Beside(file, Lang.T("corte")); Room(f, Weigh(l)); return Save(f, l, new string[] { file }, null, step); }
        /// In the order they were recorded.
        public static string Join(IList<string> files, Func<double, bool> step)
        {
            List<Mp4Movie> all = new List<Mp4Movie>(); foreach (string f in files) all.Add(Open(f)); if (!Mp4.Alike(all)) throw new TapeTrouble(Lang.T("Estes vídeos foram gravados com tamanho ou qualidade diferentes, e juntar assim estragaria a imagem. Escolha os da mesma partida.")); bool uneven = false; int sounds = Voices(all[0]); foreach (Mp4Movie m in all) uneven |= Voices(m) != sounds; bool loud = false; foreach (Mp4Movie m in all) loud |= Voices(m) > 0; byte[] quiet = null; if (loud) { quiet = Quiet(); if (quiet == null && uneven) throw new TapeTrouble(Lang.T("Um dos vídeos não tem o mesmo som dos outros, e não consegui completar com silêncio.")); }
            int filled; List<Mp4Line> l = Mp4.Join(all, quiet, out filled); string to = Beside(files[0], Lang.T("junto")); Room(to, Weigh(l)); return Save(to, l, files, quiet, step);
        }
        static int Voices(Mp4Movie m) { int n = 0; foreach (Mp4Line l in m.Lines) if (l.Sound) n++; return n; }
        static string Save(string to, List<Mp4Line> l, IList<string> from, byte[] quiet, Func<double, bool> step) { try { return Mp4.Save(to, l, from, quiet, step) ? to : null; } catch (InvalidDataException) { throw new TapeTrouble(Lang.T("O vídeo mudou enquanto eu lia. Tente de novo.")); } }
        internal static string Span(double s) { int n = (int)Math.Round(s); return n >= 3600 ? n / 3600 + ":" + (n / 60 % 60).ToString("00") + ":" + (n % 60).ToString("00") : n / 60 + ":" + (n % 60).ToString("00"); }
        /// The last place where a cut can begin, at or before that moment.
        internal static double Door(List<double> doors, double at) { double best = doors.Count == 0 ? 0 : doors[0]; foreach (double d in doors) if (d <= at + .02) best = d; return best; }
    }
}
