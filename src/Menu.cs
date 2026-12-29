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
        public sealed class Item { public string Note, Id, Name, State, Glyph; public bool On, Tile, Check, Enabled = true, More; public Action Do; public string Page; public string[] Colors; internal Rectangle At; }
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr w, int a, ref int v, int size); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr w);
        const int Wide = 332; readonly Func<Config> config; readonly Func<Stats> stats; readonly Func<string, List<Item>> build; string page = "main"; List<Item> items = new List<Item>(); int hot = -1, top; bool light, keyed; float k = 1; Config c; Stats s; readonly Timer live = new Timer();
        public QuickMenu(Func<Config> cfg, Func<Stats> st, Func<string, List<Item>> make)
        {
            config = cfg; stats = st; build = make; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; KeyPreview = true; Text = Lang.T("Box Box, ações rápidas"); AutoScaleMode = AutoScaleMode.None; live.Interval = 1000; live.Tick += delegate { Fill(page, false); };
        }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }
        static bool Day { get { using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return r != null && r.GetValue("AppsUseLightTheme") is int && (int)r.GetValue("AppsUseLightTheme") == 1; } }
        /// At the cursor, growing away from the nearest border of the screen.
        public void Pop(Point at)
        {
            light = Day; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f; keyed = false; hot = -1; IntPtr h = Handle; int round = 2, dark = light ? 0 : 1; DwmSetWindowAttribute(h, 33, ref round, 4); DwmSetWindowAttribute(h, 20, ref dark, 4); Fill("main", true); Rectangle work = Screen.FromPoint(at).WorkingArea; int gap = (int)(10 * k); Location = new Point(Math.Max(work.Left + gap, Math.Min(work.Right - Width - gap, at.X - Width / 2)), at.Y > work.Top + work.Height / 2 ? Math.Min(at.Y, work.Bottom) - Height - gap : Math.Max(at.Y, work.Top) + gap); if (Top < work.Top + gap) Top = work.Top + gap; Show(); SetForegroundWindow(h); Activate(); live.Start();
        }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Leave_(); }
        void Leave_() { live.Stop(); Hide(); }
        void Fill(string to, bool place)
        {
            c = config(); s = stats() ?? new Stats(); bool moved = page != to; page = to; items = build(to); if (moved) hot = keyed ? 0 : -1; int high = Lay(); if (place || moved) { int foot = Bottom; Size = new Size((int)(Wide * k), high); if (!place) Top = Math.Max(Screen.FromControl(this).WorkingArea.Top + 8, foot - high); } Invalidate();
        }
        static Color Of(uint v) { return Color.FromArgb((int)(0xFF000000 | v)); }
        /// Places everything and answers how tall the menu is, in real pixels.
        int Lay()
        {
            float y = page == "main" ? 86 : 10; int column = 0; const int pad = 12; float half = (Wide - 2 * pad - 8) / 2f; foreach (Item i in items) { if (i.Tile) { i.At = Px(pad + column * (half + 8), y, half, 56); if (++column == 2) { column = 0; y += 64; } } else { if (column == 1) { column = 0; y += 64; } if (i.Glyph == "-") { i.At = Px(pad + 4, y + 6, Wide - 2 * pad - 8, 1); y += 13; continue; } int tall = i.Page == "main" ? 38 : i.Note != null ? 50 : items.Count > 14 && page != "main" ? 32 : 36; i.At = Px(pad, y, Wide - 2 * pad, tall); y += tall + 1; } } if (column == 1) y += 64; top = (int)(y * k); return (int)((y + 11) * k);
        }
        Rectangle Px(float x, float y, float w, float h) { return new Rectangle((int)(x * k), (int)(y * k), (int)(w * k), (int)(h * k)); }
        internal Bitmap Picture(string to, bool day, float scale) { light = day; k = scale; page = to; c = config(); s = stats(); items = build(to); int h = Lay(); Bitmap b = new Bitmap((int)(Wide * k), h); using (Graphics g = Graphics.FromImage(b)) Draw(g, b.Size); return b; }
        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics, ClientSize); }
        void Draw(Graphics g, Size size)
        {
            if (c == null) return; Skin skin = Palette.Get(c.Palette).For(!light); Color text = light ? Color.FromArgb(23, 24, 27) : Color.FromArgb(245, 245, 247), soft = light ? Color.FromArgb(91, 92, 102) : Color.FromArgb(171, 172, 182), fill = light ? Color.FromArgb(12, 0, 0, 0) : Color.FromArgb(15, 255, 255, 255), over = light ? Color.FromArgb(20, 0, 0, 0) : Color.FromArgb(28, 255, 255, 255); Color back = light ? Color.White : Of(skin.Card);
            g.Clear(back); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; using (Font big = new Font(Strip.Strong, 14.5f * k, GraphicsUnit.Pixel)) using (Font mid = new Font(Strip.Strong, 13f * k, GraphicsUnit.Pixel)) using (Font plain = new Font(Strip.Face, 13.5f * k, GraphicsUnit.Pixel)) using (Font small = new Font(Strip.Face, 11.5f * k, GraphicsUnit.Pixel)) using (Font icon = new Font(Glyphs, 15f * k, GraphicsUnit.Pixel)) using (Font tick = new Font(Glyphs, 11f * k, GraphicsUnit.Pixel)) using (SolidBrush ink = new SolidBrush(text)) using (SolidBrush pale = new SolidBrush(soft)) using (StringFormat f = new StringFormat(StringFormat.GenericTypographic)) using (StringFormat center = new StringFormat(StringFormat.GenericTypographic))
            {
                f.FormatFlags |= StringFormatFlags.NoWrap; f.Trimming = StringTrimming.EllipsisCharacter; center.Alignment = center.LineAlignment = StringAlignment.Center;
                if (page == "main")
                {
                    Mark.Paint(g, 16 * k, 17 * k, 44 * k, Mind.Glance(s), Form.Get(c.Shape), skin); g.DrawString(s.Game != null ? s.Name : Lang.T("Nenhum jogo aberto"), big, ink, new RectangleF(72 * k, 18 * k, 244 * k, 20 * k), f); float x = 72; Action<string, double, uint, bool> heat = delegate(string n, double t, uint own, bool warm) { using (SolidBrush dot = new SolidBrush(Of(warm ? skin.Hot : own))) g.FillEllipse(dot, x * k, 47 * k, 7 * k, 7 * k); string v = n + " " + (t > 0 ? t.ToString("0") + "°" : Lang.T("em repouso")); g.DrawString(v, small, pale, new RectangleF((x + 12) * k, 43 * k, 110 * k, 16 * k), f); x += 12 + g.MeasureString(v, small, 400, f).Width / k + 14; };
                    heat("CPU", s.CpuTemp, skin.Cpu, s.CpuHot); heat(Lang.T("Placa"), s.GpuTemp, skin.Gpu, s.Near || s.GpuHot); if (s.Game != null && s.Fps > 0) g.DrawString(s.Fps.ToString("0") + " FPS", small, pale, new RectangleF(x * k, 43 * k, 80 * k, 16 * k), f);
                }
                for (int n = 0; n < items.Count; n++)
                {
                    Item i = items[n]; RectangleF r = i.At; if (i.Glyph == "-") { using (SolidBrush line = new SolidBrush(over)) g.FillRectangle(line, r); continue; } bool on = n == hot && i.Enabled; int fade = i.Enabled ? 255 : 105;
                    using (SolidBrush name = new SolidBrush(Color.FromArgb(fade, text))) using (SolidBrush under = new SolidBrush(Color.FromArgb(i.Enabled ? 255 : 120, soft)))
                    {
                        if (i.Tile)
                        {
                            using (GraphicsPath p = Strip.Round(r, 12 * k)) using (SolidBrush b = new SolidBrush(on ? over : fill)) g.FillPath(b, p); RectangleF disc = new RectangleF(r.X + 10 * k, r.Y + 13 * k, 30 * k, 30 * k); using (SolidBrush b = new SolidBrush(i.On ? Of(skin.Accent) : over)) g.FillEllipse(b, disc); using (SolidBrush b = new SolidBrush(i.On ? Of(Ui.Over(skin.Accent)) : Color.FromArgb(fade, text))) g.DrawString(i.Glyph, icon, b, new RectangleF(disc.X, disc.Y + 1 * k, disc.Width, disc.Height), center);
                            float room = r.Width - 52 * k - (i.More ? 14 * k : 4 * k); g.DrawString(i.Name, mid, name, new RectangleF(r.X + 48 * k, r.Y + 11 * k, room, 17 * k), f); g.DrawString(i.State, small, under, new RectangleF(r.X + 48 * k, r.Y + 29 * k, room, 16 * k), f); if (i.More) g.DrawString("\uE76C", tick, under, new RectangleF(r.Right - 20 * k, r.Y, 12 * k, r.Height), center);
                        }
                        else
                        {
                            if (on) using (GraphicsPath p = Strip.Round(r, 9 * k)) using (SolidBrush b = new SolidBrush(over)) g.FillPath(b, p); float x = r.X + 12 * k; if (i.Colors != null) x += 28 * k; if (i.Glyph != null) { g.DrawString(i.Glyph, icon, name, new RectangleF(x - 2 * k, r.Y + 1.6f * k, 20 * k, r.Height), center); x += 30 * k; } using (StringFormat row = new StringFormat(f)) { row.LineAlignment = StringAlignment.Center; float low = i.Note == null ? 0 : 18 * k; g.DrawString(i.Name, i.Page == "main" ? mid : plain, name, new RectangleF(x, r.Y + low / 6, r.Right - x - 34 * k, r.Height - low), row); if (i.Note != null) g.DrawString(i.Note, small, under, new RectangleF(x, r.Y + 26 * k, r.Right - x - 34 * k, 16 * k), f); if (i.State != null) { row.Alignment = StringAlignment.Far; g.DrawString(i.State, small, under, new RectangleF(x, r.Y, r.Right - x - 12 * k, r.Height), row); } }
                            if (i.Colors != null) Swatch(g, new RectangleF(r.X + 12 * k, r.Y + r.Height / 2 - 8 * k, 16 * k, 16 * k), i.Colors);
                            if (i.Check) g.DrawString("\uE73E", tick, name, new RectangleF(r.Right - 30 * k, r.Y + 1.2f * k, 20 * k, r.Height), center);
                        }
                        if (keyed && n == hot) using (Pen ring = new Pen(text, 1.6f * k)) using (GraphicsPath p = Strip.Round(RectangleF.Inflate(r, -1, -1), (i.Tile ? 12 : 9) * k)) g.DrawPath(ring, p);
                    }
                }
                using (Pen edge = new Pen(light ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255))) g.DrawRectangle(edge, 0, 0, size.Width - 1, size.Height - 1);
            }
        }
        static readonly string[] Rainbow = { "#FF3B30", "#FFCC00", "#34C759", "#32ADE6", "#AF52DE" };
        /// The colors of a light, as slices of a small disc.
        static void Swatch(Graphics g, RectangleF r, string[] colors) { float each = 360f / colors.Length; for (int i = 0; i < colors.Length; i++) using (SolidBrush b = new SolidBrush(ColorTranslator.FromHtml(colors[i]))) { if (colors.Length == 1) g.FillEllipse(b, r); else g.FillPie(b, r.X, r.Y, r.Width, r.Height, -90 + i * each, each); } }
        static readonly string Glyphs = Fluent() ? "Segoe Fluent Icons" : "Segoe MDL2 Assets"; static bool Fluent() { using (Font f = new Font("Segoe Fluent Icons", 12, GraphicsUnit.Pixel)) return f.Name == "Segoe Fluent Icons"; }

        int At(Point p) { for (int i = 0; i < items.Count; i++) if (items[i].Glyph != "-" && items[i].At.Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int n = At(e.Location); if (n == hot && !keyed) return; hot = n; keyed = false; Cursor = n >= 0 && items[n].Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { if (!keyed) { hot = -1; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { int n = At(e.Location); if (n >= 0) Press(n); }
        void Press(int n)
        {
            Item i = items[n]; if (!i.Enabled) return; if (i.Page != null) { Fill(i.Page, false); return; } bool stay = i.Tile || page != "main" && i.Glyph == null; if (!stay) Leave_(); if (i.Do != null) i.Do(); if (stay) Fill(page, false);
        }
        /// Up, down, left, right, Enter, and Esc to go back one step.
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            int step = key == Keys.Down ? items.Count > hot + 2 && hot >= 0 && items[hot].Tile && items[hot + 1].Tile && items[hot + 2].Tile ? 2 : 1 : key == Keys.Up ? hot > 1 && items[hot].Tile ? -2 : -1 : key == Keys.Right || key == Keys.Tab ? 1 : key == Keys.Left || key == (Keys.Shift | Keys.Tab) ? -1 : 0;
            if (step != 0) { keyed = true; int n = hot < 0 ? step > 0 ? 0 : items.Count - 1 : (hot + step + items.Count) % items.Count; while (items[n].Glyph == "-") n = (n + Math.Sign(step) + items.Count) % items.Count; hot = n; Invalidate(); return true; } if ((key == Keys.Enter || key == Keys.Space) && hot >= 0) { keyed = true; Press(hot); return true; } if (key == Keys.Escape) { if (page == "main") Leave_(); else Fill("main", false); return true; } return base.ProcessCmdKey(ref m, key);
        }

        /// What the menu offers. set: changes the preferences and applies them. go: opens the window at a page.
        public static List<Item> Build(string page, Config c, Stats s, bool lights, bool plug, Action<Action<Config>> set, Action<string> go, Action record, Action quit)
        {
            List<Item> l = new List<Item>(); Action<string, string, string, bool, bool, string, Action> tile = delegate(string glyph, string name, string state, bool on, bool can, string to, Action act) { Item i = new Item(); i.Tile = true; i.Glyph = glyph; i.Name = name; i.State = state; i.On = on; i.Enabled = can; i.Page = to; i.More = to != null; i.Do = act; l.Add(i); }; Action<string, string, string, Action> row = delegate(string glyph, string name, string state, Action act) { Item i = new Item(); i.Glyph = glyph; i.Name = name; i.State = state; i.Do = act; l.Add(i); }; Action rule = delegate { Item i = new Item(); i.Glyph = "-"; l.Add(i); }; Action<string, bool, Action<Config>> pick = delegate(string name, bool on, Action<Config> change) { Item i = new Item(); i.Name = name; i.Check = on; i.Do = delegate { set(change); }; l.Add(i); };
            if (page == "main")
            {
                bool game = s.Game != null, play = c.Has("games"), pc = c.Has("pc"); if (pc && s.Mode >= 0) tile("\uE945", Lang.T("Energia"), Active.Modes[Math.Min(3, s.Mode)], s.Mode == 2, true, "power", null); if (pc && s.Mode >= 0) tile("\uE9CA", Lang.T("Ventoinhas"), c.FanMode == 0 ? Lang.T("Automático") : c.FanMode == 1 ? Lang.T("Máximo no jogo") : c.FanMode == 3 ? Lang.T("Pelo calor") : Lang.T("Máximo"), c.FanMode > 0, true, "fans", null);
                if (play) tile("\uE7F4", "Overlay", Hud.Levels[c.Overlay], c.Overlay > 0, true, "overlay", null); if (play) tile("\uE7C8", s.Test == 2 ? Lang.T("Parar") : "Benchmark", s.Test == 2 ? Lang.T("Faltam ") + s.TestLeft + " s" : game ? Lang.T("Gravar agora") : Lang.T("Abra um jogo"), s.Test > 0 && s.Test < 3, game, null, record);
                if (lights && c.Has("keys")) tile("\uE765", Lang.T("Teclado"), c.On ? EffectInfo.Get(c.Effect).Name : Lang.T("Apagado"), c.On, true, "light", null); if (play) tile("\uEA18", Lang.T("Estabilidade"), c.Steady ? Lang.T("Placa mais fria") : Lang.T("Desligada"), c.Steady, s.Ready, null, delegate { set(delegate(Config x) { x.Steady = !x.Steady; }); }); if (pc && s.Charge >= 0) tile("\uE83F", Lang.T("Bateria"), s.Charge == 0 ? Lang.T("Até 100%") : Lang.T("Até ") + s.Charge + "%", s.Charge > 0, true, "charge", null); if (pc) tile("\uE90E", Lang.T("Barra de tarefas"), c.Strip ? Lang.T("Mostrando") : Lang.T("Escondida"), c.Strip, true, null, delegate { set(delegate(Config x) { x.Strip = !x.Strip; }); });
                if (pc && c.Presets.Count > 0) { Preset at = c.Presets.Find(delegate(Preset p) { return p.Same(c); }); tile("\uE9E9", Lang.T("Perfis"), at == null ? Lang.T("Nenhum em uso") : at.Name, at != null, true, "presets", null); } rule(); if (c.Has("agent")) row("\uE99A", Lang.T("Chamar o agente"), c.Agent.Key == 0 ? null : Hud.Say(c.Agent.Key).Replace(" ", ""), delegate { Reach.Call(Reach.Show, null, false); }); row("\uEC4A", Lang.T("Abrir o Box Box"), null, delegate { go(null); }); if (c.Has("agent")) row("\uE8BD", Lang.T("Conversa"), null, delegate { go("talk"); }); if (play) row("\uE7FC", Lang.T("Jogos e gráficos"), null, delegate { go("games"); }); if (pc) row("\uE9D9", Lang.T("Diagnóstico"), null, delegate { go("memory"); }); if (c.Has("day")) row("\uE787", Lang.T("Dia a dia"), null, delegate { go("day"); }); row("\uE713", Lang.T("Ajustes"), null, delegate { go("settings"); }); rule(); row("\uE7E8", Lang.T("Sair"), null, quit); return l;
            }
            Item back = new Item(); back.Glyph = "\uE76B"; back.Name = page == "power" ? Lang.T("Modo de energia") : page == "fans" ? Lang.T("Ventoinhas") : page == "overlay" ? Lang.T("Overlay no jogo") : page == "presets" ? Lang.T("Perfis") : page == "charge" ? Lang.T("Parar de carregar em") : Lang.T("Teclado"); back.Page = "main"; l.Add(back); rule();
            if (page == "power") for (int i = 0; i < 4; i++) { int m = i; pick(Active.Modes[new int[] { 2, 3, 0, 1 }[i]], s.Mode == new int[] { 2, 3, 0, 1 }[i], delegate(Config x) { x.PowerMode = new int[] { 2, 3, 0, 1 }[m]; }); l[l.Count - 1].Note = Active.Notes[new int[] { 2, 3, 0, 1 }[i]]; }
            else if (page == "fans") { string[] n = { Lang.T("Automático"), Lang.T("Pelo calor"), Lang.T("Máximo só no jogo"), Lang.T("Máximo sempre") }, why = { Lang.T("O notebook decide"), Lang.T("Máximo só quando esquenta"), Lang.T("Só com um jogo aberto"), Lang.T("O tempo todo, com ruído") }; int[] tag_ = { 0, 3, 1, 2 }; for (int i = 0; i < 4; i++) { int m = tag_[i]; pick(n[i], c.FanMode == m, delegate(Config x) { x.FanMode = m; }); l[l.Count - 1].Note = why[i]; } }
            else if (page == "overlay") { for (int i = 0; i < Hud.Levels.Length; i++) { int m = i; pick(Hud.Levels[i], c.Overlay == i, delegate(Config x) { x.Overlay = m; }); l[l.Count - 1].Note = Hud.Notes[i]; } rule(); row("\uE771", Lang.T("Personalizar"), null, delegate { go("hud"); }); }
            else if (page == "presets") foreach (Preset x in c.Presets) { string n = x.Name; pick(n, x.Same(c), delegate(Config y) { Preset p = Preset.Find(y, n); if (p != null) p.Use(y); }); } else if (page == "charge") foreach (int v in new int[] { 60, 70, 80, 90, 0 }) { int m = v; pick(v == 0 ? Lang.T("100%, sem limite") : v + "%", s.Charge == v, delegate(Config x) { x.Charge = m; }); }
            else { pick(Lang.T("Apagado"), !c.On, delegate(Config x) { x.On = false; }); l[l.Count - 1].Colors = new string[] { "#6B6B73" }; foreach (EffectInfo e in EffectInfo.All) { string id = e.Id; pick(e.Name, c.On && c.Effect == id, delegate(Config x) { x.Effect = id; x.On = true; }); l[l.Count - 1].Colors = e.Defaults.Length == 0 ? Rainbow : e.Defaults; } rule(); row("\uE790", Lang.T("Cores e brilho"), null, delegate { go("keys"); }); }
            return l;
        }
    }
}
