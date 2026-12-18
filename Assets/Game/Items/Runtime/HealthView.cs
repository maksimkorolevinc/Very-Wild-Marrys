using UnityEngine;
using UnityEngine.UI;
using VContainer;

public sealed class HealthView : MonoBehaviour
{
    [SerializeField] private BoxHealth source;
    [SerializeField] private Image boxHealthBar;
    [SerializeField] private Transform visual;
    [SerializeField] private float healthBarAnimationSpeed = 5f;
    [SerializeField] private float deathAnimationDuration = 0.5f;
    [SerializeField] private SoundData hitDataSFX;
    [SerializeField] private SoundData deathDataSFX;
    private AudioService audio;
    private Vector3 originalPosition;
    private float deathElapsed;
    private bool dying;
    public float DeathDuration => Mathf.Max(0f, deathAnimationDuration);
    [Inject] public void Construct(AudioService service) => audio = service;
    private void OnEnable()
    {
        if (source == null) source = GetComponent<BoxHealth>();
        if (source == null) return;
        source.Model.Changed += OnChanged;
        source.Model.Died += OnDied;
        if (visual != null) originalPosition = visual.localPosition;
        if (boxHealthBar != null) boxHealthBar.fillAmount = source.Model.Current / source.Model.Maximum;
    }
    private void OnChanged() => audio?.CreateSound().WithSoundData(hitDataSFX).WithPosition(transform.position).WithVolume(0.4f).Play();
    private void OnDied()
    {
        dying = true;
        audio?.CreateSound().WithSoundData(deathDataSFX).WithPosition(transform.position).Play();
    }
    private void Update()
    {
        if (source == null) return;
        if (boxHealthBar != null) boxHealthBar.fillAmount = Mathf.MoveTowards(boxHealthBar.fillAmount, source.Model.Current / source.Model.Maximum, Time.deltaTime * healthBarAnimationSpeed);
        if (!dying || visual == null) return;
        deathElapsed += Time.deltaTime;
        float strength = Mathf.Clamp01(1f - deathElapsed / Mathf.Max(0.01f, DeathDuration)) * 0.1f;
        visual.localPosition = originalPosition + Random.insideUnitSphere * strength;
    }
    private void OnDisable()
    {
        if (source != null) { source.Model.Changed -= OnChanged; source.Model.Died -= OnDied; }
        if (visual != null) visual.localPosition = originalPosition;
    }
}
