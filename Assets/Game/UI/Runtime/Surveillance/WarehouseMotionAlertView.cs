using System.Collections.Generic;
using DG.Tweening;
using GameFlow;
using Localization;
using Surveillance;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Infrastructure.Unity.Surveillance
{
    /// <summary>
    /// HUD security alert banner notifying the player whenever a Thief enters a monitored
    /// warehouse surveillance camera zone ("Камера: движение на складе!").
    /// Styled per Docs/UIStyle.md with pulsing crimson REC indicator and subtle alert chime.
    /// </summary>
    public sealed class WarehouseMotionAlertView : MonoBehaviour, IGameSessionFeature
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform bannerTransform;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Image recDotImage;
        [SerializeField] private SoundData alertSound;
        [SerializeField, Min(0.5f)] private float soundCooldownSeconds = 3.5f;

        private readonly List<CameraController> watchedCameras = new();
        private SurveillanceRegistry registry;
        private AudioService audioService;
        private Tween visibilityTween;
        private bool running;
        private bool alertVisible;
        private float lastSoundAt = -10f;

        public bool IsAlertVisible => alertVisible;

        [Inject]
        public void Construct(SurveillanceRegistry surveillanceRegistry, AudioService audio)
        {
            UnsubscribeCameras();
            registry = surveillanceRegistry;
            audioService = audio;
            if (isActiveAndEnabled)
            {
                SubscribeCameras();
                SyncAlertState(playSoundOnTrigger: false);
            }
        }

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            alertVisible = false;
        }

        private void OnEnable()
        {
            GameLocale.Changed += RefreshMessage;
            SubscribeCameras();
            RefreshMessage();
            SyncAlertState(playSoundOnTrigger: false);
        }

        private void OnDisable()
        {
            GameLocale.Changed -= RefreshMessage;
            UnsubscribeCameras();
            visibilityTween?.Kill();
            visibilityTween = null;
        }

        private void Update()
        {
            if (!alertVisible || recDotImage == null) return;
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5.2f));
            Color c = recDotImage.color;
            c.a = pulse;
            recDotImage.color = c;
        }

        public void StartSession()
        {
            running = true;
            ClearAllCameraAlerts();
            SetBannerVisible(false, animate: false);
        }

        public void PauseSession() { }
        public void ResumeSession() { }

        public void StopSession()
        {
            running = false;
            ClearAllCameraAlerts();
            SetBannerVisible(false, animate: false);
        }

        private void SubscribeCameras()
        {
            UnsubscribeCameras();
            if (registry == null || registry.Cameras == null) return;
            for (int i = 0; i < registry.Cameras.Count; i++)
            {
                if (registry.Cameras[i] is CameraController cam && cam != null)
                {
                    watchedCameras.Add(cam);
                    cam.IntruderAlertChanged += OnCameraIntruderAlertChanged;
                }
            }
        }

        private void UnsubscribeCameras()
        {
            for (int i = 0; i < watchedCameras.Count; i++)
            {
                if (watchedCameras[i] != null)
                    watchedCameras[i].IntruderAlertChanged -= OnCameraIntruderAlertChanged;
            }
            watchedCameras.Clear();
        }

        private void ClearAllCameraAlerts()
        {
            for (int i = 0; i < watchedCameras.Count; i++)
                watchedCameras[i]?.ClearIntruderAlert();
        }

        private void OnCameraIntruderAlertChanged(CameraController cam, bool detected)
        {
            SyncAlertState(playSoundOnTrigger: detected);
        }

        private void SyncAlertState(bool playSoundOnTrigger)
        {
            bool anyAlert = false;
            if (running)
            {
                for (int i = 0; i < watchedCameras.Count; i++)
                {
                    if (watchedCameras[i] != null && watchedCameras[i].HasIntruderAlert)
                    {
                        anyAlert = true;
                        break;
                    }
                }
            }

            bool newlyTriggered = anyAlert && !alertVisible;
            if (anyAlert != alertVisible)
                SetBannerVisible(anyAlert, animate: true);

            if (newlyTriggered && playSoundOnTrigger && Time.unscaledTime - lastSoundAt >= soundCooldownSeconds)
            {
                lastSoundAt = Time.unscaledTime;
                if (audioService != null && alertSound != null && alertSound.clip != null)
                    audioService.CreateSound().WithSoundData(alertSound).With2D().Play();
            }
        }

        private void RefreshMessage()
        {
            if (messageText != null)
                messageText.text = GameLocale.Text("КАМЕРА: ДВИЖЕНИЕ НА СКЛАДЕ!", "CCTV: MOTION IN WAREHOUSE!");
        }

        private void SetBannerVisible(bool visible, bool animate)
        {
            alertVisible = visible;
            RefreshMessage();
            visibilityTween?.Kill();
            if (canvasGroup == null) return;

            if (!animate)
            {
                canvasGroup.alpha = visible ? 1f : 0f;
                if (bannerTransform != null) bannerTransform.localScale = Vector3.one;
                return;
            }

            if (visible)
            {
                if (bannerTransform != null) bannerTransform.localScale = Vector3.one * 0.78f;
                var seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
                seq.Append(canvasGroup.DOFade(1f, 0.18f));
                if (bannerTransform != null)
                    seq.Join(bannerTransform.DOScale(1f, 0.28f).SetEase(Ease.OutBack));
                visibilityTween = seq;
            }
            else
            {
                var seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
                seq.Append(canvasGroup.DOFade(0f, 0.22f));
                if (bannerTransform != null)
                    seq.Join(bannerTransform.DOScale(0.9f, 0.22f).SetEase(Ease.InQuad));
                visibilityTween = seq;
            }
        }
    }
}
