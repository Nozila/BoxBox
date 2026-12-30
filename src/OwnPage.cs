using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// Recording the user's own voice. The microphone only opens on their click, with the sentence in front of them, and closes when they stop, leave the page or thirty seconds pass.
    sealed partial class Ui
    {
        string mindMore;
        /// Around the memories: what to do when they did not open, and what else about the person goes into every answer. Looked at in each round of the window, drawn only when it changed.
        void MindMore_()
        {
            if (page != "mind") return; bool shut = Blind_; string key = shut ? "shut|" + talkTrouble + Keeper_(example ? "" : DiaryFile, MindMore_) : "open|" + S_.Name + "|" + diary.City + "|" + S_.Tone + S_.Style + "|" + (S_.Calendar == null) + "|" + (diary.Memories.Count > 12); if (key == mindMore) return; mindMore = key; StackPanel top = Get<StackPanel>("MindMore"), also = Get<StackPanel>("MindAlso");
            Glide.Clear(top); Glide.Clear(also); top.Visibility = If(shut); Get<Grid>("MindGrid").Visibility = also.Visibility = If(!shut); if (shut) { Shut_(top, Lang.T("O arquivo das memórias não abriu"), delegate { mindMore = null; MindMore_(); }); return; } if (diary.Memories.Count > 12) { also.Visibility = Visibility.Collapsed; return; }
            Action go = delegate { Page("settings"); Part("assist"); }; Func<string, string> none = delegate(string v) { return string.IsNullOrEmpty(v) ? Lang.T("Ainda não sei") : v; };
            Put_(also, Exits_(Lang.T("Também levo em conta"), 2, Exit_("\uE77B", Lang.T("Seu nome"), none(S_.Name), go), Exit_("\uE81D", Lang.T("Cidade"), none(diary.City), go), Exit_("\uE8BD", Lang.T("Jeito de falar"), Manner.All[Manner.At(S_.Tone)][1] + (string.IsNullOrEmpty(S_.Style) ? "" : ", " + Lang.T("com as suas palavras")), go), Exit_("\uE787", Lang.T("Sua agenda"), string.IsNullOrEmpty(S_.Calendar) ? Lang.T("Não ligada") : Lang.T("Ligada, só para ler"), go)));
        }
        string ownState = "", ownNote, ownPhrase; string[] ownKeys; bool ownYes, ownGone; volatile bool ownStop, ownQuit; readonly Random ownLuck = new Random(); TextBlock ownClock; bool? sampleOwn; bool HasOwn { get { return sampleOwn ?? (!example && Own.Here); } }
        void OwnOpen() { ownPhrase = Own.Phrase(ownLuck, out ownKeys); ownState = "ask"; ownYes = false; ownGone = false; ownNote = null; ShowAssist(); }
        void OwnRow(StackPanel to)
        {
            bool shown = HasMouth && S_.Voice == "real", have = HasOwn, busy = ownState == "rec" || ownState == "check" || ownState == "weigh"; if (!shown) { ownQuit = true; Glide.Clear(to); to.Tag = null; return; } string now = ownState + ownNote + ownPhrase + ownYes + ownGone + have + HasEar + S_.Actor; if (to.Tag as string == now) return; to.Tag = now; Glide.Clear(to); to.Children.Add(Rule());
            string about = ownState == "rec" ? Lang.T("Gravando. Leia a frase e toque em Pronto.") : ownState == "check" ? Lang.T("Conferindo a frase…") : ownState == "weigh" ? Lang.T("Experimentando a sua voz…") : ownNote ?? (have ? Lang.T("Gravada por você e cifrada neste computador. Escolha Minha voz na lista acima.") : Lang.T("Ele fala com a sua voz. Só a sua, gravada aqui: arquivos e vozes de outras pessoas não entram.")); StackPanel side = ownGone ? Side(Act(Lang.T("Não"), delegate { ownGone = false; ShowAssist(); }), Act(Lang.T("Apagar de vez"), delegate { ownGone = false; if (!example) { bool ok = Own.Erase(); ownNote = ok ? Lang.T("Apagada.") : Lang.T("O arquivo está em uso. Tente de novo."); if (ok && S_.Actor == Own.Id) Set(delegate(Habits h) { h.Actor = Mouth.Voices[0][0]; }); } ShowAssist(); })) : ownState == "ask" || ownState == "rec" ? Side(Act(Lang.T("Cancelar"), delegate { if (ownState == "rec") ownQuit = true; else { ownState = ""; ShowAssist(); } })) : have ? Side(Tiny("\uE74D", Lang.T("Apagar a minha voz"), !busy, delegate { ownGone = true; ShowAssist(); }), Act(Lang.T("Gravar de novo"), OwnOpen)) : Side(Act(Lang.T("Gravar"), OwnOpen)); if (busy && ownState != "rec") side.IsEnabled = false;
            to.Children.Add(Item(Lang.T("Minha voz"), "", about, null, side)); if (ownState != "ask" && ownState != "rec") return; Border b = Plate(); StackPanel s = new StackPanel(); Action<string, FrameworkElement> step = Steps(s); if (!HasEar) step(Lang.T("Antes, baixe o reconhecimento de voz, em Ouvir: é ele que confirma a frase."), null); else
            {
                CheckBox yes = new CheckBox(); yes.IsChecked = ownYes; yes.IsEnabled = ownState == "ask"; TextBlock t = new TextBlock(); t.Text = Tied(Lang.T("A voz é minha, e eu aceito que o Box Box fale com ela neste computador.")); t.TextWrapping = TextWrapping.Wrap; yes.Content = t; AutomationProperties.SetName(yes, t.Text); yes.Click += delegate { ownYes = yes.IsChecked == true; ShowAssist(); }; step(Lang.T("A gravação fica cifrada aqui, não vai para a internet e some quando você apagar."), yes);
                TextBlock p = new TextBlock(); p.Text = Tied(ownPhrase); p.TextWrapping = TextWrapping.Wrap; p.FontSize = 18; p.FontWeight = FontWeights.SemiBold; p.MaxWidth = 620; step(Lang.T("Em um lugar quieto, leia em voz alta, como em uma conversa:"), p); ownClock = Small(""); Button go = Act(ownState == "rec" ? Lang.T("Pronto") : Lang.T("Ligar o microfone e gravar"), delegate { if (ownState == "rec") ownStop = true; else OwnRecord(); }); go.IsEnabled = ownYes; go.Style = (Style)Window.Resources["Primary"]; step(Lang.T("O microfone só abre enquanto você grava."), Side(go, ownClock));
            }
            ((DockPanel)b.Child).Children.Add(s); to.Children.Add(b);
        }
        void OwnRecord()
        {
            if (example || !ownYes || ownState != "ask") return; if (Mic.Denied) { ownNote = Lang.T("O Windows está bloqueando o microfone para programas."); ownState = ""; ShowAssist(); return; } string tight = Own.Tight(); if (tight != null) { ownNote = tight; ownState = ""; ShowAssist(); return; } ownStop = ownQuit = false; ownState = "rec"; ownNote = null; ShowAssist(); string phrase = ownPhrase; string[] keys = ownKeys; bool yes = ownYes; TextBlock clock = ownClock; EventHandler small = delegate { if (Window.WindowState == WindowState.Minimized) ownQuit = true; }; DependencyPropertyChangedEventHandler gone = delegate { if (!Window.IsVisible) ownQuit = true; }; Window.StateChanged += small; Window.IsVisibleChanged += gone; /* nobody is recorded without the clock in front of them */
            Thread w = new Thread(delegate()
            {
                string bad; bool kept = false; try
                {
                    short[] s; int shown = -1; using (ISource m = new Mic(Own.Hertz)) s = Own.Record(m, delegate { return ownStop; }, delegate { return ownQuit || part != "assist" || page != "settings"; }, delegate(double t) { if ((int)t == shown) return; shown = (int)t; Window.Dispatcher.BeginInvoke(new Action(delegate { clock.Text = (int)t + " s"; })); }); if (s == null) { Window.Dispatcher.BeginInvoke(new Action(delegate { ownState = ""; ShowAssist(); })); return; }
                    Window.Dispatcher.BeginInvoke(new Action(delegate { ownState = "check"; ShowAssist(); })); bad = Own.Keep(s, phrase, keys, yes); kept = bad == null; if (kept) { Window.Dispatcher.BeginInvoke(new Action(delegate { ownState = "weigh"; Set(delegate(Habits h) { h.Actor = Own.Id; }); })); bad = Own.Weigh(); }
                }
                catch (IOException e) { bad = e.Message; } catch (DllNotFoundException) { bad = Lang.T("O reconhecimento de voz não abriu. Apague e baixe de novo em Ajustes, Voz e IA."); }
                finally { Window.Dispatcher.BeginInvoke(new Action(delegate { Window.StateChanged -= small; Window.IsVisibleChanged -= gone; })); }
                Window.Dispatcher.BeginInvoke(new Action(delegate { if (kept) { ownState = ""; ownNote = bad ?? Lang.T("Pronta. Toque em Testar, acima, para ouvir."); } else { OwnOpen(); ownYes = yes; ownNote = bad; } ShowAssist(); }));
            }); w.IsBackground = true; w.Start();
        }
    }
}
