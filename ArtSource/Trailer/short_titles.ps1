# Субтитри й логотип для Shorts (1080x1920, прозоре тло). Запуск: short_titles.ps1 <captions.json> <папка>
param([string]$Json, [string]$Out)
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null
$white = [Drawing.Color]::White; $cream = [Drawing.Color]::FromArgb(255, 226, 160)
$red = [Drawing.Color]::FromArgb(255, 92, 58); $deep = [Drawing.Color]::FromArgb(205, 30, 24)

# Рядок заданої висоти великих літер із серединою в точці (x, y)
function Add-Line($g, [string]$text, [single]$height, [single]$x, [single]$y, $light, $dark) {
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $path.AddString($text, (New-Object Drawing.FontFamily 'Impact'), 0, 200, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic)
    $cap = New-Object Drawing.Drawing2D.GraphicsPath
    $cap.AddString('H', (New-Object Drawing.FontFamily 'Impact'), 0, 200, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic)
    $box = $path.GetBounds(); $caps = $cap.GetBounds(); $k = $height / $caps.Height
    $move = New-Object Drawing.Drawing2D.Matrix
    $move.Translate($x, $y); $move.Scale($k, $k); $move.Translate(-($box.X + $box.Width / 2), -($caps.Y + $caps.Height / 2)); $path.Transform($move)
    $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(38, 20, 12)), ([single]($height * 0.17)); $pen.LineJoin = 'Round'
    $shadow = $path.Clone(); $down = New-Object Drawing.Drawing2D.Matrix; $down.Translate(0, $height * 0.07); $shadow.Transform($down)
    $g.DrawPath($pen, $shadow); $g.DrawPath($pen, $path)
    $fill = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.PointF 0, ($y - $height / 2 - 1)), (New-Object Drawing.PointF 0, ($y + $height / 2 + 1)), $light, $dark
    $fill.WrapMode = 'TileFlipXY'; $g.FillPath($fill, $path)
}

$sample = New-Object Drawing.Drawing2D.GraphicsPath
$sample.AddString('H', (New-Object Drawing.FontFamily 'Impact'), 0, 200, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic)
$caps = $sample.GetBounds().Height
function Measure-Word([string]$w) { $p = New-Object Drawing.Drawing2D.GraphicsPath; $p.AddString($w, (New-Object Drawing.FontFamily 'Impact'), 0, 200, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic); return $p.GetBounds().Width / $caps }
function New-Page { $script:b = New-Object Drawing.Bitmap 1080, 1920; $script:g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality' }
$list = Get-Content $Json -Raw -Encoding UTF8 | ConvertFrom-Json; $i = 0
foreach ($text in $list) {
    New-Page; $words = $text.ToUpper().Split(' '); $sizes = @($words | % { Measure-Word $_.Trim('*') }); $space = 0.36
    $total = ($sizes | Measure-Object -Sum).Sum + $space * ($words.Count - 1); $height = [math]::Min(112, 920 / $total); $x = 540 - $total * $height / 2
    for ($k = 0; $k -lt $words.Count; $k++) {
        $a = $white; $z = $cream; if ($words[$k][0] -eq '*') { $a = $red; $z = $deep }
        Add-Line $g $words[$k].Trim('*') $height ($x + $sizes[$k] * $height / 2) 1330 $a $z; $x += ($sizes[$k] + $space) * $height
    }
    $b.Save((Join-Path $Out ('c{0:00}.png' -f $i))); $g.Dispose(); $b.Dispose(); $i++
}
New-Page; Add-Line $g 'FARM' 125 540 290 $white $cream; Add-Line $g 'WARFARE' 180 540 490 $red $deep; $b.Save((Join-Path $Out 'logo.png')); $g.Dispose(); $b.Dispose()