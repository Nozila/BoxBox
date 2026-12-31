using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

namespace BoxBox
{
    static partial class Tests
    {
        /// Every sentence written in the code of these classes, read from the program itself and not from a list that somebody has to remember to update.
        static List<string> Said_(params Type[] all)
        {
            OpCode[] one = new OpCode[256], two = new OpCode[256]; foreach (FieldInfo f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)) { OpCode o = (OpCode)f.GetValue(null); int v = (ushort)o.Value; if (o.Size == 1) one[v] = o; else two[v & 255] = o; }
            List<string> l = new List<string>(); Stack<Type> left = new Stack<Type>(all); const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly; while (left.Count > 0)
            {
                Type t = left.Pop(); foreach (Type n in t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)) left.Push(n); List<MethodBase> ms = new List<MethodBase>(t.GetMethods(any)); ms.AddRange(t.GetConstructors(any)); foreach (MethodBase m in ms)
                {
                    MethodBody body = m.GetMethodBody(); if (body == null) continue; byte[] b = body.GetILAsByteArray(); for (int i = 0; i < b.Length; )
                    {
                        OpCode o = b[i] == 0xFE ? two[b[++i]] : one[b[i]]; i++; switch (o.OperandType)
                        {
                            case OperandType.InlineNone: break; case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: i++; break; case OperandType.InlineVar: i += 2; break; case OperandType.InlineI8: case OperandType.InlineR: i += 8; break;
                            case OperandType.InlineSwitch: i += 4 + 4 * BitConverter.ToInt32(b, i); break; case OperandType.InlineString: l.Add(m.Module.ResolveString(BitConverter.ToInt32(b, i))); i += 4; break; default: i += 4; break;
                        }
                    }
                }
            }
            return l;
        }
        static void Inner_()
        {
            Pacing_(); Ledge_(); { List<int[]> f_ = Hands.Fatter(new List<int[]> { new int[] { 100, 50, 300, 50 } }, 2), g_ = Hands.Fatter(new List<int[]> { new int[] { 100, 50, 300, 50 } }, 10); int up = 0, low = 0; foreach (int[] l in f_) { up = Math.Min(up, l[1] - 50); low = Math.Max(low, l[3] - 50); } Check("pincel que não chega à largura passa de novo dos lados, sem sair do que foi planejado", f_.Count == 4 && g_.Count == 8 && up == -2 && low == 2 && g_.TrueForAll(delegate(int[] l) { return Math.Abs(l[1] - 50) <= 10 && Math.Abs(l[0] - 100) <= 10; })); }
            // what is written for the AI never reaches the person
            Dictionary<string, string> en = Lang.Load(); string loose = "", bare = ""; int seen = 0; Regex prose = new Regex(@"^[a-zà-ú“][^\n=\\^$]{18,}$"), regex = new Regex(@"\(\?|\\b|\[\^|\.\*");
            foreach (string s in Said_(typeof(Runner), typeof(Hands), typeof(Wits), typeof(Detour), typeof(Effect_), typeof(Landed), typeof(Sketch), typeof(Hope), typeof(Near), typeof(Direct), typeof(Blind), typeof(Reflex), typeof(Guard), typeof(Compass), typeof(Lesson)))
            {
                if (en.ContainsKey(s) || regex.IsMatch(s) || !prose.IsMatch(s) || Talk.Words(s).Count < 4) continue; seen++; string shown = Inner.Say(s); if (Inner.Orders(shown) || shown == s) loose += "\n        " + Spot.Short(s, 90) + " -> " + Spot.Short(shown, 90); if (Inner.Orders(s) && Inner.Orders(Inner.Clean(s))) bare += "\n        " + Spot.Short(s, 90);
            }
            Check("nenhuma das " + seen + " frases internas chega à pessoa como instrução" + loose, seen > 60 && loose == ""); Check("nem no meio de uma resposta que não deu certo" + bare, bare == "");
            Table("o que é dito à IA, na versão da pessoa", new string[] {
                "você está andando em círculo: estes mesmos 2 passos já foram feitos nesta ordem e trouxeram você de volta. Siga outro caminho, ou diga com desisto o que impede|Eu estava repetindo os mesmos passos e voltando ao mesmo lugar.", "duas tentativas aí já não deram em nada, então o caminho é outro, e não outro ponto. Nesta tela há: “Lista”|Tentei isso mais de uma vez, e a tela não mudou.",
                "não existe item 9 nesta tela: os números vão de 1 a 4. Para descer a página use rolar|O que eu procurava não está nesta tela.", "a pessoa não pediu para salvar nada|Você não pediu para salvar, então não salvei.", Sketch.Dot + "|O traço saiu só como um ponto.", "clicar na folha só deixa um ponto nela. Para riscar use desenhar, dizendo o que falta|Um clique na folha só deixaria um ponto, então não cliquei.", "nada apareceu na tela: a ferramenta escolhida não risca|Usei a ferramenta de desenho, e nada apareceu na folha.", "o programa não aceitou o código da cor|Não consegui escolher a cor neste programa.", "falta clicar em Salvar|Ainda falta clicar em “Salvar”.",
                "uma frase nova que ninguém traduziu para a pessoa|Este passo não deu certo nesta tela.", "Não achei “Lua Torta” na tela.|Não achei “Lua Torta” na tela.", "Recado salvo: oi Leo|Recado salvo: oi Leo" }, delegate(string s) { return Inner.Say(s); });
            Check("a resposta da IA que não é instrução fica como ela escreveu", Inner.Clean("O arquivo da Marina não está nesta pasta.") == "O arquivo da Marina não está nesta pasta." && Inner.Clean(null) == null); string moved = Inner.Cause("os nomes na tela são os mesmos, mas a imagem mudou em volta do que você usou: olhe a imagem para saber no que deu"); Check("o que o passo causou, sem o conselho do fim: " + moved, moved == Lang.T("A imagem mudou em volta do que eu usei.") && Inner.Cause("apareceu: texto “Salvo”") == "apareceu: texto “Salvo”");
            {
                Func<string, List<object>, Action<string>, Func<bool>, bool> was = Runner.Stream; bool guided = Runner.Guided; Func<bool> had = Ai.Holds; try
                {
                    Runner.Guided = false; Ai.Holds = delegate { return true; }; Sight shut = Screen_.Of("app.exe", "Quadro", "botão:Abrir lista", "texto:a", "texto:b", "texto:c"), open = Screen_.Of("app.exe", "Quadro", "botão:Fechar lista", "texto:a", "texto:b", "texto:d"); Screen_ h = new Screen_(); h.Now = shut; h.Next["clicar Abrir lista"] = open; h.Next["clicar Fechar lista"] = shut; Screen_ hh = h;
                    Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { line("clicar 1"); return true; }; bool good; Runner r = new Runner(h, "acha a foto do gato no quadro e clica nela", null, new List<string>()); r.Patience = 60; string end = r.Run(out good); string steps = string.Join(" ", r.Walk.Steps.ConvertAll<string>(delegate(Stride s) { return s.Got ?? ""; }).ToArray());
                    Check("em círculo, a pessoa lê o que travou, o que foi feito e o que pode fazer: " + end, !good && !Inner.Orders(end) && !Inner.Orders(steps) && end.StartsWith(Lang.T("Cheguei até aqui: ")) && end.Contains(Talk.Lower(Lang.T("Eu estava repetindo os mesmos passos e voltando ao mesmo lugar.")).TrimEnd('.')) && end.EndsWith(Lang.T("Você pode fazer essa parte na tela e me dizer “continua”, ou me dizer outro caminho.")));
                    Check("e o que travou, contado depois, também: " + r.Stuck, r.Stuck != null && !Inner.Orders(r.Stuck));
                }
                finally { Runner.Stream = was; Runner.Guided = guided; Ai.Holds = had; }
            }
            // where it stopped, asked from another conversation
            {
                DateTime now = new DateTime(2026, 12, 30, 15, 0, 0); Diary d = new Diary(); Around a = new Around(); a.Now = now; Topic one = new Topic { Id = "um", Name = "Quadro da Marina", Time = Store.Stamp(now) }, two = new Topic { Id = "dois", Name = "Hotel em Gramado", Time = Store.Stamp(now) }; d.Topics.Add(one); d.Topics.Add(two); one.Deed = d.Deed = new Deed { Request = "conta trinta vezes no quadro da Marina", Said = "Parei.", Time = Store.Stamp(now.AddMinutes(-4)), Did = new List<string> { "cliquei em Contar" }, Quit = true };
                d.Talk.Add(new Line { Mine = true, Text = "conta trinta vezes no quadro da Marina", Topic = "um", Time = Store.Stamp(now.AddMinutes(-5)) }); d.Into = "um"; Reply r = Brain.Itself("onde você travou?", d, a); Check("na conversa do trabalho, fala dele e não oferece outra", r != null && r.Text.Contains("cliquei em Contar") && !r.Text.Contains(Lang.T("Quer que eu abra essa conversa?")));
                foreach (string into in new string[] { "dois", Topic.New }) { d.Into = into; r = Brain.Itself("onde você travou?", d, a); Check("em outra conversa (" + into + "), diz de qual é e oferece abrir: " + (r == null ? "nada" : r.Text), r != null && r.Text.Contains("“Quadro da Marina”") && r.Text.EndsWith(Lang.T("Quer que eu abra essa conversa?"))); }
                d.Into = "dois"; d.Heard(true, "onde você travou?", now); d.Heard(false, r.Text, now); d.Into = "dois"; Reply go = Brain.Takes("sim, abre", d, a); Check("\"sim\" leva à conversa: " + (go == null ? "nada" : go.Text), go != null && go.Text.Contains("cliquei em Contar")); d.Into = "dois"; d.Heard(true, "sim, abre", now); Check("e a janela vai junto", Topic.Now(d) == "um"); d.Heard(false, go.Text, now); d.Into = "um"; Check("\"sim\" solto não leva a lugar nenhum", Brain.Takes("sim", d, a) == null);
                d.Deed = null; one.Deed = null; d.Into = "dois"; Check("sem trabalho nenhum, não inventa", Brain.Itself("onde você travou?", d, a) == null);
            }
            // the proof is what was read
            {
                Journey j = new Journey(); Stride s = j.Begin("Clicando em Salvar", null, false, null); j.Waits("Clico em Salvar?"); j.Allowed(true); j.Ended(s, null, "Cliquei em Salvar"); j.Caused("apareceu: Recado salvo: oi Leo"); j.Finish("ok", "Recado salvo: oi Leo", null); Check("depois do seu ok, o que apareceu também é prova: " + j.Proof, j.Proof != null && j.Proof.Contains("Recado salvo"));
                j = new Journey(); s = j.Begin("Clicando em Salvar", null, false, null); j.Ended(s, null, "Cliquei em Salvar"); j.Finish("ok", "Pronto.", null); Check("sem nada lido, continua sem prova", j.Proof == null);
            }
            // what was opened, by its name
            {
                bool good; Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Lista"); h.Now.Window = new IntPtr(5); Sight came = Screen_.Of("notepad.exe", "Sem título - Bloco de Notas"); came.Window = new IntPtr(9); h.Next["abrir bloco de notas"] = came; Runner r = new Runner(h, "abre o bloco de notas", null, new List<string>()); r.Patience = 300; string end = r.Run(out good); Check("diz o que abriu, e a janela é a prova: " + end + " / " + r.Walk.Proof, good && end == Lang.T("Abri ") + (Lang.En ? "" : "o ") + "Bloco de Notas." && r.Walk.Proof != null && r.Walk.Proof.Contains("Sem título"));
                h = new Screen_(); h.Now = Screen_.Of("app.exe", "Lista"); h.Now.Window = new IntPtr(5); r = new Runner(h, "abre o bloco de notas", null, new List<string>()); r.Patience = 300; r.Smart = false; end = r.Run(out good); Check("sem janela nenhuma, não diz que abriu: " + end, !good && !end.StartsWith(Lang.T("Abri ")) && r.Walk.Proof == null);
                if (!Lang.En) Table("o nome do que abriu", new string[] { "https://www.example.com/a#abre o example|o site example.com", "bloco de notas#abre o bloco de notas|o Bloco de Notas", "calculadora#abre calculadora|a Calculadora", "ms-settings:bluetooth#abre o bluetooth|as Configurações do Windows" }, delegate(string x) { string[] p = x.Split('#'); return Runner.Named_(p[0], p[1]); });
            }
            // a page and its own files
            string home = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(home); try
            {
                string f = Path.Combine(home, "jogos.json"), bad = f + ".invalido"; Check("sem arquivo, a página só está vazia", Damaged.Of(home, "games").Count == 0); File.WriteAllText(f, "{\"lua\":{}}"); Check("com o arquivo inteiro, nada a dizer", Damaged.Of(home, "games").Count == 0);
                File.WriteAllText(f, "{estragado"); List<Damaged.Note> l = Damaged.Of(home, "games"); Check("a página sabe que o arquivo dela não abriu", l.Count == 1 && l[0].File == "jogos.json" && l[0].Say.Contains("jogos.json") && !l[0].Kept && Damaged.Of(home, "cams").Count == 0);
                Check("gravar guarda o estragado antes", Store.Write(f, "{}") && File.ReadAllText(bad) == "{estragado" && File.ReadAllText(f) == "{}"); l = Damaged.Of(home, "games"); Check("e a página continua sabendo onde ele está", l.Count == 1 && l[0].Kept && l[0].At == bad);
                File.WriteAllBytes(f, new byte[30]); Check("um arquivo vazio nunca toma o lugar do estragado", Store.Aside(f) && File.ReadAllText(bad) == "{estragado"); File.WriteAllText(f, "{outro estrago"); Check("dois estragados diferentes ficam os dois", Store.Aside(f) && File.ReadAllText(bad) == "{outro estrago" && File.ReadAllText(bad + "-antes") == "{estragado");
                f = Path.Combine(home, "rotinas.json"); File.WriteAllText(f, "[{\"a\": meio}]"); Check("inteiro nas pontas e estragado no meio também é guardado", Store.Write(f, "[]") && Crypt.Text(f + ".invalido") == "[{\"a\": meio}]"); f = Path.Combine(home, "conversa.json"); File.WriteAllText(f, "{estragado"); foreach (string p in new string[] { "talk", "tasks", "mind", "day" }) Check("a página " + p + " sabe da conversa", Damaged.Of(home, p).Exists(delegate(Damaged.Note n) { return n.File == "conversa.json"; }));
                using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { l = Damaged.Of(home, "day"); Check("em uso por outro programa não é chamado de estragado: " + (l.Count == 0 ? "" : l[0].Say), l.Count == 1 && !l[0].Say.Contains(Lang.T(" está danificado. Ele continua como estava, e nada foi escrito por cima."))); }
            }
            finally { Directory.Delete(home, true); }
        }
    }
}
