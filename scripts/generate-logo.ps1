$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase, PresentationCore

$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$logoDir = Join-Path $projectRoot 'logo'
[xml]$svg = Get-Content -LiteralPath (Join-Path $logoDir 'SnipLite.svg') -Raw
$culture = [Globalization.CultureInfo]::InvariantCulture
$viewBox = @($svg.DocumentElement.GetAttribute('viewBox').Split(' ') | ForEach-Object { [float]::Parse($_, $culture) })

# The logo uses SVG paths with optional matrix transforms and round stroke caps.
$drawing = [Windows.Media.DrawingVisual]::new()
$context = $drawing.RenderOpen()
try {
    foreach ($element in $svg.DocumentElement.ChildNodes) {
        if ($element.LocalName -in @('title', 'desc')) { continue }
        if ($element.LocalName -ne 'path') { throw "Unsupported logo element: $($element.LocalName)" }
        $geometry = [Windows.Media.Geometry]::Parse($element.GetAttribute('d')).Clone()
        if ($element.HasAttribute('transform')) {
            if ($element.GetAttribute('transform') -notmatch '^matrix\(([^)]+)\)$') { throw 'Expected an SVG matrix.' }
            $geometry.Transform = [Windows.Media.MatrixTransform]::new([Windows.Media.Matrix]::Parse($Matches[1]))
        }
        $fill = $pen = $null
        if ($element.GetAttribute('fill') -ne 'none') { $fill = [Windows.Media.Brush]$element.GetAttribute('fill') }
        if ($element.HasAttribute('stroke')) {
            $pen = [Windows.Media.Pen]::new([Windows.Media.Brush]$element.GetAttribute('stroke'), [double]::Parse($element.GetAttribute('stroke-width'), $culture))
            $pen.StartLineCap = $pen.EndLineCap = [Windows.Media.PenLineCap]::Round
        }
        $context.DrawGeometry($fill, $pen, $geometry)
    }
} finally { $context.Close() }

function New-LogoPng([int]$size) {
    # Supersample each icon to keep the corners and diagonal pin smooth.
    $dpi = 96.0 * $size * 4 / $viewBox[2]
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size*4, $size*4, $dpi, $dpi, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($drawing)
    $scaled = [Windows.Media.Imaging.TransformedBitmap]::new($bitmap, [Windows.Media.ScaleTransform]::new(0.25, 0.25))
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($scaled))
    $stream = [IO.MemoryStream]::new()
    try {
        $encoder.Save($stream)
        return ,$stream.ToArray()
    } finally { $stream.Dispose() }
}

[IO.File]::WriteAllBytes((Join-Path $logoDir 'SnipLite.png'), (New-LogoPng 512))

# ICO directory with PNG-compressed RGBA frames; Windows chooses the matching DPI size.
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$frames = @($sizes | ForEach-Object { New-LogoPng $_ })
$file = [IO.File]::Create((Join-Path $logoDir 'SnipLite.ico'))
$writer = [IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$i].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
} finally { $writer.Dispose(); $file.Dispose() }
Write-Host "Generated logo/SnipLite.png (512px) and logo/SnipLite.ico ($($sizes -join ', ')px) from logo/SnipLite.svg."
