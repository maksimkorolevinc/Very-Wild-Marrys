using UnityEngine;
using DG.Tweening;

public class CameraIndicator : MonoBehaviour
{
    [HideInInspector] public Vector3 cameraPosition;
    public Transform playerObj;
    public Transform indicatorPivot;
    [SerializeField] private RectTransform indicatorGraphic;
    [SerializeField] private Vector2 indicatorAnchoredPosition = new Vector2(0f, 260f);
    [SerializeField] private Vector2 indicatorSize = new Vector2(72f, 72f);
    [SerializeField] private float indicatorScale = 1f;
    
    private RectTransform rectTransform;
    private bool shakeStarted;
    private Tween shake;

    private void Update()
    {
        SetIndicatorRotation();

        if (!shakeStarted)
        {
            shake?.Kill(true);
            if (rectTransform != null) shake = rectTransform.DOShakeAnchorPos(0.5f, new Vector2(8f, 8f));
            shakeStarted = true;
        }
    }

    private void SetIndicatorRotation()
    {
        cameraPosition.y = playerObj.position.y;
        Vector3 Direction = (cameraPosition - playerObj.position).normalized;
        float angle = (Vector3.SignedAngle(Direction, playerObj.forward, Vector3.up));
        indicatorPivot.transform.localEulerAngles = new Vector3(0, 0, angle);
    }

    private void Start()
    {
        rectTransform = GetComponent<RectTransform>();
        CacheIndicatorGraphic();
        ApplyIndicatorLayout();
    }

    private void OnEnable()
    {
        shakeStarted = false;
    }
    private void OnDisable() { shake?.Kill(true); shake = null; }

    private void CacheIndicatorGraphic()
    {
        if (indicatorGraphic != null) return;

        Transform searchRoot = indicatorPivot != null ? indicatorPivot : transform;
        foreach (RectTransform child in searchRoot.GetComponentsInChildren<RectTransform>(true))
        {
            if (child.transform == searchRoot) continue;
            indicatorGraphic = child;
            break;
        }
    }

    private void ApplyIndicatorLayout()
    {
        if (indicatorGraphic == null) return;

        indicatorGraphic.anchoredPosition = indicatorAnchoredPosition;
        indicatorGraphic.sizeDelta = indicatorSize;
        indicatorGraphic.localScale = Vector3.one * indicatorScale;
    }
}
