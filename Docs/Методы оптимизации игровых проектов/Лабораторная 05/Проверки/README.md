# Проверки лабораторной работы 5

- `Benchmark.json` содержит по семь повторов для каждой нагрузки и стратегии. Один повтор состоит из четырёх волн. Здесь же находятся размеры, настройки и итог выгрузки текстур.
- `Before.json` и `After.json` содержат состояние звуковых объектов после трёх последовательных циклов выгрузки. `Снимки памяти.zip` содержит снимки через API Unity Memory Profiler после третьего цикла. Их можно импортировать как `.snap` в Unity Memory Profiler.
- `RGBA32.png` и `BC3.png` показывают каждый загруженный вариант в Play Mode. Сравнение сделано в отдельном редакторе Unity 6000.6.0f1 на тех же ассетах сцены, что перенесены в Very Wild Berries.
- `Compilation.json` и `Console-before.json`, `Console-after.json` фиксируют проверки сравнительных прогонов. Отчёты XML относятся к тестам основного проекта.

## Как запустить

Сцена расположена по пути `Assets/Game/Audio/MemoryLab/MemoryLab.unity`. Запусти её в отдельной копии проекта через Unity CLI. Проверь в `editor_status`, что путь редактора соответствует копии. Команду открытия сцены запускай после сохранения открытых сцен. В Play Mode выбери вариант текстуры кнопкой в Game View.

## Как повторить замеры

В открытой тестовой сцене вызови скрипты через Unity CLI. Укажи абсолютный путь к тестовой копии в переменной `$project`.

```powershell
$unity = Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe'
& $unity --json command --project-path $project editor_status
$evidence = 'Docs/Методы оптимизации игровых проектов/Лабораторная 05/Проверки'
$output = Join-Path $project 'Temp/MemoryLabResults'
$payload = ConvertTo-Json -InputObject @($output,'After') -Compress
& $unity --json command --project-path $project --timeout 65 run_script --file "$evidence/Lab05Retention.cs" --entry Lab05Retention.Run --args $payload --timeout_ms 60000
$payload = ConvertTo-Json -InputObject @($output) -Compress
& $unity --json command --project-path $project --timeout 65 run_script --file "$evidence/Lab05Benchmark.cs" --entry Lab05Benchmark.Run --args $payload --timeout_ms 60000
```

Для повтора `Before` в отдельной тестовой копии используй исходные `AudioService.cs` и `SoundEmitter.cs` из папки «Исходный код до исправления». Компиляция должна завершиться до запуска Play Mode. Перед отдельным повтором выйди из Play Mode и запусти его заново.

Память ресурсов измерена `Profiler.GetRuntimeMemorySizeLong`. Сумма по эмиттерам включает GameObject и его три компонента. Отдельная величина общего выделенного объёма Unity в JSON относится ко всему редактору. Для оценки удержания используются конкретные объекты, ссылки и ключи.

