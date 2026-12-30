# As provas, item por item. As frases e os nomes são inventados. A IA é de mentira e roteirizada: o que se prova aqui é o programa.
. "$PSScriptRoot\base.ps1"
Diz "tela: $([Mao]::Tela(1920, 1080)), $([Windows.Forms.Screen]::PrimaryScreen.Bounds)"; Diz "Windows: $((Get-CimInstance Win32_OperatingSystem).Caption)"; Diz "Paint: $((Get-Command mspaint -ErrorAction SilentlyContinue).Source)"
$ia = Servidor 8765; (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1 # o terminal da máquina ficaria na frente
try {
  Casa-Nova $DEMENTIRA; Abre 'talk'; Foto '00-aberto'
  Prova 60 'A IA agir, e não só dizer que está abrindo' {
    Roteiro @{ conversa = @(@{ diz = 'Está abrindo o Paint para você.' }); agente = @(, @('motivo O Paint é o programa de pintura', 'abrir Paint')); fim = @('pronto O Paint está aberto.') }
    Conversa-Nova; Manda 'Deixa pronto o programa de pintura do Windows, que eu vou rabiscar uma ideia'; Start-Sleep 3; Foto '60-no-meio'; [void](Acaba 60); Foto '60-fim'
    Confere 'o Paint abriu de verdade' ([bool](Get-Process mspaint -ErrorAction SilentlyContinue)); $w = @(Janelas mspaint); Confere 'com a janela na tela' ($w.Count -gt 0) $(if ($w.Count) { $w[0].Current.Name })
  }
  Prova 75 'Cada passo com o motivo' {
    Quadro; Roteiro @{ agente = @(@('motivo A cor pedida é azul', 'clicar {botão:Azul}'), , @('clicar {botão:Contar}')); fim = @('pronto Deixei azul e contei uma vez.') }
    Conversa-Nova; Manda 'No Quadro da Marina, escolhe azul e depois aperta Contar'; [void](Acaba 60); Foto '75-fim'; Frente
    Confere 'os botões foram mesmo apertados' ((Feito 'clicou Azul').Count -eq 1 -and (Feito 'clicou Contar').Count -eq 1) ((Feito 'clicou') -join '; ')
    $p = @(Passos)[-1]; Guarda '75-passos.json' ($p | ConvertTo-Json -Depth 6); Confere 'todo passo guardado tem motivo' (@($p.Steps).Count -gt 0 -and @($p.Steps | Where-Object { -not $_.Why }).Count -eq 0) (@($p.Steps | ForEach-Object { "$($_.Say) = $($_.Why)" }) -join ' | ')
    [void](Clica '^O que eu fiz: ' 'Button'); Start-Sleep 1; foreach ($s in @($p.Steps)) { $b = Acha ('^' + [regex]::Escape($s.Say)) 'Button'; if ($b) { [Mao]::Clica([int]($b.R.X + 60), [int]($b.R.Y + 12)); Start-Sleep -Milliseconds 600 } }; Foto '75-passos'
  }
  Prova 98 'Parar de verdade' {
    Quadro; $l = 1..30 | ForEach-Object { , @('motivo Falta contar mais', 'clicar {botão:Contar}', "escrever {campo:Recado} | vez $_") }; Roteiro @{ agente = $l; demora = 700 }
    Conversa-Nova; Manda 'No Quadro da Marina, aperta Contar trinta vezes e escreve o número da vez no Recado'; if (-not (Espera { (Feito 'clicou Contar').Count -ge 2 } 40)) { Foto '98-nada' }; Foto '98-trabalhando'
    $n = (Feito 'clicou').Count; Frente; [void](Clica '^Parar$' 'Button'); $w = [Diagnostics.Stopwatch]::StartNew(); [void](Espera { -not (Trabalha) } 12 100); $s = $w.Elapsed.TotalSeconds; $logo = (Feito '.').Count; Foto '98-parou'; Start-Sleep 6; $depois = (Feito '.').Count; Foto '98-depois'
    Confere 'estava trabalhando antes' ($n -ge 2) "$n cliques"; Confere 'parou em até 3 s' ($s -le 3) ("{0:0.0} s" -f $s); Confere 'nada mais foi feito nos 6 s seguintes' ($logo -eq $depois) "$logo e $depois"
  }
  Prova 4 'Onde você travou?' { Manda 'onde você travou?'; [void](Acaba 20); Foto '4-resposta'; $f = @(Falas 'Contar|Quadro da Marina'); Confere 'responde sobre o pedido que parou' ($f.Count -gt 0) ($f | Select-Object -Last 1) }
  Prova 3 'Não esquecer a conversa nem os passos, mesmo fechando' { Fecha; Abre 'talk'; Foto '3-reaberto'; Manda 'o que você já tinha feito naquele pedido?'; [void](Acaba 20); Foto '3-resposta'; Confere 'depois de fechar e abrir, ainda conta o pedido' (@(Falas 'Contar|Quadro da Marina').Count -gt 0) ((Falas '.') -join ' / ') }
} finally { try { Fecha } catch { }; Sem-Quadro; Stop-Process -Id $ia.Id -ErrorAction SilentlyContinue }
exit (Fim)
