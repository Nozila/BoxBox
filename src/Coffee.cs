using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// The cup beside the name. It never calls attention to itself, and nothing opens outside the program before a yes.
    sealed partial class Ui
    {
        const string Tip_ = "https://buymeacoffee.com/vess", Small_ = "https://buymeacoffee.com/widget/page/vess"; // the second is the short page they make for being shown inside other things
        /// Edge comes with Windows and shows a page in a small window of its own, with no tabs. The old engine that .NET has would not run a payment page well. null: not on this computer.
        static string Edge_() { foreach (Microsoft.Win32.RegistryKey root in new Microsoft.Win32.RegistryKey[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser }) try { using (Microsoft.Win32.RegistryKey k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe")) { string f = k == null ? null : k.GetValue(null) as string; if (f != null && System.IO.File.Exists(f = f.Trim('"'))) return f; } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } return null; }
        static bool Window_(string edge) { try { System.Diagnostics.Process p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(edge, "--app=" + Small_ + " --window-size=460,760") { UseShellExecute = false }); if (p != null) p.Dispose(); return true; } catch (System.ComponentModel.Win32Exception) { return false; } }
        bool cupOpen; Button cup, asker;
        internal void Coffee(bool open)
        {
            Grid root = Get<Grid>("CoffeeAt"); if (open) root.Children.Clear(); bool was = cupOpen; cupOpen = open; Glide.Show(root, open, 0, root.Children.Clear); if (cup != null) CupLit_(open); if (!open) { if (was && !Staged && asker != null) asker.Focus(); return; } Close_();
            Border away = new Border(); away.Background = Brushes.Transparent; away.MouseLeftButtonDown += delegate { Coffee(false); }; root.Children.Add(away);
            Border card = new Border(); card.SetResourceReference(Border.BackgroundProperty, "Menu"); card.SetResourceReference(Border.BorderBrushProperty, "CardEdge"); card.BorderThickness = new Thickness(1); card.CornerRadius = new CornerRadius(18); card.Padding = new Thickness(22, 20, 22, 20); card.Width = 340; card.HorizontalAlignment = HorizontalAlignment.Center; card.VerticalAlignment = VerticalAlignment.Top; card.Margin = new Thickness(18, 82, 18, 14); card.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Direction = 270, Opacity = .35 }; KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle); AutomationProperties.SetName(card, Lang.T("Pagar um café?"));
            StackPanel all = new StackPanel(); all.Children.Add(Face_(52, Mood.Waiting, 9, null));
            TextBlock title = new TextBlock(); title.Text = Lang.T("Pagar um café?"); title.FontSize = 20; title.FontWeight = FontWeights.SemiBold; title.Margin = new Thickness(0, 14, 0, 4); all.Children.Add(title); TextBlock t = Small(Lang.T("O Box Box é grátis e continua grátis, com ou sem café. O pagamento é na página do Buy Me a Coffee.")); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; all.Children.Add(t);
            StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(0, 18, 0, 0); string edge = Staged ? "" : Edge_(); if (edge != null) { Button here = Act(Lang.T("Abrir aqui"), delegate { Coffee(false); if (!example && !Window_(edge)) Open(Tip_); }); here.ToolTip = Lang.T("Em uma janela pequena, sem abas"); here.Style = (Style)Window.Resources["Primary"]; here.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(here); } Button yes = Act(Lang.T("Abrir no navegador"), delegate { Coffee(false); if (!example) Open(Tip_); }); if (edge == null) yes.Style = (Style)Window.Resources["Primary"]; row.Children.Add(yes); all.Children.Add(row); Button no = Tiny("\uE711", Lang.T("Agora não"), true, delegate { Coffee(false); }); Grid whole = new Grid(); whole.Children.Add(all); no.HorizontalAlignment = HorizontalAlignment.Right; no.VerticalAlignment = VerticalAlignment.Top; no.Margin = new Thickness(0, -6, -8, 0); whole.Children.Add(no); card.Child = whole; root.Children.Add(card); if (!Staged) { no.Focus(); Glide.Come(card, 0, -Glide.Step, 0, Glide.Calm); }
        }
        void CupLit_(bool on) { Get<StackPanel>("CupWords").SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, on ? "Text" : "SoftText"); }
        void WireCoffee()
        {
            cup = Get<Button>("Cup"); cup.Click += delegate { asker = cup; Coffee(!cupOpen); }; cup.MouseEnter += delegate { CupLit_(true); }; cup.MouseLeave += delegate { CupLit_(cupOpen || cup.IsKeyboardFocused); }; cup.GotKeyboardFocus += delegate { CupLit_(true); }; cup.LostKeyboardFocus += delegate { CupLit_(cupOpen); }; Get<DockPanel>("Foot").SizeChanged += delegate(object o, SizeChangedEventArgs e) { Get<TextBlock>("CupSays").Visibility = If(e.NewSize.Width >= 440); }; /* in the narrow panel the search needs the room more */ Get<Button>("Coffee").Click += delegate { asker = Get<Button>("Coffee"); Coffee(true); };
            Window.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (cupOpen && e.Key == System.Windows.Input.Key.Escape) { Coffee(false); e.Handled = true; } };
        }
    }
}
