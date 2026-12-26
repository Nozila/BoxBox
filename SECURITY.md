# Segurança

**Relatar um problema:** use "Report a vulnerability", na aba Security deste repositório. Não abra um relato público.

## Como o Box Box é dividido

- O programa comum roda sem privilégio de administrador.
- Uma parte pequena roda como administrador, em `C:\Program Files\Cerne`, que programas comuns não conseguem alterar. Ela aceita só números dentro de limites fixos: clock e ajuste de tensão da placa, e contagem de FPS.
- Não instala driver próprio e não entra no processo do jogo.
- Não cria exceção em antivírus. Se uma cópia pedir isso, ela não é daqui.

## Conferir um arquivo baixado

Cada versão traz o SHA-256 e um atestado do GitHub que liga o arquivo ao código que o gerou:

```powershell
Get-FileHash .\Cerne.exe -Algorithm SHA256
```

```powershell
gh attestation verify .\Cerne.exe --owner Nozila
```
