using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class PlatformDeckRow : HorizontalLayoutGroup
    {
        [SerializeField] private RectTransform m_DeckArea;

        public override void SetLayoutHorizontal()
        {
            if (m_DeckArea != null)
            {
                ResizeChildrenInternal(RectTransform.Axis.Horizontal, PlatformAlbumGrid.PrintedCardSize(m_DeckArea).x);
                CalcAlongAxis(0, false);
            }
            base.SetLayoutHorizontal();
        }

        public override void SetLayoutVertical()
        {
            // In the collection header the same custom slots act as compact selectors.
            if (m_DeckArea != null)
            {
                float height = Mathf.Min(PlatformAlbumGrid.PrintedCardSize(m_DeckArea).y, rectTransform.rect.height);
                ResizeChildrenInternal(RectTransform.Axis.Vertical, height);
                CalcAlongAxis(1, false);
            }
            base.SetLayoutVertical();
        }

        private void ResizeChildrenInternal(RectTransform.Axis axis, float size)
        {
            foreach (var child in rectChildren)
            {
                var delta = child.sizeDelta;
                delta[(int)axis] = size;
                child.sizeDelta = delta;
            }
        }
    }
}
