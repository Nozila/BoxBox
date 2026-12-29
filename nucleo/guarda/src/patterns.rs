//! The words the rules look for, letter for letter the ones in `Guard` of src/Agent.cs. `nucleo/casos/padroes.txt` has them
//! too, and the tests of both languages compare with it: a word added on one side only makes the tests fail.

/// Only shows what was or will be paid. The whole name has to be this.
pub const PEEKS: &str = r"^(?:ver |mostrar |exibir |abrir |view |show |see )?(?:os |o |a |as |the )?(?:detalhes?|historico|resumo|informacoes|comprovantes?|recibos?|details?|history|summary|receipts?) (?:(?:do|da|de|dos|of|the) )*(?:pagamentos?|purchases?|orders?)$|^(?:payment|purchase|order) (?:details?|history|summary|receipts?)$";

/// Spends money.
pub const MONEY: &str = r"\b(?:comprar|compre|pagar|pague|pagamento|finalizar (?:compra|pedido|pagamento)|fechar (?:pedido|compra)|fazer (?:o )?pedido|concluir (?:compra|pedido)|confirmar (?:compra|pedido|pagamento|transferencia|pix)|transferir|enviar pix|fazer pix|investir|apostar|depositar|sacar|buy|pay|checkout|place (?:your )?order|purchase|transfer|trade|bet)\b";

/// Money that leaves without a purchase: never, even when purchases are allowed.
pub const CASH: &str = r"\b(?:transferir|transferencia|pix|investir|apostar|depositar|sacar|transfer|trade|bet)\b";

/// Part of a purchase.
pub const GOODS: &str = r"\b(?:comprar|compre|finalizar|fechar|fazer (?:o )?pedido|concluir|confirmar (?:compra|pedido)|pagar|pague|buy|pay|checkout|place (?:your )?order|purchase)\b";

/// The last step of a purchase.
pub const ENDING: &str = r"\b(?:finalizar|fechar|concluir|confirmar|pagar|pague|pay|fazer (?:o )?pedido|place (?:your )?order)\b";

/// Asked first.
pub const RISKY: &str = r"\b(?:enviar|envie|envia|send|publicar|publica|postar|publish|post|tweetar|twittar|responder a todos|reply all|excluir|exclui|apagar|deletar|delete|remover|remove|descartar|discard|esvaziar|empty|formatar|format|redefinir|restaurar|reset|desinstalar|uninstall|instalar|install|executar|run|permitir|allow|autorizar|authorize|conceder|grant|aceitar|aceito|accept|concordar|concordo|agree|assinar|subscribe|inscrever|cadastrar|criar conta|sign up|register|sair da conta|encerrar sessao|sign out|log ?out|bloquear|block|denunciar|report|compartilhar|share|ligar para|chamar|call|desligar|reiniciar|shut ?down|restart|salvar senha|confirmar|confirm|submit|unfollow|deixar de seguir|entrar com|continuar com|sign in with|continue with)\b";

/// Terminals, passwords and the security of Windows, by the title.
pub const VAULT: &str = r"\b(?:bitwarden|1password|keepass|keepassxc|lastpass|dashlane|nordpass|kaspersky|seguranca do windows|windows security|gerenciador de credenciais|credential manager|editor do registro|registry editor|regedit|prompt de comando|command prompt|powershell|windows terminal|terminal|gerenciamento do computador|computer management|politica de (?:seguranca|grupo)|group policy|controle de conta de usuario|user account control|autenticador|authenticator)\b";

/// Banks, payments, bets and sign-in pages, by the address.
pub const BANK: &str = r"(?:itau|bradesco|santander|nubank|caixa\.gov|bb\.com\.br|bancodobrasil|bancointer|inter\.co|c6bank|btgpactual|sicredi|sicoob|original\.com|safra\.com|neon\.com|agibank|pagbank|pagseguro|picpay|mercadopago|paypal|stripe|wise\.com|xpi\.com|rico\.com|clear\.com|avenue\.us|toroinvestimentos|binance|coinbase|kraken|bybit|mercadobitcoin|foxbit|metamask|bet365|betano|blaze|accounts\.google|login\.microsoftonline|appleid\.apple|gov\.br)";

/// The same, by the title.
pub const BANK_TITLE: &str = r"\b(?:itau|bradesco|santander|nubank|banco do brasil|banco inter|c6 bank|sicredi|sicoob|picpay|mercado pago|paypal|binance|coinbase|internet banking|bet365|betano|metamask)\b";

/// Programs and sites of conversation.
pub const TALKS: &str = r"\b(?:whatsapp|telegram|discord|teams|slack|messenger|instagram|gmail|outlook|signal|skype|mensagens|direct|chat|e-?mail|linkedin|facebook|twitter)\b";

/// Places where a message is written.
pub const TALK_BOX: &str = r"\b(?:mensagem|message|comentario|comment|resposta|responder|reply|assunto|corpo|status|publicacao|no que voce esta pensando|what's happening|escreva algo)\b";

/// Files that run.
pub const SCRIPT: &str = r"\.(?:exe|msi|bat|cmd|ps1|vbs|js|jse|wsf|scr|reg|lnk|com|hta|jar|dll|cpl|msc)\b";

/// What only the person types.
pub const PRIVATE: &str = r"\b(?:senha|password|passcode|pin|cvv|cvc|codigo de seguranca|numero do cartao|card number|cartao de credito|token|codigo de verificacao|verification code|cpf|rg|chave pix)\b";

/// Where a search in the store goes; what is looked for comes after it.
pub const SHOP: &str = "steam://openurl/https://store.steampowered.com/search/?term=";

/// Places inside programs. Only what is here is accepted.
pub const PLACES: &[&str] = &[
    "steam://open/friends",
    "steam://open/games",
    "steam://open/downloads",
    "steam://store",
    "steam://open/settings",
    "steam://openurl/https://store.steampowered.com/search/?filter=topsellers",
    "steam://openurl/https://store.steampowered.com/search/?specials=1&filter=topsellers",
    "steam://openurl/https://store.steampowered.com/search/?specials=1",
    "steam://openurl/https://store.steampowered.com/search/?filter=popularnew",
    "steam://openurl/https://store.steampowered.com/search/?filter=popularcomingsoon",
    "steam://openurl/https://store.steampowered.com/search/?maxprice=free&filter=topsellers",
    "spotify:collection",
    "spotify:collection:tracks",
    "discord://-/channels/@me",
];

/// Screens of the settings of Windows. Never privacy, sign-in, security, proxy or recovery.
pub const PANELS: &[&str] = &[
    "ms-settings:system",
    "ms-settings:bluetooth",
    "ms-settings:network-wifi",
    "ms-settings:network",
    "ms-settings:sound",
    "ms-settings:display",
    "ms-settings:powersleep",
    "ms-settings:storagesense",
    "ms-settings:appsfeatures",
    "ms-settings:notifications",
    "ms-settings:personalization-background",
    "ms-settings:themes",
    "ms-settings:mousetouchpad",
    "ms-settings:typing",
    "ms-settings:speech",
    "ms-settings:printers",
    "ms-settings:dateandtime",
    "ms-settings:windowsupdate",
    "ms-settings:about",
    "ms-settings:yourinfo",
    "ms-settings:startupapps",
    "ms-settings:gaming-gamebar",
    "ms-settings:nightlight",
    "ms-settings:quiethours",
    "ms-settings:network-airplanemode",
    "ms-settings:clipboard",
    "ms-settings:multitasking",
    "ms-settings:taskbar",
    "ms-settings:lockscreen",
    "ms-settings:regionlanguage",
    "ms-settings:defaultapps",
    "ms-settings:easeofaccess",
    "ms-settings:videoplayback",
    "ms-settings:pen",
    "ms-settings:easeofaccess-magnifier",
];

/// Other assistants, by the name of the program.
pub const MINDS: &str = "claude|chatgpt|codex|copilot|cursor|windsurf|antigravity|perplexity|grok|opencode|lm studio|jan|poe|gemini|deepseek|manus";

/// Other assistants, by the site, and the name the person would say.
pub const MIND_SITES: &[(&str, &str)] = &[
    ("claude.ai", "claude"),
    ("chatgpt.com", "chatgpt"),
    ("chat.openai.com", "chatgpt"),
    ("gemini.google.com", "gemini"),
    ("copilot.microsoft.com", "copilot"),
    ("perplexity.ai", "perplexity"),
    ("grok.com", "grok"),
    ("chat.deepseek.com", "deepseek"),
    ("poe.com", "poe"),
    ("manus.im", "manus"),
];
