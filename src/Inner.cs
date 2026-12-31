using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the program tells the AI while it works is an order for the AI, and never an answer. What is for the person has a translation (Lang.T); what has none is internal, and passes through here before it is shown.
    internal static class Inner
    {
        static HashSet<string> own, other; static readonly object gate = new object();
        /// Does it begin with a sentence that was written for the person, in the language of now?
        static bool Known(string s)
        {
            lock (gate) if (own == null) { Dictionary<string, string> d = Lang.Load(); own = new HashSet<string>(d.Keys, StringComparer.Ordinal); other = new HashSet<string>(d.Values, StringComparer.Ordinal); }
            for (int n = Math.Min(s.Length, 200); n >= 10; n--) { string x = s.Substring(0, n); if (own.Contains(x) || Lang.En && other.Contains(x)) return true; } return own.Contains(s) || Lang.En && other.Contains(s);
        }
        /// Words that only make sense to who is choosing the next step.
        static readonly Regex Order = new Regex(@"\b(?:a pessoa (?:não pediu|não falou|perguntou em|pediu para)|diga com desisto|não repita|siga outro caminho|siga para o próximo passo|use (?:abrir com|a aba que|ver\b|rolar|“)|termine agora|procure nel[ae] primeiro|olhe a imagem|clicar de novo desfaz|chegue lá pelos|escolha agora|faça só o que falta|desfaça e mexa|abra essa coisa|abra o que o pedido|ponto só vale|selecione antes|você (?:já (?:mudou “|passou o mouse)|esperava não|está andando em|recebe a imagem)|janela <|quis (?:terminar|desistir|perguntar|responder) ?->)|quis (?:terminar|desistir|perguntar à|responder “)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        internal static bool Orders(string s) { return s != null && Order.IsMatch(s); }
        /// The person's side of each kind of thing that stops a step. null when it is none of them.
        static string Side(string s)
        {
            Func<string, bool> has = delegate(string rx) { return Regex.IsMatch(s, rx, RegexOptions.IgnoreCase); }; Match m;
            if (has("andando em círculo")) return Lang.T("Eu estava repetindo os mesmos passos e voltando ao mesmo lugar.");
            if (has("mesmo clique já foi feito|já foi tentado nesta mesma tela|duas tentativas aí")) return Lang.T("Tentei isso mais de uma vez, e a tela não mudou.");
            if (has("você já passou o mouse")) return Lang.T("Passar o mouse ali não mostrou nada de novo."); if (has("^você já mudou")) return Lang.T("Eu já tinha mudado essa opção, e clicar de novo desfaria.");
            if (has("^não existe item|^o número \\d+ é|^não está nesta tela")) return Lang.T("O que eu procurava não está nesta tela.");
            m = Regex.Match(s, "a pessoa não pediu para (salvar|fechar|apagar|instalar)"); if (m.Success) return m.Groups[1].Value == "salvar" ? Lang.T("Você não pediu para salvar, então não salvei.") : m.Groups[1].Value == "fechar" ? Lang.T("Você não pediu para fechar nada, então não fechei.") : m.Groups[1].Value == "apagar" ? Lang.T("Você não pediu para apagar nada, então não apaguei.") : Lang.T("Você não pediu para instalar nem baixar nada, então não fiz isso.");
            if (has("a pessoa não falou em pagar")) return Lang.T("Isso levava a um pagamento que você não pediu, então não cliquei."); if (has("^o pedido diz para não fazer")) return Lang.T("Você pediu para não fazer isso.");
            if (has("^para trocar de janela use")) return Lang.T("Esse atalho não me levava à janela certa."); if (has("^não abri: a janela da frente")) return Lang.T("A janela que já está aberta trata disso, então procurei nela primeiro."); if (has("^essa página já foi aberta")) return Lang.T("Essa página já estava aberta.");
            if (has("^esse endereço interno")) return Lang.T("Não conheço esse endereço dentro do programa."); if (has("você esperava não apareceu")) return Lang.T("O que eu esperava não apareceu, então não segui.");
            if (has("^ponto só vale|não há imagem dela")) return Lang.T("Para clicar ali eu precisava da imagem da tela."); if (has("janela da frente é protegida")) return Lang.T("A janela da frente é protegida, e eu não mexo nela.");
            if (has("não achei um espaço livre para desenhar")) return Lang.T("Não achei um espaço livre para desenhar nesta janela."); if (has("^isso já está desenhado")) return Lang.T("Isso já está desenhado."); if (has("transformar isso em traços")) return Lang.T("Não consegui transformar isso em traços.");
            if (has("^nada apareceu na tela: a ferramenta")) return Lang.T("Usei a ferramenta de desenho, e nada apareceu na folha."); if (has("^clicar na folha só deixa")) return Lang.T("Um clique na folha só deixaria um ponto, então não cliquei."); if (has("^esse traço começa e termina")) return Lang.T("O traço saiu só como um ponto."); if (has("a ferramenta mudou a área toda")) return Lang.T("A ferramenta mudou a folha toda em vez de riscar.");
            if (has("código da cor|escolher a cor|botão de cores|janela de cores|campo da cor")) return Lang.T("Não consegui escolher a cor neste programa.");
            if (has("^isso não é o que foi pedido")) return Lang.T("Esse botão não era o que você pediu."); if (has("o clique não valeu")) return Lang.T("O clique não teve efeito."); if (has("o que foi escrito não entrou")) return Lang.T("O que eu escrevi não entrou no campo.");
            m = Regex.Match(s, "falta (?:clicar em|apertar) “?([^”;.]{1,60})"); if (m.Success) return Lang.T("Ainda falta clicar em “") + m.Groups[1].Value.Trim() + "”."; if (has("a prova são botões|falta ver o resultado")) return Lang.T("Não vi o resultado na tela."); if (has("^o pedido é sobre")) return Lang.T("Isso mexia em outra coisa, e não no que você pediu.");
            if (has("^nada mudou, nem em volta")) return Lang.T("Nada mudou, nem em volta do que eu usei."); if (has("^os nomes na tela são os mesmos")) return Lang.T("A imagem mudou em volta do que eu usei."); if (has("^nada foi copiado")) return Lang.T("Nada foi copiado."); if (has("^ainda não$")) return Lang.T("Ainda faltava uma parte do pedido.");
            return null;
        }
        /// Why a step did not go, as the person reads it. What nobody wrote for the person does not get through, however it is written.
        internal static string Say(string why)
        {
            string s = (why ?? "").Trim(); if (s == "") return why; string side = Side(s); if (side != null) return side; bool order = Orders(s); if (!order && Known(s)) return s;
            return order || char.IsLower(s[0]) ? Lang.T("Este passo não deu certo nesta tela.") : s;
        }
        /// The same for a sentence that may be of the AI or of the person's language already: only what is an order is changed.
        internal static string Clean(string said)
        {
            string s = (said ?? "").Trim(); if (s == "" || !Orders(s)) return said; if (Known(s)) { List<string> kept = new List<string>(); foreach (string x in Regex.Split(s, @"(?<=[.!?])\s+")) if (!Orders(x)) kept.Add(x); if (kept.Count > 0) return string.Join(" ", kept.ToArray()); } return Side(s) ?? Lang.T("Este passo não deu certo nesta tela.");
        }
        /// What a step caused on the screen. It is written for the AI and serves the person too, but for the advice at the end.
        internal static string Cause(string got) { string s = (got ?? "").Trim(); if (s == "") return got; s = Regex.Replace(s, @"\s*" + Regex.Escape(Hope.Note.TrimEnd('“', ' ')) + @".*$", "", RegexOptions.Singleline); string side = Regex.IsMatch(s, "^(?:nada mudou, nem|os nomes na tela|nada foi copiado)") ? Side(s) : null; return side ?? s; }
    }
}
