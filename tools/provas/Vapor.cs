// Uma loja de mentira que atende por "Steam" e por steam://, só para as provas: começa perguntando qual conta usar e, depois, mostra a busca que pediram. Nada aqui vem da Steam de verdade.
using System; using System.IO; using System.Threading; using System.Windows; using System.Windows.Automation; using System.Windows.Controls; using System.Windows.Documents; using System.Windows.Threading;
static class Vapor
{
    static string pasta = AppDomain.CurrentDomain.BaseDirectory, pedido = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pedido.txt"), log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vapor.txt"); static void Diz(string s) { File.AppendAllText(log, DateTime.Now.ToString("HH:mm:ss.fff") + "\t" + s + "\r\n"); }
    static Window w; static bool entrou; static string busca;
    [STAThread] static void Main(string[] a)
    {
        bool um; using (Mutex m = new Mutex(true, "VaporDasProvas", out um))
        {
            if (a.Length > 0) { File.WriteAllText(pedido, a[0]); Diz("pediram " + a[0]); } if (!um) return; w = new Window(); w.Width = 900; w.Height = 600; w.WindowStartupLocation = WindowStartupLocation.CenterScreen; Mostra();
            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(200); t.Tick += delegate { if (!File.Exists(pedido)) return; string s = File.ReadAllText(pedido); File.Delete(pedido); if (entrou) busca = s; Mostra(); w.Activate(); }; t.Start(); new Application().Run(w);
        }
    }
    static void Mostra()
    {
        StackPanel p = new StackPanel(); p.Margin = new Thickness(30); if (!entrou)
        {
            w.Title = "Sign in to Steam"; TextBlock q = new TextBlock(); q.Text = "Who's playing?"; q.FontSize = 26; p.Children.Add(q); foreach (string n in new string[] { "Marina", "Rafa" }) { string conta = n; Button b = new Button(); b.Content = n; b.Width = 200; b.Height = 60; b.Margin = new Thickness(0, 20, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; b.Click += delegate { Diz("entrou " + conta); entrou = true; Mostra(); }; p.Children.Add(b); }
        }
        else
        {
            w.Title = "Steam"; TextBlock l = new TextBlock(); l.Text = "LOJA"; l.FontSize = 22; p.Children.Add(l); int i = (busca ?? "").IndexOf("?term="); if (i >= 0)
            {
                string end = busca.Substring(busca.IndexOf("https://")); TextBlock e = new TextBlock(); e.Text = end; p.Children.Add(e); string nome = Uri.UnescapeDataString(busca.Substring(i + 6)).Replace('+', ' '); nome = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(nome); Diz("mostrou " + nome);
                foreach (string x in new string[] { nome, "Trem das Onze Luas" }) { TextBlock r = new TextBlock(); r.FontSize = 16; r.Margin = new Thickness(0, 16, 0, 0); r.Inlines.Add(new Hyperlink(new Run(x + " 12 Dec, 2025 R$ 19,99"))); p.Children.Add(r); TextBlock t = new TextBlock(); t.Text = x; p.Children.Add(t); }
            }
        }
        w.Content = p;
    }
}
