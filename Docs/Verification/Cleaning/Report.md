# Проверка уборки и индикатора успеха — 2 октября 2026

## Изменение

Реализованы шанс 10% и один след на покупателя, уборка удержанием ЛКМ за 3 секунды, сохранение частичного прогресса, уменьшение opacity, движение метлы и центральное кольцо. Удар вне грязи сохранён. Зелёная галочка использует принятые события уборки/выдачи/возврата. Параметры и расширение: [Cleaning.md](../../Cleaning.md).

Изменения сцены и префабов выполнены в основном открытом Editor через официальный Unity CLI; изолированная копия в этом проходе не использовалась. Store загружалась с диска для каждого интеграционного теста.

## Артефакты

| Проверка | Результат |
|---|---|
| Компиляция | [Compilation.json](Compilation.json): completed, failed=false |
| PlayMode | [PlayMode-All.json](PlayMode-All.json): 61 passed, 0 failed; 9 проверок новой механики и прежние 52 |
| EditMode | [EditMode-All.json](EditMode-All.json): 31 passed, 0 failed |
| После переноса моделей | [PostMove-PlayMode.json](PostMove-PlayMode.json): реальная уборка в заново загруженной Store; 1 passed |
| Контент уборки | [Content.json](Content.json): ссылки Composition/HUD, prefab/strategies, floor trigger, сохранённые размеры, GUID; success=true |
| Общая сериализация | [Assets.json](Assets.json): 44 prefab, 95 configuration, 2 scene; problems=[] |
| Рескан кода | [CodeChanges.json](CodeChanges.json): 4 существующих runtime-файла, 15 новых; отдельно обновлён тест возвратов |
| Перенос пользовательских импортов | [Authoring.json](Authoring.json): три исходных GUID сохранены; старый baseline 5305 GUID также проходит verify_asset_guids.py |
| Другие новые импорты | [OtherImports.json](OtherImports.json): ковёр, вентиляция и пресет распределены; GUID и subasset ID сохранены, 1 + 38 mesh-ссылок Store сохранены |
| Свежая Console | [Errors](Console-Errors.json), [Warnings](Console-Warnings.json): после cursor 6127 записей нет, dropped=false |
| Финальное окружение | [FinalEditor.json](FinalEditor.json): Store сохранена, sceneDirty=false, Play Mode выключен, Run In Background=false, capture environment снят |

Отдельный повтор EditMode был ошибочно запущен до полного выхода предыдущего Test Runner из Play Mode. Это вызвало 8 editor-ошибок SaveModifiedScene/cleanup в диапазоне 6120–6127: [история](Console-WithTestRunnerErrors.json). Запуск отменён через CLI, Play Mode завершён; повтор в stopped Editor дал 31 passed. Между начальным cursor 4900 и последним итоговым 6142 других ошибок не было; warnings отсутствовали. История сохранена, видимая Console очищена только после проверки и исправления порядка запуска.

Детерминированная проверка IRandomSource использует значения 0.099 и 0.1 при пороге 10%. Настоящий покупатель движется по NavMesh; стояние/пауза не создают след. У выбранного покупателя уборка его пятна не разрешает второй след. Это проверка порога и владения попыткой, а не статистический тест распределения Random.

Удержание управляется виртуальной мышью Input System через реальный router. Проверяются фактический ray, URP fadeFactor, движение pivot в течение интервала, Tween cleanup, сохранение прогресса, pause/block/drop и новый запуск сессии. Смена кадра относительно yoyo не используется как доказательство отсутствия анимации.

Правильная физическая выдача с несколькими collider и UI-кнопка возврата проверяются существующими CustomerReturnPlayModeTests с дополнительными assertions галочки. Отдельный тест отвергает wrong/stale/duplicate-команды и проверяет единичное отображение. Составная стратегия также проверяется с заряжаемым fallback: его таймер, пауза, отпускание и завершение сохраняют контракт.

## Визуальная проверка

Снимки получены из composited Game view с Overlay HUD. Проверены подсказка, частично заполненное кольцо, уменьшившаяся грязь и галочка после завершения. При ручном размещении камеры для теста её поза согласована с CharCam — реальным mount предмета; обычный gameplay сохраняет управление Cinemachine.

- [Подсказка](Cleaning-Hint.png)
- [Уборка и прогресс](Cleaning-Progress.png)
- [Завершение](Cleaning-Success.png)

В раннем прогоне луч попадал в Floor раньше DirtDecal: trigger находился ниже пола. Коллайдер перенесён к поверхности, положение projector не менялось. Визуальная проверка выявила отсутствие CanvasRenderer у новых Graphic; обязательный компонент добавлен, сохранён в prefab, а тест проверяет наличие renderer и переданную ему геометрию. [Первый прогон](PlayMode-First.json) сохранён как диагностика и не является результатом приёмки.

## Сохранность и пределы проверки

Текстура, материал и prefab находятся в World/Content/Cleaning. Новые Carpet.fbx и Ventilation.fbx находятся в World/Content/Props/Art; CommonPaletteFbxImport.preset — в Editor/ImportSettings. Пользовательские position (-16.77, 1.26, -20.499), decal size (3, 3, 1), поза модели метлы и размер компьютера сохранены. Копии исходников/сцены находятся в Backups/Cleaning-2026-10-02; SourcePaths.json сопоставляет уникальные исходные имена кода из Before.zip с путями проекта.

Проверка покрывает текущую Store и текущий контент. Баланс будущих вариантов грязи, целый игровой день и случайные сочетания всех encounters отдельным ручным прохождением не проверены. Открытые пункты общего ArchitectureReview не закрываются зелёными тестами этой механики.
