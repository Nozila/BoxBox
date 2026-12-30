using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// One thing to be done with one device: a light or a plug, or a button of a television or speaker. Nothing else fits in here, so a scene never opens a door.
    public sealed class HomeAct { public string Thing { get; set; } public string Name { get; set; } public string Switch { get; set; } /* null is all of them */ public bool On { get; set; } public int Bright { get; set; } public string What { get; set; } /* for the television, the button */ public int Value { get; set; } public HomeAct() { Bright = Value = -1; } }
    /// Several of them together, with a name.
    public sealed class HomeScene { public string Name { get; set; } public List<HomeAct> All { get; set; } public HomeScene() { All = new List<HomeAct>(); } }

    static class HomeScenes
    {
        internal const string File_ = "cenas.json"; internal const int Most = 40; static readonly object gate = new object(); static string At { get { return Lan.Folder == null ? null : Path.Combine(Lan.Folder, File_); } } internal static string Lost { get { return Unread.Why(At); } } internal static long Stamp { get { string f = At; return f == null || !File.Exists(f) ? 0 : File.GetLastWriteTimeUtc(f).Ticks; } }
        internal static List<HomeScene> All { get { string f = At; for (int i = 0; f != null && i < 4; i++) try { if (!File.Exists(f)) break; List<HomeScene> l = Ai.Js().Deserialize<List<HomeScene>>(File.ReadAllText(f)) ?? new List<HomeScene>(); l.RemoveAll(delegate(HomeScene x) { if (x == null || string.IsNullOrEmpty(x.Name) || x.All == null) return true; x.All.RemoveAll(delegate(HomeAct a) { return a == null || a.Thing == null; }); return x.All.Count == 0; }); return l; } catch (IOException) { Thread.Sleep(30); } catch (UnauthorizedAccessException) { break; } catch (ArgumentException) { break; } catch (InvalidOperationException) { break; } return new List<HomeScene>(); } }
        internal static bool Edit(Action<List<HomeScene>> change) { if (At == null) return false; using (Mutex m = new Mutex(false, "BoxBox.Cenas")) { bool mine = false; try { try { mine = m.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; } if (!mine || Unread.Why(At) != null) return false; lock (gate) { List<HomeScene> l = All; change(l); return Store.Write(At, Ai.Js().Serialize(l)); } } finally { if (mine) m.ReleaseMutex(); } } }
        static string Key(string name) { List<string> w = Talk.Words(name); w.RemoveAll(delegate(string x) { return Talk.In(x, "a o de da do"); }); return string.Join(" ", w.ToArray()); }
        internal static HomeScene Find(string name) { string k = Key(name); return k == "" ? null : All.Find(delegate(HomeScene x) { return Key(x.Name) == k; }); }
        internal static bool Drop(string name) { return Edit(delegate(List<HomeScene> l) { l.RemoveAll(delegate(HomeScene x) { return x.Name == name; }); }); }
        /// Keeps one, in the place of the one with the same name. null when it worked.
        internal static string Keep(string name, List<HomeAct> acts)
        {
            name = Talk.Upper(Regex.Replace(name ?? "", @"[\p{C}\s]+", " ").Trim()); if (name.Length > 40) name = name.Substring(0, 40).Trim(); if (Key(name) == "") return Lang.T("Falta o nome da cena."); if (acts.Count == 0) return Lang.T("Não achei nenhuma luz, tomada ou TV para essa cena. Olhe a rede uma vez, em Rede de casa."); bool full = false; bool ok = Edit(delegate(List<HomeScene> l) { l.RemoveAll(delegate(HomeScene x) { return Key(x.Name) == Key(name); }); if (l.Count >= Most) { full = true; return; } l.Add(new HomeScene { Name = name, All = acts }); }); return full ? Lang.T("Já há cenas demais. Apague uma antes.") : ok ? null : Lang.T("Não consegui gravar. Tente de novo.");
        }
        /// Does one thing and says how it was. What goes wrong is thrown.
        internal static string Do(HomeAct a)
        {
            Thing t = Lan.Now.Find(a.Thing); if (t == null) throw new HomeTrouble((a.Name ?? "?") + Lang.T(": não está mais na lista da rede.")); if (a.What != null) { if (Telly.Can(t).Length == 0) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede.")); return Tv(t, a.What, a.Value); }
            if (Smart.Guards(t)) throw new HomeTrouble(Smart.Shut); if (a.Switch != null && a.Name != null) { Smart.Set(t, a.Switch, a.On, a.Bright); return Said(a.Name, a.On, a.Bright); } List<Switch_> s = Smart.List(t); if (s.Count == 0) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede.")); foreach (Switch_ x in s) if (a.Switch == null || x.Id == a.Switch) Smart.Set(t, x.Id, a.On, a.Bright); return Said(t.Title, a.On, a.Bright);
        }
        static string Said(string name, bool on, int bright) { return name + (on ? bright > 0 ? Lang.T(": ligado em ") + bright + "%." : Lang.T(": ligado.") : Lang.T(": desligado.")); }
        static string Tv(Thing one, string what, int value)
        {
            int now; string[] can = Telly.Can(one); if (what == "volume") { Telly.Do(one, "volume", value, out now); return one.Title + Lang.T(": volume em ") + now + "%."; } if ((what == "up" || what == "down") && Array.IndexOf(can, what) < 0) { Telly.Do(one, "volume", -1, out now); if (now < 0) throw new HomeTrouble(Lang.T("O aparelho não disse em que volume está.")); Telly.Do(one, "volume", Math.Max(0, Math.Min(100, now + (what == "up" ? 10 : -10))), out now); return one.Title + Lang.T(": volume em ") + now + "%."; } if (what == "pause" && Array.IndexOf(can, "pause") < 0) what = "play"; return Telly.Do(one, what, -1, out now) ?? one.Title + ": " + Talk.Lower(Telly.Name(what)) + ".";
        }
        /// All of it at the same time, one line for each device, because one that is off takes seconds to give up.
        internal static string Run(HomeScene s)
        {
            Dictionary<string, List<HomeAct>> by = new Dictionary<string, List<HomeAct>>(); foreach (HomeAct a in s.All) { if (!by.ContainsKey(a.Thing)) by[a.Thing] = new List<HomeAct>(); by[a.Thing].Add(a); } List<string> bad = new List<string>(); int left = by.Count, done = 0; using (ManualResetEvent end = new ManualResetEvent(false))
            {
                foreach (List<HomeAct> l in by.Values) { List<HomeAct> mine = l; Thread t = new Thread(delegate() { foreach (HomeAct a in mine) try { Do(a); Interlocked.Increment(ref done); } catch (HomeTrouble e) { Add(bad, a, e.Message); } catch (UriFormatException) { Add(bad, a, Lang.T("O aparelho não respondeu. Ele está ligado?")); } catch (Exception e) { Add(bad, a, Ui.Broke_(e)); } if (Interlocked.Decrement(ref left) == 0) try { end.Set(); } catch (ObjectDisposedException) { } }); t.IsBackground = true; t.Start(); } bool all = end.WaitOne(30000);
                lock (bad) return bad.Count == 0 && all ? Lang.T("Cena ") + s.Name + Lang.T(" pronta.") : Lang.T("Cena ") + s.Name + ": " + done + Lang.T(" de ") + s.All.Count + Lang.T(" responderam. ") + string.Join(" ", bad.ToArray());
            }
        }
        static void Add(List<string> bad, HomeAct a, string why) { lock (bad) bad.Add((a.Name ?? "?") + ": " + why); }
        /// The lights and plugs as they are now. The televisions do not tell how they are, so they stay out of it. silent: who did not answer.
        internal static List<HomeAct> Snap(List<string> silent)
        {
            List<HomeAct> l = new List<HomeAct>(); List<Thread> run = new List<Thread>(); foreach (Thing x in Lan.Now.All) { Thing t = x; if (!t.Here || Smart.Way(t) == null || Smart.Waits(t) || Smart.Guards(t)) continue; Thread go = new Thread(delegate() { try { foreach (Switch_ s in Smart.List(t)) lock (l) l.Add(new HomeAct { Thing = t.Id, Name = s.Name, Switch = s.Id, On = s.On, Bright = s.On ? s.Bright : -1 }); } catch (Exception) { lock (l) silent.Add(t.Title); } }); go.IsBackground = true; go.Start(); run.Add(go); } foreach (Thread t in run) t.Join(15000); lock (l) return new List<HomeAct>(l);
        }
        internal static string Tell(HomeScene s) { List<string> n = new List<string>(); foreach (HomeAct a in s.All) n.Add((a.Name ?? "?") + " " + (a.What == null ? a.On ? a.Bright > 0 ? a.Bright + "%" : Lang.T("ligado") : Lang.T("desligado") : Talk.Lower(Telly.Name(a.What)) + (a.What == "volume" ? " " + a.Value + "%" : ""))); return string.Join(", ", n.ToArray()); }

        /// "cria a cena cinema: apaga a luz da sala e abaixa o volume da tv", "ativa a cena cinema", "quais cenas eu tenho". meant: what a sentence about a device wants, by the same rules of the conversation.
        internal static Reply Answer(string text, string all, Func<string, HomeAct> meant, Func<Func<string>, Reply> later)
        {
            if (Lang.En) { all = Regex.Replace(all, "^ (?:please |can you )?(?:turn on|activate|run|start|liga) (?:the |my )?(.+?) scene $", " ativa a cena $1 "); all = Regex.Replace(all, "^ (?:please |can you )?(?:turn on|activate|run|start|liga) (?:the |my )?scene (.+?) $", " ativa a cena $1 "); all = Regex.Replace(all, "^ (?:please |can you )?(?:delete|remove) (?:the |my )?(.+?) scene $", " apaga a cena $1 "); all = Regex.Replace(all, "^ (?:what|which|list|show) (?:my |the )?scenes(?: do i have| are there)? $", " quais cenas eu tenho "); all = Regex.Replace(all, "^ (?:please |can you )?(?:create|make|save) (?:a |the )?scene (?:called |named )?(.+?)(?: (?:with )?(?:as it is|how it is|like it is)(?: now)?)? $", " cria a cena $1 como esta "); }
            if (!Regex.IsMatch(all, " cenas? ")) return null; if (Regex.IsMatch(all, "^ (?:(?:quais|que|lista|mostra|me|as|minhas) )*cenas(?: (?:eu )?(?:tenho|tem|existem|da casa))? $")) { List<HomeScene> l = All; return new Reply(l.Count == 0 ? Lang.T("Nenhuma cena ainda. Diga, por exemplo: cria a cena dormir: apaga a luz da sala e desliga a tv.") : Lang.T("Cenas: ") + Talk.List(l.ConvertAll<string>(delegate(HomeScene x) { return x.Name; })) + "."); }
            Match go = Regex.Match(all, "^ (?:(?:pode|por favor) )*(?:(?:ativa|ative|ativar|liga|ligue|ligar|roda|rode|faz|faca|aciona|coloca|poe|bota|quero) )?(?:a |na )?cena (?:d[aeo] )?(.+?)(?: agora| ai| por favor)* $"), off = Regex.Match(all, "^ (?:pode )?(?:apaga|apague|apagar|exclui|remove|tira|deleta) (?:a )?cena (?:d[aeo] )?(.+?) $"), make = Regex.Match(all, "^ (?:(?:pode|por favor) )*(?:cria|crie|criar|guarda|guarde|guardar|salva|salve|salvar|monta|monte) (?:uma |a |essa |esta |isso como )?(?:nova )?cena (?:chamada |d[aeo] )?(.+) $");
            if (off.Success) { HomeScene s = Find(off.Groups[1].Value); return s == null ? new Reply(Missing()) : new Reply(Drop(s.Name) ? Lang.T("Cena apagada: ") + s.Name + "." : Lang.T("Não consegui gravar. Tente de novo.")); }
            if (make.Success) return Make(text, make.Groups[1].Value, meant, later); if (go.Success) { HomeScene s = Find(go.Groups[1].Value); if (s != null) return later(delegate { return Run(s); }); return Regex.IsMatch(all, "^ (?:(?:pode|por favor) )*(?:ativ|lig|acion)") ? new Reply(Missing()) : null; /* a scene of a film is another matter */ } return null;
        }
        static string Missing() { List<HomeScene> l = All; return l.Count == 0 ? Lang.T("Nenhuma cena ainda. Diga, por exemplo: cria a cena dormir: apaga a luz da sala e desliga a tv.") : Lang.T("Não tenho essa cena. Tem ") + Talk.List(l.ConvertAll<string>(delegate(HomeScene x) { return x.Name; })) + "."; }
        static Reply Make(string text, string words, Func<string, HomeAct> meant, Func<Func<string>, Reply> later)
        {
            Match now = Regex.Match(words, "^(.+?) (?:com (?:as luzes|tudo|a casa) |do jeito que |assim )?(?:como|que)? ?(?:esta|estao|ta|tao)(?: agora| tudo| as luzes| a casa)*$"); if (now.Success || !Regex.IsMatch(text, "[:,]") && !Regex.IsMatch(words, " (?:liga|ligue|desliga|desligue|apaga|apague|acende|acenda|aumenta|abaixa|coloca|deixa|pausa|silencia) ")) { string name = now.Success ? now.Groups[1].Value : words; return later(delegate { List<string> silent = new List<string>(); string bad = Keep(name, Snap(silent)); return bad ?? Lang.T("Cena guardada com as luzes e tomadas como estão agora: ") + Talk.Upper(name) + "." + (silent.Count > 0 ? Lang.T(" Não responderam: ") + string.Join(", ", silent.ToArray()) + "." : ""); }); }
            Match cut = Regex.Match(words, "^(.+?) (?:que |para |pra |com )?(?=(?:liga|ligue|desliga|desligue|apaga|apague|acende|acenda|aumenta|abaixa|diminui|coloca|coloque|poe|deixa|pausa|silencia) )"); if (!cut.Success) return new Reply(Lang.T("Diga o que a cena faz, como: cria a cena dormir: apaga a luz da sala e desliga a tv.")); List<HomeAct> acts = new List<HomeAct>(); foreach (string p in Regex.Split(words.Substring(cut.Length), " (?:e )?(?=(?:liga|ligue|desliga|desligue|apaga|apague|acende|acenda|aumenta|abaixa|diminui|coloca|coloque|poe|deixa|pausa|silencia) )")) { HomeAct a = meant(" " + p.Trim() + " "); if (a == null) return new Reply(Lang.T("Não achei o aparelho desta parte: ") + p.Trim() + Lang.T(". Diga o nome que aparece em Rede de casa.")); Thing t = Lan.Now.Find(a.Thing); if (a.What == null && t != null && Smart.Guards(t)) return new Reply(Smart.Shut); acts.Add(a); }
            string wrong = Keep(cut.Groups[1].Value, acts); return new Reply(wrong ?? Lang.T("Cena guardada: ") + Talk.Upper(cut.Groups[1].Value) + ". " + Lang.T("Para usar, diga “ativa a cena ") + cut.Groups[1].Value + Lang.T("”. Também serve com hora, como “todo dia às 22h ativa a cena ") + cut.Groups[1].Value + "”.");
        }
    }

    /// The window: the homeScenes_, in the page of the network.
    sealed partial class Ui
    {
        List<HomeScene> homeScenes_; long scenesStamp = -1; string scenesLost, sceneNote, sceneDrop; bool sceneBusy;
        string SceneKey() { if (!example) { long s = HomeScenes.Stamp; if (homeScenes_ == null || s != scenesStamp || scenesLost != null && Turn_()) { scenesLost = HomeScenes.Lost; scenesStamp = s; homeScenes_ = HomeScenes.All; } } return "|" + scenesStamp + scenesLost + sceneNote + sceneDrop + sceneBusy; }
        void Scene_(Func<string> what) { if (example || sceneBusy) return; sceneBusy = true; sceneNote = null; Behind_(delegate { string say = what(); Window.Dispatcher.BeginInvoke(new Action(delegate { sceneBusy = false; sceneNote = say; NetFill(); })); }, delegate(string bad) { sceneBusy = false; sceneNote = bad; NetFill(); }); NetFill(); }
        void Scenes_(StackPanel to)
        {
            List<HomeScene> all = example ? new List<HomeScene> { new HomeScene { Name = Lang.T("Cinema"), All = new List<HomeAct> { new HomeAct { Thing = "a", Name = Lang.T("Fita de LED da mesa"), On = true, Bright = 20 }, new HomeAct { Thing = "b", Name = Lang.T("TV da sala"), What = "volume", Value = 35 } } }, new HomeScene { Name = Lang.T("Dormir"), All = new List<HomeAct> { new HomeAct { Thing = "a", Name = Lang.T("Fita de LED da mesa") } } } } : homeScenes_; string lost = Fails_ ? Lang.T("Outro programa está usando o arquivo ") + HomeScenes.File_ + "." : scenesLost; Part_(to, Lang.T("Cenas"), lost != null || Waits_ || all.Count == 0 ? null : all.Count.ToString(), delegate(StackPanel s)
            {
                if (lost != null) { s.Children.Add(Failed_(Lang.T("As cenas não abriram"), lost + Lang.T(" Elas continuam no disco, e eu tento de novo sozinho."), Retry_(delegate { lostTry = DateTime.MinValue; shownNet = null; NetFill(); }))); return; } if (Waits_) { s.Children.Add(Reading_(Lang.T("Lendo as cenas"), Lang.T("Um instante…"))); return; } bool can = example || lan.All.Exists(delegate(Thing t) { return t.Here && Smart.Way(t) != null && !Smart.Guards(t); });
                if (all.Count == 0) s.Children.Add(Nothing("\uE793", Lang.T("Nenhuma cena ainda"), can ? Lang.T("Deixe as luzes do jeito que você gosta, dê um nome e guarde. Depois é um toque para voltar.") : Lang.T("Uma cena junta luzes, tomadas e TV em um toque. Nenhum aparelho desses apareceu na sua rede ainda.")));
                foreach (HomeScene x in all)
                {
                    HomeScene c = x; if (s.Children.Count > 0) s.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 8, 0, 8); StackPanel side; if (sceneDrop == c.Name) side = Side(Chip(Lang.T("Apagar"), delegate { if (example) return; Saved_(HomeScenes.Drop(c.Name)); sceneDrop = null; NetFill(); }), Chip(Lang.T("Cancelar"), delegate { sceneDrop = null; NetFill(); })); else { Button go = Chip(Lang.T("Ativar"), delegate { Scene_(delegate { return HomeScenes.Run(c); }); }), off = Chip("\u2715", delegate { sceneDrop = c.Name; NetFill(); }); go.IsEnabled = !sceneBusy; AutomationProperties.SetName(go, Lang.T("Ativar") + " " + c.Name); off.ToolTip = Lang.T("Apagar a cena"); AutomationProperties.SetName(off, Lang.T("Apagar a cena") + " " + c.Name); side = Side(go, off); } DockPanel.SetDock(side, Dock.Right); d.Children.Add(side);
                    StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; p.Margin = new Thickness(0, 0, 10, 0); TextBlock n = new TextBlock(); n.Text = c.Name; n.FontWeight = FontWeights.SemiBold; n.TextTrimming = TextTrimming.CharacterEllipsis; p.Children.Add(n); TextBlock w = Small(HomeScenes.Tell(c)); w.TextTrimming = TextTrimming.CharacterEllipsis; w.TextWrapping = TextWrapping.NoWrap; w.ToolTip = w.Text; p.Children.Add(w); d.Children.Add(p); s.Children.Add(d);
                }
                if (sceneNote != null) s.Children.Add(Note_(sceneNote, null)); if (!can) return; TextBox name = new TextBox(); name.Width = 150; name.MaxLength = 40; AutomationProperties.SetName(name, Lang.T("Nome da cena")); Action keep = delegate { string v = name.Text.Trim(); if (example) return; Focus_(); if (v == "") { sceneNote = Lang.T("Falta o nome da cena."); NetFill(); return; } Scene_(delegate { List<string> silent = new List<string>(); string bad = HomeScenes.Keep(v, HomeScenes.Snap(silent)); return bad ?? (silent.Count > 0 ? Lang.T("Guardada, mas não responderam: ") + string.Join(", ", silent.ToArray()) + "." : null); }); }; name.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; keep(); } }; Button put = Act(sceneBusy ? Lang.T("Um instante…") : Lang.T("Guardar como está"), keep); put.IsEnabled = !sceneBusy; StackPanel line = Side(Hinted(name, Lang.T("Nome da cena")), put); line.Margin = new Thickness(0, 10, 0, 2); s.Children.Add(line); s.Children.Add(Note_(Lang.T("Na conversa também: “cria a cena dormir: apaga a luz da sala e desliga a tv”, e com hora: “todo dia às 22h ativa a cena dormir”."), null));
            });
        }
        // ---- the map: the internet, the router and who is behind it. Nobody tells through which cable or antenna, so that is not drawn
        void Map_(StackPanel to, List<Thing> here)
        {
            Part_(to, Lang.T("Mapa da rede"), null, delegate(StackPanel s)
            {
                if (Waits_) { s.Children.Add(Reading_(Lang.T("Montando o mapa"), Lang.T("Um instante…"))); return; } if (here.Count == 0) { s.Children.Add(Nothing("\uE968", Lang.T("Nada para desenhar"), Lang.T("Nenhum aparelho respondeu na última olhada."))); return; } Thing gate_ = here.Find(delegate(Thing t) { return t.Kind == "router"; }); List<Thing> rest = here.FindAll(delegate(Thing t) { return t != gate_; }); SortedDictionary<int, List<Thing>> by = new SortedDictionary<int, List<Thing>>(); foreach (Thing t in rest) { string kind = t.Kind == "maybe" ? "camera" : t.Kind == "amazon" ? "echo" : t.Kind; int o = Lan.Order(kind); if (!by.ContainsKey(o)) by[o] = new List<Thing>(); by[o].Add(t); }
                WrapPanel top = new WrapPanel(); top.HorizontalAlignment = HorizontalAlignment.Center; top.Margin = new Thickness(0, 8, 0, 0); top.Children.Add(Knot_("\uE774", "Internet", null, false)); top.Children.Add(Wire_(26, 2)); top.Children.Add(Knot_(Lan.Glyph("router"), gate_ == null ? Lang.T("Roteador, sem resposta") : gate_.Title, gate_ == null ? null : gate_, false)); s.Children.Add(top); FrameworkElement down = Wire_(2, 16); down.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(down);
                WrapPanel row = new WrapPanel(); row.HorizontalAlignment = HorizontalAlignment.Center; foreach (List<Thing> l in by.Values) { StackPanel g = new StackPanel(); g.Margin = new Thickness(6, 0, 6, 12); FrameworkElement bar = Wire_(150, 2); g.Children.Add(bar); TextBlock name = Small(Talk.Upper(Lan.Kind(l[0].Kind == "maybe" ? "camera" : l[0].Kind == "amazon" ? "echo" : l[0].Kind)) + " " + l.Count); name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; name.MaxWidth = 150; name.Margin = new Thickness(0, 6, 0, 4); name.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(name); for (int i = 0; i < l.Count && i < 6; i++) g.Children.Add(Knot_(Lan.Glyph(l[i].Kind), l[i].Title, l[i], l[i].New)); if (l.Count > 6) g.Children.Add(Small("+" + (l.Count - 6))); row.Children.Add(g); } s.Children.Add(row); s.Children.Add(Note_(Lang.T("Mostra quem respondeu. A rede não conta por qual cabo, antena ou repetidor cada um passa."), null));
            });
        }
        static FrameworkElement Wire_(double wide, double high) { Border b = new Border(); b.Width = wide; b.Height = high; b.VerticalAlignment = VerticalAlignment.Center; b.SetResourceReference(Border.BackgroundProperty, "Track"); return b; }
        /// One point of the map. Clicking it opens the device in the list.
        Button Knot_(string glyph, string name, Thing t, bool fresh)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(8, 5, 8, 5); b.Width = 150; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.ToolTip = t == null ? name : name + ", " + t.Ip; DockPanel d = new DockPanel(); TextBlock g = Symbol(glyph, fresh ? "Accent" : "Text"); g.FontSize = 15; g.Width = 24; d.Children.Add(g); TextBlock n = new TextBlock(); n.Text = name; n.FontSize = 13; n.TextTrimming = TextTrimming.CharacterEllipsis; n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); b.Content = d; AutomationProperties.SetName(b, name + (t == null ? "" : ", " + t.Ip) + (fresh ? ", " + Lang.T("Novo") : "")); if (t == null) b.IsHitTestVisible = b.Focusable = false; else b.Click += delegate { openThing = openThing == t.Id ? null : t.Id; thingNote = null; if (openThing != null) Meet_(t); NetFill(); }; return b;
        }
    }
}
