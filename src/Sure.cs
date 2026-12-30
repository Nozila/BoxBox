using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Keeps the conversation true: "did you write it down?" is answered from the list, "today, actually" changes what was
    /// just marked, and an answer of the AI that says it did something is only shown when something was really done.
    public static partial class Brain
    {
        const string Joined = "(?:e|ai|entao|ta|mas|ue|oi|opa|cara|mano|man|box|hein|ok|certo|vc|voce|tu|ja|mesmo|isso|nao|la|pra|para|mim|por|favor|agora|de|verdade)";
        /// The last thing marked, while it is still the subject.
        static Alarm Latest(Diary d, DateTime now) { Alarm best = null; foreach (Alarm x in d.Marks) if (!string.IsNullOrEmpty(x.Made) && (now - Store.Time(x.Made)).TotalMinutes <= 10 && now >= Store.Time(x.Made) && (best == null || string.CompareOrdinal(x.Made, best.Made) >= 0)) best = x; return best; }
        static string Title(Alarm x) { return x.Kind == "timer" ? "timer" + (x.Text == "" ? "" : " (" + Talk.Lower(x.Text) + ")") : x.Text == "" ? Lang.T("alarme") : Talk.Lower(x.Text); }

        /// "anotou?", "vai me lembrar?", "ficou marcado?"
        static Reply Marked(string all, Diary d, Around a)
        {
            bool asks = Regex.IsMatch(all, "^ (?:" + Joined + " )*(?:(?:anotou|marcou|guardou|salvou|agendou|registrou|programou|anotado|marcado)|(?:ficou|esta|foi|ta) (?:marcado|anotado|agendado|salvo|registrado|guardado)|vai (?:mesmo )?me (?:lembrar|avisar|acordar)[a-z]?|(?:vai )?(?:lembrar|avisar)[a-z]? (?:de )?mim)(?: (?:" + Joined + "|vai|me|lembrar[a-z]?|avisar[a-z]?|acordar[a-z]?|tudo|certinho|direito|ne|o|lembrete|alarme))* $"); if (!asks) return null;
            Alarm x = Latest(d, a.Now); if (x != null) return new Reply(Lang.T("Sim. ") + Talk.Upper(Title(x)) + ", " + Clock.When(Store.Time(x.At), a.Now) + Lang.T(". Se a hora estiver errada, diga a certa."));
            Jot n = d.Notes.Count == 0 ? null : d.Notes[d.Notes.Count - 1]; if (n != null && (a.Now - Store.Time(n.Time)).TotalMinutes <= 10) return new Reply(Lang.T("Sim, está nas suas notas: ") + Talk.Lower(n.Text) + ".");
            if (d.Marks.Count == 0) return new Reply(Lang.T("Não. Não há nada marcado. Diga o quê e quando, por exemplo: me lembra às 19:50 de ver o limite.")); Reply r = Pending(d, a.Now); r.Text = Lang.T("Nada novo nos últimos minutos. ") + r.Text; return r;
        }
        /// "hoje na real", "não, às 8 da noite", "muda para amanhã": what was just marked goes to the new moment.
        static Reply Amend(string text, string all, Diary d, Around a)
        {
            Alarm x = Latest(d, a.Now); if (x == null) return null; Line said = d.Talk.FindLast(delegate(Line l) { return !l.Mine; }); bool next = said != null && Math.Abs((Store.Time(said.Time) - Store.Time(x.Made)).TotalSeconds) < 5;
            if (Regex.IsMatch(all, "^ (?:nao precisa(?: mais)?|deixa (?:pra la|quieto)|(?:cancela|cancele|apaga|apague|tira|remove|desmarca|esquece)(?: (?:isso|esse|este|ele|o|ultimo|lembrete))*) $") && (next || Has(all, "lembrete"))) { d.Alarms.Remove(x); d.Dirty = true; return new Reply(Lang.T("Desmarquei: ") + Title(x) + "."); }
            List<Word> t = Talk.Read(text); bool timed, exact; DateTime? to = null; int f, e, h, m; DateTime old = Store.Time(x.At); if (Clock.Span(t, out f, out e) > 0 && f > 0 && Talk.In(t[f - 1].N, "em daqui a")) to = Clock.Take(t, a.Now, out timed);
            else
            {
                bool hour = Clock.Time(t, out h, out m, out f, out e, out exact); if (hour) t.RemoveRange(f, e - f); DateTime? day = Clock.Take(t, a.Now, out timed); if (!hour && day == null) return null; if (timed) return null;
                DateTime at = (day ?? old.Date).Add(hour ? new TimeSpan(h, m, 0) : old.TimeOfDay); if (day == null && at <= a.Now) at = Clock.Next(h, m, false, a.Now); bool half = !(hour && exact) && at.Hour >= 1 && at.Hour < 12; if (half && at <= a.Now && at.AddHours(12) > a.Now) at = at.AddHours(12); to = at;
            }
            const string filler = "nao opa ops na no real verdade quer quis dizer digo errei alias e era eh mas foi eu pra para muda mude mudar troca troque altera altere corrige corrija passa passe coloca coloque bota poe deixa esse este isso o a os as de da do lembrete alarme timer mesmo entao por favor ta hora horario data dia ele"; bool fix = false; foreach (Word w in t) { if (Talk.In(w.N, "nao real verdade dizer digo errei alias muda mude mudar troca troque altera altere corrige corrija passa passe")) fix = true; if (w.Raw != "," && w.Raw != "?" && !Talk.In(w.N, filler)) return null; } if (!fix && !next) return null;
            if (to.Value <= a.Now) return new Reply(Lang.T("Esse horário já passou. Continua marcado: ") + Title(x) + ", " + Clock.When(old, a.Now) + "."); d.Alarms.Remove(x); d.Ring(x.Kind, x.Text, to.Value).Made = Store.Stamp(a.Now); return new Reply(Lang.T("Mudei para ") + Clock.When(to.Value, a.Now) + ": " + Title(x) + ".");
        }
        /// "apaga o lembrete do limite", "apaga os lembretes".
        static Reply Unmark(string text, Diary d, DateTime now)
        {
            string s = After(text, "(?:pode )?(?:cancela|cancele|cancelar|apaga|apague|apagar|tira|remove|remova|desmarca|exclui)(?: todos)? (?:o |os |meu |meus )?(?:lembrete|lembretes)(?: de| do| da| que| sobre)?"); if (s == null) return null; List<Alarm> l = d.Alarms.FindAll(delegate(Alarm x) { return x.Kind == "reminder"; }); if (l.Count == 0) return new Reply(Lang.T("Não há lembrete marcado."));
            if (s != "") { List<int> f = Recall.Find(s, l.ConvertAll(delegate(Alarm x) { return x.Text; })); if (f.Count == 0) { Reply r = Pending(d, now); r.Text = Lang.T("Não achei esse. ") + r.Text; return r; } l = f.ConvertAll(delegate(int i) { return l[i]; }); } List<string> gone = new List<string>(); foreach (Alarm x in l) { d.Alarms.Remove(x); string n = Title(x) + ", " + Clock.When(Store.Time(x.At), now); if (!gone.Contains(n)) gone.Add(n); } d.Dirty = true; return new Reply((l.Count == 1 ? Lang.T("Apaguei o lembrete: ") : Lang.T("Apaguei ") + l.Count + Lang.T(" lembretes: ")) + string.Join("; ", gone.ToArray()) + ".");
        }
        /// A greeting says how things are, from what is measured and written down. In the middle of a subject, "e aí" is about it.
        static Reply Greeting(string all, Diary d, Around a)
        {
            if (!Regex.IsMatch(all, "^ (?:(?:oi+|ola|opa|e ai|eai|eae|iae|salve|fala|boa tarde|boa noite|tudo bem|tudo certo|tudo bom|beleza|blz|suave|cara|mano|man|box|ai) )+$")) return null; if (Regex.IsMatch(all, "^ (?:e ai|eai|eae|iae) $") && Latest(d, a.Now) != null) return Marked(" anotou ", d, a);
            Stats s = a.Stats; string o = all.Contains(" boa noite ") ? Lang.T("Boa noite.") : all.Contains(" boa tarde ") ? Lang.T("Boa tarde.") : "Oi."; if (s.Game != null) o += " " + (s.Name ?? Lang.T("O jogo")) + Lang.T(" está aberto") + (s.Fps > 0 ? Lang.T(", a ") + N(s.Fps, "0") + " FPS" : "") + "."; List<Alarm> l = d.Marks; if (l.Count > 0) o += Lang.T(" Próximo aviso: ") + Title(l[0]) + ", " + Clock.When(Store.Time(l[0].At), a.Now) + "."; return new Reply(o + Lang.T(" Do que você precisa?"));
        }

        const string Deeds = "anot|marqu|agend|guard|salv|cri|registr|adicion|coloqu|cancel|apagu|deslig|lig|mud|ajust|configur|program|ativ|desativ|envi|mand|abr|instal|remov|atualiz|alter|troqu";
        /// "Está abrindo o Paint": the answer tells of something going on in the screen, as if it were being done.
        internal static bool Underway(string said)
        {
            const string moves = "abr|procur|desenh|pint|clic|busc|entr|fech|digit|escrev|acess|execut|naveg|pesquis|inici|baix|instal|toc|reproduz"; string t = " " + string.Join(" ", Talk.Words(said ?? "").ToArray()) + " "; return Regex.IsMatch(t, "^ (?:ok |okay |certo |claro |beleza |pronto |entendi |agora )*(?:eu )?(?:ja )?(?:estou|to|tou|esta|estamos) (?:" + moves + ")(?:ando|endo|indo) ") || Regex.IsMatch(t, "^ (?:ok |okay |certo |claro |beleza |entendi |agora )*(?:eu )?(?:ja )?(?:vou|irei) (?:" + moves + ")(?:ar|er|ir) ");
        }
        /// The answer says that something was done, or promises to do it later.
        internal static bool Claims(string said)
        {
            string t = " " + string.Join(" ", Talk.Words(said ?? "").ToArray()) + " "; t = Regex.Replace(t, " (?:nao|nunca|nem) (?:foi |esta |te |eu |ainda |consegui |vou )*[a-z]+", " "); return Underway(said) || Regex.IsMatch(t, " (?:" + Deeds + ")(?:ei|i) ") || Regex.IsMatch(t, " (?:estou|to|ja estou) (?:" + Deeds + ")(?:ando|indo|endo) ") || Regex.IsMatch(t, " (?:vou|irei) (?:te |lhe |voce )?(?:lembrar|avisar|acordar|anotar|marcar|agendar|guardar|salvar|criar|registrar|configurar|programar|enviar|mandar|monitorar|verificar|ajustar|mudar|ligar|desligar)") || Regex.IsMatch(t, " (?:te (?:lembro|aviso|acordo)|(?:te )?(?:lembrarei|avisarei|acordarei|notificarei)|pode deixar|anotado|(?:foi|esta|ficou) (?:marcado|anotado|agendado|salvo|criado|registrado|configurado|definido)|lembrete (?:criado|marcado|definido|agendado|anotado|salvo)|me lembre|feito) ") || Switched.IsMatch(Regex.Replace(Talk.Plain(said ?? ""), @"\s+", " ").Trim());
        }
        /// "Modo normal ligado.", "Overlay desativado": two or three words and what became of the thing, with no "está", is how a machine says that it has just done it. "O overlay está ligado" only tells how it is.
        static readonly Regex Switched = new Regex(@"(?:^|[.!;:,] )(?:(?:pronto|certo|ok|feito|beleza)[,.!]? )?(?:o |a |os |as )?(?!(?:nao|nada|nenhum\w*|ja|esta|estao|ta|fica|foi|era|se|quando|com) )[a-z0-9-]+(?: (?:d[eoa] )?(?!(?:nao|esta|estao|ta|fica|ficou|foi|foram|era|ja|continua|permanece|nunca|se|quando|com|para|pra|que|e|o|a|os|as) )[a-z0-9-]+)? (?:(?:des)?(?:ligad|ativad|habilitad)|mudad|alterad|ajustad|configurad|trocad|aumentad|diminuid|reduzid|pausad|cancelad|apagad|removid|instalad)[oa]s?(?: com sucesso| agora| novamente| de novo)?(?:[.!,;]+(?: |$)|$)");
        /// A text to be written may say "eu mandei" without being about the assistant.
        internal static bool Writing(string asked) { return Regex.IsMatch(Talk.Plain(asked ?? ""), @"\b(?:escrev\w*|texto|mensagem|email|e-mail|carta|traduz\w*|resum\w*|historia|poema|legenda|roteiro|redacao|frase|post|responde pra|resposta p)\b"); }
        internal static readonly string Nothing = Lang.T("Não fiz isso: nada foi marcado nem mudado. Peça de um jeito direto, com o quê e quando, por exemplo: me lembra às 19:50 de ver o limite. Escreva \"ajuda\" para ver o que eu sei fazer.");
    }
}
