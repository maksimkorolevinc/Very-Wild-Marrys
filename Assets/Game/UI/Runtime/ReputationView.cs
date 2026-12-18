using UnityEngine;
using GamePresentation;
using UnityEngine.UI;
using Progression;

// view for reputation bar, reads from IReputationService
public class ReputationView : MonoBehaviour
{
    [SerializeField] private Image reputationFillImage;
    [SerializeField] private float lerpSpeed = 5f;
    [SerializeField] private Color minColor = Color.red;
    [SerializeField] private Color maxColor = Color.green;

    private float _displayedPercent;
    private float _targetPercent;
    private bool _isActive = true;
    private Progression.IReputationService reputation;
    [SerializeField] private VisibilityView visibility;

    public void Bind(Progression.IReputationService service)
    {
        if (reputation != null)
            reputation.Changed -= OnReputationChanged;

        reputation = service;
        if (reputation != null)
        {
            _targetPercent = reputation.Normalized;
            reputation.Changed += OnReputationChanged;
        }
    }

    private void Start()
    {
        _targetPercent = reputation?.Normalized ?? 1f;
        _displayedPercent = _targetPercent;
        ApplyUI(_displayedPercent);
        visibility?.SetVisible(_isActive, true);
    }

    private void Update()
    {
        if (!_isActive || reputationFillImage == null || lerpSpeed <= 0f) return;
        if (!Mathf.Approximately(_displayedPercent, _targetPercent))
        {
            _displayedPercent = Mathf.MoveTowards(_displayedPercent, _targetPercent, lerpSpeed * Time.deltaTime);
            ApplyUI(_displayedPercent);
        }
    }

    private void OnDestroy()
    {
        if (reputation != null)
            reputation.Changed -= OnReputationChanged;
    }

    private void OnReputationChanged(float normalized)
    {
        _targetPercent = normalized;
    }

    private void ApplyUI(float percent)
    {
        if (reputationFillImage == null) return;
        percent = Mathf.Clamp01(percent);

        reputationFillImage.fillAmount = percent;
        reputationFillImage.color = Color.Lerp(minColor, maxColor, percent);
    }

    public void SetActiveState(bool active)
    {
        _isActive = active;
        visibility?.SetVisible(active);
    }

}
