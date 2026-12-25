param([switch]$RobesOnly)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=Split-Path (Split-Path $PSScriptRoot)
$t="$root/Content/Textures/Yunjianzi"
New-Item -ItemType Directory -Force "$t/Apparel/CloudWardrobe"|Out-Null
function Write-Sprite($source,$from,$to,$size,$file){
 $bmp=[Drawing.Bitmap]::new($size,$size)
 $g=[Drawing.Graphics]::FromImage($bmp)
 $g.InterpolationMode='HighQualityBicubic';$g.PixelOffsetMode='HighQuality'
 $g.DrawImage($source,$to,$from,[Drawing.GraphicsUnit]::Pixel)
 $g.Dispose();$bmp.Save($file,[Drawing.Imaging.ImageFormat]::Png);$bmp.Dispose()
}
# Collar offsets measured in the 512px worn canvas, relative to the original
# robe's collar at (254,195), (256,188) and (274,177). West mirrors east.
$collars=@{
 south=@(@(3,-2),@(2,-2),@(9,-2),@(4,10),@(10,0),@(6,2),@(2,-2),@(10,-3),@(1,-1))
 north=@(@(0,-9),@(0,-10),@(0,-9),@(0,3),@(2,-3),@(2,-4),@(1,-9),@(1,-7),@(1,-8))
 east=@(@(8,-3),@(7,-2),@(12,-1),@(21,8),@(13,1),@(13,0),@(10,-2),@(13,-1),@(6,1))
}
function Export-Robe($id,$sheet,$row,$width,$side,$sx=0){
 $im=[Drawing.Bitmap]::new("$PSScriptRoot/$sheet.png")
 $cell=[int]($im.Width/3)
 foreach($c in 0,2){
  $dir=('east','north','south')[$c]
  if($id -eq 7 -and $dir -eq 'east'){
   # Independently drawn Chui Xiao profile. Keep the 2:3 proportions and anchor at the collar.
   $profile=[Drawing.Bitmap]::new("$PSScriptRoot/R7Profile.png")
   $bounds=[Drawing.Rectangle]::new(0,0,$profile.Width,$profile.Height)
   Write-Sprite $profile $bounds ([Drawing.Rectangle]::new(152,150,212,318)) 512 "$t/Apparel/CloudWardrobe/R7_Female_east.png"
   $profile.Dispose()
   continue
  }
  $w=if(!$c){$side}else{$width}
  $x=if(!$c){260-$w/2+$sx}else{256-$w/2}
  $y=if(!$c){161}else{177}
  $h=if(!$c){303}else{335}
  $dx,$dy=$collars[$dir][$id-1]
  $x+=$dx
  $y+=$dy
  # Preserve the hem line and avoid clipping when lowering a tall collar.
  $h-=$dy
  $from=[Drawing.Rectangle]::new(($c*$cell),($row*$cell),$cell,$cell)
  $to=[Drawing.Rectangle]::new($x,$y,$w,$h)
  Write-Sprite $im $from $to 512 "$t/Apparel/CloudWardrobe/R${id}_Female_$dir.png"
  if($c -eq 2){Write-Sprite $im $from ([Drawing.Rectangle]::new(0,0,192,192)) 192 "$t/Apparel/CloudWardrobe/Icon$id.png"}
 }
 $im.Dispose()
}
Export-Robe 1 silk 0 286 282 -12
Export-Robe 2 casual 0 288 283 -5
Export-Robe 3 fitted 0 365 355 -10
Export-Robe 4 silk 1 286 282 -8
Export-Robe 5 fitted 1 362 343 -9
Export-Robe 6 silk 2 298 269 -14
Export-Robe 7 ritual 0 287 290 -10
Export-Robe 8 fitted 2 357 356 -10
Export-Robe 9 ritual 2 303 279 -12
# Closed backs are an independent atlas, each registration point is the nape.
$rear=[Drawing.Bitmap]::new("$PSScriptRoot/rear.png")
function Export-Back($id,$l,$top,$w,$h,$neck,$width,$height,$flip=$false){
 $piece=$rear.Clone([Drawing.Rectangle]::new($l,$top,$w,$h),$rear.PixelFormat)
 if($flip){$piece.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX);$neck=$l+$w-($neck-$l)}
 $x=[int](256-($neck-$l)*$width/$w)
 $from=[Drawing.Rectangle]::new(0,0,$w,$h)
 $to=[Drawing.Rectangle]::new($x,185,$width,$height)
 Write-Sprite $piece $from $to 512 "$t/Apparel/CloudWardrobe/R${id}_Female_north.png"
 $piece.Dispose()
}
Export-Back 1 101 43 271 336 237 244 293
Export-Back 2 500 42 261 339 626 224 312
Export-Back 3 926 40 210 339 1031 176 312
Export-Back 4 94 447 260 351 226 246 308
Export-Back 5 497 448 255 354 625 184 314
Export-Back 6 902 447 280 352 1033 213 313 $true
Export-Back 7 73 866 287 352 222 248 311
Export-Back 8 502 863 248 354 629 190 314
Export-Back 9 897 865 284 354 1035 260 313
$rear.Dispose()

if($RobesOnly){return}
$water=[Drawing.Bitmap]::new("$PSScriptRoot/water.png")
$all=[Drawing.Rectangle]::new(0,0,$water.Width,$water.Height)
Write-Sprite $water $all ([Drawing.Rectangle]::new(0,0,256,256)) 256 "$t/Lianyan/Jade.png"
foreach($dir in 'east','north','south'){
 $file="$t/Lianyan/WornJade_$dir.png"
 $i=[Drawing.Bitmap]::new($file)
 $l=$u=$size=$i.Width;$r=$b=0
 for($y=0;$y -lt $size;$y++){for($x=0;$x -lt $size;$x++){if($i.GetPixel($x,$y).A -gt 90){$l=[math]::Min($x,$l);$u=[math]::Min($y,$u);$r=[math]::Max($x,$r);$b=[math]::Max($y,$b)}}}
 $i.Dispose()
 Write-Sprite $water $all ([Drawing.Rectangle]::new((($l+$r)/2-22),(($u+$b)/2-22),44,44)) $size $file
}
$water.Dispose()
