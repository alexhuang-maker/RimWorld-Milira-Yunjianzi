$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$m='米莉拉私人拓展—云间子'
$a="$pwd/$m/ArtSource/GeneratedAssets/Shenji/JiuxiaoChips20261213"
$t="$pwd/$m/Content/Textures/Yunjianzi"
$icons=[Drawing.Bitmap]::new("$a/Chips.png")
$halos=[Drawing.Bitmap]::new("$a/Halos.png")
for($i=0;$i -lt 3;$i++){
 $n=@('Windstep','Starseer','SpiritArtProcessorChip')[$i]
 $ic=[Drawing.Bitmap]::new(384,384);$g=[Drawing.Graphics]::FromImage($ic);$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.DrawImage($icons,[Drawing.Rectangle]::new(0,0,384,384),[Drawing.Rectangle]::new($i*$icons.Width/3,0,$icons.Width/3,$icons.Height),[Drawing.GraphicsUnit]::Pixel);$g.Dispose()
 $ic.Save("$t/Items/Components/$n.png",[Drawing.Imaging.ImageFormat]::Png);$ic.Dispose()
 $unit=[Drawing.Bitmap]::new(130,130);$g=[Drawing.Graphics]::FromImage($unit);$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
 $g.DrawImage($halos,[Drawing.Rectangle]::new(0,0,130,130),[Drawing.Rectangle]::new($i*$halos.Width/3,0,$halos.Width/3,$halos.Height),[Drawing.GraphicsUnit]::Pixel);$g.Dispose()
 $rgb=@(@(80,251,202),@(119,189,255),@(255,207,100))[$i]
 for($x=0;$x -lt 130;$x++){for($y=0;$y -lt 130;$y++){$c=$unit.GetPixel($x,$y);$al=[math]::Clamp([int](($c.R-17)*1.13),0,255);$unit.SetPixel($x,$y,[Drawing.Color]::FromArgb($al,$rgb[0],$rgb[1],$rgb[2]))}}
 foreach($dir in 'south','north','east','west'){
  $out=[Drawing.Bitmap]::new(512,512);$g=[Drawing.Graphics]::FromImage($out)
  $cx=@{south=306;north=206;east=306;west=306}[$dir];$cy=210
  $flip=$dir -eq 'north';if($flip){$unit.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX)}
  $g.DrawImageUnscaled($unit,($cx-65),($cy-65));if($flip){$unit.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX)}
  $g.Dispose();$out.Save("$t/Pawn/JiuxiaoChips/${n}_$dir.png",[Drawing.Imaging.ImageFormat]::Png);$out.Dispose()
 }
 $unit.Dispose()
}
$icons.Dispose();$halos.Dispose()
