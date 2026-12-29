# Tela ao vivo e controle pelo celular

O celular mostra a tela do computador e usa o mouse e o teclado dele. **Vem desligado.** Liga em Ajustes, Conexões, "Usar este computador pelo celular". Passa nos testes deste repositório, com um celular em código. **Ainda não foi usado em um iPhone ou Android de verdade, nem revisado por outra pessoa.**

O código está em [`src/Remote.cs`](../src/Remote.cs) (quem entra e o que pode), [`src/Stream.cs`](../src/Stream.cs) (a imagem), [`src/Sill.cs`](../src/Sill.cs) (a pergunta e o aviso) e [`src/painel/tela.js`](../src/painel/tela.js) (o celular).

## O que protegemos

A tela, o que é digitado e o controle do computador. O caminho é o mesmo do painel: a [rede do Box Box](REDE.md), cifrada de ponta a ponta, ou o Tailscale. Nada foi mudado na cifra nem no jeito de conectar um aparelho.

| Quem ameaça | O que impede | O que ainda sobra |
|---|---|---|
| Alguém na internet, ou o carteiro | Só um aparelho já conectado chega aqui, e o carteiro não abre os pacotes | O carteiro vê horários e o tamanho dos pacotes, então percebe quando há uma sessão |
| Quem pegou o seu celular desbloqueado | Cada sessão espera alguém tocar em Permitir no computador | Se você marcou "Entrar sem perguntar" para esse celular, ele entra. O aviso na tela continua |
| Outro celular já conectado | Cada sessão tem uma chave própria, ligada ao aparelho. Só um por vez | Ele pode pedir, e a pergunta mostra o nome dele |
| Alguém que insiste | Depois de um não, ou de 30 segundos sem resposta, espera um minuto | |
| Um programa, ou o próprio celular, clicando em Permitir | O sim só vale vindo de mouse ou tela de verdade, e o botão acorda depois de um segundo | Um programa que já manda no Windows pode mais do que isto |
| O agente, a pedido do celular, ligando isto em Ajustes | Ligar e marcar "Entrar sem perguntar" só vale com o mouse ou o teclado do computador | |
| Uma sessão aberta e esquecida | Acaba com 20 segundos sem o celular, 10 minutos sem toque, ou ao bloquear o computador | |
| Uso escondido | Sem o aviso na tela não há sessão. Ele fica por cima de tudo, com o botão Parar | Um jogo em tela cheia exclusiva pode cobrir o aviso |
| Quem recebeu a sessão querer ficar | Ninguém vira "de confiança" durante uma sessão | Quem controla o computador pode mudar outras coisas nele. Só permita quem você deixaria sentar na sua cadeira |

## O que ele não faz

- **Não grava.** Cada imagem é feita na hora, vai para o celular e some da memória quando a sessão acaba.
- **Não olha a tela sem alguém para receber.** Desligado, ou antes do sim, nenhuma imagem é tirada.
- **Não responde ao Windows.** A tela de permissão de administrador e a de entrada não aparecem e não recebem toque. Janelas de programas abertos como administrador também recusam.
- **Não escreve em campo de senha**, quando o programa em uso diz que é um. Alguns não dizem.
- **Não usa o mouse em jogo com anti-cheat**, porque isso pode banir a sua conta.
- **Não briga com quem está no computador.** Mexeu no mouse ou digitou, o celular para por um segundo e meio.
- **Não lê o que você copia.** O texto copiado só passa quando você toca no botão, e o que um gerenciador de senhas marca como privado não vai.

## Como a imagem viaja

A tela é copiada pelo caminho comum do Windows (GDI) e comparada em quadrados de 64 pontos. Só vai o que mudou, em JPEG feito pelo processador. O celular mantém até três pedidos abertos e cada um volta com a imagem mais nova, então não existe fila para atrasar. O número no alto da página é medido: da cópia da tela até o celular confirmar que pintou. Quando ele sobe, a qualidade e o ritmo caem; com a tela parada, o que foi borrado volta nítido.

**Por que não vídeo (H.264), por enquanto.** Em tela com muito movimento, o vídeo gastaria bem menos internet. Mas ele borra letra pequena, depende de cada quadro anterior, falta nas edições N do Windows e, no Windows, o codificador rápido pode ir parar na placa de vídeo, que não queremos ocupar. O codificador fica atrás de `IPacker` e a captura atrás de `IEye`, para trocar sem refazer o resto.
