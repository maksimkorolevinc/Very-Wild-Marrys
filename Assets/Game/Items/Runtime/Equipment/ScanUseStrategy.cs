using Interaction;
using UnityEngine;
using VContainer;

public sealed class ScanUseStrategy : ItemUseStrategy
{
    private PlayerLookDetector lookDetector;
    [Inject] public void Construct(PlayerLookDetector detector) => lookDetector = detector;
    public override void UsePressed()
    {
        if (lookDetector == null || !lookDetector.CurrentHit.HasValue) return;
        var target = lookDetector.CurrentHit.Value.transform.GetComponentInParent<IScanTarget>();
        if (target != null && target.CanScan && target.TryScan()) Feedback?.PlayUseFeedback();
    }
}
