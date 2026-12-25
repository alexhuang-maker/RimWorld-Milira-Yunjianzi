$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$dest=(Resolve-Path -LiteralPath "$PSScriptRoot/../../../1.7/Textures/Yunjianzi/Alchemy").Path
foreach($pill in 'Guiyuan','Xumai','Ningshen','Zuowang'){
    $im=[Drawing.Bitmap]::new("$PSScriptRoot/$pill.png")
    $sprite=[Drawing.Bitmap]::new(96,96,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g=[Drawing.Graphics]::FromImage($sprite)
    try{
        if($im.Width -ne $im.Height -or $im.GetPixel(0,0).A -ne 0){throw $pill}
        $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.DrawImage($im,[Drawing.Rectangle]::new(0,0,96,96),[Drawing.Rectangle]::new(0,0,$im.Width,$im.Height),[Drawing.GraphicsUnit]::Pixel)
        $g.Flush()
        $sprite.Save("$dest/$pill.png",[Drawing.Imaging.ImageFormat]::Png)
    }finally{$g.Dispose();$sprite.Dispose();$im.Dispose()}
}
