using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// What moves ends where it should, leaves nothing running, and with movement off everything is ready at once. The surface is real but never shown.
        static void Motion_()
        {
            Exception wrong = null; Thread ui = new Thread(delegate() { try { Moved_(); Fronts_(); } catch (Exception e) { wrong = e; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(60000); Check("movimento: os testes chegam ao fim" + (wrong == null ? "" : ": " + wrong), ended && wrong == null);
            using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))) Check("movimento: nenhum estilo da janela se mexe por conta própria, fora da regra", !r.ReadToEnd().Contains("Storyboard"));
        }
        static void Wait_(int ms) { DispatcherFrame f = new DispatcherFrame(); DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Background); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static TextBlock Line_(string s) { TextBlock t = new TextBlock(); t.Text = s; t.Height = 30; return t; }
        static bool Calm_(FrameworkElement e) { TranslateTransform t = e.RenderTransform as TranslateTransform; return e.Opacity == 1 && e.CacheMode == null && !e.HasAnimatedProperties && (t == null || t.X == 0 && t.Y == 0 && !t.HasAnimatedProperties); }
        internal static void Moved_()
        {
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; Func<bool> allowed = Glide.Allowed, away = Glide.Away; bool still = Glide.Still, playing = Glide.Playing; HwndSourceParameters p = new HwndSourceParameters("BoxBox.Teste.Movimento", 400, 500); p.WindowStyle = 0; using (HwndSource s = new HwndSource(p)) try
            {
                Glide.Allowed = delegate { return true; }; Glide.Away = null; Glide.Still = Glide.Playing = false; Glide.Forget(); StackPanel all = new StackPanel(), list = new StackPanel(); Border card = new Border(), after = new Border(); card.Height = 100; card.Width = after.Width = 300; after.Height = 50; StackPanel top = new StackPanel(); top.Children.Add(card); all.Children.Add(top); all.Children.Add(after); all.Children.Add(list); s.RootVisual = all; all.UpdateLayout(); Wait_(50); Check("movimento: parado, nada anda", Glide.Moving == 0 && all.IsVisible);

                bool began = false, kept = false; int half = 0; for (int i = 0; i < 5 && !(began && half == 2); i++) { if (i > 0) Wait_(Glide.Most + 160); Glide.Come(card, 0, 14, 900, 900); Wait_(20); began = Glide.Moving == 2 && card.Opacity < .5; Wait_(Glide.Most / 2); half = Glide.Moving; if (half == 2) { Glide.Come(card, 0, 14, 0, 300); kept = Glide.Moving == 2; } } /* a busy computer may sleep through the whole of it: then it is seen again */ Check("movimento: quem ainda está chegando não recomeça (" + half + ")", kept); Wait_(Glide.Most / 2 + 160); Check("movimento: pedido longo é cortado em menos de meio segundo e não deixa nada rodando", began && Glide.Moving == 0 && Calm_(card));
                Glide.Enter(all, 1); double faint = Math.Min(top.Opacity, after.Opacity); int came = Glide.Moving; Check("movimento: a página que chega já se vê no primeiro quadro (" + faint.ToString("0.00") + ")", came > 0 && faint >= Glide.Seen_ - .01); Wait_(Glide.Most + 160); Check("movimento: e termina parada", Glide.Moving == 0 && Calm_(top) && Calm_(after));
                Glide.Shift(top, delegate { card.Height = 200; }); int going = Glide.Moving; Wait_(20); double off = after.TranslatePoint(new Point(), all).Y; Check("movimento: abriu na hora, e o de baixo parte de onde estava (" + off.ToString("0") + ")", card.ActualHeight == 200 && off < 199 && going == 2); Wait_(600); Check("movimento: e chega ao lugar certo", after.TranslatePoint(new Point(), all).Y == 200 && Calm_(after) && Glide.Moving == 0);

                TextBlock a = Line_("Primeira linha 10%"), b = Line_("Segunda linha"); list.Children.Add(a); list.Children.Add(b); all.UpdateLayout(); TextBlock fresh = Line_("Linha que chegou"); Glide.Clear(list); list.Children.Add(fresh); list.Children.Add(a); list.Children.Add(b); Wait_(60); Check("movimento: na lista, o novo entra e os outros abrem espaço", Glide.Moving >= 3 && fresh.Opacity < 1 && a.Opacity == 1 && ((TranslateTransform)a.RenderTransform).Y < 0); Wait_(600); Check("movimento: a lista termina parada", Glide.Moving == 0 && Calm_(a) && Calm_(b) && Calm_(fresh));
                Glide.Clear(list); list.Children.Add(Line_("Linha que chegou")); list.Children.Add(Line_("Primeira linha 11%")); list.Children.Add(Line_("Segunda linha")); Wait_(40); Check("movimento: a mesma lista escrita de novo não se mexe", Glide.Moving == 0); Glide.Clear(list); list.Children.Add(Line_("Linha que chegou")); list.Children.Add(Line_("Segunda linha")); Wait_(40); Check("movimento: um saiu, o de baixo sobe sem sumir", Glide.Moving == 1 && list.Children[1].Opacity == 1); Wait_(600);
                DockPanel wait = new DockPanel(); wait.Tag = "reading"; wait.Children.Add(Line_("Lendo")); list.Children.Clear(); list.Children.Add(wait); all.UpdateLayout(); Glide.Clear(list); TextBlock got = Line_("Resultado"); list.Children.Add(got); Wait_(40); Check("movimento: de lendo para pronto, o resultado chega", got.Opacity < 1); Wait_(600); Check("movimento: e fica pronto", Calm_(got) && Glide.Moving == 0);

                int gone = 0; Glide.Show(after, false, 20, delegate { gone++; }); Check("movimento: o que sai já não segura o clique", !after.IsHitTestVisible && after.IsVisible); Glide.Show(after, true, 20, null); Wait_(600); Check("movimento: chamado de volta no meio, fica", gone == 0 && after.IsVisible && after.IsHitTestVisible && Calm_(after)); Glide.Show(after, true, 20, null); Check("movimento: pedir de novo o que já está não mexe", Glide.Moving == 0); Glide.Show(after, false, 20, delegate { gone++; }); Wait_(500); Glide.Show(card, false, 20, null); Wait_(500); Glide.Show(card, true, 20, null); bool held_ = card.CacheMode != null; Wait_(40); Glide.Show(card, false, 20, null); Wait_(40); Glide.Show(card, true, 20, null); Wait_(600); Check("movimento: chegou, saiu e voltou no meio, e não fica preso a uma imagem", held_ && Calm_(card) && Glide.Moving == 0); Check("movimento: saiu de vez", gone == 1 && after.Visibility == Visibility.Collapsed && after.Opacity == 1 && Glide.Moving == 0); Glide.Show(after, true, 0, null);
                Count_ n = new Count_(); all.Children.Add(n); all.UpdateLayout(); n.Set(60, "0", ""); Check("movimento: o primeiro número é o certo, sem contar do zero", n.Text == "60" && Glide.Moving == 0); n.Set(90, "0", ""); Wait_(40); string on = n.Text; Wait_(600); Check("movimento: mudou com a pessoa olhando, vai de um ao outro (" + on + ")", on != "60" && n.Text == "90" && Glide.Moving == 0); Glide.Arriving(); n.Set(20, "0", ""); Check("movimento: página que chega já traz o número certo", n.Text == "20" && Glide.Moving == 0); Wait_(500);
                Feel.SetSize(card, .96); Check("movimento: o botão responde", Glide.Moving == 2); Feel.SetSize(card, 1); Wait_(500); Check("movimento: e volta inteiro", ((ScaleTransform)card.RenderTransform).ScaleX == 1 && Glide.Moving == 0); card.RenderTransform = Transform.Identity;
                Border graph = new Border(); graph.Width = 300; graph.Height = 40; Glide.Reveal(graph); all.Children.Add(graph); RectangleGeometry veil = graph.Clip as RectangleGeometry; Check("movimento: o gráfico não aparece inteiro antes de se desenhar", veil != null && veil.Rect.Width == 0); double drawn = -1; for (int i = 0; i < 12 && drawn < 0; i++) { if (i > 0) { Wait_(Glide.Most + 160); Glide.Reveal(graph); } for (int j = 0; j < 40 && drawn < 0; j++) { Wait_(10); veil = graph.Clip as RectangleGeometry; if (veil == null) break; if (veil.Rect.Width > 0) drawn = veil.Rect.Width; } } /* a busy computer may sleep through one fixed instant: it is looked at many times, and has to be seen in the middle at least once */ Wait_(Glide.Most + 300); Check("movimento: desenha da esquerda e termina inteiro (" + drawn.ToString("0") + ")", drawn > 0 && drawn < 308 && graph.Clip == null && Glide.Moving == 0); all.Children.Remove(graph);

                foreach (string why in new string[] { "Windows sem animação", "jogo aberto", "janela coberta", "foto" })
                {
                    Glide.Allowed = delegate { return why != "Windows sem animação"; }; Glide.Playing = why == "jogo aberto"; Glide.Away = why == "janela coberta" ? new Func<bool>(delegate { return true; }) : null; Glide.Still = why == "foto"; Glide.Forget(); Glide.Come(card, 0, 14, 60, 300); Glide.Enter(all, 1); Glide.Clear(list); TextBlock one = Line_("Outra " + why); list.Children.Add(one); Glide.Shift(top, delegate { card.Height = card.Height == 100 ? 200 : 100; }); n.Set(n.Text == "20" ? 70 : 20, "0", ""); string said = n.Text; Feel.SetShow(card, 0); Feel.SetShow(card, 1); Feel.SetRight(after, 14); double right = ((TranslateTransform)after.RenderTransform).X; Feel.SetRight(after, 0); Glide.Show(after, false, 9, null); bool shut = after.Visibility == Visibility.Collapsed; Glide.Show(after, true, 9, null);
                    Check("movimento: com " + why + ", tudo já aparece pronto", Glide.Moving == 0 && Calm_(card) && Calm_(one) && Calm_(after) && right == 14 && shut && (said == "20" || said == "70")); Wait_(30); Check("movimento: com " + why + ", nada começa depois", Glide.Moving == 0);
                }
                Check("movimento: frase que só muda o número é a mesma", Glide.Bare("Baixando 12%") == Glide.Bare("Baixando 7%") && Glide.Bare("Em dia") != Glide.Bare("Faltou"));
            }
            finally { Glide.Allowed = allowed; Glide.Away = away; Glide.Still = still; Glide.Playing = playing; Glide.Forget(); }
        }
    }
}
