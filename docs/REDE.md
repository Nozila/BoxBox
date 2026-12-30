# Rede própria do Box Box

Um caminho nosso entre o celular e o computador, sem instalar nada no celular. Está construído e passa nos testes deste repositório, com o programa, o carteiro e um celular em código. **Ainda não foi testado em um iPhone ou Android de verdade, nem revisado por outra pessoa.** Para usar, crie o seu [carteiro](../carteiro).

O código está em [`src/Net.cs`](../src/Net.cs) (computador), [`src/painel/rede.js`](../src/painel/rede.js) (celular) e [`carteiro/`](../carteiro) (o meio).

## O que muda para quem usa

| | Com o Tailscale | Com a rede própria |
|---|---|---|
| Instalar no computador | Tailscale | Nada |
| Instalar no celular | Tailscale | Nada, só apontar a câmera para o código |
| Conta | Do Tailscale | No celular, nenhuma. Para criar o carteiro, da Cloudflare, ou nenhuma se rodar em casa |
| Quem está no meio | O Tailscale, sem ler o conteúdo | O seu carteiro, sem ler o conteúdo |
| Alcance | Qualquer programa entre os seus aparelhos | Só o painel do Box Box |

O Tailscale continua como opção.

## Como funciona

1. O computador e o celular abrem, cada um, uma conexão de saída para o **carteiro**. Nenhuma porta é aberta em casa.
2. O código QR leva a impressão digital das chaves do computador, um segredo que vale 15 minutos e três aparelhos, e o endereço do carteiro. O celular lê pela câmera, então o carteiro nunca participa da apresentação.
3. O carteiro entrega ao celular as chaves públicas do computador. O celular só continua se elas baterem com a impressão digital do código.
4. Daí em diante tudo viaja cifrado de ponta a ponta. O carteiro entrega pacotes que não consegue abrir.

Pelo mesmo caminho passa a [tela ao vivo](TELA-AO-VIVO.md), que vem desligada e tem as próprias travas.

## Com o computador desligado

É opcional, em Ajustes, Conexões.

1. **O que você já viu.** O celular guarda a conversa recente e o seu dia, e o app abre sem o computador.
2. **Recados.** O que você escreve é fechado no celular com a apresentação `IK` do Noise, então só o seu computador abre e ele sabe de qual aparelho veio. Espera no carteiro por até 14 dias, até 30 recados. O mesmo recado também fica no celular até o computador confirmar, e conta uma vez só.
3. **Ao voltar**, o computador põe a conversa no lugar e faz o que é simples, como anotar ou marcar. O que mexe nele não é feito sozinho: horas depois, desligar ou apagar algo pode não ser mais o que você quer. Ele conta e espera você pedir de novo.
4. **Avisos.** O computador deixa no carteiro os lembretes dos próximos 7 dias, um pacote para cada celular, cifrado como manda a [RFC 8291](https://www.rfc-editor.org/rfc/rfc8291) e assinado como manda a [RFC 8292](https://www.rfc-editor.org/rfc/rfc8292). Na hora, o carteiro pergunta se o computador está acordado. Só avisa se ninguém responder.
5. **Perguntar sem o computador.** O celular não fala com nenhuma IA e não recebe a chave: a pergunta espera, cifrada, e o computador responde quando volta.

O carteiro aceita recado só de quem tem um segredo que muda quando você desconecta um aparelho. Ele vê a hora de cada lembrete e o endereço de aviso do celular, nunca o texto. Rodando em casa, guarda tudo na memória e perde se for fechado; na Cloudflare, guarda no espaço da sua conta.

## Direto, sem o carteiro no meio

Vem desligado. Liga no computador, em Ajustes, Conexões, "Falar direto com o celular".

1. O celular e o computador continuam se encontrando pelo carteiro. Por essa conversa já cifrada, um conta ao outro por onde pode ser achado.
2. Os dois tentam se alcançar. Quem responde primeiro vale: o endereço da rede de casa ou o da internet. O navegador chama isso de WebRTC; o nosso lado está em [`src/Straight.cs`](../src/Straight.cs), escrito a partir dos textos públicos: [ICE](https://www.rfc-editor.org/rfc/rfc8445), [STUN](https://www.rfc-editor.org/rfc/rfc8489), [DTLS 1.2](https://www.rfc-editor.org/rfc/rfc6347), [SCTP](https://www.rfc-editor.org/rfc/rfc9260) e [canal de dados](https://www.rfc-editor.org/rfc/rfc8831).
3. Dentro desse canal acontece uma segunda apresentação `IK`, igual à do carteiro. O computador só aceita nela o mesmo aparelho que pediu.
4. Se não abrir, ou se cair, tudo segue pelo carteiro, e o celular tenta de novo depois. Um pedido de leitura cortado no meio é refeito sozinho. Um que faz alguma coisa não é, porque poderia acontecer duas vezes.

**O que isso muda na segurança.** Nada novo protege o conteúdo: quem protege é o mesmo Noise. Um erro nas camadas de baixo pode cortar a linha, não abri-la. O que aumenta é a parte que lê pacotes de fora, por isso ela só existe enquanto um aparelho convidado pede, responde só a quem sabe a senha daquela tentativa, aceita no máximo quatro linhas, uma por aparelho, e tem testes com pacotes cortados, repetidos, fora de ordem e com tamanho mentiroso. Um aparelho convidado fica sabendo os endereços do computador na rede de casa.

**Quem mais fica sabendo.** Para descobrir o próprio endereço na internet, cada lado pergunta a `stun.cloudflare.com`, que é [gratuito](https://developers.cloudflare.com/realtime/turn/faq/). Ele vê o endereço IP de quem pergunta, e nada da conversa.

**O que não dá para fazer de graça e sem um ponto na internet.** Os dois precisam de um lugar para se encontrar, e esse lugar é o carteiro. E há redes, como a de muitas operadoras e empresas, em que o caminho direto [é impossível e só um intermediário resolve](https://www.rfc-editor.org/rfc/rfc8656). Nelas o carteiro continua levando tudo.

## Segurança

- **Autoral no caminho, nunca na cifra.** Criptografia inventada é a que quebra. A apresentação segue um padrão público revisado, o [Noise](https://noiseprotocol.org/noise.html): `IKpsk1` na primeira vez e `IK` depois, com P-256, AES-256-GCM e SHA-256. As contas são feitas pelo Windows e pelo navegador. O Noise descreve a curva 25519; usamos P-256 porque as duas pontas já têm a dela pronta.
- Chave nova a cada conexão, para que uma chave roubada não abra conversas antigas.
- Mensagens numeradas: repetir, cortar, alterar ou trocar a ordem de uma derruba a conexão.
- Cada celular tem a própria chave, que o navegador guarda sem deixar nem a nossa página ler. Desconectar em Ajustes corta na hora.
- O endereço de cada computador no carteiro é feito das próprias chaves, e ele prova que as tem ao entrar. Ninguém toma o lugar.
- Pela rede só se chega ao painel. As ações seguem as mesmas travas de sempre.

**O que o carteiro ainda vê:** o endereço IP dos dois lados, os horários e o tamanho dos pacotes, arredondado de 128 em 128 bytes.

**O ponto mais delicado:** a página do painel vem de um endereço na internet. Quem controlar esse endereço poderia trocar a página por outra que lê tudo. Por isso o caminho recomendado é um carteiro seu, e os arquivos têm SHA-256 publicado. Isso reduz o risco, mas não o elimina.

**A exceção:** WhatsApp e Teams entregam mensagens em um endereço público, sem a nossa cifra. O computador confere a assinatura de cada uma.

## O que falta

- Testar em iPhone e Android de verdade, com os avisos, e passar por revisão de outra pessoa.
- Testar a ligação direta entre redes diferentes de verdade, e ver se o firewall do Windows pergunta algo na primeira vez.

**Por que não uma VPN completa.** Ela pediria um aplicativo nas lojas e um driver ou serviço no Windows. É muito mais código com permissão alta para chegar ao mesmo painel.
