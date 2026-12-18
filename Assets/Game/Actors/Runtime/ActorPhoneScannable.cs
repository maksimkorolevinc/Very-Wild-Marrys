using Interaction;
using GamePresentation;
using UnityEngine;

namespace Actors
{
    public sealed class ActorPhoneScannable : MonoBehaviour, IScanTarget
    {
        [SerializeField] private MonoBehaviour receiverSource;
        [SerializeField] private ScanFeedbackView feedback;
        private IPhoneScanReceiver receiver;
        public bool HasBeenScanned => receiver != null && receiver.HasPhoneBeenScanned;
        public bool CanScan => enabled && gameObject.activeInHierarchy && receiver != null && receiver.CanScanPhone && !HasBeenScanned;
        public void ResetFeedback() => feedback?.ShowUnscanned(true);
        public void Bind(IPhoneScanReceiver value) => receiver = value;
        private void Awake() => receiver = receiverSource as IPhoneScanReceiver;
        private void OnEnable() => feedback?.ShowUnscanned(!HasBeenScanned);
        public void OnScanned()
        {
            if (!CanScan) return;
            receiver.OnPhoneScanned();
            feedback?.ShowScanned();
        }
        public bool TryScan()
        {
            if (!CanScan) return false;
            OnScanned();
            return true;
        }
    }
}
