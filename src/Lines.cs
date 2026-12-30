using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// What the user has to bring from each service. Need: where it is kept (home, extra, bot or token), what to call it and an example; the ones that end in * are secrets.
    sealed class Way
    {
        public string Id, Title, About, Site, Open, First, Hello; public string[][] Need; public bool Talks = true;
        internal static readonly Way[] More = {
            new Way { Id = "slack", Title = "Slack", About = Lang.T("Mensagem direta com um app só seu, em um espaço onde você possa instalar apps."), Open = Lang.T("Criar o app"), First = Lang.T("Crie o app no Slack. Já vai preenchido: escolha o espaço, confirme e toque em Install to Workspace."), Need = new string[][] { new string[] { "token*", Lang.T("Em OAuth & Permissions, copie o Bot User OAuth Token."), "xoxb-…" }, new string[] { "extra*", Lang.T("Em Basic Information, App-Level Tokens, gere uma chave com connections:write."), "xapp-…" } }, Hello = Lang.T("No Slack, abra o app Box Box, em Apps, e mande este código em Mensagens.") },
            new Way { Id = "teams", Title = "Microsoft Teams", About = Lang.T("Para conta do trabalho ou da escola, com permissão para instalar apps. Usa a rede do Box Box."), Site = "https://portal.azure.com/#create/Microsoft.AzureBot", Open = Lang.T("Abrir o Azure"), First = Lang.T("Crie um Azure Bot de um só locatário, no plano gratuito, e ligue o canal Microsoft Teams."), Need = new string[][] { new string[] { "bot", Lang.T("Em Configuration, copie o Microsoft App ID."), "00000000-0000-…" }, new string[] { "extra", Lang.T("Ali perto está o App Tenant ID."), "00000000-0000-…" }, new string[] { "token*", Lang.T("Em Manage Password, crie um segredo e copie o valor."), Lang.T("O valor do segredo") } } },
            new Way { Id = "matrix", Title = "Matrix", About = Lang.T("Pelo Element ou outro app, com uma conta só para o Box Box. Em sala sem criptografia."), Site = "https://app.element.io/#/register", Open = Lang.T("Abrir o Element"), First = Lang.T("Crie uma conta para o Box Box. No Element, a chave dela fica em Configurações, Ajuda, Avançado."), Need = new string[][] { new string[] { "home", Lang.T("O endereço do servidor."), "https://matrix.org" }, new string[] { "token*", Lang.T("A chave de acesso da conta do Box Box, nunca da sua."), "syt_…" } }, Hello = Lang.T("Da sua conta, crie uma sala com a criptografia desligada, convide a conta do Box Box e mande este código.") },
            new Way { Id = "mattermost", Title = "Mattermost", About = Lang.T("Mensagem direta com um bot no servidor da sua equipe."), Site = "https://developers.mattermost.com/integrate/reference/bot-accounts/", Open = Lang.T("Ver como"), First = Lang.T("No Mattermost, em Integrações, Contas de bot, crie um bot. Um administrador precisa permitir."), Need = new string[][] { new string[] { "home", Lang.T("O endereço do servidor."), "https://chat.suaequipe.com" }, new string[] { "token*", Lang.T("A chave que apareceu ao criar o bot."), Lang.T("A chave do bot") } }, Hello = Lang.T("No Mattermost, abra uma mensagem direta com o bot e mande este código.") },
            new Way { Id = "zulip", Title = "Zulip", About = Lang.T("Mensagem direta com um bot só seu."), Site = "https://zulip.com/help/add-a-bot-or-integration", Open = Lang.T("Ver como"), First = Lang.T("No Zulip, em Configurações pessoais, Bots, crie um bot do tipo genérico."), Need = new string[][] { new string[] { "home", Lang.T("O endereço da organização."), "https://suaequipe.zulipchat.com" }, new string[] { "extra", Lang.T("O e-mail do bot."), Lang.T("box-bot@suaequipe.zulipchat.com") }, new string[] { "token*", Lang.T("A chave de API do bot."), Lang.T("A chave do bot") } }, Hello = Lang.T("No Zulip, mande este código em mensagem direta para o bot.") },
            new Way { Id = "signal", Title = "Signal", About = Lang.T("Na sua conversa Recado para mim, por um programa livre que você instala. Não oficial."), Site = Signal_.Site, Open = Lang.T("Abrir o signal-cli"), First = Lang.T("O Signal não tem entrada para outros programas. Baixe o signal-cli, que pede o Java 25, e abra o zip em uma pasta sua. Ele guarda a chave da ligação na pasta dele, sem cifra: quem tiver acesso a este computador pode ler."), Need = new string[][] { new string[] { "home", Lang.T("Onde está o signal-cli.bat, na pasta bin."), @"C:\signal-cli\bin\signal-cli.bat" }, new string[] { "extra", Lang.T("O número da sua conta do Signal."), "+55 11 91234-5678" } } },
            new Way { Id = "mail", Title = Lang.T("E-mail"), About = Lang.T("Só avisos, da sua conta para ela mesma."), Site = "https://myaccount.google.com/apppasswords", Open = Lang.T("Senha de app do Gmail"), Talks = false, First = Lang.T("Crie uma senha de app na sua conta de e-mail. Nunca use a senha de verdade."), Need = new string[][] { new string[] { "extra", Lang.T("O seu e-mail."), Lang.T("voce@gmail.com") }, new string[] { "home", Lang.T("O servidor de envio."), "smtp.gmail.com:587" }, new string[] { "token*", Lang.T("A senha de app."), "xxxx xxxx xxxx xxxx" } } } };
        internal static Way Get(string id) { return Array.Find(More, delegate(Way w) { return w.Id == id; }); }
        /// A page of Slack that opens with the whole form of the app filled in.
        internal static string SlackApp { get { return "https://api.slack.com/apps?new_app=1&manifest_json=" + Uri.EscapeDataString(Ai.Js().Serialize(Ai.Map("display_information", Ai.Map("name", "Box Box"), "features", Ai.Map("bot_user", Ai.Map("display_name", "Box Box", "always_online", false), "app_home", Ai.Map("messages_tab_enabled", true, "messages_tab_read_only_enabled", false)), "oauth_config", Ai.Map("scopes", Ai.Map("bot", new object[] { "chat:write", "im:history", "files:read", "files:write" })), "settings", Ai.Map("socket_mode_enabled", true, "interactivity", Ai.Map("is_enabled", true), "event_subscriptions", Ai.Map("bot_events", new object[] { "message.im" }))))); } }
    }

    /// Services that keep a line open and talk through it.
    abstract class Wired : Courier
    {
        protected Wired(Phone p, Mail m) : base(p, m) { }
        /// got: receives each message and a way to answer; false ends the line without it being an error.
        protected void Talk_(string url, Action<Action<object>> begin, Func<object, Action<object>, bool> got)
        {
            object turn = new object(); using (ClientWebSocket w = new ClientWebSocket()) using (CancellationTokenSource stop = new CancellationTokenSource())
            {
                w.Options.KeepAliveInterval = TimeSpan.FromSeconds(30); Action<object> send = delegate(object o) { byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(o)); lock (turn) w.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, stop.Token).Wait(); }; RegisteredWaitHandle over = ThreadPool.RegisterWaitForSingleObject(Off, delegate { try { stop.Cancel(); } catch (ObjectDisposedException) { } }, null, -1, true); Cut_ = delegate { try { stop.Cancel(); } catch (ObjectDisposedException) { } catch (AggregateException) { } }; try
                {
                    if (!w.ConnectAsync(new Uri(url), stop.Token).Wait(20000)) throw new PhoneError(0, "O " + P.Name + Lang.T(" não respondeu. Continuo tentando."), 0, false); if (begin != null) begin(send); byte[] buffer = new byte[16384]; MemoryStream all = new MemoryStream(); while (!Over)
                    {
                        WebSocketReceiveResult r = w.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token).Result; if (r.MessageType == WebSocketMessageType.Close) return; all.Write(buffer, 0, r.Count); if (all.Length > 8000000) return; if (!r.EndOfMessage) continue; object m = null; try { m = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(all.ToArray())); } catch (ArgumentException) { } all.SetLength(0); if (m != null && !got(m, send)) return;
                    }
                }
                catch (AggregateException) { Fell(); } catch (WebSocketException) { Fell(); } catch (InvalidOperationException) { Fell(); }
                finally { Cut_ = null; over.Unregister(null); w.Abort(); }
            }
        }
        void Fell() { if (!Over) throw new PhoneError(0, Lang.T("A conexão com o ") + P.Name + Lang.T(" caiu. Continuo tentando."), 0, false); }
    }

    sealed class Slack_ : Wired
    {
        internal static string Home = "https://slack.com/api"; readonly Queue<string> seen = new Queue<string>(); public Slack_(Phone p, Mail m) : base(p, m) { }
        /// Slack says no inside an answer that looks like a yes.
        object Do(string what, object body, string key) { object r = Rest("POST", Home + "/" + what, "Bearer " + key, body, 20000, false); if (Ai.Yes(r, "ok")) return r; string e = Ai.Get(r, "error") as string ?? ""; if (e == "ratelimited") throw new PhoneError(429, Lang.T("O Slack pediu para ir mais devagar."), 30, false); bool key_ = Regex.IsMatch(e, "auth|token|account_inactive"); throw new PhoneError(400, key_ ? key == P.Extra ? Lang.T("O Slack não aceitou a chave que começa com xapp.") : Lang.T("O Slack não aceitou a chave que começa com xoxb.") : e == "missing_scope" ? Lang.T("Falta uma permissão no app do Slack. Crie o app de novo pelo botão.") : Lang.T("O Slack recusou: ") + e + ".", 0, key_ || e == "missing_scope"); }
        public override void Check() { if (!(P.Token ?? "").StartsWith("xoxb-") || !(P.Extra ?? "").StartsWith("xapp-")) throw new PhoneError(0, Lang.T("A primeira chave começa com xoxb e a segunda com xapp."), 0, true); object me = Do("auth.test", null, P.Token); P.Bot = Ai.Get(me, "user") as string; P.BotId = Ai.Get(me, "user_id") as string; Do("apps.connections.open", null, P.Extra); }
        protected override void Run()
        {
            string url = Ai.Get(Do("apps.connections.open", null, P.Extra), "url") as string; if (url == null || !url.StartsWith("wss://") && !new Uri(url).IsLoopback) throw new PhoneError(0, Lang.T("O Slack não disse onde conversar."), 0, false); bool end = false; Talk_(url, null, delegate(object m, Action<object> send)
            {
                string id = Ai.Get(m, "envelope_id") as string, kind = Ai.Get(m, "type") as string; if (id != null) send(Ai.Map("envelope_id", id)); if (kind == "hello") M.Note(P, null); if (kind == "disconnect") { end = Ai.Get(m, "reason") as string == "link_disabled"; return false; }
                object p = Ai.Get(m, "payload"); if (kind == "interactive") Press(p, id); if (kind == "events_api") { string e = Ai.Get(p, "event_id") as string ?? id; if (!seen.Contains(e)) { seen.Enqueue(e); if (seen.Count > 200) seen.Dequeue(); Take(Ai.Get(p, "event"), e); } } return true;
            }); if (end && !Over) throw new PhoneError(0, Lang.T("O Socket Mode está desligado no app do Slack. Ligue e tente de novo."), 0, true);
        }
        internal static string Plain(string s) { return WebUtility.HtmlDecode(Regex.Replace(s ?? "", @"<(?:mailto:)?([^>|]+)(?:\|[^>]*)?>", "$1")); } static string Safe(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"); }
        void Take(object e, string n)
        {
            string kind = Ai.Get(e, "subtype") as string, from = Ai.Get(e, "user") as string, to = Ai.Get(e, "channel") as string, text = Plain(Ai.Get(e, "text") as string); if (Ai.Get(e, "type") as string != "message" || Ai.Get(e, "channel_type") as string != "im" || kind != null && kind != "file_share" || Ai.Get(e, "bot_id") != null || from == null || from == P.BotId) return; if (!P.Paired) { Pair(text, to, from, null); return; } if (from != P.User || to != P.To) return;
            double sec; DateTime at = double.TryParse(Ai.Get(e, "ts") as string, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sec) ? Since(sec * 1000) : DateTime.Now; foreach (object f in Ai.List(Ai.Get(e, "files"))) { string get = Ai.Get(f, "url_private_download") as string; if (get == null || !get.StartsWith("https://files.slack.com/")) continue; File_(Ai.Get(f, "name") as string, Ai.Get(f, "mimetype") as string, Ai.Get(f, "size"), get, "Bearer " + P.Token, text, at, n); return; } if (string.IsNullOrWhiteSpace(text) && Ai.List(Ai.Get(e, "attachments")).Length > 0) { Say(new Slip { Text = Passed }); return; } /* shared from another conversation, with nothing of the owner */ M.Got(this, text, at, false, null, n);
        }
        void Press(object p, string n) { if (Ai.Get(p, "type") as string != "block_actions" || !P.Paired || Ai.Get(Ai.Get(p, "user"), "id") as string != P.User) return; object[] a = Ai.List(Ai.Get(p, "actions")); if (a.Length == 0) return; string what = Ai.Get(a[0], "value") as string; object was = Ai.Get(p, "message"); ThreadPool.QueueUserWorkItem(delegate { try { Do("chat.update", Ai.Map("channel", P.To, "ts", Ai.Get(was, "ts"), "text", Ai.Get(was, "text") ?? "", "blocks", new object[0]), P.Token); } catch (PhoneError) { } }); M.Got(this, what, DateTime.Now, true, null, n); }
        protected override void Post(Slip s)
        {
            List<string> l = Cut(s.Text, 2900); for (int i = 0; i < l.Count; i++) { Dictionary<string, object> b = Ai.Map("channel", P.To, "text", Safe(l[i]), "mrkdwn", false, "unfurl_links", false, "unfurl_media", false); if (s.Choices != null && i == l.Count - 1) { int n = 0; b["blocks"] = new object[] { Ai.Map("type", "section", "text", Ai.Map("type", "plain_text", "text", l[i], "emoji", false)), Ai.Map("type", "actions", "elements", Array.ConvertAll<string[], object>(s.Choices, delegate(string[] c) { return Ai.Map("type", "button", "text", Ai.Map("type", "plain_text", "text", c[0]), "action_id", "b" + n++, "value", c[1]); })) }; } Do("chat.postMessage", b, P.Token); }
            foreach (string f in s.Ready(45 << 20)) { object u = Do("files.getUploadURLExternal", "filename=" + Uri.EscapeDataString(Path.GetFileName(f)) + "&length=" + new FileInfo(f).Length, P.Token); string to = Ai.Get(u, "upload_url") as string; if (to == null || !to.StartsWith("https://") && !new Uri(to).IsLoopback) throw new PhoneError(0, Lang.T("O Slack não aceitou o arquivo."), 0, false); Rest("POST", to, null, new Raw { Bytes = File.ReadAllBytes(f) }, 90000, false); Do("files.completeUploadExternal", Ai.Map("channel_id", P.To, "files", new object[] { Ai.Map("id", Ai.Get(u, "file_id"), "title", Path.GetFileName(f)) }), P.Token); }
        }
    }

    sealed class Mattermost_ : Wired
    {
        long last; public Mattermost_(Phone p, Mail m) : base(p, m) { }
        object Do(string method, string what, object body, int ms) { return Rest(method, P.Home + "/api/v4" + what, "Bearer " + P.Token, body, ms, false); }
        protected override PhoneError Refused(int c, string why, double wait) { return c == 401 ? new PhoneError(c, Lang.T("O Mattermost não reconheceu essa chave."), 0, true) : c == 403 ? new PhoneError(c, Lang.T("O Mattermost não deixa esse bot escrever para você."), 0, true) : base.Refused(c, why, wait); }
        public override void Check() { Server(); object me = Do("GET", "/users/me", null, 15000); P.Bot = Ai.Get(me, "username") as string; P.BotId = Ai.Get(me, "id") as string; }
        protected override void Run()
        {
            bool no = false; Talk_("ws" + P.Home.Substring(4) + "/api/v4/websocket", delegate(Action<object> send) { send(Ai.Map("seq", 1, "action", "authentication_challenge", "data", Ai.Map("token", P.Token))); }, delegate(object m, Action<object> send)
            {
                if (Ai.Get(m, "status") as string == "FAIL") { no = true; return false; } string e = Ai.Get(m, "event") as string; object d = Ai.Get(m, "data"); if (e == "hello") { M.Note(P, null); if (P.Paired && last > 0) { object back = Do("GET", "/channels/" + P.To + "/posts?since=" + last, null, 15000), posts = Ai.Get(back, "posts"); object[] order = Ai.List(Ai.Get(back, "order")); Array.Reverse(order); foreach (object id in order) { object p = Ai.Get(posts, id as string); if (Convert.ToInt64(Ai.Get(p, "create_at") ?? 0) > last) Take(p, null); } } }
                if (e == "posted" && Ai.Get(d, "channel_type") as string == "D") try { Take(Ai.Js().DeserializeObject(Ai.Get(d, "post") as string ?? "{}"), Ai.Get(d, "sender_name") as string); } catch (ArgumentException) { } return true;
            }); if (no) throw Refused(401, "", 0);
        }
        void Take(object p, string who)
        {
            string from = Ai.Get(p, "user_id") as string, to = Ai.Get(p, "channel_id") as string, text = Ai.Get(p, "message") as string; if (from == null || from == P.BotId || (Ai.Get(p, "type") as string ?? "") != "") return; if (!P.Paired) { Pair(text, to, from, (who ?? "").TrimStart('@')); return; } if (from != P.User || to != P.To) return; long made = Convert.ToInt64(Ai.Get(p, "create_at") ?? 0); if (made <= last) return; last = made; DateTime at = Since(made);
            object[] files = Ai.List(Ai.Get(p, "file_ids")); if (files.Length > 0 && Regex.IsMatch(files[0] as string ?? "", "^[a-z0-9]+$")) { object f; try { f = Do("GET", "/files/" + files[0] + "/info", null, 15000); } catch (PhoneError) { return; } File_(Ai.Get(f, "name") as string, Ai.Get(f, "mime_type") as string, Ai.Get(f, "size"), P.Home + "/api/v4/files/" + files[0], "Bearer " + P.Token, text, at, Ai.Get(p, "id") as string); return; } M.Got(this, text, at, false, null, Ai.Get(p, "id") as string);
        }
        protected override void Post(Slip s) { foreach (string t in Cut(Asked(s), 3900)) Do("POST", "/posts", Ai.Map("channel_id", P.To, "message", t), 20000); foreach (string f in s.Ready(45 << 20)) { Bundle b = new Bundle { Field = "files", File = f }; b.Fields["channel_id"] = P.To; object[] up = Ai.List(Ai.Get(Do("POST", "/files", b, 90000), "file_infos")); if (up.Length > 0) Do("POST", "/posts", Ai.Map("channel_id", P.To, "message", "", "file_ids", new object[] { Ai.Get(up[0], "id") }), 20000); } }
    }

    /// Only in a room without encryption: with it, this would have to keep keys like a full Matrix app does.
    sealed class Matrix_ : Courier
    {
        string since; int turn; bool warned; public Matrix_(Phone p, Mail m) : base(p, m) { }
        object Do(string method, string what, object body, int ms, bool long_) { return Rest(method, P.Home + "/_matrix/client/" + what, "Bearer " + P.Token, body, ms, long_); } string Room { get { return Uri.EscapeDataString(P.To); } }
        protected override PhoneError Refused(int c, string why, double wait) { return c == 401 ? new PhoneError(c, Lang.T("O servidor não reconheceu essa chave de acesso."), 0, true) : c == 403 ? new PhoneError(c, Lang.T("O servidor não deixa a conta do Box Box escrever nessa sala."), 0, true) : base.Refused(c, why, wait); }
        public override void Check() { Server(); P.Bot = P.BotId = Ai.Get(Do("GET", "v3/account/whoami", null, 15000, false), "user_id") as string; }
        protected override void Run()
        {
            const string only = "{\"presence\":{\"types\":[]},\"account_data\":{\"types\":[]},\"room\":{\"ephemeral\":{\"types\":[]},\"account_data\":{\"types\":[]},\"state\":{\"types\":[]},\"timeline\":{\"limit\":20,\"types\":[\"m.room.message\",\"m.room.encrypted\"]}}}"; while (!Over)
            {
                bool first = since == null; object r = Do("GET", "v3/sync?timeout=" + (first ? 0 : 30000) + "&filter=" + Uri.EscapeDataString(only) + (first ? "" : "&since=" + Uri.EscapeDataString(since)), null, 60000, true), rooms = Ai.Get(r, "rooms"); if (!warned) M.Note(P, null); since = Ai.Get(r, "next_batch") as string; if (!P.Paired && P.Waits(DateTime.Now)) { int most = 3; foreach (string id in Names(Ai.Get(rooms, "invite"))) if (most-- > 0) try { Do("POST", "v3/rooms/" + Uri.EscapeDataString(id) + "/join", Ai.Map(), 20000, false); } catch (PhoneError) { } }
                foreach (string id in Names(Ai.Get(rooms, "join"))) if (!first || !P.Paired) foreach (object e in Ai.List(Ai.Get(Ai.Get(Ai.Get(Ai.Get(rooms, "join"), id), "timeline"), "events"))) { Take(id, e); if (Over) return; } if (first) Off.WaitOne(200);
            }
        }
        static IEnumerable<string> Names(object o) { IDictionary<string, object> d = o as IDictionary<string, object>; return d == null ? new List<string>() : new List<string>(d.Keys); }
        void Take(string room, object e)
        {
            string from = Ai.Get(e, "sender") as string, kind = Ai.Get(e, "type") as string; object c = Ai.Get(e, "content"); if (from == null || from == P.BotId) return; if (kind == "m.room.encrypted") { if (!warned && (P.Paired ? room == P.To && from == P.User : P.Waits(DateTime.Now))) { warned = true; M.Note(P, Lang.T("Essa sala está com criptografia, e assim eu não leio. Crie outra com ela desligada.")); } return; } warned = false; string text = Ai.Get(c, "body") as string;
            if (!P.Paired) { object all = Ai.Get(Do("GET", "v3/rooms/" + Uri.EscapeDataString(room) + "/joined_members", null, 15000, false), "joined"); if (new List<string>(Names(all)).Count <= 2) Pair(text, room, from, Ai.Get(Ai.Get(all, from), "display_name") as string ?? from.TrimStart('@').Split(':')[0]); return; } if (from != P.User || room != P.To) return; DateTime at = Since(Convert.ToDouble(Ai.Get(e, "origin_server_ts") ?? 0)); string how = Ai.Get(c, "msgtype") as string; foreach (string k in Names(c)) if (Regex.IsMatch(k, @"(?:^|\.)forwarded$")) { Say(new Slip { Text = Passed }); return; } /* a proposal (MSC2723) that few apps write: without it, nothing says that it was passed on */
            if (how == "m.audio" || how == "m.file" || how == "m.image") { Match x = Regex.Match(Ai.Get(c, "url") as string ?? "", @"^mxc://([\w.:-]+)/([\w-]+)$"); if (!x.Success) return; object i = Ai.Get(c, "info"); string name = Ai.Get(c, "filename") as string; File_(name ?? text, Ai.Get(i, "mimetype") as string, Ai.Get(i, "size"), P.Home + "/_matrix/client/v1/media/download/" + x.Groups[1].Value + "/" + x.Groups[2].Value, "Bearer " + P.Token, name != null && name != text ? text : null, at, Ai.Get(e, "event_id") as string); return; } if (how == "m.text") M.Got(this, text, at, false, null, Ai.Get(e, "event_id") as string);
        }
        public override void Typing() { try { Do("PUT", "v3/rooms/" + Room + "/typing/" + Uri.EscapeDataString(P.BotId), Ai.Map("typing", true, "timeout", 6000), 8000, false); } catch (PhoneError) { } }
        void Send(object o) { Do("PUT", "v3/rooms/" + Room + "/send/m.room.message/bb" + DateTime.UtcNow.Ticks + "-" + Interlocked.Increment(ref turn), o, 20000, false); }
        protected override void Post(Slip s) { foreach (string t in Cut(Asked(s), 12000)) Send(Ai.Map("msgtype", s.Quiet ? "m.notice" : "m.text", "body", t)); foreach (string f in s.Ready(45 << 20)) { string n = Path.GetFileName(f); object u = Rest("POST", P.Home + "/_matrix/media/v3/upload?filename=" + Uri.EscapeDataString(n), "Bearer " + P.Token, new Raw { Bytes = File.ReadAllBytes(f) }, 90000, false); Send(Ai.Map("msgtype", "m.file", "body", n, "filename", n, "url", Ai.Get(u, "content_uri"), "info", Ai.Map("size", new FileInfo(f).Length))); } }
    }

    sealed class Zulip_ : Courier
    {
        long last; public Zulip_(Phone p, Mail m) : base(p, m) { } string Pass { get { return "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(P.Extra + ":" + P.Token)); } }
        object Do(string method, string what, object body, int ms, bool long_) { return Rest(method, P.Home + "/api/v1" + what, Pass, body, ms, long_); } static string Json(object o) { return Uri.EscapeDataString(Ai.Js().Serialize(o)); }
        protected override PhoneError Refused(int c, string why, double wait) { return c == 401 || c == 403 ? new PhoneError(c, Lang.T("O Zulip não reconheceu o e-mail ou a chave do bot."), 0, true) : base.Refused(c, why, wait); }
        public override void Check() { Server(); if (!Regex.IsMatch(P.Extra ?? "", @"^[^\s:@]+@[^\s:@]+$")) throw new PhoneError(0, Lang.T("Falta o e-mail do bot."), 0, true); object me = Do("GET", "/users/me", null, 15000, false); P.Bot = Ai.Get(me, "full_name") as string; P.BotId = Convert.ToString(Ai.Get(me, "user_id")); }
        protected override void Run()
        {
            object q = Do("POST", "/register", "event_types=" + Json(new object[] { "message" }) + "&narrow=" + Json(new object[] { new object[] { "is", "dm" } }) + "&apply_markdown=false", 20000, false); string id = Uri.EscapeDataString(Convert.ToString(Ai.Get(q, "queue_id"))); long next = Convert.ToInt64(Ai.Get(q, "last_event_id") ?? -1); M.Note(P, null); if (P.Paired && last > 0) foreach (object m in Ai.List(Ai.Get(Do("GET", "/messages?anchor=" + last + "&num_before=0&num_after=20&apply_markdown=false&narrow=" + Json(new object[] { Ai.Map("operator", "is", "operand", "dm") }), null, 20000, false), "messages"))) Take(m);
            while (!Over) { object r; try { r = Do("GET", "/events?queue_id=" + id + "&last_event_id=" + next, null, 120000, true); } catch (PhoneError e) { if (e.Code == 400) return; throw; } foreach (object e in Ai.List(Ai.Get(r, "events"))) { next = Math.Max(next, Convert.ToInt64(Ai.Get(e, "id") ?? 0)); if (Ai.Get(e, "type") as string == "message") Take(Ai.Get(e, "message")); if (Over) return; } }
        }
        /// Zulip passes a message on as a quote with the name of its writer above. What is left without the quotes is what the owner wrote.
        internal static string Mine(string text) { return Regex.Replace((text ?? "").Replace("\r", ""), @"(?:^@_\*\*[^\n]*\]\([^\n]*:[ \t]*\n)?^(?<f>`{3,}|~{3,})[ \t]*quote[ \t]*\n(?:.*?\n)??\k<f>[ \t]*(?:\n|\z)", "", RegexOptions.Multiline | RegexOptions.Singleline).Trim(); }
        void Take(object m)
        {
            string from = Convert.ToString(Ai.Get(m, "sender_id")), text = Ai.Get(m, "content") as string; if (from == "" || from == P.BotId || Ai.Get(m, "type") as string == "stream" || Ai.List(Ai.Get(m, "display_recipient")).Length > 2) return; if (!P.Paired) { Pair(text, from, from, Ai.Get(m, "sender_full_name") as string); return; } long id = Convert.ToInt64(Ai.Get(m, "id") ?? 0); if (from != P.User || id <= last) return; last = id; DateTime at = Since(Convert.ToDouble(Ai.Get(m, "timestamp") ?? 0) * 1000); string own = Mine(text); if (own == "" && !string.IsNullOrWhiteSpace(text)) { Say(new Slip { Text = Passed }); return; } text = own;
            Match f = Regex.Match(text ?? "", @"\[([^\]]*)\]\(/(user_uploads/[^)\s]+)\)"); if (f.Success) { string path = f.Groups[2].Value, rest = text.Replace(f.Value, "").Trim(); File_(f.Groups[1].Value, null, 0, delegate { string at_ = Ai.Get(Do("GET", "/" + path, null, 15000, false), "url") as string; if (at_ == null || !at_.StartsWith("/")) throw new PhoneError(0, Lang.T("Não consegui baixar o arquivo."), 0, false); return Bring(P.Home + at_, null); }, rest, at, id.ToString()); return; } M.Got(this, text, at, false, null, id.ToString());
        }
        public override void Typing() { try { Do("POST", "/typing", "op=start&to=" + Json(new object[] { long.Parse(P.To) }), 8000, false); } catch (PhoneError) { } }
        void Send(string t) { Do("POST", "/messages", "type=direct&to=" + Json(new object[] { long.Parse(P.To) }) + "&content=" + Uri.EscapeDataString(t), 20000, false); }
        protected override void Post(Slip s) { foreach (string t in Cut(Asked(s), 9000)) Send(t); foreach (string f in s.Ready(9 << 20)) { object u = Do("POST", "/user_uploads", new Bundle { Field = "file", File = f }, 90000, false); Send("[" + Path.GetFileName(f).Replace("[", "").Replace("]", "") + "](" + (Ai.Get(u, "url") ?? Ai.Get(u, "uri")) + ")"); } }
    }

    /// Notices from an account to itself. The sending is done by Windows, always with encryption.
    sealed class Mail_ : Courier
    {
        internal static bool Bare; public Mail_(Phone p, Mail m) : base(p, m) { } protected override bool Listens { get { return false; } } protected override void Run() { }
        public override void Check() { if (!Regex.IsMatch(P.Extra ?? "", @"^[^\s@<>]+@[^\s@<>]+\.[^\s@<>]+$")) throw new PhoneError(0, Lang.T("Esse e-mail não parece certo."), 0, true); if (!Regex.IsMatch(P.Home ?? "", @"^[\w.-]+(:\d{2,5})?$")) throw new PhoneError(0, Lang.T("O servidor é como smtp.gmail.com:587."), 0, true); P.To = P.User = P.Who = P.BotId = P.Extra; Post(new Slip { Text = Lang.T("Pronto. Os avisos do Box Box vão chegar aqui.") }); }
        protected override void Post(Slip s)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; string[] h = P.Home.Split(':'); string first = s.Text.Split('\n')[0]; try { using (System.Net.Mail.SmtpClient c = new System.Net.Mail.SmtpClient(h[0], h.Length > 1 ? int.Parse(h[1]) : 587)) using (System.Net.Mail.MailMessage m = new System.Net.Mail.MailMessage(P.Extra, P.To)) { c.EnableSsl = !Bare; c.Timeout = 30000; if (!Bare) c.Credentials = new NetworkCredential(P.Extra, P.Token); m.Subject = "Box Box: " + Regex.Replace(first.Length > 80 ? first.Substring(0, 80) + "…" : first, @"[\r\n]", " "); m.SubjectEncoding = m.BodyEncoding = Encoding.UTF8; m.Body = s.Text; foreach (string f in s.Ready(15 << 20)) m.Attachments.Add(new System.Net.Mail.Attachment(f)); c.Send(m); } }
            catch (System.Net.Mail.SmtpException e) { bool key = e.StatusCode == System.Net.Mail.SmtpStatusCode.MustIssueStartTlsFirst || (int)e.StatusCode == 535 || e.Message.Contains("5.7"); throw new PhoneError((int)e.StatusCode, key ? Lang.T("O e-mail recusou a entrada. Use uma senha de app, não a sua senha.") : Lang.T("Não consegui enviar pelo servidor ") + h[0] + ".", 0, key); }
        }
    }

    /// Teams only delivers to a public address, so it comes through the relay. Nothing is believed before the signature of Microsoft is checked here.
    sealed class Teams_ : Courier
    {
        internal static string Login = "https://login.microsoftonline.com", Keys = "https://login.botframework.com/v1/.well-known/openidconfiguration"; static readonly object gate = new object(); static object[] known; static DateTime when; string pass; DateTime until; public Teams_(Phone p, Mail m) : base(p, m) { }
        protected override PhoneError Refused(int c, string why, double wait) { return c == 400 || c == 401 ? new PhoneError(c, Lang.T("A Microsoft não aceitou esses dados. Confira o App ID, o Tenant ID e o segredo."), 0, true) : c == 403 ? new PhoneError(c, Lang.T("O Teams não deixa o app escrever para você."), 0, true) : base.Refused(c, why, wait); }
        public override void Check() { Guid g; if (!Guid.TryParse(P.BotId, out g) || !Guid.TryParse(P.Extra, out g)) throw new PhoneError(0, Lang.T("O App ID e o Tenant ID têm letras e números separados por traços."), 0, true); Pass(); P.Bot = "Box Box"; }
        string Pass() { lock (this) { if (pass != null && DateTime.UtcNow < until) return pass; object r = Rest("POST", Login + "/" + P.Extra + "/oauth2/v2.0/token", null, "grant_type=client_credentials&client_id=" + P.BotId + "&client_secret=" + Uri.EscapeDataString(P.Token) + "&scope=" + Uri.EscapeDataString("https://api.botframework.com/.default"), 20000, false); pass = Ai.Get(r, "access_token") as string; if (pass == null) throw Refused(401, "", 0); until = DateTime.UtcNow.AddSeconds(Math.Max(60, Convert.ToDouble(Ai.Get(r, "expires_in") ?? 600) - 300)); return pass; } }
        protected override void Run() { while (!Off.WaitOne(20000)) { Door d = Phones.Box.Now.Door; M.Note(P, d.On && d.Line == "on" ? null : Lang.T("O Teams chega pela rede do Box Box, que está desligada ou sem conexão. Veja em Painel.")); } }
        object[] Signers(bool again) { lock (gate) { if (known != null && (DateTime.UtcNow - when).TotalMinutes < (again ? 10 : 1440)) return known; string at = Ai.Get(Rest("GET", Keys, null, null, 10000, false), "jwks_uri") as string; if (at == null || !at.StartsWith("https://login.botframework.com/") && !new Uri(at).IsLoopback) return new object[0]; object[] l = Ai.List(Ai.Get(Rest("GET", at, null, null, 10000, false), "keys")); when = DateTime.UtcNow; return known = l; } }
        internal static void Forget() { lock (gate) known = null; }
        /// The claims of a token that Microsoft made for this app, or null.
        internal object Trusted(string head, DateTime now)
        {
            if (head == null || !head.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null; string[] t = head.Substring(7).Trim().Split('.'); if (t.Length != 3) return null; object top, body; try { top = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(Self.Long(t[0]))); body = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(Self.Long(t[1]))); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } if (Ai.Get(top, "alg") as string != "RS256") return null; string id = Ai.Get(top, "kid") as string; if (string.IsNullOrEmpty(id)) return null; object key = null; for (int i = 0; i < 2 && key == null; i++) key = Array.Find(Signers(i == 1), delegate(object k) { return Ai.Get(k, "kid") as string == id; }); if (key == null || Ai.Get(key, "kty") as string != "RSA" || Array.IndexOf(Ai.List(Ai.Get(key, "endorsements")), "msteams") < 0) return null;
            using (RSACryptoServiceProvider r = new RSACryptoServiceProvider()) { r.PersistKeyInCsp = false; r.ImportParameters(new RSAParameters { Modulus = Self.Long(Ai.Get(key, "n") as string ?? ""), Exponent = Self.Long(Ai.Get(key, "e") as string ?? "") }); if (!r.VerifyData(Encoding.ASCII.GetBytes(t[0] + "." + t[1]), "SHA256", Self.Long(t[2]))) return null; }
            double sec = (now.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; object exp = Ai.Get(body, "exp"), nbf = Ai.Get(body, "nbf"); return exp != null && Convert.ToDouble(exp) + 300 > sec && (nbf == null || Convert.ToDouble(nbf) - 300 < sec) && Ai.Get(body, "iss") as string == "https://api.botframework.com" && string.Equals(Ai.Get(body, "aud") as string, P.BotId, StringComparison.OrdinalIgnoreCase) ? body : null;
        }
        /// Teams says it in a piece of its own or, at times, only in the page of the message. What the owner wrote beside it comes in the same text, so none of it is an order.
        internal static bool Forwarded(object a) { foreach (object x in Ai.List(Ai.Get(a, "attachments"))) if (Ai.Get(x, "contentType") as string == "forwardedMessageReference" || Regex.IsMatch(Ai.Get(x, "content") as string ?? "", @"schema\.skype\.com/Forward", RegexOptions.IgnoreCase)) return true; return false; }
        internal KeyValuePair<int, string> Arrived(string sign, byte[] body)
        {
            KeyValuePair<int, string> no = new KeyValuePair<int, string>(403, ""), ok = new KeyValuePair<int, string>(200, ""); object c; try { c = Trusted(sign, DateTime.Now); } catch (PhoneError) { return new KeyValuePair<int, string>(503, ""); } if (c == null) return no; object a = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(body)), chat = Ai.Get(a, "conversation"), who = Ai.Get(a, "from"); string site = Ai.Get(a, "serviceUrl") as string; if (site == null || !string.Equals(site.TrimEnd('/'), ((Ai.Get(c, "serviceurl") ?? Ai.Get(c, "serviceUrl")) as string ?? "").TrimEnd('/'), StringComparison.OrdinalIgnoreCase) || !site.StartsWith("https://") && !new Uri(site).IsLoopback) return no;
            if (Ai.Get(a, "type") as string != "message" || Ai.Get(a, "channelId") as string != "msteams" || Ai.Get(chat, "conversationType") as string != "personal" || !string.Equals(Ai.Get(Ai.Get(Ai.Get(a, "channelData"), "tenant"), "id") as string ?? Ai.Get(chat, "tenantId") as string, P.Extra, StringComparison.OrdinalIgnoreCase)) return ok; string from = Ai.Get(who, "id") as string, to = Ai.Get(chat, "id") as string, text = Ai.Get(a, "text") as string; if (from == null || to == null) return ok;
            if (!P.Paired) { if (P.Waits(DateTime.Now)) { P.Home = site.TrimEnd('/'); Phones.Set(P.Id, delegate(Phone x) { x.Home = P.Home; }); Pair(text, to, from, Ai.Get(who, "name") as string); } return ok; } if (from != P.User || to != P.To) return ok; DateTime at; if (!DateTime.TryParse(Ai.Get(a, "timestamp") as string, out at)) at = DateTime.Now; string press = Ai.Get(Ai.Get(a, "value"), "d") as string; string n = Ai.Get(a, "id") as string; if (press != null) M.Got(this, press, DateTime.Now, true, null, n); else if (Forwarded(a)) Say(new Slip { Text = Passed }); else if (string.IsNullOrEmpty(text)) Say(new Slip { Text = Lang.T("Pelo Teams eu entendo só texto.") }); else M.Got(this, text, at, false, null, n); return ok;
        }
        void Send(object o) { Rest("POST", P.Home + "/v3/conversations/" + Uri.EscapeDataString(P.To) + "/activities", "Bearer " + Pass(), o, 20000, false); }
        public override void Typing() { try { Send(Ai.Map("type", "typing")); } catch (PhoneError) { } }
        protected override void Post(Slip s) { List<string> l = Cut(s.Text, 9000); for (int i = 0; i < l.Count; i++) { Dictionary<string, object> b = Ai.Map("type", "message", "textFormat", "plain", "text", l[i]); if (s.Choices != null && i == l.Count - 1) b["attachments"] = new object[] { Ai.Map("contentType", "application/vnd.microsoft.card.hero", "content", Ai.Map("buttons", Array.ConvertAll<string[], object>(s.Choices, delegate(string[] c) { return Ai.Map("type", "messageBack", "title", c[0], "displayText", c[0], "text", c[0], "value", Ai.Map("d", c[1])); }))) }; Send(b); } foreach (string f in s.Ready(long.MaxValue)) Send(Ai.Map("type", "message", "text", Path.GetFileName(f) + Lang.T(" está pronto no computador. Pelo Teams eu não mando arquivos."))); }
        /// What Teams installs: a small package that only says the name and the number of the app.
        internal static byte[] Package(string app, byte[] color, byte[] line)
        {
            object m = Ai.Map("$schema", "https://developer.microsoft.com/json-schemas/teams/v1.16/MicrosoftTeams.schema.json", "manifestVersion", "1.16", "version", "1.0.0", "id", app, "packageName", "app.boxbox.teams", "developer", Ai.Map("name", "Box Box", "websiteUrl", "https://github.com/Nozila/BoxBox", "privacyUrl", "https://github.com/Nozila/BoxBox#readme", "termsOfUseUrl", "https://github.com/Nozila/BoxBox/blob/main/LICENSE"), "icons", Ai.Map("color", "color.png", "outline", "outline.png"), "name", Ai.Map("short", "Box Box", "full", "Box Box"), "description", Ai.Map("short", Lang.T("Fale com o seu computador"), "full", Lang.T("Conversa com o Box Box que roda no seu computador.")), "accentColor", "#121315", "bots", new object[] { Ai.Map("botId", app, "scopes", new object[] { "personal" }, "supportsFiles", false, "isNotificationOnly", false) }, "permissions", new object[] { "identity", "messageTeamMembers" }, "validDomains", new object[0]);
            using (MemoryStream s = new MemoryStream()) { using (System.IO.Compression.ZipArchive z = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Create, true)) { Action<string, byte[]> put = delegate(string n, byte[] b) { using (Stream w = z.CreateEntry(n).Open()) w.Write(b, 0, b.Length); }; put("manifest.json", new UTF8Encoding(false).GetBytes(Ai.Js().Serialize(m))); put("color.png", color); put("outline.png", line); } return s.ToArray(); }
        }
    }
}
