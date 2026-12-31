# Onde ficam os seus dados, e como

[English below](#where-your-data-is-and-how)

Este documento diz o que o Box Box grava, como guarda, por onde um segredo poderia sair e o que foi feito em cada lugar. Diz também o que **não** está protegido.

## Em resumo

- Chaves, senhas de serviços, conversas, passos do agente, memórias, rotinas, e-mail, casa, câmeras e contas ficam cifrados pelo Windows (DPAPI), para a sua conta deste computador.
- Isso protege de quem leva o disco, de uma cópia da pasta e de outra conta do Windows. **Não protege de um programa malicioso rodando na sua própria conta**: ele pode pedir ao Windows para abrir, como o Box Box faz.
- Chave, senha e código escritos no meio de um texto são cobertos antes de ir para o disco. Para uma IA da internet, vai um nome no lugar do valor. Nenhum filtro acerta sempre.
- Se o Windows for reinstalado, ou o disco for para outro computador, o que está cifrado não abre mais. Antes disso, exporte os seus dados.

## O que é gravado

| O quê | Arquivos | Como fica |
| --- | --- | --- |
| Chaves de IA e senhas de serviços | `chave*.dat`, `conexoes.dat`, `canais.dat`, `spotify.dat`, `steam-entrada.dat` | Cifrado |
| Visitas, agentes, pedidos e dúvidas em espera, fila | `visitas.dat`, `agentes*.dat`, `pedidos.dat`, `duvidas.dat`, `fila.dat`, `conversa-modelos.dat` | Cifrado |
| A sua voz | `minha-voz.dat` | Cifrado |
| Conversa, memórias, notas, agenda, gastos | `conversa.json`, `conversas-antigas.txt` | Cifrado |
| Passos do agente e pedido em andamento | `passos.json`, `passos-agora.json`, `passos-no-meio.json`, `saiu-no-meio.txt` | Cifrado |
| Rotinas, avisos, buscas, desenhos, arquivos mexidos, avaliações, jogadas | `rotinas.json`, `avisos.json`, `buscas.json`, `desenhos.json`, `desenho-antes.json`, `arquivos.json`, `avaliacoes.json`, `jogadas.json`, `mesa.json` | Cifrado |
| A volta da capa de privacidade: o que houve enquanto você estava fora | `capa-volta.json` | Cifrado |
| Senha da capa e a planta da casa | `capa.dat`, `planta.jpg` | Cifrado |
| E-mail, casa, rede, câmeras, TVs | `email.json`, `casa.json`, `rede.json`, `portas.json`, `cenas.json`, `cameras.json`, `ocorrencias.json`, `tvs.json` | Cifrado |
| Contas e amigos de lojas, e a que horas o número de cada amigo aparece (sem o nome) | `amigos.json`, `amigos-horas.json`, `desejos*.json`, `epic-contas.json`, `steam-*.json` | Cifrado |
| Cópias desses arquivos | `.copia`, `.invalido`, `.entre-versoes`, `versao-*`, `copias/antes-de-importar.zip` | Cifrado |
| Ajustes do programa | `boxbox.json`, `ia.json` | Texto comum |
| Medidas e jogos | `partidas.json`, `jogos.json`, `falhas.json`, `consumo.json`, `uso.json`, `provas.json`, `pulso.txt` (tempo de resposta da rede), `descanso-medido.json`, `historico/` e outros de desempenho | Texto comum |
| Registros de erro e comandos | `erro-da-janela.txt`, `erro-do-agente.txt`, `leitura-repetida.txt`, `rastro.txt`, `comandos.txt` | Texto comum, com os segredos cobertos nos que levam texto |
| Fotos e vídeos das câmeras | `ocorrencias/` | Cifrado, também enquanto grava. Abre dentro do programa, e "Salvar uma cópia" faz um arquivo comum onde você escolher |

**Por que alguns ficam em texto comum.** Temperaturas, quadros, consumo e quedas não falam da pessoa, e poder abri-los ajuda a entender um defeito. `boxbox.json` tem só ajustes e é lido antes de tudo, também pela parte com permissão. `ia.json` diz qual IA foi escolhida e não tem a chave. A lista de jogos mostra o que está instalado, o que qualquer programa já vê.

**Quem lê.** O Box Box e, no Windows, a versão em Rust em `nucleo/`: cada um abre o que o outro cifrou. Os roteiros em `tools/provas` leem com a mesma conta.

**No Linux e no Mac** só existe a versão em Rust, e o Windows não está lá para cifrar. Ela cifra os mesmos arquivos (ChaCha20-Poly1305) com uma chave criada na hora e guardada só no cofre do sistema: o Secret Service (GNOME Keyring, KWallet) ou as Chaves do Mac. Sem um cofre aberto, os arquivos ficam em texto comum, só para a sua conta, e ela avisa toda vez. Se o cofre fechar depois, o que está cifrado não é lido nem trocado até ele abrir. Se a chave se perder, o que ela cifrou não abre mais.

## O formato

Um arquivo cifrado começa com a linha `BOXBOX-COFRE-1` e segue com o que o Windows devolveu. `conversas-antigas.txt`, que só cresce, tem um pedaço cifrado em cada linha.

Se o Windows não conseguir cifrar, nada é gravado em texto comum: a gravação falha e o arquivo de antes fica.

### A passagem do formato antigo

1. Lê o antigo e grava o novo ao lado.
2. Lê o novo do disco, abre e compara.
3. Troca os dois em um passo só.
4. Abre de novo, já com o nome certo. Só então escreve zeros sobre o antigo e o apaga.

Uma queda em qualquer ponto deixa pelo menos um dos dois inteiro, e a próxima abertura continua dali.

**Em SSD, apagar não garante sumir.** O próprio disco escolhe onde escreve, e o texto antigo pode ficar em uma parte livre dele por um tempo. O BitLocker, ou a criptografia do dispositivo, é o que resolve isso.

**Se você voltar para uma versão anterior**, ela não conhece o formato, guarda o arquivo cifrado ao lado e começa outro. Enquanto ela estiver em uso, a conversa parece vazia. Quando a versão nova volta, junta as duas partes. O que não se junta fica guardado em `.entre-versoes`.

## Por onde um segredo poderia sair

| Caminho | O que foi feito |
| --- | --- |
| Conversa e passos | Chave, senha e código são cobertos antes de gravar. O que você pede para lembrar em uma nota fica como você disse, dentro do arquivo cifrado |
| Registro de erro | O leitor de JSON põe o arquivo inteiro na mensagem de erro. Agora só o tipo e o lugar do erro são gravados |
| Terminal | `comandos.txt` guarda o comando sem as chaves |
| Linha de comando e ambiente | O motor de IA recebe a sua chave, criada na hora, por variável de ambiente só dele. Programas abertos pelo agente não herdam variáveis com nome de chave |
| Área de transferência | O que leva chave ou código é copiado com o pedido de não ir para o histórico (Win+V) nem para a nuvem. Outro programa aberto ainda pode ler enquanto está lá |
| IA da internet | Vai `[segredo-1]` no lugar do valor; na volta, o valor entra de novo aqui. Um modelo deste computador lê tudo |
| Voz do Gemini | **O texto falado vai como é.** Se a resposta disser um código, ele vai |
| Imagem da tela para a IA | **O que aparece na imagem não é coberto.** Campos de senha, bancos e telas de login não são lidos |
| Painel do celular | Só com aparelho pareado. O celular pede e este computador chama a IA: a chave nunca vai para o celular |
| Outros programas (visita) | Chave própria, só em 127.0.0.1, e o texto passa pelo filtro mais severo |
| Extensões (MCP) | Cada uma recebe só o que foi escrito na configuração dela |
| Exportação | Sai em texto comum, para abrir em outro computador, com os segredos cobertos, também nas notas. As chaves não vão. **Guarde bem esse arquivo** |
| Signal | A chave da ligação fica na pasta do signal-cli, sem cifra. Ela é daquele programa |

## Portas neste computador

| Porta | Quem entra |
| --- | --- |
| Painel (`127.0.0.1`) | Aparelho pareado. Confere o nome do endereço, recusa pedido que veio de outra página, até para leitura, e o código vale 15 minutos |
| Outros programas (`127.0.0.1`) | Chave própria, comparada em tempo constante. Recusa qualquer página e qualquer outro nome |
| Motor de IA e voz (`127.0.0.1`) | Chave criada a cada vez que abre |
| Vídeo para a TV (rede de casa) | Só o endereço daquela TV, por um caminho sorteado, enquanto toca |
| Celular direto (UDP) | Só o aparelho pareado, com cifra de ponta a ponta |

**Se você já tinha ligado "Responder com IA pelo celular".** Até a versão 5.0.2, essa opção copiava a chave do Gemini para os aparelhos conectados. Na próxima vez que cada aparelho abrir o painel e falar com o computador, a cópia de lá é apagada. Um aparelho perdido, vendido ou que não abriu mais o painel pode ainda ter a chave: desconecte-o em Ajustes, Conexões, apague a chave antiga no Google AI Studio e crie outra. Apagar é o que o navegador permite: ele pode demorar a reaproveitar o espaço no disco do celular, então, na dúvida, troque a chave.

Nenhum endereço que venha em um link é usado sem um toque seu: o convite do celular só preenche a tela, e quem entra é você.

## Extensões

O sim que você dá vale para o que foi mostrado. O Box Box guarda a impressão digital do comando, dos arquivos que ele abre, do que vai junto e das ferramentas. Se algo mudar, ela não é usada até um novo sim, e a permissão de não perguntar cai.

Dois limites: o que `npx` ou `uvx` baixam a cada vez não entra na impressão, só a lista de ferramentas; e uma extensão que roda neste computador roda **na sua conta**, então pode fazer o que qualquer programa seu faz, inclusive pedir ao Windows para abrir os arquivos cifrados. Ligue só o que for de quem você confia.

## O que aprendemos com o OpenClaw

- [CVE-2026-25253](https://nvd.nist.gov/vuln/detail/CVE-2026-25253): a página de controle aceitava um endereço vindo do link e mandava a chave para ele, sem perguntar. Funcionava [mesmo com o programa preso a 127.0.0.1](https://github.com/advisories/GHSA-g8p2-7wf7-98mq), porque quem saía era o navegador. A [SonicWall](https://www.sonicwall.com/blog/openclaw-auth-token-theft-leading-to-rce-cve-2026-25253) descreve o ataque e a correção.
- A [Snyk](https://snyk.io/blog/openclaw-skills-credential-leaks-research/) examinou 3.984 extensões e achou 283 (7,1%) que expunham credenciais: passando pela IA, pelo histórico da conversa ou por memória em texto comum.

## O que a cópia com senha vai resolver

O que o Windows cifra não abre em outro computador nem depois de reinstalar o Windows. Uma troca da senha do Windows feita à força, por um administrador, também pode impedir a abertura. Fazer, conferir, abrir e trocar por uma cópia fechada com uma senha sua já funciona no código (PBKDF2 com SHA-256, 600 mil voltas, e AES-256 com HMAC): ela leva as chaves, a conversa, a casa, as contas e as medidas, e não leva as fotos e os vídeos das câmeras. Ainda não há tela para usá-la. Quem esquecer essa senha perde a cópia.

---

# Where your data is, and how

This document says what Box Box writes, how it is kept, where a secret could get out and what was done about each place. It also says what is **not** protected.

## In short

- Keys, service passwords, conversations, the agent's steps, memories, routines, email, home, cameras and accounts are encrypted by Windows (DPAPI), for your account on this computer.
- That protects against someone who takes the disk, a copy of the folder and another Windows account. **It does not protect against a malicious program running in your own account**: it can ask Windows to open them, as Box Box does.
- A key, password or code written in the middle of a text is covered before it reaches the disk. An AI on the internet gets a name in place of the value. No filter is always right.
- If Windows is reinstalled, or the disk goes to another computer, what is encrypted no longer opens. Export your data first.

## What is written

| What | Files | How it is kept |
| --- | --- | --- |
| AI keys and service passwords | `chave*.dat`, `conexoes.dat`, `canais.dat`, `spotify.dat`, `steam-entrada.dat` | Encrypted |
| Visits, agents, waiting requests and questions, queue | `visitas.dat`, `agentes*.dat`, `pedidos.dat`, `duvidas.dat`, `fila.dat`, `conversa-modelos.dat` | Encrypted |
| Your voice | `minha-voz.dat` | Encrypted |
| Conversation, memories, notes, calendar, spending | `conversa.json`, `conversas-antigas.txt` | Encrypted |
| The agent's steps and the request in progress | `passos.json`, `passos-agora.json`, `passos-no-meio.json`, `saiu-no-meio.txt` | Encrypted |
| Routines, alerts, searches, drawings, touched files, ratings, plays | `rotinas.json`, `avisos.json`, `buscas.json`, `desenhos.json`, `desenho-antes.json`, `arquivos.json`, `avaliacoes.json`, `jogadas.json`, `mesa.json` | Encrypted |
| The return from the privacy cover: what happened while you were away | `capa-volta.json` | Encrypted |
| The cover PIN and the floor plan of the home | `capa.dat`, `planta.jpg` | Encrypted |
| Email, home, network, cameras, TVs | `email.json`, `casa.json`, `rede.json`, `portas.json`, `cenas.json`, `cameras.json`, `ocorrencias.json`, `tvs.json` | Encrypted |
| Store accounts and friends, and at what time the number of each friend shows up (without the name) | `amigos.json`, `amigos-horas.json`, `desejos*.json`, `epic-contas.json`, `steam-*.json` | Encrypted |
| Copies of those files | `.copia`, `.invalido`, `.entre-versoes`, `versao-*`, `copias/antes-de-importar.zip` | Encrypted |
| Program settings | `boxbox.json`, `ia.json` | Plain text |
| Measurements and games | `partidas.json`, `jogos.json`, `falhas.json`, `consumo.json`, `uso.json`, `provas.json`, `pulso.txt` (network response time), `descanso-medido.json`, `historico/` and other performance files | Plain text |
| Error logs and commands | `erro-da-janela.txt`, `erro-do-agente.txt`, `leitura-repetida.txt`, `rastro.txt`, `comandos.txt` | Plain text, with secrets covered in the ones that carry text |
| Camera photos and videos | `ocorrencias/` | Encrypted, also while recording. They open inside the program, and "Save a copy" makes an ordinary file where you choose |

**Why some stay in plain text.** Temperatures, frames, power use and crashes say nothing about the person, and being able to open them helps to understand a defect. `boxbox.json` has only settings and is read before anything else, also by the part with permission. `ia.json` says which AI was chosen and does not hold the key. The list of games shows what is installed, which any program can already see.

**Who reads them.** Box Box and, on Windows, the Rust version in `nucleo/`: each one opens what the other encrypted. The scripts in `tools/provas` read them with the same account.

**On Linux and Mac** there is only the Rust version, and Windows is not there to encrypt. It encrypts the same files (ChaCha20-Poly1305) with a key made on the spot and kept only in the keyring of the system: the Secret Service (GNOME Keyring, KWallet) or the Mac Keychain. Without an open keyring the files stay in plain text, only for your account, and it says so every time. If the keyring closes later, what is encrypted is neither read nor replaced until it opens. If the key is lost, what it encrypted does not open any more.

## The format

An encrypted file starts with the line `BOXBOX-COFRE-1`, followed by what Windows returned. `conversas-antigas.txt`, which only grows, has one encrypted piece on each line.

If Windows cannot encrypt, nothing is written in plain text: the write fails and the previous file stays.

### Moving from the old format

1. Reads the old file and writes the new one beside it.
2. Reads the new one back from the disk, opens it and compares.
3. Swaps the two in a single step.
4. Opens it again under its real name. Only then writes zeros over the old one and deletes it.

A crash at any point leaves at least one of the two whole, and the next start continues from there.

**On an SSD, deleting does not guarantee it is gone.** The disk itself chooses where it writes, and the old text may stay in a free part of it for a while. BitLocker, or device encryption, is what solves that.

**If you go back to an earlier version**, it does not know the format, keeps the encrypted file beside it and starts another one. While it is in use, the conversation looks empty. When the new version returns, it joins the two parts. What cannot be joined is kept in `.entre-versoes`.

## Where a secret could get out

| Path | What was done |
| --- | --- |
| Conversation and steps | Keys, passwords and codes are covered before writing. What you ask to be remembered in a note stays as you said it, inside the encrypted file |
| Error log | The JSON reader puts the whole file in its error message. Now only the kind and place of the error are written |
| Terminal | `comandos.txt` keeps the command without the keys |
| Command line and environment | The AI engine gets its key, made on the spot, through an environment variable of its own. Programs opened by the agent do not inherit variables named like keys |
| Clipboard | What carries a key or a code is copied asking not to go to the history (Win+V) nor to the cloud. Another open program can still read it while it is there |
| AI on the internet | `[segredo-1]` goes in place of the value; on the way back, the value is put in again here. A model on this computer reads everything |
| Gemini voice | **The spoken text goes as it is.** If the answer says a code, it goes |
| Screen image for the AI | **What appears in the image is not covered.** Password fields, banks and login screens are not read |
| Phone panel | Only a paired device. The phone asks and this computer calls the AI: the key never goes to the phone |
| Other programs (visit) | A key of its own, only on 127.0.0.1, and the text goes through the strictest filter |
| Extensions (MCP) | Each one gets only what was written in its own settings |
| Export | Goes out in plain text, so that it opens on another computer, with secrets covered, in notes too. Keys do not go. **Keep that file safe** |
| Signal | The link key stays in the signal-cli folder, not encrypted. It belongs to that program |

## Ports on this computer

| Port | Who gets in |
| --- | --- |
| Panel (`127.0.0.1`) | A paired device. It checks the name of the address, refuses a request that came from another page, even to read, and the code lasts 15 minutes |
| Other programs (`127.0.0.1`) | A key of its own, compared in constant time. It refuses any page and any other name |
| AI and voice engine (`127.0.0.1`) | A key made each time it opens |
| Video for the TV (home network) | Only the address of that TV, through a random path, while it plays |
| Phone, direct (UDP) | Only the paired device, encrypted end to end |

**If you had turned on "Answer with AI from the phone".** Up to version 5.0.2, that option copied the Gemini key to the connected devices. The next time each device opens the panel and talks to the computer, the copy there is erased. A device that was lost, sold or never opened the panel again may still have the key: disconnect it in Settings, Connections, delete the old key in Google AI Studio and create another. Erasing is what the browser allows: it may take a while to reuse the space on the phone's storage, so, when in doubt, change the key.

No address that comes in a link is used without a tap of yours: the phone invitation only fills the screen, and you are the one who enters.

## Extensions

Your yes is for what was shown. Box Box keeps a fingerprint of the command, the files it opens, what goes along with it and the tools. If anything changes, it is not used until a new yes, and the permission not to ask is dropped.

Two limits: what `npx` or `uvx` download each time is not in the fingerprint, only the list of tools; and an extension that runs on this computer runs **in your account**, so it can do whatever any program of yours can, including asking Windows to open the encrypted files. Connect only what comes from someone you trust.

## What we learned from OpenClaw

- [CVE-2026-25253](https://nvd.nist.gov/vuln/detail/CVE-2026-25253): the control page accepted an address from the link and sent the key to it without asking. It worked [even with the program bound to 127.0.0.1](https://github.com/advisories/GHSA-g8p2-7wf7-98mq), because the browser made the outgoing connection. [SonicWall](https://www.sonicwall.com/blog/openclaw-auth-token-theft-leading-to-rce-cve-2026-25253) describes the attack and the fix.
- [Snyk](https://snyk.io/blog/openclaw-skills-credential-leaks-research/) examined 3,984 extensions and found 283 (7.1%) that exposed credentials: through the AI, the chat history or memory in plain text.

## What the copy with a password will solve

What Windows encrypts does not open on another computer, nor after Windows is reinstalled. A Windows password reset forced by an administrator can also keep it from opening. Making, checking, opening and restoring a copy closed with a password of yours already works in the code (PBKDF2 with SHA-256, 600 thousand rounds, and AES-256 with HMAC): it takes the keys, the conversation, the home, the accounts and the measurements, and not the camera photos and videos. There is no screen for it yet. Whoever forgets that password loses the copy.
