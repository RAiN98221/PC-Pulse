<#
.SYNOPSIS
Draws the PC Pulse app icon: the Progressive Day mini bar (five blocks lit left
to right in the bar's blue -> purple -> red colours) and saves it as a
multi-size .ico with PNG entries.

.DESCRIPTION
Geometry and colours follow drawIcon (toolbar.mjs) and progressColor
(clock.mjs) in the Progressive Day extension, dark-theme variant, at a fixed
60% (three blocks lit). The live tray icon will be drawn by the app itself.

.EXAMPLE
pwsh tools/Make-AppIcon.ps1
#>
param(
    [string]$OutFile = (Join-Path $PSScriptRoot '..\src\PCPulse.App\Assets\PCPulse.ico'),
    [int]$Percent = 60
)

Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$blockCount = 5
# [width, gap] in pixels, as in toolbar.mjs; other sizes use its formula.
$blockSizes = @{ 16 = 2, 1; 24 = 3, 1; 32 = 4, 2 }
$emptyColor = [System.Drawing.ColorTranslator]::FromHtml('#546b82')
$palette = @(@(66, 133, 255), @(161, 95, 235), @(255, 69, 79))

function Get-ProgressColor([double]$position) {
    # [double] literals: with an int first argument PowerShell picks Math.Min(int, int).
    $clamped = [Math]::Max([double]0, [Math]::Min([double]1, $position))
    $segment = if ($clamped -lt 0.5) { 0 } else { 1 }
    $mix = $clamped * 2 - $segment
    $c = 0..2 | ForEach-Object {
        [int][Math]::Round($palette[$segment][$_] + ($palette[$segment + 1][$_] - $palette[$segment][$_]) * $mix)
    }
    [System.Drawing.Color]::FromArgb(255, $c[0], $c[1], $c[2])
}

function New-RoundedRect([double]$x, [double]$y, [double]$w, [double]$h, [double]$r) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $r = [Math]::Min($r, [Math]::Min($w, $h) / 2)
    if ($r -le 0.01) { $path.AddRectangle([System.Drawing.RectangleF]::new($x, $y, $w, $h)); return $path }
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function New-IconPng([int]$size) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    # Pixel edges on whole coordinates, as in canvas, so the snapped blocks stay sharp.
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $g.Clear([System.Drawing.Color]::Transparent)
    if ($blockSizes.ContainsKey($size)) { $width, $gap = $blockSizes[$size] }
    else { $width = [Math]::Floor($size / 7); $gap = [Math]::Max(1, [Math]::Round($size / 16)) }
    $left = [Math]::Floor(($size - $blockCount * $width - ($blockCount - 1) * $gap) / 2)
    $top = [Math]::Round($size / 8); $height = $size - 2 * $top
    for ($index = 0; $index -lt $blockCount; $index++) {
        $x = $left + $index * ($width + $gap)
        $lit = [Math]::Max([double]0, [Math]::Min([double]1, $Percent / (100 / $blockCount) - $index))
        $brush = [System.Drawing.SolidBrush]::new($emptyColor)
        $g.FillPath($brush, (New-RoundedRect $x $top $width $height ($width / 3)))
        $litHeight = [Math]::Round($height * $lit)
        if ($litHeight -gt 0) {
            $brush.Color = Get-ProgressColor (($index + 0.5) / $blockCount)
            $radius = [Math]::Min($width / 3, $litHeight / 2)
            $g.FillPath($brush, (New-RoundedRect $x ($top + $height - $litHeight) $width $litHeight $radius))
        }
        $brush.Dispose()
    }
    $g.Dispose()
    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    , $stream.ToArray()
}

$images = foreach ($size in $sizes) { , (New-IconPng $size) }

# ICO: ICONDIR, one ICONDIRENTRY per image, then the PNG data.
$out = [System.IO.MemoryStream]::new()
$w = [System.IO.BinaryWriter]::new($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($png in $images) { $w.Write($png) }
$w.Flush()

$OutFile = [System.IO.Path]::GetFullPath($OutFile)
New-Item -ItemType Directory -Force (Split-Path $OutFile) | Out-Null
[System.IO.File]::WriteAllBytes($OutFile, $out.ToArray())
"Wrote $OutFile ($($out.Length) bytes, sizes $($sizes -join ', '))"

# XAML Image shows an .ico's first (16 px) frame scaled up, so the app's own
# pages use a 256 px PNG instead.
$pngFile = [System.IO.Path]::ChangeExtension($OutFile, '.png')
[System.IO.File]::WriteAllBytes($pngFile, $images[$sizes.IndexOf(256)])
"Wrote $pngFile"
