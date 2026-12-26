# Rede própria do Box Box

Plano, ainda não construído. Hoje o celular chega ao computador pelo Tailscale. A ideia é ter um caminho nosso, sem instalar nada no celular e sem criar conta.

## O que muda para quem usa

| | Hoje, com o Tailscale | Com a rede própria |
|---|---|---|
| Instalar no computador | Tailscale | Nada |
| Instalar no celular | Tailscale | Nada, só apontar a câmera para o código |
| Conta | Do Tailscale | Nenhuma |
| Quem está no meio | O Tailscale, sem ler o conteúdo | Um carteiro nosso, sem ler o conteúdo |
| Alcance | Qualquer programa entre os seus aparelhos | Só o painel do Box Box |

O Tailscale continua como opção.

## Como funciona

1. O computador e o celular abrem, cada um, uma conexão de saída para um **carteiro**. Nenhuma porta é aberta em casa.
2. O código na tela leva a chave pública do computador e um segredo que vale uma vez. O celular lê pela câmera, então o carteiro nunca participa da apresentação.
3. Tudo viaja cifrado de ponta a ponta. O carteiro só entrega pacotes que não consegue abrir.
4. O carteiro é pequeno, de código aberto, e qualquer pessoa pode rodar o seu e trocar o endereço em Ajustes.

## Segurança

- **Autoral no caminho, nunca na cifra.** Criptografia inventada é a que quebra. A apresentação segue um padrão público revisado, o [Noise](https://noiseprotocol.org/noise.html), com as funções prontas do Windows e do navegador.
- Chave nova a cada conexão, para que uma chave roubada não abra conversas antigas.
- Mensagens numeradas: repetir ou trocar a ordem de uma derruba a conexão.
- Cada celular tem a própria chave, e desconectar em Ajustes corta na hora.
- As ações seguem as mesmas travas de hoje. A rede não dá nenhum poder novo.

**O que o carteiro ainda vê:** o endereço IP dos dois lados, os horários e o tamanho dos pacotes.

**O ponto mais delicado:** a página do painel precisa vir de um endereço na internet. Quem controlar esse endereço poderia trocar a página por outra que lê tudo. Por isso ela sai deste repositório, com o SHA-256 publicado, e o computador recusa versões que não conhece. Isso reduz o risco, mas não o elimina.

## O que precisa ser decidido

- **Onde o carteiro mora.** Uma opção é o [Durable Objects, da Cloudflare](https://developers.cloudflare.com/durable-objects/platform/pricing/): o plano gratuito aceita 100 mil pedidos por dia, conta 20 mensagens recebidas como um, e não cobra tempo parado. Serve para começar, e o limite é dividido entre todo mundo que usar o carteiro padrão.
- **Endereço próprio** para a página e o carteiro. Tem custo anual.

## Etapas

1. Cifra e apresentação, com testes contra mensagem trocada, repetida, cortada e de outro aparelho.
2. Carteiro e conexão dos dois lados, com volta automática quando a rede cai.
3. Painel usando o caminho novo, com o Tailscale como reserva.
4. Mesma rede: se os dois estiverem em casa, falar direto, sem o carteiro.
5. Teste em iPhone e Android de verdade, e revisão por outra pessoa antes de virar padrão.

**Por que não uma VPN completa.** Ela pediria um aplicativo nas lojas e um driver ou serviço no Windows. É muito mais código com permissão alta para chegar ao mesmo painel.
