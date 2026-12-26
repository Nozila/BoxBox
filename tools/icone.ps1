# Desenha o icone do Cerne (Arco na paleta Lima: um anel aberto, que tambem e a letra C, com a cabeca do assistente dentro) e salva src\cerne.ico.
# Com -Preview arquivo.png faz so uma folha para olhar. As medidas sao as de src\Form.cs.
param([string]$Preview)
$ErrorActionPreference = 'Stop'; Add-Type -AssemblyName System.Drawing
function Color([string]$h) { [Drawing.ColorTranslator]::FromHtml($h) }
function Draw([int]$n) {
    $k = 8; $s = $n * $k; $big = New-Object Drawing.Bitmap $s, $s; $g = [Drawing.Graphics]::FromImage($big); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $u = $s / 512.0; $g.TranslateTransform($s / 2, $s / 2)
    # Nos tamanhos pequenos o anel engrossa, a cabeca encolhe para sobrar folga, e os olhos crescem.
    $small = $n -le 32; $thick = $(if ($small) { 78 } else { 64 }) * $u; $mid = 250 * $u - $thick / 2; $core = $(if ($small) { 150 } else { 158 }) * $u
    $box = New-Object Drawing.RectangleF ([single](-256 * $u)), ([single](-256 * $u)), ([single](512 * $u)), ([single](512 * $u)); $b = New-Object Drawing.Drawing2D.LinearGradientBrush $box, (Color '#E2FF5C'), (Color '#A9CC22'), 90
    $pen = New-Object Drawing.Pen $b, ([single]$thick); $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $g.DrawArc($pen, [single]-$mid, [single]-$mid, [single](2 * $mid), [single](2 * $mid), 40, 280); $pen.Dispose(); $b.Dispose()
    $b = New-Object Drawing.Drawing2D.LinearGradientBrush $box, (Color '#23271A'), (Color '#0C0E08'), 90; $g.FillEllipse($b, [single]-$core, [single]-$core, [single](2 * $core), [single](2 * $core)); $b.Dispose()
    $w = [single]($(if ($small) { 62 } else { 50 }) * $u); $h = [single]($(if ($small) { 134 } else { 112 }) * $u); $apart = $(if ($small) { 58 } else { 55 }) * $u; $e = New-Object Drawing.RectangleF 0, ([single](-$h / 2 - 4 * $u)), 1, $h
    $b = New-Object Drawing.Drawing2D.LinearGradientBrush $e, (Color '#F7FFD0'), (Color '#D8F75A'), 90; $b.WrapMode = 'TileFlipXY'
    foreach ($i in -1, 1) { $q = New-Object Drawing.Drawing2D.GraphicsPath; $x = [single]($i * $apart - $w / 2); $q.AddArc($x, $e.Y, $w, $w, 180, 180); $q.AddArc($x, [single]($e.Y + $h - $w), $w, $w, 0, 180); $q.CloseFigure(); $g.FillPath($b, $q); $q.Dispose() }; $b.Dispose(); $g.Dispose()
    $out = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($out); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $w = New-Object Drawing.Imaging.ImageAttributes; $w.SetWrapMode('TileFlipXY')
    $g.DrawImage($big, (New-Object Drawing.Rectangle 0, 0, $n, $n), 0, 0, $s, $s, 'Pixel', $w); $g.Dispose(); $big.Dispose(); $out
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
if ($Preview) {
    $sheet = New-Object Drawing.Bitmap 1160, 660; $g = [Drawing.Graphics]::FromImage($sheet); $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'; $y = 0
    foreach ($back in '#1C1C20', '#F0F0F3') { $g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($back))), 0, $y, 1160, 330); $x = 20; foreach ($n in $sizes) { $i = Draw $n; $g.DrawImage($i, $x, $y + 20, $n, $n); $x += $n + 16 }; $x = 20; foreach ($n in 16, 20, 24) { $i = Draw $n; $g.DrawImage($i, $x, $y + 180, 6 * $n, 6 * $n); $x += 6 * $n + 24 }; $y += 330 }
    $sheet.Save($Preview); return
}
$png = foreach ($n in $sizes) { $m = New-Object IO.MemoryStream; (Draw $n).Save($m, [Drawing.Imaging.ImageFormat]::Png); , $m.ToArray() }
$f = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $f; $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count); $at = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $d = [byte]($sizes[$i] % 256); $w.Write($d); $w.Write($d); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$png[$i].Length); $w.Write([uint32]$at); $at += $png[$i].Length }
foreach ($b in $png) { $w.Write($b) }; [IO.File]::WriteAllBytes((Join-Path (Split-Path $PSScriptRoot) 'src\cerne.ico'), $f.ToArray())
