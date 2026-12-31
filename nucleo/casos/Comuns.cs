// The side of the C# in comuns.txt. It is not a part of the program: rust.yml puts it beside the tests only in the machine that
// compares the two, so that a new common case does not need a change in src.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        static Sight Window_(string s, string app)
        {
            string[] p = s.Split('|'); Sight w = new Sight { App = app, Title = p[0] };
            for (int i = 1; i < p.Length; i++) { int c = p[i].IndexOf(':'); w.Spots.Add(new Spot { Id = i, Kind = p[i].Substring(0, c), Name = p[i].Substring(c + 1), Value = "" }); }
            return w;
        }

        /// "640x200 FFFFFF;r 10 10 90 50 D8342B;c 300 90 40 2F6FD0;l 0 0 90 90 4 000000;g;n": the size and the paper, then rectangles,
        /// circles and lines, a light that grows to the right, and noise.
        static Bitmap Drawing_(string s)
        {
            string[] p = s.Split(';'), a = p[0].Split(' '), z = a[0].Split('x'); Bitmap b = new Bitmap(int.Parse(z[0]), int.Parse(z[1]), System.Drawing.Imaging.PixelFormat.Format32bppArgb); Over_(b, "r 0 0 " + z[0] + " " + z[1] + " " + a[1]); for (int i = 1; i < p.Length; i++) Over_(b, p[i]); return b;
        }
        static void Over_(Bitmap b, string shape)
        {
            string[] p = shape.Split(' '); long[] n = new long[8]; for (int i = 1; i + 1 < p.Length; i++) n[i - 1] = long.Parse(p[i]); Color ink = p.Length > 1 ? ColorTranslator.FromHtml("#" + p[p.Length - 1]) : Color.Black; Func<Color, long, Color> more = delegate(Color c, long by) { Func<int, int> v = delegate(int x) { return (int)Math.Max(0, Math.Min(255, x + by)); }; return Color.FromArgb(v(c.R), v(c.G), v(c.B)); };
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            {
                bool inside = false; if (p[0] == "g") b.SetPixel(x, y, more(b.GetPixel(x, y), x * 60 / b.Width)); else if (p[0] == "n") b.SetPixel(x, y, more(b.GetPixel(x, y), (x * 7 + y * 13) % 9 - 4)); else if (p[0] == "r") inside = x >= n[0] && y >= n[1] && x < n[0] + n[2] && y < n[1] + n[3]; else if (p[0] == "c") inside = (x - n[0]) * (x - n[0]) + (y - n[1]) * (y - n[1]) <= n[2] * n[2];
                else { long vx = n[2] - n[0], vy = n[3] - n[1], ux = x - n[0], uy = y - n[1], far = vx * vx + vy * vy, along = vx * ux + vy * uy, side = vx * uy - vy * ux; inside = along >= 0 && along <= far && 4 * side * side <= n[4] * n[4] * far; }
                if (inside) b.SetPixel(x, y, ink);
            }
        }
        static Easel Planned_(string s, string key, string covered) { using (Bitmap b = Drawing_(s)) return Easel.Plan(b, key == "" ? Color.Empty : ColorTranslator.FromHtml("#" + key), covered == "coberta"); }
        static string Coats_(Easel e)
        {
            uint sum = 2166136261; Action<int> add = delegate(int v) { unchecked { sum = (sum ^ (uint)v) * 16777619; } }; List<string> said = new List<string>();
            foreach (Coat c in e.Coats) { foreach (int[] l in c.Lines) foreach (int v in l) add(v); if (c.Pours != null) foreach (Pour p in c.Pours) { int n = 0; foreach (bool r in p.Reach) if (r) n++; add(p.X); add(p.Y); add(n); } said.Add(c.Width + " " + c.Hex.Substring(1) + " " + c.Lines.Count + (c.Pours == null ? "" : " balde " + c.Pours.Count)); }
            return e.Wide + "x" + e.High + " " + e.Count + " " + e.Full + " | " + string.Join("; ", said.ToArray()) + " | " + sum;
        }
        static string Pours_(Easel e, string patch)
        {
            List<Coat> all = e.Coats; e.Coats = new List<Coat>(); List<string> said = new List<string>();
            foreach (Coat c in all)
            {
                using (Bitmap was = e.Show())
                {
                    e.Coats.Add(c); if (c.Pours == null) continue;
                    using (Bitmap now = e.Show())
                    {
                        foreach (string p in patch.Split(';')) if (p != "") Over_(was, p); string shut = ""; foreach (Pour p in c.Pours) shut += (e.Closed(p, was, 1, 0, 0) ? "sim" : "não") + " ";
                        int before = e.Poured(c, was, was, 1, 0, 0), after = e.Poured(c, was, now, 1, 0, 0); Over_(now, "r 0 0 60 60 123456"); said.Add(shut + before + " " + after + " " + e.Poured(c, was, now, 1, 0, 0));
                    }
                }
            }
            return string.Join("; ", said.ToArray());
        }

        /// "boné|cabeca|C6413A||0|solta,3|360 380 500 210 640 380": the name, what it is on, the inside, the line, how thick it is, what
        /// is said of it, and its points.
        static Artist.Shape Piece_(string s)
        {
            string[] p = s.Split('|'), n = p[6].Split(' '); List<string> says = new List<string>(p[5].Split(',')); Func<string, Color> ink = delegate(string c) { return c == "" ? Color.Empty : ColorTranslator.FromHtml("#" + c); }; Artist.Shape o = new Artist.Shape { Id = p[0] == "" ? null : p[0], On = p[1] == "" ? null : p[1], Fill = ink(p[2]), Ink = ink(p[3]), Width = float.Parse(p[4], CultureInfo.InvariantCulture), Text = says.Contains("texto") ? "x" : null, Free = says.Contains("solta"), Casts = says.Contains("pisa") };
            foreach (string x in says) { int tag; if (int.TryParse(x, out tag)) o.Tag = tag; } PointF[] w = new PointF[n.Length / 2]; for (int i = 0; i < w.Length; i++) w[i] = new PointF(float.Parse(n[2 * i], CultureInfo.InvariantCulture), float.Parse(n[2 * i + 1], CultureInfo.InvariantCulture)); o.Lines.Add(w); o.Closed.Add(p[2] != ""); return o;
        }
        static string Lifted_(string drawing, string asked, string only)
        {
            List<Artist.Shape> l = new List<Artist.Shape>(); foreach (string s in drawing.Split(';')) l.Add(Piece_(s)); List<string> names = new List<string>(only.Split(',')), notes = new List<string>(), o = new List<string>();
            Veil.Lift(l, new SizeF(1000, 800), new RectangleF(0, 0, 1000, 800), only == "" ? null : l.FindAll(delegate(Artist.Shape s) { return names.Contains(s.Id); }), asked, notes); Func<float, string> tenth = delegate(float v) { return Math.Floor((double)v * 10).ToString(CultureInfo.InvariantCulture); };
            foreach (Artist.Shape s in l) { RectangleF b = Anatomy.Box(s); o.Add((s.Id ?? "-") + " " + tenth(b.X) + " " + tenth(b.Y) + " " + tenth(b.Width) + " " + tenth(b.Height)); } o.AddRange(notes); return string.Join("; ", o.ToArray());
        }

        static string Wanted_(Retouch.Want w)
        {
            Func<Color, string> color = delegate(Color c) { return c.IsEmpty ? "-" : (c.ToArgb() & 0xFFFFFF).ToString("X6"); };
            return w.Kind + " [" + w.What + "] [" + w.Named + "] " + (w.Place ?? "-") + " [" + (w.On ?? "-") + "] " + color(w.Ink) + " " + color(w.From) + " " + w.Much.ToString("0.###", CultureInfo.InvariantCulture) + " " + w.Many + (w.All ? " todos" : "") + (w.New ? " novo" : "");
        }

        static string Listed_(List<Artist.Shape> l, List<string> notes)
        {
            Func<float, string> tenth = delegate(float v) { return Math.Floor((double)v * 10).ToString(CultureInfo.InvariantCulture); }; Func<Color, string> hex = delegate(Color c) { return c.IsEmpty ? "-" : (c.ToArgb() & 0xFFFFFF).ToString("X6"); }; List<string> o = new List<string>();
            foreach (Artist.Shape s in l) { RectangleF b = Anatomy.Box(s); int n = 0; foreach (PointF[] w in s.Lines) n += w.Length; o.Add((s.Id ?? "-") + " " + hex(s.Fill) + " " + hex(s.Ink) + (s.Ink.IsEmpty ? "" : " " + tenth(s.Width)) + (s.On == null ? "" : " em " + s.On) + (s.Back == null ? "" : " atrás " + s.Back) + (s.Of == null ? "" : " de " + s.Of) + (s.Grain == null ? "" : " " + s.Grain) + (s.Blend.IsEmpty ? "" : " até " + hex(s.Blend)) + " [" + tenth(b.X) + " " + tenth(b.Y) + " " + tenth(b.Width) + " " + tenth(b.Height) + "] " + n); }
            o.AddRange(notes); return string.Join("; ", o.ToArray());
        }
        static List<Artist.Shape> Measured_(string svg, string asked, List<string> notes, out SizeF sheet) { Veil.Asked = asked; return Artist.Drawn(svg, out sheet, notes, Anatomy.Uneven(asked)); }
        static string Colors_(string svg, string places)
        {
            SizeF sheet; RectangleF at; List<Artist.Shape> l = Measured_(svg, "", new List<string>(), out sheet); using (Bitmap b = Artist.Clean(l, sheet, Color.White, Easel.Side, out at))
            {
                float k = b.Width / at.Width; string o = b.Width + "x" + b.Height; foreach (string p in places.Split(';')) { string[] n = p.Split(' '); int x = Math.Max(0, (int)((float.Parse(n[0], CultureInfo.InvariantCulture) - at.X) * k)), y = Math.Max(0, (int)((float.Parse(n[1], CultureInfo.InvariantCulture) - at.Y) * k)); o += " " + (b.GetPixel(Math.Min(b.Width - 1, x), Math.Min(b.Height - 1, y)).ToArgb() & 0xFFFFFF).ToString("X6"); } return o;
            }
        }

        /// The answers of an AI, by what it is asked.
        static T Asked_<T>(string which, string spot, string drawing, Func<T> what)
        {
            Func<string, string, Bitmap, int, string> was = Artist.Ask; Artist.Ask = delegate(string rule, string text, Bitmap seen, int most) { return rule.StartsWith("Você olha") ? which : rule.StartsWith("Você diz onde") ? spot : rule.StartsWith("Você confere") ? "Sim" : drawing; }; try { return what(); } finally { Artist.Ask = was; }
        }
        static Album.Leaf Leaf_(string svg, string what) { SizeF z; List<Artist.Shape> l = Measured_(svg, what, new List<string>(), out z); return new Album.Leaf { What = what, Shapes = l, Sheet = z, Box = new RectangleF(0, 0, 1000, 800), Part = new RectangleF(.05f, .05f, .9f, .9f) }; }
        static string Where_(Artist.Touch t) { if (t == null) return null; if (t.Picture == null) return t.Why ?? "igual"; Func<float, string> n = delegate(float v) { return Math.Round((double)v * 10000).ToString(); }; string o = n(t.At.X) + " " + n(t.At.Y) + " " + n(t.At.Width) + " " + n(t.At.Height) + " " + (t.Key.IsEmpty ? "-" : (t.Key.ToArgb() & 0xFFFFFF).ToString("X6")); t.Picture.Dispose(); return o; }
        static string Remade_(Func<int, string> a, bool dots)
        {
            Album.Leaf f = Leaf_(a(0), a(1)); Size z = new Size(1000, 700); List<Retouch.Want> w = Retouch.Read(a(2)); if (w == null) return null; Veil.Asked = a(2); string why = null; using (Bitmap page = Album.Draw(f, f.Shapes, z, Color.White))
            {
                Album.Leaf n = Asked_<Album.Leaf>(a(3), a(4), a(5), delegate { return Retouch.Done(f, w, Album.Field(f, z), page, null, delegate { }, delegate { return false; }, out why); }); if (n == null) return why; return dots ? Where_(Retouch.Between(f, n, page)) : Listed_(n.Shapes, new List<string>());
            }
        }

        /// Each step with what it caused after " > "; the first word is the kind of the thing, when it is one of the screen, and its place.
        static string Again_(string request, string before, string[] steps)
        {
            Twice o = new Twice(Deed.First(request), before); List<Step> done = new List<Step>(); List<string> told = new List<string>(), all = new List<string>(); string box = "";
            foreach (string line in steps)
            {
                string[] p = line.Split(new string[] { " > " }, StringSplitOptions.None), k = p[0].Split('#'); Step s = Step.Parse(k[1]); Spot at = k[0] == "" ? null : new Spot { Kind = k[0].Split(',')[0], Name = s.Target, X = int.Parse(k[0].Split(',')[1]), Y = 50 };
                bool ask; string say = o.Stops(s, at, done, told, box, out ask); all.Add(say == null ? "vai" : ask ? say : "não"); if (say != null) continue; if (at != null && (s.Verb == "clicar" || s.Verb == "escrever")) box = at.Name; done.Add(s); told.Add(k[1] + (p.Length > 1 ? " => " + p[1] : "")); o.Done(s, at, done, told, box);
            }
            return string.Join("; ", all.ToArray());
        }

        static string Same_(string what, Func<int, string> a)
        {
            switch (what)
            {
                case "assunto": return Topic.Title(a(0));
                case "cursor na barra":
                    {
                        List<Step> done = new List<Step>(); foreach (string x in a(2).Split(';')) if (x != "") done.Add(Step.Parse(x));
                        Sight w = Window_(a(0), a(1)); Step s = Step.Parse("escrever - | " + a(3)); string why;
                        return Guard.Judge(s, Direct.Aimed(s, null, w, done), w, "faz isso", "", new List<string> { "lojalua" }, out why).ToString();
                    }
                case "foto": using (MemoryStream m = new MemoryStream(Convert.FromBase64String(a(0)))) using (Bitmap b = new Bitmap(m)) { StringBuilder o = new StringBuilder(b.Width + "x" + b.Height); for (int y = 0; y < b.Height; y += 4) for (int x = 0; x < b.Width; x += 3) o.Append(' ').Append((b.GetPixel(x, y).ToArgb() & 0xFFFFFF).ToString("X6")); return o.ToString(); }
                case "fundo tirado": { double gone; using (Bitmap from = Drawing_(a(0))) using (Bitmap b = Cutout.Clear(from, out gone)) { if (b == null) return null; StringBuilder o = new StringBuilder(b.Width + "x" + b.Height + " " + Math.Round(gone * 10000) + " "); uint sum = 0; for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) sum = unchecked(sum * 31 + (uint)b.GetPixel(x, y).ToArgb()); o.Append(sum); for (int x = 0; x < b.Width; x += 3) o.Append(' ').Append(b.GetPixel(x, b.Height / 2).ToArgb().ToString("X8")); return o.ToString(); } }
                case "vale uma vez só": return Twice.Final(a(0)) ? "sim" : "não";
                case "pediu várias vezes": return Twice.Many(a(0)) ? "sim" : "não";
                case "duas vezes": return Again_(a(0), a(1), a(2).Split(new string[] { " ;; " }, StringSplitOptions.None));
                case "número coberto": return Which.Cover(a(0));
                case "quer tirar o fundo": return Cutout.Wanted(a(0)) ? "sim" : "não";
                case "o que desenhar": return Sketch.Wanted(a(0));
                case "quantos riscos": return Coats_(Planned_(a(0), a(1), a(2))).Split('|')[0].Trim();
                case "riscos": return Coats_(Planned_(a(0), a(1), a(2)));
                case "desenho lido": { SizeF z; return Listed_(Artist.Read(a(0), out z), new List<string>()); }
                case "desenho medido": { SizeF z; List<string> notes = new List<string>(); List<Artist.Shape> l = Measured_(a(0), a(1), notes, out z); return Listed_(l, notes); }
                case "desenho corrigido": return Artist.Patch(a(0), a(1));
                case "cores do desenho": return Colors_(a(0), a(1));
                case "letras exatas": return Grain.Exact(a(0), a(1));
                case "palavras pedidas": { List<string> l = Grain.Wanted(a(0)); return l.Count == 0 ? null : string.Join("|", l.ToArray()); }
                case "material": return Grain.Kind(a(0));
                case "jeito do desenho": return Flair.Of(a(0));
                case "peças mudadas": return Remade_(a, false);
                case "onde pinta de novo": return Remade_(a, true);
                case "desenho de fora": using (Bitmap b = Drawing_(a(0))) return Where_(Asked_<Artist.Touch>(a(2), "", "", delegate { return Retouch.Try(a(1), b, null, delegate { }, delegate { return false; }); }));
                case "desenho guardado": { SizeF z; List<Artist.Shape> l = Measured_(a(0), "", new List<string>(), out z); string o = Album.Write(l, z); l = Album.Read(o, out z); return Album.Write(l, z) == o ? o : "outro"; }
                case "recortes": return Collage.Svg(Collage.Read(a(0)), null);
                case "recortes remendados": { List<Collage.Piece> l = Collage.Mend(Collage.Read(a(0)), a(1)); return l == null ? null : Collage.Table(l); }
                case "encosta no desenho": return Anatomy.Touching(a(0)) ? "sim" : "não";
                case "se desenha": return Artist.Proper(a(0)) ? "sim" : "não";
                case "o que pensou": return Artist.Thought(a(0), a(1));
                case "imagem em outro tamanho":
                    {
                        string[] z = a(1).Split(' '); bool soft = z.Length > 2; using (Bitmap from = Drawing_(a(0))) using (Bitmap to = new Bitmap(int.Parse(z[0]), int.Parse(z[1]), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                        {
                            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(to)) { if (!soft) g.Clear(Color.White); g.InterpolationMode = soft ? System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear : System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; if (!soft) g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(from, new Rectangle(0, 0, to.Width, to.Height), new Rectangle(0, 0, from.Width, from.Height), GraphicsUnit.Pixel); }
                            List<string> o = new List<string>(); int y = to.Height / 2; for (int x = 0; x < to.Width; x++) { Color c = to.GetPixel(x, y); o.Add(c.R == c.G && c.G == c.B ? c.R.ToString() : (c.ToArgb() & 0xFFFFFF).ToString("X6")); } return string.Join(" ", o.ToArray());
                        }
                    }
                case "não tapa": return Lifted_(a(0), a(1), a(2));
                case "está no ar": return Vista.Floats(a(0)) ? "sim" : "não";
                case "mudar no desenho": { List<Retouch.Want> l = Retouch.Read(a(0)); return l == null ? null : string.Join(" + ", l.ConvertAll<string>(Wanted_).ToArray()); }
                case "cor dita": { Color c = Retouch.Hue(a(0)); return c.IsEmpty ? null : (c.ToArgb() & 0xFFFFFF).ToString("X6") + " " + Retouch.Called(c); }
                case "números das peças": { List<int> l = Retouch.Numbers(a(0), int.Parse(a(1))); return l == null ? null : "[" + string.Join(" ", l) + "]"; }
                case "onde entra": { int n; string side; float wide; return Retouch.Spot(a(0), int.Parse(a(1)), out n, out side, out wide) ? n + " " + side + " " + wide.ToString("0.###", CultureInfo.InvariantCulture) : null; }
                case "só o que muda":
                    using (Bitmap was = Drawing_(a(0))) using (Bitmap now = new Bitmap(was))
                    {
                        foreach (string p in a(1).Split(';')) if (p != "") Over_(now, p); Func<Bitmap, int[]> dots = delegate(Bitmap b) { int[] o = new int[b.Width * b.Height]; for (int i = 0; i < o.Length; i++) o[i] = b.GetPixel(i % b.Width, i / b.Width).ToArgb(); return o; };
                        Artist.Touch t = Retouch.Only(dots(was), dots(now), was.Width, was.Height, int.Parse(a(2)), int.Parse(a(3))); if (t.Picture == null) return null; uint sum = 2166136261; foreach (int c in dots(t.Picture)) unchecked { sum = (sum ^ (uint)(c & 0xFFFFFF)) * 16777619; }
                        string where = Math.Round(t.At.X * was.Width) + " " + Math.Round(t.At.Y * was.Height) + " " + t.Picture.Width + " " + t.Picture.Height + " " + (t.Key.ToArgb() & 0xFFFFFF).ToString("X6") + " " + sum; t.Picture.Dispose(); return where;
                    }
                case "balde": return Pours_(Planned_(a(0), "", ""), a(1));
                case "ficou igual":
                    {
                        Easel e = Planned_(a(0), "", ""); using (Bitmap shot = e.Show())
                        {
                            foreach (string p in a(1).Split(';')) if (p != "") Over_(shot, p); List<Coat> l = e.Again(shot);
                            return Math.Floor(e.Alike(shot) * 1000) + " | " + (l == null ? "tudo" : string.Join("; ", l.ConvertAll<string>(delegate(Coat c) { return c.Width + " " + c.Hex.Substring(1) + " " + c.Lines.Count; }).ToArray()));
                        }
                    }
                case "pesquisa em inglês": return English.Research(a(0)) ? "sim" : "não";
                case "lê o arquivo":
                    {
                        string at = Path.Combine(Path.GetTempPath(), "boxbox-comuns-" + Guid.NewGuid() + "." + a(0));
                        try
                        {
                            using (ZipArchive z = ZipFile.Open(at, ZipArchiveMode.Create)) for (int i = 2; a(i) != ""; i += 2) using (StreamWriter w = new StreamWriter(z.CreateEntry(a(i)).Open(), new UTF8Encoding(false))) w.Write(a(i + 1));
                            return Papers.Read(at, int.Parse(a(1)));
                        }
                        catch (System.Xml.XmlException) { return "danificado"; }
                        finally { File.Delete(at); }
                    }
                case "quanto falta": return Math.Floor(Quota.Span(a(0), new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(double.Parse(a(1))))).ToString();
                case "recusa":
                    {
                        NameValueCollection head = new NameValueCollection(); foreach (string x in a(3).Split('|')) if (x != "") head[x.Substring(0, x.IndexOf('='))] = x.Substring(x.IndexOf('=') + 1);
                        Quota.Heard = null; AiError e = Quota.Judge(a(0), int.Parse(a(1)), a(2), head); string told = ""; Func<long, string> n = delegate(long v) { return v < 0 ? "não informado" : v.ToString(); };
                        if (Quota.Heard != null) foreach (Quota q in Quota.Heard) told += "; " + q.Kind + " " + (q.Per ?? "não informado") + " " + n(q.Most) + " " + n(q.Left);
                        Quota.Heard = null; return e.Code + " " + Relief.Why(e) + " " + (a(0) == "gemini" && e.Daily ? "a virada" : e.Pause.ToString()) + told;
                    }
                case "descansa":
                    {
                        DateTime at = new DateTime(2026, 12, 29, 15, 0, 0); DateTime? t = Relief.Until(new AiError(int.Parse(a(0))) { Pause = int.Parse(a(1)), Daily = a(2) == "dia" }, int.Parse(a(3)), int.Parse(a(4)), at);
                        return t == null ? null : t.Value.Year == 9999 ? "nunca" : ((long)(t.Value - at).TotalSeconds).ToString();
                    }
                case "em português": return English.Turn(a(0));
                case "hora em português": return English.Time(a(0));
                case "conversa em inglês": case "disco em inglês": Lang.Use("en"); try { DateTime at = what == "disco em inglês" ? DateTime.MinValue : DateTime.Parse(a(0), CultureInfo.InvariantCulture); return what == "disco em inglês" ? Disk_(a(0), a(1)) : string.Join(" ¦ ", Talked_(new Diary(), ref at, a(1)).ToArray()); } finally { Lang.Use("pt"); }
                case "chamada": return Called_(Ai.Meant(a(0), Kit.Declared));
                case "conta exata": { double v; return Kit.Eval(a(0), out v) ? v.ToString("#,##0.########", Talk.Br) : null; }
                case "fala da pessoa": { string v = Proof.Voice(a(0)); return v == "" ? null : v; }
                case "fala de si": return Proof.Own(a(0)) ? "sim" : "não";
                case "pediu para esquecer": return Proof.Drops(a(0)) ? "sim" : "não";
                case "é da pessoa": case "é o nome dela": case "é o orçamento dela":
                    {
                        Diary d = new Diary(); foreach (string x in a(2).Split('¦')) if (x.Trim() != "") d.Talk.Add(new Line { Mine = true, Text = x.Trim(), Time = "2026-12-30T09:00:00" }); Around r = new Around(); r.Read = delegate { return d; };
                        return (what == "é da pessoa" ? Proof.Of(a(0), a(1), r) : what == "é o nome dela" ? Proof.Gave(a(0), a(1), r) : Proof.Gave(decimal.Parse(a(0), CultureInfo.InvariantCulture), a(1), r)) ? "sim" : "não";
                    }
                case "dia da agenda": { bool timed; DateTime? t = Ai.Day(a(0), out timed); return t == null ? null : t.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + (timed ? "" : ", o dia todo"); }
                case "quanto vale": return Web.Rate(a(0), a(1), decimal.Parse(a(2), CultureInfo.InvariantCulture), a(3) == "sim");
                case "ferramentas":
                    {
                        DateTime now = DateTime.Parse(a(0), CultureInfo.InvariantCulture); Diary d = a(1) == "" ? new Diary() : Diary.Parse(a(1)); Talked_(d, ref now, a(2)); d.Quick = false; d.Heard(true, a(3), now); Around r = new Around(); r.Now = now; r.Read = delegate { return d; }; r.Edit = delegate(Action<Diary> f) { f(d); };
                        Kit k = new Kit(r, a(3)); List<string> o = new List<string>(); foreach (string x in a(4).Split('¦')) { string s = x.Trim(); int i = s.IndexOf(' '); o.Add(k.Run(s.Substring(0, i), Store.Js().Deserialize<Dictionary<string, object>>(s.Substring(i + 1))).Replace("\n", " / ")); }
                        return string.Join(" ¦ ", o.ToArray()) + " # " + Dump_(d);
                    }
                case "disco": return Disk_(a(0), a(1));
                case "receita de um texto": case "receita de uma página": { Recipe r = what == "receita de um texto" ? Cook.FromText(a(0)) : Cook.FromPage(a(0), "x"); return r == null ? "nada" : r.Title + " / " + r.Serves + " / " + string.Join("; ", r.Needs.ToArray()) + " / " + string.Join("; ", r.Steps.ToArray()) + " / " + string.Join(" ", r.Steps.ConvertAll<string>(delegate(string x) { return Recipe.Wait(x).ToString(CultureInfo.InvariantCulture); }).ToArray()); }
                case "comando da cozinha": return Cook.Command(a(0)) ?? "nada";
                case "arquivo ou tela": return Papers.Wanted(a(0)) ? "arquivo" : "tela";
                case "critérios lidos": { List<string> r_ = Craft.Read(a(0)); return r_.Count == 0 ? null : string.Join("/", r_.ToArray()); }
                case "critério cumprido": return string.Join("/", Craft.Sort(new List<string>(a(0).Split('\n')), new List<string>(a(1).Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)), a(2)).ConvertAll<string>(delegate(Merit m) { return m.Met ? "sim: " + m.Proof : "não: " + m.Lacks; }).ToArray());
                case "critério mudado": { char what_; int which_; string to_; return Craft.Asked(a(0), out what_, out which_, out to_) ? what_ + "" + which_ + " " + to_ : null; }
                case "apresentação": return Shown_(a(0));
                case "disco planilha": return Sheet_(a(0), a(1), a(2));
                case "diz que fez": return Brain.Claims(a(0)) ? "sim" : "não";
                case "tarefa marcada": { DateTime now = DateTime.Parse(a(1), CultureInfo.InvariantCulture); string rest; Chore c = Chore.Schedule(a(0), now, out rest); return c == null ? null : c.When + " | " + c.Next + " | " + rest; }
                case "uma vez só": { DateTime now = DateTime.Parse(a(1), CultureInfo.InvariantCulture); string rest; Chore c = Chore.Single(a(0), now, out rest); return c == null ? null : c.Once + " | " + rest; }
                case "fica de olho": { Chore c = Chore.Watch(a(0), DateTime.Parse(a(1), CultureInfo.InvariantCulture)); return c == null ? null : c.Eye + " | " + c.Every; }
                case "pedido de meta": return Goal.Asked(a(0));
                case "meta provada": return Goal.Proven(a(0), a(1)) ? "sim" : "não";
                case "meta do mundo": return Goal.Worldly(a(0)) ? "sim" : "não";
                case "metas": { Around r = new Around(); r.Now = DateTime.Parse(a(0), CultureInfo.InvariantCulture); Reply y = Goal.Answer(a(1), " " + string.Join(" ", Talk.Words(a(1)).ToArray()) + " ", new Diary(), r); return y == null ? null : y.Text; }
                case "tarefas": { DateTime now = DateTime.Parse(a(0), CultureInfo.InvariantCulture); return string.Join(" ¦ ", Tasked_(new Diary(), ref now, a(1)).ToArray()); }
                case "terminal pode": return Term.Refuse(a(0));
                case "terminal risco": return Term.Risk(a(0));
                case "terminal digitado": return Term.Typed(a(0));
                case "loja estado": return Loads.StateOf(long.Parse(a(0)), long.Parse(a(1)), long.Parse(a(2)));
                case "loja qual": return string.Join("; ", Brain.Which_(a(0), Games_(a(1))).ConvertAll<string>(delegate(Loads.Load x) { return x.Name; }).ToArray());
                case "loja diz":
                    {
                        Func<bool, List<Loads.Load>> had = Brain.Shelf_.Games; Around r = new Around(); r.Now = new DateTime(2026, 12, 30, 10, 0, 0); try { Brain.Shelf_.Games = delegate { return Games_(a(1)); }; Reply y = Brain.Stores(a(0), " " + string.Join(" ", Talk.Words(a(0)).ToArray()) + " ", new Diary(), r); return y == null ? null : y.Later != null ? y.Later() : y.Text; } finally { Brain.Shelf_.Games = had; }
                    }
                case "quanto joguei":
                    {
                        Around r = new Around(); r.Now = new DateTime(2026, 12, 30, 10, 0, 0); r.Games = new Dictionary<string, GameInfo>(); foreach (string one in a(1).Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { string[] p = one.Trim().Split('|'); GameInfo g = new GameInfo(); g.Name = p[0]; g.Before = int.Parse(p[1]); g.BeforeFrom = p[2] == "" ? null : p[2]; r.Games[p[0]] = g; }
                        Reply y = Brain.Rules(a(0), new Diary(), r); return y == null ? null : y.Text;
                    }
                case "conselho pede": return Sommelier.Asked(a(0)) ? "sim" : "não";
                case "ajuste diz":
                    {
                        Func<string, int, int> had = Switches.Do; string did = ""; try { Switches.Do = delegate(string w, int to) { if (!w.EndsWith("?")) did += " " + w + to; return w == "bluetooth?" ? 0 : w == "wifi?" ? 1 : w.EndsWith("?") ? 40 : 1; }; Reply y = Switches.Answer(" " + string.Join(" ", Talk.Words(a(0)).ToArray()) + " ", new Config()); return y == null ? null : y.Text + " |" + did; } finally { Switches.Do = had; }
                    }
                case "música pede": { Tune_ o = Songs.Parse(a(0)); return o == null || o.Kind == "find" || o.Kind == "which" || o.Kind == "volume" ? null : o.Kind + (o.App == null ? "" : "@" + o.App.Name); }
                case "espera": { string then_, eye = Moments.Eye(a(0), out then_) ?? Happens.Eye(a(0), out then_); return eye == null ? null : (eye + " > " + then_).Replace('|', '/'); }
                case "espera diz": return Moments.Say(a(0));
                case "vigia":
                    {
                        Watchman w = new Watchman(); Chore c = new Chore(); c.Id = "a"; c.Eye = a(0); c.Seen = a(1) == "" ? null : a(1); List<string> o = new List<string>(); foreach (string one in a(2).Split(' ')) { bool on = one == "s"; w.Game = delegate { return on; }; w.Running = delegate { return on; }; int n; if (!int.TryParse(one.TrimEnd('+', '-'), out n)) n = -1; w.Power = delegate { return new KeyValuePair<int, bool>(n, one.EndsWith("+")); }; o.Add(w.Look(c, new DateTime(2026, 12, 30, 10, 0, 0)) ?? "nada"); }
                        return string.Join(" ¦ ", o.ToArray()) + " # " + c.Seen;
                    }
                case "esperas":
                    {
                        Func<KeyValuePair<int, bool>> had = Moments.Power; try { Moments.Power = delegate { return new KeyValuePair<int, bool>(80, true); }; Diary d = new Diary(); List<string> o = new List<string>(); foreach (string one in a(0).Split('¦')) { string x = one.Trim(); Around r = new Around(); r.Now = new DateTime(2026, 12, 30, 10, 0, 0); r.Config = new Config(); r.Stats = new Stats(); Reply y = Moments.Answer(x, d, r) ?? Chore.Answer(x, " " + string.Join(" ", Talk.Words(x).ToArray()) + " ", d, r); o.Add(y == null ? "nada" : y.Text.Replace("\n", " / ")); } return string.Join(" ¦ ", o.ToArray()); } finally { Moments.Power = had; }
                    }
                case "tarefas na hora":
                    {
                        DateTime now = DateTime.Parse(a(0), CultureInfo.InvariantCulture), from = now; Diary d = new Diary(); Tasked_(d, ref now, a(1)); List<string> o = new List<string>(); foreach (string m in a(2).Split(','))
                        {
                            DateTime at = from.AddMinutes(int.Parse(m)); Around r = new Around(); r.Now = at; List<string> say = Chore.Due(d, at).ConvertAll<string>(delegate(Chore c) { Chore.Outcome x = c.Run(r, false); c.Settle(d); return x.Say ?? "quieta"; }); o.Add((say.Count == 0 ? "nada" : string.Join(" + ", say.ToArray())) + " [" + string.Join("; ", d.Chores.ConvertAll<string>(delegate(Chore c) { return c.State(at); }).ToArray()) + "]");
                        }
                        return string.Join(" ¦ ", o.ToArray());
                    }
                case "conversa": case "caderno": { DateTime now = DateTime.Parse(a(0), CultureInfo.InvariantCulture); Diary d = a(1) == "" ? new Diary() : Diary.Parse(a(1)); List<string> said = Talked_(d, ref now, a(2)); return what == "conversa" ? string.Join(" ¦ ", said.ToArray()) : Dump_(d); }
                case "onde parou":
                    {
                        DateTime now = new DateTime(2026, 12, 30, 9, 0, 0); Diary d = Diary.Parse(a(0)); List<string> o = new List<string>(); foreach (string x in a(1).Split('¦'))
                        {
                            Around r = new Around(); r.Now = now; r.Config = new Config(); r.Config.Repair(); string text = x.Trim(); Reply y = Brain.Takes(text, d, r) ?? Brain.Itself(text, d, r); if (y == null) { o.Add("nada"); continue; } d.Into = Topic.Now(d); d.Heard(true, text, now); d.Heard(false, y.Text, now); Topic at = Topic.Get(d, Topic.Now(d)); o.Add(y.Text + " [" + (at == null ? "" : at.Name) + "]");
                        }
                        return string.Join(" ¦ ", o.ToArray());
                    }
                case "conversa bem": if (a(0) == "mal") { string[] n = a(1).Split('/'); return Yes_(Fluent.Poor(new Spoke_ { Right = int.Parse(n[0]), Of = int.Parse(n[1]), Good = int.Parse(n[2]), Bad = int.Parse(n[3]) })); } else { string[] n = a(1).Split('¦'); int i = 0; return Fluent.Examine(delegate { return n[i++].Trim(); }, null).ToString(); }
                case "demora": return Yes_(Haste.Big(a(0), new Around(), new Diary()));
                case "toca":
                    {
                        DateTime now = DateTime.Parse(a(0), CultureInfo.InvariantCulture), from = now; Diary d = a(1) == "" ? new Diary() : Diary.Parse(a(1)); Talked_(d, ref now, a(2)); string at = Path.GetTempFileName(); try
                        {
                            File.WriteAllText(at, d.Json()); HashSet<string> rung = new HashSet<string>(); List<string> all = new List<string>(); foreach (string m in a(3).Split(',')) { List<string> say = new List<string>(); double left = Diary.Check(at, from.AddMinutes(int.Parse(m)), rung, say); all.Add(string.Join(" + ", say.ConvertAll<string>(delegate(string s) { return s == Diary.Summary ? "resumo" : s; }).ToArray()) + " (" + (left < 0 ? "nada" : Math.Round(left).ToString()) + ")"); }
                            return string.Join(" ¦ ", all.ToArray()) + " ¦ " + Dump_(Diary.Load(at));
                        }
                        finally { File.Delete(at); File.Delete(at + ".copia"); }
                    }
                case "quem vem depois": return Sequel.Beside(a(0), a(1));
                case "a outra data": return Sequel.Turn(a(0), a(1), a(2));
                case "veio o pedido": return Landed.Turned(a(0), Rows_(a(1)), a(2));
                case "feito de novo": return Landed.Redid(a(0), a(1), Rows_(a(2)), a(3));
                case "de novo": return Landed.Again(a(0), a(1));
                case "o que se quer": return Landed.Wanted(a(0));
                case "está dentro": { List<string> past = new List<string>(a(2).Split('|')); Sight list = Window_(a(1), "app.exe"); foreach (Spot x in list.Spots) if (x.Name.EndsWith(" (não dá)")) { x.Off = true; x.Name = x.Name.Substring(0, x.Name.Length - 9); } Spot at = Landed.Inside(a(0), list, delegate(string n) { return past.Contains(n); }); return at == null ? null : at.Name; }
                case "de graça na Epic": return Given_(delegate { return Gifts.Epic(a(0), DateTime.SpecifyKind(DateTime.Parse(a(1), CultureInfo.InvariantCulture), DateTimeKind.Utc)); });
                case "de graça na Steam": return Given_(delegate { return Gifts.Steam(a(0)); });
                case "de graça em outras": return Given_(delegate { return Gifts.Others(a(0), DateTime.Parse(a(1), CultureInfo.InvariantCulture)); });
                case "próxima dose": return Landed.Dose(a(0), a(1));
                case "quanto cresceu": return Landed.Grew(a(0), a(1));
                case "o que nega": return Landed.Denied(a(0), a(1), a(2));
                case "em quantas vezes": return Landed.Parts(a(0), a(1));
                case "virou resposta": return Landed.Echo(a(0), a(1), Rows_(a(2)), a(3));
                case "muitas do pedido": return Landed.Many(a(0), a(1), Rows_(a(2)), a(3));
                case "cabe gente": return Landed.Room(a(0), a(1));
                case "soma do total": return Landed.Total(a(0), Wits.Figures_(a(1)));
                case "outro assunto": return Landed.Offtopic(a(0), a(1), a(2)) ? "sim" : "não";
                case "já venceu": return Landed.Stale(a(1), a(2), DateTime.ParseExact(a(0), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                case "trocar ou tirar": return Landed.Swap(a(0), a(1), a(2).Split('|'));
                case "ainda está lá": return Landed.Still(a(0), a(1));
                case "foi aplicado": return Landed.Applied(a(0), a(1), Rows_(a(2)), a(3));
                case "quem faz o quê": return Landed.Role(a(0), a(1));
                case "item do pedido": { List<string> past = new List<string>(a(2).Split('|')); return Landed.Entry(a(0), Window_(a(1), "app.exe"), delegate(string n) { return past.Contains(n); }); }
                case "pergunta": return Runner.Asks(a(0)) ? "sim" : "não";
                case "casa": return Housed_(a(0));
                case "porta do roteador": return Doored_(a(0));
                case "programa de outros": return Lent_(a);
                case "visita": return Visited_(a);
                case "pedido em inglês": return Native.Fair(a(0), a(1), a(2));
                case "trabalho na tela": return Worked_(a);
                case "sem pressa": return Native.Plainer(a(0));
                case "número da tela": case "qual da tela": return Aimed_(what, a);
                case "outro lugar":
                    {
                        Func<List<string[]>> had = Apps.Source; try { Apps.Source = delegate { return new List<string[]> { new string[] { "Paint", "mspaint" }, new string[] { "Bloco de Notas", "notepad" }, new string[] { "Discord", "discord" }, new string[] { "Krita", "krita" }, new string[] { "Calculadora", "calc" } }; }; Apps.Forget(); switch (a(0)) { case "onde": return string.Join(", ", Yonder.To(a(1)).ToArray()); case "só abrir": return Yonder.Only(a(1)) ? "sim" : "não"; case "é dela": return Yonder.Meant(a(1), a(2), a(3)).ToString(); case "conta": { Sight s = new Sight(); foreach (string o in a(1).Split('|')) if (o != "") s.Others.Add(o); return Yonder.Told(s); } } } finally { Apps.Source = had; Apps.Forget(); } break;
                    }
                case "preço": return Wishes.Cost(a(0), delegate(string url) { return a(url.Contains("storesearch") ? 1 : 2); }, new DateTime(2026, 12, 30, 9, 0, 0));
                case "ordem": return Reflex.Acts(a(0)) ? "sim" : "não";
                case "correio": switch (a(0))
                    {
                        case "servidor": { string h = Letters.Host(a(1)); return h == null ? "não dá" : h == "" ? "inválido" : h; }
                        case "saída": return Outbox.Server(new Postbox { Address = a(1) });
                        case "endereço": return Outbox.Address(a(1)) ? "sim" : "não";
                        case "palavras": return Letters.Words(a(1));
                        case "escreve": { bool reply; string to, about, say; return Outbox.Split(a(1), out reply, out to, out about, out say) ? (reply ? "responde " : "") + to + "|" + about + "|" + say : null; }
                        default: return Posted_(a);
                    }
                case "contado aqui": switch (a(0)) { case "quantos": return Landed.Tally(a(1), a(2)); case "na frente": return Landed.Lead(a(1), a(2)); case "já acabou": return Landed.Ended(a(1), a(2)); case "acabou": return Landed.Out(a(1), a(2)); case "subiu": return Landed.Rose(a(1), a(2)); case "tem": return Landed.Stocked(a(1), a(2)); case "falta": return Landed.Lacks(a(1), a(2)); case "vizinho": return Landed.Ahead(a(1), a(2)); case "período": return Landed.Period(a(1), a(2)); case "paga": return Landed.Pays(a(1), a(2)); case "a hora de": return Landed.At(a(1), a(2)); case "falta até": return Landed.Until(a(1), a(2)); case "economiza": return Landed.Saves(a(1), a(2)); case "comigo": return Landed.Heads(a(1), a(2)); case "sem preço": return Landed.Unpriced(a(1), a(2)); } break;
                case "o certo ao lado":
                    {
                        Sight w = Window_(a(2), "app.exe"); foreach (Spot x in w.Spots) { if (x.Name.EndsWith(" (não dá)")) { x.Off = true; x.Name = x.Name.Substring(0, x.Name.Length - 9); } int k = x.Name.LastIndexOf(" ["); if (k > 0 && x.Name.EndsWith("]")) { x.Mark = x.Name.Substring(k + 2, x.Name.Length - k - 3); x.Name = x.Name.Substring(0, k); } }
                        List<string> had = new List<string>(a(4).Split('|')); Predicate<string> past = delegate(string n) { return had.Contains(n); };
                        switch (a(0)) { case "só um": return Landed.Only(a(1), w, past); case "opção": return Landed.Choice(a(1), a(3), w); case "caixa": return Landed.Ticked(a(1), a(3), w, past); case "guarda": return Wits.Keeps(a(1), a(3), w, past); case "falta salvar": return Wits.Unsaved(a(1), a(3), w, past); case "melhor": return Landed.Rather(a(1), a(3), w); case "caminhos": return string.Join("|", Native.Ways(a(1), w, past).ToArray()); case "lixeira": return Landed.Bins(a(1), w, past); case "sem perder": return Landed.Leaving(a(1), a(3), a(5), w, past); case "sai daqui": return Native.Leaves(a(1), w, past); case "caixa pronta": return Landed.Boxed(a(1), new List<string>(a(3).Split('|')), w, past); case "hora antiga": return Landed.Unmoved(a(1), w, past); case "um passo": return Landed.Notch(a(1), w); case "chegou no número": return Landed.Level(a(1), w); case "mesmo verbo": return Landed.Meant(a(1), Native.Ways(a(1), w, past)); case "volta cedo": return Native.Hasty(a(1), w, w.Spots.Find(delegate(Spot x) { return x.Name == a(3); }), past) ? "sim" : "não"; } break;
                    }
                case "linhas novas": { string l = string.Join(" | ", Native.News(new HashSet<string>(a(0).Split('|')), new HashSet<string>(a(1).Split('|')), a(2), a(3), a(4) == "" ? null : a(4), a(5) == "" ? null : a(5)).ToArray()); return l == "" ? null : l; }
                case "foi ditado": return Landed.Dictated(a(0), a(1));
                case "contador subiu": return Landed.Scored(a(0), a(1), a(2), a(3));
                case "uma palavra mudou": return Landed.Shifted(a(0), a(1), a(2));
                case "em outra língua": return Wits.Foreign(a(0), a(1), a(2)) ? "sim" : "não";
                case "falta valer": return Wits.Pending(a(0), a(1), a(2));
                case "mais de todos": return Wits.Ranked(a(0), a(1), a(2));
                case "última ou primeira": return Landed.First(a(0), a(1), a(2));
                case "não fala disso": return Runner.Blank(a(0)) ? "sim" : "não";
                case "troca de pessoa": { string who, line = Sequel.Without(a(0), a(1) == "" ? null : a(1), a(2), out who); return line == null ? null : line + " | " + who; }
                case "linha copiada errada": return Sequel.Real(a(0), a(1));
                case "pede conta": return Wits.Reckons(a(0)) ? "sim" : "não";
                case "números da tela": { List<string> l = Wits.Figures_(a(0)).ConvertAll<string>(delegate(object[] o) { return (o[0] + " = " + ((decimal)o[1]).ToString("0.##", CultureInfo.InvariantCulture) + " " + o[2]).TrimEnd(); }); return l.Count == 0 ? null : string.Join("; ", l.ToArray()); }
                case "conta da tela":
                    {
                        List<object[]> l = Wits.Figures_(a(1)); Func<string, List<object[]>> of = delegate(string s) { List<object[]> got = new List<object[]>(); foreach (string n in s.Split(',')) { int i; if (int.TryParse(n, out i) && i < l.Count) got.Add(l[i]); } return got; };
                        List<object[]> one = of(a(2)), parts = of(a(3)); object[] whole = one.Count == 0 ? null : one[one.Count - 1]; if (a(0) == "diferença") whole = Sequel.Whole(whole, parts); return Wits.Sum(a(0), whole, parts);
                    }
            }
            throw new ArgumentException("nobody answers " + what);
        }

        static string Called_(Dictionary<string, object> m)
        {
            if (m == null) return null; List<string> o = new List<string>(); foreach (KeyValuePair<string, object> x in (Dictionary<string, object>)m["arguments"]) o.Add(x.Key + "=" + (x.Value is bool ? (bool)x.Value ? "sim" : "não" : Convert.ToString(x.Value, CultureInfo.InvariantCulture))); return (m["name"] + " " + string.Join("; ", o.ToArray())).TrimEnd();
        }

        /// Folders of a person that does not exist, with these files, and what is asked about them: "diz" is a sentence of the person, "mexe"
        /// is done at once and "pergunta" waits for the yes. Then what is left on the disk.
        static string Disk_(string files, string asked)
        {
            string root = Path.Combine(Path.GetTempPath(), "boxbox-disco-" + Guid.NewGuid().ToString("N")), was = Drawer.Fake, kept = Drawer.Folder; Func<string, bool> bin = Shift.Bin; DateTime now = DateTime.Now; Func<string, string> same = delegate(string s) { s = s.Replace(root + "\\", "~/").Replace(root, "~").Replace('\\', '/').Replace("\n", " / "); s = System.Text.RegularExpressions.Regex.Replace(s, @"\d\d/\d\d/\d{4}", "DIA"); s = System.Text.RegularExpressions.Regex.Replace(s, @"[A-Z][a-z][a-z] \d{1,2}, \d{4}", "DIA"); return System.Text.RegularExpressions.Regex.Replace(s, @"\d{4}-\d\d(?!\d)", "MÊS"); };
            try
            {
                foreach (string n in "Downloads Desktop Documents Pictures Videos Music lista".Split(' ')) Directory.CreateDirectory(Path.Combine(root, n)); int hours = 1; foreach (string x in files.Split('|')) { string[] p = x.Split('='); string f = Path.Combine(root, p[0].Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, p.Length > 1 ? p[1] : "x"); File.SetLastWriteTime(f, now.AddHours(-hours++)); }
                Drawer.Fake = root; Drawer.Folder = Path.Combine(root, "lista"); Shift.Bin = delegate(string f) { File.Move(f, f + ".lixo"); return true; }; Diary d = new Diary(); Around r = new Around(); r.Now = now; List<string> o = new List<string>(); foreach (string part in asked.Split('¦'))
                {
                    string x = part.Trim(), says; int cut = x.IndexOf(' '); string how = x.Substring(0, cut), rest = x.Substring(cut + 1); if (how == "diz") { string was_ = rest; if (Lang.En) rest = English.Turn(rest) ?? rest; Reply y = Plugs.Answer(rest, d, r) ?? Drawer.Answer(rest, " " + string.Join(" ", Talk.Words(rest).ToArray()) + " ", d, r); says = y == null ? "nada" : y.Later != null ? y.Later() : y.Text; d.Heard(true, was_, now); }
                    else { string[] p = rest.Split(';'); Wish w = Shift.Order(p[0], p.Length > 1 ? p[1].Replace('+', '|') : "", p.Length > 2 ? p[2] : "", now, out says); if (w != null && how == "mexe") says = Shift.Do(w, now); else if (w != null) d.Wish = w; } d.Heard(false, says, now); o.Add(same(says));
                }
                List<string> left = new List<string>(); foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) if (!f.Contains("\\lista\\")) left.Add(same(f)); left.Sort(StringComparer.Ordinal); return string.Join(" ¦ ", o.ToArray()) + " # " + string.Join(", ", left.ToArray());
            }
            finally { Drawer.Fake = was; Drawer.Folder = kept; Shift.Bin = bin; Directory.Delete(root, true); }
        }

        /// A spreadsheet of a person that does not exist, what is asked of it, and what is left in it. "xlsx" is made from the table; ".csv" is that very text.
        static string Sheet_(string kind, string table, string asked)
        {
            string root = Path.Combine(Path.GetTempPath(), "boxbox-planilha-" + Guid.NewGuid().ToString("N")), was = Drawer.Fake, kept = Drawer.Folder, docs = Path.Combine(root, "Documents"), f = Path.Combine(docs, "contas." + kind); DateTime now = DateTime.Now; try
            {
                Directory.CreateDirectory(docs); Drawer.Fake = root; Drawer.Folder = Path.Combine(root, "lista"); Directory.CreateDirectory(Drawer.Folder); if (kind == "csv") File.WriteAllText(f, table, new System.Text.UTF8Encoding(false)); else File.WriteAllBytes(f, Papers.Sheet(table)); List<string> o = new List<string>(); foreach (string x in asked.Split('¦'))
                {
                    string s = x.Trim(' '); if (s == "desfaz") { o.Add(Drawer.Undo(null)); continue; } int i = s.IndexOf('='); string[] how = s.Substring(0, i).Split('@'); string say; Wish w = Cells.Order("contas." + kind, how.Length > 1 ? how[1] : "", how[0], s.Substring(i + 1), now, out say); o.Add(say); if (w != null) o.Add(Shift.Do(w, now)); now = now.AddSeconds(1);
                }
                return (string.Join(" ¦ ", o.ToArray()) + " # " + (kind == "csv" ? File.ReadAllText(f) : Papers.Read(f, 5000))).Replace("\n", " / ");
            }
            finally { Drawer.Fake = was; Drawer.Folder = kept; Directory.Delete(root, true); }
        }

        /// Each game with what is known of it. null: that is not a list.
        /// Each slide: what it is about, what is said aloud, and what is drawn on it, with its colors. Not where nor how big: the letters are others.
        static string Shown_(string text) { return string.Join(" ¦ ", Deck.Parse(text).Slides.ConvertAll<string>(delegate(Deck.Slide s) { List<string> l = s.Drawn.FindAll(delegate(Item_ i) { return i.Role != "number"; }).ConvertAll<string>(delegate(Item_ i) { string t = i.What == "list" ? string.Join("/", i.Lines.ToArray()) : i.What == "grid" ? string.Join("/", i.Rows.ConvertAll<string>(delegate(string[] r) { return string.Join("|", r); }).ToArray()) : i.What == "bars" ? string.Join("/", i.Bars.ConvertAll<string>(delegate(KeyValuePair<string, double> b) { return b.Key + "=" + b.Value.ToString(CultureInfo.InvariantCulture); }).ToArray()) + " " + i.Text : i.Text; return i.What + " " + i.Color + " " + i.Fill + " " + (t ?? "").Replace("\n", "/"); }); return s.Title + " (" + s.Note + ") " + s.Back + ": " + string.Join("; ", l.ToArray()); }).ToArray()); }
        static string Given_(Func<List<Freebie>> ask) { List<Freebie> l; try { l = ask(); } catch (InvalidOperationException) { return null; } return string.Join(" ¦ ", l.ConvertAll<string>(delegate(Freebie g) { return g.Title + "|" + g.Store + "|" + g.Link + "|" + g.From + "|" + g.Until + "|" + (g.Key ? "código" : ""); }).ToArray()); }
        static List<string> Rows_(string s) { return new List<string>(s.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); }

        /// The games of the stores: "name|store|state|got|total|size", with ";" between.
        static List<Loads.Load> Games_(string all) { List<Loads.Load> l = new List<Loads.Load>(); foreach (string one in all.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { string[] p = one.Trim().Split('|'); Loads.Load x = new Loads.Load(); x.Name = p[0]; x.Source = p[1]; x.App = p[0]; x.State = p[2]; x.Got = long.Parse(p[3]); x.Total = long.Parse(p[4]); x.Size = long.Parse(p[5]); l.Add(x); } return l; }

        /// The sentences between "¦". "+5 " in front: five minutes later. "? ": it was not for a rule.
        static List<string> Tasked_(Diary d, ref DateTime now, string all)
        {
            List<string> o = new List<string>(); foreach (string part in all.Split('¦'))
            {
                string x = part.Trim(); System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(x, @"^\+(\d+) "); if (m.Success) { now = now.AddMinutes(int.Parse(m.Groups[1].Value)); x = x.Substring(m.Length); }
                Around r = new Around(); r.Now = now; r.Config = new Config(); r.Stats = new Stats(); Reply y = Chore.Later_(x, d, r) ?? Chore.Answer(x, " " + string.Join(" ", Talk.Words(x).ToArray()) + " ", d, r); o.Add(y == null ? "nada" : y.Text.Replace("\n", " / "));
            }
            return o;
        }
        static List<string> Talked_(Diary d, ref DateTime now, string all)
        {
            List<string> o = new List<string>(); foreach (string part in all.Split('¦'))
            {
                string x = part.Trim(); if (x == "") continue; System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(x, @"^\+(\d+) "); if (m.Success) { now = now.AddMinutes(int.Parse(m.Groups[1].Value)); x = x.Substring(m.Length); } bool free = x.StartsWith("? "); if (free) x = x.Substring(2);
                Around r = new Around(); r.Now = now; string says = "Certo."; if (!free) { Reply y = Brain.Rules(Lang.En ? English.Turn(x) ?? x : x, d, r) ?? Brain.Bared(Lang.En ? English.Turn(x) ?? x : x, d, r); says = y == null ? "nada" : y.Later != null ? y.Later() : y.Text; } d.Quick = !free; d.Heard(true, x, now); d.Heard(false, says, now); o.Add(says.Replace("\n", " / "));
            }
            return o;
        }
        /// What is in the diary, in the same words for the two versions.
        static string Dump_(Diary d)
        {
            Dictionary<string, object> all = Store.Js().Deserialize<Dictionary<string, object>>(d.Json()); List<string> o = new List<string>(); Func<object, string, string> value = null; value = delegate(object v, string name)
            {
                if (v == null) return ""; if (v is bool) return (bool)v ? "sim" : "não"; if (v is int || v is decimal || v is double) return Convert.ToDecimal(v).ToString("0.###", CultureInfo.InvariantCulture); System.Collections.IEnumerable l = v is string ? null : v as System.Collections.IEnumerable;
                if (l != null) { List<string> s = new List<string>(); foreach (object x in l) if (x is string) s.Add((string)x); return string.Join(" ", s.ToArray()); } if (name == "Topic" || name == "Doubt") { Topic t = Topic.Get(d, (string)v); return t == null ? (string)v : t.Name; } return ((string)v).Replace("\n", " / ");
            };
            Action<string, string> list = delegate(string name, string fields) { List<string> s = new List<string>(); foreach (object x in (System.Collections.IEnumerable)all[name]) s.Add(string.Join("|", Array.ConvertAll<string, string>(fields.Split(' '), delegate(string f) { return value(((Dictionary<string, object>)x)[f], f); }))); if (s.Count > 0) o.Add(name + ": " + string.Join("; ", s.ToArray())); };
            list("Alarms", "Kind Text At Made"); list("Shopping", "Name Done"); list("Money", "Value Title Group Time Earned"); list("Pacts", "What Mine Due Done Timed"); list("Events", "Title At Minutes"); list("Notes", "Text Time"); list("Memories", "Text Time"); list("Topics", "Name Time Count About Doubt"); list("Talk", "Mine Topic");
            Dictionary<string, object> setup = (Dictionary<string, object>)all["Setup"]; foreach (string n in new string[] { "Refused", "Last", "City", "Name", "Mode" }) { string v = value(n == "Name" || n == "Mode" ? setup[n] : all[n], n); if (v != "" && v != "normal") o.Add(n + ": " + v); } if (d.Unsure) o.Add("Unsure"); return string.Join(" # ", o.ToArray());
        }

        /// What a sentence asks of a house that was made up: the service and what goes with it, or what is said back.
        static string Housed_(string text)
        {
            string sent = null; House was = House.Test; House.Test = new House { Address = "http://127.0.0.1" }; foreach (string g in "light.sala|Luz da Sala;light.quarto|Quarto;light.varanda|Luz da varanda;climate.quarto|Ar do quarto;cover.sala|Cortina da sala;fan.sala|Ventilador da sala;switch.cafe|Cafeteira;switch.abajur|Abajur azul;scene.filme|Filme;sensor.t|Temperatura da sala;sensor.u|Umidade do quarto".Split(';')) House.Test.All.Add(new Gadget { Id = g.Split('|')[0], Name = g.Split('|')[1] });
            House.Fake = delegate(string how, string path, string body) { if (how == "GET") return path.EndsWith("sensor.t") ? "{\"state\":\"23.4\",\"attributes\":{\"unit_of_measurement\":\"°C\"}}" : "{\"state\":\"unknown\",\"attributes\":{\"unit_of_measurement\":\"%\"}}"; sent = path.Substring(14) + " " + body; return "[]"; }; try { Reply r = House.Answer(" " + string.Join(" ", Talk.Words(text).ToArray()) + " "); if (r == null) return "nada"; string said = r.Later == null ? r.Text : r.Later(); return sent == null ? said : sent + " " + said; } finally { House.Fake = null; House.Test = was; }
        }
        /// The question about a door of a router that was made up, or what is asked back.
        static string Doored_(string text)
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-comuns-rede"), was = Lan.Folder; Func<Subnet> net = HomeTalk.Net; Directory.CreateDirectory(dir); try
            {
                Lan.Look(dir); Lan.Edit(delegate(Lan w) { w.All.Clear(); w.When = "2026-12-30 08:00:00"; w.All.Add(new Thing { Id = "g", Ip = "192.168.0.1", Kind = "router", Name = "Roteador", Here = true, Doors = new Dictionary<string, string> { { "igd", "http://192.168.0.1:1/a.xml" } } }); w.All.Add(new Thing { Id = "k", Ip = "192.168.0.12", Kind = "tv", Name = "Console da Bia", Here = true }); w.All.Add(new Thing { Id = "c", Ip = "192.168.0.21", Kind = "camera", Name = "Quintal", Here = true }); });
                HomeTalk.Net = delegate { return new Subnet { Mine = System.Net.IPAddress.Parse("192.168.0.10"), Gate = System.Net.IPAddress.Parse("192.168.0.1"), Bits = 24 }; }; Around a = new Around(); a.Now = new DateTime(2026, 12, 30, 9, 0, 0); Diary d = new Diary(); Reply r = HomeTalk.Answer(text, " " + string.Join(" ", Talk.Words(text).ToArray()) + " ", d, a); return r == null ? "nada" : (r.Text + (d.Wish == null ? "" : " / " + d.Wish.Tool + " " + d.Wish.Data)).Replace("\n", " / ");
            }
            finally { HomeTalk.Net = net; Lan.Look(was); try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
        /// A sentence, and the letters that are in the box: "uid¦head¦body" each.
        static string Posted_(Func<int, string> a)
        {
            List<string[]> l = new List<string[]>(); for (int i = 2; a(i) != ""; i++) l.Add(a(i).Split('¦')); Diary d = new Diary(); Around r = new Around(); r.Now = new DateTime(2026, 12, 30, 9, 0, 0); r.Edit = delegate(Action<Diary> e) { e(d); };
            Letters.Fake = delegate { return new Postman_(Posted(l.ToArray())); }; try { string text = a(1), all = " " + string.Join(" ", Talk.Words(text).ToArray()) + " "; Reply y = a(0) == "manda" ? Outbox.Answer(text, d, r) : Letters.Answer(text, all, r); return y == null ? "nada" : (y.Later != null ? y.Later() : y.Text).Replace("\n", " / "); } finally { Letters.Fake = null; }
        }

        /// What is accepted as a program of others, what may get an "always", the question, and the shape of the data.
        static string Lent_(Func<int, string> a)
        {
            if (a(0) == "liga") { string bad; List<Plug> l = Plugs.Parse(a(1), out bad); return bad ?? string.Join(" + ", l.ConvertAll<string>(delegate(Plug p) { string s = p.Name + " [" + p.Id + "] " + p.Says; foreach (KeyValuePair<string, string> x in p.Env) s += " " + x.Key + "=" + x.Value; foreach (KeyValuePair<string, string> x in p.Headers) s += " " + x.Key + ": " + x.Value; return s; }).ToArray()); }
            if (a(0) == "forma") return Ai.Js().Serialize(Wire.Shape(Ai.Js().DeserializeObject(a(1)), 0));
            Gift g = new Gift { Name = a(1), About = a(2), Shape = a(3), Reads = a(0) != "calma sem dizer" }; Dictionary<string, object> with = (a(4) == "" ? new Dictionary<string, object>() : Ai.Js().DeserializeObject(a(4))) as Dictionary<string, object>;
            return a(0) == "pergunta" ? Plugs.Tell(new Plug { Name = "Lua" }, g, with).Replace("\n", " / ") : Calm.Is(g, with) ? "sempre" : "toda vez";
        }

        /// The numbers of a screen and the names in it, against what was asked.
        /// What is said about the work on the screen, before it, while it goes on and after it.
        static string Worked_(Func<int, string> a)
        {
            string s = a(1); switch (a(0))
            {
                case "resposta": { string[] kinds = { "ok", "vazia", "busca", "chamada", "pensamento", "alfabeto", "idioma", "repetida", "confusa" }; int[] all = { Dross.None, Dross.Empty, Dross.Query, Dross.Call, Dross.Thought, Dross.Foreign, Dross.Tongue, Dross.Loop, Dross.Babble }; return kinds[Array.IndexOf(all, Dross.Of(a(2), s, s))]; }
                case "ia buscar": return Dross.Wanted(s); case "de dentro": return Dross.Bare(s); case "quebrada": return Yes_(Dross.Murky(s)); case "não entendeu": return Dross.Asking(s); case "critério": return Yes_(Craft.Fits(s));
                case "fala de si": return Yes_(Deed.Itself(s)); case "responde": return Yes_(Deed.Answers(s)); case "corrige": return Yes_(Deed.Corrects(s)); case "muda": return Yes_(Deed.Amends(s)); case "volta": return Yes_(Deed.Resumes(s)); case "junta": return Deed.Mend(s, a(2), a(3));
                case "qual": { Which c = Which.Read(s); return c.Color ?? (c.In(3) >= 0 ? c.In(3).ToString() : c.Name); } case "qual já dita": { string w = Which.Told(s); return w == "" ? null : w; }
                case "aprende": { string n; return !Lesson.Wanted(s, out n) ? null : n == "" ? "(sem nome)" : n; } case "endereço": return Lesson.Clean(s); case "guia": return Yes_(Guide.Wanted(s)); case "procurado": return Guide.Sought(s); case "de olho": return Vigil.Wanted(s); case "para": return Yes_(Reach.Ends(s));
                case "segura": return Amid.Holds(s, new int[] { Amid.None, Amid.Works, Amid.Asks, Amid.Sure }[int.Parse(a(2))]) ? "fica" : "outro"; case "enquanto": return Amid.Read(s).ToString();
                case "data": return Clock.Human(s, a(2), new DateTime(2026, 12, 30, 9, 0, 0));
            }
            return "?";
        }
        static string Yes_(bool is_) { return is_ ? "sim" : "não"; }
        static string Aimed_(string what, Func<int, string> a)
        {
            if (what == "número da tela") switch (a(0)) { case "ganha": return Abacus.Best(a(1), a(2), a(3)); case "dura": return Abacus.Lapse(a(1), a(3)); case "prova": return Abacus.Proven(a(1), a(2), a(3)) ? "sim" : "não"; case "linha": return Abacus.Tells(a(1), a(2), a(3)); case "números": return string.Join("; ", Abacus.Figs(a(1)).ConvertAll<string>(delegate(Abacus.Fig f) { return f.Kind + " " + f.V.ToString("0.##", CultureInfo.InvariantCulture); }).ToArray()); case "resto": return Abacus.Rest(a(1)); case "rumo": { Abacus.Goal g = Abacus.Aim(a(1)); return g == null ? null : g.Way + " " + g.Rank + " " + (g.Kinds == null ? "tudo" : string.Join(",", g.Kinds)) + " " + (g.Unit ?? ""); } }
            Sight w = Marked_(a(2)); List<string> had = new List<string>((a(4) ?? "").Split('|')); Predicate<string> past = delegate(string n) { return had.Contains(n); };
            switch (a(0)) { case "número": return Abacus.Rather(a(1), a(3), w); case "nada abre": return Abacus.Bare(w) ? "sim" : "não"; case "fala": return Compass.Says(a(1), a(3), w.Title, a(4) == "perto").ToString(); case "vai": return Compass.To(a(1), w, past); case "melhor": return Compass.Better(a(1), a(3), w, past); case "faz": return Compass.Acts(a(1), a(3)) ? "sim" : "não"; case "desfaz": return Compass.Offers(a(1), a(3), Marked_(a(5)), w, a(6), past); case "só abriu": return Compass.Walked(a(1), a(3), a(4), a(5)); case "paga": return Compass.Costly(a(1), a(3)); case "estraga": return Wits.Ruins(a(1), a(3)); case "pergunta": return Runner.Asks(a(1)) ? "sim" : "não"; } return "?";
        }
        static Sight Marked_(string all)
        {
            Sight w = Window_(all, "app.exe"); foreach (Spot x in w.Spots) { if (x.Name.EndsWith(" (não dá)")) { x.Off = true; x.Name = x.Name.Substring(0, x.Name.Length - 9); } int k = x.Name.LastIndexOf(" ["); if (k > 0 && x.Name.EndsWith("]")) { x.Mark = x.Name.Substring(k + 2, x.Name.Length - k - 3); x.Name = x.Name.Substring(0, k); } } return w;
        }
        /// Another program of this computer at the door: what is hidden, who comes in, and what is answered.
        static string Visited_(Func<int, string> a)
        {
            if (a(0) == "cobre") return Porter.Cover(a(1)); if (a(0) == "chaves") return Sessions.Mask(a(1));
            Porch porch = new Porch { On = a(0) != "porta fechada", Token = "chave-de-teste-que-ninguem-adivinha" }; Diary diary = new Diary(); Around r = new Around { Now = new DateTime(2026, 12, 30, 9, 0, 0) }; r.Read = delegate { return diary; }; r.Edit = delegate(Action<Diary> c) { c(diary); }; diary.Ring("reminder", "ligar para o Leo", r.Now.AddHours(2)); diary.Ring("timer", "bolo", r.Now.AddMinutes(20));
            Porter x = new Porter(delegate { return porch; }, delegate { return r; }, delegate { }); Dictionary<string, string> head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); int code;
            if (a(0).StartsWith("porta")) { string lines = ""; foreach (string h in a(3).Split(';')) if (h != "") lines += h.Replace("CHAVE", porch.Token) + "\r\n"; Call_(x, a(1), a(2), lines, a(4) == "-" ? null : a(4), out code); return code.ToString(); }
            foreach (string h in a(1).Split(';')) if (h != "") head[h.Substring(0, h.IndexOf(':'))] = h.Substring(h.IndexOf(':') + 1).Trim(); foreach (string f in a(2).Split(',')) if (f != "") porch.Free.Add(f);
            if (a(4) != "") { double[] n = Array.ConvertAll<string, double>(a(4).Split(' '), delegate(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }); r.Stats = new Stats { CpuTemp = n[0], CpuUse = n[1], CpuMhz = n[2], CpuWatts = n[3], GpuTemp = n[4], GpuUse = n[5], GpuMhz = n[6], GpuWatts = n[7], VideoUsed = n[8], VideoTotal = n[9], FreeGb = n[10], TotalGb = n[11] }; }
            object said = x.Take(a(3), head, porch, out code); return code + " " + (said == null ? "nada" : Ai.Js().Serialize(said));
        }

        /// How many were read, and every one that is different.
        /// The two sides of the closed files: "fecha" writes a folder for nucleo/linha/tests/cofre.rs, "abre" reads what it left there.
        public static string Chest_(string dir, string step)
        {
            string f = Path.Combine(dir, Diary.Name), home = Path.Combine(dir, "casa.json"), old = Path.Combine(dir, Past.Name); if (step == "fecha")
            {
                Store.Write(f, "{\"Notes\":[]}", true); Store.Write(f, "{\"Notes\":[{\"Text\":\"Regar a horta da Ana, às 7h\",\"Time\":\"2026-01-01 08:00:00\"}]}", true); Store.Write(home, "{\"Address\":\"http://127.0.0.1:1\",\"Nome\":\"Horta da Ana, às 7h\"}", true);
                Past.Add(dir, new List<Line> { new Line { Text = "antiga 1, às 7h", Mine = true }, new Line { Text = "antiga 2" } }); File.AppendAllText(old, "{\"Mine\":true,\"Text\":\"de uma versão antiga\"}\n"); Past.Add(dir, new List<Line> { new Line { Text = "antiga 3" } }); return "ok    fechado";
            }
            List<string> bad = new List<string>(); foreach (string x in new string[] { f, f + Store.Copy, home, home + Store.Copy }) if (!Crypt.Closed(x) || !Store.Whole(x)) bad.Add(Path.GetFileName(x)); Diary d = Diary.Load(f); if (d.Notes.Count != 2 || !d.Notes.Exists(delegate(Jot n) { return n.Text == "Regar a horta da Ana, às 7h"; }) || !d.Notes.Exists(delegate(Jot n) { return Talk.Plain(n.Text).Contains("podar a couve"); })) bad.Add("notas");
            if (!Store.Text(home).Contains("Feito aqui, às 8h") || !Crypt.Text(home + Store.Copy).Contains("Horta da Ana, às 7h")) bad.Add("casa"); List<Line> l = Past.Load(dir); if (l.Count < 11 || l[0].Text != "antiga 1, às 7h" || !l.Exists(delegate(Line x) { return x.Text == "pergunta 0"; }) || !l.Exists(delegate(Line x) { return x.Text == "resposta 0"; })) bad.Add("antigas: " + l.Count);
            foreach (string s in File.ReadAllLines(old)) if (s != "" && !Crypt.IsRow(s) && !s.Contains("de uma versão antiga")) bad.Add("linha às claras"); return bad.Count == 0 ? "ok    o C# e o Rust abrem os arquivos cifrados um do outro, " + l.Count + " linhas antigas" : "FALHA cofre: " + string.Join(", ", bad.ToArray());
        }
        public static string Common(string file)
        {
            Lang.Use("pt"); System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("pt-BR"); int read = 0, bad = 0; StringBuilder wrong = new StringBuilder();
            foreach (string row in File.ReadAllLines(file))
            {
                if (row == "" || row[0] == '#') continue;
                string[] f = Array.ConvertAll<string, string>(row.Split('\t'), System.Text.RegularExpressions.Regex.Unescape); string got;
                try { got = Same_(f[1], delegate(int i) { return i + 2 < f.Length ? f[i + 2] : ""; }) ?? "nada"; } catch (Exception e) { got = e.GetType().Name + ": " + e.Message; }
                read++; if (got != f[0]) { bad++; wrong.Append("\n  " + row + "\n    -> " + got); }
            }
            return (bad == 0 && read >= 20 ? "ok    " : "FALHA ") + "comuns.txt: " + read + " casos, " + bad + " diferentes" + wrong;
        }
    }
}
