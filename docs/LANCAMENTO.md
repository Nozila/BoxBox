# Plano de lançamento

Objetivo: distribuir o Box Box de graça, sem estragar o computador de ninguém e sem depender de o usuário desligar o antivírus.

**Situação:** o código é público desde dezembro de 2026. A primeira versão para baixar é de teste, e a lista abaixo diz o que falta para deixar de ser.

## 1. Compilação conferível

O GitHub Actions compila e testa cada mudança. Os da versão leve rodam também no Linux e no macOS.

## 2. O que falta para sair do teste

| Item | Por quê |
|---|---|
| Instalar e desinstalar em uso real | O instalador e o desinstalador existem e passam nos testes em pasta e registro de teste. Falta usar os dois em um computador que nunca teve o Box Box |
| Teste do FPS, da bateria, das ventoinhas e do modo estabilidade | Ainda não conferidos na versão instalada |
| Teto de clock por processador | O valor no código é do i5-12500H |
| Leitura de placa AMD e Intel | Escrita e testada com respostas simuladas. Falta uma placa dedicada de verdade |
| Inglês | O programa, a conversa e o celular estão em inglês desde a 4.3. Falta alguém que fala inglês usar no dia a dia |
| Conferir em um segundo computador | Tudo até aqui rodou em um só |

## 3. Teste fechado

De 5 a 10 pessoas, com pelo menos um notebook de outra marca, um computador de mesa e um PC sem NVIDIA. Cada uma preenche o relato de compatibilidade.

**Pronto quando:** duas semanas sem queda causada pelo Box Box e com a desinstalação deixando o Windows como estava.

## 4. Versão estável

- Deixar de marcar como pré-lançamento.
- Cada versão sai com SHA-256 e atestado de origem do GitHub.
- Depois, pedir entrada no winget.

## Antivírus

Nenhum passo garante alerta zero. A ordem que mais ajuda:

1. **Origem conferível (feito):** código aberto, compilado no GitHub, com SHA-256 e atestado.
2. **Alarme falso (falta):** enviar a versão à Kaspersky e à Microsoft. Os dois pedem que o autor aceite os termos, e a Microsoft pede conta. A consulta pública da Kaspersky não tinha registro da 4.1.0 em 26 de dezembro de 2026.
3. **Assinatura digital gratuita (falta):** pedir à SignPath Foundation, que só aceita projeto já lançado. Ela exige licença aberta em tudo, política de privacidade, verificação em duas etapas, desinstalação e um sim humano em cada versão. O programa assinado sairia no nome da fundação. O formulário pede também sinais de que o projeto já é usado por outras pessoas, então faz mais sentido enviar depois do teste fechado. Não há garantia de aceite. As regras de quem assina estão em [ASSINATURA.md](ASSINATURA.md). A assinatura da Microsoft custa cerca de 10 dólares por mês, e o que achamos sobre pessoas físicas só fala em Estados Unidos e Canadá.
4. **SmartScreen:** programa novo mostra aviso mesmo assinado, até juntar downloads. Isso pode levar semanas, e o certificado mais caro não pula mais essa etapa. Sem assinatura, a contagem recomeça a cada versão. O Controle Inteligente de Aplicativos do Windows 11 pode bloquear sem opção de abrir.

O que não fazer: criar exceção sozinho, embaralhar o código, ou mudar o programa só para o alerta sumir.

## Decisões tomadas até alguém dizer o contrário

- **Licença GPL-3.0:** quem distribuir uma versão modificada precisa abrir o código dela. Vender não é proibido.
- **Biblioteca do fabricante fica fora do pacote:** o Box Box usa a cópia que já está no computador.

## Fontes

[Condições da SignPath](https://signpath.org/terms), [SmartScreen para quem publica programas](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation), [envio ao winget](https://learn.microsoft.com/en-us/windows/package-manager/package/repository), [alarme falso na Kaspersky](https://support.kaspersky.com/ca/1870), [alarme falso na Microsoft](https://learn.microsoft.com/en-us/defender-xdr/developer-faq).
