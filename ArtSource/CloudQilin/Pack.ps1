# Pack authored poses around the midpoint of the load-bearing hooves.
# Coordinates in the source sheets use an upper-left origin.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$dir = Join-Path $PSScriptRoot '../../1.7/Textures/Yunjianzi/Qilin'
New-Item -ItemType Directory -Force $dir | Out-Null
function Export-QilinCell($name,$width,$height,$x,$y,$w,$h,$cx,$cy,$scale) {
    $out=[Drawing.Bitmap]::new($width,$height)
    $g=[Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode='HighQualityBicubic'
    $g.PixelOffsetMode='HighQuality'
    $target=[Drawing.RectangleF]::new($width/2+($x-$cx)*$scale,$height/2+($y-$cy)*$scale,$w*$scale,$h*$scale)
    $source=[Drawing.RectangleF]::new($x,$y,$w,$h)
    $g.DrawImage($sheet,$target,$source,[Drawing.GraphicsUnit]::Pixel)
    $g.Dispose()
    $out.Save((Join-Path $dir "$name.png"),[Drawing.Imaging.ImageFormat]::Png)
    $out.Dispose()
}
foreach ($s in @(
    @('Cloud', 384,31,435,1124,37,434,382,515,980,1105,760,565),
    @('Thunder',390,9,434,1126,9,433,393,497,979,1106,737,690),
    @('Heaven',357,12,451,1148,10,452,360,473,1000,1087,737,745)
)) {
    $name=$s[0]
    $sheet=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot "$name.png"))
    $cut=($s[3]+$s[8])/2
    Export-QilinCell "${name}_south" 768 512 140 0 563 $cut $s[1] (($s[2]+$s[3])/2) (454/($s[3]-$s[2]))
    Export-QilinCell "${name}_east" 1024 512 712 0 820 479 $s[4] (($s[5]+$s[6])/2) (454/($s[6]-$s[5]))
    Export-QilinCell "${name}_north" 768 512 140 $cut 563 (1024-$cut) $s[7] (($s[8]+$s[9])/2) (454/($s[9]-$s[8]))
    Export-QilinCell "${name}Rest" 1024 512 712 504 820 520 $s[10] $s[11] (930/$s[12])
    $iconCenter = if ($name -eq 'Heaven') {422} else {$s[1]+38}
    $iconExtent = if ($name -eq 'Heaven') {482} else {$s[3]-$s[2]}
    Export-QilinCell "${name}Icon" 384 384 140 0 563 $cut $iconCenter (($s[2]+$s[3])/2) (353/$iconExtent)
    $sheet.Dispose()
}
$sheet=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'Commands.png'))
Export-QilinCell Summon 384 384 0 0 887 887 443.5 443.5 (384/887)
Export-QilinCell Breath 384 384 887 0 887 887 1330.5 443.5 (384/887)
$sheet.Dispose()
$sheet=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'Weather.png'))
Export-QilinCell Mist 512 192 0 190 623 250 313 312 .81
Export-QilinCell Wisp 512 192 627 190 627 250 940 313 .81
Export-QilinCell Rake 512 512 0 627 620 627 277 919 .85
Export-QilinCell Arc 512 512 627 627 627 627 932 898 .84
$sheet.Dispose()
$sheet=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'Tempest.png'))
Export-QilinCell Tempest 1536 576 0 0 2172 724 1086 396 (1536/2172)
$sheet.Dispose()
$sheet=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'StormCells.png'))
Export-QilinCell Breaker 384 384 0 0 622 580 313 299 .6
Export-QilinCell Billow 384 384 628 0 626 574 942 298 .6
Export-QilinCell Spindrift 384 256 0 690 615 467 308 919 .61
Export-QilinCell Skyburst 512 512 618 579 636 675 940 927 .75
$sheet.Dispose()
