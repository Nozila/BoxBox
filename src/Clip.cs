using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace BoxBox
{
    /// A video of the game, made by the recorder that comes with Windows, which uses the graphics card and saves in Videos, Captures.
    /// Nothing goes inside the game: it is the same shortcut the user could press, and only with the game in front.
    public static class Clip
    {
        public const int Toggle = 8, Last = 9, Stop = 10, Photo = 11, Pause = 12, Hold = 13, Go = 14; /* Pause changes from one to the other, for the shortcut and the button; Hold and Go are for who says which one it wants */ // the orders of the window and of the conversation
        internal static bool Here { get { try { using (RegistryKey k = Registry.ClassesRoot.OpenSubKey("ms-gamebar")) return k != null; } catch (UnauthorizedAccessException) { return false; } catch (System.Security.SecurityException) { return false; } } }
        /// Windows only has the last seconds when it is recording all the time, which is the choice of the user.
        internal static bool Always { get { object o = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", 0); return o is int && (int)o == 1; } }
        internal static string Folder
        {
            get { string s = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{EDC0FE71-98D8-4F4A-B920-C8DC133CB165}", null) as string; return string.IsNullOrEmpty(s) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Captures") : Environment.ExpandEnvironmentVariables(s); }
        }
        /// The newest video, and whether Windows is still writing it: while it records, nobody else can open the file.
        internal static FileInfo Newest(string folder, out bool going)
        {
            going = false; FileInfo best = null; try { foreach (string f in Directory.GetFiles(folder, "*.mp4")) { FileInfo i = new FileInfo(f); if (best == null || i.CreationTimeUtc > best.CreationTimeUtc) best = i; } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
            if (best == null) return null; try { using (best.Open(FileMode.Open, FileAccess.Read, FileShare.None)) { } } catch (FileNotFoundException) { return null; } catch (IOException) { going = true; } catch (UnauthorizedAccessException) { } return best;
        }
        static FileInfo Picture(string folder) { FileInfo best = null; try { foreach (string f in Directory.GetFiles(folder, "*.png")) { FileInfo i = new FileInfo(f); if (best == null || i.CreationTimeUtc > best.CreationTimeUtc) best = i; } } catch (IOException) { } catch (UnauthorizedAccessException) { } return best; }
        /// What was asked: Toggle, Last, Stop, Photo, or 0 when it is not about this. all: the request in plain letters, with a space around.
        internal static int Asked(string all)
        {
            if (Regex.IsMatch(all, @"^ (?:pode )?(?:salva|salve|salvar|guarda|guarde|grava|grave|clipa|clipe) (?:os |as |o |esse |este |isso |um )?(?:ultimos (?:\d+|trinta) (?:segundos|minutos)|ultimas jogadas?|clipe|lance)(?: (?:do|no) jogo)? $|^ clipa (?:isso|essa|ai) $")) return Last;
            if (Regex.IsMatch(all, @"^ (?:pode )?(?:tira|tire|tirar|bate|bata|salva|salve|faz|captura|capture) (?:uma |um |a |o )?(?:foto|print|screenshot|captura|imagem) (?:do|no|desse|da) (?:jogo|partida|gameplay) $")) return Photo;
            if (Regex.IsMatch(all, @"^ (?:pode )?(?:para|pare|parar|termina|termine|encerra|encerre) (?:de gravar(?: (?:o jogo|o video|a partida|a gameplay))?|o video|a gravacao do (?:jogo|video)) $")) return Stop;
            if (Regex.IsMatch(all, @"^ (?:pode )?(?:pausa|pause|pausar) (?:a gravacao|o gravador)(?: (?:do|desse) (?:jogo|video))? $")) return Hold;
            if (Regex.IsMatch(all, @"^ (?:pode )?(?:continua|continue|continuar|retoma|retome|retomar|volta|volte) (?:a gravacao(?: (?:do|desse) (?:jogo|video))?|a gravar|de gravar|gravando) $")) return Go;
            return Regex.IsMatch(all, @"^ (?:pode |comeca a |comece a )?(?:grava|grave|gravar|filma|filme|filmar) (?:o |a |um |uma |meu |minha |esse |essa )?(?:jogo|gameplay|partida|(?:video )(?:do jogo|da partida|da gameplay|jogando)|clipe do jogo) $") ? Toggle : 0;
        }
        /// Replaced by the tests: the shortcut, by letter.
        internal static Func<int, bool> Press = delegate(int letter) { return Hands.Down(new int[] { 91, 18, letter }); };
        /// Takes a few seconds, so it never runs on the thread of the window. front: is the game the window in front?
        public static string Do(int what, string game, Func<bool> front, string folder, int patience)
        {
            if (what >= Pause && what <= Go) return Lang.T("O gravador do Windows não tem pausa. O do Box Box tem: ligue em Jogos, Galeria."); bool going; FileInfo was = Newest(folder, out going); if (what == Stop && !going) return Lang.T("Não estou gravando nada agora."); if (what == Last && !Always) return Lang.T("Para salvar o que já passou, o Windows precisa gravar o tempo todo, e isso ocupa um pouco a placa. Se quiser, ligue em Configurações do Windows, Jogos, Capturas."); if (what == Last && going) return Lang.T("Já estou gravando. Pare a gravação para ficar com o vídeo.");
            Stopwatch t = Stopwatch.StartNew(); while (!front()) { if (t.ElapsedMilliseconds > patience) return Lang.T("O jogo não voltou para a frente, então não mexi na gravação."); Thread.Sleep(Math.Min(300, Math.Max(1, patience / 10))); }
            if (what == Photo) { FileInfo had = Picture(folder); if (!Press(0x2C)) return Lang.T("O Windows não deixou usar o atalho de captura com este jogo."); t.Restart(); while (t.ElapsedMilliseconds < patience) { Thread.Sleep(Math.Min(300, Math.Max(1, patience / 10))); FileInfo f = Picture(folder); if (f != null && (had == null || f.FullName != had.FullName)) return Lang.T("Foto salva: ") + f.Name + "."; } return Lang.T("O Windows não salvou a foto. Veja se a captura está ligada em Configurações do Windows, Jogos, Capturas."); }
            string old = was == null ? null : was.FullName; if (!Press(what == Last ? 0x47 : 0x52)) return Lang.T("O Windows não deixou usar o atalho de gravação com este jogo."); t.Restart(); while (t.ElapsedMilliseconds < patience)
            {
                Thread.Sleep(Math.Min(300, Math.Max(1, patience / 10))); bool now; FileInfo f = Newest(folder, out now); if (going) { if (f != null && !now) return Lang.T("Vídeo salvo: ") + f.Name + ", " + (f.Length / 1048576.0).ToString("0.0", Lang.Culture) + " MB."; } else if (f != null && f.FullName != old) { if (what != Last) return Lang.T("Gravando ") + game + Lang.T(". Para parar, peça de novo."); if (!now) return Lang.T("Vídeo salvo: ") + f.Name + ", " + (f.Length / 1048576.0).ToString("0.0", Lang.Culture) + " MB."; }
            }
            return going ? Lang.T("Pedi para parar, mas o Windows ainda está escrevendo o vídeo.") : Lang.T("O gravador do Windows não começou. Veja se a captura está ligada em Configurações do Windows, Jogos, Capturas.");
        }
    }
}
