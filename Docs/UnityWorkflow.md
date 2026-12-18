# Проверка через Unity CLI

Используется официальный Unity CLI и установленный в проекте com.unity.pipeline. Команды выполняются против открытого Editor проекта. Текущие пути движка и версию уточняй через CLI/ProjectSettings, а не через сторонний инструмент.

Пример PowerShell:

```powershell
$unityCli = Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe'
$projectPath = 'C:/Projects/Very Wild Berries'
& $unityCli --json command --project-path $projectPath editor_status
& $unityCli --json command --project-path $projectPath eval --code 'UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceUpdate); return "Refreshed";'
& $unityCli --json command --project-path $projectPath recompile
& $unityCli --json command --project-path $projectPath recompile_status
& $unityCli --json command --project-path $projectPath run_tests --mode editor --async_tests true
& $unityCli --json command --project-path $projectPath test_status
& $unityCli --json command --project-path $projectPath run_tests --mode playmode --async_tests true
& $unityCli --json command --project-path $projectPath test_status
& $unityCli --json command --project-path $projectPath console --level error --since <cursor> --tail 100
```

Refresh импортирует добавленные файлы; request recompile сам по себе не доказывает, что новый файл включен. Дождись завершения компиляции и проверь failed/errors и свежую Console. Статус ready не заменяет проверку ошибок компилятора: Editor может продолжать использовать предыдущую сборку после неуспешной компиляции. Если новый тест не обнаруживается, сначала проверь импорт и актуальность тестовой сборки. Test status должен быть completed с ожидаемым ненулевым числом тестов; Summary=0 не означает успешную проверку. Результаты сохраняются в Temp/pipeline_test_status.json.

Для сцены/префабов используй run_script с временным C# вне Assets. Проверяй вложенный data.result.success: внешний success может означать только доставку команды. После изменения сериализации сохрани assets/scene и заново загрузи игровую сцену с диска. Один запуск уже открытой сцены не проверяет сохраненные ссылки.

После изменения runtime-кода или сериализованного контента:

1. Компиляция без ошибок.
2. Применимые EditMode и PlayMode проверки поведения.
3. Загрузка Store с диска, запуск и пауза/возобновление/выход.
4. Свежие error и warn Console относительно сохраненного cursor.
5. Проверка сцены/префабов на missing script, обязательные ссылки, правильные interface-типы и существование/сигнатуры активных persistent UnityEvent. Проверка GUID не заменяет проверку callback. Текущий ValidateProject покрывает только часть этого списка (AR15).

Для изменения движения, камеры, UI или анимаций дополнительно запусти нужный сценарий в Play Mode и посмотри Game view/снимок. Не объявляй полную визуальную проверку всех игровых ситуаций по результатам unit-тестов.

Подбирай проверки по измененному контракту. Для pause проверь также NPC deadlines/activities, NavMesh, мировую физику и slow motion. Для Stop/reset — новый заход в той же сцене без старых объектов и callbacks. Для команд — rejected до принятия, исключение частичного старта и повтор одной операции. Для lifetime — disable/enable, уничтожение target и изменение подписок внутри callback. Предыдущие 35 успешных тестов не закрывают открытые AR01–AR22.

Изменение только документации требует проверки ссылок, имен классов, соответствия фактам и разделения действующего поведения/плана. Повтор полного PlayMode-прогона без изменения кода/ассетов не нужен. Read-only проверки архитектурного аудита описаны в [Verification/README.md](Verification/README.md).

Готовые проверки вне Assets:

```powershell
& $unityCli --json command --project-path $projectPath run_script --file Tools/Unity/ValidateProject.cs --entry ValidateProject.Run
& $unityCli --json command --project-path $projectPath run_script --file Tools/Unity/VerifyActorAnimations.cs --entry VerifyActorAnimations.Run
python Tools/Unity/verify_asset_guids.py
```

GameplaySmoke.cs содержит фазы Start/Inspect/Serve/VerifyPause/Stop для ручного прогона через run_script в Play Mode. Start создает тестовую поставку и NPC, поэтому используй его только в проверке, не в пользовательском прохождении. Serve вызывается после подхода клиента к стойке; VerifyPause изолирует физический Escape на время измерения. Stop возвращает сессию в меню; OpenAutomaticDoors открывает реальные автоматические двери перед editor_stop для проверки teardown. editor_stop завершает Play Mode.

В проекте Run In Background по умолчанию выключен. Для автоматического PlayMode-прогона против общего Editor можно временно включить PlayerSettings.runInBackground через CLI, предварительно сохранив его значение, и вернуть его после editor_stop. Это настройка проверочного окружения: не оставляй изменение поведения при потере фокуса в проекте без отдельного решения. При зависании CLI сначала проверь фокус, готовность импорта и завершение domain reload.

Console pipeline хранит историю независимо от очистки видимой Console: сравнивай свежие записи по cursor. После Refresh/доменного reload сначала дождись editor_status ready; при connection reset повтори команду после готовности. Не принимай оторванный ответ run_script за результат проверки.

capture_game_view с source=screen показывает HUD и требует Play Mode. В этой версии CLI save_path разрешается внутри Assets; после capture вынеси проверочный PNG в Docs/Verification и удали временный Unity-ассет через AssetDatabase. Не оставляй отчеты/скриншоты в игровых ресурсах.

Перед очередным run_tests проверь editor_status: предыдущий completed-отчёт не гарантирует, что Editor уже вышел из Play Mode. Если он ещё playing, завершай тестовый Play через editor_stop и дождись stopped. Иначе Test Runner может попытаться сохранить сцену во время игры и сорвать прогон.

Если PlayMode-прогон остаётся на InitTestScene с 1–2 кадрами, проверь Application.runInBackground в самом Play Mode. Помимо временного PlayerSettings.runInBackground может понадобиться Application.runInBackground=true и фокус Game view через EditorWindow.GetWindow(GameViewType).Focus() в CLI eval. Повторять такую активацию нужно только при фактической остановке кадров; финальные project settings восстанови после editor_stop.

Если Editor не исполняет команды main thread, хотя transport heartbeat показывает ready, не выдавай это за готовность игры. Сохрани доступные копии/хеши и запроси состояние окна у пользователя; не закрывай его принудительно с потерей unsaved scene. Независимую проверку можно выполнить в изолированной копии через `unity test`/`unity run`. Сравни проверенные runtime-исходники и GUID с основным проектом; возвращай только нативно сохранённые ассеты после проверки отсутствия новых пользовательских изменений. Явно укажи изолированный проект в отчёте.

Для проверки 2 октября `GameplayReturnsBatchAuthoring.cs` выполняется только в batch validation copy; остальные скрипты authoring находятся в Tools/Unity. `GameplayReturnsConsoleCapture.cs` — одноразовый NUnit observer для test assembly этой копии. Он записывает warnings/errors, не подавляя LogAssert. Для скриншотов `VWM_VERIFICATION_DIRECTORY` указывает каталог Docs; RenderPipeline.StandardRequest захватывает camera stack, без Screen Space Overlay HUD. В batch режиме перед снимком обновляется temporal history несколькими реальными render request, чтобы редкое кадрирование не создавало ложный motion blur.
