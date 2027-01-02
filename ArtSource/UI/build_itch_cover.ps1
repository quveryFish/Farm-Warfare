# Складає обкладинку itch.io (630x500 і вдвічі більшу) з картинок, які зробив build_itch_cover.py.
param([string]$From, [string]$Out)
Add-Type -AssemblyName System.Drawing

$W = 1260; $H = 1000
$cover = New-Object Drawing.Bitmap $W, $H
$g = [Drawing.Graphics]::FromImage($cover)
$g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'

function Add-Layer([string]$name) {
    $image = [Drawing.Image]::FromFile((Join-Path $From "$name.png"))
    $g.DrawImage($image, 0, $H - $W, $W, $W)
    $image.Dispose()
}

# Рядок заданої ширини: темна обводка, тінь і заливка згори вниз
function Add-Title([string]$text, [single]$width, [single]$middle, [single]$top, [Drawing.Color]$light, [Drawing.Color]$dark) {
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $family = New-Object Drawing.FontFamily 'Impact'
    $path.AddString($text, $family, 0, 200, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic)
    $box = $path.GetBounds()
    $scale = $width / $box.Width
    $move = New-Object Drawing.Drawing2D.Matrix
    $move.Translate($middle - $width / 2, $top)
    $move.Scale($scale, $scale)
    $move.Translate(-$box.X, -$box.Y)
    $path.Transform($move)
    $box = $path.GetBounds()

    $ink = [Drawing.Color]::FromArgb(255, 38, 20, 12)
    $pen = New-Object Drawing.Pen $ink, 30
    $pen.LineJoin = 'Round'
    $shadow = $path.Clone()
    $down = New-Object Drawing.Drawing2D.Matrix
    $down.Translate(0, 12)
    $shadow.Transform($down)
    $g.DrawPath($pen, $shadow)
    $g.DrawPath($pen, $path)
    $fill = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.PointF 0, ($box.Top - 1)), (New-Object Drawing.PointF 0, ($box.Bottom + 1)), $light, $dark
    $g.FillPath($fill, $path)
    return $box.Bottom
}

Add-Layer 'CoverBack'
Add-Layer 'CoverFront'
$white = [Drawing.Color]::FromArgb(255, 255, 255, 255); $cream = [Drawing.Color]::FromArgb(255, 255, 226, 160)
$red = [Drawing.Color]::FromArgb(255, 255, 92, 58); $deep = [Drawing.Color]::FromArgb(255, 205, 30, 24)
$bottom = Add-Title 'FARM' 370 ($W / 2) 30 $white $cream
$null = Add-Title 'WARFARE' 740 ($W / 2) ($bottom + 34) $red $deep

$cover.Save((Join-Path $Out 'cover_1260x1000.png'))
$small = New-Object Drawing.Bitmap 630, 500
$s = [Drawing.Graphics]::FromImage($small)
$s.InterpolationMode = 'HighQualityBicubic'; $s.PixelOffsetMode = 'HighQuality'
$s.DrawImage($cover, (New-Object Drawing.Rectangle 0, 0, 630, 500))
$small.Save((Join-Path $Out 'cover_630x500.png'))
$s.Dispose(); $small.Dispose(); $g.Dispose(); $cover.Dispose()
