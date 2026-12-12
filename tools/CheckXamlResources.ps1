# Verifica que todas as chaves usadas (StaticResource/DynamicResource) existem
# em algum ficheiro XAML do projeto.
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\src\MamfoClean")).Path

$defined = New-Object System.Collections.Generic.HashSet[string]([StringComparer]::Ordinal)
$used = @{}   # chave -> lista de "ficheiro(linha)"

Get-ChildItem $root -Recurse -Include *.xaml | ForEach-Object {
    $file = $_.FullName
    $rel = $file.Substring($root.Length + 1)
    $lineNo = 0
    foreach ($line in (Get-Content $file)) {
        $lineNo++
        foreach ($m in [regex]::Matches($line, 'x:Key="([^"]+)"')) {
            [void]$defined.Add($m.Groups[1].Value)
        }
        foreach ($m in [regex]::Matches($line, '(?:StaticResource|DynamicResource)\s+([A-Za-z0-9_.]+)')) {
            $k = $m.Groups[1].Value
            if (-not $used.ContainsKey($k)) { $used[$k] = @() }
            $used[$k] += "$rel`:$lineNo"
        }
    }
}

$missing = $used.Keys | Where-Object { -not $defined.Contains($_) } | Sort-Object
if ($missing) {
    Write-Output "CHAVES EM FALTA:"
    foreach ($k in $missing) {
        Write-Output ("  {0}  usado em: {1}" -f $k, ($used[$k] -join ", "))
    }
} else {
    Write-Output "OK: todas as chaves de recurso existem."
}

Write-Output ""
Write-Output ("definidas: {0} | usadas: {1}" -f $defined.Count, $used.Count)

# ------------------------------------------------------------------ C#
$csUsed = @{}
Get-ChildItem $root -Recurse -Include *.cs | ForEach-Object {
    $file = $_.FullName
    $rel = $file.Substring($root.Length + 1)
    $lineNo = 0
    foreach ($line in (Get-Content $file)) {
        $lineNo++
        foreach ($m in [regex]::Matches($line, 'App\.Lf?\("([^"]+)"')) {
            $k = $m.Groups[1].Value
            if (-not $csUsed.ContainsKey($k)) { $csUsed[$k] = @() }
            $csUsed[$k] += "$rel`:$lineNo"
        }
    }
}

$csMissing = $csUsed.Keys | Where-Object { -not $defined.Contains($_) } | Sort-Object
if ($csMissing) {
    Write-Output ""
    Write-Output "CHAVES C# EM FALTA:"
    foreach ($k in $csMissing) {
        Write-Output ("  {0}  usado em: {1}" -f $k, ($csUsed[$k] -join ", "))
    }
} else {
    Write-Output ""
    Write-Output "OK: todas as chaves usadas no C# existem."
}
