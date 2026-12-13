$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=Split-Path (Split-Path $PSScriptRoot)
$t="$root/Content/Textures/Yunjianzi"
$base="$root/../output/MiliraArt1212"
function Export-Atlas($id,$names,$xs,$ys,$sizes){
 $im=[Drawing.Bitmap]::new("$PSScriptRoot/$id.png")
 $enemy=$names.Count -eq 3
 $cols=if($enemy){3}else{2}
 for($row=0;$row -lt $ys.Count-1;$row++){
  for($c=0;$c -lt $cols;$c++){
   $index=if($enemy){$row}else{$row*2+$c}
   $name=$names[$index]
   if($name -eq "Lianyan/Jade"){continue}
   if($enemy){$name="Entities/$name"}
   $out="$t/$name.png"
   if(!$enemy -or !$c){
    $backup="$base/original/$name.png"
    if(!(Test-Path $backup)){New-Item -ItemType Directory -Force (Split-Path $backup)|Out-Null;Copy-Item $out $backup}
    $original=[Drawing.Bitmap]::new($backup)
    $size=$original.Height
    $bmp=[Drawing.Bitmap]::new($original.Width,$size)
    $original.Dispose()
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode='HighQualityBicubic'
    $g.PixelOffsetMode='HighQuality'
   }
   $x=$xs[$c];$y=$ys[$row];$w=$xs[$c+1]-$x;$h=$ys[$row+1]-$y
   if($id -eq 'o' -and $row -eq 0){
    $h=416
    $im2=$im.Clone([Drawing.Rectangle]::new($x,0,$w,$h),$im.PixelFormat)
    $mask=[Drawing.Graphics]::FromImage($im2);$mask.CompositingMode='SourceCopy'
    if($c -eq 1){$mask.FillRectangle([Drawing.Brushes]::Transparent,0,392,105,24)}
    else{$mask.FillRectangle([Drawing.Brushes]::Transparent,0,400,($w/2-15),16);$mask.FillRectangle([Drawing.Brushes]::Transparent,($w/2+22),400,185,16)}
    $mask.Dispose()
   }else{
    $im2=$im.Clone([Drawing.Rectangle]::new($x,$y,$w,$h),$im.PixelFormat)
    if($id -eq 'o' -and $row -eq 1){
     $mask=[Drawing.Graphics]::FromImage($im2);$mask.CompositingMode='SourceCopy'
     $mask.FillRectangle([Drawing.Brushes]::Transparent,($w/2-20),0,132,26);$mask.Dispose()
    }
   }
   if($id -eq 'p' -and $row -eq 1 -and $c -eq 1){
    $mask=[Drawing.Graphics]::FromImage($im2);$mask.CompositingMode='SourceCopy';$mask.FillRectangle([Drawing.Brushes]::Transparent,450,0,130,12);$mask.Dispose()
   }
   if($name -eq 'Entities/Sniper' -and $c -eq 1){$im2.RotateFlip('RotateNoneFlipX')}
   $scale=$size*$sizes[$index]/[math]::Max($w,$h)
   $offset=if($enemy){$c*$size}else{0}
   $shift=0;if($name -eq 'Effects/BlinkSlash'){$scale*=1.94;$shift=-.09*$size;$offset=$size/2}
   $g.DrawImage($im2,[int]($offset+($size-$w*$scale)/2),[int](($size-$h*$scale)/2+$shift),[int]($w*$scale),[int]($h*$scale))
   $im2.Dispose()
   if(!$enemy -or $c -eq 2){
    $g.Dispose();$bmp.Save([IO.Path]::GetFullPath($out),[Drawing.Imaging.ImageFormat]::Png);$bmp.Dispose()
   }
  }
 }
 $im.Dispose()
}
Export-Atlas l Blade,Shield,Hunter (0,425,832,1254) (0,422,858,1254) (.82,.92,.96)
Export-Atlas m Sniper,Mender,Breaker (0,438,806,1254) (0,407,835,1254) (.92,.91,.94)
Export-Atlas n Mortar,Jellyfish,JellyfishCollapsed (0,431,821,1254) (0,404,904,1254) (.94,.91,.98)
# Keep original Crow and Truth atlases. Tomb is built from rig below.
Export-Atlas alive Tomb,Mortar,Sniper (0,414,839,1254) (0,432,777,1254) (.83,.86,.93)
Export-Atlas p Yinxun/Bell,Lianyan/Jade,Suiming/Gourd,Mingsheng/Necklace (0,608,1254) (0,636,1254) (.97,.97,.97,.97)
Export-Atlas d Yinxun/WindBlade,Yinxun/WindReed,Yinxun/WindEddy,Yinxun/WindSeed (0,631,1254) (0,625,1254) (.88,.8,.86,.65)

Export-Atlas q Effects/BlinkSlash,Effects/ZhuxieSlashes/SlashA,Effects/ZhuxieSlashes/SlashB,Lianyan/RippleCrescent (0,626,1254) (0,630,1254) (.98,.98,.98,.90)
foreach($item in 'Yinxun/Bell','Suiming/Gourd','Mingsheng/Necklace'){
 $art=[Drawing.Bitmap]::new("$t/$item.png")
 $folder,$name=$item.Split('/')
 if($name -eq 'Gourd'){$folder='Mingsheng'}
 foreach($dir in 'east','north','south'){
  if($name -eq 'Necklace' -and $dir -eq 'north'){continue}
  $rel="$folder/Worn${name}_$dir.png"
  $backup="$base/original/$rel"
  if(!(Test-Path $backup)){Copy-Item "$t/$rel" $backup}
  $old=[Drawing.Bitmap]::new($backup)
  $l=$u=$old.Width;$r=$b=0
  for($y=0;$y -lt $old.Height;$y++){for($x=0;$x -lt $old.Width;$x++){
   if($old.GetPixel($x,$y).A -gt 80){$l=[math]::Min($l,$x);$u=[math]::Min($u,$y);$r=[math]::Max($r,$x);$b=[math]::Max($b,$y)}
  }}
  $canvas=[Drawing.Bitmap]::new($old.Width,$old.Height)
  $old.Dispose()
  $g=[Drawing.Graphics]::FromImage($canvas);$g.InterpolationMode='HighQualityBicubic';$g.PixelOffsetMode='HighQuality'
  $h=$b-$u+1;$w=[math]::Max([int]($h*.78),($r-$l+1))
  $g.DrawImage($art,[int](($l+$r-$w)/2),$u,$w,$h)
  $g.Dispose();$canvas.Save([IO.Path]::GetFullPath("$t/$rel"),[Drawing.Imaging.ImageFormat]::Png);$canvas.Dispose()
 }
 $art.Dispose()
}




# Append the mask and articulated torso after the original full-body sheets.
Export-Atlas rig Tomb,Mortar,Ignore (0,416,831,1254) (0,439,796) (.84,.73)
$im=[Drawing.Bitmap]::new("$PSScriptRoot/rig.png")
foreach($part in @(@("Upper",117,830,176,339),@("Claw",546,805,160,439))){
 $dst=$im.Clone([Drawing.Rectangle]::new($part[1],$part[2],$part[3],$part[4]),$im.PixelFormat)
 $dst.Save("$t/Entities/Effects/Leg$($part[0]).png",[Drawing.Imaging.ImageFormat]::Png)
 $dst.Dispose()
}
$im.Dispose()
