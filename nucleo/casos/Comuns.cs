// The side of the C# in comuns.txt. It is not a part of the program: rust.yml puts it beside the tests only in the machine that
// compares the two, so that a new common case does not need a change in src.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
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

        static string Same_(string what, Func<int, string> a)
        {
            switch (what)
            {
                case "cursor na barra":
                    {
                        List<Step> done = new List<Step>(); foreach (string x in a(2).Split(';')) if (x != "") done.Add(Step.Parse(x));
                        Sight w = Window_(a(0), a(1)); Step s = Step.Parse("escrever - | " + a(3)); string why;
                        return Guard.Judge(s, Direct.Aimed(s, null, w, done), w, "faz isso", "", new List<string> { "lojalua" }, out why).ToString();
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
            }
            throw new ArgumentException("nobody answers " + what);
        }

        /// How many were read, and every one that is different.
        public static string Common(string file)
        {
            int read = 0, bad = 0; StringBuilder wrong = new StringBuilder();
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
