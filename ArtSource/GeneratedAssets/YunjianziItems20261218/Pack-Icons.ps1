$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$items=(Resolve-Path -LiteralPath "$PSScriptRoot/../../../Content/Textures/Yunjianzi/Items").Path
# Use the same 384px square RGBA runtime format as the other Jiuxiao chip textures.
foreach ($part in @('HeavenSpring','VineScale','Windstep','Starseer','SpiritArtProcessorChip')) {
    $dir=if ($part -in 'HeavenSpring','VineScale') {$items} else {"$items/Components"}
    $source=[Drawing.Bitmap]::new("$PSScriptRoot/$part.png")
    $packed=[Drawing.Bitmap]::new(384,384,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g=[Drawing.Graphics]::FromImage($packed)
    try {
        if ($source.Width -ne $source.Height -or $source.GetPixel(0,0).A -ne 0) { throw "Invalid source $part" }
        $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.DrawImage($source,[Drawing.Rectangle]::new(0,0,384,384),[Drawing.Rectangle]::new(0,0,$source.Width,$source.Height),[Drawing.GraphicsUnit]::Pixel)
        $g.Flush()
        $packed.Save("$dir/$part.png",[Drawing.Imaging.ImageFormat]::Png)
    } finally { $g.Dispose(); $packed.Dispose(); $source.Dispose() }
}
