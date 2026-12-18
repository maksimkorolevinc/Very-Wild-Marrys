using Interaction;
using UnityEngine;
using VContainer;
public sealed class ItemModelView : MonoBehaviour, IEquippedItemView, IItemPauseView, IItemCompletionView
{
    [SerializeField] private GameObject model;
    [SerializeField] private Animator animator;
    [SerializeField] private string activationTrigger;
    [SerializeField] private SoundData activationSound;
    [SerializeField] private SoundData completionSound;
    private AudioService audio;
    private SoundHandle activation;
    private float speed = 1f;
    [Inject] public void Construct(AudioService service) => audio = service;
    public void ShowEquipped()
    {
        activation.Stop();
        if (model != null) model.SetActive(true);
        if (animator != null)
        {
            speed = animator.speed == 0f ? 1f : animator.speed;
            animator.speed = speed; animator.Rebind();
            if (!string.IsNullOrEmpty(activationTrigger)) animator.SetTrigger(activationTrigger);
        }
        if (audio != null) activation = audio.CreateSound().WithSoundData(activationSound).With2D().Play();
    }
    public void OnCompleted() => audio?.CreateSound().WithSoundData(completionSound).With2D().Play();
    public void HideEquipped()
    {
        activation.Stop();
        if (model != null) model.SetActive(false);
    }
    public void CancelPresentation() => HideEquipped();
    public void SetPaused(bool paused)
    {
        if (animator != null) animator.speed = paused ? 0f : speed;
        activation.SetPaused(paused);
    }
    private void OnDisable() => activation.Stop();
}
