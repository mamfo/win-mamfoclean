<#
.SYNOPSIS
    Compila o mamfo Clean e gera o instalador.

.EXEMPLE
    .\build.ps1                # versão do csproj
    .\build.ps1 -Version 1.2.3 # força a versão (usado em releases)
#>
param(
    [string]$Version = "",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

# ---------------------------------------------------------------- versão
if (-not $Version) {
    [xml]$csproj = Get-Content (Join-Path $root "src\MamfoClean\MamfoClean.csproj")
    $Version = $csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    if (-not $Version) { $Version = "1.0.0" }
}
Write-Host "Versao: $Version" -ForegroundColor Cyan

# -------------------------------------------------------- dotnet publish
$publishDir = Join-Path $root "publish"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

& dotnet publish (Join-Path $root "src\MamfoClean\MamfoClean.csproj") `
    -c $Configuration `
    -r win-x64 `
    --self-contained false `
    -p:PublishSingleFile=true `
    -p:Version=$Version `
    -o $publishDir `
    --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }

$exe = Join-Path $publishDir "MamfoClean.exe"
if (-not (Test-Path $exe)) { throw "MamfoClean.exe nao foi publicado" }
Write-Host "Publicado: $exe" -ForegroundColor Green

# ----------------------------------------------------------- instalador
$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $iscc) {
    $onPath = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
    if ($onPath) { $iscc = $onPath.Source }
}

if (-not $iscc) {
    Write-Warning "Inno Setup 6 nao encontrado. Instale com: winget install JRSoftware.InnoSetup"
    return
}

& $iscc "/DMyAppVersion=$Version" (Join-Path $root "installer\setup.iss")
if ($LASTEXITCODE -ne 0) { throw "ISCC falhou ($LASTEXITCODE)" }

$setup = Join-Path $root "installer\Output\MamfoClean-Setup-$Version.exe"
if (-not (Test-Path $setup)) { throw "Instalador nao gerado: $setup" }

$hash = (Get-FileHash $setup -Algorithm SHA256).Hash
Write-Host "Instalador: $setup" -ForegroundColor Green
Write-Host "SHA256:    $hash"
