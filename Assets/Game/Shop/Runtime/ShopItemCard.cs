using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System;
using Economy;
using Localization;

/// <summary>
/// UI component for a single shop item card.
/// Displays icon, name, price, and a buy button.
/// </summary>
public class ShopItemCard : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI priceText;
    [SerializeField] private Button buyButton;
    [SerializeField] private TextMeshProUGUI buyButtonText;

    [Header("Feedback")]
    [SerializeField] private Color affordableColor = new Color(0.2f, 0.85f, 0.4f);
    [SerializeField] private Color unaffordableColor = new Color(0.85f, 0.3f, 0.3f);
    [SerializeField] private float punchScale = 1.15f;
    [SerializeField] private float punchDuration = 0.25f;

    private ShopOffer data;
    private Action<ShopOffer> onBuyClicked;
    private Economy.IMoneyService money;

    public void Setup(
        ShopOffer item,
        Action<ShopOffer> buyCallback,
        Economy.IMoneyService moneyService)
    {
        data = item;
        onBuyClicked = buyCallback;
        money = moneyService;

        if (iconImage != null) iconImage.sprite = item.icon;
        RefreshLabels();

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(OnBuyClicked);

        RefreshAffordability();
    }

    private void OnEnable()
    {
        GameLocale.Changed += RefreshLabels;
        RefreshLabels();
    }

    private void OnDisable() => GameLocale.Changed -= RefreshLabels;

    private void RefreshLabels()
    {
        if (data == null) return;
        if (nameText != null) nameText.text = data.itemName.Value;
        if (priceText != null) priceText.text = GameLocale.Format("{0} руб.", "{0} RUB", data.price);
        if (buyButtonText != null) buyButtonText.text = GameLocale.Text("Купить", "Buy");
    }

    /// <summary>Update button color based on whether the player can afford this item.</summary>
    public void RefreshAffordability()
    {
        if (data == null || buyButton == null) return;
        bool canAfford = money != null && money.CanAfford(data.price);
        buyButton.image.color = canAfford ? affordableColor : unaffordableColor;
    }

    private void OnBuyClicked()
    {
        onBuyClicked?.Invoke(data);

        // Punch scale feedback on the card
        transform.DOKill();
        transform.DOPunchScale(Vector3.one * (punchScale - 1f), punchDuration, 5, 0.5f);
    }

    /// <summary>Play a "can't afford" shake animation.</summary>
    public void PlayDeniedFeedback()
    {
        transform.DOKill();
        transform.DOShakePosition(0.3f, new Vector3(8f, 0f, 0f), 15, 90f);
        buyButton.image.DOColor(Color.red, 0.1f)
            .OnComplete(() => buyButton.image.DOColor(unaffordableColor, 0.2f));
    }
}
