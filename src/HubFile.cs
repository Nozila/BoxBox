using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the person had chosen in Logitech G HUB, read from the file that it leaves on the disk (a database with one JSON inside). Only when
    /// asked, and only read. The format has no document: what is understood here was seen in a real file, and whatever is not understood is
    /// told by its button instead of being guessed.
    public sealed class HubFile
    {
        public MouseSheet Common; public readonly List<MouseSheet> Sheets = new List<MouseSheet>(); public readonly List<Tape> Macros = new List<Tape>(); public readonly List<string> Missed = new List<string>(); public string Problem;
        internal static string Place { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"LGHUB\settings.db"); } }
        public static bool Here { get { return File.Exists(Place); } }
        /// How many buttons, resolutions, programs and macros came along.
        internal string Say()
        {
            int n = 0; List<MouseSheet> all = new List<MouseSheet>(Sheets); if (Common != null) all.Insert(0, Common); foreach (MouseSheet s in all) n += s.Duties.Count + s.Second.Count; List<string> l = new List<string>(); if (Common != null && Common.Levels.Count > 0) l.Add(Common.Levels.Count + Lang.T(" sensibilidades")); if (n > 0) l.Add(n == 1 ? Lang.T("1 botão") : n + Lang.T(" botões")); if (Sheets.Count > 0) l.Add(Sheets.Count == 1 ? Lang.T("1 programa") : Sheets.Count + Lang.T(" programas")); if (Macros.Count > 0) l.Add(Macros.Count == 1 ? Lang.T("1 macro") : Macros.Count + Lang.T(" macros")); return (l.Count == 0 ? Lang.T("Não achei nenhuma escolha do mouse nesse arquivo.") : Lang.T("Achei ") + string.Join(", ", l.ToArray()) + ".") + (Missed.Count == 0 ? "" : Lang.T(" Ficou de fora: ") + string.Join(", ", Missed.ToArray()) + ".");
        }
        /// A copy is what gets read, so that a G HUB that is open is not disturbed.
        public static HubFile Read(string file)
        {
            HubFile h = new HubFile(); string dir = Path.Combine(Path.GetTempPath(), "boxbox-hub-" + Guid.NewGuid()), copy = Path.Combine(dir, "settings.db"), text = null; try { Directory.CreateDirectory(dir); File.Copy(file, copy); if (File.Exists(file + "-wal")) File.Copy(file + "-wal", copy + "-wal"); Galaxy.Open(copy, false, delegate(IntPtr db) { Galaxy.Ask(db, "select file from data order by _id desc limit 1", delegate(string[] r) { text = r[0]; }); }); }
            catch (IOException) { } catch (UnauthorizedAccessException) { } finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            if (string.IsNullOrEmpty(text)) { h.Problem = Lang.T("Não consegui ler as escolhas do G HUB."); return h; } try { h.Take(Ai.Js().DeserializeObject(text)); } catch (ArgumentException) { h.Problem = Lang.T("Não consegui ler as escolhas do G HUB."); } catch (InvalidOperationException) { h.Problem = Lang.T("Não consegui ler as escolhas do G HUB."); } return h;
        }

        static object At(object o, params string[] path) { foreach (string p in path) { Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null || !d.TryGetValue(p, out o)) return null; } return o; }
        static object[] Rows(object o) { return o as object[] ?? new object[0]; }
        static int Int(object o, int none = 0) { if (o == null) return none; double v; return double.TryParse(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && Math.Abs(v) < 1e9 ? (int)Math.Round(v) : none; }
        static double Part(object o) { return o == null ? 0 : Math.Max(0, Math.Min(1, Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture))); }
        static string Str(object o) { return o as string ?? ""; }
        void Miss(string s) { if (!Missed.Contains(s)) Missed.Add(s); }

        internal void Take(object root)
        {
            Dictionary<string, object> cards = new Dictionary<string, object>(); foreach (object c in Rows(At(root, "cards", "cards"))) cards[Str(At(c, "id"))] = c; Dictionary<string, object> apps = new Dictionary<string, object>(); foreach (object a in Rows(At(root, "applications", "applications"))) apps[Str(At(a, "applicationId"))] = a;
            foreach (object p in Rows(At(root, "profiles", "profiles")))
            {
                object app; apps.TryGetValue(Str(At(p, "applicationId")), out app); string called = Str(At(app, "name")); bool common = called == "APPLICATION_NAME_DESKTOP" || app == null && Common == null; string exe = common ? "" : Program_(app); if (!common && exe == null) { Miss(Lang.T("o perfil de ") + (called == "" ? Lang.T("um programa") : called) + Lang.T(", sem o caminho do programa")); continue; }
                if (!common && At(p, "activeForApplication") is bool && !(bool)At(p, "activeForApplication")) continue; MouseSheet s = new MouseSheet { Name = common ? "" : called, App = exe }; foreach (object a in Rows(At(p, "assignments"))) Assign(s, Str(At(a, "slotId")), Str(At(a, "cardId")), cards); s.Repair(); if (common) { if (Common == null) Common = s; } else if (Sheets.Find(delegate(MouseSheet x) { return x.App == s.App; }) == null) Sheets.Add(s);
            }
            DeskBook b = new DeskBook { Macros = new List<Tape>(Macros) }; b.Repair(); Macros.Clear(); Macros.AddRange(b.Macros);
        }
        /// The file name of a program, from whatever field carries its path.
        static string Program_(object app) { Dictionary<string, object> d = app as Dictionary<string, object>; if (d != null) foreach (KeyValuePair<string, object> v in d) { string s = v.Value as string; if (s != null && Regex.IsMatch(s, @"^[a-z]:[\\/].+\.exe$", RegexOptions.IgnoreCase)) return s.Substring(s.LastIndexOfAny(new char[] { '\\', '/' }) + 1).ToLowerInvariant(); } return null; }
        void Assign(MouseSheet s, string slot, string card, Dictionary<string, object> cards)
        {
            object c; cards.TryGetValue(card, out c); if (slot.EndsWith("_mouse_settings", StringComparison.Ordinal)) { object t = At(c, "mouseSettings", "dpiTable"); foreach (object v in Rows(At(t, "levels"))) s.Levels.Add(Int(v)); s.Dpi = Int(At(t, "defaultDpi")); s.Aim = Int(At(t, "shiftDpi")); int hz = Int(At(c, "mouseSettings", "reportRate", "value")); s.Rate = hz >= 125 && hz <= 1000 ? 1000 / hz : MouseSheet.Rated(hz) ? hz : 0; return; }
            if (slot.EndsWith("_lighting_setting_firmware", StringComparison.Ordinal)) { if (!slot.StartsWith("yeti", StringComparison.Ordinal)) Shine(s, c); return; } Match m = Regex.Match(slot, @"_g(\d{1,2})_m1(_shifted)?$"); if (!m.Success) return; int button = int.Parse(m.Groups[1].Value); string key = button.ToString(); bool second = m.Groups[2].Success; Dictionary<string, Duty> to = second ? s.Second : s.Duties;
            // The cards that come with the G HUB have no body: their number says the group (1 a key, 2 a button of the mouse) and which one.
            Match own = Regex.Match(card, "^0f82f693-5b78-4cf5-867e-([0-9a-f]{2})([0-9a-f]{2})0{8}$"); if (own.Success) { int group = Convert.ToInt32(own.Groups[1].Value, 16), which = Convert.ToInt32(own.Groups[2].Value, 16); if (group == 2 && which >= 1 && which <= 5) to[key] = new Duty { Kind = "click", Key = which }; else { int k = group == 1 ? Shortcut(which, null) : 0; if (k != 0) to[key] = new Duty { Kind = "key", Key = k }; else Miss(Lang.T(second ? "a segunda camada do botão " : "o botão ") + button); } return; }
            string kind = Str(At(c, "macro", "type")), name = Str(At(c, "name")); if (kind == "KEYSTROKE") { int k = Shortcut(Int(At(c, "macro", "keystroke", "code")), Rows(At(c, "macro", "keystroke", "modifiers"))); if (k != 0) { to[key] = new Duty { Kind = "key", Key = k }; return; } }
            else if (kind == "SEQUENCE") { int mode; List<Beat> l = Sequence(At(c, "macro", "sequence"), out mode); if (l != null) { if (name.Length > 60) name = name.Substring(0, 60); if (Macros.Find(delegate(Tape t) { return t.Name == name; }) == null) Macros.Add(new Tape { Name = name, Key = "mesa", Time = Store.Stamp(DateTime.Now), Beats = l }); to[key] = new Duty { Kind = "macro", Text = name, Mode = mode }; return; } }
            if (c != null || card != "") Miss(Lang.T(second ? "a segunda camada do botão " : "o botão ") + button + (name == "" ? "" : " (" + name + ")"));
        }
        /// From the number of a USB keyboard to a shortcut of this program; 0 when Windows has no key for it.
        internal static int Shortcut(int usage, object[] with) { int scan = Onboard.Scan(usage), vk = scan == 0 ? 0 : Doer.Key(scan), m = 0; if (with != null) foreach (object o in with) { int u = Int(o); m |= u == 224 || u == 228 ? 2 : u == 225 || u == 229 ? 4 : u == 226 || u == 230 ? 1 : u == 227 || u == 231 ? 8 : 0; } return vk < 8 ? 0 : m << 8 | vk; }
        /// The four kinds of sequence: one time, on the way down, while it is held and from one press to the next. The first one with something is used.
        static List<Beat> Sequence(object s, out int mode)
        {
            mode = 0; string[] kinds = { "toggleSequence", "heldSequence", "simpleSequence", "pressSequence" }; int[] modes = { 2, 1, 0, 0 }; for (int k = 0; k < 4; k++)
            {
                object[] rows = Rows(At(s, kinds[k], "components")); if (rows.Length == 0) continue; mode = modes[k]; List<Beat> l = new List<Beat>(); int at = 0; foreach (object r in rows)
                {
                    object mouse = At(r, "mouse", "button"), key = At(r, "keyboard") ?? At(r, "key"), wait = At(r, "delay"); if (wait != null) { at += Math.Max(0, Int(At(wait, "durationMs"))); continue; } bool down = At(mouse ?? key, "isDown") is bool && (bool)At(mouse ?? key, "isDown"); int u = Int(At(mouse ?? key, "hidUsage")); if (mouse != null && u >= 1 && u <= 5) l.Add(new Beat(at, down ? Beat.Press : Beat.Loose, u - 1, 0)); else if (key != null && Onboard.Scan(u) != 0) l.Add(new Beat(at, down ? Beat.Down : Beat.Up, Onboard.Scan(u), 0)); else return null;
                }
                return l.Count == 0 ? null : l;
            }
            return null;
        }
        static void Shine(MouseSheet s, object c)
        {
            object[] l = Rows(At(c, "firmwareLightingSettings", "effects")); if (l.Length == 0) return; object e = l[0]; string id = Str(At(e, "id")); object part = At(e, id == "FIXED" ? "fixedParams" : id == "CYCLE" ? "cycleParams" : "breathingParams"); if (part == null) return; s.Light.Mode = id == "FIXED" ? "fixed" : id == "CYCLE" ? "cycle" : "breath"; object rgb = At(part, "color", "rgba"); if (rgb != null) s.Light.Color = new Rgb(Part(At(rgb, "red")), Part(At(rgb, "green")), Part(At(rgb, "blue"))).Hex(); int ms = Int(At(part, "periodInMs")); if (ms > 0) s.Light.Period = ms; if (At(part, "intensity") != null) s.Light.Strength = Math.Max(1, (int)Math.Round(Part(At(part, "intensity")) * 100));
        }
    }
}
