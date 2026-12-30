using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What an "always" may be given to, among the tools of others. Only to what says it changes nothing and has nothing in its name, in what it tells about itself or in the data it asks for that says otherwise.
    /// What sends, deletes, buys, runs something or takes a password is asked about every time, and so is whatever leaves a doubt: nobody here can undo what was done by somebody else's program.
    static class Calm
    {
        const string Acts = "send|sends|post|posts|publish|publishes|tweet|share|shares|reply|replies|forward|forwards|invite|invites|notify|notifies|submit|submits|email|emails|message|messages|call|calls|delete|deletes|remove|removes|erase|erases|purge|destroy|destroys|drop|drops|clear|clears|wipe|wipes|trash|archive|archives|cancel|cancels|revoke|revokes|kill|kills|terminate|reset|resets|buy|buys|purchase|purchases|pay|pays|checkout|charge|charges|transfer|transfers|refund|refunds|withdraw|subscribe|order|orders|book|books|donate|bid|trade|trades|sell|sells|create|creates|add|adds|insert|inserts|update|updates|upsert|edit|edits|set|sets|write|writes|modify|modifies|change|changes|move|moves|rename|renames|upload|uploads|install|installs|uninstall|deploy|deploys|merge|merges|push|pushes|commit|commits|close|closes|approve|approves|execute|executes|exec|run|runs|eval|evaluate|invoke|invokes|click|clicks|type|types|press|fill|fills|login|authenticate|sign|enable|disable|start|starts|stop|stops|restart|grant|accept"
            + "|envia|enviar|manda|mandar|posta|postar|publica|publicar|responde|responder|encaminha|encaminhar|convida|convidar|apaga|apagar|exclui|excluir|remove|remover|deleta|deletar|limpa|limpar|cancela|cancelar|compra|comprar|paga|pagar|transfere|transferir|cobra|cobrar|reserva|reservar|assina|assinar|doa|doar|vende|vender|cria|criar|adiciona|adicionar|altera|alterar|muda|mudar|edita|editar|escreve|escrever|move|mover|renomeia|renomear|instala|instalar|executa|executar|roda|rodar|clica|clicar|fecha|fechar|aprova|aprovar|aceita|aceitar|desliga|desligar|liga|ligar";
        /// These are never a thing that is only looked at, wherever they are in the name.
        const string Anywhere = "send|delete|remove|erase|purge|destroy|wipe|buy|purchase|pay|checkout|transfer|refund|execute|exec|eval|sql|shell|terminal|command|enviar|envia|apagar|apaga|excluir|exclui|remover|comprar|compra|pagar|paga|transferir|executar|executa|comando|password|passwords|passwd|senha|senhas|secret|secrets|credential|credentials|credencial|credenciais|token|tokens|apikey|otp|cvv|pix";
        static readonly Regex Verb = new Regex("^(?:" + Acts + ")$"), Never = new Regex("^(?:" + Anywhere + ")$"), Tells = new Regex(@"(?:^|[.;:!?\n]\s*|\b(?:and|or|then|to|can|will|also|e|ou|depois|para|pode|tambem)\s+)(?:it |also |then |permanently |ele |ela )?(?:" + Acts + @")\b(?!\s+(?:of|from|by|de|do|da)\b)");
        const string Looks = "get|gets|list|lists|search|searches|read|reads|find|finds|fetch|fetches|query|show|shows|describe|view|check|count|lookup|look|inspect|browse|ver|le|ler|lista|listar|busca|buscar|procura|procurar|mostra|mostrar|consulta|consultar|acha|achar|conta|contar";
        static readonly Regex Sees = new Regex("^(?:" + Looks + ")$"), Orders = new Regex(@"\b(?:insert\s+into|update\s+\S+\s+set|delete\s+from|(?:create|drop|alter|truncate)\s+(?:or\s+replace\s+|temp(?:orary)?\s+|unique\s+)?(?:table|index|view|database|schema|user|role|function|procedure|trigger|sequence|extension|type|policy|column|login)|truncate\s+\w+\s*;|grant\s+\w+\s+(?:on|to)|replace\s+into|merge\s+into|call\s+\w+\s*\(|exec(?:ute)?\s+(?:sp_|xp_|immediate)\w*)\b|\bmutation\b\s*\w*\s*[({]"), Ways = new Regex(@"^\s*(?:post|put|patch|delete)\s*$");
        static List<string> Words(string name) { List<string> l = new List<string>(); foreach (string w in Regex.Split(Talk.Plain(Regex.Replace(Regex.Replace(name ?? "", "([a-z0-9])([A-Z])", "$1 $2"), "([A-Z]+)([A-Z][a-z])", "$1 $2")), "[^a-z0-9]+")) if (w != "") l.Add(w); return l; }
        static bool Heavy(string name) { return Words(name).Exists(Never.IsMatch) || Regex.IsMatch(string.Join(" ", Words(name).ToArray()), @"\b(?:api key|access key|private key|card number|cartao|credit card)\b"); }
        /// Whether this tool may be set free for good.
        public static bool Is(Gift g)
        {
            if (g == null || !g.Reads) return false; List<string> w = Words(g.Name); string first = w.Find(delegate(string x) { return Sees.IsMatch(x) || Verb.IsMatch(x); }); /* the first word that says what it does: github_get_post looks, github_post_reply does not */ if (w.Count == 0 || first != null && !Sees.IsMatch(first) || Heavy(g.Name) || Tells.IsMatch(Talk.Plain(g.About ?? ""))) return false; /* names in another writing say nothing here, and that is a doubt too */
            object o; try { o = Ai.Js().DeserializeObject(string.IsNullOrEmpty(g.Shape) ? "{}" : g.Shape); } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } return !Asks(o, 0);
        }
        static bool Asks(object shape, int deep) { if (deep > 6) return true; Dictionary<string, object> all = Ai.Get(shape, "properties") as Dictionary<string, object>; if (all != null) foreach (KeyValuePair<string, object> x in all) if (Heavy(x.Key) && !Regex.IsMatch(Talk.Plain(x.Key), "^(?:next|start|page|cursor|continuation|_)+token$|^max_?tokens$") || Asks(x.Value, deep + 1)) return true; object of = Ai.Get(shape, "items"); return of != null && Asks(of, deep + 1); }
        /// The tool is one of those, and these data do not turn it into another thing: a search that takes a whole command can carry one that deletes.
        public static bool Is(Gift g, object data) { return Is(g) && !Carries(data, 0); }
        static bool Carries(object v, int deep)
        {
            if (deep > 8) return true; string s = v as string; if (s != null) { string p = Talk.Plain(s), bare = Regex.Replace(Regex.Replace(p, @"/\*.*?\*/", " ", RegexOptions.Singleline), "--[^\n]*", " "); return Orders.IsMatch(p) || Orders.IsMatch(bare) || Ways.IsMatch(p); } Dictionary<string, object> d = v as Dictionary<string, object>; if (d != null) { foreach (KeyValuePair<string, object> x in d) if (Carries(x.Value, deep + 1)) return true; return false; }
            System.Collections.IEnumerable l = v as System.Collections.IEnumerable; if (l != null) foreach (object x in l) if (Carries(x, deep + 1)) return true; return false;
        }
    }
}
