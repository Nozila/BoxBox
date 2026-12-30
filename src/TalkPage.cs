using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BoxBox
{
    /// The conversation, and beside it everything the assistant is keeping for the user.
    sealed partial class Ui
    {
        Diary diary = new Diary(); DateTime diaryStamp = DateTime.MinValue; bool diaryRead, diaryLost; string pending, talkTrouble, lastAsked, shownTalk; Line pendingOf; /* the sentence that pending answers */ Mood pendingMood; bool showGone;
        string DiaryFile { get { return System.IO.Path.Combine(Folder, Diary.Name); } }
        DateTime Moment_ { get { return example ? new DateTime(2026, 12, 25, 18, 0, 0) : DateTime.Now; } }

        void WireTalk()
        {
            TextBox box = Get<TextBox>("Ask"); TextBlock hint = Get<TextBlock>("AskHint"); Button send = Get<Button>("Send"); Action look = delegate { hint.Visibility = If(box.Text == ""); send.IsEnabled = box.Text.Trim() != "" || clips.Count > 0; }; box.TextChanged += delegate { look(); if (waits) Wait_(false); if (!example && box.Text.Length == 1) { Around a = new Around(); a.Stats = last; a.Config = config; a.Now = DateTime.Now; Ai.Prime(diary, a); } }; look(); clipLook = look; WireClips(box, hint); box.MaxLength = 8000;
            box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; Send(); } else if (e.Key == System.Windows.Input.Key.Up && box.Text == "" && lastAsked != null) { e.Handled = true; box.Text = lastAsked; box.CaretIndex = box.Text.Length; } }; send.Click += delegate { Send(); };
            WireTopics();
        }
        void Send() { TextBox box = Get<TextBox>("Ask"); string t = box.Text.Trim(); if (t == "" && clips.Count == 0) return; if (pending != null) { Meanwhile_(t); return; } if (t == "") t = clips.Count > 1 ? Lang.T("Veja estes arquivos") : Papers.Picture(clips[0]) ? Lang.T("Veja esta imagem") : Lang.T("Veja este arquivo"); List<string> with = new List<string>(clips); clips.Clear(); box.Text = ""; Clips_(); AskFor(t, with); }

        bool waits; /* what is in the field goes by itself as soon as this answer comes */
        /// Something written while the answer to another thing is being thought about.
        void Meanwhile_(string t)
        {
            int how = clips.Count > 0 ? Amid.Next : Amid.Read(t); if (how == Amid.Next) { Wait_(true); return; } Get<TextBox>("Ask").Text = ""; if (how == Amid.Stop) { Hush_(); return; } Tether was = mulled; mulled = null; pending = null; if (was != null) was.Cut(); if (pendingOf != null) open_ = Topic.Of(diary, pendingOf); AskFor(t); /* what was asked stays above, with no answer, so that the AI reads both */
        }
        /// What came, or why nothing came: never an empty line.
        internal static string Got_(Func<string> later) { try { string got = later(); if (!string.IsNullOrEmpty(got) && got.Trim() != "") return got; } catch (Exception) { } return Lang.T("Não consegui a resposta agora. Tente de novo."); }
        /// The answer is kept, and then what was waiting for it goes, whether it was a good answer, a failure or one that could not be written down.
        internal static void Then_(Action keep, Func<bool> waits, Action send) { try { keep(); } finally { if (waits()) send(); } }
        void Wait_(bool on) { waits = on; Get<TextBlock>("TalkWaits").Visibility = If(on); }
        /// Changes what is kept, on the disk first. In the sample window there is no disk.
        bool Keep(Action<Diary> change)
        {
            talkTrouble = null; if (example) { change(diary); TalkPage_(); return true; } bool saved = false;
            try { diary = Diary.Edit(DiaryFile, change, out saved); diaryRead = true; diaryStamp = Stamp_(); if (!saved) talkTrouble = Lang.T("Não consegui gravar. Veja se o disco está cheio ou se a pasta do Box Box permite gravar."); } catch (IOException) { talkTrouble = Lang.T("Outro programa está usando o arquivo da conversa. Tente de novo."); } catch (UnauthorizedAccessException) { talkTrouble = Lang.T("O Windows não deixou abrir o arquivo da conversa."); }
            if (saved) link.Command = 6; TalkPage_(); return saved;
        }
        DateTime Stamp_() { try { return File.Exists(DiaryFile) ? File.GetLastWriteTimeUtc(DiaryFile) : DateTime.MinValue; } catch (IOException) { return DateTime.MinValue; } catch (UnauthorizedAccessException) { return DateTime.MinValue; } }

        void AskFor(string text) { AskFor(text, null); }
        void AskFor(string text, List<string> with)
        {
            sought = null; lastAsked = text.IndexOf('\n') < 0 ? text : null; Around a = new Around(); a.Stats = last; a.Config = config; a.Games = book.Games; a.Falls = book.Failures; a.Now = Moment_; if (with != null) a.Files = with; Reply r = null; if (!example)
            {
                a.Read = delegate { return Diary.Load(DiaryFile); }; a.Edit = delegate(Action<Diary> c) { bool ok; Diary.Edit(DiaryFile, c, out ok); link.Command = 6; }; a.Apply = delegate(Action<Config> c) { Window.Dispatcher.Invoke(new Action(delegate { c(config); Changed(true); })); }; a.Command = delegate(int c) { link.Command = c; }; a.Step = delegate(string t) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (pending == null) return; pending = t; TalkPage_(); })); }; if (Hearing) a.Heard = delegate(int seconds) { string h = pulse.Recent; return seconds > 120 || h.Length <= 2500 ? h : h.Substring(h.Length - 2500); };
            }
            Tether tie = new Tether(); tie.Tie(a); askingAt = DateTime.Now; askingWho = example ? "" : Musing.Mind(); string into = open_; Line asked = null; bool behind = !example && Amid.State() == Amid.Works && !Amid.Holds(text, Amid.Works); Keep(delegate(Diary d) { d.Into = into; int kept = Temper.Kept(d); r = Brain.Answer(text, d, a); if (Temper.Kept(d) > kept && r.Mood == Mood.Calm) r.Mood = Mood.Wink; saidText = r.Text; saidMood = r.Mood; d.Into = into; d.Heard(true, text, a.Now, with); asked = d.Talk[d.Talk.Count - 1]; if (into != null) open_ = Topic.Now(d); if (r.Act != null) { if (behind) d.Heard(false, r.Text, a.Now); return; } if (r.Later == null) d.Heard(false, r.Text, a.Now); else { pending = r.Text; pendingMood = r.Mood; pendingOf = asked; } }); if (r == null) { TextBox box = Get<TextBox>("Ask"); if (box.Text == "" && page == "talk") { box.Text = text; box.CaretIndex = text.Length; if (with != null) { clips.Clear(); clips.AddRange(with); Clips_(); } } return; } /* the file did not open: what was written goes back to the field */ if (page == "day" && r.Later == null) dayReply = r.Act != null && !behind ? Lang.T("Fazendo.") : r.Text; if (r.Act != null) { if (!example && !Reach.Ask(r.Act)) Keep(delegate(Diary d) { d.Heard(false, Lang.T("O Windows não deixou abrir o agente."), Moment_); }); return; }
            if (r.Change != null && r.Mood == Mood.Happy) r.Mood = saidMood = Mood.Wink; if (r.Mood != Mood.Calm) mind.Show(r.Mood, 5, DateTime.Now); if (r.Change != null) { r.Change(config); Changed(true); } if (r.Command > 0) { link.Command = r.Command; tick = 2; } TalkPage_();
            if (r.Page != null && r.Page.StartsWith("cams:")) { string[] to = r.Page.Substring(5).Split('@'); if (to.Length == 1) camBig = to[0]; else ToMoment_(to[0], Store.Time(to[1])); r.Page = "cams"; } if (r.Page != null && r.Page.StartsWith("loads:")) { steamOpen = true; steamPart = r.Page.Substring(6); shownSteam = null; r.Page = "loads"; if (page == "loads") Loads_(); } if (r.Page != null) { if (r.Page == "settings" || r.Page == "assist") Part(r.Page == "assist" ? "assist" : "general"); Page(r.Page == "assist" ? "settings" : r.Page); } if (r.Later == null) return; Func<string> later = r.Later; string there = open_; Tether held = mulled = tie; askingAt = DateTime.Now; askingWho = Musing.Mind(); TalkPage_();
            ThreadPool.QueueUserWorkItem(delegate { string got; got = Got_(delegate { return held.Hold<string>(later); }); Window.Dispatcher.BeginInvoke(new Action(delegate { if (held.Gone) return; /* stopped: it was already said, and this is not wanted any more */ mulled = null; pending = null; if (page == "day" && dayAsked == text) dayReply = got; Then_(delegate { Keep(delegate(Diary d) { d.Under(asked, got, Moment_, a.Made); if (there != null && open_ == there) open_ = Topic.Of(d, asked); /* the AI read the conversations and may have taken it to another one */ }); }, delegate { return waits; }, delegate { Wait_(false); Send(); }); if (!example) ThreadPool.QueueUserWorkItem(delegate { try { Ai.Learn(a); Topic.Baptize(a); } catch (AiError) { } catch (IOException) { } catch (UnauthorizedAccessException) { } }); })); });
        }

        /// Called every second while the page is open: the program near the clock may have rung something.
        /// What is kept did not open and was never read since the window opened: an empty page would be a lie.
        bool Blind_ { get { return Fails_ || !example && diaryLost && !diaryRead; } }
        void Blinded_(StackPanel to, string title) { Part_(to, title, null, delegate(StackPanel s) { s.Children.Add(Failed_(Lang.T("O que está guardado não abriu"), (talkTrouble ?? Lang.T("Outro programa está usando o arquivo da conversa. Eu tento de novo sozinho.")) + Lang.T(" Nada foi apagado."), Retry_(delegate { diaryStamp = DateTime.MaxValue; shownTalk = null; TalkTick(); }))); }); }
        void TalkTick() { Follow_(); if (!example) { DateTime now = Stamp_(); if (now != diaryStamp) { diaryStamp = now; try { diary = Diary.Load(DiaryFile); diaryRead = true; diaryLost = false; talkTrouble = null; } catch (IOException) { diaryLost = true; diaryStamp = DateTime.MaxValue; /* tried again at the next tick */ talkTrouble = Lang.T("Outro programa está usando o arquivo da conversa. Eu tento de novo sozinho."); } catch (UnauthorizedAccessException) { diaryLost = true; diaryStamp = DateTime.MaxValue; talkTrouble = Lang.T("O Windows não deixou abrir o arquivo da conversa."); } } } TalkPage_(); }

        void TalkPage_()
        {
            Learned_(); string key = open_ + mindNote + page + taskNote + movedAt.Ticks + routinesFor + dayReply + config.Agent.Key + HasKey + diary.Json() + (events == null ? 0 : events.Count) + pending + talkTrouble + Blind_ + Waits_ + showGone + worn + dark + Moment_.Day + "." + (diary.Alarms.Count == 0 && page != "day" ? 0 : Moment_.Minute) + (diary.Alarms.Exists(delegate(Alarm x) { return x.Kind == "timer"; }) ? Moment_.Second : 0) + "|" + HeedKey; if (key == shownTalk) return; shownTalk = key; if (page == "talk") { Conversation(); PastList(); } Kept_(); TextBlock trouble = Get<TextBlock>("TalkTrouble"); trouble.Text = talkTrouble ?? ""; trouble.Visibility = If(talkTrouble != null && !Blind_);
        }
        void Conversation()
        {
            StackPanel to = Get<StackPanel>("TalkLines"); int had = to.Children.Count; to.Children.Clear(); if (Blind_ || Waits_)
            {
                mullBox = null; talkFace = null; drawn = null; Homely(false); Say("TalkTitle", Lang.T("Conversas")); Get<Button>("TalkMore").Visibility = Visibility.Collapsed; to.Children.Add(Waits_ ? Reading_(Lang.T("Lendo as conversas"), Lang.T("Leva alguns segundos.")) : Failed_(Lang.T("O que está guardado não abriu"), (talkTrouble ?? Lang.T("Outro programa está usando o arquivo da conversa. Eu tento de novo sozinho.")) + Lang.T(" Nada foi apagado."), Retry_(delegate { diaryStamp = DateTime.MaxValue; shownTalk = null; TalkTick(); }))); return;
            }
            string here = Here, job = running == null ? null : Topic.Of(diary, diary.Doing) ?? Topic.Now(diary); List<Line> lines = Shown(here); bool asking = pending != null && (pendingOf == null || here == Topic.Of(diary, pendingOf)); Musing m = pending != null || here != (Loose ? Topic.New : Topic.Now(diary)) || open_ == Topic.New ? null : Heed; bool live = m != null && m.Live, thinks = live && m.State != Musing.Answering, loose = m != null && Loose, lost = m != null && m.State == Musing.Failed && (lines.Count == 0 || lines[lines.Count - 1].Mine); mullBox = null; bool none = lines.Count == 0 && !asking && !loose; TopicBar(here, none); Homely(none); bool other = here != drawn; if (other) had = 0; if (other || talkFace == null) talkWas = Mood.Calm; else talkWas = talkFace.Mood; drawn = here; talkFace = null; if (none) { Welcome(to); return; } FrameworkElement hit = null; DateTime before = DateTime.MinValue; bool works = running != null && here == job; int voice = asking || works || thinks || lost ? -1 : lines.FindLastIndex(delegate(Line x) { return !x.Mine; }), at_ = -1; Topic own = Topic.Get(diary, here); Deed deed = own == null ? null : own.Deed; int end = works || asking || thinks ? -1 : EndOf(deed, lines);
            foreach (Line l in lines)
            {
                at_++; DateTime at = Store.Time(l.Time); if (at != DateTime.MinValue && (at - before).TotalMinutes > 30) { TextBlock when = Small(Talk.Upper(Clock.When(at, Moment_))); when.FontSize = 13; when.HorizontalAlignment = HorizontalAlignment.Center; when.Margin = new Thickness(0, before == DateTime.MinValue ? 0 : 14, 0, 8); to.Children.Add(when); } before = at; if (l.With != null) foreach (string f in l.With) to.Children.Add(l.Mine ? Sent_(f, true) : In_(Sent_(f, false))); to.Children.Add(l.Mine ? Bubble(l.Text) : Reply_(Craft.Bare(l.Text), at_ == voice, false, at_ == voice ? Said_(l, at_ == end ? deed : null) : Mood.Calm)); if (sought != null && l.Mine == sought.Mine && l.Time == sought.Time && l.Text == sought.Text) hit = (FrameworkElement)to.Children[to.Children.Count - 1]; if (!l.Mine) { List<Craft.Row> held = Craft.Rows(l.Text); if (held.Count > 1) to.Children.Add(In_(Merits_(held, at_ == voice))); } if (l.By != null) { TextBlock by = Small(l.By); by.FontSize = 13; by.TextWrapping = TextWrapping.Wrap; by.ToolTip = Lang.T("Quem respondeu"); to.Children.Add(In_(by)); } Journey walk = l.Steps == null ? null : Walked(l.Steps); if (walk != null) to.Children.Add(In_(Walk_(walk))); if (at_ == end && at_ != voice) { WrapPanel w = new WrapPanel(); w.Margin = new Thickness(Indent, 10, 0, 6); Resume_(w, deed, false); if (w.Children.Count > 0) to.Children.Add(w); }
            }
            if (works && !lines.Exists(delegate(Line x) { return x.Steps == running.Id; })) { LiveCard_(to, running); In_(liveCard); }
            if (loose) to.Children.Add(Bubble(Which.Cover(m.Asked))); if (lost) to.Children.Add(Reply_(m.Said, true, false, Mood.Sheepish)); if (asking) to.Children.Add(Mulling_(!works || talkFace == null)); else if (!works && voice >= 0) Next_(to, lines[voice], voice == end ? deed : null, voice == lines.Count - 1); if (live && (!works || !thinks)) to.Children.Add(Mulling_(thinks)); ScrollViewer s = Get<ScrollViewer>("TalkScroll"); s.UpdateLayout(); if (hit != null) { s.ScrollToVerticalOffset(Math.Max(0, hit.TranslatePoint(new Point(), to).Y - 40)); return; } s.ScrollToEnd(); if (had == 0 || !Moves || !Window.IsActive || to.Children.Count <= had) return;
            FrameworkElement last_ = (FrameworkElement)to.Children[to.Children.Count - 1]; Glide.Come(last_, 0, Glide.Near, 0, Glide.Calm);
        }
        // ---- one conversation for each subject
        string open_ = Topic.Home, drawn; List<Line> past; string pastOf; // open_: the one chosen by hand, null to follow what is being said; past: its lines, with the ones that are already in the file
        /// The one on the screen.
        string Here { get { return open_ == null && Loose ? Topic.New : open_ != null && (open_ == Topic.New || open_ == Topic.Home || open_ == Topic.Day || Topic.Get(diary, open_) != null) ? open_ : Topic.Now(diary); } }
        List<Line> Shown(string id)
        {
            if (id == Topic.New || id == Topic.Home) return new List<Line>(); if (open_ != id) { List<Line> l = Topic.Lines(diary, id, null); if (id != Topic.Day || l.Count > 0) return l; return l; } string mark = id + diary.Talk.Count + (Topic.Get(diary, id) == null ? 0 : Topic.Get(diary, id).Count); if (pastOf != mark) { past = Topic.Lines(diary, id, example ? null : Folder); pastOf = mark; } return past;
        }
        void WireTopics()
        {
            WirePast(); WireMind(); Get<Button>("TalkNew").Click += delegate { GoTalk(Topic.New); }; TextBox name = Get<TextBox>("TalkRename"); Action<bool> end = delegate(bool keep) { if (name.Visibility != Visibility.Visible) return; string id = Here, to = name.Text.Trim(); name.Visibility = Visibility.Collapsed; Get<TextBlock>("TalkTitle").Visibility = Visibility.Visible; if (keep && to != "") Keep(delegate(Diary d) { Topic t = Topic.Get(d, id); if (t != null) { t.Name = to; t.Named = true; t.Told = 0; d.Dirty = true; } }); }; name.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; end(e.Key == System.Windows.Input.Key.Enter); Get<TextBox>("Ask").Focus(); } }; name.LostKeyboardFocus += delegate { end(true); };
            Button more = Get<Button>("TalkMore"); more.Click += delegate { TopicMenu(Here, more, false); };
        }
        void TopicMenu(string id, FrameworkElement at, bool pointer)
        {
            TextBox name = Get<TextBox>("TalkRename"); Topic now = Topic.Get(diary, id); ContextMenu m = new ContextMenu(); Action<string, string, bool, Action> row = delegate(string glyph, string text, bool can, Action go) { MenuItem i = new MenuItem(); i.Tag = glyph; i.Header = text; i.IsEnabled = can; i.Click += delegate { go(); }; m.Items.Add(i); };
            row("\uE8AC", Lang.T("Mudar o nome"), now != null, delegate { if (Here != id) GoTalk(id); name.Text = now.Name; name.Visibility = Visibility.Visible; Get<TextBlock>("TalkTitle").Visibility = Visibility.Collapsed; name.Focus(); name.SelectAll(); }); Topic near = Recent(4).Find(delegate(Topic t) { return t.Id != id; }); if (now != null && near != null) row("\uE71B", Lang.T("Juntar com “") + near.Name + "”", true, delegate { Keep(delegate(Diary d) { Topic.Merge(d, id, near.Id); }); GoTalk(near.Id); });
            m.Items.Add(new Separator()); row("\uE74D", Lang.T("Apagar esta conversa"), id != Topic.New && id != Topic.Home, delegate { bool was = Here == id; Keep(delegate(Diary d) { Topic.Erase(d, id, example ? null : Folder); }); Papers.Forget(); if (was) open_ = Topic.Home; pastOf = null; shelf = null; shownTalk = null; TalkPage_(); }); m.PlacementTarget = at; m.Placement = pointer ? System.Windows.Controls.Primitives.PlacementMode.MousePoint : System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true;
        }
        void GoTalk(string id) { open_ = id; sought = null; TalkPage_(); Get<TextBox>("Ask").Focus(); }
        void TopicBar(string here, bool none) { Get<TextBlock>("TalkTitle").Text = here == Topic.New || here == Topic.Home ? Lang.T("Nova conversa") : Topic.Title(diary, here); Get<Button>("TalkMore").Visibility = If(!none); Get<Button>("TalkNew").IsEnabled = here != Topic.New && here != Topic.Home || !none; }
        List<Topic> Recent(int most) { List<Topic> l = new List<Topic>(diary.Topics); l.Sort(delegate(Topic a, Topic b) { return string.CompareOrdinal(b.Time, a.Time); }); if (l.Count > most) l.RemoveRange(most, l.Count - most); return l; }

        // ---- files that go along
        readonly List<string> clips = new List<string>(); Action clipLook; readonly Dictionary<string, ImageSource> thumbs = new Dictionary<string, ImageSource>();
        void WireClips(TextBox box, TextBlock hint)
        {
            Get<Button>("Attach").Click += delegate { Microsoft.Win32.OpenFileDialog o = new Microsoft.Win32.OpenFileDialog(); o.Multiselect = true; o.Title = Lang.T("Anexar"); o.Filter = Lang.T("Documentos e imagens|*.") + (Papers.Texts + " " + Papers.Pictures + " " + Film.Kinds).Replace(" ", ";*."); if (o.ShowDialog(Window) == true) Clip(o.FileNames); box.Focus(); };
            Grid page_ = Get<Grid>("TalkPage"); string was = hint.Text; DragEventHandler over = delegate(object s, DragEventArgs e) { bool ok = e.Data.GetDataPresent(DataFormats.FileDrop); if (!ok) return; e.Effects = DragDropEffects.Copy; e.Handled = true; hint.Text = Lang.T("Solte para anexar"); }; page_.PreviewDragEnter += over; page_.PreviewDragOver += over; page_.PreviewDragLeave += delegate { hint.Text = was; }; page_.PreviewDrop += delegate(object s, DragEventArgs e) { hint.Text = was; string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; e.Handled = true; Clip(f); box.Focus(); };
            CommandManager.AddPreviewCanExecuteHandler(box, delegate(object s, CanExecuteRoutedEventArgs e) { if (e.Command == ApplicationCommands.Paste && Pasted()) { e.CanExecute = true; e.Handled = true; } }); CommandManager.AddPreviewExecutedHandler(box, delegate(object s, ExecutedRoutedEventArgs e) { if (e.Command != ApplicationCommands.Paste || !Pasted()) return; e.Handled = true; try { if (Clipboard.ContainsFileDropList()) { string[] f = new string[Clipboard.GetFileDropList().Count]; Clipboard.GetFileDropList().CopyTo(f, 0); Clip(f); return; } System.Windows.Media.Imaging.BitmapSource b = Clipboard.GetImage(); if (b == null) return; string at = System.IO.Path.Combine(Papers.Temp, "Imagem colada " + DateTime.Now.ToString("HH'h'mm'm'ss") + ".png"); using (FileStream to = File.Create(at)) { System.Windows.Media.Imaging.PngBitmapEncoder p = new System.Windows.Media.Imaging.PngBitmapEncoder(); p.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); p.Save(to); } Clip(new string[] { at }); } catch (System.Runtime.InteropServices.ExternalException) { Fail_(Lang.T("O Windows não deixou colar agora. Tente de novo.")); } catch (IOException) { Fail_(Lang.T("Não consegui guardar a imagem colada.")); } });
        }
        static bool Pasted() { try { return Clipboard.ContainsFileDropList() || Clipboard.ContainsImage() && !Clipboard.ContainsText(); } catch (System.Runtime.InteropServices.ExternalException) { return false; } }
        void Clip(string[] files)
        {
            talkTrouble = null; foreach (string f in files) { if (clips.Contains(f)) continue; if (!Papers.Takes(f) || !File.Exists(f)) { talkTrouble = Lang.T("Ainda não leio ") + System.IO.Path.GetFileName(f) + ". " + Papers.No; continue; } if (!Papers.Video(f) && new FileInfo(f).Length > 40 << 20) { talkTrouble = System.IO.Path.GetFileName(f) + Lang.T(" passa de 40 MB, grande demais para eu ler."); continue; } if (clips.Count == 5) { talkTrouble = Lang.T("Cinco arquivos por vez, no máximo."); break; } clips.Add(f); } Clips_(); TalkPage_();
            ThreadPool.QueueUserWorkItem(delegate { try { Papers.Sweep(Papers.Temp, Papers.Folder(false), DateTime.Now); } catch (IOException) { } catch (UnauthorizedAccessException) { } }); // pasted pictures are only copies
        }
        void Clips_()
        {
            WrapPanel w = Get<WrapPanel>("Clips"); w.Children.Clear(); w.Visibility = If(clips.Count > 0); foreach (string f in clips) { string file = f; StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Children.Add(Mark_(file, 34)); TextBlock t = new TextBlock(); t.Text = System.IO.Path.GetFileName(file); t.MaxWidth = 190; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(10, 0, 6, 1); t.ToolTip = file; s.Children.Add(t); Button x = Tiny("\uE711", Lang.T("Tirar ") + t.Text, true, delegate { clips.Remove(file); Clips_(); }); s.Children.Add(x); Border b = new Border(); b.CornerRadius = new CornerRadius(12); b.Padding = new Thickness(6); b.Margin = new Thickness(0, 0, 8, 0); b.SetResourceReference(Border.BackgroundProperty, "Fill"); b.Child = s; w.Children.Add(b); } if (clipLook != null) clipLook();
        }
        ImageSource Thumb(string file) { ImageSource i; if (thumbs.TryGetValue(file, out i)) return i; if (thumbs.Count > 40) thumbs.Clear(); if (Papers.Picture(file) && File.Exists(file)) try { System.Windows.Media.Imaging.BitmapImage b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = 480; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); i = b; } catch (IOException) { } catch (NotSupportedException) { } catch (FileFormatException) { } catch (UnauthorizedAccessException) { } catch (System.Runtime.InteropServices.COMException) { } return thumbs[file] = i; }
        FrameworkElement Mark_(string file, double size)
        {
            Border b = new Border(); b.Width = b.Height = size; b.CornerRadius = new CornerRadius(size / 4); ImageSource i = Thumb(file); if (i != null) { ImageBrush p = new ImageBrush(i); p.Stretch = Stretch.UniformToFill; b.Background = p; return b; } string k = System.IO.Path.GetExtension(file).TrimStart('.').ToUpperInvariant(); b.SetResourceReference(Border.BackgroundProperty, "Track"); TextBlock t = new TextBlock(); t.Text = k; t.FontSize = k.Length > 3 ? size * .26 : size * .3; t.FontWeight = FontWeights.Bold; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; b.Child = t; return b;
        }
        /// A file in the conversation. A click opens it in the program of the user.
        FrameworkElement Sent_(string file, bool mine)
        {
            bool there = example || File.Exists(file); string name = System.IO.Path.GetFileName(file); ImageSource i = Thumb(file); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 0); b.Padding = new Thickness(0); b.IsEnabled = there && Papers.Takes(file); b.ToolTip = there ? Lang.T("Abrir ") + name : name + Lang.T(" não está mais aqui"); AutomationProperties.SetName(b, (mine ? Lang.T("Você mandou ") : Lang.T("Arquivo criado: ")) + name); b.Click += delegate { Open(file); }; if (i != null) { Border p = new Border(); double w = Math.Min(240, i.Width), h = w * i.Height / i.Width; if (h > 260) { h = 260; w = h * i.Width / i.Height; } p.Width = w; p.Height = h; p.CornerRadius = new CornerRadius(16); ImageBrush u = new ImageBrush(i); u.Stretch = Stretch.UniformToFill; p.Background = u; b.Content = p; return b; }
            StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Children.Add(Mark_(file, 40)); StackPanel q = new StackPanel(); q.VerticalAlignment = VerticalAlignment.Center; q.Margin = new Thickness(12, 0, 8, 0); TextBlock t = new TextBlock(); t.Text = name; t.FontWeight = FontWeights.SemiBold; t.MaxWidth = 300; t.TextTrimming = TextTrimming.CharacterEllipsis; q.Children.Add(t); q.Children.Add(Small(!there ? Lang.T("Não está mais aqui") : mine ? Lang.T("Abrir") : Lang.T("Em Documentos, pasta Box Box"))); s.Children.Add(q); Border c = new Border(); c.CornerRadius = new CornerRadius(16); c.Padding = new Thickness(10); c.SetResourceReference(Border.BackgroundProperty, mine ? "Mine" : "Fill"); c.Child = s; b.Content = c; return b;
        }
        /// What the person said: short, at the right, in the color of the brand.
        FrameworkElement Bubble(string text)
        {
            TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; t.FontSize = 14.5; t.LineHeight = 21; Border b = new Border(); b.Child = t; b.MaxWidth = 520; b.Margin = new Thickness(44, 18, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Right; b.Padding = new Thickness(14, 8, 14, 9); b.CornerRadius = new CornerRadius(16, 16, 5, 16); b.SetResourceReference(Border.BackgroundProperty, "Mine"); t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); AutomationProperties.SetName(b, Lang.T("Você: ") + text); b.ContextMenu = Copies_(text); return b;
        }
        const double Indent = 46; Face talkFace;
        /// What he says stands on the page itself, bigger, because it is what one came to read. The face is beside the last thing he said, and thinks while the answer does not come.
        FrameworkElement Reply_(string text, bool last, bool thinking, Mood mood)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 14, 0, 0); g.Background = System.Windows.Media.Brushes.Transparent; g.ContextMenu = Copies_(text); if (last) { Talker_(thinking ? Mood.Thinking : mood); talkFace.Margin = new Thickness(0, -4, 0, 0); g.Children.Add(talkFace); }
            TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; t.FontSize = 15.5; t.LineHeight = 24; t.MaxWidth = 680; t.HorizontalAlignment = HorizontalAlignment.Left; t.Margin = new Thickness(Indent, 0, 0, 0); t.SetResourceReference(TextBlock.ForegroundProperty, thinking ? "SoftText" : "Text"); g.Children.Add(t); AutomationProperties.SetName(t, "Box Box: " + text); return g;
        }
        /// What he held himself to in a work, and where each point is met. Quiet, because the work is what one came to read. In the last answer, a click on a point begins the sentence that changes it.
        FrameworkElement Merits_(List<Craft.Row> rows, bool can)
        {
            StackPanel all = new StackPanel(); all.MaxWidth = 680; all.HorizontalAlignment = HorizontalAlignment.Left; all.Margin = new Thickness(0, 12, 0, 0); TextBlock head = Small(rows[0].Text); head.TextWrapping = TextWrapping.Wrap; all.Children.Add(head); for (int i = 1; i < rows.Count; i++)
            {
                Craft.Row r = rows[i]; int n = i; DockPanel p = new DockPanel(); TextBlock g = Symbol(r.State == 1 ? "\uE73E" : r.State == 0 ? "\uE783" : "\uE9CE", r.State == 1 ? "Good" : r.State == 0 ? "Hot" : "SoftText"); g.FontSize = 13; g.Width = 24; g.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(g); StackPanel q = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(r.Text); t.TextWrapping = TextWrapping.Wrap; t.FontSize = 13.5; q.Children.Add(t);
                string note = r.State == 1 ? r.Note : r.State == 0 ? Lang.T("Falta: ", "missing") + r.Note : null; if (note != null) { TextBlock w = Small(note); w.FontSize = 13; w.TextWrapping = TextWrapping.Wrap; q.Children.Add(w); } p.Children.Add(q); string name = r.Text + (r.State == 1 ? Lang.T(", cumprido") : r.State == 0 ? Lang.T(", falta") : Lang.T(", não conferido")); if (!can) { p.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetName(p, name); all.Children.Add(p); continue; }
                Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 2, -10, -2); b.Content = p; b.ToolTip = Lang.T("Mudar este critério"); AutomationProperties.SetName(b, name + ". " + Lang.T("Mudar este critério")); b.Click += delegate { TextBox box = Get<TextBox>("Ask"); box.Text = Lang.T("Troca o critério ") + n + Lang.T(" por "); box.Focus(); box.CaretIndex = box.Text.Length; }; all.Children.Add(b);
            }
            if (rows[0].Note != null) { TextBlock more = Small(rows[0].Note); more.TextWrapping = TextWrapping.Wrap; more.Margin = new Thickness(0, 6, 0, 0); all.Children.Add(more); } return all;
        }
        /// Files and steps start where the words of the answer start.
        static FrameworkElement In_(FrameworkElement e) { Thickness m = e.Margin; e.Margin = new Thickness(Indent + m.Left, m.Top + 4, m.Right, m.Bottom); return e; }
        ContextMenu Copies_(string text) { ContextMenu m = new ContextMenu(); MenuItem i = new MenuItem(); i.Tag = "\uE8C8"; i.Header = Lang.T("Copiar"); i.Click += delegate { Copy_(text); }; m.Items.Add(i); return m; }
        /// What there is to do with the last answer: take it along or, when a task stopped halfway, go on with it.
        void Next_(StackPanel to, Line l, Deed d, bool ends)
        {
            Button copy = Tiny("\uE8C8", Lang.T("Copiar a resposta"), true, null_); copy.Click += delegate { if (!Copy_(Craft.Bare(l.Text))) return; copy.Content = "\uE73E"; copy.ToolTip = Lang.T("Copiada"); AutomationProperties.SetName(copy, Lang.T("Copiada")); }; WrapPanel w = new WrapPanel(); w.Margin = new Thickness(Indent, 10, 0, 6); copy.Margin = new Thickness(0, 0, 8, 0); w.Children.Add(copy); Resume_(w, d, ends); if (w.Children.Count == 1) Retry_(w, l); to.Children.Add(w);
        }
        /// After two days he no longer holds the thread of a task: it has to be asked again.
        internal static bool Fresh_(Deed d, DateTime now) { return (now - Store.Time(d.Time)).TotalHours < 48; }

        // ---- what is kept
        void Kept_()
        {
            if (page == "day") { Day_(); return; } if (page == "tasks") { Tasks_(); return; } if (page == "mind") Mind_();
        }
        /// What there is of each kind goes to a card; what there is not, to the list of things to try.
        void DayCards(StackPanel to, DateTime now, List<string[]> untried)
        {
            Going(to); Doubts(to); if (diary.Marks.Count > 0) Part_(to, Lang.T("Marcado"), null, delegate(StackPanel s) { foreach (Alarm x in diary.Marks) { Alarm a = x; DateTime at = Store.Time(a.At); int left = Math.Max(0, (int)(at - now).TotalSeconds); Entry(s, a.Text == "" ? a.Kind == "timer" ? "Timer" : Lang.T("Alarme") : a.Text, a.Kind == "timer" ? Lang.T("Faltam ") + (left >= 3600 ? left / 3600 + ":" : "") + (left / 60 % 60).ToString(left >= 3600 ? "00" : "0") + ":" + (left % 60).ToString("00") : Talk.Upper(Clock.When(at, now)), Lang.T("Cancelar"), delegate { Keep(delegate(Diary d) { int i = d.Alarms.FindIndex(delegate(Alarm y) { return y.At == a.At && y.Text == a.Text; }); if (i >= 0) { d.Alarms.RemoveAt(i); d.Dirty = true; } }); }); } }); else untried.Add(new string[] { Lang.T("Lembretes e timers"), Lang.T("me lembra de pausar em 40 minutos") });
            Agenda_(to, now); List<Item> list = diary.Missing; if (diary.Shopping.Count > 0) Part_(to, Lang.T("Compras"), list.Count == 0 ? Up_(Lang.T("tudo comprado")) : list.Count == 1 ? "1 item" : list.Count + Lang.T(" itens"), delegate(StackPanel s) { foreach (Item x in showGone ? diary.Shopping : list) { string name = x.Name; CheckBox c = new CheckBox(); c.Content = name; c.IsChecked = x.Done; c.Style = (Style)Window.Resources["Tick"]; c.Click += delegate { bool on = c.IsChecked == true; Keep(delegate(Diary d) { Item i = d.Shopping.Find(delegate(Item y) { return y.Name == name; }); if (i != null) { i.Done = on; d.Dirty = true; } }); }; s.Children.Add(c); } int gone = diary.Shopping.Count - list.Count; if (gone > 0) { StackPanel b = new StackPanel(); b.Orientation = Orientation.Horizontal; b.Margin = new Thickness(0, 8, 0, 4); b.Children.Add(Chip(showGone ? Lang.T("Esconder comprados") : gone == 1 ? Lang.T("Ver 1 comprado") : Lang.T("Ver ") + gone + Lang.T(" comprados"), delegate { showGone = !showGone; TalkPage_(); })); b.Children.Add(Chip(Lang.T("Limpar"), delegate { Keep(delegate(Diary d) { d.Shopping.RemoveAll(delegate(Item i) { return i.Done; }); d.Dirty = true; }); })); s.Children.Add(b); } }); else untried.Add(new string[] { Lang.T("Lista de compras"), Lang.T("põe café e leite na lista") });
            if (diary.Money.Count > 0) Part_(to, Lang.T("Gastos do mês"), Talk.Money(diary.Spent("month", null, now)), delegate(StackPanel s) { Purse_(s, now); }); else untried.Add(new string[] { Lang.T("Gastos"), Lang.T("gastei 40 no iFood") });
            List<Pact> open = diary.Open.FindAll(delegate(Pact x) { return !x.Unsure; }); if (open.Count > 0) Part_(to, Lang.T("Combinados"), null, delegate(StackPanel s) { foreach (Pact x in open) { Pact p = x; DateTime due = Store.Time(p.Due); Entry(s, p.What, (p.Mine ? Lang.T("Você prometeu") : Lang.T("Prometeram a você")) + (due == DateTime.MinValue ? "" : due < now ? Lang.T(", venceu ") + Clock.When(due, now) : Lang.T(", até ") + (due.TimeOfDay == TimeSpan.Zero ? Clock.Day(due, now) : Clock.When(due, now))), Lang.T("Feito"), delegate { Keep(delegate(Diary d) { Pact i = d.Pacts.Find(delegate(Pact y) { return y.What == p.What && y.Time == p.Time; }); if (i != null) { i.Done = true; d.Dirty = true; } }); }); } }); else untried.Add(new string[] { Lang.T("Combinados"), Lang.T("fiquei de mandar o contrato sexta") });
            Jots(to, Lang.T("Notas"), diary.Notes, delegate(Diary d) { return d.Notes; }); if (diary.Notes.Count == 0) untried.Add(new string[] { Lang.T("Notas"), Lang.T("anota trocar a pasta térmica") });
            Recipes_(to); if (diary.Recipes.Count == 0 && untried.Count > 0) untried.Add(new string[] { Lang.T("Receitas"), Lang.T("minhas receitas") });
        }
        void Try_(StackPanel to, string title, List<string[]> all)
        {
            Part_(to, title, null, delegate(StackPanel s) { foreach (string[] x in all) { string say = x[1]; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 2, -10, -2); DockPanel p = new DockPanel(); TextBlock go = new TextBlock(); go.Text = "\uE70F"; go.Style = (Style)Window.Resources["Glyph"]; go.FontSize = 13; go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(12, 0, 0, 0); go.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); DockPanel.SetDock(go, Dock.Right); p.Children.Add(go); StackPanel q = new StackPanel(); p.Children.Add(q); TextBlock n = new TextBlock(); n.Text = x[0]; n.FontWeight = FontWeights.SemiBold; n.FontSize = 13; TextBlock e = Small("“" + Up_(say) + "”"); q.Children.Add(n); q.Children.Add(e); b.Content = p; b.ToolTip = Lang.T("Colocar no campo de texto"); AutomationProperties.SetName(b, x[0] + ": " + say); b.Click += delegate { if (page == "mind") Page("talk"); TextBox box = Get<TextBox>(page == "day" ? "DayAsk" : "Ask"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; }; s.Children.Add(b); } });
        }
        void Part_(StackPanel to, string title, string aside, Action<StackPanel> fill)
        {
            Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(20, 16, 20, 16); b.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, 0, 0); StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = title; t.Style = (Style)Window.Resources["CardHead"]; t.FontSize = 16; t.TextWrapping = TextWrapping.Wrap; Header_ d = new Header_(t, aside == null ? null : Small(aside)); d.Margin = new Thickness(0, 0, 0, 4); s.Children.Add(d); fill(s); b.Child = s; to.Children.Add(b);
        }
        void Entry(StackPanel to, string text, string sub, string act, Action click)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 3); Button x = Tiny(act == Lang.T("Feito") ? "\uE73E" : "\uE711", act + ": " + text, true, click); x.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(x, Dock.Right); d.Children.Add(x); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); if (sub != null) { TextBlock m = Small(sub); m.FontSize = 12.5; s.Children.Add(m); } d.Children.Add(s); to.Children.Add(d);
        }
        void Jots(StackPanel to, string title, List<Jot> l, Func<Diary, List<Jot>> where)
        {
            if (l.Count == 0) return; Part_(to, title, l.Count > 6 ? Up_(Lang.T("últimas 6 de ")) + l.Count : null, delegate(StackPanel s) { for (int i = l.Count - 1; i >= Math.Max(0, l.Count - 6); i--) { Jot j = l[i]; Entry(s, j.Text, null, Lang.T("Apagar"), delegate { Keep(delegate(Diary d) { List<Jot> all = where(d); int at = all.FindIndex(delegate(Jot y) { return y.Text == j.Text && y.Time == j.Time; }); if (at >= 0) { all.RemoveAt(at); d.Dirty = true; } }); }); } });
        }
        /// The month by group, the biggest first, and how much of the budget is gone.
        void Purse_(StackPanel to, DateTime now)
        {
            DateTime[] r = Purse.Range("month", now); Dictionary<string, decimal> sum = new Dictionary<string, decimal>(); decimal all = 0, got = 0; foreach (Spend s in diary.Money) { DateTime d = Store.Time(s.Time); if (d < r[0] || d >= r[1]) continue; if (s.Earned) { got += s.Value; continue; } string g = s.Group ?? "Outros"; sum[g] = (sum.ContainsKey(g) ? sum[g] : 0) + s.Value; all += s.Value; }
            if (diary.Budget > 0) { double part = (double)(all / diary.Budget); to.Children.Add(Bar(part, part >= 1 ? "Bad" : part >= .8 ? "Hot" : "Accent", 6)); TextBlock t = Small(part >= 1 ? Lang.T("Passou ") + Talk.Money(all - diary.Budget) + Lang.T(" do orçamento de ") + Talk.Money(diary.Budget) : Lang.T("Restam ") + Talk.Money(diary.Budget - all) + Lang.T(" de ") + Talk.Money(diary.Budget)); t.Margin = new Thickness(0, 5, 0, 6); to.Children.Add(t); }
            List<string> order = new List<string>(sum.Keys); order.Sort(delegate(string a, string b) { return sum[b].CompareTo(sum[a]); }); decimal most = order.Count > 0 ? sum[order[0]] : 1; for (int i = 0; i < order.Count && i < 5; i++) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 7, 0, 3); TextBlock v = Small(Talk.Money(sum[order[i]])); DockPanel.SetDock(v, Dock.Right); d.Children.Add(v); TextBlock n = new TextBlock(); n.Text = Lang.T(order[i]); n.FontSize = 13; d.Children.Add(n); to.Children.Add(d); to.Children.Add(Bar((double)(sum[order[i]] / most), "SoftText", 3)); } if (order.Count == 0) to.Children.Add(Small(Lang.T("Nenhum gasto neste mês."))); if (got > 0) { TextBlock t = Small(Lang.T("Entrou ") + Talk.Money(got)); t.Margin = new Thickness(0, 9, 0, 0); to.Children.Add(t); }
        }
        FrameworkElement Bar(double part, string color, double high)
        {
            Grid g = new Grid(); g.Height = high; g.Margin = new Thickness(0, 2, 0, 0); part = Math.Max(.01, Math.Min(1, part)); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions[0].Width = new GridLength(part, GridUnitType.Star); g.ColumnDefinitions[1].Width = new GridLength(1 - part, GridUnitType.Star); Border back = new Border(), on = new Border(); back.CornerRadius = on.CornerRadius = new CornerRadius(high / 2); back.SetResourceReference(Border.BackgroundProperty, "Fill"); on.SetResourceReference(Border.BackgroundProperty, color); Grid.SetColumnSpan(back, 2); g.Children.Add(back); g.Children.Add(on); return g;
        }

        /// For the pictures: files coming, going and waiting to be sent.
        internal void SampleClips(string picture) { diary.Talk.RemoveRange(0, Math.Max(0, diary.Talk.Count - 2)); diary.Heard(true, Lang.T("Quanto deu a farmácia? Põe numa planilha"), Moment_, new List<string> { picture }); diary.Heard(false, Lang.T("Deu R$ 48,90. Criei Farmácia.xlsx em Documentos, pasta Box Box."), Moment_, new List<string> { @"C:\Documentos\Box Box\" + Lang.T("Farmácia.xlsx") }); clips.Add(@"C:\Documentos\" + Lang.T("Contrato de aluguel.pdf")); clips.Add(picture); open_ = null; Clips_(); TalkPage_(); }
        /// For the pictures: who answered, and one that took the place of another.
        internal void SampleWho()
        {
            Only(); diary.Talk.RemoveRange(0, Math.Max(0, diary.Talk.Count - 2)); string[][] said = { new string[] { Lang.T("Quanto tempo o arroz integral leva para cozinhar?"), Lang.T("Uns 40 minutos em fogo baixo, com duas xícaras e meia de água para cada uma de arroz."), "gemini-helium, Google Gemini." }, new string[] { Lang.T("E na panela de pressão?"), Lang.T("Uns 20 minutos depois que pega pressão, com menos água: duas xícaras."), "qwen/qwen3-32b, OpenRouter. " + Lang.T("No lugar de ") + "gemini-helium: " + Relief.Word("minute") + Lang.T(", descansa até ") + Clock.Hour(Moment_.AddMinutes(1)) + "." } };
            foreach (string[] s in said) { diary.Heard(true, s[0], Moment_); diary.Heard(false, s[1], Moment_); diary.Talk[diary.Talk.Count - 1].By = s[2]; } open_ = null; TalkPage_();
        }
        /// For the pictures: subjects with something said in each one, one of them left halfway.
        internal void SampleTalk(bool open, bool find, bool half)
        {
            string[][] said = { new string[] { Lang.T("Abre a Steam e acha os jogos mais vendidos"), Lang.T("Os três primeiros são Stardew Valley, Hades II e Balatro.") }, new string[] { Lang.T("Qual hotel em Gramado aceita crianças?"), Lang.T("Achei quatro. O mais barato tem café da manhã e fica a 600 m do centro.") }, new string[] { Lang.T("Traduz meu currículo para o inglês"), Lang.T("Cheguei até aqui: abri o arquivo. Daí não consegui salvar a cópia.") } }; List<Line> old = new List<Line>(); int i = 0;
            foreach (Topic t in diary.Topics) { if (i >= said.Length) break; foreach (int k in new int[] { 0, 1 }) { Line l = new Line(); l.Mine = k == 0; l.Text = said[i][k]; l.Time = t.Time; l.Topic = t.Id; old.Insert(0, l); } if (i == 2) t.Deed = new Deed { Request = said[i][0], Said = said[i][1], Time = t.Time }; i++; } old.Sort(delegate(Line a, Line b) { int c = string.CompareOrdinal(a.Time, b.Time); return c != 0 ? c : (b.Mine ? 1 : 0) - (a.Mine ? 1 : 0); }); diary.Talk.InsertRange(0, old); if (open && diary.Topics.Count > 0) open_ = diary.Topics[half ? Math.Min(2, diary.Topics.Count - 1) : 0].Id; if (find) Get<TextBox>("PastFind").Text = Lang.T("hotel"); shownTalk = null; TalkPage_();
        }
        /// The sample with everything going on at once, for looking at the screen.
        static Diary Busy_()
        { Only();
            Diary d = SampleDiary(); DateTime n = new DateTime(2026, 12, 25, 17, 52, 0); Around a = new Around(); a.Now = n; a.Stats = Example(true); d.Setup.Ear = true; d.Setup.Voice = "windows"; d.Setup.Name = "Ana"; d.Setup.Listen = "en"; Recipe r = Cook.FromText(Lang.T("Bolo de cenoura\nIngredientes\n3 cenouras\n4 ovos\n2 xícaras de farinha\nModo de preparo\nBata as cenouras com os ovos no liquidificador.\nJunte a farinha e misture até ficar liso.\nAsse por 40 minutos em forno médio.")); Cook.Save(d, r, n); Cook.Start(d, r, n); d.Stove.Step = 2; foreach (string s in new string[] { Lang.T("abre o mercado"), Lang.T("arroz 5 quilos 25 reais"), Lang.T("leite 1 litro 6 reais"), Lang.T("marca dentista segunda às 15h") }) Brain.Answer(s, d, a);
            foreach (string s in new string[] { Lang.T("Precisamos sair daqui antes que escureça."), Lang.T("O caminhão está atrás do posto.") }) { Jot j = new Jot(); j.Text = s; j.Time = Store.Stamp(n); d.Captions.Add(j); } Pact p = new Pact(); p.What = Lang.T("Mandar a planilha até amanhã"); p.Unsure = true; p.Time = Store.Stamp(n); d.Pacts.Add(p); Product g = new Product(); g.Name = Lang.T("Notebook usado"); g.Price = "R$ 3.200"; g.Least = "R$ 2.900"; d.Setup.Products.Add(g); d.Chores = SampleChores(); return d;
        }
        internal static Diary SampleDiary()
        { Only();
            Diary d = new Diary(); DateTime n = new DateTime(2026, 12, 25, 17, 52, 0); Around a = new Around(); a.Stats = Example(true); a.Now = n; a.Games = Sample().Games; string[] say = { Lang.T("meu orçamento é 1500"), Lang.T("gastei 249,90 na steam"), Lang.T("gastei 320 no mercado"), Lang.T("gastei 86 no ifood"), Lang.T("gastei 40 no uber"), Lang.T("põe café, leite e pão na lista"), Lang.T("já comprei o leite"), Lang.T("fiquei de mandar o contrato pro Rafa segunda"), Lang.T("anota trocar a pasta térmica"), Grand ? Lang.T("lembra que eu jogo em 4K a 240 Hz") : Lang.T("lembra que eu jogo BF6 a 60 FPS") }; foreach (string s in say) Brain.Answer(s, d, a);
            foreach (string s in new string[] { Lang.T("o que está segurando o jogo?"), Grand ? Lang.T("quanto joguei Cyberpunk?") : Lang.T("quanto joguei GTA?"), Lang.T("me lembra de pausar em 40 minutos"), Lang.T("15% de 340"), Lang.T("timer de 10 minutos pro arroz") }) { Reply r = Brain.Answer(s, d, a); d.Heard(true, s, n); d.Heard(false, r.Text, n); } int back = 40; foreach (string s in new string[] { Lang.T("Jogos mais vendidos da Steam"), Lang.T("Viagem para Gramado"), Lang.T("Currículo em inglês") }) { Topic t = new Topic(); t.Id = "ex" + back; t.Name = s; t.Named = true; t.Count = 8; t.Time = Store.Stamp(n.AddMinutes(-back)); d.Topics.Add(t); back *= 38; } return d;
        }
    }
}
