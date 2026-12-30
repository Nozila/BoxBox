using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// Where the live screen is allowed, and for which phones it does not ask.
    sealed partial class Ui
    {
        FrameworkElement LiveBox()
        {
            CheckBox main = Switch_(Lang.T("Usar este computador pelo celular"), false, delegate { bool v = !Phones_.Door.Live; LiveSet(v, delegate(Phones x) { x.Door.Live = v; }); }); StackPanel all = new StackPanel(), rows_ = new StackPanel(); all.Children.Add(Line(Lang.T("Usar este computador pelo celular"), Lang.T("Tela ao vivo, mouse e teclado. Cada vez que um celular pede, a pergunta aparece aqui, e um aviso fica na tela enquanto alguém estiver vendo."), main));
            CheckBox loud = Switch_(Lang.T("Ouvir o som do computador pelo celular"), false, delegate { bool v = !Phones_.Door.Sound; LiveSet(v, delegate(Phones x) { x.Door.Sound = v; }); }); FrameworkElement hear = Line(Lang.T("Ouvir o som do computador pelo celular"), Lang.T("Só durante a tela ao vivo, e só depois que tocarem em Som no celular. Inclui a voz de quem fala com você em chamadas. O microfone nunca vai."), loud); all.Children.Add(hear);
            CheckBox near_ = Switch_(Lang.T("Falar direto com o celular"), false, delegate { bool v = !Phones_.Door.Straight; LiveSet(v, delegate(Phones x) { x.Door.Straight = v; }); }); FrameworkElement direct = Line(Lang.T("Falar direto com o celular"), Lang.T("Quando a rede deixa, tudo passa a ir de um para o outro sem o carteiro no meio: menos atraso. Quando não deixa, continua pelo carteiro. Para se acharem, os dois perguntam o próprio endereço na internet a um serviço gratuito da Cloudflare, que não recebe mais nada."), near_); all.Children.Add(direct);
            CheckBox call_ = Switch_(Lang.T("Acordar os computadores da casa pelo celular"), false, delegate { bool v = !Phones_.Door.Wake; LiveSet(v, delegate(Phones x) { x.Door.Wake = v; }); }); FrameworkElement wakes = Line(Lang.T("Acordar os computadores da casa pelo celular"), Lang.T("Ligue isto em dois computadores com o Box Box. Quando um dorme, o celular pede e o outro o chama pela rede da casa. O celular passa a guardar o endereço físico da placa de rede. Só acorda se a placa e a BIOS de quem dorme deixarem, e funciona melhor pelo cabo."), call_); all.Children.Add(wakes);
            all.Children.Add(rows_); assistShow.Add(delegate
            {
                Door d = Phones_.Door; main.IsChecked = d.Live; loud.IsChecked = d.Sound; hear.Visibility = If(d.Live); near_.IsChecked = d.Straight; direct.Visibility = wakes.Visibility = If(!string.IsNullOrEmpty(d.Relay)); call_.IsChecked = d.Wake; all.Visibility = If(d.On && d.Guests.Count > 0); Glide.Clear(rows_); if (!d.Live && !d.Files) return; foreach (Guest g in d.Guests) { string print = g.Print; bool on = g.Trust; rows_.Children.Add(Item(Lang.T("Entrar sem perguntar: ") + g.Who, "", on ? Lang.T("Quem estiver com esse celular desbloqueado entra direto. O aviso na tela continua.") : Lang.T("Só pode ser ligado com a tela ao vivo encerrada."), null, Switch_(Lang.T("Entrar sem perguntar: ") + g.Who, on, delegate { LiveSet(!on, delegate(Phones x) { foreach (Guest y in x.Door.Guests) if (y.Print == print) y.Trust = !on; }); }))); }
            }); all.Children.Add(FilesBox()); return all;
        }
        /// The invitation that another Box Box shows, when it can be opened here: a protected page and the three parts of the code. Nothing else is ever handed to the browser.
        internal static string Invited(string s) { System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match((s ?? "").Trim(), @"^https://[A-Za-z0-9.-]{3,200}(?::\d{1,5})?(?:/[\w./-]{0,100})?#n=[\w-]{43}\.[\w-]{22}\.[\w.:/-]{3,200}$"); return m.Success ? m.Value : null; }
        /// From here to another computer. The page does everything, with the same questions and the same locks that a phone finds there.
        FrameworkElement OtherBox()
        {
            TextBox link_ = new TextBox(); link_.MaxLength = 600; link_.MinWidth = 260; System.Windows.Automation.AutomationProperties.SetName(link_, Lang.T("Convite do outro computador")); TextBlock said = Word(delegate { return otherNote; }, null); Button go = Act(Lang.T("Abrir"), delegate { if (example) return; string to = Invited(link_.Text); otherNote = to == null ? Lang.T("Esse convite não serve. No outro computador, abra Ajustes, Conexões e copie o convite inteiro, que começa com https.") : Lang.T("Abri no navegador. Confirme no outro computador."); if (to != null) { try { using (System.Diagnostics.Process.Start(to)) { } link_.Text = ""; } catch (System.ComponentModel.Win32Exception) { otherNote = Lang.T("O Windows não abriu o navegador."); } } ShowAssist(); }); go.Margin = new Thickness(8, 0, 0, 0);
            DockPanel row = new DockPanel(); DockPanel.SetDock(go, Dock.Right); row.Children.Add(go); row.Children.Add(Hinted(link_, "https://mesa-da-marina.exemplo.com/#n=…")); StackPanel all = new StackPanel(); TextBlock how_ = Small(Lang.T("Cole o convite que o Box Box de lá mostra. A tela, os arquivos e o som abrem no navegador, com as permissões de lá.")); how_.TextWrapping = TextWrapping.Wrap; how_.Margin = new Thickness(0, 2, 0, 10); all.Children.Add(how_); all.Children.Add(row); all.Children.Add(said); link_.MaxWidth = 620; all.Margin = new Thickness(0, 0, 0, 14); return all;
        }
        string otherNote;
        /// The one folder that a phone can reach, and how big a file may be.
        FrameworkElement FilesBox()
        {
            StackPanel all = new StackPanel(), more = new StackPanel(); CheckBox main = Switch_(Lang.T("Trocar arquivos com o celular"), false, delegate { bool v = !Phones_.Door.Files; LiveSet(v, delegate(Phones x) { x.Door.Files = v; }); }); all.Children.Add(Line(Lang.T("Trocar arquivos com o celular"), Lang.T("Manda e recebe arquivos por uma única pasta. A pergunta aparece aqui, e nada do que chega é aberto sozinho."), main)); all.Children.Add(more);
            Button pick = Act(Lang.T("Escolher"), delegate { if (example) return; if (!Sill.Hand()) { LiveSet(true, delegate { }); return; } using (System.Windows.Forms.FolderBrowserDialog f = new System.Windows.Forms.FolderBrowserDialog()) { f.Description = Lang.T("A pasta que o celular pode ver e onde caem os arquivos que ele manda."); f.SelectedPath = Satchel.Folder(Phones_.Door); if (f.ShowDialog() == System.Windows.Forms.DialogResult.OK) { string to = f.SelectedPath; if (to.Length < 4) { phoneNote = Lang.T("Escolha uma pasta, não o disco inteiro."); ShowAssist(); return; } PhoneSet(delegate(Phones x) { x.Door.Folder = to; }); } } });
            Button open = Act(Lang.T("Abrir"), delegate { if (example) return; try { string to = Satchel.Folder(Phones_.Door); System.IO.Directory.CreateDirectory(to); Open(to); } catch (System.IO.IOException) { Fail_(Lang.T("Não consegui criar a pasta dos arquivos.")); } catch (UnauthorizedAccessException) { Fail_(Lang.T("O Windows não deixou criar a pasta dos arquivos.")); } });
            StackPanel two = new StackPanel(); two.Orientation = Orientation.Horizontal; open.Margin = new Thickness(0, 0, 8, 0); two.Children.Add(open); two.Children.Add(pick); more.Children.Add(Live_(Lang.T("Pasta do celular"), delegate { return example ? "Downloads\\Box Box" : Satchel.Folder(Phones_.Door) + Lang.T(". Coloque aqui o que quer pegar no celular."); }, two)); int[] sizes = { 100, 500, 2000 };
            more.Children.Add(Live_(Lang.T("Maior arquivo que o celular pode mandar"), delegate { return Lang.T("Também para sozinho se faltar espaço no disco."); }, Segments(new string[] { "100 MB", "500 MB", "2 GB" }, delegate { return Math.Max(0, Array.IndexOf(sizes, Phones_.Door.FileMost)); }, delegate(int v) { LiveSet(sizes[v] > Phones_.Door.FileMost, delegate(Phones x) { x.Door.FileMost = sizes[v]; }); }))); assistShow.Add(delegate { Door d = Phones_.Door; main.IsChecked = d.Files; all.Visibility = If(d.On && d.Guests.Count > 0); more.Visibility = If(d.Files); }); return all;
        }
        /// Closing is for anybody. Opening is only for a real hand at this computer.
        void LiveSet(bool opens, Action<Phones> change) { if (opens && !example && !Sill.Hand()) { phoneNote = Lang.T("Isso só se liga com o mouse ou o teclado deste computador."); ShowAssist(); return; } PhoneSet(change); }
    }
}
