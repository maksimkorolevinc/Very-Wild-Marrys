from pathlib import Path
import json,re,zipfile
root=Path(__file__).resolve().parents[2]
current={};duplicates={}
for meta in (root/'Assets').rglob('*.meta'):
    asset=meta.with_suffix('')
    if not asset.is_file():continue
    match=re.search(r'^guid: ([a-f0-9]{32})',meta.read_text(encoding='utf-8-sig'),re.M)
    if not match:continue
    guid=match.group(1);path=asset.relative_to(root).as_posix()
    if guid in current:duplicates.setdefault(guid,[current[guid]]).append(path)
    current[guid]=path
preserved=[];removed=[];renamed=[]
with zipfile.ZipFile(root/'Backups/Architecture-2026-09-30.zip') as archive:
    names=set(archive.namelist())
    for name in sorted(names):
        if not name.startswith('Assets/') or not name.endswith('.meta'):continue
        old=name[:-5]
        # Folder metadata is intentionally excluded; empty containers are removed.
        if old not in names and (not Path(old).suffix or any(entry.startswith(old+'/') for entry in names)):continue
        match=re.search(r'^guid: ([a-f0-9]{32})',archive.read(name).decode('utf-8-sig'),re.M)
        if not match:continue
        guid=match.group(1)
        if guid not in current:removed.append(old)
        else:
            preserved.append(old)
            if current[guid]!=old:renamed.append({'guid':guid,'before':old,'after':current[guid]})
expected_removed={
    'Assets/Scripts/Player/Activities/SmokingController.cs',
    'Assets/Scripts/Player/Activities/DrinkingController.cs',
    'Assets/Scripts/Items/BeerAnimationEvent.cs',
    'Assets/Scripts/Interaction/Runtime/ICigaretteInventory.cs',
    'Assets/Scripts/Interaction/Runtime/IDrinkConsumer.cs',
    'Assets/Scripts/Player/IHitable.cs',
    'Assets/Scripts/Shared/DoTweenAnimator.cs',
    'Assets/Scripts/Actors/Runtime/PigActivityStrategy.cs',
    'Assets/Content/Actors/PigActivityStrategy.asset',
    'Assets/Scripts/Infrastructure/Unity/Interaction/PickupPromptView.cs',
    'Assets/Scripts/Items/WardrobeDoor.cs',
    'Assets/Scripts/Editor/ArchitectureRuntimeSmokeOneShot.cs',
    'Assets/Scripts/Editor/CustomerRegressionSmokeMenu.cs',
    'Assets/Scripts/Editor/SaveOpenScenesOneShot.cs',
    'Assets/Scenes/SampleScene.unity.devspace-patch-20180-b4dda278-71c4-4fce-973f-717ba1ae72c4.original'
}
unexpected=sorted(set(removed)-expected_removed)
result={'success':not unexpected and not duplicates,'preservedAssetGuids':len(preserved),'changedPaths':len(renamed),'removedObsoleteAssets':removed,'unexpectedLostGuids':unexpected,'duplicateGuids':duplicates,'manifest':renamed}
path=root/'Docs/Verification/AssetMoves.json';path.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in result.items() if k!='manifest'},ensure_ascii=False))
if unexpected or duplicates:raise SystemExit(1)
