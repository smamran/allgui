$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$logoDir = Join-Path (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets') 'logo'
if (-not (Test-Path $logoDir)) {
    New-Item -ItemType Directory -Path $logoDir | Out-Null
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

function New-HexPoints {
    param([float]$cx, [float]$cy, [float]$r)
    $pts = @()
    for ($i = 0; $i -lt 6; $i++) {
        $ang = [Math]::PI / 180.0 * (60 * $i - 90)
        $pts += [System.Drawing.PointF]::new(
            [float]($cx + $r * [Math]::Cos($ang)),
            [float]($cy + $r * [Math]::Sin($ang))
        )
    }
    return [System.Drawing.PointF[]]$pts
}

function Draw-CenteredText {
    param(
        [System.Drawing.Graphics]$g,
        [string]$text,
        [string]$fontFamily,
        [float]$size,
        [System.Drawing.FontStyle]$style,
        [System.Drawing.Color]$color,
        [float]$cx,
        [float]$cy
    )
    $font = New-Object System.Drawing.Font($fontFamily, $size, $style, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $brush = New-Object System.Drawing.SolidBrush($color)
    $rect = New-Object System.Drawing.RectangleF(($cx - 64), ($cy - 64), 128, 128)
    $g.DrawString($text, $font, $brush, $rect, $sf)
    $brush.Dispose(); $sf.Dispose(); $font.Dispose()
}

function New-LogoCanvas {
    $bmp = New-Object System.Drawing.Bitmap(128, 128, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    return @($bmp, $g)
}

function Save-Logo {
    param($bmp, $g, [string]$name)
    $outPath = Join-Path $logoDir "$name.png"
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
}

# 1. cgui — C Hexagon (classic C blue facets + white C ring/letter)
& {
    $bmp, $g = New-LogoCanvas
    $hex = New-HexPoints 64 64 56
    $bTop = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 101, 154, 210))
    $bBot = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 0, 68, 130))
    $bMid = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 0, 89, 156))
    $g.FillPolygon($bTop, $hex)
    $g.FillPolygon($bBot, [System.Drawing.PointF[]]@($hex[1], $hex[2], $hex[3], $hex[4], [System.Drawing.PointF]::new(64, 64)))
    $g.FillPolygon($bMid, [System.Drawing.PointF[]]@($hex[1], $hex[2], [System.Drawing.PointF]::new(64, 64)))
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), 2.0)
    $g.DrawPolygon($pen, $hex)
    $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 16.0)
    $ringPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Flat
    $ringPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Flat
    $g.DrawArc($ringPen, 37, 37, 54, 54, 34, 292)
    $ringPen.Dispose(); $pen.Dispose(); $bTop.Dispose(); $bBot.Dispose(); $bMid.Dispose()
    Save-Logo $bmp $g 'cgui'
}

# 2. cppgui — C++ Hexagon (cobalt facets + white C arc + ++)
& {
    $bmp, $g = New-LogoCanvas
    $hex = New-HexPoints 64 64 56
    $bTop = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 101, 154, 210))
    $bBot = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 0, 68, 130))
    $bMid = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 0, 89, 156))
    $g.FillPolygon($bTop, $hex)
    $g.FillPolygon($bBot, [System.Drawing.PointF[]]@($hex[1], $hex[2], $hex[3], $hex[4], [System.Drawing.PointF]::new(64, 64)))
    $g.FillPolygon($bMid, [System.Drawing.PointF[]]@($hex[1], $hex[2], [System.Drawing.PointF]::new(64, 64)))
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), 2.0)
    $g.DrawPolygon($pen, $hex)
    $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 14.0)
    $g.DrawArc($ringPen, 30, 39, 50, 50, 35, 290)
    # Two crisp pluses
    $pPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 4.2)
    foreach ($px in @(78, 97)) {
        $g.DrawLine($pPen, ($px - 7), 64, ($px + 7), 64)
        $g.DrawLine($pPen, $px, 57, $px, 71)
    }
    $pPen.Dispose(); $ringPen.Dispose(); $pen.Dispose(); $bTop.Dispose(); $bBot.Dispose(); $bMid.Dispose()
    Save-Logo $bmp $g 'cppgui'
}

# 3. dotgui — .NET 4.8 Violet Badge
& {
    $bmp, $g = New-LogoCanvas
    $path = New-RoundedRectPath 10 10 108 108 24
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.RectangleF]::new(10, 10, 108, 108),
        [System.Drawing.Color]::FromArgb(255, 118, 66, 236),
        [System.Drawing.Color]::FromArgb(255, 67, 30, 178),
        45.0
    )
    $g.FillPath($grad, $path)
    $bPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(130, 255, 255, 255), 2.0)
    $g.DrawPath($bPen, $path)
    Draw-CenteredText $g ".NET" "Segoe UI" 36 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::White) 64 56
    Draw-CenteredText $g "4.8" "Consolas" 18 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::FromArgb(230, 224, 210, 255)) 64 88
    $bPen.Dispose(); $grad.Dispose(); $path.Dispose()
    Save-Logo $bmp $g 'dotgui'
}

# 4. dotwinformgui — WinForms Window Badge (.NET purple/indigo form UI)
& {
    $bmp, $g = New-LogoCanvas
    $bg = New-RoundedRectPath 10 14 108 100 18
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.RectangleF]::new(10, 14, 108, 100),
        [System.Drawing.Color]::FromArgb(255, 99, 102, 241),
        [System.Drawing.Color]::FromArgb(255, 81, 43, 212),
        90.0
    )
    $g.FillPath($grad, $bg)
    # Window inner panel
    $inner = New-RoundedRectPath 20 38 88 66 10
    $iBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 22, 24, 34))
    $g.FillPath($iBrush, $inner)
    # Titlebar dots
    $dotBr = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(230, 255, 255, 255))
    $g.FillEllipse($dotBr, 24, 22, 8, 8)
    $g.FillEllipse($dotBr, 37, 22, 8, 8)
    $g.FillEllipse($dotBr, 50, 22, 8, 8)
    Draw-CenteredText $g "WF" "Segoe UI" 34 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::White) 64 71
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), 2.0)
    $g.DrawPath($pen, $bg)
    $pen.Dispose(); $dotBr.Dispose(); $iBrush.Dispose(); $inner.Dispose(); $grad.Dispose(); $bg.Dispose()
    Save-Logo $bmp $g 'dotwinformgui'
}

# 5. dotwinuigui — WinUI 3 Fluent 4-Pane Windows Emblem
& {
    $bmp, $g = New-LogoCanvas
    $bg = New-RoundedRectPath 10 10 108 108 24
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 16, 26, 46))
    $g.FillPath($bgBrush, $bg)
    $bPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(160, 56, 189, 248), 2.2)
    $g.DrawPath($bPen, $bg)

    $paneColors = @(
        [System.Drawing.Color]::FromArgb(255, 80, 210, 255),
        [System.Drawing.Color]::FromArgb(255, 38, 169, 245),
        [System.Drawing.Color]::FromArgb(255, 20, 140, 228),
        [System.Drawing.Color]::FromArgb(255, 0, 110, 205)
    )
    $coords = @(@(27, 27), @(66, 27), @(27, 66), @(66, 66))
    for ($i = 0; $i -lt 4; $i++) {
        $p = New-RoundedRectPath $coords[$i][0] $coords[$i][1] 35 35 6
        $br = New-Object System.Drawing.SolidBrush($paneColors[$i])
        $g.FillPath($br, $p)
        $br.Dispose(); $p.Dispose()
    }
    $bPen.Dispose(); $bgBrush.Dispose(); $bg.Dispose()
    Save-Logo $bmp $g 'dotwinuigui'
}

# 6. dotwpfgui — WPF Vector Diamond / XAML Emblem
& {
    $bmp, $g = New-LogoCanvas
    $bg = New-RoundedRectPath 10 10 108 108 24
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.RectangleF]::new(10, 10, 108, 108),
        [System.Drawing.Color]::FromArgb(255, 37, 99, 235),
        [System.Drawing.Color]::FromArgb(255, 14, 116, 144),
        45.0
    )
    $g.FillPath($grad, $bg)
    $bPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), 2.0)
    $g.DrawPath($bPen, $bg)
    # Vector diamond outline behind WPF text
    $diam = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new(64, 20),
        [System.Drawing.PointF]::new(108, 64),
        [System.Drawing.PointF]::new(64, 108),
        [System.Drawing.PointF]::new(20, 64)
    )
    $dBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(55, 255, 255, 255))
    $g.FillPolygon($dBrush, $diam)
    Draw-CenteredText $g "WPF" "Segoe UI" 34 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::White) 64 65
    $dBrush.Dispose(); $bPen.Dispose(); $grad.Dispose(); $bg.Dispose()
    Save-Logo $bmp $g 'dotwpfgui'
}

# 7. electrongui — Electron Atom Orbits
& {
    $bmp, $g = New-LogoCanvas
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 27, 36, 50))
    $g.FillEllipse($bgBrush, 10, 10, 108, 108)
    $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(235, 159, 234, 249), 4.5)
    $outerPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 71, 132, 143), 2.5)
    $g.DrawEllipse($outerPen, 10, 10, 108, 108)

    foreach ($angle in @(30, -30, 90)) {
        $state = $g.Save()
        $g.TranslateTransform(64, 64)
        $g.RotateTransform($angle)
        $g.DrawEllipse($ringPen, -42, -17, 84, 34)
        $g.Restore($state)
    }
    $nuc = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 159, 234, 249))
    $g.FillEllipse($nuc, 55, 55, 18, 18)
    # Orbiting electron dots
    $g.FillEllipse($nuc, 22, 46, 9, 9)
    $g.FillEllipse($nuc, 96, 73, 9, 9)
    $nuc.Dispose(); $outerPen.Dispose(); $ringPen.Dispose(); $bgBrush.Dispose()
    Save-Logo $bmp $g 'electrongui'
}

# 8. gogui — Go Cyan Badge with Speed Lines + GO
& {
    $bmp, $g = New-LogoCanvas
    $bg = New-RoundedRectPath 10 18 108 92 26
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.RectangleF]::new(10, 18, 108, 92),
        [System.Drawing.Color]::FromArgb(255, 0, 196, 232),
        [System.Drawing.Color]::FromArgb(255, 0, 145, 192),
        90.0
    )
    $g.FillPath($grad, $bg)
    $bPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), 2.0)
    $g.DrawPath($bPen, $bg)
    # Speed lines on left
    $sPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(230, 255, 255, 255), 4.0)
    $sPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $sPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($sPen, 20, 52, 34, 52)
    $g.DrawLine($sPen, 16, 64, 31, 64)
    $g.DrawLine($sPen, 22, 76, 35, 76)
    Draw-CenteredText $g "GO" "Segoe UI" 42 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::White) 73 65
    $sPen.Dispose(); $bPen.Dispose(); $grad.Dispose(); $bg.Dispose()
    Save-Logo $bmp $g 'gogui'
}

# 9. javagui — Java Steaming Coffee Cup
& {
    $bmp, $g = New-LogoCanvas
    $bg = New-RoundedRectPath 10 10 108 108 24
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 28, 32, 46))
    $g.FillPath($bgBrush, $bg)
    $bPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 248, 152, 32), 2.0)
    $g.DrawPath($bPen, $bg)

    # Steam wisps (warm orange)
    $steamPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 248, 152, 32), 5.0)
    $steamPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $steamPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawBezier($steamPen, 52, 48, 42, 37, 62, 30, 52, 20)
    $g.DrawBezier($steamPen, 72, 48, 62, 37, 82, 30, 72, 20)

    # Cup body (Java blue)
    $cupPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $cupPath.AddArc(34, 52, 54, 42, 0, 180)
    $cupPath.AddLine(34, 73, 34, 55)
    $cupPath.AddLine(34, 55, 88, 55)
    $cupPath.AddLine(88, 55, 88, 73)
    $cupPath.CloseFigure()
    $cupBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 83, 130, 161))
    $g.FillPath($cupBrush, $cupPath)

    # Cup handle
    $hPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 83, 130, 161), 5.5)
    $g.DrawArc($hPen, 81, 58, 18, 22, -90, 180)

    # Saucer wave
    $saucerPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 248, 152, 32), 5.5)
    $saucerPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $saucerPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($saucerPen, 26, 86, 72, 16, 15, 150)

    $saucerPen.Dispose(); $hPen.Dispose(); $cupBrush.Dispose(); $cupPath.Dispose()
    $steamPen.Dispose(); $bPen.Dispose(); $bgBrush.Dispose(); $bg.Dispose()
    Save-Logo $bmp $g 'javagui'
}

# 10. pygui — Python Dual Interlocking Snakes
& {
    $bmp, $g = New-LogoCanvas
    $blue = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 55, 118, 171))
    $yellow = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 212, 59))
    $gapPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 19, 20, 24), 4.0)
    $eye = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 19, 20, 24))

    # Top-left blue snake head + body
    $pTop = New-RoundedRectPath 38 14 50 40 16
    $g.FillPath($blue, $pTop)
    $pMidL = New-RoundedRectPath 14 38 72 30 15
    $g.FillPath($blue, $pMidL)

    # Bottom-right yellow snake head + body with crisp separation outline
    $pBot = New-RoundedRectPath 40 74 50 40 16
    $pMidR = New-RoundedRectPath 42 60 72 30 15
    $g.DrawPath($gapPen, $pBot)
    $g.DrawPath($gapPen, $pMidR)
    $g.FillPath($yellow, $pBot)
    $g.FillPath($yellow, $pMidR)

    # Cutout / eyes
    $g.FillEllipse($eye, 49, 23, 8, 8)
    $g.FillEllipse($eye, 71, 97, 8, 8)

    $pMidR.Dispose(); $pBot.Dispose()
    $pMidL.Dispose(); $pTop.Dispose(); $eye.Dispose(); $gapPen.Dispose(); $yellow.Dispose(); $blue.Dispose()
    Save-Logo $bmp $g 'pygui'
}

# 11. qtgui — Qt Iconic Green Chamfered Badge
& {
    $bmp, $g = New-LogoCanvas
    $chamfer = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new(28, 12),
        [System.Drawing.PointF]::new(116, 12),
        [System.Drawing.PointF]::new(116, 98),
        [System.Drawing.PointF]::new(98, 116),
        [System.Drawing.PointF]::new(12, 116),
        [System.Drawing.PointF]::new(12, 28)
    )
    $qtBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 65, 205, 82))
    $g.FillPolygon($qtBrush, $chamfer)
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), 2.0)
    $g.DrawPolygon($pen, $chamfer)
    Draw-CenteredText $g "Qt" "Segoe UI" 54 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::White) 64 65
    $pen.Dispose(); $qtBrush.Dispose()
    Save-Logo $bmp $g 'qtgui'
}

# 12. rustgui — Rust Gear Cog + R
& {
    $bmp, $g = New-LogoCanvas
    $rustBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 222, 92, 42))
    $innerBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 24, 24, 28))

    # Draw 12 gear teeth
    for ($i = 0; $i -lt 12; $i++) {
        $state = $g.Save()
        $g.TranslateTransform(64, 64)
        $g.RotateTransform($i * 30)
        $tooth = New-RoundedRectPath -8 -57 16 18 3
        $g.FillPath($rustBrush, $tooth)
        $tooth.Dispose()
        $g.Restore($state)
    }
    $g.FillEllipse($rustBrush, 18, 18, 92, 92)
    $g.FillEllipse($innerBrush, 29, 29, 70, 70)
    $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 255, 210, 170), 2.5)
    $g.DrawEllipse($ringPen, 29, 29, 70, 70)
    Draw-CenteredText $g "R" "Georgia" 52 ([System.Drawing.FontStyle]::Bold) ([System.Drawing.Color]::White) 64 66
    $ringPen.Dispose(); $innerBrush.Dispose(); $rustBrush.Dispose()
    Save-Logo $bmp $g 'rustgui'
}

# 13. taurigui — Tauri Cyan & Gold Orbiting Crescents
& {
    $bmp, $g = New-LogoCanvas
    $bg = New-RoundedRectPath 10 10 108 108 24
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 20, 24, 34))
    $g.FillPath($bgBrush, $bg)
    $bPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(110, 36, 200, 219), 2.0)
    $g.DrawPath($bPen, $bg)

    $cyanPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 36, 200, 219), 11.0)
    $cyanPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $cyanPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $goldPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 193, 49), 11.0)
    $goldPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $goldPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $g.DrawArc($cyanPen, 24, 24, 80, 80, 145, 130)
    $g.DrawArc($goldPen, 24, 24, 80, 80, -35, 130)

    $cyanDot = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 36, 200, 219))
    $goldDot = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 193, 49))
    $g.FillEllipse($cyanDot, 45, 45, 18, 18)
    $g.FillEllipse($goldDot, 65, 65, 18, 18)

    $goldDot.Dispose(); $cyanDot.Dispose(); $goldPen.Dispose(); $cyanPen.Dispose()
    $bPen.Dispose(); $bgBrush.Dispose(); $bg.Dispose()
    Save-Logo $bmp $g 'taurigui'
}

Write-Output "Generated 13 logos in $logoDir"
Get-ChildItem $logoDir | Select-Object Name, Length
