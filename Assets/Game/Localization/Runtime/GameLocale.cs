using System;
using System.Globalization;
using UnityEngine;

namespace Localization
{
    public enum GameLanguage
    {
        Russian,
        English
    }

    /// <summary>The language preference for this application, shared by presentation across scenes.</summary>
    public static class GameLocale
    {
        public const string PreferenceKey = "VWM.Settings.Language";
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

        public static GameLanguage Language { get; private set; }
        public static CultureInfo Culture => Language == GameLanguage.English ? English : Russian;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            Changed = null;
            Language = PlayerPrefs.GetInt(PreferenceKey, 0) == (int)GameLanguage.English
                ? GameLanguage.English
                : GameLanguage.Russian;
        }

        public static void SetLanguage(GameLanguage language)
        {
            if (language != GameLanguage.Russian && language != GameLanguage.English)
                throw new ArgumentOutOfRangeException(nameof(language));
            if (Language == language) return;

            Language = language;
            PlayerPrefs.SetInt(PreferenceKey, (int)language);
            PlayerPrefs.Save();
            if (Changed == null) return;

            foreach (Action update in Changed.GetInvocationList())
            {
                try { update(); }
                catch (Exception exception) { Debug.LogException(exception); }
            }
        }

        public static string Text(string russian, string english) =>
            Language == GameLanguage.English && !string.IsNullOrEmpty(english)
                ? english
                : russian ?? string.Empty;

        public static string Format(string russian, string english, params object[] arguments) =>
            string.Format(Culture, Text(russian, english), arguments);
    }
}
