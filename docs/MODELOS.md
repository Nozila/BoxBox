# O que já foi medido em cada modelo

Feito por `tools/modelos/registro.py`, a partir de 372 medições de 2026-12-27 a 2026-12-30. Os pedidos são inventados e as telas são de exemplo. Cada linha é uma medida: o mesmo modelo, a mesma prova e a mesma versão do Box Box. Provas diferentes não se somam numa nota só.

Computadores: 12th Gen Intel(R) Core(TM) i5-12500H, NVIDIA GeForce RTX 4050 Laptop GPU de 6 GB, 16 GB de memória.

**Pouco**: menos de 20 pedidos. **Médio**: de 20 a 59. **Bom**: 60 ou mais. "Pronto falso" é dizer que terminou sem ter terminado.

## Usar o computador: modelos na mesma prova

Só provas feitas por mais de um modelo. De cada um entra a primeira medida completa sem ajuste; as repetidas ficam fora, porque o programa já tinha mudado por causa delas.

| Prova | Modelo | Versão | Era inédita | Certos | Prontos falsos | Tempo por passo |
|---|---|---|---|---|---|---|
| lista 14 | Fara 1.5 4B | 4.5.1 37859f6c | não | 13 de 20 | 3 | 7,2 s |
| lista 14 | Qwen3.5 4B | não anotada | sim | 10 de 20 | 5 | 9,8 s |
| lista 14 | Holo 3.1 4B | 4.5.1 37859f6c | não | 5 de 20 | 4 | 12,7 s |
| lista 14 | GUI-Owl 1.5 4B | 4.5.1 37859f6c | não | 5 de 20 | 7 | 16,4 s |
| lista 14 | Qwen3.5 9B | 4.5.1 37859f6c | não | 1 de 5 | 1 | 18,2 s |
| lista 14 | Mage-VL Cowork 4B | 4.5.1 37859f6c | não | 1 de 20 | 5 | 25,5 s |
| lista 14 | UI-Venus 2 9B | 4.5.1 37859f6c | não | 0 de 5 | 0 | 42,9 s |
| lista 29 | Mage-VL Cowork 4B | 4.5.2 a2bd7cbe | não | 16 de 20 | 2 | 12,4 s |
| lista 29 | Fara 1.5 4B | 4.5.2 71ed19eb | sim | 12 de 20 | 4 | 7,6 s |
| lista 30 | Gemini | 4.6.0 2b6ae0af | não | 16 de 19 | 0 | 9,3 s |
| lista 30 | Mage-VL Cowork 4B | 4.5.2 e75c6e34 | sim | 12 de 20 | 2 | 14,6 s |
| lista 30 | Claude Haiku 5.5 | 4.6.0 aced9885 | não | 1 de 5 | 1 | 10,6 s |
| lista 31 | Gemini | 4.6.0 7dad994c | sim | 17 de 17 | 0 | 5,9 s |
| lista 31 | Mage-VL Cowork 4B | 4.6.0 5285865d | não | 13 de 20 | 0 | 17,2 s |
| lista 32 | Gemini | 4.6.0 5285865d | sim | 19 de 20 | 0 | 3,5 s |
| lista 32 | Mage-VL Cowork 4B | 4.7.0 d715ae7d | não | 18 de 20 | 1 | 16,5 s |
| lista 33 | Gemini | 4.7.0 6376ee8e | sim | 17 de 20 | 1 | 7,8 s |
| lista 33 | Mage-VL Cowork 4B | 4.8.0 44faecf0 | não | 9 de 20 | 5 | 20,1 s |
| lista 36 | Gemini | 4.9.0 d75c29b0 | não | 18 de 18 | 0 | 9,5 s |
| lista 36 | Mage-VL Cowork 4B | 4.8.0 06afcc0d | sim | 9 de 20 | 4 | 23,3 s |
| lista 37 | Gemini | 4.9.0 d75c29b0 | sim | 18 de 20 | 0 | 7,3 s |
| lista 37 | Mage-VL Cowork 4B | 4.9.0 f9cc064b | não | 11 de 20 | 4 | 13,3 s |
| lista 38 | Gemini | 4.9.0 d75c29b0 | sim | 19 de 20 | 0 | 5,9 s |
| lista 38 | Mage-VL Cowork 4B | 4.9.0 d112970e | não | 13 de 20 | 4 | 10,5 s |
| lista 39 | Gemini | 4.9.0 d75c29b0 | sim | 18 de 20 | 0 | 6,4 s |
| lista 39 | Mage-VL Cowork 4B | 4.9.0 c4b4649a | não | 15 de 20 | 3 | 12,3 s |
| lista 40 | Gemini | 4.9.0 d75c29b0 | sim | 14 de 14 | 0 | 4,9 s |
| lista 40 | Mage-VL Cowork 4B | não anotada | não | 3 de 6 | 0 | 5,5 s |

## Usar o computador: cada modelo

Só provas inéditas: a primeira medida de cada lista, antes de o programa mudar por causa dela. As listas têm dificuldades parecidas, e não iguais, e o programa mudou entre elas. Por isso a faixa é só a da sorte, e esta tabela **não** diz qual modelo ganha: isso só a prova em comum, na mesma versão, diz.

| Modelo | Tamanho | Certos em provas inéditas | Quanto foi medido | Faixa | Prontos falsos | Tempo por passo | Tokens por segundo |
|---|---|---|---|---|---|---|---|
| Gemini | na internet | 210 de 248 | bom, 13 provas | 80% a 89% | 12 | 5,3 s |  |
| Fara 1.5 4B | 3,6 GB | 195 de 295 | bom, 15 provas | 61% a 71% | 42 | 9,7 s |  |
| Mage-VL Cowork 4B | 3,1 GB | 115 de 200 | bom, 10 provas | 51% a 64% | 39 | 13,3 s | 40 |
| Qwen3.5 4B | 3,4 GB | 10 de 20 | médio, 1 prova | 30% a 70% | 5 | 9,8 s |  |
| Claude Haiku 5.5 | na internet | nenhuma: só fez prova já usada | | | | | |
| GUI-Owl 1.5 4B | 3,0 GB | nenhuma: só fez prova já usada | | | | | |
| Holo 3.1 4B | 3,4 GB | nenhuma: só fez prova já usada | | | | | |
| Qwen3.5 9B | 5,6 GB | nenhuma: só fez prova já usada | | | | | |
| UI-Venus 2 9B | 5,6 GB | nenhuma: só fez prova já usada | | | | | |

## Todas as medidas de usar o computador

| Data | Modelo | Prova | Versão | Ajuste | Certos | Prontos falsos | Tempo por pedido |
|---|---|---|---|---|---|---|---|
| 2026-12-27 21:46 | Gemini | lista 10 | não anotada |  | 11 de 19 | 2 | 25,7 s |
| 2026-12-27 21:50 | Gemini | lista 11 | não anotada |  | 14 de 19 | 4 | 11,3 s |
| 2026-12-27 22:30 | Gemini | lista 12 | não anotada |  | 11 de 15 | 3 | 12,3 s |
| 2026-12-27 23:21 | Gemini | lista resto | não anotada |  | 20 de 25 | 1 | 14,8 s |
| 2026-12-28 15:13 | Qwen3.5 4B | lista 14 | não anotada |  | 10 de 20 | 5 | 28,0 s |
| 2026-12-28 18:49 | Qwen3.5 4B | lista 14 | 4.5.1 37859f6c |  | 9 de 20 | 7 | 25,8 s |
| 2026-12-28 19:03 | Holo 3.1 4B | lista 14 | 4.5.1 37859f6c |  | 5 de 20 | 4 | 40,0 s |
| 2026-12-28 19:20 | GUI-Owl 1.5 4B | lista 14 | 4.5.1 37859f6c |  | 5 de 20 | 7 | 31,1 s |
| 2026-12-28 19:36 | Mage-VL Cowork 4B | lista 14 | 4.5.1 37859f6c |  | 1 de 20 | 5 | 49,7 s |
| 2026-12-28 19:57 | Fara 1.5 4B | lista 14 | 4.5.1 37859f6c |  | 13 de 20 | 3 | 26,2 s |
| 2026-12-28 20:13 | UI-Venus 2 9B | lista 14 | 4.5.1 37859f6c |  | 0 de 5 | 0 | 60,0 s |
| 2026-12-28 20:38 | Qwen3.5 9B | lista 14 | 4.5.1 37859f6c |  | 1 de 5 | 1 | 51,0 s |
| 2026-12-28 20:52 | Fara 1.5 4B | lista 15 | não anotada | antes | 11 de 20 | 3 | 29,4 s |
| 2026-12-28 20:57 | Fara 1.5 4B | lista 15 | não anotada | depois | 12 de 20 | 1 | 30,9 s |
| 2026-12-28 21:34 | Fara 1.5 4B | lista 15 | não anotada | rapido | 5 de 12 | 1 | 37,5 s |
| 2026-12-29 04:13 | Fara 1.5 4B | lista 16 | 4.5.1 ba01ac8c |  | 11 de 20 | 2 | 24,6 s |
| 2026-12-29 09:03 | Fara 1.5 4B | lista 17 | 4.5.1 f0960a4f |  | 14 de 20 | 3 | 22,3 s |
| 2026-12-29 09:14 | Fara 1.5 4B | lista 16 | 4.5.1 f0960a4f |  | 11 de 20 | 3 | 19,0 s |
| 2026-12-29 10:40 | Fara 1.5 4B | lista 18 | 4.5.1 6a7e5167 |  | 14 de 20 | 4 | 19,0 s |
| 2026-12-29 11:02 | Fara 1.5 4B | lista 19 | 4.5.2 5b5a01b9 |  | 11 de 20 | 3 | 21,9 s |
| 2026-12-29 11:40 | Fara 1.5 4B | lista 20 | 4.5.2 126a2a7f |  | 14 de 20 | 3 | 16,7 s |
| 2026-12-29 12:01 | Fara 1.5 4B | lista 21 | 4.5.2 202f4abc |  | 10 de 15 | 2 | 28,7 s |
| 2026-12-29 12:28 | Fara 1.5 4B | lista 22 | 4.5.2 6c1a9bb5 |  | 12 de 20 | 3 | 22,9 s |
| 2026-12-29 12:47 | Fara 1.5 4B | lista 23 | 4.5.2 eba57e71 |  | 12 de 20 | 2 | 25,9 s |
| 2026-12-29 13:10 | Fara 1.5 4B | lista 24 | 4.5.2 8db644b7 |  | 14 de 20 | 3 | 16,1 s |
| 2026-12-29 13:39 | Fara 1.5 4B | lista 25 | 4.5.2 2db148aa |  | 16 de 20 | 2 | 14,9 s |
| 2026-12-29 14:07 | Fara 1.5 4B | lista 26 | 4.5.2 7112314f |  | 17 de 20 | 1 | 16,7 s |
| 2026-12-29 14:39 | Fara 1.5 4B | lista 27 | 4.5.2 51c40dc3 |  | 15 de 20 | 3 | 14,9 s |
| 2026-12-29 15:02 | Fara 1.5 4B | lista 28 | 4.5.2 1fb4dd3d |  | 12 de 20 | 4 | 20,0 s |
| 2026-12-29 15:53 | Fara 1.5 4B | lista 29 | 4.5.2 71ed19eb |  | 12 de 20 | 4 | 24,3 s |
| 2026-12-29 16:19 | Mage-VL Cowork 4B | lista 29 | não anotada |  | 0 de 1 | 0 | 42,8 s |
| 2026-12-29 16:28 | Mage-VL Cowork 4B | lista 29 | não anotada | fora do Box Box, lista na mensagem | 16 de 20 | 1 | 36,2 s |
| 2026-12-29 16:46 | Mage-VL Cowork 4B | lista 29 | 4.5.2 3ee392f8 |  | 5 de 10 | 0 | 55,4 s |
| 2026-12-29 17:24 | Mage-VL Cowork 4B | lista 29 | 4.5.2 2f554211 |  | 1 de 5 | 0 | 54,8 s |
| 2026-12-29 17:35 | Mage-VL Cowork 4B | lista 29 | 4.5.2 a2bd7cbe |  | 16 de 20 | 2 | 33,4 s |
| 2026-12-29 17:57 | Mage-VL Cowork 4B | lista 30 | 4.5.2 e75c6e34 |  | 12 de 20 | 2 | 37,1 s |
| 2026-12-29 18:19 | Mage-VL Cowork 4B | lista 30 | 4.5.2 e4ca43a5 |  | 5 de 15 | 2 | 46,5 s |
| 2026-12-29 18:30 | Mage-VL Cowork 4B | lista 30 | não anotada |  | 2 de 3 | 1 | 11,9 s |
| 2026-12-29 18:36 | Mage-VL Cowork 4B | lista 29 | não anotada | fora do Box Box, lista na mensagem, pensa 90 | 5 de 10 | 1 | 40,5 s |
| 2026-12-29 18:48 | Gemini | lista 30 | 4.6.0 2b6ae0af |  | 16 de 19 | 0 | 21,0 s |
| 2026-12-29 18:52 | Claude Haiku 5.5 | lista 30 | 4.6.0 aced9885 |  | 1 de 5 | 1 | 33,8 s |
| 2026-12-29 18:56 | Gemini | lista 30 | 4.6.0 367345c4 |  | 17 de 18 | 0 | 11,0 s |
| 2026-12-29 18:57 | Mage-VL Cowork 4B | lista 30 | 4.6.0 020b925f |  | 4 de 10 | 0 | 44,7 s |
| 2026-12-29 19:02 | Gemini | lista 31 | 4.6.0 7dad994c |  | 17 de 17 | 0 | 6,9 s |
| 2026-12-29 19:09 | Gemini | lista 32 | 4.6.0 5285865d |  | 19 de 20 | 0 | 6,9 s |
| 2026-12-29 19:15 | Gemini | lista 33 | 4.7.0 6376ee8e |  | 17 de 20 | 1 | 8,2 s |
| 2026-12-29 19:23 | Mage-VL Cowork 4B | lista 31 | 4.6.0 5285865d |  | 13 de 20 | 0 | 34,5 s |
| 2026-12-29 19:45 | Gemini | lista 34 | 4.7.0 d715ae7d |  | 16 de 19 | 1 | 4,1 s |
| 2026-12-29 19:52 | Mage-VL Cowork 4B | lista 32 | 4.7.0 d715ae7d |  | 18 de 20 | 1 | 25,6 s |
| 2026-12-29 19:59 | Gemini | lista 35 | 4.8.0 25736cbb |  | 16 de 20 | 0 | 10,4 s |
| 2026-12-29 20:17 | Mage-VL Cowork 4B | lista 33 | 4.8.0 44faecf0 | normal | 9 de 20 | 5 | 33,2 s |
| 2026-12-29 20:54 | Mage-VL Cowork 4B | lista 36 | 4.8.0 06afcc0d |  | 9 de 20 | 4 | 33,8 s |
| 2026-12-29 21:17 | Mage-VL Cowork 4B | lista 33 | 4.8.0 2868533b | normal | 13 de 20 | 2 | 31,4 s |
| 2026-12-29 21:23 | Mage-VL Cowork 4B | lista 33 | 4.8.0 2868533b | pensa140 | 8 de 10 | 0 | 37,1 s |
| 2026-12-30 04:19 | Gemini | lista 36 | 4.9.0 552b0046 |  | 7 de 11 | 0 | 27,3 s |
| 2026-12-30 04:45 | Mage-VL Cowork 4B | lista 33 | 4.9.0 27e913eb | normal | 13 de 20 | 4 | 25,2 s |
| 2026-12-30 04:58 | Mage-VL Cowork 4B | lista 33 | 4.9.0 27e913eb | pensa140 | 16 de 20 | 0 | 27,0 s |
| 2026-12-30 05:02 | Mage-VL Cowork 4B | lista 33 | 4.9.0 27e913eb | ultima | 9 de 20 | 0 | 39,6 s |
| 2026-12-30 05:14 | Gemini | lista 36 | 4.9.0 d75c29b0 |  | 18 de 18 | 0 | 12,1 s |
| 2026-12-30 05:24 | Gemini | lista 37 | 4.9.0 d75c29b0 |  | 18 de 20 | 0 | 13,1 s |
| 2026-12-30 05:29 | Mage-VL Cowork 4B | lista 33 | 4.9.0 d75c29b0 | novo | 15 de 20 | 3 | 26,5 s |
| 2026-12-30 05:32 | Mage-VL Cowork 4B | lista 33 | 4.9.0 d75c29b0 | novo140 | 19 de 20 | 0 | 23,1 s |
| 2026-12-30 05:32 | Gemini | lista 38 | 4.9.0 d75c29b0 |  | 19 de 20 | 0 | 11,2 s |
| 2026-12-30 05:41 | Gemini | lista 39 | 4.9.0 d75c29b0 |  | 18 de 20 | 0 | 10,9 s |
| 2026-12-30 05:55 | Gemini | lista 40 | 4.9.0 d75c29b0 |  | 14 de 14 | 0 | 5,2 s |
| 2026-12-30 05:56 | Mage-VL Cowork 4B | lista 40 | não anotada | interrompida | 3 de 6 | 0 | 29,4 s |
| 2026-12-30 05:56 | Mage-VL Cowork 4B | lista 37 | 4.9.0 f9cc064b | cega | 11 de 20 | 4 | 26,6 s |
| 2026-12-30 06:18 | Mage-VL Cowork 4B | lista 37 | 4.9.0 d112970e | fim | 15 de 20 | 1 | 24,0 s |
| 2026-12-30 06:30 | Mage-VL Cowork 4B | lista 38 | 4.9.0 d112970e | cega | 13 de 20 | 4 | 24,1 s |
| 2026-12-30 06:57 | Mage-VL Cowork 4B | lista 38 | 4.9.0 c4b4649a | fim2 | 13 de 20 | 3 | 24,0 s |
| 2026-12-30 07:08 | Mage-VL Cowork 4B | lista 39 | 4.9.0 c4b4649a | cega | 15 de 20 | 3 | 20,2 s |
| 2026-12-30 07:30 | Mage-VL Cowork 4B | lista 41 | 4.9.0 1eb39964 | cega | 13 de 20 | 3 | 22,4 s |
| 2026-12-30 07:42 | Mage-VL Cowork 4B | lista 42 | 4.9.0 1eb39964 | cega | 13 de 20 | 2 | 28,8 s |
| 2026-12-30 08:17 | Mage-VL Cowork 4B | lista 43 | 4.9.1 b9d03b7c | cega | 14 de 20 | 4 | 26,2 s |
| 2026-12-30 08:50 | Mage-VL Cowork 4B | lista 44 | 4.9.1 18a860b5 | cega | 8 de 20 | 5 | 28,8 s |
| 2026-12-30 09:08 | Mage-VL Cowork 4B | lista 45 | 4.9.1 817d390b | cega | 7 de 20 | 7 | 29,9 s |
| 2026-12-30 09:23 | Mage-VL Cowork 4B | lista 43 | 4.9.2 f0a21041 | controle | 15 de 20 | 1 | 27,9 s |
| 2026-12-30 09:36 | Mage-VL Cowork 4B | lista 44 | 4.9.2 f0a21041 | controle | 12 de 20 | 2 | 23,9 s |
| 2026-12-30 10:00 | Mage-VL Cowork 4B | lista 45 | 4.9.2 9693b9c1 | semfim | 15 de 20 | 1 | 24,7 s |
| 2026-12-30 10:07 | Mage-VL Cowork 4B | lista 45 | 4.9.2 9693b9c1 | comfim | 15 de 20 | 4 | 14,3 s |
| 2026-12-30 10:23 | Mage-VL Cowork 4B | lista 45 | 4.9.2 cae390e9 | fimnovo | 17 de 20 | 1 | 18,2 s |
| 2026-12-30 10:33 | Mage-VL Cowork 4B | lista 44 | 4.9.2 cae390e9 | fimnovo | 16 de 20 | 1 | 20,2 s |
| 2026-12-30 10:50 | Mage-VL Cowork 4B | lista 46 | 4.9.2 20b9e664 | cega | 13 de 20 | 3 | 25,9 s |
| 2026-12-30 11:04 | Mage-VL Cowork 4B | lista 46 | 4.9.2 d6a60c20 | controle | 4 de 5 | 0 | 36,0 s |
| 2026-12-30 11:08 | Mage-VL Cowork 4B | lista 46 | 4.9.2 fe849a73 | controle2 | 17 de 20 | 1 | 21,4 s |
| 2026-12-30 11:19 | Mage-VL Cowork 4B | lista 45 | 4.9.2 fe849a73 | controle2 | 16 de 20 | 2 | 20,8 s |
| 2026-12-30 11:54 | Mage-VL Cowork 4B | lista 47 | 4.9.3 17a68e6d | cega | 15 de 20 | 4 | 17,8 s |
| 2026-12-30 12:17 | Mage-VL Cowork 4B | lista 47 | 4.9.3 fe12aaf4 | regras47 | 19 de 20 | 0 | 14,9 s |
| 2026-12-30 14:32 | Mage-VL Cowork 4B | lista 45 | 4.9.6 f083392b | cega | 19 de 20 | 1 | 18,1 s |
| 2026-12-30 14:44 | Mage-VL Cowork 4B | lista 48 | 4.9.6 f083392b | cega | 11 de 20 | 5 | 25,5 s |
| 2026-12-30 18:16 | Mage-VL Cowork 4B | lista 48 | 4.9.10 7174c878 |  | 3 de 5 | 0 | 29,5 s |

## Achar o botão na imagem

| Modelo | Prova | Onde | Certos | Tempo | Placa usada |
|---|---|---|---|---|---|
| Fara 1.5 4B | 16 alvos do Paint | placa | 10 de 16 | 2,1 s | 4,4 GB |
| Fara 1.5 4B | 16 alvos do Paint | processador | sem nota, 1 feitos | 61,7 s |  |
| GUI-Owl 1.5 4B | 16 alvos do Paint | placa | 10 de 16 | 1,2 s | 5,7 GB |
| GUI-Owl 1.5 4B | 16 alvos do Paint | processador | 9 de 16 | 12,9 s |  |
| Mage-VL Cowork 4B | 16 alvos do Paint | processador | 1 de 16 | 14,8 s |  |
| Qwen3.5 4B | 16 alvos do Paint | placa | 11 de 16 | 2,2 s | 4,2 GB |

## Conversar

Nada medido ainda.

## Desenhar por imagem

| Modelo | Prova | Onde | Certos | Tempo | Placa usada |
|---|---|---|---|---|---|
| Bonsai (imagem) | desenhos 1 | placa | sem nota, 3 feitos | 132,2 s |  |
| FLUX.2 klein 4B | 6 pedidos dificeis | placa | sem nota, 6 feitos | 6,4 s |  |
| FLUX.2 klein 4B | 6 pedidos em portugues | placa | sem nota, 6 feitos | 6,6 s |  |
| FLUX.2 klein 4B | com menos placa (ate 2 GB de placa) | placa | sem nota, 1 feitos | 5,1 s | 1,7 GB |
| FLUX.2 klein 4B | com menos placa (ate 3 GB de placa) | placa | sem nota, 1 feitos | 6,8 s | 2,5 GB |
| FLUX.2 klein 4B | com menos placa (ate 4 GB de placa) | placa | sem nota, 1 feitos | 7,2 s | 3,0 GB |
| FLUX.2 klein 4B | com menos placa (ate 6 GB de placa) | placa | sem nota, 1 feitos | 7,4 s | 3,0 GB |
| FLUX.2 klein 4B | com menos placa | processador | sem nota, 1 feitos | 114,0 s |  |
| FLUX.2 klein 4B | desenhos 1 | placa | sem nota, 3 feitos | 6,7 s |  |
| Z-Image Turbo Q3_K_M | 6 pedidos dificeis | placa | sem nota, 6 feitos | 13,2 s |  |

## Ouvir

Nada medido ainda.

## Falar

Nada medido ainda.

## Buscar

Nada medido ainda.

22 medidas de 27/12 não têm o modelo anotado. Estão guardadas e não entram em conta nenhuma.
