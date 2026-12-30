using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// The AIs somebody can choose: what each refusal says, which one suits a computer, what is known of each, and the agents made by others.
    static partial class Tests
    {
        static void Refusals_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<bool> playing = Motor.Playing; DateTime now = new DateTime(2026, 12, 29, 15, 0, 0); try
            {
                Bill.Clock = delegate { return now; }; Motor.Playing = delegate { return false; }; Ai.Use(dir); Relief.Working = null;
                Func<string, int, string, string> why = delegate(string maker, int code, string body) { AiError e = Quota.Judge(maker, code, body, null); Quota.Heard = null; return e.Code + " " + Relief.Why(e); };
                Check("chave errada", why("groq", 401, "") == "401 key" && why("gemini", 400, "{\"error\":{\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}") == "401 key" && why("openai", 403, "{}") == "403 key");
                Check("modelo que saiu do catálogo, nas palavras de cada serviço", why("openai", 404, "{\"error\":{\"code\":\"model_not_found\"}}") == "404 gone" && why("groq", 400, "{\"error\":{\"code\":\"model_decommissioned\"}}") == "404 gone" && why("openrouter", 400, "{\"error\":{\"message\":\"lua/x is not a valid model ID\"}}") == "404 gone" && why("openrouter", 400, "{\"error\":{\"message\":\"bad request\"}}") == "400 down");
                Check("modelo que existe e não usa ferramentas é pedido de novo sem elas", why("openrouter", 404, "{\"error\":{\"message\":\"No endpoints found that support tool use\"}}").StartsWith("400"));
                Check("conta sem direito ao modelo", why("opencode-go", 403, "{\"error\":\"OpenCode Go subscription required.\"}") == "-13 plan" && why("gemini", 400, "User location is not supported for the API use.") == "-13 plan" && why("openrouter", 404, "No endpoints available matching your guardrail restrictions and data policy") == "-13 plan");
                Check("teto da chave é falta de crédito, e pedido recusado não é chave errada", why("openrouter", 403, "{\"error\":{\"code\":403,\"message\":\"x\",\"metadata\":{\"limit_source\":\"key\"}}}") == "402 day" && why("openrouter", 403, "{\"error\":{\"code\":403,\"metadata\":{\"reasons\":[\"x\"]}}}") == "-14 rules" && Relief.Until(new AiError(-14), 1, 0, now) == null);
                AiError day = new AiError(429) { Daily = true, Pause = 3 * 3600, Who = "groq" }; Check("cota do dia diz a hora em que volta e o que fazer: " + day.Say, day.Say.Contains("limite de hoje") && day.Say.Contains("18:00") && day.Say.Contains("fila") && AiError.Is(day.Say) == false && new AiError(429) { Who = "groq" }.Say.Contains("daqui a pouco"));
                AiError gone = new AiError(404) { Who = "groq", Which = "lua-9b" }; Check("o modelo que saiu é dito pelo nome: " + gone.Say, gone.Say.Contains("lua-9b") && gone.Say.Contains("Escolha outro")); Check("chave da assinatura no serviço errado", new AiError(401) { Who = "opencode" }.Say.Contains("OpenCode Go") && !new AiError(401) { Who = "groq" }.Say.Contains("OpenCode"));
                using (Server_ s = new Server_())
                {
                    Other.Fake = s.At; Thinker.Keep("groq", "k"); Dictionary<string, string> says = new Dictionary<string, string>(); int asked = 0; s.Answer = delegate(string path, string body) { asked++; foreach (KeyValuePair<string, string> p in says) if (body.Contains("\"model\":\"" + p.Key + "\"")) return p.Value; return "!404"; }; Action<string[]> line = delegate(string[] keys) { Relief.Forget(); Bill.Edit(delegate(Bill b) { b.List.Clear(); b.Rests.Clear(); }); Thinker.Edit(delegate(Thinker t) { t.Rules = new Swap(); t.Bounds.Clear(); List<Place> l = new List<Place>(); foreach (string k in keys) l.Add(new Place(k.Substring(0, k.IndexOf('/')), k.Substring(k.IndexOf('/') + 1))); t.Line(l); }); asked = 0; }; int code;
                    says["b"] = Said_("sou o b"); foreach (string[] x in new string[][] { new string[] { "!401", "chave" }, new string[] { "!404{\"error\":{\"message\":\"model a does not exist\"}}", "não tem mais" }, new string[] { "!402", "crédito" }, new string[] { "{\"error\":{\"code\":502,\"message\":\"fora\"}}", "não respondeu" }, new string[] { "{\"choices\":[{\"error\":{\"code\":429,\"message\":\"Rate limit exceeded: free-models-per-day\"}}]}", "limite de hoje" } }) { says["a"] = x[0]; line(new string[] { "groq/a", "groq/b" }); string got = Ask_("oi", out code); Check("o pedido passa para a próxima e a pessoa sabe por quê (" + x[1] + "): " + Ai.Stood, got == "sou o b" && asked == 2 && Ai.Stood != null && Ai.Stood.Contains(x[1]) && Ai.Stood.Contains("reserva")); }
                    says["a"] = "!401"; line(new string[] { "groq/a", "ollama/c" }); says["c"] = Said_("daqui"); Thinker.Edit(delegate(Thinker t) { t.Rules.Down = false; }); Check("chave errada, com a troca desligada: nenhuma IA daqui trabalha escondida", Ask_("oi", out code) == null && code == 401 && asked == 1);
                    line(new string[] { "groq/a", "groq/b" }); Ask_("oi", out code); Check("chave recusada não é tentada a cada pedido", Relief.Of("groq/a") != null && Relief.Of("groq/a").Why == "key" && Relief.Of("groq/a").Until == Store.Stamp(now.AddHours(1))); Thinker.Keep("groq", "outra"); Check("e a chave nova chama ela de volta", Relief.Of("groq/a") == null);
                    line(new string[] { "groq/a", "groq/b", "ollama/c" }); Thinker.Edit(delegate(Thinker t) { t.Bounds["groq/b"] = new Bound { Tokens = 5000 }; t.Rules.Agent = "groq/b"; t.Trade("groq/b", new Place("groq", "novo")); }); List<Place> l_ = Thinker.Now.Seats(); Check("trocar o modelo guarda o lugar, o teto e a escolha", l_.Count == 3 && l_[1].Key == "groq/novo" && Thinker.Now.Bound("groq/novo").Tokens == 5000 && Thinker.Now.Rules.Agent == "groq/novo" && !Thinker.Now.Bounds.ContainsKey("groq/b"));
                    Thinker.Edit(delegate(Thinker t) { t.Bounds["groq/novo"].Eyes = true; t.Trade("groq/novo", new Place("ollama", "d")); }); Check("permissão de ver imagem não passa para outro serviço", !Thinker.Now.Bound("ollama/d").Eyes); line(new string[] { "groq/a" }); Check("o recado de falha não vira assunto da conversa", AiError.Is(new AiError(429) { Daily = true, Pause = 60, Who = "groq" }.Say) && AiError.Is(new AiError(404) { Which = "a", Who = "groq" }.Say) && AiError.Is(new AiError(503) { Who = "groq" }.Say) && !AiError.Is("O Groq é uma empresa."));
                }
            }
            finally { Bill.Clock = delegate { return DateTime.Now; }; Motor.Playing = playing; Other.Fake = null; Ai.Stood = null; Quota.Heard = null; Ai.Use(Path.Combine(Path.GetTempPath(), "boxbox-nada")); Wipe(dir); }
        }
    }
}
