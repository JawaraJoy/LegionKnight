using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class PlatformAlbumGrid : GridLayoutGroup
    {
        [SerializeField] private RectTransform m_Viewport;
        [SerializeField] private int m_VisibleRows = 2;

        [SerializeField] private RectTransform m_FaceSizeReference;
        internal const int DeckSlots = 4;
        internal const float DeckSpacing = 28f;
        private const float c_Aspect = 5f / 7f;

        internal static Vector2 PrintedCardSize(RectTransform deckArea)
        {
            var area = deckArea.rect;
            float column = (area.width - (DeckSlots - 1) * DeckSpacing) / DeckSlots;
            float width = Mathf.Max(1f, Mathf.Min(column, area.height * c_Aspect));
            return new Vector2(width, width / c_Aspect);
        }

        public event System.Action CardsChanged;

        protected override void OnTransformChildrenChanged()
        {
            base.OnTransformChildrenChanged();
            CardsChanged?.Invoke();
        }

        public override void CalculateLayoutInputHorizontal()
        {
            if (m_FaceSizeReference != null)
            {
                m_CellSize = PrintedCardSize(m_FaceSizeReference);
            }
            else if (m_Viewport != null)
            {
                float width = (rectTransform.rect.width - padding.horizontal - spacing.x * (constraintCount - 1)) / constraintCount;
                float height = (m_Viewport.rect.height - padding.vertical - spacing.y * (m_VisibleRows - 1)) / m_VisibleRows;
                m_CellSize = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
            }
            base.CalculateLayoutInputHorizontal();
        }
    }
}
