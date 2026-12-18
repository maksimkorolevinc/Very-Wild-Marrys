using UnityEngine;
using TMPro;
using Economy;

// view for money text, reads from IMoneyService
public class MoneyView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI moneyText;
    private Economy.IMoneyService money;

    public void Bind(Economy.IMoneyService service)
    {
        if (money != null)
            money.Changed -= UpdateDisplay;

        money = service;
        if (money == null) return;

        money.Changed += UpdateDisplay;
        UpdateDisplay(money.Current);
    }

    private void OnDestroy()
    {
        if (money != null)
            money.Changed -= UpdateDisplay;
    }

    private void UpdateDisplay(int amount)
    {
        if (moneyText != null)
            moneyText.text = amount.ToString();
    }
}
