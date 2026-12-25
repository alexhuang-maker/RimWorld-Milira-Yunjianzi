# Pack the two transparent paintings for the existing three-layer turret renderer.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$art = Join-Path $root 'ArtSource/Buildings/SwordNurturingPool'
$runtime = Join-Path $root 'Content/Textures/Yunjianzi/Buildings/Security'
$altar = [Drawing.Bitmap]::new("$art/Altar.png")
$blade = [Drawing.Bitmap]::new("$art/Blade.png")

function Export-PoolLayer($name, $width, $height, [scriptblock]$paint) {
    $cell = [Drawing.Bitmap]::new($width, $height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($cell)
    try {
        $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
        & $paint $g
        $cell.Save("$runtime/SwordNurturingPool_$name.png", [Drawing.Imaging.ImageFormat]::Png)
    } finally { $g.Dispose(); $cell.Dispose() }
}

try {
    if ($altar.Size -ne [Drawing.Size]::new(1254,1254) -or $blade.Size -ne [Drawing.Size]::new(1024,1536)) {
        throw 'Check socket coordinates against the new source sheets.'
    }
    $poolRect = [Drawing.Rectangle]::new(6,17,500,500)
    Export-PoolLayer Base 512 512 {
        param($g)
        $g.DrawImage($altar, $poolRect)
    }
    Export-PoolLayer Sword 256 512 {
        param($g)
        # The in-world quad measures 0.72 x 1.42 cells.
        $g.DrawImage($blade, [Drawing.Rectangle]::new(0,0,256,512),
            [Drawing.Rectangle]::new(123,0,778,1536), [Drawing.GraphicsUnit]::Pixel)
    }
    Export-PoolLayer LockOverlay 512 512 {
        param($g)
        # Graphic.Print applies the southward Def offset only to the static pool.
        $shift = [int][Math]::Round(512 * .08 / 2.15)
        $g.SetClip([Drawing.Rectangle]::new(225,(250+$shift),62,66))
        $g.DrawImage($altar, [Drawing.Rectangle]::new(6,(17+$shift),500,500))
    }
    Export-PoolLayer Icon 512 512 {
        param($g)
        # The architect draws a single texture. Seat the sword behind the near lip.
        $iconBase = [Drawing.Rectangle]::new(8,48,496,496)
        $g.DrawImage($altar, $iconBase)
        $g.DrawImage($blade, [Drawing.Rectangle]::new(143,1,226,339))
        $g.SetClip([Drawing.Rectangle]::new(224,279,64,64))
        $g.DrawImage($altar, $iconBase)
    }
} finally { $altar.Dispose(); $blade.Dispose() }
