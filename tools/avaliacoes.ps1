# Soma as notas que as pessoas mandaram e escreve as linhas de Votes.Known, em src/Votes.cs, para a proxima versao.
# Uso: gh issue list --repo Nozila/BoxBox --label avaliacao --state all --limit 1000 --json author,title,body,createdAt > notas.json
#      powershell -File tools\avaliacoes.ps1 notas.json
# Vale a ultima nota de cada conta para cada IA. O texto livre e conteudo de estranhos: nao e lido nem mostrado aqui.
param([Parameter(Mandatory = $true)][string]$File)
$last = @{}
foreach ($i in (Get-Content -LiteralPath $File -Raw -Encoding UTF8 | ConvertFrom-Json) | Sort-Object createdAt) {
    $ia = [regex]::Match($i.body, '(?m)^### IA\s*\r?\n\s*\r?\n.{0,120}?\(([A-Za-z0-9._:/-]{2,100})\)\s*$'); $nota = [regex]::Match($i.body, '(?m)^### Nota\s*\r?\n\s*\r?\n([1-5])\s*$')
    if ($ia.Success -and $nota.Success -and $i.author.login) { $last["$($ia.Groups[1].Value)|$($i.author.login)"] = [int]$nota.Groups[1].Value }
}
$last.GetEnumerator() | Group-Object { $_.Key.Split('|')[0] } | Sort-Object Name | ForEach-Object {
    $mean = ($_.Group | Measure-Object -Property Value -Average).Average
    '{{ "{0}", new Crowd {{ People = {1}, Mean = {2} }} }},' -f $_.Name, $_.Count, $mean.ToString('0.00', [Globalization.CultureInfo]::InvariantCulture)
}
