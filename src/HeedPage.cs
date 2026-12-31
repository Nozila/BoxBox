using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// What was asked by voice, or written, and is being thought about now, inside the window: the request, how long it has been, who thinks and the way to stop it.
    sealed partial class Ui
    {
        Musing heed; int heeded; /* the last one the window went to, so that it goes only once */ Tether mulled; DateTime askingAt; string askingWho = ""; StackPanel mullBox; Face mullFace; TextBlock mullTime, mullWho; Button mullStop; bool back_; // back_: the window has just come to the front, perhaps still on its way up from the bar
        /// Going on, or ended less than two minutes ago. null when there is nothing, which is almost always.
        Musing Heed { get { if (heed == null) { if (example) return null; heed = new Musing(); } return heed.Fresh ? heed : null; } }
        /// The conversation does not have the request yet: it stands alone until it is known where it goes.
        bool Loose { get { Musing m = Heed; return m != null && !m.Kept && (m.State == Musing.Thinking || m.State == Musing.Failed); } }
        string HeedKey { get { Musing m = Heed; return m == null ? "" : "heed" + m.Id + "." + m.State + m.Kept; } }

        /// Opening the program, or coming back to it, while something asked by voice is being thought about or was just answered goes straight to it. Whoever was already here is not taken away from what they were doing.
        void Attend_(bool came)
        {
            if (came) back_ = true; if (example || Window.WindowState == WindowState.Minimized) return; came = back_; back_ = false; Musing m = Heed; if (m == null || m.Id == heeded) return; bool here = page == "talk", idle = here && (open_ == Topic.Home || open_ == null) && Get<TextBox>("Ask").Text == ""; if (!came && !idle) { if (Window.IsActive) heeded = m.Id; return; }
            heeded = m.Id; if (!here) Page("talk"); open_ = null; shownTalk = null; TalkTick();
        }
        /// Four times a second, with the conversation open: only the time changes, and nothing is drawn again for that.
        void Mull_() { if (page != "talk") return; if (!example && (shownTalk == null || !shownTalk.EndsWith("|" + HeedKey))) { TalkTick(); return; } if (mullBox != null && mullBox.Parent != null) Mulled_(); }
        void Mulled_()
        {
            bool typed = pending != null; Musing m = typed ? null : Heed; if (!typed && m == null) return; mullTime.Text = typed ? Musing.Tell(Musing.Thinking, example ? 0 : (DateTime.Now - askingAt).TotalSeconds, pending) : m.Stopping ? Lang.T("Parando…") : Musing.Tell(m.State, m.Seconds, m.State == Musing.Answering ? null : m.Step); string who = typed ? askingWho : m.State == Musing.Answering ? "" : m.Who; mullWho.Text = who; mullWho.Visibility = If(who != ""); mullStop.IsEnabled = typed || !m.Stopping; bool says = !typed && m.State == Musing.Answering; Face f = mullFace ?? (says && running == null ? talkFace : null); if (f != null) f.Mood = says ? Mood.Speaking : !typed && m.Stopping ? Mood.Calm : Temper.Switched ? Mood.Switching : Temper.Working(typed ? pending : m.Step, false);
        }
        /// The live line. face: not when the answer is already above it, with the face beside it.
        FrameworkElement Mulling_(bool face)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 14, 0, 0); mullFace = null; if (face) { mullFace = Talker_(Mood.Thinking); mullFace.Margin = new Thickness(0, 1, 0, 0); g.Children.Add(mullFace); }
            mullTime = new TextBlock(); mullTime.FontSize = 15.5; mullTime.TextWrapping = TextWrapping.Wrap; mullTime.SetResourceReference(TextBlock.ForegroundProperty, "Text"); AutomationProperties.SetLiveSetting(mullTime, AutomationLiveSetting.Polite); mullWho = Small(""); mullWho.FontSize = 13; mullWho.Margin = new Thickness(0, 2, 0, 0); mullStop = Act(Lang.T("Parar"), delegate { Hush_(); }); mullStop.VerticalAlignment = VerticalAlignment.Center; mullStop.Margin = new Thickness(18, 0, 0, 0); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.MaxWidth = 520; s.Children.Add(mullTime); s.Children.Add(mullWho);
            mullBox = new StackPanel(); mullBox.Orientation = Orientation.Horizontal; mullBox.Margin = new Thickness(Indent, 0, 0, 0); mullBox.Children.Add(s); mullBox.Children.Add(mullStop); g.Children.Add(mullBox); Mulled_(); return g;
        }
        /// Stops what is being thought about: what was written here is cut at once, what came by voice is cut by who listens.
        void Hush_()
        {
            if (pending != null) { Wait_(false); /* what was waiting stays written, and only goes if the person sends it */ Tether t = mulled; mulled = null; pending = null; if (t != null) t.Cut(); if (page == "day") dayReply = Lang.T("Parei."); Keep(delegate(Diary d) { d.Under(pendingOf, Lang.T("Parei."), Moment_, null); }); return; } Musing m = Heed; if (m == null || !m.Live) return; m.Stop(); if (mullBox != null) Mulled_();
        }
        /// What the place that says "Ouvindo" has to say while it thinks. null: nothing is being thought about.
        string Heeding_() { Musing m = Heed; if (m == null || !m.Live) return null; string s = Musing.Tell(m.State, m.Seconds, null); return m.Stopping ? Lang.T("Parando…") : m.State == Musing.Answering ? s + Lang.T(". Diga “") + S_.Wake + Lang.T(" para” para interromper.") : s + ": “" + Spot.Short(Which.Cover(m.Asked), 70) + "”"; }

        // ---- what stopped halfway
        /// Which of the lines is the end of that work: the one with its steps or, in what was kept before that was marked, the one with its words. -1 when it is not among them.
        internal static int EndOf(Deed d, List<Line> lines)
        {
            if (d == null) return -1; if (!string.IsNullOrEmpty(d.Steps)) { int i = lines.FindLastIndex(delegate(Line x) { return x.Steps == d.Steps; }); if (i >= 0) return i; } string[] said = { Talk.Plain(Spot.Short(d.Said ?? "", 60)), Talk.Plain(Spot.Short(d.Question ?? "", 60)) }; return lines.FindLastIndex(delegate(Line x) { if (x.Mine || string.IsNullOrEmpty(x.Text)) return false; string t = Talk.Plain(Spot.Short(x.Text, 60)); return t == said[0] && t != "" || t == said[1] && t != ""; });
        }
        /// Beside the end of the work that stopped, never beside another answer, and saying what it is that goes on.
        void Resume_(WrapPanel w, Deed d, bool ends)
        {
            if (d == null || d.Good || string.IsNullOrEmpty(d.Request)) return; TextBox box = Get<TextBox>("Ask"); string half = d.Half, again = Deed.First(d.Request); bool asks = half != null && !string.IsNullOrEmpty(d.Question), fresh = Fresh_(d, Moment_), goes = half != null && fresh; string what = Talk.Lower(Spot.Short(Which.Cover(again), 40));
            Button go = goes && !asks ? Main_(Lang.T("Continuar: ") + what, delegate { AskFor(ends ? Lang.T("Continua") : again); }) : Act(asks && fresh && ends ? Lang.T("Responder") : Lang.T("Pedir de novo"), delegate { if (!asks || !fresh || !ends) box.Text = again; box.Focus(); box.CaretIndex = box.Text.Length; }); go.ToolTip = Which.Cover(again); go.Margin = new Thickness(0, 0, 12, 0); w.Children.Insert(0, go); if (half == null) return;
            TextBlock t = Small(half); t.VerticalAlignment = VerticalAlignment.Center; t.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); t.Margin = new Thickness(0, 0, 14, 0); w.Children.Add(t); /* at the end: in a narrow window it is the words that go to the next line, and never a button by itself */
        }

        /// An answer that did not come: the question goes again with one click, instead of being written again.
        void Retry_(WrapPanel w, Line l)
        {
            string again = Unanswered_(diary.Talk, l); if (again == null) return; Button go = Act(Lang.T("Pedir de novo"), delegate { AskFor(again); }); go.ToolTip = Which.Cover(again); go.Margin = new Thickness(0, 0, 12, 0); w.Children.Insert(0, go);
        }
        /// What was asked before an answer that says that it failed or was stopped. null when it is a real answer, or when files went with it, which would be left out.
        internal static string Unanswered_(List<Line> talk, Line l)
        {
            if (l == null || l.Mine || !Temper.Failed(l.Text) && l.Text != Lang.T("Parei.")) return null; int i = talk.FindLastIndex(delegate(Line x) { return x == l || !x.Mine && x.Time == l.Time && x.Text == l.Text; }); for (i--; i >= 0; i--) if (talk[i].Topic == l.Topic) return talk[i].Mine && (talk[i].With == null || talk[i].With.Count == 0) && !string.IsNullOrEmpty(talk[i].Text) ? talk[i].Text : null; return null;
        }

        /// For the pictures: what was asked by voice, in each of its moments.
        internal void SampleHeed(string how)
        {
            Only(); Musing.Channel = "BoxBox.Foto." + Guid.NewGuid(); DateTime now = new DateTime(2026, 12, 25, 21, 0, 0, DateTimeKind.Utc); Musing.Clock = delegate { return now; }; heed = new Musing(); sampleVoice = sampleKey = true; diary.Setup.Ear = true; string asked = Lang.T("Compara o preço de dois teclados mecânicos"), said = how == "parei" ? Lang.T("Parei.") : how == "naodeu" ? Lang.T("Não consegui a resposta agora. Tente de novo.") : Lang.T("O primeiro sai por R$ 249 e o segundo por R$ 310. O mais barato não tem luz.");
            heed.Begin(Musing.Thinking, asked, "Qwen3 4B" + Lang.T(", neste computador")); now = now.AddSeconds(72); heed.Step = Lang.T("Buscando na web…"); if (how != "entendendo") { heed.Kept = true; diary.Into = Topic.New; diary.Heard(true, asked, Moment_); } if (how == "respondendo" || how == "parei" || how == "naodeu") diary.Heard(false, said, Moment_); if (how == "respondendo") heed.Answer(said); if (how == "parei") heed.End(Musing.Halted, said); if (how == "naodeu") heed.End(Musing.Failed, said); open_ = null; shownTalk = null; TalkPage_(); MicLook();
        }
        /// For the pictures: a work that stopped halfway, or because the person wanted, and something else said after it.
        internal void SampleHalf(bool quit)
        {
            Only(); string id = open_; Topic t = Topic.Get(diary, id); if (t == null || t.Deed == null) return; t.Deed.Quit = quit; if (quit) { Line l = diary.Talk.FindLast(delegate(Line x) { return !x.Mine && x.Topic == id; }); l.Text = t.Deed.Said = Lang.T("Parei. Nada mais vai ser feito."); } foreach (string s in new string[] { Lang.T("Qual é a diferença entre fluente e avançado?"), Lang.T("Fluente é conversar sem travar. Avançado é também escrever e ler textos difíceis.") }) { Line l = new Line(); l.Mine = s.EndsWith("?"); l.Text = s; l.Time = Store.Stamp(Store.Time(t.Time).AddMinutes(20)); l.Topic = id; diary.Talk.Add(l); } shownTalk = null; TalkPage_();
        }
    }
}
