# Sessões de IA no celular

O que cada ferramenta permite, segundo o próprio fabricante, e o que o Box Box usa.

| | Onde fica a conversa | O que o fabricante diz | O caminho oficial |
|---|---|---|---|
| Claude Code | `~/.claude/projects/`, um arquivo por sessão | O lugar é documentado; o formato das linhas é interno e [pode mudar a cada versão](https://code.claude.com/docs/en/sessions) | `claude -p --resume`, ganchos e o Agent SDK |
| Codex | `~/.codex/sessions/` | O lugar e o formato não foram achados na documentação | O [App Server](https://developers.openai.com/codex/app-server) lista e lê conversas, com `thread/list` e `thread/read` |
| Antigravity | `~/.gemini/antigravity/brain/` e o par do terminal | O lugar do `transcript.jsonl` [é documentado para os ganchos](https://antigravity.google/docs/hooks) | Ganchos. Não foi achado um comando que leia conversas |

O Box Box lê só o fim desses arquivos, só com a aba aberta e só depois que você liga. O que não reconhece fica de fora, sem adivinhar. Para responder a uma conversa do Claude, usa o caminho oficial. Nunca abre arquivos de conta ou de chave.

**O próximo passo possível** é trocar a leitura do Codex pelo App Server, que não quebra quando o formato muda. Ele exige abrir um processo do Codex enquanto a aba está em uso.
