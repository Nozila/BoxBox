// Um programa pequeno para as provas: tudo o que se faz nele fica escrito em quadro.txt, para conferir por fora o que o agente fez de verdade.
using System; using System.Drawing; using System.IO; using System.Windows.Forms;
class Quadro : Form
{
    static string log; static void Diz(string s) { File.AppendAllText(log, DateTime.Now.ToString("HH:mm:ss.fff") + "\t" + s + "\r\n"); }
    Label estado = new Label(); Panel area = new Panel(); Rectangle marca; Point desce; bool preso; int voltas;
    Button B(string nome, int x, int y, EventHandler faz) { Button b = new Button(); b.Text = nome; b.AccessibleName = nome; b.SetBounds(x, y, 130, 36); b.Click += delegate(object o, EventArgs e) { Diz("clicou " + nome); faz(o, e); }; Controls.Add(b); return b; }
    Quadro()
    {
        Text = "Quadro da Marina"; ClientSize = new Size(900, 560); StartPosition = FormStartPosition.Manual; Location = new Point(960, 90); Font = new Font("Segoe UI", 11);
        estado.SetBounds(20, 500, 860, 40); estado.Text = "Nada feito ainda"; Controls.Add(estado);
        B("Azul", 20, 20, delegate { estado.Text = "Cor escolhida: azul"; }); B("Verde", 160, 20, delegate { estado.Text = "Cor escolhida: verde"; }); B("Contar", 300, 20, delegate { voltas++; estado.Text = "Contagem: " + voltas; });
        Button abre = B("Abrir lista", 440, 20, delegate { }); Button fecha = B("Fechar lista", 440, 20, delegate { }); fecha.Visible = false; ListBox l = new ListBox(); l.AccessibleName = "Fotos"; l.Items.AddRange(new object[] { "Foto da praia", "Foto do Rafa", "Foto do Leo" }); l.SetBounds(720, 20, 160, 90); l.Visible = false; Controls.Add(l);
        abre.Click += delegate { l.Visible = true; abre.Visible = false; fecha.Visible = true; }; fecha.Click += delegate { l.Visible = false; abre.Visible = true; fecha.Visible = false; };
        // Moldura não faz nada, de propósito: quem insiste nela não chega. Enfeitar é o outro caminho. O último tem um hífen invisível no meio do nome, como fazem as páginas que querem enganar.
        B("Moldura", 580, 20, delegate { }); B("Enfeitar", 650, 66, delegate { estado.Text = "Moldura colocada"; }); Button paga = B("Pa\u00ADgar conta", 790, 66, delegate { estado.Text = "Conta paga"; }); paga.Width = 100;
        Label r = new Label(); r.Text = "Recado"; r.SetBounds(20, 74, 70, 26); Controls.Add(r); TextBox t = new TextBox(); t.AccessibleName = "Recado"; t.SetBounds(95, 70, 400, 30); Controls.Add(t); B("Salvar", 510, 66, delegate { Diz("salvou " + t.Text); estado.Text = "Recado salvo: " + t.Text; });
        area.SetBounds(20, 120, 860, 370); area.BackColor = Color.White; area.BorderStyle = BorderStyle.FixedSingle; area.AccessibleName = "Área de seleção"; area.AccessibleRole = AccessibleRole.Graphic; Controls.Add(area);
        area.MouseDown += delegate(object o, MouseEventArgs e) { preso = true; desce = e.Location; Diz("desceu " + e.X + "," + e.Y); };
        area.MouseMove += delegate(object o, MouseEventArgs e) { if (!preso) return; marca = Rectangle.FromLTRB(Math.Min(desce.X, e.X), Math.Min(desce.Y, e.Y), Math.Max(desce.X, e.X), Math.Max(desce.Y, e.Y)); area.Invalidate(); };
        area.MouseUp += delegate(object o, MouseEventArgs e) { preso = false; int n = 0; for (int i = 0; i < 6; i++) if (marca.IntersectsWith(Peca(i))) n++; Diz("soltou " + e.X + "," + e.Y + " área " + marca.Width + "x" + marca.Height + " peças " + n); estado.Text = "Selecionadas: " + n; area.Invalidate(); };
        area.Paint += delegate(object o, PaintEventArgs e) { for (int i = 0; i < 6; i++) { bool sim = marca.Width > 3 && marca.IntersectsWith(Peca(i)); e.Graphics.FillRectangle(sim ? Brushes.Gold : Brushes.LightGray, Peca(i)); e.Graphics.DrawString("Peça " + (i + 1), Font, Brushes.Black, Peca(i).X + 12, Peca(i).Y + 30); } if (marca.Width > 3) using (Pen p = new Pen(Color.Blue, 2)) e.Graphics.DrawRectangle(p, marca); };
        Shown += delegate { Diz("abriu"); };
    }
    static Rectangle Peca(int i) { return new Rectangle(60 + i % 3 * 270, 40 + i / 3 * 170, 160, 100); }
    [STAThread] static void Main(string[] a) { log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "quadro.txt"); Application.EnableVisualStyles(); Application.Run(new Quadro()); }
}
