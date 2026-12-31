# Gera zlmixer.ico (16 a 256 px) e zlmixer-logo.png (512 px) a partir da logo oficial ZM
# (copiada de Marca_ZL\ZL Mixer\ZL-Mixer-ZM.png para ZL-Mixer-ZM.png, nesta pasta).
# O produto final nao aponta para Marca_ZL: tudo sai deste arquivo local.
Add-Type -AssemblyName System.Drawing

$src     = Join-Path $PSScriptRoot 'ZL-Mixer-ZM.png'
$destIco = Join-Path $PSScriptRoot 'zlmixer.ico'
$destPng = Join-Path $PSScriptRoot 'zlmixer-logo.png'

$orig = [System.Drawing.Image]::FromFile($src)

# Reduz em etapas de metade (qualidade melhor que um unico salto) ate chegar ao tamanho final.
function Resize([System.Drawing.Image]$img, [int]$size) {
    $cur = $img
    while ($cur.Width / 2 -ge $size) {
        $cur = Step $cur ([int]($cur.Width / 2)) ($cur -ne $img)
    }
    if ($cur.Width -ne $size) { $cur = Step $cur $size ($cur -ne $img) }
    return $cur
}
function Step([System.Drawing.Image]$from, [int]$n, [bool]$dispose) {
    $bmp = New-Object System.Drawing.Bitmap $n, $n, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.SmoothingMode = 'HighQuality'; $g.PixelOffsetMode = 'HighQuality'
    $g.CompositingMode = 'SourceCopy'
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($from, 0, 0, $n, $n)
    $g.Dispose()
    if ($dispose) { $from.Dispose() }
    return $bmp
}
function ToPngBytes([System.Drawing.Image]$img) {
    $ms = New-Object System.IO.MemoryStream
    $img.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    return ,$ms.ToArray()
}

$logo = Resize $orig 512
$logo.Save($destPng, [System.Drawing.Imaging.ImageFormat]::Png)
$logo.Dispose()

$images = @()
foreach ($s in 16, 24, 32, 48, 64, 128, 256) {
    $b = Resize $orig $s
    $images += [pscustomobject]@{ Size = $s; Bytes = (ToPngBytes $b) }
    $b.Dispose()
}
$orig.Dispose()

$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $dim = if ($img.Size -ge 256) { 0 } else { $img.Size }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$img.Bytes.Length); $bw.Write([uint32]$offset)
    $offset += $img.Bytes.Length
}
foreach ($img in $images) { $bw.Write($img.Bytes) }
$bw.Flush()
[System.IO.File]::WriteAllBytes($destIco, $out.ToArray())
"Icone gerado: $destIco ($($out.Length) bytes) e $destPng"
