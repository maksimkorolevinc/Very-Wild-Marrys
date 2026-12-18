using System;
using DG.Tweening;
using Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Infrastructure.Unity.Interaction;
using Orders;
namespace Infrastructure.Unity
{
    /// <summary>Displays a scanned visit and sends an intent tagged with that visit's identity.</summary>
    public sealed class OrderComputerView : MonoBehaviour
    {
        [SerializeField] private TMP_Text orderNumber, statusText, instructionText;
        [SerializeField] private RectTransform orderCard;
        [SerializeField] private CanvasGroup orderCardGroup;
        [SerializeField] private Image statusLight;
        [SerializeField] private VisibilityAnimation revealAnimation;
        [SerializeField] private WorldFocusView focusView;
        [SerializeField] private TMP_Text controlHint;
        [SerializeField] private Button returnButton;
        [SerializeField] private Color waitingColor = new(0.6f, 0.64f, 0.74f);
        [SerializeField] private Color readyColor = new(0.55f, 1f, 0.79f);
        private Tween reveal;
        private bool initialized;
        private DeskDisplayData? current;
        public event Action<CustomerSessionId> ReturnRequested;
        public void ShowRequest(DeskDisplayData? request)
        {
            if (initialized && current.Equals(request)) return;
            initialized = true; current = request;
            if (orderNumber != null) orderNumber.text = current?.OrderId.ToString("D4") ?? "— — — —";
            RefreshText();
            if (statusLight != null) statusLight.color = current.HasValue ? readyColor : waitingColor;
            RefreshReturnButton(); RevealCard();
        }

        private void RefreshText()
        {
            bool returning = current?.RequestType == DeskRequestType.Return;
            if (statusText != null)
                statusText.text = returning ? GameLocale.Text("ВОЗВРАТ ТОВАРА", "ORDER RETURN") :
                    current.HasValue ? GameLocale.Text("ГОТОВ К ВЫДАЧЕ", "READY FOR PICKUP") :
                    GameLocale.Text("ОЖИДАНИЕ КЛИЕНТА", "WAITING FOR CUSTOMER");

            if (instructionText != null)
                instructionText.text = returning
                    ? GameLocale.Text("Клиент возвращает этот заказ.\nНажмите «Оформить возврат».",
                        "The customer is returning this order.\nSelect Process Return.")
                    : current.HasValue
                        ? GameLocale.Text("Найдите коробку с этим номером\nи положите её в зону выдачи.",
                            "Find the box with this number\nand place it in the pickup area.")
                        : GameLocale.Text("Отсканируйте телефон клиента,\nчтобы получить номер заказа.",
                            "Scan the customer's phone\nto get their order number.");

            if (controlHint != null)
                controlHint.text = focusView != null && focusView.IsFocused
                    ? GameLocale.Text("Esc · Вернуться в магазин", "Esc · Back to the store")
                    : GameLocale.Text("F · Работа с терминалом", "F · Use Terminal");
        }
        private void RefreshReturnButton()
        {
            if (returnButton != null) returnButton.gameObject.SetActive(current?.RequestType == DeskRequestType.Return);
        }
        private void SubmitReturn()
        {
            if (focusView != null && focusView.IsFocused && current is DeskDisplayData data && data.RequestType == DeskRequestType.Return)
                ReturnRequested?.Invoke(data.SessionId);
        }
        private void RevealCard()
        {
            reveal?.Kill(); reveal = null;
            if (!isActiveAndEnabled || orderCardGroup == null) return;
            if (revealAnimation != null) reveal = revealAnimation.Play(orderCardGroup, true)?.SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            else orderCardGroup.alpha = 1f;
        }
        private void OnFocusChanged(bool focused)
        {
            RefreshText();
            if (focused) RevealCard();
        }
        private void OnEnable()
        {
            GameLocale.Changed += RefreshText;
            if (focusView != null) focusView.FocusChanged += OnFocusChanged;
            if (returnButton != null) returnButton.onClick.AddListener(SubmitReturn);
            ShowRequest(current); OnFocusChanged(focusView != null && focusView.IsFocused);
        }
        private void OnDisable()
        {
            GameLocale.Changed -= RefreshText;
            if (focusView != null) focusView.FocusChanged -= OnFocusChanged;
            if (returnButton != null) returnButton.onClick.RemoveListener(SubmitReturn);
            reveal?.Kill(); reveal = null;
            if (orderCard != null) orderCard.localScale = Vector3.one;
            if (orderCardGroup != null) orderCardGroup.alpha = 1f;
            initialized = false;
        }
    }
}
