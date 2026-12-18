using Delivery;
using GameEvents;
using GameFlow;
using static Localization.GameLocale;

namespace Debugging
{
    internal static class RuntimeDebugText
    {
        public static string Seconds(float value) => Format("{0:0.0} с", "{0:0.0}s", value);
        public static string OnOff(bool enabled) => enabled ? Text("вкл.", "on") : Text("выкл.", "off");
        public static string Result(bool success) => success ? Text("успешно", "ok") : Text("не удалось", "failed");

        public static string SessionState(GameSessionState? state) => state switch
        {
            GameSessionState.MainMenu => Text("Главное меню", "Main Menu"),
            GameSessionState.Starting => Text("Запуск смены", "Starting"),
            GameSessionState.Playing => Text("Игра", "Playing"),
            GameSessionState.Paused => Text("Пауза", "Paused"),
            GameSessionState.GameOver => Text("Смена окончена", "Shift Complete"),
            _ => "—"
        };

        public static string TruckState(DeliveryTruckState? state) => state switch
        {
            DeliveryTruckState.Idle => Text("Ожидает", "Idle"),
            DeliveryTruckState.Approaching => Text("Подъезжает", "Approaching"),
            DeliveryTruckState.Unloading => Text("Разгружается", "Unloading"),
            DeliveryTruckState.Waiting => Text("Стоит", "Waiting"),
            DeliveryTruckState.Leaving => Text("Уезжает", "Leaving"),
            _ => "—"
        };

        public static string EventAvailability(GameEventAvailability state, float cooldown) => state switch
        {
            GameEventAvailability.Available => Text("ДОСТУПНО", "AVAILABLE"),
            GameEventAvailability.Disabled => Text("ВЕС = 0", "WEIGHT = 0"),
            GameEventAvailability.Active => Text("УЖЕ ИДЁТ", "ALREADY ACTIVE"),
            GameEventAvailability.ExclusiveGroup => Text("ЗАНЯТА ГРУППА", "GROUP IS ACTIVE"),
            GameEventAvailability.Cooldown => Format("ПОВТОР ЧЕРЕЗ {0}", "COOLDOWN {0}", Seconds(cooldown)),
            GameEventAvailability.Conditions => Text("УСЛОВИЯ НЕ ВЫПОЛНЕНЫ", "CONDITIONS NOT MET"),
            _ => Text("НЕТ КОНФИГА", "MISSING DEFINITION")
        };
    }
}
