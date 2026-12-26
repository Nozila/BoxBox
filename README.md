<img src="marca/logo-arco.svg" width="96" alt="Logo do Cerne">

# Cerne

Um agente para Windows, gratuito e de código aberto, que usa programas e sites por você e cuida do computador. Você escolhe as partes que quer: agente, jogos, computador, luz do teclado e dia a dia.

**Situação:** versão de teste. A parte de jogos e de computador foi usada de verdade em um único modelo, o **Gigabyte G5 MF**. Em outros computadores funciona em modo reduzido (veja abaixo). O agente é novo: foi testado em telas de exemplo, ainda não no uso do dia a dia. As inteligências artificiais além do Gemini foram testadas contra um servidor simulado, ainda não com chaves de verdade.

## Instalar

Abra o `Cerne.exe` baixado. Ele pergunta quais setores você quer, a pasta e se abre com o Windows. Não pede permissão de administrador e não baixa nada. O que ficar desligado não aparece nem roda, e dá para mudar depois em Ajustes, Setores. Para remover, use a lista de aplicativos do Windows: ele pergunta se guarda os seus dados.

## O agente

Aperte **Ctrl + Shift + Espaço**, diga o que quer e ele faz na tela.

- Pedidos diretos, como abrir, pesquisar, clicar, escrever e usar atalhos, são feitos na hora, sem internet e sem inteligência artificial.
- Os outros usam a inteligência artificial que você escolher: Google Gemini (tem chave gratuita), OpenRouter, OpenAI, Groq, qualquer serviço no formato da OpenAI, ou um modelo no seu próprio computador. O Cerne baixa o modelo direto da conta do fabricante, confere o arquivo, diz se cabe na sua placa e tira ele da placa quando um jogo abre. Ollama e LM Studio também servem. Dá para deixar uma segunda de reserva. Ele age enquanto a resposta ainda está chegando, em vez de esperar o fim.
- Um caminho que deu certo fica guardado neste computador. Na próxima vez ele repete sem chamar a inteligência artificial.
- Mexer no mouse ou apertar uma tecla para tudo na hora.
- Antes de enviar, publicar, apagar ou instalar, ele pergunta.
- Ele recusa senhas, documentos, cartões, o último passo de uma compra, bancos, telas de login, terminal, gerenciadores de senha, antivírus e jogos.
- Programas que não descrevem os próprios botões ao Windows ficam de fora, a não ser que você deixe ele olhar a imagem da janela.

## O que faz

- Mostra se o limite é o processador ou a placa de vídeo, com FPS e tempo de cada quadro.
- Tem um assistente que reage ao mouse e ao que acontece no computador. Clique nele e ele conta o que percebeu. Tudo sai de medições e registros locais.
- Conversa por texto, em português: responde sobre o jogo aberto e as horas jogadas, muda o overlay, a luz e as ventoinhas, marca timers e lembretes, guarda notas, lista de compras, gastos e combinados, faz contas e converte medidas. Também soma o mercado e compara preços por quilo, guarda receitas e lê passo a passo, e anota compromissos. São regras fixas: o que ele não entende, ele diz.
- Conversa por voz, se você quiser: atende pelo nome que você escolher, reconhece a fala no próprio computador com o Vosk e responde com a voz do Windows. O microfone nasce desligado. A precisão em português ainda não foi medida com pessoas.
- Com uma inteligência artificial, responde perguntas livres, traduz, confere fatos, percebe combinados e resume o dia. Sem ela, o resto continua funcionando. A voz natural e a busca na web precisam da chave do Google Gemini.
- Faz tarefas sozinho em horários marcados ("todo dia às 8h me diz o tempo", "toda segunda às 9h abre o Gmail") e vigia cotações e páginas ("me avisa quando o dólar passar de 6"). Os horários e a vigia não gastam inteligência artificial. O que usa a tela espera o jogo fechar, e três erros seguidos pausam a tarefa.
- O caminho que aprendeu para um pedido serve para pedidos parecidos: quem ensinou "pesquisa tênis na loja" não precisa ensinar "pesquisa bota na loja".
- Organiza pastas por tipo ou por mês. Mostra antes o que vai mover, nunca apaga nem escreve por cima, e desfaz. Também acha arquivos pelo nome, diz o que ocupa espaço e lê txt, md, csv, docx, xlsx e srt.
- Guarda as conversas antigas neste computador e responde "o que a gente falou sobre X". Veja o que é enviado em [PRIVACY.md](PRIVACY.md).
- Legenda por cima do jogo o que é dito em outro idioma. A tradução precisa da chave.
- Mostra na barra de tarefas o modo ativo, as temperaturas e os limites. Com o ponteiro em cima, troca pelos números medidos na hora.
- Tem 5 cores e 7 formas para o assistente. O ícone e a barra de tarefas acompanham a escolha.
- Mostra monitores personalizáveis sobre o jogo (itens, posição, tamanho, cores, avisos e atalhos), com uma conclusão em palavras quando algo atrapalha. É uma janela por cima: nada é colocado dentro do jogo. Não aparece em jogos antigos com tela cheia exclusiva.
- Grava benchmarks com o tempo de cada quadro, compara dois testes e diz se a diferença é maior que o acaso.
- Conclui, a partir das partidas gravadas, quem segura cada jogo: um limite de FPS, o processador ou a placa. Cada conclusão mostra os números e quantos minutos foram medidos. Sem dados suficientes, ele diz o que falta medir.
- Mostra e muda os ajustes gráficos do arquivo do próprio jogo, com os nomes que o jogo usa: Battlefield 6, Overwatch, Cyberpunk 2077, Red Dead Redemption 2, Counter-Strike 2, Days Gone e jogos em Unreal. Guarda uma cópia antes e desfaz com um botão. Com o NVIDIA App instalado, mostra também a posição recomendada pela NVIDIA. A gravação foi testada em arquivos de exemplo, ainda não em todos os jogos.
- Faz um raio-x do computador: taxa da tela, RAM, Resizable BAR, ligação da placa, discos, bateria e ajustes do Windows. Mostra também os programas que mais pesam.
- Muda 13 ajustes do driver da NVIDIA, por jogo ou para todos. A gravação no driver ainda não foi testada em uso real.
- Procura o driver mais novo no site da NVIDIA, só quando você pede.
- Guarda partidas e quedas, e compara antes e depois de cada mudança de driver ou do Windows.
- Encontra os jogos instalados (Steam, Epic, GOG, Xbox, Riot, EA, Ubisoft, Battle.net e pastas em qualquer disco), com o ícone de cada um, e abre o jogo por um botão.
- Conta as horas de cada jogo. Se o número do jogo for outro, você informa as horas e a contagem segue dele.
- Tem um menu rápido no botão direito da barra de tarefas e do ícone perto do relógio.
- Permite limitar o clock da placa NVIDIA por jogo.
- Compara a placa com o normal da própria máquina e avisa quando ela esquenta mais trabalhando menos.
- No G5 MF: modo de energia, ventoinhas, limite de carga da bateria, termostato do processador e luz do teclado.

## Em quais computadores funciona

| Recurso | G5 MF | Outro PC com NVIDIA | PC sem NVIDIA |
|---|---|---|---|
| Jogos, partidas e histórico de quedas | Testado | Deve funcionar | Deve funcionar |
| FPS e tempo de quadro | Em teste | Deve funcionar | Deve funcionar |
| Monitores sobre o jogo e benchmark | Em teste | Em teste | Em teste |
| Temperatura, uso e memória da placa | Testado | Deve funcionar | Deve funcionar com driver recente, sem teste |
| Consumo, clock e limite da placa | Leitura testada; limite em teste | Deve funcionar | Não |
| Temperatura do processador | Testada | Se a placa-mãe informar | Se a placa-mãe informar |
| Termostato do processador | Em teste | Desligado | Desligado |
| Modo de energia | Do fabricante | Do Windows | Do Windows |
| Ventoinhas, bateria e teclado | Parcial, veja o detalhe | Desligado | Desligado |

O detalhe e o motivo estão em [docs/COMPATIBILIDADE.md](docs/COMPATIBILIDADE.md). O caminho para outros fabricantes está em [docs/HARDWARE.md](docs/HARDWARE.md).

Precisa de Windows 10 ou 11 de 64 bits. No G5 MF, também do Control Center do fabricante, instalado ao menos uma vez.

## Compilar

Não precisa instalar nada: usa o compilador que já vem com o Windows.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## Antivírus

O Kaspersky já marcou o Cerne como suspeito pela análise de comportamento. O programa ainda não tem assinatura digital, lê sensores e o histórico de jogos, e fica aberto em segundo plano.

Baixe só pela página de versões deste repositório e confira o código SHA-256. Se o seu antivírus reclamar, não desligue a proteção: abra um relato aqui com o nome do alerta.

## Privacidade e segurança

O Cerne não envia nada do que mede. Só acessa a internet quando você pede: um driver novo, a previsão do tempo ou uma cotação. Veja [PRIVACY.md](PRIVACY.md) e [SECURITY.md](SECURITY.md).

## Aviso

O Cerne muda limites de energia e de clock. É oferecido sem garantia. Não tem ligação com Gigabyte, Clevo, NVIDIA, Intel ou qualquer outra marca citada.

## Licença

[GPL-3.0](LICENSE). O que pertence a terceiros está em [TERCEIROS.md](TERCEIROS.md).
