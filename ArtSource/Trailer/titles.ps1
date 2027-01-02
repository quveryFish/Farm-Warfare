# Малює написи трейлера (1920x1080, прозоре тло) у стилі обкладинки. Запуск: titles.ps1 <папка>
param([string]$Out)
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

function Save-Title([string]$name, [object[]]$lines) {
    $b = New-Object Drawing.Bitmap 1920, 1080; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    foreach ($l in $lines) { $a = $white; $z = $cream; if ($l[3]) { $a = $red; $z = $deep }; Add-Line $g $l[0] $l[1] 960 $l[2] $a $z }
    $b.Save((Join-Path $Out "$name.png")); $g.Dispose(); $b.Dispose()
}

Save-Title 'quiet' @(, @('Just another quiet day on the farm.', 54, 960, $false))
Save-Title 'nothing' @(, @('Nothing to see here.', 54, 960, $false))
Save-Title 'wait' @(, @('Wait...', 70, 960, $false))
Save-Title 'animals' @(@('19 ANIMALS', 120, 800, $false), @('19 ABILITIES', 120, 960, $true))
Save-Title 'weapons' @(, @('21 WEAPONS', 130, 945, $true))
Save-Title 'online' @(@('UP TO 8 PLAYERS', 100, 825, $false), @('ONLINE', 125, 965, $true))
Save-Title 'kills' @(, @('10 KILLS IN ONE LIFE?', 92, 965, $false))
Save-Title 'whale' @(, @('BE A WHALE.', 130, 945, $true))
Save-Title 'win' @(, @('WIN.', 140, 945, $false))
Save-Title 'dance' @(, @('DANCE.', 140, 945, $true))
Save-Title 'repeat' @(, @('REPEAT.', 140, 945, $false))
Save-Title 'logo' @(@('FARM', 150, 130, $false), @('WARFARE', 215, 365, $true), @('Online free-for-all for up to 8 players', 50, 985, $false))
