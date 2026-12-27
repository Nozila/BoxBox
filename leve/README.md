# Box Box leve

Conversa, lembretes e leituras do computador em uma página, no Linux e no macOS. Precisa só do Python 3.8 ou mais novo.

```sh
python3 boxbox.py
```

A página abre no navegador, já liberada para você. O endereço que aparece no terminal funciona uma vez só.

**O que ele entende sozinho**, em português e em inglês:

- "me lembra de ligar para a Ana amanhã às 15h", "timer de 10 minutos", "todo dia às 8h, tomar o remédio"
- "põe leite e pão na lista", "anota que o cabo tem 2 metros"
- "qual a temperatura", "quanto de memória está em uso", "15% de 340"

**Com uma IA**, ele responde o resto. Abra o Ollama, o LM Studio ou o llama.cpp no mesmo computador, e o Box Box encontra. Endereço de fora é recusado. Para escolher outro, use `BOXBOX_IA=http://127.0.0.1:9000` e `BOXBOX_MODELO=nome`.

**No celular:** instale o [Tailscale](https://tailscale.com/download) nos dois, com a mesma conta, e abra com `--celular`. O terminal mostra o endereço e um código que vale 15 minutos. Para outro código, escreva "novo código" na conversa. Para tirar os celulares, "desconecta os celulares".

**O que ele mede:** uso, clock, temperatura e consumo do processador e da placa, memória e ventoinhas. O que o sistema não informa aparece como "Sem leitura", nunca como um número inventado. A tabela por sistema está em [docs/COMPATIBILIDADE.md](../docs/COMPATIBILIDADE.md#linux-e-macos).

**O que ele não faz:** não muda nada no computador, não pede administrador e não acessa a internet. Os lembretes tocam enquanto ele está aberto; o que venceu com ele fechado aparece quando ele abre. O agente, o overlay e os ajustes só existem no Windows.

Outras opções: `--agora` escreve uma leitura no terminal e sai, `--porta 9000` troca a porta, `--sem-abrir` não abre o navegador. A língua é a do sistema; para trocar, `BOXBOX_LINGUA=en`.

Testes: `python3 teste.py`

---

**In English:** conversation, reminders and readings in one page, for Linux and macOS, with nothing but Python 3.8. Run `python3 boxbox.py`; it follows the language of your system. Use `--celular` to open it on your phone through Tailscale. Free questions go to an AI already running on the same computer, never outside it.
