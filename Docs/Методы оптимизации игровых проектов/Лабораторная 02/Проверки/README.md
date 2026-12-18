# Проверка лабораторной работы 2

- `Проверка.json` содержит результат прогона звуковой системы и Observer в сохранённой сцене Store. Время от запроса до звука относится к одному запуску редактора.
- `Observer.png` показывает HUD после контрольной публикации события завершения заказа.
- `Проверка_проекта.json` фиксирует компиляцию и зависимости ресурсов после переноса в основной проект.
- `Проверка_сцен.json` содержит результат проверки содержимого сохранённого проекта.
- `EditMode.xml` и `PlayMode.xml` содержат результаты пакетных прогонов Unity CLI. Прошли все 41 тест EditMode и 12 тестов PlayMode из `ItemRuntimePlayModeTests`.

## Как повторить

Открой тестовую копию проекта через Unity CLI и выполни команды PowerShell из её корня.

```powershell
$project = (Get-Location).Path
$proof = 'Docs/Методы оптимизации игровых проектов/Лабораторная 02/Проверки/Lab02Proof.cs'
$output = Join-Path $project 'Temp/Lab02Proof'
$payload = ConvertTo-Json -InputObject @($output) -Compress
unity command --project-path $project open_scene --path 'Assets/Game/Scenes/Game/Store.unity'
unity command --project-path $project editor_play
```

Дождись, пока `unity command --project-path $project editor_status` покажет `playMode: playing`. Затем запусти проверку.

```powershell
try {
    unity command --project-path $project --timeout 60 run_script --file $proof --entry Lab02Proof.Run --args $payload --timeout_ms 55000
}
finally {
    unity command --project-path $project editor_stop
}
```

Результат появится в `Temp/Lab02Proof`. Скрипт запускает контролируемый сценарий с двумя компонентами звуковой реакции, настроенными по префабу покупателя, и публикует событие для игрового HUD.
