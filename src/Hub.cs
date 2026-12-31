using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What the person asks for at this hour, counted in what was already asked and played. It is never a guess: with fewer than three days of it there is nothing to say.
    public sealed class Habit
    {
        internal const int Least = 3, Back = 45; const double Near = 90; public string Text { get; set; } public int Days { get; set; } public bool Game { get; set; }
        static double Apart(DateTime a, DateTime b) { double m = Math.Abs(a.TimeOfDay.TotalMinutes - b.TimeOfDay.TotalMinutes); return Math.Min(m, 1440 - m); }
        /// What may not be offered again: secrets, money, and what only made sense in the middle of a conversation.
        internal static bool Fits(Line l)
        {
            if (l == null || !l.Mine || l.Out || string.IsNullOrEmpty(l.Text) || l.Text.Length > 90 || l.With != null && l.With.Count > 0 || Which.Cover(l.Text) != l.Text) return false; string p = Talk.Plain(l.Text).Trim(); if (Talk.Words(p).Count < 2) return false;
            return !Regex.IsMatch(p, @"\b(?:senha|password|codigo|code|pin|cpf|cartao|card|pix|token|chave|pag(?:a|ar|ue)|pay|compr\w+|buy|transfer\w+|gastei|spent|apag\w+|delet\w+|exclu\w+|delete|remove\w*|format\w*)\b") && !Regex.IsMatch(p, @"^(?:sim|nao|ok|isso|continua|de novo|tenta de novo|para|pode|agora|e |mas |yes|no|go on|again|stop)\b") && !Deed.Corrects(l.Text) && !Deed.Amends(l.Text);
        }
        /// The same request, or the same game, in three days or more near this hour, and not yet today. null when there is none.
        internal static Habit Find(List<Line> talk, List<Session> played, DateTime now)
        {
            Dictionary<string, HashSet<DateTime>> days = new Dictionary<string, HashSet<DateTime>>(); Dictionary<string, string> says = new Dictionary<string, string>(); HashSet<string> today = new HashSet<string>(); Action<string, string, DateTime> see = delegate(string key, string text, DateTime t) { if (key.Length < 3 || t == DateTime.MinValue || t > now || (now.Date - t.Date).TotalDays > Back) return; if (t.Date == now.Date) { today.Add(key); return; } if (Apart(t, now) > Near) return; HashSet<DateTime> d; if (!days.TryGetValue(key, out d)) days[key] = d = new HashSet<DateTime>(); d.Add(t.Date); says[key] = text; };
            foreach (Line l in talk ?? new List<Line>()) if (Fits(l)) see("p" + Regex.Replace(Talk.Plain(l.Text), @"[^a-z0-9]+", " ").Trim(), l.Text.Trim(), Store.Time(l.Time)); foreach (Session s in played ?? new List<Session>()) if (!string.IsNullOrEmpty(s.Name) && s.Seconds >= 300) see("j" + s.Name, s.Name, Store.Time(s.When));
            string best = null; foreach (KeyValuePair<string, HashSet<DateTime>> k in days) { if (k.Value.Count < Least || today.Contains(k.Key)) continue; if (best == null || k.Value.Count > days[best].Count || k.Value.Count == days[best].Count && string.CompareOrdinal(k.Key, best) > 0) best = k.Key; } return best == null ? null : new Habit { Text = says[best], Days = days[best].Count, Game = best[0] == 'j' };
        }
    }

    /// The first tile of the part of the agent: what it is doing now, what stopped for lack of the person, or, with nothing going on, how the last thing ended and what is usually asked at this hour.
    sealed partial class Ui
    {
        sealed class Amid_ { public string Kind, Title, Under, Aside, Word, Tail; public Action Go; public bool Live, Asks; }
        string hubSample_; Habit habit_; string habitAt_; bool Hubs_ { get { return part_ == "agent"; } }
        void Said_(string id, string say, bool send) { Close_(); Page("talk"); if (id != null) GoTalk(id); if (say == null) return; if (send) { if (!example) AskFor(say); } else Put_(say); }
        Amid_ Now__()
        {
            if (example) return SampleNow_(); int state = Amid.State(); if (state != Amid.None)
            {
                Follow_(); Journey j = running; Reach r = Reach.One; string asked = Which.Cover(Deed.First(j == null ? r.Request : j.Request ?? r.Request)); if (state == Amid.Works) return new Amid_ { Kind = "work", Title = asked, Under = j != null && !string.IsNullOrEmpty(j.Now) ? j.Now : r.Say, Aside = j == null || j.Steps.Count == 0 ? Lang.T("Trabalhando") : Lang.T("Passo ") + (j.Cut + j.Steps.Count), Word = Lang.T("Parar"), Go = delegate { Reach.Stop(); }, Live = true };
                return new Amid_ { Kind = "asks", Title = j != null && !string.IsNullOrEmpty(j.Wait) ? j.Wait : r.Say, Under = asked, Aside = Lang.T("Esperando você"), Word = Lang.T("Responder"), Go = delegate { Said_(null, null, false); }, Live = true, Asks = true };
            }
            if (pending != null) return new Amid_ { Kind = "think", Title = Which.Cover(lastAsked ?? Lang.T("O seu pedido")), Under = askingWho == "" ? null : askingWho, Aside = Musing.Tell(Musing.Thinking, (DateTime.Now - askingAt).TotalSeconds, null), Word = Lang.T("Parar"), Go = delegate { Hush_(); }, Live = true };
            Musing m = Heed; if (m != null && m.Live) return new Amid_ { Kind = "think", Title = m.State == Musing.Hearing ? Lang.T("Ouvindo você") : Which.Cover(m.Asked), Under = string.IsNullOrEmpty(m.Step) ? m.Who : m.Step, Aside = m.Stopping ? Lang.T("Parando…") : Musing.Tell(m.State, m.Seconds, null), Word = m.State == Musing.Hearing || m.Stopping ? null : Lang.T("Parar"), Go = delegate { Hush_(); }, Live = true };
            Seance s = Afloat_.Live.Find(delegate(Seance x) { return x.Query != null; }); if (s != null) return new Amid_ { Kind = "asks", Title = s.Name + Lang.T(" pergunta"), Under = s.Query.Title, Aside = Lang.T("Esperando você"), Word = Lang.T("Ver a pergunta"), Go = delegate { To_("#links"); }, Asks = true };
            List<Topic> half = Digs.Halves(diary, Moment_).FindAll(delegate(Topic x) { return (Moment_ - Store.Time(x.Deed.Time)).TotalDays < 7; }); if (half.Count > 0) return Half__(half); return Last_();
        }
        /// What stopped halfway, with the same way of going on that the conversation has.
        Amid_ Half__(List<Topic> half)
        {
            Topic t = half[0]; Deed d = t.Deed; bool asks = !string.IsNullOrEmpty(d.Question), goes = !asks && Fresh_(d, Moment_); string id = t.Id, again = Deed.First(d.Request ?? ""); return new Amid_ { Kind = asks ? "asks" : "half", Title = asks ? d.Question : Which.Cover(again == "" ? t.Name : again), Under = asks ? Which.Cover(again) : string.IsNullOrEmpty(d.Said) ? d.Half : d.Said, Aside = asks ? Lang.T("Esperando você") : d.Half, Word = asks ? Lang.T("Responder") : goes ? Lang.T("Continuar") : Lang.T("Pedir de novo"), Go = delegate { if (asks) Said_(id, null, false); else Said_(id, goes ? Lang.T("Continua") : again, goes); }, Asks = true, Tail = half.Count == 1 ? null : half.Count == 2 ? Lang.T("E mais 1 parado") : string.Format(Lang.T("E mais {0} parados"), half.Count - 1) };
        }
        /// The last thing it did on the computer, and how it ended.
        Amid_ Last_()
        {
            Topic last_ = null; foreach (Topic t in diary.Topics) if (t.Deed != null && t.Deed.Good && !string.IsNullOrEmpty(t.Deed.Request) && (last_ == null || string.CompareOrdinal(t.Deed.Time, last_.Deed.Time) > 0)) last_ = t; if (last_ == null) return null; Deed d = last_.Deed; DateTime when = Store.Time(d.Time); return new Amid_ { Kind = "done", Title = Which.Cover(Deed.First(d.Request)), Under = d.Said, Aside = Lang.T("Feito ") + Ago_(when) + ", " + when.ToString("HH:mm") };
        }
        Habit Habit_()
        {
            if (example) return hubSample_ == "quieto" || hubSample_ == "novo" || Forced_ ? null : Habit.Find(SampleHabit_(), null, Moment_); string at = diary.Talk.Count + "|" + diaryStamp.Ticks + "|" + book.Sessions.Count + "|" + Moment_.ToString("ddHH") + Moment_.Minute / 15; if (at != habitAt_) { habitAt_ = at; habit_ = Habit.Find(diary.Talk, last.Game == null ? book.Sessions : null, Moment_); } return habit_;
        }
        string Hint_(Habit h) { return string.Format(h.Game ? Lang.T("Jogado em {0} dias perto deste horário") : Lang.T("Pedido em {0} dias perto deste horário"), h.Days); }

        // ---- the drawing
        const double HubGap_ = 12, HubFoot_ = 58; bool Halts_(Amid_ n) { return n.Word != null && (n.Kind == "work" || n.Kind == "think"); } /* what only stops it stands at the side; what goes on with it is under the words */ double Tells_(Amid_ n, double wide) { if (Halts_(n)) { double w = wide - Width__(n.Word, 13.5, true) - 50; return Math.Max(34, 21 * Math.Min(2, Lines_(n.Title, 15, true, w)) + (string.IsNullOrEmpty(n.Under) ? 0 : 3 + 18 * Math.Min(3, Lines_(n.Under, 13, false, w)))); } return 21 * Math.Min(2, Lines_(n.Title, 15, true, wide)) + (string.IsNullOrEmpty(n.Under) ? 0 : 3 + 18 * Math.Min(3, Lines_(n.Under, 13, false, wide))) + (n.Word == null ? 0 : 46) + (n.Tail == null || n.Word != null ? 0 : 20); }
        double[] HubAsk_(double wide)
        {
            if (Forced_) return Colonnade.Ask(2, 2, 3, 3); Amid_ n = Now__(); Habit h = n != null && (n.Live || n.Asks) ? null : Habit_(); if (n == null && h == null) return Colonnade.Ask(2, 2, 3, 3); int need = Under_((n == null ? 0 : Tells_(n, wide)) + (h == null ? 0 : HubFoot_ + (n == null ? 0 : 2 * HubGap_ + 1))); return Colonnade.Ask(2, need, Math.Min(Colonnade.Tallest, need + 1), 4);
        }
        FrameworkElement Hub_(Leaf_ x, double wide, double high, out string key, out string tell)
        {
            Amid_ n = Now__(); Habit h = n != null && (n.Live || n.Asks) ? null : Habit_(); key = tell = ""; if (n == null && h == null) return null; if (n != null) { key = n.Kind + n.Title + n.Under + n.Tail + n.Word + n.Aside; tell = n.Aside + ". " + n.Title; } else tell = h.Text; if (h != null) key += "|" + h.Text + h.Days; x.Live = n != null && n.Live; x.Count = n == null ? null : n.Aside; if (x.Lines == 1) return Few_(n != null ? n.Aside : Lang.T("Nada acontecendo"), n != null && n.Asks ? "Hot" : null);
            Grid all = new Grid(); all.Height = high; double foot = 0; if (h != null) { bool alone = n == null; double told = n == null ? 0 : Math.Min(Tells_(n, wide), 42 + (n.Word == null ? 0 : 46)); if (alone || high >= told + HubFoot_ + 2 * HubGap_ + 1) { FrameworkElement f = Often__(h, wide); if (!alone) { StackPanel low = new StackPanel(); Border cut = Rule(); cut.Margin = new Thickness(0, 0, 0, HubGap_); low.Children.Add(cut); low.Children.Add(f); f = low; f.VerticalAlignment = VerticalAlignment.Bottom; foot = HubFoot_ + HubGap_ + 1; } else f.VerticalAlignment = VerticalAlignment.Top; all.Children.Add(f); } } if (n == null) return all;
            double room = high - foot - (foot > 0 ? HubGap_ : 0); bool side = Halts_(n) || n.Word != null && room < 21 + 46; Button b = null; if (n.Word != null) { Action go = n.Go; b = n.Asks ? Strong_(n.Word, delegate { go(); }) : Act(n.Word, delegate { go(); x.Said = null; }); b.Padding = new Thickness(16, 6, 16, 7); b.FontSize = 13.5; b.VerticalAlignment = side && !Halts_(n) ? VerticalAlignment.Center : VerticalAlignment.Top; b.HorizontalAlignment = HorizontalAlignment.Left; AutomationProperties.SetName(b, n.Word + ": " + n.Title); }
            double across = side ? wide - Width__(n.Word, 13.5, true) - 50 : wide; int most = Math.Max(1, Math.Min(2, (int)((room - (b == null || side ? 0 : 46)) / 21))), lines = Math.Min(most, Lines_(n.Title, 15, true, across)); double left = room - 21 * lines - 3 - (b == null || side ? 0 : 46); int more = string.IsNullOrEmpty(n.Under) ? 0 : Math.Max(0, Math.Min(4, Math.Min((int)(left / 18), Lines_(n.Under, 13, false, across))));
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Top; TextBlock t = Label_(n.Title, 15); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 21; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.MaxHeight = 21 * lines; t.ToolTip = n.Title; s.Children.Add(t); if (more > 0) { TextBlock u = Small(Whole_(n.Under, 13, across, more)); u.LineHeight = 18; u.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; u.MaxHeight = 18 * more; u.TextTrimming = TextTrimming.CharacterEllipsis; u.Margin = new Thickness(0, 3, 0, 0); u.ToolTip = n.Under; s.Children.Add(u); }
            if (b != null && side) { DockPanel d = new DockPanel(); d.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(b, Dock.Right); b.Margin = new Thickness(14, 0, 0, 0); d.Children.Add(b); d.Children.Add(s); all.Children.Add(d); return all; }
            if (b != null) { StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(0, 12, 0, 0); row.Children.Add(b); if (n.Tail != null) { TextBlock e = Brief_(n.Tail); e.VerticalAlignment = VerticalAlignment.Center; e.Margin = new Thickness(14, 0, 0, 0); row.Children.Add(e); } s.Children.Add(row); } all.Children.Add(s); return all;
        }
        /// What is usual at this hour, with how many days say so, and the button that asks for it.
        FrameworkElement Often__(Habit h, double wide)
        {
            string say = h.Game ? Lang.T("Abre o ") + h.Text : h.Text; Button b = Act(h.Game ? Lang.T("Abrir") : Lang.T("Pedir"), delegate { Said_(null, say, true); }); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(14, 0, 0, 0); AutomationProperties.SetName(b, b.Content + ": " + h.Text); DockPanel d = new DockPanel(); d.Height = HubFoot_; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(h.Text, 14); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.MaxHeight = 38; t.ToolTip = h.Text; TextBlock why = Brief_(Hint_(h)); why.ToolTip = why.Text; s.Children.Add(t); s.Children.Add(why); d.Children.Add(s); return d;
        }

        // ---- for the pictures: each moment it can be in
        static List<Line> SampleHabit_() { List<Line> l = new List<Line>(); foreach (int i in new int[] { 1, 2, 4, 7, 8 }) l.Add(new Line { Mine = true, Text = Lang.T("Abre o Vale Neon no modo silencioso"), Time = Store.Stamp(new DateTime(2026, 12, 25, 18, 0, 0).AddDays(-i).AddMinutes(i * 7 - 20)) }); return l; }
        Amid_ SampleNow_()
        {
            Action none = delegate { }; string ask = Lang.T("Compara o preço de dois teclados mecânicos"); switch (hubSample_)
            {
                case "faz": return new Amid_ { Kind = "work", Title = ask, Under = Lang.T("Abrindo a segunda loja para ler o preço"), Aside = Lang.T("Passo ") + 4, Word = Lang.T("Parar"), Go = none, Live = true };
                case "pensa": return new Amid_ { Kind = "think", Title = ask, Under = Lang.T("Buscando na web…"), Aside = Musing.Tell(Musing.Thinking, 12, null), Word = Lang.T("Parar"), Go = none, Live = true };
                case "pergunta": return new Amid_ { Kind = "asks", Title = Lang.T("O teclado é com fio ou sem fio?"), Under = ask, Aside = Lang.T("Esperando você"), Word = Lang.T("Responder"), Go = none, Live = true, Asks = true };
                case "metade": return new Amid_ { Kind = "half", Title = ask, Under = Lang.T("A segunda loja não abriu. Já tenho o preço da primeira."), Aside = Lang.T("Parou no meio"), Word = Lang.T("Continuar"), Go = none, Asks = true, Tail = Lang.T("E mais 1 parado") };
                case "outro": return new Amid_ { Kind = "asks", Title = "Gemini CLI" + Lang.T(" pergunta"), Under = Lang.T("Posso rodar os testes da padaria?"), Aside = Lang.T("Esperando você"), Word = Lang.T("Ver a pergunta"), Go = none, Asks = true };
                case "novo": return null; default: return new Amid_ { Kind = "done", Title = Lang.T("Baixa o volume e liga o perfil silencioso"), Under = Lang.T("Feito. O volume está em 30 e o perfil silencioso está ligado."), Aside = Lang.T("Feito ") + Lang.T("hoje") + ", 16:20" };
            }
        }
    }
}
