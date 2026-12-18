using Core;
using UnityEngine;

public class PlayerInit : MonoBehaviour, ISessionResettable
{
    [SerializeField] private Transform startPos; 
    
    public void ResetPlayerPosition()
    {
        if (startPos == null)
            return;

        transform.position = startPos.position;
    }

    public void ResetSessionState()
    {
        ResetPlayerPosition();
    }
}
