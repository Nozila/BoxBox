# Segurança

**Relatar um problema:** use "Report a vulnerability", na aba Security deste repositório. Não abra um relato público.

## Como o Box Box é dividido

- O programa comum roda sem privilégio de administrador.
- Uma parte pequena roda como administrador, em `C:\Program Files\BoxBox`, que programas comuns não conseguem alterar. Ela aceita só números dentro de limites fixos: clock e ajuste de tensão da placa, e contagem de FPS.
- Quem abre essa parte é uma tarefa do próprio Windows, com uma lista de variáveis feita por ela. O que um programa comum grava nas variáveis do usuário, como `COR_PROFILER`, `COMPlus_*`, `PATH` e `TEMP`, não chega até lá.
- O ThrottleStop é de outra pessoa e não vem com o Box Box. Se você já o usa, o Liberar guarda o seu arquivo, neste computador, onde programas comuns não alteram, e só se ele tiver a assinatura da TechPowerUp. Ele abre com variáveis feitas pelo Windows, e dos ajustes que estavam na sua pasta não entra o que nomeia programa ou lugar do disco. Sem a assinatura, o Box Box não o abre com permissão.
- **O que o Liberar não consegue impedir:** a pergunta do Windows abre o Box Box da sua pasta, com as variáveis da sua conta. O .NET obedece a algumas delas antes da primeira linha do programa. Antes de perguntar, o Box Box procura essas variáveis e arquivos estranhos ao lado dele e para se achar. Isso pega o que foi deixado ali, mas não um programa malicioso que esteja rodando na sua conta naquele instante. O mesmo vale para desinstalar e para mudar um programa que abre para todos.
- No Liberar, só é copiado o mesmo arquivo que o Windows abriu, conferido byte a byte com o que está na memória.
- Depois do primeiro sim, essa parte se atualiza sozinha. Os outros programas só conseguem pedir "veja se há versão nova", sem dizer qual, de onde nem para onde, e ela olha no máximo uma vez por hora. Quem baixa, confere e troca é uma tarefa que roda como o próprio Windows, fora do alcance das variáveis, do proxy, dos certificados e das pastas do usuário. Ela só aceita versão publicada neste repositório, maior que a instalada, por HTTPS em endereços do GitHub, com o SHA-256 igual ao da mesma publicação. Não troca com jogo aberto e volta para a anterior se a nova não responder. Quem controla a conta deste repositório controla essa atualização.
- Não instala driver próprio e não entra no processo do jogo.
- Comando no terminal nasce desligado. Ligado, cada um aparece inteiro e um sim vale para um comando.
- Ação repetida em jogo é recusada onde há anti-cheat. O Box Box não esconde de ninguém que o comando veio de um programa.
- A ligação com o WhatsApp roda em um processo separado, só responde ao seu número, e trata mensagem encaminhada como conteúdo, nunca como ordem.
- Agente de programação só abre se você escolheu o programa, nunca com o Box Box como administrador, e não recebe dele arquivos nem terminal. Nenhuma permissão é respondida sozinha.
- A entrada para outros programas nasce desligada, escuta só em 127.0.0.1, exige chave e recusa páginas da internet. O que muda algo vira uma pergunta, e o sim é dado no Box Box.
- Pedido feito com o computador desligado nunca mexe nele sozinho quando ele volta.
- Conversas, passos, memórias, contas e chaves ficam cifrados pelo Windows, para a sua conta. Outro programa rodando nessa mesma conta consegue abri-los. O que é guardado, onde, como e o que não está protegido está em [docs/SEGURANCA.md](docs/SEGURANCA.md).
- Uma extensão que mudou depois de aprovada não é usada até um novo sim.
- Não cria exceção em antivírus. Se uma cópia pedir isso, ela não é daqui.

## Conferir um arquivo baixado

Cada versão traz o SHA-256 e um atestado do GitHub que liga o arquivo ao código que o gerou:

```powershell
Get-FileHash .\BoxBox.exe -Algorithm SHA256
```

```powershell
gh attestation verify .\BoxBox.exe --owner Nozila
```
