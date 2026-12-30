using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// An older version reads the settings, does not know the newest of them and writes the file without them. What was there when the person went back is kept beside that version,
    /// and here it returns when the newer one comes in again. Only what is missing returns: everything the older version knows stays as the person left it.
    static class Regain
    {
        static JavaScriptSerializer Js { get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; } }
        /// The folder of the newest version after this one and up to the one that comes in, with settings inside, or null.
        internal static string From(string home, string was, string now)
        {
            string best = null, at = null; if (!Renew.Newer(now, was)) return null; foreach (string d in Directory.GetDirectories(home, "versao-*")) { string v = Path.GetFileName(d).Substring(7); if (Renew.Newer(v, was) && !Renew.Newer(v, now) && (best == null || Renew.Newer(v, best)) && Store.Whole(Path.Combine(d, "boxbox.json"))) { best = v; at = d; } } return at;
        }
        /// How many settings came back. It never stops an update: when something cannot be read, the file stays as it is.
        internal static int Give(string home, string was, string now)
        {
            try { string from = From(home, was, now); return from == null ? 0 : File_(home, from, "boxbox.json", typeof(Config), null) + File_(home, from, Diary.Name, typeof(Habits), "Setup"); /* of the conversation only the choices: what was said and erased meanwhile does not come back */ }
            catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; }
        }
        static int File_(string home, string from, string name, Type kind, string part)
        {
            string to = Path.Combine(home, name), had = Path.Combine(from, name); if (!Store.Whole(to) || !Store.Whole(had)) return 0; try
            {
                IDictionary<string, object> mine = Js.DeserializeObject(File.ReadAllText(to)) as IDictionary<string, object>, kept = Js.DeserializeObject(File.ReadAllText(had)) as IDictionary<string, object>, all = mine; if (part != null) { mine = Ai.Get(mine, part) as IDictionary<string, object>; kept = Ai.Get(kept, part) as IDictionary<string, object>; }
                int n = mine == null || kept == null ? 0 : Join(mine, kept, kind); return n > 0 && Store.Write(to, Js.Serialize(all), true) ? n : 0;
            }
            catch (ArgumentException) { return 0; } catch (InvalidOperationException) { return 0; }
        }
        /// A choice that is missing was not known; an entry that is missing from a list was taken out by the person, and stays out. The type tells one from the other.
        internal static int Join(IDictionary<string, object> mine, IDictionary<string, object> kept, Type kind)
        {
            int n = 0; foreach (PropertyInfo p in kind.GetProperties(BindingFlags.Public | BindingFlags.Instance)) { object a, b; if (!p.CanWrite || !kept.TryGetValue(p.Name, out b)) continue; if (!mine.TryGetValue(p.Name, out a)) { mine[p.Name] = b; n++; } else n += Deep(a, b, p.PropertyType); } return n;
        }
        static int Deep(object mine, object kept, Type kind)
        {
            Type[] of = kind.IsGenericType ? kind.GetGenericArguments() : new Type[0]; IDictionary<string, object> a = mine as IDictionary<string, object>, b = kept as IDictionary<string, object>; int n = 0; if (a != null && b != null) { if (of.Length == 0) return kind.Assembly == typeof(Config).Assembly ? Join(a, b, kind) : 0; if (of.Length == 2) foreach (KeyValuePair<string, object> x in b) { object y; if (a.TryGetValue(x.Key, out y)) n += Deep(y, x.Value, of[1]); } return n; }
            IList l = mine as IList, m = kept as IList; if (l == null || m == null || of.Length != 1 || of[0].Assembly != typeof(Config).Assembly) return 0; string id = of[0].GetProperty("Id") != null ? "Id" : "Name"; foreach (object x in l) { string who = Ai.Get(x, id) as string; object found = null; int times = 0; if (who != null) foreach (object y in m) if (Ai.Get(y, id) as string == who) { found = y; times++; } if (times == 1) n += Deep(x, found, of[0]); } return n;
        }
    }
}
