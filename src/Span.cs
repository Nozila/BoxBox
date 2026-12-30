using System;
using System.Collections.Generic;
using System.Drawing;

namespace BoxBox
{
    /// The sums about more than one monitor, all in real pixels and none of them asking Windows anything, so that every arrangement can be invented in a test.
    internal static class Span
    {
        internal static Rectangle[] Areas(Wall[] all) { return Array.ConvertAll<Wall, Rectangle>(all, delegate(Wall w) { return w.Area; }); }
        /// The monitor that has this point. -1: none has it.
        internal static int On(Rectangle[] walls, Point p) { return Array.FindIndex(walls, delegate(Rectangle r) { return r.Contains(p); }); }
        internal static Point Keep(Rectangle r, Point p) { return new Point(Math.Max(r.X, Math.Min(r.Right - 1, p.X)), Math.Max(r.Y, Math.Min(r.Bottom - 1, p.Y))); }
        /// The same point, or the nearest one that is on a monitor: between two of different heights there are places that exist on none.
        internal static Point Near(Rectangle[] walls, Point p) { if (walls.Length == 0 || On(walls, p) >= 0) return p; Point best = p; long least = long.MaxValue; foreach (Rectangle r in walls) { if (r.Width <= 0 || r.Height <= 0) continue; Point q = Keep(r, p); long x = q.X - p.X, y = q.Y - p.Y, far = x * x + y * y; if (far < least) { least = far; best = q; } } return best; }
        internal static bool Close(Point a, Point b, int most) { return Math.Abs((long)a.X - b.X) <= most && Math.Abs((long)a.Y - b.Y) <= most; }
        /// The way of something that is dragged, always over a monitor and ending exactly where it was asked. To another monitor it goes in shorter steps, so that the programs on the way see it pass. null: one of the ends is on no monitor.
        internal static List<Point> Route(Rectangle[] walls, Point from, Point to)
        {
            int a = On(walls, from), b = On(walls, to); if (walls.Length > 0 && (a < 0 || b < 0)) return null; double x = (double)to.X - from.X, y = (double)to.Y - from.Y; int n = a == b ? 16 : (int)Math.Max(16, Math.Min(48, Math.Ceiling(Math.Sqrt(x * x + y * y) / 90)));
            List<Point> l = new List<Point>(); for (int i = 1; i <= n; i++) l.Add(Near(walls, new Point((int)(from.X + (long)(to.X - from.X) * i / n), (int)(from.Y + (long)(to.Y - from.Y) * i / n)))); return l;
        }
        /// May something be dragged into the window of another program? Only out of a folder, because that is what is always asked before.
        internal static bool May(string app, bool same) { return same || Talk.Plain(app ?? "").StartsWith("explorer"); }

        /// The monitor where the person is: the one with most of the window in front; without one, the one with the mouse; then the main one. -1: there is none.
        internal static int Person(Wall[] all, Rectangle front, Point? mouse)
        {
            if (all.Length == 0) return -1; int best = -1; long most = 0; for (int i = 0; i < all.Length; i++) { Rectangle r = Rectangle.Intersect(all[i].Area, front); long n = (long)r.Width * r.Height; if (n > most) { most = n; best = i; } } if (best >= 0) return best;
            if (mouse.HasValue) best = On(Areas(all), mouse.Value); return best >= 0 ? best : Math.Max(0, Array.FindIndex(all, delegate(Wall w) { return w.Main; }));
        }
        /// Where a window of ours goes in the free part of a monitor: the lower right corner, or the top in the middle. Never past its edges, even when it is larger.
        internal static Point Corner(Rectangle work, Size s, int gap) { return new Point(Math.Max(work.X, work.Right - s.Width - gap), Math.Max(work.Y, work.Bottom - s.Height - gap)); }
        internal static Point Top(Rectangle work, Size s, int gap) { return new Point(work.X + Math.Max(0, (work.Width - s.Width) / 2), work.Y + Math.Max(0, Math.Min(gap, work.Height - s.Height))); }
    }

    /// When a notice goes after the person to another monitor: only after they stayed there for a moment, or it would run away from who is going to click it.
    internal sealed class Heel
    {
        internal const int Stay = 1200; string seen; long since;
        /// at: where the notice is; there: where the person is now. true: go.
        internal bool Step(string at, string there, long now) { if (there == null || there == at) { seen = null; return false; } if (seen != there) { seen = there; since = now; return false; } if (now - since < Stay) return false; seen = null; return true; }
    }
}
