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
        /// How long each part of a coat took, written only when the proofs ask for it.
        static readonly string clocked = Clock_(); static string Clock_() { try { string f = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "teste-pintura.txt"); return System.IO.File.Exists(f) ? f : null; } catch (ArgumentException) { return null; } }
        internal static void Clocked(string s) { if (string.IsNullOrEmpty(clocked)) return; try { System.IO.File.AppendAllText(clocked, DateTime.Now.ToString("HH:mm:ss.fff") + "\t" + s + "\r\n"); } catch (System.IO.IOException) { } }
        static readonly Regex mixer = new Regex(@"^(?:edit(?:ar)? (?:as )?(?:colou?rs|cores)|more colou?rs|mais cores)\b");
        static Spot Window_(Sight s) { return s.Spots.Find(delegate(Spot p) { return p.Kind == "botão" && !p.Off && mixer.IsMatch(Talk.Plain(p.Name).Trim()); }); }
        /// Where this program lets one choose a color: a window of its own, a field for the code or the little squares. null when it has none.
        internal static Spot Mixer(Sight s) { Spot m = Window_(s); if (m != null || !Kit_.Studio(s)) return m; m = Kit_.Field(s); if (m != null) return m; List<KeyValuePair<Spot, Color>> l = Kit_.Palette(s); return l.Count == 0 ? null : l[0].Key; }
        internal static Spot Brush(Sight s) { return s.Spots.Find(delegate(Spot p) { return (p.Kind == "opção" || p.Kind == "botão") && !p.Off && Regex.IsMatch(Kit_.Name(p), Kit_.Brush); }); }
        /// How many pixels of the screen one of the canvas takes: by its own size when it is whole on the screen, and otherwise by what the program says.
        internal static double Zoom(Sight s)
        {
            Spot at = s.Spots.Find(delegate(Spot p) { return p.Kind == "área"; }); foreach (Spot p in s.Spots) { Match m = Regex.Match(p.Name ?? "", @"^(\d{2,5})\s*[x×]\s*(\d{2,5})\s*px$"); if (m.Success && at != null && at.X + at.W < s.Left + s.Width - 24) { double z = at.W / double.Parse(m.Groups[1].Value); if (z > .05 && z < 20) return z; } }
            foreach (Spot p in s.Spots) { Match m = Regex.Match(p.Value ?? "", @"^(\d{1,4})\s?%$"); if (m.Success && Talk.Plain(p.Name) == "zoom") return Math.Max(.05, int.Parse(m.Groups[1].Value) / 100.0); } return 1;
        }
        /// In what is open: the field for the code of a color, by the name Paint gives it or by what any other shows in it.
        IUIAutomationElement Code_(IUIAutomationElement from, IUIAutomationCondition known, bool wide)
        {
            IUIAutomationElement e = from.FindFirst(TreeScope.TreeScope_Descendants, known); if (e != null || !wide) return e; IUIAutomationElementArray l = from.FindAll(TreeScope.TreeScope_Descendants, ui.CreatePropertyCondition(30003, 50004)); for (int i = 0; i < Math.Min(l.Length, 40); i++) { e = l.GetElement(i); IUIAutomationValuePattern v = e.GetCurrentPattern(Value_) as IUIAutomationValuePattern; if (v != null && e.CurrentIsPassword == 0 && Kit_.Code(e.CurrentName, v.CurrentValue)) return e; } return null;
        }
        static bool Same_(string a, string b) { return string.Equals((a ?? "").Trim().TrimStart('#'), b.TrimStart('#'), StringComparison.OrdinalIgnoreCase); }
        /// A field that is always there: the code goes into it, written the way this program writes it.
        string Typed(Spot m, string hex) { string end = Try<string>(delegate { Begin(); IUIAutomationElement e = (IUIAutomationElement)m.Thing; IUIAutomationValuePattern v = e.GetCurrentPattern(Value_) as IUIAutomationValuePattern; if (v == null) return "o campo da cor não aceita texto"; string code = (v.CurrentValue ?? "#").StartsWith("#") ? hex : hex.Substring(1); e.SetFocus(); Thread.Sleep(60); Down(new int[] { 17, 65 }); Thread.Sleep(40); if (Letters(code, 8, 5)) { Down(new int[] { 13 }); Thread.Sleep(120); } if (!Same_(v.CurrentValue, hex)) { v.SetValue(code); Down(new int[] { 13 }); Thread.Sleep(120); } return Same_(v.CurrentValue, hex) ? "" : "o programa não aceitou o código da cor"; }, 5000); return end == "" ? null : end ?? "o programa não respondeu ao escolher a cor"; }
        /// Only the colors it offers: the closest one becomes the color of this layer, in the plan too, so that what is checked is what was painted.
        string Picked(Coat c, Sight w)
        {
            List<KeyValuePair<Spot, Color>> l = Kit_.Palette(w); if (l.Count == 0) return "este programa não deixa escolher a cor"; KeyValuePair<Spot, Color> to = Kit_.Closest(l, c.Ink); string hex = new Coat { Ink = to.Value }.Hex; if (dyed != hex) { Spot p = to.Key; int x = p.X + p.W / 2, y = p.Y + p.H / 2; if (!Shows(x, y, w)) return Lang.T("Tem outra janela na frente."); At was; GetCursorPos(out was); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); Glide(x, y); Thread.Sleep(20); if (!Send(new Input[] { down })) return Refused; Thread.Sleep(30); Free(new Input[] { up }); Thread.Sleep(120); SetCursorPos(was.X, was.Y); dyed = hex; } c.Ink = to.Value; return null;
        }
        string Dye(Coat coat, Sight w)
        {
            string hex = coat.Hex; if (dyed == hex) return null; Spot m = Window_(w); if (m == null) { m = Kit_.Field(w); if (m == null || m.Thing == null) return Picked(coat, w); string no = Typed(m, hex); if (no != null) return no; dyed = hex; return null; } if (m.Thing == null) return "este programa não deixa escolher a cor"; string end = Try<string>(delegate
            {
                Begin(); IUIAutomationInvokePattern go = ((IUIAutomationElement)m.Thing).GetCurrentPattern(Invoke_) as IUIAutomationInvokePattern; if (go == null) return "o botão de cores não abriu"; System.Diagnostics.Stopwatch opens_ = System.Diagnostics.Stopwatch.StartNew(); go.Invoke(); long came_ = opens_.ElapsedMilliseconds; IUIAutomationElement box = null; IUIAutomationCondition code = ui.CreatePropertyCondition(Known, "HexTextBox");
                for (int i = 0; i < 80 && box == null && !Halt(); i++) { Thread.Sleep(25); if (Classic_() != IntPtr.Zero) break; try { IUIAutomationElement f = ui.GetFocusedElement(); for (int up = 0; up < 4 && f != null && box == null; up++) { f = ui.RawViewWalker.GetParentElement(f); if (f == null || f.CurrentControlType == 50032) break; box = Code_(f, code, i % 12 == 11); } } catch (COMException) { } }
                long seen_ = opens_.ElapsedMilliseconds; if (box == null && Classic_(coat.Ink)) { Clocked("janela de cores: pedir " + came_ + ", aparecer " + (seen_ - came_) + ", escrever e fechar " + (opens_.ElapsedMilliseconds - seen_)); dyed = hex; return ""; } /* the color window that Windows itself lends to the programs, as in the Paint of Windows 10 */ if (box == null) { Down(new int[] { 27 }); return "a janela de cores não mostrou onde escrever o código da cor"; } bool right = false; for (int i = 0; i < 2 && !right; i++) { box.SetFocus(); Thread.Sleep(30); Down(new int[] { 17, 65 }); Thread.Sleep(20); if (!Letters(hex, 8, 5)) break; IUIAutomationValuePattern v = box.GetCurrentPattern(Value_) as IUIAutomationValuePattern; for (int j = 0; j < 8 && !right && v != null; j++) { Thread.Sleep(15); right = Same_(v.CurrentValue, hex); } }
                if (!right) try { IUIAutomationValuePattern v = box.GetCurrentPattern(Value_) as IUIAutomationValuePattern; if (v != null) { v.SetValue(hex); Thread.Sleep(120); right = Same_(v.CurrentValue, hex); box.SetFocus(); } } catch (COMException) { } /* the keys did not get there: the box takes the text directly */ if (!right) { Down(new int[] { 27 }); return "o programa não aceitou o código da cor"; } Down(new int[] { 13 }); for (int i = 0; i < 48; i++) { Thread.Sleep(25); string id; try { IUIAutomationElement f = ui.GetFocusedElement(); id = f == null ? "" : f.CurrentAutomationId ?? ""; } catch (COMException) { id = ""; } if (id != "HexTextBox" && id != "ColorSpectrum") { Thread.Sleep(80); return ""; } /* the first line is looked at, and goes again if the color was not there yet */ if (i == 16) Down(new int[] { 13 }); } Down(new int[] { 27 }); return "a janela de cores não fechou";
            }, 9000); if (end != "") return end ?? "o programa não respondeu ao escolher a cor"; dyed = hex; return null;
        }
        /// The color window of Windows itself, when it is the one in front: it has no code, but a box for each of red, green and blue, always with these numbers.
        IntPtr Classic_() { IntPtr h = GetForegroundWindow(); StringBuilder name = new StringBuilder(16); return h != IntPtr.Zero && ClassOf(h, name, 16) > 0 && name.ToString() == "#32770" && Item_(h, 706) != IntPtr.Zero && Item_(h, 707) != IntPtr.Zero && Item_(h, 708) != IntPtr.Zero ? h : IntPtr.Zero; }
        [DllImport("user32", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)] static extern int ClassOf(IntPtr h, StringBuilder s, int most); [DllImport("user32", EntryPoint = "GetDlgItem")] static extern IntPtr Item_(IntPtr h, int id); [DllImport("user32", EntryPoint = "PostMessageW")] static extern bool Post_(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)] static extern IntPtr Tell_(IntPtr h, uint m, IntPtr w, StringBuilder l, uint how, uint ms, out IntPtr got);
        static string Read_(IntPtr box) { IntPtr got; StringBuilder b = new StringBuilder(16); return Tell_(box, 0x0D, new IntPtr(16), b, 2, 800, out got) == IntPtr.Zero ? null : b.ToString(); }
        bool wary; /* the last color did not reach the sheet: the next time goes slowly */
        /// Straight to the boxes: asking the accessibility of Windows for each one took two seconds for every color.
        bool Classic_(Color c)
        {
            IntPtr d = Classic_(), got; if (d == IntPtr.Zero) return false; int slow = wary ? 120 : 0; Thread.Sleep(slow); string had = Read_(Item_(d, 706)) + "," + Read_(Item_(d, 707)) + "," + Read_(Item_(d, 708)); string[] to = new string[] { c.R.ToString(), c.G.ToString(), c.B.ToString() }; bool right = false; for (int turn = 0; turn < 3 && !right; turn++)
            {
                for (int i = 0; i < 3; i++) { IntPtr box = Item_(d, 706 + i); foreach (string x in new string[] { to[i] == "0" ? "1" : "0", to[i] }) { Tell_(box, 0x0C, IntPtr.Zero, new StringBuilder(x), 2, 800, out got); Thread.Sleep(slow / 4); } } /* another number first: the window only takes what it sees changing */
                Thread.Sleep(10 + slow); right = Read_(Item_(d, 706)) == to[0] && Read_(Item_(d, 707)) == to[1] && Read_(Item_(d, 708)) == to[2];
            }
            Clocked("cor " + had + " para " + string.Join(",", to) + (right ? "" : ", não ficou") + (wary ? ", devagar" : "")); wary = false; if (!right) return false;
            if (!Post_(d, 0x111, new IntPtr(1), Item_(d, 1))) return false; for (int i = 0; i < 100; i++) { Thread.Sleep(12); if (Classic_() == IntPtr.Zero) return true; } return false;
        }
        /// The Paint of Windows 10 shows four sizes and no ruler, but the plus and minus of the number pad make the brush one dot wider or thinner. Down to the thinnest first, because it never says how wide it is.
        const int Fat = 50; // it does not go beyond this, and says nothing
        /// The same lines with the brush that program has: each one again a little to every side, until together they are as thick as they were planned.
        internal static List<int[]> Fatter(List<int[]> lines, int by)
        {
            List<int[]> o = new List<int[]>(); foreach (int[] l in lines) for (int y = -1; y < 2; y++) for (int x = -1; x < 2; x++) { if (x == 0 && y == 0 || by < 5 && x != 0 && y != 0) continue; double far = x != 0 && y != 0 ? by * .7071 : by; int[] n = new int[l.Length]; for (int i = 0; i + 1 < l.Length; i += 2) { n[i] = l[i] + (int)Math.Round(x * far); n[i + 1] = l[i + 1] + (int)Math.Round(y * far); } o.Add(n); } return o;
        }
        void Keyed_(int px, Sight w)
        {
            if (!Regex.IsMatch(w.App ?? "", "^mspaint", RegexOptions.IgnoreCase) || !Front(w.Window)) return; int to = Math.Max(1, Math.Min(px, Fat)); if (wide < 1) { for (int i = 0; i < 90; i++) { if (Halt()) return; Down(new int[] { 17, 109 }); Thread.Sleep(4); } wide = 1; Thread.Sleep(120); } while (wide != to && !Halt()) { bool more = wide < to; Down(new int[] { 17, more ? 107 : 109 }); wide += more ? 1 : -1; Thread.Sleep(6); } Thread.Sleep(40);
        }
        void Thick(int px, Sight w)
        {
            if (wide == px) return; Spot s = Kit_.Width(w); if (s == null || s.Thing == null) { Keyed_(px, w); return; } string ok = Try<string>(delegate { IUIAutomationRangeValuePattern r = ((IUIAutomationElement)s.Thing).GetCurrentPattern(Range_) as IUIAutomationRangeValuePattern; if (r == null) { IUIAutomationValuePattern v = ((IUIAutomationElement)s.Thing).GetCurrentPattern(Value_) as IUIAutomationValuePattern; if (v == null || v.CurrentIsReadOnly != 0) return null; v.SetValue(px.ToString()); return "sim"; } r.SetValue(Math.Max(r.CurrentMinimum, Math.Min(r.CurrentMaximum, px))); return "sim"; }, 1500); if (ok != null) wide = px;
        }
        /// One color, with all its lines. It looks at the longest one at the end: is the color really there?
        string Coat_(Step s, Sight w)
        {
            if (s.Coat.Pours != null) return Pour_(s, w); System.Diagnostics.Stopwatch watch_ = System.Diagnostics.Stopwatch.StartNew(); Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); long front_ = watch_.ElapsedMilliseconds; bool fresh_ = dyed != s.Coat.Hex; if (!Brushes_(s, w)) return Lang.T("Não consegui voltar para o pincel."); string bad = Dye(s.Coat, w); if (bad != null) return bad; long dye_ = watch_.ElapsedMilliseconds; double k = s.Room.Width / (double)s.Plan.Wide; double swell_; if (!swells.TryGetValue(s.Coat.Width, out swell_)) swell_ = 0; int px_ = Math.Max(1, (int)Math.Round(s.Coat.Width * k / s.Zoom / (swell_ > 0 ? swell_ : 1))); Thick(px_, w); List<int[]> all_ = px_ > Fat && wide == Fat && Kit_.Width(w) == null ? Fatter(s.Coat.Lines, (int)Math.Ceiling((px_ - Fat) / 2.0 * s.Zoom / k)) : s.Coat.Lines; bool gauge_ = s.Coat.Width >= 12 && swell_ == 0 && all_.Count > 0; if (gauge_ && all_.Count > 2) { all_ = new List<int[]>(all_); int[] mid_ = all_[all_.Count / 2]; all_.RemoveAt(all_.Count / 2); int in_ = s.Coat.Width / 5; if (mid_.Length == 4 && mid_[1] == mid_[3] && Math.Abs(mid_[2] - mid_[0]) > in_ * 6) { int way_ = Math.Sign(mid_[2] - mid_[0]); mid_ = new int[] { mid_[0] + in_ * way_, mid_[1], mid_[2] - in_ * way_, mid_[3] }; } /* and it stops a little before each end, or a brush too thick would go past them */ all_.Insert(0, mid_); } /* the first one shows how thick this brush really is, and the middle one has room for that */ if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); At was; GetCursorPos(out was); long thick_ = watch_.ElapsedMilliseconds; int[] big = null; int n = 0; timeBeginPeriod(1); try
            {
                int tested = fresh_ ? 0 : -1; /* the line that proves the color; one that is already on the sheet needs no proof */ for (int at = 0, late = 0; at < all_.Count; at++)
                {
                    int[] l = all_[at]; if (Halt()) return null; if (Taken()) { Yield(); if (Halt()) return null; if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); } bool cut_ = false; int x0 = s.Room.X + (int)(l[0] * k), y0 = s.Room.Y + (int)(l[1] * k); if (n++ % 12 == 0 && (!Shows(x0, y0, w) || Root(GetForegroundWindow()) != Root(w.Window))) return Lang.T("Tem outra janela na frente."); if (big == null || Math.Abs(l[2] - l[0]) > Math.Abs(big[2] - big[0])) big = l;
                    Glide(x0, y0); Thread.Sleep(3); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); if (!Send(new Input[] { down })) return Refused; try { for (int p = 2; p + 1 < l.Length && !cut_; p += 2) { int x1 = s.Room.X + (int)(l[p] * k), y1 = s.Room.Y + (int)(l[p + 1] * k), steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((double)(x1 - x0) * (x1 - x0) + (double)(y1 - y0) * (y1 - y0)) / 24)); for (int i = 1; i <= steps && !cut_; i++) { if (i % 4 == 0) { if (Halt()) return null; if (Taken()) { cut_ = true; break; } } Glide(x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps); Thread.Sleep(1); } x0 = x1; y0 = y1; } Thread.Sleep(3); } finally { Free(new Input[] { up }); } Thread.Sleep(3); if (gauge_ && !cut_) { gauge_ = false; double real_ = Swell_(l, s, k); if (real_ > 0) { swells[s.Coat.Width] = real_; Clocked("pincel " + s.Coat.Width + " saiu " + real_.ToString("0.00") + " do pedido"); if (real_ > 1) { Thick(Math.Max(1, (int)Math.Round(s.Coat.Width * k / s.Zoom / real_)), w); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); } } } if (cut_) { at--; continue; } /* the pen was already lifted: this line goes again when the person lets go */ if (at == tested && s.Coat.Width > 2) { bool on_ = false; for (int j = 0; j < 9 && !on_; j++) { Thread.Sleep(12); on_ = Inked(l, s, k); } if (!on_) { if (++late > 4) { if (tested + 1 >= Math.Min(all_.Count, 4)) { dyed = null; wide = 0; wary = true; return Sketch.Blank; } tested++; late = 3; /* this one may be beyond the edge of the sheet: the next one tells */ } else { Thread.Sleep(150); at--; } } } // the program may still have the color of before: the first line goes again until it is right
                }
            }
            finally { timeEndPeriod(1); SetCursorPos(was.X, was.Y); }
            long lines_ = watch_.ElapsedMilliseconds; bool sure_ = big == null || s.Coat.Width <= 2; for (int j = 0; j < 14 && !sure_; j++) { Thread.Sleep(12); sure_ = Inked(big, s, k); } if (!sure_ && (!fresh_ || all_.Exists(delegate(int[] o) { return Inked(o, s, k); }))) sure_ = true; if (!sure_) { dyed = null; wide = 0; wary = true; return Sketch.Blank; } s.Plan.Took(s.Coat, fresh_ ? (dye_ - front_) / 1000.0 : -1, (watch_.ElapsedMilliseconds - dye_) / 1000.0); Clocked("camada " + s.Coat.Hex + " largura " + s.Coat.Width + " riscos " + s.Coat.Lines.Count + "\tfrente " + front_ + "\tcor " + (dye_ - front_) + "\tpincel " + (thick_ - dye_) + "\triscar " + (lines_ - thick_) + "\tconferir " + (watch_.ElapsedMilliseconds - lines_));
            if (!s.Last) return null; Thread.Sleep(200); List<Coat> more = null; using (Bitmap b = Grab(s.Room)) if (b != null) more = s.Plan.Again(b); if (more != null) foreach (Coat c in more) { if (Halt()) return null; string no = Coat_(new Step("pintar", "", s.Text) { Coat = c, Plan = s.Plan, Room = s.Room, Zoom = s.Zoom }, w); if (no != null) break; } /* only where it came out wrong, and once */ Thread.Sleep(more == null || more.Count == 0 ? 0 : 200); using (Bitmap b = Grab(s.Room)) { if (b == null) return null; double same = s.Plan.Alike(b); Clocked("fim, " + (same * 100).ToString("0") + "% no lugar"); if (!string.IsNullOrEmpty(clocked) && same < .85) try { b.Save(clocked + ".tela.png"); using (Bitmap o = s.Plan.Show()) o.Save(clocked + ".plano.png"); } catch (System.Runtime.InteropServices.ExternalException) { } return same < .85 ? Lang.T("O desenho saiu diferente do que eu planejei: só ") + (same * 100).ToString("0") + Lang.T("% das cores estão no lugar.") : null; }
        }

        // ---- the bucket
        Easel dry; /* the plan in which the bucket is not used any more: the program has none, or it was not sure */ static Spot Bucket(Sight s) { return s.Spots.Find(delegate(Spot p) { return Kit_.Button(p) && p.Thing != null && Regex.IsMatch(Kit_.Name(p), Kit_.Fill); }); }
        /// Chooses a tool and only says yes when the program shows that it is the one chosen: a line made with the bucket in the hand would be a disaster.
        readonly HashSet<string> pressed = new HashSet<string>();
        bool Tool_(Spot t, Spot not)
        {
            if (t == null || t.Thing == null) return false; bool hand_ = pressed.Contains(t.Name ?? ""); /* one that only answered to the mouse is not asked in another way again */ for (int n = 0; n < 3; n++)
            {
                int turn = hand_ ? (n + 2) % 3 : n; if (n > 0 || !Held_(t) || Held_(not)) { if (turn < 2) Pick_(t); else Press_(t); } for (int i = 0; i < 12; i++) { if (Held_(t) && !Held_(not)) { Clocked("ferramenta " + t.Name + ", jeito " + turn); if (turn == 2) pressed.Add(t.Name ?? ""); return true; } if (Halt()) return false; Thread.Sleep(40); }
            }
            Clocked("ferramenta " + t.Name + " não veio: ela " + Held_(t) + ", a outra " + Held_(not)); return false;
        }
        /// Paint of Windows 11 goes on showing the brush as the chosen one while the bucket is in the hand: one tool is only believed when the other one was let go.
        bool Held_(Spot t)
        {
            if (t == null || t.Thing == null) return false; return Try<string>(delegate { IUIAutomationElement e = (IUIAutomationElement)t.Thing; IUIAutomationSelectionItemPattern p = e.GetCurrentPattern(Select_) as IUIAutomationSelectionItemPattern; if (p != null) return p.CurrentIsSelected != 0 ? "sim" : null; IUIAutomationTogglePattern g = e.GetCurrentPattern(Toggle_) as IUIAutomationTogglePattern; return g != null && g.CurrentToggleState == ToggleState.ToggleState_On ? "sim" : null; }, 1500) == "sim";
        }
        void Pick_(Spot t)
        {
            Try<string>(delegate { IUIAutomationElement e = (IUIAutomationElement)t.Thing; IUIAutomationSelectionItemPattern s = e.GetCurrentPattern(Select_) as IUIAutomationSelectionItemPattern; IUIAutomationTogglePattern o = e.GetCurrentPattern(Toggle_) as IUIAutomationTogglePattern; if (s != null) s.Select(); else if (o != null) o.Toggle(); return "sim"; }, 2500);
        }
        /// With the mouse, on the upper part: the lower one of such a button opens the list of brushes.
        void Press_(Spot t)
        {
            int x = t.X + t.W / 2, y = t.Y + Math.Max(4, t.H / 4); Glide(x, y); Thread.Sleep(40); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); if (!Send(new Input[] { down })) return; Thread.Sleep(30); Free(new Input[] { up }); Thread.Sleep(120);
        }
        Easel begun; /* the plan whose first coat already looked at what is in the hand */
        /// Somebody left the bucket chosen: each line would fill the sheet.
        bool Brushes_(Step s, Sight w) { if (begun == s.Plan) return true; Spot bucket = Bucket(w), hand = Brush(w); if (bucket != null && hand != null && hand.Thing != null && Held_(bucket) && !Tool_(hand, bucket)) return false; begun = s.Plan; return true; }
        /// The person took the mouse: it is theirs until they let go of it, even in the middle of a line.
        internal Func<bool> Taken = delegate { return false; };
        /// The bucket in every closed place of this color. It is proved in a photo of the screen before, checked in another one after, and undone if it went out; whatever is not sure is done with the brush.
        string Pour_(Step s, Sight w)
        {
            Func<string> brush = delegate { foreach (Coat c in s.Coat.Else) { if (Halt()) return null; string no = Coat_(new Step("pintar", "", s.Text) { Coat = c, Plan = s.Plan, Room = s.Room, Zoom = s.Zoom }, w); if (no != null) return no; } return null; };
            if (dry == s.Plan) return brush(); System.Diagnostics.Stopwatch watch_ = System.Diagnostics.Stopwatch.StartNew(); Spot bucket = Bucket(w), hand = Brush(w); if (bucket == null || hand == null || hand.Thing == null || s.Zoom < .5) { dry = s.Plan; return brush(); } Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); long tint_ = watch_.ElapsedMilliseconds; string bad = Dye(s.Coat, w); if (bad != null) return bad; tint_ = watch_.ElapsedMilliseconds; if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente.");
            const int rim = 14; double k = s.Room.Width / (double)s.Plan.Wide; Rectangle area = s.Room; area.Inflate(rim, rim); area.Intersect(new Rectangle(w.Left, w.Top, w.Width, w.Height)); int left = s.Room.X - area.X, top = s.Room.Y - area.Y; At was; GetCursorPos(out was); SetCursorPos(area.X, Math.Max(0, area.Y - 6)); Thread.Sleep(60); using (Bitmap before = Grab(area))
            {
                if (before == null || !s.Coat.Pours.TrueForAll(delegate(Pour p) { return s.Plan.Closed(p, before, k, left, top); })) { SetCursorPos(was.X, was.Y); return brush(); } int n = 0; string stop = null; if (!Tool_(hand, null)) { dry = s.Plan; SetCursorPos(was.X, was.Y); return brush(); } /* a program that does not show which tool is chosen: it stays with the brush */ if (!Tool_(bucket, null)) { dry = s.Plan; if (!Tool_(hand, bucket)) return Lang.T("Não consegui voltar para o pincel."); return brush(); }
                foreach (Pour p in s.Coat.Pours) { if (Halt()) break; int x = s.Room.X + (int)(p.X * k), y = s.Room.Y + (int)(p.Y * k); if (!Shows(x, y, w) || Root(GetForegroundWindow()) != Root(w.Window)) { stop = Lang.T("Tem outra janela na frente."); break; } Glide(x, y); Thread.Sleep(12); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); if (!Send(new Input[] { down })) { stop = Refused; break; } Thread.Sleep(12); Free(new Input[] { up }); n++; Thread.Sleep(45); }
                bool back = false; for (int i = 0; i < 2 && !back; i++) back = Tool_(hand, bucket); SetCursorPos(area.X, Math.Max(0, area.Y - 6)); if (!back) { dry = s.Plan; return Lang.T("Não consegui voltar para o pincel."); } if (stop != null || Halt()) return stop; int how = 1; for (int i = 0; i < 4 && how == 1; i++) { Thread.Sleep(90); using (Bitmap after = Grab(area)) how = after == null ? 0 : s.Plan.Poured(s.Coat, before, after, k, left, top); } Clocked("balde " + s.Coat.Hex + " toques " + n + "\tdeu " + how + "\ttudo " + watch_.ElapsedMilliseconds); if (how == 0) { s.Plan.Took(s.Coat, -1, (watch_.ElapsedMilliseconds - tint_) / 1000.0); SetCursorPos(was.X, was.Y); return null; }
                dry = s.Plan; if (how == 2) { for (int i = 0; i < n; i++) { if (Root(GetForegroundWindow()) != Root(w.Window)) return Lang.T("Tem outra janela na frente."); Down(new int[] { 17, 90 }); Thread.Sleep(140); } } SetCursorPos(was.X, was.Y); return brush();
            }
        }
        readonly Dictionary<int, double> swells = new Dictionary<int, double>(); /* for each width of the plan, how many times thicker this program draws it */
        /// How many times thicker than asked a line came out. 1: as asked; 0: it could not be told, because of what is around it.
        static double Swell_(int[] l, Step s, double k)
        {
            if (l.Length != 4 || l[1] != l[3] || Math.Abs(l[2] - l[0]) < s.Coat.Width) return 0; double want = s.Coat.Width * k; int far = (int)(want * 1.5) + 2; for (int j = 0; j < 9 && !Inked(l, s, k); j++) Thread.Sleep(12); Thread.Sleep(20);
            using (Bitmap b = Grab(new Rectangle(s.Room.X + (int)((l[0] + l[2]) / 2 * k), s.Room.Y + (int)(l[1] * k) - far, 1, far * 2 + 1)))
            {
                if (b == null || b.Height < far * 2 + 1) return 0; Predicate<int> on = delegate(int y) { Color c = b.GetPixel(0, y); return Math.Abs(c.R - s.Coat.Ink.R) + Math.Abs(c.G - s.Coat.Ink.G) + Math.Abs(c.B - s.Coat.Ink.B) <= 60; };
                if (!on(far)) return 0; int up = far, low = far; while (up > 0 && on(up - 1)) up--; while (low < far * 2 && on(low + 1)) low++; return Told_((low - up + 1) / want);
            }
        }
        internal static double Told_(double times) { return times < .8 || times > 1.7 ? 0 : times < 1.06 ? 1 : times; }
        /// Is the color of this layer in the middle of the line? Yes when the screen cannot be photographed.
        static bool Inked(int[] l, Step s, double k) { using (Bitmap b = Grab(new Rectangle(s.Room.X + (int)((l[0] + l[2]) / 2 * k) - 1, s.Room.Y + (int)((l[1] + l[3]) / 2 * k) - 1, 3, 3))) { if (b == null) return true; Color c = b.GetPixel(1, 1); return Math.Abs(c.R - s.Coat.Ink.R) + Math.Abs(c.G - s.Coat.Ink.G) + Math.Abs(c.B - s.Coat.Ink.B) <= 24; } }

        // ---- the screen that went to sleep
        [DllImport("kernel32")] static extern uint SetThreadExecutionState(uint how); [DllImport("user32")] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access); [DllImport("user32")] static extern bool CloseDesktop(IntPtr h);
        /// Locked: nobody but the user can open it, and what is behind cannot be seen.
        internal static Func<bool> Locked = delegate { IntPtr h = OpenInputDesktop(0, false, 1); if (h == IntPtr.Zero) return true; CloseDesktop(h); int me; using (Process p = Process.GetCurrentProcess()) me = p.SessionId; foreach (Process p in Process.GetProcessesByName("LogonUI")) using (p) try { if (p.SessionId == me) return true; } catch (InvalidOperationException) { } return false; };
        /// With the screen off, Windows stops drawing the windows and whoever looks sees them as they were minutes ago. A nudge turns it on, and it stays on while this thread works.
        /// Windows said that it is off, however recent the last touch was; or nobody touched anything for long enough for it to be about to.
        internal static bool Dozed(bool dark, double idle) { return dark || idle >= 55; }
        static void Wake()
        {
            SetThreadExecutionState(0x80000003); int lit = Lit_(); if (!Dozed(lit == 0 || lit < 0 && Eyes.Dark, Sensors.IdleSeconds())) return;
            for (int i = 0; i < 4; i++) { int far = i == 0 ? 1 : 12; foreach (int way in new int[] { far, -far }) { Input a = new Input(); a.MouseFlags = 1; a.X = way; Send(new Input[] { a }); Thread.Sleep(30); } Thread.Sleep(i == 0 ? 1800 : 900); if (Lit_() != 0) return; } /* one nudge is not always enough */
        }
        delegate uint Lamp_(IntPtr context, uint type, IntPtr setting); [StructLayout(LayoutKind.Sequential)] struct Ear_ { public Lamp_ Told; public IntPtr Context; } [DllImport("powrprof")] static extern uint PowerSettingRegisterNotification(ref Guid what, uint flags, ref Ear_ to, out IntPtr h); [DllImport("powrprof")] static extern uint PowerSettingUnregisterNotification(IntPtr h);
        /// Asked now, and not remembered: 0 off, 1 on, 2 dimmed, -1 when Windows does not say. It tells the present state to whoever registers.
        static int Lit_()
        {
            int lit = -1; ManualResetEvent said = new ManualResetEvent(false); Ear_ e = new Ear_(); e.Told = delegate(IntPtr c, uint t, IntPtr p) { if (p != IntPtr.Zero && Marshal.ReadInt32(p, 16) == 4) { lit = Marshal.ReadInt32(p, 20); said.Set(); } return 0; }; Guid g = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); IntPtr h;
            try { if (PowerSettingRegisterNotification(ref g, 2, ref e, out h) != 0) return -1; } catch (EntryPointNotFoundException) { return -1; } said.WaitOne(400); PowerSettingUnregisterNotification(h); GC.KeepAlive(e.Told); return lit;
        }
    }
}
