using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Events;

namespace Rush
{
    public class Platform2D : MonoBehaviour, IUpdater, IFixedUpdater, ISkill
    {
        [SerializeField, MMReadOnly]
        private PlatformConfig m_PlatformConfig;
        [SerializeField]
        private ParticleSystem m_PersonalityVFX;
        [SerializeField]
        private SpriteRenderer m_SpriteView;
        [SerializeField]
        private PlatformAttack m_PlatformAttack;
        [SerializeField]
        private Transform m_TouchDownSpot;
        [SerializeField]
        private Transform m_Pivot;
        [SerializeField]
        private bool m_IsPaused = false;
        [SerializeField]
        private ProgressField m_Progression;
        [SerializeField]
        private TouchDownCheckField m_TouchDownCheck;

        [SerializeField, MMReadOnly]
        private PlatformDirection m_Direction = PlatformDirection.Left;
        [SerializeField, MMReadOnly]
        private SkillContext m_SkillContext;
        [SerializeField, MMReadOnly]
        private Vector2 m_FinalDestination;
        [SerializeField, MMReadOnly]
        private float m_OffSiteReachHorizontalPost;
        [SerializeField, MMReadOnly]
        private float m_FinalSpeed = 1.0f;
        [SerializeField]
        private UnityEvent m_OnReachDestination;
        [SerializeField]
        private UnityEvent<Unit> m_OnAbilityDelivered;

        [SerializeField]
        private UnityEvent<float, int> m_OnBoostStart; // (duration, perfectComboCount)
        [SerializeField]
        private UnityEvent m_OnBoostEnd;
        [SerializeField]
        private UnityEvent m_OnBoostTick; // Di-invoke tiap 1 detik selama boosting

        public UnityEvent<float, int> OnBoostStart => m_OnBoostStart;
        public UnityEvent OnBoostEnd => m_OnBoostEnd;
        public UnityEvent OnBoostTick => m_OnBoostTick;

        public bool IsBoosting => m_IsBoosting;

        // --- Boost State ---
        private enum BoostState { Idle, Boosting, PostBoostDelay }
        private BoostState m_BoostState = BoostState.Idle;
        private bool m_IsBoosting;
        private PlatformBoostField m_ActiveBoostField;
        private float m_ActiveBoostDuration;
        private float m_BoostElapsed;
        private float m_BoostNextTickTime;
        private float m_PostBoostElapsed;
        private Collider2D m_BoostSupportCollider;
        private Collider2D m_PlayerCollider;
        private Rigidbody2D m_PlayerRigidbody;
        private const float c_BoostRideContactTolerance = 0.1f;
        private PlatformHandler m_Handler;
        private const float c_BoostTickInterval = 1f;
        public bool CanBoost => IsActive && m_BoostState == BoostState.Idle;
        public float BoostRemainingDuration => m_IsBoosting
            ? Mathf.Max(0f, m_ActiveBoostDuration - m_BoostElapsed) : 0f;

        public void InitializeHandler(PlatformHandler handler)
        {
            m_Handler = handler;
        }
        public UnityEvent OnReachDestination => m_OnReachDestination;
        public PlatformConfig PlatformConfig => m_PlatformConfig;
        public SkillContext SkillContext => m_SkillContext;
        public SkillConfig SkillConfig => m_PlatformConfig.AttackSkill;
        public Transform TouchDownSpot => m_TouchDownSpot;
        public Transform Pivot => m_Pivot;
        public TouchDownCheckField TouchDownCheck => m_TouchDownCheck;
        public ProgressField Progression => m_Progression;
        public PlatformDirection Direction => m_Direction;
        public bool IsActive => gameObject.activeInHierarchy;


        private SpriteRenderer m_ArrivalSprite;

        internal Bounds ArrivalBounds
        {
            get
            {
                if (m_ArrivalSprite == null) return new Bounds(m_Pivot.position, Vector3.zero);
                // Renderer.bounds can be stale on pooled, inactive instances.
                Bounds local = m_ArrivalSprite.localBounds;
                Matrix4x4 world = m_ArrivalSprite.transform.localToWorldMatrix;
                Vector3 x = world.MultiplyVector(Vector3.right * local.extents.x);
                Vector3 y = world.MultiplyVector(Vector3.up * local.extents.y);
                var size = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x), Mathf.Abs(x.y) + Mathf.Abs(y.y), 0f) * 2f;
                return new Bounds(world.MultiplyPoint3x4(local.center), size);
            }
        }

        internal float SecondsUntilScreenEdge(Camera camera, Bounds bounds)
        {
            bool fromLeft = m_Direction == PlatformDirection.Right;
            Vector3 edge = bounds.center;
            edge.x = fromLeft ? bounds.max.x : bounds.min.x;
            float origin = camera.WorldToViewportPoint(edge).x;
            float velocity = camera.WorldToViewportPoint(edge + transform.right * m_FinalSpeed).x - origin;
            if (Mathf.Approximately(velocity, 0f)) return float.PositiveInfinity;
            return ((fromLeft ? 0f : 1f) - origin) / velocity;
        }

        private bool m_ReachedDestination;
        private bool m_HasResolvedLanding;
        public bool HasResolvedLanding => m_HasResolvedLanding;
        public MinionUnitConfig LandingMinion { get; private set; }
        public int MinionRunGeneration { get; private set; }

        internal void ConfigureMinionLanding(MinionUnitConfig minion, int runGeneration)
        {
            LandingMinion = minion;
            MinionRunGeneration = runGeneration;
        }

        public void ResolveLanding(bool isPerfect)
        {
            if (m_HasResolvedLanding) return;
            m_HasResolvedLanding = true;
            if (!isPerfect && LandingMinion != null) m_Handler?.ResolveMinionLanding(this);
        }

        public UnityEvent<Unit> OnAbilityDelivered
        {
            get
            {
                return m_OnAbilityDelivered;
            }
        }

        private void OnEnable()
        {
            UpdateBank.Instance.RegisterUpdateTick(gameObject, this);
            UpdateBank.Instance.RegisterFixedUpdateTick(gameObject, this);
        }

        private void OnDisable()
        {
            CancelBoostInternal(false);
            UpdateBank updateBank = UpdateBank.Instance;
            if (updateBank != null)
            {
                updateBank.UnregisterUpdateTick(gameObject);
                updateBank.UnregisterFixedUpdateTick(gameObject);
            }
        }

        // initialize first
        public void IniPlatform(PlatformConfig platformConfig)
        {
            m_PlatformConfig = platformConfig;
            m_ArrivalSprite = m_SpriteView != null ? m_SpriteView : GetComponentInChildren<SpriteRenderer>(true);
            if (m_PersonalityVFX != null)
            {
                var main = m_PersonalityVFX.main;
                main.startColor = m_PlatformConfig.PersonalityColor;
            }
            if (m_SpriteView != null)
            {
                m_SpriteView.sprite = m_PlatformConfig.CollectibleField.SplashImage;
            }
        }
        // initialize second
        public void Init(SkillConfig config, IModuleContext moduleContext)
        {
            if (m_PlatformConfig == null) return;
            m_SkillContext = new SkillContext(this, moduleContext);
            Unit unit = m_SkillContext.ModuleContext.Unit;
            if (unit.HasBind(out SkillController skillController))
            {
                SkillConfig[] skillConfigs = PlatformUtility.GetPlatformSkillConfigs(m_PlatformConfig).ToArray();
                skillController.AddNewSkillsWithoutAddLevel(skillConfigs);
                Debug.Log("Skill platform Added");
                Skill attackSkill = skillController.GetSkillActivator(m_PlatformConfig.AttackSkill);
                if (attackSkill.HasAbility(attackSkill.SkillConfig.AbilitySets[0].BaseInfo.Id, out AbilityDeliver abilityDeliver))
                {
                    m_PlatformAttack.Init(abilityDeliver.AbilityContext);
                }
            }
            RefreshInternal();
        }
        private bool IsReachedDestination()
        {
            switch (m_Direction)
            {
                case PlatformDirection.Right:
                    return transform.position.x >= m_FinalDestination.x || m_ReachedDestination;

                case PlatformDirection.Left:
                    return transform.position.x <= m_FinalDestination.x || m_ReachedDestination;
            }

            return false;
        }

        public void StartMove(Vector2 startPost)
        {
            if (m_PlatformConfig == null) return;
            m_ReachedDestination = false;
            m_HasResolvedLanding = false;
            SetIsPausedInternal(false);
            transform.position = startPost;

            RefreshInternal();
        }
        public void StopMove()
        {
            StopMoveInternal();
        }
        private void StopMoveInternal()
        {
            SetIsPausedInternal(true);
        }
        private void RefreshInternal()
        {
            if (m_PlatformConfig == null) return;

            SetIsPausedInternal(false);

            float minSpeedRate = m_Handler.MinGlobalSpeedRate;
            float maxSpeedRate = m_Handler.MaxGlobalSpeedRate;
            float randomSpeedRate = Random.Range(minSpeedRate, maxSpeedRate);

            m_FinalSpeed = m_PlatformConfig.Speed * randomSpeedRate;

            m_OffSiteReachHorizontalPost =
                m_Handler.Config.OffSiteReachHorizontalPost;

            Vector2 contactPoint =
                m_Handler.LastContactPoint;

            // Tentukan arah dari spawn ke contact point
            m_Direction = PlatformUtility.GetPlatformDirection(m_Pivot.position, contactPoint);

            switch (m_Direction)
            {
                case PlatformDirection.Left:
                    // Spawn di kanan → bergerak ke kiri
                    m_FinalDestination = new Vector2(
                        0 - m_OffSiteReachHorizontalPost,
                        m_Pivot.position.y);

                    m_FinalSpeed = -Mathf.Abs(m_FinalSpeed);
                    break;

                case PlatformDirection.Right:
                    // Spawn di kiri → bergerak ke kanan
                    m_FinalDestination = new Vector2(
                        0 + m_OffSiteReachHorizontalPost,
                        m_Pivot.position.y);

                    m_FinalSpeed = Mathf.Abs(m_FinalSpeed);
                    break;
            }
        }


        public void Tick()
        {
            if (m_Handler == null || m_Handler.IsPaused)
                return;

            if (m_BoostState == BoostState.PostBoostDelay)
                TickPostBoostDelay();

            // Gerakan horizontal hanya jalan kalau tidak sedang boost
            if (m_IsBoosting || m_IsPaused)
                return;

            if (IsReachedDestination())
            {
                OnReachDestinationInvokeInternal();
                return;
            }

            Vector3 move = m_FinalSpeed * Time.deltaTime * Vector3.right;
            transform.Translate(move);
        }

        public void FixedTick()
        {
            if (m_Handler == null || m_Handler.IsPaused || !m_IsBoosting)
                return;

            TickBoosting();
        }

        private void TickBoosting()
        {
            float delta = Mathf.Min(Time.fixedDeltaTime, BoostRemainingDuration);
            m_BoostElapsed += delta;
            Vector3 displacement = transform.up * (m_ActiveBoostField.BoostSpeed * delta);
            CarryBoostRiderInternal(displacement);
            transform.position += displacement;

            while (m_IsBoosting && m_BoostElapsed >= m_BoostNextTickTime)
            {
                m_BoostNextTickTime += c_BoostTickInterval;
                OnBoostTickInvoke();
            }
            if (m_IsBoosting && m_BoostElapsed >= m_ActiveBoostDuration)
                EndBoosting();
        }

        private void EndBoosting()
        {
            ClearBoostRiderInternal();
            if (m_Handler != null) m_Handler.SetLastContactPoint(m_TouchDownSpot.position);
            // Set the next state before events: a listener may reset or cancel the boost.
            m_PostBoostElapsed = 0f;
            m_BoostState = BoostState.PostBoostDelay;
            FinishBoost();
        }

        private void TickPostBoostDelay()
        {
            m_PostBoostElapsed += Time.deltaTime;
            if (m_ActiveBoostField == null || m_PostBoostElapsed < m_ActiveBoostField.PostBoostSpawnDelay) return;

            ResetBoostStateInternal();
            if (m_Handler != null) m_Handler.CompleteBoost(this, true);
        }

        private void SetIsPausedInternal(bool isPaused)
        {
            m_IsPaused = isPaused;
        }
        public void SetIsPaused(bool isPaused)
        {
            SetIsPausedInternal(isPaused);
        }

        public void OnReachDestinationInvoke()
        {
            OnReachDestinationInvokeInternal();
        }

        private void OnReachDestinationInvokeInternal()
        {
            if (m_ReachedDestination)
                return;

            m_ReachedDestination = true;

            StopMoveInternal();
            m_OnReachDestination?.Invoke();
        }

        public void ForceActivateAll()
        {

        }

        public void ForceActivate(AbilityConfig config)
        {

        }

        /// <summary>
        /// Panggil method ini dari event manapun di luar class ini
        /// untuk mengaktifkan boost pada platform.
        /// </summary>
        public void Boost(PlatformBoostField boostField, float duration, int comboCount)
        {
            BoostInternal(boostField, duration, comboCount);
        }

        private void BoostInternal(PlatformBoostField boostField, float duration, int comboCount)
        {
            if (boostField == null || !CanBoost || m_Handler == null) return;
            m_ActiveBoostField = boostField;
            m_ActiveBoostDuration = Mathf.Max(0f, duration);
            m_IsBoosting = true;
            m_BoostElapsed = 0f;
            m_BoostNextTickTime = c_BoostTickInterval;
            m_PostBoostElapsed = 0f;
            m_BoostState = BoostState.Boosting;
            StopMoveInternal();

            BindBoostRiderInternal();
            OnBoostStartInvoke(duration, comboCount);
        }

        /// <summary>
        /// Hentikan boost paksa dari luar jika diperlukan.
        /// </summary>
        public void StopBoost()
        {
            CancelBoostInternal(true);
        }

        public void CancelBoost(bool spawnNextPlatform)
        {
            CancelBoostInternal(spawnNextPlatform);
        }

        private void CancelBoostInternal(bool spawnNextPlatform)
        {
            if (m_BoostState == BoostState.Idle) return;
            bool wasBoosting = m_IsBoosting;
            ClearBoostRiderInternal();
            if (m_Handler != null && m_TouchDownSpot != null)
                m_Handler.SetLastContactPoint(m_TouchDownSpot.position);
            ResetBoostStateInternal();
            if (wasBoosting) OnBoostEndInvoke();
            if (m_Handler != null) m_Handler.CompleteBoost(this, spawnNextPlatform);
        }

        private void BindBoostRiderInternal()
        {
            ClearBoostRiderInternal();
            RushPlayer player = RushPlayer.Instance;
            if (player == null || !player.TryGetComponent(out m_PlayerRigidbody)) return;
            player.TryGetComponent(out m_PlayerCollider);

            if (m_BoostSupportCollider != null) return;
            foreach (Collider2D candidate in GetComponentsInChildren<Collider2D>())
            {
                if (candidate.isTrigger || !candidate.enabled) continue;
                m_BoostSupportCollider = candidate;
                break;
            }
        }

        private void CarryBoostRiderInternal(Vector2 displacement)
        {
            if (m_PlayerRigidbody == null || m_PlayerCollider == null || m_BoostSupportCollider == null
                || !m_PlayerCollider.enabled || !m_BoostSupportCollider.enabled
                || !m_PlayerRigidbody.simulated || m_PlayerRigidbody.bodyType != RigidbodyType2D.Dynamic
                || m_PlayerRigidbody.linearVelocityY > 0f)
                return;

            Bounds support = m_BoostSupportCollider.bounds;
            Bounds rider = m_PlayerCollider.bounds;
            float footGap = rider.min.y - support.max.y;
            if (rider.max.x <= support.min.x || rider.min.x >= support.max.x
                || Mathf.Abs(footGap) > c_BoostRideContactTolerance)
                return;

            // Inherit only the support displacement. Gravity, jumps and knockback remain physical.
            m_PlayerRigidbody.position += displacement;
        }

        private void ClearBoostRiderInternal()
        {
            m_PlayerRigidbody = null;
            m_PlayerCollider = null;
        }

        private void ResetBoostStateInternal()
        {
            m_IsBoosting = false;
            m_BoostState = BoostState.Idle;
            m_ActiveBoostField = null;
            m_ActiveBoostDuration = 0f;
            m_BoostElapsed = 0f;
            m_BoostNextTickTime = 0f;
            m_PostBoostElapsed = 0f;
        }

        private void FinishBoost()
        {
            m_IsBoosting = false;
            OnBoostEndInvoke();
        }
    

public void OnBoostEndInvoke()
        {
            m_OnBoostEnd?.Invoke();
        }


public void OnBoostStartInvoke(float duration, int comboCount)
        {
            m_OnBoostStart?.Invoke(duration, comboCount);
        }


public void OnBoostTickInvoke()
        {
            m_OnBoostTick?.Invoke();
        }
}
}