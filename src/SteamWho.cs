using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace BoxBox
{
    /// Who the accounts of Steam on this computer are: the name each person chose and the picture. A piece of the number of the account is never shown in the place of a name.
    public static class SteamWho
    {
        internal const string Mark = "seat:";
        internal static string Some_ { get { return Lang.T("Conta da Steam"); } }
        /// Two accounts of one person often have the same name. The one used to sign in tells them apart; when that is an e-mail, which never goes to the screen, it only says so.
        /// who: name, sign in, long number.
        internal static void Apart(List<string[]> who)
        {
            Dictionary<string, List<string[]>> same = new Dictionary<string, List<string[]>>(); foreach (string[] w in who) { List<string[]> l; if (!same.TryGetValue(w[0], out l)) same[w[0]] = l = new List<string[]>(); l.Add(w); }
            foreach (List<string[]> l in same.Values) { if (l.Count < 2) continue; l.Sort(delegate(string[] a, string[] b) { return string.CompareOrdinal(a[2], b[2]); }); int n = 0; foreach (string[] w in l) { bool mail = string.IsNullOrEmpty(w[1]) || w[1].IndexOf('@') >= 0; if (mail) n++; w[0] += " (" + (!mail ? w[1] : Lang.T("e-mail") + (n > 1 ? " " + n : "")) + ")"; } }
        }
        /// Every account that Steam keeps, by the long number, also one whose way to sign in is not written there.
        internal static Dictionary<string, string> Names(string text)
        {
            List<string[]> l = new List<string[]>(); Owned.Walk(text, delegate(List<string> open, string k, string v) { if (open.Count != 2 || !Pals.Good(open[1])) return; string id = open[1]; string[] w = l.Find(delegate(string[] x) { return x[2] == id; }); if (w == null) l.Add(w = new string[] { "", "", id }); if (k == "PersonaName") w[0] = Regex.Unescape(v).Trim(); else if (k == "AccountName") w[1] = Regex.Unescape(v); });
            foreach (string[] w in l) if (w[0] == "") w[0] = w[1] == "" || w[1].IndexOf('@') >= 0 ? Some_ : w[1]; Apart(l); Dictionary<string, string> r = new Dictionary<string, string>(); foreach (string[] w in l) r[w[2]] = w[0]; return r;
        }
        /// The name that an account wrote in its own notes, for one that Steam no longer lists.
        internal static string Own(string local) { string name = null; Owned.Walk(local, delegate(List<string> open, string k, string v) { if (name == null && k == "PersonaName" && open.Count > 0 && open[open.Count - 1] == "friends" && v.Trim() != "") name = Regex.Unescape(v).Trim(); }); return name; }

        static bool Drawn(byte[] b) { return b != null && b.Length > 60 && (b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G' || b[0] == 0xFF && b[1] == 0xD8 || b[0] == 'G' && b[1] == 'I' && b[2] == 'F'); }
        /// The picture that Steam left on this disk. null when there is none.
        internal static byte[] Local(string steam, string id)
        {
            if (steam == null || !Pals.Good(id)) return null; foreach (string end in new string[] { ".png", ".jpg" }) try { string f = Path.Combine(steam, @"config\avatarcache\" + id + end); if (!File.Exists(f)) continue; using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { if (s.Length > 3 << 20) continue; byte[] b = new byte[s.Length]; int at = 0, n; while (at < b.Length && (n = s.Read(b, at, b.Length - at)) > 0) at += n; if (at == b.Length && Drawn(b)) return b; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return null;
        }
        /// The public card of an account: name and address of the picture.
        internal static string[] Card(string xml) { Func<string, string> of = delegate(string k) { Match m = Regex.Match(xml ?? "", "<" + k + @">\s*<!\[CDATA\[(.*?)\]\]>", RegexOptions.Singleline); return m.Success ? Regex.Replace(m.Groups[1].Value, @"[\p{C}\s]+", " ").Trim() : ""; }; string name = of("steamID"), face = of("avatarFull"); return new string[] { name == "" ? null : name.Length > 80 ? name.Substring(0, 80) : name, Gifts.Fine(face) ? face : null }; }
        /// From the disk first; the public page of Steam is only asked when the disk does not have it and the person lets the program ask by itself.
        internal static byte[] Picture(string steam, string id, bool net, Func<string, string> ask, Func<string, byte[]> bring, out string name)
        {
            name = null; byte[] b = Local(steam, id); if (b != null || !net || !Pals.Good(id)) return b; string[] c; try { c = Card(ask("https://steamcommunity.com/profiles/" + id + "/?xml=1")); } catch (InvalidOperationException) { return null; } name = c[0]; b = c[1] == null ? null : bring(c[1]); return Drawn(b) ? b : null;
        }
    }

    sealed partial class Ui
    {
        readonly Dictionary<string, string> seatSaid = new Dictionary<string, string>();
        /// The picture of an account of this computer, whether or not it came into the Box Box.
        Border SeatFace_(string name, string id, double size) { return Portrait_(name, Pals.Good(id) ? SteamWho.Mark + id : null, size); }
        /// The picture of an account arrived: the page that is open shows it.
        void Seated_() { if (page == "loads" && steamOpen) { shownSteam = null; Steam_(); } else if (page == "friends") { shownPals = null; Pals_(); } }
    }
}
