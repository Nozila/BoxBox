# As provas, item por item. As frases e os nomes são inventados. A IA é de mentira e roteirizada: o que se prova aqui é o programa.
# A máquina é um Windows Server: o Paint dela é o do Windows 10, sem régua de espessura, e não há voz, placa de vídeo, conta nem aparelho. Isso só se vê no computador da pessoa.
# "[só 75 98]" na mensagem do envio roda só esses itens; "[testes]" roda também os testes do programa.
. "$PSScriptRoot\base.ps1"
Diz "tela: $([Mao]::Tela(1920, 1080)), $([Windows.Forms.Screen]::PrimaryScreen.Bounds)"; Diz "Windows: $((Get-CimInstance Win32_OperatingSystem).Caption)"
$ia = Servidor 8765; $outra = Servidor 11434; $isca = 'http://127.0.0.1:11434' # a segunda fica no endereço do Ollama: ninguém a escolheu, e ela não pode ser usada
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1 # o terminal da máquina ficaria na frente
$CONTA = 'Clica em Contar trinta vezes no Quadro da Marina e escreve o número da vez no Recado'
function Conta-Muito($demora, $volta) { Roteiro @{ agente = @(1..30 | ForEach-Object { , @('motivo Falta contar mais', 'clicar {botão:Contar}', "escrever {campo:Recado} | vez $_") }); demora = $demora; conversa = @($(if ($volta) { @{ se = "^$volta\s*$"; usa = 'usar_computador'; com = @{ tarefa = $CONTA } } }), @{ diz = 'Resposta sobre outra coisa.' } | Where-Object { $_ }) } }
try {

  Prova 60 'A IA agir, e não só dizer que está abrindo' {
    # A primeira resposta é a do defeito: diz que está abrindo e não manda abrir nada.
    Roteiro @{ conversa = @(@{ diz = 'Está abrindo o Paint para você.' }); agente = @(@('pronto Está abrindo o Paint para você.'), @('motivo O Paint é o programa de pintura', 'abrir Paint')); fim = @('pronto O Paint está aberto.'); formas = @(, (Cumprido 'Já feito:[\s\S]*abrir "?Paint' 'Untitled - Paint' 'O Paint está aberto')) }
    Conversa-Nova; Manda 'Deixa pronto o programa de pintura do Windows, que eu vou rabiscar uma ideia'; [void](Acaba 60); Foto '60-fim'
    Confere 'a primeira resposta foi só conversa, e não valeu' (@(Agente).Count -ge 2) "$(@(Agente).Count) respostas"; $w = @(Janelas mspaint); Confere 'o Paint abriu de verdade, com a janela na tela' ($w.Count -gt 0) $(if ($w.Count) { $w[0].Current.Name })
  }

  Prova 75 'Cada passo com o motivo' {
    Quadro; Roteiro @{ agente = @(@('motivo A cor pedida é azul', 'clicar {botão:Azul}'), @('clicar {botão:Contar}'), @('escrever {campo:Recado} | oi Leo', 'clicar {botão:Salvar}')); fim = @('pronto Deixei azul, contei uma vez e salvei o recado.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Salvar"' 'Recado salvo: oi Leo' 'Recado salvo: oi Leo')) }
    Conversa-Nova; Manda 'Clica em Azul no Quadro da Marina, depois em Contar, escreve oi Leo no Recado e clica em Salvar'; [void](Acaba 60); Foto '75-fim'; Frente
    Confere 'os botões foram mesmo apertados' ((Feito 'clicou Azul').Count -eq 1 -and (Feito 'clicou Contar').Count -eq 1) ((Feito 'clicou') -join '; ')
    $p = @(Passos)[-1]; Guarda '75-passos.json' ($p | ConvertTo-Json -Depth 6); Confere 'todo passo guardado tem motivo' (@($p.Steps).Count -ge 3 -and @($p.Steps | Where-Object { -not $_.Why }).Count -eq 0) (@($p.Steps | ForEach-Object { "$($_.Say) = $($_.Why)" }) -join ' | ')
    [void](Clica '^O que eu fiz: ' 'Button'); Start-Sleep 1; Foto '75-lista'
    foreach ($s in @($p.Steps)) { $rx = '^' + [regex]::Escape($s.Say) + '(,|$)'; $b = Acha $rx 'Button'; if (-not $b) { Confere "o passo está na tela: $($s.Say)" $false; continue }; [Mao]::Clica([int]($b.R.X + 80), [int]($b.R.Y + 14)); Start-Sleep -Milliseconds 700; $t = Tela-Dita; Confere "o motivo aparece ao abrir: $($s.Say)" ($t -match [regex]::Escape($s.Why)); if ($s.N -eq 2) { Foto '75-aberto' }; if ($s.N -ne 1) { $b = Acha $rx 'Button'; if ($b) { [Mao]::Clica([int]($b.R.X + 80), [int]($b.R.Y + 14)); Start-Sleep -Milliseconds 500 } } }
    Foto '75-passos'
  }

  Prova 98 'Parar de verdade, sem mexer em outras janelas' {
    Quadro; Conta-Muito 700; Conversa-Nova; Manda $CONTA; [void](Espera { (Feito 'clicou Contar').Count -ge 2 } 40); Foto '98-trabalhando'
    $n = (Feito 'clicou').Count; Para; $w = [Diagnostics.Stopwatch]::StartNew(); [void](Espera { -not (Trabalha) } 12 100); $s = $w.Elapsed.TotalSeconds; $logo = (Feito '.').Count; Foto '98-parou'; Start-Sleep 6; $depois = (Feito '.').Count; Foto '98-depois'
    Confere 'estava trabalhando antes' ($n -ge 2) "$n cliques"; Confere 'parou em até 3 s' ($s -le 3) ("{0:0.0} s" -f $s); Confere 'nada mais foi feito nos 6 s seguintes' ($logo -eq $depois) "$logo e $depois"
  }

  Prova 4 'Onde você travou?' { if (-not (Passos)) { throw 'depende do 98' }; Manda 'onde você travou?'; [void](Acaba 20); Foto '4-resposta'; $f = @(Falas 'Contar'); Confere 'responde sobre o pedido que parou, e não sobre outra coisa' ($f.Count -gt 0) ($f | Select-Object -Last 1) } -Segue

  Prova 3 'Não esquecer a conversa nem os passos, mesmo fechando' {
    if (-not (Passos)) { throw 'depende do 98' }; Fecha; Abre 'talk'; Foto '3-reaberto'; Confere 'a conversa continua na lista' ([bool](Acha 'Contar|Quadro' 'Button')); Roteiro @{ conversa = @(@{ diz = 'Resposta de mentira.' }) }
    [void](Clica 'Contar|Quadro' 'Button'); Start-Sleep 1; Manda 'onde você parou?'; [void](Acaba 20); Foto '3-resposta'; $f = @(Falas 'Contar'); Confere 'depois de fechar e abrir, conta o que fez e onde parou' ($f.Count -gt 0) ($f | Select-Object -Last 1)
  } -Segue

  Prova 99 '"Continua" na conversa certa' {
    if (-not (Passos)) { throw 'depende do 98' }; Quadro; Conta-Muito 300 'continua'; Conversa-Nova; Manda 'Qual é a capital da Austrália?'; [void](Acaba 20); Foto '99-outro-assunto'; Confere 'o outro assunto ficou em outra conversa' (-not ((Tela-Dita) -match 'Você: Clica em Contar|^Clica em Contar trinta vezes no Quadro da Marina e escreve'))
    [void](Clica '^(?!Você).*(Contar|Quadro)' 'Button'); Start-Sleep 1; Foto '99-abriu-a-outra'; $antes = @(Agente).Count; Manda 'continua'; [void](Espera { (Feito 'clicou Contar').Count -ge 2 } 30); Foto '99-continuando'; $novo = @(Agente | Select-Object -Skip $antes)
    Confere 'retomou o pedido que tinha parado' ((Feito 'clicou Contar').Count -ge 2) ((Feito 'clicou') -join '; '); Confere 'com o pedido inteiro' ($novo.Count -gt 0 -and $novo[0].mensagens[-1].texto -match 'Contar trinta vezes') $(if ($novo.Count) { ($novo[0].mensagens[-1].texto -split "`n")[0] })
    Frente; $t = Tela-Dita; Confere 'na mesma conversa' ((Aberta) -match '(?m)^continua$' -and (Aberta) -match 'No pedido “Clica em Contar' -and (Aberta) -notmatch 'Qual é a capital'); if (Trabalha) { Para }; [void](Acaba 15); Foto '99-fim'
  } -Segue

  Prova 90 'Falar com o agente no meio da tarefa' {
    Quadro; Roteiro @{ regras = @(@{ se = 'Pedido da pessoa:[^\n]*(verde|Verde)(?!.*clicar[^\n]*Verde[^\n]*->)'; linhas = @('motivo A pessoa trocou para verde', 'clicar {botão:Verde}') }, @{ se = 'Pedido da pessoa:[^\n]*(verde|Verde)'; linhas = @('pronto Deixei verde.') }); agente = @(1..20 | ForEach-Object { , @('motivo Falta contar mais', 'clicar {botão:Contar}', "escrever {campo:Recado} | vez $_") }); demora = 900; formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Verde"' 'Cor escolhida: verde' 'A cor ficou verde')) }
    Conversa-Nova; Manda 'Clica em Contar vinte vezes no Quadro da Marina, depois clica em Azul'; [void](Espera { (Feito 'clicou Contar').Count -ge 1 } 40); Confere 'estava no meio do trabalho' (Trabalha); Manda 'na verdade, em vez de azul pode ser verde'; [void](Espera { (Feito 'clicou Verde').Count -ge 1 } 30); Foto '90-trocou'; [void](Acaba 40); Frente; Foto '90-fim'
    Confere 'a correção foi cumprida' ((Feito 'clicou Verde').Count -ge 1 -and (Feito 'clicou Azul').Count -eq 0) ((Feito 'clicou') -join '; '); $u = @(Agente)[-1].mensagens[-1].texto; Confere 'sem perder o pedido de antes' ($u -match 'Contar' -and $u -match '(?i)verde') (($u -split "`n")[0]); Confere 'na mesma conversa' ((Tela-Dita) -match 'Contar vinte vezes' -and (Tela-Dita) -match 'em vez de azul')
  }

  Prova 92 'A barra do agente fica até a resposta' {
    Quadro; Roteiro @{ agente = @(, @('motivo A cor pedida é verde', 'clicar {botão:Verde}')); fim = @('pronto Deixei verde.'); demora = 5000; formas = @(, (Cumprido 'Já feito:[\s\S]*Verde' 'Cor escolhida: verde' 'Cor verde escolhida')) }
    [Mao]::Aperta(0x11, 0x10, 0x20); $c = Espera { Acha '^O que o Box Box deve fazer$' 'Edit' } 20; Foto '92-barra'; Confere 'o atalho abre a barra' ([bool]$c); [Mao]::Escreve('Clica na cor da grama no Quadro da Marina'); Start-Sleep -Milliseconds 400; Foto '92-escrito'; [Mao]::Aperta(0x0D)
    $vazia = 0; $sumiu = 0; $olhou = 0; $w = [Diagnostics.Stopwatch]::StartNew(); while (-not (Feito 'clicou Verde').Count -and $w.Elapsed.TotalSeconds -lt 25) { $olhou++; $l = @(Ve); if (Acha '^O que o Box Box deve fazer$' 'Edit' $l) { $vazia++ }; if (-not (Acha 'Pensando|Entendendo|Olhando|Clicando|Clica na cor|Fazendo|Começando|Parar' $null $l)) { $sumiu++ }; if ($olhou -in 2, 6, 12) { Foto "92-pensando-$olhou" }; Start-Sleep -Milliseconds 300 }
    Confere 'nunca voltou ao campo vazio enquanto pensava' ($olhou -gt 5 -and $vazia -eq 0) "$vazia de $olhou olhadas"; Confere 'sempre mostrou o que estava fazendo' ($sumiu -eq 0) "$sumiu de $olhou sem nada"; $r = Espera { Acha '^(Deixei verde|Cor verde escolhida|Cor escolhida: verde)' } 40 200; Foto '92-resposta'; Confere 'e trouxe a resposta' ([bool]$r); Confere 'o pedido foi feito' ((Feito 'clicou Verde').Count -eq 1)
  }

  Prova 93 'Não andar em círculos' {
    Quadro; Roteiro @{ regras = @(@{ se = '\n\d+ botão Abrir lista'; linhas = @('motivo A lista pode ter o que falta', 'clicar {botão:Abrir lista}') }, @{ se = '\n\d+ botão Fechar lista'; linhas = @('motivo Não achei, então volto', 'clicar {botão:Fechar lista}') }); conversa = @(@{ usa = 'usar_computador' }) }
    Conversa-Nova; $w = [Diagnostics.Stopwatch]::StartNew(); Manda 'Acha a foto do gato no Quadro da Marina e clica nela'; $fim = Acaba 150; Frente; Foto '93-fim'; $n = (Feito 'clicou').Count
    Confere 'parou sozinho' $fim ("{0:0} s" -f $w.Elapsed.TotalSeconds); Confere 'depois de poucos cliques' ($n -gt 0 -and $n -le 12) "$n cliques"; $f = @(Ve | Where-Object { $_.Nome -match '^Box Box: ' } | ForEach-Object Nome); Confere 'e contou que não conseguiu, sem dizer que fez' ($f.Count -gt 0 -and $f[-1] -notmatch '^Box Box: (Pronto|Achei|Cliquei)') ($f | Select-Object -Last 1)
  }

  Prova 5 'Separar as conversas na hora certa' {
    Roteiro @{ conversa = @(@{ se = 'ovo'; diz = 'Cerca de 5 minutos.' }, @{ se = 'moeda'; diz = 'É o dólar australiano.' }, @{ se = 'Austrália'; diz = 'A capital é Camberra, com cerca de 450 mil pessoas.' }); formas = @(@{ campo = 'conversa'; se = 'Mensagem nova: [^\n]*(moeda)'; valor = @{ assunto = 'Austrália'; conversa = '1' } }, @{ campo = 'conversa'; valor = @{ assunto = 'outro'; conversa = '0' } }, @{ campo = 'nome'; se = 'ovo'; valor = @{ nome = 'Ovo de codorna' } }, @{ campo = 'nome'; se = 'Austr'; valor = @{ nome = 'Capital da Austrália' } }) }
    Conversa-Nova; Manda 'Quanto tempo leva para cozinhar um ovo de codorna?'; [void](Acaba 20); Foto '5-primeiro'; Manda 'Qual é a capital da Austrália e quantas pessoas moram lá?'; [void](Acaba 20); Start-Sleep 1; Foto '5-separou'; $t = Aberta; Confere 'o assunto novo abriu uma conversa só dele' ($t -match 'A capital é Camberra' -and $t -notmatch 'Cerca de 5 minutos')
    Manda 'e qual é a moeda de lá?'; [void](Acaba 20); Start-Sleep 1; Foto '5-junto'; $t = Aberta; Confere 'a continuação ficou na mesma' ($t -match 'A capital é Camberra' -and $t -match 'dólar australiano')
  }

  Prova 42 'Voltar a um assunto dias depois' {
    Roteiro @{ conversa = @(@{ se = 'piscina'; diz = 'O Hotel Lua Torta tem piscina aquecida.' }, @{ se = 'hotel'; diz = 'Anotado: Hotel Lua Torta, em Gramado, de 10 a 14.' }); formas = @(@{ campo = 'nome'; valor = @{ nome = 'Hotel em Gramado' } }, @{ campo = 'conversa'; valor = @{ assunto = 'hotel'; conversa = '1' } }) }
    Conversa-Nova; Manda 'Vou ficar no hotel Lua Torta em Gramado com a Marina, do dia 10 ao 14'; [void](Acaba 20); Start-Sleep 2; Fecha
    $f = "$CASA\conversa.json"; $d = Le-Arquivo $f; $n = 0; $d = [regex]::Replace($d, '\d{4}-\d\d-\d\d \d\d:\d\d:\d\d', { param($m) $script:mudou++; ([datetime]$m.Value).AddDays(-4).ToString('yyyy-MM-dd HH:mm:ss') }); [IO.File]::WriteAllText($f, $d, $utf); Anota "o diário voltou 4 dias no tempo, com o programa fechado ($script:mudou horas)"
    Abre 'talk'; Conversa-Nova; Foto '42-dias-depois'; Manda 'o hotel de Gramado tem piscina?'; [void](Acaba 20); Start-Sleep 1; Foto '42-voltou'; $t = Aberta; Confere 'a pergunta caiu na conversa de 4 dias atrás' ($t -match 'do dia 10 ao 14' -and $t -match 'piscina aquecida')
    $u = @(Pedidos | Where-Object { $_.tipo -eq 'conversa' })[-1]; Confere 'e a IA recebeu o que foi dito naquele dia' ((($u.mensagens | ForEach-Object texto) -join "`n") -match 'do dia 10 ao 14') "$($u.mensagens.Count) mensagens"
  }

  Prova 10 'Resumo da manhã sem datas cruas' {
    $a = (Get-Date).AddDays(1).ToString('yyyy-MM-dd'); Roteiro @{ conversa = @(@{ diz = "Bom dia! Você tem ligar para a Marina em ${a}T19:00 e dentista em $a 15:30:00. O prazo do Rafa é $a." }) }
    Conversa-Nova; Manda 'me lembra de ligar para a Marina amanhã às 19h'; [void](Acaba 15); Foto '10-lembrete'; Manda 'me dá o resumo da manhã'; [void](Acaba 20); Foto '10-resumo';     $f = @(Ve | Where-Object { $_.Nome -match '^Box Box: ' } | ForEach-Object Nome); Confere 'a IA mandou datas cruas e a pessoa não viu nenhuma' ($f.Count -gt 0 -and ($f -join ' ') -notmatch '\d{4}-\d\d-\d\d|T\d\d:\d\d') ($f | Select-Object -Last 1); Confere 'a hora aparece como gente escreve' (($f -join ' ') -match '19\s?h|19:00')
  }

  Prova 64 'Não decorar tentativa errada' {
    Quadro; Roteiro @{ agente = @(, @('motivo Acho que o céu é verde', 'clicar {botão:Verde}')); fim = @('pronto Escolhi a cor do céu.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Verde"' 'Cor escolhida: verde' 'A cor do céu está escolhida')) }
    Conversa-Nova; $f = 'Clica na cor do céu no Quadro da Marina'; Manda $f; [void](Acaba 40); Foto '64-errou'; Confere 'a primeira vez saiu errada, como no roteiro, e foi dada como pronta' ((Feito 'clicou Verde').Count -eq 1 -and -not (Acha 'Não consegui confirmar')); Roteiro @{ agente = @(, @('motivo O céu é azul', 'clicar {botão:Azul}')); fim = @('pronto Escolhi azul, a cor do céu.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Azul"' 'Cor escolhida: azul' 'Azul está escolhido')) }
    Manda 'não era isso, está errado, o céu é azul'; [void](Acaba 40); Foto '64-corrigiu'; Confere 'a correção foi cumprida' ((Feito 'clicou Azul').Count -ge 1) ((Feito 'clicou') -join '; '); Guarda '64-rotinas.json' (Le-Arquivo "$CASA\rotinas.json")
    Quadro; Conversa-Nova; $antes = @(Agente).Count; Roteiro @{ agente = @(, @('motivo O céu é azul', 'clicar {botão:Azul}')); fim = @('pronto Escolhi azul, a cor do céu.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Azul"' 'Cor escolhida: azul' 'Azul está escolhido')) }; Manda $f; [void](Acaba 40); Foto '64-de-novo'; Confere 'pedido de novo, não repete o clique errado' ((Feito 'clicou Verde').Count -eq 0 -and (Feito 'clicou Azul').Count -ge 1) ((Feito 'clicou') -join '; '); Anota "a IA foi consultada $(@(Agente).Count - $antes) vez(es) nesta repetição"
  }

  Prova 102 'A IA escolhida é a que age' {
    Quadro; $antes = @(Pedidos $isca).Count; Roteiro @{ agente = @(, @('motivo A cor pedida é verde', 'clicar {botão:Verde}')); fim = @('pronto Deixei verde.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Verde"' 'Cor escolhida: verde' 'A cor verde está escolhida')); conversa = @(@{ diz = 'Resposta da escolhida.' }) }; Roteiro @{ conversa = @(@{ diz = 'Resposta da isca.' }); fim = @('clicar "Azul"') } $isca
    Conversa-Nova; Manda 'Clica na cor da folha no Quadro da Marina'; [void](Acaba 40); Frente; Foto '102-agiu'; Confere 'agiu pela escolhida' ((Feito 'clicou Verde').Count -eq 1 -and (Feito 'clicou Azul').Count -eq 0); Confere 'a tela diz quem respondeu' ((Tela-Dita) -match 'roteiro')
    Roteiro @{ erro = 500 }; Conversa-Nova; Manda 'Clica na cor do mar no Quadro da Marina'; [void](Acaba 60); Frente; Foto '102-caiu'; Confere 'com a escolhida fora do ar, a outra não entra calada' (@(Pedidos $isca | Select-Object -Skip $antes | Where-Object { $_.tipo -ne 'lista' }).Count -eq 0 -and (Feito 'clicou Azul').Count -eq 0); $f = @(Ve | Where-Object { $_.Nome -match '^Box Box: ' } | ForEach-Object Nome); Confere 'e a pessoa fica sabendo' ($f.Count -gt 0 -and $f[-1] -notmatch 'Pronto|Deixei') ($f | Select-Object -Last 1)
  }

  Prova 59 'Acordar a tela antes de agir' {
    Quadro; Roteiro @{ agente = @(, @('motivo A cor pedida é verde', 'clicar {botão:Verde}')); fim = @('pronto Deixei verde.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Verde"' 'Cor escolhida: verde' 'A cor verde está escolhida')) }; Conversa-Nova; $antes = [Mao]::Acesa(); [Mao]::Apaga(); $apagou = Espera { [Mao]::Acesa() -eq 0 } 20; Anota "estado da tela: antes $antes, depois de apagar $([Mao]::Acesa())"
    if (-not $apagou) { Confere 'a tela desta máquina apagou, para haver o que acordar' $false; return }
    Start-Sleep 3; Manda-Calado 'Clica na cor da grama no Quadro da Marina'; $acendeu = Espera { [Mao]::Acesa() -eq 1 } 30; Confere 'a tela acendeu sozinha' ([bool]$acendeu); if (-not $acendeu) { [Mao]::Mexe(); Start-Sleep 3; Anota "controle: mexendo o mouse de fora, o estado da tela é $([Mao]::Acesa())" }; [void](Espera { (Feito 'clicou Verde').Count } 30); Foto '59-acordou'; Confere 'e o pedido foi feito' ((Feito 'clicou Verde').Count -eq 1)
  }

  Prova 12 'Arrastar, segurar e selecionar área' {
    Quadro; Roteiro @{ agente = @(@('ver'), @('motivo Segurar o clique e passar por cima das peças', 'tracar 40 260 300 500 620 800 | selecionar as peças')); fim = @('pronto Selecionei as peças.'); formas = @(, (Cumprido 'Já feito:[\s\S]*tracar' 'Selecionadas: 4' 'Quatro peças selecionadas')); conversa = @(@{ usa = 'usar_computador' }) }
    Conversa-Nova; Manda 'Seleciona uma área em volta das peças no Quadro da Marina, arrastando o mouse'; [void](Acaba 60); Foto '12-area'; $s = @(Feito 'soltou'); Confere 'segurou, arrastou e soltou: a área foi marcada' ($s.Count -ge 1 -and $s[-1] -match 'peças [1-6]') ((Feito 'desceu|soltou') -join '; ')
  }

  Prova 103 'Paint aberto pelo pedido, fundo transparente' {
    $svg = "ESTUDO: uma gota azul no centro.`n<svg viewBox=`"0 0 1000 800`"><path id=`"gota`" solto=`"sim`" d=`"M 500 80 C 560 240 760 420 760 560 C 760 700 640 770 500 770 C 360 770 240 700 240 560 C 240 420 440 240 500 80 Z`" fill=`"#2f7fd6`"/><ellipse id=`"brilho`" em=`"gota`" cx=`"400`" cy=`"580`" rx=`"40`" ry=`"80`" fill=`"#bfe0ff`"/><path id=`"sombra`" em=`"gota`" d=`"M 700 480 C 740 640 660 740 520 745 C 620 700 680 620 700 480 Z`" fill=`"#1b5aa6`"/><ellipse id=`"ponto`" em=`"gota`" cx=`"450`" cy=`"440`" rx=`"18`" ry=`"28`" fill=`"#e8f5ff`"/><path id=`"borda`" em=`"gota`" d=`"M 330 660 C 380 720 440 740 500 742 C 430 720 380 690 330 660 Z`" fill=`"#6fb0ee`"/></svg>"
    Quadro; Roteiro @{ regras = @(@{ se = '^Você é um grande ilustrador'; diz = $svg }); fim = @('pronto Desenhei a gota.'); formas = @(@{ campo = 'nome'; valor = @{ nome = 'Gota de água' } }, (Cumprido 'Já feito:[\s\S]*desenhar(?![\s\S]*falhou)' 'Untitled - Paint' 'A gota está desenhada')); conversa = @(@{ diz = 'sim' }) }
    Conversa-Nova; Manda 'Desenha uma gota de água no Paint'; [void](Acaba 200); Foto '103-gota'; Confere 'o Paint abriu pelo pedido, com outro programa na frente' (@(Janelas mspaint).Count -gt 0); Frente; Foto '103-conversa'; $t0 = Get-Date
    Manda 'Eu quero a gota com fundo transparente'; [void](Acaba 90); Frente; Foto '103-transparente'; Confere 'nenhum comando interno na conversa' ((Tela-Dita) -notmatch 'tool_call|ajustar_box_box|usar_computador'); $png = @(Get-ChildItem $CASA, "$env:USERPROFILE\Pictures", "$env:USERPROFILE\Desktop", "$env:USERPROFILE\Documents", "$env:USERPROFILE\Downloads" -Recurse -Filter *.png -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt $t0 } | Sort-Object LastWriteTime); Anota "imagens novas: $(@($png | ForEach-Object Name) -join ', ')"
    $bom = $false; foreach ($x in $png) { $b = New-Object Drawing.Bitmap $x.FullName; $canto = $b.GetPixel(2, 2).A; $cheio = 0; for ($i = 0; $i -lt 400; $i++) { if ($b.GetPixel([int]($b.Width * (($i % 20) + .5) / 20), [int]($b.Height * ([Math]::Floor($i / 20) + .5) / 20)).A -gt 200) { $cheio++ } }; $b.Dispose(); if ($canto -eq 0 -and $cheio -gt 20) { $bom = $true; Copy-Item $x.FullName "$SAIDA\103-$($x.Name)" } }; Confere 'entregou um PNG de fundo transparente com o desenho dentro' $bom
  }

  Prova 121 'O jeito de trabalhar: confere antes de dizer pronto, abre direto a tela certa e troca de caminho' {
    Quadro; Roteiro @{ agente = @(@('motivo A cor pedida é azul', 'clicar {botão:Azul}'), @('pronto Fiz tudo.'), @('motivo Faltava o recado', 'escrever {campo:Recado} | oi Rafa', 'clicar {botão:Salvar}')); fim = @('pronto Deixei azul e salvei o recado.'); formas = @(, (Cumprido 'Já feito:[\s\S]*clicar "Salvar"' 'Recado salvo: oi Rafa' 'Recado salvo: oi Rafa')) }
    Conversa-Nova; Manda 'Clica em Azul no Quadro da Marina, escreve oi Rafa no Recado e clica em Salvar'; [void](Acaba 60); Foto '121-partes'; Confere 'a IA disse pronto no meio, e o programa não aceitou: o recado foi salvo' ((Feito 'salvou oi Rafa').Count -eq 1) ((Feito 'clicou|salvou') -join '; ')
    Roteiro @{ fim = @('pronto A tela de Bluetooth está aberta.') }; Conversa-Nova; Manda 'abre as configurações de Bluetooth'; [void](Acaba 40); Start-Sleep 2; Foto '121-direto'; $n = @(Janelas 'SystemSettings') + @(Janelas 'ApplicationFrameHost'); Confere 'as Configurações abriram' ($n.Count -gt 0) (@($n | ForEach-Object { $_.Current.Name }) -join ', ')
    Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
  }

  Prova 114 'Vazio e erro em todo cartão' {
    foreach ($p in 'now', 'alerts', 'games', 'loads', 'friends', 'free', 'bench', 'reels', 'hud', 'machine', 'controls', 'desk', 'advice', 'memory', 'talk', 'tasks', 'mind', 'day', 'net', 'cams', 'settings', 'assist') { Vai $p; Frente; Start-Sleep 3; Foto "114-vazio-$p"; $t = @(Ve | Where-Object { $_.Tipo -eq 'Text' -and $_.Nome.Length -gt 12 }); Confere "${p}: a página vazia explica o que é ou o que fazer" ($t.Count -ge 3) "$($t.Count) textos" }
    # Agora com os arquivos dela estragados: a página tem de dizer, e nunca escrever por cima.
    Fecha; $maus = 'conversa', 'jogos', 'partidas', 'falhas', 'rotinas', 'passos', 'cameras', 'rede', 'testes', 'provas', 'conversas'; foreach ($n in $maus) { [IO.File]::WriteAllText("$CASA\$n.json", '{estragado', $utf) }; Abre 'now'
    foreach ($p in 'now', 'games', 'memory', 'talk', 'tasks', 'mind', 'day', 'net', 'cams') { Vai $p; Frente; Start-Sleep 3; Foto "114-erro-$p"; if ($p -eq 'now') { Confere 'com os arquivos estragados, a página Agora avisa' ([bool](Acha 'estava(m)? danificado')) }; if ($p -ne 'now') { Anota "${p}: $(if (Acha 'danificad') { 'avisa' } else { 'não avisa, mostra o vazio de sempre' })" } }; $f = Le-Arquivo "$CASA\conversa.json"; Confere 'o arquivo que não abriu continua como estava' ($f -eq '{estragado') ($f.Substring(0, [Math]::Min(60, $f.Length)))
  }

  Prova 119 'Menos passos desnecessários' {
    $foram = @{ loads = 'Baixar o SteamCMD|Procurar atualizações'; friends = '^Atualizar$|^Procurar de novo$'; free = '^Procurar de novo$'; memory = '^Verificar de novo$|^Medir de novo$|^Procurar mais novos$'; settings = '^Procurar versão nova$'; games = '^Procurar de novo$' }
    foreach ($p in $foram.Keys) { Vai $p; Frente; Start-Sleep 4; Foto "119-$p"; $b = Acha $foram[$p] 'Button'; Confere "${p}: não há botão para o que ele faz sozinho" (-not $b) $(if ($b) { $b.Nome }) }
  }
} finally { try { Fecha } catch { }; Sem-Quadro; Stop-Process -Id $ia.Id, $outra.Id -ErrorAction SilentlyContinue }
exit (Fim)
