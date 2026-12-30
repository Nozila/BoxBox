using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// The drawings it made, piece by piece. A picture on a sheet is only dots; with the pieces kept, "o chapéu" is a thing with a place, a size and a color, and
    /// one of them can be changed with the certainty that the others stay as they were.
    internal static class Album
    {
        internal const string Name = "desenhos.json"; const int Most = 8;
        /// One drawing. Box: the part of its sheet that was painted; Part: where that part is in the room of the program, from 0 to 1; Room: the size of the room, in dots.
        internal sealed class Leaf
        {
            public string What; public List<Artist.Shape> Shapes; public SizeF Sheet; public RectangleF Box, Part; public Size Room, Own; /* Own: of the picture that was painted, before it was put in the middle of a white one */ public DateTime When; public byte[] Face;
            internal Leaf Twin() { return new Leaf { What = What, Shapes = new List<Artist.Shape>(Shapes), Sheet = Sheet, Box = Box, Part = Part, Room = Room, Own = Own, When = When, Face = Face }; }
        }
        /// What is in the file: the pieces as the drawing every AI writes.
        public sealed class Page { public string Nome { get; set; } public string Desenho { get; set; } public string Lugar { get; set; } public string Quando { get; set; } public string Cara { get; set; } }

        static string N(float v) { return Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture); }
        static string Hex(Color c) { return c.IsEmpty ? "none" : "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        /// The shapes after everything was measured, with each point where it ended up: read again, they are the same drawing, dot by dot.
        internal static string Write(List<Artist.Shape> l, SizeF sheet)
        {
            Artist.Shape first = l.Count == 0 ? new Artist.Shape() : l[0]; StringBuilder b = new StringBuilder("<svg viewBox=\"0 0 " + N(sheet.Width) + " " + N(sheet.Height) + "\"" + (first.Way == null ? "" : " estilo=\"" + first.Way + "\"") + ">"); Action<string, string> put = delegate(string k, string v) { if (!string.IsNullOrEmpty(v)) b.Append(' ').Append(k).Append("=\"").Append(Regex.Replace(v, "[\"<>]", "")).Append('"'); };
            foreach (Artist.Shape s in l)
            {
                b.Append("<path"); put("id", s.Id); put("nome", s.Nick == s.Id ? null : s.Nick); put("em", s.On); put("de", s.Of); put("tom", s.Tone); put("volume", s.Round == 0 ? null : s.Round == 1 ? "suave" : s.Round == 3 ? "brilhante" : "redondo"); put("chao", s.Casts ? "sim" : null); put("solto", s.Free ? "sim" : null); put("textura", s.Grain); put("degrade", s.Blend.IsEmpty ? null : Hex(s.Blend)); put("sol", N(s.Light.X * 100) + " " + N(s.Light.Y * 100)); if (!s.Vanish.IsEmpty) put("foge", N(s.Vanish.X) + " " + N(s.Vanish.Y)); if (s.Text != null) put("escrito", Grain.Safe(s.Text)); put("fill", Hex(s.Fill)); if (!s.Ink.IsEmpty) { put("stroke", Hex(s.Ink)); put("stroke-width", N(s.Width)); }
                b.Append(" d=\""); for (int i = 0; i < s.Lines.Count; i++) { PointF[] w = s.Lines[i]; for (int j = 0; j < w.Length; j++) b.Append(j == 0 ? 'M' : 'L').Append(N(w[j].X)).Append(' ').Append(N(w[j].Y)); if (s.Closed[i]) b.Append('Z'); } b.Append("\"/>\n");
            }
            return b.Append("</svg>").ToString();
        }
        internal static List<Artist.Shape> Read(string svg, out SizeF sheet)
        {
            List<Artist.Shape> l = Artist.Read(svg, out sheet, 2000); MatchCollection tags = Regex.Matches(svg ?? "", "<path\\b[^<>]*>"); foreach (Artist.Shape s in l) { if (s.Tag < 1 || s.Tag > tags.Count) continue; string t = tags[s.Tag - 1].Value; PointF p; if (Pair(Artist.Attr(t, "sol"), out p)) s.Light = new PointF(p.X / 100, p.Y / 100); if (Pair(Artist.Attr(t, "foge"), out p)) s.Vanish = p; string said = Artist.Attr(t, "escrito"); if (said != null) s.Text = Grain.Back(said); } return l;
        }
        static bool Pair(string s, out PointF p) { p = PointF.Empty; string[] c = (s ?? "").Split(' '); float x, y; if (c.Length != 2 || !float.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return false; p = new PointF(x, y); return true; }

        // ---- which one is on the sheet
        const int Fw = 64, Fh = 44;
        internal static byte[] Look(Bitmap sheet) { using (Bitmap s = new Bitmap(Fw, Fh)) { using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(sheet, 0, 0, Fw, Fh); } byte[] f = new byte[Fw * Fh * 3]; for (int i = 0; i < Fw * Fh; i++) { Color c = s.GetPixel(i % Fw, i / Fw); f[i * 3] = c.R; f[i * 3 + 1] = c.G; f[i * 3 + 2] = c.B; } return f; } }
        /// How many places of the sheet are of another color, from 0 to 1.
        internal static double Apart(byte[] a, byte[] b) { if (a == null || b == null || a.Length != b.Length) return 1; int n = 0; for (int i = 0; i + 2 < a.Length; i += 3) if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 60) n++; return n / (double)(a.Length / 3); }
        static List<Page> All(string folder) { try { string f = folder == null ? null : Path.Combine(folder, Name); List<Page> l = f == null || !File.Exists(f) ? null : new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Page>>(Store.Text(f)); if (l != null) { l.RemoveAll(delegate(Page p) { return p == null || p.Desenho == null || p.Cara == null; }); return l; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new List<Page>(); }
        /// Keeps what was painted, with the sheet as it was left. The one it was before stays too: whoever undoes the change goes back to it.
        internal static void Keep(string folder, Leaf leaf, Bitmap sheet)
        {
            if (folder == null || leaf == null || leaf.Shapes == null || sheet == null) return; List<Page> l = All(folder); Page p = new Page { Nome = leaf.What, Desenho = Write(leaf.Shapes, leaf.Sheet), Quando = Store.Stamp(DateTime.Now), Cara = Convert.ToBase64String(Look(sheet)), Lugar = string.Join(" ", new string[] { N(leaf.Box.X), N(leaf.Box.Y), N(leaf.Box.Width), N(leaf.Box.Height), F(leaf.Part.X), F(leaf.Part.Y), F(leaf.Part.Width), F(leaf.Part.Height), sheet.Width.ToString(), sheet.Height.ToString() }) }; l.Add(p); while (l.Count > Most) l.RemoveAt(0); Store.Write(Path.Combine(folder, Name), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l));
        }
        /// The sheet as it was before each change, for "desfaz": the picture itself, so that what the person drew there comes back too.
        public sealed class Was { public string Arquivo { get; set; } public string Depois { get; set; } }
        internal const string Back = "desenho-antes.json"; const int Deep = 5; static string open_; static bool undo_;
        static List<Was> Stack(string folder) { try { string f = Path.Combine(folder, Back); List<Was> l = !File.Exists(f) ? null : new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Was>>(Store.Text(f)); if (l != null) { l.RemoveAll(delegate(Was w) { return w == null || w.Arquivo == null || Path.GetFileName(w.Arquivo) != w.Arquivo || !File.Exists(Path.Combine(folder, w.Arquivo)); }); return l; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new List<Was>(); }
        static void Stack(string folder, List<Was> l) { while (l.Count > Deep) { Gone(folder, l[0]); l.RemoveAt(0); } Store.Write(Path.Combine(folder, Back), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l)); }
        static void Gone(string folder, Was w) { try { File.Delete(Path.Combine(folder, w.Arquivo)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        internal static bool Has(string folder) { return folder != null && Stack(folder).Count > 0; }
        /// Right before the brush touches the sheet. undo: it is going back, and nothing new is kept.
        internal static void Before(string folder, Bitmap sheet, bool undo) { undo_ = undo; open_ = null; if (folder == null || undo) return; try { string name = "desenho-antes-" + DateTime.Now.Ticks + ".png"; sheet.Save(Path.Combine(folder, name), System.Drawing.Imaging.ImageFormat.Png); List<Was> l = Stack(folder); l.Add(new Was { Arquivo = name }); Stack(folder, l); open_ = name; } catch (System.Runtime.InteropServices.ExternalException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Right after: how it was left, so that "desfaz" is only for this sheet.
        internal static void After(string folder, Bitmap sheet, bool undone) { if (folder == null) return; List<Was> l = Stack(folder); if (undone) { if (undo_ && l.Count > 0) { Gone(folder, l[l.Count - 1]); l.RemoveAt(l.Count - 1); Stack(folder, l); } undo_ = false; return; } Was w = open_ == null ? null : l.Find(delegate(Was x) { return x.Arquivo == open_; }); open_ = null; if (w == null) return; w.Depois = Convert.ToBase64String(Look(sheet)); Stack(folder, l); }
        /// How this sheet was before the last change. null when it is not this one. A change that was stopped in the middle has no "after", and can be undone too.
        internal static Bitmap Last(string folder, Bitmap sheet) { if (folder == null) return null; List<Was> l = Stack(folder); if (l.Count == 0) return null; Was w = l[l.Count - 1]; try { if (w.Depois != null && Apart(Convert.FromBase64String(w.Depois), Look(sheet)) > .06) return null; using (Bitmap b = new Bitmap(Path.Combine(folder, w.Arquivo))) return Math.Abs(b.Width / (double)b.Height - sheet.Width / (double)sheet.Height) > .03 ? null : new Bitmap(b); } catch (FormatException) { return null; } catch (ArgumentException) { return null; } }
        static string F(float v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
        /// The drawing that is on the sheet now, when it is one of these. null: somebody else made it, or it was changed too much.
        internal static Leaf Find(string folder, Bitmap sheet)
        {
            if (folder == null || sheet == null) return null; byte[] now = Look(sheet); Page best = null; double least = .035; float[] where = null; foreach (Page p in All(folder)) { byte[] face; try { face = Convert.FromBase64String(p.Cara); } catch (FormatException) { continue; } float[] v = Array.ConvertAll<string, float>((p.Lugar ?? "").Split(' '), delegate(string s) { float x; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out x) ? x : -1; }); if (v.Length != 10 || v[8] < 1 || v[9] < 1 || v[2] < 1 || v[3] < 1 || v[6] <= 0 || v[7] <= 0 || Math.Abs(v[8] / v[9] - sheet.Width / (float)sheet.Height) > .02f) continue; double d = Apart(face, now); if (d <= least) { least = d; best = p; where = v; } } if (best == null) return null;
            SizeF z; List<Artist.Shape> l = Read(best.Desenho, out z); if (l.Count == 0) return null; return new Leaf { What = best.Nome ?? "", Shapes = l, Sheet = z, Box = new RectangleF(where[0], where[1], where[2], where[3]), Part = new RectangleF(where[4], where[5], where[6], where[7]), Room = sheet.Size, When = Store.Time(best.Quando), Face = now };
        }
        /// Where the painted part is in the room. inside: the drawing is in the middle of a white picture that took the whole room.
        internal static RectangleF Place(Rectangle at, Rectangle room, Size own, bool inside)
        {
            RectangleF r = new RectangleF((at.X - room.X) / (float)room.Width, (at.Y - room.Y) / (float)room.Height, at.Width / (float)room.Width, at.Height / (float)room.Height); if (!inside || own.Width < 1 || own.Height < 1) return r; double k = Math.Max(own.Width / (double)at.Width, own.Height / (double)at.Height); float w = (float)(own.Width / k / room.Width), h = (float)(own.Height / k / room.Height); return new RectangleF(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }
        /// The pieces on the sheet, dot by dot, over the color of the paper.
        internal static Bitmap Draw(Leaf f, List<Artist.Shape> l, Size to, Color paper)
        {
            Bitmap b = new Bitmap(to.Width, to.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb); PointF k = Scale(f, to), o = Zero(f, to); using (Graphics g = Graphics.FromImage(b)) { g.Clear(paper); g.SmoothingMode = SmoothingMode.None; g.PixelOffsetMode = PixelOffsetMode.Half; RectangleF part = new RectangleF(f.Part.X * to.Width, f.Part.Y * to.Height, f.Part.Width * to.Width, f.Part.Height * to.Height); if (l.Exists(delegate(Artist.Shape s) { return Vista.Scene(s, f.Sheet); })) { part.Inflate(.5f, .5f); g.SetClip(part); } /* a scene ends where its sheet does */ g.TranslateTransform(o.X, o.Y); g.ScaleTransform(k.X, k.Y); Artist.Fill(g, l); } if (l.Count > 0 && l[0].Way == "pixel") using (Bitmap part = b.Clone(Rectangle.Intersect(new Rectangle(0, 0, b.Width, b.Height), Rectangle.Round(new RectangleF(f.Part.X * to.Width, f.Part.Y * to.Height, f.Part.Width * to.Width, f.Part.Height * to.Height))), b.PixelFormat)) { Flair.Squares(part, f.Sheet.Width * k.X); using (Graphics g = Graphics.FromImage(b)) { g.Clear(paper); g.DrawImage(part, new Rectangle((int)Math.Round(f.Part.X * to.Width), (int)Math.Round(f.Part.Y * to.Height), part.Width, part.Height)); } } return b;
        }
        internal static PointF Scale(Leaf f, Size to) { return new PointF(f.Part.Width * to.Width / f.Box.Width, f.Part.Height * to.Height / f.Box.Height); }
        internal static PointF Zero(Leaf f, Size to) { PointF k = Scale(f, to); return new PointF(f.Part.X * to.Width - f.Box.X * k.X, f.Part.Y * to.Height - f.Box.Y * k.Y); }
        /// All the room there is, told in the measures of the drawing: a hat may go higher than where the drawing began.
        internal static RectangleF Field(Leaf f, Size to) { if (f.Shapes.Exists(delegate(Artist.Shape s) { return Vista.Scene(s, f.Sheet); })) return f.Box; PointF k = Scale(f, to), o = Zero(f, to); return new RectangleF(-o.X / k.X, -o.Y / k.Y, to.Width / k.X, to.Height / k.Y); }
    }
}
