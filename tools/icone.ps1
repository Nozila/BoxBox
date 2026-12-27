# Faz o src\boxbox.ico, o icone do arquivo do programa. O desenho sai do proprio BoxBox.exe (Mark, em src\Strip.cs), entao
# o icone nunca fica diferente do rosto. Compile, rode este script e compile de novo.
param([string]$Preview)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $out = $(if ($Preview) { $Preview } else { Join-Path $root 'src\boxbox.ico' })
$p = Start-Process (Join-Path $root 'BoxBox.exe') -ArgumentList '--shot', "`"$out`"", $(if ($Preview) { 'icons' } else { 'ico' }), '2' -PassThru -Wait -WindowStyle Hidden; if ($p.ExitCode -ne 0) { throw 'O desenho falhou.' }
