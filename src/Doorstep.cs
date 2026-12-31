using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using Uia;

namespace BoxBox
{
    /// Looks at where the keyboard is before a value is put there. It believes in Windows and in the browser, and never in what is written in the page.
    static class Doorstep
    {
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr OpenProcess(uint how, bool inherit, int id); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageNameW(IntPtr p, int how, StringBuilder b, ref int n);
        const int Document = 50030, Value_ = 10002; internal static readonly Guid Uia_ = new Guid("ff48dba4-60ef-4201-aa87-54103eef594e");

        static string Where(int id) { IntPtr p = OpenProcess(0x1000, false, id); if (p == IntPtr.Zero) return ""; try { StringBuilder b = new StringBuilder(1024); int n = b.Capacity; return QueryFullProcessImageNameW(p, 0, b, ref n) ? b.ToString() : ""; } finally { CloseHandle(p); } }
        /// Who signed the file, when Windows says that the signature is good. Empty: nobody, or it cannot be known.
        internal static string Signer(string file)
        {
            try { string who; using (X509Certificate2 c = new X509Certificate2(X509Certificate.CreateFromSignedFile(file))) who = c.GetNameInfo(X509NameType.SimpleName, false); return !string.IsNullOrEmpty(who) && Seal.By(file, who) ? who : ""; }
            catch (CryptographicException) { return ""; } catch (IOException) { return ""; } catch (ArgumentException) { return ""; } catch (UnauthorizedAccessException) { return ""; }
        }
        /// The number that Windows gives to a thing of the screen, and to no other while it lives.
        internal static string Id(IUIAutomationElement e) { object raw = e.GetRuntimeId(); Array a = raw as Array; if (a == null) return ""; StringBuilder b = new StringBuilder(); foreach (object n in a) b.Append(b.Length > 0 ? "." : "").Append(n); return b.ToString(); }

        /// null when it is not known for sure: no field, something changed while looking, or a program that does not answer.
        internal static Stand Look() { Stand s = null; Thread t = new Thread(delegate() { try { using (Pixels.Real()) s = Look_(); } catch (COMException) { } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (ArgumentException) { } catch (UnauthorizedAccessException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); return t.Join(3000) ? s : null; }
        static Stand Look_()
        {
            IntPtr h = GetForegroundWindow(); int id; GetWindowThreadProcessId(h, out id); if (h == IntPtr.Zero || id == 0) return null; IUIAutomation ui = (IUIAutomation)Activator.CreateInstance(Type.GetTypeFromCLSID(Uia_)); IUIAutomationElement e = ui.GetFocusedElement(); if (e == null || e.CurrentProcessId != id) return null;
            Stand s = new Stand(); s.Window = h; s.Thing = e; s.File = Where(id); if (s.File == "") return null; s.Signer = Signer(s.File); s.Field = Id(e); s.Hidden = e.CurrentIsPassword != 0; tagRECT r = e.CurrentBoundingRectangle; s.Area = Rectangle.FromLTRB(r.left, r.top, Math.Max(r.left, r.right), Math.Max(r.top, r.bottom));
            // A page may write that a piece of itself is a page, with any address. So all of them are told, and all of them have to be right: the real ones are always among them, and one that lies only makes it be refused.
            // The frame that holds another page is also called a page, with no address and with the page right inside of it: that one says nothing. Any other without an address is told, and is refused.
            IUIAutomationTreeWalker w = ui.RawViewWalker; int n = 0; bool inner = false; for (IUIAutomationElement p = e; p != null; p = w.GetParentElement(p)) { if (++n > 400) return null; if (p.CurrentControlType != Document) { inner = false; continue; } IUIAutomationValuePattern v = p.GetCurrentPattern(Value_) as IUIAutomationValuePattern; string at = v == null ? "" : v.CurrentValue ?? ""; if (at != "" || !inner) s.Frames.Add(at); inner = true; }
            if (s.Frames.Count > 0) s.Top = s.Frames[s.Frames.Count - 1]; IUIAutomationElement now = ui.GetFocusedElement(); return now != null && Id(now) == s.Field && GetForegroundWindow() == h ? s : null;
        }
        /// Is it still the same place? Asked before each letter: a page that changes in the middle gets the letters that already went, and not one more.
        internal static bool Same(Stand a, Stand b)
        {
            if (a == null || b == null || a.Window != b.Window || a.File != b.File || a.Signer != b.Signer || a.Field != b.Field || a.Field == "" || a.Hidden != b.Hidden || a.Top != b.Top || a.Frames.Count != b.Frames.Count) return false; for (int i = 0; i < a.Frames.Count; i++) if (a.Frames[i] != b.Frames[i]) return false; return true;
        }
    }

    /// Covers in the pictures the fields that got something of an account. The AI sees the screen, and a code of six digits is in plain sight in it. With no field to cover it does nothing, and today nothing puts one here.
    static class Shroud
    {
        [DllImport("user32")] static extern bool IsWindow(IntPtr h); [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint how); [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Box b);
        sealed class Patch { public IntPtr Window; public object Thing; public string Field; public Rectangle Was; public int Gone; public bool Left; }
        /// The letters may pass a little over the edge that the program says. Stay: a page that draws the field again makes another one in the same place, so the place stays covered for this long after the field is gone.
        internal const int Edge = 6, Stay = 120000; static readonly List<Patch> all = new List<Patch>();
        /// Where a field is now. null: it does not exist any more. TimeoutException: it was not possible to know. The tests change these.
        internal static Func<object, Rectangle?> Find = Find_; internal static Func<IntPtr, bool> Lives = IsWindow; internal static Func<IntPtr, Point> Corner = Corner_; internal static Func<int> Clock = delegate { return Environment.TickCount; };

        /// Before the first letter: a picture may be taken in the middle.
        internal static void Put(Stand s) { lock (all) { all.RemoveAll(delegate(Patch p) { return p.Window == s.Window && p.Field == s.Field; }); all.Add(new Patch { Window = s.Window, Thing = s.Thing, Field = s.Field, Was = s.Area }); } }
        internal static void Clear() { lock (all) all.Clear(); }
        internal static int Count { get { lock (all) return all.Count; } }

        static Point Corner_(IntPtr h) { Box b; using (Pixels.Real()) return GetWindowRect(h, out b) ? new Point(b.L, b.T) : Point.Empty; }
        static Rectangle? Find_(object thing)
        {
            IUIAutomationElement e = thing as IUIAutomationElement; if (e == null) return null; Rectangle? r = null; bool over = false; Thread t = new Thread(delegate() { try { using (Pixels.Real()) { tagRECT q = e.CurrentBoundingRectangle; r = Rectangle.FromLTRB(q.left, q.top, Math.Max(q.left, q.right), Math.Max(q.top, q.bottom)); over = true; } } catch (COMException x) { over = x.ErrorCode == unchecked((int)0x80040201); /* the thing is not there any more */ } catch (InvalidOperationException) { } catch (InvalidCastException) { } });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); if (!t.Join(500) || !over) throw new TimeoutException(); return r;
        }
        /// The places to cover in the picture of a window, or of the whole screen when it is zero, from the corner of the picture.
        static List<Rectangle> Areas(IntPtr window, Func<Point> corner)
        {
            List<Patch> l; lock (all) l = new List<Patch>(all); List<Rectangle> o = new List<Rectangle>(); IntPtr root = window == IntPtr.Zero ? window : GetAncestor(window, 2); if (root == IntPtr.Zero) root = window; int now = Clock();
            foreach (Patch p in l)
            {
                if (!Lives(p.Window) || p.Left && now - p.Gone > Stay) { lock (all) all.Remove(p); continue; } if (window != IntPtr.Zero && p.Window != root && p.Window != window) continue;
                Rectangle was = p.Was; if (!p.Left) { Rectangle? at = Find(p.Thing); if (at == null) { p.Left = true; p.Gone = now; } else if (at.Value.Width > 0 && at.Value.Height > 0) p.Was = was = at.Value; } Point c = corner(); was.Inflate(Edge, Edge); was.Offset(-c.X, -c.Y); o.Add(was);
            }
            return o;
        }
        /// Takes a picture with the fields covered, where they were before it and where they are after: a page may be rolling. null when it cannot be known where they are, and then there is no picture.
        internal static Bitmap Over(IntPtr window, Point at, Func<Bitmap> draw)
        {
            if (Count == 0) return draw(); Func<Point> corner = delegate { return window == IntPtr.Zero ? at : Corner(window); }; Bitmap b = null; bool good = false;
            try { List<Rectangle> l = Areas(window, corner); b = draw(); if (b == null) return null; l.AddRange(Areas(window, corner)); if (l.Count > 0) using (Graphics g = Graphics.FromImage(b)) using (SolidBrush s = new SolidBrush(Color.FromArgb(96, 96, 96))) foreach (Rectangle r in l) g.FillRectangle(s, r); good = true; return b; }
            catch (TimeoutException) { return null; } finally { if (!good && b != null) b.Dispose(); }
        }
        /// Is this one of the fields, or something in its place? What it has inside is not told in words either.
        internal static bool Hides(Rectangle r, Func<string> id)
        {
            List<Patch> l; lock (all) l = new List<Patch>(all); if (l.Count == 0) return false; foreach (Patch p in l) { Rectangle w = p.Was; w.Inflate(Edge, Edge); if (r.Width > 0 && r.Height > 0 && w.Contains(r)) return true; } string s = id == null ? "" : id(); return s != "" && l.Exists(delegate(Patch p) { return p.Field == s; });
        }
        internal static bool Hides(IUIAutomationElement e) { if (Count == 0) return false; tagRECT r = e.CurrentBoundingRectangle; return Hides(Rectangle.FromLTRB(r.left, r.top, Math.Max(r.left, r.right), Math.Max(r.top, r.bottom)), delegate { return Doorstep.Id(e); }); }
    }
}
