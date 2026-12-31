# Câmeras e rede, com uma câmera que gira, uma que só manda foto, e ninguém de verdade em volta.
Abre 'cams'; Moldura; Volta-A 'cams'; Foto 'casa-vazia'
function Poe-Camera($nome, $onde) { $x = Acho '^Colocar uma câmera$' 'Button'; if ($x) { [void](Toca $x); [void](Assenta) }; foreach ($c in @('^Nome da câmera$', $nome), @('^Endereço da câmera$', $onde)) { $x = Acho $c[0] 'Edit'; if (-not $x) { Vale "[cams] o campo $($c[0]) existe" $false; return }; Traz $x; [Mao]::Clica([int]($x.R.X + 60), [int]($x.R.Y + $x.R.Height / 2)); [Mao]::Aperta(0x11, 0x41); [Mao]::Escreve($c[1]) }; [void](Toca (Acho '^Conferir e colocar$' 'Button')); $ok = Espera { (Le-Arquivo "$CASA\cameras.json") -match $nome } 25; [void](Assenta 1500 9000); Foto "casa-pos-$nome"; Vale "[cams] a câmera $nome entrou na lista" ([bool]$ok) }
Poe-Camera 'Portao' '127.0.0.2'; Poe-Camera 'Quintal' 'http://127.0.0.1:8081/foto.jpg'
Percorre 'cams' 3 13; Percorre 'net' 2 7
