using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Actors
{
    public enum RobberGear { None, Pistol, Knife }

    public sealed class RobberView : MonoBehaviour
    {
        public const string SpeedParameter = "Speed";
        public const string GearParameter = "Gear";
        public const string HitState = "RobberyHit";
        public const string KnifeHitState = "RobberyKnifeHit";
        public const string BareHitState = "RobberyBareHit";
        public const string RecoilState = "RobberyRecoil";
        public const string PunchState = "RobberyPunch";
        public const string KnifeState = "RobberyKnifeSlash";

        private static readonly int Speed = Animator.StringToHash(SpeedParameter);
        private static readonly int Gear = Animator.StringToHash(GearParameter);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        [SerializeField] private Animator animator;
        [SerializeField] private GameObject pistol;
        [SerializeField] private GameObject knife;
        [SerializeField] private RectTransform health;
        [SerializeField] private UnityEngine.UI.Image healthFill;
        private Camera playerCamera;
        private SkinnedMeshRenderer skin;
        private MaterialPropertyBlock previousSkin;
        private MaterialPropertyBlock hitSkin;
        private float flashUntil;
        private bool flashing;

        [Inject] public void Construct(Camera camera) => playerCamera = camera;

        private void Awake()
        {
            skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            previousSkin = new MaterialPropertyBlock();
            hitSkin = new MaterialPropertyBlock();
        }

        public void FlashHit()
        {
            if (skin == null) return;
            if (!flashing) skin.GetPropertyBlock(previousSkin);
            skin.GetPropertyBlock(hitSkin);
            hitSkin.SetColor(BaseColor, new Color(2.25f, .88f, .48f, 1f));
            skin.SetPropertyBlock(hitSkin);
            flashUntil = Time.time + .13f;
            flashing = true;
        }

        public void SetGear(RobberGear gear)
        {
            animator.SetInteger(Gear, (int)gear);
            if (pistol != null) pistol.SetActive(gear == RobberGear.Pistol);
            if (knife != null) knife.SetActive(gear == RobberGear.Knife);
        }

        public void SetMovement(float metresPerSecond, float delta) => animator.SetFloat(Speed, metresPerSecond, .10f, delta);

        public void Play(string state) => animator.CrossFadeInFixedTime(Animator.StringToHash(state), .09f, 0, 0f);

        public void PlayHit() => Play(((RobberGear)animator.GetInteger(Gear)) switch
        {
            RobberGear.Pistol => HitState,
            RobberGear.Knife => KnifeHitState,
            _ => BareHitState
        });

        public void ShowHealth(bool visible, float value = 1f)
        {
            healthFill.fillAmount = Mathf.Clamp01(value);
            health.gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (flashing && Time.time >= flashUntil) ClearFlash();
            if (health.gameObject.activeSelf && playerCamera != null)
                health.rotation = playerCamera.transform.rotation;
        }

        private void OnDisable() => ClearFlash();

        private void ClearFlash()
        {
            if (!flashing) return;
            if (skin != null) skin.SetPropertyBlock(previousSkin);
            flashing = false;
        }
    }
}
