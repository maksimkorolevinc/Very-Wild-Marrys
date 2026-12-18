# Игровые исправления — 1 октября 2026

Проверки выполнены официальным Unity CLI в Unity 6000.6.0f1. Store загружалась с диска; runtime-код, префабы и сцена изменены напрямую.

| Проверка | Результат | Артефакт |
|---|---|---|
| EditMode | 20/20 passed | [After-EditMode.json](After-EditMode.json) |
| PlayMode | 28/28 passed | [After-PlayMode.json](After-PlayMode.json) |
| Мировые слои и отдельные F/E view | 3/3 passed | [Authoring.json](Authoring.json), [проверка](../../../Tools/Unity/VerifyGameplayAuthoring.ps1) |
| Сериализация игрового контента | 42 prefab, 90 конфигов, 2 сцены; problems=[] | [Assets.json](Assets.json) |
| Вход по F через raycast игрока | Focus открыт; руки/движение блокированы | [Computer-F.json](Computer-F.json) |
| После перехода камеры | Order Computer Camera; курсор свободен; кнопка доступна UI-raycast; DepthOfField=Off | [Computer-Focused.json](Computer-Focused.json) |
| Кнопка «Назад» | Focus закрыт; управление восстановлено | [Computer-Back.json](Computer-Back.json) |
| После обратного перехода | CharCam; курсор захвачен; DepthOfField=Bokeh | [Computer-Restored.json](Computer-Restored.json) |
| Свежая Console | 0 errors, 0 warnings после cursor 993 до 1010; dropped=false | [Errors](Console-Errors.json), [Warnings](Console-Warnings.json) |
| Конечное состояние Editor | Store, dirty=false, playing=false; runInBackground=false; камера компьютера выключена | [Scene-Final.json](Scene-Final.json) |
| Документы | 152 локальных ссылок разрешаются | [Documentation.json](Documentation.json) |

PlayMode покрывает допивание и отмену пива, физический подбор пустой бутылки и восстановление её слоя, выброс сканера, F/E через raycast, сохранение галочек после сброса сессии, блокировку рук при фокусе с продолжающимся независимым эффектом, первый Esc без паузы, второй Esc с паузой, pause/disable cleanup и удержание физического объекта рядом с игроком при переходе камеры. Прежние проверки предметов, паузы, звука, дверей, исчезновения цели и NPC также проходят.

Дверной тест отдельно сравнивает OutBack с ожидаемым углом 98,94°: прежний quaternion tween ограничивал результат 90°. Результаты до исправлений находятся в [Before-EditMode.json](Before-EditMode.json) и [Before-PlayMode.json](Before-PlayMode.json). [PhysicalCarry-Before.json](PhysicalCarry-Before.json) воспроизводит перенос предмета на 4,43 м; [PhysicalCarry-AfterAnchor.json](PhysicalCarry-AfterAnchor.json) — промежуточный прогон с неправильной мировой системой отсчёта; [FrameProbe](PhysicalCarry-FrameProbe.json) показывает смещение игрока 0,11 м и предмета относительно игрока 0,0000 м. Окончательный тест использует позицию относительно игрока с прежним допуском.

Игровой probe использует KeyboardState Input System для F, настоящий PlayerLookDetector и EventSystem.RaycastAll для кнопки. Клик передан через ExecuteEvents.pointerClickHandler. Это проверка действующего пути ввода/UI, а не полный ручной проход с физической клавиатурой и мышью. Номер 0427 задан только в DeskDisplayService для снимка и очищен перед выходом; реальные заказы probe не изменяет.

Локальный профиль резкости добавлен после полного прогона 48 тестов. После сохранения профиля и повторной загрузки Store выполнены новый F → камера → кнопка → возврат, проверка эффектов и сериализации. Runtime-код после полного прогона не изменялся. [Финальный Game view](OrderComputer.png), [до настройки резкости](OrderComputer-BeforeFocus.png).

Один повторный прогон не создал результат из-за зависания обработки CLI при входе в Play Mode. После сохранения сцены Editor закрыт штатно через Unity CLI и открыт снова; этот незавершённый прогон не считается успешным. Временные настройки фона восстановлены, PNG вынесен из Assets, Editor оставлен в Edit Mode. Исходная сохранённая сцена и копия с исходными несохранёнными правками находятся в Backups/GameplayBugs-2026-10-01.

Одноразовые authoring scripts перенесены в Backups/GameplayBugs-2026-10-01/Authoring. В Tools/Unity остаются действующие проверки; не запускай исторические миграции на уже исправленной сцене.

Проверка Assets не проверяет сигнатуры всех persistent UnityEvent. Семь старых callbacks из AR05 и остальные открытые пункты [основного аудита](../../ArchitectureReview.md) не закрыты этим проходом. Сохранение дебаг-предпочтений проверено после сброса/нового старта сессии; отдельный тест перезапуска Editor с нажатыми пользователем галочками не выполнялся. Изменённый сервис вызывает PlayerPrefs.Save при переключении и читает настройки заново при запуске сессии. Тесты сохраняют и восстанавливают исходные семь PlayerPrefs-ключей.

Правила расширения и дополнительный кандидат дебаг-каталога: [GameplayInteractionUpdate.md](../../GameplayInteractionUpdate.md).


