using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// The window: the keyboard of the desk, big, and pressed to turn its light on and off.
    sealed partial class Ui
    {

        /// The three parts of the keyboard as an effect has them at one moment, for a picture that does not move: the colours that pass, each in its place.
        static Rgb[] Still_(EffectInfo e, EffectSettings s)
        {
            Only(); if (e.Id == "wave" || e.Id == "keys") return new Rgb[] { Rgb.Hsv(.96, .82, 1), Rgb.Hsv(.12, .9, 1), Rgb.Hsv(.52, .8, 1) }; List<Rgb> l = new List<Rgb>(); Rgb c; foreach (string x in s.Colors) if (Rgb.TryHex(x, out c)) l.Add(c); if (l.Count == 0) l.Add(Rgb.Hsv(.12, .9, 1)); return new Rgb[] { l[0], l[1 % l.Count], l[2 % l.Count] };
        }
        void WireStage()
        {
            deskShow.Add(StageKeys_); Get<ScrollViewer>("DeskPage").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) Show_(); };
        }
        /// The devices in a row over the chosen one: beside it they left the lower half of their column with nothing in it.
        void Rail_(int many)
        {
            UniformGrid rail = Get<UniformGrid>("DeskRail"); rail.Visibility = If(many > 1); rail.Columns = 0; rail.Rows = 1;
        }
        void StageKeys_()
        {
            bool off = !config.On; boardBig.ToolTip = off ? Lang.T("Toque no teclado para acender.") : Lang.T("Toque no teclado para apagar."); Get<TextBlock>("EffectName").Text = off ? Lang.T("Luz apagada") : Info.Name; Get<TextBlock>("EffectText").Text = off ? Lang.T("Toque no teclado para acender.") : Info.Description; Get<StackPanel>("LightMore").Visibility = If(!off);
            /* the effects with colours of their own fill the left side, and what is the same for all of them goes to the other one */ StackPanel card = Get<StackPanel>("LightCard"), to = Get<StackPanel>(!off && Get<StackPanel>("ColorBox").Visibility == Visibility.Visible ? "LightRight" : "LightLeft"), at = card.Parent as StackPanel; if (at != to) { at.Children.Remove(card); to.Children.Add(card); } /* with few settings of its own, how smooth it runs goes under the ones that follow, so that both sides end near each other */ StackPanel pace = Get<StackPanel>("PaceBox"), side = to.Name == "LightLeft" ? Get<StackPanel>("LightRight") : Get<StackPanel>("SpeedBox").Visibility == Visibility.Visible ? card : Get<StackPanel>("LightLeft"), was = pace.Parent as StackPanel; if (was != side) { was.Children.Remove(pace); side.Children.Add(pace); }
        }


    }
}
