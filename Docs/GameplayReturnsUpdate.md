# Движение, двери, очередь и возвраты — 2 октября 2026

Действующие контракты этого прохода дополняют [Architecture.md](Architecture.md) и [AddingContent.md](AddingContent.md). До и после изменения механики ресканируй владельцев, точки расширения и lifecycle. Фактические результаты проверок: [Verification/GameplayReturns](Verification/GameplayReturns/).

## Причины и владельцы исправлений

| Симптом | Причина | Решение |
|---|---|---|
| Ctrl дёргает камеру | PlayerMotor менял camera rig, которое MoveCamera затем восстанавливал | Motor меняет капсулу и передаёт posture offset; FPCameraFeel единолично собирает положение глаза |
| Предмет летит в одну сторону | Экипировка использовала мировую точку игрока вместо направления взгляда | CharCam задаёт направление. Бросок начинается в текущей позиции удерживаемого предмета, а WorldThrowMotion применяет скорость и временно выключает коллизии с игроком |
| F есть, outline отсутствует | Outline не учитывал IEquipmentPickup и скрывался при физическом удержании; модель двери находится вне ручки | Один снимок PlayerLookDetector для F/E/scan; HoverHighlightTarget явно выбирает renderer модели |
| Дверь многократно переключается | Presence collider был внутри движущейся створки; уход первого collider закрывал дверь остальных | Неподвижный CustomerDoor учитывает всех; Door агрегирует запросы датчиков, задержка закрытия гасит дребезг границы |
| Ранее созданный клиент задерживает очередь | Место занималось при создании NPC | CustomerVisit сообщает прибытие; DeskArrivalTick фиксирует порядок в LateTick, случайно перемешивая равенство в пределах кадра |
| Повторное принятие коробки/команды | Remove после Execute; команда адресовала Current без identity посещения | WorldOrderBox.TryClaimDelivery и обязательный CustomerSessionId: повтор не обслуживает следующего |
| Предупреждения DOTween после смены сцены | Прицел оставлял size tween; индикатор терял Sequence и очищал цель только при completion | CrosshairUI отменяет свой handle; IndicatorService хранит каждый запуск, снимает его при kill/disable/destroy и не затрагивает чужие индикаторы |

| Объект | Ответственность | Что находится снаружи |
|---|---|---|
| OrderCustomerBrain | Маршрут и переходы FSM | Шейдер, tween, instantiate коробки, деньги, хранение очереди |
| CustomerVisit / CustomerVisitFactory | Один заход: назначение, admission, scan, терпение, подписка на завершение и cleanup | Unity input, мировые координаты, Animator, награды |
| DeskService | Порядок прибывших и однократное завершение конкретного посещения | Маршрут NPC и выбор примерочной/дома |
| ServeOrderUseCase / ProcessReturnUseCase | Фактические правила выдачи и возврата | Переключение камеры и Destroy GameObject |
| CustomerReturnJourney | Одно решение о возврате и остаток задержки экземпляра | Runtime-таймер в ScriptableObject и глобальный Time.time deadline |
| CustomerReturnParcelView | Узкий IReturnParcelSpawner, бросок и очистка собственной коробки | Поиск заказа/игрока глобальным Find и экономические последствия |
| ActorPresenceView | Скрыть/восстановить renderer, collider и canvas ушедшего домой NPC | Отключение brain, которое отменило бы задержку |
| SpawnedActorGroup | Владение созданными NPC, общая pause capabilities и очистка захода | Пространственный выбор spawn/exit, правила обслуживания и награды |
| DeskDisplayService / DeskOrderView | Scoped read model и связь с терминалом/зоной | Обслуживание нового Current по старому callback |
| OrderComputerView | Номер, статус, инструкция, intent кнопки с ID, owned reveal | Очередь, деньги, расчёт камеры и sweep |
| TerminalScreenEffect / WorldInterfaceCameraView | Декоративный sweep / кадрирование и малый поворот за курсором | Новые controllers на игроке и отдельные ветки ввода интерфейсов |
| CrosshairUI / IndicatorService | Размер прицела / собственные запуски мировых индикаторов и их cleanup | Глобальный DOKill по Transform и очистка только успешного completion |

CustomerSessionId — посещение, ActorRuntimeId — конкретный NPC, OrderId — заказ. Старое посещение не скрывает данные нового. Покупатель может иметь два посещения, но только один исход выдачи.

Post-commit уведомления DeskService, DeskDisplayService и DomainEventBus используют CommittedObservers: snapshot subscriber, исключение отдельного listener логируется, остальные продолжаются. Это не политика validation/Activate: исключение старта не становится успешным стартом. Прочие event channels сохраняют открытые замечания аудита.

## Согласованные правила возврата

1. Только обычный покупатель, получивший правильный заказ. Существующий выбор занятия после выдачи сохранён: шанс примерочной не заменён выбором 50/50.
2. После примерочной шанс возврата 50%, задержка 10–20 с; после дома — 50%, 30–60 с. Это раздельные настройки CustomerReturns.asset.
3. Задержка начинается после примерки или достижения выхода. Дома NPC скрыт; возвращается с тем же runtime ID. Из примерочной он возвращается из текущего места. Заказ сохраняет получателя.
4. Новое посещение занимает очередь по прибытии. Дошедший первый клиент произносит ReturnRequested cue, бросает ReturnedItem коробку к игроку и показывает телефон.
5. Повторный scan телефона публикует read model Return. До scan оформление недоступно. F открывает терминал; кнопка посылает ID этого посещения.
6. ProcessReturnUseCase проверяет ID, тип, scan и получателя завершённого заказа. Заказ становится Returned один раз, коробка исчезает, посетитель уходит. Деньги и репутация не меняются; повторный ActorOutcome не публикуется.

Отказ возвращающемуся покупателю — отдельное решение с −5 репутации. Он закрывает посещение и убирает коробку, сохраняя Completed заказа. Кнопка, scoped принятие и остальные правила находятся в [CustomerService.md](CustomerService.md).
7. ReturnedItem не является поставкой: не регистрируется сканером, не принимается зоной выдачи, не даёт штраф потери, не является целью свиньи/вора. Пока дальнейшее применение не согласовано, не добавляй складскую или экономическую функцию.
8. Pause замораживает brain, NavMesh и задержку; Resume продолжает. Stop отменяет посещения/занятия и удаляет созданных спавнером NPC и коробки, включая отделённые от runtime parent.

Ожидание оформления пока оставлено 20–40 с: клиент уходит после истечения, коробка удаляется без штрафа возврата. CustomerReturns.asset позволяет выключить ограничение или изменить диапазон. Это временное решение для необязательного вопроса о терпении; остальные правила подтверждены пользователем.

## Authoring и представление

- Customer.prefab содержит returnSettings, ReturnRequested cue/trigger, CustomerReturnParcelView и ActorPresenceView. World prefab коробки общий; Purpose принадлежит экземпляру.
- Presence датчики находятся вне hinge и ссылаются на общий Door. Их Rigidbody — kinematic без gravity, чтобы trigger взаимодействовал и с NavMesh-only NPC. Уход collider/посетителя не освобождает чужую занятость. Disable снимает только собственный запрос без нового tween/SFX.
- F использует IInteractionTarget либо доступный IEquipmentPickup. E использует IHoldable при свободных физических руках. HoverHighlightTarget задаёт renderer при несовпадении узлов модели и capability.
- Капсула принадлежит PlayerMotor, локальная позиция CharCam — FPCameraFeel. Posture работает и с отключёнными декоративными camera effects; второй писатель camera.position запрещён.
- Mount экипировки и физический anchor принадлежат CharCam. При отпускании E текущая позиция физического предмета или `Release Point` экипировки задаёт только глубину. Точка броска лежит на луче прицела из `PlayerLookDetector` и находится на той же глубине относительно игровой камеры. `WorldThrowMotion` учитывает габарит коллайдеров и приближает точку вдоль луча при препятствии. Если вдоль луча сразу нет места, используется позиция в руках. При автоматическом сбросе экипировки сохраняется старт у видимой модели.
- В Store отпускание E в первые 0,07 с выпускает предмет по центру прицела с нулевой начальной скоростью. Затем скорость растёт и достигает 14 м/с при удержании 0,45 с. `WorldThrowMotion` сохраняет ранее настроенные ignore pairs и снимает только свои после выхода предмета из bounds бросившего.
- Сохраняй пользовательские размеры и положение OrderComputerScreen/Screen Background. В Screen Content собраны header, status, card, instructions, footer, actions. Долевые anchors растягивают секции, TMP auto sizing меняет текст.
- `Screen Glow` — первый дочерний слой `Screen Background`. Его `RawImage` растягивается вместе с экраном. `uvRect` совпадает с `anchorMin` и `anchorMax`, поэтому диапазон UV 0–1 всегда совпадает с границами экрана. Радиус ореола в материале `TerminalGlow` помещается в отступы слоя. У слоя выключен `Raycast Target`, глубина геометрии учитывается шейдером.
- `VHS Overlay` — последний неинтерактивный слой фона, покрывающий весь экран. Материал задаёт цвет и силу VHS. `TerminalScreenEffect` владеет sweep и рассчитывает положение от текущего размера card.
- WorldInterfaceCameraView рассчитывает расстояние по world corners, FOV и aspect; добавляет малый сглаженный поворот от UI.Point. FramingMargin/CursorDegrees/Response — параметры view. Cinemachine выполняет переход, PlayerFocusSession владеет фокусом.
- Camera view меняет Transform только в Play: постоянное ExecuteAlways-кадрирование делало сцену dirty и могло остановить Test Runner запросом сохранения. Back Button остаётся activeSelf; видимость всей Terminal Actions принадлежит WorldFocusView. При смене данных скрывается только Return Button.
- NavigationMotor.SetPaused сохраняет isStopped/updatePosition/updateRotation. isStopped останавливает путь, но сам по себе не исключает смещение из avoidance; поза отключена от симуляции до Resume и затем синхронизируется обратно. Не управляй этими флагами из brain.
- Прицел и индикатор освобождают принадлежащие им tween при отключении и уничтожении. IndicatorService дедуплицирует цель в пределах своего владельца; выключение одного сервиса сохраняет другой. Cleanup membership выполняется при kill, включая удаление цели и завершение, а не только OnComplete.

Долевые anchors соответствуют [Unity uGUI: Basic Layout](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/UIBasicLayout.html); RectTransform сам не масштабирует шрифт. Локальный camera view опирается на [Unity: CinemachineCamera](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineCamera.html). Это основания решений для нашего world UI.

У [DOTween SetLink](https://dotween.demigiant.com/documentation.php) привязка вложенного tween не действует внутри Sequence. Привязывай целый owned Sequence к индикатору; kill callback освобождает регистрацию. Ссылка на уничтожение дополняет явный cleanup владельца.

## Повторный рескан расширений

C — изменяемые существующие исходники; N — новые исходники. Контент учитывается отдельно. C > 1 остаётся кандидатом, даже при работающей текущей функции.

| Расширение | C | N | Вывод |
|---|---:|---:|---|
| Другие шанс/задержка возврата | 0 | 0 | CustomerReturns.asset |
| Другой текст/условие диалога | 0 | 0 | DialogueDefinition/Trigger/Cue |
| Примерочная с другим временем/позой | 0 | 0 | VisitSpotActivity prefab/animation |
| Новое занятие после выдачи с прежним маршрутом | 0 | 1 | ActivityDefinition + локальная ActorActivity |
| Ещё одна автоматическая дверь/датчик | 0 | 0 | Неподвижный presence, ссылки Door/hinge |
| Другой способ движения двери | 0 | 1 | DoorMotion + view prefab |
| F-объект с моделью на соседнем узле | 0 | 0 | HoverHighlightTarget |
| Другой world UI с тем же фокусом/кадрированием | 0 | 0–1 | WorldFocusView/Interaction, camera view, новый data view при необходимости |
| Размеры/цвет/сила VHS | 0 | 0 | RectTransform/TMP/material |
| Цвет/радиус/сила ореола экрана | 0 | 0 | TerminalGlow.mat |
| Новая механика предмета с тем же броском | 0 | 1 | Локальная ItemUseStrategy, общий WorldThrowMotion |
| Приоритетная очередь вместо порядка прибытия | 1 | 0–1 | Admission policy DeskService |
| Третий принципиально другой запрос к стойке | 4–6 | 1–3 | Request/payload, маршрут, display/view, Composition. **Остаётся AR16**; seam с первым реальным третьим запросом |
| Экономический возврат | 2–3 | 1 | Use case/экономическая политика и Composition. **Кандидат**; правила согласовать, не начислять из view/brain |
| Новая debug checkbox | 2 | 0 | Каталог+overlay: прежний открытый кандидат |
| Повторное использование видимого номера при ожидающем возврате | 4–6 | 1–2 | Нельзя адресовать старый возврат новому заказу: нужны согласованные identity/history, shipment allocation и display/commands. **Кандидат**, не включён в текущие правила |
| Лимит покупателей в магазине отдельно от ожидающих дома | 2–3 | 0–1 | Разделить participation Encounter и lifetime NPC/возврата; нельзя преждевременно MarkResolved и потерять Stop ownership. **Кандидат** |

CustomerVisit и отдельные views сокращают OrderCustomerBrain до 233 строк; его сервисных зависимостей теперь шесть. CustomerVisit — 58 строк, DeskService — 93, OrderComputerView — 78, camera view — 41, return parcel view — 33, SpawnedActorGroup — 45. CrosshairUI после устранения двух одинаковых методов — 64 строки, без новых сервисных зависимостей. Это проверка границ, а не универсальный лимит строк. Универсальный редактор процессов и legacy adapters не добавлены. Новые связи обслуживают настоящее второе посещение и отдельное presentation/lifetime.

AR04 устраняется scoped-командой и claim коробки; AR18 — возвратом Walk при движении очереди; часть AR22 — проверкой принятого полного пути перед прибытием. В AR06 исправлены также прицел и индикатор; ShopItemCard/FPCameraFeel сохраняют отдельные замечания. AR01/AR02 улучшены для созданных NPC/маршрута, но не закрыты для всей физики, slow motion, absolute-time timers и всех EncounterInstance. Остальные пункты [основного аудита](ArchitectureReview.md) не закрываются тестами этого прохода.

Два ограничения повторного рескана:

- OrderShipmentService по умолчанию выдаёт уникальные номера 1–99. Repository сохраняет историю до session reset; при исчерпании диапазона новые поставки не создаются. Это существовавшая граница длительного захода, теперь важная для возвратов. Увеличить диапазон можно локально; повторное использование номера требует отдельного решения об identity/history. Не удаляй Completed только ради освобождения номера ожидающего возврата.
- CustomerVisit encounter настроен maxConcurrent=1 и завершается при ActorRoot.Resolved. Поэтому ожидание дома сохраняет encounter quota и tags. Вопрос об освобождении квоты после первого ухода задан пользователю; до ответа сохранено существующее правило общей истории NPC. Если правило меняется, отделяй участие во встрече от владения созданным NPC, сохраняя Stop/pause и возвращение того же runtime ID.

## Проверка следующего изменения

Обновление отображения NPC: после сдвига очереди brain проверяет достижение новой, а не прежней точки. ActorAnimationView владеет переключением movement/standing по скорости NavigationMotor, включая ожидание свободного прохода и возобновление движения. Клиентский диалог не запускает screen fade интро; подписка интро ограничена его собственным запуском. Рескан и воспроизводящие проверки: [Verification/CustomerPresentation](Verification/CustomerPresentation/).

Проверь multi-customer/multi-collider дверь, re-entry/disable датчика, раннее/позднее и одновременное прибытие, повтор выдачи, оба пути возврата, scan не первого посетителя, stale ID кнопки, pause задержки, Stop при очереди/доме/отделённой коробке. UI: resize root, raycast кнопок, читаемость, shader compile и камера. Для броска проверь центр экрана и глубину у экипировки и коробки, поворот и движение перед отпусканием E, препятствие возле прицела, восстановление world layers и ignore pairs.

Нужны свежая Console, сохранение и повторная загрузка сцены, актуальные доказательства. Внешний success CLI не подтверждает вложенный результат; Summary=0 не означает успешный тест.
