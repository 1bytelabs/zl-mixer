# Gera zlmixer.ico (16 a 256 px) desenhado em código: quadrado arredondado roxo com três barras de equalizador.
Add-Type -AssemblyName System.Drawing

$dest = Join-Path $PSScriptRoot 'zlmixer.ico'

function New-IconBitmap([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [single]($s * 0.04)
    $w = [single]($s - 2 * $pad)
    $r = [single]($s * 0.24)
    $d = 2 * $r

    # Quadrado arredondado
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($pad, $pad, $d, $d, 180, 90)
    $path.AddArc($pad + $w - $d, $pad, $d, $d, 270, 90)
    $path.AddArc($pad + $w - $d, $pad + $w - $d, $d, $d, 0, 90)
    $path.AddArc($pad, $pad + $w - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $rect = New-Object System.Drawing.RectangleF $pad, $pad, $w, $w
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect,
        ([System.Drawing.Color]::FromArgb(255, 124, 92, 255)),
        ([System.Drawing.Color]::FromArgb(255, 36, 16, 96)), 60
    $g.FillPath($bg, $path)

    # Três barras de equalizador, nas cores das saídas (Fone, Caixas, Live)
    $bars = @(
        @{ X = 0.22; H = 0.40; C = [System.Drawing.Color]::FromArgb(255, 94, 230, 196) },
        @{ X = 0.44; H = 0.60; C = [System.Drawing.Color]::FromArgb(255, 243, 185, 95) },
        @{ X = 0.66; H = 0.48; C = [System.Drawing.Color]::FromArgb(255, 169, 139, 242) }
    )
    $bw = [single]($w * 0.14)
    $base = [single]($pad + $w * 0.80)
    foreach ($b in $bars) {
        $x = [single]($pad + $w * $b.X)
        $h = [single]($w * $b.H)
        $brush = New-Object System.Drawing.SolidBrush $b.C
        $g.FillRectangle($brush, $x, $base - $h, $bw, $h)
        $brush.Dispose()
    }

    $g.Dispose()
    $path.Dispose()
    $bg.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$images = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += [pscustomobject]@{ Size = $s; Bytes = $ms.ToArray() }
    $bmp.Dispose()
    $ms.Dispose()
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
[System.IO.File]::WriteAllBytes($dest, $out.ToArray())
"Ícone gerado: $dest ($($out.Length) bytes)"
