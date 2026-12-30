using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    public static partial class Haul
    {
        /// The whole change of one game, the same for the page and for the conversation: the saves first, then the files. to: the folder of Steam on the other disk, or the disk itself for the other stores. null when the game is there.
        internal static string Take(Loads.Load x, string to, string folder)
        {
            Func<string, long> free = delegate(string l) { long[] r = Loads.Disk(l.Substring(0, 2)); return r == null ? 0 : r[0]; }; Func<string, string> kind = delegate(string l) { try { return new DriveInfo(l.Substring(0, 2)).DriveFormat; } catch (IOException) { return ""; } }; try
            {
                string bad = Saves.Ask(folder, x, DateTime.Now); if (bad != null) return bad; if (x.Source == "Steam") return Go(new Trip { App = x.App, Title = x.Name, Dir = Path.GetFileName(x.Folder), From = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(x.Folder))), To = to }, Loads.Open, free, kind);
                string link = x.Folder.TrimEnd('\\'), say = Ship(new Cargo { Name = x.Name, Source = x.Source, Link = link, From = Where(link), To = Goal(link, to) }, Working, free, kind); Rivals.Again(); return say;
            }
            catch (Exception e) { return e.Message; }
        }
    }

    /// Changing a game of disk by conversation: "passa esse jogo para o D". It only shows what would happen; the change waits for the person's yes, and nobody else can give it.
    public static partial class Brain
    {
        internal const string CarryId = "disco";
        /// What it looks at and does. The tests put pretend ones here.
        internal static class Truck_
        {
            internal static Func<List<string>> Libraries = delegate { string s = Library.SteamFolder(); try { return s == null ? new List<string>() : Installed.Libraries(s); } catch (IOException) { return new List<string>(); } catch (UnauthorizedAccessException) { return new List<string>(); } }, Disks = Haul.Disks; internal static Func<string, long[]> Room = Loads.Disk; internal static Func<string, bool> Usb = Library.External, Working = Haul.Working;
            internal static Func<Loads.Load, string, string> Take = delegate(Loads.Load x, string to) { return Haul.Take(x, to, Drawer.Folder); }; internal static int Patience = 4000;
        }
        static readonly Regex Carry_ = new Regex("^ (?:(?:pode|por favor|entao|agora|vai) )*(?:passa|passe|passar|muda|mude|mudar|move|mova|mover|leva|leve|levar|transfere|transfira|transferir) (.+?) (?:de disco )?(?:para|pra|pro|ao|no) (?:o |a )?(?:(outro )?(disco|hd|ssd|drive|unidade|particao)(?: externo)? ?)?(?:(?:local |do |d[eo] letra )?([a-z]))?(?: agora| ai| por favor)* $");
        /// Is the sentence about taking a game to another disk?
        internal static bool Moves(string text) { return Way_(" " + string.Join(" ", Talk.Words(text ?? "").ToArray()) + " ") != null; }
        static Match Way_(string all) { Match m = Carry_.Match(all); if (!m.Success || !m.Groups[3].Success && !m.Groups[4].Success) return null; return m; }
        /// The game being talked about: the open one, or the last one named in the last half hour. More than one in the same line is a doubt, and a doubt is asked.
        static List<Loads.Load> That_(List<Loads.Load> all, Diary d, Around a)
        {
            if (a.Stats.Game != null && a.Stats.Name != null) { string n = Flat(a.Stats.Name); List<Loads.Load> now = all.FindAll(delegate(Loads.Load x) { return Flat(x.Name) == n; }); if (now.Count > 0) return now; }
            for (int i = d.Talk.Count - 1, k = 0; i >= 0 && k < 14; i--, k++) { Line l = d.Talk[i]; if (Math.Abs((a.Now - Store.Time(l.Time)).TotalMinutes) > 30) break; string s = " " + Flat(l.Text) + " "; List<Loads.Load> hit = all.FindAll(delegate(Loads.Load x) { string n = Flat(x.Name); return n.Length > 2 && s.Contains(" " + n + " "); }); hit.RemoveAll(delegate(Loads.Load x) { string n = Flat(x.Name); return hit.Exists(delegate(Loads.Load y) { string m = Flat(y.Name); return m.Length > n.Length && m.Contains(n) && !s.Replace(m, "").Contains(" " + n + " "); }); }); if (hit.Count > 0) return hit; } return new List<Loads.Load>();
        }
        static string Named_(List<Loads.Load> l) { List<string> s = new List<string>(); foreach (Loads.Load x in l) if (s.Count < 5) s.Add(x.Name + " (" + x.Source + ")"); return Talk.List(s); }
        internal static Reply Carries(string all, Diary d, Around a)
        {
            Match m = Way_(all); if (m == null) return null; string what = m.Groups[1].Value, disk = m.Groups[4].Success ? m.Groups[4].Value.ToUpperInvariant() + ":" : null, shop = null; Match of = Regex.Match(what, " (?:d[ao] )(steam|epic|gog|xbox|ea|ubisoft)$"); if (of.Success) { shop = of.Groups[1].Value; what = what.Substring(0, of.Index); } bool that = Regex.IsMatch(what, "^(?:(?:ess[ea]|est[ea]|o|meu|aquele) )?(?:mesmo )?(?:jogo|game|ele|esse|este|isso)(?: aqui| ai)?$"); if (disk != null && string.CompareOrdinal(disk, "C") < 0) return null;
            List<Loads.Load> all_ = Shelf_.Games(false), l = that ? That_(all_, d, a) : Which_(what, all_); if (shop != null) l = l.FindAll(delegate(Loads.Load x) { return x.Source.ToLowerInvariant().StartsWith(shop); }); if (l.Count == 0) return that || Regex.IsMatch(what, "^(?:o |meu )?jogo ") ? new Reply(Lang.T("Qual jogo? Diga o nome dele e o disco.")) : null; if (l.Count > 1) return new Reply(Lang.T("Qual deles? ") + Named_(l) + "."); if (a.Alone) return new Reply(Lang.T("Mudar jogo de disco eu só faço com você aqui para confirmar.")); string name = l[0].Name, source = l[0].Source, where = l[0].Folder;
            return Slow(Lang.T("Medindo os jogos…"), delegate { Loads.Load x = Shelf_.Games(true).Find(delegate(Loads.Load y) { return y.Name == name && y.Source == source && y.Folder == where; }); string to = null, bad = x == null ? Lang.T("Não achei os arquivos deste jogo.") : Plan_(x, ref disk, out to); if (bad != null) return bad; string say = Tell_(x, disk); Wish w = new Wish { Plug = CarryId, Tool = "mudar", Data = Ai.Js().Serialize(Ai.Map("name", x.Name, "source", x.Source, "folder", x.Folder, "to", to, "disk", disk)), Time = Store.Stamp(DateTime.Now), Ask = say }; if (a.Edit == null) { d.Wish = w; d.Dirty = true; } else a.Edit(delegate(Diary y) { y.Wish = w; y.Dirty = true; }); return say; });
        }
        /// null when it can go, with the place it goes to; otherwise why not.
        static string Plan_(Loads.Load x, ref string disk, out string to)
        {
            to = null; if (x.Source == "Xbox") return Lang.T("O Windows protege a pasta dos jogos do Xbox, e só ele muda estes de disco. Em Configurações, Aplicativos instalados, abra os três pontos do jogo e escolha Mover."); if (x.Folder == null) return Lang.T("Não achei os arquivos deste jogo."); if (x.Direct) return x.Name + Lang.T(" veio sem passar pela Steam, e este eu não mudo de disco."); if (!x.Ready && x.State != "old") return x.Name + Lang.T(" ainda está baixando ou sendo conferido. Peça de novo quando terminar."); if (Haul.Busy) return Lang.T("Já estou mudando um jogo de disco. Espere terminar.");
            string real = (x.Source == "Steam" ? x.Folder : Haul.Where(x.Folder.TrimEnd('\\'))).Substring(0, 2).ToUpperInvariant(), want = disk; List<string> may = new List<string>(); Dictionary<string, string> at = new Dictionary<string, string>(); if (x.Source == "Steam") foreach (string lib in Truck_.Libraries()) { string k = lib.Substring(0, 2).ToUpperInvariant(); if (k != real && !at.ContainsKey(k)) { at[k] = lib; may.Add(k); } } else foreach (string k in Truck_.Disks()) if (k != real) { at[k] = k; may.Add(k); }
            if (want == real) return x.Name + Lang.T(" já está em ") + real + "."; if (want == null) { if (may.Count != 1) return may.Count == 0 ? x.Source == "Steam" ? Lang.T("A Steam só tem pasta neste disco. Crie uma no outro, em Armazenamento da Steam, e volte aqui.") : Lang.T("Não há outro disco neste computador.") : Lang.T("Para qual disco? Tem ") + Talk.List(may) + "."; disk = want = may[0]; }
            if (!at.TryGetValue(want, out to)) return x.Source == "Steam" && Truck_.Room(want) != null ? Lang.T("A Steam não tem pasta em ") + want + Lang.T(". Crie uma em Armazenamento, nas configurações dela, e peça de novo.") : Lang.T("Não achei o disco ") + want + "."; long[] room = Truck_.Room(want); if (room == null) return Lang.T("Não achei o disco ") + want + "."; return Haul.Fits(x.Size, 0, room[0], "");
        }
        static string Tell_(Loads.Load x, string disk)
        {
            bool steam = x.Source == "Steam", open = steam ? Shelf_.Open() : Truck_.Working(x.Source); return Lang.T("Mudar ") + x.Name + " (" + x.Source + ", " + Drawer.Size(x.Size) + Lang.T(") de ") + x.Folder.Substring(0, 2).ToUpperInvariant() + Lang.T(" para ") + disk + Lang.T(", que tem ") + Drawer.Size(Truck_.Room(disk)[0]) + Lang.T(" livres. Guardo uma cópia dos salvos, copio o jogo, confiro arquivo por arquivo e só então apago o antigo.") + (steam ? "" : Lang.T(" No lugar antigo fica uma ligação do Windows, para a loja continuar achando.")) + (Truck_.Usb(disk) ? Lang.T(" No disco por USB, o jogo só abre com ele ligado.") : "") + (open ? Lang.T(" Antes do sim, feche a loja: ") + x.Source + "." : "") + Lang.T("\nPara fazer, diga “pode fazer”.");
        }
        /// After the yes of the person, with exactly what the question said. A big game takes long, so the end comes later, in the same conversation.
        internal static Reply Carry(Wish w, Around a)
        {
            Reply r = new Reply(Lang.T("Conferindo…")); r.Later = delegate
            {
                Line asked = a.Read == null ? null : a.Read().Sentence(null); object o; try { o = Ai.Js().DeserializeObject(w.Data); } catch (ArgumentException) { return Lang.T("Esse pedido veio incompleto. Peça de novo."); } string name = Ai.Get(o, "name") as string, source = Ai.Get(o, "source") as string, folder = Ai.Get(o, "folder") as string, to = Ai.Get(o, "to") as string, disk = Ai.Get(o, "disk") as string; Loads.Load x = Shelf_.Games(false).Find(delegate(Loads.Load y) { return y.Name == name && y.Source == source && y.Folder != null && y.Folder == folder; }); if (x == null || to == null || disk == null) return Lang.T("O jogo mudou de lugar depois da pergunta. Peça de novo."); if (x.Source == "Steam" ? Shelf_.Open() : Truck_.Working(x.Source)) return x.Source == "Steam" ? Lang.T("Feche a Steam primeiro. Com ela aberta, ela escreve por cima da mudança.") : Haul.Shut(x.Source);
                string end = null; bool told = false; object turn = new object(); using (ManualResetEvent done = new ManualResetEvent(false))
                {
                    Thread t = new Thread(delegate() { string say = Truck_.Take(x, to) ?? x.Name + Lang.T(" agora está em ") + disk + "."; lock (turn) { if (!told) { end = say; done.Set(); return; } } if (a.Edit != null) try { a.Edit(delegate(Diary d) { d.Under(asked, say, DateTime.Now, null); }); } catch (IOException) { } }); t.IsBackground = false; /* closing the window does not cut a copy in half */ t.Priority = ThreadPriority.BelowNormal; t.Start(); done.WaitOne(Truck_.Patience); lock (turn) { told = true; if (end != null) return end; }
                }
                return Lang.T("Comecei a mudar ") + x.Name + Lang.T(". Acompanhe ou cancele em Jogos, Downloads. Quando terminar, eu digo aqui.");
            }; return r;
        }
    }
}
