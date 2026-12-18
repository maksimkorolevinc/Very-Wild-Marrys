# Проверки третьей лабораторной

## Освещение Store

- `StoreLighting.json` содержит сырые времена кадров и GPU, число треугольников, настройки камеры и названия загруженных lightmaps. Каждый из трёх режимов измерялся трижды по 160 кадров после прогрева.
- `StoreBaked.png`, `StoreRealtime.png` и `StoreRealtimeShadows.png` показывают один ракурс исходного магазина. Штатный режим загружает `StoreData/LightingData.asset` и девять lightmaps. Для сравнения оба realtime-режима используют одинаковые прожекторы на месте запечённых прямоугольных светильников.
- `Source-hashes.json` и `Lightmap-hashes.json` подтверждают совпадение сохранённой Store, LightingData и восемнадцати цветовых и направленных текстур в рабочем проекте и проверочной копии. `BuildSummary.txt` относится к сборке этой копии.

## Проверка LOD

`LOD.json` и `LOD-distance-*.png` относятся к сцене `Assets/Game/Scenes/Sandbox/GraphicsLab/GraphicsLab.unity`. Они показывают проверку трёх уровней модели контейнера и замеры при двух настройках LOD с одинаковым светом.

## Как повторить замеры Store

Сделай проверочную копию проекта с сохранёнными `Store.unity` и `StoreData`. Скопируй `StoreLightingBenchmark.cs` в папку `Assets/Game/Scenes/Sandbox/GraphicsLab` этой копии. Скрипт включается специальным определением только при измерительной сборке. В PowerShell подставь абсолютный путь к проверочной копии в `$project`, проверь путь в выводе `editor_status` и вызови сборку через Unity CLI.

```powershell
$unity = Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe'
& $unity --json command --project-path $project editor_status
$source = 'Docs/Методы оптимизации игровых проектов/Лабораторная 03/Проверки/Lab03StoreBuild.cs'
$argsJson = ConvertTo-Json -InputObject @($project) -Compress
& $unity --json command --project-path $project --timeout 600 --detach run_script --file $source --entry Lab03StoreBuild.Run --args $argsJson --timeout_ms 550000
```

Windows-плеер запустится после сборки. Он загружает `Store` по обычному пути, фиксирует камеру и приостанавливает игровой таймер. По завершении рядом с плеером появится `StoreLightingEvidence/Complete.txt`, а также JSON и PNG.

