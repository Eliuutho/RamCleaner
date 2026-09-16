# build.ps1 - compila los exes (con icono y version) y genera el instalador con Inno Setup.
# Ejecutar desde cualquier carpeta:
#   powershell -NoProfile -ExecutionPolicy Bypass -File installer\build.ps1
# Resultado: build\RamCleanerTray.exe, build\CpuWatch.exe, installer\Output\RamCleaner-Setup.exe
# La version se toma de AppInfo.Version en RamCleanerTray.cs (unica fuente de verdad).
$ErrorActionPreference = 'Stop'

$here = $PSScriptRoot
$root = Split-Path -Parent $here
$build = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $build | Out-Null

$m = Select-String -Path (Join-Path $root 'RamCleanerTray.cs') -Pattern 'Version\s*=\s*"([0-9]+\.[0-9]+\.[0-9]+)"' | Select-Object -First 1
if (-not $m) { throw 'No se encontro AppInfo.Version en RamCleanerTray.cs' }
$version = $m.Matches[0].Groups[1].Value
Write-Host ">> Version $version"

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'No se encontro csc.exe (.NET Framework 4).' }

$ico = Join-Path $here 'RamCleaner.ico'
if (-not (Test-Path $ico)) { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'make-assets.ps1') }

Write-Host '>> Compilando RamCleanerTray.exe'
& $csc /nologo /optimize /codepage:65001 /target:winexe `
    /win32manifest:"$root\app.manifest" /win32icon:"$ico" `
    /out:"$build\RamCleanerTray.exe" "$root\RamCleanerTray.cs"
if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion de RamCleanerTray.exe' }

Write-Host '>> Compilando CpuWatch.exe'
& $csc /nologo /optimize /codepage:65001 /target:winexe `
    /win32icon:"$ico" /out:"$build\CpuWatch.exe" "$root\CpuWatch.cs"
if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion de CpuWatch.exe' }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'No se encontro Inno Setup 6 (ISCC.exe). Instalalo con: winget install JRSoftware.InnoSetup' }

Write-Host '>> Generando instalador'
& $iscc /Q "/DMyAppVersion=$version" (Join-Path $here 'RamCleaner.iss')
if ($LASTEXITCODE -ne 0) { throw 'Fallo Inno Setup' }

Get-ChildItem (Join-Path $here 'Output') -Filter '*.exe' | ForEach-Object {
    Write-Host ("OK  {0}  ({1:N0} KB)" -f $_.FullName, ($_.Length / 1KB))
}
