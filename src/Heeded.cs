using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// The bar while something asked by voice is being thought about: what it understood, how long it has been, who thinks, and the two ways out, stopping it and going to the conversation. It never takes the keyboard.
    sealed partial class Bar
    {
        Musing heed; int heeded; /* the number of the request on the bar */ Button door; Tether mulling; // mulling: what is being thought about in this very process
        /// Called by the process that listens. Whoever is writing here, or being answered, is left alone.
        void Heed_()
        {
            if (runner != null || guide != null || lesson != null || vigil != null || answer != null || Gaming || mulling != null || window.IsVisible && box.Visibility == Visibility.Visible && box.Text != "") { No_(); return; } config = link.Read(); Wear(); if (!(window.IsVisible && box.Visibility == Visibility.Visible)) before = IntPtr.Zero; Awaits("");
        }
        /// The bar is taken: whoever is thinking shows it in another place.
        void No_() { if (heed == null) heed = new Musing(); heed.Refuse(); }
        /// The buttons can be clicked, and clicking them does not take the window from who has it.
        void Doors_(bool halts, bool opens) { stop.IsEnabled = true; stop.Margin = new Thickness(8, 0, 18, 0); door.Margin = new Thickness(8, 0, halts ? 0 : 18, 0); stop.Visibility = halts ? Visibility.Visible : Visibility.Collapsed; door.Visibility = opens ? Visibility.Visible : Visibility.Collapsed; if (halts) small.Visibility = Visibility.Collapsed; if (folder != null) Ghost(!halts && !opens, true); }
        /// What there is to know now. The request is what stands out: it is how somebody sees that it was not for it, or that it was heard wrong.
        void Heeds_()
        {
            int s = heed.State; string asked = Which.Cover(heed.Asked), who = heed.Who; if (s == Musing.Hearing && folder != null) { if (pulse == null) pulse = new Pulse(); asked = pulse.Open && pulse.Meant ? pulse.Text : ""; } last = asked; bool says = s == Musing.Answering; string top = Musing.Tell(s, heed.Seconds, says ? null : heed.Step), main = says ? Spot.Short(heed.Said, 420) : asked == "" ? Lang.T("Pode falar.") : Spot.Short(asked, 220), low = says ? Spot.Short(asked, 90) : who;
            if (tag.Text != top) tag.Text = top; if (line.Text != main) line.Text = main; if (reason.Text != low) reason.Text = low; reason.Visibility = low == "" ? Visibility.Collapsed : Visibility.Visible; line.FontWeight = says ? FontWeights.Normal : FontWeights.SemiBold; Mood m = s == Musing.Hearing ? Mood.Listening : says ? Mood.Speaking : Temper.Working(heed.Step, false); if (face.Mood != m) face.Mood = m;
        }
        /// Looked at five times a second while the bar shows it.
        void Follow_()
        {
            if (reach.Game != 0) { Away(false); return; } /* a game opened meanwhile: nothing of ours stays over it, and who listens tells of it there */ heeded = heed.Id; if (!heed.Seen) heed.See(); int s = heed.State; if (door.Visibility != Visibility.Visible) { body.Width = Wide_; pace.Stop(); Doors_(true, true); } if (heed.Live) { still = 0; Heeds_(); if (heed.Stopping) { tag.Text = Lang.T("Parando…"); stop.IsEnabled = false; } return; }
            if (s == Musing.Handed && ++still < 25) return; /* the order to work takes a moment to arrive */ watch.Stop(); waiting = false; if (s == Musing.None || s == Musing.Handed) { Away(false); return; } string say = Close_(s, heed.Said); End(say, s == Musing.Done || s == Musing.Halted); Closed_(s);
        }
        const double Wide_ = 620;
        static string Close_(int s, string said) { return s == Musing.Halted ? Lang.T("Parei. Nada mais vai ser feito.") : s != Musing.Done && s != Musing.Failed || said == "" ? Lang.T("A resposta não chegou. Tente de novo.") : Spot.Short(said, 420); }
        void Closed_(int s) { body.Width = Math.Max(480, body.Width); reason.Text = Spot.Short(Which.Cover(heed.Asked), 90); reason.Visibility = reason.Text == "" ? Visibility.Collapsed : Visibility.Visible; if (s == Musing.Halted) { tag.Text = Lang.T("Parei"); line.Text = Lang.T("Nada mais vai ser feito."); Dye(0xABACB6); face.Mood = Mood.Calm; } else if (s != Musing.Done) tag.Text = Lang.T("Sem resposta"); small.Text = heed.Seconds.ToString("0.0", Talk.Br) + " s"; Doors_(false, true); }
        /// The button Parar with nothing being done on the screen: it is the thinking that stops.
        bool Hush_() { if (runner != null || !waiting) return false; if (heed != null && heed.Live) heed.Stop(); else if (mulling != null) mulling.Cut(); else return false; stop.IsEnabled = false; tag.Text = Lang.T("Parando…"); return true; }
        /// To the conversation where it is.
        void Door_() { if (folder == null) return; link.Page = Array.IndexOf(Link.Pages, "talk") + 1; link.Command = 7; Away(false); }

        /// For the pictures: called, thinking, answering, answered, stopped and failed.
        internal static int ShotHeed(string png)
        {
            Musing.Channel = "BoxBox.Foto." + Guid.NewGuid(); DateTime now = new DateTime(2026, 12, 25, 18, 0, 0, DateTimeKind.Utc); Musing.Clock = delegate { return now; }; string asked = Lang.T("Compara o preço de dois teclados mecânicos"), who = "Qwen3 4B" + Lang.T(", neste computador"), said = Lang.T("O primeiro sai por R$ 249 e o segundo por R$ 310. O mais barato não tem luz.");
            const int wide = 760, high = 980; DrawingVisual v = new DrawingVisual(); double y = 10; using (Musing m = new Musing()) using (DrawingContext c = v.RenderOpen())
            {
                c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(70, 84, 96), Color.FromRgb(196, 200, 190), 60), null, new Rect(0, 0, wide, high)); foreach (int s in new int[] { Musing.Hearing, Musing.Thinking, Musing.Answering, Musing.Done, Musing.Halted, Musing.Failed })
                {
                    Bar b = new Bar(null, new Config()); b.config.Repair(); b.heed = m; m.Begin(s == Musing.Hearing ? s : Musing.Thinking, s == Musing.Hearing ? "" : asked, s == Musing.Hearing ? "" : who); now = now.AddSeconds(12); if (s == Musing.Thinking) m.Step = Lang.T("Buscando na web…"); if (s == Musing.Answering) m.Answer(said); if (s >= Musing.Done) m.End(s, s == Musing.Failed ? Lang.T("Não consegui a resposta agora. Tente de novo.") : said);
                    if (s < Musing.Done) { b.Look("run", "", Wide_); b.Heeds_(); b.Doors_(true, true); } else { string say = Close_(s, m.Said); b.sorry = s == Musing.Failed; b.Look("done", say, Math.Max(340, Math.Min(620, 140 + say.Length * 7.6))); b.Closed_(s); }
                    b.window.Content = null; FrameworkElement e = b.whole; e.Measure(new Size(900, 400)); e.Arrange(new Rect(e.DesiredSize)); e.UpdateLayout(); RenderTargetBitmap r = new RenderTargetBitmap((int)Math.Ceiling(e.DesiredSize.Width) + 2, (int)Math.Ceiling(e.DesiredSize.Height) + 2, 96, 96, PixelFormats.Pbgra32); r.Render(e); c.DrawImage(r, new Rect((wide - r.Width) / 2, y, r.Width, r.Height)); y += r.Height - 30;
                }
            }
            RenderTargetBitmap all = new RenderTargetBitmap(wide, high, 96, 96, PixelFormats.Pbgra32); all.Render(v); PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(all)); using (FileStream f = File.Create(png)) p.Save(f); return 0;
        }
    }
}
