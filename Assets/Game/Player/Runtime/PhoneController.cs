using UnityEngine;
using UnityEngine.UI;
using GameFlow;
using Infrastructure.Unity.Input;
using VContainer;

public sealed class PhoneController : MonoBehaviour, IOrderedGameSessionFeature
{
    [SerializeField] private PlayerInputRouter inputRouter;
    [SerializeField] private PhoneView view;
    [SerializeField] private Button closeButton;
    private IPlayerMovementControl movement;
    private CursorController cursor;
    public bool IsUsingPhone { get; private set; }
    public int Order => -8800;
    [Inject] public void Construct(CursorController cursorController, IPlayerMovementControl movementControl)
    { cursor = cursorController; movement = movementControl; }
    private void OnEnable()
    {
        if (inputRouter != null) inputRouter.PhonePressed += Toggle;
        if (closeButton != null) closeButton.onClick.AddListener(HideSmartphoneAnimated);
    }
    private void OnDisable()
    {
        if (inputRouter != null) inputRouter.PhonePressed -= Toggle;
        if (closeButton != null) closeButton.onClick.RemoveListener(HideSmartphoneAnimated);
        CancelPhone();
    }
    public void Toggle()
    {
        if (IsUsingPhone) { HideSmartphoneAnimated(); return; }
        IsUsingPhone = true;
        cursor?.SetUnlocked(this, true);
        movement?.SetMovementBlocked(this, true);
        inputRouter?.SetHandsBlocked(this, true);
        view?.Show();
    }
    private void Close(bool immediate)
    {
        IsUsingPhone = false;
        cursor?.SetUnlocked(this, false);
        movement?.SetMovementBlocked(this, false);
        inputRouter?.SetHandsBlocked(this, false);
        view?.Hide(immediate);
    }
    public void CancelPhone() => Close(true);
    public void HideSmartphoneAnimated() => Close(false);
    public void StartSession() { }
    public void PauseSession() => CancelPhone();
    public void ResumeSession() { }
    public void StopSession() => CancelPhone();
}
