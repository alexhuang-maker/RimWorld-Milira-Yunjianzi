# Jade, gold and moonsteel, shared by the deployed array and its moving echoes.
param([string]$Destination="$PSScriptRoot/../../Content/Textures/Yunjianzi/Weapons")
Add-Type -AssemblyName WindowsBase,PresentationCore
$visual=[Windows.Media.DrawingVisual]::new()
$dc=$visual.RenderOpen()
$dc.PushTransform([Windows.Media.ScaleTransform]::new(3,3))
function Draw-Facet($rgb,$path,[double]$width=0){
 $pen=$null
 if($width -gt 0){$pen=[Windows.Media.Pen]::new([Windows.Media.BrushConverter]::new().ConvertFromString("#132E3C"),$width);$pen.LineJoin="Round"}
 $dc.DrawGeometry([Windows.Media.BrushConverter]::new().ConvertFromString("#$rgb"),$pen,[Windows.Media.Geometry]::Parse($path))
}
Draw-Facet '47C7C0' 'M126,212 Q116,224 105,231 Q119,228 122,224 L119,251 Q138,238 131,213 Z'
Draw-Facet 'ECFFFF' 'M125,216 Q129,231 120,249 Q137,232 130,214Z'
Draw-Facet 'B7FAF5' 'M129,214 Q136,236 150,237 Q143,232 135,214Z'
Draw-Facet '17546A' 'M123,169 L133,169 132,211 124,211Z' 3
Draw-Facet 'DBAE62' 'M123,184 L133,180 133,184 123,188Z M123,195 L133,191 133,195 123,199Z'
Draw-Facet '95E4EE' 'M128,5 L137,31 135,133 139,148 128,172 117,148 121,133 119,31Z' 3
Draw-Facet 'FCFFFC' 'M128,6 L128,170 118,147 122,133 120,31Z'
Draw-Facet '478FAD' 'M128,25 L132,43 128,149Z'
Draw-Facet '1C6776' 'M128,156 L113,159 Q94,158 91,145 Q86,167 117,173 L128,185 139,173 Q170,167 165,145 Q162,158 143,159Z' 3
Draw-Facet 'E9BE78' 'M91,145 Q94,158 113,158 L128,151 143,158 Q162,158 165,145 Q165,162 143,165 L128,162 113,165 Q91,162 91,145Z'
Draw-Facet 'FFF1B2' 'M128,147 L143,164 128,181 113,164Z M128,200 L137,211 128,221 119,211Z' 2
Draw-Facet '159DA4' 'M128,153 L137,164 128,175 119,164Z M128,204 L133,211 128,217 123,211Z'
Draw-Facet 'CEFFFF' 'M128,153 L128,166 119,164Z'
$dc.Pop();$dc.Close()
$b=[Windows.Media.Imaging.RenderTargetBitmap]::new(768,768,96,96,[Windows.Media.PixelFormats]::Pbgra32);$b.Render($visual)
$enc=[Windows.Media.Imaging.PngBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
$out=[IO.File]::Create("$Destination/CloudArrayEdge.png");try{$enc.Save($out)}finally{$out.Dispose()}
