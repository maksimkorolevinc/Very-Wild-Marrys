# Организация Unity-проекта

Дата исследования: 30 сентября 2026. Проект использует Unity `6000.6.0f1` согласно `ProjectSettings/ProjectVersion.txt`. Ниже отдельно приведены правила движка, рекомендации Unity и выбранная для Very Wild Berries структура. Это записка по источникам, а не замена описания реализованной архитектуры.

## Что подтверждают первичные источники

Unity не объявляет одну иерархию папок обязательной или лучшей для каждого проекта. Компания рекомендует согласованные имена, документирование структуры, отделение собственных ассетов от сторонних и отдельное место для экспериментов. Собственные файлы можно собрать под одним корнем внутри `Assets`. Не стоит создавать пустые папки про запас. [Unity: Best practices for organizing your project](https://unity.com/how-to/organizing-your-project).

В официальном материале разработчика Unity о больших проектах предлагается группировать ассеты по назначению. Уникальные ресурсы персонажа или окружения находятся вместе; ресурсы, которые используют несколько объектов, выделяются в общую группу. Одна сортировка по типу файла скрывает связь между моделью, материалами и звуками. Этот материал обсуждает в том числе загрузку и упаковку контента; его вывод не требует внедрения Addressables в эту игру. [Unity: Why folder structures matter](https://unity.com/blog/engine-platform/why-folder-structures-matter).

Официальная структура пользовательского пакета разделяет `Runtime`, `Editor` и `Tests`. Название `Runtime` само по себе не меняет импорт или компиляцию: нужны настройки сборок. Мы используем эту понятную конвенцию для игровых модулей под `Assets/Game`, без создания UPM-пакета на каждую функцию. [Unity Manual: Package layout](https://docs.unity3d.com/6000.0/Documentation/Manual/cus-layout.html).

`asmdef` включает скрипты своего каталога и вложенных каталогов, если вложенный каталог не имеет собственного `asmdef` или `asmref`. Под родительским `asmdef` название папки `Editor` само по себе уже не отправляет скрипты в стандартную editor-сборку: ей нужен отдельный Editor-only `asmdef` или ссылка на такую сборку. [Unity Manual: Introduction to assemblies](https://docs.unity3d.com/6000.0/Documentation/Manual/assembly-definitions-intro.html).

Сборки с `asmdef` не могут ссылаться на `Assembly-CSharp`; циклические ссылки запрещены. Ссылки по GUID позволяют переименовывать файл `asmdef` без ручного исправления ссылок на него. Параметр `No Engine References` отключает ссылки на UnityEngine и UnityEditor. [Unity Manual: Referencing assemblies](https://docs.unity3d.com/6000.0/Documentation/Manual/assembly-definitions-referencing.html), [Assembly Definition Inspector](https://docs.unity3d.com/6000.0/Documentation/Manual/class-AssemblyDefinitionImporter.html).

Unity сохраняет GUID и настройки импорта в `.meta`. Файл и его `.meta` должны перемещаться вместе; потеря метаданных приводит к новым GUID и разрыву ссылок. Это касается также скриптов и папок. [Unity Manual: Asset metadata](https://docs.unity3d.com/6000.0/Documentation/Manual/AssetMetadata.html).

`AssetDatabase.MoveAsset` перемещает ассет или папку по путям относительно проекта. Пустая возвращаемая строка означает успех, непустая содержит ошибку. Это подходящий API для автоматической миграции структуры внутри Editor. [Unity Scripting API: AssetDatabase.MoveAsset](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AssetDatabase.MoveAsset.html).

Некоторые названия папок имеют специальное значение для Unity, в частности `Editor`, `Resources`, `Plugins` и `StreamingAssets`. Их нельзя назначать произвольным категориям контента только ради внешнего порядка. [Unity Manual: Reserved folder names](https://docs.unity3d.com/6000.0/Documentation/Manual/SpecialFolders.html).

Тесты должны иметь собственные тестовые сборки с явными ссылками на проверяемый runtime-код. Официальная схема пакетов выделяет тесты Editor и Runtime. [Unity Manual: Add tests to a package](https://docs.unity3d.com/6000.0/Documentation/Manual/cus-tests.html).

## Решение для Very Wild Berries

Выбранный принцип: искать файлы сначала по игровой функции, затем по их назначению. Это решение для данной игры, основанное на источниках выше; оно не является требованием Unity. Общее место для собственных ассетов — `Assets/Game`. Импортированные пакеты сохраняют свою внутреннюю структуру и располагаются в `Assets/ThirdParty`, если поставщик позволяет перенос. Пакеты UPM остаются в `Packages`.

Компактная целевая структура:

```text
Assets/
  Game/
    Core/Runtime/                # Общие контракты и модели без UnityEngine
    Composition/Runtime/         # DI и связи между игровыми модулями
    Player/Runtime/              # Движение, ввод, камера, состояние игрока
    Player/Content/              # Prefab игрока и его конфигурация
    Items/Runtime/               # Слоты, действия, стратегии, pickup и представления
    Items/Content/
      Scanner/                  # Definition, world/equipped prefab, уникальный контент
      Shotgun/
      Broom/
      Cigarette/
      Beer/
    Actors/Runtime/              # NPC, activities, навигация, спавн и резервации
    Actors/Content/
      Customer/
      Pig/
      Thief/
    Orders/Runtime/              # Жизненный цикл заказов и обслуживание
    Orders/Content/
    Delivery/Runtime/
    Delivery/Content/
    Dialogue/Runtime/
    Dialogue/Content/
    Encounters/Runtime/
    Encounters/Content/
    Surveillance/Runtime/
    Surveillance/Content/
    GameFlow/Runtime/            # Сессия, запуск, пауза, остановка
    Economy/Runtime/
    Progression/Runtime/
    UI/Runtime/
    UI/Content/
    World/Runtime/               # Двери, зоны, держимые объекты окружения
    World/Content/
    Audio/Runtime/
    Audio/Content/
    Rendering/                  # Общие shaders, renderer features, профили
    Shared/                     # Только ресурсы с несколькими потребителями
    Scenes/
      Game/                     # Игровые сцены, включаемые в build
      Sandbox/                  # Сцены для проверок и экспериментов
    Editor/                     # Проектные инструменты; Editor-only asmdef
    Tests/
      EditMode/                 # Модели, конфиги, prefab/scene wiring
      PlayMode/                 # Действия, жизненный цикл, физика, игровая сцена
  ThirdParty/                   # Пакеты и арт от внешних поставщиков
  Plugins/                      # Сохраняемые здесь по требованиям конкретного plugin
Packages/
ProjectSettings/
Docs/
AGENTS.md
```

Создавать только каталоги, в которые реально перемещаются файлы. В небольшой функции достаточно `Runtime` и `Content`. Вложенные `Models`, `Materials`, `Audio`, `Prefabs` добавляются внутри конкретного контента, когда это упрощает поиск. Тесты этой игры собираются централизованно в `Game/Tests`; Editor-инструменты — в `Game/Editor`. Не поддерживать параллельно второй каталог с теми же функциями.

Камера относится к игроку, а не к отдельной безымянной папке `Infrastructure`. Реестр заказов находится в Orders, награды — в Economy; координация между ними — в Composition. Presentation-код хранится рядом со своей функцией и получает факты через узкие контракты. Общие визуальные исполнители, например visibility tween или scan feedback, можно разместить в `UI/Runtime` или `Rendering` по их фактическим потребителям.

## Правила имен и зависимостей

- Использовать понятные английские имена и `PascalCase`: `ItemDefinition`, `TimedRecoveryAction`, `ItemPickup`, `ScanFeedbackView`. Имя C# файла совпадает с основным типом.
- Использовать термины игры: `Items`, `Actors`, `Orders`, `Delivery`, `Dialogue`, `Surveillance`. Не создавать новые универсальные склады `Misc`, `Utils`, `Stuff`, `Managers`, `Infrastructure/Other`.
- Имена новых папок и ассетов писать без пробелов. Текущий корень проекта с пробелами не требует переименования: передавать его CLI как корректно заключенный в кавычки путь.
- В названиях prefab, конфигов и views отражать роль: `ScannerWorld`, `ScannerEquipped`, `ScannerDefinition`, `ScannerView`. Не менять имена сторонних ассетов ради этой конвенции.
- Границы сборок определять по ответственности и направлению зависимостей. Не создавать `asmdef` на каждый класс или каталог контента. Сохранять полезные существующие границы и устранять зависимость игровых модулей от Composition.
- `Core` и существующие контракты Interaction остаются без UnityEngine. `MonoBehaviour`, `ScriptableObject`, DOTween, URP и ввод находятся в соответствующем runtime-модуле с Unity-ссылками.
- Каждая Editor/test сборка явно ссылается на проверяемые runtime-сборки; runtime не ссылается на Editor/test код. Выбранная организация не должна оставлять необходимые runtime-типы в `Assembly-CSharp` недоступными модульным сборкам.
- Не дублировать ассет в новую папку, чтобы удовлетворить структуре. Один источник общего материала, звука или настройки остается общим и используется по ссылкам.

Эти пункты — наши соглашения для проекта. Требования компилятора и поведения метаданных описаны в разделе источников выше.

## Порядок миграции

1. Зафиксировать восстанавливаемую исходную копию исходников, `Assets` вместе с `.meta`, `Packages` и `ProjectSettings`. Составить таблицу `старый путь → новый путь → GUID` для переносимых ассетов.
2. Найти все ссылки на пути: `Resources.Load`, `AssetDatabase.LoadAssetAtPath`, build scenes, редакторские проверки, настройки импортов и возможные настройки сторонних plugins. Само сохранение GUID не исправляет строковый путь, который читает код.
3. Выполнить перенос через Unity Editor API `AssetDatabase.MoveAsset`, проверяя возвращаемую ошибку каждого переноса. Не удалить и создать заново script/asset, если достаточно переноса. Это сохраняет реальные Unity-ссылки без runtime legacy-адаптеров.
4. Если меняются имя класса, namespace, assembly или serialized fields, отдельно мигрировать фактическую сериализацию сцен, prefab и ScriptableObject. Сохраненный GUID не заменяет эту проверку. Перенос папок и массовое переименование типов лучше выполнять разными шагами.
5. Обновить ссылки на пути и EditorBuildSettings. Проверить соответствие GUID до и после, отсутствие дубликатов GUID, Missing Script, неразрешенных ссылок, ошибок импорта и циклов сборок.
6. Загрузить игровую сцену через Unity, сохранить обновленные prefab/scenes, запустить EditMode и PlayMode тесты. Проверить реальные действия и console после старта, паузы/возобновления и завершения сессии.
7. Удалить оставшиеся пустые старые папки средствами AssetDatabase после проверки ссылок. Отдельно заменить устаревшие архитектурные инструкции актуальным индексом в `AGENTS.md` и краткими документами в `Docs`.

Это последовательность миграции для данного проекта, а не описание уже выполненных переносов.

## Unity CLI и проверка

Официальный Editor CLI поддерживает `-projectPath`, `-batchmode`, `-executeMethod` для статического Editor-метода и `-logFile` для полного журнала. Вторая batchmode-копия не может открыть тот же проект, который уже открыт в Editor. При запуске тестов `-quit` может завершить Editor до их окончания; завершение тестов подтверждается результатом runner, а не одним фактом запуска процесса. [Unity Manual: Editor command line arguments](https://docs.unity3d.com/6000.0/Documentation/Manual/EditorCommandLineArguments.html).

Для этого проекта проверять отдельно: успешную компиляцию; целостность сериализованных ссылок; результаты EditMode/PlayMode; игровой smoke-run; полный журнал Unity. Раскладка папок и отсутствие ошибок C# сами по себе не доказывают, что сцена работает. Состояние визуальных эффектов требует PlayMode с графикой, а поведение picking/drop и impact — проверки физики.

Источники Manual приведены для Unity 6.0: они использованы для общих механизмов сборок, метаданных и CLI. Проект остается на установленной версии `6000.6.0f1`; исследование не предлагает менять версию движка или пакетов.
