# Privacidade

O Cerne só acessa a internet quando você pede ou liga algo que precisa dela. Tudo abaixo nasce desligado ou depende de um pedido seu:

- **Procurar atualização**, no driver da NVIDIA. O pedido vai para o site da NVIDIA e leva a família da placa e a versão do Windows. O Cerne não baixa nem instala o driver.
- **Previsão do tempo**, na conversa. O nome da cidade que você escreveu vai para o Open-Meteo.
- **Cotação**, na conversa. A sigla da moeda vai para a AwesomeAPI.
- **Reconhecimento de voz**. O download vem do GitHub do Vosk e do site alphacephei.com. Depois disso funciona sem internet.
- **Receita por endereço**. O Cerne abre a página que você colou.
- **Agenda**. Se você colar um endereço iCal, o Cerne lê esse endereço de tempos em tempos. Ele nunca escreve nela.
- **Inteligência artificial**, só com uma chave do Google Gemini que você cria e digita. Vão para o Google: a sua pergunta, as mensagens recentes da conversa, as memórias guardadas, sua cidade e apelidos, um resumo do que está em aberto e o que cada ferramenta usada devolveu, como notas, gastos, agenda ou o estado do computador. Se você ligar "Usar o que foi dito por perto", vai também o texto dos últimos 2 minutos. Avisos por situação, combinados ouvidos, checagem de fatos, negociador e tradução enviam o texto do trecho ouvido. Na chave gratuita, o Google pode usar esse conteúdo para melhorar os produtos dele: não use para nada confidencial.
- **Voz do Gemini**, se você escolher. O texto de cada resposta falada vai para o Google virar som.

Como em qualquer acesso, esses serviços veem o seu endereço IP. Sem a chave, a conversa é respondida neste computador e não é enviada a ninguém.

**Microfone.** Só é aberto quando você liga "Atender pelo nome", toca no botão de falar ou escolhe o microfone para a legenda. O som é examinado na memória deste computador e descartado: nunca é gravado nem enviado. O texto do que foi dito por perto fica na memória por 2 minutos, ou por até 2 horas enquanto o negociador está ligado, e some ao desligar. Avise as pessoas em volta: em alguns lugares, ouvir uma conversa sem avisar é proibido.

 Se você ditar com Windows + H, quem ouve é o Windows, pelo serviço de voz da Microsoft.

Não há conta, telemetria, anúncio nem verificação automática de atualização. Os testes de benchmark ficam só no computador, na pasta `testes`.

**O que ele lê neste computador:** temperaturas, clocks e uso; qual programa está em primeiro plano; as bibliotecas de jogos; o histórico de programas do Windows, para somar tempo de jogo; os arquivos de ajustes gráficos dos jogos que ele reconhece; os ajustes recomendados que o NVIDIA App já tiver guardado neste computador; as imagens dos jogos já baixadas pelas lojas; a memória e o processador que cada programa aberto usa; dados das peças, dos discos e da bateria; os registros de falha do Windows; e os registros do ThrottleStop, se existirem. Alguns efeitos de luz usam o volume do som, a cor média da tela ou o fato de uma tecla ter sido apertada. Qual tecla foi não é guardado.

**O que ele grava:** arquivos na mesma pasta do programa, com partidas, quedas, mudanças, ícones dos jogos e configurações. O que você escreve na conversa, com notas, lista, gastos e lembretes, fica em `conversa.json`, sem criptografia, junto com receitas, agenda, legendas recentes e os ajustes do assistente. A chave do Gemini fica em `chave.dat`, cifrada pela sua conta do Windows. O reconhecimento de voz fica na pasta `voz`. Quando você aplica um ajuste gráfico, ele muda o arquivo daquele jogo, com uma cópia antes na pasta `copias` e um botão para desfazer. O botão "Abrir a pasta" mostra todos. Apagar a pasta apaga tudo.

This program will not transfer any information to other networked systems unless specifically requested by the user.
