$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$out=(Resolve-Path "$PSScriptRoot/../../../1.7/Textures/Yunjianzi/Garden").Path
# Each atlas is a row of juvenile, mature, and harvested sprites.
foreach($id in 'CloudRice','MoonOrchid','Lingzhi'){
    $atlas=[Drawing.Bitmap]::new("$PSScriptRoot/$id.png")
    try{
        $edges=@(0,[int]($atlas.Width*.30),[int]($atlas.Width*.69),$atlas.Width)
        for($i=0;$i -lt 3;$i++){
            $x1=$edges[$i];$x2=$edges[$i+1];$l=$x2;$r=$x1;$t=$atlas.Height;$b=0
            for($x=$x1;$x -lt $x2;$x+=2){
                for($y=0;$y -lt $atlas.Height;$y+=2){
                    if ($atlas.GetPixel($x,$y).A -lt 75) {continue}
                    if($x -lt $l){$l=$x};if($x -gt $r){$r=$x}
                    if($y -lt $t){$t=$y};if($y -gt $b){$b=$y}
                }
            }
            if($l -lt $x1+2 -or $r -ge $x2-2 -or $r-$l -lt 90 -or $b-$t -lt 90){throw "atlas bleed $id $i [$l,$t,$r,$b]"}
            $l-=3;$r+=3;$t-=3;$b+=3
            $src=[Drawing.Rectangle]::new($l,$t,($r-$l),($b-$t))
            $size=256
            $scale=($size-16)/[Math]::Max($src.Width,$src.Height)
            $iw=[int]($src.Width*$scale);$ih=[int]($src.Height*$scale)
            $top=if($i -eq 2){($size-$ih)/2}else{$size-8-$ih}
            $sprite=[Drawing.Bitmap]::new($size,$size,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $g=[Drawing.Graphics]::FromImage($sprite)
            try{
                $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $g.DrawImage($atlas,[Drawing.Rectangle]::new((($size-$iw)/2),$top,$iw,$ih),$src,[Drawing.GraphicsUnit]::Pixel)
                $g.Flush()
                $suffix=@('Young','','Yield')[$i]
                $sprite.Save("$out/$id$suffix.png",[Drawing.Imaging.ImageFormat]::Png)
            } finally {$g.Dispose();$sprite.Dispose()}
        }
    }finally{$atlas.Dispose()}
}
