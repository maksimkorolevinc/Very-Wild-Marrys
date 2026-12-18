# Отображение клиентов — 2 октября 2026

Проверка выполнена через официальный Unity CLI в основном Editor, Unity 6000.6.0f1. Начальное состояние Store было сохранено, без unsaved changes. Копия исходников до изменения: `Backups/CustomerPresentation-2026-10-02/Before.zip`.

## Воспроизведение и причины

| Симптом | Воспроизведение до исправления | Причина и владелец |
|---|---|---|
| После клиентского диалога мир затухает и возвращается | Реальный Customer достигает стойки и запускает arrival cue; после Advance до конца alpha screen curtain становится 1 вместо 0 | GameSessionPresenter постоянно слушал Ended общего DialoguePresenter и считал завершение любого текста завершением интро |
| Остановленный покупатель продолжает идти на месте | Реальный NavMesh-покупатель сначала движется, затем NavigationMotor.Stop останавливает его до цели; Animator остаётся в Walk | Queue state выбирал Walk по недостигнутой цели, не по движению |
| Следующий покупатель показывает телефон на прежнем месте очереди | Два реальных Customer; первый обслужен через ServeOrderUseCase, второй не начинает подход к стойке | FSM проверяет переход до Update состояния; предикат достижения относился к прежнему индексу очереди |

До исправления получены соответствующие failed assertions: [Red-Status.json](Red-Status.json), [Red-Dialogue-Status.json](Red-Dialogue-Status.json). Дополнительная проверка повторного callback интро также падала: [Red-Intro-Status.json](Red-Intro-Status.json). Первый вариант теста интро требовал уточнения setup, потому что Store отключает tutorial и автоматически запускается; проверка отдельно включает tutorial и ожидает завершения стартового fade.

## Локальный рескан

NavigationMotor остаётся единственным владельцем NavMeshAgent; он предоставляет read-only MovementSpeed/IsPaused. ActorAnimationView получает намерение движения и сам выбирает moving/standing по фактической горизонтальной скорости. Пороги старта 0.1 и остановки 0.05 м/с разделены, чтобы избежать переключения туда-сюда при мелком avoidance. Обычный Play прекращает режим движения, поэтому phone/activity pose не перезаписывается Idle. Неизменная definition не перезапускает CrossFade. При pause view сохраняет текущую позу.

Walk и Carry используют общий режим движения; standing по умолчанию берётся из Idle binding. Для особой стойки с грузом или иной походки PlayMovement принимает обе definitions. ActorActivity.ShowMoving использует тот же путь. Queue state больше не повторяет выбор Walk/Idle; brain проверяет свежесть своей точки при переходе к показу телефона.

GameSessionPresenter слушает Ended только от запуска собственного интро до его completion/cancel. Подписка снимается до побочных эффектов, повторное завершение игнорируется. Disable/возврат в меню отменяют принадлежащее ему ожидание. Публичный StartLevel не начинает второй параллельный переход или интро внутри уже активной игры.

Единственная новая связь runtime-компонентов — ActorAnimationView → соседний NavigationMotor. Это чтение фактов движения, без нового DI-сервиса или поиска объектов сцены. У OrderCustomerBrain и GameSessionPresenter число внедрённых зависимостей осталось прежним. Новых runtime-файлов и MonoBehaviour нет. ActorAnimationView вырос с 24 до 80 строк; GameSessionPresenter — со 189 до 218. Brain вырос на одну строку; из queue state удалён повтор выбора позы. Разделение проверено по читателям/писателям Animator, NavMeshAgent и DialoguePresenter.Ended.

C — число существующих файлов с кодом для правки; N — новые файлы с кодом. Ассеты считаются отдельно.

| Расширение | Правки существующего кода C | Новые файлы N | Контент |
|---|---:|---:|---|
| Другая чувствительность движения NPC | 0 | 0 | Пороги в Inspector view |
| Другие клипы Walk/Idle существующего NPC | 0 | 0 | Definitions и bindings; Animator states |
| Новый вариант уже существующего занятия | 0 | 0 | Activity config/prefab и animations |
| Новое локальное занятие с иной moving/standing парой | 0 | 1 | Локальный ActorActivity, definition и prefab; PlayMovement |
| Новый клиентский диалог | 0 | 0 | Cue, trigger, text; GameSessionPresenter не меняется |

Порог C > 1 в этих локальных сценариях не превышен. Общие открытые AR01–AR22 не объявляются закрытыми. Этот проход не вводит универсальный animation graph или новый фреймворк диалогов. Движение очереди по перемещающейся платформе остаётся иным правилом: текущий refresh отслеживает смену индекса, а не движение layout внутри одного индекса.

## Проверка

Пять целевых PlayMode-проверок passed: ожидание/возобновление движения, два покупателя и сдвиг очереди, завершение клиентского диалога с сохранением PhoneKeep, completion интро только один раз, disable/cancel интро без запуска сессии. Результат: [Presentation-Status.json](Presentation-Status.json).

Снимки реальных префабов просмотрены: [ожидание прохода](Queue-Blocked.png), [движение](Queue-Moving.png), [ожидание в очереди](Queue-Waiting.png), [после диалога](After-Customer-Dialogue.png). Для читаемости pose capture временно выключает post-processing проверочной камеры и возвращает его в finally. Screen-space curtain проверяется непосредственно по CanvasGroup.alpha; эти world-render snapshots не заменяют проверку overlay UI.

Итог: **52 PlayMode + 31 EditMode passed**, 0 failed. [PlayMode-Final.json](PlayMode-Final.json), [EditMode-Final.json](EditMode-Final.json). Полный прогон включает прежние проверки предметов, сессии, дверей и обоих путей возврата. Дополнительный целевой прогон не прибавляется к числу уникальных тестов.

Свежая Console после cursor 2320: **0 errors, 0 warnings**, без потери записей. [Console-error-Final.json](Console-error-Final.json), [Console-warning-Final.json](Console-warning-Final.json). Исторические сообщения прежних запусков и диагностических red-проверок не выдаются за свежие ошибки.

[Animation-Authoring.json](Animation-Authoring.json): definitions соответствуют Animator states. [Assets-Final.json](Assets-Final.json): 42 prefabs, 94 configurations, 2 scenes без проблем в проверяемых ссылках/missing scripts. Это не полная проверка всех persistent UnityEvent. Проверка GUID сохранила исходные 5305 GUID без неожиданных потерь или дубликатов.

runInBackground возвращён к false, capture environment очищен: [Restore-Settings.json](Restore-Settings.json). Runtime-изменения тестовых tutorial/trigger/камеры не сохранялись в игровых ассетах. Сцены и префабы этого исправления не потребовали миграции сериализованного контента.
