# Plano de lançamento

Objetivo: distribuir o Cerne de graça, sem estragar o computador de ninguém e sem depender de o usuário desligar o antivírus.

## 1. Repositório privado

- Subir o código, compilar e testar no GitHub Actions.
- Fazer telas para o README sem arte de jogos, que tem dono.

**Pronto quando:** a compilação do GitHub passa. Os testes foram escritos no G5 MF, então alguns podem precisar de ajuste numa máquina sem NVIDIA e sem som.

## 2. O que falta no programa antes de abrir

| Item | Por quê |
|---|---|
| Desinstalar por completo | Hoje não existe. Precisa remover as tarefas, a pasta em Arquivos de Programas e a abertura com o Windows |
| Teste do FPS, da bateria, das ventoinhas e do modo estabilidade | Ainda não conferidos na versão instalada |
| Teto de clock por processador | O valor no código é do i5-12500H |
| Leitura de placa AMD e Intel | Hoje só NVIDIA |
| Inglês | O programa só fala português |
| Conferir em um segundo computador | Tudo até aqui rodou em um só |

## 3. Teste fechado

De 5 a 10 pessoas, com pelo menos um notebook de outra marca, um computador de mesa e um PC sem NVIDIA. Cada uma preenche o relato de compatibilidade.

**Pronto quando:** duas semanas sem queda causada pelo Cerne e com a desinstalação deixando o Windows como estava.

## 4. Abrir ao público

- Mudar o repositório para público e publicar como pré-lançamento.
- Cada versão sai com SHA-256 e atestado de origem do GitHub.
- Depois, pedir entrada no winget.

## Antivírus

Nenhum passo garante alerta zero. A ordem que mais ajuda:

1. **Origem conferível:** código aberto, compilado no GitHub, com SHA-256 e atestado.
2. **Alarme falso:** enviar cada versão à Kaspersky e à Microsoft antes de publicar.
3. **Assinatura digital gratuita:** pedir à SignPath Foundation depois do primeiro lançamento. Ela exige licença aberta, projeto já lançado e mantido, reputação verificável, compilação automática, verificação em duas etapas e desinstalação. Não há garantia de aceite para projeto novo.
4. **SmartScreen:** programa novo mostra aviso mesmo assinado, até juntar downloads. Sem assinatura, a contagem recomeça a cada versão. O Controle Inteligente de Aplicativos do Windows 11 pode bloquear sem opção de abrir.

O que não fazer: criar exceção sozinho, embaralhar o código, ou mudar o programa só para o alerta sumir.

## Decisões tomadas até alguém dizer o contrário

- **Licença GPL-3.0:** quem distribuir uma versão modificada precisa abrir o código dela. Vender não é proibido.
- **Biblioteca do fabricante fica fora do pacote:** o Cerne usa a cópia que já está no computador.

## Fontes

[Condições da SignPath](https://signpath.org/terms), [SmartScreen para quem publica programas](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation), [envio ao winget](https://learn.microsoft.com/en-us/windows/package-manager/package/repository), [alarme falso na Kaspersky](https://support.kaspersky.com/ca/1870), [alarme falso na Microsoft](https://learn.microsoft.com/en-us/defender-xdr/developer-faq).
