using UnityEngine;
namespace Actors
{
    public sealed class CustomerView : MonoBehaviour
    {
        [SerializeField] private GameObject phoneModel;
        [SerializeField] private ActorWaitingProgressView waitingProgress;
        public void ShowPhone(bool visible) { if (phoneModel != null) phoneModel.SetActive(visible); }
        public void ShowWaiting(float progress) => waitingProgress?.Show(progress);
        public void UpdateWaiting(float progress) => waitingProgress?.SetProgress(progress);
        public void HideWaiting() => waitingProgress?.Hide();
        private void OnDisable() { ShowPhone(false); HideWaiting(); }
    }
}
