using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BoxBox
{
    /// What the right button opens, on the clock icon and on the taskbar readout: how the computer is now, and what people change most
    /// often one click away. Drawn by hand so that the tray process never loads the window toolkit.
    public sealed class QuickMenu : System.Windows.Forms.Form
    {
        /// Something that can be clicked. Glyph null = no icon; Page = opens a list inside the menu.
        public sealed class Item { public string Note, Id, Name, State, Glyph; public bool On, Tile, Check, Enabled = true, More; public Action Do; public string Page; public string[] Colors; public string Short; internal Rectangle At; internal int Kind; internal string Group; }
        enum Sort { Row, Rule, Back, Head, Seg, Dot, Call, Way, Pick }
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr w, int a, ref int v, int size); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr w); [DllImport("user32")] static extern bool SystemParametersInfo(int a, int n, out bool v, int w);
        const int Wide = 360, Pad = 16; readonly Func<Config> config; readonly Func<Stats> stats; readonly Func<string, List<Item>> build; string page = "main"; List<Item> items = new List<Item>(); int hot = -1; bool light, keyed, still; float k = 1; Config c; Stats s; readonly Timer live = new Timer(), glide = new Timer();
        readonly Dictionary<string, float> seen = new Dictionary<string, float>(); readonly Dictionary<string, string> asked = new Dictionary<string, string>(); DateTime askedAt; int rest, rise;
        public QuickMenu(Func<Config> cfg, Func<Stats> st, Func<string, List<Item>> make)
        {
            config = cfg; stats = st; build = make; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; KeyPreview = true; Text = Lang.T("Box Box, ações rápidas"); AutoScaleMode = AutoScaleMode.None; live.Interval = 1000; live.Tick += delegate { Fill(page, false); }; glide.Interval = 15; glide.Tick += delegate { Glide(); };
        }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }
        static bool Day { get { using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return r != null && r.GetValue("AppsUseLightTheme") is int && (int)r.GetValue("AppsUseLightTheme") == 1; } }
        /// At the cursor, growing away from the nearest border of the screen.
        public void Pop(Point at)
        {
            bool moves; still = !SystemParametersInfo(0x1042, 0, out moves, 0) || !moves; seen.Clear(); asked.Clear();
            light = Day; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f; keyed = false; hot = -1; IntPtr h = Handle; int round = 2, dark = light ? 0 : 1; DwmSetWindowAttribute(h, 33, ref round, 4); DwmSetWindowAttribute(h, 20, ref dark, 4); Fill("main", true); Rectangle work = Screen.FromPoint(at).WorkingArea; int gap = (int)(10 * k); bool above = at.Y > work.Top + work.Height / 2; Location = new Point(Math.Max(work.Left + gap, Math.Min(work.Right - Width - gap, at.X - Width / 2)), above ? Math.Min(at.Y, work.Bottom) - Height - gap : Math.Max(at.Y, work.Top) + gap); if (Top < work.Top + gap) Top = work.Top + gap; rest = Top; rise = still ? 0 : (int)((above ? 14 : -14) * k); Opacity = still ? 1 : 0; Top = rest + rise; Show(); SetForegroundWindow(h); Activate(); live.Start(); if (!still) glide.Start();
        }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Leave_(); }
        void Leave_() { live.Stop(); glide.Stop(); Hide(); }
        /// One picture of the movement: the menu arriving, and what was chosen sliding to its new place. It stops as soon as everything is there.
        void Glide()
        {
            bool more = false; if (Opacity < 1 || rise != 0) { Opacity = Math.Min(1, Opacity + .16); rise = (int)(rise * .7f); if (Opacity >= 1) rise = 0; Top = rest + rise; more = Opacity < 1; } foreach (Item i in items) { string id; float to; if (!Goal(i, out id, out to)) continue; float at; if (!seen.TryGetValue(id, out at)) { seen[id] = to; continue; } float next = at + (to - at) * .3f; if (Math.Abs(to - next) < (i.Kind == (int)Sort.Seg ? .6f : .02f)) next = to; else more = true; seen[id] = next; } Invalidate(); if (!more) glide.Stop();
        }
        /// What moves: the place of the chosen block of each group, and how lit each switch is.
        static bool Goal(Item i, out string id, out float to) { id = null; to = 0; if (i.Kind == (int)Sort.Seg && i.Check) { id = "seg" + i.Group; to = i.At.X; return true; } if (i.Kind == (int)Sort.Dot) { id = "dot" + i.Name; to = i.On ? 1 : 0; return true; } return false; }
        float Seen(Item i) { string id; float to, at; return !Goal(i, out id, out to) ? 0 : seen.TryGetValue(id, out at) ? at : to; }
        void Fill(string to, bool place)
        {
            c = config(); s = stats() ?? new Stats(); bool moved = page != to; page = to; items = Arrange(build(to)); if (moved) hot = keyed ? 0 : -1; int high = Lay(); if (place || moved) { int foot = rest + Height; Size = new Size((int)(Wide * k), high); if (!place) Top = rest = Math.Max(Screen.FromControl(this).WorkingArea.Top + 8, foot - high); }
            if (still || place) foreach (Item i in items) { string id; float goal; if (Goal(i, out id, out goal)) seen[id] = goal; } else if (Visible) glide.Start(); Invalidate();
        }
        /// The same choices the phone gets, in the shape of a menu: what is changed most stays open, one touch away, with a line that says what each choice does before it is made.
        List<Item> Arrange(List<Item> raw)
        {
            List<Item> l = new List<Item>(), dots = new List<Item>(), ways = new List<Item>(), end = new List<Item>(); Func<Sort, string, Item> make = delegate(Sort kind, string name) { Item i = new Item(); i.Kind = (int)kind; i.Name = name; l.Add(i); return i; };
            if (page != "main") { foreach (Item i in raw) { i.Kind = (int)(i.Glyph == "-" ? Sort.Rule : i.Page == "main" ? Sort.Back : i.Glyph != null ? Sort.Row : Sort.Pick); l.Add(i); } return l; }
            foreach (Item i in raw)
            {
                if (i.Tile && (i.Page == "power" || i.Page == "fans" || i.Page == "overlay")) { Item head = make(Sort.Head, i.Name); head.Group = i.Page; if ((DateTime.UtcNow - askedAt).TotalSeconds > 3) asked.Clear(); string mine; asked.TryGetValue(i.Page, out mine); foreach (Item o in build(i.Page)) { if (o.Glyph == "-" || o.Page == "main") continue; o.Kind = (int)Sort.Seg; o.Group = i.Page; if (mine != null) o.Check = o.Name == mine; if (o.Check) head.State = o.Note; l.Add(o); } }
                else if (i.Tile) { i.Kind = (int)Sort.Dot; dots.Add(i); } else if (i.Glyph == "-") continue; else if (i.Glyph == "\uE99A") { i.Kind = (int)Sort.Call; end.Insert(0, i); } else if (i.Glyph == "\uE7E8") { i.Kind = (int)Sort.Row; end.Add(i); } else { i.Kind = (int)Sort.Way; ways.Add(i); }
            }
            l.AddRange(dots); int call = end.Count > 0 && end[0].Kind == (int)Sort.Call ? 1 : 0; if (call == 1) l.Add(end[0]); l.AddRange(ways); make(Sort.Rule, null); l.AddRange(end.GetRange(call, end.Count - call)); return l;
        }
        static Color Of(uint v) { return Color.FromArgb((int)(0xFF000000 | v)); }
        /// Places everything and answers how tall the menu is, in real pixels.
        int Lay()
        {
            float y = page == "main" ? 126 : 10, inner = Wide - 2 * Pad; for (int n = 0; n < items.Count; )
            {
                Item i = items[n]; Sort kind = (Sort)i.Kind; int run = 1; while (n + run < items.Count && items[n + run].Kind == i.Kind && items[n + run].Group == i.Group) run++;
                if (kind == Sort.Rule) { i.At = Px(Pad, y + 7, inner, 1); y += 15; n++; continue; } if (kind == Sort.Head) { i.At = Px(Pad, y, inner, 22); y += 25; n++; continue; }
                if (kind == Sort.Seg) { int extra = items[n + run - 1].Glyph != null ? 1 : 0, many = run - extra; float room = inner - extra * 40, each = (room - 6) / Math.Max(1, many); for (int j = 0; j < many; j++) items[n + j].At = Px(Pad + 3 + j * each, y + 3, each, 30); if (extra == 1) items[n + run - 1].At = Px(Wide - Pad - 34, y, 34, 36); y += 50; n += run; continue; }
                if (kind == Sort.Dot || kind == Sort.Way) { int most = kind == Sort.Dot ? 4 : 6, wide = Math.Min(run, most); if (kind == Sort.Dot && run > 4) wide = run == 6 ? 3 : run == 5 ? 5 : 4; float each = inner / wide, tall = kind == Sort.Dot ? 84 : 56; for (int j = 0; j < run; j++) items[n + j].At = Px(Pad + j % wide * each + 2, y + j / wide * tall, each - 4, tall - 4); y += (run + wide - 1) / wide * tall + 4; n += run; continue; }
                if (kind == Sort.Pick && i.Note == null) { float half = (inner - 6) / 2; for (int j = 0; j < run; j++) items[n + j].At = Px(Pad + j % 2 * (half + 6), y + j / 2 * 44, half, 38); y += (run + 1) / 2 * 44; n += run; continue; }
                int high = kind == Sort.Call ? 42 : kind == Sort.Back ? 38 : i.Note != null ? 50 : 36; i.At = Px(Pad, y, inner, high); y += high + (kind == Sort.Call ? 10 : 2); n++;
            }
            return (int)((y + 10) * k);
        }
        Rectangle Px(float x, float y, float w, float h) { return new Rectangle((int)(x * k), (int)(y * k), (int)(w * k), (int)(h * k)); }
        internal Bitmap Picture(string to, bool day, float scale) { light = day; k = scale; page = to; c = config(); s = stats(); seen.Clear(); items = Arrange(build(to)); int h = Lay(); Bitmap b = new Bitmap((int)(Wide * k), h); using (Graphics g = Graphics.FromImage(b)) using (GraphicsPath p = Strip.Round(new RectangleF(0, 0, b.Width, h), 9 * k)) { g.SetClip(p); Draw(g, b.Size); } return b; }
        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics, ClientSize); }
        static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        static void Fill_(Graphics g, RectangleF r, float round, Color what) { using (GraphicsPath p = Strip.Round(r, round)) using (SolidBrush b = new SolidBrush(what)) g.FillPath(b, p); }
        void Draw(Graphics g, Size size)
        {
            if (c == null) return; Skin skin = Palette.Get(c.Palette).For(!light); Color text = light ? Color.FromArgb(23, 24, 27) : Color.FromArgb(245, 245, 247), soft = light ? Color.FromArgb(91, 92, 102) : Color.FromArgb(171, 172, 182), fill = light ? Color.FromArgb(14, 0, 0, 0) : Color.FromArgb(17, 255, 255, 255), over = light ? Color.FromArgb(24, 0, 0, 0) : Color.FromArgb(32, 255, 255, 255), back = light ? Color.White : Of(skin.Card), pill = light ? Color.White : Color.FromArgb(66, 255, 255, 255), glow = Of(skin.Accent), onGlow = Of(Ui.Over(skin.Accent));
            g.Clear(back); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAlias; using (Font big = new Font(Strip.Strong, 16f * k, GraphicsUnit.Pixel)) using (Font mid = new Font(Strip.Strong, 13f * k, GraphicsUnit.Pixel)) using (Font plain = new Font(Strip.Face, 13.5f * k, GraphicsUnit.Pixel)) using (Font small = new Font(Strip.Face, 11.5f * k, GraphicsUnit.Pixel)) using (Font icon = new Font(Glyphs, 16f * k, GraphicsUnit.Pixel)) using (Font tick = new Font(Glyphs, 11f * k, GraphicsUnit.Pixel)) using (SolidBrush ink = new SolidBrush(text)) using (SolidBrush pale = new SolidBrush(soft)) using (StringFormat f = new StringFormat(StringFormat.GenericTypographic)) using (StringFormat center = new StringFormat(StringFormat.GenericTypographic)) using (StringFormat far = new StringFormat(StringFormat.GenericTypographic))
            {
                f.FormatFlags |= StringFormatFlags.NoWrap; f.Trimming = StringTrimming.EllipsisCharacter; center.Alignment = center.LineAlignment = StringAlignment.Center; center.FormatFlags |= StringFormatFlags.NoWrap; center.Trimming = StringTrimming.EllipsisCharacter; far.Alignment = StringAlignment.Far; far.LineAlignment = StringAlignment.Center; far.FormatFlags |= StringFormatFlags.NoWrap; far.Trimming = StringTrimming.EllipsisCharacter;
                /* As big as it fits: a long name gets smaller instead of losing its end. */
                Action<string, string, float, Brush, RectangleF> snug = delegate(string what, string face, float px, Brush b, RectangleF r) { for (; ; px -= .5f) using (Font t = new Font(face, px * k, GraphicsUnit.Pixel)) if (px <= 9.5f || g.MeasureString(what, t, 2000, f).Width <= r.Width - 4 * k) { g.DrawString(what, t, b, r, center); return; } };
                if (page == "main")
                {
                    bool game = s.Game != null, fps = game && s.Fps > 0; Mark.Paint(g, 16 * k, 16 * k, 42 * k, Mind.Glance(s), Form.Get(c.Shape), skin); g.DrawString(game ? s.Name : Lang.T("Nenhum jogo aberto"), big, ink, new RectangleF(70 * k, 17 * k, (fps ? 180 : 270) * k, 22 * k), f); g.DrawString(s.CpuHot || s.GpuHot ? Lang.T("Quente agora") : game ? Lang.T("Medindo a partida") : Lang.T("Tudo calmo por aqui"), small, pale, new RectangleF(70 * k, 39 * k, (fps ? 180 : 270) * k, 16 * k), f);
                    if (fps) using (Font huge = new Font(Strip.Strong, 25f * k, GraphicsUnit.Pixel)) { g.DrawString(s.Fps.ToString("0"), huge, ink, new RectangleF(250 * k, 14 * k, 94 * k, 30 * k), far); g.DrawString("FPS", small, pale, new RectangleF(250 * k, 41 * k, 94 * k, 14 * k), far); }
                    int side = 0; foreach (object[] m in new object[][] { new object[] { "CPU", (double)s.CpuTemp, skin.Cpu, s.CpuHot }, new object[] { Lang.T("Placa"), (double)s.GpuTemp, skin.Gpu, s.Near || s.GpuHot } })
                    {
                        float x = (Pad + side++ * 170) * k, w = 158 * k; double t = (double)m[1]; Color own = Of((bool)m[3] ? skin.Hot : (uint)m[2]); g.DrawString((string)m[0], small, pale, new RectangleF(x, 72 * k, 80 * k, 18 * k), f); g.DrawString(t > 0 ? t.ToString("0") + " °C" : Lang.T("Em repouso"), t > 0 ? mid : small, t > 0 ? ink : pale, new RectangleF(x + 60 * k, 70 * k, w - 60 * k, 18 * k), far);
                        int n = 20; float step = (w + 2 * k) / n; double lit = t <= 0 ? 0 : Math.Max(1, Math.Min(1, t / 100) * n); for (int i = 0; i < n; i++) Fill_(g, new RectangleF(x + i * step, 93 * k, step - 2 * k, 10 * k), 1.6f * k, i < Math.Round(lit) ? own : over);
                    }
                }
                Item told = hot >= 0 && hot < items.Count && items[hot].Kind == (int)Sort.Seg ? items[hot] : null; string drawn = null;
                for (int n = 0; n < items.Count; n++)
                {
                    Item i = items[n]; Sort kind = (Sort)i.Kind; RectangleF r = i.At; if (kind == Sort.Rule) { using (SolidBrush line = new SolidBrush(over)) g.FillRectangle(line, r); continue; } bool on = n == hot && i.Enabled; float round = 9; Color name_ = Color.FromArgb(i.Enabled ? 255 : 105, text), under_ = Color.FromArgb(i.Enabled ? 255 : 120, soft);
                    using (SolidBrush name = new SolidBrush(name_)) using (SolidBrush under = new SolidBrush(under_))
                    {
                        if (kind == Sort.Head) { float w = g.MeasureString(i.Name, mid, 400, f).Width; far.LineAlignment = StringAlignment.Near; g.DrawString(i.Name, mid, name, new RectangleF(r.X, r.Y, r.Width, r.Height), f); g.DrawString(told != null && told.Group == i.Group ? told.Note ?? told.Name : i.State, small, told != null && told.Group == i.Group ? name : under, new RectangleF(r.X + w + 12 * k, r.Y + 1.5f * k, r.Width - w - 12 * k, r.Height), far); far.LineAlignment = StringAlignment.Center; continue; }
                        if (kind == Sort.Seg)
                        {
                            if (i.Glyph != null) { round = 10; Fill_(g, r, 10 * k, on ? over : fill); g.DrawString(i.Glyph, icon, name, new RectangleF(r.X, r.Y + k, r.Width, r.Height), center); }
                            else
                            {
                                if (drawn != i.Group) { drawn = i.Group; Item last = i, chosen = null; foreach (Item o in items) if (o.Kind == i.Kind && o.Group == i.Group && o.Glyph == null) { last = o; if (o.Check) chosen = o; } Fill_(g, new RectangleF(r.X - 3 * k, r.Y - 3 * k, last.At.Right - r.X + 6 * k, r.Height + 6 * k), 10 * k, fill); if (chosen != null) Fill_(g, new RectangleF(Seen(chosen), r.Y, chosen.At.Width, r.Height), 8 * k, pill); }
                                round = 8; if (on && !i.Check) Fill_(g, r, 8 * k, fill); snug(i.Short ?? i.Name, i.Check ? Strip.Strong : Strip.Face, 12, i.Check || on ? name : under, new RectangleF(r.X + 2 * k, r.Y, r.Width - 4 * k, r.Height));
                            }
                        }
                        else if (kind == Sort.Dot)
                        {
                            round = 12; if (on) Fill_(g, r, 12 * k, fill); float lit = Seen(i); RectangleF disc = new RectangleF(r.X + r.Width / 2 - 19 * k, r.Y + 5 * k, 38 * k, 38 * k); using (SolidBrush b = new SolidBrush(Mix(over, glow, lit))) g.FillEllipse(b, disc); using (SolidBrush b = new SolidBrush(Mix(name_, onGlow, lit))) g.DrawString(i.Glyph, icon, b, new RectangleF(disc.X, disc.Y + 1 * k, disc.Width, disc.Height), center);
                            snug(i.Name, Strip.Strong, 11.5f, name, new RectangleF(r.X, r.Y + 45 * k, r.Width, 16 * k)); snug(i.State ?? "", Strip.Face, 10.5f, under, new RectangleF(r.X, r.Y + 60 * k, r.Width, 15 * k));
                        }
                        else if (kind == Sort.Call) { round = 12; Fill_(g, r, 12 * k, on ? Mix(glow, text, .14f) : glow); using (SolidBrush b = new SolidBrush(onGlow)) { g.DrawString(i.Glyph, icon, b, new RectangleF(r.X + 10 * k, r.Y + k, 24 * k, r.Height), center); f.LineAlignment = StringAlignment.Center; g.DrawString(i.Name, mid, b, new RectangleF(r.X + 42 * k, r.Y, 160 * k, r.Height), f); f.LineAlignment = StringAlignment.Near; if (i.State != null) g.DrawString(i.State, small, b, new RectangleF(r.X, r.Y, r.Width - 14 * k, r.Height), far); } }
                        else if (kind == Sort.Way) { round = 10; if (on) Fill_(g, r, 10 * k, fill); g.DrawString(i.Glyph, icon, name, new RectangleF(r.X, r.Y + 6 * k, r.Width, 22 * k), center); snug(i.Short ?? i.Name, Strip.Face, 11, on ? name : under, new RectangleF(r.X - k, r.Y + 30 * k, r.Width + 2 * k, 16 * k)); }
                        else
                        {
                            if (kind == Sort.Pick && i.Note == null) { round = 10; Fill_(g, r, 10 * k, on || i.Check ? over : fill); } else if (on || i.Check) Fill_(g, r, 9 * k, i.Check ? over : fill); float x = r.X + (kind == Sort.Back ? 2 : 12) * k; if (i.Colors != null) { Swatch(g, new RectangleF(x, r.Y + r.Height / 2 - 8 * k, 16 * k, 16 * k), i.Colors); x += 26 * k; } if (i.Glyph != null) { g.DrawString(i.Glyph, icon, name, new RectangleF(x - 2 * k, r.Y + 1.6f * k, 20 * k, r.Height), center); x += 28 * k; }
                            float low = i.Note == null ? 0 : 18 * k, room = r.Right - x - (i.Check ? 30 : 8) * k; f.LineAlignment = StringAlignment.Center; g.DrawString(i.Name, kind == Sort.Back ? big : i.Check ? mid : plain, name, new RectangleF(x, r.Y + low / 6, room, r.Height - low), f); f.LineAlignment = StringAlignment.Near; if (i.Note != null) g.DrawString(i.Note, small, under, new RectangleF(x, r.Y + 26 * k, room, 16 * k), f); if (i.State != null) g.DrawString(i.State, small, under, new RectangleF(x, r.Y, r.Right - x - 12 * k, r.Height), far); if (i.Check) g.DrawString("\uE73E", tick, name, new RectangleF(r.Right - 28 * k, r.Y + 1.2f * k, 20 * k, r.Height), center);
                        }
                        if (keyed && n == hot) using (Pen ring = new Pen(text, 1.6f * k)) using (GraphicsPath p = Strip.Round(RectangleF.Inflate(r, -1, -1), round * k)) g.DrawPath(ring, p);
                    }
                }
            }
        }
        static readonly string[] Rainbow = { "#FF3B30", "#FFCC00", "#34C759", "#32ADE6", "#AF52DE" };
        /// The colors of a light, as slices of a small disc.
        static void Swatch(Graphics g, RectangleF r, string[] colors) { float each = 360f / colors.Length; for (int i = 0; i < colors.Length; i++) using (SolidBrush b = new SolidBrush(ColorTranslator.FromHtml(colors[i]))) { if (colors.Length == 1) g.FillEllipse(b, r); else g.FillPie(b, r.X, r.Y, r.Width, r.Height, -90 + i * each, each); } }
        static readonly string Glyphs = Fluent() ? "Segoe Fluent Icons" : "Segoe MDL2 Assets"; static bool Fluent() { using (Font f = new Font("Segoe Fluent Icons", 12, GraphicsUnit.Pixel)) return f.Name == "Segoe Fluent Icons"; }

        static bool Dead(Item i) { return i.Kind == (int)Sort.Rule || i.Kind == (int)Sort.Head; }
        int At(Point p) { for (int i = 0; i < items.Count; i++) if (!Dead(items[i]) && items[i].At.Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int n = At(e.Location); if (n == hot && !keyed) return; hot = n; keyed = false; Cursor = n >= 0 && items[n].Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { if (!keyed) { hot = -1; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { int n = At(e.Location); if (n >= 0) Press(n); }
        void Press(int n)
        {
            Item i = items[n]; if (!i.Enabled) return; if (i.Page != null) { Fill(i.Page, false); return; } bool stay = i.Tile || i.Glyph == null; if (!stay) Leave_(); if (stay && i.Kind == (int)Sort.Seg) { asked[i.Group] = i.Name; askedAt = DateTime.UtcNow; } if (i.Do != null) i.Do(); if (stay) Fill(page, false);
        }
        /// The nearest one on that side, as the eye sees it; -1 when there is none.
        internal static int Toward(List<Rectangle> all, int from, int dx, int dy)
        {
            Rectangle a = all[from]; int best = -1; double least = double.MaxValue; for (int i = 0; i < all.Count; i++) { Rectangle b = all[i]; if (i == from || b.IsEmpty) continue; double along = dx != 0 ? (b.X + b.Width / 2.0 - a.X - a.Width / 2.0) * dx : (b.Y + b.Height / 2.0 - a.Y - a.Height / 2.0) * dy, off = dx != 0 ? Math.Abs(b.Y + b.Height / 2.0 - a.Y - a.Height / 2.0) : Math.Abs(b.X + b.Width / 2.0 - a.X - a.Width / 2.0); if (along < 6 || dx != 0 && off > Math.Max(a.Height, b.Height) / 2.0) continue; double far = dx != 0 ? along : along * 4 + off; if (far < least) { least = far; best = i; } } return best;
        }
        /// Up, down, left, right, Tab, Enter, and Esc to go back one step.
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            int dx = key == Keys.Right ? 1 : key == Keys.Left ? -1 : 0, dy = key == Keys.Down ? 1 : key == Keys.Up ? -1 : 0, tab = key == Keys.Tab ? 1 : key == (Keys.Shift | Keys.Tab) ? -1 : 0; if (dx + dy + tab != 0 && items.Count > 0) { keyed = true; int n = -1; if (hot >= 0 && tab == 0) { List<Rectangle> all = new List<Rectangle>(); foreach (Item i in items) all.Add(Dead(i) ? Rectangle.Empty : i.At); n = Toward(all, hot, dx, dy); if (n < 0 && dx != 0) return true; } if (n < 0) { int way = dx + dy + tab > 0 ? 1 : -1; n = hot < 0 || tab == 0 ? way > 0 ? 0 : items.Count - 1 : (hot + way + items.Count) % items.Count; while (Dead(items[n])) n = (n + way + items.Count) % items.Count; } hot = n; Invalidate(); return true; }
            if ((key == Keys.Enter || key == Keys.Space) && hot >= 0) { keyed = true; Press(hot); return true; } if (key == Keys.Escape) { if (page == "main") Leave_(); else Fill("main", false); return true; } return base.ProcessCmdKey(ref m, key);
        }

        /// What the menu offers. set: changes the preferences and applies them. go: opens the window at a page.
        public static List<Item> Build(string page, Config c, Stats s, bool lights, bool plug, Action<Action<Config>> set, Action<string> go, Action record, Action quit)
        {
            List<Item> l = new List<Item>(); Action<string, string, string, bool, bool, string, Action> tile = delegate(string glyph, string name, string state, bool on, bool can, string to, Action act) { Item i = new Item(); i.Tile = true; i.Glyph = glyph; i.Name = name; i.State = state; i.On = on; i.Enabled = can; i.Page = to; i.More = to != null; i.Do = act; l.Add(i); }; Action<string, string, string, Action> row = delegate(string glyph, string name, string state, Action act) { Item i = new Item(); i.Glyph = glyph; i.Name = name; i.State = state; i.Do = act; l.Add(i); }; Action rule = delegate { Item i = new Item(); i.Glyph = "-"; l.Add(i); }; Action<string, bool, Action<Config>> pick = delegate(string name, bool on, Action<Config> change) { Item i = new Item(); i.Name = name; i.Check = on; i.Do = delegate { set(change); }; l.Add(i); };
            if (page == "main")
            {
                bool game = s.Game != null, play = c.Has("games"), pc = c.Has("pc"); if (pc && s.Mode >= 0) tile("\uE945", Lang.T("Energia"), Active.Modes[Math.Min(3, s.Mode)], s.Mode == 2, true, "power", null); if (pc && s.Mode >= 0) tile("\uE9CA", Lang.T("Ventoinhas"), c.FanMode == 0 ? Lang.T("Automático") : c.FanMode == 1 ? Lang.T("Máximo no jogo") : c.FanMode == 3 ? Lang.T("Pelo calor") : Lang.T("Máximo"), c.FanMode > 0, true, "fans", null);
                if (play) tile("\uE7F4", "Overlay", Hud.Levels[Hud.Level(c, s.Key)], Hud.Level(c, s.Key) > 0, true, "overlay", null); if (play) tile("\uE7C8", s.Test == 2 ? Lang.T("Parar") : "Benchmark", s.Test == 2 ? Lang.T("Faltam ") + s.TestLeft + " s" : game ? Lang.T("Gravar agora") : Lang.T("Abra um jogo"), s.Test > 0 && s.Test < 3, game, null, record);
                if (lights && c.Has("keys")) tile("\uE765", Lang.T("Teclado"), c.On ? EffectInfo.Get(c.Effect).Name : Lang.T("Apagado"), c.On, true, "light", null); if (play) tile("\uEA18", Lang.T("Estabilidade"), c.Steady ? Lang.T("Placa mais fria") : Lang.T("Desligada"), c.Steady, s.Ready, null, delegate { set(delegate(Config x) { x.Steady = !x.Steady; }); }); if (pc && s.Charge >= 0) tile("\uE83F", Lang.T("Bateria"), s.Charge == 0 ? Lang.T("Até 100%") : Lang.T("Até ") + s.Charge + "%", s.Charge > 0, true, "charge", null); if (pc) tile("\uE90E", Lang.T("Barra de tarefas"), c.Strip ? Lang.T("Mostrando") : Lang.T("Escondida"), c.Strip, true, null, delegate { set(delegate(Config x) { x.Strip = !x.Strip; }); });
                { bool over = Cloak.Over(); tile("\uED1A", Lang.T("Capa de privacidade"), over ? Lang.T("Cobrindo") : Lang.T("Cobrir as telas"), over, true, null, delegate { if (Cloak.Press != null) Cloak.Press(); }); } if (pc && c.Presets.Count > 0) { Preset at = c.Presets.Find(delegate(Preset p) { return p.Same(c); }); tile("\uE9E9", Lang.T("Perfis"), at == null ? Lang.T("Nenhum em uso") : at.Name, at != null, true, "presets", null); } rule(); if (c.Has("agent")) row("\uE99A", Lang.T("Me chamar"), c.Agent.Key == 0 ? null : Hud.Say(c.Agent.Key).Replace(" ", ""), delegate { Reach.Call(Reach.Show, null, false); }); { row("\uEC4A", Lang.T("Abrir o Box Box"), null, delegate { go(null); }); l[l.Count - 1].Short = Lang.T("Início"); } if (c.Has("agent")) row("\uE8BD", Lang.T("Conversa"), null, delegate { go("talk"); }); if (play) { row("\uE7FC", Lang.T("Jogos e gráficos"), null, delegate { go("games"); }); l[l.Count - 1].Short = Lang.T("Jogos"); } if (pc) row("\uE9D9", Lang.T("Diagnóstico"), null, delegate { go("memory"); }); if (c.Has("day")) row("\uE787", Lang.T("Dia a dia"), null, delegate { go("day"); }); row("\uE713", Lang.T("Ajustes"), null, delegate { go("settings"); }); rule(); row("\uE7E8", Lang.T("Sair"), null, quit); return l;
            }
            Item back = new Item(); back.Glyph = "\uE76B"; back.Name = page == "power" ? Lang.T("Modo de energia") : page == "fans" ? Lang.T("Ventoinhas") : page == "overlay" ? Lang.T("Overlay no jogo") : page == "presets" ? Lang.T("Perfis") : page == "charge" ? Lang.T("Parar de carregar em") : Lang.T("Teclado"); back.Page = "main"; l.Add(back); rule();
            if (page == "power") for (int i = 0; i < 4; i++) { int m = i; pick(Active.Modes[new int[] { 2, 3, 0, 1 }[i]], s.Mode == new int[] { 2, 3, 0, 1 }[i], delegate(Config x) { x.PowerMode = new int[] { 2, 3, 0, 1 }[m]; }); l[l.Count - 1].Note = Active.Notes[new int[] { 2, 3, 0, 1 }[i]]; }
            else if (page == "fans") { string[] n = { Lang.T("Automático"), Lang.T("Pelo calor"), Lang.T("Máximo só no jogo"), Lang.T("Máximo sempre") }, why = { Ui.FanDecides(Ui.Grand || !WindowsPower.Portable), Lang.T("Máximo só quando esquenta"), Lang.T("Só com um jogo aberto"), Lang.T("O tempo todo, com ruído") }; string[] brief = { null, null, Lang.T("No jogo"), Lang.T("Máximo") }; int[] tag_ = { 0, 3, 1, 2 }; for (int i = 0; i < 4; i++) { int m = tag_[i]; pick(n[i], c.FanMode == m, delegate(Config x) { x.FanMode = m; }); l[l.Count - 1].Note = why[i]; l[l.Count - 1].Short = brief[i]; } }
            else if (page == "overlay") { for (int i = 0; i < Hud.Levels.Length; i++) { int m = i; pick(Hud.Levels[i], Hud.Level(c, s.Key) == i, delegate(Config x) { Hud.Put(x, s.Key, m); }); l[l.Count - 1].Note = Hud.Notes[i]; } rule(); row("\uE771", Lang.T("Personalizar"), null, delegate { go("hud"); }); }
            else if (page == "presets") foreach (Preset x in c.Presets) { string n = x.Name; pick(n, x.Same(c), delegate(Config y) { Preset p = Preset.Find(y, n); if (p != null) p.Use(y); }); } else if (page == "charge") foreach (int v in new int[] { 60, 70, 80, 90, 0 }) { int m = v; pick(v == 0 ? Lang.T("100%, sem limite") : v + "%", s.Charge == v, delegate(Config x) { x.Charge = m; }); }
            else { pick(Lang.T("Apagado"), !c.On, delegate(Config x) { x.On = false; }); l[l.Count - 1].Colors = new string[] { "#6B6B73" }; foreach (EffectInfo e in EffectInfo.All) { string id = e.Id; pick(e.Name, c.On && c.Effect == id, delegate(Config x) { x.Effect = id; x.On = true; }); l[l.Count - 1].Colors = e.Defaults.Length == 0 ? Rainbow : e.Defaults; } rule(); row("\uE790", Lang.T("Cores e brilho"), null, delegate { go("keys"); }); }
            return l;
        }
    }
}
