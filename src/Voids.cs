using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// What a tile says when it has nothing to tell: because there is nothing yet, because it is still reading, or because the reading failed.
    /// Every page has the three of them written. Only what the program knows is told; a cause it did not see is never made up.
    sealed partial class Ui
    {
        /// Page: the drawing, what is missing and what fills it.
        internal static readonly Dictionary<string, string[]> Blank_ = new Dictionary<string, string[]> {
            { "talk", new string[] { "\uE8BD", Lang.T("Nenhuma conversa ainda"), Lang.T("Peça algo aqui embaixo.") } }, { "tasks", new string[] { "\uE823", Lang.T("Nenhuma tarefa marcada"), Lang.T("Peça: me lembra todo dia às 9.") } }, { "mind", new string[] { "\uE8F1", Lang.T("Ainda não sei nada de você"), Lang.T("O que você contar na conversa aparece aqui.") } }, { "trial", new string[] { "\uE768", Lang.T("Nenhuma medição gravada ainda"), Lang.T("Abra para escolher a pasta.") } },
            { "now", new string[] { "\uE7FC", Lang.T("Nenhuma partida medida"), Lang.T("Abra um jogo e eu começo a medir.") } }, { "games", new string[] { "\uE7FC", Lang.T("Nenhum jogo encontrado"), Lang.T("Abra para adicionar um jogo.") } }, { "loads", new string[] { "\uE73E", Lang.T("Tudo em dia"), Lang.T("Nada baixando e nada para atualizar.") } },
            { "friends", new string[] { "\uE716", Lang.T("Nenhuma conta escolhida"), Lang.T("Abra e diga de quem são os amigos.") } }, { "free", new string[] { "\uE8EC", Lang.T("Nenhum jogo para resgatar"), Lang.T("Abra para procurar de novo.") } }, { "alerts", new string[] { "\uE73E", Lang.T("Tudo certo"), Lang.T("Nada precisa de conserto agora.") } },
            { "bench", new string[] { "\uE9D9", Lang.T("Nenhum teste"), Lang.T("Meça um jogo.") } }, { "reels", new string[] { "\uE714", Lang.T("Nenhuma gravação ainda"), Lang.T("O que você gravar do jogo aparece aqui.") } }, { "hud", new string[] { "\uE7F4", Lang.T("Desligado"), Lang.T("Abra para ligar.") } },
            { "machine", new string[] { "\uE9CA", Lang.T("Nada medido ainda"), Lang.T("As temperaturas aparecem em instantes.") } }, { "controls", new string[] { "\uE706", Lang.T("Nada para ajustar daqui"), Lang.T("Abra para ver os perfis e atalhos.") } }, { "desk", new string[] { "\uE765", Lang.T("Nenhum aparelho que eu comande"), Lang.T("Abra para ver o que está ligado.") } },
            { "advice", new string[] { "\uE73E", Lang.T("Nada para mudar agora"), Lang.T("Quando uma medida pedir, o conselho aparece.") } }, { "memory", new string[] { "\uE73E", Lang.T("Nenhuma queda"), Lang.T("Se algo travar, a causa fica guardada aqui.") } }, { "day", new string[] { "\uE787", Lang.T("Nada marcado"), Lang.T("Peça: reunião amanhã às 15h.") } },
            { "net", new string[] { "\uE701", Lang.T("Ainda não olhei a rede"), Lang.T("Abra para procurar os aparelhos.") } }, { "cams", new string[] { "\uE714", Lang.T("Nenhuma câmera ainda"), Lang.T("Abra para adicionar a primeira.") } }, { "#general", new string[] { "\uE713", Lang.T("No padrão"), Lang.T("Abra para mudar como ele aparece.") } },
            { "#agent", new string[] { "\uE99A", Lang.T("Só o básico permitido"), Lang.T("Abra para dizer o que ele pode fazer.") } }, { "#assist", new string[] { "\uE720", Lang.T("Nenhuma IA escolhida"), Lang.T("Abra para escolher quem pensa.") } }, { "#links", new string[] { "\uE71B", Lang.T("Nada conectado"), Lang.T("Abra para ligar celular, casa ou e-mail.") } }, { "#areas", new string[] { "\uE8A9", Lang.T("Nenhuma parte ligada"), Lang.T("Abra para ligar as que você usa.") } } };
        /// Page: what could not be read and the way out of it.
        internal static readonly Dictionary<string, string[]> Broken_ = new Dictionary<string, string[]> {
            { "talk", new string[] { Lang.T("Quem pensa não está ligado"), Lang.T("Escolha uma IA em Ajustes, Voz e IA.") } }, { "tasks", new string[] { Lang.T("Não consegui ler as tarefas"), Lang.T("Abra para tentar de novo.") } }, { "mind", new string[] { Lang.T("Não consegui ler as memórias"), Lang.T("Abra para tentar de novo.") } }, { "trial", new string[] { Lang.T("Não consegui ler as medições"), Lang.T("Abra para tentar de novo.") } },
            { "now", new string[] { Lang.T("Não consegui ler o jogo"), Lang.T("Abra para ver o que falta.") } }, { "games", new string[] { Lang.T("Não consegui ler os jogos"), Lang.T("Abra para procurar de novo.") } }, { "loads", new string[] { Lang.T("As lojas não responderam"), Lang.T("Abra e eu tento de novo sozinho.") } },
            { "friends", new string[] { Lang.T("A Steam não mostrou a lista"), Lang.T("Abra para ver o motivo.") } }, { "free", new string[] { Lang.T("As lojas não responderam"), Lang.T("Abra para procurar de novo.") } }, { "alerts", new string[] { Lang.T("Não consegui conferir o computador"), Lang.T("Abra para conferir de novo.") } },
            { "bench", new string[] { Lang.T("Testes não abriram"), Lang.T("Abra de novo.") } }, { "reels", new string[] { Lang.T("Não achei a pasta das gravações"), Lang.T("Ligue o disco ou escolha outra pasta.") } }, { "hud", new string[] { Lang.T("Não abriu"), Lang.T("Abra para ver.") } },
            { "machine", new string[] { Lang.T("Sem leitura de temperatura"), Lang.T("Abra para ver o que falta.") } }, { "controls", new string[] { Lang.T("Não consegui ler brilho e volume"), Lang.T("Abra para ver o que dá para ajustar.") } }, { "desk", new string[] { Lang.T("Os aparelhos não responderam"), Lang.T("Confira o cabo e abra de novo.") } },
            { "advice", new string[] { Lang.T("Não consegui ver as peças"), Lang.T("Abra para tentar de novo.") } }, { "memory", new string[] { Lang.T("Não consegui ler o histórico"), Lang.T("Abra para tentar de novo.") } }, { "day", new string[] { Lang.T("Não consegui ler a agenda"), Lang.T("Abra para tentar de novo.") } },
            { "net", new string[] { Lang.T("Não consegui ler a rede"), Lang.T("Abra para procurar de novo.") } }, { "cams", new string[] { Lang.T("Não consegui ler as câmeras"), Lang.T("Abra para tentar de novo.") } }, { "#general", new string[] { Lang.T("Não consegui ler os ajustes"), Lang.T("Abra para conferir.") } },
            { "#agent", new string[] { Lang.T("Não consegui ler as permissões"), Lang.T("Sem elas, ele pergunta antes.") } }, { "#assist", new string[] { Lang.T("Não consegui ler a escolha da IA"), Lang.T("Abra para escolher de novo.") } }, { "#links", new string[] { Lang.T("Não consegui ler as conexões"), Lang.T("Abra para conferir.") } }, { "#areas", new string[] { Lang.T("Não consegui ler os setores"), Lang.T("Abra para conferir.") } } };
        bool leafLost, peekDone; bool Forced_ { get { return example && (staged_ == "vazio" || staged_ == "falha" || staged_ == "lendo"); } }
        /// "none" there is nothing, "read" it is still reading, "bad" it could not.
        string Mood_(string id)
        {
            if (example && staged_ == "falha") return "bad"; if (example && staged_ == "lendo") return "read"; if (example && staged_ == "vazio") return "none"; switch (id)
            {
                case "loads": return loadsLost ? "bad" : loads == null ? "read" : "none"; case "trial": return trialsShut != null ? "bad" : trials == null && !example ? "read" : "none"; case "games": return searching ? "read" : "none"; case "friends": return palNote != null ? "bad" : palAccount != null && palBusy ? "read" : "none"; case "free": return gifts != null && gifts.Silent.Count > 0 ? "bad" : "none"; case "reels": return reelLost ? "bad" : reels == null ? "read" : "none";
                case "controls": return lightNow == -2 && volumeNow == -2 ? senseLost ? "bad" : "read" : "none"; case "advice": return checksLost && !looking ? "bad" : rig == null || checks == null || checks.Count == 0 ? "read" : "none"; case "machine": return last.Ready ? "bad" : "read"; case "talk": return Ai.Ready || example ? "none" : "bad"; case "net": case "cams": return leafLost ? "bad" : !peekDone && !example ? "read" : "none"; default: return "none";
            }
        }
        FrameworkElement Void_(Leaf_ x, string mood, out string tell)
        {
            string[] w; if (mood == "read") { tell = Lang.T("Lendo…"); return Calm_("\uE895", tell, null); } if (mood == "bad" && Broken_.TryGetValue(x.Id, out w)) { tell = w[0] + ". " + w[1]; FrameworkElement f = Calm_(x.Broad < 180 ? null : "\uE783", w[0], w[1]); TextBlock g = ((DockPanel)f).Children[0] as TextBlock ?? ((StackPanel)((DockPanel)f).Children[0]).Children[0] as TextBlock; if (g != null) /* a narrow one has no room for the mark: the words take its color */ g.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); return f; }
            if (Blank_.TryGetValue(x.Id, out w)) { tell = w[1] + ". " + w[2]; return Calm_(x.Broad < 180 ? null : w[0], w[1], w[2]); } tell = null; return Calm_(null, null, Abouts.ContainsKey(x.Id) ? Abouts[x.Id] : "");
        }
    }
}
