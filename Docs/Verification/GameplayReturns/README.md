# Проверка движения, очереди и возвратов — 2 октября 2026

Unity 6000.6.0f1, URP, официальный Unity CLI. Итог: **47 PlayMode + 31 EditMode passed**, 0 failed. Свежая игровая Console: **0 errors, 0 warnings**. Проверены сохранённая Store и реальные customer/item prefabs.

| Проверка | Результат | Доказательство |
|---|---|---|
| Полный PlayMode, включая прежние проверки предметов/сессии | 47 passed, 0 failed | [Isolated-PlayMode-Final.xml](Isolated-PlayMode-Final.xml) |
| EditMode, включая identity, arrival ties, stale/repeated commands и post-commit exceptions | 31 passed, 0 failed | [Isolated-EditMode-Final.xml](Isolated-EditMode-Final.xml) |
| Свежие Unity logs во время полного PlayMode | 0 warnings, 0 errors | [Isolated-PlayMode-Console.json](Isolated-PlayMode-Console.json) |
| Нативная проверка контента | 42 prefabs, 94 configurations, 2 scenes; без missing script/broken serialized reference | [Isolated-Authoring.json](Isolated-Authoring.json) |
| Authoring текущей механики | 3 неподвижных kinematic presence sensors, 14 явных outline targets, return/camera/button references, shader supported | [Isolated-Authoring.json](Isolated-Authoring.json) |
| Runtime/тестовые исходники основной и проверочной копии | При проверке 319 code/assembly/shader файлов совпали; временный Console observer был только в проверочной копии | [Source-Stage-Code.json](Source-Stage-Code.json) |
| Нативные данные в основном проекте | Store, screen/customer prefab, return settings, VHS material и project settings совпадают с проверенной копией; GUID сохранены | [Native-Integration.json](Native-Integration.json) |
| GUID после изменений | 5305 исходных GUID сохранены, неожиданных потерь и дубликатов нет | [AssetMoves.json](../AssetMoves.json) |

Покрытие нового поведения:

- Ctrl снижает капсулу и глаз, удерживаемый crouch не колеблет позу; отпускание возвращает высоту. Проверка работает с выключенными декоративными camera effects.
- Обычный и экипированный предмет бросается из CharCam по yaw/pitch; временные collision ignores снимаются после выхода из bounds игрока. Прежние world-layer регрессии сканера/пива входят в полный прогон.
- F-цель выделяется при физическом предмете в руках; полный scanner pickup выделяется. Прежние F/E и consumed bottle проверки сохранены.
- Несколько клиентов и collider удерживают дверь открытой. Два датчика одного Door не снимают чужое владение. Реальный NavMesh-only Customer проходит неподвижный sensor с Rigidbody; закрытие не колеблется при уничтожении/уходе.
- Создание клиента не занимает очередь. Прибывший раньше проходит перед ранее созданным; application-проверка перемешивает равное arrival frame.
- Физическая shipment-коробка с двумя collider обслуживает одного клиента. Повторный/stale ID не обслуживает следующего.
- Обе ветви возврата — FittingRoom/Home — проходят выдачу, выбор существующего post-service занятия, delay, pause/resume без дрейфа NavMesh, второй заход, бросок, повторный scan телефона, настоящие raycast кнопок Return/Back и уход. Возврат не даёт повторной награды. Stop очищает NPC и отделённую return коробку.
- Resize root оставляет группы внутри фона, TMP auto sizing включён, камера вмещает экран; cursor offset сглажен и возвращается при выходе. VHS поддерживается и не принимает raycast.
- Disable/destroy прицела снимает его tween; enable перечитывает цель. Удаление indicator target и выключение IndicatorService освобождают только собственные запуски.

## Визуальная проверка

[Standing](Standing.png), [Crouching](Crouching.png), [возврат из дома](Return-Home.png), [возврат из примерочной](Return-FittingRoom.png) — просмотрены снимки из реального URP camera stack 1280×720. Сниженная точка глаза стабильна; терминал целиком в кадре, текст/кнопки читаемы, VHS покрывает экран.

В batch mode Game view не рисуется непрерывно. Перед PNG выполнены шесть render request с кадрами между ними, чтобы обновить motion history. Capture не включает Screen Space Overlay HUD; это проверка позы/мира/world UI, а не всех экранных меню.

## До исправления и промежуточные результаты

- Before-Movement/Before-ScannerOutline/Before-Customer/Before-Visits воспроизводят исходные дефекты движения, выбора цели, queue admission и scoped contract. After-Movement/After-Visits показывают локальный переход к рабочему контракту.
- Returns-First и Isolated-Returns-First/Second выявили shader reserved token, недоступный Back, NavMesh avoidance на паузе и очистку detached parcel. Они исправлены до итогового прогона.
- Isolated-PlayMode-Full-First: 40/44 passed; три ошибки simulated input при потере фокуса и слишком ранняя проверка конца door tween. Isolated-PlayMode-Full-Second: ошибка проверочного fixture, уничтожавшего InputSettings при восстановлении. Исправлено восстановление значений и изоляция virtual devices. Full-Third: 44/44 passed. Эти результаты не выдаются за новые дефекты игрового поведения.
- [Before-Crosshair.xml](Before-Crosshair.xml) воспроизводит orphan tween при disable; [Before-Crosshair-Console.json](Before-Crosshair-Console.json) содержит три реальные DOTween warnings при выгрузке сцены.
- [Before-Indicator.xml](Before-Indicator.xml) воспроизводит предупреждение при удалении target и утечку индикатора при disable сервиса; [Before-Indicator-Console.json](Before-Indicator-Console.json) — оставшиеся два warnings. Обе lifetime проблемы исправлены и входят в итоговые 47 тестов.

## Окружение и сохранность

Основной открытый Editor перестал исполнять main-thread команды во время промежуточного Test Runner прогона; `editor_status`/eval/cancel возвращали timeout, хотя heartbeat оставался ready. Причина остановки не подтверждена. Пользователю задан вопрос о состоянии окна. Принудительное закрытие с потерей несохранённой сцены не выполнялось.

Итоговые engine-проверки выполнены отдельным нативным Editor через CLI на изолированной копии. Runtime-исходники, шейдеры и ссылки взяты из основного проекта; authoring выполнен AssetDatabase/PrefabUtility/EditorSceneManager. Перед переносом последних нативных файлов проверены SHA256 неизменности исходника и равенство GUID. Store совпала побайтно; последняя правка screen prefab включает Back Button внутри focus-controlled группы. Вернулся исходный `runInBackground=false`. Разница dynamic glyph cache TMP не перенесена: source font, population mode и параметры атласа одинаковы.

До изменений сохранены Store-saved/Store-working и Code-And-Content-Before.zip в Backups/GameplayReturns-2026-10-02. Последние версии prefab/settings и дополнительно исправленных CrosshairUI/IndicatorService сохранены в Before-Final-Native. После восстановления Editor загрузи Store с диска; не заменяй проверенную сцену старым кэшем открытого окна.

После проверки и сверки хешей временная ValidationProject с её Library удалена. Отчёты, снимки, манифесты и копии до изменений сохранены; оригинальная Library не изменялась при очистке.

Ограничения: нет полного ручного прохождения всех сочетаний NPC/предметов. ValidateProject не закрывает все persistent UnityEvent и coverage validators; 7 старых callback из AR05 остаются отдельным аудитом. Эти тесты не закрывают global physics pause, slow motion и весь lifetime EncounterInstance. Открытые границы и оценки C/N: [GameplayReturnsUpdate.md](../../GameplayReturnsUpdate.md).
