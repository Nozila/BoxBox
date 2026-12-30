using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The language of what the user sees. The program is written in Portuguese; idiomas/en.txt has the English of each
    /// text, one per line: Portuguese, a tab, English. A text without a pair stays as it is.
    public static class Lang
    {
        static Dictionary<string, string> words; static string use;
        /// What the user chose: "" follows Windows, "pt" or "en".
        public static string Chosen(string folder)
        {
            try { string f = Path.Combine(folder, "boxbox.json"); if (!File.Exists(f)) return ""; Match m = Regex.Match(File.ReadAllText(f), "\"Language\"\\s*:\\s*\"(pt|en|auto)\""); return m.Success ? m.Groups[1].Value == "auto" ? "" : m.Groups[1].Value : "pt"; } // a file from before this choice existed belongs to someone who already uses it in Portuguese
            catch (IOException) { return "pt"; } catch (UnauthorizedAccessException) { return "pt"; }
        }
        public static string Windows { get { return CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "pt" || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en"; } }
        public static string Now { get { if (use == null) { string c = Chosen(AppDomain.CurrentDomain.BaseDirectory); use = c == "" ? Windows : c; } return use; } }
        /// For the parts that always work in one language, like the tests and the helper with permission.
        public static void Use(string l) { use = l; }
        public static bool En { get { return Now == "en"; } }
        internal static string To { get { return En ? " to " : " a "; } } // from one number to another; the same word in Portuguese is also "at"
        static readonly CultureInfo pt = new CultureInfo("pt-BR"), en = new CultureInfo("en-US");
        public static CultureInfo Culture { get { return En ? en : pt; } }
        /// The text in the language of the user.
        public static string T(string s)
        {
            if (s == null || !En) return s; string r; if (words == null) words = Load(); return words.TryGetValue(s, out r) ? r : s;
        }
        internal static Dictionary<string, string> Load()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal); using (Stream x = Assembly.GetExecutingAssembly().GetManifestResourceStream("en.txt")) { if (x == null) return d; using (StreamReader r = new StreamReader(x, Encoding.UTF8)) for (string l = r.ReadLine(); l != null; l = r.ReadLine()) { int i = l.IndexOf('\t'); if (i > 0) d[l.Substring(0, i).Replace("\\n", "\n")] = l.Substring(i + 1).Replace("\\n", "\n"); } } return d;
        }
        /// The same Portuguese word with another meaning, which in English is another word: "Média" is a middle level and also an average. The list keeps it as "Média§average".
        public static string T(string s, string sense)
        {
            if (s == null || !En) return s; string r; if (words == null) words = Load(); return words.TryGetValue(s + "§" + sense, out r) ? r : T(s);
        }
        /// The way a date is written: "d 'de' MMMM" becomes "MMMM d".
        public static string F(string f)
        {
            if (!En) return f; switch (f)
            {
                case "H:mm": case "HH:mm": return "h:mm tt"; case "d 'de' MMMM": return "MMMM d"; case "d 'de' MMM": return "MMM d"; case "d 'de' MMMM 'de' yyyy": return "MMMM d, yyyy"; case "dddd, d 'de' MMMM": return "dddd, MMMM d"; case "dddd, d 'de' MMM": return "dddd, MMM d"; case "dddd, d 'de' MMMM 'de' yyyy": return "dddd, MMMM d, yyyy";
                case "d 'de' MMMM, H:mm": return "MMMM d, h:mm tt"; case "dd/MM": return "MMM d"; case "dd/MM H:mm": case "dd/MM HH:mm": return "MMM d, h:mm tt"; case "dd/MM/yyyy": return "MMM d, yyyy"; case "dd/MM/yyyy H:mm": case "dd/MM/yyyy HH:mm": return "MMM d, yyyy, h:mm tt"; case "dddd, d/MM": case "dddd, d/M": return "dddd, MMM d"; case "ddd, d/MM": return "ddd, MMM d"; default: return f;
            }
        }
        static readonly string[] days = { "domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado" };
        public static string Day(DayOfWeek d) { return En ? en.DateTimeFormat.GetDayName(d) : days[(int)d]; }
        /// The same for a window kept in a file: the texts are changed before it is built.
        public static Stream Xaml(Stream x)
        {
            if (!En) return x; string s; using (StreamReader r = new StreamReader(x, Encoding.UTF8)) s = r.ReadToEnd();
            s = Regex.Replace(s, "\\b(Text|Content|ToolTip|AutomationProperties\\.Name|AutomationProperties\\.HelpText|Tile\\.Note|Header|Title)=\"([^\"{][^\"]*)\"", delegate(Match m) { string was = m.Groups[2].Value.Replace("&quot;", "\"").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&amp;", "&"), now = T(was); return now == was ? m.Value : m.Groups[1].Value + "=\"" + SecurityElement.Escape(now) + "\""; });
            return new MemoryStream(Encoding.UTF8.GetBytes(s));
        }
    }
}
