# IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
param(
    [string]$PackageRoot = (Split-Path $PSScriptRoot -Parent),
    [string]$PreviewDirectory
)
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

# Fit the visible silhouette, not the generated PNG's transparent margins. Retain a small
# alpha fringe so the outlined artwork is never cut off by its source crop.
if (-not ('ForgeAnimationPixels' -as [type])) {
    Add-Type -TypeDefinition @'
public static class ForgeAnimationPixels
{
    public static int[] Bounds(byte[] pixels, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1, transparent = 0;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            byte alpha = pixels[(y * width + x) * 4 + 3];
            if (alpha == 0) transparent++;
            if (alpha <= 8) continue;
            if (x < left) left = x;
            if (x > right) right = x;
            if (y < top) top = y;
            if (y > bottom) bottom = y;
        }
        return new[] { left, top, right, bottom, transparent };
    }
    public static bool ClearBorder(byte[] pixels, int width, int height)
    {
        for (int x = 0; x < width; x++)
            if (pixels[x * 4 + 3] > 8 || pixels[((height - 1) * width + x) * 4 + 3] > 8) return false;
        for (int y = 0; y < height; y++)
            if (pixels[(y * width) * 4 + 3] > 8 || pixels[(y * width + width - 1) * 4 + 3] > 8) return false;
        return true;
    }
}
'@
}
$pixels = New-Object byte[] ($source.PixelWidth * $source.PixelHeight * 4)
$source.CopyPixels($pixels, $source.PixelWidth * 4, 0)
$bounds = [ForgeAnimationPixels]::Bounds($pixels, $source.PixelWidth, $source.PixelHeight)
if ($bounds[4] -eq 0 -or $bounds[2] -lt $bounds[0]) { throw 'The source must contain a visible icon and genuine transparent background.' }
$left = [Math]::Max(0, $bounds[0] - 4)
$top = [Math]::Max(0, $bounds[1] - 4)
$width = [Math]::Min($source.PixelWidth - $left, $bounds[2] - $left + 5)
$height = [Math]::Min($source.PixelHeight - $top, $bounds[3] - $top + 5)
$icon = New-Object System.Windows.Media.Imaging.CroppedBitmap($source, (New-Object System.Windows.Int32Rect($left, $top, $width, $height)))
$icon.Freeze()
$bodyHeight = 200.0
$bodyWidth = $bodyHeight * $width / $height
$bodyX = ($size - $bodyWidth) / 2
$bodyY = 46.0
# The new short chimney's opening is centered, 4.5% down the fitted silhouette.
$chimneyX = $size / 2.0
$chimneyY = $bodyY + $bodyHeight * .045

function Draw-Frame([int]$Frame, [bool]$Working) {
    $visual = New-Object System.Windows.Media.DrawingVisual
    [System.Windows.Media.RenderOptions]::SetBitmapScalingMode($visual, [System.Windows.Media.BitmapScalingMode]::HighQuality)
    $drawing = $visual.RenderOpen()
    $phase = $Frame / 24.0
    $bounce = if ($Working) { 4.0 * (1.0 - [Math]::Cos($phase * [Math]::PI * 4.0)) } else { 0.0 }
    if ($Working) {
        for ($puff = 0; $puff -lt 3; $puff++) {
            $age = ($phase * 2 + $puff / 3.0) % 1.0
            $opacity = [Math]::Sin($age * [Math]::PI) * 0.8
            $radius = 3 + $age * 9
            $x = $chimneyX + [Math]::Sin($age * 4 + $puff) * $age * 8
            $y = $chimneyY - $bounce - $age * 29
            $brush = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromArgb([byte]($opacity * 255), 215, 218, 220))
            $edge = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromArgb([byte]($opacity * 255), 106, 111, 115))
            $pen = New-Object System.Windows.Media.Pen($edge, 0.65)
            $drawing.DrawEllipse($brush, $pen, (New-Object System.Windows.Point($x, $y)), $radius * 1.3, $radius)
            $drawing.DrawEllipse($brush, $null, (New-Object System.Windows.Point(($x - $radius * .6), ($y - $radius * .2))), $radius * .65, $radius * .65)
            $drawing.DrawEllipse($brush, $null, (New-Object System.Windows.Point(($x + $radius * .4), ($y - $radius * .55))), $radius * .7, $radius * .7)
        }
    }
    $drawing.DrawImage($icon, (New-Object System.Windows.Rect($bodyX, ($bodyY - $bounce), $bodyWidth, $bodyHeight)))
    $drawing.Close()
    $bitmap = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32))
    $bitmap.Render($visual)
    $bitmap.Freeze()
    $framePixels = New-Object byte[] ($size * $size * 4)
    $bitmap.CopyPixels($framePixels, $size * 4, 0)
    if (-not [ForgeAnimationPixels]::ClearBorder($framePixels, $size, $size)) { throw "Artwork or smoke touches the frame edge at frame $Frame." }
    return $bitmap
}

function Save-Png($Bitmap, [string]$Path) {
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($Bitmap))
    $stream = [System.IO.File]::Create($Path)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}

$idle = Draw-Frame 0 $false
Save-Png $idle (Join-Path $art 'ForgeFurnaceIdle.png')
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
if ($PreviewDirectory) {
    [System.IO.Directory]::CreateDirectory($PreviewDirectory) | Out-Null
    foreach ($previewSize in 48, 96) {
        $previewVisual = New-Object System.Windows.Media.DrawingVisual
        [System.Windows.Media.RenderOptions]::SetBitmapScalingMode($previewVisual, [System.Windows.Media.BitmapScalingMode]::HighQuality)
        $previewDrawing = $previewVisual.RenderOpen()
        $previewWidth = $previewSize * 6
        $background = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromRgb(18, 28, 30))
        $previewDrawing.DrawRectangle($background, $null, (New-Object System.Windows.Rect(0, 0, $previewWidth, $previewSize)))
        $previewDrawing.DrawImage($idle, (New-Object System.Windows.Rect(0, 0, $previewSize, $previewSize)))
        $index = 1
        foreach ($previewFrame in 0, 3, 6, 9, 15) {
            $previewDrawing.DrawImage((Draw-Frame $previewFrame $true), (New-Object System.Windows.Rect(($index * $previewSize), 0, $previewSize, $previewSize)))
            $index++
        }
        $previewDrawing.Close()
        $preview = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($previewWidth, $previewSize, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32))
        $preview.Render($previewVisual)
        Save-Png $preview (Join-Path $PreviewDirectory "ForgeFurnace-$($previewSize)px.png")
    }
}
Write-Output "Source alpha bounds: $($bounds[0]),$($bounds[1]) to $($bounds[2]),$($bounds[3]); $($bounds[4]) fully transparent pixels. Fitted silhouette $([Math]::Round($bodyWidth, 1))x$bodyHeight; bounce is 1.5px at 48px."
Write-Output "Exported and verified a 24-frame, 2-second GIF, matching 1536x1024 atlas and 256x256 idle image."
