# Gera app.ico moderno e elegante para NFS-e Processor
# Design: circulo azul solido, "N" branca plana (sem efeito 3D)
Add-Type -AssemblyName System.Drawing

$size = 256
$bmp = New-Object System.Drawing.Bitmap($size, $size)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

# Circulo azul solido - azul vibrante (#1976D2)
$brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 25, 118, 210))
$g.FillEllipse($brush, 0, 0, $size, $size)

# "N" branca plana, centralizada - sem sombra/3D
$font = New-Object System.Drawing.Font("Segoe UI", 140, [System.Drawing.FontStyle]::Bold)
$brushWhite = [System.Drawing.Brushes]::White
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = [System.Drawing.StringAlignment]::Center
$sf.LineAlignment = [System.Drawing.StringAlignment]::Center
$rectF = New-Object System.Drawing.RectangleF(0, 0, $size, $size)
$g.DrawString("N", $font, $brushWhite, $rectF, $sf)

$brush.Dispose()
$font.Dispose()

$hIcon = $bmp.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($hIcon)
$clone = [System.Drawing.Icon]::new($icon, $size, $size)
$outPath = Join-Path $PSScriptRoot "app.ico"
$fs = [System.IO.File]::Create($outPath)
$clone.Save($fs)
$fs.Close()
$clone.Dispose()
$icon.Dispose()
$bmp.Dispose()

Write-Host "Icone moderno criado: $outPath" -ForegroundColor Green
