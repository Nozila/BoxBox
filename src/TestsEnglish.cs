using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    static partial class Tests
    {
        /// The program in English: every text has its pair, and what is asked in English does the same as in Portuguese.
        static void English_()
        {
            Dictionary<string, string> all = Lang.Load(); Check("há textos em inglês", all.Count > 3000); List<string> odd = new List<string>(); foreach (KeyValuePair<string, string> p in all) { if (p.Value.Trim() == "" && p.Key.Trim() != "" || p.Key.EndsWith(" ") != p.Value.EndsWith(" ") && p.Key.Trim().Length > 3 && p.Value != "" && p.Key.EndsWith(" ")) odd.Add(p.Key); } Check("nenhum par vazio nem colado na palavra seguinte" + (odd.Count == 0 ? "" : ": " + string.Join(" / ", odd.GetRange(0, Math.Min(8, odd.Count)).ToArray())), odd.Count == 0);
            Lang.Use("en"); try
            {
                Table("pedidos em inglês", new string[] {
                    "What time is it?|que horas são", "Remind me to call mom tomorrow at 5|me lembra de call mom amanhã às 5:00", "remind me in 10 minutes to stretch|me lembra de stretch em 10 minutos", "Set a timer for ten minutes|timer de 10 minutos", "set a timer for half an hour|timer de 30 minutos", "wake me up at 7 am tomorrow|me acorda às 7:00 amanhã", "set an alarm for 6:30|alarme às 6:30",
                    "Add milk and eggs to the shopping list|põe milk e eggs na lista", "remove milk from the list|tira milk da lista", "what's on my shopping list?|lê a lista de compras", "I spent $40 on uber|gastei 40 reais no uber", "I paid 12.50 for lunch|gastei 12.50 reais no lunch", "how much did I spend this month?|quanto gastei esse mês", "how much did I spend on food this week|quanto gastei com food essa semana", "my budget is $1,500|meu orçamento é 1,500 reais",
                    "note that the cable is 2 m|anota the cable is 2 m", "remember that my card has 6 GB|lembra que my card has 6 GB", "I promised to send the report on Friday|fiquei de send the report sexta", "schedule dentist on Tuesday at 3pm|marca dentist terça às 15:00", "what do I have tomorrow?|minha agenda de amanhã",
                    "what's my fps|quantos fps", "what's holding back the game?|o que está segurando o jogo", "how hot is the gpu?|temperatura da placa", "turn off the keyboard|desliga o teclado", "turn the overlay on|liga o overlay", "fans to max|ventoinha no máximo", "how long have I played Hades|quanto joguei Hades",
                    "what's the weather in Boston tomorrow|clima em Boston amanhã", "how much is the dollar|quanto está dólar", "let me know when the dollar goes above 6|me avisa quando o dólar passar de 6", "every day at 8 am tell me the weather|todo dia às 8:00 tell me the weather", "every monday and friday at 9 am organize my downloads|toda segunda e sexta às 9:00 organize my downloads",
                    "15% of 340|15% de 340", "what's 12 times 8|12 vezes 8", "10 miles to km|10 milhas em km", "translate good night to spanish|traduz good night para espanhol", "what did we talk about the trip|o que a gente falou sobre the trip", "organize my downloads by date|organiza os downloads por data",
                    "Open Steam|abre Steam", "please open discord|abre discord", "open steam and show my friends list|nada", "try again|tenta de novo", "I already have Steam installed|eu já tenho Steam instalado", "yes|sim", "Stop.|para", "why is the sky blue?|nada" }, English.Turn);
                Table("horários em inglês", new string[] { "tonight at 8|hoje às 20:00", "at 9 in the evening|às 21:00", "tomorrow morning|amanhã às 9:00 da manhã", "friday at noon|sexta às 12:00", "quarter to 8|às 7:45", "in an hour and a half|em 90 minutos", "the day after tomorrow at 10|depois de amanhã às 10:00", "December 30 at 4pm|dia 30/12 às 16:00", "in two weeks|em 14 dias" }, English.Time);
                Diary d = new Diary(); Around a = new Around(); a.Now = new DateTime(2026, 12, 23, 10, 0, 0); a.Config = new Config(); a.Stats = Ui.Example(true); a.Games = new Dictionary<string, GameInfo>(); a.Falls = new List<Failure>(); Func<string, string> say = delegate(string s) { return Brain.Answer(s, d, a).Text; };
                string t = say("Add milk and eggs to the list"); Check("lista em inglês: " + t, d.Missing.Count == 2 && d.Missing[0].Name == "Milk"); t = say("I spent $40 on uber"); Check("gasto em inglês: " + t, d.Money.Count == 1 && d.Money[0].Value == 40 && d.Money[0].Group == "Transporte"); t = say("I spent $1,234.50 on rent"); Check("valor com vírgula de milhar: " + t, d.Money.Count == 2 && d.Money[1].Value == 1234.5m); t = say("remind me to call mom tomorrow at 5 pm"); Check("lembrete em inglês: " + t, d.Marks.Count == 1 && Store.Time(d.Marks[0].At) == new DateTime(2026, 12, 24, 17, 0, 0)); t = say("every day at 8 am tell me the weather in Boston"); Check("tarefa em inglês: " + t, d.Chores.Count == 1 && d.Chores[0].At == 480 && d.Chores[0].Text == "Tell me the weather in Boston");
                List<string> pt = new List<string>(); foreach (string q in new string[] { "help", "what time is it", "what's my fps", "what's holding back the game", "temperature", "how much ram is free", "what's on my list", "how much did I spend this month", "my reminders", "my tasks", "turn off the keyboard", "status", "15% of 340", "why is the sky blue" }) { string r = say(q); if (Regex.IsMatch(r, "[ãõçáéíóúâêô]| (?:de|para|com|não|você|jogo|está) ")) pt.Add(q + " = " + r); } Check("respostas sem português no meio" + (pt.Count == 0 ? "" : ": " + string.Join(" // ", pt.ToArray())), pt.Count == 0);
                Check("pedido composto e pesquisa vão para quem faz", English.Acts("open steam and show my friends list") && English.Research("search the web for companies that give free samples, group them and send me the list") && !English.Research("open steam")); Check("a IA é mandada escrever em inglês, menos na tradução", English.System_("Fale português do Brasil.").Contains("Fale inglês") && English.System_("Você é um tradutor. x") == "Você é um tradutor. x");
            }
            finally { Lang.Use("pt"); }
            Check("de volta ao português, nada muda", Lang.T("Anotado: ") == "Anotado: " && Talk.Money(1234.5m) == "R$ 1.234,50"); Table("língua escolhida", new string[] { "en|en", "pt|pt", "auto|auto", "xx|nada", "|nada" }, delegate(string s) { Config c = new Config(); c.Language = s; c.Repair(); return c.Language; });
        }
    }
}
