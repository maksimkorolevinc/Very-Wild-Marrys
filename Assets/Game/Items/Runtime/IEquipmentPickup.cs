using UnityEngine;

namespace Interaction
{
    /// <summary>
    /// Unity-side world representation of equippable content.
    /// It exposes immutable item content, never a hidden player runtime component.
    /// </summary>
    public interface IEquipmentPickup
    {
        ItemDefinition Definition { get; }
        bool CanEquip { get; }

        void SetEquipped(bool equipped, Vector3 dropPosition);
    }
}
