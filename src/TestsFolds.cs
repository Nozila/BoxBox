using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// What the pages keep folded: found by the words of the person, and the columns that end together.
        static void Folds_()
        {
            string lost = "", twice = ""; HashSet<string> ids = new HashSet<string>(); foreach (string[] f in Folds.All) { if (Folds.Find(f[0], f[2]) != f[1]) lost += f[1] + "; "; if (!ids.Add(f[1])) twice += f[1] + "; "; if (!Ui.Calls.ContainsKey(f[0])) lost += f[0] + "; "; } Check("dobrados: cada um é achado pelo próprio título" + (lost == "" ? "" : ": " + lost), lost == ""); Check("dobrados: nenhum nome repetido" + (twice == "" ? "" : ": " + twice), twice == "");
            Table("dobrados: a busca abre o que a palavra pede", new string[] { "machine|curva de undervolt|curve", "machine|undervolt|curve", "machine|TURBO|cpu", "machine|núcleos|cpu", "machine|pl1|volts", "machine|ventoinhas|fans", "machine|driver novo|fine", "machine|zzz|nada", "machine||nada", "controls|undervolt|nada", "controls|ssd|health", "controls|planilhas|health", "controls|sair da tomada|nada", "controls|tomada|presets", "advice|bios|reach-other", "memory|bios|maker", "memory|driver|drivers", "memory|tela azul|nada", "memory|causa|weighed" }, delegate(string q) { int c = q.IndexOf('|'); return Folds.Find(q.Substring(0, c), q.Substring(c + 1)); });
            Dictionary<string, string> calls = new Dictionary<string, string>(Ui.Calls); Folds.Teach(calls); string once = calls["machine"]; Folds.Teach(calls); Check("dobrados: a busca do menu aprende as palavras uma vez só", once == calls["machine"] && once.Contains("speed shift") && once.StartsWith(Ui.Calls["machine"].Substring(0, 20)));
            int[] at = Folds.Level(new double[] { 300, 320, 240, 90, 130 }); double l = 0, r = 0; double[] high = { 300, 320, 240, 90, 130 }; for (int i = 0; i < 5; i++) if (at[i] == 0) l += high[i]; else r += high[i]; Check("colunas: terminam juntas", at[0] == 0 && Math.Abs(l - r) <= 40);
            at = Folds.Level(new double[] { 200, 200, 200, 200 }); Check("colunas: entre iguais vale a ordem de leitura", at[0] == 0 && at[1] == 1 && at[2] == 0 && at[3] == 1); Check("colunas: um cartão ou nenhum não quebra", Folds.Level(new double[0]).Length == 0 && Folds.Level(new double[] { 50 })[0] == 0);
            at = Folds.Level(new double[] { 500, 100, 100, 100 }); Check("colunas: um cartão alto fica sozinho", at[0] == 0 && at[1] == 1 && at[2] == 1 && at[3] == 1);
        }
    }
}
