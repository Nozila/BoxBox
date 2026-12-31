using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using Uia;

namespace BoxBox
{
    /// What is really on the taskbar: where each icon begins and ends, asked to Windows the way a screen reader does. The windows
    /// inside the taskbar do not tell it: since Windows 11 they stay as wide as they always were, whatever is drawn over them.
    /// It looks when something opens, closes or moves, a few times while the icons settle, and then rests.
    sealed class Ledge : IDisposable
    {
        /// Taken: from where to where each thing goes, in the dots of this process; End: where the clock and its neighbors begin; Scale: how many dots of the screen each one is.
        internal sealed class Look { public IntPtr Bar; public List<int[]> Taken = new List<int[]>(); public int[] Weather; /* the weather of Windows 11: before the icons when they are in the middle, and beside the clock when they are not */ public int Left, Right, End; public double Ratio = 1; internal string Sign() { return Left + "," + Right + "," + End + "," + Ratio.ToString("0.000") + ":" + string.Join(";", Taken.ConvertAll<string>(delegate(int[] t) { return t[0] + "-" + t[1]; }).ToArray()); } }
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n); [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string n); [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Box b);
        const int Kind = 30003, Place = 30001, Named = 30011, Offscreen = 30022; static readonly int[] Kinds = { 50000, 50002, 50003, 50004, 50007, 50011, 50013, 50019, 50031 };
        /// When to look after something moved, in milliseconds: at once, and while the icons slide to their places.
        static readonly int[] Again = { 0, 160, 400, 900, 1900 }; const int Rest = 30000, Apart_ = 90;
        readonly AutoResetEvent bell = new AutoResetEvent(false); readonly Action changed; volatile Look now; volatile bool gone, deep; volatile int fails; int looks; double spent; IUIAutomation ui; IUIAutomationCondition wanted; IUIAutomationCacheRequest ask;
        /// Somebody sees the readout: without that there is nothing to look at.
        internal volatile bool On; internal Look Now { get { return now; } } internal bool Mute { get { return now == null && fails > 2; } } internal string Told { get { return looks + " olhadas, " + (looks == 0 ? 0 : spent / looks).ToString("0.0") + " ms cada"; } }
        internal Ledge(Action onChange) { changed = onChange; Thread t = new Thread(Work); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Priority = ThreadPriority.BelowNormal; t.Start(); }
        /// settling: icons came, went or changed places, and they take a while to stop. Otherwise one look is enough.
        internal void Ask(bool settling) { if (settling) deep = true; bell.Set(); }
        void Work()
        {
            while (!gone)
            {
                bell.WaitOne(Rest); if (gone) return; if (!On) continue; bool all = deep; deep = false; for (int i = 0; i < (all ? Again.Length : 1) && !gone; i++) { if (i > 0 && bell.WaitOne(Again[i] - Again[i - 1])) { if (gone) return; if (deep) { deep = false; all = true; i = -1; Thread.Sleep(Apart_); continue; } } Take(); }
            }
        }
        void Take()
        {
            Stopwatch w = Stopwatch.StartNew(); Look l = null; try { l = Read(); } catch (COMException) { ui = null; } catch (InvalidOperationException) { } catch (InvalidCastException) { ui = null; } catch (ArgumentException) { } catch (TimeoutException) { } catch (UnauthorizedAccessException) { } looks++; spent += w.Elapsed.TotalMilliseconds; if (l == null) { if (++fails < 3) return; } else fails = 0; Look was = now; now = l; if ((was == null) != (l == null) || l != null && was.Sign() != l.Sign() || fails == 3) changed();
        }
        Look Read()
        {
            IntPtr bar = FindWindow("Shell_TrayWnd", null); Box b, n; if (bar == IntPtr.Zero || !GetWindowRect(bar, out b) || b.R <= b.L) return null; if (ui == null) { IUIAutomation u = (IUIAutomation)Activator.CreateInstance(System.Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))); List<IUIAutomationCondition> k = new List<IUIAutomationCondition>(); foreach (int x in Kinds) k.Add(u.CreatePropertyCondition(Kind, x)); wanted = u.CreateOrConditionFromArray(k.ToArray()); IUIAutomationCacheRequest q = u.CreateCacheRequest(); foreach (int p in new int[] { Kind, Place, Named, Offscreen }) q.AddProperty(p); ask = q; ui = u; }
            /* Windows tells the places in the dots of the screen, and this process may be in others, when the scale changed after it opened */ using (Pixels.Real()) { Box all; if (!GetWindowRect(bar, out all) || all.R <= all.L) return null; IUIAutomationElement root = ui.ElementFromHandleBuildCache(bar, ask); tagRECT told = root.CachedBoundingRectangle; if (Math.Abs(told.left - all.L) > 4 || Math.Abs(told.right - all.R) > 4) return null; /* the two do not speak of the same dots: in doubt, nothing is there */ Look l = new Look { Bar = bar, Left = b.L, Right = b.R, End = b.R, Ratio = (b.R - b.L) / (double)(all.R - all.L) }; IntPtr tray = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null); if (tray != IntPtr.Zero && GetWindowRect(tray, out n) && n.R > n.L) l.End = b.L + (int)Math.Floor((n.L - all.L) * l.Ratio);
            /* the list of programs of Windows 10 tells its icons in the dots of when the session began, even after the scale changed: the first one would be out of its own window, and that says by how much */
            IntPtr list = FindWindowEx(FindWindowEx(FindWindowEx(bar, IntPtr.Zero, "ReBarWindow32", null), IntPtr.Zero, "MSTaskSwWClass", null), IntPtr.Zero, "MSTaskListWClass", null); if (list != IntPtr.Zero && GetWindowRect(list, out n) && n.R > n.L)
            {
                IUIAutomationElementArray own = ui.ElementFromHandle(list).FindAllBuildCache(TreeScope.TreeScope_Descendants, wanted, ask); int first = int.MaxValue, last = int.MinValue; for (int i = 0; i < own.Length && i < 400; i++) { tagRECT r = own.GetElement(i).CachedBoundingRectangle; if (r.right - r.left < 3 || r.bottom - r.top < 3) continue; first = Math.Min(first, r.left - all.L); last = Math.Max(last, r.right - all.L); }
                if (last > first) { double k = Stretch(first, n.L - all.L); if (k <= 0) return null; l.Taken.Add(new int[] { b.L + (int)Math.Floor(first * k * l.Ratio), b.L + (int)Math.Ceiling(last * k * l.Ratio) }); }
            }
            IUIAutomationElementArray a = root.FindAllBuildCache(TreeScope.TreeScope_Descendants, wanted, ask); int many = Math.Min(600, a.Length); for (int i = 0; i < many; i++) { IUIAutomationElement e = a.GetElement(i); tagRECT r = e.CachedBoundingRectangle; if (r.left < all.L - 60 || r.right > all.R + 60) return null; if (r.right - r.left < 3 || r.bottom - r.top < 3 || e.CachedIsOffscreen != 0) continue; int x0 = b.L + (int)Math.Floor((r.left - all.L) * l.Ratio), x1 = b.L + (int)Math.Ceiling((r.right - all.L) * l.Ratio); string id = e.CachedAutomationId ?? ""; if (id == "WidgetsButton") l.Weather = new int[] { x0, x1 }; if (id.StartsWith("SystemTray", StringComparison.Ordinal)) { l.End = Math.Min(l.End, x0); continue; } l.Taken.Add(new int[] { x0, x1 }); }
            l.Taken = Join(l.Taken, l.End); return l.Taken.Count == 0 ? null : l; /* there is always a Start button: with nothing at all, it was not the taskbar that answered */ }
        }
        /// By how much the places of the icons have to grow for the first one to be inside its window. 1: they are right; 0: nobody knows.
        internal static double Stretch(int first, int window) { if (first >= window - 8) return 1; double k = first <= 0 ? 0 : window / (double)first; return k > 1 && k <= 5 ? k : 0; }
        /// In order, and those that touch as one. What begins where the clock is belongs to it.
        internal static List<int[]> Join(List<int[]> all, int end)
        {
            List<int[]> l = all.FindAll(delegate(int[] t) { return t[0] < end - 3; }); l.Sort(delegate(int[] a, int[] b) { return a[0].CompareTo(b[0]); }); List<int[]> o = new List<int[]>(); foreach (int[] t in l) { if (o.Count > 0 && t[0] <= o[o.Count - 1][1] + 6) o[o.Count - 1][1] = Math.Max(o[o.Count - 1][1], t[1]); else o.Add(new int[] { t[0], t[1] }); } return o;
        }

        // ---- where the readout fits
        /// The room beside an icon that is left empty: one more program can open there before anybody moves.
        internal const int Slot = 48, Edge = 12, Clock = 8;
        /// From where to where the readout goes, with whole columns only, or null when not even one fits. widths: with four columns, with three and so on; k: the scale. With the weather in its corner it goes to before the clock.
        internal static int[] Fit(Look l, int[] widths, double k)
        {
            if (l == null || l.Taken.Count == 0) return null; Func<int, int> d = delegate(int v) { return (int)Math.Ceiling(v * k); }; int from = l.Left + d(Edge), to = l.Taken[0][0] - d(Slot); bool late = false, right = l.Weather != null && l.Weather[0] <= l.Taken[0][0] + 3; /* before the first icon */ for (int i = 0; i + 1 < l.Taken.Count; i++) { int a = l.Taken[i][1] + d(Slot), b = l.Taken[i + 1][0] - d(Slot); if (b - a > to - from) { from = a; to = b; late = l.Weather != null && l.Weather[0] >= b; } } /* or between the weather and the icons */
            int last = l.Taken[l.Taken.Count - 1][1] + d(Slot), end = l.End - d(Clock); Func<int, int> most = delegate(int room) { foreach (int w in widths) if (d(w) <= room) return d(w); return 0; }; int before = most(to - from), after = most(end - last), fair = widths.Length > 2 ? d(widths[widths.Length - 2]) : 1; bool there = right ? after >= fair || after >= before : before < fair && after > before; if (Math.Max(before, after) == 0) return null; return there ? new int[] { end - after, end } : late ? new int[] { to - before, to } : new int[] { from, from + before };
        }
        public void Dispose() { gone = true; bell.Set(); }
    }
}
