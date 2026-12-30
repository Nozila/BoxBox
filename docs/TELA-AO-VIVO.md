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
| Uma sessão aberta e esquecida | Com 20 segundos sem o celular, ela para. Acaba dois minutos depois se ele não voltar, com 10 minutos sem toque, ou ao bloquear o computador | |
| Alguém voltar no lugar do celular que caiu | Só o mesmo aparelho, e só provando que tem a chave da sessão. Veja abaixo | Quem está com o seu celular desbloqueado, com a página ainda aberta, volta sem nova pergunta nesses dois minutos. O aviso com Parar continua na tela |
| Uso escondido | Sem o aviso na tela não há sessão. Ele fica por cima de tudo, com o botão Parar | Um jogo em tela cheia exclusiva pode cobrir o aviso |
| Quem recebeu a sessão querer ficar | Ninguém vira "de confiança" durante uma sessão | Quem controla o computador pode mudar outras coisas nele. Só permita quem você deixaria sentar na sua cadeira |

## Com mais de um monitor

A pergunta e o aviso aparecem no monitor em que a pessoa está: o da janela em uso; sem ela, o do mouse; por último, o principal. O tamanho segue a escala daquele monitor. Durante a sessão, o aviso acompanha o mouse de verdade quando ele fica um pouco mais de um segundo em outro monitor. O mouse movido pelo celular não leva o aviso, para ninguém o mandar para uma tela que não está sendo vista.

## Quando a conexão cai

1. **O celular some.** O que estava apertado é solto em até 3 segundos. Com 20 segundos, nenhuma imagem é tirada, o som para, e o aviso no computador passa a dizer que o celular caiu, com o mesmo botão Parar.
2. **Ele volta em até dois minutos.** Não há outra pergunta: o sim foi para esta sessão. A chave dela é trocada, os toques voltam a contar do zero e a primeira imagem vem inteira.
3. **Passou disso, ou a página foi fechada.** É um pedido novo, com a pergunta no computador.

A troca da chave: o celular manda um número sorteado, o computador responde com outro e com uma prova (HMAC-SHA-256 da chave atual sobre os dois números). O celular confere, manda a prova dele, e os dois calculam a próxima chave pela mesma conta. **Nenhuma chave viaja na troca**, uma prova vale uma vez só e por 15 segundos, e uma prova errada encerra a sessão. O que saiu antes da queda e chega atrasado vem com a chave velha e é recusado, então um clique perdido não acontece depois. Isso vem por cima da cifra da [rede](REDE.md), não no lugar dela. Se a resposta final se perder, o celular descobre pela prova do computador qual das duas chaves vale.

Em um navegador sem as contas de cifra (página sem `https`), vale a regra antiga: 20 segundos e a pergunta de novo.

## O que ele não faz

- **Não grava.** Cada imagem é feita na hora, vai para o celular e some da memória quando a sessão acaba.
- **Não olha a tela sem alguém para receber.** Desligado, ou antes do sim, nenhuma imagem é tirada.
- **Não responde ao Windows.** A tela de permissão de administrador e a de entrada não aparecem e não recebem toque. Janelas de programas abertos como administrador também recusam.
- **Não escreve em campo de senha**, quando o programa em uso diz que é um. Alguns não dizem.
- **Não usa o mouse em jogo com anti-cheat**, porque isso pode banir a sua conta.
- **Não briga com quem está no computador.** Mexeu no mouse ou digitou, o celular para por um segundo e meio.
- **Não lê o que você copia.** O texto copiado só passa quando você toca no botão, e o que um gerenciador de senhas marca como privado não vai.

## Arquivos

Vem desligado. Liga em Ajustes, Conexões, "Trocar arquivos com o celular". O código está em [`src/Satchel.cs`](../src/Satchel.cs).

| O que poderia dar errado | O que impede |
|---|---|
| O celular olhar o disco | Só existe uma pasta, escolhida no computador. O pedido leva um nome, comparado inteiro com os da pasta: caminho, `..`, atalho, arquivo oculto e fluxo escondido (`a.txt:b`) não levam a lugar nenhum |
| Um arquivo cair em outro lugar, ou por cima de outro | O nome é refeito: sem caminho, sem letras que o Windows recusa, sem nome reservado (`CON`), sem a marca que inverte o texto e esconde um `.exe`. Se já existe, ganha um número |
| O que chegou ser aberto | Nada é aberto sozinho, e ele fica marcado como vindo da internet, então o Windows avisa antes |
| Encher o disco | Limite por arquivo (500 MB de início), até 200 arquivos por vez, e para com menos de 512 MB livres |
| Pedaço repetido, adiantado ou a mais | Cada pedaço diz onde entra. Repetido não é escrito, adiantado volta ao lugar, e o que passa do tamanho dito é recusado |
| Alguém trocar arquivos sem você saber | Pergunta no computador a cada vez e aviso com o botão Parar. Acaba com 10 minutos sem uso ou ao bloquear |

"Entrar sem perguntar" vale também para os arquivos.

## Dedos, teclas e jogo

Com o celular em pé, a imagem fica em cima e, embaixo dela, há uma área para o dedo com Clicar e Outro botão, que também seguram para arrastar. Deitado, os botões ficam ao lado da imagem, sem cobrir nada. No modo Toque, um toque fora da imagem não vira clique. Se a rede cai, a imagem parada fica apagada e o topo diz Reconectando.

Um dedo move o mouse (ou a imagem, no modo Toque). Dois rolam, com embalo, ou fazem pinça. Três trocam de janela, mostram todas ou a área de trabalho. O modo Jogo põe uma alavanca que vira W, A, S e D, uma área para mirar e até 14 teclas à escolha, por cima da imagem com o celular deitado e embaixo dela com ele em pé. As teclas ficam presas enquanto o dedo está nelas. Se o celular some, elas são soltas em 3 segundos; se alguém mexe no computador, na hora. Em jogo com anti-cheat nada disso funciona, de propósito.

Um controle de videogame ligado no celular não vira controle no computador: o Windows só aceita um controle inventado por meio de um [driver próprio](https://learn.microsoft.com/windows-hardware/drivers/hid/virtual-hid-framework--vhf-), e o Box Box não instala driver.

## De um computador para outro

O outro computador é um aparelho convidado como qualquer celular: mesma chave própria, mesma pergunta, mesmas permissões, mesmo botão Parar. Em Ajustes, Conexões, "Usar outro computador daqui", cole o convite que o Box Box de lá mostra. Ele abre no navegador, onde o mouse, a roda, os botões e o teclado de verdade vão direto. O navegador só recebe um endereço `https` com as três partes de um convite; qualquer outro texto é recusado. Em tela cheia, no Chrome e no Edge, até Alt Tab e a tecla do Windows vão para o outro lado ([Keyboard Lock](https://developer.mozilla.org/docs/Web/API/Keyboard/lock)).

O mesmo aparelho guarda vários computadores, cada um com a sua chave, e abre um por vez. Desconectar um não esquece os outros.

## Som

Vem desligado no computador e, mesmo ligado lá, só começa quando alguém toca em Som no celular. É o que o Windows toca (WASAPI, em modo de escuta da saída), nunca o microfone. **Inclui a voz de quem fala com você em uma chamada**, e quem está do outro lado da chamada não fica sabendo. Só existe dentro da tela ao vivo: acaba com ela, três segundos depois que o celular para de pedir, ou na hora em que você desliga em Ajustes. A pergunta no computador diz que o som vai junto. Vai em quatro bits por amostra (IMA ADPCM), cerca de 390 kbit/s, e nada é gravado. O código está em [`src/Echo.cs`](../src/Echo.cs).

## Como a imagem viaja

A tela é copiada pelo caminho comum do Windows (GDI) e comparada em quadrados de 64 pontos. Só vai o que mudou, de dois jeitos:

- **Mudou pouco** (uma letra, um menu): imagens JPEG dos pedaços, nítidas, feitas por até quatro núcleos ao mesmo tempo.
- **A tela inteira se move** (jogo, filme, rolagem): vídeo H.264, feito pelo [codificador do próprio Windows](https://learn.microsoft.com/windows/win32/medfound/h-264-video-encoder) e aberto pelo [WebCodecs](https://caniuse.com/webcodecs) do navegador. Parou de mexer, o que ficou borrado volta nítido em imagem.

O codificador é chamado pelo nome do que trabalha no processador. A placa de vídeo do jogo nunca é usada. Navegador sem WebCodecs, Windows N sem o pacote de mídia, ou um decodificador que segura os quadros: tudo continua em imagens, sem a pessoa fazer nada.

O celular mantém até três pedidos abertos e cada um volta com a imagem mais nova, então não existe fila para atrasar. Quando o atraso sobe, a qualidade e o ritmo caem.

### O atraso, medido

O número no alto da página vai da cópia da tela até a imagem pintada no celular. Em Mais, ele aparece aberto: copiar, fechar a imagem, caminho pela rede e desenhar, com o que mais pesa em destaque, e o tempo do toque até a tela mudar. Cada quadro leva as horas do relógio do computador, e a página acerta a diferença entre os dois relógios pela resposta mais rápida que já viu, como faz o NTP. Falta nessa conta só o que a página não consegue ver: o tempo do vidro do celular.

Medido em um notebook com Windows 11, com imagens inventadas em 1920x1080, sem rede: uma tela inteira em JPEG levava de 13 a 21 ms em um núcleo e passou a 4 ms em quatro; em vídeo leva 7 ms. A mesma imagem em movimento pesou 22 KB em vídeo e 123 KB em JPEG.
