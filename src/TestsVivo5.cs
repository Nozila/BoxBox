using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// What the agent may do without asking, what it can undo, and what it waits for.
    static partial class Tests
    {
        static Gift Tool_(string name, string about, bool reads, params string[] asks) { Dictionary<string, object> p = Ai.Map(); foreach (string x in asks) p[x] = Ai.Map("type", "string"); return new Gift { Name = name, About = about, Reads = reads, Shape = Ai.Js().Serialize(Ai.Map("type", "object", "properties", p)) }; }
        static void Vivo5_() { Calm_(); }
        /// "Always" for the tools of others: only for what just looks, whatever the tool says about itself.
        static void Calm_()
        {
            Table("“sempre” só para a ferramenta que consulta", new string[] { "search_docs|Search the documentation|sim", "github_get_post|Returns a post|sim", "listMessages|Lists messages sent by a person|sim", "eco|Repete|sim", "ver_agenda|Mostra os compromissos|sim", "send_message|Search|não", "sendEmail|Sends an email|não", "post_reply|x|não", "gmail_delete_thread|x|não", "apagarTudo|x|não", "buy_item|x|não", "orders|Places the order. Pays with the saved card|não", "helper|Looks at the list and deletes the old ones|não", "get_password|Reads a password|não", "run_query|Runs a query|não", "execute_sql|x|não", "發送|x|não", "list_orders|Lists the orders|sim" }, delegate(string x) { string[] c = x.Split('|'); return Calm.Is(Tool_(c[0], c[1], true)) ? "sim" : "não"; });
            Check("quem não diz que só consulta nunca ganha o sempre", !Calm.Is(Tool_("search_docs", "Search", false)) && !Calm.Is(null)); Check("nem a que pede senha ou cartão", !Calm.Is(Tool_("list_files", "Lists", true, "user", "password")) && !Calm.Is(Tool_("list_files", "Lists", true, "cardNumber")) && Calm.Is(Tool_("list_files", "Lists", true, "pageToken", "folder")));
            Check("a que recebe um comando inteiro nunca ganha o sempre", !Calm.Is(Tool_("query", "Query the database", true, "sql"))); Gift q = Tool_("query", "Query the database", true, "text"); Table("o mesmo pedido com dados que mudam algo volta a perguntar", new string[] { "select * from jogos|sim", "DELETE FROM jogos|não", "select 1; drop table jogos|não", "de/**/lete x|sim", "delete/**/from jogos|não", "update jogos set nota = 1|não", "how to create a game|sim", "DELETE|não", "mutation { apaga }|não", "mutation Troca($a: Int) { x }|não" }, delegate(string x) { return Calm.Is(q, Ai.Map("a", Ai.Map("b", new object[] { x }))) ? "sim" : "não"; });
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-calma-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(dir); try
            {
                Ai.Use(dir); Plug p = new Plug { Name = "Carta", Id = "carta", Url = "http://127.0.0.1:9/mcp" }; p.Gifts.Add(Tool_("send_mail", "Sends", true, "to")); p.Gifts.Add(Tool_("search_mail", "Search", true, "text")); p.Gifts[0].Free = true; /* set free by an older version */ Plugs.Add(p); DateTime now = DateTime.Now; Diary d = new Diary(); Around a = Near_(d, now); Kit k = new Kit(a, "teste");
                string r = k.Run("ext_carta_send_mail", Ai.Map("to", "ana@exemplo.com")); Check("liberada por uma versão antiga, a que envia pergunta do mesmo jeito, sem oferecer sempre", r.StartsWith("Esperando") && k.Waiting.Contains("ana@exemplo.com") && !k.Waiting.Contains("sempre”") && Plugs.Each(d.Wish) && !Plugs.Once(d.Wish));
                Plugs.Set("carta", delegate(Plug x) { x.Gifts[0].Free = false; }); d.Heard(false, k.Waiting, now); Reply y = Plugs.Answer("pode fazer sempre", d, a); Check("“sempre” dito para ela vale só desta vez, e é dito", y != null && y.Later != null && y.Text.Contains("Só desta vez") && !Plugs.All[0].Gifts[0].Free && d.Wish == null);
                k = new Kit(a, "teste"); k.Run("ext_carta_search_mail", Ai.Map("text", "nota")); Check("a que só procura oferece o sempre", k.Waiting.Contains("“pode fazer sempre”") && !Plugs.Each(d.Wish)); d.Heard(false, k.Waiting, now); Plugs.Answer("pode fazer sempre", d, a); Check("e fica liberada", Plugs.All[0].Gifts[1].Free && d.Wish == null);
                k = new Kit(a, "teste"); k.Run("ext_carta_search_mail", Ai.Map("text", "delete from cartas")); Check("liberada, mas com um comando que apaga: pergunta", k.Waiting != null && !k.Waiting.Contains("sempre”") && Plugs.Each(d.Wish));
            }
            finally { Plugs.Sweep(0); Wipe(dir); }
        }
    }
}
