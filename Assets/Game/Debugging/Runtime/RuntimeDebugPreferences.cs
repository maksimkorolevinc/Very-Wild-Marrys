using UnityEngine;

namespace Debugging
{
    /// <summary>
    /// Маленькое persistent-хранилище именно НАСТРОЕК Debug Lab.
    ///
    /// Почему PlayerPrefs здесь уместен:
    /// - это editor/development tooling, а не gameplay save-system;
    /// - нам нужно переживать Play Mode / перезапуск игры;
    /// - значения простые bool-флаги;
    /// - кнопочные ACTION'ы (spawn, give money, serve customer) сюда НИКОГДА
    ///   не записываются, чтобы при следующем запуске ничего не выполнялось само.
    ///
    /// Все ключи имеют общий prefix, поэтому их легко найти/сбросить отдельно
    /// от пользовательских игровых настроек.
    /// </summary>
    internal static class RuntimeDebugPreferences
    {
        private const string Prefix = "VWM.DebugLab.";

        private static string Key(RuntimeDebugOption option)
        {
            if (!System.Enum.IsDefined(typeof(RuntimeDebugOption), option))
                throw new System.ArgumentOutOfRangeException(nameof(option));
            return Prefix + option;
        }

        public static bool GetBool(RuntimeDebugOption option, bool fallback)
        {
            string key = Key(option);
            if (!PlayerPrefs.HasKey(key))
                return fallback;

            return PlayerPrefs.GetInt(key, fallback ? 1 : 0) != 0;
        }

        public static bool Has(RuntimeDebugOption option) => PlayerPrefs.HasKey(Key(option));

        public static void SetBool(RuntimeDebugOption option, bool value)
        {
            string key = Key(option);
            PlayerPrefs.SetInt(key, value ? 1 : 0);

            // Сохраняем сразу после изменения checkbox. Debug-настройек мало,
            // поэтому это редкая операция и нам важнее не потерять флаг при
            // аварийной остановке Play Mode/Editor.
            PlayerPrefs.Save();
        }
    }
}
