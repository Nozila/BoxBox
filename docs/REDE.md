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

- Testar em iPhone e Android de verdade, e passar por revisão de outra pessoa.
- **Falar direto quando os dois estão em casa.** A ideia era pular o carteiro, mas o navegador proíbe: uma página protegida não pode abrir conexão comum com um endereço da rede de casa, e sem proteção ele não libera a cifra. O caminho seria WebRTC, que é bem mais código.

**Por que não uma VPN completa.** Ela pediria um aplicativo nas lojas e um driver ou serviço no Windows. É muito mais código com permissão alta para chegar ao mesmo painel.
