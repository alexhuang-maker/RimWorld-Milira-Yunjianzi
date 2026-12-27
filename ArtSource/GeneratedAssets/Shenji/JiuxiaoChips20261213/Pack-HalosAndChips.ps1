param([switch]$HalosOnly)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$m='米莉拉私人拓展—云间子'
$a="$pwd/$m/ArtSource/GeneratedAssets/Shenji/JiuxiaoChips20261213"
$t="$pwd/$m/Content/Textures/Yunjianzi"
if (!$HalosOnly) { $icons=[Drawing.Bitmap]::new("$a/Chips.png") }
$halos=[Drawing.Bitmap]::new("$a/Halos.png")
# At 168 px each ring has the same inner diameter as the adult Milira halo.
$size=168
for($i=0;$i -lt 3;$i++){
 $n=@('Windstep','Starseer','SpiritArtProcessorChip')[$i]
 if (!$HalosOnly) {
  $ic=[Drawing.Bitmap]::new(384,384);$g=[Drawing.Graphics]::FromImage($ic);$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
  $g.DrawImage($icons,[Drawing.Rectangle]::new(0,0,384,384),[Drawing.Rectangle]::new($i*$icons.Width/3,0,$icons.Width/3,$icons.Height),[Drawing.GraphicsUnit]::Pixel);$g.Dispose()
  $ic.Save("$t/Items/Components/$n.png",[Drawing.Imaging.ImageFormat]::Png);$ic.Dispose()
 }
 $unit=[Drawing.Bitmap]::new($size,$size);$g=[Drawing.Graphics]::FromImage($unit);$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.DrawImage($halos,[Drawing.Rectangle]::new(0,0,$size,$size),[Drawing.Rectangle]::new($i*$halos.Width/3,0,$halos.Width/3,$halos.Height),[Drawing.GraphicsUnit]::Pixel);$g.Dispose()
 $rgb=@(@(80,251,202),@(119,189,255),@(255,207,100))[$i]
 for($x=0;$x -lt $size;$x++){for($y=0;$y -lt $size;$y++){$c=$unit.GetPixel($x,$y);$al=[math]::Clamp([int](($c.R-17)*1.13),0,255);$unit.SetPixel($x,$y,[Drawing.Color]::FromArgb($al,$rgb[0],$rgb[1],$rgb[2]))}}
 # The centre of the inner ellipse, ignoring the asymmetric rays. Match the
 # adult Milira head atlas (306,165.4). West uses the mirrored mesh.
 $left=306-@(93,87,85)[$i]
 $top=@(80,80,79)[$i]
 foreach($dir in 'south','north','east','west'){
  $out=[Drawing.Bitmap]::new(512,512);$g=[Drawing.Graphics]::FromImage($out)
  $flip=$dir -eq 'north';if($flip){$unit.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX)}
  $originX=if($flip){512-$left-$size}else{$left}
  $g.DrawImageUnscaled($unit,$originX,$top);if($flip){$unit.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX)}
  $g.Dispose();$out.Save("$t/Pawn/JiuxiaoChips/${n}_$dir.png",[Drawing.Imaging.ImageFormat]::Png);$out.Dispose()
 }
 $unit.Dispose()
}
if (!$HalosOnly) { $icons.Dispose() }
$halos.Dispose()
