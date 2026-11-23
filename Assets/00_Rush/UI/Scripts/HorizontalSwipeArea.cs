using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace Rush
{
    public sealed class HorizontalSwipeArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private UnityEvent<int> m_OnBrowse = new();
        private const float c_MinScreenWidthFraction = 0.075f;
        private const float c_HorizontalDominance = 1.5f;
        private int? m_PointerId;
        private Vector2 m_Start;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || m_PointerId.HasValue) return;
            m_PointerId = eventData.pointerId;
            m_Start = eventData.position;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (m_PointerId != eventData.pointerId || eventData.button != PointerEventData.InputButton.Left) return;
            m_PointerId = null;
            if (eventData.pointerCurrentRaycast.gameObject != gameObject) return;

            Vector2 travel = eventData.position - m_Start;
            float distance = Mathf.Abs(travel.x);
            if (distance < Screen.width * c_MinScreenWidthFraction ||
                distance < Mathf.Abs(travel.y) * c_HorizontalDominance) return;

            OnBrowseInvoke(travel.x < 0f ? 1 : -1);
        }

        private void OnDisable() => m_PointerId = null;

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) m_PointerId = null;
        }

        private void OnBrowseInvoke(int direction) => m_OnBrowse.Invoke(direction);
    }
}
