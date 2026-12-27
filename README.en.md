<p align="center"><img src="marca/logo-pneu-vivo.svg" width="132" alt="Box Box logo: a tire with yellow bands on its sides and two eyes"></p>

<h1 align="center">Box Box</h1>

<p align="center"><b>Your PC's race engineer.</b><br>
An agent for Windows that uses programs for you, looks after the computer and explains what holds back each game.<br>
Free and open source, in English and Portuguese.</p>

<p align="center"><a href="README.md">Português</a> · <b>English</b></p>

![Live screen: 187 FPS, the time of each frame and what is limiting the game](docs/telas/en/jogo.png)

<p align="center"><sub>The screens are from the real program, with sample data. What shows up on yours depends on the computer.</sub></p>

> **Test version.** The game and computer parts were used for real on a single model, the Gigabyte G5 MF. What has not been checked yet is listed in [Status](#status).

## What it does

Press **Ctrl + Shift + Space**, or say "Box Box", and ask.

![Conversation: the person sends a photo of a receipt and gets the spreadsheet back](docs/telas/en/conversa.png)

- **Uses programs for you.** It opens, searches, clicks and types with its own cursor, so yours stays free. Move the mouse and a Stop button appears. When it gets stuck it looks at the windows, explores and tries another way.
- **Researches and answers.** It reads the sites one by one and brings the list back to the conversation, with the address of each thing. A question comes back with one answer and its sources, or with a plain "no page says it clearly".
- **Reads what you send.** PDF, Word, Excel, photos and text. It also creates documents, presentations and narrated videos.
- **Keeps the thread.** The shortcut and the window are the same conversation. When the subject changes it opens another one and names it.
- **Looks for the reason.** "Why is my GPU so busy?" It measures which programs are using the graphics card or the processor and names them, even when the graphics card peak has just passed.
- **Watches the screen when you ask**, and tells you when what you want happens.
- **Dictates into any program**, with the sound kept on your computer.
- **Reads your email, if you turn it on**, and only reads: it never marks, deletes or sends.
- **Smart home** through your Home Assistant. Locks, alarms and gates are left out.
- **Works on goals and schedules.** "Compare three monitors under $300 and pick one." "Every day at 8 am tell me the weather."
- **Works without AI too.** Timers, sums, reminders, expenses and the state of the computer come at once, offline. For free questions, choose Google Gemini, OpenAI, OpenRouter, Groq, any compatible service, or a model on your own PC, which Box Box downloads and checks for you.

![Benchmark: 185 FPS on average and the time of each frame](docs/telas/en/benchmark.png)

- **Says what holds back the game**, with the numbers it measured. If there isn't enough data, it says what is missing.
- **Records a video of the game** with the recorder that comes with Windows: say "record the game" and "stop recording the game".
- **Benchmark, overlay, library, free games to claim** and graphics settings with a copy made before each change.
- **Gives hardware advice and never applies it alone.** Undervolt, overclock, memory or just cleaning: each piece of advice brings what was measured, the gain, the risk and how to undo it.

![Advice: what was measured, the gain, the risk and how to undo it](docs/telas/en/conselhos.png)

![Performance: the processor temperature on a gauge, with power and fans picked from tiles](docs/telas/en/desempenho.png)

- **Profiles and keys.** Power, fans, graphics card, overlay and light together, with a shortcut for each one, plus brightness, refresh rate, volume and keys that run your requests.
- **Comes along on your phone.** Conversation, performance, controls and your day, with hands-free voice, through an end-to-end encrypted network of your own or Tailscale.
- **WhatsApp (experimental), Telegram, Discord, Slack, Teams, Matrix, Mattermost and Zulip** take requests and send notices.

## What it does not do alone

It asks before sending, publishing, deleting or installing. It refuses passwords, documents, cards, banks, sign-in screens, password managers and antivirus programs. Terminal, purchases and in-game actions only work after you turn them on. It never changes clocks or voltage by itself, never installs drivers and never enters the game's process. The microphone starts off.

## Privacy

No account, no ads, no data collection. What it measures and what you write stay on your computer. When you use an AI on the internet, your question and what is needed to answer it go there. With a model on your own PC, nothing goes out. Every case is described in [PRIVACY.md](PRIVACY.md), in Portuguese.

## Install

1. Download `BoxBox.exe` from the [releases page](../../releases).
2. Open it. The installer follows the language of your Windows and lets you change it. It asks which parts you want, doesn't need an administrator and doesn't download anything.

It is a test version without a digital signature, so Windows may say it doesn't know the program. Don't turn your protection off: [check that the file is ours](SECURITY.md#conferir-um-arquivo-baixado) first. It needs 64-bit Windows 10 or 11.

To change the language later: Settings, General, Language.

**Linux and macOS** have a [light version](leve) with conversation, reminders, lists, notes and readings: `python3 leve/boxbox.py`. No agent, overlay or tuning.

## Status

Still to be checked in real use: the agent on everyday screens (on a real screen, only a few requests were checked: the calculator, Windows Settings and two web searches), recording video inside a game, email, smart home, dictation, profiles with shortcuts, AIs other than Gemini, every messaging service, the phone panel and voice on a real phone, WhatsApp with a connected number, dedicated AMD and Intel cards, and the English version with people who speak English. If something reads wrong, please [open an issue](../../issues/new/choose).

## Support

Box Box is free and will stay free. If it helped you: <a href="https://buymeacoffee.com/vess"><b>☕ Buy me a coffee</b></a>

## License

[GPL-3.0](LICENSE). Third-party parts are in [TERCEIROS.md](TERCEIROS.md). It changes power and clock limits and comes without warranty. It has no connection with Gigabyte, Clevo, NVIDIA, Intel, AMD or any other brand mentioned.
