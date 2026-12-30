// A small window for windows_de_verdade.rs, that compiles it with the compiler that comes with Windows: caderno.exe "Caderno da Ana" 60. With one word more there is no password in it: "aberto", "menu" with one of the old menus, "conversa" to write to somebody, "pasta" with something that is taken to another program, "gaveta" where it is dropped.
using System;
using System.Drawing;
using System.Windows.Forms;

static class Caderno
{
    static T Put<T>(Form f, T c, string name, int x, int y, int w, int h) where T : Control
    {
        c.AccessibleName = name; c.SetBounds(x, y, w, h); f.Controls.Add(c); return c;
    }

    static Button Press(Form f, string name, int x, int y, EventHandler act)
    {
        Button b = Put(f, new Button(), name, x, y, 110, 28); b.FlatStyle = FlatStyle.System; b.Text = name; b.Click += act; return b;
    }

    /// A box that has to be closed before anything else of the window works.
    static void Ask(Form f, string title, string yes)
    {
        using (Form q = new Form())
        {
            q.Text = title; q.ClientSize = new Size(260, 90); q.StartPosition = FormStartPosition.CenterParent;
            Press(q, yes, 20, 30, delegate { q.Close(); }); q.ShowDialog(f);
        }
    }

    /// A conversation, as in the lists of the laboratory: a message that is written, sent and said to be sent.
    static void Talk(Form f, Label says)
    {
        int y = 20; foreach (string s in new string[] { "Ana", "Oi, tudo bem?", "Que horas você chega?" }) { Label l = new Label(); l.Text = s; l.SetBounds(20, y, 400, 24); f.Controls.Add(l); y += 30; }
        Label sent = new Label(); sent.SetBounds(20, y, 400, 24); f.Controls.Add(sent); TextBox message = Put(f, new TextBox(), "Mensagem", 20, 300, 300, 24); Button send = null, back = null;
        send = Press(f, "Enviar", 20, 340, delegate { sent.Text = message.Text; says.Text = "Enviada agora"; message.Text = ""; send.Visible = back.Visible = false; }); back = Press(f, "Voltar", 150, 340, delegate { });
    }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Form f = new Form(); f.Text = args.Length > 0 ? args[0] : "Lua Torta"; f.ClientSize = new Size(480, 420); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(args.Length > 1 ? int.Parse(args[1]) : 60, 40);
        Label says = new Label(); says.Text = "Nada ainda"; says.SetBounds(20, 385, 440, 24); f.Controls.Add(says); string kind = args.Length > 2 ? args[2] : "";
        if (kind == "conversa") { Talk(f, says); Application.Run(f); return; }
        if (kind == "menu")
        {
            // The one that Windows itself draws, and that only answers after what it opened is closed.
            MainMenu old = new MainMenu(); MenuItem more = old.MenuItems.Add("Opções"); more.MenuItems.Add("Girar", delegate { Ask(f, "Girar mesmo?", "Gira"); says.Text = "Girou"; }); more.MenuItems.Add("Parar", delegate { says.Text = "Parou"; }); f.Menu = old;
        }
        Put(f, new TextBox(), "Nome", 20, 20, 200, 24).Text = "Leo";
        if (args.Length < 3) { TextBox key = Put(f, new TextBox(), "Chave", 240, 20, 200, 24); key.UseSystemPasswordChar = true; key.Text = "segredo-da-ana"; }
        TextBox long_ = Put(f, new TextBox(), "Recado", 20, 60, 300, 60); long_.Multiline = true; long_.AcceptsReturn = true;
        CheckBox box = Put(f, new CheckBox(), "Fixar", 340, 60, 110, 24); box.FlatStyle = FlatStyle.System; box.Text = "Fixar";
        // Over the middle of the window, where the wheel turns.
        ListBox list = Put(f, new ListBox(), "Lista", 20, 140, 440, 180); for (int i = 1; i <= 80; i++) list.Items.Add("Linha " + i);
        ContextMenuStrip menu = new ContextMenuStrip(); menu.Items.Add("Renomear", null, delegate { says.Text = "Renomeou"; }); list.ContextMenuStrip = menu;
        // What is taken to the box with the button down, a place to draw on, and a button that notices the mouse over it.
        Label piece = new Label(), into = new Label(); piece.Text = "Peça"; piece.SetBounds(340, 86, 50, 20); into.Text = "Caixa"; into.SetBounds(410, 86, 50, 20); f.Controls.Add(piece); f.Controls.Add(into);
        if (kind == "pasta") piece.MouseDown += delegate { says.Text = piece.DoDragDrop("bilhete", DragDropEffects.Copy) == DragDropEffects.Copy ? "Peça levada" : "Peça voltou"; };
        if (kind == "gaveta") { into.AllowDrop = true; into.DragEnter += delegate(object o, DragEventArgs e) { e.Effect = DragDropEffects.Copy; says.Text = "Chegou"; };
            // What fails in here is not said to anybody: the other program is only told that it was taken.
            into.DragDrop += delegate(object o, DragEventArgs e) { says.Text = "Soltou"; try { says.Text = "Recebeu " + e.Data.GetData(DataFormats.UnicodeText); } catch (Exception x) { says.Text = "Não leu: " + x.Message; } }; }
        int moves = 0; piece.MouseDown += delegate { moves = 0; }; piece.MouseMove += delegate { moves++; };
        if (kind != "pasta") piece.MouseUp += delegate(object o, MouseEventArgs e) { says.Text = moves > 4 && into.ClientRectangle.Contains(into.PointToClient(piece.PointToScreen(e.Location))) ? "Guardou" : "Soltou fora"; };
        f.MouseDown += delegate { moves = 0; }; f.MouseMove += delegate { moves++; }; f.MouseUp += delegate { says.Text = moves > 4 ? "Traçou" : "Só clicou"; };
        Press(f, "Dica", 340, 110, delegate { }).MouseEnter += delegate { says.Text = "Passou"; };
        int sums = 0; Press(f, "Somar", 20, 340, delegate { says.Text = "Somas: " + ++sums; });
        Press(f, "Perguntar", 150, 340, delegate
        {
            Ask(f, "Quer mesmo?", "Quero"); says.Text = "Ana quis";
        });
        Application.Run(f);
    }
}
