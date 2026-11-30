<#
.SYNOPSIS
    Generates Assets\dotwpfgui.ico containing 16x16, 32x32, 48x48, and 256x256 frames.
.DESCRIPTION
    Renders a cute mini calendar/note card icon with rounded corners, red top header (#E53935),
    silver binder rings, dark body (#131418), and golden-yellow pill badge (#FFC20E) at the bottom.
#>
param(
    [string]$OutputPath = (Join-Path $PSScriptRoot "..\Assets\dotwpfgui.ico")
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName WindowsBase

function New-RoundedTopRectGeometry {
    param([double]$X, [double]$Y, [double]$W, [double]$H, [double]$R)
    $fig = New-Object System.Windows.Media.PathFigure
    $fig.StartPoint = New-Object System.Windows.Point($X, ($Y + $H))
    $fig.IsClosed = $true
    $fig.Segments.Add((New-Object System.Windows.Media.LineSegment((New-Object System.Windows.Point($X, ($Y + $R))), $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.ArcSegment((New-Object System.Windows.Point(($X + $R), $Y)), (New-Object System.Windows.Size($R, $R)), 0, $false, [System.Windows.Media.SweepDirection]::Clockwise, $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.LineSegment((New-Object System.Windows.Point(($X + $W - $R), $Y)), $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.ArcSegment((New-Object System.Windows.Point(($X + $W), ($Y + $R))), (New-Object System.Windows.Size($R, $R)), 0, $false, [System.Windows.Media.SweepDirection]::Clockwise, $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.LineSegment((New-Object System.Windows.Point(($X + $W), ($Y + $H))), $true)))
    $geom = New-Object System.Windows.Media.PathGeometry
    $geom.Figures.Add($fig)
    return $geom
}

function New-RoundedBottomRectGeometry {
    param([double]$X, [double]$Y, [double]$W, [double]$H, [double]$R)
    $fig = New-Object System.Windows.Media.PathFigure
    $fig.StartPoint = New-Object System.Windows.Point($X, $Y)
    $fig.IsClosed = $true
    $fig.Segments.Add((New-Object System.Windows.Media.LineSegment((New-Object System.Windows.Point(($X + $W), $Y)), $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.LineSegment((New-Object System.Windows.Point(($X + $W), ($Y + $H - $R))), $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.ArcSegment((New-Object System.Windows.Point(($X + $W - $R), ($Y + $H))), (New-Object System.Windows.Size($R, $R)), 0, $false, [System.Windows.Media.SweepDirection]::Clockwise, $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.LineSegment((New-Object System.Windows.Point(($X + $R), ($Y + $H))), $true)))
    $fig.Segments.Add((New-Object System.Windows.Media.ArcSegment((New-Object System.Windows.Point($X, ($Y + $H - $R))), (New-Object System.Windows.Size($R, $R)), 0, $false, [System.Windows.Media.SweepDirection]::Clockwise, $true)))
    $geom = New-Object System.Windows.Media.PathGeometry
    $geom.Figures.Add($fig)
    return $geom
}

function Render-IconBitmap {
    param([int]$Size)

    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()

    # Work in normalized 256x256 design space and scale cleanly to target size
    $scale = $Size / 256.0
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform($scale, $scale)))

    # Card coordinates in 256x256 space
    $cardX = 28.0
    $cardY = 34.0
    $cardW = 200.0
    $cardH = 192.0
    $cardR = 28.0
    $headerH = 54.0

    # Soft drop shadow
    for ($i = 6; $i -ge 1; $i--) {
        $spread = $i * 2.4
        $alpha = [byte]([Math]::Round([Math]::Pow(1.0 - ($i / 7.0), 2) * 38.0))
        $shadowBrush = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb($alpha, 0, 0, 0))
        $shadowRect = New-Object System.Windows.Rect(($cardX - $spread * 0.6), ($cardY + 8.0 - $spread * 0.2), ($cardW + $spread * 1.2), ($cardH + $spread * 0.9))
        $dc.DrawRoundedRectangle($shadowBrush, $null, $shadowRect, ($cardR + $spread * 0.4), ($cardR + $spread * 0.4))
    }

    # Dark card body
    $bodyGeom = New-RoundedBottomRectGeometry -X $cardX -Y ($cardY + $headerH) -W $cardW -H ($cardH - $headerH) -R $cardR
    $bodyBrush = New-Object System.Windows.Media.LinearGradientBrush(
        [System.Windows.Media.Color]::FromRgb(0x13, 0x14, 0x18),
        [System.Windows.Media.Color]::FromRgb(0x0B, 0x0C, 0x0F),
        (New-Object System.Windows.Point(0, 0)),
        (New-Object System.Windows.Point(0, 1))
    )
    $bodyBorderPen = New-Object System.Windows.Media.Pen((New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(45, 255, 255, 255))), 2.5)
    $dc.DrawGeometry($bodyBrush, $bodyBorderPen, $bodyGeom)

    # Subtle cute mini grid dots inside dark body (gives calendar personality at 48/256)
    if ($Size -ge 32) {
        $dotBrush = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(42, 255, 255, 255))
        $accentDotBrush = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(140, 255, 194, 14))
        for ($row = 0; $row -lt 3; $row++) {
            for ($col = 0; $col -lt 4; $col++) {
                $dx = $cardX + 42.0 + $col * 38.6
                $dy = $cardY + $headerH + 34.0 + $row * 30.0
                $b = if ($row -eq 1 -and $col -eq 2) { $accentDotBrush } else { $dotBrush }
                $dc.DrawEllipse($b, $null, (New-Object System.Windows.Point($dx, $dy)), 7.5, 7.5)
            }
        }
    }

    # Red header
    $headerGeom = New-RoundedTopRectGeometry -X $cardX -Y $cardY -W $cardW -H $headerH -R $cardR
    $headerBrush = New-Object System.Windows.Media.LinearGradientBrush
    $headerBrush.StartPoint = New-Object System.Windows.Point(0, 0)
    $headerBrush.EndPoint = New-Object System.Windows.Point(0, 1)
    $headerBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xE5, 0x39, 0x35), 0.0)))
    $headerBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xC9, 0x23, 0x20), 0.55)))
    $headerBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0x9B, 0x15, 0x13), 1.0)))
    $dc.DrawGeometry($headerBrush, $null, $headerGeom)

    # Header bottom seam
    $seamPen = New-Object System.Windows.Media.Pen((New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(165, 0, 0, 0))), 3.0)
    $dc.DrawLine($seamPen, (New-Object System.Windows.Point($cardX, ($cardY + $headerH))), (New-Object System.Windows.Point(($cardX + $cardW), ($cardY + $headerH))))

    # Three cute silver binder rings at the top
    $ringWidth = if ($Size -le 16) { 22.0 } else { 18.0 }
    $ringTop = $cardY - 24.0
    $grommetY = $cardY + 18.0
    $ringBottom = $grommetY + 5.0
    $ringCenters = @(($cardX + 46.0), ($cardX + $cardW * 0.5), ($cardX + $cardW - 46.0))

    $ringMetalBrush = New-Object System.Windows.Media.LinearGradientBrush
    $ringMetalBrush.StartPoint = New-Object System.Windows.Point(0, 0.5)
    $ringMetalBrush.EndPoint = New-Object System.Windows.Point(1, 0.5)
    $ringMetalBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0x57, 0x5D, 0x66), 0.0)))
    $ringMetalBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xBD, 0xC5, 0xCE), 0.2)))
    $ringMetalBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xF4, 0xF7, 0xFA), 0.38)))
    $ringMetalBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0x9A, 0xA2, 0xAC), 0.6)))
    $ringMetalBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0x3B, 0x40, 0x48), 1.0)))

    $grommetHoleBrush = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromRgb(0x16, 0x05, 0x06))
    $ringStrokePen = New-Object System.Windows.Media.Pen((New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(160, 18, 20, 24))), 2.2)

    foreach ($cx in $ringCenters) {
        $dc.DrawEllipse($grommetHoleBrush, $null, (New-Object System.Windows.Point($cx, $grommetY)), ($ringWidth * 0.72), ($ringWidth * 0.72))
        $ringRect = New-Object System.Windows.Rect(($cx - $ringWidth * 0.5), $ringTop, $ringWidth, ($ringBottom - $ringTop))
        $dc.DrawRoundedRectangle($ringMetalBrush, $ringStrokePen, $ringRect, ($ringWidth * 0.5), ($ringWidth * 0.5))
    }

    # Bottom overlapping golden-yellow pill badge
    $pillW = 114.0
    $pillH = 38.0
    $pillX = $cardX + ($cardW - $pillW) * 0.5
    $pillY = $cardY + $cardH - $pillH * 0.5

    $pillShadowBrush = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(95, 0, 0, 0))
    $dc.DrawRoundedRectangle($pillShadowBrush, $null, (New-Object System.Windows.Rect(($pillX - 2), ($pillY + 4), ($pillW + 4), $pillH)), ($pillH * 0.5), ($pillH * 0.5))

    $pillBrush = New-Object System.Windows.Media.LinearGradientBrush
    $pillBrush.StartPoint = New-Object System.Windows.Point(0, 0)
    $pillBrush.EndPoint = New-Object System.Windows.Point(0, 1)
    $pillBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xFF, 0xE2, 0x4D), 0.0)))
    $pillBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xFF, 0xC2, 0x0E), 0.48)))
    $pillBrush.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.Color]::FromRgb(0xF5, 0x9A, 0x00), 1.0)))

    $pillBorderPen = New-Object System.Windows.Media.Pen((New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(140, 130, 78, 0))), 2.5)
    $dc.DrawRoundedRectangle($pillBrush, $pillBorderPen, (New-Object System.Windows.Rect($pillX, $pillY, $pillW, $pillH)), ($pillH * 0.5), ($pillH * 0.5))

    # Top gloss on yellow pill
    $pillGlossPen = New-Object System.Windows.Media.Pen((New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromArgb(135, 255, 255, 255))), 2.2)
    $dc.DrawRoundedRectangle($null, $pillGlossPen, (New-Object System.Windows.Rect(($pillX + 3.0), ($pillY + 2.5), ($pillW - 6.0), ($pillH * 0.45))), ($pillH * 0.45), ($pillH * 0.45))

    $dc.Pop()
    $dc.Close()

    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($Size, $Size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($dv)
    return $rtb
}

function Convert-ToDibFrameBytes {
    param([System.Windows.Media.Imaging.BitmapSource]$Source, [int]$Size)

    # Convert Pbgra32 to un-premultiplied Bgra32 for standard 32bpp ICO DIB entry
    $bgra = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap($Source, [System.Windows.Media.PixelFormats]::Bgra32, $null, 0)
    $stride = $Size * 4
    $pixels = New-Object byte[] ($stride * $Size)
    $bgra.CopyPixels($pixels, $stride, 0)

    $andStride = [int]([Math]::Floor(($Size + 31) / 32) * 4)
    $andMask = New-Object byte[] ($andStride * $Size)

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    # BITMAPINFOHEADER (40 bytes)
    $bw.Write([uint32]40)             # biSize
    $bw.Write([int32]$Size)           # biWidth
    $bw.Write([int32]($Size * 2))     # biHeight (XOR + AND)
    $bw.Write([uint16]1)              # biPlanes
    $bw.Write([uint16]32)             # biBitCount
    $bw.Write([uint32]0)              # biCompression = BI_RGB
    $bw.Write([uint32]($pixels.Length + $andMask.Length)) # biSizeImage
    $bw.Write([int32]0)               # biXPelsPerMeter
    $bw.Write([int32]0)               # biYPelsPerMeter
    $bw.Write([uint32]0)              # biClrUsed
    $bw.Write([uint32]0)              # biClrImportant

    # Bottom-up pixel rows
    for ($y = $Size - 1; $y -ge 0; $y--) {
        $bw.Write($pixels, $y * $stride, $stride)
    }

    # Build AND mask (bottom-up): bit=1 where alpha == 0
    for ($y = $Size - 1; $y -ge 0; $y--) {
        $rowOut = ($Size - 1 - $y) * $andStride
        for ($x = 0; $x -lt $Size; $x++) {
            $alpha = $pixels[$y * $stride + $x * 4 + 3]
            if ($alpha -eq 0) {
                $byteIndex = $rowOut + ($x -shr 3)
                $bitIndex = 7 - ($x % 8)
                $andMask[$byteIndex] = $andMask[$byteIndex] -bor (1 -shl $bitIndex)
            }
        }
    }
    $bw.Write($andMask, 0, $andMask.Length)
    $bw.Flush()
    return ,$ms.ToArray()
}

function Convert-ToPngFrameBytes {
    param([System.Windows.Media.Imaging.BitmapSource]$Source)
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($Source))
    $ms = New-Object System.IO.MemoryStream
    $encoder.Save($ms)
    return ,$ms.ToArray()
}

$sizes = @(16, 32, 48, 256)
$frames = @()

foreach ($s in $sizes) {
    $bmp = Render-IconBitmap -Size $s
    $bytes = if ($s -eq 256) { Convert-ToPngFrameBytes -Source $bmp } else { Convert-ToDibFrameBytes -Source $bmp -Size $s }
    $frames += [PSCustomObject]@{
        Size = $s
        Data = $bytes
    }
}

$dir = Split-Path -Parent $OutputPath
if (-not (Test-Path $dir)) {
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
}

$fs = [System.IO.File]::Create($OutputPath)
$writer = New-Object System.IO.BinaryWriter($fs)
try {
    # ICONDIR
    $writer.Write([uint16]0) # Reserved
    $writer.Write([uint16]1) # Type 1 = ICO
    $writer.Write([uint16]$frames.Count)

    $offset = 6 + (16 * $frames.Count)
    foreach ($frame in $frames) {
        $dimByte = if ($frame.Size -ge 256) { [byte]0 } else { [byte]$frame.Size }
        $writer.Write($dimByte)                 # bWidth
        $writer.Write($dimByte)                 # bHeight
        $writer.Write([byte]0)                  # bColorCount
        $writer.Write([byte]0)                  # bReserved
        $writer.Write([uint16]1)                # wPlanes
        $writer.Write([uint16]32)               # wBitCount
        $writer.Write([uint32]$frame.Data.Length) # dwBytesInRes
        $writer.Write([uint32]$offset)          # dwImageOffset
        $offset += $frame.Data.Length
    }

    foreach ($frame in $frames) {
        $bytes = [byte[]]$frame.Data
        $writer.Write($bytes, 0, $bytes.Length)
    }
}
finally {
    $writer.Dispose()
    $fs.Dispose()
}

Write-Host "Generated multi-resolution icon at $OutputPath ($($frames.Count) frames: $($sizes -join ', '))"
