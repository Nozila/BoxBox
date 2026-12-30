#!/usr/bin/env bash
# Checks that a program that was unpacked or installed answers. $1: the program. It opens and touches nothing.
set -euo pipefail
help=$("$1" --help)
grep -q 'boxbox-linha faz <pedido>' <<< "$help"
"$1" --versao | grep -E '^boxbox-linha [0-9]+\.[0-9]+\.[0-9]+$'
plan=$("$1" faz --so-plano rola para baixo)
echo "$plan"
grep -q 'Rolar a tela' <<< "$plan"
grep -q 'Não fiz nada disso' <<< "$plan"
now=$("$1" computador)
echo "$now"
grep -q '^Bateria: ' <<< "$now"
grep -Eq '^Processador: [0-9]+% em uso$' <<< "$now"
test "$(grep -Ec '^(Memória|Disco da sua pasta): [0-9]+,[0-9] GB livres de [0-9]+,[0-9] GB$' <<< "$now")" = 2
export BOXBOX_PASTA; BOXBOX_PASTA=$(mktemp -d)
test "$("$1" conversa anota regar a horta)" = 'Anotado: regar a horta.'
"$1" conversa minhas notas | grep -q '^• Regar a horta$'
test -f "$BOXBOX_PASTA/conversa.json"
panel=$("$1" painel <<< parar)
grep -Eq '^Convite: [A-Z2-9]{4}-[A-Z2-9]{4}$' <<< "$panel"
grep -q '^Painel fechado' <<< "$panel"
if "$1" qualquer-coisa 2> /dev/null; then echo "aceitou o que não existe"; exit 1; fi
