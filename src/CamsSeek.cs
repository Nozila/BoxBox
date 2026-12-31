using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// A camera of the house, with the ring of light around its lens: dark while nothing goes on, breathing while the network is searched, still when one was found.
    public sealed class Cam3 : Solid
    {
        readonly SolidColorBrush ring = new SolidColorBrush(); bool up; public Cam3() : base(1) { Put("base", "cam", null, 1); Put("luz", "cam-luz", ring, 0); }
        internal void Lit(Color c, double much) { ring.Color = c; Show("luz", much); }
        /// One more half of a breath.
        internal void Breathe(Color c) { up = !up; Lit(c, !Glide.On || up ? .95 : .3); }
    }

    /// The window: the way to put a camera without knowing anything about it. The program looks at the network when it is asked to, shows the ones that answered, and only the password of the camera is missing.
    /// No password is ever tried that the person did not type. Who has the address goes by the other door.
    sealed partial class Ui
    {
        bool camHand, camAsk, camSeeking, camSought; string camSeekBad, camPick; Cam3 camLens; TextBlock camPart; Action<double> camBar;
        Color CamInk_ { get { return Face.Of(Palette.Get(config.Palette).For(true).Accent); } }
        /// The cameras that answered in this network and are not in the list yet: the sure ones first.
        internal static List<Thing> Unput_(Lan w, Cams have) { List<Thing> l = w == null ? new List<Thing>() : w.All.FindAll(delegate(Thing t) { return t.Here && (t.Kind == "camera" || t.Kind == "maybe") && !have.All.Exists(delegate(Cam c) { return c.Ip == t.Ip; }); }); l.Sort(delegate(Thing a, Thing b) { int k = (a.Kind == "camera" ? 0 : 1) - (b.Kind == "camera" ? 0 : 1); return k != 0 ? k : string.CompareOrdinal(a.Ip, b.Ip); }); return l; }
        /// The user most cameras come with, only written in the field for the person to see and change. The ones that ask for an account made in their application get nothing.
        internal static string CamUser_(Thing t) { string b = ((t.Brand ?? "") + " " + (t.Model ?? "") + " " + (t.Name ?? "")).ToLowerInvariant(); return b.Contains("tp-link") || b.Contains("tapo") || b.Contains("xiaomi") || b.Contains("ezviz") ? "" : "admin"; }
        string SeekKey_ { get { return "|" + camHand + camAsk + camSeeking + camSought + camSeekBad + "|" + camPick + "|" + (example ? 0 : Lan.Stamp); } }
        void CamSeek_(bool open)
        {
            if (example || camSeeking) return; camAsk = false; camSeekBad = null; camPick = null; camNote = null; if (Lan.Busy) { camSeekBad = Lang.T("Já estou olhando a rede."); CamsFill(); return; } camSeeking = true; CamsFill();
            Behind_(delegate { List<Thing> news; string bad = Lan.Run(delegate { return link.Stats.Game != null; }, open, out news); Window.Dispatcher.BeginInvoke(new Action(delegate { camSeeking = false; camAsk = bad == Lan.Public; camSeekBad = camAsk ? null : bad; camSought = bad == null; lan = null; CamsFill(); })); }, delegate(string say) { camSeeking = false; camSeekBad = say; CamsFill(); });
        }
        /// While it looks: how much is done, and the light that breathes.
        void SeekBeat_() { if (camLens == null || !camSeeking) return; if (camPart != null) camPart.Text = Lan.Done + "%"; if (camBar != null) camBar(Lan.Done / 100.0); camLens.Breathe(CamInk_); }
        void Seeker_(StackPanel to, double wide)
        {
            if (example && focus_ != null) { camSeeking = focus_ == "procura"; camSought = focus_ == "achou" || focus_ == "senha" || focus_ == "ninguem"; camAsk = focus_ == "publica"; camHand = focus_ == "endereco"; if (focus_ == "parou") camSeekBad = Lang.T("Com um jogo aberto eu não olho a rede. Tente quando fechar."); if (focus_ == "senha") { camPick = "192.168.0.21"; camNote = Lang.T("A câmera não aceitou o usuário ou a senha."); } }
            Lan w = example ? focus_ == "achou" || focus_ == "senha" ? SampleHunt_() : new Lan() : Lan.Now; List<Thing> l = Unput_(w, cams); if (camAt != null && !camHand) { if (l.Exists(delegate(Thing t) { return t.Ip == camAt; })) camPick = camAt; else camHand = true; }
            if (camHand) { StackPanel f = new StackPanel(); NewCam(f); Border form = (Border)Loosen_(f)[0]; form.MaxWidth = 640; form.HorizontalAlignment = wide > 660 ? HorizontalAlignment.Left : HorizontalAlignment.Stretch; if (wide > 660) form.Width = 640; Put_(to, form); return; }
            if (camPick == null && l.Count == 1) camPick = l[0].Ip; bool found = l.Count > 0 && !camSeeking && !camAsk, side = wide > 720; double see = side ? found ? 250 : 320 : 190; Grid g = new Grid(); StackPanel say = new StackPanel(); say.VerticalAlignment = VerticalAlignment.Center; if (side) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(see + 26) }); g.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(say, 1); } else { g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition()); Grid.SetRow(say, 1); }
            if (camLens == null) camLens = new Cam3(); Panel was = camLens.Parent as Panel; if (was != null) was.Children.Remove(camLens); camLens.Width = camLens.Height = see; camLens.HorizontalAlignment = HorizontalAlignment.Center; camLens.VerticalAlignment = found ? VerticalAlignment.Top : VerticalAlignment.Center; camLens.Margin = side ? new Thickness(-6, -8, 20, -10) : new Thickness(0, -10, 0, 4); camLens.Lit(CamInk_, camSeeking || found ? .95 : 0); g.Children.Add(camLens); g.Children.Add(say); camPart = null; camBar = null;
            Action<string, string> words = delegate(string title, string text) { TextBlock t = Large_(title, 24); t.TextWrapping = TextWrapping.Wrap; say.Children.Add(t); if (text == null) return; TextBlock n = Small(text); n.TextWrapping = TextWrapping.Wrap; n.LineHeight = 20; n.MaxWidth = 560; n.HorizontalAlignment = HorizontalAlignment.Left; n.Margin = new Thickness(0, 6, 0, 0); say.Children.Add(n); }; Button hand = Act(Lang.T("Já sei o endereço"), delegate { camHand = true; camAt = camDoor = camName = camNote = null; CamsFill(); }), quit = cams.All.Count == 0 ? null : Act(Lang.T("Cancelar"), delegate { camNew = false; camNote = camPick = null; Focus_(); CamsFill(); });
            Action<Button> ways = delegate(Button first) { List<FrameworkElement> all = new List<FrameworkElement>(); if (first != null) all.Add(first); all.Add(hand); if (quit != null) all.Add(quit); StackPanel s = Side(all.ToArray()); s.HorizontalAlignment = HorizontalAlignment.Left; s.Margin = new Thickness(0, 18, 0, 0); say.Children.Add(s); };
            if (camSeeking)
            {
                words(Lang.T("Procurando câmeras na sua rede"), Lang.T("Um ou dois minutos. Pode sair desta página, que eu continuo.")); int done = example ? 42 : Lan.Done; DockPanel d = new DockPanel(); d.MaxWidth = 460; d.HorizontalAlignment = HorizontalAlignment.Left; d.Width = Math.Min(460, Math.Max(200, wide - (side ? see + 90 : 60))); d.Margin = new Thickness(0, 18, 0, 0); camPart = Label_(done + "%", 15); camPart.Width = 48; camPart.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(camPart); Border bar = Bar_(out camBar); bar.VerticalAlignment = VerticalAlignment.Center; camBar(done / 100.0); d.Children.Add(bar); say.Children.Add(d); Button stop = Act(Lang.T("Parar"), delegate { if (!example) Lan.Stop = true; }); stop.HorizontalAlignment = HorizontalAlignment.Left; stop.Margin = new Thickness(0, 18, 0, 0); say.Children.Add(stop);
            }
            else if (camAsk) { words(Lang.T("Esta rede é sua?"), Lan.Public); ways(Strong_(Lang.T("É a minha rede, pode olhar"), delegate { CamSeek_(true); })); }
            else if (found)
            {
                words(l.Count == 1 ? Lang.T("Achei uma câmera") : Lang.T("Achei ") + l.Count + Lang.T(" câmeras"), Lang.T("Falta só a senha, a mesma do aplicativo dela. Eu não tento nenhuma por conta própria.")); StackPanel list = new StackPanel(); list.Margin = new Thickness(0, 14, 0, 0); foreach (Thing x in l) list.Children.Add(Found_(x)); say.Children.Add(list); Button again = Act(Lang.T("Procurar de novo"), delegate { CamSeek_(false); }); ways(again); if (camSeekBad != null) say.Children.Add(Note_(camSeekBad, "Hot"));
            }
            else if (camSought)
            {
                words(Lang.T("Nenhuma câmera respondeu"), Lang.T("Quase sempre é uma destas três coisas.")); foreach (string[] k in new string[][] { new string[] { "\uE701", Lang.T("A mesma rede"), Lang.T("A câmera e este computador precisam estar no mesmo roteador.") }, new string[] { "\uE713", Lang.T("ONVIF ou RTSP ligado"), Lang.T("Em muitas ele vem desligado. Fica nas configurações avançadas do aplicativo dela.") }, new string[] { "\uE753", Lang.T("Câmera que só funciona na nuvem"), Lang.T("Essas não mostram a imagem para mais ninguém na casa.") } }) { FrameworkElement line = Line__(Glyph__(k[0]), k[1], k[2], null); line.Margin = new Thickness(0, 12, 0, 0); say.Children.Add(line); } ways(Strong_(Lang.T("Procurar de novo"), delegate { CamSeek_(false); }));
            }
            else
            {
                words(cams.All.Count == 0 ? Lang.T("Eu acho a sua câmera") : Lang.T("Colocar outra câmera"), Lang.T("Um toque e eu procuro na sua rede. Depois você só digita a senha dela.")); if (camSeekBad != null) say.Children.Add(Note_(camSeekBad, "Hot")); ways(Strong_(Lang.T("Procurar câmeras"), delegate { CamSeek_(false); })); TextBlock n = Small(Lang.T("Intelbras, Hikvision, Dahua, TP-Link Tapo e muitas outras. A imagem fica neste computador.")); n.TextWrapping = TextWrapping.Wrap; n.Margin = new Thickness(0, 16, 0, 0); say.Children.Add(n);
            }
            Border card = Slab_(g); card.Padding = side ? new Thickness(26, 24, 30, 24) : new Thickness(22, 18, 22, 20); Put_(to, card);
        }
        /// One camera that answered: what it is and, once it is chosen, the only thing that is missing.
        FrameworkElement Found_(Thing x)
        {
            Thing t = x; bool on = camPick == t.Ip; StackPanel s = new StackPanel(); DockPanel d = new DockPanel(); Cam3 eye = new Cam3(); eye.Width = eye.Height = 58; eye.Margin = new Thickness(-6, -5, 10, -5); eye.Lit(CamInk_, on ? .95 : 0); d.Children.Add(eye); string called = t.Nick ?? t.Name ?? t.Model ?? (t.Kind == "camera" ? Lang.T("Câmera") : Lang.T("Pode ser uma câmera")), about = (t.Brand == null ? "" : t.Brand + (t.Model != null && t.Model != called ? " " + t.Model : "") + ", ") + t.Ip + (t.Kind == "camera" ? "" : ". " + Lang.T("Tem a porta de vídeo aberta."));
            if (!on) { Button use = Act(Lang.T("Usar"), delegate { camPick = t.Ip; camNote = null; CamsFill(); }); use.VerticalAlignment = VerticalAlignment.Center; use.Margin = new Thickness(12, 0, 0, 0); AutomationProperties.SetName(use, Lang.T("Usar") + ": " + called); DockPanel.SetDock(use, Dock.Right); d.Children.Add(use); } StackPanel two = new StackPanel(); two.VerticalAlignment = VerticalAlignment.Center; two.Children.Add(Label_(called, 15)); TextBlock m = Small(about); m.TextWrapping = TextWrapping.Wrap; two.Children.Add(m); d.Children.Add(two); s.Children.Add(d);
            if (on)
            {
                string ready = CamUser_(t); TextBox user = new TextBox(); PasswordBox pass = new PasswordBox(); user.MaxLength = 100; pass.MaxLength = 200; user.Text = ready; AutomationProperties.SetName(user, Lang.T("Usuário da câmera")); AutomationProperties.SetName(pass, Lang.T("Senha da câmera")); FrameworkElement a = Hinted(user, Lang.T("Usuário")), b = Hint(pass, Lang.T("Senha da câmera")); Action go = delegate { if (example || camBusy) return; string p = pass.Password, u = user.Text.Trim(); pass.Clear(); CamCheck_(t.Ip, t.Door("onvif"), u, p, t.Nick ?? t.Name ?? ""); }; pass.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; go(); } };
                Grid g = new Grid(); g.Margin = new Thickness(0, 12, 0, 0); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.62, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(b, 2); g.Children.Add(a); g.Children.Add(b); Button put = Main_(camBusy ? Lang.T("Conferindo…") : Lang.T("Ver a imagem"), go); put.IsEnabled = !camBusy; put.Margin = new Thickness(10, 0, 0, 0); put.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(put, 3); g.Children.Add(put); s.Children.Add(g); if (camNote != null) s.Children.Add(Note_(camNote, "Hot"));
                s.Children.Add(Note_(ready == "" ? Lang.T("Nesta marca, o usuário é o da conta da câmera, criada no aplicativo em configurações avançadas. A senha fica cifrada neste computador.") : Lang.T("Já deixei admin, o usuário de quase todas. Troque se o seu for outro. A senha fica cifrada neste computador."), null));
            }
            Border c = new Border(); c.CornerRadius = new CornerRadius(16); c.Padding = new Thickness(14, 10, 14, on ? 12 : 10); c.Margin = new Thickness(0, 0, 0, 8); c.BorderThickness = new Thickness(1.5); c.SetResourceReference(Border.BackgroundProperty, "Fill"); if (on) c.SetResourceReference(Border.BorderBrushProperty, "Accent"); else c.BorderBrush = Brushes.Transparent; c.Child = s; return c;
        }
        /// Asks the camera with exactly what the person typed. One question, and never again after a refusal.
        void CamCheck_(string where, string door, string u, string p, string n)
        {
            camBusy = true; camNote = null; Focus_(); CamsFill(); ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { Cam c = Peek.Find(where, door, u, p); c.Id = Guid.NewGuid().ToString("N").Substring(0, 8); c.Name = n == "" ? Lang.T("Câmera ") + (Cams.Now.All.Count + 1) : n; if (!Cams.Put(c, u, p)) bad = Lang.T("Não consegui gravar. Tente de novo."); } catch (CamTrouble e) { bad = e.Message; } catch (UriFormatException) { bad = Lang.T("Esse endereço não está certo."); } catch (Exception e) { bad = Broke_(e); } Window.Dispatcher.BeginInvoke(new Action(delegate { camBusy = false; camNote = bad; if (bad == null) { camNew = camHand = camSought = false; camAt = camDoor = camName = camPick = null; } CamsFill(); })); });
        }
        /// Invented cameras, only for the pictures.
        static Lan SampleHunt_() { Only(); Lan w = new Lan(); w.All.Add(new Thing { Id = "02:00:00:00:00:21", Ip = "192.168.0.21", Name = Lang.T("Câmera do portão"), Kind = "camera", Brand = "Intelbras", Here = true }); w.All.Add(new Thing { Id = "02:00:00:00:00:24", Ip = "192.168.0.24", Name = Lang.T("Câmera da garagem"), Kind = "camera", Brand = "TP-Link", Here = true }); w.All.Add(new Thing { Id = "02:00:00:00:00:22", Ip = "192.168.0.22", Kind = "maybe", Here = true }); return w; }
    }
}
