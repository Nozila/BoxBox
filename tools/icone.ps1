# Faz o src\cerne.ico, o icone do arquivo do programa. O desenho sai do proprio Cerne.exe (Mark, em src\Strip.cs), entao
# o icone nunca fica diferente do rosto. Compile, rode este script e compile de novo.
param([string]$Preview)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $out = $(if ($Preview) { $Preview } else { Join-Path $root 'src\cerne.ico' })
$p = Start-Process (Join-Path $root 'Cerne.exe') -ArgumentList '--shot', "`"$out`"", $(if ($Preview) { 'icons' } else { 'ico' }), '2' -PassThru -Wait -WindowStyle Hidden; if ($p.ExitCode -ne 0) { throw 'O desenho falhou.' }
