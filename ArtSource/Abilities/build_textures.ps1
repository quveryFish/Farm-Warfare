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
New-Picture 'IconWave' 128 128 {
    param($g)
    # Гребінь хвилі, що закручується, і вода під ним
    $w = New-Object Drawing.Drawing2D.GraphicsPath
    $w.AddBezier(8, 104, 30, 96, 30, 24, 78, 20); $w.AddBezier(78, 20, 108, 18, 120, 46, 106, 62)
    $w.AddBezier(106, 62, 108, 44, 88, 40, 82, 54); $w.AddBezier(82, 54, 74, 76, 96, 98, 120, 100)
    $w.AddLine(120, 100, 120, 116); $w.AddLine(120, 116, 8, 116); $w.CloseFigure()
    $g.FillPath($white, $w)
    foreach ($p in @(112, 20, 6), @(100, 8, 4), @(122, 34, 4)) { $g.FillEllipse($white, ($p[0] - $p[2]), ($p[1] - $p[2]), ($p[2] * 2), ($p[2] * 2)) }
}New-Picture 'IconInvisible' 128 128 {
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
function Add-Circles($g, $list) {
    foreach ($c in $list) { $g.FillEllipse($white, [float]($c[0] - $c[2]), [float]($c[1] - $c[2]), [float]($c[2] * 2), [float]($c[2] * 2)) }
}
function Get-Curve([float[]]$xy) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    for ($i = 0; $i + 7 -lt $xy.Length; $i += 6) { $p.AddBezier($xy[$i], $xy[$i + 1], $xy[$i + 2], $xy[$i + 3], $xy[$i + 4], $xy[$i + 5], $xy[$i + 6], $xy[$i + 7]) }
    return , $p
}
New-Picture 'IconRam' 128 128 {
    param($g)
    # Закручений ріг і лінії розгону
    $g.DrawPath((Get-Pen 17), (Get-Curve 46, 104, 110, 112, 122, 30, 76, 24, 44, 22, 36, 66, 68, 70))
    foreach ($l in @(6, 40, 28), @(12, 62, 24), @(6, 84, 34)) { $g.DrawLine((Get-Pen 8), $l[0], $l[1], $l[2], $l[1]) }
}
New-Picture 'IconWool' 128 128 {
    param($g)
    Add-Circles $g (@(36, 76, 24), @(58, 54, 28), @(88, 62, 26), @(100, 84, 20), @(68, 84, 26), @(46, 90, 18), @(84, 92, 18))
    Add-Circles $g (@(20, 40, 7), @(106, 28, 8), @(84, 20, 5))
}
New-Picture 'IconStink' 128 128 {
    param($g)
    Add-Circles $g (@(36, 92, 20), @(60, 80, 24), @(88, 86, 22), @(66, 98, 20))
    foreach ($x in 34, 64, 94) { $g.DrawPath((Get-Pen 8), (Get-Curve $x, 52, ($x - 16), 40, ($x + 16), 28, $x, 12)) }
}
New-Picture 'IconBurrow' 128 128 {
    param($g)
    $g.FillEllipse($white, 10, 78, 108, 40)
    $g.FillEllipse($white, 44, 54, 40, 52)
    $g.DrawLine((Get-Pen 15), 54, 60, 46, 18); $g.DrawLine((Get-Pen 15), 74, 60, 82, 18)
    $g.CompositingMode = 'SourceCopy'
    $cut = Get-Pen 7; $cut.Color = [Drawing.Color]::Transparent
    $g.DrawArc($cut, 24, 84, 80, 24, 20, 140)
    $g.FillEllipse($none, 53, 68, 7, 9); $g.FillEllipse($none, 68, 68, 7, 9)
}
New-Picture 'IconReveal' 128 128 {
    param($g)
    # Постать за стіною у видошукачі
    $g.FillEllipse($white, 52, 34, 24, 24); $g.FillPie($white, 38, 62, 52, 60, 180, 180)
    foreach ($c in @(12, 12, 1, 1), @(116, 12, -1, 1), @(12, 116, 1, -1), @(116, 116, -1, -1)) {
        $g.DrawLines((Get-Pen 9), (Get-Points $c[0], ($c[1] + 24 * $c[3]), $c[0], $c[1], ($c[0] + 24 * $c[2]), $c[1]))
    }
}
New-Picture 'IconPeck' 128 128 {
    param($g)
    # Дзьоб вихоплює пістолет
    $g.FillPolygon($white, (Get-Points 4, 20, 58, 34, 34, 50)); $g.FillPolygon($white, (Get-Points 4, 78, 34, 58, 58, 66))
    $g.FillPolygon($white, (Get-Points 50, 40, 122, 40, 122, 62, 90, 62, 82, 102, 58, 102, 64, 62, 50, 62))
}
New-Picture 'IconRally' 128 128 {
    param($g)
    # Три кулі одна за одною
    foreach ($y in 16, 52, 88) {
        $g.FillRectangle($white, 34, $y, 48, 24)
        $g.FillPie($white, 62, $y, 44, 24, -90, 180)
        $g.DrawLine((Get-Pen 7), 8, ($y + 12), 22, ($y + 12))
    }
}
New-Picture 'IconCurl' 128 128 {
    param($g)
    foreach ($i in 0..13) {
        $a = $i / 14 * 2 * [math]::PI; $b = 0.17
        $g.FillPolygon($white, (Get-Points (64 + 36 * [math]::Cos($a - $b)), (64 + 36 * [math]::Sin($a - $b)), (64 + 60 * [math]::Cos($a)), (64 + 60 * [math]::Sin($a)), (64 + 36 * [math]::Cos($a + $b)), (64 + 36 * [math]::Sin($a + $b))))
    }
    $g.FillEllipse($white, 26, 26, 76, 76)
    $g.CompositingMode = 'SourceCopy'
    $cut = Get-Pen 7; $cut.Color = [Drawing.Color]::Transparent
    $g.DrawArc($cut, 42, 42, 44, 44, 60, 290); $g.DrawArc($cut, 54, 54, 20, 20, 90, 220)
}
New-Picture 'IconDecoy' 128 128 {
    param($g)
    # Лис і його копія пунктиром
    $head = Get-Points 20, 22, 42, 40, 66, 40, 88, 22, 86, 66, 54, 104, 22, 66
    $dash = Get-Pen 6; $dash.DashStyle = 'Dash'
    $g.TranslateTransform(20, 0); $g.DrawPolygon($dash, $head); $g.TranslateTransform(-34, 6)
    $g.CompositingMode = 'SourceCopy'; $g.FillPolygon($none, $head); $cut = Get-Pen 12; $cut.Color = [Drawing.Color]::Transparent; $g.DrawPolygon($cut, $head)
    $g.CompositingMode = 'SourceOver'; $g.FillPolygon($white, $head)
    $g.CompositingMode = 'SourceCopy'; $g.FillEllipse($none, 36, 56, 9, 9); $g.FillEllipse($none, 63, 56, 9, 9)
}
New-Picture 'IconShrink' 128 128 {
    param($g)
    Add-Circles $g (@(64, 70, 15), @(50, 53, 10), @(78, 53, 10))
    foreach ($c in @(10, 10, 1, 1), @(118, 10, -1, 1), @(10, 118, 1, -1), @(118, 118, -1, -1)) {
        $x = $c[0] + 26 * $c[2]; $y = $c[1] + 26 * $c[3]
        $g.DrawLine((Get-Pen 9), $c[0], $c[1], $x, $y)
        $g.DrawLines((Get-Pen 9), (Get-Points $x, ($y - 18 * $c[3]), $x, $y, ($x - 18 * $c[2]), $y))
    }
}
New-Picture 'IconRage' 128 128 {
    param($g)
    $g.DrawPath((Get-Pen 14), (Get-Curve 42, 50, 16, 50, 12, 30, 18, 12)); $g.DrawPath((Get-Pen 14), (Get-Curve 86, 50, 112, 50, 116, 30, 110, 12))
    $g.FillPolygon($white, (Get-Points 34, 42, 94, 42, 90, 82, 78, 114, 50, 114, 38, 82))
    $g.CompositingMode = 'SourceCopy'
    $cut = Get-Pen 7; $cut.Color = [Drawing.Color]::Transparent
    $g.DrawLine($cut, 44, 58, 58, 66); $g.DrawLine($cut, 84, 58, 70, 66)
    $g.FillEllipse($none, 53, 94, 8, 9); $g.FillEllipse($none, 67, 94, 8, 9)
}
New-Picture 'IconSwarm' 128 128 {
    param($g)
    foreach ($b in @(36, 42, 1.0), @(88, 62, 1.35), @(38, 96, 0.85)) {
        $k = $b[2]; $x = $b[0]; $y = $b[1]
        $g.FillEllipse($white, [float]($x - 15 * $k), [float]($y - 27 * $k), [float](13 * $k), [float](22 * $k)); $g.FillEllipse($white, [float]($x + 1 * $k), [float]($y - 29 * $k), [float](13 * $k), [float](23 * $k))
        $g.CompositingMode = 'SourceCopy'; $g.FillEllipse($none, [float]($x - 24 * $k), [float]($y - 13 * $k), [float](48 * $k), [float](29 * $k)); $g.CompositingMode = 'SourceOver'
        $g.FillEllipse($white, [float]($x - 21 * $k), [float]($y - 10 * $k), [float](42 * $k), [float](23 * $k))
        $g.CompositingMode = 'SourceCopy'; foreach ($s in -7, 4) { $g.FillRectangle($none, [float]($x + $s * $k), [float]($y - 12 * $k), [float](5 * $k), [float](27 * $k)) }; $g.CompositingMode = 'SourceOver'
    }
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

# Клубок диму: м'які кола, нерівний край
New-Picture 'Puff' 256 256 {
    param($g)
    $rng = New-Object Random 3
    $lumps = foreach ($i in 0..8) { $a = $i * 0.698; $d = 30 + 16 * $rng.NextDouble(); , @((128 + $d * [math]::Cos($a)), (128 + $d * [math]::Sin($a)), (54 + 14 * $rng.NextDouble())) }
    foreach ($l in @(, @(128, 128, 76)) + $lumps) {
        $soft = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(4, 255, 255, 255))
        foreach ($k in 1..30) { $r = $l[2] * $k / 30; $g.FillEllipse($soft, [float]($l[0] - $r), [float]($l[1] - $r), [float]($r * 2), [float]($r * 2)) }
    }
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