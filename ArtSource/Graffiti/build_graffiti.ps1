# Малює трафарети графіті: білі на прозорому, колір дає гра.
# powershell -ExecutionPolicy Bypass -File build_graffiti.ps1 <папка Assets/Characters/Icons> <папка для PNG>
param([string]$Icons, [string]$Out)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$Side = 512

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Spray {
    static byte[] Read(Bitmap b) { var d = b.LockBits(new Rectangle(0,0,b.Width,b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var p = new byte[d.Stride*b.Height]; Marshal.Copy(d.Scan0,p,0,p.Length); b.UnlockBits(d); return p; }
    static float[] Blur(float[] a, int n, int r) { var t = new float[a.Length]; var o = new float[a.Length];
        for (int pass = 0; pass < 2; pass++) {
            for (int y=0;y<n;y++) { float s=0; for (int x=-r;x<n+r;x++) { if (x+r<n) s+=a[y*n+x+r]; if (x-r-1>=0) s-=a[y*n+x-r-1]; if (x>=0&&x<n) t[y*n+x]=s/(2*r+1); } }
            for (int x=0;x<n;x++) { float s=0; for (int y=-r;y<n+r;y++) { if (y+r<n) s+=t[(y+r)*n+x]; if (y-r-1>=0) s-=t[(y-r-1)*n+x]; if (y>=0&&y<n) o[y*n+x]=s/(2*r+1); } }
            a = (float[])o.Clone(); }
        return o; }
    static float Step(float a, float b, float x) { x = Math.Max(0, Math.Min(1, (x-a)/(b-a))); return x*x*(3-2*x); }
    // stencil: портрет тварини в три тони. Інакше - готовий малюнок. Навколо темний контур, туман фарби й патьоки
    public static Bitmap Paint(Bitmap source, bool stencil, int seed) {
        int n = source.Width; var p = Read(source); var rng = new Random(seed);
        var light = new float[n*n]; var body = new float[n*n];
        for (int i=0;i<n*n;i++) { body[i]=p[i*4+3]/255f; light[i]=(p[i*4]*0.114f+p[i*4+1]*0.587f+p[i*4+2]*0.299f)/255f; }
        var tone = new float[n*n];
        if (stencil) {
            var soft = Blur((float[])light.Clone(), n, 3); var wide = Blur((float[])light.Clone(), n, 26); var cover = Blur((float[])body.Clone(), n, 26);
            // Контраст місцевий, тож читаються і біла гуска, і чорний бик
            for (int i=0;i<n*n;i++) { float mean = wide[i]/Math.Max(cover[i],0.05f); float d = (soft[i]-mean)/Math.Max(0.06f, mean*0.55f+0.04f);
                tone[i] = 0.16f + 0.42f*Step(-0.42f,-0.22f,d) + 0.42f*Step(0.10f,0.30f,d); }
        } else for (int i=0;i<n*n;i++) tone[i]=light[i];
        var near = Blur((float[])body.Clone(), n, 5); var far = Blur((float[])body.Clone(), n, 20);
        var drip = new float[n*n];
        for (int k=0;k<9;k++) { int x = rng.Next(n/5, n*4/5); int y = n-1; while (y>0 && body[y*n+x]<0.5f) y--; if (y<n/3) continue;
            int length = rng.Next(n/22, n/7); float r0 = 3.2f+(float)rng.NextDouble()*2.5f;
            for (int j=-6;j<=length;j++) { float r = r0*(1f-0.45f*j/length)+(j>length-7?1.6f:0); for (int q=-9;q<=9;q++) { int yy=y+j, xx=x+q; if (yy<0||yy>=n||xx<0||xx>=n) continue;
                drip[yy*n+xx]=Math.Max(drip[yy*n+xx], Step(r+0.8f, r-0.8f, Math.Abs(q))); } } }
        var outp = new byte[n*n*4];
        for (int y=0;y<n;y++) for (int x=0;x<n;x++) { int i=y*n+x; float grain=(float)rng.NextDouble();
            float outline = Step(0.10f,0.32f,near[i]); float mist = far[i]*far[i]*0.75f > grain ? 0.5f : 0f;
            float alpha = Math.Max(Math.Max(outline, drip[i]), mist);
            float value = body[i]*tone[i] + (1-body[i])*(drip[i]>0.3f ? 0.75f : outline>0.2f ? 0.10f : 0.9f);
            // Фарба лягла нерівно
            value *= 0.93f+0.07f*grain; if (grain>0.992f) alpha*=0.45f;
            float edge = Math.Min(Math.Min(x,n-1-x),Math.Min(y,n-1-y))/10f; alpha*=Math.Min(1f,edge);
            byte v=(byte)(255*Math.Min(1f,value)); outp[i*4]=v; outp[i*4+1]=v; outp[i*4+2]=v; outp[i*4+3]=(byte)(255*Math.Min(1f,alpha)); }
        var b = new Bitmap(n,n,PixelFormat.Format32bppArgb); var lockd = b.LockBits(new Rectangle(0,0,n,n), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(outp,0,lockd.Scan0,outp.Length); b.UnlockBits(lockd); return b; }
}
"@

function New-Canvas([scriptblock]$draw) {
    $b = New-Object Drawing.Bitmap $Side, $Side, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    & $draw $g
    $g.Dispose()
    return $b
}
function Save-Spray([string]$name, $canvas, [bool]$stencil, [int]$seed) {
    $done = [Spray]::Paint($canvas, $stencil, $seed)
    $done.Save((Join-Path $Out "$name.png")); $done.Dispose(); $canvas.Dispose()
}

$seed = 1
foreach ($name in 'Pig', 'Cow', 'Cat', 'Fox', 'Dog', 'Bull') {
    $icon = [Drawing.Image]::FromFile((Join-Path $Icons "$name.png"))
    Save-Spray ('Graffiti' + $name) (New-Canvas { param($g) $g.DrawImage($icon, 52, 22, 408, 408) }) $true ($seed++)
    $icon.Dispose()
}

$white = [Drawing.Brushes]::White
$grey = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(120, 120, 120))
function Get-Points([float[]]$xy) {
    $p = for ($i = 0; $i -lt $xy.Length; $i += 2) { New-Object Drawing.PointF $xy[$i], $xy[$i + 1] }
    return , [Drawing.PointF[]]$p
}
# Літери вистрибують із рядка, кожна під своїм кутом, із тінню
function Add-Word($g, [string]$word, [float]$size, [float]$step, [float]$y) {
    $family = New-Object Drawing.FontFamily 'Impact'
    $format = [Drawing.StringFormat]::GenericTypographic.Clone(); $format.Alignment = 'Center'; $format.LineAlignment = 'Center'
    $x = 256 - $step * ($word.Length - 1) / 2
    for ($i = 0; $i -lt $word.Length; $i++) {
        foreach ($layer in @(@(13, $grey), @(0, $white))) {
            $path = New-Object Drawing.Drawing2D.GraphicsPath
            $path.AddString([string]$word[$i], $family, 1, $size, (New-Object Drawing.PointF 0, 0), $format)
            $m = New-Object Drawing.Drawing2D.Matrix
            $m.Translate(($x + $i * $step + $layer[0]), ($y + $(if ($i % 2) { 14 } else { -14 }) + $layer[0]))
            $m.Rotate($(if ($i % 2) { 8 } else { -9 }))
            $path.Transform($m)
            $g.FillPath($layer[1], $path)
        }
    }
}
Save-Spray 'GraffitiGG' (New-Canvas { param($g) Add-Word $g 'GG' 330 186 236 }) $false 11
Save-Spray 'GraffitiMoo' (New-Canvas { param($g) Add-Word $g 'MOO!' 205 112 236 }) $false 12
Save-Spray 'GraffitiOink' (New-Canvas { param($g) Add-Word $g 'OINK' 200 108 236 }) $false 13
Save-Spray 'GraffitiPaw' (New-Canvas {
        param($g)
        $g.FillEllipse($white, 138, 226, 236, 196)
        foreach ($e in @(52, 186, 92, 128, -18), @(146, 74, 98, 146, -6), @(268, 74, 98, 146, 6), @(368, 186, 92, 128, 18)) {
            $state = $g.Save(); $g.TranslateTransform(($e[0] + $e[2] / 2), ($e[1] + $e[3] / 2)); $g.RotateTransform($e[4])
            $g.FillEllipse($white, [float](-$e[2] / 2), [float](-$e[3] / 2), $e[2], $e[3]); $g.Restore($state)
        }
        $g.FillEllipse($grey, 176, 330, 160, 70)
    }) $false 14
Save-Spray 'GraffitiCrown' (New-Canvas {
        param($g)
        $g.FillPolygon($white, (Get-Points 84, 372, 56, 150, 160, 240, 256, 96, 352, 240, 456, 150, 428, 372))
        $g.FillRectangle($grey, 84, 340, 344, 22)
        $g.FillRectangle($white, 84, 372, 344, 40)
        foreach ($c in @(56, 140), @(256, 82), @(456, 140)) { $g.FillEllipse($white, ($c[0] - 24), ($c[1] - 24), 48, 48) }
        foreach ($c in @(160, 306), @(256, 296), @(352, 306)) { $g.FillPolygon($grey, (Get-Points $c[0], ($c[1] - 30), ($c[0] + 20), $c[1], $c[0], ($c[1] + 30), ($c[0] - 20), $c[1])) }
    }) $false 15
Save-Spray 'GraffitiEgg' (New-Canvas {
        param($g)
        # Яйце в прицілі
        $egg = New-Object Drawing.Drawing2D.GraphicsPath
        $egg.AddBezier(256, 122, 322, 122, 352, 210, 352, 264); $egg.AddBezier(352, 264, 352, 330, 310, 372, 256, 372)
        $egg.AddBezier(256, 372, 202, 372, 160, 330, 160, 264); $egg.AddBezier(160, 264, 160, 210, 190, 122, 256, 122)
        $g.FillPath($white, $egg)
        $crack = New-Object Drawing.Pen $grey, 11; $crack.LineJoin = 'Round'
        $g.DrawLines($crack, (Get-Points 162, 262, 196, 232, 224, 276, 262, 228, 294, 274, 322, 236, 350, 262))
        $pen = New-Object Drawing.Pen ([Drawing.Color]::White), 22
        $g.DrawEllipse($pen, 62, 54, 388, 388)
        foreach ($l in @(256, 22, 256, 96), @(256, 400, 256, 474), @(30, 248, 104, 248), @(408, 248, 482, 248)) { $g.DrawLine($pen, $l[0], $l[1], $l[2], $l[3]) }
    }) $false 16
