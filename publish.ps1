# Publica o NFS MONITOR como executável único (self-contained) para Windows x64.
# Uso: .\publish.ps1
# Importante: feche o NfsMonitor.exe antes de publicar, senão ocorrerá "acesso negado".

$ErrorActionPreference = "Stop"
$projectPath = Join-Path $PSScriptRoot "NfsProcessor.App\NfsProcessor.App.csproj"
$outputDir = Join-Path $PSScriptRoot "publish"
$exePath = Join-Path $outputDir "NfsMonitor.exe"

if (-not (Test-Path $projectPath)) {
    Write-Error "Projeto não encontrado: $projectPath"
}

if (Test-Path $exePath) {
    try {
        $f = [System.IO.File]::OpenWrite($exePath)
        $f.Close()
    } catch {
        Write-Host "ERRO: Feche o NfsMonitor e tente novamente." -ForegroundColor Red
        exit 1
    }
}

Write-Host "Publicando NFS MONITOR (win-x64, self-contained)..."
# Sem PublishSingleFile para evitar "DLL was not found" das DLLs nativas do WPF
dotnet publish $projectPath -c Release -r win-x64 --self-contained true -o $outputDir

Write-Host "Concluído. Saída: $outputDir"
Write-Host "Execute: $outputDir\NfsMonitor.exe"
