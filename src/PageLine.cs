using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;

namespace BoxBox
{
    /// The thin line under the menu: the names of the pages of the part that is open, each one click away. It is turned off until the person says yes to it.
    sealed partial class Ui
    {
        internal static bool Line_On; /// Only the pictures set it.
        internal const double Line_high = 24; StackPanel line_; string lineFor_; static ControlTemplate lineLook_;
        /// How much lower the pages start, so that nothing passes behind the line.
        static double Line_room { get { return Line_On ? Line_high : 0; } }
        string PageHere_ { get { return page == "settings" ? "#" + part : page; } }
        void PageLine_()
        {
            if (!Line_On) return; if (line_ == null)
            {
                line_ = new StackPanel(); line_.Orientation = Orientation.Horizontal; line_.HorizontalAlignment = HorizontalAlignment.Center; line_.VerticalAlignment = VerticalAlignment.Top; line_.Height = Line_high; line_.Margin = new Thickness(0, 72, 0, 0); KeyboardNavigation.SetTabNavigation(line_, KeyboardNavigationMode.Once); KeyboardNavigation.SetDirectionalNavigation(line_, KeyboardNavigationMode.Cycle); System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(line_, true);
                Grid root = Get<Grid>("Root"); FrameworkElement shade = Get<FrameworkElement>("Shade"); if (Grid.GetRowSpan(shade) > 1) Grid.SetRowSpan(line_, Grid.GetRowSpan(shade)); root.Children.Insert(root.Children.IndexOf(shade), line_); /* the big menu and its shade go over it */
            }
            bool big = (part_ ?? soon_) != null; line_.Visibility = big ? Visibility.Hidden : Visibility.Visible; /* the big menu shows the same pages, with more: never the two at once */ if (big) return;
            string tab = TabOf(page), now = tab, at = PageHere_; List<string[]> l = Under(tab); foreach (string[] p in l) now += "|" + p[0] + p[1]; if (now != lineFor_)
            {
                lineFor_ = now; line_.Children.Clear(); foreach (string[] p in l)
                {
                    string id = p[0]; Button b = new Button(); b.Tag = id; b.Content = p[1]; b.FontSize = 13; b.Cursor = Cursors.Hand; b.Padding = new Thickness(8, 0, 8, 0); b.SetResourceReference(FrameworkElement.FocusVisualStyleProperty, "Focus"); AutomationProperties.SetName(b, p[1]); b.Template = lineLook_ ?? (lineLook_ = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"Button\"><Grid Background=\"Transparent\"><ContentPresenter Margin=\"{TemplateBinding Padding}\" VerticalAlignment=\"Center\"/><Border x:Name=\"m\" Height=\"2\" CornerRadius=\"1\" Margin=\"{TemplateBinding Padding}\" VerticalAlignment=\"Bottom\" Background=\"{TemplateBinding BorderBrush}\"/></Grid></ControlTemplate>"));
                    b.MouseEnter += delegate { b.SetResourceReference(Control.ForegroundProperty, "Text"); }; b.MouseLeave += delegate { LineInk_(b); }; b.Click += delegate { bool held = b.IsKeyboardFocused; To_(id); PageLine_(); if (held) b.Focus(); }; line_.Children.Add(b);
                }
            }
            foreach (Button b in line_.Children) LineInk_(b);
        }
        /// The page that is open is the only one in the strong ink, with the mark under it.
        void LineInk_(Button b) { bool on = (string)b.Tag == PageHere_; b.SetResourceReference(Control.ForegroundProperty, on || b.IsMouseOver ? "Text" : "SoftText"); b.SetResourceReference(Control.BorderBrushProperty, on ? "Accent" : "Clear"); AutomationProperties.SetItemStatus(b, on ? Lang.T("selecionada") : ""); KeyboardNavigation.SetTabIndex(b, on ? 0 : 1); }
    }
}
