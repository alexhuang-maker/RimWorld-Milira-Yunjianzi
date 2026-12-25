# Export the transparent source sheets into RimWorld texture cells.
param([ValidateSet("All", "Guzheng", "Banner")] [string]$Only = "All")
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$art = "$root/ArtSource/CultivationFacilities"
$buildings = "$root/Content/Textures/Yunjianzi/Buildings"
$effects = "$root/1.7/Textures/Yunjianzi/Buildings/Flow"
New-Item -ItemType Directory -Force -Path $effects | Out-Null

function Export-SpriteCell($Sheet,$SourceRect,$Width,$Height,$Name,$Placement = $null) {
    $sprite = [Drawing.Bitmap]::new($Width, $Height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $gr = [Drawing.Graphics]::FromImage($sprite)
        try {
            $gr.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $gr.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
            $gr.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
            if ($null -eq $Placement) { $Placement = [Drawing.Rectangle]::new(0,0,$Width,$Height) }
            $gr.DrawImage($Sheet,$Placement,
                [Drawing.Rectangle]::new($SourceRect[0],$SourceRect[1],$SourceRect[2],$SourceRect[3]),
                [Drawing.GraphicsUnit]::Pixel)
        } finally { $gr.Dispose() }
        $sprite.Save($Name,[Drawing.Imaging.ImageFormat]::Png)
    } finally { $sprite.Dispose() }
}

if ($Only -in @("All","Guzheng")) {
    # Fixed map camera: bridge tips always face up, near rim always faces down.
    # End views foreshorten the long axis inside the original 1x2 canvas.
    $source = "$root/ArtSource/Recreation/Guzheng"
    $target = "$buildings/Recreation"
    $front = [Drawing.Bitmap]::new("$source/Guzheng_Transparent.png")
    try {
        Export-SpriteCell $front @(0,19,1881,788) 512 256 "$target/Guzheng_west.png"
    } finally { $front.Dispose() }
    $rear = [Drawing.Bitmap]::new("$source/Guzheng_Reverse.png")
    try {
        Export-SpriteCell $rear @(0,0,2022,778) 512 256 "$target/Guzheng_east.png" ([Drawing.Rectangle]::new(5,13,502,218))
    } finally { $rear.Dispose() }
    $ends = [Drawing.Bitmap]::new("$source/Guzheng_EndViews.png")
    try {
        $box = [Drawing.Rectangle]::new(11,9,234,484)
        Export-SpriteCell $ends @(123,0,486,1254) 256 512 "$target/Guzheng_north.png" $box
        Export-SpriteCell $ends @(641,0,486,1254) 256 512 "$target/Guzheng_south.png" $box
    } finally { $ends.Dispose() }
}

if ($Only -eq "All") {
    $bases = [Drawing.Bitmap]::new("$art/Springs.png")
    try {
        Export-SpriteCell $bases @(0,0,887,887) 512 512 "$effects/Spring.png"
        Export-SpriteCell $bases @(887,0,887,887) 768 768 "$effects/DaoGate.png"
    } finally { $bases.Dispose() }
}

if ($Only -eq "All") {
    $icons = [Drawing.Bitmap]::new("$art/JadeAndPennant.png")
    try {
        Export-SpriteCell $icons @(88,89,548,552) 256 256 "$effects/Pearl.png"
        Export-SpriteCell $icons @(782,78,600,594) 384 384 "$effects/CelestialPearl.png"
    } finally { $icons.Dispose() }
}

if ($Only -in @("All","Banner")) {
    $banner = [Drawing.Bitmap]::new("$root/ArtSource/Buildings/YunjianziBanner/processed/SpiritPennant.png")
    try {
        Export-SpriteCell $banner @(0,0,$banner.Width,$banner.Height) 256 384 "$buildings/YunjianziBannerProjection.png"
    } finally { $banner.Dispose() }
}
