# Desenha o icone do Cerne (Helice: quatro pas em volta do nucleo) e salva src\cerne.ico.
# Com -Preview arquivo.png faz so uma folha para olhar.
param([string]$Preview)
$ErrorActionPreference = 'Stop'; Add-Type -AssemblyName System.Drawing
function Draw([int]$n) {
    $k = 8; $s = $n * $k; $big = New-Object Drawing.Bitmap $s, $s; $g = [Drawing.Graphics]::FromImage($big); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    # Nos tamanhos pequenos a folga vale pelo menos um ponto inteiro e o nucleo cresce.
    $u = $s / 512.0; $gap = [math]::Max(12 * $u, $k * .5); $blade = 246 * $u - $gap; $hole = $(if ($n -le 24) { 92 } else { 74 }) * $u; $core = $hole - [math]::Max(20 * $u, $k * .8)
    $p = New-Object Drawing.Drawing2D.GraphicsPath; $a = [single]$blade; $l = [single](-$gap - $blade); $r = [single](-$gap)
    $p.AddArc($l, $l, $a, $a, 180, 90); $p.AddLine([single]($l + $a / 2), $l, $r, $l); $p.AddLine($r, $l, $r, [single]($l + $a / 2)); $p.AddArc($l, $l, $a, $a, 0, 180); $p.CloseFigure()
    for ($i = 0; $i -lt 4; $i++) { $g.ResetTransform(); $g.TranslateTransform($s / 2, $s / 2); $g.RotateTransform(90 * $i); $c = if ($i % 2) { '#4C9BFF' } else { '#1F5BFF' }; $b = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($c)); $g.FillPath($b, $p); $b.Dispose() }
    $g.ResetTransform(); $g.TranslateTransform($s / 2, $s / 2); $g.CompositingMode = 'SourceCopy'; $g.SmoothingMode = 'None'; $g.FillEllipse([Drawing.Brushes]::Transparent, [single]-$hole, [single]-$hole, [single](2 * $hole), [single](2 * $hole))
    $g.CompositingMode = 'SourceOver'; $g.SmoothingMode = 'AntiAlias'; $b = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#FF6A2B')); $g.FillEllipse($b, [single]-$core, [single]-$core, [single](2 * $core), [single](2 * $core)); $g.Dispose()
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
