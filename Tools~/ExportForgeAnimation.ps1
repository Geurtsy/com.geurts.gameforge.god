# IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
param([string]$PackageRoot = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

# The same rendered frames form the distributable GIF and Unity's dependency-free texture atlas.
$art = Join-Path $PackageRoot 'Editor/Art'
$source = New-Object System.Windows.Media.Imaging.BitmapImage
$source.BeginInit()
$source.CacheOption = [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad
$source.UriSource = New-Object Uri (Join-Path $art 'ForgeFurnaceOutlined.png')
$source.EndInit()
$source.Freeze()
$size = 256

function Draw-Frame([int]$Frame, [bool]$Working) {
    $visual = New-Object System.Windows.Media.DrawingVisual
    $drawing = $visual.RenderOpen()
    $phase = $Frame / 24.0
    $bounce = if ($Working) { 4.0 * (1.0 - [Math]::Cos($phase * [Math]::PI * 4.0)) } else { 0.0 }
    if ($Working) {
        for ($puff = 0; $puff -lt 3; $puff++) {
            $age = ($phase * 2 + $puff / 3.0) % 1.0
            $opacity = [Math]::Sin($age * [Math]::PI) * 0.8
            $radius = 2.5 + $age * 7
            $x = 127 + [Math]::Sin($age * 4 + $puff) * $age * 8
            $y = 43 - $bounce - $age * 24
            $brush = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromArgb([byte]($opacity * 255), 215, 218, 220))
            $edge = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromArgb([byte]($opacity * 255), 106, 111, 115))
            $pen = New-Object System.Windows.Media.Pen($edge, 0.65)
            $drawing.DrawEllipse($brush, $pen, (New-Object System.Windows.Point($x, $y)), $radius * 1.3, $radius)
            $drawing.DrawEllipse($brush, $null, (New-Object System.Windows.Point(($x - $radius * .6), ($y - $radius * .2))), $radius * .65, $radius * .65)
            $drawing.DrawEllipse($brush, $null, (New-Object System.Windows.Point(($x + $radius * .4), ($y - $radius * .55))), $radius * .7, $radius * .7)
        }
    }
    $drawing.DrawImage($source, (New-Object System.Windows.Rect(18, (36 - $bounce), 220, 220)))
    $drawing.Close()
    $bitmap = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32))
    $bitmap.Render($visual)
    $bitmap.Freeze()
    return $bitmap
}

function Save-Png($Bitmap, [string]$Path) {
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($Bitmap))
    $stream = [System.IO.File]::Create($Path)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}

Save-Png (Draw-Frame 0 $false) (Join-Path $art 'ForgeFurnaceIdle.png')
$atlasVisual = New-Object System.Windows.Media.DrawingVisual
$atlasDrawing = $atlasVisual.RenderOpen()
$gif = New-Object System.Windows.Media.Imaging.GifBitmapEncoder
for ($frame = 0; $frame -lt 24; $frame++) {
    $bitmap = Draw-Frame $frame $true
    $atlasDrawing.DrawImage($bitmap, (New-Object System.Windows.Rect(($frame % 6 * $size), ([Math]::Floor($frame / 6) * $size), $size, $size)))
    $gif.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
}
$atlasDrawing.Close()
$atlas = New-Object System.Windows.Media.Imaging.RenderTargetBitmap(($size * 6), ($size * 4), 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32))
$atlas.Render($atlasVisual)
Save-Png $atlas (Join-Path $art 'ForgeFurnaceWorking.png')
$gifStream = [System.IO.File]::Create((Join-Path $art 'ForgeFurnaceWorking.gif'))
try { $gif.Save($gifStream) } finally { $gifStream.Dispose() }

# WIC's GIF encoder can discard frame timing metadata. Set the GIF container fields after
# encoding, walking actual blocks rather than searching arbitrary compressed pixel bytes.
$gifPath = Join-Path $art 'ForgeFurnaceWorking.gif'
$bytes = [System.IO.File]::ReadAllBytes($gifPath)
$headerLength = 13
if (($bytes[10] -band 128) -ne 0) { $headerLength += 3 * [Math]::Pow(2, ($bytes[10] -band 7) + 1) }
$position = $headerLength
$frameIndex = 0
while ($bytes[$position] -ne 59) {
    if ($bytes[$position] -eq 33) {
        if ($bytes[$position + 1] -eq 249) {
            $bytes[$position + 3] = ($bytes[$position + 3] -band 227) -bor 8
            # GIF centiseconds: 8 + 8 + 9 keeps exactly 12 frames per second over the loop.
            $bytes[$position + 4] = if ($frameIndex % 3 -eq 2) { 9 } else { 8 }
            $bytes[$position + 5] = 0
            $frameIndex++
        }
        $position += 2
    } elseif ($bytes[$position] -eq 44) {
        $packed = $bytes[$position + 9]
        $position += 10
        if (($packed -band 128) -ne 0) { $position += 3 * [Math]::Pow(2, ($packed -band 7) + 1) }
        $position++ # LZW minimum code size.
    } else { throw "Unexpected GIF block at $position." }
    while ($bytes[$position] -ne 0) { $position += 1 + $bytes[$position] }
    $position++
}
if ($frameIndex -ne 24) { throw "Expected 24 GIF frame control blocks; found $frameIndex." }
$loop = [byte[]](33, 255, 11) + [System.Text.Encoding]::ASCII.GetBytes('NETSCAPE2.0') + [byte[]](3, 1, 0, 0, 0)
$stream = [System.IO.File]::Create($gifPath)
try {
    $stream.Write($bytes, 0, $headerLength)
    $stream.Write($loop, 0, $loop.Length)
    $stream.Write($bytes, $headerLength, $bytes.Length - $headerLength)
} finally { $stream.Dispose() }

$decoder = [System.Windows.Media.Imaging.GifBitmapDecoder]::Create((New-Object Uri (Join-Path $art 'ForgeFurnaceWorking.gif')), [System.Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat, [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
if ($decoder.Frames.Count -ne 24) { throw 'The exported GIF must contain all 24 animation frames.' }
$delay = 0
foreach ($frame in $decoder.Frames) { $delay += $frame.Metadata.GetQuery('/grctlext/Delay') }
if ($delay -ne 200) { throw "Expected a two-second GIF; found $delay centiseconds." }
Write-Output "Exported and verified a 24-frame, 2-second GIF, matching 1536x1024 atlas and 256x256 idle image."
