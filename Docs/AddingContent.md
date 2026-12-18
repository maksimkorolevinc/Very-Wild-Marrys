# Добавление контента

Начни с определения: меняется настройка существующего поведения или появляется новая механика. Вариант существующего поведения задается контентом; новая механика использует локальную стратегию и нужные ей конфиги. Проверь, предоставляет ли текущий контракт необходимые команды, принятие и lifetime: [оценки E01–E27](ArchitectureReview.md). Новая внешняя capability может потребовать Composition/assembly wiring; новый общий протокол — исправления нескольких существующих файлов. Player-root и input router не получают контроллер на каждый предмет.

## Предмет

1. Создай ItemDefinition в Items/Content/<Item>. Укажи Hands/None, расход, ресурс и нарушение.
2. Создай equipped prefab с EquippedItem, конкретной ItemUseStrategy и view. Заполни useStrategySource/viewSource. Назначь `Release Point` на видимой модели и совмести его с началом координат мирового префаба. Эта точка следует анимации и задаёт глубину броска по E или место автоматического сброса. Все состояние использования хранит экземпляр prefab.
3. Для подбора создай world prefab с EquipmentPickup, collider и нужной физикой, укажи тот же definition.
4. Если нужен быстрый запуск, добавь запись action reference + item в PlayerItemInput. Ссылка разрешается в input asset PlayerInputRouter; второй InputSystem_Actions не создается.
5. Если предмет расходуется из запаса мира, настрой ItemSupply. Для количества общего ресурса настрой ResourcePickup и ResourceDefinition.
6. Проверь замену Hands, совместную работу None, rejected, cancel, pause/resume и reset.

Предмет с внешним условием старта требует предварительной проверки до расхода и замены рук (AR03). Reload/SecondaryUse и cancel при блокировке ввода требуют общего командного пути (AR08); локальная стратегия не подписывается на InputAction. Новый speed modifier требует owner-вкладов (AR13); стратегия не запоминает и не восстанавливает общее поле maxSpeed.

Примеры: другой напиток — новые definition/prefab и параметры StressRecoveryStrategy; пачка на 3/6/12 — quantity/capacity; новая бита — MeleeUseStrategy + модель; усиление прыжка — JumpBoostStrategy. Тестовый jump-boost находится в Tests/Fixtures и не размещен в игровой сцене как готовый художественный контент.

Новой стратегии передавай только нужные capabilities. Общее состояние игры или контейнер не являются контекстом стратегии.

Для уборки назначь CleaningUseStrategy предмету и существующую стратегию в fallbackUse, если вне грязи нужен удар. Вариант грязи меняется prefab/SO; дополнительному NPC назначь ActorDirtTrail. Настройки, владение HUD и обязательные проверки находятся в [Cleaning.md](Cleaning.md).

## Наблюдаемое нарушение

Создай ConductDefinition, задай режим PerObservedSecond/OncePerObservation и штраф. Назначь его ItemDefinition. Публикация и снятие факта принадлежат EquippedItem; камеры и SurveillanceRules менять не нужно.

## Занятие NPC

Создай prefab с наследником ActorActivity либо настрой существующие VisitSpotActivity, RoamActivity, EatBoxActivity. Создай ActorActivityDefinition, укажи вес/OncePerActor и добавь в availableActivities NPC.

Новый тип места — ActorSpotCategory и группа category → points в ActorSceneLayout. VisitSpotActivity связывается с категорией. Для post-service клиента назначь activity/chance. Освобождай lease в Cancel, в том числе при потере цели. Таймер должен продвигаться только полученным simulation delta.

Для примерочной используй группу кабины из `Store_Wayfinding`. Помести точку посещения внутрь кабины под `FittingRoomCurtain` и добавь её в список `FittingRooms` у `ActorSceneLayout`. `CurtainMotion.hinge` лежит на неподвижном краю ткани. В Edit Mode ткань собрана. `closedWidthMultiplier` задаёт отношение закрытой ширины к собранной, `duration` и `ease` задают движение. Триггер следует за тканью и даёт наводку по F. Проверь достижимость точки на NavMesh и границы ткани в обеих позах. [DOTween DOScale](https://dotween.demigiant.com/documentation.php?api=DOScale) · [Unity Physics.Raycast](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.Raycast.html).

Занятие и новый этап FSM — разные расширения. Новый state можно разместить новым файлом и связать одной правкой brain; редактор универсальных процессов для этого не требуется. Begin=false, исключение после reservation и disable имеют отдельные проверки (AR07). Созданные спавнером ActorBrain/NavMesh получают pause от SpawnedActorGroup; это не общая остановка всей физики/absolute-time timers (AR01). Lease-cleanup на destroy не заменяет выбранную политику disable.

Новая анимация — ActorAnimationDefinition с именем Animator-state; ссылка назначается view/activity. Мозг не содержит имени клипа. Для движения activity вызывает ShowMoving, а отдельный сценарий — ActorAnimationView.PlayMovement: view сам выбирает анимацию по реальной скорости. Standing definition можно передать вторым аргументом; по умолчанию используется Idle binding. Порог движения меняется в Inspector view, без правок всех NPC states. Для жеста/ожидания вызывай обычный Play, чтобы завершить режим движения. Не добавляй в Animator самостоятельное переключение Walk/Idle поверх этого владельца.

При настройке Walk/Carry укажи позу на месте и, если нужен бег, быстрый клип с порогом в м/с в соответствующем binding. Для синхронизации темпа заполни Reference Move Speed скоростью при ×1 на масштабе игрового префаба. Для Carry настрой позу с грузом на месте и проверь кисти и предплечья на реальном предмете во всех фазах клипов, а также при подборе и остановке.

Для клиентов на другом риге создай свой prefab и ActorDefinition. ActorAppearanceRandomizer выбирает модель на скелете префаба. Добавь определение в ActorCatalog для ручного спавна и в Alternatives записи актёра в CustomerVisit для обычного появления. Для каждого места спавна игра выбирает одно из заданных определений с равной вероятностью. Условия, лимит и награды задаёт встреча.

Новый скин клиента создавай в Blender из копии `CHR_Template`. Дублируй объект вместе с данными меша, затем на копии меняй раскраску, одежду и аксессуары. В `ActorAppearanceRandomizer` добавляй готовый скин.

На новом скелете клиента настрой один ActorRagdoll для всех его скинов. Укажи Animator, капсулу, ActorLifetime и неактивную группу физики. Rigidbody размещай на одном уровне под группой с единичным масштабом. Кости модели и соответствующие тела перечисляй в одном порядке от таза к конечностям. Для каждого тела после таза настрой CharacterJoint с подключением к родительскому телу и отключи Auto Configure Connected Anchor. В префабе тела стоят в kinematic, а их коллайдеры выключены. Установи HP в OrderCustomerBrain и силу отбрасывания на HitscanUseStrategy оружия.

## Исход и диалог

Новый результат — ActorOutcomeDefinition и запись OutcomeReward в EncounterDefinition. Локальная механика передает asset в IActorResolutionService.ResolveOutcome. У одного NPC результат фиксируется один раз.

Новый момент диалога — GameplayCue. Назначь startedCue/completedCue activity и cue DialogueTriggerDefinition, затем добавь trigger участнику. Текст и условия хранятся в своих definitions. Потребитель общего Ended должен владеть ожидаемым диалогом и снимать подписку при завершении/отмене: новый клиентский текст не должен запускать интро, fade или другую чужую последовательность.

Для кнопки диалога назначь локальную DialogueActionSource участнику. Действие захватывает ID/владельца своего запуска; список и lifetime кнопок обслуживаются общим view. Отказ покупателю и новые результаты действий: [CustomerService.md](CustomerService.md), включая текущие границы CS01–CS04.

Ограбление подключено через `Encounters/Content/Robbery.asset`. Префабы и `Robbery.controller` хранятся в `Actors/Content/Robbery`, клипы в `Actors/Art/Characters/Animations/Robbery`. Урон, предел требования и шанс побега задаются на префабах. Имена одноразовых клипов совпадают с состояниями Animator. Порог скорости и темп циклов задаются в Blend Trees контроллера.

## Условия и мировые события

Для нового условия/эффекта используй data config и evaluator/handler с узкими зависимостями, зарегистрированными в Composition. Сейчас условия encounter/event/dialogue имеют три отдельных семейства; одинаковое новое правило создает повторения (AR10). StableId идентифицирует контент в registry, а не маршрутизирует действие по имени предмета. При копировании ассета проверь его уникальность в каталоге.

Мировой effect возвращает IGameEventEffectRun со своим finish/cancel/pause. Длительность задаётся GameEventDefinition, tags принадлежат реальному запуску. Используй [WorldEvents.md](WorldEvents.md) для handler, ExclusiveGroup, VFX, лавы и post-processing. Правила будущих blackout/жалоб и экономического возврата сначала согласуй с пользователем.

## Локализация

- Для новой реплики или отображаемого имени задай русский и английский в том же ScriptableObject. Оба поля `LocalizedText` заполняются в Inspector. `StableId`, теги и условия сохраняют собственную идентичность.
- Для статического текста добавь цель и переводы в `LocalizedLabels` своего экрана или префаба. Сохрани русское значение и в TMP, чтобы оно было видно при редактировании сцены. Подписи выбора языка показывают самоназвания «Русский» и «English».
- Для динамического текста оставь построение фразы у представления, которое уже знает её параметры. Используй `GameLocale.Text` или `GameLocale.Format` и обновляй открытое представление по `GameLocale.Changed`. Сохраняй текущую реплику, заказ и фазу анимации.
- Для навигационной печати добавь пару материалов в `LocalizedWorldSigns`. Для перевода изображения на `DecalProjector` укажи материалы в `LocalizedDecal` на его префабе. В обоих языках используй оригиналы фирменных вывесок, `EXIT`, `WC` и мем-декали в магазине.

## Представление

Для возвратов и очереди по прибытии используй [GameplayReturnsUpdate.md](GameplayReturnsUpdate.md): CustomerReturns.asset, отдельные cue/trigger, CustomerVisit и scoped команды. Новый возвратный вариант настраивается контентом; третий иной запрос остаётся кандидатом AR16. Не дублируй сервисный lifecycle в новом brain.

Для мирового интерфейса настрой WorldFocusView с Cinemachine camera, CanvasGroup и кнопкой выхода, добавь WorldFocusInteraction на collider/root. Новый экран не требует компонента на игроке или ветки в router. Данные отображай отдельным view. Контракты: [GameplayInteractionUpdate.md](GameplayInteractionUpdate.md).

Проверь читаемость текста через output camera с действующими post effects. Если нужен другой DepthOfField, используй профиль CinemachineVolumeSettings этой камеры. Physical Held Object Anchor принадлежит CharCam. Прицельный бросок использует луч игровой камеры во время доступного ввода, по правилам из [GameplayReturnsUpdate.md](GameplayReturnsUpdate.md).

Для физического остатка включи ItemDefinition.DropOnCompletion и назначь WorldPrefab. Для подбора пустого остатка включи EquipmentPickup.HoldWhenExhausted; ConsumedOnActivation запрещает повторную полную активацию. Мировая модель не содержит Hold. Сигарета без worldPrefab завершается без физического остатка.

Для подсказок используй VisibilityView и VisibilityAnimation. Новый способ появления реализуется локальным наследником VisibilityAnimation. Для сканирования используется общий ScanFeedbackView с параметрами. Меняя звук/модель/цвет/длительность, редактируй конфиг соответствующего view.

VisibilityView находится в Shared/Runtime/Visibility, получает CanvasGroup и animation asset. MenuFade/HudFade в UI/Content/Animations задают текущие переходы. Для меню используется unscaled time, чтобы его отображение работало на паузе; gameplay-эффекты следуют времени своей механики.

Для дверей Door хранит open/locked/autoclose, DoorView ссылается на DoorMotion. Ось, угол и длительность задаются в RotationDoorMotion. Другой способ движения реализуется одним наследником DoorMotion; правила Door и automatic trigger не меняются. Ручное взаимодействие блокируется во время перехода; явное SetOpen от automatic trigger может безопасно развернуть движение.

Навесной замок склада временно отключён по запросу пользователя от 28 ноября 2026 года. В Store группа `Stash_Door/Warehouse Access` неактивна, её NavMeshObstacle выключен, `GameLifetimeScope.warehousePadlock` не назначен, Door не заперта. Поэтому замок не виден, не принимает F и не защищает коробки от воров. Runtime-код, WarehousePadlock.prefab и модель сохранены для возвращения механики по отдельному запросу.

При возвращении замка активируй сохранённую группу, проверь связи Door/SkinnedMeshRenderer/NavMeshObstacle/protectedVolume и назначь экземпляр в GameLifetimeScope. Состоянием NavMeshObstacle управляет WarehousePadlock; исходное состояние — дверь не заперта, препятствие выключено. Первая blend shape модели задаёт открытую дужку. Проверь F на закрытой двери, повторное отпирание, выбор и потерю коробки вором и сброс при новом заходе.

Для дипломной версии от 4 декабря 2026 года сигареты и пиво временно заменены на чупа-чупсы (`Assets/Game/Items/Content/Lollipop/`, ресурс `Resources/Lollipops.asset`) и вафельный рожок мороженого (`Assets/Game/Items/Content/IceCream/`) с сохранением всей механики снятия стресса и наблюдения камер. Мороженое использует `BiteConsumableItemView` (`IItemTickView` + `IItemReleaseView`) с 4 стадиями откусывания (`SB_IceCreamCone_0_Full..3_Bite3`), мультяшными крошками (`ToonCrumbsVFX`, `SB_ToonCrumb.fbx`) и полностью исчезает после съедания (`dropOnCompletion = false`, `worldPrefab = null`). Исходные ассеты `Items/Content/Cigarette/*`, `Items/Content/Beer/*`, `Resources/Cigarettes.asset` сохранены без изменений; в [Store.unity](../Assets/Game/Scenes/Game/Store.unity) объекты `GAMEPLAY/Items/cigi` и `GAMEPLAY/Items/Beer Box` заменены на `LollipopPack` и `IceCreamSupply` (чтобы `GameLifetimeScope` не регистрировал два `ItemSupply`/`ResourcePickup` одновременно), а уличные `World/_Exterior/Props/Pivo Stack*` и `GAMEPLAY/Truck/ciga odna nahui (1)` деактивированы. Для возврата достаточно заменить `LollipopPack`/`IceCreamSupply` обратно на префабы `CigarettePack.prefab`/`BeerSupply.prefab`, включить деактивированный декор, переназначить `PlayerItemInput[0]` -> `Cigarette.asset`, `ResourceCountView.resource` -> `Cigarettes.asset`, иконку `Cig Image` -> `cigarette`, подписи `LR4 Phone Shop`/`LR4 Phone Purchase 3` и реплики в `TutorialDialogue.asset`.

Добавляя асинхронное отображение, фиксируй его владельца и cleanup: повторный запуск, disable, pause и destroy не должны воздействовать на чужой tween или переиспользованный audio source.

При замене компонента обновляй serialized UnityEvent в сценах и префабах на актуального владельца. Проверь сигнатуру и выполни пользовательский сценарий: прошлый валидатор не обнаружил 7 ссылок на удаленные методы. Критерии и оставшиеся пробелы — AR05/AR15 и [UnityWorkflow.md](UnityWorkflow.md).
