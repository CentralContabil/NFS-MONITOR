# Gera o instalador NFS-e Processor
# 1. Publica o app
# 2. Executa Inno Setup para criar NfsProcessor-Setup.exe
#
# Pré-requisito: Inno Setup 6 instalado
#   Download: https://jrsoftware.org/isdl.php

$ErrorActionPreference = "Stop"
$scriptRoot = $PSScriptRoot

# Fechar app antes de publicar
$exePath = Join-Path $scriptRoot "publish\NfsMonitor.exe"
if (Test-Path $exePath) {
    try {
        $f = [System.IO.File]::OpenWrite($exePath)
        $f.Close()
    } catch {
        Write-Host "ERRO: Feche o NfsMonitor.exe e tente novamente." -ForegroundColor Red
        exit 1
    }
}

Write-Host "=== Etapa 1: Publicando aplicativo ===" -ForegroundColor Cyan
& "$scriptRoot\publish.ps1"

Write-Host "`n=== Etapa 2: Gerando imagens do wizard ===" -ForegroundColor Cyan
& "$scriptRoot\installer\create-wizard-images.ps1"

Write-Host "`n=== Etapa 3: Gerando instalador ===" -ForegroundColor Cyan

$isccPaths = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 5\ISCC.exe"
)

$iscc = $null
foreach ($p in $isccPaths) {
    if (Test-Path $p) {
        $iscc = $p
        break
    }
}

if (-not $iscc) {
    Write-Host "ERRO: Inno Setup nao encontrado." -ForegroundColor Red
    Write-Host "Instale em: https://jrsoftware.org/isdl.php" -ForegroundColor Yellow
    exit 1
}

$issFile = Join-Path $scriptRoot "installer\NfsProcessor.iss"
if (-not (Test-Path $issFile)) {
    Write-Host "ERRO: Arquivo $issFile nao encontrado." -ForegroundColor Red
    exit 1
}

New-Item -ItemType Directory -Path (Join-Path $scriptRoot "dist") -Force | Out-Null

& $iscc $issFile
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERRO: Falha ao gerar instalador." -ForegroundColor Red
    exit 1
}

$setupPath = Join-Path $scriptRoot "dist\NfsMonitor-Setup.exe"
Write-Host "`nConcluido! Instalador gerado:" -ForegroundColor Green
Write-Host "  $setupPath" -ForegroundColor White
Write-Host "`nDistribua este arquivo para outros usuarios testarem." -ForegroundColor Cyan
Write-Host "Instalacao requer privilegios de administrador." -ForegroundColor Cyan
