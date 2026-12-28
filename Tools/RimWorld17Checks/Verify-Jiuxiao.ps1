# Compare the runtime XML with the signed-off Markdown, including paragraph breaks.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$design = Join-Path $root 'Design/2026-12-28/云间子_九霄天将芯片重构设计稿.md'
$spec = (Get-Content -LiteralPath $design -Raw -Encoding UTF8).Replace([string][char]13, '')
$blocks = [regex]::Matches($spec, '(?m)(?:^ *>[^\n]*\n)+')
if ($blocks.Count -ne 5) { throw "Unexpected number of description blocks in $design" }
$expected = @{}
$keys = 'Windstep', 'Starseer', 'CloudCommandChip', 'YJZ_ReactorDamaged', 'YJZ_ReactorIntact'
for ($i = 0; $i -lt $keys.Count; $i++) {
    $body = ($blocks[$i].Value.TrimEnd() -replace '(?m)^ *> ?', '')
    if ($i -lt 3) {
        $expected['YJZ_MilianFitting_' + $keys[$i]] = $body
        $expected['YJZ_Hediff_' + $keys[$i]] = $body
    } else { $expected[$keys[$i]] = $body }
}
foreach ($m in [regex]::Matches($spec, '(YJZ_Hediff_\w+)[^\n]*?：\x60([^\x60]+)\x60')) {
    $expected[$m.Groups[1].Value] = $m.Groups[2].Value
}
if ($expected.Count -ne 11) { throw 'Missing status or fitting descriptions' }
$docs = @{}
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root '1.7/Defs') -Filter 'Yunjianzi_*.xml' -Recurse) {
    if ($file.BaseName -notin 'Yunjianzi_ShenjiFittings','Yunjianzi_CloudCommandChip','Yunjianzi_ShenjiPower') { continue }
    [xml]$xml = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    foreach ($node in $xml.SelectNodes('/Defs/*[defName]')) {
        $docs[$node.Name + '/' + $node.defName] = $node
    }
}
$count = 0
foreach ($key in $expected.Keys) {
    $nodes = @($docs.Values | Where-Object defName -CEQ $key)
    $required = if ($key -like 'YJZ_Reactor*') { 2 } else { 1 }
    if ($nodes.Count -ne $required) { throw "Unexpected number of definitions for $key" }
    foreach ($node in $nodes) {
        if (([string]$node.description).Replace([string][char]13, '') -cne $expected[$key]) { throw "Copy mismatch in $($node.Name) $key" }
        $count++
    }
}
foreach ($key in $keys[0..2]) {
    $item = $docs["MilianModification.MilianComponentDef/YJZ_MilianFitting_$key"]
    $implant = $docs["HediffDef/YJZ_Hediff_$key"]
    if ($item.milianComponent.installHediff -cne $implant.defName -or $implant.spawnThingOnRemoved -cne $item.defName) {
        throw "Broken installation/uninstallation link for $key"
    }
}
Write-Output "PASS $count exact descriptions and 3 fitting/implant pairs"
