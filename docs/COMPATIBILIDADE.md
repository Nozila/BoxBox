# Compatibilidade

Regra do projeto: **comando de firmware só vai para modelo testado.** O mesmo número pode significar outra coisa em uma placa parecida. No G5 MF, por exemplo, um dos valores do comando de ventoinha deixa as ventoinhas mais lentas com o processador a 95 °C.

A lista fica em `Machine.Tested`, em `src/Engine.cs`, e compara fabricante e modelo gravados na BIOS. Fora dela, o Cerne nem carrega a biblioteca do fabricante, e a tela esconde os controles que não valem.

| Parte | De que depende | Em outros computadores |
|---|---|---|
| Partidas, quedas e mudanças | Registros do Windows | Deve funcionar |
| FPS | Eventos gráficos do Windows (DXGI), com permissão de administrador | Deve funcionar em qualquer placa. Jogos em OpenGL ou Vulkan podem não aparecer |
| Placa de vídeo | Driver da NVIDIA (NVML) | Só NVIDIA. AMD e Intel ficam sem leitura |
| Potência e clock do processador | Contadores do Windows | Deve funcionar em Intel. Em AMD falta conferir |
| Temperatura do processador | Zona térmica do Windows, conferida com o firmware | Desligada: sem o firmware para conferir, o número pode ser de outra peça |
| Termostato | A temperatura acima | Desligado. O teto de 4500 MHz no código é do i5-12500H |
| Ventoinhas, energia, bateria e teclado | Biblioteca InsydeDCHU do fabricante | Só G5 MF |

## Como um modelo entra na lista

1. Alguém com o computador abre um relato de compatibilidade.
2. Primeiro só leitura: tipo de teclado, temperatura e rotação, comparadas com outro programa.
3. Depois um comando por vez, com o computador frio, sem jogo, e com o valor original anotado.
4. Ventoinhas: a rotação tem que subir no máximo e voltar no automático.
5. O modelo exato entra na lista com o nome de quem testou.

## Prováveis próximos

Outros Gigabyte G5 e G7 e notebooks de base Clevo que usam o mesmo Control Center. É uma suposição pela semelhança do programa, ainda sem teste.

Notebooks de outras bases e computadores de mesa precisam de um módulo próprio para ventoinhas e luz. Para eles, o caminho mais curto é manter o modo reduzido.
