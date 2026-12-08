# Generates DualWave branding assets from the paired-wave master geometry.
# Run from the repository root: powershell -ExecutionPolicy Bypass -File scripts/tools/make-icons/make-icons.ps1
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\..\..\assets\branding')
)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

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

function Draw-Icon([System.Drawing.Graphics]$g, [int]$size, [bool]$withBackground) {
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    if ($withBackground) {
        $rim = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF(0, 0)), (New-Object System.Drawing.PointF($size, $size)),
            [System.Drawing.ColorTranslator]::FromHtml('#CFCFCF'), [System.Drawing.ColorTranslator]::FromHtml('#2A2A2A'))
        $p = New-RoundedPath 0 0 $size $size ($size * 0.225)
        $g.FillPath($rim, $p); $p.Dispose(); $rim.Dispose()
        $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF(0, ($size * 0.021))), (New-Object System.Drawing.PointF(0, ($size * 0.979))),
            [System.Drawing.ColorTranslator]::FromHtml('#1C1C1C'), [System.Drawing.ColorTranslator]::FromHtml('#030303'))
        $inner = $size * 0.979; $off = $size * 0.0215
        $p = New-RoundedPath $off $off $inner $inner ($size * 0.205)
        $g.FillPath($bg, $p); $p.Dispose(); $bg.Dispose()
    }
    $heights = @(240, 460, 300, 300, 460, 240)
    $xs = @(188, 274, 360, 596, 682, 768)
    $bar = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(($size * 0.26), 0)), (New-Object System.Drawing.PointF(($size * 0.76), 0)),
        [System.Drawing.ColorTranslator]::FromHtml('#8C8C8C'), [System.Drawing.ColorTranslator]::FromHtml('#9A9A9A'))
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend
    $blend.Colors = @(
        [System.Drawing.ColorTranslator]::FromHtml('#8C8C8C'),
        [System.Drawing.ColorTranslator]::FromHtml('#F4F4F4'),
        [System.Drawing.ColorTranslator]::FromHtml('#9A9A9A'))
    $blend.Positions = @(0.0, 0.35, 1.0)
    $bar.InterpolationColors = $blend
    for ($i = 0; $i -lt $heights.Count; $i++) {
        $h = $heights[$i] / 1024.0 * $size
        $x = $xs[$i] / 1024.0 * $size
        $w = 28 / 1024.0 * $size
        $y = ($size - $h) / 2
        $r = [Math]::Max(0.5, 3 / 1024.0 * $size)
        $p = New-RoundedPath $x $y $w $h $r
        $g.FillPath($bar, $p)
        $p.Dispose()
    }
    $bar.Dispose()
}

function Save-Png([int]$size, [string]$path, [bool]$background = $true) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    Draw-Icon $g $size $background
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

# Master PNG and app icon sizes.
Save-Png 1024 (Join-Path $OutDir 'dualwave-1024.png')
$sizes = @(16, 24, 32, 48, 64, 128, 256)
foreach ($s in $sizes) { Save-Png $s (Join-Path $OutDir "dualwave-$s.png") }
foreach ($s in $sizes) { Save-Png $s (Join-Path $OutDir "tray-white-$s.png") $false }

# White tray glyph is already white bars; create a dark version by tinting the bars black.
function Save-TrayDark([int]$size, [string]$path) {
    $src = New-Object System.Drawing.Bitmap((Join-Path $OutDir "tray-white-$size.png"))
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($y = 0; $y -lt $size; $y++) {
        for ($x = 0; $x -lt $size; $x++) {
            $c = $src.GetPixel($x, $y)
            if ($c.A -gt 0) { $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($c.A, 20, 20, 20)) }
        }
    }
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $src.Dispose()
}
foreach ($s in @(16, 20, 24, 32)) {
    Save-Png $s (Join-Path $OutDir "tray-white-$s.png") $false
    Save-TrayDark $s (Join-Path $OutDir "tray-black-$s.png")
}

# Multi-resolution ICO containing PNG payloads.
$iconSizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = @()
foreach ($s in $iconSizes) {
    $ms = New-Object System.IO.MemoryStream
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp); Draw-Icon $g $s $true; $g.Dispose()
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $pngs += ,$ms.ToArray(); $ms.Dispose()
}
$fs = [System.IO.File]::Create((Join-Path $OutDir 'dualwave.ico'))
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$iconSizes.Count)
$offset = 6 + 16 * $iconSizes.Count
for ($i = 0; $i -lt $iconSizes.Count; $i++) {
    $s = $iconSizes[$i]; $data = $pngs[$i]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $pngs) { $bw.Write($data) }
$bw.Dispose(); $fs.Dispose()

# Inno Setup wizard images: near-black gradient with the silver bars.
function Save-Wizard([int]$w, [int]$h, [string]$path) {
    $bmp = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)), (New-Object System.Drawing.PointF(0, $h)),
        [System.Drawing.ColorTranslator]::FromHtml('#1C1C1C'), [System.Drawing.ColorTranslator]::FromHtml('#030303'))
    $g.FillRectangle($bg, 0, 0, $w, $h); $bg.Dispose()
    $iconSize = [int]([Math]::Min($w, $h) * 0.62)
    $x = [int](($w - $iconSize) / 2); $y = [int](($h - $iconSize) / 2)
    $g.TranslateTransform($x, $y)
    Draw-Icon $g $iconSize $false
    $g.ResetTransform(); $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}
Save-Wizard 164 314 (Join-Path $OutDir 'wizard-side.png')
Save-Wizard 55 55 (Join-Path $OutDir 'wizard-small.png')

# The fallback master SVG, matching the geometry above.
$svg = @'
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024">
  <defs>
    <linearGradient id="rim" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#CFCFCF"/><stop offset="0.5" stop-color="#6A6A6A"/><stop offset="1" stop-color="#2A2A2A"/>
    </linearGradient>
    <linearGradient id="bg" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#1C1C1C"/><stop offset="1" stop-color="#030303"/>
    </linearGradient>
    <linearGradient id="bar" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0" stop-color="#8C8C8C"/><stop offset="0.35" stop-color="#F4F4F4"/><stop offset="1" stop-color="#9A9A9A"/>
    </linearGradient>
  </defs>
  <rect width="1024" height="1024" rx="230" fill="url(#rim)"/>
  <rect x="22" y="22" width="980" height="980" rx="210" fill="url(#bg)"/>
  <g fill="url(#bar)" stroke="#707070" stroke-width="3">
    <rect x="188" y="392" width="32" height="240" rx="4"/>
    <rect x="274" y="282" width="32" height="460" rx="4"/>
    <rect x="360" y="362" width="32" height="300" rx="4"/>
    <rect x="596" y="362" width="32" height="300" rx="4"/>
    <rect x="682" y="282" width="32" height="460" rx="4"/>
    <rect x="768" y="392" width="32" height="240" rx="4"/>
  </g>
</svg>
'@
Set-Content -Path (Join-Path $OutDir 'dualwave.svg') -Value $svg -Encoding UTF8
Get-ChildItem $OutDir | Select-Object Name, Length
