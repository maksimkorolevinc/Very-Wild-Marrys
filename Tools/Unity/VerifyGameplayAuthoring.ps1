param([string]$ProjectPath = 'C:\Projects\Very Wild Berries')
$ErrorActionPreference = 'Stop'
$tagText = Get-Content -LiteralPath (Join-Path $ProjectPath 'ProjectSettings/TagManager.asset') -Raw
$layerBlock = [regex]::Match($tagText, '(?ms)^  layers:\r?\n(.*?)^  m_SortingLayers:').Groups[1].Value
$layers = @([regex]::Matches($layerBlock, '(?m)^  -([^\r\n]*)') | ForEach-Object { $_.Groups[1].Value.Trim() })
$heldLayer = [array]::IndexOf($layers, 'Hold')
if ($heldLayer -lt 0) { throw 'Hold layer is not configured' }
$checks = @()
foreach ($itemName in @('Beer', 'Scanner')) {
    $prefabPath = Join-Path $ProjectPath "Assets/Game/Items/Content/$itemName/${itemName}Pickup.prefab"
    $text = Get-Content -LiteralPath $prefabPath -Raw
    $checks += [pscustomobject]@{
        name = "$itemName world prefab has no Hold layer"
        passed = -not [regex]::IsMatch($text, "(?m)^  m_Layer: $heldLayer\r?`$")
    }
}
$sceneText = Get-Content -LiteralPath (Join-Path $ProjectPath 'Assets/Game/Scenes/Game/Store.unity') -Raw
$useBlock = [regex]::Match($sceneText, 'guid: 9a99fbf1001d45f7aa34d13fe93f1fec[^\n]*\n(?:(?!---)[\s\S])*?promptView: \{fileID: (\d+)\}')
$grabBlock = [regex]::Match($sceneText, 'guid: d3e8a17c6b4f49d2a0c5e7b1f9362a4d[^\n]*\n(?:(?!---)[\s\S])*?pickupPromptView: \{fileID: (\d+)\}')
$checks += [pscustomobject]@{
    name = 'F and E prompts have separate visibility owners'
    passed = $useBlock.Success -and $grabBlock.Success -and $useBlock.Groups[1].Value -ne $grabBlock.Groups[1].Value
}
$checks | ConvertTo-Json
if ($checks.Where({ -not $_.passed }).Count -gt 0) { exit 1 }
