using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BoxBox
{
    /// The face inside the window: where it stands, and what it has to say there. Temper decides which one it is.
    sealed partial class Ui
    {
        /// rank: how much it matters beside another one on the same screen. stand: what is there when it is not the chosen one.
        Face Face_(double size, Mood mood, int rank, FrameworkElement stand)
        {
            Face f = new Face(); f.Width = f.Height = size; f.HorizontalAlignment = HorizontalAlignment.Left; f.VerticalAlignment = VerticalAlignment.Top; f.Rank = rank; f.Stand = stand; f.Dress(Form.Get(config.Shape), Palette.Get(config.Palette).For(dark)); f.Mood = mood; f.Awake = Moves && Window.IsActive; f.Hears = delegate { return pulse == null ? 0 : pulse.Level; }; return f.Touch();
        }
        /// The two that are buttons answer to the pointer through the button.
        void WireFaces()
        {
            Get<Face>("Badge").Rank = 1; Get<Face>("Badge").Stand = Get<TextBlock>("BadgeStar"); Get<Face>("Face").Rank = Get<Face>("HelloFace").Rank = 8; foreach (string[] n in new string[][] { new string[] { "Buddy", "Face" }, new string[] { "HelloCall", "HelloFace" } }) { Button b = Get<Button>(n[0]); Face f = Get<Face>(n[1]); b.MouseEnter += delegate { f.Hover = true; }; b.MouseLeave += delegate { f.Hover = false; f.Pressed = false; }; b.PreviewMouseLeftButtonDown += delegate { f.Pressed = true; }; b.PreviewMouseLeftButtonUp += delegate { f.Pressed = false; }; }
            Get<Button>("HelloCall").Click += delegate { Get<Face>("HelloFace").Poke(); };
        }
        /// Only while somebody uses the window. The ones that are not on the screen do nothing either way.
        void Live(bool on) { on = on && Moves; foreach (string n in new string[] { "Face", "Badge", "HelloFace" }) Get<Face>(n).Awake = on; foreach (Face f in Face.Living(Window)) f.Awake = on; }
        /// What he is doing for the person right now, wherever it was asked. calm: the face there is when it is nothing. A game keeps it out of the way.
        Mood Busy_(Mood calm)
        {
            if (example || last.Game != null) return calm; Reach a = Reach.Busy ? Reach.One : null; Musing m = a != null || pending != null ? null : Heed; bool live = m != null && m.Live; if (a == null && pending == null && !live) return calm; if (a == null && Temper.Switched) return Mood.Switching;
            if (a != null) return a.State == Reach.Asking ? Temper.Asking(a.Say, a.Sure) : Temper.Working(a.Say, false); if (pending != null) return Temper.Working(pending, false); return m.State == Musing.Hearing ? Mood.Listening : m.State == Musing.Answering ? Mood.Speaking : Temper.Working(m.Step, false);
        }
        /// The one of the machine, unless there is something with the person going on.
        void Faces_(Mood feel, Mood voice)
        {
            Mood m = voice != feel ? voice : Busy_(feel); Get<Face>("Badge").Mood = m; Get<Face>("HelloFace").Mood = Blind_ ? Mood.Sheepish : m; if (told < 0) Get<Face>("Face").Mood = m;
        }
        /// The one beside what he says. The conversation is drawn again at each line, and the new face begins as the old one was, so that it is seen changing.
        Face Talker_(Mood mood)
        {
            Mood was = talkFace != null ? talkFace.Mood : talkWas; Face f = talkFace = Face_(32, Moves ? was : mood, 7, null); if (Moves && was != mood) f.Loaded += delegate { if (f.Mood == was) f.Mood = mood; }; return f;
        }
        Mood talkWas; string saidText; Mood saidMood; // the last answer given in this window, and what it was about
        /// The face beside the last thing he said. asked: the task it ends, when it ends one.
        Mood Said_(Line l, Deed asked)
        {
            List<Craft.Row> rows = Craft.Rows(l.Text); int met = 0; for (int i = 1; i < rows.Count; i++) if (rows[i].State == 1) met++; Journey j = l.Steps == null ? null : Walked(l.Steps); return Temper.Said(l.Text, j == null ? null : j.End, j != null && j.Proven, met, Math.Max(0, rows.Count - 1), asked != null && !asked.Good && !string.IsNullOrEmpty(asked.Question), l.Text == saidText ? saidMood : Mood.Calm);
        }
        /// The one of the work that is going on, from what is written about it.
        static Mood Going_(Journey j) { if (j.Wait == null) return Temper.Working(j.Now, false); Stride s = j.Steps.FindLast(delegate(Stride x) { return x.Open; }); return Temper.Asking(j.Wait, s == null || s.Say != Lang.T("Perguntando a você")); }
        internal static bool Weary_() { System.Windows.Forms.PowerStatus p = System.Windows.Forms.SystemInformation.PowerStatus; return Temper.Weary(p.BatteryLifePercent > 1 || (p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0 ? -1 : (int)Math.Round(p.BatteryLifePercent * 100), p.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline); }
    }
}
