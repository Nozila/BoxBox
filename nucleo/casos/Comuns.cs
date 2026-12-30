// The side of the C# in comuns.txt. It is not a part of the program: rust.yml puts it beside the tests only in the machine that
// compares the two, so that a new common case does not need a change in src.
using System;
using System.Collections.Generic;
using System.IO;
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
