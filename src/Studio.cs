using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Imagines a picture on this computer, from what the user asked for: nothing is ready beforehand and each one is new. The
    /// picture is only the idea; the one that draws it, line by line in the program on the screen, is Easel with the mouse.
    internal static class Studio
    {
        const string Name = "sd-cli.exe", From = "https://github.com/leejet/stable-diffusion.cpp/releases/download/master-1352-400a530/", Hub = "https://huggingface.co/";
        internal static readonly Slab Plain = new Slab { Name = "sd-master-400a530-bin-win-vulkan-x64.zip", Bytes = 23999917, Print = "8deed846e8ca3d3aff009f64bbde37b23719b9484e8fd091382640bfecce694a" }, Fast = new Slab { Name = "sd-master-400a530-bin-win-cuda12-x64.zip", Bytes = 469140199, Print = "5418d1f04722f90dcbe6355371769899b677ada42e02af088ad62c6f86093b54" };
        internal static readonly Slab[] Parts = { new Slab { Name = "flux-2-klein-4b-Q4_K_M.gguf", Bytes = 2604311104, Print = "0b25d143c8469b342bc5af3bce92b783bf6b0636d285f7b2f75e38af63af9a15" }, new Slab { Name = "Qwen3-4B-Q4_K_M.gguf", Bytes = 2497280256, Print = "7485fe6f11af29433bc51cab58009521f205840f5b4ae3a32fa7f92e8534fdf5" }, new Slab { Name = "vae.safetensors", Bytes = 168120878, Print = "ca70d2202afe6415bdbcb8793ba8cd99fd159cfe6192381504d6c4d3036e0f04" } };
        static readonly string[] At = { "unsloth/FLUX.2-klein-4B-GGUF/resolve/a09d5bb51ac4000ccd9643d10e9db3ed14200508/flux-2-klein-4b-Q4_K_M.gguf", "Qwen/Qwen3-4B-GGUF/resolve/bc640142c66e1fdd12af0bd68f40445458f3869b/Qwen3-4B-Q4_K_M.gguf", "black-forest-labs/FLUX.2-klein-4B/resolve/e7b7dc27f91deacad38e78976d1f2b499d76a294/vae/diffusion_pytorch_model.safetensors" };
        /// With the maker's own path when its libraries are already here, and otherwise the one that every chip understands.
        static Slab Kit { get { return Motor.Nvidia ? Fast : Plain; } } static string Engine(Slab k) { return Path.GetFullPath(Path.Combine(Parcel.Home, "..", k == Fast ? "motor-desenho-nvidia" : "motor-desenho")); } internal static string Folder { get { return Path.Combine(Gguf.Home, "desenho"); } }
        static bool Ready_(Slab k) { try { string m = Path.Combine(Engine(k), "pronto.txt"); return File.Exists(Path.Combine(Engine(k), Name)) && File.Exists(m) && File.ReadAllText(m) == k.Print; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        static bool Models { get { try { return Array.TrueForAll(Parts, delegate(Slab s) { FileInfo f = new FileInfo(Path.Combine(Folder, s.Name)); return f.Exists && f.Length == s.Bytes; }); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } } }
        internal static Func<bool> Here = delegate { return Models && (Ready_(Kit) || Ready_(Plain)); };
        internal static long Bytes { get { long n = Ready_(Kit) ? 0 : Kit.Bytes; foreach (Slab s in Parts) { FileInfo f = new FileInfo(Path.Combine(Folder, s.Name)); if (!f.Exists || f.Length != s.Bytes) n += s.Bytes; } return n; } }
        /// Brings what is missing, checks each file and unpacks the engine. null when it worked.
        internal static string Fetch(Action<double, long> done, Func<bool> stop)
        {
            try
            {
                Slab k = Kit; string home = Engine(k), zip = home + ".zip"; long all = Math.Max(1, Bytes), had = 0; Directory.CreateDirectory(Folder); if (!Ready_(k)) { Directory.CreateDirectory(Path.GetDirectoryName(home)); string bad = Gguf.Fetch(From + k.Name, zip, k.Bytes, k.Print, delegate(long n) { if (done != null) done((double)n / all, all); }, stop) ?? Motor.Unpack(zip, home, k.Print, false, Name); if (bad != null) return bad; had = k.Bytes; try { File.Delete(zip); } catch (IOException) { } }
                for (int i = 0; i < Parts.Length; i++) { Slab s = Parts[i]; string to = Path.Combine(Folder, s.Name); FileInfo f = new FileInfo(to); if (f.Exists && f.Length == s.Bytes) continue; long before = had; string bad = Gguf.Fetch(Hub + At[i], to, s.Bytes, s.Print, delegate(long n) { if (done != null) done((double)(before + n) / all, all); }, stop); if (bad != null) return bad; had += s.Bytes; } return null;
            }
            catch (WebException) { return Lang.T("Não consegui baixar o motor. Veja a internet e tente de novo."); } catch (InvalidDataException) { return Lang.T("O motor veio com defeito. Tente de novo."); } catch (IOException e) { return Lang.T("Não consegui gravar o motor: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }
        internal static bool Erase() { try { foreach (string d in new string[] { Engine(Fast), Engine(Plain), Folder }) if (Directory.Exists(d)) Directory.Delete(d, true); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        /// Is it something this may draw? Nothing sexual, whoever is asking.
        internal static bool Proper(string what) { return !Regex.IsMatch(Talk.Plain(what ?? ""), @"\b(?:nu|nua|nus|nuas|nude\w*|naked|pelad\w*|sem roupa|sem blusa|sem camisa|porno\w*|porn\w*|sex\w*|erotic\w*|hentai|nsfw|penis|vagina|vulva|topless|seios?|peitos? de fora|bunda|orgia|estupr\w*|lingerie)\b"); }
        /// What is told to the one that imagines. A place has a sky and a floor; a thing alone stays on the white of the paper.
        internal static string Brief(string what)
        {
            string w = Regex.Replace(what ?? "", "[\"\\\\\r\n\t]+", " ").Trim(); if (w.Length > 240) w = w.Substring(0, 240); bool place = Regex.IsMatch(Talk.Plain(w), @"\b(?:paisagem|cenario|cidade|praia|mar|oceano|montanha\w*|floresta|campo|ceu|por do sol|espaco|rua|sala|quarto|jardim|landscape|beach|sea|city|mountain\w*|forest|sky|sunset|street|garden)\b");
            return Regex.Replace("desenho simples de " + w, @"\s+", " ") + (place ? ", tudo dentro do quadro, luz suave, " : ", fundo branco liso, tudo dentro do quadro, centralizado, luz suave vindo de cima à esquerda, sombra no chão, ") + "formas grandes e lisas, poucas cores, sem linhas de contorno, sem texto";
        }
        /// Sizes that the model knows, with the shape of the place where it is going to be drawn.
        internal static Size Shape(Size room) { double k = Math.Max(.6, Math.Min(1.8, room.Width / (double)Math.Max(1, room.Height))), h = Math.Sqrt(442368 / k); return new Size((int)Math.Round(h * k / 32) * 32, (int)Math.Round(h / 32) * 32); }
        static readonly Leash leash = new Leash();
        /// The picture, or null and why. One engine at a time uses the card: the one that thinks leaves first and comes back at the next question.
        internal static Func<string, Size, Func<bool>, KeyValuePair<Bitmap, string>> Imagine = delegate(string what, Size room, Func<bool> stop)
        {
            if (!Proper(what)) return new KeyValuePair<Bitmap, string>(null, Lang.T("Esse tipo de desenho eu não faço.")); if (Motor.Playing()) return new KeyValuePair<Bitmap, string>(null, Lang.T("Tem um jogo aberto, e criar a imagem usaria a placa inteira. Me peça de novo depois.")); Slab k = Ready_(Kit) ? Kit : Plain; string home = Engine(k), to = Path.Combine(Path.GetTempPath(), "boxbox-desenho-" + Guid.NewGuid().ToString("N") + ".png"); Size z = Shape(room);
            Motor.Stop(); Mouth.Seat.Stop(); Motor.Cool(); Queue<string> last = new Queue<string>(); try
            {
                ProcessStartInfo i = new ProcessStartInfo(Path.Combine(home, Name), "--diffusion-model \"" + Path.Combine(Folder, Parts[0].Name) + "\" --llm \"" + Path.Combine(Folder, Parts[1].Name) + "\" --vae \"" + Path.Combine(Folder, Parts[2].Name) + "\" -p \"" + Brief(what) + "\" --cfg-scale 1.0 --steps 4 -W " + z.Width + " -H " + z.Height + " -s " + new Random().Next(1, int.MaxValue) + " --offload-to-cpu --diffusion-fa -o \"" + to + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, WorkingDirectory = home };
                if (k == Fast) i.EnvironmentVariables["PATH"] = Path.GetDirectoryName(Path.GetFullPath(Motor.Exe)) + ";" + i.EnvironmentVariables["PATH"]; Trail.Home = Path.GetFullPath(Path.Combine(Parcel.Home, "..")); Trail.Set("ia", Motor.Where); using (Process p = Process.Start(i)) try
                {
                    leash.Hold(p); DataReceivedEventHandler h = delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (last) { last.Enqueue(e.Data); if (last.Count > 40) last.Dequeue(); } }; p.ErrorDataReceived += h; p.OutputDataReceived += h; p.BeginErrorReadLine(); p.BeginOutputReadLine(); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                    Stopwatch t = Stopwatch.StartNew(); while (!p.WaitForExit(150)) if (stop() || t.Elapsed.TotalSeconds > 600) { p.Kill(); p.WaitForExit(5000); return new KeyValuePair<Bitmap, string>(null, stop() ? "" : Lang.T("A imagem demorou mais de 10 minutos e eu parei.")); }
                    if (p.ExitCode != 0 || !File.Exists(to)) { string says; lock (last) says = string.Join("\n", last.ToArray()); return new KeyValuePair<Bitmap, string>(null, Motor.Tight(says) ? Lang.T("Faltou memória na placa para criar a imagem.") : Lang.T("O motor de desenho fechou sem criar a imagem (código ") + p.ExitCode + ")."); }
                }
                finally { try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } Trail.Set("ia", ""); }
                using (Bitmap b = new Bitmap(to)) return new KeyValuePair<Bitmap, string>(new Bitmap(b), null);
            }
            catch (System.ComponentModel.Win32Exception e) { return new KeyValuePair<Bitmap, string>(null, Lang.T("O Windows ou o antivírus não deixou abrir o motor (") + e.Message + ")."); } catch (IOException e) { return new KeyValuePair<Bitmap, string>(null, e.Message); } catch (ArgumentException) { return new KeyValuePair<Bitmap, string>(null, Lang.T("A imagem veio com defeito.")); }
            finally { try { File.Delete(to); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        };
    }
}
