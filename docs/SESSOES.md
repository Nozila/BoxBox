# Sessões de IA no celular

O que cada ferramenta permite, segundo o próprio fabricante, e o que o Box Box usa.

| | Onde fica a conversa | O que o fabricante diz | O caminho oficial |
|---|---|---|---|
| Claude Code | `~/.claude/projects/`, um arquivo por sessão | O lugar é documentado; o formato das linhas é interno e [pode mudar a cada versão](https://code.claude.com/docs/en/sessions) | `claude -p --resume`, ganchos e o Agent SDK |
| Codex | `~/.codex/sessions/` | O lugar e o formato não foram achados na documentação | O [App Server](https://developers.openai.com/codex/app-server) lista e lê conversas, com `thread/list` e `thread/read` |
| Antigravity | `~/.gemini/antigravity/brain/` e o par do terminal | O lugar do `transcript.jsonl` [é documentado para os ganchos](https://antigravity.google/docs/hooks) | Ganchos. Não foi achado um comando que leia conversas |

O Box Box lê só o fim desses arquivos, só com a aba aberta e só depois que você liga. O que não reconhece fica de fora, sem adivinhar. Para responder a uma conversa do Claude, usa o caminho oficial. Nunca abre arquivos de conta ou de chave.

**O próximo passo possível** é trocar a leitura do Codex pelo App Server, que não quebra quando o formato muda. Ele exige abrir um processo do Codex enquanto a aba está em uso.

## Conversas abertas pelo Box Box

Em Ajustes, Conexões, dá para escolher um agente já instalado que fale o [Agent Client Protocol](https://agentclientprotocol.com/protocol/v1/overview), versão 1, e conversar com ele em uma pasta. Essas conversas aparecem na mesma lista do celular, uma vez só, e lá também dá para responder às perguntas.

- Quais ligam hoje, pelo comando que o próprio projeto publica na [página](https://agentclientprotocol.com/get-started/agents) ou no [registro](https://cdn.agentclientprotocol.com/registry/v1/latest/registry.json) do protocolo: Gemini CLI, GitHub Copilot, OpenCode, Goose, Kimi, Mistral Vibe, Junie, Kiro, Augment, Grok, Hermes, OpenHands, Qwen Code, Cline, Cursor, Kilo, Qoder, CodeBuddy, Pi, OpenClaw, Devin e Amp. Outro que fale o protocolo entra pelo comando dele. Nos testes, quem responde é um agente imitado; com cada programa de verdade, falta conferir.
- Claude Code e Codex não falam o protocolo sozinhos: precisam do [claude-agent-acp](https://github.com/agentclientprotocol/claude-agent-acp) e do [codex-acp](https://github.com/agentclientprotocol/codex-acp). Se só o programa está instalado, o Box Box diz qual peça falta, sem instalar.
- O Box Box não oferece ao agente arquivos nem terminal. O que ele faz, faz por conta própria, e pergunta quando as regras dele mandam.
- A pergunta mostra o comando e os lugares como vieram, além das palavras do agente. O que não cabe inteiro só pode ser recusado.
- Permitir pelo celular exige a mesma licença de mexer na tela. Se uma parte foi escondida por parecer segredo, só dá para permitir no computador.
- Formulário que pede senha ou chave é recusado.
- As conversas terminam quando o Box Box fecha. As 30 últimas ficam em "Conversas anteriores", só com o número, o nome e a pasta: o que foi dito fica com o agente.
- Reabrir usa [`session/load`](https://agentclientprotocol.com/protocol/v1/session-setup), só quando o agente diz que sabe (`loadSession`). Se ele só anuncia [`session/resume`](https://agentclientprotocol.com/protocol/v1/session-setup), a conversa continua, mas as mensagens antigas não aparecem aqui. Quando não sabe nenhum dos dois, o Box Box avisa e não tenta outra coisa.
- As conversas que o agente guarda, mesmo as que não começaram aqui, aparecem em "Conversas guardadas no agente" quando você pede. O Box Box abre o agente, usa [`session/list`](https://agentclientprotocol.com/protocol/v1/session-list) só se ele anunciar (`sessionCapabilities.list`), e fecha. São até 200, em até 10 páginas. Só abre daqui uma que ele acabou de contar, e nunca em pasta do Windows ou no disco inteiro.
- Imagens e arquivos vão dentro do pedido, só os que você escolheu e só quando o agente diz que aceita (`image` e `embeddedContext`). São até 8 anexos e 10 MB no total. Se ele não aceita, nada é mandado, nem o texto.

## Outros programas perguntando ao Box Box

O Box Box também é um servidor [MCP](https://modelcontextprotocol.io/specification), por HTTP, só em 127.0.0.1 e com chave. Aceita as versões 2025-06-18, 2025-11-25 e 2026-07-28.

Para o programa que só abre um comando, `BoxBox.exe --mcp` leva cada linha (stdio) a esse mesmo endereço. A chave vem na variável `BOXBOX_CHAVE`, dada por quem abre: sem ela, nada passa. Ele não abre o Box Box e fecha poucos segundos depois que o Box Box fecha.

| Ferramenta | O que faz |
|---|---|
| `medidas` | Temperatura, uso, energia e memória de agora |
| `jogos` | Nome, horas e a última vez |
| `quedas` | Telas azuis, quedas do driver e jogos que fecharam |
| `lembretes` | O que está marcado |
| `criar_lembrete` | Deixa um pedido na conversa. Só é marcado se a pessoa disser "pode fazer" |
