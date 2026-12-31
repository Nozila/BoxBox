<p align="center"><img src="marca/logo-pneu-vivo.svg" width="132" alt="Box Box logo: a tire with yellow bands on its sides and two boxes with pupils for eyes"></p>

<h1 align="center">Box Box</h1>

<p align="center"><b>Your PC's race engineer.</b><br>
An agent for Windows that uses programs for you, looks after the computer and explains what's holding each game back.<br>
Free and open source, in English and Portuguese.</p>

<p align="center"><a href="README.md">Português</a> · <b>English</b></p>

![Live screen: 187 FPS, the time of each frame and what is limiting the game](docs/telas/en/jogo.png)

![The Games menu open, with the pages of that area](docs/telas/en/menu.png)

<p align="center"><sub>The screens are from the real program, with sample data. What shows up on yours depends on the computer.</sub></p>

> **Test version.** The game and computer parts were used for real on a single model, the Gigabyte G5 MF. What hasn't been checked yet is listed in [Status](#status).

## What it does

Press **Ctrl + Shift + Space**, or say "Box Box", and ask.

![Conversation: the person sends a photo of a receipt and gets the spreadsheet back](docs/telas/en/conversa.png)

- **Uses programs for you.** It opens, searches, clicks and types with its own cursor, so yours stays free. Move the mouse and a Stop button appears. When it gets stuck it looks at the windows, explores and tries another way.
- **Compares by doing the math.** "Which is the biggest file on this list?" When the screen shows the number of each item, the program itself compares them, not the AI. If the number only shows inside each item, it opens them one by one, goes back and compares.
- **Checks what it did.** When it turns something on or off, it looks at how it was before and how it is now. A button still waiting to be clicked doesn't count as proof. When it can't confirm something on the screen, it says so.
- **Draws in Paint**, with color and shading, layer by layer, and then changes only what you ask for: "blue roof", "bigger house". The result depends a lot on the AI you choose.
- **Plays music by name**, on Spotify or another player.
- **Researches and answers.** It reads the sites one by one and brings the list back to the conversation, with a link to each item. A question gets one answer with its sources, or a plain "no page says it clearly".
- **Reads what you send.** PDF, Word, Excel, photos and text. It also creates documents, presentations and narrated videos, and adds rows or changes values in a spreadsheet you already have, with undo.
- **Keeps the thread.** The shortcut and the window are the same conversation. When the subject changes, it starts a new one and names it.
- **Looks for the cause.** "Why is my GPU so busy?" It measures which programs are using the graphics card or the processor and names them, even when the graphics card peak has just passed.
- **Watches the screen when you ask**, and tells you when what you're waiting for happens.
- **Dictates into any program**, with the sound kept on your computer.
- **Understands while you speak.** With no game open, an installed program starts opening before the end of the sentence. If its name is misheard, Box Box compares the sound with the programs you have and corrects it.
- **Talks like a conversation.** Speak over it and it goes quiet. "Open Word, no, Excel" opens Excel. If you pause and continue, it joins the two parts.
- **Speaks with natural voices on your PC**, or with your own, which you record by reading a short sentence. The recording stays encrypted on the computer. Files and other people's voices are not accepted.
- **Dubs videos** of up to 10 minutes into the language you use Box Box in. The video stays on the computer; the text of what was said goes to the AI you chose.
- **Reads and answers your email, if you turn it on.** It never marks or deletes anything, and an email only goes out after you see who gets it, the subject and the whole text, and say yes.
- **Smart home** through your Home Assistant, or directly with lamps and plugs from some brands. Locks, alarms and gates are left out.
- **Network and cameras.** Shows who is on your Wi-Fi and which router ports are open, opens your home's cameras and tells you when something moves. It controls the volume and pause of TVs and speakers. It only scans the network when you ask, and the pictures stay on your computer unless you turn on sending them. It can open a router port for a device in your home, with a closing time, and send a video or a photo to the TV, always after your OK.
- **Speaks first when something is off.** Outside games, it calls you about a crash, a match worse than the others, a task that failed, a disk filling up, a battery running out or an appointment coming up. It stays quiet during games, full screen, calls and meetings, except for anything urgent. If you ignore or refuse one kind of notice, it calls you less about it. Only the AI on your own computer takes part, and nothing goes to the internet because of it. You can turn it off.
- **Uses other people's tools** that follow the [MCP](https://modelcontextprotocol.io) standard, showing the exact data before each use. Those that only look things up can be allowed permanently. Those that send, delete, buy or ask for a password ask every time.
- **Has a face.** The tire with eyes changes with what's going on: thinking, reading, waiting for you, done, failed. Rest the pointer on it to see why.
- **Picks up where it left off.** If the computer shuts off in the middle of a task, it continues, or asks first when something already had your OK.
- **Coding agents.** Talk from here with an agent you already installed that speaks the [ACP protocol](https://agentclientprotocol.com). When it asks permission, the question shows up in Box Box and only you answer. It works with your Windows permissions, and some agents do certain things without asking. Not tested with a real one yet.
- **Other programs can ask Box Box.** A program on this computer can read measurements, games, crashes and reminders, but only what you allow, one by one. It's off by default.
- **Works toward goals and on a schedule.** "Compare three monitors under $300 and pick one." "Every day at 8 am tell me the weather."
- **Works without AI too.** Timers, sums, reminders, expenses and the state of the computer are answered right away, offline. For open-ended questions, choose Google Gemini, OpenAI, OpenRouter, Groq, any compatible service, or a model on your own PC, which Box Box downloads and checks for you. If the graphics card reaches 85 °C, the AI on your PC rests for a few seconds between answers. A queue sets which AI answers first, which comes next and when to switch, and each answer says which one gave it.

![Benchmark: 185 FPS on average and the time of each frame](docs/telas/en/benchmark.png)

- **Says what's holding the game back**, with the numbers it measured. If there isn't enough data, it says what's missing.
- **Records a video of the game** with the recorder that comes with Windows, or with its own: instant replay, pause in the same file, separate tracks for the game, conversations and the microphone, H.264, HEVC or AV1, trimming and joining without losing quality, and a disk limit, all without going inside the game. Its own recorder is new and still needs testing in real games. Say "record the game" and "stop recording the game".

![Gallery: a video being trimmed, with its start and end chosen](docs/telas/en/galeria.png)

- **Steam: market, cards and achievements.** Sells items on the market by your rule, with a lowest price, a daily limit and the first batch approved by you; you still confirm on your phone. It collects cards and hours one game at a time and stops when you open a game. You sign in on Steam's own page, and Box Box doesn't see the password. It's off by default: the Steam agreement doesn't allow automation, and the warning says so first. Tested only with a simulated Steam.

![Steam Market: the selling rule, how many items it picks up and what they would bring in](docs/telas/en/mercado.png)

- **Benchmark, overlay, library, free games to claim** and graphics settings with a copy made before each change. The overlay preview replays your last measured match, second by second.
- **Looks after your games.** It shows what's downloading and which Steam friends are online, backs up your saves and restores them, and moves games to another disk, checking each file before deleting the old one.
- **Gives hardware advice and never applies it on its own.** Undervolt, overclock, memory or just cleaning: each piece of advice shows what was measured, the gain, the risk and how to undo it.

![Advice: what was measured, the gain, the risk and how to undo it](docs/telas/en/conselhos.png)

![Performance: the processor temperature on a gauge, with tiles to choose power and fans](docs/telas/en/desempenho.png)

![Your desk: the keyboard in 3D with the chosen light, and the effects](docs/telas/en/mesa.png)

![Downloads: what each store is downloading and what's left](docs/telas/en/downloads.png)

![Home network: what is wrong now, the response time and the Wi-Fi signal](docs/telas/en/rede.png)

![Cameras: your home's cameras side by side](docs/telas/en/cameras.png)

- **Profiles and keys.** Power, fans, graphics card, overlay and light together, with a shortcut for each profile, plus brightness, refresh rate, volume and keys that run your requests.
- **Quick menu.** Right-click the icon near the clock to change power, fans and overlay. Each option says in one line what it does.
- **Your desk.** Mouse, keyboard and microphone in one tab: buttons, macros, sensitivity and profiles per program on Logitech mice, the keyboard light and the controls of the Blue Yeti X.
- **Drivers with a reason.** It reads NVIDIA's release notes, checks them against your games and crashes, and says whether switching is worth it. You're the one who installs it.
- **Card tuning with proof.** It compares your matches at original and with the settings side by side: FPS, heat, energy and clock. It only draws a conclusion with 3 matches on each side.
- **AMD and Intel cards.** Settings through each maker's driver, within the limits it reports. Not tested on a real card yet.
- **What opens with Windows.** The whole list, in Diagnostics, to turn on and off right there.
- **Processor test.** One minute of full load, with no game open, to see how much clock the cooling can hold.
- **Comes along on your phone.** Conversations, tasks, performance, library, crashes, controls, your day and spending, plus a stand mode with big numbers and quick buttons for while you play, with hands-free voice and search in conversations and memories. It connects through an end-to-end encrypted network of your own or Tailscale.
- **Your computer screen on the phone.** Live picture, touch, keyboard, sound and a mode for playing. It's off by default, and the computer asks before showing anything.
- **WhatsApp (experimental), Telegram, Discord, Slack, Teams, Matrix, Mattermost and Zulip** take requests and send alerts. Signal too, through a free program you install.
- **Text messages through your phone.** Reads and sends over Bluetooth, with no app and no account. Before sending, it shows who the message goes to and the text.

## What it doesn't do on its own

It asks before sending, publishing, deleting or installing. It refuses passwords, documents, cards, banks, sign-in screens, password managers and antivirus programs. Terminal, purchases and in-game actions only work after you turn them on. It never changes clocks or voltage on its own, never installs drivers and never goes inside the game's process. The microphone is off by default.

## Privacy

No account, no ads, no data collection. What it measures and what you write stay on your computer. When you use an AI on the internet, your question and whatever is needed to answer it are sent there. With a model on your own PC, nothing leaves it. Every case is described in [PRIVACY.md](PRIVACY.md), in Portuguese.

Your files are encrypted on the disk, and only your Windows account opens them: conversations, memories, tasks, expenses and keys. Camera pictures and videos are not included yet. A password or code said in a conversation is recognized and not written down.

In Settings you can save a copy of everything in one file: conversations, memories, tasks, matches and settings. Keys, passwords and the graphics card tuning are left out. The file isn't encrypted, so keep it somewhere only you can reach.

## Install

1. Download `BoxBox.exe` from the [releases page](../../releases).
2. Open it. The installer follows your Windows language and lets you change it. It asks which parts you want, doesn't need an administrator and doesn't download anything.

Once installed, it looks for a new version once a day, checks the file's fingerprint and goes back if the new one doesn't open. In Settings, About, you can choose to only be notified, or turn it off.

It's a test version without a digital signature, so Windows may say it doesn't recognize the program. Don't turn your protection off: [check that the file is ours](SECURITY.md#conferir-um-arquivo-baixado) first. It needs 64-bit Windows 10 or 11.

To change the language later: Settings, General, Language.

**Linux and macOS** have a [light version](leve) with conversation, reminders, lists, notes, readings and a smaller agent that opens programs, tidies files and uses windows with your OK: `python3 leve/boxbox.py`. No overlay or tuning.

**A full Box Box on all three systems is being written in Rust.** You can already try it in the terminal on Windows, Linux and Apple silicon Macs: conversation with memory, reminders on time, requests on the window in front (it asks before what matters) and drawing into a picture. It has no window, voice, overlay or tuning yet, and it was only tested on GitHub's computers. It is not in the releases: build the [nucleo](nucleo) folder with Rust and see [its guide](nucleo/pacote/LEIA-ME.txt) for the commands.

## Status

Still to be checked in real use: the agent on everyday screens (on a real screen, only a few requests were checked: the calculator, Windows Settings and two web searches; on sample screens, on five lists of 20 requests it had never seen, measured on December 29, 2026, it completed with Gemini 85 of 100, 3 of them left unanswered by the service, and claimed that something was done when it wasn't on 2; with Mage-VL Cowork 4B, which runs on your own computer, on five unseen lists from December 30, it completed 14, 8, 7, 13 and 15 of 20, and on 23 of the 100 requests it answered wrong or claimed to be done when it wasn't; the measured versions are slightly older than the published one), the home network, cameras, TVs and lamps with real devices, moving games to another disk, SteamCMD downloads and restoring saves with real games, texts with a real phone and Signal with an account, your recorded voice, dubbing and interrupting by voice, the before and after of card tuning, card-only profiles and color strength, recording video inside a game, email, smart home, dictation, voice recognition with people, profiles with shortcuts, the graphics card power limit, NVIDIA driver settings, the graphics files of every game, repeated actions inside a game, the terminal and purchases, AIs other than Gemini, every messaging service, the phone panel, live screen, voice, network and use with the PC off on a real phone, WhatsApp with a connected number, reading and tuning dedicated AMD and Intel cards, the light version in daily use on Linux and macOS, and the English version with people who speak English. If something reads wrong, please [open an issue](../../issues/new/choose).

## Support

Box Box is free and will stay free. If it helped you: <a href="https://buymeacoffee.com/vess"><b>☕ Buy me a coffee</b></a>

## License

[GPL-3.0](LICENSE). Third-party parts are in [TERCEIROS.md](TERCEIROS.md). The code is free; the name and the logo are reserved, as [MARCA.md](MARCA.md) explains. It changes power and clock limits and comes without warranty. It isn't affiliated with Gigabyte, Clevo, NVIDIA, Intel, AMD or any other brand mentioned.
