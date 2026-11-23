using UnityEngine;

namespace Rush
{
    [RequireComponent(typeof(Collider2D))]
    public class TouchDownCheck : Bindable
    {
        [SerializeField, Range(0f, 1f)]
        private float m_PerfectTouchRange = 0.3f;
        [SerializeField]
        private TouchDownCheckField m_TouchDown;
        public TouchDownCheckField TouchDown => m_TouchDown;
        public Platform2D LastTouchedPlatform => m_TouchedPlatform;
        [SerializeField] private BattleCardRunBonuses m_CardBonuses;
        public float PerfectTouchRange => m_PerfectTouchRange + (m_CardBonuses != null ? m_CardBonuses.Accuracy : 0f);

        private Platform2D m_TouchedPlatform; // Referensi platform yang sudah di-touched

        private void OnTriggerEnter2D(Collider2D collision)
        {
            if (!collision.TryGetComponent(out Platform2D platform))
                return;

            // Ignore kalau platform ini sudah pernah di-touch sebelumnya
            if (platform.HasResolvedLanding)
            {
                Debug.Log($"[TouchDownCheck] IGNORED - sudah pernah touch platform: {platform.name}");
                return;
            }

            m_TouchedPlatform = platform;

            PlatformHandler platformManager = RushGameManager.Instance.StageManager.PlatformHandler;
            float globalPerfectTouchRate = platformManager.GlobalPerfectTouchRange;
            bool isPerfectLanding = PlatformUtility.IsPerfectLanding(this, platform, globalPerfectTouchRate);
            platform.ResolveLanding(isPerfectLanding);

            m_TouchDown.SetIsStayPerfect(isPerfectLanding, platform.SkillContext);
            Vector2 contactPoint = platform.TouchDownSpot.position;

            platform.TouchDownCheck.SetIsStayPerfect(isPerfectLanding, platform.SkillContext);
            platform.OnReachDestinationInvoke();

            platformManager.TouchDownCheckField.SetIsStayPerfect(isPerfectLanding, platform.SkillContext);
            platformManager.SetLastContactPoint(contactPoint);
            platformManager.SetCurrentTouchedPlatform(platform);

            Debug.Log($"TouchDown {collision.name}");
        }

        /// <summary>
        /// Reset state touchdown secara manual jika diperlukan dari luar.
        /// </summary>
        public void ResetTouchDown()
        {
            m_TouchedPlatform = null;
        }

        public void SetPerfectTouchRange(float value)
        {
            m_PerfectTouchRange = Mathf.Clamp(value, 0.1f, 1f);
        }
    }
}
