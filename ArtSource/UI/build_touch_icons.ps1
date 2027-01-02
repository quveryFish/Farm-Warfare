# Draws the touch button icons:
# powershell -ExecutionPolicy Bypass -File build_touch_icons.ps1 <folder for PNG files>
param([string]$Out)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

function New-Icon([string]$name, [scriptblock]$draw) {
    $big = New-Object Drawing.Bitmap 512, 512
    $g = [Drawing.Graphics]::FromImage($big)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform(4, 4)
    & $draw $g
    $g.Dispose()
    $small = New-Object Drawing.Bitmap 128, 128
    $g = [Drawing.Graphics]::FromImage($small)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $g.DrawImage($big, 0, 0, 128, 128)
    $g.Dispose(); $big.Dispose()
    $small.Save((Join-Path $Out "$name.png")); $small.Dispose()
}
function Get-Pen([float]$width) {
    $pen = New-Object Drawing.Pen ([Drawing.Color]::White), $width
    $pen.StartCap = $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    return $pen
}
function Get-Points([float[]]$xy) {
    $p = for ($i = 0; $i -lt $xy.Length; $i += 2) { New-Object Drawing.PointF $xy[$i], $xy[$i + 1] }
    return , [Drawing.PointF[]]$p
}
$white = [Drawing.Brushes]::White

New-Icon 'Disc' { param($g) $g.FillEllipse($white, 2, 2, 124, 124) }
New-Icon 'Ring' { param($g) $g.DrawEllipse((Get-Pen 4), 4, 4, 120, 120) }
New-Icon 'Attack' {
    param($g)
    # Three bullets
    foreach ($x in 22, 52, 82) {
        $p = New-Object Drawing.Drawing2D.GraphicsPath
        $p.AddBezier($x, 58, $x, 34, ($x + 8), 18, ($x + 12), 14)
        $p.AddBezier(($x + 12), 14, ($x + 16), 18, ($x + 24), 34, ($x + 24), 58)
        $p.CloseFigure(); $g.FillPath($white, $p)
        $g.FillRectangle($white, $x, 64, 24, 40); $g.FillRectangle($white, ($x - 2), 108, 28, 7)
    }
}
New-Icon 'Aim' {
    param($g)
    $pen = Get-Pen 8
    $g.DrawEllipse($pen, 26, 26, 76, 76)
    $g.DrawLine($pen, 64, 8, 64, 42); $g.DrawLine($pen, 64, 86, 64, 120)
    $g.DrawLine($pen, 8, 64, 42, 64); $g.DrawLine($pen, 86, 64, 120, 64)
    $g.FillEllipse($white, 59, 59, 10, 10)
}
New-Icon 'Jump' {
    param($g)
    $g.DrawLines((Get-Pen 14), (Get-Points 28, 58, 64, 22, 100, 58))
    $g.DrawLine((Get-Pen 14), 64, 26, 64, 86); $g.DrawLine((Get-Pen 10), 30, 110, 98, 110)
}
New-Icon 'Crouch' {
    param($g)
    $g.DrawLines((Get-Pen 14), (Get-Points 28, 50, 64, 86, 100, 50))
    $g.DrawLine((Get-Pen 14), 64, 20, 64, 82); $g.DrawLine((Get-Pen 10), 30, 110, 98, 110)
}
New-Icon 'Reload' {
    param($g)
    $g.DrawArc((Get-Pen 12), 22, 22, 84, 84, 10, 290)
    $g.FillPolygon($white, (Get-Points 66, 46, 108, 54, 100, 10))
}
New-Icon 'Eat' {
    param($g)
    # Wheat ear
    $g.DrawLine((Get-Pen 7), 64, 118, 64, 30)
    foreach ($y in 40, 62, 84) {
        foreach ($side in -1, 1) {
            $state = $g.Save()
            $g.TranslateTransform((64 + $side * 19), $y); $g.RotateTransform($side * 38)
            $g.FillEllipse($white, -9, -18, 18, 36)
            $g.Restore($state)
        }
    }
    $g.FillEllipse($white, 55, 4, 18, 34)
}
New-Icon 'Voice' {
    param($g)
    $g.FillEllipse($white, 14, 20, 100, 72); $g.FillPolygon($white, (Get-Points 34, 78, 28, 116, 66, 88))
    $g.CompositingMode = 'SourceCopy'
    $pen = Get-Pen 12; $pen.Color = [Drawing.Color]::Transparent
    $g.DrawLine($pen, 64, 36, 64, 58); $g.DrawLine($pen, 64, 76, 64, 77)
}
New-Icon 'Disguise' {
    param($g)
    # Paw print
    $g.FillEllipse($white, 34, 60, 60, 54)
    $g.FillEllipse($white, 8, 46, 24, 34); $g.FillEllipse($white, 34, 16, 25, 38)
    $g.FillEllipse($white, 69, 16, 25, 38); $g.FillEllipse($white, 96, 46, 24, 34)
}
New-Icon 'Pause' { param($g) $g.DrawLine((Get-Pen 18), 44, 30, 44, 98); $g.DrawLine((Get-Pen 18), 84, 30, 84, 98) }
New-Icon 'Emote' {
    param($g)
    # Smiling face
    $g.FillEllipse($white, 12, 12, 104, 104)
    $g.CompositingMode = 'SourceCopy'
    $clear = New-Object Drawing.SolidBrush ([Drawing.Color]::Transparent)
    $g.FillEllipse($clear, 38, 40, 15, 22); $g.FillEllipse($clear, 75, 40, 15, 22)
    $g.FillPie($clear, 34, 44, 60, 56, 0, 180)
}
New-Icon 'Graffiti' {
    param($g)
    # Spray can
    $g.FillRectangle($white, 50, 50, 46, 68); $g.FillPie($white, 50, 32, 46, 36, 180, 180)
    $g.FillRectangle($white, 63, 14, 20, 15)
    foreach ($p in @(46, 20, 5), @(32, 12, 5), @(32, 28, 5), @(16, 6, 6), @(16, 21, 6), @(16, 36, 6)) { $g.FillEllipse($white, ($p[0] - $p[2]), ($p[1] - $p[2] + 2), ($p[2] * 2), ($p[2] * 2)) }
}
