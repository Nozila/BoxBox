using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    public sealed class Gadget { public string Id { get; set; } public string Name { get; set; } internal string Kind { get { return Id.Split('.')[0]; } } }
    /// The lights and appliances of the house, through the Home Assistant of the user. Locks, alarms, gates and garage doors are left out on purpose.
    public sealed class House
    {
        public const string File_ = "casa.json", Slot = "casa"; public string Address { get; set; } public List<Gadget> All { get; set; } public House() { All = new List<Gadget>(); }
        static string folder; public static void Look(string where) { folder = where; }
        /// Replaced by the tests: method, path and body; gives back the answer.
        internal static Func<string, string, string, string> Fake; internal static House Test;
        public static House Now { get { if (Test != null) return Test; try { string f = folder == null ? null : Path.Combine(folder, File_); House h = f == null || !File.Exists(f) ? null : new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<House>(File.ReadAllText(f)); if (h != null && h.All != null) { h.All.RemoveAll(delegate(Gadget g) { return Guards(g.Id, g.Name); }); return h; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new House(); } }
        public static bool On { get { return Fake != null || !string.IsNullOrEmpty(Now.Address) && Thinker.Has(Slot); } }
        public static bool Keep(House h) { return folder != null && Store.Write(Path.Combine(folder, File_), new JavaScriptSerializer().Serialize(h)); }
        static string Send(string address, string method, string path, string body)
        {
            if (Fake != null) return Fake(method, path, body); if (!Thinker.Allowed(address)) throw new InvalidOperationException(Lang.T("Fora da sua rede, o endereço precisa começar com https.")); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q; try { q = (HttpWebRequest)WebRequest.Create(address.TrimEnd('/') + path); } catch (UriFormatException) { throw new InvalidOperationException(Lang.T("Esse endereço não está certo.")); } q.Method = method; q.Timeout = q.ReadWriteTimeout = 8000; q.AllowAutoRedirect = false; q.UserAgent = "Mozilla/5.0"; q.Headers["Authorization"] = "Bearer " + Thinker.Key(Slot); if (body != null) { q.ContentType = "application/json"; byte[] b = Encoding.UTF8.GetBytes(body); q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); } using (WebResponse r = q.GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { StringBuilder all = new StringBuilder(); char[] c = new char[16384]; int n; while ((n = t.Read(c, 0, c.Length)) > 0) { if (all.Length + n > 32 << 20) throw new InvalidOperationException(Lang.T("A casa respondeu algo grande demais.")); all.Append(c, 0, n); } return all.ToString(); }
        }
        /// What closes the house: a gate moved by a plain switch, or by a scene, says so only in its name. A light over the gate is a light.
        internal static bool Guards(string id, string name)
        {
            string t = Talk.Plain((id ?? "").Replace('_', ' ').Replace('.', ' ') + " " + (name ?? "")); if (!Regex.IsMatch(id ?? "", @"^(?:switch|cover|scene)\.") || Regex.IsMatch(t, @"\b(?:luz|luzes|lampadas?|lights?|lamp)\b")) return false; return Regex.IsMatch(t, @"\b(?:port(?:ao|oes|as?)|garage\w*|garagem|gates?|doors?|fechaduras?|lock|trancas?|trincos?|alarmes?|alarms?|cancelas?)\b");
        }
        static readonly string[] Kinds = { "light", "switch", "fan", "climate", "cover", "scene", "sensor" };
        /// Asks the house what there is. Null when it went well, or what went wrong.
        public static string Learn(string address)
        {
            try { House h = new House(); h.Address = address; foreach (object o in Ai.List(Ai.Js().DeserializeObject(Send(address, "GET", "/api/states", null)))) { string id = Ai.Get(o, "entity_id") as string ?? "", type = Ai.Get(Ai.Get(o, "attributes"), "device_class") as string ?? "", name = Ai.Get(Ai.Get(o, "attributes"), "friendly_name") as string; if (string.IsNullOrEmpty(name) || Array.IndexOf(Kinds, id.Split('.')[0]) < 0 || Regex.IsMatch(type, "garage|gate|door|lock") || Guards(id, name) || id.StartsWith("sensor.") && type != "temperature" && type != "humidity" || h.All.Count >= 400) continue; h.All.Add(new Gadget { Id = id, Name = name }); } if (h.All.Count == 0 && Now.Address == address && Now.All.Count > 0) return Lang.T("A casa respondeu sem nenhum aparelho, então fiquei com a lista de antes. Se ela acabou de ligar, confira de novo daqui a pouco."); /* right after it starts the list comes empty */ if (Test != null) { Test = h; return null; } return Keep(h) ? null : Lang.T("Não consegui gravar. Tente de novo."); }
            catch (WebException e) { return Wrong(e); } catch (ArgumentException) { return Lang.T("Quem respondeu nesse endereço não é o Home Assistant."); } catch (InvalidOperationException e) { return e.Message; } catch (IOException) { return Lang.T("A casa não respondeu. O Home Assistant está ligado?"); }
        }
        static string Wrong(WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; if (r == null) return Lang.T("A casa não respondeu. O Home Assistant está ligado?"); int c = (int)r.StatusCode; r.Close(); return c == 401 || c == 403 ? Lang.T("O Home Assistant não aceitou a chave.") : Lang.T("O Home Assistant respondeu com erro ") + c + "."; }

        // ---- the sentence
        static readonly string[][] Nouns = { new string[] { "light", "luz luzes lampada lampadas abajur" }, new string[] { "fan", "ventilador ventiladores" }, new string[] { "climate", "ar condicionado aquecedor climatizador" }, new string[] { "cover", "cortina cortinas persiana persianas" }, new string[] { "switch", "tomada tomadas" }, new string[] { "scene", "cena" } };
        internal sealed class Plan { public string Service; public string Data = ""; public string Say; public List<Gadget> Which = new List<Gadget>(); public string Ask; }
        /// What the sentence asks of the house, or null when it is not about it.
        internal static Plan Read(string all, House h)
        {
            if (h.All.Count == 0 || Regex.IsMatch(all, " (?:teclado|tela|computador|pc|jogo|quando|lembra|todo|toda) ")) return null; Match m = Regex.Match(all, @"^ (?:pode |por favor )?(liga|ligue|ligar|acende|acenda|acender|ativa|ative|desliga|desligue|desligar|apaga|apague|apagar|abre|abra|abrir|fecha|feche|fechar|coloca|coloque|poe|bota|deixa|deixe) (.+) $"); if (!m.Success) return null; string verb = m.Groups[1].Value; List<string> w = new List<string>(m.Groups[2].Value.Split(' ')); int to = -1; for (int i = 1; i < w.Count; i++) { int v; if (int.TryParse(w[i], out v) && v >= 0 && v <= 100 && Talk.In(w[i - 1], "em a para pra no")) { to = v; w.RemoveRange(i - 1, w.Count - i + 1); break; } }
            bool off = Regex.IsMatch(verb, "^(?:desl|apag)"), open = verb.StartsWith("ab"), shut = verb.StartsWith("fech"), set = Regex.IsMatch(verb, "^(?:coloc|poe|bota|deix)"); if (set && to < 0) return null; bool every = w.Contains("todas") || w.Contains("todos") || w.Contains("tudo"); w.RemoveAll(delegate(string x) { return Talk.In(x, "a o as os da do das dos de no na nos nas todas todos minha meu casa graus por cento favor agora ai"); }); string kind = null; foreach (string[] n in Nouns) { int before = w.Count; w.RemoveAll(delegate(string x) { return Talk.In(x, n[1]); }); if (w.Count < before) { kind = n[0]; every |= m.Groups[2].Value.Contains(" luzes") || m.Groups[2].Value.StartsWith("luzes") || m.Groups[2].Value.StartsWith("as "); break; } } if (kind == null && w.Count == 0) return null;
            Plan p = new Plan(); foreach (Gadget g in h.All) { if (g.Kind == "sensor" || kind != null && g.Kind != kind && !(kind == "light" && g.Kind == "switch" && Regex.IsMatch(Talk.Plain(g.Name), @"\b(?:luz|lampada|abajur)\b")) || (open || shut) && g.Kind != "cover" || !open && !shut && g.Kind == "cover" && to < 0 || off && g.Kind == "scene") continue; List<string> name = Talk.Words(g.Name); if (w.TrueForAll(delegate(string x) { return name.Contains(x); })) p.Which.Add(g); } if (p.Which.Count == 0) return null; Gadget exact = p.Which.Find(delegate(Gadget g) { List<string> n = Talk.Words(g.Name); n.RemoveAll(delegate(string x) { return Talk.In(x, "da do de a o luz lampada"); }); return n.Count == w.Count && w.Count > 0; }); if (p.Which.Count > 1 && !every && exact != null) p.Which = new List<Gadget> { exact };
            if (p.Which.Count > 1 && !every) { List<string> s = p.Which.ConvertAll<string>(delegate(Gadget g) { return g.Name; }); if (s.Count > 5) s.RemoveRange(5, s.Count - 5); p.Ask = Lang.T("Qual? Tem ") + Talk.List(s) + "."; return p; }
            string names = p.Which.Count == 1 ? p.Which[0].Name : p.Which.Count + Lang.T(" aparelhos"); if (to >= 0) { string k = p.Which[0].Kind; if (k == "light") { p.Service = "light/turn_on"; p.Data = "brightness_pct"; } else if (k == "climate") { if (to < 10 || to > 32) return null; p.Service = "climate/set_temperature"; p.Data = "temperature"; } else if (k == "cover") { p.Service = "cover/set_cover_position"; p.Data = "position"; } else if (k == "fan") { p.Service = "fan/set_percentage"; p.Data = "percentage"; } else return null; p.Data = ",\"" + p.Data + "\":" + to; p.Say = names + Lang.T(" em ") + to + (k == "climate" ? " °C." : "%."); return p; }
            p.Service = open ? "cover/open_cover" : shut ? "cover/close_cover" : p.Which[0].Kind == "scene" ? "scene/turn_on" : "homeassistant/" + (off ? "turn_off" : "turn_on"); p.Say = names + (open ? Lang.T(": abrindo.") : shut ? Lang.T(": fechando.") : off ? Lang.T(": desligado.") : Lang.T(": ligado.")); return p;
        }
        static string Do(Plan p) { try { Send(Now.Address, "POST", "/api/services/" + p.Service, "{\"entity_id\":" + new JavaScriptSerializer().Serialize(p.Which.ConvertAll<string>(delegate(Gadget g) { return g.Id; })) + p.Data + "}"); return p.Say; } catch (WebException e) { return Wrong(e); } catch (InvalidOperationException e) { return e.Message; } catch (IOException) { return Lang.T("A casa não respondeu. O Home Assistant está ligado?"); } }
        static string Value(Gadget g) { try { object o = Ai.Js().DeserializeObject(Send(Now.Address, "GET", "/api/states/" + g.Id, null)); double v; string s = Ai.Get(o, "state") as string ?? "", unit = Ai.Get(Ai.Get(o, "attributes"), "unit_of_measurement") as string ?? ""; return g.Name + ": " + (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v.ToString("0.#", Lang.Culture) + (unit == "%" ? "" : " ") + unit : Lang.T("sem leitura agora")) + "."; } catch (WebException e) { return Wrong(e); } catch (InvalidOperationException e) { return e.Message; } catch (ArgumentException) { return Lang.T("Quem respondeu nesse endereço não é o Home Assistant."); } catch (IOException) { return Lang.T("A casa não respondeu. O Home Assistant está ligado?"); } }
        internal static Reply Answer(string all)
        {
            if (!On) return null; if (Lang.En) { all = Regex.Replace(all, "^ (?:please |can you )?(?:what (?:s|is) |how (?:s|is) )?the (temperature|humidity) (?:in|of|at) (?:the )?", " $1 "); all = Regex.Replace(Regex.Replace(all, " temperature ", " temperatura "), " humidity ", " umidade "); all = Regex.Replace(all, "^ (?:please |can you )?turn (on|off) (?:the |my )?(.+) $", delegate(Match x) { return " " + (x.Groups[1].Value == "on" ? "liga " : "desliga ") + x.Groups[2].Value + " "; }); all = Regex.Replace(all, @"^ (?:please |can you )?set (?:the |my )?(.+?) (?:to|at) (\d+)(?: percent| degrees)? $", " coloca $1 em $2 "); all = Regex.Replace(all, "^ (open|close) (?:the |my )?(.+) $", delegate(Match x) { return " " + (x.Groups[1].Value == "open" ? "abre " : "fecha ") + x.Groups[2].Value + " "; }); } House h = Now; Match q = Regex.Match(all, Lang.En ? @"^ (temperatura|umidade) (.+?)(?: now| right now)? $" : @"^ (?:qual (?:e )?a |quanto (?:esta|ta) a |como (?:esta|ta) a )?(temperatura|umidade) (?:d[aeo]s? |n[ao] )?(.+?)(?: agora)? $"); if (q.Success) { List<string> w = Talk.Words(q.Groups[1].Value + " " + q.Groups[2].Value); Gadget g = h.All.Find(delegate(Gadget x) { List<string> n = Talk.Words(x.Name); return x.Kind == "sensor" && w.TrueForAll(delegate(string y) { return n.Contains(y) || y == "temperatura" && n.Contains("temperature") || y == "umidade" && n.Contains("humidity"); }); }); if (g == null) return null; Reply s = new Reply(Lang.T("Um instante…")); s.Later = delegate { return Value(g); }; return s; }
            Plan p = Read(all, h); if (p == null) return null; if (p.Ask != null) return new Reply(p.Ask); Reply r = new Reply(Lang.T("Um instante…")); r.Later = delegate { return Do(p); }; return r;
        }
    }

    /// Files that change hands between the phone and the computer, and texts that become sound.
    static class Hand
    {
        const string Things = "arquivo|documento|pdf|foto|imagem|video|planilha|apresentacao|musica|audio"; internal static bool Runs(string file) { return Regex.IsMatch(file ?? "", @"\.(?:exe|msi|msix|appx|bat|cmd|com|ps1|psm1|vbs|vbe|js|jse|wsf|scr|lnk|reg|hta|jar|cpl|dll|url|inf)$", RegexOptions.IgnoreCase); }
        /// "me manda o arquivo contrato no celular": the words of the name, or null.
        internal static string Wanted(string all) { Match m = Regex.Match(all, @"^ (?:pode |por favor )*(?:me )?(?:manda|mande|mandar|envia|envie|enviar|passa|passe)(?: me| pra mim| aqui)? (?:o |a |meu |minha )?(?:" + Things + @") (.+?)(?: (?:aqui|pra ca|(?:pro|para o|pra o|no|pelo) (?:meu )?(?:celular|telefone|telegram|whatsapp|discord)))* $"); if (!m.Success) return null; string s = Regex.Replace(m.Groups[1].Value, "^(?:d[aeo]s?|chamad[ao]) ", "").Trim(); return s == "" || Regex.IsMatch(s, @"\b(?:pra|para|pro)\b") ? null : s; }
        internal static bool Keeps(string text) { return Regex.IsMatch(Talk.Plain(text ?? "").Trim(), @"^(?:pode )?(?:guarda|guarde|guardar|salva|salve|salvar|coloca|coloque|poe|bota)\b(?: (?:isso|isto|esse|essa|este|esta|o|a|os|as|esses|essas))?(?: (?:" + Things + @")s?)?(?: (?:em|n[ao]s?)(?: pasta)?(?: d[eo]s?)?(?: meus?| minhas?)? (?:downloads?|documentos|imagens|fotos|computador|pc|desktop|area de trabalho|videos))?[.!]*$"); }
        internal static string Keep(string text, List<string> files)
        {
            string p = Talk.Plain(text ?? ""), id = Regex.IsMatch(p, @"\bdocumentos\b") ? "documents" : Regex.IsMatch(p, @"\b(?:imagens|fotos)\b") ? "pictures" : Regex.IsMatch(p, @"\bvideos\b") ? "videos" : Regex.IsMatch(p, @"\b(?:desktop|area de trabalho)\b") ? "desktop" : "downloads", at = Drawer.Where(id); List<string> l = new List<string>(); try { Directory.CreateDirectory(at); foreach (string f in files) { if (Runs(f)) return Lang.T("Programas eu não guardo por aqui, por segurança."); string name = Path.GetFileNameWithoutExtension(f), e = Path.GetExtension(f), to = Path.Combine(at, name + e); for (int i = 2; File.Exists(to); i++) to = Path.Combine(at, name + " (" + i + ")" + e); File.Copy(f, to); l.Add(Path.GetFileName(to)); } } catch (IOException) { return Lang.T("Não consegui gravar. Tente de novo."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); } return Lang.T("Guardei em ") + Path.GetFileName(at) + ": " + Talk.List(l) + ".";
        }
        /// "transforma o arquivo contrato em áudio", "narra o arquivo contrato".
        internal static bool Tells(string text, out string file)
        {
            file = null; string p = Talk.Plain(text ?? "").Trim().TrimEnd('.', '!'); Match m = Regex.Match(p, @"^(?:pode |por favor )*(?:transforma|transforme|converte|converta|passa|passe|grava|grave) (?:(?:esse|este|essa|esta|isso)(?: \w+)?|(?:o |a )?(?:arquivo|documento|pdf|texto) (.+?)) (?:em|pra|para) (?:audio|voz|audiolivro|podcast)$|^(?:pode |por favor )*(?:narra|narre|narrar)(?: (?:esse|este|isso|o|a)(?: (?:arquivo|documento|pdf|texto))?)?(?: (.+?))?$"); if (!m.Success) return false; file = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : null; return true;
        }
        internal const int Longest = 24000;
        internal static string Narrate(string text, string name, Around a)
        {
            text = (text ?? "").Trim(); if (text == "") return Lang.T("Não achei texto para narrar."); bool cut = text.Length > Longest; if (cut) text = text.Substring(0, Longest); if (Film.Voices(Lang.T("Oi.")) == null) return Lang.T("Não encontrei uma voz neste computador. Baixe a voz real em Ajustes, Voz e IA."); string to = Papers.Free(false, name, "wav"); int hz = Media_.Writer.Hertz / 2; long bytes = 0; List<string> parts = new List<string>(); StringBuilder b = new StringBuilder(); foreach (string s in Regex.Split(text, @"(?<=[.!?…])\s+|\n+")) { if (b.Length + s.Length > 600 && b.Length > 0) { parts.Add(b.ToString()); b.Length = 0; } b.Append(s).Append(' '); } if (b.ToString().Trim() != "") parts.Add(b.ToString()); int n = 0;
            try { using (FileStream f = File.Create(to)) { f.Write(new byte[44], 0, 44); foreach (string s in parts) { if (a != null && a.Step != null) a.Step(Lang.T("Narrando, ") + ++n + Lang.T(" de ") + parts.Count + "…"); short[] v = Film.Voices(s); if (v == null) continue; byte[] x = new byte[v.Length / 2 * 2]; for (int i = 0; i + 1 < v.Length; i += 2) { int y = (v[i] + v[i + 1]) / 2; x[i] = (byte)y; x[i + 1] = (byte)(y >> 8); } f.Write(x, 0, x.Length); bytes += x.Length; } f.Position = 0; using (BinaryWriter w = new BinaryWriter(f, Encoding.ASCII, true)) { w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write((int)(36 + bytes)); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(hz); w.Write(hz * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write((int)bytes); } } } catch (IOException) { return Lang.T("Não consegui gravar. Tente de novo."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
            int sec = (int)(bytes / 2 / hz); if (a != null) a.Made.Add(to); return Lang.T("Narração pronta: ") + Path.GetFileName(to) + ", " + sec / 60 + ":" + (sec % 60).ToString("00") + "." + (cut ? Lang.T(" O texto é longo, então narrei o começo.") : "");
        }
        static string Plain_(string path) { return Papers.Read(path, Longest + 1); }
        /// What came with the message, when it was to be kept or read aloud. null when it is only to be understood.
        internal static Reply Came(string text, Around a)
        {
            Reply dub = Dub.Came(text, a); if (dub != null) return dub; if (Lang.En) text = English.Turn(text) ?? text; if (Keeps(text)) { string said = Keep(text, a.Files); return new Reply(said); } string none; if (!Tells(text, out none) || a.Files.Count != 1 || !Papers.Takes(a.Files[0]) || Papers.Picture(a.Files[0])) return null; string f = a.Files[0]; Reply r = new Reply(Lang.T("Narrando…")); r.Mood = Mood.Thinking; string body; try { body = Plain_(f); } catch (IOException) { return new Reply(Lang.T("Não consegui abrir esse arquivo.")); } catch (InvalidDataException) { return new Reply(Lang.T("O arquivo está danificado.")); } r.Later = delegate { return Narrate(body, Path.GetFileNameWithoutExtension(f), a); }; return r;
        }
        internal static Reply Answer(string text, string all, Around a)
        {
            string name = Wanted(all); if (name != null) { Reply r = new Reply(Lang.T("Procurando o arquivo…")); r.Later = delegate { bool whole; List<FileInfo> l = Drawer.Find(name, 6000, out whole); l.RemoveAll(delegate(FileInfo f) { return Runs(f.Name); }); if (l.Count == 0) return Lang.T("Não achei nenhum arquivo com “") + name + Lang.T("” no nome nas suas pastas") + "."; if (l[0].Length > 20 << 20) return l[0].Name + Lang.T(" passa de 20 MB, grande demais para mandar por aqui."); if (Drawer.Secret(l[0].Name)) return Lang.T("Esse arquivo parece guardar senhas ou chaves, então não mando."); a.Made.Add(l[0].FullName); return l[0].Name + (l.Count > 1 ? Lang.T(", o mais novo de ") + l.Count + "." : "."); }; return r; }
            string which; if (!Tells(text, out which) || which == null) return null; string aloud = which; Reply n = new Reply(Lang.T("Narrando…")); n.Mood = Mood.Thinking; n.Later = delegate { string s = Drawer.Read(aloud, Longest + 1); int cut = s.IndexOf('\n'); return cut < 0 ? s : Narrate(s.Substring(cut + 1), Path.GetFileNameWithoutExtension(s.Substring(0, cut)), a); }; return n;
        }
    }

    sealed partial class Ui
    {
        string houseNote; bool houseBusy; DateTime houseAt;
        /// alone: nobody clicked; what is on the page stays until there is something to say.
        void HouseLearn_(string a, bool alone)
        {
            houseBusy = true; houseAt = DateTime.Now; if (!alone) houseNote = Lang.T("Conferindo…"); ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string bad = House.Learn(a); if (bad != null && House.Now.Address != a) Thinker.Keep(House.Slot, ""); Window.Dispatcher.BeginInvoke(new Action(delegate { houseBusy = false; houseNote = bad; ShowAssist(); })); });
        }
        void HouseBox()
        {
            TextBox at = new TextBox(); at.Width = 260; at.MaxLength = 200; AutomationProperties.SetName(at, Lang.T("Endereço do Home Assistant")); PasswordBox key = new PasswordBox(); key.Width = 170; key.MaxLength = 600; AutomationProperties.SetName(key, Lang.T("Chave de acesso")); Func<bool> on = delegate { return !example && House.On; }; Action<string> learn = delegate(string a) { HouseLearn_(a, false); };
            Button go = Act(Lang.T("Ligar"), delegate { string a = at.Text.Trim(), k = key.Password.Trim(); if (example || houseBusy) return; if (a == "" || k == "") { houseNote = Lang.T("Preencha o endereço e a chave."); ShowAssist(); return; } if (a.IndexOf("://") < 0) a = "http://" + a; key.Clear(); Thinker.Keep(House.Slot, k); learn(a); }), again = Act(Lang.T("Tentar de novo"), delegate { if (!example && !houseBusy) learn(House.Now.Address); }), off = Act(Lang.T("Desligar"), delegate { if (example) return; Thinker.Keep(House.Slot, ""); House.Keep(new House()); houseNote = null; ShowAssist(); }); StackPanel ask = Side(Hinted(at, "http://192.168.0.10:8123"), Hint(key, Lang.T("Chave de acesso")), go), done = Side(again, off); assistShow.Add(delegate { bool v = on(); ask.Visibility = If(!v); done.Visibility = If(v); again.Visibility = If(houseNote != null && !houseBusy); go.IsEnabled = again.IsEnabled = !houseBusy; }); Grid both = new Grid(); both.Children.Add(ask); both.Children.Add(done);
            Box(Lang.T("Casa inteligente"), Live_("Home Assistant", delegate { return houseNote ?? (on() ? House.Now.All.Count + Lang.T(" aparelhos. Peça “apaga a luz da sala” ou “ar do quarto em 23”.") : Lang.T("Crie a chave no seu perfil do Home Assistant, em Segurança. Fechaduras, alarmes e portões ficam de fora.")); }, both));
        }
    }
}
