# Outros computadores: o que dá, o que não dá, e a ordem

Meta: substituir ThrottleStop, MSI Afterburner e o programa do fabricante em qualquer notebook de jogo.
Resposta curta: dá para chegar perto, por módulos. "Sem limitações" não existe, porque ventoinha, energia e voltagem dependem do que cada fabricante deixa controlar.

## O que cada programa faz e onde o Box Box está

| Função | Programa de hoje | No Box Box | Caminho |
|---|---|---|---|
| Segurar a temperatura da CPU | ThrottleStop | No G5 MF, em teste | Limite de clock do Windows, que não precisa de driver |
| Voltagem da CPU | ThrottleStop | Não | Precisa de driver de sistema. Em muitos modelos a BIOS bloqueia |
| Clock e undervolt da placa NVIDIA | Afterburner | Pronto, em teste | Biblioteca oficial da NVIDIA |
| Placa AMD | Afterburner, Adrenalin | Leitura, ajuste e opções de imagem, sem teste numa placa real | ADL e ADLX, da AMD |
| Placa Intel | Afterburner, Intel | Leitura conferida só em vídeo integrado. Ajuste e opções de imagem sem teste numa placa real | IGCL, da Intel |
| Dizer o que vale ajustar | Nenhum | Pronto. Só aconselha, nunca aplica | O que foi medido no próprio computador |
| FPS e tempo de quadro | Afterburner com RTSS | Em teste, com monitores personalizáveis numa janela por cima | Eventos do Windows |
| Ventoinhas, energia e bateria | Programa do fabricante | Só G5 MF | Um módulo por família |

## Placas de vídeo

- **AMD:** o [ADLX](https://github.com/GPUOpen-LibrariesAndSDKs/ADLX) tem licença MIT, leitura, limite de potência e ventoinha. A página não diz o que muda em notebook.
- **Intel:** o [IGCL](https://github.com/intel/drivers.gpu.control-library) vem junto com o driver e oferece leitura e ajuste. O Box Box não inclui nenhum arquivo dele.

Hoje a leitura das duas junta o Windows e a biblioteca que o driver já instala. Ajuste, depois de testar numa placa de verdade.

## Temperatura da CPU em qualquer PC

O caminho comum é a [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0), que lê Intel, AMD, placas-mãe e discos. Para parte dos sensores ela usa um driver de sistema, como o [PawnIO](https://pawnio.eu/), cuja edição oficial é assinada.

**Decisão: não incluir driver agora.** Motivos:

1. O driver antigo desse tipo, o WinRing0, passou a ser [marcado como malicioso pelo Windows](https://github.com/irusanov/ZenTimings/discussions/90).
2. Há relato de anti-cheat que [pune quem tem o PawnIO instalado](https://hardwarecanucks.com/forum/threads/replacement-for-winring0.90203/). É um relato, sem confirmação de fabricante de anti-cheat. O risco é a conta da pessoa.

Se entrar um dia, será opcional, desligado de fábrica e com esse aviso na tela.

## Ventoinhas e energia por fabricante

| Família | Projeto aberto que já resolveu | Licença | Observação |
|---|---|---|---|
| Clevo e Gigabyte G5 | Box Box | GPL-3.0 | Só o G5 MF foi testado |
| ASUS ROG, TUF, Vivobook | [G-Helper](https://github.com/seerge/g-helper) | GPL-3.0 | Usa o driver da própria ASUS |
| Lenovo Legion, LOQ | [Lenovo Legion Toolkit](https://github.com/BartoszCichecki/LenovoLegionToolkit) | GPL-3.0 | Arquivado em julho de 2025; o autor indica cópias mantidas |
| HP Omen | [OmenMon](https://github.com/OmenMon/OmenMon) | GPL-3.0 | Fala com a BIOS e com o controlador da placa |
| MSI, Acer, Dell | A pesquisar | | |
| Computador de mesa | LibreHardwareMonitor | MPL-2.0 | Precisa do driver acima |

O Box Box também é GPL-3.0, então dá para aproveitar código desses projetos mantendo o crédito e a licença.

**Trava que não sai:** cada modelo começa só com leitura, e o comando só é liberado depois de testado nele. Um número que acelera a ventoinha em um notebook pode desacelerar em outro. No G5 MF um deles faz exatamente isso.

## Previsão e aprendizado

Testado em 20 dias de registros reais de um G5 MF, com o modelo aprendendo ao mesmo tempo em que era avaliado:

| Pergunta | Modelo | Chute simples |
|---|---|---|
| Temperatura da placa em 60 s, erro médio | 2,01 °C | 1,99 °C ("não muda") |
| Vai chegar a 86 °C em 2 min: acerto do aviso | 54% | 48% ("já está em 85") |

O modelo não ganha o bastante para mexer em nada. Os registros usados não tinham a potência da placa nem a rotação das ventoinhas, e o Box Box tem.

Por isso a previsão roda **em prova**: aprende a cada 5 segundos, dá mais peso ao que é recente e compara o próprio erro com o chute simples. Só aparece durante o jogo depois de 3 horas e com erro pelo menos 15% menor. Ela nunca muda ajuste sozinha.

O que já é útil hoje é comparar com o normal da própria máquina: placa mais quente **com clock menor** vira aviso no Diagnóstico.

## Ordem

1. Instalar e conferir tudo no G5 MF.
2. Conferir a leitura do Windows em placas AMD e Intel de verdade.
3. Módulo ASUS ou Lenovo, conforme quem aparecer para testar.
4. Conferir o ajuste e as opções de imagem em placas AMD e Intel de verdade.
5. Driver opcional para temperatura em qualquer PC, se o risco com anti-cheat se resolver.
