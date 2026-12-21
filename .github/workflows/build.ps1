$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "No se encontro csc.exe de .NET Framework 4.x en Windows."
}

# 1. Generar icono propio CupShowLibre.ico (libre de derechos)
$assetsDir = Join-Path $root "assets"
New-Item -ItemType Directory -Force -Path $assetsDir | Out-Null
$icoPath = Join-Path $assetsDir "app.ico"

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(64, 64)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.Clear([System.Drawing.Color]::Transparent)
$bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(120, 53, 15))
$g.FillEllipse($bgBrush, 2, 2, 60, 60)
$rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::Gold, 3)
$g.DrawEllipse($rimPen, 4, 4, 56, 56)
$innerBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 248, 225))
$g.FillEllipse($innerBrush, 12, 12, 40, 40)
$font = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
$txtBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(180, 83, 9))
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = [System.Drawing.StringAlignment]::Center
$sf.LineAlignment = [System.Drawing.StringAlignment]::Center
$g.DrawString("CS", $font, $txtBrush, (New-Object System.Drawing.RectangleF(8, 10, 48, 46)), $sf)
$g.Dispose()

# Guardar icono formato PNG-en-ICO (compatible Windows Vista/7/10/11)
$pngStream = New-Object System.IO.MemoryStream
$bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()
$pngStream.Dispose()
$bmp.Dispose()

$icoStream = New-Object System.IO.FileStream($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($icoStream)
$bw.Write([uint16]0) # Reserved
$bw.Write([uint16]1) # Icon type
$bw.Write([uint16]1) # 1 image
$bw.Write([byte]64)  # Width
$bw.Write([byte]64)  # Height
$bw.Write([byte]0)   # Color count
$bw.Write([byte]0)   # Reserved
$bw.Write([uint16]1) # Planes
$bw.Write([uint16]32)# BitCount
$bw.Write([uint32]$pngBytes.Length)
$bw.Write([uint32]22)# Offset (6 + 16)
$bw.Write($pngBytes)
$bw.Close()
$icoStream.Close()

# 2. Compilar CupShowLibre.exe
$outExe = Join-Path $root "CupShowLibre.exe"
$srcFiles = Get-ChildItem (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

Write-Host "Compilando CupShowLibre.exe con $csc ..."
& $csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    /utf8output `
    "/win32icon:$icoPath" `
    "/out:$outExe" `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Xml.dll `
    $srcFiles

if ($LASTEXITCODE -ne 0) {
    throw "Error de compilacion (codigo $LASTEXITCODE)."
}

$info = Get-Item $outExe
Write-Host "Compilacion exitosa: $($info.FullName) ($($info.Length) bytes)"
