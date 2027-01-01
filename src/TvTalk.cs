using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Android TV / Google TV remote control inside the conversation: interactive pairing with code, deadline and cancel,
    /// plus navigation, power, volume, launching apps and typing text.
    static class TvTalk
    {
        const string Ask_ = "^ (?:(?:pode|por favor|box|aperta|aperte|clica|clique|manda|mande|da|de) )*";
        const string Until = "(?: agora| ai| por favor)*[ ]*$";
        const int PairTimeoutMinutes = 2;

        static readonly object gate = new object();
        static TvRemote.PairSession pending;
        static Thing pendingTv;
        static DateTime pendingUntil;

        /// Replaced by tests to connect to an invented pairing server on 127.0.0.1.
        internal static Func<Thing, TvRemote.PairSession> PairOpener = delegate(Thing t)
        {
            int p;
            if (int.TryParse(t.Door("androidtv_pair"), out p) && p > 0 && p <= 65535)
                return TvRemote.BeginPair(t.Ip, p, "Box Box", 15000, t.Id, null, false);
            return TvRemote.BeginPair(t, "Box Box", 15000);
        };

        /// Clears any pending pairing session (used by tests and shutdown).
        internal static void Reset()
        {
            TvRemote.PairSession s;
            lock (gate) { s = pending; pending = null; pendingTv = null; pendingUntil = DateTime.MinValue; }
            if (s != null) s.Dispose();
        }

        internal static bool HasPending { get { lock (gate) return pending != null; } }

        static List<Thing> AndroidTvs()
        {
            return Lan.Now.All.FindAll(delegate(Thing t) { return t.Here && t.Door("androidtv") != null; });
        }

        static Thing PickTv(string words)
        {
            List<Thing> l = AndroidTvs();
            if (l.Count == 0) return null;
            return HomeTalk.Named(l, words, delegate(Thing x) { return x.Title; });
        }

        static bool HasTvContext(string target)
        {
            string s = " " + (target ?? "").Trim() + " ";
            if (Regex.IsMatch(s, " (?:tv|televisao|android tv|google tv) ")) return true;
            List<Thing> l = AndroidTvs();
            string plain = Talk.Plain(target ?? "").Trim();
            return l.Exists(delegate(Thing x) { return Talk.Plain(x.Title) == plain; });
        }

        static string AppLink(string raw)
        {
            string clean = (raw ?? "").Trim();
            if (Regex.IsMatch(clean, @"^https?://\S+$", RegexOptions.IgnoreCase) && clean.IndexOfAny(new char[] { '\r', '\n', '\0' }) < 0)
                return clean;
            string n = Talk.Plain(clean).Trim();
            switch (n)
            {
                case "youtube": case "yt": return "https://www.youtube.com";
                case "netflix": return "https://www.netflix.com";
                case "prime": case "prime video": case "amazon prime": case "amazon prime video": return "https://www.primevideo.com";
                case "disney": case "disney plus": case "disney+": return "https://www.disneyplus.com";
                case "spotify": return "https://open.spotify.com";
                case "globoplay": return "https://globoplay.globo.com";
                case "twitch": return "https://www.twitch.tv";
                case "max": case "hbo": case "hbo max": return "https://www.max.com";
                case "paramount": case "paramount+": case "paramount plus": return "https://www.paramountplus.com";
                case "crunchyroll": return "https://www.crunchyroll.com";
                case "apple tv": case "apple tv+": return "https://tv.apple.com";
                default: return null;
            }
        }

        static string Unpaired(Thing tv)
        {
            return tv.Title + Lang.T(" ainda não está pareada. Diga “parear ") + tv.Title + Lang.T("” e digite o código que aparecer na tela.");
        }

        static string TurnEn(string all)
        {
            all = Regex.Replace(all, "^ (?:please |can you )?pair (?:the |my )?(.+?)(?: please| now)* $", " parear $1 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:type|write) (.+?) on (?:the |my )?(.+?)(?: please| now)* $", " escreve $1 na $2 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:open|launch) (?:the |my )?(.+?) on (?:the |my )?(.+?)(?: please| now)* $", " abre $1 na $2 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:press )?(?:go )?home on (?:the |my )?(.+?)(?: please| now)* $", " inicio na $1 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:press )?(?:go )?back on (?:the |my )?(.+?)(?: please| now)* $", " volta na $1 ");
            all = Regex.Replace(all, "^ (?:please |can you )?(?:press )?(up|down|left|right) on (?:the |my )?(.+?)(?: please| now)* $", delegate(Match m)
            {
                string d = m.Groups[1].Value;
                string pt = d == "up" ? "cima" : d == "down" ? "baixo" : d == "left" ? "esquerda" : "direita";
                return " seta " + pt + " na " + m.Groups[2].Value + " ";
            });
            all = Regex.Replace(all, "^ (?:please |can you )?(?:press )?ok on (?:the |my )?(.+?)(?: please| now)* $", " ok na $1 ");
            all = Regex.Replace(all, "^ (?:please |can you )?mute (?:the |my )?(.+?)(?: please| now)* $", " silencia $1 ");
            return Regex.Replace(all, " +", " ");
        }

        internal static Reply Answer(string text, string all, Diary d, Around a, Func<Func<string>, Reply> later)
        {
            if (Lang.En) all = TurnEn(all);
            DateTime now = a == null ? DateTime.Now : a.Now;

            Reply step = Pending(text, all, now, later);
            if (step != null) return step;

            Reply pair = StartPair(all, now, later);
            if (pair != null) return pair;

            // Check most specific remote phrases first so general ones never hijack them.
            return WriteOnTv(text, all, later)
                ?? OpenOnTv(text, all, later)
                ?? NavOnTv(all, later);
        }

        static Reply Pending(string text, string all, DateTime now, Func<Func<string>, Reply> later)
        {
            bool has;
            bool expired;
            lock (gate)
            {
                has = pending != null;
                expired = has && now > pendingUntil;
            }
            if (!has) return null;

            string raw = (text ?? "").Trim();
            string bareCode = Regex.Replace(raw, @"^(?:o\s+)?c[oó]digo(?:\s+[eé])?[\s:]+", "", RegexOptions.IgnoreCase).Trim();
            bool explicitCode = Regex.IsMatch(raw, @"^(?:o\s+)?c[oó]digo(?:\s+[eé])?[\s:]+", RegexOptions.IgnoreCase);
            bool hexCandidate = TvRemote.ParseCode(bareCode) != null;

            if (expired)
            {
                Reset();
                if (hexCandidate || explicitCode)
                    return new Reply(Lang.T("O prazo para digitar o código da TV expirou. Peça para parear de novo."));
                return null;
            }

            if (Regex.IsMatch(all, "^ (?:cancelar|cancela|cancelar pareamento|cancela o pareamento|deixa pra la|cancel|stop pairing) $"))
            {
                Reset();
                return new Reply(Lang.T("Pareamento cancelado."));
            }

            if (!hexCandidate && !explicitCode) return null;
            if (!hexCandidate)
                return new Reply(Lang.T("O código da TV tem 6 caracteres (letras de A a F e números). Tente de novo ou diga cancelar."));

            return later(delegate
            {
                TvRemote.PairSession s;
                Thing tv;
                lock (gate)
                {
                    if (pending == null) return Lang.T("O prazo para digitar o código da TV expirou. Peça para parear de novo.");
                    if (now > pendingUntil)
                    {
                        TvRemote.PairSession old = pending;
                        pending = null; pendingTv = null; pendingUntil = DateTime.MinValue;
                        old.Dispose();
                        return Lang.T("O prazo para digitar o código da TV expirou. Peça para parear de novo.");
                    }
                    s = pending;
                    tv = pendingTv;
                }
                try
                {
                    s.Finish(bareCode);
                    lock (gate)
                    {
                        if (pending == s) { pending = null; pendingTv = null; pendingUntil = DateTime.MinValue; }
                    }
                    s.Dispose();
                    return Lang.T("TV pareada: ") + tv.Title + ".";
                }
                catch (HomeTrouble e)
                {
                    return e.Message;
                }
            });
        }

        static Reply StartPair(string all, DateTime now, Func<Func<string>, Reply> later)
        {
            Match m = Regex.Match(all, Ask_ + "(?:parear|pareia|pareie|conectar controle|conecta o controle|vincular)(?: n[ao]| d[ao]| a| o)? (.+?)" + Until);
            if (!m.Success) return null;
            string who = m.Groups[1].Value;
            if (!HasTvContext(who)) return null;

            List<Thing> l = AndroidTvs();
            if (l.Count == 0) return new Reply(Lang.T("Não achei nenhuma Android TV na rede. Olhe a rede em Rede de casa."));

            Thing tv = HomeTalk.Named(l, who, delegate(Thing x) { return x.Title; });
            if (tv == null)
            {
                return new Reply(Lang.T("Qual TV? Tem ") + Talk.List(l.ConvertAll<string>(delegate(Thing x) { return x.Title; })) + ".");
            }

            return later(delegate
            {
                Reset();
                TvRemote.PairSession s = PairOpener(tv);
                lock (gate)
                {
                    pending = s;
                    pendingTv = tv;
                    pendingUntil = now.AddMinutes(PairTimeoutMinutes);
                }
                return tv.Title + Lang.T(" está mostrando um código de 6 caracteres. Digite o código aqui para terminar ou diga cancelar.");
            });
        }

        static Reply WriteOnTv(string text, string all, Func<Func<string>, Reply> later)
        {
            // Keep original casing from raw text when sending to the TV keyboard.
            Match raw = Regex.Match((text ?? "").Trim(), @"^(?:pode\s+|por\s+favor\s+|box\s+)?(?:escrev[ae]|digit[ae])\s+(.+?)\s+(?:na|no|em)\s+(.+?)(?:\s+agora|\s+por\s+favor)?[.!]*$", RegexOptions.IgnoreCase);
            if (!raw.Success) return null;
            string payload = raw.Groups[1].Value.Trim();
            string target = raw.Groups[2].Value.Trim();
            string normTarget = Talk.Plain(target);
            if (!HasTvContext(normTarget)) return null;
            if (payload.Length == 0) return null;

            Thing tv = PickTv(normTarget);
            if (tv == null) return null;
            if (!TvRemote.Paired(tv)) return new Reply(Unpaired(tv));

            return later(delegate
            {
                TvRemote.SendText(tv, payload);
                return tv.Title + Lang.T(": texto enviado.");
            });
        }

        static Reply OpenOnTv(string text, string all, Func<Func<string>, Reply> later)
        {
            Match m = Regex.Match((text ?? "").Trim(), @"^(?:pode\s+|por\s+favor\s+|box\s+)?(?:abr[ae]|abrir|inici[ae])\s+(?:o\s+|a\s+)?(.+?)\s+(?:na|no|em)\s+(.+?)(?:\s+agora|\s+por\s+favor)?[.!]*$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            string appRaw = m.Groups[1].Value.Trim();
            string target = m.Groups[2].Value.Trim();
            string normTarget = Talk.Plain(target);
            if (!HasTvContext(normTarget)) return null;
            if (Regex.IsMatch(" " + Talk.Plain(appRaw) + " ", " (?:camera|configuracao|configuracoes|ajustes) ")) return null;

            Thing tv = PickTv(normTarget);
            if (tv == null) return null;
            if (!TvRemote.Paired(tv)) return new Reply(Unpaired(tv));

            string link = AppLink(appRaw);
            if (link == null)
                return new Reply(Lang.T("Não conheço o endereço desse app na TV. Diga YouTube, Netflix, Prime Video, Disney+, Spotify, Globoplay, Twitch, Max ou um link https://."));

            return later(delegate
            {
                TvRemote.LaunchApp(tv, link);
                return tv.Title + Lang.T(": abrindo ") + Talk.Upper(appRaw) + ".";
            });
        }

        static Reply NavOnTv(string all, Func<Func<string>, Reply> later)
        {
            // Explicitly ignore media skip/seek phrases so HomeTalk.Remote keeps handling Cast.
            if (Regex.IsMatch(all, " (?:musica|faixa|video|segundos?|seg) ")) return null;

            string action = null;
            string who = null;

            Match dir = Regex.Match(all, Ask_ + "(?:seta (?:pra |para )?|vai (?:pra |para )|move (?:pra |para )|mover (?:pra |para )?)?(cima|baixo|esquerda|direita) (?:n[ao] |d[ao] )?(.+?)" + Until);
            Match home = Regex.Match(all, Ask_ + "(?:vai (?:pro |para o )|ir (?:pro |para o ))?(?:inicio|home|tela inicial) (?:n[ao] |d[ao] )?(.+?)" + Until);
            Match back = Regex.Match(all, Ask_ + "(?:volta|volte|voltar) (?:n[ao] |d[ao] )?(.+?)" + Until);
            Match ok = Regex.Match(all, Ask_ + "(?:ok|confirma|confirme|seleciona|selecionar|enter) (?:n[ao] |d[ao] )?(.+?)" + Until);
            Match mute = Regex.Match(all, Ask_ + "(?:mudo|silencia|silencie|muta|mutar) (?:n[ao] |d[ao] |o som d[ao] |o volume d[ao] |a |o )?(.+?)" + Until);
            Match vol = Regex.Match(all, Ask_ + "(aumenta|aumente|abaixa|abaixe|diminui|diminua) (?:o )?(?:volume|som) (?:d[ao] |n[ao] )?(.+?)" + Until);
            Match pwr = Regex.Match(all, Ask_ + "(liga|ligue|desliga|desligue) (?:a |o )?(.+?)" + Until);

            if (dir.Success)
            {
                string d = dir.Groups[1].Value;
                action = d == "cima" ? "up" : d == "baixo" ? "down" : d == "esquerda" ? "left" : "right";
                who = dir.Groups[2].Value;
            }
            else if (home.Success) { action = "home"; who = home.Groups[1].Value; }
            else if (back.Success) { action = "back"; who = back.Groups[1].Value; }
            else if (ok.Success) { action = "ok"; who = ok.Groups[1].Value; }
            else if (mute.Success) { action = "mute"; who = mute.Groups[1].Value; }
            else if (vol.Success)
            {
                action = vol.Groups[1].Value.StartsWith("aum") ? "vol_up" : "vol_down";
                who = vol.Groups[2].Value;
            }
            else if (pwr.Success)
            {
                action = pwr.Groups[1].Value.StartsWith("des") ? "off" : "on";
                who = pwr.Groups[2].Value;
            }

            if (action == null || string.IsNullOrEmpty(who) || !HasTvContext(who)) return null;

            Thing tv = PickTv(who);
            if (tv == null) return null;
            // What already worked without pairing goes on working the same way: the volume by Cast, waking by the network and going back in the video.
            bool cast = tv.Door("cast") != null; if (cast && (action == "mute" || action.StartsWith("vol_"))) return null;
            if (!TvRemote.Paired(tv)) return action == "on" || cast && action == "back" ? null : new Reply(Unpaired(tv));

            string chosen = action;
            return later(delegate
            {
                TvRemote.SendAction(tv, chosen);
                return tv.Title + ": " + Label(chosen) + ".";
            });
        }

        static string Label(string action)
        {
            switch (action)
            {
                case "on": return Lang.T("ligando");
                case "off": return Lang.T("desligando");
                case "home": return Talk.Lower(Lang.T("Início"));
                case "back": return Lang.T("voltar");
                case "up": return Lang.T("seta para cima");
                case "down": return Lang.T("seta para baixo");
                case "left": return Lang.T("seta para a esquerda");
                case "right": return Lang.T("seta para a direita");
                case "ok": return "OK";
                case "vol_up": return Lang.T("volume aumentado");
                case "vol_down": return Lang.T("volume diminuído");
                case "mute": return Talk.Lower(Lang.T("Mudo"));
                default: return action;
            }
        }
    }
}
