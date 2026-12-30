using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BoxBox
{
    /// The menu made ready before anybody asks for it. The first opening used to do at the click what only happens once: the code of each tile being translated,
    /// its styles being opened, its pictures being read. All of it is done here, one small piece at a time, while the window is in sight and nothing in it
    /// moves; with a game open, with the window put away or with a hand on the mouse, nothing is done, and it goes on later from where it was.
    sealed partial class Ui
    {
        DispatcherTimer ahead_; IEnumerator<string> steps_; bool aheadDone_; double aheadTime_, aheadMost_; int aheadCount_; string aheadAt_ = "";
        /// What a piece may take of a picture, in ms: after this much, the rest waits for the next turn.
        const double Bite_ = 5;
        void Ready_()
        {
            if (example && !rehearsed_ || Glide.Still || ahead_ != null) return; steps_ = Ahead__().GetEnumerator(); ahead_ = new DispatcherTimer(DispatcherPriority.ApplicationIdle); ahead_.Interval = TimeSpan.FromMilliseconds(60); ahead_.Tick += delegate { Step__(); };
            Action again = delegate { if (!aheadDone_ && Window.IsVisible && Window.WindowState != WindowState.Minimized) ahead_.Start(); }; Window.IsVisibleChanged += delegate { again(); }; Window.StateChanged += delegate { again(); }; again();
        }
        /// How long to wait before the next piece: 0 is now, and less than that is until the window comes back.
        internal static int Wait__(bool seen, bool game, bool open, bool moving, double still) { return !seen ? -1 : game ? 3000 : open ? 500 : moving || still < .35 ? 150 : 0; }
        void Step__()
        {
            int wait = Wait__(Window.IsVisible && Window.WindowState != WindowState.Minimized, Glide.Playing || last != null && last.Game != null, part_ != null || soon_ != null || tour != null, Glide.Moving > 0 || Capsule.HasAnimatedProperties, rehearsed_ ? 60 : Sensors.IdleSeconds()); if (wait < 0) { ahead_.Stop(); return; }
            ahead_.Interval = TimeSpan.FromMilliseconds(wait == 0 ? 16 : wait); if (wait > 0) return; Stopwatch w = Stopwatch.StartNew(); bool more = true; string at = "";
            try { do { more = steps_.MoveNext(); if (more) at = steps_.Current; } while (more && at != null && w.Elapsed.TotalMilliseconds < Bite_); } catch (Exception) { if (example) throw; more = false; } /* what could not be done before is done at the click, as always */
            double took = w.Elapsed.TotalMilliseconds; aheadTime_ += took; aheadCount_++; if (took > aheadMost_) { aheadMost_ = took; aheadAt_ = at; } if (more) return; aheadDone_ = true; ahead_.Stop(); steps_.Dispose();
        }
        /// The code of the menu, by the names of what does it. Translating it needs no window, so it is done apart, without holding anything.
        internal static readonly string[] Moves__ = { "Toggle_", "Open_", "Close_", "Lay_", "List__", "Slide", "Grow_", "Room__", "Gate_", "Fits__", "Early_", "Gather_", "Deck_", "Fade_", "Counts_", "Pins_", "All_", "Asks_", "Said__", "Ask_", "Dress_", "Quiet__", "Tell_", "Fill_", "Void_", "Mood_", "Back_", "Mark__", "Spot__", "Talk_", "Rows_", "Few_", "Pair_", "Pile_", "Days_", "Calm_", "Resettle_", "Renew_", "Unpeep_", "Slip_", "Film_", "Find_", "Mark_", "Over_", "Settle_" };
        static void Translate_()
        {
            HashSet<string> names = new HashSet<string>(Moves__); const BindingFlags All = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; Predicate<string> mine = delegate(string s) { int end = s.StartsWith("<") ? s.IndexOf('>') : -1; return names.Contains(end > 1 ? s.Substring(1, end - 1) : s); };
            Action<Type> all = delegate(Type t) { foreach (MethodInfo m in t.GetMethods(All)) if (mine(m.Name) && !m.IsGenericMethodDefinition && !m.IsAbstract) try { RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { /* it is translated when it is needed */ } }; all(typeof(Ui)); foreach (Type t in typeof(Ui).GetNestedTypes(BindingFlags.NonPublic)) if (t.Name.StartsWith("<") && !t.IsGenericTypeDefinition) all(t); mine = delegate(string s) { return true; }; foreach (Type t in new Type[] { typeof(Colonnade), typeof(Sommelier) }) { all(t); foreach (Type n in t.GetNestedTypes(BindingFlags.NonPublic)) if (!n.IsGenericTypeDefinition) all(n); }
        }
        /// Each piece of the work. null means that there is nothing to do until something done elsewhere is ready.
        IEnumerable<string> Ahead__()
        {
            bool made = false; Thread t = new Thread(delegate() { try { Translate_(); } catch (Exception) { /* the same: later */ } made = true; }); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); while (!made) yield return null; Peek_(); yield return "leitura"; for (int i = 0; i < 200 && (!peekDone && !example || rig == null || checks == null); i++) yield return null; /* what is read from the disk comes by itself, and some tiles only have something to say after it */
            /* a place in the window that is never drawn: the tiles find their styles there, and are measured as they will be */ Canvas wings = new Canvas(); wings.Width = wings.Height = 0; wings.Visibility = Visibility.Hidden; wings.IsHitTestVisible = false; wings.IsEnabled = false; Grid root = Get<Grid>("Root"); root.Children.Insert(0, wings); try
            {
                double window = root.ActualWidth < 1 ? 1320 : root.ActualWidth, tall = root.ActualHeight < 1 ? 800 : root.ActualHeight, wide = Column_(window) - Colonnade.Seam - Rims_; HashSet<string> had = new HashSet<string>(); foreach (Button b in ways_.ToArray())
                {
                    /* each tile as tall as it will be in that part: another height is another drawing */ string id = (string)b.Tag; List<string[]> l = List__(id); if (l.Count == 0) continue; int cols = Colonnade.Cols(window, l.Count, false, id), rows; Colonnade.Sort(id, l, cols); List<double[]> ask = new List<double[]>(); foreach (string[] p in l) { ask.AddRange(Asks_(new List<string[]> { p }, false, wide)); yield return p[0] + " pede"; }
                    int[] home = cols < 2 || id == "mine" ? null : l.ConvertAll<int>(delegate(string[] p) { int h = Colonnade.Home(id, p[0], cols); return h < 0 ? cols - 1 : h; }).ToArray(); int most_ = Math.Min(Math.Max(1, (int)((Math.Max(300, tall - 28) - 126) / (Colonnade.Line + Colonnade.Seam))), Most_); List<Colonnade.Place> at = Colonnade.Footed_(id, ask, cols, most_, home, out rows) ?? Colonnade.Place_(ask, cols, most_, home, out rows); yield return id + " arruma"; for (int i = 0; i < l.Count; i++)
                    {
                        string[] p = l[i]; int lines = at[i].High; if (!had.Add(p[0] + lines)) continue; Leaf_ x = new Leaf_(); x.Id = p[0]; x.Name = p[1]; x.Tab = p[2]; x.Lines = lines; x.Broad = wide; x.High = Colonnade.High(lines) - Tops_; Dress_(x); x.Pulse.BeginAnimation(UIElement.OpacityProperty, null); yield return p[0] + " monta";
                        x.Cell.Width = Column_(window) - Colonnade.Seam; x.Cell.Height = Colonnade.High(lines); wings.Children.Add(x.Cell); x.Cell.ApplyTemplate(); x.Face.ApplyTemplate(); yield return p[0] + " veste"; wings.UpdateLayout(); yield return p[0] + " mede"; wings.Children.Clear();
                    }
                }
            }
            finally { root.Children.Remove(wings); }
        }
    }

    /// What is inside the menu. It is never cut by the room it is given: closing, what decides how it leaves is the menu, and not the layout.
    public sealed class Whole : StackPanel { protected override System.Windows.Media.Geometry GetLayoutClip(Size room) { return null; } }
}
