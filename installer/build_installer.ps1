$ErrorActionPreference = "Stop"
$instDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $instDir

# 1. Asegurar que CupShowLibre.exe y assets\app.ico esten compilados al dia
& (Join-Path $root "build.ps1")

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$appExe = Join-Path $root "CupShowLibre.exe"
$appIco = Join-Path $root "assets\app.ico"
$srcCs  = Join-Path $instDir "InstallerApp.cs"
$outSetup = Join-Path $root "Instalador_CupShowLibre.exe"

Write-Host "Compilando instalador autocontenido Instalador_CupShowLibre.exe ..."
& $csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    /utf8output `
    "/win32icon:$appIco" `
    "/resource:$appExe,CupShowLibre.exe" `
    "/resource:$appIco,app.ico" `
    "/out:$outSetup" `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    $srcCs

if ($LASTEXITCODE -ne 0) {
    throw "Error compilando el instalador (codigo $LASTEXITCODE)."
}

$info = Get-Item $outSetup
Write-Host "Instalador generado correctamente: $($info.FullName) ($($info.Length) bytes)"
