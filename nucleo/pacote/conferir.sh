#!/usr/bin/env bash
# Checks that a program that was unpacked or installed answers. $1: the program. It opens and touches nothing.
set -euo pipefail
# The language of the system is not the same in every machine.
export BOXBOX_PASTA; BOXBOX_PASTA=$(mktemp -d)
"$1" idioma pt | grep -q '^A conversa está em português'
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
test "$("$1" conversa anota regar a horta)" = 'Anotado: regar a horta.'
"$1" conversa minhas notas | grep -q '^• Regar a horta$'
test -f "$BOXBOX_PASTA/conversa.json"
"$1" conversa ajuda | grep -q '^• Arquivos: '
# A task is marked, asked to be done now, and done by the one that stays open. One that would use the screen only asks.
"$1" conversa todo dia às 8h me lembra de alongar | grep -q '^Combinado: todo dia às 8:00'
"$1" conversa todo dia às 9h abre o navegador | grep -q '^Posso fazer isto sozinho'
"$1" conversa muda a tarefa alongar para as 7h30 | grep -q 'todo dia às 7:30'
"$1" conversa faz a tarefa alongar | grep -q '^Já vou fazer: '
rang=$BOXBOX_PASTA/tocou.txt
"$1" avisa < /dev/null > "$rang" & watch=$!
for _ in $(seq 60); do if grep -q 'Alongar\.' "$rang"; then break; fi; sleep 0.5; done
kill "$watch"; wait "$watch" || true
cat "$rang"
test "$(grep -c 'Alongar\.' "$rang")" = 1
"$1" conversa minhas tarefas | grep -q 'todo dia às 7:30'
"$1" conversa apaga a tarefa alongar | grep -q '^Apaguei a tarefa'
# A command: nothing runs before it is turned on, shown whole and agreed, and one yes is worth one.
"$1" conversa roda no terminal: echo feito-aqui | grep -q '^O terminal está desligado'
"$1" conversa liga o terminal | grep -q '^Terminal ligado'
"$1" conversa roda no terminal: echo feito-aqui | grep -q '^Posso rodar isto no terminal, em '
ran=$("$1" conversa pode fazer)
echo "$ran"
grep -q '^Pronto\.' <<< "$ran"
grep -q '^feito-aqui' <<< "$ran"
grep -q 'echo feito-aqui' "$BOXBOX_PASTA/comandos.txt"
"$1" conversa roda no terminal: sudo ls | grep -q '^Comando de administrador'
"$1" conversa desliga o terminal | grep -q '^Terminal desligado'
# What this computer has is only asked: there may be no sound and no store here, and it says so.
for ask in 'qual o volume' 'que música é essa' 'quais jogos tenho instalados' 'quanto joguei no total' 'dicas de hardware para o meu pc'; do
  says=$("$1" conversa "$ask")
  echo "$says"
  test -n "$says"
  if grep -q 'ainda não sei' <<< "$says"; then exit 1; fi
done
"$1" conversa quando o jogo fechar me lembra de comer | grep -q '^Combinado. Quando o jogo fechar'
"$1" idioma en | grep -q '^The conversation is in English'
grep -q 'boxbox-linha do <request>' <<< "$("$1" --help)"
plan=$("$1" do --plan-only rola para baixo)
grep -q 'Scroll the screen' <<< "$plan"
grep -q 'I did none of this' <<< "$plan"
grep -Eq '^Processor: [0-9]+% in use$' <<< "$("$1" computer)"
test "$("$1" conversa note that the cable is new)" = 'Noted: the cable is new.'
"$1" conversa my notes | grep -q '^• Regar a horta$'
# What opens by itself is only a file of this person, that goes away when they say so. Here the program is in a temporary folder or
# there may be no notices, and then nothing is turned on.
kept=$HOME
export HOME; HOME=$(mktemp -d)
"$1" idioma pt > /dev/null
if "$1" avisa ligar; then
  find "$HOME" -name '*avisa*' | grep -q .
  "$1" avisa desligar | grep -q '^Os avisos não abrem mais sozinhos'
fi
test -z "$(find "$HOME" -name '*avisa*')"
HOME=$kept
if "$1" avisa outra-coisa 2> /dev/null; then echo "aceitou o que não existe"; exit 1; fi
panel=$("$1" painel <<< parar)
grep -Eq '^Convite: [A-Z2-9]{4}-[A-Z2-9]{4}$' <<< "$panel"
grep -q '^Painel fechado' <<< "$panel"
if "$1" qualquer-coisa 2> /dev/null; then echo "aceitou o que não existe"; exit 1; fi
