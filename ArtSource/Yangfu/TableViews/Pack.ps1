param([string]$FFmpeg='ffmpeg')
$ErrorActionPreference='Stop'
# Equal X/Y pixel density on the 3x2 and 2x3 meshes. Only trim empty margin.
$packed=Join-Path $PSScriptRoot 'Packed'
New-Item -ItemType Directory -Force $packed | Out-Null
Copy-Item "$PSScriptRoot/north.png" $packed
$views=@{
 west='crop=928:1440:20:8,scale=426:662'
 east='crop=928:1440:94:8,scale=426:662'
 south='crop=1536:1024:0:0,scale=768:512'
}
foreach($view in $views.Keys){
 $size=if($view -eq 'south'){'768:512'}else{'512:768'}
 $filter="format=rgba,$($views[$view]):flags=lanczos,pad=${size}:(ow-iw)/2:(oh-ih)/2:color=black@0,setsar=1,format=rgba"
 & $FFmpeg -v error -y -i "$PSScriptRoot/$view.png" -vf $filter "$packed/$view.png"
 if($LASTEXITCODE){throw "Packing failed for $view"}
}
