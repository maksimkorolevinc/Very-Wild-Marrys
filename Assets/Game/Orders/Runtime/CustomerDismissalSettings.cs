using UnityEngine;

namespace Orders
{
    [CreateAssetMenu(fileName = "CustomerDismissal", menuName = "Very Wild Marry's/Orders/Customer Dismissal")]
    public sealed class CustomerDismissalSettings : ScriptableObject
    {
        [SerializeField, Min(0f)] private float reputationPenalty = 5f;
        public float ReputationPenalty => Mathf.Max(0f, reputationPenalty);
    }
}
