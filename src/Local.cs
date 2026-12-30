using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// A file of a model: where it is, how big it is and its fingerprint, published by whoever made it.
    public sealed class Slab { public string Name { get; set; } public long Bytes { get; set; } public string Print { get; set; } public bool Eyes { get; set; } } // Eyes: the part that understands pictures

    /// An artificial intelligence that runs on this computer. The ones in the list were picked by hand and have the
    /// fingerprint written here; the ones that are searched come only from the accounts of the makers themselves.
    public sealed class Gguf
    {
        public string Id { get; set; } public string Name { get; set; } public string By { get; set; } public string About { get; set; } public string Repo { get; set; } public string Rev { get; set; } public List<Slab> Files { get; set; } public double Speed { get; set; } // Speed: words pieces per second, measured here
        public Gguf() { Files = new List<Slab>(); }
        static Gguf Make(string id, string name, string by, string about, string repo, string rev, string file, long bytes, string print, string eyes, long eyesBytes, string eyesPrint) { Gguf g = new Gguf(); g.Id = id; g.Name = name; g.By = by; g.About = about; g.Repo = repo; g.Rev = rev; g.Files.Add(new Slab { Name = file, Bytes = bytes, Print = print }); if (eyes != null) g.Files.Add(new Slab { Name = eyes, Bytes = eyesBytes, Print = eyesPrint, Eyes = true }); return g; }
        // Every one of these is under the Apache 2.0 licence, except Fara, which is MIT.
        public static readonly Gguf[] Shelf_ = {
            Make("qwen3-1.7b", "Qwen3 1.7B", "Alibaba", Lang.T("O mais leve. Responde rápido até sem placa de vídeo, mas erra mais."), "Qwen/Qwen3-1.7B-GGUF", "90862c4b9d2787eaed51d12237eafdfe7c5f6077", "Qwen3-1.7B-Q8_0.gguf", 1834426016L, "061b54daade076b5d3362dac252678d17da8c68f07560be70818cace6590cb1a", null, 0, null),
            Make("ministral-3b", "Ministral 3 3B", "Mistral", Lang.T("Leve e entende imagens."), "mistralai/Ministral-3-3B-Instruct-2512-GGUF", "eb599d408350ea2bb60452cb86be7c7b2fc28227", "Ministral-3-3B-Instruct-2512-Q4_K_M.gguf", 2147023008L, "9ed150d4367e68df0ac8e1540f6ddc65b42d0ee26378329d1ecbca60f93fc5f8", "Ministral-3-3B-Instruct-2512-BF16-mmproj.gguf", 841501856L, "70ca26e41ecea9da997e2887462ad68b848fbf64da011ff4107bbe7353519ee0"),
            Make("granite-3b", "Granite 4.2 3B", "IBM", Lang.T("Leve, feito para usar ferramentas."), "ibm-granite/granite-4.2-3b-GGUF", "c40945d71cd90f249a56985e8155551a9188dc30", "granite-4.2-3b-Q4_K_M.gguf", 2244011552L, "e0406663965846ae22a403456eb826ccce5f450840491f71952f18a7cb78e7d5", null, 0, null),
            Make("qwen3.5-4b", "Qwen3.5 4B", "Alibaba", Lang.T("Equilibrado: entende imagens e usa ferramentas."), "ggml-org/Qwen3.5-4B-GGUF", "8d43d974efc48399cb58957ad49c8b26bf5a109c", "Qwen3.5-4B-Q4_K_M.gguf", 3032091584L, "217002fa8008ef4fc6d548353a3aebef055a96e6ff8e0e2c0953ef8254a89c14", "mmproj-Qwen3.5-4B-Q8_0.gguf", 366894560L, "5a5ba634d46f9888599963bfc52194eadf099e1efdbee46d71957d911cf62654"),
            Make("fara-4b", "Fara 1.5 4B", "Microsoft", Lang.T("Treinado para usar telas: clicar, escrever e navegar. Entende imagens. Reduzido por outra pessoa e conferido com o original da Microsoft."), "bartowski/Fara1.5-4B-GGUF", "b97f335231e01efbbad37bb89b5310340fc10735", "Fara1.5-4B-Q4_K_M.gguf", 2884850784L, "aedd3e6ed7071eb0941a9d86de0f35c16f76eedb9e15dbefa2b4a4e5e7838e51", "mmproj-Fara1.5-4B-f16.gguf", 672423584L, "373320845fb5539dd55a66d3faafcd8f123e83a7318334d557a04d604f5ef84d"),
            Make("mage-4b", "Mage-VL Cowork 4B", "Microsoft", Lang.T("Treinado para usar o computador olhando a tela. Pensa antes de cada passo."), "ggml-org/Mage-VL-Cowork-GGUF", "bd54c175044fb33eeb70fbb58242233c61f6a390", "Mage-VL-Cowork-Q4_K_M.gguf", 2716070080L, "21bed9d46de020df340f94cb0a7090b8de7600b59ba9ce8a892f3df55c9a18da", "mmproj-Mage-VL-Cowork-Q8_0.gguf", 354316160L, "36e6269f4462e55b32744386685e00325a634fa6d5d485f9b91d59491810be21"),
            Make("gemma4-e2b", "Gemma 4 E2B", "Google", Lang.T("Feito para notebooks. Entende imagens."), "google/gemma-4-E2B-it-qat-q4_0-gguf", "675cff42a74c774d6cb76f76d8eacb49b48c9b93", "gemma-4-E2B_q4_0-it.gguf", 3349516256L, "fa401b55b07ee70a54c6dae3903c783a6e65064312529ea57175cb5f8dec6634", "gemma-4-E2B-it-mmproj.gguf", 986833664L, "021059cce659fe7f9170d5599761d7bbaf644b798dab9503aca30dc43e6beb14"),
            Make("gemma4-e4b", "Gemma 4 E4B", "Google", Lang.T("Entende melhor que o E2B e ocupa mais. Entende imagens."), "google/gemma-4-E4B-it-qat-q4_0-gguf", "4b4a2c1d584be7264f87aac328a1bc739ce81b6c", "gemma-4-E4B_q4_0-it.gguf", 5154941280L, "676c35070db6dbe52f93e9c864ee0fba4eddea94b9c875d9cb10daff453fbaee", "gemma-4-E4B-it-mmproj.gguf", 991552256L, "7498a37cb619e55f2fcf87eb931f56e99389ed6d432e4c5c66110694c0d65578"),
            Make("qwen3-8b", "Qwen3 8B", "Alibaba", Lang.T("Só texto, com respostas mais completas."), "Qwen/Qwen3-8B-GGUF", "7c41481f57cb95916b40956ab2f0b139b296d974", "Qwen3-8B-Q4_K_M.gguf", 5027783488L, "d98cdcbd03e17ce47681435b5150e34c1417f50b5c0019dd560e4882c5745785", null, 0, null),
            Make("ministral-8b", "Ministral 3 8B", "Mistral", Lang.T("Mais completo e entende imagens."), "mistralai/Ministral-3-8B-Instruct-2512-GGUF", "0102285ad796bd99af90f58de616092e5630e970", "Ministral-3-8B-Instruct-2512-Q4_K_M.gguf", 5198911904L, "33e7a72cf5e6e2cfc2f2847075acc013d68bba023e35310cef86b5cf8fdca761", "Ministral-3-8B-Instruct-2512-BF16-mmproj.gguf", 858283168L, "e799380f596d152ff4026a72d409ecc89c96cd437676804bc3f2ab3bd6b486ec"),
            Make("granite-8b", "Granite 4.2 8B", "IBM", Lang.T("Bom com ferramentas e documentos."), "ibm-granite/granite-4.2-8b-GGUF", "40810e10af3567962da08f06a982d795f4238bd5", "granite-4.2-8b-Q4_K_M.gguf", 5347917952L, "16a9369d0805f80b7377d25d87f937a90c05dc04ad79173a52001e42c9aab311", null, 0, null),
            Make("gemma4-12b", "Gemma 4 12B", "Google", Lang.T("Para placas de 10 GB ou mais. Entende imagens."), "google/gemma-4-12B-it-qat-q4_0-gguf", "29d097773436b69ff9feafd636ab4cf873786537", "gemma-4-12b-it-qat-q4_0.gguf", 6975879296L, "93567e57a8fe10b23569b9d9ec38cd005deedf71e29477c421a4b83f418a538b", "mmproj-gemma-4-12b-it-qat-q4_0.gguf", 175115616L, "cb018338a7538a9814d994bfe54644c71eb7ed54e31eae2f721e45fd3c260da7"),
            Make("gpt-oss-20b", "gpt-oss 20B", "OpenAI", Lang.T("O modelo aberto da OpenAI. Para placas de 16 GB."), "ggml-org/gpt-oss-20b-GGUF", "41e8a94d15d62070b36cf4553a0250717ecf46b8", "gpt-oss-20b-MXFP4.gguf", 12109566624L, "27cd6c432c7672cb812a92f611cf3ba7bbc35928262bb1e1253ff4ee6ae35901", null, 0, null)
        };
        /// What each one is for, from requests nobody had seen, done by the agent on example screens in December 2026: how many it finished, of how many, in how many it said it had finished without having (-1: that was not counted), and what was seen in the ones it did not. Only what was measured is here; the others say that they were not.
        internal sealed class Trial { public int Done, Of, False = -1; public string Good, Bad; internal double Rate { get { return (double)Done / Of; } } }
        internal static readonly Dictionary<string, Trial> Trials = new Dictionary<string, Trial> {
            { "mage-4b", new Trial { Done = 52, Of = 80, False = 8, Good = Lang.T("usar programas olhando a tela"), Bad = Lang.T("pedidos com pressa: pensa antes de cada passo") } },
            { "fara-4b", new Trial { Done = 52, Of = 80, False = 15, Good = Lang.T("clicar, escrever e navegar"), Bad = Lang.T("tarefas longas, em que o tempo acaba") } },
            { "qwen3.5-4b", new Trial { Done = 9, Of = 20, Good = Lang.T("conversar e fazer pedidos curtos"), Bad = Lang.T("saber se terminou: às vezes diz que fez sem ter feito") } } };
        [ScriptIgnore] public string Worth
        {
            get
            {
                Trial t; if (!Trusted || !Trials.TryGetValue(Id ?? "", out t)) return Lang.T("Ainda não testado usando o computador.") + (Sees ? "" : Lang.T(" Não entende imagens, então não enxerga programas que só mostram desenho."));
                return Lang.T("Usando o computador, terminou ") + t.Done + Lang.T(" de ") + t.Of + Lang.T(" pedidos no nosso teste, em telas de exemplo") + (t.False < 0 ? "" : t.False == 0 ? Lang.T(", e nunca disse que terminou sem ter terminado") : Lang.T(", e em ") + t.False + Lang.T(" disse que terminou sem ter terminado")) + Lang.T(". Boa em ") + t.Good + Lang.T(". Nem tão boa em ") + t.Bad + ".";
            }
        }
        /// A small model that guesses the next words for the big one, which only checks them: the same answers, sooner. Optional, and apart from the rest: without it nothing changes.
        static readonly Slab Qwen_ = new Slab { Name = "mtp-Qwen3.5-4B-Q4_0.gguf", Bytes = 436417984L, Print = "ed8be990c89a87df4bfa09201707802fb0a59308ce10cda664a820ee352e71df" };
        [ScriptIgnore] public Slab Boost { get { return Id == "qwen3.5-4b" && Rev == "8d43d974efc48399cb58957ad49c8b26bf5a109c" ? Qwen_ : null; } }
        [ScriptIgnore] public bool Boosted { get { try { Slab b = Boost; if (b == null) return false; FileInfo f = new FileInfo(At(b)); return f.Exists && f.Length == b.Bytes; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } } }
        public string FetchBoost(Action<double> done, Func<bool> stop) { Slab b = Boost; return b == null || !Here ? Lang.T("Baixe o modelo primeiro.") : Bring(new List<Slab> { b }, done, stop); }
        public bool EraseBoost() { Slab b = Boost; try { if (b != null) { File.Delete(At(b)); File.Delete(At(b) + Coming); } return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        [ScriptIgnore] public long Bytes { get { long n = 0; foreach (Slab p in Files) n += p.Bytes; return n; } } [ScriptIgnore] public bool Sees { get { return Files.Exists(delegate(Slab p) { return p.Eyes; }); } }
        public string Url(Slab p) { return Site + Repo + "/resolve/" + Rev + "/" + Uri.EscapeDataString(p.Name).Replace("%2F", "/"); }
        internal static string Site = "https://huggingface.co/";

        // ---- where they are kept
        /// Beside the program, unless the user chose another folder. The tests point it somewhere else.
        internal static string Fake; static string Near { get { return Fake ?? Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "modelos"); } } public static string Home { get { return string.IsNullOrEmpty(Thinker.Now.Shelf) ? Near : Thinker.Now.Shelf; } }
        internal string where; // the ones that were brought before the folder changed go on working from where they are
        [ScriptIgnore] public string Folder { get { return Path.Combine(where ?? Home, Id); } } string Card { get { return Path.Combine(Folder, "modelo.json"); } }
        /// The card is only written after every file was checked.
        [ScriptIgnore] public bool Here { get { try { if (!File.Exists(Card)) return false; foreach (Slab p in Files) { FileInfo f = new FileInfo(At(p)); if (!f.Exists || f.Length != p.Bytes) return false; } return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } } }
        public string At(Slab p) { return Path.Combine(Folder, Path.GetFileName(p.Name)); }
        /// How much of an interrupted download is already here, 0 to 1.
        [ScriptIgnore] public double Part { get { long n = 0; foreach (Slab p in Files) try { FileInfo f = new FileInfo(At(p)), g = new FileInfo(At(p) + Coming); n += f.Exists ? f.Length : g.Exists ? g.Length : 0; } catch (IOException) { } return Bytes == 0 ? 0 : (double)n / Bytes; } }
        const string Coming = ".baixando";
        public static List<Gguf> Installed()
        {
            List<Gguf> l = new List<Gguf>(); foreach (string home in Home == Near ? new string[] { Home } : new string[] { Home, Near }) try { if (Directory.Exists(home)) foreach (string d in Directory.GetDirectories(home)) { string f = Path.Combine(d, "modelo.json"); if (!File.Exists(f)) continue; try { Gguf g = Store.Js().Deserialize<Gguf>(File.ReadAllText(f)); if (g != null && g.Files != null && g.Files.Count > 0 && Clean(g.Id) && g.Id == Path.GetFileName(d) && !l.Exists(delegate(Gguf o) { return o.Id == g.Id; })) { g.where = home; if (g.Here) l.Add(g); } } catch (ArgumentException) { } catch (InvalidOperationException) { } } } catch (IOException) { } catch (UnauthorizedAccessException) { } l.Sort(delegate(Gguf a, Gguf b) { return a.Bytes.CompareTo(b.Bytes); }); return l;
        }
        /// Why the shelf could not be looked at; null when it was, or when nothing was put there yet.
        internal static string Shut()
        {
            string at = Home; try { string root = Path.GetPathRoot(Path.GetFullPath(at)); if (!Directory.Exists(at)) return Directory.Exists(root) ? null : Lang.T("O disco dos modelos não está aqui agora: ") + root + "."; Directory.GetDirectories(at); return null; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou abrir a pasta dos modelos: ") + at + "."; } catch (IOException) { return Lang.T("Não consegui abrir a pasta dos modelos: ") + at + "."; } catch (ArgumentException) { return Lang.T("Não consegui abrir a pasta dos modelos: ") + at + "."; }
        }
        public static Gguf Get(string id) { return Installed().Find(delegate(Gguf g) { return g.Id == id; }); }
        static bool Clean(string id) { return id != null && Regex.IsMatch(id, @"^[a-z0-9][a-z0-9._-]{1,80}$") && !id.Contains(".."); }
        public void Keep() { Store.Write(Card, Store.Js().Serialize(this)); }
        /// Erases only what was downloaded for this model.
        public bool Erase() { try { if (!Directory.Exists(Folder)) return true; File.Delete(Card); if (!EraseBoost()) return false; foreach (Slab x in Files) { Slab p = x; File.Delete(At(p)); File.Delete(At(p) + Coming); } if (Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        // ---- does it fit
        /// 0 fits in the graphics chip, 1 part of it goes to the memory of the computer and gets slower, 2 too big. An estimate: the files plus what the conversation takes.
        public static int Fit(long bytes, double video, double ram) { double need = bytes / 1073741824.0 + 1.1; return video > 0 && need <= video ? 0 : need <= Math.Max(0, video - 1) + Math.Max(0, ram - 6) ? 1 : 2; }
        /// The one to begin with, and why in one sentence.
        internal sealed class Pick { public Gguf G; public string Why; }
        internal const double Reads = 6; // word pieces a second: slower than that, the answer comes out slower than a person reads it
        /// calm: the AI works on the processor here. slow: the one in use, when it was measured in this computer. Nothing measured comes before the measure: among the ones that fit in the card, the one that finished most requests in the test; the size only decides between the ones nobody tested.
        internal static Pick Advise(double video, double ram, long free, bool calm, Gguf slow, Predicate<string> have = null)
        {
            if (calm) video = 0; bool late = slow != null && slow.Speed > 0 && slow.Speed < Reads; Gguf b = null; foreach (Gguf g in Shelf_) if (Fit(g.Bytes, video, ram) == 0 && (g.Bytes + Spare <= free || have != null && have(g.Id)) /* what is already here takes no more room */ && (!late || g.Bytes < slow.Bytes) && (b == null || Better(g, b))) b = g;
            if (b == null) { b = Shelf_[0]; if (Fit(b.Bytes, video, ram) == 2 || b.Bytes + Spare > free && (have == null || !have(b.Id)) || late && b.Bytes >= slow.Bytes) return null; }
            string why = late ? Lang.T("A que está em uso escreveu a ") + slow.Speed.ToString("0.#", Lang.Culture) + Lang.T(" tokens por segundo aqui, mais devagar do que se lê; esta é mais leve.") : calm ? Lang.T("A IA está no processador deste computador, e esta é a mais leve.") : Fit(b.Bytes, video, ram) > 0 ? video < 1.5 ? Lang.T("Sem uma placa de vídeo para a IA, esta é a mais leve para o processador.") : Lang.T("Nenhuma cabe inteira nos ") + video.ToString("0.#", Lang.Culture) + Lang.T(" GB da sua placa, e esta é a mais leve.") : Lang.T("Cabe nos ") + video.ToString("0.#", Lang.Culture) + Lang.T(" GB da sua placa e ") + (Trials.ContainsKey(b.Id) ? Lang.T("foi a que melhor usou o computador no nosso teste, entre as que cabem.") : Lang.T("é a mais completa que cabe; ainda não foi testada usando o computador.")); return new Pick { G = b, Why = why };
        }
        /// As many finished, but fewer false endings, is better.
        static bool Better(Gguf a, Gguf b) { Trial x, y; bool p = Trials.TryGetValue(a.Id, out x), q = Trials.TryGetValue(b.Id, out y); if (p != q) return p; if (!p) return Rank(a) > Rank(b); if (Math.Abs(x.Rate - y.Rate) > .001) return x.Rate > y.Rate; return x.False >= 0 && (y.False < 0 || (double)x.False / x.Of < (double)y.False / y.Of); }
        /// The best one for this computer that also leaves room in the disk. null when none does.
        public static Gguf Best(double video, double ram, long free) { Pick p = Advise(video, ram, free, false, null); return p == null ? null : p.G; }
        static double Rank(Gguf g) { return g.Bytes / 1e9 + (g.Sees ? 1.5 : 0); }
        public const long Spare = 2L << 30; // what must be left free in the disk
        public static long Free() { try { string at = Path.GetFullPath(Home); return new DriveInfo(Path.GetPathRoot(at)).AvailableFreeSpace; } catch (IOException) { return -1; } catch (ArgumentException) { return -1; } catch (UnauthorizedAccessException) { return -1; } }

        // ---- bringing it
        /// null when it worked; otherwise what went wrong. What came stays here, so that the next time goes on from there.
        public string Fetch(Action<double> done, Func<bool> stop) { return Bring(null, done, stop); }
        string Bring(List<Slab> only, Action<double> done, Func<bool> stop)
        {
            try
            {
                if (!Trusted) return Lang.T("Este arquivo não vem da conta de quem fez o modelo. Não baixei."); if (!Clean(Id)) return Lang.T("O nome desse modelo não serve para uma pasta."); Directory.CreateDirectory(Folder); List<Slab> want = only ?? Files; long whole = 0; foreach (Slab p in want) whole += p.Bytes; long left = only == null ? (long)(Bytes * (1 - Part)) : whole, free = Free(); if (free >= 0 && free < left + Spare) return Lang.T("Falta espaço: preciso de ") + Drawer.Size(left + Spare) + Lang.T(" livres nesse disco e há ") + Drawer.Size(free) + "."; long before = 0; foreach (Slab p in want) { long from = before; string bad = Fetch(Url(p), At(p), p.Bytes, p.Print, delegate(long n) { if (done != null) done((double)(from + n) / whole); }, stop); if (bad != null) return bad; before += p.Bytes; } if (only == null) Keep(); return null;
            }
            catch (WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; return r != null && ((int)r.StatusCode == 401 || (int)r.StatusCode == 403) ? Lang.T("O dono desse modelo só libera para quem tem conta no site dele.") : r != null && r.StatusCode == HttpStatusCode.NotFound ? Lang.T("Esse arquivo não está mais no site.") : Lang.T("A internet caiu no meio. O que já veio está guardado: é só continuar."); }
            catch (IOException e) { return e.InnerException is SocketException ? Lang.T("A internet caiu no meio. O que já veio está guardado: é só continuar.") : Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }
        /// One file, going on from where it stopped. It only gets its real name after the size and the fingerprint match.
        internal static string Fetch(string url, string to, long bytes, string print, Action<long> done, Func<bool> stop)
        {
            if (File.Exists(to) && new FileInfo(to).Length == bytes) { done(bytes); return null; } string part = to + Coming; using (SHA256 h = SHA256.Create()) using (FileStream f = new FileStream(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                byte[] b = new byte[1 << 20]; int n; long got = 0; if (f.Length > bytes) f.SetLength(0); while ((n = f.Read(b, 0, b.Length)) > 0) { h.TransformBlock(b, 0, n, null, 0); got += n; if (stop != null && stop()) return Stopped; } if (got < bytes)
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "Mozilla/5.0"; q.Timeout = 30000; q.ReadWriteTimeout = 45000; if (got > 0) q.AddRange(got); using (HttpWebResponse r = (HttpWebResponse)q.GetResponse())
                    {
                        if (r.ResponseUri.Scheme != "https" && !r.ResponseUri.IsLoopback) return Lang.T("O site respondeu por um caminho sem proteção. Não baixei."); if (got > 0 && r.StatusCode != HttpStatusCode.PartialContent) { got = 0; f.SetLength(0); h.Initialize(); } using (Stream s = r.GetResponseStream()) while ((n = s.Read(b, 0, b.Length)) > 0) { if (got + n > bytes) { f.SetLength(0); return Other_; } f.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); got += n; done(got); if (stop != null && stop()) return Stopped; }
                    }
                }
                if (got < bytes) return Lang.T("O download parou no meio. O que já veio está guardado: é só continuar."); h.TransformFinalBlock(b, 0, 0); if (BitConverter.ToString(h.Hash).Replace("-", "").ToLowerInvariant() != print) { f.SetLength(0); return Other_; }
            }
            File.Delete(to); File.Move(part, to); return null;
        }
        public static readonly string Stopped = Lang.T("Cancelado."); static readonly string Other_ = Lang.T("O arquivo não é o que o fabricante publicou. Apaguei sem usar.");

        // ---- looking for others
        /// The accounts of who makes the models, and the one of the project of the engine. Nobody else's files are offered.
        /// Files that did not come from the maker, and were proved to be the same model: made again from the original with the same tool, and compared piece by piece. Page, version and fingerprint, so that nothing else gets in through here.
        internal static readonly string[] Proved = { "bartowski/Fara1.5-4B-GGUF b97f335231e01efbbad37bb89b5310340fc10735 aedd3e6ed7071eb0941a9d86de0f35c16f76eedb9e15dbefa2b4a4e5e7838e51 373320845fb5539dd55a66d3faafcd8f123e83a7318334d557a04d604f5ef84d" };
        /// Comes from the account of the maker, or is one of the proved files, exactly.
        internal bool Trusted { get { string r = Repo; if (r == null) return false; if (Array.Exists(Makers, delegate(string[] m) { return r.StartsWith(m[0] + "/", StringComparison.Ordinal); })) return true; string all = Repo + " " + Rev; foreach (Slab f in Files) all += " " + f.Print; return Array.IndexOf(Proved, all) >= 0; } }
        public static readonly string[][] Makers = { new string[] { "Qwen", "Alibaba" }, new string[] { "google", "Google" }, new string[] { "mistralai", "Mistral" }, new string[] { "ibm-granite", "IBM" }, new string[] { "microsoft", "Microsoft" }, new string[] { "nvidia", "NVIDIA" }, new string[] { "LiquidAI", "Liquid AI" }, new string[] { "HuggingFaceTB", "Hugging Face" }, new string[] { "ggml-org", Lang.T("ggml-org, do motor") } };
        internal static Func<string, string> Read = delegate(string url) { string why, t = Web.Get(url, out why); if (t == null) throw new InvalidOperationException(why); return t; };
        /// The most used of each maker whose name has the words. Only the name and the maker are known here; the size comes when one is opened.
        public static List<Gguf> Look(string words)
        {
            List<string> w = Talk.Words(words); List<Gguf> l = new List<Gguf>(); List<KeyValuePair<long, Gguf>> all = new List<KeyValuePair<long, Gguf>>(); int down = 0; string why = null; using (CountdownEvent c = new CountdownEvent(Makers.Length))
            {
                foreach (string[] x in Makers) { string[] m = x; ThreadPool.QueueUserWorkItem(delegate { try { foreach (object o in Ai.List(Ai.Js().DeserializeObject(Read(Site + "api/models?author=" + m[0] + "&filter=gguf&sort=downloads&direction=-1&limit=40")))) { Gguf g = Named(Ai.Get(o, "id") as string, m[1], Ai.Get(o, "pipeline_tag") as string); if (g == null || !(Ai.Get(o, "gated") is bool ? !(bool)Ai.Get(o, "gated") : Ai.Get(o, "gated") == null)) continue; string plain = " " + Talk.Plain(g.Name + " " + g.By).Replace('-', ' ').Replace('.', ' ') + " "; if (!w.TrueForAll(delegate(string y) { return plain.Contains(y.Replace('.', ' ')); })) continue; object n = Ai.Get(o, "downloads"); lock (all) all.Add(new KeyValuePair<long, Gguf>(n == null ? 0 : Convert.ToInt64(n), g)); } } catch (InvalidOperationException e) { lock (all) { down++; why = e.Message; } } catch (ArgumentException) { lock (all) down++; } finally { c.Signal(); } }); } c.Wait();
            }
            if (down == Makers.Length) throw new InvalidOperationException(why ?? Lang.T("O site dos modelos não respondeu.")); all.Sort(delegate(KeyValuePair<long, Gguf> a, KeyValuePair<long, Gguf> b) { return b.Key.CompareTo(a.Key); }); foreach (KeyValuePair<long, Gguf> x in all) if (l.Count < 12) l.Add(x.Value); return l;
        }
        /// Models that only hear, speak, translate or index do not hold a conversation.
        internal static Gguf Named(string repo, string by, string kind)
        {
            if (repo == null || kind != null && kind != "text-generation" && kind != "image-text-to-text" && kind != "any-to-any" || Regex.IsMatch(repo, @"embed|audio|asr|tts|transcribe|diariz|rerank|guard|vision-encoder|reward|-base\b|moved|speech|ocr|coder?-?fim|math|bitnet", RegexOptions.IgnoreCase)) return null; Gguf g = new Gguf(); g.Repo = repo; g.By = by; g.Name = Regex.Replace(Regex.Replace(repo.Substring(repo.IndexOf('/') + 1), @"[-_](?:gguf|qat|q4_0|instruct|it|\d{4})(?=[-_]|$)", "", RegexOptions.IgnoreCase), "[-_]+", " ").Trim(); g.Id = Regex.Replace(repo.ToLowerInvariant().Replace('/', '-'), "[^a-z0-9._-]", "-"); if (g.Id.Length > 80) g.Id = g.Id.Substring(0, 80); return g;
        }
        static readonly string[] Order = { "Q4_K_M", "Q4_0", "MXFP4", "Q4_K_S", "Q4_K", "Q5_K_M", "Q8_0" };
        /// Asks for the files and picks the size that suits most computers. false when there is none it can use.
        public bool Open()
        {
            object r = Ai.Js().DeserializeObject(Read(Site + "api/models/" + Repo + "?blobs=true")); object gated = Ai.Get(r, "gated"); if (gated is string || gated is bool && (bool)gated) throw new InvalidOperationException(Lang.T("O dono desse modelo só libera para quem tem conta no site dele.")); Rev = Ai.Get(r, "sha") as string; if (Rev == null || !Regex.IsMatch(Rev, "^[0-9a-f]{40}$")) return false; List<Slab> all = new List<Slab>(); foreach (object s in Ai.List(Ai.Get(r, "siblings"))) { string n = Ai.Get(s, "rfilename") as string, p = Ai.Get(Ai.Get(s, "lfs"), "sha256") as string; object b = Ai.Get(s, "size"); if (n == null || p == null || b == null || !n.EndsWith(".gguf") || !Regex.IsMatch(p, "^[0-9a-f]{64}$") || n.Contains("..")) continue; all.Add(new Slab { Name = n, Bytes = Convert.ToInt64(b), Print = p, Eyes = n.IndexOf("mmproj", StringComparison.OrdinalIgnoreCase) >= 0 }); }
            List<Slab> main = all.FindAll(delegate(Slab p) { return !p.Eyes && !Regex.IsMatch(Path.GetFileName(p.Name), "^(?:mtp|eagle|draft|imatrix)", RegexOptions.IgnoreCase); }), pick = null; foreach (string q in Order) { string k = q; pick = main.FindAll(delegate(Slab p) { return Regex.IsMatch(p.Name, "[-_.]" + k + "(?=[-_.])", RegexOptions.IgnoreCase); }); if (pick.Count > 0) break; } if (pick == null || pick.Count == 0) pick = main.Count == 1 ? main : new List<Slab>(); if (pick.Count == 0) return false;
            if (pick.Count > 1) { Match m = Regex.Match(pick[0].Name, @"-(\d{5})-of-(\d{5})\.gguf$"); if (!m.Success) pick.RemoveRange(1, pick.Count - 1); else { string whole = pick[0].Name.Substring(0, m.Index); pick = pick.FindAll(delegate(Slab p) { return p.Name.StartsWith(whole + "-"); }); if (pick.Count != int.Parse(m.Groups[2].Value)) return false; pick.Sort(delegate(Slab a, Slab b) { return string.CompareOrdinal(a.Name, b.Name); }); } }
            Files = pick; List<Slab> eyes = all.FindAll(delegate(Slab p) { return p.Eyes; }); eyes.Sort(delegate(Slab a, Slab b) { return a.Bytes.CompareTo(b.Bytes); }); if (eyes.Count > 0) Files.Add(eyes[0]); About = eyes.Count > 0 ? Lang.T("Entende imagens.") : Lang.T("Só texto."); return true;
        }
    }

    /// One engine running, seen by every process of the program. A small process of ours takes care of it and shares, in memory, the port and a key
    /// made for that time only: without the key, no page open in a browser can use the engine.
    public sealed class Berth
    {
        readonly Func<string> channel; internal Berth(Func<string> name) { channel = name; } string Channel { get { return channel(); } }
        // 0 who takes care of it, 4 port, 8 last use, 16 how it is, 20 kept off the card, 24 places, 32 key, 96 model, 224 what went wrong
        const int Loading = 1, Working = 2, Failed = 3, Size = 1024; readonly object gate = new object(); MemoryMappedFile map; MemoryMappedViewAccessor view; string opened;
        MemoryMappedViewAccessor V { get { lock (gate) { if (view == null || opened != Channel) { map = MemoryMappedFile.CreateOrOpen(Channel, Size); view = map.CreateViewAccessor(); opened = Channel; } return view; } } }
        string Text(int at, int most) { byte[] b = new byte[most]; V.ReadArray(at, b, 0, most); int n = Array.IndexOf(b, (byte)0); return Encoding.UTF8.GetString(b, 0, n < 0 ? most : n); } void Text(int at, int most, string s) { byte[] b = new byte[most], c = Encoding.UTF8.GetBytes(s ?? ""); Array.Copy(c, b, Math.Min(c.Length, most - 1)); V.WriteArray(at, b, 0, most); }
        public string Key { get { return Text(32, 64); } } public string Address { get { return "http://127.0.0.1:" + V.ReadInt32(4) + "/"; } } public string Trouble { get { return Text(224, 700); } }
        /// It fell here before, and the brake did not answer: this time it works on the processor.
        internal bool Spared { get { return V.ReadInt32(20) == 1 && Alive; } }
        /// How many conversations it keeps at once: 1, or 2 when a test asked for it and it fitted. 0: it is not working.
        internal int Places { get { return Model == null ? 0 : Math.Max(1, V.ReadInt32(24)); } }
        /// Which engine this is: another number means that it closed and opened, and remembers nothing. 0: none is open.
        internal int Born { get { return Model == null ? 0 : V.ReadInt32(0); } }
        public string Model { get { return Alive && V.ReadInt32(16) == Working ? Text(96, 128) : null; } }
        bool Alive { get { int id = V.ReadInt32(0); if (id == 0) return false; try { using (Process p = Process.GetProcessById(id)) return !p.HasExited && p.ProcessName == Process.GetCurrentProcess().ProcessName; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } catch (System.ComponentModel.Win32Exception) { return false; } } }
        EventWaitHandle Leave { get { return new EventWaitHandle(false, EventResetMode.AutoReset, Channel + ".Leave"); } }
        public void Stop() { if (!Alive) return; using (EventWaitHandle e = Leave) e.Set(); for (int i = 0; i < 60 && Alive; i++) Thread.Sleep(100); }
        /// The time runs from the end of the last answer.
        public void Touch() { V.Write(8, DateTime.UtcNow.Ticks); }
        internal void Ready(string model, Func<bool> has)
        {
            using (Mutex m = new Mutex(false, Channel + ".Gate"))
            {
                bool mine = false; try { try { mine = m.WaitOne(170000); } catch (AbandonedMutexException) { mine = true; } if (!mine) throw new AiError(-3); if (Model == model) { Touch(); return; } if (!has()) throw new AiError(-5); Stop(); Text(224, 700, ""); V.Write(16, Loading); Touch(); using (Process p = Start(model)) { if (p == null) throw new AiError(-8); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 160000) { int s = V.ReadInt32(16); if (s == Working) { Touch(); return; } if (s == Failed || p.HasExited) throw new AiError(-8); if (Flight.Shut) throw new AiError(-9); Thread.Sleep(80); } } Stop(); throw new AiError(-3); } finally { if (mine) m.ReleaseMutex(); }
            }
        }
        static Process Start(string model) { try { return Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--motor " + model) { UseShellExecute = false, CreateNoWindow = true }); } catch (System.ComponentModel.Win32Exception) { return null; } }

        // ---- the process that takes care of it
        static readonly Leash leash = new Leash(); internal const int Again = 2; // it did not fit with little memory to spare: open it once more, with plenty
        /// line: the command of the engine for a port, null when what it needs is not here. stay: may it go on with a game open?
        internal int Run(string model, Func<int, string> line, Func<bool> stay, string missing, int places = 1)
        {
            bool first; Mutex flag = null; try { using (Mutex one = new Mutex(false, Channel + ".One")) using (EventWaitHandle leave = Leave)
            {
                try { first = one.WaitOne(15000); } catch (AbandonedMutexException) { first = true; } /* the last one may still be closing */ if (!first) return 0; V.Write(0, Process.GetCurrentProcess().Id); V.Write(16, Loading); Touch(); if (line == null) { Text(224, 700, missing); V.Write(16, Failed); return 1; } V.Write(20, 0); V.Write(24, places);
                if (!Motor.Calm()) { flag = new Mutex(false, Motor.Card); if (!Motor.Braked()) { flag.Dispose(); flag = null; Motor.Spared = true; V.Write(20, 1); } } /* before anything of the model reaches the card, and before choosing which engine opens */
                TcpListener free = new TcpListener(IPAddress.Loopback, 0); free.Start(); int port = ((IPEndPoint)free.LocalEndpoint).Port; free.Stop(); byte[] k = new byte[24]; using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(k); string key = BitConverter.ToString(k).Replace("-", ""); V.Write(4, port); Text(32, 64, key); Text(96, 128, model); Queue<string> last = new Queue<string>(); Process p; string exe = Path.GetFullPath(Motor.Exe); try
                {
                    ProcessStartInfo i = new ProcessStartInfo(exe, line(port)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, WorkingDirectory = Path.GetDirectoryName(exe) }; i.EnvironmentVariables["LLAMA_API_KEY"] = key; p = Process.Start(i); leash.Hold(p); DataReceivedEventHandler h = delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (last) { last.Enqueue(e.Data); if (last.Count > 40) last.Dequeue(); } }; p.ErrorDataReceived += h; p.OutputDataReceived += h; p.BeginErrorReadLine(); p.BeginOutputReadLine(); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                }
                catch (System.ComponentModel.Win32Exception e) { Text(224, 700, Lang.T("O Windows ou o antivírus não deixou abrir o motor (") + e.Message + ")."); V.Write(16, Failed); return 1; }
                bool up = false; int turn = 0; try
                {
                    while (true)
                    {
                        if (leave.WaitOne(up ? 1000 : 150)) return 0; if (p.HasExited) { string says; lock (last) says = string.Join("\n", last.ToArray()); if (places > 1 && (!up || Motor.Tight(says))) { Seats.Fell(model); return Again; } /* before blaming the model, the card or the engine */ if (Motor.Tight(says) && Motor.Loosen()) return Again; if (!up && Motor.Nvidia && !Motor.Tight(says)) Motor.Refuse(); Text(224, 700, Motor.Why(p.ExitCode, says)); V.Write(16, Failed); return 1; } if (!up && Health(port)) { up = true; Touch(); V.Write(16, Working); if (Channel == "BoxBox.Motor") { Trail.Home = Path.GetFullPath(Path.Combine(Parcel.Home, "..")); Trail.Set("ia", Motor.Where); } }
                        if (up && (DateTime.UtcNow - new DateTime(V.ReadInt64(8), DateTimeKind.Utc)).TotalSeconds > Motor.Rest) return 0; if (up && ++turn % 3 == 0 && (!Host || !stay() && Motor.Playing())) return 0;
                    }
                }
                finally { if (V.ReadInt32(16) != Failed) V.Write(16, 0); V.Write(0, 0); try { if (!p.HasExited) p.Kill(); for (int i = 0; i < 12 && !p.WaitForExit(5000); i++) { } /* while it is there, the model may still be on the card */ } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } p.Dispose(); if (up && Channel == "BoxBox.Motor") Trail.Set("ia", ""); }
            } } finally { if (flag != null) flag.Dispose(); } /* only now, with the model out of the card, the clock may go back */
        }
        /// Without the program near the clock nobody would close this one, so it goes too.
        static bool Host { get { try { using (Link l = new Link("BoxBox", false)) using (Process p = Process.GetProcessById(l.Host)) return !l.Closing && !p.HasExited; } catch (FileNotFoundException) { return false; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } } }
        static bool Health(int port) { try { HttpWebRequest q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/health"); q.Proxy = null; q.Timeout = 1500; using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) return r.StatusCode == HttpStatusCode.OK; } catch (WebException) { return false; } }
    }

    /// The program that runs the models, llama.cpp, made by others and brought only when the user asks. One small process of
    /// ours takes care of it: starts it when somebody needs it, closes it after minutes without use and at once when a game opens.
    public static class Motor
    {
        public const string Id = "own"; const string Channel_ = "BoxBox.Motor"; internal static string Channel = Channel_; const string Name = "llama-server.exe"; public const int Rest = 300; /// The person's word about where the AI runs, when they gave it: "processador", or "placa" and the day from which falls count again.
        static string Said { get { return Path.Combine(Parcel.Home, "..", "ia-onde.txt"); } }
        /// The AI stays off the graphics chip when it fell with the AI working on it in the last 30 days, or when the person prefers. It is slower, and the computer stays up.
        internal static bool Calm(out DateTime fell)
        {
            fell = DateTime.MinValue; DateTime since = DateTime.Now.AddDays(-30); try { if (File.Exists(Said)) { string[] p = File.ReadAllText(Said).Trim().Split('|'); if (p[0] == "processador") return true; DateTime d; if (p[0] == "placa" && p.Length > 1 && DateTime.TryParseExact(p[1], "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) && d > since) since = d; } string home = Path.GetFullPath(Path.Combine(Parcel.Home, "..")); List<DateTime> l = Suspect.Hit(Trail.Read(home), Trail.Last(home), Failures.All(Path.Combine(home, "falhas.json")), since); foreach (DateTime t in l) if (t > fell) fell = t; return l.Count > 0; }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        internal static bool Calm() { DateTime t; return Spared || Calm(out t); } internal static bool Spared; // of this engine only: the next one tries again
        /// Held by every engine that works on the graphics chip, for as long as it is open. The program near the clock looks for it.
        internal const string Card = "BoxBox.NaPlaca"; internal static Func<bool> OnCard = delegate { Mutex m; try { if (!Mutex.TryOpenExisting(Card, out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return false; } catch (IOException) { return false; } };
        /// This chip fell in the last 30 days without any tuning. While that is so, the AI does not get it at full clock.
        internal static bool Fallen(string home, DateTime now) { try { return Failures.Stock(Failures.All(Path.Combine(home, "falhas.json")), 30, now) > 0; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// The start of the load is the worst moment, so on a chip that fell here the engine only opens on it after reading that the brake is on. False: it stays off the card this time. A chip that never fell waits for nothing.
        internal static bool Braked()
        {
            string home = Root; if (!Fallen(home, DateTime.Now)) return true; Usage.Load(Path.Combine(home, "uso.json")); /* the clocks of this chip */ GpuLink l = null; try { return Braked(home, DateTime.Now, Setup.Current, Playing, delegate { if (l == null) try { l = new GpuLink(Setup.Old ? Before.Gpu : GpuControl.Channel, false); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } return new int[] { l[GpuLink.Cap], l[GpuLink.WantCap], l.Age(GpuLink.HelperBeat) }; }, Thread.Sleep); } finally { if (l != null) l.Dispose(); }
        }
        /// can: the part with permission is here. read: the clock in force, the one asked for, and how old the last sign of that part is. Three equal readings, because the brake of the engine before may be just leaving. In a game nobody touches the clock, so the card is left to it.
        internal static bool Braked(string home, DateTime now, bool can, Func<bool> playing, Func<int[]> read, Action<int> sleep)
        {
            if (!Fallen(home, now)) return true; if (playing()) return false; if (!can) return Insists(home, now); int good = 0; for (int i = 0; i < 80; i++) { int[] r = read(); good = r != null && r[0] > 0 && r[0] <= GpuLimits.Steady && r[0] == r[1] && r[2] >= -50 && r[2] < 3000 ? good + 1 : 0; if (good == 3) return !playing(); sleep(100); } return false;
        }
        static string Root { get { return Path.GetFullPath(Path.Combine(Parcel.Home, "..")); } }
        /// It fell, nobody here can hold its clock, and the person did not ask for it knowing that.
        internal static bool Unheld { get { return !Setup.Current && Fallen(Root, DateTime.Now) && !Insists(Root, DateTime.Now); } }
        /// The person asked for the card after the last fall.
        internal static bool Insists(string home, DateTime now)
        {
            try { string f = Path.Combine(home, "ia-onde.txt"); string[] p = File.Exists(f) ? File.ReadAllText(f).Trim().Split('|') : new string[0]; DateTime d; if (p.Length < 2 || p[0] != "placa" || !DateTime.TryParseExact(p[1], "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) || d > now) return false; return !Failures.All(Path.Combine(home, "falhas.json")).Exists(delegate(Failure x) { return x.Graphics && x.Offset == 0 && x.When > d && x.When <= now; }); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        internal static bool Choose(bool chip) { try { Store.Write(Said, chip ? "placa|" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) : "processador"); Stop(); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// Left alone, the engine keeps 1 GB of the card free, and gives the processor whatever does not fit in the rest: twice as slow, with every core busy. With no game open a little is enough. On a card where that did not fit, it goes back to the big margin for a month.
        internal static string Fit(bool roomy) { return " --fit on" + (roomy ? "" : " --fit-target 300"); }
        static string Slack { get { return Path.Combine(Parcel.Home, "..", "ia-folga.txt"); } }
        internal static bool Loose { get { try { return File.Exists(Slack) && File.GetLastWriteTimeUtc(Slack) > DateTime.UtcNow.AddDays(-30); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } } }
        /// true when it was the small margin that failed, and there is something else to try.
        internal static bool Loosen() { if (Loose || Calm()) return false; try { Store.Write(Slack, "1"); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// What makes the engine leave the graphics chip alone.
        internal const string Off = " --device none -ngl 0 --no-mmproj-offload";
        internal static string Where { get { return Calm() ? "processador" : Nvidia ? "placa NVIDIA" : "placa Vulkan"; } } // what the trail writes about it
        internal static readonly Slab Kit = new Slab { Name = "llama-b13722-bin-win-vulkan-x64.zip", Bytes = 31191856, Print = "03eadf1a6bc1f74342bed0d1d02b91332917dd6b9ce863d899d167d8ce8aa264" }; const string From = "https://github.com/ggml-org/llama.cpp/releases/download/b13722/";
        /// The same engine, talking to an NVIDIA chip through the maker's own path instead of the one every chip understands. The second file is NVIDIA's part of it.
        internal static readonly Slab[] Fast = { new Slab { Name = "llama-b13722-bin-win-cuda-12.4-x64.zip", Bytes = 392403320, Print = "7be1961076552565d9f67abab327252c0fec4e9a9bb1755afbe0fbe3a29aedf0" }, new Slab { Name = "cudart-llama-bin-win-cuda-12.4-x64.zip", Bytes = 391443627, Print = "8c79a9b226de4b3cacfd1f83d24f962d0773be79f1e7b75c6af4ded7e32ae1d6" } }; internal static long FastBytes { get { return Fast[0].Bytes + Fast[1].Bytes; } }
        static string Lane { get { return Path.Combine(Parcel.Home, "..", "motor-ia-nvidia"); } } static bool Marked(string home, string print) { try { string m = Path.Combine(home, "pronto.txt"); return File.Exists(Path.Combine(home, Name)) && File.Exists(m) && File.ReadAllText(m) == print; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        public static bool Nvidia { get { return Marked(Lane, Fast[0].Print); } }
        /// Only for a chip of NVIDIA with a driver that knows this version of its path.
        internal static bool Suits(string driver) { double v; return driver != null && double.TryParse(driver, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v >= 551.61; }
        public static string FetchFast(Action<double> done, Func<bool> stop)
        {
            string home = Path.GetFullPath(Lane), temp = home + "-vindo"; try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(home)); long had = 0; foreach (Slab s in Fast) { long before = had; string bad = Gguf.Fetch(From + s.Name, Path.Combine(Path.GetDirectoryName(home), s.Name), s.Bytes, s.Print, delegate(long n) { if (done != null) done((double)(before + n) / FastBytes); }, stop); if (bad != null) return bad; had += s.Bytes; }
                if (Directory.Exists(temp)) Directory.Delete(temp, true); string no = Unpack(Path.Combine(Path.GetDirectoryName(home), Fast[1].Name), temp, "", true); if (no == null) no = Unpack(Path.Combine(Path.GetDirectoryName(home), Fast[0].Name), home, "", false); if (no != null) return no; Stop(); foreach (string f in Directory.GetFiles(temp, "*.dll")) { string to = Path.Combine(home, Path.GetFileName(f)); File.Delete(to); File.Move(f, to); } File.WriteAllText(Path.Combine(home, "pronto.txt"), Fast[0].Print); foreach (Slab s in Fast) File.Delete(Path.Combine(Path.GetDirectoryName(home), s.Name)); return null;
            }
            catch (WebException) { return Lang.T("Não consegui baixar o motor. Veja a internet e tente de novo."); } catch (InvalidDataException) { return Lang.T("O motor veio com defeito. Tente de novo."); } catch (IOException e) { return Lang.T("Não consegui gravar o motor: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar o motor na pasta do Box Box."); } finally { try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        /// It did not even open here: the other one takes its place at the next question, and this one stays out until it is asked for again.
        internal static void Refuse() { try { File.Delete(Path.Combine(Lane, "pronto.txt")); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public static bool EraseFast() { Stop(); for (int i = 0; ; i++) try { if (Directory.Exists(Lane)) Directory.Delete(Lane, true); return true; } catch (IOException) { if (i == 20) return false; Thread.Sleep(150); } catch (UnauthorizedAccessException) { if (i == 20) return false; Thread.Sleep(150); } }
        static string Plain { get { return Path.Combine(Parcel.Home, "..", "motor-ia"); } } internal static string Exe { get { return Path.Combine(Nvidia && (!Calm() || !Marked(Plain, Kit.Print)) ? Lane : Plain, Name); } }
        public static bool Here { get { return Marked(Plain, Kit.Print) || Nvidia; } }
        /// Brings the engine, checks it and unpacks it. null when it worked.
        public static string Fetch(Action<double> done, Func<bool> stop)
        {
            string home = Path.GetFullPath(Plain), zip = home + ".zip"; try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(home)); string bad = Gguf.Fetch(From + Kit.Name, zip, Kit.Bytes, Kit.Print, delegate(long n) { if (done != null) done((double)n / Kit.Bytes); }, stop); if (bad != null) return bad; return Unpack(zip, home, Kit.Print, false);
            }
            catch (WebException) { return Lang.T("Não consegui baixar o motor. Veja a internet e tente de novo."); } catch (InvalidDataException) { return Lang.T("O motor veio com defeito. Tente de novo."); } catch (IOException e) { return Lang.T("Não consegui gravar o motor: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar o motor na pasta do Box Box."); } finally { try { File.Delete(zip); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        internal static string Unpack(string zip, string home, string print) { return Unpack(zip, home, print, false); }
        /// part: only libraries, of a package that goes along with another one.
        internal static string Unpack(string zip, string home, string print, bool part) { return Unpack(zip, home, print, part, Name); }
        internal static string Unpack(string zip, string home, string print, bool part, string main)
        {
            string temp = home + "-novo"; if (Directory.Exists(temp)) Directory.Delete(temp, true); Directory.CreateDirectory(temp); long all = 0; bool found = false; using (ZipArchive z = ZipFile.OpenRead(zip)) foreach (ZipArchiveEntry e in z.Entries)
            {
                string n = Path.GetFileName(e.FullName.Replace('/', '\\')); if (n == "") continue; bool need = n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || n.Equals(main, StringComparison.OrdinalIgnoreCase) || n.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase); if (!need) continue; all += e.Length; if (all > 1500L << 20) { Directory.Delete(temp, true); return Lang.T("O motor tem algo fora do lugar. Apaguei sem usar."); } e.ExtractToFile(Path.Combine(temp, n), true); found |= n.Equals(main, StringComparison.OrdinalIgnoreCase); // only the server and what it needs; the other tools of the package stay out
            }
            if (!found && !part) { Directory.Delete(temp, true); return Lang.T("O motor veio sem o programa principal. Apaguei sem usar."); } if (Directory.Exists(home)) Directory.Delete(home, true); Directory.Move(temp, home); if (print != "") File.WriteAllText(Path.Combine(home, "pronto.txt"), print); return null;
        }
        public static bool Erase() { Stop(); string home = Plain; for (int i = 0; ; i++) try { if (Directory.Exists(home)) Directory.Delete(home, true); return true; } catch (IOException) { if (i == 20) return false; Thread.Sleep(150); } catch (UnauthorizedAccessException) { if (i == 20) return false; Thread.Sleep(150); } }

        // ---- the one that talks. The one that speaks is in Mouth
        internal static readonly Berth Own = new Berth(delegate { return Channel; });
        public static string Key { get { return Own.Key; } } public static string Address { get { return Own.Address + "v1/"; } } public static string Trouble { get { return Own.Trouble; } } public static string Model { get { return Own.Model; } }
        public static void Stop() { Own.Stop(); } public static void Touch() { Own.Touch(); }
        /// Is a game open? Asked to the program near the clock; without it, nobody knows and it is taken as no.
        internal static Func<bool> Playing = delegate { try { using (Link l = new Link("BoxBox", false)) { Stats s = l.Stats; return s != null && s.Game != null; } } catch (FileNotFoundException) { return false; } catch (UnauthorizedAccessException) { return false; } };
        /// Makes sure the model is loaded. Throws what went wrong. The first time takes as long as reading the file from the disk.
        internal static void Ready(string model) { if (!Thinker.Now.InGame && Playing()) throw new AiError(-7); Own.Ready(model, delegate { return Here && Gguf.Get(model) != null; }); Cool(); }
        /// The temperature of the card, as the program near the clock measured it. 0: nobody knows.
        internal static Func<double> Heat = delegate { try { using (Link l = new Link("BoxBox", false)) { Stats s = l.Stats; return s == null ? 0 : Scale(s.GpuTemp, s.Margin); } } catch (FileNotFoundException) { return 0; } catch (UnauthorizedAccessException) { return 0; } };
        /// In the scale of a card whose maker says 87 degrees: with one that takes less, or more, what counts is how much is left.
        internal static double Scale(double temp, double margin) { return temp > 0 && margin < Stats.NoMargin ? 87 - margin : temp; }
        internal const double Hot = 85, Fresh = 79; internal static int Breath = 250;
        /// One long task after another keeps the card of a laptop near the temperature where it turns itself off. It rests a few seconds between answers, and only when it is that hot.
        internal static int Cool() { if (Heat() < Hot) return 0; int n = 0; while (n < 40 && !Flight.Shut && Heat() >= Fresh) { Thread.Sleep(Breath); n++; } return n; }

        /// What the engine remembers of the conversation, in half the space. With it whole, Mage and its pictures passed what a 6 GB card has free, the engine gave the rest to the processor, and each step took more than twice as long. Only for the models where it was measured to help.
        internal static string Thin(string id) { return id != null && Native.Trained.Contains(id) ? " -ctk q8_0 -ctv q8_0" : ""; }
        internal static string Arguments(Gguf g, int port, int places = 1)
        {
            Func<string, string> q = delegate(string s) { return "\"" + s + "\""; }; Slab main = g.Files.Find(delegate(Slab p) { return !p.Eyes; }), eyes = g.Files.Find(delegate(Slab p) { return p.Eyes; }); return "-m " + q(g.At(main)) + (eyes == null ? "" : " --mmproj " + q(g.At(eyes)) + (Native.Trained.Contains(g.Id) ? " --image-min-tokens 1024" : "")) + " --host 127.0.0.1 --port " + port + " -c 16384" + (places > 1 ? Seats.Two : Seats.One) + (Calm() ? Off : Fit(Playing() || Loose) + Thin(g.Id)) + " --jinja --reasoning off --no-ui --offline" + (g.Boosted ? " --spec-type draft-mtp --spec-draft-model " + q(g.At(g.Boost)) + " --spec-draft-n-max 2" : "");
        }
        public static int Run(string folder, string model)
        {
            string lab = Environment.GetEnvironmentVariable("BOXBOX_TESTE_CANAL"); if (lab != null && lab.StartsWith("BoxBox.Teste.", StringComparison.Ordinal)) { Channel = lab; Gguf.Fake = Environment.GetEnvironmentVariable("BOXBOX_TESTE_MODELOS"); Mouth.Channel = lab + ".Voz"; string mouth = Environment.GetEnvironmentVariable("BOXBOX_TESTE_VOZ"); if (mouth != null) Parcel.Home = Mouth.Pack.where = mouth; } /* opened by a test, so that it never touches the one the user has open */ Thinker.Look(folder); if (model == Mouth.Id) return Mouth.Serve(folder); Gguf g = Gguf.Get(model); Func<int> open = delegate { int places = Seats.Pick(model); return Own.Run(model, g == null || !Here ? null : new Func<int, string>(delegate(int port) { return Arguments(g, port, places); }), delegate { return Thinker.Now.InGame; }, Lang.T("Esse modelo não está mais aqui. Baixe de novo em Ajustes, Voz e IA."), places); }; int end = open(); for (int i = 0; i < 2 && end == Berth.Again; i++) end = open(); /* once for the places, once for the margin */ return end;
        }
        internal static bool Tight(string log) { string l = log.ToLowerInvariant(); return l.Contains("out of memory") || l.Contains("outofdevicememory") || l.Contains("failed to allocate"); }
        internal static string Why(int code, string log)
        {
            string l = log.ToLowerInvariant(); if (code == unchecked((int)0xC0000135)) return Lang.T("Falta o Visual C++ da Microsoft neste computador. Ele é gratuito, no site da Microsoft."); if (Tight(log)) return Lang.T("Não coube na memória agora. Feche programas pesados ou escolha um modelo menor."); if (l.Contains("unknown model architecture")) return Lang.T("O motor ainda não conhece esse modelo. Escolha outro."); return Lang.T("O motor fechou sozinho (código ") + (code < 0 ? "0x" + code.ToString("X8") : code.ToString()) + Lang.T("). Tente outro modelo.");
        }
        /// For who talks to the engine without going through the line: its use is counted too.
        internal static void Measure(string model, string json) { Pace(model, json); object all; try { all = Ai.Js().DeserializeObject(json); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; } object t = Ai.Get(all, "timings"); long ms = 0; try { ms = (long)(Convert.ToDouble(Ai.Get(t, "prompt_ms")) + Convert.ToDouble(Ai.Get(t, "predicted_ms"))); } catch (InvalidCastException) { } catch (FormatException) { } Bill.Add(Motor.Id, model, Ai.Get(all, "usage"), ms); Relief.Straight(new Place(Motor.Id, model)); }
        /// How fast it really was, taken from the answer of the engine itself. Kept when it changed enough to matter.
        internal static void Pace(string model, string json) { object answer; try { answer = Ai.Js().DeserializeObject(json); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; } object v = Ai.Get(Ai.Get(answer, "timings"), "predicted_per_second"), n = Ai.Get(Ai.Get(answer, "timings"), "predicted_n"); if (v == null || n == null || Convert.ToDouble(n) < 12) return; double s = Convert.ToDouble(v); Gguf g = Gguf.Get(model); if (g == null || s <= 0 || s > 5000 || Math.Abs(g.Speed - s) < s * .15) return; g.Speed = Math.Round(s, 1); g.Keep(); }
    }
}
