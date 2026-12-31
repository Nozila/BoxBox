using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace BoxBox
{
    /// The drawing of what a warning is about: the part or the thing itself, and not a triangle that is the same for all of them. Drawn here, in a box of 24:
    /// the body is a wash of the colour, the outline is a line of it, and what identifies the thing is solid.
    public sealed class Emblem : FrameworkElement
    {
        sealed class Sketch { public Geometry Body, Lines, Solid; }
        static readonly Dictionary<string, string[]> drawn = new Dictionary<string, string[]>
        {
            { "card", new string[] { "M 6.5,6.2 H 19.5 A 2,2 0 0 1 21.5,8.2 V 13.8 A 2,2 0 0 1 19.5,15.8 H 4.5 V 6.2 Z", "M 2.5,3.8 H 4.5 V 20.2 M 7.6,15.8 V 18.4 H 14 V 15.8 M 7.4,9 V 13 M 18,11 A 3.2,3.2 0 1 1 11.6,11 A 3.2,3.2 0 1 1 18,11 Z", "M 16.1,11 A 1.3,1.3 0 1 1 13.5,11 A 1.3,1.3 0 1 1 16.1,11 Z" } },
            { "chip", new string[] { "M 8.4,6.2 H 15.6 A 2.2,2.2 0 0 1 17.8,8.4 V 15.6 A 2.2,2.2 0 0 1 15.6,17.8 H 8.4 A 2.2,2.2 0 0 1 6.2,15.6 V 8.4 A 2.2,2.2 0 0 1 8.4,6.2 Z", "M 9,6.2 V 3 M 12,6.2 V 3 M 15,6.2 V 3 M 9,21 V 17.8 M 12,21 V 17.8 M 15,21 V 17.8 M 6.2,9 H 3 M 6.2,12 H 3 M 6.2,15 H 3 M 21,9 H 17.8 M 21,12 H 17.8 M 21,15 H 17.8", "M 10.3,9.5 H 13.7 A .8,.8 0 0 1 14.5,10.3 V 13.7 A .8,.8 0 0 1 13.7,14.5 H 10.3 A .8,.8 0 0 1 9.5,13.7 V 10.3 A .8,.8 0 0 1 10.3,9.5 Z" } },
            { "disk", new string[] { "M 7,2.6 H 17 A 2.4,2.4 0 0 1 19.4,5 V 19 A 2.4,2.4 0 0 1 17,21.4 H 7 A 2.4,2.4 0 0 1 4.6,19 V 5 A 2.4,2.4 0 0 1 7,2.6 Z", "M 16.7,10.2 A 4.7,4.7 0 1 1 7.3,10.2 A 4.7,4.7 0 1 1 16.7,10.2 Z M 16.2,18.2 L 12.9,12", "M 13.3,10.2 A 1.3,1.3 0 1 1 10.7,10.2 A 1.3,1.3 0 1 1 13.3,10.2 Z M 9,18 A 1.1,1.1 0 1 1 6.8,18 A 1.1,1.1 0 1 1 9,18 Z" } },
            { "heat", new string[] { "M 13.4,13.4 V 5.2 A 2.7,2.7 0 0 0 8,5.2 V 13.4 A 4.6,4.6 0 1 0 13.4,13.4 Z", "M 17,5.4 H 20 M 17,9 H 19 M 17,12.6 H 20 M 10.7,15 V 8.4", "M 13.1,17.2 A 2.4,2.4 0 1 1 8.3,17.2 A 2.4,2.4 0 1 1 13.1,17.2 Z" } },
            { "screen", new string[] { "M 4.6,3.6 H 19.4 A 2.1,2.1 0 0 1 21.5,5.7 V 14.3 A 2.1,2.1 0 0 1 19.4,16.4 H 4.6 A 2.1,2.1 0 0 1 2.5,14.3 V 5.7 A 2.1,2.1 0 0 1 4.6,3.6 Z", "M 12,16.4 V 20.4 M 8,20.4 H 16 M 5.6,10.2 H 8.6 L 10.4,6.8 L 13.2,13.4 L 15,10.2 H 18.4", "" } },
            { "memory", new string[] { "M 4,6.4 H 20 A 1.5,1.5 0 0 1 21.5,7.9 V 16.2 H 2.5 V 7.9 A 1.5,1.5 0 0 1 4,6.4 Z", "M 5,16.2 V 18.8 M 7.8,16.2 V 18.8 M 10.6,16.2 V 18.8 M 15,16.2 V 18.8 M 17.8,16.2 V 18.8", "M 5,9 H 8 V 13.4 H 5 Z M 10.5,9 H 13.5 V 13.4 H 10.5 Z M 16,9 H 19 V 13.4 H 16 Z" } },
            { "game", new string[] { "M 7.6,6.6 H 16.4 A 5,5 0 0 1 21.3,10.6 L 22.2,15.4 A 2.7,2.7 0 0 1 17.4,17.4 L 15.6,15.2 H 8.4 L 6.6,17.4 A 2.7,2.7 0 0 1 1.8,15.4 L 2.7,10.6 A 5,5 0 0 1 7.6,6.6 Z", "M 8,8.8 V 12.8 M 6,10.8 H 10", "M 16.3,12.2 A 1.2,1.2 0 1 1 13.9,12.2 A 1.2,1.2 0 1 1 16.3,12.2 Z M 18.7,9.8 A 1.2,1.2 0 1 1 16.3,9.8 A 1.2,1.2 0 1 1 18.7,9.8 Z" } },
            { "record", new string[] { "M 4.8,6.2 H 13.4 A 2.3,2.3 0 0 1 15.7,8.5 V 15.5 A 2.3,2.3 0 0 1 13.4,17.8 H 4.8 A 2.3,2.3 0 0 1 2.5,15.5 V 8.5 A 2.3,2.3 0 0 1 4.8,6.2 Z", "M 15.7,10.6 L 21.5,7.4 V 16.6 L 15.7,13.4", "M 11.5,12 A 2.4,2.4 0 1 1 6.7,12 A 2.4,2.4 0 1 1 11.5,12 Z" } },
            { "shield", new string[] { "M 12,2.6 L 19.8,5.4 V 11.6 C 19.8,16.4 16.6,19.8 12,21.4 C 7.4,19.8 4.2,16.4 4.2,11.6 V 5.4 Z", "M 8.4,11.8 L 11,14.4 L 15.8,9.2", "" } },
            { "energy", new string[] { "M 13.6,2.6 L 5,13.6 H 10.9 L 10,21.4 L 19,10.2 H 12.8 Z", "", "" } },
            { "start", new string[] { "M 5.2,3.8 H 18.8 A 2.4,2.4 0 0 1 21.2,6.2 V 17.8 A 2.4,2.4 0 0 1 18.8,20.2 H 5.2 A 2.4,2.4 0 0 1 2.8,17.8 V 6.2 A 2.4,2.4 0 0 1 5.2,3.8 Z", "M 2.8,8.4 H 21.2 M 12,17.4 V 11.6 M 9.2,14 L 12,11.2 L 14.8,14", "M 6.8,6.1 A .9,.9 0 1 1 5,6.1 A .9,.9 0 1 1 6.8,6.1 Z" } },
            { "battery", new string[] { "M 4.8,6.8 H 17 A 2.3,2.3 0 0 1 19.3,9.1 V 14.9 A 2.3,2.3 0 0 1 17,17.2 H 4.8 A 2.3,2.3 0 0 1 2.5,14.9 V 9.1 A 2.3,2.3 0 0 1 4.8,6.8 Z", "M 21.7,10.4 V 13.6", "M 5.9,9.6 H 8.6 V 14.4 H 5.9 A .6,.6 0 0 1 5.3,13.8 V 10.2 A .6,.6 0 0 1 5.9,9.6 Z" } },
            { "power", new string[] { "M 20.4,13 A 8.4,8.4 0 1 1 3.6,13 A 8.4,8.4 0 1 1 20.4,13 Z", "", "M 11.1,2.6 H 12.9 V 12.4 H 11.1 Z" } },
            { "mouse", new string[] { "M 12,2.6 A 5.6,5.6 0 0 1 17.6,8.2 V 15.8 A 5.6,5.6 0 0 1 6.4,15.8 V 8.2 A 5.6,5.6 0 0 1 12,2.6 Z", "M 6.4,10.6 H 17.6", "M 11,5.2 H 13 V 8.8 H 11 Z" } },
            { "pulse", new string[] { "M 4.9,3.8 H 19.1 A 2.4,2.4 0 0 1 21.5,6.2 V 17.8 A 2.4,2.4 0 0 1 19.1,20.2 H 4.9 A 2.4,2.4 0 0 1 2.5,17.8 V 6.2 A 2.4,2.4 0 0 1 4.9,3.8 Z", "M 6,16.6 V 13.8 M 9,16.6 V 13.2 M 15,16.6 V 13.8 M 18,16.6 V 13.2", "M 10.9,6.6 H 13.1 V 17.4 H 10.9 Z" } },
            { "notice", new string[] { "M 12,3.4 L 21.6,20 H 2.4 Z", "M 12,9.4 V 14", "M 13.1,16.8 A 1.1,1.1 0 1 1 10.9,16.8 A 1.1,1.1 0 1 1 13.1,16.8 Z" } }
        };
        static readonly Dictionary<string, Sketch> made = new Dictionary<string, Sketch>();
        /// What each warning of the game, reading of the computer and finding of a match is about.
        static readonly Dictionary<string, string> about = new Dictionary<string, string>
        {
            { "heat", "heat" }, { "cpuheat", "heat" }, { "warm", "heat" }, { "battery", "battery" }, { "ram", "memory" }, { "mouse", "mouse" }, { "locked", "screen" }, { "lock", "screen" }, { "rate", "screen" }, { "hz", "screen" }, { "video", "card" }, { "gpu", "card" }, { "room", "card" }, { "bar", "card" }, { "pcie", "card" }, { "hags", "card" },
            { "core", "chip" }, { "clock", "chip" }, { "jerks", "pulse" }, { "goal", "game" }, { "mode", "game" }, { "dvr", "record" }, { "vbs", "shield" }, { "plan", "energy" }, { "start", "start" }, { "black", "power" }
        };
        /// id: the name of the check or of the finding. fell: what went down, when it is about falls.
        internal static string Of(string id, string fell)
        {
            string s; if (!string.IsNullOrEmpty(fell)) return fell.StartsWith("disk") ? "disk" : about.TryGetValue(fell, out s) ? s : "notice"; if (string.IsNullOrEmpty(id)) return "notice"; return id.StartsWith("disk") ? "disk" : about.TryGetValue(id, out s) ? s : "notice";
        }
        internal static IEnumerable<string> All { get { return drawn.Keys; } }
        static Sketch Get(string id)
        {
            Sketch s; if (made.TryGetValue(id, out s)) return s; string[] d = drawn.ContainsKey(id) ? drawn[id] : drawn["notice"]; Func<string, Geometry> parse = delegate(string t) { if (t == "") return null; Geometry g = Geometry.Parse("F1 " + t); g.Freeze(); return g; }; return made[id] = new Sketch { Body = parse(d[0]), Lines = parse(d[1]), Solid = parse(d[2]) };
        }
        internal string Subject { get; private set; } string ink = "Hot";
        public Emblem(string subject, string tone, double size) { Subject = subject; ink = tone; Width = Height = size; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext d)
        {
            double k = Math.Min(ActualWidth, ActualHeight) / 24; if (k <= 0) return; Sketch s = Get(Subject); Brush b = TryFindResource(ink) as Brush ?? Brushes.Gray; /* thinner as it grows, so that it is never a blot nor a thread */ Pen p = new Pen(b, Math.Max(1.35, Math.Min(2.2, 1.7 * k)) / k); p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.LineJoin = PenLineJoin.Round; p.Freeze();
            d.PushTransform(new ScaleTransform(k, k)); d.PushOpacity(.2); d.DrawGeometry(b, null, s.Body); d.Pop(); d.DrawGeometry(null, p, s.Body); if (s.Lines != null) d.DrawGeometry(null, p, s.Lines); if (s.Solid != null) d.DrawGeometry(b, null, s.Solid); d.Pop();
        }
    }
}
