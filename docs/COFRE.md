# O cofre de contas

Estado: o núcleo existe em `nucleo/cofre` e é provado no GitHub. O lado do Box Box (`src/Locker.cs`, `src/Doorstep.cs`) existe, vem desligado, e nenhuma tela o usa.

Guarda contas (nome, onde entra, usuário, senha, código de 6 dígitos, notas) e chaves de serviços. Quem usa uma conta recebe só um apelido. O cofre põe o valor no lugar, depois de conferir onde esse lugar fica.

## O que ele protege
- **O arquivo.** AES-256-GCM. Fora deste PC não abre sem a senha da cópia ou o código do papel. Um byte mexido, e ele não abre.
- **De um programa comum do mesmo PC.** No Windows, o cofre é um processo separado, com a conta do sistema. Programa sem administrador não lista a pasta dele, não abre o processo e não atende no lugar dele. Só recebem resposta os programas da mesma pasta, dentro de `Program Files`.
- **Da IA e das extensões.** Nenhum pedido delas devolve o valor. A extensão recebe uma chave falsa, que só serve neste PC e para aquela conta.
- **De site parecido.** O endereço precisa ser igual, letra por letra. Subdomínio não entra sozinho. `http` não entra. Se a página muda enquanto digita, ele para.
- **De um programa que diz "a pessoa deixou".** Mostrar, copiar, exportar e mudar o lugar pedem uma assinatura do Windows Hello, ou a senha mestra, ou o papel. Cada pergunta serve uma vez. Só o código de 6 dígitos segue à vista: um sim vale por 5 minutos, para aquela conta. Olhar não aumenta o prazo, e trancar, mudar a conta ou atrasar o relógio encerra.

## O que ele não protege
- **Administrador.** Quem tem administrador lê a memória do cofre enquanto ele está aberto. A senha mestra ajuda só enquanto o cofre está trancado.
- **O navegador.** Depois de digitada, a senha está na página. A página, as extensões do navegador e um programa que lê o navegador podem pegá-la.
- **Gravador de teclado.** O que o Box Box digita também passa por ele.
- **Área de transferência.** O que foi copiado fica à vista por até 20 segundos. Não vai para o histórico nem para a nuvem do Windows.
- **Os 5 minutos do código.** Nesse tempo, um programa que tome conta do Box Box também lê o código daquela conta.
- **Uso indevido.** Um programa que tome conta do Box Box não leva a chave de um serviço, mas pode usá-la nesse serviço. Fica no registro.
- **Quem tem o seu dedo ou o seu PIN.**
- **Perder o papel e o PC.** Ninguém recupera.

## Antes de preencher
O Box Box olha onde está o teclado: o programa e quem o assinou, a página, cada quadro entre ela e o campo, e o campo. Tudo vem do Windows e do navegador. A regra fica só no cofre: todos os endereços precisam ser da conta, e senha só entra em campo que esconde as letras. Uma página que finge ser outra por dentro é recusada, porque a de verdade está sempre na lista.

A resposta é uma palavra, nunca o valor: quem diz onde o campo está é o Box Box, e um programa que o tenha tomado poderia mentir. **Por isso ainda falta decidir quem digita.** O cofre roda fora da tela da pessoa e não alcança o navegador.

O campo preenchido é coberto na foto que vai para a IA, e o que está nele não é lido em palavras. Se não dá para saber onde o campo está, não há foto.

## O que está provado
O fluxo `cofre` roda em Windows, Linux e Mac. No Windows, `nucleo/cofre/prova/maquina.ps1` abre o cofre com a conta do sistema, cria um usuário comum e tenta ler com ele a pasta e o processo. Também planta uma senha e a procura nos arquivos e na memória do cofre depois de guardada.

Falta provar: chip TPM de verdade (as máquinas do GitHub não têm), Windows Hello de verdade, digitação em um navegador de verdade e uma auditoria de fora. No Linux e no Mac existe só o núcleo, sem o processo separado.

## Criptografia
| Para quê | O que usa |
|---|---|
| Guardar | AES-256-GCM, chave nova a cada gravação (HKDF-SHA-256). ChaCha20-Poly1305 pronto como reserva |
| Senha mestra | Argon2id, 64 MiB, 3 voltas |
| Este PC | DPAPI na conta do sistema e, se houver, TPM. São necessários os dois |
| Falar com serviços | TLS 1.3, com X25519 e ML-KEM-768 juntos quando o serviço aceita |

O arquivo diz a versão e o algoritmo no começo. Trocar de algoritmo cifra tudo de novo, relê, confere e só então substitui.
