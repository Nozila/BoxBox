# Carteiro

Leva as mensagens entre o seu celular e o seu computador quando os dois estão em redes diferentes. Não consegue ler nenhuma: o que passa por aqui já chega cifrado e só o outro lado tem a chave. Não registra endereços. Se você ligar o uso com o computador desligado, ele guarda recados e lembretes fechados até o computador voltar.

O mesmo endereço também entrega a página que você abre no celular.

## Criar o seu na Cloudflare

De graça, sem cartão, em uns 5 minutos.

[![Deploy to Cloudflare](https://deploy.workers.cloudflare.com/button)](https://deploy.workers.cloudflare.com/?url=https://github.com/Nozila/BoxBox/tree/main/carteiro)

1. Clique no botão, entre na Cloudflare (ou crie a conta) e confirme.
2. No fim aparece um endereço como `carteiro.seunome.workers.dev`. Copie.
3. No Box Box, abra **Ajustes, Conexões, Painel** e cole.

O plano gratuito aceita 100 mil pedidos por dia, e [20 mensagens contam como um](https://developers.cloudflare.com/durable-objects/platform/pricing/). Uma casa usa uma fração disso.

**Já tinha um carteiro?** Para usar com o computador desligado, atualize: na Cloudflare, refaça o passo 1 ou publique esta pasta de novo.

## Rodar em um computador ou servidor seu

Precisa do Node 20 ou mais novo. Não instala nenhum pacote.

```
node servidor.js --pagina pagina
```

Ele escuta só no próprio computador, na porta 8790. Ponha na frente algo que faça HTTPS, por exemplo o [Caddy](https://caddyserver.com/docs/quick-starts/reverse-proxy), e então acrescente `--atras-de-proxy`, para que o limite por endereço valha para quem está do outro lado. O Box Box só aceita endereço com conexão protegida.

Com Docker: `docker build -t carteiro . && docker run -p 127.0.0.1:8790:8790 carteiro`

## O que ele vê

O endereço IP dos dois lados, os horários e o tamanho dos pacotes, arredondado de 128 em 128 bytes. Com o computador desligado, também a hora de cada lembrete e o endereço de aviso do celular, nunca o texto.

**A parte que pede confiança é a página.** Quem controla o endereço poderia trocar a página por outra que lê tudo. Por isso o melhor carteiro é o seu. Os arquivos em `pagina` saem do próprio programa, com `BoxBox.exe --painel pasta`, e `pagina/SHA256SUMS.txt` deixa conferir.

**WhatsApp e Teams são exceção.** Esses serviços só entregam mensagens em um endereço público, então elas chegam em `/gancho/` sem a nossa cifra. O computador confere a assinatura de cada uma, mas quem cuida do carteiro poderia ler.

## Testes

```
node teste-nuvem.mjs
node teste-pedido.mjs
node teste-rede.mjs ..\BoxBox.exe
node telas-celular.mjs
```

O primeiro confere a lógica da versão da Cloudflare com uma imitação do serviço. O segundo confere que um pedido cortado no meio nunca é mandado outra vez sozinho. O terceiro liga o Box Box, o carteiro e um celular de verdade em código, com alguém no meio que grava e altera o que passa. O último serve a página do celular em `127.0.0.1` com um computador inventado, em cada estado: cheio, vazio, lendo, falhou, desligado, recusado e sem conexão. Com `fotos <pasta>`, ele tira as imagens em um navegador sem janela e mede botões pequenos, textos cortados, contraste e o que pula na tela.
