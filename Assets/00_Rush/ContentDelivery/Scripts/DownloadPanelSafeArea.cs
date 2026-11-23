using UnityEngine;

namespace Rush.ContentDelivery
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class DownloadPanelSafeArea : MonoBehaviour
    {
        private RectTransform m_Frame;
        private Rect m_LastSafeArea;
        private Vector2Int m_LastScreenSize;

        private void Awake() => m_Frame = GetComponent<RectTransform>();
        private void OnEnable() => FitInternal();

        private void Update()
        {
            if (Screen.safeArea != m_LastSafeArea || Screen.width != m_LastScreenSize.x ||
                Screen.height != m_LastScreenSize.y)
                FitInternal();
        }

        private void FitInternal()
        {
            var area = Screen.safeArea;
            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0 || area.width <= 0f || area.height <= 0f) return;
            m_Frame.anchorMin = new Vector2(area.xMin / width, area.yMin / height);
            m_Frame.anchorMax = new Vector2(area.xMax / width, area.yMax / height);
            m_LastSafeArea = area;
            m_LastScreenSize = new Vector2Int(width, height);
        }
    }
}
