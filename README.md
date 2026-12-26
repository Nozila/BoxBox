<p align="center"><img src="marca/logo-pneu-vivo.svg" width="132" alt="Logo do Box Box: um pneu com faixas amarelas nas laterais e dois olhos"></p>

<h1 align="center">Box Box</h1>

<p align="center"><b>O engenheiro de pista do seu PC.</b><br>
Um agente para Windows que usa programas por você, cuida do computador e explica o que segura cada jogo.<br>
Gratuito, de código aberto e em português.</p>

<p align="center">
<a href="#instalar">Instalar</a> ·
<a href="#o-que-ele-faz">O que ele faz</a> ·
<a href="#privacidade">Privacidade</a> ·
<a href="#em-quais-computadores-funciona">Compatibilidade</a> ·
<a href="https://buymeacoffee.com/vess">Pagar um café</a>
</p>

![Tela Ao vivo: 187 FPS, tempo de cada quadro, e a frase "A placa de vídeo é o limite agora"](docs/telas/jogo.png)

<p align="center"><sub>As telas são do programa de verdade, com dados de exemplo. O que aparece no seu depende do computador.</sub></p>

> **Versão de teste.** As partes de jogos e de computador foram usadas de verdade em um único modelo, o Gigabyte G5 MF. O que ainda não foi conferido está dito em [Situação](#situação).

## O que ele faz

### Conversa, e resolve

![Conversa: a pessoa manda a foto de um recibo e recebe a planilha pronta](docs/telas/conversa.png)

Aperte **Ctrl + Shift + Espaço**, ou diga "Box Box", e peça.

- **Usa o computador por você.** Abre, pesquisa, clica e escreve. Ele tem um cursor só dele, e o seu continua livre: mexa no mouse e aparece o botão Parar. Quando trava, ele olha a janela, explora, pesquisa como se faz e tenta outro caminho. O que deu certo fica guardado, e na próxima vez ele repete sem gastar IA.
- **Lê o que você manda.** PDF, Word, Excel, fotos e texto: anexe, arraste, cole ou mande do celular. Ele também cria Word, Excel, PDF e texto.
- **Funciona sem IA.** Timers, contas, lembretes, gastos e o estado do computador saem na hora, sem internet. Com uma IA, ele entende perguntas livres e tarefas inteiras.
- **Você escolhe quem pensa.** Google Gemini, que tem chave gratuita, OpenAI, OpenRouter, Groq, qualquer serviço compatível, ou um modelo no seu próprio PC. O Box Box baixa o modelo da conta do fabricante, confere o arquivo, diz se cabe na sua placa e tira ele de lá quando um jogo abre.

### Trabalha enquanto você faz outra coisa

![Tarefas: uma meta em andamento, com os pontos já conferidos e o que falta](docs/telas/tarefas.png)

- **Metas.** "Compara três monitores de até 1.500 reais e escolhe um." Ele divide o pedido, faz, confere cada ponto e diz o que faltou.
- **Tarefas marcadas.** "Todo dia às 8h me diz o tempo", "me avisa quando o dólar passar de 6". O que usa a tela espera o jogo fechar.
- **Arquivos em ordem.** Organiza pastas por tipo ou por mês, mostra antes o que vai mover, nunca apaga e desfaz tudo.
- **Ferramentas externas.** Liga em serviços e programas que seguem o padrão [MCP](https://modelcontextprotocol.io).

### Mostra o que segura o jogo

![Benchmark: 185 FPS em média e o tempo de cada quadro, com o único engasgo destacado](docs/telas/benchmark.png)

- **Conclusão em palavras.** Processador, placa ou limite de FPS: ele diz qual é, com os números que mediu. Sem dados suficientes, diz o que falta medir.
- **Benchmark.** Grava o tempo de cada quadro, compara dois testes e avisa quando a diferença pode ser só acaso.
- **Overlay do seu jeito.** Itens, posição, tamanho, cores e atalhos. É uma janela por cima: nada é colocado dentro do jogo.
- **Biblioteca.** Encontra jogos de Steam, Epic, GOG, Xbox, Riot, EA, Ubisoft, Battle.net e de pastas em qualquer disco, e conta as horas.
- **Ajustes gráficos.** Lê e muda o arquivo do próprio jogo, com cópia antes e botão de desfazer. Também muda 13 ajustes do driver da NVIDIA.

### Avisa, e conta quando passou

![Avisos: o que está acontecendo agora, o que falta resolver e o que já foi resolvido](docs/telas/avisos.png)

Memória cheia, tela presa em 60 Hz, placa esquentando mais que o normal da sua máquina, driver que caiu. Cada aviso diz o que fazer, e o histórico mostra o antes e o depois.

### Vai junto no celular

![Painel no celular: conversa, desempenho ao vivo e o dia](docs/telas/celular.png)

- **Painel para iPhone e Android.** Conversa, desempenho, controles e o seu dia. Instala pela tela do navegador e só abre na sua rede privada do [Tailscale](https://tailscale.com), que é gratuito para uso pessoal.
- **Telegram, Discord e ntfy.** Os lembretes chegam quando você sai de perto. Pelos dois primeiros, você também faz pedidos.

### Cuida do dia

![Dia a dia: a semana, lembretes, compras, notas, combinados e gastos do mês](docs/telas/dia.png)

Escreva como você fala: "gastei 40 no iFood", "põe café na lista", "dentista segunda às 15h". Lembretes, compras, gastos, receitas passo a passo, combinados e a sua agenda do Google, Outlook ou Apple.

### Fala com voz de gente, no seu PC

![Ajustes de voz: seis vozes naturais que falam sem internet](docs/telas/voz.png)

Seis vozes naturais que rodam na sua placa, sem internet e sem conta. Precisam de cerca de 3,6 GB livres de memória de vídeo. Com um jogo aberto, quem fala é a voz do Windows, e a placa fica com o jogo.

<details>
<summary><b>Mais telas: tema claro e uso da IA</b></summary>

![Tela Ao vivo no tema claro](docs/telas/claro.png)

![Uso da IA: consultas por dia e por modelo, com limite diário](docs/telas/uso.png)

</details>

## O que ele não faz sozinho

- **Pergunta antes** de enviar, publicar, apagar ou instalar.
- **Recusa** senhas, documentos, cartões, o último passo de uma compra, bancos, telas de login, terminal, gerenciadores de senha, antivírus e jogos.
- **Não instala driver** e não entra no processo do jogo.
- **O microfone nasce desligado.** Ligado, o som é examinado no próprio PC e jogado fora.

## Privacidade

Não há conta, anúncio nem coleta de dados. O que ele mede e o que você anota fica no seu computador.

Quando você usa uma IA da internet, vão para ela a sua pergunta e o que for preciso para responder. Com um modelo no próprio PC, não vai nada. O detalhe de cada caso está em [PRIVACY.md](PRIVACY.md), e a divisão de permissões em [SECURITY.md](SECURITY.md).

## Instalar

Ainda não há versão pronta para baixar: o que falta está no [plano de lançamento](docs/LANCAMENTO.md). Por enquanto, compile você mesmo. Não precisa instalar nada, porque ele usa o compilador que já vem com o Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Abra o `Cerne.exe` que aparecer na pasta. O arquivo guarda o primeiro nome do projeto. O instalador pergunta quais setores você quer (agente, jogos, computador, luz do teclado e dia a dia), não pede administrador e não baixa nada. O que ficar desligado não aparece nem roda. Para remover, use a lista de aplicativos do Windows.

Precisa de Windows 10 ou 11 de 64 bits.

## Em quais computadores funciona

| Recurso | G5 MF | Outro PC com NVIDIA | PC sem NVIDIA |
|---|---|---|---|
| Agente, conversa, tarefas e dia a dia | Em teste | Deve funcionar | Deve funcionar |
| Jogos, partidas e histórico de quedas | Testado | Deve funcionar | Deve funcionar |
| FPS e tempo de quadro | Em teste | Deve funcionar | Deve funcionar |
| Overlay e benchmark | Em teste | Em teste | Em teste |
| Temperatura, uso e memória da placa | Testado | Deve funcionar | Deve funcionar com driver recente, sem teste |
| Consumo, clock e limite da placa | Leitura testada, limite em teste | Deve funcionar | Não |
| Temperatura do processador | Testada | Se a placa-mãe informar | Se a placa-mãe informar |
| Termostato do processador | Em teste | Desligado | Desligado |
| Modo de energia | Do fabricante | Do Windows | Do Windows |
| Ventoinhas, bateria e luz do teclado | Parcial | Desligado | Desligado |

Comando de firmware só vai para modelo testado, porque o mesmo número pode significar outra coisa em outra placa. O motivo de cada linha está em [docs/COMPATIBILIDADE.md](docs/COMPATIBILIDADE.md), e o caminho para outros fabricantes, em [docs/HARDWARE.md](docs/HARDWARE.md).

**Tem outro computador?** Um [relato de compatibilidade](../../issues/new/choose) é a ajuda que mais faz falta.

## Situação

O que ainda não foi conferido em uso real:

- O agente nas telas do dia a dia. Até aqui, só em telas de exemplo.
- As IAs da internet além do Gemini, Telegram e Discord. Foram testados contra servidores simulados.
- O painel em um celular de verdade. Foi testado em um navegador com o tamanho de um celular.
- Os ajustes do driver da NVIDIA, e os arquivos de todos os jogos.
- Placas AMD e Intel dedicadas.
- O reconhecimento de voz em português, com pessoas.

Modelos pequenos no próprio PC respondem rápido, mas erram mais. Criar imagens usa a API paga do Google, e ele mostra o preço antes.

## Antivírus

O Kaspersky já marcou o programa como suspeito pela análise de comportamento. Ele ainda não tem assinatura digital, lê sensores e o histórico de jogos, e fica aberto em segundo plano.

Se o seu antivírus reclamar, não desligue a proteção: abra um relato com o nome do alerta.

## Apoiar

O Box Box é gratuito e vai continuar assim. Se ele ajudou você:

<a href="https://buymeacoffee.com/vess"><b>☕ Pagar um café</b></a>

## Licença

[GPL-3.0](LICENSE). O que pertence a terceiros está em [TERCEIROS.md](TERCEIROS.md).

Ele muda limites de energia e de clock e é oferecido sem garantia. Não tem ligação com Gigabyte, Clevo, NVIDIA, Intel, AMD ou qualquer outra marca citada.
