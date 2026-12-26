# Privacidade

O Cerne só acessa a internet em três casos, sempre a seu pedido:

- **Procurar atualização**, no driver da NVIDIA. O pedido vai para o site da NVIDIA e leva a família da placa e a versão do Windows. O Cerne não baixa nem instala o driver.
- **Previsão do tempo**, na conversa. O nome da cidade que você escreveu vai para o Open-Meteo.
- **Cotação**, na conversa. A sigla da moeda vai para a AwesomeAPI.

Como em qualquer acesso, esses serviços veem o seu endereço IP. A conversa em si é respondida neste computador e não é enviada a ninguém. Se você ditar com Windows + H, quem ouve é o Windows, pelo serviço de voz da Microsoft.

Não há conta, telemetria, anúncio nem verificação automática de atualização. Os testes de benchmark ficam só no computador, na pasta `testes`.

**O que ele lê neste computador:** temperaturas, clocks e uso; qual programa está em primeiro plano; as bibliotecas de jogos; o histórico de programas do Windows, para somar tempo de jogo; os arquivos de ajustes gráficos dos jogos que ele reconhece; os ajustes recomendados que o NVIDIA App já tiver guardado neste computador; as imagens dos jogos já baixadas pelas lojas; a memória e o processador que cada programa aberto usa; dados das peças, dos discos e da bateria; os registros de falha do Windows; e os registros do ThrottleStop, se existirem. Alguns efeitos de luz usam o volume do som, a cor média da tela ou o fato de uma tecla ter sido apertada. Qual tecla foi não é guardado.

**O que ele grava:** arquivos na mesma pasta do programa, com partidas, quedas, mudanças, ícones dos jogos e configurações. O que você escreve na conversa, com notas, lista, gastos e lembretes, fica em `conversa.json`, sem criptografia. Quando você aplica um ajuste gráfico, ele muda o arquivo daquele jogo, com uma cópia antes na pasta `copias` e um botão para desfazer. O botão "Abrir a pasta" mostra todos. Apagar a pasta apaga tudo.

This program will not transfer any information to other networked systems unless specifically requested by the user.
