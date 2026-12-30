using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace BoxBox
{
    /// A text message as the phone lists it.
    public sealed class Text_ { public string Handle, Name, Number, Text; public DateTime At; public bool Read; }

    /// The language phones speak over Bluetooth to hand over objects (OBEX): one question, one answer, over any two-way stream.
    sealed class Obex : IDisposable
    {
        internal sealed class Answer { internal int Code; internal byte[] Body = new byte[0]; internal string Name; }
        readonly Stream wire; uint id; bool known; int most = 1024; internal Obex(Stream s) { wire = s; }
        // ---- the pieces of a packet: each one says what it is, and how long when it is not fixed
        static void Put(List<byte> l, int head, byte[] b) { int n = b.Length + 3; l.Add((byte)head); l.Add((byte)(n >> 8)); l.Add((byte)n); l.AddRange(b); }
        static byte[] Wide(string s) { return s == "" ? new byte[0] : Encoding.BigEndianUnicode.GetBytes(s + "\0"); }
        void Id(List<byte> l) { if (known) l.AddRange(new byte[] { 0xCB, (byte)(id >> 24), (byte)(id >> 16), (byte)(id >> 8), (byte)id }); }
        byte[] Fill(int n) { byte[] b = new byte[n]; int at = 0; while (at < n) { int got = wire.Read(b, at, n - at); if (got <= 0) throw new IOException(Lang.T("O celular encerrou a conversa.")); at += got; } return b; }
        /// skip: how many bytes come before the pieces in this kind of answer.
        Answer Send(int code, List<byte> data, int skip)
        {
            int n = data.Count + 3; byte[] p = new byte[n]; p[0] = (byte)code; p[1] = (byte)(n >> 8); p[2] = (byte)n; data.CopyTo(p, 3); wire.Write(p, 0, n); wire.Flush(); byte[] h = Fill(3); int all = h[1] << 8 | h[2]; if (all < 3) throw new IOException(Lang.T("O celular respondeu algo que não entendi.")); byte[] b = Fill(all - 3); Answer a = new Answer { Code = h[0] & 0x7F }; if (skip == 4 && b.Length >= 4) most = Math.Max(255, Math.Min(8192, b[2] << 8 | b[3])); MemoryStream body = new MemoryStream(); int i = skip; while (i < b.Length)
            {
                int kind = b[i], size; if (kind >> 6 == 3) { if (i + 5 > b.Length) break; if (kind == 0xCB) { id = (uint)(b[i + 1] << 24 | b[i + 2] << 16 | b[i + 3] << 8 | b[i + 4]); known = true; } i += 5; continue; } if (kind >> 6 == 2) { i += 2; continue; } if (i + 3 > b.Length) break; size = b[i + 1] << 8 | b[i + 2]; if (size < 3 || i + size > b.Length) break; if (kind == 0x48 || kind == 0x49) body.Write(b, i + 3, size - 3); else if (kind == 0x01) a.Name = Encoding.BigEndianUnicode.GetString(b, i + 3, size - 3).TrimEnd('\0'); i += size;
            }
            a.Body = body.ToArray(); return a;
        }
        internal const int Fine = 0x20, More = 0x10;
        internal bool Connect(byte[] target) { List<byte> l = new List<byte> { 0x10, 0, 0x20, 0 }; Put(l, 0x46, target); return Send(0x80, l, 4).Code == Fine; }
        /// Into a folder; "" goes back to the first one.
        internal bool Path(string name) { List<byte> l = new List<byte> { 2, 0 }; Id(l); Put(l, 0x01, Wide(name)); return Send(0x85, l, 0).Code == Fine; }
        static byte[] Kind(string type) { return Encoding.ASCII.GetBytes(type + "\0"); }
        internal Answer Get(string type, string name, byte[] how)
        {
            List<byte> l = new List<byte>(); Id(l); Put(l, 0x42, Kind(type)); Put(l, 0x01, Wide(name)); if (how != null) Put(l, 0x4C, how); MemoryStream all = new MemoryStream(); while (true) { Answer a = Send(0x83, l, 0); all.Write(a.Body, 0, a.Body.Length); if (a.Code == More && all.Length < 4 << 20) { l = new List<byte>(); Id(l); continue; } a.Body = all.ToArray(); return a; }
        }
        internal Answer Give(string type, string name, byte[] how, byte[] body)
        {
            List<byte> l = new List<byte>(); Id(l); Put(l, 0x01, Wide(name)); Put(l, 0x42, Kind(type)); Put(l, 0x4C, how); int at = 0; while (true)
            {
                int room = Math.Max(16, most - 3 - l.Count - 3), n = Math.Min(room, body.Length - at); bool last = at + n == body.Length; byte[] part = new byte[n]; Buffer.BlockCopy(body, at, part, 0, n); Put(l, last ? 0x49 : 0x48, part); at += n; Answer a = Send(last ? 0x82 : 0x02, l, 0); if (last || a.Code != More) return a; l = new List<byte>(); Id(l);
            }
        }
        public void Dispose() { try { if (known) { List<byte> l = new List<byte>(); Id(l); Send(0x81, l, 0); } } catch (IOException) { } catch (ObjectDisposedException) { } wire.Dispose(); }
    }

    /// The text messages of the user's own phone, by the message profile of Bluetooth (MAP): the same one cars use. No app on the phone, no account, no key and no internet. The phone has to be paired in Windows and to allow access to its messages; nothing is ever sent without the person seeing to whom and what.
    static class Texts
    {
        internal const string Id = "sms"; static readonly byte[] Target = { 0xBB, 0x58, 0x2B, 0x40, 0x42, 0x0C, 0x11, 0xDB, 0xB0, 0xDE, 0x08, 0x00, 0x20, 0x0C, 0x9A, 0x66 }; static readonly Guid Service = new Guid("00001132-0000-1000-8000-00805f9b34fb");

        // ---- the phones Windows knows
        [StructLayout(LayoutKind.Sequential)] struct Search { public int Size, Authenticated, Remembered, Unknown, Connected, Inquiry; public byte Wait; public IntPtr Radio; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Device { public int Size; public ulong Address; public uint Class; public int Connected, Remembered, Authenticated; public long Seen0, Seen1, Used0, Used1; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name; }
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern IntPtr BluetoothFindFirstDevice(ref Search s, ref Device d); [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern bool BluetoothFindNextDevice(IntPtr h, ref Device d); [DllImport("bthprops.cpl")] static extern bool BluetoothFindDeviceClose(IntPtr h);
        /// Address and name of each phone already paired. It only reads the list of Windows; nothing is searched for in the air.
        internal static Func<List<KeyValuePair<string, string>>> Paired = delegate
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(); try { Search s = new Search(); s.Size = Marshal.SizeOf(typeof(Search)); s.Authenticated = 1; s.Remembered = 1; Device d = new Device(); d.Size = Marshal.SizeOf(typeof(Device)); IntPtr h = BluetoothFindFirstDevice(ref s, ref d); if (h == IntPtr.Zero) return l; do { if ((d.Class >> 8 & 31) == 2 && d.Authenticated != 0) l.Add(new KeyValuePair<string, string>(d.Address.ToString("X12"), Courier.Person(d.Name))); d.Size = Marshal.SizeOf(typeof(Device)); } while (BluetoothFindNextDevice(h, ref d)); BluetoothFindDeviceClose(h); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } return l;
        };
        /// The place of a service in a paired device. Windows asks the device itself on which channel it answers.
        sealed class Spot_ : EndPoint
        {
            readonly ulong to; internal Spot_(ulong a) { to = a; } public override AddressFamily AddressFamily { get { return (AddressFamily)32; } } public override EndPoint Create(SocketAddress a) { return this; }
            public override SocketAddress Serialize() { SocketAddress a = new SocketAddress((AddressFamily)32, 30); byte[] b = BitConverter.GetBytes(to), g = Service.ToByteArray(); for (int i = 0; i < 8; i++) a[2 + i] = b[i]; for (int i = 0; i < 16; i++) a[10 + i] = g[i]; for (int i = 26; i < 30; i++) a[i] = 0; return a; }
        }
        /// Replaced by the tests.
        internal static Func<string, Stream> Open = delegate(string address) { Socket s = new Socket((AddressFamily)32, SocketType.Stream, (ProtocolType)3); try { s.SendTimeout = s.ReceiveTimeout = 20000; s.Connect(new Spot_(ulong.Parse(address, System.Globalization.NumberStyles.HexNumber))); return new NetworkStream(s, true); } catch (SocketException) { s.Dispose(); throw; } }; internal static Action<int> Nap = Thread.Sleep;

        /// Talks to the phone chosen by the user. The answer is always a sentence for them, or what use gives back.
        static string Talk_(Func<Obex, string> use)
        {
            Phones x = Phones.Box.Now; if (string.IsNullOrEmpty(x.Cell)) return Lang.T("Falta escolher o celular. Pareie ele com este computador pelo Bluetooth e ligue SMS em Ajustes, Conexões."); try
            {
                using (Obex o = new Obex(Open(x.Cell))) { if (!o.Connect(Target)) return x.CellName + Lang.T(" não me deixou ler as mensagens. No celular, nos detalhes deste computador em Bluetooth, permita o acesso às mensagens."); if (!o.Path("") || !o.Path("telecom") || !o.Path("msg")) return Lang.T("Não achei as mensagens nesse celular."); return use(o); }
            }
            catch (SocketException) { return Lang.T("Não consegui falar com ") + x.CellName + Lang.T(". Veja se o Bluetooth dos dois está ligado, se ele está por perto e se o acesso às mensagens está permitido. O Vincular ao Celular, aberto, pode estar usando a mesma ligação."); }
            catch (IOException) { return Lang.T("A ligação com ") + x.CellName + Lang.T(" caiu no meio."); } catch (FormatException) { return Lang.T("Escolha o celular de novo, em Ajustes, Conexões."); }
        }
        internal static string Try() { return Talk_(delegate(Obex o) { List<Text_> l = List(o, "inbox", 1); return l == null ? Lang.T("O celular atendeu, mas não mostrou as mensagens.") : Lang.T("Tudo certo: o celular atendeu e mostrou as mensagens."); }); }
        /// null when the phone refused.
        static List<Text_> List(Obex o, string folder, int most) { Obex.Answer a = o.Get("x-bt/MAP-msg-listing", folder, new byte[] { 0x01, 2, (byte)(most >> 8), (byte)most, 0x13, 1, 255, 0x03, 1, 0x0C }); /* how many, how much of the text, and no e-mail nor pictures */ return a.Code != Obex.Fine ? null : Parse(Encoding.UTF8.GetString(a.Body)); }
        internal static List<Text_> Parse(string xml)
        {
            List<Text_> l = new List<Text_>(); XmlReaderSettings how = new XmlReaderSettings(); how.DtdProcessing = DtdProcessing.Ignore; how.XmlResolver = null; how.CheckCharacters = false; try
            {
                using (XmlReader r = XmlReader.Create(new StringReader(xml), how)) while (r.Read()) { if (r.NodeType != XmlNodeType.Element || r.LocalName != "msg") continue; bool sent = (r.GetAttribute("sent") ?? "") == "yes"; Text_ t = new Text_(); t.Handle = r.GetAttribute("handle"); t.Text = (r.GetAttribute("subject") ?? "").Trim(); t.Read = r.GetAttribute("read") == "yes"; string from = r.GetAttribute("sender_addressing"), to = r.GetAttribute("recipient_addressing"); t.Number = sent ? to : from; t.Name = Courier.Person(sent ? r.GetAttribute("recipient_name") : r.GetAttribute("sender_name")); if (string.IsNullOrEmpty(sent ? r.GetAttribute("recipient_name") : r.GetAttribute("sender_name"))) t.Name = t.Number ?? ""; string at = r.GetAttribute("datetime") ?? ""; DateTime d; t.At = at.Length >= 15 && DateTime.TryParseExact(at.Substring(0, 15), "yyyyMMdd'T'HHmmss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? d : DateTime.MinValue; l.Add(t); }
            }
            catch (XmlException) { } return l;
        }
        /// The envelope the profile asks for. Line breaks become spaces, because Android itself loses them here.
        internal static byte[] Envelope(string number, string text)
        {
            text = Regex.Replace(text.Trim(), @"\s*[\r\n]+\s*", " ").Replace("END:MSG", "/END:MSG"); string card = "BEGIN:VCARD\r\nVERSION:2.1\r\nN:\r\nTEL:" + number + "\r\nEND:VCARD\r\n"; return Encoding.UTF8.GetBytes("BEGIN:BMSG\r\nVERSION:1.0\r\nSTATUS:READ\r\nTYPE:SMS_GSM\r\nFOLDER:telecom/msg/outbox\r\nBEGIN:BENV\r\n" + card + "BEGIN:BBODY\r\nCHARSET:UTF-8\r\nLENGTH:" + (Encoding.UTF8.GetByteCount(text) + 22) + "\r\nBEGIN:MSG\r\n" + text + "\r\nEND:MSG\r\nEND:BBODY\r\nEND:BENV\r\nEND:BMSG\r\n");
        }

        // ---- to whom
        /// Only digits, with the plus sign when there is one; null when it is not a number.
        internal static string Number(string s) { s = (s ?? "").Trim(); if (!Regex.IsMatch(s, @"^\+?[\d\s().-]{3,22}$")) return null; string n = Regex.Replace(s, @"[^\d+]", ""); return n.TrimStart('+').Length < 3 || n.TrimStart('+').Length > 15 ? null : n; }
        static bool Same(string a, string b) { a = Regex.Replace(a ?? "", @"\D", ""); b = Regex.Replace(b ?? "", @"\D", ""); int n = Math.Min(8, Math.Min(a.Length, b.Length)); return n > 0 && (n < 8 ? a == b : a.Substring(a.Length - 8) == b.Substring(b.Length - 8)); }
        /// Who in the recent messages has this name: number and name, each number once.
        internal static List<KeyValuePair<string, string>> Who(string name, List<Text_> recent)
        {
            string w = " " + string.Join(" ", Talk.Words(name).ToArray()) + " "; List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(); if (w.Trim() == "") return l; foreach (Text_ t in recent) { string n = Number(t.Number); if (n == null || !(" " + string.Join(" ", Talk.Words(t.Name).ToArray()) + " ").Contains(w) || l.Exists(delegate(KeyValuePair<string, string> x) { return Same(x.Key, n); })) continue; l.Add(new KeyValuePair<string, string>(n, t.Name)); } return l;
        }

        // ---- what the user says
        static readonly Regex Asks = new Regex(@"^(?:me\s+)?(?:mand(?:a|e|ar)|envi(?:a|e|ar)|escrev(?:e|a|er)|send)\s+(?:um\s+|uma\s+|an?\s+)?(?:sms|torpedo|mensagem\s+de\s+texto|text(?:\s+message)?)\s+(?:para|pra|pro|ao|à|a|to)\s+(?:(?:o|a)\s+)?(?<rest>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline), Parts = new Regex(@"^(?<to>.{2,40}?)(?:\s*:\s*|\s*,\s*(?:(?:dizendo|falando|avisando|saying)(?:\s+que)?\s+)?|\s+(?:dizendo|falando|avisando|saying)(?:\s+que)?\s*:?\s+|\s+que\s+)(?<text>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline), Reads = new Regex(@"^(?:(?:me )?(?:le|leia|ler|mostra|mostre|quais|ver|ve|tem|tenho|chegou|chegaram|recebi|read|show|any)) (?:(?:me|os|as|o|a|meus|minhas|meu|minha|algum|alguma|ultimos|ultimas|ultimo|ultima|novos|novas|novo|nova|sao|my|the|last|new) )*(?:sms|torpedos?|mensage(?:m|ns) de texto|text messages?|texts)(?: (?:nov[oa]s?))?(?: (?:d[eoa]|from) (?<who>.+))?$");
        internal static bool Split(string text, out string to, out string say) { to = say = null; Match m = Asks.Match((text ?? "").Trim()); if (!m.Success) return false; Match p = Parts.Match(m.Groups["rest"].Value.Trim()); to = (p.Success ? p.Groups["to"].Value : m.Groups["rest"].Value).Trim(' ', '.', '"', '“', '”'); say = p.Success ? p.Groups["text"].Value.Trim(' ', '"', '“', '”') : null; return true; }
        /// a.Far: what is read here would go out through that channel, so the switch of the phones holds it too.
        internal static Reply Answer(string text, Diary d, Around a)
        {
            string to, say; if (Split(text, out to, out say))
            {
                if (a.Alone) return new Reply(Lang.T("SMS só sai com você aqui para confirmar.")); if (a.Far != null) return new Reply(Lang.T("Ler e mandar SMS a pedido de outro aparelho está desligado. É a mesma chave de mexer na tela, em Ajustes, Conexões.")); if (string.IsNullOrEmpty(Phones.Box.Now.Cell)) return new Reply(Lang.T("Para mandar SMS eu uso o seu celular, pelo Bluetooth. Pareie ele com este computador e ligue SMS em Ajustes, Conexões.")); if (string.IsNullOrEmpty(say)) return new Reply(Lang.T("O que eu escrevo para ") + to + Lang.T("? Diga tudo junto: manda um SMS para ") + to + Lang.T(": chego em dez minutos.")); if (say.Length > 1000) return new Reply(Lang.T("Isso é comprido demais para um SMS. Use até 1.000 letras."));
                string n = Number(to); if (n != null) { d.Wish = Order(n, n, say, a.Now); d.Dirty = true; return new Reply(Tell(n, n, say)); } string name = to; Reply r = new Reply(Lang.T("Procurando ") + name + Lang.T(" nas mensagens do celular…")); r.Later = delegate
                {
                    string ask = null; string bad = Talk_(delegate(Obex o)
                    {
                        List<Text_> all = List(o, "inbox", 200) ?? new List<Text_>(); all.AddRange(List(o, "sent", 200) ?? new List<Text_>()); List<KeyValuePair<string, string>> l = Who(name, all); if (l.Count == 0) return Lang.T("Não achei ") + name + Lang.T(" nas mensagens recentes do celular. Diga o número com DDD."); if (l.Count > 1) { string s = Lang.T("Achei mais de um número. Repita o pedido com o número certo:"); foreach (KeyValuePair<string, string> x in l) s += "\n• " + x.Value + ": " + x.Key; return s; }
                        a.Edit(delegate(Diary x) { x.Wish = Order(l[0].Key, l[0].Value, say, DateTime.Now); x.Dirty = true; }); ask = Tell(l[0].Key, l[0].Value, say); return null;
                    }); return ask ?? bad;
                }; return r;
            }
            Match m = Reads.Match(string.Join(" ", Talk.Words(text).ToArray())); if (!m.Success) return null; if (a.Alone) return null; if (a.Far != null) return new Reply(Lang.T("Ler e mandar SMS a pedido de outro aparelho está desligado. É a mesma chave de mexer na tela, em Ajustes, Conexões.")); if (string.IsNullOrEmpty(Phones.Box.Now.Cell)) return new Reply(Lang.T("Para ler SMS eu uso o seu celular, pelo Bluetooth. Pareie ele com este computador e ligue SMS em Ajustes, Conexões.")); string who = m.Groups["who"].Success ? m.Groups["who"].Value : null; DateTime now = a.Now; Reply q = new Reply(Lang.T("Olhando as mensagens do celular…")); q.Later = delegate { return Talk_(delegate(Obex o) { List<Text_> l = List(o, "inbox", who == null ? 5 : 200); return l == null ? Lang.T("O celular atendeu, mas não mostrou as mensagens.") : Say(l, who, now); }); }; return q;
        }
        internal static string Say(List<Text_> l, string who, DateTime now)
        {
            if (who != null) { string w = " " + string.Join(" ", Talk.Words(who).ToArray()) + " "; l = l.FindAll(delegate(Text_ t) { return (" " + string.Join(" ", Talk.Words(t.Name).ToArray()) + " ").Contains(w) || Same(t.Number, who); }); } if (l.Count == 0) return who == null ? Lang.T("Nenhum SMS no celular.") : Lang.T("Nenhum SMS recente de ") + who + "."; string s = Lang.T("Os últimos SMS:"); for (int i = 0; i < l.Count && i < 5; i++) s += "\n• " + l[i].Name + (l[i].At == DateTime.MinValue ? "" : ", " + Clock.When(l[i].At, now)) + (l[i].Read ? "" : Lang.T(", não lido")) + ": " + (l[i].Text == "" ? Lang.T("sem texto") : Hide(l[i].Text)); return Stranger.Mark(s);
        }
        /// Codes that open an account stay on the phone: what is said here goes into the conversation.
        internal static string Hide(string s) { return Regex.IsMatch(Talk.Plain(s), @"\b(?:codigos?|codes?|senhas?|tokens?|pin|verificacao|verificar|verification|verify|autenticacao|authentication|otp|2fa|passwords?|passcodes?|login|log in|sign in|acesso|acessar|confirmacao|confirmation|seguranca|security|chave|para entrar)\b") ? Regex.Replace(s, @"(?<![\d.,])(?:[A-Z]-)?\d(?:[ -]?\d){3,7}(?![\d.,]\d|\d)", "••••") : s; }
        internal static Wish Order(string number, string name, string text, DateTime now) { return new Wish { Plug = Id, Tool = "enviar", Data = Ai.Js().Serialize(Ai.Map("para", number, "nome", name, "texto", text)), Time = Store.Stamp(now), Ask = Tell(number, name, text) }; }
        static string Tell(string number, string name, string text) { return Lang.T("Este SMS sai do seu celular, ") + Phones.Box.Now.CellName + Lang.T(", e a operadora pode cobrar:\n• Para: ") + (name == number ? number : name + ", " + number) + Lang.T("\n• Texto: “") + text + Lang.T("”\nPara mandar, diga “pode fazer”."); }
        /// The person said yes to exactly that.
        internal static Reply Go(Wish w)
        {
            object o = null; try { o = Ai.Js().DeserializeObject(w.Data); } catch (ArgumentException) { } string to = Number(Ai.Get(o, "para") as string), text = Ai.Get(o, "texto") as string, name = Ai.Get(o, "nome") as string; if (to == null || string.IsNullOrEmpty(text)) return new Reply(Lang.T("Esse pedido veio incompleto. Peça de novo.")); Reply r = new Reply(Lang.T("Mandando…")); r.Later = delegate { return Send(to, name ?? to, text); }; return r;
        }
        static string Send(string to, string name, string text)
        {
            int stage = 0; /* 1: on its way; 2: the phone has it */ string end = Talk_(delegate(Obex o)
            {
                string had = Lang.T("O celular aceitou a mensagem para ") + name + Lang.T(", mas não disse se já saiu. Confira nele."); List<Text_> old = List(o, "sent", 20); /* the same text may have gone before: only a message that was not there proves this one */ stage = 1; Obex.Answer a = o.Give("x-bt/message", "outbox", new byte[] { 0x0B, 1, 0, 0x0C, 1, 1, 0x14, 1, 1 }, Envelope(to, text)); stage = 2; if (a.Code != Obex.Fine) return Lang.T("O celular recusou o envio, e nada foi mandado. Nem todo modelo deixa mandar por aqui.");
                if (old != null) try { for (int i = 0; i < 4; i++) { Nap(1500); List<Text_> l = List(o, "sent", 10); if (l != null && l.Exists(delegate(Text_ t) { return t.Handle != null && !old.Exists(delegate(Text_ x) { return x.Handle == t.Handle; }) && Same(t.Number, to) && Talk.Plain(text).StartsWith(Talk.Plain(t.Text.Length > 40 ? t.Text.Substring(0, 40) : t.Text)) && t.Text != ""; })) return Lang.T("SMS enviado para ") + name + "."; } } catch (IOException) { } return had;
            }); return stage == 1 ? end + Lang.T(" Não sei se o SMS saiu: confira no celular antes de mandar de novo.") : end;
        }
    }
}
