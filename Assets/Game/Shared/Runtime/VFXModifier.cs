using UnityEngine;
using UnityEngine.VFX;

public class VFXModifier : MonoBehaviour
{
    private VisualEffect current;

    private void Start()
    {
        current = GetComponent<VisualEffect>();
        Destroy(gameObject, 2f);
    }
}
