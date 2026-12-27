# Import the two transparent game atlases at their native 512px head anchors.
param([switch]$ShenjiOnly)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'ArtSource/GeneratedAssets'
$dest = Join-Path $root 'Content/Textures/Yunjianzi/Pawn'

function Export-HairLayer([string]$slot, [int[]]$cell, [int[]]$box, [int[]]$omit, [int[]]$splitAt, [switch]$Mirror) {
    $sprite = [Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $canvas = [Drawing.Graphics]::FromImage($sprite)
        try {
            $canvas.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
            $canvas.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $canvas.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $from = [Drawing.Rectangle]::new($cell[0], $cell[1], $cell[2], $cell[3])
            $to = [Drawing.Rectangle]::new($box[0], $box[1], $box[2], $box[3])
            if ($omit) { $canvas.ExcludeClip([Drawing.Rectangle]::new($omit[0],$omit[1],$omit[2],$omit[3])) }
            if ($splitAt) {
                # Register the scalp and tail separately where the locks pass through the cuff.
                $rest = [Drawing.Rectangle]::new($from.X,$splitAt[0],$from.Width,($from.Bottom-$splitAt[0]))
                $tail = [Drawing.Rectangle]::new($to.X,$splitAt[1],$to.Width,($to.Bottom-$splitAt[1]))
                $from.Height = $splitAt[0] - $from.Y
                $to.Height = $splitAt[1] - $to.Y
                $canvas.DrawImage($sheet, $tail, $rest, [Drawing.GraphicsUnit]::Pixel)
            }
            $canvas.DrawImage($sheet, $to, $from, [Drawing.GraphicsUnit]::Pixel)
        } finally { $canvas.Dispose() }
        if ($Mirror) { $sprite.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX) }
        $sprite.Save((Join-Path $dest "$slot.png"),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $sprite.Dispose() }
}

$sheet = [Drawing.Bitmap]::new("$src/Shenji/ShenjiCourt_Ink.png")
try {
    if ($sheet.Width -ne 1254 -or $sheet.Height -ne 1254) { throw 'Unexpected Shenji atlas dimensions' }
    # Anchor the fringe to the eyes, independent of the swept-back knot above it.
    Export-HairLayer Shenji/ShenjiHairFront_south (0,0,627,627) (92,75,314,314)
    Export-HairLayer Shenji/ShenjiHairFront_east (627,0,627,627) (105,79,300,300)
    Export-HairLayer Shenji/ShenjiHairFront_north (0,627,627,627) (89,84,314,314)
    Export-HairLayer Shenji/ShenjiHairBack_south (627,627,627,627) (114,104,289,248)
    foreach ($side in 'Front','Back') {
        Copy-Item -LiteralPath "$dest/Shenji/ShenjiHair${side}_south.png" -Destination "$dest/Shenji/ShenjiHair$side.png" -Force
    }
} finally { $sheet.Dispose() }

if ($ShenjiOnly) { return }
$sheet = [Drawing.Bitmap]::new("$src/Yunjianzi_ConceptRedraw_2026-08-22/YunjianziGathered_Ink.png")
try {
    if ($sheet.Width -ne 1254 -or $sheet.Height -ne 1254) { throw 'Unexpected Yunjianzi atlas dimensions' }
    # Align the diadem with the brows. The frontal tail sits behind the robe.
    Export-HairLayer HairFront/YunjianziHairFront_south (140,5,412,496) (143,138,228,275)
    Export-HairLayer HairFront/YunjianziHairFront_north (165,530,355,724) (149,136,214,374) -splitAt (895,352)
    # Exclude the neighbouring locks and the tip of the upper profile in this staggered atlas.
    Export-HairLayer HairBack/YunjianziHairBack_south (302,875,111,379) (232,340,67,170) (280,340,19,24)
    # HAR requests explicit east and west layers. Mirror the same profile at the head pivot.
    Export-HairLayer HairFront/YunjianziHairFront_east (672,530,380,624) (137,135,217,369) (310,135,44,36) -splitAt (865,335)
    Export-HairLayer HairFront/YunjianziHairFront_west (672,530,380,624) (137,135,217,369) (310,135,44,36) -splitAt (865,335) -Mirror
} finally { $sheet.Dispose() }
