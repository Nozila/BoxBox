using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What a sentence about music asks for. Kind: now, pause, play, next, back, volume, find, which (a playlist without its name).
    sealed class Tune_
    {
        public string Kind, Name, Type; /* track, artist, album, playlist; null when it was not said */ public Jukebox App; /* the player that was named */ public int To = -1, By; /* volume: to a value, or by some points */ public bool Mine;
    }

    /// A program that plays music: how people say it, how Windows names it in the media session and the process that makes its sound.
    sealed class Jukebox
    {
        public readonly string Name, Said, Id, Exe, Search; public readonly bool Browser;
        Jukebox(string name, string said, string id, string exe, string search, bool browser) { Name = name; Said = said; Id = id; Exe = exe; Search = search; Browser = browser; }
        public static readonly Jukebox Spotify = new Jukebox("Spotify", "spotify|spotfy|spotifai|espotifai", "spotify", "^spotify$", "spotify:search:{0}", false), Tube = new Jukebox("YouTube Music", "youtube music|yt music|you tube music", @"youtube.?music|ytmusic|music\.youtube", null, "https://music.youtube.com/search?q={0}", false);
        // The longest way of saying comes first. The hexadecimal number is how Firefox names itself to Windows.
        internal static readonly Jukebox[] All = { Tube, Spotify, new Jukebox("Apple Music", "apple music|itunes", "applemusic|itunes", "^(?:applemusic|itunes)$", null, false), new Jukebox("Amazon Music", "amazon music", "amazon.?music", "^amazon music$", null, false), new Jukebox("Deezer", "deezer", "deezer", "^deezer$", null, false), new Jukebox("TIDAL", "tidal", "tidal", "^tidal$", null, false), new Jukebox("VLC", "vlc", "vlc|videolan", "^vlc$", null, false), new Jukebox("Media Player", "windows media player|media player", @"zunemusic|wmplayer", @"^(?:microsoft\.media\.player|wmplayer)$", null, false),
            new Jukebox("Chrome", null, "chrome", "^chrome$", null, true), new Jukebox("Edge", null, "msedge", "^msedge$", null, true), new Jukebox("Firefox", null, "firefox|308046b0af4a39cb", "^firefox$", null, true), new Jukebox("Brave", null, "brave", "^brave$", null, true), new Jukebox("Opera", null, "opera", "^opera$", null, true), new Jukebox("Vivaldi", null, "vivaldi", "^vivaldi$", null, true) };
        /// Who owns a media session. null for a program that is not in the list: it can still be paused, it just has no known name.
        internal static Jukebox Of(string id) { return Array.Find(All, delegate(Jukebox j) { return Regex.IsMatch(id ?? "", j.Id, RegexOptions.IgnoreCase); }); }
        static string names; /// Every way of naming a player, for the grammar.
        internal static string Names { get { if (names == null) { List<string> l = new List<string>(); foreach (Jukebox j in All) if (j.Said != null) l.Add(j.Said); names = string.Join("|", l.ToArray()); } return names; } }
        internal static Jukebox Called(string said) { return Array.Find(All, delegate(Jukebox j) { return j.Said != null && Regex.IsMatch(said, "^(?:" + j.Said + ")$"); }); }
    }

    /// One player as Windows sees it now.
    sealed class Track
    {
        public object Raw; public string Id = "", Title = "", Who = "", Album = ""; public bool On, Current, Video;
        public Jukebox App { get { return Jukebox.Of(Id); } }
        public string Player { get { Jukebox j = App; if (j != null) return j.Name; string s = Id.Substring(Id.LastIndexOf('!') + 1); if (s == "" || s == "App") s = Id.Split('_', '!')[0]; return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s; } }
        public string Say { get { return "“" + Title + (Who == "" ? "”" : Lang.T("”, de ") + Who); } }
        public bool Same(Track t) { return t != null && t.Title == Title && t.Who == Who; }
    }

    /// What went wrong with Spotify, already in words for the person. It never carries an address, a body or a key.
    sealed class SongError : Exception { public readonly int Code; public SongError(int code, string say) : base(say) { Code = code; } }

    /// The account of Spotify that the person linked. The client is public; the other two are keys.
    public sealed class SpotifyKeys { public string Client { get; set; } public string Refresh { get; set; } public string Access { get; set; } public string Until { get; set; } }

    /// Music by name and by voice. What is playing is always what Windows says is playing, never what was asked for.
    static class Songs
    {
        // ---- understanding: the sentence is a verb, maybe a kind of thing, maybe a name and maybe a player. Short commands use a closed set of words: one word outside it and the sentence was about something else.
        const string Noun = "musica|musicas|som|faixa|cancao|player", Small = " a o as os um uma e essa esse esta este isso isto da do de na no pra para pro ai aqui agora ja vez so mais me ";
        const string Loud_ = "aumenta|aumente|aumentar|sobe|suba|subir|levanta", Low_ = "abaixa|abaixe|abaixar|baixa|baixe|baixar|diminui|diminua|diminuir|reduz|reduza", Set_ = "volume|coloca|coloque|poe|ponha|bota|bote|deixa|deixe|muda|mude|ajusta|qual|quanto|musica|som", Hush = "muta|mute|silencia|silencie|emudece";
        const string Strong = "toca|toque|tocar|play", Weak = "poe|ponha|por|coloca|coloque|colocar|bota|bote|botar|solta|solte|roda|rode|ouvir|escutar|ouve|escuta|liga";
        /// The names that follow "toca" in Portuguese and are not music: things that ring, instruments, files and places to touch.
        const string Other = "alarme|alarmes|despertador|timer|cronometro|sino|campainha|buzina|sirene|interfone|telefone|celular|aviso|avisos|lembrete|lembretes|notificacao|video|videos|filme|serie|arquivo|audio|audios|gravacao|violao|guitarra|piano|bateria|flauta|baixo|teclado|violino|instrumento|projeto|barco|assunto|ponto|tela|botao|campo|icone|jogo|alarm|game|games|movie|chess";
        static bool Closed(string rest, string more) { foreach (string w in rest.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (Small.IndexOf(" " + w + " ") < 0 && !Regex.IsMatch(w, "^(?:" + more + ")$")) return false; return true; }
        static bool Any(string s, string words) { return Regex.IsMatch(s, " (?:" + words + ") "); }

        /// null when it is not about music.
        internal static Tune_ Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 160 || text.IndexOf('\n') >= 0) return null; List<Word> t = Talk.Read(text.Trim()); t.RemoveAll(delegate(Word w) { return w.Raw == "?" || w.Raw == ","; }); bool asks = text.TrimEnd().EndsWith("?");
            while (t.Count > 1 && (Talk.In(t[0].N, "por favor pode voce poderia consegue me ai agora entao oi ei eu quero queria gostaria vamos quer") || t[0].N == "de" || t[0].N == "que" && Talk.In(t[1].N, "voce toque ponha coloque bote solte"))) { if (t[0].N == "por" && t[1].N != "favor") break; t.RemoveAt(0); }
            if (t.Count == 0 || t.Count > 18) return null; string s = Flat(t); Tune_ o = new Tune_();
            // "abre o Spotify e toca X": opening is part of playing
            Match m = Regex.Match(s, "^ (?:abre|abra|abrir|entra|entre|vai) (?:n?o |n?a |em )?(" + Jukebox.Names + ") (?:e |ai |depois |entao )*(?=(?:me )?(?:" + Strong + "|" + Weak + ") )"); if (m.Success) { o.App = Jukebox.Called(m.Groups[1].Value); Cut(t, m); s = Flat(t); }
            // the player, wherever it was said; "o Spotify" is the thing itself, "no Spotify" is where
            bool thing = false; MatchCollection all = Regex.Matches(s, " (no|na|do|da|pelo|pela|o|a) (?:(?:app|aplicativo|programa) (?:do |da )?)?(" + Jukebox.Names + ")(?= )"); if (all.Count > 0) { m = all[all.Count - 1]; o.App = Jukebox.Called(m.Groups[2].Value); thing = m.Groups[1].Value.Length == 1; Cut(t, m); s = Flat(t); }
            if (o.App == null && Any(s, "youtube|twitch|netflix")) return null; // videos are for the agent
            for (; ; ) { m = Regex.Match(s, " (?:por favor|pra mim|para mim|pra gente|ai) $"); if (!m.Success || t.Count < 2) break; Cut(t, m); s = Flat(t); } if (t.Count > 2 && t[t.Count - 1].N == "agora") { t.RemoveAt(t.Count - 1); s = Flat(t); } if (t.Count > 1 && t[0].N == "me") { t.RemoveAt(0); s = Flat(t); } if (t.Count == 0) return null;
            return Volume(s, o) ?? Asked(s, o) ?? Control(s, o, asks) ?? (asks && Any(s, "que|qual|quem|como|quando|onde") ? null : Named(t, s, o, thing));
        }
        static string Flat(List<Word> t) { StringBuilder b = new StringBuilder(" "); foreach (Word w in t) b.Append(w.N).Append(' '); return b.ToString(); }
        /// Takes out the words that a part of the flat sentence covers.
        static void Cut(List<Word> t, Match m) { int at = 0, first = -1, n = 0; string part = m.Value.Trim(); for (int i = 0; i < t.Count; i++) { int from = at + 1; at += t[i].N.Length + 1; if (from >= m.Index && from < m.Index + 1 + part.Length) { if (first < 0) first = i; n++; } } if (first >= 0) t.RemoveRange(first, n); }

        static Tune_ Volume(string s, Tune_ o)
        {
            if (!Any(s, "musica|musicas|player") && o.App == null) return null; string first = Regex.Replace(s, "^ (?:a|o|as) ", " ").Trim().Split(' ')[0]; bool up = Regex.IsMatch(first, "^(?:" + Loud_ + ")$"), down = Regex.IsMatch(first, "^(?:" + Low_ + ")$"), hush = Regex.IsMatch(first, "^(?:" + Hush + ")$") || Regex.IsMatch(s, "^ (?:tira|tire|corta|desliga) o som "), set = Regex.IsMatch(first, "^(?:" + Set_ + ")$"); const string size = "alta|alto|baixa|baixo|altas|baixas";
            if (!up && !down && !hush && !(set && (Any(s, "volume|maximo|minimo|metade") || Any(s, size) || Regex.IsMatch(s, @" \d+ ")))) return null; if (!Closed(s, Loud_ + "|" + Low_ + "|" + Set_ + "|" + Hush + "|" + Noun + "|" + size + @"|tira|tire|corta|desliga|em|ao|ta|muito|demais|pouco|pouquinho|bem|fundo|ate|maximo|minimo|metade|por|cento|%|pela|tocando|\d{1,3}")) return null;
            if (first == "qual" || first == "quanto") { o.Kind = "volume"; return o; } int to = Switches.Amount(s); if (Regex.IsMatch(s, @" \d+ ") && to < 0) return null; bool lots = Any(s, "muito|demais"), high = Any(s, "alta|alto|altas"), low = !down && Any(s, "baixa|baixo|baixas"); // "a música está muito alta" asks for the opposite of what it says
            o.Kind = "volume"; if (hush) o.To = 0; else if (to >= 0) o.To = to; else o.By = up ? 15 : down ? -15 : high ? lots ? -15 : 15 : low ? lots ? 15 : -15 : 0; return hush || to >= 0 || o.By != 0 ? o : null;
        }
        static Tune_ Asked(string s, Tune_ o)
        {
            bool sings = Any(s, "tocando|canta|cantando|ouvindo|escutando|rolando"); if (!Any(s, "que|qual|quem|nome") || !Any(s, "musica|som|faixa|cancao|banda|artista|cantor|cantora") && !sings || !Any(s, "essa|esse|esta|este|isso|isto|ta|toca|nome|qual") && !sings) return null;
            if (!Closed(s, Noun + "|que|qual|quem|como|nome|chama|se|banda|artista|cantor|cantora|ta|toca|tocar|tocando|canta|cantando|ouvindo|escutando|rolando|estou|to|sabe|diz|diga|fala|fale")) return null; o.Kind = "now"; return o;
        }
        static Tune_ Control(string s, Tune_ o, bool asks)
        {
            string first = s.Trim().Split(' ')[0]; bool noun = Any(s, Noun) || o.App != null; Func<string, string, Tune_> is_ = delegate(string kind, string more) { if (!Closed(s, Noun + "|" + more)) return null; o.Kind = kind; return o; };
            if (asks) return null; bool go = Regex.IsMatch(first, "^(?:pula|pule|pular|passa|passe|passar|avanca|avance|troca|troque|vai|toca|toque|" + Weak + ")$");
            if (Any(s, "proxima") || (noun || go) && Any(s, "proximo|outra|seguinte") || go && Regex.IsMatch(first, "^(?:pul|pass|avanc|troc)") && (noun || Any(s, "essa"))) return is_("next", "proxima|proximo|outra|seguinte|pula|pule|pular|passa|passe|passar|avanca|avance|troca|troque|vai|toca|toque|" + Weak);
            if (Regex.IsMatch(s, "^ (?:volta|volte|voltar) (?:a tocar|com a musica|com o som) ")) return is_("play", "volta|volte|voltar|tocar|com"); if (Any(s, "anterior") && (noun || first == "toca" || first == "volta") || Regex.IsMatch(first, "^(?:volta|volte|voltar)$") && noun) return is_("back", "anterior|volta|volte|voltar|toca|toque|vai|passada");
            if (Regex.IsMatch(first, "^(?:pausa|pause|pausar)$") || Regex.IsMatch(s, "^ (?:da|de) (?:um |o )?(?:pause|pausa) ") || Regex.IsMatch(first, "^(?:para|pare|parar)$") && (noun || Any(s, "tocar")) || Regex.IsMatch(first, "^(?:desliga|desligue|tira|tire|corta)$") && Any(s, "musica|musicas")) return is_("pause", "pausa|pause|pausar|para|pare|parar|tocar|desliga|desligue|tira|tire|corta");
            if (Regex.IsMatch(first, "^(?:despausa|despause|" + Strong + ")$") || Regex.IsMatch(s, "^ (?:da|de) (?:um |o )?play ") || Regex.IsMatch(first, "^(?:continua|continue|continuar|retoma|retome|" + Weak + ")$") && Any(s, Noun)) return is_("play", "despausa|despause|continua|continue|continuar|retoma|retome|tocar|tocando|alguma|qualquer|coisa|" + Strong + "|" + Weak); return null;
        }
        static Tune_ Named(List<Word> t, string s, Tune_ o, bool thing)
        {
            int i = 1; bool strong = Regex.IsMatch(t[0].N, "^(?:" + Strong + ")$"); if (!strong && !Regex.IsMatch(t[0].N, "^(?:" + Weak + ")$")) return null; if (i < t.Count && Talk.In(t[i].N, "pra para") && i + 1 < t.Count && t[i + 1].N == "tocar") { i += 2; strong = true; } if (i < t.Count && t[i].N == "me") i++; if (i + 1 < t.Count && Talk.In(t[i].N, "pra para") && Talk.In(t[i + 1].N, "mim gente")) i += 2; if (i >= t.Count) return null;
            // "toca nesse assunto" and "toca na tela" touch a place; "toca do coelho" is a burrow
            if (Talk.In(t[i].N, "no na nos nas nesse nessa neste nesta nele nela em ao aos do da de")) return null; int head = i; while (head < t.Count && Talk.In(t[head].N, "a o as os um uma uns umas algum alguma algumas aquela aquele essa esse esta minha meu minhas meus")) head++; if (head >= t.Count) return null; string art = head > i ? t[head - 1].N : ""; for (int k = i; k < head; k++) if (Talk.In(t[k].N, "minha meu minhas meus")) o.Mine = true;
            string n = t[head].N; if (Regex.IsMatch(n, "^(?:" + Other + ")$") || Talk.In(n, "the a an") && head + 1 < t.Count && Regex.IsMatch(t[head + 1].N, "^(?:" + Other + ")$") || Regex.IsMatch(n, "^(?:primeir|ultim|melhor)") && Any(s, Noun + "|playlist|album|disco")) return null; /* described, not named: it takes thinking */ bool song = Regex.IsMatch(n, "^(?:musica|musicas|faixa|faixas|cancao|cancoes|som)$"), kind = true; if (song) o.Type = "track"; else if (Regex.IsMatch(n, "^playlists?$")) o.Type = "playlist"; else if (Regex.IsMatch(n, "^(?:album|disco)$")) o.Type = "album"; else if (Regex.IsMatch(n, "^(?:banda|artista|cantor|cantora)$")) o.Type = "artist"; else kind = false;
            if (!strong && !kind && (o.App == null || thing)) return null; if (thing && !strong) return null; int from = kind ? head + 1 : i; string of = "";
            if (kind) { if (from + 2 < t.Count && t[from].N == "com" && t[from + 1].N == "o" && t[from + 2].N == "nome") from += 3; while (from < t.Count && Talk.In(t[from].N, "de do da dos das pra para pro chamada chamado")) of = t[from++].N; } if (kind && from >= t.Count) { if (song) { if (o.Mine) return null; o.Kind = "play"; o.Type = null; return o; } o.Kind = "which"; return o; }
            string rest = Flat(t.GetRange(from, t.Count - from)); if (!strong && Regex.IsMatch(rest, " (?:n[ao]s?|em) (?:minha|meu|lista|playlist|pasta|arquivo|video|slide|apresentacao|fila|story|site|pagina|documento|jogo|desenho|paint) ")) return null; // putting a song somewhere is not playing it
            if (Regex.IsMatch(rest, @" (?:as|a partir das|daqui a|em) \d+ (?:h |hora|min|seg|$)| as \d|(?<=\w) (?:quando (?:eu|o|a|ele|ela|for|der|chegar)|amanha|todo dia|todos os dias|toda (?:segunda|terca|quarta|quinta|sexta|noite|manha)) | (?:e|depois) (?:me |depois |ja |tambem )*(?:abaix|aument|diminu|paus|diz|diga|fal|cont|abr|fech|mand|envi|pesquis|procur|anot|lembr|avis|deslig|escrev)\w* ")) return null; // a time, or a second request: somebody else reads the whole sentence
            // "uma música do Leo" is anything by Leo, "música pra dormir" is a mood: the name of the song is not in either of them
            if (song && Talk.In(of, "do da dos das") && (n == "musicas" || n == "som" || art != "a")) o.Type = "artist"; else if (song && of != "" && of != "chamada" && !Talk.In(of, "do da dos das")) o.Type = "playlist"; else if (song && Talk.In(of, "do da dos das")) o.Type = "artist";
            o.Name = Talk.Join(t, from, t.Count).Trim(' ', '"', '“', '”', '\'', '.', '!'); if (o.Name == "" || o.Name.Length > 100) return null; o.Kind = "find"; return o;
        }

        // ---- the media session of Windows, and the mixer. All of them are replaced by the tests, which never touch the sound of the computer.
        /// The open players. null when Windows does not answer.
        internal static Func<List<Track>> See = Real; internal static Func<Track, string, bool> Press = Push; internal static Func<string, int, int> Mix = Mixer; internal static Action<string> Go = Start; internal static Action<int> Nap = delegate(int ms) { Thread.Sleep(ms); };
        const string Space = "Windows.Media.Control.GlobalSystemMediaTransportControlsSession";
        static List<Track> Real()
        {
            try
            {
                Type t = Papers.Win(Space + "Manager"), p = Papers.Win(Space + "MediaProperties"); object m = Papers.Wait(t.GetMethod("RequestAsync").Invoke(null, null), t), now = t.GetMethod("GetCurrentSession").Invoke(m, null); Func<object, string, object> get = delegate(object o, string n) { return o.GetType().GetProperty(n).GetValue(o, null); }; string front = now == null ? null : get(now, "SourceAppUserModelId") as string; List<Track> l = new List<Track>();
                foreach (object s in (System.Collections.IEnumerable)t.GetMethod("GetSessions").Invoke(m, null)) try
                {
                    Track x = new Track(); x.Raw = s; x.Id = get(s, "SourceAppUserModelId") as string ?? ""; x.Current = x.Id == front; object play = s.GetType().GetMethod("GetPlaybackInfo").Invoke(s, null); x.On = get(play, "PlaybackStatus").ToString() == "Playing"; object kind = get(play, "PlaybackType"); x.Video = kind != null && kind.ToString() == "Video";
                    try { object o = Papers.Wait(s.GetType().GetMethod("TryGetMediaPropertiesAsync").Invoke(s, null), p); if (o != null) { x.Title = (p.GetProperty("Title").GetValue(o, null) as string ?? "").Trim(); x.Who = (p.GetProperty("Artist").GetValue(o, null) as string ?? "").Trim(); x.Album = (p.GetProperty("AlbumTitle").GetValue(o, null) as string ?? "").Trim(); } } catch (Exception) { } l.Add(x); // a player that does not say the song can still be paused
                }
                catch (Exception) { } return l; // it closed while it was being read
            }
            catch (Exception) { return null; }
        }
        static bool Push(Track x, string action) { try { object ok = Papers.Wait(x.Raw.GetType().GetMethod(action).Invoke(x.Raw, null), typeof(bool)); return ok is bool && (bool)ok; } catch (Exception) { return false; } }
        static void Start(string where) { using (Process.Start(new ProcessStartInfo(where) { UseShellExecute = true })) { } }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMixer { int A(); int B(); [PreserveSig] int All(out IRows r); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IRows { [PreserveSig] int Count(out int n); [PreserveSig] int Get(int i, [MarshalAs(UnmanagedType.IUnknown)] out object row); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IRow { int A(); int B(); int C(); int D(); int E(); int F(); int G(); int H(); int I(); int J(); int K(); [PreserveSig] int Process(out int id); }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ILevel { [PreserveSig] int Set(float v, IntPtr who); [PreserveSig] int Get(out float v); [PreserveSig] int Mute(bool m, IntPtr who); [PreserveSig] int Muted(out bool m); }
        /// The volume of one program, 0 to 100, after changing it when to is not negative. -1 when that program has no sound open.
        static int Mixer(string exe, int to)
        {
            int level = -1; if (exe == null) return level; try
            {
                Switches.IDevice d; if (((Switches.IFinder)new Switches.Finder()).Usual(0, 1, out d) != 0) return -1; Guid g = typeof(IMixer).GUID; object o; IRows rows; int n; if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0 || ((IMixer)o).All(out rows) != 0 || rows.Count(out n) != 0) return -1;
                for (int i = 0; i < n; i++) { object row; int id; float v; bool off; if (rows.Get(i, out row) != 0 || ((IRow)row).Process(out id) < 0 || id == 0) continue; string name; try { using (Process p = Process.GetProcessById(id)) name = p.ProcessName; } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; } if (!Regex.IsMatch(name, exe, RegexOptions.IgnoreCase)) continue; ILevel l = (ILevel)row; if (to >= 0) { l.Set(Math.Min(100, to) / 100f, IntPtr.Zero); if (to > 0) l.Mute(false, IntPtr.Zero); } if (l.Get(out v) == 0) level = Math.Max(level, l.Muted(out off) == 0 && off ? 0 : (int)Math.Round(v * 100)); }
            }
            catch (COMException) { } catch (InvalidCastException) { } return level;
        }

        /// The player that a request is about: the one that was named, or the one that is making music. With several open, one that plays beats one that is stopped, and a music program beats a tab of the browser.
        internal static Track Pick(List<Track> all, Jukebox named, string kind)
        {
            List<Track> l = named == null ? all : all.FindAll(delegate(Track t) { return t.App == named; }); if (named == Jukebox.Tube && l.Count == 0) l = all.FindAll(delegate(Track t) { return t.App != null && t.App.Browser; }); // a tab does not say its site, only the browser
            Track best = null; int top = -1; foreach (Track t in l) { int v = (t.On != (kind == "play") ? 8 : 0) + (t.App != null && !t.App.Browser ? 4 : 0) + (t.Current ? 2 : 0) + (t.Title != "" && !t.Video ? 1 : 0); if (v > top) { top = v; best = t; } } return best;
        }

        // ---- doing, always read back from Windows
        static string Missing(Jukebox named) { return named == null ? Lang.T("Nada tocando neste computador agora. Música do ambiente eu ainda não reconheço, só a que toca aqui.") : named.Name + Lang.T(" não está tocando nada neste computador agora."); }
        /// Looks until it is as expected, or the time ends. Gives back what was seen last of that player, null when it is gone.
        static Track Until(Track was, int ms, Predicate<Track> good) { Track last = null; for (int i = 0; i <= ms; i += 300) { List<Track> l = See(); last = l == null ? null : l.Find(delegate(Track t) { return t.Id == was.Id; }); if (last != null && good(last)) return last; Nap(300); } return last; }
        internal static string Do(Tune_ o)
        {
            List<Track> all = See(); if (all == null && o.Kind != "volume") return Lang.T("Não consegui perguntar ao Windows o que está tocando."); Track t = Pick(all ?? new List<Track>(), o.App, o.Kind), a; if (o.Kind == "volume") return Level(o, t);
            if (t == null) return o.Kind == "play" ? Lang.T("Nenhum player aberto para continuar. Diga o nome, por exemplo: toca Lua Torta no Spotify.") : Missing(o.App); string on = Lang.T(" no ") + t.Player + ".", no = t.Player + Lang.T(" não aceitou o pedido.");
            switch (o.Kind)
            {
                case "now": return t.Title == "" ? t.Player + Lang.T(t.On ? " está tocando, mas não diz o nome da música." : " está aberto, mas parado.") : (t.On ? Lang.T("É ") : Lang.T("Está em pausa: ")) + t.Say + (t.Album == "" || t.Album == t.Title ? "" : Lang.T(", do álbum ") + t.Album) + "," + on;
                case "pause": if (!t.On) return Missing(o.App); if (!Press(t, "TryPauseAsync")) return no; a = Until(t, 2400, delegate(Track x) { return !x.On; }); return a == null || !a.On ? Lang.T("Pausei") + on : Lang.T("Pedi a pausa, mas o Windows ainda mostra tocando") + on;
                case "play": if (t.On) return Lang.T("Já está tocando") + (t.Title == "" ? "" : " " + t.Say) + on; if (!Press(t, "TryPlayAsync")) return no; a = Until(t, 3000, delegate(Track x) { return x.On; }); return a != null && a.On ? Lang.T("Tocando") + (a.Title == "" ? "" : " " + a.Say) + on : Lang.T("Pedi para continuar, mas o Windows ainda não mostra nada tocando") + on;
                default: if (!Press(t, o.Kind == "next" ? "TrySkipNextAsync" : "TrySkipPreviousAsync")) return no; a = Until(t, 3600, delegate(Track x) { return x.Title != "" && !x.Same(t); }); if (a != null && a.Title != "" && !a.Same(t)) return (a.On ? Lang.T("Agora é ") : Lang.T("Troquei, mas está em pausa: ")) + a.Say + on; return t.Title == "" ? Lang.T("Pedi, mas esse player não diz qual música está tocando") + on : (o.Kind == "next" ? Lang.T("Pedi a próxima, mas o Windows ainda mostra ") : Lang.T("Pedi a anterior, mas o Windows ainda mostra ")) + t.Say + on + (o.Kind == "back" ? Lang.T(" Se ela só voltou ao começo, peça de novo.") : "");
            }
        }
        static string Level(Tune_ o, Track t)
        {
            Jukebox j = t != null && t.App != null ? t.App : o.App; if (j == null && t == null) return Missing(null); string exe = j != null ? j.Exe : "^" + Regex.Escape(t.Player) + "$", name = j != null ? j.Name : t.Player; int now = Mix(exe, -1); if (now < 0) return name + Lang.T(" não está com som aberto no Windows agora. O volume geral eu mudo se você disser “abaixa o volume”.");
            string says = Lang.T("Volume do ") + name + Lang.T(" agora em "); if (o.To < 0 && o.By == 0) return says + now + "%."; int to = Math.Max(o.To < 0 ? 1 : 0, Math.Min(100, o.To >= 0 ? o.To : now + o.By)), got = Mix(exe, to); return got < 0 || Math.Abs(got - to) > 1 ? Lang.T("O Windows não deixou mudar isso.") : says + got + "%." + (j != null && j.Browser ? Lang.T(" Vale para todas as abas dele.") : "");
        }

        /// Plays by name with the linked account.
        internal static string Find(Tune_ o)
        {
            try
            {
                Hit h = Look_(o); string say = "“" + h.Title + (h.By == "" ? "”" : Lang.T("”, de ") + h.By); if (h.Uri == null) return Lang.T("Não achei “") + o.Name + Lang.T("” no Spotify."); if (!h.Sure) return Lang.T("Não achei “") + o.Name + Lang.T("” no Spotify, então não toquei nada. O mais parecido foi ") + say + ".";
                string device = Device(); if (device == null) { if (Apps.Find("spotify") == null) return Lang.T("Não achei o Spotify aberto nem instalado neste computador."); Go("spotify:"); for (int i = 0; device == null && i < 12; i++) { Nap(1000); device = Device(); } if (device == null) return Lang.T("Abri o Spotify, mas ele ainda não apareceu na sua conta como aparelho. Peça de novo em instantes."); }
                List<Track> was = See(); Track before = was == null ? null : Pick(was, Jukebox.Spotify, "now"); Call("PUT", "/me/player/play?device_id=" + Uri.EscapeDataString(device), Ai.Js().Serialize(h.Kind == "track" ? Ai.Map("uris", new object[] { h.Uri }) : Ai.Map("context_uri", h.Uri)));
                // the answer of the service only says that it accepted; what is playing is told by Windows
                Track now = null; for (int i = 0; i < 24; i++) { List<Track> l = See(); Track x = l == null ? null : Pick(l, Jukebox.Spotify, "now"); if (x != null && x.On && x.Title != "" && (h.Kind == "track" ? Alike(x.Title, h.Title) : before == null || !before.On || !x.Same(before))) { now = x; break; } Nap(350); }
                if (now == null) return Lang.T("O Spotify aceitou o pedido de ") + say + Lang.T(", mas o Windows ainda não mostra isso tocando neste computador."); return (h.Kind == "track" ? "" : (h.Kind == "playlist" ? "Playlist " : h.Kind == "album" ? Lang.T("Álbum ") : Lang.T("Artista ")) + "“" + h.Title + "”. ") + Lang.T("Tocando ") + now.Say + Lang.T(" no ") + now.Player + ".";
            }
            catch (SongError e) { return e.Message; } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir o Spotify."); }
        }
        /// Without the account: the search opens in the player and the choice is of the person.
        internal static string Open(Tune_ o, Jukebox j)
        {
            if (j == Jukebox.Spotify && Apps.Find("spotify") == null) return Lang.T("Não achei o Spotify instalado neste computador."); try { Go(string.Format(j.Search, Uri.EscapeDataString(o.Name))); } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir ") + j.Name + "."; }
            return Lang.T("Pedi ao ") + j.Name + Lang.T(" a busca por “") + o.Name + Lang.T("”. Falta você escolher e dar o play.") + (j == Jukebox.Spotify ? Lang.T(" Para eu tocar direto, ligue sua conta em Ajustes, Conexões.") : "");
        }

        /// The sentence, answered. null when it is not about music, or when somebody else does it better.
        internal static Reply Answer(string text, Around a)
        {
            Tune_ o = Parse(text); if (o == null) return null; Func<string, Func<string>, Reply> slow = delegate(string wait, Func<string> work) { Reply r = new Reply(wait); r.Mood = Mood.Thinking; r.Later = work; return r; }; if (o.Kind == "which") return new Reply(o.Type == "playlist" ? Lang.T("Qual playlist? Diga o nome, por exemplo: toca a playlist foco.") : Lang.T("Qual? Diga o nome junto, por exemplo: toca o álbum Lua Torta."));
            if (o.Kind != "find") return slow(o.Kind == "now" ? Lang.T("Vendo o que está tocando…") : Lang.T("Certo…"), delegate { return Do(o); });
            Jukebox j = o.App ?? Jukebox.Spotify; if (j == Jukebox.Spotify && Linked) return slow(Lang.T("Procurando no Spotify…"), delegate { return Find(o); }); bool here = Apps.Find(j.Name) != null; if (o.App == null && !here && Ai.Ready) return null; // no player was named and there is none here: it may be conversation
            if (a.Config.Has("agent") && Ai.Ready && (here || j.Search != null)) { Reply r = new Reply(Lang.T("Fazendo. Para interromper, use o botão Parar na tela.")); r.Act = o.App != null ? text : text.TrimEnd('.', '!', ' ') + Lang.T(" no Spotify"); r.Mood = Mood.Thinking; return r; }
            return j.Search == null ? new Reply(Lang.T("Pelo nome eu só procuro no Spotify e no YouTube Music. No ") + j.Name + Lang.T(" eu pauso, continuo, troco de música e mudo o volume do que já está aberto.")) : slow(Lang.T("Abrindo a busca…"), delegate { return Open(o, j); });
        }

        // ---- the account of Spotify, optional. The person creates the client on the site of Spotify and signs in there; the program never sees the password.
        internal const string FileName = "spotify.dat"; internal static readonly Vault<SpotifyKeys> Box = new Vault<SpotifyKeys>(FileName, "BoxBox.Spotify"); internal static string Api = "https://api.spotify.com/v1", Login = "https://accounts.spotify.com"; internal const string Back = "/boxbox", Scopes = "user-read-playback-state user-modify-playback-state playlist-read-private"; internal const int Port = 8888;
        public static bool Linked { get { SpotifyKeys k = Box.Now; return !string.IsNullOrEmpty(k.Refresh) && !string.IsNullOrEmpty(k.Client); } }
        public static void Forget() { Box.Edit(delegate(SpotifyKeys k) { k.Refresh = k.Access = k.Until = null; }); }
        static string Again { get { return Lang.T("O Spotify pediu para você entrar de novo. É em Ajustes, Conexões."); } }

        static string Send(string method, string url, string kind, string body, string bearer, out int code)
        {
            code = 0; Uri u = new Uri(url); if (u.Scheme != "https" && !u.IsLoopback) throw new SongError(0, Lang.T("Não consegui falar com o Spotify.")); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u); q.Method = method; q.Timeout = q.ReadWriteTimeout = 12000; q.AllowAutoRedirect = false; q.UserAgent = "BoxBox"; if (bearer != null) q.Headers["Authorization"] = "Bearer " + bearer;
            try { if (body != null) { byte[] b = Encoding.UTF8.GetBytes(body); q.ContentType = kind; q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); } using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) { code = (int)r.StatusCode; using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return t.ReadToEnd(); } }
            catch (WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; if (r == null) throw new SongError(0, Lang.T("Não consegui falar com o Spotify.")); code = (int)r.StatusCode; try { using (r) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return t.ReadToEnd(); } catch (IOException) { return ""; } } catch (IOException) { throw new SongError(0, Lang.T("Não consegui falar com o Spotify.")); }
        }
        static object Json(string s) { try { return Ai.Js().DeserializeObject(s ?? ""); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        static string Form(params string[] p) { StringBuilder b = new StringBuilder(); for (int i = 0; i + 1 < p.Length; i += 2) b.Append(i == 0 ? "" : "&").Append(p[i]).Append('=').Append(Uri.EscapeDataString(p[i + 1])); return b.ToString(); }
        /// Keeps what the service gave. A new refresh key makes the old one stop working, so it is written before it is used.
        static string Keep(object o, string client) { string access = Ai.Str(o, "access_token"), next = Ai.Str(o, "refresh_token"); object n = Ai.Get(o, "expires_in"); if (access == "") throw new SongError(-2, Lang.T("O Spotify respondeu algo que eu não entendi.")); string until = Store.Stamp(DateTime.Now.AddSeconds((n is int ? (int)n : 3600) - 60)); if (!Box.Edit(delegate(SpotifyKeys k) { k.Client = client; k.Access = access; k.Until = until; if (next != "") k.Refresh = next; })) throw new SongError(-4, Lang.T("Não consegui guardar a chave do Spotify neste computador.")); return access; }
        /// A key that works now. bad: the one that the service has just refused. The window and the program near the clock take turns, because a refresh key may work only once.
        static string Token(string bad)
        {
            using (Mutex m = new Mutex(false, "BoxBox.Spotify.Chave"))
            {
                bool mine = false; try
                {
                    try { mine = m.WaitOne(20000); } catch (AbandonedMutexException) { mine = true; } if (!mine) throw new SongError(0, Lang.T("Não consegui falar com o Spotify.")); SpotifyKeys k = Box.Now; if (string.IsNullOrEmpty(k.Refresh)) throw new SongError(401, Again); if (!string.IsNullOrEmpty(k.Access) && k.Access != bad && Store.Time(k.Until) > DateTime.Now) return k.Access;
                    int code; string r = Send("POST", Login + "/api/token", "application/x-www-form-urlencoded", Form("grant_type", "refresh_token", "refresh_token", k.Refresh, "client_id", k.Client), null, out code); object o = Json(r); if (code == 200) return Keep(o, k.Client); if (Ai.Str(o, "error") == "invalid_grant") { Forget(); throw new SongError(401, Again); } throw new SongError(code, code == 429 ? Slow_ : Lang.T("O Spotify não renovou a entrada agora. Tente de novo em instantes."));
                }
                finally { if (mine) m.ReleaseMutex(); }
            }
        }
        static string Slow_ { get { return Lang.T("O Spotify pediu para esperar um pouco. Tente de novo em instantes."); } }
        static object Call(string method, string path, string body)
        {
            string key = Token(null), r; int code; r = Send(method, Api + path, "application/json", body, key, out code); if (code == 401) r = Send(method, Api + path, "application/json", body, Token(key), out code); if (code >= 200 && code < 300) return Json(r);
            throw new SongError(code, code == 401 ? Again : code == 403 ? r.IndexOf("premium", StringComparison.OrdinalIgnoreCase) >= 0 ? Lang.T("O Spotify só deixa outro programa escolher a música em contas Premium.") : Lang.T("O Spotify recusou. Confira se a sua conta está liberada no aplicativo que você criou lá.") : code == 404 ? Lang.T("O Spotify não achou onde tocar. Abra o programa dele e peça de novo.") : code == 429 ? Slow_ : Lang.T("O Spotify não conseguiu agora. Tente de novo em instantes."));
        }
        /// This computer among the devices of the account; never somebody's phone or speaker. null while it is not there.
        static string Device()
        {
            List<string[]> pcs = new List<string[]>(); foreach (object d in Ai.List(Ai.Get(Call("GET", "/me/player/devices", null), "devices"))) if (Ai.Str(d, "id") != "" && !Ai.Yes(d, "is_restricted") && Ai.Str(d, "type").ToLowerInvariant() == "computer") pcs.Add(new string[] { Ai.Str(d, "id"), Ai.Str(d, "name") }); string[] me = pcs.Find(delegate(string[] x) { return string.Equals(x[1], Environment.MachineName, StringComparison.OrdinalIgnoreCase); }); return me != null ? me[0] : pcs.Count == 1 && pcs[0][1] == "" ? pcs[0][0] : null;
        }

        sealed class Hit { public string Uri, Title = "", By = "", Kind; public bool Sure; }
        static string Norm(string s) { return " " + string.Join(" ", Talk.Words(s).ToArray()) + " "; }
        static bool Alike(string a, string b) { a = Norm(a); b = Norm(b); return a == b || a.Trim() != "" && b.Trim() != "" && (a.Contains(b) || b.Contains(a)); }
        /// Is every word that matters of what was asked in what was found?
        static bool Covers(string found, string asked) { string f = Norm(found); int n = 0; foreach (string w in Talk.Words(asked)) if (!Talk.In(w, "a o as os de do da dos das e the of by")) { n++; if (!f.Contains(" " + w + " ")) return false; } return n > 0 || Alike(found, asked); }
        static Hit One(object x, string kind) { if (x == null || Ai.Str(x, "uri") == "") return null; Hit h = new Hit(); h.Uri = Ai.Str(x, "uri"); h.Title = Ai.Str(x, "name"); h.Kind = kind; List<string> who = new List<string>(); foreach (object a in Ai.List(Ai.Get(x, "artists"))) who.Add(Ai.Str(a, "name")); h.By = string.Join(", ", who.ToArray()); return h; }
        static List<Hit> Hits(object r, string kind) { List<Hit> l = new List<Hit>(); foreach (object x in Ai.List(Ai.Get(Ai.Get(r, kind + "s"), "items"))) { Hit h = One(x, kind); if (h != null) l.Add(h); } return l; }
        /// What to play. Sure is false when nothing found has the words that were asked: then it is told, not played.
        static Hit Look_(Tune_ o)
        {
            if (o.Type == "playlist") { List<Hit> own = new List<Hit>(); foreach (object x in Ai.List(Ai.Get(Call("GET", "/me/playlists?limit=50", null), "items"))) { Hit h = One(x, "playlist"); if (h != null) own.Add(h); } Hit mine = own.Find(delegate(Hit h) { return Norm(h.Title) == Norm(o.Name); }) ?? own.Find(delegate(Hit h) { return Covers(h.Title, o.Name); }); if (mine != null) { mine.Sure = true; return mine; } if (o.Mine) return new Hit(); }
            string[] kinds = o.Type != null ? new string[] { o.Type } : new string[] { "artist", "track", "album", "playlist" }; object r = Call("GET", "/search?limit=10&type=" + string.Join(",", kinds) + (o.Type == null ? "&best_match=true" : "") + "&q=" + Uri.EscapeDataString(o.Name), null); List<Hit> all = new List<Hit>();
            if (o.Type == null) foreach (object x in Ai.List(Ai.Get(Ai.Get(r, "best_match"), "items"))) if (Array.IndexOf(kinds, Ai.Str(x, "type")) >= 0) { Hit h = One(x, Ai.Str(x, "type")); if (h != null && Covers(h.Title + " " + h.By, o.Name)) { h.Sure = true; return h; } }
            foreach (string k in kinds) all.AddRange(Hits(r, k)); Hit best = o.Type == null ? all.Find(delegate(Hit h) { return Norm(h.Title) == Norm(o.Name); }) : null; if (best == null) best = all.Find(delegate(Hit h) { return h.Kind == "track" && Covers(h.Title + " " + h.By, o.Name); }) ?? all.Find(delegate(Hit h) { return Covers(h.Title + " " + h.By, o.Name); }); if (best != null) { best.Sure = true; return best; }
            best = all.Find(delegate(Hit h) { return h.Kind == (o.Type ?? "track"); }); if (best == null) return new Hit(); best.Sure = o.Type == "playlist"; return best; // a playlist for a mood rarely has the word in its name, and the answer says which one it was
        }

        // ---- signing in, in the browser of the person
        static string Url64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        internal static string Challenge(string verifier) { using (SHA256 h = SHA256.Create()) return Url64(h.ComputeHash(Encoding.ASCII.GetBytes(verifier))); }
        internal static bool Client(string s) { return Regex.IsMatch(s ?? "", "^[0-9a-fA-F]{32}$"); }
        /// Opens the page of Spotify and waits for the browser to come back to this computer. null when it worked, otherwise what went wrong.
        internal static string Sign(string client, Action<string> open, Func<bool> stop, int seconds)
        {
            client = (client ?? "").Trim(); if (!Client(client)) return Lang.T("O Client ID tem 32 letras e números. Copie da página do seu aplicativo no Spotify."); TcpListener ear = new TcpListener(IPAddress.Loopback, Port); ear.ExclusiveAddressUse = true; try { ear.Start(4); } catch (SocketException) { ear = new TcpListener(IPAddress.Loopback, 0); ear.ExclusiveAddressUse = true; try { ear.Start(4); } catch (SocketException) { return Lang.T("O Windows não deixou receber a resposta do Spotify."); } } // with this kind of sign-in the service accepts any port of this computer
            try
            {
                string verifier = Phone.Secret(64), state = Phone.Secret(24), to = "http://127.0.0.1:" + ((IPEndPoint)ear.LocalEndpoint).Port + Back; open(Login + "/authorize?" + Form("client_id", client, "response_type", "code", "redirect_uri", to, "state", state, "scope", Scopes, "code_challenge_method", "S256", "code_challenge", Challenge(verifier))); Stopwatch w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < seconds)
                {
                    if (stop != null && stop()) return Lang.T("Cancelado."); if (!ear.Pending()) { Thread.Sleep(60); continue; } string code, bad; using (TcpClient c = ear.AcceptTcpClient()) { Dictionary<string, string> q = Asked(c); if (q == null) continue; string s; bool ours = q.TryGetValue("state", out s) && s == state; q.TryGetValue("code", out code); q.TryGetValue("error", out bad); if (!ours || string.IsNullOrEmpty(code) && string.IsNullOrEmpty(bad)) { Tell(c, "400 Bad Request", Lang.T("Este endereço não vale. Volte ao Box Box e tente de novo.")); continue; } Tell(c, "200 OK", string.IsNullOrEmpty(code) ? Lang.T("Você não liberou o acesso. Pode fechar esta página.") : Lang.T("Pronto. Pode fechar esta página e voltar ao Box Box.")); }
                    if (string.IsNullOrEmpty(code)) return Lang.T("Você não liberou o acesso no Spotify."); int n; string r = Send("POST", Login + "/api/token", "application/x-www-form-urlencoded", Form("grant_type", "authorization_code", "code", code, "redirect_uri", to, "client_id", client, "code_verifier", verifier), null, out n); object o = Json(r); if (n != 200 || Ai.Str(o, "refresh_token") == "") return Lang.T("O Spotify não aceitou a entrada. Confira o Client ID e o endereço de retorno."); Keep(o, client); return null;
                }
                return Lang.T("O tempo para entrar acabou. Tente de novo.");
            }
            catch (SongError e) { return e.Message; } catch (SocketException) { return Lang.T("O Windows não deixou receber a resposta do Spotify."); } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir o navegador."); } finally { ear.Stop(); }
        }
        /// The fields of the first line of a request to our own address; null for any other page, like the icon that browsers ask for.
        static Dictionary<string, string> Asked(TcpClient c)
        {
            try { c.ReceiveTimeout = c.SendTimeout = 3000; NetworkStream s = c.GetStream(); byte[] b = new byte[8192]; int n = 0; string h = ""; while (n < b.Length && h.IndexOf("\r\n\r\n") < 0) { int got = s.Read(b, n, b.Length - n); if (got <= 0) break; n += got; h = Encoding.ASCII.GetString(b, 0, n); } Match m = Regex.Match(h, @"^GET " + Back + @"\?(\S*) HTTP/1"); if (!m.Success) { Tell(c, "404 Not Found", ""); return null; } Dictionary<string, string> d = new Dictionary<string, string>(); foreach (string p in m.Groups[1].Value.Split('&')) { int i = p.IndexOf('='); if (i > 0) d[p.Substring(0, i)] = Uri.UnescapeDataString(p.Substring(i + 1).Replace('+', ' ')); } return d; } catch (IOException) { return null; } catch (InvalidOperationException) { return null; }
        }
        static void Tell(TcpClient c, string status, string say) { try { byte[] b = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Box Box</title><body style=\"font:18px 'Segoe UI',sans-serif;margin:18vh auto;max-width:28em;text-align:center\">" + say), h = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + b.Length + "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n"); NetworkStream s = c.GetStream(); s.Write(h, 0, h.Length); s.Write(b, 0, b.Length); } catch (IOException) { } catch (InvalidOperationException) { } }
    }

    sealed partial class Ui
    {
        string musicNote; volatile bool musicBusy, musicStop;
        /// The account of Spotify. The password is typed on the site of Spotify, never here.
        void MusicBox()
        {
            TextBox id = new TextBox(); id.Width = 290; id.MaxLength = 64; AutomationProperties.SetName(id, Lang.T("Client ID do Spotify")); Func<bool> on = delegate { return !example && Songs.Linked; };
            Button go = Act(Lang.T("Entrar no Spotify"), delegate { if (example || musicBusy) return; string client = id.Text; musicBusy = true; musicStop = false; musicNote = Lang.T("Entre na página que abriu no navegador."); ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string say; try { say = Songs.Sign(client, Songs.Go, delegate { return musicStop; }, 300); } catch (Exception) { say = Lang.T("Não consegui falar com o Spotify."); } Window.Dispatcher.BeginInvoke(new Action(delegate { musicBusy = false; musicNote = say; if (say == null) id.Text = ""; ShowAssist(); })); }); }), quit = Act(Lang.T("Cancelar"), delegate { musicStop = true; }), off = Act(Lang.T("Desligar"), delegate { if (example) return; Songs.Forget(); musicNote = null; ShowAssist(); });
            StackPanel ask = Side(Hinted(id, "Client ID"), go), wait = Side(quit), done = Side(off); Grid all = new Grid(); all.Children.Add(ask); all.Children.Add(wait); all.Children.Add(done); string back = "http://127.0.0.1:" + Songs.Port + Songs.Back; Button copy = Act(Lang.T("Copiar endereço"), delegate { try { Clipboard.SetText(back); } catch (COMException) { } }), site = Act(Lang.T("Abrir a página"), delegate { Open("https://developer.spotify.com/dashboard"); });
            FrameworkElement help = Line(Lang.T("Como conseguir o Client ID"), Lang.T("Crie um aplicativo na página do Spotify para programadores, marque Web API e cole este endereço de retorno: ") + back, Side(copy, site)); assistShow.Add(delegate { bool v = on(); ask.Visibility = If(!v && !musicBusy); wait.Visibility = If(!v && musicBusy); done.Visibility = If(v); help.Visibility = If(!v); });
            Box("Spotify", Live_(Lang.T("Tocar pelo nome"), delegate { return musicNote ?? (on() ? Lang.T("Ligado. Peça “toca Lua Torta no Spotify” ou “põe uma playlist de foco”.") : Lang.T("Opcional, e só com conta Premium. Pausar, trocar de música e mudar o volume já funcionam sem isto.")); }, all), help);
        }
    }
}
