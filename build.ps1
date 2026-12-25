$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
$outExe = Join-Path $root "SteamAccountSwitcher.exe"
$iconPath = Join-Path $root "icons\app.ico"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "csc.exe non trovato in $csc"
}

$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll"
)

if (-not (Test-Path $iconPath)) {
    Write-Host "Compilazione iniziale per generare app.ico..."
    $args1 = @("/target:winexe", "/platform:anycpu", "/optimize+", "/out:$outExe") + $refs + $sources
    & $csc $args1
    if ($LASTEXITCODE -ne 0) { throw "Compilazione fallita (exit $LASTEXITCODE)" }

    $proc = Start-Process -FilePath $outExe -ArgumentList "--make-icon" -Wait -PassThru
    if (-not (Test-Path $iconPath)) {
        throw "Generazione app.ico fallita."
    }
}

Write-Host "Compilazione SteamAccountSwitcher.exe con icona..."
$args2 = @("/target:winexe", "/platform:anycpu", "/optimize+", "/win32icon:$iconPath", "/out:$outExe") + $refs + $sources
& $csc $args2
if ($LASTEXITCODE -ne 0) { throw "Compilazione fallita (exit $LASTEXITCODE)" }

Write-Host "Build completata: $outExe"
Get-Item $outExe | Select-Object FullName, Length, LastWriteTime
