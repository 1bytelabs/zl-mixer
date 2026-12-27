# Gera zlmixer.ico (16 a 256 px) e zlmixer-logo.png (512 px) desenhados em código.
# Logo: quadrado arredondado roxo (mesmo da família ZL), "ZL" inclinado em branco e três faders
# cortados dentro das letras. Nos tamanhos pequenos (16, 24 e 32 px) o desenho vai sem os faders,
# com o "ZL" mais grosso, para continuar legível na bandeja e na barra de tarefas.
Add-Type -AssemblyName System.Drawing

$destIco = Join-Path $PSScriptRoot 'zlmixer.ico'
$destPng = Join-Path $PSScriptRoot 'zlmixer-logo.png'

$P1 = @(230,303, 598,303, 606,316, 582,384, 345,611, 525,611, 489,717, 474,730, 116,730, 107,715, 131,649, 372,425, 171,425, 215,316)
$P2 = @(668,303, 806,303, 813,316, 712,607, 909,607, 917,620, 877,717, 860,730, 531,730, 524,718, 653,316)
$Faders = @( @(255, 610), @(470, 540), @(690, 600) )   # x do trilho e altura do botão
$tan = [Math]::Tan(19.1 * [Math]::PI / 180)

function ToPoints($arr) {
    $pts = New-Object 'System.Drawing.PointF[]' ($arr.Count / 2)
    for ($i = 0; $i -lt $pts.Length; $i++) { $pts[$i] = New-Object System.Drawing.PointF ([single]$arr[2 * $i]), ([single]$arr[2 * $i + 1]) }
    return ,$pts
}

function RoundRectPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# Matriz: inclina as formas dos faders como as letras (itálico), depois escala para o tamanho final.
function SkewMatrix([single]$k) {
    $m = New-Object System.Drawing.Drawing2D.Matrix ([single]1), ([single]0), ([single](-$tan)), ([single]1), ([single]($tan * 516)), ([single]0)
    $m.Scale($k, $k, [System.Drawing.Drawing2D.MatrixOrder]::Append)
    return $m
}

function New-Logo([int]$size, [bool]$small) {
    $ss = 4                                   # supersampling: desenha em 4x e reduz
    $n = $size * $ss
    $k = [single]($n / 1024.0)

    # Fundo: quadrado arredondado com gradiente roxo (mesmo do ZL Cut).
    $bg = New-Object System.Drawing.Bitmap $n, $n
    $g = [System.Drawing.Graphics]::FromImage($bg)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $path = RoundRectPath 0 0 $n $n ([single](190 * $k))
    $rect = New-Object System.Drawing.RectangleF 0, 0, $n, $n
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 159, 105, 253)), ([System.Drawing.Color]::FromArgb(255, 86, 39, 211)), 45.0
    $g.FillPath($brush, $path)

    # Camada das letras (branco), com os cortes dos faders.
    $ly = New-Object System.Drawing.Bitmap $n, $n
    $lg = [System.Drawing.Graphics]::FromImage($ly)
    $lg.SmoothingMode = 'AntiAlias'; $lg.PixelOffsetMode = 'HighQuality'
    $lg.Clear([System.Drawing.Color]::Transparent)
    $white = [System.Drawing.Brushes]::White

    if ($small) {
        # Sem faders: "ZL" um pouco maior e mais grosso.
        $m = New-Object System.Drawing.Drawing2D.Matrix
        $m.Translate(-512, -516)
        $m.Scale([single](1.06 * $k), [single](1.06 * $k), [System.Drawing.Drawing2D.MatrixOrder]::Append)
        $m.Translate([single](512 * $k), [single](516 * $k), [System.Drawing.Drawing2D.MatrixOrder]::Append)
        $lg.Transform = $m
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 20
        $pen.LineJoin = 'Round'
        foreach ($P in @($P1, $P2)) { $pts = ToPoints $P; $lg.FillPolygon($white, $pts); $lg.DrawPolygon($pen, $pts) }
        $pen.Dispose(); $m.Dispose()
    }
    else {
        $lg.ScaleTransform($k, $k)
        foreach ($P in @($P1, $P2)) { $lg.FillPolygon($white, (ToPoints $P)) }

        # Cortes: trilho fino (de y=470 a 690) e o contorno de cada botão.
        $lg.Transform = (SkewMatrix $k)
        $lg.CompositingMode = 'SourceCopy'
        $clear = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0, 0, 0, 0))
        $slot = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(0, 0, 0, 0)), 14
        $slot.StartCap = 'Round'; $slot.EndCap = 'Round'
        $kw = 84; $kh = 36; $halo = 13
        foreach ($f in $Faders) {
            $x = $f[0]; $y = $f[1]
            $lg.DrawLine($slot, [single]$x, [single]470, [single]$x, [single]690)
            $hp = RoundRectPath ([single]($x - $kw / 2 - $halo)) ([single]($y - $kh / 2 - $halo)) ([single]($kw + 2 * $halo)) ([single]($kh + 2 * $halo)) ([single]($kh / 2 + $halo))
            $lg.FillPath($clear, $hp); $hp.Dispose()
        }
        $lg.CompositingMode = 'SourceOver'
        foreach ($f in $Faders) {
            $x = $f[0]; $y = $f[1]
            $kp = RoundRectPath ([single]($x - $kw / 2)) ([single]($y - $kh / 2)) ([single]$kw) ([single]$kh) ([single]($kh / 2))
            $lg.FillPath($white, $kp); $kp.Dispose()
        }
        $clear.Dispose(); $slot.Dispose()
    }
    $g.DrawImage($ly, 0, 0, $n, $n)

    # Reduz para o tamanho final.
    $out = New-Object System.Drawing.Bitmap $size, $size
    $og = [System.Drawing.Graphics]::FromImage($out)
    $og.InterpolationMode = 'HighQualityBicubic'; $og.PixelOffsetMode = 'HighQuality'; $og.SmoothingMode = 'AntiAlias'
    $og.Clear([System.Drawing.Color]::Transparent)
    $og.DrawImage($bg, 0, 0, $size, $size)
    $og.Dispose(); $lg.Dispose(); $g.Dispose(); $ly.Dispose(); $bg.Dispose(); $brush.Dispose(); $path.Dispose()
    return $out
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$images = @()
foreach ($s in $sizes) {
    $bmp = New-Logo $s ($s -le 32)
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += [pscustomobject]@{ Size = $s; Bytes = $ms.ToArray() }
    $bmp.Dispose(); $ms.Dispose()
}

# Cabeçalho ICO + entradas + PNGs (formato aceito pelo Windows a partir do Vista)
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $dim = if ($img.Size -ge 256) { 0 } else { $img.Size }
    $bw.Write([byte]$dim)
    $bw.Write([byte]$dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$img.Bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $img.Bytes.Length
}
foreach ($img in $images) { $bw.Write($img.Bytes) }
$bw.Flush()
[System.IO.File]::WriteAllBytes($destIco, $out.ToArray())
"Ícone gerado: $destIco ($($out.Length) bytes)"

$big = New-Logo 512 $false
$big.Save($destPng, [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()
"Logo gerada: $destPng"
