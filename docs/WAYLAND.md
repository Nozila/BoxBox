# Wayland: o que falta e o plano

A linha de comando em Rust lê janelas e aperta botões no Wayland pela acessibilidade, como no X11. Apertar teclas, arrastar, ver a imagem de uma janela e saber o que foi copiado ela **recusa e diz por quê**. No Wayland um programa não alcança o outro sem passar pelos portais do sistema (xdg-desktop-portal), que perguntam para a pessoa em uma janela deles.

## Por que ainda não está feito

- A permissão vale enquanto a conexão D-Bus que a pediu estiver aberta. O `busctl`, usado hoje para a acessibilidade, abre uma conexão a cada chamada e a permissão morreria na hora. É preciso um cliente D-Bus próprio, que fique aberto.
- Os testes automáticos não têm um ambiente Wayland com portal e alguém para aceitar a janela. O que fosse escrito iria para a pessoa sem nunca ter rodado.

## Plano, nesta ordem

1. **Cliente D-Bus pequeno**, no mesmo estilo do cliente X11 (`nucleo/linha/src/linux/x11.rs`), sem biblioteca nova: autenticação EXTERNAL, chamada, resposta e sinal. Testado contra o `dbus-daemon`, que os testes já instalam.
2. **Teclas e mouse** pelo portal RemoteDesktop: `CreateSession`, `SelectDevices`, `Start`, e então `NotifyKeyboardKeysym` e `NotifyPointer...`. Cada chamada responde no sinal `Response`: 0 aceito, 1 recusado, 2 outro fim. Recusado é recusado: o agente não pede de novo no mesmo pedido.
3. **Imagem** pelo portal Screenshot. A versão 3 aceita só a janela da frente. Nas anteriores a imagem é da tela inteira e pode mostrar uma janela particular: nelas o Box Box continua recusando.
4. **Arrastar** precisa da posição na tela inteira, e no Wayland a acessibilidade só diz a posição dentro da janela. Exige o portal ScreenCast, que entrega a imagem pelo PipeWire. Fica por último, e talvez não valha a dependência.
5. **O que foi copiado** pelo portal Clipboard, dentro da mesma sessão do item 2.

As travas não mudam: decidem antes de qualquer pedido ao portal. O consentimento do sistema se soma à pergunta do Box Box e não a substitui.

Para testar: um portal inventado, em um `dbus-daemon` próprio do teste, que aceita, recusa e fecha a sessão no meio. Depois, uso de verdade no GNOME e no KDE antes de tirar a recusa.

Referência: [RemoteDesktop](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.RemoteDesktop.html), [Screenshot](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Screenshot.html), [Request](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Request.html).
