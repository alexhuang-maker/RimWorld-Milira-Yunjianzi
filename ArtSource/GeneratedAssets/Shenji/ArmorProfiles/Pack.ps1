param([string]$FFmpeg = 'ffmpeg')
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path "$PSScriptRoot/../../../../Content/Textures/Yunjianzi/Apparel/Shenji").Path
# Fit the whole drawing at a single scale. Preserve the shoulder, cuirass, belt and knee in the same projection.
foreach ($tier in 'Intermediate','Final'){
    $layout=if($tier -eq 'Intermediate'){'scale=230:345:flags=lanczos,pad=512:512:133:151'}else{'scale=248:372:flags=lanczos,pad=512:512:105:136'}
    & $FFmpeg -v error -y -i "$PSScriptRoot/$tier.png" -vf "format=rgba,$layout`:color=black@0,setsar=1,format=rgba" "$dir/ShenjiArmor_${tier}_Female_east.png"
    if ($LASTEXITCODE) { throw "Packing failed for $tier" }
}
