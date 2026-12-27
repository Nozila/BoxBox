# Box Box leve

Mede o computador e mostra em uma página, no Linux e no macOS. Precisa só do Python 3.8 ou mais novo.

```sh
python3 boxbox.py
```

A página abre em `http://127.0.0.1:8787` e só funciona neste computador. Para ver uma leitura no terminal e sair, use `--agora`. Para trocar a porta, `--porta 9000`.

**O que ele mostra:** uso, clock, temperatura e consumo do processador e da placa, memória e ventoinhas. O que o sistema não informa aparece como "Sem leitura", nunca como um número inventado. A tabela por sistema está em [docs/COMPATIBILIDADE.md](../docs/COMPATIBILIDADE.md#linux-e-macos).

**O que ele não faz:** não muda nada no computador, não guarda histórico, não pede administrador e não acessa a internet. O agente, o overlay e os ajustes só existem no Windows.

Testes: `python3 teste.py`
