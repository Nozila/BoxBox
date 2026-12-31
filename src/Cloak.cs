using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace BoxBox
{
    /// What the person chose for the privacy cover. With nothing chosen it already works: the tyre watches, and the login of Windows opens it.
    public sealed class CloakSetup
    {
        public string Look { get; set; } // "guard": the tyre watches; "black": nothing at all
        public string Style { get; set; } // which of the drawings of the tyre; for whoever judges them, never shown as a choice
        public bool Clock { get; set; } public bool Doing { get; set; } public string Note { get; set; } // Doing: what is at work, without what is in it
        public int Key { get; set; } public int Idle { get; set; } // the shortcut; minutes without a touch until it covers by itself, 0 never
        public bool Pin { get; set; } public bool Hello { get; set; } public bool Passkey { get; set; } public bool Phone { get; set; } // the ways of opening it, besides the login of Windows, which is always there
        public bool Cam { get; set; } public string CamWhen { get; set; } public string CamFolder { get; set; } public int CamDays { get; set; } public bool CamTold { get; set; } public bool CamPhone { get; set; } // CamWhen: "wrong", "touch" or "on"; CamTold: the cover says that it takes pictures
        public int After { get; set; } public int AfterMinutes { get; set; } // 0 goes on, 1 screen off, 2 sleep, 3 hibernate, 4 shut down; 0 minutes: as soon as the work ends
        public LullSetup Lull { get; set; }
        public CloakSetup() { Look = "guard"; Clock = true; Hello = true; Note = ""; CamWhen = "wrong"; CamDays = 7; CamTold = true; CamFolder = ""; Lull = new LullSetup(); }
        public void Repair()
        {
            if (Look != "black") Look = "guard"; Note = (Note ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(); if (Note.Length > 60) Note = Note.Substring(0, 60); if (Idle < 0 || Idle > 240) Idle = 0; if (CamWhen != "touch" && CamWhen != "on") CamWhen = "wrong"; if (CamDays < 1 || CamDays > 90) CamDays = 7; if (CamFolder == null) CamFolder = ""; if (After < 0 || After > 4) After = 0; if (AfterMinutes < 0 || AfterMinutes > 720) AfterMinutes = 0; if (Lull == null) Lull = new LullSetup(); Lull.Repair();
        }
        internal string Album { get { return CamFolder != "" ? CamFolder : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Box Box", "Capa"); } }
    }

    /// What this computer has, asked from Windows; in the tests it is told.
    sealed class CloakFacts { public string Hello = "unknown", Passkey = "unknown"; public bool Pin, Phone, PasskeySet; }

    /// One way of opening the cover: the name, whether it can be used here, and why not.
    sealed class CloakWay { public string Id, Name, Why; public bool Here, On; }

    /// The rules of the cover. Nothing of the computer is in here, so that each one has a test and so that another system can use the same ones.
    static class Cloak
    {
        internal const int Mercy = 2, Longest = 300; // wrong tries until Windows itself is locked; the longest wait, in seconds
        /// Seconds of wait after this many wrong tries in a row.
        internal static int Wait(int wrong) { return wrong < 1 ? 0 : (int)Math.Min(Longest, 5 * Math.Pow(3, Math.Min(6, wrong - 1))); }
        internal static double Left(int wrong, DateTime last, DateTime now) { if (wrong < 1) return 0; double gone = (now - last).TotalSeconds; return gone < 0 ? Wait(wrong) : Math.Max(0, Wait(wrong) - gone); } // a clock turned back does not shorten it
        internal static bool Locks(int wrong) { return wrong >= Mercy; }
        /// Why this way is not here, in the words of the person. null: it is here.
        internal static string Missing(string id, CloakFacts f)
        {
            if (id == "pin") return f.Pin ? null : Lang.T("Crie a senha para usar.");
            if (id == "phone") return f.Phone ? null : Lang.T("Nenhum celular ligado. Ligue em Ajustes, Conexões.");
            if (id == "passkey") return f.Passkey == "old" ? Lang.T("Este Windows não usa chave de acesso pelo celular. Precisa do Windows 11 ou do 10 atualizado.") : f.Passkey == "radio" ? Lang.T("Precisa de Bluetooth ligado neste computador e no celular.") : f.PasskeySet ? null : Lang.T("Guarde a chave no celular para usar.");
            if (id == "hello") switch (f.Hello)
            {
                case "ready": return null; case "none": return Lang.T("Nenhum leitor de digital ou câmera do Windows Hello. Um leitor USB compatível com o Windows Hello serve."); case "setup": return Lang.T("O Windows Hello ainda não foi configurado. Crie o PIN, a digital ou o rosto no Windows."); case "policy": return Lang.T("O Windows Hello foi desligado por quem administra este computador."); case "busy": return Lang.T("O leitor está ocupado agora. Tento de novo quando você abrir."); case "old": return Lang.T("Precisa do Windows 11 para pedir a digital em cima da capa."); default: return Lang.T("Perguntando ao Windows…");
            }
            return null;
        }
        internal static readonly string[] Ids = { "pin", "hello", "passkey", "phone", "windows" };
        internal static string Name(string id) { return id == "pin" ? Lang.T("Senha da capa") : id == "hello" ? "Windows Hello" : id == "passkey" ? Lang.T("Chave no celular") : id == "phone" ? Lang.T("Celular ligado ao Box Box") : Lang.T("Login do Windows"); }
        internal static bool Chosen(CloakSetup c, string id) { return id == "pin" ? c.Pin : id == "hello" ? c.Hello : id == "passkey" ? c.Passkey : id == "phone" ? c.Phone : true; }
        /// All of them, in the order they are shown. The login of Windows is always there and always on: it is what opens the cover when everything else is broken.
        internal static List<CloakWay> Ways(CloakSetup c, CloakFacts f) { List<CloakWay> l = new List<CloakWay>(); foreach (string id in Ids) { string why = Missing(id, f); l.Add(new CloakWay { Id = id, Name = Name(id), Why = why, Here = why == null, On = why == null && Chosen(c, id) }); } return l; }

        /// "cobre a tela", "vou sair": 1 covers; "descobre a tela" is never obeyed by voice or by writing, because whoever is in front of the cover could say it. 0: it is about something else.
        internal static int Asked(string all)
        {
            string p = System.Text.RegularExpressions.Regex.Replace((all ?? "").Trim().TrimEnd('.', '!', '?', ' '), @"^(?:(?:box,? ?box|por favor|ei|oi|mano|cara|please|hey)[ ,]+)+|(?:[ ,]+(?:por favor|please|agora|now|ai))+$", "");
            if (System.Text.RegularExpressions.Regex.IsMatch(p, @"^(?:(?:eu )?(?:vou|to|estou) (?:sair|saindo)(?: (?:um pouco|rapidinho|daqui|da mesa|do pc|do computador))?|(?:ja )?volto (?:ja|logo)|ja volto|(?:cobr[ae]|cubra|tamp[ae]|escond[ae]) (?:a |as |minha |minhas )?telas?|(?:lig(?:a|ue)|ativ[ae]|abr[ae]|bota|coloca|poe) (?:a )?(?:capa|tela)(?: preta| de privacidade)|modo (?:de )?privacidade|capa de privacidade|cover (?:the |my )?screens?|(?:turn on|start) (?:the )?privacy cover|i[' ]?m (?:leaving|stepping away)|be right back|brb)$")) return 1;
            return System.Text.RegularExpressions.Regex.IsMatch(p, @"^(?:descobr[ae]|descubra|tir[ae]|deslig(?:a|ue)|fech[ae]|uncover|remove|turn off) (?:a |the |my )?(?:capa|telas?|privacy cover|screens?)(?: preta| de privacidade)?$") && p.IndexOf("deslig") < 0 ? 2 : 0;
        }
        internal static Reply Answer(string all, Config c)
        {
            int n = Asked(all); if (n == 0) return null; if (n == 2) { if (all.IndexOf("capa") < 0 && all.IndexOf("cover") < 0) return null; return new Reply(Lang.T("A capa só sai com uma das formas que você escolheu. Mexa no mouse e ela mostra quais.")) { Page = "cloak" }; }
            return new Reply(Lang.T("Cobrindo as telas. Para voltar, mexa no mouse.")) { Command = Order };
        }
        internal static Func<bool> Over = delegate { return false; }; internal static Action Press; /* given by the program near the clock, for the menu and for the phone */ internal const int Order = 50; // of the window and of the conversation to the program near the clock

        /// A sentence of what is at work, without what is in it.
        internal static string Working(bool agent, int tasks, bool download, bool measure) { List<string> l = new List<string>(); if (agent) l.Add(Lang.T("Agente trabalhando")); if (tasks > 0) l.Add(tasks == 1 ? Lang.T("1 tarefa em andamento") : tasks + Lang.T(" tarefas em andamento")); if (download) l.Add(Lang.T("Baixando um jogo")); if (measure) l.Add(Lang.T("Medindo a placa")); return string.Join(", ", l.ToArray()); }
        /// The drawing is never long in the same place: a screen that glows by itself would keep the mark of it. -1 to 1 in each direction, another place each minute.
        internal static void Drift(long minute, out double x, out double y) { double a = minute * 2.399963, r = Math.Sqrt((minute % 13 + .5) / 13); x = Math.Cos(a) * r; y = Math.Sin(a) * r; }
    }

    /// Whether Windows is locked, asked to Windows itself. The notice of it is lost when it was already locked before the cover came, or when the computer sleeps in between, and a cover that waits for it holds the hands of the person for nothing.
    static class Bolted
    {
        [DllImport("wtsapi32", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformation(IntPtr server, int session, int what, out IntPtr data, out int n); [DllImport("wtsapi32")] static extern void WTSFreeMemory(IntPtr p);
        /// null: Windows did not say.
        internal static bool? Shut { get { IntPtr p = IntPtr.Zero; int n; try { if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 25, out p, out n) || n < 20 || Marshal.ReadInt32(p) != 1) return null; int f = Marshal.ReadInt32(p, 16); return f == 0 ? true : f == 1 ? (bool?)false : null; } catch (DllNotFoundException) { return null; } catch (EntryPointNotFoundException) { return null; } finally { if (p != IntPtr.Zero) WTSFreeMemory(p); } } }
    }

    /// What the cover does when something happens. It has no window and no clock of its own: both are told, and what it answers is done by whoever has them.
    sealed class Warden
    {
        internal enum Do { Nothing, Open, Lock }
        readonly CloakSetup setup; public int Wrong, Touches, Photos; public DateTime Last; public string Why = ""; public bool Locked, Asking; DateTime lockedAt, touched, asked; bool shotOn; int tries;
        internal Warden(CloakSetup c, int wrong, DateTime last) { setup = c; Wrong = wrong; Last = last; }
        /// A hand on the mouse or on the keyboard. Movements close to each other are one touch. True when it is a new one.
        internal bool Touch(DateTime now) { bool fresh = (now - touched).TotalSeconds > 8 || now < touched; touched = now; if (fresh) Touches++; return fresh; }
        internal double Left(DateTime now) { return Cloak.Left(Wrong, Last, now); }
        /// The answer of the password. While it waits nothing is tried, not even the right one: the answer would tell which one it is.
        internal Do Try(bool right, DateTime now) { if (Locked || Left(now) > 0) return Do.Nothing; if (right) { Wrong = 0; Why = "pin"; return Do.Open; } Wrong++; Last = now; if (!Cloak.Locks(Wrong)) return Do.Nothing; return Lock("wrong", now); }
        /// The answer of Windows Hello, of the key in the phone or of the phone. Giving up is not a wrong try: Windows counts its own.
        internal Do Proved(string by, bool ok, DateTime now) { Asking = false; if (Locked && by != "windows") return Do.Nothing; if (!ok) return Do.Nothing; Wrong = 0; Why = by; return Do.Open; }
        internal Do Lock(string why, DateTime now) { if (Locked && (now - asked).TotalSeconds < 3 && now >= asked) return Do.Nothing; Locked = true; if (tries++ == 0) lockedAt = now; asked = now; Why = why; return Do.Lock; }
        /// Windows says that this session was opened again: whoever did it knows the password of the account, or had nothing to know.
        internal Do Session(bool open, DateTime now) { if (!open) { Locked = true; asked = now; tries = 0; return Do.Nothing; } Locked = false; tries = 0; Wrong = 0; Why = "windows"; return Do.Open; }
        bool seen; double openFor; DateTime last_;
        /// What Windows says now, each second. Seen locked and then open is the same as the notice of it. Asked to lock and still open after some seconds, the cover goes back to answering: it stays there, and every way out works again.
        internal Do Truth(bool? shut, DateTime now)
        {
            double passed = Math.Max(0, Math.Min(2, (now - last_).TotalSeconds)); last_ = now; if (shut == null) return Do.Nothing; if (shut.Value) { seen = true; openFor = 0; if (!Locked) { Locked = true; asked = now; } tries = 0; return Do.Nothing; }
            if (seen) { seen = false; return Session(true, now); } if (!Locked) { openFor = 0; return Do.Nothing; } openFor += passed; if (openFor < 6) return Do.Nothing; Locked = false; openFor = 0; tries = 0; rest = now.AddSeconds(60); return Do.Nothing;
        }
        DateTime rest; /* a lock that Windows refused is not asked again before this */
        /// The lock was asked and never came: it is asked again, and after some tries the person is told, still covered.
        internal bool Stuck(DateTime now) { return Locked && tries > 3 && (now - lockedAt).TotalSeconds > 9; }
        /// dead: seconds without a sign of the program near the clock; hookGone: the keyboard is no longer held; outside: a hand reached the screen by a way that cannot be held; above: a program with more permission is in front; game: one was opened.
        internal Do Look(double dead, bool hookGone, bool outside, bool above, bool game, DateTime now)
        {
            if (Locked) return Stuckless(now) ? Do.Nothing : Lock(Why, now); if (game) return Lock("game", now); if (hookGone) return Lock("hook", now); if (outside) return Lock("outside", now); if (above) return Lock("above", now); if (dead > 10 && now >= rest) return Lock("host", now); return Do.Nothing;
        }
        bool Stuckless(DateTime now) { return tries == 0 || (now - asked).TotalSeconds < 3 && now >= asked; }
        /// Whether a picture is taken now. "touch" and "wrong" are the moments; "on" is once, when the cover comes.
        internal bool Shoots(string moment, bool camera) { if (!setup.Cam || !camera || setup.CamWhen != moment || Photos >= 40) return false; if (moment == "on") { if (shotOn) return false; shotOn = true; } Photos++; return true; }
    }

    /// The password of the cover. It is never written anywhere: only what comes out of it, with salt, in a file that only this account of Windows opens.
    sealed class CloakSafe { public string Salt { get; set; } public string Hash { get; set; } public int Rounds { get; set; } public int Wrong { get; set; } public string WrongAt { get; set; } public string KeyId { get; set; } public string KeyX { get; set; } public string KeyY { get; set; } public string Made { get; set; } }
    static class CloakPin
    {
        internal const int Least = 4, Most = 64, Rounds = 200000; static readonly Vault<CloakSafe> vault = new Vault<CloakSafe>("capa.dat", "BoxBox.Capa.Senha");
        internal static void Use(string folder) { vault.Look(folder); }
        internal static bool Has { get { return !string.IsNullOrEmpty(vault.Now.Hash); } } internal static CloakSafe Now { get { return vault.Now; } }
        static byte[] Mix(string pin, byte[] salt, int rounds) { using (Rfc2898DeriveBytes d = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(pin.Normalize(NormalizationForm.FormC)), salt, rounds)) return d.GetBytes(32); }
        /// Why it does not serve. null: it serves.
        internal static string Weak(string pin) { if (pin == null || pin.Length < Least) return Lang.T("Use pelo menos 4 caracteres."); if (pin.Length > Most) return Lang.T("Use no máximo 64 caracteres."); bool same = true, row = true; for (int i = 1; i < pin.Length; i++) { same &= pin[i] == pin[0]; row &= pin[i] == pin[i - 1] + 1; } return same || row ? Lang.T("Fácil demais de adivinhar. Misture os números.") : null; }
        internal static bool Set(string pin) { if (Weak(pin) != null) return false; byte[] salt = new byte[16]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(salt); string s = Convert.ToBase64String(salt), h = Convert.ToBase64String(Mix(pin, salt, Rounds)); return vault.Edit(delegate(CloakSafe x) { x.Salt = s; x.Hash = h; x.Rounds = Rounds; x.Wrong = 0; x.WrongAt = null; }); }
        internal static bool Drop() { return vault.Edit(delegate(CloakSafe x) { x.Salt = x.Hash = x.WrongAt = null; x.Wrong = 0; }); }
        /// Compares all of it whatever is different, so that the time it takes tells nothing.
        internal static bool Right(string pin) { CloakSafe x = vault.Now; if (string.IsNullOrEmpty(x.Hash) || string.IsNullOrEmpty(x.Salt) || string.IsNullOrEmpty(pin) || pin.Length > Most) return false; try { byte[] a = Convert.FromBase64String(x.Hash), b = Mix(pin, Convert.FromBase64String(x.Salt), Math.Max(1000, x.Rounds)); int d = a.Length ^ b.Length; for (int i = 0; i < Math.Min(a.Length, b.Length); i++) d |= a[i] ^ b[i]; return d == 0; } catch (FormatException) { return false; } catch (ArgumentException) { return false; } }
        /// The wrong tries are kept on the disk: closing the program does not give a new chance.
        internal static void Count(int wrong, DateTime at) { vault.Edit(delegate(CloakSafe x) { x.Wrong = wrong; x.WrongAt = wrong == 0 ? null : Store.Stamp(at); }); }
        internal static void Keep(string id, string kx, string ky) { vault.Edit(delegate(CloakSafe x) { x.KeyId = id; x.KeyX = kx; x.KeyY = ky; }); }
    }

    /// What the cover and the program near the clock tell each other: numbers and one short text in shared memory. Neither can hold the other.
    sealed class CloakBoard : IDisposable
    {
        internal const string Name = "BoxBox.Capa"; internal static string Channel = Name; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor v;
        internal const int Up = 1, Gone = 2, Failed = 3; internal const int Nothing = 0, OpenNow = 1, LockNow = 2, Leave = 3, Dim = 4;
        internal CloakBoard() { map = MemoryMappedFile.CreateOrOpen(Channel, 4096); v = map.CreateViewAccessor(); }
        internal int this[int at] { get { return v.ReadInt32(at * 4); } set { v.Write(at * 4, value); } }
        internal int Cover { get { return this[0]; } set { this[0] = value; } } internal int State { get { return this[1]; } set { this[1] = value; } } internal int Order { get { return this[2]; } set { this[2] = value; } }
        internal int HostBeat { get { return this[3]; } set { this[3] = value; } } internal int Beat { get { return this[4]; } set { this[4] = value; } } internal int HookBeat { get { return this[5]; } set { this[5] = value; } }
        internal bool Game { get { return this[6] != 0; } set { this[6] = value ? 1 : 0; } } internal int Touches { get { return this[7]; } set { this[7] = value; } } internal int Wrong { get { return this[8]; } set { this[8] = value; } } internal int Photos { get { return this[9]; } set { this[9] = value; } }
        /// Seconds until the computer rests or goes off, -1 when nothing is coming; what is coming; and the person's no to it.
        internal int Count { get { return this[10]; } set { this[10] = value; } } internal int Coming { get { return this[11]; } set { this[11] = value; } } internal bool Refused { get { return this[12] != 0; } set { this[12] = value ? 1 : 0; } }
        internal bool Session { get { return this[13] != 0; } set { this[13] = value ? 1 : 0; } } /* Windows opened this session again */ internal int How { get { return this[14]; } set { this[14] = value; } } internal int Handed { get { return this[15]; } set { this[15] = value; } } /* when a hand last touched it */ internal bool Lulls { get { return this[16] != 0; } set { this[16] = value ? 1 : 0; } }
        internal string Text { get { byte[] b = new byte[Math.Max(0, Math.Min(900, v.ReadInt32(1024)))]; v.ReadArray(1028, b, 0, b.Length); return Encoding.UTF8.GetString(b); } set { byte[] b = Encoding.UTF8.GetBytes(value ?? ""); if (b.Length > 900) Array.Resize(ref b, 900); v.Write(1024, b.Length); v.WriteArray(1028, b, 0, b.Length); } }
        /// Seconds since a sign of life.
        /// A cover that is up and alive is watched again however long this program was away: alone it holds the mouse and the keyboard with nobody to end it if it stops.
        internal static bool Mine(int state, bool alive) { return state == Up && alive; }
        internal static double Since(int beat) { return unchecked(Environment.TickCount - beat) / 1000.0; }
        internal void Clean() { for (int i = 0; i < 20; i++) this[i] = 0; Count = How = -1; Text = ""; HostBeat = Environment.TickCount; }
        public void Dispose() { v.Dispose(); map.Dispose(); }
    }

    /// What the program near the clock does with a cover that should be there.
    static class CloakWatch
    {
        internal const double Slow = 8, Born = 12; // seconds without a sign until it counts as stuck; how long it may take to come
        internal enum Do { Nothing, Lock, Summary }
        /// alive: the process is there; state: what it last said; quiet: seconds without a sign of its window or of its hold on the keyboard; age: since it was asked for.
        internal static Do Look(bool alive, int state, double quiet, double age) { if (state == CloakBoard.Gone) return Do.Summary; if (!alive) return Do.Lock; if (state == CloakBoard.Up) return quiet > Slow ? Do.Lock : Do.Nothing; return age > Born ? Do.Lock : Do.Nothing; }
    }

    /// What was asked to happen behind the cover: it waits for the work, warns for a minute and only then does it.
    sealed class CloakAfter
    {
        internal const int Warn = 60; public int Left = -1; double counting = -1; bool refused, done; public string Waits;
        /// since: seconds since the cover came. working: what is at work, null for nothing. True once, when it is time.
        internal bool Tick(CloakSetup c, double since, string working, bool no, double passed)
        {
            if (c.After == 0 || done) { Left = -1; return false; } if (no) { refused = true; counting = -1; Left = -1; } if (refused) return false; /* said no: not again in this cover */ if (since < Math.Max(c.AfterMinutes * 60, 20)) { Waits = null; Left = -1; return false; }
            Waits = working; if (working != null) { counting = -1; Left = -1; return false; } if (c.After == 1) { done = true; return true; } if (counting < 0) counting = Warn; else counting -= passed; Left = Math.Max(0, (int)Math.Ceiling(counting)); if (counting > 0) return false; done = true; Left = -1; return true;
        }
        internal static string Name(int what) { return what == 1 ? Lang.T("Apagar a tela") : what == 2 ? Lang.T("Suspender") : what == 3 ? Lang.T("Hibernar") : what == 4 ? Lang.T("Desligar") : Lang.T("Continuar tudo"); }
        internal static string Coming(int what, int left) { string f = what == 2 ? Lang.T("Vou suspender o computador em {0} s") : what == 3 ? Lang.T("Vou hibernar o computador em {0} s") : Lang.T("Vou desligar o computador em {0} s"); return string.Format(f, left); }
    }

    /// What happened while it was covered, told once on the way back and kept for the page.
    sealed class CloakReturn
    {
        public string From { get; set; } public string To { get; set; } public int Touches { get; set; } public int Wrong { get; set; } public List<string> Photos { get; set; } public List<string> Did { get; set; } public List<string> Told { get; set; } public string How { get; set; }
        public CloakReturn() { Photos = new List<string>(); Did = new List<string>(); Told = new List<string>(); }
        internal const string File_ = "capa-volta.json";
        internal static CloakReturn Load(string folder) { try { string f = Path.Combine(folder, File_); return File.Exists(f) ? Store.Js().Deserialize<CloakReturn>(Crypt.Text(f)) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        internal bool Save(string folder) { return Store.Write(Path.Combine(folder, File_), Store.Js().Serialize(this)); }
        /// The one line of the notice.
        internal string Say() { List<string> l = new List<string>(); l.Add(Touches == 0 ? Lang.T("Ninguém mexeu") : Touches == 1 ? Lang.T("Mexeram 1 vez") : string.Format(Lang.T("Mexeram {0} vezes"), Touches)); if (Wrong > 0) l.Add(Wrong == 1 ? Lang.T("1 senha errada") : Wrong + Lang.T(" senhas erradas")); if (Photos.Count > 0) l.Add(Photos.Count == 1 ? Lang.T("1 foto guardada") : Photos.Count + Lang.T(" fotos guardadas")); if (Did.Count > 0) l.Add(Did.Count == 1 ? Lang.T("1 tarefa terminada") : Did.Count + Lang.T(" tarefas terminadas")); if (Told.Count > 0) l.Add(Told.Count == 1 ? Lang.T("1 aviso") : Told.Count + Lang.T(" avisos")); return Lang.T("Enquanto você esteve fora: ") + Talk.Lower(string.Join(", ", l.ToArray())) + "."; }
    }
}
