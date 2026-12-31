# A parte comum das provas na tela: abre o programa de verdade em uma pasta nova, clica e escreve como uma pessoa, lê o que está à vista e fotografa a tela inteira.
# Só para uma máquina emprestada: move o mouse, digita e fecha programas.
if (-not $env:GITHUB_ACTIONS) { throw 'Só roda na máquina do GitHub: mexe no mouse e no teclado de quem está usando.' }
$ErrorActionPreference = 'Stop'; $AQUI = $PSScriptRoot; $RAIZ = (Resolve-Path "$PSScriptRoot\..\..").Path; $SAIDA = "$RAIZ\provas-saida"; $CASA = "$RAIZ\casa-das-provas"; $SERVE = 'http://127.0.0.1:8765'
New-Item $SAIDA -ItemType Directory -Force | Out-Null; $utf = New-Object Text.UTF8Encoding $false
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Threading;
public static class Mao {
  [StructLayout(LayoutKind.Sequential)] struct K { public ushort v, s; public uint f, t; public IntPtr e; } [StructLayout(LayoutKind.Explicit, Size = 40)] struct I { [FieldOffset(0)] public uint t; [FieldOffset(8)] public K k; }
  [DllImport("user32")] static extern uint SendInput(uint n, I[] i, int s); [DllImport("user32")] static extern bool SetCursorPos(int x, int y); [DllImport("user32")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e); [DllImport("user32")] public static extern bool SetProcessDPIAware(); [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32", CharSet = CharSet.Ansi)] static extern bool EnumDisplaySettings(string d, int n, byte[] m); [DllImport("user32", CharSet = CharSet.Ansi)] static extern int ChangeDisplaySettings(byte[] m, uint f);
  static void Tecla(ushort v, ushort s, uint f) { I[] i = new I[1]; i[0].t = 1; i[0].k.v = v; i[0].k.s = s; i[0].k.f = f; SendInput(1, i, 40); }
  public static void Escreve(string s) { foreach (char c in s) { Tecla(0, c, 4); Tecla(0, c, 6); Thread.Sleep(8); } }
  public static void Aperta(params int[] v) { foreach (int k in v) { Tecla((ushort)k, 0, 0); Thread.Sleep(30); } Array.Reverse(v); foreach (int k in v) { Tecla((ushort)k, 0, 2); Thread.Sleep(30); } }
  /// Antes, um movimento de verdade: é por ele que o programa sabe que há uma mão no mouse, e solta.
  public static void Clica(int x, int y) { mouse_event(1, 1, 0, 0, IntPtr.Zero); Thread.Sleep(15); mouse_event(1, -1, 0, 0, IntPtr.Zero); Thread.Sleep(90); SetCursorPos(x, y); mouse_event(1, 1, 0, 0, IntPtr.Zero); Thread.Sleep(120); mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(60); mouse_event(4, 0, 0, 0, IntPtr.Zero); Thread.Sleep(120); }
  public static void Roda(int x, int y, int d) { SetCursorPos(x, y); Thread.Sleep(60); mouse_event(0x800, 0, 0, d, IntPtr.Zero); Thread.Sleep(200); }
  [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; } [DllImport("user32")] static extern IntPtr WindowFromPoint(P p); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p); [DllImport("user32")] static extern bool IsIconic(IntPtr h); [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int n);
  public static int Dono(int x, int y) { P p; p.X = x; p.Y = y; int id; GetWindowThreadProcessId(WindowFromPoint(p), out id); return id; }
  public static bool Frente(IntPtr h) { if (IsIconic(h)) ShowWindow(h, 9); Tecla(0x12, 0, 0); SetForegroundWindow(h); Tecla(0x12, 0, 2); SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 3); Thread.Sleep(250); return GetForegroundWindow() == h; }
  [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int a, uint f);
  delegate uint Aviso(IntPtr c, uint t, IntPtr s); [StructLayout(LayoutKind.Sequential)] struct Q { public Aviso C; public IntPtr X; } [DllImport("powrprof")] static extern uint PowerSettingRegisterNotification(ref Guid g, uint f, ref Q p, out IntPtr h); static Aviso ouve; static IntPtr alca; static volatile int tela = -1; [DllImport("user32")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  /// 1 acesa, 0 apagada, 2 escurecida, -1 o Windows não disse
  public static int Acesa() { if (ouve == null) { ouve = delegate(IntPtr c, uint t, IntPtr s) { if (s != IntPtr.Zero) tela = Marshal.ReadInt32(s, 20); return 0; }; Q p = new Q(); p.C = ouve; Guid g = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); PowerSettingRegisterNotification(ref g, 2, ref p, out alca); Thread.Sleep(300); } return tela; }
  public static void Apaga() { PostMessage((IntPtr)0xFFFF, 0x112, (IntPtr)0xF170, (IntPtr)2); }
  public static void Mexe() { for (int i = 0; i < 6; i++) { mouse_event(1, i % 2 == 0 ? 12 : -12, 6, 0, IntPtr.Zero); Thread.Sleep(15); } }
  public static void Tamanho(IntPtr h, int w, int a) { SetWindowPos(h, IntPtr.Zero, 0, 0, w, a, 0x16); }
  public static void Longe() { SetCursorPos(4, 4); }
  public static string Tela(int w, int h) { byte[] m = new byte[156]; BitConverter.GetBytes((short)156).CopyTo(m, 36); if (!EnumDisplaySettings(null, -1, m)) return "sem resposta"; BitConverter.GetBytes(w).CopyTo(m, 108); BitConverter.GetBytes(h).CopyTo(m, 112); BitConverter.GetBytes(0x180000).CopyTo(m, 40); return ChangeDisplaySettings(m, 0).ToString(); }
}
'@
[void][Mao]::SetProcessDPIAware(); $UIA = [Windows.Automation.AutomationElement]; $TUDO = [Windows.Automation.Condition]::TrueCondition
function Diz($s) { "$(Get-Date -Format HH:mm:ss) $s" | Out-Host }
function Guarda($nome, $s) { [IO.File]::WriteAllText("$SAIDA\$nome", $s, $utf) }
# O que é da pessoa fica cifrado pelo Windows (src/Crypt.cs): uma linha que diz o que é e, depois, o que o Windows deu.
Add-Type -AssemblyName System.Security
function Le-Arquivo($f) { if (-not (Test-Path $f)) { return '' }; $m = New-Object IO.MemoryStream; $s = New-Object IO.FileStream $f, 'Open', 'Read', 'ReadWrite,Delete'; try { $s.CopyTo($m) } finally { $s.Dispose() }; $b = $m.ToArray(); if ($b.Length -gt 15 -and [Text.Encoding]::ASCII.GetString($b, 0, 15) -eq "BOXBOX-COFRE-1`n") { $b = [Security.Cryptography.ProtectedData]::Unprotect([byte[]]$b[15..($b.Length - 1)], $null, 'CurrentUser') }; [Text.Encoding]::UTF8.GetString($b).TrimStart([char]0xFEFF) }

# ---- o que está à vista nas janelas do Box Box (ou nas de outro programa, pelo nome do processo)
function Janelas($de = 'BoxBox') { $ids = @(Get-Process $de -ErrorAction SilentlyContinue | ForEach-Object Id); if ($ids.Count) { foreach ($w in $UIA::RootElement.FindAll('Children', $TUDO)) { try { if ($ids -contains $w.Current.ProcessId -and -not $w.Current.IsOffscreen) { $w } } catch { } } } }
function Ve($de = 'BoxBox') {
  $q = New-Object Windows.Automation.CacheRequest; foreach ($p in $UIA::NameProperty, $UIA::ControlTypeProperty, $UIA::IsOffscreenProperty, $UIA::BoundingRectangleProperty, $UIA::AutomationIdProperty, $UIA::IsEnabledProperty) { $q.Add($p) }
  foreach ($w in @(Janelas $de)) { for ($i = 0; $i -lt 4; $i++) { try { $a = $q.Activate(); try { $l = @($w.FindAll('Subtree', $TUDO)) } finally { $a.Dispose() }; foreach ($e in $l) { $c = $e.Cached; if ($c.Name -and -not $c.IsOffscreen -and -not $c.BoundingRectangle.IsEmpty) { [pscustomobject]@{ Nome = $c.Name; Tipo = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''; Id = $c.AutomationId; R = $c.BoundingRectangle; E = $e; Pode = $c.IsEnabled } } }; break } catch { Start-Sleep -Milliseconds 300 } } }
}
function Acha($rx, $tipo, $l = $(Ve)) { @($l | Where-Object { $_.Nome -match $rx -and (-not $tipo -or $_.Tipo -eq $tipo) }) | Select-Object -First 1 }
function Espera([scriptblock]$ate, [int]$seg = 15, [int]$ms = 300) { $w = [Diagnostics.Stopwatch]::StartNew(); while ($true) { $r = & $ate; if ($r) { return $r }; if ($w.Elapsed.TotalSeconds -ge $seg) { return $null }; Start-Sleep -Milliseconds $ms } }
function Clica($rx, $tipo, [int]$seg = 8, $de = 'BoxBox') { $e = Espera { Acha $rx $tipo @(Ve $de) } $seg; if (-not $e) { throw "não achei para clicar: $rx" }; $x = [int]($e.R.X + $e.R.Width / 2); $y = [int]($e.R.Y + [Math]::Min($e.R.Height / 2, 40)); $dono = (Get-Process -Id ([Mao]::Dono($x, $y)) -ErrorAction SilentlyContinue).ProcessName; if ($dono -ne $de -and $de -eq 'BoxBox') { Get-Process wsl -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; if ($dono -match 'StartMenu|SearchHost|ShellExperience') { [Mao]::Aperta(0x1B) }; Frente; Start-Sleep -Milliseconds 700; $dono = (Get-Process -Id ([Mao]::Dono($x, $y)) -ErrorAction SilentlyContinue).ProcessName }; if ($dono -ne $de) { throw "outra janela ($dono) está em cima de: $rx" }; [Mao]::Clica($x, $y); [Mao]::Longe(); $e }
# Como quem clica no ícone da barra de tarefas: a janela do Box Box vem para a frente.
function Frente { $w = @(Janelas | Where-Object { $_.Current.Name -eq 'Box Box' } | Sort-Object { -$_.Current.BoundingRectangle.Height })[0]; # o cartão do agente tem o mesmo nome, e é menor
  if (-not $w) { throw 'a janela do Box Box não está na tela' }; [void][Mao]::Frente([IntPtr]$w.Current.NativeWindowHandle) }
function Foto-Rapida($nome) { $script:rapida++; $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $g.Dispose(); $i.Save("$SAIDA\$nome-$($script:item.N)-$script:rapida.jpg", [Drawing.Imaging.ImageFormat]::Jpeg); $i.Dispose() }
function Foto($nome) { [Mao]::Longe(); $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $g.Dispose(); $i.Save("$SAIDA\$nome.jpg", [Drawing.Imaging.ImageFormat]::Jpeg); $i.Dispose(); Guarda "$nome.txt" ((@(Ve | ForEach-Object { "$($_.Tipo)`t$($_.Nome)" }) | Select-Object -Unique) -join "`r`n") }

# ---- o programa
function Abre($pagina) { Start-Process "$CASA\BoxBox.exe" -ArgumentList $(if ($pagina) { "--page=$pagina" } else { '--page=talk' }) -WorkingDirectory $CASA; if (-not (Espera { @(Janelas | Where-Object { $_.Current.Name -eq 'Box Box' }).Count } 40)) { throw 'a janela do Box Box não abriu em 40 s' }; Start-Sleep 3; if ($script:nova) { [void](Espera { Acha '^Agora não$' 'Button' } 15); $script:nova = $false; Start-Sleep 1 }; if (Acha '^Agora não$' 'Button') { [void](Clica '^Agora não$' 'Button'); Start-Sleep 1 } } # a volta de boas-vindas aparece uma vez em cada pasta nova
function Vai($pagina) { Start-Process "$CASA\BoxBox.exe" -ArgumentList "--page=$pagina" -WorkingDirectory $CASA; Start-Sleep -Milliseconds 1500 }
function Fecha { if (Get-Process BoxBox -ErrorAction SilentlyContinue) { try { Start-Process "$CASA\BoxBox.exe" -ArgumentList '--quit' -Wait } catch { Diz "fechar: $_" } <# o que fecha acaba tão depressa que o PowerShell às vezes não o acha mais #>; [void](Espera { -not (Get-Process BoxBox -ErrorAction SilentlyContinue) } 20); Get-Process BoxBox -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1 } }
function Casa-Nova($ia, $config) {
  Fecha; Remove-Item $CASA -Recurse -Force -ErrorAction SilentlyContinue; New-Item $CASA -ItemType Directory | Out-Null; Copy-Item "$RAIZ\BoxBox.exe" $CASA; $c = @{ Language = 'pt'; Agent = @{ Eyes = $true } }; if ($config) { foreach ($k in $config.Keys) { $c[$k] = $config[$k] } }; [IO.File]::WriteAllText("$CASA\boxbox.json", ($c | ConvertTo-Json -Depth 6), $utf)
  $script:nova = $true; if ($ia) { [IO.File]::WriteAllText("$CASA\ia.json", ($ia | ConvertTo-Json -Depth 6), $utf) }
}
$DEMENTIRA = @{ Use = 'other'; Address = "$SERVE/v1/"; Models = @{ other = 'roteiro' } }
function Roteiro($o, $em = $SERVE) { [void](Invoke-RestMethod "$em/roteiro" -Method Post -Body ([Text.Encoding]::UTF8.GetBytes(($o | ConvertTo-Json -Depth 8))) -ContentType 'application/json') }
function Pedidos($em = $SERVE) { $w = New-Object Net.WebClient; $w.Encoding = [Text.Encoding]::UTF8; @((ConvertFrom-Json $w.DownloadString("$em/pedidos")) | ForEach-Object { $_ }) }
function Servidor($porta) { $p = Start-Process node -ArgumentList "`"$AQUI\ia-de-mentira.mjs`"", $porta, "`"$SAIDA\ia-$porta.jsonl`"" -PassThru -WindowStyle Hidden; if (-not (Espera { try { [void](Invoke-RestMethod "http://127.0.0.1:$porta/pedidos"); $true } catch { $false } } 20)) { throw "a IA de mentira não abriu na porta $porta" }; $p }
# Sem mouse nem teclado, pela árvore de acessibilidade: serve para a tela apagada, que um toque acenderia.
function Manda-Calado($frase) { (Acha '^Mensagem para o Box Box$' 'Edit').E.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($frase); Start-Sleep -Milliseconds 400; (Acha '^Enviar$' 'Button').E.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Diz "mandei sem tocar: $frase" }
$CAMPO = '^Mensagem para o Box Box$'
function Manda($frase) { Frente; [void](Clica $CAMPO 'Edit'); Start-Sleep -Milliseconds 200; [Mao]::Aperta(0x11, 0x41); [Mao]::Escreve($frase); Start-Sleep -Milliseconds 300; $v = (Acha $CAMPO 'Edit').E.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern); if ($v.Current.Value -ne $frase) { Diz "outra janela tomou o teclado, escrevi de novo"; Get-Process wsl, WindowsTerminal -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $PID } | Stop-Process -Force -ErrorAction SilentlyContinue; Frente; $v.SetValue($frase); Start-Sleep -Milliseconds 300 }; [void](Clica '^Enviar$' 'Button'); Diz "mandei: $frase" }
# Há um pedido na tela enquanto este arquivo existe; e a conversa ainda pensa enquanto a IA não devolveu.
# Tudo o que há nas janelas do Box Box, também o que ficou fora da vista por estar mais abaixo na página.
function Ve-Tudo { foreach ($w in @(Janelas)) { try { foreach ($e in $w.FindAll('Subtree', $TUDO)) { try { $c = $e.Current; if ($c.Name -and -not $c.BoundingRectangle.IsEmpty) { [pscustomobject]@{ Nome = $c.Name; Tipo = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''; E = $e } } } catch { } } } catch { } } }
function Aperta-Calado($x) { $x.E.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
# Abre todas as partes dobradas da página, sem mexer no mouse.
function Desdobra { for ($i = 0; $i -lt 25; $i++) { $d = @(Ve-Tudo | Where-Object { $_.Tipo -eq 'Button' -and $_.Nome -match '\. Fechado$' }) | Select-Object -First 1; if (-not $d) { break }; try { Aperta-Calado $d } catch { break }; Start-Sleep -Milliseconds 350 } }
function Monta($cs, $exe, $refs) { New-Item (Split-Path $exe) -ItemType Directory -Force | Out-Null; if (-not (Test-Path $exe)) { Add-Type -Path "$AQUI\$cs" -OutputAssembly $exe -OutputType WindowsApplication -ReferencedAssemblies $refs } }
function Trabalha { (Test-Path "$CASA\passos-no-meio.json") -or @(Pedidos | Where-Object { $_.tipo -ne 'lista' -and -not $_.fim -and -not $_.cortado }).Count -gt 0 -or [bool](Acha '^Parar$' 'Button') }
# O Parar aparece quando a pessoa mexe o mouse.
function Para { $b = Espera { [Mao]::Mexe(); Acha '^Parar$' 'Button' } 8 80; if (-not $b) { throw 'mexi o mouse e o botão Parar não apareceu' }; Foto-Rapida 'parar'; [Mao]::Clica([int]($b.R.X + $b.R.Width / 2), [int]($b.R.Y + $b.R.Height / 2)); Diz 'cliquei em Parar' }
# Espera acabar: sem o botão Parar por 2 segundos seguidos.
function Acaba([int]$seg = 60) { Start-Sleep -Milliseconds 700; $w = [Diagnostics.Stopwatch]::StartNew(); $livre = 0; while ($w.Elapsed.TotalSeconds -lt $seg) { if (Trabalha) { $livre = 0 } else { $livre++; if ($livre -ge 5) { return $true } }; Start-Sleep -Milliseconds 400 }; $false }
function Conversa-Nova { Vai 'talk'; Frente; if (Acha '^Nova conversa$' 'Button') { [void](Clica '^Nova conversa$' 'Button') }; Start-Sleep -Milliseconds 800 }
function Passos { $s = Le-Arquivo "$CASA\passos.json"; if ($s) { @((ConvertFrom-Json $s) | ForEach-Object { $_ }) } }
function Falas($rx) { @(Ve | Where-Object { $_.Nome -match "^Box Box: " -and $_.Nome -match $rx } | ForEach-Object Nome) }
function Tela-Dita { (@(Ve | ForEach-Object Nome) | Select-Object -Unique) -join "`n" }

# ---- o programa que serve de alvo
$ALVO = "$RAIZ\alvo-das-provas"
function Quadro { Get-Process Quadro -ErrorAction SilentlyContinue | Stop-Process -Force; if (-not (Test-Path "$ALVO\Quadro.exe")) { New-Item $ALVO -ItemType Directory -Force | Out-Null; Add-Type -Path "$AQUI\Quadro.cs" -OutputAssembly "$ALVO\Quadro.exe" -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing }; Remove-Item "$ALVO\quadro.txt" -ErrorAction SilentlyContinue; Start-Process "$ALVO\Quadro.exe"; if (-not (Espera { Feito 'abriu' } 15)) { throw 'o quadro não abriu' }; Start-Sleep 1 }
function Feito($rx) { @((Le-Arquivo "$ALVO\quadro.txt") -split "`r`n" | Where-Object { $_ -match $rx }) }
# A resposta de quem confere: só diz que está cumprido quando o que foi feito já aparece na lista de passos ou na tela.
function Cumprido($se, $prova, $estado) { @{ campo = 'cumprido'; se = $se; valor = @{ prova = $prova; pediu = $estado; mostra = $estado; estado = $estado; cumprido = $true } } }
# A última fala de cada lado na conversa aberta, e não o resumo que a lista ao lado mostra.
function Aberta { (@(Ve | Where-Object { $_.R.X -gt 960 -and $_.R.Y -gt 200 -or $_.Nome -match '^Box Box: ' } | ForEach-Object Nome) | Select-Object -Unique) -join "`n" }
function Agente { @(Pedidos | Where-Object { $_.tipo -eq 'agente' }) }
function Sem-Quadro { Get-Process Quadro -ErrorAction SilentlyContinue | Stop-Process -Force }

# ---- o placar. Cada item diz o que olhou; um "não" basta para reprovar.
$PLACAR = New-Object Collections.ArrayList; $script:item = $null
function Confere($oque, $ok, $vi) { $s = $(if ($ok) { 'ok    ' } else { 'FALHA ' }) + $oque + $(if ($vi) { " [$vi]" }); Diz "      $s"; [void]$script:item.Linhas.Add([string]$s); if (-not $ok) { $script:item.Bom = $false } }
function Anota($s) { Diz "      nota: $s"; [void]$script:item.Linhas.Add("nota  $s") }
function Prova($n, $nome, [scriptblock]$faz, [switch]$Segue) { # Segue: continua na mesma pasta do item de antes
  $so = $(if ($env:SO_ESTES) { $env:SO_ESTES } elseif ("$env:MENSAGEM" -match '\[só ([\w ]+)\]') { $matches[1] }); if ($so -and ($so.Trim() -split '[ ,]+') -notcontains "$n") { return }; if ($env:PARTE -and ($env:PARTE -split ' ') -notcontains "$n") { return }
  $script:item = @{ N = $n; Nome = $nome; Bom = $true; Linhas = (New-Object Collections.ArrayList) }; Diz "== $n. $nome"; Get-Process mspaint, notepad, SystemPropertiesPerformance -ErrorAction SilentlyContinue | Stop-Process -Force; $antes = @(Pedidos).Count; if (-not $Segue) { Sem-Quadro; Casa-Nova $DEMENTIRA; Roteiro @{}; Abre 'talk' }
  try { & $faz } catch { Confere "a prova foi até o fim" $false "$($_.Exception.Message) linha $($_.InvocationInfo.ScriptLineNumber)"; try { Foto "$n-parou" } catch { } }
  try { Guarda "$n-ia.json" ((@(Pedidos) | Select-Object -Skip $antes) | ConvertTo-Json -Depth 8) } catch { }
  foreach ($e in @(Get-ChildItem $CASA -Filter 'erro*.txt' -ErrorAction SilentlyContinue)) { Confere 'sem erro escrito pelo programa' $false $e.Name; Move-Item $e.FullName "$SAIDA\$n-$($e.Name)" -Force }
  [void]$PLACAR.Add($script:item); if (-not $script:item.Linhas.Count) { $script:item.Bom = $false }
}
function Fim { $t = foreach ($i in $PLACAR) { "$(if ($i.Bom) { 'PASSOU' } else { 'FALHOU' })`t$($i.N)`t$($i.Nome)"; $i.Linhas | ForEach-Object { "`t$_" } }; Guarda 'resultado.txt' ($t -join "`r`n"); $t | Out-Host; @($PLACAR | Where-Object { -not $_.Bom }).Count }
