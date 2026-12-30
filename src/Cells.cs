using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace BoxBox
{
    /// Writes in a spreadsheet that already exists, without opening Excel: new lines at the end, or one cell for another. Everything else in the file stays as it was: colours, sums, other tables.
    /// The whole file from before is kept, so it goes back with one word. It never writes over a sum, never writes a formula, and refuses what it does not understand.
    static class Cells
    {
        internal const string Op = "planilha", Kept = "planilhas-de-antes"; const long Most = 30L << 20; const int Lines = 500;
        sealed class No : Exception { internal No(string why) : base(why) { } }

        // ---- the request
        internal static bool Meant(string said) { return Shift.Meant(said) || Regex.IsMatch(Talk.Plain(said ?? ""), @"\b(?:acrescent\w*|adicion\w*|inclu\w*|anot\w*|lanc(?:a|e|ar)|atualiz\w*|corrig\w*|preench\w*|escrev\w*|registr\w*|edit\w*|alter\w*|add|append|change|update|fill|write|fix)\b"); }
        /// The order, already tried on a copy in memory: what it says it will do is what fits. null with the reason why not.
        internal static Wish Order(string file, string sheet, string what, string text, DateTime now, out string say)
        {
            string p = Talk.Plain(what ?? "").Trim(), op = p.StartsWith("acr") || p.StartsWith("adi") || p.StartsWith("inc") ? "acrescentar" : p.StartsWith("tro") || p.StartsWith("mud") || p.StartsWith("alt") || p.StartsWith("cor") ? "trocar" : null; if (op == null) { say = "Use acrescentar ou trocar."; return null; } if (string.IsNullOrEmpty((text ?? "").Trim())) { say = "Falta dizer o que escrever."; return null; }
            string f, bad = Shift.One(file, out f); if (bad != null) { say = bad; return null; } string end = Path.GetExtension(f).ToLowerInvariant(); if (end != ".xlsx" && end != ".csv") { say = Lang.T("Só escrevo em planilhas .xlsx e .csv."); return null; }
            List<string> told = new List<string>(); string tab; try { Write(f, sheet, op, text, told, out tab); } catch (No e) { say = e.Message; return null; } catch (Exception e) { say = Why(e); if (say == null) throw; return null; }
            Wish w = new Wish { Plug = Shift.Id, Tool = Op, Data = Ai.Js().Serialize(Ai.Map("arquivo", f, "aba", sheet ?? "", "acao", op, "texto", text)), Time = Store.Stamp(now) }; string l = ""; for (int i = 0; i < told.Count && i < 12; i++) l += "\n• " + told[i]; if (told.Count > 12) l += Lang.T("\n… e mais ") + (told.Count - 12); say = w.Ask = Lang.T("Posso escrever na planilha ") + Path.GetFileName(f) + (tab == "" ? "" : Lang.T(", aba ") + tab) + "?" + l + Lang.T("\nPara fazer, diga “pode fazer”."); return w;
        }
        static string Why(Exception e) { return e is IOException && !(e is InvalidDataException) ? Lang.T("A planilha está aberta em outro programa. Feche e peça de novo.") : e is UnauthorizedAccessException ? Lang.T("O Windows não deixou mexer nessa planilha.") : e is InvalidDataException || e is XmlException || e is FormatException || e is NullReferenceException ? Lang.T("Não entendi o formato dessa planilha, então não mexi nela.") : null; }
        internal static string Do(Wish w, DateTime now)
        {
            object o = null; try { o = Ai.Js().DeserializeObject(w.Data); } catch (ArgumentException) { } string f, bad = Shift.One(Ai.Get(o, "arquivo") as string, out f); if (bad != null) return bad; if (Drawer.Folder == null) return Lang.T("Não consegui gravar a lista do desfazer, então não mexi em nada."); string made = null, back = null; bool put = false; try
            {
                List<string> told = new List<string>(); string tab; byte[] was = File.ReadAllBytes(f), next = Write(f, Ai.Get(o, "aba") as string, Ai.Get(o, "acao") as string, Ai.Get(o, "texto") as string, told, out tab); string home = Path.Combine(Drawer.Folder, Kept); Directory.CreateDirectory(home); back = Path.Combine(home, Guid.NewGuid().ToString("N") + Path.GetExtension(f)); File.WriteAllBytes(back, was);
                List<Moved> all = Drawer.Load(); Moved m = new Moved { Time = Store.Stamp(now), What = Op, Folder = Print(next) }; m.Files.Add(new string[] { f, back }); all.Add(m); if (!Drawer.Save(all)) return Lang.T("Não consegui gravar a lista do desfazer, então não mexi em nada."); made = Path.Combine(Path.GetDirectoryName(f), "~" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp"); File.WriteAllBytes(made, next);
                try { File.Replace(made, f, null); put = true; } finally { if (!put) { all.Remove(m); Drawer.Save(all); } } Sweep(home, all); return (Ai.Get(o, "acao") as string == "trocar" ? told.Count == 1 ? Lang.T("Troquei 1 célula em ") : Lang.T("Troquei ") + told.Count + Lang.T(" células em ") : told.Count == 1 ? Lang.T("Acrescentei 1 linha em ") : Lang.T("Acrescentei ") + told.Count + Lang.T(" linhas em ")) + Path.GetFileName(f) + (tab == "" ? "" : Lang.T(", aba ") + tab) + Lang.T(". Para voltar, diga “desfaz os arquivos”.");
            }
            catch (No e) { return e.Message; } catch (Exception e) { string say = Why(e); if (say == null) throw; return say; } finally { if (!put) foreach (string x in new string[] { made, back }) if (x != null) try { File.Delete(x); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        static string Print(byte[] b) { using (SHA256 h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(b)); }
        /// The ones that no undo needs any more.
        static void Sweep(string home, List<Moved> all) { foreach (string x in Directory.GetFiles(home)) if (!all.Exists(delegate(Moved m) { return m.What == Op && m.Files.Exists(delegate(string[] f) { return string.Equals(f[1], x, StringComparison.OrdinalIgnoreCase); }); })) try { File.Delete(x); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Puts the file from before back, only if nobody wrote in it since. done: it does not have to be tried again.
        internal static string Undo(Moved m, out bool done)
        {
            done = false; string f = m.Files[0][0], back = m.Files[0][1], made = null; try { if (!File.Exists(back) || !File.Exists(f)) { done = true; return Lang.T("Não achei mais a planilha para voltar."); } if (Print(File.ReadAllBytes(f)) != m.Folder) { done = true; return Path.GetFileName(f) + Lang.T(" já mudou depois disso, então não voltei nada, para não perder o que é novo."); } made = Path.Combine(Path.GetDirectoryName(f), "~" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp"); File.Copy(back, made); File.Replace(made, f, null); done = true; return Lang.T("Voltei a planilha como estava: ") + Path.GetFileName(f) + "."; }
            catch (IOException) { return Lang.T("A planilha está aberta em outro programa. Feche e diga de novo “desfaz os arquivos”."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou mexer nessa planilha."); } finally { if (made != null) try { File.Delete(made); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        // ---- the writing. told: each thing done, for the person
        static byte[] Write(string file, string sheet, string op, string text, List<string> told, out string tab)
        {
            if (new FileInfo(file).Length > Most) throw new No(Lang.T("Essa planilha é grande demais para eu escrever nela.")); bool csv = file.EndsWith(".csv", StringComparison.OrdinalIgnoreCase); List<string[]> rows = op == "trocar" ? Pairs(text) : Papers.Rows(text); if (rows.Count == 0) throw new No("Falta dizer o que escrever."); if (rows.Count > Lines) throw new No("São linhas demais de uma vez. Até " + Lines + "."); byte[] was; using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { was = new byte[s.Length]; int n = 0, k; while (n < was.Length && (k = s.Read(was, n, was.Length - n)) > 0) n += k; } tab = ""; return csv ? Csv(was, op, rows, told) : Xlsx(was, sheet, op, rows, told, out tab);
        }
        /// "B3; 120,50", one for each line.
        static List<string[]> Pairs(string text)
        {
            List<string[]> l = new List<string[]>(); foreach (string r in text.Split('\n')) { string s = r.Trim(); if (s == "") continue; Match m = Regex.Match(s, @"^\$?([A-Za-z]{1,3})\$?([1-9]\d{0,6})\s*[;:=|\t]\s*(.*)$"); if (!m.Success) throw new No("Escreva cada troca assim: B3; valor novo."); l.Add(new string[] { m.Groups[1].Value.ToUpperInvariant() + m.Groups[2].Value, m.Groups[3].Value.Trim() }); } return l;
        }
        static int Col(string at) { int n = 0; foreach (char c in at) if (c >= 'A' && c <= 'Z') n = n * 26 + c - 'A' + 1; else break; return n; }
        static string Name(int c) { string s = ""; for (; c > 0; c = (c - 1) / 26) s = (char)('A' + (c - 1) % 26) + s; return s; }
        static int Row(string at) { return int.Parse(Regex.Match(at, @"\d+$").Value, CultureInfo.InvariantCulture); }
        /// A number, a price, a percentage or a day, the way Excel keeps it. false: it is text, and so is anything that looks like a formula.
        internal static bool Number(string v, out double n)
        {
            n = 0; v = (v ?? "").Trim(); DateTime day; if (DateTime.TryParseExact(v, "dd/MM/yyyy", Talk.Br, DateTimeStyles.None, out day) && day.Year > 1900) { n = day.ToOADate(); return true; } Match m = Regex.Match(v, @"^(?:R\$ ?)?(-?(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d+)?|-?\d+\.\d+)( ?%)?$"); if (!m.Success) return false; string s = m.Groups[1].Value; if (s.Length > 15 || Regex.IsMatch(s, @"^-?0\d")) return false; /* a code, not a quantity */ n = double.Parse(Regex.IsMatch(s, @"^-?\d+\.\d+$") && !Regex.IsMatch(s, @"\.\d{3}$") ? s : s.Replace(".", "").Replace(',', '.'), CultureInfo.InvariantCulture); if (m.Groups[2].Success) n /= 100; return true;
        }

        static byte[] Csv(byte[] was, string op, List<string[]> rows, List<string> told)
        {
            Encoding e = new UTF8Encoding(false, true); int skip = was.Length > 2 && was[0] == 0xEF && was[1] == 0xBB && was[2] == 0xBF ? 3 : 0; if (was.Length > 1 && (was[0] == 0xFF || was[0] == 0xFE)) throw new InvalidDataException(); string s; try { s = e.GetString(was, skip, was.Length - skip); } catch (DecoderFallbackException) { e = Encoding.GetEncoding(1252); s = e.GetString(was); } string nl = s.Contains("\r\n") ? "\r\n" : "\n"; bool closed = s == "" || s.EndsWith("\n"); List<string> lines = new List<string>(s.Replace("\r\n", "\n").Split('\n')); if (closed) lines.RemoveAt(lines.Count - 1);
            string head = lines.Count == 0 ? ";" : Regex.Replace(lines[0], "\"[^\"]*\"", ""); char by = ';'; int most = 0; foreach (char c in new char[] { ';', ',', '\t', '|' }) { int n = head.Split(c).Length; if (n > most) { most = n; by = c; } }
            if (op == "trocar") foreach (string[] r in rows)
            {
                int y = Row(r[0]) - 1, x = Col(r[0]) - 1; foreach (string l in lines) if (l.Split('"').Length % 2 == 0) throw new InvalidDataException(); /* a text with more than one line: the lines of the file are not the lines of the table */ if (y >= lines.Count) throw new No(r[0] + Lang.T(" fica fora da tabela.")); List<string> cells = new List<string>(); bool quoted = false; StringBuilder b = new StringBuilder(); foreach (char c in lines[y]) { if (c == '"') quoted = !quoted; if (c == by && !quoted) { cells.Add(b.ToString()); b.Length = 0; } else b.Append(c); } cells.Add(b.ToString()); if (x >= Math.Max(cells.Count, most)) throw new No(r[0] + Lang.T(" fica fora da tabela.")); while (cells.Count <= x) cells.Add(""); told.Add(Swap(r[0], cells[x].Trim('"').Replace("\"\"", "\""), r[1])); cells[x] = Quote(r[1], by); lines[y] = string.Join(by.ToString(), cells.ToArray());
            }
            else foreach (string[] r in rows) { if (lines.Count > 0 && r.Length > most) throw new No("A tabela tem " + most + " colunas, e a linha nova tem " + r.Length + "."); lines.Add(string.Join(by.ToString(), Array.ConvertAll<string, string>(r, delegate(string v) { return Quote(v, by); }))); closed = true; told.Add(string.Join(" | ", r)); }
            byte[] body; try { body = Encoding.GetEncoding(e.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetBytes(string.Join(nl, lines.ToArray()) + (closed ? nl : "")); } catch (EncoderFallbackException) { throw new No(Lang.T("Esse texto tem letras que o arquivo não aceita.")); } byte[] all = new byte[skip + body.Length]; Array.Copy(was, all, skip); Array.Copy(body, 0, all, skip, body.Length); return all;
        }
        /// Excel runs what begins with these signs, so there it stays as text.
        static string Quote(string v, char by) { double n; if (Regex.IsMatch(v, @"^(?:[=@\t]|[+\-][^\d\s(])") && !Number(v, out n)) v = "'" + v; return v.IndexOf(by) >= 0 || v.IndexOf('"') >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v; }
        static string Swap(string at, string old, string now) { return at + ": " + (old == "" ? Lang.T("vazia") : Spot.Short(old, 60)) + " → " + (now == "" ? Lang.T("vazia") : Spot.Short(now, 60)); }

        // ---- the parts of an .xlsx
        static XmlDocument Load(ZipArchive z, string name) { ZipArchiveEntry e = z.GetEntry(name); if (e == null) return null; XmlDocument d = new XmlDocument { PreserveWhitespace = true, XmlResolver = null }; using (Stream s = e.Open()) using (XmlReader r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) d.Load(r); return d; }
        static void Save(ZipArchive z, string name, XmlDocument d) { z.GetEntry(name).Delete(); using (Stream s = z.CreateEntry(name).Open()) using (XmlWriter w = XmlWriter.Create(s, new XmlWriterSettings { Encoding = new UTF8Encoding(false) })) d.Save(w); }
        static List<XmlElement> Of(XmlNode n, string name) { List<XmlElement> l = new List<XmlElement>(); if (n != null) foreach (XmlNode x in n.ChildNodes) if (x is XmlElement && x.LocalName == name) l.Add((XmlElement)x); return l; }
        static XmlElement First(XmlNode n, string name) { List<XmlElement> l = Of(n, name); return l.Count == 0 ? null : l[0]; }
        /// Where a part is, from the one that speaks of it. type: the end of the kind, null for the one with this id.
        static List<string> Parts(ZipArchive z, string from, string id, string type)
        {
            List<string> l = new List<string>(); int i = from.LastIndexOf('/'); string dir = from.Substring(0, i + 1); XmlDocument d = Load(z, dir + "_rels/" + from.Substring(i + 1) + ".rels"); if (d == null) return l; foreach (XmlElement e in Of(d.DocumentElement, "Relationship")) { if (id != null ? e.GetAttribute("Id") != id : !e.GetAttribute("Type").EndsWith("/" + type)) continue; string t = e.GetAttribute("Target"); if (t.StartsWith("/")) { l.Add(t.Substring(1)); continue; } List<string> p = new List<string>(dir.TrimEnd('/').Split('/')); foreach (string s in t.Split('/')) if (s == "..") p.RemoveAt(p.Count - 1); else if (s != ".") p.Add(s); l.Add(string.Join("/", p.ToArray())); } return l;
        }
        static byte[] Xlsx(byte[] was, string sheet, string op, List<string[]> rows, List<string> told, out string tab)
        {
            MemoryStream m = new MemoryStream(); m.Write(was, 0, was.Length); using (ZipArchive z = new ZipArchive(m, ZipArchiveMode.Update, true))
            {
                XmlDocument book = Load(z, "xl/workbook.xml"); if (book == null) throw new InvalidDataException(); List<XmlElement> tabs = Of(First(book.DocumentElement, "sheets"), "sheet").FindAll(delegate(XmlElement x) { return x.GetAttribute("state") == ""; }); string want = Talk.Plain(sheet ?? "").Trim(); XmlElement one = want == "" ? tabs.Count == 0 ? null : tabs[0] : tabs.Find(delegate(XmlElement x) { return Talk.Plain(x.GetAttribute("name")).Trim() == want; }); if (one == null) throw new No("Não há essa aba. As que existem: " + string.Join(", ", tabs.ConvertAll<string>(delegate(XmlElement x) { return x.GetAttribute("name"); }).ToArray()) + "."); tab = one.GetAttribute("name"); if (want == "" && tabs.Count > 1) tab += Lang.T(" (a primeira)");
                string id = null; foreach (XmlAttribute t in one.Attributes) if (t.LocalName == "id" && t.NamespaceURI != "") id = t.Value; List<string> at = Parts(z, "xl/workbook.xml", id ?? "", null); XmlDocument d = at.Count == 0 ? null : Load(z, at[0]); XmlElement root = d == null ? null : d.DocumentElement, data = First(root, "sheetData"); if (data == null) throw new InvalidDataException(); if (First(root, "sheetProtection") != null) throw new No(Lang.T("Essa aba está protegida, então não escrevo nela."));
                List<XmlElement> lines = Of(data, "row"); int y = 0; foreach (XmlElement r in lines) { int n; y = int.TryParse(r.GetAttribute("r"), out n) ? n : y + 1; r.SetAttribute("r", y.ToString(CultureInfo.InvariantCulture)); int x = 0; foreach (XmlElement c in Of(r, "c")) { string a = c.GetAttribute("r"); x = a == "" ? x + 1 : Col(a); if (a == "") c.SetAttribute("r", Name(x) + y); } } /* some programs leave the names of the cells out */ XmlDocument words = null; bool asked = false; Func<XmlElement, string> read = delegate(XmlElement c)
                {
                    if (c == null) return ""; XmlElement v = First(c, "v"); if (c.GetAttribute("t") == "inlineStr") return First(c, "is") == null ? "" : First(c, "is").InnerText; if (v == null) return ""; if (c.GetAttribute("t") != "s") return v.InnerText; if (!asked) { asked = true; List<string> s = Parts(z, "xl/workbook.xml", null, "sharedStrings"); words = s.Count == 0 ? null : Load(z, s[0]); } int i; List<XmlElement> l = words == null ? new List<XmlElement>() : Of(words.DocumentElement, "si"); return int.TryParse(v.InnerText, out i) && i >= 0 && i < l.Count ? l[i].InnerText : "";
                };
                if (op == "trocar") foreach (string[] r in rows)
                {
                    if (Row(r[0]) > 1048576 || Col(r[0]) > 16384) throw new No(r[0] + Lang.T(" fica fora da tabela.")); XmlElement line = Line(data, Row(r[0])), c = Cell(line, r[0]); if (First(c, "f") != null) throw new No(r[0] + Lang.T(" é uma conta da planilha. Não escrevo por cima de contas.")); told.Add(Swap(r[0], read(c), r[1])); Fill(c, r[1]);
                }
                else
                {
                    Predicate<XmlElement> full = delegate(XmlElement r) { return Of(r, "c").Exists(delegate(XmlElement c) { return First(c, "f") != null || read(c) != ""; }); }; XmlElement last = lines.FindLast(full); int end = last == null ? 0 : Row(last.GetAttribute("r")); XmlElement above = lines.FindLast(delegate(XmlElement r) { return r != last && full(r); }); if (last != null) foreach (XmlElement c in Of(last, "c")) if (First(c, "f") != null) { string col = Name(Col(c.GetAttribute("r"))); if (above == null || !Of(above, "c").Exists(delegate(XmlElement x) { return Name(Col(x.GetAttribute("r"))) == col && First(x, "f") != null; })) throw new No(Lang.T("A última linha tem uma conta, que parece ser o total. Não escrevo embaixo dela: diga em que célula colocar.")); }
                    if (end + rows.Count > 1048576) throw new No(Lang.T("Não cabe mais nada nessa aba.")); bool body = above != null; int to = end; foreach (string[] r in rows) { to++; XmlElement line = Line(data, to); for (int i = 0; i < r.Length; i++) { if (r[i] == "") continue; XmlElement c = Cell(line, Name(i + 1) + to), like = !body ? null : Of(last, "c").Find(delegate(XmlElement x) { return Col(x.GetAttribute("r")) == i + 1; }); if (like != null && like.GetAttribute("s") != "") c.SetAttribute("s", like.GetAttribute("s")); Fill(c, r[i]); } told.Add(string.Join(" | ", r)); }
                    /* the table of Excel and the arrows of the filter go down with the new lines */ if (end > 0) { Stretch(First(root, "autoFilter"), end, to); foreach (string t in Parts(z, at[0], null, "table")) { XmlDocument k = Load(z, t); if (k == null || k.DocumentElement.GetAttribute("totalsRowCount") != "" && k.DocumentElement.GetAttribute("totalsRowCount") != "0") continue; if (Stretch(k.DocumentElement, end, to)) { Stretch(First(k.DocumentElement, "autoFilter"), end, to); Save(z, t, k); } } }
                }
                XmlElement size = First(root, "dimension"); if (size != null) root.RemoveChild(size); Save(z, at[0], d); /* the sums are worked out again when it opens */ XmlElement calc = First(book.DocumentElement, "calcPr"); if (calc == null) { XmlElement after = null; foreach (string n in new string[] { "sheets", "functionGroups", "externalReferences", "definedNames" }) after = First(book.DocumentElement, n) ?? after; calc = book.CreateElement(book.DocumentElement.Prefix, "calcPr", book.DocumentElement.NamespaceURI); book.DocumentElement.InsertAfter(calc, after); } calc.SetAttribute("fullCalcOnLoad", "1"); Save(z, "xl/workbook.xml", book);
            }
            return m.ToArray();
        }
        static bool Stretch(XmlElement e, int end, int to) { Match m = e == null ? Match.Empty : Regex.Match(e.GetAttribute("ref"), @"^([A-Z]+\d+:[A-Z]+)(\d+)$"); if (!m.Success || m.Groups[2].Value != end.ToString(CultureInfo.InvariantCulture)) return false; e.SetAttribute("ref", m.Groups[1].Value + to); return true; }
        static XmlElement New(XmlElement by, string name) { return by.OwnerDocument.CreateElement(by.Prefix, name, by.NamespaceURI); }
        /// The line, and the cell, made in their place when they are not there: Excel wants both in order.
        static XmlElement Line(XmlElement data, int y) { XmlElement before = null; foreach (XmlElement r in Of(data, "row")) { int n = int.Parse(r.GetAttribute("r"), CultureInfo.InvariantCulture); if (n == y) return r; if (n < y) before = r; } XmlElement e = New(data, "row"); e.SetAttribute("r", y.ToString(CultureInfo.InvariantCulture)); if (before == null) data.PrependChild(e); else data.InsertAfter(e, before); return e; }
        static XmlElement Cell(XmlElement line, string at) { XmlElement before = null; int x = Col(at); foreach (XmlElement c in Of(line, "c")) { int n = Col(c.GetAttribute("r")); if (n == x) return c; if (n < x) before = c; } XmlElement e = New(line, "c"); e.SetAttribute("r", at); if (before == null) line.PrependChild(e); else line.InsertAfter(e, before); line.RemoveAttribute("spans"); return e; }
        static void Fill(XmlElement c, string v)
        {
            foreach (string n in new string[] { "v", "is", "f" }) foreach (XmlElement x in Of(c, n)) c.RemoveChild(x); c.RemoveAttribute("t"); if (v == "") return; double d; if (Number(v, out d)) { XmlElement e = New(c, "v"); e.InnerText = d.ToString("R", CultureInfo.InvariantCulture); c.AppendChild(e); return; } StringBuilder b = new StringBuilder(); foreach (char k in v) if (k >= ' ' || k == '\t') b.Append(k); c.SetAttribute("t", "inlineStr"); XmlElement s = New(c, "is"), t = New(c, "t"); t.SetAttribute("space", "http://www.w3.org/XML/1998/namespace", "preserve"); t.InnerText = b.ToString(); s.AppendChild(t); c.AppendChild(s);
        }
    }
}
