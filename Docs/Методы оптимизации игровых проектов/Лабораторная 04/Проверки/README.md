# Проверка навигационной сцены

- `Карты.json` фиксирует участок запечённого NavMesh `Store`, размеры сеток, их точки привязки и размер компоненты связности.
- `Замеры.json` содержит 36 конфигураций, сырые времена семи повторов, медианы, длины эталонных маршрутов, число раскрытий и сравнений.
- `Компиляция.json`, `Console.json` и `Сцена.json` фиксируют проверки в основном проекте.
- `PlayMode.json`, `Маршрут.png` и `У_цели.png` получены в Play Mode в проверочном проекте с теми же файлами сцены, скриптов и сеток. `PlayConsole.json` содержит исключение Unity Search при индексации редактора. Сценарий завершился успешно.

## Сцена

`Assets/Game/Actors/NavigationLab/NavigationLab.unity`. Сценарий находится в отдельной сцене проекта. `GridPathfinder.cs` содержит общий поиск и обе очереди. `StoreNavigationDemo.cs` отвечает за выбор цели и перемещение покупателя по найденному маршруту.

## Повторение замеров

В PowerShell подставь путь проекта. Убедись, что поле `data.target.projectPath` соответствует выбранному редактору.

```powershell
$project = 'C:/Projects/Very Wild Berries'
$unity = Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe'
& $unity --json command --project-path $project editor_status
$path = 'Docs/Методы оптимизации игровых проектов/Лабораторная 04/Проверки/NavLabBenchmark.cs'
$output = Join-Path $project 'Temp/Lab04Results'
$payload = ConvertTo-Json -InputObject @($output) -Compress
& $unity --json command --project-path $project --timeout 70 run_script --file $path --entry NavLabBenchmark.Run --args $payload --timeout_ms 65000
```

Запускай замеры в Edit Mode и дождись результата с `count: 36`. Результат окажется в `Temp/Lab04Results/Замеры.json`.

## Показ

В отдельной копии проекта проверь `editor_status`, открой `NavigationLab.unity` через `open_scene` и запусти `editor_play`. На карте есть маршрут до стойки. Можно выбрать A* или Дейкстру, переключить очередь и указать новую цель кликом по проходимой клетке. По окончании показа вызови `editor_stop`. Для автоматического теста в открытой сцене используется `NavLabPlay.Run` из `NavLabPlay.cs`.


