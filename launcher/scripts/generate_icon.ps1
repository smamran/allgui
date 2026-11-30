$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$assetsDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'assets'
if (-not (Test-Path $assetsDir)) {
    New-Item -ItemType Directory -Path $assetsDir | Out-Null
}

function New-RoundedRectPath {
    param([float]$x, [float]$y, [float]$w, [float]$h, [float]$r)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2.0
    if ($d -gt $w) { $d = $w }
    if ($d -gt $h) { $d = $h }
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-LauncherIconBitmap {
    param([int]$size)
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 256.0

    # Soft multi-layer drop shadow
    for ($i = 5; $i -ge 1; $i--) {
        $spread = $i * 2.8 * $s
        $alpha = [int](28 - $i * 4)
        $sp = New-RoundedRectPath (28*$s - $spread*0.5) (36*$s + $i*2.0*$s) (200*$s + $spread) (192*$s + $spread*0.6) (26*$s)
        $sb = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb($alpha, 0, 0, 0))
        $g.FillPath($sb, $sp)
        $sb.Dispose(); $sp.Dispose()
    }

    # Main dark card body
    $cardRect = New-Object System.Drawing.RectangleF((28*$s), (34*$s), (200*$s), (192*$s))
    $cardPath = New-RoundedRectPath $cardRect.X $cardRect.Y $cardRect.Width $cardRect.Height (26*$s)
    $bodyBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $cardRect,
        [System.Drawing.Color]::FromArgb(255, 25, 27, 34),
        [System.Drawing.Color]::FromArgb(255, 11, 12, 15),
        90.0
    )
    $g.FillPath($bodyBrush, $cardPath)
    $bodyBrush.Dispose()

    # Glossy crimson header clipped to card
    $oldClip = $g.Clip
    $g.SetClip($cardPath)
    $hdrRect = New-Object System.Drawing.RectangleF((28*$s), (34*$s), (200*$s), (54*$s))
    $hdrBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $hdrRect,
        [System.Drawing.Color]::FromArgb(255, 232, 62, 58),
        [System.Drawing.Color]::FromArgb(255, 155, 21, 19),
        90.0
    )
    $g.FillRectangle($hdrBrush, $hdrRect)
    $hdrBrush.Dispose()

    # Glossy top highlight inside header
    $glossBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(45, 255, 255, 255))
    $g.FillRectangle($glossBrush, (28*$s), (34*$s), (200*$s), (14*$s))
    $glossBrush.Dispose()

    # Seam under header
    $seamPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(180, 95, 10, 10), [Math]::Max(1.0, 2*$s))
    $g.DrawLine($seamPen, (28*$s), (88*$s), (228*$s), (88*$s))
    $seamPen.Dispose()
    $g.Clip = $oldClip

    # Subtle outer card border
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(90, 255, 255, 255), [Math]::Max(1.0, 2*$s))
    $g.DrawPath($borderPen, $cardPath)
    $borderPen.Dispose()
    $cardPath.Dispose()

    # 4 cute metallic binding rings with recessed grommets
    $ringXs = @(64, 104, 148, 188)
    foreach ($rx in $ringXs) {
        $cx = $rx * $s
        # Grommet socket
        $grommet = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 48, 8, 8))
        $g.FillEllipse($grommet, ($cx - 9*$s), (42*$s), (18*$s), (18*$s))
        $grommet.Dispose()

        # Metallic ring capsule
        $ringRect = New-Object System.Drawing.RectangleF(($cx - 5.5*$s), (16*$s), (11*$s), (36*$s))
        $ringPath = New-RoundedRectPath $ringRect.X $ringRect.Y $ringRect.Width $ringRect.Height (5.5*$s)
        $ringBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $ringRect,
            [System.Drawing.Color]::FromArgb(255, 245, 248, 252),
            [System.Drawing.Color]::FromArgb(255, 145, 155, 170),
            0.0
        )
        $g.FillPath($ringBrush, $ringPath)
        $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 20, 22, 28), [Math]::Max(1.0, 1.5*$s))
        $g.DrawPath($ringPen, $ringPath)
        $ringBrush.Dispose(); $ringPen.Dispose(); $ringPath.Dispose()
    }

    # Cute 2x2 launcher app grid tiles inside the dark body
    $tileColors = @(
        [System.Drawing.Color]::FromArgb(255, 56, 189, 248),  # sky
        [System.Drawing.Color]::FromArgb(255, 34, 197, 94),   # emerald
        [System.Drawing.Color]::FromArgb(255, 229, 57, 53),   # crimson
        [System.Drawing.Color]::FromArgb(255, 255, 193, 7)    # amber
    )
    $tileOffsets = @(@(74, 106), @(134, 106), @(74, 152), @(134, 152))
    for ($t = 0; $t -lt 4; $t++) {
        $tx = $tileOffsets[$t][0] * $s
        $ty = $tileOffsets[$t][1] * $s
        $tw = 48 * $s
        $th = 36 * $s
        $tp = New-RoundedRectPath $tx $ty $tw $th (9*$s)
        $tfill = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(38, $tileColors[$t].R, $tileColors[$t].G, $tileColors[$t].B))
        $tstroke = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(210, $tileColors[$t].R, $tileColors[$t].G, $tileColors[$t].B), [Math]::Max(1.0, 2.5*$s))
        $g.FillPath($tfill, $tp)
        $g.DrawPath($tstroke, $tp)
        $tfill.Dispose(); $tstroke.Dispose(); $tp.Dispose()
    }

    # Center glowing amber launch badge + play triangle
    $badgePath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $badgePath.AddEllipse((100*$s), (118*$s), (56*$s), (56*$s))
    $badgeBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 193, 7))
    $badgePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 19, 20, 24), [Math]::Max(1.5, 4*$s))
    $g.FillPath($badgeBrush, $badgePath)
    $g.DrawPath($badgePen, $badgePath)
    $badgeBrush.Dispose(); $badgePen.Dispose(); $badgePath.Dispose()

    $tri = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new((120*$s), (134*$s)),
        [System.Drawing.PointF]::new((142*$s), (146*$s)),
        [System.Drawing.PointF]::new((120*$s), (158*$s))
    )
    $triBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 19, 20, 24))
    $g.FillPolygon($triBrush, $tri)
    $triBrush.Dispose()

    # Overlapping golden-amber bottom pill bar (allgui signature)
    $pillRect = New-Object System.Drawing.RectangleF((74*$s), (206*$s), (108*$s), (30*$s))
    $pillPath = New-RoundedRectPath $pillRect.X $pillRect.Y $pillRect.Width $pillRect.Height (15*$s)
    $pillBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $pillRect,
        [System.Drawing.Color]::FromArgb(255, 255, 213, 79),
        [System.Drawing.Color]::FromArgb(255, 255, 179, 0),
        90.0
    )
    $g.FillPath($pillBrush, $pillPath)
    $pillPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(180, 19, 20, 24), [Math]::Max(1.0, 2*$s))
    $g.DrawPath($pillPen, $pillPath)
    $pillBrush.Dispose(); $pillPen.Dispose(); $pillPath.Dispose()

    $g.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 256)
$pngFrames = @()
foreach ($sz in $sizes) {
    $bmp = Render-LauncherIconBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngFrames += ,@($sz, $ms.ToArray())
    if ($sz -eq 256) {
        $bmp.Save((Join-Path $assetsDir 'allgui-launcher.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $ms.Dispose()
    $bmp.Dispose()
}

# Also export 64x64 raw RGBA for runtime eframe IconData
$bmp64 = Render-LauncherIconBitmap 64
$rgba = New-Object byte[] (64 * 64 * 4)
$k = 0
for ($y = 0; $y -lt 64; $y++) {
    for ($x = 0; $x -lt 64; $x++) {
        $c = $bmp64.GetPixel($x, $y)
        $rgba[$k] = $c.R
        $rgba[$k+1] = $c.G
        $rgba[$k+2] = $c.B
        $rgba[$k+3] = $c.A
        $k += 4
    }
}
[System.IO.File]::WriteAllBytes((Join-Path $assetsDir 'allgui-launcher-64.rgba'), $rgba)
$bmp64.Dispose()

# Assemble PNG-compressed multi-resolution .ico
$icoPath = Join-Path $assetsDir 'allgui-launcher.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0) # reserved
$bw.Write([uint16]1) # type = ICO
$bw.Write([uint16]$pngFrames.Count)

$offset = 6 + (16 * $pngFrames.Count)
foreach ($frame in $pngFrames) {
    $sz = [int]$frame[0]
    $bytes = [byte[]]$frame[1]
    $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dim)
    $bw.Write($dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $bytes.Length
}
foreach ($frame in $pngFrames) {
    $bw.Write([byte[]]$frame[1])
}
$bw.Flush()
$bw.Dispose()
$fs.Dispose()

Write-Host "Generated $icoPath, allgui-launcher.png, and allgui-launcher-64.rgba"
