# Gera imagens do wizard do instalador (banner lateral e logo pequeno)
Add-Type -AssemblyName System.Drawing

$scriptRoot = $PSScriptRoot

# Cor principal: azul #1976D2
$blue = [System.Drawing.Color]::FromArgb(255, 25, 118, 210)
$white = [System.Drawing.Color]::FromArgb(255, 255, 255, 255)

# 1. Banner lateral (164x314) - usado nas telas Bem-vindo e Concluído
$w = 164
$h = 314
$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic

# Fundo gradiente azul (escuro -> claro)
$rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
$brush = New-Object System.Drawing.SolidBrush($blue)
$g.FillRectangle($brush, $rect)
$brush.Dispose()

# Logo e textos - tamanhos e posições ajustados para não cortar (margens 12px)
$brushWhite = New-Object System.Drawing.SolidBrush($white)
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = [System.Drawing.StringAlignment]::Center
$sf.LineAlignment = [System.Drawing.StringAlignment]::Center
# "NFS" - fonte menor (48pt) com margem superior
$font = New-Object System.Drawing.Font("Segoe UI", 48, [System.Drawing.FontStyle]::Bold)
$rectF = New-Object System.Drawing.RectangleF(0, 12, $w, 75)
$g.DrawString("NFS", $font, $brushWhite, $rectF, $sf)
$font.Dispose()

# "MONITOR"
$font = New-Object System.Drawing.Font("Segoe UI", 22, [System.Drawing.FontStyle]::Regular)
$rectF = New-Object System.Drawing.RectangleF(0, 92, $w, 45)
$g.DrawString("MONITOR", $font, $brushWhite, $rectF, $sf)
$font.Dispose()

# Parte inferior: logo da empresa ou texto "Portal Nacional"
# Ordem: splash_logo.png na raiz, logo.* em installer/
$projectRoot = Split-Path $scriptRoot -Parent
$logoCandidates = @(
    (Join-Path $projectRoot "splash_logo.png"),
    (Join-Path $scriptRoot "logo.png"),
    (Join-Path $scriptRoot "logo.bmp"),
    (Join-Path $scriptRoot "logo.jpg")
)
$logoFile = $null
foreach ($p in $logoCandidates) {
    if (Test-Path $p) { $logoFile = $p; break }
}
if ($logoFile) {
    try {
        $logo = [System.Drawing.Image]::FromFile($logoFile)
        $origW = $logo.Width
        $origH = $logo.Height
        $maxW = 123
        $maxH = 105
        $scale = [Math]::Min($maxW / $origW, $maxH / $origH)
        $logoW = [int]($origW * $scale)
        $logoH = [int]($origH * $scale)
        $logoX = ($w - $logoW) / 2
        $logoY = $h - $logoH - 63
        $g.DrawImage($logo, $logoX, $logoY, $logoW, $logoH)
        $logo.Dispose()
        $sfText = New-Object System.Drawing.StringFormat
        $sfText.Alignment = [System.Drawing.StringAlignment]::Center
        $sfText.LineAlignment = [System.Drawing.StringAlignment]::Center
        $sfText.FormatFlags = [System.Drawing.StringFormatFlags]::NoWrap
        $fontText = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Regular)
        $rectText = New-Object System.Drawing.RectangleF(4, ($logoY + $logoH + 14), ($w - 8), 26)
        $g.DrawString("TI CENTRAL CONTABIL", $fontText, $brushWhite, $rectText, $sfText)
        $fontText.Dispose()
        Write-Host "Logo da empresa inserida (proporção preservada): $logoFile" -ForegroundColor Green
    } catch {
        $font = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Regular)
        $rectF = New-Object System.Drawing.RectangleF(4, 260, ($w - 8), 45)
        $g.DrawString("TI CENTRAL CONTABIL", $font, $brushWhite, $rectF, $sf)
        $font.Dispose()
    }
} else {
    $font = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Regular)
    $rectF = New-Object System.Drawing.RectangleF(4, 260, ($w - 8), 45)
    $g.DrawString("TI CENTRAL CONTABIL", $font, $brushWhite, $rectF, $sf)
    $font.Dispose()
}

$brushWhite.Dispose()

$outPath = Join-Path $scriptRoot "WizardImage.bmp"
$bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Bmp)
$bmp.Dispose()
$g.Dispose()
Write-Host "Banner criado: $outPath" -ForegroundColor Green

# 2. Logo pequeno (55x58) - canto superior direito
$w2 = 55
$h2 = 58
$bmp2 = New-Object System.Drawing.Bitmap($w2, $h2)
$g2 = [System.Drawing.Graphics]::FromImage($bmp2)
$g2.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g2.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit

$brush2 = New-Object System.Drawing.SolidBrush($blue)
$g2.FillRectangle($brush2, 0, 0, $w2, $h2)
$brush2.Dispose()

$font2 = New-Object System.Drawing.Font("Segoe UI", 24, [System.Drawing.FontStyle]::Bold)
$brushWhite2 = New-Object System.Drawing.SolidBrush($white)
$sf2 = New-Object System.Drawing.StringFormat
$sf2.Alignment = [System.Drawing.StringAlignment]::Center
$sf2.LineAlignment = [System.Drawing.StringAlignment]::Center
$rectF2 = New-Object System.Drawing.RectangleF(0, 0, $w2, $h2)
$g2.DrawString("N", $font2, $brushWhite2, $rectF2, $sf2)

$font2.Dispose()
$brushWhite2.Dispose()

$outPath2 = Join-Path $scriptRoot "WizardSmallImage.bmp"
$bmp2.Save($outPath2, [System.Drawing.Imaging.ImageFormat]::Bmp)
$bmp2.Dispose()
$g2.Dispose()
Write-Host "Logo pequeno criado: $outPath2" -ForegroundColor Green
Write-Host "Imagens prontas para o instalador." -ForegroundColor Cyan
