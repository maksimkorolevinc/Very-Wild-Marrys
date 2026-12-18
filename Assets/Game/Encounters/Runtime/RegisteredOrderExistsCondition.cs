using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Обычный order-customer имеет смысл только если существует хотя бы один
    /// зарегистрированный и ещё не завершённый заказ.
    /// </summary>
    [CreateAssetMenu(
        fileName = "RegisteredOrderExists",
        menuName = "Very Wild Marry's/Encounters/Conditions/Registered Order Exists")]
    public sealed class RegisteredOrderExistsCondition : EncounterCondition
    {
    }
}
