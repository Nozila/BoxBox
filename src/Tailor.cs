using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// One setting that suits this game on this computer, with the reason. Pick goes to the file of the game, Set to NVIDIA's driver; only one of them is filled. Nothing here is applied without a click.
    public sealed class Suit { public string Id, Name, Now, To, Why, Sure; public Choice Pick; public Dictionary<uint, uint?> Set; }

    /// What sort of game it is: "fast" when reaction decides, "calm" when the image comes first, "" when there is no way to tell. Why says where that came from.
    public sealed class Sort_ { public string Kind = "", Why; }

    /// Reasons out the settings of each game from what was measured on this computer and from the kind of game. Without enough measurement it gives nothing.
    static class Tailor
    {
        public const double Enough = 5; // minutes of play, the same the rest of the analysis asks for
        static string F(string text, params object[] v) { return string.Format(Lang.Culture, text, v); }
        static string P(double share) { return (share * 100).ToString("0", Lang.Culture) + "%"; }
        static string N(double v, string f) { return v.ToString(f, Lang.Culture); }

        /// chosen: what the person said, or null. guard: what the folder of the game shows, may be null.
        public static Sort_ Kind(string key, string chosen, string part, Shield.Found guard)
        {
            Sort_ s = new Sort_(); if (chosen == "fast" || chosen == "calm") { s.Kind = chosen; s.Why = Lang.T("O tipo de jogo foi escolhido por você."); return s; }
            if (part == "Campanha") { s.Kind = "calm"; s.Why = Lang.T("Trato como jogo de história, porque a última parte jogada foi a campanha."); return s; }
            if (Analyst.Quick(key)) { s.Kind = "fast"; s.Why = Lang.T("Trato como jogo de disputa, pelo nome dele."); return s; }
            if (part == "Online") { s.Kind = "fast"; s.Why = Lang.T("Trato como jogo de disputa, porque a última parte jogada foi a online."); return s; }
            string g = guard == null ? null : guard.Name; if (g != null && g != "HoYoverse" && g != "Blizzard" && g != Lang.T("do próprio jogo online")) { s.Kind = "fast"; s.Why = F(Lang.T("Trato como jogo de disputa, porque ele vem com anti-cheat ({0})."), g); return s; } // the others also guard games that are not about reaction
            if (g == null && guard != null && guard.Sure) { s.Kind = "calm"; s.Why = Lang.T("Trato como jogo de história, porque não achei anti-cheat na pasta dele."); return s; }
            s.Why = Lang.T("Não sei dizer o tipo deste jogo. Escolha ao lado para eu considerar isso também."); return s;
        }
        /// What the person asked for comes first; then the screen for games of reaction, and 60 for the others.
        internal static int Goal(int asked, string kind, int hz, int usual) { return asked > 0 ? asked : kind == "fast" ? Math.Max(60, hz) : kind == "calm" ? 60 : usual; }
        /// Share of the time at this rate or above it, from the bars of the report. The bar that the rate falls inside does not count.
        internal static double Above(Report r, double fps) { double all = 0, over = 0; for (int i = 0; i < r.Bars.Length; i++) { all += r.Bars[i]; if (r.From + i * r.Step >= fps) over += r.Bars[i]; } return all == 0 ? 0 : over / all; }
        /// How much of each side of the image each mode of DLSS really draws, as NVIDIA documents it.
        static double Side(string nv) { return nv == "Quality" ? 2 / 3.0 : nv == "Balanced" ? .58 : nv == "Performance" ? .5 : 0; }
        static string Said(Option o) { return o != null && o.At >= 0 ? o.Choices[o.At].Nv : null; }
        static Option Any(GameFile f, params string[] ids) { if (f != null) foreach (string id in ids) { Option o = f.Get(id); if (o != null) return o; } return null; }
        internal static Option Upscaler(GameFile f) { return Any(f, "NvidiaUpscalingTechnique", "ResolutionScaling", "HighQualityUpsample"); }
        internal static Option Mode(GameFile f) { return Any(f, "AMDNvidiaUpscalingQuality", "DLSS"); }
        internal static Option Between(GameFile f) { return Any(f, "NVIDIAFrameGenerationEnabled", "DLSSFrameGen"); }
        internal static Option Reflex(GameFile f) { return Any(f, "NvidiaLowLatency", "ReflexMode"); }

        /// One line with the numbers everything below comes from; how much is missing when there are not enough.
        public static string Lead(Report r, Facts facts, int played = 0)
        {
            string stand = Analyst.Stand(r, played); if (stand == "mute") return F(Lang.T("Acompanhei {0} deste jogo sem o FPS, e sem ele não recomendo ajuste. Para medir, jogue 5 minutos da campanha ou do teste de desempenho do próprio jogo, se ele tiver."), Ui.Long(played));
            if (stand != "ok") return stand == "none" ? Lang.T("Ainda não medi este jogo neste computador. Jogue 5 minutos com ele na frente e eu digo o que mudar e por quê.") : F(Lang.T("Medi {0} de 5 minutos deste jogo. Ainda é pouco para recomendar."), N(Math.Floor(r.Minutes), "0"));
            string who = r.Main == "gpu" ? F(Lang.T("a placa segura o jogo em {0} do tempo"), P(r.Gpu)) : r.Main == "cpu" ? F(Lang.T("o processador segura o jogo em {0} do tempo"), P(r.Cpu + r.Core)) : r.Main == "lock" ? F(Lang.T("um limite prende o jogo em {0} FPS"), r.Cap) : Lang.T("nada segura o jogo a maior parte do tempo");
            return F(Lang.T("Em {0} min medidos aqui: {1} FPS em média, e {2}."), N(r.Minutes, "0"), N(r.Fps, "0"), who) + (r.VideoPeak > 0 && facts.VideoTotal > 0 ? " " + F(Lang.T("A memória de vídeo chegou a {0} de {1} GB."), N(r.VideoPeak, "0.0"), N(facts.VideoTotal, "0.0")) : "") + (facts.Hz > 0 ? " " + F(Lang.T("A tela vai a {0} Hz."), facts.Hz) : "");
        }

        /// asked: goal of the person, 0 = automatic. mine: what this game has in the driver; every: what is chosen for all games; both null when there is no NVIDIA driver to read. dials: what this driver offers. chip: name of the graphics chip.
        public static List<Suit> Make(Report r, Facts facts, string kind, int asked, Dictionary<uint, uint> mine, Dictionary<uint, uint> every, List<Dial> dials, string chip)
        {
            List<Suit> l = new List<Suit>(); if (r == null || r.Minutes < Enough) return l; GameFile f = r.File; string main = r.Main; int goal = Goal(asked, kind, facts.Hz, r.Goal); bool below = goal > r.Fps * 1.04, fast = kind == "fast", calm = kind == "calm", full = r.VideoPeak > 0 && facts.VideoTotal > 0 && r.VideoPeak >= facts.VideoTotal * .95; chip = chip ?? "";
            bool rtx = chip.Contains("RTX"), creates = System.Text.RegularExpressions.Regex.IsMatch(chip, @"RTX [45]0\d\d"); // which chips can run DLSS, and which can create frames
            Dictionary<uint, uint> now = new Dictionary<uint, uint>(); if (every != null) foreach (KeyValuePair<uint, uint> v in every) now[v.Key] = v.Value; if (mine != null) foreach (KeyValuePair<uint, uint> v in mine) now[v.Key] = v.Value;
            Func<uint, Dial> dial = delegate(uint id) { return mine == null || dials == null ? null : dials.Find(delegate(Dial d) { return Array.IndexOf(d.Ids, id) >= 0; }); }; Func<uint, uint> at = delegate(uint id) { uint v; return now.TryGetValue(id, out v) ? v : 0; };
            Action<string, Option, Choice, string, string> game = delegate(string id, Option o, Choice c, string sure, string why) { if (o == null || c == null || !o.Open || o.At >= 0 && o.Choices[o.At] == c || l.Exists(delegate(Suit x) { return x.Name == o.Name; })) return; Suit t = new Suit(); t.Id = id; t.Name = o.Name; t.Now = o.Now; t.To = c.Name; t.Pick = c; t.Sure = sure; t.Why = why; l.Add(t); };
            Action<string, uint, int, string, string> drive = delegate(string id, uint what, int to, string sure, string why) { Dial d = dial(what); if (d == null || to < 0 || to >= d.Values.Count) return; int was = d.At(now); if (was == to || l.Exists(delegate(Suit x) { return x.Name == d.Name; })) return; Suit t = new Suit(); t.Id = id; t.Name = d.Name; t.Now = was < 0 ? Lang.T("Outro valor") : d.Names[was]; t.To = d.Names[to]; t.Sure = sure; t.Why = why; t.Set = new Dictionary<uint, uint?>(); for (int i = 0; i < d.Ids.Length; i++) t.Set[d.Ids[i]] = d.Values[to][i]; l.Add(t); };
            Func<uint, uint?, int> index = delegate(uint id, uint? v) { Dial d = dial(id); if (d == null) return -1; int k = Array.IndexOf(d.Ids, id); return d.Values.FindIndex(delegate(uint?[] x) { return x[k] == v; }); }; Func<double, uint> cap = delegate(double most) { uint best = 0; Dial d = dial(DriverProfile.Limit); if (d != null) foreach (uint?[] v in d.Values) if (v[0] != null && v[0].Value <= most) best = Math.Max(best, v[0].Value); return best; };
            string yes = Lang.T("Medido"), guess = Lang.T("Estimativa");

            // held below what the person wants: only what is known to be holding it
            if (main == "lock" && goal > r.Cap * 1.08)
            {
                Option hz = f == null ? null : f.Find("hz"), limit = f == null ? null : f.Find("limit"), sync = f == null ? null : f.Find("sync"); uint held = at(DriverProfile.Limit); string stuck = F(Lang.T("O FPS ficou preso em {0} em {1} do tempo"), r.Cap, P(r.Held));
                if (held > 0 && Math.Abs((int)held - r.Cap) <= 1) { uint to = cap(facts.Hz); if (to > held) drive("limit", DriverProfile.Limit, index(DriverProfile.Limit, to), yes, stuck + F(Lang.T(", e é o driver que está em {0}. A sua tela mostra até {1}."), held, facts.Hz)); }
                else if (limit != null && limit.Value > 0 && Math.Abs(limit.Value - r.Cap) <= 1) game("limit", limit, limit.Choices.Find(delegate(Choice c) { int n; return int.TryParse(c.Name, out n) && n >= goal; }) ?? limit.Choices.Find(delegate(Choice c) { int n; return !int.TryParse(c.Name, out n); }), yes, stuck + F(Lang.T(", o mesmo número do limite do jogo. A meta aqui é {0}."), goal));
                else if (hz != null && Math.Abs(hz.Value - r.Cap) <= 1 && facts.Hz > hz.Value * 1.1) game("hz", hz, hz.Choices.Find(delegate(Choice c) { return c.Name == facts.Hz + " Hz"; }), yes, stuck + F(Lang.T(", a taxa que o jogo pede à tela. Ela vai a {0} Hz."), facts.Hz));
                else if (sync != null && sync.Value > 0) game("sync", sync, sync.Called("Off"), guess, stuck + Lang.T(", e o V-Sync do jogo está ligado. É a causa mais provável."));
            }
            // waiting for the screen costs reaction
            if (fast && main == "lock" && facts.Hz > 0 && Math.Abs(r.Cap - facts.Hz) <= 1)
            {
                string why = F(Lang.T("O FPS encosta nos {0} Hz da tela em {1} do tempo, e com V-Sync cada quadro pronto espera a vez. Em jogo de disputa isso atrasa a resposta. Sem ele a imagem pode aparecer cortada."), facts.Hz, P(r.Held)); Option sync = f == null ? null : f.Find("sync"); if (sync != null && sync.Value > 0) game("sync", sync, sync.Called("Off"), yes, why); else if (at(DriverProfile.Sync) == Dial.SyncOn) drive("sync", DriverProfile.Sync, index(DriverProfile.Sync, Dial.SyncOff), yes, why);
            }
            // a queue of frames only grows when the graphics chip is the one that is late
            if (fast && main == "gpu")
            {
                Option x = Reflex(f); string why = F(Lang.T("A placa segura o jogo em {0} do tempo, e é aí que os quadros fazem fila. Menos fila é resposta mais rápida."), P(r.Gpu)); string on = Said(x); if (x != null && (on == "Disabled" || on == "Off")) game("reflex", x, x.Called("Enabled"), yes, why); else if (x == null) drive("queue", DriverProfile.Queue, index(DriverProfile.Queue, 1), yes, why + Lang.T(" Se o jogo tiver Reflex, prefira ele."));
            }
            Option made = Between(f); if (fast && made != null && (Said(made) == "On" || Said(made) == "Enabled")) game("made", made, made.Called("Disabled"), guess, Lang.T("Quadro criado pela placa não responde ao mouse. O FPS contado vai cair, porque parte dele é criada, mas a resposta melhora."));
            // the memory of the chip comes before anything that would fill it more
            Option texture = f == null ? null : f.Find("texture"); if (full && texture != null && texture.At > 0) game("texture", texture, texture.Choices[texture.At - 1], yes, F(Lang.T("A memória de vídeo chegou a {0} de {1} GB, e textura é o que mais ocupa."), N(r.VideoPeak, "0.0"), N(facts.VideoTotal, "0.0")));
            // what a pair of benchmarks proved here is worth more than any rule
            if (below && f != null) foreach (Effect e in r.Effects) { if (!e.Real || Math.Abs(e.Gain) < .03) continue; List<Option> named = f.Options.FindAll(delegate(Option o) { return o.Name == e.Name; }); if (named.Count != 1) continue; string to = e.Gain > 0 ? e.To : e.From, was = e.Gain > 0 ? e.From : e.To; if (named[0].Now == was) game("effect", named[0], named[0].Choices.Find(delegate(Choice c) { return c.Name == to; }), Lang.T("Medido aqui"), F(Lang.T("Os seus benchmarks deram {0} de FPS com essa troca."), "+" + P(e.Gain > 0 ? e.Gain : 1 / (1 + e.Gain) - 1))); }
            if (main == "gpu" && below)
            {
                double need = r.Fps / goal; string why = F(Lang.T("A placa segura o jogo em {0} do tempo, com {1} FPS para uma meta de {2}. "), P(r.Gpu), N(r.Fps, "0"), goal); Option up = Upscaler(f), mode = Mode(f), scale = f == null ? null : f.Find("scale"); bool off = up != null && Said(up) == "Off";
                if (rtx && off) game("dlss", up, up.Choices.Find(delegate(Choice c) { return c.Nv != null && c.Nv.Contains("DLSS"); }), guess, why + Lang.T("O DLSS desenha menos pontos e completa a imagem."));
                else if (rtx && mode != null && Side(Said(mode)) > .5) { Choice pick = null; double side = Side(Said(mode)); foreach (Choice c in mode.Choices) { double s = Side(c.Nv); if (s <= 0 || s >= side) continue; if (pick == null || Side(pick.Nv) > s && Math.Pow(Side(pick.Nv) / side, 2) > need) pick = c; } game("dlss", mode, pick, guess, why + Lang.T("Este modo desenha menos pontos por quadro.")); }
                else if (scale != null && scale.Value > 60) { double to = Math.Max(50, scale.Value * Math.Sqrt(need)); Choice pick = null; double far = 99; foreach (Choice c in scale.Choices) { double v; if (!double.TryParse(c.Nv, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v >= scale.Value || Math.Abs(v - to) >= far) continue; far = Math.Abs(v - to); pick = c; } game("scale", scale, pick, guess, why + Lang.T("Este modo desenha menos pontos por quadro.")); }
            }
            // the processor is late: lighter graphics would not help, frames made by the graphics chip do
            if (calm && main == "cpu" && below && creates && !full && r.Fps >= 45)
            {
                string why = F(Lang.T("O processador segura o jogo em {0} do tempo, então baixar os gráficos quase não ajuda. Quadros criados pela placa não dependem dele. A imagem fica mais fluida, a resposta não."), P(r.Cpu + r.Core)); if (made != null) { if (Said(made) == "Off" || Said(made) == "Disabled") game("made", made, made.Called("Enabled"), guess, why); } else drive("made", Dial.Smooth, index(Dial.Smooth, 1), guess, why + (f == null ? Lang.T(" Se o jogo tiver geração de quadros própria, prefira ela.") : ""));
            }
            // what gives the processor less to do in each frame: one option at a time, the one that is closest to its own top. One that was already tried here and changed nothing stays out
            if (main == "cpu" && below && f != null)
            {
                Option heavy = null; double most = 0; foreach (Option o in f.Options) { if (o.Role != "cpu" && o.Role != "both" || !o.Open || o.At <= 0 || r.Effects.Exists(delegate(Effect e) { return e.Name == o.Name && !e.Real; })) continue; double high = o.At / (double)(o.Choices.Count - 1) + (o.Role == "cpu" ? 1 : 0); if (high > most) { most = high; heavy = o; } }
                if (heavy != null) game("cpu", heavy, heavy.Choices[heavy.At - 1], guess, F(Lang.T("O processador segura o jogo em {0} do tempo, com {1} FPS para uma meta de {2}. Esta opção é trabalho dele: um nível abaixo sobra processador para o jogo, sem tirar força dele. Grave um teste antes e outro depois."), P(r.Cpu + r.Core), N(r.Fps, "0"), goal));
            }
            // for a story, an even rate looks better than a higher one that swings
            if (calm && main != "lock" && at(DriverProfile.Limit) == 0 && (f == null || f.Find("limit") == null || f.Find("limit").Value == 0) && r.Bars.Length > 0)
            {
                double over = Above(r, facts.Hz + 1); bool swings = r.Low > 0 && r.Low < r.Fps * .75, wasted = facts.Hz > 0 && over >= .3; uint best = 0; Dial d = dial(DriverProfile.Limit); if ((swings || wasted) && d != null) foreach (uint?[] v in d.Values) if (v[0] != null && v[0].Value <= facts.Hz && Above(r, v[0].Value) >= .9) best = Math.Max(best, v[0].Value);
                if (best >= 30 && best >= Math.Min(r.Fps, facts.Hz) * .75 && (asked == 0 || best >= asked)) drive("even", DriverProfile.Limit, index(DriverProfile.Limit, best), yes, wasted ? F(Lang.T("Em {0} do tempo o FPS passou dos {1} Hz da tela, e esses quadros a mais não aparecem. O limite poupa calor."), P(over), facts.Hz) : F(Lang.T("O FPS balança: {0} em média e {1} nos momentos mais lentos. Ele fica em {2} ou mais em {3} do tempo, e um ritmo constante parece mais fluido que uma média maior."), N(r.Fps, "0"), N(r.Low, "0"), best, P(Above(r, best))));
            }
            bool room = r.Load >= 0 && r.Load < .72 && main != "gpu"; string spare = F(Lang.T("A placa usou {0} da força que já mostrou neste computador. "), P(r.Load));
            if (room && calm && !below && !full && at(Dial.Aniso) == 0 && (f == null || !f.Options.Exists(delegate(Option o) { return o.Name == Lang.T("Filtro de textura"); }))) drive("sharp", Dial.Aniso, index(Dial.Aniso, 16), guess, spare + Lang.T("Sobra para deixar o chão nítido ao longe."));
            if (room && main == "lock" && !below && mine != null && mine.ContainsKey(DriverProfile.Power) && at(DriverProfile.Power) == 1) drive("power", DriverProfile.Power, 0, yes, spare + Lang.T("Energia no máximo aqui só esquenta."));
            return l;
        }
    }

    /// What the driver held before Box Box changed it, for each game, so that every change has a way back.
    public static class DriverBefore
    {
        public static string File_(string folder) { return Path.Combine(folder, "driver-antes.json"); }
        static string Key(string exe) { return exe == null ? "*" : Path.GetFileName(exe).ToLowerInvariant(); }
        static Dictionary<string, Dictionary<string, string>> All(string folder) { string f = File_(folder); if (!File.Exists(f)) return new Dictionary<string, Dictionary<string, string>>(); return Store.Js().Deserialize<Dictionary<string, Dictionary<string, string>>>(Store.Text(f)) ?? new Dictionary<string, Dictionary<string, string>>(); }
        /// Only the first value of each setting is kept: it is the one from before this program. false when it could not be written down, and then nothing may change.
        public static bool Keep(string folder, string exe, Dictionary<uint, uint> now, IEnumerable<uint> ids)
        {
            try { Dictionary<string, Dictionary<string, string>> all = All(folder); Dictionary<string, string> d; if (!all.TryGetValue(Key(exe), out d) || d == null) all[Key(exe)] = d = new Dictionary<string, string>(); foreach (uint id in ids) { string k = id.ToString(CultureInfo.InvariantCulture); uint v; if (!d.ContainsKey(k)) d[k] = now.TryGetValue(id, out v) ? v.ToString(CultureInfo.InvariantCulture) : ""; } return Store.Original(File_(folder), Store.Js().Serialize(all)); }
            catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        /// What has to be written to go back; empty when everything already is as it was. Null means the way NVIDIA ships it.
        public static Dictionary<uint, uint?> Back(string folder, string exe, Dictionary<uint, uint> now)
        {
            Dictionary<uint, uint?> back = new Dictionary<uint, uint?>(); if (now == null) return back; try { Dictionary<string, string> d; if (!All(folder).TryGetValue(Key(exe), out d) || d == null) return back; foreach (KeyValuePair<string, string> p in d) { uint id, v, is_; if (!uint.TryParse(p.Key, out id)) continue; uint? was = uint.TryParse(p.Value, out v) ? v : (uint?)null; bool has = now.TryGetValue(id, out is_); if (was == null ? has : !has || is_ != was.Value) back[id] = was; } }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return back;
        }
        public static void Forget(string folder, string exe) { try { Dictionary<string, Dictionary<string, string>> all = All(folder); if (all.Remove(Key(exe))) Store.Original(File_(folder), Store.Js().Serialize(all)); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// DLSS, frame generation and Reflex as the open game has them written in its own file. It is what was chosen there, not a measurement; a game whose file is not known says nothing.
    sealed class Written
    {
        string path, part, dlss, made, reflex; DateTime stamp; int asked; bool busy; readonly object gate = new object();
        public static string Upscale(GameFile f) { Option up = Tailor.Upscaler(f), mode = Tailor.Mode(f); if (up != null && (mode == null || up.At >= 0 && (up.Choices[up.At].Nv == "Off" || !(up.Choices[up.At].Nv ?? "").Contains("DLSS")))) return up.Now; return mode == null ? null : mode.Now; }
        public void Fill(Stats s, string exe, string which)
        {
            lock (gate) { if (exe != path || which != part) { path = exe; part = which; dlss = made = reflex = null; stamp = DateTime.MinValue; asked = 0; } s.Dlss = dlss; s.Made = made; s.Reflex = reflex; if (exe == null || busy || asked != 0 && unchecked(Environment.TickCount - asked) < 20000) return; busy = true; asked = Environment.TickCount | 1; }
            ThreadPool.QueueUserWorkItem(delegate { GameFile f = null; DateTime when = DateTime.MinValue; bool same = false; try { string file = GameFile.At(exe, which); if (file != null) { when = File.GetLastWriteTimeUtc(file); lock (gate) same = when == stamp; if (!same) f = GameFile.Read(exe, which); if (f != null) { Option m = Tailor.Between(f), r = Tailor.Reflex(f); string up = Upscale(f); lock (gate) if (exe == path && which == part) { stamp = when; dlss = up; made = m == null ? null : m.Now; reflex = r == null ? null : r.Now; } } } } catch (Exception) { } /* a file nobody foresaw must not bring the monitor down */ finally { lock (gate) busy = false; } });
        }
    }

    /// The window: what suits the game that is open on the page of games.
    sealed partial class Ui
    {
        string fitOf, fitNote, fitNoteOf; Dictionary<uint, uint> fitMine, fitEvery; List<Dial> fitDials; Shield.Found fitGuard; bool fitRead;
        void Fits(GameInfo g, GameProfile p)
        {
            string key = game; if (fitNoteOf != key) { fitNoteOf = key; fitNote = null; }
            if (fitOf != key)
            {
                fitOf = key; fitMine = fitEvery = null; fitDials = null; fitGuard = null; fitRead = example; if (example) { fitMine = new Dictionary<uint, uint>(); fitDials = Dial.All(book.Facts.Hz); } else { string exe = g.Path, name = g.Name; int hz = book.Facts.Hz; Behind_(delegate { Shield.Found guard = Shield.Of(exe, name); Dictionary<uint, uint> mine = null, every = null; List<Dial> l = null; if (exe != null && DriverProfile.Present) { mine = DriverProfile.Read(exe); every = DriverProfile.Read(null); if (mine != null && every != null) l = Dial.Known(hz); else mine = every = null; } Window.Dispatcher.BeginInvoke(new Action(delegate { if (fitOf != key || game != key) return; fitGuard = guard; fitMine = mine; fitEvery = every; fitDials = l; fitRead = true; FitRows(); })); }, delegate(string say) { if (fitOf != key || game != key) return; fitOf = null; fitRead = true; fitNote = say + Lang.T(" Não consegui ler o driver. Tento de novo quando você voltar a este jogo."); FitRows(); }); }
            }
            FitRows();
        }
        void FitRows()
        {
            string key = game; if (key == null) return; GameInfo g = Of(key); GameProfile p = config.Game(key); Report r; if (!book.Reports.TryGetValue(key, out r)) r = new Report(); string part; book.Part.TryGetValue(key, out part); string chosen = p == null ? null : p.Kind; Sort_ sort = Tailor.Kind(key, chosen, part, fitGuard); bool was = loading; loading = true; foreach (ListBoxItem i in Get<ListBox>("FitKind").Items) i.IsSelected = (string)i.Tag == (chosen ?? ""); loading = was;
            bool enough = r.Minutes >= Tailor.Enough; Say("FitLead", Tailor.Lead(r, book.Facts, g.Seconds)); Say("FitWhy", fitRead ? sort.Why : Lang.T("Lendo o driver.")); StackPanel to = Get<StackPanel>("FitList"); to.Children.Clear(); List<Suit> l = fitRead ? Tailor.Make(r, book.Facts, sort.Kind, p == null ? 0 : p.Goal, fitMine, fitEvery, fitDials, gpuName) : new List<Suit>(); bool playing = !example && g.Path != null && Editor.Running(g.Path);
            if (enough && fitRead) { Say("FitWhy", Tailor.Lead(r, book.Facts, g.Seconds) + " " + sort.Why); Say("FitLead", l.Count == 0 ? Lang.T("Nada para mudar aqui") : Count(l.Count, Lang.T("ajuste vale a pena"), Lang.T("ajustes valem a pena"))); } /* the answer first, and under it the numbers it comes from */
            foreach (Suit f in l)
            {
                Suit one = f; to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); Button b = new Button(); b.Content = Lang.T("Aplicar"); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(20, 0, 0, 0); b.IsEnabled = f.Pick == null || !playing; AutomationProperties.SetName(b, Lang.T("Aplicar") + ": " + f.Name + ", " + f.To); b.Click += delegate { Wear(key, one); }; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b);
                FrameworkElement tag = Tag(f.Sure); tag.VerticalAlignment = VerticalAlignment.Center; tag.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(tag, Dock.Right); d.Children.Add(tag); StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = f.Name + ": " + f.Now + "  →  " + f.To; n.FontWeight = FontWeights.SemiBold; n.TextWrapping = TextWrapping.Wrap; s.Children.Add(n); TextBlock t = Small(f.Why); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); TextBlock where = Small(f.Pick != null ? Lang.T("Muda no arquivo do jogo.") : Lang.T("Muda no driver da NVIDIA, só para este jogo.")); s.Children.Add(where); d.Children.Add(s); to.Children.Add(d);
            }
            Say("FitNote", fitNote ?? (!enough || !fitRead ? "" : l.Count == 0 ? "" : playing ? Lang.T("O jogo está aberto. Feche para mudar por aqui, porque ele grava o arquivo de novo ao sair.") : Lang.T("Nada muda sem o seu clique, e o valor de antes fica guardado."))); Get<TextBlock>("FitNote").Visibility = If(Get<TextBlock>("FitNote").Text != "");
        }
        void Wear(string key, Suit f)
        {
            if (example || game != key) return; if (f.Pick != null) { GameFile file; if (!book.Options.TryGetValue(key, out file) || file == null) return; string r = Editor.Apply(Folder, file, Of(key).Path, new Choice[] { f.Pick }); levelNote = fitNote = r ?? f.Name + ": " + f.To + Lang.T(". Gravado e conferido. Para voltar, use Desfazer o que mudei, nos ajustes do jogo."); Reread(key); return; }
            Drive(Of(key).Path, f.Set, f.Name + ": " + f.To + Lang.T(". Guardado no driver e conferido. Para voltar, use Desfazer o que mudei, nos ajustes do driver.")); fitNote = driverNote; driverOf = null; Window.Dispatcher.BeginInvoke(new Action(delegate { if (game == key) Detail(); }));
        }
        void WireFits()
        {
            ListBox kind = Get<ListBox>("FitKind"); kind.SelectionChanged += delegate { ListBoxItem i = kind.SelectedItem as ListBoxItem; if (loading || i == null || game == null) return; config.Remember(game, Of(game).Name); string v = (string)i.Tag; config.Game(game).Kind = v == "" ? null : v; Changed(false); fitNote = null; Window.Dispatcher.BeginInvoke(new Action(FitRows)); };
            Get<Button>("DriverRest").Click += delegate { everyDial = !everyDial; DriverRows(); }; Get<Button>("DriverUndo").Click += delegate { if (example || game == null || driver == null) return; string exe = everyGame ? null : Of(game).Path; Dictionary<uint, uint?> back = DriverBefore.Back(Folder, exe, DriverProfile.Read(exe)); if (back.Count == 0) return; if (Drive(exe, back, Lang.T("O driver voltou ao que era antes do Box Box."))) DriverBefore.Forget(Folder, exe); fitNote = null; Window.Dispatcher.BeginInvoke(new Action(Detail)); };
        }
    }
}
