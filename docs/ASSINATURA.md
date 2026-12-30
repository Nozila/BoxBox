# Política de assinatura

**Situação:** o Box Box ainda não tem assinatura digital. Este documento diz como ela será usada quando existir.

- **O que será assinado:** só o `BoxBox.exe` compilado pelo GitHub a partir de uma versão marcada neste repositório. Nada feito em computador de alguém.
- **Quem altera o código:** [Nozila](https://github.com/Nozila). Mudança de outra pessoa entra por pedido, depois de revisada.
- **Quem aprova cada assinatura:** [Nozila](https://github.com/Nozila), à mão, versão por versão, com verificação em duas etapas na conta.
- **Nenhum programa de terceiros será assinado** com o nosso certificado. O que o Box Box baixa quando você pede está em [TERCEIROS.md](../TERCEIROS.md) e mantém a assinatura do dono.
- **Privacidade:** [PRIVACY.md](../PRIVACY.md). This program will not transfer any information to other networked systems unless specifically requested by the user.
- **Remoção:** pela lista de aplicativos do Windows. A tela diz o que sai e o que fica. Ficam os arquivos que você fez com ele, os ajustes que você aplicou nos jogos e no driver de vídeo e o que foi gravado na memória do mouse.

Até lá, cada versão traz o SHA-256 e um atestado do GitHub que liga o arquivo ao código. Veja [como conferir](../SECURITY.md#conferir-um-arquivo-baixado).

## Assinatura própria da parte com permissão (pronta, desligada)

Hoje a parte com permissão confia na página de versões deste repositório: HTTPS do GitHub e o `SHA256SUMS.txt` da mesma publicação. Isso protege do caminho e de arquivo estragado, mas não de alguém que tome a conta e publique uma versão falsa. Uma chave guardada fora do GitHub fecha essa porta.

Para ligar, só quem é dono do projeto pode criar a chave, e a metade secreta nunca vai para o repositório nem para o GitHub Actions:

1. Crie uma chave RSA de 3072 bits ou mais e guarde a metade secreta fora do computador, com cópia.
2. Ponha a metade pública, no formato XML do .NET (`<RSAKeyValue>…</RSAKeyValue>`), em `Owner`, no arquivo `src/Steward.cs`.
3. Em cada versão, assine estas três linhas, com quebra LF também na última, e anexe o resultado em base64 como `BoxBox.exe.assinatura`:

```
BoxBox
v4.10.0
<SHA-256 do BoxBox.exe, em minúsculas>
```

```
openssl dgst -sha256 -sign chave.pem linhas.txt | openssl base64 -A > BoxBox.exe.assinatura
```

A partir da versão que levar a chave, a parte com permissão recusa publicação sem assinatura boa. Se a chave se perder, ninguém recebe mais versão sozinho: cada pessoa terá de tocar em Liberar de novo.
