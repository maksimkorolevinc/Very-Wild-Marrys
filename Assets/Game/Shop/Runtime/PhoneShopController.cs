using System;
using System.Collections.Generic;
using Delivery.Drone;
using DG.Tweening;
using Economy;
using Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Shop
{
    /// <summary>
    /// Drives the polished in-game Phone Shop UI: catalog rows with cart (+ / -), live balance,
    /// checkout payment, and live 10-second drone delivery countdown status.
    /// </summary>
    public sealed class PhoneShopController : MonoBehaviour
    {
        [Serializable]
        public sealed class OfferRowUi
        {
            public GameObject root;
            public TMP_Text nameText;
            public TMP_Text priceText;
            public TMP_Text quantityText;
            public Button minusButton;
            public Button plusButton;
        }

        [Header("Data")]
        [SerializeField] private ShopCatalog catalog;

        [Header("Phone Screens")]
        [SerializeField] private GameObject homeScreen;
        [SerializeField] private GameObject shopScreen;
        [SerializeField] private Button openShopButton;
        [SerializeField] private Button shopBackButton;

        [Header("Home Status")]
        [SerializeField] private GameObject homeDeliveryBanner;
        [SerializeField] private TMP_Text homeDeliveryText;

        [Header("Shop Screen UI")]
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private OfferRowUi[] offerRows = Array.Empty<OfferRowUi>();
        [SerializeField] private Button prevPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private TMP_Text pageText;
        [SerializeField] private TMP_Text cartSummaryText;
        [SerializeField] private Button checkoutButton;
        [SerializeField] private Image checkoutButtonFill;
        [SerializeField] private TMP_Text checkoutButtonLabel;
        [SerializeField] private GameObject shopDeliveryBanner;
        [SerializeField] private TMP_Text shopDeliveryText;

        [Header("Feedback Colors (UIStyle.md)")]
        [SerializeField] private Color checkoutReadyColor = new(0.725f, 0.937f, 0.765f, 1f);     // Mint #B9EFC3
        [SerializeField] private Color checkoutDisabledColor = new(0.910f, 0.855f, 0.941f, 1f);  // Light Lilac #E8DAF0
        [SerializeField] private Color checkoutDeniedColor = new(1.000f, 0.847f, 0.812f, 1f);    // Peach #FFD8CF

        [Header("Audio")]
        [SerializeField] private SoundData clickSound;
        [SerializeField] private SoundData paidSound;
        [SerializeField] private SoundData deniedSound;

        private IMoneyService money;
        private ShopCartService cart;
        private DroneDeliveryService delivery;
        private AudioService audioService;
        private Tween feedbackTween;
        private bool listenersBound;
        private int lastShownCountdownSec = -1;
        private int currentPage;

        public ShopCatalog Catalog => catalog;
        public ShopCartService Cart => cart;
        public int PageSize => Mathf.Max(1, offerRows != null ? offerRows.Length : 1);
        public int PageCount
        {
            get
            {
                int offerCount = catalog != null && catalog.items != null ? catalog.items.Count : 0;
                return Mathf.Max(1, Mathf.CeilToInt(offerCount / (float)PageSize));
            }
        }
        public int CurrentPage => Mathf.Clamp(currentPage, 0, PageCount - 1);

        [Inject]
        public void Construct(
            IMoneyService moneyService,
            ShopCartService cartService,
            DroneDeliveryService deliveryService,
            AudioService audio)
        {
            UnsubscribeServices();
            money = moneyService;
            cart = cartService;
            delivery = deliveryService;
            audioService = audio;
            if (isActiveAndEnabled)
            {
                SubscribeServices();
                RefreshAll();
            }
        }

        private void OnEnable()
        {
            BindButtons();
            SubscribeServices();
            GameLocale.Changed += RefreshAll;
            RefreshAll();
        }

        private void OnDisable()
        {
            GameLocale.Changed -= RefreshAll;
            UnsubscribeServices();
            UnbindButtons();
            feedbackTween?.Kill();
            feedbackTween = null;
        }

        public void ShowHome()
        {
            if (homeScreen != null) homeScreen.SetActive(true);
            if (shopScreen != null) shopScreen.SetActive(false);
            PlayUiSound(clickSound);
            RefreshDeliveryStatus();
        }

        public void ShowShop()
        {
            if (homeScreen != null) homeScreen.SetActive(false);
            if (shopScreen != null) shopScreen.SetActive(true);
            PlayUiSound(clickSound);
            RefreshAll();
        }

        public void NextPage() => SetPage(CurrentPage + 1);
        public void PrevPage() => SetPage(CurrentPage - 1);

        public void SetPage(int page)
        {
            int clamped = Mathf.Clamp(page, 0, PageCount - 1);
            if (clamped == currentPage) return;
            currentPage = clamped;
            PlayUiSound(clickSound);
            RefreshRows();
        }

        public void AddItem(int rowIndex)
        {
            var offer = GetOffer(rowIndex);
            if (offer == null || cart == null) return;
            cart.Add(offer);
            PlayUiSound(clickSound);
            PunchRow(rowIndex);
        }

        public void RemoveItem(int rowIndex)
        {
            var offer = GetOffer(rowIndex);
            if (offer == null || cart == null) return;
            cart.Remove(offer);
            PlayUiSound(clickSound);
        }

        public bool TryPayCart()
        {
            if (cart == null || cart.IsEmpty)
            {
                PlayDeniedFeedback();
                return false;
            }

            if (!cart.TryCheckout(out List<ShopOffer> purchased))
            {
                PlayDeniedFeedback();
                return false;
            }

            PlayUiSound(paidSound);
            delivery?.EnqueueOrder(purchased);
            PunchCheckoutButton();
            RefreshAll();
            return true;
        }

        private ShopOffer GetOffer(int rowIndex)
        {
            if (catalog == null || catalog.items == null) return null;
            int catalogIndex = CurrentPage * PageSize + rowIndex;
            return catalogIndex >= 0 && catalogIndex < catalog.items.Count ? catalog.items[catalogIndex] : null;
        }

        private void RefreshAll()
        {
            RefreshBalance(money != null ? money.Current : 0);
            RefreshRows();
            RefreshCartFooter();
            RefreshDeliveryStatus();
        }

        private void RefreshBalance(int currentMoney)
        {
            if (balanceText != null)
                balanceText.text = GameLocale.Format("Баланс: {0} руб.", "Balance: {0} RUB", currentMoney);
            RefreshCartFooter();
        }

        private void RefreshRows()
        {
            int offerCount = catalog != null && catalog.items != null ? catalog.items.Count : 0;
            int page = CurrentPage;
            int pages = PageCount;
            int startIndex = page * PageSize;

            for (int i = 0; i < offerRows.Length; i++)
            {
                var row = offerRows[i];
                if (row == null || row.root == null) continue;
                int catalogIndex = startIndex + i;
                bool active = catalogIndex < offerCount && catalog.items[catalogIndex] != null;
                row.root.SetActive(active);
                if (!active) continue;

                var offer = catalog.items[catalogIndex];
                int qty = cart != null ? cart.GetQuantity(offer) : 0;
                if (row.nameText != null) row.nameText.text = offer.itemName.Value;
                if (row.priceText != null) row.priceText.text = GameLocale.Format("{0} руб.", "{0} RUB", offer.price);
                if (row.quantityText != null) row.quantityText.text = qty.ToString();
                if (row.minusButton != null) row.minusButton.interactable = qty > 0;
            }

            if (pageText != null)
                pageText.text = $"{page + 1}/{pages}";
            if (prevPageButton != null)
                prevPageButton.interactable = page > 0;
            if (nextPageButton != null)
                nextPageButton.interactable = page < pages - 1;
        }

        private void RefreshCartFooter()
        {
            int count = cart != null ? cart.TotalItems : 0;
            int total = cart != null ? cart.TotalPrice : 0;
            bool canPay = cart != null && cart.CanCheckout;

            if (cartSummaryText != null)
            {
                cartSummaryText.text = count > 0
                    ? GameLocale.Format("Корзина: {0} шт. · {1} руб.", "Cart: {0} · {1} RUB", count, total)
                    : GameLocale.Text("Корзина пуста", "Cart is empty");
            }

            if (checkoutButtonLabel != null)
            {
                checkoutButtonLabel.text = count > 0
                    ? GameLocale.Format("Оплатить · {0} руб.", "Pay · {0} RUB", total)
                    : GameLocale.Text("Оплатить", "Pay");
            }

            if (checkoutButton != null) checkoutButton.interactable = count > 0;
            if (checkoutButtonFill != null)
                checkoutButtonFill.color = count == 0
                    ? checkoutDisabledColor
                    : canPay ? checkoutReadyColor : checkoutDeniedColor;
        }

        private void RefreshDeliveryStatus()
        {
            bool active = delivery != null && delivery.HasActiveDelivery;
            string statusText = string.Empty;
            if (active)
            {
                switch (delivery.State)
                {
                    case DroneDeliveryState.Countdown:
                        int sec = Mathf.Max(1, Mathf.CeilToInt(delivery.CountdownRemaining));
                        lastShownCountdownSec = sec;
                        statusText = GameLocale.Format("Дрон вылетает: {0} с", "Drone launch: {0}s", sec);
                        break;
                    case DroneDeliveryState.Inbound:
                        statusText = GameLocale.Text("Дрон летит к входу!", "Drone inbound!");
                        break;
                    case DroneDeliveryState.Dropping:
                        statusText = GameLocale.Text("Сброс посылки у входа!", "Dropping crate outside!");
                        break;
                    case DroneDeliveryState.Departing:
                        statusText = GameLocale.Text("Посылка у входа!", "Crate ready outside!");
                        break;
                }
            }
            else
            {
                lastShownCountdownSec = -1;
            }

            if (homeDeliveryBanner != null) homeDeliveryBanner.SetActive(active);
            if (homeDeliveryText != null && active) homeDeliveryText.text = statusText;
            if (shopDeliveryBanner != null) shopDeliveryBanner.SetActive(active);
            if (shopDeliveryText != null && active) shopDeliveryText.text = statusText;
        }

        private void OnDeliveryStateChanged()
        {
            if (delivery != null && delivery.State == DroneDeliveryState.Countdown)
            {
                int sec = Mathf.Max(1, Mathf.CeilToInt(delivery.CountdownRemaining));
                if (sec == lastShownCountdownSec) return;
            }
            RefreshDeliveryStatus();
        }

        private void PunchRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= offerRows.Length) return;
            var root = offerRows[rowIndex]?.root;
            if (root == null) return;
            root.transform.DOKill();
            root.transform.localScale = Vector3.one;
            root.transform.DOPunchScale(Vector3.one * 0.06f, 0.16f, 4, 0.5f)
                .SetUpdate(true)
                .SetLink(root, LinkBehaviour.KillOnDestroy);
        }

        private void PunchCheckoutButton()
        {
            if (checkoutButton == null) return;
            feedbackTween?.Kill();
            checkoutButton.transform.localScale = Vector3.one;
            feedbackTween = checkoutButton.transform.DOPunchScale(Vector3.one * 0.10f, 0.22f, 5, 0.5f)
                .SetUpdate(true)
                .SetLink(checkoutButton.gameObject, LinkBehaviour.KillOnDestroy);
        }

        private void PlayDeniedFeedback()
        {
            PlayUiSound(deniedSound);
            if (checkoutButton == null) return;
            feedbackTween?.Kill();
            var rt = checkoutButton.transform as RectTransform;
            if (rt != null)
            {
                Vector2 original = rt.anchoredPosition;
                feedbackTween = rt.DOShakeAnchorPos(0.26f, new Vector2(7f, 0f), 16, 0f, false, true)
                    .SetUpdate(true)
                    .OnKill(() => { if (rt != null) rt.anchoredPosition = original; })
                    .SetLink(checkoutButton.gameObject, LinkBehaviour.KillOnDestroy);
            }
        }

        private void PlayUiSound(SoundData sound)
        {
            if (sound == null || sound.clip == null || audioService == null) return;
            audioService.CreateSound().WithSoundData(sound).With2D().Play();
        }

        private void BindButtons()
        {
            if (listenersBound) return;
            if (openShopButton != null) openShopButton.onClick.AddListener(ShowShop);
            if (shopBackButton != null) shopBackButton.onClick.AddListener(ShowHome);
            if (prevPageButton != null) prevPageButton.onClick.AddListener(PrevPage);
            if (nextPageButton != null) nextPageButton.onClick.AddListener(NextPage);
            if (checkoutButton != null) checkoutButton.onClick.AddListener(() => TryPayCart());
            for (int i = 0; i < offerRows.Length; i++)
            {
                int idx = i;
                if (offerRows[i]?.minusButton != null) offerRows[i].minusButton.onClick.AddListener(() => RemoveItem(idx));
                if (offerRows[i]?.plusButton != null) offerRows[i].plusButton.onClick.AddListener(() => AddItem(idx));
            }
            listenersBound = true;
        }

        private void UnbindButtons()
        {
            if (!listenersBound) return;
            if (openShopButton != null) openShopButton.onClick.RemoveListener(ShowShop);
            if (shopBackButton != null) shopBackButton.onClick.RemoveListener(ShowHome);
            if (prevPageButton != null) prevPageButton.onClick.RemoveListener(PrevPage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(NextPage);
            if (checkoutButton != null) checkoutButton.onClick.RemoveAllListeners();
            for (int i = 0; i < offerRows.Length; i++)
            {
                if (offerRows[i]?.minusButton != null) offerRows[i].minusButton.onClick.RemoveAllListeners();
                if (offerRows[i]?.plusButton != null) offerRows[i].plusButton.onClick.RemoveAllListeners();
            }
            listenersBound = false;
        }

        private void SubscribeServices()
        {
            if (money != null) money.Changed += RefreshBalance;
            if (cart != null) cart.Changed += RefreshAll;
            if (delivery != null) delivery.StateChanged += OnDeliveryStateChanged;
        }

        private void UnsubscribeServices()
        {
            if (money != null) money.Changed -= RefreshBalance;
            if (cart != null) cart.Changed -= RefreshAll;
            if (delivery != null) delivery.StateChanged -= OnDeliveryStateChanged;
        }
    }
}
