using MoreMountains.Feedbacks;
using UnityEngine;

namespace Rush
{
    [DefaultExecutionOrder(1000)]
    public sealed class PlatformArrivalHud : MonoBehaviour
    {
        [SerializeField] private RectTransform m_Marker;
        [SerializeField] private MMF_Player m_Pulse;
        [SerializeField, Min(0f)] private float m_EdgeInset = 9f;

        private Canvas m_Canvas;
        private PlatformHandler m_Handler;
        private int m_Sequence;
        private bool m_Entered;
        private bool m_Pulsed;

        private void Awake()
        {
            m_Canvas = GetComponentInParent<Canvas>().rootCanvas;
        }

        private void OnDisable()
        {
            HideInternal();
        }

        private void LateUpdate()
        {
            if (m_Handler == null)
            {
                var game = RushGameManager.Instance;
                if (game != null && game.StageManager != null)
                    m_Handler = game.StageManager.PlatformHandler;
            }

            if (m_Handler == null || m_Handler.IncomingPlatform == null)
            {
                HideInternal();
                return;
            }

            if (m_Sequence != m_Handler.ArrivalSequence)
            {
                HideInternal();
                m_Sequence = m_Handler.ArrivalSequence;
                m_Entered = false;
                m_Pulsed = false;
            }

            var camera = m_Handler.BattleCamera;
            if (m_Entered || m_Handler.IsPaused || Time.timeScale <= 0f || camera == null)
            {
                HideInternal();
                return;
            }

            var platform = m_Handler.IncomingPlatform;
            var bounds = platform.ArrivalBounds;
            float untilEdge = platform.SecondsUntilScreenEdge(camera, bounds);
            float untilVisible = m_Handler.ArrivalWaitRemaining + Mathf.Max(0f, untilEdge);
            Vector3 lane = camera.WorldToScreenPoint(bounds.center);
            Rect viewport = camera.pixelRect;
            bool laneVisible = lane.z > 0f && lane.y >= viewport.yMin && lane.y <= viewport.yMax;
            if (platform.IsActive && untilEdge <= 0f && laneVisible)
                m_Entered = true;
            if (m_Entered || !laneVisible || untilVisible > PlatformHandler.ArrivalLeadSeconds)
            {
                HideInternal();
                return;
            }

            var frame = (RectTransform)transform;
            var uiCamera = m_Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : m_Canvas.worldCamera;
            bool fromLeft = platform.Direction == PlatformDirection.Right;
            lane.x = fromLeft ? viewport.xMin : viewport.xMax;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, lane, uiCamera, out var local))
            {
                HideInternal();
                return;
            }

            Rect rect = frame.rect;
            float inset = m_EdgeInset + m_Marker.rect.width * 0.5f;
            float x = fromLeft ? Mathf.Max(rect.xMin, local.x) + inset : Mathf.Min(rect.xMax, local.x) - inset;
            m_Marker.anchoredPosition = new Vector2(x, local.y) - rect.center;
            m_Marker.localScale = fromLeft ? Vector3.one : new Vector3(-1f, 1f, 1f);
            if (!m_Marker.gameObject.activeSelf) m_Marker.gameObject.SetActive(true);
            if (m_Pulsed) return;
            m_Pulsed = true;
            m_Pulse.PlayFeedbacks();
        }

        private void HideInternal()
        {
            if (m_Marker != null && m_Marker.gameObject.activeSelf)
            {
                m_Pulse.StopFeedbacks();
                m_Pulse.transform.localScale = Vector3.one;
                m_Marker.gameObject.SetActive(false);
            }
        }
    }
}
