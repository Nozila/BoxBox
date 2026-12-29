using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Uia;

namespace BoxBox
{
    /// Painting with color in the program on the screen: the exact color goes into the field where the program takes its code,
    /// the width into its slider, and the mouse makes every line.
    partial class Hands
    {
        [DllImport("winmm")] static extern int timeBeginPeriod(int ms); [DllImport("winmm")] static extern int timeEndPeriod(int ms);
        const int Known = 30011, Range_ = 10003; string dyed; int wide;
        static readonly Regex mixer = new Regex(@"^(?:edit(?:ar)? (?:as )?(?:colou?rs|cores)|more colou?rs|mais cores)\b"), width = new Regex(@"^(?:size|tamanho|brush size|tamanho do pincel|espessura)$"), brushes = new Regex(@"^(?:brush(?:es)?|pincel|pinceis)$");
        internal static Spot Mixer(Sight s) { return s.Spots.Find(delegate(Spot p) { return p.Kind == "botão" && !p.Off && mixer.IsMatch(Talk.Plain(p.Name).Trim()); }); }
        internal static Spot Brush(Sight s) { return s.Spots.Find(delegate(Spot p) { return (p.Kind == "opção" || p.Kind == "botão") && !p.Off && brushes.IsMatch(Talk.Plain(p.Name).Trim()); }); }
        /// How many pixels of the screen one of the canvas takes: by its own size when it is whole on the screen, and otherwise by what the program says.
        internal static double Zoom(Sight s)
        {
            Spot at = s.Spots.Find(delegate(Spot p) { return p.Kind == "área"; }); foreach (Spot p in s.Spots) { Match m = Regex.Match(p.Name ?? "", @"^(\d{2,5})\s*[x×]\s*(\d{2,5})\s*px$"); if (m.Success && at != null && at.X + at.W < s.Left + s.Width - 24) { double z = at.W / double.Parse(m.Groups[1].Value); if (z > .05 && z < 20) return z; } }
            foreach (Spot p in s.Spots) { Match m = Regex.Match(p.Value ?? "", @"^(\d{1,4})\s?%$"); if (m.Success && Talk.Plain(p.Name) == "zoom") return Math.Max(.05, int.Parse(m.Groups[1].Value) / 100.0); } return 1;
        }
        string Dye(string hex, Sight w)
        {
            if (dyed == hex) return null; Spot m = Mixer(w); if (m == null || m.Thing == null) return "este programa não deixa escolher a cor"; string end = Try<string>(delegate
            {
                Begin(); IUIAutomationInvokePattern go = ((IUIAutomationElement)m.Thing).GetCurrentPattern(Invoke_) as IUIAutomationInvokePattern; if (go == null) return "o botão de cores não abriu"; go.Invoke(); IUIAutomationElement box = null; IUIAutomationCondition code = ui.CreatePropertyCondition(Known, "HexTextBox");
                for (int i = 0; i < 40 && box == null; i++) { Thread.Sleep(50); try { IUIAutomationElement f = ui.GetFocusedElement(); for (int up = 0; up < 4 && f != null && box == null; up++) { f = ui.RawViewWalker.GetParentElement(f); if (f == null || f.CurrentControlType == 50032) break; box = f.FindFirst(TreeScope.TreeScope_Descendants, code); } } catch (COMException) { } }
                if (box == null) { Down(new int[] { 27 }); return "a janela de cores não mostrou onde escrever o código da cor"; } bool right = false; for (int i = 0; i < 2 && !right; i++) { box.SetFocus(); Thread.Sleep(70); Down(new int[] { 17, 65 }); Thread.Sleep(40); if (!Letters(hex, 8, 5)) break; Thread.Sleep(80); IUIAutomationValuePattern v = box.GetCurrentPattern(Value_) as IUIAutomationValuePattern; right = v != null && string.Equals((v.CurrentValue ?? "").Trim(), hex, StringComparison.OrdinalIgnoreCase); }
                if (!right) try { IUIAutomationValuePattern v = box.GetCurrentPattern(Value_) as IUIAutomationValuePattern; if (v != null) { v.SetValue(hex); Thread.Sleep(120); right = string.Equals((v.CurrentValue ?? "").Trim(), hex, StringComparison.OrdinalIgnoreCase); box.SetFocus(); } } catch (COMException) { } /* the keys did not get there: the box takes the text directly */ if (!right) { Down(new int[] { 27 }); return "o programa não aceitou o código da cor"; } Down(new int[] { 13 }); for (int i = 0; i < 24; i++) { Thread.Sleep(50); string id; try { IUIAutomationElement f = ui.GetFocusedElement(); id = f == null ? "" : f.CurrentAutomationId ?? ""; } catch (COMException) { id = ""; } if (id != "HexTextBox" && id != "ColorSpectrum") { Thread.Sleep(220); return ""; } if (i == 8) Down(new int[] { 13 }); } Down(new int[] { 27 }); return "a janela de cores não fechou";
            }, 9000); if (end != "") return end ?? "o programa não respondeu ao escolher a cor"; dyed = hex; return null;
        }
        void Thick(int px, Sight w)
        {
            if (wide == px) return; Spot s = w.Spots.Find(delegate(Spot p) { return p.Kind == "controle" && width.IsMatch(Talk.Plain(p.Name).Trim()); }); if (s == null || s.Thing == null) return; string ok = Try<string>(delegate { IUIAutomationRangeValuePattern r = ((IUIAutomationElement)s.Thing).GetCurrentPattern(Range_) as IUIAutomationRangeValuePattern; if (r == null) return null; r.SetValue(Math.Max(r.CurrentMinimum, Math.Min(r.CurrentMaximum, px))); return "sim"; }, 1500); if (ok != null) wide = px;
        }
        /// One color, with all its lines. It looks at the longest one at the end: is the color really there?
        string Coat_(Step s, Sight w)
        {
            Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); string bad = Dye(s.Coat.Hex, w); if (bad != null) return bad; double k = s.Room.Width / (double)s.Plan.Wide; Thick(Math.Max(1, (int)Math.Round(s.Coat.Width * k / s.Zoom)), w); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); At was; GetCursorPos(out was); int[] big = null; int n = 0; timeBeginPeriod(1); try
            {
                for (int at = 0, late = 0; at < s.Coat.Lines.Count; at++)
                {
                    int[] l = s.Coat.Lines[at]; if (Halt()) return null; int x0 = s.Room.X + (int)(l[0] * k), y0 = s.Room.Y + (int)(l[1] * k); if (n++ % 12 == 0 && (!Shows(x0, y0, w) || Root(GetForegroundWindow()) != Root(w.Window))) return Lang.T("Tem outra janela na frente."); if (big == null || Math.Abs(l[2] - l[0]) > Math.Abs(big[2] - big[0])) big = l;
                    Glide(x0, y0); Thread.Sleep(3); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); if (!Send(new Input[] { down })) return Refused; try { for (int p = 2; p + 1 < l.Length; p += 2) { int x1 = s.Room.X + (int)(l[p] * k), y1 = s.Room.Y + (int)(l[p + 1] * k), steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((double)(x1 - x0) * (x1 - x0) + (double)(y1 - y0) * (y1 - y0)) / 24)); for (int i = 1; i <= steps; i++) { Glide(x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps); Thread.Sleep(1); } x0 = x1; y0 = y1; } Thread.Sleep(3); } finally { Free(new Input[] { up }); } Thread.Sleep(3); if (at == 0 && s.Coat.Width > 2) { Thread.Sleep(90); if (!Inked(l, s, k)) { if (++late > 4) { dyed = null; wide = 0; return Sketch.Blank; } Thread.Sleep(150); at--; } } // the program may still have the color of before: the first line goes again until it is right
                }
            }
            finally { timeEndPeriod(1); SetCursorPos(was.X, was.Y); }
            Thread.Sleep(120); if (big != null && s.Coat.Width > 2 && !Inked(big, s, k)) { dyed = null; wide = 0; return Sketch.Blank; }
            if (!s.Last) return null; Thread.Sleep(200); using (Bitmap b = Grab(s.Room)) { if (b == null) return null; double same = s.Plan.Alike(b); return same < .85 ? Lang.T("O desenho saiu diferente do que eu planejei: só ") + (same * 100).ToString("0") + Lang.T("% das cores estão no lugar.") : null; }
        }

        /// Is the color of this layer in the middle of the line? Yes when the screen cannot be photographed.
        static bool Inked(int[] l, Step s, double k) { using (Bitmap b = Grab(new Rectangle(s.Room.X + (int)((l[0] + l[2]) / 2 * k) - 1, s.Room.Y + (int)((l[1] + l[3]) / 2 * k) - 1, 3, 3))) { if (b == null) return true; Color c = b.GetPixel(1, 1); return Math.Abs(c.R - s.Coat.Ink.R) + Math.Abs(c.G - s.Coat.Ink.G) + Math.Abs(c.B - s.Coat.Ink.B) <= 24; } }

        // ---- the screen that went to sleep
        [DllImport("kernel32")] static extern uint SetThreadExecutionState(uint how); [DllImport("user32")] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access); [DllImport("user32")] static extern bool CloseDesktop(IntPtr h);
        /// Locked: nobody but the user can open it, and what is behind cannot be seen.
        internal static Func<bool> Locked = delegate { IntPtr h = OpenInputDesktop(0, false, 1); if (h == IntPtr.Zero) return true; CloseDesktop(h); int me; using (Process p = Process.GetCurrentProcess()) me = p.SessionId; foreach (Process p in Process.GetProcessesByName("LogonUI")) using (p) try { if (p.SessionId == me) return true; } catch (InvalidOperationException) { } return false; };
        /// With the screen off, Windows stops drawing the windows and whoever looks sees them as they were minutes ago. A nudge turns it on, and it stays on while this thread works.
        static void Wake() { SetThreadExecutionState(0x80000003); if (Sensors.IdleSeconds() < 55) return; Input a = new Input(), b = new Input(); a.MouseFlags = b.MouseFlags = 1; a.X = 1; b.X = -1; Send(new Input[] { a, b }); Thread.Sleep(1800); }
    }
}
