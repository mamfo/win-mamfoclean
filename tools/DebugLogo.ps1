$ErrorActionPreference = "Stop"
. { }
# Reutiliza as funcoes do gerador
$src = Get-Content (Join-Path $PSScriptRoot "MakeLogoAssets.ps1") -Raw
# Extrai apenas as funcoes (corta a parte de execucao)
$cut = $src.IndexOf("$icoPath =")
if ($cut -lt 0) { $cut = $src.IndexOf("$outDir = Join-Path") }
$funcs = $src.Substring(0, $src.IndexOf("function Render-Logo"))
$render = $src.Substring($src.IndexOf("function Render-Logo"), $src.IndexOf("function New-Ico") - $src.IndexOf("function Render-Logo"))
$icoFn = $src.Substring($src.IndexOf("function New-Ico"), $src.IndexOf("$icoPath =") - $src.IndexOf("function New-Ico"))
Invoke-Expression ($funcs + $render)

$data = Render-Logo 64
Write-Output ("tipo: {0}" -f $data.GetType().FullName)
Write-Output ("comprimento: {0}" -f $data.Length)
