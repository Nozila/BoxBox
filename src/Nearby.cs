using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// The screens as the choices of the mouse know them: by model, because the number Windows gives changes with the cables. Two of the same model count as one.
    internal static class Nearby
    {
        [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; } [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public int Size, L, T, R, B, l, t, r, b, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Device { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; }
        [DllImport("user32")] static extern bool GetCursorPos(out Spot p); [DllImport("user32")] static extern IntPtr MonitorFromPoint(Spot p, int how); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref Info i); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string d, int n, ref Device x, int flags);
        /// "MONITOR\ABC1234\{...}\0001" is the model ABC1234. No serial number is in it, nor is one asked for.
        internal static string Model(string id) { string[] p = (id ?? "").Split('\\'); return p.Length > 1 && p[1] != "" ? p[1].ToUpperInvariant() : null; }
        static string Of(string screen) { Device d = new Device(); d.Size = Marshal.SizeOf(typeof(Device)); return EnumDisplayDevices(screen, 0, ref d, 0) ? Model(d.Id) ?? screen : screen; }
        static IntPtr was; static string named;
        /// Asked several times a second, so the name is only looked up when the pointer changes screen.
        internal static string Under() { Spot p; if (!GetCursorPos(out p)) return ""; IntPtr m = MonitorFromPoint(p, 2); if (m == was && named != null) return named; Info i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); if (!GetMonitorInfo(m, ref i)) return ""; named = Of(i.Name); was = m; return named; }
        /// Each model that is on now, with what to call it on the page.
        internal static List<KeyValuePair<string, string>> All()
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(); int n = 0; foreach (System.Windows.Forms.Screen s in System.Windows.Forms.Screen.AllScreens) { n++; string id = Of(s.DeviceName); if (!l.Exists(delegate(KeyValuePair<string, string> x) { return x.Key == id; })) l.Add(new KeyValuePair<string, string>(id, Lang.T("Tela ") + n + (s.Primary ? Lang.T(", a principal") : "") + ", " + s.Bounds.Width + " × " + s.Bounds.Height)); } return l;
        }
    }

    /// How many hours of use the battery still has, by how fast this mouse really went down since it left the cable. Nothing is said before it lost
    /// five points in at least one hour of use: with less than that the number would be a guess.
    internal sealed class Ebb
    {
        internal const string Name = "mouse-bateria.txt"; double from = -1, used; int least = 100; DateTime seen; bool read;
        internal double Take(MouseState s, bool here, DateTime now, string file)
        {
            if (!read) { read = true; try { if (file != null && File.Exists(file)) { string[] p = File.ReadAllText(file).Split('|'); if (p.Length == 3) { from = double.Parse(p[0], CultureInfo.InvariantCulture); used = double.Parse(p[1], CultureInfo.InvariantCulture); least = int.Parse(p[2], CultureInfo.InvariantCulture); } } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (FormatException) { from = -1; } catch (OverflowException) { from = -1; } }
            double gone = (now - seen).TotalHours; seen = now; if (s.Power != 0) { if (from >= 0) { from = -1; Keep(file); } return -1; } if (s.Percent < 0) return -1;
            if (from < 0 || s.Percent > least + 10) { from = least = s.Percent; used = 0; Keep(file); return -1; } if (here && gone > 0 && gone < .2) used += gone; if (s.Percent < least) { least = s.Percent; Keep(file); } /* the voltage goes up a little when the mouse rests: only the lowest one counts */
            double lost = from - least; return lost < 5 || used < 1 ? -1 : Math.Min(999, s.Percent * used / lost);
        }
        void Keep(string file) { if (file != null) try { File.WriteAllText(file, from.ToString("0.#", CultureInfo.InvariantCulture) + "|" + used.ToString("0.##", CultureInfo.InvariantCulture) + "|" + least.ToString(CultureInfo.InvariantCulture)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
