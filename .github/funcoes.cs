namespace BoxBox
{
    /// Only for the job "funcoes" of olhar.yml, never in the program: every control of a page with the name it gives to Windows, so that two versions can be compared.
    static class Funcoes_
    {
        static void Words(System.Windows.DependencyObject at, System.Text.StringBuilder s, int deep)
        {
            System.Windows.Controls.TextBlock t = at as System.Windows.Controls.TextBlock; if (t != null) { s.Append(s.Length > 0 ? ". " : "").Append(t.Text); return; } if (deep > 12) return;
            foreach (object o in System.Windows.LogicalTreeHelper.GetChildren(at)) { System.Windows.DependencyObject d = o as System.Windows.DependencyObject; if (d != null) Words(d, s, deep + 1); else if (o is string) s.Append(s.Length > 0 ? ". " : "").Append(o); }
        }
        static string Name(System.Windows.UIElement e)
        {
            string n = null; try { System.Windows.Automation.Peers.AutomationPeer p = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(e); if (p != null) n = p.GetName(); } catch (System.Exception) { }
            if (string.IsNullOrEmpty(n) || n.StartsWith("System.")) { System.Text.StringBuilder s = new System.Text.StringBuilder(); Words(e, s, 0); if (s.Length > 0) n = s.ToString(); } if (string.IsNullOrEmpty(n)) { System.Windows.FrameworkElement f = e as System.Windows.FrameworkElement; n = f == null ? "" : f.ToolTip as string ?? "#" + f.Name; } return n.Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/');
        }
        static void Walk(System.Windows.DependencyObject at, bool seen, System.Collections.Generic.HashSet<System.Windows.DependencyObject> had, System.Collections.Generic.List<string> l)
        {
            if (at == null || !had.Add(at)) return; System.Windows.UIElement e = at as System.Windows.UIElement; if (e != null && e.Visibility != System.Windows.Visibility.Visible) seen = false; string kind = at is System.Windows.Controls.Primitives.ToggleButton ? "chave" : at is System.Windows.Controls.Primitives.RepeatButton ? null : at is System.Windows.Controls.Primitives.ButtonBase ? "botao" : at is System.Windows.Controls.TextBox || at is System.Windows.Controls.PasswordBox ? "campo" : at is System.Windows.Controls.Slider ? "regua" : at is System.Windows.Controls.ComboBox ? "lista" : at is System.Windows.Controls.ListBoxItem ? "opcao" : at is System.Windows.Controls.MenuItem ? "menu" : null;
            if (kind != null && e != null) l.Add(kind + "|" + Name(e) + "|" + (seen ? "1" : "0")); System.Windows.Controls.ComboBox c = at as System.Windows.Controls.ComboBox; if (c != null) foreach (object o in c.Items) { System.Windows.Controls.ContentControl i = o as System.Windows.Controls.ContentControl; l.Add("escolha|" + Name(c) + ": " + (i == null ? o + "" : i.Content + "") + "|" + (seen ? "1" : "0")); }
            System.Windows.FrameworkElement f = at as System.Windows.FrameworkElement; if (f != null && f.ContextMenu != null) Walk(f.ContextMenu, false, had, l);
            foreach (object o in System.Windows.LogicalTreeHelper.GetChildren(at)) Walk(o as System.Windows.DependencyObject, seen, had, l); if (at is System.Windows.Media.Visual) for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(at); i++) Walk(System.Windows.Media.VisualTreeHelper.GetChild(at, i), seen, had, l);
        }
        internal static string[] All(System.Windows.DependencyObject at) { System.Collections.Generic.List<string> l = new System.Collections.Generic.List<string>(); Walk(at, true, new System.Collections.Generic.HashSet<System.Windows.DependencyObject>(), l); return l.ToArray(); }
    }
}
