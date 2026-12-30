using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Which conversation each sentence belongs to, with invented people and no AI at all.
    static partial class Tests
    {
        // minutes since the last one, q when a fixed rule answered it, the sentence, the conversation it belongs to and the answer
        static readonly string[] weeks_ = {
            "+0||Me ajuda a planejar uma viagem para Gramado em julho|viagem|Quantos dias você quer ficar?",
            "+1||Uns cinco, com duas crianças|viagem|Cinco dias dão para Gramado e Canela com calma.",
            "+2||E quanto fica o hotel?|viagem|Entre R$ 300 e R$ 600 a diária, com café da manhã.",
            "+3|q|Que horas são|dia|10:06.",
            "+1||E tem algum que aceita cachorro?|viagem|Dois aceitam animais de até dez quilos.",
            "+4||Escreve um currículo em inglês para vaga de designer|curriculo|Pronto. Falta a sua formação.",
            "+2||Coloca a formação antes da experiência|curriculo|Troquei a ordem.",
            "+1||Mais curto|curriculo|Ficou em uma página.",
            "+2||Como está a tradução do meu currículo?|curriculo|Terminada, só falta revisar.",
            "+180|q|Me lembra de regar as plantas às oito|dia|Lembrete marcado.",
            "+1||Qual a diferença entre teclado mecânico e de membrana?|teclado|O mecânico tem um interruptor em cada tecla.",
            "+1||E qual é mais silencioso?|teclado|O de membrana, quase sempre.",
            "+2||Compara os preços dos teclados mecânicos|teclado|O mais barato sai por R$ 189.",
            "+2||E esse tem luz?|teclado|Tem, branca.",
            "+1||Beleza|teclado|Certo.",
            "+300||Qual hotel em Gramado aceita crianças pequenas?|viagem|Três têm quarto de família.",
            "+1||E o mais perto do centro?|viagem|Fica a 600 metros.",
            "+2||E o preço dos teclados mecânicos com luz?|teclado|De R$ 189 a R$ 420.",
            "+720|q|Bom dia|dia|Bom dia.",
            "+2||Me explica como funciona um motor a diesel|motor|Ele comprime o ar até ficar quente e só então injeta o combustível.",
            "+1||E por que ele faz mais barulho?|motor|A queima começa de repente, com pressão alta.",
            "+1||Entendi, e o consumo é menor?|motor|Costuma ser, na estrada.",
            "+30||Preciso de uma receita de bolo de fubá cremoso|bolo|Leva fubá, leite, ovos e queijo ralado.",
            "+2||Sem queijo|bolo|Troque o queijo por coco ralado.",
            "+1||Quanto tempo de forno?|bolo|Uns 45 minutos a 180 graus.",
            "+60||O bolo de fubá pode congelar?|bolo|Pode, por até um mês.",
            "+1440||E o hotel de Gramado com quarto de família?|viagem|Dois ainda têm vaga em julho.",
            "+3||Troca para seis dias|viagem|Com seis dias dá para incluir Nova Petrópolis.",
            "+5||Revisa o currículo de designer em inglês|curriculo|Corrigi três frases.",
            "+1||Ficou formal demais|curriculo|Deixei mais direto.",
            "+4|q|Timer de dez minutos|dia|Timer de 10 minutos.",
            "+1||Continua|curriculo|A última parte também está revisada.",
            "+2880||Qual teclado mecânico você recomendou com luz branca?|teclado|O de R$ 189.",
            "+1||E ele funciona sem fio?|teclado|Não, só com cabo.",
            "+4320||Voltando ao motor a diesel, qual óleo ele usa?|motor|O que o manual do carro indicar para diesel.",
            "+1||E de quanto em quanto tempo troca?|motor|Em geral a cada dez mil quilômetros.",
            "+8||Quero organizar uma festa de aniversário para vinte pessoas|festa|Em casa ou em um salão?",
            "+1||Em casa|festa|Então comece pela lista de convidados.",
            "+2||Faz uma lista de comidas|festa|Salgados, sanduíches e bolo.",
            "+1||E de bebidas também|festa|Suco, água e refrigerante.",
            "+1440||Quantos salgados para vinte pessoas na festa de aniversário?|festa|Uns duzentos.",
            "+1||E quantos sanduíches?|festa|Quarenta pequenos.",
            "+7||Qual a previsão do dólar para dezembro?|dolar|Não dá para saber com certeza.",
            "+1||E do euro?|dolar|Também não.",
            "+10080||Aquela viagem para Gramado em julho, quanto ficou no total?|viagem|Perto de R$ 4.200 com hotel e passeios.",
            "+2||Dá para baixar?|viagem|Trocando o hotel, uns R$ 600 a menos.",
            "+1||E ir de carro?|viagem|São umas seis horas de estrada.",
            "+3||O bolo de fubá cremoso serve quantas pessoas?|bolo|Doze fatias.",
            "+1||E se eu dobrar a receita?|bolo|Use duas formas.",
            "+20|q|Quanto é 15% de 340|dia|51.",
            "+1||E o bolo de fubá sem queijo leva coco?|bolo|Leva, cem gramas.",
            "+4320||Abre o currículo de designer em inglês|curriculo|Abri.",
            "+1||Tira a foto|curriculo|Tirei.",
            "+2||Como faço uma horta pequena na varanda?|horta|Comece com temperos em vasos de vinte centímetros.",
            "+1||E quais precisam de menos sol?|horta|Hortelã e salsinha.",
            "+1440||Quando eu colho a hortelã da horta na varanda?|horta|Depois de uns sessenta dias.",
            "+1||Obrigado, e a salsinha?|horta|Uns setenta.",
            "+5||Qual óleo vai no motor a diesel mesmo?|motor|O indicado no manual para diesel." };
        static void Threads_()
        {
            Diary d = new Diary(); DateTime n = new DateTime(2026, 5, 4, 10, 0, 0), first = n; Dictionary<string, string> ids = new Dictionary<string, string>(); List<string> bad = new List<string>(); foreach (string row in weeks_)
            {
                string[] x = row.Split('|'); n = n.AddMinutes(int.Parse(x[0].Substring(1))); d.Quick = x[1] == "q"; d.Heard(true, x[2], n); string at = Topic.Now(d), want; bool known = ids.TryGetValue(x[3], out want); if (x[3] == "dia") { if (at != Topic.Day) bad.Add(x[2] + " -> " + Topic.Title(d, at)); } else if (known ? at != want : at == Topic.Day || ids.ContainsValue(at)) bad.Add(x[2] + " -> " + Topic.Title(d, at) + ", e não " + x[3]); else ids[x[3]] = at;
                d.Heard(false, x[4], n); if (d.Talk[d.Talk.Count - 1].Topic != at) bad.Add("a resposta saiu da conversa: " + x[4]); d = Diary.Parse(d.Json()); /* the program was closed and opened between every two sentences */
            }
            Check(weeks_.Length + " falas em " + (int)(n - first).TotalDays + " dias, " + ids.Count + " assuntos: cada uma na sua conversa" + (bad.Count == 0 ? "" : ": " + string.Join(" / ", bad.ToArray())), bad.Count == 0 && weeks_.Length >= 50); Check("nenhum assunto virou duas conversas", d.Topics.Count == ids.Count);
            string trip; if (!ids.TryGetValue("viagem", out trip)) return; List<Line> seen = Ai.Before(d, "x", new Around { Now = n }, 40); string last = Topic.Now(d); Check("a IA recebe só a conversa de agora", seen.Count > 0 && seen.TrueForAll(delegate(Line l) { return l.Topic == last; }));
            d.Quick = false; d.Heard(true, "Quais passeios em Gramado com crianças?", n.AddDays(9)); seen = Ai.Before(d, "Quais passeios em Gramado com crianças?", new Around { Now = n.AddDays(9) }, 40); Check("voltar nove dias depois traz o que já tinha sido dito (" + seen.Count + ")", Topic.Now(d) == trip && seen.Exists(delegate(Line l) { return l.Text.Contains("4.200"); }));
        }
    }
}
