# Box Box leve

Conversa, lembretes, leituras e um agente que mexe no computador com o seu sim, em uma página, no Linux e no macOS. Precisa só do Python 3.8 ou mais novo.

```sh
python3 boxbox.py
```

A página abre no navegador, já liberada para você. O endereço que aparece no terminal funciona uma vez só.

**O que ele entende sozinho**, em português e em inglês:

- "me lembra de ligar para a Ana amanhã às 15h", "timer de 10 minutos", "todo dia às 8h, tomar o remédio"
- "põe leite e pão na lista", "anota que o cabo tem 2 metros"
- "qual a temperatura", "quanto de memória está em uso", "15% de 340"

**Com uma IA**, ele responde o resto. Abra o Ollama, o LM Studio ou o llama.cpp no mesmo computador, e o Box Box encontra. Endereço de fora é recusado. Para escolher outro, use `BOXBOX_IA=http://127.0.0.1:9000` e `BOXBOX_MODELO=nome`.

**No computador**, sem precisar de IA:

- "abre a calculadora", "abre o youtube", "pesquisa bolo de milho no google"
- "acha o arquivo contrato", "o que tem nos downloads", "lê o arquivo ata.txt"
- "organiza os downloads", "move contrato.pdf para documentos", "renomeia ata.txt para reunião", "apaga o arquivo rascunho.txt", "desfaz"
- "confere as permissões"

Com a IA, ele também lê a janela de um programa, clica e escreve: "abre o Notas e escreve a lista da festa". Cada passo aparece na página, com o botão **Parar**. Escrever "para" faz o mesmo.

**O que ele pergunta antes:** mexer em cada programa pela primeira vez, enviar, publicar, instalar, aceitar, apagar e qualquer mudança em arquivo. **O que fica só com você:** comprar, pagar, senha, código, cartão, banco, login, terminal e as permissões do sistema. Apagar é sempre mandar para a Lixeira. O sim só vale no próprio computador; do celular dá para parar.

**"Pronto" precisa de prova:** depois de clicar, ele lê a janela de novo e só diz que terminou com um texto que não estava lá antes. Sem isso, responde "Não consegui, porque…" e conta o que chegou a fazer.

**Permissões:** no macOS, ler e clicar em janelas pede Acessibilidade e Automação para o Terminal, em Ajustes do Sistema, Privacidade e Segurança. No Linux, usa o AT-SPI, que o GNOME já traz (`python3-gi` e `gir1.2-atspi-2.0` no Ubuntu). Quando falta algo, ele diz o quê.

**No celular:** instale o [Tailscale](https://tailscale.com/download) nos dois, com a mesma conta, e abra com `--celular`. O terminal mostra o endereço e um código que vale 15 minutos. Para outro código, escreva "novo código" na conversa. Para tirar os celulares, "desconecta os celulares".

**O que ele mede:** uso, clock, temperatura e consumo do processador e da placa, memória e ventoinhas. O que o sistema não informa aparece como "Sem leitura", nunca como um número inventado. A tabela por sistema está em [docs/COMPATIBILIDADE.md](../docs/COMPATIBILIDADE.md#linux-e-macos).

**O que ele não faz:** não pede administrador, não simula teclas nem o mouse e não acessa a internet por conta própria: um site só abre no seu navegador, quando você pede. Os lembretes tocam enquanto ele está aberto; o que venceu com ele fechado aparece quando ele abre. O overlay e os ajustes só existem no Windows.

**O agente daqui e o do Windows:**

| | Windows | Versão leve |
|---|---|---|
| Abrir programas, pastas e sites | Sim | Sim |
| Achar, organizar, mover e mandar para a Lixeira, com desfazer | Sim | Sim |
| Ler arquivos | Texto, Office, PDF, imagem e vídeo | Texto, CSV e Word |
| Ler a janela, clicar, escrever e confirmar | Sim | Sim, se o programa se descreve ao sistema |
| Sim antes do que é arriscado, prova no fim, passos e parar | Sim | Sim |
| Ver a imagem da tela, arrastar, desenhar e atalhos de teclado | Sim | Não |
| Pesquisar na internet, e-mail, agenda, terminal, voz e tarefas agendadas | Sim | Não |
| Aprender um caminho e repetir | Sim | Não |

A leitura de janelas foi testada com programas inventados, não em um Mac ou Linux em uso.

Outras opções: `--agora` escreve uma leitura no terminal e sai, `--porta 9000` troca a porta, `--sem-abrir` não abre o navegador. A língua é a do sistema; para trocar, `BOXBOX_LINGUA=en`.

Testes: `python3 teste.py`

---

**In English:** conversation, reminders, readings and an agent that acts on the computer with your yes, in one page, for Linux and macOS, with nothing but Python 3.8. Run `python3 boxbox.py`; it follows the language of your system. Use `--celular` to open it on your phone through Tailscale. It opens programs and sites, tidies files (deleting always means the Trash) and, with an AI, reads a window, clicks and types; it asks before anything risky, never touches passwords, payments or banks, and stops at once with **Stop**. Free questions go to an AI already running on the same computer, never outside it.
