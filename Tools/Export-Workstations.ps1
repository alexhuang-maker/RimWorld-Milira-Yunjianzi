# Pack each painted view with uniform scaling so the round fittings stay round.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=Split-Path $PSScriptRoot -Parent
$art=Join-Path $root 'ArtSource/Buildings/Workstations'
$tex=Join-Path $root 'Content/Textures/Yunjianzi'
$forge='Buildings/Production/TrueJadeForge'
$desk='Building/TalismanTable'
function Export-WorkstationView($source,$target,$width,$height,$x,$y,$w,$h,$span=0,$left=-1,$top=-1){
    $im=[Drawing.Bitmap]::new("$art/$source.png")
    $bitmap=[Drawing.Bitmap]::new($width,$height,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g=[Drawing.Graphics]::FromImage($bitmap)
    try {
        $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
        $ratio=if($span){$span/[math]::Max($w,$h)}else{[math]::Min(($width-8)/$w,($height-8)/$h)}
        $dw=[int]($ratio*$w)
        $dh=[int]($ratio*$h)
        if($left -lt 0){$left=[int](($width-$dw)/2)}
        if($top -lt 0){$top=[int](($height-$dh)/2)}
        if($left+$dw -gt $width -or $top+$dh -gt $height){throw "Clipped workstation: $target"}
        $rect=[Drawing.Rectangle]::new($left,$top,$dw,$dh)
        $g.DrawImage($im,$rect,[Drawing.Rectangle]::new($x,$y,$w,$h),[Drawing.GraphicsUnit]::Pixel)
        $bitmap.Save("$tex/$target.png",[Drawing.Imaging.ImageFormat]::Png)
    } finally { $g.Dispose();$bitmap.Dispose();$im.Dispose() }
}
# At 2.2 cells across the 512px canvas, the two cell centres fall at
# 140 and 372. Register the furnace over the cell facing the operator.
Export-WorkstationView ArmillaryKiln "${forge}_north" 512 512 0 10 1258 600 460 4 108
Export-WorkstationView ArmillaryKiln "${forge}_south" 512 512 0 628 1263 600 460 48 108
Export-WorkstationView ArmillaryKilnSides "${forge}_east" 512 512 66 35 550 1164 472 144 6
Export-WorkstationView ArmillaryKilnSides "${forge}_west" 512 512 628 43 554 1156 464 145 43
Export-WorkstationView ArmillaryKiln "${forge}_Icon" 512 512 0 10 1258 600
# The desk has upright feet and brushes. Its cloud cradle points inward from
# the far rail in each independently illustrated view.
Export-WorkstationView Desk "${desk}_north" 768 512 62 18 852 466
Export-WorkstationView DeskSouth "${desk}_south" 768 512 8 117 1520 782
Export-WorkstationView Desk "${desk}_east" 512 768 1008 82 465 839
Export-WorkstationView DeskWest "${desk}_west" 512 768 22 37 882 1614
Copy-Item -LiteralPath "$tex/${desk}_north.png" -Destination "$tex/$desk.png" -Force
