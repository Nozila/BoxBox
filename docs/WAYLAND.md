# Wayland: como funciona e o que falta

No Wayland um programa não alcança o outro sem passar pelos portais do sistema (xdg-desktop-portal), que perguntam para a pessoa em uma janela deles. A linha de comando em Rust lê janelas e aperta botões pela acessibilidade, como no X11, e usa os portais para o resto.

**Ainda não foi usado em um GNOME ou KDE de verdade.** O que está provado e o que não está vem no fim.

## O que cada coisa usa

| O que faz | Portal | O que a pessoa vê |
|---|---|---|
| Apertar teclas | RemoteDesktop, só teclado | Uma pergunta do sistema, uma vez por pedido |
| Ler o que foi copiado | Clipboard, na mesma sessão das teclas | A mesma pergunta |
| Arrastar | RemoteDesktop, só mouse, e ScreenCast de uma janela | Outra pergunta, em que ela escolhe a janela |
| Clicar ou riscar por um ponto da imagem | A mesma sessão de arrastar | A mesma pergunta, uma vez por janela |
| Deixar o mouse em cima, só para ler | A mesma sessão, se ela já foi permitida | Nada: não é pedida só para olhar |
| Imagem da janela | Screenshot versão 3, alvo "janela da frente" | A pergunta do sistema na primeira vez |
| Imagem onde esse alvo não existe | Screenshot com `interactive`, a captura do próprio sistema | Ela mesma tira a imagem da janela, até três vezes por pedido |

- A conexão D-Bus é própria e fica aberta (`nucleo/linha/src/linux/dbus.rs`), porque a permissão morre com ela. Nenhuma biblioteca nova.
- O arquivo aberto que traz o texto copiado chega pelo socket. A biblioteca padrão do Rust ainda não recebe isso, então essa parte fica em `nucleo/sistema/src/line.rs`, a única caixa onde `unsafe` é permitido.
- Nunca é pedido que o sistema lembre a permissão (`persist_mode` e `restore_token` não são usados). Se um dia houver essa escolha, ela é da pessoa.
- Recusado, encerrado ou sem resposta em 2 minutos: não pergunta de novo no mesmo pedido. Parar tira a pergunta da tela.

## As travas

São as mesmas do X11 e decidem antes de qualquer pedido ao portal: terminal, banco, senha e janela particular são recusados. Além delas:

- Depois de uma pergunta do sistema a tela é lida de novo e as regras decidem de novo.
- Tecla, arrasto e imagem só acontecem com a janela certa na frente, dita pela acessibilidade. Se ela não está, ou não dá para saber, recusa. No Wayland só a pessoa traz uma janela para a frente.
- Imagem da tela inteira é recusada, porque poderia mostrar algo particular. A imagem é jogada fora se a janela deixou de ser a da frente ou se a forma não bate. O arquivo que o portal cria é apagado logo depois.
- Imagem tirada pela mão da pessoa só vale se tiver o tamanho exato da janela que está em uso e se nenhuma outra aberta tiver o mesmo. Fora disso é jogada fora sem ninguém ver.
- Arrastar exige que a janela escolhida tenha o tamanho da que foi lida, e que não haja outra aberta do mesmo tamanho. Se ao apertar o botão a janela deixa de ser a da frente, solta na hora.
- Só vale resposta que venha do próprio portal: outro programa da sessão não consegue dizer "sim" no lugar dele.

## Limites conhecidos

- **Imagem:** o alvo "janela da frente" é novo no portal. Na data deste texto o código do portal do KDE não tem essa opção, e a do GNOME não foi conferida. Onde não existe, a pessoa tira a imagem pela captura do sistema. Se ela sair com sombra ou borda, o tamanho não bate e é descartada. O caminho sem a mão dela é receber a imagem pelo PipeWire (ScreenCast), que exige memória compartilhada e um protocolo inteiro a mais: não foi feito.
- **Arrastar no KDE:** o portal dele só oferece a tela inteira nesse tipo de sessão, então é recusado. O que foi copiado também não é oferecido ali.
- **Arrastar no GNOME:** se o tamanho que o sistema diz contar a sombra da janela e o do programa não, ele recusa.
- Uma janela que não se descreve para a acessibilidade não entra na conta das que têm o mesmo tamanho. Se a pessoa escolher uma delas, o botão pode descer e subir ali uma vez antes de ser percebido.
- O mouse fica onde o arrasto acabou: o portal não diz onde ele estava.
- O portal responde antes de o ambiente gráfico obedecer. Uma tecla que o ambiente ignora não vira erro; quem percebe é a leitura seguinte da tela.

## O que os testes provam

- Os bytes do D-Bus, contra mensagens escritas por outro programa, e que mensagens hostis são recusadas (tamanhos falsos, listas enormes, uma coisa dentro da outra sem fim).
- O caminho todo com um portal inventado em um socket de verdade: aceito, recusado, encerrado no meio, demorado, sem resposta, conexão que cai e resposta falsa de outro programa.
- No Ubuntu dos testes, o `dbus-daemon` e o `xdg-desktop-portal` de verdade, com um ambiente gráfico de mentira atrás (`nucleo/linha/tests/portal.py`): teclas, copiado, recusa e janela errada. A imagem não entra ali, porque a versão do Ubuntu 24.04 é anterior ao alvo "janela da frente".

Não há teste com um ambiente Wayland de verdade: os portais do GNOME e do KDE precisam da área de trabalho inteira e de alguém que responda à pergunta. **Falta uma pessoa usar no GNOME e no KDE** antes de chamar isso de pronto.

Referência: [RemoteDesktop](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.RemoteDesktop.html), [ScreenCast](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.ScreenCast.html), [Screenshot](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Screenshot.html), [Clipboard](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Clipboard.html), [Request](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Request.html), [D-Bus](https://dbus.freedesktop.org/doc/dbus-specification.html).
