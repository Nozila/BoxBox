<p align="center"><img src="marca/logo-pneu-vivo.svg" width="132" alt="Logo do Box Box: um pneu com faixas amarelas nas laterais e duas caixas com pupila no lugar dos olhos"></p>

<h1 align="center">Box Box</h1>

<p align="center"><b>O engenheiro de pista do seu PC.</b><br>
Um agente para Windows que usa programas por você, cuida do computador e explica o que segura cada jogo.<br>
Gratuito, de código aberto, em português e em inglês.</p>

<p align="center"><b>Português</b> · <a href="README.en.md">English</a></p>

<p align="center">
<a href="#instalar">Instalar</a> ·
<a href="#o-que-ele-faz">O que ele faz</a> ·
<a href="#privacidade">Privacidade</a> ·
<a href="#em-quais-computadores-funciona">Compatibilidade</a> ·
<a href="https://buymeacoffee.com/vess">Pagar um café</a>
</p>

![Tela Ao vivo: 187 FPS, tempo de cada quadro, e a frase "A placa de vídeo é o limite agora"](docs/telas/jogo.png)

![Menu de Jogos aberto, com as páginas da área](docs/telas/menu.png)

<p align="center"><sub>As telas são do programa de verdade, com dados de exemplo. O que aparece no seu depende do computador.</sub></p>

> **Versão de teste.** As partes de jogos e de computador foram usadas de verdade em um único modelo, o Gigabyte G5 MF. O que ainda não foi conferido está dito em [Situação](#situação).

## O que ele faz

### Conversa, e resolve

![Conversa: a pessoa manda a foto de um recibo e recebe a planilha pronta](docs/telas/conversa.png)

Aperte **Ctrl + Shift + Espaço**, ou diga "Box Box", e peça.

- **Usa os programas por você.** Abre, pesquisa, clica e escreve. Ele tem um cursor só dele, e o seu continua livre: mexa no mouse e aparece o botão Parar. A cada passo ele vê todas as janelas abertas, menos as proibidas. O programa que já está instalado ele abre, em vez de procurar no navegador. Quando trava, ele olha a janela, explora, pesquisa como se faz e tenta outro caminho. O que deu certo fica guardado, e na próxima vez ele repete sem gastar IA.
- **Compara fazendo a conta.** "Qual é o maior arquivo desta lista?" Quando a tela mostra o número de cada item, quem compara é o próprio programa, e não a IA. Se o número só aparece dentro de cada item, ele abre um por um, volta e compara.
- **Confere o que fez.** Ao ligar ou desligar algo, ele olha como estava antes e como ficou. Um botão que ainda falta clicar não vale como prova. Quando não consegue confirmar na tela, ele diz.
- **Desenha no Paint, e mexe no que desenhou.** Com cor e sombra, camada por camada. Depois, "telhado azul", "casa maior" ou "tira a nuvem" muda só aquela parte. O resultado varia muito com a IA escolhida.
- **Toca música pelo nome.** "Toca", com o nome da música, no Spotify ou em outro player.
- **Pesquisa e responde.** "Pesquisa empresas que mandam amostras grátis, separa por grupo e me manda." Ele lê os sites, um por um, e devolve a lista na conversa, com o endereço de onde tirou cada coisa. Uma pergunta, como "qual criptomoeda mais subiu hoje?", volta com a resposta e as fontes. Se nenhuma página responde com clareza, ele diz isso.
- **Lê o que você manda.** PDF, Word, Excel, fotos e texto: anexe, arraste, cole ou mande do celular. Ele também cria Word, Excel, PDF e texto, e acrescenta linhas ou troca valores em uma planilha que você já tem, com desfazer.
- **Aprende vendo você.** Diga "aprende a fechar o caixa", faça uma vez, e ele repete quando você pedir. Dá para passar a outra pessoa as tarefas que você ensinou, e ela vê os passos antes de aceitar.
- **Ensina na tela.** Mostra onde clicar em cada passo, e quem clica é você.
- **Faz apresentações e vídeos.** Cria o PowerPoint e um vídeo narrado, montado no próprio computador.
- **Tem rosto.** O pneu com olhos muda conforme o que está acontecendo: pensando, lendo, esperando você, deu certo, não deu. Pare o ponteiro em cima e ele diz o motivo.
- **Não perde o fio.** O que você pede pelo atalho e na janela é a mesma conversa. Quando o assunto muda, ele abre outra, dá um nome e guarda a anterior. Se ele perguntar algo no meio de uma tarefa, responda ali mesmo: "a primeira", o nome ou a cor da foto.
- **Vai atrás do motivo.** "Por que tanto uso de placa?" Ele mede quais programas estão usando a placa ou o processador e diz o nome, mesmo quando o pico da placa acabou de passar. "Como assim?" faz ele explicar de outro jeito.
- **Fica de olho na tela.** "Me avisa quando o download terminar." Ele acompanha e avisa.
- **Dita em qualquer programa.** Aperte uma tecla e fale: vírgula, ponto final, nova linha. O som não sai do computador.
- **Entende enquanto você fala.** Sem jogo aberto, um programa instalado já começa a abrir antes do fim da frase. Se o nome dele sai errado no reconhecimento, como "abre o time" no lugar de "abre a Steam", ele compara o som com os programas que você tem e corrige.
- **Conversa de verdade.** Fale por cima e ele se cala. "Abre o Word, não, o Excel" abre o Excel. Se você faz uma pausa e continua, ele junta as duas partes.
- **Assistentes com nome.** "Marina, revisa este texto." Até oito, cada um com o seu papel e a sua conversa.
- **Lê em voz alta para um arquivo.** "Transforma o arquivo contrato em áudio."
- **Dubla vídeos.** Até 10 minutos, para o idioma em que você usa o programa. O vídeo fica no computador; o texto do que foi dito vai para a IA que você escolheu.
- **Funciona sem IA.** Timers, contas, lembretes, gastos e o estado do computador saem na hora, sem internet. Com uma IA, ele entende perguntas livres e tarefas inteiras.
- **Você escolhe quem pensa.** Google Gemini, que tem chave gratuita, OpenAI, OpenRouter, Groq, qualquer serviço compatível, ou um modelo no seu próprio PC. O Box Box baixa o modelo da conta do fabricante, confere o arquivo, diz se cabe na sua placa e tira ele de lá quando um jogo abre. Se a placa chega a 85 °C, a IA descansa alguns segundos entre uma resposta e outra.
- **Fila de IAs.** Diga quem responde primeiro e quem entra depois, e em que situação trocar: limite do minuto ou do dia, erro, demora, teto de uso, jogo aberto. Cada resposta diz quem respondeu.

### Trabalha enquanto você faz outra coisa

![Tarefas: uma meta em andamento, com os pontos já conferidos e o que falta](docs/telas/tarefas.png)

- **Metas.** "Compara três monitores de até 1.500 reais e escolhe um." Ele divide o pedido, faz, confere cada ponto e diz o que faltou. Se o computador desligar no meio, continua de onde parou, ou pergunta antes quando algo já tinha recebido o seu sim.
- **Tarefas marcadas.** "Todo dia às 8h me diz o tempo", "me avisa quando o dólar passar de 6", "quando chegar um PDF nos downloads, me avisa", ou uma vez só: "amanhã às 8h abre o YouTube". O que usa a tela espera o jogo fechar, e o que passou da hora com o PC desligado vira um aviso com o botão Fazer agora.
- **Arquivos em ordem.** Move, renomeia e organiza na hora, por tipo ou por mês. Nunca apaga nem escreve por cima, e desfaz tudo, mesmo depois de reiniciar. A Lixeira pede o seu sim.
- **Lê e responde o seu e-mail, se você ligar.** Conta os não lidos e avisa quando chega o de alguém. "Responde o e-mail da Ana: topo" mostra para quem vai, o assunto e o texto, e só envia depois do seu sim. Nunca marca nem apaga.
- **Conta o que você perdeu.** "O que aconteceu enquanto eu estava fora?" junta o que foi feito, o que não deu e o que vem a seguir, só com o que está anotado.
- **Cuida da casa.** "Apaga a luz da sala", pelo seu [Home Assistant](https://www.home-assistant.io) ou direto em lâmpadas e tomadas de algumas marcas. Fechaduras, alarmes e portões ficam de fora.
- **Rede e câmeras.** Mostra quem está no seu Wi-Fi e as portas abertas no roteador, abre as câmeras da casa e avisa quando algo se mexe. Controla o volume e a pausa de TVs e caixas de som. Só olha a rede quando você pede, e as imagens ficam no seu computador, a não ser que você ligue o envio. Abre porta no roteador para um aparelho da casa, com hora para fechar, e manda um vídeo ou uma foto para a TV, sempre depois do seu sim.

  ![Rede de casa: o que está errado agora, o tempo de resposta e o sinal do Wi-Fi](docs/telas/rede.png)

  ![Câmeras: as imagens da casa lado a lado](docs/telas/cameras.png)

- **Terminal e compras, se você ligar.** Os dois nascem desligados. Cada comando aparece inteiro na tela e só roda com o seu sim. Na compra, ele mostra o total e espera a sua resposta.
- **Ferramentas externas.** Liga em serviços e programas que seguem o padrão [MCP](https://modelcontextprotocol.io). Você pode liberar para sempre as que só consultam. As que enviam, apagam, compram ou pedem senha perguntam toda vez.
- **Agentes de programação.** Abre daqui uma conversa com um agente que você já instalou e que fala o [protocolo ACP](https://agentclientprotocol.com). Quando ele pede para fazer algo, a pergunta aparece no Box Box e só você responde. Ele trabalha com as suas permissões do Windows, e alguns fazem certas coisas sem perguntar. Ainda não foi testado com um de verdade.
- **Outros programas perguntam ao Box Box.** Um programa deste computador pode ler medidas, jogos, quedas e lembretes, só o que você permitir, um por um. Começa desligado.

### Mostra o que segura o jogo

![Benchmark: 185 FPS em média e o tempo de cada quadro, com o único engasgo destacado](docs/telas/benchmark.png)

- **Conclusão em palavras.** Processador, placa ou limite de FPS: ele diz qual é, com os números que mediu. Sem dados suficientes, diz o que falta medir.
- **Benchmark.** Grava o tempo de cada quadro, compara dois testes e avisa quando a diferença pode ser só acaso.
- **Vídeo do jogo.** Diga "grava o jogo" e "para de gravar", ou use o botão em Benchmark. Em Jogos, Galeria, dá para ligar o gravador do Box Box: repetição instantânea, pausa no mesmo arquivo, jogo, conversas e microfone em faixas separadas, H.264, HEVC ou AV1, cortar e juntar sem perder qualidade e limite de espaço, sem entrar no processo do jogo. É novo e ainda falta testar em jogos de verdade. Desligado, quem grava é o gravador do Windows.

  ![Galeria: um vídeo sendo cortado, com o começo e o fim escolhidos](docs/telas/galeria.png)

- **Overlay do seu jeito.** Itens, tamanho, cores, atalhos e um canto para arrastar até onde você quiser. A prévia repete a sua última partida medida, segundo a segundo. É uma janela por cima: nada é colocado dentro do jogo.
- **Biblioteca.** Encontra jogos de Steam, Epic, GOG, Xbox, Riot, EA, Ubisoft, Battle.net, Rockstar, Amazon Games, itch.io e de pastas em qualquer disco, e conta as horas. Com mais de uma conta da Steam, abre o jogo na que você escolher, sem ver a senha. Mostra o que está baixando, o espaço, as conquistas, as notícias e a lista de desejos, os amigos online na Steam, onde cada jogo guarda os salvos, com cópia e volta, muda os jogos de disco, também pela conversa ("passa esse jogo para o D"), e, com o SteamCMD da Valve, atualiza sem abrir a loja.

  ![Downloads: o que cada loja está baixando, com o que falta](docs/telas/downloads.png)

- **Steam: mercado, cartas e conquistas.** Vende itens no mercado pela sua regra, com preço mínimo, limite por dia e a primeira leva aprovada por você. A confirmação no celular continua sua. Junta cartas e horas, um jogo por vez, e para quando você abre um jogo. Mostra o inventário e as conquistas de cada conta. Você entra na página da própria Steam, e o Box Box não vê a senha. Vem desligado: o contrato da Steam não permite automação, e o aviso diz isso antes.

  ![Mercado da Steam: a regra de venda, com quantos itens ela pega e quanto daria](docs/telas/mercado.png)

- **Jogos grátis para resgatar.** O que está de graça agora na Epic, na Steam e em outras lojas, e até quando.
- **Ações repetidas em jogo offline.** Mostre a sequência uma vez e ele repete. Antes, você confirma que não vai usar em jogo online, e ele recusa onde encontra anti-cheat.
- **Ajustes gráficos.** Lê e muda o arquivo do próprio jogo, com cópia antes e botão de desfazer. Também muda os ajustes do driver da NVIDIA, e a cor, a taxa e a escala da tela em cada jogo, com volta ao original ao sair.

### Controla o computador em um lugar só

![Desempenho: temperatura do processador em um medidor, e energia e ventoinhas escolhidas em blocos](docs/telas/desempenho.png)

- **Perfis.** Energia, ventoinhas, placa, overlay e luz juntos, com um atalho para cada perfil e troca sozinha ao sair da tomada. O que aparece depende do computador.
- **Tela e som.** Brilho, taxa de atualização, tom mais quente à noite, volume, Wi-Fi e Bluetooth.
- **Suas teclas.** Escolha uma tecla e o que ela pede, como "abre o Discord, volume em 20".
- **Sua mesa.** Mouse, teclado e microfone em uma aba: botões, macros, sensibilidade e perfis por programa em mouses Logitech, a luz do teclado e os controles do Blue Yeti X.

  ![Sua mesa: o teclado em 3D com a luz escolhida, e os efeitos](docs/telas/mesa.png)

- **Placa NVIDIA.** Clock, memória, limite de energia, undervolt, a curva de voltagem ponto a ponto e a das ventoinhas, sempre por você. Se o computador cair com a memória acelerada, ela volta ao original. Sem ajuste ligado, abrir ou fechar o Box Box não manda nada para a placa.
- **Driver com motivo.** Lê as notas da NVIDIA, cruza com os seus jogos e quedas, e diz se vale trocar. Quem instala é você. Do fabricante do computador, abre a página oficial e compara a lista de drivers e BIOS que você copiar de lá.
- **Ajuste da placa com prova.** Põe lado a lado as partidas no original e com o ajuste: FPS, calor, energia e clock. Só conclui com 3 de cada lado.
- **Placas AMD e Intel.** Energia, clock, voltagem, ventoinhas e as opções de imagem e resposta do driver, por jogo, com os limites que ele informa. Ainda não foram testados em uma placa de verdade.
- **O que abre com o Windows.** A lista completa em Diagnóstico, para ligar e desligar por ali.
- **Teste do processador.** Um minuto de carga máxima, sem jogo aberto, para ver quanto clock a refrigeração aguenta.
- **Menu rápido.** Com o botão direito no ícone perto do relógio, você troca energia, ventoinhas e overlay. Cada opção diz em uma linha o que faz.
- **No jogo.** Foto, gravação e os últimos momentos por atalho, com o gravador do Windows ou o do Box Box, e a tecla Windows travada enquanto você joga.

### Aconselha, e nunca mexe sozinho

![Conselhos: undervolt e overclock recomendados com o que foi medido, o ganho, o risco e como desfazer](docs/telas/conselhos.png)

Ele lê as suas partidas e diz o que vale mudar no **seu** computador: undervolt, overclock, memória, tela ou só limpeza. Cada conselho traz o que foi medido, o ganho, o risco e como desfazer. Se a placa anda falhando, ele diz para esperar. Quem aplica é você.

### Avisa, e conta quando passou

![Avisos: o que está acontecendo agora, o que falta resolver e o que já foi resolvido](docs/telas/avisos.png)

Memória cheia, tela presa em 60 Hz, placa esquentando mais que o normal da sua máquina, driver que caiu. Cada aviso diz o que fazer, e o histórico mostra o antes e o depois.

**Puxa conversa.** Fora do jogo, ele chama você quando algo foge do normal: uma queda, uma partida pior que as outras, uma tarefa que falhou, o disco enchendo, a bateria no fim ou um compromisso chegando. Fica quieto em jogo, tela cheia, chamada e reunião, menos para o que é urgente. Se você ignora ou recusa um tipo de aviso, ele chama menos por isso. Só a IA do seu computador participa, e nada vai para a internet por causa disso. Você escolhe entre nunca, às vezes e bastante.

### Vai junto no celular

![Painel no celular: o modo tripé em pé, os controles e o modo tripé deitado](docs/telas/celular.png)

- **Painel para iPhone e Android.** Conversas, tarefas, desempenho, biblioteca, quedas, controles, o seu dia e os gastos. Instala pela tela do navegador, sem loja.
- **Modo tripé, em pé ou deitado.** Celular ao lado enquanto você joga: FPS, calor e memória em números grandes, volume, voz e até seis botões que você escolhe, com a tela acesa. Dá para esconder os botões e deixar só os números.
- **Conversas e memórias com busca.** Toque em uma memória para corrigir.
- **Conversa por voz, sem usar as mãos.** Toque no microfone uma vez e fale. Ele responde falando e volta a ouvir, até você encerrar.
- **Rede própria.** O celular e o computador conversam cifrados de ponta a ponta, por um [carteiro](carteiro) que é seu e não lê nada, ou direto, quando você liga e a rede deixa. [Como funciona](docs/REDE.md). Se preferir, use o [Tailscale](https://tailscale.com).
- **A tela do computador no celular.** Imagem ao vivo, toque, teclado, som e um modo para jogar. Começa desligada, e o computador pergunta antes de mostrar.
- **Arquivos dos dois lados.** "Manda o arquivo contrato no celular", ou mande do celular e escreva "guarda".
- **Sessões de IA em um lugar só.** As conversas do Claude Code, do Codex e do Antigravity deste computador, com o estado de cada uma e as últimas mensagens. Começa desligado. Dá para responder a uma conversa do Claude que já terminou. [O que cada ferramenta deixa ler](docs/SESSOES.md).
- **Continua com o PC desligado.** O celular mostra o que viu por último, guarda os pedidos para quando ele voltar e toca os lembretes na hora. Se você permitir, responde com a sua chave do Gemini.
- **Onde você já conversa.** WhatsApp, Telegram, Discord, Slack, Teams, Matrix, Mattermost e Zulip recebem pedidos e avisos. O Signal também, por um programa livre que você instala. O ntfy e o e-mail recebem só avisos.
- **SMS pelo seu celular.** Lê e manda por Bluetooth, sem app e sem conta. Antes de mandar, mostra para quem e o texto.

O WhatsApp é experimental: não há caminho oficial, então o Box Box entra como um aparelho conectado ao seu número, só na sua conversa com você mesmo, e o WhatsApp pode desconectar ou bloquear a conta. O Telegram é o mais seguro.

Mexer em programas, arquivos e jogos só funciona com o computador ligado. O uso com ele desligado precisa da rede própria.

### Cuida do dia

![Dia a dia: a semana, lembretes, compras, notas, combinados e gastos do mês](docs/telas/dia.png)

Escreva como você fala: "gastei 40 no iFood", "põe café na lista", "dentista segunda às 15h". Lembretes, compras, gastos, receitas passo a passo, combinados e a sua agenda do Google, Outlook ou Apple.

### Fala com voz de gente, no seu PC

![Ajustes de voz: seis vozes naturais que falam sem internet](docs/telas/voz.png)

Seis vozes naturais que rodam na sua placa, sem internet e sem conta. Precisam de cerca de 3,6 GB livres de memória de vídeo. Com um jogo aberto, quem fala é a voz do Windows, e a placa fica com o jogo.

Ele também pode falar com a **sua** voz. Você lê uma frase curta, a gravação fica cifrada no computador e dá para apagar. Arquivos e vozes de outras pessoas não entram.

<details>
<summary><b>Mais telas: controles, tema claro e uso da IA</b></summary>

![Controles: perfis com atalho, tela, som e teclas que fazem pedidos](docs/telas/controles.png)

![Tela Ao vivo no tema claro](docs/telas/claro.png)

![Uso da IA: consultas por dia e por modelo, com limite diário](docs/telas/uso.png)

</details>

## O que ele não faz sozinho

- **Pergunta antes** de enviar, publicar, apagar ou instalar.
- **Recusa** senhas, documentos, cartões, bancos, telas de login, gerenciadores de senha e antivírus.
- **Terminal, compras e ações em jogo** só funcionam depois que você liga ou aceita, com as travas ditas acima.
- **Não muda clock nem voltagem** por conta própria.
- **Não instala driver** e não entra no processo do jogo.
- **O microfone nasce desligado.** Ligado, para o nome, o botão de falar ou o ditado, o som é examinado no próprio PC e jogado fora.

## Privacidade

Não há conta, anúncio nem coleta de dados. O que ele mede e o que você anota fica no seu computador.

Quando você usa uma IA da internet, vão para ela a sua pergunta e o que for preciso para responder. Com um modelo no próprio PC, não vai nada. O detalhe de cada caso está em [PRIVACY.md](PRIVACY.md), e a divisão de permissões em [SECURITY.md](SECURITY.md).

Os seus arquivos ficam cifrados no disco, e só a sua conta do Windows abre: conversas, memórias, tarefas, gastos e chaves. Fotos e vídeos das câmeras ainda não. Senha ou código dito em uma conversa é reconhecido e não fica escrito. [O que protege e o que não protege](docs/SEGURANCA.md).

Em Ajustes, você guarda uma cópia de tudo em um arquivo: conversas, memórias, tarefas, partidas e ajustes. Chaves, senhas e o ajuste da placa de vídeo não vão junto. O arquivo não é cifrado, então guarde em um lugar seu.

## Instalar

1. Baixe o `BoxBox.exe` na [página de versões](../../releases).
2. Abra. O instalador pergunta quais setores você quer (agente, jogos, computador, luz do teclado e dia a dia), não pede administrador e não baixa nada. O que ficar desligado não aparece nem roda.

É uma versão de teste sem assinatura digital, então o Windows pode avisar que não conhece o programa. Antes de abrir, [confira se o arquivo é o nosso](SECURITY.md#conferir-um-arquivo-baixado). Para remover, use a lista de aplicativos do Windows.

Depois de instalado, ele procura versão nova uma vez por dia, confere a impressão digital do arquivo e volta atrás se a nova não abrir. Em Ajustes, Sobre, dá para só avisar ou desligar.

Precisa de Windows 10 ou 11 de 64 bits.

**Prefere compilar?** Ele usa o compilador que já vem com o Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

### Linux e macOS

Existe uma [versão leve](leve), com conversa, lembretes, listas, notas, as leituras do processador, da placa e da memória e um agente que abre programas e sites, cuida de arquivos e usa janelas, com o seu sim. Usa a IA que já estiver no computador, como o Ollama, e abre no celular pelo Tailscale. Não tem overlay nem ajustes, e [o agente faz menos que o do Windows](leve/README.md). Precisa de Python 3.8 ou mais novo:

```sh
python3 leve/boxbox.py
```

**O caminho para um Box Box inteiro nos três sistemas é em Rust**, e já dá para experimentar pelo terminal, no Windows, no Linux e no Mac com processador da Apple:

- **Conversa com memória:** lembretes, compras, gastos, notas, agenda e contas. No Windows, usa o mesmo arquivo do programa com janela.
- **Lembretes na hora**, enquanto o comando `avisa` estiver aberto.
- **Pedidos no computador:** lê a janela da frente, usa os botões e campos dela e pergunta antes do que importa.
- **Desenho e fotos em uma imagem**, com desfazer.

Ele ainda não tem janela, voz, overlay nem ajustes, e só foi testado em computadores do GitHub. Não está nos lançamentos: é preciso compilar a pasta [nucleo](nucleo) com o Rust, e o [guia dele](nucleo/pacote/LEIA-ME.txt) lista os comandos.

```sh
cd nucleo
cargo run --release -p boxbox-linha -- --help
```

## Em quais computadores funciona

| Recurso | G5 MF | Outro PC com NVIDIA | PC sem NVIDIA |
|---|---|---|---|
| Agente, conversa, tarefas e dia a dia | Em teste | Deve funcionar | Deve funcionar |
| Jogos, partidas e histórico de quedas | Testado | Deve funcionar | Deve funcionar |
| FPS e tempo de quadro | Em teste | Deve funcionar | Deve funcionar |
| Overlay e benchmark | Em teste | Em teste | Em teste |
| Temperatura, uso e memória da placa | Testado | Deve funcionar | Deve funcionar com driver recente, sem teste |
| Consumo e clock da placa | Testado | Deve funcionar | AMD e Intel pelo driver, sem teste em placa dedicada |
| Undervolt e limite de clock pelo Box Box | Em teste | Deve funcionar | AMD e Intel pelo driver, sem teste em placa de verdade |
| Temperatura do processador | Testada | Se a placa-mãe informar | Se a placa-mãe informar |
| Termostato do processador | Em teste | Desligado | Desligado |
| Modo de energia | Do fabricante | Do Windows | Do Windows |
| Ventoinhas, bateria e luz do teclado | Parcial | Desligado | Desligado |

Comando de firmware só vai para modelo testado, porque o mesmo número pode significar outra coisa em outra placa. O motivo de cada linha está em [docs/COMPATIBILIDADE.md](docs/COMPATIBILIDADE.md), e o caminho para outros fabricantes, em [docs/HARDWARE.md](docs/HARDWARE.md).

**Tem outro computador?** Um [relato de compatibilidade](../../issues/new/choose) é a ajuda que mais faz falta.

## Situação

O que ainda não foi conferido em uso real:

- O agente nas telas do dia a dia. Na tela de verdade foram conferidos poucos pedidos, em um computador: a calculadora, as Configurações do Windows e duas pesquisas na internet, com duas IAs locais. O resto, só em telas de exemplo. Nelas, em cinco listas de 20 pedidos inéditos, medidas em 29 de dezembro de 2026, ele cumpriu com o Gemini 85 de 100 (3 ficaram sem resposta do serviço) e disse que estava pronto sem estar em 2. Com o Mage-VL Cowork 4B, que roda no próprio computador, em cinco listas inéditas de 30 de dezembro, cumpriu 14, 8, 7, 13 e 15 de 20, e em 23 dos 100 pedidos respondeu errado ou disse que estava pronto sem estar. As versões medidas são um pouco mais antigas que a publicada.
- A gravação de vídeo dentro de um jogo. Foi conferida em uma janela comum.
- A rede da casa, as câmeras, as TVs e as lâmpadas com aparelhos de verdade. Foram testadas com aparelhos imitados.
- Toda a parte da Steam: vender, juntar cartas e mudar conquistas. Foi testada com uma Steam imitada.
- Mudar um jogo de disco, os downloads pelo SteamCMD e a volta dos salvos com jogos de verdade.
- O e-mail, a casa inteligente, o ditado, os perfis com atalho e o limite de energia da placa. O e-mail e a casa foram testados contra servidores simulados.
- As IAs da internet além do Gemini, e todos os serviços de mensagem. Foram testados contra servidores simulados.
- O painel, a tela ao vivo, a voz pelo celular, a rede própria, os avisos e o uso com o PC desligado em um celular de verdade. Foram testados em um navegador com o tamanho de um celular.
- O WhatsApp com um número conectado. A ligação com o servidor e o código QR foram conferidos; a conversa, só com uma imitação.
- O SMS com um celular de verdade e o Signal com uma conta. Foram testados com imitações dos dois.
- A sua voz gravada, a dublagem de vídeo e interromper falando por cima, com pessoas e caixa de som.
- As ações repetidas dentro de um jogo, o terminal e as compras.
- A versão leve em uso no Linux e no macOS, com o agente dela em janelas de verdade. Os testes rodam nos dois, em computadores do GitHub, com janelas inventadas.
- Os ajustes do driver da NVIDIA, e os arquivos de todos os jogos.
- Placas AMD e Intel dedicadas, na leitura e nos ajustes.
- A comparação antes e depois do ajuste da placa, os perfis só da placa e a força das cores em cada jogo.
- O reconhecimento de voz com pessoas, em português e em inglês. Abrir o programa antes do fim da frase e corrigir o nome dele só foram conferidos por teste.
- O programa em inglês com quem fala inglês. As telas e os pedidos foram conferidos por teste.

Modelos pequenos no próprio PC respondem rápido, mas erram mais. Criar imagens usa a API paga do Google, e ele mostra o preço antes.

## Antivírus

O Kaspersky já marcou o programa como suspeito pela análise de comportamento. Ele ainda não tem assinatura digital, lê sensores e o histórico de jogos, e fica aberto em segundo plano.

Em 26 de dezembro de 2026, a consulta pública da Kaspersky ainda não tinha registro da versão 4.1.0, nem bom nem ruim. Em 29 de dezembro, em um computador com Kaspersky, o arquivo de uma versão recente sumiu logo depois de baixado, sem registro do motivo.

Se o seu antivírus reclamar, não desligue a proteção. [Confira o arquivo](SECURITY.md#conferir-um-arquivo-baixado) e abra um relato com o nome do alerta. O que já fizemos e o que falta está em [docs/LANCAMENTO.md](docs/LANCAMENTO.md#antivírus).

## Apoiar

O Box Box é gratuito e vai continuar assim. Se ele ajudou você:

<a href="https://buymeacoffee.com/vess"><b>☕ Pagar um café</b></a>

## Licença

[GPL-3.0](LICENSE). O que pertence a terceiros está em [TERCEIROS.md](TERCEIROS.md). O código é livre; o nome e a logo são reservados, como explica [MARCA.md](MARCA.md).

Ele muda limites de energia e de clock e é oferecido sem garantia. Não tem ligação com Gigabyte, Clevo, NVIDIA, Intel, AMD ou qualquer outra marca citada.
