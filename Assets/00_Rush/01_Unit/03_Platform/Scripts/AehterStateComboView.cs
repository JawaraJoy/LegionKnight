using LegionKnight;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Rush
{
    public class AetherStateComboView : UIView, IUpdater
    {
        // The lowest third of the safe area, with a small margin for the screen edges.
        private static readonly Vector2 s_ReachMin = new(0.025f, 0.012f);
        private static readonly Vector2 s_ReachMax = new(0.975f, 1f / 3f);
        private const int c_PlacementAttempts = 24;
        private const float c_GapFraction = 0.014f;
        private readonly List<Rect> m_FreeRegions = new();
        private readonly Vector3[] m_ControlCorners = new Vector3[4];

        [SerializeField]
        private ComboButtonView m_ComboButtonPrefab;
        [SerializeField]
        private Transform m_ComboButtonSpawnPoint;
        [SerializeField]
        private RectTransform[] m_BottomControls;
        [SerializeField]
        private int m_PrewarmCount = 3;

        [SerializeField]
        private Slider m_ComboStateDurationSlider;
        [SerializeField]
        private Image m_ComboStateDurationFillImage;
        [SerializeField]
        private TextMeshProUGUI m_ComboStateCountText;
        [SerializeField]
        private UnityEvent m_OnComboButtonPressed;

        private readonly List<ComboButtonView> m_ButtonPool = new();
        private readonly List<ComboButtonView> m_ActiveButtons = new();

        private Canvas m_Canvas;
        private Rect m_LastReach;
        private PlatformHandler m_Handler;
        private int m_PressedCombo;
        private float m_BoostDuration;
        private bool m_IsBoostActive;

        public bool IsActive => gameObject.activeInHierarchy && m_IsBoostActive;

        private PlatformHandler Handler
        {
            get
            {
                if (m_Handler == null)
                    m_Handler = RushGameManager.Instance.StageManager.PlatformHandler;
                return m_Handler;
            }
        }

        private void Start()
        {
            m_Canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            Handler.OnBoostStart.AddListener(OnBoostStartInternal);
            Handler.OnBoostEnd.AddListener(OnBoostEndInternal);
            Handler.OnPrepare.AddListener(OnBoostEndInternal);
            PrewarmPool(m_PrewarmCount);
            HideInternal();
        }

        private void OnEnable()
        {
            UpdateBank.Instance.RegisterUpdateTick(gameObject, this);
        }

private void OnDisable()
        {
            UpdateBank updateBank = UpdateBank.Instance;
            if (updateBank != null)
            {
                updateBank.UnregisterUpdateTick(gameObject);
            }
        }

private void OnDestroy()
        {
            if (m_Handler == null)
            {
                return;
            }

            m_Handler.OnBoostStart.RemoveListener(OnBoostStartInternal);
            m_Handler.OnBoostEnd.RemoveListener(OnBoostEndInternal);
            m_Handler.OnPrepare.RemoveListener(OnBoostEndInternal);
        }

        // --- IUpdater ---

        public void Tick()
        {
            if (!m_IsBoostActive) return;
            SetSliderValueInternal(Handler.BoostRemainingDuration);
            Rect reach = ReachBounds;
            if (reach == m_LastReach) return;
            m_LastReach = reach;
            foreach (var button in m_ActiveButtons) RepositionButtonInternal(button);
        }

        // --- Boost Start / End ---

        private void OnBoostStartInternal(float duration, int comboCount)
        {
            PlatformBoostField boostField = Handler.Config.BoostField;
            if (boostField == null) return;

            int overflow = Mathf.Max(0, comboCount - boostField.BoostThreshold);
            int buttonCount = boostField.CalculateComboCount(overflow);

            m_PressedCombo = 0;
            m_BoostDuration = duration;
            m_IsBoostActive = true;

            SetupSliderInternal(duration);
            SetComboTextInternal(m_PressedCombo);
            ShowInternal();

            SpawnActiveButtonsInternal(buttonCount);
        }

        private void OnBoostEndInternal()
        {
            m_IsBoostActive = false;
            SetSliderValueInternal(0f);
            ReturnAllActiveButtonsToPool();
            HideInternal();
        }

        // --- Pool ---

        private void PrewarmPool(int count)
        {
            for (int i = 0; i < count; i++)
            {
                ComboButtonView btn = CreateNewButton();
                m_ButtonPool.Add(btn);
            }
        }

        private void SpawnActiveButtonsInternal(int count)
        {
            ReturnAllActiveButtonsToPool();

            Canvas.ForceUpdateCanvases();
            m_LastReach = ReachBounds;
            for (int i = 0; i < count; i++)
            {
                ComboButtonView btn = GetFromPool();
                btn.gameObject.SetActive(true);
                RepositionButtonInternal(btn);
                m_ActiveButtons.Add(btn);
            }
        }

        private ComboButtonView GetFromPool()
        {
            foreach (ComboButtonView btn in m_ButtonPool)
            {
                if (!btn.gameObject.activeSelf)
                    return btn;
            }

            ComboButtonView newBtn = CreateNewButton();
            m_ButtonPool.Add(newBtn);
            return newBtn;
        }

        private ComboButtonView CreateNewButton()
        {
            ComboButtonView btn = Instantiate(m_ComboButtonPrefab, m_ComboButtonSpawnPoint.parent);
            btn.ComboButton.onClick.AddListener(() => OnComboButtonPressedInternal(btn));
            btn.gameObject.SetActive(false);
            return btn;
        }

        private void ReturnAllActiveButtonsToPool()
        {
            foreach (ComboButtonView btn in m_ActiveButtons)
                btn.gameObject.SetActive(false);

            m_ActiveButtons.Clear();
        }

        // --- Combo Button ---

        private void OnComboButtonPressedInternal(ComboButtonView pressedButton)
        {
            if (!m_IsBoostActive || !Handler.IsBoostActive || Handler.IsPaused
                || Handler.BoostRemainingDuration <= 0f) return;

            m_PressedCombo++;
            SetComboTextInternal(m_PressedCombo);
            OnComboButtonPressedInvoke();

            RepositionButtonInternal(pressedButton);
        }

        // --- Internal Helpers ---

        private Rect ReachBounds
        {
            get
            {
                var host = (RectTransform)m_ComboButtonSpawnPoint.parent;
                Rect bounds = host.rect;
                if (m_Canvas != null)
                {
                    Rect screen = m_Canvas.pixelRect;
                    Camera camera = m_Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : m_Canvas.worldCamera;
                    if (m_Canvas.targetDisplay == 0 && (camera == null || camera.targetTexture == null))
                    {
                        Rect safe = Screen.safeArea;
                        if (safe.width > 0f && safe.height > 0f)
                        {
                            screen.min = Vector2.Max(screen.min, safe.min);
                            screen.max = Vector2.Min(screen.max, safe.max);
                        }
                    }
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(host, screen.min, camera, out var min) &&
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(host, screen.max, camera, out var max))
                        bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                }

                Vector2 low = bounds.min + Vector2.Scale(bounds.size, s_ReachMin);
                Vector2 high = bounds.min + Vector2.Scale(bounds.size, s_ReachMax);
                return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            }
        }

        private void ExcludeControlInternal(Rect blocked)
        {
            for (int i = m_FreeRegions.Count - 1; i >= 0; i--)
            {
                Rect region = m_FreeRegions[i];
                if (!region.Overlaps(blocked)) continue;

                Vector2 low = Vector2.Max(region.min, blocked.min);
                Vector2 high = Vector2.Min(region.max, blocked.max);
                m_FreeRegions.RemoveAt(i);
                if (region.xMin < low.x) m_FreeRegions.Add(Rect.MinMaxRect(region.xMin, region.yMin, low.x, region.yMax));
                if (high.x < region.xMax) m_FreeRegions.Add(Rect.MinMaxRect(high.x, region.yMin, region.xMax, region.yMax));
                if (region.yMin < low.y) m_FreeRegions.Add(Rect.MinMaxRect(low.x, region.yMin, high.x, low.y));
                if (high.y < region.yMax) m_FreeRegions.Add(Rect.MinMaxRect(low.x, high.y, high.x, region.yMax));
            }
        }

        private void FindFreeRegionsInternal(Transform host, Rect centers, Vector2 visualMin, Vector2 visualMax, float gap)
        {
            m_FreeRegions.Clear();
            m_FreeRegions.Add(centers);
            if (m_BottomControls == null) return;
            foreach (var control in m_BottomControls)
            {
                if (control == null || !control.gameObject.activeInHierarchy) continue;
                control.GetWorldCorners(m_ControlCorners);
                Vector2 low = host.InverseTransformPoint(m_ControlCorners[0]);
                Vector2 high = low;
                for (int i = 1; i < m_ControlCorners.Length; i++)
                {
                    Vector2 corner = host.InverseTransformPoint(m_ControlCorners[i]);
                    low = Vector2.Min(low, corner);
                    high = Vector2.Max(high, corner);
                }
                // Exclude every centre where any part of the button or its caption would cover the control.
                low -= visualMax + Vector2.one * gap;
                high -= visualMin - Vector2.one * gap;
                ExcludeControlInternal(Rect.MinMaxRect(low.x, low.y, high.x, high.y));
            }
        }

        private Vector2 SampleFreePositionInternal(float totalArea)
        {
            float ticket = Random.value * totalArea;
            Rect region = m_FreeRegions[m_FreeRegions.Count - 1];
            foreach (var option in m_FreeRegions)
            {
                ticket -= option.width * option.height;
                if (ticket <= 0f) { region = option; break; }
            }
            return new Vector2(Random.Range(region.xMin, region.xMax), Random.Range(region.yMin, region.yMax));
        }

        private void RepositionButtonInternal(ComboButtonView button)
        {
            var rect = (RectTransform)button.transform;
            Vector2 previous = rect.localPosition;
            Bounds visual = RectTransformUtility.CalculateRelativeRectTransformBounds(rect.parent, rect);
            // Include the caption below the hit target, as well as the target itself.
            Vector2 min = m_LastReach.min + previous - (Vector2)visual.min;
            Vector2 max = m_LastReach.max + previous - (Vector2)visual.max;
            Vector2 midpoint = (min + max) * 0.5f;
            min = Vector2.Min(min, midpoint);
            max = Vector2.Max(max, midpoint);
            float gap = m_LastReach.width * c_GapFraction;
            FindFreeRegionsInternal(rect.parent, Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                (Vector2)visual.min - previous, (Vector2)visual.max - previous, gap);
            if (m_FreeRegions.Count == 0) return;
            float totalArea = 0f;
            foreach (var region in m_FreeRegions) totalArea += region.width * region.height;
            Vector2 spacing = Vector2.Max(Vector2.one, (Vector2)visual.size + Vector2.one * gap);
            Vector2 best = midpoint;
            float bestClearance = -1f;
            for (int i = 0; i < c_PlacementAttempts; i++)
            {
                Vector2 candidate = SampleFreePositionInternal(totalArea);
                float clearance = float.PositiveInfinity;
                // All active targets are copies of the same rectangular prefab.
                foreach (var other in m_ActiveButtons)
                {
                    Vector2 distance = candidate - (Vector2)other.transform.localPosition;
                    clearance = Mathf.Min(clearance, Mathf.Max(Mathf.Abs(distance.x) / spacing.x,
                        Mathf.Abs(distance.y) / spacing.y));
                }
                if (clearance > bestClearance)
                {
                    best = candidate;
                    bestClearance = clearance;
                }
                if (clearance >= 1f) break;
            }
            rect.localPosition = new Vector3(best.x, best.y, rect.localPosition.z);
        }

        private void SetupSliderInternal(float totalDuration)
        {
            if (m_ComboStateDurationSlider == null) return;

            m_ComboStateDurationSlider.minValue = 0f;
            m_ComboStateDurationSlider.maxValue = totalDuration;
            m_ComboStateDurationSlider.value = totalDuration;

            if (m_ComboStateDurationFillImage != null)
                m_ComboStateDurationFillImage.fillAmount = 1f;
        }

        private void SetSliderValueInternal(float remaining)
        {
            if (m_ComboStateDurationSlider != null)
            {
                m_ComboStateDurationSlider.value = remaining;
            }

            if (m_ComboStateDurationFillImage != null)
            {
                m_ComboStateDurationFillImage.fillAmount = m_BoostDuration > 0f
                    ? Mathf.Clamp01(remaining / m_BoostDuration) : 0f;
            }
        }

        private void SetComboTextInternal(int pressed)
        {
            if (m_ComboStateCountText == null) return;
            m_ComboStateCountText.text = $"{pressed}x";
        }
    

public void OnComboButtonPressedInvoke()
        {
            m_OnComboButtonPressed?.Invoke();
        }
}
}