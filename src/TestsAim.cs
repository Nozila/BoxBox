using System;
using System.Collections.Generic;
using System.Threading;

namespace BoxBox
{
    /// What the agent presses, what it understands of what it is told to press, and what it answers. Sentences and screens are invented: the rules have to work for any.
    static partial class Tests
    {
        /// An old button of Windows whose click takes long, as the one that opens a box does: pressing it does not wait. The buttons here are never shown.
        static void Press_()
        {
            Check("o que é botão antigo do Windows, pelo tipo da janela", Hands.Old("Button") && Hands.Old("WindowsForms10.BUTTON.app.0.1a2b3c_r8_ad1") && !Hands.Old("ToolbarWindow32") && !Hands.Old("ButtonBar") && !Hands.Old("") && !Hands.Old(null));
            IntPtr button = IntPtr.Zero, field = IntPtr.Zero; ManualResetEvent made = new ManualResetEvent(false), hit = new ManualResetEvent(false), end = new ManualResetEvent(false); System.Windows.Forms.ApplicationContext loop = null; Thread t = new Thread(delegate()
            {
                using (System.Windows.Forms.Button b = new System.Windows.Forms.Button()) using (System.Windows.Forms.TextBox x = new System.Windows.Forms.TextBox()) { b.Click += delegate { hit.Set(); end.WaitOne(5000); }; b.CreateControl(); x.CreateControl(); button = b.Handle; field = x.Handle; loop = new System.Windows.Forms.ApplicationContext(); made.Set(); System.Windows.Forms.Application.Run(loop); }
            }); t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); made.WaitOne(10000); System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); bool? went = Hands.Knock(button); long ms = w.ElapsedMilliseconds; bool pressed = hit.WaitOne(5000); bool? other = Hands.Knock(field), none = Hands.Knock(IntPtr.Zero); end.Set(); loop.ExitThread();
            Check("apertar não espera o que o botão faz, e só vale para botão (" + ms + " ms)", went == true && pressed && ms < 1500 && other == null && none == null);
        }
        /// What a small AI says that was asked, in English, and the names it types.
        static void Gloss_()
        {
            Check("tradução que troca um nome ou um número não vale", Native.Fair("marca o dentista com a Dra. Pedreira", "marcar", "Schedule the dentist with Dr. Quarry") == null && Native.Fair("coloca 40 minutos no forno", "colocar", "Set the oven to 14 minutes") == null && Native.Fair("coloca 40 minutos no forno", "colocar", "Set the oven to 40 minutes") == "Set the oven to 40 minutes.");
            Check("tradução que fala do serviço, e não do pedido, também não", Native.Fair("para de tocar isso", "parar", "Finish the current task") == null && Native.Fair("marca essa tarefa como feita", "marcar", "Mark the task as done") == "Mark the task as done.");
            Check("nome do pedido é digitado como foi dito", Native.Spelled("vê o tempo em Serra Bonita", "escrever 2 \"Cidade\" | Serra Bonite\ntecla enter") == "escrever 2 \"Cidade\" | Serra Bonita\ntecla enter" && Native.Spelled("chama a Marina e o Marino", "escrever - | Marino") == "escrever - | Marino" && Native.Spelled("troca Marina por outra", "escrever - | Marine") == "escrever - | Marine" && Native.Spelled("avisa a Marina que eu chego", "escrever - | Eu chegou") == "escrever - | Eu chegou" && Native.Spelled("x", null) == null);
        }
        /// Things one under the other, each 200 wide and 40 high: the first in the middle of (200,120), the next in (200,220) and so on.
        static Sight Rows__(params string[] things) { Sight w = Screen_.Of("horta.exe", "Horta", things); w.Width = w.Height = 1000; for (int i = 0; i < w.Spots.Count; i++) { Spot s = w.Spots[i]; s.X = 100; s.Y = 100 + 100 * i; s.W = 200; s.H = 40; } return w; }
        static string Click_(string act, int x, int y, Sight w) { return new Native().Lines("<think>x</think>\nAction: " + act + "\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"click\", \"coordinate\": [" + x + "," + y + "]}}</tool_call>", act, w); }
        /// What it says it clicks, what it is for, and the point: which of them is worth.
        static void Aim_()
        {
            Sight w = Rows__("opção:Regar cedo", "opção:Regar tarde", "botão:Salvar", "botão:Fotos e vídeos"); string a = Click_("Click the Save button to store the current “Regar tarde” selection.", 200, 320, w), b = Click_("Click the button to confirm “Regar cedo”.", 200, 320, w), c = Click_("Click the Save button.", 200, 120, w), d = Click_("Click “Regar tarde” and then save.", 200, 320, w), e = Click_("Select an option to use “Regar cedo”.", 900, 900, w), f = Click_("Click \"Fotos e vídeos\".", 200, 120, w), g = Click_("Go to Salvar.", 900, 900, w);
            Check("clica no que disse que ia clicar, e não no que disse para quê (" + a + " / " + b + ")", a == "clicar 3 \"Salvar\"" && b == a); Check("o nome em outra língua também é nome (" + c + ")", c == a); Check("o que vem depois não muda o clique (" + d + ")", d == "clicar 2 \"Regar tarde\""); Check("sem nada no ponto, vale o nome que sobrou (" + e + " / " + g + ")", e == "clicar 1 \"Regar cedo\"" && g == a); Check("nome entre aspas não é cortado (" + f + ")", f == "clicar 4 \"Fotos e vídeos\""); Check("sem para quê, a frase fica inteira", Native.Head("Click “Ir para casa and back”.") == "Click “Ir para casa and back”." && Native.Head("Go to the settings page.") == "Go to the settings page." && Native.Head("Click the sofa in andar 2.") == "Click the sofa in andar 2." && Native.Head(null) == "");
        }
        static byte[] Paper_(bool words) { using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(600, 600)) using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) using (System.IO.MemoryStream m = new System.IO.MemoryStream()) { g.Clear(System.Drawing.Color.FromArgb(240, 240, 240)); if (words) for (int i = 0; i < 600; i += 9) g.FillRectangle(System.Drawing.Brushes.Black, i, 440, 4, 20); b.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); return m.ToArray(); } }
        /// A click where nothing answers asks where to click, and boxes are among the answers.
        static void Dead_()
        {
            Sight w = Rows__("botão:Voltar", "texto:Mangueira", "caixa:Aviso de chuva", "caixa:Aviso de geada", "botão:Testar"); w.Spots[2].Mark = "marcada"; w.Spots[3].Mark = "desmarcada"; List<string> off = Native.Ways("desliga o aviso de chuva", w, delegate { return false; }), on = Native.Ways("liga o aviso de geada", w, delegate { return false; }); Check("caixas também são caminho, menos as que já estão como pedido (" + string.Join(",", off.ToArray()) + " / " + string.Join(",", on.ToArray()) + ")", string.Join(",", off.ToArray()) == "Testar,Aviso de chuva" && string.Join(",", on.ToArray()) == "Testar,Aviso de geada");
            Check("sabe quando não há nada no ponto da imagem", Native.Blank(Paper_(true), 500, 200) && !Native.Blank(Paper_(true), 500, 750) && !Native.Blank(null, 5, 5) && !Native.Blank(new byte[] { 1, 2 }, 5, 5));
            Func<List<object>, string> asked = Native.Ask; Func<string, string, string, string> think = Inquiry.Think; int y = 200, times = 0; try
            {
                Native.Ask = delegate { return "<think>x</think>\nAction: Click the hose area.\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"click\", \"coordinate\": [800," + y + "]}}</tool_call>"; }; Inquiry.Think = delegate { times++; return "{\"item\":\"Aviso de chuva\"}"; }; Func<Native, string, string, string> go = delegate(Native n, string q, string note) { return n.Found(q, w, n.Next(q, w, Paper_(true), note), note, delegate { return false; }); };
                string empty = go(new Native(), "desliga o aviso de chuva", null); y = 750; Native two = new Native(); string first = go(two, "desliga o aviso de chuva", null), again = go(two, "desliga o aviso de chuva", "nada mudou na tela"); int had = times; y = 200; string drawn = go(new Native(), "pinta o fundo do canteiro", null);
                Check("ponto vazio pergunta na hora; onde há algo, só depois que não deu em nada (" + empty + " / " + first + " / " + again + ")", empty == "clicar \"Aviso de chuva\"" && first.StartsWith("ponto 800 750") && again == empty && had == 2); Check("em desenho o lugar vazio vale (" + drawn + ")", drawn.StartsWith("ponto 800 200") && times == had);
            } finally { Native.Ask = asked; Inquiry.Think = think; }
        }
        /// What is finished without another look, and what is held back once.
        static void Finish_()
        {
            Predicate<string> none = delegate { return false; }; Sight w = Rows__("opção:Entrega de manhã", "opção:Entrega à noite", "botão:Salvar"); w.Spots[0].Mark = "selecionada"; w.Spots[1].Mark = "desmarcada";
            Check("a opção pedida já está escolhida: salva sem olhar de novo", Wits.Keeps("quero a entrega de manhã", "Entrega de manhã", w, none) == "Salvar"); Check("não salva a opção que não é a pedida, nem quando não dá para saber", Wits.Keeps("quero a entrega à noite", "Entrega de manhã", w, none) == null && Wits.Keeps("muda a entrega", "Entrega de manhã", w, none) == null && Wits.Keeps("quero a entrega de manhã sem salvar", "Entrega de manhã", w, none) == null && Wits.Keeps("quero a entrega de manhã", "Entrega de manhã", w, delegate { return true; }) == null);
            Check("botão que apaga, para quem não pediu para apagar", Wits.Ruins("põe a Rita no turno do Caio", "Excluir turno") != null && Wits.Ruins("tira o Caio do turno", "Excluir turno") == null && Wits.Ruins("não quero mais esse turno", "Excluir turno") == null && Wits.Ruins("põe a Rita no turno do Caio", "Trocar turno") == null && Wits.Ruins("x", null) == null);
            string start = "Janela: horta.exe - Mudas\n1 texto Cerca fechada\n2 botão Reabrir cerca", now = "Janela: horta.exe - Mudas\n1 texto Cerca reaberta\n2 botão Voltar", past = "clicar 2 \"Reabrir cerca\"", told = Wits.Told("fechei a cerca, abre ela de novo", past, start, now), plain = Wits.Told("abre a cerca", past, start, now); Check("abrir de novo é reabrir (" + told + ")", told == "Cerca reaberta" && plain == null);
        }
        /// Yes or no with a "que" in the middle, the one that comes next in a list, and an answer in the wrong language.
        static void Reply_()
        {
            Check("um que no meio não tira o sim ou não", Wits.Closed("vocês aceitam muda que veio de outro viveiro?") && Wits.Closed("tenho que levar luva?") && !Wits.Closed("que horas fecha a horta?") && !Wits.Closed("o que falta plantar?") && !Wits.Closed("em que canteiro fica a salsa?"));
            string list = "Janela: feira.exe - Barracas\n1 item 1. Dona Iara, queijo\n2 item 2. Seu Nilo, mel\n3 item 3. Tati, pães"; Check("a linha seguinte responde quem vem depois", !Wits.Astray("quem fica logo depois do Seu Nilo?", "3 item 3. Tati, pães", "2 item 2. Seu Nilo, mel", list) && Wits.Astray("quem fica logo depois do Seu Nilo?", "1. Dona Iara, queijo", "2 item 2. Seu Nilo, mel", list) && Wits.Astray("o que o Seu Nilo vende?", "3. Tati, pães", "2 item 2. Seu Nilo, mel", list)); Check("a resposta não leva o número da linha", Wits.Row_("3 item 3. Tati, pães", list) == "3. Tati, pães" && Wits.Row_("1 item no carrinho", list) == "1 item no carrinho");
            string shop = "Janela: loja.exe - Trocas\n1 texto Peças usadas não têm troca\n2 texto Jogo: The Last Garden"; Check("sabe quando responderam em inglês", Wits.Foreign("vocês trocam peça usada?", "Used pieces are not exchangeable.", shop) && Wits.Foreign("vocês trocam peça usada?", "Yes — it is in the list.", shop) && !Wits.Foreign("vocês trocam peça usada?", "Não, peça usada não tem troca.", shop) && !Wits.Foreign("qual o jogo?", "The Last Garden", shop) && !Wits.Foreign("is the shop open?", "It is open.", shop) && !Wits.Foreign("how many pieces?", "There are 3 pieces.", shop) && !Wits.Foreign("x", "", shop));
            Func<List<object>, string> asked = Native.Ask; Func<string, string, string, string> think = Inquiry.Think; try
            {
                Native.Ask = delegate { return "<think>Used pieces are not exchangeable.</think>\nAction: Finish.\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"terminate\", \"status\": \"success\", \"msg_to_user\": \"No, used pieces are not exchangeable.\"}}</tool_call>"; }; Inquiry.Think = delegate { return "{\"linha\":\"texto Peças usadas não têm troca\",\"resposta\":\"Não, peças usadas não têm troca.\",\"achou\":true}"; }; Sight w = Screen_.Of("loja.exe", "Trocas", "texto:Peças usadas não têm troca", "botão:Voltar", "botão:Ajuda"); Native n = new Native(); string q = "vocês trocam peça usada?", got = n.Found(q, w, n.Next(q, w, null, null), null, delegate { return false; }); Check("resposta em inglês volta em português (" + got + ")", got == "pronto Não, peças usadas não têm troca.");
            } finally { Native.Ask = asked; Inquiry.Think = think; }
        }
        /// The answers that take a sum: who chooses the numbers is the AI, who does it is the program.
        static void Reckon_()
        {
            string trip = "Janela: passeio.exe - Passeio ao sítio\n1 texto Convidados: 30\n2 texto Vão: 17\n3 texto 5 desistiram\n4 texto Saída às 08:30 do dia 12/4\n5 botão Avisar", q = "quantos convidados ainda não disseram nada?"; List<object[]> l = Wits.Figures_(trip); Check("números da tela com o nome de cada um: " + string.Join(";", l.ConvertAll<string>(delegate(object[] o) { return (string)o[0]; }).ToArray()), l.Count == 3 && (decimal)l[0][1] == 30 && (decimal)l[2][1] == 5 && (string)l[2][0] == "5 desistiram");
            List<object[]> cash = Wits.Figures_("Janela: x\n1 item Adubo, R$ 1.250,50\n2 item Regador, R$ 49,50\n3 texto Peso 12 kg\n4 item 3. Vaso, tamanho 2"); Check("dinheiro e medida (" + cash.Count + ")", cash.Count == 4 && (string)cash[0][2] == "R$" && (decimal)cash[0][1] == 1250.5m && ((string)cash[0][0]).StartsWith("Adubo") && (string)cash[2][2] == "kg" && (decimal)cash[3][1] == 2); Check("medidas diferentes não se somam", Wits.Sum("soma", null, new List<object[]> { new object[] { "a", 2m, "kg" }, new object[] { "b", 3m, "" } }) == null && Wits.Sum("diferença", new object[] { "a", 2m, "" }, new List<object[]> { new object[] { "b", 3m, "" } }) == null && Wits.Sum("soma", null, new List<object[]> { new object[] { "a", 2m, "kg" }, new object[] { "b", 3m, "kg" } }) == "5 kg (2 kg + 3 kg)");
            Check("sabe quando pede conta", Wits.Reckons(q) && Wits.Reckons("quanto deu tudo ao todo?") && Wits.Reckons("quantos pontos a mais ela fez?") && !Wits.Reckons("quantos convidados vão?") && !Wits.Reckons("que horas falta para sair?") && !Runner.Plainly(q));
            Func<string, string, string, string> think = Inquiry.Think; string says = "{\"conta\":\"diferença\",\"inteiro\":\"Convidados 30\",\"parte1\":\"Vão 17\",\"parte2\":\"5 desistiram\",\"parte3\":\"nenhum\",\"parte4\":\"nenhum\"}"; int asked = 0; try
            {
                Inquiry.Think = delegate { asked++; return says; }; string got = Wits.Reckon(q, "5", trip), seen = Runner.Seen(q, trip); Check("a conta é do programa (" + got + ")", got == "8 (30 − 17 − 5)" && seen == got); says = says.Replace("Convidados 30", "nenhum"); Check("sem conta que feche, um número solto não basta, e outro número passa", Wits.Reckon(q, "5", trip) == "" && Wits.Reckon(q, "8", trip) == null); says = says.Replace("diferença", "nenhuma"); Check("quem diz que a tela já responde é ouvido", Wits.Reckon(q, "5", trip) == null);
                int had = asked; Check("não pergunta quando a tela já diz, nem quando fala de outra coisa", Wits.Reckon(q, "8", trip + "\n6 texto Faltam responder: 8") == null && Wits.Reckon("quantos litros ainda não usei?", "5", trip) == null && Wits.Reckon("quantos convidados vão?", "17", trip) == null && asked == had);
            } finally { Inquiry.Think = think; }
        }
        /// The other ways of sending the picture, that only the measurements turn on: a point of the part that was sent is that point of the screen.
        static void Crop_()
        {
            Func<bool, byte[]> draw = delegate(bool more) { using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(1000, 1000)) using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) using (System.IO.MemoryStream m = new System.IO.MemoryStream()) { g.Clear(System.Drawing.Color.LightGray); g.FillRectangle(System.Drawing.Brushes.White, 100, 0, 600, 800); g.FillRectangle(System.Drawing.Brushes.Black, 200, 100, 300, 300); if (more) g.FillRectangle(System.Drawing.Brushes.Red, 220, 700, 60, 40); b.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); return m.ToArray(); } };
            Sight w = Rows__("botão:Regar", "botão:Podar"); w.Left = 100; w.Width = 600; w.Height = 800; w.Frame = new int[] { 0, 0, 1000, 1000 }; byte[] one = draw(false), two = draw(true); double[] at = null; string trial = Native.Trial; Func<List<object>, string> asked = Native.Ask; Func<string> tell = delegate { return at_(at); }; try
            {
                Native.Trial = ""; Check("sem a chave a imagem vai inteira", object.ReferenceEquals(Native.Part(one, null, w, out at), one) && at == null); Native.Trial = "janela"; byte[] cut = Native.Part(one, null, w, out at); Check("só a janela (" + tell() + ")", at != null && Math.Abs(at[0] - 84) < 3 && Math.Abs(at[2] - 632) < 4 && at[1] == 0 && cut.Length > 0); Native.Trial = "margem"; Native.Part(one, null, w, out at); Check("sem as margens (" + tell() + ")", at != null && Math.Abs(at[0] - 184) < 6 && Math.Abs(at[1] - 84) < 6 && Math.Abs(at[2] - 332) < 12); Native.Trial = "mudou"; Native.Part(two, one, w, out at); Check("só o que mudou, com espaço em volta (" + tell() + ")", at != null && at[0] < 220 && at[0] + at[2] > 280 && at[1] < 700 && at[1] + at[3] > 740 && at[2] < 500); Native.Part(one, one, w, out at); Check("nada mudou: vai inteira (" + tell() + ")", at == null);
                List<object> sent = null; Native.Ask = delegate(List<object> m) { sent = m; return "<think>x</think>\nAction: Click it.\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"click\", \"coordinate\": [183,274]}}</tool_call>"; }; Native.Trial = "janela,ultima"; Native n = new Native(); string line = null; for (int i = 0; i < 4; i++) line = n.Next("poda a roseira", w, one, null); Check("o ponto na parte é o ponto na tela, e só a última imagem vai (" + line + ", " + (sent == null ? 0 : sent.Count) + ")", line == "clicar 2 \"Podar\"" && sent.Count == 2);
            } finally { Native.Trial = trial; Native.Ask = asked; }
        }
        static string at_(double[] v) { return v == null ? "inteira" : string.Join(" ", Array.ConvertAll<double, string>(v, delegate(double d) { return d.ToString("0"); })); }




    }
}
