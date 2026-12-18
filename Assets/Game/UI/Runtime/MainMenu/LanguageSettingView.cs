using Localization;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LanguageSettingView : MonoBehaviour
{
    [SerializeField] private Button russian;
    [SerializeField] private Button english;
    [SerializeField] private Image russianFill;
    [SerializeField] private Image englishFill;
    [SerializeField] private Color selected = new(.725f, .937f, .765f);
    [SerializeField] private Color unselected = new(.878f, .757f, .980f);

    private void OnEnable()
    {
        russian.onClick.AddListener(SelectRussian);
        english.onClick.AddListener(SelectEnglish);
        GameLocale.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        russian.onClick.RemoveListener(SelectRussian);
        english.onClick.RemoveListener(SelectEnglish);
        GameLocale.Changed -= Refresh;
    }

    private void SelectRussian() => GameLocale.SetLanguage(GameLanguage.Russian);
    private void SelectEnglish() => GameLocale.SetLanguage(GameLanguage.English);

    private void Refresh()
    {
        bool isEnglish = GameLocale.Language == GameLanguage.English;
        russianFill.color = isEnglish ? unselected : selected;
        englishFill.color = isEnglish ? selected : unselected;
    }
}
