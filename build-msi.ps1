# Gera o instalador MSI do NFS-e Processor
# 1. Publica o app
# 2. Compila o projeto WiX para gerar NfsProcessor.Installer.msi
#
# Pré-requisito: WiX Toolset v6 (via NuGet, já referenciado no projeto)

$ErrorActionPreference = "Stop"
$scriptRoot = $PSScriptRoot

# Pasta de saída (criada no início para sempre existir)
New-Item -ItemType Directory -Path (Join-Path $scriptRoot "dist") -Force | Out-Null

# Fechar app antes de publicar
$exePath = Join-Path $scriptRoot "publish\NfsProcessor.App.exe"
if (Test-Path $exePath) {
    try {
        $f = [System.IO.File]::OpenWrite($exePath)
        $f.Close()
    } catch {
        Write-Host "ERRO: Feche o NfsProcessor.App.exe e tente novamente." -ForegroundColor Red
        exit 1
    }
}

Write-Host "=== Etapa 1: Publicando aplicativo ===" -ForegroundColor Cyan
& "$scriptRoot\publish.ps1"

Write-Host "`n=== Etapa 2: Gerando MSI (pode demorar alguns minutos) ===" -ForegroundColor Cyan
dotnet build (Join-Path $scriptRoot "NfsProcessor.Installer\NfsProcessor.Installer.wixproj") -c Release

if ($LASTEXITCODE -ne 0) {
    Write-Host "ERRO: Falha ao gerar MSI." -ForegroundColor Red
    exit 1
}

# WiX SDK coloca o MSI em obj\[Platform]\[Configuration]\
$msiSource = Join-Path $scriptRoot "NfsProcessor.Installer\obj\x64\Release\NfsProcessor.Installer.msi"
$altPath = Join-Path $scriptRoot "NfsProcessor.Installer\obj\x64\Debug\NfsProcessor.Installer.msi"

$msiPath = $null
foreach ($p in @($msiSource, $altPath)) {
    if (Test-Path $p) {
        $msiPath = $p
        break
    }
}

if (-not $msiPath) {
    # Buscar recursivamente
    $found = Get-ChildItem -Path (Join-Path $scriptRoot "NfsProcessor.Installer") -Filter "*.msi" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $msiPath = $found.FullName }
}

if (-not $msiPath) {
    Write-Host "ERRO: MSI nao encontrado apos o build." -ForegroundColor Red
    Write-Host "Procurou em: obj\x64\Release\ e obj\x64\Debug\" -ForegroundColor Yellow
    exit 1
}

$destPath = Join-Path $scriptRoot "dist\NfsProcessor-1.0.0.msi"
Copy-Item $msiPath $destPath -Force

Write-Host "`nConcluido! Instalador MSI gerado:" -ForegroundColor Green
Write-Host "  $destPath" -ForegroundColor White
Write-Host "`nInstalacao por usuario (perUser, nao requer admin)." -ForegroundColor Cyan
Write-Host "Arquivos em: %LocalAppData%\NFS-e Processor" -ForegroundColor Cyan
