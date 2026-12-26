<img src="marca/logo-arco.svg" width="96" alt="Logo do Cerne">

# Cerne

Centro de controle gratuito e de código aberto para notebooks de jogo. Um programa só para ver o que está segurando o FPS, controlar calor e ventoinhas, e entender por que o computador caiu.

**Situação:** versão de teste. Foi usado de verdade em um único modelo, o **Gigabyte G5 MF**. Em outros computadores funciona em modo reduzido (veja abaixo).

## O que faz

- Mostra se o limite é o processador ou a placa de vídeo, com FPS e tempo de cada quadro.
- Tem um assistente que reage ao mouse e ao que acontece no computador. Clique nele e ele conta o que percebeu. Tudo sai de medições e registros locais; não é um chat e não usa a internet.
- Mostra na barra de tarefas o modo ativo, as temperaturas e os limites.
- Mostra monitores sobre o jogo, com uma conclusão em palavras quando algo atrapalha. É uma janela por cima: nada é colocado dentro do jogo. Não aparece em jogos antigos com tela cheia exclusiva.
- Grava benchmarks com o tempo de cada quadro, compara dois testes e diz se a diferença é maior que o acaso.
- Conclui, a partir das partidas gravadas, quem segura cada jogo: um limite de FPS, o processador ou a placa. Cada conclusão mostra os números e quantos minutos foram medidos. Sem dados suficientes, ele diz o que falta medir.
- Lê os ajustes gráficos do arquivo do próprio jogo (Unreal, Battlefield 6 e Overwatch), sem mudar nada, e usa os benchmarks para medir quanto vale cada ajuste.
- Faz um raio-x do computador: taxa da tela, RAM, Resizable BAR, ligação da placa, discos, bateria e ajustes do Windows. Mostra também os programas que mais pesam.
- Muda ajustes do driver da NVIDIA por jogo. A gravação no driver ainda não foi testada em uso real.
- Procura o driver mais novo no site da NVIDIA, só quando você pede.
- Guarda partidas e quedas, e compara antes e depois de cada mudança de driver ou do Windows.
- Reconhece jogos da Steam, da Epic e de outras pastas.
- Permite limitar o clock da placa NVIDIA por jogo.
- Compara a placa com o normal da própria máquina e avisa quando ela esquenta mais trabalhando menos.
- No G5 MF: modo de energia, ventoinhas, limite de carga da bateria, termostato do processador e luz do teclado.

## Em quais computadores funciona

| Recurso | G5 MF | Outro PC com NVIDIA | PC sem NVIDIA |
|---|---|---|---|
| Jogos, partidas e histórico de quedas | Testado | Deve funcionar | Deve funcionar |
| FPS e tempo de quadro | Em teste | Deve funcionar | Deve funcionar |
| Monitores sobre o jogo e benchmark | Em teste | Em teste | Em teste |
| Temperatura, clock e limite da placa | Leitura testada; limite em teste | Deve funcionar | Não |
| Temperatura do processador e termostato | Leitura testada; termostato em teste | Desligado | Desligado |
| Ventoinhas, modo de energia, bateria e teclado | Parcial, veja o detalhe | Desligado | Desligado |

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

O Cerne não envia nada do que mede. Só acessa a internet quando você manda procurar um driver novo no site da NVIDIA. Veja [PRIVACY.md](PRIVACY.md) e [SECURITY.md](SECURITY.md).

## Aviso

O Cerne muda limites de energia e de clock. É oferecido sem garantia. Não tem ligação com Gigabyte, Clevo, NVIDIA, Intel ou qualquer outra marca citada.

## Licença

[GPL-3.0](LICENSE). O que pertence a terceiros está em [TERCEIROS.md](TERCEIROS.md).
