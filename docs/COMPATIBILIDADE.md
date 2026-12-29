# Compatibilidade

Regra do projeto: **comando de firmware só vai para modelo testado.** O mesmo número pode significar outra coisa em uma placa parecida. No G5 MF, por exemplo, um dos valores do comando de ventoinha deixa as ventoinhas mais lentas com o processador a 95 °C.

A lista fica em `Machine.Tested`, em `src/Engine.cs`, e compara fabricante e modelo gravados na BIOS. Fora dela, o Box Box nem carrega a biblioteca do fabricante, e a tela troca os controles que não valem por uma explicação.

**O que foi conferido de verdade:** só um computador, o G5 MF. A leitura pelo driver da Intel respondeu no vídeo integrado dele. A da AMD só foi testada com respostas simuladas. Nenhuma das duas rodou em uma placa dedicada.

| Parte | De que depende | Em outros computadores |
|---|---|---|
| Partidas, quedas e mudanças | Registros do Windows | Deve funcionar |
| FPS | Eventos gráficos do Windows (DXGI), com permissão de administrador | Deve funcionar em qualquer placa. Jogos em OpenGL ou Vulkan podem não aparecer |
| Placa NVIDIA: leitura, undervolt, limite de clock e ajustes do driver | Driver da NVIDIA (NVML e NVAPI) | Deve funcionar em outras placas NVIDIA |
| Placa AMD ou Intel: temperatura, uso e memória | O próprio Windows (WDDM e contadores) | Deve funcionar com driver recente. Vídeo integrado pode não informar a temperatura |
| Placa AMD ou Intel: clock e consumo | O driver da marca (ADL e IGCL) | Deve funcionar. No vídeo integrado da Intel o consumo fica sem número, porque o medidor é do chip inteiro |
| Placa AMD ou Intel: energia, clock, voltagem, ventoinhas e as opções de imagem | O driver da marca (ADLX e IGCL) | Só testado com respostas simuladas. Aparece apenas o que o driver diz aceitar, e volta ao original quando o jogo fecha |
| Limite de temperatura da placa NVIDIA | Driver da NVIDIA (NVML) | Só aparece quando a placa informa a faixa. Muitos notebooks não informam |
| Resposta do comando à imagem | Registro que jogos com NVIDIA Reflex deixam no Windows | Falta conferir com jogo de verdade. Mede até o quadro sair do jogo, sem contar a tela |
| Clock de cada núcleo | Contadores do Windows | Deve funcionar. A relação entre núcleos rápidos e pequenos vem do fabricante e é medida em cada computador |
| Conselhos | O que foi medido no próprio computador | Deve funcionar. Precisa de 1 hora de jogo medida |
| Jogos instalados | Steam, Epic, GOG, Xbox, Riot, EA, Ubisoft, Battle.net e pastas de jogos em qualquer disco | Deve funcionar |
| Ajustes gráficos de cada jogo | O arquivo do próprio jogo | Deve funcionar nos jogos reconhecidos |
| Modo de energia do Windows | Função do Windows | Deve funcionar. Substitui o modo do fabricante quando o modelo não foi testado |
| Potência e clock do processador | Contadores do Windows | Deve funcionar em Intel. Em AMD falta conferir |
| Temperatura do processador | Zona térmica do Windows, conferida com o firmware | Só aparece depois que a zona é vista mudando, porque muitas placas-mãe deixam um número fixo. Se nenhuma mudar, fica sem número |
| Termostato | A temperatura acima | Desligado, porque a zona do Windows pode não ser a do processador. O clock máximo já é lido de cada processador |
| Ventoinhas, energia, bateria e teclado | Biblioteca InsydeDCHU do fabricante | Só G5 MF |
| Gravador próprio, repetição e foto | Cópia da tela (Desktop Duplication) e Media Foundation do Windows | Falta conferir com jogo de verdade em qualquer placa. Tela girada ou em HDR ainda não grava |
| Cor, HDR, taxa e escala por jogo | Funções de tela do Windows | Falta conferir. Com HDR ligado, cor e brilho ficam como estão |
| Ações repetidas em jogo | Teclado e mouse do Windows | Só offline, com acordo da pessoa, e recusadas onde há anti-cheat |
| Agente | A descrição de tela que os programas dão ao Windows (UI Automation) | Deve funcionar em qualquer computador. Programas que não se descrevem precisam da imagem da janela, que é uma escolha da pessoa |

## Linux e macOS

O programa completo é só para Windows. A [versão leve](../leve) conversa, lembra, mede e mexe no computador com o seu sim:

**Conversa:** lembretes com aviso do sistema, timers, listas, notas, contas e perguntas sobre o computador, em português e em inglês. No Linux, o aviso usa o `notify-send`. As perguntas livres precisam do Ollama, do LM Studio ou do llama.cpp abertos no mesmo computador.

**Agente:** arquivos, programas e sites pelos comandos do próprio sistema. Janelas pela acessibilidade: System Events no macOS, com permissão de Acessibilidade e Automação, e AT-SPI no Linux. Programas que não se descrevem ao sistema, como alguns feitos em Electron e muitos jogos, não podem ser lidos. No macOS, o Chrome pode mostrar pouco da página.

**Leituras:**

| | Linux | macOS |
|---|---|---|
| Processador: uso e memória RAM | Sim | Sim |
| Processador: clock e temperatura | Se o sistema informar | Não |
| Processador: consumo | Só quando o sistema deixa ler sem administrador | Não |
| Placa NVIDIA | Sim, com o `nvidia-smi` | Não existe |
| Placa AMD | Sim | Só o uso |
| Vídeo Intel | O que o driver informar | Só o uso |
| Ventoinhas | Se o sistema informar | Não |

Os testes dela rodam em computadores do GitHub com os dois sistemas. Ainda não foi usada em um computador de jogo.

## Como um modelo entra na lista

1. Alguém com o computador abre um relato de compatibilidade.
2. Primeiro só leitura: tipo de teclado, temperatura e rotação, comparadas com outro programa.
3. Depois um comando por vez, com o computador frio, sem jogo, e com o valor original anotado.
4. Ventoinhas: a rotação tem que subir no máximo e voltar no automático.
5. O modelo exato entra na lista com o nome de quem testou.

## Prováveis próximos

Outros Gigabyte G5 e G7 e notebooks de base Clevo que usam o mesmo Control Center. É uma suposição pela semelhança do programa, ainda sem teste.

Notebooks de outras bases e computadores de mesa precisam de um módulo próprio para ventoinhas e luz. Para eles, o caminho mais curto é manter o modo reduzido.
