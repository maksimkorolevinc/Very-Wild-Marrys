using DG.Tweening;
using UnityEngine;
public abstract class VisibilityAnimation : ScriptableObject
{
    public abstract Tween Play(CanvasGroup target, bool visible);
}
