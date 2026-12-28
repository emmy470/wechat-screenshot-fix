[CmdletBinding()]
param(
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\assets\app.ico')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRectanglePath {
    param([float]$X, [float]$Y, [float]$Width, [float]$Height, [float]$Radius)

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = $Radius * 2
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90)
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

$pngImages = New-Object System.Collections.Generic.List[byte[]]
$sizes = @(16, 24, 32, 48, 64, 128, 256)

foreach ($size in $sizes) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $background = $null
    $foreground = $null
    $backgroundPath = $null

    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

        $inset = [float]($size * 0.055)
        $backgroundPath = New-RoundedRectanglePath $inset $inset ($size - 2 * $inset) ($size - 2 * $inset) ($size * 0.23)
        $background = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 11, 148, 112))
        $graphics.FillPath($background, $backgroundPath)

        $foreground = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
        $triangle = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF([float]($size * 0.39), [float]($size * 0.285))),
            (New-Object System.Drawing.PointF([float]($size * 0.39), [float]($size * 0.715))),
            (New-Object System.Drawing.PointF([float]($size * 0.725), [float]($size * 0.50)))
        )
        $graphics.FillPolygon($foreground, $triangle)

        $stream = New-Object System.IO.MemoryStream
        try {
            $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
            $pngImages.Add($stream.ToArray())
        }
        finally {
            $stream.Dispose()
        }
    }
    finally {
        if ($background) { $background.Dispose() }
        if ($foreground) { $foreground.Dispose() }
        if ($backgroundPath) { $backgroundPath.Dispose() }
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

$resolvedOutput = [System.IO.Path]::GetFullPath($OutputPath)
$outputDirectory = [System.IO.Path]::GetDirectoryName($resolvedOutput)
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$fileStream = [System.IO.File]::Create($resolvedOutput)
$writer = New-Object System.IO.BinaryWriter($fileStream)

try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$pngImages.Count)

    $offset = 6 + 16 * $pngImages.Count
    for ($index = 0; $index -lt $pngImages.Count; $index++) {
        $size = $sizes[$index]
        $dimension = if ($size -eq 256) { [byte]0 } else { [byte]$size }
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$pngImages[$index].Length)
        $writer.Write([uint32]$offset)
        $offset += $pngImages[$index].Length
    }

    foreach ($pngImage in $pngImages) {
        $writer.Write($pngImage)
    }
}
finally {
    $writer.Dispose()
    $fileStream.Dispose()
}

Write-Host "Generated icon: $resolvedOutput"
