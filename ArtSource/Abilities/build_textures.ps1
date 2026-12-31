# Малює іконки здібностей, пляму молока та текстури ефектів:
# powershell -ExecutionPolicy Bypass -File build_textures.ps1 <папка для PNG>
param([string]$Out)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

# Малюємо вчетверо більшим і зменшуємо, тоді краї гладкі
function New-Picture([string]$name, [int]$w, [int]$h, [scriptblock]$draw) {
    $big = New-Object Drawing.Bitmap ($w * 4), ($h * 4)
    $g = [Drawing.Graphics]::FromImage($big)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform(4, 4)
    & $draw $g
    $g.Dispose()
    $small = New-Object Drawing.Bitmap $w, $h
    $g = [Drawing.Graphics]::FromImage($small)
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'HighQuality'
    $g.DrawImage($big, 0, 0, $w, $h)
    $g.Dispose(); $big.Dispose()
    $small.Save((Join-Path $Out "$name.png"))
    $small.Dispose()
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
$none = New-Object Drawing.SolidBrush ([Drawing.Color]::Transparent)

New-Picture 'IconEgg' 128 128 {
    param($g)
    $egg = New-Object Drawing.Drawing2D.GraphicsPath
    $egg.AddBezier(56, 32, 80, 32, 92, 62, 92, 80); $egg.AddBezier(92, 80, 92, 104, 76, 116, 56, 116)
    $egg.AddBezier(56, 116, 36, 116, 20, 104, 20, 80); $egg.AddBezier(20, 80, 20, 62, 32, 32, 56, 32)
    $g.FillPath($white, $egg)
    $g.CompositingMode = 'SourceCopy'
    $crack = Get-Pen 6; $crack.Color = [Drawing.Color]::Transparent
    $g.DrawLines($crack, (Get-Points 18, 78, 34, 68, 46, 82, 60, 66, 74, 82, 94, 70))
    $g.CompositingMode = 'SourceOver'
    # Іскри гніту
    foreach ($a in 0, 60, 120, 180, 240, 300) {
        $r = $a * [math]::PI / 180
        $g.DrawLine((Get-Pen 5), [float](98 + 9 * [math]::Cos($r)), [float](28 + 9 * [math]::Sin($r)), [float](98 + 19 * [math]::Cos($r)), [float](28 + 19 * [math]::Sin($r)))
    }
}
New-Picture 'IconBark' 128 128 {
    param($g)
    $g.FillPolygon($white, (Get-Points 12, 48, 32, 48, 58, 26, 58, 102, 32, 80, 12, 80))
    foreach ($r in 18, 36, 54) { $g.DrawArc((Get-Pen 8), [float](58 - $r), [float](64 - $r), [float]($r * 2), [float]($r * 2), -42, 84) }
}
New-Picture 'IconInvisible' 128 128 {
    param($g)
    $eye = New-Object Drawing.Drawing2D.GraphicsPath
    $eye.AddBezier(10, 64, 38, 26, 90, 26, 118, 64); $eye.AddBezier(118, 64, 90, 102, 38, 102, 10, 64)
    $g.DrawPath((Get-Pen 9), $eye)
    $g.FillEllipse($white, 46, 46, 36, 36)
    $g.CompositingMode = 'SourceCopy'
    $cut = Get-Pen 24; $cut.Color = [Drawing.Color]::Transparent
    $g.DrawLine($cut, 24, 108, 104, 20)
    $g.CompositingMode = 'SourceOver'
    $g.DrawLine((Get-Pen 9), 24, 108, 104, 20)
}
New-Picture 'IconFlight' 128 128 {
    param($g)
    # Крило: пера віялом від плеча
    foreach ($f in @(10, 26, 60, 10), @(14, 52, 56, 40), @(28, 76, 62, 64), @(50, 96, 76, 84), @(76, 108, 92, 96)) {
        $p = New-Object Drawing.Drawing2D.GraphicsPath
        $p.AddBezier(108, 30, $f[2], $f[3], $f[2], $f[3], $f[0], $f[1])
        $g.DrawPath((Get-Pen 15), $p)
    }
    $g.FillEllipse($white, 92, 18, 28, 34)
}
New-Picture 'IconGallop' 128 128 {
    param($g)
    $g.DrawArc((Get-Pen 17), 44, 24, 66, 72, 118, 304)
    $g.CompositingMode = 'SourceCopy'
    foreach ($h in @(52, 66), @(56, 40), @(77, 24), @(98, 40), @(102, 66)) { $g.FillEllipse($none, [float]($h[0] - 3.5), [float]($h[1] - 3.5), 7, 7) }
    $g.CompositingMode = 'SourceOver'
    foreach ($l in @(8, 40, 34), @(16, 62, 34), @(8, 84, 38)) { $g.DrawLine((Get-Pen 8), $l[0], $l[1], $l[2], $l[1]) }
}
New-Picture 'IconMilk' 128 128 {
    param($g)
    foreach ($c in @(64, 70, 34), @(34, 56, 17), @(96, 52, 18), @(88, 92, 18), @(40, 94, 17), @(64, 34, 14), @(14, 34, 7), @(112, 24, 8), @(116, 84, 7), @(16, 104, 8), @(66, 116, 7)) {
        $g.FillEllipse($white, [float]($c[0] - $c[2]), [float]($c[1] - $c[2]), [float]($c[2] * 2), [float]($c[2] * 2))
    }
}
New-Picture 'IconShield' 128 128 {
    param($g)
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddBezier(64, 10, 80, 22, 96, 26, 112, 26); $p.AddBezier(112, 26, 112, 74, 98, 102, 64, 118)
    $p.AddBezier(64, 118, 30, 102, 16, 74, 16, 26); $p.AddBezier(16, 26, 32, 26, 48, 22, 64, 10)
    $g.DrawPath((Get-Pen 9), $p)
    # П'ятачок
    $g.FillEllipse($white, 36, 44, 56, 42)
    $g.CompositingMode = 'SourceCopy'
    $g.FillEllipse($none, 48, 56, 10, 18); $g.FillEllipse($none, 70, 56, 10, 18)
}
New-Picture 'Star' 128 128 {
    param($g)
    $xy = foreach ($i in 0..9) { $r = if ($i % 2) { 25 } else { 58 }; $a = $i * [math]::PI / 5 - [math]::PI / 2; 64 + $r * [math]::Cos($a); 66 + $r * [math]::Sin($a) }
    $g.FillPolygon($white, (Get-Points $xy)); $g.DrawPolygon((Get-Pen 6), (Get-Points $xy))
}
New-Picture 'Ring' 256 256 {
    param($g)
    foreach ($i in 0..13) {
        $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb([int](14 * $i), 255, 255, 255)), 3
        $r = 88 + $i * 2.6
        $g.DrawEllipse($pen, [float](128 - $r), [float](128 - $r), [float]($r * 2), [float]($r * 2))
    }
}
New-Picture 'Drop' 64 64 {
    param($g)
    $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(110, 255, 255, 255))), 3, 3, 58, 58)
    $g.FillEllipse($white, 9, 9, 46, 46)
}

New-Picture 'Glow' 128 128 {
    param($g)
    # Шари додаються один до одного, тому до середини яскравішає плавно
    $soft = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(9, 255, 255, 255))
    foreach ($r in 1..62) { $g.FillEllipse($soft, [float](64 - $r), [float](64 - $r), [float]($r * 2), [float]($r * 2)) }
}

# Пляма: велика калюжа, промені з краплями на кінцях. Другий шар трохи менший і світліший, тож край темніший
function Add-Splat($g, [float]$w, [float]$h, [int]$seed, [float]$size) {
    $layers = @(@(0, 214, 220, 232), @(0.012, 246, 248, 252))
    foreach ($layer in $layers) {
        $rng = New-Object Random $seed
        $inset = $layer[0] * $w
        $brush = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb($layer[1], $layer[2], $layer[3]))
        $blob = { param($x, $y, $r) $r -= $inset; if ($r -gt 0) { $g.FillEllipse($brush, [float]($x - $r), [float]($y - $r), [float](2 * $r), [float](2 * $r)) } }
        $cx = $w / 2; $cy = $h / 2; $rx = $w * 0.33 * $size; $ry = $h * 0.33 * $size
        $g.FillEllipse($brush, [float]($cx - $rx + $inset), [float]($cy - $ry + $inset), [float](2 * ($rx - $inset)), [float](2 * ($ry - $inset)))
        foreach ($i in 0..25) {
            $a = $i / 26 * 2 * [math]::PI + $rng.NextDouble() * 0.2
            $x = [math]::Cos($a); $y = [math]::Sin($a)
            & $blob ($cx + $x * $rx) ($cy + $y * $ry) ($h * $size * (0.05 + 0.07 * $rng.NextDouble()))
            $reach = 1.1 + 0.42 * $rng.NextDouble(); $r = $h * $size * (0.012 + 0.026 * $rng.NextDouble())
            foreach ($k in 0..60) { $t = 0.9 + ($reach - 0.9) * $k / 60; & $blob ($cx + $x * $rx * $t) ($cy + $y * $ry * $t) ($r * (1.5 - 0.8 * $k / 60)) }
            & $blob ($cx + $x * $rx * $reach) ($cy + $y * $ry * $reach) ($r * 1.4)
            if ($rng.NextDouble() -lt 0.5) { & $blob ($cx + $x * $rx * ($reach + 0.16)) ($cy + $y * $ry * ($reach + 0.16)) ($r * 0.8) }
        }
    }
}
New-Picture 'MilkScreen' 1024 576 { param($g) Add-Splat $g 1024 576 12 0.95 }
New-Picture 'Splat' 256 256 { param($g) Add-Splat $g 256 256 5 0.93 }