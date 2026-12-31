# Licenças e marcas

**Box Box** é distribuído sob a [GPL-3.0](LICENSE). Copyright (C) 2026 Nozila e quem contribuiu. Você pode usar, estudar, mudar e redistribuir. Quem distribuir uma versão modificada precisa manter esta licença e oferecer o código dela. Não há garantia.

## O que vai dentro do programa

No `BoxBox.exe` de hoje, feito em C#, só código deste repositório e os desenhos de lojas e marcas listados aqui, sem biblioteca nem fonte de terceiros. A linha de comando em Rust, para Linux e Mac, é montada pelos testes automáticos e ainda não é publicada. Ela leva as bibliotecas da lista mais abaixo.

| Item | Para quê | De onde |
|---|---|---|
| [Simple Icons](https://github.com/simple-icons/simple-icons) 16.42.0 (CC0 1.0): Epic Games, Steam, GOG, itch.io, Ubisoft, EA, Battle.net, Humble Bundle, Alienware e Game Jolt | Mostrar de que loja é cada jogo grátis, em uma cor só, em `src/Shops.cs` | GitHub do projeto |
| [Simple Icons](https://github.com/simple-icons/simple-icons) 16.42.0 (CC0 1.0): Gemini, Claude, Mistral, Qwen, Google, NVIDIA, Hugging Face, OpenRouter, OpenCode, Ollama, LM Studio, GitHub Copilot, Kimi, Cline, Cursor, WhatsApp, Telegram, Discord, ntfy, Matrix, Mattermost, Zulip, Signal, Spotify, Home Assistant, Tailscale, GitHub, Model Context Protocol, Apple e Android | Mostrar de quem é cada IA, agente e canal de conversa, em uma cor só, em `src/Brands.cs` | jsDelivr, pacote `simple-icons` |
| [Lobe Icons](https://github.com/lobehub/lobe-icons) 1.107.0 (MIT, Copyright (c) 2023 LobeHub): OpenAI, Microsoft, IBM, Liquid AI, Groq, Junie, Kiro, Grok, OpenHands, Goose, Kilo, Amp, Devin, Qoder e CodeBuddy | O mesmo | jsDelivr, pacote `@lobehub/icons-static-svg` |
| [Bootstrap Icons](https://github.com/twbs/icons) 1.13.2 (MIT, Copyright (c) 2019-2024 The Bootstrap Authors): Slack, Microsoft Teams e Windows | O mesmo | jsDelivr, pacote `bootstrap-icons` |

A licença vale para o desenho, não para a marca: os logotipos pertencem aos donos. Quem não tem desenho lá aparece com o ícone da função. As outras lojas aparecem com uma sacola desenhada para este projeto e o nome delas.

<details><summary>Texto da licença MIT, que vale para Lobe Icons e Bootstrap Icons</summary>

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

</details>

As seis amostras de voz em `src/vozes` foram geradas por computador para este projeto, a partir de descrições escritas, sem gravar nem imitar uma pessoa, e seguem a mesma licença do código. A rede própria é uma implementação do padrão público [Noise](https://noiseprotocol.org/noise.html), escrita aqui.

A versão leve usa só o Python e o que ele já traz.

### No executável que tiver Rust

O código em `nucleo` usa estas bibliotecas, e elas passam a fazer parte de qualquer executável feito com ele. As versões vêm do `nucleo/Cargo.lock` e as licenças são as que cada projeto declara no crates.io. O teste automático falha se esta lista ficar diferente do que é usado.

<!-- cargo -->
| Biblioteca | Licença | Para quê |
|---|---|---|
| aho-corasick 1.1.5 | Unlicense OR MIT | Parte do regex |
| argon2 0.6.0 | MIT OR Apache-2.0 | Tornar lento adivinhar a senha mestra do cofre |
| arrayvec 0.7.9 | MIT OR Apache-2.0 | Parte do rust_decimal |
| aws-lc-rs 1.20.0 | ISC AND (Apache-2.0 OR ISC) | Cifrar, assinar e a troca de chaves que resiste a computador quântico, no cofre de contas |
| aws-lc-sys 0.48.0 | ISC AND (Apache-2.0 OR ISC) AND Apache-2.0 AND MIT AND BSD-3-Clause AND (Apache-2.0 OR ISC OR MIT) AND (Apache-2.0 OR ISC OR MIT-0) | Parte do aws-lc-rs |
| base64ct 1.8.3 | Apache-2.0 OR MIT | Parte do argon2 |
| bit-set 0.8.0 | Apache-2.0 OR MIT | Parte do fancy-regex |
| bit-vec 0.8.0 | Apache-2.0 OR MIT | Parte do fancy-regex |
| bitflags 2.13.3 | MIT OR Apache-2.0 | Parte do security-framework, só no Mac |
| blake2 0.11.0 | MIT OR Apache-2.0 | Parte do argon2 |
| block-buffer 0.12.3 | MIT OR Apache-2.0 | Parte do argon2 |
| cfg-if 1.0.5 | MIT OR Apache-2.0 | Parte do ring |
| cmov 0.5.4 | Apache-2.0 OR MIT | Parte do argon2 |
| core-foundation 0.10.1 | MIT OR Apache-2.0 | Parte do rustls-platform-verifier, só no Mac |
| core-foundation-sys 0.8.7 | MIT OR Apache-2.0 | Parte do rustls-platform-verifier, só no Mac |
| cpufeatures 0.3.2 | MIT OR Apache-2.0 | Parte do argon2 |
| crypto-common 0.2.2 | MIT OR Apache-2.0 | Parte do argon2 |
| ctutils 0.4.9 | Apache-2.0 OR MIT | Parte do argon2 |
| digest 0.11.3 | MIT OR Apache-2.0 | Parte do argon2 |
| fancy-regex 0.22.0 | MIT | Entender pedidos com as mesmas expressões do C# |
| foldhash 0.2.0 | Zlib | Parte do rqrr |
| g2gen 1.2.3 | MIT/Apache-2.0 | Parte do rqrr |
| g2p 1.2.3 | MIT/Apache-2.0 | Parte do rqrr |
| g2poly 1.2.3 | MIT/Apache-2.0 | Parte do rqrr |
| getrandom 0.2.17 | MIT OR Apache-2.0 | Parte do ring |
| hashbrown 0.17.2 | MIT OR Apache-2.0 | Parte do rqrr |
| hybrid-array 0.4.16 | MIT OR Apache-2.0 | Parte do argon2 |
| libc 0.2.192 | MIT OR Apache-2.0 | Falar com o sistema no Linux e no Mac |
| log 0.4.35 | MIT OR Apache-2.0 | Parte do rustls-platform-verifier |
| lru 0.18.5 | MIT | Parte do rqrr |
| memchr 2.8.4 | Unlicense OR MIT | Parte do regex |
| num-traits 0.2.19 | MIT OR Apache-2.0 | Parte do rust_decimal |
| once_cell 1.21.4 | MIT OR Apache-2.0 | Parte do rustls |
| openssl-probe 0.2.2 | MIT OR Apache-2.0 | Achar a lista de autoridades do sistema, só no Linux |
| proc-macro2 1.0.113 | MIT OR Apache-2.0 | Parte do rqrr |
| quote 1.0.47 | MIT OR Apache-2.0 | Parte do rqrr |
| regex 1.13.2 | MIT OR Apache-2.0 | Travas do agente |
| regex-automata 0.4.19 | MIT OR Apache-2.0 | Parte do regex |
| regex-syntax 0.8.12 | MIT OR Apache-2.0 | Parte do regex |
| ring 0.17.14 | Apache-2.0 AND ISC | As contas da conexão fechada do e-mail |
| rqrr 0.11.0 | (MIT OR Apache-2.0) AND ISC | Ler o QR do código de 6 dígitos em uma imagem |
| rust_decimal 1.43.0 | MIT | Contas de dinheiro |
| rustls 0.23.49 | Apache-2.0 OR ISC OR MIT | A conexão fechada com o servidor de e-mail e com os serviços das chaves |
| rustls-native-certs 0.8.5 | Apache-2.0 OR ISC OR MIT | Ler as autoridades em que o sistema confia, só no Linux |
| rustls-pki-types 1.16.0 | MIT OR Apache-2.0 | Parte do rustls |
| rustls-platform-verifier 0.7.1 | MIT OR Apache-2.0 | Perguntar ao sistema se o servidor é mesmo ele |
| rustls-webpki 0.103.17 | ISC | Parte do rustls |
| security-framework 3.7.0 | MIT OR Apache-2.0 | Parte do rustls-platform-verifier, só no Mac |
| security-framework-sys 2.17.0 | MIT OR Apache-2.0 | Parte do rustls-platform-verifier, só no Mac |
| subtle 2.6.1 | BSD-3-Clause | Parte do rustls |
| syn 2.0.119 | MIT OR Apache-2.0 | Parte do rqrr |
| tinyvec 1.13.3 | Zlib OR Apache-2.0 OR MIT | Parte do unicode-normalization |
| typenum 1.20.1 | MIT OR Apache-2.0 | Parte do argon2 |
| unicode-ident 1.0.27 | (MIT OR Apache-2.0) AND Unicode-3.0 | Parte do rqrr |
| unicode-normalization 0.1.26 | (MIT OR Apache-2.0) AND Unicode-3.0 | Comparar texto com e sem acento |
| untrusted 0.9.0 | ISC | Parte do ring |
| windows-link 0.2.1 | MIT OR Apache-2.0 | Parte do windows-sys |
| windows-sys 0.61.2 | MIT OR Apache-2.0 | Falar com o Windows |
| zeroize 1.9.2 | Apache-2.0 OR MIT | Apagar da memória o que era segredo |
<!-- fim -->

Onde há escolha, vale a MIT. As que não dão escolha, a ISC, a BSD de três cláusulas e a Apache 2.0, podem ser usadas em um programa com a GPL 3.0. Entra também a biblioteca padrão do [Rust](https://github.com/rust-lang/rust) (MIT ou Apache 2.0). O `Cargo.lock` cita outros pacotes que servem só para compilar ou para partes que o Box Box não liga; eles não vão no executável.

Essas licenças pedem que o texto e os avisos de autoria acompanhem o programa. O teste automático junta os arquivos de licença de cada biblioteca em `licencas`, e o pacote da linha de comando leva os textos na pasta `licencas`.

## O que ele usa quando já existe no computador

Nada disto é copiado nem distribuído por este projeto. Cada item segue a licença do dono.

| Item | Para quê |
|---|---|
| Windows, .NET Framework 4 e a fonte Segoe UI | Base do programa |
| Driver da NVIDIA (`nvml.dll` e `nvapi64.dll`) | Leitura da placa e ajustes por jogo |
| Driver da AMD (`atiadlxx.dll`) e da Intel (`ControlLib.dll`) | Leitura da placa. As estruturas foram escritas aqui a partir da documentação pública do [ADL](https://github.com/GPUOpen-LibrariesAndSDKs/display-library) e do [IGCL](https://github.com/intel/drivers.gpu.control-library), sem copiar os arquivos deles |
| Biblioteca `InsydeDCHU.dll`, do Control Center | Teclado, ventoinhas e energia, só no Gigabyte G5 MF |
| Ícones e capas que a Steam e os jogos já guardaram | Mostrar os seus jogos na tela |
| Arquivos de configuração dos jogos | Mostrar os ajustes gráficos |
| No Linux: systemd (`busctl`), at-spi2-core, xdg-utils e o servidor X11 | Ler as janelas, abrir endereços e pastas, arrastar, ver a imagem de uma janela e ler o que foi copiado, só na linha de comando em Rust |

## O que o Box Box baixa, só quando você clica

| Item | Para quê | De onde |
|---|---|---|
| [Vosk](https://github.com/alphacep/vosk-api) 0.3.45 (Apache 2.0) | Reconhecer a fala no próprio computador | GitHub do projeto |
| [Modelos do Vosk](https://alphacephei.com/vosk/models) | Um por idioma, cada um com a licença indicada na página | Site do projeto |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) 2.0.4 (Apache 2.0), com [ONNX Runtime](https://github.com/microsoft/onnxruntime) (MIT) | Rodar o ouvido atento no processador. Só baixa se você pedir | NuGet, pacote do projeto |
| [Nemotron 3.5 ASR Streaming](https://huggingface.co/nvidia/nemotron-3.5-asr-streaming-0.6b) da NVIDIA (OpenMDW 1.1), convertido pelo autor do sherpa-onnx | O modelo do ouvido atento. Só baixa se você pedir | Hugging Face |
| [Parakeet TDT 0.6B v3](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3) da NVIDIA (CC BY 4.0), convertido pelo autor do sherpa-onnx | Ouvir de novo a frase inteira. Só baixa se você pedir | Hugging Face |
| [Silero VAD](https://github.com/snakers4/silero-vad) v5 (MIT) | Saber quando alguém está falando | GitHub do sherpa-onnx |
| [llama.cpp](https://github.com/ggml-org/llama.cpp) b13722 (MIT) | Rodar modelos de IA no próprio computador | GitHub do projeto |
| Bibliotecas CUDA da NVIDIA (cudart, cuBLAS 12.4), licença da NVIDIA | Só para quem escolhe o motor da NVIDIA. Não vêm com o Box Box | GitHub do llama.cpp |
| [stable-diffusion.cpp](https://github.com/leejet/stable-diffusion.cpp) master-1352 (MIT) | Criar a imagem que o agente desenha com cor. Só baixa se você pedir | GitHub do projeto |
| [FLUX.2 klein 4B](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B), da Black Forest Labs (Apache 2.0), na [versão reduzida da Unsloth](https://huggingface.co/unsloth/FLUX.2-klein-4B-GGUF), com o [Qwen3 4B](https://huggingface.co/Qwen/Qwen3-4B-GGUF) da Alibaba (Apache 2.0) | O modelo que imagina o desenho e o que entende o pedido | Hugging Face |
| Modelos de IA da lista: Qwen, Gemma, Ministral, Granite e gpt-oss (Apache 2.0) | Responder sem internet | Contas dos fabricantes e do projeto do motor no Hugging Face |
| [Mage-VL Cowork 4B](https://huggingface.co/microsoft/Mage-VL-Cowork), da Microsoft (Apache 2.0), na [versão reduzida do projeto do motor](https://huggingface.co/ggml-org/Mage-VL-Cowork-GGUF) | Usar programas e sites olhando a tela, sem internet. As instruções que ele recebe, em `src/Native.cs` e `nucleo/agente/src/native.rs`, são as do projeto dele | Conta do projeto do motor no Hugging Face |
| [Fara 1.5 4B](https://huggingface.co/microsoft/Fara1.5-4B), da Microsoft (MIT), na [versão reduzida de bartowski](https://huggingface.co/bartowski/Fara1.5-4B-GGUF) | Usar programas e sites na tela, sem internet | Conta de quem reduziu, só o arquivo conferido peça por peça com o original |
| [Qwen3-TTS 1.7B Base](https://huggingface.co/ggml-org/Qwen3-TTS-12Hz-1.7B-Base-GGUF), da Alibaba (Apache 2.0) | Falar com voz natural, no próprio computador | Conta do projeto do motor no Hugging Face |
| [Node.js](https://nodejs.org) 26.15.1 (MIT e licenças que ele lista) | Rodar a ligação com o WhatsApp | nodejs.org |
| [Baileys](https://github.com/WhiskeySockets/Baileys) 7.2.4 (MIT) e os pacotes que ela usa, em `src/zap/package-lock.json` | Falar com o WhatsApp como aparelho conectado | npmjs.org, cada pacote conferido e sem rodar instaladores |
| Outros modelos que você procurar | O mesmo | Só contas de fabricantes no Hugging Face, cada um com a licença da página dele |

O endereço, o tamanho e a impressão digital de cada arquivo ficam no código. Nos modelos que você procurar, vêm da página do fabricante. O que vier diferente é apagado sem abrir.

## Serviços consultados

A lista de promoções menores vem do [GamerPower](https://www.gamerpower.com/), com o crédito na tela. Previsão do tempo: [Open-Meteo](https://open-meteo.com/). Cotações: AwesomeAPI. Perguntas de fato: [Wikidata](https://www.wikidata.org/) (CC0) e [Wikipédia](https://pt.wikipedia.org/) (CC BY-SA 4.0), com o endereço na resposta.

## Marcas

NVIDIA, GeForce, Gigabyte, Clevo, Intel, AMD, Steam, Epic, GOG, itch.io, Ubisoft, EA, Battle.net, Humble Bundle, Alienware, Game Jolt, Microsoft, Prime Gaming, IndieGala, Stove, Battlefield, Cyberpunk 2077, Slack, Teams, Telegram, Discord, WhatsApp e os demais nomes pertencem aos donos. Aparecem só para dizer com o que o Box Box funciona. O projeto não tem ligação com nenhuma dessas empresas nem é aprovado por elas.
