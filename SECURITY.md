# Segurança

**Relatar um problema:** use "Report a vulnerability", na aba Security deste repositório. Não abra um relato público.

## Como o Box Box é dividido

- O programa comum roda sem privilégio de administrador.
- Uma parte pequena roda como administrador, em `C:\Program Files\BoxBox`, que programas comuns não conseguem alterar. Ela aceita só números dentro de limites fixos: clock e ajuste de tensão da placa, e contagem de FPS.
- Não instala driver próprio e não entra no processo do jogo.
- Comando no terminal nasce desligado. Ligado, cada um aparece inteiro e um sim vale para um comando.
- Ação repetida em jogo é recusada onde há anti-cheat. O Box Box não esconde de ninguém que o comando veio de um programa.
- A ligação com o WhatsApp roda em um processo separado, só responde ao seu número, e trata mensagem encaminhada como conteúdo, nunca como ordem.
- Pedido feito com o computador desligado nunca mexe nele sozinho quando ele volta.
- Não cria exceção em antivírus. Se uma cópia pedir isso, ela não é daqui.

## Conferir um arquivo baixado

Cada versão traz o SHA-256 e um atestado do GitHub que liga o arquivo ao código que o gerou:

```powershell
Get-FileHash .\BoxBox.exe -Algorithm SHA256
```

```powershell
gh attestation verify .\BoxBox.exe --owner Nozila
```
