# make-assets.ps1 - genera el icono (RamCleaner.ico) y las imagenes del asistente
# (assets\wizard-*.bmp) con System.Drawing. No necesita herramientas externas.
# Ejecutar:  powershell -NoProfile -ExecutionPolicy Bypass -File installer\make-assets.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$here   = $PSScriptRoot
$assets = Join-Path $here 'assets'
New-Item -ItemType Directory -Force -Path $assets | Out-Null

# version desde AppInfo.Version (misma fuente que build.ps1)
$verMatch = Select-String -Path (Join-Path (Split-Path -Parent $here) 'RamCleanerTray.cs') -Pattern 'Version\s*=\s*"([0-9]+\.[0-9]+\.[0-9]+)"' | Select-Object -First 1
$version = if ($verMatch) { $verMatch.Matches[0].Groups[1].Value } else { '0.0.0' }

$colBg1    = [System.Drawing.Color]::FromArgb(62, 62, 62)
$colBg2    = [System.Drawing.Color]::FromArgb(24, 24, 24)
$colAccent = [System.Drawing.Color]::FromArgb(67, 183, 224)   # #43B7E0
$colText   = [System.Drawing.Color]::White

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# ---------- icono ----------
function Draw-IconBitmap([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [Math]::Max(0.5, $s * 0.03)
    $radius = [Math]::Max(2, $s * 0.22)
    $path = New-RoundedPath $pad $pad ($s - 2 * $pad) ($s - 2 * $pad) $radius
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point 0, $s), $colBg1, $colBg2)
    $g.FillPath($brush, $path)
    $pen = New-Object System.Drawing.Pen $colAccent, ([Math]::Max(1, $s / 20))
    $g.DrawPath($pen, $path)

    # barra de "uso" en la parte inferior
    $barH = [Math]::Max(1.5, $s * 0.1)
    $barY = $s - $pad - $radius * 0.55 - $barH
    $barX = $s * 0.2
    $barBg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 255, 255, 255))
    $g.FillRectangle($barBg, $barX, $barY, $s - 2 * $barX, $barH)
    $g.FillRectangle((New-Object System.Drawing.SolidBrush $colAccent), $barX, $barY, ($s - 2 * $barX) * 0.62, $barH)

    $text = if ($s -ge 32) { 'RAM' } else { 'R' }
    $size = if ($s -ge 32) { $s * 0.36 } else { $s * 0.62 }
    $font = New-Object System.Drawing.Font 'Segoe UI', $size, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $rect = New-Object System.Drawing.RectangleF 0, ($s * -0.08), $s, $s
    $g.DrawString($text, $font, (New-Object System.Drawing.SolidBrush $colText), $rect, $sf)

    $g.Dispose()
    return $bmp
}

# Entrada ICO en formato DIB clasico (BGRA 32 bpp + mascara AND), compatible con csc /win32icon
function Get-IconDib([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width; $h = $bmp.Height
    $rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $stride = $data.Stride
    $raw = New-Object byte[] ($stride * $h)
    [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $raw, 0, $raw.Length)
    $bmp.UnlockBits($data)

    $maskStride = [int](([Math]::Ceiling($w / 8.0) + 3) -band -bnot 3)
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    $bw.Write([UInt32]40); $bw.Write([Int32]$w); $bw.Write([Int32]($h * 2))
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]0)
    $bw.Write([UInt32]($w * $h * 4 + $maskStride * $h))
    $bw.Write([Int32]0); $bw.Write([Int32]0); $bw.Write([UInt32]0); $bw.Write([UInt32]0)
    for ($y = $h - 1; $y -ge 0; $y--) { $bw.Write($raw, $y * $stride, $w * 4) }   # filas de abajo hacia arriba
    $mask = New-Object byte[] ($maskStride * $h)                                  # mascara AND vacia (usa alfa)
    $bw.Write($mask, 0, $mask.Length)
    $bw.Flush()
    # la coma evita que PowerShell desenrolle el byte[] al devolverlo
    return ,$ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$entries = New-Object System.Collections.ArrayList
foreach ($s in $sizes) {
    $b = Draw-IconBitmap $s
    [void]$entries.Add(@{ Size = $s; Data = (Get-IconDib $b) })
    $b.Dispose()
}
$icoPath = Join-Path $here 'RamCleaner.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($e in $entries) {
    $dim = if ($e.Size -ge 256) { 0 } else { $e.Size }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$e.Data.Length); $bw.Write([UInt32]$offset)
    $offset += $e.Data.Length
}
# sobrecarga explicita Write(byte[], int, int): con Write($bytes) PowerShell escribia 1 solo byte
foreach ($e in $entries) { [byte[]]$d = $e.Data; $bw.Write($d, 0, $d.Length) }
$bw.Close(); $fs.Close()
$icoLen = (Get-Item $icoPath).Length
if ($icoLen -lt 100000) { throw "RamCleaner.ico salio demasiado pequeno ($icoLen bytes): el ICO esta corrupto" }
Write-Host "OK  $icoPath ($($entries.Count) tamanos, $icoLen bytes)"

# ---------- imagenes del asistente ----------
function Save-Bmp24([System.Drawing.Bitmap]$src, [string]$path) {
    $out = New-Object System.Drawing.Bitmap $src.Width, $src.Height, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($out)
    $g.DrawImage($src, 0, 0, $src.Width, $src.Height)
    $g.Dispose()
    $out.Save($path, [System.Drawing.Imaging.ImageFormat]::Bmp)
    $out.Dispose()
}

function Draw-WizardImage([int]$w, [int]$h) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'ClearTypeGridFit'
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point $w, $h),
        [System.Drawing.Color]::FromArgb(34, 34, 34), [System.Drawing.Color]::FromArgb(12, 12, 12))
    $g.FillRectangle($brush, 0, 0, $w, $h)
    $g.FillRectangle((New-Object System.Drawing.SolidBrush $colAccent), 0, 0, $w, [Math]::Max(3, $h * 0.012))

    $iconSize = [int]($w * 0.55)
    $icon = Draw-IconBitmap $iconSize
    $g.DrawImage($icon, [int](($w - $iconSize) / 2), [int]($h * 0.16), $iconSize, $iconSize)
    $icon.Dispose()

    $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'
    $f1 = New-Object System.Drawing.Font 'Segoe UI', ($w * 0.12), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $f2 = New-Object System.Drawing.Font 'Segoe UI', ($w * 0.065), ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
    $g.DrawString('RamCleaner', $f1, (New-Object System.Drawing.SolidBrush $colText), (New-Object System.Drawing.RectangleF 0, ($h * 0.56), $w, ($h * 0.12)), $sf)
    $g.DrawString('Limpieza de RAM', $f2, (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 190))), (New-Object System.Drawing.RectangleF 0, ($h * 0.69), $w, ($h * 0.08)), $sf)
    $g.DrawString('para Windows', $f2, (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 190))), (New-Object System.Drawing.RectangleF 0, ($h * 0.745), $w, ($h * 0.08)), $sf)
    $g.DrawString("v$version", $f2, (New-Object System.Drawing.SolidBrush $colAccent), (New-Object System.Drawing.RectangleF 0, ($h * 0.9), $w, ($h * 0.08)), $sf)
    $g.Dispose()
    return $bmp
}

foreach ($dim in @(@(164, 314), @(192, 386), @(246, 459), @(328, 628))) {
    $b = Draw-WizardImage $dim[0] $dim[1]
    Save-Bmp24 $b (Join-Path $assets ("wizard-{0}x{1}.bmp" -f $dim[0], $dim[1]))
    $b.Dispose()
}
foreach ($s in 55, 64, 83, 110) {
    $b = Draw-IconBitmap $s
    $bg = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bg)
    $g.Clear([System.Drawing.Color]::White)
    $g.DrawImage($b, 0, 0, $s, $s)
    $g.Dispose()
    Save-Bmp24 $bg (Join-Path $assets ("wizard-small-{0}x{0}.bmp" -f $s))
    $b.Dispose(); $bg.Dispose()
}
Write-Host "OK  $assets"
